using System;
using System.Collections.Generic;
using Core.Simulation;
public static partial class Navy {
 // The last part of each saved fleet record is a common tactical picture.
 // It is taken before any pilot moves. No scan of undiscovered fleets.
 const int Maneuver=48,AssessAt=49,Expiry=50,OriginX=51,OriginY=52,FrontX=53,FrontY=54,
   Weak=55,ContactFleet=56,ContactGen=57,Opened=58,ReserveTo=59,ManeuverHex=60,
   ManeuverCount=61,PriorOdds=62,Inspected=63,FleetFields=64;
 const int WrapWings=1,Refuse=2,ShieldLine=3,FallBack=4,Pierce=5,CutOff=6;
 static int ChooseManeuver(bool fleeing,bool chased,int odds,int heavy,int screen,int fast,int skew,int centre,int total){
  if(fleeing||odds<54)return FallBack;
  if(chased&&fast>0)return CutOff;
  if(heavy>0&&(screen<heavy||odds<86))return ShieldLine;
  if(skew>25)return Refuse;
  if(centre*4<total||odds>=155)return Pierce;
  return fast>=4?WrapWings:heavy>0?ShieldLine:Pierce;
 }
 static void Assess(GameState s,int f,int foe,Dictionary<int,long[]> d){
  if(foe<0||foe>=s.nextFleetId||!FleetTrack(s,s.fleetStore.ReadFleetOwner(f),foe)||FleetBattleOrders.Style(s,f)!=0||s.fleetStore.ReadFleetTactic(f)!=0||
    !s.FleetMembers.TryGetValue(foe,out var contacts)||!s.FleetMembers.TryGetValue(f,out var friends))return;
  var fs=s.fleetStore;int now=s.GameTick,hex=fs.ReadFleetHex(f);
  if(fs.ReadFleetHex(foe)!=hex||FleetWithdrawal.IsDisengaged(s,foe))return;
  var a=Fleet(s,f);int gen=s.FleetGenerations.GetValueOrDefault(foe);
  bool fresh=a[Maneuver]==0||a[ContactFleet]!=foe||a[ContactGen]!=gen||a[ManeuverHex]!=hex||now-a[Inspected]>16;
  if(!fresh&&now<a[AssessAt])return;
  var u=s.unitStore;
  long x=0,y=0,tx=0,ty=0;int count=0,n=0,own=0,threat=0,caps=0,screen=0,fast=0;
  foreach(int id in friends){
   if(!ValidMark(s,f,-1,id)||u.ReadHex(id)!=hex)continue;
   var p=TrackPoint(s,id,d);x+=p.X;y+=p.Y;count++;own+=Presence(s,id);
   int h=u.ReadType(id);if(h>=4)caps++;if(h==3)screen++;if(h==2)fast++;
  }
  foreach(int id in contacts){
   if(!ValidMark(s,foe,-1,id)||u.ReadHex(id)!=hex)continue;
   var p=TrackPoint(s,id,d);tx+=p.X;ty+=p.Y;n++;threat+=Presence(s,id);
  }
  if(n==0||count==0||threat<=0)return;
  x/=count;y/=count;tx/=n;ty/=n;
  long dx=tx-x,dy=ty-y,len=Len(dx,dy);
  if(len<2*U&&!fresh){dx=a[FrontX];dy=a[FrontY];len=Len(dx,dy);}
  if(len==0){dx=f<foe?U:-U;len=U;}
  var axis=FixedMovement.Along(dx,dy,U,len);
  int left=0,right=0,centre=0;
  foreach(int id in contacts){
   if(!ValidMark(s,foe,-1,id)||u.ReadHex(id)!=hex)continue;
   var p=TrackPoint(s,id,d);long cross=(p.Y-ty)*axis.X-(p.X-tx)*axis.Y;
   int worth=Presence(s,id);
   if(Math.Abs(cross)<4*U*U)centre+=worth;
   else if(cross>0)left+=worth;else right+=worth;
  }
  int odds=(int)Math.Min(500,100L*own/threat),r=Response(s,f);
  bool retreat=r==Leave||r==Displace||r==Recover;
  int plan=ChooseManeuver(retreat,fs.ReadIsRetreating(foe)||r==Press,odds,caps,screen,fast,
   Math.Abs(left-right)*100/threat,centre,threat);
  plan=ManoeuvreChoice(s,f,plan,retreat,odds);
  if(fresh){
   a[Opened]=now;a[ReserveTo]=count>=10?now+13+Doctrine(s,fs.ReadFleetOwner(f),"Reserve",30)/3+f%10:now;
   a[ContactFleet]=foe;a[ContactGen]=gen;a[ManeuverHex]=hex;a[ManeuverCount]=count;
  }
  // A broken screen may interrupt a manoeuvre. Lesser changes wait until
  // the current wing has had time to clear its approach.
  if(fresh||now>=a[Expiry]||plan==FallBack||plan==CutOff||odds+35<a[PriorOdds]){
   a[Maneuver]=plan;a[Expiry]=now+25+f%9;a[Weak]=left==right?(f%2==0?1:-1):left<right?1:-1;
   a[PriorOdds]=odds;
  }
  if(count*5<a[ManeuverCount]*4||odds<76||plan==CutOff||len<9*U)a[ReserveTo]=now;
  a[OriginX]=x;a[OriginY]=y;a[FrontX]=axis.X;a[FrontY]=axis.Y;
  a[Inspected]=now;a[AssessAt]=now+8-Doctrine(s,fs.ReadFleetOwner(f),"Scout",50)/25+f%4+CommandDelay(s,FleetPost,f);
 }
 static LocalPoint Station(int layout,int rank,int hull,int role,long spacing){
  int row=rank/9,sign=(rank&1)==0?1:-1,n=(rank+1)/2;
  double across=(rank%9+1)/2*sign,forward=-row;
  switch(layout){
   case 1:across=sign*n;forward=-.8*n;break;
   case 2:across=0;forward=-sign*n;break;
   case 3:across*=1.45;forward*=1.5;break;
   case 4:if(hull==2)forward+=2.5;break;
   case 5:across=Math.Sin(rank*2.399963)*Math.Sqrt(rank)*.84;forward=Math.Cos(rank*2.399963)*Math.Sqrt(rank)*.84;break;
   case 6:across=sign*(2+n%4);forward=-(n/4);break;
   case 7:if(role==2)forward-=3;break;
   case 8:across=sign*n;forward=-across*.65;break;
   case 9:double theta=(rank%10*3%10)*.62831853+rank/10*.3;across=Math.Sin(theta)*(2+rank/10*1.3);forward=Math.Cos(theta)*(2+rank/10*1.3);break;
  }
  return new LocalPoint((long)(forward*spacing),(long)(across*spacing));
 }
 static LocalPoint VectorOrder(long[] a,long advance,long across)=>new LocalPoint(
  a[OriginX]+(advance*a[FrontX]-across*a[FrontY])/U,
  a[OriginY]+(advance*a[FrontY]+across*a[FrontX])/U);
 static LocalPoint Coordinate(GameState s,int id,long[] p,int rank,LocalPoint intent,Dictionary<int,long[]> d){
  int f=(int)p[OwnerFleet],now=s.GameTick,h=s.unitStore.ReadType(id),task=(int)p[TaskId];
  if(p[Mark]<0||task==BreakContact||task==Evade||task==Rally||task==Directed||
    !d.TryGetValue(~f,out var a)||a.Length!=FleetFields||a[Maneuver]==0||a[Inspected]+12<now||a[ManeuverHex]!=p[1]||
    FleetBattleOrders.Style(s,f)!=0||s.fleetStore.ReadFleetTactic(f)!=0)return intent;
  int layout=CombatFormations.Get(s,f).Layout;
  bool flex=layout!=10&&Set("Cohesion",0,0,2)==1;
  long wing=((rank/3+f)%2==0?1:-1),weak=a[Weak],lane=(rank%3-1)*2*U;
  bool assigned=s.CombatControl.ReadRole(id)!=0;
  bool reserve=!assigned&&now<a[ReserveTo]&&h<=3&&rank%5==3;
  if(assigned&&!flex)return intent;
  var target=TrackPoint(s,(int)p[Mark],d);
  long dist=Len(target.X-p[3],target.Y-p[4]);
  bool sortie=task==Interdict||task==Chase||task==Strike||task==Extend;
  if(reserve&&dist>10*U&&task!=Interdict){
   // A reserve can fire from its station, but it must not start a pass
   // until released or until the screen is actually breached.
   p[Leg]=0;p[End]=p[CommittedTo]=0;p[TaskId]=Picket;
   return VectorOrder(a,-11*U,wing*6*U+lane);
  }
  int plan=(int)a[Maneuver];
  if(!assigned&&plan==FallBack&&Response(s,f)==0){
   // Leapfrog two escorts while heavies retire. Guns remain independent.
   bool cover=h==3&&((rank+now/16)&1)==0;
   long back=cover?3*U:h>=4?-12*U:-5*U;
   if(now-a[Opened]<45||dist<18*U)return VectorOrder(a,back,wing*5*U+lane);
  }
  if(flex){
   var slot=Station(layout,rank,h,(int)p[Channel],U*365*CombatFormations.SpacingPercent(s,f)/10000);
   var goal=VectorOrder(a,slot.X,slot.Y);
   long leash=sortie?16*U:5*U;
   var drift=Limit(intent.X-goal.X,intent.Y-goal.Y,leash);
   return new LocalPoint(goal.X+drift.X,goal.Y+drift.Y);
  }
  if(Response(s,f)!=0&&plan!=CutOff||task==Interdict||task==Extend||task==Rally||task==SupportLine)return intent;
  long push=0,flank=0;
  switch(plan){
   case WrapWings: if(h!=2||task==Strike)return intent;flank=wing*Math.Clamp(dist/3,4*U,15*U)+lane;break;
   case Refuse: flank=weak*(h>=4?4:10)*U+lane;push=h<=3?5*U:-2*U;break;
   case ShieldLine: if(h==3&&task!=Chase)return VectorOrder(a,7*U,wing*6*U+lane);if(h>=4)push=-3*U;break;
   case Pierce: if(h<=3&&!sortie)return VectorOrder(a,Math.Clamp(dist,7*U,22*U),lane+wing*2*U);break;
   case CutOff: if(h<=3&&d.TryGetValue((int)p[Mark],out var victim)&&victim.Length==PilotSize)
     return new LocalPoint(target.X+victim[5]*22-a[FrontY]*wing*3,target.Y+victim[6]*22+a[FrontX]*wing*3);break;
  }
  return new LocalPoint(intent.X+(a[FrontX]*push-a[FrontY]*flank)/U,intent.Y+(a[FrontY]*push+a[FrontX]*flank)/U);
 }
}
