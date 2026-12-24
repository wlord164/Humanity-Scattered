using System;
using Core.Simulation;

public static partial class Navy {
 // Public consent is national. ORION still owns each war's exhaustion,
 // fleet losses and peace constraints. A loss enters the national roll
 // through its cumulative counter once, even in a multi-front war.
 const int RollMonth=366,ServiceBase=367,CivilBase=368,SupplyBase=369,InvasionBase=370,
  ReliefBase=371,ServicePain=372,CivilPain=373,SupplyPain=374,OccupiedPain=375,
  LongWar=376,RollRelief=377,LongMonths=378,Conflicts=379,RollSerial=380,
  AidPayments=381,AidUntil=382,RollControl=383;
 static long Additional(long[] x,int key,long now){
  long extra=Math.Max(0,now-x[key]);x[key]=now;return extra;
 }
 static bool HomeAction(GameState s,short o,int p,long[] x,int act){
  if(act==1)return AssemblyAction(s,o,4,x);
  if(act==2)return RepairContract(s,o,p);
  if(act==3){x[SupplyPolicy]=1-x[SupplyPolicy];return true;}
  if(act!=0||x[AidUntil]>s.GameTick||x[PartyPressure]<8)return false;
  var nation=s.Players[o];if(nation.Energy<24||nation.Food<8)return false;
  nation.Energy-=24;nation.Food-=8;s.Players[o]=nation;
  x[AidUntil]=s.GameTick+180;x[AidPayments]++;return true;
 }
 static void HomeReview(GameState s,short o,long[] x){
  int stamp=1+s.GameTick/60;if(x[RollMonth]>=stamp)return;
  x[RollMonth]=stamp;
  int wars=0,months=0,held=0;
  foreach(var w in s.Wars.Values)if(w.Attacker==o||w.Defendant==o){
   wars++;months=Math.Max(months,(s.GameTick-w.StartTick)/60);
  }
  if(wars>0)foreach(var q in s.PlanetOccupiers)if(q.Value!=o&&s.planetStore.Owner[q.Key]==o)held++;
  x[Conflicts]=wars;x[LongMonths]=months;x[RollControl]=held;
  long soldiers=Additional(x,ServiceBase,x[PersonnelDead]+x[GroundLosses]+x[Prisoners]+x[GroundDead]+x[Interned]);
  long families=Additional(x,CivilBase,12*(x[PopulationDead]+x[MissingPeople])+x[Disturbed]/3);
  long supply=Additional(x,SupplyBase,x[MissedLoads]+x[FreightSunk]+x[FoodMissing]);
  long lost=Additional(x,InvasionBase,x[OccupiedCount]);
  long work=Additional(x,ReliefBase,x[CompletedRelief]);
  x[RollSerial]=x[Notices];
  long calm=work==0?0:Math.Min(6,1+work/8);
  if(x[AidUntil]>s.GameTick)calm+=2;
  if(x[ReliefUntil]>s.GameTick)calm++;
  x[RollRelief]=calm;
  int fade=wars==0?4:1;
  x[ServicePain]=Math.Clamp(Math.Max(0,x[ServicePain]-fade)+(soldiers+5)/6-calm,0,32);
  x[CivilPain]=Math.Clamp(Math.Max(0,x[CivilPain]-fade)+(families+1)/2-calm,0,28);
  x[SupplyPain]=Math.Clamp(Math.Max(0,x[SupplyPain]-fade)+(supply+1)/2-calm,0,18);
  x[OccupiedPain]=Math.Clamp(Math.Max(0,x[OccupiedPain]-fade)+lost*9-calm,0,16);
  x[LongWar]=Math.Min(20,months/3);
  long before=x[PartyPressure];
  x[PartyPressure]=Math.Min(100,x[ServicePain]+x[CivilPain]+x[SupplyPain]+Math.Max(x[OccupiedPain],Math.Min(16,held*6))+x[LongWar]);
  // Apply only the change in pressure bands. Remaining at the limit
  // cannot keep consuming approval or trigger a chain of revolts.
  int bands=(int)(before/10-x[PartyPressure]/10);
  if(bands!=0)Mood(s,o,x,6*bands);
  if(before<40&&x[PartyPressure]>=40)
   NotificationCenter.Push(o,"War losses are turning the assembly against the government. See the home front in Cabinet.",NotificationCenter.Severity.Warning);
  var n=s.Players[o];
  if(n.IsAI&&x[PartyPressure]>=28&&n.Energy>=80&&n.Food>=32)HomeAction(s,o,n.HomeWorldPlanetId,x,0);
 }
 static void HomePage(GameState s,short o,int p,long[] x,string[] a){
  a[0]="THE HOME FRONT    /    "+x[PartyPressure]+"% public pressure";
  a[1]="Family allowances";a[2]="Regional relief";a[3]="Repair here";a[4]="Convoy orders";
  a[9]="Open wars "+x[Conflicts]+"     Longest "+x[LongMonths]+" months     Duration cost "+x[LongWar]+"/20";
  a[10]="Service "+x[ServicePain]+"/32     Dead "+(x[PersonnelDead]+x[GroundLosses]+x[GroundDead])+"     Captured "+(x[Prisoners]+x[Interned]);
  a[11]="Civilians "+x[CivilPain]+"/28     Population lost "+x[PopulationDead]+"     Missing passengers "+x[MissingPeople];
  a[12]="Supply "+x[SupplyPain]+"/18     Short "+x[MissedLoads]+"     Freight lost "+(x[FreightSunk]+x[FoodMissing]);
  a[13]="Occupation "+Math.Max(x[OccupiedPain],Math.Min(16,x[RollControl]*6))+"/16     Held "+x[RollControl]+"     Overruns "+x[OccupiedCount];
  a[14]="Field returns through #"+x[RollSerial]+"     Relief "+x[CompletedRelief]+"     Recovery last month "+x[RollRelief];
  var r=Returns(s,o,p);
  a[15]=r==null?"No local return.":"Local #"+r[SerialNo]+"   Site "+(r[LastSite]+1)+"   Civilian deaths "+r[AirRaidDeaths]+"   Short "+r[FieldShortage]+"   Occupied "+r[Overrun];
  a[16]="Confidence "+x[Standing]+"     Peace pressure "+PeaceInterest(s,o)+"     Each 10 points costs 2 confidence.";
  a[17]="Family aid costs 24 energy and 8 food for 3 months at 8+ pressure.";
  a[18]="Aid left "+Math.Max(0,x[AidUntil]-s.GameTick)+" ticks     Local relief 30 energy for 6 months.";
  a[19]="Restored works, relief troops and aid ease pressure at the next review.";
  a[20]="Damage repair costs 1 energy and 1 alloy per 5. Protect civilian routes.";
  a[21]="Convoys     /     "+(x[SupplyPolicy]==1?"Divert when blocked":"Wait when blocked");
  a[22]="Peace speeds recovery. War records retain the original losses.";
 }
}
