using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Core.Simulation;
using Core.Common.Player;
using Chronos.Simulation;
using Chronos.Simulation.Narrative;

public static partial class Navy {
 // Council records are versioned separately from flight and read with the
 // same campaign. Only immutable copies are supplied to the UI thread.
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,long[]>> records=new();
 public static Dictionary<int,long[]> Ledger(CombatControlState c)=>records.GetOrCreateValue(c);
 static void WriteState(CombatControlState c,BinaryWriter w){
  var book=Ledger(c);w.Write(-202612);w.Write(1);w.Write(book.Count);
  var keys=new List<int>(book.Keys);keys.Sort();
  foreach(int k in keys){var row=book[k];w.Write(k);w.Write(row.Length);foreach(long x in row)w.Write(x);}
 }
 static void ReadState(CombatControlState c,BinaryReader r){
  if(r.ReadInt32()!=-202612){r.BaseStream.Position-=4;return;}
  if(r.ReadInt32()!=1)throw new InvalidDataException("Unknown State and Fleet campaign");
  int count=r.ReadInt32();if(count<0||count>1100000)throw new InvalidDataException("National archive size");
  var book=Ledger(c);book.Clear();
  for(int k=0;k<count;k++){
   int id=r.ReadInt32(),n=r.ReadInt32();
   if((id<0?n!=384:n!=21)||id< -32768||id>5200000)throw new InvalidDataException("National archive record");
   var row=new long[n];for(int j=0;j<n;j++)row[j]=r.ReadInt64();
   book.Add(id,row);
  }
 }
 public static void Publish(ChronosSimulationSession session,GameState target){
  if(target==session.State||target.CombatControl==session.State.CombatControl)return;
  PublishSignals(session.State,target);
  var source=Ledger(session.State.CombatControl);var dest=Ledger(target.CombatControl);
  dest.Clear();foreach(short owner in session.State.Players.Keys)
   if(owner>=0&&source.TryGetValue(~owner,out var row))dest[~owner]=(long[])row.Clone();
 }
 const int Office=0,DoctrineId=1,Religion=2,Standing=3,Chair=4,Assembly=5,LastReview=6,Due=7,Delivered=8,Bill=9,Revised=10,Opposition=11,
  PlanType=12,Year=13,NextReview=14,Misses=15,BasePop=16,LastVote=17,LastResult=18,AirStory=19,PlanStory=20,LastMonth=21,ProvinceCount=22,
  Receipts=23,Commissioned=24,Lost=25,LastLoss=26,FoundingForm=27,Funding=28,LastReport=29,FailureCode=30,PolicyYear=31,
  Seats=40,Weights=64,TargetBase=90,ActualBase=95,Terms=100,Annual=105;
 static int Charter(int faction,int column){
  return Set(faction+"."+("Power Structure Belief".Split(' ')[column]),column==2?7:0,0,column==0?8:column==1?2:7);
 }
 public static long[] Cabinet(GameState s,short owner){
  var book=Ledger(s.CombatControl);
  if(book.TryGetValue(~owner,out var x))return x;
  var p=s.Players[owner];int id=p.FactionId;
  x=new long[384];book.Add(~owner,x);
  x[Office]=Charter(id,0);x[DoctrineId]=id;x[Religion]=Charter(id,2);
  x[Standing]=50;x[Chair]=-1;x[AirStory]=x[PlanStory]=-1;x[LastMonth]=-1;
  x[FoundingForm]=-1;x[LastLoss]=-1;x[Terms]=Charter(id,1);
  x[Terms+1]=Set("DelegateCount",101,51,501);x[Terms+2]=Set("VotePercent",50,30,80);
  x[Terms+3]=Set("DeliveryTicks",720,180,3600);
  return x;
 }
 static void SeatsFor(GameState s,short owner,long[] x){
  var p=s.Players[owner];int regions=11,count=0;
  long home=0;
  for(int j=0;j<24;j++){x[Weights+j]=0;x[Seats+j]=0;}
  for(int j=0;j<s.nextPlanetId;j++){
   if(s.planetStore.Owner[j]!=owner)continue;
   long pop=Math.Max(0,s.planetStore.Population[j]);if(pop==0)continue;
   if(s.planetStore.HexIndex[j]==p.HomeHex)home+=pop;
   else{x[Weights+11+count%13]+=pop*100;count++;}
  }
  // The game exposes one home population. Founding shares model its
  // districts. Each extra settled world has a seat, pooled after thirteen.
  for(int j=0;j<11;j++)x[Weights+j]=Math.Max(1,home)*(j<4?11:j<8?10:j==8?6:5);
  regions+=Math.Min(13,count);x[ProvinceCount]=regions;
  long sum=0;for(int j=0;j<regions;j++)sum+=x[Weights+j];
  var left=new long[regions];int extra=(int)x[Terms+1]-regions,allocated=0;
  for(int j=0;j<regions;j++){
   long n=x[Weights+j]*extra;
   x[Seats+j]=1+n/sum;allocated+=(int)x[Seats+j];left[j]=n%sum;
  }
  while(allocated++<x[Terms+1]){
   int best=0;for(int j=1;j<regions;j++)if(left[j]>left[best])best=j;
   left[best]=-1;x[Seats+best]++;
  }
 }
 static void Mood(GameState s,short owner,long[] x,int change){
  var p=s.Players[owner];
  p.ApprovalTransient=Math.Clamp(p.ApprovalTransient+change,-750,750);s.Players[owner]=p;
  x[Standing]=Math.Clamp(x[Standing]+change/3,0,100);
 }
 public static int ThresholdFor(long[] x){
  int k=(int)x[Office];
  return k==4||k==8?0:(int)(x[Terms+1]*(x[Terms+2]+(k==2?6:k==3?-8:k==6?3:k==7?10:0))/100)+1;
 }
 static bool Endorse(GameState s,short owner,long[] x,int vote,int j,int group){
   var p=s.Players[owner];
   int support=group==vote?79:group==1||vote==1?48:26;
   support+=(int)(x[Standing]-50)/3+(int)Math.Clamp((x[110]-500)/40,-8,8);
   support+=((j*17+(int)x[DoctrineId]*7)%19)-9;
   if(vote==1)support+=x[111]>=12||p.Energy>=144?-3:-19;
   if(vote==0)support+=p.Alloy>=96?5:-18;
   if(vote==2)support+=x[112]<=0?9:-5;
   if(x[114]>0&&vote==2)support+=7;
   if(x[Revised]>0&&group!=2)support+=17;
   if(x[Whip]==group+1)support+=6;
   if(vote==HomeBloc(x))support+=4;
   if(x[Office]==6&&vote==1)support+=9;
   if(x[Office]==2&&vote==0)support+=8;
   return support>=50;
 }
 public static int Division(GameState s,short owner,long[] x,int vote,int bloc=-1){
  var p=s.Players[owner];int total=0;
  for(int j=0;j<x[ProvinceCount];j++){
   int group=j<4?2:j<8?0:1;
   if(bloc>=0&&group!=bloc)continue;
   if(Endorse(s,owner,x,vote,j,group))total+=(int)x[Seats+j];
  }
  return total;
 }
 static string OfficeName(long office)=>office switch{0=>"Congress",1=>"Parliament",2=>"Delegate council",3=>"Presidency",4=>"Crown",5=>"Directorate",6=>"Trustees",7=>"Synod",_=>"High command"};
 static string PolicyName(int vote)=>vote switch{0=>"Steel",1=>"Tankers",_=>"Quota"};
 static string Floor(GameState s,short owner,long[] x){
  var p=s.Players[owner];long q=ThresholdFor(x);
  return OfficeName(x[Office])+"  /  "+x[ProvinceCount]+" delegations  /  "+(q==0?"advisory vote":q+" of "+x[Terms+1]+" required")+"\n"+
    "Refinery tanks have failed. Steel delays ship orders. Return two loads to the capital within "+x[Terms+3]+" ticks. The quota risks a strike.\n"+
    "Steel "+Division(s,owner,x,0)+"   •   Tankers "+Division(s,owner,x,1)+"   •   Quota "+Division(s,owner,x,2)+
    (x[Revised]==1?"   •   Crew protection added":x[Revised]>=2?"   •   Emergency authority":"");
 }
 static void LogBook(GameState s,long[] x,int index,string title,string details){
  if(x[index]>=0&&s.Narratives.Instances.TryGetValue((int)x[index],out var i))
   NarrativeSystem.Journal(s,i,title,details);
 }
 static void Deliver(GameState s,short owner,int destination){
  if(owner<0||!s.Players.TryGetValue(owner,out var p)||destination!=p.HomeHex)return;
  var x=Cabinet(s,owner);x[Receipts]++;
  if(x[Bill]!=2||x[Due]<=0||s.GameTick>x[Due])return;
  x[Delivered]++;if(x[Delivered]<2){LogBook(s,x,AirStory,"First shipment","One of two consignments received at the capital.");return;}
  x[Due]=0;x[LastResult]=3;Mood(s,owner,x,36);
  LogBook(s,x,AirStory,"Contract honoured","Both consignments arrived. The refinery returned to full service. Confidence rose.");
 }
 public static void Govern(GameState s){
  if(s.GameTick<0)return;
  UpdateFronts(s);PortDay(s);IndustrialDay(s);EmbassyDay(s);BureauDay(s);
  bool muster=false;
  foreach(short owner in s.Players.Keys){
   var p=s.Players[owner];if(!Eligible(s,owner))continue;
   var x=Cabinet(s,owner);
   if(p.IsAI&&x[Bill]==2&&x[Due]>s.GameTick&&s.GameTick%24==owner%24)CharterShips(s,owner,true);
   if(x[154]==0)WatchColony(s,owner,0);
   if(x[LastMonth]==s.GameTick/60&&(x[NextReview]==0||s.GameTick<x[NextReview])&&(x[Due]==0||s.GameTick<x[Due]))continue;
   if(s.Politics.TryGetValue(owner,out var pol)){
    if(x[FoundingForm]<0)x[FoundingForm]=pol.Form;
    if(x[FoundingForm]!=pol.Form){x[Office]=pol.Form==0?3:pol.Form==1?2:1;x[FoundingForm]=pol.Form;}
    if(x[Chair]!=pol.RulerId){if(x[Chair]>=0)x[Assembly]++;x[Chair]=pol.RulerId;}
   }
   if(x[LastMonth]!=s.GameTick/60){
    muster=true;Audit(s,owner,x);x[110]=p.Approval;x[111]=p.EnergyIncome-p.EnergyExpense;x[112]=p.AlloyIncome-p.AlloyExpense;
    x[114]=0;foreach(int f in s.FleetMembers.Keys)if(s.fleetStore.ReadFleetOwner(f)==owner&&CombatIntel.FleetInCombat(s,f)){x[114]=1;break;}
    x[LastMonth]=s.GameTick/60;SeatsFor(s,owner,x);Convention(s,owner,x);PolicyReview(s,owner,x);
    if(x[PlanType]>0)Measure(s,owner,x);
   }
   if(x[Due]>0&&s.GameTick>=x[Due]){
    x[Due]=0;bool partial=x[Delivered]>0;
    x[LastResult]=partial?2:1;x[FailureCode]=p.EnergyIncome<p.EnergyExpense&&p.Energy<12?1:2;
    Mood(s,owner,x,partial?-18:-48);
    LogBook(s,x,AirStory,"Charter overdue",(partial?"Only one tanker arrived. ":"No tankers arrived. ")+(x[FailureCode]==1?"The power budget ran dry.":"Check the route and delivery escorts.")+" Confidence fell.");
   }
   if(x[PlanType]>0&&s.GameTick>=x[NextReview])Review(s,owner,x);
  }
  if(muster){ServiceLog(s);foreach(short o in s.Players.Keys)if(o>=0&&!s.Players[o].IsAI&&Ledger(s.CombatControl).TryGetValue(~o,out var office))Muster(s,o,office,0);}
 }
}
