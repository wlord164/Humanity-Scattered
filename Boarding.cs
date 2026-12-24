using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Core.ChronosUtilities;
using Core.Fleet;
using Chronos.Simulation.Narrative;
using Core.Simulation;

public static partial class Navy {
 // The first six fields use the personnel transfer layout. A boarding
 // section is deducted from the attacking complement on launch.
 const int Breach=18,Defence=19,BreachSize=22;
 const int RaidShip=7,RaidGeneration=8,Room=9,AdvanceAt=10,BreachRoute=11,
  Objective=12,EntryHex=13,Occupied=14,EntryTime=15,Resistance=16,Watch=17,
  FailedPush=18,AttackQuality=19,MarineLoss=20,WatchLoss=21;
 const int BoardPlan=208,GuardPlan=209,PrizeCount=210,ShipsYielded=211,Scuttled=212,
  DeckOffset=213,BoardResult=225,LastBoard=226,BoardTick=227,Repulsed=228;
 static readonly ConditionalWeakTable<CombatControlState,SortedSet<int>> parties=new();
 internal static string BoardingBlock(string reason,GameState s,int id,int p)=>reason??(Raiders(s,id)!=null?"Repel the boarding party before landing.":BeachBlock(s,id,p));
 internal static bool SafeToTransfer(bool valid,GameState s,int id)=>valid&&Raiders(s,id)==null;
 internal static void PrepareScuttle(FleetSystem fleets,int id){
  var s=fleets._state;
  // The normal scrap command refunds a hull. Retire its people with the
  // same rules as a fleet disband. Scuttling under attack remains a loss.
  if(Raiders(s,id)!=null){s.unitStore.HullPaid[id]=false;return;}
  int f=s.unitStore.ReadFleetId(id);
  if(f>=0?CombatIntel.FleetInCombat(s,f):s.Engagements.ContainsKey(s.unitStore.ReadHex(id)))return;
  Demobilize(id,s);
 }
 public static int[] Raiders(GameState s,int id)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Breach,id));
 static void ValidateRaid(int id,int[] a,GameState s){
  if((uint)id>=(uint)s.nextUnitID||a[Objective]!=id||!EmpireIds.Valid(a[1])||!EmpireIds.Valid(a[2])||a[1]==a[2]||
    a[OnWatch]<1||a[OnWatch]>240||a[Skilled]<0||a[Skilled]>a[OnWatch]||a[SeaTime]<0||a[SeaTime]>100*a[OnWatch]||
    a[Room]<1||a[Room]>7||a[BreachRoute]<1||a[BreachRoute]>3||(uint)a[Watch]>3||a[AdvanceAt]<a[EntryTime]||
    a[RaidShip]==id||(uint)a[RaidShip]>=(uint)s.nextUnitID)throw new InvalidDataException("Invalid boarding section");
 }
 static bool LiveHull(GameState s,int id,int generation,short owner)=>
  (uint)id<(uint)s.nextUnitID&&s.UnitGeneration(id)==generation&&s.unitStore.Owner[id]==owner&&
  s.unitStore.ReadCurrentHealth(id)>0&&ServiceType(s.unitStore.ReadType(id));
 static bool OpenHull(GameState s,int id){
  var u=s.unitStore;
  return u.ReadJumpRemainingTicks(id)==0&&u.ReadShieldDamage(id)>=u.ReadShield(id)&&
   (u.ReadCurrentHealth(id)*5L<=u.ReadMaxHealth(id)*3L||Impair(s,id,DriveFault)>=650||Impair(s,id,BridgeFault)>=700);
 }
 static int EntryRoom(int route)=>route==1?DriveFault:route==2?GunFault:SensorFault;
 static int Passage(int from,int route)=>from switch{
  DriveFault=>JetsFault,JetsFault=>PowerFault,GunFault=>PowerFault,PowerFault=>BridgeFault,
  SensorFault=>FieldFault,FieldFault=>BridgeFault,_=>0};
 static string Compartment(int room)=>room switch{
  DriveFault=>"Drives",JetsFault=>"Jets",PowerFault=>"Reactor",GunFault=>"Guns",
  SensorFault=>"Sensors",FieldFault=>"Shields",BridgeFault=>"Bridge",_=>"Clear"};
 static void BoardNotice(GameState s,short e,int id,int code){
  if(!s.Players.ContainsKey(e))return;
  var x=Cabinet(s,e);x[BoardResult]=code;x[LastBoard]=id;x[BoardTick]=s.GameTick;
 }
 static string BoardMessage(long[] x)=>x[BoardResult] switch{
  1=>"Marines away",2=>"Boarders aboard",3=>"Boarding stopped",4=>"Prize secured",
  5=>"Ship surrendered",6=>"Hull scuttled",7=>"Boarders lost",8=>"Assault withdrawn",_=>"No boarding action"};
 public static bool RulesOfEntry(GameState s,short o,int route,int guard){
  if(!Eligible(s,o)||(uint)route>3||(uint)guard>1)return false;
  var x=Cabinet(s,o);x[BoardPlan]=route;x[GuardPlan]=guard;return true;
 }
 public static bool DefendDeck(GameState s,short o,int id,int gen,int order){
  var a=Raiders(s,id);
  if(a==null||a[0]!=gen||a[2]!=o||!LiveHull(s,id,gen,o)||(uint)order>3||a[Watch]>=2)return false;
  // Yield and scuttle are final. A cut bridge cannot remotely arm the charges.
  if(order==3&&(a[Room]==BridgeFault||Impair(s,id,BridgeFault)>=900))return false;
  a[Watch]=order;return true;
 }
 public static string PutAboard(GameState s,short o,int source,int gen,int target,int expected,int route){
  var u=s.unitStore;
  if(!Eligible(s,o)||!LiveHull(s,source,gen,o)||(uint)target>=(uint)s.nextUnitID||route<1||route>3)return "Invalid launch";
  short enemy=u.Owner[target];int f=u.ReadFleetId(target);
  if(o==enemy||!Eligible(s,enemy)||!LiveHull(s,target,expected,enemy)||f<0||u.ReadFleetId(source)<0||
   !AiHelpers.IsAtWar(s,o,enemy))return "No hostile hull";
  if(Raiders(s,target)!=null||Raiders(s,source)!=null||FleetLeases.LeasedUnit(s,target)||FleetLeases.LeasedUnit(s,source)||
     UnitRefitSystem.IsRefitQueued(s,target)||!OpenHull(s,target)||u.ReadJumpRemainingTicks(source)>0)return "Access denied";
  int hex=u.ReadHex(source);
  if(hex<0||hex!=u.ReadHex(target)||!FleetTrack(s,o,f)||
     LocalSpace.WorldDistanceSquared(LocalSpace.Unit(u,source),LocalSpace.Unit(u,target))>144)return "No close contact";
  var d=Galaxy(s.CombatControl);
  if(d.TryGetValue(Key(Defence,source),out var clock)&&clock[0]==gen&&clock[1]>s.GameTick)return "Section recovering";
  var crew=MusterCrew(s,source,o);int men=Math.Min(crew[Complement]/3,crew[OnWatch]-crew[Complement]/2);
  if(men<4||s.Players[o].Energy<2||Impair(s,source,PowerFault)>=800)return "Need crew and launch power";
  var defenders=MusterCrew(s,target,enemy);var party=new int[BreachSize];
  party[0]=expected;party[1]=o;party[2]=enemy;party[6]=men;party[RaidShip]=source;party[RaidGeneration]=gen;
  party[Objective]=target;party[BreachRoute]=route;party[Room]=EntryRoom(route);party[AdvanceAt]=s.GameTick+6;
  party[EntryTime]=s.GameTick;party[EntryHex]=hex;party[Watch]=(int)Cabinet(s,enemy)[GuardPlan];
  party[AttackQuality]=CrewQuality(crew);party[Resistance]=CrewQuality(defenders);
  var p=s.Players[o];p.Energy-=2;s.Players[o]=p;
  MovePeople(crew,party,men);
  d.Add(Key(Breach,target),party);parties.GetOrCreateValue(s.CombatControl).Add(target);
  d[Key(Defence,source)]=new int[]{gen,s.GameTick+90};
  BoardNotice(s,o,target,1);BoardNotice(s,enemy,target,2);WarnDeck(s,enemy,target,party);
  return null;
 }
 // A live warning is pinned to both generation and entry tick. A stale
 // button can never scuttle a different ship that later reuses this slot.
 static void WarnDeck(GameState s,short owner,int id,int[] a){
  if(s.Players[owner].IsAI)return;
  var x=Cabinet(s,owner);
  if(x[233]>0&&s.Narratives.Instances.TryGetValue((int)x[233]-1,out var i)&&i.Active)return;
  x[229]=1;
  int story=NarrativeSystem.TryStart(s,"hs_breach",new EventContext(owner));
  x[229]=0;
  if(story>=0){x[230]=id;x[231]=a[0];x[232]=a[EntryTime];x[233]=story+1;}
 }
 static string IntruderReport(GameState s,long[] x){
  int id=(int)x[230];var a=Raiders(s,id);
  if(a==null||a[0]!=x[231]||a[EntryTime]!=x[232])return "Action closed. "+BoardMessage(x)+". File this notice.";
  return "Hull #"+id+"   /   "+a[OnWatch]+" intruders at "+Compartment(a[Room])+
   "\nAft     Drives → Jets → Reactor → Bridge"+
   "\nSide   Guns → Reactor → Bridge"+
   "\nBow   Sensors → Shields → Bridge"+
   "\nNext action at tick "+a[AdvanceAt]+". Sealing reduces gunnery. Surrender and scuttle are final.";
 }
 static void RemoveRaid(GameState s,int id){
  Galaxy(s.CombatControl).Remove(Key(Breach,id));
  if(parties.TryGetValue(s.CombatControl,out var ids))ids.Remove(id);
 }
 static void LostSection(GameState s,int id){
  var book=Galaxy(s.CombatControl);book.Remove(Key(Defence,id));VoidFit(s,id);
  var a=Raiders(s,id);if(a==null)return;
  Cabinet(s,(short)a[1])[PersonnelDead]+=a[OnWatch];
  BoardNotice(s,(short)a[1],id,7);RemoveRaid(s,id);
 }
 static void RecoverParty(GameState s,int[] a,int reason){
  int hull=a[Objective],source=a[RaidShip];short o=(short)a[1],guard=(short)a[2];
  var crew=CrewOf(s,source);
  if(crew!=null&&LiveHull(s,source,a[RaidGeneration],o)&&s.unitStore.ReadHex(source)==a[EntryHex])
   MovePeople(a,crew,Math.Min(crew[Complement]-crew[OnWatch],a[OnWatch]));
  Cabinet(s,o)[Prisoners]+=a[OnWatch];Cabinet(s,guard)[Repulsed]++;
  BoardNotice(s,o,hull,reason);BoardNotice(s,guard,hull,3);RemoveRaid(s,hull);
 }
 static void BreachDamage(GameState s,int id,int room,int damage){
  var r=Faults(s,id);
  if(r==null){r=new int[DamageFields];r[0]=s.UnitGeneration(id);Casualties(s.CombatControl)[id]=r;}
  r[room]=Math.Min(1000,r[room]+damage);r[LastPierce]=s.GameTick;
  if(room==PowerFault){r[FieldFault]=Math.Min(1000,r[FieldFault]+damage/3);r[Outage]=s.GameTick+4;}
  if(room==DriveFault)r[JetsFault]=Math.Min(1000,r[JetsFault]+damage/3);
 }
 static void SecurePrize(GameState s,FleetSystem fleets,int[] a){
  int id=a[Objective];short attacker=(short)a[1],guard=(short)a[2];
  string result=TakePrize(s,fleets,id,a[0],guard,attacker);
  if(result!=null){RecoverParty(s,a,8);return;}
  var watch=CrewOf(s,id);MovePeople(a,watch,Math.Min(watch[Complement]-watch[OnWatch],a[OnWatch]));
  if(a[OnWatch]>0){
   var x=Cabinet(s,attacker);x[HeldCrew]+=a[OnWatch];x[HeldSkill]+=a[Skilled];x[HeldYears]+=a[SeaTime];
  }
  Cabinet(s,attacker)[PrizeCount]++;Cabinet(s,guard)[ShipsYielded]++;
  BoardNotice(s,attacker,id,4);BoardNotice(s,guard,id,5);RemoveRaid(s,id);
  Staff(s,attacker,CaptainPost,id);Staff(s,attacker,FleetPost,s.unitStore.ReadFleetId(id));
 }
 static void ClearPrizeTargets(GameState s,int id,int f){
  var c=s.CombatControl;c.RemoveUnit(id);c.RemoveFlight(f);c.Formations.Remove(f);
  var remove=new List<int>();
  foreach(var pair in c.Targets)if(pair.Value.Kind==0&&pair.Value.Id==f||pair.Value.Kind!=0&&pair.Value.Id==id)remove.Add(pair.Key);
  foreach(int key in remove)c.Targets.Remove(key);
  remove.Clear();
  foreach(var item in c.Orders)if((FleetBattleOrders.IsFlank(item.Value.Kind)||item.Value.Kind==FleetBattleOrderKind.Protect)&&item.Value.Target==f)remove.Add(item.Key);
  foreach(int order in remove)c.Orders.Remove(order);
  foreach(int fleet in s.FleetMembers.Keys)if(s.fleetStore.ReadFleetTarget(fleet)==f)s.fleetStore.FleetTarget[fleet]=-1;
  foreach(var pair in World(c)){
   var row=pair.Value;if(pair.Key<0||row.Length!=PilotSize)continue;
   if(row[Mark]==id||row[Contact]==f){row[Contact]=row[Mark]=-1;row[LockEnd]=0;}
  }
 }
 static void FightDeck(GameState s,FleetSystem fleets,int[] a){
  int id=a[Objective];short o=(short)a[1],enemy=(short)a[2];
  if(!LiveHull(s,id,a[0],enemy)){LostSection(s,id);return;}
  if(!Eligible(s,o)||!AiHelpers.IsAtWar(s,o,enemy)){RecoverParty(s,a,8);return;}
  int room=a[Room],order=a[Watch];var crew=MusterCrew(s,id,enemy);
  if(s.Players[enemy].IsAI&&order==0){
   int odds=crew[OnWatch]*100/Math.Max(1,a[OnWatch]);
   order=odds>=45?1:room!=BridgeFault&&Impair(s,id,BridgeFault)<900&&s.unitStore.ReadTroopsCarried(id)==0&&
      PreferenceOf(s,enemy)==2?3:2;
   a[Watch]=order;
  }
  if(order==3){
   int f=s.unitStore.ReadFleetId(id);
   if(f>=0&&s.FleetMembers.TryGetValue(f,out var fleet)&&fleet.Count==1)ClearPrizeTargets(s,id,f);
   var history=Commission(s,id,enemy,s.unitStore.ReadType(id));history[9]=1;
   fleets.DestroyUnit(id);
   Cabinet(s,enemy)[Scuttled]++;BoardNotice(s,enemy,id,6);return;
  }
  if(order==2){SecurePrize(s,fleets,a);return;}
  int damage=Impair(s,id,room),security=crew[OnWatch]+Math.Min(48,s.unitStore.ReadTroopsCarried(id)/5);
  int guard=security*(50+CrewQuality(crew))*(order==1?2:1)/100;
  guard=guard*(1200-damage)/1200;
  int men=a[OnWatch],assault=men*(100+a[AttackQuality])/100;
  if(room==PowerFault&&a[BreachRoute]==2)assault+=men/2;
  if(room==BridgeFault)guard+=crew[OnWatch]/2;
  int dead=Math.Min(men,guard==0?0:Math.Max(1,guard/15));
  int killed=Math.Min(crew[OnWatch],Math.Max(1,assault/(order==1?9:6)));
  MovePeople(a,null,dead);MovePeople(crew,null,killed);
  a[MarineLoss]+=dead;a[WatchLoss]+=killed;
  Cabinet(s,o)[PersonnelDead]+=dead;Cabinet(s,enemy)[PersonnelDead]+=killed;
  if(a[OnWatch]==0||assault*2<guard||assault<guard&&++a[FailedPush]>=2){RecoverParty(s,a,3);return;}
  if(assault>=guard||crew[OnWatch]==0){
   a[FailedPush]=0;a[Occupied]|=1<<room;BreachDamage(s,id,room,room==PowerFault?450:250);
   if(room==BridgeFault||crew[OnWatch]==0){SecurePrize(s,fleets,a);return;}
   a[Room]=Passage(room,a[BreachRoute]);
  }
  a[AdvanceAt]=s.GameTick+4;
 }
 static void ChooseParty(GameState s,CombatSide side){
  short owner=side.Owner;if(!Eligible(s,owner))return;
  var x=Cabinet(s,owner);bool auto=s.Players[owner].IsAI;int path=(int)x[BoardPlan];
  if(!auto&&path==0)return;
  int source=-1,target=-1,score=0;
  foreach(int f in side.Fleets){
   if(!s.FleetMembers.TryGetValue(f,out var ships)||s.fleetStore.ReadIsRetreating(f))continue;
   foreach(int id in ships){
    int type=s.unitStore.ReadType(id);if(type<2||type>5||Raiders(s,id)!=null)continue;
    var d=Galaxy(s.CombatControl);
    if(d.TryGetValue(Key(Defence,id),out var clock)&&clock[0]==s.UnitGeneration(id)&&clock[1]>s.GameTick)continue;
    var crew=CrewOf(s,id);int strength=crew==null?Berths(type):2*crew[OnWatch]-crew[Complement];
    if(strength>score){score=strength;source=id;}
   }
  }
  if(source<0)return;
  var u=s.unitStore;var at=LocalSpace.Unit(u,source);int best=0;
  foreach(var hostile in side.Enemies)foreach(int f in hostile.Fleets){
   if(!FleetTrack(s,owner,f)||!s.FleetMembers.TryGetValue(f,out var ships))continue;
   foreach(int id in ships){
    if(!ServiceType(u.ReadType(id))||!OpenHull(s,id)||Raiders(s,id)!=null||
     LocalSpace.WorldDistanceSquared(at,LocalSpace.Unit(u,id))>144)continue;
    int value=Impair(s,id,BridgeFault)+100+u.ReadType(id);
    if(auto&&score<Berths(u.ReadType(id))/2)continue;
    if(value>best){best=value;target=id;}
   }
  }
  if(target<0)return;
  if(auto)path=Impair(s,target,SensorFault)>400?3:PreferenceOf(s,owner)==1?1:2;
  PutAboard(s,owner,source,s.UnitGeneration(source),target,s.UnitGeneration(target),path);
 }
 // Resolve title changes before the native combat index is rebuilt. Never
 // mutate the collection of participants during the gun or movement pass.
 internal static void Repel(CombatSystem system,GameState s,int tick){
  if(tick%2!=0)return;
  if(parties.TryGetValue(s.CombatControl,out var ids)&&ids.Count>0){
   foreach(int id in new List<int>(ids)){
    var a=Raiders(s,id);if(a==null||s.GameTick<a[AdvanceAt])continue;
    FightDeck(s,system._fleetSystem,a);
   }
  }
  if(tick%4!=0)return;
  foreach(var battle in s.Engagements.Values)foreach(var side in battle.Sides)ChooseParty(s,side);
 }
 static void DeckSummary(GameState s,short owner,int id,long[] x){
  Array.Clear(x,DeckOffset,12);
  if(!LiveHull(s,id,(int)x[130],owner))return;
  for(int room=1;room<=7;room++)x[DeckOffset+room]=Impair(s,id,room);
  var a=Raiders(s,id);if(a==null)return;
  x[DeckOffset]=a[Room];x[221]=a[OnWatch];x[222]=a[Occupied];x[223]=a[Watch];x[224]=a[AdvanceAt];
 }
 static string DeckRoom(long[] x,int room)=>((x[222]&(1<<room))!=0?"×":x[DeckOffset]==room?"!":"")+Compartment(room)+" "+(100-x[DeckOffset+room]/10)+"%";
 static string DeckReport(long[] x){
  string path=x[BoardPlan] switch{1=>"Aft",2=>"Guns",3=>"Forward",_=>"Hold"};
  return "Hull #"+x[134]+"   /   ! breach   × captured   /   "+BoardMessage(x)+" #"+x[LastBoard]+
   "\n"+DeckRoom(x,1)+" → "+DeckRoom(x,2)+" → "+DeckRoom(x,4)+" ← "+DeckRoom(x,3)+
   "\n"+DeckRoom(x,5)+" → "+DeckRoom(x,7)+" → "+DeckRoom(x,6)+" ← Reactor"+
   "\nMarines aboard "+x[221]+"   /   Route "+path+"   /   "+(x[GuardPlan]==1?"Sealed":"Patrol")+
   (x[DeckOffset]==0?"\nNext cycles assault route. Back toggles defence. Filter refreshes.":"\nNext seals. Back surrenders. Filter arms scuttle. Action at tick "+x[224]);
 }
}
