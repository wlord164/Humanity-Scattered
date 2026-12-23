// Humanity Scattered. Vector drawing coordinates are relative to an emblem's centre.
function designStandards(marks) {
const G='#ffce50', W='#fff9e9', R='#b70f2c', K='#141924', B='#122c58', I='currentColor', Teal='#006855';
const seq=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join(''),
grp=(body,tf='',fill=I)=>'<g transform="'+tf+'" fill="'+fill+'" color="'+fill+'">'+body+'</g>',
at=(m,x,y,s=1,r=0,ink=I)=>grp(m,'translate('+x+' '+y+') rotate('+r+') scale('+s+')',ink),
pair=m=>m+grp(m,'scale(-1 1)'),
p=(d,f=I,stroke='none',weight=0)=>'<path d="'+d+'" fill="'+f+'" stroke="'+stroke+'" stroke-width="'+weight+'" stroke-linejoin="round"/>',
ln=(d,c,w)=>p(d,'none',c,w),
disc=(r,f=I,x=0,y=0)=>'<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+f+'"/>',
circle=(r,c=I,w=1)=>'<circle r="'+r+'" fill="none" stroke="'+c+'" stroke-width="'+w+'"/>',
ico=(id,width,x=0,y=0,color=I,angle=0)=>at(grp(p(artwork[id].p[0]),'translate(-256 -256)'),x,y,width/474,angle,color),
point=(a,r)=>[+(r*Math.sin(a*Math.PI/180)).toFixed(2),+(-r*Math.cos(a*Math.PI/180)).toFixed(2)],
sun=(n,r1,r2,fill=I,x=0,y=0)=>at(p('M'+Array.from({length:n*2},(_,i)=>point(i*180/n,i%2?r2:r1)).join('L')+'Z'),x,y,1,0,fill),
st=(x,y,r,f=I)=>sun(5,r,r*.39,f,x,y),
stars=(n,r,size,f=I,a=0,arc=360)=>seq(n,i=>st(...point(a+i*arc/(arc===360?n:n-1),r),size,f)),
wheel=(n,rad,thick,c=I)=>circle(rad,c,thick)+seq(n,i=>at(p('M-2 -'+(rad-1)+'h4l.35 -8h-4.7Z'),0,0,1,i*360/n,c)),
orbit=(r,rot,c=I)=>'<ellipse rx="'+r+'" ry="'+(r*.31)+'" transform="rotate('+rot+')" stroke="'+c+'" stroke-width="1.4" fill="none"/>',
tip=(x,y,rot,f=I)=>at(p('M0 0 Q-4 -4 0 -12 Q4 -4 0 0Z'),x,y,1,rot,f);
function branches(kind='laurel',colour=I){
 let grain=kind==='wheat',arm=ln('M9 44C-13 39 -38 30 -38 -2Q-38 -26 -15 -37',I,1.55);
 const count=grain?17:11;
 arm+=seq(count,i=>{
 const t=i/(count-1),a=-164+t*128,[x,y]=point(a,38.3),sz=.8+.24*Math.sin(t*Math.PI);
 let leaf=grain?p('M0 0Q-4 -4 0 -9Q4 -4 0 0Z')+ln('M0 -6V-13',I,.48):p('M0 0C-5 -5 0 -10 0 -13C3 -7 4 -4 0 0Z');
 return at(at(leaf,0,0,1,-36)+at(leaf,0,0,.86,36),x,y+1,sz,90+a)
 });return grp(pair(arm),'',colour)
}
function ribbon(c,shade){
 return pair(p('M-21 33L-40 27L-37 34L-42 37L-24 42L-18 38Z',c,shade,.65)+p('M-25 33L-24 42L-16 39Z',shade))+p('M-25 32Q0 40 25 32L24 39Q0 46 -24 39Z',c,shade,.6)+ln('M-19 36Q0 41 19 36',shade,.65)
}
function crown(w,x,y,b=R,metal=G){
 const c=p('M-30 7C-47 -10 -31 -24 -13 -16L0 -25L13 -16C31 -24 47 -10 30 7L26 18H-26Z',b,metal,2)+pair(ln('M-28 5Q-45 -30 -2 -19Q-14 -15 -10 3M-27 3C-25 -10 -14 -4 -12 2',metal,3)+disc(3,metal,-35,-5)+disc(2,metal,-30,-16)+disc(2,metal,-22,-20))+ln('M0 -24V5',metal,4)+sun(8,7,3,metal,0,-28)+p('M-35 -4L-22 6 -15 -4 -7 5 0 -7 7 5 15 -4 22 6 35 -4 28 14H-28Z',metal)+p('M-28 11Q0 7 28 11V17Q0 13 -28 17Z',b,metal,1.5)+seq(7,i=>disc(1.45,W,(i-3)*8,11.5+.21*(i-3)**2));return at(c,x,y,w/76)
}
function shield(fill,charge,outline=G){
 const sh='M-23 -21Q-10 -18 0 -23Q10 -18 23 -21V-1Q23 19 0 29Q-23 19 -23 -1Z';
 return p(sh,fill,outline,2)+at(ln(sh,outline,.85),0,.3,.88)+charge
}
function arms(id,base,animal,crest,colour=I){
 return crown(29,0,-32,base,colour)+pair(at(ico(animal,35,0,0,colour),-31,5,1,-9))+at(shield(base,ico(id,30,0,1,colour),colour),0,2,.86)+ribbon(colour,base)+crest
}
function med(id,field,ink,frame='laurel',top=true){
 return branches(frame,ink)+disc(28,field)+circle(28,ink,1.4)+circle(25.6,ink,.75)+ico(id,36,0,0,ink)+(top?st(0,-36,8,ink):'')
}
function labour(id,back=R,tint=I,fringe='wheat'){
 return branches(fringe,tint)+sun(23,29,16,tint,0,5)+disc(21,back,0,3)+ico(id,30,0,3,tint)+st(0,-32,10,tint)+ribbon(tint,back)
}
function imperial(c=I){
 const wing=p('M-3 -10Q-15 -16 -47 -22L-41 -14L-18 -6L-43 -11L-37 -4L-18 1L-38 0L-31 7L-16 8L-31 11L-24 16L-12 12L-21 20L-15 23L-5 12Z',c)+ln('M-7 -10L-36 -18',K,.9);
 return pair(wing)+p('M-6 9L-15 30L-7 26L0 35L7 26L15 30L6 9Z',c)+p('M-5 -7Q-14 -17 -11 -24L-17 -22Q-15 -30 -6 -28L2 -26L-1 -24L8 -8Z',c)+disc(1,K,-9,-25)
}
const bind=(x,y,r=0)=>at(p('M-6 -30H6V30H-6Z')+seq(4,i=>ln('M'+(-4.5+i*3)+' -29v58',K,.65))+p('M-3 -38Q9 -38 19 -30L17 -12Q8 -17 0 -17Z')+ln('M-7 -13H7M-7 -9H7M-7 13H7M-7 9H7',K,1.8),x,y,1,r);
const templates=[];
function add(n,layout,ratio,colors,x,y,size,name,body){templates[n]={layout,ratio,colors:colors.split(' ').map(v=>'#'+v),x,y,size,mark:marks.length};marks.push([name,body,'National arms'])}
// The original USR record and emblem stay intact.
add(2,19,1.8,'ae0c2d fff3db 086f57 ffd451',31,39,69,'Labour • rose and wheat',labour(47,'#ae0c2d'));
add(3,3,1.85,'153d73 08254d fffbed 112c57',17,50,52,'Maritime unions • handshake',branches('laurel')+ico(2,34,0,-4)+at(ico(40,14),0,25,1,45)+stars(3,30,3.6,I,-17,34));
add(4,11,1.65,'193f81 ffffff bd1937 193f81',50,50,70,'Federal republic • charter',branches('laurel')+ico(28,40,0,1)+stars(3,28,3.4,R,-17,34)+ribbon(B,W));
add(5,0,1.67,'411456 522a70 f9d22c fdd25c',50,51,88,'Crowned griffins of Aurelia',arms(16,'#7b062c',3,stars(2,40,4,I,-56,112)));
add(6,13,1.7,'214b78 ffffff 214b78 0d3c70',50,50,45,'Technocracy • atom and gear',wheel(16,37,5)+ico(93,59)+disc(4,'#be152e'));
add(7,17,1.75,'012c50 ffc346 fff4de ffd572',57,47,72,'Merchant fleet • galley',ico(4,57,0,1)+stars(5,39,4,I,-55,110)+at(marks[51][1],0,38,.21));
add(8,5,1.65,'007148 172220 f8ce4e fff8df',24,30,45,'Agrarian communes • roots',ico(99,58,0,2)+circle(41,I,1.6)+pair(disc(2.4,I,-35,0)));
add(9,0,1.9,'055a4f ffffff 125540 f3cd68',50,50,80,'Mithaq • sanctuary seal',sun(24,43,34)+disc(32,'#055a4f')+circle(29.5,I,1)+at(marks[36][1],0,0,.47));
add(10,14,1.62,'471533 f6e7c7 b4974a fff0ce',18,48,49,'Synod • book and arch',at(marks[36][1],0,-12,.41)+ico(68,55,0,25)+stars(3,39,4,I,-22,44));
add(11,1,1.6,'c24c15 ffe9b3 941635 8c1a26',50,50,30,'Seon • blossom of silence',ico(45,86)+disc(10,'#ffe9b3')+disc(6));
add(12,18,1.9,'01594c f8da94 112f53 fff8e7',16,50,40,'Mizan • justice and shelter',ico(56,56,0,5)+at(marks[36][1],0,-30,.2)+pair(ico(27,20,-32,27,I,-15)));
add(13,11,1.67,'661431 f8dca8 661431 741435',50,50,72,'Caelum • keys of passage',branches()+at(marks[28][1],0,4,.49)+sun(9,9,4,I,0,-33)+disc(4,I,0,12)+ribbon('#741435','#f8dca8'));
add(14,5,1.67,'232d56 b53520 ebc249 fbecce',23,32,49,'Orani • three voices',circle(38)+circle(34,I,2)+at(marks[39][1],0,-2,.61)+seq(18,i=>disc(1.5,I,...point(i*20,42))));
add(15,19,1.85,'842739 ffc744 e08721 ffc958',50,40,67,'Vedara • living seed',pair(ico(27,29,-33,12,I,24))+at(marks[37][1],0,-1,.48)+st(0,-36,6)+ribbon(I,'#842739'));
add(16,2,1.7,'0d4a70 fffbea 008370 025d64',50,50,50,'Suhail • stellar covenant',sun(16,45,36)+disc(31,'#fffbea')+at(marks[36][1],0,0,.53));
add(17,13,1.65,'004632 edbd3f 841427 0f322a',50,51,48,'Royal lion of Regulus',ico(44,60,0,11)+at(ico(50,33),1,-32,1,8));
add(18,0,1.56,'f2b333 e1831c a61525 08284c',49,50,82,'Tianyuan • celestial dragon',ico(82,77,-6,3)+disc(9,'#aa1830',29,-22)+sun(12,16,12,'#aa1830',29,-22)+disc(6,'#f2b333',29,-22));
add(19,15,1.67,'8c1730 edbf53 063944 ffe19e',50,50,60,'Zafir • palace standard',crown(62,0,-3,'#811729',I)+pair(ico(27,27,-22,29,I,-33))+sun(8,6,2,I,0,33));
add(20,11,1.85,'a60d37 fff9df a60d37 982037',50,52,83,'Bellatrix • royal swans',arms(48,'#f8eaca',74,''));
add(21,1,1.72,'1b3765 ffffff e0a333 15325c',50,50,83,'Ducal arms of Corvinia',at(shield(B,ico(79,28,0,0,W),G),0,1,1.08)+crown(35,0,-35,R)+ribbon(B,G)+pair(ico(27,24,-35,13,I,34)));
add(22,17,1.67,'014970 e8ac43 b22642 ffbf32',56,50,75,'Amara • kingdoms of the sun',ico(95,72)+stars(12,44,3.3));
add(23,3,2,'07395d 0b7183 e5be52 142d55',16.5,50,48,'Royal navy • crowned anchor',at(ico(40,47),0,10,1,45)+crown(36,0,-30,'#e5be52',I)+pair(st(-33,-4,6)));
add(24,0,1.8,'152954 fce1b0 063644 f5edcc',51,50,85,'Polaris • northern hart',branches()+ico(58,50,0,7)+sun(8,12,4,G,0,-28)+ribbon('#bccad4',B));
add(25,19,2,'bb0925 ffffed 2b5480 ffda43',20,34,55,'State socialism • hammer and sickle',ico(1,64,0,7)+st(0,-34,9));
add(26,3,1.7,'017451 181d23 c31930 ffd54a',16.5,50,49,'Liberation • broken chain',at(ico(92,66),0,7,1,-45)+st(0,-32,10));
add(27,12,1.9,'ae0b23 fffdce 124579 f4c23c',50,50,72,'People’s federation • mountain and grain',disc(44,'#124579')+branches('wheat')+ico(69,44,0,1,W)+st(0,-31,9)+ribbon(I,'#9a1225'));
add(28,11,1.5,'990e27 fff6df 171b23 ad0b26',50,50,67,'Council socialism • fist and rose',branches('wheat')+ico(41,36,0,9)+ico(47,23,0,-21)+ribbon(I,'#fff6df'));
add(29,5,1.8,'b61029 1c1e22 b61029 fff4df',25,31,48,'Libertarian socialism • circled A',ico(0,81));
add(30,0,1.9,'9e142b 0b2136 f6f6eb ffd945',50,50,80,'Revolution • union of labour',branches()+st(0,-34,9)+ico(2,38,0,12)+at(ico(19,15),0,-13,1,-45)+pair(seq(4,i=>at(p('M-1 -22L0 -31 1 -22Z'),0,4,.92,-23-i*11)))+ribbon(I,'#9e142b'));
add(31,17,1.7,'1b2025 f5eaca c42730 f9de91',57,49,73,'Syndicalism • hammer and cog',branches('wheat')+ico(53,50,0,1)+stars(3,34,4.2,I,-16,32)+ribbon(R,I));
add(32,0,2,'c3152b ffcb25 c3152b ffce42',19,31,55,'Workers’ republics • raised fist',ico(91,51,-1,4)+stars(10,40,5,I,-140,280));
add(33,14,1.7,'18202b f9edcf 9b1629 f6d382',18,50,54,'Invicta • consular fasces',branches()+at(bind(-3,0,0),-3,5,.76)+st(0,-33,6));
add(34,1,1.75,'16191c fcf6e5 a51527 171b23',50,50,80,'Castor • industrial eagle',seq(16,j=>at(imperial(W),...point(j*22.5,1.55)))+imperial()+disc(1.1,W,-9,-25)+at(shield('#901324',ico(54,28,0,1,W),G),0,7,.44));
add(35,0,1.7,'7c1728 f9f0d0 1c2330 f5d886',50,49,85,'Arcturus • eagle standard',ico(39,77,0,4)+at(shield(K,st(0,1,14,G),G),0,12,.343)+stars(3,36,4,I,-20,40));
add(36,0,1.65,'fff9dc 0b2844 ffad35 9d102a',50,50,71,'Hikari • imperial sunburst',sun(30,46,31)+disc(27,'#fff9dc')+ico(97,38,1,1));
add(37,13,1.67,'1a2634 d39a38 94132a 182333',50,50,48,'Aquila • guilds and state',ico(11,42,0,2)+branches()+st(0,-33,7));
add(38,5,1.8,'1c3449 11161e b21f30 fff6d4',25,31,47,'Achernar • sword guard',ico(60,80)+sun(6,9,4,R,0,5));
add(39,11,1.96,'004b8b ffffff 004b8b 185699',50,50,77,'Federalism • dove of the provinces',stars(13,41,5)+ico(18,52));
add(40,14,1.8,'00654f fff7de 00786a fbe4aa',18,50,53,'Parliament • law and scales',ico(56,44,0,-6)+ico(68,38,0,31)+st(0,-35,6));
add(41,2,1.77,'7b174e fffaef 7b174e 8d174b',50,50,55,'Civil liberty • torch of Novalis',branches()+at(ico(19,51),0,1,1,-45)+stars(3,37,4.4,I,-17,34));
add(42,12,1.75,'007246 fffaef f2ca53 005131',50,50,27,'Alnair • book and pen',ico(28,61)+pair(ico(27,21,-38,22,I,10)));
add(43,3,1.87,'122753 218095 f9faff 0e386a',18,50,47,'Boreal pact • polar bear',ico(21,58,0,5)+sun(8,9,3,I,4,-32));
add(44,17,1.75,'5d1931 efc369 fffad8 f6cc67',55,48,71,'Argentum • cantonal treasury',stars(9,41,4.5)+ico(38,54));
add(45,15,1.65,'112551 cea441 112551 ffd667',50,50,60,'Minerva • academy owl',ico(52,49,0,2)+pair(ico(27,26,-35,15,I,14))+stars(3,35,4.4,I,-23,46));
add(46,2,1.9,'054f67 ffffff 038780 0b5365',50,50,54,'Civic science • atomic orbits',ico(93,55)+circle(35,I,1.45)+seq(12,i=>disc(2.2,I,...point(i*30,40))));
add(47,19,1.85,'202b40 f1c660 a52229 f7c248',50,41,72,'Planned industry • planetary gear',wheel(18,37,5)+ico(73,49,0,5)+stars(3,25,3,I,-34,68));
add(48,5,1.7,'065842 183359 f4b629 fff6d3',22,32,46,'Solis • dawn over the commonwealth',ico(76,70)+st(0,-4,7));
add(49,0,1.75,'0a3451 edc350 ffffff fdf8e7',50,49,75,'Deneb • merchant port',ico(17,45,2,-2)+pair(ico(27,24,-36,20,G,18))+st(0,-35,6,G));
add(50,16,1.82,'046594 ffffee 092f59 fffada',50,50,62,'Pelagus • sea and stars',ico(74, 45,0,6)+stars(5,29,4.5,I,-50,100));

const extras=[
['Syndicalism • industrial wreath',branches('wheat')+ico(36,47,0,2)+st(0,-32,8)],
['Social democracy • rose in gear',wheel(16,40,4)+ico(47,52)],
['Communism • Soviet wreath',branches('wheat')+ico(1,46,0,0)+st(0,-31,8)],
['Agrarian socialism',branches('wheat')+ico(13,40,0,4)+st(0,-32,8)],
['Cooperative • solidarity',stars(9,40,5)+ico(2,52)],
['Revolutionary socialism',branches()+ico(91,42)+st(0,-32,8)],
['Liberty • broken chains',sun(22,44,29)+disc(27,K)+ico(92,39)],
['Republic • constituent assembly',branches()+ico(65,45)+st(0,-32,8)],
['Neutrality • dove and olive',branches()+ico(18,46)],
['Corporate state • fasces',bind(-3,0,0)],
['Royal court • gold crown',crown(90,0,8,'#9c1931',I)],
['State eagle',imperial()],
['Industrial socialism',at(ico(53,55),0,6)+st(0,-32,10)],
['Cooperatives • beehive',branches('wheat')+ico(10,39)],
['Internationalism',branches()+ico(66,45)+stars(3,33,4,I,-22,44)],
['Classic laurel wreath',branches()],['Ears of wheat',branches('wheat')],
['Star garland',stars(12,40,7)],['Crowned shield',shield(K,st(0,1,16),I)+crown(32,0,-30,R,I)]
];
extras.forEach(([n,m])=>marks.push([n,m,'Ideologies']));
artwork.forEach(({n},i)=>{if([9,14,20,25,33,51,57,66,87,94].includes(i))return;let title=n.split('/')[1].replaceAll('-',' ');marks.push([title[0].toUpperCase()+title.slice(1),ico(i,86),'Silhouettes'])});
// Political symbol library. Emblems inherit the active ink unless a second enamel is specified.
const hammer=p('M-17 -24L-7 -31H17V-19H-17ZM-3 -19H3V32H-3Z'),
pick=p('M-25 -15Q-12 -33 24 -23L26 -17Q-4 -23 -25 -10ZM-3 -23H3V34H-3Z'),
blade=p('M0 -44L4 -35V17H14V21H3V31L6 34L0 38L-6 34L-3 31V21H-14V17H-4V-35Z'),
crossed=(a,b)=>at(a,0,0,1,-43)+at(b,0,0,1,43),
quill=ico(78,53),spade=p('M-3 -30H3V10H11V24L0 34 -11 24V10H-3ZM-8 -34H8V-28H-8Z'),
pen=p('M-3 31H3V-6L7 -10L0 -36L-7 -10L-3 -6Z'),
torch=at(ico(19,55),0,0,1,-45),
bolt=p('M3 -43H22L4 -8H18L-14 43L-4 7H-18Z'),
sprocket=m=>wheel(18,39,5)+m,laurel=m=>branches()+m,grain=m=>branches('wheat')+m,
wings=m=>pair(p('M-48 -20L-19 -13V-7L-42 -12ZM-40 -8L-19 -3V3L-33 0ZM-31 4L-19 7V13L-25 11Z'))+m,
sunseal=(m,back=K)=>sun(24,45,31)+disc(27,back)+m,
starfield=(m,back=K)=>st(0,2,48)+disc(23,back)+m,
league=m=>stars(12,40,5)+m,
support=m=>pair(ico(27,34,-26,19,I,28))+m,
circleSeal=m=>circle(42,I,2)+circle(38,I,1)+m,
orbitSeal=m=>orbit(46,-38)+orbit(46,38)+m,
column=m=>ico(34,37,0,17)+m,
waves=m=>at(marks[51][1],0,27,.36)+m,
shielded=(m,col=K)=>at(shield(col,m,I),0,-4,1.46),
guard=m=>ico(59,78)+disc(24,K)+m,
party=m=>st(0,-35,9)+m,
tower=m=>ico(72,43,0,15)+m,
civic=m=>ico(68,40,0,22)+m,
crowned=m=>crown(39,0,-28,R,I)+m,
union=m=>ico(2,49,0,18)+m,
rays=m=>sun(26,43,36)+disc(33,K)+m,
swordwings=wings(at(blade,0,3,1)),
chevron=p('M-39 23L0 0L39 23V38L0 15L-39 38Z'),
cap=p('M-37 10Q-34 -5 -24 -19Q-19 -28 3 -32Q29 -37 36 -19Q40 -8 28 -8Q16 -8 15 -18Q6 -12 19 1L26 10Q0 3 -37 16ZM-37 20Q-11 10 27 15L31 26Q-8 19 -40 31Z'),
triarrow=seq(3,i=>at(p('M-3 -31H3V19H10L0 36L-10 19H-3Z'),(i-1)*16,(i-1)*16,1,45)),
torchHand=at(torch,1,-9,1.05)+at(ico(41,25),0,15),
eagleBadge=m=>imperial()+at(shield(K,m,G),0,7,.54),
seals=(id,c)=>med(id,c,I,'laurel',false),
band=(id,under)=>ico(id,43,0,-10)+at(under,0,24,.32),
crestStar=m=>m+stars(5,37,5,I,-48,96),
rowStars=(n,y,r=5)=>seq(n,j=>st((j-(n-1)/2)*r*2.7,y,r)),
eclipse=(id)=>ico(83,90)+disc(21,K)+ico(id,28),
fasces=bind(-5,0),twin=pair(at(fasces,-18,4,.8,-15)),
flagpole=p('M-24 -32H-20V37H-24ZM-18 -29Q-3 -34 9 -28T38 -28L33 -15L39 -3Q22 3 9 -2T-18 -3Z'),
festoon=(id,c)=>branches()+ico(id,44,0,-4)+ribbon(c,I),
stand=(m)=>m+ribbon(I,K),
split=(id1,id2)=>ico(id1,32,-14,-12)+ico(id2,32,14,12)+ln('M-30 32L30 -32',I,1.7),
triangle=m=>ln('M0 -43L44 33H-44Z',I,4)+m,
cassette=(n,id,y=0)=>ico(id,n,0,y),
council=m=>repeat(8,disk(5,0,-38))+m,
sail=ico(4,46,0,-5);
const x=(id,w=45,y=0)=>ico(id,w,0,y);
function family(cat,items){
 if(items.length<20)throw Error(cat);
 for(const [name,m] of items)marks.push([name,m,cat])
}
family('Socialism',[
['Rose of labour',x(47,76)],['Rose and book',civic(x(48,45,-13))],['Rose and ballot',league(x(47,54))],['Workers’ dawn',grain(x(76,42,3)+st(0,-26,7))],
['Public ownership',sprocket(x(65,44))],['Socialist congress',grain(party(x(65,47)))],['Red star and roses',pair(ico(48,39,-20,9,I,-30))+st(0,-21,16)],
['Cooperative harvest',union(x(13,42,-20))],['Fabian torch',league(torch)],['Planning commission',grain(x(36,40)+st(0,-30,7))],
['Municipal socialism',sprocket(x(72,43))],['Red flag',flagpole+ico(24,24,7,16)],['Labour alliance',sprocket(x(2,53))],['Social ownership',league(x(10,46))],
['Worker and scholar',crossed(hammer,pen)+st(0,-35,8)],['Federal socialist star',league(st(0,0,28))],['Welfare commonwealth',laurel(ico(18,45,0,-5)+st(0,23,6))],
['Industrial democracy',sunseal(x(41,36),R)],['Socialist international',branches('wheat')+x(66,44)+st(0,-31,7)],['Cooperative rose',union(x(47,42,-19))],
['People’s charter',grain(x(28,45)+st(0,-30,7))],['Agrarian congress',column(x(13,40,-20))],['Workers’ education',civic(at(hammer,0,-12,.65,-40))],['Labour parliament',civic(x(47,40,-16))]]);
family('Communism',[
['Hammer and sickle',x(1,83)],['Party star',starfield(x(1,31),R)],['Industrial communism',sprocket(x(1,51))],['Five-year plan',x(36,44,13)+x(1,29,-23)],
['Agrarian communism',grain(x(1,44,1)+st(0,-31,8)+ribbon(I,R))],['Communist international',league(x(1,52))],['Satellite republic',orbitSeal(disc(19,K)+x(1,30))],['Communist navy',ico(40,72,0,0,I,45)+disc(15,K)+x(1,23)],
['Hammer and compass',triangle(at(hammer,0,2,.63,-18))],['Crossed hammers',crossed(hammer,hammer)+st(0,-30,9)],['Worker and peasant',crossed(hammer,spade)+rowStars(3,-33)],
['People’s guard',guard(x(1,34))],['Party congress',seals(1,R)],['Collective farms',grain(crossed(hammer,pick))],['Workers and intellectuals',crossed(hammer,spade)+at(pen,0,0,1.2)],
['Communist youth',at(flagpole,0,-3)+ico(1,17,3,-20,R)+st(6,15,13)],['Common production',union(x(1,37,-20))],['World revolution',rays(x(1,47))],
['Regional soviets',council(x(1,54))],['Union of communes',st(0,-28,14)+x(1,50,13)],['Star and hammer',starfield(at(hammer,0,1,.59,-45),R)],['Proletarian dawn',labour(1,K,I)],
['Mining soviets',sprocket(at(crossed(hammer,pick),0,0,.76))],['Planned economy',st(0,-31,8)+x(53,62,6)]]);
family('Syndicalism',[
['Industrial union',x(53,79)],['General strike',sprocket(x(91,51))],['Revolutionary syndicates',grain(x(91,42))],['Union local',circleSeal(x(41,52))],['Union of miners',crossed(pick,hammer)+st(0,-32,7)],
['Railway syndicate',wings(x(54,34))],['Dockworkers',sprocket(ico(40,50,0,0,I,45))],['Metalworkers',at(crossed(hammer,hammer),0,0,.8)+ribbon(I,K)],['Printer’s guild',sprocket(x(78,49))],
['Farm labour',crossed(spade,hammer)+x(13,24,-22)],['Power workers',sprocket(at(bolt,0,0,.7))],['Free syndicates',sprocket(x(0,48))],
['Revolutionary industry',grain(x(53,45)+ribbon(I,K))],['Union of trades',sprocket(x(36,48))],['Collective bargaining',union(x(53,38,-19))],['Guild socialism',circleSeal(at(crossed(hammer,quill),0,0,.8))],
['Eight-hour movement',repeat(8,at(disc(4),0,-39))+x(54,57)],['Workers’ militia',sprocket(x(85,43))],['Strike committee',party(x(41,56,5))],['Direct control',x(36,39,14)+x(91,38,-20)],
['Factory councils',league(x(36,49))],['Transport federation',sprocket(x(4,46))],['International labour',orbitSeal(disc(20,K)+x(91,34))],['Free trades assembly',grain(x(2,44)+ribbon(I,K))]]);
family('Anarchism',[
['Circle A',x(0,88)],['Black banner',flagpole],['Broken chains',x(92,80)],['Libertarian labour',x(0,45,-12)+x(2,39,22)],['Mutual aid',circleSeal(x(2,53))],
['Free communes',council(x(0,57))],['Anarchist front',st(0,0,48)+disc(22,K)+x(0,37)],['Communal resistance',x(0,72)+disc(13,K)+x(41,19)],['Land and liberty',x(0,46,-12)+x(27,31,24)],
['Independent press',circleSeal(x(78,53))],['Autonomous workers',x(91,51,-8)+rowStars(3,29)],['Federated councils',council(x(2,50))],['Direct action',triangle(x(91,31,8))],
['Voluntary association',ico(2,58,0,-6)+x(92,28,25)],['Free schools',civic(x(0,45,-13))],['Forest communes',council(x(99,47))],
['Anti-authoritarian front',triarrow],['Anti-fascist action',circleSeal(at(triarrow,0,0,.76))],['Communal defence',shielded(x(0,30))],['Black star',st(0,2,44)+st(0,2,33,K)+st(0,2,25)]]);
family('Corporatism',[
['Chamber of commerce',laurel(x(34,45))],['Guild chamber',sprocket(x(34,43))],['Industrial council',column(x(54,33,-21))],['Chamber of trades',sprocket(x(65,36,2)+rowStars(3,-19,3))],
['Employer and employee',wings(x(2,35))],['Tripartite council',triangle(x(2,34,10))],['Union of estates',circleSeal(split(13,54))],['Agrarian chamber',sprocket(x(13,47))],
['Trade compact',seals(2,B)],['Council of professions',laurel(x(15,49))],['Merchant charter',wings(x(28,31))],['Corporate guilds',shielded(x(10,30))],
['Industry and law',sprocket(x(56,52))],['Civic concord',support(x(2,48,-8))],['Mutual obligation',union(x(56,34,-16))],['Industrial charter',sprocket(x(28,46))],
['Guild federation',league(x(34,43))],['Commercial assembly',league(x(38,46))],['Corporate senate',grain(x(34,41)+st(0,-30,6))],['Shipping guild',seals(4,K)],
['Miners’ chamber',circleSeal(crossed(pick,pick))],['National board',wings(x(54,34)+x(34,24,29))],['Banking consortium',column(x(38,32,-22))],['Public works',shielded(x(36,29))]]);
family('Fascism',[
['Fasces in iron ring',circleSeal(at(fasces,0,4,.85))],['Paired fasces',twin],['Fasces and cog',sprocket(at(fasces,1,3,.77))],['Legionary eagle',eagleBadge(x(11,30))],
['Party eagle and bolt',eagleBadge(at(bolt,0,2,.42))],['Winged fasces',wings(at(fasces,0,3,.94))],['National syndicate',grain(at(fasces,-1,1,.8))],
['Lightning circle',circle(39,I,6)+at(bolt,0,0,.72)],['Command eagle',eagleBadge(x(35,28))],['Winged lightning',wings(bolt)],['National rebirth',sunseal(at(fasces,0,3,.6))],
['Centurion standard',wings(x(11,35))],['Legion and sword',swordwings],['Party guard',shielded(at(fasces,0,2,.46))],['State militia',laurel(x(85,42))],
['Imperial fasces',eagleBadge(at(fasces,0,3,.47))],['Blackshirt league',sunseal(x(11,38))],['Corporative front',wings(ico(54,31)+ico(11,16))],
['Steel eagle',x(86,86)],['Steel front',sprocket(x(11,44))],['National labour',sprocket(at(crossed(hammer,blade),0,0,.7))],['Legionary shield',shielded(x(11,30))],
['Command standard',guard(at(fasces,0,3,.55))],['Industrial fasces',union(at(fasces,0,-18,.47))]]);
family('Radical movements',[
['Raised fist',x(91,82)],['Insurgent dawn',sunseal(x(91,37),R)],['Revolutionary torch',torchHand],['Freedom cap',cap],['Republican rising',league(at(cap,0,0,.71))],
['General uprising',guard(x(91,33))],['Revolutionary militia',starfield(x(91,30),R)],['Land reform',party(crossed(spade,spade))],['Popular front',union(st(0,-18,20))],
['Republican resistance',shielded(at(triarrow,0,0,.4))],['Three arrows and gear',sprocket(at(triarrow,0,0,.74))],['Junta',circleSeal(x(85,51))],['Radical press',crossed(pen,blade)],
['National liberation',laurel(x(92,43))],['Abolition',league(x(92,46))],['People’s justice',guard(x(56,35))],['Rebel command',guard(st(0,0,17))],
['Peasant rising',grain(at(spade,0,1,.82,-22))],['Republican guard',laurel(at(cap,0,-1,.62))],['Revolt at sea',waves(x(91,45,-9))]]);
family('Monarchy',[
['Crowned eagle',crowned(x(39,59,10))],['Crowned lion',crowned(x(44,52,12))],['Ducal stag',crowned(x(58,51,14))],['Dynastic rose',crowned(x(47,47,12))],
['Royal household',arms(50,B,3,'')],['Lion supporters',arms(16,R,44,'')],['Duchy of the swan',arms(79,B,74,'')],['Mercantile crown',crowned(x(4,51,10))],
['Royal charter',crowned(x(28,48,10))],['Regency council',laurel(x(50,45))],['Imperial dragon',crowned(x(82,52,13))],['Prince’s shield',shielded(x(50,27),R)],
['Royal court of law',crowned(x(56,54,11))],['Court of the stars',league(crown(48,0,5,R,I))],['Crowned planet',crowned(x(73,54,12))],['Crown and grain',grain(crown(45,0,2,R,I))],
['Royal navy',arms(4,B,3,'')],['Royal guard',guard(crown(34,0,2,R,I))],['Imperial authority',wings(crown(32,0,5,'#932137',I))],['Solar dynasty',sunseal(crown(39,0,4,R,I),B)]]);
family('Republics',[
['Justice and law',laurel(x(56,49))],['Constitution',league(x(28,46))],['Citizen assembly',council(x(65,50))],['Federal charter',laurel(ico(28,37)+rowStars(3,-27,4))],
['Parliamentary seal',circleSeal(x(65,52))],['Liberty and learning',civic(at(torch,0,-15,.69))],['Common law',league(x(56,51))],['Peace and liberty',laurel(x(64,49))],
['Civil service',column(x(28,36,-20))],['Maritime republic',waves(x(65,42,-8))],['Free city',seals(12,B)],['Fortress republic',league(x(71,45))],
['Civic virtue',support(at(torch,0,-7,.98))],['Compact of provinces',league(x(2,49))],['Popular assembly',laurel(x(68,46))],['Representative government',council(x(34,46))],
['Public trust',civic(x(2,44,-16))],['Peace congress',union(x(18,41,-18))],['Republican arms',arms(56,B,3,'').replace(crown(29,0,-32,B,I),st(0,-32,8))],
['Federal court',shielded(x(56,28),B)]]);
family('Technocracy',[
['Planetary engineers',sprocket(x(73,54))],['Research council',league(x(93,52))],['Polytechnic institute',sprocket(x(15,42))],['Academy of sciences',column(x(93,38,-20))],
['Scientific union',grain(x(93,43))],['University compact',civic(x(93,43,-14))],['Laboratory authority',seals(93,B)],['Power commission',circleSeal(at(bolt,0,0,.79))],
['Interstellar congress',orbitSeal(disc(19,K)+x(65,28))],['Institute of navigation',stars(9,39,5)+x(83,54)],['Research mandate',laurel(x(73,52))],
['Automation league',sprocket(x(55,42))],['Industrial science',orbitSeal(disc(22,K)+x(54,34))],['Planetary survey',orbitSeal(disc(19,K)+x(69,30))],
['Energy and labour',wingedEnergy()],['Aerospace council',wings(x(73,35))],['Scholar senate',council(x(52,46))],['Scientific service',support(x(93,44,-10))],
['Planetary charter',eclipse(28)],['Observatory',column(x(73,43,-21))]]);
function wingedEnergy(){return wings(x(54,34))+at(bolt,0,0,.21)}

return templates;
}
