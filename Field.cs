using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // Issue orders through the normal dated, owner-stamped command queue.
 // The negative carrier distinguishes field messages from real landings.
 const int Acknowledged=288,FieldCode=289,OrderPlanet=290,LastDecision=291;
 static void CopySurface(GameState s,GameState target){
  var src=Galaxy(s.CombatControl);if(!src.TryGetValue(Key(Chart,0),out var c))return;
  PublishCivil(s,target);
  var dst=Galaxy(target.CombatControl);dst[Key(Chart,0)]=c;
  for(int p=0;p<s.nextPlanetId;p+=BodiesPerPage)dst[PageKey(p)]=src[PageKey(p)];
  if(!activeFronts.TryGetValue(s.CombatControl,out var active))return;
  foreach(int p in active){
   dst[Key(Front,p)]=(int[])src[Key(Front,p)].Clone();
   dst[Key(Site,p)]=(int[])src[Key(Site,p)].Clone();
   if(src.TryGetValue(Key(Army,p),out var army))dst[Key(Army,p)]=(int[])army.Clone();
  }
 }
 static bool Surveyed(GameState s,int p,short o)=>Eligible(s,o)&&(uint)p<(uint)s.nextPlanetId&&
    s.planetStore.ColonizationStatus[p]==0&&(GroundEstimate(s,o,p,0)>=0||ArmyAt(s,p)?[Invader]==o);
 internal static bool QueueField(CommandSystem commands,short o,int unit,int p,string review){
  if(review==null||!review.StartsWith("HSF.",StringComparison.Ordinal))return false;
  if(unit!=-1||review.Length>128||!Surveyed(commands._state,p,o))return true;
  commands.PushCommand(new Command{CommandType=82,Owner=o,PlanetId=p,EntityId=-1,FleetId=-1,ExecuteOnTick=commands.NextExecuteTick,TemplateName=review});
  return true;
 }
 internal static bool ResolveField(GameState s,Command cmd){
  if(cmd.EntityId!=-1||cmd.TemplateName==null||!cmd.TemplateName.StartsWith("HSF.",StringComparison.Ordinal))return false;
  int p=cmd.PlanetId;short o=cmd.Owner;
  if(!Surveyed(s,p,o)||cmd.TemplateName.Length>128)return true;
  if(cmd.TemplateName.StartsWith("HSF.C.",StringComparison.Ordinal)){CouncilOrder(s,o,p,cmd.TemplateName.Split('.'));return true;}
  var x=Cabinet(s,o);x[Acknowledged]=s.GameTick;x[OrderPlanet]=p+1;x[FieldCode]=-1;
  var msg=cmd.TemplateName.Split('.');if(msg.Length!=9)return true;
  var args=new int[8];for(int n=0;n<8;n++)if(!int.TryParse(msg[n+1],out args[n]))return true;
  int order=args[1],site=args[2],k=args[3],token=args[4],unit=args[5],gen=args[6],line=args[7];
  if(args[0]!=LayoutSeed(s,p,0)||(uint)site>=Sites||(uint)order>8)return true;
  string block=null;
  if(order<4)block=MarchOrder(s,p,o,k,token,order,site);
  else if(order==4){if(!SetBeach(s,o,p,site))block="Select a usable landing zone.";}
  else if(order==5){
   if(!ReinforceBridge(s,p,o,unit,gen))block="Check transport, control, troops and garrison space.";
  }else if(order==6){
   if(!RestoreWorks(s,p,o,site))block="Repairs require control, damage, alloy and energy.";
  }else if(!Engineer(s,p,o,site,line,order==7))block="Check road, access and alloy.";
  x[FieldCode]=block==null?order+1:-order-2;
  if(block!=null)NotificationCenter.Push(o,block,NotificationCenter.Severity.Warning);
  return true;
 }
 static int ReportedAssault(GameState s,int p){
  var b=ArmyAt(s,p);if(b==null||b[Invader]<0)return 0;
  var a=Network(s,p);int confirmed=0;
  for(int k=0;k<4;k++){
   int i=RankAt(k);if(b[i]<=0)continue;int node=b[i+PositionAt];
   if(a[ControlBase+node]==b[Incumbent]||Headcount(b,1,node)>0)confirmed++;
  }
  return confirmed>0?confirmed*32:36;
 }
 static int ChooseZone(GameState s,int p,short o){
  int best=2,min=int.MaxValue,mode=CarrierMode(OriginType(s,p));
  for(int z=0;z<3;z++){
   int n=z==0?2:z==1?4:11,price=LandingAccess(s,p,o,n,mode);
   if(price<0)continue;
   var route=Traverse(s,p,o,o,n,0,mode,false,-1);if(route[0]<0)continue;
   int known=GroundEstimate(s,o,p,2);
   int cost=price+route[0]+(n==2?Math.Min(20,Math.Max(0,known)/6):3);
   if(cost<min){min=cost;best=n;}
  }
  return best;
 }
 // Rows are presentation data only. Unknown roads are removed rather than
 // dimmed, so a bypass cannot leak through hover, path cost or line count.
 public static int[][] FieldReport(GameState s,short o,int p,int selected,int slot){
  if((uint)selected>=Sites||!Galaxy(s.CombatControl).ContainsKey(Key(Chart,0))||!Surveyed(s,p,o))return null;
  var a=Network(s,p);var b=ArmyAt(s,p);var f=FrontAt(s,p);
  var map=(int[])SurveyWorld(s,p).Clone();int[] head=new int[32],towns=new int[8*Sites],units=new int[8*FormationWidth],status=new int[LineLimit];
  bool home=OwnPlot(s,p,o),away=b!=null&&b[Invader]==o;
  int start=home?0:BeachFor(s,o,p),mode=CarrierMode(map[0]);
  head[0]=p;head[1]=GroundEstimate(s,o,p,2);head[2]=GroundEstimate(s,o,p,3);head[3]=home?1:away?2:0;
  head[4]=BeachFor(s,o,p);head[5]=LandingAccess(s,p,o,selected,mode);
  head[6]=home?f?[Capital]??0:away?b[InStores]:-1;head[7]=home?f?[Port]??0:-1;
  head[8]=home?b?[LocalRevolt]??0:-1;head[9]=s.GameTick;head[10]=map[1];
  head[11]=home?f?[Through]??0:-1;head[12]=home?DamageOutput(1000,s,p):-1;
  if(Ledger(s.CombatControl).TryGetValue(~o,out var gov)&&gov[OrderPlanet]==p+1){
   head[13]=(int)gov[Acknowledged];head[14]=(int)gov[FieldCode];
  }
  var land=home?LandUse(s,p):null;
  for(int n=0;n<Sites;n++){
   int offset=n*8;
   bool close=HasLocalReport(s,p,a,n,o);
   towns[offset]=!close?-1:(a==null||a[ControlBase+n]==o?1:2);
   towns[offset+1]=close?a?[RepairBase+n]??0:-1;
   towns[offset+2]=close?a?[Trenches+n]??0:-1;
   towns[offset+3]=home?land[SiteBase+n*LocalWidth+Residents]:-1;
   towns[offset+4]=home?land[SiteBase+n*LocalWidth+Structures]:-1;
   towns[offset+5]=home?a?[LocalStores+n]??0:-1;
   towns[offset+6]=home?land[SiteBase+n*LocalWidth+Economy]:-1;
   towns[offset+7]=home?land[SiteBase+n*LocalWidth+Bastions]:-1;
  }
  var dispatch=home?null:FieldCopy(s,o,p);
  int count=0,linkPriority=-1;
  for(int j=0;j<map[4];j++){
   int l=LineBase+5*j,left=map[l],right=map[l+1];
   bool visible=HasLocalReport(s,p,a,left,o)&&HasLocalReport(s,p,a,right,o);
   if(map[l+2]==Bypass&&(!visible&&dispatch!=null?dispatch[OpenBranch]==0:!visible||a==null&&land!=null&&land[1]+land[2]<4||a!=null&&a[Secondary]==0))continue;
   int dest=LineBase+5*count;
   Array.Copy(map,l,map,dest,5);
   status[count]=visible?(!Passes(s,p,map,a,j,mode,false,o,o,-1)?-2:
    Passes(s,p,map,a,j,mode,true,o,o,-1)?2:1):dispatch==null?0:(dispatch[CutsSeen]&LinkMask(j))!=0?-2:1;
   if(visible&&towns[left*8]==1&&towns[right*8]==1&&(left==selected||right==selected)&&linkPriority<((a!=null&&(a[Severed]&LinkMask(j))!=0)?2:1)){
    linkPriority=(a!=null&&(a[Severed]&LinkMask(j))!=0)?2:1;
    head[15]=j+1;head[16]=(a!=null&&(a[Severed]&LinkMask(j))!=0)?1:0;
    head[17]=left==selected?right:left;
   }
   count++;
  }
  map[4]=count;Array.Clear(map,LineBase+5*count,(LineLimit-count)*5);
  if(b!=null&&b[Invader]>=0&&(home||away)){
   for(int k=0;k<8;k++){
    int i=RankAt(k);if(b[i]==0)continue;
    int pos=b[i+PositionAt];bool mine=k<4?away:home;
    int at=k*FormationWidth;
    if(mine){
     Array.Copy(b,i,units,at,FormationWidth);units[at+CurrentLine]=-1;units[at+Identified]=0;
     if(slot==k)start=pos;
    }else if(Headcount(b,home?1:0,pos)>0||home&&a[ControlBase+pos]==o){
     units[at]=-1;units[at+PositionAt]=units[at+NextAt]=pos;
    }
   }
  }
  head[18]=RoutePreview(s,p,o,start,selected,mode,false)[0];
  head[19]=ObjectiveValue(s,p,o,selected,1);head[20]=start;
  head[21]=s.planetStore.Owner[p];head[22]=OccupationRules.PlanetController(s,p);
  head[23]=home?f?[LostDefenders]??0:away?f[LostAttackers]:-1;
  return new int[][]{head,map,towns,units,status};
 }
}
