// Keep downloaded CSS in its documented document. The built-in renderer consumes the
// same formatted readings, network units and availability decisions in a separate scope.
(() => {
  if(!window.Deck||!window.CSS?.supports('container-type:size')||
     !CSS.supports('selector(&)')||!CSS.supports('selector(:has(*))')||
     !CSS.supports('color','color-mix(in srgb, black 40%, white)'))return;
  const el=id=>document.getElementById(id);
  const host=el('instruments');
  if(!host?.attachShadow)return;
  const shadow=host.attachShadow({mode:'open'});
  const fragment=el('instrument-view').content.cloneNode(true);
  let broken=false,active=false;
  for(const sheet of fragment.querySelectorAll('link')) {
    sheet.addEventListener('error',()=>{
      broken=true;active=false;document.body.classList.remove('deck-active');
    });
  }
  shadow.append(fragment);
  const screen=shadow.getElementById('screen');
  const root=shadow.getElementById('panel');
  const view=Deck.create(screen,root);
  const metrics=[...el('panel').querySelectorAll('[data-key]')];
  const history=[];
  let version=0,timestamp=null,paused=false,battery='—',charging=false,companion=null;
  function record(data){
    // Battery and quota updates can arrive between hardware samples.
    companion=data.companion;
    // Keepalives carry the same timestamp, even on a very slow sampling interval.
    if(data.timestamp>0&&data.timestamp===timestamp)return;
    if(timestamp>0&&data.timestamp>0&&data.timestamp<timestamp)history.length=0;
    timestamp=data.timestamp;
    const point={};
    for(const n of metrics){
      const k=n.dataset.key;
      if(n.dataset.available==='true')point[k]=data.metrics[k].value;
    }
    history.push(point);
    if(history.length>49)history.shift();
    version++;
  }
  function reset(){
    if(history.length)version++;
    history.length=0;timestamp=null;companion=null;
  }
  function sync(){
    if(!active)return;
    const freshness=el('freshness').textContent;
    const offline=freshness!=='LIVE';
    const status=!offline?'已连接':el('status').classList.contains('offline')?'已断开':
      freshness==='等待新采样'?'已过期':'待采样';
    const display={...companion,cpu:el('cpu-name').textContent,gpu:el('gpu-name').textContent,status,battery,
      upUnit:el('upload-unit').textContent,downUnit:el('download-unit').textContent};
    const levels={},sources={status:el('status').textContent+' · '+el('reason').textContent};
    for(const n of metrics){
      const key=n.dataset.key;
      const present=!offline&&n.dataset.available==='true';
      display[key]=present?n.textContent:'—';
      levels[key]=present?Number(n.textContent):0;
      sources[key]=n.title;
    }
    sources.gameFps=el('fps-source').textContent;
    if(el('fps-low-window').textContent==='统计中'){
      sources.gameFpsLow='1% Low 统计中';
      display.lowUnit='统计中';
    }
    view.update({display,levels,history,sources,version,offline,paused,charging});
  }
  window.Instruments={
    record,reset,sync,
    fit(id,width,height,x,y,display){
      const enabled=!broken&&Deck.has(id);
      const entering=enabled&&!active;
      if(enabled!==active){
        active=enabled;
        document.body.classList.toggle('deck-active',active);
      }
      if(!active)return;
      const changed=view.layout(id,width,height,x,y,display);
      if(changed||entering){view.clock(new Date());sync()}
    },
    clock(d){if(active)view.clock(d)},
    pause(value){paused=value;screen.classList.toggle('paused',value)},
    phone(level,plugged){
      battery=Number.isFinite(level)&&level>=0?Math.min(100,Math.round(level)):'—';
      charging=!!plugged;sync();
    }
  };
})();
