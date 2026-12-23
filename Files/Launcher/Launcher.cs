using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
[assembly: AssemblyTitle("Humanity Scattered")]
[assembly: AssemblyProduct("Humanity Scattered")]
[assembly: AssemblyDescription("Humanity Scattered • ORION launcher")]
class Home:Form {
 static readonly Color Mint=Color.FromArgb(197,255,222);
 static readonly string Root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
 static readonly Dictionary<char,string> glyphs=new Dictionary<char,string>{
 {'H',"10001100011000111111100011000110001"},
 {'U',"10001100011000110001100011000111111"},
 {'M',"10001110111010110101100011000110001"},
 {'A',"01110100011000111111100011000110001"},
 {'N',"10001110011100110101100111001110001"},
 {'I',"11111001000010000100001000010011111"},
 {'T',"11111001000010000100001000010000100"},
 {'Y',"10001100010101000100001000010000100"},
 {'S',"11111100001000011111000010000111111"},
 {'C',"11111100001000010000100001000011111"},
 {'E',"11111100001000011110100001000011111"},
 {'R',"11110100011000111110101001001010001"},
 {'D',"11110100011000110001100011000111110"}
 };
 static void Pixel(Graphics g,string txt,int x,int y,int s) {
  foreach(char c in txt) {
   if(glyphs.ContainsKey(c)){
    string map=glyphs[c];
    for(int i=0;i<35;i++) if(map[i]=='1'){
     int xx=x+i%5*s,yy=y+i/5*s;
     for(int j=s;j>0;j--)using(var glow=new SolidBrush(Color.FromArgb(4,116,255,168)))g.FillRectangle(glow,xx-j,yy-j,s+2*j,s+2*j);
     using(var ink=new SolidBrush(Mint))g.FillRectangle(ink,xx,yy,s,s);
    }
   }
   x+=6*s;
  }
 }
 static void MakeIcon(){
  using(var b=new Bitmap(64,64))using(Graphics g=Graphics.FromImage(b)){
   g.Clear(Color.Black);Pixel(g,"HS",5,14,5);
   using(var m=new MemoryStream())using(var f=new BinaryWriter(File.Create("HS.ico"))){
    b.Save(m,System.Drawing.Imaging.ImageFormat.Png);
    f.Write((short)0);f.Write((short)1);f.Write((short)1);f.Write((byte)64);f.Write((byte)64);f.Write((short)0);f.Write((short)1);f.Write((short)32);f.Write((int)m.Length);f.Write(22);f.Write(m.ToArray());
   }
  }
 }
 static void OpenPage(string page){
  string path=Path.Combine(Root,page);
  if(!File.Exists(path)){MessageBox.Show("File missing. Use Update mod to repair HS.","Humanity Scattered");return;}
  Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Root});
 }
 
 static string Profile=Path.Combine(Root,"Profile"),Play=Path.Combine(Root,"Play"),Temp=Path.Combine(Root,"Cache");
 static string Q(string s){return "\""+s+"\"";}
 static ProcessStartInfo Info(string exe,string args){
  var p=new ProcessStartInfo(exe,args){UseShellExecute=false,WorkingDirectory=Root};
  p.EnvironmentVariables["TEMP"]=p.EnvironmentVariables["TMP"]=Temp;
  p.EnvironmentVariables["DOTNET_CLI_HOME"]=Temp+"\\cli";
  p.EnvironmentVariables["ORION_SAVE_DIRECTORY"]=Profile;
  return p;
 }
 static bool Running(){return Process.GetProcessesByName("ORION").Length>0;}
 static string Run(string name,string args){
  var p=Info(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"dotnet","dotnet.exe"),Q(Path.Combine(Root,"Integration","bin",name+".dll"))+" "+args);
  p.CreateNoWindow=true;p.RedirectStandardOutput=p.RedirectStandardError=true;
  using(var child=Process.Start(p)){
   var errors=child.StandardError.ReadToEndAsync();string result=child.StandardOutput.ReadToEnd();child.WaitForExit();
   File.WriteAllText(Profile+"\\LastCheck.txt",result+"\n"+errors.Result);
   if(child.ExitCode!=0)throw new Exception((errors.Result+result).Split('\n').FirstOrDefault()??"Check failed");
   return result.Trim();
  }
 }
 static void StartGame(){
  if(Running())throw new Exception("ORION is already running.");
  if(Process.GetProcessesByName("steam").Length==0)throw new Exception("Sign in to Steam before starting ORION.");
  var p=Info(Path.Combine(Play,"ORION.exe"),"");p.WorkingDirectory=Play;
  p.EnvironmentVariables["SteamAppId"]=p.EnvironmentVariables["SteamGameId"]="4914960";
  Process.Start(p);
 }
 Label status;
 void ButtonAt(string text,int x,int y,int width,Action action,bool primary=false){
  var b=new Button{Text=text,Left=x,Top=y,Width=width,Height=primary?59:44,TextAlign=ContentAlignment.MiddleCenter,FlatStyle=FlatStyle.Flat,ForeColor=primary?Color.Black:Mint,BackColor=primary?Mint:Color.FromArgb(8,15,12),Cursor=Cursors.Hand,Font=new Font("Consolas",primary?14f:10.5f,primary?FontStyle.Bold:FontStyle.Regular)};
  b.FlatAppearance.BorderColor=Color.FromArgb(54,85,71);b.FlatAppearance.MouseOverBackColor=primary?Color.White:Color.FromArgb(25,49,39);
  b.Click+=delegate{try{action();}catch(Exception ex){Error(ex);}};Controls.Add(b);
 }
 static void Error(Exception ex){MessageBox.Show(ex.Message,"Humanity Scattered",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 void Idle(){if(Running())throw new Exception("Close ORION before changing the installed roster. From New Campaign you can also use HS / Edit Nation and Flag.");}
 async void TaskRun(Action action,string wait,string ok){
  Enabled=false;status.Text=wait;try{await Task.Run(action);status.Text=ok;}
  catch(Exception ex){status.Text="Check failed. See Profile / LastCheck.txt";Error(ex);}finally{Enabled=true;}
 }
 void Restore(){
  Idle();Directory.CreateDirectory(Profile+"\\History");
  using(var pick=new OpenFileDialog{InitialDirectory=Profile+"\\History",Filter="HS roster history|*.json",Title="Restore a previous roster by date and time"}){
  if(pick.ShowDialog()!=DialogResult.OK)return;var file=pick.FileName;
  if(!String.Equals(Path.GetDirectoryName(file),Profile+"\\History",StringComparison.OrdinalIgnoreCase))throw new Exception("Choose an HS history file.");
  TaskRun(()=>Run("Forge","restore "+Q(file)),"Checking earlier roster…","Roster restored. Your previous choices are in history.");}
 }
 Home(){
  Text="Humanity Scattered";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);BackColor=Color.Black;ClientSize=new Size(616,530);DoubleBuffered=true;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  status=new Label{Left=40,Top=459,Width=536,Height=48,Text="Separate HS profile   /   Single player   /   Steam required",Font=new Font("Consolas",10f),ForeColor=Color.FromArgb(173,204,187)};Controls.Add(status);
  ButtonAt("▶   PLAY HUMANITY SCATTERED",40,157,536,delegate{Idle();TaskRun(()=>{Run("Forge","");StartGame();},"Validating nations and laws…","ORION started. Choose HS / New Campaign.");},true);
  ButtonAt("Empire and flag workshop",40,232,260,delegate{Idle();new Studio(0,false).ShowDialog(this);});
  ButtonAt("Nations and beliefs",316,232,260,()=>OpenPage("Reference.html"));
  ButtonAt("Leaders and flags",40,286,260,()=>OpenPage("Gallery.html"));
  ButtonAt("Roster history",316,286,260,Restore);
  ButtonAt("Update mod",40,340,260,delegate{Idle();TaskRun(()=>{Run("Weave","core client");File.Copy(Play+"\\AppDependencies\\ChronosSimulationCore.dll",Root+"\\Integration\\bin\\ChronosSimulationCore.dll",true);Run("Forge","build");},"Applying local HS build to ORION 0.3.2…","Local mod updated and validated.");});
  ButtonAt("Update launcher",316,340,260,delegate{Idle();var p=Info(Root+"\\Launcher\\Update.exe",Process.GetCurrentProcess().Id.ToString());p.WorkingDirectory=Root+"\\Launcher";Process.Start(p);Close();});
  ButtonAt("Verify installation",40,394,260,delegate{Idle();TaskRun(()=>Run("Forge","test"),"Testing 50 nations and a save round trip…","50 nations verified. Campaign save and reload passed.");});
  ButtonAt("Open HS profile",316,394,260,delegate{Process.Start(new ProcessStartInfo(Profile){UseShellExecute=true});});
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;Pixel(g,"HS",40,43,10);Pixel(g,"HUMANITY SCATTERED",192,57,3);
  using(var f=new Font("Consolas",10f))using(var br=new SolidBrush(Color.FromArgb(160,183,175)))g.DrawString("ORION   0.3.2      /      HS   0.1.0",f,br,189,91);
  using(var p=new Pen(Color.FromArgb(54,0,0,0)))for(int i=0;i<137;i+=4)g.DrawLine(p,0,i,Width,i);
 }
 class Studio:Form{
  WebView2 view=new WebView2{Dock=DockStyle.Fill};int slot;bool ingame,applying,qa;
  public Studio(int i,bool fromGame,bool test=false){qa=test;slot=i>=0&&i<50?i:0;ingame=fromGame;Text="Humanity Scattered  /  Empire workshop";Width=1400;Height=940;StartPosition=FormStartPosition.CenterScreen;WindowState=qa?FormWindowState.Minimized:FormWindowState.Maximized;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Controls.Add(view);Shown+=Init;FormClosing+=(s,e)=>e.Cancel=applying;}
  async void Init(object sender,EventArgs ev){
   try{
   var env=await CoreWebView2Environment.CreateAsync(null,Temp+"\\StudioWebView");await view.EnsureCoreWebView2Async(env);
   var w=view.CoreWebView2;string uri=new Uri(Root+"\\Humanity-Scattered.html").AbsoluteUri+"?workshop=hs";
   w.Settings.AreDevToolsEnabled=false;w.Settings.AreDefaultContextMenusEnabled=false;
   w.NavigationStarting+=(s,e)=>{if(e.Uri.Split('#')[0]!=uri)e.Cancel=true;};
   w.NewWindowRequested+=(s,e)=>e.Handled=true;
   w.WebMessageReceived+=async(s,e)=>{
    if(e.Source.Split('#')[0]!=uri||applying)return;
    try{
     string msg=e.TryGetWebMessageAsString();if(msg=="ready"){
      var file=Profile+"\\Designs.json";w.PostWebMessageAsJson("{\"type\":\"init\",\"slot\":"+slot+",\"saved\":"+(File.Exists(file)?File.ReadAllText(file):"{}")+"}");return;}
     if(msg=="loaded"){if(qa){var result=await w.ExecuteScriptAsync("JSON.stringify([act().nation,marks.length,drafts.length,document.getElementById('install').textContent])");File.WriteAllText(Temp+"\\StudioQA.txt",result);Close();}return;}
     applying=true;
     if(!ingame&&Running())throw new Exception("Use the HS editor in New Campaign while the game is running.");
     string packet=Temp+"\\profile-change.json";File.WriteAllText(packet,msg);
     await Task.Run(()=>Run("Forge","apply "+Q(packet)));
     if(ingame){applying=false;Close();return;}
     w.PostWebMessageAsJson("{\"ok\":true,\"message\":\"Applied to HS. The nation is available to players and AI in New Campaign.\"}");
    }catch(Exception ex){w.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new{ok=false,message=ex.Message}));}finally{applying=false;}
   };
   w.Navigate(uri);
   }catch(Exception ex){if(qa)File.WriteAllText(Temp+"\\StudioQA.txt",ex.ToString());else Error(ex);Close();}
  }
 }
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Directory.CreateDirectory(Temp);
  try{if(args.Length==1&&args[0]=="--play"){Run("Forge","");StartGame();return;}
  if(args.Length==1&&args[0]=="--qa"){Application.Run(new Studio(30,false,true));return;}
  if(args.Length==2&&args[0]=="--edit"){Application.Run(new Studio(int.Parse(args[1]),true));return;}
  Application.Run(new Home());}catch(Exception ex){Error(ex);}
 }
}
