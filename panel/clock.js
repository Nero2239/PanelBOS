(() => {
  const shell = $('phonebox');
  const tabs = shell.querySelector('.tabs');
  tabs.insertAdjacentHTML('beforeend', `
    <button id="clock-tab" type="button"><i class="watch"></i>Reloj</button>`);
  shell.insertAdjacentHTML('beforeend', `
    <section id="standby" hidden>
      <section class="ice time-panel">
        <h2><i class="watch"></i> Reloj <small>24 h</small></h2>
        <div class="bezel"><time id="local-clock"><span id="clock-hours"></span><span id="clock-colon">:</span><span id="clock-minutes"></span></time><div id="local-date"></div></div>
        <img id="clock-mascot" src="nozomi-clock.png" alt="Nozomi">
      </section>
      <section class="ice sound-panel">
        <h2>♫ &nbsp; Multimedia y audio</h2>
        <div class="music-row"><div class="disc"><img id="clock-cover" alt="" hidden></div>
          <div><strong id="now-title"></strong><span id="now-artist"></span><small id="now-status"></small></div></div>
        <div class="transport">
          ${control('clock-previous','Anterior','back')}${control('clock-toggle','Reproducir','play')}${control('clock-next','Siguiente','next')}
        </div>
        <div class="windows-sound">
          ${control('clock-down','Bajar volumen','minus')}${slider('clock-volume','Spotify','speaker')}${control('clock-up','Subir volumen','plus')}
        </div>
        <button id="clock-mic" type="button">${icon('mic')}<span><strong id="capture-state"></strong><small>Entrada predeterminada de Windows</small></span><i></i></button>
      </section>
    </section>`);
  const mic = makeButton('system-mic-mute','','mic');
  const actions = {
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
  let timer;
  function tick() {
    clearTimeout(timer);
    if ($('standby').hidden || document.hidden) return;
    const now = new Date();
    setText('clock-hours', String(now.getHours()).padStart(2,'0'));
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
