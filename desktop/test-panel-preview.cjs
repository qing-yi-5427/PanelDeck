// Isolated browser server and synthetic readings; never opens the user's browser.
const {chromium}=require('playwright');
const http=require('http'),fs=require('fs'),path=require('path'),assert=require('assert/strict');
const root=fs.realpathSync(path.resolve(__dirname,'../themes')),out=path.resolve(__dirname,'../artifacts/ui-theme-sync');
const mime={'.html':'text/html','.js':'text/javascript','.css':'text/css','.woff2':'font/woff2',
  '.webp':'image/webp','.jpg':'image/jpeg','.jpeg':'image/jpeg','.png':'image/png','.svg':'image/svg+xml'};
const android=fs.readFileSync(path.resolve(__dirname,'../app/src/main/java/com/paneldeck/aida/PanelTheme.java'),'utf8');
const themes=android.match(/String\[\] IDS = \{([^}]+)\}/)[1].match(/"[^"]+"/g).map(JSON.parse);
const catalog=fs.readFileSync(path.resolve(__dirname,'PanelDeck.Desktop/Models.cs'),'utf8');
for(const theme of themes) assert(catalog.includes(`new("${theme}",`),`PC theme missing: ${theme}`);
let selected='glass',checks=0,timestamp=0;
let packCatalog=[];
const server=http.createServer((req,res)=>{
  res.setHeader('X-Content-Type-Options','nosniff');
  if(req.url==='/api/themes') {
    res.setHeader('Content-Type','application/json');
    res.end(JSON.stringify(packCatalog));return;
  }
  if(req.url.startsWith('/theme-packs/test-slate/theme.css?v=')) {
    res.setHeader('Content-Type','text/css');
    res.end('body[data-theme="test-slate"]{--test-version:'+new URL(req.url,'http://localhost').searchParams.get('v')+'}');return;
  }
  if(req.url==='/api/preview') {
    res.setHeader('Content-Type','application/json');
    res.end(JSON.stringify({panelTheme:selected,cpu:'PREVIEW CPU',gpu:'PREVIEW GPU',timestamp:++timestamp,
      metrics:{gpuLoad:{value:94},cpuLoad:{value:42},gameFps:{value:144}},screen:{reason:'合成测试数据'},sampleAgeMs:0}));
    return;
  }
  // Check the raw request target before URL normalization can erase dot segments.
  const pathname=req.url.split('?',1)[0];
  const name=pathname==='/'?'index.html':pathname==='/preview'?'preview.html':pathname.slice(1);
  const type=mime[path.extname(name)];
  if(type && pathname.startsWith('/') && /^(?:[\w-]+\/)*[\w-]+(?:\.[\w-]+)+$/.test(name)) {
    const candidate=path.join(root,name);
    const file=fs.existsSync(candidate) && fs.realpathSync(candidate);
    if(file && file.startsWith(root+path.sep) && fs.statSync(file).isFile()) {
      res.setHeader('Content-Type',type);
      res.end(fs.readFileSync(file));return;
    }
  }
  res.writeHead(404);res.end();
});
(async()=>{
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const base=`http://127.0.0.1:${server.address().port}`;
  const browser=await chromium.launch({headless:true,executablePath:process.env.PREVIEW_BROWSER||
    process.env.PANELDECK_BROWSER||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'});
  fs.mkdirSync(out,{recursive:true});
  try {
    const page=await browser.newPage({viewport:{width:1280,height:900}}),errors=[];
    page.on('pageerror',error=>errors.push(error.message));
    page.on('response',r=>{
      if(!r.ok() && r.status()!==304 && !r.url().endsWith('/favicon.ico')) errors.push(r.status()+' '+r.url());
    });
    for(const target of ['/skins/../panel.css','/skins/%2e%2e/panel.css','/skins/..\\panel.css','//panel.css']) {
      const status=await new Promise((resolve,reject)=>http.get(base,{path:target},res=>{
        res.resume();resolve(res.statusCode);
      }).on('error',reject));
      assert.equal(status,404,target);checks++;
    }
    for(const [asset,type] of [['skins/atelier.css','text/css'],['skins/atelier.js','text/javascript'],
      ['assets/march.png','image/png'],['assets/anastasya.jpg','image/jpeg'],['assets/loop.webp','image/webp'],
      ['assets/manrope-latin-wght-normal.woff2','font/woff2']]) {
      const response=await page.request.get(base+'/'+asset);
      assert.equal(response.status(),200,asset);assert.equal(response.headers()['content-type'],type,asset);checks+=2;
    }
    await page.goto(base+'/preview');
    const panel=page.frameLocator('#panel-frame');
    async function visible(theme,direction='tall',scene=theme) {
      const body=panel.locator('body.deck-active[data-theme="'+theme+'"]');
      const view=body.locator('#instruments #panel.'+direction+'[data-theme="'+scene+'"][data-live="true"]');
      await view.waitFor();
      await view.locator('[data-k="time"]').filter({hasText:/^\d{2}:\d{2}$/}).waitFor();
      await view.locator('[data-k="gpuLoad"][data-available="true"]').filter({hasText:'94'}).waitFor();
      assert.equal(await body.getAttribute('data-focus'),scene===theme?null:scene);
      assert.equal(await body.evaluate(body=>['panel','focus'].every(id=>
        !body.ownerDocument.getElementById(id).getClientRects().length)),true);
      checks+=5;
    }
    await visible('glass');
    selected='studio';await visible('studio');
    await page.screenshot({path:path.join(out,'follow-phone-portrait.png')});
    for(const theme of themes) {
      await page.goto(base+'/preview?theme='+theme);
      await panel.locator(`body[data-theme="${theme}"]`).waitFor();
      await panel.locator('#freshness').filter({hasText:'LIVE'}).waitFor({state:'attached'});checks+=2;
      assert.equal(await panel.locator('body').getAttribute('data-theme'),theme);checks++;
      for(const orientation of ['portrait','landscape']) {
        await page.locator('#'+orientation).click();
        const size=await page.locator('#panel-frame').boundingBox();
        assert(Math.abs(size.width/size.height-(orientation==='portrait'?1200/2608:2608/1200))<.01);checks++;
        await visible(theme,orientation==='portrait'?'tall':'wide');
      }
    }
    await page.goto(base+'/preview?theme=editorial');
    await visible('editorial');
    selected='ambient';
    // The browser's next real data response cannot overwrite an unsaved draft.
    await page.waitForResponse(r=>r.url().endsWith('/api/preview'));
    assert.equal(await panel.locator('body').getAttribute('data-theme'),'editorial');checks++;
    await page.locator('#follow').click();
    await visible('ambient');
    await page.locator('#landscape').click();
    await visible('ambient','wide');
    await page.screenshot({path:path.join(out,'follow-phone-landscape.png')});
    const screen=panel.locator('#instruments #screen');
    async function camera(side) {
      const circle=await page.locator('#device').evaluate((el,side)=>{
        const style=getComputedStyle(el,'::after');
        const w=parseFloat(style.width),h=parseFloat(style.height);
        const inset=side==='top'?parseFloat(style.top):parseFloat(style[side])+w/2;
        return {w,h,inset,short:Math.min(el.clientWidth,el.clientHeight)};
      },side);
      assert(Math.abs(circle.w-circle.h)<1);
      assert(Math.abs(circle.w-circle.short*72/1200)<1);
      assert(Math.abs(circle.inset-circle.short*81.023/1200)<1);checks+=3;
    }
    for (const side of ['left','right']) {
      await page.selectOption('#edges',side);
      await page.locator('#device[data-camera="'+side+'"]').waitFor();
      await camera(side);
      const [left,right,radius]=await screen.evaluate(n=>['hole-left','hole-right','radius-tr']
        .map(key=>parseFloat(n.style.getPropertyValue('--'+key))));
      assert.equal(left>50,side==='left');assert.equal(right>50,side==='right');
      const logicalHeight=await screen.evaluate(n=>parseFloat(n.style.height));
      assert(Math.abs(radius-174*logicalHeight/1200)<.1);checks+=3;
    }
    await page.click('#portrait');await visible('ambient');
    assert.equal(await page.locator('#device').getAttribute('data-camera'),'top');
    await camera('top');
    assert.equal(await screen.getAttribute('data-top-cutout'),'');checks+=2;
    await page.click('#landscape');await visible('ambient','wide');
    assert.equal(await screen.getAttribute('data-edges'),'');checks++;
    await page.selectOption('#edges','');
    assert.equal(await screen.getAttribute('data-edges'),null);checks++;
    for(const mode of ['clock','game']) {
      await page.locator('#layout').selectOption(mode);
      await visible('ambient','wide',mode);
      await page.locator('#portrait').click();
      await visible('ambient');
      await page.locator('#landscape').click();
      await visible('ambient','wide',mode);
      assert.equal(await panel.locator('body').getAttribute('data-theme'),'ambient');checks++;
    }
    await page.locator('#layout').selectOption('full');
    await visible('ambient','wide');
    await page.goto(base+'/preview?theme=constructor');
    await visible('ambient');
    await page.setViewportSize({width:540,height:680});
    assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth),false);checks++;
    const pack={id:'test-slate',name:'测试主题',landscape:true,version:'first',assets:[]};
    packCatalog=[pack];
    await page.goto(base+'/preview?theme=test-slate&orientation=landscape');
    await panel.locator('body.landscape[data-theme="test-slate"]').waitFor();
    assert.match(await page.locator('#mode').textContent(),/测试主题/);checks+=2;
    const livePanel=page.frames().find(frame=>frame.url().includes('#theme=test-slate'));
    const cssVersion=v=>livePanel.waitForFunction(expected=>getComputedStyle(document.body).getPropertyValue('--test-version').trim()===expected,v);
    await cssVersion('first');checks++;
    await page.selectOption('#edges','right');
    assert(await panel.locator('body > #panel[data-edges]').evaluate(el=>{
      const bounds=el.getBoundingClientRect();
      return Math.abs(bounds.width-innerWidth)<1 && Math.abs(bounds.height-innerHeight)<1 &&
        parseFloat(el.style.getPropertyValue('--hole-right'))>120;
    }));checks++;
    await panel.locator('body:not(.deck-active) #clock').waitFor();
    assert.equal(await panel.locator('#instruments').isVisible(),false);checks+=2;
    packCatalog=[{...pack,version:'second'}];
    await cssVersion('second');checks++;
    packCatalog=[];
    await visible('classic','wide');
    assert.equal(await panel.locator('link[href*="theme-packs"]').count(),0);checks++;
    // Older WebViews still use the light DOM in both full and focus modes.
    await page.addInitScript(()=>{ CSS.supports=()=>false; });
    await page.goto(base+'/preview?theme=classic');
    await panel.locator('body:not(.deck-active)[data-theme="classic"] #clock').waitFor();
    await panel.locator('#freshness').filter({hasText:'LIVE'}).waitFor();checks+=2;
    for(const mode of ['clock','game']) {
      await page.locator('#layout').selectOption(mode);
      await panel.locator('body[data-focus="'+mode+'"] #focus[data-live="true"]').waitFor();checks++;
      await page.locator('#portrait').click();
      await panel.locator('#clock').waitFor();checks++;
    }
    await page.goto(base+'/preview?theme=cobalt&orientation=landscape');
    await panel.locator('body.dashboard.landscape:not(.deck-active)[data-theme="cobalt"] #clock').waitFor();
    await panel.locator('[data-key="gpuLoad"]').filter({hasText:'94'}).waitFor();
    assert.equal(await panel.locator('[data-key]').evaluateAll(nodes=>nodes.filter(node=>{
      const box=node.getBoundingClientRect();
      return box.width>0 && box.height>0 && box.left>=0 && box.top>=0 &&
        box.right<=innerWidth+1 && box.bottom<=innerHeight+1;
    }).length),19);checks+=3;
    assert.deepEqual(errors,[]);checks++;
    fs.writeFileSync(path.join(out,'preview-checks.txt'),`PASS ${checks} browser preview and shared-theme checks.\n`);
    console.log(`PASS ${checks} browser preview and shared-theme checks`);
  } finally {await browser.close();server.close();}
})().catch(error=>{console.error(error);server.close();process.exitCode=1;});
