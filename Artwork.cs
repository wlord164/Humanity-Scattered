// Original line work, generated at build time. Compiled with the Windows framework compiler.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
class Artwork {
 static string dir;
 static Graphics g;
 static Bitmap b;
 static Color mint=Color.FromArgb(158,220,152), cyan=Color.FromArgb(166,178,154), gold=Color.FromArgb(248,188,99), dim=Color.FromArgb(66,80,62);
 static void Canvas(int w,int h){b=new Bitmap(w*2,h*2);g=Graphics.FromImage(b);g.ScaleTransform(2,2);g.SmoothingMode=SmoothingMode.AntiAlias;}
 static void Store(string file){g.Dispose();b.Save(Path.Combine(dir,file+".png"),ImageFormat.Png);b.Dispose();}
 static void Line(Color c,float w,params int[] p){using(var pen=new Pen(c,w)){for(int i=2;i<p.Length;i+=2)g.DrawLine(pen,p[i-2],p[i-1],p[i],p[i+1]);}}
 static void Box(Color c,int x,int y,int w,int h){using(var br=new SolidBrush(c))g.FillRectangle(br,x,y,w,h);}
 static void Orbit(Color c,int x,int y,int r){using(var p=new Pen(c,1))g.DrawEllipse(p,x-r,y-r,2*r,2*r);}
 static void Vessel(){
 for(int k=0;k<2;k++){
 var save=g.Save();g.ScaleTransform(1,k==0?1:-1);
 Line(mint,1, -93,0,-93,7,-78,7,-76,12,-65,12,-62,18,-34,18,-30,14,-8,14,4,9,51,9,64,6,79,6,91,2,91,0);
 Line(cyan,1,-67,13,-74,26,-54,26,-50,23,-40,23,-35,18);
 Line(mint,1,-68,17,-92,17,-92,21,-79,21,-79,24,-70,24);
 for(int i=0;i<6;i++){Box(cyan,-88+3*i,1,2,5);Box(dim,-60+i*4,11,2,5);}
 for(int i=0;i<3;i++) {int x=-26+10*i;Line(cyan,1,x,4,x,11,x+7,11,x+7,4,x,4);}
 Line(cyan,1,-70,2,-60,8,-34,8,-34,3,48,3,65,1);
 Line(mint,1,10,6,40,6,51,3);Line(cyan,1,47,9,53,13,64,13,64,11,83,11);
 Line(cyan,1,-14,14,-11,23,-8,23,-5,14);Line(dim,1,68,4,76,4,80,2);
 for(int i=0;i<4;i++)Box(gold,-108+i*4,3,2,2);
 g.Restore(save);
 }
 Line(mint,1,-93,0,103,0);Orbit(gold,-49,0,6);Orbit(cyan,-49,0,9);
 }
 static void Plate(){
 Canvas(260,92);g.Clear(Color.FromArgb(9,12,9));
 for(int x=0;x<260;x+=13)Line(Color.FromArgb(34,cyan),.5f,x,0,x,92);
 for(int y=0;y<92;y+=13)Line(Color.FromArgb(34,cyan),.5f,0,y,260,y);
 for(int x=0;x<260;x+=2)Box(dim,x,86,1,x%10==0?4:1);
 Line(cyan,1,14,13,40,13,50,23);Line(cyan,1,163,38,188,13,241,13);
 Box(gold,14,10,5,5);Box(gold,237,10,5,5);g.TranslateTransform(133,48);Vessel();Store("hull");
 }
 static void Survey(){
 Canvas(692,227);g.Clear(Color.FromArgb(242,4,6,5));var rng=new Random(211);
 for(int i=0;i<500;i++)Box(i%7==0?cyan:dim,rng.Next(690),rng.Next(227),1,1);
 for(int x=22;x<692;x+=36)for(int y=23;y<227;y+=36){Box(dim,x-2,y,5,1);Box(dim,x,y-2,1,5);}
 for(int i=0;i<4;i++)Orbit(dim,475,116,45+i*52);
 for(int i=-60;i<60;i+=2){int w=(int)Math.Sqrt(3600-i*i);Line(Color.FromArgb(32,54,39),1,475-w,116+i,475+w,116+i);int a=(int)(Math.Sin(i*.035)*w*.45);Line(Color.FromArgb(108,148,110),1,475-w,116+i,475+a,116+i);}
 Orbit(mint,475,116,61);Orbit(dim,475,116,68);
 Line(cyan,1,28,151,141,151,223,69,318,69,356,107,393,107);Line(gold,1,366,117,389,117);
 foreach(Point p in new[]{new Point(141,151),new Point(223,69),new Point(318,69),new Point(393,107),new Point(569,141)}){
 Orbit(mint,p.X,p.Y,6);Box(gold,p.X-2,p.Y-2,5,5);}
 Line(cyan,1,523,69,556,36,649,36);Line(cyan,1,569,141,603,175,660,175);
 for(int i=0;i<8;i++)Box(i==2?gold:dim,583+i*8,43,5,8);
 for(int i=0;i<70;i++)Box(i%10==0?mint:dim,10+9*i,210,1,i%10==0?9:4);
 var saved=g.Save();g.TranslateTransform(241,131);g.ScaleTransform(.76f,.76f);Vessel();g.Restore(saved);
 for(int i=0;i<227;i+=4)Box(Color.FromArgb(25,0,0,0),0,i,692,1);
 Store("survey");
 }
 static void Icons(){
 string[] keys={"map-layers","sectors","supply","operations","system-view","galaxy-view","frame-system","commerce","galactic-market","expansion","fleet-compositor","contacts","ship-designer","research","empire","command-guide","logistics","planetary-gun","war"};
 string[] icons={
 "2 8 12 3 22 8 12 13 2 8|2 12 12 17 22 12|2 16 12 21 22 16",
 "3 6 12 2 21 6 21 18 12 22 3 18 3 6 12 11 21 6|12 11 12 22",
 "2 8 7 3 17 3 22 8 22 20 2 20 2 8 22 8|12 3 12 14|9 11 12 14 15 11",
 "2 12 8 12|16 12 22 12|12 2 12 8|12 16 12 22|5 9 5 5 9 5|15 19 19 19 19 15",
 "2 14 9 9 16 8 22 10 16 15 9 16 2 14|10 5 14 5|10 19 14 19",
 "3 14 5 8 10 4 16 4 20 9 19 14 14 17 10 15 10 11 14 9|5 18 10 21 17 20 21 16",
 "2 9 2 2 9 2|15 2 22 2 22 9|22 15 22 22 15 22|9 22 2 22 2 15|7 12 17 12|12 7 12 17",
 "2 7 21 7 16 2|21 17 3 17 8 22",
 "2 19 22 19|4 16 4 10|10 16 10 7|16 16 16 4|22 16 22 2",
 "3 21 21 3 21 13|21 3 11 3|3 6 3 13|11 21 18 21",
 "7 13 12 3 17 13 12 10 7 13|2 21 6 14 10 21 6 19 2 21|14 21 18 14 22 21 18 19 14 21",
 "3 20 3 15 7 12 12 12 16 15 16 20 3 20|6 4 12 4 12 9 6 9 6 4|16 6 20 6 20 11|18 14 22 16 22 20",
 "3 16 12 2 21 16 17 15 17 21 12 18 7 21 7 15 3 16|12 8 12 15",
 "8 3 16 3|10 3 10 10 3 20 21 20 14 10 14 3|7 15 17 15",
 "3 22 3 3 12 3 15 6 21 6 21 16 15 16 12 13 3 13",
 "12 6 3 3 3 18 12 21 21 18 21 3 12 6 12 21",
 "3 6 10 6 13 10 21 10 21 18 3 18 3 6|6 18 6 21|18 18 18 21",
 "3 20 21 20|6 18 8 13 14 13 18 18|11 12 18 3 21 6 15 14",
 "3 3 9 6 21 21|21 3 15 6 3 21|3 15 9 21|15 21 21 15"};
 for(int i=0;i<keys.Length;i++){Canvas(24,24);foreach(string path in icons[i].Split('|'))Line(Color.White,2,Array.ConvertAll(path.Split(' '),int.Parse));Store(keys[i]);}
 }
 public static void Main(string[] args){dir=args[0];Directory.CreateDirectory(dir);Plate();Survey();Icons();}
}
