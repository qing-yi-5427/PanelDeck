(() => {
  const themes=previewThemes;
  const fullList=themes.map((_,i)=>i);
  const gameNames=[...new Set(themes.filter(t=>t[5]).map(t=>t[1]))];
  const gameList=gameNames.flatMap(game=>fullList.filter(i=>themes[i][1]===game));
  const icons={
    both:'M2 3h7v18H2z M12 8h10v8H12z',
    wide:'M2 6h20v12H2z',
    tall:'M6 2h12v20H6z',
    chevron:'m6 9 6 6 6-6',
    pause:'M7 5h2v14H7z M15 5h2v14h-2z',
    play:'M7 4v16l13-8z',
    left:'m15 5-7 7 7 7',
    right:'m9 5 7 7-7 7',
    expand:'M4 9V4h5m6 0h5v5m0 6v5h-5M9 20H4v-5',
    close:'M5 5l14 14M5 19 19 5',
    menu:'M3 6h18M3 12h18M3 18h18'
  };
  const $=id=>document.getElementById(id);
  const find=sel=>document.querySelector(sel);
  const all=sel=>[...document.querySelectorAll(sel)];
  function icon(name) {
    const size=['both','wide','tall','chevron'].includes(name)?16:19;
    const fill=['play','pause'].includes(name)?'currentColor':'none';
    return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" aria-hidden="true"><path d="${icons[name]}" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="1.8" fill="${fill}"/></svg>`;
  }
  all('[data-icon]').forEach(el=>el.innerHTML=icon(el.dataset.icon));
  const body=document.body;
  const route=location.hash.slice(1).split('&');
  let idx=themes.findIndex(([key])=>key===route[0]);
  if (idx<0) idx=themes.findIndex(t=>t[0]==='studio');
  body.style.setProperty('--tiles',themes.length);
  const groupFor=(index,flags)=>gameList.includes(index)&&!flags.includes('all')?'games':'all';
  let group=groupFor(idx,route);
  let layout='full',view='both',immersive='',paused=route.includes('still'),stamp=0;
  const activeList=()=>group==='games'?gameList:fullList;
  const sampleFrom=flags=>flags.includes('offline')?'offline':flags.includes('partial')?'partial':flags.includes('dual')?'dual':flags.includes('notice')?'notice':'normal';
  let compact;
  const portrait=find('#portrait iframe'),landscape=find('#landscape iframe');
  const options=(name,val)=>all('button[data-'+name+']').forEach(el=>el.setAttribute('aria-pressed',el.dataset[name]===val));
  function send(target) {
    const name=target===landscape&&layout!=='full'?layout:themes[idx][0];
    const offline=$('link').value==='offline';
    const missing=$('link').value==='partial'?['gpuTemp','vramLoad']:[];
    const camera=target===landscape?body.dataset.camera:body.dataset.camera?'top':'';
    target.contentWindow.postMessage({type:'deck-preview',name,paused,stamp,offline,missing,camera,notice:$('link').value==='notice',fiveHour:$('link').value==='dual'},'*');
  }
  function updateScreens() {
    send(portrait);send(landscape);
  }
  function ensureVisible(){
    find('[aria-current=true]').scrollIntoView({block:'nearest'});
  }
  function shareState() {
    const flags=[themes[idx][0]];
    if(group==='all'&&gameList.includes(idx))flags.push('all');
    if(paused)flags.push('still');
    if($('link').value!=='normal')flags.push($('link').value);
    const hash='#'+flags.join('&');
    if (hash!==location.hash)history.replaceState(null,'',hash);
  }
  function step(delta) {
    const list=activeList();
    switchTheme(list[(list.indexOf(idx)+delta+list.length)%list.length]);
  }
  function switchTheme(i) {
    idx=i;
    const list=activeList();
    const [,origin,title,tint,glow,detail]=themes[idx];
    body.style.setProperty('--accent',tint);
    body.style.setProperty('--glow',glow);
    $('number').textContent=String(list.indexOf(idx)+1).padStart(2,'0')+' / '+String(list.length).padStart(2,'0');
    $('origin').textContent=detail?origin+' · '+detail:origin;
    $('name').textContent=$('menu').querySelector('span').textContent=title;
    document.title=(detail?origin+' · ':'')+title+' · 曜屏主题预览';
    all('#choices button').forEach(el=>el.setAttribute('aria-current',Number(el.dataset.index)===idx));
    // A deliberate theme choice always reveals its full landscape design.
    if(layout!=='full')setLayout('full');
    updateScreens();
    shareState();
    if (!compact||body.classList.contains('open')) ensureVisible();
  }
  function setLayout(key) {
    layout=key;
    options('layout',layout);
    send(landscape);
  }
  function drawer(open) {
    body.classList.toggle('open',open);
    $('menu').setAttribute('aria-expanded',String(open));
    if(open){ensureVisible();$('close').focus()}
  }
  function fit() {
    const next=innerWidth<=930 || innerHeight<=550;
    if(compact!==next) {
      compact=next;
      body.classList.toggle('compact',compact);
      drawer(false);
      if(compact) {
        $('menu').after(find('.arrows'));
        find('.tools').before(find('.layouts'));
      }else{
        find('.caption').append(find('.arrows'));
        $('canvas').append(find('.layouts'));
      }
    }
    const orientation=innerWidth>innerHeight?'wide':'tall';
    const current=compact?orientation:immersive||view;
    body.dataset.view=current;
    const preset=$('ratio').value;
    const camera=!compact&&preset.startsWith('k90-')?preset.slice(4):'';
    if(body.dataset.camera!==camera){
      body.dataset.camera=camera;
      updateScreens();
    }
    const ratio=preset.startsWith('k90-')?2608/1200:Number(preset)/9;
    const w=$('stage').clientWidth,h=$('stage').clientHeight;
    let gap=Math.min(88,Math.max(35,w*.056));
    let size;
    if (immersive) {
      const scale=current==='tall'?1/ratio:ratio;
      body.style.setProperty('--iw',Math.min(innerWidth,innerHeight*scale)+'px');
      body.style.setProperty('--ih',Math.min(innerHeight,innerWidth/scale)+'px');
      return;
    }
    if(compact)return;
    if (current==='both')size=Math.min((w-gap-92)/(ratio+1),(h-74)/ratio);
    if (current==='wide')size=Math.min((w-100)/ratio,h-191);
    if (current==='tall')size=Math.min((h-70)/ratio,w*.47);
    body.style.setProperty('--gap',Math.floor(gap)+'px');
    body.style.setProperty('--short',Math.floor(size)+'px');
    body.style.setProperty('--long',Math.floor(size*ratio)+'px');
    options('view',view);
  }
  function enlarge(side) {
    if (immersive) {
      immersive='';
      body.classList.remove('immersive');
      if(document.fullscreenElement)document.exitFullscreen().catch(()=>{});
    } else {
      immersive=side||(view!=='both'?view:'wide');
      drawer(false);
      body.classList.add('immersive');
      if(document.fullscreenEnabled)document.documentElement.requestFullscreen().catch(()=>{});
    }
    fit();
  }
  function playback(){
    $('play').setAttribute('aria-pressed',String(paused));
    $('play').innerHTML=icon(paused?'play':'pause');
    $('play').title=(paused?'继续':'暂停')+'动效和读数 (空格)';
    $('play').setAttribute('aria-label',$('play').title);
    updateScreens();
  }

  $('games-count').textContent=gameList.length;
  $('all-count').textContent=themes.length;
  function populate() {
    const nav=$('choices');
    nav.replaceChildren();
    nav.dataset.scope=group;
    options('scope',group);
    let section='';
    for (const i of activeList()) {
      const [id,origin,title,,,detail]=themes[i];
      if(group==='games'&&origin!==section) {
        const heading=document.createElement('h2');
        heading.textContent=section=origin;
        nav.append(heading);
      }
      const btn=document.createElement('button');
      const hint=group==='games'?'<small>'+detail+'</small>':'';
      const name=origin==='macOS'||origin==='Flutter'?origin+' · '+title:title;
      btn.innerHTML='<i class="tile" style="--idx:'+i+'"></i><span>'+name+hint+'</span>';
      btn.title=[origin,title,detail].filter(Boolean).join(' · ');
      btn.setAttribute('aria-label',btn.title);
      btn.dataset.index=i;btn.dataset.theme=id;
      btn.onclick=()=>{switchTheme(i);drawer(false)};
      nav.append(btn);
    }
  }
  all('button[data-scope]').forEach(btn=>btn.onclick=()=>{
    if (group===btn.dataset.scope)return;
    group=btn.dataset.scope;
    populate();
    switchTheme(activeList().includes(idx)?idx:activeList()[0]);
  });
  $('menu').onclick=()=>drawer(true);
  $('close').onclick=$('veil').onclick=()=>{drawer(false);$('menu').focus()};
  $('next').onclick=()=>step(1);
  $('prev').onclick=()=>step(-1);
  $('ratio').onchange=fit;
  $('expand').onclick=()=>enlarge();
  $('play').onclick=()=>{paused=!paused;stamp=Math.floor(Date.now()/1000);playback();shareState()};
  function setSample(key) {
    $('link').value=body.dataset.sample=key;
    find('.sample').title=key==='notice'?'模拟有明确时间的全局重置预告':key==='partial'?'模拟无 5h 窗口、GPU 温度与显存占用率缺失':key==='offline'?'模拟电脑断开连接':key==='dual'?'模拟同时提供周额度与 5 小时额度':'模拟仅提供周额度';
  }
  $('link').onchange=()=>{setSample($('link').value);shareState();updateScreens()};
  all('button[data-view]').forEach(el=>el.onclick=()=>{view=el.dataset.view;fit()});
  all('button[data-layout]').forEach(el=>el.onclick=()=>setLayout(el.dataset.layout));
  for (const [frame,side] of [[portrait,'tall'],[landscape,'wide']]) {
    frame.addEventListener('load',()=>send(frame));
    if (window.bundledPanel) frame.srcdoc=window.bundledPanel;
    else frame.src='panel.html#'+themes[idx][0]+(paused?'&still':'');
    const overlay=frame.nextElementSibling;
    let start=null,swiped=false;
    overlay.onpointerdown=e=>{
      if(!e.isPrimary){start=null;return}
      start=e.clientX;swiped=false;overlay.setPointerCapture(e.pointerId);
    };
    // A fast horizontal fling can consume the next toolbar tap in mobile Chromium.
    // Cancel only horizontal drags on the preview itself. Keep taps and pinch zoom native.
    overlay.addEventListener('touchmove',e=>{
      if(start!==null&&e.cancelable&&e.touches.length===1&&Math.abs(e.touches[0].clientX-start)>6)e.preventDefault();
    },{passive:false});
    overlay.onpointercancel=()=>{start=null};
    overlay.onpointerup=e=>{
      if(start===null||!e.isPrimary)return;
      const distance=e.clientX-start;
      start=null;
      swiped=Math.abs(distance)>40;
      if(swiped)step(distance>0?-1:1);
    };
    overlay.onclick=e=>{if(!swiped||e.detail===0)enlarge(side);swiped=false};
  }
  addEventListener('keydown',e=>{
    if(e.altKey||e.ctrlKey||e.metaKey||e.target.tagName==='SELECT')return;
    if(e.key==='Escape') {
      if(immersive)enlarge();
      else if(body.classList.contains('open'))$('close').click();
      return;
    }
    if(e.key==='ArrowRight'||e.key==='ArrowLeft'){
      step(e.key==='ArrowRight'?1:-1);
    }else if(e.key.toLowerCase()==='f'){
      enlarge();
    }else if(e.code==='Space' && !body.classList.contains('open')){
      if(!e.repeat)$('play').click();
    }else return;
    e.preventDefault();
  });
  addEventListener('fullscreenchange',()=>{
    if(!document.fullscreenElement && immersive)enlarge();
    else fit();
  });
  addEventListener('resize',fit);
  addEventListener('hashchange',()=>{
    const [key,...flags]=location.hash.slice(1).split('&');
    const i=themes.findIndex(t=>t[0]===key);
    if (i<0)return;
    paused=flags.includes('still');stamp=0;
    group=groupFor(i,flags);setSample(sampleFrom(flags));
    populate();switchTheme(i);playback();
  });
  setSample(sampleFrom(route));populate();fit();switchTheme(idx);playback();
})();
