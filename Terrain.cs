using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // The grid is regenerated from the archived birth record. No campaign RNG
 // is consumed here. Geology, survey points and names use different streams.
 const int MapW=96,MapH=48,Cells=MapW*MapH,Sites=14,MapHeader=8,SurveyBase=MapHeader+Cells,
  LineBase=SurveyBase+Sites*3,LineLimit=32,MapSize=LineBase+LineLimit*5;
 const int Elevation=255,Water=256,Coast=512,Ridge=1024,Flow=2048,Danger=4096,Canopy=8192,
  Fracture=16384,Ice=32768,Sand=65536,Pressure=131072,CloudBand=262144,Reef=524288;
 const int SiteBase=4,Residents=0,Structures=1,Economy=2,Bastions=3,Extraction=4,Services=5,
  Landing=6,Priority=7,LocalWidth=8;
 const int Foot=1,Armour=2,Lift=4,Seal=8,TugBoat=16;
 const int Trail=0,Bridge=1,Strait=2,Pipeline=3,IceRoad=4,Tube=5,Canal=6,TowLane=7,
  CoolingLane=8,StormLane=9,Bypass=10;
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,int[]>> atlasCache=new();
 // Distant dispatch needs the immutable road graph, not 4,608 surface
 // cells. Never cache an owner's route, contacts, disruption or stocks.
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,int[]>> roadCharts=new();
 static int LinesAt(int[] m)=>m.Length==MapSize?LineBase:MapHeader;
 static int[] RoadChart(GameState s,int p){
  int key=LayoutSeed(s,p,0);
  var charts=roadCharts.GetOrCreateValue(s.CombatControl);
  if(charts.TryGetValue(p,out var g)&&g[1]==key)return g;
  var m=SurveyWorld(s,p);g=new int[MapHeader+5*m[4]];
  Array.Copy(m,g,MapHeader);Array.Copy(m,LineBase,g,MapHeader,5*m[4]);
  if(charts.Count>=4096)charts.Clear();
  charts[p]=g;return g;
 }
 static int Curve(int seed,int x,int y,int span){
  int col=x/span,row=y/span,u=x%span,v=y%span;
  u=u*u*(3*span-2*u)*256/(span*span*span);v=v*v*(3*span-2*v)*256/(span*span*span);
  int k=col+row*4096;
  int a=(Scatter(seed,k)&255)*(256-u)+(Scatter(seed,k+1)&255)*u;
  int b=(Scatter(seed,k+4096)&255)*(256-u)+(Scatter(seed,k+4097)&255)*u;
  return (a*(256-v)+b*v)>>16;
 }
 static bool OrbitOnly(int type)=>type==4||type==5||type==6;
 static int SurveyCell(int[] map,int n)=>map[SurveyBase+n*3];
 static int Separation(int a,int b){int x=a%MapW-b%MapW,y=a/MapW-b/MapW;return x*x+y*y;}
 static void RaiseLand(int[] m,int seed,int t,bool recovery){
  int other=Scatter(seed,46),fine=Scatter(seed,112),winds=Scatter(seed,715);
  int shore=t switch{1=>142,2=>72,3=>91,4=>96,5=>0,6=>0,7=>84,8=>103,_=>115};
  int next=Scatter(seed,947);
  for(int y=0;y<MapH;y++)for(int x=0;x<MapW;x++){
   int ix=MapHeader+y*MapW+x;
   int xx=x+(Curve(winds,x,y,12)>>5),yy=y+(Curve(other,x,y,12)>>5);
   int h=(Curve(seed,xx,yy,t==1?11:22)*5+Curve(other,xx,yy,9)*3+Curve(fine,x,y,4)*2)/10;
   int lat=Math.Abs(y-24),rain=Curve(next,xx,yy,8);
   int edge=Math.Min(Math.Min(x,MapW-1-x),Math.Min(y,MapH-1-y));
   if(!OrbitOnly(t)&&t!=3)h-=Math.Max(0,6-edge)*14;
   if(recovery){
    int a=Separation(y*MapW+x,MapW*23+26),b=Separation(y*MapW+x,MapW*25+71);
    h=shore+65-Math.Min(a,b)/5+(h-128)/4;
   }
   if(t==5)h=80+Curve(winds,x/4,yy,3)/2;
   int ridge=128-Math.Abs(Curve(winds,xx,yy,13)-128);
   int flags=h<shore?Water:ridge>109&&h>shore+22||h>191?Ridge:0;
   if(t==1&&h<shore&&h>shore-14)flags|=Reef|Danger;
   if(t==2&&h>=shore){flags|=Sand;if(rain<123)flags|=Danger;}
   if(t==3){flags|=Ice;if(ridge>=119)flags|=Fracture|Danger;}
   if(t==4&&h<shore+19)flags|=Danger;
   if(t==5){flags=CloudBand;if(rain>149||lat>19)flags|=Danger;}
   if(t==6&&rain<85)flags|=Danger;
   if(t==7){flags|=Pressure;if(rain>117)flags|=Danger;}
   if(t==8&&h>=shore&&rain>60)flags|=Canopy;
   if((t==0||t==8)&&lat>=21&&h>=shore)flags|=Ice;
   m[ix]=Math.Clamp(h,0,255)|flags;
  }
  // Follow the least elevated neighbour towards the nearest basin. The
  // decreasing distance term drains enclosed highlands without loops.
  if(t==5||t==6)return;
  int rivers=t==8?9:t==0?6:t==1?4:3;
  for(int i=0;i<Cells;i++){
   int c=m[MapHeader+i];if((c&Water)!=0)continue;
   if(i%MapW>0&&(m[MapHeader+i-1]&Water)!=0||i%MapW<MapW-1&&(m[MapHeader+i+1]&Water)!=0||
      i>=MapW&&(m[MapHeader+i-MapW]&Water)!=0||i<Cells-MapW&&(m[MapHeader+i+MapW]&Water)!=0)m[MapHeader+i]|=Coast;
  }
  for(int j=0;j<rivers;j++){
   int origin=-1,max=-1;
   for(int trial=0;trial<90;trial++){
    int i=(Scatter(fine,j*100+trial)&int.MaxValue)%Cells,c=m[MapHeader+i];
    if((c&(Water|Flow|Coast))!=0||(c&Elevation)<=max)continue;
    max=c&Elevation;origin=i;
   }
   if(origin<0)continue;
   int outlet=-1,distance=int.MaxValue;
   for(int i=0;i<Cells;i++)if((m[MapHeader+i]&Water)!=0){
    int d=Separation(origin,i);if(d<distance){outlet=i;distance=d;}
   }
   if(outlet<0)outlet=origin%MapW;
   int at=origin;
   for(int step=0;step<MapW&&at!=outlet;step++){
    m[MapHeader+at]|=Flow;
    int best=-1,score=int.MaxValue;
    for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
     int v=at+dy*MapW+dx;
     if(v<0||v>=Cells||Math.Abs(v%MapW-at%MapW)>1||Separation(v,outlet)>=Separation(at,outlet))continue;
     int cost=(m[MapHeader+v]&Elevation)*3+Separation(v,outlet);
     if(cost<score){score=cost;best=v;}
    }
    if(best<0||(m[MapHeader+best]&(Flow|Water))!=0)break;
    at=best;
   }
  }
 }
 static int[] Islands(int[] m){
  int[] labels=new int[Cells];var queue=new Queue<int>();int count=0;
  for(int i=0;i<Cells;i++){
   if(labels[i]>0||(m[MapHeader+i]&Water)!=0)continue;
   labels[i]=++count;queue.Enqueue(i);
   while(queue.Count>0){
    int at=queue.Dequeue();
    for(int n=0;n<4;n++){
     int next=at+(n==0?1:n==1?-1:n==2?MapW:-MapW);
     if((uint)next>=Cells||labels[next]!=0||Math.Abs(next%MapW-at%MapW)>1||(m[MapHeader+next]&Water)!=0)continue;
     labels[next]=count;queue.Enqueue(next);
    }
   }
  }
  return labels;
 }
 static bool SurveySites(int[] m,int kind,int seed,int names){
  var islands=kind==1?Islands(m):null;
  for(int n=0;n<Sites;n++){
   int best=-1,max=int.MinValue;
   for(int i=0;i<Cells;i++){
    int c=m[MapHeader+i],x=i%MapW,y=i/MapW;
    if(x<3||y<3||x>=MapW-3||y>=MapH-3)continue;
    bool sea=kind==1&&n==1;
    if(!OrbitOnly(kind)&&((c&Water)!=0)!=sea)continue;
    if(kind==1&&n==2&&islands[i]==islands[SurveyCell(m,0)])continue;
    int min=2000;
    for(int k=0;k<n;k++)min=Math.Min(min,Separation(SurveyCell(m,k),i));
    if(min<25)continue;
    int value=(Scatter(seed+n*1001,i)&127)+Math.Min(300,min);
    if(n==0)value-=(Math.Abs(x-48)+Math.Abs(y-24))*3+((c&(Danger|Ridge))!=0?100:0);
    if(n==1){
     int focus=kind switch{0 or 8=>Flow,1=>Reef,2=>Sand,3=>Fracture,7=>Pressure,_=>Danger};
     if((c&focus)!=0)value+=510;
     value-=Math.Abs(Separation(i,SurveyCell(m,0))-240)/2;
    }
    if(n==2||n==4){
     if((c&Coast)!=0)value+=520;
     if(n==2)value-=Separation(i,SurveyCell(m,1))/4;
    }
    if(n==3)value-=Separation(i,SurveyCell(m,0))/3;
    if(n==5||n==8||n==6)value+=(c&Ridge)!=0?120:0;
    if(n==7)value+=(c&Flow)!=0?150:0;
    if(value>max){max=value;best=i;}
   }
   if(best<0)return false;
   int a=SurveyBase+n*3;m[a]=best;m[a+1]=Scatter(names,n)&int.MaxValue;m[a+2]=m[MapHeader+best];
  }
  return true;
 }
 static void LinkSites(int[] m,int left,int right,int route){
  if(m[4]>=LineLimit||left==right)return;
  int a=SurveyCell(m,left),b=SurveyCell(m,right),x=a%MapW,y=a/MapW,dx=b%MapW-x,dy=b/MapW-y;
  int length=Math.Max(Math.Abs(dx),Math.Abs(dy)),danger=0,high=0,wet=0,forest=0,ice=0;
  for(int k=0;k<=length;k++){
   int t=m[MapHeader+(y+dy*k/length)*MapW+x+dx*k/length];
   if((t&Danger)!=0)danger++;
   if((t&(Ridge|Flow))!=0)high++;
   if((t&Water)!=0)wet++;
   if((t&Canopy)!=0)forest++;
   if((t&Fracture)!=0)ice++;
  }
  int kind=m[0];int modes=Foot|Armour|Lift|Seal;
  if(OrbitOnly(kind))modes=TugBoat;
  else if(kind==7)modes=Seal;
  else if(kind==1&&(wet>0||route==Strait))modes=Lift;
  else if(high>2||forest>length/3||ice>0||wet>0)modes=Foot|Lift|Seal;
  if(route==Bridge||route==IceRoad||route==Pipeline||route==Canal)modes|=Armour;
  if(route==Bypass&&kind==8)modes=Foot|Lift;
  if(wet>0&&!OrbitOnly(kind)&&kind!=7&&kind!=3&&route!=Bridge&&route!=Canal)modes=Lift;
  int line=LineBase+5*m[4]++;
  m[line]=left;m[line+1]=right;m[line+2]=route;m[line+3]=modes;
  m[line+4]=3+length/5+danger/3+high/4+forest/5+ice*2+wet/4;
 }
 static void SurveyLines(int[] m){
  int corridor=m[0] switch{0=>Bridge,1=>Strait,2=>Pipeline,3=>IceRoad,4=>CoolingLane,5=>StormLane,6=>TowLane,7=>Tube,_=>Canal};
  // Both shores of the primary crossing. An alternate supply corridor
  // requires development at the bypass, even if infantry can use the trail.
  LinkSites(m,0,1,corridor);LinkSites(m,1,2,corridor);
  LinkSites(m,0,3,Bypass);LinkSites(m,3,4,Bypass);LinkSites(m,4,2,Bypass);
  for(int n=5;n<Sites;n++){
   int first=-1,second=-1,best=int.MaxValue,next=int.MaxValue;
   for(int k=0;k<n;k++){
    int d=Separation(SurveyCell(m,k),SurveyCell(m,n));
    if(d<best){second=first;next=best;first=k;best=d;}else if(d<next){next=d;second=k;}
   }
   LinkSites(m,n,first,Trail);
   if(next<900)LinkSites(m,n,second,Trail);
  }
  // A force landing beyond a secret bypass must still be able to scout
  // inland. Cross the nearest gap on foot or by carrier. A survey trail
  // never carries bulk freight or reveals the hidden supply route.
  int mode=CarrierMode(m[0]);
  for(int attempt=0;attempt<2;attempt++){
   int reached=SurveyReach(m,2,mode,false);
   if(reached==(1<<Sites)-1)break;
   int near=int.MaxValue,left=-1,right=-1;
   for(int j=3;j<Sites;j++)if((reached&(1<<j))==0)
    for(int k=0;k<Sites;k++)if((reached&(1<<k))!=0){
     if(j==3&&(k==0||k==4)||j==4&&(k==2||k==3))continue;
     int d=Separation(SurveyCell(m,j),SurveyCell(m,k));
     if(d<near){left=j;right=k;near=d;}
    }
   if(left<0)break;
   LinkSites(m,left,right,Trail);
  }
 }
 public static int ReachMask(int[] m,int start,int mode)=>SurveyReach(m,start,mode,true);
 static int SurveyReach(int[] m,int start,int mode,bool includeBypass){
  if((uint)start>=Sites)return 0;
  int reachable=1<<start,old=0;
  while(old!=reachable){
   old=reachable;
   for(int n=0;n<m[4];n++){
    int a=LineBase+5*n;if((mode&m[a+3])==0||!includeBypass&&m[a+2]==Bypass)continue;
    int ends=(1<<m[a])|(1<<m[a+1]);if((reachable&ends)!=0)reachable|=ends;
   }
  }
  return reachable;
 }
 static bool ValidSurvey(int[] m,int kind,int birth){
  if(m==null||m.Length!=MapSize||m[0]!=kind||m[1]!=birth||m[2]!=AtlasVersion||m[4]<Sites-1||m[4]>LineLimit)return false;
  for(int j=0;j<Sites;j++){
   int cell=SurveyCell(m,j);if((uint)cell>=Cells)return false;
   for(int k=0;k<j;k++)if(cell==SurveyCell(m,k))return false;
  }
  for(int j=0;j<m[4];j++){
   int a=LineBase+j*5;
   if((uint)m[a]>=Sites||(uint)m[a+1]>=Sites||m[a]==m[a+1]||m[a+4]<=0||m[a+3]<1)return false;
  }
  if(kind==1){
   var groups=Islands(m);int home=groups[SurveyCell(m,0)],shore=groups[SurveyCell(m,2)];
   if(home<=0||shore<=0||home==shore||groups[SurveyCell(m,1)]!=0)return false;
  }
  int mode=OrbitOnly(kind)?TugBoat:kind==7?Seal:Lift;
  return SurveyReach(m,2,mode,false)==(1<<Sites)-1;
 }
 static int[] DrawSurvey(int kind,int seed,bool recovery){
  int[] m=new int[MapSize];m[0]=kind;m[1]=seed;m[2]=AtlasVersion;m[3]=recovery?1:0;
  RaiseLand(m,Scatter(seed,1),kind,recovery);
  if(!SurveySites(m,kind,Scatter(seed,2),Scatter(seed,3)))return null;
  SurveyLines(m);return m;
 }
 public static int[] SurveyWorld(GameState s,int p){
  int key=LayoutSeed(s,p,0),kind=OriginType(s,p);
  var cache=atlasCache.GetOrCreateValue(s.CombatControl);
  if(cache.TryGetValue(p,out var existing)&&existing[1]==key)return existing;
  int[] m=DrawSurvey(kind,key,false);
  if(!ValidSurvey(m,kind,key))m=RepairSurvey(kind,key,m);
  if(cache.Count>=96)cache.Clear();
  cache[p]=m;return m;
 }
 public static int[] RepairSurvey(int kind,int seed,int[] m){
  if(ValidSurvey(m,kind,seed))return m;
  var restored=DrawSurvey(kind,seed,true);
  if(!ValidSurvey(restored,kind,seed))throw new InvalidDataException("Unreachable landing terrain");
  return restored;
 }
 public static string SurveyName(int[] m,int n){
  if((uint)n>=Sites)return "";
  int k=m[SurveyBase+n*3+1];
  return "Bel|Tor|Vas|Len|Ula|Or|Khe|Ren|Sar|Kov|Nur|Ith|Ari|Tan|Kal|Yen".Split('|')[k%16]+
   "ara|en|os|iri|vek|al|esh|ein|ov|ir|oa|um|as|ur|is|et".Split('|')[(k/16)%16]+" "+(n+1);
 }
 // This is an allocation of native counts, never an additional building
 // queue, population pool or source of yield. A survey alone creates nothing.
 public static int[] LandUse(GameState s,int p){
  var ps=s.planetStore;int[] use=new int[SiteBase+LocalWidth*Sites];
  if((uint)p>=(uint)s.nextPlanetId||OrbitOnly(OriginType(s,p))||ps.ColonizationStatus[p]!=0||ps.Owner[p]<0)return use;
  int pop=Math.Max(0,ps.ReadPopulation(p)),seed=LayoutSeed(s,p,2);
  int blocks=ps.EnergyDistrictUsed[p]+ps.MineralDistrictUsed[p]+ps.AlloyDistrictUsed[p]+ps.ScienceDistrictUsed[p]+
   ps.FarmDistrictUsed[p]+ps.CivicServicesDistrictUsed[p]+ps.ResidentialDistrictUsed[p];
  int factories=ps.MineralDistrictUsed[p]+ps.AlloyDistrictUsed[p]+ps.EnergyDistrictUsed[p];
  int baseId=p*32,total=0;
  for(int j=0;j<32;j++)total+=ps.ReadBuildingCount(baseId+j);
  int towns=pop==0?0:Math.Min(Sites,Math.Min(1+(pop-1)/3,1+blocks+total));
  use[0]=pop;use[1]=total;use[2]=blocks;use[3]=towns;
  int[] order=new int[Sites];order[0]=0;order[1]=2;order[2]=5;order[3]=4;order[4]=3;order[5]=1;
  for(int i=6;i<Sites;i++)order[i]=i;
  for(int j=Sites-1;j>6;j--){
   int pick=6+(Scatter(seed,j)&int.MaxValue)%(j-5),saved=order[j];order[j]=order[pick];order[pick]=saved;
  }
  int occupied=Math.Max(1,towns);
  for(int j=0;j<towns;j++)use[SiteBase+LocalWidth*order[j]+Residents]=1+(pop-towns)/(j==0?2:2*(towns-1));
  if(towns>0){
   int spare=pop;for(int j=0;j<towns;j++)spare-=use[SiteBase+LocalWidth*order[j]+Residents];
   use[SiteBase+Residents]+=spare;
  }
  for(int j=0;j<blocks;j++){
   int site=order[(j+2)%occupied];int row=SiteBase+LocalWidth*site;
   use[row+Economy]++;use[row+(j<factories?Extraction:Services)]++;
  }
  for(int j=0;j<32;j++)for(int copies=ps.ReadBuildingCount(baseId+j);copies>0;copies--){
   int site=order[(Scatter(seed,j+copies*32)&int.MaxValue)%occupied];
   int at=SiteBase+site*LocalWidth;use[at+Structures]++;
   if(j==21||j==2)use[at+Bastions]+=1+ps.ReadBuildingTier(baseId+j);
  }
  for(int site=0;site<Sites;site++){
   int at=SiteBase+site*LocalWidth;
   use[at+Landing]=site==2||site==11||site==4&&use[at+Residents]>0?1:0;
   use[at+Priority]=use[at+Residents]+use[at+Economy]*3+use[at+Structures]*4+use[at+Bastions]*6;
  }
  return use;
 }
}
