(() => {
  const names = {classic:'经典 · 仪表盘',material:'Material · 安卓',winui:'WinUI · 微软',flutter:'Flutter · 清新卡片',glass:'macOS · 玻璃质感',editorial:'纸页 · 数据周刊',ambient:'静夜 · 桌面时钟',telemetry:'遥测 · 性能座舱',studio:'拼贴 · 硬件工作室',genshin:'风起 · 元素罗盘',starrail:'光锥 · 银河时刻',zzz:'街区 · 荧光终端',teyvat:'圣遗物 · 千岩词条',express:'星穹铁道',interknot:'六分街 · 深夜频道'};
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
  openDraft();
  document.getElementById('portrait').onclick = () => { landscape = false; fit(); };
  document.getElementById('landscape').onclick = () => { landscape = true; fit(); };
  document.getElementById('follow').onclick = follow;
  addEventListener('resize', fit); fit();
})();
