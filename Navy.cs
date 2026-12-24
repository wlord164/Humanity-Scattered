using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 const long U=65536;
 // Combat drives run at 42% of former engagement velocity. Apply once,
 // after system transit modifiers. Ordinary navigation keeps its own clock.
 static long CombatDrive(long value)=>Math.Max(1,value*42/100);
 // Changing a combat assignment is a fire-control and steering decision.
 // Resolve in place before native peacetime assembly. Keep each hull's
 // position and flight history, including during a loaded regroup.
 public static void ActiveRoles(GameState s){
  var c=s.CombatControl;if(c.RoleRequests.Count==0)return;
  var ids=new List<int>(c.RoleRequests.Keys);ids.Sort();var changed=new HashSet<int>();
  foreach(int id in ids){
   if(id<0||id>=s.nextUnitID||s.unitStore.ReadCurrentHealth(id)<=0)continue;
   int f=s.unitStore.ReadFleetId(id);
   if(!FleetBattleOrders.Alive(s,f)||CombatRange.FleetSide(s,f)==null)continue;
   CombatRoleChanges.Apply(s,id);changed.Add(f);
  }
  foreach(int f in changed){
   c.Assemblies.Remove(f);s.fleetStore.WeaponRanges[f]=CombatRange.BuildFleetProfile(s,f);
  }
 }
 static bool Free(GameState s,int f)=> (CombatFormations.Get(s,f).Layout==10||Set("Cohesion",0,0,2)!=0)&&
  FleetBattleOrders.Get(s,f).Kind==FleetBattleOrderKind.Auto&&!s.CombatControl.Assemblies.ContainsKey(f);
 // Pilot record slots 0..6 retain identity, system, time, position and velocity.
 const int Mark=7,LockEnd=8,Leg=9,End=10,AimX=11,AimY=12,Health=13,Side=14,OwnerFleet=15,
   Contact=16,Size=17,StepX=18,StepY=19,Channel=20,LastContact=21,Issued=22,Generation=23;
 static long Cell(long x,long y)=>((x>>20)<<32)^(uint)(y>>20);
 static bool FlightOf(GameState s,int f,int id,out CombatFlight fl,out int channel){
  channel=-1;if(CombatFlightMotion.TryRead(s,f,-1,out fl))return true;
  channel=FleetCombatGroups.RoleForUnit(s,id);return CombatFlightMotion.TryRead(s,f,channel,out fl);
 }
 static long Hull(int type)=>type==2?U:type==3?U*14/10:U*19/10;
 // Pick an escort station from living local allies, never a fixed orbit.
 static int AnchorShip(GameState s,long[] p,int id,bool capital){
  if(!s.FleetMembers.TryGetValue((int)p[OwnerFleet],out var friends))return -1;
  var u=s.unitStore;long best=long.MaxValue;int pick=-1;
  foreach(int j in friends){
   if(j==id||u.ReadCurrentHealth(j)<=0||u.ReadDisengaged(j)!=0||u.ReadHex(j)!=p[1])continue;
   int type=u.ReadType(j);if(capital?type<4:type!=3)continue;
   var at=LocalSpace.Unit(u,j);long cost=Len(at.X-p[3],at.Y-p[4]);
   if(type==5)cost=cost*7/10;
   if(cost<best){best=cost;pick=j;}
  }
  return pick;
 }
 static int Pick(GameState s,int id,long[] p,int f,Dictionary<int,long[]> records){
  if(!FleetTrack(s,s.unitStore.Owner[id],f)||!s.FleetMembers.TryGetValue(f,out var contacts))return -1;
  int prev=(int)p[Mark];
  if(prev>=0&&prev<s.nextUnitID&&p[LockEnd]>s.GameTick&&s.unitStore.ReadFleetId(prev)==f&&s.UnitGeneration(prev)==p[Generation]&&s.unitStore.ReadCurrentHealth(prev)>0&&s.unitStore.ReadDisengaged(prev)==0&&s.unitStore.ReadHex(prev)==p[1])return prev;
  var u=s.unitStore;int best=-1,h=u.ReadType(id);long score=long.MaxValue;
  bool press=Response(s,(int)p[OwnerFleet])==Press;
  long envelope=Math.Max(4,FleetCombatGroups.PreferredRange(s,id))*U;
  int escort=h==3?AnchorShip(s,p,id,true):-1;
  var asset=escort<0?default:LocalSpace.Unit(u,escort);
  foreach(int foe in contacts){
   if(u.ReadCurrentHealth(foe)<=0||u.ReadDisengaged(foe)!=0||u.ReadHex(foe)!=p[1])continue;
   if(foe==p[Mark]&&s.GameTick<p[LockEnd]&&p[Generation]==s.UnitGeneration(foe))return foe;
   var t=LocalSpace.Unit(u,foe);
   if(records.TryGetValue(foe,out var b)&&b.Length==PilotSize&&b[2]==s.CurrentTick)t=new LocalPoint(b[3],b[4]);
   int type=u.ReadType(foe);
   long n=Len(t.X-p[3],t.Y-p[4]);
   // A suitable contact already inside the fitted battery envelope matters
   // more than a better hull match several manoeuvres away.
   if(n<=envelope)n=n*81/100;
   // Destroyers intercept nearby light craft. A fast wing splits between
   // enemy pickets and exposed heavier ships. Tie breaks spread the escort.
   if(h==3&&type==2||h==2&&(id%5<3?type>=4:type==2))n=n*64/100;
   if(escort>=0&&type<=3){
    long closing=Len(t.X-asset.X,t.Y-asset.Y);
    if(closing<34*U)n=n/2+closing/5;
   }
   if(h>=4&&type>=4)n=n*63/100;
   if(u.ReadCurrentHealth(foe)*2L<u.ReadMaxHealth(foe))n=n*(press?50:87)/100;
   if(press&&u.ReadShieldDamage(foe)>=u.ReadShield(foe))n=n*74/100;
   n+=((id*37+foe*13+id*foe*7)&31)*U/6;
   if(n<score){score=n;best=foe;}
  }
  if(best>=0){p[LockEnd]=s.GameTick+20+id%13;p[Generation]=s.UnitGeneration(best);}
  return best;
 }
 static LocalPoint Course(GameState s,int id,long[] p,int foe,long max,Dictionary<int,long[]> d){
  var u=s.unitStore;var target=LocalSpace.Unit(u,foe);
  long tx=target.X,ty=target.Y,fx=0,fy=0;
  if(d.TryGetValue(foe,out var other)&&other.Length==PilotSize&&other[2]==s.CurrentTick){tx=other[3];ty=other[4];fx=other[5];fy=other[6];}
  long x=p[3],y=p[4],dx=tx-x,dy=ty-y,dist=Len(dx,dy);
  if(dist==0){dx=id<foe?U:-U;dist=U;}
  int h=u.ReadType(id),style=FleetBattleOrders.Style(s,(int)p[OwnerFleet]),now=s.GameTick;
  long range=Math.Max(4,FleetCombatGroups.PreferredRange(s,id))*U;
  bool autonomous=style==0;
  if(autonomous&&h>=4&&s.CombatControl.ReadRole(id)!=1){
   long outer=FleetCombatGroups.PreferredRange(s,id,3)*U;
   range=Math.Max(range,outer*(h==5?90:76)/100);
  }
  bool light=h==2,stand=style==3||style==5,guard=style==4;
  long preferred=range*(stand?86:guard?68:light?46:h==3?58:75)/100;
  if(autonomous&&h==5)preferred=range*87/100;
  long lead=Math.Clamp(dist/(max*2),2,28);
  var drift=Limit(lead*fx,lead*fy,range/3);
  long hp=u.ReadCurrentHealth(id),full=Math.Max(1,u.ReadMaxHealth(id));
  bool hurt=hp*100<full*42||p[Health]-hp>full/20||p[HitUntil]>now;
  if(hurt)preferred=Math.Max(preferred,range*85/100);
  p[Health]=hp;
  int response=Response(s,(int)p[OwnerFleet]);
  if(response!=0&&(!hurt||response!=Press)){
   if(response==Press){tx+=drift.X;ty+=drift.Y;}
   return CombatGoal(response,x,y,tx,ty,range,(int)p[Side]);
  }
  if(autonomous&&!hurt&&h==3){
   int protect=AnchorShip(s,p,id,true);
   if(protect>=0){
    var basePos=LocalSpace.Unit(u,protect);long sx=tx+drift.X-basePos.X,sy=ty+drift.Y-basePos.Y;
    long length=Math.Max(U,Len(sx,sy));
    // Cut across a raider's projected path, then return to the screen.
    // Avoid dragging the screen after a distant contact.
    if(length>range||dist>range/2||Len(x-basePos.X,y-basePos.Y)>18*U){
     long front=Math.Clamp(length*2/3,6*U,14*U);
     long wing=p[Side]*(length<range?4:8)*U;
     p[AimX]=basePos.X+(sx*front-sy*wing)/length;
     p[AimY]=basePos.Y+(sy*front+sx*wing)/length;p[Leg]=4;p[End]=now+6;
     return new LocalPoint(p[AimX],p[AimY]);
    }
   }
  }
  bool danger=dist<(stand?preferred*7/10:light?4*U:h==3?6*U:Math.Clamp(preferred*36/100,6*U,15*U));
  long remain=Len(p[AimX]-x,p[AimY]-y);
  bool underway=now<p[End]&&remain>max*(light?5:8);
  if(autonomous&&h>=4&&!hurt&&!danger&&dist<=range*12/10){
   if(!underway||p[Leg]!=4){
    // Select a fresh firing line on the less crowded flank. A flagship
    // moves back through its own destroyers when the screen is overtaken.
    long signOfPass=p[Side],crossing=dx*p[6]-dy*p[5];
    if(Math.Abs(crossing)>dist*max/5)signOfPass=Math.Sign(crossing);
    long flank=Math.Clamp(range*(h==5?29:47)/100,12*U,36*U);
    long advance=Math.Clamp(dist-preferred,-range/2,range/2);
    long bias=0;
    if(s.FleetMembers.TryGetValue((int)p[OwnerFleet],out var near))foreach(int peer in near){
     if(peer==id||u.ReadCurrentHealth(peer)<=0||u.ReadDisengaged(peer)!=0)continue;
     var pos=LocalSpace.Unit(u,peer);
     if(Len(pos.X-x,pos.Y-y)<18*U)bias+=Math.Sign(dx*(pos.Y-y)-dy*(pos.X-x));
    }
    if(Math.Abs(bias)>=3&&Math.Abs(crossing)<dist*max/3)signOfPass=-Math.Sign(bias);
    p[Side]=signOfPass;
    p[AimX]=x+(dx*advance-dy*flank*signOfPass)/dist;
    p[AimY]=y+(dy*advance+dx*flank*signOfPass)/dist;
    int screen=h==5?AnchorShip(s,p,id,false):-1;
    if(screen>=0){
     var shield=LocalSpace.Unit(u,screen);
     long gap=Len(shield.X-tx,shield.Y-ty);
     if(gap<dist+12*U){
      long back=Math.Clamp(preferred-gap,7*U,20*U);
      p[AimX]=(p[AimX]+shield.X-dx*back/dist)/2;
      p[AimY]=(p[AimY]+shield.Y-dy*back/dist)/2;
     }
    }
    p[Leg]=4;p[End]=now+Math.Clamp(flank/max/4,14,66);
   }
   return new LocalPoint(p[AimX],p[AimY]);
  }
  if(p[Leg]==4&&remain<max*(light?8:15)&&Len(p[5],p[6])>max/3&&dist<range&&!danger){
   var extension=Limit(16*p[5]-p[Side]*6*p[6],16*p[6]+p[Side]*6*p[5],range/3);
   p[AimX]=x+extension.X;p[AimY]=y+extension.Y;p[Leg]=2;p[End]=now+5;underway=true;
  }
  long sign=p[Side];
  if(((hurt&&dist<preferred*8/10)||danger&&p[Leg]!=1)&&p[Leg]!=2){
   // Break away obliquely. Pick the side consistent with existing momentum.
   long cross=dx*p[6]-dy*p[5];if(cross!=0)sign=p[Side]=Math.Sign(cross);
   long outwards=Math.Clamp(preferred,7*U,21*U);
   p[AimX]=x+(-dx*3-dy*sign*4)*outwards/(dist*5);
   p[AimY]=y+(-dy*3+dx*sign*4)*outwards/(dist*5);
   p[Leg]=2;p[End]=now+Math.Clamp(outwards/max/4+4,8,92);
  }else if(underway&&p[Leg]!=0&&(p[Leg]==2||dist<range*13/10)){
   // A crossing or clearance leg is a world-space commitment.
  }else if(dist>range*(light&&!hurt?84:98)/100){
   var aim=FixedMovement.Along(dx,dy,preferred*7/10,dist);
   long flank=autonomous&&light&&!hurt&&u.ReadType(foe)>=4?p[Side]*Math.Clamp(dist/3+(id%3-1)*2*U,6*U,27*U):0;
   p[AimX]=tx+drift.X-aim.X-dy*flank/dist;p[AimY]=ty+drift.Y-aim.Y+dx*flank/dist;p[Leg]=0;
  }else{
   // A moving firing lane, with a longer shallow traverse for capital ships.
   // End a pass on the far quarter, then clear along the current velocity.
   if(p[Leg]==1&&Len(p[5],p[6])>max/3){
    long travel=Math.Clamp(range*4/5,13*U,25*U);
    var escape=FixedMovement.Along(3*p[5]-sign*p[6],3*p[6]+sign*p[5],travel,Len(3*p[5]-sign*p[6],3*p[6]+sign*p[5]));
    p[AimX]=x+escape.X;p[AimY]=y+escape.Y;p[Leg]=2;p[LockEnd]=now;
   }else{
    long cross=dx*p[6]-dy*p[5];if(Math.Abs(cross)>dist*max/6)sign=p[Side]=Math.Sign(cross);
    bool attack=light&&!stand&&!guard&&!hurt&&p[Leg]!=2;
    long side=sign*Math.Clamp(range*(attack?44+id%19:h==3?53:39)/100,5*U,light?16*U:26*U);
    long depth=attack?-range*2/3:Math.Clamp(preferred,dist*55/100,dist*120/100);
    p[AimX]=tx+drift.X-(dx*depth+dy*side)/dist;
    p[AimY]=ty+drift.Y-(dy*depth-dx*side)/dist;
    p[Leg]=attack?1:4;
   }
   long path=Len(p[AimX]-x,p[AimY]-y);
   p[End]=now+Math.Clamp(path/max/4+4,9,105);
  }

  return new LocalPoint(p[AimX],p[AimY]);
 }
 // Simulation-only scratch. Nothing from the previous step enters steering.
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,LocalPoint>> velocities=new();
 static readonly ConditionalWeakTable<CombatControlState,Dictionary<int,int>> flightRanks=new();
 static readonly ConditionalWeakTable<CombatControlState,List<int>> flying=new();
 public static void Pilots(GameState s,List<int> fleets){
  if(fleets.Count==0)return;
  var d=World(s.CombatControl);var u=s.unitStore;
  var velocity=velocities.GetOrCreateValue(s.CombatControl);velocity.Clear();
  var active=flying.GetOrCreateValue(s.CombatControl);active.Clear();
  var grid=new Dictionary<long,List<int>>();
  int previous=-1;
  foreach(int f in fleets){
   if(f==previous||!Free(s,f)||!s.FleetMembers.TryGetValue(f,out var members))continue;
   previous=f;List<int> ordered=null;
   foreach(int id in members){
    if(u.ReadCurrentHealth(id)<=0||u.ReadDisengaged(id)!=0||u.ReadType(id)<2||u.ReadType(id)>5||u.ReadSpeed(id)<=0)continue;
    int g=s.UnitGeneration(id),hex=u.ReadHex(id);
    bool continuous=d.TryGetValue(id,out var p)&&p.Length==PilotSize&&p[0]==g&&p[1]==hex&&p[OwnerFleet]==f&&p[2]==s.CurrentTick-1;
    bool hasOrder=FlightOf(s,f,id,out var fl,out int role)&&fl.Target.IsValid;
    // Target selection can temporarily omit one role. Do not collapse
    // existing pilots onto the group leader while acquiring a contact.
    if(hasOrder?!fl.Target.IsFleet:!continuous)continue;
    if(!continuous){
     var last=p;
     p=new long[PilotSize];d[id]=p;p[0]=g;p[1]=hex;p[OwnerFleet]=f;p[Mark]=p[Guarding]=p[Closest]=-1;
     double facing=StandbyHeading(s,f);
     if(last!=null&&last[0]==g&&last[1]==hex&&last[2]==s.CurrentTick-1&&last.Length==8){
      p[5]=last[5];p[6]=last[6];
      if(Len(last[5],last[6])>U/128)facing=Math.Atan2(last[6],last[5]);
     }
     p[Issued]=1+(long)Math.Round((facing+Math.PI)*100000);
     // Match the standby line once, around the fleet centre. Unit locations
     // can already include an offset or a native role-group displacement.
     // Orbital slots are assigned in unit-ID order. Fleet membership
     // can instead be ordered by combat priority (often flagship first).
     if(ordered==null){ordered=new List<int>();foreach(int peer in members)
       if(u.ReadCurrentHealth(peer)>0)ordered.Add(peer);ordered.Sort();}
     int rank=ordered.BinarySearch(id);
     var at=LocalSpace.Fleet(s.fleetStore,f);
     long n=Len(at.X,at.Y),ax=n==0?0:at.X,ay=n==0?-U:at.Y;if(n==0)n=U;
     long gap=U*365*CombatFormations.SpacingPercent(s,f)/10000;
     long side=((rank%9+1)/2)*(rank%2==0?1:-1)*gap,depth=rank/9*gap;
     p[3]=at.X+(ax*depth-ay*side)/n;p[4]=at.Y+(ay*depth+ax*side)/n;
     // Three adjacent light hulls commit to the same flank, with
     // individual approach offsets and independent release windows.
     p[Side]=u.ReadType(id)==2?((rank/3+f)%2==0?1:-1):((id*17+f*3)%7<3?-1:1);p[Health]=u.ReadCurrentHealth(id);
    }
    if(hasOrder)p[LastContact]=s.CurrentTick;
    p[2]=s.CurrentTick;p[Contact]=hasOrder?fl.TargetId:-1;p[Channel]=role;p[Size]=Hull(u.ReadType(id));
    long key=Cell(p[3],p[4]);if(!grid.TryGetValue(key,out var set))grid[key]=set=new List<int>();set.Add(id);
    active.Add(id);
   }
  }
  // Count pending rounds once across all fleets, before any steering.
  var hazards=SalvoThreats(s);
  var ranks=flightRanks.GetOrCreateValue(s.CombatControl);ranks.Clear();int rankInFleet=0;previous=-1;
  foreach(int id in active){
   var pilot=d[id];int fleet=(int)pilot[OwnerFleet];
   if(previous!=fleet){previous=fleet;rankInFleet=0;}
   ranks[id]=rankInFleet++;
   if(pilot[Contact]>=0&&(!d.TryGetValue(~fleet,out var ledger)||ledger.Length!=FleetFields||ledger[AssessAt]<=s.GameTick||ledger[ManeuverHex]!=pilot[1]))
    Assess(s,fleet,(int)pilot[Contact],d);
  }
  // Snapshot, then solve, then publish. No ship observes a partially moved
  // neighbour and camera state never enters this calculation.
  foreach(int id in active){
   var p=d[id];int f=(int)p[OwnerFleet],hex=(int)p[1],h=u.ReadType(id);
   long max=CombatLimit((long)u.ReadSpeed(id)*MovementSystem.SublightSpeedScalePermille(s,hex)*U/4000,h);
   max=Math.Max(1,max*(h==2?66:h==3?47:31)/100);
   int foe=p[Contact]<0?-1:Pick(s,id,p,(int)p[Contact],d);
   if(foe!=p[Mark]&&p[Leg]!=2){p[Leg]=0;p[End]=0;}
   p[Mark]=foe;
   var here=new LocalPoint(p[3],p[4]);
   var goal=foe<0?here:Captain(s,id,p,foe,max,d,grid,hazards.GetValueOrDefault(id));
   if(foe>=0)goal=Coordinate(s,id,p,ranks[id],goal,d);
   if(p[Contact]<0){
    // Coast briefly, then brake if no replacement target is available.
    // Separation and the usual system bounds remain active throughout.
    if(s.CurrentTick-p[LastContact]<=12)goal=new LocalPoint(here.X+p[5]*16,here.Y+p[6]*16);
    p[TaskId]=Directed;p[CommittedTo]=p[End]=p[Leg]=0;
   }
   long avoidX=0,avoidY=0;
   for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
    if(!grid.TryGetValue(Cell(p[3]+a*16*U,p[4]+b*16*U),out var adjacent))continue;
    foreach(int j in adjacent){
     if(j==id)continue;var q=d[j];if(q[1]!=hex)continue;
     long dx=p[3]-q[3],dy=p[4]-q[4],rx=p[5]-q[5],ry=p[6]-q[6];
     long time=Math.Clamp(-(rx*dx+ry*dy)/Math.Max(1,rx*rx+ry*ry),0,9);
     long x=dx+time*rx,y=dy+time*ry,n=Len(x,y),gap=p[Size]+q[Size]+U/2;
     if(n>=gap)continue;
     if(n<U/8){var tangent=Limit(-dy,dx,U);x=tangent.X;y=tangent.Y;n=Len(x,y);if(n==0){x=id<j?U:-U;n=U;}}
     var away=FixedMovement.Along(x,y,Math.Max(U,gap-n)*5,n);
     avoidX+=away.X;avoidY+=away.Y;
    }
   }
   var to=Limit(goal.X-p[3],goal.Y-p[4],Math.Max(10*U,max*15));
   var dest=new LocalPoint(p[3]+to.X+avoidX,p[4]+to.Y+avoidY);
   dest=CombatFlightMotion.Bound(s,f,PatrolLimit(s,f,dest,here),here,false);
   var mark=foe<0?goal:TrackPoint(s,foe,d);
   int slow=Ramp(s,id);int output=DriveOutput(s,id);
   int efficiency=Math.Clamp((int)(u.ReadCurrentHealth(id)*100L/Math.Max(1,u.ReadMaxHealth(id))),0,100);
   int turn=Set("Turning",100,30,200)*(60+efficiency*40/100)/100;
   LocalPoint v;
   turn=TurnOutput(s,id,turn);
   if(output==0||p[Contact]<0&&s.CurrentTick-p[LastContact]<=12&&avoidX==0&&avoidY==0&&dest.X==goal.X&&dest.Y==goal.Y){
    v=new LocalPoint(p[5],p[6]);p[Power]=p[Engine]=0;p[Spin]=p[Spin]*3/4;
   }else v=Fly(p,h,dest.X-p[3],dest.Y-p[4],max,slow,s.GameTickPermille,turn,mark.X-p[3],mark.Y-p[4],foe>=0&&TrainBow(s,id,f,h,(int)p[Channel]));
   velocity[id]=v;
   p[StepX]=p[3]+(v.X+p[5])*s.GameTickPermille/500;p[StepY]=p[4]+(v.Y+p[6])*s.GameTickPermille/500;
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
      long x=p[StepX]-q[StepX],y=p[StepY]-q[StepY],min=(p[Size]+q[Size])*2/5+U/8;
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
   // A separation correction is displacement only. Feeding it back into
   // velocity gives both ships a spurious reverse burn on the next tick.
   var v=velocity[id];
   p[5]=v.X;p[6]=v.Y;p[3]=pt.X;p[4]=pt.Y;
   LocalSpace.SetUnit(u,id,pt);
   if(previous!=f){LocalSpace.SetFleet(s.fleetStore,f,pt);previous=f;}
   if(CombatFlightMotion.TryRead(s,f,role,out var fl)&&fl.Leader==id)
    s.CombatControl.Flights[CombatControlState.FlightKey(f,role)]=fl with{VelocityX=v.X,VelocityY=v.Y,Phase=(CombatFlightPhase)p[Leg],PhaseUntil=(int)p[End],GoalX=p[AimX],GoalY=p[AimY]};
  }
 }
 // A formation controls navigation. Target eligibility, range and readiness
 // are evaluated for one ship at a time even while it holds a station.
 public static void Batteries(CombatSystem sys,GameState s,BattleEngagement battle,CombatSide side,int f,int disparity){
  if(FleetWithdrawal.IsDisengaged(s,f)||!s.FleetMembers.ContainsKey(f))return;
  var d=World(s.CombatControl);bool free=Free(s,f);
  var src=TargetRef.Fleet(f);
  for(int i=0;i<3;i++){
   var group=FleetCombatGroups.Group(s,f,i);if(!group.HasValue)continue;
   var mounts=group.Value.Weapons.Mounts;
   int role=FleetCombatGroups.Active(s,f)?i:-1;
   // CombatRange orders the group's mounts by unit * 16 + slot.
   for(int first=0,last;first<mounts.Length;first=last){
    int ship=mounts[first].Unit;last=first+1;
    while(last<mounts.Length&&mounts[last].Unit==ship)last++;
    if(ship<0||ship>=s.nextUnitID||s.unitStore.ReadCurrentHealth(ship)<=0||s.unitStore.ReadDisengaged(ship)!=0||s.unitStore.ReadFleetId(ship)!=f)continue;
    int reach=0;
    for(int j=first;j<last;j++){
     var gun=mounts[j];
     if(gun.Gun.Power>0&&!gun.Gun.PointDefense)reach=Math.Max(reach,gun.Gun.Range);
    }
    if(reach==0)continue;
    var aim=sys.SelectCombatTarget(s,side,src,role,reach);
    if(!aim.Target.IsValid||!Locked(s,side.Owner,aim.Target)||aim.Screened&&!Locked(s,side.Owner,CombatTargeting.Unscreen(aim).Target)||aim.Target.IsFleet&&s.fleetStore.ReadShipCount(aim.Target.Id)<=0)continue;
    d.TryGetValue(ship,out var p);
    bool pilot=free&&p!=null&&p.Length==PilotSize&&p[2]==s.CurrentTick&&p[0]==s.UnitGeneration(ship);
    var from=pilot?LocalSpace.Unit(s.unitStore,ship):CombatTargeting.SourcePosition(s,src,role);
    var primary=CombatTargeting.Position(s,aim);
    int lockId=-1;
    if(pilot&&!aim.Screened&&aim.Target.IsFleet&&p[Contact]==aim.Target.Id&&p[Mark]>=0){
     int target=(int)p[Mark];
     if(ValidMark(s,aim.Target.Id,-1,target)&&s.UnitGeneration(target)==p[Generation]){
      int g=FleetCombatGroups.RoleForUnit(s,target);
      if(aim.Group<0||aim.Group==g||FleetBattleOrders.Style(s,f)==0&&s.fleetStore.ReadFleetTactic(f)==0){
       aim=aim with{Group=g};lockId=target;primary=LocalSpace.Unit(s.unitStore,target);
      }
     }
    }
    var rear=CombatTargeting.Unscreen(aim);
    long rearRange=aim.Screened?LocalSpace.WorldDistanceSquared(from,CombatTargeting.Position(s,rear)):0;
    // A capital ship can hold its ready guns for up to three ticks to
    // cross the bearing together. Only the local gun deck participates.
    bool volley=pilot&&Abeam(s,ship,p,from,primary);
    if(volley){
     int nearby=0,readyAt=s.GameTick;
     for(int j=first;j<last;j++){
      var k=mounts[j];if(k.Gun.Category!=0||k.Gun.PointDefense)continue;
      var bank=BatteryState(s,k);
      if(bank[TurnM]<0||bank[BankM]>0||bank[HotM]>=99||bank[CellM]<48)continue;
      int due=Math.Max(bank[NextM],s.CombatControl.Reloads.GetValueOrDefault(k.Key));
      if(due>s.GameTick+3)continue;
      nearby++;readyAt=Math.Max(readyAt,due);
     }
     if(nearby>=2)for(int j=first;j<last;j++){
      var k=mounts[j];if(k.Gun.Category!=0||k.Gun.PointDefense)continue;
      var bank=BatteryState(s,k);
      if(bank[BankM]==0&&bank[NextM]<=readyAt)bank[BankM]=readyAt;
     }
    }
    bool laserStarted=false;
    for(int j=first;j<last;j++){
     var m=mounts[j];if(m.Gun.Power<=0||m.Gun.PointDefense)continue;
     var v=BatteryState(s,m);if(Inoperative(s,m)){StopString(s,m,v);continue;}
     int contact=-1;var to=primary;
     if(!aim.Screened&&aim.Target.IsFleet){
      contact=GunContact(s,m,v,aim.Target.Id,aim.Group,lockId,from,pilot);
      if(contact<0){StopString(s,m,v);continue;}
      if(pilot)to=LocalSpace.Unit(s.unitStore,contact);
     }
     long distance=LocalSpace.WorldDistanceSquared(from,to),behind=aim.Screened?rearRange:distance;
     if(!CombatRange.Reaches(m.Gun.Range,distance)&&!CombatRange.Reaches(m.Gun.Range,behind)){StopString(s,m,v);continue;}
     int designation=aim.Target.IsFleet?aim.Target.Id:aim.Target.IsUnit?~aim.Target.Id:int.MinValue+aim.Target.Id;
     if(!Train(s,m,v,contact,designation,from,to))continue;
     if(volley&&v[BankM]>s.GameTick&&m.Gun.Category==0)continue;
     int count=StringSize(s,m,v);
     if(v[HotM]>=99||v[CellM]<EnergyCost(m,count)){
      StopString(s,m,v);v[NextM]=Math.Max(v[NextM],s.GameTick+(v[HotM]>=99?4:1));continue;
     }
     bool laserStart=m.Gun.Category==1&&v[LeftM]==0;
     if(laserStart&&!LaserTrigger(s,m,v,laserStarted))continue;
     int phase=v[LeftM]>0?count-v[LeftM]:0;
     int power=m.Gun.Power/count+(phase<m.Gun.Power%count?1:0);
     if(power<=0||!IssueRound(s,m,false)){StopString(s,m,v);continue;}
     sys._readyWeapons.Clear();sys._readyWeapons.Add(m with{Gun=m.Gun with{Power=power}});
     StealthRules.RevealFleet(s,f);
     Shoot(sys,s,battle,side,src,role,i,aim,rear,distance,behind,disparity,ship,contact);
     if(sys._firedWeapons.Count>0){
      IssueRound(s,m,true);laserStarted|=laserStart;
      CycleGun(s,m,v,count,disparity,volley);
      if(pilot)p[LastSalvo]=s.GameTick+1;
     }
    }
   }
  }
 }
 static readonly Dictionary<string,int> cfg=Options();
 static Dictionary<string,int> Options(){
  var d=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  string path=Path.Combine(Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY")??"../Profile","../Flight.ini");
  if(File.Exists(path))foreach(string line in File.ReadLines(path)){
   string[] p=line.Split('=');
   if(p.Length==2&&int.TryParse(p[1],out int x))d[p[0].Trim()]=x;
  }
  foreach(string dir in new[]{Environment.GetEnvironmentVariable("ORION_SAVE_DIRECTORY"),Path.Combine(AppContext.BaseDirectory,"../Profile"),Path.Combine(AppContext.BaseDirectory,"../../Profile")}){
   if(dir==null||!File.Exists(Path.Combine(dir,"Mandates.ini")))continue;
   foreach(string line in File.ReadLines(Path.Combine(dir,"Mandates.ini"))){
    string[] p=line.Split('=');if(p.Length==2&&int.TryParse(p[1],out int x))d[p[0]]=x;
   }break;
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
 public static void Clear(CombatControlState s){activeFronts.Remove(s);airwaves.Remove(s);parties.Remove(s);convoys.Remove(s);wrecks.Remove(s);atlasCache.Remove(s);roadCharts.Remove(s);galaxies.Remove(s);worlds.Remove(s);records.Remove(s);rounds.Remove(s);fittings.Remove(s);failures.Remove(s);}
 public static void Write(CombatControlState s,BinaryWriter w){
  WriteGalaxy(s,w);WriteState(s,w);var d=World(s); w.Write(-202607);SaveLosses(s,w);SaveGuns(s,w);WriteFire(s,w);w.Write(d.Count);
  var keys=new List<int>(d.Keys);keys.Sort();
  foreach(int k in keys){w.Write(k);w.Write(d[k].Length);foreach(long v in d[k])w.Write(v);}
 }
 public static void Read(CombatControlState s,BinaryReader r,GameState state){
  ReadGalaxy(s,r,state);ReadState(s,r);int version=r.ReadInt32();failures.Remove(s);if(version==-202607){LoadLosses(s,r,state);version=-202606;}if(version==-202606||version==-202605||version==-202604)LoadGuns(s,r,state);if(version==-202603||version==-202604||version==-202605||version==-202606)ReadFire(s,r,state,version);else if(version!=-202602){r.BaseStream.Position-=4;return;}
  var d=World(s);int n=r.ReadInt32();
  if(n<0||n>(long)state.nextUnitID+state.nextFleetId+state.nextHexID+2)throw new InvalidDataException("HS record count");
  for(int i=0;i<n;i++){
   int k=r.ReadInt32(),len=r.ReadInt32();
   if((k>=0?len!=8&&len!=24&&len!=PilotSize:len!=32&&len!=48&&len!=FleetFields)||k>=state.nextUnitID||(k< -state.nextFleetId&&(long)k-int.MinValue>=state.nextHexID))throw new InvalidDataException("HS record");
   var row=new long[len==24?PilotSize:len];for(int j=0;j<len;j++)row[j]=r.ReadInt64();
   if(len==24)row[Closest]=row[Guarding]=-1;
   d.Add(k,row);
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
  var u=s.unitStore;int mass=u.ReadType(id) switch{2=>5,3=>9,4=>16,5=>22,_=>8};
  int health=Math.Clamp((int)(u.ReadCurrentHealth(id)*100L/Math.Max(1,u.ReadMaxHealth(id))),0,100);
  int intact=Math.Clamp(mass*200/(100+health)*100/Set("Acceleration",100,40,200),3,42);
  return Math.Min(220,intact*1000/Math.Max(100,DriveOutput(s,id)));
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
   if(CombatIntel.FleetInCombat(s,fleet))max=CombatLimit(max,s.unitStore.ReadType(unit));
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
  if(!aim.Target.IsValid||!Locked(s,s.fleetStore.ReadFleetOwner(fleet),aim.Target)||speed<=0||s.GameTickPermille<=0)return pos;
  var t=geometry?.Position(s,aim.Target,aim.Group)??CombatTargeting.Position(s,aim);
  long dx=pos.X-t.X,dy=pos.Y-t.Y,d=Len(dx,dy);
  long ax=same?old.AxisX:dx,ay=same?old.AxisY:dy;
  if(ax==0&&ay==0)ax=U;
  var profile=FleetCombatGroups.Profile(s,fleet,role);
  long reach=Math.Max(1,profile.MaximumRange)*U,desired=Math.Clamp(profile.PreferredRange*U,U/2,reach*94/100);
  long max=CombatLimit((long)speed*MovementSystem.SublightSpeedScalePermille(s,hex)*U/4000,s.unitStore.ReadType(leader));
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
   else if(safe){
    // A formed fleet can shift a firing line without breaking ranks.
    // An explicit Hold never enters this automatic branch.
    long sweep=Math.Clamp(desired/3,6*U,22*U);
    long cross=dx*vy-dy*vx;
    if(Math.Abs(cross)>d*max/5)sign=Math.Sign(cross);
    var lateral=FixedMovement.Along(-dy,dx,sign*sweep,Math.Max(1,d));
    nav=new LocalPoint(pos.X+lateral.X,pos.Y+lateral.Y);
    phase=CombatFlightPhase.Screen;until=tick+(int)Math.Clamp(sweep/max/4,12,36);
   }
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
  int directive=manual?0:Response(s,fleet);
  if(directive!=0&&aim.Target.IsFleet){
   nav=CombatGoal(directive,pos.X,pos.Y,t.X,t.Y,Math.Max(4*U,profile.PreferredRange*U),((fleet+leader)&1)==0?1:-1);
   until=tick+15;phase=directive==Press?CombatFlightPhase.Approach:CombatFlightPhase.Reposition;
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
