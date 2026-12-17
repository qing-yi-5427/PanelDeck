// Deterministic screenshot comparison with a local browser and synthetic readings.
// --update is explicit, normal runs only write to artifacts/ and fail on differences.
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path'), { pathToFileURL } = require('url');
const assert = require('assert/strict');
const reference = path.join(__dirname,'testdata/panel-baselines');
const output = path.resolve(__dirname,'../artifacts/screenshot-checks');
const update = process.argv.includes('--update');
const themes = require('./theme-catalog.json').map(x => x.id);
const url = pathToFileURL(path.resolve(__dirname,'../themes/index.html')).href;
const fields = {cpuLoad:42,cpuTemp:65,cpuPower:85.5,cpuClock:4950,cpuFan:1370,
  gpuLoad:94,gpuTemp:73,gpuPower:286.2,gpuClock:2725,gpuFan:2050,ramLoad:48,ramUsed:30.7,
  vramLoad:66,vramUsed:15.8,gameFps:144,gameFrameTime:6.94,gameFpsLow:112,
  netDownload:24600000,netUpload:3400000};
const data = {timestamp:1,sampleAgeMs:0,cpu:'TEST CPU · 16 CORE',gpu:'TEST GPU · 24 GB',
  companion:{keyboardBattery:78,mouseBattery:94,codexWeeklyUsed:62,codexFiveHourUsed:31,
    codexWeeklyReset:1797783181,codexFiveHourReset:1797783081,codexForecast24h:13,codexForecast48h:24,
    codexLastGlobalReset:Date.UTC(2026,11,7,4)/1000},
  screen:{reason:'电脑运行中'},metrics:Object.fromEntries(Object.entries(fields).map(([k,value]) =>
    [k,{value,source:k==='gameFps'?'显示帧率':'合成读数'}]))};
// Fill the entire history with a repeatable signal. The last sample preserves
// the exact readings above, including the decimal formatting and network units.
const samples = Array.from({length:49}, (_,i) => ({
  ...data, timestamp: i+1,
  metrics: Object.fromEntries(Object.entries(data.metrics).map(([key,metric],j) => {
    const wave = .035*Math.sin(i*.31+j) + .017*Math.cos(i*1.25+j*.3) + .008*Math.sin(i*2.87);
    return [key,{...metric,value:metric.value*(i===48 ? 1 : 1+wave)}];
  }))
}));

