using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using Core.Simulation;
using OrionPort;
using Crayon;
using V=Crayon.Vector2;
using P=Crayon.Vector3;
using Shot=OrionPort.OrbitalView.CombatShot;
public static class Deck{
 static readonly Dictionary<int,float[]> helm=new();
 static readonly Dictionary<int,int> sets=new();
 static readonly Dictionary<int,V> impulse=new();
 static readonly Dictionary<string,float[]> mounts=new();
 static float turn=1,hullFactor=1,starFactor=2,planetFactor=1.45f;
 public static float Sun(float n)=>n*starFactor;
 public static float WorldSize(float n)=>n*planetFactor;
 public static OrbitalView.OrbitalModel Miniature(OrbitalView.OrbitalModel model,int type,bool station){
  if(station||!model.Bounds.Valid)return model;
  float current=model.Bounds.Size.Z*model.Scale.Z;
  if(current<.0001f)return model;
  // Shared reference length for every mesh tier and every national shipset.
  float length=type switch{1=>.105f,2=>.095f,3=>.155f,4=>.245f,5=>.43f,6=>.082f,7=>.245f,14=>.17f,15=>.14f,16=>.18f,17=>.22f,_=>0};
  if(length<=0)return model;
  float ratio=hullFactor*length/current;
  return model with{Scale=model.Scale*ratio,Radius=model.Radius*ratio};
 }
 static Deck(){
  string dir=Path.Combine(Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY")??"../Profile","..");
  if(File.Exists(Path.Combine(dir,"Mounts.csv")))foreach(string line in File.ReadLines(Path.Combine(dir,"Mounts.csv"))){
   var p=line.Split(',');if(p.Length!=8||p[0].StartsWith("#"))continue;
   var a=new float[5];bool ok=true;
   for(int i=0;i<5;i++)if(!float.TryParse(p[i+3],NumberStyles.Float,CultureInfo.InvariantCulture,out a[i])||!float.IsFinite(a[i]))ok=false;
   if(ok)mounts[p[0]+"/"+p[1]+"/"+p[2]]=a;
  }
  if(File.Exists(Path.Combine(dir,"Flight.ini")))foreach(string line in File.ReadLines(Path.Combine(dir,"Flight.ini"))){
   var p=line.Split('=');if(p.Length!=2||!int.TryParse(p[1],out int n))continue;
   if(p[0]=="Turning")turn=Math.Clamp(n,30,200)/100f;
   if(p[0]=="ShipScale")hullFactor=Math.Clamp(n,10,450)/100f;
   if(p[0]=="StarScale")starFactor=Math.Clamp(n,80,250)/100f;
   if(p[0]=="PlanetScale")planetFactor=Math.Clamp(n,80,180)/100f;
  }
 }
 public static string Name(int k)=>k switch{1=>"WEDGE",2=>"COLUMN",3=>"SPREAD",4=>"SCREEN",5=>"ESCORT",6=>"WINGS",7=>"RESERVE",8=>"ECHELON",10=>"FREE FLIGHT",9=>"RING",_=>"LINE"};
 static float Wrap(float a)=>MathF.IEEERemainder(a,MathF.PI*2);
 static V Clip(V v,float max){float n=v.Length();return n>max?v*(max/n):v;}
 public static V Slot(V original,int index,GameState s,int id){
  var u=s.unitStore;int f=u.ReadFleetId(id);if(f<0)return original;
  var form=CombatFormations.Get(s,f);
  int role=FleetCombatGroups.RoleForUnit(s,id);
  bool split=CombatFlightMotion.TryRead(s,f,role,out var flight);
  bool active=split||CombatFlightMotion.TryRead(s,f,-1,out flight);
  var point=CampaignGame.OrbitalPosition(LocalSpace.Fleet(s.fleetStore,f));
  int g=s.UnitGeneration(id);int tick=s.GameTick;
  if(!helm.TryGetValue(id,out var h)||h[0]!=g||h[1]!=f||tick<h[2]){
   h=new float[16];helm[id]=h;h[0]=g;h[1]=f;h[2]=tick;h[3]=point.X;h[4]=point.Y;
   // Deploy transversely to the system radius. A new gun bearing can turn
   // a parked hull but must never carry its station around the flagship.
   h[14]=point.Length()>.1f?MathF.Atan2(-point.X,-point.Y):0;
  }
  h[7]=Math.Clamp((float)u.ReadCurrentHealth(id)/Math.Max(1,u.ReadMaxHealth(id)),0,1);
  h[8]=u.ReadSpeed(id);
  bool bearing=flight.AxisX!=0||flight.AxisY!=0;
  if(tick>h[2]||h[9]==0){
   float x=point.X-h[3],y=point.Y-h[4];
   if(!bearing&&x*x+y*y>.06f){
    float swing=Math.Clamp(tick-h[2],1,4)*.052f;
    h[14]+=Math.Clamp(Wrap(MathF.Atan2(x,y)-h[14]),-swing,swing);
   }
   if(bearing||x*x+y*y>.015f){
    float wanted=bearing?MathF.Atan2(-flight.AxisX,-flight.AxisY):MathF.Atan2(x,y);
    float cap=Math.Clamp(tick-h[2],1,6)*.068f;
    h[5]=h[5]+Math.Clamp(Wrap(wanted-h[5]),-cap,cap);h[9]=1;
   }
   h[2]=tick;h[3]=point.X;h[4]=point.Y;
  }
  h[6]=bearing?1:0;
  if(active&&form.Layout==10&&flight.Target.IsFleet&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&!s.CombatControl.Assemblies.ContainsKey(f)&&u.ReadType(id)>=2&&u.ReadType(id)<=5){
   h[13]=0;
   return split?default:CampaignGame.OrbitalPosition(LocalSpace.Unit(u,id))-point;
  }
  if(split||!active&&FleetCombatGroups.Active(s,f))index=index*3+role;
  float sign=(index%2==0?1:-1),n=(index+1)/2,side=sign*n;
  float gap=3.65f*CombatFormations.SpacingPercent(s,f)/100;
  int row=index/9;float line=(index%9+1)/2*sign;
  V slot;
  switch(form.Layout){
   case 1:slot=new V(side,-n*.8f);break;
   case 2:slot=new V(0,-side);break;
   case 3:slot=new V(line*1.45f,-row*1.5f);break;
   case 4:slot=new V(line,-row+(u.ReadType(id)==2?2.5f:0));break;
   case 5:slot=new V(MathF.Sin(index*2.399963f),MathF.Cos(index*2.399963f))*MathF.Sqrt(index)*.84f;break;
   case 6:slot=new V(sign*(2+n%4),-MathF.Floor(n/4));break;
   case 7:slot=new V(line,-row-(role==2?3:0));break;
   case 8:slot=new V(side,-side*.65f);break;
   case 9:int ring=index/10;float angle=(index%10*3%10)*.62831853f+ring*.3f;slot=new V(MathF.Sin(angle),MathF.Cos(angle))*(2+ring*1.3f);break;
   default:slot=new V(line,-row);break;
  }
  if(LogisticsSystem.IsFreighterType(u.ReadType(id)))slot=new V(line,-4-row);
  float si=MathF.Sin(h[14]),co=MathF.Cos(h[14]);
  V proposed=new V(co*slot.X+si*slot.Y,co*slot.Y-si*slot.X)*gap;
  if(h[13]>0){
   V current=new V(h[10],h[11]);
   float budget=Math.Max(0,tick-h[12])*Math.Clamp(h[8]*.24f,.5f,1.15f);
   proposed=current+Clip(proposed-current,budget);
  }
  h[10]=proposed.X;h[11]=proposed.Y;h[12]=tick;h[13]=1;
  return proposed;
 }
 // A newly visible ship may have changed formation since its previous sample.
 // An offset change is not an engine impulse.
 public static V ResumeVelocity(V observed,int unit){
  if(!helm.TryGetValue(unit,out var h))return Clip(observed,6);
  float limit=Math.Clamp(h[8]*4.1f,3,15);
  return observed.Length()>2*limit?default:Clip(observed,limit);
 }
 // The camera follows the smoothed position. Culling uses the next simulation
 // sample, which can put a fast ship outside a very close field of view.
 static int tracked=-1,epoch;
 public static int Follow(int index,OrbitalView view){
  tracked=-1;
  if(index>=0&&index<view._actors.Count&&view.FollowedMember.HasValue){
   var actor=view._actors[index];tracked=actor.Id;epoch=actor.UnitGeneration;
  }
  return index;
 }
 public static bool InFrame(bool near,in CampaignGame.OrbitalObject actor)=>
    near||tracked>=0&&!actor.Station&&actor.Id==tracked&&actor.UnitGeneration==epoch;
 public static float CameraResponse(float original,OrbitalView view)=>
    view._height<10&&view.FollowedMember.HasValue?original*3:original;
 public static void Step(ref OrbitalShipFlight b,V goal,V anchor,V face,float cruise,float correction,float spacing,float bank,float weight,in OrbitalShipFlight.Timing timing,bool changed){
  if(!b.Ready){b.Snap(goal,anchor,0);return;}
  float dt=timing.Elapsed;if(dt<=0)return;
  float mass=Math.Max(1,b._mass);
  bool known=helm.TryGetValue(b._unit,out var h)&&h[1]==b._fleet;
  float power=known?(.6f+.4f*h[7])*Math.Clamp(.82f+h[8]*.025f,.85f,1.25f):1;
  V old=b.Velocity,delta=goal-b._goal;
  float limit=known?Math.Max(4,h[8]*5.5f):Math.Max(6,cruise*1.35f);
  // Track the translation of the actual station, including echelons changing
  // course. Do not steer a moving hull at its gun target.
  V sampled=changed?default:Clip(delta*(1/dt),limit);
  b._anchorVelocity+=(sampled-b._anchorVelocity)*(1-MathF.Exp(-dt*6));
  b._anchor=anchor;b._goal=goal;
  // Don't let a brief braking trough swing the bow back towards a gun target.
  if(known)h[15]=old.Length()<.32f&&b._anchorVelocity.Length()<.36f&&(goal-b.Position).Length()<.42f?h[15]+dt:0;
  float rate=(b._hull==2?1.72f:b._hull==3?1.15f:b._hull==4?.67f:.83f)*power*turn;
  float angularAccel=rate*(b._hull==2?3.1f:2.05f);
  float drive=Math.Max(3.2f,limit*1.48f*power/mass);
  float bankMax=b._hull==2?28:b._hull==3?17:9;
  int steps=Math.Clamp((int)MathF.Ceiling(dt*60),1,120);float step=dt/steps;
  for(int i=0;i<steps;i++){
   V error=goal-b.Position;
   float dist=error.Length(),speed=b.Velocity.Length();
   float correctionLimit=MathF.Sqrt(.90f*drive*dist);
   V request=Clip(b._anchorVelocity+Clip(error*(2.55f/MathF.Sqrt(mass)),correctionLimit),limit);
   float wanted=b.Yaw;
   bool hasCourse=request.Length()>1.15f&&(dist>1.25f||b._anchorVelocity.Length()>1.6f);
   if(hasCourse){
    // Follow through a turn. Give actual travel more influence than a brief
    // sideways correction. Brake before swinging round to a reversed order.
    var vector=request;
    if(speed>.8f){
     float alignment=V.Dot(request,b.Velocity)/(speed*request.Length());
     if(alignment<-.72f&&speed>2.4f)vector=b.Velocity;
     else if(alignment>-.72f)vector=request*.65f+b.Velocity*.35f;
    }
    wanted=MathF.Atan2(vector.X,vector.Y);
   }
   else if(speed>.72f)wanted=MathF.Atan2(b.Velocity.X,b.Velocity.Y);
   else if(known&&h[15]>.8f&&h[6]>0&&h[9]>0)wanted=h[5];
   float angle=Wrap(wanted-b.Yaw);
   if(MathF.Abs(angle)>3.05f&&MathF.Abs(b.AngularVelocity)>.12f)angle=MathF.CopySign(MathF.Abs(angle),b.AngularVelocity);
   float w=Math.Clamp(angle*2.9f,-rate,rate);
   float stopping=MathF.Sqrt(1.62f*angularAccel*MathF.Abs(angle));w=Math.Clamp(w,-stopping,stopping);
   if(Math.Abs(angle)<.016f)w=0;
   b.AngularVelocity+=Math.Clamp(w-b.AngularVelocity,-angularAccel*step,angularAccel*step);
   b.Yaw=Wrap(b.Yaw+b.AngularVelocity*step);
   V bow=new V(MathF.Sin(b.Yaw),MathF.Cos(b.Yaw));
   V right=new V(bow.Y,-bow.X);
   float facing=hasCourse?Math.Max(0,V.Dot(bow,request)/request.Length()):1;
   // Thrust increases as the drive comes to bear. Counter-thrust is always
   // available for braking. Allow a capped catch-up after a delayed snapshot.
   float catchup=Math.Clamp((dist-1.5f)/(limit*1.1f),0,1);
   float gate=hasCourse?Math.Max(facing*facing,catchup):1;
   if(hasCourse&&V.Dot(b.Velocity,request)<0&&speed>2.4f&&facing<.20f)gate=0;
   V target=request*(.065f+.935f*gate);
   V change=Clip((target-b.Velocity)*6.4f,drive*(1+catchup*.6f));
   V after=b.Velocity+change*step;
   b.Position+=(after+b.Velocity)*(.5f*step);b.Velocity=after;
   float lateral=V.Dot(change,right)/drive;
   float roll=-bankMax*Math.Clamp(.84f*b.AngularVelocity/rate+.42f*lateral,-1,1)*Math.Clamp((speed+target.Length()*.45f)/2.1f,0,1);
   b.BankDegrees+=(roll-b.BankDegrees)*(1-MathF.Exp(-step*5/mass));
   if(Math.Abs(b.BankDegrees)<.035f&&Math.Abs(roll)<.01f)b.BankDegrees=0;
  }
  if(b._anchorVelocity.Length()<.045f&&(goal-b.Position).Length()<.045f&&b.Velocity.Length()<.14f){b.Position=goal;b.Velocity=default;}
  V burn=(b.Velocity-old)*(1/dt);
  V forward=new V(MathF.Sin(b.Yaw),MathF.Cos(b.Yaw));
  float strength=V.Dot(forward,burn);
  b.Thrust+=(Math.Clamp(strength*.18f,0,1)-b.Thrust)*(1-MathF.Exp(-dt*7));
  impulse.TryGetValue(b._unit,out var last);impulse[b._unit]=last+(Clip(burn,8)-last)*(1-MathF.Exp(-dt*6));
 }
 public static float Jets(float value,OrbitalView view,OrbitalView.ActorKey k){
  if(!view._shipMotion.TryGetValue((k.Id,k.Generation),out var m))return value;
  var f=m._flight;
  if(impulse.TryGetValue(k.Id,out var a)&&a.Length()>.6f&&view._renderedHulls.TryGetValue(k,out var hull)){
   P push=new P(a.X,a.Y,0).Normalized(),forward=hull.Rotation*new P(0,0,1);
   if(P.Dot(push,forward)<.67f){
    float size=hull.Bounds.Size.Z*hull.Scale.Z;
    P head=hull.Position+hull.Rotation*(hull.Bounds.Center*hull.Scale)-push*(size*(P.Dot(push,forward)<-.7f?.46f:.19f));
    view.Light(head,head-push*(size*.15f),size*.035f,new P(.95f,.55f,.27f),Math.Min(.7f,a.Length()*.12f));
   }
  }
  return value*(.065f+.935f*f.Thrust);
 }
 static float[] Table(OrbitalView.ActorKey key,int slot){
  string tail="/"+key.Type+"/"+(slot%8);
  if(sets.TryGetValue(key.Id,out int set)&&mounts.TryGetValue(set+tail,out var row))return row;
  mounts.TryGetValue("*"+tail,out var fallback);return fallback;
 }
 public static void Models(OrbitalView v){
  for(int i=0;i<v._visibleActors.Count;i++){var a=v._visibleActors[i];if(!a.Station)sets[a.Id]=a.Shipset;}
 }
 public static int Arc(int requested,OrbitalView view,OrbitalView.ActorKey key,P aim){
  if(!view._renderedHulls.TryGetValue(key,out var h))return requested;
  P ray=aim-h.Position;
  if(ray.Length()<.001f)return requested;
  ray=ray.Normalized();
  P forward=h.Rotation*new P(0,0,1),right=h.Rotation*new P(1,0,0);
  float cos=P.Dot(ray,forward),lateral=P.Dot(ray,right);
  int chosen=requested;float best=float.MinValue;
  for(int i=0;i<8;i++){
   var mount=Table(key,i);if(mount==null)continue;
   float bearing=mount[2]<0?-cos:cos;
   if(bearing<MathF.Cos(Math.Clamp(mount[3],0,180)*.017453293f))continue;
   float score=lateral*mount[0]+cos*mount[2]+(requested==i?.28f:0);
   if(score>best){best=score;chosen=i;}
  }
  return chosen;
 }
 public static bool Mount(OrbitalView v,OrbitalView.ActorKey key,int slot,out P position){
  position=default;
  if(!v._renderedHulls.TryGetValue(key,out var h)||!h.Bounds.Valid)return false;
  var row=Table(key,slot);
  P socket=row==null?h.Bounds.Muzzle(slot):h.Bounds.Center+h.Bounds.Size*new P(row[0],row[1],row[2]);
  position=h.Position+h.Rotation*(socket*h.Scale);return true;
 }
 public static P Straight(P a,P b,uint seed)=>default;
 public static P Guide(P end,OrbitalView v,Shot s,float dt){
  if(s.Missed)return s.End;
  if(s.Category==0&&!s.Blob){
   if(s.Age>0)return s.End;
   if(v._shipMotion.TryGetValue((s.Target.Id,s.Target.Generation),out var m)){
    V lead=Clip(m._flight.Velocity*s.Lifetime,(s.End-s.Start).Length()*.22f);
    return s.End+new P(lead.X,lead.Y,0);
   }
   return s.End;
  }
  bool beam=s.Category==1&&!s.Blob;
  if(!beam&&s.Age<s.Lifetime*.18f)return s.End;
  var row=Table(s.Source,s.Slot);
  float rate=(beam?(row==null?78:row[4]):32)*.017453293f;
  P before=s.End-s.Start,after=end-s.Start;
  float n=before.Length(),l=after.Length();
  if(n<.001f||l<.001f)return end;
  float angle=MathF.Acos(Math.Clamp(P.Dot(before,after)/(n*l),-1,1));
  float fraction=angle<.0001f?1:Math.Clamp(rate*dt/angle,0,1);
  return s.End+(end-s.End)*fraction;
 }
 public static P Surface(P impact,Shot s,P start,P end){
  if(s.Category!=0||s.Blob||s.Intercepted)return impact;
  P ray=end-start;float len=ray.Length();
  return len<.001f?end:start+ray*Math.Clamp(P.Dot(impact-start,ray)/(len*len),0,1);
 }
 public static P Boost(P a,P b,float t)=>a+(b-a)*(t*(.44f+.56f*t));
 public static string Contact(CampaignGame game,FleetIntel intel){
  if(intel.Owner==game.Slot)return "YOUR FORCE";
  int age=Math.Max(0,(game.TerritorySnapshot?.State.GameTick??intel.SeenAt)-intel.SeenAt);
  return age==0?"CURRENT CONTACT":(age<=50?"ESTIMATE / ":"STALE / ")+age+" TICKS OLD";
 }
 static P drift;
 public static void Inherit(OrbitalView v,OrbitalView.ActorKey k){
  drift=default;
  if(v._shipMotion.TryGetValue((k.Id,k.Generation),out var motion)){
   var velocity=motion._flight.Velocity;drift=new P(velocity.X,velocity.Y,0);
  }
 }
 public static OrbitalView.BlastDebris Fragment(OrbitalView.BlastDebris particle)=>particle with{Velocity=particle.Velocity+drift};
 public static V Quiet(V change,float cap)=>change.Length()<.0005f?default:Clip(change,cap);
}
