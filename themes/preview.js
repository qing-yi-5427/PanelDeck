(() => {
  const names = {"classic":"曜石双擎 · 经典仪表","material":"花时 · Material","winui":"云绸 · WinUI","flutter":"Flutter · 跃迁","petal":"Flutter · 清新卡片","glass":"macOS · 熔光","opal":"macOS · 柔光玻璃","editorial":"铅印时刻 · 数据周刊","ambient":"暮光湖畔 · 静夜","telemetry":"红线疾驰 · 遥测","studio":"拼贴 · 硬件工作室","cobalt":"钴蓝回环 · 立体拼贴","genshin":"冰之女皇 · 原神","starrail":"三月七 · 崩坏：星穹铁道","zzz":"空洞深潜 · 绝区零","teyvat":"千岩牢固 · 原神","express":"卡芙卡 · 崩坏：星穹铁道","interknot":"六分街 · 绝区零"};
  const query = new URLSearchParams(location.search), frame = document.getElementById('panel-frame');
  const device = document.getElementById('device'), mode = document.getElementById('mode');
  const requested = query.get('theme');
  let landscape = query.get('orientation') === 'landscape';
  function fit() {
    const main = document.querySelector('main');
    const availableWidth = Math.max(1, main.clientWidth - 56);
    const chrome = document.querySelector('header').offsetHeight + document.querySelector('footer').offsetHeight;
    const availableHeight = Math.max(180, innerHeight - chrome - 56);
    const ratio = landscape ? 2608 / 1200 : 1200 / 2608;
    const width = Math.min(availableWidth, availableHeight * ratio);
    device.style.width = width + 'px'; device.style.height = width / ratio + 'px';
    document.getElementById('portrait').setAttribute('aria-pressed', String(!landscape));
    document.getElementById('landscape').setAttribute('aria-pressed', String(landscape));
  }
  let following = false;
  function follow() { following = true; frame.src = '/'; mode.textContent = '跟随已保存主题 · 与手机同步'; }
  async function openDraft() {
    let name = Object.hasOwn(names, requested) && names[requested];
    if (!name && /^[a-z][a-z0-9-]{0,39}$/.test(requested || '')) {
      try {
        const response = await fetch('/api/themes', {cache:'no-store'});
        if (response.ok) name = (await response.json()).find(pack => pack.id === requested)?.name;
      } catch { /* Use the saved theme when the catalog is unavailable. */ }
    }
    if (following) return;
    if (!name) { follow(); return; }
    frame.src = '/#theme=' + requested;
    mode.textContent = name + ' · 仅预览，尚未保存';
  }
  const layout = document.getElementById('layout'), edges = document.getElementById('edges');
  function showLayout() {
    const side = landscape || !edges.value ? edges.value : 'top';
    device.dataset.camera = side;
    const panel = frame.contentWindow;
    if (!panel?.PanelDeck) return;
    panel.PanelDeck.setDisplayGeometry(panel.Deck.k90Geometry(side));
    panel.PanelDeck.setLayout(layout.value);
  }
  frame.addEventListener('load', showLayout);
  edges.onchange = layout.onchange = () => { landscape = true; fit(); showLayout(); };
  openDraft();
  document.getElementById('portrait').onclick = () => { landscape = false; fit(); showLayout(); };
  document.getElementById('landscape').onclick = () => { landscape = true; fit(); showLayout(); };
  document.getElementById('follow').onclick = follow;
  addEventListener('resize', fit); fit();
})();
