// Seven seals and three flights of independent floating runes.
const fs = require('node:fs')
const base=fs.existsSync(__dirname+'/zenith.bin') ? __dirname : __dirname+'/..'
const glyphs=require(base+'/../BlackSun/runes.js')
const raw = fs.readFileSync(base+'/zenith.bin'), rows=[]
for(let off=0;off<raw.length;off+=36){
  const v=Array.from({length:9},(_,i)=>raw.readFloatLE(off+4*i))
  if(v[0]===4) rows.push(v)
}
const tau=2*Math.PI, {sin,cos}=Math
const az=(i,n)=>tau*i/n
function xyz(a,r,y=0){return [sin(a)*r,y,cos(a)*r]}
function line(g,c,w,A,B){rows.push([g,c,w,...A,...B])}
function draw(g,c,w,T,path){for(let i=1;i<path.length;i++)line(g,c,w,T(path[i-1]),T(path[i]))}
// Three swept arcs travel in decreasing azimuth. Bake all points and the
// offset filament into one rigid local frame. Unit scale equals metres.
for(let j=0;j<3;j++){
  const angle=az(j,3),y=[1.5,-2.35,.85][j]
  const sweep=[1.52,1.32,1.43][j], rise=[1,-.84,.65][j]
  function arc(t,out=0,up=0) {
    const r=44.5+3.1*t+1.65*sin(Math.PI*t)
    const h=y+rise*(5.6*sin(Math.PI*t)-2.4*t)
    return xyz(angle+sweep*t,r+out,h+up)
  }
  // White-hot leading point, amber spine, thin crimson tail. Leave a
  // 30-40 degree gap so the three heads can be followed in motion.
  for(let i=0;i<25;i++){
    const t=i/25
    line(2,t<.096?2:t<.31?4:t<.79?0:3,.18+1.46*(1-t)**1.33,arc(t),arc((i+1)/25))
  }
  const lip=t=>arc(.69*t,3.65*sin(Math.PI*t*.87),-rise*2.65*sin(Math.PI*t))
  for(let i=0;i<15;i++)line(2,i<2?4:0,.21+.54*(1-i/15),lip(i/15),lip((i+1)/15))
  // A small four-point flare with different spans in elevation and radius.
  const lead=arc(-.07),centre=arc(0),back=arc(.086)
  line(2,2,.82,lead,centre)
  for(const s of [-1,1]){
    const tip=arc(.013,2.45*s,3.12*s)
    line(2,2,.58,tip,centre)
    line(2,4,.32,tip,back)
  }
  // An asymmetric fork and a trailing spark, carried by the same beam.
  const barb=u=>arc(u,1.9+4*u,-rise*(3.1-5*u))
  line(2,5,.45,arc(-.01),barb(.076))
  line(2,4,.355,barb(.076),barb(.21))
  line(2,4,.24,barb(.241),barb(.29))
  for(let i=0;i<5;i++)line(2,i>1?4:5,.46-.061*i,arc(.08*i,-2.4,1.1*rise),arc(.08*(i+1),-2.4,1.1*rise))
  // Detached streaks off the wake, clear of the silhouette and off the main filament.
  for(let k=0;k<6;k++){
    const t=.24+k*.129, d=(k%2?-1:1), r=d*(2.8+.95*cos(k*7+j))
    const f=u=>arc(u,r,rise*d*(2.65+sin(4*k)))
    line(2,k<3?4:0,.32-.022*k,f(t),f(t+.022+.025*(k%3)/2))
  }
}
// Glyphs are bent around the cylinder. Positive v points back towards the observer.
function plate(a,r,h,bank){
  return ([x,v])=>xyz(a+x/r,r-v*cos(bank),h+v*sin(bank))
}
function engrave(g,c,w,T,mark,H){
  // Carve the counters thinner than the main stroke. Warm ends and a
  // light-catching spine let the same mesh read as a seal, even edge-on.
  for(const [i,p] of glyphs[mark].paths.entries()){
    const span=Math.max(...p.map(([x,y])=>y))-Math.min(...p.map(([x,y])=>y))
    const fine=span<6 || (mark===3 && i===5)
    const ink=fine?4:span>=14?5:i%3===1?c:2
    draw(g,ink,w*(fine?.71:span>=14?1.045:.91),T,p.map(([x,y])=>[H*x/20,-H*y/20]))
  }
}
// Faceted tear ducts, fine upper and lower lashes and a central split glint.
// The entire relief is projected onto the skin, including these new cuts.
for(const s of [-1,1]){
  const lid=([x,z])=>[s*x,0,z]
  draw(4,4,.115,lid,[[1.38,2.99],[4.48,2.34],[7.13,1.08]])
  draw(4,4,.109,lid,[[1.38,-2.99],[4.48,-2.34],[7.13,-1.08]])
  draw(4,5,.136,lid,[[3.82,2.09],[4.86,3.6]])
  draw(4,2,.123,lid,[[5.14,1.54],[6.18,2.6]])
  draw(4,4,.109,lid,[[4.12,-1.87],[5.34,-2.9]])
  draw(4,5,.132,lid,[[8.45,0],[9.57,.61],[10.85,0],[9.57,-.61],[8.45,0]])
  draw(4,4,.12,lid,[[.43,-2.23],[1.62,-.92],[1.62,.92],[.43,2.23]])
  draw(4,5,.098,lid,[[1.94,0],[3.09,0]])
}
// Project the gold engraving from polar coordinates onto the lower hemisphere.
// The same shell can revolve over the pole without flattening the silhouette.
function ring(g,ink,w,r,n,y=0){
  for(let i=0;i<n;i++)line(g,ink,w,xyz(az(i,n),r,y),xyz(az(i+1,n),r,y))
}
// Open the polar engraving between each point to avoid a second belt.
// Seven detached crown points on the actual spherical shell.
for(let k=0;k<7;k++){
  const a=az(k,7)
  for(const d of [-1,1]) line(8,0,.48,xyz(a+d*.18,22.3),xyz(a,29.4))
  line(8,2,.30,xyz(a,23.1),xyz(a,27.4))
}
// Each cusp of the crown is open so no long chords cross at the pole.
for(let i=0;i<7;i++){
  const a=az(i,7)
  const planar=([x,z])=>xyz(a+x*.032,z,0)
  draw(8,4,.32,planar,[[-4.9,12],[0,22.8],[4.9,12]])
  draw(8,2,.33,planar,[[-14,6.7],[0,10.8],[14,6.7]])
  draw(8,5,.224,planar,[[0,5.8],[0,8.6]])
}
// Seven swept flares along the flash front.
ring(6,0,.022,1,35)
for(let i=0;i<7;i++) draw(6,4,.018,([u,r])=>xyz(az(i,7)+u,r),[[-.11,.94],[0,1.145],[.11,.94]])
// Witness mark, pointing brackets and a short vertical datum on the fixed target.
ring(3,4,.064,1.75,21)
ring(3,2,.045,.58,8)
for(let i=0;i<4;i++){
  const a=az(i,4)
  draw(3,0,.098,([x,r])=>xyz(a+x,r,0),[[-.145,2.55],[0,1.81],[.145,2.55]])
  line(3,2,.055,xyz(a,.33,0),xyz(a,1.35,0))
  line(3,0,.04,xyz(a,.22,0),[0,1.74,0])
}
line(3,2,.052,[0,-.08,0],[0,2.2,0])
// The point of the open-work lance is the origin of the mesh.
for(let i=0;i<4;i++){
  const a=az(i,4)
  draw(9,i%2?4:2,.19,([r,y])=>xyz(a,r,y),[[0,0],[2.1,10.6],[0,15.7]])
  draw(9,0,.14,([r,y])=>xyz(a,r,y),[[0,2.1],[3.3,12],[1.2,10],[0,20]])
}
line(9,2,.31,[0,0,0],[0,23,0])
for(let i=0;i<7;i++){
  const a=az(i,7),T=p=>plate(a,34,0,1.24)(p.map(v=>v*.52*.88))
  engrave(0,2,.27,T,i,7.65)
  for(const s of [-1,1]){
    draw(0,0,.255,T,[[0,-11],[5.5*s,-.9],[4.7*s,2.8],[0,10.6]])
    draw(0,4,.164,T,[[1.1*s,-7.45],[4.48*s,-.72]])
    draw(0,5,.16,T,[[.82*s,8.3],[3.18*s,4.04],[5.7*s,3.12]])
    draw(0,0,.146,T,[[0,11.6],[1.36*s,9.1],[0,6.64]])
  }
  draw(0,4,.23,T,[[0,-15.6],[0,-5.15]])
  draw(0,2,.238,T,[[0,4.36],[0,15.95]])
}
// Negative space between islands matters at both ground level and high altitude.
for (const [g,r,h,b,w] of [[1,92,11.3,1.28,.74],[10,80,13.8,1.02,.84],[13,68,12.6,.74,.83]]) {
  for(let i=0;i<14;i++){
    const flight=i%2?({1:22,10:23,13:24})[g]:g
    const a=az(i,14),project=plate(a,r,1.8*sin(a*3),b)
    // Shrink individual strokes about each inscription, never the radius of its flight.
    const T=([x,y])=>project([x*.88,y*.88])
    const m=(i*3+g)%7
    engrave(flight,i%4===1?4:2,w,T,m,h*(i%2?.86:1.1))
    if(i%2===0) for(const sign of [-1,1]) {
      line(g,4,w*.69,T([sign*h*.43,-h*.14]),T([sign*h*.51,h*.18]))
    }
  }
}
// Counter-rotating comets and needles. Their tails taper behind the bright head.
for (let j=0;j<7;j++) {
  const a=az(j,7)
  for(let k=0;k<4;k++){
    const P=l=>xyz(a+.062*l,24+.32*l,1.7*sin(a*3+.21*l))
    line(11,k===0?2:k===1?4:0,.235-.046*k,P(k),P(k+1))
  }
  const h=10,r=42+1.36*cos(a*4)
  for (const s of [-1,1]) {
    const T=plate(a,r,0,1.571)
    draw(12,0,.17,T,[[0,0],[s*1.86,5],[0,h]])
  }
  line(12,5,.152,xyz(a,r,-1),xyz(a,r,h+5))
}
for(let i=0;i<21;i++) {
  const a=az(i,21),r=19+3*sin(5*a),h=.95+2.65*(i%3===0)
  line(14,i%3?4:5,i%3?.14:.19,xyz(a-.013,r,-h),xyz(a+.013,r+.23,h))
}
// Asymmetric kintsugi seams. Each part emerges from *inside* the native sphere.
// Fixed chords, not per-point animation. The red lip rides above the hot fracture.
function shell(lon,lat,R){return xyz(lon,R*cos(lat),R*sin(lat))}
const trunk=[[-.33,-.91],[-.13,-.81],[-.2,-.65],[.02,-.55],[-.08,-.4],
  [.13,-.29],[.05,-.135],[.23,-.06],[.18,.14],[.34,.23],[.22,.4],[.34,.57],[.26,.72]]
