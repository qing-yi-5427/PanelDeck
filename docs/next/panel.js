// The offline gallery is the only place with simulated readings. Never shipped in themes/.
(() => {
  const screen=document.getElementById('screen'),root=document.getElementById('panel');
  const view=Deck.create(screen,root);
  let geometry=null;
  const decimals = new Set(['cpuPower','gpuPower','gameFrameTime','ramUsed','vramUsed','netDownload','netUpload']);
  const hash=location.hash.slice(1).split('&');
  let name=hash[0]||'classic', wide, paused=hash.includes('still'), offline=hash.includes('offline');
  // Mirror the hardware bridge's per-sensor availability without treating a real 0 as missing.
  let missing=new Set(hash.filter(item=>item.startsWith('missing=')).flatMap(item=>item.slice(8).split(',')));
  let fiveHour=hash.includes('dual'),notice=hash.includes('notice');
  let stamp=paused ? 0 : Math.floor(Date.now()/1000);

  // Anchor the sample once so crossing an hour never restarts the countdown.
  const exampleTarget=new Date();
  exampleTarget.setHours(exampleTarget.getHours()+3,30,0,0);
  function render() {
    if(!Deck.has(name))return;
    const d=stamp?new Date(stamp*1000):new Date(2026,11,12,21,48,36);
    const levels={},display={cpu:'i9-14900K',gpu:'RTX 5090 D',battery:86,
      downUnit:'MB/s',upUnit:'MB/s',status:offline?'已断开':'已连接'};
    for(const [key,value] of Object.entries(readings.companion(stamp,fiveHour))) {
      if(!offline&&!missing.has(key))display[key]=value;
    }
    if(notice&&!offline) {
      display.codexGlobalTarget=(stamp?exampleTarget:new Date(2026,11,13,0,30)).getTime()/1000;
      display.codexGlobalWindowEnd=display.codexGlobalTarget+3600;
    }
    for (const [k,n] of Object.entries(readings(stamp))) {
      const available=!offline&&!missing.has(k)&&Number.isFinite(n);
      display[k]=available?n.toFixed(decimals.has(k)?1:0):'—';
      levels[k]=available?Number(display[k]):0;
    }
    const history=offline?[]:Array.from({length:49},(_,i)=>{
      const point={...readings(stamp-48+i)};
      for(const k of missing)delete point[k];
      return point;
    });
    document.body.classList.toggle('paused',paused);
    document.body.classList.toggle('offline',offline);
    view.layout(name,innerWidth||1,innerHeight||1,0,0,geometry);
    view.clock(d);
    view.update({display,levels,history,paused,offline});
  }
  document.addEventListener('DOMContentLoaded',render);
  addEventListener('resize',render);
  addEventListener('hashchange',()=>{
    const parts=location.hash.slice(1).split('&');
    if(Deck.has(parts[0])) name=parts[0];
    fiveHour=parts.includes('dual');notice=parts.includes('notice');
    paused=parts.includes('still'); offline=parts.includes('offline');
    missing=new Set(parts.filter(item=>item.startsWith('missing=')).flatMap(item=>item.slice(8).split(',')));
    stamp=paused?0:Math.floor(Date.now()/1000);
    render();
  });
  addEventListener('message',e=>{
    if(e.source!==parent || e.data?.type!=='deck-preview' || !Deck.has(e.data.name))return;
    name=e.data.name;
    geometry=Deck.k90Geometry(e.data.camera);
    fiveHour=e.data.fiveHour===true;notice=e.data.notice===true;
    paused=!!e.data.paused; offline=!!e.data.offline;
    missing=new Set(Array.isArray(e.data.missing)?e.data.missing:[]);
    stamp=paused && Number.isSafeInteger(e.data.stamp) ? e.data.stamp : Math.floor(Date.now()/1000);
    render();
  });
  function tick() {
    if (!paused && !document.hidden) {
      stamp=Math.floor(Date.now()/1000);
      render();
    }
    // Both orientations sample on the same second boundary.
    setTimeout(tick,1008-Date.now()%1000);
  }
  tick();
})();
