using System;
using System.Linq;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static Link;
static class Integrate{
 static void Wide(MethodDefinition h){
  foreach(var op in h.Body.Instructions)
   if(op.OpCode.OperandType==OperandType.ShortInlineBrTarget)op.OpCode=(OpCode)typeof(OpCodes).GetFields().Single(f=>f.Name.Replace("_","").ToLower()==op.OpCode.Name.Replace(".","")[..^1]).GetValue(null);
 }
 static void Return(Link l,MethodDefinition h,string name){
  Wide(h);foreach(var i in h.Body.Instructions.Where(o=>o.OpCode==OpCodes.Ret).ToArray())Before(h,i,l.Call(name));
 }
 static Instruction Load(VariableDefinition v)=>Instruction.Create(OpCodes.Ldloc,v);
 static Instruction Store(VariableDefinition v)=>Instruction.Create(OpCodes.Stloc,v);
 static VariableDefinition Var(MethodDefinition h,Instruction i)=>i.Operand as VariableDefinition??h.Body.Variables[int.Parse(i.OpCode.Name[^1].ToString())];
 public static void Core(Mono.Cecil.ModuleDefinition m){
  var l=new Link(m,"Navy","Navy");
  Connect(l,m);
  var publish=l.Find("MovementSystem","MoveIdleCombatFleets");Wide(publish);
  var finish=Calls(publish,"Advance").Last();
  Before(publish,finish,Arg(1),Arg(0),Instruction.Create(OpCodes.Ldfld,publish.DeclaringType.Fields.Single(f=>f.Name=="_combatFleets")),l.Call("Pilots"));
  var shoot=l.Find("CombatSystem","FireFleetWeapons");var original=shoot.Body.Instructions[0];
  Before(shoot,original,Arg(0),Arg(1),Arg(2),Arg(3),Instruction.Create(OpCodes.Ldarg,shoot.Parameters[3]),Instruction.Create(OpCodes.Ldarg,shoot.Parameters[4]),l.Call("Batteries"),Instruction.Create(OpCodes.Brfalse,original),Instruction.Create(OpCodes.Ret));
  var get=l.Find("CombatFormations","Get");
  Int(Calls(get,".ctor").Single().Previous.Previous,10);
  l.Replace(l.Find("CombatFlightMotion","Step",11),"Combat");
  var h=l.Find("MovementSystem","ComputeMotion");var at=Calls(h,"Advance").Single();Wide(h);
  Before(h,at,Arg(0),Arg(1),Arg(2));at.Operand=l["Advance"];
  Return(l,l.Find("MovementSystem","SublightSpeedScalePermille"),"Transit");
  Return(l,l.Find("JumpTiming","TravelTicks"),"Travel");
  Return(l,l.Find("WeaponCadence","Reload"),"Reload");
  Return(l,l.Find("PlanetConstructionSystem","BuildTicksFor"),"Build");
  h=l.Find("ShipyardRepairSystem","Tick");
  foreach(var i in h.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldc_I4_S&&(sbyte)i.Operand==100)){i.OpCode=OpCodes.Call;i.Operand=l["Yard"];}
  h=l.Find("CombatSystem","ApplyFleetGroupSalvo");
  Before(h,h.Body.Instructions[0],Instruction.Create(OpCodes.Ldarg,h.Parameters[4]),l.Call("Survive"),Instruction.Create(OpCodes.Starg,h.Parameters[4]));
  h=l.Find("JumpTiming","TotalTicks");at=h.Body.Instructions.First(i=>i.OpCode==OpCodes.Ldc_I4_S);at.OpCode=OpCodes.Call;at.Operand=l["Prep"];
  h=l.Find("CombatFormations","CanSet");Int(h.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4_3),10);
  h=l.Find("CombatControlState","ReadFlight");Wide(h);Int(Calls(h,"get_Layout").Single().Next,10);
  Before(h,h.Body.Instructions[0],Arg(0),Arg(1),Arg(2),l.Call("Read"));
  h=l.Find("CombatControlState","WriteFlight");Before(h,h.Body.Instructions[0],Arg(0),Arg(1),l.Call("Write"));
  h=l.Find("CombatControlState","Clear");Before(h,h.Body.Instructions[0],Arg(0),l.Call("Clear"));
 }
 static void Connect(Link l,Mono.Cecil.ModuleDefinition m){
  var h=l.Find("FleetCombatGroups","RoleForUnit");Wide(h);
  foreach(var ret in h.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())Before(h,ret,Arg(0),Arg(1),l.Call("Wing"));
  h=l.Find("LogisticsSystem","DriveFreighters");
  var at=Calls(h,"TryAddJumpCommandSim").Single();Wide(h);Before(h,at,Arg(1));at.OpCode=OpCodes.Call;at.Operand=l["Freight"];
  h=l.Find("WeaponCadence","Consume");Before(h,h.Body.Instructions[0],Arg(0),Arg(1),l.Call("Salvo"));
  h=l.Find("MilitaryOperationsSystem","Tick");Wide(h);
  at=h.Body.Instructions.First(i=>i.OpCode==OpCodes.Ldfld&&i.Operand is FieldReference f&&f.Name=="Phase");
  var v=Var(h,at.Previous);
  After(h,at,Load(v),Arg(1),Arg(0),Instruction.Create(OpCodes.Ldfld,h.DeclaringType.Fields.Single(f=>f.Name=="_commands")),l.Call("Plan"));
  foreach(var role in new[]{l.Find("AiCombatTactics","PreferredRole"),l.Find("AiCombatTactics/RoleCache","Preferred")}){
   Wide(role);foreach(var i in role.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())Before(role,i,Arg(role.IsStatic?0:1),Arg(role.IsStatic?1:2),l.Call("Fit"));
  }
  h=l.Find("AiCombatTactics","Update",6);Wide(h);
  foreach(var i in Calls(h,"Add").Where(i=>((MethodReference)i.Operand).DeclaringType.FullName.Contains("AiFleetCombatPlan")).ToArray())Before(h,i,Arg(1),Arg(3),l.Call("Command"));
  var threshold=h.Parameters[4];Before(h,h.Body.Instructions[0],Instruction.Create(OpCodes.Ldarg,threshold),Arg(1),Arg(3),l.Call("Threshold"),Instruction.Create(OpCodes.Starg,threshold));
 }
 public static void Client(Mono.Cecil.ModuleDefinition m){
  var l=new Link(m,"Deck","Deck");
  const string v="OrionPort.OrbitalView";
  var choice=l.Find(v,"FindModelChoice");Wide(choice);
  After(choice,Calls(choice,"StockModel").Single(),Arg(3),Instruction.Create(OpCodes.Ldarg,choice.Parameters[3]),l.Call("Miniature"));
  Return(l,l.Find(v,"PlanetDiameter"),"WorldSize");
  foreach(var entry in new[]{"PlaceStar","DrawPlanetaryGunEffects"}){
   var target=l.Find(v,entry);Wide(target);
   foreach(var k0 in target.Body.Instructions.Where(x=>x.Operand is float n&&n==(entry=="PlaceStar"?9f:4.5f)).ToArray())
    After(target,k0,l.Call("Sun"));
  }
  foreach(var entry in new[]{"ZoomedHeight","ApplyCinematic","ResumeFollow"})
   foreach(var op in l.Find(v,entry).Body.Instructions.Where(x=>x.Operand is float n&&n==6f))op.Operand=1.35f;
  l.Replace(l.Find("OrionPort.OrbitalShipFlight","Step"),"Step");
  l.Replace(l.Find(v,"TryWeaponPosition"),"Mount");
  l.Replace(l.Find(v,"KineticBend"),"Straight");
  l.Replace(l.Find("OrionPort.FleetCombatReadout","FormationName"),"Name");
  l.Replace(l.Find(v,"LimitOffset"),"Quiet");
  // Use the same envelope in the broad phase and both final passes.
  foreach(string name in new[]{"KeepRenderedHullsClear","BuildClearancePairs","SolveClearance"}){
   var clear=l.Find(v,name);Wide(clear);
   foreach(var op in clear.Body.Instructions){
    if(op.Operand is float width&&width==.45f)op.Operand=.62f;
    if(name=="KeepRenderedHullsClear"&&op.Operand is float fraction&&fraction==.95f)op.Operand=1f;
    if(name=="KeepRenderedHullsClear"&&op.Operand is int count&&count==128)op.Operand=512;
    if(name=="KeepRenderedHullsClear"&&op.OpCode==OpCodes.Ldc_I4_8)Int(op,12);
   }
  }
  var frame=l.Find(v,"UpdateActorPresentation");Wide(frame);
  After(frame,Calls(frame,"ResolveFollowedShip").Single(),Arg(0),l.Call("Follow"));
  foreach(var op in frame.Body.Instructions.Where(i=>i.Operand is float n&&n==-8f).ToArray())
   After(frame,op,Arg(0),l.Call("CameraResponse"));
  var near=l.Find(v,"NearView");Wide(near);
  Before(near,near.Body.Instructions.Last(i=>i.OpCode==OpCodes.Ret),Arg(1),l.Call("InFrame"));
  var restart=l.Find(v+"/ShipMotion","Restart");Wide(restart);
  Before(restart,Calls(restart,"Launch").Single(),Arg(3),l.Call("ResumeVelocity"));
  var h=l.Find(v+"/ShipMotion","Update");
  foreach(var op in h.Body.Instructions.Where(x=>x.Operand is float f&&f==3600))op.Operand=float.MaxValue;
  h=l.Find("OrionPort.CampaignGame/FormationSlots","Settle");
  var at=Calls(h,"Trim").First();After(h,at,Instruction.Create(OpCodes.Ret));
  l.Replace(l.Find("OrionPort.OperationsPanel","ContactStatus"),"Contact");
  h=l.Find(v,"AddSmoke");foreach(var op in h.Body.Instructions.Where(o=>o.Operand is float f&&f==1.6f))op.Operand=.72f;
  h=l.Find(v,"SpawnDestruction");Wide(h);
  var fragment=Calls(h,".ctor").Single(i=>((MethodReference)i.Operand).DeclaringType.Name=="BlastDebris");
  After(h,fragment,l.Call("Fragment"));
  Before(h,h.Body.Instructions[0],Arg(2),Instruction.Create(OpCodes.Ldc_R4,.73f),Instruction.Create(OpCodes.Mul),Instruction.Create(OpCodes.Starg,h.Parameters[1]));
  h=m.GetType(v).Methods.Single(f=>f.HasBody&&Calls(f,"SpawnDestruction").Any());Wide(h);
  var k=Calls(h,"SpawnDestruction").Single();while(k.Operand is not FieldReference fld||fld.Name!="Item3")k=k.Previous;
  After(h,k,Arg(0),Dup(k.Previous),Dup(k),l.Call("Inherit"));
  var methods=m.GetTypes().SelectMany(t=>t.Methods).Where(o=>o.HasBody).ToArray();
  foreach(var z in methods.Where(z=>z.DeclaringType.FullName.StartsWith("OrionPort.FleetCombat")||z.DeclaringType.FullName.StartsWith("OrionPort.CampaignGame"))){
   foreach(var i in z.Body.Instructions){
    if(i.Operand as string==" OF 4")i.Operand=" OF 11";
    if(i.OpCode==OpCodes.Ldc_I4_4&&i.Next?.OpCode==OpCodes.Rem&&i.Previous?.Previous?.Previous?.Operand is MethodReference mr&&mr.Name=="get_Layout"){Wide(z);Int(i,11);}
   }
  }
  h=methods.Single(o=>o.Body.Instructions.Any(i=>i.Operand is float f&&f==2.399963f)&&Calls(o,"Assign").Any());Wide(h);
  var assign=Calls(h,"Assign").Single();var slot=Var(h,assign.Next);
  at=Calls(h,"UnitGeneration").First(o=>o.Offset>assign.Offset);
  var offset=Var(h,h.Body.Instructions.Last(i=>i.Offset<at.Offset&&i.OpCode.Name.StartsWith("stloc")));
  var state=at.Previous.Previous;var id=at.Previous;
  Console.WriteLine("Slot "+h.Name+" "+offset+" "+state+" "+id);
  var first=state.OpCode==OpCodes.Ldfld?state.Previous:state;
  // Preserve the exact stack shape for the original generation lookup.
  Instruction Dup(Instruction i){var x=Instruction.Create(OpCodes.Nop);x.OpCode=i.OpCode;x.Operand=i.Operand;return x;}
  var list=new System.Collections.Generic.List<Instruction>{Load(offset),Load(slot)};
  for(var i=first;i!=at;i=i.Next)list.Add(Dup(i));list.Add(l.Call("Slot"));list.Add(Store(offset));
  Before(h,first,list.ToArray());
  h=l.Find(v,"SpawnCombatRound");Wide(h);
  var firing=Calls(h,"TryWeaponPosition").Single();
  var aiming=Var(h,Calls(h,"TryCombatActor").Last().Previous);
  var requested=Var(h,firing.Previous.Previous);
  After(h,firing.Previous.Previous,Arg(0),Load(Var(h,firing.Previous.Previous.Previous)),Load(aiming),l.Call("Arc"),Instruction.Create(OpCodes.Dup),Store(requested));
  h=l.Find(v,"DrawCombatShots");Wide(h);
  Before(h,h.Body.Instructions[0],Arg(0),l.Call("Models"));
  var shot=h.Body.Variables.First(o=>o.VariableType.Name=="CombatShot");
  var end=Var(h,Calls(h,"get_End").First().Next);var start=Var(h,Calls(h,"get_Start").First().Next);
  at=Calls(h,"get_Intercepted").First().Previous;
  Before(h,at,Load(end),Arg(0),Load(shot),Arg(1),l.Call("Guide"),Store(end));
  at=Calls(h,"ShieldBubblePoint").First();After(h,at,Load(shot),Load(start),Load(end),l.Call("Surface"));
  h=l.Find(v,"DrawMissile");Calls(h,"Interpolate").First().Operand=l["Boost"];
  h=l.Find(v,"AppendShipExhaust");Wide(h);var key=Var(h,Calls(h,"CombatKey").First().Next);
  at=h.Body.Instructions.Single(i=>i.Operand is float f&&f==1.25f);
  var thrust=Var(h,at.Previous);
  Before(h,at,Load(thrust),Arg(0),Load(key),l.Call("Jets"),Store(thrust));
 }
}
