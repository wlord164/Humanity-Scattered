using System;
using System.IO;
using System.Collections.Generic;
using Core.Simulation;
public static partial class Navy {
 // An additional logistics ledger uses no economic debits. Stock moves only
 // after a real freight unit has visited both ends of its assigned route.
 const int Fuel=2,Ammo=3,Parts=4,Strength=5,Here=6,LastX=7,LastY=8,Spent=9,Day=10,Stores=11,Order=12,Loss=13,Reserve=14,Radius=15,Goal=16,Until=17,Mode=18,Trip=19,Anchor=20,First=21,Out=22,Reason=23,ShipCount=24;
 static long[] Fleet(GameState s,int f){
  var d=World(s.CombatControl);
  int gen=s.FleetGenerations.GetValueOrDefault(f),owner=s.fleetStore.ReadFleetOwner(f);
  if(!d.TryGetValue(~f,out var p)||p[0]!=gen||p[1]!=owner){
   p=new long[32];d[~f]=p;p[0]=gen;p[1]=owner;p[Fuel]=p[Ammo]=p[Parts]=1000;p[Here]=-1;p[Day]=-1;p[Goal]=-1;
   p[Strength]=s.fleetStore.ReadTotalHealth(f);p[ShipCount]=s.fleetStore.ReadShipCount(f);
  }
  return p;
 }
 static int DepotKey(int hex)=>int.MinValue+hex;
 static long[] Depot(GameState s,int hex,int owner){
  var d=World(s.CombatControl);int k=DepotKey(hex);
  if(!d.TryGetValue(k,out var p)||p[0]!=owner){
   p=new long[32];d[k]=p;p[0]=owner;p[1]=-1;
  }
  return p;
 }
 public static void Freight(CommandSystem cs,short owner,int unit,int to,bool chain,GameState s){
  var u=s.unitStore;
  int from=u.ReadHaulSourceHex(unit),here=u.ReadHex(unit),gen=s.UnitGeneration(unit);
  var records=World(s.CombatControl);
  if(!records.TryGetValue(unit,out var p)||p[0]!=gen){p=new long[8];p[0]=gen;p[1]=-1;records[unit]=p;}
  if(here==from&&to!=from){
   p[2]=owner;p[3]=from;p[4]=to;p[5]=s.GameTick;p[7]=1;
  }else if(p[7]==1&&p[2]==owner&&p[3]==from&&p[4]==here&&to==from&&p[5]<s.GameTick){
   var depot=Depot(s,here,owner);
   int cargo=Math.Clamp(LogisticsSystem.HaulCapacityOf(u.ReadType(unit)),1,250);
   for(int j=Fuel;j<=Parts;j++)depot[j]=Math.Min(12000,depot[j]+cargo*(j==Fuel?4:j==Ammo?3:2));
   depot[1]=s.GameTick;depot[5]++;depot[6]=s.GameTick+2*(s.GameTick-p[5]);depot[7]=from;p[7]=0;
  }
  cs.TryAddJumpCommandSim(owner,unit,to,chain);
 }
 static int Doctrine(GameState s,short owner,string field,int fallback){
  if(!s.Players.TryGetValue(owner,out var who))return fallback;
  return Set(who.FactionId+"."+field,fallback,0,100);
 }
 public static void Salvo(GameState s,List<WeaponMount> mounts){
  foreach(var m in mounts){
   if(m.Unit<0)continue;int f=s.unitStore.ReadFleetId(m.Unit);if(f<0)continue;
   var p=Fleet(s,f);p[Spent]++;
   int n=Math.Max(1,s.fleetStore.ReadShipCount(f));if(p[Spent]>=n){p[Ammo]=Math.Max(0,p[Ammo]-3*(p[Spent]/n));p[Spent]%=n;}
  }
 }
 public static void Service(GameState s,int f,long[] p){
  if(p[Day]==s.GameTick)return;
  int hex=s.fleetStore.ReadFleetHex(f);if(hex<0||hex>=s.nextHexID)return;
  var at=LocalSpace.Fleet(s.fleetStore,f);int hp=s.fleetStore.ReadTotalHealth(f);
  if(p[Here]>=0){
   long distance=p[Here]==hex?Len(at.X-p[LastX],at.Y-p[LastY]):50*U;
   p[25]+=distance;p[Fuel]=Math.Max(0,p[Fuel]-p[25]/(2*U));p[25]%=2*U;
   if(hp>p[Strength]&&p[ShipCount]==s.fleetStore.ReadShipCount(f))p[Parts]=Math.Max(0,p[Parts]-(hp-p[Strength])*600/Math.Max(1,s.fleetStore.ReadTotalMaxHealth(f)));
  }
  p[ShipCount]=s.fleetStore.ReadShipCount(f);p[Strength]=hp;p[Here]=hex;p[LastX]=at.X;p[LastY]=at.Y;p[Day]=s.GameTick;
  var d=World(s.CombatControl);
  if(d.TryGetValue(DepotKey(hex),out var stock)&&stock[0]==p[1]&&!CombatIntel.FleetInCombat(s,f)){
   for(int i=Fuel;i<=Parts;i++){long transfer=Math.Min(1000-p[i],stock[i]);stock[i]-=transfer;p[i]+=transfer;}
   p[Stores]=stock[1];
  }
 }
 public static int Intent(string name){
  string w=name.Trim().Split(' ')[0].ToUpperInvariant();
  if(w=="RENDEZVOUS")return 1;if(w=="ESCORT")return 2;if(w=="PATROL")return 3;
  if(w=="RAID")return 4;if(w=="BLOCKADE")return 5;if(w=="HOLD")return 6;
  if(w=="RESUPPLY")return 7;if(w=="REPAIR")return 8;return 0;
 }
 static int Rule(string[] words,string key,int fallback,int max){
  foreach(var token in words)if(token.StartsWith(key+"=",StringComparison.OrdinalIgnoreCase)&&int.TryParse(token.Substring(key.Length+1),out int n))return Math.Clamp(n,0,max);
  return Math.Clamp(fallback,0,max);
 }
 static bool Exit(GameState s,short owner,int fleet,int hex){
  if(s.nextHexID<2||CombatIntel.JumpInhibited(s,hex,owner))return false;
  int home=s.fleetStore.ReadRetreatHex(fleet);
  if(home<0||home>=s.nextHexID||home==hex||s.hexStore.HexOwner[home]!=owner)return false;
  var route=new AiTravelPlanner();route.Reset(s,owner);return !route.NoWay(s,owner,hex,home);
 }
 static bool Live(GameState s,int f,long[] p){
  if(p[Order]<=0||!s.MilitarySupply.Operations.TryGetValue((int)p[Order],out var o)||o.Phase!=OperationPhase.Active||o.Revision!=p[26])return false;
  foreach(var g in o.Forces)if(!g.Transport&&g.Id==f&&!g.Diverted&&MilitaryOperationRules.ForceExists(s,o.Owner,g))return true;
  return false;
 }
 public static int Destination(int op,int here,int home,int target,bool recall,ref long leg){
  if(recall||op==7||op==8)return home;
  if(op==3||op==4){
   if(here==target)leg=1;
   else if(here==home&&op==3)leg=0;
   return leg>0?home:target;
  }
  return target;
 }
 public static OperationPhase Plan(OperationPhase phase,MilitaryOperation o,GameState s,CommandSystem cs){
  if(phase!=OperationPhase.Active||o.Objective==OperationObjective.InvadePlanet)return phase;
  int mode=Intent(o.Name);if(mode==0)return phase;
  var cap=OperationStaging.Capabilities(s,o.BaseKind,o.BaseId,o.Owner);
  if(!cap.Operational||OperationStaging.Get(s,o.BaseKind,o.BaseId)?.Serial!=o.BaseSerial)return phase;
  int home=cap.Hex;var tokens=o.Name.Split(' ');int loss=Rule(tokens,"L",Set("Losses",25,0,100),100);
  int reserve=Rule(tokens,"F",Doctrine(s,o.Owner,"Reserve",Set("Reserve",25,0,100)),100);
  int pursuit=Rule(tokens,"P",Set("Pursuit",60,0,300),300);
  bool recall=false,ready=true;int cargo=-1,slow=-1,slowest=int.MaxValue,count=0,lowest=1000,gun=1000,parts=1000;
  int eta=0,brake=0,arrived=0;long convoy=-1;
  var path=new AiTravelPlanner();path.Reset(s,o.Owner);
  foreach(var g in o.Forces){
   if(g.Diverted||!MilitaryOperationRules.ForceExists(s,o.Owner,g)){g.Diverted=true;continue;}
   int loc=MilitaryOperationRules.ForceHex(s,g);
   if(g.Transport){cargo=loc;continue;}
   int f=g.Id;var p=Fleet(s,f);Service(s,f,p);
   if(p[Order]!=o.Id||p[26]!=o.Revision){
    p[Order]=o.Id;p[Mode]=mode;p[26]=o.Revision;p[First]=Math.Max(1,s.fleetStore.ReadTotalHealth(f));p[Trip]=p[Out]=0;p[Anchor]=-1;
   }
   p[Loss]=loss;p[Reserve]=reserve;p[Radius]=pursuit;
   if(p[Fuel]<reserve*10||p[Ammo]<60||s.fleetStore.ReadTotalHealth(f)*100L<p[First]*(100-loss))p[Out]=1;
   if(loc==home&&p[Fuel]>=Math.Min(1000,reserve*10+100)&&p[Ammo]>=250&&s.fleetStore.ReadTotalHealth(f)*100L>=p[First]*(100-loss))p[Out]=0;
   if(p[Out]>0)recall=true;
   lowest=Math.Min(lowest,(int)p[Fuel]);gun=Math.Min(gun,(int)p[Ammo]);parts=Math.Min(parts,(int)p[Parts]);
   foreach(int id in s.FleetMembers[f]){
    int speed=s.unitStore.ReadSpeed(id);
    if(speed<slowest){slow=id;slowest=speed;brake=Ramp(s,id)*speed/8;}
    if(LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id))){cargo=loc;convoy=f;}
   }
  }
  string issue="";bool combat=false;int target=o.TargetHex;
  if(mode==2&&cargo<0){issue="No cargo assigned";recall=true;}
  foreach(var g in o.Forces){
   if(g.Diverted)continue;
   int here=MilitaryOperationRules.ForceHex(s,g);count++;
   int dst=recall||mode>=7?home:target;
   if(!g.Transport){
    int f=g.Id;var p=Fleet(s,f);
    dst=Destination(mode,here,home,target,recall,ref p[Trip]);
    if(mode==2&&!recall&&cargo>=0&&convoy!=f&&here!=cargo)dst=cargo;
    if(mode==2&&convoy>=0&&convoy!=f&&!recall&&here==cargo&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&
       FleetBattleOrders.CanSet(s,o.Owner,f,(int)FleetBattleOrderKind.Protect,(int)convoy))
     cs.TryAddSetFleetBattleOrderCommand(o.Owner,f,(int)FleetBattleOrderKind.Protect,(int)convoy);
    p[Goal]=dst;
    if(here!=p[Anchor]){
     var at=LocalSpace.Fleet(s.fleetStore,f);p[Anchor]=here;p[27]=at.X;p[28]=at.Y;
    }
    if(CombatIntel.FleetInCombat(s,f)){
     combat=true;
     if(recall&&Exit(s,o.Owner,f,here)&&!s.fleetStore.ReadIsRetreating(f)&&s.GameTick-g.LastOrderTick>=20){cs.TryRetreatFleetCommand(o.Owner,f);g.LastOrderTick=s.GameTick;}
     continue;
    }
    if(here!=dst){
     int ticks=path.ArrivalTicks(s,o.Owner,f,dst);
     if(ticks==int.MaxValue){issue="Route cut / change base";ready=false;continue;}
     eta=Math.Max(eta,ticks);
    }
   }
   bool jumping=false;foreach(int unit in MilitaryOperations.Units(s,g))if(s.unitStore.ReadJumpRemainingTicks(unit)>0)jumping=true;
   if(here==dst&&!jumping){arrived++;continue;}
   ready=false;
   if(!jumping&&(g.OrderedHex!=dst||s.GameTick-g.LastOrderTick>=40)){
    cs.QueueOperationOrder(o,g,dst,false);g.OrderedHex=dst;g.LastOrderTick=o.LastOrderTick=s.GameTick;
   }
  }
  if(count==0)issue="All forces diverted";
  if(combat)ready=false;
  string status=issue!=""?issue:recall?"Recall / reserves or losses":combat?"Engaged":ready?"On station":"Under way";
  if(mode==2&&ready&&!recall&&cargo==target)status="Cargo delivered";
  if(mode==8&&ready)status="At base / shipyard needed";
  if(mode==7&&ready)status=lowest<1000||gun<1000||parts<1000?"Waiting for freight":"Stores full";
  if(mode==1&&ready&&count>0||mode==4&&ready&&arrived>0&&target!=home&&o.Forces.Count>0&&MilitaryOperationRules.ForceExists(s,o.Owner,o.Forces[0])&&MilitaryOperationRules.ForceHex(s,o.Forces[0])==home){
   o.Phase=OperationPhase.Paused;o.Revision++;status=mode==1?"Rendezvous complete":"Raid returned";
  }
  var records=World(s.CombatControl);
  string inbound="No ETA / reroute";
  if(records.TryGetValue(DepotKey(home),out var depot)&&depot[0]==o.Owner&&depot[6]>s.GameTick)inbound="Freight ~"+(depot[6]-s.GameTick)+"t";
  o.Status=$"{status} {arrived}/{count} | F{lowest/10} A{gun/10} R{parts/10} | {inbound} | ETA {eta}-{eta+Math.Max(1,brake)}t / #{slow} brake {brake}";
  return OperationPhase.Paused;
 }
 public static ShipCombatRole Fit(ShipCombatRole role,GameState s,int id){
  if(role!=ShipCombatRole.Artillery)return role;
  int shortCount=0,longCount=0;
  foreach(var col in s.unitStore.EquipmentWeapons){
   if(!DefinitionRegistry.Techs.TryGetValue(col[id],out var t)||t.IsPointDefense||t.IsBioDispersalBay||!LoadoutHelper.IsComponentTech(t.TechId,5))continue;
   if(CombatRange.WeaponRange(t)>80)longCount++;else shortCount++;
  }
  return shortCount>0&&shortCount>=longCount?ShipCombatRole.Auto:role;
 }
 public static AiFleetCombatPlan Command(AiFleetCombatPlan plan,GameState s,short owner){
  int f=plan.Fleet,hex=s.fleetStore.ReadFleetHex(f);
  if(!s.Players.TryGetValue(owner,out var who)||who.IsCrisis||hex<0)return plan;
  bool escape=Exit(s,owner,f,hex);
  int escort=Doctrine(s,owner,"Escort",45),risk=Doctrine(s,owner,"Risk",50),concentration=Doctrine(s,owner,"Concentration",55);
  bool mixed=false,close=false,longGun=false,cargo=false;
  int slow=999,ramp=0;
  foreach(int id in s.FleetMembers[f]){
   int r=FleetCombatGroups.PreferredRange(s,id);
   close|=r<=32;longGun|=r>32;cargo|=LogisticsSystem.IsFreighterType(s.unitStore.ReadType(id));
   slow=Math.Min(slow,s.unitStore.ReadSpeed(id));ramp=Math.Max(ramp,Ramp(s,id));
  }
  mixed=close&&longGun;
  // Speed, stopping time and lateral dispersion refer to our own force.
  long dispersion=0;
  var centre=LocalSpace.Fleet(s.fleetStore,f);
  if(FleetCombatGroups.Active(s,f))foreach(int id in s.FleetMembers[f]){
   var pos=LocalSpace.Unit(s.unitStore,id);
   dispersion=Math.Max(dispersion,Len(pos.X-centre.X,pos.Y-centre.Y)/U);
  }
  long braking=Math.Max(1,slow)*ramp/8;
  if(plan.Retreat&&escape)return plan;
  if(escape&&plan.Style==FleetCombatStyle.Charge&&dispersion>braking+100-concentration)
   plan=plan with{Style=FleetCombatStyle.Screen,Order=FleetBattleOrderKind.Auto,Target=-1,Formation=4,Reason="Wait for the supporting wing"};
  if(plan.Retreat&&!escape)plan=plan with{Retreat=false,Style=FleetCombatStyle.Evasive,Reason="Withdrawal route lost / preserve hulls"};
  if(cargo)return plan with{Style=FleetCombatStyle.Screen,Priority=FleetTactic.Screen,Order=FleetBattleOrderKind.Hold,Formation=5,Reason="Cargo cover takes priority"};
  if(FleetBattleOrders.IsProtect(plan.Order))return plan with{Formation=5};
  if(!escape&&(plan.Style==FleetCombatStyle.Charge||plan.Style==FleetCombatStyle.SwarmOrbit||FleetBattleOrders.IsFlank(plan.Order))){
   plan=plan with{Style=FleetCombatStyle.Auto,Order=FleetBattleOrderKind.Auto,Priority=FleetTactic.Screen,Target=-1,Reason="No exit / keep the firing line"};
  }
  if(mixed&&plan.Order==FleetBattleOrderKind.Auto&&plan.Style==FleetCombatStyle.Screen){
   plan=plan with{Style=FleetCombatStyle.Auto,Formation=escort>=60?4:7,Spacing=concentration>=65?0:1,Reason="Mixed battery / preserve overlapping ranges"};
  }else if(plan.Style==FleetCombatStyle.StandOff)plan=plan with{Formation=7};
  if(plan.Style==FleetCombatStyle.Charge&&risk<45)plan=plan with{Style=FleetCombatStyle.Auto,Order=FleetBattleOrderKind.Auto,Target=-1,Reason="Risk limit / decline pursuit"};
  if(plan.Order==FleetBattleOrderKind.Auto&&!plan.Retreat&&close&&
     (plan.Style==FleetCombatStyle.SwarmOrbit||plan.Style==FleetCombatStyle.Charge||
      plan.Style==FleetCombatStyle.Auto&&(!longGun||risk>=60))&&dispersion<Math.Max(85,braking+70))
   plan=plan with{Formation=10,Reason="Release manoeuvring ships to intercept"};
  if(s.CombatControl.FormationReviews.TryGetValue(f,out int review)&&s.GameTick<review&&plan.Style!=FleetCombatStyle.Evasive&&plan.Order==FleetBattleOrderKind.Auto&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto){
   plan=plan with{Style=(FleetCombatStyle)s.fleetStore.ReadFleetCombatStyle(f),Formation=CombatFormations.Get(s,f).Layout,Spacing=CombatFormations.Get(s,f).Spacing,Reason="Maintain station through turn / brake interval"};
  }
  return plan;
 }
 public static int Threshold(int original,GameState s,short owner)=>Math.Clamp(Doctrine(s,owner,"Retreat",original/10)*10,0,980);
 static LocalPoint PatrolLimit(GameState s,int fleet,LocalPoint nav,LocalPoint pos){
  var d=World(s.CombatControl);if(!d.TryGetValue(~fleet,out var p)||!Live(s,fleet,p)||p[Anchor]!=s.fleetStore.ReadFleetHex(fleet))return nav;
  long limit=p[Radius]*U;
  if(p[Mode]==2||p[Mode]==5||p[Mode]==6||p[Out]>0)limit=Math.Min(limit,12*U);
  var offset=Limit(nav.X-p[27],nav.Y-p[28],limit);
  return new LocalPoint(p[27]+offset.X,p[28]+offset.Y);
 }
}
