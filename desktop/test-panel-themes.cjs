const fs = require('fs'), vm = require('vm'), assert = require('assert/strict'), path = require('path');
const source = fs.readFileSync(path.join(__dirname, '../themes/panel.js'), 'utf8');
const html = fs.readFileSync(path.join(__dirname, '../themes/index.html'), 'utf8');
const root = path.join(__dirname, '../themes');
const read = name => fs.readFileSync(path.join(root, name), 'utf8');
const styles = markup => [...markup.matchAll(/<link rel="stylesheet" href="([^"]+)"/g)].map(m => m[1]);
const [head, body] = html.split('</head>');
// The original CSS-only renderer stays static. Fonts and the shadow tree have
// a separate, bundled-only asset contract below.
const css = styles(head).filter(name => name !== 'fonts.css').map(read).join('\n');
const themeContract = fs.readFileSync(path.join(__dirname, '../app/src/main/java/com/paneldeck/aida/PanelTheme.java'), 'utf8');
const themes = themeContract.match(/String\[\] IDS = \{([^}]+)\}/)[1].match(/"[^"]+"/g).map(value => JSON.parse(value));
const catalog = require('./theme-catalog.json');
const dashboards = catalog.filter(theme => theme.dashboard).map(theme => theme.id);
let checks = 0;
assert.deepEqual(catalog.map(theme => theme.id), themes); checks++;
function equal(actual, expected) { assert.equal(actual, expected); checks++; }
function boot(hash, width = 1200, height = 2608, visualViewport = undefined) {
  const nodes = new Map(), classes = new Set();
  const node = id => {
    if (!nodes.has(id)) nodes.set(id, { setAttribute(key, value) { this[key] = value; }, dataset: {}, style: {setProperty() {}}, classList: {add: x => classes.add(x), remove: x => classes.delete(x)} });
    return nodes.get(id);
  };
  const context = { document: { createElement: () => ({}), head: {append() {}}, getElementById: node, querySelectorAll: () => [], body: node('body') },
    window: {visualViewport}, performance: {now: () => 100}, Date, innerWidth: width, innerHeight: height,
    addEventListener() {}, setInterval() {}, location: {protocol: 'file:', hash} };
  vm.runInNewContext(source, context);
  return { api: context.window.PanelDeck, node, classes };
}
for (const theme of themes) {
  const {api, node} = boot(`#theme=${theme}`);
  equal(node('body').dataset.theme, theme);
  equal(api.setTheme('unknown'), 'classic');
  equal(node('body').dataset.theme, 'classic');
  equal(api.setTheme(theme), theme);
  api.update({cpu: 'CPU', gpu: 'GPU', screen: {reason: '在线'}, metrics: {cpuFan: {value: 2300, label: 'CPU FAN · 暂定'}}});
  equal(node('cpu-fan-label').textContent, 'FAN 1');
  api.offline(); api.pause(true); api.pause(false); api.battery(82, true);
  equal(node('body').dataset.theme, theme);
  equal(node('phone').textContent, 'PHONE 82% ⚡');
  assert.ok(css.includes(`[data-theme="${theme}"]`)); checks++;
}
for (const hash of ['', '#theme=__proto__', '#theme=glass%22%3E', '#theme=constructor', '#theme=Material'])
  equal(boot(hash).node('body').dataset.theme, 'classic');
