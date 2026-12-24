using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Collections.Generic;
partial class Forge {
 static JsonObject Hearing(string id,int faction,int day,int cooldown,string title,string detail,string[] answers,string[] previews){
  var copy=Read(Data+"/hs_review.json").AsObject();copy["id"]=id;
  var entry=copy["entry"];entry["trigger"]["tick"]=day;
  if(faction>=0)entry["faction_id"]=faction;else entry.AsObject().Remove("faction_id");
  if(cooldown==0){entry["repeat"]="once_per_empire";entry.AsObject().Remove("cooldown_ticks");}else entry["cooldown_ticks"]=cooldown;
  var step=copy["steps"]["agenda"];step["title"]=title;step["text"]=detail;
  JsonArray options=new();
  for(int j=0;j<answers.Length;j++)options.Add(new JsonObject{{"id","reply"+j},{"text",answers[j]},{"preview",previews[j]},{"next","close"}});
  step["choices"]=options;step["fallback"]="reply"+(answers.Length-1);
  copy["steps"]["close"]["title"]="Entered in the minutes";copy["steps"]["close"]["text"]="The secretary recorded the decision.";
  return copy;
 }
 static void Archive(){
  var cases=File.ReadAllLines(Data+"/Accords.tsv");var beliefs=File.ReadAllLines(Data+"/Conscience.tsv");
  if(cases.Length!=50||beliefs.Length!=8)throw new InvalidDataException("Incomplete national register");
  var previews=new[]{"Appropriate 60 energy. Review the result in six months.","Preserve cash. Risk a loss of confidence at review."};
  for(int j=0;j<50;j++){
   string[] row=cases[j].Split('|');int other=int.Parse(row[1]);
   if(row.Length!=6||int.Parse(row[0])!=j||other==j||int.Parse(cases[other].Split('|')[1])!=j||cases[other].Split('|')[2]!=row[2])throw new InvalidDataException("Disputed archive "+j);
   string id="hs_accord_"+j;
   Write(Out("Events/"+id+".json"),Hearing(id,j,240+60*(j%5),0,row[2],row[3]+"\nA settlement costs 60 energy. A six-month review follows either decision.",new[]{row[4],row[5]},previews));
  }
  for(int j=0;j<8;j++){
   string[] row=beliefs[j].Split('|');string id="hs_conscience_"+j;
   Write(Out("Events/"+id+".json"),Hearing(id,-1,1180,0,row[0]+" / petition",row[1]+"\nThe appropriation costs 60 energy.",new[]{row[2],row[3]},previews));
  }
  string[] issues={
   "Lost cargo|An assigned freighter has been lost. The families want a public search and compensation.|Finance the search|Close the manifest",
   "The defence clause|A defence pact is active while your ships are engaged. The foreign office asks for a liaison mission.|Send the naval delegation|Limit cooperation",
   "A berth for evacuees|Migration partners report a shortage of berths during the fighting. Civilian carriers request an indemnity.|Underwrite passage|Keep the berths in reserve",
   "An uncertain succession|The outgoing administration left unfinished targets. Legislators want the figures made public.|Audit the previous budget|Seal the committee record",
   "The night shift|Alloy demand has overtaken output. Maintenance workers want an overtime guarantee.|Fund the maintenance crews|Reject the claim"};
  for(int j=0;j<issues.Length;j++){
   var row=issues[j].Split('|');string id="hs_pressure_"+j;
   Write(Out("Events/"+id+".json"),Hearing(id,-1,180,1440,row[0],row[1]+"\nCost 60 energy. A review follows in six months.",new[]{row[2],row[3]},previews));
  }
  Write(Out("Events/hs_breach.json"),Hearing("hs_breach",-1,0,1,"Boarding alarm","[HS/breach]",new[]{"Seal bulkheads","Surrender","Scuttle ship","Standing orders"},new[]{"Double the guard. Weapons cycle more slowly.","Hand over the ship. Surviving personnel become prisoners.","Destroy the hull and deny salvage of an intact vessel.","Continue under existing orders."}));
  Write(Out("Events/hs_watch.json"),Hearing("hs_watch",-1,90,720,"Operations watch","[HS/watch]",new[]{"Next colony","Previous colony","Dismiss","Cycle fleet doctrine","Cycle sensors","Fleet supplies","Convoy policy","Divert here"},new[]{"Review the next settlement.","Review the previous settlement.","Close this report.","Charter, Screen, Raid or Expedition. Direct orders take priority.","Passive, active, silent, jam, decoys, filter. Battle energy per month is 0, 3, 0, 6, 4, 3.","Toggle routine replenishment or reserve scarce stores for critical shortages.","Wait or divert to the capital after three blocked reports.","Redirect the indicated independent shipment to the selected colony. Escorted forces keep their orders."}));
  Write(Out("Events/hs_muster.json"),Hearing("hs_muster",-1,600,1440,"Naval service register","[HS/muster]",new[]{"Next / Promote","Back / Rotate","Filter / Ground","Command options","File the report"},new[]{"Browse the next hull.","Return to the previous record.","All ships, veterans, losses, command ships and rescue crews.","Cycle command, crew, deck plan, recovery and browsing. Deck orders apply to the selected hull during a breach.","The register returns in two years."}));
 }
}
