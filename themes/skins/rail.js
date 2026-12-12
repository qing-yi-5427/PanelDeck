/* Star Rail. The supplied still illustrations sit on separate, static layers.
   All animation belongs to the star field, trim or instrument readings. */
(() => {
  const repeat = (count, fn) => Array.from({length:count}, (_, i) => fn(i)).join('');
  const svg = (viewBox, body, attrs='') =>
    `<svg aria-hidden="true" viewBox="${viewBox}" ${attrs}>${body}</svg>`;

  const badge = svg('0 0 39 30', `
    <g fill="none" stroke="currentColor" stroke-width="1.5">
      <path d="M10 13a11 11 0 1 1 16 12"/>
      <path d="M2 26L31 9L3 22M7 29L27 15L20 22"/>
    </g>
    <path fill="currentColor" d="M29 0L31 6L38 7L32 10L32 17L28 11L21 12L26 7Z"/>
  `);
  const ice = svg('-18 -18 36 36',`
    <path d="M0-17L15-8V8L0 17L-15 8V-8Z" opacity=".19" fill="currentColor"/>
    ${repeat(6,i=>`<g transform="rotate(${i*60})">
      <path d="M0-17L2-13L0-5L-2-13ZM-7-10L-3-8L0-1L-5-6Z" fill="currentColor"/>
    </g>`)}
    <path d="M0-6L5-3V3L0 6L-5 3V-3Z" fill="#f4fcff"/>
  `);
  const star = svg('0 0 18 18','<path fill="currentColor" d="M9 0L11.5 6L18 7L13 11L14.6 17.5L9 14L3.4 17.5L5 11L0 7L6.5 6Z"/>');
  const pass = svg('0 0 46 27',`
    <g fill="currentColor">
      <path d="M0 8H19L28 13L22 18H16L12 15H20L8 13L5 10H12Z"/>
      <path d="M26 8H38L34 14H43L36 20H30L34 17H27L29 14Z"/>
      <path d="M23 0L25 8L33 11L25 13L23 22L20 13L13 11L20 8Z"/>
      <path d="M15 22H29L31 25H13ZM37 1L38 5L42 6L38 7L37 11L36 7L32 6L36 5Z"/>
    </g>
  `);
  function dust(seed) {
    const random = () => (seed=seed*16807%2147483647)/2147483647;
    return svg('0 0 400 340', repeat(3, n => `
      <g fill="#f4f8ff" class="hsr-starlight" style="animation-delay:-${n*1.71}s">
        ${repeat(45,i=>{
          const x=Math.round(random()*400), y=Math.round(random()*340);
          const r=(.38+random()*.85).toFixed(2);
          return i%10 ? `<circle cx="${x}" cy="${y}" r="${r}"/>` :
            `<path transform="translate(${x} ${y}) scale(${r})" d="M0-8Q0-1 5 0Q0 1 0 8Q0 1-5 0Q0-1 0-8Z"/>`;
        })}
      </g>`),'class="hsr-stars" preserveAspectRatio="xMidYMid slice"');
  }
  function profile(v, march) {
    return `<header class="hsr-profile">
      ${dust(march?17:39)}
      <div class="hsr-orbits" aria-hidden="true"><i></i><i></i><i></i></div>
      <div class="hsr-splash" aria-hidden="true"></div>
      <div class="hsr-title">${badge}<span>崩坏：星穹铁道</span></div>
      <div class="hsr-online"><i class="live"></i>${v('status')}</div>
      <div class="hsr-name">
        <h1><i>${march?ice:''}</i>${march?'三月七':'卡芙卡'}</h1>
        <div class="hsr-rarity">${star.repeat(march?4:5)}<b>${march?'存护':'虚无'}</b></div>
      </div>
      <div class="hsr-clock"><b>${v('time')}</b><span>${v('date')}　${v('weekday')}</span></div>
    </header>`;
  }
  function frames(v, march) {
    return `<section class="hsr-frames" aria-label="游戏性能">
      ${march?`<div class="hsr-pass">${pass}<span>星轨通票</span></div>`:''}
      <strong>${v('gameFps')}<small>FPS</small></strong>
      <div><label>帧时间</label><b>${v('gameFrameTime')}<small>ms</small></b></div>
      <div><label>1% Low</label><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
    </section>`;
  }
  function network({v,icon}) {
    return `<footer class="hsr-net">
      <div>${icon('down',16)}<b>${v('netDownload')}</b><small>${v('downUnit')}</small></div>
      <div>${icon('up',16)}<b>${v('netUpload')}</b><small>${v('upUnit')}</small></div>
    </footer>`;
  }
  const specs = {
    Load:['占用率','%','gauge'], Temp:['温度','°C','temp'], Power:['功耗','W','bolt'],
    Clock:['频率','MHz','clock'], Fan:['风扇','RPM','fan']
  };
  function stat({v,icon},dev,key) {
    const [name,unit,sym]=specs[key];
    return `<div class="hsr-stat hsr-field-${key.toLowerCase()}">
      <label>${icon(sym,16)}${name}</label>
      <b>${v(dev+key)}<small>${unit}</small></b>
    </div>`;
  }
  function mem({v,bar},name) {
    return `<div class="hsr-memory"><label>${name.toUpperCase()}</label>
      <b>${v(name+'Used')}<small>GB</small></b><em>${v(name+'Load')}%</em>${bar(name+'Load')}</div>`;
  }
  Deck.define('starrail', ctx => {
    const {v,line} = ctx;
    return `<div class="hsr hsr-march">
      ${profile(v,true)}${frames(v,true)}
      <section class="march-stats" aria-label="处理器与显卡">
        ${['cpu','gpu'].map(dev=>`<article>
          <div class="march-caption"><h2>${dev.toUpperCase()}</h2><p>${v(dev)}</p></div>
          <div class="march-use"><strong>${v(dev+'Load')}<small>%</small></strong>${line(dev+'Load','area')}</div>
          ${['Temp','Power','Clock','Fan'].map(k=>stat(ctx,dev,k)).join('')}
          ${mem(ctx,dev==='cpu'?'ram':'vram')}
        </article>`).join('')}
      </section>
      ${network(ctx)}
    </div>`;
  });

  // Each Eidolon lights up only for its own primary reading. The GB count
  // remains independent, so present VRAM usage cannot light a missing percentage.
  const shards = [
    ['gpuLoad','占用率','%'], ['gpuTemp','温度','°C'], ['gpuFan','风扇','RPM'],
    ['gpuClock','频率','MHz'], ['gpuPower','功耗','W'], ['vramLoad','显存','%']
  ];
  function soul(v, i) {
    const [key,label,unit] = shards[i];
    return `<div class="kafka-gem" data-eidolon="${i+1}">
      <div class="kafka-facet" aria-hidden="true"></div>
      <div class="kafka-reading">
        <label><i></i>${label}</label>
        <strong>${v(key)}<small>${unit}</small></strong>
        ${key==='vramLoad'?`<b>${v('vramUsed')}<small>GB</small></b>`:''}
      </div>
    </div>`;
  }
  function web() {
    return svg('-200 -200 400 400',`
      <g fill="none" stroke="currentColor" stroke-width=".8">
        ${repeat(8,i=>`<g transform="rotate(${i*45})"><path d="M0 0V-240"/>
          ${repeat(5,j=>`<path d="M0-${35+j*40}Q2-${25+j*26} ${25+j*28}-${25+j*28}"/>`)}
        </g>`)}
      </g>`,'class="kafka-web"');
  }
  Deck.define('express', ctx => {
    const {v,line} = ctx;
    return `<div class="hsr hsr-kafka">
      ${profile(v,false)}${frames(v,false)}
      <section class="kafka-souls" aria-label="显卡星魂">
        <div class="kafka-cap"><h2>星魂 <em>GPU</em></h2><span>${v('gpu')}</span></div>
        <div class="kafka-pieces">${web()}${dust(12)}${repeat(6,i=>soul(v,i))}</div>
      </section>
      <section class="kafka-cpu" aria-label="处理器">
        <div class="kafka-cap"><h2>CPU</h2><span>${v('cpu')}</span>${line('cpuLoad','thin')}${stat(ctx,'cpu','Power')}</div>
        <div class="kafka-data">${['Load','Temp','Clock','Fan'].map(k=>stat(ctx,'cpu',k)).join('')}</div>
      </section>
      ${mem(ctx,'ram')}${network(ctx)}
    </div>`;
  });
})();
