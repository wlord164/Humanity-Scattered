using System;
using System.Collections.Generic;
using Core.Common.Player;
using Core.Simulation;

public static partial class Navy {
 // Three legislative caucuses draw their votes from the existing regional
 // apportionment. They affect candidates only in a constitutional ballot.
 const int Mandates=334,Whip=337,GuardUntil=338,LastFloor=339,Bonds=340,
  Liability=341,DefeatedPlots=342,SuccessfulPlots=343,LeftState=344,BirthTick=345,
  CivilOrigin=346,InsurgentShips=347,Amnesty=348,AssemblyVote=349,RegionalTension=350,
  PartyPressure=351,BlocBalance=352,ReturnCount=355,Serviced=356,Revolution=357,
  LastPetition=358,ReliefUntil=359,Successions=360,LastInvestiture=361,ParliamentOpen=362;
 static void Bench(GameState s,short o,long[] x){
  for(int k=0;k<3;k++)x[Mandates+k]=0;
  for(int j=0;j<x[ProvinceCount];j++)x[Mandates+(j<4?2:j<8?0:1)]+=x[Seats+j];
  var p=s.Players[o];
  int anger=0;
  if(activeFronts.TryGetValue(s.CombatControl,out var fronts))foreach(int id in fronts)
   if(s.planetStore.Owner[id]==o)anger+=ProvincialCost(s,o,id);
  x[RegionalTension]=Math.Min(100,anger);
  x[BlocBalance]=Math.Clamp(50+(p.AlloyIncome-p.AlloyExpense)/2-x[Misses]*3,0,100);
  x[BlocBalance+1]=Math.Clamp(50+x[ProtectedRuns]-x[RouteClosures]-x[MissingPeople]*3-x[RegionalTension]/3,0,100);
  x[BlocBalance+2]=Math.Clamp(50+x[Standing]/3-PeaceInterest(s,o)-x[PartyPressure]/4,0,100);
 }
 static int ProvincialCost(GameState s,short o,int p){
  var b=ArmyAt(s,p);var r=Returns(s,o,p);int pressure=0;
  if(OccupationRules.PlanetController(s,p)!=o)pressure+=24;
  if(b!=null)pressure+=b[LocalRevolt]/4+(b[Invader]>=0?10:0)+Math.Min(18,(b[CellDamage]-b[Refitted])/4);
  if(r!=null&&s.GameTick-r[DateSent]<720)pressure+=Math.Min(18,r[Flight]*5+r[FieldShortage]/2);
  return Math.Clamp(pressure,0,80);
 }
 internal static FactionRules.Measure ProvincialStrength(FactionRules.Measure m,GameState s,short o){
  var live=s.AiViewBase??s;if(!Ledger(live.CombatControl).TryGetValue(~o,out var x))return m;
  for(int i=0;i<m.Colonies.Count;i++){
   var col=m.Colonies[i];int p=col.Item1,pole=col.Item2;
   int pressure=ProvincialCost(live,o,p)+(int)x[PartyPressure]/4-(x[ReliefUntil]>s.GameTick?12:0);
   if(pressure==0)continue;
   long n=Math.Max(1,s.planetStore.ReadPopulation(p));
   m.Distance[pole]=Math.Max(0L,m.Distance[pole]+n*pressure*2);
   m.Colonies[i]=(p,pole,Math.Clamp(col.Item3+pressure*3,1,1000));
   if(p==m.Capital)m.CapitalLean[pole]=Math.Clamp(m.CapitalLean[pole]+pressure,0,1000);
  }
  return m;
 }
 internal static int CaucusSupport(int baseScore,GameState s,short o,PoliticsState ps,int index){
  var live=s.AiViewBase??s;
  if(baseScore==int.MinValue||ps.ElKind==0||(uint)index>=3||!Ledger(live.CombatControl).TryGetValue(~o,out var x))return baseScore;
  int candidate=PoliticsRules.CandidateId(ps,index);
  if(candidate<0)return baseScore;
  int support=0;
  for(int k=0;k<3;k++){
   int weight=(int)(x[Mandates+k]*100/Math.Max(1L,x[Terms+1]));
   int share=(int)x[BlocBalance+k]-50;
   if(x[Whip]==k+1)share+=18;
   if(candidate==ps.RulerId)support+=weight*share;
   else if((candidate%3)==k)support+=weight*(20-share);
  }
  if(candidate==ps.RulerId)support+=((int)x[Standing]-50)*35-(int)(x[RegionalTension]+x[PartyPressure])*20;
  return baseScore+Math.Clamp(support/120,-45,45);
 }
 internal static void Investiture(GameState s,short o,PoliticsState ps){
  if(!Eligible(s,o)||!Ledger(s.CombatControl).TryGetValue(~o,out var x))return;
  if(x[LastInvestiture]>0&&x[LastInvestiture]!=ps.RulerId+1){x[Successions]++;x[Whip]=0;}
  x[LastInvestiture]=ps.RulerId+1;
 }
 internal static bool ResistCoup(GameState s,short o,FactionRecord f){
  var x=Cabinet(s,o);int p=s.Players[o].HomeWorldPlanetId;
  int guards=(uint)p<(uint)s.nextPlanetId&&OwnPlot(s,p,o)?Math.Min(150,s.planetStore.ReadGarrisonTroops(p)):0;
  int protection=(int)x[Standing]*4+guards+(x[GuardUntil]>s.GameTick?650:0);
  if(protection>=f.Strength/2+f.CapitalSupport/3){
   x[DefeatedPlots]++;x[GuardUntil]=0;Mood(s,o,x,12);
   FactionRules.Quieten(s,f,"A bid for power by the {0} has failed.",o);
   return true;
  }
  x[SuccessfulPlots]++;x[Whip]=0;x[Standing]=32;x[GuardUntil]=0;
  if(s.Politics.TryGetValue(o,out var ps)){
   ps.ElKind=0;ps.ElEndTick=-1;ps.Cand0=ps.Cand1=ps.Cand2=ps.Backed=ps.Smeared=-1;ps.BackTier=0;
  }
  return false;
 }
 static void ShareFunds(ref int parent,ref int child,int percent){
  child=(int)(Math.Max(0L,parent)*percent/100);parent-=child;
 }
 // Split existing stores and debt at the transfer. Native mobilization
 // issues hulls. Their immediate cost is charged against the new state.
 internal static short Secession(short rebel,GameState s,short o){
  if(rebel<0||!s.Uprisings.TryGetValue(rebel,out var rising))return rebel;
  var x=Cabinet(s,o);var y=Cabinet(s,rebel);
  if(y[CivilOrigin]>0)return rebel;
  var a=s.Players[o];var b=s.Players[rebel];
  long moved=Population(s,rebel),left=Population(s,o);
  int percent=(int)Math.Clamp(100*moved/Math.Max(1,moved+left),5L,80L);
  ShareFunds(ref a.Energy,ref b.Energy,percent);ShareFunds(ref a.Minerals,ref b.Minerals,percent);
  ShareFunds(ref a.Alloy,ref b.Alloy,percent);ShareFunds(ref a.Food,ref b.Food,percent);
  y[Liability]=x[Liability]*percent/100;x[Liability]-=y[Liability];
  int total=0;
  for(int i=0;i<s.nextUnitID;i++)if(s.unitStore.Owner[i]==rebel&&s.unitStore.ReadCurrentHealth(i)>0)total++;
  y[InsurgentShips]=total;int cost=total*20,paid=Math.Min(cost,b.Alloy);b.Alloy-=paid;
  y[Liability]+=2*(cost-paid);y[Bonds]+=2*(cost-paid);
  s.Players[o]=a;s.Players[rebel]=b;
  y[CivilOrigin]=o+1;y[BirthTick]=s.GameTick;x[LeftState]=rebel+1;
  y[Standing]=45;y[Office]=s.Politics.TryGetValue(rebel,out var ps)?ps.Form==0?3:ps.Form==1?2:1:0;
  SeatsFor(s,o,x);SeatsFor(s,rebel,y);Bench(s,o,x);Bench(s,rebel,y);
  ReviewRoster(s);
  return rebel;
 }
 internal static void CivilSettlement(GameState s,short rebel,UprisingState u,bool independent){
  short o=u.Origin;if(!s.Players.TryGetValue(o,out var a)||!s.Players.TryGetValue(rebel,out var b))return;
  var x=Cabinet(s,o);var y=Cabinet(s,rebel);
  x[LeftState]=0;x[Amnesty]=0;
  if(!independent&&y[CivilOrigin]==o+1){
   a.Energy+=b.Energy;a.Food+=b.Food;a.Alloy+=b.Alloy;a.Minerals+=b.Minerals;
   b.Energy=b.Food=b.Alloy=b.Minerals=0;
   x[Liability]+=y[Liability];y[Liability]=0;x[ReturnCount]++;
   s.Players[o]=a;s.Players[rebel]=b;
   // Finish precedes the next monthly victory check. Close the sovereign
   // slot now so its legislature cannot reconvene in that interval.
   if(!b.IsDefeated&&!s.Subjects.ContainsKey(rebel)&&VictorySystem.SystemsOwned(s,rebel)==0){
    bool afloat=false;
    for(int i=0;i<s.nextUnitID;i++)if(s.unitStore.Owner[i]==rebel&&s.unitStore.ReadCurrentHealth(i)>0){afloat=true;break;}
    if(!afloat)new VictorySystem(new Core.Fleet.FleetSystem(s,false)).MarkDefeated(s,rebel);
   }
   Array.Clear(y,Seats,48);y[ProvinceCount]=0;Array.Clear(y,Mandates,3);
   if(s.Politics.TryGetValue(rebel,out var ps)){ps.ElKind=0;ps.Cand0=ps.Cand1=ps.Cand2=-1;ps.ElEndTick=-1;}
  }
  y[CivilOrigin]=0;SeatsFor(s,o,x);Bench(s,o,x);ReviewRoster(s);
 }
 static bool ProposeUnion(GameState s,short o,short rebel){
  if(!s.Uprisings.TryGetValue(rebel,out var u)||u.Origin!=o||!u.TermsOpen||!Eligible(s,o)||!Eligible(s,rebel)||
   !s.Players[rebel].IsAI||s.GameTick-u.StartTick<120)return false;
  var a=s.Players[o];var x=Cabinet(s,o);var y=Cabinet(s,rebel);
  if(a.Energy<80||x[Standing]<35||y[Standing]>30&&y[Liability]<120&&PeaceInterest(s,rebel)<12)return false;
  // A reunion demobilises the rebel formations through the same settlement
  // as military capitulation. It never recreates them in the parent navy.
  a.Energy-=80;s.Players[o]=a;
  UprisingRules.Defeat(s,rebel,u);Mood(s,o,x,15);return true;
 }
 static bool AssemblyAction(GameState s,short o,int act,long[] x){
  var nation=s.Players[o];
  if(act==7)return ProposeUnion(s,o,UprisingRules.Against(s,o));
  if(x[LastFloor]>s.GameTick)return false;
  int cost=act<3?12:act==3?45:act==4?30:act==6?(int)Math.Min(60,x[Liability]):0;
  if(nation.Energy<cost||act==6&&cost==0)return false;
  switch(act){
   case 0:case 1:case 2:x[Whip]=act+1;break;
   case 3:x[GuardUntil]=s.GameTick+360;Mood(s,o,x,-9);break;
   case 4:x[ReliefUntil]=s.GameTick+360;Mood(s,o,x,15);break;
   case 5:if(x[Liability]>=360)return false;x[Liability]+=72;x[Bonds]+=72;nation.Energy+=60;break;
   case 6:x[Liability]-=cost;x[Serviced]+=cost;break;
   default:return false;
  }
  if(act==3||act==4)nation=s.Players[o];
  nation.Energy-=cost;s.Players[o]=nation;x[LastFloor]=s.GameTick+60;return true;
 }
 // A prolonged collapse can call a constituent convention. No emergency
 // process can overrule a live ballot or install a forbidden constitution.
 const int CrisisMonths=363,ConstituentGrace=364;
 static void ConstituentVote(GameState s,short o,long[] x){
  if(!s.Politics.TryGetValue(o,out var ps)||x[ConstituentGrace]>s.GameTick)return;
  var nation=s.Players[o];
  if(x[Standing]>20||nation.Stability>=300||x[RegionalTension]+x[PartyPressure]<30||
     x[ReliefUntil]>s.GameTick||x[ParliamentOpen]!=0||ps.ReformPhase!=0){
   x[CrisisMonths]=Math.Max(0,x[CrisisMonths]-1);return;
  }
  if(++x[CrisisMonths]<3){
   NotificationCenter.Push(o,"Districts demand a new constitution. Fund regional relief or restore confidence.",NotificationCenter.Severity.Warning);return;
  }
  int chosen=-1,weight=-1;
  for(int j=0;j<PoliticsTables.Presets.Length;j++){
   if(PoliticsRules.Block(s,o,(int)DomesticActionId.StartReform,j,0,true)!=null)continue;
   int score=PoliticsRules.FormDistance(ps,j)*10+(j==9+nation.FactionId?5:0);
   if(score>weight){weight=score;chosen=j;}
  }
  if(chosen<0)return;
  PoliticsRules.Execute(s,o,(int)DomesticActionId.StartReform,chosen,0,true);
  if(ps.ReformPhase==0)return;
  x[Revolution]++;x[CrisisMonths]=0;x[ConstituentGrace]=s.GameTick+1440;
  x[Whip]=0;x[Standing]=36;x[Liability]+=45;x[Bonds]+=45;
  NotificationCenter.Push(o,"A popular revolution has convened a constituent assembly. The new charter enters the reform timetable.",NotificationCenter.Severity.Warning);
 }
 static void Convention(GameState s,short o,long[] x){
  HomeReview(s,o,x);Bench(s,o,x);
  if(s.Politics.TryGetValue(o,out var ps)){
   x[ParliamentOpen]=ps.ElKind;x[LastInvestiture]=ps.RulerId+1;
  }
  ConstituentVote(s,o,x);
  short rival=UprisingRules.Against(s,o);x[LeftState]=rival+1;
  var nation=s.Players[o];
  if(x[Liability]>0){
   int n=(int)Math.Min(x[Liability],Math.Min(6,Math.Max(0,nation.Energy/10)));
   x[Liability]-=n;x[Serviced]+=n;nation.Energy-=n;s.Players[o]=nation;
   if(n==0)Mood(s,o,x,-3);
  }
  if(!nation.IsAI)return;
  if(rival>=0&&ProposeUnion(s,o,rival))return;
  if(x[RegionalTension]>30&&x[ReliefUntil]<=s.GameTick&&nation.Energy>=90)AssemblyAction(s,o,4,x);
  else if(x[Standing]<35&&x[GuardUntil]<=s.GameTick&&nation.Energy>=60)AssemblyAction(s,o,3,x);
  else if(nation.Energy<12&&nation.EnergyExpense>nation.EnergyIncome&&x[Liability]<150)AssemblyAction(s,o,5,x);
  else if(x[ParliamentOpen]>0&&x[Whip]==0&&nation.Energy>60){
   int favourite=HomeBloc(x),best=favourite;
   for(int k=0;k<3;k++)if(x[Mandates+k]>x[Mandates+best]+(best==favourite?x[Terms+1]/10:0))best=k;
   AssemblyAction(s,o,best,x);
  }
 }

