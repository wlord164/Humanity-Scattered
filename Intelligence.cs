using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 static bool StealPlans(GameState s,short o,short target,int[] r){
  if(!s.Research.TryGetValue(o,out var ours)||!s.Research.TryGetValue(target,out var theirs))return false;
  var book=Galaxy(s.CombatControl);
  for(int i=0;i<3;i++){
   int id=ours.ResearchingTechIds[i];
   if(id<0||!theirs.CompletedTechs.Contains(id)||book.ContainsKey(Key(ResearchLead,id,o))||
    !DefinitionRegistry.Techs.TryGetValue(id,out var def))continue;
   int cost=ResearchSystem.EffectiveResearchCost(s,ours,def);
   int advance=Math.Min(cost-ours.ResearchProgressArr[i]-1,Math.Max(1,cost/4));
   if(advance<=0)continue;
   ours.ResearchProgressArr[i]+=advance;r[Choice]=id;r[EffectSize]=advance;
   book[Key(ResearchLead,id,o)]=new int[]{advance,r[TicketNo]};return true;
  }
  return false;
 }
 static bool CollectField(GameState s,short o,short target,int[] r,bool planted){
  int p=r[SpyDestination];if(!OwnPlot(s,p,target)||s.planetStore.ColonizationStatus[p]!=0)return false;
  var use=LandUse(s,p);var map=SurveyWorld(s,p);var a=Network(s,p);int[] q=new int[14];
  q[PlanetSeal]=r[SpySeal];q[TargetState]=target;q[SeenTick]=s.GameTick;q[ValidUntil]=s.GameTick+180;
  q[Trust]=planted?42:Math.Min(95,r[Prospect]);q[MenSeen]=s.planetStore.ReadGarrisonTroops(p);
  q[PlantsSeen]=use[1]+use[2];q[PeopleSeen]=use[0];
  q[OpenBranch]=a==null?(use[1]+use[2]>=4&&use[SiteBase+4*LocalWidth+Residents]>0?1:0):a[Secondary];q[CutsSeen]=a?[Severed]??0;
  q[LineSurvey]=-1;q[PointSurvey]=a?[RoadRevision]??0;q[ReportNumber]=r[TicketNo];q[LocalHex]=s.planetStore.HexIndex[p];
  if(planted){
   q[MenSeen]+=18+q[MenSeen]/3;q[OpenBranch]=0;q[PlantsSeen]=Math.Max(0,q[PlantsSeen]-2);
  }else{
   for(int j=0;j<map[4];j++){
    int i=LineBase+5*j;
    if(map[i+2]==Trail||map[i+2]==Bypass&&q[OpenBranch]==0||(q[CutsSeen]&LinkMask(j))!=0)continue;
    if(a!=null&&(a[ControlBase+map[i]]!=target||a[ControlBase+map[i+1]]!=target))continue;
    if(q[LineSurvey]<0)q[LineSurvey]=j;
    if(map[i]==2||map[i+1]==2){q[LineSurvey]=j;break;}
   }
  }
  Galaxy(s.CombatControl)[Key(FieldDispatch,p,o)]=q;
  r[EffectSize]=q[Trust];return true;
 }
 static bool InterruptLink(GameState s,short o,short target,int[] r){
  int p=r[SpyDestination],j=r[LinkNo];var q=FieldCopy(s,o,p);
  if(q==null||q[ReportNumber]!=r[Counterseal]||q[LineSurvey]!=j||!OwnPlot(s,p,target)||q[TargetState]!=target)return false;
  var map=SurveyWorld(s,p);if((uint)j>=map[4])return false;
  Establish(s,p);var a=Network(s,p);int i=LineBase+5*j;
  if(a[ControlBase+map[i]]!=target||a[ControlBase+map[i+1]]!=target||(a[Severed]&LinkMask(j))!=0||
   a[RoadRevision]!=q[PointSurvey]||map[i+2]==Bypass&&a[Secondary]==0)return false;
  ChangeLink(s,p,j,true);r[EffectSize]=j+1;q[CutsSeen]|=LinkMask(j);q[LineSurvey]=-1;
  NotificationCenter.Push(target,"A supply link on "+s.planetStore.PlanetName[p]+" has been cut. Send engineers or fund a repair.",NotificationCenter.Severity.Warning);
  return true;
 }
 static bool LeakPapers(GameState s,short target,int[] r){
  var gov=Cabinet(s,target);
  r[InsideUntil]=s.GameTick+180;r[LastProgramme]=(int)gov[Preference];
  r[LastAims]=HomeBloc(gov);r[TargetStanding]=(int)gov[Standing];return true;
 }
 static int ListeningPost(GameState s,short o,short t,int hex){
  var row=CaseFile(s,o,t);
  if(row==null||row[InsideUntil]<=s.GameTick)return 0;
  return row[LastProgramme]==2?14:9;
 }
 static void EndTask(GameState s,short o,short t,int[] r){
  if(r[Outcome]!=0||s.GameTick<r[DueTask])return;
  int act=r[SpyTaskId],p=r[SpyDestination];r[RestUntil]=s.GameTick+60;r[Outcome]=4;
  var n=EspionageRules.Network(s,o,t);
  if(!Eligible(s,o)||!Eligible(s,t)||n==null||!n.Deployed||n.Assignment!=SpyAssignment.Gather||n.Sequence!=r[NetworkSeq]||
   n.LastPaidTick<0||s.GameTick-n.LastPaidTick>60||r[SpySeal]!=LayoutSeed(s,p,0))return;
  int security=EspionageRules.Security(s,t);
  bool success=EspionageSystem.Roll(n,r[BeganTask],r[TicketNo]+19)<r[Prospect]-security/2;
  bool exposed=EspionageSystem.Roll(n,r[BeganTask],r[TicketNo]+73)<r[Peril]+security/2;
  bool falsehood=!success&&act==3&&(s.Espionage.Agencies.GetValueOrDefault(t)?.CounterUntil??0)>s.GameTick;
  if(success||falsehood){
   bool effect=act switch{
    3=>CollectField(s,o,t,r,falsehood),4=>InterruptLink(s,o,t,r),5=>StealPlans(s,o,t,r),
    6=>LeakPapers(s,t,r),7=>true,_=>false};
   r[Outcome]=effect?1:3;
   if(effect&&act==7){
    Diplomacy.AddOpinionModifier(s,t,o,OpinionModifierType.CovertGoodwill,40,s.GameTick+720);
    r[EffectSize]=40;
   }
  }else r[Outcome]=2;
  if(exposed){
   r[Discovered]=1;EspionageSystem.Expose(s,n,act>=4,true);
   if(act>=4&&Diplomacy.HasTreaty(s,o,t,TreatyFlags.ResearchAgreement))
    Diplomacy.DeactivateTreaty(s,o,t,TreatyFlags.ResearchAgreement,true);
  }
  NotificationCenter.Push(o,"Foreign bureau / "+JobName(act)+" — "+JobResult(r),NotificationCenter.Severity.Info);
 }
 static void Directorate(GameState s,short o,short t,SpyNetwork n){
  var nation=s.Players[o];if(!nation.IsAI||nation.Energy<120||nation.Influence<18||!n.Deployed||n.Assignment!=SpyAssignment.Gather)return;
  var file=CaseFile(s,o,t);if(file!=null&&(file[Outcome]==0||file[RestUntil]>s.GameTick))return;
  int home=nation.HomeWorldPlanetId;bool atWar=MilitaryConflictRules.War(s,o,t);
  if(atWar&&s.StrategicIntelligence.Empires.TryGetValue(o,out var intel)){
   int survey=-1;
   foreach(var pair in (IReadOnlyDictionary<int,SystemObservation>)intel.Systems){
    var view=pair.Value;if(view.Planets==null||!intel.Surveys.Contains(pair.Key))continue;
    foreach(var planet in view.Planets){
     if(!planet.Colonized||planet.Controller!=t||(uint)planet.Id>=(uint)s.nextPlanetId)continue;
     var r=FieldCopy(s,o,planet.Id);
     if(r!=null&&r[LineSurvey]>=0&&ForeignTask(s,o,t,planet.Id,4))return;
     if(r==null&&(survey<0||planet.Id<survey))survey=planet.Id;
    }
   }
   if(survey>=0&&ForeignTask(s,o,t,survey,3))return;
  }
  int selected=!atWar&&Diplomacy.ComputeOpinion(s,o,t)>20?7:n.Infiltration>=430?5:6;
  ForeignTask(s,o,t,home,selected);
 }
 static void BureauDay(GameState s){
  if(s.GameTick%6!=0||s.Espionage.Networks.Count==0)return;
  var list=new List<long>(s.Espionage.Networks.Keys);list.Sort();
  foreach(long key in list){
   var n=s.Espionage.Networks[key];var file=CaseFile(s,n.Owner,n.Target);
   if(file!=null)EndTask(s,n.Owner,n.Target,file);
   if(s.GameTick%60==24&&Eligible(s,n.Owner)&&Eligible(s,n.Target))Directorate(s,n.Owner,n.Target,n);
  }
 }
}
