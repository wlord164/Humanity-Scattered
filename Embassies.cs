using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // Reserved guarantees are paid into escrow. They reimburse a partner
 // under attack even if the guarantor has since exhausted its treasury.
 static bool UnderwriteDefence(GameState s,short o,short partner,bool guarantee){
  if(!Met(s,o,partner)||MilitaryConflictRules.War(s,o,partner)||CommercialRoutes.Embargoed(s,o,partner))return false;
  var nation=s.Players[o];var client=s.Players[partner];
  var r=Promise(s,o,partner)??new int[6];
  if(guarantee){
   if(nation.Energy<48||r[0]>0||client.IsAtWar||r[5]>s.GameTick)return false;
   nation.Energy-=48;r[0]=s.GameTick+1800;r[1]=48;r[5]=r[0]+360;
  }else{
   if(nation.Alloy<20||r[2]>s.GameTick||!client.IsAtWar||client.Alloy>int.MaxValue-20)return false;
   nation.Alloy-=20;client.Alloy+=20;r[2]=s.GameTick+360;r[3]+=20;
   s.Players[partner]=client;
   foreach(var war in s.Wars.Values){
    short enemy=war.Attacker==partner?war.Defendant:war.Defendant==partner?war.Attacker:(short)-1;
    if(enemy>=0&&Met(s,enemy,o))Diplomacy.AddOpinionModifier(s,enemy,o,OpinionModifierType.Threatened,-35,s.GameTick+720);
   }
  }
  s.Players[o]=nation;Galaxy(s.CombatControl)[Key(Assurance,partner,o)]=r;
  Diplomacy.AddOpinionModifier(s,partner,o,OpinionModifierType.GiftReceived,20,s.GameTick+720);
  NotificationCenter.Push(partner,nation.FactionName+(guarantee?" has secured a 48 energy defence guarantee.":" sent 20 alloy to the war effort."),NotificationCenter.Severity.Success);
  return true;
 }
 static void Redeem(GameState s,short o,short partner,int[] r){
  if(r[0]==0)return;
  bool pay=false;
  if(Eligible(s,partner))foreach(var w in s.Wars.Values)if(w.Defendant==partner&&w.StartTick<=r[0]){pay=true;break;}
  if(!pay&&s.GameTick<r[0]&&Eligible(s,partner))return;
  short who=pay?partner:o;
  if(!s.Players.TryGetValue(who,out var nation)||nation.Energy>int.MaxValue-r[1])return;
  nation.Energy+=r[1];s.Players[who]=nation;
  if(pay)r[4]+=r[1];r[0]=r[1]=0;
  NotificationCenter.Push(who,pay?"The guarantor released 48 energy for defence.":"The unused defence deposit was returned.",NotificationCenter.Severity.Success);
 }
 static void EmbassyDay(GameState s){
  if(s.GameTick%12!=3)return;
  // Snapshot references because a signed settlement can update forces.
  var pledges=new List<long>();var book=Galaxy(s.CombatControl);
  foreach(var entry in book)if(entry.Key>>48==Assurance&&entry.Value[0]>0)pledges.Add(entry.Key);
  pledges.Sort();foreach(long k in pledges)Redeem(s,(short)(k>>32),(short)k,book[k]);
  var ids=new List<short>(s.Players.Keys);ids.Sort();
  foreach(short o in ids){
   var r=Agenda(s,o);
   if(r!=null&&r[1]==o&&r[6]<3)Deliberate(s,r);
  }
  foreach(short o in ids)if(Eligible(s,o)&&s.Players[o].IsAI&&s.GameTick/12%10==o%10)DiplomaticPlan(s,o);
 }
 static void DiplomaticPlan(GameState s,short o){
  var n=s.Players[o];int home=n.HomeWorldPlanetId;
  if(!Surveyed(s,home,o)||!ForeignRules.CanSign(s,o)||Busy(Agenda(s,o),s.GameTick))return;
  if(n.IsAtWar){
   foreach(var w in s.Wars.Values){
    short foe=w.Attacker==o?w.Defendant:w.Defendant==o?w.Attacker:(short)-1;
    if(foe<0||!Eligible(s,foe))continue;
    int hex=w.PrimaryTargetHex;
    if(hex<0||hex>=s.nextHexID||s.hexStore.HexOwner[hex]!=foe){
     hex=-1;
     foreach(var pair in s.PlanetOccupiers)if(pair.Value==o&&s.planetStore.Owner[pair.Key]==foe){hex=s.planetStore.HexIndex[pair.Key];break;}
    }
    if(hex>=0&&hex<s.nextHexID&&s.hexStore.HexOwner[hex]==foe){
     int p=s.hexStore.FirstPlanetIndex[hex],last=s.hexStore.LastPlanetIndex[hex];
     for(;p>=0&&p<=last;p++)if(s.planetStore.Owner[p]==foe&&Surveyed(s,p,o)){
      if(n.Energy>120&&HomeBloc(Cabinet(s,o))!=1)FileClaim(s,o,p);
      if(PetitionOf(s,o,hex)?[0]==1&&s.GameTick-w.StartTick>=120&&Convene(s,o,foe,p,4))return;
      break;
     }
    }
    int advantage=(w.Attacker==o?1:-1)*(w.AttackerWarScore-w.DefendantWarScore);
    if(s.GameTick-w.StartTick>=360&&(PeaceInterest(s,o)>=10||advantage>=35||s.GameTick-w.StartTick>=3600)){
     if(Convene(s,o,foe,home,advantage>=35?5:3))return;
    }
   }
  }
  if(!s.DiscoveredFactions.TryGetValue(o,out var contacts)||contacts.Count==0)return;
  short to=contacts[(s.GameTick/120+o)%contacts.Count];
  if(!Met(s,o,to)||MilitaryConflictRules.War(s,o,to))return;
  int favour=Diplomacy.ComputeOpinion(s,o,to);
  if(favour>=60){
   if(s.Players[to].IsAtWar&&n.Alloy>140&&n.AlloyIncome>=n.AlloyExpense){UnderwriteDefence(s,o,to,false);return;}
   if(n.Energy>250&&n.EnergyIncome>=n.EnergyExpense&&Diplomacy.HasTreaty(s,o,to,TreatyFlags.DefensivePact)){UnderwriteDefence(s,o,to,true);return;}
   if(!n.IsAtWar&&favour>=100&&Diplomacy.CountTreaties(s,o,TreatyFlags.DefensivePact)<2)Convene(s,o,to,home,1);
  }else if(favour< -40&&!n.IsAtWar){
   foreach(var item in Galaxy(s.CombatControl)){
    if(item.Key>>48!=Petition||(short)(item.Key>>32)!=o||item.Value[0]!=1||s.hexStore.HexOwner[(int)item.Key]!=to)continue;
    Convene(s,o,to,item.Value[3],2);return;
   }
  }
 }
 static bool TalksAction(GameState s,short o,int p,int act,int key,int reference){
  if(act>=6){
   var r=Agenda(s,o);
   if(r==null||r[6]!=0||r[4]<s.GameTick||r[12]!=reference)return false;
   r[6]=act==6?1:2;return true;
  }
  if((uint)key>=511)return false;
  short peer=(short)key;
  if(act==0)return s.hexStore.HexOwner[s.planetStore.HexIndex[p]]==peer&&FileClaim(s,o,p);
  return Convene(s,o,peer,p,act);
 }
 // Native title transfer resets garrisons. Return deployed personnel to
 // the owner's reinforcement pool before the reset or liberation.
 internal static void VacateSystem(GameState s,int h,short winner){
  if(!Eligible(s,winner))return;
  for(int i=s.hexStore.FirstPlanetIndex[h];i>=0&&i<=s.hexStore.LastPlanetIndex[h];i++){
   if(s.planetStore.HexIndex[i]!=h||!s.PlanetOccupiers.TryGetValue(i,out short occupier)||occupier!=winner)continue;
   StandDown(s,i,occupier);
  }
 }
 static void StandDown(GameState s,int p,short who){
  if(!Eligible(s,who))return;
  var ps=s.planetStore;int g=ps.ReadGarrisonTroops(p);
  if(g>0){Cabinet(s,who)[RescuedTroops]+=g;ps.GarrisonTroops[p]=0;}
 }
 internal static void WithdrawOccupation(GameState s,short a,short b){
  foreach(var pair in s.PlanetOccupiers){
   short owner=s.planetStore.Owner[pair.Key],occupier=pair.Value;
   if(owner==a&&occupier==b||owner==b&&occupier==a)StandDown(s,pair.Key,occupier);
  }
 }
 internal static void AfterPeace(GameState s,short a,short b){
  foreach(short o in new short[]{a,b}){
   if(!Eligible(s,o))continue;short foe=o==a?b:a;
   var x=Cabinet(s,o);int p=(int)x[LandingPlace];
   if(x[GroundCall]>0&&(uint)p<(uint)s.nextPlanetId&&(s.planetStore.Owner[p]==foe||s.planetStore.Owner[p]==o))x[GroundCall]=0;
   foreach(int f in s.FleetMembers.Keys){
    if(s.fleetStore.ReadFleetOwner(f)!=o)continue;
    int victim=s.fleetStore.ReadFleetTarget(f);
    if(victim>=0&&victim<s.nextFleetId&&s.fleetStore.ReadFleetOwner(victim)==foe)s.fleetStore.FleetTarget[f]=-1;
    if(s.CombatControl.Orders.TryGetValue(f,out var order)&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto)s.CombatControl.Orders.Remove(f);
    var mission=MissionOf(s,f);
    if(mission!=null&&mission[Requested]>=0&&s.hexStore.HexOwner[mission[Requested]]==foe)Galaxy(s.CombatControl).Remove(Key(Mission,f));
   }
  }
  foreach(int f in new List<int>(s.BombardOrders.Keys)){
   var r=s.BombardOrders[f];if(r.Owner!=a&&r.Owner!=b)continue;
   short other=OccupationRules.PlanetController(s,r.Planet);
   if(other==r.Owner||!MilitaryConflictRules.War(s,r.Owner,other))s.BombardOrders.Remove(f);
  }
  if(activeFronts.TryGetValue(s.CombatControl,out var active))foreach(int p in new List<int>(active)){
   var r=ArmyAt(s,p);if(r==null)continue;
   var map=Network(s,p);short now=OccupationRules.PlanetController(s,p);
   if(r[Invader]==a&&r[Incumbent]==b||r[Invader]==b&&r[Incumbent]==a){
    if(now!=r[Invader]&&s.planetStore.InvasionOwner[p]==r[Invader]&&s.planetStore.ReadInvasionTroops(p)>0)
      Cabinet(s,(short)r[Invader])[RescuedTroops]+=s.planetStore.ReadInvasionTroops(p);
    EndField(s,p,r,map,3);
   }else if(r[Invader]<0&&(now==a||now==b)&&map[BaseOwner]!=now)ChangeGarrison(s,p,r,map,now);
  }
  ReviewRoster(s);
 }
}
