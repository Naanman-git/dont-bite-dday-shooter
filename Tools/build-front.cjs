// Build the same original mesh parts for Unity and the offline WebGL game.
// Coordinates are metres, Y up, soldier facing -Z. Unity reflects Z on import.
const T = require('../Web/three.min.js');
const fs = require('fs');
const path = require('path');
const root = path.resolve(__dirname,'../Runner/Assets/Resources/Front');
const V = (...xyz) => new T.Vector3(...xyz);
const {sin,cos,PI,pow,abs} = Math;
let seed=213;
const rand=()=>((seed=Math.imul(1664525,seed)+1013904223>>>0)/4294967296);
const jitter=a=>a*(2*rand()-1);
const cloth=0x534c38, hem=0x766e51, dark=0x38372e, strap=0x665739;
const leather=0x523721, steel=0x29292a, brass=0xa28b55, skin=0xb16a48;
let parts=new Map();
const group=(parent,x=0,y=0,z=0)=>{
 const g=new T.Group();parent.add(g);g.position.set(x,y,z);return g;
};
function add(parent,geometry,color,texture='plain'){
 const shape=new T.Object3D();
 Object.assign(shape,{geometry,color,texture});
 parent.add(shape);
 return shape;
}
function oval(parent,c,x,y,z,w,h,d,texture='plain',detail=12){
 const obj=add(parent,new T.SphereGeometry(1,detail,Math.ceil(detail*.7)),c,texture);
 obj.position.set(x,y,z);obj.scale.set(w,h,d);return obj;
}
function beam(parent,c,A,B,r,texture='plain',top=r){
 const a=V(...A),b=V(...B);
 const obj=add(parent,new T.CylinderGeometry(top,r,a.distanceTo(b),10),c,texture);
 obj.position.copy(a).lerp(b,.5);
 obj.quaternion.setFromUnitVectors(V(0,1,0),b.sub(a).normalize());
 return obj;
}
function cord(parent,c,points,r){
 return add(parent,new T.TubeGeometry(new T.CatmullRomCurve3(points.map(a=>V(...a))),points.length*3,r,6),c);
}
function padded(parent,c,x,y,z,w,h,d,r=.01,texture='plain'){
 const geo=new T.BoxGeometry(1,1,1,5,5,5),p=geo.attributes.position;
 const inner=V(w/2-r,h/2-r,d/2-r);
 for(let i=0;i<p.count;i++){
  const pt=V(p.getX(i)*w,p.getY(i)*h,p.getZ(i)*d);
  const center=pt.clone().clamp(inner.clone().negate(),inner);
  pt.sub(center).setLength(r).add(center);
  p.setXYZ(i,pt.x,pt.y,pt.z);
 }
 geo.computeVertexNormals();
 const obj=add(parent,geo,c,texture);obj.position.set(x,y,z);return obj;
}
// Cross-sections run from the bottom to the top of a garment or body part.
function loft(parent,c,rows,texture='plain',fold=0,n=32,sculpt=null){
 const pos=[],uv=[],index=[];
 rows.forEach(([y,w,d,z=0,x=0],i)=>{
  for(let j=0;j<=n;j++){
   const a=2*PI*j/n;
   const ripple=fold*(.48*sin(5*a+23*y)+.27*cos(9*a-10*y)+.25*sin(37*y+3*a));
   const pt=V(x+(w+ripple)*sin(a),y+fold*.6*cos(4*a+6*y),z-(d+ripple)*cos(a));
   if(sculpt) sculpt(pt,a,i);
   pos.push(...pt.toArray());uv.push(j/n,(y-rows[0][0])/(rows.at(-1)[0]-rows[0][0]));
   const k=pos.length/3-1;
   if(i&&j)index.push(k-n-2,k-1,k,k-n-2,k,k-n-1);
  }
 });
 const geo=new T.BufferGeometry();
 geo.setAttribute('position',new T.Float32BufferAttribute(pos,3));
 geo.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
 geo.setIndex(index);geo.computeVertexNormals();
 return add(parent,geo,c,texture);
}
function pouch(parent,x,y,z,w,h,d){
 const p=group(parent,x,y,z);
 padded(p,0x594a31,0,0,0,w,h,d,.016,'weave');
 padded(p,0x746343,0,h*.2,-d*.47,w*1.035,h*.58,.034,.012,'weave').rotation.x=.09;
 padded(p,leather,0,0,-d*.5-.014,.026,h*.67,.012,.004);
 oval(p,brass,0,-.015,-d*.5-.022,.008,.008,.003);
 return p;
}
function head(parent){
 const h=group(parent,0,1.555,-.134);
 h.rotation.x=-.18;h.rotation.y=.03;
 loft(h,skin,[[-.085,.025,.03,-.064],[-.076,.05,.071,-.043],[-.05,.071,.09,-.027],[-.01,.087,.108,-.008],[.022,.096,.112,-.003],[.051,.093,.106],[.074,.092,.116],[.12,.084,.1],[.164,.039,.055]],'plain',0,40,
 (p,a,i)=>{if(i===4)p.z-=.009*pow(cos(a*4),2)});
 for(const s of [-1,1]){
  oval(h,0xb46e49,s*.093,.004,.004,.018,.036,.021);
  oval(h,0x82452f,s*.107,.003,.004,.005,.022,.012);
  oval(h,0x55392b,s*.04,.046,-.102,.027,.006,.006).rotation.z=s*.15;
  oval(h,0x402a20,s*.042,.058,-.103,.034,.006,.009).rotation.z=s*.17;
  cord(h,0x433226,[[s*.102,.09,-.027],[s*.095,.006,-.038],[s*.064,-.068,-.059],[s*.015,-.087,-.069]],.007);
  padded(h,brass,s*.093,-.016,-.044,.014,.021,.018,.004).rotation.z=-s*.22;
 }
 loft(h,0xcd8157,[[-.004,.018,.014,-.116],[.006,.016,.023,-.12],[.042,.009,.013,-.11],[.061,.008,.004,-.104]]);
 for(const side of [-1,1]){
  oval(h,0x994e38,side*.012,.003,-.13,.009,.005,.006);
  cord(h,0x71523a,[[side*.103,.064,.036],[side*.105,.049,.071],[side*.082,.015,.09]],.013);
 }
 oval(h,0x743728,0,-.031,-.117,.031,.003,.004);
 oval(h,0x422d23,0,.045,.058,.097,.091,.066);
 const helmet=[[.048,.129,.158,-.011],[.052,.13,.157,-.011],[.059,.12,.14],[.088,.118,.139],[.129,.113,.134],[.161,.1,.119],[.184,.074,.093],[.199,.039,.045],[.202,0,0]];
 loft(h,0x55533a,helmet,'weave',0,48,(p,a,i)=>{if(i<4)p.y+=.018*cos(a)});
 loft(h,0x393a2e,[[.045,.131,.158,-.011],[.052,.131,.159,-.011]],'plain',0,48,(p,a)=>p.y+=.018*cos(a));
 loft(h,0x615338,[[.077,.121,.142],[.098,.12,.141]],'weave',0,48,(p,a)=>p.y+=.012*cos(a));
 padded(h,leather,-.117,.09,0,.01,.028,.042,.004);
}
function uniform(g){
 loft(g,cloth,[[.756,.115,.1],[.79,.194,.138],[.83,.2,.143],[.864,.19,.13],[.9,.177,.125],[.96,.172,.132],[.986,.189,.133],[1.004,.179,.126],[1.045,.194,.132,-.009],[1.062,.175,.122,-.016],[1.094,.189,.142,-.028],[1.17,.185,.129,-.039],[1.265,.216,.159,-.049],[1.324,.217,.156,-.06],[1.35,.23,.145,-.068],[1.385,.204,.118,-.08],[1.407,.125,.088,-.092],[1.42,.069,.068,-.104]],'weave',.009);
 beam(g,skin,[0,1.35,-.095],[0,1.55,-.139],.079);
 loft(g,dark,[[1.369,.122,.107,-.1],[1.417,.115,.102,-.103],[1.459,.093,.091,-.111]],'weave',.004);
 head(g);
 loft(g,0x453d2b,[[.903,.199,.153],[.98,.199,.152]],'weave');
 for(const s of [-1,1]){
  const leg=group(g,s*.107,.02,s*.072);
  leg.rotation.z=s*.085;
  loft(leg,0x514d3d,[[.08,.074,.072],[.32,.073,.079,-.05],[.351,.092,.094,-.056],[.375,.079,.082,-.06],[.401,.087,.102,-.07],[.444,.092,.099,-.077],[.5,.083,.094,-.05],[.536,.108,.114,-.045],[.566,.096,.101,-.031],[.68,.114,.129],[.837,.122,.139],[.89,.084,.093]],'weave',.009,24);
  loft(leg,0x736547,[[.113,.069,.075],[.16,.076,.082,-.009],[.29,.08,.086,-.04],[.305,.086,.091,-.044],[.32,.08,.089,-.045]],'weave',.003);
  padded(leg,0x30251c,0,.075,-.05,.16,.157,.303,.05);
  padded(leg,0x201c19,0,.008,-.05,.164,.046,.316,.015);
  pouch(leg,s*.097,.664,-.012,.149,.183,.07).rotation.y=-s*1.57;
  const webbing=[[s*.135,.93,-.117],[s*.127,1.16,-.161],[s*.136,1.33,-.188],[s*.15,1.408,-.104],[s*.131,1.36,.065],[s*.07,.978,.133]];
  for(let i=-2;i<=2;i++)cord(g,strap,webbing.map(([x,y,z])=>[x+i*.009,y,z]),.006);
  padded(g,0x403822,s*.135,1.303,-.194,.056,.043,.02,.006);
  for(let i=0;i<3;i++){
   const angle=s*(.34+i*.55);
   pouch(g,.205*sin(angle),.925,-.15*cos(angle),.088,.15,.069).rotation.y=-angle;
  }
 }
 const pack=group(g,0,1.186,.175);pack.rotation.x=-.17;
 padded(pack,0x50432e,0,0,0,.4,.396,.197,.06,'weave');
 padded(pack,0x716248,0,.112,.075,.395,.197,.117,.049,'weave');
 beam(pack,0x746247,[-.231,.19,.003],[.231,.19,.003],.076,'weave');
 for(const s of [-1,1]){
  pouch(pack,s*.093,-.073,.107,.166,.154,.079).rotation.y=Math.PI;
  for(const i of [1,2,3])oval(pack,0x4b4132,s*(.231+i*.0005),.19,.003,.003,.076-i*.017,.076-i*.017);
  padded(pack,leather,s*.12,.081,.145,.028,.244,.016,.006);
  padded(pack,brass,s*.12,.045,.158,.038,.031,.01,.003);
  beam(pack,leather,[s*.12,.24,.066],[s*.12,.174,.142],.017);
  pouch(pack,s*.192,-.028,0,.138,.203,.074).rotation.y=-s*1.57;
 }
}
function sleeve(g,s){
 const arm=group(g,s*.22,1.313,-.074);
 arm.rotation.z=s*.22;arm.rotation.x=s<0?.45:.34;
 loft(arm,cloth,[[-.247,.078,.077],[-.205,.089,.089],[-.195,.08,.087],[-.163,.088,.084],[-.126,.079,.09],[-.079,.093,.096],[-.03,.093,.106],[.02,.088,.093],[.056,.073,.072],[.075,.051,.053],[.082,.015,.023]],'weave',.005);
 loft(arm,hem,[[-.252,.084,.088],[-.246,.091,.092],[-.217,.091,.093],[-.211,.082,.089],[-.196,.088,.091]],'weave',.003);
 for(const row of [-.205,-.185,-.12]){
  cord(arm,0x473d2d,[[s*.042,row,-.073],[s*.083,row+.014,-.031],[s*.091,row+.012,.008],[s*.073,row-.016,.049]],.0024);
 }
 const patch=group(arm,s*.091,-.075,0);patch.rotation.y=-s*Math.PI/2;
 padded(patch,dark,0,0,0,.094,.079,.009,.003);
 for(let i=0;i<3;i++)padded(patch,0xd3b578,0,i*.014-.016,-.006,.055,.005,.003,.001);
 arm.updateMatrixWorld(true);
 const elbow=arm.localToWorld(V(0,-.298,0));
 const wrist=s<0?V(-.06,.887,-.445):V(.055,1.055,-.289);
 beam(g,skin,arm.localToWorld(V(0,-.21,0)).toArray(),elbow.toArray(),.071,'plain',.055);
 oval(g,skin,...elbow.toArray(),.057,.056,.058);
 const forearm=group(g,...elbow.toArray());
 forearm.quaternion.setFromUnitVectors(V(0,1,0),wrist.clone().sub(elbow).normalize());
 const length=wrist.distanceTo(elbow);
 loft(forearm,skin,[[0,.054,.053],[.11*length,.064,.06],[.225*length,.065,.058],[.35*length,.061,.055],[.5*length,.055,.048],[.67*length,.046,.042],[.86*length,.036,.033],[.96*length,.036,.027],[length,.034,.029]],'plain',.001,18);
 if(s<0){
   loft(forearm,0x352719,[[.81*length,.043,.041],[.89*length,.041,.038]]);
   beam(forearm,steel,[-.025,.855*length,.019],[-.038,.855*length,.032],.022);
 }
 const hand=group(g,...wrist.toArray());hand.rotation.x=-.91;
 // Fingers curl under the stock. The thumb rests above the handguard.
 oval(hand,skin,0,0,-.031,.03,.046,.069);
 for(let i=0;i<4;i++){
   const z=-.003-i*.023;
   cord(hand,skin,[[s*.009,-.018,z],[-s*.005,-.041,z],[-s*.042,-.054,z],[-s*.078,-.046,z],[-s*.087,-.027,z]],.0115);
 }
 cord(hand,skin,[[0,.01,-.002],[-s*.008,.042,-.027],[-s*.027,.052,-.077]],.016);
}
function rifle(g,firstPerson=false){
 const gun=firstPerson?g:group(g,0,1.072,-.318);
 gun.rotation.x=firstPerson?0:-.912;
 const walnut=0x753f25;
 for(const s of [-1,1]){
  padded(gun,steel,s*.021,.054,.06,.009,.038,.052,.003);
  for(let j=0;j<7;j++)padded(gun,0x433225,s*.029,.006,-.225-j*.036,.009,.014,.022,.004);
 }
 beam(gun,0x454445,[0,.044,.103],[0,.044,-.199],.021);
 beam(gun,steel,[.013,.053,.054],[.083,.038,.067],.007);
 oval(gun,steel,.082,.038,.067,.016,.016,.016);
 cord(gun,steel,[[0,-.03,.035],[0,-.08,.03],[0,-.08,-.033],[0,-.018,-.05]],.005);

 padded(gun,walnut,0,-.022,.219,.062,.102,.367,.026,'post');
 padded(gun,walnut,0,0,-.247,.058,.059,.654,.015,'post');
 padded(gun,steel,0,.038,-.028,.063,.053,.257,.008);
 padded(gun,steel,0,-.066,-.105,.051,.132,.078,.009);
 beam(gun,steel,[0,.029,-.12],[0,.029,-.772],.016);
 beam(gun,0x14151a,[0,.029,-.768],[0,.029,-.79],.021);
 padded(gun,steel,0,.052,-.716,.012,.057,.039,.004);
 for(const z of [-.563,-.281,-.16,.39])padded(gun,steel,0,.009,z,.064,.085,.023,.007);
 cord(gun,leather,[[0,-.048,.325],[0,-.127,-.086],[0,-.036,-.51]],.009);
}
// Cloth sacks use a pinched perimeter, irregular stuffing and a sewn waist.
function sack(g,x,y,z,angle=0){
 const bag=group(g,x,y,z);
 bag.rotation.set(jitter(.06),angle+jitter(.085),jitter(.075));
 const size=.47+jitter(.033);
 const color=[0x9a8052,0xa99568,0x877047,0xb59967][Math.floor(rand()*4)];
 const soft=q=>Math.sign(q)*pow(abs(q),.56);
 const geometry=new T.SphereGeometry(1,24,14),p=geometry.attributes.position;
 for(let i=0;i<p.count;i++){
  const a=soft(p.getX(i)),b=soft(p.getY(i)),c=soft(p.getZ(i));
  const pressure=.945+.08*cos(9*a+2*c+y*3)+.045*cos(a*17+b*2+x)+.046*sin(a*31+b*4+y*2);
  p.setXYZ(i,size*a,.156*b*pressure+.019*sin(a*5)+.009*c,.283*c*pressure);
 }
 geometry.computeVertexNormals();add(bag,geometry,color,'weave');
 const seam=[];
 for(let i=0;i<=18;i++){
  let a=i/9-1;seam.push([size*a,.019*sin(a*5),.288*pow(Math.max(0,1-pow(abs(a),3.6)),.28)*(.96+.059*cos(a*9+2)+.035*cos(a*17))]);
 }
 cord(bag,0x635136,seam,.004);
}
function barricade(parent,x,z,width,rows,angle,stacks){
 const wall=group(parent,x,0,z);wall.rotation.y=angle;
 for(let i=0;i<rows;i++){
  const plank=padded(wall, i<2?0x704d38:0xb1876c,0,.11+i*.22,jitter(.012),width,.219,.135,.012,'wood');
  plank.rotation.z=jitter(.005);
  const uv=plank.geometry.attributes.uv,offset=rand();
  for(let k=0;k<uv.count;k++)uv.setXY(k,uv.getX(k)*width*.32+offset,.106*uv.getY(k)+i*.108);
 }
 const posts=Math.ceil(width/1.75);
 for(let i=0;i<=posts;i++){
  const x=(width-.165)*(i/posts-.5);
  const post=group(wall,x,rows*.11,.139);
  post.rotation.z=jitter(.06);post.rotation.x=-.065;
  padded(post,0x926a50,0,0,0,.166,rows*.225,.156,.012,'post');
  for(let j=1;j<rows;j+=2)oval(post,0x241d1b,0,.22*j-.104*rows,.078,.016,.016,.009);
 }
 for(let j=0;j<stacks;j++)for(let i=0;i<Math.floor(width/.86);i++)
   sack(wall,-width/2+.42+.877*i+.19*(j%2),rows*.22+.1+j*.212,.02);
}
function battlefield(g){
 const ground=add(g,new T.PlaneGeometry(25,42,58,110),0x766455,'earth');
 ground.rotation.x=-PI/2;ground.position.set(0,-.03,-10);
 const pos=ground.geometry.attributes.position,uv=ground.geometry.attributes.uv;
 for(let i=0;i<pos.count;i++){
   pos.setZ(i,jitter(.028)+.018*sin(pos.getY(i)*5));
   uv.setXY(i,uv.getX(i)*10,uv.getY(i)*17);
 }
 ground.geometry.computeVertexNormals();
 barricade(g,1.57,-.53,2.8,8,0,3);
 barricade(g,-1.95,-12,2.62,8,0,2);
 barricade(g,2,-13,2.85,7,0,1);
 barricade(g,0,-16,7,8,0,1);
 for(const s of [-1,1]){
  for(let i=0;i<6;i++){
   barricade(g,s*(2.55+jitter(.06)),.1-i*3.06,3.1,8+(i%2),-s*PI/2,i%3);
   for(let k=0;k<2;k++)sack(g,s*2.08,.09+k*.203,-i*3.06-.34,PI/2);
   const beamX=s*2.32;
   beam(g,0x84674f,[beamX,.05,-i*3.06],[beamX,2.24,-i*3.06],.067,'post');
  }
  // Bracing along the corridor keeps the roofline irregular.
  for(let i=0;i<4;i++){
   const brace=padded(g,0x86674e,s*2.03,.907,-1.4-i*3.2,.178,2.05,.2,.013,'post');
   brace.rotation.z=-s*.293;
   brace.rotation.x=jitter(.1);
  }
  if(s===1)for(let i=0;i<5;i++)sack(g,.04,.08+i*.193,-.77-i*.14,PI/2);
 }
 for(let i=0;i<132;i++){
   const x=jitter(2.2),z=-rand()*14;
   const rock=add(g,new T.DodecahedronGeometry(.025+rand()**4*.09),0x56483e,'earth');
   rock.position.set(x,.001,z);rock.scale.y=.43;rock.rotation.y=jitter(3);
 }
 for(let i=0;i<3;i++){
  const x=i*5.5-6.4;
  beam(g,0x302621,[x,0,-17],[x+.25,3.6+i*.35,-17],.06,'post');
  beam(g,0x39302a,[x-.52,3.2+i*.35,-17],[x+.92,3.2+i*.35,-17],.049,'post');
  if(i)cord(g,0x272322,[[x-5.6,2.85+i*.35,-17],[x-3,2.45+i*.35,-17],[x,3.2+i*.35,-17]],.012);
 }
}
// Store each surface as a single indexed draw call, with shared vertex normals and UVs.
function writeAsset(name,build){
 const model=new T.Group();build(model);model.updateMatrixWorld(true);
 parts=new Map();
 model.traverse(obj=>{
  if(!obj.geometry)return;
  const key=obj.texture+obj.color;
  if(!parts.has(key))parts.set(key,{texture:obj.texture,color:obj.color,vertices:[],indices:[]});
  const part=parts.get(key),offset=part.vertices.length/8;
  const mesh=obj.geometry.applyMatrix4(obj.matrixWorld);
  const {position,normal,uv}=mesh.attributes;
  for(let i=0;i<position.count;i++)part.vertices.push(position.getX(i),position.getY(i),position.getZ(i),normal.getX(i),normal.getY(i),normal.getZ(i),uv.getX(i),uv.getY(i));
  for(let i=0;i<(mesh.index?.count??position.count);i++)part.indices.push(offset+(mesh.index?mesh.index.getX(i):i));
 });
 const chunks=[];
 function ints(...n){chunks.push(Buffer.from(new Uint32Array(n).buffer))}
 ints(parts.size);
 for(const {texture,color,vertices,indices} of parts.values()){
  ints(['plain','weave','post','wood','earth'].indexOf(texture),color,vertices.length/8,indices.length);
  chunks.push(Buffer.from(new Float32Array(vertices).buffer),Buffer.from(new Uint32Array(indices).buffer));
 }
 fs.writeFileSync(path.join(root,name+'.bytes'),Buffer.concat(chunks));
}
writeAsset('Rifle',g=>rifle(g,true));
writeAsset('Infantry',uniform);
writeAsset('Arms',g=>{sleeve(g,-1);sleeve(g,1);rifle(g)});
writeAsset('Trench',battlefield);
