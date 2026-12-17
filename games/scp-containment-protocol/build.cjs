// Run with Node.js. The finished document works without a server or external resources.
const fs = require("node:fs");
const path = require("node:path");
const read = file => fs.readFileSync(path.join(__dirname,file),"utf8").replace(/^\uFEFF/,"").trim();
const encode = (file,type) => "data:"+type+";base64,"+fs.readFileSync(path.join(__dirname,file)).toString("base64");
const assets = fs.readdirSync(path.join(__dirname,"assets")).sort();
const media = {};
for (const file of assets.filter(f=>/\.(mp3|webp|mp4)$/.test(f)&&f!=='gate.webp')) {
  media[file]=encode("assets/"+file,file.endsWith(".mp3")?"audio/mpeg":file.endsWith(".mp4")?"video/mp4":"image/webp");
}
const licenses=assets.filter(f=>f.endsWith("OFL.txt")).map(f=>read("assets/"+f)).join("\n\n");
const script="window.MEDIA="+JSON.stringify(media)+";\nwindow.FONTS="+JSON.stringify(licenses)+";\n"+
  `for(const key of Object.keys(window.MEDIA)){
     const [meta,content]=window.MEDIA[key].split(',');
     const raw=atob(content),bytes=new Uint8Array(raw.length);
     for(let j=0;j<raw.length;j++)bytes[j]=raw.charCodeAt(j);
     window.MEDIA[key]=URL.createObjectURL(new Blob([bytes],{type:meta.slice(5,-7)}));
  }\n`;
const html=read("index.html")
 .replace(/<link rel="stylesheet" href="([\w.-]+\.css)">/g,(_,name)=>'<style>\n'+read(name).replace(/url\("(assets\/[\w.-]+\.woff2)"\)/g,(_,file)=>'url("'+encode(file,"font/woff2")+'")')+'\n</style>')
 .replace(/<script src="([\w.-]+\.js)"><\/script>/g,(_,name)=>'<script>'+(name==='dossiers.js'?script:'')+read(name)+'</script>');
fs.writeFileSync(path.join(__dirname,"SCP-Archive.html"),html);

