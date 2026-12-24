using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // Stream identity is (birth, recipient). Preserve monotonic totals per
 // category and per site rather than growing one archive row per shot.
 const int Bulletin=24,NoticeWidth=48,SerialNo=1,DateSent=2,LastSite=3,LastCause=4,LastAmount=5,
  ActionLoss=6,PrisonerLoss=7,AirRaidDeaths=8,Distress=9,WorksLoss=10,
  Reopened=11,LocalReceipt=12,FieldShortage=13,Overrun=14,Regained=15,Rebellion=16,
  TakenSite=17,Relieved=18,Flight=19,SiteHarm=20,SiteReceipts=34;
 const int Notices=292,GroundDead=293,Interned=294,PopulationDead=295,Disturbed=296,
  MissedLoads=297,OccupiedCount=298,CompletedRelief=299,Conciliation=300,LastAppeal=301;
 public static int[] Returns(GameState s,short o,int p)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Bulletin,p,o));
 static void CheckBulletin(int[] r,int seed){
  if(r[0]!=seed||r[SerialNo]<=0||(uint)r[LastSite]>=Sites||r[LastCause]<ActionLoss||r[LastCause]>Flight)
   throw new InvalidDataException("Invalid provincial return");
  for(int j=1;j<NoticeWidth;j++)if(r[j]<0)throw new InvalidDataException("Provincial totals");
 }
 static void Notice(GameState s,int p,int node,short o,int kind,int amount){
  if(amount<=0||!Eligible(s,o))return;
  var r=Returns(s,o,p);
  if(r==null){
   r=new int[NoticeWidth];r[0]=LayoutSeed(s,p,0);
   Galaxy(s.CombatControl).Add(Key(Bulletin,p,o),r);
  }
  var x=Cabinet(s,o);
  r[SerialNo]=checked((int)++x[Notices]);r[DateSent]=s.GameTick;r[LastSite]=node;r[LastCause]=kind;r[LastAmount]=amount;
  r[kind]=checked(r[kind]+amount);
  if(kind==WorksLoss)r[SiteHarm+node]+=amount;
  if(kind==LocalReceipt)r[SiteReceipts+node]+=amount;
  int weight=0;
  switch(kind){
   case ActionLoss:x[GroundDead]+=amount;weight=amount;break;
   case PrisonerLoss:x[Interned]+=amount;weight=amount;break;
   case AirRaidDeaths:x[PopulationDead]+=amount;weight=amount*12;break;
   case Distress:x[Disturbed]+=amount;weight=amount/3;break;
   case FieldShortage:x[MissedLoads]+=amount;weight=2*amount;break;
   case Overrun:x[OccupiedCount]+=amount;weight=50;break;
   case Reopened:case Regained:case Relieved:x[CompletedRelief]+=amount;weight=-amount;break;
  }
  if(weight!=0){
   x[Conciliation]=Math.Clamp(Outstanding(s,x)+weight,0L,240L);
   x[LastAppeal]=s.GameTick;
  }
 }
 static long Outstanding(GameState s,long[] x)=>Math.Max(0L,x[Conciliation]-Math.Max(0L,s.GameTick-x[LastAppeal])/3);
 public static int PeaceInterest(GameState s,short o){
  var live=s.AiViewBase??s;
  return Ledger(live.CombatControl).TryGetValue(~o,out var x)?(int)Math.Max(Outstanding(live,x)/10,x[PartyPressure]/4):0;
 }
 internal static int SeekTerms(int threshold,AiContext ctx)=>threshold-PeaceInterest(ctx.State,ctx.Pid);
 // Native strikes can kill population and troops or take control. Measure
 // the actual deltas, including native clamps and surrender, after resolution.
 internal static void Debrief(GameState s,ref BombardOrder order){
  int p=order.Planet;var b=ArmyAt(s,p);if(b==null||b[28]==0)return;
  var ps=s.planetStore;short o=(short)(b[28]-1);int n=b[27];
  int hurt=b[24]-ps.ReadHappiness(p),lost=b[25]-ps.ReadPopulation(p),men=b[26]-ps.ReadGarrisonTroops(p);
  Array.Clear(b,24,5);
  Notice(s,p,n,o,Distress,hurt);Notice(s,p,n,o,AirRaidDeaths,lost);Notice(s,p,n,o,ActionLoss,men);
  b[CivilHarm]+=Math.Max(0,hurt);
  if(b[Invader]<0)FrontAt(s,p)[LostDefenders]+=Math.Max(0,men);
 }
}
