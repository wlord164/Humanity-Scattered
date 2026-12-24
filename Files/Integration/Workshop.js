(()=>{
 if(!window.chrome?.webview||!location.search.includes('workshop=hs'))return;
 const web=window.chrome.webview,head=document.querySelector('header'),apply=document.createElement('button');
 head.querySelector('a').remove();head.querySelector('small').textContent='ORION   /   CAMPAIGN WORKSHOP';
 apply.className='action';apply.id='install';apply.style.cssText='margin-left:auto;padding:14px 22px';apply.textContent='Apply nation to ORION';head.append(apply);
 const note=document.createElement('div');note.style='color:#c3eeda;font:14px/1.5 Consolas;padding:12px 0';note.role='status';head.after(note);
 const text='Apply changes one nation at a time. Each change affects new campaigns. Use Roster history in the launcher to restore an earlier setup.';
 note.textContent=text;
 document.querySelector('footer small').textContent='HS  /  Separate campaign profile';
 let story=document.createElement('textarea');story.style='background:#080e10;color:#d9ebe5;border:1px solid #365048;width:100%;padding:10px;font:15px/1.5 Segoe UI;resize:vertical';story.rows=6;story.setAttribute('aria-label','Founding history');$('story').hidden=true;$('story').after(story);story.oninput=()=>act().story=story.value;
 const optionsPane=document.createElement('div');story.after(optionsPane);
 const controls=[];
 function section(name){let s=document.createElement('details'),summary=document.createElement('summary');summary.textContent=name;s.append(summary);optionsPane.append(s);return s}
 function field(parent,key,label,items,max){
 let block=document.createElement('label');block.textContent=label;
 let input=document.createElement(items?'select':'input');input.id='hs-'+key;
 if(items){input.add(new Option('Use charter default',''));for(let [val,caption] of Object.entries(items))input.add(new Option(caption,val))}
 else if(max){input.type='number';input.min=0;input.max=max;input.placeholder='Default'}
 else input.placeholder='Automatic';
 input.onchange=()=>{if(!input.checkValidity()){input.reportValidity();return}
 let d=act();if(!d.extra)d.extra={};if(!input.value.trim())delete d.extra[key];else d.extra[key]=input.value.trim();if(!Object.keys(d.extra).length)delete d.extra};
 controls.push([input,key]);block.append(input);parent.append(block)
 }
 const ident=section('Founding institutions and identity');
 field(ident,'gov','Government name');
 field(ident,'succession','Succession',{Elective:'Election',Hereditary:'Hereditary',CouncilChoice:'Council vote',Seniority:'Seniority',Appointed:'Appointment',Martial:'Military selection'});
 field(ident,'Origin','Origin',{LostColony:'Lost colony',Native:'Native rise',SeededBiogenesis:'Seeded biogenesis'});
 field(ident,'ShipPrefix','Ship prefix');
 field(ident,'ShipSet','Ship design',{Default:'Default',Shipset_2:'Aether',Shipset_3:'Forge',Shipset_4:'Nexus',Shipset_5:'Crucible',Shipset_6:'Meridian',Shipset_7:'Vanguard',Shipset_9:'Bulwark',Shipset_10:'Lumen'});
 field(ident,'PreferredPlanetType','Homeworld',{0:'Continental',1:'Ocean',2:'Desert',3:'Arctic',7:'Toxic',8:'Jungle'});
 field(ident,'RulerTrait','Leader trait',Object.fromEntries(['Warlord','Diplomat','Builder','Scholar','Zealot','Reformer','Tyrant','Beloved','Frail','Long-lived','Paranoid','Visionary'].map(x=>[x,x])));
 const legal=section('Opening laws');legal.insertAdjacentHTML('beforeend','<p>Economic coordination and state belief set their own laws above. Pick one starting law per remaining policy group.</p>');
 const branches={};for(const l of [{"Id":0,"Name":"Defensive Doctrine","Group":"war_doctrine"},{"Id":1,"Name":"Expansionist Doctrine","Group":"war_doctrine"},{"Id":2,"Name":"Closed Borders","Group":"borders"},{"Id":3,"Name":"Open Borders","Group":"borders"},{"Id":4,"Name":"Planned Economy","Group":"market"},{"Id":5,"Name":"Free Market","Group":"market"},{"Id":6,"Name":"Martial Law","Group":"civil_order"},{"Id":7,"Name":"Civil Liberties","Group":"civil_order"},{"Id":8,"Name":"Pure Science","Group":"science"},{"Id":9,"Name":"Applied Science","Group":"science"},{"Id":10,"Name":"State Religion Enforcement","Group":"faith"},{"Id":11,"Name":"Religious Freedom","Group":"faith"},{"Id":12,"Name":"Welcome Refugees","Group":"refugees"},{"Id":13,"Name":"Turn Away Refugees","Group":"refugees"},{"Id":14,"Name":"Civilian Focus","Group":"economic_focus"},{"Id":15,"Name":"Military Focus","Group":"economic_focus"},{"Id":16,"Name":"Balanced","Group":"economic_focus"},{"Id":17,"Name":"Planetary Specialization Mandates","Group":"specialization"},{"Id":18,"Name":"Circular Economy","Group":"circular"},{"Id":19,"Name":"Shield Boosting","Group":"military_stance"},{"Id":20,"Name":"Engine Overdrive","Group":"military_stance"},{"Id":21,"Name":"AI Targeting Algorithm","Group":"military_stance"},{"Id":22,"Name":"Evasive Tactics","Group":"military_stance"},{"Id":23,"Name":"Defensive Planning","Group":"military_stance"},{"Id":24,"Name":"Territory Guarding","Group":"military_stance"},{"Id":25,"Name":"Expansion","Group":"diplomatic_stance"},{"Id":26,"Name":"Isolationist","Group":"diplomatic_stance"},{"Id":27,"Name":"Research Focus: Sciences","Group":"research_focus"},{"Id":28,"Name":"Research Focus: Engineering","Group":"research_focus"},{"Id":29,"Name":"Research Focus: Civics","Group":"research_focus"},{"Id":30,"Name":"Artificial Intelligence Research","Group":"ai_research"},{"Id":31,"Name":"Bio Tech Research","Group":"biotech_research"},{"Id":32,"Name":"Robotic Tech Research","Group":"robotic_research"},{"Id":33,"Name":"Research Subsidies","Group":"research_subsidies"},{"Id":34,"Name":"Resettlement","Group":"resettlement"},{"Id":35,"Name":"Migrations","Group":"migrations"},{"Id":36,"Name":"General Basic Income","Group":"basic_income"},{"Id":37,"Name":"Stagnate Population Growth","Group":"population_growth"},{"Id":38,"Name":"Encourage Population Growth","Group":"population_growth"}])if(!['market','faith'].includes(l.Group))(branches[l.Group]??={})[l.Id]=l.Name;
 for(let [g,o] of Object.entries(branches))field(legal,'law_'+g,g.replaceAll('_',' '),{...o,none:'No extra law'});
 const res=section('Opening stockpiles and population');
 for(let k of ['Energy','Minerals','Alloys','Food','Science','Pops','Happiness'])field(res,'Starting'+k,k,null,k==='Pops'?100:k==='Happiness'?1000:1000000);
 const traditions=section('National traditions');
 field(traditions,'School','Ground doctrine',{0:'Balanced',1:'Screen approaches',2:'Seize the initiative',3:'Reinforce early'});
 field(traditions,'Caucus','Parliamentary priority',{0:'Refineries',1:'Freight',2:'Naval yards'});
 const priorities=section('AI priorities');priorities.insertAdjacentHTML('beforeend','<p>0 to 1,000. Blank fields follow the charter.</p>');
 for(let k of ['AiMilitaryFocus','AiExpansionFocus','AiEconomyFocus','AiTechFocus','AiDiplomacyFocus','AiTreachery','AiRiskTolerance','AiTradeAppetite','Aggressiveness','Curiosity','Greed'])field(priorities,k,k.replace(/^Ai/,'').replace(/([a-z])([A-Z])/g,'$1 $2'),null,1000);
 const oldSelect=select;select=i=>{oldSelect(i);for(let [el,key] of controls)el.value=act().extra?.[key]??"";story.value=act().story;note.textContent=text};
 const base=marks.length;
 web.addEventListener('message',({data})=>{
 if(data.type==='init'){
 for(let [key,item] of Object.entries(data.saved)){
 const d=item.design;
 for(let l of d.layers)if(l.imported){
 if(!/^data:image\/(svg\+xml|jpeg|png|webp);base64,[\w+/=]+$/.test(l.imported))throw new Error('Invalid artwork format');
 l.mark=marks.push(['Imported art','<image x="-50" y="-50" width="100" height="100" href="'+l.imported+'"/>'])-1;
 }
 drafts[Number(key)]=d;
 }
 for(let b of $('list').children)b.replaceChildren();
 select(data.slot);$('list').children[active].scrollIntoView({block:'nearest'});web.postMessage('loaded');
 }else{apply.disabled=false;note.textContent=data.message;note.style.color=data.ok?'#baffce':'#ffbc9d'}
 });
 apply.onclick=async()=>{
 apply.disabled=true;
 try{
 for(const [el] of controls)if(!el.reportValidity()){apply.disabled=false;return}
 const d=structuredClone(act()),slot=active;
 const xml=art(d),im=new Image();im.src='data:image/svg+xml;charset=utf-8,'+encodeURIComponent(xml);await im.decode();
 const c=document.createElement('canvas');c.width=c.height=256;let w=Math.min(256,256*d.ratio),h=w/d.ratio;c.getContext('2d').drawImage(im,(256-w)/2,(256-h)/2,w,h);
 for(let l of d.layers){delete l.imported;if(l.mark>=base)l.imported=marks[l.mark][1].match(/href="([^"]+)"/)[1]}
 note.textContent='Validating with ORION…';web.postMessage(JSON.stringify({slot,reset:JSON.stringify(d)===JSON.stringify(standard(slot)),design:d,png:c.toDataURL().split(',')[1]}));
 }catch(e){apply.disabled=false;note.textContent=e.message}
 };
 web.postMessage('ready');
})();
