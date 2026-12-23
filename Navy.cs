using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 const long U=65536;
 static bool Free(GameState s,int f)=>CombatFormations.Get(s,f).Layout==10&&
  FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&!s.CombatControl.Assemblies.ContainsKey(f);
 // Pilot record slots 0..6 retain identity, system, time, position and velocity.
 const int Mark=7,LockEnd=8,Leg=9,End=10,AimX=11,AimY=12,Health=13,Side=14,OwnerFleet=15,
   Contact=16,Size=17,StepX=18,StepY=19,Channel=20,Spotted=21,Issued=22,Generation=23;
 static long Cell(long x,long y)=>((x>>20)<<32)^(uint)(y>>20);
 static bool FlightOf(GameState s,int f,int id,out CombatFlight fl,out int channel){
  channel=-1;if(CombatFlightMotion.TryRead(s,f,-1,out fl))return true;
  channel=FleetCombatGroups.RoleForUnit(s,id);return CombatFlightMotion.TryRead(s,f,channel,out fl);
 }
 static long Hull(int type)=>type==2?U:type==3?U*14/10:U*19/10;
 static int Pick(GameState s,int id,long[] p,int f,Dictionary<int,long[]> records){
  if(!s.FleetMembers.TryGetValue(f,out var contacts))return -1;
  int prev=(int)p[Mark];
  if(prev>=0&&prev<s.nextUnitID&&p[LockEnd]>s.GameTick&&s.unitStore.ReadFleetId(prev)==f&&s.UnitGeneration(prev)==p[Generation]&&s.unitStore.ReadCurrentHealth(prev)>0&&s.unitStore.ReadDisengaged(prev)==0&&s.unitStore.ReadHex(prev)==p[1])return prev;
  var u=s.unitStore;int best=-1,h=u.ReadType(id);long score=long.MaxValue;
  foreach(int foe in contacts){
   if(u.ReadCurrentHealth(foe)<=0||u.ReadDisengaged(foe)!=0||u.ReadHex(foe)!=p[1])continue;
   if(foe==p[Mark]&&s.GameTick<p[LockEnd]&&p[Generation]==s.UnitGeneration(foe))return foe;
   var t=LocalSpace.Unit(u,foe);
   if(records.TryGetValue(foe,out var b)&&b.Length==24&&b[2]==s.CurrentTick)t=new LocalPoint(b[3],b[4]);
   int type=u.ReadType(foe);
   long n=Len(t.X-p[3],t.Y-p[4]);
   // Destroyers intercept nearby light craft. A fast wing splits between
   // enemy pickets and exposed heavier ships. Tie breaks spread the escort.
   if(h==3&&type==2||h==2&&(id%5<3?type>=4:type==2))n=n*64/100;
   if(u.ReadCurrentHealth(foe)*2L<u.ReadMaxHealth(foe))n=n*87/100;
   n+=((id*37+foe*13+id*foe*7)&31)*U/6;
   if(n<score){score=n;best=foe;}
  }
  if(best>=0){p[LockEnd]=s.GameTick+12+id%9;p[Generation]=s.UnitGeneration(best);}
  return best;
 }
 static LocalPoint Course(GameState s,int id,long[] p,int foe,long max,Dictionary<int,long[]> d){
  var u=s.unitStore;var target=LocalSpace.Unit(u,foe);
  long tx=target.X,ty=target.Y,fx=0,fy=0;
  if(d.TryGetValue(foe,out var other)&&other.Length==24&&other[2]==s.CurrentTick){tx=other[3];ty=other[4];fx=other[5];fy=other[6];}
  long x=p[3],y=p[4],dx=tx-x,dy=ty-y,dist=Len(dx,dy);
  if(dist==0){dx=id<foe?U:-U;dist=U;}
  int h=u.ReadType(id),style=FleetBattleOrders.Style(s,(int)p[OwnerFleet]),now=s.GameTick;
  long range=Math.Max(4,FleetCombatGroups.PreferredRange(s,id))*U;
  bool light=h==2,stand=style==3||style==5,guard=style==4;
  long preferred=range*(stand?86:guard?68:light?46:h==3?58:75)/100;
  long lead=Math.Clamp(dist/(max*2),2,14);
  var drift=Limit(lead*fx,lead*fy,range/3);
  long hp=u.ReadCurrentHealth(id),full=Math.Max(1,u.ReadMaxHealth(id));
  bool hurt=hp*100<full*42||p[Health]-hp>full/20;
  if(hurt)preferred=Math.Max(preferred,range*85/100);
  p[Health]=hp;
  bool danger=dist<(stand?preferred*7/10:light?4*U:h==3?6*U:preferred*48/100);
  long remain=Len(p[AimX]-x,p[AimY]-y);
  bool underway=now<p[End]&&remain>max*(light?5:8);
  long sign=p[Side];
  if(((hurt&&dist<preferred*8/10)||danger&&p[Leg]!=1)&&p[Leg]!=2){
   // Break away obliquely. Pick the side consistent with existing momentum.
   long cross=dx*p[6]-dy*p[5];if(cross!=0)sign=p[Side]=Math.Sign(cross);
   long outwards=Math.Clamp(preferred,7*U,21*U);
   p[AimX]=x+(-dx*3-dy*sign*4)*outwards/(dist*5);
   p[AimY]=y+(-dy*3+dx*sign*4)*outwards/(dist*5);
   p[Leg]=2;p[End]=now+Math.Clamp(outwards/max/4+4,6,42);
  }else if(underway&&p[Leg]!=0&&(p[Leg]==2||dist<range*13/10)){
   // A crossing or clearance leg is a world-space commitment.
  }else if(dist>range*(light&&!hurt?84:98)/100){
   var aim=FixedMovement.Along(dx,dy,preferred*7/10,dist);
   p[AimX]=tx+drift.X-aim.X;p[AimY]=ty+drift.Y-aim.Y;p[Leg]=0;
  }else{
   // A moving firing lane, with a longer shallow traverse for capital ships.
   // End a pass on the far quarter, then clear along the current velocity.
   if(p[Leg]==1&&Len(p[5],p[6])>max/3){
    long travel=Math.Clamp(range/2,8*U,18*U);
    var escape=FixedMovement.Along(3*p[5]-sign*p[6],3*p[6]+sign*p[5],travel,Len(3*p[5]-sign*p[6],3*p[6]+sign*p[5]));
    p[AimX]=x+escape.X;p[AimY]=y+escape.Y;p[Leg]=2;p[LockEnd]=now;
   }else{
    long cross=dx*p[6]-dy*p[5];if(Math.Abs(cross)>dist*max/6)sign=p[Side]=Math.Sign(cross);
    bool attack=light&&!stand&&!guard&&!hurt&&p[Leg]!=2;
    long side=sign*Math.Clamp(range*(attack?32+id%16:h==3?53:39)/100,5*U,light?16*U:26*U);
    long depth=attack?-range/3:Math.Clamp(preferred,dist*55/100,dist*120/100);
    p[AimX]=tx+drift.X-(dx*depth+dy*side)/dist;
    p[AimY]=ty+drift.Y-(dy*depth-dx*side)/dist;
    p[Leg]=attack?1:4;
   }
   long path=Len(p[AimX]-x,p[AimY]-y);
   p[End]=now+Math.Clamp(path/max/4+4,6,48);
  }
  p[Spotted]=dist;
  return new LocalPoint(p[AimX],p[AimY]);
 }
 public static void Pilots(GameState s,List<int> fleets){
  if(fleets.Count==0)return;
  var d=World(s.CombatControl);var u=s.unitStore;
  var active=new List<int>();var grid=new Dictionary<long,List<int>>();
  int previous=-1;
  foreach(int f in fleets){
   if(f==previous||!Free(s,f)||!s.FleetMembers.TryGetValue(f,out var members))continue;
   previous=f;int rank=0;
   foreach(int id in members){
    if(u.ReadCurrentHealth(id)<=0||u.ReadDisengaged(id)!=0||u.ReadType(id)<2||u.ReadType(id)>5||u.ReadSpeed(id)<=0)continue;
    if(!FlightOf(s,f,id,out var fl,out int role)||!fl.Target.IsFleet||!fl.Target.IsValid)continue;
    int g=s.UnitGeneration(id),hex=u.ReadHex(id);
    if(!d.TryGetValue(id,out var p)||p.Length!=24||p[0]!=g||p[1]!=hex||p[OwnerFleet]!=f||p[2]!=s.CurrentTick-1){
     p=new long[24];d[id]=p;p[0]=g;p[1]=hex;p[OwnerFleet]=f;p[Mark]=-1;
     var at=LocalSpace.Unit(u,id);
     long n=Len(at.X,at.Y),ax=n==0?U:at.X,ay=at.Y;if(n==0)n=U;
     long side=((rank%9+1)/2)*(rank%2==0?1:-1)*U*365/100,depth=rank/9*U*4;
     p[3]=at.X+(ax*depth-ay*side)/n;p[4]=at.Y+(ay*depth+ax*side)/n;
     p[Side]=(id*17+f*3)%7<3?-1:1;p[Health]=u.ReadCurrentHealth(id);
    }
    rank++;p[2]=s.CurrentTick;p[Contact]=fl.TargetId;p[Channel]=role;p[Size]=Hull(u.ReadType(id));
    long key=Cell(p[3],p[4]);if(!grid.TryGetValue(key,out var set))grid[key]=set=new List<int>();set.Add(id);
    active.Add(id);
   }
  }
  // Snapshot, then solve, then publish. No ship observes a partially moved
  // neighbour and camera state never enters this calculation.
  foreach(int id in active){
   var p=d[id];int f=(int)p[OwnerFleet],hex=(int)p[1],h=u.ReadType(id);
   long max=Math.Max(1,(long)u.ReadSpeed(id)*MovementSystem.SublightSpeedScalePermille(s,hex)*U/4000);
   max=Math.Max(1,max*(h==2?66:h==3?47:31)/100);
   int foe=Pick(s,id,p,(int)p[Contact],d);p[Mark]=foe;
   var here=new LocalPoint(p[3],p[4]);
   var goal=foe<0?here:Course(s,id,p,foe,max,d);
   long avoidX=0,avoidY=0;
   for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
    if(!grid.TryGetValue(Cell(p[3]+a*16*U,p[4]+b*16*U),out var adjacent))continue;
    foreach(int j in adjacent){
     if(j==id)continue;var q=d[j];if(q[1]!=hex)continue;
     long dx=p[3]-q[3],dy=p[4]-q[4],rx=p[5]-q[5],ry=p[6]-q[6];
     long time=Math.Clamp(-(rx*dx+ry*dy)/Math.Max(1,rx*rx+ry*ry),0,9);
     long x=dx+time*rx,y=dy+time*ry,n=Len(x,y),gap=p[Size]+q[Size]+U*3/2;
     if(n>=gap)continue;
     if(n<U/8){var tangent=Limit(-dy,dx,U);x=tangent.X;y=tangent.Y;n=Len(x,y);if(n==0){x=id<j?U:-U;n=U;}}
     var away=FixedMovement.Along(x,y,Math.Max(U,gap-n)*5,n);
     avoidX+=away.X;avoidY+=away.Y;
    }
   }
   var to=Limit(goal.X-p[3],goal.Y-p[4],Math.Max(10*U,max*15));
   var dest=new LocalPoint(p[3]+to.X+avoidX,p[4]+to.Y+avoidY);
   dest=CombatFlightMotion.Bound(s,f,PatrolLimit(s,f,dest,here),here,false);
   var v=Burn(dest.X-p[3],dest.Y-p[4],p[5],p[6],max,Ramp(s,id),s.GameTickPermille);
   p[StepX]=p[3]+v.X*s.GameTickPermille/250;p[StepY]=p[4]+v.Y*s.GameTickPermille/250;
  }
  // Resolve close pairs symmetrically. The grid uses pre-step positions.
  for(int pass=0;pass<6;pass++){
   bool moved=false;
   foreach(int id in active){
    var p=d[id];
    for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
     if(!grid.TryGetValue(Cell(p[3]+a*16*U,p[4]+b*16*U),out var adjacent))continue;
     foreach(int j in adjacent){
      if(j<=id)continue;var q=d[j];if(q[1]!=p[1])continue;
      long x=p[StepX]-q[StepX],y=p[StepY]-q[StepY],min=p[Size]+q[Size]+U/3;
      if(Math.Abs(x)>=min||Math.Abs(y)>=min)continue;
      long n=Len(x,y);if(n>=min)continue;
      if(n==0){x=1;n=1;}
      var push=FixedMovement.Along(x,y,(min-n+4)/2,n);
      p[StepX]+=push.X;p[StepY]+=push.Y;q[StepX]-=push.X;q[StepY]-=push.Y;moved=true;
     }
    }
   }
   if(!moved)break;
  }
  previous=-1;
  foreach(int id in active){
   var p=d[id];int f=(int)p[OwnerFleet],role=(int)p[Channel];
   var pt=CombatFlightMotion.Bound(s,f,new LocalPoint(p[StepX],p[StepY]),new LocalPoint(p[3],p[4]),true);
   long speed=Math.Max(1,(long)u.ReadSpeed(id)*MovementSystem.SublightSpeedScalePermille(s,(int)p[1])*U/4000);
   var v=Limit((pt.X-p[3])*250/s.GameTickPermille,(pt.Y-p[4])*250/s.GameTickPermille,speed);
   p[5]=v.X;p[6]=v.Y;p[3]=pt.X;p[4]=pt.Y;
   LocalSpace.SetUnit(u,id,pt);
   if(previous!=f){LocalSpace.SetFleet(s.fleetStore,f,pt);previous=f;}
   if(CombatFlightMotion.TryRead(s,f,role,out var fl)&&fl.Leader==id)
    s.CombatControl.Flights[CombatControlState.FlightKey(f,role)]=fl with{VelocityX=v.X,VelocityY=v.Y,Phase=(CombatFlightPhase)p[Leg],PhaseUntil=(int)p[End],GoalX=p[AimX],GoalY=p[AimY]};
  }
 }
 // Use native visibility, target priorities, screens, ammunition and damage.
 // Choose a contact inside the valid fleet and test reach at the firing hull.
 public static bool Batteries(CombatSystem sys,GameState s,BattleEngagement battle,CombatSide side,int f,int disparity){
  if(!Free(s,f)||FleetWithdrawal.IsDisengaged(s,f)||!s.FleetMembers.TryGetValue(f,out var members))return false;
  var d=World(s.CombatControl);bool found=false;
  foreach(int id in members)if(d.TryGetValue(id,out var pilot)&&pilot.Length==24&&pilot[2]==s.CurrentTick){found=true;break;}
  if(!found)return false;
  var src=TargetRef.Fleet(f);
  for(int i=0;i<3;i++){
   var group=FleetCombatGroups.Group(s,f,i);if(!group.HasValue)continue;
   var mounts=group.Value.Weapons.Mounts;
   int role=FleetCombatGroups.Active(s,f)?i:-1;
   int reach=0;foreach(var m in mounts)if(m.Gun.Power>0&&WeaponCadence.Ready(s,m))reach=Math.Max(reach,m.Gun.Range);
   if(reach==0)continue;
   var selected=sys.SelectCombatTarget(s,side,src,role,reach);
   if(!selected.Target.IsValid)continue;
   foreach(int ship in group.Value.Members){
    if(s.unitStore.ReadCurrentHealth(ship)<=0)continue;
    var aim=selected;
    if(aim.Target.IsFleet&&s.fleetStore.ReadShipCount(aim.Target.Id)<=0)break;
    var from=LocalSpace.Unit(s.unitStore,ship);
    var to=CombatTargeting.Position(s,aim);
    if(!aim.Screened&&aim.Target.IsFleet&&d.TryGetValue(ship,out var p)&&p.Length==24&&p[2]==s.CurrentTick&&p[Contact]==aim.Target.Id&&p[Mark]>=0){
     int target=(int)p[Mark];
     if(s.unitStore.ReadCurrentHealth(target)>0&&s.unitStore.ReadFleetId(target)==aim.Target.Id&&s.unitStore.ReadDisengaged(target)==0&&s.UnitGeneration(target)==p[Generation]){
      int g=FleetCombatGroups.RoleForUnit(s,target);
      if(aim.Group<0||aim.Group==g||FleetBattleOrders.Style(s,f)==0&&s.fleetStore.ReadFleetTactic(f)==0){
       aim=aim with{Group=g};to=LocalSpace.Unit(s.unitStore,target);
      }
     }
    }
    var rear=CombatTargeting.Unscreen(aim);
    long distance=LocalSpace.WorldDistanceSquared(from,to);
    long behind=aim.Screened?LocalSpace.WorldDistanceSquared(from,CombatTargeting.Position(s,rear)):distance;
    sys._readyWeapons.Clear();
    foreach(var m in mounts)if(m.Unit==ship&&m.Gun.Power>0&&WeaponCadence.Ready(s,m)&&(CombatRange.Reaches(m.Gun.Range,distance)||CombatRange.Reaches(m.Gun.Range,behind)))sys._readyWeapons.Add(m);
    if(sys._readyWeapons.Count==0)continue;
    StealthRules.RevealFleet(s,f);
    sys.FireMounts(s,battle,side,src,role,i,aim,rear,distance,behind,disparity);
   }
  }
  return true;
 }
 static readonly Dictionary<string,int> cfg=Options();
 static Dictionary<string,int> Options(){
  var d=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  string path=Path.Combine(Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY")??"../Profile","../Flight.ini");
  if(File.Exists(path))foreach(string line in File.ReadLines(path)){
   string[] p=line.Split('=');
   if(p.Length==2&&int.TryParse(p[1],out int x))d[p[0].Trim()]=x;
  }
  return d;
 }
 public static int Set(string name,int baseline,int min,int max)=>Math.Clamp(cfg.TryGetValue(name,out var x)?x:baseline,min,max);
 static int Pace(string name,int middle,int slow)=>Set(name,Set("Preset",1,0,2) switch{0=>100,2=>slow,_=>middle},25,600);
 public static int Transit(int n)=>Math.Max(1,n*Pace("Transit",75,50)/100);
 public static int Travel(int n)=>Math.Max(1,n*Pace("Jump",150,300)/100);
 public static int Prep()=>25*Pace("Preparation",150,200)/100;
 public static int Reload(int n)=>Math.Max(1,(int)Math.Min(int.MaxValue,((long)n*Pace("Reload",165,300)+50)/100));
 // Scope by simulation world. Keys above zero belong to transit, below zero to fleets.
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,long[]>> worlds=new();
 public static Dictionary<int,long[]> World(CombatControlState s)=>worlds.GetOrCreateValue(s);
 public static void Clear(CombatControlState s)=>worlds.Remove(s);
 public static void Write(CombatControlState s,BinaryWriter w){
  var d=World(s); w.Write(-202602);w.Write(d.Count);
  var keys=new List<int>(d.Keys);keys.Sort();
  foreach(int k in keys){w.Write(k);w.Write(d[k].Length);foreach(long v in d[k])w.Write(v);}
 }
 public static void Read(CombatControlState s,BinaryReader r,GameState state){
  if(r.ReadInt32()!=-202602){r.BaseStream.Position-=4;return;}
  var d=World(s);int n=r.ReadInt32();
  if(n<0||n>(long)state.nextUnitID+state.nextFleetId+state.nextHexID+2)throw new InvalidDataException("HS record count");
  for(int i=0;i<n;i++){
   int k=r.ReadInt32(),len=r.ReadInt32();
   if((k>=0?len!=8&&len!=24:len!=32)||k>=state.nextUnitID||(k< -state.nextFleetId&&(long)k-int.MinValue>=state.nextHexID))throw new InvalidDataException("HS record");
   var row=new long[len];for(int j=0;j<len;j++)row[j]=r.ReadInt64();d.Add(k,row);
  }
 }
 public static int Survive(int n)=>Math.Max(1,(int)Math.Min(int.MaxValue,(long)n*100/Set("Survival",100,40,400)));
 public static int Yard()=>Set("Repair",100,25,400);
 public static int Build(int n)=>Math.Max(1,(int)Math.Min(int.MaxValue,(long)n*Set("Construction",100,25,400)/100));
 static long Len(long x,long y)=>FixedMovement.Distance(x,y);
 static LocalPoint Limit(long x,long y,long max){
  long n=Len(x,y);return n<=max?new LocalPoint(x,y):FixedMovement.Along(x,y,max,n);
 }
 static int Ramp(GameState s,int id){
  var u=s.unitStore;int mass=u.ReadType(id) switch{2=>5,3=>9,4=>14,5=>18,_=>8};
  int health=Math.Clamp(u.ReadCurrentHealth(id)*100/Math.Max(1,u.ReadMaxHealth(id)),0,100);
  return Math.Clamp(mass*200/(100+health)*100/Set("Acceleration",100,40,200),3,42);
 }
 // Fixed point target velocity under a stopping-distance constraint. Limit the
 // change in the entire velocity vector, including on a reversal.
 public static LocalPoint Burn(long dx,long dy,long vx,long vy,long top,int ramp,int dt){
  long a=Math.Max(1,top/ramp),d=Len(dx,dy);
  long ceiling=Math.Min(top,(long)Math.Sqrt(2.0*a*d+a*a/4.0)-a/2);
  var wish=Limit(dx,dy,Math.Max(0,ceiling));
  var delta=Limit(wish.X-vx,wish.Y-vy,Math.Max(1,a*dt/250));
  return new LocalPoint(vx+delta.X,vy+delta.Y);
 }
 public static LocalPoint Advance(LocalPoint from,LocalPoint to,int speed,int dt,int carry,out int next,out bool arrived,int scale,GameState s,int unit,int fleet){
  if(dt<=0||speed<=0||fleet<0||LogisticsSystem.IsFreighterType(s.unitStore.ReadType(unit)))
   return FixedMovement.Advance(from,to,speed,dt,carry,out next,out arrived,scale);
  var d=World(s.CombatControl);
  lock(d){
   int tick=s.CurrentTick,gen=s.UnitGeneration(unit),hex=s.unitStore.ReadHex(unit);
   if(!d.TryGetValue(unit,out var p)||p[0]!=gen||p[1]!=hex||p.Length!=8){p=new long[8];d[unit]=p;p[0]=gen;p[1]=hex;p[2]=-1;}
   if(p[2]!=tick){bool fresh=tick-p[2]<=2;p[3]=fresh?p[5]:0;p[4]=fresh?p[6]:0;p[2]=tick;}
   long max=Math.Max(1,(long)speed*scale*U/4000);
   long x=to.X-from.X,y=to.Y-from.Y;
   int ramp=Ramp(s,unit);
   var v=Burn(x,y,p[3],p[4],max,ramp,dt);
   arrived=Len(x,y)<=Math.Max(U/128,max/ramp*dt/250)&&Len(v.X,v.Y)<=max/ramp*2+1;
   p[5]=arrived?0:v.X;p[6]=arrived?0:v.Y;next=0;
   return arrived?to:new LocalPoint(from.X+v.X*dt/250,from.Y+v.Y*dt/250);
  }
 }
 // Retain explicit assignments and separate the light picket from the
 // battle line even when both mount a short-range secondary battery.
 public static int Wing(int fitted,GameState s,int id){
  int assigned=s.CombatControl.ReadRole(id);
  if(assigned==1)return s.unitStore.ReadType(id) switch{2=>0,3=>1,4=>2,_=>fitted};
  if(assigned!=0)return fitted;
  int hull=s.unitStore.ReadType(id);
  if(hull==2&&fitted<2)return 0;
  if(hull==3&&fitted==0)return 1;
  if(hull==4&&fitted==0)return 2;
  return fitted;
 }
 public static LocalPoint Combat(GameState s,int fleet,int role,int leader,int speed,LocalPoint pos,LocalPoint nav,GroupTarget aim,out CombatFlight next,LocalPoint sep,CombatQueryGeometry geometry){
  int hex=s.fleetStore.ReadFleetHex(fleet),style=FleetBattleOrders.Style(s,fleet),tactic=s.fleetStore.ReadFleetTactic(fleet),tick=s.GameTick;
  byte kind=(byte)(aim.Target.IsFleet?0:aim.Target.IsUnit?1:2);
  bool prior=CombatFlightMotion.TryRead(s,fleet,role,out var old)&&old.Leader==leader;
  bool same=prior&&old.Style==style&&old.Tactic==tactic&&old.TargetKind==kind&&old.TargetId==aim.Target.Id;
  long vx=prior?old.VelocityX:0,vy=prior?old.VelocityY:0;
  next=new CombatFlight(hex,leader,style,tactic,kind,aim.Target.Id,same&&old.TargetUntil>tick?old.TargetUntil:tick+14,CombatFlightPhase.Approach,0,vx,vy,nav.X,nav.Y,0,0);
  if(!aim.Target.IsValid||speed<=0||s.GameTickPermille<=0)return pos;
  var t=geometry?.Position(s,aim.Target,aim.Group)??CombatTargeting.Position(s,aim);
  long dx=pos.X-t.X,dy=pos.Y-t.Y,d=Len(dx,dy);
  long ax=same?old.AxisX:dx,ay=same?old.AxisY:dy;
  if(ax==0&&ay==0)ax=U;
  var profile=FleetCombatGroups.Profile(s,fleet,role);
  long reach=Math.Max(1,profile.MaximumRange)*U,desired=Math.Clamp(profile.PreferredRange*U,U/2,reach*94/100);
  long max=Math.Max(1,(long)speed*MovementSystem.SublightSpeedScalePermille(s,hex)*U/4000);
  int ramp=Ramp(s,leader);
  var order=FleetBattleOrders.Get(s,fleet).Kind;
  bool manual=order!=FleetBattleOrderKind.Auto||aim.Screened&&FleetBattleOrders.HuntsRear(s,fleet)||s.CombatControl.Assemblies.ContainsKey(fleet);
  var phase=style==4?CombatFlightPhase.Screen:manual?CombatFlightPhase.Reposition:CombatFlightPhase.Approach;
  int until=0;
  if(Free(s,fleet)&&aim.Target.IsFleet){
   // Defer steering until all native target selection jobs have completed.
   next=next with{AxisX=dx,AxisY=dy,VelocityX=vx,VelocityY=vy};
   return pos;
  }
  if(!manual){
   int layout=CombatFormations.Get(s,fleet).Layout;
   if(style==1)desired=desired*82/100;if(style==4&&role==0)desired=desired*88/100;
   if(style==3||style==5)desired=Math.Max(desired,reach*83/100);
   long low=desired*43/100,high=Math.Min(reach*97/100,desired*117/100);
   bool safe=d>=low&&d<=high;
   bool steady=prior&&old.HasStation&&old.Style==style&&tick<old.PhaseUntil&&d>low/2&&
     (d<=reach||same&&old.Phase==CombatFlightPhase.Approach);
   int hull=s.unitStore.ReadType(leader);
   int sign=((fleet*13+leader)&1)==0?1:-1;
   // Assigned formations manoeuvre together, never detach a picket.
   if(hull==3&&safe&&(!prior||old.Phase==CombatFlightPhase.Approach)&&layout==4){
    var lateral=FixedMovement.Along(-dy,dx,sign*Math.Min(12*U,desired/3),d);
    nav=new LocalPoint(pos.X+lateral.X,pos.Y+lateral.Y);
    phase=CombatFlightPhase.Screen;until=tick+22;
   }else if(steady){nav=new LocalPoint(old.StationX,old.StationY);until=old.PhaseUntil;phase=old.Phase;}
   else if(safe){nav=pos;phase=CombatFlightPhase.HoldRange;until=tick+22;}
   else{
    // Establish a firing line from the current bearing. A close contact
    // prompts one oblique clearance burn, never a reciprocal attack run.
    ax=dx;ay=dy;if(d==0){ax=(fleet%2==0?U:-U);ay=0;}
    long side=0;
    if(d<low){phase=CombatFlightPhase.Reposition;side=desired/3*((fleet&1)==0?1:-1);}
    var along=FixedMovement.Along(ax,ay,desired,Len(ax,ay));
    var cross=FixedMovement.Along(-ay,ax,side,Len(ax,ay));
    nav=new LocalPoint(t.X+along.X+cross.X,t.Y+along.Y+cross.Y);
    // Use only the motion of this engaged contact. Cap lead so that a
    // disappearing contact cannot drag the group across the system.
    if(aim.Target.IsFleet&&d>reach&&CombatFlightMotion.TryRead(s,aim.Target.Id,aim.Group,out var contact)){
     long lead=Math.Clamp((d-desired)/max+ramp/2,0,18);
     var drift=Limit(contact.VelocityX*lead,contact.VelocityY*lead,desired/5);
     nav=new LocalPoint(nav.X+drift.X,nav.Y+drift.Y);
    }
    if(layout<4)nav=CombatFormations.Deploy(s,fleet,role,t,nav,profile.MaximumRange,new LocalPoint(ax,ay));
    else if(role>=0){
     long gap=Math.Min(10*U,desired/6)*CombatFormations.SpacingPercent(s,fleet)/100;
     int wing=layout switch{4=>role-1,5=>role-1,6=>(role-1)*2,7=>role==2?0:role*2-1,8=>role-1,_=>role-1};
     int depth=layout switch{4=>role==0?-1:0,5=>0,6=>0,7=>role==2?1:0,8=>role-1,_=>role==1?1:-1};
     var off=FixedMovement.Along(ax*depth-ay*wing,ay*depth+ax*wing,gap,Len(ax,ay));
     var clamped=Limit(nav.X+off.X-t.X,nav.Y+off.Y-t.Y,reach*96/100);nav=new LocalPoint(t.X+clamped.X,t.Y+clamped.Y);
    }
    until=tick+Math.Clamp(ramp+6,10,30);
   }
  }
  nav=CombatFlightMotion.Bound(s,fleet,PatrolLimit(s,fleet,nav,pos),pos,false);
  var dest=CombatFlightMotion.Bound(s,fleet,new LocalPoint(nav.X+sep.X,nav.Y+sep.Y),pos,false);
  long x=dest.X-pos.X,y=dest.Y-pos.Y;
  if(Len(x,y)<U*3/4){x=0;y=0;}
  if(phase==CombatFlightPhase.AttackRun||phase==CombatFlightPhase.Recover){
   max=max*72/100;ramp=Math.Max(8,ramp);
  }else if(phase==CombatFlightPhase.Screen)max=max*68/100;
  var v=Burn(x,y,vx,vy,max,ramp,s.GameTickPermille);
  var p=CombatFlightMotion.Bound(s,fleet,new LocalPoint(pos.X+v.X*s.GameTickPermille/250,pos.Y+v.Y*s.GameTickPermille/250),pos,true);
  next=next with{VelocityX=v.X,VelocityY=v.Y,GoalX=nav.X,GoalY=nav.Y,AxisX=ax,AxisY=ay,Phase=phase,PhaseUntil=until,HasStation=!manual,StationX=nav.X,StationY=nav.Y};
  return p;
 }
}
