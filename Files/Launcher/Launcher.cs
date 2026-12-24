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
[assembly: AssemblyVersion("0.3.1.0")]
[assembly: AssemblyFileVersion("0.3.1.0")]
[assembly: AssemblyTitle("Humanity Scattered")]
[assembly: AssemblyProduct("Humanity Scattered")]
[assembly: AssemblyDescription("Humanity Scattered • ORION launcher")]
class Home:Form {
 static readonly Color Mint=Color.FromArgb(155,233,169);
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
  var b=new Button{Text=text,Left=x,Top=y,Width=width,Height=primary?59:44,TextAlign=ContentAlignment.MiddleCenter,FlatStyle=FlatStyle.Flat,ForeColor=primary?Color.Black:Color.FromArgb(234,236,226),BackColor=primary?Mint:Color.FromArgb(16,19,16),Cursor=Cursors.Hand,Font=new Font("Consolas",primary?15f:11f,primary?FontStyle.Bold:FontStyle.Regular)};
  b.FlatAppearance.MouseDownBackColor=primary?Color.Wheat:Color.FromArgb(52,71,48);b.FlatAppearance.BorderColor=Color.FromArgb(62,72,60);b.FlatAppearance.MouseOverBackColor=primary?Color.White:Color.FromArgb(38,58,39);
  b.Click+=delegate{try{action();}catch(Exception ex){Error(ex);}};Controls.Add(b);
 }
 static void Error(Exception ex){MessageBox.Show(ex.Message,"Humanity Scattered",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 void Idle(){if(Running())throw new Exception("Close ORION before changing the installed roster. From New Campaign you can also use HS / Edit Nation and Flag.");}
 async void TaskRun(Action action,string wait,string ok){
  Enabled=false;status.Text=wait;try{await Task.Run(action);status.Text=ok;}
  catch(Exception ex){status.Text="Check failed. See Profile / LastCheck.txt";Error(ex);}finally{Enabled=true;}
 }
 void Flight(){
  string path=Path.Combine(Root,"Flight.ini");
  var lines=File.ReadAllLines(path).ToList();
  using(var dialog=new Form{Text="Humanity Scattered  /  Fleet settings",ClientSize=new Size(650,500),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(13,18,17),ForeColor=Color.White,Font=new Font("Consolas",10),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   dialog.Controls.Add(new Label{Text="FLIGHT CONTROL    /    CAMPAIGN PACE",Left=24,Top=22,Width=600,Height=28,ForeColor=Mint,Font=new Font("Consolas",14,FontStyle.Bold)});
   var choices=new ComboBox{Left=24,Top=65,Width=596,DropDownStyle=ComboBoxStyle.DropDownList};
   choices.Items.AddRange(new object[]{"Original rates","Moderate  /  75% transit speed","Deliberate  /  50% transit speed"});
   int mode=1;int pos=lines.FindIndex(x=>x.StartsWith("Preset="));if(pos>=0)int.TryParse(lines[pos].Substring(7),out mode);
   choices.SelectedIndex=Math.Max(0,Math.Min(2,mode));dialog.Controls.Add(choices);
   dialog.Controls.Add(new Label{Text="                       Original   Moderate  Deliberate\r\n\r\nSystem transit             100%        75%         50%\r\nJump preparation           100%       150%        200%\r\nJump travel                100%       150%        300%\r\nBattery reload             100%       165%        300%",Left=24,Top=112,Width=600,Height=124,Font=new Font("Consolas",12)});
   dialog.Controls.Add(new Label{Text="Slower combat flight applies at every pace.\r\nCustom rates in Flight.ini override the selected preset.\r\nKeep the same settings throughout a campaign.",Left=24,Top=258,Width=600,Height=70,ForeColor=Color.FromArgb(231,199,145)});
   int ci=lines.FindIndex(x=>x.StartsWith("Cohesion=")),value=0;
   if(ci>=0)int.TryParse(lines[ci].Substring(9),out value);
   dialog.Controls.Add(new Label{Text="ORDERED FORMATIONS  /  AUTO ORDERS",Left=24,Top=335,Width=600,Height=24,ForeColor=Mint});
   var cohesion=new ComboBox{Left=24,Top=365,Width=596,DropDownStyle=ComboBoxStyle.DropDownList};
   cohesion.Items.AddRange(new object[]{"Strict  /  maintain stations","Flexible  /  intercept and return","Independent  /  release all pilots in combat"});
   cohesion.SelectedIndex=Math.Max(0,Math.Min(2,value));dialog.Controls.Add(cohesion);
   var apply=new Button{Text="Apply settings",Left=435,Top=430,Width=185,Height=45,BackColor=Mint,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.OK};
   var guide=new Button{Text="Operations guide",Left=24,Top=430,Width=182,Height=45,FlatStyle=FlatStyle.Flat};
   guide.Click+=delegate{OpenPage("Fleet-Orders.txt");};
   var custom=new Button{Text="Edit Flight.ini",Left=224,Top=430,Width=192,Height=45,FlatStyle=FlatStyle.Flat};
   custom.Click+=delegate{dialog.Close();OpenPage("Flight.ini");};
   dialog.Controls.AddRange(new Control[]{apply,guide,custom});
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   string rule="Cohesion="+cohesion.SelectedIndex;if(ci>=0)lines[ci]=rule;else lines.Add(rule);
   string preset="Preset="+choices.SelectedIndex;
   if(pos>=0)lines[pos]=preset;else lines.Add(preset);
   File.WriteAllLines(path+".new",lines.ToArray());File.Replace(path+".new",path,path+".previous");
   status.Text="Fleet settings saved. "+choices.Text;
  }
 }
 void Restore(){
  Idle();Directory.CreateDirectory(Profile+"\\History");
  using(var pick=new OpenFileDialog{InitialDirectory=Profile+"\\History",Filter="HS roster history|*.json",Title="Restore a previous roster by date and time"}){
  if(pick.ShowDialog()!=DialogResult.OK)return;var file=pick.FileName;
  if(!String.Equals(Path.GetDirectoryName(file),Profile+"\\History",StringComparison.OrdinalIgnoreCase))throw new Exception("Choose an HS history file.");
  TaskRun(()=>Run("Forge","restore "+Q(file)),"Checking earlier roster…","Roster restored. Your previous choices are in history.");}
 }
 Image schematic;
 protected override void Dispose(bool disposing){if(disposing&&schematic!=null)schematic.Dispose();base.Dispose(disposing);}
 Home(){
  string plate=Root+@"\Integration\Interface\UIAssets\UI\Art\HS\hull.png";
  if(File.Exists(plate))using(var art=Image.FromFile(plate))schematic=new Bitmap(art);
  Text="Humanity Scattered  /  0.3.1";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);BackColor=Color.Black;ClientSize=new Size(780,530);DoubleBuffered=true;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  status=new Label{Left=28,Top=463,Width=725,Height=48,Text="Separate HS profile   /   Single player   /   Steam required",Font=new Font("Consolas",10f),ForeColor=Color.FromArgb(173,204,187)};Controls.Add(status);
  ButtonAt("PLAY HUMANITY SCATTERED",28,145,724,delegate{Idle();TaskRun(()=>{Run("Forge","");StartGame();},"Validating nations and laws…","ORION started. Choose HS / New Campaign.");},true);
  ButtonAt("Empire and flag workshop",28,260,351,delegate{Idle();new Studio(0,false).ShowDialog(this);});
  ButtonAt("Nations and beliefs",28,358,351,()=>OpenPage("Reference.html"));
  ButtonAt("Leaders and flags",28,309,351,()=>OpenPage("Gallery.html"));
  ButtonAt("Roster history",28,407,351,Restore);
  ButtonAt("Update mod",399,309,353,delegate{Idle();TaskRun(()=>{Run("Weave","core client");File.Copy(Play+"\\AppDependencies\\ChronosSimulationCore.dll",Root+"\\Integration\\bin\\ChronosSimulationCore.dll",true);Run("Forge","build");},"Applying local HS build to ORION 0.3.2…","Local mod updated and validated.");});
  ButtonAt("Update launcher",399,358,353,delegate{Idle();var p=Info(Root+"\\Launcher\\Update.exe",Process.GetCurrentProcess().Id.ToString());p.WorkingDirectory=Root+"\\Launcher";Process.Start(p);Close();});
  ButtonAt("Verify installation",399,260,353,delegate{Idle();TaskRun(()=>Run("Forge","verify"),"Testing 50 nations and a save round trip…","50 nations verified. Campaign save and reload passed.");});
  ButtonAt("Fleet settings",399,407,171,delegate{Idle();Flight();});
  ButtonAt("HS profile",578,407,174,delegate{Process.Start(new ProcessStartInfo(Profile){UseShellExecute=true});});
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;
  Pixel(g,"HS",28,37,9);Pixel(g,"HUMANITY SCATTERED",157,45,3);
  if(schematic!=null)g.DrawImage(schematic,501,24,251,88);
  using(var f=new Font("Consolas",10.5f))using(var br=new SolidBrush(Color.FromArgb(255,191,104))){
    g.DrawString("THE LIVING GALAXY / 0.3.1",f,br,155,80);
    g.DrawString("NATIONS AND FLAGS",f,br,26,229);
    g.DrawString("INSTALLATION    /    ORION 0.3.2",f,br,397,229);
  }
  using(var p=new Pen(Color.FromArgb(42,0,0,0)))for(int i=0;i<119;i+=4)g.DrawLine(p,0,i,Width,i);
  using(var p=new Pen(Color.FromArgb(58,71,54)))g.DrawLine(p,28,125,752,125);
 }
 class Studio:Form{
  WebView2 view=new WebView2{Dock=DockStyle.Fill};int slot;bool ingame,applying;
  public Studio(int i,bool fromGame){slot=i>=0&&i<50?i:0;ingame=fromGame;Text="Humanity Scattered  /  Empire workshop";Width=1400;Height=940;StartPosition=FormStartPosition.CenterScreen;WindowState=FormWindowState.Maximized;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Controls.Add(view);Shown+=Init;FormClosing+=(s,e)=>e.Cancel=applying;}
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
     if(msg=="loaded")return;
     applying=true;
     if(!ingame&&Running())throw new Exception("Use the HS editor in New Campaign while the game is running.");
     string packet=Temp+"\\profile-change.json";File.WriteAllText(packet,msg);
     await Task.Run(()=>Run("Forge","apply "+Q(packet)));
     if(ingame){applying=false;Close();return;}
     w.PostWebMessageAsJson("{\"ok\":true,\"message\":\"Applied to HS. The nation is available to players and AI in New Campaign.\"}");
    }catch(Exception ex){w.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(new{ok=false,message=ex.Message}));}finally{applying=false;}
   };
   w.Navigate(uri);
   }catch(Exception ex){Error(ex);Close();}
  }
 }
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Directory.CreateDirectory(Temp);
  try{if(args.Length==1&&args[0]=="--play"){Run("Forge","");StartGame();return;}
  if(args.Length==2&&args[0]=="--edit"){Application.Run(new Studio(int.Parse(args[1]),true));return;}
  Application.Run(new Home());}catch(Exception ex){Error(ex);}
 }
}
