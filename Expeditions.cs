using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 const int Mission=23,MissionWidth=18,Requested=2,Instruction=3,OrderedTo=4,ReviewAfter=5,
  RadiusLeft=6,Desired=7,OrdersIssued=8,Restoring=9,LastMove=10,DepotOfCall=11,
  Promised=12,Relay=13,HullPct=14,SafeDistance=15,ReasonAt=16,ReportAt=17;
 const int Depart=1,Rendezvous=2,RecoverAtDock=3,OrderRetreat=4,AwaitConvoy=5,Cornered=6,
  ResumeCourse=7,Alternate=8,HoldPort=9,LandArmy=10,SendFood=11,WithdrawTroops=12,EnforceBlockade=13,SurveyFirst=14,SendCover=15;
 const int BriefFleet=273,BriefOrder=274,BriefDestination=275,BriefRange=276,BriefReserve=277,BriefStamp=278,
  BriefPort=279,GroundCall=280,LandingPlace=281,GroundStamp=282,RequestTime=283,RequestHex=284;
 // ORION runs each empire against a temporary view in parallel. Collect only
 // that owner's proposals. Commit them in the engine's stable merge order.
 static readonly ConditionalWeakTable<AiTurnResult,CombatControlState> proposals=new();
 internal static void FileSorties(AiEmpireView view,AiTurnResult r){
  proposals.Remove(r);var c=view.State.CombatControl;
  if(records.TryGetValue(c,out var d)&&d.ContainsKey(~view.Owner))proposals.Add(r,c);
 }
 internal static void CommitSorties(GameState s,AiTurnResult r){
  if(!proposals.TryGetValue(r,out var c))return;
  proposals.Remove(r);short o=r.Pid;if(!Eligible(s,o))return;
  var src=Ledger(c)[~o];var dst=Cabinet(s,o);
  if(src[BriefOrder]>0)Array.Copy(src,BriefFleet,dst,BriefFleet,7);
  if(src[GroundCall]>0)Array.Copy(src,GroundCall,dst,GroundCall,3);
  if(galaxies.TryGetValue(c,out var local))foreach(var pair in local){
   if(pair.Key>>48!=Mission||pair.Value[1]!=o)continue;
   int f=(int)pair.Key;
   if(PostOwner(s,FleetPost,f)==o&&s.FleetGenerations.GetValueOrDefault(f)==pair.Value[0])
    Galaxy(s.CombatControl)[pair.Key]=pair.Value;
  }
  if(src[285]>0){
   int ticket=RequestRelief(s,o,(int)src[285]-1,(int)src[286]);
   if(src[287]>0&&MissionOf(s,(int)src[287]-1) is int[] mission&&mission[1]==o)mission[Promised]=ticket;
  }
 }
 public static int[] MissionOf(GameState s,int fleet){
  long key=Key(Mission,fleet);
  if(galaxies.TryGetValue(s.CombatControl,out var b)&&b.TryGetValue(key,out var a))return a;
  return s.AiViewBase!=null?Galaxy(s.AiViewBase.CombatControl).GetValueOrDefault(key):null;
 }
 static void CheckMission(GameState s,long key,int[] a){
  if((uint)(int)key>=(uint)s.nextFleetId||!EmpireIds.Valid(a[1])||a[Instruction]<0||a[Instruction]>SendCover||
    a[Requested]<-1||a[Requested]>=s.nextHexID||a[OrderedTo]<-1||a[OrderedTo]>=s.nextHexID||a[OrdersIssued]<0)
    throw new InvalidDataException("Fleet instructions");
 }
 static string BriefOrderText(int code)=>code switch{
  Depart=>"Proceed within reserves",Rendezvous=>"Regroup at supply base",RecoverAtDock=>"Repair at operational yard",
  OrderRetreat=>"Disengage to cover",AwaitConvoy=>"Endurance short · request relief",Cornered=>"No safe exit · evade",
  ResumeCourse=>"Repaired · relaunch",Alternate=>"Avoid reported danger",HoldPort=>"Stage for fuel, crew or repairs",
  LandArmy=>"Commit landing",SendFood=>"Relieve by convoy",WithdrawTroops=>"Evacuate troops",EnforceBlockade=>"Blockade before assault",
  SurveyFirst=>"Scout unknown defences",SendCover=>"Screen relief shipment",_=>"No current mission"};
 static string BriefStrategy(long[] x){
  string t=x[BriefOrder]>0?"\nFleet "+x[BriefFleet]+" · "+BriefOrderText((int)x[BriefOrder])+" · "+x[BriefRange]+" jumps / need "+x[BriefReserve]:"";
  return t+(x[GroundCall]>0?"\nPlanet "+x[LandingPlace]+" · "+BriefOrderText((int)x[GroundCall]):"");
 }
 static int[] Sortie(GameState s,short o,int f){
  var a=MissionOf(s,f);int generation=s.FleetGenerations.GetValueOrDefault(f);
  if(a!=null&&a[0]==generation&&a[1]==o){
   if(s.AiViewBase==null||Galaxy(s.CombatControl).ContainsKey(Key(Mission,f)))return a;
   a=(int[])a.Clone();Galaxy(s.CombatControl)[Key(Mission,f)]=a;return a;
  }
  a=new int[MissionWidth];a[0]=generation;a[1]=o;a[Requested]=a[OrderedTo]=a[DepotOfCall]=a[Relay]=-1;
  Galaxy(s.CombatControl)[Key(Mission,f)]=a;return a;
 }
 internal static int CashBuffer(int normal,AiContext c){
  if(c.Managed||!c.Player.IsAI)return normal;
  var p=c.Player;long gap=(long)p.EnergyExpense-p.EnergyIncome;
  if(gap<=0||p.Energy>=2*gap)return normal;
  return Math.Min(normal,200);
 }
 static int RecordCourse(GameState s,short o,int f,int[] a,int why,int dst){
  if(why!=a[Instruction]||dst!=a[OrderedTo])a[ReasonAt]=s.GameTick;
  a[Instruction]=why;a[OrderedTo]=dst;a[ReportAt]=s.GameTick;
  var x=Cabinet(s,o);x[BriefFleet]=f;x[BriefOrder]=why;x[BriefDestination]=dst;
  x[BriefRange]=a[RadiusLeft];x[BriefReserve]=a[Desired];x[BriefStamp]=s.GameTick;x[BriefPort]=a[DepotOfCall];
  return dst;
 }
 // Select among known, friendly sources. Only local denial and reports
 // from the observer enter forecasts. An unseen interception can still win.
 static int Haven(GameState s,short o,int here,AiTravelPlanner route,bool yard,int[] a){
  int best=-1,shortest=int.MaxValue;
  int home=s.Players[o].HomeHex;
  if(!yard&&HomeSupply(s,o,home)&&RouteRisk(s,o,home)<2){
   int d=route.Hops(s,o,here,home);if(d>=0){shortest=d;best=home;}
  }
  foreach(int id in s.ActiveBuildingIds){
   if(s.buildingStore.BuildingOwner[id]!=o||!BuildingHelpers.HasShipyardModule(s,id))continue;
   int hex=s.buildingStore.BuildingHexIndex[id];
   if(!yard&&hex!=home&&!(ForwardStock(s,o,hex)?[2]>0))continue;
   if(!OperationStaging.Capabilities(s,BaseHostKind.Station,id,o).Operational||RouteRisk(s,o,hex)>=2)continue;
   int d=route.Hops(s,o,here,hex);
   if(d>=0&&(d<shortest||d==shortest&&hex<best)){best=hex;shortest=d;}
  }
  a[SafeDistance]=best<0?-1:shortest;
  return best;
 }
 public static int FleetCourse(GameState s,short o,int f,int target){
  if(!Eligible(s,o)||PostOwner(s,FleetPost,f)!=o||(uint)target>=(uint)s.nextHexID)return -1;
  int here=s.fleetStore.ReadFleetHex(f);if((uint)here>=(uint)s.nextHexID)return -1;
  var a=Sortie(s,o,f);var r=Fleet(s,f);Service(s,f,r);
  if(a[Restoring]==0||a[Requested]<0)a[Requested]=target;
  int jumps=999,fatigue=0;bool watch=false;
  foreach(int unit in s.FleetMembers[f]){
   var rr=ShipStores(s,unit);if(rr==null)continue;
   jumps=Math.Min(jumps,rr[Bunker]/HopCost(s.unitStore.ReadType(unit)));
   fatigue=Math.Max(fatigue,rr[SleepDebt]);var crew=CrewOf(s,unit);
   if(crew!=null&&crew[OnWatch]*3<crew[Complement])watch=true;
  }
  int hp=(int)(s.fleetStore.ReadTotalHealth(f)*100L/Math.Max(1L,s.fleetStore.ReadTotalMaxHealth(f)));
  a[HullPct]=hp;a[RadiusLeft]=jumps;
  bool damage=hp<(a[Restoring]==2?88:55);
  bool tired=watch||fatigue>=(a[Restoring]>0?720:930);
  var route=new AiTravelPlanner();route.Reset(s,o);
  int goal=a[Requested],outbound=route.Hops(s,o,here,goal);
  int reserve=Math.Max(1,Doctrine(s,o,"Reserve",25)*Math.Min(6,Math.Max(1,outbound))/50);
  a[Desired]=outbound<0?0:outbound*2+reserve;
  bool low=jumps<a[Desired]||r[Ammo]<180||r[Parts]<150||tired;
  bool fight=CombatIntel.FleetInCombat(s,f);
  if(damage||low||outbound<0){
   a[Restoring]=damage?2:1;
   int safe=Haven(s,o,here,route,damage,a);a[DepotOfCall]=safe;
   if(fight){
    if(!Exit(s,o,f,here))return RecordCourse(s,o,f,a,Cornered,-1);
    return RecordCourse(s,o,f,a,OrderRetreat,OperationsNavigationRules.RetreatDestination(s,o,f,here));
   }
   if(safe==here)return RecordCourse(s,o,f,a,HoldPort,-1);
   if(safe<0||CombatIntel.JumpInhibited(s,here,o))return RecordCourse(s,o,f,a,AwaitConvoy,-1);
   // Give the tanker three months. A partial delivery may leave the
   // weakest hull dry. Use the same slower emergency drive and wear as a
   // manual jump, one safe step closer to a known port at a time.
   bool shortRange=a[SafeDistance]>jumps;
   if(shortRange&&(a[Instruction]!=AwaitConvoy||s.GameTick-a[ReasonAt]<180))
    return RecordCourse(s,o,f,a,AwaitConvoy,-1);
   int via=SafeHop(s,o,here,safe);if(via<0)return RecordCourse(s,o,f,a,AwaitConvoy,-1);
   if(shortRange){
    int left=route.Hops(s,o,via,safe);
    if(left<0||left>=a[SafeDistance])return RecordCourse(s,o,f,a,AwaitConvoy,-1);
    return RecordCourse(s,o,f,a,damage?RecoverAtDock:Rendezvous,via);
   }
   if(via!=route.NextHop(s,o,here,safe))safe=via;
   return RecordCourse(s,o,f,a,damage?RecoverAtDock:Rendezvous,safe);
  }
  bool resume=a[Restoring]>0;a[Restoring]=0;
  if(here!=goal&&outbound>1){
   int via=SafeHop(s,o,here,goal);
   if(via<0){a[Restoring]=1;return RecordCourse(s,o,f,a,AwaitConvoy,-1);}
   if(via!=route.NextHop(s,o,here,goal))return RecordCourse(s,o,f,a,Alternate,via);
  }
  return RecordCourse(s,o,f,a,resume?ResumeCourse:Depart,goal);
 }
 static bool OnScreen(GameState s,short o,int f){
  var a=MissionOf(s,f);
  if(a==null||a[0]!=s.FleetGenerations.GetValueOrDefault(f)||a[1]!=o||a[Instruction]!=SendCover||a[Relay]<0)return false;
  var bill=BillOfLading(s.AiViewBase??s,a[Relay]);
  return bill!=null&&bill[Waybill]==a[Promised]&&bill[1]==o&&bill[Stage]==Loading&&s.GameTick-a[LastMove]<480;
 }
 static void CoverHop(GameState s,CommandSystem cs,short o,int ship,int[] cargo,int here,int hop){
  if(!s.Players[o].IsAI||cargo[ConvoyMode]!=2)return;
  int best=-1,cost=int.MaxValue;
  foreach(var entry in s.FleetMembers){
   int f=entry.Key;
   if(entry.Value.Count==0||s.fleetStore.ReadFleetOwner(f)!=o||s.fleetStore.ReadFleetHex(f)!=here||
     s.fleetStore.ReadTotalFirepower(f)<=0||CombatIntel.FleetInCombat(s,f)||s.fleetStore.ReadIsRetreating(f))continue;
   var a=MissionOf(s,f);
   bool current=OnScreen(s,o,f);
   if(current&&a[Relay]!=ship||a!=null&&a[Restoring]>0&&a[0]==s.FleetGenerations.GetValueOrDefault(f))continue;
   int price=current?0:entry.Value.Count;
   if(price>cost||price==cost&&f>best)continue;
   bool fit=true;
   foreach(int unit in entry.Value){
    if(s.HasQueuedOrders(unit)||s.unitStore.ReadJumpRemainingTicks(unit)>0||s.unitStore.ReadTroopsCarried(unit)>0||Carries(s,unit)){fit=false;break;}
    var r=ShipStores(s,unit);if(r==null||r[Bunker]<360||r[Spare]<20||MagazinePercent(s,unit,r)<200){fit=false;break;}
   }
   if(fit){best=f;cost=price;}
  }
  if(best<0||FleetCourse(s,o,best,hop)!=hop)return;
  var plan=Sortie(s,o,best);plan[Relay]=ship;plan[Promised]=cargo[Waybill];
  plan[LastMove]=s.GameTick;plan[OrdersIssued]++;plan[ReviewAfter]=s.GameTick+24;
  RecordCourse(s,o,best,plan,SendCover,hop);cs.TryAddFleetJumpCommandSim(o,best,hop);
 }
 static int RequestRelief(GameState s,short o,int dest,int planet){
  if(s.AiViewBase!=null){
   var q=Cabinet(s,o);q[285]=dest+1;q[286]=planet;return 0;
  }
  if(convoys.TryGetValue(s.CombatControl,out var ids))
   foreach(int u in ids){var r=BillOfLading(s,u);if(r[1]==o&&r[Consignee]==dest)return r[Waybill];}
  var x=Cabinet(s,o);if(x[RequestTime]>s.GameTick&&x[RequestHex]==dest)return 0;
  x[RequestTime]=s.GameTick+60;x[RequestHex]=dest;
  if(RouteRisk(s,o,dest)>=2)return 0;
  for(int id=0;id<s.nextUnitID;id++){
   if(s.unitStore.Owner[id]!=o||!LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))||
     s.unitStore.ReadFleetId(id)>=0||s.HasQueuedOrders(id)||s.unitStore.ReadHex(id)==dest||Carries(s,id))continue;
   int from=s.unitStore.ReadHex(id);
   if(from<0||!PortOwned(s,o,from)||SafeHop(s,o,from,dest)<0)continue;
   int bill=DispatchStores(s,o,id,s.UnitGeneration(id),dest,planet,0,2);
   if(bill>0)return bill;
  }
  x[Unmet]=Math.Max(12L,x[Unmet]);return 0;
 }
 public static void Sail(CommandSystem cmd,short o,int f,int target,bool chain,GameState s){
  if(!Eligible(s,o)||!s.Players[o].IsAI||chain){cmd.TryAddFleetJumpCommand(o,f,target,chain);return;}
  if(PostOwner(s,FleetPost,f)!=o||OnScreen(s,o,f)&&!CombatIntel.FleetInCombat(s,f))return;
  var a=Sortie(s,o,f);
  if(a[ReviewAfter]>s.GameTick&&(a[Restoring]!=0||target==a[Requested]))return;
  int dst=FleetCourse(s,o,f,target);int here=s.fleetStore.ReadFleetHex(f);
  a[ReviewAfter]=s.GameTick+(a[Restoring]>0?24:8);
  if(a[Instruction]==AwaitConvoy){
   if(ForwardStock(s,o,here) is int[] local&&local[2]>0&&s.GameTick-local[8]<60)return;
   if(s.AiViewBase!=null)Cabinet(s,o)[287]=f+1;
   a[Promised]=RequestRelief(s,o,here,SurfacePort(s,o,here));return;
  }
  if(dst<0||dst==here||s.fleetStore.ReadIsRetreating(f))return;
  if(a[Instruction]==OrderRetreat)cmd.TryRetreatFleetCommand(o,f);
  else cmd.TryAddFleetJumpCommand(o,f,dst,chain);
  a[OrdersIssued]++;a[LastMove]=s.GameTick;
 }
 internal static void AssembleReady(CommandSystem cmd,short o,int main,List<int> ships,AiContext c){
  var s=c.State;int dest=s.fleetStore.ReadFleetHex(main);
  if(!c.Managed)foreach(int f in ships){
   if(OnScreen(s,o,f)||OnScreen(s,o,main))return;
   if(f==main||s.fleetStore.ReadFleetHex(f)==dest)continue;
   var a=MissionOf(s,f);
   if(a!=null&&a[Restoring]>0&&a[0]==s.FleetGenerations.GetValueOrDefault(f)&&a[1]==o)return;
   if(FleetCourse(s,o,f,dest)!=dest)return;
  }
  cmd.TryAddRendezvousMergeCommand(o,main,ships);
 }
 internal static void StaffSail(CommandSystem cmd,short o,int f,int target,bool chain,AiContext c){
  if(c.Managed)cmd.TryAddFleetJumpCommand(o,f,target,chain);else Sail(cmd,o,f,target,chain,c.State);
 }
 internal static void ReviewMissions(AiContext c){
  if(c.Managed||!c.Player.IsAI)return;
  if(c.AtWar&&c.Day%6==0)AssessColonies(c);
  var s=c.State;short o=c.Pid;
  foreach(int f in c.World.Fleets(o)){
   var a=MissionOf(s,f);
   if(a==null||a[1]!=o||a[0]!=s.FleetGenerations.GetValueOrDefault(f))continue;
   if(OnScreen(s,o,f)||a[Restoring]>0||a[OrdersIssued]>0&&a[ReviewAfter]>s.GameTick)c.World.BusyFleets.Add(f);
   if(a[Restoring]==0||a[ReviewAfter]>s.GameTick)continue;
   if(s.fleetStore.ReadIsRetreating(f)||!s.FleetMembers.TryGetValue(f,out var ships))continue;
   bool busy=false;
   foreach(int ship in ships)if(s.HasQueuedOrders(ship)||s.unitStore.ReadJumpRemainingTicks(ship)>0){busy=true;break;}
   if(!busy){Sail(c.Commands,o,f,a[Requested],false,s);c.World.BusyFleets.Add(f);}
  }
 }
 static void AssessColonies(AiContext c){
  var s=c.State;var baseState=s.AiViewBase??s;short o=c.Pid;
  if(!activeFronts.TryGetValue(baseState.CombatControl,out var planets))return;
  foreach(int p in planets){
   if(OccupationRules.PlanetController(s,p)!=o||s.planetStore.ReadInvasionTroops(p)<1)continue;
   var a=FrontAt(baseState,p);int hex=s.planetStore.HexIndex[p],home=c.Player.HomeHex;
   int garrison=s.planetStore.ReadGarrisonTroops(p);
   int link=SafeHop(s,o,home,hex);
   int days=a[Capital]+(a[Cut]>0?0:a[Port]);
   bool threatened=ReportedAssault(s,p)>garrison*2L;
   int action=LandingChoice(s,o,p,Math.Max(1,garrison),days,link);
   if(!threatened||action==SendFood){
    RequestRelief(s,o,hex,p);
    if(a[Cut]!=0&&a[Port]>0)Cabinet(s,o)[GroundCall]=SendFood;
   }
   for(int id=0;id<s.nextUnitID;id++){
    if(s.unitStore.Owner[id]!=o||s.unitStore.ReadType(id)!=14||!AtColony(s,p,o,id,s.UnitGeneration(id))||
      s.HasQueuedOrders(id)||c.World.BusyUnits.Contains(id))continue;
    int troops=s.unitStore.ReadTroopsCarried(id);
    if(threatened&&action==WithdrawTroops&&hex!=home&&SafeHop(s,o,hex,home)>=0){
     if(troops==0&&garrison>1)c.Commands.TryAddEmbarkTroopsCommand(o,id,p,Math.Min(garrison/2,InvasionSystem.TransportCapacity(14)));
     else if(troops>0){
      int f=s.unitStore.ReadFleetId(id);
      if(f>=0)Sail(c.Commands,o,f,home,false,s);else c.Commands.TryAddJumpCommand(o,id,home);
     }
    }else if(troops>0){
     // Reserves contesting a cut must use the same relief order as the player.
     if(a[Cut]!=0||a[March]>0){c.World.BusyUnits.Add(id);continue;}
     c.Commands.TryAddDisembarkTroopsCommand(o,id,p);
    }
    else continue;
    c.World.BusyUnits.Add(id);break;
   }
  }
 }
 public static int LandingChoice(GameState s,short o,int planet,int troops,int days,int link){
  if(!Eligible(s,o)||(uint)planet>=(uint)s.nextPlanetId||troops<1)return 0;
  int g=GroundEstimate(s,o,planet,2);bool own=OccupationRules.PlanetController(s,planet)==o;
  int act=own?(link<0||days<2?WithdrawTroops:SendFood):
   g<0?SurveyFirst:LandingRisk(s,o,troops,g+Math.Max(0,GroundEstimate(s,o,planet,5))/8,days)?LandArmy:
   link>=0&&days<6?SendFood:EnforceBlockade;
  var x=Cabinet(s,o);x[GroundCall]=act;x[LandingPlace]=planet;x[GroundStamp]=s.GameTick;return act;
 }
 // Readiness, the approach and touchdown are different decisions. A disputed
 // orbit need not prevent mustering. Commit transports under fire with cover,
 // or disembark an army that has already made it through to the system.
 internal static bool AssaultOrbit(bool clear,AiContext c,int hex){
  if(c.Managed||!c.Player.IsAI)return clear;
  var s=c.State;short o=c.Pid;
  for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++){
   if(s.planetStore.ColonizationStatus[p]!=0||GroundEstimate(s,o,p,0)<0)continue;
   short d=OccupationRules.PlanetController(s,p);
   if(d>=0&&d!=o&&AiHelpers.IsAtWar(s,o,d))return true;
  }
  return false;
 }
 internal static bool CoverApproach(bool clear,AiContext c,int hex,int carrier,int target){
  if(clear||c.Managed||!c.Player.IsAI)return clear;
  if(!AssaultOrbit(false,c,target))return false;
  var s=c.State;short o=c.Pid;
  int here=s.fleetStore.ReadFleetHex(carrier);
  if(!s.FleetMembers.TryGetValue(carrier,out var units))return false;
  bool loaded=false;
  foreach(int u in units)if(s.unitStore.ReadTroopsCarried(u)>0)loaded=true;
  if(!loaded)return false;
  int lead=-1,power=0;
  foreach(int f in c.World.Fleets(o)){
   if(s.fleetStore.ReadIsRetreating(f))continue;
   int location=s.fleetStore.ReadFleetHex(f);
   int guns=CombatIntel.FleetApproachFirepower(s,f);
   if(guns<=0)continue;
   if(location==hex)return true;
   if(f==carrier||c.World.BusyFleets.Contains(f)||OnScreen(s,o,f)||CombatIntel.FleetInCombat(s,f))continue;
   if(location!=here&&c.Travel.NextHop(s,o,location,hex)!=hex)continue;
   var plan=MissionOf(s,f);
   if(plan!=null&&plan[0]==s.FleetGenerations.GetValueOrDefault(f)&&plan[1]==o&&
     (plan[Restoring]!=0||plan[ReviewAfter]>s.GameTick))continue;
   if(guns<power||guns==power&&f>=lead||!s.FleetMembers.TryGetValue(f,out var members))continue;
   bool available=true;
   foreach(int u in members)if(c.World.IsBusy(s,u)||s.unitStore.ReadJumpRemainingTicks(u)>0||
      s.unitStore.ReadType(u)==14||LogisticsSystem.IsFreighterType(s.unitStore.ReadType(u))){available=false;break;}
   if(available){lead=f;power=guns;}
  }
  // The escort must actually arrive. A rejected order cannot open the lane.
  if(lead>=0){
   int mark=c.Mark();Sail(c.Commands,o,lead,hex,false,s);
   if(c.Accepted(mark))c.World.BusyFleets.Add(lead);
  }
  return false;
 }
 internal static void ReviewLanding(CommandSystem cmd,short o,int ship,int p,AiContext c){
  if(c.Managed||!c.Player.IsAI){cmd.TryAddInvadePlanetCommand(o,ship,p);return;}
  var s=c.State;int hex=s.planetStore.HexIndex[p],men=0;
  foreach(int id in c.World.Units(o))if(s.unitStore.ReadType(id)==14&&InvasionRules.CarrierSystem(s,id)==hex&&s.unitStore.ReadCurrentHealth(id)>0&&!InvasionRules.CarrierInTransit(s,id))
   men+=s.unitStore.ReadTroopsCarried(id);
  var r=ShipStores(s,ship);if(r==null)return;
  int days=Math.Min(r[Bunker]/90,LandingStores(r))+(ForwardStock(s,o,hex)?[6]??0);
  int link=SafeHop(s,o,s.Players[o].HomeHex,hex);
  int task=LandingChoice(s,o,p,men,days,link);
  // A survey charts the surface but need never reveal a garrison. At the
  // next assault window, risk a landing against a reinforced planning
  // reserve. Stagger by world so separate fronts cannot reset one timer.
  // Native Land has already checked war and assembled
  // sufficient carriers. Reinforcements can follow an existing beachhead.
  if(task==SurveyFirst&&GroundEstimate(s,o,p,0)>=0){
   bool reinforcing=s.planetStore.InvasionOwner[p]==o;
   int reserve=ExpectedGuard(c,p)+ExpectedMilitia(s.planetStore,p,c);
   int fleet=s.unitStore.ReadFleetId(ship);
   bool window=fleet>=0&&CombatIntel.FleetInCombat(s,fleet)||((long)s.GameTick+p*7L)%30<12;
   if(reinforcing&&days>=3||window&&LandingRisk(s,o,men,reserve+reserve/4,days))task=LandArmy;
   else if(days<6&&link>=0)task=SendFood;
   Cabinet(s,o)[GroundCall]=task;
  }
  if(task==LandArmy)cmd.TryAddInvadePlanetCommand(o,ship,p);
  else if(task==SendFood)RequestRelief(s,o,hex,-1);
  else if(task==EnforceBlockade&&BombardmentRules.ActiveOn(s,p)==BombardMode.Stop){
   foreach(int f in c.World.Fleets(o))if(s.fleetStore.ReadFleetHex(f)==hex&&BombardmentRules.Strength(s,f)>0&&!CombatIntel.FleetInCombat(s,f)){
    cmd.TryAddBombardPlanetCommand(o,f,p,1);break;
   }
  }
 }
}
