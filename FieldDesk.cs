using System;
using System.Reflection;
using Crayon;
using OrionPort;
using Core.Simulation;

public static partial class Deck {
 static bool deskOpen;
 static int focusSite=2,focusGroup,lastField=-1,lastFieldTick=-1,fieldStamp,fieldSlot,fieldPin;
 static ulong lastImage,chartEpoch;
 // Owned by the client UI thread. Both rasters are completely repainted
 // before upload, and only the handles live for the current image epoch.
 static readonly byte[] chartPixels=new byte[ChartWidth*ChartHeight*4];
 static readonly byte[] reliefPixels=new byte[384*192*4];
 static float deskDelay;
 static MethodInfo boardRead,nameRead;
 static string deskNote="";
 static int filedAt,priorReceipt,priorCode;
 public static string FieldEnvelope(string block,string review)=>review!=null&&review.StartsWith("HSF.",StringComparison.Ordinal)?null:block;
 static void RetireField(){
  if(lastImage!=0&&chartEpoch==GameUI.ImageEpoch){
   GameUI.SetImageHandle("hs_terrain",0);GameUI.ReleaseImage(lastImage);
  }
  lastImage=0;lastFieldTick=-1;
 }
 static void ShowDesk(bool open){
  deskOpen=open;GameUI.SetVisible("hs_desk",open);
  GameUI.SetVisible("invasion_forces",!open);GameUI.SetVisible("invasion_orders",!open);
  GameUI.SetText("hs_theatre",open?"LANDING LIST":"FIELD MAP");
  if(!open){RetireField();lastField=-1;deskNote="";}
 }
 static bool councilOpen;
 static int chapter,subjectKey,portfolioCount=1;
 static float policyDelay;
 static MethodInfo councilRead;
 static void CabinetView(bool enabled){
  councilOpen=enabled;policyDelay=0;GameUI.SetVisible("hs_cabinet",enabled);
  GameUI.SetVisible("invasion_forces",!enabled);GameUI.SetVisible("invasion_orders",!enabled);
  GameUI.SetText("hs_council",enabled?"CLOSE":"CABINET");
 }
 // A small terrain key for the current visible target. Avoid synchronous
 // decoding of the large class illustration during a fleet engagement.
 static MethodInfo reliefRead;
 static ulong reliefEpoch,reliefImage;
 static int reliefKey;
 static void ClearRelief(){
  if(reliefImage!=0&&reliefEpoch==GameUI.ImageEpoch){
   GameUI.SetImageHandle("invasion_surface_art",0);GameUI.ReleaseImage(reliefImage);
  }
  reliefImage=0;
 }
 public static void ReliefPanel(GroundInvasionPanel w,GameState s,bool target){
  int p=w._planet;
  if(target&&(uint)p<(uint)s.nextPlanetId){
   reliefRead??=typeof(GameState).Assembly.GetType("Navy").GetMethod("SurveyWorld");
   var m=(int[])reliefRead.Invoke(null,new object[]{s,p});
   if(reliefImage==0||reliefKey!=m[1]||reliefEpoch!=GameUI.ImageEpoch){
    ClearRelief();
    var rgba=reliefPixels;
    for(int n=0;n<4608;n++){
     int c=Province(m,n);
     for(int j=0;j<16;j++){
      int pos=4*((n/96*4+j/4)*384+(n%96*4+j%4));
      rgba[pos]=(byte)(c>>16);rgba[pos+1]=(byte)(c>>8);rgba[pos+2]=(byte)c;rgba[pos+3]=255;
     }
    }
    reliefImage=GameUI.LoadRgba(rgba,384,192,false);reliefEpoch=GameUI.ImageEpoch;reliefKey=m[1];
    GameUI.SetImageHandle("invasion_surface_art",reliefImage);
   }
  }else ClearRelief();
  GameUI.SetVisible("invasion_surface_art",reliefImage!=0);
  GameUI.SetVisible("invasion_surface_none",reliefImage==0);
  GameUI.SetText("invasion_surface_none",target?"NO SURVEY IMAGE":"NO TARGET");
  GameUI.SetText("invasion_surface_name",target?s.planetStore.PlanetName[p]?.ToUpperInvariant():"");
  GameUI.SetText("invasion_surface_caption",reliefImage!=0?"SURVEY  /  SURFACE RELIEF":"");
 }
 public static void CloseDesk(){ClearRelief();if(deskOpen)ShowDesk(false);if(councilOpen)CabinetView(false);}
 static void CouncilView(GroundInvasionPanel w,CampaignGame game,float dt){
  var s=game.TerritorySnapshot?.State;int p=w._planet;
  if(s==null||game.Observer||p<0||p>=s.nextPlanetId){CabinetView(false);return;}
  int page=GameUI.ConsumeClick("hs_nextpage")?1:GameUI.ConsumeClick("hs_backpage")?-1:0;
  int target=GameUI.ConsumeClick("hs_nexttarget")?1:GameUI.ConsumeClick("hs_prevtarget")?-1:0;
  if(page!=0){chapter=(chapter+page+portfolioCount)%portfolioCount;subjectKey=0;}
  int action=-1;for(int k=0;k<8;k++)if(GameUI.ConsumeClick("hs_decision"+k))action=k;
  policyDelay-=dt;if(action<0&&page==0&&target==0&&policyDelay>0&&p==lastField)return;policyDelay=.25f;lastField=p;
  councilRead??=typeof(GameState).Assembly.GetType("Navy").GetMethod("CouncilReport");
  var a=(string[])councilRead.Invoke(null,new object[]{s,game.Slot,p,chapter,subjectKey+target});
  if(a==null){CabinetView(false);w._notice="Select a surveyed colony.";return;}
  portfolioCount=int.Parse(a[26]);subjectKey=int.Parse(a[27]);
  FieldText("ministry",a[0]);FieldText("subject","DIRECTIVES    /    "+(chapter+1)+" OF "+portfolioCount);
  for(int j=0;j<8;j++){
   FieldText("decision"+j,(j+1)+"    "+a[j+1]);GameUI.SetVisible("hs_decision"+j,a[j+1].Length>0);
  }
  GameUI.SetVisible("hs_targets",chapter==1||chapter>=5);GameUI.SetVisible("hs_tabs",portfolioCount>1);
  // This receipt concerns the instruction. Ratification is reported
  // separately by the conference, including refusals and expired offers.
  if(chapter==5&&a[23].StartsWith("Accepted",StringComparison.Ordinal))a[23]="Order filed"+a[23].Substring(8);
  for(int j=0;j<15;j++)FieldText("brief"+j,a[9+j]);
  if(action>=0&&a[1+action].Length>0){
   string cmd=$"HSF.C.{a[25]}.{chapter}.{action}.{a[29]}.{a[24]}.{a[28]}";
   FieldText("brief14",game.SubmitGroundLanding(-1,p,cmd)?"Awaiting cabinet receipt.":game.Notice);
  }
 }
 static void RenderDesk(int[][] board,int site,int group){
  var a=board[0];int tick=a[9];
  bool changed=fieldStamp!=a[10]||fieldPin!=site||fieldSlot!=group||lastImage==0||chartEpoch!=GameUI.ImageEpoch;
  if(!changed&&tick==lastFieldTick)return;
  bool moving=false;
  for(int i=0;i<8;i++)if(board[3][16*i]!=0)moving=true;
  if(!changed&&!moving&&tick/6==lastFieldTick/6)return;
  PaintField(board,site,group,chartPixels);
  ulong next=GameUI.LoadRgba(chartPixels,ChartWidth,ChartHeight,false);
  if(next==0){deskNote="Map texture unavailable.";return;}
  GameUI.SetImageHandle("hs_terrain",next);
  if(lastImage!=0&&chartEpoch==GameUI.ImageEpoch)GameUI.ReleaseImage(lastImage);
  chartEpoch=GameUI.ImageEpoch;lastImage=next;lastFieldTick=tick;fieldStamp=a[10];fieldPin=site;fieldSlot=group;
 }
 static string FieldReceipt(int code)=>code switch{
  1=>"Commander has discretion.",2=>"Holding position.",3=>"Advance ordered.",4=>"Withdrawal ordered.",
  5=>"Landing zone selected.",6=>"Reserve landed.",7=>"Repairs completed.",8=>"Route cut.",9=>"Route restored.",
  -1=>"Order expired. Review this planet.",-2 or -3=>"Formation unavailable.",-4=>"Check route, survey and formation.",
  -5=>"Check formation and transport space.",-6=>"Use an open zone (3, 5 or 12).",
  -7=>"Check troops, free beds and landing access.",-8=>"Need damaged site, control, alloy and energy.",
  -9 or -10=>"Check control, road status and alloy.",_=>""};
 static void FieldText(string tag,string value)=>GameUI.SetText("hs_"+tag,value);
 static string SeenCount(int n)=>n<0?"?":n.ToString();
 static string GroundName(int[] m,int n)=>(string)nameRead.Invoke(null,new object[]{m,n});
 static string PlaceType(int n)=>n switch{0=>"Capital",1=>"Junction",2=>"Port",3=>"Pass",4=>"Coast",5=>"Works",6=>"Redoubt",7=>"Basin",8=>"Uplands",9=>"Borough",10=>"Heights",11=>"Drop zone",12=>"Reach",_=>"Frontier"};
 public static void FieldControls(GroundInvasionPanel window,CampaignGame game,float dt){
  if(!window.IsOpen)return;
  bool dirty=GameUI.ConsumeClick("hs_theatre");
  if(dirty){if(councilOpen)CabinetView(false);ShowDesk(!deskOpen);}
  if(GameUI.ConsumeClick("hs_council")){if(deskOpen)ShowDesk(false);CabinetView(!councilOpen);}
  if(councilOpen){CouncilView(window,game,dt);return;}
  if(!deskOpen)return;
  var s=game.TerritorySnapshot?.State;
  int p=window._planet,carrier=window._carrier;
  if(s==null||game.Observer||!CampaignGame.CanInspectGround(s,game.Slot,false,p)){
   ShowDesk(false);window._notice="Choose one of your observed colonies.";window._refresh=0;return;
  }
  if(p!=lastField){RetireField();focusSite=2;focusGroup=0;lastField=p;deskNote="";dirty=true;}
  for(int i=0;i<14;i++)if(GameUI.ConsumeClick("hs_site"+i)){focusSite=i;dirty=true;}
  for(int k=0;k<4;k++)if(GameUI.ConsumeClick("hs_unit"+k)){focusGroup=k;dirty=true;}
  int action=-1;
  for(int n=0;n<9;n++)if(GameUI.ConsumeClick("hs_act"+n))action=n;
  bool drop=GameUI.ConsumeClick("hs_drop");
  deskDelay-=dt;if(!dirty&&deskDelay>0&&action<0&&!drop)return;
  deskDelay=0.15f;
  if(boardRead==null){
   var sim=typeof(GameState).Assembly.GetType("Navy");
   boardRead=sim.GetMethod("FieldReport");nameRead=sim.GetMethod("SurveyName");
  }
  int slot=focusGroup+(OccupationRules.PlanetController(s,p)==game.Slot?4:0);
  var data=(int[][])boardRead.Invoke(null,new object[]{s,game.Slot,p,focusSite,slot});
  if(data==null){ShowDesk(false);window._notice="Survey this system for surface operations.";window._refresh=0;return;}
  var a=data[0];var t=data[2];var b=data[3];
  int offset=slot*16,at=focusSite*8;bool ready=b[offset]>0;
  for(int i=0;i<14;i++)GameUI.SetStyleRole("hs_site"+i,i==focusSite?"ChoiceSelected":"ButtonQuiet");
  for(int i=0;i<4;i++){
   int men=b[(i+slot/4*4)*16];
   FieldText("unit"+i,men>0?(i+1)+"  /  "+men:(i+1)+"  /  -");
   GameUI.SetStyleRole("hs_unit"+i,i==focusGroup?"ChoiceSelected":"ButtonQuiet");
  }
  if(dirty)deskNote="";
  if(drop){
   string why=game.GroundLandingBlock(s,carrier,p);
   if(why!=null)deskNote=why;
   else{window.Confirm(game,s);deskNote=window._notice;}
  }else if(action>=0){
   if(action<4&&!ready)deskNote="Select a deployed formation.";
   else if(action==4&&a[5]<0)deskNote="Choose zone 3, 5 or 12.";
   else if(action>=7&&a[15]==0)deskNote="Control both endpoints of a known road.";
   else{
    int gen=CampaignGame.IsTroopCarrier(s,game.Slot,carrier)?s.UnitGeneration(carrier):-1;
    string message=$"HSF.{a[10]}.{action}.{focusSite}.{slot}.{b[offset+12]}.{carrier}.{gen}.{a[15]-1}";
    filedAt=a[9];priorReceipt=a[13];priorCode=a[14];
    deskNote=game.SubmitGroundLanding(-1,p,message)?"Awaiting command receipt.":game.Notice;
   }
  }else if(deskNote=="Awaiting command receipt."){
   // A first order can execute at tick zero. The result code, not the
   // date, distinguishes a real receipt from an empty ledger.
   if(a[14]!=0&&a[13]>=filedAt&&(a[13]!=priorReceipt||a[14]!=priorCode||a[9]>filedAt))deskNote="";
   else if(a[9]-filedAt>=18)deskNote="Receipt delayed. Check the order before retrying.";
  }
  string biome="Temperate|Ocean|Desert|Glacial|Molten|Gas giant|Barren|Toxic|Jungle".Split('|')[data[1][0]];
  FieldText("map_title",biome.ToUpperInvariant()+"    /    SURFACE OPERATIONS     +     "+GroundName(data[1],focusSite).ToUpperInvariant());
  FieldText("intel","INTELLIGENCE    /    "+(a[2]<0?"NO TROOP REPORT":a[2]+" TICKS OLD"));
  FieldText("ground_owner","Title "+a[21]+"    Control "+a[22]+"    Guard "+SeenCount(a[1]));
  FieldText("observed",a[3]==1?$"Yield {a[12]/10}%   Resistance {a[8]}%   Lost {a[23]}":a[3]==2?"Beach losses "+a[23]+"   /   local reports only":"Terrain survey  /  force details withheld");
  FieldText("focus",PlaceType(focusSite).ToUpperInvariant()+"   "+(focusSite+1)+"   /   "+(t[at]<0?"UNCONFIRMED":t[at]==1?"HELD":"OPPOSING"));
  FieldText("people","Pops "+SeenCount(t[at+3])+"   Structures "+SeenCount(t[at+4])+"   Fort "+SeenCount(t[at+7]));
  FieldText("route","From "+(a[20]+1)+"   Cost "+SeenCount(a[18])+"   Priority "+SeenCount(a[19])+"   Damage "+SeenCount(t[at+1]));
  FieldText("works","Trenches "+SeenCount(t[at+2])+"   "+(a[15]==0?"No secured link":"Link to "+(a[17]+1)+(a[16]>0?" severed":" intact")));
  FieldText("zone","LANDING   /   ZONE "+(a[4]+1)+"     "+(a[5]<0?"":"APPROACH "+a[5]));
  FieldText("store","Stores "+SeenCount(a[6])+"    Port "+SeenCount(a[7])+"    Delivered "+SeenCount(a[11]));
  FieldText("command","FORMATIONS    /    "+(slot>=4?"GARRISON":"EXPEDITION"));
  FieldText("column_state",ready?"At "+(b[offset+1]+1)+"    Goal "+(b[offset+3]+1)+"    "+("Auto|Hold|Advance|Withdraw".Split('|')[b[offset+7]]):"No troops in this group");
  FieldText("journey",ready?(b[offset+10]!=0?"Route blocked":b[offset+5]>0?"Leg "+b[offset+4]+"/"+b[offset+5]+" to "+(b[offset+2]+1):"At site")+"    "+(b[offset+14]<0?"Isolated":b[offset+8]>0?"Hungry "+b[offset+8]:"Ready"):"Pick a numbered site to inspect it.");
  FieldText("receipt",a[14]!=0&&deskNote!="Awaiting command receipt."?"T"+a[13]+"   "+FieldReceipt(a[14]):"");
  FieldText("reason",deskNote.Length>53?deskNote.Substring(0,50)+"...":deskNote);
  FieldText("advice","Zones 3, 5, 12    /    Advance redirects a group");
  RenderDesk(data,focusSite,slot);
 }
}
