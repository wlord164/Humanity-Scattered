using System;
using Core.Simulation;

public static partial class Navy {
 // The two digits are the school of operations and the preferred caucus.
 // Do not look at emblems, flags, player numbers, names or current laws.
 static string Chronicle(int id)=>id switch{
  0=>"11|Oxygen tanker screens|Refinery shift choirs|Keep the eleven republics on one air network|Protect access to public air stations",
  1=>"30|Amphibious engineers|Valley flood calendars|Finish the three valley flood barriers|Keep repair tenders in local workshops",
  2=>"11|Tug rescue flotillas|Dockside cooperative auctions|Give each inhabited port an equal voice|Insure the crews of small freight launches",
  3=>"21|Long baseline scouts|School observatory nights|Make a common calendar available to every village|Fund independent orbital observations",
  4=>"12|Reservoir pickets|The six valley water courts|Keep the water settlement binding on the crown|Hold the intakes through a dry season",
  5=>"30|Grid restoration teams|Open engineering journals|Save the climate grid across a change of director|Publish bypass drawings and spare inventories",
  6=>"11|Bonded convoy escorts|Salvage share exchanges|Win permanent representation for rescue crews|Cover the outer relays against raiders",
  7=>"12|Dispersed village guards|Seed vault exchanges|Leave the seed lands in village hands|Shelter returning families during a blockade",
  8=>"31|Circuit patrol tenders|Cistern court recitations|Bring a water judge within reach of every farm|Carry small claimants between courts",
  9=>"22|Blackout courier wings|Parish radio plays|Reconnect the last silent parish|Install a second transmitter in remote stations",
  10=>"10|Vault perimeter watches|Genealogies of the sleepers|Reconcile old plots with the land now in use|Maintain food trusts until the sleepers wake",
  11=>"21|Orbital intercept boats|Public navigation appeals|Replace rival pilot codes with federal precedent|Protect crews making emergency crossings",
  12=>"12|Observatory sentries|Reading the names of the lost|Find the forty missing sanctuary passengers|Keep refuge berths open under attack",
  13=>"30|Highland sapper columns|Village well surveys|Carry highland water to indebted settlements|Restore canals before calling in loans",
  14=>"11|River patrol cutters|Floating town assemblies|Keep a guardian at every river hearing|Reserve passage for pump engineers",
  15=>"31|Armed school caravans|Calligraphers of the port code|Endow a free law school in each toll district|Send water judges to the cistern towns",
  16=>"32|Paired house squadrons|Foster feasts at the forges|Stop the royal houses from blockading one another|Maintain a neutral metals depot",
  17=>"20|Heat shield assault crews|Imperial seal conservation|Trace the original seal through every succession|Recover ceramics from abandoned hulls",
  18=>"31|Mobile hospital trains|Provincial surgery schools|Leave a working hospital after every royal circuit|Carry medical staff to bypassed provinces",
  19=>"12|Island relief patrols|Island tax juries|Preserve the island veto as new districts appear|Include floating districts in defence levies",
  20=>"10|Winter depot guards|Equatorial metal fairs|Bring the new port into the winter agreement|Stock tools before the cold returns",
  21=>"30|College field engineers|Royal technical exhibitions|Secure a voice for graduates in royal grants|Train repair crews for remote colonies",
  22=>"21|Rescue launch outriders|Canoe races under the launch path|Give every navigator the right to attempt a rescue|Keep a passage open through closed orbits",
  23=>"22|Deep range search wings|Dating contested star logs|Trace the route of the missing sovereign|Keep an expedition reserve beyond the border",
  24=>"30|Mine rescue battalions|Foundry safety tribunals|Reopen the copper shafts under elected inspectors|Replace faulty pumps before increasing output",
  25=>"22|Insurgent hit and run wings|Veteran supply halls|Transfer the emergency stores to elected officials|Train veterans for civilian logistics",
  26=>"31|Lifthead reinforcement groups|Annual freight lotteries|Extend the mountain lift compact to the rail towns|Reserve lift space for essential freight",
  27=>"10|Council repair detachments|Household dividend meetings|Retire the reconstruction bonds held by clinics|Redeem small medical claims first",
  28=>"11|Volunteer ambulance escorts|Strike kitchens and mutual aid|Protect the independent emergency fund|Guarantee passage for nurses and patients",
  29=>"12|Frontier defence in depth|Open convention drills|Return border appropriations to the convention|Rotate the frontier garrisons",
  30=>"31|Pump station relief crews|Irrigation shift councils|Extend workshop representation to tenant growers|Keep farm pumps supplied during stoppages",
  31=>"30|Rail corridor brigades|Joint planning congresses|Connect a fourth republic to the industrial plan|Rebuild freight lifts along the common line",
  32=>"32|State arsenal divisions|Fitters’ permit halls|Bring independent shipyards into the consular system|Reserve repair slips for licensed crews",
  33=>"12|Municipal checkpoint guards|Clandestine register printing|Recover the rolls of the former municipalities|Guard district archives against seizure",
  34=>"22|Conscript assault echelons|National service competitions|Settle overlapping levies between commands|Account for every recruit before mobilisation",
  35=>"21|Trade lane pursuit groups|Merchant courts of appeal|Reopen the inner route that brought naval rule|Escort merchants past disputed berths",
  36=>"30|Contract refit tenders|Parallel parts auctions|Restore supply agreements across both exchanges|Fill shortages in licensed repair yards",
  37=>"22|Clearance patrol wings|Citizenship hearings|Reconcile the security rolls with municipal lists|Inspect forged permits at transit hubs",
  38=>"12|Mutual coastal defence|Floating district law schools|Settle the franchise of the floating municipalities|Coordinate island artillery and rescue craft",
  39=>"21|Postal dispatch scouts|Public correspondence houses|Open an account for every travelling household|Protect post and relief packets in transit",
  40=>"11|Refugee convoy guards|Free family archives|Remove the last traces of inherited bondage|Resettle households still marked by old debts",
  41=>"30|School board engineer corps|The national examination|Open the entrance trials to former bonded families|Supply provincial schools with survey equipment",
  42=>"10|Polar shelter patrols|Winter heat markets|Keep the clearing house solvent through a mild winter|Restore district heating before exports",
  43=>"11|Canal bond escorts|Cantonal bank assemblies|End emergency trusteeship in three cantons|Guarantee freight for districts under receivership",
  44=>"20|Precision ranging wings|Public beam time ballots|Open the accelerator to the towns paying its bills|Secure power for scheduled experiments",
  45=>"30|Pressure salvage companies|Public drawing reviews|Correct the dome plans before the next inspection|Replace unsafe structural sections",
  46=>"32|Bridgehead reinforcement columns|Provincial works hearings|Connect the last isolated province to the grid|Prevent another collapse on the main crossing",
  47=>"31|Mobile town auxiliaries|Seasonal presidential processions|Reconcile rotation with the permanent cities|Escort migrating districts across their route",
  48=>"11|Relay shelter screens|League berth registers|Make good every wartime shelter guarantee|Expand civilian berths at the weakest relay",
  49=>"21|Ocean survey pickets|Itinerant laboratory sessions|Reunite the two passenger rolls at sea|Protect the laboratory on its island circuit",
  _=>"31|Territorial defence flotillas|District assemblies|Secure the continuity of the new settlements|Maintain supply links to new districts"};
 static int School(int id)=>Set(id+".School",Chronicle(id)[0]-'0',0,3);
 static int Constituency(int id)=>Set(id+".Caucus",Chronicle(id)[1]-'0',0,2);
 static int FieldCustom(int id,string field,int usual){
  if(field!="Land"&&field!="Reinforce")return usual;
  int school=School(id);
  return field=="Land"?school switch{1=>38,2=>62,3=>50,_=>usual}:school switch{1=>68,2=>48,3=>78,_=>usual};
 }
 static bool HeritageAction(GameState s,short o,int act,long[] x){
  if(act<4)return Adopt(s,o,act);
  // A government can shift its own parliamentary priority without
  // rewriting its cultural history or a unit's orders.
  x[NationalPriority]=act-4;return true;
 }
 const int NationalPriority=365;
 static int HomeBloc(long[] x)=>x[NationalPriority]>0?(int)x[NationalPriority]-1:Constituency((int)x[DoctrineId]);
 static void HeritagePage(GameState s,short o,long[] x,string[] a){
  int id=(int)x[DoctrineId];var lines=Chronicle(Set(id+".LocalHistory",0,0,1)==1?-1:id).Split('|');
  a[0]="NATIONAL REGISTER    /    "+OfficeName(x[Office]);
  a[1]="Charter orders";a[2]="Screen";a[3]="Raid";a[4]="Expedition";
  a[5]="Original priority";a[6]="Refinery priority";a[7]="Freight priority";a[8]="Naval priority";
  a[9]=s.Players[o].FactionName;
  a[10]="TRADITION     /     "+lines[1];
  a[11]="CULTURE     /     "+lines[2];
  a[12]="HISTORICAL AIM";a[13]=lines[3];
  a[14]="FOUNDING PROGRAMME";a[15]=lines[4];
  a[16]="Priority     /     "+("Refineries|Freight|Naval yards".Split('|')[HomeBloc(x)])+(x[NationalPriority]==0?"   (original)":"   (revised)");
  a[17]="Choosing a priority raises support for that caucus across districts.";
  a[18]="STANDING ORDERS";a[19]=StandingOrders(x);
  a[20]="Landing risk "+Doctrine(s,o,"Land",50)+"     Reinforcement "+Doctrine(s,o,"Reinforce",60)+"     Scouts "+Doctrine(s,o,"Scout",50);
  a[21]="Higher risk permits closer odds. Reinforcement favours early dispatch.";
  a[22]="Orders shape planning. They leave direct commands and ship ratings intact.";
 }
}
