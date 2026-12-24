using System;
using System.Collections.Generic;
using Core.Simulation;
using Chronos.Simulation.Narrative;
public static partial class Navy {
 // Archive one service record per live hull and keep the last 128 losses
 // per owner, with generation and retirements independent of reused IDs.
 const int Pending=115,Settlement=116,CaseId=117,Accord=118,Incident=119,FreightLoss=120,PriorGov=121,
   Transfers=122,Recovered=123,LastRegister=124,Retired=125,LastIncident=126,Filter=150,Selected=151,Total=152,Filed=153;
 static bool ServiceType(int type)=>type>=2&&type<=5||type==14||LogisticsSystem.IsFreighterType(type);
 static long[] Commission(GameState s,int unit,short owner,int type){
  var book=Ledger(s.CombatControl);int gen=s.UnitGeneration(unit);
  if(book.TryGetValue(unit,out var row)&&row[0]==gen&&row[1]==owner)return row;
  var nation=Cabinet(s,owner);nation[Commissioned]++;
  row=new long[21];book[unit]=row;row[0]=gen;row[1]=owner;row[2]=type;row[3]=s.GameTick;row[4]=unit;
  row[5]=-1;row[6]=-1;row[7]=nation[Chair];row[12]=-1;row[14]=-1;
  return row;
 }
 public static void Retire(GameState s,int unit){
  LoseTow(s,unit);FreightLossAt(s,unit);LostSection(s,unit);Galaxy(s.CombatControl).Remove(Key(Magazine,unit));
  if(failures.TryGetValue(s.CombatControl,out var damage))damage.Remove(unit);
  var u=s.unitStore;short owner=u.Owner[unit];int type=u.ReadType(unit);
  if(!ServiceType(type)||!Eligible(s,owner))return;
  var row=Commission(s,unit,owner,type);var nation=Cabinet(s,owner);
  bool destroyed=row[15]!=2;
  if(destroyed){Abandon(s,unit,owner);LeaveHulk(s,unit,owner,type);}
  else{
   VoidFit(s,unit);var crew=CrewOf(s,unit);
   if(crew!=null){
    nation[HeldCrew]+=crew[OnWatch];nation[HeldYears]+=crew[SeaTime];nation[HeldSkill]+=crew[Skilled];
    Galaxy(s.CombatControl).Remove(Key(Personnel,unit));
   }
   nation[RescuedTroops]+=u.ReadTroopsCarried(unit);
  }
  EndCommand(s,CaptainPost,unit,destroyed?1:0,-1);
  row[6]=s.GameTick;row[10]=u.ReadHex(unit);
  if(destroyed){
   nation[Lost]++;nation[LastLoss]=s.GameTick;
   if(LogisticsSystem.IsFreighterType(type)){nation[FreightLoss]=s.GameTick;nation[127]=unit;}
  }
  row[15]=destroyed?1:2;
  var book=Ledger(s.CombatControl);book.Remove(unit);
  book[1000000+128*owner+(int)(nation[Retired]++%128)]=row;
 }
 static void ServiceLog(GameState s){
  // This pass is monthly. Record an additional combat observation on a
  // fired salvo so short incidents do not disappear between musters.
  var store=s.unitStore;var book=Ledger(s.CombatControl);
  for(int id=0;id<s.nextUnitID;id++){
   short owner=store.Owner[id];
   if(owner<0||!book.TryGetValue(~owner,out var office)||store.ReadCurrentHealth(id)<=0||!ServiceType(store.ReadType(id)))continue;
   var h=Commission(s,id,owner,store.ReadType(id));int f=store.ReadFleetId(id);
   if(h[5]>=0&&f>=0&&f!=h[5])h[8]++;
   h[5]=f;h[10]=store.ReadHex(id);
   bool active=f>=0&&CombatIntel.FleetInCombat(s,f);
   if(active)Campaign(s,h);
   else if(h[9]!=0&&s.GameTick-h[14]>4)h[9]=0;
   if(h[12]>=0&&h[12]!=f){h[12]=-1;office[Transfers]++;}
   if(h[16]>0&&!active&&store.ReadCurrentHealth(id)*2L>=store.ReadMaxHealth(id)){h[17]++;h[16]=0;}
   if(store.ReadCurrentHealth(id)*4L<store.ReadMaxHealth(id))h[16]=1;
  }
  ReviewRoster(s);ReviewCrews(s);
  foreach(int f in s.FleetMembers.Keys){
   if(!CombatNavigation.CanManeuver(s,f,out int leader)||leader<0||!book.TryGetValue(leader,out var h))continue;
   if(h[12]!=f){h[12]=f;h[13]++;}
  }
 }
 static void Campaign(GameState s,long[] h){
  if(h[9]==0||s.GameTick-h[14]>60||h[10]!=s.unitStore.ReadHex((int)h[4]))h[11]++;
  h[9]=1;h[14]=s.GameTick;h[10]=s.unitStore.ReadHex((int)h[4]);
 }
 static bool Includes(long[] h,long filter)=>filter==0||filter==1&&h[11]>0||filter==2&&h[15]==1||filter==3&&h[13]>0||filter==4&&h[18]>0;
 static void Muster(GameState s,short o,long[] x,int step){
  var book=Ledger(s.CombatControl);var keys=new List<int>();
  foreach(var pair in book)if(pair.Key>=0&&pair.Value[1]==o&&Includes(pair.Value,x[Filter]))keys.Add(pair.Key);
  keys.Sort();x[Total]=keys.Count;if(keys.Count==0)return;
  x[Selected]=(x[Selected]+step+keys.Count)%keys.Count;
  var h=book[keys[(int)x[Selected]]];Array.Copy(h,0,x,130,20);x[272]=h[20];OfficerBrief(s,o,h,x);CrewBrief(s,o,h,x);DeckSummary(s,o,(int)h[4],x);RecoveryBrief(s,o,x);
 }
 static string Register(long[] x){
  string label=("All|Veterans|Losses|Command|Rescue".Split('|'))[(int)x[Filter]];
  if(x[Total]==0)return label+"   /   No matching vessels. Change the filter to continue.";
  return label+"   /   "+(x[Selected]+1)+" of "+x[Total]+"   /   "+ShipNames.Name((int)x[134])+" #"+x[134]+"-"+x[130]+
   "\nFirst recorded "+x[133]+"   /   Executive #"+x[137]+"   /   Fleet "+x[135]+
   "\nActions "+x[141]+"   •   Lead assignments "+x[143]+"   •   Transfers "+x[138]+
   "\nRescues "+x[148]+"   •   Recoveries "+x[147]+"   /   "+(x[136]<0?"Active":(x[145]==1?"Lost ":x[145]==3?"Captured ":"Retired ")+x[136])+OfficerReport(x)+CrewReport(x)+RecoveryText(x);
 }
 static bool TreatyDuty(GameState s,short owner,TreatyFlags flag){
  foreach(short p in s.Players.Keys)if(p>=0&&p!=owner&&Diplomacy.HasTreaty(s,owner,p,flag))return true;
  return false;
 }
 static bool Matter(GameState s,short o,long[] x,string id){
  if(id=="hs_breach")return !s.Players[o].IsAI&&x[229]==1;
  if(id=="hs_watch")return !s.Players[o].IsAI&&s.Players[o].HomeWorldPlanetId>=0;
  if(id=="hs_muster")return !s.Players[o].IsAI&&x[Commissioned]>0;
  if(x[Pending]>0)return false;
  if(id.StartsWith("hs_conscience_"))return id=="hs_conscience_"+x[Religion];
  if(id.StartsWith("hs_accord_"))return x[Accord]==0;
  if(id=="hs_pressure_0")return x[FreightLoss]>0&&x[FreightLoss]>x[LastIncident];
  if(id=="hs_pressure_1")return x[114]>0&&TreatyDuty(s,o,TreatyFlags.DefensivePact);
  if(id=="hs_pressure_2")return x[114]>0&&TreatyDuty(s,o,TreatyFlags.MigrationTreaty);
  if(id=="hs_pressure_3")return x[Assembly]>x[PriorGov]&&x[Misses]>0;
  if(id=="hs_pressure_4")return x[112]<0;
  return true;
 }
 static bool RecordDecision(GameState s,NarrativeInstance i,int option,long[] x,string id){
  if(id=="hs_breach"){
   int target=(int)x[230];var a=Raiders(s,target);
   if(a!=null&&a[EntryTime]==x[232]&&x[233]==i.Id+1&&option<3&&!DefendDeck(s,i.Owner,target,(int)x[231],option+1)){
    NarrativeSystem.Journal(s,i,"Order failed","Bridge control or orders have changed.");return true;
   }
   return false;
  }
  if(id=="hs_watch"){
   if(option==2)return false;
   if(option==6){x[SupplyPolicy]=1-x[SupplyPolicy];i.Revision++;return true;}
   if(option==7){RedirectFreight(s,i.Owner,x);i.Revision++;return true;}
   if(option==5){x[YardPolicy]=1-x[YardPolicy];i.Revision++;return true;}
   if(option==4){SetReceiver(s,i.Owner,((int)x[Receiver]+1)%6);i.Revision++;return true;}
   if(option==3){Adopt(s,i.Owner,((int)x[Preference]+1)%4);i.Revision++;return true;}
   WatchColony(s,i.Owner,option==0?1:-1);i.Revision++;return true;
  }
  if(id=="hs_muster"){
   if(option==4){x[159]=0;return false;}
   if(option==3){x[159]=x[159]==1?4:x[159]==4?8:x[159]==8?9:x[159]>=9?0:1;Muster(s,i.Owner,x,0);i.Revision++;return true;}
   if(x[159]>=9){
    x[159]=x[RecordNo]>0&&RecoveryOrder(s,i.Owner,(int)x[134],(int)x[130],(short)x[WreckOwner],(int)x[RecordNo],option)?10:11;
    Muster(s,i.Owner,x,0);i.Revision++;return true;
   }
   if(x[159]==8){
    int id0=(int)x[134];
    if(x[DeckOffset]!=0)DefendDeck(s,i.Owner,id0,(int)x[130],option+1);
    else RulesOfEntry(s,i.Owner,(int)(option==0?(x[BoardPlan]+1)%4:x[BoardPlan]),(int)(option==1?1-x[GuardPlan]:x[GuardPlan]));
    Muster(s,i.Owner,x,0);i.Revision++;return true;
   }
   if(x[159]==4){
    int ship=(int)x[134];bool live=x[136]<0&&ship>=0&&ship<s.nextUnitID&&x[130]==s.UnitGeneration(ship);
    if(option==2){x[CrewPolicy]=1-x[CrewPolicy];x[159]=7;}
    else x[159]=live&&(option==0?Rescue(s,i.Owner,ship):ReplaceCrew(s,i.Owner,ship)>0)?5:6;
    Muster(s,i.Owner,x,0);i.Revision++;return true;
   }
   if(x[159]==1){x[159]=PersonnelOrder(s,i.Owner,x,option);Muster(s,i.Owner,x,0);i.Revision++;return true;}
   x[159]=0;
   if(option==2){x[Filter]=(x[Filter]+1)%5;x[Selected]=0;}
   Muster(s,i.Owner,x,option==0?1:option==1?-1:0);i.Revision++;return true;
  }
  if(!id.StartsWith("hs_pressure_")&&!id.StartsWith("hs_accord_")&&!id.StartsWith("hs_conscience_"))return false;
  if(x[Pending]>0){NarrativeSystem.Journal(s,i,"Review pending","Finish the outstanding six-month review first.");return true;}
  if(option==0&&s.Players[i.Owner].Energy<60){
   NarrativeSystem.Journal(s,i,"Vote deferred","The treasury needs 60 energy. Choose the second response or wait.");return true;
  }
  if(option==0)Rate(s,i.Owner,60);
  if(id.StartsWith("hs_accord_"))x[Accord]=option+1;
  if(id=="hs_pressure_3")x[PriorGov]=x[Assembly];
  if(id=="hs_pressure_0")x[LastIncident]=s.GameTick;
  x[Settlement]=option;x[Pending]=s.GameTick+360;x[CaseId]=i.Id;
  return false;
 }
 static void Audit(GameState s,short owner,long[] x){
  if(x[Pending]==0||s.GameTick<x[Pending])return;
  x[Pending]=0;
  if(!s.Narratives.Instances.TryGetValue((int)x[CaseId],out var i))return;
  bool funded=x[Settlement]==0;var p=s.Players[owner];
  bool good=funded?p.Energy>0:p.Energy<144;
  Mood(s,owner,x,good?funded?24:6:funded?-10:-18);
  string note=good?(funded?"Funding reached the petitioners.":"The reserve carried the treasury through the shortage."):(funded?"The treasury ran dry during implementation.":"The petitioners found the savings hard to justify.");
  if(funded&&good&&NarrativeSystem.Definition(i).Id=="hs_pressure_0"){
   int rescue=-1;
   foreach(var item in Ledger(s.CombatControl)){
    if(item.Key<0||item.Value[1]!=owner||item.Value[6]>=0||item.Value[2]!=3||item.Value[9]!=0)continue;
    if(rescue<0||rescue>item.Key)rescue=item.Key;
   }
   if(rescue>=0&&Rescue(s,owner,rescue))note+=" "+ShipNames.Name(rescue)+" returned with survivors.";
   else note+=" No survivors were recovered during the search.";
  }
  NarrativeSystem.Journal(s,i,"Six-month review",note+" Confidence "+x[Standing]+"/100.");
 }
}