for(const [j,angle] of [0,1.92,4.19].entries()){
  const pts=trunk.map(([a,b],i)=>[angle+a*(j===1?-.93:1)+.036*sin(i*2+j*7),b+.051*sin(i+j*2)])
  const P=(i,o=0,d=0,r=32.24)=>shell(pts[i][0]+o,pts[i][1]+d,r)
  for(let i=0;i<12-j;i++) {
    const g=i<3?15:i<8?16:17
    line(g,2,i<8?.84:.56,P(i),P(i+1))
    if(i<9 && i%3!==1)line(g,i%3?0:4,.51,P(i,.039,0,32.6),P(i+1,.039,0,32.6))
  }
  for(const i of [1,3,5,7,9]){
    const sign=(i+j)%4<2?-1:1, g=i<3?15:i<8?16:17
    const point=(a,h)=>P(i,sign*a,h)
    line(g,2,.44,P(i),point(.18,.04))
    line(g,4,.34,point(.18,.04),point(.22,.17))
    if(i%4===1)line(g,5,.27,point(.22,.17),point(.37,.23))
  }
  for(const i of [2,5,8]) {
    const T=(a,h,r)=>P(i,a,h,r)
    line(19,4,.66,T(-.075,-.025,35.7),T(-.13,.13,36.9))
    line(19,2,.35,T(-.075,-.025,35.7),T(-.025,.08,36.5))
  }
}
for(let j=0;j<7;j++){
  const a=az(j,7),T=t=>shell(a+t,-.51,33.8)
  line(18,4,.44,T(-.24),T(.01))
  line(18,2,.4,T(.01),T(.24))
  line(18,4,.48,T(-.1),shell(a,-.71,34.3))
  line(18,2,.32,T(.092),shell(a,-.71,34.3))
}
// A broken arc across the unlit northern cap keeps the night silhouette readable.
for(let i=0;i<24;i++)if(i%6!==5){
  const cap=t=>shell(az(t,24),.59+.14*sin(az(2*t,24)),32.9)
  line(17,i%3===0?2:4,.49,cap(i),cap(i+1))
}
for(const [g,c,w,x,y,z,u,v,h] of rows)if(g>=15){
  if(Math.hypot(x+u,y+v,z+h)/2<31.62) throw Error('buried fissure')
}
// Two fields of velocity vectors. Offsetting an entire rig by -g*t²/2
// gives each fragment its own parabola with no per-fragment transform sends.
for(let i=0;i<16;i++){
  const a=az(i,16)+.061*sin(7*i),r=11+9*(1+sin(4.71*i+.3))*.5
  const h=19+14*(.5+.5*cos(i*7.43))
  const pos=k=>xyz(a,r*k,h*k)
  line(20,2,.24,pos(.935),pos(1))
  line(20,i%2?4:0,.145,pos(.76),pos(.935))
}
for(let i=0;i<14;i++){
  const a=az(i,14),r=28+13*sin(i*8),h=8+7*cos(i*5.25)
  const pos=(k,da)=>xyz(a+da,r*k,h*k)
  line(21,4,.58,pos(.52,-.022),pos(1,0))
  line(21,i%3?2:0,.32,pos(.21,.072),pos(.68,.02))
}
// Bake curved geometry once. Every short chord stays clear of the black
// sphere. The axis scales equally in all directions, including during collapse.
for(const line of rows)if([0,1,10,13,22,23,24].includes(line[0]))line[2]*=.95
const flat=rows.splice(0)
for(const [g,ink,w,x,y,z,u,v,h] of flat){
  if(g!==8&&g!==4){rows.push([g,ink,w,x,y,z,u,v,h]);continue}
  const R=g===4?32.45:33.15
  const point=t=>{
    const a=x+(u-x)*t, b=z+(h-z)*t, r=Math.hypot(a,b)
    const phi=g===8?1.42*r/29.4:Math.asin(1.82*r/R)
    const k=R*sin(phi)/(r||1)
    return [a*k,-R*cos(phi),b*k]
  }
  const emit=(a,b)=>{
    const p=point(a), q=point(b)
    const radius=Math.hypot(...p.map((v,i)=>(v+q[i])/2))
    if(radius<(g===8?31.94:31.91)){emit(a,(a+b)/2);emit((a+b)/2,b);return}
    line(g,ink,w*(g===4?1.82:1.17),p,q)
  }
  emit(0,1)
}
console.log(rows.length,Array.from({length:25},(_,i)=>rows.filter(r=>r[0]===i).length))
function write(name) {
  const output=Buffer.alloc(rows.length*36)
  rows.flat().forEach((v,i)=>{if(!Number.isFinite(v))throw Error('geometry');output.writeFloatLE(v,i*4)})
  fs.writeFileSync(__dirname+'/'+name,output)
}
// Gold has its own seven-point solar crown. Keep all cuts on the real
// spherical surface, and spend the same number of bars as the red crest.
function gilded(file,streams){
  const original=rows.splice(0)
  rows.push(...original.filter(([g])=>g!==8 && (!streams||g!==18)))
  for(let i=0;i<7;i++){
    const a=az(i,7)
    const q=(angle,latitude)=>shell(a+angle,latitude,32.95)
    const root=q(0,-1.045),point=q(0,-.17)
    for(const s of [-1,1]){
      const wing=q(s*.214,-.702),tip=q(s*.085,-.395)
      line(8,4,.34,root,wing)
      line(8,2,.49,wing,tip)
      line(8,5,.35,tip,point)
      line(8,0,.243,wing,q(s*tau/14,-.83))
    }
    if(!streams)continue
    // Seven interrupted gilded arcs oppose the crest. A separate glint
    // precedes each arc and leaves dark space between neighbouring cells.
    const P=t=>shell(a+t,.19+.11*sin(2*(a+t)),32.91)
    for(let j=0;j<3;j++)line(18,[5,4,0][j],.39-.068*j,P(j*.236),P((j+1)*.236))
    line(18,2,.37,shell(a-.082,.19+.11*sin(2*a)-.055,33.13),shell(a-.082,.19+.11*sin(2*a)+.055,33.13))
  }
  if(rows.length!==original.length)throw Error('gold budget')
  for(const [g,c,w,x,y,z,u,v,h] of rows){
    if((g===8||g===18)&&Math.hypot(x+u,y+v,z+h)/2<31.7)throw Error('gold crown intersects body')
  }
  write(file)
  rows.length=0;rows.push(...original)
}
write('canopy.bin')
gilded('gilt.bin',true)

