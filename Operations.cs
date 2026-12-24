using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;
public static partial class Navy {
 // Fleet summaries are derived from the current roster. Only magazines and
 // physical depot balances can pay for a shot or replenish a hull.
 const int Fuel=2,Ammo=3,Parts=4,Strength=5,Here=6,LastX=7,LastY=8,Spent=9,Day=10,Stores=11,Order=12,Loss=13,Reserve=14,Radius=15,Goal=16,Until=17,Mode=18,Trip=19,Anchor=20,First=21,Out=22,Reason=23,ShipCount=24;
 static long[] Fleet(GameState s,int f){
  var d=World(s.CombatControl);
  int gen=s.FleetGenerations.GetValueOrDefault(f),owner=s.fleetStore.ReadFleetOwner(f);
  if(!d.TryGetValue(~f,out var p)||p[0]!=gen||p[1]!=owner){
   p=new long[FleetFields];d[~f]=p;p[0]=gen;p[1]=owner;p[Fuel]=p[Ammo]=p[Parts]=1000;p[Here]=-1;p[Day]=-1;p[Goal]=-1;
   p[Strength]=s.fleetStore.ReadTotalHealth(f);p[ShipCount]=s.fleetStore.ReadShipCount(f);
  }
  if(p.Length<FleetFields){Array.Resize(ref p,FleetFields);d[~f]=p;}
  return p;
 }
 public static void Freight(CommandSystem cs,short owner,int unit,int to,bool chain,GameState s){
  var u=s.unitStore;
  int from=u.ReadHaulSourceHex(unit),here=u.ReadHex(unit),gen=s.UnitGeneration(unit);
  var bill=BillOfLading(s,unit);
  if(bill!=null&&bill[Stage]==Loading){
   if(here!=bill[Consignee]||!ReceiveStores(s,owner,unit,gen,bill[Waybill],here))return;
  }
  if(here==from&&to!=from&&DispatchStores(s,owner,unit,gen,to,SurfacePort(s,owner,to),0,0)>0){
   if(RouteRisk(s,owner,to)>=2)return;
   to=SafeHop(s,owner,here,to);if(to<0)return;
  }
  cs.TryAddJumpCommandSim(owner,unit,to,chain);
 }
 static bool Manifest(GameState s,short owner,int f,int here,int mode,int target,int home){
  bool received=false;
  if(mode!=2&&mode!=7)return false;
  foreach(int id in s.FleetMembers[f]){
   if(!LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))||s.unitStore.ReadCurrentHealth(id)<=0||s.unitStore.ReadHex(id)!=here)continue;
   int gen=s.UnitGeneration(id);var r=BillOfLading(s,id);
   if(r!=null&&r[Stage]==Loading)ReceiveStores(s,owner,id,gen,r[Waybill],here);
   if(mode==2&&here==home&&home!=target&&!Carries(s,id)&&!(r!=null&&r[0]==gen&&r[Stage]==Received&&r[Consignee]==home&&r[Arrival]==s.GameTick))DispatchStores(s,owner,id,gen,target,SurfacePort(s,owner,target),0,1);
   if(here==target&&r!=null&&r[0]==gen&&r[1]==owner&&(r[Consignee]==target&&r[Stage]==Received||r[Stage]==Loading&&r[FilledAt]>0))received=true;
  }
  return received;
 }
 static int Doctrine(GameState s,short owner,string field,int fallback){
  if(!s.Players.TryGetValue(owner,out var who))return fallback;
  return PreferenceScore(PreferenceOf(s,owner),field,Set(who.FactionId+"."+field,FieldCustom(who.FactionId,field,fallback),0,100));
 }
 public static void Salvo(GameState s,List<WeaponMount> mounts){
  foreach(var m in mounts){
   if(m.Unit<0)continue;
   if(Mounts(s.CombatControl).TryGetValue(m.Key,out var gun)&&gun[LeftM]>0)continue;
   int f=s.unitStore.ReadFleetId(m.Unit);if(f<0)continue;
   if(Ledger(s.CombatControl).TryGetValue(m.Unit,out var hull))Campaign(s,hull);
  }
 }
 public static void Service(GameState s,int f,long[] p)=>ReadFleetStores(s,f,p);
 public static int Intent(string name){
  string w=name.Trim().Split(' ')[0].ToUpperInvariant();
  if(w=="RENDEZVOUS")return 1;if(w=="ESCORT")return 2;if(w=="PATROL")return 3;
  if(w=="RAID")return 4;if(w=="BLOCKADE")return 5;if(w=="HOLD")return 6;
  if(w=="RESUPPLY")return 7;if(w=="REPAIR")return 8;return 0;
 }
 static int Rule(string[] words,string key,int fallback,int max){
  foreach(var token in words)if(token.StartsWith(key+"=",StringComparison.OrdinalIgnoreCase)&&int.TryParse(token.Substring(key.Length+1),out int n))return Math.Clamp(n,0,max);
  return Math.Clamp(fallback,0,max);
 }
 // Each simulation worker keeps only scratch arrays between retreat checks.
 // Never retain a campaign, access snapshot or previous route decision.
 static readonly System.Threading.ThreadLocal<AiTravelPlanner> exitChecks=new();
 static bool Exit(GameState s,short owner,int fleet,int hex){
  if(s.nextHexID<2||CombatIntel.JumpInhibited(s,hex,owner))return false;
  int home=OperationsNavigationRules.RetreatDestination(s,owner,fleet,hex);
  if(home<0||home>=s.nextHexID||home==hex||!Core.Fleet.FleetHomeBase.Holds(s,owner,home))return false;
  var route=exitChecks.Value??=new AiTravelPlanner();
  route.Reset(s,owner);
  try{return !route.NoWay(s,owner,hex,home);}
  finally{route.Reset(s,owner);route._state=null;}
 }
 static bool Live(GameState s,int f,long[] p){
  if(p[Order]<=0||!s.MilitarySupply.Operations.TryGetValue((int)p[Order],out var o)||o.Phase!=OperationPhase.Active||o.Revision!=p[26])return false;
  foreach(var g in o.Forces)if(!g.Transport&&g.Id==f&&!g.Diverted&&MilitaryOperationRules.ForceExists(s,o.Owner,g))return true;
  return false;
 }
 public static int Destination(int op,int here,int home,int target,bool recall,ref long leg){
  if(recall||op==7||op==8)return home;
  if(op==3||op==4){
   if(here==target)leg=1;
   else if(here==home&&op==3)leg=0;
   return leg>0?home:target;
  }
  return target;
 }
 public static OperationPhase Plan(OperationPhase phase,MilitaryOperation o,GameState s,CommandSystem cs){
  if(phase!=OperationPhase.Active||o.Objective==OperationObjective.InvadePlanet)return phase;
  int mode=Intent(o.Name);if(mode==0)return phase;
  var cap=OperationStaging.Capabilities(s,o.BaseKind,o.BaseId,o.Owner);
  if(!cap.Operational||OperationStaging.Get(s,o.BaseKind,o.BaseId)?.Serial!=o.BaseSerial)return phase;
  int home=cap.Hex;var tokens=o.Name.Split(' ');int loss=Rule(tokens,"L",Set("Losses",25,0,100),100);
  int reserve=Rule(tokens,"F",Doctrine(s,o.Owner,"Reserve",Set("Reserve",25,0,100)),100);
  int pursuit=Rule(tokens,"P",PreferenceScore(PreferenceOf(s,o.Owner),"Pursuit",Set("Pursuit",60,0,300)),300);
  bool recall=false,ready=true;int cargo=-1,slow=-1,slowest=int.MaxValue,count=0,lowest=1000,gun=1000,parts=1000;
  int trained=100,missing=0;
  int eta=0,brake=0,arrived=0;long convoy=-1;
  var path=new AiTravelPlanner();path.Reset(s,o.Owner);
  foreach(var g in o.Forces){
   if(g.Diverted||!MilitaryOperationRules.ForceExists(s,o.Owner,g)){g.Diverted=true;continue;}
   int loc=MilitaryOperationRules.ForceHex(s,g);
   if(g.Transport){cargo=loc;continue;}
   int f=g.Id;var p=Fleet(s,f);Service(s,f,p);
   if(p[Order]!=o.Id||p[26]!=o.Revision){
    p[Order]=o.Id;p[Mode]=mode;p[26]=o.Revision;p[29]=home;p[30]=0;p[First]=Math.Max(1,s.fleetStore.ReadTotalHealth(f));p[Trip]=p[Out]=0;p[Anchor]=-1;
   }
   p[Loss]=loss;p[Reserve]=reserve;p[Radius]=pursuit;
   if(p[Fuel]<reserve*10||p[Ammo]<60||s.fleetStore.ReadTotalHealth(f)*100L<p[First]*(100-loss))p[Out]=1;
   if(loc==home&&p[Fuel]>=Math.Min(1000,reserve*10+100)&&p[Ammo]>=250&&s.fleetStore.ReadTotalHealth(f)*100L>=p[First]*(100-loss))p[Out]=0;
   if(p[Out]>0)recall=true;
   lowest=Math.Min(lowest,(int)p[Fuel]);gun=Math.Min(gun,(int)p[Ammo]);parts=Math.Min(parts,(int)p[Parts]);
   foreach(int id in s.FleetMembers[f]){
    var crew=CrewOf(s,id);
    if(crew!=null){trained=Math.Min(trained,CrewQuality(crew));missing+=Missing(crew);}
    int speed=s.unitStore.ReadSpeed(id);
    if(speed<slowest){slow=id;slowest=speed;brake=Ramp(s,id)*speed/8;}
    if(LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))){cargo=loc;convoy=f;}
   }
  }
  string issue="";bool combat=false,landed=false;int target=o.TargetHex;
  if(mode==2&&cargo<0){issue="No cargo assigned";recall=true;}
  foreach(var g in o.Forces){
   if(g.Diverted)continue;
   int here=MilitaryOperationRules.ForceHex(s,g);count++;
   int dst=recall||mode>=7?home:target;
   if(!g.Transport){
    int f=g.Id;var p=Fleet(s,f);
    if(!s.Players[o.Owner].IsAI&&p[Goal]!=target&&target>=0)FleetCourse(s,o.Owner,f,target);
    dst=Destination(mode,here,home,target,recall,ref p[Trip]);
    if(mode==2&&!recall&&cargo>=0&&convoy!=f&&here!=cargo&&here!=target)dst=cargo;
    if(mode==2&&convoy>=0&&convoy!=f&&!recall&&here==cargo&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&
       FleetBattleOrders.CanSet(s,o.Owner,f,(int)FleetBattleOrderKind.Protect,(int)convoy))
     cs.TryAddSetFleetBattleOrderCommand(o.Owner,f,(int)FleetBattleOrderKind.Protect,(int)convoy);
    p[Goal]=dst;
    if(here!=p[Anchor]){
     var at=LocalSpace.Fleet(s.fleetStore,f);p[Anchor]=here;p[27]=at.X;p[28]=at.Y;
    }
    if(CombatIntel.FleetInCombat(s,f)){
     combat=true;
     if(recall&&Exit(s,o.Owner,f,here)&&!s.fleetStore.ReadIsRetreating(f)&&s.GameTick-g.LastOrderTick>=20){cs.TryRetreatFleetCommand(o.Owner,f);g.LastOrderTick=s.GameTick;}
     continue;
    }
    if(here!=dst){
     int ticks=path.ArrivalTicks(s,o.Owner,f,dst);
     if(ticks==int.MaxValue){issue="Route cut / change base";ready=false;continue;}
     eta=Math.Max(eta,ticks);
    }
   }
   bool jumping=false;foreach(int unit in MilitaryOperations.Units(s,g))if(s.unitStore.ReadJumpRemainingTicks(unit)>0)jumping=true;
   if(!g.Transport&&g.Id==convoy&&cargo==here&&!jumping)landed|=Manifest(s,o.Owner,g.Id,here,mode,target,home);
   if(here==dst&&!jumping){arrived++;continue;}
   ready=false;
   if(!jumping&&(g.OrderedHex!=dst||s.GameTick-g.LastOrderTick>=40)){
    cs.QueueOperationOrder(o,g,dst,false);g.OrderedHex=dst;g.LastOrderTick=o.LastOrderTick=s.GameTick;
   }
  }
  if(count==0)issue="All forces diverted";
  if(combat)ready=false;
  string status=issue!=""?issue:recall?"Recall / reserves or losses":combat?"Engaged":ready?"On station":"Under way";
  if(mode==2&&ready&&!recall&&cargo==target){
   status=landed?(Cabinet(s,o.Owner)[Due]>0&&Cabinet(s,o.Owner)[Bill]==2?"Oxygen loaded / RESUPPLY to return":"Cargo delivered"):convoy<0?"Transport escorted":"No receipt / check stocks";

  }
  if(mode==8&&ready)status="At base / shipyard needed";
  if(mode==7&&ready)status=lowest<1000||gun<1000||parts<1000?"Waiting for freight":"Stores full";
  if(mode==1&&ready&&count>0||mode==4&&ready&&arrived>0&&target!=home&&o.Forces.Count>0&&MilitaryOperationRules.ForceExists(s,o.Owner,o.Forces[0])&&MilitaryOperationRules.ForceHex(s,o.Forces[0])==home){
   o.Phase=OperationPhase.Paused;o.Revision++;status=mode==1?"Rendezvous complete":"Raid returned";
  }
  var depot=ForwardStock(s,o.Owner,target);
  string inbound=depot==null?"No forward stores":"Crates "+(depot[2]+depot[3]+depot[4]+depot[5]+depot[6])+" / last #"+depot[9]+" "+(s.GameTick-depot[8])+"t ago";
  o.Status=$"{status} {arrived}/{count} | F{lowest/10} A{gun/10} R{parts/10} | Crew {trained}% / short {missing} specialists | {inbound} | ETA {eta}-{eta+Math.Max(1,brake)}t / #{slow} brake {brake}";
  return OperationPhase.Paused;
 }
 public static ShipCombatRole Fit(ShipCombatRole role,GameState s,int id){
  if(role!=ShipCombatRole.Artillery)return role;
  int shortCount=0,longCount=0;
  foreach(var col in s.unitStore.EquipmentWeapons){
   if(!DefinitionRegistry.Techs.TryGetValue(col[id],out var t)||t.IsPointDefense||t.IsBioDispersalBay||!LoadoutHelper.IsComponentTech(t.TechId,5))continue;
   if(CombatRange.WeaponRange(t)>80)longCount++;else shortCount++;
  }
  return shortCount>0&&shortCount>=longCount?ShipCombatRole.Auto:role;
 }
 public static AiFleetCombatPlan Command(AiFleetCombatPlan plan,GameState s,short owner){
  // A nearby friendly station is cover, not a standing order to pin every
  // mobile warship. Keep manually issued orders and convoy cover separate.
  if(plan.Order==FleetBattleOrderKind.Hold&&plan.Style==FleetCombatStyle.StandOff&&!plan.Retreat)
   plan=plan with{Order=FleetBattleOrderKind.Auto,Style=FleetCombatStyle.Auto,Target=-1,Reason="Manoeuvre under station cover"};
  var choice=DoctrinePlan(plan,s,owner);
  // Named missions, escorts, withdrawals and siege orders retain their
  // objective. Open ship combat uses the same Auto pilots as a human fleet.
  if(choice.Retreat||choice.Order!=FleetBattleOrderKind.Auto||choice.Priority==FleetTactic.Siege)return choice;
  return choice with{Formation=10,Style=FleetCombatStyle.Auto};
 }
 static AiFleetCombatPlan DoctrinePlan(AiFleetCombatPlan plan,GameState s,short owner){
  int f=plan.Fleet,hex=s.fleetStore.ReadFleetHex(f);
  if(!s.Players.TryGetValue(owner,out var who)||who.IsCrisis||hex<0)return plan;
  bool escape=Exit(s,owner,f,hex);
  int escort=Doctrine(s,owner,"Escort",45),risk=Doctrine(s,owner,"Risk",50),concentration=Doctrine(s,owner,"Concentration",55);
  bool mixed=false,close=false,longGun=false,cargo=false;
  int slow=999,ramp=0;
  foreach(int id in s.FleetMembers[f]){
   int r=FleetCombatGroups.PreferredRange(s,id);
   close|=r<=32;longGun|=r>32;cargo|=LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id));
   slow=Math.Min(slow,s.unitStore.ReadSpeed(id));ramp=Math.Max(ramp,Ramp(s,id));
  }
  mixed=close&&longGun;
  // Speed, stopping time and lateral dispersion refer to our own force.
  long dispersion=0;
  var centre=LocalSpace.Fleet(s.fleetStore,f);
  if(FleetCombatGroups.Active(s,f))foreach(int id in s.FleetMembers[f]){
   var pos=LocalSpace.Unit(s.unitStore,id);
   dispersion=Math.Max(dispersion,Len(pos.X-centre.X,pos.Y-centre.Y)/U);
  }
  long braking=Math.Max(1,slow)*ramp/8;
  var deployment=MissionOf(s,f);
  if(deployment!=null&&deployment[0]==s.FleetGenerations.GetValueOrDefault(f)&&deployment[1]==owner&&deployment[Restoring]>0){
   if(escape)return plan with{Retreat=true,Reason="Extract depleted force to safe port"};
   return plan with{Retreat=false,Style=FleetCombatStyle.Evasive,Reason="No safe exit / conserve reserves"};
  }
  if(plan.Retreat&&escape)return plan;
  if(escape&&plan.Style==FleetCombatStyle.Charge&&dispersion>braking+100-concentration)
   plan=plan with{Style=FleetCombatStyle.Screen,Order=FleetBattleOrderKind.Auto,Target=-1,Formation=4,Reason="Wait for the supporting wing"};
  if(plan.Retreat&&!escape)plan=plan with{Retreat=false,Style=FleetCombatStyle.Evasive,Reason="Withdrawal route lost / preserve hulls"};
  if(cargo)return plan with{Style=FleetCombatStyle.Screen,Priority=FleetTactic.Screen,Order=FleetBattleOrderKind.Hold,Formation=5,Reason="Cargo cover takes priority"};
  if(FleetBattleOrders.IsProtect(plan.Order))return plan with{Formation=5};
  if(!escape&&(plan.Style==FleetCombatStyle.Charge||plan.Style==FleetCombatStyle.SwarmOrbit||FleetBattleOrders.IsFlank(plan.Order))){
   plan=plan with{Style=FleetCombatStyle.Auto,Order=FleetBattleOrderKind.Auto,Priority=FleetTactic.Screen,Target=-1,Reason="No exit / keep the firing line"};
  }
  int response=Response(s,f);
  if(response==Press)return plan with{Style=FleetCombatStyle.Charge,Order=FleetBattleOrderKind.Auto,Formation=10,Target=-1,Reason="Pursue within weapons support"};
  if(response==Displace||response==Leave)return plan with{Style=FleetCombatStyle.Evasive,Order=FleetBattleOrderKind.Auto,Formation=4,Target=-1,Reason=response==Leave?"Withdraw to friendly space":"No safe exit / cover damaged ships"};
  if(response==Recover)return plan with{Style=FleetCombatStyle.Screen,Order=FleetBattleOrderKind.Auto,Formation=4,Target=-1,Reason="Break pursuit / regain firing position"};
  if(mixed&&!escape&&plan.Order==FleetBattleOrderKind.Auto&&plan.Style!=FleetCombatStyle.Evasive)
   return plan with{Style=FleetCombatStyle.Screen,Priority=FleetTactic.Screen,Formation=dispersion<Math.Max(100,braking+85)?10:4,Spacing=concentration>=65?0:1,Reason="No safe retreat / mobile screen around the main battery"};
  if(mixed&&plan.Order==FleetBattleOrderKind.Auto&&plan.Style==FleetCombatStyle.Screen){
   plan=plan with{Style=FleetCombatStyle.Auto,Formation=escort>=60?4:7,Spacing=concentration>=65?0:1,Reason="Mixed battery / preserve overlapping ranges"};
  }else if(plan.Style==FleetCombatStyle.StandOff)plan=plan with{Formation=7};
  if(plan.Style==FleetCombatStyle.Charge&&risk<45)plan=plan with{Style=FleetCombatStyle.Auto,Order=FleetBattleOrderKind.Auto,Target=-1,Reason="Risk limit / decline pursuit"};
  if(plan.Order==FleetBattleOrderKind.Auto&&!plan.Retreat&&close&&
     (plan.Style==FleetCombatStyle.SwarmOrbit||plan.Style==FleetCombatStyle.Charge||
      plan.Style==FleetCombatStyle.Auto&&(!longGun||risk>=60))&&dispersion<Math.Max(85,braking+70))
   plan=plan with{Formation=10,Reason="Release manoeuvring ships to intercept"};
  if(s.CombatControl.FormationReviews.TryGetValue(f,out int review)&&s.GameTick<review&&plan.Style!=FleetCombatStyle.Evasive&&plan.Order==FleetBattleOrderKind.Auto&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto){
   plan=plan with{Style=(FleetCombatStyle)s.fleetStore.ReadFleetCombatStyle(f),Formation=CombatFormations.Get(s,f).Layout,Spacing=CombatFormations.Get(s,f).Spacing,Reason="Maintain station through turn / brake interval"};
  }
  return plan;
 }
 public static int Threshold(int original,GameState s,short owner)=>Math.Clamp(Doctrine(s,owner,"Retreat",original/10)*10,0,980);
 static LocalPoint PatrolLimit(GameState s,int fleet,LocalPoint nav,LocalPoint pos){
  var d=World(s.CombatControl);if(!d.TryGetValue(~fleet,out var p)||!Live(s,fleet,p)||p[Anchor]!=s.fleetStore.ReadFleetHex(fleet))return nav;
  long limit=p[Radius]*U;
  if(p[Mode]==2||p[Mode]==5||p[Mode]==6||p[Out]>0)limit=Math.Min(limit,12*U);
  var offset=Limit(nav.X-p[27],nav.Y-p[28],limit);
  return new LocalPoint(p[27]+offset.X,p[28]+offset.Y);
 }
}
