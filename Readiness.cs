using System;
using System.IO;
using Core.Simulation;

public static partial class Navy {
 // A hull's commissioned stores are included in its build price. Splitting
 // or merging a formation just changes which records the staff consults.
 const int Magazine=20,StoreWidth=20,Bunker=2,Shells=3,Torpedoes=4,Spare=5,
  SleepDebt=6,Overdue=7,SupplyMonth=8,EngineBurn=9,ShellUse=10,MissileUse=11,
  RepairUse=12,TravelDebt=13,LastSystem=14,LastDuty=15,DefenceUse=16,
  LastService=17,LinkState=18,AtRest=19;
 const int YardPolicy=234,Endurance=235,ShellShare=236,MissileShare=237,
  SparesShare=238,FatigueShare=239,DebtShare=240,SupplyLink=241,Constraint=242;
 static int Tonnage(int type)=>type switch{5=>5,4=>3,3=>2,_=>1};
 public static int StoreLimit(int type,int kind)=>kind switch{
  Bunker=>1200,Shells=>(type==4||type==5?1440:360)*Tonnage(type),
  Torpedoes=>(type==4||type==5?2160:180)*Tonnage(type),Spare=>100,
  SleepDebt or Overdue=>1000,_=>0};
 static void ValidateStock(int id,int[] r,GameState s){
  if((uint)id>=(uint)s.nextUnitID||!EmpireIds.Valid(r[1])||r[0]<0||r[SupplyMonth]<-1)
   throw new InvalidDataException("Ship inventory owner");
  for(int i=Bunker;i<=Overdue;i++)if(r[i]<0||r[i]>StoreLimit(5,i))throw new InvalidDataException("Ship inventory");
 }
 public static int[] ShipStores(GameState s,int id){
  var u=s.unitStore;
  if((uint)id>=(uint)s.nextUnitID||u.ReadCurrentHealth(id)<=0||!EmpireIds.Valid(u.Owner[id]))return null;
  var book=Galaxy(s.CombatControl);long key=Key(Magazine,id);
  if(s.AiViewBase!=null&&Galaxy(s.AiViewBase.CombatControl).TryGetValue(key,out var inherited)&&
   inherited[0]==s.UnitGeneration(id)&&inherited[1]==u.Owner[id])return inherited;
  if(book.TryGetValue(key,out var row)&&row[0]==s.UnitGeneration(id)){
   if(row[1]!=u.Owner[id])row[1]=u.Owner[id];
   return row;
  }
  if(!Eligible(s,u.Owner[id])||!ServiceType(u.ReadType(id)))return null;
  row=new int[StoreWidth];row[0]=s.UnitGeneration(id);row[1]=u.Owner[id];row[SupplyMonth]=s.GameTick/60;
  for(int j=Bunker;j<=Spare;j++)row[j]=StoreLimit(u.ReadType(id),j);
  row[LastSystem]=u.ReadHex(id);row[LastService]=-1;row[LastDuty]=-1;
  book[key]=row;return row;
 }
 static int DrawFuel(int[] r,int amount){
  int use=Math.Min(r[Bunker],amount);r[Bunker]-=use;r[EngineBurn]+=use;
  if(use<amount)r[Overdue]=Math.Min(1000,r[Overdue]+amount-use);
  return use;
 }
 // The hop is charged only on entering native transit, never when quoting
 // a route. Emergency drive remains available at reduced speed with wear.
 internal static int StartHop(int speed,GameState s,int id){
  var r=ShipStores(s,id);if(r==null)return speed;
  int type=s.unitStore.ReadType(id);int need=HopCost(type)*(UnderTow(s,id)?2:1);
  r[SleepDebt]=Math.Min(1000,r[SleepDebt]+24);r[LastDuty]=s.GameTick;
  return DrawFuel(r,need)==need?Math.Max(1,speed*(2000-r[Overdue])/2000):Math.Max(1,speed/5);
 }
 static int HopCost(int type)=>type==14?55:LogisticsSystem.IsFreighterType(type)?32:40+10*Tonnage(type);
 static int ReadinessSpeed(GameState s,int id,int drive){
  if(!galaxies.TryGetValue(s.CombatControl,out var book)||!book.TryGetValue(Key(Magazine,id),out var r)||r[0]!=s.UnitGeneration(id))return drive;
  return drive*(r[Bunker]==0?200:1000-r[Overdue]/2)/1000;
 }
 static int ReadinessDelay(GameState s,int id){
  var r=ShipStores(s,id);
  return r==null?0:r[SleepDebt]/250+r[Overdue]/300;
 }
 public static bool IssueRound(GameState s,WeaponMount m,bool commit){
  int family=m.Gun.Category;
  if(family==1&&!m.Gun.PointDefense)return true;
  var r=ShipStores(s,m.Unit);if(r==null)return true;
  bool missile=family==2&&!m.Gun.PointDefense;
  int slot=missile?Torpedoes:Shells,qty=m.Gun.PointDefense?1:1+Math.Clamp(m.Gun.Size,0,2);
  if(r[slot]<qty)return false;
  if(commit){
   r[slot]-=qty;r[missile?MissileUse:ShellUse]+=qty;
   if(m.Gun.PointDefense)r[DefenceUse]++;
   r[LastDuty]=s.GameTick;
  }
  return true;
 }
 static void UseParts(int[] r,int amount){
  int taken=Math.Min(r[Spare],amount);r[Spare]-=taken;r[RepairUse]+=taken;
  if(taken<amount)r[Overdue]=Math.Min(1000,r[Overdue]+10*(amount-taken));
 }
 static void YardWear(GameState s,int id,int hp){
  var r=ShipStores(s,id);if(r==null)return;
  int max=Math.Max(1,s.unitStore.ReadMaxHealth(id));long units=(long)r[TravelDebt]+100L*hp;
  r[TravelDebt]=(int)(units%max);UseParts(r,(int)(units/max));
 }
 public static int GroundDemand(int biome,int strength){
  if(strength<=0)return 0;
  int rate=biome switch{7=>3,1 or 2 or 3 or 8=>2,_=>1};
  return (int)(((long)strength+119)/120)*rate;
 }
 static bool HomeSupply(GameState s,short owner,int hex){
  if(!s.Players.TryGetValue(owner,out var p)||hex<0||p.HomeHex!=hex||p.HomeWorldPlanetId<0)return false;
  return s.planetStore.HexIndex[p.HomeWorldPlanetId]==hex&&OccupationRules.PlanetController(s,p.HomeWorldPlanetId)==owner;
 }
 static int MagazinePercent(GameState s,int id,int[] stock){
  int result=1000,type=s.unitStore.ReadType(id);
  for(int i=0;i<8;i++){
   int tech=s.unitStore.WeaponSlots[i][id];
   if(tech<0||!DefinitionRegistry.Techs.TryGetValue(tech,out var part)||part.IsBioDispersalBay)continue;
   if(part.WeaponCategory==1&&!part.IsPointDefense)continue;
   int use=part.WeaponCategory==2&&!part.IsPointDefense?Torpedoes:Shells;
   result=Math.Min(result,1000*stock[use]/StoreLimit(type,use));
  }
  return result;
 }
 // Receipt codes distinguish short local inventory, an interrupted link,
 // active combat and a deliberate economy order. All draws are integral.
 public static int Replenish(GameState s,short owner,int id,int generation){
  if(!LiveHull(s,id,generation,owner)||!Eligible(s,owner))return 0;
  var r=ShipStores(s,id);var u=s.unitStore;int hex=u.ReadHex(id),f=u.ReadFleetId(id),type=u.ReadType(id);
  if(hex<0||u.ReadJumpRemainingTicks(id)>0||f>=0&&CombatIntel.FleetInCombat(s,f)||Raiders(s,id)!=null){r[LinkState]=3;return 0;}
  bool home=HomeSupply(s,owner,hex);
  var p=s.Players[owner];var depot=ForwardStock(s,owner,hex);
  if(Interdicted(s,owner,hex)){r[LinkState]=2;return 0;}
  if(!home&&depot==null){r[LinkState]=2;return 0;}
  int supplied=0;
  for(int kind=Bunker;kind<=Spare;kind++){
   int capacity=StoreLimit(type,kind),want=capacity-r[kind];
   if(kind==Spare)want+=(r[Overdue]+9)/10;
   if(want<=0)continue;
   int lot=kind switch{Bunker=>60,Shells=>30,Torpedoes=>10,_=>10};
   int requested=(want+lot-1)/lot;
   int stored=depot==null?0:Math.Min(requested,depot[kind]);
   int available=home?(kind==Bunker?p.Energy:kind==Shells?p.Minerals:p.Alloy):0;
   int fresh=Math.Min(Math.Max(0,available),requested-stored);
   int cost=fresh+stored;
   if(cost==0)continue;
   if(fresh>0){
    if(kind==Bunker)p.Energy-=fresh;else if(kind==Shells)p.Minerals-=fresh;else p.Alloy-=fresh;
   }
   if(stored>0){depot[kind]-=stored;depot[10+kind]+=stored;Cabinet(s,owner)[IssuedStock]+=stored;}
   int count=Math.Min(want,cost*lot);
   if(kind==Spare&&r[Overdue]>0){
    int repairs=Math.Min(count,(r[Overdue]+9)/10);r[Overdue]=Math.Max(0,r[Overdue]-repairs*10);
    count-=repairs;supplied+=repairs;r[RepairUse]+=repairs;
   }
   r[kind]+=count;supplied+=count;
  }
  if(home)s.Players[owner]=p;
  if(supplied>0)r[LastService]=s.GameTick;
  bool shortfall=r[Bunker]<1200||r[Spare]<100||r[Overdue]>0||MagazinePercent(s,id,r)<1000;
  r[LinkState]=shortfall?1:0;
  return supplied;
 }
 static void MonthlyDuty(GameState s,int id,short owner,bool combat){
  var r=ShipStores(s,id);int month=s.GameTick/60;
  if(r==null||r[SupplyMonth]>=month)return;
  r[SupplyMonth]=month;int hex=s.unitStore.ReadHex(id);
  bool away=!HomeSupply(s,owner,hex),busy=combat||s.unitStore.ReadJumpRemainingTicks(id)>0||
   r[LastDuty]>=0&&s.GameTick-r[LastDuty]<60||r[LastSystem]!=hex;
  r[LastSystem]=hex;r[AtRest]=busy?0:r[AtRest]+1;
  r[SleepDebt]=Math.Clamp(r[SleepDebt]+(combat?120:busy?55:away?-35:-190),0,1000);
  if(busy||away)UseParts(r,combat?5:busy?2:1);
  if(combat)DrawFuel(r,18);
  if(combat){r[LinkState]=3;return;}
  var x=Cabinet(s,owner);
  bool critical=r[Bunker]<240||r[Spare]<20||MagazinePercent(s,id,r)<200;
  if(!critical&&(s.Players[owner].IsAI?r[Bunker]>900&&r[Spare]>70&&MagazinePercent(s,id,r)>700:x[YardPolicy]==1)){
   r[LinkState]=4;return;
  }
  Replenish(s,owner,id,r[0]);
 }
 static void ReadFleetStores(GameState s,int f,long[] row){
  if(!s.FleetMembers.TryGetValue(f,out var members))return;
  int fuel=1000,ammo=1000,parts=1000;
  foreach(int id in members){
   var r=ShipStores(s,id);if(r==null)continue;
   fuel=Math.Min(fuel,r[Bunker]*1000/1200);ammo=Math.Min(ammo,MagazinePercent(s,id,r));
   parts=Math.Min(parts,Math.Min(r[Spare]*10,1000-r[Overdue]));
  }
  row[Fuel]=fuel;row[Ammo]=ammo;row[Parts]=parts;row[Day]=s.GameTick;
  row[Here]=s.fleetStore.ReadFleetHex(f);row[Strength]=s.fleetStore.ReadTotalHealth(f);row[ShipCount]=s.fleetStore.ReadShipCount(f);
 }
 static void EnduranceReport(GameState s,int id,long[] x){
  var r=ShipStores(s,id);if(r==null)return;
  int type=s.unitStore.ReadType(id);
  x[Endurance]=r[Bunker]/HopCost(type);x[ShellShare]=r[Shells];x[MissileShare]=r[Torpedoes];
  x[SparesShare]=r[Spare];x[FatigueShare]=r[SleepDebt]/10;x[DebtShare]=r[Overdue]/10;x[SupplyLink]=r[LinkState];
  int ammo=MagazinePercent(s,id,r),fuel=r[Bunker]*1000/1200;
  x[Constraint]=Math.Min(ammo,fuel)>r[Spare]*10?3:ammo<fuel?2:1;
 }
 static string EnduranceText(long[] x){
  string link=x[SupplyLink] switch{1=>"Local stock low",2=>"No delivery route",3=>"Under way or engaged",4=>"Conserving",_=>"Supplied"};
  string limit=x[Constraint]==3?"parts":x[Constraint]==2?"ammunition":"fuel";
  return "\n"+x[Endurance]+" jumps · Shells "+x[ShellShare]+" · Missiles "+x[MissileShare]+" · Spares "+x[SparesShare]+"%"+
   "\nFatigue "+x[FatigueShare]+"% · Arrears "+x[DebtShare]+"% · Limit "+limit+" · "+link;
 }
}
