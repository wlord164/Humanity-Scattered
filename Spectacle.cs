using System;
using System.Collections.Generic;
using Crayon;
using OrionPort;
using Core.Simulation;
using V=Crayon.Vector2;
using P=Crayon.Vector3;
using Shot=OrionPort.OrbitalView.CombatShot;
public static partial class Deck {
 // Only use actors the system view already presents. The camera cannot
 // inspect combat state, issue orders, change time or select hidden fleets.
 public static bool CameraTrack(GameState s,short slot,int id,int generation){
  return s!=null&&id>=0&&id<s.nextUnitID&&s.UnitGeneration(id)==generation&&
    (slot<0||StrategicSensors.UnitVisible(s,slot,id));
 }
 static bool InRoster(OrbitalView v,int id,int generation)=>
  CameraTrack(v._campaign.TerritorySnapshot?.State,v._campaign.Observer?(short)-1:v._campaign.Slot,id,generation);
 public static int Followable(int index,OrbitalView v,int id,int generation)=>
  index<0||InRoster(v,id,generation)?index:-1;
 // Obscure values before they reach the scale, relative bar and tooltips.
 public static int ReportedForces(int value,CampaignGame game,short controller)=>
  game.Observer||controller==game.Slot?value:0;
 public static void GroundLabels(CampaignGame game,short controller,short attacker){
  if(game.Observer)return;
  if(controller!=game.Slot){
   GroundInvasionPanel.Text("invasion_garrison","Unknown");
   GroundInvasionPanel.Text("invasion_militia","Unknown");
   GroundInvasionPanel.Text("invasion_strength","Unconfirmed");
   GroundInvasionPanel.Text("invasion_balance_defenders","?");
   GroundInvasionPanel.Text("invasion_scale","DEFENDER STRENGTH UNKNOWN");
  }
  if(attacker>=0&&attacker!=game.Slot){
   GroundInvasionPanel.Text("invasion_balance_invaders","?");
   GroundInvasionPanel.Text("invasion_landed","Unknown");
   GroundInvasionPanel.Text("invasion_total","Unknown");
  }
 }
 public static string LossForecast(GameState s,int planet,int troops)=>"Casualties reported after contact";
 static OrbitalView director;
 static CampaignController directorOwner;
 static float lostAt=-1;
 static int subjectGeneration;
 static V oldPivot;
 static P oldRotation;
 static float oldHeight,cutAt;
 static (int,int)? oldShip;
 static TacticalTarget? oldContact;
 static bool oldHidden;
 static int shotIndex,subject=-1;
 static readonly Dictionary<int,int> alerts=new();
 static readonly Dictionary<int,int> offline=new();
 static readonly Dictionary<int,int> struck=new();
 static readonly List<float[]> remains=new();
 static Entity keyLamp,rimLamp,sparkLamp;
 static int litShips,fires,arcs,vents,sideJets,flashes,shards;
 public static bool Screening(OrbitalView v)=>director!=null&&director==v;
 public static bool DirectorKeys(CampaignController c){
  var v=c._orbital;
  bool toggle=Input.IsKeyPressed(KeyCode.F8);
  if(director!=null){
   if(v!=director||!c._systemView||!c._cinematic.UiHidden||toggle||Input.IsKeyPressed(KeyCode.Escape)||
      Input.IsKeyPressed(KeyCode.F1)||Input.IsKeyPressed(KeyCode.F2)){
    Cinema(c,false);return true;
   }
   // Hold briefly for the explosion. Never follow an ID recycled by a later build.
   if(subject>=0&&v.FindShip(subject,subjectGeneration)<0){
    v._followShip=null;v._followContact=null;
    if(lostAt<0)lostAt=v._combatClock;
    if(v._combatClock-lostAt>.82f)cutAt=-1;
   }else lostAt=-1;
   if(Input.IsKeyPressed(KeyCode.F7))cutAt=-1;
   if(v._combatClock>=cutAt)NextShot(v);
   return false;
  }
  if(toggle&&v!=null&&c._systemView&&!GameUI.HasTextInputFocus&&!c._operations.Open&&!c._government.IsOpen&&!c._developerOpen)
   {Cinema(c,true);return true;}
  return false;
 }
 public static void Cinema(CampaignController c,bool on){
  var v=c._orbital;
  if(!on){
   if(director==null)return;
   director._camera.SetRotation(oldRotation);
   if(c._systemView&&v==director){
    v.Focus(oldPivot,oldHeight);v._followShip=oldShip.HasValue&&InRoster(v,oldShip.Value.Item1,oldShip.Value.Item2)?oldShip:null;
    v._followContact=oldShip.HasValue&&!v._followShip.HasValue?null:oldContact;
   }
   director=null;directorOwner=null;subject=-1;oldContact=null;oldShip=null;
   c.SetCaptureMode(oldHidden);return;
  }
  if(v==null||!c._systemView||director!=null)return;
  oldHidden=c._cinematic.UiHidden;oldPivot=v._pivot;oldHeight=v._height;oldRotation=v._camera.Rotation;
  oldShip=v._followShip;oldContact=v._followContact;
  shotIndex=0;directorOwner=c;director=v;c.SetCaptureMode(true);NextShot(v);
 }
 static void NextShot(OrbitalView v){
  lostAt=-1;int shot=shotIndex++%7;
  int wanted=shot switch{1=>2,2=>4,4=>5,5=>3,6=>-1,_=>0};
  bool piloted=false;
  int count=0;V centre=default;
  foreach(var a in v._actors){
   if(a.Station||a.Withdrawing||a.Type<2||a.Type>5||!v._shipMotion.TryGetValue((a.Id,a.UnitGeneration),out var m)||!m._flight.Ready)continue;
   if(!helm.TryGetValue(a.Id,out var h)||h[0]!=a.UnitGeneration||!InRoster(v,a.Id,a.UnitGeneration))continue;
   if(h[16]>0&&!piloted){piloted=true;centre=default;count=0;}
   if(piloted&&h[16]<=0)continue;
   centre+=m._flight.Position;count++;
  }
  cutAt=v._combatClock+(wanted==0?5.5f:8f);
  if(count<1){
   if(subject>=0)v.Focus(v._pivot,Math.Max(24,v._height));
   subject=-1;shotIndex=0;cutAt=v._combatClock+1;return;
  }
  centre*=1f/count;
  float best=float.MinValue,edge=0;int gen=0,id=-1,hull=0;V where=centre;
  foreach(var a in v._actors){
   if(a.Station||a.Withdrawing||a.Type<2||a.Type>5||!v._shipMotion.TryGetValue((a.Id,a.UnitGeneration),out var m)||!m._flight.Ready||
      !helm.TryGetValue(a.Id,out var h)||h[0]!=a.UnitGeneration||piloted&&h[16]<=0||!InRoster(v,a.Id,a.UnitGeneration))continue;
   V pos=m._flight.Position;float range=(pos-centre).Length();
   edge=Math.Max(edge,Math.Min(range,72));
   if(wanted==0)continue;
   int bits=alerts.GetValueOrDefault(a.Id);
   float score=(a.Type==wanted?100:0)+(wanted<0&&bits!=0?175:0)-range*.62f+
    Math.Abs(m._flight.AngularVelocity)*13+Math.Min(10,m._flight.Velocity.Length()*4);
   if(a.Id==subject)score-=180;
   if((shot==1||shot==4)&&a.Owner!=v._campaign.Slot)score+=17;
   if(bits!=0)score+=Math.Max(0,18-(v._campaign.GameTick-struck.GetValueOrDefault(a.Id)))*(wanted<0?3:1);
   if(score>best){best=score;where=pos;id=a.Id;hull=a.Type;gen=a.UnitGeneration;}
  }
  subject=id;subjectGeneration=gen;
  if(id<0){
   v._camera.SetViewAngles(shot==3?24:0,shot==3?60:72);
   v.Focus(OrbitalView.Origin+centre,Math.Clamp(edge*(shot==3?1.05f:1.78f),16,114));return;
  }
  // The native camera orbits z=0 with a one-unit near clip. Frame
  // the actual ship plane, leaving room for bank, clearance and drift.
  float pitch=shot switch{1=>53,2=>45,4=>50,5=>63,_=>57};
  float yaw=shot switch{1=>-28,2=>38,4=>-52,5=>22,_=>6};
  v._camera.SetViewAngles(yaw,pitch);
  float plane=CampaignGame.OrbitalObject.ShipHeight;
  float length=hullFactor*(hull switch{2=>.095f,3=>.155f,4=>.245f,_=>.43f});
  float distance=plane/MathF.Sin(pitch*MathF.PI/180)+1.40f+length*(wanted<0?1.65f:2.4f);
  V point=OrbitalView.Origin+where;
  v.Focus(v._camera.PivotFor(new P(point.X,point.Y,plane)),GalaxyCamera.HeightAt(distance));
  v.FocusFleetMember(id,gen);
 }
 // Constrain residual camera lag using the displayed position after hull
 // clearance, including the first frame of a cut to a previously cold mesh.
 public static void FrameSubject(OrbitalView v,Chronos.Simulation.ChronosMotionSnapshot frame){
  if(!v.FollowedMember.HasValue||v._followContact.HasValue||v._height>=12)return;
  var key=v.FollowedMember.Value;
  if(v==director&&subject==key.Item1&&subjectGeneration==key.Item2&&frame!=null&&
     (!frame.TryUnit(subject,out var pose)||pose.Generation!=subjectGeneration)){
   // The blast and debris can remain in view. Never draw a missing actor.
   v.StopFollowing();lostAt=v._combatClock;cutAt=Math.Min(cutAt,lostAt+.82f);return;
  }
  if(v._visibleActors.Count==0)return;
  var actor=v._visibleActors[0];
  if(actor.Station||actor.Id!=key.Item1||actor.UnitGeneration!=key.Item2)return;
  P at=OrbitalView.ActorAnchor(actor);
  var focus=v._camera.PivotFor(at);
  float depth=GalaxyCamera.ViewDistance(v._height)-at.Z/Math.Max(.05f,v._camera.Back.Z);
  if(depth<=1)return;
  float room=Math.Min((depth-1)*.42f,depth*.145f);
  v._pivot=focus+Clip(v._pivot-focus,room);
 }
 public static uint FleetTexture(uint requested){
  // Keep the native geometry and texture setting ceiling. In system
  // flight a hull or station usually spans only a fraction of the viewport. Avoid publishing
  // full showcase textures on the render thread every time LOD changes.
  return Math.Min(requested,1024u);
 }
 public static void StandDown(OrbitalView v){
  if(director==v&&directorOwner!=null)Cinema(directorOwner,false);
  helm.Clear();sets.Clear();impulse.Clear();tracked=-1;drift=default;
  remains.Clear();alerts.Clear();struck.Clear();offline.Clear();
  launchTicks.Clear();paths.Clear();beams.Clear();
  litShips=fires=vents=sideJets=arcs=flashes=shards=0;
  Release(ref keyLamp);Release(ref rimLamp);Release(ref sparkLamp);
 }
 static void Release(ref Entity light){
  if(light!=null)Scene.DestroyEntity(light);
  light=null;
 }
 static void Darken(){
  if(keyLamp!=null)keyLamp.GetComponent<PointLightComponent>().Intensity=0;
  if(rimLamp!=null)rimLamp.GetComponent<PointLightComponent>().Intensity=0;
  if(sparkLamp!=null)sparkLamp.GetComponent<PointLightComponent>().Intensity=0;
 }
 public static string ReadDamage(string original,GameState s,bool known,FleetSelectionView.Member member){
  if(!known||!helm.TryGetValue(member.Id,out var h)||h[0]!=member.Generation||
     !alerts.TryGetValue(member.Id,out int mask)||mask==0)return original;
  int most=0,level=0;
  for(int i=0;i<7;i++){int n=(mask>>(i*4))&15;if(n>level){most=i;level=n;}}
  if(level<2)return original;
  string part=most switch{0=>"DRIVE",1=>"JETS",2=>"WEAPONS",3=>"REACTOR",4=>"SENSORS",5=>"BRIDGE",_=>"SHIELDS"};
  string label=(mask&(1<<30))!=0?"DRIVE OUT":part+(level>=10?" CRITICAL":" HIT");
  if(offline.TryGetValue(member.Id,out int slot)&&slot>0){
   string mount="MOUNT "+slot+" HIT";
   label=most==2&&(mask&(1<<30))==0?mount:label+" + M"+slot;
  }
  return label+" / "+original;
 }
 static P fireColor=new P(1f,.33f,.075f),ionColor=new P(.57f,.86f,1),arcColor=new P(.18f,.78f,.87f);
 static void Firelight(OrbitalView v,P hit,P along,P cross,float size,float t,int seed,float pressure){
  float beat=.72f+.2f*MathF.Sin(seed+t*21)+.08f*MathF.Cos(t*39+seed);
  v.Glow(hit,size*.17f*beat,fireColor,.42f*pressure);
  v.Light(hit,hit+along*(size*.115f*beat)+cross*(size*.035f*MathF.Sin(t*16)),size*.06f,fireColor,pressure,.88f,.5f);
  v.Glow(hit,size*.051f*beat,new P(1,.84f,.53f),pressure*.95f);
 }
 // The screen-facing effects budget is bounded even when both sides lose
 // entire wings together. A wreck is scenery, never a target or obstacle.
 public static void Foundering(OrbitalView v,OrbitalView.ActorKey k,P at,float scale){
  if(k.Kind!=CombatActorKind.Unit||k.Type<2||k.Type>5||k.Owner<0)return;
  float length=k.Type switch{2=>.095f,3=>.155f,4=>.245f,_=>.43f};
  length*=hullFactor;
  if(remains.Count>=128)remains.RemoveAt(0);
  var record=new float[10];record[0]=v._effectClock;record[1]=at.X;record[2]=at.Y;record[3]=at.Z;
  record[4]=drift.X;record[5]=drift.Y;record[6]=length;record[7]=k.Id;
  record[8]=v._shipMotion.TryGetValue((k.Id,k.Generation),out var m)?m._flight.Yaw:0;
  record[9]=42+k.Id%14+(k.Type-2)*7;remains.Add(record);
 }
 static void Breakup(OrbitalView v){
  for(int i=remains.Count-1;i>=0;i--){
   var r=remains[i];float age=v._effectClock-r[0];
   if(age<0||age>=r[9]){remains.RemoveAt(i);continue;}
   float L=r[6],fade=Math.Clamp((r[9]-age)/10,0,1);
   if(L<2*v._combatUnitsPerPixel&&age>3)continue;
   P at=new P(r[1]+age*r[4],r[2]+age*r[5],r[3]);
   int seed=(int)r[7];float theta=r[8];
   for(int k=0;k<5;k++){
    float delay=k*.21f*(1+L),t=age-delay;
    if(t<0)continue;
    float spin=theta+t*(k%2==0?1:-1)*(.18f+.06f*k);
    float phi=theta+seed*.41f+k*2.39996f;
    P along=new P(MathF.Sin(spin),MathF.Cos(spin),0),outward=new P(MathF.Sin(phi),MathF.Cos(phi),.012f*(k-2));
    P site=at+outward*(L*(.07f+.23f*k*t))+new P(MathF.Sin(theta),MathF.Cos(theta),0)*((k-2)*L*.16f);
    float span=L*(k==0?.22f:.048f+.02f*k);
    float hot=Math.Clamp(1-t/4,0,1);
    P color=new P(.27f,.35f,.37f)*(1-hot)+new P(1f,.51f,.16f)*hot;
    v.Light(site-along*span,site+along*span,span*.41f,color,fade*(.45f+.45f*hot),.6f);
    if(t<.8f)v.Glow(site,span*(1+t*1.5f),fireColor,(1-t/.8f)*.69f);
    if(t<1.5f&&k<3)Firelight(v,site,outward,along,L,t,seed,1-t/1.5f);
    shards++;
   }
  }
 }
 static void FlashArc(OrbitalView v,OrbitalView.CombatFlash f,float fade){
  if(!f.Mount.HasValue||!v.TryShieldGeometry(f.Mount.Value,out var centre,out float radius)||radius<=0)return;
  var n=f.Direction;float length=MathF.Sqrt(n.X*n.X+n.Y*n.Y);
  if(length<.001f)return;
  n=new P(n.X/length,n.Y/length,0);P side=new P(-n.Y,n.X,0);
  float spread=.25f+1.02f*(1-fade);
  P prev=centre+(n*MathF.Cos(spread)-side*MathF.Sin(spread))*radius;
  for(int i=1;i<=8;i++){
   float phi=spread*(i*.25f-1);
   P next=centre+(n*MathF.Cos(phi)+side*MathF.Sin(phi))*radius;
   v.Light(prev,next,radius*.048f,arcColor,fade*fade*(1-.55f*Math.Abs(i-4)*.25f));
   prev=next;
  }
  arcs++;
 }
 static System.Reflection.MethodInfo trafficRead;
 static int trafficSystem=-1,trafficTick=-1,trafficOwner=-1;
 static int[] civilRoutes;
 static float trafficFraction;
 static OrbitalView trafficView;
 public static void Traffic(OrbitalView v,float dt){
  var game=v._campaign;var s=game.TerritorySnapshot?.State;
  if(s==null||game.Observer||v._system<0||v._height>540)return;
  if(v!=trafficView||trafficSystem!=v._system||trafficTick!=s.GameTick||trafficOwner!=game.Slot){
   trafficRead??=typeof(GameState).Assembly.GetType("Navy").GetMethod("Journeys");
   civilRoutes=(int[])trafficRead.Invoke(null,new object[]{s,game.Slot,v._system});
   trafficView=v;trafficSystem=v._system;trafficTick=s.GameTick;trafficOwner=game.Slot;trafficFraction=0;
  }
  if(!game.Paused)trafficFraction=Math.Min(1f,trafficFraction+dt*v._gameTicksPerSecond);
  float size=Math.Clamp(v._height*.0026f,.045f,.46f);
  int cap=v._height>280?24:v._height>110?72:192;
  for(int n=0;n<Math.Min(cap,civilRoutes.Length);n+=6){
   int number=civilRoutes[n],kind=civilRoutes[n+1],p=civilRoutes[n+2];
   int departure=civilRoutes[n+3],duration=Math.Max(1,civilRoutes[n+4]-departure);
   float t=Math.Clamp((s.GameTick-departure+trafficFraction)/duration,0f,1f);
   float theta=(civilRoutes[n+5]%47)*.13368f+number%7*.06f;
   P radial=new P(MathF.Cos(theta),MathF.Sin(theta),0),side=new P(-radial.Y,radial.X,0);
   P port=new P(OrbitalView.Origin.X,OrbitalView.Origin.Y,1f)+radial*18;
   foreach(var w in v._worlds)if(w.Id==p){
    port=OrbitalView.PlanetPosition(OrbitalView.Origin,w)+side*(OrbitalView.PlanetDiameter(w)*.7f+1.4f);break;
   }
   float angle=kind==2?t*3.3f:t*.8f;
   P forward=radial*MathF.Cos(angle)+side*MathF.Sin(angle);
   P beam=side*MathF.Cos(angle)-radial*MathF.Sin(angle);
   float radius=kind==2?2.2f:Math.Clamp(v._systemVisualRadius*.62f,12f,150f);
   P at=port+(radial*MathF.Sin(angle)+side*(1-MathF.Cos(angle)))*radius;
   var col=kind==1?new Crayon.Vector4(.45f,1f,.84f,.95f):kind==2?new Crayon.Vector4(1f,.71f,.26f,.94f):new Crayon.Vector4(.53f,.79f,1f,.95f);
   P bow=at+forward*size*1.8f,stern=at-forward*size;
   DebugRenderer.DrawLine(stern,bow,col);
   if(v._height>280)continue;
   DebugRenderer.DrawLine(at+beam*size,bow,col);DebugRenderer.DrawLine(at-beam*size,bow,col);
   DebugRenderer.DrawLine(at-beam*size,stern-beam*size*.68f,col);
   DebugRenderer.DrawLine(at+beam*size,stern+beam*size*.68f,col);
   if(v._height<110){
    DebugRenderer.DrawLine(stern+beam*size*.68f,stern-beam*size*.68f,col);
    for(int i=-1;i<=1;i+=2)DebugRenderer.DrawLine(stern+beam*(i*.5f*size),stern+beam*(i*.5f*size)-forward*size*1.6f,new Crayon.Vector4(.28f,.55f,.94f,.65f));
   }
  }
 }
 public static void Highlights(OrbitalView v){
  litShips=fires=vents=sideJets=arcs=flashes=shards=0;
  float time=v._effectClock,px=v._combatUnitsPerPixel;
  bool near=v._height<24;
  float best=0;P pool=default;float poolL=0;
  foreach(var a in v._visibleActors){
   if(a.Station||a.Type<2||a.Type>5||!v._renderedHulls.TryGetValue(OrbitalView.CombatKey(a),out var hull)||!hull.Bounds.Valid)continue;
   float L=MathF.Abs(hull.Bounds.Size.Z*hull.Scale.Z);if(L<px*3)continue;
   P origin=hull.Position+hull.Rotation*(hull.Bounds.Center*hull.Scale);
   P bow=hull.Rotation*new P(0,0,1),side=hull.Rotation*new P(1,0,0),up=hull.Rotation*new P(0,1,0);
   int id=a.Id;P deck=origin+up*(L*.054f);
   int bits=alerts.GetValueOrDefault(id);
   float quality=Math.Clamp((L/px-3)/14,0,1);
   if(quality>0&&litShips<260){
    litShips++;
    // Painted edge strips and a steady navigation light. No fleet tint
    // is used as a damage indicator.
    P tip=deck+bow*(L*.29f);
    v.Light(tip-side*L*.064f,tip+side*L*.064f,L*.009f,ionColor,.53f*quality);
    v.Glow(deck+side*L*.11f,L*.025f,new P(.9f,.21f,.13f),.75f*quality);
    v.Glow(deck-side*L*.11f,L*.025f,new P(.13f,.89f,.67f),.7f*quality);
   }
   float attention=(v.FollowedMember.HasValue&&v.FollowedMember.Value.Item1==id?2000:0)+L/px;
   if(near&&attention>best){best=attention;pool=origin;poolL=L;}
   if(v._shipMotion.TryGetValue((id,a.UnitGeneration),out var motion)){
    var b=motion._flight;
    float power=b.Thrust;
    if(power>.045f&&quality>0){
     P root=origin-bow*(L*.46f);
     float plume=L*power*(.23f+.012f*MathF.Sin(id+time*26));
     for(int i=-1;i<=1;i+=2){
      P nozzle=root+side*(L*.052f*i);
      v.Light(nozzle,nozzle-bow*plume,L*.054f,arcColor,power*.7f,1,.23f,.008f*L);
      v.Light(nozzle,nozzle-bow*(plume*.58f),L*.022f,ionColor,power,1,.8f,.003f*L);
     }
    }
    float yaw=b.AngularVelocity;
    if(quality>.12f&&MathF.Abs(yaw)>.19f&&MathF.Sin(time*22+id)>.1f){
     float jet=Math.Clamp(MathF.Abs(yaw)*1.5f,.2f,1);
     for(int j=-1;j<=1;j+=2){
      P thrust=side*(j*Math.Sign(yaw));P port=deck+bow*(L*.28f*j)-thrust*(L*.081f);
      v.Light(port,port-thrust*L*(.08f+.055f*jet),L*.028f,ionColor,jet*.75f,1,.25f,L*.006f);
     }
     sideJets++;
    }
   }
   if(bits==0||quality<=0||fires>=100)continue;
   int zone=(bits>>28)&3;
   P normal=zone==0?bow:zone==2?-bow:zone==1?-side:side;
   P site=deck+normal*L*(zone%2==0?.31f:.135f);
   float severe=0;for(int j=0;j<7;j++)severe=Math.Max(severe,((bits>>(4*j))&15)/15f);
   float fresh=Math.Clamp(1-(v._campaign.GameTick-struck.GetValueOrDefault(id))/18f,0,1);
   float danger=Math.Max(severe,fresh);
   if(danger<.13f)continue;
   if(quality>.3f){
    float vent=(time*1.25f+id*.13f)%1;
    P jet=normal+up*.41f;
    v.Light(site,site+jet*(L*(.08f+vent*.46f)),L*.015f,ionColor,danger*(1-vent)*.59f,.9f,.18f,L*.055f);
    vents++;
    if(severe>.4f&&MathF.Sin(id+time*18)>.52f){
     P end=site-normal*(L*.16f),mid=site-normal*(L*.07f)+up*(L*.06f);
     v.Light(site,mid,L*.014f,ionColor,.86f);v.Light(mid,end,L*.012f,arcColor,.88f);
    }
   }
   if(severe>.36f||fresh>.31f){Firelight(v,site,normal,side,L,time,id,danger*quality);fires++;}
   if(severe>.55f)v.Glow(deck-bow*(L*.09f),L*.046f,fireColor,.32f+.31f*MathF.Sin(time*6+id));
  }
  float brightest=0;P muzzle=default,tint=default;int budget=96;
  foreach(var f in v._combatFlashes){
   float fade=1-f.Age/Math.Max(.001f,f.Lifetime);
   if(f.Kind==OrbitalView.FlashKind.Shield&&arcs<24)FlashArc(v,f,fade);
   if(f.Kind!=OrbitalView.FlashKind.Muzzle||!f.Mount.HasValue||budget--<=0)continue;
   if(!v.TryWeaponPosition(f.Mount.Value,f.Slot,out var p))continue;
   float size=f.Mount.Value.Type switch{2=>.009f,3=>.013f,4=>.02f,_=>.026f};
   float hot=fade*fade;flashes++;
   v.Glow(p,size*1.8f*hullFactor,f.Color,hot*.45f);
   if(near&&hot>brightest){brightest=hot;muzzle=p;tint=f.Color;}
  }
  Breakup(v);
  if(best>0){
   float d=Math.Clamp(poolL*2.4f,.32f,1.65f);
   OrbitalView.CommsLight(ref keyLamp,new P(1f,.91f,.78f),1.42f,d*3,pool+new P(-.42f,.37f,1)*d);
   OrbitalView.CommsLight(ref rimLamp,new P(.45f,.68f,.93f),1.1f,d*2,pool+new P(.68f,-.59f,.28f)*d);
   if(brightest>.02f)OrbitalView.CommsLight(ref sparkLamp,tint,brightest*.85f,d,muzzle+new P(0,0,d*.17f));
   else if(sparkLamp!=null)sparkLamp.GetComponent<PointLightComponent>().Intensity=0;
  }else Darken();
 }
 public static float ParticleSpread(float value,Shot shot){
  if(shot.Blob||shot.Source.Kind!=CombatActorKind.Unit)return value;
  return value*(.91f+(shot.Seed%19)*.01f);
 }
 public static void RecordLoss(OrbitalView v,OrbitalView.ActorKey k){
  Inherit(v,k);
  if(k.Kind==CombatActorKind.Unit&&helm.TryGetValue(k.Id,out var h)&&h[0]==k.Generation){
   helm.Remove(k.Id);sets.Remove(k.Id);impulse.Remove(k.Id);
   alerts.Remove(k.Id);offline.Remove(k.Id);struck.Remove(k.Id);
  }
  if(v._renderedHulls.TryGetValue(k,out var hull))
   Foundering(v,k,hull.Position+hull.Rotation*(hull.Bounds.Center*hull.Scale),hull.Radius);
  else if(v._combatContacts.TryGetValue(k,out var contact))Foundering(v,k,contact.Position,0);
 }
}
