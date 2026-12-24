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
  FlightFields(m);
  var l=new Link(m,"Navy","Navy");
  var freshSlot=l.Find("Core.Simulation.GameState","ResetPlanetSlot");
  Before(freshSlot,freshSlot.Body.Instructions[0],Arg(0),Arg(1),l.Call("RecycleBody"));
  var ring=l.Find("RingSectionHelper","SpawnSection");Wide(ring);
  foreach(var done in ring.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())Before(ring,done,Arg(0),l.Call("SurveyRing"));
  var generate=m.GetType("Chronos.Simulation.ChronosSimulationHost").Methods.Single(f=>f.Name=="GenerateNewGame"&&f.Parameters.Count==1);
  Wide(generate);
  After(generate,Calls(generate,"PrimeIncomeCache").Single(),Arg(0),l.Call("FoundGalaxy"));
  var validate=l.Find("ShipDesignValidator","TryBuild");Wide(validate);
  Before(validate,validate.Body.Instructions.Last(),Instruction.Create(OpCodes.Ldarg,validate.Parameters[5]),
   Instruction.Create(OpCodes.Ldarg,validate.Parameters[6]),Instruction.Create(OpCodes.Ldarg,validate.Parameters[4]),l.Call("FitApproved"));
  var fit=l.Find("DesignModule","Payload");Wide(fit);
  Before(fit,fit.Body.Instructions.Last(),Arg(0),Arg(1),Arg(2),l.Call("SelectFit"));
  var stock=l.Find("UnitSpawner","ResolveAutoLoadout");Wide(stock);
  Instruction Output(int number)=>Instruction.Create(OpCodes.Ldarg,stock.Parameters[number]);
  Before(stock,stock.Body.Instructions.Last(),Arg(2),Output(4),Instruction.Create(OpCodes.Ldind_Ref),
   Output(5),Instruction.Create(OpCodes.Ldind_I4),Output(6),Instruction.Create(OpCodes.Ldind_I4),
   Output(7),Instruction.Create(OpCodes.Ldind_I4),Output(8),Instruction.Create(OpCodes.Ldind_I4),
   Arg(3),Instruction.Create(OpCodes.Call,l.Find("LoadoutHelper","BestReactorTech")),l.Call("StockFit"));
  var bookFit=l.Find("CommandDispatcher","DispatchUpgradeUnit");Wide(bookFit);
  After(bookFit,Calls(bookFit,"AddActiveEntity").Single(),Arg(1),Arg(2),l.Call("BookFit"));
  var verifyFit=l.Find("UnitRefitSystem","CanProcessQueuedRefit");Wide(verifyFit);
  foreach(var tail in verifyFit.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(verifyFit,tail,Arg(0),Arg(2),Arg(3),l.Call("CurrentWorkOrder"));
  var clearFit=l.Find("CommandDispatcher","ClearQueueWithRefund");
  Before(clearFit,clearFit.Body.Instructions[0],Arg(0),Arg(1),l.Call("VoidFit"));
  var refundFit=l.Find("UnitRefitSystem","CancelQueuedRefitPrimitive");Wide(refundFit);
  After(refundFit,Calls(refundFit,"RefundRefitPrimitive").Single(),Arg(0),Arg(1),l.Call("VoidFit"));
  Calls(l.Find("UnitRefitSystem","ApplyRefit"),"ApplyCurrentLoadout").Single().Operand=l["InstallFit"];
  var embark=l.Find("CommandDispatcher","DispatchEmbarkTroops");Wide(embark);
  Before(embark,embark.Body.Instructions.First(),Arg(1),Arg(2),l.Call("EmbarkWithinLimit"),Instruction.Create(OpCodes.Brfalse,embark.Body.Instructions.Last()));
  foreach(string duty in new[]{"RecruitTroops","MusterTroopCarrier"}){
   var request=l.Find("CommandSystem","TryAdd"+duty+"Command");Wide(request);
   var dispatch=l.Find("CommandDispatcher","Dispatch"+duty);Wide(dispatch);
   var carrierFlag=duty=="RecruitTroops"?OpCodes.Ldc_I4_0:OpCodes.Ldc_I4_1;
   var first=request.Body.Instructions[0];
   Before(request,first,Arg(0),Arg(1),Arg(2),Instruction.Create(carrierFlag),l.Call("RequestMuster"),Instruction.Create(OpCodes.Brtrue,first),Instruction.Create(OpCodes.Ret));
   var start=dispatch.Body.Instructions[0];
   Before(dispatch,start,Arg(1),Arg(2),Instruction.Create(carrierFlag),l.Call("ConfirmMuster"),Instruction.Create(OpCodes.Brtrue,start),Instruction.Create(OpCodes.Ret));
  }
  var unload=l.Find("CommandDispatcher","DispatchDisembarkTroops");Wide(unload);
  var reliefStart=unload.Body.Instructions.First();
  Before(unload,reliefStart,Arg(1),Arg(2),l.Call("FieldReserve"),Instruction.Create(OpCodes.Brfalse,reliefStart),Instruction.Create(OpCodes.Ret));
  var voyage=l.Find("MovementSystem","Tick");Wide(voyage);
  var travel=Calls(voyage,"JumpSpeed").Single();
  After(voyage,travel,Arg(1),Load(Var(voyage,travel.Previous)),l.Call("StartHop"));
  var buy=l.Find("ProductionModule","PickMilitary");Wide(buy);
  var type=Var(buy,Calls(buy,"IsHullTechResearched").Single().Previous);
  After(buy,Calls(buy,"Noisy").Single(),Arg(1),Load(type),l.Call("YardPriority"));
  var intel=l.Find("StrategicObservationAccess","UnitVisible",4);
  Wide(intel);
  foreach(var end in intel.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(intel,end,Arg(0),Arg(1),Arg(2),l.Call("ContactAllowed"));
  foreach(var (host,method,filter) in new[]{
    ("StrategicSensors","UnitVisible","OnScope"),("AiWorld","SeesFleet","AiScope"),
    ("FleetBattleOrders","ValidFleetFocus","FocusScope"),("FleetStance","MayAttack","StanceScope"),
    ("CombatTargetDecisions","Eligible","AimScope"),("FleetBattleOrders","CanSet","OrderScope"),
    ("FleetBattleOrders","Get","HeldScope"),("CombatSystem","BuildTargetQueue","CullQueue")}){
   var checkScope=l.Find(host,method);Wide(checkScope);int offset=checkScope.IsStatic?0:1;
   foreach(var end in checkScope.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray()){
    if(filter=="CullQueue"||filter=="HeldScope")Before(checkScope,end,Arg(offset),Arg(offset+1),l.Call(filter));
    else if(filter=="OrderScope")Before(checkScope,end,Arg(0),Arg(2),Arg(3),Instruction.Create(OpCodes.Ldarg,checkScope.Parameters[4]),l.Call(filter));
    else Before(checkScope,end,Arg(offset),Arg(offset+1),Arg(offset+2),l.Call(filter));
   }
  }
  l.Replace(l.Find("GroundModule","KnownGarrison"),"ExpectedGuard");
  foreach(string plan in new[]{"Prepare","Land","RequiredForce"}){
   var invade=l.Find("GroundModule",plan);Wide(invade);
   foreach(string call in new[]{"Militia","DefenseBonusPermille"}){
    foreach(var forecast in Calls(invade,call).ToArray()){
     Before(invade,forecast,Arg(invade.IsStatic?0:1));
     forecast.Operand=l.Call(call=="Militia"?"ExpectedMilitia":"ExpectedWall").Operand;
    }
   }
  }
  foreach(string phase in new[]{"Prepare","Land","RouteFleet"}){
   var plan=l.Find("GroundModule",phase);Wide(plan);
   foreach(var orbitCheck in Calls(plan,"ClearForLanding").ToArray()){
    var hex=Var(plan,orbitCheck.Previous);
    if(phase=="RouteFleet")After(plan,orbitCheck,Arg(1),Load(hex),Arg(2),Arg(3),l.Call("CoverApproach"));
    else After(plan,orbitCheck,Arg(1),Load(hex),l.Call("AssaultOrbit"));
   }
  }
  var flank=l.Find("FleetBattleOrders","Set");Wide(flank);
  var rangeCall=Calls(flank,"Between").Single();
  var targetId=Var(flank,rangeCall.Previous.Previous);
  After(flank,rangeCall,Arg(0),Arg(1),Load(targetId),l.Call("FlankDistance"));
  var nav=l.Find("CommandDispatcher","DispatchAttackNavigation");Wide(nav);
  After(nav,nav.Body.Instructions.Single(i=>i.Operand is FieldReference field&&field.Name=="TargetFleetId"),Arg(1),Arg(3),l.Call("NavigateScope"));
  var motion=l.Find("Chronos.Simulation.ChronosMotionSnapshot","Capture");
  Wide(motion);
  var unit=motion.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj&&i.Operand is MethodReference c&&c.DeclaringType.Name=="ChronosUnitPose");
  var stateLocal=motion.Body.Variables.Single(i=>i.VariableType.FullName=="Core.Simulation.GameState");
  After(motion,unit,Load(stateLocal),l.Call("Orient"));
  var table=motion.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj&&i.Operand is MethodReference c&&
   c.DeclaringType is GenericInstanceType g&&g.GenericArguments.Last().Name=="ChronosUnitPose");
  After(motion,table,Instruction.Create(OpCodes.Dup),Arg(0),Arg(1),Arg(2),l.Call("ReservePoses"));
  var snapshot=motion.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj&&i.Operand is MethodReference c&&c.DeclaringType==motion.DeclaringType);
  After(motion,snapshot,Instruction.Create(OpCodes.Dup),Arg(0),l.Call("RecordPoses"));
  Connect(l,m);
  const string ns="Chronos.Simulation.Narrative.NarrativeSystem";
  var trigger=l.Find(ns,"Eligible",3);Wide(trigger);
  var check=Calls(trigger,"Evaluate").Last();After(trigger,check,Arg(0),Arg(1),l.Call("Condition"));
  var politics=l.Find(ns,"Tick");Before(politics,politics.Body.Instructions[0],Arg(1),l.Call("Govern"));
  var vote=l.Find(ns,"ResolveAccepted");Wide(vote);
  var vo=vote.Body.Instructions[0];
  Before(vote,vo,Arg(0),Arg(1),Arg(2),l.Call("Policy"),Instruction.Create(OpCodes.Starg,vote.Parameters[2]),Arg(0),Arg(1),Arg(2),l.Call("Decide"),Instruction.Create(OpCodes.Brfalse,vo),Instruction.Create(OpCodes.Ret));
  var text=l.Find(ns,"Expand");Wide(text);
  Before(text,text.Body.Instructions[0],Arg(0),Arg(1),Arg(2),l.Call("Debate"),Instruction.Create(OpCodes.Starg,text.Parameters[2]));
  var capture=l.Find("Chronos.Simulation.ChronosPresentationSnapshot",".ctor",7);
  Before(capture,capture.Body.Instructions.Last(),Arg(1),Arg(2),l.Call("Publish"));
  var tempo=l.Find("Chronos.Simulation.ChronosSimulationSession","ApplyPendingLifecycleChanges");
  After(tempo,Calls(tempo,"GameTickPermilleFor").Single(),l.Call("FixedRate"));
  var clock=l.Find("Chronos.Simulation.ChronosEpochWorker`1","AdvanceClock");
  var tick=Calls(clock,"Tick").Single();tick.OpCode=OpCodes.Call;tick.Operand=l["Pulse"];
  var extractView=l.Find("AiEmpireView","Extract");
  Before(extractView,extractView.Body.Instructions[0],Arg(0),Arg(1),l.Call("FileSorties"));
  var mergeView=l.Find("AiEmpireView","Merge");
  Before(mergeView,mergeView.Body.Instructions[0],Arg(0),Arg(1),l.Call("CommitSorties"));
  var joinBrain=l.Find("FleetModule","Consolidate");Wide(joinBrain);
  var mergeCall=Calls(joinBrain,"TryAddRendezvousMergeCommand").Single();
  Before(joinBrain,mergeCall,Arg(1));mergeCall.OpCode=OpCodes.Call;mergeCall.Operand=l["AssembleReady"];
  // Adjust only the discretionary alloy buffer, before the native policy,
  // consumption, queue and treaty reserves and market quote are applied.
  var cash=l.Find("EconomyModule","Liquidity");Wide(cash);
  var floor=Calls(cash,"Floor").Single();
  var buffer=cash.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4&&(int)i.Operand==1000&&i.Next.OpCode==OpCodes.Conv_I8&&i.Offset<floor.Offset&&i.Previous.OpCode==OpCodes.Br&&i.Previous.Operand==i.Next.Next);
  After(cash,buffer,Arg(0),l.Call("CashBuffer"));
  var fleetBrain=l.Find("FleetModule","Run");
  Before(fleetBrain,fleetBrain.Body.Instructions[0],Arg(1),l.Call("ReviewMissions"));
  foreach(string module in new[]{"WarModule","DefenseModule","GroundModule","FleetModule","RaiderModule"}){
   foreach(var order in l.Find(module,"Run").DeclaringType.Methods.Where(x=>x.HasBody)){
    foreach(var sortieCall in Calls(order,"TryAddFleetJumpCommand").Concat(Calls(order,"TryAddInvadePlanetCommand")).ToArray()){
     var ctx=order.Parameters.Single(x=>x.ParameterType.Name=="AiContext");Wide(order);
     Before(order,sortieCall,Instruction.Create(OpCodes.Ldarg,ctx));sortieCall.OpCode=OpCodes.Call;
     sortieCall.Operand=l[((MethodReference)sortieCall.Operand).Name=="TryAddFleetJumpCommand"?"StaffSail":"ReviewLanding"];
    }
   }
  }
  var recovery=l.Find("UnitSpawner","Tick");
  Before(recovery,recovery.Body.Instructions[0],Arg(0),Arg(1),l.Call("RecoveryTick"));
  var retire=l.Find("Core.Fleet.FleetSystem","DisbandFleet");Wide(retire);
  Before(retire,Calls(retire,"KillUnit").Single(),Instruction.Create(OpCodes.Dup),Arg(0),Instruction.Create(OpCodes.Ldfld,retire.DeclaringType.Fields.Single(x=>x.Name=="_state")),l.Call("Demobilize"));
  var killed=l.Find("Core.Fleet.FleetSystem","KillUnit");
  Before(killed,killed.Body.Instructions[0],Arg(0),Instruction.Create(OpCodes.Ldfld,killed.DeclaringType.Fields.Single(x=>x.Name=="_state")),Arg(1),l.Call("Retire"));
  var damage=l.Find("Core.Fleet.FleetSystem","ApplyGroupDamage");Wide(damage);
  var share=Calls(damage,"get_Hull").Single();
  var victimId=Var(damage,share.Previous.Previous.Previous.Previous.Previous);
  if(victimId.VariableType.FullName!="System.Int32")throw new InvalidDataException("Damage identity");
  After(damage,share,Arg(0),Instruction.Create(OpCodes.Ldfld,damage.DeclaringType.Fields.Single(x=>x.Name=="_state")),Load(victimId),l.Call("Wound"));
  var raw=l.Find("CombatSystem","ApplyRawSalvoToTarget");Wide(raw);
  var health=raw.Body.Instructions.Single(i=>i.Operand is FieldReference a&&a.Name=="CurrentHealth");
  Before(raw,health.Next.Next.Next.Next,Arg(1),Instruction.Create(OpCodes.Ldarg,raw.Parameters[3]),l.Call("DirectWound"));
  var shields=l.Find("FleetHullPools","RegenerateShields");Wide(shields);
  After(shields,Calls(shields,"get_ShieldRegenMonthlyPct").Single(),Arg(0),Load(Var(shields,Calls(shields,"ReadShield").Single().Previous)),l.Call("Recharge"));
  var yard=l.Find("ShipyardRepairSystem","Tick");Wide(yard);
  var hp=yard.Body.Instructions.Single(i=>i.Operand is FieldReference a&&a.Name=="CurrentHealth");
  var restore=yard.Body.Instructions.First(i=>i.Offset>hp.Offset&&i.OpCode==OpCodes.Stind_I4);
  After(yard,restore,Arg(1),Load(Var(yard,hp.Next)),Load(Var(yard,restore.Previous.Previous)),l.Call("Rebuild"));
  After(damage,Calls(damage,"Sort").First(),Arg(0),Instruction.Create(OpCodes.Ldfld,damage.DeclaringType.Fields.Single(x=>x.Name=="_state")),Arg(1),Arg(0),Instruction.Create(OpCodes.Ldfld,damage.DeclaringType.Fields.Single(x=>x.Name=="_damageMembers")),l.Call("DirectHit"));
  After(damage,Calls(damage,"HoldOn").Single(),Arg(0),Instruction.Create(OpCodes.Ldfld,damage.DeclaringType.Fields.Single(x=>x.Name=="_state")),Arg(1),l.Call("MustHold"));
  var forget=l.Find("CombatControlState","RemoveUnit");
  Before(forget,forget.Body.Instructions[0],Arg(0),Arg(1),l.Call("ForgetGuns"));
  var hit=l.Find("CombatSystem","ApplyWeaponHit");Wide(hit);
  var pd=Calls(hit,"ApplyPointDefense").Single();
  Before(hit,pd,Instruction.Create(OpCodes.Ldarg,hit.Parameters[8]));pd.Operand=l["ScreenMissile"];
  After(hit,Calls(hit,"Capture").First(),Arg(1),l.Call("Impact"));
  Before(hit,hit.Body.Instructions[0],Instruction.Create(OpCodes.Ldarg,hit.Parameters[5]),Arg(1),l.Call("Shooter"),Instruction.Create(OpCodes.Starg,hit.Parameters[5]));
  var firstHit=hit.Body.Instructions[0];
  Before(hit,firstHit,new[]{Arg(0)}.Concat(hit.Parameters.Select(p=>Instruction.Create(OpCodes.Ldarg,p))).Concat(new[]{l.Call("SplitVolley"),Instruction.Create(OpCodes.Brfalse,firstHit),Instruction.Create(OpCodes.Ret)}).ToArray());
  var victim=Var(hit,Calls(hit,"Impact").Single().Next);
  foreach(var pair in new[]{("ApplyFleetGroupSalvo","FleetRound"),("ApplyRawSalvoToTarget","FixedRound")}){
   var apply=Calls(hit,pair.Item1).Single();
   Before(hit,apply,Instruction.Create(OpCodes.Ldarg,hit.Parameters[3]),Instruction.Create(OpCodes.Ldarg,hit.Parameters[4]),Load(victim),Instruction.Create(OpCodes.Ldarg,hit.Parameters[7]),Instruction.Create(OpCodes.Ldarg,hit.Parameters[8]));
   Before(hit,apply,Instruction.Create(OpCodes.Ldarg,hit.Parameters[5]));
   apply.OpCode=OpCodes.Call;apply.Operand=l[pair.Item2];
  }
  var send=Calls(hit,"Publish").Single();Before(hit,send,Arg(1));send.OpCode=OpCodes.Call;send.Operand=l["SendSalvo"];
  var repel=l.Find("CombatSystem","Tick");
  Before(repel,repel.Body.Instructions[0],Arg(0),Arg(1),Arg(2),l.Call("Repel"));
  var landing=l.Find("InvasionRules","LandingBlock");Wide(landing);
  foreach(var tail in landing.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(landing,tail,Arg(0),Arg(2),Arg(3),l.Call("BoardingBlock"));
  var landingOrder=l.Find("CommandDispatcher","DispatchInvadePlanet");Wide(landingOrder);
  var fieldSubmit=l.Find("CommandSystem","TryAddReviewedLandingCommand");Wide(fieldSubmit);
  var queueStart=fieldSubmit.Body.Instructions[0];
  Before(fieldSubmit,queueStart,Arg(0),Arg(1),Arg(2),Arg(3),Instruction.Create(OpCodes.Ldarg,fieldSubmit.Parameters[3]),l.Call("QueueField"),Instruction.Create(OpCodes.Brfalse,queueStart),Instruction.Create(OpCodes.Ret));
  var orderStart=landingOrder.Body.Instructions[0];
  Before(landingOrder,orderStart,Arg(1),Arg(2),l.Call("ResolveField"),Instruction.Create(OpCodes.Brfalse,orderStart),Instruction.Create(OpCodes.Ret));
  var assign=landingOrder.Body.Instructions.Single(i=>i.Operand is FieldReference f&&f.Name=="InvasionOwner");
  After(landingOrder,landingOrder.Body.Instructions.SkipWhile(i=>i!=assign).First(i=>i.OpCode==OpCodes.Stelem_I2),Arg(1),Arg(2),l.Call("TouchDown"));
  var rounds=l.Find("InvasionSystem","Tick");Wide(rounds);
  var ownerField=rounds.Body.Instructions.Single(i=>i.Operand is FieldReference f&&f.Name=="InvasionOwner"&&i.Next.Next.OpCode==OpCodes.Ldelem_I2);
  After(rounds,ownerField.Next.Next,Arg(1),Load(Var(rounds,ownerField.Next)),l.Call("UnmanagedBattle"));
  var production=l.Find("FactionRules","Output");Wide(production);
  foreach(var tail in production.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(production,tail,Arg(0),Arg(1),l.Call("DamageOutput"));
  var factions=l.Find("FactionRules","Read");Wide(factions);
  foreach(var exit in factions.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(factions,exit,Arg(0),Arg(1),l.Call("ProvincialStrength"));
  var poll=l.Find("PoliticsLife","Support");Wide(poll);
  foreach(var exit in poll.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(poll,exit,Arg(0),Arg(1),Arg(2),Arg(3),l.Call("CaucusSupport"));
  var succession=l.Find("PoliticsLife","Crown");Wide(succession);
  foreach(var exit in succession.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(succession,exit,Arg(0),Arg(1),Arg(2),l.Call("Investiture"));
  var putsch=l.Find("FactionSystem","Coup");Wide(putsch);var startPlot=putsch.Body.Instructions[0];
  Before(putsch,startPlot,Arg(0),Arg(1),Arg(2),l.Call("ResistCoup"),Instruction.Create(OpCodes.Brfalse,startPlot),Instruction.Create(OpCodes.Ret));
  var uprising=l.Find("UprisingRules","Start");Wide(uprising);
  foreach(var exit in uprising.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(uprising,exit,Arg(0),Arg(1),l.Call("Secession"));
  var union=l.Find("UprisingRules","Finish");Wide(union);
  Before(union,union.Body.Instructions[0],Arg(0),Arg(1),Arg(2),Arg(3),l.Call("CivilSettlement"));
  var settled=l.Find("Diplomacy","EndWarCore");Wide(settled);
  var movedTitle=l.Find("Diplomacy","TransferHexOwnership");
  Before(movedTitle,movedTitle.Body.Instructions[0],Arg(1),Arg(2),Arg(3),l.Call("VacateSystem"));
  Before(settled,Calls(settled,"SettleWar").Single(),Arg(1),Arg(2),Arg(3),l.Call("WithdrawOccupation"));
  After(settled,Calls(settled,"RefreshIsAtWar").Last(),Arg(1),Arg(2),Arg(3),l.Call("AfterPeace"));
  // Keep the normal operative pool and security checks for every empire.
  // The stock AI-only deployment caps conflict with shared agency rules.
  var spy=l.Find("EspionageRules","Block");Wide(spy);
  var aiLimits=spy.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldfld&&i.Operand is FieldReference f&&f.Name=="IsAI").ToArray();
  if(aiLimits.Length!=2)throw new Exception("Unexpected operative limits");
  foreach(var roleTest in aiLimits)After(spy,roleTest,Instruction.Create(OpCodes.Pop),Instruction.Create(OpCodes.Ldc_I4_0));
  var arrivals=l.Find("PopulationMigration","Arrivals");
  Before(arrivals,arrivals.Body.Instructions[0],Arg(0),l.Call("HoldPassengers"));
  var shelling=l.Find("BombardmentRules","Strike");Wide(shelling);
  Before(shelling,shelling.Body.Instructions[0],Arg(0),Arg(1),Arg(2),l.Call("SurfaceStrike"));
  foreach(var exit in shelling.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(shelling,exit,Arg(0),Arg(2),l.Call("Debrief"));
  foreach(string name in new[]{"Peace","AcceptPlainPeace"}){
   var seek=l.Find("DiplomacyModule",name);Wide(seek);
   var interest=seek.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldc_I4_S&&(sbyte)i.Operand==70).ToArray();
   if(interest.Length!=(name=="Peace"?2:3))throw new Exception("Diplomatic thresholds changed");
   foreach(var gate in interest)After(seek,gate,Arg(seek.IsStatic?0:1),l.Call("SeekTerms"));
  }
  var validLift=l.Find("CommandDispatcher","ValidTroopTransport");Wide(validLift);
  foreach(var tail in validLift.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(validLift,tail,Arg(0),Arg(2),l.Call("SafeToTransfer"));
  var scrap=l.Find("Core.Fleet.FleetSystem","ScuttleUnit");
  Before(scrap,scrap.Body.Instructions[0],Arg(0),Arg(1),l.Call("PrepareScuttle"));
  var resolve=l.Find("CombatSystem","ResolveAttacksCore");
  Before(resolve,resolve.Body.Instructions[0],Arg(0),Arg(1),l.Call("AdvanceFire"));
  var publish=l.Find("MovementSystem","MoveIdleCombatFleets");Wide(publish);
  var finish=Calls(publish,"Advance").Last();
  Before(publish,finish,Arg(1),Arg(0),Instruction.Create(OpCodes.Ldfld,publish.DeclaringType.Fields.Single(f=>f.Name=="_combatFleets")),l.Call("Pilots"));
  // AI-only engagements formerly polled weapons every fifth tick, which
  // re-batched independent deadlines. Resolve all battles on the same clock.
  var polling=resolve.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4_5);
  Int(polling,1);
  l.Replace(l.Find("CombatSystem","FireFleetWeapons"),"Batteries");
  var change=l.Find("CombatRoleChanges","Advance");
  Before(change,change.Body.Instructions[0],Arg(0),l.Call("ActiveRoles"));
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
  var dockId=Var(h,Calls(h,"HasShipyardModule").Single().Previous);
  var budget=h.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4_S&&(sbyte)i.Operand==100);
  budget.OpCode=OpCodes.Call;budget.Operand=l["Yard"];After(h,budget,Arg(1),Load(dockId),l.Call("DockRate"));
  var belts=l.Find("AsteroidMining","Mined");Wide(belts);
  foreach(var tail in belts.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())Before(belts,tail,Arg(0),Arg(1),l.Call("ActiveBelt"));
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
  h=l.Find("LogisticsSystem","Tick");Before(h,h.Body.Instructions[0],Arg(0),Arg(1),l.Call("DirectLoads"));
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
  // Change only the validated data read. Keep the engine's path checks,
  // exception handling, cancellation cleanup and native publication.
  var decode=l.Find(v,"DecodeModel");Wide(decode);
  var allocate=Calls(decode,"AllocateUninitializedArray").Single();
  var raw=allocate.Previous.Previous.Previous;
  var length=Var(decode,raw);
  var input=decode.Body.Variables.Single(x=>x.VariableType.FullName=="System.IO.FileStream");
  var decoded=Calls(decode,"DecodeRuntimeGlb").Single();
  if(length.VariableType.FullName!="System.Int64"||allocate.Previous.Previous.OpCode!=OpCodes.Conv_I4)
   throw new InvalidDataException("Unexpected model read");
  var read=decode.Body.Instructions.SkipWhile(i=>i!=raw).TakeWhile(i=>i!=decoded.Next).ToArray();
  Before(decode,raw,Load(input),Load(length),Instruction.Create(OpCodes.Conv_I4),Arg(0),Arg(1),Arg(2),l.Call("StreamHull"));
  foreach(var removed in read)decode.Body.Instructions.Remove(removed);
  const string designer="OrionPort.ShipDesignerPanel";
  var quote=l.Find("OrionPort.FleetRefitPanel","UpdateRows");Wide(quote);
  var groupRow=quote.Body.Variables.Single(local=>local.VariableType.FullName=="Core.Simulation.FleetRefitPlan/Group");
  After(quote,Calls(quote,"get_Design").Single(),Arg(1),Load(groupRow),l.Call("QuoteLabel"));
  var statPanel=l.Find(designer,"DrawStats");Wide(statPanel);
  foreach(var tail in statPanel.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(statPanel,tail,Arg(0),l.Call("RigReadout"));
  var blockFit=l.Find(designer,"FitBlock");Wide(blockFit);
  foreach(var tail in blockFit.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(blockFit,tail,Arg(0),Arg(1),Arg(2),l.Call("FitLimit"));
  var autoFit=l.Find("OrionPort.CampaignGame","AutoFitDesign");Wide(autoFit);
  foreach(var tail in autoFit.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(autoFit,tail,Arg(1),Arg(2),l.Call("YardAuto"));
  var findShip=l.Find(v,"FindShip");Wide(findShip);
  foreach(var lastShip in findShip.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())
   Before(findShip,lastShip,Arg(0),Arg(1),Arg(2),l.Call("Followable"));
  const string invasion="OrionPort.GroundInvasionPanel";
  l.Replace(l.Find(invasion,"DrawSurface"),"ReliefPanel");
  var fieldTick=l.Find(invasion,"Update");Wide(fieldTick);
  Before(fieldTick,fieldTick.Body.Instructions.First(),Arg(0),Arg(1),Arg(2),l.Call("FieldControls"));
  var fieldClose=l.Find(invasion,"Close");Wide(fieldClose);
  Before(fieldClose,fieldClose.Body.Instructions.First(),l.Call("CloseDesk"));
  var envelope=l.Find("OrionPort.CampaignGame","SubmitGroundLanding");Wide(envelope);
  foreach(string op in new[]{"GroundLandingBlock","ReviewBlock"})
   After(envelope,Calls(envelope,op).Single(),Arg(3),l.Call("FieldEnvelope"));
  var ground=l.Find(invasion,"DrawForces");Wide(ground);
  foreach(var op in new[]{"ReadGarrisonTroops","Militia","DefenderStrength","ReadInvasionTroops"}){
   var owner=op=="ReadInvasionTroops"?Instruction.Create(OpCodes.Ldarg,ground.Parameters[3]):Arg(3);
   After(ground,Calls(ground,op).Single(),Arg(1),owner,l.Call("ReportedForces"));
  }
  Before(ground,ground.Body.Instructions.Last(),Arg(1),Arg(3),Instruction.Create(OpCodes.Ldarg,ground.Parameters[3]),l.Call("GroundLabels"));
  l.Replace(l.Find(invasion,"Losses"),"LossForecast");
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
  var controls=l.Find("OrionPort.CampaignController","HandleCaptureShortcuts");
  var nativeKeys=controls.Body.Instructions[0];Wide(controls);
  Before(controls,nativeKeys,Arg(0),l.Call("DirectorKeys"),Instruction.Create(OpCodes.Brfalse,nativeKeys),Instruction.Create(OpCodes.Ldc_I4_1),Instruction.Create(OpCodes.Ret));
  var outline=l.Find(v,"Outline");Wide(outline);var startOutline=outline.Body.Instructions[0];
  Before(outline,startOutline,Arg(0),l.Call("Screening"),Instruction.Create(OpCodes.Brfalse,startOutline),Instruction.Create(OpCodes.Ret));
  var reset=l.Find(v,"ResetCombatPresentation");Before(reset,reset.Body.Instructions[0],Arg(0),l.Call("StandDown"));
  var row=l.Find("OrionPort.FleetSelectionView","BindRow");Wide(row);
  Before(row,Calls(row,"Clip").Single().Previous,Arg(1),Arg(2),Instruction.Create(OpCodes.Ldarg,row.Parameters[4]),l.Call("ReadDamage"));
  var combatDraw=l.Find(v,"DrawOrbitalCombat");Wide(combatDraw);
  Before(combatDraw,combatDraw.Body.Instructions[0],Arg(0),Arg(1),l.Call("Traffic"));
  After(combatDraw,Calls(combatDraw,"AppendShipExhaust").Single(),Arg(0),l.Call("Highlights"));
  var pose=l.Find(v,"TryGetActorPose");Wide(pose);
  After(pose,pose.Body.Instructions.Last(i=>i.OpCode==OpCodes.Stind_I4),Arg(0),Arg(2),l.Call("UnitPose"));
  var rejected=pose.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldc_I4_0&&i.Next.OpCode==OpCodes.Ret);
  After(pose,rejected,Arg(0),Arg(1),Arg(2),Arg(3),l.Call("TransferPose"));
  var quality=l.Find(v,"ResolveModelQuality");Wide(quality);
  var texture=Calls(quality,"Min").Single(i=>((MethodReference)i.Operand).ReturnType.Name=="UInt32");
  After(quality,texture,l.Call("FleetTexture"));
  var frame=l.Find(v,"UpdateActorPresentation");Wide(frame);
  var motionFrame=Calls(frame,"TrackUnseenShips").Single().Previous;
  if(motionFrame.OpCode!=OpCodes.Ldfld||((FieldReference)motionFrame.Operand).FieldType.Name!="ChronosMotionSnapshot")throw new InvalidDataException("Camera snapshot "+motionFrame);
  After(frame,Calls(frame,"KeepRenderedHullsClear").Single(),Arg(0),Dup(motionFrame.Previous),Dup(motionFrame),l.Call("FrameSubject"));
  After(frame,Calls(frame,"ResolveFollowedShip").Single(),Arg(0),l.Call("Follow"));
  foreach(var op in frame.Body.Instructions.Where(i=>i.Operand is float n&&n==-8f).ToArray())
   After(frame,op,Arg(0),l.Call("CameraResponse"));
  var near=l.Find(v,"NearView");Wide(near);
  Before(near,near.Body.Instructions.Last(i=>i.OpCode==OpCodes.Ret),Arg(1),l.Call("InFrame"));
  // Use the exact timing of visible actors, including pauses and speed changes.
  var contacts=Calls(frame,"UpdateContactPositions").Single();
  var contactMethod=(MethodReference)contacts.Operand;
  var step=new VariableDefinition(contactMethod.Parameters[2].ParameterType);
  var seconds=new VariableDefinition(contactMethod.Parameters[3].ParameterType);
  frame.Body.Variables.Add(step);frame.Body.Variables.Add(seconds);
  Before(frame,contacts,Store(seconds),Instruction.Create(OpCodes.Dup),Store(step),Load(seconds));
  var hidden=l.Find(v,"TrackUnseenShips");Wide(hidden);
  var unseen=Calls(frame,"TrackUnseenShips").Single();
  hidden.Parameters.Add(new ParameterDefinition(step.VariableType));
  hidden.Parameters.Add(new ParameterDefinition(seconds.VariableType));
  Before(frame,unseen,Load(step),Load(seconds));
  After(frame,unseen,Arg(0),l.Call("HoldTransfers"));
  var actor=Var(hidden,Calls(hidden,"TryGetActorPose").Single().Previous.Previous);
  if(actor.VariableType.Name!="OrbitalObject")throw new InvalidDataException("Unexpected unseen actor pose");
  var track=Calls(hidden,"Track").Single();
  Before(hidden,track,Arg(0),Instruction.Create(OpCodes.Ldloca,actor),Arg(2),Arg(3));
  track.OpCode=OpCodes.Call;track.Operand=l["HiddenFlight"];
  var smooth=l.Find(v,"SmoothActor");Wide(smooth);
  var resume=Calls(smooth,"Resume").Single();
  Before(smooth,resume,Arg(0));resume.OpCode=OpCodes.Call;resume.Operand=l["Reenter"];
  var restart=l.Find(v+"/ShipMotion","Restart");Wide(restart);
  Before(restart,Calls(restart,"Snap").Single(),Arg(3),Arg(0),l.Call("Parked"));
  Before(restart,Calls(restart,"Launch").Single(),Arg(3),Arg(0),l.Call("ResumeVelocity"));
  After(restart,Calls(restart,"Launch").Single(),Arg(3),Arg(0),l.Call("ResumeBow"));
  var h=l.Find(v+"/ShipMotion","Update");
  foreach(var op in h.Body.Instructions.Where(x=>x.Operand is float f&&f==3600))op.Operand=float.MaxValue;
  h=l.Find("OrionPort.CampaignGame/FormationSlots","Settle");
  var at=Calls(h,"Trim").First();After(h,at,Instruction.Create(OpCodes.Ret));
  l.Replace(l.Find("OrionPort.OperationsPanel","ContactStatus"),"Contact");
  h=l.Find(v,"AddSmoke");foreach(var op in h.Body.Instructions.Where(o=>o.Operand is float f&&f==1.6f))op.Operand=.72f;
  h=l.Find(v,"SpawnDestruction");Wide(h);
  var floorSize=h.Body.Instructions.Single(x=>x.Operand is float f&&f==.2f&&x.Next.Operand is float limit&&limit==4f);
  floorSize.Operand=.018f;
  var fragment=Calls(h,".ctor").Single(i=>((MethodReference)i.Operand).DeclaringType.Name=="BlastDebris");
  After(h,fragment,l.Call("Fragment"));
  Before(h,h.Body.Instructions[0],Arg(2),Instruction.Create(OpCodes.Ldc_R4,.73f),Instruction.Create(OpCodes.Mul),Instruction.Create(OpCodes.Starg,h.Parameters[1]));
  h=l.Find(v,"BlastScale");Wide(h);
  foreach(var exit in h.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ret).ToArray())Before(h,exit,Arg(0),l.Call("LossSize"));
  h=m.GetType(v).Methods.Single(f=>f.HasBody&&Calls(f,"SpawnDestruction").Any());Wide(h);
  var k=Calls(h,"SpawnDestruction").Single();while(k.Operand is not FieldReference fld||fld.Name!="Item3")k=k.Previous;
  After(h,k,Arg(0),Dup(k.Previous),Dup(k),l.Call("RecordLoss"));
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
  var first=state.OpCode==OpCodes.Ldfld?state.Previous:state;
  // Preserve the exact stack shape for the original generation lookup.
  Instruction Dup(Instruction i){var x=Instruction.Create(OpCodes.Nop);x.OpCode=i.OpCode;x.Operand=i.Operand;return x;}
  var list=new System.Collections.Generic.List<Instruction>{Load(offset),Load(slot)};
  for(var i=first;i!=at;i=i.Next)list.Add(Dup(i));list.Add(l.Call("Slot"));list.Add(Store(offset));
  Before(h,first,list.ToArray());
  h=l.Find(v,"ReadCombatEvents");Wide(h);
  var enqueue=Calls(h,"Enqueue").Single(i=>((MethodReference)i.Operand).DeclaringType.Name=="CombatSalvoQueue");
  Before(h,enqueue,Arg(0),Arg(1));enqueue.OpCode=OpCodes.Call;enqueue.Operand=l["Prime"];
  h=l.Find(v,"SpawnCombatRound");Wide(h);
  var addShot=Calls(h,"Add").First(i=>((MethodReference)i.Operand).DeclaringType.FullName.Contains("CombatShot"));
  var primary=Var(h,addShot.Previous);
  Before(h,addShot,Arg(1),Arg(0),l.Call("Dispatch"),Instruction.Create(OpCodes.Dup),Store(primary));
  foreach(var ins in h.Body.Instructions){
   if(ins.Operand is int cap&&cap==176)Int(ins,448);
   if(ins.Operand is float fc&&fc==176f)ins.Operand=448f;
  }
  After(h,Calls(h,"RoundsWithin").Single(),Load(primary),l.Call("Pellets"));
  var blast=h.Body.Instructions.Single(op=>op.Operand is float f&&f==.38f);
  After(h,blast.Next.Next.Next.Next,Load(primary),l.Call("MuzzleRadius"));
  // Use the shared ballistic speed at identical range. This
  // scales kinetic and missile speed, including their short-range floor.
  // Continuous energy beams and non-ship effects retain native timing.
  var constants=h.Body.Instructions.Where(op=>op.Operand is float).ToArray();
  constants.Single(op=>(float)op.Operand==95f).Operand=68f;
  constants.Single(op=>(float)op.Operand==55f).Operand=44f;
  var bounds=constants.Where(op=>(float)op.Operand==.12f&&op.Next.Operand is float ceiling&&ceiling==4f).ToArray();
  if(bounds.Length!=2)throw new InvalidDataException("Unsupported projectile timing");
  foreach(var floor in bounds){floor.Operand=.15f;floor.Next.Operand=5f;}
  var firing=Calls(h,"TryWeaponPosition").Single();
  var aiming=Var(h,Calls(h,"TryCombatActor").Last().Previous);
  var requested=Var(h,firing.Previous.Previous);
  After(h,firing.Previous.Previous,Arg(0),Load(Var(h,firing.Previous.Previous.Previous)),Load(aiming),l.Call("Arc"),Instruction.Create(OpCodes.Dup),Store(requested));
  h=l.Find(v,"DrawCombatShots");Wide(h);
  Before(h,h.Body.Instructions[0],Arg(0),l.Call("Models"));
  var widths=h.Body.Instructions.Where(i=>i.Operand is float fw&&fw==5f).ToArray();
  if(widths.Length!=2)throw new InvalidDataException("Unexpected beam width constants");
  widths[1].Operand=1.6f;
  var shot=h.Body.Variables.First(o=>o.VariableType.Name=="CombatShot");
  var age=Calls(h,"get_Age").First().Next.Next;
  if(age.OpCode!=OpCodes.Add)throw new InvalidDataException("Shot clock changed");
  After(h,age,Instruction.Create(OpCodes.Ldloca,shot),Arg(0),l.Call("ClockAge"));
  var end=Var(h,Calls(h,"get_End").First().Next);var start=Var(h,Calls(h,"get_Start").First().Next);
  at=Calls(h,"get_Intercepted").First().Previous;
  Before(h,at,Load(end),Arg(0),Load(shot),Arg(1),l.Call("Guide"),Store(end));
  at=Calls(h,"ShieldBubblePoint").First();After(h,at,Load(shot),Load(start),Load(end),Arg(0),l.Call("Surface"));
  h=l.Find(v,"DrawMissile");Wide(h);var rocket=Calls(h,"Interpolate").First();
  Before(h,rocket,Arg(1));rocket.Operand=l["Rocket"];
  foreach(var item in h.Body.Instructions)if(item.Operand is float f&&f==.02f)item.Operand=.0025f;
  h=l.Find(v,"AddImpact");
  foreach(var item in h.Body.Instructions)if(item.Operand is float f&&f==.3f&&item.Next.Operand is float ceiling&&ceiling==2f)item.Operand=.04f;

  h=l.Find(v,"AppendShipExhaust");Wide(h);var key=Var(h,Calls(h,"CombatKey").First().Next);
  at=h.Body.Instructions.Single(i=>i.Operand is float f&&f==1.25f);
  var wake=Var(h,at.Previous);
  Before(h,at,Load(wake),Arg(0),Load(key),l.Call("Wake"),Store(wake));
  // Keep the native knot history for shape. Modulate final intensity,
  // including the engine's fixed idle component, with the measured burn.
  After(h,at,Arg(0),Load(key),l.Call("Jets"));
  h.Body.Instructions.SkipWhile(i=>i!=at).First(i=>i.Operand is float v0&&v0==.3f).Operand=.72f;
 }
}
