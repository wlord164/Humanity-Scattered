using System;
using Core.Simulation;

public static partial class Navy {
 const int Preference=202,Reconsider=203;
 // Policies adjust decisions, never damage, costs or command permissions.
 // 0 retains the charter and Flight.ini settings.
 public static bool Adopt(GameState s,short owner,int stance){
  if(!Eligible(s,owner)||stance<0||stance>3)return false;
  var row=Cabinet(s,owner);row[Preference]=stance;row[Reconsider]=s.GameTick+360;
  return true;
 }
 static void PolicyReview(GameState s,short owner,long[] x){
  var p=s.Players[owner];
  if(!p.IsAI||s.GameTick<x[Reconsider])return;
  int choice=0;
  if(p.EnergyExpense>p.EnergyIncome||x[LastLoss]>=0&&s.GameTick-x[LastLoss]<360)choice=1;
  else if(x[114]!=0)choice=Doctrine(s,owner,"Risk",50)>=55?2:1;
  else if(x[ProvinceCount]>11)choice=3;
  Adopt(s,owner,choice);
 }
 static int PreferenceOf(GameState s,short owner){
  return Ledger((s.AiViewBase??s).CombatControl).TryGetValue(~owner,out var cabinet)?(int)cabinet[Preference]:0;
 }
 static string StandingOrders(long[] x)=>x[Preference] switch{
  1=>"Screen   /   Forward scouts, short pursuit, preserve escorts and hold reserves.",
  2=>"Raid   /   Wide patrols, long pursuit, fast hulls and contested landings.",
  3=>"Expedition   /   Heavy ships, deep reserves and early reinforcement.",
  _=>"Charter   /   National scouting, pursuit and reserve settings."};
 static int PreferenceScore(int stance,string field,int fallback){
  if(stance==1)return field switch{"Escort"=>85,"Scout"=>75,"Retreat"=>78,"Reserve"=>55,"Risk"=>24,"Pursuit"=>24,"Land"=>32,"Reinforce"=>72,_=>fallback};
  if(stance==2)return field switch{"Escort"=>25,"Scout"=>95,"Retreat"=>25,"Reserve"=>15,"Risk"=>78,"Pursuit"=>100,"Land"=>76,"Reinforce"=>35,_=>fallback};
  if(stance==3)return field switch{"Escort"=>62,"Scout"=>45,"Retreat"=>50,"Reserve"=>48,"Risk"=>48,"Pursuit"=>45,"Land"=>58,"Reinforce"=>90,_=>fallback};
  return fallback;
 }
 public static int ManoeuvreChoice(GameState s,int fleet,int usual,bool withdrawing,int odds){
  if(withdrawing||odds<54||FleetBattleOrders.Get(s,fleet).Kind!=FleetBattleOrderKind.Auto||
    FleetBattleOrders.Style(s,fleet)!=0||s.fleetStore.ReadFleetTactic(fleet)!=0)return usual;
  short o=s.fleetStore.ReadFleetOwner(fleet);
  int duty=PreferenceOf(s,o);
  if(duty==1&&odds<160)return ShieldLine;
  if(duty==2&&odds>=80)return WrapWings;
  if(duty==3&&odds>=110)return Pierce;
  return usual;
 }
 public static long HullScore(long score,GameState s,short o,int type){
  if(type<2||type>5)return score;
  int stance=PreferenceOf(s,o);
  int scale=stance switch{1=>type==3?165:type==2?115:90,2=>type==2?185:type==3?120:85,
   3=>type>=4?140:90,_=>100};
  return score*scale/100;
 }
 internal static long YardPriority(long score,AiContext ctx,int type)=>HullScore(score,ctx.State,ctx.Pid,type);
 public static bool LandingRisk(GameState s,short o,int ready,int estimatedDefence,int days){
  if(!Eligible(s,o)||days<1||estimatedDefence<0||ready<=0)return false;
  int tolerance=Doctrine(s,o,"Land",50);
  return ready*100L>=estimatedDefence*(165L-tolerance)&&days>=8-tolerance/15;
 }
}
