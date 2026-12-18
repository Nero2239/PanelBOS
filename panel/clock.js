(() => {
  const shell = $('phonebox');
  const tabs = shell.querySelector('.tabs');
  tabs.insertAdjacentHTML('beforeend', `
    <button id="clock-tab" type="button"><i class="watch"></i>Reloj</button>`);
  shell.insertAdjacentHTML('beforeend', `
    <section id="standby" hidden>
      <section class="ice time-panel">
        <h2><i class="watch"></i> Reloj <button id="clock-format" aria-label="Cambiar formato de hora">24 h</button></h2>
        <button id="clock-weather">Activar clima</button>
        <div class="bezel">
          <div id="clock-sky">
            <canvas width="880" height="488" id="orbit" aria-hidden="true"></canvas>
            <div class="sky-clouds"></div><div class="sky-drops"></div>
            <i></i><i></i><i></i>
            <small id="clock-period"></small>
            <time id="local-clock"><span id="clock-hours"></span><span id="clock-colon">:</span><span id="clock-minutes"></span><b id="clock-ampm"></b></time>
            <div id="local-date"></div>
          </div>
        </div>
        <img id="clock-mascot" src="nozomi-clock.png" alt="Nozomi">
      </section>
      <section class="ice sound-panel">
        <h2>♫ &nbsp; Multimedia y audio</h2>
        <div class="music-row"><div class="disc"><img id="clock-cover" alt="" hidden></div>
          <div><strong id="now-title"></strong><span id="now-artist"></span><small id="now-status"></small></div></div>
        <div class="transport">
          ${control('clock-shuffle','Aleatorio','shuffle')}${control('clock-previous','Anterior','back')}${control('clock-toggle','Reproducir','play')}${control('clock-next','Siguiente','next')}${control('clock-repeat','Repetir','repeat')}
        </div>
        <div class="windows-sound">
          ${control('clock-down','Bajar volumen','minus')}${slider('clock-volume','Spotify','speaker')}${control('clock-up','Subir volumen','plus')}
        </div>
        <button id="clock-mic" type="button">${icon('mic')}<span><strong id="capture-state"></strong><small>Entrada predeterminada de Windows</small></span><i></i></button>
      </section>
    </section>
    <dialog id="weather-dialog" class="glass">
      <div class="dialog-head"><strong>Clima · Open-Meteo</strong><button class="soft" id="weather-close" aria-label="Volver">←</button></div>
      <p>El reloj consulta el clima cada 15 minutos mientras está visible. Envía a Open-Meteo tu ubicación redondeada a dos decimales. Puedes usar ubicación aproximada si Android la ofrece.</p>
      <div class="dialog-actions"><button class="soft" id="weather-refresh">Actualizar</button><button class="primary" id="weather-toggle"></button></div>
    </dialog>`);
  const mic = makeButton('system-mic-mute','','mic');
  const actions = {
    shuffle: () => modeButton('shuffle'),
    repeat: () => modeButton('repeat'),
    previous: () => profileButton('spotifyButtons', spotifyButtons, 'spotify-previous'),
    toggle: () => profileButton('spotifyButtons', spotifyButtons, 'spotify-toggle'),
    next: () => profileButton('spotifyButtons', spotifyButtons, 'spotify-next'),
    up: () => makeButton('spotify-volume','Subir volumen de Spotify','plus'),
    down: () => makeButton('spotify-volume','Bajar volumen de Spotify','minus'),
    mic: () => mic
  };
  for (const key of Object.keys(actions)) $('clock-' + key).onclick = () => {
    const button = actions[key]();
    if (button.action !== 'spotify-volume') return run(button);
    const value = spotifyStatus().volume;
    if (value != null) return run(button, false, Math.min(100, Math.max(0, value + (key === 'up' ? 5 : -5))));
  };
  bindRange('clock-volume-slider', 'spotify-volume', 'clock-volume');
  const day = new Intl.DateTimeFormat('es-MX', {weekday:'long',day:'numeric',month:'short'});
  // El tiempo civil y la órbita funcionan incluso sin ubicación ni red.
  const weatherBridge = window.PhoneBoxBridge && PhoneBoxBridge.clockWeather;
  let twelve = localStorage.getItem('clock.format') === '12';
  let weatherOn = !!weatherBridge && localStorage.getItem('clock.weather') === 'on';
  let nextUpdate = 0, fetching = false, condition = '';
  const visible = () => !$('standby').hidden && !document.hidden;
  const periods = [
    ['Amanecer','#247eca','#85d8ff','#ffc096'],
    ['Día','#107ac7','#38b1da','#499fb5'],
    ['Anochecer','#1b315d','#70607d','#ffab67'],
    ['Noche','#07122d','#163c68','#426790']
  ];
  function atmosphere(now) {
    const h = now.getHours() + now.getMinutes()/60;
    const index = h < 5.5 || h >= 19.8 ? 3 : h < 7.5 ? 0 : h < 17.5 ? 1 : 2;
    const night = index === 3;
    const progress = night ? (h < 5.5 ? h+4.2 : h-19.8)/9.7 : (h-5.5)/14.3;
    const days = (now.getTime()-Date.UTC(2000,0,6,18,14))/86400000;
    const cycle = ((days/29.53058867)%1+1)%1;
    const phase = ['Luna nueva','Luna creciente','Cuarto creciente','Gibosa creciente',
      'Luna llena','Gibosa menguante','Cuarto menguante','Luna menguante'][Math.round(cycle*8)%8];
    const [label,top,mid,bottom] = periods[index];
    const glass = $('clock-sky');
    glass.dataset.weather = condition;
    glass.dataset.period = index;
    glass.style.setProperty('--sky-top',top);
    glass.style.setProperty('--sky-mid',mid);
    glass.style.setProperty('--sky-base',bottom);
    setText('clock-period', night ? phase : label);
    const canvas = $('orbit');
    const w = canvas.width, height = canvas.height;
    const c = canvas.getContext('2d');
    c.clearRect(0,0,w,height);
    c.save();
    if (night || index === 2) {
      for (let i=1;i<85;i++) {
        c.fillStyle = 'rgba(234,252,255,' + (.18+i%6*.105) + ')';
        c.beginPath();
        c.arc((i*137%313)/313*w, (i*i*71%307)/307*height*.72, i%6===0 ? 1.55 : .85,0,2*Math.PI);
        c.fill();
      }
    }
    const x = t => w*(.085+.83*t);
    const y = t => height*(.81-.55*Math.sin(Math.PI*t));
    c.strokeStyle = '#e1faff70';
    c.lineWidth = 2.4;
    c.setLineDash([8,7]);
    c.beginPath();
    for (let n=0;n<=100;n++) c.lineTo(x(n/100),y(n/100));
    c.stroke();
    c.translate(x(progress),y(progress));
    const r = height*.096;
    const halo = c.createRadialGradient(0,0,r*.65,0,0,r*2.6);
    halo.addColorStop(0,night?'#a5ecff9e':'#ffef9ceb');
    halo.addColorStop(1,night?'rgba(165,236,255,0)':'rgba(255,239,156,0)');
    c.fillStyle = halo;
    c.fillRect(-3*r,-3*r,6*r,6*r);
    c.beginPath();
    c.arc(0,0,r,0,2*Math.PI);
    c.clip();
    c.fillStyle = '#243551';
    c.fill();
    const light = c.createRadialGradient(-.32*r,-.32*r,1,0,0,r);
    light.addColorStop(0,'white');
    light.addColorStop(.76,night?'#c6e9ff':'#fff7ae');
    light.addColorStop(1,night?'#86c4e2':'#ffca4e');
    c.fillStyle = light;
    if (night) {
      // El terminador es una semielipse que cambia de lado en luna llena.
      if (cycle>.5) c.scale(-1,1);
      c.beginPath();
      c.arc(0,0,r,-Math.PI/2,Math.PI/2);
      for (let n=0;n<=64;n++) {
        const a = Math.PI*n/64;
        c.lineTo(r*Math.cos(2*Math.PI*cycle)*Math.sin(a),r*Math.cos(a));
      }
      c.fill();
      c.fillStyle='#27436621';
      for (let i=0;i<23;i++) {
        c.beginPath();
        c.arc((i*13%23-11)*r/12,(i*i*7%19-9)*r/10,r*(.035+i%5*.035),0,Math.PI*2);
        c.fill();
      }
    } else c.fill();
    c.restore();
  }

  function weatherType(code) {
    if (code===0) return ['clear','Despejado'];
    if (code<=3) return ['cloud',code===3?'Nublado':'Parcialmente nublado'];
    if (code===45 || code===48) return ['fog','Niebla'];
    if (code>=95) return ['storm','Tormenta'];
    if ((code>=71 && code<=77) || code===85 || code===86) return ['snow','Nieve'];
    return ['rain',code<60?'Llovizna':'Lluvia'];
  }

  function updateWeather(ask=false) {
    if (!visible() || !weatherOn || fetching || Date.now()<nextUpdate) return;
    fetching = true;
    setText('clock-weather','Consultando…');
    PhoneBoxBridge.clockWeather(ask);
  }
  window.clockResume = window.clockPermissionResult = () => {
    fetching = false;
    setTimeout(() => updateWeather(),350);
  };
  window.clockWeatherResult = value => {
    fetching = false;
    if (!visible() || !weatherOn) return;
    const [temp,code] = value.split(',').map(Number);
    let title;
    if (Number.isFinite(temp) && Number.isInteger(code)) {
      const [type,name] = weatherType(code);
      condition = type;
      title = Math.round(temp)+'° · '+name;
      nextUpdate = Date.now()+900000;
    } else {
      condition = '';
      title = ({permission:'Permitir ubicación',location:'Sin ubicación',ssl:'Error de certificado',
        format:'Datos no disponibles',network:'Sin conexión al clima'})[value] || 'Clima · '+value;
      nextUpdate = Date.now()+180000;
      if (value==='permission') {
        weatherOn = false;
        localStorage.removeItem('clock.weather');
      }
    }
    setText('clock-weather',title);
    atmosphere(new Date());
  };
  $('clock-weather').hidden = !weatherBridge;
  $('clock-weather').onclick = () => {
    $('weather-toggle').textContent = weatherOn ? 'Desactivar clima' : 'Activar clima';
    $('weather-refresh').hidden = !weatherOn;
    $('weather-dialog').showModal();
  };
  $('weather-close').onclick = () => $('weather-dialog').close();
  $('weather-refresh').onclick = () => {
    $('weather-dialog').close();
    nextUpdate = 0;
    updateWeather();
  };
  $('weather-toggle').onclick = () => {
    $('weather-dialog').close();
    weatherOn = !weatherOn;
    localStorage.setItem('clock.weather',weatherOn?'on':'off');
    nextUpdate = 0;
    if (weatherOn) updateWeather(true);
    else {
      PhoneBoxBridge.stopWeather();
      fetching = false;
      condition = '';
      setText('clock-weather','Activar clima');
      atmosphere(new Date());
    }
  };
  $('clock-format').onclick = () => {
    twelve = !twelve;
    localStorage.setItem('clock.format', twelve?'12':'24');
    tick();
  };
  let timer;
  function tick() {
    clearTimeout(timer);
    if (!visible()) {
      if (fetching && weatherBridge) PhoneBoxBridge.stopWeather();
      fetching = false;
      return;
    }
    const now = new Date();
    atmosphere(now);
    updateWeather();
    setText('clock-format',twelve?'12 h':'24 h');
    setText('clock-ampm',twelve ? now.getHours()<12?'AM':'PM' : '');
    setText('clock-hours', String(twelve ? now.getHours()%12 || 12 : now.getHours()).padStart(2,'0'));
    setText('clock-minutes', String(now.getMinutes()).padStart(2,'0'));
    const date = day.format(now);
    setText('local-date',date[0].toUpperCase()+date.slice(1));
    timer = setTimeout(tick, 60000 - now.getTime() % 60000 + 10);
  }
  document.addEventListener('visibilitychange', tick);
  window.addEventListener('pageshow', tick);
  window.addEventListener('focus', tick);
  function change(open) {
    shell.classList.toggle('clock-open', open);
    $('standby').hidden = !open;
    tick();
    if (tracing) PhoneBoxBridge.timing(open ? 'Reloj visible' : 'Reloj cerrado');
  }
  tabs.addEventListener('click', event => {
    if (!event.target.closest('#clock-tab')) change(false);
  },true);
  $('clock-tab').onclick = () => {
    if (window.phoneBoxWhatsApp) window.phoneBoxWhatsApp.close();
    change(true);
    render();
    void loadCover();
  };
  window.updateClockPanel = () => {
    const chats = shell.dataset.whatsapp === 'open';
    const open = !$('standby').hidden;
    for (const name of [...Object.keys(names),'clock']) {
      const tab = $(name+'-tab');
      const selected = String(name === (open ? 'clock' : chats ? 'chats' : prefs.profile));
      if (tab.getAttribute('aria-pressed') !== selected) tab.setAttribute('aria-pressed', selected);
    }
    if (!open) return;
    $('clock-mascot').hidden = !prefs.mascot;
    const system = link !== 'offline' && snapshot ? snapshot.system : {};
    const track = spotifyStatus();
    const playing = track.status === 'playing';
    setText('now-title', link === 'offline' ? 'PC desconectada' : track.title || 'Sin pista activa');
    setText('now-artist', track.artist || '');
    setText('now-status', link === 'offline' ? '' : spotifyNames[track.status] || '');
    const art = $('clock-cover');
    const src = track.coverId && track.coverId === coverCache.id && coverCache.data;
    art.hidden = !src;
    if (src && art.getAttribute('src') !== src) art.src = src;
    for (const key of Object.keys(actions)) {
      const button = $('clock-'+key);
      const disabled = !canUse(actions[key]());
      if (button.disabled !== disabled) button.disabled = disabled;
    }
    paintModes('clock', track);
    const toggle = $('clock-toggle');
    paintIcon(toggle, playing ? 'pause' : 'play');
    toggle.title = playing ? 'Pausar' : 'Reproducir';
    toggle.setAttribute('aria-label',toggle.title);
    renderLevel('clock-volume',track.volume);
    const muted = system.micMuted;
    const known = typeof muted === 'boolean';
    setText('capture-state', !known ? 'Micrófono no disponible' : muted ? 'Micrófono silenciado' : 'Micrófono activo');
    $('clock-mic').setAttribute('aria-pressed',known ? String(muted) : 'undefined');
  };
  window.updateClockPanel();
})();
