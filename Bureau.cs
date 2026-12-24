using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 const int Assignment=35,FieldDispatch=36,ResearchLead=37,ServiceView=38;
 const int SpyTaskId=0,SpyDestination=1,SpySeal=2,BeganTask=3,DueTask=4,TicketNo=5,Prospect=6,Peril=7,
  Outcome=8,Discovered=9,RestUntil=10,Choice=11,LinkNo=12,Counterseal=13,NetworkSeq=14,
  EffectSize=15,InsideUntil=16,LastProgramme=17,LastAims=18,TargetStanding=19;
 const int PlanetSeal=0,TargetState=1,SeenTick=2,ValidUntil=3,Trust=4,MenSeen=5,PlantsSeen=6,
  PeopleSeen=7,OpenBranch=8,CutsSeen=9,LineSurvey=10,PointSurvey=11,ReportNumber=12,LocalHex=13;
 static int[] CaseFile(GameState s,short o,short target)=>Galaxy((s.AiViewBase??s).CombatControl).GetValueOrDefault(Key(Assignment,target,o));
 static int[] FieldCopy(GameState s,short o,int p){
  if(o<0)return null;
  var live=s.AiViewBase??s;
  var r=Galaxy(live.CombatControl).GetValueOrDefault(Key(FieldDispatch,p,o));
  return r!=null&&r[ValidUntil]>s.GameTick&&r[PlanetSeal]==LayoutSeed(live,p,0)?r:null;
 }
 static void InspectBureau(GameState s,long key,int[] r){
  int id=(int)key;
  if(key>>48==Assignment){
   if(id>=511||r[SpyTaskId]<3||r[SpyTaskId]>7||(uint)r[SpyDestination]>=(uint)s.nextPlanetId||r[TicketNo]<0||
    (uint)r[Prospect]>100||(uint)r[Peril]>100||(uint)r[Outcome]>5||r[LinkNo]<-1||r[LinkNo]>=LineLimit)
    throw new System.IO.InvalidDataException("Foreign assignment");
  }else if(key>>48==FieldDispatch){
   if((uint)id>=(uint)s.nextPlanetId||(uint)r[TargetState]>=511||(uint)r[Trust]>100||r[SeenTick]<0||
    r[ValidUntil]-r[SeenTick]!=180||r[MenSeen]<0||r[PlantsSeen]<0||r[LocalHex]!=s.planetStore.HexIndex[id])
    throw new System.IO.InvalidDataException("Agent report");
  }else if(r[0]<1||r[1]<0)throw new System.IO.InvalidDataException("Research lead");
 }
 static int Confidence(GameState s,int[] r)=>Math.Max(0,r[Trust]-(s.GameTick-r[SeenTick])/4);
 static int[] NetworkSummary(GameState s,short o,short t){
  if(Galaxy(s.CombatControl).TryGetValue(Key(ServiceView,t,o),out var seen))return seen;
  var n=EspionageRules.Network(s,o,t);
  var a=new int[10];a[0]=n?.Deployed==true?1:0;a[1]=n?.Infiltration??0;a[2]=n?.Heat??0;a[3]=n?.RecoveryUntil??0;
  a[4]=n?.LastPaidTick??-1;a[5]=s.Espionage.Agencies.GetValueOrDefault(o)?.CounterUntil??0;
  a[6]=EspionageRules.EnergyCost(s,o,SpyAssignment.Deploy);a[7]=EspionageRules.InfluenceCost(s,o,SpyAssignment.Deploy);
  a[8]=EspionageRules.EnergyCost(s,o,SpyAssignment.Counterintelligence);a[9]=EspionageRules.InfluenceCost(s,o,SpyAssignment.Counterintelligence);
  return a;
 }
 static bool BusyNetwork(GameState s,short o,short to){
  var task=CaseFile(s,o,to);return task!=null&&task[Outcome]==0;
 }
 static bool SpyOrder(GameState s,short o,short t,int act){
  var n=EspionageRules.Network(s,o,t);
  var work=act==0?SpyAssignment.Deploy:act==1?SpyAssignment.Recall:SpyAssignment.Counterintelligence;
  return EspionageSystem.Execute(s,new Command{Owner=o,TargetPlayerId=t,DistrictType=(int)work,QueueIndex=0,EntityId=-1,Param=n?.Revision??0});
 }
 static int SpyFee(int act)=>act switch{3=>12,4=>26,5=>36,6=>20,_=>14};
 static int RequiredAccess(int act)=>act switch{3=>120,4=>300,5=>400,6=>240,_=>180};
 static bool ForeignTask(GameState s,short o,int t,int p,int act){
  if((uint)act>=8||!Eligible(s,o)||!Surveyed(s,p,o))return false;
  if(act==2)return SpyOrder(s,o,o,act);
  if((uint)t>=511||!Met(s,o,(short)t))return false;
  short target=(short)t;
  if(act<2)return SpyOrder(s,o,target,act);
  var n=EspionageRules.Network(s,o,target);var prior=CaseFile(s,o,target);
  if(n==null||!n.Deployed||n.Assignment!=SpyAssignment.Gather||n.LastPaidTick<0||s.GameTick-n.LastPaidTick>60||
   n.Infiltration<RequiredAccess(act)||n.Heat>=70||prior!=null&&(prior[Outcome]==0||prior[RestUntil]>s.GameTick)||
   s.Espionage.NextSequence>=int.MaxValue-1)return false;
  var client=s.Players[o];int cost=SpyFee(act);
  if(client.Energy<cost||client.Influence<2)return false;
  bool local=act==3||act==4;
  if(local&&(!ReportedDistrict(s,o,target,p)||OwnPlot(s,p,o)))return false;
  var report=FieldCopy(s,o,p);
  if(act==4&&(report==null||report[TargetState]!=target||Confidence(s,report)<45||report[LineSurvey]<0))return false;
  if(act>=4){
   if((s.Espionage.Agencies.GetValueOrDefault(target)?.HostileProtectedUntil??0)>s.GameTick)return false;
   foreach(var net in s.Espionage.Networks.Values)if(net.Target==target&&net.Deployed&&
     (EspionageRules.Harmful(net.Assignment)||BusyNetwork(s,net.Owner,target)))return false;
  }
  var r=new int[20];
  if(prior!=null)Array.Copy(prior,InsideUntil,r,InsideUntil,4);
  r[SpyTaskId]=act;r[SpyDestination]=p;r[SpySeal]=LayoutSeed(s,p,0);r[BeganTask]=s.GameTick;r[DueTask]=s.GameTick+36;
  r[TicketNo]=s.Espionage.NextSequence++;r[NetworkSeq]=n.Sequence;
  r[Prospect]=Math.Clamp(61+n.Infiltration/28+n.Experience*2-(act==5?14:act==4?8:0),20,96);
  r[Peril]=Math.Clamp((act==3?5:16)+n.Heat/2-n.Experience,2,75);
  r[LinkNo]=act==4?report[LineSurvey]:-1;r[Counterseal]=act==4?report[ReportNumber]:0;
  n.Infiltration-=RequiredAccess(act)/2;n.Heat=Math.Min(100,n.Heat+(act==3?8:18));n.Revision++;
  client.Energy-=cost;client.Influence-=2;s.Players[o]=client;
  Galaxy(s.CombatControl)[Key(Assignment,target,o)]=r;
  return true;
 }
 // Only an actual survey identifying a colony, an existing report or a
 // public occupation is a valid target selector. No hidden unit search.
 static bool ReportedDistrict(GameState s,short o,short target,int p){
  int h=s.planetStore.HexIndex[p];var copy=FieldCopy(s,o,p);
  if(copy!=null&&copy[TargetState]==target)return true;
  if(s.planetStore.Owner[p]==o&&OccupationRules.PlanetController(s,p)==target)return true;
  if(!s.StrategicIntelligence.Empires.TryGetValue(o,out var intel)||!intel.Surveys.Contains(h))return false;
  if(!((IReadOnlyDictionary<int,SystemObservation>)intel.Systems).TryGetValue(h,out var view)||view.Planets==null)return false;
  foreach(var planet in view.Planets)if(planet.Id==p&&planet.Colonized&&(planet.Controller==target||planet.Owner==target))return true;
  return false;
 }
}
