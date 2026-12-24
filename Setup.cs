using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Win32;

class Setup {
    static readonly string Root = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    static readonly string Source = Path.Combine(Root,"Files");
    static readonly string Dest = Path.Combine(Root,"Humanity Scattered");
    static readonly string Stage = Path.Combine(Root,"Setup-"+Guid.NewGuid().ToString("N").Substring(0,8));
    static string Hash(string path) {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    static void CopyTree(string from,string to) {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFileSystemEntries(from)) {
            var attributes=File.GetAttributes(file);
            if ((attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked files are unsupported: "+file);
            var output=Path.Combine(to,Path.GetFileName(file));
            if ((attributes&FileAttributes.Directory)!=0) CopyTree(file,output);
            else File.Copy(file,output,false);
        }
    }
    static long Measure(string root,System.Collections.Generic.Dictionary<string,string> expected=null){
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Use an ordinary folder without links.");
        long bytes=0;
        foreach(var file in Directory.EnumerateFileSystemEntries(root)){
            var attributes=File.GetAttributes(file);
            if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked files are unsupported: "+file);
            if((attributes&FileAttributes.Directory)!=0){
                bytes=checked(bytes+Measure(file,expected));
                continue;
            }
            if(expected!=null){
                string name=Path.GetRelativePath(Source,file).Replace('\\','/');
                if(!expected.Remove(name,out var digest)||Hash(file)!=digest)
                    throw new Exception("Damaged or unexpected file: "+name);
            }
            bytes=checked(bytes+new FileInfo(file).Length);
        }
        return bytes;
    }
    static long ValidatePayload(){
        var expected=new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in File.ReadLines(Path.Combine(Root,"Files.sha256"))){
            if(!Regex.IsMatch(row,"^[A-F0-9]{64}  .+$")||!expected.TryAdd(row.Substring(66),row.Substring(0,64)))
                throw new Exception("Invalid file manifest. Extract again in a fresh folder.");
        }
        long size=Measure(Source,expected);
        if(expected.Count!=0)throw new Exception("Missing file: "+expected.Keys.First());
        return size;
    }
    static void CheckWorlds(string game){
        var release=JsonNode.Parse(File.ReadAllText(Source+"/Release.json"));
        if((string)release["version"]!="0.3.1"||(int)release["generator"]!=2||(int)release["saveSchema"]!=14)
            throw new Exception("Incompatible release metadata.");
        var worlds=release["worlds"].AsArray();
        var seen=new System.Collections.Generic.HashSet<int>();
        foreach(string file in Directory.EnumerateFiles(game+"/Data/Campaign/Definitions/PlanetTypes","*.json")){
            var type=JsonNode.Parse(File.ReadAllText(file),null,new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
            int id=(int)type["TypeId"];
            if((uint)id>8||!seen.Add(id)||(int)worlds[id]["id"]!=id||
               (string)worlds[id]["name"]!=(string)type["DisplayName"]||
               (bool)worlds[id]["colony"]!=(bool)type["IsColonizable"])
                throw new Exception("Unsupported ORION world definition: "+Path.GetFileName(file));
        }
        if(seen.Count!=9||worlds.Count!=9)throw new Exception("Expected all nine ORION world types.");
    }
    static void PrepareUI(string game) {
        string target = Stage+"/Integration/Interface/";
        void Edit(string path, Func<string,string> apply) {
            string original=File.ReadAllText(Path.Combine(game,path));
            string result=apply(original);
            if(original==result)throw new Exception("Unexpected UI file: "+path);
            Directory.CreateDirectory(Path.GetDirectoryName(target+path));
            File.WriteAllText(target+path,result);
        }
        Edit("UI/Prefabs/NewGame.clayprefab", s=>{
            var doc=JsonNode.Parse(s);
            JsonArray row=null;
            int max=0;
            void Visit(JsonNode node) {
                max=Math.Max(max,(int)node["Id"]);
                if ((string)node["Name"]=="newgame_create")row=node["Children"].AsArray();
                if(node["Children"] is JsonArray list)foreach(var child in list)Visit(child);
            }
            Visit(doc["Root"]);
            var button=row.Single(x=>(string)x["Name"]=="button_create_empire").DeepClone();
            button["Id"]=max+1;
            foreach(var key in new[]{"Name","ActionId","ScriptKey"})button[key]="hs_workshop";
            button["Text"]="HS  /  EDIT NATION AND FLAG";
            button["Children"]=new JsonArray();
            row.Insert(row.Count-1,button);
            return doc.ToJsonString();
        });
        Edit("UI/Prefabs/MainMenu.clayprefab",s=>s.Replace("\"NEW CAMPAIGN\"","\"HS  /  NEW CAMPAIGN\""));
        Edit("UI/Styles/Roles.claystyle",s=>{
            s=Regex.Replace(s,@"(EmpireTintNone:\s+Background: )\[[^\]]+\]","$1[1, 1, 1, 1]");
            return Regex.Replace(s,@"  EmpireName:[\s\S]*?Font: Inter-SemiBold",m=>m.Value.Replace("Inter-SemiBold","ChakraPetch-SemiBold").Replace("FontSize: 21","FontSize: 20").Replace("LetterSpacing: 0.02","LetterSpacing: 0.015"));
        });
        Edit("SteamConfig.yaml",s=>s.Replace("RestartViaSteam: true","RestartViaSteam: false"));
        Edit("UI/Prefabs/GalaxyEmpireName.clayprefab",s=>{
            var doc=JsonNode.Parse(s);
            var root=doc["Root"];
            foreach(string prefix in new[]{"","Bg"}){
                root[prefix+"R"]=.028;root[prefix+"G"]=.045;root[prefix+"B"]=.06;root[prefix+"A"]=.96;
            }
            root["BorderR"]=.36;root["BorderG"]=.52;root["BorderB"]=.58;root["BorderA"]=.92;
            foreach(string side in new[]{"Left","Top","Right","Bottom"})root["Border"+side]=1;
            root["StyleEnabled"]=false;
            foreach(var child in root["Children"].AsArray()){
                child["Visible"]=(string)child["StyleRole"]=="EmpireName";
                child["FontPath"]="ui/fonts/ChakraPetch-SemiBold.ttf";child["LetterSpacing"]=.015;
            }
            return doc.ToJsonString();
        });
        string fonts=target+"Resources/Fonts/Clay/";
        File.Copy(fonts+"Jersey10-Regular.ttf",fonts+"ChakraPetch-SemiBold.ttf");
        Interface.Apply(game,target);
    }
    static string Run(string tool,string args) {
        var p=new ProcessStartInfo(Environment.ProcessPath,"\""+Stage+"/Integration/bin/"+tool+".dll\" "+args){
            WorkingDirectory=Stage,UseShellExecute=false,RedirectStandardOutput=true
        };
        p.Environment["ORION_SAVE_DIRECTORY"]=Path.Combine(Stage,"Profile");
        using var child=Process.Start(p);
        var result=child.StandardOutput.ReadToEnd();
        child.WaitForExit();
        Console.WriteLine(result);
        if(child.ExitCode!=0)throw new Exception(tool+" failed. See details above.");
        return result;
    }
    static int Main(string[] args) {
        try {
            Console.WriteLine("HUMANITY SCATTERED   /   0.3.1   /   THE LIVING GALAXY   /   Windows x64");
            if (Directory.Exists(Dest)||File.Exists(Dest))throw new Exception("An installation already exists. Use a fresh folder. Your profile was left intact.");
            if (!Environment.Is64BitProcess)throw new Exception("Install the Windows x64 .NET 10 runtime.");
            string steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
            string game=args.Length>0?args[0]:Path.Combine(steam??"","steamapps","common","ORION");
            if(args.Length==0&&!File.Exists(Path.Combine(game,"ORION.exe"))){
                Console.Write("Paste the path to your ORION folder or ORION.exe and press Enter: ");
                game=(Console.ReadLine()??"").Trim().Trim('"');
            }
            if (File.Exists(game))game=Path.GetDirectoryName(Path.GetFullPath(game));
            game=Path.TrimEndingDirectorySeparator(Path.GetFullPath(game));
            if(!File.Exists(game+"/ORION.exe"))throw new Exception("Could not find ORION.exe.");
            if ((Root+"\\").StartsWith(game+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("Extract outside your Steam game folder.");
            Console.WriteLine("Checking ORION 0.3.2 and the mod files...");
            if (File.ReadAllText(game+"/Version.txt").Trim()!="0.3.2" ||
                Hash(game+"/AssetPack.cap")!="265D567450ABDE42C77DD4BB4E35E78183FCF9083387476F3431D8A18A9AEB2B" ||
                Hash(game+"/AppDependencies/ChronosSimulationCore.dll")!="6F6CD9F28FA1E461F163DD5889DC7C3AD86BCCAFB61EDA690C5269D624D0B0DB")
                throw new Exception("This package requires ORION 0.3.2 (Steam build 27602014).");
            CheckWorlds(game);
            long needed=Math.Max(10L<<30,checked(Measure(game)+ValidatePayload()+(1L<<30)));
            if(new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace<needed)
                throw new Exception("Insufficient free space. Allow at least "+Math.Ceiling(needed/1073741824.0)+" GB.");
            Console.WriteLine("Preparing a separate game copy. Steam files and saves stay in place.");
            CopyTree(Source,Stage);
            File.WriteAllText(Stage+"/SteamPath.txt",game);
            CopyTree(game,Stage+"/Play");
            PrepareUI(game);
            Run("Weave","core client");
            foreach(string file in new[]{"ChronosSimulationCore.dll","Newtonsoft.Json.dll"})
                File.Copy(Stage+"/Play/AppDependencies/"+file,Stage+"/Integration/bin/"+file);
            Console.WriteLine("Checking all 50 nations and a simulated campaign reload...");
            var result=Run("Forge","build verify vote");
            if(!result.Contains("Spawned 50 mismatches 0")||!result.Contains("Restored 50 tick"))throw new Exception("Campaign check failed.");
            File.WriteAllText(Stage+"/Profile/LastCheck.txt",result);
            Directory.Move(Stage,Dest);
            Console.WriteLine("Installed. Start "+Dest+@"\Launcher\Humanity Scattered.exe");
            return 0;
        } catch(Exception error) {
            Console.Error.WriteLine("Setup stopped. "+error.Message);
            if(Directory.Exists(Stage))Console.Error.WriteLine("Incomplete staging folder: "+Stage);
            return 1;
        }
    }
}
