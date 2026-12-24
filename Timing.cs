using System;
using Core.Simulation;
#if VIEW
public static partial class Deck {
#else
public static partial class Navy {
#endif
 const int PathBase=8,PathStride=4;
 static double Motor(int tick,int total,bool heavy){
  double a=(tick-1.0)/total,b=(double)tick/total;
  double start=heavy?.52:.38;
  return (b-a)*(start+(1-start)*(a+b));
 }
 // A newly deployed line faces its designated contact in this system.
 // Without a valid designation, use the radial alignment of the standby line.
 // This is an initial attitude only. A later order must actually turn the hull.
 static double StandbyHeading(GameState s,int fleet){
  var fs=s.fleetStore;int target=fs.ReadFleetTarget(fleet);
  var here=LocalSpace.Fleet(fs,fleet);
  long x=-here.X,y=-here.Y;
  if(target>=0&&target<s.nextFleetId&&target!=fleet&&fs.ReadShipCount(target)>0&&
#if !VIEW
     FleetTrack(s,fs.ReadFleetOwner(fleet),target)&&
#endif
     fs.ReadFleetHex(fleet)==fs.ReadFleetHex(target)){
   var to=LocalSpace.Fleet(fs,target);x+=to.X;y+=to.Y;
  }
  return x==0&&y==0?-Math.PI/2:Math.Atan2(y,x);
 }
 // Normal speed is five combat ticks per second. Round to the nearest
 // representable arrival. Both modules compile this same clock.
 public static int FlightTicks(long distanceSquared,int category){
  if(category==1)return 0;
  double seconds=Math.Sqrt(Math.Max(0,distanceSquared))/(category==2?44:68);
  return Math.Clamp((int)Math.Floor(Math.Min(5,seconds)*5+.5),1,25);
 }
}
