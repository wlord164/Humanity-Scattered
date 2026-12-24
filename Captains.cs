using System;
using System.Collections.Generic;
using Core.Simulation;
public static partial class Navy {
 // Task codes are saved and independent of the native movement phase.
 const int Closing=1,Strike=2,Extend=3,Interdict=4,Picket=5,Chase=6,
  FiringLine=7,SupportLine=8,BreakContact=9,Rally=10,Evade=11,Directed=12;
 static LocalPoint TrackPoint(GameState s,int id,Dictionary<int,long[]> records){
  if(records.TryGetValue(id,out var p)&&p.Length==PilotSize&&p[2]==s.CurrentTick&&p[0]==s.UnitGeneration(id))
   return new LocalPoint(p[3],p[4]);
  return LocalSpace.Unit(s.unitStore,id);
 }
 static Dictionary<int,int> SalvoThreats(GameState s){
  var result=new Dictionary<int,int>();
  foreach(var q in Incoming(s.CombatControl)){
   int id=q[Victim];
   if(q[Kind]!=1||q[DueTick]<s.GameTick||q[DueTick]>s.GameTick+10||id<0||id>=s.nextUnitID||
      q[VictimGen]!=s.UnitGeneration(id)||q[SystemId]!=s.unitStore.ReadHex(id)||q[UnitFleet]!=s.unitStore.ReadFleetId(id))continue;
   result[id]=Math.Min(100,result.GetValueOrDefault(id)+(q[Missile]!=0?10:4)+
     (int)Math.Clamp(100L*q[Payload]/Math.Max(1,s.unitStore.ReadMaxHealth(id)),0,40));
  }
  return result;
 }
 static int Presence(GameState s,int id){
  var u=s.unitStore;int weight=u.ReadType(id) switch{2=>5,3=>10,4=>18,5=>21,_=>4};
  return weight*(int)(50+50L*u.ReadCurrentHealth(id)/Math.Max(1,u.ReadMaxHealth(id)))/100;
 }
 // Assess local strength from the shared start-of-step positions. Count only
 // hostile sides, so unrelated fleets and neutral traffic cannot cause panic.
 static void Picture(GameState s,int id,long[] p,Dictionary<int,long[]> d,Dictionary<long,List<int>> grid){
  var u=s.unitStore;int hull=u.ReadType(id),f=(int)p[OwnerFleet];
  var own=CombatRange.FleetSide(s,f);
  long x=p[3],y=p[4],closest=long.MaxValue;
  int cover=0,risk=0,screen=0,near=-1;
  for(int a=-2;a<=2;a++)for(int b=-2;b<=2;b++){
   if(!grid.TryGetValue(Cell(x+a*16*U,y+b*16*U),out var neighbours))continue;
   foreach(int j in neighbours){
    if(j==id)continue;
    var q=d[j];if(q[1]!=p[1])continue;
    long r=Len(q[3]-x,q[4]-y);if(r>32*U)continue;
    int strength=Presence(s,j)*(r<14*U?2:1);
    if(u.Owner[j]==u.Owner[id]){
     cover+=strength;
     if(u.ReadType(j)==3&&r<24*U)screen++;
    }else{
     bool hostile=q[OwnerFleet]==p[Contact];
     if(!hostile&&own!=null)foreach(var enemy in own.Enemies)if(enemy.Owner==u.Owner[j]){hostile=true;break;}
     if(!hostile||!Traceable(s,u.Owner[id],u.Owner[j],(int)p[1]))continue;
     risk+=strength;
     if(r<closest){near=j;closest=r;}
    }
   }
  }
  int guard=hull==3?AnchorShip(s,p,id,true):hull==5?AnchorShip(s,p,id,false):-1;
  p[Cover]=cover;p[Threat]=risk;p[Closest]=near;p[Guarding]=guard;
  p[RiskNow]=Math.Clamp(risk*100/(Presence(s,id)*2+cover+1),0,500);
  if(hull==5&&screen==0&&risk>0)p[RiskNow]+=70;
 }
 // Prefer a clear route behind nearby friendly ships and away from closing
 // enemies. Check three exits against the system boundary and predicted motion.
 static LocalPoint ExitLane(GameState s,int id,long[] p,long dx,long dy,long distance,
     Dictionary<int,long[]> d,Dictionary<long,List<int>> grid){
  long x=p[3],y=p[4],n=Math.Max(1,Len(dx,dy)),best=long.MinValue;
  var here=new LocalPoint(x,y);LocalPoint exit=here;
  for(int side=-1;side<=1;side++){
   long back=side==0?10:7,cross=side*7;
   long ax=(-back*dx-cross*dy)*distance/(n*10),ay=(-back*dy+cross*dx)*distance/(n*10);
   var end=CombatFlightMotion.Bound(s,(int)p[OwnerFleet],new LocalPoint(x+ax,y+ay),here,false);
   long score=Len(end.X-x,end.Y-y)+(ax*p[5]+ay*p[6])/Math.Max(U,Len(p[5],p[6])*2);
   if(side==p[Side])score+=2*U;
   for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
    if(!grid.TryGetValue(Cell(end.X+a*16*U,end.Y+b*16*U),out var group))continue;
    foreach(int j in group){
     if(j==id)continue;var q=d[j];if(q[1]!=p[1])continue;
     long r=Len(q[3]+8*q[5]-end.X,q[4]+8*q[6]-end.Y);
     if(r>16*U||!Traceable(s,s.unitStore.Owner[id],s.unitStore.Owner[j],(int)p[1]))continue;
     if(r<3*U)score-=9*U;
     else if(s.unitStore.Owner[j]==s.unitStore.Owner[id])score+=Math.Min(4,s.unitStore.ReadType(j))*U/2;
     else if(q[OwnerFleet]==p[Contact]||j==p[Closest])score-=16*U-r;
    }
   }
   if(score>best){best=score;exit=end;}
  }
  return exit;
 }
 static LocalPoint CommitTo(long[] p,int task,int leg,int until,LocalPoint aim){
  p[TaskId]=task;p[Leg]=leg;p[CommittedTo]=p[End]=until;p[AimX]=aim.X;p[AimY]=aim.Y;
  return aim;
 }
 static bool Cooling(GameState s,int id){
  bool known=false;
  var mounts=Mounts(s.CombatControl);
  for(int k=0;k<9;k++){
   if(!mounts.TryGetValue(id*16+k,out var m)||m[GenM]!=s.UnitGeneration(id))continue;
   known=true;
   if(m[LeftM]>0||m[NextM]<=s.GameTick+2&&m[HotM]<99&&m[CellM]>15)return false;
  }
  return known;
 }
 static LocalPoint Captain(GameState s,int id,long[] p,int foe,long max,Dictionary<int,long[]> d,
     Dictionary<long,List<int>> grid,int incoming){
  var u=s.unitStore;int now=s.GameTick,h=u.ReadType(id),f=(int)p[OwnerFleet];
  long x=p[3],y=p[4],hp=u.ReadCurrentHealth(id),full=Math.Max(1,u.ReadMaxHealth(id));
  long loss=Math.Max(0,p[Health]-hp);p[Health]=hp;
  if(loss*20>=full)p[HitUntil]=now+7;
  bool sudden=incoming>=24&&p[Shock]<24;
  p[Shock]=incoming;
  if(now>=p[ThinkAt]||loss*20>=full||sudden){
   Picture(s,id,p,d,grid);p[ThinkAt]=now+3+(id+now)%4+Impair(s,id,BridgeFault)/110+CommandDelay(s,CaptainPost,id);
  }
  int response=Response(s,f);
  if(FleetBattleOrders.Style(s,f)!=0||response==Leave||response==Recover||response==Displace){
   p[TaskId]=Directed;p[CommittedTo]=0;
   return Course(s,id,p,foe,max,d);
  }
  var target=TrackPoint(s,foe,d);
  long dx=target.X-x,dy=target.Y-y,dist=Math.Max(1,Len(dx,dy));
  long range=Math.Max(4,FleetCombatGroups.PreferredRange(s,id))*U;
  long remaining=Len(p[AimX]-x,p[AimY]-y);
  int task=(int)p[TaskId];
  bool ongoing=now<p[CommittedTo]&&remaining>Math.Max(U,max*4);
  bool critical=hp*100<full*(h==5?57:38)||Impair(s,id,DriveFault)>=575||
    Impair(s,id,PowerFault)>=600||Impair(s,id,GunFault)>=725;
  bool exposed=p[RiskNow]>(h==5?110:165)&&p[Threat]>=10;
  bool impact=p[HitUntil]>now||incoming>=(h==2?16:24);
  bool breach=h==5&&p[Closest]>=0&&p[RiskNow]>=90;
  bool emergency=critical||breach||impact&&(exposed||incoming>=38)||exposed&&h<=3&&dist<12*U;
  if(ongoing&&(task==BreakContact||task==Evade||task==Rally&&!sudden))
   return new LocalPoint(p[AimX],p[AimY]);
  if(now>=p[RestTo]&&emergency&&dist<Math.Max(range,32*U)){
   int near=(int)p[Closest];
   if(near>=0&&d.TryGetValue(near,out var q)&&q.Length==PilotSize&&q[2]==s.CurrentTick&&q[1]==p[1]){
    dx=q[3]-x;dy=q[4]-y;
   }
   if(dx==0&&dy==0)dx=U;
   long away=(h==2?17:h==3?15:h==5?23:18)*U;
   int time=(int)Math.Clamp(away/max/4+5,11,55);
   var exit=ExitLane(s,id,p,dx,dy,away,d,grid);
   p[RestTo]=now+time+20+id%13;
   return CommitTo(p,critical||breach?BreakContact:Evade,2,now+time,exit);
  }
  if(task==BreakContact||task==Evade){
   int ally=AnchorShip(s,p,id,h<4);
   if(ally>=0){
    var at=TrackPoint(s,ally,d);
    long clearance=(h>=4?9:5)*U;
    var rendezvous=new LocalPoint(at.X-dx*clearance/dist-dy*p[Side]*4*U/dist,at.Y-dy*clearance/dist+dx*p[Side]*4*U/dist);
    return CommitTo(p,Rally,2,now+Math.Clamp((int)(Len(rendezvous.X-x,rendezvous.Y-y)/max/4),8,26),rendezvous);
   }
   p[Leg]=0;
  }
  if(ongoing&&task==Extend)return new LocalPoint(p[AimX],p[AimY]);
  if(h==2&&p[Leg]==1&&p[LastSalvo]>0&&now-p[LastSalvo]<4&&now>=p[Rearm]&&
     Len(p[5],p[6])>max/3&&Cooling(s,id)){
   // Exit along the attack velocity, then acquire a fresh line of approach.
   long travel=Math.Clamp(range*2/3,10*U,21*U);
   var lane=FixedMovement.Along(p[5],p[6],travel,Math.Max(1,Len(p[5],p[6])));
   int time=(int)Math.Clamp(travel/max/4,6,21);
   p[Rearm]=now+time+9;p[LockEnd]=now+time;
   return CommitTo(p,Extend,2,now+time,new LocalPoint(x+lane.X,y+lane.Y));
  }
  if(h==5&&response==0&&p[Guarding]>=0){
   int screen=(int)p[Guarding];
   if(screen<s.nextUnitID&&u.ReadCurrentHealth(screen)>0&&u.ReadFleetId(screen)==f){
    if(ongoing&&task==SupportLine)return new LocalPoint(p[AimX],p[AimY]);
    // Stay one screen depth behind the picket, offset from its firing lane.
    // A flagship must also close if its longest usable guns are out of range.
    var guard=TrackPoint(s,screen,d);
    long reach=Math.Max(6,FleetCombatGroups.PreferredRange(s,id,3))*U;
    long back=Math.Clamp(reach/4,7*U,17*U);
    long sx=guard.X-target.X,sy=guard.Y-target.Y,n=Math.Max(U,Len(sx,sy));
    long offset=p[Side]*5*U;
    var slot=Limit(sx+(sx*back-sy*offset)/n,sy+(sy*back+sx*offset)/n,reach*91/100);
    return CommitTo(p,SupportLine,4,now+14+id%10,new LocalPoint(target.X+slot.X,target.Y+slot.Y));
   }
  }
  if(h==3&&p[Guarding]>=0&&response==0){
   int protect=(int)p[Guarding];
   if(protect<s.nextUnitID&&u.ReadCurrentHealth(protect)>0&&u.ReadFleetId(protect)==f){
    var asset=TrackPoint(s,protect,d);
    long tether=Len(x-asset.X,y-asset.Y),gap=Len(target.X-asset.X,target.Y-asset.Y);
    bool raid=u.ReadType(foe)<=3&&gap<26*U;
    if(raid&&gap>14*U&&d.TryGetValue(foe,out var runner)&&runner.Length==PilotSize&&runner[2]==s.CurrentTick&&
       (target.X-asset.X)*runner[5]+(target.Y-asset.Y)*runner[6]>gap*U/20)raid=false;
    bool pursuit=!raid&&Doctrine(s,u.Owner[id],"Pursuit",60)>=40&&p[RiskNow]<85&&p[Cover]>12&&u.ReadCurrentHealth(foe)*3L<u.ReadMaxHealth(foe)*2L&&dist<26*U;
    if(ongoing&&(task==Interdict||task==Picket&&!raid||task==Chase&&!raid&&tether<22*U))
     return new LocalPoint(p[AimX],p[AimY]);
    var aim=target;
    if(d.TryGetValue(foe,out var enemy)&&enemy.Length==PilotSize&&enemy[2]==s.CurrentTick){
     long lead=Math.Clamp(dist/Math.Max(1,max),2,12);
     aim=new LocalPoint(target.X+enemy[5]*lead,target.Y+enemy[6]*lead);
    }
    int job=raid?Interdict:pursuit&&tether<18*U?Chase:Picket;
    long sx=aim.X-asset.X,sy=aim.Y-asset.Y,n=Math.Max(1,Len(sx,sy));
    long reach=job==Picket?Math.Clamp(n/2,6*U,12*U):Math.Min(n,job==Chase?22*U:16*U);
    long wing=p[Side]*(job==Picket?6:2)*U;
    var point=new LocalPoint(asset.X+(sx*reach-sy*wing)/n,asset.Y+(sy*reach+sx*wing)/n);
    return CommitTo(p,job,4,now+4+id%5,point);
   }
  }
  if(task==Rally||task==Extend||task==Picket||task==Interdict){p[Leg]=p[End]=0;}
  var next=Course(s,id,p,foe,max,d);
  p[TaskId]=response==Press?Chase:p[Leg]==2?Extend:p[Leg]==1?Strike:
    h==5?SupportLine:h==4?FiringLine:p[Leg]==4?Picket:Closing;
  p[CommittedTo]=p[End];
  return next;
 }
}
