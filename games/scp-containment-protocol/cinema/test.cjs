const pw=require('playwright-core'),assert=require('node:assert/strict'),{pathToFileURL}=require('url'),path=require('path');
(async()=>{
 process.chdir(path.join(__dirname,'..'));require('fs').mkdirSync('work',{recursive:true});const b=await pw.chromium.launch({channel:'msedge',headless:true});
 try{
 const width=+process.argv[2]||1366;
 const p=await b.newPage({viewport:{width,height:width>1000?768:844}});
 const errs=[];
 p.on('pageerror',e=>{errs.push(e.message);console.warn(e)});p.on('console',m=>{if(m.type()==='error')errs.push(m.text().slice(0,200))});
 p.setDefaultTimeout(4000);
 const click=async s=>{await p.locator(s).first().click()};
 const go=k=>click('[data-route="'+k+'"]');
 const shot=async n=>p.screenshot({path:'work/'+n+width+'.jpg',quality:89,fullPage:true});
 const fd=k=>click('[data-fd="'+k+'"]'), mp=k=>click('[data-mp="'+k+'"]'),act=k=>click('[data-do="'+k+'"]'),cm=k=>click('[data-cm="'+k+'"]');
 const state=()=>p.evaluate(()=>JSON.parse(localStorage.getItem('scp-station-progress')));
 const screen=page=>p.waitForSelector('body[data-screen="'+page+'"]');
 const esc=()=>p.keyboard.press('Escape');
 const read=async id=>{await screen('archive');assert.equal(await p.textContent('#identity h1'),'SCP-'+id);await click('[data-action=read]');await esc();await click('#archive-back');await screen('missions')};
 const trip=async dest=>{
  await fd('advance');await screen('map');await mp('move');
  await mp('pause');await shot('transit');await mp('pause');
  await mp('skip');await mp('missions');
  assert.equal((await state()).site,dest);
  await fd('advance');console.log('Done',dest,(await state()).done, (await state()).points);
 };
 await p.goto(pathToFileURL(path.resolve(process.env.FILE||'SCP-Archive.html')).href);await p.evaluate(()=>document.fonts.ready);
 await p.waitForFunction(()=>document.querySelector('video')?.currentTime>.1);await act('hold');assert.equal(await p.evaluate(()=>document.querySelector('video').paused),true);
 await act('sound');await act('hold');
 if(process.argv.includes('natural')){
  await p.waitForFunction(()=>document.querySelector('video')?.currentTime>4.1);await shot('film');await p.waitForSelector('.st-launch',{timeout:11500});
 }else await go('title');
 await go('home');await go('missions');await fd('inspect');await esc();await fd('advance');
 await read('079');await trip('Site-15');
 await fd('advance');await fd('advance');await screen('bag');
 await fd('equip');assert.equal((await state()).equipped,'手电筒');
 await fd('reel');await screen('reel');await p.waitForTimeout(250);await shot('reel');
 await click('[data-ev=toggle]');await click('[data-ev=choose][data-id="2"]');await click('[data-ev=chapter][data-id="2"]');await p.waitForTimeout(110);await shot('reel-watch');
 await esc();await esc();await screen('missions');
 await trip('Area-12');await fd('advance');await fd('advance');await read('049');await trip('Site-19');
 let s=await state();assert.deepEqual(s.trips,['Site-15','Area-12','Site-19']);assert.equal(s.points,450);
 await go('home');await go('events');await click('[data-award="0"]');await click('[data-award="1"]');await click('[data-award="3"]');assert.equal((await state()).points,740);
 await go('points');await shot('ledger');await go('home');await go('comms');await cm('desk');await cm('forum');await cm('new');await p.fill('[name="title"]','联调测试');await p.fill('[name="body"]','本地记录');await click('.cm-editor button[type="submit"]');
 await go('home');await act('prefs');await click('[data-option="intro"]');await act('cancel');
 await p.reload();await screen('title');await go('home');await go('profile');await shot('profile-end');
 s=await state();assert.equal(s.points,740);assert.equal(s.equipped,'手电筒');assert.equal(s.mail.posts[0].title,'联调测试');
 console.log('PASS',width,errs);assert.equal(errs.length,0);
 }finally{await b.close()}
})();

