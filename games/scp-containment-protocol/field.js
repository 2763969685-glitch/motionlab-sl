(() => {
'use strict';

const missions = [
  {
    name:'无声频段', site:'Site-15', file:'079', reward:100, photo:'机房监控', time:'03:17:22',
    brief:'凌晨三时十七分，断电的终端接入值班频道。录音一片寂静，频谱上却反复出现同一串编号。',
    steps:['查阅 SCP-079 档案','前往 Site-15 核对信号源'],
    note:'监控画面里的示波线与录音带上的三个脉冲吻合。'
  },
  {
    name:'雾中回声', site:'Area-12', reward:150, photo:'北侧林道', time:'05:42:06',
    brief:'巡检组撤离林区后，雾中仍有灯光回应他们的联络信号。带上手电筒，沿着林道寻找失联的中继站。',
    steps:['在背包中装备手电筒','抵达 Area-12 北侧林区'],
    note:'雾里有两盏灯。按巡检记录，只有右侧的灯属于中继站。'
  },
  {
    name:'最后的访客', site:'Site-19', file:'049', reward:200, photo:'隔离走廊', time:'23:59:59',
    brief:'隔离翼封闭后，访客登记簿上多出一笔签名。最后一帧监控显示，走廊尽头那扇门曾短暂开启。',
    steps:['查阅 SCP-049 档案','返回 Site-19 复核登记簿'],
    note:'门框下的光只出现了一帧。监控时钟从这一刻起停止走动。'
  }
];

// [name, inventory number, field note, action, destination]
const inventory = [
  ['手电筒','FL-17','金属防水外壳，光束可穿透近处的薄雾。北侧林区巡检时，用它辨认中继站的反光标记。','雾中回声',1],
  ['对讲机','RX-04','外勤组的便携式收发机。机身背面贴着值班频道号，信号灯亮起时可查收站内消息。','查看通讯','comms'],
  ['指北针','CP-08','黄铜表盖内刻有测绘组的编号。磁针在林区会有轻微偏转，定位时需对照站点地图。','打开地图','map'],
  ['即显相机','IC-12','拍摄后即可显影。镜头边缘有细小裂痕，所有相片的右下角都会留下一道白线。','查看任务','missions'],
  ['录音带','EV-15','值班室封存的原始录音。播放时几乎听不到声音，磁轨上却留下三个等间隔的脉冲。','无声频段',0],
  ['采样管','EV-12','取自林道旁的雾水样本。静置几分钟后，银灰色的颗粒会附着在管壁内侧。','雾中回声',1],
  ['钥匙牌','EV-19','隔离翼旧门锁配套的钥匙。黄铜铭牌上的编号与访客登记簿最后一行完全相同。','最后的访客',2],
  ['怀表','EV-49','从隔离走廊的长椅下拾得。表针停在午夜前一秒，与最后一帧监控的时间相同。','最后的访客',2],
  ['通行证','ID-04','站点签发的外勤通行证。磁条磨损严重，背面的出入记录仅能辨认出最后一站。','查看站点','map'],
  ['勘测图','MP-12','折痕很深的地形图。测绘员用铅笔描出一条岔路，终点是一座没有标注的建筑。','打开地图','map'],
  ['工作手册','FN-01','巡检组随身携带的线装记录册。夹页里有几张现场照片，背面写着对应的任务编号。','查看任务','missions'],
  ['软盘','DS-79','磁盘标签上只有“079”三个数字。封存清单显示，里面存有一份旧终端的维护日志。','查阅档案','079']
];
const categories = ['全部','工具','证物','资料'];
const number = n => String(n).padStart(2,'0');
const repeat = (n,draw) => Array.from({length:n},(_,i)=>draw(i)).join('');
const ink='#1f201f', dark='#373836', gray='#999a94', light='#d4d3cb', paper='#efede4';
const path = (d,fill='none',w=1.5,stroke=ink) =>
  `<path d="${d}" fill="${fill}" stroke="${stroke}" stroke-width="${w}"/>`;
const rect = (x,y,w,h,f=paper,r=1,s=1.5) =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${f}" stroke-width="${s}"/>`;
const oval = (x,y,w,h,f=paper,s=1.5) =>
  `<ellipse cx="${x}" cy="${y}" rx="${w}" ry="${h}" fill="${f}" stroke-width="${s}"/>`;
const circle = (x,y,r,f,s) => oval(x,y,r,r,f,s);
const label = (x,y,str,size=6,f=ink) =>
  `<text x="${x}" y="${y}" fill="${f}" stroke="none" font-family="var(--mono)" font-weight="bold" font-size="${size}" text-anchor="middle">${str}</text>`;
const group = (t,body) => `<g transform="${t}">${body}</g>`;
const lines = (x,y,w,n,d=4,color=ink,sw=1) =>
  path(repeat(n,i=>`M${x} ${y+i*d}h${w}`),'none',sw,color);
const ticks = (r,n=60,c=ink) => repeat(n,i=>group(`rotate(${360*i/n})`,path(`M0 -${r}v${i%5?2.8:6}`,'none',i%5?.7:1.5,c)));
const bar = (x,y,h,n=24) => repeat(n,i=>rect(x+2*i,y,1+(i*7%5)*.21,h,ink,0,0));
const screw = (x,y) => circle(x,y,2.4,gray,1)+path(`M${x-1} ${y+1}l2 -2`,'none',1);

// Every drawing uses local coordinates around the centre of a 180-unit plate.
const plates = [
  ({metal,rubber,hatch})=>group('rotate(42)',
    path('M-15 -16H15V68Q0 77-15 68Z',rubber,2)+
    path('M-11 9H11V56Q0 60-11 56Z',hatch,.8)+
    path('M-12 0V58M-10 0V57M-7 0V58','none',.7,light)+
    repeat(3,i=>path(`M-16 ${57+i*4}q16 7 32 0v4q-16 8-32 0z`,metal,1))+
    path('M-32-55Q-30-25-20-17V-9Q0 1 20-9V-17Q30-25 32-55Z',rubber,2)+
    path('M-28-48Q-27-23-15-15L-13-13L-21-47M-19-44L-12-15','none',1.6,light)+
    path('M-33-58V-46C-31-24 31-24 33-46V-58Z',metal,2)+
    repeat(15,i=>path(`M${i*4-28} ${-41-Math.pow(i-7,2)*.143}v5`,'none',1))+
    oval(0,-57,33,17,dark,2)+oval(0,-57,29,14,metal,1)+oval(0,-57,24,11,light)+
    oval(0,-55,11,6,gray,1)+oval(0,-55,6,3,paper,1)+
    path('M8-66Q25-59 17-54M-20-60L-14-62','none',2.6,'white')+
    repeat(3,i=>path(`M-21 ${-20+i*4}q21 8 42 0v4q-21 8-42 0z`,metal,1))+
    rect(-8,-5,15,20,dark,5)+rect(-6,-3,11,12,light,4,1)+lines(-4,0,7,3,2)
  ),
  ({metal,rubber,hatch})=>group('rotate(18) translate(0 15)',
    rect(-26,-92,6,61,rubber,3)+rect(-28,-54,10,19,dark,2)+lines(-28,-52,10,6,2,light,.7)+
    rect(2,-51,11,15,rubber,2)+rect(16,-54,13,23,rubber,2)+
    path('M-32-39L-24-46H31L36-41V46L29 55H-28Z',metal,2)+
    rect(-33,-40,61,96,dark,4,2)+rect(-30,-36,55,89,hatch,3,1)+
    rect(-27,-33,49,24,ink,2)+rect(-24,-30,43,18,light,1,1)+label(-2,-18,'143.72',10)+
    rect(-26,-4,47,29,rubber,2)+lines(-21,0,37,6,4,ink,2.6)+lines(-21,1,37,6,4,gray,.7)+
    repeat(8,i=>rect(-25+i%4*12,29+Math.floor(i/4)*11,9,8,i===3?gray:paper,2,1))+
    rect(-36,-23,5,25,gray,1)+path('M31 -29V20M32 27V41','none',1,light)
  ),
  ({metal,hatch})=>group('rotate(-14)',
    circle(0,-64,13,'none',4)+rect(-10,-57,20,11,metal,2)+circle(0,6,57,dark,2)+
    circle(0,2,57,metal,2)+circle(0,2,53,hatch)+circle(0,2,50,light)+
    group('translate(0 2)',circle(0,0,47,paper)+ticks(45,72)+circle(0,0,27,'none',.7)+
      repeat(8,i=>group(`rotate(${45*i})`,path('M-5 0L0-28 5 0Z',light,.7)+path('M0 0V-28L5 0',gray,.7)))+
      label(0,-30,'N',10)+label(0,36,'S',8)+label(33,3,'E',8)+label(-33,3,'W',8)+
      '<g class="ev-needle" transform="rotate(29)">'+path('M0-42L-8 0 0 42 8 0Z',paper)+path('M-8 0L0-42 8 0Z',ink)+'</g>'+
      circle(0,0,5,metal)+circle(0,0,1,ink))
  ),
  ({metal,hatch,rubber})=>group('rotate(-15)',
    path('M-66-27L-60-39H-21L-13-49H16L22-40H65L70-28V35L62 42H-61Z',metal,2)+
    rect(-67,-29,130,74,light,5,2)+rect(-66,-10,128,46,dark,1)+rect(-64,-8,124,42,hatch,2,1)+
    rect(27,-25,28,11,ink,2)+rect(29,-23,17,7,gray,1,1)+rect(49,-23,4,7,paper,0,0)+
    rect(-57,-45,21,9,rubber,2)+rect(-57,-24,15,10,dark,3)+label(-27,-17,'II',8)+
    rect(-55,-3,18,32,rubber,6)+lines(-52,2,12,6,4,gray)+
    circle(4,5,35,metal,2)+circle(4,5,31,hatch)+circle(0,9,30,dark,2)+
    group('translate(0 9)',ticks(29,60,gray)+circle(0,0,24,metal)+circle(0,0,21,ink)+
      circle(0,0,16,dark)+circle(0,0,11,ink)+circle(-6,-7,5,paper,0)+circle(4,-4,2,light,0))+
    screw(-60,40)+screw(53,40)
  ),
  ({metal,hatch})=>group('rotate(-17)',
    rect(-68,-46,139,91,metal,5,2)+rect(-70,-42,137,89,dark,4,2)+
    rect(-65,-37,126,78,hatch,2,1)+rect(-59,-33,114,55,paper,3,1)+
    label(-48,-20,'A',13)+label(0,-21,'R / 03.17',8)+lines(-38,-18,83,2,3)+
    rect(-46,-11,89,26,ink,12)+rect(-15,-6,27,16,gray,2)+
    repeat(2,i=>group(`translate(${i?29:-32} 2)`,'<g class="ev-spool">'+circle(0,0,10,light,.6)+ticks(10,12)+circle(0,0,5,dark)+'</g>'))+
    path('M-45 47L-39 28H36L42 47Z',metal)+
    circle(-32,39,4,ink)+circle(28,39,4,ink)+circle(-17,36,2.5,dark)+circle(13,36,2.5,dark)+
    screw(-64,-36)+screw(61,-36)+screw(-64,41)+screw(61,41)
  ),
  ({metal,rubber,hatch})=>group('rotate(31)',
    path('M-21-45H21V49C21 79-21 79-21 49Z',metal,2)+
    path('M-17 0H17V50C17 73-17 73-17 50Z',gray,.8)+
    path('M-17 26L16 3V50C16 73-17 73-17 50Z',hatch,.6)+
    oval(0,0,17,5,light,1)+rect(-18,-34,35,26,paper,2,1)+
    label(-1,-23,'A-12',8)+bar(-14,-19,7,14)+
    repeat(7,i=>circle(-9+i*3,49-Math.sin(i*9)*11,1.7,dark,0))+
    path('M-14 7V50M-11 35V47','none',1.8,paper)+
    rect(-25,-64,50,23,rubber,4,2)+oval(0,-63,25,6,gray)+
    repeat(12,i=>path(`M${i*4-22} -55v10`,'none',1,light))
  ),
  ({metal,hatch})=>group('rotate(31)',
    group('rotate(-34 0 -42)',path('M-10-40L-23-20V37L-7 53H7L23 37V-20L10-40Z',metal,2)+
    circle(0,-30,4,dark)+rect(-17,-13,34,45,hatch,3)+rect(-15,-10,30,39,paper,2)+label(0,6,'SITE',9)+label(0,23,'19',17))+
    circle(0,-54,18,'none',4)+circle(0,-54,18,'none',1,light)+
    path('M-7-8H7V35H22V45H18V50H22V61H7V68H-7Z',metal,2)+
    path('M-4-7V61M9 43H15M10 56H17')+
    rect(-12,-14,24,9,light,2)+circle(0,-31,21,metal,2)+circle(0,-31,13,hatch)+
    circle(0,-36,6,paper)+path('M-14-44Q0-52 14-44','none',1,paper)
  ),
  ({metal,hatch})=>group('rotate(15)',
    circle(0,-66,12,'none',3.5)+rect(-6,-66,12,16,dark,2)+lines(-6,-63,12,5,2,gray)+
    circle(0,7,56,metal,2)+circle(0,7,52,hatch)+circle(0,7,49,metal)+circle(0,7,45,paper)+
    group('translate(0 7)',ticks(43)+
      repeat(12,i=>label(31*Math.sin(i*Math.PI/6),3-31*Math.cos(i*Math.PI/6),i||12,8))+
      circle(0,13,8,light,.6)+path('M0 13L-2 7M0 0L-3-23 0-31 3-23Z',ink)+
      '<g class="ev-second">'+path('M0 5L-7-37','none',1)+'</g>'+circle(0,0,3,gray))
  ),
  ({metal,hatch})=>group('rotate(-17)',
    path('M-10-47Q-15-77 6-70T7-42','none',5)+
    rect(-69,-42,140,91,gray,6,2)+rect(-70,-45,138,90,paper,5,2)+
    rect(-70,-36,138,19,dark,0,0)+label(-27,-23,'SITE ACCESS',9,paper)+
    rect(-12,-50,24,18,metal,2)+rect(-8,-45,16,9,ink,2)+
    rect(-61,-10,37,37,hatch,2)+circle(-42,8,14,paper)+circle(-42,8,10,'none')+
    repeat(3,i=>group(`translate(-42 8) rotate(${120*i})`,path('M-1-13H1V-7H3L0-2-3-7H-1Z',ink,.4)))+
    label(16,0,'LEVEL  04',11)+lines(-13,7,66,2,4)+bar(-13,16,13,36)+lines(-61,34,119,2,3,gray)
  ),
  ({hatch})=>group('rotate(13)',
    path('M-71-42L-26-61 25-46 70-63V41L25 59-25 44-71 62Z',paper,2)+
    path('M-26-61V44L25 59V-46Z',light,1)+
    repeat(9,i=>path(`M-69 ${-35+i*10}q14 -22 34 -7t32 2q17 -10 26 -1t44 -9`,'none',.65,gray))+
    path('M-60 53Q-32 29-47 18T-29-6Q-20-12-1 2T36-16Q52-50 63-41','none',3)+
    path('M-60 53Q-32 29-47 18T-29-6Q-20-12-1 2T36-16Q52-50 63-41','none',1,paper)+
    path('M-15-43V-34L9-27V-37Z',hatch)+
    path('M45-30L58-18M46-18L57-31','none',3)+
    circle(45,25,13,paper)+path('M45 14L40 30 45 27 50 30Z',ink)+label(-1,34,'12',10)
  ),
  ({metal,hatch})=>group('rotate(19)',
    rect(-49,-63,100,129,dark,6,2)+rect(-47,-65,96,126,light,4)+
    lines(-43,62,87,2,2,gray)+rect(-52,-69,98,127,dark,5,2)+
    rect(-39,-65,81,119,hatch,2,1)+rect(-31,-51,64,46,paper,0)+
    label(1,-37,'FIELD NOTES',8)+lines(-24,-30,50,3,8)+
    rect(21,-69,7,134,metal,1,1)+repeat(11,i=>rect(-56,-57+i*10,11,3,metal,1,1))+
    path('M-22 61V76L-16 70-10 76V61Z',ink,1)
  ),
  ({metal,hatch})=>group('rotate(-13)',
    path('M-58-61H47L59-49V61H-58Z',dark,2)+
    rect(-53,-58,105,110,hatch,1,1)+rect(-41,-61,78,47,ink,2)+
    rect(-33,-61,69,45,metal,3)+rect(11,-56,16,35,ink,1)+
    rect(-43,-4,85,65,paper,2)+rect(-43,-4,85,11,gray,1,1)+
    lines(-36,21,72,4,10,gray,.8)+label(-7,40,'079',20)+
    rect(-54,46,7,9,paper,0,1)+rect(47,46,7,9,paper,0,1)+screw(-47,-46)
  )
];

let serial = 0;
function itemArt(index) {
  const id = 'fd-p'+(++serial);
  const gradient = (name,colors) => `<linearGradient id="${id+name}">${colors.map((c,i)=>
    `<stop offset="${i/(colors.length-1)}" stop-color="${c}"/>`).join('')}</linearGradient>`;
  return `<svg class="fd-art" viewBox="-90 -90 180 180" stroke="${ink}" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true">
    <defs>${gradient('m',[gray,light,paper,light,gray,'#63645f',light])}
      ${gradient('r',[ink,gray,'#545550',dark,'#161615',dark])}
      <pattern id="${id}h" width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(37)">
        ${rect(0,0,4,4,gray,0,0)+rect(0,0,2.1,4,dark,0,0)}
      </pattern>
    </defs>
    ${plates[index]({metal:`url(#${id}m)`,rubber:`url(#${id}r)`,hatch:`url(#${id}h)`})}
  </svg>`;
}

const stills = [
  // The equipment room
  glow => rect(0,0,320,240,dark,0,0)+
    repeat(4,i=>group(`translate(${-27+i*98} -8)`,rect(0,0,95,191,ink)+
      repeat(7,j=>rect(5,j*26,85,24,'#444440')+lines(39,5+j*26,44,5,3,ink,2)+
        circle(14,11+j*26,3.5,j%2?gray:paper)+circle(24,11+j*26,2,gray))))+
    path('M0 180H320V240H0Z',gray)+
    repeat(4,i=>path(`M${215+i*12} 131q142 16 37 60T340 ${217+i*8}`,'none',3))+
    path('M58 54L105 40H237L263 52V163L235 174H81Z',gray,3)+
    path('M234 53L262 52V164L234 177Z',dark)+lines(241,87,15,12,4,ink,2)+
    rect(57,52,178,125,light,6,3)+rect(64,58,131,112,dark,10,2)+
    rect(70,64,119,100,ink,17,2)+rect(70,64,119,100,glow,17,0)+
    repeat(8,i=>path(`M${82+14*i} 71V156`,'none',.6,gray))+lines(75,77,109,6,14,gray,.6)+
    path('M73 119H83l5-4 3 7 4-22 3 38 3-17 3-2h12l4-4 3 7 4-22 3 38 3-17 3-2h12l4-4 3 7 4-22 3 38 3-17 3-2h18','none',2.3,'#fff')+
    lines(202,66,24,8,4,ink,2)+circle(214,118,10,dark)+circle(214,118,7,gray)+rect(203,144,22,13,ink)+
    rect(53,179,192,24,gray,2,3)+lines(60,185,44,4,4)+rect(139,184,90,12,ink)+
    path('M42 206H206L219 240H7Z',light,2)+
    repeat(36,i=>rect(46+i%12*13-Math.floor(i/12)*6,209+Math.floor(i/12)*10,11,8,dark)),
  // The northern approach
  glow => rect(0,0,320,240,light,0,0)+
    repeat(3,k=>repeat(14,i=>group(`translate(${i*27-8*k} ${137+k*15}) scale(${(16+12*Math.cos(i*13+k))/25+.48})`,
      path('M-1 0V-110L4 0M-15-89L0-148 17-85 11-87 25-51 15-59 35-19 24-21 37-2H-31L-21-27-33-15-14-60-24-52-7-93Z',
      ['#b6b6ae','#969790','#82837d'][k],0))))+
    path('M0 161H320V240H0Z','#666760',0)+
    path('M154 157Q214 165 172 180T254 240H55Q99 201 154 189T154 157Z',gray,0)+
    group('translate(155 106)',rect(0,16,62,40,dark)+path('M-8 17L14 0H53L70 17Z',ink)+
      rect(44,32,11,24,ink)+rect(9,27,26,12,paper)+path('M17 27V39M26 27V39')+circle(22,33,45,glow,0))+
    path('M0 47Q60 100 175 112T294 72','none',1)+
    repeat(3,i=>group(`translate(${[44,96,135][i]} ${[200,177,162][i]}) scale(${[1.4,.82,.5][i]})`,
      path('M-4 0L-2-126H2L5 0ZM-20-113H20V-109H-20Z',dark)))+
    circle(110,148,3,'white',0)+circle(110,148,26,glow,0)+
    path('M-10 0H26L12 196 54 221 0 210M274 0H300L282 83 291 213 249 223 266 183Z',dark)+
    repeat(60,i=>path(`M${(i*53)%320} ${179+(i*3)%58}l${i%9-4} -${1+i%14}`,'none',i%2+1,dark)),
  // The isolation wing
  glow => rect(0,0,320,240,gray,0,0)+
    path('M0 0L131 89V149L0 240ZM320 0L189 89V149L320 240Z',dark)+
    path('M0 240L131 149H189L320 240Z',dark)+
    path('M0 100L132 116V122L0 127ZM320 100L188 116V122L320 127Z',ink)+
    repeat(5,i=>group(`translate(160 119) scale(${.27+i*i*.052})`,
      path('M-128-87V91H128V-87Z','none',1,ink)+
      path('M-100-75L0-75H100M-70-84L-69-79H69L70-84Z',ink)+
      path('M-28-86L-23-75H23L28-86Z',paper)+
      path('M-127-61L-98-48V71L-127 91ZM127-61L98-48V71L127 91Z',ink,2)+
      path('M-119-49L-105-42V55L-119 71ZM119-49L105-42V55L119 71Z',dark)+
      path('M-117-30L-107-26V-9L-117-10ZM117-30L107-26V-9L117-10Z',gray)))+
    rect(132,89,56,60,dark)+rect(144,98,32,51,ink)+rect(149,106,22,10,gray)+
    path('M144 148L176 147V149H144ZM150 149H173L215 240H98Z',glow,0)+
    path('M145 148H175','none',2,'white')+circle(160,149,22,glow,0)+
    path('M0 137L132 126M320 137L188 126','none',3,gray)
];
function photograph(index) {
  const id = 'fd-s'+(++serial);
  return `<svg class="fd-still" viewBox="0 0 320 240" aria-hidden="true" stroke="${ink}">
    <defs>
      <radialGradient id="${id}g"><stop stop-color="#ffffee" stop-opacity=".86"/><stop offset="1" stop-color="#ffffee" stop-opacity="0"/></radialGradient>
      <radialGradient id="${id}v" r=".65"><stop offset=".43" stop-opacity="0"/><stop offset="1" stop-opacity=".77"/></radialGradient>
      <pattern id="${id}p" width="5" height="3" patternUnits="userSpaceOnUse">${rect(0,0,5,1,ink,0,0)}</pattern>
      <filter id="${id}n"><feTurbulence type="fractalNoise" baseFrequency=".57" numOctaves="2"/><feColorMatrix type="saturate" values="0"/></filter>
    </defs>
    ${stills[index](`url(#${id}g)`)}
    ${rect(0,0,320,240,`url(#${id}v)`,0,0)}
    <rect width="320" height="240" fill="url(#${id}p)" opacity=".38"/>
    <rect width="320" height="240" filter="url(#${id}n)" opacity=".38"/>
    ${label(53,24,'CAM / 0'+(index+1),10,paper)+label(272,222,missions[index].time,10,paper)}
  </svg>`;
}

const button = (action,cls,inner,attrs='') => `<button type="button" class="fd-${cls}" data-fd="${action}" ${attrs}>${inner}</button>`;
const title = text => `title="${text}" aria-label="${text}"`;
const tabs = (labels,current) => `<div class="fd-tabs" role="group" aria-label="筛选">${labels.map((text,i)=>
  button('filter'+i,'tab',text,`aria-pressed="${i===current}"`)).join('')}</div>`;
const track = (api,n) => {
  api.state.tracked = n;
  api.state.target = missions[n].site;
  api.save();
};

// Both views use the same native, focus-trapped inspection surface.
function install(root,api,view) {
  const events = new AbortController();
  const on = (name,fn) => root.addEventListener(name,fn,{signal:events.signal});
  const {icon} = api;
  root.innerHTML = '<div class="fd-page"></div><dialog class="fd-inspector" aria-label="证物检查"></dialog>';
  const page = root.querySelector('.fd-page');
  const modal = root.querySelector('.fd-inspector');
  let zoom, angle, x, y, drag;
  function transform() {
    modal.querySelector('.fd-object').style.transform = `translate(${x}px,${y}px) rotate(${angle}deg) scale(${zoom})`;
    modal.querySelector('output').textContent = Math.round(zoom*100)+'%';
    modal.querySelector('[data-fd=minus]').disabled = zoom<=.5;
    modal.querySelector('[data-fd=plus]').disabled = zoom>=4;
  }
  function adjust(op) {
    if(op==='close') { modal.close(); drag=null; return; }
    if(op==='rotate') angle+=90;
    if(op==='reset') {x=y=angle=0; zoom=1;}
    if(op==='plus'||op==='minus') {
      const old=zoom;
      zoom=Math.max(.5,Math.min(4,zoom+(op==='plus'?.25:-.25)));
      x*=zoom/old; y*=zoom/old;
    }
    transform();
  }
  function inspect(name,code,picture,caption) {
    const rotate = '<svg viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.7" fill="none" stroke-linejoin="round"><path d="M4 12a8 8 0 1 0 3-6M3 3v6h6M9 12h6v5H9z" transform="translate(24) scale(-1 1)"/></svg>';
    modal.innerHTML = `<div class="fd-lab">
      <div class="fd-labtop"><span>${code}</span><b>${name}</b>
        ${button('close','x',icon('close'),title('关闭检查')+' autofocus')}</div>
      <div class="fd-stage"><div class="fd-object">${picture}</div></div>
      <div class="fd-caption">${caption}</div>
      <div class="fd-controls">
        ${button('minus','opt',icon('minus'),title('缩小'))}<output></output>
        ${button('plus','opt',icon('plus'),title('放大'))}
        ${button('rotate','opt',rotate,title('顺时针旋转 90°'))}
        ${button('reset','opt',icon('reset'),title('复位'))}
      </div></div>`;
    adjust('reset');
    modal.showModal();
  }
  on('wheel',e=>{
    if(!modal.open || !e.target.closest('.fd-stage')) return;
    e.preventDefault();
    adjust(e.deltaY>0?'minus':'plus');
  });
  on('pointerdown',e=>{
    const stage=e.target.closest('.fd-stage');
    if(!stage || !e.isPrimary) return;
    stage.setPointerCapture(e.pointerId);
    drag={x:e.clientX-x,y:e.clientY-y};
  });
  on('pointermove',e=>{
    if(!drag || !e.isPrimary) return;
    x=e.clientX-drag.x;
    y=e.clientY-drag.y;
    transform();
  });
  on('lostpointercapture',()=>{drag=null;});
  on('keydown',e=>{
    if(!modal.open) return;
    e.stopPropagation();
    const key={Escape:'close','+':'plus','=':'plus','-':'minus','0':'reset',r:'rotate'}[e.key];
    if(key){ e.preventDefault(); adjust(key); }
  });
  const handle = view(page,api,inspect);
  on('click',e=>{
    const el=e.target.closest('button[data-fd]');
    if(!el) return;
    if(modal.open) { adjust(el.dataset.fd); return; }
    handle(el.dataset.fd);
    if(!el.isConnected && page.isConnected && !e.detail) {
      (page.querySelector(`[data-fd="${el.dataset.fd}"]`) || page.querySelector('button'))?.focus();
    }
  });
  return ()=>{
    events.abort();
    if(modal.open) modal.close();
    page.remove();
    modal.remove();
  };
}

function missionView(page,api,inspect) {
  const {state:s,icon} = api;
  let active=missions[s.tracked] ? s.tracked : 0;
  let filter=0;
  const done = n => s.done.includes(n);
  const progress = n => {
    const m = missions[n];
    if(done(n)) return [true,true];
    return [m.file ? s.visited.includes(m.file) : s.equipped==='手电筒', s.trips.includes(m.site)];
  };
  const rows = () => missions.map((_,n)=>n).filter(n=> !filter || (filter===2)===done(n));
  const next = () => missions.map((_,n)=>(n+active+1)%missions.length).find(n=>!done(n));
  function listRow(n) {
    const m=missions[n];
    const count=progress(n).filter(Boolean).length;
    const status=done(n)?'已完成':count===2?'待提交':s.tracked===n?'追踪中':count?'进行中':'未追踪';
    const glyph=[
      '<path d="M5 12h4l3-8 4 16 4-12 3 6h4M8 3a14 14 0 0 0 0 26M24 3a14 14 0 0 1 0 26"/>',
      '<path d="M2 25l11-19 7 12 4-7 7 14M6 29h20M4 21h15m4 0h5M10 14h6"/>',
      '<path d="M2 27h28M6 27V5h16v22M6 5l12-3v28L6 27m7-10h1M25 8l4 2v14l-4 1"/>'
    ][n];
    return button('select'+n,'order',`
      <svg class="fd-sigil" viewBox="0 0 32 32" stroke="currentColor" fill="none" stroke-width="1.6" aria-hidden="true">${glyph}</svg>
      <span class="fd-id">OP–${number(n+1)}</span><small>${status}</small>
      <strong>${m.name}</strong>${icon('right')}
      <span class="fd-site">${m.site}</span><span class="fd-count">${count} / 2</span>`,
      `aria-pressed="${active===n}"`);
  }
  function sheet() {
    const m=missions[active];
    const checks=progress(active);
    const count=checks.filter(Boolean).length;
    const first=!checks[0];
    const action=done(active)? (next()===undefined?'返回首页':'下一任务') :
      count===2?'提交任务':first?(m.file?'查阅档案':'打开背包'):'前往地图';
    const steps=m.steps.slice();
    if(active===2 && !checks[1] && s.site===m.site) steps[1]='先离站，再返回 Site-19';
    return `<div class="fd-folder">
      <div class="fd-sheet">
        <div class="fd-ref"><span>FIELD ORDER &nbsp; / &nbsp; OP–${number(active+1)}</span>
          <span class="fd-location">${icon('pin')}${m.site}</span></div>
        <div class="fd-brief">
          ${button('inspect','photo',photograph(active)+`<span>FIG. ${number(active+1)} &nbsp; ${m.photo}${icon('search')}</span>`,title('检查照片 · '+m.photo))}
          <div class="fd-copy"><h2>${m.name}</h2><p>${m.brief}</p></div>
        </div>
        <div class="fd-checks">
          <div class="fd-sub"><b>行动目标</b><i></i><strong>${number(count)} / 02</strong></div>
          ${steps.map((text,i)=>button('step'+i,'step',
            `<span class="fd-box">${checks[i]?'✓':''}</span><span>${text}</span>${icon('right')}`,
            `data-complete="${checks[i]}" aria-label="${checks[i]?'已达成':'未达成'} · ${text}"`)).join('')}
        </div>
        <div class="fd-reward">
          <div>${done(active)?'已获奖励':'任务奖励'} <b>+${m.reward}</b> 点</div>
          ${button('evidence','side',icon('box')+'关联证物')}
          ${button('advance','go',action+icon('arrow'))}
        </div>
      </div></div>`;
  }
  function render() {
    const visible=rows();
    if(visible.length && !visible.includes(active)) active=visible[0];
    page.innerHTML=`<div class="fd-orders">
      <div class="fd-queue">
        ${tabs(['全部','未完成','已完成'],filter)}
        <div class="fd-list">${visible.map(listRow).join('')}</div>
        <div class="fd-summary">任务完成度 <span>${number(s.done.length)} / ${number(missions.length)}</span>
          <div>${missions.map((_,n)=>`<i class="${done(n)?'fd-filled':''}"></i>`).join('')}</div></div>
      </div>
      ${visible.length?sheet():`<div class="fd-empty">${icon('folder')}<b>${filter===2?'尚无已完成任务':'已完成所有任务'}</b>${button('filter0','side','查看全部任务')}</div>`}
    </div>`;
  }
  function openBag(item) {
    s.fieldItem=item;
    api.save();
    api.go('bag');
  }
  function navigate(step) {
    const m=missions[active];
    track(api,active);
    if(step===0) return m.file? api.go('archive',m.file) : openBag(0);
    if(s.site===m.site && !s.trips.includes(m.site)) {
      api.toast('先经站点地图前往其他站点，再返回 '+m.site);
    }
    api.go('map');
  }
  render();
  return action=>{
    const i=Number(action.slice(-1));
    const m=missions[active];
    if(action.startsWith('filter')) filter=i;
    if(action.startsWith('select')) {active=i;track(api,i);}
    if(action.startsWith('step')) return navigate(i);
    if(action==='inspect') return inspect(m.photo,m.site,photograph(active),m.note);
    if(action==='evidence') return openBag(active+4);
    if(action==='advance') {
      if(done(active)) {
        const n=next();
        if(n===undefined) return api.go('home');
        filter=0;
        active=n;
        track(api,n);
      } else {
        const step=progress(active).indexOf(false);
        if(step!==-1) return navigate(step);
        s.done.push(active);
        s.points+=m.reward;
        filter=0;
        api.save();
        api.toast('「'+m.name+'」已完成，获得 '+m.reward+' 点');
      }
    }
    render();
  };
}

function bagView(page,api,inspect) {
  const {state:s,icon}=api;
  let active=inventory[s.fieldItem]?s.fieldItem:0;
  let filter=0;
  const category = n => Math.floor(n/4)+1;
  const equipped = n => inventory[n][0]===s.equipped;
  const slot = n => button('pick'+n,'slot',
    `<span class="fd-slotnum">${number(n+1)}</span>${itemArt(n)}
    ${equipped(n)?'<span class="fd-worn">装备</span>':''}
    <span class="fd-name">${inventory[n][0]}</span>`,
    `aria-pressed="${active===n}" ${title(inventory[n][0])}`);
  function render() {
    const list=inventory.map((_,i)=>i).filter(i=>!filter || category(i)===filter);
    if(!list.includes(active)) active=list[0];
    const [name,code,desc,link]=inventory[active];
    const worn=equipped(active);
    const tool=category(active)===1;
    const current=inventory.findIndex((_,n)=>equipped(n));
    page.innerHTML=`<div class="fd-bag">
      <div class="fd-pocket">
        <div class="fd-categories">${tabs(categories,filter)}
          <span>${number(list.length)} / ${inventory.length}</span></div>
        <div class="fd-gridbox">
          <div class="fd-grid">${list.map(slot).join('')}${repeat(inventory.length-list.length,()=>'<div class="fd-blank" aria-hidden="true"></div>')}</div>
        </div>
        <div class="fd-equipped">${button('reel','reel',icon('play')+'证物特写')}${icon('box')}当前装备
          ${current>=0?button('current','link',inventory[current][0]+icon('right')):'<span>未装备</span>'}
        </div>
      </div>
      <div class="fd-item">
        ${button('inspect','display',
          `<span class="fd-fig">FIG. ${number(active+1)}</span><span class="fd-reticle"></span>${itemArt(active)}
          <span class="fd-ruler"></span>${icon('search')}`,title('检查物品 · '+name))}
        <div class="fd-info">
          <div class="fd-title"><h2>${name}</h2><small>${worn?'已装备':categories[category(active)]}</small><span>${code}</span></div>
          <p>${desc}</p>
        </div>
        <div class="fd-actions">
          ${button('linked',tool?'side':'go',link+icon('arrow'))}
          ${tool?button('equip','go',icon('box')+(worn?'卸下工具':'装备工具'),`aria-pressed="${worn}"`):
          button('inspect','side',icon('search')+'检查物品')}
        </div>
      </div></div>`;
  }
  render();
  return action=>{
    const [name,code,desc,,destination]=inventory[active];
    if(action==='reel') return api.go('reel',active);
    if(action==='inspect') return inspect(name,code,itemArt(active),desc);
    if(action==='linked') {
      if(typeof destination==='number') {
        track(api,destination);
        return api.go('missions');
      }
      return destination==='079'?api.go('archive',destination):api.go(destination);
    }
    if(action==='equip') {
      s.equipped=equipped(active)?'':name;
      api.toast((s.equipped?'已装备':'已卸下')+name);
    }
    if(action==='current') {active=inventory.findIndex((_,n)=>equipped(n)); filter=0;}
    if(action.startsWith('filter')) filter=Number(action.slice(6));
    if(action.startsWith('pick')) active=Number(action.slice(4));
    render();
    s.fieldItem=active;
    api.save();
  };
}
window.installMissions = (root,api)=>install(root,api,missionView);
window.installBag = (root,api)=>install(root,api,bagView);
window.evidenceArt=itemArt;
})();
