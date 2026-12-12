// node docs/next/portable.cjs – share the preview without a server or a font install.
const fs = require('node:fs');
const path = require('node:path');
const out = path.resolve(__dirname, '../../artifacts/PanelDeck-Theme-Preview');
const read = file => fs.readFileSync(path.join(__dirname,file),'utf8');
const assets = path.join(__dirname,'../../themes/assets');
const licenses = fs.readdirSync(assets).filter(f => f.endsWith('-LICENSE.txt')||f==='ARTWORK.txt')
  .map(f => f+'\n'+fs.readFileSync(path.join(assets,f),'utf8')).join('\n\n');
const largeArt=[];

// Very long data URLs can silently invalidate custom properties in Chromium.
// Both srcdoc panels share one short, in-memory URL per full-size illustration.
function installPanel(source,art) {
  const urls=art.map(({type,data})=>{
    const s=atob(data);
    const bytes=new Uint8Array(s.length);
    for(let i=0;i<s.length;i++)bytes[i]=s.charCodeAt(i);
    return URL.createObjectURL(new Blob([bytes],{type}));
  });
  window.bundledPanel=source.replace(/paneldeck-asset-(\d+)/g,(_,i)=>urls[Number(i)]);
  // The browser releases these document-scoped URLs when the gallery unloads.
}

function inline(file) {
  return read(file)
    .replace(/<link rel="stylesheet" href="([^"]+)">/g, (_,sheet)=>{
      let css=read(sheet);
      if (file==='index.html' && path.basename(sheet)==='fonts.css') {
        css=css.split('\n').filter(s=>/manrope|space-grotesk|ibm-plex-mono/.test(s)).join('\n');
      }
      css=css.replace(/url\(\s*(["']?)((?:\.\.\/)?(?:assets\/[^'")]+|game-\w+-art\.webp))\1\s*\)/g, (_,quote,url)=>{
        const bytes=fs.readFileSync(path.join(__dirname,path.dirname(sheet),url));
        const mime={'.woff2':'font/woff2','.png':'image/png','.jpg':'image/jpeg','.webp':'image/webp'}[path.extname(url)];
        if(!mime) throw new Error('Unsupported preview asset: '+url);
        if(file==='panel.html' && bytes.length>512*1024) {
          const i=largeArt.length;
          largeArt.push({type:mime,data:bytes.toString('base64')});
          return 'url("paneldeck-asset-'+i+'")';
        }
        return 'url("data:'+mime+';base64,'+bytes.toString('base64')+'")';
      });
      return '<style>\n'+css+'\n</style>';
    })
    .replace(/<script src="([^"]+)"><\/script>/g, (_,source)=>'<script>\n'+read(source)+'\n</script>');
}
const panel=JSON.stringify(inline('panel.html')).replaceAll('<','\\u003c');
const html=inline('index.html').replace('</head>',()=>[
  '<script type="text/plain" id="font-licenses">'+licenses+'</script>',
  '<script>('+installPanel.toString()+')('+panel+','+JSON.stringify(largeArt)+');</script>',
  '</head>'
].join('\n'));
fs.mkdirSync(out,{recursive:true});
const file=path.join(out,'PanelDeck-Preview.html');
fs.writeFileSync(file,html);
console.log('Saved '+file+' ('+fs.statSync(file).size+' bytes)');
