using System;
using Core.Simulation;

public static partial class Navy {
 static string JobName(int act)=>act switch{3=>"Survey",4=>"Cut route",5=>"Take plans",6=>"Read cables",7=>"Back envoys",_=>"No assignment"};
 static string JobResult(int[] r)=>(r[Outcome] switch{0=>"Underway",1=>"Report received",2=>"Failed",3=>"No valid objective",_=>"Interrupted"})+(r[Discovered]>0?"   /   Exposed":"");
 static void SpyPage(GameState s,short o,int p,int key,string[] a){
  a[0]="FOREIGN BUREAU";short t=Counterpart(s,o,a,key);
  a[3]="Counterspy";if(t<0)return;
  var net=NetworkSummary(s,o,t);var r=CaseFile(s,o,t);
  a[1]="Deploy";a[2]="Recall";
  for(int k=3;k<8;k++)a[k+1]=JobName(k)+" "+SpyFee(k);
  a[10]=(net[0]!=0?"Deployed":"Inactive")+"     Infiltration "+net[1]/10+"%     Heat "+net[2]+"     Recovery "+Math.Max(0,net[3]-s.GameTick)+" ticks";
  a[11]="Deploy "+net[6]+" energy + "+net[7]+" influence. Counterspy "+net[8]+" + "+net[9]+" for 12 months.";
  a[12]="Monthly upkeep "+EspionageRules.UpkeepEnergy+" + "+EspionageRules.UpkeepInfluence+"     Paid "+(net[4]<0?"never":net[4].ToString())+"     Counterspy "+Math.Max(0,net[5]-s.GameTick)+" ticks";
  a[13]="Tasks take 36 ticks and cost the listed energy + 2 influence. Gather first.";
  a[14]="Required access     Survey 12%   Cut 30%   Plans 40%   Cables 24%   Envoys 18%";
  a[15]="Select a surveyed enemy colony for reports. Cuts need a reliable route.";
  a[16]="Plans help active research once per project. Exposure can end a research pact.";
  if(r!=null){
   a[17]=JobName(r[SpyTaskId])+"    /    "+JobResult(r)+"     "+Math.Max(0,(r[Outcome]==0?r[DueTask]:r[RestUntil])-s.GameTick)+" ticks";
   a[18]="Before enemy security     Success "+r[Prospect]+"%     Detection "+r[Peril]+"%";
   if(r[SpyTaskId]==5&&r[EffectSize]>0)a[18]+="     Tech "+r[Choice]+" +"+r[EffectSize];
   if(r[InsideUntil]>s.GameTick){
    a[19]="Cables     /     "+("Charter|Screen|Raid|Expedition".Split('|')[r[LastProgramme]])+"     Confidence "+r[TargetStanding]+"     "+(r[InsideUntil]-s.GameTick)+" ticks left";
    a[20]="Priority "+("refineries|freight|naval yards".Split('|')[r[LastAims]])+"    •    Listening assists live contacts.";
   }
  }
  var q=FieldCopy(s,o,p);
  if(q==null||q[TargetState]!=t){a[21]="No current report for this planet.";return;}
  a[21]="Assessment "+Confidence(s,q)+"%     Garrison "+q[MenSeen]+"     Facilities "+q[PlantsSeen]+"     Age "+(s.GameTick-q[SeenTick])+" / 180";
  a[22]="Bypass "+(q[OpenBranch]!=0?"reported":"unconfirmed")+"     Supply link "+(q[LineSurvey]<0?"unknown":(q[LineSurvey]+1).ToString())+"     Low confidence may indicate deception.";
 }
}
