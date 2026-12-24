using System;
using System.Collections.Generic;
using System.IO;
using Core.Simulation;

public static partial class Navy {
 // Keys below 2^48 are native entity indices within a record kind.
 // Command posts carry [generation, owner, officer]. Officers never reuse IDs.
 const int Officer=4,CaptainPost=5,FleetPost=6,GroundPost=7,Personnel=8,
  ContactEntry=9,Fitting=10,Reservation=11,TitleChange=12,Membership=13,Site=14,Army=15,Layout=16;
 const int Nation=0,Attribute=1,Rank=2,Post=3,Billet=4,Appointed=5,
  Experience=6,Serving=7,Opponent=8,TransfersMade=9,Promoted=10,Fate=11,
  Custodian=12,Former=13,Serial=14,PreviousPost=15,PriorActions=16,LastAction=17,CareerSize=18;
 static void ValidatePosts(Dictionary<long,int[]> book){
  var filled=new HashSet<int>();
  foreach(var pair in book){
   int role=(int)(pair.Key>>48);var a=pair.Value;
   if(role<CaptainPost||role>GroundPost)continue;
   if(!filled.Add(a[2])||!book.TryGetValue(Key(Officer,a[2]),out var officer)||officer[Post]!=role||
      officer[Billet]!=(int)pair.Key||officer[Nation]!=a[1]||officer[Fate]!=0)
    throw new InvalidDataException("Conflicting HS appointment");
  }
  foreach(var pair in book){
   if((pair.Key>>48)!=Officer)continue;
   var a=pair.Value;
   if(a[Serial]!=(int)pair.Key||a[Serial]<=0||a[Serial]>book[Key(Chart,0)][2]||!EmpireIds.Valid(a[Nation])||
      a[Attribute]<0||a[Attribute]>3||a[Fate]<0||a[Fate]>2||a[Post]!=0&&!filled.Contains(a[Serial]))
     throw new InvalidDataException("Invalid HS officer");
  }
 }
 public static int[] Career(GameState s,int serial)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Officer,serial));
 static int PostGeneration(GameState s,int role,int id){
  if(role==CaptainPost)return s.UnitGeneration(id);
  if(role==FleetPost)return s.FleetGenerations.GetValueOrDefault(id);
  return s.planetStore.HexIndex[id];
 }
 static short PostOwner(GameState s,int role,int id){
  if(id<0)return -1;
  if(role==CaptainPost&&id<s.nextUnitID&&s.unitStore.ReadCurrentHealth(id)>0&&ServiceType(s.unitStore.ReadType(id)))return s.unitStore.Owner[id];
  if(role==FleetPost&&id<s.nextFleetId&&s.FleetMembers.TryGetValue(id,out var members)&&members.Count>0)
   return s.fleetStore.ReadFleetOwner(id);
  if(role==GroundPost&&id<s.nextPlanetId&&s.planetStore.ColonizationStatus[id]==0&&s.planetStore.ReadPopulation(id)>0)
   return OccupationRules.PlanetController(s,id);
  return -1;
 }
 public static int Commander(GameState s,int role,int id){
  if(id<0||!Galaxy(s.CombatControl).TryGetValue(Key(role,id),out var post)||post.Length!=3||
     post[1]!=PostOwner(s,role,id)||post[0]!=PostGeneration(s,role,id))return 0;
  return post[2];
 }
 static void Assign(GameState s,int[] a,int role,int id){
  a[PreviousPost]=a[Post];a[Former]=a[Billet];a[Post]=role;a[Billet]=id;
  a[Appointed]=s.GameTick;a[TransfersMade]++;
  if(role!=CaptainPost&&a[Rank]<2){a[Rank]=2;a[Promoted]=s.GameTick;}
  Galaxy(s.CombatControl)[Key(role,id)]=new int[]{PostGeneration(s,role,id),a[Nation],a[Serial]};
 }
 static void EndCommand(GameState s,int role,int id,int status,short custodian){
  if(id<0||!Galaxy(s.CombatControl).Remove(Key(role,id),out var post))return;
  var a=Career(s,post[2]);
  a[PreviousPost]=role;a[Former]=id;a[Post]=0;a[Billet]=-1;a[Fate]=status;a[Custodian]=custodian;
  a[LastAction]=s.GameTick;
 }
 public static bool CommandCasualty(GameState s,int role,int id,int serial){
  if(serial<1||role<CaptainPost||role>GroundPost||Commander(s,role,id)!=serial)return false;
  EndCommand(s,role,id,1,-1);return true;
 }
 static int[] Ensign(GameState s,short owner){
  var book=Galaxy(s.CombatControl);var a=new int[CareerSize];
  int n=checked(++book[Key(Chart,0)][2]);a[Serial]=n;a[Nation]=owner;
  a[Attribute]=(int)((unchecked((uint)(GalaxySeed(s)+n*2654435761L))>>20)%4);
  a[Rank]=1;a[Serving]=s.GameTick;a[Billet]=-1;a[Custodian]=-1;a[Promoted]=-1;
  book.Add(Key(Officer,n),a);return a;
 }
 static void Staff(GameState s,short owner,int role,int id){
  if(Commander(s,role,id)>0)return;
  EndCommand(s,role,id,0,-1);
  Assign(s,Ensign(s,owner),role,id);
 }
 // A promotion vacates the prior command. Move its predecessor or an
 // available junior there in the same simulation step. Orders stay on the fleet.
 public static bool Appoint(GameState s,short owner,int serial,int role,int id){
  if(!Eligible(s,owner)||role<CaptainPost||role>GroundPost||PostOwner(s,role,id)!=owner)return false;
  var a=Career(s,serial);
  if(a==null||a[Nation]!=owner||a[Fate]!=0||a[Post]==0||Commander(s,a[Post],a[Billet])!=serial)return false;
  int prior=Commander(s,role,id);
  if(prior==serial)return false;
  int oldRole=a[Post],oldId=a[Billet];
  var b=prior>0?Career(s,prior):Ensign(s,owner);
  if(prior>0&&role!=CaptainPost){
   b[Opponent]=serial;a[Opponent]=prior;
  }
  Assign(s,a,role,id);Assign(s,b,oldRole,oldId);
  return true;
 }
 static int CommandDelay(GameState s,int role,int id){
  if(!galaxies.TryGetValue(s.CombatControl,out var book)||!book.TryGetValue(Key(role,id),out var slot)||
    slot[0]!=PostGeneration(s,role,id)||slot[1]!=PostOwner(s,role,id))return 0;
  var a=book[Key(Officer,slot[2])];
  int penalty=0;
  if(role==CaptainPost&&a[Opponent]>0&&book.TryGetValue(Key(FleetPost,s.unitStore.ReadFleetId(id)),out var admiral)&&admiral[2]==a[Opponent])penalty=1;
  return penalty+(a[Attribute]==0||a[Experience]>=10?-1:a[Attribute]==1?1:0);
 }
 static void ReviewRoster(GameState s){
  var book=Galaxy(s.CombatControl);var vacant=new List<long>();
  foreach(var pair in book){
   int role=(int)(pair.Key>>48);if(role<CaptainPost||role>GroundPost)continue;
   int id=(int)pair.Key;
   if(Commander(s,role,id)==0)vacant.Add(pair.Key);
  }
  foreach(long k in vacant){
   int role=(int)(k>>48),id=(int)k;short next=PostOwner(s,role,id);
   EndCommand(s,role,id,role==GroundPost&&next>=0?2:0,next);
  }
  var store=s.unitStore;
  for(int unit=0;unit<s.nextUnitID;unit++){
   short owner=PostOwner(s,CaptainPost,unit);
   if(!Eligible(s,owner))continue;
   Staff(s,owner,CaptainPost,unit);
   var a=Career(s,Commander(s,CaptainPost,unit));var hull=Commission(s,unit,owner,store.ReadType(unit));
   hull[19]=a[Serial];
   if(hull[11]>a[PriorActions]){a[Experience]+=3;a[LastAction]=s.GameTick;}
   a[PriorActions]=(int)hull[11];
  }
  var fleets=new List<int>(s.FleetMembers.Keys);fleets.Sort();
  foreach(int f in fleets){
   short o=PostOwner(s,FleetPost,f);
   if(!Eligible(s,o))continue;
   int leader=Commander(s,FleetPost,f),candidate=0,score=-1;
   if(leader>0&&(!s.Players[o].IsAI||s.GameTick-Career(s,leader)[Appointed]<720))continue;
   foreach(int unit in s.FleetMembers[f]){
    int serial=Commander(s,CaptainPost,unit);if(serial<=0)continue;
    var a=Career(s,serial);int value=a[Experience]+(a[Attribute]==0?2:0);
    if(value>score||value==score&&serial<candidate){score=value;candidate=serial;}
   }
   if(candidate!=0&&(leader==0||score>Career(s,leader)[Experience]+4))Appoint(s,o,candidate,FleetPost,f);
   if(candidate!=0)Staff(s,o,FleetPost,f);
  }
  for(int p=0;p<s.nextPlanetId;p++){
   short o=PostOwner(s,GroundPost,p);if(Eligible(s,o))Staff(s,o,GroundPost,p);
  }
 }
 static string OfficerName(int serial){
  if(serial<=0)return "Vacant";
  string first="Ren|Toma|Ines|Vera|Jun|Lina|Eli|Luz|Maren|Kofi|Anya|Ari|Asha|Nell|Niko|Idris".Split('|')[(serial*7)&15];
  string family="Seo|Nadir|Voss|Wu|Mercer|Silva|Okafor|Bose|Neri|Kato|Ibarra|Laurent|Mensah|Varga|Rao|Klein".Split('|')[(serial/16*11+serial)&15];
  return first+" "+family+" #"+serial;
 }
 static void OfficerBrief(GameState s,short o,long[] h,long[] x){
  int id=(int)h[4];int who=(int)h[19];
  if(h[6]<0&&s.UnitGeneration(id)==h[0])who=Commander(s,CaptainPost,id);
  var a=Career(s,who);Array.Clear(x,160,CareerSize);
  if(a!=null)for(int j=0;j<CareerSize;j++)x[160+j]=a[j];
  x[178]=h[6]>=0?0:Commander(s,FleetPost,s.unitStore.ReadFleetId(id));
  x[179]=Commander(s,GroundPost,s.Players[o].HomeWorldPlanetId);
 }
 static int PersonnelOrder(GameState s,short o,long[] x,int action){
  if(x[Total]<=0||x[136]>=0||Commander(s,CaptainPost,(int)x[134])!=x[174]||x[174]==0)return 3;
  int id=(int)x[134],f=s.unitStore.ReadFleetId(id);
  if(s.UnitGeneration(id)!=x[130])return 3;
  int role=action==0?FleetPost:action==1?CaptainPost:GroundPost;
  int dest=action==0?f:action==2?s.Players[o].HomeWorldPlanetId:-1;
  if(action==1&&s.FleetMembers.TryGetValue(f,out var list)){
   foreach(int other in list)if(other!=id&&Commander(s,CaptainPost,other)>0&&(dest<0||other<dest))dest=other;
  }
  return Appoint(s,o,(int)x[174],role,dest)?2:3;
 }
 static string OfficerReport(long[] x){
  string name=OfficerName((int)x[174]);
  string result=x[159] switch{1=>"Next promotes to admiral. Back swaps captains. Filter assigns home defence.",2=>"Command transferred.",3=>"No eligible post. Select an active vessel with a crew.",
    4=>"Next rescues local survivors. Back replaces crew at home. Filter toggles automation.",
    5=>"Personnel received.",6=>"No local survivors or eligible home replacements. Leave combat first.",
    7=>x[CrewPolicy]!=0?"Automatic rescue and replacement enabled.":"Manual crew control.",_=>""};
  string status=x[171]==1?"Deceased":x[171]==2?"Captured":"On duty";
  return "\n"+name+"   /   "+("Decisive|Cautious|Quartermaster|Raider".Split('|')[(int)x[161]])+"   /   "+status+
    "\nExperience "+x[166]+"   /   Posts "+x[169]+"   /   Since "+x[167]+"   /   Rival "+(x[168]>0?OfficerName((int)x[168]):"none")+
    "\nAdmiral "+OfficerName((int)x[178])+"   /   Ground "+OfficerName((int)x[179])+"\n"+result;
 }
}
