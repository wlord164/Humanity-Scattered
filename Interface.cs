using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

internal static class Interface {
    const string Mint="9BE9A9",Bone="D3DBCD",Gold="FFBF68",Red="FF8C7F",Paper="F2F1E9",Muted="B1B6AD",Black="030403";
    const string Display="ChakraPetch-SemiBold";
    static bool Is(string s,string pat)=>Regex.IsMatch(s,pat,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static double Component(string color,int i)=>Math.Round(Convert.ToInt32(color.Substring(2*i,2),16)/255d,4);
    static string Triplet(string c)=>string.Join(", ",Enumerable.Range(0,3).Select(i=>Component(c,i).ToString(CultureInfo.InvariantCulture)));
    static void Paint(JsonNode n,string prefix,string c,double alpha=1){
        for(int i=0;i<3;i++)n[prefix+"RGB"[i]]=Component(c,i);
        n[prefix+"A"]=alpha;
    }
    static string Color(string role,string key) {
        bool danger=Is(role,"Danger|Negative|Critical|Alert|Decline|Hostile|Red$|Error|Loss|Bad$");
        bool caution=Is(role,"Amber|Orange|Warning|Cost|Caution|Pending|Pause");
        bool active=Is(role,"Primary|Selected|Active|Positive|Success|Gain|Good$|Green|Accept|Confirm|Current");
        bool band=Is(role,"Header$|Strip$|TitleBar|Section$|Band$|Bar$");
        bool control=Is(role,"Button|Choice|Input|Tab|MenuItem|Picker|Selector|Toggle|Check|Slider");
        string ink=danger?Red:caution?Gold:active?Mint:Bone;
        string select=danger?"471F23":caution?"42301B":"18311F";
        switch(key){
        case "Text":return Is(role,"Disabled")?"898F83":Is(role,"Ok|Done$|Complete$|Available$|ToggleOn$|SwitchOn$|Hover$")?Mint:danger||caution||active?ink:
            Is(role,"^Title|Wordmark|Name$|LargeStrong|Heading$|ValueStrong|Headline")?Mint:
            Is(role,"Muted|^Label$|Hint|Metadata|Secondary|Dim|Caption")?Muted:
            Is(role,"Strong|LabelText|Key$|Category|Link|Section|Code$")?Bone:Paper;
        case "Background":
            if(Is(role,"^Fill|Glyph|Thumb|Icon$"))return role=="FillMuted"?"C4D1BD":ink;
            if(Is(role,"Rule|Separator|Divider"))return "343932";
            if(Is(role,"Backdrop|Scrim|Shadow|Shade"))return "010201";
            if(Is(role,"Meter|Progress|Track$"))return "30352F";
            if(Is(role,"Mark$|Indicator$|Dot$|Pip$|Accent$"))return ink;
            if(Is(role,"Disabled"))return "0D0F0D";
            if(Is(role,"Hover$"))return "252F25";
            if(active||caution||danger||Is(role,"Complete|Researching|Available|Picked|ToggleOn$|SwitchOn$|RowHighlight"))return select;
            if(control)return "151815";
            if(band)return "101610";
            if(Is(role,"Card|Pane|Box|Cell|Raised|Panel|Table|Summary"))return "0B0D0B";
            return Black;
        case "Border":return danger||active||caution?ink:band?"52644E":control?"505B4E":"393F38";
        case "Selected border":return danger?Red:Gold;
        case "Selected":return Is(role,"Meter|Progress")?ink:select;
        case "ProgressFill":return Is(role,"Shield|Blue")?Bone:Is(role,"Hull|Health|Research")?Mint:ink;
        case "Hover":return danger?"63282D":caution?"62421D":"293C2B";
        case "Pressed":return danger?"381419":"36543A";
        default:return null;
        }
    }
    static string Style(string role,string block) {
        if(Is(role,@"^(EmpireTint|EmpireName|EmpireShadow|Region|Galaxy|Map|OpsMap|FillResource|SystemLabel|WorldLabel|LoadingGrid|LoadingFocus|Drag|PortraitOverlay)"))return block;
        string result=Regex.Replace(block,@"(?m)^    ([\w ]+): \[([\d.]+), *([\d.]+), *([\d.]+), *([\d.]+)\]",m=>{
            string k=m.Groups[1].Value,c=Color(role,k),a=m.Groups[5].Value;
            if(k=="Background"&&double.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture)>0.65&&!Is(role,"Button|Tab|MenuItem|SetupNav"))return m.Value;
            if(c==null||double.Parse(a,CultureInfo.InvariantCulture)==0)return m.Value;
            if(k=="Border"&&Is(role,"Button|Tab|Choice|Input|MenuItem"))a="0.82";
            return "    "+k+": ["+Triplet(c)+", "+a+"]";
        });
        bool display=Is(role,"^(Title|Heading|Wordmark|WordmarkAbout|LargeStrong|MenuItem.*|Name|Headline|HeadingStrong)$");
        if(display){
            result=Regex.Replace(result,@"(?m)^    Font: [\w-]+","    Font: "+Display);
            result=Regex.Replace(result,@"(?m)^    FontSize: [\d.]+",m=>"    FontSize: "+(role=="Title"?30:role=="Wordmark"?88:role.StartsWith("MenuItem")?28:role=="Heading"?22:role=="WordmarkAbout"?54:25));
        }
        if(Is(role,"Code$|^Mono|^Date$|^Clock$|^Key$"))result=Regex.Replace(result,@"(?m)^    Font: [\w-]+","    Font: IBMPlexMono-SemiBold");
        if(Is(role,"Meter|Progress"))result=result.Replace("ProgressSegments: 0","ProgressSegments: 16").Replace("ProgressSegmentGap: 0","ProgressSegmentGap: 2");
        return result.Replace("CornerStyle: 1","CornerStyle: 0");
    }
    static int serial;
    static JsonObject Node(int type,int w,int h){
        int id=780000000+serial++;
        return new JsonObject {["Id"]=id,["Name"]="hs_ui_"+id,["Type"]=type,["Visible"]=true,["StyleEnabled"]=false,["HitTestable"]=false,["BlocksInput"]=false,["WidthKind"]=w==0?1:3,["WidthValue"]=w,["HeightKind"]=h==0?1:3,["HeightValue"]=h,["R"]=1,["G"]=1,["B"]=1,["A"]=1,["BgA"]=0};
    }
    static JsonObject Plate(string name,int w,int h) {
        var n=Node(4,w,h);n["ImagePath"]="UI/Art/HS/"+name+".png";return n;
    }
    static JsonObject Caption(string text,int size=16,string color=Bone){
        var n=Node(1,0,size+5);n["Text"]=text;n["FontPath"]="ui/fonts/IBMPlexMono-SemiBold.ttf";n["FontSize"]=size/7d;Paint(n,"",color);return n;
    }
    static void Edge(JsonNode n,string color,string side,int size) {
        n["Border"+side]=size;Paint(n,"Border",color);
    }
    static string Symbol(string s){
        if(Is(s,"Fleet|Combat|Unit|Reinforce|Refit"))return "fleet-compositor";
        if(Is(s,"Ship|Station|Design|Construction"))return "ship-designer";
        if(Is(s,"Diplom|Contact|Federat|Trade|Negoti|Comms|Embassy|Contract"))return "contacts";
        if(Is(s,"Operations|Invasion|War|Peace"))return "war";
        if(Is(s,"Empire|Election|Government|Creator|NewGame|Institution"))return "empire";
        if(Is(s,"Research|Science|Biosecurity"))return "research";
        if(Is(s,"Market|Commerce|Resource|Logistics"))return "commerce";
        if(Is(s,"Sector|Planet|System|Expansion|Ground"))return "sectors";
        if(Is(s,"Load|Save|Pause|Settings|About|Guide|Story|Situation|Mod|Information"))return "command-guide";
        return null;
    }
    static void Shape(string screen,JsonNode n){
        var name=(string)n["Name"]??"";var role=(string)n["StyleRole"]??"";
        var children=n["Children"] as JsonArray;
        if(children!=null)foreach(var ch in children.ToArray())Shape(screen,ch);
        if(role=="Header"&&children!=null&&children.Count>1){
            var mark=Node(0,5,0);Paint(mark,"Bg",Is(screen,"Alert|War|Peace|Invasion|Refit|Report|Combat")?Gold:Mint);children.Insert(0,mark);
            if(children.Any(c=>(string)c["StyleRole"]=="Title")&&n["HeightValue"]?.ToString()!="24"){
                string icon=Symbol(screen);
                if(icon!=null)children.Insert(1,Plate(icon,20,20));
            }
            n["PadLeft"]=0;
        }
        if(Is(role,"^Button|^Tab|^MenuItem|^Choice|^Pane|^Window|^Card|^Box|^Header")){
            foreach(string c in new[]{"TL","TR","BL","BR"})n["Radius"+c]=0;
        }
        // Keep rendered overlays and the mapping from action IDs to simulation commands intact.
        if(screen=="StationInspector"&&name.StartsWith("station_tab_")){
            n["StylePath"]="ui/styles/tactical_terminal.json";n["StyleEnabled"]=true;n["StyleRole"]="Tab";
            Paint(n,"","131713");Paint(n,"ButtonSelected","1A3B20");Paint(n,"ButtonHover","273423");
            Paint(n,"ButtonPressed","354835");Paint(n,"Border","475543");
        }
        if(screen=="Information"||screen=="BootStatus"){
            if(name=="Heading"||name=="Status"){n["FontPath"]="ui/fonts/"+Display+".ttf";Paint(n,"",Mint);}
            if(name=="Body"){n["FontPath"]="ui/fonts/Inter-Regular.ttf";Paint(n,"",Paper);}
            if(name=="Back"){Paint(n,"","172C1B");Edge(n,Mint,"Left",3);}
        }
        var path=(string)n["ImagePath"]??"";
        if(path.StartsWith("UI/Art/NavigationBar/")){
            n["ImagePath"]=path.Replace("/NavigationBar/","/HS/");
            if(screen=="NavigationBar"){n["WidthValue"]=22;n["HeightValue"]=22;}
        }
        if(role=="Strip"&&children!=null&&children.Count>1){
            n["PadLeft"]=9;Edge(n,"485544","Left",2);
        }
        if(role=="CloseButton"||role=="HeaderButton")n["PadTop"]=0;
        if(role=="PaneOutline"&&Is(name,"summary|overview|stat|detail|identity|^.*_head$"))Edge(n,"546550","Left",2);
        if(role=="MeterAmber"&&Is(name,"shield|armor|hull|capacity|research|progress"))n["HeightValue"]=Math.Max(6,(int)double.Parse(n["HeightValue"]?.ToString()??"0",CultureInfo.InvariantCulture));
        if(role=="LabelTextStrong"&&Is(name,"_title$|_heading$")){n["StyleEnabled"]=false;n["FontPath"]="ui/fonts/"+Display+".ttf";n["FontSize"]=2.8;Paint(n,"",Bone);}
        if(Is(role,"^(ButtonPrimary|TabSelected|ChoiceSelected|MenuItemSelected|RowButtonSelected)$"))Edge(n,Mint,"Left",3);
        if(role=="ButtonDanger")Edge(n,Red,"Left",2);
        if(screen=="MainMenu"){
            if(role.StartsWith("MenuItem")){n["HeightValue"]=53;n["PadLeft"]=20;}
            if(name=="Image"){n["Floating"]=false;n["OffsetX"]=0;n["OffsetY"]=0;n["ImagePath"]="UI/Art/HS/survey.png";n["WidthValue"]=692;n["HeightValue"]=227;Paint(n,"","FFFFFF");}
        }
        if(Is(name,"^selection_identity$|^empire_nameplate$|^topbar_empire$|^newgame_empire_strip$|^fleet_summary_panel$|^planet_identity$|^station_identity$"))Edge(n,Mint,"Left",3);
        if(Is(name,"^outliner_title$|^clock_date_label$|^nav_head_title$|^speed_head_title$|^resource_name$|^topbar_capacity_label$|^gametime_text$")){
            n["StyleEnabled"]=false;n["FontPath"]="ui/fonts/IBMPlexMono-SemiBold.ttf";n["FontSize"]=name=="gametime_text"?2.35:2.0;Paint(n,"",name=="gametime_text"?Gold:Bone);
        }
        if(Is(screen,"HoverPopup|ContextOrder|Tooltip|Report|Alert|Notification|Transmission|StoryTray|^ResearchCard$")&&Is(role,"^Window|^Card$|^Box$|^Pane$|^ContextOrderAction$"))Edge(n,Is(screen,"Report|Alert|Transmission|StoryTray")?Gold:"53694F","Left",2);
        if(Is(screen,"^ShipDesigner|^Planet|^Research|^Logistics|^Diplomacy|^Contacts|^Election|^Empire|^Trade|^Market|^Fleet|^Operations|^Station")&&role=="Rule"&&n["HeightValue"]?.ToString()=="1"){n["StyleEnabled"]=false;Paint(n,"Bg","333931");}
        switch(name){
        case "main_menu_overview":n["PadLeft"]=56;n["PadTop"]=102;break;
        case "main_menu_identity":n["HeightValue"]=432;n["WidthValue"]=916;n["ChildGap"]=12;break;
        case "main_menu_tagline":n["Visible"]=true;n["Text"]="THE LIVING GALAXY    /    0.3.0";n["StyleEnabled"]=false;n["FontSize"]=2.5;n["FontPath"]="ui/fonts/IBMPlexMono-SemiBold.ttf";Paint(n,"",Gold);break;
        case "main_menu_wordmark":n["Text"]="HUMANITY SCATTERED";break;
        case "main_menu_wordmark_rule":n["WidthValue"]=692;n["HeightValue"]=3;n["StyleEnabled"]=false;Paint(n,"Bg",Mint);break;
        case "main_menu_description":n["Visible"]=false;break;
        case "newgame_heading":n["Text"]="HUMANITY SCATTERED";break;
        case "newgame_empire_strip_title":n["Text"]="NATIONS";break;
        case "newgame_empire_col_name":n["Text"]="NATION / LEADER";break;
        case "main_menu_continue_strip_title":n["Text"]="LAST CAMPAIGN";break;
        case "topbar_empire_emblem":n["WidthValue"]=26;n["HeightValue"]=24;break;
        case "nav_head_title":n["Text"]="MAP";break;
        case "nav_group_map_text":n["Text"]="VIEW";break;
        case "speed_head_title":n["Text"]="TIME";break;
        case "outliner_title":n["Text"]="OUTLINER";break;
        case "button_speed_normal":n["WidthValue"]=82;break;
        case "fleet_designs":children.Add(Plate("hull",260,92));break;
        case "fleet_title":n["Text"]="FLEET MANAGEMENT";break;
        case "fleet_orders_title":n["Text"]="TACTICAL ORDERS";break;
        case "fleet_summary_panel":Edge(n,Bone,"Left",3);break;
        case "fleet_designs_title":n["Text"]="SHIP DESIGNS";break;
        case "fleet_header":n["HeightValue"]=44;break;
        case "fleet_roster_panel":n["HeightValue"]=182;children.Insert(0,Caption("FLEET ROSTER",14));break;
        case "fleet_manager_view":children.Insert(0,Caption("COMPOSITION",14));break;
        case "fleet_orders":Edge(n,"475744","Left",3);break;
        case "fleet_capacity_meter":n["HeightValue"]=9;break;
        case "fleet_overview":Edge(n,Mint,"Left",3);break;
        }
    }
    static void FieldLayer(JsonNode root){
        var window=root["Children"][0]["Children"][0];
        var rows=window["Children"].AsArray();
        var header=rows[0]["Children"].AsArray();
        var model=header.First(n=>n["Name"].ToString().Contains("guide_context"));
        JsonObject Box(string key,int w,int h,bool column,int gap) {
            var n=Node(0,w,h);n["Name"]="hs_"+key;n["Direction"]=column?1:0;
            n["ChildGap"]=gap;n["Children"]=new JsonArray();
            Paint(n,"",key=="ground_staff"?"0B100E":"050906");Paint(n,"Bg","050906");
            return n;
        }
        void Add(JsonNode box,params JsonNode[] cells){foreach(var item in cells)box["Children"].AsArray().Add(item);}
        JsonObject Button(string key,string label,int w,int h=34) {
            var b=model.DeepClone().AsObject();
            b["Id"]=780000000+serial++;b["Name"]="hs_"+key;b["ActionId"]="hs_"+key;
            b["StyleRole"]="ButtonQuiet";b["Tag"]="tt.ButtonQuiet";b["Text"]=label;
            b["WidthKind"]=3;b["WidthValue"]=w;b["HeightKind"]=3;b["HeightValue"]=h;
            b["PadLeft"]=4;b["PadRight"]=4;b["FontSize"]=2.0;return b;
        }
        JsonObject Label(string key,string text,string col=Bone,int size=16) {
            var label=Caption(text,size,col);label["Name"]="hs_"+key;return label;
        }
        header.Insert(header.Count-2,Button("theatre","FIELD MAP",132,34));
        header.Insert(header.Count-2,Button("council","CABINET",126,34));
        var cabinet=Box("cabinet",0,0,false,32);cabinet["Visible"]=false;
        cabinet["PadLeft"]=24;cabinet["PadRight"]=16;cabinet["PadTop"]=16;
        var decisions=Box("decisions",340,0,true,9);var brief=Box("policy",1080,0,true,11);
        Add(cabinet,decisions,brief);
        var tabs=Box("tabs",340,42,false,8);
        Add(tabs,Button("backpage","PREVIOUS",158),Button("nextpage","NEXT",158));
        Add(decisions,tabs,Label("subject","DIRECTIVES",Gold,18));
        for(int i=0;i<8;i++)Add(decisions,Button("decision"+i,"ACTION",324,40));
        var targets=Box("targets",340,44,false,8);
        Add(targets,Button("prevtarget","< TARGET",158),Button("nexttarget","TARGET >",158));Add(decisions,targets);
        Add(brief,Label("ministry","CABINET",Mint,24));
        for(int i=0;i<15;i++)Add(brief,Label("brief"+i," ",i==14?Gold:i==0||i==4||i==7?Mint:Bone,18));
        var desk=Box("desk",0,0,false,18);desk["Visible"]=false;
        desk["PadLeft"]=12;desk["PadRight"]=12;desk["PadTop"]=12;
        var left=Box("cartography",960,0,true,8);var right=Box("ground_staff",490,0,true,8);
        Add(desk,left,right);
        var map=Node(4,960,480);map["Name"]="hs_terrain";map["HitTestable"]=true;
        var numbers=Box("atlas_index",960,34,false,4);
        for(int i=0;i<14;i++)Add(numbers,Button("site"+i,(i+1).ToString(),64));
        Add(left,Label("map_title","SURFACE SURVEY",Mint,18),map,numbers,
            Label("key","MINT +  ours    CORAL -  opposing    BONE  unknown    GOLD  selected    Underline  zone",Muted,15),
            Label("lines","Solid supply lane    /    dotted trail    /    red break    /    striped contact line",Muted,15));
        var pick=Box("column",480,35,false,5);
        for(int k=0;k<4;k++)Add(pick,Button("unit"+k,"GROUP "+(k+1),115));
        var orders=Box("orders",480,35,false,5);
        Add(orders,Button("act2","ADVANCE",115),Button("act1","HOLD",115),Button("act3","WITHDRAW",115),Button("act0","DELEGATE",115));
        var beach=Box("beach",480,35,false,5);
        Add(beach,Button("act4","SET ZONE",155),Button("drop","LAND",155),Button("act5","RELIEVE",155));
        var engineer=Box("engineer",480,35,false,5);
        Add(engineer,Button("act6","REBUILD",155),Button("act7","CUT LINK",155),Button("act8","REPAIR LINK",155));
        Add(right,Label("intel","RECONNAISSANCE",Gold),Label("ground_owner",""),Label("observed",""),
            Label("focus","OBJECTIVE",Mint,19),Label("people",""),Label("route",""),Label("works",""),
            engineer,Label("zone","LANDING ZONE",Mint),beach,Label("store",""),
            Label("command","FORMATIONS",Mint),pick,Label("column_state",""),Label("journey",""),orders,
            Label("receipt","",Gold,15),Label("reason","",Gold,15),Label("advice","",Muted,15));
        // The engine resolves scripted visibility, text and image updates by
        // ActionId. Captions and containers need it just as buttons do.
        void Bind(JsonNode node){
            node["ActionId"]=(string)node["Name"];node["Floating"]=false;node["FloatAnchor"]=-1;
            if(node["Children"] is JsonArray children)foreach(var child in children)Bind(child);
        }
        Bind(cabinet);rows.Insert(2,cabinet);
        Bind(desk);
        rows.Insert(2,desk);
    }
    public static void Apply(string game,string output,bool proof=false){
        serial=1;
        string ui=Path.Combine(output,"UI"),source=Path.Combine(game,"UI");
        Directory.CreateDirectory(Path.Combine(ui,"Prefabs"));Directory.CreateDirectory(Path.Combine(ui,"Styles"));
        string style="Styles/Roles.claystyle";
        string Input(string p)=>File.ReadAllText(Path.Combine(File.Exists(Path.Combine(ui,p))?ui:source,p));
        var roles=Regex.Replace(Input(style),@"(?ms)^  (\w+):\r?\n.*?(?=^  \w+:|\z)",m=>Style(m.Groups[1].Value,m.Value));
        File.WriteAllText(Path.Combine(ui,style),roles);
        foreach(string file in Directory.GetFiles(Path.Combine(source,"Prefabs"),"*.clayprefab").OrderBy(p=>p,StringComparer.Ordinal)){
            string screen=Path.GetFileNameWithoutExtension(file);
            if(proof&&screen!="FleetManagement"||screen.StartsWith("Galaxy")||screen=="SystemWorldLabel"||screen=="MapOverlayLabels")continue;
            string p="Prefabs/"+Path.GetFileName(file),s=Input(p);
            var json=JsonNode.Parse(s,new JsonNodeOptions(),new JsonDocumentOptions{MaxDepth=256});
            Shape(screen,json["Root"]);
            if(screen=="GroundInvasion")FieldLayer(json["Root"]);
            File.WriteAllText(Path.Combine(ui,p),json.ToJsonString(new JsonSerializerOptions{MaxDepth=256,WriteIndented=true}));
        }
    }
#if PREVIEW
    public static void Main(string[] args)=>Apply(args[0],args[1],args.Length>2);
#endif
}
