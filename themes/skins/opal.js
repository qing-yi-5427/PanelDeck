// Frosted glass and light refraction are painted separately from the readings.
(() => {
  const palette = {
    cpu:['#47d6fa','#0569e9','#3652d5'],
    gpu:['#f596ae','#ad56dc','#7040d0']
  };
  const gradient = (name,colors,attrs='') =>
    `<linearGradient id="opal-${name}" ${attrs}>${colors.map((color,i)=>
      `<stop offset="${i/(colors.length-1)}" stop-color="${color}"/>`).join('')}</linearGradient>`;
  const wallpaper = `<svg class="op-wall" viewBox="0 0 600 900" preserveAspectRatio="none" aria-hidden="true">
    <defs>
      ${gradient('dawn',['#e7f7ff','#b0dcff','#a4bfff','#f7d2fc','#ffd5bf'],'x2=".86" y2="1"')}
      ${gradient('tide',['#2a7ee8','#54a3ff','#a7d7ff','#fdfaff','#ffbaba'],'x2=".38" y2=".95"')}
      ${gradient('mist',['#f3fcff','#8cccf4','#5697f8','#c8d5ff','#fff1ec'])}
      ${gradient('sky',['#caf7ff','#6fcfed','#637ff6','#bd99f4','#ffd7d0'],'x2="1" y2=".48"')}
      ${gradient('pink',['#ffe7da','#ffa89f','#f08ace','#967dff','#819bff'],'x2=".93" y2="-.15"')}
    </defs>
    <path fill="url(#opal-dawn)" d="M0 0H600V900H0Z"/>
    <path fill="url(#opal-tide)" d="M-8 424C80 134 447 313 622 -90V800H-8Z"/>
    <path fill="url(#opal-mist)" d="M-6 423C112 200 519 294 627 -68V807H-6Z"/>
    <path fill="url(#opal-sky)" d="M-6 429C143 247 435 369 624 130V879H-6Z"/>
    <path fill="url(#opal-pink)" d="M-5 716C60 530 393 660 605 283V922H-5Z"/>
    <path fill="url(#opal-dawn)" opacity=".76" d="M-6 744C143 620 491 784 622 487V928H-6Z"/>
    <path fill="url(#opal-mist)" opacity=".76" d="M-6 574C72 856 449 715 645 953H-6Z"/>
  </svg>`;
  // A single rounded lens catches the same ribbons as the larger wallpaper.
  const lens = `<svg class="op-lens" viewBox="0 0 320 320" fill="none" aria-hidden="true">
    <defs>
      ${gradient('lens',['#fff','#b6e3ff','#678cf6','#cfb6ff','#ffdde3'],'x2=".43" y2=".96"')}
      ${gradient('petal',['#c8bafa','#f8cede','#fff3db','#fff','#93e9ff'],'x2=".85" y2=".42"')}
      ${gradient('rim',['#fff','#6ec8fa','#2351e5','#fffaff','#ac91e8','#fff'],'x2=".35" y2="1"')}
      ${gradient('flare',['#ffffff','#81e1ff','#5e72f6','#ad84ee','#efddff'])}
      <radialGradient id="opal-light" cx=".5" cy=".5" r=".5" fx=".41" fy=".27">
        <stop stop-color="#fff" stop-opacity=".56"/><stop offset=".55" stop-color="#effdff" stop-opacity=".06"/>
        <stop offset=".84" stop-color="#2553df" stop-opacity=".12"/><stop offset=".973" stop-color="#fff" stop-opacity=".89"/>
        <stop offset="1" stop-color="#98b0ff" stop-opacity=".85"/>
      </radialGradient>
      <radialGradient id="opal-glint">
        <stop stop-color="#fff" stop-opacity=".98"/><stop offset="1" stop-color="#fff" stop-opacity="0"/>
      </radialGradient>
      <clipPath id="opal-disc"><circle cx="160" cy="160" r="148"/></clipPath>
    </defs>
    <g clip-path="url(#opal-disc)">
      <circle cx="160" cy="160" r="148" fill="url(#opal-lens)"/>
      <path fill="url(#opal-petal)" d="M-20 156C82 265 85 40 194 -4L377 -12 388 267 25 328Z"/>
      <path fill="url(#opal-rim)" d="M310 6C244 167 66 66 -2 206L-7 339H310Z"/>
      <path fill="url(#opal-flare)" d="M0 203C54 88 246 190 334 -18L352 227 0 310Z"/>
      <path fill="url(#opal-petal)" d="M3 225C104 255 185 49 342 177L383 328 22 338Z"/>
      <path fill="url(#opal-lens)" d="M4 240C111 223 195 97 334 181L353 344 16 323Z"/>
      <path stroke="white" stroke-opacity=".84" d="M3 224C104 255 185 49 342 177M18 166C122 85 254 150 309 13"/>
      <circle cx="160" cy="160" r="148" fill="url(#opal-light)"/>
      <ellipse cx="117" cy="65" rx="74" ry="41" transform="rotate(-23 117 65)" fill="url(#opal-glint)"/>
      <ellipse cx="207" cy="276" rx="47" ry="16" transform="rotate(-22 207 276)" fill="url(#opal-glint)"/>
    </g>
    <circle cx="160" cy="160" r="147" stroke="url(#opal-rim)" stroke-width="3"/>
    <circle cx="160" cy="160" r="148" stroke="white" stroke-opacity=".9"/>
    <path stroke="white" stroke-linecap="round" stroke-width="5" opacity=".75" d="M46 79A141 141 0 0 1 178 19"/>
    <path stroke="white" stroke-linecap="round" opacity=".8" d="M257 260A138 138 0 0 1 89 281"/>
  </svg>`;

  function processor({v,icon},key) {
    const load=key+'Load';
    const specs=[['Temp','温度','temp','°C'],['Power','功耗','bolt','W'],['Clock','频率','clock','MHz'],['Fan','风扇','fan','RPM']];
    return `<article class="op-pane op-${key}">
      <div class="op-wheel">
        <svg viewBox="0 0 104 104" fill="none" stroke-width="9" aria-hidden="true">
          <defs>${gradient(key,palette[key],'x2=".78" y2=".7"')}</defs>
          <circle cx="52" cy="52" r="46" stroke="currentColor" opacity=".13"/>
          <circle cx="52" cy="52" r="46" class="op-progress" pathLength="100" transform="rotate(-90 52 52)"
            stroke="url(#opal-${key})" stroke-linecap="round" style="stroke-dasharray:var(--${load}) 100;stroke-width:clamp(0px,calc(var(--${load}) * 9px),9px)"/>
        </svg>
        <div><b>${v(load)}<small>%</small></b><em>占用率</em></div>
      </div>
      <div class="op-specs">
        <header>${icon(key,19)}<b>${key.toUpperCase()}</b>${v(key)}</header>
        ${specs.map(([field,label,symbol,unit])=>`<div><em>${icon(symbol,15)}${label}</em><b>${v(key+field)}<small>${unit}</small></b></div>`).join('')}
      </div>
    </article>`;
  }
  Deck.define('opal',ctx=>{
    const {v,icon,bar,line}=ctx;
    return `<div class="op-layout">${wallpaper}
      <div class="op-sky">${lens}</div>
      <header class="op-status"><span><i class="live"></i>${v('status')}</span>
        <span>${icon('wifi',16)}<b>${v('battery')}%</b>${icon('battery',21)}</span></header>
      <section class="op-time"><strong>${v('time')}</strong><div>${v('date')}<i></i>${v('weekday')}</div></section>
      <section class="op-pane op-frames">
        <div>${line('gameFps')}<strong>${v('gameFps')}<small>FPS</small></strong></div>
        <div><em>帧时间</em><b>${v('gameFrameTime')}<small>ms</small></b></div>
        <div><em>1% Low</em><b>${v('gameFpsLow')}<small>${v('lowUnit')}</small></b></div>
      </section>
      ${processor(ctx,'cpu')}${processor(ctx,'gpu')}
      <section class="op-pane op-memory">${['ram','vram'].map(key=>`<div>
        <header><b>${key.toUpperCase()}</b><strong>${v(key+'Used')}<small>GB</small></strong><em>${v(key+'Load')}%</em></header>
        ${bar(key+'Load')}</div>`).join('')}</section>
      <footer>${['down','up'].map((key,i)=>`<div><span>${icon(key,18)}</span><b>${v(i?'netUpload':'netDownload')}<small>${v(key+'Unit')}</small></b></div>`).join('')}</footer>
    </div>`;
  });
})();
