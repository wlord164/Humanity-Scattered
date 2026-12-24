using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // A physical station serial anchors each concession. A replacement
 // building cannot inherit its predecessor's factory or a loaded tug.
 const int Hub=28,Facility=29,HubSize=13,PlantSize=21;
 const int StationId=0,Proprietor=1,HostHex=2,BuildingStamp=3,DockClosed=4,Rocks=5,
   BeltOnline=6,TrafficLanes=7,WorksOffline=8,LastInspection=9,Shipyard=10,Upgrade=11,PortHealth=12;
 const int LeaseStamp=4,WorkMode=5,BypassPaid=6,ChargeStock=7,PayLoad=8,ArrivalTick=9,
   CurrentPath=10,Refined=11,LastRun=12,BlockReason=13,Supplied=14,Used=15,Spoiled=16,
   Quantity=17,TugDistance=18,SailingTick=19,LineFault=20;
 const int License=330,MiningRuns=331,RefiningRuns=332,SkimmingRuns=333;
 static readonly ConditionalWeakTable<CombatControlState,SortedSet<long>> industries=new();
 public static int[] YardOffice(GameState s,int hex)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Hub,hex));
 public static int[] Plant(GameState s,int p)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Facility,p));
 static void ValidateWorks(GameState s,long key,int[] a){
  if((uint)a[HostHex]>=(uint)s.nextHexID||!EmpireIds.Valid(a[Proprietor])||(uint)a[StationId]>=(uint)s.nextBuildingID)
   throw new InvalidDataException("Station registration");
  if(key>>48==Hub){
   if((int)key!=a[HostHex]||(uint)a[DockClosed]>1||(uint)a[WorksOffline]>1)throw new InvalidDataException("Dock record");return;
  }
  if((uint)(int)key>=(uint)s.nextPlanetId||a[ChargeStock]<0||a[ChargeStock]+(long)a[Used]!=a[Supplied]||
     a[Quantity]+(long)a[PayLoad]+a[Spoiled]!=a[Used]||(uint)a[PayLoad]>2||(uint)a[WorkMode]>1||(uint)a[BypassPaid]>1)throw new InvalidDataException("Industrial ledger");
 }
 static void RegisterIndustry(GameState s,long key,int[] a){
  Galaxy(s.CombatControl)[key]=a;industries.GetOrCreateValue(s.CombatControl).Add(key);
 }
 static bool Present(GameState s,int[] a){
  if(a==null)return false;
  int id=a[StationId],hex=a[HostHex];
  return s.ActiveBuildingIds.Contains(id)&&s.buildingStore.BuildingHealth[id]>0&&s.BuildingGeneration(id)==a[BuildingStamp]&&
    s.hexStore.StationBuildingId[hex]==id&&s.buildingStore.BuildingHexIndex[id]==hex&&s.buildingStore.BuildingOwner[id]==a[Proprietor];
 }
 static bool PortRunning(GameState s,int[] hub)=>Present(s,hub)&&!Interdicted(s,(short)hub[Proprietor],hub[HostHex]);
 internal static bool ActiveBelt(bool mined,GameState s,int hex){
  if(!mined)return false;
  var a=YardOffice(s,hex);return a==null||!Present(s.AiViewBase??s,a)||a[WorksOffline]==0&&PortRunning(s.AiViewBase??s,a);
 }
 internal static int DockRate(int standard,GameState s,int station){
  int hex=s.buildingStore.BuildingHexIndex[station];var a=YardOffice(s,hex);
  if(a==null||a[StationId]!=station||!Present(s,a))return standard;
  if(a[DockClosed]!=0||!PortRunning(s,a))return 0;
  return Math.Max(1,standard*(100+a[Upgrade]*30-Math.Min(60,8*a[Rocks]))/100);
 }
 static int DebrisAt(GameState s,int hex){
  if(!wrecks.TryGetValue(s.CombatControl,out var ids))return 0;
  int count=0;var d=Galaxy(s.CombatControl);
  foreach(long id in ids)if(d[id][Drift]==hex)count++;return count;
 }
 static void InspectStations(GameState s){
  var bs=s.buildingStore;
  foreach(int id in s.ActiveBuildingIds){
   short o=bs.BuildingOwner[id];int hex=bs.BuildingHexIndex[id];
   if(!Eligible(s,o)||(uint)hex>=(uint)s.nextHexID||s.hexStore.StationBuildingId[hex]!=id||
      bs.BuildingHealth[id]<=0||!StarbaseUpgradeChain.IsStarbase(bs.BuildingType[id]))continue;
   var a=YardOffice(s,hex);
   if(!Present(s,a)){
    a=new int[HubSize];a[StationId]=id;a[Proprietor]=o;a[HostHex]=hex;a[BuildingStamp]=s.BuildingGeneration(id);
    RegisterIndustry(s,Key(Hub,hex),a);
   }
   a[Shipyard]=BuildingHelpers.HasShipyardModule(s,id)?1:0;
   a[PortHealth]=bs.BuildingHealth[id];a[Rocks]=DebrisAt(s,hex);
   a[BeltOnline]=AsteroidMining.Mined(s,hex)?1:0;a[LastInspection]=s.GameTick;
   if(!s.Players[o].IsAI||!PortRunning(s,a))continue;
   var nation=s.Players[o];
   if(nation.Energy<12||nation.Alloy<8){a[WorksOffline]=1;continue;}
   a[WorksOffline]=0;
   if(nation.Alloy>160&&a[Shipyard]>0&&a[Upgrade]==0)IndustryOrder(s,o,~hex,5);
   if(nation.Alloy<100||nation.Energy<100)continue;
   bool redirected=false;
   for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++){
    var pending=Plant(s,p);
    if(Present(s,pending)&&pending[BypassPaid]==0&&pending[BlockReason]>=2&&pending[BlockReason]<=3&&IndustryOrder(s,o,p,2)){
     redirected=true;break;
    }
   }
   if(redirected)continue;
   for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++){
    if(!CanLease(s,o,p))continue;
    var works=Plant(s,p);
    if(!Present(s,works)){if(IndustryOrder(s,o,p,0))break;}
    else if(works[BypassPaid]==0&&(works[BlockReason]!=0||OriginType(s,p)==5)&&IndustryOrder(s,o,p,2))break;
   }
  }
 }
 public static bool CanLease(GameState s,short o,int p){
  if((uint)p>=(uint)s.nextPlanetId||!Eligible(s,o)||!OrbitOnly(OriginType(s,p))||s.planetStore.ColonizationStatus[p]==0)return false;
  int hex=s.planetStore.HexIndex[p];var hub=YardOffice(s,hex);
  return hub!=null&&hub[Proprietor]==o&&s.hexStore.HexOwner[hex]==o&&PortRunning(s,hub)&&
   (OrbitalExtraction.HasMine(s,p)||EmpireAdministration.IsUpgraded(s.buildingStore.BuildingType[hub[StationId]]));
 }
 public static bool IndustryOrder(GameState s,short o,int p,int act){
  if(s.AiViewBase!=null||!Eligible(s,o)||(uint)act>7||p>=s.nextPlanetId)return false;
  int hex=p<0?~p:s.planetStore.HexIndex[p];var h=YardOffice(s,hex);
  if(h==null||h[Proprietor]!=o||!PortRunning(s,h))return false;
  var nation=s.Players[o];var x=Cabinet(s,o);
  if(act==3&&h[Shipyard]==1){h[DockClosed]^=1;return true;}
  if(act==4){h[WorksOffline]^=1;return true;}
  if(act==5&&h[Shipyard]==1&&h[Upgrade]==0&&nation.Alloy>=32){
   nation.Alloy-=32;s.Players[o]=nation;h[Upgrade]=1;return true;
  }
  if(p<0||!CanLease(s,o,p))return false;
  var a=Plant(s,p);var roads=Network(s,p);
  if(act==0){
   if(Present(s,a)||nation.Alloy<28||nation.Energy<12)return false;
   nation.Alloy-=28;nation.Energy-=12;s.Players[o]=nation;
   a=new int[PlantSize];Array.Copy(h,a,4);a[LeaseStamp]=LayoutSeed(s,p,0);a[WorkMode]=1;
   var f=Establish(s,p);f[Defender]=o;roads=Network(s,p);
   for(int n=0;n<Sites;n++)SetControl(roads,n,o);
   roads[BaseOwner]=o;roads[Secondary]=0;
   RegisterIndustry(s,Key(Facility,p),a);h[TrafficLanes]++;x[License]++;return true;
  }
  if(!Present(s,a)||a[Proprietor]!=o)return false;
  if(act==1){a[WorkMode]^=1;return true;}
  if(act==2&&a[BypassPaid]==0&&nation.Alloy>=16){
   nation.Alloy-=16;s.Players[o]=nation;a[BypassPaid]=roads[Secondary]=1;roads[RoadRevision]++;return true;
  }
  if(act==6)return Engineer(s,p,o,1,0,(roads[Severed]&1)==0);
  if(act==7&&a[ChargeStock]<12)return ChargePlant(s,o,p,a,4);
  return false;
 }
 static bool ChargePlant(GameState s,short o,int p,int[] a,int count){
  int kind=OriginType(s,p);var nation=s.Players[o];
  int power=kind==6?count:kind==4?count:0;
  int material=kind==4?2*count:kind==5?count:0;
  if(nation.Energy<power||nation.Minerals<material)return false;
  nation.Energy-=power;nation.Minerals-=material;s.Players[o]=nation;
  a[ChargeStock]+=count;a[Supplied]+=count;return true;
 }
 static void PlantDay(GameState s,int p,int[] a){
  if(a[LastRun]>s.GameTick)return;
  a[LastRun]=s.GameTick+6;
  short o=(short)a[Proprietor];int hex=a[HostHex],type=OriginType(s,p);
  var hub=YardOffice(s,hex);
  if(!Present(s,a)||!Eligible(s,o)||hub==null||s.planetStore.ColonizationStatus[p]==0||
   a[WorkMode]==0||hub[WorksOffline]!=0||!CanLease(s,o,p)){
   a[BlockReason]=1;a[Spoiled]+=a[PayLoad];a[PayLoad]=0;return;
  }
  var roads=Network(s,p);bool storm=type==5&&((s.GameTick/90+(a[LeaseStamp]&15))%4)==1;
  int pathBlock=storm?1:-1;
  var path=Traverse(s,p,o,-1,2,0,TugBoat,true,pathBlock);
  if(path[0]<0){a[BlockReason]=storm?3:2;a[Spoiled]+=a[PayLoad];a[PayLoad]=0;return;}
  if(a[PayLoad]>0){
   if((storm&&(a[CurrentPath]&3)!=0)||(a[CurrentPath]&roads[Severed])!=0){a[Spoiled]+=a[PayLoad];a[PayLoad]=0;}
   else if(a[ArrivalTick]>s.GameTick)return;
   else{
    int n=a[PayLoad];var nation=s.Players[o];var x=Cabinet(s,o);
    int yield=n*(type==6?5:type==4?2:4);
    if(type==6){nation.Minerals+=yield;x[MiningRuns]++;}
    if(type==4){nation.Alloy+=yield;x[RefiningRuns]++;}
    if(type==5){nation.Energy+=yield;x[SkimmingRuns]++;}
    s.Players[o]=nation;a[Refined]+=yield;a[Quantity]+=n;a[PayLoad]=0;
   }
  }
  int batch=path[4];if(a[ChargeStock]<batch)ChargePlant(s,o,p,a,batch-a[ChargeStock]);
  if(a[ChargeStock]<batch){a[BlockReason]=4;return;}
  a[ChargeStock]-=batch;a[Used]+=batch;a[PayLoad]=batch;a[CurrentPath]=path[3];a[SailingTick]=s.GameTick;
  a[TugDistance]=path[0];a[ArrivalTick]=s.GameTick+Math.Max(18,path[0]/2)+Math.Min(30,hub[Rocks]*3);
  a[BlockReason]=0;
 }
 static void IndustrialDay(GameState s){
  if(s.GameTick%60==3)InspectStations(s);
  if(!industries.TryGetValue(s.CombatControl,out var ids))return;
  var d=Galaxy(s.CombatControl);
  foreach(long key in ids)if(key>>48==Facility)PlantDay(s,(int)key,d[key]);
 }

 // A compact view of the owner's scheduled movements. Each row carries
 // the original passage ID, class, port, leg dates and direction.
 public static int[] Journeys(GameState s,short o,int hex){
  var list=new List<int>();
  if(!Eligible(s,o)||(uint)hex>=(uint)s.nextHexID)return list.ToArray();
  foreach(var kv in Galaxy(s.CombatControl)){
   long t=kv.Key>>48;var a=kv.Value;
   if(t==LineShip||t==Packet){
    if(a[TravelState]!=1||a[ClientId]!=o||a[NowAt]!=hex)continue;
    list.Add(a[SailingNo]);list.Add(t==Packet?1:0);list.Add(a[FromWorld]);
    list.Add(Math.Max(a[Departure],a[LastTravel]));list.Add(a[NextStop]);list.Add(a[Waypoint]);
   }else if(t==Facility&&a[HostHex]==hex&&a[Proprietor]==o&&a[PayLoad]>0){
    list.Add((int)kv.Key);list.Add(2);list.Add((int)kv.Key);
    list.Add(a[SailingTick]);list.Add(a[ArrivalTick]);list.Add(a[CurrentPath]);
   }
   if(list.Count>=6*64)break;
  }
  return list.ToArray();
 }
 const int ViewLease=30;
 static void PublishIndustry(GameState s,GameState target){
  if(!industries.TryGetValue(s.CombatControl,out var ids))return;
  var d=Galaxy(target.CombatControl);var src=Galaxy(s.CombatControl);
  foreach(long key in ids){
   var a=src[key];if(!Present(s,a))continue;
   int hex=a[HostHex];short o=(short)a[Proprietor];
   if(key>>48==Hub){
    d[key]=(int[])a.Clone();
    for(int p=s.hexStore.FirstPlanetIndex[hex];p>=0&&p<=s.hexStore.LastPlanetIndex[hex];p++){
     if(!OrbitOnly(OriginType(s,p)))continue;
     var site=Plant(s,p);
     if(Present(s,site)||CanLease(s,o,p))d[Key(ViewLease,p,o)]=new int[]{hex};
    }
   }else d[key]=(int[])a.Clone();
  }
 }
 static void IndustryPage(GameState s,short o,long[] x,string[] a,int index){
  var d=Galaxy(s.CombatControl);var keys=new List<int>();
  foreach(var pair in d){
   if(pair.Key>>48==Hub&&pair.Value[Proprietor]==o)keys.Add(~pair.Value[HostHex]);
   if(pair.Key>>48==ViewLease&&(int)((pair.Key>>32)&65535)==o)keys.Add((int)pair.Key);
  }
  keys.Sort();a[0]="ORBITAL INDUSTRY";a[9]="No operating station. Build a starbase to manage orbital work.";
  if(keys.Count==0)return;
  index=(index%keys.Count+keys.Count)%keys.Count;
  int p=keys[index],hex=p<0?~p:d[Key(ViewLease,p,o)][0];
  a[27]=index.ToString();a[29]=p.ToString();
  var office=YardOffice(s,hex);var v=p<0?null:Plant(s,p);int type=p<0?-1:OriginType(s,p);
  a[9]="SYSTEM "+hex+"     /     "+(index+1)+" of "+keys.Count+"     /     Station "+office[StationId]+"     Hull "+office[PortHealth];
  a[10]="Dry dock "+(office[Shipyard]==0?"absent":office[DockClosed]!=0?"closed":"open")+"     •     Belt "+(office[BeltOnline]==1?"working":"idle")+"     •     Wrecks "+office[Rocks];
  a[11]="Industrial service "+(office[WorksOffline]==0?"enabled":"suspended")+"     •     Repair bonus "+(office[Upgrade]*30)+"%";
  if(office[Shipyard]>0){a[4]=office[DockClosed]==0?"Close dry dock":"Reopen dry dock";if(office[Upgrade]==0)a[6]="Expand dock · 32 alloy";}
  a[5]=office[WorksOffline]==0?"Suspend works":"Restart works";
  a[13]="LEASES     /     "+x[License]+" built     "+x[MiningRuns]+" ore runs     "+x[RefiningRuns]+" alloy runs     "+x[SkimmingRuns]+" gas runs";
  a[14]="Select a target below the orders. A concession needs a mine or upgraded station.";
  if(p<0){a[16]="No surface settlement is required. Belt production needs mining research.";return;}
  a[16]=(type==6?"BARREN    /    Tug and mine":type==4?"MOLTEN    /    Cooled foundry":"GAS GIANT    /    Skimmer")+"     •     Orbit "+p;
  a[17]=type==6?"One energy per tug load produces 5 minerals.":type==4?"One coolant charge consumes 1 energy and 2 minerals for 2 alloy.":"One mineral for filter media returns 4 energy. Storms close the direct lane.";
  if(v==null){a[1]="Commission facility";a[18]="Build cost    28 alloy + 12 energy.";return;}
  a[2]=v[WorkMode]==0?"Resume facility":"Idle facility";
  if(v[BypassPaid]==0)a[3]="Detour · 16 alloy";
  a[7]=(Network(s,p)[Severed]&1)==0?"Sever main link":"Repair main link";
  a[8]="Stock four charges";
  a[18]="Status    "+(v[WorkMode]==0?"Idle":"Running|Blockaded or offline|Route cut|Storm bound|Inputs exhausted".Split('|')[v[BlockReason]]);
  a[19]="Charges "+v[ChargeStock]+"     Used "+v[Used]+"     In transit "+v[PayLoad]+"     Total output "+v[Refined];
  a[20]="Route cost "+v[TugDistance]+"     "+((v[CurrentPath]&3)!=0?"Direct":"Detour")+"     Detour "+(v[BypassPaid]==1?"installed":"absent");
  a[21]="Scheduled arrival    "+(v[PayLoad]>0?"tick "+v[ArrivalTick]:"none");
 }
}
