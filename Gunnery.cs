using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;
using Chronos.Simulation;

public static partial class Navy {
 // Tempo changes how many normal solver steps fit in a local clock pulse.
 // Epoch boundaries (including pause and command processing) remain intact.
 public static int FixedRate(int requested)=>Math.Min(250,requested);
 public static bool Pulse(ChronosSimulationSession session){
  int steps=session.CurrentSpeed==ChronosGameSpeed.Fastest?4:session.CurrentSpeed==ChronosGameSpeed.Fast?2:1;
  bool any=false;
  for(int i=0;i<steps;i++){
   if(!session.Tick())break;
   any=true;
   if(session.IsPaused||session.CurrentSpeed<=ChronosGameSpeed.Normal)break;
  }
  return any;
 }
 // Each mount owns its next deadline in ORION's saved reload table. No
 // mutable random stream, fleet timer or frame time is involved. Vary a
 // reaction only when a legal shot is available, never during UI queries.
 static uint CycleNoise(GameState s,int key,int unit,uint phase){
  unchecked{
   uint z=(uint)key*0x9e3779b9u+(uint)s.UnitGeneration(unit)*0x85ebca6bu+(uint)s.GameTick*0x27d4eb2du+phase;
   z=(z^(z>>16))*0x7feb352du;z=(z^(z>>15))*0x846ca68bu;
   return z^(z>>16);
  }
 }
 // Turret state belongs to this world, follows the mount key and is
 // invalidated by hull recycling or changing the fitted component.
 const int GenM=0,FitM=1,LastM=2,HotM=3,CellM=4,TrackM=5,TrackGen=6,TurnM=7,
  NextM=8,LeftM=9,ShotsM=10,ResetM=11,TargetM=12,OrderM=13,PhaseM=14,BankM=15,CountM=16;
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,int[]>> fittings=new();
 public static Dictionary<int,int[]> Mounts(CombatControlState c)=>fittings.GetOrCreateValue(c);
 public static void ForgetGuns(CombatControlState c,int id){
  if(fittings.TryGetValue(c,out var d))for(int i=0;i<=8;i++)d.Remove(id*16+i);
 }
 static void SaveGuns(CombatControlState c,System.IO.BinaryWriter w){
  var d=Mounts(c);var keys=new List<int>(d.Keys);keys.Sort();w.Write(keys.Count);
  foreach(int key in keys){w.Write(key);foreach(int n in d[key])w.Write(n);}
 }
 static void LoadGuns(CombatControlState c,System.IO.BinaryReader r,GameState s){
  var d=Mounts(c);d.Clear();int count=r.ReadInt32();
  if(count<0||count>9L*s.nextUnitID)throw new System.IO.InvalidDataException("Battery count");
  for(int i=0;i<count;i++){
   int key=r.ReadInt32();var v=new int[CountM];for(int j=0;j<CountM;j++)v[j]=r.ReadInt32();
   if(key<0||key/16>=s.nextUnitID||key%16>8||v[LeftM]<0||v[LeftM]>v[ShotsM]||v[ShotsM]>10||
      v[CellM]<0||v[CellM]>100||v[HotM]<0||v[HotM]>170||v[TurnM]<-1||v[TurnM]>=360)
    throw new System.IO.InvalidDataException("Battery state");
   d.Add(key,v);
  }
 }
 static int[] BatteryState(GameState s,WeaponMount m){
  var d=Mounts(s.CombatControl);int gen=s.UnitGeneration(m.Unit),now=s.GameTick;
  if(!d.TryGetValue(m.Key,out var v)||v[GenM]!=gen||v[FitM]!=m.Tech){
   d[m.Key]=v=new int[CountM];v[GenM]=gen;v[FitM]=m.Tech;v[CellM]=100;
   v[TrackM]=v[TurnM]=-1;v[LastM]=now;v[OrderM]=-1;v[TargetM]=-1;
  }
  int dt=Math.Clamp(now-v[LastM],0,200);
  if(dt>0){
   v[LastM]=now;
   int rate=Math.Max(1,WeaponCadence.Reload(s,m));
   v[HotM]=Math.Max(0,v[HotM]-dt*Math.Clamp(60/rate,1,10));
   int charge=Math.Clamp(72/rate,1,12);
   int factor=1000-Impair(s,m.Unit,PowerFault)*7/10;
   v[CellM]=Math.Min(100,v[CellM]+(int)(((long)now*charge*factor)/1000-((long)(now-dt)*charge*factor)/1000));
  }
  return v;
 }
 static bool ValidMark(GameState s,int fleet,int role,int id){
  var u=s.unitStore;
  return id>=0&&id<s.nextUnitID&&u.ReadCurrentHealth(id)>0&&u.ReadDisengaged(id)==0&&u.ReadFleetId(id)==fleet&&
    (role<0||FleetCombatGroups.RoleForUnit(s,id)==role);
 }
 // Retain a solution while it is useful. A secondary mount may cover
 // another exposed ship, but cannot bypass the selected screen or fleet.
 static int GunContact(GameState s,WeaponMount m,int[] v,int fleet,int role,int pilot,LocalPoint from,bool individual){
  if(!s.FleetMembers.TryGetValue(fleet,out var members))return -1;
  int prev=v[TrackM];var u=s.unitStore;
  if(ValidMark(s,fleet,role,prev)&&v[TrackGen]==s.UnitGeneration(prev)&&
     (v[LeftM]>0||s.GameTick<v[OrderM])&&(!individual||CombatRange.Reaches(m.Gun.Range,LocalSpace.WorldDistanceSquared(from,LocalSpace.Unit(u,prev)))))return prev;
  int choice=-1;long score=long.MaxValue;
  foreach(int id in members){
   if(!ValidMark(s,fleet,role,id))continue;
   long dist=LocalSpace.WorldDistanceSquared(from,LocalSpace.Unit(u,id));
   if(individual&&!CombatRange.Reaches(m.Gun.Range,dist))continue;
   int size=u.ReadType(id);
   long rank=(long)Math.Sqrt(dist)*5+((id*13^m.Key*37)&31);
   if(id==pilot)rank-=m.Key%16==0?180:12;
   if(m.Gun.Size>=1||m.Gun.Category==2){if(size>=4)rank-=44;}
   else if(size<=3)rank-=22;
   if(u.ReadCurrentHealth(id)*2L<u.ReadMaxHealth(id))rank-=24;
   if(rank<score){score=rank;choice=id;}
  }
  v[OrderM]=s.GameTick+13+(int)(CycleNoise(s,m.Key,m.Unit,44)%20);
  return choice;
 }
 static void StopString(GameState s,WeaponMount m,int[] v){
  if(v[LeftM]==0)return;
  v[LeftM]=0;v[NextM]=Math.Max(s.GameTick+1,v[ResetM]);s.CombatControl.Reloads[m.Key]=v[NextM];
 }
 static bool Train(GameState s,WeaponMount m,int[] v,int id,int target,LocalPoint from,LocalPoint to){
  int now=s.GameTick,gen=id<0?-1:s.UnitGeneration(id);
  to=AimLine(s,m,from,to,id);
  int angle=((int)(Math.Atan2(to.Y-from.Y,to.X-from.X)*180/Math.PI)+360)%360;
  bool change=id!=v[TrackM]||gen!=v[TrackGen]||target!=v[TargetM];
  if(change){
   StopString(s,m,v);
   // A laser's pending trigger belongs to the mount. Changing aim still
   // incurs acquisition time, but cannot keep rerolling the trigger.
   if(m.Gun.Category!=1)v[BankM]=0;
   v[TrackM]=id;v[TrackGen]=gen;v[TargetM]=target;
   int delay=1+(int)(CycleNoise(s,m.Key,m.Unit,693)%((uint)(v[TurnM]<0?Math.Clamp(WeaponCadence.Reload(s,m),4,21):3)));
   delay=Math.Max(1,delay+Impair(s,m.Unit,SensorFault)/150+Impair(s,m.Unit,BridgeFault)/250+CrewDelay(s,m.Unit)+ReadinessDelay(s,m.Unit));
   if(v[TurnM]<0)v[TurnM]=angle;
   v[NextM]=Math.Max(v[NextM],now+delay);v[PhaseM]=now-1;
  }
  if(v[PhaseM]!=now){
   int diff=(angle-v[TurnM]+540)%360-180;
   int slew=m.Gun.Category==2?180:m.Gun.Size==0?39:m.Gun.Size==1?24:15;
   slew=Math.Max(4,slew*(1000-Impair(s,m.Unit,SensorFault)/2)/1000);
   v[TurnM]=(v[TurnM]+Math.Clamp(diff,-slew,slew)+360)%360;v[PhaseM]=now;
  }
  if(Math.Abs((angle-v[TurnM]+540)%360-180)>9||!Bearing(s,m.Unit,m,from,to)){StopString(s,m,v);return false;}
  if(v[LeftM]>0&&now>v[NextM]+1)StopString(s,m,v);
  return now>=v[NextM]&&WeaponCadence.Ready(s,m);
 }
 // BankM holds a kinetic broadside deadline or a laser trigger deadline,
 // never both. Reserve once, after aim, range, heat and power checks.
 // The saved reload table also exposes the wait to readiness queries.
 static bool LaserTrigger(GameState s,WeaponMount m,int[] v,bool anotherStarted){
  int now=s.GameTick;
  if(v[BankM]==0){
   // A cold emitter or one idle well past reload needs a fresh solution.
   // On a steady lock only the short release variation applies.
   uint span=v[ShotsM]==0||now-v[ResetM]>8?14u:4u;
   v[BankM]=now+(int)(CycleNoise(s,m.Key,m.Unit,2981)%span);
  }
  if(v[BankM]<=now&&anotherStarted)
   v[BankM]=now+1+(int)(CycleNoise(s,m.Key,m.Unit,4019)%3);
  if(v[BankM]<=now)return true;
  s.CombatControl.Reloads[m.Key]=v[NextM]=v[BankM];
  return false;
 }
 static int EnergyCost(WeaponMount m,int count){
  int budget=m.Gun.Category==1?(m.Gun.Size>0?79:67):m.Gun.Category==2?41:48;
  return (budget+count-1)/count;
 }
 static int StringSize(GameState s,WeaponMount m,int[] v){
  if(v[LeftM]>0)return v[ShotsM];
  uint n=CycleNoise(s,m.Key,m.Unit,123);int size=m.Gun.Size;
  int count=m.Gun.Category switch{
   1=>size==0?2+(int)(n%3):size==1?4+(int)(n%3):6+(int)(n%4),
   2=>n%5<2?1:2+(int)((n>>6)%3),_=>1};
  return Math.Min(count,m.Gun.Power);
 }
 // One fitted shot's power and supply cost per string, including a
 // sustained beam. No catch-up damage if the target breaks the lock.
 static void CycleGun(GameState s,WeaponMount m,int[] v,int shots,int disparity,bool broadside){
  int now=s.GameTick;uint n=CycleNoise(s,m.Key,m.Unit,1773);
  if(v[LeftM]==0){
   int baseTime=WeaponCadence.Reload(s,m,disparity);
   int spread=Math.Clamp(baseTime/3,1,12);
   v[ResetM]=now+Math.Max(2,baseTime+(int)(n%(uint)(2*spread+1))-spread);
   v[ShotsM]=v[LeftM]=shots;
  }
  v[BankM]=0;
  v[HotM]+=(m.Gun.Category==1?64:m.Gun.Category==0?60:43)/shots;
  v[CellM]-=EnergyCost(m,shots);
  if(--v[LeftM]>0){
   bool sustained=m.Gun.Category==1&&m.Gun.Size>0;
   // Continuous beams keep paying each tick. Light pulses have an
   // uneven one-to-three tick separation within the same power budget.
   v[NextM]=now+(sustained?1:1+(int)((n>>8)%(m.Gun.Category==1?3u:2u)));
  }else v[NextM]=Math.Max(now+(broadside?4:2),v[ResetM]);
  s.CombatControl.Reloads[m.Key]=v[NextM];
 }
 static bool Abeam(GameState s,int id,long[] p,LocalPoint from,LocalPoint to){
  if(p==null||p.Length!=PilotSize||s.unitStore.ReadType(id)<4)return false;
  long x=to.X-from.X,y=to.Y-from.Y;
  if(p[Issued]==0||p[2]!=s.CurrentTick)return false;
  double bow=Direction(p);
  return Math.Abs(x*Math.Cos(bow)+y*Math.Sin(bow))<Len(x,y)*.5;
 }
 // The transient lock binds native targeting and the arrival solver to one hull.
 // The persistent round carries only identities and launch data.
 static readonly ConditionalWeakTable<GameState,int[]> solutions=new();
 static void Shoot(CombatSystem sys,GameState s,BattleEngagement battle,CombatSide side,TargetRef src,int role,int group,GroupTarget aim,GroupTarget rear,long dist,long behind,int disparity,int id,int contact){
  if(!solutions.TryGetValue(s,out var a)){a=new int[6];solutions.Add(s,a);}
  a[4]=a[5]=0;a[0]=1;a[1]=id;a[2]=contact;a[3]=contact<0?-1:s.UnitGeneration(contact);
  try{sys.FireMounts(s,battle,side,src,role,group,aim,rear,dist,behind,disparity);}
  finally{a[0]=0;}
 }
 static bool HasLock(GameState s,int target,int[] a){
  int id=a[2];var u=s.unitStore;
  return id>=0&&id<s.nextUnitID&&s.UnitGeneration(id)==a[3]&&u.ReadFleetId(id)==target&&u.ReadCurrentHealth(id)>0&&u.ReadDisengaged(id)==0;
 }
 public static void DirectHit(GameState s,int fleet,List<int> candidates){
  if(!solutions.TryGetValue(s,out var a)||a[0]==0||!HasLock(s,fleet,a)||!candidates.Contains(a[2]))return;
  candidates.Clear();candidates.Add(a[2]);
 }
 public static CombatVisualActor Shooter(CombatVisualActor original,GameState s){
  if(!solutions.TryGetValue(s,out var a)||a[0]==0)return original;
  return HullActor(s,a[1]);
 }
 public static CombatVisualActor Impact(CombatVisualActor original,GameState s){
  if(original.Kind!=CombatActorKind.Fleet)return original;
  if(solutions.TryGetValue(s,out var a)&&a[0]!=0&&HasLock(s,original.Id,a))return HullActor(s,a[2]);
  if(!s.FleetMembers.TryGetValue(original.Id,out var members))return original;
  int chosen=-1;long best=long.MaxValue;
  var u=s.unitStore;
  foreach(int id in members){
   if(s.unitStore.ReadCurrentHealth(id)<=0||s.unitStore.ReadDisengaged(id)!=0)continue;
   if(original.Group>=0&&FleetCombatGroups.RoleForUnit(s,id)!=original.Group)continue;
   // Concentrate group fire on exposed armour within the selected screen.
   // Break equivalent contacts across gunners and hold aim through a salvo.
   long score=(long)u.ReadCurrentHealth(id)+Math.Max(0,u.ReadShield(id)-u.ReadShieldDamage(id))+Math.Max(0,u.ReadArmor(id)-u.ReadArmorDamage(id));
   long total=(long)u.ReadMaxHealth(id)+u.ReadShield(id)+u.ReadArmor(id);
   score=score*1000/Math.Max(1,total)+unchecked((uint)(id*1597334677)^(uint)((a!=null&&a[0]!=0?a[1]:0)*73856093+s.GameTick/20*19349663))%41;
   if(chosen<0||score<best){chosen=id;best=score;}
  }
  return chosen<0?original:HullActor(s,chosen);
 }
 static CombatVisualActor HullActor(GameState s,int id){
  var u=s.unitStore;var point=LocalSpace.Unit(u,id);
  return new CombatVisualActor(CombatActorKind.Unit,id,u.Owner[id],u.ReadType(id),(int)(point.X>>16),(int)(point.Y>>16),LocalSpace.Pack(point));
 }
 // Independent mount traverse against a simulation bearing. Missiles and PD
 // can launch off axis. Slow hulls retain their last course while coasting.
 public static bool Bearing(GameState s,int ship,WeaponMount m,LocalPoint from,LocalPoint to){
  if(m.Gun.PointDefense||m.Gun.Category==2)return true;
  var d=World(s.CombatControl);
  int f=s.unitStore.ReadFleetId(ship);
  double bow;
  if(d.TryGetValue(ship,out var p)&&p.Length==PilotSize&&p[2]==s.CurrentTick&&p[Issued]>0)bow=Direction(p);
  else if(f>=0&&FlightOf(s,f,ship,out var flight,out _)&&(flight.AxisX!=0||flight.AxisY!=0))
   bow=Math.Atan2(-flight.AxisY,-flight.AxisX);
  else if(f>=0)bow=StandbyHeading(s,f);
  else return true;
  double delta=Math.Atan2(to.Y-from.Y,to.X-from.X)-bow;
  int hull=s.unitStore.ReadType(ship),slot=m.Key&15;
  // Centreline large kinetics, paired beam banks and traversing guns.
  var cls=DefinitionRegistry.Units[hull].Subtype;
  int mount=Sector(cls,slot,m.Gun.Category,m.Gun.Size,m.Gun.PointDefense);
  if(mount==1)return Math.Cos(delta)>=.913545;
  if(mount==2||mount==3)return Math.Sin(delta)*(mount==2?1:-1)>=.342020;
  int arc=Set("GunHalfArc",cls==EntitySubtype.Corvette?122:158,60,180);
  return Math.Cos(delta)>=Math.Cos(arc*Math.PI/180);
 }
}
