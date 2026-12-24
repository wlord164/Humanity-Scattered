using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Collections.Generic;
using System.Globalization;
using Core.Simulation;
using OrionPort;
using Crayon;
using V=Crayon.Vector2;
using P=Crayon.Vector3;
using Shot=OrionPort.OrbitalView.CombatShot;
public static partial class Deck{
 // The loader has already checked the path, file handle and 64 MiB limit.
 // Map that same open file read-only. The native decoder consumes the span
 // synchronously. The pointer is valid only while the view handle is held.
 internal static unsafe StaticMesh.RuntimeGlbData StreamHull(FileStream input,int size,OrbitalView.ModelKey model,ulong limit,System.Threading.CancellationToken stop){
  if(size<=0||size>67108864||input.Length!=size)throw new IOException("Model length changed.");
  if(stop.IsCancellationRequested)return null;
  using var mapping=MemoryMappedFile.CreateFromFile(input,null,0,MemoryMappedFileAccess.Read,HandleInheritability.None,true);
  using var view=mapping.CreateViewAccessor(0,size,MemoryMappedFileAccess.Read);
  var handle=view.SafeMemoryMappedViewHandle;
  byte* first=null;
  handle.AcquirePointer(ref first);
  try{
   if(stop.IsCancellationRequested)return null;
   var data=new ReadOnlySpan<byte>(first+view.PointerOffset,size);
   return StaticMesh.DecodeRuntimeGlb(data,model.Lod,model.AuthoredUv?1:10,
    model.TextureSize,model.OriginalTransforms,limit,model.SharedMaterial!=null,model.GenerateMissingLod);
  }finally{handle.ReleasePointer();}
 }
 static readonly Dictionary<int,float[]> helm=new();
 static readonly Dictionary<int,int> sets=new();
 static readonly Dictionary<int,V> impulse=new();
 static readonly Dictionary<(int,int,int),float[]> mounts=new();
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
 // Compile the cold first-salvo paths while the campaign is loading.
 // This only prepares code. It never reads game state or creates native assets.
 static void PrepareCombat(object unused){
  const System.Reflection.BindingFlags all=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
  try{
   foreach(var t in new[]{typeof(Deck),typeof(OrbitalView),typeof(GroundInvasionPanel),typeof(GameState).Assembly.GetType("Navy",true)})
    foreach(var m in t.GetMethods(all|System.Reflection.BindingFlags.DeclaredOnly)){
     if(t==typeof(GroundInvasionPanel)||m.Name=="ReliefPanel"||
        m.Name is "SurveyWorld" or "FieldReport" or "Province" or "ChartNumber" or "GroundName" or "FieldControls" or "ShowDesk" or "RenderDesk" or "PaintField" or "GroundLabels" or "ReportedForces" or
        "Prime" or "Dispatch" or "Guide" or "Consequence" or "Mount" or "Arc" or "Surface" or
        "EmitBeams" or "ContinueBeam" or "SpawnCombatRound" or "DrawCombatShots" or "ReadCombatEvents" or "AddImpact" or "SpawnDestruction" or
        "TryWeaponPosition" or "TryCombatActor" or "AddMuzzle" or "DrawOrbitalCombat" or "Highlights" or "UpdateActorPresentation")
      System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
    }
  }catch(NotSupportedException){} // Runtimes without pre-JIT use normal first calls.
 }
 static Deck(){
  System.Threading.ThreadPool.QueueUserWorkItem(new System.Threading.WaitCallback(PrepareCombat));
  string dir=Path.Combine(Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY")??"../Profile","..");
  if(File.Exists(Path.Combine(dir,"Mounts.csv")))foreach(string line in File.ReadLines(Path.Combine(dir,"Mounts.csv"))){
   var p=line.Split(',');if(p.Length!=8||p[0].StartsWith("#"))continue;
   var a=new float[5];bool ok=true;
   for(int i=0;i<5;i++)if(!float.TryParse(p[i+3],NumberStyles.Float,CultureInfo.InvariantCulture,out a[i])||!float.IsFinite(a[i]))ok=false;
   int group=-1;
   if(ok&&(p[0]=="*"||int.TryParse(p[0],out group))&&int.TryParse(p[1],out int hull)&&int.TryParse(p[2],out int point))
    mounts[(group,hull,point)]=a;
  }
  if(File.Exists(Path.Combine(dir,"Flight.ini")))foreach(string line in File.ReadLines(Path.Combine(dir,"Flight.ini"))){
   var p=line.Split('=');if(p.Length!=2||!int.TryParse(p[1],out int n))continue;
   if(p[0]=="Cohesion")cohesion=Math.Clamp(n,0,2);
   if(p[0]=="Turning")turn=Math.Clamp(n,30,200)/100f;
   if(p[0]=="ShipScale")hullFactor=Math.Clamp(n,10,450)/100f;
   if(p[0]=="StarScale")starFactor=Math.Clamp(n,80,250)/100f;
   if(p[0]=="PlanetScale")planetFactor=Math.Clamp(n,80,180)/100f;
  }
 }
 public static string Name(int k)=>k switch{1=>"WEDGE",2=>"COLUMN",3=>"SPREAD",4=>"SCREEN",5=>"ESCORT",6=>"WINGS",7=>"RESERVE",8=>"ECHELON",10=>"FREE FLIGHT",9=>"RING",_=>"LINE"};
 static int cohesion;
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
   impulse.Remove(id);alerts.Remove(id);struck.Remove(id);offline.Remove(id);
   h=new float[23];h[18]=(float)StandbyHeading(s,f);helm[id]=h;h[0]=g;h[1]=f;h[2]=tick;h[3]=point.X;h[4]=point.Y;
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
  if(active&&(form.Layout==10||cohesion!=0)&&flight.Target.IsFleet&&FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&!s.CombatControl.Assemblies.ContainsKey(f)&&u.ReadType(id)>=2&&u.ReadType(id)<=5){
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
 // The visibility-filtered motion snapshot may commit a transfer before
 // the contact roster. Only bridge an actual fleet change for the same
 // live ship in this system. Keep the roster's contact key until its own
 // refresh so selection and contact groups are never merged by a draw.
 public static bool TransferPose(bool valid,Chronos.Simulation.ChronosMotionSnapshot frame,
   CampaignGame.OrbitalObject source,ref CampaignGame.OrbitalObject actor,ref int fleet){
  if(valid||frame==null||source.Station||source.Type<2||source.Type>5||source.FleetId<0||
     !frame.TryUnit(source.Id,out var pose)||pose.Generation!=source.UnitGeneration||
     pose.Owner!=source.Owner||pose.Type!=source.Type||pose.Fleet<0||pose.Fleet==source.FleetId||
     !frame.TryFleet(pose.Fleet,out var group)||group.Generation!=pose.FleetGeneration)return valid;
  fleet=pose.Fleet;
  actor=source with {Position=CampaignGame.OrbitalPosition(pose.Position),FormationOffset=default};
  return true;
 }
 public static void UnitPose(Chronos.Simulation.ChronosMotionSnapshot frame,ref CampaignGame.OrbitalObject actor){
  // A free pilot has an individual track. Reconstructing it from a fleet
  // track plus an older slot offset inserts a jump when the slot refreshes.
  if(!helm.TryGetValue(actor.Id,out var h)||h[0]!=actor.UnitGeneration||h[1]!=actor.FleetId)return;
  h[16]=h[17]=0;
  if(!frame.TryUnit(actor.Id,out var pose)||pose.Generation!=actor.UnitGeneration)return;
  if(pose.HsDamage!=0){
   alerts[actor.Id]=pose.HsDamage;struck[actor.Id]=pose.HsHit;offline[actor.Id]=pose.HsSlot;
  }else if(alerts.Remove(actor.Id)){struck.Remove(actor.Id);offline.Remove(actor.Id);}
  // A disengaged hull has an individual retreat track. Do not add a
  // formation slot to the position of the new withdrawal fleet.
  if(h[13]!=0&&pose.HsBearing==0&&!actor.Withdrawing)return;
  h[16]=pose.HsBearing;h[17]=pose.HsPower/1000f;
  h[19]=pose.HsVX*(20f/65536);h[20]=pose.HsVY*(20f/65536);
  actor=actor with {Position=CampaignGame.OrbitalPosition(pose.Position),FormationOffset=default};
 }
 public static float Parked(float heading,int unit,OrbitalView.ShipMotion m){
  if(!helm.TryGetValue(unit,out var h)||m.Seen!=0&&h[16]<=0)return heading;
  float angle=h[16]>0?(h[16]-1)*.00001f-MathF.PI:h[18];
  return Wrap(MathF.PI*.5f+angle);
 }
 // Restart occurs on first presentation or after a cold visibility gap.
 // Launch assumes a forward-only vehicle. Rebind the epoch attitude before
 // presenting this frame, preserving the independent direction of drift.
 public static void ResumeBow(int unit,OrbitalView.ShipMotion m){
  if(!helm.TryGetValue(unit,out var h)||h[1]!=m._fleet||h[16]<=0)return;
  m._flight.Yaw=Wrap(1.5f*MathF.PI-(h[16]-1)*.00001f);
  m._flight.AngularVelocity=0;
  m._flight.Velocity=new V(h[19],h[20]);h[21]=h[19];h[22]=h[20];m._flight.Thrust=0;
 }
 public static V ResumeVelocity(V observed,int unit,OrbitalView.ShipMotion m){
  impulse.Remove(unit);
  if(m.Seen>0&&!m._hasInterval&&m._flight.Ready&&m._flight.Velocity.Length()<.001f)return default;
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
 // Continue the same display flight across brief gaps in mesh visibility.
 // Seen remains the true last presentation frame. Tracked is updated by
 // the native unseen pass. No extra simulation or weapon update occurs.
 const int WarmFrames=48;
 public static void HiddenFlight(OrbitalView.ShipMotion motion,V sample,int tick,int fleet,
    OrbitalView view,in CampaignGame.OrbitalObject actor,OrbitalView.MotionStep step,float tickSeconds){
  if(motion.Seen>0&&view._seenFrame-motion.Seen<=WarmFrames&&motion._flight.Ready&&
     !motion._resume&&tick>=motion._tick){
   motion.Update(sample,actor.FormationOffset,actor.Id,tick,fleet,actor.Type,step,tickSeconds);
   return;
  }
  motion.Track(sample,tick,fleet);
  motion.Resume();
 }
 // Native roster refresh can lag the motion snapshot for a few frames.
 // Keep only the existing motion alive, never an actor, pick or target.
 public static void HoldTransfers(OrbitalView view){
  foreach(var entry in view._shipMotion){
   var m=entry.Value;
   if(m.Seen>0&&m.Seen!=view._seenFrame&&m.Tracked!=view._seenFrame&&
      view._seenFrame-m.Seen<=WarmFrames&&m._flight.Ready&&!m._resume)
    m.Tracked=view._seenFrame;
  }
 }
 public static void Reenter(OrbitalView.ShipMotion motion,OrbitalView view){
  // Only a continuous series of successful hidden updates can bypass Restart.
  if(motion.Seen>0&&motion.Tracked==view._seenFrame-1&&!motion._resume&&
     view._seenFrame-motion.Seen<=WarmFrames+1)return;
  // A ship changing fleet can be absent until the actor roster refreshes.
  // The motion instance is keyed by (unit, generation). For a short local
  // transfer, let native Update rebase its interpolation without snapping
  // the flight to the new formation or discarding its velocity and yaw.
  if(motion.Seen>0&&view._seenFrame-motion.Seen<=WarmFrames&&motion._flight.Ready&&
    helm.TryGetValue(motion._flight._unit,out var latest)&&latest[1]!=motion._fleet){
   motion._resume=false;return;
  }
  motion.Resume();
 }
 public static float CameraResponse(float original,OrbitalView view)=>
    view._height<10&&view.FollowedMember.HasValue?original*1.45f:original;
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
  b._anchorVelocity+=(sampled-b._anchorVelocity)*(1-MathF.Exp(-dt*4.8f));
  b._anchor=anchor;b._goal=goal;
  // Don't let a brief braking trough swing the bow back towards a gun target.
  if(known)h[15]=old.Length()<.32f&&b._anchorVelocity.Length()<.36f&&(goal-b.Position).Length()<.42f?h[15]+dt:0;
  float rate=(b._hull==2?1.55f:b._hull==3?1.13f:b._hull==4?.69f:.83f)*power*turn;
  if(known&&h[6]>0){rate*=.74f;limit*=.58f;}
  bool piloted=known&&h[16]>0;
  if(piloted)rate=(b._hull==2?1.48f:b._hull==3?1.02f:b._hull==4?.54f:.43f)*turn*(.6f+.4f*h[7]);
  else if(b._hull>=4&&b._hull<=5)rate*=.75f;
  float angularAccel=rate*(b._hull==2?4.3f:3.35f);
  float drive=Math.Max(3.2f,limit*1.56f*power/mass);
  float bankMax=b._hull==2?28:b._hull==3?17:9;
  impulse.TryGetValue(b._unit,out var thrust);
  if(changed)thrust=default;
  int steps=Math.Clamp((int)MathF.Ceiling(dt*60),1,120);float step=dt/steps;
  for(int i=0;i<steps;i++){
   V error=goal-b.Position;
   float dist=error.Length(),speed=b.Velocity.Length();
   float correctionLimit=MathF.Sqrt(1.10f*drive*dist);
   V request=Clip(b._anchorVelocity+Clip(error*(1.75f/MathF.Sqrt(mass)),correctionLimit),limit);
   if(piloted){
    // Use the epoch's velocity, not the derivative of a lagged position,
    // through broadside turns. Bound the residual translation correction.
    V sampleVelocity=Clip(new V(h[19],h[20]),limit);
    request=Clip(sampleVelocity+Clip(error*3.2f,Math.Min(1.8f,correctionLimit)),limit);
   }
   float wanted=b.Yaw;
   bool hasCourse=request.Length()>.16f&&(dist>.19f||b._anchorVelocity.Length()>.16f);
   if(hasCourse){
    // Follow through a turn. Give actual travel more influence than a brief
    // sideways correction. Brake before swinging round to a reversed order.
    var vector=request;
    if(speed>.8f){
     float alignment=V.Dot(request,b.Velocity)/(speed*request.Length());
     if(alignment>-.65f)vector=request*.81f+b.Velocity*.19f;
    }
    wanted=MathF.Atan2(vector.X,vector.Y);
   }
   else if(speed>.72f)wanted=MathF.Atan2(b.Velocity.X,b.Velocity.Y);
   // Follow the saved, already rate-limited bow. Do not steer it twice.
   float attitude=piloted?1:0;
   if(attitude>0){
    float yaw=1.5f*MathF.PI-(h[16]-1)*.00001f;
    wanted=Wrap(wanted+Wrap(yaw-wanted)*attitude);
    hasCourse=true;
   }
   if(!piloted&&speed>.08f){
    float course=MathF.Atan2(b.Velocity.X,b.Velocity.Y);
    wanted=course+Math.Clamp(Wrap(wanted-course),-1.32f,1.32f);
   }
   float angle=Wrap(wanted-b.Yaw);
   float turnLimit=rate*(1+.38f*Math.Clamp((dist-1)/3,0,1));
   if(MathF.Abs(angle)>3.05f&&MathF.Abs(b.AngularVelocity)>.12f)angle=MathF.CopySign(MathF.Abs(angle),b.AngularVelocity);
   if(!hasCourse&&speed<1.5f)angle*=.35f;
   float w=Math.Clamp(angle*3.6f,-turnLimit,turnLimit);
   float stopping=MathF.Sqrt(1.62f*angularAccel*MathF.Abs(angle));w=Math.Clamp(w,-stopping,stopping);
   if(Math.Abs(angle)<.016f)w=0;
   b.AngularVelocity+=Math.Clamp(w-b.AngularVelocity,-angularAccel*step,angularAccel*step);
   // Limit angular advance near a beam-on drift. Brake through a
   // reversal before allowing the stern to overtake the bow.
   if(!piloted&&speed>.08f){
    float slip=Wrap(b.Yaw-MathF.Atan2(b.Velocity.X,b.Velocity.Y));
    if(slip*b.AngularVelocity>0)b.AngularVelocity*=Math.Clamp((1.53f-Math.Abs(slip))/.18f,0,1);
   }
   if(piloted){
    // Shortest-arc tracking, including the -pi/pi boundary. Retain
    // bounded recovery on reacquisition. Bank follows filtered bow rate.
    float correctionYaw=Math.Clamp(angle*(1-MathF.Exp(-step*32)),-step*rate*3.2f,step*rate*3.2f);
    b.AngularVelocity+=(correctionYaw/step-b.AngularVelocity)*(1-MathF.Exp(-step*12));
    b.Yaw=Wrap(b.Yaw+correctionYaw);
   }else b.Yaw=Wrap(b.Yaw+b.AngularVelocity*step);
   V bow=new V(MathF.Sin(b.Yaw),MathF.Cos(b.Yaw));
   V right=new V(bow.Y,-bow.X);
   // Brake along the current heading. Rotate into a reversed order
   // before powering away. Side jets trim the track through the turn.
   float along=V.Dot(b.Velocity,bow),across=V.Dot(b.Velocity,right);
   float ahead=Math.Max(0,V.Dot(request,bow));
   float side=V.Dot(request,right);
   float steer=.19f+.32f*(ahead/Math.Max(.01f,request.Length()));
   float authority=steer+(1-steer)*attitude;
   float main=Math.Clamp((ahead-along)*3.4f,-drive*.83f,drive);
   float trim=Math.Clamp((side*authority-across)*3.7f,-drive*.39f,drive*.39f);
   V desired=Clip(bow*main+right*trim,drive);
   thrust+=(desired-thrust)*(1-MathF.Exp(-step*10/MathF.Sqrt(mass)));
   float axial=V.Dot(thrust,bow);
   // A decaying brake may slow us to zero, never propel us astern.
   float brake=-Math.Max(0,along)/step;
   if(axial<brake)thrust+=bow*(brake-axial);
   V change=thrust;
   V after=b.Velocity+change*step;
   b.Position+=(after+b.Velocity)*(.5f*step);b.Velocity=after;
   float lateral=V.Dot(change,right)/drive;
   float roll=-bankMax*Math.Clamp(.84f*b.AngularVelocity/rate+.42f*lateral,-1,1)*Math.Clamp((speed+request.Length()*.45f)/2.1f,0,1);
   b.BankDegrees+=(roll-b.BankDegrees)*(1-MathF.Exp(-step*5/mass));
   if(Math.Abs(b.BankDegrees)<.035f&&Math.Abs(roll)<.01f)b.BankDegrees=0;
  }
  V burn=(b.Velocity-old)*(1/dt);
  V forward=new V(MathF.Sin(b.Yaw),MathF.Cos(b.Yaw));
  float strength=V.Dot(forward,burn)/drive;
  // Acceleration already has a finite rise and fall. Do not add an
  // afterglow while decelerating, even if the hull is still fast.
  bool aligned=piloted;
  float throttle=aligned?Math.Min(Math.Max(0,h[17]),Math.Max(0,strength)*3):strength;
  // Confirm ignition over the last two display steps. A single positive
  // trim impulse at the end of a braking turn must not flash the drive.
  if(known){
   if(changed||V.Dot(forward,b.Velocity-new V(h[21],h[22]))<=0)throttle=0;
   h[21]=old.X;h[22]=old.Y;
  }
  b.Thrust=MathF.Sqrt(Math.Clamp((throttle-.015f)*1.5f,0,1));
  impulse[b._unit]=thrust;
 }
 // A drifting hull should vent directly aft. Only blend in its historical
 // path when the velocity and drive actually agree.
 public static float Wake(float value,OrbitalView view,OrbitalView.ActorKey k){
  if(value<=.001f||!view._shipMotion.TryGetValue((k.Id,k.Generation),out var m))return value;
  var f=m._flight;
  V forward=new V(MathF.Sin(f.Yaw),MathF.Cos(f.Yaw));
  float alignment=V.Dot(f.Velocity,forward)/Math.Max(.01f,f.Velocity.Length());
  return value*Math.Clamp((alignment-.65f)/.35f,0,1)*f.Thrust;
 }
 public static float Jets(float value,OrbitalView view,OrbitalView.ActorKey k){
  if(!view._shipMotion.TryGetValue((k.Id,k.Generation),out var m))return value;
  var f=m._flight;
  if(impulse.TryGetValue(k.Id,out var a)&&a.Length()>.6f&&view._renderedHulls.TryGetValue(k,out var hull)){
   P push=new P(a.X,a.Y,0)/a.Length(),forward=hull.Rotation*new P(0,0,1);
   if(P.Dot(push,forward)<.67f){
    float size=hull.Bounds.Size.Z*hull.Scale.Z;
    P head=hull.Position+hull.Rotation*(hull.Bounds.Center*hull.Scale)-push*(size*(P.Dot(push,forward)<-.7f?.46f:.19f));
    view.Light(head,head-push*(size*.15f),size*.035f,new P(.95f,.55f,.27f),Math.Min(.7f,a.Length()*.12f));
   }
  }
  return value*f.Thrust;
 }
 static float[] Table(OrbitalView.ActorKey key,int slot){
  if(sets.TryGetValue(key.Id,out int set)&&mounts.TryGetValue((set,key.Type,slot%8),out var row))return row;
  mounts.TryGetValue((-1,key.Type,slot%8),out var fallback);return fallback;
 }
 public static void Models(OrbitalView v){
  for(int i=0;i<v._visibleActors.Count;i++){var a=v._visibleActors[i];if(!a.Station)sets[a.Id]=a.Shipset;}
  EmitBeams(v);
 }
 public static int Arc(int requested,OrbitalView view,OrbitalView.ActorKey key,P aim){
  if(!view._renderedHulls.TryGetValue(key,out var h))return requested;
  if(requested>=0&&Table(key,requested)!=null)return requested;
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
 // Arrival uses the simulation tick carried by the launch event. Smooth the
 // interval between ticks but never let frame time deliver a shot early.
 // The stock queue merges simultaneous salvos on the same actors even
 // when they belong to different weapon families. Dispatch all families
 // from the committed launch event, subject to the native effects limit.
 public static void Prime(CombatSalvoQueue queue,CombatVisualEvent e,float now,int count,int capacity,float spread,OrbitalView v,GameState state){
  int type=e.FireCounts.Missile>0?2:e.FireCounts.Energy>0?1:0;
  // A tick can contain dozens of independent emitters. Keep ballistics
  // and interception immediate. Phase the entire laser cue (mount, beam,
  // flash, impact and audio) together inside the paid simulation slice.
  if(type==1&&e.Source.Owner!=-2&&e.Weapons!=null&&e.Weapons.Length>0&&!e.Weapons[0].Gun.PointDefense){
   for(int i=0;i<count&&beams.Count<448;i++){
    var mount=e.Weapons[i%e.Weapons.Length];
    uint seed=OrbitalView.RoundSeed(e,i);
    if(!v.TryCombatActor(e.Source,seed,mount.Unit,false,out var from,out _)||
       (mount.Unit>=0&&from.Id!=mount.Unit)||!v.TryCombatActor(e.Target,OrbitalView.Mix(seed),-1,true,out var to,out _))continue;
    // Keep an already-lit bank continuous at the moment its next slice
    // arrives, even if the estimated display rate changes between ticks.
    if(mount.Gun.Size>0&&ContinueBeam(v,from,to,mount))continue;
    // Heavy emitters retain their phase across consecutive paid slices.
    // Small pulses vary within each burst even on the same mount.
    uint salt=unchecked((uint)from.Id*0x9e3779b9u^(uint)from.Generation*0x85ebca6bu^
       (uint)mount.Key*0xc2b2ae35u^(uint)to.Id*0x27d4eb2du^(uint)i);
    if(mount.Gun.Size==0)salt^=unchecked((uint)e.Tick*0x165667b1u);
    float phase=(OrbitalView.Mix(salt)&0xffffu)*(1f/65536);
    beams.Add((v._effectClock+.178f*phase,new CombatSalvoQueue.Round(e,i,1,i),from,to));
   }
   return;
  }
  for(int i=0;i<count&&v._combatShots.Count<448;i++)
   v.SpawnCombatRound(new CombatSalvoQueue.Round(e,i,type,i),state);
 }
 static readonly List<(float due,CombatSalvoQueue.Round round,OrbitalView.ActorKey from,OrbitalView.ActorKey to)> beams=new(128);
 static void EmitBeams(OrbitalView v){
  if(beams.Count==0||v._campaign.Paused)return;
  var state=v._campaign.TerritorySnapshot?.State;
  if(state==null){beams.Clear();return;}
  int keep=0;
  for(int i=0;i<beams.Count;i++){
   var cue=beams[i];var e=cue.round.Event;
   if(e.System!=v._system||v._campaign.GameTick-e.Tick>2)continue;
   if(v._effectClock<cue.due){beams[keep++]=cue;continue;}
   var gun=e.Weapons[cue.round.Index%e.Weapons.Length];
   uint seed=OrbitalView.RoundSeed(e,cue.round.Index);
   if(!v.TryCombatActor(e.Source,seed,gun.Unit,false,out var source,out _)||source!=cue.from||
      !v.TryCombatActor(e.Target,OrbitalView.Mix(seed),-1,true,out var target,out _)||target!=cue.to)continue;
   if(gun.Gun.Size>0&&ContinueBeam(v,source,target,gun))continue;
   if(v._combatShots.Count<448)v.SpawnCombatRound(cue.round,state);
  }
  beams.RemoveRange(keep,beams.Count-keep);
 }
 static bool ContinueBeam(OrbitalView v,OrbitalView.ActorKey source,OrbitalView.ActorKey target,WeaponMount gun){
  int slot=Math.Min(7,(gun.Key>=0?gun.Key:-gun.Key-1)%16);
  for(int i=v._combatShots.Count-1;i>=0;i--){
   var prior=v._combatShots[i];
   if(prior.Category!=1||prior.Secondary||prior.Blob||prior.Source!=source||prior.Target!=target||prior.Slot!=slot)continue;
   float tail=.235f+(OrbitalView.Mix(prior.Seed)&255u)*.00016f;
   v._combatShots[i]=prior with{Lifetime=prior.Age+tail};return true;
  }
  return false;
 }
 static readonly Dictionary<ulong,int[]> paths=new();
 // Physics uses local 16.16 coordinates. All FX vertices, including
 // intercepts, use the orbital scene origin and the target's render plane.
 static P ScenePoint(int x,int y,bool station=false)=>new P(OrbitalView.Origin.X+x/65536f,
    OrbitalView.Origin.Y+y/65536f,station?0:CampaignGame.OrbitalObject.ShipHeight);
 static P Sample(int[] path,int i)=>ScenePoint(path[PathBase+i*PathStride],path[PathBase+i*PathStride+1],path[PathBase+3]!=0);
 static P RayAt(int[] path,float tick){
  int last=System.Threading.Volatile.Read(ref path[0]);
  int index=Math.Min((int)tick,last);
  P pos=Sample(path,index);
  if(index<last)return pos+(Sample(path,index+1)-pos)*(tick-index);
  P v=new P(path[4]/65536f,path[5]/65536f,0);
  if(index>0)v=pos-Sample(path,index-1);
  if(path[6]==2&&index<path[1]){
   float k=(float)Motor(index+1,path[1],path[7]!=0);
   v*=index==0?k*path[1]:k/(float)Motor(index,path[1],path[7]!=0);
  }
  return pos+v*(tick-index);
 }
 // Bind consequences only once their simulation tick becomes visible.
 // The stream can be ahead of the displayed epoch during fast forward.
 static Shot Consequence(Shot shot,int[] p,int tick){
  if(tick<=0)return shot;
  int status=p[PathBase+tick*PathStride+2];
  if(status==0)return shot;
  P end=Sample(p,tick);
  if(status==2)return shot with{Missed=true,Layers=CombatDamageLayers.None,End=RayAt(p,tick+1),Lifetime=.2f*(tick+1)};
  if(status==3)return shot with{Intercepted=true,Missed=true,Layers=CombatDamageLayers.None,
     End=shot.Start+(end-shot.Start)*(1f/.78f),Lifetime=.2f*tick};
  return shot with{End=end,Layers=(CombatDamageLayers)p[PathBase+tick*PathStride+3],Lifetime=.2f*tick};
 }
 public static P Rocket(P start,P end,float progress,ref Shot shot){
  if(shot.Secondary||!paths.TryGetValue(ShotKey(shot),out var p))return Boost(start,end,progress);
  float tick=progress*shot.Lifetime*5;
  return RayAt(p,tick)+(start-Sample(p,0))*Math.Max(0,1-tick);
 }
 public static int Pellets(int count,Shot primary)=>paths.ContainsKey(ShotKey(primary))?1:count;
 static readonly Dictionary<ulong,int> launchTicks=new();
 static ulong ShotKey(Shot shot)=>((ulong)shot.Seed<<8)|(byte)shot.Category;
 static float OrdnanceScale(int type){
  float scale=type switch{2=>.124f,3=>.162f,4=>.213f,5=>.293f,_=>.26f};
  return Math.Clamp(scale*hullFactor,.04f,1f);
 }
 public static float MuzzleRadius(float value,Shot shot)=>shot.Blob||shot.Source.Kind==CombatActorKind.Building?value:value*OrdnanceScale(shot.Source.Type);
 public static float LossSize(float size,OrbitalView.ActorKey key)=>key.Kind==CombatActorKind.Building||key.Owner==-2?size:
  size*Math.Clamp(hullFactor*(key.Type==5?.125f:key.Type==4?.102f:.082f),.02f,.9f);
 public static Shot Dispatch(Shot shot,CombatSalvoQueue.Round round,OrbitalView view){
  var salvo=round.Event;
  if(!shot.Blob&&shot.Source.Kind!=CombatActorKind.Building){
   float scale=OrdnanceScale(shot.Source.Type);
   float core=scale*(shot.Category==1?.75f:shot.Category==2?.88f:1.36f);
   shot=shot with{Width=ParticleSpread(shot.Width*core,shot),VisualScale=shot.VisualScale*scale,
    Bend=shot.Bend*scale,ImpactScale=shot.ImpactScale*OrdnanceScale(shot.Target.Type)};
  }
  if(shot.Category==1&&!shot.Blob&&salvo.Weapons!=null&&salvo.Weapons.Length>0){
   var weapon=salvo.Weapons[0];
   if(weapon.Gun.PointDefense){
    // Trace to the approaching missile rather than the launching ship.
    if(salvo.HsPath!=null&&salvo.HsPath.Length==2)
     return shot with{Secondary=true,Missed=true,Lifetime=.105f,End=ScenePoint(salvo.HsPath[0],salvo.HsPath[1]),Scatter=default,Color=new P(.52f,.94f,1f),Width=shot.Width*.65f};
    P contact=shot.Start+Clip3(shot.End-shot.Start,1.5f);
    for(int i=view._combatShots.Count-1;i>=0;i--){
     var threat=view._combatShots[i];
     if(threat.Category!=2||threat.Target.Id!=salvo.MissileIntercepted-1||threat.Source.Id!=shot.Target.Id||threat.Secondary)continue;
     contact=Boost(threat.Start,threat.End,Math.Clamp((threat.Age+.09f)/Math.Max(threat.Lifetime,.01f),0,1));break;
    }
    return shot with{Secondary=true,Missed=true,Lifetime=.105f,End=contact,Scatter=default,Color=new P(.52f,.94f,1f),Width=shot.Width*.65f};
   }
   bool pulse=weapon.Gun.Size==0;
   float span=pulse?.045f+(shot.Seed%38)*.001f:.24f;
   float energy=.75f+(OrbitalView.Mix(shot.Seed)&255u)*.0007f;
   return shot with{Lifetime=span,Scatter=default,Width=shot.Width*(pulse?.76f:.83f),Color=shot.Color*energy};
  }
  int ticks=FlightTicks(salvo.DistanceSquared,shot.Category);
  if(ticks==0)return shot;
  if(launchTicks.Count>=8192){
   var stale=new List<ulong>();
   foreach(var p in launchTicks)if(p.Value+25<salvo.Tick||p.Value>salvo.Tick+1)stale.Add(p.Key);
   foreach(ulong key in stale){launchTicks.Remove(key);paths.Remove(key);}
  }
  // A committed snapshot shows the next tick after all systems finish.
  // Native seeds omit slot. Simultaneous mounts need distinct tracks.
  while(launchTicks.ContainsKey(ShotKey(shot)))shot=shot with{Seed=unchecked(shot.Seed+0x9e3779b9u)};
  launchTicks[ShotKey(shot)]=salvo.Tick+1;
  if(salvo.HsPath is int[] path&&path.Length>PathBase){
   paths[ShotKey(shot)]=path;
   var predicted=Sample(path,0)+new P(path[4]/65536f,path[5]/65536f,0)*path[1];
   return shot with{End=predicted,Lifetime=path[1]*.2f,Intercepted=false,Scatter=default,Bend=default};
  }
  // Point defence strips a fraction of missile damage. Show its fragment
  // breaking up separately from the surviving primary.
  if(shot.Intercepted&&view._combatShots.Count<447)
   view._combatShots.Add(shot with{Secondary=true,Lifetime=ticks*.156f});
  return shot with{Lifetime=ticks*.2f,Intercepted=false,Scatter=default};
 }
 // Bind the resolved endpoint, damage layer and age together. The simulation
 // can publish the next epoch between any two reads of the campaign clock.
 public static float ClockAge(float age,ref Shot shot,OrbitalView view){
  var key=ShotKey(shot);
  if(shot.Category==1||shot.Secondary||!launchTicks.TryGetValue(key,out int start))return age;
  int ticks=Math.Max(0,view._campaign.GameTick-start);
  if(paths.TryGetValue(key,out var p)){
   int sample=Math.Min(ticks,System.Threading.Volatile.Read(ref p[0]));
   shot=Consequence(shot,p,sample);
   // Never show a predicted hit while its last sample is in flight.
   if(sample<p[1]&&ticks>=p[1]&&p[PathBase+sample*PathStride+2]==0){
    if(ticks<=p[1]+1)return shot.Lifetime-.0001f;
    // A retired battle may discard the path. Remove the visual quietly.
    shot=shot with{Missed=true,Layers=CombatDamageLayers.None};
   }
  }
  float floor=ticks*.2f;
  if(floor>=shot.Lifetime)return shot.Lifetime;
  return Math.Clamp(age,floor,Math.Min(shot.Lifetime-.0001f,floor+.1999f));
 }
 public static P Guide(P end,OrbitalView v,Shot s,float dt){
  if(!s.Secondary&&s.Category!=1&&paths.ContainsKey(ShotKey(s)))return s.End;
  if(!s.Secondary&&s.Category!=1&&!s.Missed&&v.TryLiveContact(s.Target,out var live)){
   // Keep the final contact on the moving hull. Decay launch prediction
   // continuously as the remaining flight time approaches zero.
   if(s.Category==0&&v._shipMotion.TryGetValue((s.Target.Id,s.Target.Generation),out var motion)){
    V offset=Clip(motion._flight.Velocity*Math.Max(0,s.Lifetime-s.Age-dt),(live-s.Start).Length()*.18f);
    if(v._campaign.GameTick>=launchTicks.GetValueOrDefault(ShotKey(s))+(int)MathF.Round(s.Lifetime*5))return live;
    return live+new P(offset.X,offset.Y,0);
   }
   return live;
  }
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
 public static P Surface(P impact,Shot s,P start,P end,OrbitalView view){
  // A hull can move between a sweep and the frame. Attach the shield
  // flash to its current surface on the incoming side of the final leg.
  if(!s.Secondary&&s.Category!=1&&paths.TryGetValue(ShotKey(s),out var path)&&
     view.TryShieldGeometry(s.Target,out var centre,out float radius)){
   int last=System.Threading.Volatile.Read(ref path[0]);
   P direction=last>0?Sample(path,last-1)-Sample(path,last):start-end;
   if(direction.Length()>.0001f)return centre+direction.Normalized()*radius;
   return impact;
  }
  if(s.Category!=0||s.Blob||s.Intercepted)return impact;
  P ray=end-start;float len=ray.Length();
  return len<.001f?end:start+ray*Math.Clamp(P.Dot(impact-start,ray)/(len*len),0,1);
 }
 static P Clip3(P v,float length)=>v.Length()>length?v*(length/v.Length()):v;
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