async function prepare(page, theme, layout, width, height, state, legacy=false) {
  await page.setViewportSize({width,height});
  await page.evaluate(({theme,layout,samples,state}) => {
    PanelDeck.offline(); // Reset history even when consecutive cases share a layout.
    PanelDeck.setTheme(theme); PanelDeck.setLayout(layout); PanelDeck.battery(86,true);
    const last = samples.at(-1);
    if (state==='missing') {
      last.metrics.gameFps={value:null,source:'等待全屏游戏'};
      last.metrics.gameFpsLow=last.metrics.gameFrameTime={value:null};
    }
    for (const sample of samples) PanelDeck.update(sample);
    if (state==='waiting') PanelDeck.update({...last,timestamp:0});
    if (state==='offline') PanelDeck.offline();
  },{theme,layout,state,samples:legacy ? [data] : samples});

  const live = ['live','missing'].includes(state);
  await page.waitForFunction(({theme,layout,width,height,live,legacy}) => {
    const body=document.body;
    if (innerWidth!==width || innerHeight!==height || body.dataset.theme!==theme ||
        (body.dataset.focus || 'full')!==layout || body.classList.contains('landscape')!==(width>height)) return false;
    if (legacy) return document.getElementById('focus').getClientRects().length>0;
    const scope=document.getElementById('instruments').shadowRoot;
    const panel=scope?.getElementById('panel');
    return body.classList.contains('deck-active') && panel?.dataset.theme===(layout==='full'?theme:layout) &&
      panel.classList.contains(width>height?'wide':'tall') && panel.dataset.live===String(live) &&
      panel.querySelector('[data-k=gpuLoad]')?.textContent===(live?'94':'—') &&
      [...scope.querySelectorAll('link')].every(link=>link.sheet);
  },{theme,layout,width,height,live,legacy},{timeout:5000});
  return page.evaluate(async ({layout,state,live,legacy,keys}) => {
    const problems=[];
    const root=legacy ? document.getElementById('focus') :
      document.getElementById('instruments').shadowRoot.getElementById('panel');
    // Force layout before waiting for the fonts actually used by this scene.
    const bounds=root.getBoundingClientRect();
    const backgrounds=new Set();
    for(const node of [root,...root.querySelectorAll('*')]) {
      for(const pseudo of [null,'::before','::after']) {
        const image=getComputedStyle(node,pseudo).backgroundImage;
        for (const [,src] of image.matchAll(/url\("([^"]+)"\)/g)) backgrounds.add(src);
      }
    }
    await Promise.all([...backgrounds].map(async src=>{
      const image=new Image(); image.src=src; await image.decode();
    }));
    await document.fonts.ready;
    await new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done)));
    if ([...document.fonts].some(f=>f.status==='error')) problems.push('font failed');
    if (root.dataset.live!==String(live)) problems.push('freshness');
    function overflows(node) {
      const box=node.getBoundingClientRect();
      return box.left< -1 || box.right>innerWidth+1 || box.top< -1 || box.bottom>innerHeight+1 ||
        (node.clientWidth && node.scrollWidth>node.clientWidth+2 && node.id!=='focus-source');
    }
    if (legacy) {
      if (state==='offline' && [...root.querySelectorAll('[data-metric]')].some(n=>n.textContent!=='—')) problems.push('stale');
      const statusTop=root.querySelector('.deck-status').getBoundingClientRect().top;
      for(const section of root.querySelectorAll('.focus-cards,.focus-flow,.focus-hero')){
        if(section.getBoundingClientRect().bottom>statusTop+1)problems.push(section.className+' overlaps device readings');
      }
      for(const node of root.querySelectorAll('div,b,span')) {
        if(node.getClientRects().length && overflows(node)) problems.push((node.id || node.className || node.tagName)+' overflows');
      }
      return problems;
    }
    if (Math.abs(bounds.width-innerWidth)>1 || Math.abs(bounds.height-innerHeight)>1 ||
        Math.abs(bounds.left)>1 || Math.abs(bounds.top)>1) problems.push('panel bounds');
    if (document.getElementById('panel').getClientRects().length ||
        document.getElementById('focus').getClientRects().length) problems.push('fallback visible');
    const time=root.querySelector('[data-k=time]');
    if (time?.textContent!=='21:48' || !time.getClientRects().length || overflows(time)) problems.push('clock');
    const status=live?'已连接':state==='offline'?'已断开':'待采样';
    if (root.querySelector('[data-k=status]')?.textContent!==status) problems.push('connection state');
    for (const battery of root.querySelectorAll('[data-k=battery]'))
      if (battery.textContent!=='86') problems.push('battery');
    const clock=['gpuLoad','gpuTemp','cpuLoad','cpuTemp','ramUsed','ramLoad'];
    const game=[...clock,'gameFps','gameFpsLow','gameFrameTime','netDownload','netUpload'];
    const available=key=>live && !(state==='missing' && key.startsWith('game'));
    for (const key of layout==='full'?keys:layout==='clock'?clock:game) {
      const nodes=root.querySelectorAll('[data-k="'+key+'"]'), node=nodes[0];
      if (nodes.length!==1 || !node.checkVisibility({opacityProperty:true,visibilityProperty:true})) {
        problems.push(key+' hidden or repeated');continue;
      }
      const text=available(key)?document.querySelector('[data-key="'+key+'"]').textContent:'—';
      if (node.dataset.available!==String(available(key)) || node.textContent!==text) problems.push(key+' incorrect');
      if (overflows(node)) problems.push(key+' overflows');
    }
    for (const svg of root.querySelectorAll('[data-line]')) {
      const key=svg.dataset.line, path=svg.querySelector('.trace').getAttribute('d') || '';
      const segments=path.match(svg.dataset.kind==='bars'?/M/g:/C/g) || [];
      if (segments.length!==(available(key)?48:0)) problems.push(key+' wrong history length');
    }
    return problems;
  },{layout,state,live,legacy,keys:Object.keys(fields)});
}

