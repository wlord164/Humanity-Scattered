using System;
using System.Collections.Generic;
using System.IO;
using Core.Simulation;

public static partial class Navy {
 // Colony title and force totals always come from PlanetStore. The port
 // inventory is distinct from stock already received inland.
 const int SiteHex=0, SiteStar=1, Orbit=2, Biome=3, Port=4, Capital=5, Cut=6, March=7,
  LastDay=8, Consumed=9, Through=10, Relief=11, LostDefenders=12, LostAttackers=13,
  SourceHull=14, SourceGen=15, Cargo=16, CargoOwner=17, Deposited=18, WrittenOff=19,
  Defender=20, BodyStamp=21, SupportLoad=22,SupportLost=23, FrontSize=24;
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CombatControlState,SortedSet<int>> activeFronts=new();
 static void ValidateFront(int[] a){
  if(a[Cut]<0||a[Cut]>1||a[March]<0||a[March]>6||a[Biome]<0||a[Biome]>8||
    a[SupportLoad]<0||a[SupportLost]<0||a[Port]<0||a[Capital]<0||a[Cargo]<0||a[Consumed]<0||a[Through]<0||
    (long)a[Port]+a[Capital]+a[Consumed]+a[WrittenOff]+a[Cargo]!=a[Deposited])
    throw new InvalidDataException("Invalid colony stores");
 }
 public static int[] FrontAt(GameState s,int p){
  var ps=s.planetStore;
  if(p<0||p>=s.nextPlanetId||!Galaxy(s.CombatControl).TryGetValue(Key(Front,p),out var a))return null;
  if(a[BodyStamp]!=LayoutSeed(s,p,0)||ps.PlanetId[p]!=p||ps.HexIndex[p]!=a[SiteHex]||ps.StarIndex[p]!=a[SiteStar]||ps.OrbitalPosition[p]!=a[Orbit])
    throw new InvalidDataException("Planet identity changed");
  return a;
 }
 static int[] Establish(GameState s,int p){
  var ps=s.planetStore;
  var a=FrontAt(s,p);
  if(a!=null)return a;
  a=new int[FrontSize];a[SiteHex]=ps.HexIndex[p];a[SiteStar]=ps.StarIndex[p];a[Orbit]=ps.OrbitalPosition[p];a[Biome]=OriginType(s,p);a[BodyStamp]=LayoutSeed(s,p,0);
  a[SourceHull]=-1;a[LastDay]=s.GameTick;a[Defender]=OccupationRules.PlanetController(s,p);
  Galaxy(s.CombatControl).Add(Key(Front,p),a);activeFronts.GetOrCreateValue(s.CombatControl).Add(p);OpenNetwork(s,p,a);return a;
 }
 static bool AtColony(GameState s,int p,short owner,int unit,int generation){
  return Eligible(s,owner)&&p>=0&&p<s.nextPlanetId&&s.planetStore.ColonizationStatus[p]==0&&
   OccupationRules.PlanetController(s,p)==owner&&unit>=0&&unit<s.nextUnitID&&s.UnitGeneration(unit)==generation&&
   s.unitStore.ReadCurrentHealth(unit)>0&&s.unitStore.Owner[unit]==owner&&
   !InvasionRules.CarrierInTransit(s,unit)&&InvasionRules.CarrierSystem(s,unit)==s.planetStore.HexIndex[p];
 }
 // Draw from the national food balance into an assigned lighter. Await an
 // unloading order. Freight on a captured or destroyed hull is unavailable.
 public static bool LoadRelief(GameState s,int p,short owner,int unit,int generation,int quantity){
  if(UnderTow(s,unit)||Carries(s,unit)||!AtColony(s,p,owner,unit,generation)||quantity<=0)return false;
  int type=s.unitStore.ReadType(unit);var empire=s.Players[owner];
  if(!LogisticsSystem.IsFreighterType(type)||s.unitStore.ReadHaulAuto(unit)||
   quantity>LogisticsSystem.HaulCapacityOf(type)||empire.Food<quantity)return false;
  foreach(var pair in Galaxy(s.CombatControl)){
   if((pair.Key>>48)==Front&&pair.Value[SourceHull]==unit&&pair.Value[Cargo]>0)return false;
  }
  var a=Establish(s,p);if(a[Cargo]>0||a[Deposited]>int.MaxValue-quantity)return false;
  int support=Math.Min((quantity+1)/2,LogisticsSystem.HaulCapacityOf(type)-quantity);
  int available=a[Biome]==3?empire.Energy:a[Biome]==7?empire.Alloy:0;
  a[SupportLoad]=Math.Min(Math.Max(0,available),support);
  if(a[Biome]==3)empire.Energy-=a[SupportLoad];else if(a[Biome]==7)empire.Alloy-=a[SupportLoad];
  empire.Food-=quantity;s.Players[owner]=empire;
  a[SourceHull]=unit;a[SourceGen]=generation;a[Cargo]=quantity;a[CargoOwner]=owner;a[Deposited]+=quantity;
  return true;
 }
 public static bool UnloadRelief(GameState s,int p,short owner,int unit,int generation){
  var a=FrontAt(s,p);
  if(a==null||a[Cargo]==0||a[CargoOwner]!=owner||a[SourceHull]!=unit||a[SourceGen]!=generation||
     !AtColony(s,p,owner,unit,generation))return false;
  if(!Receives(s,p,owner,2))return false;
  LandGoods(s,p,2,a[Cargo],a[Biome]==3?a[SupportLoad]:0,a[Biome]==7?a[SupportLoad]:0,0);a[SupportLoad]=0;a[Cargo]=0;a[SourceHull]=-1;return true;
 }
 public static bool ReinforceBridge(GameState s,int p,short owner,int unit,int generation)=>LandReserve(s,p,owner,unit,generation,0);
 internal static bool FieldReserve(GameState s,Command cmd){
  if((uint)cmd.PlanetId>=(uint)s.nextPlanetId||!(ArmyAt(s,cmd.PlanetId)?[Invader]>=0))return false;
  if((uint)cmd.EntityId>=(uint)s.nextUnitID)return true;
  if(!LandReserve(s,cmd.PlanetId,cmd.Owner,cmd.EntityId,s.UnitGeneration(cmd.EntityId),cmd.QueueIndex))
   NotificationCenter.Push(cmd.Owner,"Relief denied. Check carrier, friendly landing zone and garrison space.",NotificationCenter.Severity.Warning);
  return true;
 }
 static bool LandReserve(GameState s,int p,short owner,int unit,int generation,int requested){
  if(s.AiViewBase!=null)return false;
  var a=FrontAt(s,p);
  var b=ArmyAt(s,p);
  int zone=ReliefSite(s,p,owner);
  if(zone<0||b==null||b[Invader]<0||OpenSlot(b,1,zone)<0||!CarrierReady(s,p,owner,unit)||
    a==null||!AtColony(s,p,owner,unit,generation)||s.unitStore.ReadType(unit)!=14||
    InvasionRules.HasScheduledLanding(s,owner,unit))return false;
  int troops=s.unitStore.ReadTroopsCarried(unit);if(requested>0)troops=Math.Min(troops,requested);
  if(troops<=0||troops>InvasionSystem.GarrisonCap(s.planetStore,p)-s.planetStore.ReadGarrisonTroops(p))return false;
  s.planetStore.GarrisonTroops[p]+=troops;s.unitStore.TroopsCarried[unit]-=troops;a[Relief]+=troops;
  Reinforcements(s,p,troops,zone);Notice(s,p,zone,owner,Relieved,troops);
  return true;
 }
 public static bool ReliefDecision(GameState s,int p,short owner,int unit,int generation){
  var a=FrontAt(s,p);
  if(a==null||!Eligible(s,owner)||a[Cut]==0||a[Capital]>2||a[Port]<=0||
     !AtColony(s,p,owner,unit,generation))return false;
  // Commit a reserve only if it can reopen the route against the observed attack.
  int needed=ReportedAssault(s,p)/2-a[Relief];
  int willingness=Doctrine(s,owner,"Reinforce",60);
  return s.unitStore.ReadTroopsCarried(unit)*100L>=needed*(100L+Math.Max(0,55-willingness)*2)&&ReinforceBridge(s,p,owner,unit,generation);
 }
 static void UpdateFronts(GameState s){
  if(!activeFronts.TryGetValue(s.CombatControl,out var active))return;
  var ps=s.planetStore;
  foreach(int p in active){
   var a=FrontAt(s,p);
   if(a==null)throw new InvalidDataException("Missing colony");
   if(OrbitOnly(a[Biome])||a[LastDay]>=s.GameTick)continue;
   a[LastDay]=s.GameTick;
   short owner=OccupationRules.PlanetController(s,p);
   if(a[Cargo]>0){
    int hull=a[SourceHull];
    if(hull<0||hull>=s.nextUnitID||a[SourceGen]!=s.UnitGeneration(hull)||s.unitStore.Owner[hull]!=a[CargoOwner]||s.unitStore.ReadCurrentHealth(hull)<=0){
     a[SupportLost]+=a[SupportLoad];a[SupportLoad]=0;a[WrittenOff]+=a[Cargo];a[Cargo]=0;a[SourceHull]=-1;
    }
   }
   if(!Eligible(s,owner))continue;
   SurfaceDay(s,p,a,owner);
   owner=OccupationRules.PlanetController(s,p);
   if(a[Cut]!=0&&a[Port]>0&&s.GameTick%12==0&&s.Players[owner].IsAI){
    for(int carrier=0;carrier<s.nextUnitID;carrier++){
     if(s.unitStore.Owner[carrier]==owner&&s.unitStore.ReadTroopsCarried(carrier)>0&&!s.HasQueuedOrders(carrier)&&
       ReliefDecision(s,p,owner,carrier,s.UnitGeneration(carrier)))break;
    }
   }
   CarrySupplies(s,p,a,owner);
   var c=Cabinet(s,owner);
   if(c[154]==p+1){c[155]=p+1;c[156]=a[Port];c[157]=a[Cut];c[158]=a[Capital];}
  }
 }
}
