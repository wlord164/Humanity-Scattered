using System;
using System.Collections.Generic;
using Core.Simulation;

public static partial class Navy {
 static int[] ForeignList(GameState s,short o){
  var table=Galaxy(s.CombatControl);
  if(table.TryGetValue(Key(KnownStates,o),out var saved))return saved;
  var ids=new List<short>();
  foreach(short id in s.Players.Keys)if(Met(s,o,id))ids.Add(id);
  ids.Sort();int[] targets=new int[ids.Count];
  for(int j=0;j<ids.Count;j++)targets[j]=ids[j];return targets;
 }
 static short Counterpart(GameState s,short o,string[] a,int key){
  int[] ids=ForeignList(s,o);
  if(ids.Length==0){a[27]="0";a[29]="-1";a[9]="No contact yet.";return -1;}
  int pos=(key%ids.Length+ids.Length)%ids.Length;
  a[27]=pos.ToString();a[29]=ids[pos].ToString();
  short to=(short)ids[pos];a[9]=(pos+1)+" / "+ids.Length+"    "+s.Players[to].FactionName+"   (#"+to+")";return to;
 }
 static void ForeignPage(GameState s,short o,int p,int key,bool support,string[] a){
  short to=Counterpart(s,o,a,key);
  var r=Agenda(s,o);int h=s.planetStore.HexIndex[p];var claim=PetitionOf(s,o,h);
  a[0]=support?"FOREIGN AID AND GUARANTEES":"PEACE CONFERENCE";
  if(support){
   if(to<0)return;
   var bond=Promise(s,o,to);var back=Promise(s,to,o);
   a[1]="Guarantee";a[2]="Supply proxy";
   a[10]="Post 48 energy for 30 months. An attack releases it to the defender.";
   a[11]="Unused deposits return at expiry. A country at war needs direct aid.";
   a[12]="Pledged "+(bond?[1]??0)+"     Paid "+(bond?[4]??0)+"     Received "+(back?[4]??0);
   a[13]="Ticks until renewal "+Math.Max(0,(bond?[5]??0)-s.GameTick);
   a[14]="PROXY SUPPORT     /     Transfer 20 alloy to a belligerent every 6 months.";
   a[15]="The recipient must be at peace with us. Its enemies may turn against us.";
   a[16]="Alloy delivered "+(bond?[3]??0)+"     Next shipment in "+Math.Max(0,(bond?[2]??0)-s.GameTick)+" ticks";
   a[18]="Guarantees supply money. A defensive alliance can call fleets to war.";
   a[19]="To negotiate a defence pact, use the conference page.";
   return;
  }
  if(to>=0){
   a[1]="File claim";a[2]="Offer alliance";a[3]="Ultimatum";a[4]="Ceasefire";a[5]="Seek cession";a[6]="Reparations";
  }
  a[10]="System "+h+"   /   "+(claim==null?"No petition":claim[0]==1?"Your claim is open":"Awarded to #"+(claim[4]-1));
  a[11]="Claim 18 energy. Select the owner of this surveyed system.";
  a[12]="Ultimatum requires a transferable claim. Refusal leaves title unchanged.";
  a[13]="Cession requires a claim, full conquest and unanimous signatures.";
  a[14]="Ceasefire restores title. Reparations ask 3 energy monthly for a year.";
  a[15]="War leaders propose. All members vote. Peace sets a ten-year truce.";
  if(r==null){a[17]="No conference in progress.";return;}
  a[17]="OFFER #"+r[12]+"     /     "+PaperName(r[0]);
  a[18]="#"+r[1]+" asks #"+r[2]+"   /   "+(r[0]==2||r[0]==4?"System "+s.planetStore.HexIndex[r[3]]+" to #"+r[1]:"No territory changes");
  a[19]="Delegations "+r[13]+"     Your record     /     "+("Awaiting vote|In favour|Against|Signed|Rejected|Lapsed".Split('|')[r[6]]);
  if(r[6]<3)a[20]="Decision due in "+Math.Max(0,r[4]-s.GameTick)+" ticks.";
  if(r[6]==0&&r[4]>=s.GameTick){a[7]="Sign";a[8]="Reject";a[28]+="."+r[12];}
  if(r[6]==3&&r[0]==5)a[21]="See peace obligations for payments, arrears and enforcement.";
 }
 static void PublishDiplomacy(GameState s,GameState dst){
  var book=Galaxy(dst.CombatControl);
  foreach(short o in s.Players.Keys)if(Eligible(s,o)&&!s.Players[o].IsAI){
   var peers=ForeignList(s,o);book[Key(KnownStates,o)]=peers;
   foreach(int id in peers)book[Key(ServiceView,id,o)]=NetworkSummary(s,o,(short)id);
  }
  foreach(var q in Galaxy(s.CombatControl)){
   int kind=(int)(q.Key>>48);
   if(kind==Assignment||kind==FieldDispatch){
    short viewer=(short)(q.Key>>32);
    if(Eligible(s,viewer)&&!s.Players[viewer].IsAI)book[q.Key]=(int[])q.Value.Clone();
    continue;
   }
   if(kind!=Assurance&&kind!=Delegation&&kind!=Petition)continue;
   short owner=(short)(kind==Delegation?(int)q.Key:q.Key>>32);
   if(Eligible(s,owner)&&!s.Players[owner].IsAI||kind==Assurance&&Eligible(s,(short)q.Key)&&!s.Players[(short)q.Key].IsAI)
    book[q.Key]=(int[])q.Value.Clone();
  }
 }
}
