// Shared markup and display logic. Callers provide all measurements and timestamps.
(() => {
  const themes = new Map();
  // Logical portrait / landscape heights. Reducing a strip gives the main
  // instruments extra room, and keeps the full screen uniformly scaled.
  const statusHeights={
    classic:[180,100],telemetry:[166,96],zzz:[188,108],interknot:[188,106],
    material:[188,104],winui:[174,96],flutter:[184,104],glass:[180,104],
    petal:[192,108],opal:[186,104],genshin:[192,108],teyvat:[178,100],
    starrail:[184,104],express:[190,108],studio:[185,105],cobalt:[172,98],
    editorial:[171,98],ambient:[174,102],clock:[174,94],game:[166,96]
  };
  function statusHeight(id,wide) {
    return (statusHeights[id]||[212,116])[wide?1:0];
  }
  const glyphs = {
    keyboard: '<rect x="1" y="5" width="22" height="14" rx="3"/><path d="M5 9h.2m3.4 0h.2m3.4 0h.2m3.4 0h.2m3.4 0h.2M5 12h.2m3.4 0h.2m3.4 0h.2m3.4 0h.2m3.4 0h.2M8 15h8"/>',
    mouse: '<rect x="5" y="1.5" width="14" height="21" rx="7"/><path d="M12 5v4"/>',
    cpu: '<rect x="5" y="5" width="14" height="14" rx="3"/><path d="M9 2v3m6-3v3m-6 14v3m6-3v3M2 9h3m-3 6h3m14-6h3m-3 6h3M9 9h6v6H9z"/>',
    gpu: '<path d="M2 3v18M2 6h18a2 2 0 0 1 2 2v8a1 1 0 0 1-1 1H2m4 0v2h9v-2"/><circle cx="8" cy="11.5" r="3"/><circle cx="16.5" cy="11.5" r="3"/>',
    temp: '<path d="M9 13V5a3 3 0 0 1 6 0v8a5 5 0 1 1-6 0M12 9v8m6-11h2m-2 4h1"/><circle cx="12" cy="17" r="1.3"/>',
    fan: '<circle cx="12" cy="12" r="2.2"/>' + [0,90,180,270].map(a =>
      `<path transform="rotate(${a} 12 12)" d="M11 10C9 7 10 2 14 2c3 0 5 2 5 4-4 .1-5 1-6 4Z"/>`).join(''),
    bolt: '<path d="M14 2 4 14h7l-1 8 10-12h-7Z"/>',
    clock: '<circle cx="12" cy="12" r="9.5"/><path d="M12 6v6l4 2"/>',
    ram: '<rect x="2" y="6" width="20" height="11" rx="2"/><path d="M6 10v3m4-3v3m4-3v3m4-3v3M5 17v2m4-2v2m6-2v2m4-2v2"/>',
    up: '<path d="M12 20V4m-7 7 7-7 7 7"/>',
    down: '<path d="M12 4v16m-7-7 7 7 7-7"/>',
    wifi: '<path d="M2 8Q12 0 22 8M5.5 12q6.5-5 13 0m-10 4q3.5-3 7 0"/><circle cx="12" cy="19.5" r=".8" fill="currentColor"/>',
    battery: '<rect x="1" y="7" width="19" height="10" rx="2.5"/><path d="M23 11v2"/><path fill="currentColor" d="M4 10h11v4H4z"/>',
    gauge: '<path d="M3 18a10 10 0 1 1 18 0H3Z M12 14l5-6"/><circle cx="12" cy="14" r="1.5"/>',
    activity: '<path d="M1 12h5l3-9 5 18 3-9h6"/>'
  };
  const icon = (name, size=18) => `<svg class="icon" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${glyphs[name]}</svg>`;
  const v = k => `<span data-k="${k}"></span>`;
  const bar = k => `<span class="meter" style="--level:calc(var(--${k}) * 1%)"><i></i></span>`;
  const device=(key,label)=>`<div aria-label="${label}电量"><span>${icon(key,24)}${label}</span>${v(key+'Battery')}</div>`;
  const quota=(period,label)=>`<div class="deck-quota ${period==='FiveHour'?'deck-five':'deck-week'}">
    <span>${label}</span>${v('codex'+period+'Remaining')}${bar('codex'+period+'Remaining')}
    ${v('codex'+period+'Reset')}
  </div>`;
  const status=`<div class="deck-status" aria-label="外设电量与 Codex">
    <div class="deck-devices">${device('keyboard','键盘')}${device('mouse','鼠标')}</div>
    <div class="deck-usage"><div class="deck-title">Codex 剩余<span>个人重置</span></div>
      ${quota('Weekly','本周')}${quota('FiveHour','5h')}</div>
    <div class="deck-forecast">
      <div class="deck-outlook">
        <div class="deck-title"><div>上次全局重置<span class="deck-age"></span></div><span>重置概率</span></div>
        <div class="deck-probability">${v('codexLastGlobalReset')} 24h ${v('codexForecast24h')} 48h ${v('codexForecast48h')}</div>
      </div>
      <div class="deck-announcement" hidden>
        <div class="deck-title"><div class="deck-event"></div><span class="deck-progress"></span></div>
        <div class="deck-target"><time></time><span class="deck-countdown"></span></div>
      </div>
    </div>
  </div>`;
  const statusKeys=['keyboardBattery','mouseBattery','codexWeeklyUsed','codexFiveHourUsed','codexWeeklyReset','codexFiveHourReset','codexLastGlobalReset','codexForecast24h','codexForecast48h'];
  function statusValues(display,offline) {
    const values={};
    if(offline)return values;
    const number=key=>{
      const raw=display[key];
      return typeof raw==='string'&&raw.trim()?Number(raw):raw;
    };
    for(const key of statusKeys) {
      const n=number(key);
      if(!Number.isFinite(n)||n<0)continue;
      if(key.endsWith('Reset')) {
        const d=new Date(n*1000);
        if(n>0&&Number.isFinite(d.getTime()))values[key]=localTime(d);
      } else if(n<=100) {
        // The PC sends usage. Only quota windows are inverted, before rounding.
        if(key.endsWith('Used'))values[key.slice(0,-4)+'Remaining']=Math.round(100-n);
        else values[key]=Math.round(n);
      }
    }
    return values;
  }
  const localTime=d=>pad(d.getMonth()+1)+'/'+pad(d.getDate())+' '+dateParts(d).time;
  // Both renderers already tick once a second. Time can cross the end of a
  // window between PC updates, even with an unchanged hardware timestamp.
  function forecastClock(root) {
    const find=selector=>root.querySelector(selector);
    const outlook=find('.deck-outlook'),notice=find('.deck-announcement'),age=find('.deck-age');
    const label=find('.deck-event'),progress=find('.deck-progress'),time=find('.deck-target time'),count=find('.deck-countdown');
    const put=(node,value)=>{if(node.textContent!==value)node.textContent=value};
    let last,target,end,deadline;
    function tick(date) {
      const now=Math.floor(date.getTime()/1000);
      const active=Number.isSafeInteger(target)&&Number.isSafeInteger(end)&&target>0&&
        target<=end&&end<=253402300799&&end>now&&(!deadline||target===end);
      if(notice.hidden===active)notice.hidden=!active;
      if(outlook.hidden!==active)outlook.hidden=active;
      if(!active) {
        let elapsed='';
        if(Number.isSafeInteger(last)&&last>0&&last<=now) {
          const minutes=Math.floor((now-last)/60),hours=Math.floor(minutes/60),days=Math.floor(hours/24);
          const duration=days?days+'天'+(hours%24?hours%24+'小时':''):hours?hours+'小时':minutes+'分钟';
          elapsed=minutes?' · 已过'+duration:' · 刚刚';
        }
        put(age,elapsed);
        return;
      }
      const left=target-now;
      put(label,deadline?'全局重置截止':'预计全局重置');
      put(time,localTime(new Date(target*1000)));
      put(progress,left>0?'倒计时':'公告窗口内');
      put(count,left<=0?'待确认':(left>=86400?Math.floor(left/86400)+'天 ':'')+
        pad(Math.floor(left/3600)%24)+':'+pad(Math.floor(left/60)%60)+':'+pad(left%60));
    }
    return {tick, update(reading,date) {
      last=reading?.codexLastGlobalReset;
      target=reading?.codexGlobalTarget;
      end=reading?.codexGlobalWindowEnd;
      deadline=reading?.codexGlobalDeadline===true;
      tick(date);
    }};
  }
  let uid = 0;
  function line(k, kind='area') {
    const id = 'history-' + uid++;
    const area = kind === 'area' ? `<defs><linearGradient id="${id}" x2="0" y2="1"><stop stop-color="currentColor" stop-opacity=".34"/><stop offset="1" stop-color="currentColor" stop-opacity="0"/></linearGradient></defs><path class="wash" fill="url(#${id})"/>` : '';
    const stroke = kind === 'bars' ? 'fill="currentColor"' : 'stroke="currentColor" stroke-width="2" fill="none" stroke-linecap="round" stroke-linejoin="round"';
    return `<svg class="spark" viewBox="0 0 240 60" preserveAspectRatio="none" aria-hidden="true" data-line="${k}" data-kind="${kind}">${area}<path class="trace" ${stroke}/></svg>`;
  }

  // A gap means the sensor did not report a value. Never connect it to an older sample.
  function drawChart(svg,history) {
    const key=svg.dataset.line, kind=svg.dataset.kind;
    const values=[];
    for(let i=history.length-1;i>=0&&values.length<49;i--){
      const n=history[i][key];
      if(!Number.isFinite(n))break;
      values.unshift(n);
    }
    svg.style.visibility=values.length<2?'hidden':'';
    const trace=svg.querySelector('.trace'),wash=svg.querySelector('.wash');
    if(values.length<2) {
      trace.removeAttribute('d');wash?.removeAttribute('d');return;
    }
    const lo=Math.min(...values), range=Math.max(...values)-lo;
    const y=i=>range===0?31:Math.round(53-47*(values[i]-lo)/range);
    const left=(49-values.length)*5;
    if(kind==='bars'){
      trace.setAttribute('d',values.slice(1).map((_,i)=>`M${left+5*i+.8} 60V${y(i+1)}h3.4V60Z`).join(''));
    } else {
      let path='M'+left+' '+y(0);
      for(let i=1;i<values.length;i++) {
        const x=left+i*5;
        path+=` C${x-2} ${y(i-1)},${x-3} ${y(i)},${x} ${y(i)}`;
      }
      trace.setAttribute('d',path);
      if(wash)wash.setAttribute('d',path+' V60H'+left+'Z');
    }
  }
  const pad=n=>String(n).padStart(2,'0');
  function dateParts(d){
    return {time:pad(d.getHours())+':'+pad(d.getMinutes()),sec:pad(d.getSeconds()),
      day:pad(d.getMonth()+1)+'.'+pad(d.getDate()),weekday:'周'+'日一二三四五六'[d.getDay()],
      date:(d.getMonth()+1)+'月'+d.getDate()+'日'};
  }
  function shortModel(value) {
    return value.replace(/®|™|\((?:R|TM)\)/gi,'').replace(/\s+/g,' ').trim()
      .replace(/^(?:\d+(?:st|nd|rd|th) Gen )?Intel (?:Core )?/i,'').replace(/^(?:AMD |NVIDIA |Apple )/i,'')
      .replace(/^(?:GeForce |Radeon )/i,'').replace(/(?: \d+-Core)? (?:Processor|CPU|Graphics)(?: @ .*| with .*|$)/i,'')
      .replace(/^Ryzen \d /i,'Ryzen ').replace(/^(?:Ryzen )?Threadripper /i,'TR ')
      .replace(/ Founders Edition$/i,'').replace(/ -(?=\d)/g,'-');
  }
  // Android reports physical pixels in the WebView's coordinate space. The CSS
  // theme packs and the built-in instruments use different logical canvases.
  function fitEdges(node, display) {
    const w = parseFloat(node.style.width), h = parseFloat(node.style.height);
    const matched = display && Math.abs(w / h * display.height / display.width - 1) <= .02;
    let top = 0;
    if (matched && h > w && display.height > display.width) {
      for (const rect of display.cutouts || []) {
        if (!Array.isArray(rect) || rect.length !== 4 || !rect.every(Number.isFinite)) continue;
        const [x,y,end,bottom] = rect;
        if (end > x && x < display.width && end > 0 && bottom > y && bottom > 0 && bottom < display.height / 4)
          top = Math.max(top,bottom);
      }
    }
    if (top) {
      node.style.setProperty('--hole-top',top * h / display.height + 'px');
      node.dataset.topCutout = '';
    } else if (node.dataset?.topCutout !== undefined) delete node.dataset.topCutout;
    // Resize and WindowInsets callbacks can arrive in either order on rotation.
    if (!matched || w <= h || display.width <= display.height) {
      if (node.dataset?.edges !== undefined) delete node.dataset.edges;
      if (node.dataset?.camera !== undefined) delete node.dataset.camera;
      return;
    }
    const unit = h / 390, scale = h / display.height;
    const gap = 4 * unit, row = 10 * unit;
    const set = (key, value) => node.style.setProperty('--' + key, value + 'px');
    let shaped = false;
    for (const [i, corner] of ['tl','tr','br','bl'].entries()) {
      const r = Math.min(h / 2, Math.max(0, Number(display.corners?.[i]) || 0) * scale);
      // Intersect the first text line with a circle just inside the glass.
      const edge = r <= row ? Math.min(r, gap) :
        r - Math.sqrt((r - gap) ** 2 - (r - row) ** 2);
      set('radius-' + corner, r);
      set('edge-' + corner, edge);
      if (r) shaped = true;
    }
    let left = 0, right = 0;
    for (const box of display.cutouts || []) {
      if (!Array.isArray(box) || box.length !== 4 || !box.every(Number.isFinite)) continue;
      const [x, y, end, bottom] = box;
      if (end <= x || bottom <= y || bottom <= 0 || y >= display.height) continue;
      if (end > 0 && end < display.width / 4) left = Math.max(left, end);
      if (x < display.width && x > display.width * .75) right = Math.max(right, display.width - x);
    }
    set('hole-left', left ? left * w / display.width + gap : 0);
    set('hole-right', right ? right * w / display.width + gap : 0);
    if (left || right) node.dataset.camera = left && right ? 'both' : left ? 'left' : 'right';
    else delete node.dataset.camera;
    if (shaped || left || right) node.dataset.edges = '';
    else delete node.dataset.edges;
  }
  // Optional reference device for the desktop and offline previews only.
  // The phone always sends its own WindowInsets measurements.
  function k90Geometry(side) {
    if (side === 'top') return {width:1200,height:2608,corners:[174,174,174,174],cutouts:[[564,0,636,144]]};
    if (side !== 'left' && side !== 'right') return null;
    return {width:2608, height:1200, corners:[174,174,174,174],
      cutouts:[side === 'left' ? [0,564,144,636] : [2464,564,2608,636]]};
  }
  function create(screen,root) {
    let name,wide,nodes=[],clocks=[],charts=[],revision,dimensions='',lastDisplay,five,forecast,now=new Date();
    const put=(n,s)=>{if(n.textContent!==s)n.textContent=s};
    function clock(date){
      now=date;forecast?.tick(date);
      const parts=dateParts(date);
      for(const n of clocks)put(n,parts[n.dataset.k]);
      if(root.style.getPropertyValue('--sec')!==String(date.getSeconds()))root.style.setProperty('--sec',date.getSeconds());
    }
    function layout(id,w,h,x=0,y=0,display=null) {
      if(!themes.has(id))return false;
      const horizontal=w>h;
      const row=statusHeight(id,horizontal);
      const size=[w,h,x,y,row].join(',');
      if(size!==dimensions || display!==lastDisplay) {
        dimensions=size;
        // Reserve a row below each instrument canvas without scaling the axes
        // independently or squeezing the original 690 × 390 minimum layout.
        const zoom=Math.max(.001,Math.min(w/(horizontal?690:390),h/((horizontal?390:690)+row)));
        root.style.setProperty('--status-height',row+'px');
        root.style.setProperty('--status-size',Math.min(16,w/zoom/(horizontal?55:24))+'px');
        screen.style.width=w/zoom+'px';screen.style.height=h/zoom+'px';
        screen.style.transform=`translate(${x}px,${y}px) scale(${zoom})`;
        fitEdges(screen,display);
        lastDisplay=display;
      }
      if(wide===horizontal && name===id)return false;
      wide=horizontal;name=id;
      root.className=wide?'wide':'tall';root.dataset.theme=name;
      root.innerHTML=`<div class="deck-main ${name} ${root.className}">${themes.get(name)({wide,v,line,icon,bar})}</div>`+status;
      five=root.querySelector('.deck-five');
      forecast=forecastClock(root);
      const all=Array.from(root.querySelectorAll('[data-k]'));
      const parts=dateParts(new Date());
      clocks=all.filter(n=>n.dataset.k in parts);
      for(const n of clocks)n.dataset.available='true';
      nodes=all.filter(n=>!(n.dataset.k in parts));
      charts=Array.from(root.querySelectorAll('[data-line]'));
      revision=undefined;
      return true;
    }
    function update({display,levels,history=[],sources={},version=history,offline=false,paused=false,charging=false}){
      screen.classList.toggle('offline',offline);
      screen.classList.toggle('paused',paused);
      screen.classList.toggle('charging',charging);
      root.dataset.live=String(!offline);
      const extra=statusValues(display,offline);
      forecast.update(offline?null:display,now);
      const hideFive=extra.codexFiveHourRemaining==null;
      if(five.hidden!==hideFive)five.hidden=hideFive;
      five.parentElement.classList.toggle('dual',!hideFive);
      for(const [k,value] of Object.entries({...levels,codexWeeklyRemaining:extra.codexWeeklyRemaining,codexFiveHourRemaining:extra.codexFiveHourRemaining})){
        const css=String(Number.isFinite(value)?(/Load$/.test(k)?Math.max(0,Math.min(100,value)):value):0);
        if(root.style.getPropertyValue('--'+k)!==css)root.style.setProperty('--'+k,css);
      }
      for(const n of nodes) {
        const k=n.dataset.k;
        const raw=String((k.endsWith('Battery')||k.startsWith('codex')?extra[k]:display[k])??(k==='lowUnit'?'FPS':'—'));
        if(k.endsWith('Battery') && n.textContent!==raw)
          n.parentElement.style.setProperty('--charge',(extra[k]??0)+'%');
        const model=k==='cpu'||k==='gpu';
        const value=model?shortModel(raw):raw;
        put(n,value);
        const hint=sources[k]||(model?raw:'');
        if(n.title!==hint)n.title=hint;
        const available=String(raw!=='—');
        if(n.dataset.available!==available)n.dataset.available=available;
        if(!model&&n.dataset.digits!==String(value.length))n.dataset.digits=value.length;
      }
      if(revision!==version){
        for(const svg of charts)drawChart(svg,history);
        revision=version;
      }
    }
    return {layout,clock,update};
  }
  window.Deck={define:(id,make)=>themes.set(id,make),has:id=>themes.has(id),create,fitEdges,k90Geometry,statusValues,status,forecastClock};
})();