// In the three-ring variant the lower teeth and flying chips give up their
// two transform roots to the new hoops. The two variants cost the same.
const streamCount=rows.length
const shared=rows.filter(([g])=>g!==2 && g!==18 && g!==19)
rows.length=0
rows.push(...shared)
for(const [g,r,n,base,w] of [[2,39,60,4,.78],[18,45,64,0,.86],[19,51,69,1,.75]]){
  const direction=g===18?-1:1
  const P=(i,dr=0,h=0)=>xyz(direction*az(i,n),r+dr,h)
  for(let k=0;k<n;k++) {
    const head=1-k/n
    const ink=k<2?5:k<6?2:k<10?4:base
    // Fade the long tail in tiers while keeping the orbit continuous.
    const width=w*(.71+.35*head)+Math.max(0,1-k/10)*.58
    line(g,ink,width,P(k),P(k+1))
  }
  // A luminous, open diamond with two swept wings marks the travel direction.
  const left=P(0,-1.88,-1.74),right=P(0,1.88,1.74)
  for(const pt of [left,right]){
    line(g,2,.61,P(-1.21),pt)
    line(g,4,.45,pt,P(1.03))
    line(g,2,.43,pt,P(0))
  }
  line(g,5,.28,P(4.05,1.77,1.64),P(4.8,1.51,1.46))
  line(g,4,.26,P(1.62,-1.29,-1.06),P(3.01,-1.64,-1.42))
  line(g,2,.48,P(-1.85),P(-1.2))
  line(g,4,.42,P(2.1,1.35,1.1),P(3.64,1.7,1.6))
}
if(rows.length!==streamCount) throw Error('variant preload budgets differ')
console.log('rings',rows.length, [2,18,19].map(g=>rows.filter(r=>r[0]===g).length))
write('orbits.bin')
gilded('gilt-orbits.bin',false)
