using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 const int Petition=31,Delegation=32,Assurance=33,KnownStates=34;
 // Petitions belong to the claimant and the system. An occupation,
 // liberation or change of government does not rewrite that history.
 static int[] PetitionOf(GameState s,short o,int hex)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Petition,hex,o));
 static int[] Agenda(GameState s,short o)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Delegation,o));
 static int[] Promise(GameState s,short o,short to)=>Galaxy(s.CombatControl).GetValueOrDefault(Key(Assurance,to,o));
 static bool Met(GameState s,short o,short to)=>o!=to&&Eligible(s,o)&&Eligible(s,to)&&
  (MilitaryConflictRules.War(s,o,to)||StrategicSensors.ContactKnown(s,o,to));
 static void VerifyEnvoy(GameState s,long key,int[] r){
  int id=(int)key;long type=key>>48;
  if(type==Petition){
   if((uint)id>=(uint)s.nextHexID||(uint)r[0]>2||r[1]<0||r[2]<0||(uint)r[3]>=(uint)s.nextPlanetId||r[4]<0)
    throw new System.IO.InvalidDataException("Territorial petition");
  }else if(id>=511||type==Delegation&&((uint)r[0]>5||(uint)r[1]>=511||(uint)r[2]>=511||
   (uint)r[3]>=(uint)s.nextPlanetId||(uint)r[6]>5||r[4]<0||r[5]<0||r[8]<0||r[9]<0||r[12]<=0))
   throw new System.IO.InvalidDataException("Diplomatic delegation");
 }
 static bool FileClaim(GameState s,short o,int p){
  if(!Surveyed(s,p,o))return false;
  int h=s.planetStore.HexIndex[p];var x=PetitionOf(s,o,h);
  if((x!=null&&x[0]!=0)||s.hexStore.HexOwner[h]==o||!Met(s,o,s.hexStore.HexOwner[h]))return false;
  var nation=s.Players[o];if(nation.Energy<18)return false;
  nation.Energy-=18;s.Players[o]=nation;
  Galaxy(s.CombatControl)[Key(Petition,h,o)]=new int[]{1,s.GameTick,0,p,0,LayoutSeed(s,p,0)};
  NotificationCenter.Push(s.hexStore.HexOwner[h],nation.FactionName+" claims system "+h+". Title has not changed.",NotificationCenter.Severity.Warning);
  return true;
 }
 static void CloseClaims(GameState s,int h,short winner){
  foreach(short claimant in s.Players.Keys){
   var q=PetitionOf(s,claimant,h);if(q==null||q[0]!=1)continue;
   q[0]=2;q[2]=s.GameTick;q[4]=winner+1;
  }
 }
 // Offers 1 pact, 2 ultimatum, 3 armistice, 4 cession, 5 instalments.
 // Votes 0 outstanding, 1 yes, 2 veto, 3 signed, 4 refused, 5 lapsed.
 static PeacePackage DraftTerms(GameState s,short o,short to,int kind,int hex){
  int[] dues=new int[4];if(kind==5)dues[0]=-3;
  return PeacePackage.Create(s,o,to,new int[5],dues,12,120,-1,kind==4?new int[]{hex}:null,null,-1);
 }
 static bool PapersValid(GameState s,short o,short to,int kind,int p){
  if(!Met(s,o,to)||!Met(s,to,o)||!ForeignRules.CanSign(s,o)||!ForeignRules.CanSign(s,to))return false;
  int h=s.planetStore.HexIndex[p];
  if(kind<3){
   if(MilitaryConflictRules.War(s,o,to))return false;
   if(kind==1)return Diplomacy.MayOfferTreaty(s,o,to,TreatyFlags.DefensivePact)&&
     !Diplomacy.HasTreaty(s,o,to,TreatyFlags.DefensivePact);
   return s.hexStore.HexOwner[h]==to&&s.Players[to].HomeHex!=h&&PetitionOf(s,o,h)?[0]==1&&
     AssetExchangeRules.Eligibility(s,to,o,true,h)==null;
  }
  if(kind==4&&(PetitionOf(s,o,h)?[0]!=1||s.hexStore.HexOwner[h]!=to))return false;
  return PeacePackageRules.Block(s,o,to,DraftTerms(s,o,to,kind,h),true)==null;
 }
 static bool Busy(int[] r,int now)=>r!=null&&(r[6]<3&&r[4]>=now||r[10]>now);
 static bool Convene(GameState s,short o,short to,int p,int kind){
  if(kind<1||kind>5||!Surveyed(s,p,o)||!PapersValid(s,o,to,kind,p)||s.nextProposalId<0||s.nextProposalId>=int.MaxValue-1)return false;
  int h=s.planetStore.HexIndex[p];
  var seats=new SortedSet<short>{o,to};
  var war=kind>=3?CoalitionRules.ForPair(s,o,to):null;
  if(war!=null)foreach(short id in war.Members)seats.Add(id);
  foreach(short id in seats)if(!Eligible(s,id)||Busy(Agenda(s,id),s.GameTick))return false;
  if(s.nextProposalId==0)s.nextProposalId++;
  int number=s.nextProposalId++;
  foreach(short id in seats){
   int[] r=new int[15];r[0]=kind;r[1]=o;r[2]=to;r[3]=p;r[4]=s.GameTick+240;r[5]=s.GameTick;r[6]=id==o?1:0;
   r[7]=LayoutSeed(s,p,0);r[8]=war?.Id??0;r[9]=war?.Revision??0;
   r[11]=s.ForeignAffairs.SystemRevisions.GetValueOrDefault(h);r[12]=number;r[13]=seats.Count;
   if(kind>=3&&PeaceProposalRules.TryWar(s,o,to,out var w))r[14]=w.Serial;
   Galaxy(s.CombatControl)[Key(Delegation,id)]=r;
   if(id!=o)NotificationCenter.Push(id,s.Players[o].FactionName+" requests a decision in Cabinet / Conference. "+PaperName(kind)+" (#"+number+").",NotificationCenter.Severity.Warning);
  }
  if(kind==2)Diplomacy.AddOpinionModifier(s,to,o,OpinionModifierType.Threatened,-40,s.GameTick+1440);
  return true;
 }
 static string PaperName(int kind)=>kind switch{1=>"Defensive alliance",2=>"Territorial ultimatum",3=>"Ceasefire and restoration",4=>"Transfer claimed system",5=>"Reparations",_=>"No talks"};
 static bool Concur(GameState s,short voter,int[] r){
  short o=(short)r[1],to=(short)r[2];int p=r[3],kind=r[0],hex=s.planetStore.HexIndex[p];
  var x=Cabinet(s,voter);int stress=PeaceInterest(s,voter);
  int mandate=(int)x[Standing];int opinion=Diplomacy.ComputeOpinion(s,voter,o);
  if(kind==1)return opinion>=60&&mandate>=35;
  if(kind==2)return mandate<30&&stress>=16&&s.Players[voter].HomeHex!=hex;
  bool rival=kind==4&&PetitionOf(s,voter,hex)?[0]==1;
  if(voter!=to)return !rival||stress>=16||mandate<25;
  var package=DraftTerms(s,o,to,kind,hex);if(package==null)return false;
  if(!PeaceValuation.CanPromise(s,package,o,to,to))return false;
  int score=PeaceValuation.Burden(s,package,o,to,to);
  int cap=PeacePackageRules.AcceptanceBudget(s,to,o);
  return score<=cap+stress*2+(50-mandate)/2-(rival?24:0);
 }
 static void Conclude(GameState s,int[] r,int result){
  foreach(short id in s.Players.Keys){
   var v=Agenda(s,id);if(v==null||v[12]!=r[12])continue;
   v[6]=result;v[10]=s.GameTick+(result==3?120:240);
   NotificationCenter.Push(id,PaperName(r[0])+(result==3?" signed.":result==4?" rejected.":" lapsed."),NotificationCenter.Severity.Warning);
  }
 }
 static void Deliberate(GameState s,int[] r){
  short o=(short)r[1],to=(short)r[2];int kind=r[0],p=r[3],h=s.planetStore.HexIndex[p];
  var war=kind>=3?CoalitionRules.ForPair(s,o,to):null;
  if(r[4]<s.GameTick||r[7]!=LayoutSeed(s,p,0)||!PapersValid(s,o,to,kind,p)||
     (war?.Id??0)!=r[8]||(war?.Revision??0)!=r[9]||
     kind>=3&&(!PeaceProposalRules.TryWar(s,o,to,out var w)||w.Serial!=r[14])||
     (kind==2||kind==4)&&r[11]!=s.ForeignAffairs.SystemRevisions.GetValueOrDefault(h)){
   Conclude(s,r,5);return;
  }
  int signed=0;
  foreach(short id in s.Players.Keys){
   var v=Agenda(s,id);if(v==null||v[12]!=r[12])continue;
   if(!Eligible(s,id)){Conclude(s,r,5);return;}
   if(v[6]==0&&s.Players[id].IsAI&&s.GameTick>=r[5]+24)v[6]=Concur(s,id,v)?1:2;
   if(v[6]==2){Conclude(s,r,4);return;}
   if(v[6]==1)signed++;
  }
  if(signed!=r[13])return;
  if(kind==1)Diplomacy.ActivateTreaty(s,o,to,TreatyFlags.DefensivePact,3600);
  else if(kind==2){
   if(!CedeSystem(s,p,to,o,r[11])){Conclude(s,r,5);return;}
   CloseClaims(s,h,o);Diplomacy.ActivateTreaty(s,o,to,TreatyFlags.NonAggressionPact,7200);
  }else{
   var terms=DraftTerms(s,o,to,kind,h);
   var offer=new DiplomaticProposal{Type=ProposalType.Peace,ProposalId=r[12],FromPlayer=o,ToPlayer=to,ProposedTick=r[5],ExpiresTick=r[4]};
   PeacePackageRules.Settle(s,offer,terms,new Diplomacy());
   if(MilitaryConflictRules.War(s,o,to)){Conclude(s,r,5);return;}
   if(kind==4)CloseClaims(s,h,o);
  }
  Conclude(s,r,3);
 }
}
