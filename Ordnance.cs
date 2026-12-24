using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // The engine has already consumed cooldowns and split off screened fire.
 // Evaluate each family separately so a beam cannot deliver a missile early.
 public static bool SplitVolley(CombatSystem sys,GameState s,BattleEngagement battle,CombatSide side,TargetRef source,int role,CombatVisualActor shooter,GroupTarget aim,long range,List<WeaponMount> guns){
  for(int i=1;i<guns.Count;i++)if(guns[i].Gun.Category!=guns[0].Gun.Category){
   for(int type=0;type<3;type++){
    var family=new List<WeaponMount>();
    foreach(var gun in guns)if(gun.Gun.Category==type)family.Add(gun);
    if(family.Count>0)sys.ApplyWeaponHit(s,battle,side,source,role,shooter,aim,range,family);
   }
   return true;
  }
  return false;
 }
 // One row per target and weapon family. Store stable identities, never
 // object references or view handles. The launch order breaks same-tick ties.
 const int DueTick=0,SystemId=1,Gunner=2,Origin=3,OriginGen=4,Battery=5,
   Victim=6,VictimGen=7,VictimOwner=8,UnitFleet=9,VictimFleetGen=10,Payload=11,Kind=12,Attacker=13,Missile=14,AttackerGen=15;
 static readonly ConditionalWeakTable<CombatControlState,List<int[]>> rounds=new();
 public static List<int[]> Incoming(CombatControlState control)=>rounds.GetOrCreateValue(control);
 static CombatDamageLayers QueueRound(GameState s,BattleEngagement b,CombatSide side,TargetRef source,int role,CombatVisualActor target,int fleet,int damage,long distance,int type,CombatVisualActor shooter,WeaponMount m){
  int id=target.Id;bool building=target.Kind==CombatActorKind.Building;
  if(!building&&target.Kind!=CombatActorKind.Unit)return CombatDamageLayers.None;
  int[] q=new int[Width];q[DueTick]=s.GameTick+FlightTicks(distance,type);q[SystemId]=b.HexId;q[Gunner]=side.Owner;
  q[Origin]=source.IsFleet?source.Id:-1;q[OriginGen]=s.FleetGenerations.GetValueOrDefault(q[Origin]);q[Battery]=role;
  q[Victim]=id;q[VictimGen]=building?s.BuildingGeneration(id):s.UnitGeneration(id);q[VictimOwner]=target.Owner;
  q[UnitFleet]=fleet;q[VictimFleetGen]=s.FleetGenerations.GetValueOrDefault(fleet);
  q[Attacker]=solutions.TryGetValue(s,out var gunner)&&gunner[0]!=0?gunner[1]:-1;
  q[AttackerGen]=q[Attacker]>=0?s.UnitGeneration(q[Attacker]):-1;
  q[Missile]=type==2&&fleet>=0?1:0;
  q[Payload]=damage;q[Kind]=building?2:fleet>=0?1:0;Launch(s,q,shooter,target,m);Incoming(s.CombatControl).Add(q);
  // Approximate only the effect material. Durability and battle statistics
  // are untouched until the native damage solver runs at the deadline.
  if(fleet>=0){
   if(s.unitStore.ReadShield(id)>s.unitStore.ReadShieldDamage(id))return CombatDamageLayers.Shield;
   if(s.unitStore.ReadArmor(id)>s.unitStore.ReadArmorDamage(id))return CombatDamageLayers.Armor;
  }
  return CombatDamageLayers.Hull;
 }
 public static CombatDamageLayers FleetRound(CombatSystem sys,GameState s,BattleEngagement b,CombatSide side,int fleet,int damage,int group,TargetRef source,int role,CombatVisualActor target,long distance,List<WeaponMount> weapons,CombatVisualActor shooter){
  int type=weapons[0].Gun.Category;
  if(type==1)return sys.ApplyFleetGroupSalvo(s,b,side,fleet,damage,group);
  return QueueRound(s,b,side,source,role,target,fleet,damage,distance,type,shooter,weapons[0]);
 }
 public static CombatDamageLayers FixedRound(CombatSystem sys,GameState s,BattleEngagement b,CombatSide side,TargetRef aim,int damage,TargetRef source,int role,CombatVisualActor target,long distance,List<WeaponMount> weapons,CombatVisualActor shooter){
  int type=weapons[0].Gun.Category;
  if(type==1)return sys.ApplyRawSalvoToTarget(s,b,side,aim,damage);
  return QueueRound(s,b,side,source,role,target,-1,damage,distance,type,shooter,weapons[0]);
 }
 static CombatDamageLayers Land(CombatSystem sys,GameState s,int[] q){
  int hex=q[SystemId],id=q[Victim],f=q[UnitFleet],owner=q[VictimOwner];
  if(!s.Engagements.TryGetValue(hex,out var b))return CombatDamageLayers.None;
  var side=CombatSystem.FindSide(b,(short)q[Gunner]);
  if(side==null)return CombatDamageLayers.None;
  bool hostile=false;foreach(var enemy in side.Enemies)if(enemy.Owner==owner){hostile=true;break;}
  if(!hostile)return CombatDamageLayers.None;
  long before=side.DamageDealt;CombatDamageLayers layers;
  if(q[Kind]==2){
   var st=s.buildingStore;
   if(s.BuildingGeneration(id)!=q[VictimGen]||st.BuildingHealth[id]<=0||st.BuildingHexIndex[id]!=hex||st.BuildingOwner[id]!=owner)return CombatDamageLayers.None;
   layers=sys.ApplyRawSalvoToTarget(s,b,side,TargetRef.Building(id),q[Payload]);
  }else{
   var u=s.unitStore;
   if(id<0||id>=s.nextUnitID||s.UnitGeneration(id)!=q[VictimGen]||u.Owner[id]!=owner||u.ReadCurrentHealth(id)<=0||u.ReadHex(id)!=hex||u.ReadDisengaged(id)!=0||u.ReadFleetId(id)!=f)return CombatDamageLayers.None;
   if(f>=0&&(f>=s.nextFleetId||s.FleetGenerations.GetValueOrDefault(f)!=q[VictimFleetGen]||s.fleetStore.ReadFleetOwner(f)!=owner||s.fleetStore.ReadFleetHex(f)!=hex||!s.FleetMembers.TryGetValue(f,out var members)||!members.Contains(id)))return CombatDamageLayers.None;
    if(!solutions.TryGetValue(s,out var lockOn)){lockOn=new int[6];solutions.Add(s,lockOn);}
    lockOn[4]=q[VX];lockOn[5]=q[VY];lockOn[0]=1;lockOn[1]=-1;lockOn[2]=id;lockOn[3]=q[VictimGen];
    try{
     if(f<0)layers=sys.ApplyRawSalvoToTarget(s,b,side,TargetRef.Unit(id),q[Payload]);
     else layers=sys.ApplyFleetGroupSalvo(s,b,side,f,q[Payload],-1);
    }
    finally{lockOn[0]=0;}
  }
  int origin=q[Origin],role=q[Battery];
  if(origin>=0&&origin<s.nextFleetId&&s.FleetGenerations.GetValueOrDefault(origin)==q[OriginGen]&&s.fleetStore.ReadFleetOwner(origin)==side.Owner&&s.fleetStore.ReadShipCount(origin)>0){
   var report=s.CombatControl.Report(s,origin);
   if((uint)role<(uint)report.Dealt.Length)report.Dealt[role]=CombatFleetReport.Add(report.Dealt[role],side.DamageDealt-before);
  }
  return layers;
 }
 // Native fleet defence is deferred to the terminal approach. Fit and
 // readiness are checked on the actual defending hull at that instant.
 public static int ScreenMissile(int damage,int ratio,int pd,List<WeaponMount> weapons){
  if(weapons.Count>0&&weapons[0].Gun.Category==2)return damage;
  return CombatProfiles.ApplyPointDefense(damage,ratio,pd);
 }
 static void Intercept(GameState s,int[] q){
  int f=q[UnitFleet],id=q[Victim],hex=q[SystemId],now=s.GameTick;
  if(q[FlightType]==0)q[Missile]=0;
  var u=s.unitStore;
  if(f<0||f>=s.nextFleetId||id<0||id>=s.nextUnitID||s.UnitGeneration(id)!=q[VictimGen]||
     u.ReadCurrentHealth(id)<=0||u.ReadDisengaged(id)!=0||u.ReadHex(id)!=hex||u.ReadFleetId(id)!=f||
     s.FleetGenerations.GetValueOrDefault(f)!=q[VictimFleetGen]||u.Owner[id]!=q[VictimOwner]||
     !s.Engagements.TryGetValue(hex,out var b))return;
  var side=CombatSystem.FindSide(b,(short)q[Gunner]);if(side==null)return;
  bool enemy=false;foreach(var foe in side.Enemies)if(foe.Owner==q[VictimOwner]){enemy=true;break;}
  if(!enemy)return;
  var at=q[FlightType]==0?LocalSpace.Unit(u,id):new LocalPoint(q[PX],q[PY]);int strength=0;
  for(int role=0;role<3;role++){
   var group=FleetCombatGroups.Group(s,f,role);if(!group.HasValue)continue;
   foreach(var m in group.Value.Weapons.Mounts){
    if(!m.Gun.PointDefense||m.Gun.Power<=0||!WeaponCadence.Ready(s,m))continue;
    int escort=m.Unit;
    if(Inoperative(s,m)||!ValidMark(s,f,-1,escort)||u.ReadHex(escort)!=hex||
       !CombatRange.Reaches(m.Gun.Range,LocalSpace.WorldDistanceSquared(at,LocalSpace.Unit(u,escort))))continue;
    var v=BatteryState(s,m);
    if(v[HotM]>=93||v[CellM]<12||now<v[NextM]||!IssueRound(s,m,true))continue;
    v[CellM]-=12;v[HotM]+=11;
    v[NextM]=now+1+(int)(CycleNoise(s,m.Key,escort,584)%2);
    s.CombatControl.Reloads[m.Key]=v[NextM];
    strength=(int)Math.Min(int.MaxValue,(long)strength+m.Gun.Power);
    // Mark this as a defensive tracer. It cannot inflict hull damage.
    int attacker=q[Attacker];
    if(attacker>=0&&attacker<s.nextUnitID&&s.UnitGeneration(attacker)==q[AttackerGen]&&u.ReadFleetId(attacker)==q[Origin]&&u.Owner[attacker]==q[Gunner]){
     var guard=m with{Gun=m.Gun with{Category=1}};
     var mount=new[]{guard};
     var tracer=new CombatVisualEvent(CombatVisualKind.Salvo,now,hex,HullActor(s,escort),HullActor(s,attacker),
       DistanceSquared:LocalSpace.WorldDistanceSquared(LocalSpace.Unit(u,escort),LocalSpace.Unit(u,attacker)),
       KineticRatio:0,EnergyRatio:1000,Weapons:mount,MissileIntercepted:id+1){FireCounts=WeaponFireCounts.From(mount)};
     if(q[FlightType]!=0)tracer.HsPath=new[]{q[PX],q[PY]};
     s.CombatVisuals.Publish(tracer);
    }
    if(strength>=q[Payload])break;
   }
   if(strength>=q[Payload])break;
  }
  if(strength>0){
   q[Defended]=1;q[Missile]=0;
   // A defensive pass can destroy the carrier or only strip a fraction
   // of its warheads. Heavy torpedoes are armoured but easier to track.
   long load=Math.Max(1,q[Payload])*(q[Heavy]!=0?2L:1L);
   long percent=Math.Min(82,100L*strength/(strength+load));
   uint roll=unchecked((uint)(q[Born]*731+q[Attacker]*233+id*659+q[TravelLength]*103));
   roll^=roll>>16;roll=unchecked(roll*0x7feb352d);roll^=roll>>15;
   bool stopped=q[FlightType]!=0&&strength>=load/2&&roll%100<percent;
   q[Payload]=stopped?0:Math.Max(1,CombatProfiles.ApplyPointDefense(q[Payload],1000,
     q[FlightType]==0?strength:Math.Min(strength,Math.Max(1,q[Payload]/2))));
  }
 }
 public static void AdvanceFire(CombatSystem sys,GameState s){
  Signals(sys,s);
  var list=Incoming(s.CombatControl);int keep=0;
  for(int j=0;j<list.Count;j++){
   int[] q=list[j];
   if(q[FlightType]!=0){if(Trace(sys,s,q))list[keep++]=q;continue;}
   if(q[Missile]!=0&&q[DueTick]<=s.GameTick+1)Intercept(s,q);
   if(q[DueTick]<=s.GameTick)Land(sys,s,q);
   else list[keep++]=q;
  }
  if(keep<list.Count)list.RemoveRange(keep,list.Count-keep);
  ReviewBattles(sys,s);
 }
 static void WriteFire(CombatControlState c,BinaryWriter w){
  var list=Incoming(c);w.Write(list.Count);
  foreach(var q in list)foreach(int field in q)w.Write(field);
 }
 static void ReadFire(CombatControlState c,BinaryReader reader,GameState s,int version){
  int n=reader.ReadInt32();
  if(n<0||n>2000000)throw new InvalidDataException("Invalid rounds count");
  var list=Incoming(c);list.Clear();
  for(int i=0;i<n;i++){
   var q=new int[Width];for(int j=0;j<(version==-202603?13:version==-202606?Width:16);j++)q[j]=reader.ReadInt32();
   if(q[Victim]<0||q[Payload]<=0||q[Kind]<0||q[Kind]>2||q[Kind]==2&&q[Victim]>=s.nextBuildingID||q[UnitFleet]<-1)throw new InvalidDataException("Invalid incoming round");
   if(q[FlightType]<0||q[FlightType]>2||q[FlightType]>0&&(q[DueTick]-q[Born]<1||q[DueTick]-q[Born]>25||
     q[StepAt]<q[Born]||q[StepAt]>=q[DueTick]||q[StrikeRadius]<=0))throw new InvalidDataException("Invalid trajectory");
   list.Add(q);
  }
 }
}
