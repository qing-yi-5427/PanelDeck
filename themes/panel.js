(() => {
  const panel = document.getElementById('panel');
  const themes = ['classic', 'material', 'winui', 'flutter', 'petal', 'glass', 'opal', 'editorial', 'ambient', 'telemetry', 'studio', 'cobalt', 'genshin', 'starrail', 'zzz', 'teyvat', 'express', 'interknot'];
  const dashboardThemes = ['classic', 'material', 'winui', 'flutter', 'petal', 'glass', 'opal', 'cobalt'];
  // Earlier copies of these five palette packs predate the shared wide grid.
  const dashboardPacks = ['pd-classic', 'pd-material', 'pd-winui', 'pd-flutter', 'pd-glass'];
  // Cached packs use the light DOM even on recent Android WebViews. Pick
  // a layout that follows the pack's artwork without replacing installed CSS.
  const packDesigns={
    classic:'gauge',material:'studio',winui:'ledger',flutter:'studio',glass:'dusk',
    editorial:'ledger',studio:'studio',ambient:'dusk',telemetry:'console',
    genshin:'ledger',starrail:'gauge',zzz:'console',teyvat:'ledger',
    express:'dusk',interknot:'console',cobalt:'gauge',petal:'studio',opal:'dusk'
  };
  let packs = new Map(), packLink, requestedTheme = 'classic';
  let layout = 'full';
  let display = null;
  const fit = () => {
    // A fixed origin avoids the unscaled canvas affecting percentage centering.
    // visualViewport also covers a WebView with page zoom or a resized keyboard.
    const viewport = window.visualViewport;
    const width = Math.max(1, viewport?.width || innerWidth);
    const availableHeight = Math.max(1, viewport?.height || innerHeight);
    const id = document.body.dataset?.theme;
    if (document.body.dataset) {
      if (width > availableHeight && layout !== 'full') document.body.dataset.focus = layout;
      else delete document.body.dataset.focus;
    }
    const dashboard = dashboardThemes.includes(id) || dashboardPacks.includes(id);
    const landscape = width > availableHeight && (dashboard || themes.includes(id) || packs.get(id)?.landscape);
    document.body.classList[dashboard ? 'add' : 'remove']('dashboard');
    // Keep the minimum row height. On wider phones give the extra space to
    // the grid columns instead of centering a 2000 x 1040 rectangle.
    const baseWidth = landscape ? Math.max(2000, 1040 * width / availableHeight) : 1200;
    const baseHeight = landscape ? baseWidth * availableHeight / width :
      Math.max(2200, Math.min(3200, baseWidth * availableHeight / width));
    // Imported CSS uses fixed minimum card heights. Extend both axes uniformly
    // so the new information area does not consume those minimums.
    const height = landscape ? baseHeight * 1.25 : Math.max(2750, baseHeight * 1.08);
    const canvasWidth = baseWidth * height / baseHeight;
    const extraHeight = landscape ? height - baseHeight : 550;
    const design = packDesigns[id?.replace(/^pd-/, '')];
    const compactFace = design && window.CSS?.supports('selector(&)') && window.CSS.supports('selector(:has(*))');
    const reserve = extraHeight + (landscape ? 100 : 144);
    const reduction = compactFace ? (landscape ? 32 : design==='console' ? 68 : 58) : 0;
    panel.style.setProperty('--footer-height', (reserve - reduction) + 'px');
    if (companion) companion.dataset.design = compactFace ? design : '';
    panel.style.setProperty('--status-size', Math.min((canvasWidth - 130) / (landscape ? 55 : 24),
      (extraHeight + (landscape ? 24 : 68)) * 16 / (landscape ? 108 : 198)) + 'px');
    companion?.classList.toggle('wide', landscape);
    companion?.classList.toggle('tall', !landscape);
    const scale = Math.min(width / canvasWidth, availableHeight / height);
    const left = (viewport?.offsetLeft || 0) + (width - canvasWidth * scale) / 2;
    const top = (viewport?.offsetTop || 0) + (availableHeight - height * scale) / 2;
    panel.style.width = `${canvasWidth}px`;
    panel.style.height = `${height}px`;
    panel.style.transform = `translate(${left}px,${top}px) scale(${scale})`;
    window.Deck?.fitEdges(panel,display);
    document.body.classList[!landscape && height - extraHeight < 2400 ? 'add' : 'remove']('compact');
    document.body.classList[landscape ? 'add' : 'remove']('landscape');
    const scene=document.body.dataset?.focus || (themes.includes(id) ? id : null);
    window.Instruments?.fit(scene,width,availableHeight,viewport?.offsetLeft||0,viewport?.offsetTop||0,display);
  };
  addEventListener('resize', fit);
  window.visualViewport?.addEventListener('resize', fit);
  window.visualViewport?.addEventListener('scroll', fit);
  let staleAfter = 20000, sampleTimestamp = 0;
  let paused = false, connected = false, receivedAt = 0, sampleAge = 0, waiting = false, poll;
  const el = id => document.getElementById(id);
  const metrics = Array.from(document.querySelectorAll('[data-key]'));
  const put = (node, value) => { if (node.textContent !== value) node.textContent = value; };
  const title = (node, value) => { if (node.title !== value) node.title = value; };
  function availability(node, available) {
    const value = String(available);
    if (node.dataset.available !== value) node.dataset.available = value;
  }
  function gauges(cpu, gpu, ram, vram) {
    for (const [id, value] of [['cpu-ring',cpu],['gpu-ring',gpu]]) {
      const style = el(id).style;
      if (style.getPropertyValue?.('--value') !== String(value)) style.setProperty('--value', value);
    }
    for (const [id, value] of [['ram-bar',ram],['vram-bar',vram]]) {
      if (el(id).style.width !== value + '%') el(id).style.width = value + '%';
    }
  }
  function formatRate(value) {
    if (!Number.isFinite(value) || value < 0) return ['—','B/s'];
    const units = ['B/s','KB/s','MB/s','GB/s'];
    let scaled = value, unit = 0;
    while (scaled >= 1000 && unit < units.length - 1) { scaled /= 1000; unit++; }
    if (unit > 0 && Number(scaled.toFixed(1)) >= 1000 && unit < units.length - 1) { scaled /= 1000; unit++; }
    return [scaled.toFixed(unit === 0 ? 0 : 1),units[unit]];
  }
  const focus = el('focus');
  // Imported packs retain the light DOM contract, including the original
  // status and network fields. Mirror this row in old WebView focus layouts.
  const companion = document.querySelector?.('footer .companion');
  if (companion) {
    companion.innerHTML = window.Deck.status;
    const clone = companion.cloneNode(true);
    clone.classList.add('wide');
    focus.append(clone);
  }
  const forecasts = companion ? [...document.querySelectorAll('.companion')].map(window.Deck.forecastClock) : [];
  const extraFields = companion ? [...document.querySelectorAll('.companion [data-k]')] : [];
  const fiveHours = companion ? [...document.querySelectorAll('.companion .deck-five')] : [];
  function showCompanion(reading) {
    if (!companion) return;
    const now = new Date();
    for (const forecast of forecasts) forecast.update(reading, now);
    const extra = window.Deck?.statusValues?.(reading || {}, !reading) || {};
    for (const field of extraFields) {
      const key = field.dataset.k;
      const v = extra[key];
      const value = String(v ?? '—');
      if (field.textContent === value) continue;
      put(field, value);
      availability(field, v != null);
      if (key.endsWith('Battery')) field.parentElement.style.setProperty('--charge', (v ?? 0) + '%');
      if (key.endsWith('Remaining')) field.parentElement.style.setProperty('--' + key, v ?? 0);
    }
    for (const row of fiveHours) {
      row.hidden = extra.codexFiveHourRemaining == null;
      row.parentElement.classList.toggle('dual', !row.hidden);
    }
  }
  const mirror = Array.from(focus?.querySelectorAll?.('[data-metric]') || [])
    .map(node => [node,metrics.find(m => m.dataset.key === node.dataset.metric)]);
  let levelText = '';
  function syncFocus() {
    window.Instruments?.sync();
    if (!document.body.dataset?.focus) return;
    const live = el('freshness').textContent === 'LIVE';
    if (focus.dataset.live !== String(live)) focus.dataset.live = String(live);
    put(el('focus-mode'), layout === 'clock' ? '桌面' : '游戏');
    put(el('focus-state'), live ? '电脑已连接' : !connected ? '电脑已断开' : waiting ? '等待首次采样' : '等待新采样');
    put(el('focus-phone'), levelText);
    for (const [node,src] of mirror) {
      put(node,src.textContent);
      const key = node.dataset.metric;
      if (key === 'gameFps') {
        const long = String(src.textContent.length > 3);
        if (node.dataset.long !== long) node.dataset.long = long;
      }
      if (key.endsWith('Load')) {
        const style = el('focus-' + key).style;
        const scale = 'scaleX(' + Math.max(0,Math.min(1, Number(src.textContent) / 100 || 0)) + ')';
        if (style.transform !== scale) style.transform = scale;
      }
    }
    put(el('focus-source'), el('fps-source').textContent || '显示帧率');
    put(el('focus-low'), el('fps-low-window').textContent === '统计中' ? '统计中' : 'FPS');
    put(el('focus-down'),el('download-unit').textContent);
    put(el('focus-up'),el('upload-unit').textContent);
  }
  function tick() {
    if (paused) return;
    const d = new Date();
    window.Instruments?.clock(d);
    if (companion && !document.body.classList.contains('deck-active')) {
      for (const forecast of forecasts) forecast.tick(d);
    }
    const pad = n => String(n).padStart(2, '0');
    if (document.body.dataset?.focus) {
      const hm = pad(d.getHours()) + ':' + pad(d.getMinutes());
      put(el('focus-time'),hm);
      put(el('focus-hm'),hm);
      put(el('focus-day'),(d.getMonth()+1) + ' 月 ' + d.getDate() + ' 日　星期' + '日一二三四五六'[d.getDay()]);
    }
    const clock = el('clock');
    if (clock.firstChild) put(clock.firstChild, `${pad(d.getHours())}:${pad(d.getMinutes())}`);
    if (clock.lastElementChild) put(clock.lastElementChild, ':' + pad(d.getSeconds()));
    put(el('date'), `${d.getFullYear()} / ${pad(d.getMonth()+1)} / ${pad(d.getDate())}`);
    put(el('weekday'), ['SUNDAY','MONDAY','TUESDAY','WEDNESDAY','THURSDAY','FRIDAY','SATURDAY'][d.getDay()]);
    if (connected && performance.now() - receivedAt > 12000) window.PanelDeck.offline();
    else if (connected && !waiting && sampleAge + performance.now() - receivedAt > staleAfter) staleSample();
  }
  function staleSample() {
    clearReadings('等待新采样');
    put(el('freshness'), '等待新采样');
    put(el('reason'), '上次采样在 ' + Math.floor((sampleAge + performance.now() - receivedAt) / 1000) + ' 秒前');
    put(el('status'), '●  已连接 · 硬件数据暂未更新');
    syncFocus();
  }
  function clearReadings(reason) {
    window.Instruments?.reset();
    showCompanion(null);
    if (!document.body.classList.contains?.('stale')) document.body.classList.add('stale');
    for (const node of metrics) {
      put(node, '—'); availability(node, false); title(node, reason);
      if (node.dataset.format === 'rate') put(el(node.dataset.unit), 'B/s');
    }
    put(el('fps-low-window'), '30s');
    put(el('fps-source'), reason); title(el('fps-source'), reason);
    gauges(0, 0, 0, 0);
  }
  window.PanelDeck = {
    setDisplayGeometry(value) {
      display = value && Number.isFinite(value.width) && Number.isFinite(value.height) &&
        value.width > 0 && value.height > 0 && Array.isArray(value.cutouts) ? value : null;
      fit();
    },
    setLayout(id) {
      layout = ['clock','game'].includes(id) ? id : 'full';
      fit(); tick(); syncFocus();
      return layout;
    },
    setThemePacks(entries) {
      if (!Array.isArray(entries)) return;
      const next = new Map();
      for (const pack of entries) {
        if (!pack || !/^[a-z][a-z0-9-]{0,39}$/.test(pack.id) || themes.includes(pack.id)) continue;
        const stylesheet = location.protocol === 'file:' ? pack.stylesheet :
          '/theme-packs/' + pack.id + '/theme.css?v=' + encodeURIComponent(pack.version);
        if (typeof stylesheet === 'string' && stylesheet) next.set(pack.id, {stylesheet, landscape:pack.landscape === true});
      }
      packs = next;
      this.setTheme(requestedTheme);
    },
    setTheme(id) {
      requestedTheme = id;
      const pack = packs.get(id);
      const theme = pack || themes.includes(id) ? id : 'classic';
      if (packLink && packLink.getAttribute('href') !== pack?.stylesheet) {
        packLink.remove();
        packLink = null;
      }
      if (pack && !packLink) {
        packLink = document.createElement('link');
        packLink.rel = 'stylesheet';
        packLink.href = pack.stylesheet;
        document.head.append(packLink);
      }
      if (document.body.dataset) document.body.dataset.theme = theme;
      fit();
      return theme;
    },
    update(data) {
      // File-based Android previews are owned by the app. Browser drafts with
      // an explicit hash stay isolated from the saved, synchronised theme.
      if (location.protocol !== 'file:' && !/(?:^#|&)theme=/.test(location.hash || '') && data.panelTheme && requestedTheme !== data.panelTheme) {
        window.PanelDeck.setTheme(data.panelTheme);
      }
      const now = performance.now();
      const age = Math.max(0, Number(data.sampleAgeMs) || 0);
      // A keepalive can carry the previous sample. Advance its age monotonically.
      sampleAge = connected && data.timestamp > 0 && sampleTimestamp === data.timestamp ?
        Math.max(age, sampleAge + now - receivedAt) : age;
      sampleTimestamp = data.timestamp;
      staleAfter = Math.max(20000, Math.min(122000, Number(data.staleAfterMs) || 20000));
      connected = true; receivedAt = now;
      if (el('status').className) el('status').className = '';
      put(el('cpu-name'), data.cpu); put(el('gpu-name'), data.gpu);
      waiting = data.timestamp === 0 || sampleAge >= Number.MAX_SAFE_INTEGER;
      if (waiting) {
        clearReadings('等待首次采样');
        put(el('status'), '●  已连接 · 等待首次采样');
        put(el('reason'), '请确认电脑端采集状态');
        put(el('freshness'), '等待数据'); syncFocus();
        return;
      }
      if (sampleAge > staleAfter) return staleSample();
      if (document.body.classList.contains?.('stale')) document.body.classList.remove('stale');
      put(el('status'), '●  电脑已连接');
      put(el('reason'), data.screen.reason);
      put(el('freshness'), 'LIVE');
      put(el('cpu-fan-label'), 'FAN 1');
      for (const node of metrics) {
        const metric = data.metrics[node.dataset.key];
        availability(node, Number.isFinite(metric?.value) && (node.dataset.format !== 'rate' || metric.value >= 0));
        if (node.dataset.format === 'rate') {
          const [value,unit] = formatRate(metric?.value);
          put(node, value); put(el(node.dataset.unit), unit);
        } else put(node, metric && Number.isFinite(metric.value) ? metric.value.toFixed(Number(node.dataset.decimals || 0)) : '—');
        title(node, metric?.source || '暂不可用');
      }
      put(el('fps-source'), data.metrics.gameFps?.source || '当前电脑版本未提供帧率');
      title(el('fps-source'), el('fps-source').textContent);
      const low = data.metrics.gameFpsLow;
      put(el('fps-low-window'), low && !Number.isFinite(low.value) && Number.isFinite(data.metrics.gameFps?.value) ? '统计中' : '30s');
      const value = key => Math.max(0, Math.min(100, data.metrics[key]?.value || 0));
      gauges(value('cpuLoad'), value('gpuLoad'), value('ramLoad'), value('vramLoad'));
      showCompanion(data.companion);
      window.Instruments?.record(data);
      syncFocus();
    },
    offline() {
      connected = false;
      clearReadings('电脑已断开');
      if (el('status').className !== 'offline') el('status').className = 'offline';
      put(el('status'), '○  电脑连接已中断'); put(el('freshness'), '数据已过期');
      put(el('reason'), '正在重连 · 请检查电脑和网络'); syncFocus();
    },
    pause(value) {
      if (value === paused) return;
      paused=value;
      window.Instruments?.pause(value);
      if (focus?.dataset) focus.dataset.paused = String(value);
      if (!value) tick();
    },
    battery(level, charging) {
      window.Instruments?.phone(level,charging);
      levelText = level + '%' + (charging ? ' ⚡' : '');
      put(el('phone'), 'PHONE ' + levelText);
      if (document.body.dataset?.focus) put(el('focus-phone'),levelText);
    }
  };
  const applyThemeHash = () => window.PanelDeck.setTheme((String(location.hash || '').match(/(?:^#|&)theme=([^&]+)/) || [])[1]);
  addEventListener('hashchange', applyThemeHash);
  addEventListener('resize', () => { tick(); syncFocus(); });
  applyThemeHash();
  tick(); setInterval(tick, 1000);
  if (location.protocol !== 'file:') {
    let catalogTag;
    const refreshPacks = async () => {
      try {
        const response = await fetch('/api/themes', {cache:'no-store', headers:catalogTag ? {'If-None-Match':catalogTag} : {}});
        if (response.ok) {
          window.PanelDeck.setThemePacks(await response.json());
          catalogTag = response.headers.get('etag');
        }
      } catch { /* Keep the last catalog while the PC is reconnecting. */ }
      finally { setTimeout(refreshPacks, document.hidden ? 60000 : 10000); }
    };
    refreshPacks();
    const fetchData = async () => { try { const r = await fetch('/api/preview', {cache:'no-store'}); if (!r.ok) throw Error(); window.PanelDeck.update(await r.json()); } catch { window.PanelDeck.offline(); } finally { poll = setTimeout(fetchData, document.hidden ? 15000 : 1000); } };
    fetchData();
  }
})();
