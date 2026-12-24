using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Compile the two small mod modules against metadata from the user's build.
// The reference assemblies stay outside the package. Bind back to the original
// local definitions at install, opening only accessed private members.
sealed class Link {
    readonly Mono.Cecil.ModuleDefinition m;
    readonly string srcName, mod;
    public readonly TypeDefinition Type;
    readonly Dictionary<string,MethodDefinition> functions=new();
    readonly Dictionary<string,FieldDefinition> fields=new();
    readonly Dictionary<string,TypeDefinition> types;
    public MethodDefinition this[string n]=>functions[n];
    // Motion poses are copied under the epoch lock and never saved. Both
    // compile-time metadata and the installed core use this same extension.
    public static void FlightFields(Mono.Cecil.ModuleDefinition core){
        var salvo=core.GetType("CombatVisualEvent");
        salvo.Fields.Add(new FieldDefinition("HsPath",FieldAttributes.Public,new ArrayType(core.TypeSystem.Int32)));
        var pose=core.GetType("Chronos.Simulation.ChronosUnitPose");
        foreach(string field in new[]{"HsBearing","HsPower","HsVX","HsVY","HsDamage","HsHit","HsSlot"})
            pose.Fields.Add(new FieldDefinition(field,FieldAttributes.Public,core.TypeSystem.Int32));
    }
    public static void Reference(string input,string output,bool client) {
        using var file=File.OpenRead(input);
        using var br=new BinaryReader(file);
        if(client){file.Position=16;file.Position=br.ReadInt64();}
        using var res=new DefaultAssemblyResolver();var root=Path.GetDirectoryName(input);res.AddSearchDirectory(root+"/Resources/Scripts");res.AddSearchDirectory(root+"/AppDependencies");res.AddSearchDirectory(root+"/DotNet");using var a=Mono.Cecil.ModuleDefinition.ReadModule(new MemoryStream(br.ReadBytes(client?(int)br.ReadInt64():(int)file.Length)),new ReaderParameters{AssemblyResolver=res});
        foreach(var t in a.GetTypes()){
            if(t.Name=="<Module>")continue;
            if(t.IsNested)t.IsNestedPublic=true;else t.IsPublic=true;
            foreach(var f in t.Fields)f.IsPublic=true;
            foreach(var f in t.Methods)f.IsPublic=true;
        }
        if(!client)FlightFields(a);
        a.Write(output);
    }
    public Link(Mono.Cecil.ModuleDefinition game,string module,string cls) {
        m=game;srcName=m.Assembly.Name.Name;mod=cls;
        using var a=Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(AppContext.BaseDirectory,module+".dll"));
        var src=a.GetType(cls);
        Type=new TypeDefinition("",cls,TypeAttributes.Public|TypeAttributes.Sealed|TypeAttributes.Abstract,m.TypeSystem.Object);
        m.Types.Add(Type);types=m.GetTypes().ToDictionary(t=>t.FullName);
        foreach(var f in src.Fields) {
            if(f.IsLiteral)continue;
            var fd=new FieldDefinition(f.Name,f.Attributes,Ty(f.FieldType));fields.Add(f.Name,fd);Type.Fields.Add(fd);
        }
        foreach(var f in src.Methods){
            var g=new MethodDefinition(f.Name,f.Attributes,Ty(f.ReturnType));functions.Add(f.Name,g);Type.Methods.Add(g);
            foreach(var p in f.Parameters)g.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,Ty(p.ParameterType)));
        }
        foreach(var f in src.Methods){
            var g=functions[f.Name];g.Body.InitLocals=f.Body.InitLocals;
            foreach(var v in f.Body.Variables)g.Body.Variables.Add(new VariableDefinition(Ty(v.VariableType)));
            foreach(var op in f.Body.Instructions.ToArray()){
                if(op.Operand is MethodReference mr)op.Operand=Method(mr);
                else if(op.Operand is FieldReference fr){
                    if(fr.DeclaringType.FullName==cls)op.Operand=fields[fr.Name];
                    else if(Local(fr.DeclaringType)){
                        var fd=((TypeDefinition)Ty(fr.DeclaringType)).Fields.Single(x=>x.Name==fr.Name);
                        if(fd.IsPrivate)fd.IsAssembly=true;op.Operand=fd;
                    }else{var e=m.ImportReference(fr);e.DeclaringType=Ty(fr.DeclaringType);op.Operand=e;}
                }
                else if(op.Operand is TypeReference tr)op.Operand=Ty(tr);
                else if(op.Operand is VariableDefinition v)op.Operand=g.Body.Variables[v.Index];
                else if(op.Operand is ParameterDefinition p)op.Operand=g.Parameters[p.Index];
                g.Body.Instructions.Add(op);
            }
            foreach(var e in f.Body.ExceptionHandlers){if(e.CatchType!=null)e.CatchType=Ty(e.CatchType);g.Body.ExceptionHandlers.Add(e);}
        }
        foreach(var ar in m.AssemblyReferences)
            if(ar.Name==module)throw new InvalidDataException("Unlinked "+module+" (avoid generated types or static array literals).");
    }
    bool Local(TypeReference t)=>t.Scope.Name==srcName||t.FullName==mod;
    TypeReference Ty(TypeReference t){
        if(t is ByReferenceType b)return new ByReferenceType(Ty(b.ElementType));
        if(t is ArrayType a)return new ArrayType(Ty(a.ElementType),a.Rank);
        if(t is GenericInstanceType z){var r=new GenericInstanceType(Ty(z.ElementType));foreach(var p in z.GenericArguments)r.GenericArguments.Add(Ty(p));return r;}
        if(Local(t)){var v=types[t.FullName];if(v.IsNestedPrivate)v.IsNestedAssembly=true;return v;}
        return m.ImportReference(t);
    }
    MethodReference Method(MethodReference f){
        if(f is GenericInstanceMethod k){
            var z=new GenericInstanceMethod(Method(k.ElementMethod));
            foreach(var x in k.GenericArguments)z.GenericArguments.Add(Ty(x));return z;
        }
        if(f.DeclaringType.FullName==mod)return functions[f.Name];
        if(Local(f.DeclaringType)){
            var t=(TypeDefinition)Ty(f.DeclaringType);
            var h=t.Methods.Single(x=>x.FullName==f.FullName);if(h.IsPrivate)h.IsAssembly=true;
            return h;
        }
        var r=m.ImportReference(f);r.DeclaringType=Ty(f.DeclaringType);
        if(!f.ReturnType.ContainsGenericParameter)r.ReturnType=Ty(f.ReturnType);
        foreach(var p in f.Parameters)if(!p.ParameterType.ContainsGenericParameter)r.Parameters[p.Index].ParameterType=Ty(p.ParameterType);
        return r;
    }
    public MethodDefinition Find(string name,string key,int n=-1)=>types[name].Methods.Single(h=>h.Name==key&&(n<0||h.Parameters.Count==n));
    public void Replace(MethodDefinition h,string name) {
        var f=functions[name];
        if(f.Parameters.Count!=h.Parameters.Count+(h.IsStatic?0:1))throw new Exception("Signature "+h.FullName);
        h.Body=new MethodBody(h);var g=h.Body.GetILProcessor();
        if(!h.IsStatic)g.Emit(OpCodes.Ldarg_0);
        foreach(var p in h.Parameters)g.Emit(OpCodes.Ldarg,p);
        g.Emit(OpCodes.Call,f);g.Emit(OpCodes.Ret);
    }
    public static void Before(MethodDefinition h,Instruction at,params Instruction[] seq){
        var il=h.Body.GetILProcessor();
        foreach(var op in h.Body.Instructions.ToArray()){
            if(op.Operand==at)op.Operand=seq[0];
            if(op.Operand is Instruction[] table)for(int i=0;i<table.Length;i++)if(table[i]==at)table[i]=seq[0];
        }
        foreach(var v in seq)il.InsertBefore(at,v);
    }
    public static void After(MethodDefinition h,Instruction at,params Instruction[] seq){
        var il=h.Body.GetILProcessor();foreach(var i in seq){il.InsertAfter(at,i);at=i;}
    }
    public static Instruction Arg(int n)=>Instruction.Create(n switch{0=>OpCodes.Ldarg_0,1=>OpCodes.Ldarg_1,2=>OpCodes.Ldarg_2,3=>OpCodes.Ldarg_3,_=>throw new Exception("argument")});
    public Instruction Call(string name)=>Instruction.Create(OpCodes.Call,functions[name]);
    public static IEnumerable<Instruction> Calls(MethodDefinition h,string name)=>h.Body.Instructions.Where(i=>i.Operand is MethodReference f&&f.Name==name);
    public static void Int(Instruction i,int value){i.OpCode=OpCodes.Ldc_I4;i.Operand=value;}
}
