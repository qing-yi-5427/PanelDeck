// Flutter · 清新卡片. The paper plane and its trail are decorative.
// Only the coloured traces in the two hardware cards represent samples.
(() => {
  const readings = [
    ['Temp','温度','°C','temp'], ['Power','功耗','W','bolt'],
    ['Clock','频率','MHz','clock'], ['Fan','风扇','RPM','fan']
  ];

  function flight() {
    return `<svg class="pf-horizon" viewBox="0 0 390 76" preserveAspectRatio="none" aria-hidden="true">
      <path fill="#fff" opacity=".46" d="M0 29Q28 27 36 49Q49 40 71 50Q84 34 104 44Q138 24 167 59L219 63Q237 40 278 44Q294 13 330 23Q346 8 366 17Q377 3 390 3V76H0Z"/>
      <path fill="#fff" opacity=".78" d="M0 49Q16 33 39 49Q63 42 79 65Q94 45 129 56Q147 45 172 64Q188 54 223 64Q243 50 277 64Q294 32 324 43Q348 33 359 39Q382 28 390 33V76H0Z"/>
    </svg>
    <svg class="pf-sky" viewBox="0 0 232 180" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="pf-sun" x2=".35" y2="1">
          <stop stop-color="#ffb946"/><stop offset="1" stop-color="#ffeaa1"/>
        </linearGradient>
        <linearGradient id="pf-wing" x2=".9" y2=".8">
          <stop stop-color="#3473ff"/><stop offset=".56" stop-color="#16b7fa"/><stop offset="1" stop-color="#61e8f5"/>
        </linearGradient>
        <linearGradient id="pf-fold" x2=".8" y2=".3">
          <stop stop-color="#0b46ce"/><stop offset="1" stop-color="#2478fe"/>
        </linearGradient>
        <linearGradient id="pf-far" x2="1" y2=".25">
          <stop stop-color="#49e6c1"/><stop offset="1" stop-color="#13a6ee"/>
        </linearGradient>
        <g id="pf-cloud">
          <path d="M0 29a12 12 0 0 1 15-11 18 18 0 0 1 34-5 15 15 0 0 1 20 16Z" fill="white"/>
          <path d="M6 33h31m8 0h9" stroke="white" stroke-width="2.3" stroke-linecap="round"/>
        </g>
      </defs>
      <circle cx="140" cy="70" r="58" fill="url(#pf-sun)"/>
      <g stroke="#ffae32" stroke-width="4" stroke-linecap="round">
        <path d="M88 26l-6-5M101 14l-3-7M73 41l-7-2"/>
      </g>
      <use href="#pf-cloud" x="160" y="68"/>
      <use href="#pf-cloud" transform="translate(17 19) scale(.63)"/>
      <path d="M-37 155C15 192 83 133 53 121S34 176 109 104" stroke="#418bdc" stroke-width="2" stroke-linecap="round" stroke-dasharray="3 6"/>
      <g class="pf-plane">
        <path d="M12 86 213 28 88 107Z" fill="url(#pf-far)"/>
        <path d="M12 86 213 28 59 99Z" fill="#defffa" opacity=".28"/>
        <path d="M88 107 213 28 98 147Z" fill="#4781ed"/>
        <path d="M98 147 213 28 139 122Z" fill="#2245a8"/>
        <path d="M12 86 213 28 88 107Z" stroke="#b5ffef" stroke-width=".9" stroke-linejoin="round"/>
        <path d="M103 113 213 28 180 152Z" fill="url(#pf-wing)"/>
        <path d="M103 113 213 28 121 122 98 147Z" fill="url(#pf-fold)"/>
        <path d="M103 113 213 28 180 152Z" stroke="#ddfaff" stroke-width="1.2" stroke-linejoin="round"/>
        <path d="M161 142 193 97 180 152Z" fill="#1e65ff" fill-opacity=".32"/>
        <path d="M203 75 198 93" stroke="white" stroke-opacity=".7" stroke-width="2"/>
      </g>
      <g stroke-linecap="round" stroke-width="3">
        <path d="M4 106l30-9m-17 16 11-3m73 54 33-17" stroke="#6fb7ff"/>
        <path d="M204 120l13-5m-4 10 11-4" stroke="#32c4b0"/>
      </g>
      <use href="#pf-cloud" transform="translate(143 139) scale(.7)"/>
    </svg>`;
  }

  Deck.define('petal', ({v, line, icon}) => {
    const card = id => `<section class="pf-device pf-${id}">
      <header><h2>${id.toUpperCase()}</h2><p>${v(id)}</p></header>
      <div class="pf-load">
        <strong>${v(id+'Load')}<small>%</small></strong>
        <div class="pf-trace">${line(id+'Load')}</div>
      </div>
      <div class="pf-list">
        ${readings.map(([key,label,unit,glyph]) => `<div>
          <label>${icon(glyph,16)}${label}</label>
          <b>${v(id+key)}<small>${unit}</small></b>
        </div>`).join('')}
      </div>
    </section>`;
    const memory = id => `<section class="pf-memory pf-${id}">
      <div><h3>${id.toUpperCase()}</h3><b>${v(id+'Used')}<small>GB</small></b></div>
      <div class="pf-ring">
        <svg viewBox="0 0 56 56" fill="none" stroke="currentColor" stroke-width="5" aria-hidden="true">
          <circle cx="28" cy="28" r="24" opacity=".14"/>
          <circle cx="28" cy="28" r="24" pathLength="100" transform="rotate(-90 28 28)" stroke-linecap="round"
            style="stroke-dasharray:var(--${id}Load) 100"/>
        </svg>
        <strong>${v(id+'Load')}<small>%</small></strong>
      </div>
    </section>`;
    return `<div class="pf-page">
      <header class="pf-top">
        <div class="pf-meta">
          <span><i class="live"></i>${v('status')}</span>
          <span>${icon('battery',19)}<b>${v('battery')}%</b></span>
        </div>
        <div class="pf-clock">
          <strong>${v('time')}</strong>
          <div>${v('date')}${v('weekday')}</div>
        </div>
        ${flight()}
      </header>
      <section class="pf-frames">
        <div><label>FPS</label><strong>${v('gameFps')}</strong></div>
        <div><label>帧时间</label><b>${v('gameFrameTime')}<small>ms</small></b></div>
        <div><label>1% Low</label><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
      </section>
      ${card('cpu')}${card('gpu')}${memory('ram')}${memory('vram')}
      <footer>
        <div><label>${icon('down',17)}<span>下载</span></label><b>${v('netDownload')}<small>${v('downUnit')}</small></b></div>
        <div><label>${icon('up',17)}<span>上传</span></label><b>${v('netUpload')}<small>${v('upUnit')}</small></b></div>
      </footer>
    </div>`;
  });
})();
