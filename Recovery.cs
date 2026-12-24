using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;
using Chronos.Simulation.Narrative;

public static partial class Navy {
 // A derelict and a survival pod have independent outcomes. Neither
 // inherits the reusable unit slot, or depends on rendering a debris field.
 const int Derelict=22,HulkWidth=15,FormerHull=0,Flag=1,Drift=2,Frame=3,Decay=4,Stake=5,
  Tug=6,TugStamp=7,TakenAt=8,Job=9,WorkLeft=10,Drydock=11,RecoveryNo=12,OldStamp=13,Fee=14;
 const int Discarded=260,BrokenUp=261,Rebuilt=262,LastScrap=263,LastDecay=264,LastHulk=265,
  WreckOwner=266,RecordNo=267,FrameHere=268,Remaining=269,RepairsDue=270,ReliefShip=271;
 static readonly ConditionalWeakTable<CombatControlState,SortedSet<long>> wrecks=new();
 static void CheckHulk(GameState s,long key,int[] a){
  if(a[Flag]!=((key>>32)&65535)||a[RecoveryNo]!=(int)key||a[RecoveryNo]<1||!ServiceType(a[Frame])||
    (uint)a[Drift]>=(uint)s.nextHexID||a[Job]<0||a[Job]>2||a[WorkLeft]<0||a[Decay]<0||
    a[Job]>0&&!EmpireIds.Valid(a[Stake])||a[Job]==1&&(uint)a[Tug]>=(uint)s.nextUnitID||
    a[Job]==2&&a[Drydock]<0)throw new InvalidDataException("Derelict claim");
 }
 internal static void Demobilize(int id,GameState s){
  short o=s.unitStore.Owner[id];int type=s.unitStore.ReadType(id);
  if(ServiceType(type)&&Eligible(s,o))Commission(s,id,o,type)[15]=2;
 }
 static void LeaveHulk(GameState s,int id,short o,int type){
  int hex=s.unitStore.ReadHex(id);if((uint)hex>=(uint)s.nextHexID)return;
  int seq=(int)Cabinet(s,o)[PodSerial];long key=Key(Derelict,seq,o);
  var a=new int[HulkWidth];a[FormerHull]=id;a[OldStamp]=s.UnitGeneration(id);a[Flag]=o;a[Drift]=hex;
  a[Frame]=type;a[Decay]=s.GameTick+720;a[Stake]=a[Tug]=a[Drydock]=-1;a[RecoveryNo]=seq;
  Galaxy(s.CombatControl).Add(key,a);wrecks.GetOrCreateValue(s.CombatControl).Add(key);
 }
 public static int[] Wreck(GameState s,short o,int seq)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Derelict,seq,o));
 static void FinishHulk(GameState s,long key,int[] a,bool expired){
  if(!Galaxy(s.CombatControl).Remove(key))return;
  wrecks.GetOrCreateValue(s.CombatControl).Remove(key);
  if(!expired)return;
  var x=Cabinet(s,(short)a[Flag]);x[Discarded]++;x[LastDecay]=s.GameTick;x[LastHulk]=a[FormerHull];
  // Keep an expiry entry on the bounded service roll even if no event has opened.
  var log=Ledger(s.CombatControl);
  for(int j=0;j<128;j++)if(log.TryGetValue(1000000+128*a[Flag]+j,out var row)&&row[4]==a[FormerHull]&&row[0]==a[OldStamp]){
   row[20]=s.GameTick;break;
  }
  LogBook(s,x,AirStory,"Wreck lost","Hull #"+a[FormerHull]+" broke up in system "+a[Drift]+".");
 }
 static bool UnderTow(GameState s,int id){
  if(!wrecks.TryGetValue(s.CombatControl,out var ids))return false;
  var b=Galaxy(s.CombatControl);
  foreach(long key in ids){var a=b[key];if(a[Job]==1&&a[Tug]==id&&a[TugStamp]==s.UnitGeneration(id))return true;}
  return false;
 }
 static void DropLine(int[] a){a[Job]=0;a[Stake]=a[Tug]=-1;}
 static void LoseTow(GameState s,int id){
  if(!wrecks.TryGetValue(s.CombatControl,out var ids))return;
  var book=Galaxy(s.CombatControl);
  foreach(long key in ids){
   var a=book[key];if(a[Job]!=1||a[Tug]!=id)continue;
   int hex=s.unitStore.ReadHex(id);if((uint)hex<(uint)s.nextHexID)a[Drift]=hex;
   DropLine(a);
  }
 }
 static int DockAt(GameState s,int hex,short owner){
  int best=int.MaxValue;
  foreach(int b in s.ActiveBuildingIds){
   if(b>=best||s.buildingStore.BuildingOwner[b]!=owner||s.buildingStore.BuildingHexIndex[b]!=hex||
     !BuildingHelpers.HasShipyardModule(s,b)||!OperationStaging.Capabilities(s,BaseHostKind.Station,b,owner).Operational)continue;
   best=b;
  }
  return best==int.MaxValue?-1:best;
 }
 // 0 breaks up an unclaimed hull or one's own tow, 1 takes a tow,
 // 2 releases the line. Entry to an operational yard queues repairs.
 public static bool RecoveryOrder(GameState s,short owner,int ship,int generation,short flag,int seq,int choice){
  var a=Wreck(s,flag,seq);
  if(a==null||a[Job]==2||choice<0||choice>2||!Eligible(s,owner)||!LiveHull(s,ship,generation,owner)||
    !CanExchange(s,owner,ship)||Raiders(s,ship)!=null||s.GameTick>=a[Decay])return false;
  int here=s.unitStore.ReadHex(ship);
  if(a[Job]==1){
   if(a[Stake]!=owner||a[Tug]!=ship||a[TugStamp]!=generation||choice==1)return false;
   a[Drift]=here;
   if(choice==2){DropLine(a);return true;}
  }else if(here!=a[Drift]||choice==2||UnderTow(s,ship)||Carries(s,ship)||ReliefLoaded(s,ship))return false;
  if(Interdicted(s,owner,here))return false;
  var r=ShipStores(s,ship);
  if(r[Spare]<2||r[Bunker]<20)return false;
  var p=s.Players[owner];var def=DefinitionRegistry.Units[a[Frame]];
  var costs=CommandCosts.ShipBuildCost(s,owner,def,p.ShipCostMultiplierFor(def.Subtype));
  if(choice==0){
   int salvage=Math.Max(1,costs.Alloy/6),ore=Math.Max(0,costs.Minerals/5);
   if(p.Alloy>int.MaxValue-salvage||p.Minerals>int.MaxValue-ore)return false;
   p.Alloy+=salvage;p.Minerals+=ore;s.Players[owner]=p;
   FinishHulk(s,Key(Derelict,seq,flag),a,false);
   var x=Cabinet(s,owner);x[BrokenUp]++;x[LastScrap]=salvage;
  }else{
   a[Job]=1;a[Stake]=owner;a[Tug]=ship;a[TugStamp]=generation;a[TakenAt]=s.GameTick;
  }
  UseParts(r,2);DrawFuel(r,20);Commission(s,ship,owner,s.unitStore.ReadType(ship))[17]++;return true;
 }
 static void ReviewWrecks(UnitSpawner sp,GameState s,SortedSet<long> ids){
  var b=Galaxy(s.CombatControl);var worked=new HashSet<int>();var loose=new Dictionary<int,long>();
  foreach(long key in new List<long>(ids)){
   var a=b[key];short owner=(short)a[Stake];int id=a[Tug];
   if(a[Decay]<=s.GameTick){FinishHulk(s,key,a,true);continue;}
   if(a[Job]==1){
    if(!LiveHull(s,id,a[TugStamp],owner)){DropLine(a);continue;}
    a[Drift]=s.unitStore.ReadHex(id);
    if(!CanExchange(s,owner,id)||Raiders(s,id)!=null||Interdicted(s,owner,a[Drift]))continue;
    int dock=DockAt(s,a[Drift],owner);if(dock<0)continue;
    var p=s.Players[owner];var def=DefinitionRegistry.Units[a[Frame]];
    var cost=CommandCosts.ShipBuildCost(s,owner,def,p.ShipCostMultiplierFor(def.Subtype));
    int metal=Math.Max(1,cost.Alloy*3/5),energy=cost.Energy/2,ore=cost.Minerals/2;
    if(p.Alloy<metal||p.Energy<energy||p.Minerals<ore)continue;
    p.Alloy-=metal;p.Energy-=energy;p.Minerals-=ore;s.Players[owner]=p;
    a[Job]=2;a[Drydock]=dock;a[Fee]=metal;a[Tug]=-1;
    a[WorkLeft]=Math.Max(40,UnitSpawner.ProductionTicksFor(s,owner,a[Frame],true,a[Drift]));
    a[Decay]=s.GameTick+Math.Max(2400,4*a[WorkLeft]);continue;
   }
   if(a[Job]==2){
    int dock=a[Drydock];
    if(!s.ActiveBuildingIds.Contains(dock)||s.buildingStore.BuildingOwner[dock]!=owner||s.buildingStore.BuildingHexIndex[dock]!=a[Drift]){
     DropLine(a);a[Decay]=s.GameTick+240;continue;
    }
    if(!BuildingHelpers.HasShipyardModule(s,dock)||!OperationStaging.Capabilities(s,BaseHostKind.Station,dock,owner).Operational||
       Interdicted(s,owner,a[Drift])||!worked.Add(dock))continue;
    a[WorkLeft]=Math.Max(0,a[WorkLeft]-DockRate(10,s,dock));
    if(a[WorkLeft]>0||s.FreeFleetSlots<1)continue;
    int result=sp.SpawnUnitAtPositionNoFleet(s,owner,a[Drift],s.buildingStore.BuildingPositionX[dock],s.buildingStore.BuildingPositionY[dock],a[Frame]);
    if(result<0)continue;
    s.unitStore.HullPaid[result]=true;sp.PlaceInFleet(s,result,-1);
    Commission(s,result,owner,a[Frame]);MusterCrew(s,result,owner,true);
    var inventory=ShipStores(s,result);inventory[Bunker]=120;inventory[Shells]=inventory[Torpedoes]=0;
    var x=Cabinet(s,owner);x[Rebuilt]++;x[ReliefShip]=result;
    FinishHulk(s,key,a,false);continue;
   }
   if(!loose.ContainsKey(a[Drift]))loose.Add(a[Drift],key);
  }
  if(loose.Count==0||s.GameTick%60!=0)return;
  for(int ship=0;ship<s.nextUnitID&&loose.Count>0;ship++){
   short o=PostOwner(s,CaptainPost,ship);
   if(!Eligible(s,o)||!s.Players[o].IsAI&&Cabinet(s,o)[CrewPolicy]==0)continue;
   int here=s.unitStore.ReadHex(ship);
   if(!loose.TryGetValue(here,out long k))continue;
   var a=b[k];bool tow=a[Frame]>=3&&a[Frame]<=5&&DockAt(s,here,o)>=0&&s.Players[o].Alloy>=DefinitionRegistry.Units[a[Frame]].BuildCostAlloy;
   if(RecoveryOrder(s,o,ship,s.UnitGeneration(ship),(short)a[Flag],a[RecoveryNo],tow?1:0))loose.Remove(here);
  }
 }
 internal static void RecoveryTick(UnitSpawner sp,GameState s){
  if(s.GameTick%10==0&&wrecks.TryGetValue(s.CombatControl,out var ids)&&ids.Count>0)ReviewWrecks(sp,s,ids);
 }
 static void RecoveryBrief(GameState s,short o,long[] x){
  x[RecordNo]=x[RepairsDue]=0;
  if(!wrecks.TryGetValue(s.CombatControl,out var ids))return;
  int id=(int)x[134];bool active=x[136]<0&&LiveHull(s,id,(int)x[130],o);
  foreach(long key in ids){
   var a=Galaxy(s.CombatControl)[key];
   if(a[Job]==2&&a[Stake]==o)x[RepairsDue]++;
   if(!active||a[Job]==2||a[Job]==1&&(a[Tug]!=id||a[Stake]!=o)||
     a[Job]==0&&(a[Drift]!=s.unitStore.ReadHex(id)||x[RecordNo]>0))continue;
   x[RecordNo]=a[RecoveryNo];x[WreckOwner]=a[Flag];x[FrameHere]=a[Frame];
   x[Remaining]=(a[Job]==1?-1:1)*Math.Max(1,a[Decay]-s.GameTick);
  }
 }
 static string RecoveryText(long[] x){
  if(x[159]!=9&&x[159]!=10&&x[159]!=11)return x[272]>0?"\nWreck expired at "+x[272]:"";
  return "\n"+(x[159]==11?"Order refused. ":x[159]==10?"Order accepted. ":"")+
   (x[RecordNo]==0?"No unclaimed wreck here":(x[Remaining]<0?"Towing":"Available")+" hull type "+x[FrameHere]+" · "+Math.Abs(x[Remaining])+"t left")+
   "\nNext salvages · Back tows to your shipyard · Filter releases · Cost 20 fuel, 2 spares"+
   "\nIn repair "+x[RepairsDue]+" · Restored "+x[Rebuilt]+" · Salvaged "+x[BrokenUp]+" · Expired "+x[Discarded]+
   (x[LastDecay]>0?" · Last loss #"+x[LastHulk]+" at "+x[LastDecay]:"");
 }
}
