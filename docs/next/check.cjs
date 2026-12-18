// Browser regression checks for the offline preview. Uses the same catalogue as the gallery.
const {chromium}=require('playwright');
const path=require('node:path');
const fs=require('node:fs');
const {pathToFileURL}=require('node:url');
const assert=require('node:assert/strict');
const themes=require('./catalog.js');
const names=themes.map(t=>t[0]);
assert.deepEqual(names,require('../../desktop/theme-catalog.json').map(t=>t.id),'Preview catalogue differs from the app');
const out=path.resolve(__dirname,'../../artifacts/PanelDeck-Theme-Preview');
const problems=[],passed=[];
function ok(message){console.log('PASS',message);passed.push(message)}
const fileUrl=file=>pathToFileURL(path.resolve(__dirname,file)).href;
const dimensions=[[390,844],[320,568],[360,800],[412,915],[375,812],[390,789],[335,844],[320,513],[220,568],[197,429],[185,332],[368,823],[393,851]];
const sensors=['time','cpuLoad','cpuTemp','cpuPower','cpuClock','cpuFan','gpuLoad','gpuTemp','gpuPower','gpuClock','gpuFan','ramLoad','ramUsed','vramLoad','vramUsed','gameFps','gameFpsLow','gameFrameTime','netDownload','netUpload'];
const compact=['time','gpuLoad','gpuTemp','cpuLoad','cpuTemp','ramLoad','ramUsed'];
const focus={clock:compact,game:[...compact,...sensors.slice(-5)]};
const err=e=>problems.push(String(e).slice(0,290));
function listen(p) {
  p.on('pageerror',err);
  p.on('requestfailed',r=>err('failed to load '+r.url().slice(0,140)));
  p.on('request',r=>{if(/^https?:/.test(r.url()))err('unexpected network '+r.url())});
}
async function checkPanels(browser) {
  const ctx=await browser.newContext({locale:'zh-CN',offline:true,reducedMotion:'reduce'});
  const page=await ctx.newPage();
  listen(page);
  await page.goto(fileUrl('panel.html')+'#genshin&still');
  let checks=0;
  for(const [width,height] of dimensions.flatMap(([a,b])=>[[a,b],[b,a]])) {
    await page.setViewportSize({width,height});
    const sets=width>height?[...names,...Object.keys(focus)]:names;
    const result=await page.evaluate(async({sets,focus,sensors})=>{
      let total=0;
      const issues=[];
      const panel=document.querySelector('#panel');
      // Inline spans extend through the font's leading. Use visible glyph height for
      // collisions, especially the deliberately tight clock/date pairs.
      const ctx=document.createElement('canvas').getContext('2d');
      function ink(el,scale) {
        const style=getComputedStyle(el);
        ctx.font=[style.fontStyle,style.fontWeight,style.fontSize,style.fontFamily].join(' ');
        const m=ctx.measureText(el.textContent),r=el.getBoundingClientRect();
        const baseline=r.y+(r.height+scale*(m.fontBoundingBoxAscent-m.fontBoundingBoxDescent))/2;
        return new DOMRect(r.x,baseline-m.actualBoundingBoxAscent*scale,r.width,(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent)*scale);
      }
      function show(data) {
        window.dispatchEvent(new MessageEvent('message',{source:window,data:{type:'deck-preview',...data}}));
      }
      const variants=['still','live','dual','partial','offline'];
      const keys=['gpuLoad','gpuTemp','gpuFan','gpuClock','gpuPower','vramLoad'];
      for (const name of sets) {
        for (const state of variants) {
          total++;
          const problem=msg=>issues.push([innerWidth+'x'+innerHeight,name,state,msg].join(' '));
          const offline=state==='offline',missing=state==='partial'?['gpuTemp','vramLoad']:[];
          show({name,stamp:0,paused:state!=='live',offline,missing,fiveHour:state==='dual'});
          const five=panel.querySelector('.deck-five');
          if((five.getBoundingClientRect().width>0)!==(state==='dual'))problem('5h visibility');
          void panel.offsetHeight;
          if(state==='still')await document.fonts.ready;
          if(panel.dataset.theme!==name||panel.classList.contains('wide')!==(innerWidth>innerHeight))problem('layout');
          const fields=Array.from(panel.querySelectorAll('[data-k]'));
          const required=focus[name]||sensors;
          const box=panel.getBoundingClientRect(),scale=box.width/panel.offsetWidth;
          const visible=fields.filter(el=>el.getBoundingClientRect().width>.01&&el.checkVisibility({checkOpacity:true,checkVisibilityCSS:true}));
          const positions=visible.map(el=>({key:el.dataset.k,box:ink(el,scale)}));
          for(const k of required) {
            const list=visible.filter(el=>el.dataset.k===k);
            if(!list.length)problem('missing '+k);
            for(const el of list) {
              const absent=(offline||missing.includes(k))&&k!=='time';
              if(!el.textContent.trim()||(el.textContent==='—')!==absent)problem('stale '+k);
              if(el.dataset.available!==String(!absent))problem('availability '+k);
            }
          }
          for(const [i,{key,box:r}] of positions.entries()) {
            if(r.x< -1||r.y< -1||r.right>innerWidth+1||r.bottom>innerHeight+1)problem('bounds '+key);
            for(const {key:k,box:b} of positions.slice(i+1)) {
              if(Math.min(r.right,b.right)-Math.max(r.left,b.left)>2*scale&&Math.min(r.bottom,b.bottom)-Math.max(r.top,b.top)>2*scale)problem('collision '+key+' / '+k);
            }
          }
          const text=document.createTreeWalker(panel,NodeFilter.SHOW_TEXT);
          const range=document.createRange();
          for(let n=text.nextNode();n;n=text.nextNode()) {
            if(!n.nodeValue.trim()||n.parentElement.closest('svg')||!n.parentElement.checkVisibility())continue;
            range.selectNodeContents(n);const r=range.getBoundingClientRect();
            if(r.width&&r.height&&(r.x< -1||r.y< -1||r.right>innerWidth+1||r.bottom>innerHeight+1))problem('text outside '+n.nodeValue);
          }
          for(const el of panel.querySelectorAll('[data-line]')) {
            if((getComputedStyle(el).visibility==='hidden')!==(offline||missing.includes(el.dataset.line)))problem('chart state '+el.dataset.line);
          }
          if(name==='express') {
            const nodes=Array.from(panel.querySelectorAll('[data-eidolon]'));
            if(nodes.length!==6)problem('missing eidolons');
            for(const [i,gem] of nodes.entries()) {
              const lit=getComputedStyle(gem.querySelector('label i')).boxShadow!=='none';
              if(lit!==(!offline&&!missing.includes(keys[i])))problem('eidolon '+keys[i]);
              const facet=gem.querySelector('.kafka-facet');
              for(const node of gem.querySelectorAll('label,small,[data-k]')) {
                const r=node.getBoundingClientRect();
                for(const x of [r.left+scale,r.right-scale])for(const y of [r.top+2*scale,r.bottom-2*scale]){
                  if(!document.elementsFromPoint(x,y).includes(facet))problem('outside facet '+keys[i]+' '+node.textContent);
                }
              }
            }
          }
        }
      }
      return {issues,total};
    },{sets,focus,sensors});
    problems.push(...result.issues);
    checks+=result.total;
  }
  await ctx.close();
  if(!problems.length)ok(checks+' sensor/layout checks across '+dimensions.length*2+' viewports, '+names.length+' themes and 2 landscape modes (weekly only, live, dual, partial and disconnected).');
}
async function gallery(browser) {
  const ctx=await browser.newContext({locale:'zh-CN',offline:true,viewport:{width:1366,height:768}});
  const page=await ctx.newPage();
  page.setDefaultTimeout(5500);
  listen(page);
  const portable=path.join(out,'PanelDeck-Preview.html');
  const source=fs.readFileSync(portable,'utf8');
  assert(!source.includes('assets/'),'Bundled file references asset directory');
  const url=pathToFileURL(portable).href;
  const visit=(hash='')=>page.goto(url+hash);
  const frame=side=>page.frameLocator('#'+side+' iframe');
  const tall=frame('portrait'),wide=frame('landscape');
  const button=name=>page.locator('button[data-theme="'+name+'"]');
  const choose=async(name)=>{await button(name).click();await both(name)};
  const state=(view,name,orientation)=>view.locator('#panel[data-theme="'+name+'"].'+orientation).waitFor();
  const both=name=>Promise.all([state(tall,name,'tall'),state(wide,name,'wide')]);
  const readings=view=>view.locator('[data-k]').evaluateAll(nodes=>Object.fromEntries(nodes.map(n=>[n.dataset.k,n.textContent])));
  const visible=view=>view.locator('#panel').evaluate(async(panel)=>{
    await document.fonts.ready;
    const assets=new Set(),errors=[];
    const specific={
      genshin:'.gx-portrait',starrail:'.hsr-splash',express:'.hsr-splash',
      teyvat:'.gt-flower',cobalt:'.st-chrome'
    };
    const theme=panel.dataset.theme;
    const required=specific[theme];
    if(required) {
      const el=panel.querySelector(required);
      if(!el||!getComputedStyle(el).backgroundImage.includes('url(')||!el.getBoundingClientRect().width)errors.push('missing art '+required);
    }
    if(theme==='express')for(const n of panel.querySelectorAll('.kafka-facet')){
      if(!getComputedStyle(n,'::before').backgroundImage.includes('url('))errors.push('missing fragment');
    }
    for (const node of panel.querySelectorAll('*')) {
      for(const [,url] of getComputedStyle(node).backgroundImage.matchAll(/url\("([^"]+)"\)/g))assets.add(url);
    }
    const sizes=[];
    for(const src of assets) {
      const i=new Image();
      try {i.src=src;await i.decode();sizes.push([i.width,i.height].join('x'))}
      catch{errors.push('image failed '+src.slice(0,44))}
    }
    if(['starrail','express'].includes(theme)&&!sizes.includes('1683x1441'))errors.push('missing high-resolution art');
    if(theme==='genshin'&&(!sizes.includes('750x1800')||!panel.textContent.includes('安娜丝塔夏')))errors.push('wrong character');
    if(['zzz','interknot','teyvat'].includes(theme)&&!assets.size)errors.push('missing game art');
    for(const f of document.fonts)if(f.status==='error')errors.push(f.family);
    return errors;
  });
  await visit();
  await both('studio');
  assert.equal(await page.locator('#choices button').count(),themes.length);
  await page.click('button[data-scope=games]');
  await both('genshin');
  assert.equal(await page.locator('#choices button').count(),6);
  assert.deepEqual(await page.locator('#choices h2').allTextContents(),['原神','崩坏：星穹铁道','绝区零']);
  assert.deepEqual(await page.locator('#choices button').evaluateAll(items=>items.map(i=>i.dataset.theme)),['genshin','teyvat','starrail','express','zzz','interknot']);
  const first=await readings(tall);
  await tall.locator('#panel').evaluate((p,first)=>new Promise((resolve,reject)=>{
    let deadline=performance.now()+2200;
    const watch=()=>{
      if([...p.querySelectorAll('[data-k]')].some(el=>first[el.dataset.k]!==el.textContent)){resolve(true);return}
      if(performance.now()>deadline)reject(Error('display did not update'));
      else requestAnimationFrame(watch);
    };
    watch();
  }),first);
  await page.click('#play');
  await tall.locator('.paused #panel').waitFor();await wide.locator('.paused #panel').waitFor();
  const frozen=await readings(tall);
  assert.deepEqual(await readings(wide),frozen,'orientations out of sync');
  await page.waitForTimeout(1150);
  assert.deepEqual(await readings(tall),frozen,'pause failed');
  await page.keyboard.press('ArrowLeft');await both('interknot');
  await page.click('#next');await both('genshin');
  await page.click('#next');await both('teyvat');
  await page.click('#prev');await both('genshin');
  ok('Gallery opened offline on Studio, then switched to the Tsaritsa. Live readings, pause, dual-screen sync and game navigation passed.');
  await page.click('button[data-scope=all]');
  assert.equal(await page.locator('#choices button').count(),themes.length);
  for(const id of names) {
    await choose(id);
    for(const view of [tall,wide]){
      const problems=await visible(view);
      assert.deepEqual(problems,[],id+' embedded assets: '+problems.join(' / '));
    }
  }
  ok('All '+names.length+' embedded themes opened in both orientations with required pictures and fonts. Both full-resolution Star Rail illustrations decoded.');
  await page.click('button[data-scope=games]');
  await choose('express');
  const testGems=async wanted=>{
    for(const view of [tall,wide]){
      const lit=await view.locator('.kafka-gem').evaluateAll(nodes=>nodes.filter(n=>getComputedStyle(n.querySelector('label i')).boxShadow!=='none').map(n=>Number(n.dataset.eidolon)));
      assert.deepEqual(lit,wanted);
    }
  };
  await page.selectOption('#link','notice');
  for(const view of [tall,wide]){
    await view.locator('.deck-announcement').waitFor({state:'visible'});
    assert.match(await view.locator('.deck-countdown').textContent(),/^\d\d:\d\d:\d\d$/);
    assert.equal(await view.locator('.deck-outlook').isVisible(),false);
  }
  await page.selectOption('#link','normal');
  for(const view of [tall,wide])await view.locator('.deck-outlook').waitFor({state:'visible'});
  ok('Global notices replace the history and probabilities on both screens and switch back cleanly.');
  for(const state of ['normal','dual','normal','dual','partial']){
    await page.selectOption('#link',state);
    for(const view of [tall,wide]){
      await view.locator('.deck-five').waitFor({state:state==='dual'?'visible':'hidden'});
      assert.equal(await view.locator('[data-k=codexWeeklyRemaining]').textContent(),'38');
      if(state==='dual')assert.equal(await view.locator('[data-k=codexFiveHourRemaining]').textContent(),'69');
    }
  }
  ok('5h is opt-in and collapses on both screens when the sample returns to a weekly-only account.');
  await Promise.all([tall,wide].map(v=>v.locator('[data-k=gpuTemp][data-available=false]').waitFor()));
  await testGems([1,3,4,5]);
  const partial=await readings(tall);
  assert.notEqual(partial.vramUsed,'—');
  assert.equal(partial.vramLoad,'—');
  await page.selectOption('#link','offline');
  await Promise.all([tall,wide].map(v=>v.locator('.offline #panel').waitFor()));
  await testGems([]);
  const offline=await readings(tall);
  for(const k of sensors.slice(1))assert.equal(offline[k],'—');
  await page.selectOption('#link','normal');
  await Promise.all([tall,wide].map(v=>v.locator('[data-k=gpuTemp][data-available=true]').waitFor()));
  await testGems([1,2,3,4,5,6]);
  ok('GPU temperature and VRAM percentage dim exactly two Eidolons. Offline and restored sensors dim and relight all six.');
  await choose('genshin');
  for(const key of ['clock','game']) {
    await page.click('button[data-layout='+key+']');await state(wide,key,'wide');await state(tall,'genshin','tall');
  }
  await choose('starrail');
  for(const ratio of ['16','20','19.5']) {
    await page.selectOption('#ratio',ratio);
    for(const v of ['tall','wide','both']) {
      await page.click('button[data-view='+v+']');
      const orientation=await page.locator('body').getAttribute('data-view');
      assert.equal(orientation,v);
      for(const id of ['portrait','landscape']){
        const rect=await page.locator('#'+id).boundingBox();
        if(v==='both'||(v==='tall')===(id==='portrait')){
          assert(rect,'missing '+id);
          assert(Math.abs(Math.max(rect.width,rect.height)/Math.min(rect.width,rect.height)-Number(ratio)/9)<.02);
        }else assert.equal(rect,null);
      }
    }
  }
  for (const side of ['left','right']) {
    await page.selectOption('#ratio','k90-'+side);
    const screen=await wide.locator('#screen[data-edges]').elementHandle();
    await (await screen.ownerFrame()).waitForFunction(side=>{
      const style=document.getElementById('screen').style;
      return parseFloat(style.getPropertyValue('--hole-'+side))>50 &&
        parseFloat(style.getPropertyValue('--hole-'+(side==='left'?'right':'left')))===0;
    },side);
    const bounds=await page.locator('#landscape').boundingBox();
    assert(Math.abs(bounds.width/bounds.height-2608/1200)<.02);
    assert.equal(await page.locator('body').getAttribute('data-camera'),side);
    await tall.locator('#screen[data-top-cutout]').waitFor();
  }
  await page.selectOption('#ratio','19.5');
  await wide.locator('#screen:not([data-edges])').waitFor();
  ok('K90 Pro Max camera sides and return to the rectangular preview passed.');
  await page.click('#portrait button');await page.locator('.immersive[data-view=tall]').waitFor();
  await page.click('#portrait button');await page.locator('body:not(.immersive)').waitFor();
  await page.keyboard.press('f');await page.locator('.immersive[data-view=wide]').waitFor();
  await page.keyboard.press('Escape');await page.locator('body:not(.immersive)').waitFor();
  ok('Three device aspect ratios, landscape focus modes, zoom, keyboard and paired layouts passed.');
  await page.setViewportSize({width:390,height:844});
  await page.click('#menu');await page.click('button[data-scope=all]');await button('classic').click();
  await state(tall,'classic','tall');
  await page.click('#menu');await page.click('button[data-scope=games]');await button('genshin').click();
  await state(tall,'genshin','tall');
  await page.mouse.move(316,341);await page.mouse.down();await page.mouse.move(46,341,{steps:7});await page.mouse.up();
  await state(tall,'teyvat','tall');
  assert.equal(await page.locator('body.immersive').count(),0);
  await page.click('#portrait button');await page.locator('body.immersive').waitFor();
  await page.setViewportSize({width:844,height:390});
  await state(wide,'teyvat','wide');
  await page.click('#landscape button');await page.locator('body:not(.immersive)').waitFor();
  await page.click('button[data-layout=clock]');await state(wide,'clock','wide');
  await page.setViewportSize({width:390,height:844});await state(tall,'teyvat','tall');
  await page.click('#next');await state(tall,'starrail','tall');
  await page.click('#next');await state(tall,'express','tall');
  await page.click('#next');await state(tall,'zzz','tall');
  ok('Mobile drawer, swipe, zoom, rotation, clock fallback and return to a themed screen passed.');
  const gallerySizes=[[320,568],[360,780],[390,844],[412,915],[568,320],[667,375],[812,375],[844,390],[915,412],[931,575],[1024,768],[1180,820],[1366,768],[1600,900],[1920,1080]];
  for(const [width,height]of gallerySizes) {
    await page.setViewportSize({width,height});
    await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
    const issues=await page.evaluate(()=>{
      const issues=[];
      const view=el=>el.offsetWidth&&el.offsetHeight;
      const els=[...document.querySelectorAll('.bar button,.bar select,.caption h1,.device,.layouts button,.brand,#menu span')].filter(view);
      for(const el of els) {
        const r=el.getBoundingClientRect();
        if(r.x< -1||r.y< -1||r.right>innerWidth+1||r.bottom>innerHeight+1)issues.push('outside '+(el.id||el.innerText));
        if(el.matches('#menu span')&&el.scrollWidth>el.clientWidth+1)issues.push('menu label clipped');
        for(const b of [...document.querySelectorAll('.device')].filter(view)){
          if(b===el)continue;
          const q=b.getBoundingClientRect();
          if(Math.min(r.bottom,q.bottom)-Math.max(r.top,q.top)>2&&Math.min(r.right,q.right)-Math.max(r.left,q.left)>2)issues.push('overlap with '+b.id+' '+(el.id||el.innerText));
        }
      }
      return issues;
    });
    if(issues.length)err(width+'x'+height+' '+issues.join(', '));
  }
  await visit('#express&partial&still');
  await both('express');
  await tall.locator('[data-k=vramLoad][data-available=false]').waitFor();
  await testGems([1,3,4,5]);
  await visit('#classic&still');await both('classic');
  assert.equal(await page.locator('#choices button').count(),themes.length);
  if(!problems.length)ok(gallerySizes.length+' gallery viewports and deep links passed. No network requests, failed loads or script errors.');
  await ctx.close();
}
async function touch(browser) {
  const ctx=await browser.newContext({locale:'zh-CN',offline:true,isMobile:true,hasTouch:true,deviceScaleFactor:2.75,viewport:{width:393,height:851}});
  const p=await ctx.newPage();
  p.setDefaultTimeout(5500);listen(p);
  const cdp=await ctx.newCDPSession(p);
  await p.goto(pathToFileURL(path.join(out,'PanelDeck-Preview.html')).href+'#genshin');
  const panel=(id,side='portrait')=>p.frameLocator('#'+side+' iframe').locator('#panel[data-theme="'+id+'"]');
  await panel('genshin').waitFor();
  async function swipe(direction) {
    const y=326,send=(type,x)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints:x?[{x,y}]:[]});
    await send('touchStart',196-direction*119);
    for(let i=-3;i<=4;i++)await send('touchMove',196+direction*30*i);
    await send('touchEnd');
  }
  await swipe(-1);await panel('teyvat').waitFor();
  await swipe(1);await panel('genshin').waitFor();
  await p.tap('#menu');await p.tap('button[data-theme=express]');
  await panel('express').waitFor();
  await p.tap('#portrait button');await p.locator('body.immersive').waitFor();
  await p.setViewportSize({width:851,height:393});
  await panel('express','landscape').waitFor();
  await p.tap('#landscape button');await p.locator('body:not(.immersive)').waitFor();
  await p.setViewportSize({width:393,height:851});
  for(const id of themes.filter(t=>t[5]).map(t=>t[0])) {
    await p.tap('#menu');await p.tap('button[data-theme="'+id+'"]');
    await panel(id).waitFor();
    const result=await panel(id).evaluate(el=>{
      const active=el.getAnimations({subtree:true}).filter(anim=>anim instanceof CSSAnimation&&anim.playState==='running');
      return {count:active.length,art:active.some(a=>a.effect.target.matches('.gx-portrait,.hsr-splash,.gt-flower'))};
    });
    assert(result.count>0&&result.art===false,'motion '+id);
    await p.tap('#play');
    await p.frameLocator('#portrait iframe').locator('body.paused').waitFor();
    assert(await panel(id).evaluate(el=>el.getAnimations({subtree:true}).filter(a=>a instanceof CSSAnimation).every(a=>a.playState==='paused')),'pause '+id);
    await p.tap('#play');
  }
  await p.emulateMedia({reducedMotion:'reduce'});
  await panel('interknot').evaluate(el=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));
  assert(await panel('interknot').evaluate(el=>!el.getAnimations({subtree:true}).some(a=>a instanceof CSSAnimation)));
  ok('Touch swipes, tap, rotation, motion, pause and reduced motion passed on a mobile Chromium viewport.');
  await ctx.close();
}
(async()=>{
  const browser=await chromium.launch(process.env.PREVIEW_BROWSER?{executablePath:process.env.PREVIEW_BROWSER}:{});
  try {
    if(!process.argv.includes('--gallery'))await checkPanels(browser);
    await gallery(browser);
    await touch(browser);

    if(problems.length)throw Error(problems.length+' issues\n'+problems.slice(0,25).join('\n'));
    if(!process.argv.includes('--gallery')) {
      const text=['Chromium '+browser.version()+' / synthetic samples / offline','',...passed.map(s=>'PASS  '+s)];
      fs.writeFileSync(path.join(out,'checks.txt'),text.join('\n')+'\n');
    }
  }finally{await browser.close()}
})().catch(e=>{console.error(String(e.stack||e).slice(0,1850));process.exitCode=1});
