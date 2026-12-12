/* Genshin Impact. The character and item are static illustrations (see README).
   All clock, gauge and inventory readouts are HTML and remain selectable by data key. */
(() => {
  const repeat=(n,draw)=>Array.from({length:n},(_,i)=>draw(i)).join('');
  const svg=(box,cls,art)=>`<svg class="${cls}" viewBox="${box}" fill="currentColor" aria-hidden="true">${art}</svg>`;
  const processors = ['cpu','gpu'];
  const details = [
    ['Temp','温度','°C','temp'], ['Power','功耗','W','bolt'],
    ['Clock','频率','MHz','clock'], ['Fan','风扇','RPM','fan']
  ];
  const sparkle='<path d="M0-10Q1-1 8 0Q1 1 0 10Q-1 1-8 0Q-1-1 0-10Z"/>';
  const glint = (x,y,s) => `<g transform="translate(${x} ${y}) scale(${s})">${sparkle}</g>`;
  const stars = svg('0 0 110 20','gi-stars',repeat(5,i=>
    `<path transform="translate(${i*22+11} 10)" d="M0-10 2.7-3.1 9.7-2.5 4.3 2.3 5.9 9 0 5.2-5.9 9-4.3 2.3-9.7-2.5-2.7-3.1Z"/>`));
  const gem = svg('-20 -10 40 20','gi-gem',
    '<path d="M-20 0-9-2 0-10 9-2 20 0 9 2 0 10-9 2Z M-7 0 0 7 7 0 0-7Z" fill-rule="evenodd"/><path d="M-4 0 0-4 4 0 0 4Z"/>');
  const frost = svg('-24 -24 48 48','gi-cryo',repeat(6,i=>
    `<g transform="rotate(${60*i})">
      <path fill-rule="evenodd" d="M0-23 3-17 1-11 7-15 5-10 1-7 0-2-1-7-5-10-7-15-1-11-3-17Z M0-20 1-17 0-14-1-17Z"/>
      <path d="M0-7 6-3.5 1-3Z M0-9 8-5 6-3Z"/>
    </g>`));
  const relic = svg('-20 -20 40 40','gi-flower',
    repeat(5,i=>`<g transform="rotate(${i*72})"><path fill="none" stroke="currentColor" stroke-width="2.1" d="M0-3Q-11-10 0-18Q11-10 0-3Z"/></g>`)+sparkle);
  function sky(seed) {
    const rand=()=> (seed=seed*16807%2147483647)/2147483647;
    return svg('0 0 420 380','gi-sky',repeat(3,g=>
      `<g class="gi-starlight" style="animation-delay:${-g*2.85}s">
        ${repeat(50,i=>{
          const x=Math.round(rand()*420),y=Math.round(rand()*380);
          return i%9 ? `<circle cx="${x}" cy="${y}" r="${.3+rand()*.75}" opacity="${rand()*.74+.14}"/>` : glint(x,y,.18+rand()*.44);
        })}</g>`));
  }
  const facets = svg('0 0 186 248','gi-facets',
    `<g stroke="currentColor" stroke-width=".7" fill="none">
      <path d="M0 7 48 91 14 152 68 245 165 81 109 0 M14 0V245 M48 91H149M0 183 103 0 M14 152 71 120 123 152 22 214"/>
      <path fill="currentColor" fill-opacity=".4" d="M0 7 48 91 0 67Z M68 245 123 152 69 183Z M14 152 71 120 48 91Z"/>
    </g>${glint(14,153,.9)}${glint(122,152,.66)}${glint(48,91,.7)}`);
  function status({v,icon}) {
    return `<div class="gi-status"><i class="live"></i>${v('status')}${icon('battery',19)}<span>${v('battery')}%</span></div>`;
  }
  const item = (ctx,dev,[suffix,label,unit,glyph],ornate=false) => {
    const {icon,v}=ctx;
    return `<div class="gi-stat">
      <span>${ornate ? '<i></i>' : icon(glyph,16)}${label}</span>
      <b>${v(dev+suffix)}<small>${unit}</small></b>
    </div>`;
  };
  const ram = ({v,bar},dev) => {
    const k=dev==='cpu'?'ram':'vram';
    return `<div class="gi-mem ${k}"><div><b>${k==='ram'?'内存':'显存'}</b>
      <strong>${v(k+'Used')}<small>GB</small></strong><em>${v(k+'Load')}%</em></div>
      ${bar(k+'Load')}</div>`;
  };
  const net=({v,icon})=>
    `<footer class="gi-net">${['down','up'].map((k,i)=>
      `<div>${icon(k,16)}<strong>${v(i?'netUpload':'netDownload')}<small>${v(k+'Unit')}</small></strong></div>`
    ).join(gem)}</footer>`;
  const frameDetails=v=>`<div><em>帧时间</em><b>${v('gameFrameTime')}<small>ms</small></b></div>
    <div><em>1% Low</em><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>`;
  function compass(dev) {
    return svg('-78 -63 156 104','gi-dial',`<g fill="none">
      <path d="M-70 22-62 8-55 8 M70 22 62 8 55 8" stroke="currentColor" stroke-opacity=".43"/>
      <path d="M-73 7H-49M49 7H73" stroke="#fae9bf" stroke-width=".8" stroke-opacity=".78"/>
      <circle r="51" cy="1" stroke="currentColor" stroke-opacity=".2" stroke-width="3.6" pathLength="100" stroke-dasharray="69 31" transform="rotate(146 0 1)"/>
      <circle r="51" cy="1" class="gi-progress" pathLength="100" transform="rotate(146 0 1)" stroke="currentColor" stroke-width="3.6" stroke-linecap="round"
        style="stroke-dasharray:calc(var(--${dev}Load) * .69) 100"/>
      ${repeat(41,i=>`<path transform="translate(0 1) rotate(${i*6.2-124})" stroke="currentColor" stroke-opacity="${i%5?.42:.96}" stroke-width="${i%5?1:1.4}" d="M0-56V-${i%5?58:61}"/>`)}
    </g>
    <g fill="#ffe3a2">${glint(-62,7,.55)}${glint(62,7,.55)}
      <path d="M-16 32-6 30 0 26 6 30 16 32 6 34 0 38-6 34ZM-4 32 0 35 4 32 0 29Z" fill-rule="evenodd"/>
    </g>`);
  }
  Deck.define('genshin',ctx=>{
    const {v}=ctx;
    return `<div class="gi gx">
      <header class="gx-hero">
        ${sky(321)}${facets}
        <div class="gx-portrait" role="img" aria-label="原神 · 冰之女皇安娜丝塔夏"></div>
        <div class="gx-top">
          <h2>${frost} 原神 <i>/</i> 冰之女皇</h2>${status(ctx)}
        </div>
        <div class="gx-profile">
          <p>${gem}至冬 · 霜冕昭苏</p>
          <strong>安娜丝塔夏</strong>
          ${stars}
        </div>
        <time>${v('time')}<span>${v('date')}　${v('weekday')}</span></time>
      </header>
      <section class="gx-fps"><strong>${v('gameFps')}<small>FPS</small></strong>${frameDetails(v)}</section>
      <section class="gx-chips">
        ${processors.map(dev=>`<article class="gx-${dev}">
          <h3>${dev.toUpperCase()}<span>${v(dev)}</span></h3>
          <div class="gx-load">${compass(dev)}<strong>${v(dev+'Load')}<small>%</small></strong></div>
          <div class="gx-attrs">${details.map(stat=>item(ctx,dev,stat)).join('')}</div>
          ${ram(ctx,dev)}
        </article>`).join('')}
      </section>
      ${net(ctx)}
    </div>`;
  });

  // A five-star artifact sheet. The two main affixes are the actual CPU & GPU loads.
  const rim = svg('-100 -100 200 200','gt-medal',`
    <g stroke="currentColor" fill="none" opacity=".75">
      <path d="M0-97 97 0 0 97-97 0Z M0-89 89 0 0 89-89 0Z"/>
      <circle r="69" stroke-width="1"/><circle r="79" stroke-dasharray="1 4"/>
      ${repeat(4,i=>`<path transform="rotate(${90*i})" d="M-10-71-4-76 0-92 4-76 10-71 0-65Z"/>`)}
    </g>${glint(0,-85,.65)}${glint(-85,0,.65)}${glint(85,0,.65)}${glint(0,85,.65)}`);
  Deck.define('teyvat',ctx=>{
    const {v}=ctx;
    return `<div class="gi gt">
      <header class="gt-top">
        <div>${relic}<b>原神</b><i>/</i>圣遗物</div>${status(ctx)}
      </header>
      <section class="gt-item">
        <div class="gt-label"><strong>勋绩之花</strong><span>千岩牢固</span></div>
        <div class="gt-hero">
          ${sky(442)}
          <div class="gt-petals">${rim}<div class="gt-flower" role="img" aria-label="千岩牢固 · 生之花"></div></div>
          <div class="gt-legend">
            <b>生之花</b>
            <div><em>显示帧率</em><strong>${v('gameFps')}<small>FPS</small></strong></div>${stars}
          </div>
        </div>
        <div class="gt-extra"><i>+20</i>${frameDetails(v)}</div>
      </section>
      <section class="gt-stats">
        ${processors.map(dev=>`<article>
          <div class="gt-main"><h3>${dev.toUpperCase()}</h3><span>${v(dev)}</span>
          <em>占用率</em><strong>${v(dev+'Load')}<small>%</small></strong></div>
          <div class="gt-attrs">${details.map(stat=>item(ctx,dev,stat,true)).join('')}</div>
        </article>`).join('')}
        <aside>${processors.map(dev=>ram(ctx,dev)).join('')}</aside>
      </section>
      <section class="gt-clock"><strong>${v('time')}</strong> <span>${v('date')}　${v('weekday')}</span></section>
      ${net(ctx)}
    </div>`;
  });
})();
