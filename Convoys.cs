using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // Five kinds of sealed crates. Each is backed by one unit of production.
 // The reservation travels with the freighter, never with its fleet slot.
 const int Warehouse=21,LoadWidth=26,WarehouseWidth=18;
 const int Waybill=2,Embark=3,Consignee=4,PortWorld=5,Stage=6,BookedFor=7,LoadTime=8,ConvoyMode=9,
  FreightFuel=10,FreightShot=11,FreightRocket=12,FreightPart=13,FreightFood=14,Packages=15,
  ReviewTime=16,Hazard=17,Via=18,Amendment=19,WrittenAt=20,PortSite=21,Arrival=22,RetryCount=23,CharterBy=24,FilledAt=25;
 const int Loading=1,Received=2,MissingLoad=3;
 const int Ticket=243,Dispatched=244,InFlight=245,Accepted=246,FreightSunk=247,IssuedStock=248,
  Sailed=249,LastConsignee=250,AlertLevel=251,Revisions=252,SupplyPolicy=253,Unmet=254,
  ConvoyUnit=255,ConvoyGen=256,ConvoyId=257,ArrivedSite=258,BalanceStamp=259;
 static readonly ConditionalWeakTable<CombatControlState,SortedSet<int>> convoys=new();
 public static int[] BillOfLading(GameState s,int id)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Reservation,id));
 public static int[] ForwardStock(GameState s,short owner,int hex)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Warehouse,hex,owner));
 static void CheckCargo(long key,int[] r,GameState s){
  if(key>>48==Warehouse){
   if((uint)(int)key>=(uint)s.nextHexID||r[0]!=(int)key||r[1]!=((key>>32)&65535))throw new InvalidDataException("Depot");
   for(int k=2;k<=6;k++)if(r[k]<0||r[k]>12000)throw new InvalidDataException("Depot count");
   return;
  }
  long total=0;
  for(int i=FreightFuel;i<=FreightFood;i++){if(r[i]<0)throw new InvalidDataException("Negative cargo");total+=r[i];}
  if((uint)(int)key>=(uint)s.nextUnitID||!EmpireIds.Valid(r[1])||r[Waybill]<1||r[Stage]<Loading||r[Stage]>MissingLoad||
    (uint)r[Embark]>=(uint)s.nextHexID||(uint)r[Consignee]>=(uint)s.nextHexID||r[Packages]<1||total!=r[Packages]||
    r[PortWorld]<-1||r[PortWorld]>=s.nextPlanetId)throw new InvalidDataException("Freight reservation");
 }
 static bool ReliefLoaded(GameState s,int id){
  if(!activeFronts.TryGetValue(s.CombatControl,out var planets))return false;
  foreach(int p in planets){var a=FrontAt(s,p);if(a!=null&&a[Cargo]>0&&a[SourceHull]==id&&a[SourceGen]==s.UnitGeneration(id))return true;}
  return false;
 }
 static bool Carries(GameState s,int id)=>BillOfLading(s,id)?[Stage]==Loading;
 static bool PortOwned(GameState s,short owner,int hex){
  if((uint)hex>=(uint)s.nextHexID||OccupationRules.HostileController(s,hex,owner))return false;
  if(HomeSupply(s,owner,hex))return true;
  for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++)
   if(s.planetStore.ColonizationStatus[p]==0&&OccupationRules.PlanetController(s,p)==owner)return true;
  return false;
 }
 static int SurfacePort(GameState s,short o,int hex){
  if((uint)hex>=(uint)s.nextHexID)return -1;
  for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++)
   if(s.planetStore.ColonizationStatus[p]==0&&OccupationRules.PlanetController(s,p)==o)return p;
  return -1;
 }
 public static int RouteRisk(GameState s,short o,int hex){
  if((uint)hex>=(uint)s.nextHexID)return 3;
  var observation=StrategicIntelView.Read(s,o).FindSystem(hex);
  if(observation==null)return MilitaryOperations.KnownSystem(s,o,hex)?0:1;
  if(observation.Current&&OccupationRules.HostileController(s,hex,o))return 3;
  foreach(var f in observation.Fleets)
   if(f.Owner>=0&&f.Owner!=o&&AiHelpers.IsAtWar(s,o,f.Owner)&&f.Power>0&&s.GameTick-f.SeenAt<60&&Traceable(s,o,f.Owner,hex))return 2;
  return 0;
 }
 static bool Interdicted(GameState s,short o,int hex){
  if(OccupationRules.HostileController(s,hex,o))return true;
  if(!s.Engagements.TryGetValue(hex,out var combat))return false;
  long guard=0,raiders=0;
  foreach(var side in combat.Sides){
   bool friendly=side.Owner==o;
   if(!friendly&&(side.Owner<0||!AiHelpers.IsAtWar(s,o,side.Owner)))continue;
   foreach(int f in side.Fleets){
    if(s.fleetStore.ReadFleetHex(f)!=hex||s.fleetStore.ReadIsRetreating(f))continue;
    int power=s.fleetStore.ReadTotalFirepower(f);
    if(friendly)guard+=power;else raiders+=power;
   }
  }
  return raiders>guard;
 }
 static void TrackBill(GameState s,int id,int[] r){
  var x=Cabinet(s,(short)r[1]);x[ConvoyUnit]=id;x[ConvoyGen]=r[0];x[ConvoyId]=r[Waybill];
  x[LastConsignee]=r[Consignee];x[AlertLevel]=r[Hazard];x[BalanceStamp]=s.GameTick;
 }
 public static int DispatchStores(GameState s,short owner,int id,int gen,int destination,int planet,int site,int mode){
  if(!LiveHull(s,id,gen,owner)||!Eligible(s,owner)||!LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))||
   Carries(s,id)||UnderTow(s,id)||ReliefLoaded(s,id)||Raiders(s,id)!=null||s.unitStore.ReadJumpRemainingTicks(id)>0||
   (uint)destination>=(uint)s.nextHexID||mode<0||mode>2||site<0||site>65535)return 0;
  var u=s.unitStore;int from=u.ReadHex(id);
  if(from==destination||!PortOwned(s,owner,from)||Interdicted(s,owner,from)||
     !MilitaryOperations.KnownSystem(s,owner,destination)||planet< -1||planet>=s.nextPlanetId||
     planet>=0&&(s.planetStore.HexIndex[planet]!=destination||OccupationRules.PlanetController(s,planet)!=owner))return 0;
  var x=Cabinet(s,owner);var p=s.Players[owner];
  int capacity=LogisticsSystem.HaulCapacityOf(u.ReadType(id));
  int count=Math.Min(capacity,12);if(count<=0)return 0;
  var a=new int[LoadWidth];int n=0;
  for(int j=0;j<count;j++){
   int type=(j%6) switch{0 or 1=>FreightFuel,2=>FreightShot,3=>FreightRocket,4=>FreightPart,_=>FreightFood};
   if(type==FreightFuel){if(p.Energy<=0)continue;p.Energy--;}
   else if(type==FreightShot){if(p.Minerals<=0)continue;p.Minerals--;}
   else if(type==FreightFood){if(p.Food<=0)continue;p.Food--;}
   else{if(p.Alloy<=0)continue;p.Alloy--;}
   n++;a[type]++;
  }
  if(n==0){x[Unmet]=count;return 0;}
  a[0]=gen;a[1]=owner;a[Waybill]=checked((int)++x[Ticket]);a[Embark]=from;a[BookedFor]=a[Consignee]=destination;
  a[PortWorld]=planet;a[PortSite]=site;a[Stage]=Loading;a[LoadTime]=s.GameTick;a[Packages]=n;a[ConvoyMode]=mode;
  if(mode==1&&from==p.HomeHex&&x[Bill]==2&&x[Due]>s.GameTick&&a[FreightFuel]>0)a[CharterBy]=(int)x[Due];
  a[Via]=-1;a[Hazard]=RouteRisk(s,owner,destination);a[ReviewTime]=s.GameTick+4;
  s.Players[owner]=p;x[Dispatched]+=n;x[InFlight]+=n;x[Sailed]++;x[Unmet]=count-n;
  Galaxy(s.CombatControl)[Key(Reservation,id)]=a;convoys.GetOrCreateValue(s.CombatControl).Add(id);TrackBill(s,id,a);
  return a[Waybill];
 }
 static bool CurrentBill(GameState s,int[] r,int id,int gen,short owner,int ticket)=>
  r!=null&&r[Stage]==Loading&&r[Waybill]==ticket&&r[0]==gen&&r[1]==owner&&LiveHull(s,id,gen,owner);
 public static bool DivertStores(GameState s,short owner,int id,int gen,int ticket,int destination,int planet,int site){
  var a=BillOfLading(s,id);
  if(!CurrentBill(s,a,id,gen,owner,ticket)||destination==a[Consignee]||(uint)destination>=(uint)s.nextHexID||
    !MilitaryOperations.KnownSystem(s,owner,destination)||planet< -1||planet>=s.nextPlanetId||site<0||site>65535||
    planet>=0&&(s.planetStore.HexIndex[planet]!=destination||OccupationRules.PlanetController(s,planet)!=owner))return false;
  a[Consignee]=destination;a[PortWorld]=planet;a[PortSite]=site;a[Via]=-1;a[ReviewTime]=s.GameTick;
  a[Amendment]++;a[RetryCount]=0;a[Hazard]=RouteRisk(s,owner,destination);
  Cabinet(s,owner)[Revisions]++;TrackBill(s,id,a);return true;
 }
 static void CloseBill(GameState s,int id,int[] a,bool paid){
  if(a[Stage]!=Loading)return;
  var x=Cabinet(s,(short)a[1]);x[InFlight]-=a[Packages];x[paid?Accepted:FreightSunk]+=a[Packages];
  a[Stage]=paid?Received:MissingLoad;a[WrittenAt]=s.GameTick;
  if(paid)x[ArrivedSite]=a[PortSite];
  if(convoys.TryGetValue(s.CombatControl,out var ids))ids.Remove(id);
  TrackBill(s,id,a);
 }
 static void FreightLossAt(GameState s,int id){
  var a=BillOfLading(s,id);if(a!=null)CloseBill(s,id,a,false);
 }
 public static bool ReceiveStores(GameState s,short o,int id,int gen,int ticket,int hex){
  var a=BillOfLading(s,id);
  if(!CurrentBill(s,a,id,gen,o,ticket)||a[Consignee]!=hex||s.unitStore.ReadHex(id)!=hex||
    s.unitStore.ReadJumpRemainingTicks(id)>0||Raiders(s,id)!=null||a[LoadTime]>=s.GameTick)return false;
  if(Interdicted(s,o,hex)||a[PortWorld]>=0&&!Receives(s,a[PortWorld],o,a[PortSite])){
   a[Hazard]=3;TrackBill(s,id,a);return false;
  }
  if(a[CharterBy]>0&&a[FilledAt]==0&&hex==a[BookedFor]&&hex!=a[Embark]&&a[Amendment]==0){
   a[FilledAt]=s.GameTick;a[Consignee]=a[Embark];a[PortWorld]=s.Players[o].HomeWorldPlanetId;a[PortSite]=2;
   a[Hazard]=RouteRisk(s,o,a[Embark]);TrackBill(s,id,a);return true;
  }
  if(a[FilledAt]>0&&hex==a[Embark]&&s.GameTick>a[FilledAt]&&a[Amendment]==0){
   int world=a[PortWorld];
   if(world<0||s.planetStore.HexIndex[world]!=hex||world!=s.Players[o].HomeWorldPlanetId)return false;
   var x=Cabinet(s,o);
   UnshipAir(s,o,world,a[Packages],a[CharterBy],ticket);
   x[IssuedStock]+=a[Packages];a[Arrival]=s.GameTick;a[Hazard]=0;CloseBill(s,id,a,true);
   return true;
  }
  var depot=ForwardStock(s,o,hex);
  if(depot==null){
   depot=new int[WarehouseWidth];depot[0]=hex;depot[1]=o;
   Galaxy(s.CombatControl)[Key(Warehouse,hex,o)]=depot;
  }
  for(int j=2;j<=6;j++)if(depot[j]+a[j+8]>12000)return false;
  for(int j=2;j<=6;j++)depot[j]+=a[j+8];
  depot[7]++;depot[8]=s.GameTick;depot[9]=ticket;depot[10]=a[PortSite];depot[11]=a[PortWorld];
  a[Arrival]=s.GameTick;a[Hazard]=0;CloseBill(s,id,a,true);
  if(a[PortWorld]>=0&&FrontAt(s,a[PortWorld])!=null){
   var front=FrontAt(s,a[PortWorld]);int food=a[FreightFood];
   int energy=front[Biome]==3?a[FreightFuel]:0,filters=front[Biome]==7?a[FreightPart]:0;
   LandGoods(s,a[PortWorld],a[PortSite],food,energy,filters,ticket);
   front[Deposited]+=food;depot[6]-=food;depot[16]+=food;
   depot[2]-=energy;depot[12]+=energy;depot[5]-=filters;depot[15]+=filters;
   Cabinet(s,o)[IssuedStock]+=food+energy+filters;
  }
  if(hex!=a[Embark]&&hex==s.Players[o].HomeHex)Cabinet(s,o)[Receipts]++;
  return true;
 }
 // Only recent reports affect course selection. A real local interdiction
 // can still close a port on arrival, including after an unobserved raid.
 public static int SafeHop(GameState s,short owner,int origin,int goal){
  if((uint)origin>=(uint)s.nextHexID||(uint)goal>=(uint)s.nextHexID)return -1;
  if(origin==goal)return origin;
  var route=new AiTravelPlanner();route.Reset(s,owner);
  int preferred=route.NextHop(s,owner,origin,goal);
  if(preferred<0)return -1;
  if(RouteRisk(s,owner,preferred)<2)return preferred;
  int best=-1,cost=int.MaxValue;
  for(int j=0;j<6;j++){
   int hop=s.hexStore.Neighbors[origin*6+j];
   if(hop<0||hop==preferred||RouteRisk(s,owner,hop)>=2||route.Hops(s,owner,origin,hop)!=1)continue;
   int distance=route.Hops(s,owner,hop,goal);
   if(distance<0||distance>=cost||route.NextHop(s,owner,hop,goal)==origin)continue;
   best=hop;cost=distance;
  }
  return best;
 }
 // A national oxygen vote can commission free haulers. The ordinary
 // reservation, escort, harbour, return and inland rules still apply.
 static int CharterShips(GameState s,short o,bool launch){
  var nation=s.Players[o];int home=nation.HomeHex;if((uint)home>=(uint)s.nextHexID)return 0;
  var x=Cabinet(s,o);int filled=0,dest=-1;
  if(launch){
   filled=(int)x[Delivered];
   if(convoys.TryGetValue(s.CombatControl,out var ids))foreach(int id in ids){
    var a=BillOfLading(s,id);if(a[1]==o&&a[CharterBy]==x[Due])filled++;
   }
   int p=nation.HomeWorldPlanetId;
   if(p<0||p>=s.nextPlanetId||!OwnPlot(s,p,o))return 0;
   var works=Network(s,p);
   if(works!=null&&works[AirLimit]==x[Due])filled+=(works[FirstTank]>0?1:0)+(works[SecondTank]>0?1:0);
   if(filled>=2)return 0;
  }
  for(int j=0;j<6;j++){
   int h=s.hexStore.Neighbors[home*6+j];
   if(h>=0&&h!=home&&MilitaryOperations.KnownSystem(s,o,h)&&RouteRisk(s,o,h)<2&&SafeHop(s,o,home,h)>=0){dest=h;break;}
  }
  if(dest<0)return 0;
  int count=0;
  for(int id=0;id<s.nextUnitID&&filled+count<2;id++){
   var u=s.unitStore;
   if(u.Owner[id]!=o||u.ReadHex(id)!=home||u.ReadCurrentHealth(id)<=0||!LogisticsSystem.IsFreighterType(u.ReadType(id))||
    u.ReadFleetId(id)>=0||u.ReadJumpRemainingTicks(id)>0||s.HasQueuedOrders(id)||Carries(s,id)||UnderTow(s,id)||
    ReliefLoaded(s,id)||Raiders(s,id)!=null)continue;
   if(launch){
    if(DispatchStores(s,o,id,s.UnitGeneration(id),dest,-1,0,1)==0)continue;
    BillOfLading(s,id)[ConvoyMode]=2;
   }
   count++;
  }
  return count;
 }
 internal static void DirectLoads(LogisticsSystem system,GameState s){
  if(s.GameTick%4!=0||!convoys.TryGetValue(s.CombatControl,out var ids)||ids.Count==0)return;
  foreach(int id in new List<int>(ids)){
   var a=BillOfLading(s,id);short owner=(short)a[1];
   if(!LiveHull(s,id,a[0],owner)){CloseBill(s,id,a,false);continue;}
   if(s.GameTick<a[ReviewTime]||s.unitStore.ReadJumpRemainingTicks(id)>0||Raiders(s,id)!=null)continue;
   int here=s.unitStore.ReadHex(id),dest=a[Consignee];
   a[ReviewTime]=s.GameTick+12;
   // A separated fleet may lose the operation which issued this bill.
   // A sealed, filled consignment still unloads at its authorised port.
   if((a[ConvoyMode]!=1||a[FilledAt]>0)&&here==dest&&ReceiveStores(s,owner,id,a[0],a[Waybill],here))continue;
   if(s.HasQueuedOrders(id)||s.unitStore.ReadFleetId(id)>=0||a[ConvoyMode]==1)continue;
   var x=Cabinet(s,owner);
   if(here==dest||RouteRisk(s,owner,dest)>=2){
    a[Hazard]=3;TrackBill(s,id,a);
    if((s.Players[owner].IsAI||x[SupplyPolicy]==1)&&++a[RetryCount]>=3&&dest!=s.Players[owner].HomeHex){
     int home=s.Players[owner].HomeHex;
     if(DivertStores(s,owner,id,a[0],a[Waybill],home,SurfacePort(s,owner,home),0))a[ConvoyMode]=2;
    }
    continue;
   }
   int hop=SafeHop(s,owner,here,dest);
   if(hop<0){a[Hazard]=2;TrackBill(s,id,a);continue;}
   a[Via]=hop;a[Hazard]=RouteRisk(s,owner,hop);TrackBill(s,id,a);
   CoverHop(s,system._commandSystem,owner,id,a,here,hop);
   system._commandSystem.TryAddJumpCommandSim(owner,id,hop);
  }
 }
 static void RedirectFreight(GameState s,short o,long[] x){
  int p=(int)x[154]-1,id=(int)x[ConvoyUnit];
  if(p<0||p>=s.nextPlanetId||id<0||id>=s.nextUnitID||s.unitStore.ReadFleetId(id)>=0)return;
  if(DivertStores(s,o,id,(int)x[ConvoyGen],(int)x[ConvoyId],s.planetStore.HexIndex[p],p,0))BillOfLading(s,id)[ConvoyMode]=2;
 }
 static string SupplyText(long[] x){
  string risk=x[AlertLevel] switch{1=>"Unsurveyed",2=>"Route cut",3=>"Blockaded",_=>"Open"};
  return "Cargo "+x[InFlight]+" moving · "+x[Accepted]+" received · "+x[FreightSunk]+" lost · "+x[Unmet]+" unfilled"+
    (x[ConvoyId]>0?"\n#"+x[ConvoyId]+" → "+x[LastConsignee]+" · "+risk:"")+" · "+(x[SupplyPolicy]==1?"Divert":"Wait");
 }
}
