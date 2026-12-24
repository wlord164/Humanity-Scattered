using System;
using System.Collections.Generic;
using Core.Simulation;
using Core.Common.Player;
using Chronos.Simulation.Narrative;
public static partial class Navy {
 public static bool Condition(bool eligible,GameState s,NarrativeInstance i){
  if(!eligible)return false;
  string id=NarrativeSystem.Definition(i)?.Id??"";
  if(!id.StartsWith("hs_"))return true;
  var p=s.Players[i.Owner];var x=Cabinet(s,i.Owner);
  if(id.StartsWith("hs_oxygen_"))return p.FactionId==0||p.Energy<144&&p.Alloy<96||x[LastLoss]>0&&s.GameTick-x[LastLoss]<180;
  if(id.StartsWith("hs_plan_"))return x[PlanType]==0;
  if(id.StartsWith("hs_review_"))return x[PlanType]!=0&&x[Year]>0&&x[Year]<5;
  return Matter(s,i.Owner,x,id);
 }
 static long Population(GameState s,short owner){
  long n=0;for(int j=0;j<s.nextPlanetId;j++)if(s.planetStore.Owner[j]==owner)n+=Math.Max(0,s.planetStore.Population[j]);return n;
 }
 static long StrengthOf(GameState s,short owner){
  long n=0;foreach(int f in s.FleetMembers.Keys)if(s.fleetStore.ReadFleetOwner(f)==owner)n+=s.fleetStore.ReadShipCount(f);return n;
 }
 static void Targets(GameState s,short owner,long[] x,int option){
  var p=s.Players[owner];
  x[TargetBase]=Math.Max(0,p.FoodIncome)+(option==0?6:0);
  x[TargetBase+1]=Population(s,owner)+(option==0?1:0);
  x[TargetBase+2]=Math.Max(0,p.AlloyIncome)+(option==1?5:0);
  x[TargetBase+3]=Math.Max(0,p.ScienceIncome)+(option==2?6:0);
  x[TargetBase+4]=StrengthOf(s,owner)+(option==4?1:0);
  x[Funding]=option==0?6:option==1?12:option==2?8:option==4?10:0;
 }
 static void Measure(GameState s,short owner,long[] x){
  var p=s.Players[owner];
  x[ActualBase]+=p.FoodIncome;x[ActualBase+1]=Population(s,owner);
  x[ActualBase+2]+=p.AlloyIncome;x[ActualBase+3]+=p.ScienceIncome;x[ActualBase+4]=StrengthOf(s,owner);
  x[Annual]++;
  if(x[Funding]>0&&(x[PlanType]==1?p.Minerals<=0:p.Energy<=0))x[Annual+1]++;
 }
 static void Review(GameState s,short owner,long[] x){
  long n=Math.Max(1,x[Annual]);int kept=0;string results="";
  var labels="Food|Settled population|Alloy|Science|Fleet".Split('|');
  for(int j=0;j<5;j++){
   long actual=x[ActualBase+j]/(j==1||j==4?1:n),goal=x[TargetBase+j];
   if(actual>=goal)kept++;
   results+=(j==0?"":" • ")+labels[j]+" "+actual+"/"+goal;x[ActualBase+j]=0;
  }
  x[Year]++;bool funded=x[Annual+1]<3;
  x[LastReport]=kept;x[Annual]=x[Annual+1]=0;
  bool failed=kept<4||!funded;
  if(failed)x[Misses]++;Mood(s,owner,x,failed?-24:12);
  LogBook(s,x,PlanStory,OfficeName(x[Office])+" / Year "+x[Year],results+". "+(funded?"":"Unfunded for at least three months. ")+"Confidence "+x[Standing]+"/100.");
  if(x[Year]>=5){
   if(x[Misses]>=3&&s.Politics.TryGetValue(owner,out var pol)&&pol.ElKind==0&&pol.RulerId>=0){
    if(pol.Form==1||pol.Form==2)PoliticsLife.StartVote(s,owner,pol,pol.Form==1?3:1,pol.RulerId,s.GameTick);
    else Mood(s,owner,x,-65);
    LogBook(s,x,PlanStory,"Mandate challenged",pol.Form==1||pol.Form==2?"A leadership ballot has been requested.":"The executive lost the confidence of its advisers.");
   }
   x[PlanType]=0;x[NextReview]=0;
  }else x[NextReview]+=720;
 }
 static string ReviewText(long[] x){
  if(x[PlanType]==0)return "No funded term in progress. The last budget met "+x[LastReport]+" of five targets.";
  return "Year "+x[Year]+"   /   Confidence "+x[Standing]+"   /   Missed reviews "+x[Misses]+"\nTargets for food, settled population, alloys, research and fleet strength\n"+
   x[90]+"   /   "+x[91]+"   /   "+x[92]+"   /   "+x[93]+"   /   "+x[94]+
   "\nAmending resets the targets to current output. Existing contracts run to term.";
 }
 static string Sponsor(long[] x)=>x[Office] switch{
  0=>"Republic commissions",1=>"Coalition whips",2=>"Shop and district delegates",3=>"The executive budget office",4=>"The royal household",
  5=>"The planning bureau",6=>"The finance committee",7=>"The relief synod",_=>"The quartermaster general"};
 static bool Affordable(PlayerState p,int option){
  if(option==3)return true;
  if(option==0)return p.Minerals>=18||p.MineralIncome-p.MineralExpense>=6;
  int cost=option==1?12:option==2?8:10;
  return p.Energy>=3*cost||p.EnergyIncome-p.EnergyExpense>=cost;
 }
 static string Mandate(long[] x){
  return OfficeName(x[Office])+"   /   Confidence "+x[Standing]+"   /   "+x[Misses]+" missed reviews\n"+
   (x[Due]>0?"Air deliveries "+x[Delivered]+"/2 due at tick "+x[Due]+". ":x[LastResult]==3?"The charter was honoured. ":x[LastResult]==1||x[LastResult]==2?"Air deliveries fell short. ":"")+
   "Budget sponsor • "+Sponsor(x)+". Cover monthly costs from net output or hold three months in reserve. Annual reviews track food, settlements, alloys, science and ships.";
 }
 public static string Debate(GameState s,NarrativeInstance i,string text){
  if(text==null||i==null||!text.StartsWith("[HS/")||!Ledger(s.CombatControl).TryGetValue(~i.Owner,out var x))return text;
  if(text=="[HS/breach]")return IntruderReport(s,x);
  if(text=="[HS/watch]")return WatchReport(s,i.Owner,x);
  if(text=="[HS/muster]")return x[159]==8?DeckReport(x):Register(x);
  if(text=="[HS/floor]")return Floor(s,i.Owner,x);
  if(text=="[HS/plan]")return Mandate(x);
  if(text=="[HS/review]")return ReviewText(x);
  if(text=="[HS/amend]")return x[Revised]==0?"Guarantee crew air":x[Revised]==1?"Use emergency powers":"Shelve the motion";
  if(text=="[HS/terms]")return x[Revised]==0?"Spend 24 energy to win transport and refinery support.":x[Revised]==1?"Bypass the threshold. Lose 45 approval.":"Withdraw without spending further resources.";
  if(text.Length>6&&text[4]>='0'&&text[4]<='2'){
   int option=text[4]-'0';
   return Division(s,i.Owner,x,option)+" votes. Refinery "+Division(s,i.Owner,x,option,0)+", freight "+Division(s,i.Owner,x,option,1)+", yards "+Division(s,i.Owner,x,option,2)+". "+text.Substring(6);
  }
  return text;
 }
 public static int Policy(GameState s,NarrativeInstance i,int option){
  if(!s.Players.TryGetValue(i.Owner,out var p)||!p.IsAI)return option;
  string id=NarrativeSystem.Definition(i)?.Id??"";
  if(!id.StartsWith("hs_"))return option;
  var x=Cabinet(s,i.Owner);
  if(id.StartsWith("hs_oxygen_")){
   if(x[ProvinceCount]==0)SeatsFor(s,i.Owner,x);
   int best=-1,value=int.MinValue;
   for(int k=0;k<3;k++){
    int votes=Division(s,i.Owner,x,k);
    if(votes<ThresholdFor(x))continue;
    int score=votes+(k==1?(x[Receipts]>0||CharterShips(s,i.Owner,false)>=2?26:-24):k==2&&p.AlloyIncome<p.AlloyExpense?28:k==0&&p.Alloy>=96?12:0);
    if(score>value){best=k;value=score;}
   }
   return best>=0?best:4;
  }
  if(id.StartsWith("hs_plan_")){
   int proposal=p.FoodIncome<p.FoodExpense?0:p.AlloyIncome<p.AlloyExpense?1:x[Office] switch{
    2=>0,4=>1,5=>2,6=>p.EnergyIncome>p.EnergyExpense?1:3,7=>0,8=>4,_=>p.Aggressiveness>65?4:2};
   return Affordable(p,proposal)?proposal:3;
  }
  if(id.StartsWith("hs_accord_")||id.StartsWith("hs_conscience_")||id.StartsWith("hs_pressure_"))return p.Energy>=60&&(p.Energy>=240||x[Standing]<45||x[Office]==2)?0:1;
  if(id.StartsWith("hs_review_"))return x[Misses]>=2&&p.Energy>=40?1:0;
  return option;
 }
 static void Rate(GameState s,short owner,int amount){
  var p=s.Players[owner];p.Energy=Math.Max(0,p.Energy-amount);s.Players[owner]=p;
 }
 // Return true when the legislature consumed the action. Original stock
 // effects run once, and only after a motion is adopted.
 public static bool Decide(GameState s,NarrativeInstance i,int option){
  var id=NarrativeSystem.Definition(i)?.Id??"";
  if(!id.StartsWith("hs_")||i.Owner<0)return false;
  var o=i.Owner;var p=s.Players[o];var x=Cabinet(s,o);
  if(RecordDecision(s,i,option,x,id))return true;
  if(id.StartsWith("hs_oxygen_")){
   if(x[ProvinceCount]==0)SeatsFor(s,o,x);
   x[AirStory]=i.Id;
   if(option>=3){
    if(option==3&&x[Revised]==0&&p.Energy>=24){
     Rate(s,o,24);x[Revised]=1;i.Revision++;
     NarrativeSystem.Journal(s,i,"Amended","Crew air guaranteed. The chamber will vote again.");return true;
    }
    if(option==4||option==3&&x[Revised]>=2){
     Mood(s,o,x,-12);NarrativeSystem.Journal(s,i,"Motion withdrawn","The refinery must ration its remaining air.");
     NarrativeSystem.Transition(s,i,-1);return true;
    }
    if(x[Revised]==0){NarrativeSystem.Journal(s,i,"Unfunded amendment","The guarantee needs 24 energy.");return true;}
    x[Revised]=2;Mood(s,o,x,-45);i.Revision++;NarrativeSystem.Journal(s,i,"Emergency authority","Choose a measure by decree. Approval fell by 45.");return true;
   }
   int yes=Division(s,o,x,option);x[LastVote]=yes;
   bool adopted=yes>=ThresholdFor(x)||x[Revised]==2;
   string roll="";
   for(int j=0;j<x[ProvinceCount];j++){
    int group=j<4?2:j<8?0:1;
    string label=j<4?"Yard ":j<8?"Refinery ":j<11?"Port ":"Colony ";
    roll+=label+(j<4?j+1:j<8?j-3:j<11?j-7:j-10)+" "+x[Seats+j]+(Endorse(s,o,x,option,j,group)?" yes":" no")+(j+1==x[ProvinceCount]?".":", ");
   }
   NarrativeSystem.Journal(s,i,"Division list",roll);
   NarrativeSystem.Journal(s,i,PolicyName(option)+" / "+yes+" of "+x[Terms+1],adopted?"Adopted by "+OfficeName(x[Office])+".":"Rejected. Revise the motion or withdraw.");
   if(!adopted){i.Revision++;x[Opposition]++;return true;}
   x[Bill]=option+1;x[Delivered]=0;
   if(option==1){x[Due]=s.GameTick+x[Terms+3];x[LastResult]=0;}
   if(option==0){
    foreach(var row in s.BuildingSpawnQueues)if(row.Value.Count>0&&s.buildingStore.BuildingOwner[row.Key]==o&&s.buildingStore.SpawnRemainingTicks[row.Key]>0)
     s.buildingStore.SpawnRemainingTicks[row.Key]+=60;
    x[LastResult]=4;
   }
   if(option==2&&Division(s,o,x,option,0)<15){
    var y=s.Players[o];y.Alloy=Math.Max(0,y.Alloy-48);s.Players[o]=y;
    NarrativeSystem.Journal(s,i,"Walkout","Refinery workers have withheld up to 48 alloys.");x[LastResult]=5;
   }
  }else if(id.StartsWith("hs_plan_")){
   if(x[PlanType]>0){NarrativeSystem.Journal(s,i,"Term still open","Existing targets must first be reviewed.");NarrativeSystem.Transition(s,i,-1);return true;}
   if(!Affordable(p,option)&&!p.IsAI){
    NarrativeSystem.Journal(s,i,"Unfunded proposal","Provide three months of reserves, meet the monthly cost from net production, or leave funds with the districts.");i.Revision++;return true;
   }
   x[PlanStory]=i.Id;x[Year]=x[Misses]=x[Annual]=x[Annual+1]=0;
   x[PlanType]=option+1;x[NextReview]=s.GameTick+720;
   Targets(s,o,x,option);
   for(int j=0;j<5;j++)x[ActualBase+j]=0;
   NarrativeSystem.Journal(s,i,"Appropriation",ReviewText(x));
  }else if(id.StartsWith("hs_review_")&&x[PlanType]!=0&&option==1){
   if(p.Energy<40){NarrativeSystem.Journal(s,i,"Treasury shortfall","The existing targets remain in force.");NarrativeSystem.Transition(s,i,-1);return true;}
   Rate(s,o,40);Targets(s,o,x,(int)x[PlanType]-1);x[PolicyYear]=x[Year];
  }
  return false;
 }
}
