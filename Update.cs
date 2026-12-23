using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class Update{
 [STAThread]static int Main(string[] args){
 string dir=AppDomain.CurrentDomain.BaseDirectory;Directory.SetCurrentDirectory(dir);
 bool build=args.Length>0&&args[0]=="build";
 try{
 var p=new ProcessStartInfo(Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(),"csc.exe"),"/nologo /target:winexe /platform:x64 /codepage:65001 /win32icon:HS.ico /out:HS.next.exe /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:Microsoft.Web.WebView2.Core.dll Launcher.cs"){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
 using(var child=Process.Start(p)){string result=child.StandardOutput.ReadToEnd();child.WaitForExit();if(child.ExitCode!=0)throw new Exception(result);}
 if(!build&&args.Length>0){try{using(var process=Process.GetProcessById(int.Parse(args[0])))process.WaitForExit(8000);}catch(ArgumentException){}}
 string dest=Path.Combine(dir,"Humanity Scattered.exe");
 if(File.Exists(dest))File.Replace("HS.next.exe",dest,Path.Combine(dir,"HS.previous.bak"));else File.Move("HS.next.exe",dest);
 if(!build)Process.Start(dest);
 return 0;}catch(Exception e){File.WriteAllText("Update-error.txt",e.ToString());if(!build)MessageBox.Show(e.Message,"HS update failed");return 1;}
 }
}
