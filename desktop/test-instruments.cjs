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
      const percent=state==='zero'?0:state==='max'?100:67;
      const companion=state==='partial'?{keyboardBattery:0,codexWeeklyUsed:0}:
        {keyboardBattery:percent,mouseBattery:percent,codexWeeklyUsed:percent,codexFiveHourUsed:percent,
         codexWeeklyReset:Date.UTC(2026,11,15,1,30)/1000,codexFiveHourReset:Date.UTC(2026,11,12,16,15)/1000,
         codexForecast24h:percent,codexForecast48h:percent,codexLastGlobalReset:Date.UTC(2026,11,7,4)/1000};
      if(state==='offline')PanelDeck.offline();
      else PanelDeck.update({timestamp:state==='waiting'?0:++t,sampleAgeMs:state==='stale'?999999:0,cpu,gpu,companion,
        metrics:live?raw:Object.fromEntries(values.map(k=>[k,{value:55}])),screen:{reason:'本机测试'}});
      if(panel.dataset.live!==String(live))issue('connection');
      const all=[...panel.querySelectorAll('[data-k]')];
      const shown=all.filter(n=>n.checkVisibility({checkOpacity:true,checkVisibilityCSS:true})&&n.getBoundingClientRect().width>0);
      const visible=k=>shown.find(n=>n.dataset.k===k);
      const five=live&&state!=='partial';
      for(const k of ['keyboardBattery','mouseBattery','codexWeeklyRemaining','codexFiveHourRemaining','codexWeeklyReset',
          'codexFiveHourReset','codexForecast24h','codexForecast48h','codexLastGlobalReset']){
        if(k.startsWith('codexFive')&&!five){if(visible(k))issue('unexpected 5h');continue}
        const expected={codexWeeklyReset:'12/15 09:30',codexFiveHourReset:'12/13 00:15',codexLastGlobalReset:'12/07 12:00'};
        const raw=k.endsWith('Remaining')?100-companion[k.replace('Remaining','Used')]:companion[k];
        const value=(five&&expected[k])|| (live&&raw!=null?String(raw):'—');
        if(visible(k)?.textContent!==value)issue('companion '+k);
      }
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
// Test real Android pixel coordinates against WebView CSS pixels at 480 dpi.
// Range reports line boxes, so measure the painted ascent/descent of each label.
async function inspectEdges({theme,side,readings,state,legacy}) {
  const geometry=Deck.k90Geometry(side);
  const focus=theme==='clock'||theme==='game';
  PanelDeck.setDisplayGeometry(geometry);
  PanelDeck.setLayout(focus?theme:'full');
  PanelDeck.setTheme(focus?'studio':theme);
  const pack=theme.startsWith('pd-');
  if(pack) {
    const link=document.head.querySelector('link[href*="/theme/'+theme+'/theme.css"]');
    if(!link)throw new Error('Missing pack '+theme);
    if(!link.sheet)await new Promise((resolve,reject)=>{link.onload=resolve;link.onerror=reject});
  }
  const shadow=document.body.classList.contains('deck-active');
  if(shadow!==(!legacy&&!pack))throw new Error('Unexpected renderer for '+theme);
  const root=(shadow?document.getElementById('instruments').shadowRoot:document).getElementById('panel');
  const {width,height}=visualViewport;
  const metrics=Object.fromEntries(Object.entries(readings).map(([key,value])=>[key,{value,source:'测试 '+key}]));
  const pct=state==='max'?100:86;
  const companion={keyboardBattery:pct,mouseBattery:pct,codexWeeklyUsed:state==='max'?0:53,codexFiveHourUsed:100,
    codexWeeklyReset:1797783181,codexFiveHourReset:1797783081,codexForecast24h:pct,codexForecast48h:pct,
    codexLastGlobalReset:Date.UTC(2026,11,7,4)/1000};
  // The usual weekly-only display and the worst-case dual display must both fit.
  if(state==='normal')delete companion.codexFiveHourUsed;
  PanelDeck.update({timestamp:Date.now(),sampleAgeMs:0,cpu:'AMD Ryzen 7 9800X3D',gpu:'NVIDIA GeForce RTX 5090 D',companion,
    screen:{reason:'电脑已开机，保持亮屏'},metrics});
  PanelDeck.battery(100,true);
  if(state==='offline')PanelDeck.offline();
  void root.offsetWidth;
  await document.fonts.ready;
  const rect=root.getBoundingClientRect(),scale=rect.width/root.offsetWidth;
  const issues=[];
  if(Math.abs(rect.left)>1||Math.abs(rect.top)>1||Math.abs(rect.width-width)>1||Math.abs(rect.height-height)>1)
    issues.push('panel does not fill the viewport');
  if(!(shadow?root.parentElement:root).hasAttribute(side==='top'?'data-top-cutout':'data-edges'))issues.push('no window geometry');
  const ctx=document.createElement('canvas').getContext('2d');
  const range=document.createRange(),walker=document.createTreeWalker(root,NodeFilter.SHOW_TEXT);
  let visible=0;
  while(walker.nextNode()){
    const text=walker.currentNode,el=text.parentElement,value=text.nodeValue.trim();
    if(!value||!el.checkVisibility({checkOpacity:true,checkVisibilityCSS:true})||el.closest('svg,style,script'))continue;
    const css=getComputedStyle(el);
    if(parseFloat(css.fontSize)<1||css.color==='rgba(0, 0, 0, 0)')continue;
    ctx.font=[css.fontStyle,css.fontWeight,css.fontSize,css.fontFamily].join(' ');
    const m=ctx.measureText(value);
    range.selectNodeContents(text);
    for(const item of range.getClientRects()){
      if(!item.width||!item.height)continue;
      const base=item.y+(item.height+scale*(m.fontBoundingBoxAscent-m.fontBoundingBoxDescent))/2;
      let l=item.left,r=item.right,t=base-m.actualBoundingBoxAscent*scale,b=base+m.actualBoundingBoxDescent*scale;
      // Only painted text matters here. Long model names can end with an ellipsis.
      for(let parent=el;parent&&parent!==root;parent=parent.parentElement){
        const style=getComputedStyle(parent),bounds=parent.getBoundingClientRect();
        if(['hidden','clip'].includes(style.overflowX)){l=Math.max(l,bounds.left);r=Math.min(r,bounds.right)}
        if(['hidden','clip'].includes(style.overflowY)){t=Math.max(t,bounds.top);b=Math.min(b,bounds.bottom)}
      }
      if(r<=l||b<=t)continue;
      visible++;
      l*=geometry.width/width;r*=geometry.width/width;t*=geometry.height/height;b*=geometry.height/height;
      const label=value.slice(0,16);
      if(l< -4||r>geometry.width+4||t< -4||b>geometry.height+4)issues.push('viewport '+label);
      const corners=[[l,t],[geometry.width-r,t],[geometry.width-r,geometry.height-b],[l,geometry.height-b]];
      for(const [i,[x,y]] of corners.entries()){
        const radius=geometry.corners[i];
        if(x<radius&&y<radius&&Math.hypot(radius-x,radius-y)>radius-8)issues.push('corner '+i+' '+label);
      }
      for(const [x1,y1,x2,y2] of geometry.cutouts)
        if(r>x1-10&&l<x2+10&&b>y1-10&&t<y2+10)issues.push('camera '+label);
    }
  }
  const status=root.querySelector('.deck-status');
  if(status.querySelector('.deck-five').hidden!==(state!=='max'))issues.push('5h visibility');
  if(!status.querySelector('.deck-usage .deck-title').textContent.includes('Codex 剩余'))issues.push('quota label');
  for(const row of status.querySelectorAll('.deck-quota:not([hidden])')){
    const expected=state==='offline'?null:row.classList.contains('deck-five')?0:state==='max'?100:47;
    const value=row.querySelector('[data-k$=Remaining]');
    const track=row.querySelector('.meter');
    // Skewed bars have a wider axis-aligned screen box, even at zero fill.
    // Compare their actual CSS widths before transforms.
    const width=parseFloat(getComputedStyle(track).width),fill=parseFloat(getComputedStyle(track.firstElementChild).width);
    if(value.textContent!==String(expected??'—')||!(width>0)||!Number.isFinite(fill)||Math.abs(fill-width*(expected??0)/100)>.1)
      issues.push('remaining percentage or meter mismatch');
  }
  if(state==='normal'){
    for(const key of ['keyboardBattery','mouseBattery','codexWeeklyRemaining','codexWeeklyReset']){
      const value=status.querySelector('[data-k="'+key+'"]');
      const size=parseFloat(getComputedStyle(value).fontSize)*scale;
      // CSS pixels after the theme canvas is scaled to a 400 × 869 K90 viewport.
      const min=key.endsWith('Reset')?15:side==='top'?29:25;
      if(size<min||value.textContent==='—')issues.push('unreadable '+key+' '+size);
    }
  }
  if(!visible)issues.push('blank panel');
  return issues;
}
// Text bounds miss card borders, separators and SVG strokes. On the K90,
// HyperOS reports the lens centre 81.023 physical pixels from the short edge.
// Check the painted 36 px radius plus 12 px clearance, at 3 physical px per CSS px.
async function checkLens(page,side) {
  const {width,height}=page.viewportSize();
  const x=side==='top'?width/2:side==='left'?27:width-27,y=side==='top'?27:height/2;
  const shot=await page.screenshot({clip:{x:x-18,y:y-18,width:36,height:36}});
  return page.evaluate(async encoded=>{
    const img=new Image();
    img.src='data:image/png;base64,'+encoded;
    await img.decode();
    const ctx=document.createElement('canvas').getContext('2d');
    ctx.drawImage(img,0,0);
    const pixels=ctx.getImageData(0,0,36,36).data;
    let edges=0;
    for(let y=2;y<34;y++)for(let x=2;x<34;x++){
      if(Math.hypot(x-17.5,y-17.5)>16)continue;
      const i=(36*y+x)*4;
      // Smooth gradients and isolated star specks are fine. Look for
      // high-contrast steps across neighbouring pixels in either axis.
      if([4,36*4].some(d=>[0,1,2].some(c=>Math.abs(pixels[i+c-d]-pixels[i+c+d])>18)))edges++;
    }
    return edges;
  },shot.toString('base64'));
}
async function roundedDisplays(browser,errors,failures) {
  const folder=path.resolve(__dirname,'../theme');
  const packs=fs.readdirSync(folder).filter(dir=>dir.startsWith('pd-')).map(dir=>{
    const manifest=require(path.join(folder,dir,'theme.json'));
    return {...manifest,stylesheet:pathToFileURL(path.join(folder,dir,'theme.css')).href};
  }).filter(pack=>pack.landscape);
  let checks=0;
  for(const legacy of [false,true]) {
    const page=await browser.newPage({viewport:{width:869,height:400},reducedMotion:'reduce',offline:true,locale:'zh-CN'});
    if(legacy)await page.addInitScript(()=>{CSS.supports=()=>false});
    page.on('pageerror',e=>errors.push(String(e)));
    await page.clock.setFixedTime(new Date('2026-12-12T21:48:36+08:00'));
    await page.goto(url);
    await page.evaluate(packs=>PanelDeck.setThemePacks(packs),packs);
    for(const side of ['left','right','top']){
      const tall=side==='top';
      if(tall)await page.setViewportSize({width:400,height:869});
      const names=legacy?themes:[...themes,...(tall?[]:['clock','game']),...packs.map(pack=>pack.id)];
      for(const theme of names)for(const [state,readings] of Object.entries({normal:sample,max,offline:sample})){
        const issues=await page.evaluate(inspectEdges,{theme,side,state,readings,legacy});
        if(state==='normal'){
          const edges=await checkLens(page,side);
          if(edges>5)issues.push('visible edge at camera ('+edges+' pixels)');
        }
        failures.push(...issues.map(issue=>[legacy?'legacy':'current',theme,side,state,issue]));
        checks++;
      }
    }
    await page.close();
  }
  console.log('Checked '+checks+' K90 cases with left, right and top camera positions and '+packs.length+' CSS packs.');
  return checks;
}
async function forecastTransitions(page) {
  const results=await page.evaluate(()=>{
    const root=document.createElement('div');
    root.innerHTML=Deck.status;
    const view=Deck.forecastClock(root);
    const now=Date.UTC(2026,11,17,0)/1000;
    const time=seconds=>new Date((now+seconds)*1000);
    const reading={codexLastGlobalReset:now-5*86400,codexGlobalTarget:now+3662,codexGlobalWindowEnd:now+7200};
    const text=selector=>root.querySelector(selector).textContent;
    const snapshot=()=>root.querySelector('.deck-announcement').hidden?
      text('.deck-age'):[text('.deck-event'),text('.deck-target time'),text('.deck-countdown')];
    view.update(reading,time(0));
    const states=[snapshot()];
    for(const t of [1,3662,7200]){view.tick(time(t));states.push(snapshot())}
    view.update({...reading,codexGlobalDeadline:true,codexGlobalTarget:now+7200},time(5));
    states.push(snapshot());
    view.update(null,time(6));states.push(snapshot());
    return states;
  });
  assert.deepEqual(results,[['预计全局重置','12/17 09:01','01:01:02'],['预计全局重置','12/17 09:01','01:01:01'],
    ['预计全局重置','12/17 09:01','待确认'],' · 已过5天2小时',['全局重置截止','12/17 10:00','01:59:55'],'']);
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
    await page.setViewportSize({width:869,height:400});
    for(const side of ['left','right','top']){
      if(side==='top')await page.setViewportSize({width:400,height:869});
      await page.evaluate(side=>PanelDeck.setDisplayGeometry(Deck.k90Geometry(side)),side);
      const result=await page.evaluate(inspect,{names:side==='top'?themes:[...themes,'clock','game'],states});
      failures.push(...result.issues.map(issue=>['K90 '+side,...issue]));
      checks+=result.total;
    }
    await page.evaluate(()=>PanelDeck.setDisplayGeometry(null));
    checks+=await roundedDisplays(browser,errors,failures);
    fs.writeFileSync(path.join(out,'instruments.json'),JSON.stringify({checks,errors,failures},null,2));
    await forecastTransitions(page);
    await history(page);
    assert.deepEqual(errors,[]);
    assert.equal(failures.length,0,JSON.stringify(failures.slice(0,10)));
    console.log('PASS '+checks+' WebView layout and reading cases plus chart gaps, zero, keepalive, history limit, pause, custom CSS and recovery.');
  } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
