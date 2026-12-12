// End-to-end layout checks against the local file actually shipped on both platforms.
// No app server, device or live samples are used.
const assert=require('node:assert/strict');
const path=require('node:path'), fs=require('node:fs');
const {pathToFileURL}=require('node:url');
const {chromium}=require('playwright');
const themes=require('./theme-catalog.json').map(t=>t.id);
const url=pathToFileURL(path.resolve(__dirname,'../themes/index.html')).href;
const out=path.resolve(__dirname,'../artifacts/theme-layout');
const sizes=[[320,568],[390,844],[412,915],[335,844],[320,513],[600,800],[393,851],[480,960]];
const sample={cpuLoad:42,cpuTemp:63,cpuClock:5400,cpuPower:86.4,cpuFan:1320,
  gpuLoad:89,gpuTemp:72,gpuClock:2790,gpuPower:362.5,gpuFan:1840,ramUsed:28.6,vramUsed:15.8,
  ramLoad:45,vramLoad:66,gameFps:144,gameFrameTime:6.9,gameFpsLow:112,netDownload:24600000,netUpload:3400000};
const max={gameFps:9999,gameFrameTime:1999.9,gameFpsLow:9999,cpuLoad:100,gpuLoad:100,cpuFan:9999,
  gpuFan:9999,cpuClock:6000,gpuClock:6000,cpuTemp:100,gpuTemp:100,cpuPower:199.9,gpuPower:575.5,
  ramUsed:192,vramUsed:96,ramLoad:100,vramLoad:100,netDownload:999900000,netUpload:999900000};
const states={normal:sample,max,warmup:{...sample,gameFpsLow:null},
  partial:{...sample,cpuTemp:null,gpuFan:null,gpuPower:null,vramLoad:null,netDownload:-1,netUpload:null},
  zero:Object.fromEntries(Object.keys(sample).map(k=>[k,0])),waiting:{},stale:{},offline:{}};
