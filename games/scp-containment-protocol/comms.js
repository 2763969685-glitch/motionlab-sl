(() => {
'use strict';

// Each question is a one-time branch in the local conversation.
const contacts = [
  {
    name:'林博士', role:'电子异常研究组', site:'Site-15', time:'23:07',
    first:'渡鸦，观察窗里全是 X。隔了两天，它还记得我上次没把话说完。',
    replies:[
      ['它说了什么？','它问我，昨天那个打字很慢的家伙还好吗。上次和它共用键盘的是 682。'],
      ['需要我过去吗？','先查阅 SCP-079。等你到 Site-15，我们比对一下昨天的纸带。']
    ],
    link:['查阅 SCP-079','archive','079']
  },
  {
    name:'白隼', role:'外勤调查员', site:'Area-12', time:'22:51',
    first:'雾又起来了。刚才有人用我的声音，叫我回头。',
    replies:[
      ['你在哪儿？','Area-12 北门。你来的时候把手电筒装备好，三短一长，我就知道是你。'],
      ['约定的信号还记得吗？','三短一长。奇怪，门外刚刚也闪了三短一长。']
    ],
    link:['检查随身装备','bag']
  },
  {
    name:'宁研究员', role:'人形项目研究组', site:'Site-19', time:'21:32',
    first:'你走后，049 一直望着那把空椅子。它说最后一位访客还没来。',
    replies:[
      ['它还说了什么？','它要了一支笔，在纸上画了只乌鸦。纸条封存在访谈室。'],
      ['需要调阅哪份记录？','SCP-049 的访谈附录。查完回 Site-19，记得隔着玻璃。']
    ],
    link:['查阅 SCP-049','archive','049']
  },
  {
    name:'老周', role:'后勤值班员', site:'Site-19', time:'20:16',
    first:'你又把东西落在食堂了。这次有点难保管。',
    replies:[
      ['什么东西？','一个空饭盒。每隔三分钟它就热一次，我已经把它移交给研究组了。'],
      ['我的饭盒在这里。','明白了。那就麻烦你让你的饭盒停止给我发短信。']
    ],
    link:['查看内部论坛','forum']
  }
];
const letters = [
  ['无声频段','Site-15 · 技术值班室','23:10',
   '接收机连续三个夜班记录到了同一段静默。\n\n请先查阅 SCP-079 的档案，再前往 Site-15 核对记录。隔离室内的终端不可接入站点网络。',
   ['查阅 SCP-079','archive','079']],
  ['雾中回声','Area-12 · 前哨站','22:46',
   '北门观察哨发来回执，雾中的脚步声比实际出勤人数多了一人。\n\n出发前请在背包内装备手电筒，随后前往 Area-12。认准灯光信号。',
   ['前往背包','bag']],
  ['最后的访客','Site-19 · 研究区','21:40',
   '访客登记簿的最后一行出现了你的代号。签字的时间是明天。\n\n查阅 SCP-049 的记录后，请回到 Site-19。我们为你留了一份登记簿的复印件。',
   ['查阅 SCP-049','archive','049']],
  ['终端领用回执','站点信息部','19:05',
   '渡鸦，欢迎归队。\n\n这台设备装有通讯录、短信、邮件和论坛快照。所有通讯均为离线模拟，发帖与回复只保存在本机。\n\n离开通讯界面后，终端会自动上锁。',
   ['查看任务','missions']]
];
const boards = ['全部帖子','收容研究','外勤纪要','站点生活','失物招领','我的收藏','我的帖子','我的回复'];
const boardIcons = ['grid','folder','pin','chat','box','star','user','message'];
const author = '渡鸦';
function seed(id, board, name, time, art, title, body, comments) {
  return {id,board,name,time,art,title,body,comments};
}
const records = [
  seed('x',1,'林博士','23:07','079','当屏幕上只剩一个 X，谈话还算结束了吗？',
    '23:04，值班室收到了最后一个字符。我们照例盖上了记录本，准备等满二十四小时。\n\n离开前我看了一眼玻璃。十三英寸的屏幕上只有一个大写 X，倒影里却是两行小字。第二行是我的名字。有没有人留过观察窗的照片？',
    [['夜班打字员','纸带上只有 X。我留了原件，明晚带去。'],['白隼','去年换过观察窗。去查查当时的验收单。'],['林博士','找到了。验收单上也只写着一个 X。']]),
  seed('mist',2,'白隼','22:58','860','北门外多了一条小径，求核对旧版地图',
    'Area-12 起雾以后，指示牌背面出现了一条通往树林的小路。地图上这个位置一直是围墙。\n\n请各组核对纸质地图的印次。附近有一扇木门，我没去碰门把手。',
    [['制图室 02','初版和修订版都是围墙。'],['老周','请出勤人员先在背包里装备手电筒。']]),
  seed('visitor',3,'宁研究员','21:36','049','访谈室的第二把椅子是谁搬回来的',
    '我昨晚最后一个下班，亲手把多余的椅子搬回储藏间。今天早上它又出现在玻璃另一侧，椅背上还搭着一条围巾。\n\n门禁记录没人进出。值班员说他整晚只听见有人在轻轻拍椅背。',
    [['老周','储藏间的椅子也在。'],['宁研究员','那我们现在有三把了。']]),
  seed('porcelain',1,'档案员 K','21:04','035','对照试验记录 035-B 里那张合影变了',
    '昨天的缩微胶片上，面具还是笑脸。今天底片、接触印相和手绘草稿都换了表情。\n\n唯一没变的是照片背面的说明。我原本写的是“请看镜头”。',
    [['林博士','请把说明文字也单独抄一份。'],['档案员 K','已经抄了。刚发现所有照片里的人都在看同一个角落。']]),
  seed('box',4,'老周','20:19','','食堂捡到一只会自行保温的黑色饭盒',
    '黑色，单层，右下角贴了一只乌鸦。失主请说明里面本来装了什么。\n\n补充：已经移交研究组，请不要继续往里面放便当。',
    [['纸杯','我想起来了，上星期它还是个保温杯。']]),
  seed('keys',4,'制图室 02','19:54','860','借走制图室钥匙的同事请留意',
    '钥匙环上应该只有四把钥匙。归还时请数一遍，如果多出一把蓝色的，请把整串交到收容组。\n\n还有，楼梯口原来没有那扇门。',
    [['白隼','我在门背后看到了北门的指示牌。']]),
  seed('shift',2,'巡检员 06','19:17','682','巡检交班笔记｜四十三分钟的空白',
    '整理旧卷宗时发现，事故当天有两份设备借用记录。一份写着“键盘”，另一份写着“备用键盘”。两件物品被借往同一间屋子。\n\n归还的键盘上没有空格键。有人知道另一件去了哪里吗？',
    [['夜班打字员','另一件还在物证柜里。只剩空格键了。'],['林博士','对应的访谈记录在 079 附录里。']]),
  seed('tea',3,'纸杯','18:22','','休息室里的钟每到交班时间就停五分钟',
    '赶过来接班的人说钟走得很准。等着下班的人说秒针整整五分钟没动。\n\n今天我试着提前了五分钟去交班，碰见了正准备下班的自己。',
    [['老周','考勤系统里你们俩都迟到了。']])
];
const announcements = [
  seed('rules',0,'站点信息部','18:00','','关于内部论坛离线副本的说明',
    '此处是内部论坛在终端上的离线副本。可以检索帖子、收藏记录，或以「渡鸦」的身份写下回帖和新主题。\n\n内容仅在本机浏览器内保存，不会发送给任何人。清除本地数据将移除个人记录。',[]),
  seed('notice',0,'站点管理处','17:30','','夜班交接与站点通行提醒',
    '本班次的任务简报已发至个人收件箱。前往 Area-12 的人员请先检查照明装备。\n\n纸质通行记录以门卫签字本为准。若发现本人明日的签名，请将登记簿原样留在窗口。',[])
];
const two = n => String(n).padStart(2,'0');
const timeOf = date => two(date.getHours())+':'+two(date.getMinutes());
const stamp = () => {
  const date = new Date();
  return two(date.getMonth()+1)+'/'+two(date.getDate())+' '+timeOf(date);
};
const escapeHTML = text => String(text).replace(/[&<>"']/g, c => ({
  '&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'
}[c]));
const icons = {
  chat:'<path d="M4 4h16v12H9l-5 4zM8 8h8m-8 4h5"/>',
  message:'<path d="M3 4h15v11H9l-5 4v-4H3zM8 8h5M9 18h6l5 3v-3h1V8"/>',
  book:'<path d="M5 3h15v18H5zM3 7h4m-4 5h4m-4 5h4m2-1a3.5 3.5 0 0 1 7 0"/><circle cx="12.5" cy="9" r="2.4"/>',
  mail:'<path d="M2.5 5h19v14h-19zM3 6l9 7 9-7"/>',
  star:'<path d="M12 2l3.1 6.3 6.9 1-5 4.8 1.2 6.9-6.2-3.3L5.8 21 7 14.1 2 9.3l6.9-1z"/>',
  power:'<path d="M12 2v9m-5-6a9 9 0 1 0 10 0"/>',
  up:'<path d="M5 15l7-7 7 7"/>',
  phone:'<rect x="5" y="2" width="14" height="20" rx="2"/><path d="M10 18h4"/>',
  signal:'<path d="M3 19v-3m6 3v-7m6 7V8m6 11V4" stroke-width="3"/>'
};

// Instrument bezel and two independently shaped signal traces.
function scope() {
  let ticks='', scales='', bars='';
  for(let i=0; i<240; i++) {
    const major = i%10===0;
    ticks += '<path transform="rotate('+i*1.5+')" d="M0-274v'+(major?17:i%5?5:10)+'" stroke-width="'+(major?1.55:.8)+'"/>';
    if(major) scales += '<g transform="rotate('+i*1.5+')"><text y="-284">'+String(i*1.5).padStart(3,'0')+'</text><path d="M0-215v-10"/></g>';
  }
  for(let i=0; i<80; i++) {
    const x=i/80;
    const wave = (peak,spread) => Math.exp(-Math.pow((x-peak)*spread,2));
    const h=1+Math.round((.55+.4*Math.sin(i*22.87)+.14*Math.sin(i*3.3))*(wave(.57,9)*38+wave(.28,13)*13+wave(.76,16)*21+2));
    bars+='<path d="M'+(i*4+2)+' '+(44-h)+'v'+(h*2)+'"/>';
  }
  const signal='<svg viewBox="0 0 320 88" aria-hidden="true" preserveAspectRatio="none" stroke="currentColor" stroke-width="1.65">'+bars+'</svg>';
  return '<div class="cm-scope" aria-hidden="true">'+
    '<div class="cm-axis"></div><div class="cm-signal cm-sig-l"><span>RX &nbsp; / &nbsp; 079.04</span>'+signal+'<small>CH — 04</small></div>'+
    '<div class="cm-signal cm-sig-r"><span>TX &nbsp; / &nbsp; LOCAL</span>'+signal+'<small>OFFLINE</small></div>'+
    '<svg class="cm-dial" viewBox="-310 -310 620 620" fill="none" stroke="currentColor">'+
    '<circle r="300" opacity=".29"/><circle r="277" opacity=".8"/><circle r="252" opacity=".45"/>'+
    '<circle r="247" stroke-dasharray="1 4"/><circle r="220" opacity=".45"/><circle r="181" stroke-dasharray="4 7" opacity=".45"/>'+
    '<g opacity=".75">'+ticks+'</g>'+scales+
    [0,90,180,270].map(a=>'<g transform="rotate('+a+')"><path d="M-82-293A304 304 0 0 1 82-293M-139-177A225 225 0 0 1-61-217" stroke-width="2"/>'+
      '<path d="M0-306v64M-7-300H7"/><path d="M-5-277h10l-5 8z" fill="currentColor"/>'+
      '<g transform="rotate(45)"><path d="M0-303v97m-9-70H9"/><circle cy="-277" r="4" fill="var(--paper)"/></g></g>').join('')+
    '</svg></div>';
}

// Local wallpaper. Silhouettes are generated once, with a fixed seed for stable layers.
function wallpaper() {
  let s=704;
  const rnd=()=> (s=s*16807%2147483647)/2147483647;
  const trees=(level,shade,lift) => {
    let line='M-10 500';
    for(let i=-10;i<315;i+=3){
      const h=level+15*Math.sin(i/53+lift)+5*Math.sin(i/18)-rnd()*8;
      const t=rnd()**3*lift*5+3;
      line+='L'+i+' '+~~h+'l-2 -1 2 -1 -1 -1 2 -1 1 -'+~~t+' 2 '+~~t+' 1 2 -1 1 2 2';
    }
    return '<path fill="'+shade+'" d="'+line+'L320 500Z"/>';
  };
  return '<svg class="cm-wall" viewBox="0 0 300 500" preserveAspectRatio="xMidYMid slice" aria-hidden="true">'+
    '<defs><linearGradient id="cm-sky" x2="0" y2="1"><stop stop-color="#111414"/><stop offset=".34" stop-color="#474949"/><stop offset=".58" stop-color="#aaa9a1"/><stop offset="1" stop-color="#e2e0d7"/></linearGradient>'+
    '<filter id="cm-grain"><feTurbulence baseFrequency=".43" numOctaves="3" stitchTiles="stitch"/></filter></defs>'+
    '<path fill="url(#cm-sky)" d="M0 0h300v500H0z"/><circle cx="167" cy="238" r="44" fill="#edebe1"/>'+
    trees(264,'#82837e',1)+trees(276,'#616462',2)+
    '<g stroke="#282b2a" fill="none"><path d="M124 183v101m-7-70h14m-19 14h24m-8 0-12 70m4-70 12 70m-12-54 10 9-12 9 14 12m-8-68L86 290m38-84 48 84m-48-84-14 77m14-77 13 77"/>'+
    '<path d="M124 200v75" stroke-width="3"/><circle cx="124" cy="184" r="2.6" fill="#fae4d8" stroke="none"/></g>'+
    trees(305,'#383c3b',4)+trees(335,'#202322',8)+trees(379,'#0e1111',12)+
    '<path fill="#878787" filter="url(#cm-grain)" opacity=".23" d="M0 0h300v500H0z"/></svg>';
}

window.installComms = (root, api) => {
  const {icon:sharedIcon,art} = api;
  const icon = key => icons[key]
    ? `<svg viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round" fill="none" aria-hidden="true">${icons[key]}</svg>`
    : sharedIcon(key);
  const $ = sel => root.querySelector(sel);
  const mail = api.state.mail = {
    inbox:[], read:[], chats:{}, stars:[], posts:[], replies:{}, ...api.state.mail
  };
  const unread = (list,seen) => list.filter((_,i)=>!seen.includes(i)).length;
  const unreadMail = ()=>unread(letters,mail.inbox);
  const unreadChat = ()=>unread(contacts,mail.read);
  const badge = n=> n ? `<b class="cm-badge">${n}</b>` : '';
  const btn = (command, label, cls='', attrs='')=>`<button type="button" class="cm-${cls||'btn'}" data-cm="${command}" ${attrs}>${label}</button>`;
  const jump = ([label,where,id]) => btn(where==='forum'?'forum':'go:'+where+(id?':'+id:''),label+icon('arrow'),'jump');
  const back = (to, label='返回') => btn(to,icon('left'),'back',`aria-label="${label}" title="${label}"`);
  const lock = () => btn('lock',icon('lock'),'back','aria-label="锁屏" title="锁屏"');
  const see = (list,idx) => {
    if(!list.includes(idx)) {
      list.push(idx);
      api.save();
    }
  };
  let screen='', person=0, from='短信', listY=0, layoutY=0, category=0, search='', hot=false, thread=null;
  let draftBoard=1, draftTitle='', draftText='';
  const replyDrafts = {};
  const drawClock = () => {
    const date = new Date();
    const clock=$('.cm-clock'), day=$('.cm-day');
    if(clock) clock.textContent=timeOf(date);
    if(day) day.textContent=`${date.getMonth()+1}月${date.getDate()}日　星期${'日一二三四五六'[date.getDay()]}`;
  };
  const wallpaperSVG = wallpaper(), bezelSVG=scope();
  function frame() {
    root.innerHTML=`<section class="cm-station" aria-label="通讯终端">
      ${bezelSVG}
      <div class="cm-device">
        <div class="cm-hardware" aria-hidden="true"><i></i></div>
        <div class="cm-display"></div>
        <div class="cm-chin"></div>
      </div>
    </section>`;
  }
  const status = locked=>`<div class="cm-status">
    <span>${locked?'SCiP': '<span class="cm-clock"></span>'}</span>
    <span>${icon('signal')} 离线 <i></i></span></div>`;
  function showPhone(page,index) {
    if(!$('.cm-display')) frame();
    screen=page;
    if(index!==undefined) person=index;
    const el=$('.cm-display');
    const locked=page==='lock', home=page==='desk';
    el.classList.toggle('cm-dark',locked);
    if(locked) {
      const count=unreadMail()+unreadChat();
      el.innerHTML=`${wallpaperSVG}${status(true)}
        <button class="cm-unlock" type="button" data-cm="desk" aria-label="解锁通讯终端">
          <span class="cm-hour"><span class="cm-clock"></span><span class="cm-day"></span></span>
          <span class="cm-unlock-bottom">
            <span class="cm-unread">${count?icon('mail')+' '+count+' 条未读消息':icon('shield')+' 身份已核验'}</span>
            <span class="cm-prompt">${icon('up')}<span>点击解锁</span></span>
          </span>
        </button>`;
    } else {
      const title= page==='chat'||page==='card' ? contacts[person].name : page==='letter'?'邮件详情':page;
      const parent= page==='chat'?from : page==='card'?'通讯录':page==='letter'?'收件箱':'desk';
      el.innerHTML=status(false)+`<div class="cm-title">
        ${home?icon('shield'):back(parent)}<strong>${home?'个人终端':title}</strong>${lock()}
        </div><div class="cm-content cm-${home?'desktop':'apps'}">${appPage(page)}</div>
        ${home?'':btn('desk',icon('grid')+' 返回桌面','return')}`;
      if(page==='chat') $('.cm-content').scrollTop=$('.cm-content').scrollHeight;
    }
    $('.cm-chin').innerHTML=locked?'<i></i>':btn('desk','<i></i>','home','aria-label="返回终端桌面"');
    drawClock();
  }
  function appPage(page) {
    const contact=contacts[person];
    if(page==='desk') {
      const apps=[['通讯录','book',0],['短信','chat',unreadChat()],['收件箱','mail',unreadMail()],['内部论坛','message',0]];
      return `<div class="cm-id">${wallpaperSVG}<strong>渡鸦</strong><small>四级研究员 &nbsp; / &nbsp; L4</small></div>
        <div class="cm-launch">${apps.map(([name,key,count])=>btn(name==='内部论坛'?'forum':name,
          `<span>${icon(key)}${badge(count)}</span>${name}`,'app')).join('')}</div>
        ${btn('go:missions','任务简报'+icon('arrow'),'task')}`;
    }
    if(page==='通讯录'||page==='短信') {
      const sms=page==='短信';
      return contacts.map((c,i)=>{
        const last=mail.chats[i]?.at(-1);
        const summary=sms?(last==null?c.first:c.replies[last][1]):c.role;
        return btn((sms?'chat:':'card:')+i,
          `<span class="cm-avatar">${c.name[0]}</span>
          <span class="cm-copy"><strong>${c.name} <small>${sms?c.time:c.site}</small></strong>
          <span>${summary}</span></span>${sms?badge(+!mail.read.includes(i)):icon('right')}`,'entry');
      }).join('');
    }
    if(page==='card') {
      return `<div class="cm-contact"><div class="cm-avatar">${contact.name[0]}</div><strong>${contact.name}</strong>
        <span>${contact.role} · ${contact.site}</span>
        ${btn('chat:'+person,icon('chat')+' 查看短信','solid')}</div>`;
    }
    if(page==='chat') {
      see(mail.read,person);
      const log = mail.chats[person]||[];
      return `<div class="cm-history" aria-live="polite">
        <small>${contact.time}　离线对话</small><p>${contact.first}</p>
        ${log.map(i=>`<p class="cm-out">${contact.replies[i][0]}</p><p>${contact.replies[i][1]}</p>`).join('')}
        ${contact.replies.map(([q],i)=>log.includes(i)?'':btn('answer:'+i,q,'choice')).join('')}
        ${log.length?jump(contact.link):''}
        </div>`;
    }
    if(page==='收件箱') {
      return letters.map(([subject,name,time],i)=> btn('letter:'+i,
        `<span class="cm-copy"><strong>${subject} <small>${time}</small></strong><span>${name}</span></span>${badge(+!mail.inbox.includes(i))}`,'entry')).join('');
    }
    if(page==='letter') {
      see(mail.inbox,person);
      const [subject,name,time,text,link]=letters[person];
      return `<div class="cm-letter"><strong>${subject}</strong><small>${name} · ${time}</small><p>${text}</p>${jump(link)}</div>`;
    }
    return '';
  }



  // The index, badges, and conversation view use the same local additions.
  const topics=()=>[...mail.posts,...records];
  const comments=t=>[...t.comments,...(mail.replies[t.id]||[])];
  const rank=list=>list.sort((a,b)=>comments(b).length-comments(a).length);
  const byBoard=(t,board)=>board===0 || (board===5?mail.stars.includes(t.id):
    board===6?t.name===author:board===7?!!mail.replies[t.id]?.length:t.board===board);
  const favorite=t=>btn('star:'+t.id,icon('star'),'fav',
    `aria-pressed="${mail.stars.includes(t.id)}" aria-label="${mail.stars.includes(t.id)?'取消收藏':'收藏帖子'}" title="${mail.stars.includes(t.id)?'取消收藏':'收藏帖子'}"`);
  const thumb=t=>t.art?`<img src="${art(t.art)}" alt="" draggable="false">`:icon(t.board===4?'box':'message');
  const labels=t=> `<span class="cm-meta"><b>${boards[t.board]||'站内公告'}</b>${t.name}<time>${t.time}</time></span>`;
  function threadRow(t) {
    return `<div class="cm-row">
      ${btn('open:'+t.id,`<span class="cm-thumb">${thumb(t)}</span>
        <span class="cm-summary">
          <strong>${escapeHTML(t.title)}</strong>
          <span>${escapeHTML(t.body)}</span>
          ${labels(t)}
        </span>
        <span class="cm-total">${icon('chat')}${comments(t).length}</span>`,'open')}
      ${favorite(t)}</div>`;
  }
  function threadList() {
    const q=search.trim().toLowerCase();
    const matched=topics().filter(t=>byBoard(t,category)&&(!q||[
      t.title,t.body,t.name,t.art?'SCP-'+t.art:'',...comments(t).flat()
    ].join(' ').toLowerCase().includes(q)));
    if(hot)rank(matched);
    $('.cm-results').innerHTML=matched.length?matched.map(threadRow).join('')
      :`<div class="cm-empty">${icon(q?'search':boardIcons[category])}<strong>${q?'没有匹配的帖子':'这里还没有帖子'}</strong>
        ${btn('all','浏览全部帖子'+icon('arrow'),'jump')}</div>`;
    $('.cm-count').textContent=matched.length+' 篇';
    $('.cm-results').scrollTop=0;
  }
  function forumBar() {
    return `<div class="cm-boardbar">
      <div class="cm-brand">${btn('desk',icon('phone'),'to-phone','title="返回手机" aria-label="返回手机"')}
        <strong>内部论坛</strong><span>SCiP<span>NET</span></span>
      </div>
      <label class="cm-search">${icon('search')}<input type="search" placeholder="搜索帖子、作者、回复…" aria-label="搜索论坛" maxlength="90" value="${escapeHTML(search)}"></label>
      <div class="cm-publish"><span>${icon('shield')}离线 · 仅本机</span>
      ${btn('new',icon('plus')+'发帖','solid')}</div></div>`;
  }
  function navigation() {
    return `<div class="cm-menu">
      <div class="cm-who"><span class="cm-avatar">渡</span><div>渡鸦<small>研究员 &nbsp; / &nbsp; L4</small></div></div>
      ${boards.map((name,i)=>btn('board:'+i,icon(boardIcons[i])+name+`<small>${topics().filter(t=>byBoard(t,i)).length}</small>`,
        'board',`aria-pressed="${i===category}"`)).join('')}
    </div>`;
  }
  function sidebar() {
    return `<div class="cm-side">
      <strong>${icon('info')}站内公告</strong>
      ${announcements.map(t=>btn('open:'+t.id,t.title+icon('right'),'notice')).join('')}
      <strong>${icon('message')}热门讨论</strong>
      ${rank(topics()).slice(0,4).map((t,i)=>btn('open:'+t.id,
        `<b>${two(i+1)}</b><span>${escapeHTML(t.title)}</span>`,'rank')).join('')}
    </div>`;
  }
  function list(restore=false) {
    screen='forum';
    root.innerHTML=`<section class="cm-forum" aria-label="内部论坛">
      ${forumBar()}
      <div class="cm-layout">
        ${navigation()}
        <div class="cm-stream">
          <div class="cm-sort">
            ${btn('latest','最新','order',`aria-pressed="${!hot}"`)}
            ${btn('popular','热门','order',`aria-pressed="${hot}"`)}
            <span class="cm-count" aria-live="polite"></span>
          </div>
          <div class="cm-results"></div>
        </div>
        ${sidebar()}
      </div></section>`;
    threadList();
    if(restore) {
      $('.cm-results').scrollTop=listY;
      $('.cm-layout').scrollTop=layoutY;
    }
    const nav=$('.cm-menu'), chosen=$('.cm-board[aria-pressed=true]');
    if(nav.scrollWidth>nav.clientWidth) nav.scrollLeft=chosen.offsetLeft-nav.offsetLeft-nav.clientWidth/2+chosen.offsetWidth/2;
    if(nav.scrollHeight>nav.clientHeight) nav.scrollTop=chosen.offsetTop-nav.offsetTop-nav.clientHeight+chosen.offsetHeight;
  }
  function rememberScroll() {
    listY=$('.cm-results').scrollTop;
    layoutY=$('.cm-layout').scrollTop;
  }
  const miniBar=label=>`<div class="cm-minibar">
    ${btn('list',icon('left')+' 返回论坛','tolist')}
    <strong>${label}</strong><small>离线 · 仅本机</small>
  </div>`;
  function showThread(t,afterReply=false) {
    thread=t;
    screen='topic';
    const replies=comments(t);
    root.innerHTML=`<section class="cm-forum" aria-label="帖子详情">
      ${miniBar(t.board?boards[t.board]:'站内公告')}
      <div class="cm-detail">
        <div class="cm-reading">
          <div class="cm-post">
            <div class="cm-headline"><h2>${escapeHTML(t.title)}</h2>${t.board?favorite(t):''}</div>
            <div class="cm-meta">${t.name}<time>${t.time}</time></div>
            ${t.art?btn('go:archive:'+t.art,thumb(t)+' SCP-'+t.art+icon('arrow'),'attach'):''}
            <p>${escapeHTML(t.body)}</p>
          </div>
          ${t.board?`<strong class="cm-sub">${replies.length} 条回复</strong>
            ${replies.map(([name,body,time],i)=>`<div class="cm-reply">
              <span class="cm-avatar">${name[0]}</span>
              <div><strong>${name}</strong> <small>${time||''}　#${i+1}</small><p>${escapeHTML(body)}</p></div>
            </div>`).join('')}`:''}
        </div>
        ${t.board?`<form class="cm-response" data-cm-form="reply">
          <textarea name="reply" rows="2" placeholder="以渡鸦的身份回复…" aria-label="回复内容" maxlength="600" required>${escapeHTML(replyDrafts[t.id]||'')}</textarea>
          <button type="submit" class="cm-solid">回复 ${icon('arrow')}</button>
        </form>`:''}
      </div></section>`;
    if(afterReply) $('.cm-reading').scrollTop=$('.cm-reading').scrollHeight;
  }
  function compose() {
    screen='compose';
    root.innerHTML=`<section class="cm-forum" aria-label="发表主题">
      ${miniBar('发表主题')}
      <form class="cm-editor" data-cm-form="post">
        <label>版块<select name="board">${boards.slice(1,5).map((name,i)=>`<option value="${i+1}" ${draftBoard===i+1?'selected':''}>${name}</option>`).join('')}</select></label>
        <label>标题<input name="title" required maxlength="54" placeholder="写一个标题" value="${escapeHTML(draftTitle)}"></label>
        <label class="cm-body">正文<textarea name="body" rows="5" required maxlength="2000" placeholder="记录你的发现…">${escapeHTML(draftText)}</textarea></label>
        <div><span>帖子仅保存在本机</span><button type="submit" class="cm-solid">发布帖子 ${icon('arrow')}</button></div>
      </form></section>`;
    $('.cm-editor input').focus({preventScroll:true});
  }
  function submit(e) {
    const form=e.target;
    if(!form.dataset.cmForm)return;
    e.preventDefault();
    const data=new FormData(form);
    if(form.dataset.cmForm==='reply') {
      const body=data.get('reply').trim();
      if(!body) return api.toast('请先填写回复内容');
      (mail.replies[thread.id]??=[]).push([author,body,stamp()]);
      delete replyDrafts[thread.id];
      api.save();
      showThread(thread,true);
      api.toast('回复已保存在本机');
    } else {
      const title=data.get('title').trim(), body=data.get('body').trim();
      if(!body||!title)return api.toast('请填写标题和正文');
      const post=seed('local'+Date.now(),Number(data.get('board')),author,stamp(),'',title,body,[]);
      mail.posts.unshift(post);
      hot=false;
      search=draftTitle=draftText='';
      category=listY=layoutY=0;
      api.save();
      showThread(post);
      api.toast('帖子已保存在本机');
    }
  }
  function input(e) {
    const {name,value}=e.target;
    if(e.target.matches('.cm-search input')) {
      search=value;
      threadList();
    }
    if(name==='reply')replyDrafts[thread.id]=value;
    if(name==='title')draftTitle=value;
    if(name==='body')draftText=value;
    if(name==='board')draftBoard=Number(value);
  }
  function click(e) {
    const button=e.target.closest('[data-cm]');
    if(!button||!root.contains(button))return;
    const [action,id,arg]=button.dataset.cm.split(':');
    switch(action) {
      case 'go': return api.go(id,arg);
      case 'chat':
        from=screen==='card'?'card':'短信';
        return showPhone('chat',Number(id));
      case 'card': case 'letter': return showPhone(action,id===undefined?person:Number(id));
      case 'answer': {
        const replies=mail.chats[person]??=[];
        if(!replies.includes(Number(id)))replies.push(Number(id));
        api.save();
        return showPhone('chat');
      }
      case 'forum': return list();
      case 'board': category=Number(id); return list();
      case 'all': category=0; search=''; return list();
      case 'latest': case 'popular':
        hot=action==='popular';
        return list();
      case 'open': {
        rememberScroll();
        const post=[...topics(),...announcements].find(t=>t.id===id);
        if(post) showThread(post);
        return;
      }
      case 'star': {
        const active=mail.stars.includes(id);
        mail.stars=active?mail.stars.filter(key=>key!==id):[id,...mail.stars];
        api.save();
        if(screen==='topic') {
          button.setAttribute('aria-pressed',String(!active));
          button.title=active?'收藏帖子':'取消收藏';
          button.setAttribute('aria-label',button.title);
        } else {
          rememberScroll();
          list(true);
        }
        return api.toast(active?'已取消收藏':'已收藏到内部论坛');
      }
      case 'list':return list(true);
      case 'new':
        if(!draftTitle&&!draftText)draftBoard=category>0&&category<5?category:1;
        rememberScroll();
        return compose();
      default: return showPhone(action);
    }
  }
  const keys=e=>{
    if(e.target.matches('input,textarea,select')) e.stopPropagation();
  };
  const handlers={click,input,submit,keydown:keys};
  for(const [event,fn] of Object.entries(handlers))root.addEventListener(event,fn);
  if(api.arg==='forum')list();
  else showPhone('lock');
  const timer=setInterval(drawClock,10000);
  return ()=>{
    clearInterval(timer);
    for(const [event,fn] of Object.entries(handlers))root.removeEventListener(event,fn);
  };
};
})();
