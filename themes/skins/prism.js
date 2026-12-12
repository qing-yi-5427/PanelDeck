(() => {
  const chips = ['cpu', 'gpu'];
  const metrics = [
    ['Temp', '温度', '°C', 'temp'],
    ['Power', '功耗', 'W', 'bolt'],
    ['Fan', '风扇', 'RPM', 'fan'],
    ['Clock', '频率', 'MHz', 'clock']
  ];
  const memory = id => id === 'cpu' ? 'ram' : 'vram';
  const both = template => chips.map(template).join('');
  const nets = ({ v, icon }) => [['down', 'netDownload'], ['up', 'netUpload']].map(([key, field]) =>
    `<div aria-label="${key === 'down' ? '下载' : '上传'}"><i>${icon(key, 17)}</i><b>${v(field)}</b><small>${v(key+'Unit')}</small></div>`).join('');
  const frames = v => `<div><small>帧时间</small><b>${v('gameFrameTime')}<em>ms</em></b></div>
    <div><small>1% Low</small><b>${v('gameFpsLow')}<em>${v('lowUnit')}</em></b></div>`;
  const stats = ({ v, icon }, id) => metrics.map(([key, label, unit, glyph]) =>
    `<div><small>${icon(glyph, 14)}${label}</small><b>${v(id + key)}<em>${unit}</em></b></div>`).join('');
  const ram = ({ v, bar }, id) => `<div class="pr-ram">
      <div><strong>${id === 'ram' ? '内存' : '显存'}</strong><b>${v(id+'Used')}<em>GB</em></b><small>${v(id+'Load')}%</small></div>
      ${bar(id+'Load')}</div>`;

  // Flower clock. A scalloped dial sweeps independently of its orbiting leaves.
  function blossom() {
    const petals = n => Array.from({ length: n }, (_, i) =>
      `<ellipse cx="100" cy="35" rx="25" ry="34" transform="rotate(${i*360/n} 100 100)"/>`).join('');
    return `<svg class="pr-blossom" viewBox="0 0 200 200" aria-hidden="true">
      <g fill="#ffbd86">
        <path d="M32 68 Q-44 -16 38 -34 Q91 -46 97 32 Z"/>
        <path d="M127 144 Q165 140 209 170 Q232 191 194 195 Q167 198 127 144Z"/>
      </g>
      <g fill="#ffcd43" class="pr-petals-alt">
        <path d="M124 69 Q194 -71 230 -18 Q258 24 124 69Z"/>
        <path d="M173 94 Q243 29 255 66 Q276 113 173 94Z"/>
      </g>
      <g class="pr-petals" fill="currentColor">${petals(13)}<circle cx="100" cy="100" r="76"/></g>
      <g fill="none" stroke="#fff8c0" stroke-width="3.5" stroke-linecap="round">
        <path d="M75 139 Q100 154 125 139"/>
        <path d="M76 62 l-5 -7 M100 56 v-10 M124 62 l5 -7"/>
      </g>
      </svg>`;
  }

  function noodle(id) {
    const curve = 'M0 6' + 'q5 -7 10 0t10 0'.repeat(32);
    return `<div class="pr-noodle"><i style="width:calc(var(--${id}Load) * 1%)">
      <svg viewBox="0 0 640 12" height="12" width="640"><path d="${curve}" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round"/></svg>
      </i></div>`;
  }

  Deck.define('material', env => {
    const { v, icon } = env;
    return `<div class="pr-bloom">
      <header>
        <div class="pr-calendar"><i class="live"></i>${v('date')}${v('weekday')}${v('status')}</div>
        <div class="pr-hour">${v('time')}</div>
        <div class="pr-flower">${blossom()}<div><b>${v('gameFps')}</b>FPS</div></div>
        <div class="pr-frame">${frames(v)}</div>
      </header>
      ${both(id => `<section class="pr-${id}">
        <div class="pr-head"><i>${icon(id,24)}</i><div><strong>${id.toUpperCase()}</strong><small>${v(id)}</small></div>
          <b>${v(id+'Load')}<em>%</em></b></div>
        ${noodle(id)}
        <div class="pr-stat">${stats(env, id)}</div>
      </section>`)}
      <div class="pr-resources">${both(id => ram(env, memory(id)))}</div>
      <footer>${nets(env)}</footer></div>`;
  });

  // The crest curves and their reflected colour stops make the silk folds.
  function gradient(id, colors, vector='0 0 1 1') {
    const [x1,y1,x2,y2] = vector.split(' ');
    return `<linearGradient id="pr-${id}" x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}">
      ${colors.split(' ').map((color,i,all) =>
        `<stop offset="${i/(all.length-1)}" stop-color="#${color}"/>`).join('')}</linearGradient>`;
  }

  function silk() {
    const folds = [
      ['a', 'dbfdff 7ad8ff 51b7ff 156fff 002898', '0 .15 .7 .65',
        'M-50 232C128 252 159 182 224 80S348 54 433 58V314H-50Z'],
      ['b', '134bea 4277f8 7ac8ff aef5ff ddfaff 9bddff 3d8aff 051cbd 010076', '.25 .65 .95 .3',
        'M44 209C195 207 161 96 275 24S365 114 424 132V312H27Z'],
      ['c', '1130a1 185af2 3683ff 68c5ff c0f4ff 2477fb 052eac', '.66 .23 .88 .02',
        'M-20 236C228 272 149 12 324 5C382 2 318 92 354 160S406 128 428 77L448 311H-10Z'],
      ['d', '091598 0041f1 1f8aff 89e1ff cdfdff 2486ff 1034bd 070b78', '.36 .76 1 .41',
        'M95 217C217 212 226 98 270 62S367 35 428 -13V304H37Z'],
      ['e', 'f1ffff 77cfff 348aff 0d26ac 050d7f 061392 1b66fc 9cecff', '.66 .22 .84 .61',
        'M44 270C217 268 229 117 362 77S389 63 423 1L411 340H51Z'],
      ['f', '132feb 0071ff 7cdcff e3ffff a1cbff 327aff 2255e9', '.19 .25 .98 .45',
        'M-37 198C140 243 204 86 301 86C389 86 283 175 421 118V312H-41Z'],
      ['g', '1247e9 0036c6 001476 0c32d7 089bff 84e6ff c3f5ff', '.36 .35 .85 .16',
        'M17 265C208 209 174 120 295 91C398 67 332 218 467 131V332H13Z'],
      ['h', 'e9f8ff c8efff 84c8ff 318bff 0838cb 010567', '.26 .09 .41 .96',
        'M-30 147C76 137 134 245 236 202S331 90 423 91V357H-27Z'],
      ['i', '176efe 004cfd 040d87 400cb3 236dff 88e2ff c7f9ff', '.59 .8 .87 .01',
        'M-29 185C242 322 291 89 441 147V350H-33Z']
    ];
    return `<svg class="pr-silk" viewBox="0 0 390 300" preserveAspectRatio="none" aria-hidden="true">
      <defs>${folds.map(([id, c, vec])=>gradient('silk'+id,c,vec)).join('')}</defs>
      ${folds.map(([id,,,d])=>`<path fill="url(#pr-silk${id})" stroke="#d4faff" stroke-width=".7" stroke-opacity=".6" d="${d}"/>`).join('')}
      </svg>`;
  }

  function dial(id) {
    return `<svg class="pr-dial" viewBox="0 0 50 50" aria-hidden="true">
      <circle cx="25" cy="25" r="21" stroke-opacity=".15"/>
      <circle cx="25" cy="25" r="21" pathLength="100" stroke-linecap="round"
        style="stroke-dasharray:var(--${id}Load) 100"/></svg>`;
  }

  Deck.define('winui', env => {
    const { v, icon, line } = env;
    return `<div class="pr-cloud">
      <header>${silk()}<div class="pr-date">${v('date')}　${v('weekday')}</div>
        <div class="pr-hour">${v('time')}</div>
        <div class="pr-status"><i class="live"></i>${v('status')}</div>
      </header>
      <section class="pr-game">
        <div class="pr-fps"><b>${v('gameFps')}</b><small>FPS</small></div>
        <div class="pr-frame">${frames(v)}</div>
        ${line('gameFps')}
      </section>
      <div class="pr-body">
        ${both(id=>`<article class="pr-${id}">
          <div class="pr-head"><b>${id.toUpperCase()}</b><small>${v(id)}</small></div>
          <div class="pr-load">${dial(id)}${icon(id,23)}<b>${v(id+'Load')}<em>%</em></b></div>
          <div class="pr-stat">${stats(env,id)}</div>
          ${ram(env,memory(id))}
        </article>`)}
      </div>
      <footer>${nets(env)}</footer>
    </div>`;
  });

  // An angular hummingbird. Each wing moves about its own shoulder.
  function flight() {
    return `<svg viewBox="0 0 260 236" aria-hidden="true" class="pr-flight">
      <defs>
        ${gradient('mint','d2fff5 63fff1 05c7ed 0655cc')}
        ${gradient('ion','02fcdb 0089ff 3630e8 700caa','.5 .1 .2 .9')}
        ${gradient('violet','b9baff 9f57fe 6307da 1a1368','.15 .64 .86 .16')}
        ${gradient('sugar','ffe7fa ff7bda fb2b9f 8c1abb','.28 .22 .83 .81')}
        ${gradient('tail','00fce7 46acff 7318db ff49b4','.05 .13 .91 .93')}
        ${gradient('beak','eafffd 03f6d2 2891fd','0 0 0 1')}
      </defs>
      <g class="pr-flakes" fill="#ff95d8">
        <path d="M19 91l18 -8 5 -10zM181 18l25 -13 -14 0zM223 151l29 -4 -18 -2z"/>
        <path fill="#24ffda" d="M24 176l50 -24 -12 10zM208 103l46 -21 -23 16zM59 71l28 -31 -8 19z"/>
        <path fill="#9465ff" d="M17 196l37 -33 -21 29zM229 127l44 -18 -11 11zM238 48l23 -23 -22 8z"/>
      </g>
      <g class="pr-backwing">
        <path fill="url(#pr-violet)" d="M85 116L111 41L176 7L149 109L116 146Z"/>
        <path fill="url(#pr-sugar)" d="M85 116L111 41L176 7Z"/>
        <path fill="#ff99e2" d="M87 111L111 41L124 35Z"/>
        <path fill="#45188e" d="M96 104L176 7L150 60Z"/>
      </g>
      <path fill="url(#pr-tail)" d="M107 135L157 117L213 211L137 156L165 204Z"/>
      <path fill="#00ddff" d="M128 145L165 204L131 157Z"/>
      <path fill="#ff87d8" d="M150 149L213 211L161 174Z"/>
      <path fill="url(#pr-violet)" d="M131 130L182 138L229 185Z"/>
      <path fill="url(#pr-sugar)" d="M83 126L101 148L160 168L141 130Z"/>
      <path fill="url(#pr-mint)" d="M8 135L68 97L105 106L124 153L89 139L63 115Z"/>
      <path fill="url(#pr-beak)" d="M8 135L62 103L76 104Z"/>
      <path fill="#c6fffb" d="M62 103L77 89L104 106L75 102Z"/>
      <path fill="#32c7ff" d="M63 115L98 111L87 138Z"/>
      <path fill="#110e35" d="M63 111L87 103L80 113Z"/>
      <circle fill="white" cx="76" cy="108" r="1.4"/>
      <g class="pr-wing">
        <path fill="url(#pr-ion)" d="M90 109L128 60L253 9L187 105L130 149Z"/>
        <path fill="url(#pr-mint)" d="M90 109L128 60L253 9Z"/>
        <path fill="#d8fff7" d="M96 102L128 60L236 16L133 65Z"/>
        <path fill="#3ff5de" d="M90 109L133 65L253 9Z"/>
        <path fill="url(#pr-ion)" d="M90 109L253 9L128 146Z"/>
        <path fill="#4467ff" d="M253 9L169 100L205 82Z"/>
        <path fill="url(#pr-violet)" d="M108 123L237 66L159 141L124 151Z"/>
        <path fill="url(#pr-sugar)" d="M126 129L237 66L175 118Z"/>
        <path fill="#ffc6fb" d="M139 124L237 66L165 113Z"/>
        <path fill="url(#pr-tail)" d="M98 115L129 150L175 117L204 115L163 146L129 159Z"/>
      </g>
    </svg>`;
  }

  Deck.define('flutter', env => {
    const {v, icon, line} = env;
    return `<div class="pr-jump">
      <header><b>${v('time')}</b><small>${v('day')}　${v('weekday')}</small>
        <div class="pr-status"><i class="live"></i>${v('status')}</div></header>
      <div class="pr-hero">
        ${flight()}
        <div class="pr-fps"><b>${v('gameFps')}</b><span>FPS</span></div>
        <div class="pr-frame">${frames(v)}</div>
      </div>
      <section>
        <div class="pr-loads">${both(id=>`<div class="pr-${id}">
          <div class="pr-head"><strong>${id.toUpperCase()}</strong><small>${v(id)}</small></div>
          <b>${v(id+'Load')}<em>%</em></b>
          ${line(id+'Load','bars')}</div>`)}
        </div>
        <div class="pr-compare">${metrics.map(([key,label,unit,glyph])=>`<div>
          <b>${v('cpu'+key)}<em>${unit}</em></b>
          <small>${icon(glyph,15)}${label}</small>
          <b>${v('gpu'+key)}<em>${unit}</em></b>
        </div>`).join('')}</div>
        <div class="pr-resources">${both(id=>ram(env,memory(id)))}</div>
      </section>
      <footer>${nets(env)}</footer>
    </div>`;
  });

  // Amber and violet caustics refract over the dial and bleed onto its edges.
  function molten() {
    return `<svg viewBox="0 0 390 390" class="pr-molten" preserveAspectRatio="none" aria-hidden="true">
      <defs>
        ${gradient('amber','301533 6f253e 9f354b f26239 ffb672 fff5cb ffc197 f77b67 dd369d 330b41 000720','.04 .16 .78 .73')}
        ${gradient('arc','260e36 a33b3a ef5839 ffa952 fff9af ffa065 f75043 641849 331033 200f30 090818','.33 .21 .45 .64')}
        ${gradient('shine','dc42c6 f76f6a fff8d6 abafed 935bf7 5634dd 260928','.03 .28 .83 .67')}
        ${gradient('iris','1d0523 4c1557 4534b2 826afe dac7ff ff9ab4 fb519b 9c1564 1f102e','.54 .32 .76 .89')}
        ${gradient('edge','432145 f9bf91 fff4d8 f68d5f e04f9a c781ff abbdff f6dbff 5b2a7a','.02 .07 .96 .65')}
        <radialGradient id="pr-darklens" cx=".42" cy=".34" r=".57">
          <stop stop-color="#190e22"/><stop offset=".48" stop-color="#1e0b27"/>
          <stop offset=".75" stop-color="#270f32" stop-opacity=".88"/>
          <stop offset=".91" stop-color="#55133a" stop-opacity=".58"/>
          <stop offset="1" stop-color="#ff67a7" stop-opacity=".1"/>
        </radialGradient>
        <radialGradient id="pr-innerlens" cx=".3" cy=".33" r=".66">
          <stop stop-color="#150919"/><stop offset=".53" stop-color="#200d20"/>
          <stop offset=".71" stop-color="#65173e"/><stop offset=".85" stop-color="#b63868"/>
          <stop offset=".96" stop-color="#9b65f3"/><stop offset="1" stop-color="#ffc1ff"/>
        </radialGradient>
        <radialGradient id="pr-glare">
          <stop stop-color="#fffed3"/><stop offset=".12" stop-color="#fff491" stop-opacity=".89"/>
          <stop offset=".38" stop-color="#ff9946" stop-opacity=".66"/><stop offset="1" stop-color="#ff5526" stop-opacity="0"/>
        </radialGradient>
      </defs>
      <g class="pr-volume">
        <path fill="url(#pr-amber)" d="M-78 71C18 184 79 -16 262 11C389 30 323 138 440 144L460 420L-60 420Z"/>
        <path fill="url(#pr-arc)" d="M-52 -21C90 193 112 -19 276 23C382 49 365 151 445 164L464 442L-60 420Z"/>
        <path fill="url(#pr-iris)" d="M20 256C105 168 252 371 304 136C316 83 332 50 399 35L427 431L-40 433Z"/>
        <path fill="url(#pr-innerlens)" d="M-5 46C108 154 117 18 218 20C309 23 270 209 415 157C330 326 69 260 -5 46Z"/>
        <path fill="url(#pr-darklens)" stroke="url(#pr-edge)" stroke-width="1.1" d="M2 72C82 116 157 -25 287 30C348 56 307 188 428 153C339 228 261 289 145 246C45 210 -32 118 2 72Z"/>
        <path fill="url(#pr-darklens)" opacity=".83" d="M13 87C114 88 144 -4 268 23C344 40 249 144 459 203C236 302 52 217 13 87Z"/>
        <path fill="url(#pr-shine)" d="M-44 104C96 71 83 211 202 248C311 282 318 58 426 93C329 81 327 304 199 256C86 217 81 79 -44 104Z"/>
        <path fill="url(#pr-amber)" d="M-25 46C26 110 105 189 169 221C249 261 282 262 304 206C241 344 98 245 -34 115Z"/>
        <path fill="url(#pr-darklens)" d="M-48 130C156 168 114 289 279 233C371 207 339 134 426 122L465 433H-43Z"/>
        <path fill="none" stroke="url(#pr-edge)" stroke-width="1.4" d="M-58 17C32 135 78 187 186 232S311 209 362 135S415 175 437 161"/>
        <path fill="none" stroke="url(#pr-edge)" stroke-width=".7" opacity=".8" d="M-38 21C62 171 185 250 264 245S366 68 435 112"/>
        <ellipse fill="url(#pr-glare)" cx="42" cy="129" rx="88" ry="116" transform="rotate(-39 42 129)"/>
        <ellipse fill="url(#pr-glare)" cx="65" cy="145" rx="24" ry="128" transform="rotate(-44 65 145)"/>
      </g>
    </svg>`;
  }

  function crystalDial(id, v) {
    const [from, to] = id==='cpu' ? ['ff8048','ffdaaa'] : ['b189ff','ffb8ea'];
    const curve = 'M20 89 A59 59 0 1 1 138 89';
    return `<div class="pr-gauge"><svg viewBox="0 0 158 108" fill="none" aria-hidden="true">
      <defs>${gradient('dial'+id,from+' '+to,'0 1 1 0')}</defs>
      <path d="${curve}" stroke="#fff" stroke-width="5" stroke-linecap="round" opacity=".16"/>
      <path d="${curve}" stroke="url(#pr-dial${id})" stroke-width="5" stroke-linecap="round" pathLength="100"
        style="stroke-dasharray:var(--${id}Load) 100"/>
      <path d="M12 89 A67 67 0 1 1 146 89" stroke="currentColor" stroke-width="4" opacity=".64"
        pathLength="100" stroke-dasharray=".42 2.07"/>
      </svg>
      <div><strong>${id.toUpperCase()}</strong><b>${v(id+'Load')}<em>%</em></b></div>
      <small>${v(id)}</small>
    </div>`;
  }

  Deck.define('glass', env => {
    const {v, icon} = env;
    return `<div class="pr-glow">
      <header>
        ${molten()}
        <div class="pr-top"><span><i class="live"></i>${v('status')}</span><span><span>${v('battery')}%</span>${icon('battery',21)}</span></div>
        <div class="pr-face"><div class="pr-date">${v('date')}　${v('weekday')}</div>
        <div class="pr-hour">${v('time')}</div></div>
        <div class="pr-game pr-pane">
          <div class="pr-fps"><b>${v('gameFps')}</b><small>FPS</small></div>
          <div class="pr-frame">${frames(v)}</div>
        </div>
      </header>
      ${both(id=>`<section class="pr-pane pr-${id}">
        ${crystalDial(id,v)}
        <div class="pr-stat">${stats(env,id)}</div>
        ${ram(env,memory(id))}
      </section>`)}
      <footer>${nets(env)}</footer>
    </div>`;
  });
})();
