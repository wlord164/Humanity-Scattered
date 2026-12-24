using System;
using System.Collections.Generic;
using Core.Simulation;
using Core.Fleet;
public static partial class Navy {
 // The tactical log is saved with its fleet. All observations are of the
 // current engagement. Decisions are sampled, then held through a turn.
 const int Area=32,Seen=33,Since=34,StartHP=35,LastOutput=36,LastHarm=37,
   LastGain=38,LossAt=39,LastCount=40,Decision=41,Commit=42,Prey=43,
   HomeX=44,HomeY=45,Retry=46,PreyGen=47;
 const int Press=1,Displace=2,Leave=3,Recover=4;
 static int Response(GameState s,int f){
  if(!World(s.CombatControl).TryGetValue(~f,out var p)||p.Length<48||p[Area]!=s.fleetStore.ReadFleetHex(f)+1||p[Seen]+20<s.GameTick||p[0]!=s.FleetGenerations.GetValueOrDefault(f))return 0;
  if(FleetBattleOrders.Get(s,f).Kind!=FleetBattleOrderKind.Auto||s.CombatControl.Assemblies.ContainsKey(f))return 0;
  if(!Free(s,f)||FleetBattleOrders.Style(s,f)!=0)return 0;
  return (int)p[Decision];
 }
 // Native automatic hull-threshold withdrawals must also have a viable
 // destination. Manual commands and individual escape rolls stay native.
 public static bool MustHold(bool hold,GameState s,int f){
  if(hold||s.nextHexID<2)return true;
  short owner=s.fleetStore.ReadFleetOwner(f);
  int origin=s.fleetStore.ReadFleetHex(f);
  if(origin<0||origin>=s.nextHexID||CombatIntel.JumpInhibited(s,origin,owner))return true;
  int destination=OperationsNavigationRules.RetreatDestination(s,owner,f,origin);
  return destination==origin||!FleetHomeBase.Holds(s,owner,destination);
 }
 static void ReviewBattles(CombatSystem sys,GameState s){
  int now=s.GameTick;
  if(now%20!=0||s.Engagements.Count==0)return;
  var keys=new List<int>(s.Engagements.Keys);keys.Sort();
  foreach(int hex in keys){
   var battle=s.Engagements[hex];
   foreach(var side in battle.Sides){
    if(!s.Players.TryGetValue(side.Owner,out var who)||who.IsCrisis)continue;
    long threat=0,allies=0;
    foreach(int ally in side.Fleets)if(s.fleetStore.ReadFleetHex(ally)==hex&&!s.fleetStore.ReadIsRetreating(ally))allies+=s.fleetStore.ReadTotalFirepower(ally);
    foreach(var enemy in side.Enemies)foreach(int foe in enemy.Fleets)
     if(FleetTrack(s,side.Owner,foe)&&s.fleetStore.ReadFleetHex(foe)==hex&&s.fleetStore.ReadShipCount(foe)>0)threat+=s.fleetStore.ReadTotalFirepower(foe);
    foreach(int f in side.Fleets){
     var fs=s.fleetStore;
     if(fs.ReadFleetHex(f)!=hex||fs.ReadFleetOwner(f)!=side.Owner||fs.ReadShipCount(f)<=0||!s.FleetMembers.TryGetValue(f,out var members))continue;
     var p=Fleet(s,f);var at=LocalSpace.Fleet(fs,f);
     long hp=Math.Max(1,fs.ReadTotalHealth(f)),count=fs.ReadShipCount(f);
     var report=s.CombatControl.Report(s,f);long dealt=0,taken=0;
     foreach(var n in report.Dealt)dealt+=n;
     foreach(var n in report.Taken)taken+=n;
     if(p[Area]!=hex+1||now-p[Seen]>20||dealt<p[LastOutput]||taken<p[LastHarm]){
      p[Area]=hex+1;p[Since]=p[LastGain]=p[LossAt]=now;p[StartHP]=hp;
      p[HomeX]=at.X;p[HomeY]=at.Y;p[Decision]=p[Commit]=p[Retry]=0;
     }
     if(dealt>p[LastOutput])p[LastGain]=now;
     if(count!=p[LastCount])p[LossAt]=now;
     p[LastOutput]=dealt;p[LastHarm]=taken;p[LastCount]=count;p[Seen]=now;
     if(fs.ReadIsRetreating(f)){p[Decision]=Leave;continue;}
     if(FleetBattleOrders.Get(s,f).Kind!=FleetBattleOrderKind.Auto||s.CombatControl.Assemblies.ContainsKey(f)||
       (!Free(s,f)||FleetBattleOrders.Style(s,f)!=0)||Live(s,f,p)||fs.ReadTotalFirepower(f)<=0){
      p[Decision]=p[Commit]=0;continue;
     }
     bool escort=false;
     foreach(int id in members)if(LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))||s.HasQueuedOrders(id)){escort=true;break;}
     if(escort){p[Decision]=p[Commit]=0;continue;}
     int target=-1;long nearest=long.MaxValue;
     foreach(var enemy in side.Enemies)foreach(int foe in enemy.Fleets){
      if(!FleetTrack(s,side.Owner,foe)||fs.ReadFleetHex(foe)!=hex||fs.ReadShipCount(foe)<=0||FleetWithdrawal.IsDisengaged(s,foe))continue;
      var dst=LocalSpace.Fleet(fs,foe);long dist=Len(dst.X-at.X,dst.Y-at.Y);
      if(dist<nearest||dist==nearest&&foe<target){target=foe;nearest=dist;}
     }
     if(target<0){p[Decision]=p[Commit]=0;continue;}
     if(p[Prey]!=target||p[PreyGen]!=s.FleetGenerations.GetValueOrDefault(target)){
      p[Prey]=target;p[PreyGen]=s.FleetGenerations.GetValueOrDefault(target);p[Commit]=p[Decision]=0;
     }
     int risk=Doctrine(s,side.Owner,"Risk",50),retreat=Doctrine(s,side.Owner,"Retreat",50);
     int radius=PreferenceScore(PreferenceOf(s,side.Owner),"Pursuit",Set("Pursuit",60,0,300));
     long age=now-p[Since],range=Math.Max(8,CombatRange.FleetProfile(s,f).PreferredRange)*U;
     bool stale=now-p[LastGain]>=120||age>=600&&now-p[LossAt]>=360&&nearest>range*8/10;
     bool losing=taken>dealt*13/10&&taken>p[StartHP]/8;
     bool outgunned=allies*100<threat*(85-risk/3);
     bool hurt=hp*100<p[StartHP]*(20+retreat/2)||hp*100<(long)fs.ReadTotalMaxHealth(f)*35;
     bool chase=fs.ReadIsRetreating(target);
     bool spent=age>=240&&(hurt&&(outgunned||losing||allies<threat)||outgunned&&losing)
        ||age>=620&&losing&&stale&&allies<=threat;
     bool depleted=age>=1800&&hp*100<p[StartHP]*48&&(outgunned||losing||stale||age>=3300);
     if((spent||depleted)&&fs.ReadFleetRetreatBehaviour(f)!=1&&now>=p[Retry]&&Exit(s,side.Owner,f,hex)&&sys._commandSystem!=null){
      sys._commandSystem.TryRetreatFleetCommand(side.Owner,f);
      p[Decision]=Leave;p[Commit]=p[Retry]=now+100;continue;
     }
     if(p[Decision]==0&&age<160){p[HomeX]=at.X;p[HomeY]=at.Y;}
     long away=Len(at.X-p[HomeX],at.Y-p[HomeY]);
     bool leash=radius>0&&away<range+radius*U;
     if(p[Decision]==Press&&(!leash||hurt&&outgunned||spent))p[Commit]=0;
     if(now<p[Commit])continue;
     if(age>=1800&&stale&&nearest>range*8/10&&leash){
      // When trapped and out of contact, close before making another pass.
      p[Decision]=Press;p[Commit]=now+75;
     }else if(spent){
      // One covering turn, then return fire from a new bearing if the exit
      // is blocked. Remaining in permanent evasion strands both sides.
      p[Decision]=p[Decision]==Displace?Recover:Displace;p[Commit]=now+(p[Decision]==Recover?180:80);
     }else if(p[Decision]==Press&&!chase&&now-p[LastGain]>=100){
      p[Decision]=Recover;p[Commit]=now+60;
     }else if(leash&&!outgunned&&(!hurt||allies>=threat)&&
       (chase||age>=160&&stale||age>=480&&allies*10>threat*13&&nearest>range*11/10)){
      p[Decision]=Press;p[Commit]=now+Math.Clamp(60+radius,60,180);
     }else if(stale&&age>=180&&nearest>range*2&&outgunned){
      p[Decision]=Recover;p[Commit]=now+60;
     }else p[Decision]=0;
    }
   }
  }
 }
 static LocalPoint CombatGoal(int response,long x,long y,long tx,long ty,long range,int sign){
  long dx=x-tx,dy=y-ty,d=Math.Max(1,Len(dx,dy));
  if(response==Press){
   long clearance=range*52/100;
   return new LocalPoint(tx+dx*clearance/d,ty+dy*clearance/d);
  }
  // Stand off at effective range. On a failed chase sidestep into another
  // firing lane. Don't repeatedly reverse as the range crosses a threshold.
  long gap=range*(response==Recover?43:response==Leave?145:74)/100;
  long lateral=range*(response==Recover?40:16)/100*sign;
  return new LocalPoint(tx+(dx*gap-dy*lateral)/d,ty+(dy*gap+dx*lateral)/d);
 }
}
