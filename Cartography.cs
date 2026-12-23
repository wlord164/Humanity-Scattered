using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
// One packed RGBA tile per human and crisis preset. Retain the original scale and record UI padding.
class Cartography {
 const int Edge=256;
 public static void Main(string[] args){
 string path=args[1]+".new";
 using(var output=File.Create(path)){
 for(int i=0;i<53;i++){
 int id=i<50?i:9000+i-50;
 using(var flag=new Bitmap(Path.Combine(args[0],"flag"+id+".png")))
 using(var tile=new Bitmap(Edge,Edge,PixelFormat.Format32bppArgb)){
 int first=0;
 while(first<flag.Height/2){
 bool clear=true;
 for(int x=0;x<flag.Width;x++)if(flag.GetPixel(x,first).A>=128){clear=false;break;}
 if(!clear)break;first++;
 }
 using(var g=Graphics.FromImage(tile)){
 g.InterpolationMode=InterpolationMode.HighQualityBicubic;
 g.PixelOffsetMode=PixelOffsetMode.HighQuality;
 g.DrawImage(flag,new Rectangle(0,0,Edge,Edge),0,0,flag.Width,flag.Height,GraphicsUnit.Pixel);
 int inset=first*Edge/flag.Height;
 output.WriteByte((byte)inset);
 }
 var data=tile.LockBits(new Rectangle(0,0,Edge,Edge),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
 var bytes=new byte[Edge*Edge*4];
 Marshal.Copy(data.Scan0,bytes,0,bytes.Length);tile.UnlockBits(data);
 for(int j=0;j<bytes.Length;j+=4){byte t=bytes[j];bytes[j]=bytes[j+2];bytes[j+2]=t;}
 output.Write(bytes,0,bytes.Length);
 }}
 }
 if(File.Exists(args[1]))File.Replace(path,args[1],null);else File.Move(path,args[1]);
 }
}
