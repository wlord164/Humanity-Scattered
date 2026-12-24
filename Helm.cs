using System;
using System.Collections.Generic;
using Core.Simulation;
using Chronos.Simulation;

public static partial class Navy {
 // Original slots 0..23 remain stable. Angles use 100000 units/radian measured
 // counterclockwise from +X. Zero in Issued is the uninitialised sentinel.
 const int Spin=24,TaskId=25,CommittedTo=26,ThinkAt=27,RiskNow=28,Cover=29,
   HitUntil=30,LastSalvo=31,RestTo=32,Guarding=33,Threat=34,Closest=35,
   Engine=36,Power=37,Shock=38,Rearm=39,PilotSize=40;
 static bool TrainBow(GameState s,int id,int f,int hull,int role){
  if(hull<4)return false;
  foreach(var m in FleetCombatGroups.Profile(s,f,role).Mounts){
   if(m.Unit!=id||(m.Key&15)!=0)continue;
   if(m.Gun.Size<2||m.Gun.Category!=0||m.Gun.PointDefense)return false;
   return s.CombatControl.Reloads.GetValueOrDefault(m.Key)<=s.GameTick+5;
  }
  return false;
 }
 static double TurnDelta(double a)=>Math.IEEERemainder(a,2*Math.PI);
 static double Direction(long[] p)=>(p[Issued]-1)/100000.0-Math.PI;
 static long CombatLimit(long speed,int hull)=>Math.Max(1,CombatDrive(speed)*(hull switch{
   2=>90,3=>80,4=>70,5=>65,_=>100})/100);
 // A snapshot is the sole bridge to the view. Rendering must not advance
 // a pilot or observe mutable state after the simulation lock is released.
 // Capture still owns a new, immutable pose table. Remember only the size
 // of the last visible roster on this session under the same epoch lock.
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ChronosSimulationSession,int[]> poseCounts=new();
 internal static void ReservePoses(Dictionary<int,ChronosUnitPose> poses,ChronosSimulationSession session,ChronosMotionInterest interest,int budget){
  if(poseCounts.TryGetValue(session,out var last)&&last[0]==interest.System&&last[1]>16)
   poses.EnsureCapacity(Math.Min(budget,last[1]));
 }
 internal static void RecordPoses(ChronosMotionSnapshot image,ChronosSimulationSession session){
  if(!poseCounts.TryGetValue(session,out var last)){last=new int[2];poseCounts.Add(session,last);}
  last[0]=image.Interest.System;last[1]=image.UnitCount;
 }
 public static ChronosUnitPose Orient(ChronosUnitPose pose,GameState s){
  var injury=Faults(s,pose.Id);
  if(injury!=null&&injury[0]==pose.Generation){
   pose.HsDamage=FaultWord(s,pose.Id);pose.HsHit=injury[LastPierce];pose.HsSlot=injury[LostSlot];
  }
  if(worlds.TryGetValue(s.CombatControl,out var d)&&d.TryGetValue(pose.Id,out var p)&&
     p.Length==PilotSize&&p[0]==pose.Generation&&p[OwnerFleet]==pose.Fleet&&
     p[2]<=s.CurrentTick&&p[2]>=s.CurrentTick-1){
   pose.HsBearing=(int)p[Issued];pose.HsPower=(int)p[Power];pose.HsVX=(int)p[5];pose.HsVY=(int)p[6];
  }
  return pose;
 }
 // Separate bow rotation, forward drive, counterthrust and steering jets.
 // A new course never assigns a new velocity. At cruise a small error is
 // left alone so the hull can turn to unmask its guns without decelerating.
 public static LocalPoint Fly(long[] p,int hull,long dx,long dy,long top,int ramp,int dt,int turn,long targetX,long targetY,bool axialBattery=false){
  long vx=p[5],vy=p[6],speed=Len(vx,vy),dist=Len(dx,dy);
  if(dt<=0)return new LocalPoint(vx,vy);
  long acc=Math.Max(1,top/ramp);
  double step=dt/250.0;
  long brake=Math.Max(1,acc*71/100);
  long safe=Math.Min(top,(long)(Math.Sqrt(2.0*brake*dist+brake*brake*.25)-brake*.5));
  var wish=Limit(dx,dy,Math.Max(0,safe));
  long ex=wish.X-vx,ey=wish.Y-vy;
  long error=Len(ex,ey);
  bool coast=error<=Math.Max(2,top/14)&&dist>top*3;
  double course=dist>0?Math.Atan2(dy,dx):Math.Atan2(vy,vx);
  double track=speed>0?Math.Atan2(vy,vx):course;
  double bow=p[Issued]>0?Direction(p):speed>0?track:course;
  double wanted=course;
  if(coast||speed>top*3/4&&error<top/3){
   double aim=Math.Atan2(targetY,targetX);
   if(hull>=4&&!axialBattery){
    // Select the nearer broadside while maintaining a long firing lane.
    double port=TurnDelta(aim+Math.PI/2-track),starboard=TurnDelta(aim-Math.PI/2-track);
    aim=track+(Math.Abs(port)<Math.Abs(starboard)?port:starboard);
   }
   double arc=axialBattery?1.24:hull>=4?1.12:hull==3?.82:.58;
   wanted=track+Math.Clamp(TurnDelta(aim-track),-arc,arc);
  }else if(speed>top/5){
   // Brake before a reversal. Do not use reverse thrust as a second main drive.
   double side=TurnDelta(course-track);
   if(Math.Abs(side)>2.8&&p[Spin]!=0)side=Math.CopySign(Math.Abs(side),p[Spin]);
   wanted=track+Math.Clamp(side,-1.18,1.18);
  }
  double rate=(hull==2?1.48:hull==3?1.02:hull==4?.54:.43)*turn/2000.0;
  double diff=TurnDelta(wanted-bow),spin=p[Spin]/100000.0;
  if(Math.Abs(diff)>3&&Math.Abs(spin)>.001)diff=Math.CopySign(Math.Abs(diff),spin);
  double slew=rate*(hull==2?.24:hull==3?.18:.12)*step;
  spin+=Math.Clamp(Math.Clamp(diff*.24,-rate,rate)-spin,-slew,slew);
  // Ease off yaw before a moving hull rotates past its own velocity.
  // Keep side slip and allow a full pivot at near-zero speed.
  if(speed>top/12){
   double slip=TurnDelta(bow-track);
   if(spin*slip>0)spin*=Math.Clamp((1.435-Math.Abs(slip))/.19,0,1);
  }
  bow=TurnDelta(bow+spin*step);
  p[Issued]=1+(long)Math.Round((bow+Math.PI)*100000);
  p[Spin]=(long)Math.Round(spin*100000);
  p[Power]=p[Engine]=0;
  if(coast)return new LocalPoint(vx,vy);
  double c=Math.Cos(bow),s=Math.Sin(bow),budget=acc*step;
  double along=vx*c+vy*s;
  double axial=Math.Clamp(ex*c+ey*s,-Math.Min(Math.Max(0,along),budget*.76),budget);
  double trim=Math.Clamp(ey*c-ex*s,-budget*.37,budget*.37);
  var change=Limit((long)Math.Round(c*axial-s*trim),(long)Math.Round(s*axial+c*trim),Math.Max(1,(long)budget));
  // Apply only available acceleration even after damage lowers a speed limit.
  var next=Limit(vx+change.X,vy+change.Y,Math.Max(top,speed));
  long ax=next.X-vx,ay=next.Y-vy;
  p[Power]=(long)Math.Clamp((ax*c+ay*s)*1000/budget,-1000,1000);
  p[Engine]=p[Power]>45?1:p[Power]<-45?2:Len(ax,ay)>budget*.03?3:0;
  return next;
 }
}
