// Warm-paper studio. The same reading nodes flow into two independent grids.
(() => {
  const details = [['Temp', '温度', '°C'], ['Fan', '风扇', 'RPM'], ['Clock', '频率', 'MHz']];
  const mark = `<svg viewBox="0 0 24 22" aria-hidden="true">
    <rect x="0" y="1" width="14" height="13" rx="2.5" fill="#204238"/>
    <rect x="16" y="1" width="8" height="13" rx="2.5" fill="#c65936"/>
    <rect x="0" y="16" width="8" height="5" rx="2" fill="#8d7eaa"/>
    <rect x="10" y="16" width="14" height="5" rx="2" fill="#8ea060"/>
  </svg>`;

  Deck.define('studio', ({wide, v, line, bar, icon}) => {
    const model = dev => `<header><h2>${dev.toUpperCase()}</h2><p>${v(dev)}</p></header>`;
    const stats = dev => details.map(([key, title, unit]) =>
      `<div class="co-stat"><label>${title}<small>${unit}</small></label><b>${v(dev+key)}</b></div>`).join('');
    const power = dev => `<section class="co-power co-${dev}-power">
      <h3>${dev.toUpperCase()} 功耗${icon('bolt',15)}</h3>
      <strong>${v(dev+'Power')}<small>W</small></strong>
      ${line(dev+'Power',wide?'thin':'bars')}
    </section>`;
    const memory = name => `<section class="co-memory co-${name}">
      <h3>${name.toUpperCase()}<b>${v(name+'Load')}%</b></h3>
      <strong>${v(name+'Used')}<small>GB</small></strong>
      ${bar(name+'Load')}
    </section>`;
    return `<div class="collage">
      <div class="co-meta">
        <b>${mark}曜屏</b>
        <span><i class="live"></i>${v('status')}</span>
        <span>${icon('battery',19)}<b>${v('battery')}%</b></span>
      </div>
      <div class="co-clock" role="timer">
        <strong>${v('time')}<small>:${v('sec')}</small></strong>
        <div><b>${v('weekday')}</b>${v('date')}</div>
      </div>
      <section class="co-frames" aria-label="游戏性能">
        <strong>${v('gameFps')}<small>FPS</small></strong>
        <div><label>帧时间</label><b>${v('gameFrameTime')}<small>ms</small></b></div>
        <div><label>1% Low</label><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
      </section>
      <section class="co-gpu">
        ${model('gpu')}
        <div class="co-load"><strong>${v('gpuLoad')}</strong><div><b>%</b><label>占用率</label></div></div>
        <div class="co-history">${line('gpuLoad','area')}</div>
        <div class="co-stats">${stats('gpu')}</div>
      </section>
      ${power('gpu')}${power('cpu')}
      <section class="co-cpu">
        ${model('cpu')}
        <div class="co-stats">
          <div class="co-stat"><label>占用率</label><b>${v('cpuLoad')}<small>%</small></b></div>
          ${stats('cpu')}
        </div>
      </section>
      ${memory('ram')}${memory('vram')}
      <footer>
        <div>${icon('down',17)}<label>下载</label><b>${v('netDownload')}</b><small>${v('downUnit')}</small></div>
        <div>${icon('up',17)}<label>上传</label><b>${v('netUpload')}</b><small>${v('upUnit')}</small></div>
      </footer>
    </div>`;
  });
})();
