using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // Localised equipment damage is additional state, not additional hull damage.
 // Only the native solver's penetrating hull share enters this ledger.
 const int DriveFault=1,JetsFault=2,GunFault=3,PowerFault=4,SensorFault=5,
   BridgeFault=6,FieldFault=7,LastZone=8,LastPierce=9,Outage=10,
   LostSlot=11,HitCount=12,DamageFields=13;
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,int[]>> failures=new();
 public static Dictionary<int,int[]> Casualties(CombatControlState control)=>failures.GetOrCreateValue(control);
 static int[] Faults(GameState s,int id){
  if(id<0||id>=s.nextUnitID||!failures.TryGetValue(s.CombatControl,out var all)||
     !all.TryGetValue(id,out var row)||row[0]!=s.UnitGeneration(id)||s.unitStore.ReadCurrentHealth(id)<=0)return null;
  return row;
 }
 static int Impair(GameState s,int id,int which)=>Faults(s,id)?[which]??0;
 static bool Blackout(int[] row,int now)=>row!=null&&row[Outage]>now;
 static int Zone(double angle){
  double c=Math.Cos(angle);return c>.62?0:c<-.62?2:Math.Sin(angle)>0?1:3;
 }
 // Centre of the incoming arc in ship coordinates. An in-flight shot keeps
 // its final velocity even if the ship that fired it has since disappeared.
 static int Face(GameState s,int id,uint seed){
  if(!solutions.TryGetValue(s,out var a)||a[0]==0)return (int)(seed&3);
  long dx=-a[4],dy=-a[5];
  if(dx==0&&dy==0&&a[1]>=0&&a[1]<s.nextUnitID){
   var to=LocalSpace.Unit(s.unitStore,id);var from=LocalSpace.Unit(s.unitStore,a[1]);
   dx=from.X-to.X;dy=from.Y-to.Y;
  }
  if(dx==0&&dy==0)return (int)(seed&3);
  double bow=0;int f=s.unitStore.ReadFleetId(id);
  if(World(s.CombatControl).TryGetValue(id,out var p)&&p.Length==PilotSize&&p[0]==s.UnitGeneration(id)&&
    p[2]>=s.CurrentTick-1&&p[Issued]>0)bow=Direction(p);
  else if(f>=0&&FlightOf(s,f,id,out var flight,out _)&&(flight.AxisX!=0||flight.AxisY!=0))
    bow=Math.Atan2(-flight.AxisY,-flight.AxisX);
  else if(f>=0)bow=StandbyHeading(s,f);
  return Zone(Math.Atan2(dy,dx)-bow);
 }
 static int HitPart(int zone,int pick){
  if(zone==2)return pick<53?DriveFault:pick<83?JetsFault:PowerFault;
  if(zone==0)return pick<40?SensorFault:pick<70?BridgeFault:GunFault;
  return pick<42?GunFault:pick<66?FieldFault:pick<86?PowerFault:JetsFault;
 }
 static void BreakMount(GameState s,int id,int zone,int[] row){
  if(row[LostSlot]>0)return;
  int f=s.unitStore.ReadFleetId(id);if(f<0)return;
  int best=-1,weight=-1;
  foreach(var m in CombatRange.FleetProfile(s,f).Mounts){
   if(m.Unit!=id||m.Gun.Power<=0)continue;
   int slot=m.Key&15;
   int score=(slot==(zone==3?2:zone)?16:0)+m.Gun.Size*2+(m.Gun.PointDefense?0:1);
   if(score>weight){weight=score;best=slot;}
  }
  if(best>=0)row[LostSlot]=best+1;
 }
 public static int Wound(int damage,GameState s,int id){
  var u=s.unitStore;
  if(damage<=0||id<0||id>=s.nextUnitID||u.ReadCurrentHealth(id)<=0||u.ReadType(id)<2||u.ReadType(id)>5)return damage;
  int hp=u.ReadCurrentHealth(id),full=Math.Max(1,u.ReadMaxHealth(id));
  var row=Faults(s,id);
  if(row==null){row=new int[DamageFields];row[0]=s.UnitGeneration(id);Casualties(s.CombatControl)[id]=row;}
  uint seed=CycleNoise(s,id,id,unchecked((uint)(++row[HitCount]*2654435761L)));
  int zone=Face(s,id,seed),part=HitPart(zone,(int)((seed>>6)%100));
  int bite=(int)Math.Clamp((long)Math.Min(hp,damage)*3200/full,1,1000);
  int nearby=zone==2?DriveFault:zone==0?SensorFault:FieldFault;
  if(part==nearby)nearby=zone==2?JetsFault:zone==0?BridgeFault:PowerFault;
  if(part==BridgeFault&&bite>=400&&row[BridgeFault]<950&&row[BridgeFault]+bite>=950){
   EndCommand(s,CaptainPost,id,1,-1);
   int fleet=u.ReadFleetId(id);
   if(fleet>=0&&CombatNavigation.CanManeuver(s,fleet,out int lead)&&lead==id)
    EndCommand(s,FleetPost,fleet,1,-1);
  }
  CrewHit(s,id,damage,full);
  int previous=row[DriveFault];
  row[part]=Math.Min(1000,row[part]+bite);
  row[nearby]=Math.Min(1000,row[nearby]+bite/4);
  row[LastZone]=zone;row[LastPierce]=s.GameTick;
  if(row[GunFault]>=450)BreakMount(s,id,zone,row);
  if(previous<800&&row[DriveFault]>=800){
   row[Outage]=s.GameTick+8+(int)(seed%6);
  }
  return damage;
 }
 public static int DirectWound(int remaining,GameState s,TargetRef target){
  if(target.IsUnit&&(uint)target.Id<(uint)s.nextUnitID)Wound(s.unitStore.ReadCurrentHealth(target.Id)-remaining,s,target.Id);
  return remaining;
 }
 public static int Recharge(int normal,GameState s,int id){
  int loss=Impair(s,id,FieldFault);
  return normal*(1000-loss*9/10)/1000;
 }
 public static void Rebuild(GameState s,int id,int restored){
  if(restored<=0)return;
  YardWear(s,id,restored);
  var r=Faults(s,id);if(r==null)return;
  int left=Math.Max(0,s.unitStore.ReadMaxHealth(id)-s.unitStore.ReadCurrentHealth(id));
  if(left==0){Casualties(s.CombatControl).Remove(id);return;}
  for(int j=1;j<=7;j++)r[j]=(int)(r[j]*(long)left/(left+restored));
  if(r[GunFault]<450)r[LostSlot]=0;
  if(r[DriveFault]<800)r[Outage]=0;
 }
 static bool Inoperative(GameState s,WeaponMount m){
  var r=Faults(s,m.Unit);if(r==null)return false;
  // Keep an emergency single-shot circuit, even on a one-gun hull.
  if(r[LostSlot]==(m.Key&15)+1&&r[GunFault]>=450&&
      (s.GameTick-r[LastPierce]<16||(s.GameTick+m.Unit)%40>=9))return true;
  return r[PowerFault]>=700&&(s.GameTick+m.Unit)%12<3&&!m.Gun.PointDefense;
 }
 static int TurnOutput(GameState s,int id,int turn)=>Math.Max(8,turn*(1000-Impair(s,id,JetsFault)*7/10)/1000);
 static int DriveOutput(GameState s,int id){
  var r=Faults(s,id);if(r==null)return ReadinessSpeed(s,id,1000);
  if(Blackout(r,s.GameTick))return 0;
  int output=1000-r[DriveFault]*64/100-r[PowerFault]/6;
  if(r[DriveFault]>=500&&(s.GameTick+id)%11<2)output/=2;
  return ReadinessSpeed(s,id,Math.Max(115,output));
 }
 static int FaultWord(GameState s,int id){
  var r=Faults(s,id);if(r==null)return 0;
  int value=0;
  for(int k=1;k<=7;k++)value|=Math.Clamp((r[k]+66)/67,0,15)<<((k-1)*4);
  return value|(r[LastZone]<<28)|(Blackout(r,s.GameTick)?1<<30:0);
 }
 static void SaveLosses(CombatControlState c,BinaryWriter w){
  var d=Casualties(c);var keys=new List<int>(d.Keys);keys.Sort();w.Write(keys.Count);
  foreach(int id in keys){w.Write(id);foreach(int v in d[id])w.Write(v);}
 }
 static void LoadLosses(CombatControlState c,BinaryReader r,GameState s){
  var d=Casualties(c);d.Clear();int n=r.ReadInt32();
  if(n<0||n>s.nextUnitID)throw new InvalidDataException("HS component count");
  for(int i=0;i<n;i++){
   int id=r.ReadInt32();var row=new int[DamageFields];
   for(int j=0;j<row.Length;j++)row[j]=r.ReadInt32();
   if(id<0||id>=s.nextUnitID||row[LastZone]<0||row[LastZone]>3||row[LostSlot]<0||row[LostSlot]>9)throw new InvalidDataException("HS hull identity");
   for(int j=1;j<=7;j++)if((uint)row[j]>1000)throw new InvalidDataException("HS component condition");
   d.Add(id,row);
  }
 }
}
