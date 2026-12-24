using System;
using System.Collections.Generic;
using System.IO;
using Core.Simulation;

public static partial class Navy {
 // Compact immutable birth records. The page index is a native slot range.
 // The generation changes on allocation, never on a new owner or ecosystem.
 const int AtlasVersion=2,BodiesPerPage=64,BirthSize=6,AtlasPage=BodiesPerPage*BirthSize;
 const int BirthSystem=0,BirthStar=1,BirthOrbit=2,BirthClass=3,BirthEpoch=4,BirthSeed=5;
 static int BodyIndex(int p)=>p%BodiesPerPage*BirthSize;
 static long PageKey(int p)=>Key(Layout,p/BodiesPerPage);
 static int Scatter(int prior,int input){
  unchecked{
   uint n=(uint)prior^((uint)input+0x9e3779b9u+((uint)prior<<6)+((uint)prior>>2));
   n=(n^(n>>16))*0x7feb352du;n=(n^(n>>15))*0x846ca68bu;
   return (int)(n^(n>>16));
  }
 }
 static int PlanetNoise(int seed,int p,int[] page,int i){
  int value=Scatter(seed,p);
  for(int j=0;j<BirthSeed;j++)value=Scatter(value,j==BirthClass?256|(page[i+j]&255):page[i+j]); // Keep v1 geology when adding survey links.
  return value;
 }
 static void SurveyBirth(GameState s,int p){
  var d=Galaxy(s.CombatControl);if(!d.TryGetValue(Key(Chart,0),out var chart))return;
  var ps=s.planetStore;
  if((uint)p>=(uint)s.nextPlanetId||ps.PlanetId[p]!=p||(uint)ps.HexIndex[p]>=(uint)s.nextHexID||(uint)ps.PlanetType[p]>8)
   throw new InvalidDataException("Unknown planetary body "+p);
  long k=PageKey(p);if(!d.TryGetValue(k,out var a)){a=new int[AtlasPage];d.Add(k,a);}
  int i=BodyIndex(p);
  if(a[i+BirthEpoch]>0)return;
  if(s.GameTick>0)d[k]=a=(int[])a.Clone();
  a[i+BirthSystem]=ps.HexIndex[p];a[i+BirthStar]=ps.StarIndex[p];a[i+BirthOrbit]=ps.OrbitalPosition[p];
  a[i+BirthClass]=(AtlasVersion<<8)|ps.PlanetType[p];a[i+BirthEpoch]=1-a[i+BirthEpoch];
  a[i+BirthSeed]=PlanetNoise(chart[0],p,a,i);
 }
 internal static void SurveyRing(GameState s){
  if(s.nextPlanetId>0)SurveyBirth(s,s.nextPlanetId-1);
 }
 internal static void RecycleBody(GameState s,int p){
  if(!galaxies.TryGetValue(s.CombatControl,out var d)||!d.TryGetValue(PageKey(p),out var a))return;
  int i=BodyIndex(p);if(a[i+BirthEpoch]<=0)return;
  d[PageKey(p)]=a=(int[])a.Clone();
  a[i+BirthEpoch]=-a[i+BirthEpoch];
  if(atlasCache.TryGetValue(s.CombatControl,out var maps))maps.Remove(p);
  if(roadCharts.TryGetValue(s.CombatControl,out var roads))roads.Remove(p);
  RetireRoute(s,p);d.Remove(Key(Facility,p));
  if(industries.TryGetValue(s.CombatControl,out var sectors))sectors.Remove(Key(Facility,p));
  for(int o=0;o<=510;o++){d.Remove(Key(Bulletin,p,o));d.Remove(Key(FieldDispatch,p,o));}
  d.Remove(Key(Front,p));d.Remove(Key(Site,p));d.Remove(Key(Army,p));
  if(activeFronts.TryGetValue(s.CombatControl,out var ids))ids.Remove(p);
  EndCommand(s,GroundPost,p,0,-1);
  if(convoys.TryGetValue(s.CombatControl,out var loads))foreach(int ship in new List<int>(loads))
   if(BillOfLading(s,ship)[PortWorld]==p)FreightLossAt(s,ship);
  foreach(var pair in Ledger(s.CombatControl)){
   if(pair.Key>=0)continue;var x=pair.Value;
   if(x[154]==p+1)x[154]=0;
   if(x[155]==p+1)Array.Clear(x,155,4);
  }
 }
 static void ValidateBody(GameState s,int p,int[] a,int seed){
  var ps=s.planetStore;int i=BodyIndex(p);
  if(a==null||a.Length!=AtlasPage||a[i+BirthClass]>>8!=AtlasVersion||
   (a[i+BirthClass]&255)>8||a[i+BirthEpoch]<1||a[i+BirthEpoch]==int.MaxValue||
   ps.PlanetId[p]!=p||ps.HexIndex[p]!=a[i+BirthSystem]||ps.StarIndex[p]!=a[i+BirthStar]||
   ps.OrbitalPosition[p]!=a[i+BirthOrbit]||(uint)ps.HexIndex[p]>=(uint)s.nextHexID||
   (uint)ps.PlanetType[p]>8||PlanetNoise(seed,p,a,i)!=a[i+BirthSeed])
   throw new InvalidDataException("Unsupported or mismatched planet identity "+p);
 }
 static void ValidateAtlas(GameState s,Dictionary<long,int[]> d){
  // The isolated combat comparison has ships but no campaign chart.
  int seed=s.nextPlanetId==0?0:d[Key(Chart,0)][0];
  for(int p=0;p<s.nextPlanetId;p++)ValidateBody(s,p,d.GetValueOrDefault(PageKey(p)),seed);
  foreach(var pair in d){
   int kind=(int)(pair.Key>>48),p=(int)pair.Key;var r=pair.Value;
   if(kind==Layout){
    if(s.nextPlanetId==0||pair.Key!=Key(Layout,p)||p>(s.nextPlanetId-1)/BodiesPerPage)throw new InvalidDataException("Atlas page");
    int used=Math.Min(BodiesPerPage,s.nextPlanetId-p*BodiesPerPage)*BirthSize;
    for(int j=used;j<AtlasPage;j++)if(r[j]!=0)throw new InvalidDataException("Unallocated body");
   }
   if(kind!=Facility&&kind!=Bulletin&&kind!=Front&&kind!=Site&&kind!=Army&&kind!=GroundPost)continue;
   if((uint)p>=(uint)s.nextPlanetId)throw new InvalidDataException("Unattached surface record");
   var a=d[PageKey(p)];int i=BodyIndex(p);
   if(kind==Front&&(r[SiteHex]!=a[i+BirthSystem]||r[SiteStar]!=a[i+BirthStar]||r[Orbit]!=a[i+BirthOrbit]||
     r[Biome]!=(a[i+BirthClass]&255)||r[BodyStamp]!=a[i+BirthSeed]))throw new InvalidDataException("Foreign front");
   if(kind==Facility&&(r[LeaseStamp]!=a[i+BirthSeed]||r[HostHex]!=a[i+BirthSystem]||!d.ContainsKey(Key(Site,p))))throw new InvalidDataException("Stale concession");
   if(kind==Bulletin)CheckBulletin(r,a[i+BirthSeed]);
   if(kind==Army)CheckArmy(r,d.GetValueOrDefault(Key(Front,p)));
   if(kind==Site)CheckRoads(r,d.GetValueOrDefault(Key(Front,p)));
   if(kind==Front&&!d.ContainsKey(Key(Site,p)))throw new InvalidDataException("Missing road ledger");
   if(kind==GroundPost&&r[0]!=a[i+BirthSystem])throw new InvalidDataException("Invalid surface commander");
  }
 }
 static int[] Body(GameState s,int p){
  s=s.AiViewBase??s;
  if((uint)p>=(uint)s.nextPlanetId)throw new ArgumentOutOfRangeException(nameof(p));
  var a=Galaxy(s.CombatControl).GetValueOrDefault(PageKey(p));
  ValidateBody(s,p,a,GalaxySeed(s));return a;
 }
 public static int OriginType(GameState s,int p)=>Body(s,p)[BodyIndex(p)+BirthClass]&255;
 public static int LayoutSeed(GameState s,int p,int stream){
  int seed=Body(s,p)[BodyIndex(p)+BirthSeed];
  return stream==0?seed:Scatter(seed,stream);
 }
}
