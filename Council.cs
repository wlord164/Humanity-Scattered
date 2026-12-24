using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 // Cabinet actions use the same dated messages as surface orders. Each
 // includes a page, selection, colony birth and last acknowledged revision.
 const int Portfolios=8;
 static bool CivilAction(GameState s,short o,int p,int act,long[] x){
  switch(act){
   case 0:x[PolicyMode]=(x[PolicyMode]+1)%4;return true;
   case 1:x[Underwriter]=1-x[Underwriter];return true;
   case 2:x[RepairBudget]=1-x[RepairBudget];return true;
   case 3:return RepairContract(s,o,p);
   case 4:return ShipOrder(s,o,s.Players[o].HomeWorldPlanetId,p,false);
   case 5:return ShipOrder(s,o,p,s.Players[o].HomeWorldPlanetId,true);
   case 6:return ShipOrder(s,o,s.Players[o].HomeWorldPlanetId,p,true);
   case 7:return ShipOrder(s,o,p,s.Players[o].HomeWorldPlanetId,false);
  }
  return false;
 }
 static void CouncilOrder(GameState s,short o,int p,string[] msg){
  if(msg.Length!=8&&msg.Length!=9)return;
  int reference=0;if(msg.Length==9&&!int.TryParse(msg[8],out reference))return;
  int[] parts=new int[6];for(int n=0;n<6;n++)if(!int.TryParse(msg[n+2],out parts[n]))return;
  int page=parts[1],act=parts[2],key=parts[3],serial=parts[4],epoch=parts[5];
  var x=Cabinet(s,o);
  if((uint)page>=Portfolios||(uint)act>=8||serial!=x[CivicOrders]||parts[0]!=LayoutSeed(s,p,0)||epoch<0||epoch>s.GameTick||s.GameTick-epoch>60)return;
  bool ok=page switch{
   0=>CivilAction(s,o,p,act,x),
   1=>IndustryOrder(s,o,key,act),
   7=>ForeignTask(s,o,key,p,act),
   6=>(uint)key<511&&act<=1&&UnderwriteDefence(s,o,(short)key,act==0),
   5=>TalksAction(s,o,p,act,key,reference),
   4=>HomeAction(s,o,p,x,act),
   3=>HeritageAction(s,o,act,x),
   2=>AssemblyAction(s,o,act,x),
   _=>false};
  x[CivicOrders]++;x[CivicResult]=(ok?1:-1)*(1+act+page*8);
  if(!ok)NotificationCenter.Push(o,"Cabinet order declined. Check control, access, stores and eligibility.",NotificationCenter.Severity.Warning);
 }
 static void ShippingPage(GameState s,short o,int p,long[] x,string[] a){
  a[0]="CIVILIAN SHIPPING";
  a[1]="Shipping policy";a[2]="Switch carrier";a[3]="Repair budget";a[4]="Repair now";
  a[5]="Send goods here";a[6]="Passage to capital";a[7]="Passage here";a[8]="Goods to capital";
  a[9]="CARRIER   /   "+(x[Underwriter]==0?"Merchants' Exchange":"Mutual Lines")+"     •     "+("Trade|Priority escorts|Emergency passage|Suspend trade".Split('|')[x[PolicyMode]]);
  a[10]="Per voyage    2 energy   +   4 with escort   +   1 for Mutual cover";
  a[11]="Mutual reduces raid risk and pays up to 4 from reserves on loss.";
  a[12]="Fees "+x[FreightFees]+"      Services "+x[ServiceCost]+"      Paid out "+x[Dividend]+"      Reserve "+x[OperatingReserve];
  a[13]="PASSENGERS     /     "+x[PassengersWaiting]+" travelling     "+x[SettledTravellers]+" landed     "+x[MissingPeople]+" lost";
  a[14]="Passage needs pressure or danger, open ports and room for arrivals.";
  a[15]="Priority passage protects liners. Priority escorts covers all departures.";
  a[16]="MERCHANTS     /     "+x[Sailings]+" sailings     "+x[RouteClosures]+" closures     "+x[ProtectedRuns]+" of "+x[RaidsSeen]+" raids repelled";
  a[17]="Food     "+x[FoodLoaded]+" loaded    "+x[FoodAtDock]+" at port    "+x[FoodMissing]+" lost    "+x[Repatriated]+" returned";
  a[18]="Market sales "+x[TradeSales]+"     •     One inland crate earns 2 energy.";
  a[19]="Rebuild "+(x[RepairBudget]>0?"funded":"manual")+"     •     1 alloy + 1 energy per 5 damage. Roads cost alloy.";
  a[20]="Trade and passage connect the selected colony to the capital.";
  if(s.planetStore.Owner[p]==o&&OwnPlot(s,p,o)){
   var r=Returns(s,o,p);var ship=Vessel(s,p,false);var packet=Vessel(s,p,true);
   a[21]="Local works damaged "+(r?[10]??0)+"     Restored "+(r?[11]??0)+"     Displaced "+(r?[19]??0);
   a[22]="Inbound "+ShipStatus(ship,o)+"     /     Outbound liner "+ShipStatus(packet,o);
  }
 }
 static string ShipStatus(int[] ship,short o)=>ship==null||ship[ClientId]!=o?"none":
  "#"+ship[SailingNo]+" "+(ship[TravelState]==1?(ship[Homeward]>0?"returning":ship[BadCalls]>0?"blocked":"in system "+ship[NowAt]):ship[TravelState]==2?"landed":ship[TravelState]==3?"lost":"suspended");
 public static string[] CouncilReport(GameState s,short o,int p,int page,int key){
  if(!Surveyed(s,p,o)||(uint)page>=Portfolios||!Ledger(s.CombatControl).TryGetValue(~o,out var x))return null;
  var a=new string[30];Array.Fill(a,"");
  a[27]=a[29]=key.ToString();
  a[28]=s.GameTick.ToString();
  switch(page){case 7:SpyPage(s,o,p,key,a);break;case 5:case 6:ForeignPage(s,o,p,key,page==6,a);break;case 4:HomePage(s,o,p,x,a);break;case 3:HeritagePage(s,o,x,a);break;case 2:AssemblyPage(s,o,x,a);break;case 1:IndustryPage(s,o,x,a,key);break;case 0:ShippingPage(s,o,p,x,a);break;}
  a[23]=x[CivicResult]==0||(Math.Abs(x[CivicResult])-1)/8!=page?"":(x[CivicResult]>0?"Accepted":"Declined")+"   /   order "+x[CivicOrders]+"   /   action "+((Math.Abs(x[CivicResult])-1)%8+1);
  a[24]=x[CivicOrders].ToString();a[25]=LayoutSeed(s,p,0).ToString();a[26]=Portfolios.ToString();
  return a;
 }
 static void PublishCivil(GameState s,GameState target){
  PublishIndustry(s,target);PublishDiplomacy(s,target);
  var dst=Galaxy(target.CombatControl);
  foreach(var item in Galaxy(s.CombatControl)){
   long type=item.Key>>48;
   if(type==Packet||type==LineShip||type==Bulletin)dst[item.Key]=(int[])item.Value.Clone();
  }
 }
}