 static void AssemblyPage(GameState s,short o,long[] x,string[] a){
  a[0]="THE ASSEMBLY    /    "+OfficeName(x[Office]);
  a[1]="Back refiners";a[2]="Back carriers";a[3]="Back shipyards";a[4]="Fund capital guard";
  a[5]="Fund local relief";a[6]="Issue bonds";a[7]="Retire debt";a[8]="Offer reunion";
  a[9]="CONFIDENCE "+x[Standing]+"     •     "+(x[ParliamentOpen]==0?"No ballot open":"Succession ballot in progress")+"     •     Changes of ruler "+x[Successions];
  for(int k=0;k<3;k++)a[10+k]=("Refinery districts|Freight delegates|Naval yards".Split('|')[k])+"     "+x[Mandates+k]+" seats     Support "+x[BlocBalance+k]+"%"+(x[Whip]==k+1?"     + endorsed":"");
  a[13]="FLOOR BUSINESS     /     "+x[Misses]+" missed reviews     Provincial tension "+x[RegionalTension];
  a[14]="Backing a caucus costs 12 energy. Delegates influence bills and ballots.";
  a[15]="Guard 45 energy for six months. Regional relief 30. One vote per month.";
  a[16]="SECURITY     /     Guard "+Math.Max(0,x[GuardUntil]-s.GameTick)+" ticks     Relief "+Math.Max(0,x[ReliefUntil]-s.GameTick)+" ticks";
  a[17]="Coups blocked "+x[DefeatedPlots]+"     Coups won "+x[SuccessfulPlots]+"     Reunions "+x[ReturnCount]+"     Revolutions "+x[Revolution]+"     Crisis "+x[CrisisMonths]+"/3";
  a[18]="Debt "+x[Liability]+"     Serviced "+x[Serviced]+"     Issue 60 for 72 due. Retire up to 60.";
  a[19]="Without servicing, arrears reduce confidence. Automatic payment up to 6 monthly.";
  a[20]=x[LeftState]>0?"Civil war with empire "+(x[LeftState]-1):"No secession war at home.";
  a[21]="Reunion needs two months, 80 energy, confidence and a willing breakaway.";
  a[22]="The opposition disbands its forces and returns territory, reserves and debt.";
 }
}
