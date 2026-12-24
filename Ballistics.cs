using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using Core.Simulation;

public static partial class Navy {
 // Coordinates are 16.16 local-space values. A row owns its launch vector,
 // last sampled target and seeker. No view or random stream drives damage.
 const int Born=16,StepAt=17,FlightType=18,PX=19,PY=20,VX=21,VY=22,TX=23,TY=24,
  StrikeRadius=25,LockLost=26,Heavy=27,TravelLength=28,Defended=29,Width=30;
 static readonly ConditionalWeakTable<int[],int[]> trails=new();
 static LocalPoint VelocityAt(GameState s,int id){
  if(id>=0&&World(s.CombatControl).TryGetValue(id,out var p)&&p[2]>=s.CurrentTick-1&&p[0]==s.UnitGeneration(id)){
   if(p.Length==PilotSize||p.Length==8)return new LocalPoint(p[5]*4,p[6]*4);
  }
  return default;
 }
 static LocalPoint Lead(GameState s,int id,LocalPoint to,int ticks){
  var v=VelocityAt(s,id);return new LocalPoint(to.X+ticks*v.X,to.Y+ticks*v.Y);
 }
 static LocalPoint AimLine(GameState s,WeaponMount m,LocalPoint from,LocalPoint to,int id){
  if(id<0||m.Gun.Category!=0)return to;
  int ticks=FlightTicks(LocalSpace.WorldDistanceSquared(from,to),0);
  return Lead(s,id,to,ticks);
 }
 static void Launch(GameState s,int[] q,CombatVisualActor shooter,CombatVisualActor victim,WeaponMount m){
  var from=LocalSpace.Unpack(shooter.X,shooter.Y,shooter.PositionFraction);
  var to=LocalSpace.Unpack(victim.X,victim.Y,victim.PositionFraction);
  if(q[Kind]!=2)to=LocalSpace.Unit(s.unitStore,q[Victim]);
  bool guided=m.Gun.Category==2,heavy=guided&&m.Gun.Size>=2;
  int duration=shooter.Kind==CombatActorKind.Unit?FlightTicks(LocalSpace.WorldDistanceSquared(from,to),m.Gun.Category):q[DueTick]-s.GameTick;
  if(heavy)duration=Math.Min(25,(duration*4+2)/3);
  q[Born]=q[StepAt]=s.GameTick;q[DueTick]=s.GameTick+duration;
  q[FlightType]=guided?2:1;q[Heavy]=heavy?1:0;
  q[PX]=(int)from.X;q[PY]=(int)from.Y;q[TX]=(int)to.X;q[TY]=(int)to.Y;
  int id=q[Kind]==2?-1:q[Victim];
  var goal=Lead(s,id,to,duration);
  long x=goal.X-from.X,y=goal.Y-from.Y;
  int shooterId=q[Attacker];
  if(shooterId>=0){
   var v=VelocityAt(s,id);var gun=VelocityAt(s,shooterId);
   // Cross-range error grows with range and relative velocity. A launch
   // samples its own error once, so reloading never rerolls a miss.
   double err=Math.Min(.030,.001+Len(v.X-gun.X,v.Y-gun.Y)/(double)U*.009+Len(x,y)/(double)U*.00006);
   err+=Impair(s,shooterId,SensorFault)*.000034;
   double draw=(CycleNoise(s,m.Key,shooterId,4221)%20001-10000.0)/10000.0;
   if(!guided){
    long dx=(long)(y*draw*err);y+=(long)(x*draw*err);x-=dx;
   }else if(duration>1){
    // Cold launch from a side rack, followed by a bounded seeker turn.
    double outboard=((m.Key&1)==0?1:-1)*(heavy?.048:.104);
    long dx=(long)(y*outboard);y+=(long)(x*outboard);x-=dx;
   }
  }
  // Fixed hit envelopes are independent of the player's visual scaling.
  // Proximity fuses put a larger area at risk than a direct shell hit.
  double radius=guided?victim.Type switch{2=>.32,3=>.48,4=>.73,_=>.98}:
    victim.Type switch{2=>.10,3=>.155,4=>.245,_=>.43};
  q[StrikeRadius]=(int)(U*(q[Kind]==2?1.6:radius));
  q[TravelLength]=(int)Math.Max(1,Len(x,y));
  q[VX]=(int)Math.Round((double)x/duration);q[VY]=(int)Math.Round((double)y/duration);
  // The visual event owns only an append-only series of presentation
  // samples. Publish the index last, never expose the mutable payload.
  var path=new int[PathBase+(duration+1)*PathStride];
  path[1]=duration;path[2]=q[PX];path[3]=q[PY];path[4]=q[VX];path[5]=q[VY];path[6]=q[FlightType];path[7]=q[Heavy];
  path[PathBase+3]=q[Kind]==2?1:0;path[PathBase]=q[PX];path[PathBase+1]=q[PY];trails.Add(q,path);
 }
 public static void SendSalvo(CombatVisualStream stream,in CombatVisualEvent value,GameState s){
  var e=value;
  if(e.Weapons!=null&&e.Weapons.Length>0&&e.Weapons[0].Gun.Category!=1){
   var list=Incoming(s.CombatControl);
   if(list.Count>0){
    var q=list[list.Count-1];
    if(q[Born]==e.Tick&&q[Victim]==e.Target.Id&&q[SystemId]==e.System&&trails.TryGetValue(q,out var path))
     e.HsPath=path;
   }
  }
  stream.Publish(e);
 }
 static bool ValidTrack(GameState s,int[] q){
  int f=q[UnitFleet],id=q[Victim],hex=q[SystemId],owner=q[VictimOwner];
  if(id<0||!s.Engagements.TryGetValue(hex,out var battle))return false;
  var side=CombatSystem.FindSide(battle,(short)q[Gunner]);if(side==null)return false;
  bool hostile=false;foreach(var other in side.Enemies)if(other.Owner==owner){hostile=true;break;}
  if(!hostile)return false;
  if(q[Kind]==2)return id<s.nextBuildingID&&s.BuildingGeneration(id)==q[VictimGen]&&s.buildingStore.BuildingOwner[id]==owner&&s.buildingStore.BuildingHealth[id]>0;
  var u=s.unitStore;
  return id<s.nextUnitID&&u.Owner[id]==owner&&u.ReadCurrentHealth(id)>0&&u.ReadDisengaged(id)==0&&
    u.ReadHex(id)==hex&&u.ReadFleetId(id)==f&&s.UnitGeneration(id)==q[VictimGen]&&
    (f<0||f<s.nextFleetId&&s.FleetGenerations.GetValueOrDefault(f)==q[VictimFleetGen]);
 }
 static bool Trace(CombatSystem sys,GameState s,int[] q){
  int duration=q[DueTick]-q[Born];
  while(q[StepAt]<s.GameTick&&q[StepAt]<q[DueTick]){
   int tick=++q[StepAt],age=tick-q[Born],left=duration-age+1;
   bool live=ValidTrack(s,q),missile=q[FlightType]==2;
   int id=q[Victim];
   long x=q[PX],y=q[PY],dx=q[VX],dy=q[VY];
   var to=live&&q[Kind]!=2?LocalSpace.Unit(s.unitStore,id):new LocalPoint(q[TX],q[TY]);
   if(!live||missile&&q[Kind]!=2&&!Traceable(s,(short)q[Gunner],(short)q[VictimOwner],q[SystemId]))q[LockLost]=1;
   if(missile&&q[LockLost]==0){
    double step=Motor(age,duration,q[Heavy]!=0)*q[TravelLength];
    double heading=Math.Atan2(dy,dx);
    if(age>1){
     var predict=Lead(s,q[Kind]==2?-1:id,to,left-1);
     double desired=Math.Atan2(predict.Y-y,predict.X-x),delta=TurnDelta(desired-heading);
     double rate=q[Heavy]!=0?.135:.29;
     if(Math.Abs(delta)>1.35&&Len(to.X-x,to.Y-y)>q[StrikeRadius]*2)q[LockLost]=1;
     else heading+=Math.Clamp(delta,-rate,rate);
    }
    dx=(long)Math.Round(step*Math.Cos(heading));dy=(long)Math.Round(step*Math.Sin(heading));
    q[VX]=(int)dx;q[VY]=(int)dy;
   }
   // Closest approach between two moving points over the entire tick.
   // Even the fastest shell cannot skip over a crossing hull.
   long rx=x-q[TX],ry=y-q[TY],rvx=dx-(to.X-q[TX]),rvy=dy-(to.Y-q[TY]);
   double factor=Math.Clamp(-(rx*(double)rvx+ry*(double)rvy)/Math.Max(1,rvx*(double)rvx+rvy*(double)rvy),0,1);
   double ex=rx+rvx*factor,ey=ry+rvy*factor;
   bool hit=live&&q[LockLost]==0&&ex*ex+ey*ey<=q[StrikeRadius]*(double)q[StrikeRadius]&&(age==duration||factor<.999);
   q[PX]=(int)(x+Math.Round(dx*(hit?factor:1)));q[PY]=(int)(y+Math.Round(dy*(hit?factor:1)));
   q[TX]=(int)to.X;q[TY]=(int)to.Y;
   if(missile&&live&&q[Missile]!=0&&q[Defended]==0&&
     (hit||Len(q[PX]-to.X,q[PY]-to.Y)<18*U))Intercept(s,q);
   int result=q[Payload]<=0?3:hit?1:age>=duration?2:0;
   // Publish the layers the solver actually struck, including shield
   // depletion by an earlier shot in this same simulation step.
   var layers=result==1?Land(sys,s,q):CombatDamageLayers.None;
   if(trails.TryGetValue(q,out var path)){
    int offset=PathBase+age*PathStride;
    path[offset]=q[PX];path[offset+1]=q[PY];path[offset+2]=result;path[offset+3]=(int)layers;
    Volatile.Write(ref path[0],age);
   }
   if(result!=0)return false;
  }
  return true;
 }
}
