(() => {
  const chips = ['cpu', 'gpu'];
  const memory = ['ram', 'vram'];
  const repeat = (count, make) => Array.from({length: count}, (_, i) => make(i)).join('');
  const flow = ({v,icon}) => ['down', 'up'].map(key =>
    `<div>${icon(key, 16)}<b>${v(key === 'down' ? 'netDownload' : 'netUpload')}</b><small>${v(key + 'Unit')}</small></div>`
  ).join('');

  // Concentric brushed bezels around an enamel dial. Each tick is a real
  // percentage of the 270-degree sweep, including the red reserve sector.
  function chronometer(key, v) {
    const brass = 'cl-' + key;
    return `<div class="cl-watch">
      <svg viewBox="0 0 200 200" aria-hidden="true">
        <defs>
          <linearGradient id="${brass}" x1=".05" y1=".1" x2=".95" y2=".9">
            <stop stop-color="#fff7df"/><stop offset=".2" stop-color="#795738"/>
            <stop offset=".38" stop-color="#e1be88"/><stop offset=".53" stop-color="#fff6df"/>
            <stop offset=".85" stop-color="#92612d"/><stop offset="1" stop-color="#ffe6b4"/>
          </linearGradient>
        </defs>
        <g fill="none">
          <circle cx="100" cy="100" r="99" stroke="#000" stroke-width="2"/>
          <circle cx="100" cy="100" r="97.5" stroke="#929294" stroke-width="1"/>
          <circle cx="100" cy="100" r="94" stroke="#000" stroke-width="3"/>
          <circle cx="100" cy="100" r="91" stroke="url(#${brass})" stroke-width="1.4"/>
          <circle cx="100" cy="100" r="87" stroke="#121316" stroke-width="4"/>
          <circle cx="100" cy="100" r="87" stroke="url(#${brass})" stroke-width="4" pathLength="400" stroke-dasharray="300 400"
                  transform="rotate(135 100 100)" style="stroke-dashoffset:calc(300 - 3 * var(--${key}Load));transition:stroke-dashoffset .7s ease"/>
          <circle cx="100" cy="100" r="56" stroke="#ccad7959" stroke-dasharray="1 4"/>
          <circle cx="100" cy="100" r="53" stroke="#04070a80"/>
        </g>
        ${repeat(101, i => `<path transform="rotate(${-135 + i * 2.7} 100 100)" d="M100 18v${i%10 === 0 ? 12 : i%5 === 0 ? 8 : 4}"
             stroke="${i>89 ? '#ff7559' : i%5 ? '#989896' : '#f9e6c6'}" stroke-width="${i%10 ? 1 : 2.6}"/>`)}
        <g fill="#eadcc4" font-size="11.7" text-anchor="middle" font-weight="700">
          ${repeat(5, i => {
            const a = (135 + i * 67.5) * Math.PI / 180;
            return `<text x="${100 + Math.cos(a)*61.5}" y="${104 + Math.sin(a)*61.5}">${i*25}</text>`;
          })}
        </g>
        <path d="M94 31 100 12 106 31 100 28Z" fill="#ff7547" stroke="#602e1b"
          style="transform-origin:100px 100px;transform:rotate(calc(-135deg + var(--${key}Load) * 2.7deg));transition:transform .7s ease"/>
        <path d="M84 168H116M90 172H110M95 176H105" stroke="url(#${brass})" stroke-width="1.6"/>
      </svg>
      <div class="cl-center"><b>${key.toUpperCase()}</b>
        <strong>${v(key+'Load')}<small>%</small></strong><em>${v(key+'Temp')}<small>°C</small></em>
      </div>
    </div>`;
  }

  Deck.define('classic', api => {
    const {v, icon, line, bar} = api;
    return `<header>
      <div class="cl-mark">
        <svg width="34" height="18" viewBox="0 0 34 18" aria-hidden="true" fill="currentColor"><path d="M17 0 9 8 17 16 25 8ZM17 5 20 8 17 11 14 8Z" fill-rule="evenodd"/><path d="M0 3H11L8 6H3ZM4 8H8L11 11H7ZM34 3H23L26 6H31ZM30 8H26L23 11H27Z"/></svg>
        <strong>CHRONOGRAPH</strong>
        <span class="live"></span>${v('status')}
      </div>
      <div class="cl-clock"><strong>${v('time')}<small>${v('sec')}</small></strong><div>${v('weekday')}<br>${v('date')}</div></div>
      <div class="cl-seconds" aria-hidden="true"></div>
    </header>
    <section class="cl-engines">${chips.map((key, i) => `<article>
      ${chronometer(key, v)}
      <div class="cl-model">${v(key)}</div>
      <div class="cl-stats">${[['bolt','功耗','Power','W'],['clock','频率','Clock','MHz'],['fan','风扇','Fan','RPM']].map(([glyph,label,metric,unit]) =>
        `<div>${icon(glyph, 15)}${label}<b>${v(key+metric)}</b><small>${unit}</small></div>`).join('')}
      </div>
      <div class="cl-memory"><div>${memory[i].toUpperCase()}<b>${v(memory[i]+'Load')}%</b></div>
        ${bar(memory[i]+'Load')}
        <strong>${v(memory[i]+'Used')} <small>GB</small></strong>
      </div>
    </article>`).join('')}</section>
    <section class="cl-game">
      <div><strong>${v('gameFps')} <small>FPS</small></strong><div class="cl-chart">${line('gameFps','area')}</div></div>
      <div class="cl-frames">
        <div>帧时间 <b>${v('gameFrameTime')}</b> ms</div>
        <div>1% Low <b>${v('gameFpsLow')}</b> ${v('lowUnit')}</div>
      </div>
    </section>
    <footer>${flow(api)}</footer>`;
  });


  // Lay out equal-length tachometer segments around a quarter-turn before
  // joining the straight. The speed scale runs from 0 to 240 FPS.
  function tachometer() {
    function point(t, delta) {
      const radius = 117, x = 17 + radius, y = 27 + radius;
      const arc = radius * Math.PI / 2;
      const s = t * (arc + 340 - x);
      const a = Math.min(s / radius, Math.PI / 2);
      return [
        x - (radius-delta) * Math.cos(a) + Math.max(0, s-arc),
        y - (radius-delta) * Math.sin(a)
      ].map(n => n.toFixed(2));
    }
    return `<svg class="rd-tach" viewBox="0 0 352 174" preserveAspectRatio="none" aria-hidden="true">
      ${repeat(48,i => {
        const t = i/48, u = (i+.81)/48;
        const lit = i < 30 ? '#fffaf3' : i < 36 ? '#ffae53' : '#ff3924';
        return `<path d="M${point(t,0)}L${point(u,0)} ${point(u,16)} ${point(t,16)}Z" fill="${lit}"
          style="opacity:clamp(${i < 30 ? '.2' : '.64'}, calc(var(--gameFps) / 5 - ${i}), 1);transition:opacity .45s"/>
          <path d="M${point(t,-3)}L${point(t,i%3 ? -5 : -9)}" stroke="${lit}"/>`;
      })}
      ${repeat(5,i => {
        const [x,y] = point(i/4, -11);
        return `<text fill="${i<3 ? '#e5e2e0' : '#ff674b'}" x="${x}" y="${y}" text-anchor="middle" font-size="15" font-weight="600">${i*60}</text>`;
      })}
    </svg>`;
  }

  Deck.define('telemetry', api => {
    const {v, icon, line, bar} = api;
    return `<header>
      <strong><i></i>REDLINE</strong>
      <span class="live"></span>${v('status')}
      <time>${v('time')}<small> : ${v('sec')}</small></time>
    </header>
    <section class="rd-game">
      <div class="rd-dash">
        ${tachometer()}
        <div class="rd-speed">
          <strong>${v('gameFps')}</strong>
          <small>FPS</small>
        </div>
        <div class="rd-timing"><div>帧时间<br><b>${v('gameFrameTime')}</b> ms</div>
        <div>1% Low<br><b>${v('gameFpsLow')}</b> ${v('lowUnit')}</div></div>
      </div>
      <div class="rd-track">${line('gameFps','area')}</div>
    </section>
    <section class="rd-hardware">
      ${chips.map(key => `<article>
        <div class="rd-flag">
          <b>${key.toUpperCase()}</b>
          <span>${v(key)}</span>
          <strong>${v(key+'Load')}<small>%</small></strong>
          <div>${icon('temp',18)}${v(key+'Temp')}<small>°C</small></div>
        </div>
        ${bar(key+'Load')}
        <div class="rd-details">
          <div>${icon('bolt',16)}<b>${v(key+'Power')}</b>W</div>
          <div>${icon('clock',16)}<b>${v(key+'Clock')}</b>MHz</div>
          <div>${icon('fan',16)}<b>${v(key+'Fan')}</b>RPM</div>
        </div>
      </article>`).join('')}
    </section>
    <section class="rd-memory">${memory.map(key => `<div>
      <label>${key.toUpperCase()}</label>
      <b>${v(key+'Used')} <small>GB</small></b>
      <em>${v(key+'Load')}%</em>
      ${bar(key+'Load')}
    </div>`).join('')}</section>
    <footer>${flow(api)}</footer>`;
  });


  // The H.D.D. route is drawn in monitor coordinates, so its elbows follow
  // the individual TV centres at every aspect ratio. The centre set takes
  // the place of nine smaller tubes and doubles as the live frame graph.
  const monitorSymbols = {
    crate: '<path d="M5 12 20 4 35 12V29L20 37 5 29Z" stroke-width="3" stroke="currentColor" fill="none"/><path d="M5 11 20 19 35 11M20 19V36M12 8 27 15V22" fill="none" stroke="currentColor" stroke-width="3"/>',
    cash: '<circle cx="20" cy="20" r="16" stroke="currentColor" stroke-width="3" fill="none"/><path fill-rule="evenodd" d="M9 13H23Q33 13 29 21Q26 27 19 27H10L15 17H7ZM20 17 17 23H20Q23 23 24 20Q25 17 22 17Z"/>',
    beacon: '<path d="M3 20 20 3 37 20 20 37Z" fill="none" stroke="currentColor" stroke-width="3"/><path d="M17 11H23L22 22H18Z"/><circle cx="20" cy="27" r="2.6"/>',
    signal: '<path d="M2 11 9 4 20 15 31 4 38 11 27 22 32 27 28 31 20 24 12 31 8 27 13 22ZM13 18 23 9 27 12 17 22Z"/><path d="M5 16 12 23 5 29ZM35 16 28 23 35 29ZM10 31 20 27 30 31 20 37Z"/>',
    heal: '<path d="M14 3H26V14H37V26H26V37H14V26H3V14H14Z"/>',
    start: '<path d="M4 5H14L25 20 14 35H4L15 20Z M19 5H29L40 20 29 35H19L30 20Z"/>',
    exit: '<path d="M3 4H28V10H9V30H28V36H3Z M23 11 37 20 23 29V23H14V17H23Z"/>',
    gear: '<path d="M4 15 9 5H30L36 15 20 35Z M11 16 20 27 29 16Z" fill-rule="evenodd"/><path d="M11 16H29M14 6 10 16M26 6 30 16" fill="none" stroke="#16121c" stroke-width="2"/>'
  };
  function tvWall(v,line) {
    const map = [
      ['cash','road','road','road','road','road','snow'],
      ['heal','road','screen',null,null,'road','signal'],
      ['snow','road',null,null,null,'road','road'],
      ['start','road',null,null,null,'crate','exit'],
      ['frame',null,null,'gear','low',null,null]
    ];
    const tubes = map.map((row,y)=>row.map((kind,x)=>{
      if(!kind) return '';
      let span = '1 / span 1', content = '';
      if(kind==='screen') {
        span = '3 / span 3';
        content = `<label>FPS</label><strong>${v('gameFps')}</strong>${line('gameFps','area')}`;
      } else if(kind==='frame' || kind==='low') {
        const frame = kind==='frame';
        span = '1 / span 3';
        content = `<label>${frame?'帧时间':'1% Low'}</label><b>${v(frame?'gameFrameTime':'gameFpsLow')}</b><small>${frame?'ms':v('lowUnit')}</small>`;
      } else if (monitorSymbols[kind]) {
        content=`<svg viewBox="0 0 40 40" fill="currentColor" aria-hidden="true">${monitorSymbols[kind]}</svg>`;
      }
      return `<div class="hd-tube hd-${kind}" style="grid-area:${y+1} / ${x+1} / span ${span}"><div>${content}</div></div>`;
    }).join('')).join('');
    const path = 'M81 350 H150 V50 H550 V250 H650 V311';
    return `<section class="hd-wall">${tubes}
      <svg class="hd-route" viewBox="0 0 700 500" preserveAspectRatio="none" fill="none" aria-hidden="true">
        <path d="${path}" stroke="#85ff36" stroke-width="9" stroke-linejoin="round"/>
        <path class="hd-run" d="${path}" stroke="white" stroke-width="5" stroke-dasharray="16 45"/>
        <g fill="#baff4b" stroke="#212915" stroke-width="3">
          <path d="M132 272 150 240 168 272Z M338 31 375 50 338 69Z M532 132 550 169 568 132Z"/>
          <circle cx="150" cy="50" r="11"/><circle cx="550" cy="50" r="11"/><circle cx="150" cy="350" r="11"/>
        </g>
      </svg>
    </section>`;
  }

  Deck.define('zzz', api => {
    const {v,icon,bar,line} = api;
    return `<header>
      <span class="hd-logo" aria-label="绝区零"></span><b>绝区零</b><em>H.D.D.</em>
      <span class="live"></span>${v('status')}<time>${v('time')}</time>
    </header>
    <div class="hd-task">
      <svg viewBox="0 0 40 40" width="23" height="23" fill="currentColor" aria-hidden="true">${monitorSymbols.beacon}</svg>
      <b>空洞深潜系统</b><i></i><span>绳匠<span>法厄同</span></span>
    </div>
    ${tvWall(v,line)}
    <section class="hd-players">
      ${chips.map(key=>`<article>
        <header>
          <span class="hd-avatar">${icon(key,25)}</span>
          <div><label>${key.toUpperCase()}</label>${v(key)}</div>
          <strong>${v(key+'Load')}<small>%</small></strong>
          <b>${icon('temp',17)}${v(key+'Temp')}<small>°C</small></b>
        </header>
        ${bar(key+'Load')}
        <div class="hd-details">
          ${[['bolt','Power','W'],['clock','Clock','MHz'],['fan','Fan','RPM']].map(([glyph,metric,unit]) =>
            `<div>${icon(glyph,17)}<b>${v(key+metric)}</b>${unit}</div>`).join('')}
        </div>
      </article>`).join('')}
    </section>
    <section class="hd-cache">
      ${memory.map(key => `<div>
        <div><label>${key.toUpperCase()}</label><b>${v(key+'Used')} <small>GB</small></b><em>${v(key+'Load')}%</em></div>
        ${bar(key+'Load')}
      </div>`).join('')}
    </section>
    <footer>${flow(api)}<i aria-hidden="true"></i></footer>`;
  });

  // Sixth Street at dusk. The shop sign, door and window fit inside a
  // central strip. Taller displays uncover the rooftop and wet pavement.
  function sixthStreet() {
    const palette = ['#2e8698','#f66738','#f7d372','#ff9376','#727098','#3d435a','#70bbaf'];
    const spines = (x,y,count,h) => repeat(count,i=> {
      const height = h - (i*7 % 5)*2;
      return `<g transform="translate(${x+i*8} ${y-height})">
        <rect width="7" height="${height}" rx="1" fill="${palette[(i*3+count)%palette.length]}"/>
        <path d="M1 4h5M1 ${height-5}h5" stroke="#ffdf99" stroke-width="2"/>
        <path d="M4 9v${height-18}" stroke="#331e34" stroke-width="2" opacity=".55"/>
      </g>`;
    });
    const stool = (x,y)=>`<g transform="translate(${x} ${y})">
      <path d="M-16 0 -21 42H-14L-9 0M16 0 21 42H14L9 0M-17 20H17V25H-17" fill="#361f29"/>
      <path d="M-23 0H23V7H-23Z" fill="#954533"/><path d="M-24 0H24V3H-24Z" fill="#faa653"/>
    </g>`;
    const covers = {
      VHS: '<circle cx="29" cy="23" r="15" fill="#ffd37a"/><path d="M3 50 26 11 23 34 45 21V63H3Z" fill="#34283b"/>',
      PLAY: '<path d="M3 26 15 15 29 39 45 5V63H3Z" fill="#172940"/><path d="M8 9 38 24 8 38Z" fill="#f6b44e"/><path d="M12 16 28 24 12 31Z" fill="#ffeeb7"/>',
      ZERO: '<circle cx="24" cy="26" r="17" fill="#2e2739"/><circle cx="24" cy="26" r="7" fill="#ed9942"/><path d="M6 43 42 7" stroke="#ffe3ab" stroke-width="4"/>',
      LOOP: '<path d="M3 4 45 44V63H3Z" fill="#38273b"/><path d="M6 12H25L15 25H42L9 41 18 30H5Z" fill="#ffc32b"/>'
    };
    const poster = (x,y,angle,colour,mark)=>`<g transform="translate(${x} ${y}) rotate(${angle})">
      <rect width="48" height="66" fill="#ffe4aa"/>
      <rect x="3" y="3" width="42" height="60" fill="${colour}"/>
      ${covers[mark]}
      <text transform="translate(5 57) skewX(-10)" font-family="Anton" font-size="14" fill="#ffe6aa">${mark}</text>
    </g>`;
    return `<svg class="rp-shop" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 720 600" preserveAspectRatio="xMidYMid slice" aria-label="六分街 Random Play 录像店">
      <defs>
        <linearGradient id="rp-sky" x2="0" y2="1">
          <stop stop-color="#17395b"/><stop offset=".52" stop-color="#876684"/><stop offset="1" stop-color="#ffaf6c"/>
        </linearGradient>
        <linearGradient id="rp-sign" x2="0.2" y2="1">
          <stop stop-color="#fff078"/><stop offset=".68" stop-color="#ffc021"/><stop offset="1" stop-color="#ec8510"/>
        </linearGradient>
        <linearGradient id="rp-house" x2="0" y2="1">
          <stop stop-color="#ffb24d"/><stop offset=".46" stop-color="#bf5432"/><stop offset="1" stop-color="#4b2133"/>
        </linearGradient>
        <linearGradient id="rp-asphalt" x2="0" y2="1">
          <stop stop-color="#78566c"/><stop offset=".6" stop-color="#35354b"/><stop offset="1" stop-color="#202e43"/>
        </linearGradient>
        <radialGradient id="rp-reflection">
          <stop stop-color="#ffd26c" stop-opacity=".75"/><stop offset="1" stop-color="#f17824" stop-opacity="0"/>
        </radialGradient>
        <radialGradient id="rp-bulb">
          <stop stop-color="#fffbd0" stop-opacity=".93"/><stop offset=".44" stop-color="#ffd541" stop-opacity=".28"/><stop offset="1" stop-color="#ffbc26" stop-opacity="0"/>
        </radialGradient>
        <pattern id="rp-bricks" width="68" height="34" patternUnits="userSpaceOnUse">
          <path fill="#7d3c36" d="M1 1h32v15H1ZM35 1h32v15H35Z"/>
          <path fill="#693339" d="M0 18H16V33H0ZM18 18H50V33H18ZM52 18H68V33H52Z"/>
          <path d="M2 2H32M36 2H66M19 19H49" stroke="#fca767" opacity=".25"/>
        </pattern>
        <clipPath id="rp-glass"><path d="M127 269H237V427H127ZM270 269H567V405H270Z"/></clipPath>
        <pattern id="rp-vents" width="6" height="6" patternUnits="userSpaceOnUse"><path d="M0 0H6V3H0Z" fill="#15172a"/></pattern>
      </defs>
      <!-- roofline, neighbouring buildings and cables -->
      <rect width="720" height="600" fill="#242337"/>
      <rect width="720" height="427" fill="url(#rp-sky)"/>
      <path d="M0 99H32V35H81V78H118V428H0Z" fill="#373951"/>
      ${repeat(9,i => `<path d="M10 ${102+i*29}h14v18H10ZM38 ${102+i*29}h13v18H38Z" fill="${i%3===0?'#ffb24b':'#1f2539'}"/>`)}
      <rect x="48" y="8" width="672" height="442" fill="#432535"/>
      <rect x="48" y="8" width="672" height="442" fill="url(#rp-bricks)"/>
      <path d="M64 0H720V24H64ZM41 113H720V128H41Z" fill="#302a38"/>
      <g fill="#212033" stroke="#161727" stroke-width="6">
        <path d="M96 27H229V106H96ZM282 27H478V106H282ZM531 27H674V106H531Z"/>
      </g>
      <path d="M102 31H169V102H102ZM288 31H358V102H288ZM541 31H664V102H541Z" fill="#f5904d"/>
      <path d="M121 80H141V102H121ZM322 68H339V102H322ZM588 82H616V102H588Z" fill="#3e2c40"/>
      <path d="M139 27V102M324 27V102M600 27V102M83 83H692M81 100H690" stroke="#2b2230" stroke-width="5"/>
      <path d="M85 32V114M249 32V114M495 32V114M694 0V430" stroke="#2c2737" stroke-width="11"/>
      ${repeat(24,i=>`<path d="M${88+i*26} 80v31" stroke="#291d29" stroke-width="3"/>`)}
      <path d="M-6 48Q226 187 647 40L729 27M18 0Q532 202 743 36M-2 77Q211 133 406 35" stroke="#15192e" stroke-width="4" fill="none"/>
      <path d="M36 0V441M70 114V449M655 5V164" stroke="#131524" stroke-width="13"/>
      <path d="M41 0V440M74 112V450M659 0V164" stroke="#94766b" stroke-width="3"/>
      <path d="M5 123H83M12 131H68" stroke="#25283e" stroke-width="6"/>
      <!-- wet pavement -->
      <path fill="url(#rp-asphalt)" d="M0 441H720V600H0Z"/>
      <ellipse cx="345" cy="476" rx="320" ry="107" fill="url(#rp-reflection)"/>
      <g stroke="#1b172b" stroke-width="2" stroke-opacity=".58">
        ${repeat(14,i=>`<path d="M${i*55} 441L${(i-6)*96+334} 592"/>`)}
        <path d="M0 466H720M0 502H720M0 552H720"/>
      </g>
      <path d="M0 527H720V531H0ZM0 548H720V550H0Z" fill="#deb4a1"/>
      <path d="M0 554H720V600H0Z" fill="#222a40"/>
      <path d="M5 573H114M240 573H364M468 573H589" stroke="#bd9379" stroke-width="7"/>
      <path d="M97 454H551L663 473H188Z" fill="#281626" opacity=".5"/>
      <!-- painted yellow storefront -->
      <path d="M84 134H615V447H84Z" fill="#512527" stroke="#221628" stroke-width="7"/>
      <path d="M91 138H606V445H91Z" fill="#ef8a18"/>
      <path d="M98 136H598V438H98Z" fill="#ffbf21"/>
      <path d="M101 248H595V271H101ZM249 273H260V433H249Z" fill="#b85d18"/>
      <path d="M108 260H250V441H108ZM255 260H580V418H255Z" fill="#292334" stroke="#ffdd58" stroke-width="5"/>
      <path d="M127 269H237V427H127ZM270 269H567V405H270Z" fill="url(#rp-house)"/>
      <!-- behind the glass: stacks of tapes, lamps, posters and a CRT -->
      <g clip-path="url(#rp-glass)">
        <path d="M120 322H575V331H120ZM120 368H575V379H120Z" fill="#412735"/>
        ${spines(122,321,14,37)}${spines(124,367,14,32)}
        ${spines(272,322,37,34)}${spines(273,368,36,35)}
        <path d="M120 379H572V410H120Z" fill="#452b31"/>
        <path d="M120 377H572V384H120Z" fill="#e98d46"/>
        ${poster(282,301,-6,'#db3a31','VHS')}
        ${poster(329,295,4,'#118ea3','PLAY')}
        ${poster(493,296,-4,'#e25f5c','ZERO')}
        <g transform="translate(385 306)">
          <rect width="99" height="71" rx="8" fill="#2e2430"/>
          <rect x="4" y="4" width="91" height="63" rx="6" fill="#fff1be"/>
          <rect x="8" y="7" width="65" height="57" rx="8" fill="#182034"/>
          <rect x="12" y="11" width="57" height="49" rx="7" fill="#169495"/>
          <path d="M13 32H67M13 38H67M13 44H67M13 50H67" stroke="#4adbd0" stroke-width="2"/>
          <path d="M32 19 55 35 32 50Z" fill="#e5ff99"/>
          <circle cx="84" cy="20" r="7" fill="#5f4041"/><circle cx="84" cy="39" r="7" fill="#5f4041"/>
          <path d="M78 52H90M78 56H90M78 60H90" stroke="#5f4041" stroke-width="2"/>
        </g>
        ${repeat(5,i=>`<ellipse cx="${173+i*88}" cy="279" rx="79" ry="66" fill="url(#rp-bulb)"/><path d="M${154+i*88} 278h38" stroke="#fffeae" stroke-width="6"/>`)}
        <path d="M132 428 217 267H240L155 428ZM281 408 368 267H398L313 408ZM336 408 420 267H428L344 408ZM488 408 573 267H589L504 408Z" fill="#e9ffe6" opacity=".21"/>
        <path class="rp-glint" d="M84 438 182 265H212L116 438Z" fill="#fffacc" opacity=".13"/>
      </g>
      <path d="M125 388H237M125 425H237M373 268V405M486 268V405" stroke="#352133" stroke-width="8"/>
      <path d="M124 390H239M376 269V406M489 269V406" stroke="#e8a953" stroke-width="2"/>
      <rect x="213" y="342" width="10" height="39" rx="5" fill="#ffdf90" stroke="#5f3030" stroke-width="3"/>
      <g transform="translate(138 312) rotate(-7)">
        <path d="M5 0 34-23 61 0" fill="none" stroke="#422137" stroke-width="3"/>
        <rect width="68" height="35" rx="7" fill="#2d2037" stroke="#fbd345" stroke-width="2"/>
        <text class="rp-neon" x="9" y="26" font-family="Anton" font-size="23" fill="#ff646c">OPEN</text>
      </g>
      <path d="M96 436H262L277 450H89ZM90 450H277L290 458H75Z" fill="#44394a" stroke="#1c1d30" stroke-width="2"/>
      <path d="M93 440H265M81 454H284" stroke="#cc9773" stroke-width="4"/>
      <!-- backlit fascia & the striped rentals awning -->
      <rect x="77" y="130" width="544" height="100" rx="6" fill="#181827" stroke="#2f1424" stroke-width="6"/>
      <rect x="85" y="136" width="528" height="84" rx="3" fill="url(#rp-sign)"/>
      <path d="M86 136H612V142H86Z" fill="#fff1ad"/>
      <path d="M100 218 153 138H177L124 218ZM462 219 518 137H564L509 219Z" fill="#fff5a1" opacity=".51"/>
      <g transform="translate(151 178) skewX(-9)">
        <circle r="34" fill="#1a1520"/><circle r="27" fill="#f57126"/>
        <path d="M-9 -18 18 0 -9 18Z" fill="#fff8cb"/>
        <path d="M-39 -9H-51M-38 0H-57M-39 9H-49" stroke="#201725" stroke-width="5"/>
      </g>
      <text transform="translate(190 201) skewX(-10)" font-family="Anton" font-size="63" textLength="355" lengthAdjust="spacingAndGlyphs" fill="#1b1822" letter-spacing="1.4">Random Play</text>
      <path d="M557 151H570V205H557ZM579 151H592V205H579Z" fill="#181921"/>
      <path d="M80 216H617L636 260V275H65V260Z" fill="#11151d"/>
      <path d="M81 216H617L630 243H70Z" fill="#363943"/>
      <path d="M82 219H616" stroke="#68524b" stroke-width="3"/>
      ${repeat(21,i=>`<path d="M${91+i*25} 220l${i-10} 22" stroke="#171b25" stroke-width="9"/>`)}
      <path d="M66 243H634M66 272H634" stroke="#ffc31b" stroke-width="3"/>
      <path d="M88 248 103 257 88 266ZM108 248H113V266H108ZM117 248H122V266H117Z" fill="#ffd249"/>
      <g fill="#fff2c0" font-family="Barlow Condensed" font-weight="800" font-size="20">
        <text x="139" y="264" letter-spacing=".5">SALES / RENTALS</text>
        <text x="312" y="264" letter-spacing=".5">VCR RENTALS</text>
        <text x="464" y="264" font-size="20">OPEN <tspan fill="#ffcb19">365</tspan> DAYS</text>
      </g>
      <path d="M287 249V266M442 249V266" stroke="#ffcf27" stroke-width="3"/>
      ${repeat(4,i=>`<g transform="translate(${126+i*149} 135)">
        <path d="M0 0V-17H-16" stroke="#17182b" stroke-width="6" fill="none"/>
        <path d="M-10-12H10L20 2H-20Z" fill="#302b38"/>
        <path d="M-17 2H17" stroke="#fff3b1" stroke-width="5"/>
        <ellipse cy="9" rx="43" ry="20" fill="url(#rp-bulb)"/>
      </g>`)}
      <!-- street number, old wall posters and an air conditioner -->
      <path d="M0 194H85M0 300H85" stroke="#232332" stroke-width="7"/>
      <g transform="translate(6 151)">
        <rect width="71" height="146" rx="8" fill="#182536"/>
        <rect x="4" y="4" width="63" height="138" rx="6" fill="#108984" stroke="#d4f6c7" stroke-width="3"/>
        <text x="35.5" text-anchor="middle" y="78" font-size="76" font-family="Anton" fill="#fffabc">6</text>
        <path d="M11 88H60" stroke="#cbf3c8" stroke-width="3"/>
        <text x="35.5" y="114" text-anchor="middle" textLength="49" lengthAdjust="spacingAndGlyphs" font-family="Barlow Condensed" font-size="26" font-weight="800" fill="#fffabc">SIXTH</text>
        <text x="35.5" y="133" text-anchor="middle" textLength="49" lengthAdjust="spacingAndGlyphs" font-family="Barlow Condensed" font-size="16" font-weight="800" letter-spacing="2" fill="#fffabc">STREET</text>
      </g>
      <rect x="625" y="143" width="106" height="70" rx="2" fill="#746168" stroke="#362337" stroke-width="5"/>
      <rect x="630" y="150" width="96" height="52" fill="url(#rp-vents)"/>
      <circle cx="664" cy="176" r="23" fill="#25283a" stroke="#998082" stroke-width="4"/>
      ${repeat(5,i=>`<path transform="rotate(${i*72} 664 176)" d="M664 176Q650 172 661 157L667 158Z" fill="#807382"/>`)}
      ${poster(638,227,-8,'#018b9d','PLAY')}
      ${poster(622,287,6,'#ff7332','VHS')}
      ${poster(665,283,-9,'#964457','LOOP')}
      <path d="M619 350H697V420H619Z" fill="#443544"/>
      <path d="M625 362H687M625 370H687M625 378H687" stroke="#191c30" stroke-width="4"/>
      <!-- shopfront props and their shadows -->
      <ellipse cx="443" cy="453" rx="170" ry="11" fill="#20182b" opacity=".8"/>
      ${stool(354,413)}${stool(415,413)}
      <g transform="translate(489 401)">
        <path d="M0 0H129V12H0Z" fill="#e09046"/>
        <path d="M6 12V53H15V12H115V53H124V12Z" fill="#3d2330"/>
        <path d="M0 5H129" stroke="#75392a" stroke-width="4"/>
        <path d="M7-26H60L56 0H12Z" fill="#fff0bc"/>
        <path d="M12-12H55" stroke="#df6e36" stroke-width="8"/>
        <g transform="translate(34 -23)" fill="#316957">
          ${repeat(8,i=>`<path transform="rotate(${i*23-80})" d="M0 0Q-17-16 0-${30+(i*11)%31}Q13-24 0 0" fill="${i%2?'#639a50':'#295d48'}"/>`)}
        </g>
        <path d="M82-25H113V0H82V-10L60-37 67-35 82-24Z" fill="#2a7672"/>
        <path d="M112-19Q133-21 113-4" fill="none" stroke="#2a7672" stroke-width="5"/>
      </g>
      <g transform="translate(269 383) skewX(-9)">
        <path d="M0 70V0H60V70Z" fill="#302136" stroke="#ffc83a" stroke-width="5"/>
        <path d="M14 14H45M12 54H39" stroke="#fff1c7" stroke-width="4"/>
        <path d="M22 23 45 34 22 46Z" fill="#ee6439"/>
      </g>
      <path d="M620 402H698V452H620Z" fill="#b47442" stroke="#4d2f31" stroke-width="3"/>
      <path d="M620 402 639 386H711L698 402Z" fill="#d99b50"/>
      <path d="M697 452 712 439V386L697 401Z" fill="#925634"/>
      <path d="M659 422V401L676 386" stroke="#f9cd7c" stroke-width="13"/>
      <path d="M629 433H647M629 440H640" stroke="#472431" stroke-width="3"/>
      <g transform="translate(35 393)">
        <ellipse cx="7" cy="59" rx="37" ry="9" fill="#252436"/>
        <path d="M-15 59H17L13 5Q12-16 0-15Q-12-15-13 5Z" fill="#bb3829" stroke="#562334" stroke-width="4"/>
        <path d="M-17 8H17M-19 52H19M-22 24H23" stroke="#79282b" stroke-width="9"/>
        <path d="M-16 5H11M-6 12V42" stroke="#fb7243" stroke-width="4"/>
      </g>
    </svg>`;
  }

  function reel() {
    return `<svg class="rp-wheel" viewBox="0 0 54 54" aria-hidden="true">
      <circle cx="27" cy="27" r="26" fill="#15151a" stroke="#66615b"/>
      <circle cx="27" cy="27" r="23" fill="#32261f" stroke="#5e5043" stroke-width="2"/>
      <g class="rp-spool">
        <circle cx="27" cy="27" r="17" fill="#e8debc" stroke="#1d1b1c" stroke-width="2"/>
        <circle cx="27" cy="27" r="12" fill="#272329"/>
        ${repeat(6,i=>`<path transform="rotate(${i*60} 27 27)" d="M24 12H30V20L27 22 24 20Z" fill="#ebdcb6"/>`)}
      </g>
    </svg>`;
  }

  Deck.define('interknot', api => {
    const {v,icon,line,bar} = api;
    return `<header>
      <span class="rp-mark"><i></i>绝区零</span>
      <b>六分街<span>录像店</span></b>
      <i class="live"></i>${v('status')}
      <time>${v('time')}</time>
    </header>
    <section class="rp-shopfront">${sixthStreet()}</section>
    <section class="rp-vcr">
      <div class="rp-rate">
        <strong>${v('gameFps')}</strong><div>${line('gameFps','bars')}FPS</div>
      </div>
      <div>帧时间<b>${v('gameFrameTime')} <small>ms</small></b></div>
      <div>1% Low<b>${v('gameFpsLow')} <small>${v('lowUnit')}</small></b></div>
    </section>
    <section class="rp-rack">
      ${chips.map((key,i)=>`<article>
        <div class="rp-label">
          <span>${i?'B':'A'}</span><b>${key.toUpperCase()}</b>${v(key)}
          <i></i><small>VHS</small>
        </div>
        <div class="rp-transport">
          ${reel()}
          <div>
            <div><strong>${v(key+'Load')}<small>%</small></strong>
            <em>${icon('temp',18)}${v(key+'Temp')}<small>°C</small></em></div>
            ${bar(key+'Load')}
          </div>
          ${reel()}
        </div>
        <div class="rp-spec">
          ${[['bolt','Power','W'],['clock','Clock','MHz'],['fan','Fan','RPM']].map(([glyph,metric,unit]) =>
            `<div>${icon(glyph,15)}<b>${v(key+metric)}</b>${unit}</div>`).join('')}
        </div>
      </article>`).join('')}
    </section>
    <section class="rp-cache">
      ${memory.map(key => `<div>
        <div><label>${key.toUpperCase()}</label> <b>${v(key+'Used')} <small>GB</small></b>
        <em>${v(key+'Load')}%</em></div>${bar(key+'Load')}
      </div>`).join('')}
    </section>
    <footer>${flow(api)}<i></i></footer>`;
  });
})();
