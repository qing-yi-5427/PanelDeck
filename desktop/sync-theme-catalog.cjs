// The built-in catalog is shared by Android, the embedded renderer and Windows.
// Run with --write after editing theme-catalog.json. Without it, CI checks drift.
const fs = require('fs'), path = require('path'), assert = require('assert/strict');
const catalog = require('./theme-catalog.json');
const ids = new Set();
const missing = [];
for (const item of catalog) {
  assert(/^[a-z][a-z0-9-]{0,39}$/.test(item.id) && !ids.has(item.id), 'Invalid or duplicate ID');
  ids.add(item.id);
  for (const key of ['name','description','desktop']) assert(typeof item[key] === 'string' && item[key].trim());
  assert.equal(typeof item.dashboard, 'boolean');
  if (!fs.existsSync(path.resolve(__dirname,'PanelDeck.Desktop/Assets/Themes',item.id+'.png'))) missing.push(item.id);
}
const quote = s => JSON.stringify(s);
const list = items => items.map(item=>quote(item.id).replaceAll('"',"'")).join(', ');
function sync(file,sections) {
  const full = path.resolve(__dirname,file);
  const original = fs.readFileSync(full,'utf8');
  const eol = original.includes('\r\n') ? '\r\n' : '\n';
  let output = original.replaceAll('\r\n','\n');
  for (const [pattern,value] of sections) {
    assert(pattern.test(output),'Missing section '+pattern+' in '+file);
    output=output.replace(pattern,()=>value);
  }
  output=output.replaceAll('\n',eol);
  if (output === original) return;
  if (!process.argv.includes('--write')) throw Error('Outdated catalog in '+file+'; run node desktop/sync-theme-catalog.cjs --write');
  fs.writeFileSync(full,output);
}
sync('../app/src/main/java/com/paneldeck/aida/PanelTheme.java',[
  [/String\[\] IDS = \{[^}]+\}/,'String[] IDS = { '+catalog.map(item=>quote(item.id)).join(', ')+' }'],
  [/String\[\] NAMES = \{[^}]+\}/,'String[] NAMES = { '+catalog.map(item=>quote(item.name)).join(', ')+' }'],
  [/String\[\] DESCRIPTIONS = \{[^}]+\}/,'String[] DESCRIPTIONS = {\n            '+catalog.map(item=>quote(item.description)).join(',\n            ')+'\n    }']
]);
sync('PanelDeck.Desktop/Models.cs',[
  [/PanelThemeOption\[\] All = \[[\s\S]*?\n    \];/,'PanelThemeOption[] All = [\n'+catalog.map(item=>'        new('+[item.id,item.name,item.desktop].map(quote).join(', ')+')').join(',\n')+'\n    ];']
]);
sync('../themes/panel.js',[
  [/const themes = \[[^\]]*\]/,'const themes = ['+list(catalog)+']'],
  [/const dashboardThemes = \[[^\]]*\]/,'const dashboardThemes = ['+list(catalog.filter(t=>t.dashboard))+']']
]);
sync('../themes/preview.js',[
  [/const names = \{[^\n]*\};/,'const names = {'+catalog.map(item=>quote(item.id)+':'+quote(item.name)).join(',')+'};']
]);
// A new registration must reach panel.js before its real thumbnail can be rendered.
if (missing.length && process.argv.includes('--write')) {
  console.warn('Catalog updated. Run node docs/next/render.cjs --app-images to create thumbnails for '+missing.join(', '));
} else {
  assert.equal(missing.length,0,'Missing thumbnails: '+missing.join(', '));
  console.log('PASS '+ids.size+' built-in themes, descriptions, layouts and preview assets');
}
