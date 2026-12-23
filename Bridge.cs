using System;
using System.Diagnostics;
using System.IO;
public static class Bridge {
 public static void Open(int slot){
 string root=Path.GetFullPath("..");
 var p=new ProcessStartInfo(Path.Combine(root,"Launcher","Humanity Scattered.exe"),"--edit "+slot.ToString());
 p.WorkingDirectory=root;
 p.UseShellExecute=false;
 Process.Start(p);
 }
 public static int Applied(){
 string file=Path.Combine("..","Profile","refresh.hs");
 if(!File.Exists(file))return -1;
 string val=File.ReadAllText(file);File.Delete(file);
 int i;if(int.TryParse(val,out i)&&i>=0&&i<50)return i;return -1;
 }
 public static string Flag(int i){return "HS/flag"+i.ToString()+".png";}
 public static string Comms(int i){return "HS/comms"+i.ToString()+".png";}
 public static (float,float,float,float,float,float,float,float) Layout(float w,float h,string room,int id){
 float s=MathF.Min(w,h)*.96f;
 return (w,h,0f,0f,(w-s*2/3)*.5f,(h-s)*.5f,s*2/3,s);
 }
 public static byte[] LoadTiles(){
 string root=Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY")??Path.GetFullPath("../Profile");
 string file=Path.Combine(root,"TerritoryFlags.raw");
 return File.Exists(file)?File.ReadAllBytes(file):Array.Empty<byte>();
 }
 public static int[] Roster(Chronos.Simulation.ChronosPresentationSnapshot view,short viewer,bool observer){
 var result=new int[513];Array.Fill(result,-1);
 var state=view.State;
 for(short i=0;i<result.Length;i++){
 if(!state.Players.TryGetValue(i,out var p))continue;
 if(!observer&&i!=viewer&&!StrategicSensors.ContactKnown(state,viewer,i))continue;
 int k=p.FactionId;
 result[i]=k>=0&&k<50?k:k>=9000&&k<9003?50+k-9000:-1;
 }
 return result;
 }
 // Use ORION's actual border field, on the same background worker that
 // computes the edges. Connected islands get their own local coordinates.
 public static byte[] Paint(byte[] pixels,int n,short[] entries,int[] nations,byte[] tiles,ref int[] work){
 const int tex=256,stride=tex*tex*4+1;
 int[] heights=new int[n],stack=new int[n];
 int cells=n*n;
 if(n==0||tiles.Length!=53*stride)return Array.Empty<byte>();
 if(work==null||work.Length<cells)work=new int[cells];
 byte[] output=new byte[cells*4];
 int[] tile=new int[256];Array.Fill(tile,-1);
 for(int j=1;j<256;j++){
 int who=entries==null?j-1:entries[j];
 if(who>=0&&who<nations.Length)tile[j]=nations[who];
 }
 // Alpha doubles as a visited bit until each island has been shaded.
 for(int p=0;p<cells;p++){
 int pos=p*4,entry=pixels[pos],id=tile[entry];
 if(id<0||pixels[pos+3]<128||output[pos+3]!=0)continue;
 int l=p%n,r=l,t=p/n,b=t,count=1;
 work[0]=p;output[pos+3]=1;
 for(int q=0;q<count;q++){
 int at=work[q],x=at%n,y=at/n;
 l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
 for(int side=0;side<4;side++){
 if((side==0&&x==0)||(side==1&&x==n-1))continue;
 int a=at+(side==0?-1:side==1?1:side==2?-n:n);
 if((uint)a>=(uint)cells)continue;
 int k=a*4;
 if(output[k+3]!=0||pixels[k]!=entry||pixels[k+3]<128)continue;
 output[k+3]=1;work[count++]=a;
 }
 }
 int w=r-l+1,h=b-t+1;
 int baseIndex=id*stride,inset=Math.Min(127,(int)tiles[baseIndex]),artH=tex-2*inset;
 float ar=tex/(float)artH;
 // Largest aspect-preserving rectangle inside this connected component.
 // The histogram stack visits each cell a constant number of times.
 float bx=(l+r+1)*.5f,by=(t+b+1)*.5f,cx=bx,cy=by,scale=0,high=-1;
 Array.Clear(heights,l,w);
 for(int y=t;y<=b;y++){
 int top=0;
 for(int x=l;x<=r+1;x++){
 int pos2=(y*n+x)*4;
 int hh=x>r?0:(heights[x]=(output[pos2+3]==1&&pixels[pos2]==entry)?heights[x]+1:0);
 while(top>0&&heights[stack[top-1]]>hh){
 int available=heights[stack[--top]],left=top==0?l:stack[top-1]+1;
 float fit=MathF.Min(x-left,available*ar);
 float rx=Math.Clamp(bx,left+fit*.4999f,x-fit*.4999f),ry=Math.Clamp(by,y+1-available+fit*.4999f/ar,y+1-fit*.4999f/ar);
 float score=fit/(1+.86f*((rx-bx)*(rx-bx)+(ry-by)*(ry-by))/count);
 if(score>high){high=score;cx=rx;cy=ry;scale=fit;}
 }
 if(x<=r)stack[top++]=x;
 }
 }
 // Detect a corner-to-corner sash by sampling both ends and the center.
 // Continue the stripe at its original slope outside the inscribed flag.
 int row0=baseIndex+1+(inset+2)*tex*4,row1=baseIndex+1+(tex-inset-3)*tex*4;
 int mid=baseIndex+1+(128*tex+128)*4;
 int leftTop=BitConverter.ToInt32(tiles,row0+8),rightTop=BitConverter.ToInt32(tiles,row0+1012);
 int leftBottom=BitConverter.ToInt32(tiles,row1+8),rightBottom=BitConverter.ToInt32(tiles,row1+1012);
 int band=BitConverter.ToInt32(tiles,mid);
 int slope=0;
 if(artH>8&&tiles[mid+3]>240){
 if(leftTop!=band&&rightBottom!=band&&rightTop==band&&leftBottom==band)slope=-1;
 if(leftBottom!=band&&rightTop!=band&&leftTop==band&&rightBottom==band)slope=1;
 }
 float step=tex/MathF.Max(.5f,scale*.96f);
 for(int q=0;q<count;q++){
 int at=work[q],k=at*4;
 float xx=(at%n+.5f-cx)*step,yy=(at/n+.5f-cy)*step;
 if(slope!=0&&(MathF.Abs(xx)>127||MathF.Abs(yy)>artH*.5f-1)){
 float shift=Math.Clamp(yy-slope*xx/ar,1-artH*.5f,artH*.5f-2);
 xx=0;yy=shift;
 }
 int u=Math.Clamp((int)(tex*.5f+xx),1,tex-2);
 int v=Math.Clamp((int)(tex*.5f+yy),Math.Min(inset+1,127),Math.Max(tex-2-inset,128));
 int a=baseIndex+1+(v*tex+u)*4;
 output[k]=tiles[a];output[k+1]=tiles[a+1];output[k+2]=tiles[a+2];
 // Leave the actual boundary strokes and stars readable.
 float edge=MathF.Min(1,(pixels[k+3]-127)/18f);
 output[k+3]=(byte)Math.Max(2,(int)(tiles[a+3]*.38f*edge));
 }
 }
 return output;
 }
 public static void Project(System.Numerics.Vector2 center,System.Numerics.Vector2 size,int resolution,byte[] image,bool dirty){
 if(image==null||image.Length==0)return;
 Crayon.DebugRenderer.DrawWorldImage(new Crayon.Vector3(center.X,-center.Y,-.96f),new Crayon.Vector2(size.X,size.Y),(uint)resolution,(uint)resolution,dirty?new ReadOnlySpan<byte>(image):ReadOnlySpan<byte>.Empty,1u);
 }
 // Sample the exact world plane drawn by Project. The sectors texture, when
 // present, occupies the second half of each row. Never use the nearest star.
 public static bool Pointer(out Crayon.Vector2 p){
 p=default;
 return !Crayon.GameUI.IsPointerOverControl&&!Crayon.GameUI.IsPointerOverPanel&&Crayon.Input.TryGetViewportMousePosition(out p);
 }
 public static short At(Crayon.Vector2 hit,System.Numerics.Vector2 origin,System.Numerics.Vector2 size,int n,bool sectors,byte[] pixels,short[] owners){
 float x=(hit.X-origin.X)*n/size.X,y=(-hit.Y-origin.Y)*n/size.Y;
 if(!(x>=0&&y>=0&&x<n&&y<n))return -1;
 int k=((int)y*n*(sectors?2:1)+(int)x)*4;
 int slot=pixels[k];
 if(slot==0||pixels[k+3]<128)return -1;
 return owners==null?(short)(slot-1):owners[slot];
 }
 public static void HideTip(ref string shown){
 if(shown==null)return;
 Crayon.GameUI.SetVisible("galaxy_empire_0_galaxy_empire_name",false);shown=null;
 }
 public static void Tip(Core.Simulation.GameState state,short owner,short viewer,bool observer,Crayon.Vector2 p,Crayon.Vector4 view,ref string shown,ref float width){
 const string root="galaxy_empire_0_galaxy_empire_name",title="galaxy_empire_0_empire_name";
 if(owner<0||!state.Players.TryGetValue(owner,out var player)||(!observer&&owner!=viewer&&!StrategicSensors.ContactKnown(state,viewer,owner))||string.IsNullOrWhiteSpace(player.FactionName)){
 if(shown!=null)Crayon.GameUI.SetVisible(root,false);shown=null;return;
 }
 string name=player.FactionName;
 if(name!=shown){
 string s=name.Replace('\n',' ').Replace('\r',' ').Trim();
 float natural=Crayon.GameUI.MeasureTextWidth(s,"EmpireName");
 int font=20;
 float max=MathF.Min(520,view.Z-80);
 if(natural>max)font=Math.Max(14,(int)(20*max/natural));
 if(natural*font/20>max){
 int end=s.Length;
 while(end>1&&Crayon.GameUI.MeasureTextWidth(s.Substring(0,end)+"...","EmpireName")*font/20>max)end--;
 s=s.Substring(0,end)+"...";natural=Crayon.GameUI.MeasureTextWidth(s,"EmpireName");
 }
 width=MathF.Ceiling(natural*font/20)+24;
 Crayon.GameUI.SetText(title,s);
 Crayon.GameUI.SetTextFontSize(title,font);
 Crayon.GameUI.SetLocalRect(title,new Crayon.Vector2(12,MathF.Floor((32-font)*.5f)-1),new Crayon.Vector2(width-14,28));
 Crayon.GameUI.SetVisible(root,true);shown=name;
 }
 float x=p.X*view.Z+18,y=p.Y*view.W+19;
 if(x+width>view.Z-10)x=p.X*view.Z-width-14;
 if(y+32>view.W-58)y=p.Y*view.W-46;
 x=Math.Clamp(x,0,MathF.Max(0,view.Z-width));
 y=Math.Clamp(y,0,MathF.Max(0,view.W-32));
 Crayon.GameUI.SetViewportRect(root,new Crayon.Vector2(MathF.Round(x)/view.Z,MathF.Round(y)/view.W),new Crayon.Vector2(width/view.Z,32/view.W));
 }
 public static void Main(){}
}
