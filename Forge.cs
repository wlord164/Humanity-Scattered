using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Linq;
using System.Collections.Generic;
using Chronos.Simulation;
using Chronos.Simulation.Narrative;
class Forge {
 static string Home=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../.."));
 static string Base=Home+"/Play/Data/Campaign", Profile=Home+"/Profile", Def=Base+"/Definitions/", Mod=Profile+"/Mods/HumanityScattered", Content=Mod+"/content";
 static string Data=Home+"/Integration", Id="humanity.scattered";
 static JsonNode Read(string p)=>JsonNode.Parse(File.ReadAllText(p),null,new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
 static void Write(string path,object obj){Directory.CreateDirectory(Path.GetDirectoryName(path));var s=JsonSerializer.Serialize(obj,new JsonSerializerOptions{WriteIndented=true});if(File.Exists(path)&&File.ReadAllText(path)==s)return;File.WriteAllText(path+".new",s);File.Move(path+".new",path,true);}
 static void Copy(string from,string to){Directory.CreateDirectory(Path.GetDirectoryName(to));if(File.Exists(to)&&File.GetLastWriteTimeUtc(from)==File.GetLastWriteTimeUtc(to)&&new FileInfo(from).Length==new FileInfo(to).Length)return;File.Copy(from,to+".new",true);File.Move(to+".new",to,true);}
 static string Out(string path)=>Content+"/Definitions/"+path;
 static void Generate(){
 var index=Read(Data+"/Nations.json");var options=index["opts"];var people=index["people"];
 var customs=File.Exists(Profile+"/Designs.json")?Read(Profile+"/Designs.json"):null;
 Write(Mod+"/orion.mod.json",new {id=Id,name="Humanity Scattered",author="Humanity Scattered",description="Fifty human successor states. Independent political charters, new founders, flags and traditions.",version="0.2.0-foundation.1",gameVersion="0.3.2",modApiVersion="1.0.0",contentPath="content"});
 var order=new[]{Id};Write(Profile+"/orion_mods.json",new{EnabledModIds=order,LoadOrder=order,KnownModIds=order});
 foreach(string dir in new[]{"Politics/Governments","Politics/Policies","Politics/Doctrines","Ethics","Politics/Faiths"}){
 foreach(var p in Directory.GetFiles(Def+dir,"*.json")){
 var j=Read(p).AsObject();int k=(int)j["Id"];
 if(dir=="Politics/Faiths")j=Read(Directory.GetFiles(Home+"/Content-Draft/Data/Campaign/Definitions/Politics/Faiths",k+"_*.json").Single()).AsObject();
 if(dir=="Politics/Governments"){j["StateReligion"]="Allowed";foreach(var key in new[]{"AllowedEthics","BlockedEthics","AllowedPolicies","BlockedPolicies"})j[key]=new JsonArray();}
 if(dir=="Ethics"){j.Remove("StartingLaws");j.Remove("BlockedPolicies");j.Remove("ForbiddenPolicies");}
 j.Remove("ForbidEthics");j.Remove("ForbidForms");if(dir=="Politics/Policies")j.Remove("NeedsFaith");
 Write(Out(dir+"/"+Path.GetFileName(p)),j);
 }}
 string[] extra={"Negotiated Planning","Regulated Markets","Local Exchange"};
 for(int k=0;k<3;k++)Write(Out("Politics/Policies/hs_market_"+k+".json"),new{Id=39+k,Name=extra[k],Domain="Economic",Group="market",Effects=new[]{"M+25 Hap+20","E+25 Stab+15","F+40 Hap+20 E-15"}[k],Ai=new[]{"Eco+50 Ord+15","Eco+30 Trade+35","Eco+40 Trade-20"}[k],Cost=100,Blurb=new[]{"Guilds and ministries agree on production targets.","Markets operate under public oversight.","Communities trade local surpluses directly."}[k]});
 var factions=Directory.GetFiles(Def+"Factions","*.json").ToDictionary(p=>(int)Read(p)["FactionId"]);
 string[] titles={"Federal Party Congress","Parliamentary Socialism","Guild Commonwealth","Constitutional Republic","Parliamentary Crown","Technical Directorate","Shareholder Republic","Communal League","Clerical Synod","Dynastic Crown","Revolutionary Council","National Command"};
 string[] main={"Egalitarian","Egalitarian","Egalitarian","Xenophile","Authoritarian","Materialist","Industrialist","Ecologist","Spiritualist","Authoritarian","Egalitarian","Authoritarian"};
 string[] second={"Industrialist","Xenophile","Pacifist","Egalitarian","Xenophile","Industrialist","Xenophile","Egalitarian","Authoritarian","Militarist","Militarist","Militarist"};
 string[] church={"Civic separation","Established tradition","Equal recognition","Regional autonomy"};
 string[] govnames=["Federal congress socialism","Parliamentary socialism","Guild cooperativism","Presidential liberalism","Federal constitutional monarchy","Planned technocracy","Shareholder capitalism","Agrarian mutualism","Clerical protectorate","Synodal theocracy","Monastic communalism","Religious constitutionalism","Centralized theocracy","Clerical federalism","Ecological theocracy","Juristic theocracy","Constitutional monarchy","Absolutism","Dynastic federal monarchy","Parliamentary monarchy","Ducal absolutism","Reformist monarchism","Confederal monarchy","Constitutional regency","State socialism","Revolutionary socialism","Federal congress socialism","Council socialism","Libertarian cooperativism","Revolutionary military socialism","Syndicalism","Federal state socialism","Corporatist fascism","National syndicalist fascism","Totalitarian fascism","Militarist ultranationalism","Corporate fascism","Security-state fascism","Federal liberalism","Parliamentary liberalism","Social liberalism","Market liberalism","Confederal republicanism","Financial oligarchy","Academic technocracy","Civic technocracy","Federal technocracy","Commercial republicanism","Merchant oligarchy","Parliamentary republicanism"];
 var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 for(int i=0;i<50;i++){
 string file=factions[i];var f=Read(file);var orig=index["drafts"][i];var item=customs?[i.ToString()];var d=item?["design"]??orig;
 int N(string name)=>(int)d[name];string S(string name)=>d[name].ToString().Trim();string O(string name)=>options[name][N(name)].ToString();
 int idea=N("idea"),structure=N("structure"),power=N("power"),owner=N("owner"),market=N("market"),policy=N("policy"),belief=N("belief"),ch=N("church"),portrait=N("portrait");
 foreach(var kind in new[]{"hs_plan","hs_oxygen"}){
 var entry=Read(Data+"/"+kind+".json");entry["id"]=kind+"_"+i;entry["entry"]["faction_id"]=i;
 var ep=Out("Events/"+kind+"_"+i+".json");
 if(power==0&&(kind=="hs_oxygen"?i==0:market==0))Write(ep,entry);else if(File.Exists(ep))File.Delete(ep);
 }
 string country=S("nation"),ruler=(S("title")+" "+S("ruler")).Trim();
 if(string.IsNullOrWhiteSpace(country)||string.IsNullOrWhiteSpace(ruler))throw new Exception("Enter a nation and leader name in slot "+(i+1));
 string faith=belief<7?index["faiths"][belief][0].ToString():"";
 string customTitle=structure==0?"Federal ":structure==2?"Confederal ":"";
 string title=customTitle+new[]{"Party Congress","Parliament","Delegate Council","Presidency","Crown","Directorate","Board of Trustees","Synod","State Command"}[power];
 string gov=i==0||idea!=(int)orig["idea"]||power!=(int)orig["power"]||structure!=(int)orig["structure"]?title:govnames[i];
 var extraFields=d["extra"] as JsonObject??new JsonObject();
 string overrideName=extraFields["gov"]?.ToString();
 if(!string.IsNullOrWhiteSpace(overrideName))gov=overrideName;
 if(!names.Add(gov)){gov+=" "+(i+1).ToString("00");names.Add(gov);}
 var desc=O("structure")+" · "+O("power")+" · "+O("owner")+" · "+O("market")+" · "+O("policy")+" · "+church[ch]+" · "+(faith.Length==0?"Pluralist":faith);
 var laws=new Dictionary<string,int>();laws["market"]=new[]{4,39,40,5,41}[market];laws[new[]{"refugees","war_doctrine","war_doctrine","borders","science","borders"}[policy]]=new[]{12,0,0,3,8,2}[policy];
 if(ch==1)laws["faith"]=10;if(ch==2)laws["faith"]=11;if(owner==2)laws["basic_income"]=36;
 foreach(var p in extraFields.Where(kv=>kv.Key.StartsWith("law_"))){var group=p.Key.Substring(4);if(p.Value.ToString()=="none")laws.Remove(group);else laws[group]=int.Parse(p.Value.ToString());}
  string effect=new[]{"M+40","Appr+40","Hap+40","Opin+20","Stab+40","S+50","E+50","F+50","Faith+50","Stab+50","A+35","A+50"}[idea]+" "+new[]{"Grow+25","Adm+10","Opin+15"}[structure]+" "+new[]{"A+25","E+25","Appr+30","E+45","F+40"}[owner]+" "+new[]{"S+10","Faith+40","Hap+20","Grow+15"}[ch];
 var ai=new[]{"Dip+80 Opn+65","Mil+60 Dip+60","Mil+50 Cau+70","Trade+120","Tech+100","Cau+100 Opn-40"}[policy];
 var government=new{Id=i+9,Key="hs_government_"+i,Name=gov,Form=new[]{"Council","Assembly","Council","Assembly","Sovereign","Council","Council","Council","Sovereign"}[power],Succession=extraFields["succession"]?.ToString()??new[]{"CouncilChoice","Elective","CouncilChoice","Elective","Hereditary","Seniority","Appointed","CouncilChoice","Martial"}[power],Effects=effect,Ai=ai,StateReligion="Allowed",StartingLaws=laws.Values.ToArray(),Blurb=desc+"."};
 Write(Out("Politics/Governments/hs_"+i.ToString("00")+".json"),government);
 f["FactionName"]=country;f["Description"]=S("story")+"\n\n"+(idea==(int)orig["idea"]?govnames[i]:O("idea"))+" · "+desc+".";f["LeaderName"]=ruler;f["LeaderPortrait"]="HS/leader"+portrait+".png";f["EmblemFactionId"]=i;
 f["Origin"]="LostColony";f["ShipPrefix"]=new string(country.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(x=>char.IsUpper(x[0])).Select(x=>x[0]).Take(5).ToArray());if(f["ShipPrefix"].ToString().Length<2)f["ShipPrefix"]="HS"+(i+1);
 f["Species"]=JsonSerializer.SerializeToNode(new{Name="Human",Plural="Humans",Species="humanoid"});
 f["Government"]=gov;f["Faith"]=faith;f["RulerTrait"]=new[]{"Builder","Reformer","Beloved","Diplomat","Beloved","Scholar","Visionary","Builder","Zealot","Visionary","Reformer","Warlord"}[idea];
 f["Ethics"]=JsonSerializer.SerializeToNode(new[]{new{Id=main[idea],Level="Extreme"},new{Id=second[idea],Level="Held"}});f["FactionEthics"]=new JsonArray();
 f["AiMilitaryFocus"]=idea==11?950:policy==1||policy==2?800:300;f["AiTechFocus"]=idea==5||policy==4?950:470;f["AiEconomyFocus"]=market<2?880:680;f["AiDiplomacyFocus"]=policy==0||policy==1?920:policy==5?130:440;
 f["AiTradeAppetite"]=policy==3?950:market==4?160:440;f["AiExpansionFocus"]=idea==11?900:policy==5?140:440;f["Aggressiveness"]=idea==11?950:policy==5?130:380;
 f["AiTreachery"]=idea==11?620:150;f["AiRiskTolerance"]=idea==10?760:370;f["AiPersonalityJitter"]=100;f["Curiosity"]=policy==4?900:480;f["Greed"]=owner==3?850:250;
 f["StartingPolicies"]=new JsonArray(new[]{4,39,40,5,41}[market],belief==7?-1:belief,new[]{2,0,1,1}[ch]);
 foreach(var p in extraFields){
 if(p.Key is "Origin" or "ShipSet" or "ShipPrefix" or "RulerTrait")f[p.Key]=p.Value.ToString();
 else if(p.Key=="PreferredPlanetType"||p.Key.StartsWith("Ai")||p.Key.StartsWith("Starting")||p.Key is "Aggressiveness" or "Greed" or "Curiosity")f[p.Key]=int.Parse(p.Value.ToString());
 }
 if(f["ShipPrefix"].ToString().Length>12)throw new Exception("Choose a shorter ship prefix.");
 Write(Out("Factions/"+Path.GetFileName(file)),f);
 Copy(Data+"/Portraits/"+i+".png",Content+"/Resources/HS/leader"+i+".png");
 Copy(Data+"/Portraits/"+portrait+".png",Content+"/Resources/HS/comms"+i+".png");
 var flag=Content+"/Resources/HS/flag"+i+".png";if(item==null)Copy(Data+"/Standards/"+i+".png",flag);else File.WriteAllBytes(flag,Convert.FromBase64String(item["png"].ToString()));
 }
 foreach(var num in new[]{1,5})foreach(string rel in new[]{"CrisisScenarios/"+num+".json","Events/galaxy_crisis_"+num+".json"}){
 var txt=File.ReadAllText(Def+rel).Replace("The Devourer Migration","The Pelion Offensive").Replace("The Converted Signal","The Directorate Signal").Replace("The Converted","The Signal Directorate").Replace("the Converted","the Signal Directorate").Replace("The Devourers","The Pelion extraction crews").Replace("the Devourers","the Pelion extraction crews").Replace("A swarm from beyond the galaxy's rim is migrating inward","A human extraction armada is crossing the rim").Replace("Two extragalactic broods approach the rim.","Two industrial convoys are approaching the frontier.").Replace("Refugees reveal a migrating predatory swarm.","Refugees have identified the Pelion refinery fleet.");
 Write(Out(rel),JsonNode.Parse(txt));
 }
 foreach(var file in Directory.GetFiles(Def+"Crisis","*.json")){
 var j=Read(file);int k=(int)j["FactionId"]-9000;
 j["FactionName"]=new[]{"Pelion Extraction Fleet","Provisional Congress","Signal Directorate"}[k];j["LeaderName"]=new[]{"Commodore Iona Marr","Speaker Adel Tay","Director Silas Orr"}[k];j["LeaderPortrait"]="HS/leader"+new[]{36,28,32}[k]+".png";j["Description"]=new[]{"A human industrial fleet feeds its foundries by stripping inhabited worlds. Its crews answer to a board elected by the fleet captains.","Breakaway human colonies have recalled their delegates and mobilized local defence fleets.","Human convoy officers have submitted to a coercive signal. Their ships carry the broadcast to every world they seize."}[k];
 Copy(Data+"/Standards/"+new[]{36,28,32}[k]+".png",Content+"/Resources/HS/flag"+(9000+k)+".png");
 Copy(Data+"/Portraits/"+new[]{36,28,32}[k]+".png",Content+"/Resources/HS/comms"+(9000+k)+".png");
 j["Species"]=JsonSerializer.SerializeToNode(new{Name="Human",Plural="Humans",Species="humanoid"});Write(Out("Crisis/"+Path.GetFileName(file)),j);
 }
 Atlas();
 }
 static void Atlas(){
 var start=new System.Diagnostics.ProcessStartInfo(Data+"/bin/Cartography.exe"){UseShellExecute=false,CreateNoWindow=true};
 start.ArgumentList.Add(Content+"/Resources/HS");start.ArgumentList.Add(Profile+"/TerritoryFlags.raw");
 using var child=System.Diagnostics.Process.Start(start);child.WaitForExit();
 if(child.ExitCode!=0)throw new Exception("Could not prepare map flag textures.");
 }
 static int Apply(string[] args){
 string path=Profile+"/Designs.json",archive=Profile+"/History";Directory.CreateDirectory(archive);
 var old=File.Exists(path)?Read(path):new JsonObject();var next=old.DeepClone().AsObject();
 var slot=-1;
 if(args[0]=="restore"){next=Read(args[1]).AsObject();}
 else{
 var item=Read(args[1]);slot=(int)item["slot"];if(slot<0||slot>=50)throw new Exception("Invalid slot");
 if((bool)item["reset"])next.Remove(slot.ToString());else{
 var d=item["design"];if(d["nation"].ToString().Trim().Length==0||d["ruler"].ToString().Trim().Length==0)throw new Exception("Enter names for the nation and leader.");
 if(d["nation"].ToString().Length>128||d["title"].ToString().Length+d["ruler"].ToString().Length>126||d["story"].ToString().Length>1650)throw new Exception("ORION needs a shorter name or history to reload that save.");
 var flag=Convert.FromBase64String(item["png"].ToString());if(flag.Length<60||flag.Length>8388608||flag[0]!=137||flag[1]!=80)throw new Exception("Flag export failed.");
 next[slot.ToString()]=item;
 }}
 if(!JsonNode.DeepEquals(old,next))Write(archive+"/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".json",old);
 try{Write(path,next);Generate();Check();if(slot>=0){File.WriteAllText(Profile+"/refresh.new",slot.ToString());File.Move(Profile+"/refresh.new",Profile+"/refresh.hs",true);}}
 catch{Write(path,old);Generate();throw;}return 0;
 }
 static void Check(){ChronosContent.Load(Base,new[]{Content},true);
 Console.WriteLine($"HS loaded {DefinitionRegistry.Factions.Count} nations, {DefinitionRegistry.CrisisFactions.Count} crisis factions, {PoliticsTables.Presets.Length} governments, {PoliticsTables.Policies.Length} laws, {PoliticsTables.Faiths.Length} beliefs");
 foreach(var f in DefinitionRegistry.Factions){int g=PoliticsTables.FindGovernment(f.Government);if(g<9||f.Species?.Name!="Human"||!DefinitionRegistry.FactionDefinitionFromMod(f.FactionId)||!File.Exists(Content+"/Resources/"+f.LeaderPortrait))throw new Exception("Missing HS nation "+f.FactionName+" / "+f.Government);}
 if(DefinitionRegistry.Factions.Count!=50||PoliticsTables.Presets.Length!=59||PoliticsTables.Faiths.Length!=7||PoliticsTables.Faiths[0].Name!="Mithaq")throw new Exception("Content check failed.");
 }
 static int Main(string[] args){try{
 if(args.Contains("qa")){Profile=Path.Combine(Path.GetTempPath(),"ValidationProfile");Mod=Profile+"/Mods/HumanityScattered";Content=Mod+"/content";Directory.CreateDirectory(Profile);if(args.Contains("custom")){Write(Profile+"/Designs.json",new Dictionary<string,JsonNode>{{"3",Read(Path.Combine(Path.GetTempPath(),"vega.json"))}});}}
 if(args.Length==2&&(args[0]=="apply"||args[0]=="restore"))return Apply(args);
 if(args.Contains("build"))Generate();Check();if(!File.Exists(Profile+"/TerritoryFlags.raw"))Atlas();
 if(args.Contains("test")){
 var conf=GalaxyConfig.LoadGalaxyCFG();conf.Radius=28;conf.Seed=82715;
 var host=ChronosSimulationHost.Create(Base,conf);var list=DefinitionRegistry.Factions.OrderBy(x=>x.FactionId).ToArray();list[0].IsLocal=true;
 host.GenerateNewGame(list);var state=host.State;int errs=0;
 foreach(var pair in state.Players){var player=pair.Value;if(player.IsCrisis)continue;var f=list[player.FactionId];var pol=state.Politics[pair.Key];string name=state.Characters[pol.RulerId].Name;
 if(args.Contains("custom")&&f.FactionId==3){
 Console.WriteLine("QA "+f.FactionName+" "+f.Government+" "+f.Faith+" "+f.StartingFood+" "+f.LeaderPortrait);
 if(!PoliticsRules.HasPolicy(state,pair.Key,7)||pol.Succession!=2||pol.Faith!=0||pol.Charter!=1||f.StartingFood!=3050||!f.LeaderPortrait.EndsWith("10.png"))throw new Exception("Selection mismatch");}
 var bad=pol.Preset!=f.FactionId+9||pol.Faith!=f.StartingPolicies[1]||pol.Charter!=f.StartingPolicies[2]||!PoliticsRules.HasPolicy(state,pair.Key,f.StartingPolicies[0])||name!=f.LeaderName||PopulationRaces.Name(state,player.FactionId)!="Human";
 if(bad||f.FactionId==0)Console.WriteLine($"{f.FactionId} {player.FactionName} {name} gov {pol.Preset} faith {pol.Faith} charter {pol.Charter} laws {pol.PolicyMask} expected {string.Join(",",f.StartingPolicies)}");
 if(bad)errs++;}
 Console.WriteLine("Spawned "+state.Players.Count+" mismatches "+errs);host.Tick(500);foreach(var n in state.Narratives.Instances.Values) Console.WriteLine("Active "+NarrativeSystem.StepDefinition(n).Title+" / "+n.Owner);var bytes=host.Save();Console.WriteLine("save "+bytes.Length);host.Load(bytes);host.Tick(1);Console.WriteLine($"Restored {host.State.Players.Count} tick {host.State.GameTick}");if(args.Contains("vote")){
 for(int n=0;n<2;n++){
 var ev=host.State.Narratives.Instances.Values.Single(x=>x.Owner==0&&NarrativeSystem.StepDefinition(x).Title==(n==0?"The oxygen vote":"Five-year plan"));
 Console.WriteLine("Resolving "+NarrativeSystem.StepDefinition(ev).Title);
 if(!NarrativeSystem.ResolveChoice(host.State,0,ev.Id,ev.Revision,n,host.GetService<Diplomacy>()))throw new Exception("Unable to resolve vote");
 host.Tick(300);var data=host.Save();host.Load(data);
 foreach(var mod in host.State.Modifiers[0])Console.WriteLine("Modifier "+(EventModType)mod.Type+" "+mod.Value+" through "+mod.ExpiresTick);
 if(!host.State.Modifiers[0].Any(x=>x.Value==(n==0?-8:8)))throw new Exception("Missing congress decision");
 }
 }if(errs>0||host.State.Players.Count!=50||host.State.GameTick<120)return 2;
 }
 return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
