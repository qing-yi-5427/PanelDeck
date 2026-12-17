// Renders PanelDeck UI at a fixed, synthetic snapshot. No server is required.
const {chromium}=require('playwright');
const fs=require('node:fs');
const path=require('node:path');
const {pathToFileURL}=require('node:url');
const themes=require('./catalog.js');
const readings=require('./readings.js');
const appImages=process.argv.includes('--app-images');
const out=path.resolve(__dirname,'../../artifacts/PanelDeck-Theme-Preview');
const android=process.argv.find(s=>s.startsWith('--android='))?.slice(10);
const png=bytes=>'data:image/png;base64,'+bytes.toString('base64');
const games=themes.filter(t=>t[5]);
const paired=[...new Set(games.map(t=>t[1]))].flatMap(name=>games.filter(t=>t[1]===name));
const crops=[
  [11,167,188],[183,31,206],[183,29,204],[161,62,228],[176,35,201],[30,0,329],[199,27,203],
  [196,131,180],[108,163,174],[15,37,249],[17,230,223],[183,56,196],
  [194,50,162],[197,60,145],[97,123,194],[183,108,193],[210,17,133],[94,104,196]
];
function save(file,data) {
  if(!data.startsWith('data:image/webp;base64,'))throw new Error('WebP encoder unavailable');
  fs.writeFileSync(file,Buffer.from(data.split(',')[1],'base64'));
  console.log('Rendered',path.basename(file));
}
async function capture(page,theme,wide) {
  const [id,,,,,game]=theme;
  if(android&&game) {
    const file=path.resolve(android,id+(wide?'-landscape.png':'-portrait.png'));
    return png(fs.readFileSync(file));
  }
  await page.setViewportSize(wide?{width:844,height:390}:{width:390,height:844});
  if(appImages){
    if(android)throw Error('Use --app-images without --android to render the packaged panel.');
    await page.goto(pathToFileURL(path.resolve(__dirname,'../../themes/index.html')).href+'#theme='+id);
    await page.evaluate(({samples,companion})=>{
      PanelDeck.battery(86,false);
      for(const [i,data] of samples.entries())PanelDeck.update({
        timestamp:i+1, companion, cpu:'Intel(R) Core(TM) i9-14900K',gpu:'NVIDIA GeForce RTX 5090 D',
        screen:{reason:'运行中'},metrics:Object.fromEntries(Object.entries(data).map(([key,value])=>
          [key,{value:key.startsWith('net')?value*1e6:value}]))
      });
      PanelDeck.pause(true);
    },{samples:Array.from({length:49},(_,i)=>readings(i-48)),companion:readings.companion(0)});
    await page.locator('#instruments #panel[data-theme="'+id+'"][data-live=true]').waitFor();
  }else{
    await page.goto(pathToFileURL(path.join(__dirname,'panel.html')).href+'#'+id+'&still');
    await page.locator('#panel[data-theme="'+id+'"]').waitFor();
  }
  await page.evaluate(async()=>{
    await document.fonts.ready;
    const images=new Set();
    const doc=document.getElementById('instruments')?.shadowRoot||document;
    for(const node of doc.querySelectorAll('#panel *')) {
      for (const [,url] of getComputedStyle(node).backgroundImage.matchAll(/url\("([^"]+)"\)/g))images.add(url);
    }
    await Promise.all([...images].map(src=>{const i=new Image();i.src=src;return i.decode()}));
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
  });
  const shot=png(await page.screenshot());
  if(appImages&&(!wide||game||id==='studio')){
    const {preview,tile}=await page.evaluate(async({shot,game,wide})=>{
      const image=new Image();image.src=shot;await image.decode();
      const canvas=document.createElement('canvas');
      function resize(width,height,type){
        canvas.width=width;canvas.height=height;
        const ctx=canvas.getContext('2d');
        ctx.imageSmoothingQuality='high';
        ctx.drawImage(image,0,0,width,height);
        return canvas.toDataURL(type,.955);
      }
      const width=wide?1352:game?702:468;
      return {preview:resize(width,Math.round(width*image.height/image.width),'image/webp'),
        tile:wide?null:resize(180,390,'image/png')};
    },{shot,game,wide});
    const name=(game?'game-':'phone-')+id+(wide?'-landscape':game?'-portrait':'');
    save(path.join(__dirname,'../images/'+name+'.webp'),preview);
    if(tile)fs.writeFileSync(path.resolve(__dirname,'../../desktop/PanelDeck.Desktop/Assets/Themes/'+id+'.png'),Buffer.from(tile.split(',')[1],'base64'));
    if(id==='studio')fs.writeFileSync(path.join(out,wide?'Studio-landscape.png':'Studio-portrait.png'),Buffer.from(shot.split(',')[1],'base64'));
  }
  return shot;
}
async function sprite(page,shots){
  const data=await page.evaluate(async({shots,crops})=>{
    const canvas=document.createElement('canvas'), side=96;
    canvas.width=side*shots.length;canvas.height=side;
    const ctx=canvas.getContext('2d');ctx.imageSmoothingQuality='high';
    for(const [i,src] of shots.entries()) {
      const img=new Image();img.src=src;await img.decode();
      const [x,y,w]=crops[i].map(n=>n*img.width/390);
      ctx.drawImage(img,x,y,w,w,i*side,0,side,side);
    }
    return canvas.toDataURL('image/webp',.97);
  },{shots,crops});
  save(path.join(__dirname,'assets/tiles.webp'),data);
}
async function board(page,all,shots,wide,gameSet) {
  const items=all.map(t=>({theme:t,number:gameSet?paired.indexOf(t)+1:themes.indexOf(t)+1,src:shots.get(t[0])}));
  const data=await page.evaluate(async({items,wide,gameSet,android})=>{
    const canvas=document.createElement('canvas');
    const cols=gameSet?(wide?2:3):(wide?3:6),rows=Math.ceil(items.length/cols);
    const w=wide?844:390,h=wide?390:844,gap=wide?43:36,margin=wide?52:44;
    const head=121,stride=h+109;
    const W=canvas.width=2*margin+w*cols+(cols-1)*gap,H=canvas.height=head+stride*rows+25;
    const ctx=canvas.getContext('2d');ctx.imageSmoothingQuality='high';
    const text=(s,x,y,style,color,align='left')=>{
      ctx.textAlign=align;ctx.fillStyle=color;ctx.font=style;ctx.fillText(s,x,y);
      return ctx.measureText(s).width;
    };
    const sc='"Microsoft YaHei",sans-serif',space='"Space Grotesk",sans-serif';
    await Promise.all([document.fonts.load('700 47px '+space),document.fonts.load('500 22px "IBM Plex Mono"')]);
    const background=ctx.createLinearGradient(0,0,W*.75,H);
    background.addColorStop(0,'#191c23');background.addColorStop(.44,'#101115');background.addColorStop(1,'#111318');
    ctx.fillStyle=background;ctx.fillRect(0,0,W,H);
    ctx.save();ctx.translate(margin-6,36);ctx.scale(1.62,1.62);
    ctx.fillStyle='#f7f9fb';ctx.fill(new Path2D('M4 2h18.5a6 6 0 0 1 6 6v4a7 7 0 0 1-7 7h-9v-6H20a2.5 2.5 0 1 0 0-5H4z'));
    ctx.fillStyle='#ff895c';ctx.fill(new Path2D('M4 13h5.4v11H22v6H4z'));ctx.restore();
    const brand=margin+60+text('PanelDeck',margin+60,77,'700 47px '+space,'#fbfbff');
    ctx.fillStyle='#434650';ctx.fillRect(brand+26,46,2,33);
    text(gameSet?'游戏主题':'全部主题',brand+53,73,'600 29px '+sc,'#d9dde6');
    const subtitle=(gameSet&&android?'Android 15':'手机')+'  '+(wide?'横屏':'竖屏')+'    /    '+items.length+' 套    /    模拟数据';
    text(subtitle,W-margin,72,'500 23px '+sc,'#b8bcc7','right');
    ctx.fillStyle='#373a42';ctx.fillRect(margin,head-9,W-margin*2,1);
    for(const [i,{theme,number,src}] of items.entries()){
      const [,origin,title,tint,,detail]=theme;
      const x=margin+i%cols*(w+gap),y=head+Math.floor(i/cols)*stride+77;
      const img=new Image();img.src=src;await img.decode();
      const accent=String(number).padStart(2,'0');
      text(accent,x+1,y-24,'500 22px "IBM Plex Mono"',tint);
      const nameW=text(title,x+45,y-23,'700 25px '+sc,'#f9faff');
      const originW=text(origin,x+w-1,y-24,'500 19px '+sc,'#bfc4d0','right');
      if(detail&&gameSet) {
        ctx.font='500 18px '+sc;
        const label='·  '+detail;
        if(nameW+originW+ctx.measureText(label).width<w-72)text(label,x+56+nameW,y-24,ctx.font,tint);
      }
      ctx.save();ctx.beginPath();ctx.roundRect(x,y,w,h,24);
      ctx.shadowColor='#0006';ctx.shadowBlur=18;ctx.shadowOffsetY=6;
      ctx.fillStyle='#080910';ctx.fill();ctx.restore();
      ctx.save();ctx.clip();ctx.drawImage(img,x,y,w,h);ctx.restore();
      ctx.lineWidth=1.5;ctx.strokeStyle='#f2f4ff30';ctx.stroke();
    }
    return canvas.toDataURL('image/webp',.965);
  },{items,wide,gameSet,android:!!android});
  save(path.join(out,'PanelDeck-'+(gameSet?'Games-':'')+(wide?'landscape':'portrait')+'.webp'),data);
}
(async()=>{
  fs.mkdirSync(out,{recursive:true});
  const browser=await chromium.launch(process.env.PREVIEW_BROWSER?{executablePath:process.env.PREVIEW_BROWSER}:{});
  try{
    const p=await browser.newPage({deviceScaleFactor:2,reducedMotion:'reduce',locale:'zh-CN',timezoneId:'Asia/Hong_Kong'});
    if(appImages)await p.clock.setFixedTime(new Date('2026-12-12T21:48:36+08:00'));
    p.on('pageerror',e=>{throw e});
    for(const wide of [false,true]){
      const shots=new Map();
      for(const t of themes)shots.set(t[0],await capture(p,t,wide));
      if(!wide)await sprite(p,[...shots.values()]);
      await board(p,wide?paired:games,shots,wide,true);
      await board(p,themes,shots,wide,false);
    }
  }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
