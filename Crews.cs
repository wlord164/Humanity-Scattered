using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // Ship complements exclude command staff and passengers. Carried troops,
 // garrisons and committed invaders stay in the native stores throughout.
 const int Survivor=17, Complement=2, OnWatch=3, Skilled=4, SeaTime=5,
  Wounded=6, Drill=7, Fraction=8, Reliefs=9, LastPaid=10, Taken=11,
  BridgeLoss=12, Recruited=13, WatchMonth=14, Autocrew=15;
 const int HeldCrew=192,HeldSkill=193,HeldYears=194,PersonnelDead=195,
  Prisoners=196,RescuedTroops=197,PodSerial=198,CrewPolicy=199,GroundLosses=200;
 static void ValidatePersonnel(Dictionary<long,int[]> book){
  foreach(var pair in book){
   var r=pair.Value;
   if(pair.Key>>48==Personnel&&(r[Complement]<=0||r[OnWatch]<0||r[OnWatch]>r[Complement]||r[Skilled]<0||r[Skilled]>r[OnWatch]||
      r[SeaTime]<0||r[SeaTime]>100L*r[OnWatch]||!EmpireIds.Valid(r[1])))
    throw new InvalidDataException("Invalid ship complement");
   if(pair.Key>>48==Survivor&&(r[3]<0||r[4]<0||r[4]>r[3]||r[5]<0||r[5]>100L*r[3]||r[6]<0||!EmpireIds.Valid(r[1])))
    throw new InvalidDataException("Invalid survivor count");
  }
 }
 static int Berths(int type)=>type switch{2=>18,3=>48,4=>144,5=>240,14=>24,_=>12};
 static int SpecialistCount(int size)=>(size+5)/6;
 static int Missing(int[] r)=>Math.Max(0,SpecialistCount(r[Complement])-r[Skilled]);
 public static int CrewQuality(int[] r)=>Math.Clamp(75*r[OnWatch]/r[Complement]+r[SeaTime]/(4*r[Complement])-20*Missing(r)/SpecialistCount(r[Complement]),0,100);
 public static int[] CrewOf(GameState s,int id){
  s=s.AiViewBase??s;
  if(id<0||id>=s.nextUnitID||!Galaxy(s.CombatControl).TryGetValue(Key(Personnel,id),out var r)||
     r[0]!=s.UnitGeneration(id)||r[1]!=s.unitStore.Owner[id])return null;
  return r;
 }
 static int[] MusterCrew(GameState s,int id,short owner,bool empty=false){
  var row=CrewOf(s,id);if(row!=null)return row;
  int n=Berths(s.unitStore.ReadType(id));
  row=new int[16];row[0]=s.UnitGeneration(id);row[1]=owner;row[Complement]=n;
  row[WatchMonth]=-1;row[LastPaid]=-1;
  if(!empty){row[OnWatch]=n;row[Skilled]=SpecialistCount(n);row[SeaTime]=n*20;}
  Galaxy(s.CombatControl)[Key(Personnel,id)]=row;
  return row;
 }
 static int CrewDelay(GameState s,int id){
  var a=CrewOf(s,id);
  if(a==null)return 0;
  if(parties.TryGetValue(s.CombatControl,out var ids)&&ids.Contains(id)&&Raiders(s,id)[Watch]==1)return 4;
  int quality=CrewQuality(a);
  return quality>=93?-1:quality>=70?0:quality>=45?1:3;
 }
 static int Share(int value,int count,int total)=>total>0?(int)((long)value*count/total):0;
 static void MovePeople(int[] a,int[] b,int n){
  int xp=Share(a[SeaTime],n,a[OnWatch]),sk=Share(a[Skilled],n,a[OnWatch]);
  a[OnWatch]-=n;a[Skilled]-=sk;a[SeaTime]-=xp;
  if(b!=null){b[OnWatch]+=n;b[Skilled]+=sk;b[SeaTime]+=xp;}
 }
 static bool CanExchange(GameState s,short o,int id){
  if(PostOwner(s,CaptainPost,id)!=o||s.unitStore.ReadJumpRemainingTicks(id)>0)return false;
  int fleet=s.unitStore.ReadFleetId(id);return fleet<0||!CombatIntel.FleetInCombat(s,fleet);
 }
 public static bool CrossDeck(GameState s,short o,int from,int to,int n){
  var a=CrewOf(s,from);var b=CrewOf(s,to);
  if(a==null||b==null||a==b||n<=0||n>b[Complement]-b[OnWatch]||a[OnWatch]-n<a[Complement]/2||
    !CanExchange(s,o,from)||!CanExchange(s,o,to)||InvasionRules.CarrierSystem(s,from)!=InvasionRules.CarrierSystem(s,to))return false;
  MovePeople(a,b,n);return true;
 }
 static void CrewHit(GameState s,int id,int damage,int maximum){
  short o=s.unitStore.Owner[id];if(!Eligible(s,o))return;
  var r=MusterCrew(s,id,o);
  long accumulated=r[Fraction]+(long)Math.Min(maximum,damage)*r[Complement]*500/maximum;
  int lost=Math.Min(r[OnWatch],(int)(accumulated/1000));r[Fraction]=(int)(accumulated%1000);
  if(lost==0)return;
  MovePeople(r,null,lost);r[Wounded]+=lost;Cabinet(s,o)[PersonnelDead]+=lost;
 }
 static void Abandon(GameState s,int id,short o){
  VoidFit(s,id);
  var r=CrewOf(s,id)??MusterCrew(s,id,o);
  var office=Cabinet(s,o);
  int embarked=s.unitStore.ReadTroopsCarried(id),live=r[OnWatch]/2;
  int seq=checked((int)++office[PodSerial]);var pod=new int[12];
  pod[0]=r[0];pod[1]=o;pod[2]=s.unitStore.ReadHex(id);
  MovePeople(r,pod,live);
  pod[6]=embarked/2;pod[7]=s.GameTick+180;pod[8]=id;
  office[PersonnelDead]+=r[OnWatch];office[GroundLosses]+=embarked-pod[6];
  if(live+pod[6]>0)Galaxy(s.CombatControl).Add(Key(Survivor,seq,o),pod);
  Galaxy(s.CombatControl).Remove(Key(Personnel,id));
 }
 static void CrewSeized(GameState s,int unit,short owner,short captor){
  VoidFit(s,unit);
  var r=CrewOf(s,unit)??MusterCrew(s,unit,owner);
  Cabinet(s,owner)[Prisoners]+=r[OnWatch]+s.unitStore.ReadTroopsCarried(unit);
  s.unitStore.TroopsCarried[unit]=0;
  Galaxy(s.CombatControl).Remove(Key(Personnel,unit));
 }
 static void StandPrizeWatch(GameState s,int id,short o){
  MusterCrew(s,id,o,true);var target=CrewOf(s,id);
  var sources=new List<int>(s.SoloUnitIds);sources.Sort();
  foreach(int source in sources){
   if(source!=id&&CrossDeck(s,o,source,id,Math.Max(1,target[Complement]/4)))return;
  }
 }
 public static bool Rescue(GameState s,short o,int ship){
  if(!Eligible(s,o)||!CanExchange(s,o,ship))return false;
  int here=InvasionRules.CarrierSystem(s,ship);
  long best=long.MaxValue;var book=Galaxy(s.CombatControl);
  foreach(var pair in book){
   if(pair.Key>>48!=Survivor)continue;
   var pod=pair.Value;
   if(pod[1]==o&&pod[2]==here&&pod[7]>s.GameTick&&pair.Key<best)best=pair.Key;
  }
  if(best==long.MaxValue)return false;
  var row=book[best];var cabinet=Cabinet(s,o);
  cabinet[HeldCrew]+=row[3];cabinet[HeldSkill]+=row[4];cabinet[HeldYears]+=row[5];cabinet[RescuedTroops]+=row[6];
  Commission(s,ship,o,s.unitStore.ReadType(ship))[18]++;
  cabinet[Recovered]++;book.Remove(best);return true;
 }
 public static int ReplaceCrew(GameState s,short o,int ship){
  if(!Eligible(s,o)||!CanExchange(s,o,ship))return 0;
  var empire=s.Players[o];var r=CrewOf(s,ship);
  if(r==null||InvasionRules.CarrierSystem(s,ship)!=empire.HomeHex||empire.HomeHex<0||s.hexStore.HexOwner[empire.HomeHex]!=o)return 0;
  int n=r[Complement]-r[OnWatch];var x=Cabinet(s,o);
  int veterans=(int)Math.Min(n,x[HeldCrew]);
  if(veterans>0){
   int xp=(int)(x[HeldYears]*veterans/x[HeldCrew]),sk=(int)(x[HeldSkill]*veterans/x[HeldCrew]);
   r[OnWatch]+=veterans;r[Skilled]+=sk;r[SeaTime]+=xp;
   x[HeldCrew]-=veterans;x[HeldSkill]-=sk;x[HeldYears]-=xp;
  }
  int fresh=Math.Max(0,Math.Min(n-veterans,Math.Min(empire.Food,empire.Energy)));
  empire.Food-=fresh;empire.Energy-=fresh;s.Players[o]=empire;
  r[OnWatch]+=fresh;r[Recruited]+=fresh;r[Reliefs]+=veterans;return veterans+fresh;
 }
 static void ReviewCrews(GameState s){
  var expired=new List<long>();var book=Galaxy(s.CombatControl);
  foreach(var pair in book){
   if(pair.Key>>48!=Survivor||pair.Value[7]>s.GameTick)continue;
   var x=Cabinet(s,(short)pair.Value[1]);x[PersonnelDead]+=pair.Value[3];x[GroundLosses]+=pair.Value[6];expired.Add(pair.Key);
  }
  foreach(long key in expired)book.Remove(key);
  foreach(short owner in s.Players.Keys){
   if(!Eligible(s,owner))continue;
   var nation=Cabinet(s,owner);int home=s.Players[owner].HomeWorldPlanetId;
   if(nation[RescuedTroops]<=0||home<0||OccupationRules.PlanetController(s,home)!=owner)continue;
   int room=InvasionSystem.GarrisonCap(s.planetStore,home)-s.planetStore.ReadGarrisonTroops(home);
   int ready=(int)Math.Min(Math.Max(0,room),Math.Min(nation[RescuedTroops],12));
   s.planetStore.GarrisonTroops[home]+=ready;nation[RescuedTroops]-=ready;nation[201]+=ready;
  }
  for(int id=0;id<s.nextUnitID;id++){
   short owner=PostOwner(s,CaptainPost,id);if(!Eligible(s,owner))continue;
   var r=MusterCrew(s,id,owner);if(r[WatchMonth]==s.GameTick/60)continue;
   r[WatchMonth]=s.GameTick/60;
   int f=s.unitStore.ReadFleetId(id);bool active=f>=0&&CombatIntel.FleetInCombat(s,f);
   MonthlyDuty(s,id,owner,active);
   r[SeaTime]=Math.Min(100*r[OnWatch],r[SeaTime]+r[OnWatch]*(active?4:1));
   if(Missing(r)>0&&r[OnWatch]>r[Skilled]&&++r[Drill]>=3){r[Skilled]++;r[Drill]=0;}
   if(active)continue;
   if(s.Players[owner].IsAI||Cabinet(s,owner)[CrewPolicy]!=0){
    if(s.unitStore.ReadType(id)==3)Rescue(s,owner,id);
    if(r[OnWatch]<r[Complement])ReplaceCrew(s,owner,id);
   }
  }
 }
 static void CrewBrief(GameState s,short o,long[] h,long[] x){
  Array.Clear(x,180,10);
  if(h[6]>=0)return;
  int id=(int)h[4];var r=CrewOf(s,id);if(r==null)return;
  EnduranceReport(s,id,x);
  x[180]=r[OnWatch];x[181]=r[Complement];x[182]=CrewQuality(r);x[183]=Missing(r);
  x[184]=r[Wounded];x[185]=r[Reliefs]+r[Recruited];x[186]=s.unitStore.ReadTroopsCarried(id);
  x[187]=InvasionSystem.CountTroops(s,o);x[188]=InvasionSystem.TransportCapacity(s.unitStore.ReadType(id));x[189]=LogisticsSystem.HaulCapacityOf(s.unitStore.ReadType(id));
 }
 static string CrewReport(long[] x){
  if(x[181]==0)return "";
  return "\nCrew "+x[180]+"/"+x[181]+"   /   Quality "+x[182]+"%   /   Missing specialists "+x[183]+
    "\nLosses "+x[184]+"   /   Replacements "+x[185]+"   /   Rescued reserve "+x[HeldCrew]+
    "\nEmbarked "+x[186]+" / "+x[188]+" berths   /   Cargo capacity "+x[189]+"   /   Evacuated "+x[RescuedTroops]+EnduranceText(x);
 }
}
