// Node + Playwright. Bake only the local approved HTML. No network or third-party game artwork.
// node docs/design/snow-chase/bake_atlas.cjs [local-html] [output.png]
// Set CHROME_BIN if using a standalone Chrome. Inspect the output before replacing the Unity sprite sheet.
const {chromium}=require('playwright'),path=require('node:path'), {pathToFileURL}=require('node:url');
(async()=>{const b=await chromium.launch({executablePath:process.env.CHROME_BIN||undefined,headless:true}); try {const c=await b.newContext({offline:true,locale:'zh-CN',viewport:{width:1366,height:820}});const p=await c.newPage();const errors=[],requests=[];p.on('pageerror',e=>{if(!errors.length)console.log(String(e.stack||e).slice(0,550));errors.push(String(e))});p.on('request',r=>{if(/^https?:/i.test(r.url()))requests.push(r.url().slice(0,100))});await p.goto(pathToFileURL(path.resolve(process.argv[2]||path.join(__dirname,'..','大飞企鹅-雪痕追逐与全速冲刺演示.html'))).href); await p.waitForTimeout(90); if(errors.length)throw 'error';
const data=await p.evaluate(()=>{
 go(-4,false);
 const sheet=document.createElement('canvas');sheet.width=sheet.height=1024;
 const g=sheet.getContext('2d');
 g.save();g.scale(2,2);g.beginPath();g.rect(0,0,420,177);g.clip();
 g.fillStyle=linear(g,0,0,0,175,'#0e2b41','#153a51','#345b70');g.fillRect(0,0,420,177);
 for(let i=0;i<11;i++)path(g,'#ebffff09',1,180+i*28,0,96+i*28,110);
 const original=route.toString().split('// Ghost contour lines')[0]+'}';
 new Function('return ('+original+')')()(g,sample(-16),'#78f3d4');
 g.fillStyle=linear(g,0,24,0,113,'#08253432','#0b26354a','#0b262f00');g.fillRect(0,20,420,95);
 g.restore();
 littleBird(g,76,436,47,0);marker(g,172,500,2.53,'#ff7850',true);
 gleam(g,324,420,46,'#fff',.08);
 g.save();let glow=g.createRadialGradient(480,456,0,480,456,96);
 glow.addColorStop(0,'#fff');glow.addColorStop(.25,'#ffffffa0');glow.addColorStop(.65,'#ffffff36');glow.addColorStop(1,'#fff0');g.fillStyle=glow;g.fillRect(384,360,192,192);g.restore();
 function glyph(name,x,y,w=100){
  g.save();g.translate(x+5,y+5);g.scale((w-10)/24,(w-10)/24);g.strokeStyle=g.fillStyle='#ffffff';g.lineWidth=2;g.lineCap=g.lineJoin='round';
  for(const item of document.querySelectorAll('#ic-'+name+' > *')){
   let p=new Path2D(item.getAttribute('d')||'');const a=k=>Number(item.getAttribute(k));
   if(item.nodeName==='circle')p.arc(a('cx'),a('cy'),a('r'),0,TAU);
   if(item.nodeName==='rect')p.roundRect(a('x'),a('y'),a('width'),a('height'),a('rx'));
   if(item.getAttribute('fill'))g.fill(p);
   if(item.getAttribute('stroke')!=='none')g.stroke(p)
  }
  g.restore()
 }
 glyph('settings',576,360,124);glyph('pause',700,360);glyph('play',800,360);glyph('wind',900,360);
 const chars='0123456789.+,%';
 for(let k=0;k<chars.length;k++){
  g.save();g.beginPath();g.rect(k*64,576,64,100);g.clip();
  print(g,chars[k],k*64+32,630,chars[k]==='%'?64:78,'#fff',num,800,'center',true);g.restore()
 }
 glyph('volume',0,700);glyph('mute',100,700);
 for(let i=0;i<2;i++){g.lineJoin=g.lineCap='round';path(g,'#fff',13,219+i*38,720,243+i*38,750,219+i*38,780)}
 g.save();g.translate(310,750);g.scale(5.3,5.3);flagMini(g,0,0,'#fff');g.restore();
 polygon(g,'#fff',421,704,449,704,430,782,402,782);
 g.strokeStyle='#fff';g.lineWidth=8;g.beginPath();g.arc(534,750,43,0,TAU);g.stroke();
 dot(g,645,750,46,'#fff');
 return sheet.toDataURL('image/png').split(',')[1]
});
const fs=require('node:fs');fs.writeFileSync(process.argv[3]||'ChaseArt.png',Buffer.from(data,'base64'));console.log('atlas',data.length)
if(errors.length||requests.length)throw Error('errors '+errors.length+' '+requests.join(' '));}finally{await b.close()}})().catch(e=>{console.error(String(e.stack||e).slice(0,600));process.exitCode=1})