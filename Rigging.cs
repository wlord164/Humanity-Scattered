using System;
using Core.Simulation;
#if VIEW
using OrionPort;
public static partial class Deck {
#else
using Core.Common.ShipDesign;
public static partial class Navy {
#endif
 // One displacement budget for the native designer, auto-fit and the yard.
 // Fixed hull, tanks and drives are outside the mission equipment allowance.
 public static int Allowance(EntitySubtype type)=>type switch{
  EntitySubtype.Corvette=>24,EntitySubtype.Destroyer=>61,EntitySubtype.BattleShip=>111,
  EntitySubtype.MotherShip=>119,_=>int.MaxValue};
 static int PartMass(int tech,int bank){
  if(tech<0||!DefinitionRegistry.Techs.TryGetValue(tech,out var part))return 0;
  int size=Math.Min(3,1+(int)part.ComponentSize);
  if(bank==0)return size*2+(part.WeaponCategory==1?1:0);
  if(bank==1)return part.IsStealthGenerator?3*size:size;
  return bank==2?size*2:1;
 }
 public static int Displacement(EntitySubtype type,int[] payload){
  int n=SlotProfiles.SlotCount(type);
  if(n<=0||payload==null||payload.Length!=3*n+3)return 0;
  int total=0;for(int j=0;j<payload.Length;j++)total+=PartMass(payload[j],j/n);
  return total;
 }
 static int[] BalanceFit(int[] payload,EntitySubtype type,bool protect){
  if(payload==null||!SlotProfiles.IsWeaponClass(type))return payload;
  if(protect&&type==EntitySubtype.Destroyer&&payload.Length>=6)payload[5]=-1;
  int n=SlotProfiles.SlotCount(type),excess=Displacement(type,payload)-Allowance(type);
  // Keep the main gun, drives, and any special-purpose bays. Prefer shedding
  // outboard armour on a raider and removing a secondary gun on a screen.
  for(int pass=0;excess>0&&pass<3;pass++){
   int bank=pass==2?1:protect?pass*2:2-pass*2;
   for(int k=n-1;k>=0&&excess>0;k--){
    int slot=bank*n+k,id=payload[slot];
    if(id<0||bank==0&&k==0||!DefinitionRegistry.Techs.TryGetValue(id,out var tech)||tech.IsBioDispersalBay||tech.IsStealthGenerator)continue;
    excess-=PartMass(id,bank);payload[slot]=-1;
   }
  }
  return payload;
 }
 // Shared traverse classification for the placement readout and live gunner.
 public static int Sector(EntitySubtype type,int slot,int family,int size,bool defence){
  if(defence||family==2)return 0;
  if(family==0&&size>=2&&slot==0)return 1;
  if((type==EntitySubtype.BattleShip||type==EntitySubtype.MotherShip)&&size>0&&(slot==1||slot==2))return slot+1;
  return 4;
 }
#if VIEW
 public static string QuoteLabel(string name,CampaignGame game,FleetRefitPlan.Group group){
  var state=game.TerritorySnapshot?.State;
  if(state==null||!group.SavedDesign)return name;
  foreach(var hull in DefinitionRegistry.Units.Values){
   if(hull.TypeName!=group.Hull||!SlotProfiles.IsWeaponClass(hull.Subtype)||
    !UnitSpawner.TryGetActiveDesign(state,game.Slot,hull.Subtype,out var d)||d.DesignName!=name)continue;
   int n=SlotProfiles.SlotCount(hull.Subtype),mass=0;
   for(int j=0;j<n;j++)mass+=PartMass(d.WeaponSlots[j],0)+PartMass(d.ShieldSlots[j],1)+PartMass(d.ArmorSlots[j],2);
   mass+=PartMass(d.ReactorSlot,3)+PartMass(d.SublightDriveSlot,3)+PartMass(d.JumpDriveSlot,3);
   return name+"   ·   Mass "+mass+"/"+Allowance(hull.Subtype);
  }
  return name;
 }
 public static bool YardAuto(bool ok,EntitySubtype hull,int[] payload){
  if(ok)BalanceFit(payload,hull,false);
  return ok;
 }
 public static string FitLimit(string block,ShipDesignerPanel panel,ShipDesignerPanel.Mount mount,int tech){
  if(block!=null||tech<0||!SlotProfiles.IsWeaponClass(panel._hull))return block;
  int slot=panel.Slot(mount),bank=slot/panel.Count;
  int increase=PartMass(tech,bank)-PartMass(panel._draft[slot],bank);
  int after=Displacement(panel._hull,panel._draft)+increase;
  if(increase>0&&after>Allowance(panel._hull))return "Mass "+after+" / "+Allowance(panel._hull)+". Remove a module or choose a smaller part.";
  return null;
 }
 public static void RigReadout(ShipDesignerPanel panel){
  var type=panel._hull;
  if(!SlotProfiles.IsWeaponClass(type)||panel._status.Tone>=ShipDesignerPanel.Tone.Warn)return;
  int mass=Displacement(type,panel._draft),limit=Allowance(type);
  int i=panel.Slot(panel._selected);string zone="Hull systems";
  if(i>=0&&i<panel.Count){
   zone="Vacant gun mount";
   if(DefinitionRegistry.Techs.TryGetValue(panel._draft[i],out var part)){
    zone=Sector(type,i,part.WeaponCategory,part.ComponentSize,part.IsPointDefense) switch{
      0=>"All bearings",1=>"Bow ±24°",2=>"Port 20–160°",3=>"Starboard 20–160°",_=>"Traversing gun"};
   }
  }else if(i<2*panel.Count)zone="Shield grid";
  else if(i<3*panel.Count)zone="Armour belt";
  if(type==EntitySubtype.Destroyer&&panel._draft[0]>=0&&panel._draft[5]<0)zone+="   ·   Array +18";
  ShipDesignerPanel.Cell("ship_designer_status","Mass "+mass+" / "+limit+"   ·   "+zone,mass>limit?"LabelAlert":"LabelInfo");
 }
#else
 internal static bool FitApproved(bool valid,ref ShipDesign design,ref string error,int[] payload){
  if(!valid)return false;
  int mass=Displacement(design.ShipClass,payload),cap=Allowance(design.ShipClass);
  if(mass<=cap)return true;
  error="Equipment mass "+mass+" exceeds the "+cap+" limit. Remove a module.";design=null;return false;
 }
 internal static int[] SelectFit(int[] payload,GameState s,short o,EntitySubtype type)=>
  BalanceFit(payload,type,PreferenceOf(s,o)==1);
 internal static void StockFit(EntitySubtype type,int[] guns,int shield,int plate,int sub,int jump,int reactor){
  if(!SlotProfiles.IsWeaponClass(type))return;
  int n=SlotProfiles.SlotCount(type);
  int mass=(PartMass(shield,1)+PartMass(plate,2))*n+PartMass(sub,3)+PartMass(jump,3)+PartMass(reactor,3);
  for(int j=0;j<n;j++)mass+=PartMass(guns[j],0);
  for(int j=n-1;j>0&&mass>Allowance(type);j--){
   if(guns[j]<0||UnitSpawner.IsBioBay(guns[j]))continue;
   mass-=PartMass(guns[j],0);guns[j]=-1;
  }
 }
 // Pin all slots when the yard accepts payment. The library can change or
 // disappear while the hull is en route. Every order owns its own copy.
 internal static void BookFit(GameState s,Command cmd){
  int id=cmd.EntityId;var type=DefinitionRegistry.Units[cmd.UnitTypeId].Subtype;
  var r=new int[31];r[0]=s.UnitGeneration(id);r[1]=cmd.Owner;r[2]=cmd.UnitTypeId;r[3]=(int)type;
  bool saved=UnitSpawner.TryGetActiveDesign(s,cmd.Owner,type,out var design);
  int[] auto=saved?null:DesignModule.Payload(s,cmd.Owner,type,-1);
  int n=SlotProfiles.SlotCount(type);
  for(int j=0;j<8;j++){
   r[4+j]=saved?design.WeaponSlots[j]:j<n?auto[j]:-1;
   r[12+j]=saved?design.ShieldSlots[j]:j<n?auto[n+j]:-1;
   r[20+j]=saved?design.ArmorSlots[j]:j<n?auto[2*n+j]:-1;
  }
  r[28]=saved?design.SublightDriveSlot:auto[n*3];r[29]=saved?design.JumpDriveSlot:auto[n*3+1];
  r[30]=saved?design.ReactorSlot:auto[n*3+2];
  Galaxy(s.CombatControl)[Key(Fitting,id)]=r;
 }
 static void CheckRefit(int[] r){
  if(!EmpireIds.Valid(r[1])||r[0]<0||!DefinitionRegistry.Units.TryGetValue(r[2],out var target)||(int)target.Subtype!=r[3])
   throw new System.IO.InvalidDataException("Refit target");
  for(int i=4;i<31;i++)if(r[i]!=-1&&!DefinitionRegistry.Techs.ContainsKey(r[i]))throw new System.IO.InvalidDataException("Refit component");
 }
 internal static void VoidFit(GameState s,int id){
  if(galaxies.TryGetValue(s.CombatControl,out var book))book.Remove(Key(Fitting,id));
 }
 internal static bool CurrentWorkOrder(bool ready,GameState s,int id,int hull){
  return ready&&Galaxy(s.CombatControl).TryGetValue(Key(Fitting,id),out var r)&&
   r[0]==s.UnitGeneration(id)&&r[1]==s.unitStore.Owner[id]&&r[2]==hull;
 }
 internal static void InstallFit(GameState s,int id,EntitySubtype type,short owner){
  var book=Galaxy(s.CombatControl);
  if(!book.Remove(Key(Fitting,id),out var r)||r[0]!=s.UnitGeneration(id)||r[1]!=owner||r[2]!=s.unitStore.ReadType(id)||r[3]!=(int)type)
   throw new System.IO.InvalidDataException("Conflicting refit order");
  var d=new ShipDesign{ShipClass=type,SublightDriveSlot=r[28],JumpDriveSlot=r[29],ReactorSlot=r[30]};
  Array.Copy(r,4,d.WeaponSlots,0,8);Array.Copy(r,12,d.ShieldSlots,0,8);Array.Copy(r,20,d.ArmorSlots,0,8);
  UnitSpawner.ApplyDesignLoadout(s,id,d);
 }
 public static int FreeBerths(GameState s,int id){
  if((uint)id>=(uint)s.nextUnitID||s.unitStore.ReadCurrentHealth(id)<=0)return 0;
  return Math.Max(0,InvasionSystem.TransportCapacity(s.unitStore.ReadType(id))-s.unitStore.ReadTroopsCarried(id));
 }
 internal static bool EmbarkWithinLimit(GameState s,Command cmd){
  if((uint)cmd.PlanetId<(uint)s.nextPlanetId&&ArmyAt(s,cmd.PlanetId)?[Invader]>=0){
   NotificationCenter.Push(cmd.Owner,"Garrison mobilised. Fall back using ground operations.",NotificationCenter.Severity.Warning);
   return false;
  }
  if(cmd.QueueIndex<=0||cmd.QueueIndex<=FreeBerths(s,cmd.EntityId))return true;
  if((uint)cmd.EntityId<(uint)s.nextUnitID&&s.unitStore.Owner[cmd.EntityId]==cmd.Owner)
   NotificationCenter.Push(cmd.Owner,"Not enough troop berths. Select fewer troops.",NotificationCenter.Severity.Warning);
  return false;
 }
#endif
}
