using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // One edge bit per line on the immutable survey. Supply can only follow
 // developed corridors. A scouting path cannot carry a column of trucks.
 const int TerrainKey=0,BaseOwner=1,RoadRevision=2,Severed=3,Secondary=4,ArriveBy=5,
  Shipment=6,OriginPort=7,InUse=8,TransitMask=9,TrafficTime=10,NextConvoy=11,
  AirFilters=12,Heat=13,HeatSpent=14,FiltersSpent=15,HeatBought=16,FiltersBought=17,
  LinkChange=18,LostFreight=19,LastRoute=20,LastYield=21,LastReceipt=22,UpdatedUse=23,
  LastRepair=24,AirClient=25,AirLimit=26,FirstTank=27,SecondTank=28,InTransitAir=29,FirstBill=30,SecondBill=31,ControlBase=32,RepairBase=ControlBase+Sites,LocalStores=RepairBase+Sites,
  Trenches=LocalStores+Sites,SeenByAttacker=Trenches+Sites,NetworkSize=SeenByAttacker+8,
  Commercial=SeenByAttacker+2,EnRoute=SeenByAttacker+3,Market=SeenByAttacker+4;
 static void CheckRoads(int[] a,int[] front){
  if(front==null||a[TerrainKey]!=front[BodyStamp]||a[Shipment]<0||a[Shipment]>2||
    a[Shipment]>front[Port]||(uint)a[OriginPort]>=Sites||a[AirFilters]<0||a[Heat]<0||
    a[Heat]+(long)a[HeatSpent]!=a[HeatBought]||a[AirFilters]+(long)a[FiltersSpent]!=a[FiltersBought]||
    (uint)a[Secondary]>1)throw new InvalidDataException("Surface ledger");
  long total=0;
  for(int n=0;n<Sites;n++){
   if(a[ControlBase+n]<-1||a[ControlBase+n]>510||a[LocalStores+n]<0||(uint)a[RepairBase+n]>100||
      (uint)a[Trenches+n]>100)throw new InvalidDataException("Surface inventory");
   total+=a[LocalStores+n];
  }
  if(a[Market]<0||a[Market]>front[Capital]||a[Commercial]<0||a[EnRoute]<0||a[EnRoute]>a[Commercial]||
      (long)a[Commercial]+a[FirstTank]+a[SecondTank]>a[LocalStores+2])throw new InvalidDataException("Merchant inventory");
  if(a[FirstTank]<0||a[SecondTank]<0||a[FirstTank]+(long)a[SecondTank]>a[LocalStores+2]||
     (uint)a[AirClient]>511||(uint)a[InTransitAir]>(uint)a[Shipment])throw new InvalidDataException("Oxygen manifest");
  if(total!=front[Port])throw new InvalidDataException("Unbalanced port inventory");
 }
 public static int[] Network(GameState s,int p)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Site,p));
 static int[] OpenNetwork(GameState s,int p,int[] front){
  var a=Network(s,p);if(a!=null)return a;
  a=new int[NetworkSize];a[TerrainKey]=front[BodyStamp];a[BaseOwner]=front[Defender];a[LastRoute]=-1;
  a[LastRepair]=-1;a[UpdatedUse]=-1;
  for(int n=0;n<Sites;n++)a[ControlBase+n]=front[Defender];
  Galaxy(s.CombatControl).Add(Key(Site,p),a);PlanWorks(s,p,a);
  return a;
 }
 static void PlanWorks(GameState s,int p,int[] a){
  int month=s.GameTick/60;if(a[UpdatedUse]==month)return;a[UpdatedUse]=month;
  var use=LandUse(s,p);int row=SiteBase+4*LocalWidth;
  int available=use[row+Residents]>0&&use[1]+use[2]>=4?1:0;
  if(available!=a[Secondary]){a[Secondary]=available;a[RoadRevision]++;}
 }
 static bool Receives(GameState s,int p,short o,int n){
  if(n==0)n=2;
  if((uint)n>=Sites||OccupationRules.PlanetController(s,p)!=o)return false;
  var a=Network(s,p);if(a!=null&&(a[ControlBase+n]!=o||a[RepairBase+n]>=80))return false;
  if(n==2)return true;
  return LandUse(s,p)[SiteBase+n*LocalWidth+Landing]!=0;
 }
 static void LandGoods(GameState s,int p,int n,int amount,int fuel,int filters,int ticket){
  if(n==0)n=2;
  var a=Network(s,p);var front=FrontAt(s,p);
  a[LocalStores+n]+=amount;front[Port]+=amount;
  a[Heat]+=fuel;a[HeatBought]+=fuel;a[AirFilters]+=filters;a[FiltersBought]+=filters;a[LastReceipt]=ticket;
 }
 static int LinkMask(int n)=>1<<n;
 static bool OwnPlot(GameState s,int p,short viewer)=>OccupationRules.PlanetController(s,p)==viewer;
 static bool HasLocalReport(GameState s,int p,int[] a,int site,short viewer){
  if(viewer<0||OwnPlot(s,p,viewer))return true;
  if(a==null)return false;
  return a[ControlBase+site]==viewer||a[SeenByAttacker]==viewer+1&&(a[SeenByAttacker+1]&(1<<site))!=0;
 }
 static bool Passes(GameState s,int p,int[] map,int[] a,int line,int mode,bool supply,short owner,short viewer,int omit){
  int edge=LinesAt(map)+line*5,from=map[edge],to=map[edge+1],kind=map[edge+2];
  if(omit==from||omit==to||(map[edge+3]&mode)==0)return false;
  bool known=HasLocalReport(s,p,a,from,viewer)&&HasLocalReport(s,p,a,to,viewer);
  if(!known&&!supply&&viewer>=0&&FieldCopy(s,viewer,p) is int[] observed)
   return (kind!=Bypass||observed[OpenBranch]!=0)&&(observed[CutsSeen]&LinkMask(line))==0;
  if(kind==Bypass&&!known)return false;
  if(supply&&kind==Trail)return false;
  if(!known||a==null)return !supply||kind!=Bypass;
  if((a[Severed]&LinkMask(line))!=0||a[RepairBase+from]>=80||a[RepairBase+to]>=80)return false;
  if(kind==Bypass&&a[Secondary]==0&&(supply||mode==Armour||map[0]==1||map[0]==7))return false;
  if(supply){
   if(a[ControlBase+from]!=owner||a[ControlBase+to]!=owner)return false;
   if(map[0]==3&&a[Heat]<=0||map[0]==7&&a[AirFilters]<=0)return false;
  }
  return true;
 }
 // Return total cost, next site, first line, route mask and bottleneck.
 // Negative viewer means authoritative resolution only, never an AI preview.
 static int[] NoLink(){var a=new int[5];a[0]=a[1]=a[2]=-1;return a;}
 static int[] Traverse(GameState s,int p,short owner,short viewer,int start,int goal,int mode,bool supply,int omit){
  var fail=NoLink();
  if((uint)start>=Sites||(uint)goal>=Sites||start==omit||goal==omit||!Eligible(s,owner))return fail;
  if(viewer>=0&&GroundEstimate(s,viewer,p,0)<0&&ArmyAt(s,p)?[Invader]!=viewer)return fail;
  int[] map=RoadChart(s,p),a=Network(s,p);int visited=0;
  int[] dist=new int[Sites],previous=new int[Sites],via=new int[Sites];
  Array.Fill(dist,int.MaxValue);dist[start]=0;
  for(int iteration=0;iteration<Sites;iteration++){
   int at=-1,minimum=int.MaxValue;
   for(int j=0;j<Sites;j++)if((visited&(1<<j))==0&&dist[j]<minimum){minimum=dist[j];at=j;}
   if(at<0)break;
   visited|=1<<at;if(at==goal)break;
   for(int j=0;j<map[4];j++){
    int line=LinesAt(map)+5*j,left=map[line],right=map[line+1];
    int next=at==left?right:at==right?left:-1;
    if(next<0||(visited&(1<<next))!=0||!Passes(s,p,map,a,j,mode,supply,owner,viewer,omit))continue;
    int price=map[line+4];bool known=HasLocalReport(s,p,a,next,viewer);
    if(a!=null&&known){
     price+=a[RepairBase+next]/10;
     if(!supply&&a[ControlBase+next]!=owner&&next!=goal)price+=12;
    }
    if(map[line+2]==Bypass)price+=14;
    if(mode==Foot&&map[0]==8)price+=6;
    if(mode==Armour)price=Math.Max(2,price*3/4);
    if(map[0]==2&&next!=7&&next!=2)price+=4;
    if(minimum+price>=dist[next])continue;
    dist[next]=minimum+price;previous[next]=at;via[next]=j;
   }
  }
  if(dist[goal]==int.MaxValue)return fail;
  int mask=0,bottleneck=2,first=-1,hop=goal;
  for(int n=goal;n!=start;n=previous[n]){
   int j=via[n];mask|=1<<j;first=j;hop=n;
   if(map[LinesAt(map)+5*j+2]==Bypass)bottleneck=1;
  }
  return new int[]{dist[goal],hop,first,mask,bottleneck};
 }
 public static int[] RoutePreview(GameState s,int p,short viewer,int start,int goal,int mode,bool supply){
  if((uint)p>=(uint)s.nextPlanetId||!Eligible(s,viewer))return NoLink();
  return Traverse(s,p,viewer,viewer,start,goal,mode,supply,-1);
 }
 static int CarrierMode(int type)=>type==7?Seal:OrbitOnly(type)?TugBoat:Lift;
 public static int LandingAccess(GameState s,int p,short o,int n,int mode){
  if((uint)p>=(uint)s.nextPlanetId||(uint)n>=Sites||GroundEstimate(s,o,p,0)<0||OrbitOnly(OriginType(s,p)))return -1;
  if(n!=2&&n!=4&&n!=11)return -1;
  var a=Network(s,p);if(a!=null&&HasLocalReport(s,p,a,n,o)&&a[RepairBase+n]>=80)return -1;
  var map=SurveyWorld(s,p);int cell=map[MapHeader+SurveyCell(map,n)];
  if(map[0]==7&&mode!=Seal||map[0]==1&&mode!=Lift||mode==TugBoat)return -1;
  return 4+((cell&Danger)!=0?5:0)+((cell&Ridge)!=0?4:0)+(n==11?6:0);
 }
 public static int ObjectiveValue(GameState s,int p,short viewer,int site,int mission){
  if(!Eligible(s,viewer)||(uint)p>=(uint)s.nextPlanetId||(uint)site>=Sites||GroundEstimate(s,viewer,p,0)<0)return -1;
  int type=OriginType(s,p);if(OrbitOnly(type))return -1;
  bool own=OwnPlot(s,p,viewer);var a=Network(s,p);
  bool close=HasLocalReport(s,p,a,site,viewer);
  int civilians=0,production=0,store=0;
  if(close&&own){
   var land=LandUse(s,p);int row=SiteBase+site*LocalWidth;
   production=land[row+Priority];civilians=land[row+Residents];
   if(a!=null)store=a[LocalStores+site];
  }else if(site==0)civilians=Math.Max(0,GroundEstimate(s,viewer,p,5))/2;
  int mode=CarrierMode(type);
  var live=Traverse(s,p,viewer,viewer,2,0,mode,true,-1);
  var cut=Traverse(s,p,viewer,viewer,2,0,mode,true,site);
  int impact=live[0]<0?0:cut[0]<0?90:Math.Min(55,Math.Max(0,cut[0]-live[0]));
  return Math.Max(0,(site==0?40:site==2?25:0)+impact*(mission==1?2:1)+production+
     Math.Min(50,store)*(mission==2?3:1)-civilians*(mission==3?5:1));
 }
 static void ChangeLink(GameState s,int p,int line,bool sever){
  var a=Network(s,p);int before=a[Severed];
  if(sever)a[Severed]|=LinkMask(line);else a[Severed]&=~LinkMask(line);
  if(before!=a[Severed]){a[RoadRevision]++;a[LinkChange]=s.GameTick;}
 }
 public static bool Engineer(GameState s,int p,short o,int node,int line,bool destroy){
  if(!Eligible(s,o)||(uint)p>=(uint)s.nextPlanetId||(uint)node>=Sites||s.AiViewBase!=null)return false;
  var a=Network(s,p);
  if(a==null){
   if(!destroy||s.planetStore.ColonizationStatus[p]!=0||OrbitOnly(OriginType(s,p))||
      OccupationRules.PlanetController(s,p)!=o||s.Players[o].Alloy<1)return false;
  }else if(a[ControlBase+node]!=o||a[LastRepair]==s.GameTick)return false;
  var m=SurveyWorld(s,p);if((uint)line>=(uint)m[4]||(m[LineBase+line*5]!=node&&m[LineBase+line*5+1]!=node))return false;
  if(a==null){Establish(s,p);a=Network(s,p);}
  if(((a[Severed]&LinkMask(line))!=0)==destroy)return false;
  var nation=s.Players[o];int bill=destroy?1:3+m[LineBase+5*line+4]/12;
  if(nation.Alloy<bill)return false;
  nation.Alloy-=bill;s.Players[o]=nation;a[LastRepair]=s.GameTick;ChangeLink(s,p,line,destroy);return true;
 }
 public static int MarchCost(GameState s,int p,short o,int from,int to,int mode){
  var route=RoutePreview(s,p,o,from,to,mode,false);
  if(route[0]<0)return -1;
  int cost=(route[0]+7)/8,type=OriginType(s,p);
  if(type==2&&from!=7&&to!=7)cost*=2;
  if(type==3||type==7)cost+=2;
  return cost;
 }
 // A charter travels with specific port stock. Each tanker has to finish
 // its own inland journey. Extra consignments remain ordinary relief.
 static void UnshipAir(GameState s,short o,int p,int count,int due,int ticket){
  var f=Establish(s,p);var a=Network(s,p);
  int tools=f[Biome]==3||f[Biome]==7?count/2:0;
  int goods=count-tools;
  LandGoods(s,p,2,goods,f[Biome]==3?tools:0,f[Biome]==7?tools:0,ticket);
  f[Deposited]+=goods;
  var x=Cabinet(s,o);if(due!=x[Due]||due<s.GameTick)return;
  if(a[AirClient]!=o+1||a[AirLimit]!=due){
   a[FirstTank]=a[SecondTank]=a[InTransitAir]=0;
   a[AirClient]=o+1;a[AirLimit]=due;
  }
  if(a[FirstTank]==0){a[FirstTank]=goods;a[FirstBill]=ticket;}
  else if(a[SecondTank]==0){a[SecondTank]=goods;a[SecondBill]=ticket;}
 }
 static void InlandAir(GameState s,short o,int p,int[] a){
  int moved=a[InTransitAir];
  while(moved>0&&a[FirstTank]>0){
   int take=Math.Min(moved,a[FirstTank]);moved-=take;a[FirstTank]-=take;
   if(a[FirstTank]!=0)break;
   a[FirstTank]=a[SecondTank];a[FirstBill]=a[SecondBill];a[SecondTank]=a[SecondBill]=0;
   if(a[AirClient]==o+1&&a[AirLimit]==Cabinet(s,o)[Due]&&p==s.Players[o].HomeWorldPlanetId)
    Deliver(s,o,s.planetStore.HexIndex[p]);
  }
 }
 static void CarrySupplies(GameState s,int p,int[] front,short o){
  var a=OpenNetwork(s,p,front);PlanWorks(s,p,a);
  if(front[Port]<=0||a[NextConvoy]>s.GameTick)return;
  int kind=front[Biome];int node=a[OriginPort];
  if(a[Shipment]>0){
   if(a[InUse]!=a[RoadRevision]){
    // A change elsewhere on the planet must not restart every truck.
    // A closed edge cancels this trip. New costs are quoted at dispatch.
    var m=RoadChart(s,p);bool open=true;
    for(int j=0;j<m[4];j++)if((a[TransitMask]&LinkMask(j))!=0&&
       !Passes(s,p,m,a,j,CarrierMode(kind),true,o,-1,-1)){open=false;break;}
    if(open)a[InUse]=a[RoadRevision];
   }
   if(a[InUse]==a[RoadRevision]&&a[ArriveBy]>s.GameTick)return;
   if(a[InUse]==a[RoadRevision]&&a[ArriveBy]<=s.GameTick){
    int n=a[Shipment];a[LocalStores+node]-=n;front[Port]-=n;front[Capital]+=n;front[Through]+=n;
    if(kind==3){a[Heat]--;a[HeatSpent]++;}
    if(kind==7){a[AirFilters]--;a[FiltersSpent]++;}
    a[Commercial]-=a[EnRoute];a[Market]+=a[EnRoute];
    Notice(s,p,node,o,LocalReceipt,n);
    if(node==2&&a[InTransitAir]>0)InlandAir(s,o,p,a);
    a[LastYield]=n;a[TrafficTime]=s.GameTick;
   }
   a[Shipment]=a[InTransitAir]=a[EnRoute]=0;a[TransitMask]=0;
  }
  if(front[Port]<=0)return;
  a[NextConvoy]=s.GameTick+4;a[LastRoute]=-1;
  for(int n=0;n<Sites;n++){
   if(a[LocalStores+n]<=0)continue;
   var path=Traverse(s,p,o,-1,n,0,CarrierMode(kind),true,-1);
   if(path[0]<0)continue;
   int delay=Math.Max(2,(path[0]+9)/10);
   a[LastRoute]=path[0];a[TransitMask]=path[3];a[OriginPort]=n;
   a[Shipment]=Math.Min(path[4],a[LocalStores+n]);a[InUse]=a[RoadRevision];
   a[InTransitAir]=n==2?Math.Min(a[Shipment],a[FirstTank]+a[SecondTank]):0;
   a[EnRoute]=n==2?Math.Min(a[Commercial],a[Shipment]-a[InTransitAir]):0;
   a[NextConvoy]=a[ArriveBy]=s.GameTick+delay;return;
  }
 }
}
