(() => {
  const both = fn => ['cpu','gpu'].map((dev,i) => fn(dev,i ? 'vram' : 'ram',i)).join('');
  const series = (n,fn) => Array.from({length:n},(_,i)=>fn(i)).join('');
  const network = ({v,icon}) => ['down','up'].map((k,i) =>
    `<div>${icon(k,17)}<b>${v(i?'netUpload':'netDownload')}</b><small>${v(k+'Unit')}</small></div>`).join('');
  const system = ({v,icon}) =>
    `<div class="at-state"><span><i class="live"></i> ${v('status')}</span><span>${icon('wifi',17)} ${v('battery')}% ${icon('battery',19)}</span></div>`;
  const stats=[['Clock','clock','频率','MHz'],['Fan','fan','风扇','RPM'],['Power','bolt','功耗','W']];

  // Distant ridges share the horizon. Each pass uses a finer scale and
  // a different seed so the terrain and its reflection always match.
  function dusk() {
    let seed=6493;
    const random=()=> (seed=seed*16807%2147483647)/2147483647;
    const fixed=x=>x.toFixed(1);
    const slopes=[
      [252,226,246,244,258,237,254,289,292,301,286,262,245,260,234,238,217],
      [263,247,231,251,273,286,291,297,298,304,284,274,267,287,260,249,239],
      [262,273,262,282,285,293,295,302,308,302,296,295,281,261,272,255,265],
      [259,264,287,285,292,299,307,308,309,306,304,302,298,285,270,273,262],
      [280,295,296,304,306,310,311,312,312,311,310,309,305,293,290,285,276]
    ];
    const colors=['#b6779c','#875887','#483b6b','#28294d','#121d38'];
    const ridges=slopes.map((heights,i)=>{
      let points=heights;
      for(let j=0;j<5;j++) {
        const next=[points[0]];
        for(let x=1;x<points.length;x++) {
          next.push((points[x-1]+points[x])/2+(random()-.5)*15/(2**j),points[x]);
        }
        points=next;
      }
      return `<path fill="${colors[i]}" d="M0 314L${points.map((y,j)=>fixed(j*480/(points.length-1))+' '+fixed(y)).join(' ')}V314Z"/>`;
    }).join('');
    return `<svg class="at-art" viewBox="0 0 480 435" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
      <defs>
        <linearGradient id="at-sky" x2="0" y2="1">
          <stop stop-color="#0b142e"/><stop offset=".28" stop-color="#243561"/><stop offset=".47" stop-color="#785899"/>
          <stop offset=".585" stop-color="#ec8a88"/><stop offset=".66" stop-color="#ffbe77"/>
          <stop offset=".72" stop-color="#ffce92"/><stop offset=".723" stop-color="#c87880"/>
          <stop offset=".8" stop-color="#493861"/><stop offset="1" stop-color="#0b1327"/>
        </linearGradient>
        <linearGradient id="at-sun" x2="0" y2="1">
          <stop stop-color="#fff9d7"/><stop offset=".72" stop-color="#ffd08b"/><stop offset="1" stop-color="#ff9f74"/>
        </linearGradient>
        <linearGradient id="at-trail"><stop stop-color="#ffedd5" stop-opacity="0"/><stop offset="1" stop-color="#fff"/></linearGradient>
        <radialGradient id="at-glow"><stop stop-color="#fff6ac"/><stop offset=".36" stop-color="#ffac77" stop-opacity=".92"/><stop offset="1" stop-color="#ff797b" stop-opacity="0"/></radialGradient>
        <g id="at-ridges">${ridges}</g>
      </defs>
      <path fill="url(#at-sky)" d="M0 0h480v435H0z"/>
      <g fill="#fff">${series(150,i=>`<circle cx="${fixed(random()*480)}" cy="${fixed(random()*210)}" r="${fixed(.25+random()*.85)}" opacity="${fixed(.25+random()*.6)}"/>`)}</g>
      <g class="at-shoot"><path d="M152 31 69 79" stroke="url(#at-trail)" transform="rotate(180 110.5 55)"/><circle cx="69" cy="79" r="1" fill="#fff"/></g>
      <circle cx="240" cy="264" r="157" fill="url(#at-glow)"/>
      <g class="at-halo" stroke="#ffdab5" fill="none"><circle cx="240" cy="263" r="80" stroke-width=".7" opacity=".55"/><circle cx="240" cy="263" r="86" stroke-width=".6" opacity=".25" stroke-dasharray="1 3"/></g>
      <circle cx="240" cy="264" r="54" fill="url(#at-sun)"/>
      <g fill="#ffd08c" class="at-clouds">${series(36,i=>{
        const x=random()*520-45,y=random()*64+204;
        return `<ellipse cx="${fixed(x)}" cy="${fixed(y)}" rx="${fixed(random()*52+8)}" ry="${fixed(random()*1.7+.35)}" opacity="${fixed(.08+random()*.32)}"/>`;
      })}</g>
      <use href="#at-ridges"/>
      <use href="#at-ridges" transform="translate(0 628) scale(1 -1)" opacity=".49"/>
      <ellipse cx="240" cy="331" rx="114" ry="31" fill="url(#at-glow)" opacity=".42"/>
      <g stroke-linecap="round">${series(280,i=>{
        const d=random()**1.7;
        const x=i%2 ? 480*random() : 240+(random()-.5)*(42+d*109);
        return `<path d="M${fixed(x)} ${fixed(314+d*99)}h${fixed(1+random()*28)}" stroke="${i%2?'#b1a5e0':'#ffdb94'}" stroke-opacity="${fixed((1-d)*random()*(i%2?.41:1))}" stroke-width="${fixed(.35+d*1.6)}"/>`;
      })}</g>
      <g fill="none" stroke="#382842" stroke-width="1.3" stroke-linecap="round" class="at-birds">
        <path d="M303 222q6-2 9 2 1-5 7-7M331 214q3-1 6 2 1-3 4-4M321 237q4-1 7 1 2-4 6-4"/>
      </g>
    </svg>`;
  }
  const eveningClock = (ctx) => {
    const {v}=ctx;
    return `<section class="at-scene">${dusk()}${system(ctx)}
      <div class="at-datetime"><div>${v('date')}<i></i>${v('weekday')}</div><strong>${v('time')}</strong></div>
    </section>`;
  };
  const frameRate = ({line,v}) =>
    `<div class="at-fps">${line('gameFps','thin')}
      <b>${v('gameFps')}<small>FPS</small></b>
      <div><em>帧时间</em><b>${v('gameFrameTime')}<small>ms</small></b></div>
      <div><em>1% Low</em><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
    </div>`;
  Deck.define('ambient',ctx=>{
    const {v,icon,line,bar}=ctx;
    return `${eveningClock(ctx)}<section class="at-stats">
      ${frameRate(ctx)}
      <div class="at-chips">${both(dev=>`<article class="at-${dev}">
        <header><b>${dev.toUpperCase()}</b><span>${v(dev)}</span></header>
        <div class="at-temp"><strong>${v(dev+'Load')}<small>%</small></strong><b>${v(dev+'Temp')}<small>°C</small></b></div>
        ${line(dev+'Load')}
        ${stats.map(([key,symbol,label,unit])=>`<div class="at-stat"><em>${icon(symbol,15)}${label}</em><b>${v(dev+key)}<small>${unit}</small></b></div>`).join('')}
      </article>`)}</div>
      <div class="at-ram">${both((dev,ram)=>`<article class="at-${dev}"><header><b>${ram.toUpperCase()}</b><strong>${v(ram+'Used')}<small>GB</small></strong><em>${v(ram+'Load')}%</em></header>${bar(ram+'Load')}</article>`)}</div>
      <footer class="at-flow">${network(ctx)}</footer></section>`;
  });

  function engraving() {
    return `<svg viewBox="-104 -104 208 208" aria-hidden="true" class="at-print" fill="none" stroke="currentColor" stroke-width="1.25">${series(72,i=>{
      const t=i*Math.PI/36;
      return `<ellipse transform="rotate(${5*i}) translate(0 ${-55+7*Math.sin(3*t)}) rotate(${32+19*Math.sin(2*t)})" rx="26" ry="44"/>`;
    })}</svg>`;
  }
  Deck.define('editorial',ctx=>{
    const {v,bar,line}=ctx;
    const chips=both(dev=>`<section class="ed-${dev}">
      <div class="ed-title"><b>${dev.toUpperCase()}</b><span>${v(dev)}</span></div>
      <div class="ed-load"><strong>${v(dev+'Load')}<small>%</small></strong>${line(dev+'Load','thin')}<strong>${v(dev+'Temp')}<small>°C</small></strong></div>
      <div class="ed-details">${stats.map(([key,,label,unit])=>`<b>${v(dev+key)}<small>${unit}</small></b>`).join('')}</div>
    </section>`);
    return `<header><div class="ed-top"><span>${v('date')} · ${v('weekday')}</span><span>${v('status')} <i class="live"></i></span></div>
      <div class="ed-mast"><strong>Index<span>.</span></strong><b>${v('time')}</b></div>
    </header>
    <article>
      <div class="ed-cover">
        <div><em>显示帧率</em><strong>${v('gameFps')}</strong><b>FPS</b></div>${engraving()}
      </div>
      <div class="ed-minor"><div>帧时间 <b>${v('gameFrameTime')}<small>ms</small></b></div>
        <div>1% Low <b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div></div>
    </article>
    <div class="ed-data">${chips}</div>
    <div class="ed-memory">${both((dev,ram)=>`<div><div class="ed-memrow"><span>${ram.toUpperCase()}</span>
        <b>${v(ram+'Used')}<small>GB</small></b><em>${v(ram+'Load')}%</em></div>${bar(ram+'Load')}</div>`)}</div>
    <footer>${network(ctx)}</footer>`;
  });

  Deck.define('cobalt',ctx=>{
    const {v,line,bar,icon}=ctx;
    return `<div class="st-cover">
      <header>
        <svg width="29" height="29" viewBox="-15 -15 30 30" aria-hidden="true" stroke="currentColor" stroke-width="3">
          ${series(6,i=>`<path d="M0-15V15" transform="rotate(${i*30})"/>`)}
        </svg>
        <strong>${v('time')}</strong>
        <span>${v('date')} ${v('weekday')}${v('status')}</span>
        <i class="live"></i>
      </header>
      <div class="st-hero">
        <div class="st-chrome"></div>
        <div><strong>${v('gameFps')}</strong><b>FPS</b></div>
      </div>
      <div class="st-other"><div><span>帧时间</span> <b>${v('gameFrameTime')}<small>ms</small></b></div>
        <div><span>1% Low</span> <b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
      </div>
    </div>
    ${both(dev=>`<article class="st-${dev}">
      <div class="st-art"><div><b>${dev.toUpperCase()}</b><em>${v(dev)}</em></div>
        ${line(dev+'Load',dev==='cpu'?'thin':'bars')}
        <strong>${v(dev+'Load')}<small>%</small></strong>
      </div>
      <div class="st-info">
        ${[['Temp','temp','温度','°C'],...stats].map(([key,glyph,label,unit])=>`<div><em>${label}</em><b>${v(dev+key)}<small>${unit}</small></b></div>`).join('')}
      </div>
    </article>`)}
    <aside>${both((dev,ram)=>`<section><div><b>${ram.toUpperCase()}</b> <strong>${v(ram+'Used')}<small>GB</small></strong> <em>${v(ram+'Load')}%</em></div>${bar(ram+'Load')}</section>`)}</aside>
    <footer>${network(ctx)}</footer>`;
  });

  function focusSensors({v,bar,icon}) {
    return `<section class="at-sensors">${['gpu','cpu','ram'].map(dev=>
      `<article class="at-${dev}"><div><span>${icon(dev,19)}${dev.toUpperCase()}</span>
        <strong>${v(dev+'Load')}<small>%</small></strong>
        <b>${dev==='ram'?v('ramUsed')+'<small>GB</small>':v(dev+'Temp')+'<small>°C</small>'}</b>
      </div>${bar(dev+'Load')}</article>`).join('')}</section>`;
  }
  const aurora=()=>`<svg class="at-aurora" viewBox="0 0 850 400" preserveAspectRatio="none" aria-hidden="true">
    <defs><linearGradient id="at-silk" x1="0" x2=".8" y1="0" y2=".4"><stop stop-color="#82ffd7"/><stop offset=".48" stop-color="#4272bd"/><stop offset="1" stop-color="#b7c4ff"/></linearGradient></defs>
    <g fill="none" stroke="url(#at-silk)">${series(62,i=>
      `<path d="M-80 ${128-i*3} C240 ${368+i*2} 100 ${64+i*4} 462 ${138+i*2} S730 ${337-i*4} 960 ${52+i*3}" opacity="${.08+Math.cos(i/13)*.055}"/>`)}</g>
  </svg>`;
  Deck.define('clock',ctx=>{
    const {v}=ctx;
    return `${aurora()}${system(ctx)}
    <section class="at-watch">
      <em>${v('date')}　${v('weekday')}</em>
      <div><strong>${v('time')}</strong><b>${v('sec')}</b></div>
    </section>${focusSensors(ctx)}`;
  });
  Deck.define('game',ctx=>{
    const {v,line}=ctx;
    return `<header>${system(ctx)}<b>${v('time')}</b></header>
      <section class="at-race">
        <div>${line('gameFps','area')}<strong>${v('gameFps')}</strong> FPS</div>
        <article><span>帧时间 <b>${v('gameFrameTime')}<small>ms</small></b></span>
          <span>1% Low <b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></span></article>
      </section>${focusSensors(ctx)}
      <footer class="at-flow">${network(ctx)}</footer>`;
  });
})();
