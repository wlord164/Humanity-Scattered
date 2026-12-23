using System;
using System.Linq;
using System.IO;
using Mono.Cecil;

using Mono.Cecil.Cil;
using System.Collections.Generic;
using System.Security.Cryptography;
class Weave{
 static string home=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../..")),play=home+"/Play"; static string game=>File.ReadAllText(home+"/SteamPath.txt").Trim();
 static MethodDefinition Meth(Mono.Cecil.ModuleDefinition m,string type,string name,int count=-1)=>m.GetType(type).Methods.Single(x=>x.Name==name&&(count<0||x.Parameters.Count==count));
 static void Guard(string path,string expected){using var f=File.OpenRead(path);if(Convert.ToHexString(SHA256.HashData(f))!=expected)throw new Exception("ORION build changed. Stopping before modifying the HS copy.");}
 static void Core(){
 string rel="/AppDependencies/ChronosSimulationCore.dll";Guard(game+rel,"6F6CD9F28FA1E461F163DD5889DC7C3AD86BCCAFB61EDA690C5269D624D0B0DB");
 using var m=Mono.Cecil.ModuleDefinition.ReadModule(game+rel);
 var load=Meth(m,"PoliticsTables","Load",1);
 var limit=load.Body.Instructions.Single(t=>t.OpCode==OpCodes.Ldc_I4_S&&(sbyte)t.Operand==39&&t.Previous.Operand as string=="Policies");
 limit.Operand=(sbyte)42;
 var init=Meth(m,"PoliticsLife","Init");
 var seq=init.Body.Instructions;var il=init.Body.GetILProcessor();
 var pc=seq.Single(t=>t.Operand is MethodReference f&&f.Name=="DropForbidden");
 var anchor=pc.Previous.Previous.Previous;
 var found=init.Body.Variables.Single(x=>x.VariableType.Name=="FactionDefinition");var ps=init.Body.Variables.Single(x=>x.VariableType.Name=="PoliticsState");
 var start=m.GetType("FactionDefinition").Fields.Single(x=>x.Name=="StartingPolicies");
 var faith=seq.Select(t=>t.Operand).OfType<FieldReference>().First(x=>x.Name=="Faith"&&x.DeclaringType.Name=="PoliticsState");
 var charter=seq.Select(t=>t.Operand).OfType<FieldReference>().First(x=>x.Name=="Charter"&&x.DeclaringType.Name=="PoliticsState");
 void Put(Instruction x)=>il.InsertBefore(anchor,x);
 void Array(){Put(il.Create(OpCodes.Ldloca,found));Put(il.Create(OpCodes.Ldfld,start));}
 Array();Put(il.Create(OpCodes.Brfalse,anchor));Array();Put(il.Create(OpCodes.Ldlen));Put(il.Create(OpCodes.Conv_I4));Put(il.Create(OpCodes.Ldc_I4_3));Put(il.Create(OpCodes.Bne_Un,anchor));
 Put(il.Create(OpCodes.Ldloc,ps));Array();Put(il.Create(OpCodes.Ldc_I4_1));Put(il.Create(OpCodes.Ldelem_I4));Put(il.Create(OpCodes.Stfld,faith));
 Put(il.Create(OpCodes.Ldloc,ps));Array();Put(il.Create(OpCodes.Ldc_I4_2));Put(il.Create(OpCodes.Ldelem_I4));Put(il.Create(OpCodes.Stfld,charter));
 var ignored=Meth(m,"ContentKeys",".cctor").Body.Instructions.FirstOrDefault(o=>o.Operand as string=="StartingPolicies");if(ignored!=null)ignored.Operand="BudgetCostRates";
 Integrate.Core(m);m.Write(play+rel+".next");File.Move(play+rel+".next",play+rel,true);
 }
 static void Client(bool qa){
 string rel="/AssetPack.cap";Guard(game+rel,"265D567450ABDE42C77DD4BB4E35E78183FCF9083387476F3431D8A18A9AEB2B");
 using var source=File.OpenRead(game+rel);
 using var reader=new BinaryReader(source);source.Position=16;long start=reader.ReadInt64(),size=reader.ReadInt64();source.Position=start;
 if(reader.ReadInt64()!=size-8)throw new InvalidDataException();
 using var resolver=new DefaultAssemblyResolver();foreach(string sub in new[]{"/Resources/Scripts","/AppDependencies","/DotNet"})resolver.AddSearchDirectory(game+sub);
 using var m=Mono.Cecil.ModuleDefinition.ReadModule(new MemoryStream(reader.ReadBytes((int)size-8)),new ReaderParameters{AssemblyResolver=resolver});
 using var helper=Mono.Cecil.ModuleDefinition.ReadModule(AppContext.BaseDirectory+"/Bridge.dll");
 MethodDefinition M(string t,string n,int count=-1)=>Meth(m,"OrionPort."+t,n,count);
 // Give the built-in width/density calculation the full name for ordinary rosters.
 // Only the display copy is abbreviated. Guard this exact instruction sequence.
 var hud=M("ResourceHud","RefreshCards").Body.Instructions;
 int hudAt=hud.IndexOf(hud.Single(i=>i.OpCode==OpCodes.Ldstr&&(string)i.Operand=="topbar_empire_name"&&i.Previous.OpCode!=OpCodes.Nop&&hud.Skip(hud.IndexOf(i)+1).Take(3).Any(j=>j.Operand is MethodReference r&&r.Name=="SetText")));
 var fragment=hud.Take(hudAt).TakeLast(19).ToList();
 Instruction Clip(int n)=>fragment.Single(i=>i.OpCode==OpCodes.Ldc_I4_S&&Convert.ToInt32(i.Operand)==n);
 Clip(22).Operand=(sbyte)34;Clip(21).Operand=(sbyte)33;
 fragment.Single(i=>i.OpCode==OpCodes.Ldstr&&(string)i.Operand==".").Operand="…";

 var upload=M("OrionModArtwork","Upload");if(qa)upload.IsAssembly=true;
 var tools=new TypeDefinition("HumanityScattered","Workshop",TypeAttributes.Abstract|TypeAttributes.Sealed|TypeAttributes.Public,m.TypeSystem.Object);m.Types.Add(tools);
 MethodDefinition Import(string name){
 var old=Meth(helper,"Bridge",name);
 var dest=new MethodDefinition(name,old.Attributes,m.ImportReference(old.ReturnType));
 tools.Methods.Add(dest);
 foreach(var p in old.Parameters)dest.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,m.ImportReference(p.ParameterType)));
 foreach(var v in old.Body.Variables)dest.Body.Variables.Add(new VariableDefinition(m.ImportReference(v.VariableType)));
 dest.Body.InitLocals=true;
 foreach(var op in old.Body.Instructions.ToArray()){
 if(op.Operand is MethodReference f)op.Operand=m.ImportReference(f);
 else if(op.Operand is TypeReference t)op.Operand=m.ImportReference(t);
 else if(op.Operand is FieldReference a)op.Operand=m.ImportReference(a);
 else if(op.Operand is VariableDefinition v)op.Operand=dest.Body.Variables[v.Index];
 else if(op.Operand is ParameterDefinition p)op.Operand=dest.Parameters[p.Index];
 dest.Body.Instructions.Add(op);}
 return dest;}
 ILProcessor Start(MethodDefinition d){d.Body=new MethodBody(d);return d.Body.GetILProcessor();}
 var bind=M("OrionModArtwork","Bind",7);var find=M("OrionModAssets","FindOverlay",1);
 void Bind(ILProcessor g){g.Emit(OpCodes.Call,find);g.Emit(OpCodes.Ldnull);g.Emit(OpCodes.Ldc_I4_1);g.Emit(OpCodes.Ldnull);g.Emit(OpCodes.Ldnull);g.Emit(OpCodes.Call,bind);g.Emit(OpCodes.Ret);}
 var tag=Start(M("EmpireArtwork","TintRole"));tag.Emit(OpCodes.Ldstr,"EmpireTintNone");tag.Emit(OpCodes.Ret);
 var flag=Start(M("EmpireArtwork","BindEmblem"));flag.Emit(OpCodes.Ldarg_0);flag.Emit(OpCodes.Ldstr,"");flag.Emit(OpCodes.Ldarg_1);flag.Emit(OpCodes.Call,Import("Flag"));Bind(flag);
 var portrait=M("EmpireArtwork","SetPortrait",8);var show=portrait.Body.Instructions.First(i=>i.Operand is MethodReference x&&x.Name=="SetVisible");var clear=portrait.Body.Instructions.First(i=>i.Operand is MethodReference x&&x.Name=="Clear");
 var photo=portrait.Body.Instructions.First(i=>i.Operand is FieldReference x&&x.Name=="LeaderPortrait");
 var ph=Start(portrait);ph.Emit(OpCodes.Ldarg_0);ph.Emit(OpCodes.Call,(MethodReference)clear.Operand);ph.Emit(OpCodes.Ldarg_1);ph.Emit(OpCodes.Ldc_I4_0);ph.Emit(OpCodes.Call,(MethodReference)show.Operand);ph.Emit(OpCodes.Ldarg_0);ph.Emit(OpCodes.Ldarg_3);ph.Emit(OpCodes.Call,(MethodReference)show.Operand);
 var draw=ph.Create(OpCodes.Ldarg_0);ph.Emit(OpCodes.Ldarg_3);ph.Emit(OpCodes.Brtrue,draw);ph.Emit(OpCodes.Ldc_I4_0);ph.Emit(OpCodes.Ret);ph.Append(draw);ph.Emit(OpCodes.Ldstr,"");ph.Emit(OpCodes.Ldarga,portrait.Parameters[2]);ph.Emit(OpCodes.Ldfld,(FieldReference)photo.Operand);Bind(ph);
 var scene=M("EmpireCommsPanel","RefreshScene");
 var lead=scene.Body.Instructions.Single(i=>i.Operand is MethodReference f&&f.Name=="LeaderOf");lead.OpCode=OpCodes.Nop;lead.Operand=null;
 foreach(var op in scene.Body.Instructions.Where(i=>i.Operand is FieldReference f&&(f.Name=="_roomModel"||f.Name=="_leaderModel")&&i.OpCode==OpCodes.Stfld).ToArray()){
 var g=scene.Body.GetILProcessor();g.InsertBefore(op,g.Create(OpCodes.Pop));g.InsertBefore(op,g.Create(OpCodes.Ldnull));}
 var comm=Start(M("EmpireCommsArt","BindLeader"));comm.Emit(OpCodes.Ldarg_0);comm.Emit(OpCodes.Ldstr,"");comm.Emit(OpCodes.Ldarg_1);comm.Emit(OpCodes.Call,Import("Comms"));Bind(comm);
 var lay=Start(M("EmpireCommsArt","Layout"));lay.Emit(OpCodes.Ldarg_0);lay.Emit(OpCodes.Ldarg_1);lay.Emit(OpCodes.Ldarg_2);lay.Emit(OpCodes.Ldarg_3);lay.Emit(OpCodes.Call,Import("Layout"));lay.Emit(OpCodes.Ret);
 var update=M("NewCampaignSetup","Update",0);var il=update.Body.GetILProcessor();var begin=update.Body.Instructions[0];var click=(MethodReference)update.Body.Instructions.First(i=>i.Operand is MethodReference mr&&mr.Name=="ConsumeClick").Operand;
 var setup=update.DeclaringType;var selected=setup.Fields.First(f=>f.Name=="_player");
 var slot=new VariableDefinition(m.TypeSystem.Int32);update.Body.Variables.Add(slot);
 void Add(Instruction i)=>il.InsertBefore(begin,i);
 var poll=il.Create(OpCodes.Call,Import("Applied"));
 Add(il.Create(OpCodes.Ldstr,"hs_workshop"));Add(il.Create(OpCodes.Call,click));Add(il.Create(OpCodes.Brfalse,poll));
 Add(il.Create(OpCodes.Ldarg_0));Add(il.Create(OpCodes.Ldfld,selected));Add(il.Create(OpCodes.Call,Import("Open")));
 Add(poll);Add(il.Create(OpCodes.Stloc,slot));Add(il.Create(OpCodes.Ldloc,slot));Add(il.Create(OpCodes.Ldc_I4_0));Add(il.Create(OpCodes.Blt,begin));
 Add(il.Create(OpCodes.Call,M("OrionModManager","RefreshCatalog")));Add(il.Create(OpCodes.Pop));
 Add(il.Create(OpCodes.Ldarg_0));Add(il.Create(OpCodes.Ldfld,setup.Fields.Single(f=>f.Name=="_content")));Add(il.Create(OpCodes.Call,M("OrionFlow","LoadCampaignContent",1)));Add(il.Create(OpCodes.Pop));
 Add(il.Create(OpCodes.Ldarg_0));Add(il.Create(OpCodes.Ldloc,slot));Add(il.Create(OpCodes.Call,M("NewCampaignSetup","SelectPlayer")));
 foreach(var n in new[]{"ReloadRoster","RefreshRoster"}){Add(il.Create(OpCodes.Ldarg_0));Add(il.Create(OpCodes.Call,M("NewCampaignSetup",n)));}
 {
 // Retain geography when users switch off territories. Avoid region lettering over flags.
 var mapDraw=M("GalaxyMapView","Draw");Widen(mapDraw);
 var layers=mapDraw.Body.Instructions.Last(o=>(o.OpCode==OpCodes.Ldarg||o.OpCode==OpCodes.Ldarg_S)&&o.Operand==mapDraw.Parameters[13]);
 var mp=mapDraw.Body.GetILProcessor();var afterLayers=layers.Next;
 mp.InsertBefore(afterLayers,mp.Create(OpCodes.Ldarg,mapDraw.Parameters[14]));
 mp.InsertBefore(afterLayers,mp.Create(OpCodes.Not));mp.InsertBefore(afterLayers,mp.Create(OpCodes.And));
 var terrain=m.GetType("OrionPort.GalaxyTerritory");
 var snap=terrain.NestedTypes.Single(t=>t.Name=="Snapshot");
 var layer=terrain.NestedTypes.Single(t=>t.Name=="Overlay");
 var field=m.GetType("OrionPort.TerritoryFieldRasterizer").NestedTypes.Single(t=>t.Name=="Result");
 FieldDefinition Extra(TypeDefinition t,string n,TypeReference type){
 var f=new FieldDefinition(n,FieldAttributes.Public,type);t.Fields.Add(f);return f;}
 var pixels=Extra(layer,"HSTerritory",new ArrayType(m.TypeSystem.Byte));var lookup=Extra(snap,"HSRoster",new ArrayType(m.TypeSystem.Int32));
 var tiles=Extra(terrain,"HSFlags",new ArrayType(m.TypeSystem.Byte));var work=Extra(terrain,"HSQueue",new ArrayType(m.TypeSystem.Int32));
 var init=terrain.Methods.Single(f=>f.IsConstructor&&!f.IsStatic);
 ILProcessor ip=init.Body.GetILProcessor();var cursor=init.Body.Instructions.Last();
 void Emit(Instruction ins)=>ip.InsertBefore(cursor,ins);
 void Widen(MethodDefinition body){
 foreach(var o in body.Body.Instructions.Where(o=>o.OpCode.OperandType==OperandType.ShortInlineBrTarget))
 o.OpCode=(OpCode)typeof(OpCodes).GetField(o.OpCode.Code.ToString().Replace("_S","")).GetValue(null);}
 Emit(ip.Create(OpCodes.Ldarg_0));Emit(ip.Create(OpCodes.Call,Import("LoadTiles")));Emit(ip.Create(OpCodes.Stfld,tiles));
 var showMap=M("GalaxyTerritory","Draw");Widen(showMap);ip=showMap.Body.GetILProcessor();var insns=showMap.Body.Instructions;
 cursor=insns.Single(o=>o.OpCode==OpCodes.Newobj&&o.Operand is MethodReference q&&q.DeclaringType==snap).Next;
 Emit(ip.Create(OpCodes.Dup));Emit(ip.Create(OpCodes.Ldloc_3));Emit(ip.Create(OpCodes.Ldarg_1));Emit(ip.Create(OpCodes.Callvirt,M("CampaignGame","get_Slot")));
 Emit(ip.Create(OpCodes.Ldarg_1));Emit(ip.Create(OpCodes.Callvirt,M("CampaignGame","get_Observer")));
 Emit(ip.Create(OpCodes.Call,Import("Roster")));Emit(ip.Create(OpCodes.Stfld,lookup));
 cursor=insns.Single(o=>o.Operand is MethodReference q&&q.Name=="DrawWorldRegion").Next;
 Emit(ip.Create(OpCodes.Ldloc,showMap.Body.Variables[5]));
 foreach(var name in new[]{"Size","Resolution"}){Emit(ip.Create(OpCodes.Ldloc,showMap.Body.Variables[4]));Emit(ip.Create(OpCodes.Callvirt,layer.Methods.Single(x=>x.Name=="get_"+name)));}
 Emit(ip.Create(OpCodes.Ldloc,showMap.Body.Variables[4]));Emit(ip.Create(OpCodes.Ldfld,pixels));Emit(ip.Create(OpCodes.Ldloc_1));Emit(ip.Create(OpCodes.Call,Import("Project")));
 var bake=M("GalaxyTerritory","Bake");Widen(bake);ip=bake.Body.GetILProcessor();
 cursor=bake.Body.Instructions.Single(o=>o.OpCode==OpCodes.Newobj&&o.Operand is MethodReference q&&q.DeclaringType==layer).Next;
 Emit(ip.Create(OpCodes.Dup));foreach(var key in new[]{"Pixels","Resolution","EntryOwners"}){
 Emit(ip.Create(OpCodes.Ldloc_1));Emit(ip.Create(OpCodes.Callvirt,field.Methods.Single(x=>x.Name=="get_"+key)));}
 Emit(ip.Create(OpCodes.Ldarg_1));Emit(ip.Create(OpCodes.Ldfld,lookup));Emit(ip.Create(OpCodes.Ldarg_0));Emit(ip.Create(OpCodes.Ldfld,tiles));
 Emit(ip.Create(OpCodes.Ldarg_0));Emit(ip.Create(OpCodes.Ldflda,work));Emit(ip.Create(OpCodes.Call,Import("Paint")));Emit(ip.Create(OpCodes.Stfld,pixels));
 var entries=Extra(layer,"HSEntries",new ArrayType(m.TypeSystem.Int16));
 Emit(ip.Create(OpCodes.Dup));Emit(ip.Create(OpCodes.Ldloc_1));Emit(ip.Create(OpCodes.Callvirt,field.Methods.Single(x=>x.Name=="get_EntryOwners")));Emit(ip.Create(OpCodes.Stfld,entries));
 // Keep the lookup specific to the visible overlay while a new bake is pending.
 var at=Import("At");
 var pick=new MethodDefinition("HSOwner",MethodAttributes.Assembly,m.TypeSystem.Int16);
 terrain.Methods.Add(pick);pick.Parameters.Add(new ParameterDefinition(at.Parameters[0].ParameterType));
 var g=Start(pick);var visible=terrain.Fields.Single(f=>f.Name=="_visible");
 var valid=g.Create(OpCodes.Ldarg_1);
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldfld,visible);g.Emit(OpCodes.Brtrue,valid);g.Emit(OpCodes.Ldc_I4_M1);g.Emit(OpCodes.Ret);g.Append(valid);
 foreach(string key in new[]{"Minimum","Size","Resolution","HasSectors","Pixels"}){
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldfld,visible);g.Emit(OpCodes.Callvirt,layer.Methods.Single(t=>t.Name=="get_"+key));}
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldfld,visible);g.Emit(OpCodes.Ldfld,entries);g.Emit(OpCodes.Call,at);g.Emit(OpCodes.Ret);
 var names=m.GetType("OrionPort.GalaxyNames");
 var shown=Extra(names,"HSShown",m.TypeSystem.String);var width=Extra(names,"HSTipWidth",m.TypeSystem.Single);
 var hide=M("GalaxyNames","HideEmpires");g=Start(hide);
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldflda,shown);g.Emit(OpCodes.Call,Import("HideTip"));g.Emit(OpCodes.Ret);
 var drawTip=M("GalaxyNames","DrawEmpires");g=Start(drawTip);
 var pointer=new VariableDefinition(at.Parameters[0].ParameterType);var hit=new VariableDefinition(pointer.VariableType);
 drawTip.Body.InitLocals=true;drawTip.Body.Variables.Add(pointer);drawTip.Body.Variables.Add(hit);
 var clearTip=g.Create(OpCodes.Ldarg_0);
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldfld,names.Fields.Single(t=>t.Name=="Clickable"));g.Emit(OpCodes.Brfalse,clearTip);
 g.Emit(OpCodes.Ldloca,pointer);g.Emit(OpCodes.Call,Import("Pointer"));g.Emit(OpCodes.Brfalse,clearTip);
 g.Emit(OpCodes.Ldarga,drawTip.Parameters[2]);g.Emit(OpCodes.Ldloc,pointer);g.Emit(OpCodes.Ldc_R4,-.96f);g.Emit(OpCodes.Ldloca,hit);
 g.Emit(OpCodes.Call,m.GetType("OrionPort.GalaxyCamera").NestedTypes.Single(t=>t.Name=="Projection").Methods.Single(t=>t.Name=="IntersectPlane"));g.Emit(OpCodes.Brfalse,clearTip);
 g.Emit(OpCodes.Ldarg_2);g.Emit(OpCodes.Ldarg,drawTip.Parameters[3]);g.Emit(OpCodes.Ldloc,hit);g.Emit(OpCodes.Callvirt,pick);
 foreach(string prop in new[]{"get_Slot","get_Observer"}){g.Emit(OpCodes.Ldarg_1);g.Emit(OpCodes.Callvirt,M("CampaignGame",prop));}
 g.Emit(OpCodes.Ldloc,pointer);g.Emit(OpCodes.Ldarg,drawTip.Parameters[4]);
 g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldflda,shown);g.Emit(OpCodes.Ldarg_0);g.Emit(OpCodes.Ldflda,width);g.Emit(OpCodes.Call,Import("Tip"));g.Emit(OpCodes.Ret);
 g.Append(clearTip);g.Emit(OpCodes.Call,hide);g.Emit(OpCodes.Ret);
 }
 if(qa){
 var menu=m.GetType("OrionPort.MainMenuController").Methods.First(x=>x.HasBody&&x.Body.Instructions.Any(t=>t.Operand as string=="ORION main menu ready."));
 var log=menu.Body.Instructions.First(t=>t.Operand as string=="ORION main menu ready.");
 var before=log.Next.Next;var gen=menu.Body.GetILProcessor();
 gen.InsertBefore(before,gen.Create(OpCodes.Ldarg_0));gen.InsertBefore(before,gen.Create(OpCodes.Ldc_I4_1));gen.InsertBefore(before,gen.Create(OpCodes.Ldnull));gen.InsertBefore(before,gen.Create(OpCodes.Call,M("MainMenuController","SetPage")));
 foreach(var key in new[]{"HS/flag","HS/leader","HS/comms"})for(int i=0;i<50;i++){
 gen.InsertBefore(before,gen.Create(OpCodes.Ldstr,key+i+".png"));gen.InsertBefore(before,gen.Create(OpCodes.Call,find));gen.InsertBefore(before,gen.Create(OpCodes.Call,M("OrionModArtwork","Upload")));gen.InsertBefore(before,gen.Create(OpCodes.Pop));}
 gen.InsertBefore(before,gen.Create(OpCodes.Ldstr,"HS QA roster loaded"));gen.InsertBefore(before,gen.Create(OpCodes.Call,(MethodReference)log.Next.Operand));
 }
 Integrate.Client(m);using var ms=new MemoryStream();m.Write(ms);var data=ms.ToArray();
 using var pack=new FileStream(play+rel,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
 using var writer=new BinaryWriter(pack);var length=source.Length;pack.Position=length;writer.Write((long)data.Length);writer.Write(data);pack.SetLength(pack.Position);pack.Position=16;writer.Write(length);writer.Write(data.Length+8L);Console.WriteLine("HS client "+data.Length);
 foreach(string file in Directory.EnumerateFiles(home+"/Integration/Interface","*",SearchOption.AllDirectories)){
 var relpath=Path.GetRelativePath(home+"/Integration/Interface",file);
 Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(play,relpath)));
 File.Copy(file,Path.Combine(play,relpath),true);
 }
 }
 static void Main(string[] args){if(args[0]=="reference"){Link.Reference(args[1]+"/AssetPack.cap",args[2]+"/Api.dll",true);Link.Reference(args[1]+"/AppDependencies/ChronosSimulationCore.dll",args[2]+"/Sim.dll",false);return;}if(args.Contains("client"))Client(args.Contains("qa"));if(args.Contains("core"))Core();}
}
