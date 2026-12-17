// Requires playwright-core, three@0.160.1, Microsoft Edge, ffmpeg.
const fs=require('fs'),{pathToFileURL}=require('url'),path=require('path');
const {chromium}=require('playwright-core'),{spawn}=require('child_process');
const root=path.resolve(__dirname,'..');process.chdir(root);
(async()=>{
 const b=await chromium.launch({channel:'msedge',headless:true});
 try{
  let p=await b.newPage();p.on('pageerror',e=>console.error(e));
  const html=fs.readFileSync('index.html','utf8');
  const seal=html.match(/<svg class="seal"[\s\S]*?<\/svg>/)[0].replace('<svg ','<svg xmlns="http://www.w3.org/2000/svg" width="700" height="700" color="#eeeeea" ');
  await p.goto(pathToFileURL(path.resolve('cinema/blank.html')).href);
  await p.addScriptTag({path:path.join(path.dirname(require.resolve('three')),'three.min.js')});
  await p.addScriptTag({path:'cinema/sequence.js'});
  const preview=process.argv.includes('--test');
  const plates=['gate','eye'].map(n=>'data:image/webp;base64,'+fs.readFileSync('assets/'+n+'.webp').toString('base64'));
  await p.evaluate(async({seal,w,plates})=>{window.sealSVG=seal;window.draw=await setupFilm(w,w*9/16,plates)},{seal,w:preview?832:1920,plates});
  const image=async t=>Buffer.from(await p.evaluate(t=>draw(t).toDataURL('image/jpeg',.965).split(',')[1],t),'base64');
  if(preview){for(let t of [1,2.6,3.5,4.7,5.5,6.3,7.1,8.8])fs.writeFileSync('work/test'+t+'.jpg',await image(t));return}
  const encoder=spawn('ffmpeg',['-nostdin','-y','-loglevel','error','-f','image2pipe','-vcodec','mjpeg','-framerate','30','-i','-','-i','work/sound.wav','-map','0:v','-map','1:a','-c:v','libx264','-preset','medium','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','-c:a','aac','-b:a','160k','SCP-Opening.mp4'],{stdio:['pipe','inherit','inherit']});
  const done=new Promise((resolve,reject)=>encoder.once('close',code=>code?reject(code):resolve()));
  for(let f=0;f<318;f++){
   let frame=await image(f/30);
   if(!encoder.stdin.write(frame))await new Promise(r=>encoder.stdin.once('drain',r));
   if(f%60===0)console.log(f,'/ 318');
  }
  encoder.stdin.end();await done;
 }finally{await b.close()}
})()
