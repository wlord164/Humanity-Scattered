using System;
public static partial class Deck {
 const int ChartWidth=960,ChartHeight=480,PinBase=4616,RoadBase=4658,FieldMint=0x91edab,
  FieldCoral=0xff8274,FieldBone=0xd0ded2,FieldGold=0xffc460,FieldInk=0x091415;
 static int Px(int[] map,int n)=>Math.Clamp(map[PinBase+3*n]%96*10+5,15,944);
 static int Py(int[] map,int n)=>Math.Clamp(map[PinBase+3*n]/96*10+5,15,464);
 static int MixInk(int a,int b,int t){
  int u=256-t;
  return (int)((((long)(a&0xff00ff)*u+(long)(b&0xff00ff)*t)>>8)&0xff00ff)|
    ((((a&0x00ff00)*u+(b&0x00ff00)*t)>>8)&0x00ff00);
 }
 static void Blot(byte[] pic,int x,int y,int rgb){
  if((uint)x>=ChartWidth||(uint)y>=ChartHeight)return;
  int pos=(y*ChartWidth+x)*4;pic[pos]=(byte)(rgb>>16);pic[pos+1]=(byte)(rgb>>8);pic[pos+2]=(byte)rgb;pic[pos+3]=255;
 }
 static void Disc(byte[] pic,int x,int y,int r,int c){
  for(int a=-r;a<=r;a++)for(int b=-r;b<=r;b++)if(a*a+b*b<=r*r)Blot(pic,x+a,y+b,c);
 }
 static int Allegiance(int side)=>side==1?FieldMint:side==2?FieldCoral:FieldBone;
 static int Province(int[] map,int index){
  int cell=map[8+index],h=cell&255;
  int baseTone=map[0] switch{0=>0x345245,1=>0x317064,2=>0x986540,3=>0x7899ac,7=>0x676b38,8=>0x235339,_=>0x493e43};
  int tone=MixInk(0x172624,baseTone,Math.Min(246,90+h*2/3));
  if((cell&256)!=0)tone=MixInk(0x0c1d30,0x265876,Math.Min(220,h*2));
  if((cell&32768)!=0)tone=MixInk(tone,0x95b7c7,144);
  if((cell&512)!=0)tone=MixInk(tone,0xbacea6,76);
  if((cell&8192)!=0)tone=MixInk(tone,0x0d382d,144);
  if((cell&1024)!=0)tone=MixInk(tone,0xbdb69e,107);
  if((cell&2048)!=0)tone=0x44899a;
  if((cell&4096)!=0)tone=MixInk(tone,0xce653b,80);
  return tone;
 }
 static void ChartNumber(byte[] pic,int value,int x,int y){
  // Three by five figures, in reading order.
  int glyph=value switch{0=>31599,1=>11415,2=>29671,3=>29647,4=>23497,5=>31183,6=>31215,7=>29257,8=>31727,_=>31695};
  for(int n=0;n<15;n++)if((glyph&(1<<(14-n)))!=0){
   int a=x+n%3*2,b=y+n/3*2;
   Blot(pic,a,b,FieldInk);Blot(pic,a+1,b,FieldInk);Blot(pic,a,b+1,FieldInk);Blot(pic,a+1,b+1,FieldInk);
  }
 }
 public static void PaintField(int[][] report,int selected,int slot,byte[] pic){
  var map=report[1];var towns=report[2];var units=report[3];var status=report[4];
  for(int index=0;index<4608;index++){
   int x=index%96*10,y=index/96*10,tone=Province(map,index);
   int first=int.MaxValue,second=int.MaxValue,side=-1,rival=-1;
   for(int n=0;n<14;n++){
    int dx=Px(map,n)-x-5,dy=Py(map,n)-y-5,dist=dx*dx+dy*dy;
    if(dist<first){second=first;rival=side;first=dist;side=towns[n*8];}
    else if(dist<second){second=dist;rival=towns[n*8];}
   }
   bool water=(map[index+8]&256)!=0;
   if(side>0&&!water)tone=MixInk(tone,Allegiance(side),side==2?60:18);
   bool contact=side>0&&rival>0&&side!=rival&&second-first<1700&&!water;
   int low=MixInk(tone,0x000a16,39),high=MixInk(tone,0xe4f4db,19);
   for(int v=0;v<10;v++)for(int u=0;u<10;u++){
    int c=contact&&(u+v)%5==0?FieldGold:
     (x+u)%80==0||(y+v)%80==0?high:
     (map[index+8]&4096)!=0&&(u+v)%7==0?0x965738:
     ((x+u)*31+(y+v)*17+index)%11==0||v==9?low:tone;
    Blot(pic,x+u,y+v,c);
   }
  }
  for(int j=0;j<map[4];j++){
   int off=RoadBase+5*j,a=map[off],b=map[off+1],x=Px(map,a),y=Py(map,a),dx=Px(map,b)-x,dy=Py(map,b)-y;
   int len=Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
   bool trail=map[off+2]==0;
   int ink=status[j]<0?FieldCoral:status[j]==2?FieldMint:status[j]==1?0xabb0a1:0x869295;
   for(int pass=0;pass<2;pass++)for(int k=0;k<=len;k++){
    if(trail&&k%8>=3||status[j]<0&&k%16>=9)continue;
    int xx=x+dx*k/len,yy=y+dy*k/len;
    Disc(pic,xx,yy,pass==0?(trail?1:2):(trail?0:1),pass==0?FieldInk:ink);
   }
   if(status[j]<0)for(int t=-5;t<=5;t++){
    Disc(pic,x+dx/2+t,y+dy/2+t,1,FieldCoral);Disc(pic,x+dx/2-t,y+dy/2+t,1,FieldCoral);
   }
  }
  for(int n=0;n<14;n++){
   int x=Px(map,n),y=Py(map,n),c=Allegiance(towns[n*8]);
   if(n==selected)Disc(pic,x,y,15,FieldGold);
   Disc(pic,x,y,12,FieldInk);Disc(pic,x,y,10,c);
   if(towns[n*8]==1)for(int t=-5;t<=5;t++)Disc(pic,x+t,y-13,1,c);
   if(towns[n*8]==2)for(int t=-5;t<=5;t++)Disc(pic,x+t,y-15+Math.Abs(t),1,c);
   if(n>=9)ChartNumber(pic,1,x-7,y-5);
   ChartNumber(pic,(n+1)%10,x+(n>=9?1:-3),y-5);
   if(n==2||n==4||n==11)for(int t=-6;t<=6;t++)Blot(pic,x+t,y+14,FieldGold);
  }
  for(int k=0;k<8;k++){
   int i=k*16;if(units[i]==0)continue;
   int n=units[i+1],next=units[i+2],elapsed=units[i+4],time=Math.Max(1,units[i+5]);
   int x=Px(map,n)+(Px(map,next)-Px(map,n))*elapsed/time,y=Py(map,n)+(Py(map,next)-Py(map,n))*elapsed/time;
   x=Math.Clamp(x+(k%4*10-15),6,953);y=Math.Clamp(y+(units[i]>0?-18:20),6,473);
   Disc(pic,x,y,6,k==slot?FieldGold:FieldInk);Disc(pic,x,y,5,FieldInk);
   int ink=units[i]>0?FieldMint:FieldCoral;
   for(int t=-3;t<=3;t++){Disc(pic,x+t,y,1,ink);if(units[i]>0)Disc(pic,x,y+t,1,ink);}
  }
 }
}
