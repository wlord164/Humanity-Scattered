using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // A passenger liner shares the native traveller slot at its origin.
 // A merchant has a separate bill per receiving colony. No presentation
 // entity owns passengers, stores, piracy rolls or fees.
 const int LineShip=25,Packet=26,RaidZone=27,ShipWidth=22;
 const int HomeStamp=0,ClientId=1,FromWorld=2,ToWorld=3,EndStamp=4,NowAt=5,
  Waypoint=6,Departure=7,NextStop=8,Security=9,FreightCount=10,PolicyNumber=11,
  TravelState=12,BadCalls=13,SailingNo=14,Tries=15,LastStop=16,Passenger=17,
  CargoSupport=18,Homeward=19,Company=20;
 const int PolicyMode=302,Sailings=303,PassengersOut=304,SettledTravellers=305,MissingPeople=306,
  FoodLoaded=307,FoodAtDock=308,FoodMissing=309,FreightFees=310,ServiceCost=311,Dividend=312,
  RouteClosures=313,RaidsSeen=314,ProtectedRuns=315,Repatriated=316,LastHarbour=317,
  LastShip=318,OperatingReserve=319,ReliefFocus=320,CivicOrders=321,CivicResult=322,RepairBudget=323,
  Underwriter=324,ArrivalsBySea=325,PassengersWaiting=326;
 static readonly ConditionalWeakTable<CombatControlState,SortedSet<long>> sailings=new();
 public static int[] Vessel(GameState s,int berth,bool passenger)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(passenger?Packet:LineShip,berth));
 static void CheckShip(GameState s,long key,int[] a){
  if(key>>48==RaidZone){
   if((uint)(int)key>=(uint)s.nextHexID||(uint)a[0]>95||a[1]<0)throw new InvalidDataException("Privateering");
   return;
  }
  if(!EmpireIds.Valid(a[ClientId])||(uint)a[FromWorld]>=(uint)s.nextPlanetId||(uint)a[ToWorld]>=(uint)s.nextPlanetId||
   (uint)a[NowAt]>=(uint)s.nextHexID||(uint)a[TravelState]>4||(uint)a[FreightCount]>4||(uint)a[Passenger]>1||
   (int)key!=(key>>48==Packet?a[FromWorld]:a[ToWorld]))throw new InvalidDataException("Civilian vessel");
 }
 static void RestoreShipping(CombatControlState c,Dictionary<long,int[]> book){
  sailings.Remove(c);
  foreach(var kv in book){
   long t=kv.Key>>48;
   if(t!=LineShip&&t!=Packet)continue;
   var a=kv.Value;
   if(a[HomeStamp]!=book[PageKey(a[FromWorld])][BodyIndex(a[FromWorld])+BirthSeed]||
      a[EndStamp]!=book[PageKey(a[ToWorld])][BodyIndex(a[ToWorld])+BirthSeed])throw new InvalidDataException("Stale vessel");
   if(a[TravelState]==1)sailings.GetOrCreateValue(c).Add(kv.Key);
  }
 }
 static bool CivilPort(GameState s,int p,short o){
  if((uint)p>=(uint)s.nextPlanetId||s.planetStore.Owner[p]!=o||s.planetStore.ColonizationStatus[p]!=0||
   !Receives(s,p,o,2)||Interdicted(s,o,s.planetStore.HexIndex[p]))return false;
  var a=Network(s,p);if(a==null)return true;
  return Traverse(s,p,o,-1,2,0,CarrierMode(OriginType(s,p)),true,-1)[0]>=0||
   (OriginType(s,p)==3&&a[Heat]==0||OriginType(s,p)==7&&a[AirFilters]==0)&&a[Severed]==0&&a[ControlBase]==o;
 }
 static bool Shelter(GameState s,short o,int q,bool forced,int own=0){
  if((uint)q>=(uint)s.nextPlanetId)return false;
  int reserved=Math.Max(0,PopulationMigration.Incoming(s,q)-own);
  return forced?PopulationMigration.MayShelter(s,o,q)&&PopulationMigration.RefugeeDestinationBlock(s,q,reserved)==MigrationBlock.None:
   PopulationMigration.MayReceive(s,o,q)&&PopulationMigration.DestinationBlock(s,q,s.planetStore.Owner[q],reserved)==MigrationBlock.None;
 }
 public static bool ShipOrder(GameState s,short o,int p,int q,bool people){
  if(s.AiViewBase!=null||!Eligible(s,o)||p==q||(uint)p>=(uint)s.nextPlanetId||(uint)q>=(uint)s.nextPlanetId)return false;
  var ps=s.planetStore;var x=Cabinet(s,o);bool emergency=x[PolicyMode]==2;
  if(!CivilPort(s,p,o)||!CivilPort(s,q,ps.Owner[q])||!MilitaryOperations.KnownSystem(s,o,ps.HexIndex[q]))return false;
  bool danger=Emergency(s,o,p);
  if(people){
   if(!PopulationMigration.Eligible(s,p,o)||!PopulationMigration.MigrationOpen(s,o)||ps.ReadMigrationDestination(p)>0||
    ps.ReadMigrationCooldown(p)>0||ps.ReadPopulation(p)<=(danger?1:5)||!Shelter(s,o,q,danger))return false;
   if(!danger&&PopulationMigration.SourceBlock(s,p)!=MigrationBlock.None)return false;
  }else if(ps.Owner[q]!=o||x[PolicyMode]==3||FrontAt(s,q)?[Capital]>=12)return false;
  if(!BookPassage(s,o,p,q,people,false,emergency||danger))return false;
  if(people){
   ps.Population[p]--;PopulationRaces.Departed(s,p);ps.WorkingPops[p]=Math.Min(ps.ReadPopulation(p),ps.ReadMaxJobSlots(p));
   ps.MigrationOwner[p]=PopulationMigration.PackOwner(o,danger);ps.MigrationDestination[p]=q+1;
   ps.MigrationMonths[p]=PopulationMigration.Passage(o,ps.Owner[q]);ps.MigrationCooldown[p]=2;
   if(danger)Notice(s,p,0,o,Flight,1);
  }
  return true;
 }
 static bool Emergency(GameState s,short o,int p){
  var r=Returns(s,o,p);
  return PopulationMigration.RefugeeSource(s,p)||r!=null&&s.GameTick-r[DateSent]<240&&
    (r[WorksLoss]>r[Reopened]||ArmyAt(s,p)?[Invader]>=0||s.planetStore.ReadFoodStress(p)>0);
 }
 static bool BookPassage(GameState s,short o,int p,int q,bool people,bool native,bool urgent){
  var ps=s.planetStore;int from=ps.HexIndex[p],to=ps.HexIndex[q];long key=Key(people?Packet:LineShip,people?p:q);
  var book=Galaxy(s.CombatControl);var prior=book.GetValueOrDefault(key);
  if(prior!=null&&(prior[TravelState]==1||!native&&prior[NextStop]>s.GameTick&&prior[ClientId]==o))return false;
  int step=SafeHop(s,o,from,to);if(step<0)return false;
  var x=Cabinet(s,o);var nation=s.Players[o];
  int contractor=(int)x[Underwriter],cover=x[PolicyMode]==1||people&&x[PolicyMode]==2?1:0;
  int fee=2+cover*4+contractor,food=people?0:4;
  int climate=OriginType(s,q),support=!people&&(climate==3||climate==7)?2:0;
  if(native&&nation.Energy<fee){fee=0;cover=0;contractor=0;}
  if(nation.Energy<fee+(climate==3?support:0)||nation.Alloy<(climate==7?support:0)||nation.Food<food)return false;
  nation.Energy-=fee;if(climate==3)nation.Energy-=support;if(climate==7)nation.Alloy-=support;
  nation.Food-=food;s.Players[o]=nation;
  x[FoodLoaded]+=food;x[FreightFees]+=fee;x[OperatingReserve]+=fee;
  if(people){x[PassengersOut]++;x[PassengersWaiting]++;}
  int charge=Math.Min(fee,1+4*cover);x[OperatingReserve]-=charge;x[ServiceCost]+=charge;
  var a=new int[ShipWidth];a[HomeStamp]=LayoutSeed(s,p,0);a[EndStamp]=LayoutSeed(s,q,0);
  a[ClientId]=o;a[FromWorld]=p;a[ToWorld]=q;a[NowAt]=from;a[Waypoint]=step;a[Departure]=s.GameTick;
  a[NextStop]=s.GameTick+(people&&urgent?6:12);a[LastStop]=from;a[TravelState]=1;a[Passenger]=people?1:0;
  a[FreightCount]=food;a[CargoSupport]=support;a[Security]=cover;a[Company]=contractor;
  a[SailingNo]=checked((int)++x[Sailings]);a[PolicyNumber]=cover>0?a[SailingNo]:0;
  book[key]=a;sailings.GetOrCreateValue(s.CombatControl).Add(key);
  x[LastHarbour]=q+1;x[LastShip]=a[SailingNo];return true;
 }
 public static int Piracy(GameState s,int hex){
  var z=Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(RaidZone,hex));
  return z==null?0:Math.Max(0,z[0]-Math.Max(0,s.GameTick-z[1])/15);
 }
 static bool Ambush(GameState s,int[] a,int hex,short o){
  var table=Galaxy(s.CombatControl);long key=Key(RaidZone,hex);
  if(!table.TryGetValue(key,out var z)){z=new int[3];table.Add(key,z);}
  int patrol=0;
  foreach(var pair in s.FleetMembers){
   int fleet=pair.Key;if(s.fleetStore.ReadFleetOwner(fleet)!=o||s.fleetStore.ReadFleetHex(fleet)!=hex||s.fleetStore.ReadIsRetreating(fleet))continue;
   if(s.fleetStore.ReadTotalFirepower(fleet)>0){patrol=32;break;}
  }
  int exposure=Piracy(s,hex)+(s.hexStore.HexOwner[hex]<0?8:2);
  int roll=(int)((uint)Scatter(Scatter(a[HomeStamp],a[SailingNo]),s.GameTick^hex)%100);
  var x=Cabinet(s,o);
  bool lost=roll<exposure-patrol-a[Security]*60-a[Company]*5;
  if(roll<exposure){x[RaidsSeen]++;if(!lost)x[ProtectedRuns]++;}
  z[0]=Math.Clamp(exposure+(lost?12:0)-patrol/2-a[Security]*16,0,95);z[1]=s.GameTick;z[2]++;
  return lost;
 }
 static void ClosePassage(GameState s,int[] a,short o,int result){
  bool people=a[Passenger]>0;var x=Cabinet(s,o);int p=a[FromWorld],q=a[ToWorld];
  a[TravelState]=result;a[NextStop]=s.GameTick+(result==4?180:30);
  sailings.GetOrCreateValue(s.CombatControl).Remove(Key(people?Packet:LineShip,people?p:q));
  if(result==4)x[RouteClosures]++;
  if(result==3){
   int payout=(int)Math.Min(x[OperatingReserve],a[Company]*4);x[OperatingReserve]-=payout;x[Dividend]+=payout;
   var who=s.Players[o];who.Energy+=payout;s.Players[o]=who;
   NotificationCenter.Push(o,people?"Passenger liner lost to piracy.":"Merchants lost to raiders.",NotificationCenter.Severity.Warning);
  }
  if(!people){
   if(result==3)x[FoodMissing]+=a[FreightCount];
   if(result==4){
    var owner=s.Players[o];owner.Food+=a[FreightCount];
    if(OriginType(s,q)==3)owner.Energy+=a[CargoSupport];else if(OriginType(s,q)==7)owner.Alloy+=a[CargoSupport];
    s.Players[o]=owner;x[Repatriated]+=a[FreightCount];
   }
   return;
  }
  var ps=s.planetStore;x[PassengersWaiting]--;
  if(result==3){PopulationRaces.Lost(s,p);x[MissingPeople]++;}
  else{
   int here=result==4?p:q;
   if(result==4)x[ReturnedPeople]++;
   PopulationMigration.BlendBeliefs(s,p,here);PopulationRaces.Landed(s,p,here,o);
   ps.Population[here]++;ps.MigrationCooldown[here]=Math.Max(6,ps.ReadMigrationCooldown(here));
   x[SettledTravellers]++;
   if(result==2&&ps.Owner[here]!=o&&PopulationMigration.IsRefugee(ps.ReadMigrationOwner(p)))PopulationMigration.RefugeeGoodwill(s,o,ps.Owner[here]);
  }
  ps.MigrationDestination[p]=ps.MigrationOwner[p]=ps.MigrationMonths[p]=0;
 }

 // The native destination is reserved for the traveller throughout transit.
 // Hold the monthly arrival clock only while the liner is actively at sea.
 internal static void HoldPassengers(GameState s){
  if(!sailings.TryGetValue(s.CombatControl,out var ids))return;
  foreach(long id in ids)if(id>>48==Packet){
   int p=(int)id;
   if(s.planetStore.ReadMigrationDestination(p)!=0)s.planetStore.MigrationMonths[p]=Math.Max(2,s.planetStore.ReadMigrationMonths(p));
  }
 }
 static void CivilStep(GameState s,int[] a){
  if(a[NextStop]>s.GameTick)return;
  short o=(short)a[ClientId];int p=a[FromWorld],q=a[ToWorld],here=a[NowAt];
  var ps=s.planetStore;var x=Cabinet(s,o);bool passengers=a[Passenger]!=0;
  if(!Eligible(s,o)||passengers&&(ps.ReadMigrationDestination(p)!=q+1||PopulationMigration.GroupOwner(ps.ReadMigrationOwner(p))!=o)){
   // Population ownership already passed back to the native resolver.
   if(passengers){x[PassengersWaiting]--;x[NativeReturn]++;}
   else x[FoodMissing]+=a[FreightCount];
   a[TravelState]=4;sailings.GetOrCreateValue(s.CombatControl).Remove(Key(passengers?Packet:LineShip,passengers?p:q));return;
  }
  bool back=a[Homeward]!=0;
  int target=back?p:q;short host=ps.Owner[target];int dest=ps.HexIndex[target];
  int hop=SafeHop(s,o,here,dest);
  bool access=Eligible(s,host)&&CivilPort(s,target,host)&&(back?host==o:passengers?
   Shelter(s,o,q,PopulationMigration.IsRefugee(ps.ReadMigrationOwner(p)),1):host==o);
  if(hop<0||Interdicted(s,o,hop)||!access&&hop==dest||a[Tries]++>60){
   a[NextStop]=s.GameTick+20;
   if(++a[BadCalls]<3)return;
   if(!back){
    a[Homeward]=1;a[BadCalls]=a[Tries]=0;return;
   }
   if(!passengers){x[FoodMissing]+=a[FreightCount];}
   else{ps.MigrationMonths[p]=1;x[PassengersWaiting]--;x[NativeReturn]++;}
   x[RouteClosures]++;a[TravelState]=4;a[NextStop]=s.GameTick+180;
   sailings.GetOrCreateValue(s.CombatControl).Remove(Key(passengers?Packet:LineShip,passengers?p:q));return;
  }
  a[Waypoint]=hop;a[LastStop]=here;a[NowAt]=hop;a[LastTravel]=s.GameTick;a[BadCalls]=0;
  a[NextStop]=s.GameTick+(passengers&&x[PolicyMode]==2?6:12);
  if(Ambush(s,a,hop,o)){ClosePassage(s,a,o,3);return;}
  if(hop!=dest)return;
  if(back){ClosePassage(s,a,o,4);return;}
  if(!passengers){
   var f=Establish(s,q);int amount=a[FreightCount];
   LandGoods(s,q,2,amount,f[Biome]==3?a[CargoSupport]:0,f[Biome]==7?a[CargoSupport]:0,-a[SailingNo]);
   f[Deposited]+=amount;Network(s,q)[Commercial]+=amount;x[FoodAtDock]+=amount;
  }
  x[ArrivalsBySea]++;
  ClosePassage(s,a,o,2);
 }
 const int LastTravel=20+1,NativeReturn=327,ReturnedPeople=328,TradeSales=329;
 static bool RepairContract(GameState s,short o,int p){
  var a=Network(s,p);if(a==null||s.planetStore.Owner[p]!=o||!OwnPlot(s,p,o))return false;
  for(int j=0;j<Sites;j++)if(RestoreWorks(s,p,o,j))return true;
  if(a[Severed]==0)return false;
  var m=SurveyWorld(s,p);for(int j=0;j<m[4];j++)if((a[Severed]&LinkMask(j))!=0&&Engineer(s,p,o,m[LineBase+j*5],j,false))return true;
  return false;
 }
 static void PortMonth(GameState s){
  var ps=s.planetStore;
  foreach(short owner in s.Players.Keys){
   if(!Eligible(s,owner)||!s.Players[owner].IsAI)continue;
   var nation=s.Players[owner];var x=Cabinet(s,owner);
   x[PolicyMode]=nation.Energy<25?3:x[RaidsSeen]>x[ProtectedRuns]||Piracy(s,nation.HomeHex)>10?1:0;
   x[Underwriter]=nation.Energy>120&&x[RaidsSeen]>0?1:0;
   x[RepairBudget]=nation.Alloy>=30&&nation.Energy>=30?1:0;
  }
  for(int q=0;q<s.nextPlanetId;q++){
   int dest=ps.ReadMigrationDestination(q)-1;
   if(dest>=0&&Vessel(s,q,true)?[TravelState]!=1){
    int raw=ps.ReadMigrationOwner(q);short who=PopulationMigration.GroupOwner(raw);
    if(Eligible(s,who)&&dest<s.nextPlanetId&&q!=dest&&ps.ReadMigrationMonths(q)>1)
     BookPassage(s,who,q,dest,true,true,PopulationMigration.IsRefugee(raw));
   }
   if(ps.ColonizationStatus[q]!=0)continue;
   short o=ps.Owner[q];if(!Eligible(s,o)||!OwnPlot(s,q,o))continue;
   var x=Cabinet(s,o);var nation=s.Players[o];int home=nation.HomeWorldPlanetId;
   if(home<0||home>=s.nextPlanetId)continue;
   var f=FrontAt(s,q);bool danger=Emergency(s,o,q);
   if(nation.IsAI&&(danger||Emergency(s,o,home)))x[PolicyMode]=2;
   if(f!=null&&x[RepairBudget]!=0)RepairContract(s,o,q);
   if(f!=null&&f[Capital]>2&&f[Port]<10&&ps.ReadInvasionTroops(q)==0&&ps.ReadPopulation(q)>0&&Network(s,q)[Market]>0){
    // One crate becomes local food and earns a limited sales tax. Limit
    // sales to actual commercial receipts as well as real inland stock.
    Network(s,q)[Market]--;f[Capital]--;f[Consumed]++;x[TradeSales]++;var buyer=s.Players[o];buyer.Energy+=2;s.Players[o]=buyer;
    if(ps.ReadFoodStress(q)>0)ps.FoodStress[q]--;
    if(x[OperatingReserve]>=8){
     x[OperatingReserve]-=2;x[Dividend]+=2;buyer.Energy+=2;s.Players[o]=buyer;
    }
   }
   if(q==home)continue;
   if(x[PolicyMode]==2){
    if(danger)ShipOrder(s,o,q,home,true);
    else if(Emergency(s,o,home))ShipOrder(s,o,home,q,true);
   }
   if(x[PolicyMode]!=3&&nation.Food>Math.Max(32,nation.FoodExpense*2)&&nation.Energy>24&&
      (f==null||f[Port]+f[Capital]<6)&&s.GameTick>=120)ShipOrder(s,o,home,q,false);
  }
 }
 static void PortDay(GameState s){
  if(s.GameTick%60==5)PortMonth(s);
  if(!sailings.TryGetValue(s.CombatControl,out var ids)||ids.Count==0)return;
  var d=Galaxy(s.CombatControl);
  foreach(long id in new List<long>(ids))CivilStep(s,d[id]);
 }
 static void RetireRoute(GameState s,int p){
  var d=Galaxy(s.CombatControl);var keys=new List<long>();
  foreach(var pair in d)if((pair.Key>>48==LineShip||pair.Key>>48==Packet)&&(pair.Value[FromWorld]==p||pair.Value[ToWorld]==p))keys.Add(pair.Key);
  foreach(long key in keys){
   var a=d[key];if(a[TravelState]==1){
    var x=Cabinet(s,(short)a[ClientId]);if(a[Passenger]>0){x[PassengersWaiting]--;x[NativeReturn]++;}else x[FoodMissing]+=a[FreightCount];
   }
   d.Remove(key);if(sailings.TryGetValue(s.CombatControl,out var active))active.Remove(key);
  }
 }
}