const short = boot('#theme=winui', 1080, 1920);
equal(short.classes.has('compact'), true);
equal(short.node('panel').style.height, '2750px');
equal(boot('#theme=glass', 1200, 3000).node('panel').style.height, '3240px');
assert.ok(html.includes('id="cpu-fan-label">FAN 1</label>')); checks++;
const cssWithoutBundledArt = css.replace(/url\((['"]?)game-(?:express|teyvat|interknot)-art\.webp\1\)/g, '');
assert.ok(!/(?:https?:\/\/|@import|url\()/i.test(cssWithoutBundledArt)); checks++;
const staticCss = css.replace('transition:transform 180ms ease-out','').replace('transition:color 160ms ease-out','');
assert.ok(!/(?:backdrop-filter\s*:|animation\s*:|transition\s*:)/i.test(staticCss)); checks++;
equal(styles(head).includes('fonts.css'), true);
equal(styles(body).includes('deck.css'), true);
for (const name of ['fonts.css', ...styles(body)]) {
  assert.match(name, /^(?:skins\/)?[\w-]+\.css$/); checks++;
  const plain = read(name).replace(/url\((?:"([^"]+)"|'([^']+)'|([^\s)]+))\)/gi, (_, quoted, single, bare) => {
    const src = quoted || single || bare;
    if (src.startsWith('data:image/svg+xml,')) {
      // The printed-paper texture is a self-contained SVG filter.
      const svg = decodeURIComponent(src).replace('http://www.w3.org/2000/svg', '');
      assert.doesNotMatch(svg, /https?:|\/\/|@import|href\s*=|url\((?!#)/i, name); checks++;
    } else {
      const file = path.posix.join(path.posix.dirname(name), src);
      assert.match(file, /^(?:assets\/[\w.-]+\.(?:woff2|png|webp|jpg)|game-(?:express|teyvat|interknot)-art\.webp)$/, name); checks++;
      equal(fs.statSync(path.join(root, file)).isFile(), true);
    }
    return '';
  });
  assert.doesNotMatch(plain, /https?:\/\/|@import|url\(/i, name); checks++;
}
assert.match(read('deck.css'), /prefers-reduced-motion\s*:\s*reduce/); checks++;
assert.match(read('deck.css'), /\.paused [^{]*\{[^}]*animation-play-state\s*:\s*paused/); checks++;

// Execute the same renderer registrations as the phone without a browser.
// Verify both layout branches against the keys that feed the live bridge.
const runtime = vm.createContext({});
runtime.window = runtime;
for (const [, file] of html.matchAll(/<script src="(deck\.js|skins\/[\w-]+\.js)"/g))
  vm.runInContext(read(file), runtime, {filename:file});
const screen = {style:{}}, panel = {dataset:{}, style:{setProperty(){}}, querySelector:()=>({}), querySelectorAll: () => []};
const deck = runtime.Deck.create(screen, panel);
const remaining=(used,offline=false)=>runtime.Deck.statusValues({codexWeeklyUsed:used,codexFiveHourUsed:used},offline);
for(const [used,left] of [[53,47],[0,100],[100,0],[42.5,58],['83',17],[-1,undefined],[101,undefined],
    [null,undefined],['',undefined],[NaN,undefined],[undefined,undefined]]) {
  equal(remaining(used).codexWeeklyRemaining,left);
  equal(remaining(used).codexFiveHourRemaining,left);
}
equal(remaining(0,true).codexWeeklyRemaining,undefined);
equal(remaining(100,true).codexFiveHourRemaining,undefined);
const keys = [...html.matchAll(/data-key="([^"]+)"/g)].map(m => m[1]);
equal(new Set(keys).size, 19);
const clock = ['cpuLoad','cpuTemp','gpuLoad','gpuTemp','ramLoad','ramUsed'];
const game = [...clock,'gameFps','gameFpsLow','gameFrameTime','netDownload','netUpload'];
for (const scene of [...themes,'clock','game']) {
  equal(runtime.Deck.has(scene), true);
  const expected = scene === 'clock' ? clock : scene === 'game' ? game : keys;
  for (const [w,h] of [[390,844],[844,390]]) {
    equal(deck.layout(scene,w,h), true);
    equal(panel.dataset.theme, scene);
    equal(panel.className, w>h ? 'wide' : 'tall');
    assert.ok(panel.innerHTML.includes('deck-main '+scene+' ')); checks++;
    const fields = [...panel.innerHTML.matchAll(/data-k="([^"]+)"/g)].map(m => m[1]);
    assert.deepEqual(fields.filter(k => keys.includes(k)).sort(), [...expected].sort(), scene+' '+w); checks++;
    for (const key of ['time','status']) equal(fields.includes(key), true);
  }
}
// Exercise the actual fit formula against normal, short, wide and zoomed viewports.
// Every transformed corner must remain within the visible viewport, not merely
// the unzoomed layout viewport (which caused a cropped left edge on WebView).
for (const [width, height, viewport] of [
  [1200, 2608], [1080, 1920], [797, 1509], [393, 852], [1600, 900],
  [2608, 1200], [869, 400], [2520, 1080],
  [2608, 1200, {width: 869.33, height: 400, offsetLeft: 12.5, offsetTop: 2.25, addEventListener() {}}],
  [1200, 2608, {width: 600, height: 1304, offsetLeft: 173, offsetTop: 81, addEventListener() {}}],
  [980, 1900, {width: 393, height: 740, offsetLeft: 0, offsetTop: 0, addEventListener() {}}]
]) {
  const {node} = boot('#theme=classic', width, height, viewport);
  const fit = node('panel').style.transform.match(/^translate\(([^,]+)px,([^,]+)px\) scale\(([^)]+)\)$/);
  assert.ok(fit, 'explicit origin transform'); checks++;
  const left = Number(fit[1]), top = Number(fit[2]), scale = Number(fit[3]);
  const visibleWidth = viewport?.width || width, visibleHeight = viewport?.height || height;
  const originX = viewport?.offsetLeft || 0, originY = viewport?.offsetTop || 0;
  assert.ok(left >= originX - 0.01 && left + parseFloat(node('panel').style.width) * scale <= originX + visibleWidth + 0.01, 'horizontal corners fit'); checks++;
  assert.ok(top >= originY - 0.01 && top + parseFloat(node('panel').style.height) * scale <= originY + visibleHeight + 0.01, 'vertical corners fit'); checks++;
  if (visibleWidth > visibleHeight) {
    assert.ok(Math.abs(parseFloat(node('panel').style.width) * scale - visibleWidth) < .01, 'no side bars'); checks++;
    assert.ok(Math.abs(parseFloat(node('panel').style.height) * scale - visibleHeight) < .01, 'no letterboxing'); checks++;
  }
  deck.layout('classic', visibleWidth, visibleHeight, originX, originY);
  const transform = screen.style.transform.match(/^translate\(([^,]+)px,([^,]+)px\) scale\(([^)]+)\)$/);
  equal(Number(transform[1]), originX); equal(Number(transform[2]), originY);
  assert.ok(Math.abs(parseFloat(screen.style.width) * Number(transform[3]) - visibleWidth) < 0.01); checks++;
  assert.ok(Math.abs(parseFloat(screen.style.height) * Number(transform[3]) - visibleHeight) < 0.01); checks++;
}
// All large metrics, including initially missing values, use the same baseline wrapper.
equal((html.match(/<strong data-key=/g) || []).length, (html.match(/<div class="(?:used )?reading"><strong data-key=/g) || []).length);
assert.ok(!html.includes('class="vertical"')); checks++;
assert.ok(css.includes('.power,.processors,.memory{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:var(--gap)')); checks++;
assert.ok(css.includes('transform-origin:0 0')); checks++;
for (const theme of themes) {
  const {api,node,classes} = boot('#theme='+theme,1600,900);
  equal(node('panel').style.width,'2500px'); equal(classes.has('landscape'),true); equal(classes.has('compact'),false);
  api.setTheme('classic'); equal(node('panel').style.width,'2500px'); equal(classes.has('dashboard'),true);
  api.setTheme(theme); equal(node('panel').style.width,'2500px'); equal(classes.has('landscape'),true);
  equal(classes.has('dashboard'), dashboards.includes(theme));
}
// Phones may have cached the portrait-only manifests before the grid upgrade.
for (const id of ['pd-classic','pd-material','pd-winui','pd-flutter','pd-glass']) {
  const {api,classes}=boot('',1600,900);
  api.setThemePacks([{id,stylesheet:'theme.css',landscape:false}]);
  equal(api.setTheme(id),id);
  equal(classes.has('landscape'),true);
  equal(classes.has('dashboard'),true);
}
console.log(`PASS: ${checks} panel theme checks (Android/JS theme contract, baseline wrappers, portrait/landscape switching, zoomed viewport bounds and static assets)`);
