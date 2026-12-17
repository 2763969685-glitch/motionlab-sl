(() => {
  "use strict";
  // The transport diagram and its distances belong to the fictional archive.
  const sites = [
    {id:"Site-19", name:"研究站", x:157, y:288, note:"研究与档案中枢。联运站台经中央廊道通往 02 研究区。", rooms:[
      ["lab","02 研究区","lab","透过隔音玻璃，能看到仍在运转的样本分析仪。"],
      ["file","档案室","files","纸质报告按项目编号封存。可在此调阅收容档案。"],
      ["rail","联运站台","rail","专列停靠一号月台，可前往计算机设施和林区观测哨。"],
      ["med","医疗室","med","应急药品存放在冷藏柜内，值班台灯亮着。"],
      ["obs","观察室","lens","三块监视屏同步显示相邻收容室的画面。"],
      ["vault","低危收容区","box","穿过两道气闸，是一排贴有项目编号的独立舱室。"],
      ["power","配电室","power","备用电源已接入。变压器发出细微的嗡鸣。"],
      ["store","样本库","lab","低温储存柜旁放着刚刚打印的移交清单。"]
    ]},
    {id:"Site-15", name:"计算机设施", x:430, y:160, note:"电子设备隔离设施。旧电脑信号由一层的监控中心接收。", rooms:[
      ["sig","监控中心","lens","主屏上，一串来自旧电脑的异常信号反复出现。"],
      ["main","主机房","server","老式终端被单独封装，接线板上留有磨损的编号。"],
      ["rail","联运站台","rail","站名牌下方的电子钟总比列车上的慢一秒。"],
      ["radio","通信室","signal","两排接收机保持静默，只有第三频道不时亮起。"],
      ["air","冷却站","power","冷却水从机柜下方的管道流入循环水箱。"],
      ["drive","磁带库","files","铁架上存放着历年的运行日志和离线备份。"],
      ["net","隔离机房","server","机柜之间没有互联线缆，记录纸带从桌沿垂落。"],
      ["fix","检修室","box","工作台上放着一台拆开的显像管监视器。"]
    ]},
    {id:"Area-12", name:"林区观测哨", x:704, y:304, note:"北部山林的观测前哨。夜间巡查时请记得携带手电筒。", rooms:[
      ["watch","林区观测哨","lens","望远镜对准林线下的一块空地，玻璃上凝着一层白雾。"],
      ["lab","野外实验室","lab","土样和松针标本按采集日期排放在窗边。"],
      ["rail","联运站台","rail","轨道没入松林。站台尽头的灯光正缓慢扫过山坡。"],
      ["post","值班室","signal","桌上摊开一张手绘的林区巡查图，纸角压着一枚钥匙。"],
      ["gear","装备库","box","整排防水箱沿墙摆放，柜门上贴着夜间装备清单。"],
      ["file","观测档案室","files","天气记录和底片存放在两组密封档案柜内。"],
      ["gen","发电间","power","发电机保持低速运转，为山脊上的观测塔供电。"],
      ["med","救护站","med","折叠担架靠在门口，远处能听见通风机的声音。"]
    ]}
  ];
  const links = [
    {a:0,b:1,line:"R-01",km:126,time:14,track:"M157 288H246L374 160H430",via:"北岭高架桥",x:297,y:181},
    {a:1,b:2,line:"R-02",km:148,time:16,track:"M430 160H484L628 304H704",via:"松林隘口",x:551,y:183},
    {a:0,b:2,line:"R-03",km:212,time:20,track:"M157 288L250 381H627L704 304",via:"白河大桥",x:439,y:408}
  ];
  const glyphs = {
    lab:"M9 3h6M10 3v7L4 19q-1 2 2 2h12q3 0 2-2l-6-9V3M7 15h10",
    files:"M3 4h18v4H3zM5 8v13h14V8M10 12h4",
    rail:"M5 15V6q0-3 3-3h8q3 0 3 3v9q0 2-2 2H7q-2 0-2-2zM5 10h14M9 13h.1m6 0h.1M8 17l-3 4m11-4 3 4M7 20h10",
    med:"M9 3h6v6h6v6h-6v6H9v-6H3V9h6z",
    lens:"M2 12q10-16 20 0-10 16-20 0zM15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0z",
    box:"M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5M12 12v10",
    power:"M14 2L4 14h7l-1 8 10-12h-7z",
    server:"M3 4h18v6H3zM3 14h18v6H3zM7 7h1m-1 10h1",
    signal:"M12 6v15M8 21l4-11 4 11M7 4q-4 4 0 8m10-8q4 4 0 8M4 1q-7 7 0 14M20 1q7 7 0 14",
    locate:"M20 12a8 8 0 1 1-16 0 8 8 0 1 1 16 0zM12 1v6m0 10v6M1 12h6m10 0h6M12 11v2",
    route:"M7 6a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0zM22 18a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0zM7 6h10a3 3 0 0 1 0 6H7a3 3 0 0 0 0 6h10"
  };
  const glyph = key => '<svg aria-hidden="true" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8" fill="none" stroke-linecap="round" stroke-linejoin="round"><path d="'+glyphs[key]+'"/></svg>';
  const repeat = (n, fn) => Array.from({length:n}, (_,i)=>fn(i)).join("");
  const clamp = (v,min,max)=>Math.max(min,Math.min(max,v));
  const rng = seed => () => ((seed = (Math.imul(seed,1664525) + 1013904223) >>> 0) / 4294967296);
  const floorCode = f => f ? "B1" : "1F";
  const lineFor = (from,to) => links.find(l=>(l.a===from && l.b===to)||(l.b===from && l.a===to));
  const at = (x,y) => 'left:'+x/8.6+'%;top:'+y/5.2+'%';
  const layout = [
    [[125,45,264,173],[492,70,254,148],[89,302,296,158],[465,302,264,171]],
    [[117,77,279,141],[464,47,235,171],[131,302,237,167],[525,302,250,143]],
    [[170,46,227,172],[467,78,270,140],[84,302,292,136],[493,302,217,165]]
  ];
  function roomsFor(site,floor) {
    return sites[site].rooms.slice(floor*4,floor*4+4).map(([id,name,icon,note],i)=>{
      const [left,top,w,h] = layout[(site+floor)%3][i];
      return {id:sites[site].id.slice(-2)+"-"+id,name,icon,note,left,top,w,h,x:left+w/2,y:top+h/2,code:(floor?"B":"A")+"–0"+(i+1)};
    });
  }
  const building = (site,key) => key && roomsFor(site,1).some(r=>r.id===key) ? 1:0;
  const mapFrame = svg => '<svg class="mp-cartography" viewBox="0 0 860 520" preserveAspectRatio="none" aria-hidden="true">'+svg+'</svg>';
  function blueprint(rooms,room,pick,otherFloor) {
    const geometry = rooms.map(({left:x,top:y,w,h,icon},i)=>{
      const top = i < 2;
      const angle = top ? 1 : -1;
      // Each wing opens onto the same transfer corridor. Mirror bottom wing door swings.
      const tx = Math.round(w/2), ty = angle>0 ? y : y+h;
      const storage = ["files","box","server"].includes(icon);
      const fixture = storage ? "mp-stacks" : ["lens","signal","lab"].includes(icon) ? "mp-bench" : "mp-machine";
      return `<g transform="translate(${x} ${ty}) scale(1 ${angle})">
        <path fill="${i===pick?"#eadcd6":"#e5e4dc"}" stroke="#393934" stroke-width="5" d="M${tx-14} ${h}H0V24L24 0H${w}V${h}H${tx+14}"/>
        <g stroke="#62615c" stroke-width="1.4" fill="none">
          <path d="M${tx-14} ${h}v-28a28 28 0 0 1 28 28M${tx-14} ${h}h28" />
          <path d="M${w-15} 2v${h-4}M${w-4} 4l-10 10m10-4-10 10m10-4-10 10M5 38h13v${h-53}H5z"/>
          <path fill="url(#mp-hatch)" d="M${w-69} 3h52v34h-52z"/>
          <path d="M${w-69} 3l52 34m-52 0 52-34"/>
          ${repeat(2,j=>`<use href="#${fixture}" x="${32+60*j}" y="9"/>`)}
          <use href="#mp-bench" x="26" y="${h-31}"/>
          <use href="#${fixture}" x="${w-76}" y="${h-31}"/>
          <path stroke="#f7f6f1" stroke-width="3" d="M43 0h38m9 0h30m9 0h24M0 51v49"/>
        </g>
        <path stroke="#292925" stroke-width="5" d="M0 ${h}v-8M${w} ${h}v-8M24 0h8M${w} 0h-8"/>
      </g>`;
    }).join("");
    const start = otherFloor ? {x:430,y:260} : rooms[room];
    const end = rooms[pick];
    const path = (otherFloor||pick!==room) ? `<path stroke="#fffdf4" stroke-width="7" d="M${start.x} ${start.y}V260H${end.x}V${end.y}"/><path class="mp-motion" stroke="var(--red)" stroke-width="3.8" stroke-dasharray="7 7" d="M${start.x} ${start.y}V260H${end.x}V${end.y}"/>` : "";
    return mapFrame(`<defs>
      <pattern id="mp-hatch" width="5" height="5" patternUnits="userSpaceOnUse"><path stroke="#939389" stroke-width=".75" d="M0 5 5 0"/></pattern>
      <g id="mp-bench"><path d="M0 0h48v12H0zM24 0v12M4 5h8v4H4zM34 4h6v5h-6z"/><path d="M8 14h9v6H8zM30 14h9v6h-9z"/></g>
      <g id="mp-stacks"><path d="M0 0h43v22H0zM0 7h43M0 14h43M11 0v22M22 0v22M33 0v22"/></g>
      <g id="mp-machine"><path d="M0 0h47v23H0zM24 0v23"/><circle cx="12" cy="11.5" r="7"/><circle cx="35" cy="11.5" r="7"/></g>
      <g id="mp-stairs"><rect width="42" height="67" fill="#eeede8" stroke-width="2.5"/><path d="${repeat(9,i=>'M0 '+(7*i+6)+'h42')}M21 0v67"/></g>
    </defs>
    <g fill="none" stroke="#929187" stroke-width="1">
      <path stroke-dasharray="9 4 2 4" d="M58 0v520M803 0v520M0 22H860M0 496H860M430 0v520"/>
      <path d="M68 21v475m-3-471 6-6m-6 480 6-6m720-471v474m-3-471 6-6m-6 480 6-6M76 31h706M76 486h708"/>
      <path d="${rooms.map(r=>'M'+r.left+' 27v9M'+(r.left+r.w)+' 27v9M'+r.left+' 482v9M'+(r.left+r.w)+' 482v9').join("")}"/>
    </g>
    <g stroke="#44453f" fill="#e8e7df" stroke-width="3.5">
      <path fill="url(#mp-hatch)" d="M405 76h50v126h-50zM395 315h69v119h-69z"/>
      <path d="M417 224V98h24v126M417 298v105h24V298"/>
      <path d="M53 240h30v-22h671v22h53v40h-53v22H83v-22H53Z"/>
      <path stroke-width="1.2" d="M83 239h315M462 239h292M83 281h315M462 281h292M89 239v42m655-42v42M110 219v20m629-20v20M110 281v20m629-20v20"/>
      <path stroke-width="1.2" stroke-dasharray="8 6" d="M0 260h860"/>
      <use href="#mp-stairs" x="${rooms[0].left-44}" y="149"/>
      <use href="#mp-stairs" x="${rooms[3].left+rooms[3].w+3}" y="304"/>
      <path stroke-width="1.5" fill="url(#mp-hatch)" d="M165 222h45v13h-45zM661 285h45v13h-45zM323 285h35v13h-35zM535 222h42v13h-42z"/>
      <g fill="#4b4b45" stroke-width="1">${repeat(8,i=>'<path d="M'+(101+i*92)+' 221h8v8h-8zm0 70h8v8h-8z"/>')}</g>
      <path fill="#383934" d="M406 241l5-5h38l5 5v38l-5 5h-38l-5-5z"/>
      <path fill="none" stroke="#f6f5ee" stroke-width="2" d="M422 270v-20l-5 6m5-6 5 6m11-6v20l-5-6m5 6 5-6"/>
    </g>
    ${geometry}<g fill="none">${path}</g>
    <g font-family="var(--mono)" font-size="10" fill="#676760" text-anchor="middle">
      ${rooms.map((r,i)=>'<text x="'+r.x+'" y="'+(i<2? r.top-9:r.top+r.h+16)+'">'+r.code+' / '+r.w+'0</text>').join("")}
      <text x="430" y="68">LIFT</text><text x="430" y="451">LIFT</text>
      <text x="144" y="254">W</text><text x="710" y="254">E</text>
    </g>`);
  }
  // Contours are cached so dragging and zooming never redraw the survey.
  function survey() {
    const rand = rng(7742);
    const contours = [[30,40,28,10],[753,60,20,7],[366,610,24,8],[940,473,17,7],[-50,510,15,6],[418,262,8,7]].map(([x,y,n,gap],s)=>
      repeat(n,i=>{
        const pts=repeat(100,j=>{
          const a=j*Math.PI/50,r=(i+2)*gap*(1+.13*Math.sin(5*a+s)+.08*Math.cos(3*a)+.025*Math.sin(13*a));
          return Math.round(x+r*(s===5?2:1.45)*Math.cos(a))+" "+Math.round(y+r*Math.sin(a))+" ";
        });
        return '<path opacity="'+(i%5===0?.48:.29)+'" d="M'+pts+'Z"/>';
      })).join("");
    const forest = repeat(160,()=> {
      const x=Math.round(860*rand()), y=Math.round(520*rand());
      if(x<300 && y>140 || x>480 && y>360 || x>200 && x<600 && y<100) return "";
      return '<path d="M'+x+' '+y+'l-4 7h8z m0 8v3"/>';
    });
    const river = "M218 -5C238 49 378 23 375 82S489 196 605 228 549 332 519 346 518 397 609 466L717 539";
    return `<g fill="none" stroke="#86867a" stroke-width="1.1">${contours}<g opacity=".53">${forest}</g>
      <path d="${river}" stroke-width="14"/><path d="${river}" stroke="#d3d2ca" stroke-width="11"/>
      <path d="M0 377L157 288 168 167 129 121 188 60V0M430 160L647 0M704 304L803 215 878 230M704 304L688 428 771 514M157 288L-9 250M430 160L357 324 256 444 256 520" stroke-dasharray="10 3" stroke-width="2"/>
      <path d="M0 79L53 54 267 198 307 269 544 310 806 181 860 191M-9 470L193 429 240 388 260 410 374 415 443 521" stroke-width="2.2" stroke-dasharray="2 6"/>
      <g fill="#797a70" opacity=".65" stroke="none">${sites.map(s=>repeat(23,()=>'<rect x="'+Math.floor(s.x+rand()*83-45)+'" y="'+Math.floor(s.y+rand()*67-28)+'" width="'+Math.floor(3+rand()*15)+'" height="5"/>')).join("")}</g>
      </g>
      <g font-family="var(--mono)" font-size="12" fill="#69695f">
        <text x="262" y="462">△ 643</text><text x="666" y="94">△ 797</text><text x="62" y="107">△ 925</text>
      </g>
      <g font-family="var(--song)" font-size="15" font-weight="600" letter-spacing="6" text-anchor="middle" fill="#69695f">
        <text x="139" y="152">北岭</text><text x="418" y="310">白河谷地</text><text x="754" y="177">松林隘口</text>
      </g>`;
  }
  let terrain;
  function railMap(site,pick) {
    if(!terrain) terrain = survey();
    const active = lineFor(site,pick);
    const tracks = links.map(l=>{
      const selected = l===active;
      const color = selected ? "var(--red)" : "#54544d";
      return `<g fill="none" stroke-linejoin="round">
        <path d="${l.track}" stroke="#faf9f4" stroke-width="14"/>
        <path d="${l.track}" stroke="${color}" stroke-width="8"/>
        <path d="${l.track}" stroke="#faf9f4" stroke-width="3.2" stroke-dasharray="${selected?"9 11":"2 5"}" class="${selected?"mp-motion":""}" style="animation-direction:${l.a===site?"normal":"reverse"}"/>
        <g transform="translate(${l.x} ${l.y})"><rect fill="#f4f3ed" stroke="${color}" stroke-width="1.6" x="-24" y="-12" width="48" height="24"/>
        <text font-family="var(--mono)" font-size="15" text-anchor="middle" fill="${color}" y="5">${l.line}</text></g>
      </g>`;
    }).join("");
    return mapFrame(terrain+tracks);
  }

  // Small elevation drawings in the dossier identify the facility being inspected.
  function elevation(site) {
    const trees = (x,h,n)=> repeat(n,i=>{
      const height=h*(1+.33*Math.sin(i*99+x));
      return `<path fill="#93948c" stroke="none" transform="translate(${x+9*i} 79) scale(${height/40})" d="M0-40L-5-26H-3L-7-17H-5L-10-5H-2V0H2V-5H10L5-17H7L3-26H5Z"/>`;
    });
    const windows = (x,y,n,w,h,gap=3)=> `<path stroke="none" fill="#55554e" d="${repeat(n,i=>'M'+(x+(w+gap)*i)+' '+y+'h'+w+'v'+h+'h-'+w+'Z')}"/>`;
    const mast = (x,y)=> `<path fill="none" d="M${x} ${y}v-25m-6 12h12m-10-6h8m-14 19 10-14 10 14"/>`;
    const art = [
      `<path d="M46 79V39H132V24H209V43H274V79Z"/>${mast(179,24)}
        <path fill="#babbb2" d="M128 24H138V79H128ZM208 42H218V79H208ZM116 51H221V79H116Z"/>
        <path d="M30 79V64H113V79ZM228 79V58H283V79ZM131 50V38H207V50Z"/>
        <path fill="#383832" d="M147 79V59H193V79Z"/><path stroke="#d7d7cf" d="M170 59V79"/>
        ${windows(53,45,8,6,6)}${windows(53,55,8,6,5)}${windows(221,47,6,6,6)}${windows(147,30,6,5,5)}
        ${windows(36,68,6,9,5)}${windows(235,62,9,2,13)}
        <path stroke-width="2.5" d="M43 39H130M125 24H211M205 43H278M108 52H228M28 64H115M226 58H286"/> `,
      `<path d="M63 79V48H95V22H160V39H241V79Z"/>${mast(139,22)}${mast(203,39)}
        <path d="M113 79V43H170V79ZM174 79V49H259V79ZM41 79V61H88V79Z"/>
        <path fill="#94958c" d="M108 79V43H116V79ZM160 78V39H169V78ZM84 61H90V79H84Z"/>
        ${windows(100,28,7,5,8)}${windows(121,47,8,3,23)}${windows(180,53,12,4,20,2)}${windows(46,66,5,4,7)}
        <path stroke-width="2.5" d="M39 61H91M92 22H163M107 42H173M61 48H98M172 49H262"/>
        <path fill="#404039" d="M91 79V63H109V79Z"/>
        <path fill="#e0e1d9" d="M230 21Q235 42 257 38L230 21Z"/><path d="M245 38V49M240 30L249 20"/> `,
      `${trees(38,43,8)}${trees(210,38,7)}
        <path d="M115 78V56L152 40L189 56V78Z"/>
        <path stroke-width="3" d="M106 59L152 40L198 59M181 35H218M182 22H217"/>
        <path fill="none" stroke-width="2" d="M185 79L192 35L214 79M211 78L206 35L185 79"/>
        <path d="M184 23H215V34H184Z"/>${mast(195,23)}
        <path fill="#353731" d="M142 79V59H159V79Z"/>
        ${windows(120,60,2,6,8)}${windows(166,60,2,6,8)}${windows(187,25,5,4,6,1)}
        ${trees(84,37,3)}${trees(231,51,3)}`
    ];
    return `<div class="mp-elevation"><svg viewBox="0 0 320 93" aria-hidden="true">
      <g fill="none" stroke="#a3a499" stroke-width=".8" stroke-dasharray="3 3">
        <path d="M8 24H312M8 43H312M8 61H312M95 6V87M160 6V87M229 6V87"/>
      </g>
      <g fill="#efeee8" stroke="#35352f" stroke-width="1.2">${trees(13,24,13)}${trees(202,26,12)}
        ${art[site]}
        <path d="M8 79H312M50 84H265M15 76V82M305 76V82"/>
      </g>
    </svg></div>`;
  }

  window.installMap = (root,api)=>{
    const state = api.state;
    const {icon} = api;
    const index = id => sites.findIndex(s=>s.id===id);
    const marked = key => Array.isArray(state.markers) && state.markers.includes(key);
    let site = Math.max(0,index(state.site));
    let floor = building(site,state.room);
    let rooms = roomsFor(site,floor);
    let room = Math.max(0,rooms.findIndex(r=>r.id===state.room));
    let current = rooms[room];
    let target = index(state.target);
    let regional = target>=0 && target!==site;
    let pick = regional ? target : room;
    let scale=1,panX=0,panY=0,drag=null,raf=0,trip=null;
    const get = query => root.querySelector(".mp-"+query);
    const selected = ()=>(regional ? sites:rooms)[pick];
    const action = (cmd,label,content,extra="")=>`<button type="button" data-mp="${cmd}" aria-label="${label}" title="${label}" ${extra}>${content}</button>`;
    const controls = () => `<div class="mp-strip">
      <div class="mp-segment">${action("local","站内平面",icon("grid")+"站内平面",'aria-pressed="'+!regional+'"')}${action("region","区域线路",glyph("route")+"区域线路",'aria-pressed="'+regional+'"')}</div>
      <div class="mp-utility">${action("locate","定位当前位置",glyph("locate")+"<span>定位</span>")}${action("out","缩小",icon("minus"))}${action("reset","重置视图","100%",'class="mp-zoom"')}${action("in","放大",icon("plus"))}</div>
    </div>`;
    function points(here) {
      return (regional?sites:rooms).map((r,i)=>{
        const isHere=i===here,markedHere=regional?state.target===r.id:marked(r.id);
        const status=(isHere?"当前位置，":"")+(markedHere?regional?"已跟踪，":"已标记，":"");
        const label = regional ? r.id+" "+r.name : r.name;
        const text = regional ? `<b>${r.id}</b><span>${r.name}</span>` : r.name;
        const content = `<span class="mp-node">${regional?"":glyph(r.icon)}</span><span class="mp-caption">${text}${markedHere?icon("pin"):""}</span>`;
        return action("place"+i,status+label,content,`class="mp-place ${isHere?"mp-here":""} ${regional?"mp-station":""}" aria-pressed="${pick===i}" style="${at(r.x,r.y)}"`);
      }).join("");
    }
    function layoutPanel(here) {
      const place=selected(),same=here===pick,siteInfo=sites[site];
      const link=regional?lineFor(site,pick):null;
      const list=(regional?sites:rooms).map((r,i)=>{
        const tracked = regional ? state.target===r.id : marked(r.id);
        const code=regional?r.id:r.code;
        const visited=regional && (r.id==="Site-19" || state.trips.includes(r.id));
        let tag = i===here?"当前位置":visited?"到访过":"";
        return action("item"+i,code+" "+r.name,`<span class="mp-code">${code}</span><span>${r.name}</span>
          ${tracked?icon("pin"):""}<small>${tag}</small>${icon("right")}`,'class="mp-item" aria-pressed="'+(i===pick)+'"');
      }).join("");
      const move = regional ? (same?"查看站内地图":"登车出发") : same && place.id==="19-file"?"调阅档案":same?"规划跨站路线":"前往此处";
      const flag = regional ? (state.target===place.id?"取消跟踪":"跟踪站点") : (marked(place.id)?"取消标记":"标记地点");
      return `<div class="mp-side">
        <div class="mp-title"><b>${siteInfo.id}</b><strong>${siteInfo.name}</strong></div>
        <div class="mp-position">${glyph("locate")}${floorCode(building(site,current.id))} · ${current.name}</div>
        <div class="mp-stock">${list}</div>
        ${elevation(regional?pick:site)}
        <div class="mp-readout">
          <div class="mp-heading">${glyph(regional?"rail":place.icon)}<strong>${link?link.line+" · "+link.km+" km":place.name}</strong>
          ${regional && same?"":action("flag",flag,icon("pin")+flag,'aria-pressed="'+flag.startsWith("取消")+'"')}</div>
          <p>${place.note}</p>
          ${link?`<div class="mp-route"><span>${siteInfo.id}</span><i></i><span>${place.id}</span><span>约 ${link.time} 秒</span></div>`:""}
        </div>
        ${action("move",move,move+icon("arrow"),'class="mp-primary"')}
      </div>`;
    }
    function draw(reset=false, focus="") {
      if(reset) { scale=1; panX=panY=0; }
      const here = regional ? site : rooms.findIndex(r=>r.id===current.id);
      const layer = regional ? railMap(site,pick):blueprint(rooms,here,pick,here===-1);
      const floors = [0,1].map(i=>action("floor"+i,i?"地下一层":"地上一层",floorCode(i),'aria-pressed="'+(i===floor)+'"')).join("");
      root.innerHTML = `<div class="mp-map">
        <div class="mp-board">${controls()}
          <div class="mp-viewport">
            <div class="mp-sheet">${layer}${points(here)}</div>
            ${regional?"":'<div class="mp-floors">'+floors+'</div>'}
            <svg class="mp-north" viewBox="0 0 42 68" aria-label="北">
              <text x="21" y="13" font-family="var(--mono)" font-size="14" fill="currentColor" text-anchor="middle">N</text>
              <circle fill="none" stroke="currentColor" stroke-width=".75" cx="21" cy="40" r="15"/>
              <path stroke="currentColor" fill="var(--paper)" d="M21 18L12 54 21 46 30 54Z"/><path fill="currentColor" d="M21 18L12 54 21 46z"/>
            </svg>
          </div>
          <div class="mp-legend"><span><i></i>${here<0?"经电梯换层":"当前位置"}</span>
            <span><i></i>${regional?"联运站点":"可达区域"}</span>
            <span>${icon("pin")}${regional?"跟踪站点":"标记地点"}</span>
            <span class="mp-scale"></span>
          </div>
        </div>
        ${layoutPanel(here)}
      </div>`;
      transform();
      if(focus) root.querySelector('[data-mp="'+focus+'"]')?.focus({preventScroll:true});
    }
    function transform() {
      const sheet = get("sheet");
      if(!sheet) return;
      const width = sheet.offsetWidth, height = sheet.offsetHeight;
      const xMax=width*scale*.39, yMax=height*scale*.38;
      panX = clamp(panX,-xMax,xMax);
      panY = clamp(panY,-yMax,yMax);
      sheet.style.transform = "translate("+panX+"px,"+panY+"px) scale("+scale+")";
      get("zoom").textContent=Math.round(scale*100)+"%";
      get("utility").querySelector('[data-mp="in"]').disabled = scale>=2.5;
      get("utility").querySelector('[data-mp="out"]').disabled = scale<=.75;
      get("scale").textContent = (regional?"20 km":"10 m");
      get("scale").style.setProperty("--mp-bar",width*scale*.087+"px");
    }
    function zoom(delta,x=0,y=0) {
      const prev=scale;
      scale=clamp(scale+delta,.75,2.5);
      panX = x - (x-panX)*scale/prev;
      panY = y - (y-panY)*scale/prev;
      transform();
    }
    function center(zoomIn) {
      const r=selected(),sheet=get("sheet");
      if(zoomIn) scale=1.5;
      panX=(.5-r.x/860)*sheet.offsetWidth*scale;
      panY=(.5-r.y/520)*sheet.offsetHeight*scale;
      transform();
    }
    function local(f=building(site,current.id)) {
      regional=false;
      floor=f; rooms=roomsFor(site,floor);
      pick=Math.max(0,rooms.findIndex(r=>r.id===current.id));
    }
    function region() {
      regional=true;
      target=index(state.target);
      pick=target>=0 && target!==site ? target : (site+1)%3;
    }
    function setFlag() {
      const id=selected().id;
      if(regional) {
        state.target = state.target===id?"":id;
        api.toast(state.target?"已跟踪 "+id:"已取消站点跟踪");
      } else {
        if(!Array.isArray(state.markers)) state.markers=[];
        state.markers=marked(id)?state.markers.filter(k=>k!==id):[...state.markers,id];
        api.toast((marked(id)?"已标记 · ":"已取消标记 · ")+selected().name);
      }
      api.save();
    }
    function move() {
      if(regional) {
        if(pick===site) { local(); draw(true); }
        else startRide();
      } else if(selected().id===current.id) {
        if(current.id==="19-file") api.go("archive");
        else {region();draw(true);}
      } else {
        current=selected();
        state.room=current.id;
        api.save();
        api.toast("已到达 · "+current.name);
        draw(true);
      }
    }
    function startRide() {
      const line=lineFor(site,pick),from=sites[site],to=sites[pick];
      const reduce=window.matchMedia("(prefers-reduced-motion: reduce)").matches;
      trip={line,from,to,paused:false,done:false,elapsed:0,last:0,reduce};
      root.innerHTML=`<div class="mp-ride">
        <div class="mp-ticket"><span>${glyph("rail")}${line.line}</span><b>${from.id}</b>${icon("arrow")}<b>${to.id}</b>
        <span class="mp-km">${line.km} km</span><strong class="mp-status" role="status">列车准备出发</strong></div>
        <div class="mp-scene" role="img" aria-label="列车车厢内，窗外的山岭、针叶林与输电塔向后掠过">
          <div class="mp-wagon">${panorama(site,pick)}${carriage(line.line)}</div>
        </div>
        <div class="mp-ridebar">
          ${action("pause","暂停行程",icon("pause"),'class="mp-pause"')}
          <div class="mp-track"><div><span class="mp-distance">0 km</span><span class="mp-percent">0%</span></div>
          <input class="mp-seek" type="range" min="0" max="1000" value="0" aria-label="行程进度"></div>
          ${action("skip","跳过行程","跳过行程"+icon("right"),'class="mp-primary"')}
        </div>
      </div>`;
      trip.layers=[...root.querySelectorAll(".mp-layer")];
      trip.signs=[get("depart"),get("arrive")];
      trip.seek=get("seek");
      trip.status=get("status");
      trip.percent=get("percent");
      trip.distance=get("distance");
      trip.last=performance.now();
      paintRide();
      raf=requestAnimationFrame(tick);
      if(get("ride").getBoundingClientRect().top<0) get("ride").scrollIntoView({block:"start"});
    }
    function paintRide() {
      const {line,elapsed,from,to,seek,layers,signs,reduce}=trip;
      const p=clamp(elapsed/line.time,0,1);
      // The end sections of the run have constant acceleration and braking.
      const travel=(p<.16?p*p/.32:p>.84?.84-(1-p)*(1-p)/.32:p-.08)/.84;
      const progress = reduce ? 0 : travel;
      layers.forEach((el,i)=>{
        const offset = (progress*[.23,.68,1.6,3.4,7.35][i])%1;
        el.style.transform="translate3d("+(-50*offset)+"%,0,0)";
      });
      const departure=reduce?Number(p>.12):Math.min(travel*12,1);
      const arrival=reduce?Number(p<.9):Math.min((1-travel)*12,1);
      signs[0].style.transform="translateX("+(-departure*100)+"%)";
      signs[1].style.transform="translateX("+(arrival*100)+"%)";
      const status=trip.paused?"行程已暂停":p<.16?"驶离 "+from.id:p<.44?"穿越北部山地":p<.74?"通过"+line.via:p<.9?"接近 "+to.id:"正在进站";
      if(trip.status.textContent!==status) trip.status.textContent=status;
      const percent=Math.round(p*100)+"%";
      if(trip.percent.textContent!==percent) trip.percent.textContent=percent;
      const distance=Math.round(line.km*travel)+" / "+line.km+" km";
      if(trip.distance.textContent!==distance) trip.distance.textContent=distance;
      seek.value=Math.round(p*1000);
      seek.setAttribute("aria-valuetext",percent);
      seek.style.setProperty("--mp-fill",p*100+"%");
      if(p>=1) arrive();
    }
    function tick(now) {
      if(!trip || trip.done || trip.paused) return;
      trip.elapsed+=Math.max(0,now-trip.last)/1000;
      trip.last=now;
      paintRide();
      if(!trip.done) raf=requestAnimationFrame(tick);
    }
    function arrive() {
      cancelAnimationFrame(raf);
      trip.done=true;
      site=pick;
      state.site=trip.to.id;
      if(!state.trips.includes(state.site)) state.trips.push(state.site);
      if(state.target===state.site) state.target="";
      current=roomsFor(site,0).find(r=>r.icon==="rail");
      state.room=current.id;
      api.save();
      trip.status.textContent="已抵达 · "+trip.to.name;
      get("ridebar").innerHTML=`<div class="mp-arrived">${glyph("locate")}<strong>${state.site}</strong>${current.name}</div>
        ${action("missions","查看任务","查看任务",'class="mp-secondary"')}
        ${action("leave","站内地图","站内地图"+icon("arrow"),'class="mp-primary"')}`;
    }
    function rideCmd(cmd) {
      if(trip.done) {
        if(cmd==="leave") { trip=null; local(); draw(true); }
        else if(cmd==="missions") api.go("missions");
        return;
      }
      if(cmd==="pause") {
        trip.paused=!trip.paused;
        const btn=get("pause"),label=trip.paused?"继续行程":"暂停行程";
        btn.innerHTML=icon(trip.paused?"play":"pause");
        btn.setAttribute("aria-label",label);
        btn.title=label;
        trip.last=performance.now();
        cancelAnimationFrame(raf);
        if(!trip.paused) raf=requestAnimationFrame(tick);
        paintRide();
      } else if(cmd==="skip") {
        trip.elapsed=trip.line.time;
        paintRide();
      }
    }
    const events=new AbortController();
    const on=(name,handler)=>root.addEventListener(name,handler,{signal:events.signal,passive:false});
    on("input",e=>{
      if(trip && !trip.done && e.target===trip.seek) {
        trip.elapsed=Number(trip.seek.value)/1000*trip.line.time;
        trip.last=performance.now();
        paintRide();
      }
    });
    on("click",e=>{
      const cmd=e.target.closest("[data-mp]")?.dataset.mp;
      if(!cmd) return;
      if(trip) return rideCmd(cmd);
      const focus=e.detail===0?cmd:"";
      if(cmd==="in"||cmd==="out") return zoom(cmd==="in"?.25:-.25);
      if(cmd==="move") return move();
      if(cmd==="flag") {setFlag();draw(false,focus);return;}
      if(cmd.startsWith("place")||cmd.startsWith("item")) {
        pick=Number(cmd.slice(-1));
        draw(false,focus);
        if(cmd.startsWith("item") && (scale>1 || panX || panY)) center(false);
        return;
      }
      if(cmd==="locate") {
        if(regional) pick=site;
        else local();
        draw(true,focus);
        center(true);
        return;
      }
      if(cmd==="region") region();
      if(cmd==="local") local();
      if(cmd.startsWith("floor")) local(Number(cmd.slice(-1)));
      draw(true,focus);
    });
    on("wheel",e=>{
      const el=e.target.closest(".mp-viewport");
      if(!el || e.ctrlKey || !e.deltaY) return;
      e.preventDefault();
      const b=el.getBoundingClientRect();
      zoom(e.deltaY<0?.25:-.25,e.clientX-b.left-b.width/2,e.clientY-b.top-b.height/2);
    });
    on("pointerdown",e=>{
      const el=e.target.closest(".mp-viewport");
      if(!el || e.button!==0 || !e.isPrimary || e.target.closest(".mp-floors")) return;
      drag={id:e.pointerId,el,x:e.clientX,y:e.clientY,panX,panY,active:false};
    });
    on("pointermove",e=>{
      if(!drag || e.pointerId!==drag.id || !e.buttons) return;
      const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
      if(!drag.active && Math.hypot(dx,dy)<5) return;
      if(!drag.active) {
        drag.el.setPointerCapture(e.pointerId);
        drag.active=true;
        drag.el.classList.add("mp-drag");
      }
      panX=drag.panX+dx;
      panY=drag.panY+dy;
      transform();
    });
    const stopDrag=e=>{
      if(drag && drag.id===e.pointerId) {
        drag.el.classList.remove("mp-drag");
        drag=null;
      }
    };
    on("pointerup",stopDrag);
    on("pointercancel",stopDrag);
    const observer=new ResizeObserver(transform);
    observer.observe(root);
    draw(true);
    return ()=>{
      cancelAnimationFrame(raf);
      observer.disconnect();
      events.abort();
      trip=null;
    };
  };
  // Five seamless scenery strips share the same sky. Distant peaks travel
  // less than a quarter of the window span while seven poles pass nearby.
  function panorama(from,to) {
    const rand=rng(4515+from*8+to);
    function strip(id,markup) {
      return `<svg class="mp-layer" viewBox="0 0 3200 450" preserveAspectRatio="none"><g id="mp-${id}">${markup}</g><use href="#mp-${id}" x="1600"/></svg>`;
    }
    function ridge(base,height,color,n) {
      const edge=repeat(401,i=>{
        const a=i*Math.PI/200;
        const y=base+height*(Math.sin(a*n)+.47*Math.sin(a*5+2)+.22*Math.sin(a*11)+.10*Math.sin(a*21))+(rand()-.5)*10;
        return (4*i)+" "+Math.round(y)+" ";
      });
      return '<path fill="'+color+'" d="M'+edge+'V450H0Z"/>';
    }
    function fir(x,y,h) {
      return '<use href="#mp-fir" transform="translate('+Math.round(x)+' '+Math.round(y)+') scale('+(h/100).toFixed(2)+')"/>';
    }
    function forest(n,y,amp,h,color) {
      return '<g fill="'+color+'">'+repeat(n,i=>{
        const x=Math.floor(i*1600/n);
        const level=y+Math.sin(i*4*Math.PI/n)*amp;
        return fir(x,level,h*(.38+rand()))+'<rect x="'+x+'" y="'+Math.round(level-5)+'" width="'+Math.ceil(1600/n+1)+'" height="180"/>';
      })+'</g>';
    }
    function station(id,key) {
      return `<svg class="mp-sign mp-${key}" viewBox="0 0 1600 450" preserveAspectRatio="none">
        <path fill="#30312e" d="M0 0H1600V40H0zM0 427H1600V450H0z"/>
        ${repeat(4,i=>`<path fill="#31322f" d="M${164+420*i} 0h22v450h-22zM${58+420*i} 38h234l-117 47z"/>`)}
        <g transform="translate(934 133)"><path fill="#50514d" d="M20 60H36V312H20zM265 60H281V312H265z"/>
          <rect width="300" height="106" fill="#f6f4ec" stroke="#353631" stroke-width="9"/>
          <text x="150" y="54" font-size="55" text-anchor="middle" font-family="var(--display)" fill="#232421">${id.id.toUpperCase()}</text>
          <text x="150" y="86" text-anchor="middle" font-family="var(--song)" font-weight="800" font-size="24" letter-spacing="4">${id.name}</text>
        </g>
      </svg>`;
    }
    const hills=strip("hills",ridge(159,43,"#c4c5bf",2)+
      '<path fill="#aeaFA9" d="M0 208L110 185 192 160 235 166 270 119 293 120 330 89 375 111 440 182 466 174 490 186 532 157 620 225 900 207 939 182 981 188 1111 78 1150 113 1188 98 1242 160 1435 202 1600 208V450H0Z"/>'+
      '<path fill="#eeefe9" d="M245 153L270 119 293 120 330 89 375 111 414 154 365 122 356 128 332 102 312 129 302 126 279 144 285 131 266 149 266 139ZM999 174L1111 78 1150 113 1188 98 1242 160 1190 121 1174 142 1173 119 1149 130 1111 87 1111 115 1099 109 1069 149 1073 126 1044 159 1041 146Z"/>');
    const distance=strip("distance",ridge(232,56,"#8d908b",2)+ridge(285,32,"#747771",3));
    const pines=strip("pines",forest(420,333,19,56,"#5e625d")+
      '<path fill="#c3c5bf" d="M0 342H1600V450H0z"/>'+
      '<path stroke="#858781" stroke-width="2" d="'+repeat(64,()=> 'M'+(rand()*1600|0)+' '+(344+rand()*65|0)+'h'+(8+rand()*145|0))+'"/>');
    const near=strip("near",forest(169,443,16,116,"#383b38")+
      '<g fill="#252925">'+repeat(25,()=>fir(rand()*1600,451,136+rand()*135))+'</g>');
    const poles=strip("poles",`<g stroke="#242623" fill="none">
      <path d="M0 49Q400 108 800 49 1200 -10 1600 49M0 65Q400 124 800 65 1200 6 1600 65" stroke-width="2.5"/>
      <path d="M793 450L799 -4H809L814 450M750 57h109M751 79h109" stroke-width="9" fill="#242623"/>
      <path d="M761 59v-21m85 21v-21M765 77v-21m75 21v-21M759 77l47 61 43-61" stroke-width="6"/>
      <path d="M0 414h1600m-1600 23h1600" stroke-width="11"/>
      <path d="${repeat(13,i=>'M'+(35+i*127)+' 405v45')}" stroke-width="13"/>
      </g>`);
    return `<div class="mp-sky">
      <svg class="mp-sun" viewBox="0 0 1600 450" preserveAspectRatio="none">
        <defs><g id="mp-fir"><path d="M0-100l-7 24 4-2-9 17 5-2-9 17 8-2-12 21 8-2-12 19 21-4v14h6v-14l21 4-13-20 9 2-13-19 9 1-10-18 6 2-9-18 4 3Z"/></g></defs>
        <circle cx="486" cy="98" r="49" fill="#fffff8"/>
        <path fill="#fbfbf7" opacity=".52" d="M55 71L412 57 538 66 759 76ZM795 106L1278 85 1510 100ZM258 40L469 30 560 37ZM788 47L1013 41 1401 50Z"/>
      </svg>
      ${hills}${distance}${pines}${near}${poles}${station(sites[from],"depart")}${station(sites[to],"arrive")}
    </div>`;
  }
  function carriage(code) {
    return `<svg class="mp-car" viewBox="0 0 1600 600" preserveAspectRatio="none" aria-hidden="true">
      <defs>
        <linearGradient id="mp-steel" x2="0" y2="1">
          <stop stop-color="#151513"/><stop offset=".15" stop-color="#777873"/><stop offset=".30" stop-color="#42433f"/><stop offset=".68" stop-color="#40423e"/><stop offset=".8" stop-color="#676762"/><stop offset="1" stop-color="#252523"/>
        </linearGradient>
        <linearGradient id="mp-seatfoam"><stop stop-color="#0d0e0d"/><stop offset=".7" stop-color="#2e2e2c"/><stop offset=".94" stop-color="#41413d"/><stop offset="1" stop-color="#111210"/></linearGradient>
        <linearGradient id="mp-seatcloth"><stop stop-color="#6b6b66"/><stop offset=".65" stop-color="#bebeb5"/><stop offset="1" stop-color="#848580"/></linearGradient>
        <radialGradient id="mp-glass"><stop offset=".4" stop-color="#fff" stop-opacity="0"/><stop offset="1" stop-color="#1a1b16" stop-opacity=".28"/></radialGradient>
        <pattern id="mp-vents" width="9" height="10" patternUnits="userSpaceOnUse"><path fill="#1a1b18" d="M0 0h6v10H0z"/></pattern>
        <pattern id="mp-weave" width="7" height="9" patternUnits="userSpaceOnUse"><path stroke="#ffffff" opacity=".12" d="M2 0v4M5 5v4"/></pattern>
        <path id="mp-form" d="M83 616L13 254Q6 201 61 190L145 180Q190 175 197 212L281 472Q286 495 322 494L422 500Q454 502 468 530L492 616Z"/>
        <g id="mp-seat">
          <path fill="#11120f" d="M-8 217h79l85 400H-8z"/>
          <path d="M170 450H300Q324 450 324 477V607H156" stroke="#101110" fill="#383936" stroke-width="8"/>
          <use href="#mp-form" fill="url(#mp-seatfoam)" stroke="#0f100e" stroke-width="8"/>
          <use href="#mp-form" fill="url(#mp-weave)"/>
          <path stroke="#878881" fill="none" opacity=".76" stroke-width="3" d="M62 211L136 197Q180 189 185 218L265 470Q273 512 321 511L411 516Q449 514 460 553"/>
          <path stroke="#10110f" stroke-width="4" fill="none" d="M95 198Q162 180 163 225L228 475Q238 522 291 522L389 529Q434 529 444 612M215 455H415"/>
          <path fill="#0f100e" d="M66 607L35 481Q32 449 62 449H327Q349 449 348 465V489H326V607Z"/>
          <path fill="#343531" stroke="#121311" stroke-width="3" d="M34 475Q27 442 68 442H327Q355 442 351 475Z"/>
          <path stroke="#9e9f98" stroke-width="2" d="M66 444h273"/>
          <path fill="url(#mp-seatcloth)" stroke="#22231f" stroke-width="3" d="M36 202Q58 178 153 174Q196 172 204 219L232 297Q219 282 196 291L127 301 108 220Q103 192 75 198Z"/>
          <path stroke="#dbdbd2" opacity=".54" stroke-width="3" fill="none" d="M59 194L149 180Q187 176 196 203M129 292L206 282"/>
          <path fill="#191a18" d="M-2 260H25Q91 260 98 304L186 610H-2Z"/>
          <path stroke="#666660" stroke-width="2" fill="none" d="M0 265H28Q85 265 92 310L176 610"/>
        </g>
        <g id="mp-window">
          <rect x="93" y="103" rx="37" width="649" height="365" fill="url(#mp-glass)" stroke="#181a17" stroke-width="18"/>
          <rect x="80" y="90" rx="49" width="675" height="391" fill="none" stroke="#a9aaa2" stroke-width="3"/>
          <rect x="86" y="96" rx="43" width="663" height="379" fill="none" stroke="#444540" stroke-width="4"/>
          <path d="M308 114H403L210 457H124ZM416 114H437L244 457H223ZM649 115H685L508 457H476Z" fill="#fff" opacity=".115"/>
          <path stroke="#30312e" stroke-width="5" d="M96 197H738"/>
          <path stroke="#90918a" stroke-width="2" d="M96 194H738"/>
          <rect x="381" y="188" width="76" height="13" fill="#272825" rx="3"/>
        </g>
        <g id="mp-lamp"><rect x="0" width="550" height="47" fill="#141512"/><rect x="24" width="502" height="37" fill="#86877e"/><rect x="33" y="5" width="484" height="25" fill="#efefe7"/><path stroke="#fff" stroke-width="7" d="M37 16H510"/><path stroke="#555650" stroke-width="6" d="M54 0v36M495 0v36"/></g>
      </defs>
      <path fill="url(#mp-steel)" fill-rule="evenodd" d="M0 0H1600V600H0ZM94 104V467H741V104ZM859 104V467H1506V104Z"/>
      <use href="#mp-window"/><use href="#mp-window" x="765"/>
      <path stroke="#1b1c19" stroke-width="7" d="M0 57H1600M0 493H1600"/>
      <path stroke="#92928a" stroke-width="3" d="M0 64H1600M0 498H1600"/>
      <use href="#mp-lamp" x="141"/><use href="#mp-lamp" x="909"/>
      <path fill="url(#mp-vents)" d="M710 10H890V39H710ZM494 533H1106V573H494Z"/>
      <path stroke="#242521" stroke-width="3" d="M769 65V487M831 65V487"/>
      ${repeat(6,i=>'<circle fill="#10110f" stroke="#818279" stroke-width="2" cx="800" cy="'+(94+i*73)+'" r="4"/>')}
      <rect x="774" y="175" rx="2" width="52" height="95" fill="#dbdcd2" stroke="#1a1b18" stroke-width="4"/>
      <text x="800" y="220" text-anchor="middle" font-family="var(--display)" font-size="40" fill="#191a17">04</text>
      <path stroke="#9b2c26" stroke-width="6" d="M776 235H824"/>
      <text x="800" y="258" text-anchor="middle" font-family="var(--mono)" font-size="15" fill="#191a17">${code}</text>
      <use href="#mp-seat"/><use href="#mp-seat" transform="translate(1600) scale(-1 1)"/>
      <path fill="#171815" d="M778 543H822V600H778Z"/>
      <path fill="#292a27" stroke="#161714" stroke-width="7" d="M531 515H1069V540H531Z"/>
      <path stroke="#afafa6" stroke-width="5" d="M531 513H1069"/>
      <path fill="#b4b5ad" stroke="#292a27" stroke-width="3" d="M572 503H783V512H572Z"/>
      <path stroke="#3c3d39" stroke-width="2" d="M572 507H777"/>
      <path fill="none" stroke="#383935" stroke-width="10" d="M939 457h19q20 0 13 19t-36 12"/>
      <path fill="url(#mp-seatcloth)" stroke="#191a18" stroke-width="3" d="M882 444H946L941 509H889Z"/>
      <path stroke="#40403c" stroke-width="5" d="M881 447H948"/>
      <path fill="#383935" d="M911 465h8l6 9-6 9h-8l-6-9z"/>
    </svg>`;
  }
})();
