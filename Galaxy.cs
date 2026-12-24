using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;
using Core.Fleet;
using Chronos.Simulation;

// Persistent campaign extension. Each record has a typed key and a fixed
// width. Sorted writes keep the archive independent of visit order.
public static partial class Navy {
 const int GalaxyMarker=-300001, Schema=14, Chart=1, Interference=2, Front=3;
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<long,int[]>> galaxies=new();
 static Dictionary<long,int[]> Galaxy(CombatControlState c)=>galaxies.GetOrCreateValue(c);
 static long Key(int kind,int id,int observer=0)=>((long)kind<<48)|((long)observer<<32)|(uint)id;
 static int RecordWidth(int kind)=>kind switch{Assignment=>20,FieldDispatch=>14,ResearchLead=>2,Petition or Assurance=>6,Delegation=>15,Chart=>3,Interference=>2,Front=>FrontSize,Officer=>CareerSize,CaptainPost=>3,FleetPost=>3,GroundPost=>3,Personnel=>16,Survivor=>12,Breach=>BreachSize,Magazine=>StoreWidth,Defence=>2,ContactEntry=>12,Fitting=>31,Reservation=>LoadWidth,Warehouse=>WarehouseWidth,Derelict=>HulkWidth,Mission=>MissionWidth,TitleChange=>8,Membership=>8,Site=>NetworkSize,Army=>ArmyWidth,Hub=>HubSize,Facility=>PlantSize,LineShip or Packet=>ShipWidth,RaidZone=>3,Bulletin=>NoticeWidth,Layout=>AtlasPage,_=>0};
 public static void FoundGalaxy(ChronosSimulationHost host){
  Galaxy(host.State.CombatControl)[Key(Chart,0)]=new int[]{host.Config.Seed,1,0};
  for(int p=0;p<host.State.nextPlanetId;p++)SurveyBirth(host.State,p);
  foreach(short o in host.State.Players.Keys)if(Eligible(host.State,o))Cabinet(host.State,o);
 }
 public static int GalaxySeed(GameState s)=>Galaxy(s.CombatControl)[Key(Chart,0)][0];
 static void WriteGalaxy(CombatControlState c,BinaryWriter w){
  var book=Galaxy(c);
  w.Write(GalaxyMarker);w.Write(Schema);w.Write(book.Count);
  var keys=new List<long>(book.Keys);keys.Sort();
  foreach(long k in keys){
   var row=book[k];
   if(row.Length!=RecordWidth((int)(k>>48)))throw new InvalidDataException("HS record width");
   w.Write(k);foreach(int value in row)w.Write(value);
  }
 }
 static void ReadGalaxy(CombatControlState c,BinaryReader r,GameState state){
  if(r.ReadInt32()!=GalaxyMarker||r.ReadInt32()!=Schema)throw new InvalidDataException("This campaign requires its original HS version.");
  int count=r.ReadInt32();
  bool detached=state.nextPlanetId==0&&state.nextHexID>0;
  if(count<(detached?0:1)||count>2000000)throw new InvalidDataException("Invalid HS archive size");
  var book=new Dictionary<long,int[]>();long last=0;
  for(int i=0;i<count;i++){
   long key=r.ReadInt64();int kind=(int)(key>>48),width=RecordWidth(kind);
   int view=(int)(key>>32)&65535;
   if(width==0||key<=last||view>=511||(int)key<0||i==0&&!detached&&key!=Key(Chart,0)||i>0&&kind==Chart)
    throw new InvalidDataException("Invalid HS archive key");
   var row=new int[width];for(int j=0;j<width;j++)row[j]=r.ReadInt32();
   if(kind==Chart&&row[1]!=1||kind==Interference&&(!EmpireIds.Valid(row[0])||row[0]==view||row[1]<0))
    throw new InvalidDataException("Invalid HS chart or contact");
   if(kind==Assignment||kind==FieldDispatch||kind==ResearchLead)InspectBureau(state,key,row);
   if(kind==Petition||kind==Delegation||kind==Assurance)VerifyEnvoy(state,key,row);
   if(kind==Hub||kind==Facility)ValidateWorks(state,key,row);
   if(kind==LineShip||kind==Packet||kind==RaidZone)CheckShip(state,key,row);
   if(kind==Front)ValidateFront(row);
   if(kind==ContactEntry)CheckEcho(key,row,state);
   if(kind==Mission)CheckMission(state,key,row);
   if(kind==Derelict)CheckHulk(state,key,row);
   if(kind==Reservation||kind==Warehouse)CheckCargo(key,row,state);
   if(kind==Fitting)CheckRefit(row);
   if(kind==Breach)ValidateRaid((int)key,row,state);
   if(kind==Magazine)ValidateStock((int)key,row,state);
   book.Add(key,row);last=key;
  }
  ValidateAtlas(state,book);RestoreShipping(c,book);ValidatePosts(book);ValidatePersonnel(book);
  industries.Remove(c);
  foreach(long key in book.Keys)if(key>>48==Hub||key>>48==Facility)industries.GetOrCreateValue(c).Add(key);
  activeFronts.Remove(c);airwaves.Remove(c);parties.Remove(c);convoys.Remove(c);wrecks.Remove(c);atlasCache.Remove(c);roadCharts.Remove(c);
  foreach(long key in book.Keys)if(key>>48==Derelict)wrecks.GetOrCreateValue(c).Add(key);
  foreach(long key in book.Keys)if(key>>48==Reservation&&book[key][Stage]==Loading)convoys.GetOrCreateValue(c).Add((int)key);
  foreach(long key in book.Keys)if(key>>48==Breach)parties.GetOrCreateValue(c).Add((int)key);
  foreach(long key in book.Keys)if(key>>48==ContactEntry||key>>48==Interference)airwaves.GetOrCreateValue(c).Add(key);
  foreach(long key in book.Keys)if(key>>48==Front)activeFronts.GetOrCreateValue(c).Add((int)key);
  galaxies.Remove(c);galaxies.Add(c,book);
 }
 static bool Eligible(GameState s,short owner)=>EmpireIds.Valid(owner)&&s.Players.TryGetValue(owner,out var p)&&!p.IsDefeated&&!p.IsCrisis;
 public static bool JamReport(GameState s,short observer,short emitter,int hex,int expires){
  if(!Eligible(s,observer)||!Eligible(s,emitter)||observer==emitter||hex<0||hex>=s.nextHexID||expires<=s.GameTick)return false;
  var r=SignalRow(s,Key(Interference,hex,observer),2);r[0]=emitter;r[1]=expires;return true;
 }
 // Strategic observations feed both empire memory and the map publication.
 internal static bool ContactAllowed(bool seen,StrategicObservationAccess access,short owner,int hex){
  if(!seen||owner==access._viewer||hex<0||access._viewer<0)return seen;
  var s=access._state;
  return Traceable(s,access._viewer,owner,hex);
 }
 public static string TakePrize(GameState s,FleetSystem fleets,int id,int generation,short from,short to){
  if(from==to||!Eligible(s,from)||!Eligible(s,to))return "Invalid claimants";
  var u=s.unitStore;
  if(id<0||id>=s.nextUnitID||s.UnitGeneration(id)!=generation||u.Owner[id]!=from||u.ReadCurrentHealth(id)<=0)return "Hull unavailable";
  int f=u.ReadFleetId(id);
  if(f<0||!s.FleetMembers.TryGetValue(f,out var members)||!members.Contains(id)||s.fleetStore.ReadFleetOwner(f)!=from||
     FleetLeases.LeasedUnit(s,id)||u.ReadJumpRemainingTicks(id)>0)return "Cannot separate hull";
  var single=new List<int>{id};
  string block=EmpireUnitLimits.TransferBlock(s,to,single);
  if(block!=null)return block;
  if(members.Count>1){
   if(s.FreeFleetSlots<1)return "No prize fleet slot";
   fleets.RemoveShipFromFleet(f,id);
   int prize=fleets.FormFleet(from,single);
   if(prize<0){fleets.AddShipToFleet(f,id);return "Cannot form prize fleet";}
   f=prize;
  }
  var inventory=ShipStores(s,id);var damage=Faults(s,id);
  ClearPrizeTargets(s,id,f);
  var previous=Commission(s,id,from,u.ReadType(id));previous[6]=s.GameTick;previous[15]=3;
  Ledger(s.CombatControl)[1000000+128*from+(int)(Cabinet(s,from)[Retired]++%128)]=previous;
  LoseTow(s,id);FreightLossAt(s,id);CrewSeized(s,id,from,to);
  EndCommand(s,CaptainPost,id,2,to);
  EndCommand(s,FleetPost,f,2,to);
  AssetExchangeRules.TransferFleet(s,f,to,s.FleetGenerations.GetValueOrDefault(f));
  fleets.RecalculateStats(f);World(s.CombatControl).Remove(id);World(s.CombatControl).Remove(~f);
  Commission(s,id,to,u.ReadType(id));
  if(damage!=null)damage[0]=s.UnitGeneration(id);
  if(inventory!=null){inventory[0]=s.UnitGeneration(id);inventory[1]=to;}
  if(Raiders(s,id)==null)StandPrizeWatch(s,id,to);else MusterCrew(s,id,to,true);
  return null;
 }
 public static bool CedeSystem(GameState s,int planet,short from,short to,int revision){
  if(!Eligible(s,from)||!Eligible(s,to)||from==to||planet<0||planet>=s.nextPlanetId||
     s.planetStore.Owner[planet]!=from||s.planetStore.ColonizationStatus[planet]!=0)return false;
  int hex=s.planetStore.HexIndex[planet];
  if(s.hexStore.HexOwner[hex]!=from||s.ForeignAffairs.SystemRevisions.GetValueOrDefault(hex)!=revision)return false;
  var asset=AssetExchangeRules.Capture(s,from,true,hex);
  AssetExchangeRules.Apply(s,new ForeignTerms{A=from,B=to,Assets=new List<AssetManifest>{asset}});
  return true;
 }
 static void WatchColony(GameState s,short o,int step){
  var cabinet=Cabinet(s,o);
  int p=step==0?s.Players[o].HomeWorldPlanetId:(int)cabinet[154]-1;
  for(int i=0;i<s.nextPlanetId;i++){
   p=(p+s.nextPlanetId+step)%s.nextPlanetId;
   if(s.planetStore.Owner[p]==o&&s.planetStore.ColonizationStatus[p]==0){cabinet[154]=p+1;return;}
   if(step==0)step=1;
  }
  cabinet[154]=0;
 }
 static string WatchReport(GameState s,short o,long[] cabinet){
  int p=(int)cabinet[154]-1;var ps=s.planetStore;
  if(p<0||p>=s.nextPlanetId||ps.Owner[p]!=o||ps.ColonizationStatus[p]!=0)return "Colony unavailable. Select another settlement.";
  string report=ps.PlanetName[p]+"   /   System "+ps.HexIndex[p]+"   /   Population "+ps.ReadPopulation(p)+
   "\nGarrison "+ps.ReadGarrisonTroops(p)+"   /   Freight arrivals at capital "+cabinet[Receipts];
  if(OccupationRules.PlanetController(s,p)!=o)report=ps.PlanetName[p]+"   /   Occupied · current stores withheld";
  else if(cabinet[155]==p+1)report+="\nPort "+cabinet[156]+"   /   Junction "+(cabinet[157]!=0?"cut":"open")+"   /   Capital stores "+cabinet[158];
  if(cabinet[Notices]>0)report+="\nField losses "+cabinet[GroundDead]+" · Civilian deaths "+cabinet[PopulationDead]+" · Missing loads "+cabinet[MissedLoads]+" · Peace pressure "+PeaceInterest(s,o);
  return report+"\n"+StandingOrders(cabinet)+"\n"+ScopeReport(s,o)+"\n"+SupplyText(cabinet)+BriefStrategy(cabinet)+"\nSupply policy · "+(cabinet[YardPolicy]==0?"Routine":"Critical only");
 }
}