async function inspect({names,states}) {
  const panel=document.querySelector('#instruments').shadowRoot.querySelector('#panel');
  const wide=innerWidth>innerHeight;
  const {width,height}=visualViewport;
  const compact=['gpuLoad','gpuTemp','cpuLoad','cpuTemp','ramLoad','ramUsed'];
  const focus={clock:compact,game:[...compact,'gameFps','gameFrameTime','gameFpsLow','netDownload','netUpload']};
  const ctx=document.createElement('canvas').getContext('2d');
  const issues=[];
  let total=0,t=10000;
  function outside(r,b,tol=1) {
    return r.left<b.left-tol||r.right>b.right+tol||r.top<b.top-tol||r.bottom>b.bottom+tol;
  }
  function ink(el,scale) {
    const style=getComputedStyle(el);
    ctx.font=[style.fontStyle,style.fontWeight,style.fontSize,style.fontFamily].join(' ');
    const m=ctx.measureText(el.textContent),r=el.getBoundingClientRect();
    const base=r.y+(r.height+scale*(m.fontBoundingBoxAscent-m.fontBoundingBoxDescent))/2;
    return new DOMRect(r.x,base-m.actualBoundingBoxAscent*scale,r.width,(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent)*scale);
  }
  const view=new DOMRect(visualViewport.offsetLeft,visualViewport.offsetTop,width,height);
  const values=Object.keys(states.normal);
  for(const name of names){
    PanelDeck.setLayout(focus[name]?name:'full');
    PanelDeck.setTheme(focus[name]?'studio':name);
    void panel.offsetHeight;
    await document.fonts.ready;
    const rect=panel.getBoundingClientRect(),scale=rect.width/panel.offsetWidth;
    if(!document.body.classList.contains('deck-active')||panel.dataset.theme!==name||
        panel.classList.contains('wide')!==wide||outside(rect,view)||outside(view,rect))
      issues.push([name,'layout','wrong theme, orientation or viewport']);
    for(const [state,readings] of Object.entries(states)){
      total++;
      const issue=msg=>issues.push([name,state,msg]);
      const live=!['waiting','offline','stale'].includes(state);
      const raw=Object.fromEntries(Object.entries(readings).map(([k,value])=>[k,{value,source:'测试 '+k}]));
      const cpu=state==='max'?'AMD Ryzen Threadripper PRO 7995WX 96-Core Processor':'13th Gen Intel(R) Core(TM) i9-14900K';
      const gpu=state==='max'?'NVIDIA GeForce RTX 5090 D Founders Edition':'NVIDIA GeForce RTX 5090 D';
      PanelDeck.battery(state==='max'?100:86,state==='max');
      if(state==='offline')PanelDeck.offline();
      else PanelDeck.update({timestamp:state==='waiting'?0:++t,sampleAgeMs:state==='stale'?999999:0,cpu,gpu,
        metrics:live?raw:Object.fromEntries(values.map(k=>[k,{value:55}])),screen:{reason:'本机测试'}});
      if(panel.dataset.live!==String(live))issue('connection');
      const all=[...panel.querySelectorAll('[data-k]')];
      const shown=all.filter(n=>n.checkVisibility({checkOpacity:true,checkVisibilityCSS:true})&&n.getBoundingClientRect().width>0);
      const visible=k=>shown.find(n=>n.dataset.k===k);
      for (const key of [...(focus[name]||values),'time']){
        const el=visible(key);
        if(!el){issue('missing '+key);continue}
        if(key==='time'){if(!/^\d{2}:\d{2}$/.test(el.textContent))issue('clock');continue}
        const src=document.querySelector('[data-key="'+key+'"]');
        const present=live&&Number.isFinite(readings[key])&&(!key.startsWith('net')||readings[key]>=0);
        if(el.textContent!==src.textContent||el.dataset.available!==String(present)||(el.textContent==='—')===present)issue('value '+key);
      }
      if(!live&&visible('status')?.textContent!==({waiting:'待采样',offline:'已断开',stale:'已过期'})[state])issue('missing status');
      if(name!=='clock'&&visible('lowUnit')?.textContent!==(state==='warmup'?'统计中':'FPS'))issue('1% low label');
      if(name!=='clock'&&(visible('upUnit')?.textContent!==document.querySelector('#upload-unit').textContent||
        visible('downUnit')?.textContent!==document.querySelector('#download-unit').textContent))issue('network units');
      const positions=shown.map(n=>[n.dataset.k,ink(n,scale)]);
      for(const [i,[key,r]] of positions.entries()){
        if(outside(r,view))issue('bounds '+key);
        for(const [k,b] of positions.slice(i+1))
          if(Math.min(r.right,b.right)-Math.max(r.left,b.left)>2*scale&&Math.min(r.bottom,b.bottom)-Math.max(r.top,b.top)>2*scale)
            issue('collision '+key+' / '+k);
      }
      for(const el of shown){
        const k=el.dataset.k;
        if(!values.includes(k))continue;
        const r=ink(el,scale);
        for(let node=el.parentElement;node&&node!==panel;node=node.parentElement){
          const s=getComputedStyle(node);
          if((s.overflowX==='hidden'||s.overflowX==='clip')&&outside(r,node.getBoundingClientRect(),1.5*scale)) {
            issue('clipped '+k+' by '+(node.className||node.tagName));break;
          }
        }
      }
      for(const chart of panel.querySelectorAll('[data-line]')){
        if((!live||!Number.isFinite(readings[chart.dataset.line]))&&chart.querySelector('.trace').hasAttribute('d'))issue('stale chart');
      }
    }
  }
  return {issues,total};
}
async function history(page) {
  const result=await page.evaluate(sample=>{
    const viewer=document.querySelector('#instruments').shadowRoot;
    const path=()=>viewer.querySelector('[data-line="gpuLoad"] .trace').getAttribute('d');
    PanelDeck.setLayout('full');PanelDeck.setTheme('studio');PanelDeck.offline();
    const tick=(timestamp,value)=>PanelDeck.update({timestamp,cpu:'i9',gpu:'RTX',screen:{reason:'ok'},
      metrics:Object.fromEntries(Object.entries({...sample,gpuLoad:value}).map(([k,v])=>[k,{value:v}]))});
    tick(1,0);const first=path();
    for(let i=2;i<65;i++)tick(i,i);
    const full=path();
    tick(64,64);const same=full===path();
    tick(65,null);const missing=path();
    tick(66,0);const afterGap=path();
    tick(67,0);const zero=path();
    tick(1,1);const reset=path();
    PanelDeck.pause(true);const paused=viewer.querySelector('#screen').classList.contains('paused');
    PanelDeck.pause(false);const resumed=!viewer.querySelector('#screen').classList.contains('paused');
    PanelDeck.setThemePacks([{id:'local-css',stylesheet:'panel.css',landscape:true}]);
    PanelDeck.setTheme('local-css');
    const custom=document.body.dataset.theme==='local-css'&&!document.body.classList.contains('deck-active')
      &&document.querySelector('#panel').getBoundingClientRect().width>0;
    PanelDeck.setTheme('studio');
    const restored=document.body.classList.contains('deck-active')&&!document.querySelector('head link:last-child[href="panel.css"]');
    return {first,segments:full?.split(' C').length-1,same,missing,afterGap,flat:zero?.endsWith('240 31'),reset,paused,resumed,custom,restored};
  },sample);
  assert.deepEqual(result,{first:null,segments:48,same:true,missing:null,afterGap:null,flat:true,reset:null,paused:true,resumed:true,custom:true,restored:true});
}
(async()=>{
  fs.mkdirSync(out,{recursive:true});
  const browser=await chromium.launch({executablePath:process.env.PANELDECK_BROWSER||process.env.PREVIEW_BROWSER});
  const errors=[],failures=[];
  let checks=0;
  try{
    const page=await browser.newPage({locale:'zh-CN',reducedMotion:'reduce',timezoneId:'Asia/Hong_Kong'});
    page.on('pageerror',e=>errors.push(String(e)));
    page.on('requestfailed',r=>errors.push(r.url().slice(0,120)));
    page.on('request',r=>{if(/^https?:/.test(r.url()))errors.push('Unexpected network request')});
    await page.clock.setFixedTime(new Date('2026-12-12T21:48:36+08:00'));
    await page.goto(url);
    const cdp=await page.context().newCDPSession(page);
    for(const [w,h] of sizes)for(const [width,height] of [[w,h],[h,w]]) {
      await page.setViewportSize({width,height});
      const names=width>height?[...themes,'clock','game']:themes;
      await page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));
      const {issues,total}=await page.evaluate(inspect,{names,states});
      failures.push(...issues.map(issue=>[width+'x'+height,...issue]));
      checks+=total;
      if(w===390)for(const factor of [1.25,1.5,1]){
        await cdp.send('Emulation.setPageScaleFactor',{pageScaleFactor:factor});
        await page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));
        const zoomed=await page.evaluate(inspect,{names,states:{normal:sample}});
        failures.push(...zoomed.issues.map(issue=>[width+'x'+height+' @'+factor,...issue]));
        checks+=zoomed.total;
      }
    }
    fs.writeFileSync(path.join(out,'instruments.json'),JSON.stringify({checks,errors,failures},null,2));
    await history(page);
    assert.deepEqual(errors,[]);
    assert.equal(failures.length,0,JSON.stringify(failures.slice(0,10)));
    console.log('PASS '+checks+' WebView layout and reading cases plus chart gaps, zero, keepalive, history limit, pause, custom CSS and recovery.');
  } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