async function compare(worker, image, expected) {
  // Use the browser's PNG decoder. Compare filtered RGB pixels at 50% to
  // tolerate small text rasterization differences without hiding layout changes.
  return worker.evaluate(async ([png,base]) => {
    async function decode(src) {
      const img = new Image(); img.src = 'data:image/png;base64,' + src; await img.decode(); return img;
    }
    const actual = await decode(png), canvas = document.createElement('canvas');
    canvas.width = actual.width/2; canvas.height = actual.height/2;
    const ctx = canvas.getContext('2d',{willReadFrequently:true});
    ctx.drawImage(actual,0,0,canvas.width,canvas.height);
    if (!base) return {png:canvas.toDataURL().split(',')[1]};
    const baseline = await decode(base);
    if (baseline.width !== canvas.width || baseline.height !== canvas.height) throw Error('Reference size changed');
    const pixels = ctx.getImageData(0,0,canvas.width,canvas.height).data;
    ctx.drawImage(baseline,0,0);
    const saved = ctx.getImageData(0,0,canvas.width,canvas.height).data;
    let delta=0,hot=0;
    for(let i=0;i<pixels.length;i+=4) {
      let d=0;
      for(let c=0;c<3;c++) d+=Math.abs(pixels[i+c]-saved[i+c]);
      delta+=d/3;
      if(d>120) hot++;
    }
    return {mean:delta*4/pixels.length,changed:hot*4/pixels.length};
  },[image.toString('base64'),expected]);
}

(async () => {
  fs.mkdirSync(output,{recursive:true});
  if(update) fs.mkdirSync(reference,{recursive:true});
  const browser = await chromium.launch({headless:true,
    executablePath:process.env.PREVIEW_BROWSER || process.env.PANELDECK_BROWSER || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});
  try {
    const options = {timezoneId:'Asia/Hong_Kong',locale:'zh-CN',reducedMotion:'reduce'};
    const page = await browser.newPage(options), legacy = await browser.newPage(options);
    const worker = await browser.newPage();
    const errors = [], report = [], updates = new Map();
    await legacy.addInitScript(()=>{ CSS.supports=()=>false; });
    for (const target of [page,legacy]) {
      target.on('pageerror', e => errors.push(e.message));
      target.on('requestfailed', r => errors.push(r.url()+' '+r.failure().errorText));
      await target.clock.setFixedTime(new Date('2026-12-12T21:48:36+08:00'));
      await target.goto(url);
    }
    async function check(theme,layout,width,height,state='live') {
      const name = [theme,layout,width,height,state].join('-') + '.png';
      const problems = await prepare(page,theme,layout,width,height,state);
      if(problems.length) errors.push(name+' '+problems.join(', '));
      if (layout!=='full') {
        const fallback = await prepare(legacy,theme,layout,width,height,state,true);
        if (fallback.length) errors.push(name+' legacy '+fallback.join(', '));
      }
      const file = path.join(reference,name);
      const current = await page.screenshot({path:path.join(output,name),animations:'disabled'});
      if (!update && !fs.existsSync(file)) { errors.push('Missing reference '+name); return; }
      const diff = await compare(worker,current,update ? null : fs.readFileSync(file).toString('base64'));
      if (update) updates.set(file,Buffer.from(diff.png,'base64'));
      else {
        report.push({name,...diff});
        if(diff.mean>1.8 || diff.changed>0.012) errors.push(name + ' ' + JSON.stringify(diff));
      }
    }
    for(const theme of themes) {
      await check(theme,'full',390,844);
      await check(theme,'full',844,390);
    }
    for(const mode of ['game','clock']) {
      for(const [w,h] of [[844,390],[800,360],[800,600],[960,540]]) await check('classic',mode,w,h);
      for(const state of ['offline','waiting','missing']) await check('classic',mode,844,390,state);
    }
    if (!update) fs.writeFileSync(path.join(output,'comparison.json'),JSON.stringify(report,null,2));
    assert.deepEqual(errors,[]);
    for (const [file,png] of updates) fs.writeFileSync(file,png);
    console.log(update ? 'Updated reference screenshots' : 'PASS ' + report.length + ' screenshots and layout checks');
  } finally { await browser.close(); }
})().catch(e=>{console.error(e);process.exitCode=1;});
