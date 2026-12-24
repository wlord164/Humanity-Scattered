using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;
using Chronos.Simulation;

public static partial class Navy {
 // The unit slots partition the native force, never a second troop pool.
 // 0..3 expedition, 4..7 garrison. Archive the leg in progress to preserve
 // the time already spent when a route closes or the commander redirects.
 const int CampaignSeed=0,Invader=1,Incumbent=2,Beach=3,InStores=4,Began=5,
  Landed=6,Conscript=7,Returned=8,Capitulated=9,Detained=10,Result=11,
  CellDamage=12,LocalRevolt=13,Refitted=14,CivilHarm=15,ShellHits=16,
  GroundKills=17,HomeKills=18,InUseFood=19,BreachAt=20,Deficit=21,
  ChangeAt=22,RebelKills=23,FirstFormation=32,FormationWidth=16,
  ArmyWidth=FirstFormation+8*FormationWidth;
 const int BodyCount=0,PositionAt=1,NextAt=2,MarchTo=3,ProgressAt=4,
  TravelTime=5,CurrentLine=6,Directive=7,Deprivation=8,Motion=9,BlockedSince=10,
  Arrived=11,PlatoonId=12,Identified=13,SupplyState=14,OrderTime=15;
 const int SelectedWorld=285,SelectedZone=286,SelectedBody=287;
 public static int[] ArmyAt(GameState s,int p)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Army,p));
 static int RankAt(int k)=>FirstFormation+FormationWidth*k;
 static int Headcount(int[] b,int side,int node=-1){
  int total=0;
  for(int k=4*side;k<4*side+4;k++){
   int i=RankAt(k);if(node<0||b[i+PositionAt]==node)total=checked(total+b[i]);
  }
  return total;
 }
 static void CheckArmy(int[] b,int[] front){
  if(front==null||b[CampaignSeed]!=front[BodyStamp]||b[Invader]<-1||b[Invader]>510||
     b[InStores]<0||(uint)b[Beach]>=Sites||b[Incumbent]<0||b[Incumbent]>510||(uint)b[LocalRevolt]>100)throw new InvalidDataException("Invalid theatre");
  for(int k=0;k<8;k++){
   int i=RankAt(k);
   if(b[i]<0||(uint)b[i+PositionAt]>=Sites||(uint)b[i+NextAt]>=Sites||(uint)b[i+MarchTo]>=Sites||
    (uint)b[i+Directive]>3||b[i+ProgressAt]<0||b[i+TravelTime]<b[i+ProgressAt]||
    b[i+CurrentLine]<-1||b[i+CurrentLine]>=LineLimit||b[i]>0&&b[i+Motion]!=CarrierMode(front[Biome]))
    throw new InvalidDataException("Invalid formation");
  }
 }
 static int[] Theatre(GameState s,int p){
  var b=ArmyAt(s,p);if(b!=null)return b;
  var a=Establish(s,p);b=new int[ArmyWidth];b[CampaignSeed]=a[BodyStamp];b[Invader]=-1;b[Incumbent]=a[Defender];b[Beach]=2;
  Galaxy(s.CombatControl)[Key(Army,p)]=b;return b;
 }
 static int OpenSlot(int[] b,int side,int site){
  int empty=-1,joint=-1;
  for(int k=4*side;k<4*side+4;k++){
   int i=RankAt(k);
   if(b[i]==0&&empty<0)empty=i;
   else if(b[i]>0&&b[i+PositionAt]==site&&b[i+TravelTime]==0)joint=i;
  }
  return empty<0?joint:empty;
 }
 static void JoinGround(GameState s,int p,int[] b,int side,int node,int men,int goal,bool split){
  while(men>0){
   int i=OpenSlot(b,side,node);
   if(i<0)throw new InvalidDataException("No landing berth");
   if(b[i]>0){b[i]+=men;return;}
   int size=split&&men>=36&&i<RankAt(4*side+2)&&b[i+FormationWidth]==0?men/2+men%2:men;
   Array.Clear(b,i,FormationWidth);b[i]=size;b[i+PositionAt]=b[i+NextAt]=node;b[i+CurrentLine]=-1;
   b[i+MarchTo]=goal;b[i+Motion]=CarrierMode(OriginType(s,p));b[i+Arrived]=s.GameTick;
   b[i+PlatoonId]=++b[ChangeAt];men-=size;split=false;
  }
 }
 static int BeachFor(GameState s,short o,int p){
  if(Ledger((s.AiViewBase??s).CombatControl).TryGetValue(~o,out var x)&&x.Length>SelectedBody&&x[SelectedWorld]==p+1&&x[SelectedBody]==LayoutSeed(s,p,0))
   return x[SelectedZone]==4?4:x[SelectedZone]==11?11:2;
  var b=ArmyAt(s,p);if(b!=null&&b[Invader]==o)return b[Beach];
  return s.Players[o].IsAI?ChooseZone(s,p,o):2;
 }
 public static bool SetBeach(GameState s,short o,int p,int site){
  if(s.AiViewBase!=null||!Eligible(s,o)||(uint)p>=(uint)s.nextPlanetId||LandingAccess(s,p,o,site,CarrierMode(OriginType(s,p)))<0)return false;
  var x=Cabinet(s,o);x[SelectedWorld]=p+1;x[SelectedZone]=site;x[SelectedBody]=LayoutSeed(s,p,0);return true;
 }
 static string BeachBlock(GameState s,int id,int p){
  if(!Galaxy((s.AiViewBase??s).CombatControl).ContainsKey(Key(Chart,0)))return null;
  short o=s.unitStore.Owner[id];int n=BeachFor(s,o,p);var b=ArmyAt(s,p);var a=Network(s,p);
  if(a!=null&&HasLocalReport(s,p,a,n,o)&&a[RepairBase+n]>=80)return "Landing ground disabled. Select another zone.";
  if(b!=null&&b[Invader]==o&&OpenSlot(b,0,n)<0)return "No free formation. Reinforce a stationary beach unit.";
  return null;
 }
 internal static short UnmanagedBattle(short owner,GameState s,int p)=>owner>=0&&ArmyAt(s,p)?[Invader]==owner?(short)-1:owner;
 static int LandingStores(int[] stores)=>Math.Min(stores[Spare],60)/5;
 internal static void TouchDown(GameState s,Command cmd){
  int p=cmd.PlanetId;short o=cmd.Owner,d=OccupationRules.PlanetController(s,p);
  if(!Eligible(s,o)||!Eligible(s,d))return;
  int node=BeachFor(s,o,p);var b=Theatre(s,p);var a=Network(s,p);var f=FrontAt(s,p);
  var ps=s.planetStore;int count=ps.ReadInvasionTroops(p);
  if(b[Invader]!=o||b[Incumbent]!=d){
   if(a[BaseOwner]!=d)ChangeGarrison(s,p,b,a,d);
   Array.Clear(b,FirstFormation,ArmyWidth-FirstFormation);
   b[Invader]=o;b[Incumbent]=d;b[Beach]=node;b[Began]=s.GameTick;b[Result]=b[Deficit]=0;
   b[Landed]=b[Returned]=b[Detained]=b[Capitulated]=b[GroundKills]=b[HomeKills]=b[InStores]=b[InUseFood]=0;
   a[SeenByAttacker]=o+1;a[SeenByAttacker+1]=0;f[Defender]=d;
   int home=ps.ReadGarrisonTroops(p);b[Conscript]=home;
   int picket=home>=12?home/4:0;
   if(picket>0)JoinGround(s,p,b,1,2,picket,2,false);
   JoinGround(s,p,b,1,0,home-picket,0,false);
  }
  int wave=count-Headcount(b,0);if(wave<=0)return;
  var r=ShipStores(s,cmd.EntityId);if(r!=null){
   int parts=LandingStores(r);r[Spare]-=parts*5;r[RepairUse]+=parts*5;b[InStores]+=parts;
  }
  b[Landed]+=wave;
  int fire=InvasionSystem.DefenseBonusPermille(ps,p)+a[Trenches+node]*3;
  int hits=(int)Math.Min(wave,((long)fire*wave)/4000+(a[RepairBase+node]>=80?wave/3:0));
  ps.InvasionTroops[p]-=hits;f[LostAttackers]+=hits;b[GroundKills]+=hits;
  Notice(s,p,node,o,ActionLoss,hits);
  JoinGround(s,p,b,0,node,wave-hits,0,true);
  a[SeenByAttacker+1]|=1<<node;
 }
 static int ReliefSite(GameState s,int p,short o){
  var a=Network(s,p);if(a==null||!Eligible(s,o))return -1;
  if(Ledger(s.CombatControl).TryGetValue(~o,out var x)&&x[SelectedWorld]==p+1&&x[SelectedBody]==LayoutSeed(s,p,0)){
   int n=(int)x[SelectedZone];
   return (n==2||n==4||n==11)&&a[ControlBase+n]==o&&a[RepairBase+n]<80?n:-1;
  }
  if(a[ControlBase+2]==o&&a[RepairBase+2]<80)return 2;
  if(a[ControlBase+4]==o&&a[RepairBase+4]<80)return 4;
  return a[ControlBase+11]==o&&a[RepairBase+11]<80?11:-1;
 }
 static void Reinforcements(GameState s,int p,int men,int zone){
  var b=ArmyAt(s,p);if(b==null||b[Invader]<0)return;
  JoinGround(s,p,b,1,zone,men,1,false);b[Conscript]+=men;
 }
 static void SetControl(int[] a,int node,int o){
  if(a[ControlBase+node]==o)return;
  a[ControlBase+node]=o;a[Trenches+node]=0;a[RoadRevision]++;
 }
 static void DamageWorks(GameState s,int p,int[] b,int n,int damage,bool native){
  var a=Network(s,p);int loss=Math.Min(damage,100-a[RepairBase+n]);if(loss<=0)return;
  a[RepairBase+n]+=loss;a[RoadRevision]++;b[CellDamage]+=loss;
  var ps=s.planetStore;
  short d=OccupationRules.PlanetController(s,p);
  Notice(s,p,n,d,WorksLoss,loss);
  if(!native){
   int pain=Math.Min(ps.ReadHappiness(p),loss);ps.Happiness[p]-=pain;b[CivilHarm]+=pain;Notice(s,p,n,d,Distress,pain);
   s.PlanetDevastation[p]=Math.Min(60,BombardmentRules.Devastation(s,p)+Math.Max(1,loss/5));
  }
  if(a[RepairBase+n]>=80)a[Trenches+n]=0;
 }
 internal static void SurfaceStrike(GameState s,int fleet,ref BombardOrder order){
  int p=order.Planet;if(!Eligible(s,OccupationRules.PlanetController(s,p))||!Eligible(s,order.Owner))return;
  var b=Theatre(s,p);b[ShellHits]++;
  int n=order.Mode==2?(b[ShellHits]%2==0?0:5):6;
  b[24]=s.planetStore.ReadHappiness(p);b[25]=s.planetStore.ReadPopulation(p);b[26]=s.planetStore.ReadGarrisonTroops(p);
  b[27]=n;b[28]=OccupationRules.PlanetController(s,p)+1;
  DamageWorks(s,p,b,n,(order.Mode==2?14:6)+BombardmentRules.Strength(s,fleet),true);
  var a=Network(s,p);a[Trenches+n]=Math.Max(0,a[Trenches+n]-20);
 }
 public static bool RestoreWorks(GameState s,int p,short o,int n){
  if(!Eligible(s,o)||(uint)p>=(uint)s.nextPlanetId||(uint)n>=Sites||s.AiViewBase!=null||!OwnPlot(s,p,o))return false;
  var a=Network(s,p);var b=ArmyAt(s,p);
  if(a==null||b==null||a[ControlBase+n]!=o||a[RepairBase+n]<=0||a[LastRepair]==s.GameTick||Headcount(b,0,n)>0)return false;
  var player=s.Players[o];int repair=Math.Min(a[RepairBase+n],15),bill=(repair+4)/5;
  if(player.Alloy<bill||player.Energy<bill)return false;
  player.Alloy-=bill;player.Energy-=bill;s.Players[o]=player;
  a[RepairBase+n]-=repair;a[LastRepair]=s.GameTick;a[RoadRevision]++;b[Refitted]+=repair;Notice(s,p,n,o,Reopened,repair);
  int after=BombardmentRules.Devastation(s,p)-Math.Max(1,repair/5);
  if(after>0)s.PlanetDevastation[p]=after;else s.PlanetDevastation.Remove(p);
  return true;
 }
 static bool CanMobilize(GameState s,short o,int p,bool carrier){
  var b=ArmyAt(s,p);
  if(b==null||b[Invader]<0||b[Incumbent]!=o)return true;
  if(!carrier&&Network(s,p)[ControlBase]==o&&Headcount(b,0,0)==0&&OpenSlot(b,1,0)>=0)return true;
  if(s.AiViewBase==null&&!s.Players[o].IsAI)
   NotificationCenter.Push(o,carrier?"Garrison already mobilised.":"Recruiting suspended. Secure the capital or land a reserve.",NotificationCenter.Severity.Warning);
  return false;
 }
 internal static bool RequestMuster(CommandSystem c,short o,int p,bool carrier)=>CanMobilize(c._state,o,p,carrier);
 internal static bool ConfirmMuster(GameState s,Command cmd,bool carrier)=>CanMobilize(s,cmd.Owner,cmd.PlanetId,carrier);
 static bool CarrierReady(GameState s,int p,short o,int id){
  return id>=0&&id<s.nextUnitID&&s.unitStore.Owner[id]==o&&s.unitStore.ReadType(id)==14&&
    s.unitStore.ReadCurrentHealth(id)>0&&!InvasionRules.CarrierInTransit(s,id)&&
    InvasionRules.CarrierSystem(s,id)==s.planetStore.HexIndex[p]&&Raiders(s,id)==null&&!UnderTow(s,id)&&
    !InvasionRules.HasScheduledLanding(s,o,id);
 }
 static int EscapeHull(GameState s,int p,short o){
  for(int id=0;id<s.nextUnitID;id++)if(CarrierReady(s,p,o,id)&&s.unitStore.ReadTroopsCarried(id)<InvasionSystem.TransportCapacity(14))return id;
  return -1;
 }
 // 0 delegate, 1 hold, 2 march, 3 fall back. A change of destination
 // completes the current leg. Halt and retreat turn back along that leg.
 public static string MarchOrder(GameState s,int p,short o,int k,int token,int action,int goal){
  if(!Eligible(s,o)||(uint)p>=(uint)s.nextPlanetId||s.AiViewBase!=null||(uint)k>=8||(uint)action>3||(uint)goal>=Sites)return "Invalid command.";
  var b=ArmyAt(s,p);int i=RankAt(k);
  if(b==null||b[Invader]<0||(k<4?b[Invader]:b[Incumbent])!=o||b[i]==0||b[i+PlatoonId]!=token)return "Formation no longer available.";
  int at=b[i+PositionAt];
  if(action==1)goal=at;
  if(action==3){
   goal=k<4?b[Beach]:0;
   if(k<4&&EscapeHull(s,p,o)<0)return "No friendly transport with space in orbit.";
  }
  if(action==2&&goal!=at&&RoutePreview(s,p,o,at,goal,b[i+Motion],false)[0]<0)return "No surveyed route to this objective.";
  if((action==1||action==3)&&b[i+TravelTime]>0){
   int elapsed=b[i+ProgressAt];b[i+TravelTime]=elapsed;b[i+ProgressAt]=0;b[i+NextAt]=at;b[i+CurrentLine]=-1;
  }
  b[i+OrderTime]=s.GameTick;b[i+Directive]=action;b[i+MarchTo]=goal;b[i+BlockedSince]=0;return null;
 }
 static void LoseGround(GameState s,int p,int[] b,int k,int lost,bool capitulate){
  int i=RankAt(k);lost=Math.Min(b[i],lost);if(lost<=0)return;
  b[i]-=lost;var f=FrontAt(s,p);var ps=s.planetStore;
  if(k<4)ps.InvasionTroops[p]-=lost;else ps.GarrisonTroops[p]-=lost;
  Notice(s,p,b[i+PositionAt],(short)b[Invader+k/4],capitulate?PrisonerLoss:ActionLoss,lost);
  if(capitulate)b[k<4?Detained:Capitulated]+=lost;
  else{b[k<4?GroundKills:HomeKills]+=lost;f[k<4?LostAttackers:LostDefenders]+=lost;}
 }
 static void RosterChanges(GameState s,int p,int[] b){
  // Native bombardment, recruitment and other transfers post to PlanetStore
  // first. Only the distribution changes here.
  var ps=s.planetStore;int diff=ps.ReadGarrisonTroops(p)-Headcount(b,1);
  if(diff>0){
   if(OpenSlot(b,1,0)>=0)JoinGround(s,p,b,1,0,diff,0,false);
   else b[RankAt(7)]+=diff;
   b[Conscript]+=diff;
  }else if(diff<0){
   b[HomeKills]-=diff;FrontAt(s,p)[LostDefenders]-=diff;
   for(int k=4;k<8&&diff<0;k++){
    int i=RankAt(k),d=Math.Min(-diff,b[i]);b[i]-=d;diff+=d;
   }
  }
 }
 static void FeedArmy(GameState s,int p,int[] b,int side){
  int total=Headcount(b,side);if(total<=0)return;
  var f=FrontAt(s,p);short o=(short)b[Invader+side];int type=f[Biome];
  int need=GroundDemand(type,total);int root=side==0?b[Beach]:0;
  if(side==0&&b[InStores]<need&&Network(s,p)[ControlBase+root]==o){
   var w=ForwardStock(s,o,f[SiteHex]);if(w!=null&&w[6]>0&&!Interdicted(s,o,f[SiteHex])){
    int take=Math.Min(w[6],need-b[InStores]);w[6]-=take;w[16]+=take;b[InStores]+=take;Cabinet(s,o)[IssuedStock]+=take;
   }
  }
  int paid=Math.Min(need,side==0?b[InStores]:f[Capital]);
  if(paid<need){
   Notice(s,p,root,o,FieldShortage,need-paid);
   if(side==1&&f[Port]>0&&f[Capital]==0)DamageWorks(s,p,b,0,1,false);
  }
  if(side==0){b[InStores]-=paid;b[InUseFood]+=paid;}else{f[Capital]-=paid;f[Consumed]+=paid;var stock=Network(s,p);stock[Market]=Math.Min(stock[Market],f[Capital]);}
  for(int k=side*4;k<side*4+4;k++){
   int i=RankAt(k);if(b[i]==0)continue;
   int node=b[i+PositionAt];
   bool link=node==root||Traverse(s,p,o,-1,root,node,b[i+Motion],true,-1)[0]>=0;
   b[i+SupplyState]=link?(paid==need?1:0):-1;
   if(paid<need||!link){
    b[i+Deprivation]+=type==2&&node!=7&&node!=2?2:1;
    if(b[i+Deprivation]>=4)LoseGround(s,p,b,k,Math.Max(1,b[i]/14),false);
    if(b[i+Deprivation]>=8)LoseGround(s,p,b,k,b[i],true);
   }else b[i+Deprivation]=Math.Max(0,b[i+Deprivation]-2);
  }
 }
 static void Column(GameState s,int p,int[] b,int[] a,int k){
  int i=RankAt(k);if(b[i]<=0)return;
  int side=k/4,at=b[i+PositionAt],order=b[i+Directive],goal=b[i+MarchTo];short o=(short)b[Invader+side];
  bool enemy=Headcount(b,1-side,at)>0;
  if(order==0&&!enemy&&b[i+TravelTime]==0){
   if(side==0){
    goal=0;
    if((k&1)==1&&a[ControlBase+1]!=o&&at!=0&&ObjectiveValue(s,p,o,1,1)>0)goal=1;
    if(b[i+Deprivation]>=5&&EscapeHull(s,p,o)>=0){b[i+Directive]=order=3;goal=b[Beach];}
   }else{
    goal=0;
    if(k==4&&at==2&&a[ControlBase+1]==o)goal=2;
    if(k>4&&a[ControlBase+1]!=o&&Headcount(b,1,0)>b[i])goal=1;
   }
   b[i+MarchTo]=goal;
   b[i+Identified]=s.GameTick;
  }
  if(enemy&&order!=3)return;
  if(b[i+TravelTime]==0&&at==goal){
   if(order==3&&side==0&&!enemy){
    int hull=EscapeHull(s,p,o);if(hull<0){b[i+BlockedSince]=s.GameTick;return;}
    int count=Math.Min(b[i],InvasionSystem.TransportCapacity(14)-s.unitStore.ReadTroopsCarried(hull));
    s.unitStore.TroopsCarried[hull]+=count;s.planetStore.InvasionTroops[p]-=count;b[i]-=count;b[Returned]+=count;
   }else if(s.GameTick%6==0&&a[ControlBase+at]==o)
    a[Trenches+at]=Math.Min(100,a[Trenches+at]+(order==1?8:3));
   return;
  }
  if(b[i+TravelTime]==0){
   if(b[i+BlockedSince]!=0&&s.GameTick-b[i+BlockedSince]<6)return;
   // Choose from known roads. The physical check can discover an obstruction.
   var path=Traverse(s,p,o,o,at,goal,b[i+Motion],false,-1);
   if(path[0]<0){b[i+BlockedSince]=s.GameTick;return;}
   int line=path[2];b[i+CurrentLine]=line;b[i+NextAt]=path[1];b[i+ProgressAt]=0;
   int price=SurveyWorld(s,p)[LineBase+5*line+4]+a[RepairBase+path[1]]/10;
   if(OriginType(s,p)==2&&at!=7&&path[1]!=7)price+=4;
   b[i+TravelTime]=Math.Max(3,2+(price+2)/3);
  }
  int edge=b[i+CurrentLine];
  if(edge>=0&&!Passes(s,p,SurveyWorld(s,p),a,edge,b[i+Motion],false,o,-1,-1)){
   if(side==0)a[SeenByAttacker+1]|=1<<b[i+NextAt];
   b[i+BlockedSince]=s.GameTick;b[i+CurrentLine]=-1;b[i+NextAt]=at;b[i+TravelTime]=b[i+ProgressAt];b[i+ProgressAt]=0;return;
  }
  if(b[i+Deprivation]>2&&s.GameTick%2==0)return;
  if(++b[i+ProgressAt]<b[i+TravelTime])return;
  at=b[i+NextAt];b[i+PositionAt]=at;b[i+Arrived]=s.GameTick;b[i+CurrentLine]=-1;
  b[i+TravelTime]=b[i+ProgressAt]=b[i+BlockedSince]=0;
  if(side==0)a[SeenByAttacker+1]|=1<<at;
 }
 static void Inflict(GameState s,int p,int[] b,int side,int node,int remaining){
  for(int k=side*4;k<side*4+4&&remaining>0;k++){
   int i=RankAt(k);if(b[i+PositionAt]!=node)continue;
   int take=Math.Min(remaining,b[i]);LoseGround(s,p,b,k,take,false);remaining-=take;
  }
 }
 static void Encounter(GameState s,int p,int[] b,int[] a,int n,int x,int y){
  var ps=s.planetStore;var land=LandUse(s,p);int row=SiteBase+n*LocalWidth;
  int ground=SurveyWorld(s,p)[MapHeader+SurveyCell(SurveyWorld(s,p),n)];
  int cover=a[Trenches+n]+((ground&(Ridge|Canopy))!=0?35:0);
  var chief=Career(s,Commander(s,GroundPost,p));
  int armour=land[row+Bastions]*15+InvasionSystem.DefenseBonusPermille(ps,p)/10;
  if(chief!=null&&chief[Nation]==b[Incumbent])armour+=Math.Min(15,chief[Experience]);
  int wall=(armour*(100-a[RepairBase+n]))/100;
  bool held=a[ControlBase+n]==b[Incumbent];
  int attackLoss=Math.Max(1,(int)((long)y*20/(100+(held?0:cover))));
  int homeLoss=Math.Max(1,(int)((long)x*20/(100+wall+(held?cover:0))));
  attackLoss=Math.Min(attackLoss,x);homeLoss=Math.Min(homeLoss,y);
  Inflict(s,p,b,0,n,attackLoss);Inflict(s,p,b,1,n,homeLoss);
  DamageWorks(s,p,b,n,2+Math.Min(8,(attackLoss+homeLoss)/6),false);
  s.InvasionVisuals.Publish(new InvasionVisualEvent(InvasionVisualKind.Round,s.GameTick,ps.HexIndex[p],p,(short)b[Invader],(short)b[Incumbent],-1,x,attackLoss,homeLoss));
 }
 // Apply to the native production factor. The economy still visits this
 // planet exactly once, under its native controller and tax rules.
 internal static int DamageOutput(int value,GameState s,int p){
  var b=ArmyAt(s,p);if(b==null)return value;
  var a=Network(s,p);int loss=b[LocalRevolt]*3;
  for(int n=0;n<Sites;n++){
   int weight=n==5?3:n==0?2:1;
   loss+=weight*a[RepairBase+n];
   if(b[Invader]>=0&&a[ControlBase+n]==b[Invader])loss+=weight*15;
  }
  return (int)((long)value*(1000-Math.Min(850,loss))/1000);
 }
 static void ChangeGarrison(GameState s,int p,int[] b,int[] a,short o){
  if(o!=a[BaseOwner]){
   Notice(s,p,0,(short)a[BaseOwner],Overrun,1);
   Notice(s,p,0,o,s.planetStore.Owner[p]==o?Regained:TakenSite,1);
  }
  for(int n=0;n<Sites;n++)SetControl(a,n,o);
  a[BaseOwner]=o;a[SeenByAttacker]=a[SeenByAttacker+1]=0;
  var f=FrontAt(s,p);f[Defender]=o;f[Cut]=f[March]=f[Relief]=0;
  if(b==null)return;
  b[Incumbent]=o;b[Invader]=-1;b[LocalRevolt]=s.planetStore.Owner[p]==o?0:15;
  Array.Clear(b,FirstFormation,ArmyWidth-FirstFormation);
 }
 static void EndField(GameState s,int p,int[] b,int[] a,int result){
  var ps=s.planetStore;short o=(short)b[Invader],d=(short)b[Incumbent];int count=ps.ReadInvasionTroops(p);
  if(result==1){
   for(int k=4;k<8;k++)LoseGround(s,p,b,k,b[RankAt(k)],true);
   OccupationRules.CapturePlanet(s,p,o);
   ps.GarrisonTroops[p]=count;
  }
  if(result==3&&OccupationRules.PlanetController(s,p)==o)ps.GarrisonTroops[p]+=count;
  if(ps.InvasionOwner[p]==o){ps.InvasionOwner[p]=-1;ps.InvasionTroops[p]=0;}
  var kind=result==1?InvasionVisualKind.Occupied:result==2?InvasionVisualKind.Repelled:InvasionVisualKind.Ended;
  s.InvasionVisuals.Publish(new InvasionVisualEvent(kind,s.GameTick,ps.HexIndex[p],p,o,d,-1,count));
  b[Result]=result;b[BreachAt]=s.GameTick;ChangeGarrison(s,p,b,a,OccupationRules.PlanetController(s,p));
 }
 static void SurfaceDay(GameState s,int p,int[] f,short d){
  var ps=s.planetStore;var a=Network(s,p);var b=ArmyAt(s,p);
  if(b==null||b[Invader]<0){
   if(d!=f[Defender])ChangeGarrison(s,p,b,a,d);
   if(b==null)return;
   if(ps.Owner[p]==d)b[LocalRevolt]=0;
   else if(s.GameTick%30==0){
    bool relief=f[Capital]>0;
    if(relief){f[Capital]--;f[Consumed]++;a[Market]=Math.Min(a[Market],f[Capital]);}
    int hazard=5+Math.Min(12,ps.ReadPopulation(p)/3)-Math.Min(9,ps.ReadGarrisonTroops(p)/20);
    b[LocalRevolt]=Math.Clamp(b[LocalRevolt]+hazard-(relief?12:0),0,100);
    if(b[LocalRevolt]>=25){
     int loss=Math.Min(ps.ReadGarrisonTroops(p),b[LocalRevolt]/25);ps.GarrisonTroops[p]-=loss;b[RebelKills]+=loss;
     Notice(s,p,5,d,Rebellion,1);Notice(s,p,5,d,ActionLoss,loss);
     DamageWorks(s,p,b,5,3,false);
     if(ps.ReadGarrisonTroops(p)==0&&b[LocalRevolt]>=60&&Eligible(s,ps.Owner[p])){
      OccupationRules.CapturePlanet(s,p,ps.Owner[p]);ChangeGarrison(s,p,b,a,ps.Owner[p]);b[Result]=4;return;
     }
    }
   }
   if(s.Players[d].IsAI&&s.GameTick%30==0&&b[CellDamage]>b[Refitted])
    for(int n=0;n<Sites;n++)if(RestoreWorks(s,p,d,n))break;
   return;
  }
  short o=(short)b[Invader];
  if(b[Incumbent]!=d||o!=ps.InvasionOwner[p]||!Eligible(s,o)||!MilitaryConflictRules.War(s,o,d)||ps.ColonizationStatus[p]!=0){
   EndField(s,p,b,a,3);return;
  }
  RosterChanges(s,p,b);
  if((s.GameTick-b[Began])%6==0&&s.GameTick>b[Began]){
   FeedArmy(s,p,b,0);FeedArmy(s,p,b,1);
  }
  for(int k=0;k<8;k++)Column(s,p,b,a,k);
  for(int n=0;n<Sites;n++){
   int x=Headcount(b,0,n),y=Headcount(b,1,n);
   if(x>0&&y>0&&(s.GameTick-b[Began])%4==0){
    Encounter(s,p,b,a,n,x,y);x=Headcount(b,0,n);y=Headcount(b,1,n);
   }
   if(x>0&&y==0&&a[ControlBase+n]!=o){SetControl(a,n,o);Notice(s,p,n,o,TakenSite,1);}
   if(y>0&&x==0&&a[ControlBase+n]!=d){SetControl(a,n,d);Notice(s,p,n,d,TakenSite,1);}
  }
  f[Cut]=a[ControlBase+1]==o?1:0;f[March]=Math.Min(6,s.GameTick-b[Began]);
  if(ps.ReadInvasionTroops(p)<=0){EndField(s,p,b,a,2);return;}
  if(a[ControlBase]==o&&Headcount(b,0,0)>0&&Headcount(b,1,0)==0){
   b[Deficit]++;
   if(b[Deficit]>=6&&ps.ReadGarrisonTroops(p)<=ps.ReadInvasionTroops(p)){EndField(s,p,b,a,1);return;}
  }else b[Deficit]=0;
 }
}
