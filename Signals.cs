using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;

public static partial class Navy {
 // The native observer index reports a force by empire and system. An echo has
 // no actionable object ID. Only a classified return permits a live lookup.
 const int Receiver=204,Powered=205,NextSweep=206,PaidMode=207;
 const int Passive=0,Ping=1,Quiet=2,Noise=3,Chaff=4,Resolve=5;
 const int Certainty=0,Measured=1,FixAt=2,FixX=3,FixY=4,Acquired=5,
           Echo=6,OffsetX=7,OffsetY=8,Distorted=9,Retries=10,BlipAt=11;
 static readonly ConditionalWeakTable<CombatControlState,HashSet<long>> airwaves=new();
 static long TrackKey(int hex,short emitter,short observer)=>Key(ContactEntry,hex*512+emitter,observer);
 static int[] SignalRow(GameState s,long key,int length){
  var book=Galaxy(s.CombatControl);
  if(!book.TryGetValue(key,out var row)){
   row=new int[length];book.Add(key,row);airwaves.GetOrCreateValue(s.CombatControl).Add(key);
  }
  return row;
 }
 static void PublishSignals(GameState source,GameState target){
  var c=source.CombatControl;
  if(galaxies.TryGetValue(target.CombatControl,out var earlier))earlier.Clear();
  CopySurface(source,target);
  if(parties.TryGetValue(c,out var live))foreach(int hull in live){
   long id=Key(Breach,hull);Galaxy(target.CombatControl)[id]=(int[])Galaxy(c)[id].Clone();
  }
  if(!airwaves.TryGetValue(c,out var index)||index.Count==0)return;
  var book=Galaxy(c);var copy=Galaxy(target.CombatControl);
  foreach(long key in index)copy[key]=(int[])book[key].Clone();
 }
 static void CheckEcho(long key,int[] r,GameState s){
  if((int)key/512>=s.nextHexID||!EmpireIds.Valid((short)(key&511))||
    (key&511)==((key>>32)&65535)||r[Certainty]<0||r[Certainty]>100||r[Measured]<0||
    (uint)r[Acquired]>1||(uint)r[Echo]>1||r[FixAt]<0||r[FixAt]>r[Measured]+1)
   throw new InvalidDataException("Signal record");
 }
 public static bool SetReceiver(GameState s,short owner,int mode){
  if(!Eligible(s,owner)||(uint)mode>Resolve)return false;
  var x=Cabinet(s,owner);
  x[Receiver]=mode;x[NextSweep]=s.GameTick+60;
  return true;
 }
 static int Emission(GameState s,short o){
  if(!Ledger((s.AiViewBase??s).CombatControl).TryGetValue(~o,out var x))return Passive;
  int mode=(int)x[Receiver];
  return mode==Quiet||mode==x[PaidMode]&&s.GameTick<x[Powered]?mode:Passive;
 }
 static void OperateArray(GameState s,short o){
  if(!Eligible(s,o))return;
  var x=Cabinet(s,o);var p=s.Players[o];int now=s.GameTick;
  if(p.IsAI&&now>=x[NextSweep]){
   int choice=Passive;bool contact=false;
   if(airwaves.TryGetValue(s.CombatControl,out var index)){
    foreach(long key in index){
     if(key>>48!=ContactEntry||((key>>32)&65535)!=o)continue;
     var r=Galaxy(s.CombatControl)[key];if(now-r[Measured]>30)continue;
     if(r[Echo]!=0||r[Distorted]!=0){choice=Resolve;break;}
     if(r[Acquired]==0&&r[FixAt]>0)choice=Ping;
     if(r[Acquired]!=0)contact=true;
    }
   }
   if(choice==Passive&&contact)choice=PreferenceOf(s,o) switch{1=>Resolve,2=>Quiet,3=>Ping,_=>(o+now/60)%6};
   SetReceiver(s,o,p.Energy<12?Passive:choice);
   if(!contact&&choice==Passive)x[NextSweep]=now+12;
  }
  int mode=(int)x[Receiver];
  if(mode==Passive||mode==Quiet||Emission(s,o)==mode)return;
  int cost=mode==Noise?6:mode==Chaff?4:3;
  if(p.Energy<cost)return;
  p.Energy-=cost;s.Players[o]=p;x[PaidMode]=mode;x[Powered]=now+60;
 }
 public static bool Traceable(GameState s,short observer,short emitter,int hex){
  s=s.AiViewBase??s;
  if(observer==emitter||observer<0||emitter<0||hex<0)return true;
  if(galaxies.TryGetValue(s.CombatControl,out var book)){
   if(book.TryGetValue(Key(Interference,hex,observer),out var black)&&black[0]==emitter&&black[1]>s.GameTick)return false;
   if(book.TryGetValue(TrackKey(hex,emitter,observer),out var r)&&s.GameTick-r[Measured]<=4)return r[Acquired]!=0;
  }
  // Distant passive networks cannot resolve a force under emissions control.
  return Emission(s,emitter)!=Quiet||Emission(s,observer)==Ping;
 }
 public static bool FleetTrack(GameState s,short observer,int f){
  if((uint)f>=(uint)s.nextFleetId)return false;
  short o=s.fleetStore.ReadFleetOwner(f);
  return o==observer||observer<0||o<0||Traceable(s,observer,o,s.fleetStore.ReadFleetHex(f))&&!StealthRules.FleetStealthed(s,f);
 }
 internal static bool OnScope(bool seen,GameState s,short observer,int id)=>seen&&Traceable(s,observer,s.unitStore.Owner[id],s.unitStore.ReadHex(id));
 internal static bool AiScope(bool seen,GameState s,short observer,int f)=>seen&&FleetTrack(s,observer,f);
 internal static bool FocusScope(bool legal,GameState s,int f,int t)=>legal&&FleetTrack(s,s.fleetStore.ReadFleetOwner(f),t);
 internal static bool OrderScope(bool legal,GameState s,int f,int kind,int t){
  if(!legal||kind!=3&&kind!=4)return legal;
  short o=s.fleetStore.ReadFleetOwner(f);
  if(t>=0)return FleetTrack(s,o,t);
  var side=CombatRange.FleetSide(s,f);if(side==null)return false;
  foreach(var enemy in side.Enemies)foreach(int id in enemy.Fleets)
   if(FleetBattleOrders.Alive(s,id)&&s.fleetStore.ReadFleetHex(f)==s.fleetStore.ReadFleetHex(id)&&FleetTrack(s,o,id))return true;
  return false;
 }
 internal static long FlankDistance(long range,GameState s,short owner,int target)=>range<0||!FleetTrack(s,owner,target)?-1:range;
 internal static FleetBattleOrder HeldScope(FleetBattleOrder order,GameState s,int f)=>
  FleetBattleOrders.IsFlank(order.Kind)&&!FleetTrack(s,s.fleetStore.ReadFleetOwner(f),order.Target)?default:order;
 internal static int NavigateScope(int target,GameState s,Command cmd){
  if(!FleetTrack(s,cmd.Owner,target)||!s.FleetMembers.TryGetValue(target,out var members))return -1;
  foreach(int id in members)if(StrategicSensors.UnitVisible(s,cmd.Owner,id))return target;
  return -1;
 }
 static bool Locked(GameState s,short o,TargetRef t){
  if(t.IsFleet)return FleetTrack(s,o,t.Id);
  if(!t.IsUnit)return true;
  return OnScope(true,s,o,t.Id)&&!StealthRules.UnitStealthed(s,t.Id);
 }
 internal static bool StanceScope(bool legal,GameState s,int f,TargetRef t)=>legal&&Locked(s,s.fleetStore.ReadFleetOwner(f),t);
 internal static bool AimScope(bool legal,GameState s,CombatSide side,TargetRef t)=>legal&&Locked(s,side.Owner,t);
 internal static void CullQueue(GameState s,CombatSide side){
  for(int j=side.TargetQueue.Count-1;j>=0;j--)if(!Locked(s,side.Owner,side.TargetQueue[j]))side.TargetQueue.RemoveAt(j);
  side.TargetHead=0;
 }
 // Measure from a real receiver to a real emitter. A distant surveyor or
 // freighter in the same system must not drag a close contact out of range.
 static bool ReceiverPoint(GameState s,int hex,CombatSide side,int index,bool source,out LocalPoint at,out int mass){
  at=default;mass=0;
  if(index<side.Fleets.Count){
   int f=side.Fleets[index];
   if(s.fleetStore.ReadFleetHex(f)!=hex||s.fleetStore.ReadShipCount(f)<=0||!source&&StealthRules.FleetStealthed(s,f))return false;
   at=LocalSpace.Fleet(s.fleetStore,f);mass=s.fleetStore.ReadShipCount(f);return true;
  }
  int j=index-side.Fleets.Count;
  if(j==side.SoloUnits.Count)return source&&side.Buildings.Count>0;
  int id=side.SoloUnits[j];
  if(s.unitStore.ReadHex(id)!=hex||s.unitStore.ReadCurrentHealth(id)<=0||!source&&StealthRules.UnitStealthed(s,id))return false;
  at=LocalSpace.Unit(s.unitStore,id);mass=1;return true;
 }
 static bool SignalBearing(GameState s,int hex,CombatSide side,CombatSide other,out LocalPoint to,out int range,out int mass){
  int nearest=int.MaxValue;to=default;mass=0;range=0;
  for(int j=0;j<other.Fleets.Count+other.SoloUnits.Count;j++){
   if(!ReceiverPoint(s,hex,other,j,false,out var contact,out int strength))continue;
   for(int i=0;i<=side.Fleets.Count+side.SoloUnits.Count;i++){
    if(!ReceiverPoint(s,hex,side,i,true,out var origin,out _))continue;
    int distance=(int)(Len(origin.X-contact.X,origin.Y-contact.Y)/U);
    int attenuation=distance-Math.Min(24,strength);
    if(attenuation>=nearest)continue;
    nearest=attenuation;mass=strength;range=distance;to=contact;
   }
  }
  return mass!=0;
 }
 // A destroyer can mount a supplementary array in place of gun six.
 // It improves discrimination, never supplies a target or defeats stealth.
 static bool ScoutArray(GameState s,CombatSide side){
  foreach(int f in side.Fleets)if(s.FleetMembers.TryGetValue(f,out var members))
   foreach(int id in members)if(WorkingArray(s,id))return true;
  foreach(int id in side.SoloUnits)if(WorkingArray(s,id))return true;
  return false;
 }
 public static bool WorkingArray(GameState s,int id){
  var u=s.unitStore;
  return (uint)id<(uint)s.nextUnitID&&u.ReadType(id)==3&&u.ReadCurrentHealth(id)>0&&
    u.WeaponSlots[0][id]>=0&&u.WeaponSlots[5][id]<0&&Impair(s,id,SensorFault)<500;
 }
 static bool Sweep(GameState s,int hex,CombatSide side,CombatSide other){
  short o=side.Owner,foe=other.Owner;
  if(!EmpireIds.Valid(o)||!EmpireIds.Valid(foe)||o==foe)return false;
  long key=TrackKey(hex,foe,o);var r=SignalRow(s,key,12);
  int now=s.GameTick;bool previous=r[Acquired]!=0;bool initial=now==0||r[Measured]==0&&r[FixAt]==0&&r[BlipAt]==0&&r[Retries]==0;
  int mode=Emission(s,o),send=Emission(s,foe);
  bool live=SignalBearing(s,hex,side,other,out var to,out int range,out int mass);
  bool noise=send==Noise,ghost=send==Chaff&&mode!=Resolve&&range>10;
  int signature=Math.Min(mass,24)+(send==Ping?36:send==Quiet?-70:0);
  // Ordinary engine and fire-control emissions propagate much farther than
  // the close passive silhouette of a ship under emission control.
  int attenuation=send==Quiet||noise&&mode!=Resolve||ghost?range:(range+7)/8;
  int quality=112+signature-attenuation+(mode==Ping?90:mode==Resolve?35:mode==Quiet?-14:0);
  if(noise)quality-=mode==Resolve?12:108;
  if(live&&!ghost&&quality<100){
   quality+=ListeningPost(s,o,foe,hex);
   if(quality<65&&quality>=27&&ScoutArray(s,side))quality+=18;
  }
  if(ghost)quality-=85;
  if(send==Ping&&live&&mass>0)quality=Math.Max(70,quality);
  if(!live||mass==0)quality=0;
  if(live&&mass>0&&range<=8)quality=100;
  if(Galaxy(s.CombatControl).TryGetValue(Key(Interference,hex,o),out var black)&&black[0]==foe&&black[1]>now)quality=0;
  if(quality<45&&Eligible(s,o)&&s.Players[o].IsAI&&(previous||noise||ghost)){
   var x=Cabinet(s,o);x[NextSweep]=Math.Min(x[NextSweep],now+6);
  }
  r[Measured]=now;r[Certainty]=Math.Clamp(quality,0,100);r[Distorted]=noise&&live?1:0;
  r[Echo]=ghost&&live&&mass>0?1:0;
  if(r[Echo]!=0){
   r[OffsetX]=(int)(to.X/U)+((hex+now/12)%2==0?24:-24);r[OffsetY]=(int)(to.Y/U)+17;
   r[BlipAt]=now+1;
  }
  if(quality<45||!previous&&quality<65){r[Acquired]=0;r[Retries]=0;}
  else if(quality>=65&&(previous||initial||++r[Retries]>=3)){
   r[Acquired]=1;r[FixX]=(int)(to.X/U);r[FixY]=(int)(to.Y/U);r[FixAt]=now+1;r[Retries]=0;
  }
  return previous!=(r[Acquired]!=0);
 }
 static void Signals(CombatSystem sys,GameState s){
  int now=s.GameTick;
  if(now%60==0&&airwaves.TryGetValue(s.CombatControl,out var index)){
   var book=Galaxy(s.CombatControl);List<long> drop=null;
   foreach(long key in index)if((key>>48==Interference?book[key][1]:book[key][Measured]+360)<now)(drop??=new List<long>()).Add(key);
   if(drop!=null)foreach(long key in drop){book.Remove(key);index.Remove(key);}
  }
  if(s.Engagements.Count==0)return;
  foreach(var b in s.Engagements.Values)foreach(var side in b.Sides)OperateArray(s,side.Owner);
  foreach(var b in s.Engagements.Values)foreach(var side in b.Sides){
   bool changed=false;
   foreach(var enemy in side.Enemies)changed|=Sweep(s,b.HexId,side,enemy);
   if(changed||now%5==0)sys.BuildTargetQueue(s,side);
   else CullQueue(s,side);
   foreach(int f in side.Fleets){
    int target=s.fleetStore.ReadFleetTarget(f);
    if(target>=0&&!FleetTrack(s,side.Owner,target))s.fleetStore.FleetTarget[f]=-1;
   }
  }
 }
 public static string ScopeReport(GameState s,short o){
  string result="Sensors   /   "+(Cabinet(s,o)[Receiver] switch{1=>"Active",2=>"Silent",3=>"Jam",4=>"Decoys",5=>"Filter",_=>"Passive"});
  int[] r=null;long latest=0;
  foreach(var entry in Galaxy(s.CombatControl)){
   long key=entry.Key;if(key>>48!=ContactEntry||((key>>32)&65535)!=o)continue;
   var q=entry.Value;int date=Math.Max(q[BlipAt],q[FixAt]);
   if(date<=0||s.GameTick-date>=360)continue;
   if(r==null||date>Math.Max(r[BlipAt],r[FixAt])||date==Math.Max(r[BlipAt],r[FixAt])&&key<latest){r=q;latest=key;}
  }
  if(r==null)return result+"   /   No fix";
  bool echo=r[BlipAt]>r[FixAt],active=s.GameTick-r[Measured]<=4;
  int age=s.GameTick+1-(echo?r[BlipAt]:r[FixAt]);
  return result+"   /   System "+((int)latest/512)+"   "+(echo?"Unconfirmed":active&&r[Acquired]!=0?"Track":"Last fix")+
    " ("+r[echo?OffsetX:FixX]+", "+r[echo?OffsetY:FixY]+")   "+age+" ticks   "+(active?r[Certainty]:0)+"%";
 }
 // An unreported garrison uses a common planning reserve. A survey of the
 // system by itself cannot disclose troop strength or fortification tiers.
 internal static int ExpectedGuard(AiContext ctx,int planet){
  int men=GroundEstimate(ctx.State,ctx.Pid,planet,2);
  return men<0?36:men;
 }
 internal static int ExpectedMilitia(PlanetStore ps,int planet,AiContext ctx){
  if(OccupationRules.PlanetController(ctx.State,planet)==ctx.Pid)return InvasionSystem.Militia(ps,planet);
  int population=GroundEstimate(ctx.State,ctx.Pid,planet,5);
  return population<0?14:(int)Math.Min(int.MaxValue,(long)population*100/8+2);
 }
 internal static int ExpectedWall(PlanetStore ps,int planet,AiContext ctx){
  if(OccupationRules.PlanetController(ctx.State,planet)==ctx.Pid)return InvasionSystem.DefenseBonusPermille(ps,planet);
  return GroundEstimate(ctx.State,ctx.Pid,planet,1)>0?250:100;
 }
 // Use the native dated observations. A survey grants geography, never a
 // live troop count or permission to follow another side's freight routes.
 public static int GroundEstimate(GameState s,short viewer,int p,int field){
  if(p<0||p>=s.nextPlanetId||!Eligible(s,viewer))return -1;
  int hex=s.planetStore.HexIndex[p];
  if(OccupationRules.PlanetController(s,p)==viewer)return field switch{2=>s.planetStore.ReadGarrisonTroops(p),3=>0,0 or 1=>1,_=>-1};
  if(field==0&&s.planetStore.Owner[p]==viewer)return 1;
  if(field!=0&&FieldCopy(s,viewer,p) is int[] copy)
   return field switch{1=>copy[PlantsSeen]>0?1:0,2=>copy[MenSeen],3=>s.GameTick-copy[SeenTick],5=>copy[PeopleSeen],_=>-1};
  int seen;PlanetIntel[] reports;
  if(s.StrategicIntelligence?.Empires!=null&&s.StrategicIntelligence.Empires.TryGetValue(viewer,out var intel)){
   if(field==0)return intel.Surveys.Contains(hex)?1:-1;
   if(!((IReadOnlyDictionary<int,SystemObservation>)intel.Systems).TryGetValue(hex,out var report))return -1;
   seen=report.DetailsSeenAt;reports=report.Planets;
  }else{
   // Territory snapshots strip the simulation's observation store. Read only
   // the viewer's published report and fail closed if that too is absent.
   var view=s.StrategicIntelViews==null?null:StrategicIntelView.Read(s,viewer)?.FindSystem(hex);
   if(field==0)return view?.Map?.Surveyed==true?1:-1;
   if(view?.Report==null)return -1;
   seen=view.Report.DetailsSeenAt;reports=view.Report.Planets;
  }
  if(reports==null||seen<0||seen>s.GameTick||s.GameTick-seen>120)return -1;
  foreach(var planet in reports)if(planet!=null&&planet.Id==p){
   if(field==1)return planet.Facilities==null?-1:1;
   if(field==2)return planet.Garrison;
   if(field==5)return planet.Population;
   if(field==3&&planet.Garrison>=0)return s.GameTick-seen;
  }
  return -1;
 }
}
