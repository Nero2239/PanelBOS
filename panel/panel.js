'use strict';
const demo = document.documentElement.dataset.mode === 'demo';
const $ = id => document.getElementById(id);
const names = { desktop: 'Escritorio', obs: 'OBS', discord: 'Discord', spotify: 'Spotify' };
const spotifyNames = { closed: 'Spotify cerrado', 'no-track': 'Sin pista activa', unavailable: 'Estado no disponible',
  playing: 'Reproduciendo', paused: 'En pausa' };
const discordNames = { closed: 'Discord cerrado', idle: 'Sin llamada', active: 'Llamada activa',
  incoming: 'Llamada entrante', unknown: 'Estado no disponible' };
const linkNames = { usb: 'USB', offline: 'PC desconectada' };
const control = (id, label, glyph) => `<button type="button" id="${id}" aria-label="${label}" title="${label}">${icon(glyph)}</button>`;
const meter = (key, label) => `<div class="metric" id="${key}-metric"><div id="${key}-track" class="dial">
  <output id="${key}-value" aria-label="${label}">—</output></div><span>${label}</span></div>`;
const slider = (key, label, glyph) => `<div class="level" id="${key}-level"><label for="${key}-slider">
  ${icon(glyph)}<span>${label}</span><output id="${key}-value">—</output></label>
  <input id="${key}-slider" type="range" min="0" max="100" value="0" aria-label="${label}"></div>`;

$('phonebox').innerHTML = `
  <header class="top glass">
    <div class="brand"><span class="brandmark">${icon('box')}</span><div><h1>Stream Deck</h1><small>Panel táctil para Windows</small></div></div>
    <nav class="tabs" aria-label="Perfiles">
      <button type="button" id="desktop-tab" aria-pressed="true">${icon('screen')} Escritorio</button>
      <button type="button" id="obs-tab" aria-pressed="false">${icon('obs')} OBS</button>
      <button type="button" id="discord-tab" aria-pressed="false">${icon('discord')} Discord</button>
      <button type="button" id="spotify-tab" aria-pressed="false">${icon('spotify')} Spotify</button>
    </nav>
    <div class="top-tools">
      <span class="pill link-state" role="status"><i class="dot"></i><span id="link-state">PC desconectada</span><span id="microphone-indicator" aria-label="Micrófono transmitiendo" hidden>MIC</span></span>
      <button class="icon-btn" id="settings" aria-label="Ajustes" title="Ajustes">${icon('settings')}</button>
    </div>
  </header>
  <div class="grid">
    <section class="glass mascot-panel" id="mascot-panel" aria-labelledby="nozomi-title">
      <div class="mascot-label"><h2 id="nozomi-title">Nozomi</h2></div>
      <button type="button" class="mascot" id="nozomi" aria-label="Nozomi, consultar estado">
        <span class="orb"></span><span class="portrait">
          <svg class="nozomi-art" width="452" height="1024" viewBox="74 0 452 1024"
               xmlns:xlink="http://www.w3.org/1999/xlink" aria-hidden="true">
            <image href="nozomi.png" xlink:href="nozomi.png" width="560" height="1024"/>
            <g class="nozomi-eyelids">
              <path fill="#f7a5a3" d="M258 150Q269 141 288 148L289 152Q277 161 264 158Z"/>
              <path fill="#f8a9a4" d="M309 147Q325 137 341 143L339 150Q323 157 313 153Z"/>
              <path fill="none" stroke="#392354" stroke-width="2.6" stroke-linecap="round"
                    d="M258 151Q270 159 288 151M311 150Q325 155 340 145"/>
            </g>
          </svg>
        </span>
        <span class="spark">${icon('sparkle')}</span><span class="spark spark2">${icon('sparkle')}</span>
        <span id="mascot-message" class="pill mascot-message" role="status" hidden></span>
      </button>
      <span id="mascot-info" class="pill mascot-info">PC desconectada</span>
    </section>
    <section class="glass metrics" id="metrics" aria-labelledby="metrics-title">
      <div id="telemetry" class="telemetry">
        <div class="section-head">${icon('activity')}<h2 id="metrics-title">Rendimiento</h2></div>
        <div class="metric-list">${meter('cpu','CPU')}${meter('ram','RAM')}${meter('disk','Disco')}${meter('gpu','GPU')}</div>
        <p class="metric-note" id="metric-note" hidden></p>
        <div class="level-stack">
          ${slider('volume','Volumen de Windows','speaker')}${slider('mic-gain','Entrada de micrófono','mic')}
        </div>
      </div>
      <div id="spotify-music" hidden>
        <div class="section-head">${icon('spotify')}<h2 id="music-title">En reproducción</h2></div>
        <div id="spotify-card" class="spotify-card">
          <div class="cover">${icon('spotify')}<img id="spotify-art" alt="" hidden></div>
          <div class="track-info">
            <strong id="spotify-title"></strong><span id="spotify-artist"></span>
            <span id="spotify-status" role="status"></span>
          </div>
        </div>
        <div class="wave" aria-hidden="true"><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
        <div id="spotify-time" hidden>
          <input id="spotify-progress" type="range" min="0" max="100" value="0" aria-label="Posición de la canción">
          <span id="spotify-clock"></span>
        </div>
        <div class="level-stack">${slider('spotify-volume','Volumen de Spotify','speaker')}</div>
      </div>
      <div id="media-controls" class="volume-controls">
        ${control('media-shuffle','Aleatorio','shuffle')}${control('media-previous','Pista anterior','back')}${control('media-toggle','Reproducir o pausar','play')}${control('media-next','Pista siguiente','next')}${control('media-repeat','Repetir','repeat')}
      </div>
    </section>
    <section class="glass actions" aria-labelledby="actions-title">
      <div class="actions-head">
        <div class="actions-title">
          <div class="section-head">${icon('bolt')}<h2 id="actions-title">Escritorio</h2></div>
          <p id="discord-state" class="discord-status" role="status" hidden></p>
        </div>
        <nav class="pager" id="pager" aria-label="Páginas de acciones" hidden>
          <button type="button" id="page-prev" aria-label="Página anterior">${icon('back')}</button>
          <span id="page-count" role="status"></span>
          <button type="button" id="page-next" aria-label="Página siguiente">${icon('next')}</button>
        </nav>
      </div>
      <div id="controls-scroll" class="controls-scroll" tabindex="0" role="region" aria-label="Acciones del perfil">
        <div id="obs-details" class="obs-details" hidden>
          <strong id="obs-state">OBS desconectado</strong>
          <span id="scene-state"></span><span id="mic-state"></span><span id="record-state"></span>
        </div>
        <div id="action-grid"></div>
      </div>
    </section>
  </div>
  <div class="notice" id="feedback" role="status" hidden></div>
  <span class="sr-only" id="hint" role="status"></span>
  <dialog class="glass" id="sleep-dialog" aria-labelledby="sleep-title">
    <h2 id="sleep-title">¿Suspender la PC?</h2>
    <p class="dialog-body">El panel perderá el enlace hasta que Windows vuelva a activarse.</p>
    <div class="dialog-actions"><button class="soft" type="button" id="cancel-sleep" autofocus>Cancelar</button>
      <button class="soft danger" type="button" id="confirm-sleep">Suspender</button></div>
  </dialog>
  <dialog class="glass" id="settings-dialog" aria-labelledby="settings-title">
    <div class="dialog-head"><h2 id="settings-title">Ajustes</h2>
      <button class="icon-btn" id="close-settings" aria-label="Cerrar ajustes">${icon('close')}</button></div>
    <div class="dialog-body">
      <label class="toggle"><input type="checkbox" id="show-nozomi" checked> Mostrar a Nozomi</label>
      <label class="toggle"><input type="checkbox" id="animate-nozomi" checked> Animaciones del panel y Nozomi</label>
      ${demo ? `
        <label for="demo-link">Estado simulado</label>
        <select id="demo-link"><option value="usb">USB</option><option value="offline">PC desconectada</option></select>
        <label class="toggle"><input type="checkbox" id="demo-obs" checked> OBS disponible</label>
        <label>Estado simulado de Discord
          <select id="demo-discord"><option value="idle">Sin llamada</option><option value="active">Llamada activa</option>
            <option value="incoming">Llamada entrante</option><option value="closed">Discord cerrado</option>
            <option value="unknown">Estado no disponible</option></select>
        </label>` : `
        <button type="button" class="soft" id="microphone-open" hidden>Micrófono USB</button>
        <label>Código de emparejamiento<input id="code" autocomplete="off" spellcheck="false" inputmode="numeric" maxlength="6" placeholder="6 dígitos"></label>
        <small class="status-note" id="pair-help">Genera un código en el editor de Windows.</small>
        <p class="status-note" id="pair-status" role="status"></p>`}
    </div>
    ${demo ? '' : '<div class="dialog-actions"><button type="button" class="soft" id="forget">Olvidar enlace</button><button type="button" class="soft primary" id="pair">Emparejar</button></div>'}
  </dialog>
  <dialog class="glass" id="microphone-dialog" aria-labelledby="microphone-title">
    <div class="dialog-head"><h2 id="microphone-title">Micrófono USB</h2>
      <button class="icon-btn" id="close-microphone" aria-label="Cerrar micrófono">${icon('close')}</button></div>
    <div class="dialog-body">
      <strong id="microphone-status" role="status">Sin conexión</strong>
      <small id="microphone-detail" class="status-note">Se detiene al retirar el cable o salir de la app.</small>
    </div>
    <div class="dialog-actions"><button type="button" class="soft primary" id="microphone-toggle">Iniciar</button></div>
  </dialog>
  <dialog class="glass" id="stop-dialog" aria-labelledby="stop-title">
    <h2 id="stop-title">¿Detener grabación?</h2>
    <p class="dialog-body">OBS finalizará y guardará la grabación actual.</p>
    <div class="dialog-actions">
      <button type="button" class="soft" id="keep-recording" autofocus>Seguir grabando</button>
      <button type="button" class="soft danger" id="stop-recording">Detener grabación</button>
    </div>
  </dialog>
  <dialog class="glass" id="hangup-dialog" aria-labelledby="hangup-title">
    <h2 id="hangup-title">¿Salir de la llamada?</h2>
    <div class="dialog-actions">
      <button type="button" class="soft" id="keep-call" autofocus>Continuar</button>
      <button type="button" class="soft danger" id="end-call">Salir</button>
    </div>
  </dialog>`;

const modelKey = demo ? 'phonebox-demo' : 'phonebox-live';
let saved = {};
try { saved = JSON.parse(localStorage.getItem(modelKey) || '{}') || {}; } catch {}
const prefs = {
  waSlot: saved.waSlot,
  profile: Object.prototype.hasOwnProperty.call(names, saved.profile) ? saved.profile : 'desktop',
  mascot: saved.mascot !== false,
  motion: saved.motion !== false,
  token: saved.token || (saved.links && saved.links.usb && saved.links.usb.token) || ''
};
const save = () => { try { localStorage.setItem(modelKey, JSON.stringify(prefs)); } catch {} };

const makeButton = (id, name, glyph, action = id, detail = null) =>
  ({ id, name, icon: glyph, action, configured: detail !== '', detail });
const desktop = [
  makeButton('down','Bajar volumen','minus'), makeButton('up','Subir volumen','plus'),
  makeButton('mute','Silenciar salida','speaker'), makeButton('browser','Navegador','globe','open'),
  makeButton('files','Explorador','folder','open'), makeButton('obs','Abrir OBS','obs','open')
];
const obsButtons = [
  makeButton('scene-a','Escena principal','layers','scene','Principal'), makeButton('scene-b','Escena alterna','layers','scene','Alterna'),
  makeButton('mic','Micrófono','mic','mic','Mic/Aux'), makeButton('record','Grabación','record')
];
const discordButtons = [
  makeButton('discord-mute','Micrófono','mic'), makeButton('discord-deafen','Audio de llamada','headphones'),
  makeButton('discord-camera','Cámara','camera'), makeButton('discord-open','Abrir Discord','discord'),
  makeButton('discord-leave','Salir','hangup'),
  makeButton('discord-sound-1','Sonido 1','play','discord-sound','Solo en la PC'),
  makeButton('discord-sound-2','Sonido 2','play','discord-sound','Solo en la PC')
];
const spotifyButtons = [
  makeButton('spotify-toggle','Reproducir / Pausar','play'), makeButton('spotify-previous','Anterior','back'),
  makeButton('spotify-next','Siguiente','next'), makeButton('spotify-open','Abrir Spotify','spotify')
];
const spotifyOptions = [makeButton('spotify-shuffle','Aleatorio','shuffle'),makeButton('spotify-repeat','Repetir','repeat')];
const cameraButton = makeButton('windows-camera','Cámara de Windows','camera','open');
const sleepButton = makeButton('system-sleep','Suspender PC','pause');
let pendingRange = '';

function modeButton(action) {
  const id = 'spotify-' + action;
  return (snapshot && snapshot.spotifyButtons || []).find(item => item.action === id) ||
    spotifyOptions.find(item => item.id === id);
}

function paintModes(prefix, music) {
  for (const key of ['shuffle','repeat']) {
    const button = $(prefix + '-' + key);
    const enabled = key === 'shuffle' ? music.shuffle === true : ['list','track'].includes(music.repeat);
    const label = key === 'shuffle' ? 'Aleatorio' : 'Repetir · ' +
      ({list:'Playlist',track:'Canción',none:'Desactivado'}[music.repeat] || 'No disponible');
    button.setAttribute('aria-pressed', String(enabled));
    button.setAttribute('aria-label', label);
    button.title = label;
    button.classList.toggle('repeat-one', key === 'repeat' && music.repeat === 'track');
    button.disabled = !canUse(modeButton(key));
  }
}

function profileButton(key, fallback, id) {
  return ((snapshot && snapshot[key]) || fallback).find(button => button.id === id) ||
    { ...fallback.find(button => button.id === id), configured: false };
}

function paintIcon(button, glyph) {
  if (button.dataset.icon === glyph) return;
  button.dataset.icon = glyph;
  button.innerHTML = icon(glyph);
}

function renderLevel(key, value, muted = false) {
  const input = $(key + '-slider');
  const disabled = busy || value == null;
  if (input.disabled !== disabled) input.disabled = disabled;
  if (input.dataset.editing === 'true') return;
  input.value = value == null ? 0 : value;
  input.style.setProperty('--fill', input.value + '%');
  setText(key + '-value', value == null ? '—' : muted ? value + '% · Silenciado' : value + '%');
}

function bindRange(id, buttonId, key) {
  const input = $(id);
  input.addEventListener('input', () => {
    input.dataset.editing = 'true';
    if (key) setText(key + '-value', input.value + '%');
    input.style.setProperty('--fill', (100 * Number(input.value) / Number(input.max)) + '%');
  });
  input.addEventListener('change', async () => {
    delete input.dataset.editing;
    pendingRange = key ? key + '-level' : '';
    try { await run(makeButton(buttonId, '', ''), false, Number(input.value)); }
    finally { pendingRange = ''; render(); }
  });
  input.addEventListener('pointercancel', () => { delete input.dataset.editing; render(); });
  input.addEventListener('blur', () => { delete input.dataset.editing; render(); });
}
bindRange('volume-slider','system-volume','volume');
bindRange('mic-gain-slider','system-mic','mic-gain');
bindRange('spotify-volume-slider','spotify-volume','spotify-volume');
bindRange('spotify-progress','spotify-seek',null);

const demoTracks = [['Cristal azul','Nébula',204],['Luz de marea','Bruma',191],['Horizonte líquido','Nébula',228]];
let demoTrack = 0;
let snapshot = demo ? {
  system: { cpu: 32, ram: 58, disk: 17, volume: 64, muted: false, micGain: 60, micMuted: false, gpu: 12, canSleep: true },
  obs: { connected: true, scene: 'Principal', recording: false, micMuted: false },
  discord: { status: 'idle', muted: false, deafened: false, camera: false },
  spotify: { status: 'playing', title: demoTracks[0][0], artist: demoTracks[0][1], position: 62,
    duration: demoTracks[0][2], canToggle: true, canPrevious: true, canNext: true, canSeek: true, shuffle: false, repeat: "none", volume: 70 },
  desktop, obsButtons, discordButtons, spotifyButtons
} : null;
let link = demo ? 'usb' : 'offline';
let busy = false;
let polling = false;
let pairing = false;
let generation = 0;
let pollEpoch = 0;
let pendingId = '';
let artLoading = false;
let coverCache = { id: null, data: null, attempts: 0 };
let tileSignature = '';
let actionPage = 0;
let tracedRevision;
let pageCount = 1;
let reactionTimer, messageTimer, reactionLabel, noticeTimer;
const callbacks = new Map();
const tracing = !demo && window.PhoneBoxBridge && PhoneBoxBridge.isTracing && PhoneBoxBridge.isTracing();
let touchedAt = 0;
if (tracing) document.addEventListener('pointerdown', event => {
  if (event.target.closest('button')) touchedAt = performance.now();
}, true);

window.phoneBoxResponse = (id, status, body) => {
  const entry = callbacks.get(id);
  if (!entry) return;
  callbacks.delete(id);
  clearTimeout(entry.timeout);
  try { entry.finish({ status, data: body ? JSON.parse(body) : null }); }
  catch { entry.finish({ status, data: null }); }
};

function request(path, token, payload) {
  if (!window.PhoneBoxBridge) return Promise.resolve({ status: 0, data: null });
  return new Promise(resolve => {
    const id = String(++request.counter);
    const timeout = setTimeout(() => {
      callbacks.delete(id);
      resolve({ status: 0, data: null });
    }, path.startsWith('/api/spotify/library/') ? 23000 : 8500);
    callbacks.set(id, { finish: response => resolve({ ...response, bridge: id }), timeout });
    PhoneBoxBridge.request(id, token, path, payload == null ? '' : JSON.stringify(payload));
  });
}
request.counter = 0;

function setLink(next) {
  if (next === link) return;
  link = next;
  if (next === 'offline' && microphoneRunning) PhoneBoxBridge.stopUsbMicrophone();
  reactionLabel = null;
  $('mascot-panel').dataset.reaction = 'false';
  if (next === 'offline' && $('sleep-dialog').open) $('sleep-dialog').close();
  if (next === 'offline' && $('stop-dialog').open) $('stop-dialog').close();
  if (next === 'offline' && $('hangup-dialog').open) $('hangup-dialog').close();
  render();
}

function setMeter(key, value, label = null) {
  const output = $(key + '-value');
  const text = value == null ? '—' : (label || (value + '%'));
  if (output.textContent !== text) output.textContent = text;
  const track = $(key + '-track');
  track.classList.toggle('measured', value != null);
  const fill = (value == null ? 0 : value) + '%';
  if (track.style.getPropertyValue('--fill') !== fill) track.style.setProperty('--fill', fill);
}

function statusLine() {
  if (link === 'offline') return 'PC desconectada';
  if (prefs.profile === 'obs') {
    if (!snapshot || !snapshot.obs.connected) return `${linkNames[link]} · OBS desconectado`;
    return `${linkNames[link]} · ${snapshot.obs.recording ? 'Grabando' : 'Sin grabación'}`;
  }
  if (prefs.profile === 'discord') return discordLabel(discordStatus());
  if (prefs.profile === 'spotify') return spotifyNames[spotifyStatus().status] || spotifyNames.unavailable;
  return `PC conectada por ${linkNames[link]}`;
}

function discordStatus() {
  return link !== 'offline' && snapshot && snapshot.discord ? snapshot.discord.status : 'unknown';
}

function discordLabel(status) {
  return discordNames[status] || discordNames.unknown;
}

function spotifyStatus() {
  return link !== 'offline' && snapshot && snapshot.spotify || { status: 'unavailable' };
}

function canUse(button, ignoreBusy = false) {
  if (button.action === 'android-whatsapp') return Boolean(window.phoneBoxWhatsApp);
  if (link === 'offline' || (busy && !ignoreBusy) || !snapshot || button.configured === false) return false;
  if (['up','down','mute'].includes(button.action)) return snapshot.system.volume != null;
  if (button.action === 'system-volume') return snapshot.system.volume != null;
  if (button.action === 'system-mic-mute') return typeof snapshot.system.micMuted === 'boolean';
  if (button.action === 'system-mic') return snapshot.system.micGain != null;
  if (button.action === 'system-sleep') return snapshot.system.canSleep === true;
  if (button.action === 'spotify-seek') return spotifyStatus().canSeek;
  if (button.action === 'spotify-volume') return spotifyStatus().volume != null;
  if (button.action === 'spotify-shuffle') return spotifyStatus().shuffle != null;
  if (button.action === 'spotify-repeat') return spotifyStatus().repeat != null;
  if (button.action === 'mic') return snapshot.obs.connected && snapshot.obs.micMuted != null;
  if (['scene','record'].includes(button.action)) return snapshot.obs.connected;
  if (['discord-mute','discord-deafen','discord-camera'].includes(button.action)) return discordStatus() !== 'closed';
  if (button.action === 'discord-leave') return discordStatus() === 'active';
  if (button.action === 'spotify-toggle') return spotifyStatus().canToggle;
  if (button.action === 'spotify-previous') return spotifyStatus().canPrevious;
  if (button.action === 'spotify-next') return spotifyStatus().canNext;
  return true;
}

function render() {
  if (window.refreshAero) window.refreshAero();
  const active = prefs.profile === 'obs';
  const online = link !== 'offline';
  const system = snapshot ? snapshot.system : {};
  const obs = snapshot ? snapshot.obs : {};
  const obsAvailable = online && obs.connected;
  $('phonebox').dataset.link = link;
  $('phonebox').dataset.motion = prefs.motion ? 'on' : 'off';

  setText('link-state', demo ? 'Datos simulados' : linkNames[link]);
  renderMicrophone();
  if (!window.updateClockPanel) for (const key of Object.keys(names)) $(key + '-tab').setAttribute('aria-pressed', String(prefs.profile === key));

  if (window.updateClockPanel) {
    window.updateClockPanel();
    // El resto de la cuadrícula se reconstruye al volver a su perfil.
    if (!$('standby').hidden) return;
  }
  $('metrics').dataset.stale = String(!online);
  const spotifyProfile = prefs.profile === 'spotify';
  if (window.updateSpotifyLibrary) window.updateSpotifyLibrary(spotifyProfile, online);
  $('telemetry').hidden = spotifyProfile;
  $('spotify-music').hidden = !spotifyProfile;
  $('metrics').dataset.profile = prefs.profile;
  $('metrics').setAttribute('aria-labelledby', spotifyProfile ? 'music-title' : 'metrics-title');
  $('phonebox').dataset.profile = prefs.profile;
  for (const key of ['cpu','ram','disk','gpu']) setMeter(key, online ? system[key] : null);
  $('gpu-metric').hidden = !online || system.gpu == null;
  // Si el equipo declara RPM y el máximo nominal, usar el cuarto hueco sin estimar valores.
  const hasFan = online && Number.isFinite(system.fanRpm) && system.fanRpm >= 0 && system.fanMaxRpm > 0;
  if (hasFan && !$('fan-metric')) $('disk-metric').insertAdjacentHTML('afterend', meter('fan','FAN · RPM'));
  if ($('fan-metric')) {
    $('fan-metric').hidden = !hasFan;
    $('disk-metric').hidden = hasFan;
    if (hasFan) setMeter('fan', Math.min(100, 100 * system.fanRpm / system.fanMaxRpm), String(system.fanRpm));
  }
  $('metric-note').hidden = !online || system.ramTotalGiB == null;
  setText('metric-note', online && system.ramTotalGiB != null ? `RAM · ${system.ramUsedGiB} / ${system.ramTotalGiB} GiB` : '');
  renderLevel('volume', online ? system.volume : null, system.muted);
  renderLevel('mic-gain', online ? system.micGain : null);
  const musicControls = spotifyStatus();
  paintModes('media', musicControls);
  const playing = musicControls.status === 'playing';
  paintIcon($('media-toggle'), playing ? 'pause' : 'play');
  $('media-toggle').setAttribute('aria-label', playing ? 'Pausar Spotify' : 'Reproducir Spotify');
  for (const action of ['previous','toggle','next'])
    $('media-' + action).disabled = !canUse(profileButton('spotifyButtons', spotifyButtons, 'spotify-' + action));

  $('mascot-panel').hidden = !prefs.mascot;
  $('phonebox').dataset.mascot = String(prefs.mascot);
  $('nozomi').hidden = !prefs.mascot;
  $('mascot-info').hidden = !prefs.mascot;
  document.querySelector('.mascot-label').hidden = !prefs.mascot;
  $('mascot-info').textContent = reactionLabel || statusLine();
  if (!$('mascot-message').hidden) $('mascot-message').textContent = statusLine();

  $('obs-details').hidden = !active;
  $('obs-details').dataset.recording = String(Boolean(obsAvailable && obs.recording));
  $('obs-state').textContent = obsAvailable ? 'OBS conectado' : 'OBS desconectado';
  $('scene-state').textContent = obsAvailable ? `Escena · ${obs.scene || '—'}` : '';
  $('mic-state').textContent = obsAvailable ? `Micrófono · ${obs.micMuted == null ? 'sin configurar' : obs.micMuted ? 'silenciado' : 'activo'}` : '';
  $('record-state').textContent = obsAvailable ? (obs.recording ? '● Grabando' : 'Sin grabación') : '';

  const status = discordStatus();
  const discordActive = prefs.profile === 'discord';
  $('discord-state').hidden = !discordActive;
  $('discord-state').textContent = discordLabel(status);
  const discordAlert = !discordActive && ['active','incoming'].includes(status);
  $('discord-tab').dataset.alert = String(discordAlert);
  $('discord-tab').setAttribute('aria-label', discordAlert ? `Discord · ${discordLabel(status)}` : 'Discord');
  const hint = discordAlert ? `Discord · ${discordLabel(status)}` : online ? 'Enlace local activo' : 'Conecta desde Ajustes';
  const linkHint = demo ? `Datos simulados · ${hint}` : hint;
  if ($('hint').textContent !== linkHint) $('hint').textContent = linkHint;
  const music = spotifyStatus();
  renderSpotify(music);
  const fallback = { desktop, obs: obsButtons, discord: discordButtons, spotify: spotifyButtons };
  const buttonsForProfile = { desktop: 'desktop', obs: 'obsButtons', discord: 'discordButtons', spotify: 'spotifyButtons' };
  let buttons = snapshot && snapshot[buttonsForProfile[prefs.profile]] || fallback[prefs.profile];
  if (discordActive && demo && status === 'incoming')
    buttons = [makeButton('discord-answer','Aceptar','check'), makeButton('discord-decline','Rechazar','close'), ...buttons];
  const discord = snapshot && snapshot.discord || {};
  const synced = snapshot && Array.isArray(snapshot.quickAccess);
  if (!synced && prefs.profile === 'spotify') buttons = buttons.concat(spotifyOptions);
  buttons = buttons.filter(button => !button.hidden);
  const desktopExtras = prefs.profile !== 'desktop' || !snapshot ? [] : synced ? snapshot.quickAccess : [
    ...['discord-open','discord-mute'].map(id => profileButton('discordButtons', discordButtons, id)),
    profileButton('obsButtons', obsButtons, 'record'),
    profileButton('spotifyButtons', spotifyButtons, 'spotify-open'),
    cameraButton, ...(system.canSleep ? [sleepButton] : [])
  ];
  const views = buttons.concat(desktopExtras).map(button => ({
    ...button,
    detail: button.action === 'spotify-repeat' ? ({ none: 'Desactivado', list: 'Lista', track: 'Pista' }[music.repeat] || null) : button.detail,
    enabled: Boolean(canUse(button, true)),
    selected: online && (button.action === 'spotify-shuffle' && music.shuffle === true ||
      button.action === 'spotify-repeat' && music.repeat && music.repeat !== 'none' || button.action === 'mute' && system.muted || obsAvailable &&
      (button.action === 'scene' && obs.scene === button.detail || button.action === 'mic' && obs.micMuted) ||
      button.action === 'discord-mute' && discord.muted || button.action === 'discord-deafen' && discord.deafened ||
      button.action === 'discord-camera' && discord.camera || button.action === 'spotify-toggle' && music.status === 'playing'),
    playing: button.action === 'spotify-toggle' && music.status === 'playing',
    recording: Boolean(button.action === 'record' && obsAvailable && obs.recording)
  }));
  const ordered = views.slice(0, buttons.length);
  if (prefs.profile === 'desktop' && window.phoneBoxWhatsApp) {
    const slot = Number.isInteger(snapshot && snapshot.whatsAppSlot) ? snapshot.whatsAppSlot
      : Number.isInteger(prefs.waSlot) ? prefs.waSlot : 5;
    if (slot !== prefs.waSlot) { prefs.waSlot = slot; save(); }
    if (slot >= 0) ordered.splice(Math.min(slot, ordered.length), 0,
      { ...makeButton('android-whatsapp','WhatsApp','whatsapp'), enabled: true });
  }
  // El editor define el orden de lectura. No reagrupar por tipo de acción.
  const pages = [];
  function paginate(title, items) {
    for (let i = 0; i < items.length; i += 6)
      pages.push([[title, items.slice(i, i + 6)]]);
  }
  paginate(names[prefs.profile], ordered);
  const quickStart = pages.length;
  paginate('Accesos rápidos', views.slice(buttons.length));
  pageCount = Math.max(1, pages.length);
  actionPage = Math.min(actionPage, pageCount - 1);
  setText('actions-title', actionPage >= quickStart && desktopExtras.length ? 'Accesos rápidos'
    : ['desktop','spotify'].includes(prefs.profile) ? 'Acciones' : names[prefs.profile]);
  $('pager').hidden = pageCount === 1;
  $('page-prev').disabled = actionPage === 0;
  $('page-next').disabled = actionPage >= pageCount - 1;
  const count = `${actionPage + 1} / ${pageCount}`;
  if ($('page-count').textContent !== count) $('page-count').textContent = count;
  const signature = JSON.stringify([prefs.profile, actionPage, pages[actionPage]]);
  if (signature === tileSignature) { paintPending(); return; }
  tileSignature = signature;
  const grid = $('action-grid');
  const focusedId = document.activeElement && document.activeElement.getAttribute('data-id');
  const scroll = $('controls-scroll');
  const offset = scroll.scrollTop;
  grid.textContent = '';
  const page = pages[actionPage] || [];
  grid.classList.toggle('split-actions', page.length === 2);
  for (const [group, items] of page) {
    const section = document.createElement('section');
    section.className = 'action-group';
    const tiles = document.createElement('div');
    tiles.className = 'action-grid';
    tiles.append(...items.map(view => actionTile(view, status)));
    section.setAttribute('aria-label', group);
    section.append(tiles);
    grid.append(section);
  }
  scroll.scrollTop = offset;
  if (focusedId) {
    const focused = Array.from(grid.querySelectorAll('.tile')).find(tile => tile.dataset.id === focusedId);
    if (focused) focused.focus({ preventScroll: true });
  }
  paintPending();
}

function paintPending() {
  document.querySelectorAll('#action-grid .tile').forEach(tile => {
    const disabled = busy && tile.dataset.id !== 'android-whatsapp' || tile.dataset.available !== 'true';
    if (tile.disabled !== disabled) tile.disabled = disabled;
    tile.classList.toggle('pending', tile.dataset.id === pendingId);
  });
  document.querySelectorAll('.level').forEach(level => level.classList.toggle('pending', level.id === pendingRange));
}

function setText(id, value) {
  const node = $(id);
  if (node.textContent !== value) node.textContent = value;
}

function elapsed(seconds) {
  const minutes = Math.floor(seconds / 60);
  return minutes + ':' + String(seconds % 60).padStart(2, '0');
}

function renderSpotify(music) {
  $('spotify-card').hidden = prefs.profile !== 'spotify';
  if ($('spotify-card').hidden) return;
  setText('spotify-title', music.title || '—');
  setText('spotify-artist', music.artist || '');
  setText('spotify-status', spotifyNames[music.status] || spotifyNames.unavailable);
  const hasProgress = Number.isFinite(music.position) && music.duration > 0;
  $('spotify-time').hidden = !hasProgress;
  const progress = $('spotify-progress');
  progress.disabled = busy || !music.canSeek || !hasProgress;
  if (hasProgress && progress.dataset.editing !== 'true') {
    progress.max = music.duration;
    progress.value = music.position;
    progress.style.setProperty('--fill', (100 * music.position / music.duration) + '%');
    setText('spotify-clock', elapsed(music.position) + ' / ' + elapsed(music.duration));
  }
  $('spotify-music').dataset.playing = String(music.status === 'playing');
  renderLevel('spotify-volume', music.volume);
  const img = $('spotify-art');
  const picture = coverCache.id && music.coverId === coverCache.id && coverCache.data;
  img.hidden = !picture;
  if (picture && img.getAttribute('src') !== picture) img.src = picture;
  if (!picture && img.hasAttribute('src')) img.removeAttribute('src');
}

async function loadCover() {
  const id = spotifyStatus().coverId;
  if (demo || !id || (prefs.profile !== 'spotify' && !$('phonebox').classList.contains('clock-open')) || artLoading || polling) return;
  if (coverCache.id !== id) coverCache = { id, data: null, attempts: 0 };
  if (coverCache.data || coverCache.attempts >= 3) return;
  artLoading = true;
  coverCache.attempts++;
  try {
    const result = await request('/api/spotify/cover/' + id, prefs.token);
    if (spotifyStatus().coverId === id && result.status === 200 && result.data &&
        /^data:image\/(png|jpeg|webp);base64,/.test(result.data.data)) {
      coverCache.data = result.data.data;
      renderSpotify(spotifyStatus());
      if (window.updateClockPanel) window.updateClockPanel();
    }
  } finally { artLoading = false; }
}

function actionTile(view, status) {
  const tile = document.createElement('button');
  tile.type = 'button';
  tile.className = 'tile';
  tile.dataset.id = view.id;
  tile.dataset.active = String(Boolean(view.selected));
  tile.dataset.recording = String(view.recording);
  tile.dataset.available = String(view.enabled);
  tile.disabled = busy && view.action !== 'android-whatsapp' || !view.enabled;
  tile.innerHTML = '<i class="tile-icon">' + icon(view.recording && view.icon === 'record' ? 'stop'
    : view.playing && view.icon === 'play' ? 'pause' : view.icon) + '</i>';
  const label = document.createElement('span');
  label.textContent = view.action === 'spotify-toggle' && view.name === 'Reproducir / Pausar'
    ? (view.playing ? 'Pausar' : 'Reproducir') : view.name;
  if (label.textContent !== view.name) tile.setAttribute('aria-label', label.textContent);
  tile.append(label);
  if (view.action === 'android-whatsapp') {
    tile.classList.add('wa-tile');
    tile.querySelector('.tile-icon').innerHTML = '<img src="whatsapp.png" alt="">';
  }
  const reason = view.reason || (view.action === 'discord-leave' && status !== 'active' ? 'Sin llamada activa'
    : ['discord-mute','discord-deafen','discord-camera'].includes(view.action) && status === 'closed' ? 'Discord cerrado' : '');
  if (view.action === 'record' || reason || view.configured === false || view.detail) {
    const detail = document.createElement('small');
    detail.textContent = view.action === 'record' ? (view.recording ? 'Detener' : 'Iniciar')
      : reason || (view.configured === false ? 'Configurar en Windows' : view.detail);
    tile.dataset.detail = 'true';
    tile.title = detail.textContent;
    tile.setAttribute('aria-label', view.name + ' · ' + detail.textContent);
    tile.append(detail);
  }
  tile.addEventListener('click', () => run(view));
  return tile;
}

function feedback(message, confirmed = false) {
  const notice = $('feedback');
  notice.textContent = message;
  notice.hidden = !message;
  clearTimeout(noticeTimer);
  if (message) noticeTimer = setTimeout(() => { notice.hidden = true; }, 2800);
  if (!confirmed) return;
  clearTimeout(reactionTimer);
  reactionLabel = statusLine();
  $('mascot-panel').dataset.reaction = 'true';
  $('mascot-info').textContent = reactionLabel;
  reactionTimer = setTimeout(() => {
    reactionLabel = null;
    $('mascot-panel').dataset.reaction = 'false';
    $('mascot-info').textContent = statusLine();
  }, 950);
}

function requestId() {
  if (crypto.randomUUID) return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 15) | 64;
  bytes[8] = (bytes[8] & 63) | 128;
  const hex = Array.from(bytes, value => value.toString(16).padStart(2, '0')).join('');
  return [hex.slice(0,8), hex.slice(8,12), hex.slice(12,16), hex.slice(16,20), hex.slice(20)].join('-');
}

async function poll() {
  if (demo || busy || polling || pairing || artLoading) return;
  if (!prefs.token) { setLink('offline'); return; }
  polling = true;
  const version = generation;
  const epoch = pollEpoch;
  try {
    const response = await request('/api/state', prefs.token);
    if (generation !== version || epoch !== pollEpoch || busy) return;
    if (response.status === 200 && response.data && response.data.system) {
      snapshot = response.data;
      if (tracing && Array.isArray(snapshot.quickAccess) && tracedRevision !== snapshot.revision) {
        tracedRevision = snapshot.revision;
        PhoneBoxBridge.timing("Accesos sincronizados: " + snapshot.quickAccess.length);
      }
      if (Number.isInteger(snapshot.whatsAppSlot) && snapshot.whatsAppSlot !== prefs.waSlot) {
        prefs.waSlot = snapshot.whatsAppSlot;
        save();
      }
      link = 'usb';
      render();
    } else {
      setLink('offline');
      if (response.status === 401) {
        prefs.token = '';
        save();
        feedback('Genera un código nuevo para recuperar el enlace.');
      }
    }
  } finally { polling = false; }
  void loadCover();
}

function simulate(button, intent, value) {
  const { system, obs, discord, spotify } = snapshot;
  if (button.action === 'system-volume') system.volume = value;
  if (button.action === 'system-mic-mute') system.micMuted = !system.micMuted;
  if (button.action === 'system-mic') system.micGain = value;
  if (button.action === 'spotify-volume') spotify.volume = value;
  if (button.action === 'spotify-seek') spotify.position = value;
  if (button.action === 'spotify-shuffle') spotify.shuffle = !spotify.shuffle;
  if (button.action === 'spotify-repeat') spotify.repeat = { none: 'list', list: 'track', track: 'none' }[spotify.repeat];
  if (button.action === 'down') system.volume = Math.max(0, system.volume - 5);
  if (button.action === 'up') system.volume = Math.min(100, system.volume + 5);
  if (button.action === 'mute') system.muted = !system.muted;
  if (button.action === 'scene') obs.scene = button.detail;
  if (button.action === 'mic') obs.micMuted = !obs.micMuted;
  if (button.action === 'record') obs.recording = intent === 'start';
  if (button.action === 'discord-mute') discord.muted = !discord.muted;
  if (button.action === 'discord-deafen') discord.deafened = !discord.deafened;
  if (button.action === 'discord-camera') discord.camera = !discord.camera;
  if (button.action === 'discord-answer') discord.status = 'active';
  if (['discord-leave','discord-decline'].includes(button.action)) discord.status = 'idle';
  if (button.action === 'spotify-toggle') spotify.status = spotify.status === 'playing' ? 'paused' : 'playing';
  if (['spotify-next','spotify-previous'].includes(button.action)) {
    demoTrack = (demoTrack + (button.action === 'spotify-next' ? 1 : -1) + demoTracks.length) % demoTracks.length;
    const [title, artist, duration] = demoTracks[demoTrack];
    Object.assign(spotify, { title, artist, duration, position: 0 });
  }
  $('demo-discord').value = discord.status;
  feedback('', true);
  render();
}

let pendingStop;
async function run(button, confirmed = false, value = null) {
  if (button.action === 'android-whatsapp' && window.phoneBoxWhatsApp) {
    window.phoneBoxWhatsApp.open();
    return;
  }
  if (!canUse(button)) return;
  let intent = null;
  if (button.action === 'system-sleep') {
    if (!confirmed) { $('sleep-dialog').showModal(); return; }
    intent = 'confirm';
  }
  if (button.action === 'discord-leave' && !confirmed) {
    $('hangup-dialog').showModal();
    return;
  }
  if (button.action === 'record') {
    if (confirmed && (!snapshot.obs.recording || !pendingStop || pendingStop.session !== snapshot.session ||
        pendingStop.revision !== snapshot.revision)) {
      feedback('Cambió la grabación o el perfil. Vuelve a pulsar.');
      return;
    }
    intent = snapshot.obs.recording ? 'stop' : 'start';
    if (intent === 'stop' && !confirmed) {
      pendingStop = { button, session: snapshot.session, revision: snapshot.revision };
      $('stop-dialog').showModal();
      return;
    }
  }
  if (demo) { simulate(button, intent, value); return; }
  const token = prefs.token;
  const version = generation;
  const payload = { session: snapshot.session, revision: snapshot.revision,
    requestId: requestId(), buttonId: button.id, intent, value };
  const now = performance.now();
  const touch = tracing && now - touchedAt < 1000 ? touchedAt : now;
  let painted = null;
  pollEpoch++;
  busy = true;
  pendingId = button.id;
  feedback('');
  render();
  if (tracing) requestAnimationFrame(() => requestAnimationFrame(() => { painted = Math.round(performance.now() - touch); }));
  try {
    const reply = await request('/api/action', token, payload);
    if (version !== generation) return;
    if (reply.status === 200 && reply.data) {
      for (const source of ['system','obs','spotify'])
        if (reply.data[source]) snapshot[source] = reply.data[source];
      const unconfirmed = button.action.indexOf('spotify-') === 0 ||
        ['hotkey','discord-mute','discord-deafen','discord-camera','discord-open'].includes(button.action);
      feedback(reply.data.ok ? '' : reply.data.message, reply.data.ok && !unconfirmed);
      if (tracing) {
        const confirmedMs = Math.round(performance.now() - touch);
        requestAnimationFrame(() => requestAnimationFrame(() =>
          PhoneBoxBridge.timing(`id=${payload.requestId} action=${button.action} bridge=${reply.bridge} visualMs=${painted} confirmedMs=${confirmedMs} confirmedPaintMs=${Math.round(performance.now() - touch)}`)));
      }
    }
    else {
      setLink('offline');
      feedback('Sin confirmación. Comprueba el estado al reconectar antes de volver a pulsar.');
    }
  } finally {
    pollEpoch++;
    busy = false;
    pendingId = '';
    render();
    void poll();
  }
}

function setProfile(profile) {
  if (window.phoneBoxWhatsApp) window.phoneBoxWhatsApp.close();
  if (prefs.profile !== profile) actionPage = 0;
  prefs.profile = profile;
  save();
  render();
  $('controls-scroll').scrollTop = 0;
  void loadCover();
}

$('desktop-tab').onclick = () => setProfile('desktop');
$('obs-tab').onclick = () => setProfile('obs');
$('discord-tab').onclick = () => setProfile('discord');
$('spotify-tab').onclick = () => setProfile('spotify');
function changePage(step) {
  actionPage = Math.max(0, Math.min(actionPage + step, pageCount - 1));
  $('controls-scroll').scrollTop = 0;
  render();
}
$('page-prev').onclick = () => changePage(-1);
$('page-next').onclick = () => changePage(1);
$('keep-call').onclick = () => $('hangup-dialog').close();
$('end-call').onclick = () => {
  $('hangup-dialog').close();
  const buttons = snapshot && snapshot.discordButtons || [];
  const leave = buttons.find(button => button.action === 'discord-leave');
  if (leave) void run(leave, true);
};
for (const mode of ['shuffle','repeat']) $('media-' + mode).onclick = () => run(modeButton(mode));
for (const action of ['previous','toggle','next'])
  $('media-' + action).onclick = () => run(profileButton('spotifyButtons', spotifyButtons, 'spotify-' + action));
$('cancel-sleep').onclick = () => $('sleep-dialog').close();
$('confirm-sleep').onclick = () => { $('sleep-dialog').close(); void run(sleepButton, true); };
$('nozomi').onclick = () => {
  if (prefs.motion && !reducedMotion.matches) greet();
  const message = $('mascot-message');
  message.textContent = statusLine();
  message.hidden = false;
  clearTimeout(messageTimer);
  messageTimer = setTimeout(() => { message.hidden = true; }, 3400);
};
$('keep-recording').onclick = () => $('stop-dialog').close();
$('stop-recording').onclick = () => {
  $('stop-dialog').close();
  if (pendingStop) void run(pendingStop.button, true);
};
$('settings').onclick = () => $('settings-dialog').showModal();
$('close-settings').onclick = () => $('settings-dialog').close();

const microphoneAvailable = !demo && typeof PhoneBoxBridge !== 'undefined'
  && typeof PhoneBoxBridge.hasUsbMicrophone === 'function' && PhoneBoxBridge.hasUsbMicrophone();
let microphoneRunning = false;
let microphoneDetail = '';
function renderMicrophone() {
  if (!microphoneAvailable) return;
  const online = link === 'usb';
  const transmitting = online && microphoneRunning && microphoneDetail.indexOf('Transmitiendo') === 0;
  $('microphone-indicator').hidden = !transmitting;
  setText('microphone-status', !online ? 'Sin conexión' : transmitting ? 'Transmitiendo' : microphoneRunning ? 'Conectando…' : 'Listo');
  setText('microphone-detail', microphoneDetail || 'Se detiene al retirar el cable o salir de la app.');
  setText('microphone-toggle', microphoneRunning ? 'Detener' : 'Iniciar');
  $('microphone-toggle').disabled = !online && !microphoneRunning;
}
if (microphoneAvailable) {
  $('microphone-open').hidden = false;
  $('microphone-open').onclick = () => {
    $('settings-dialog').close();
    $('microphone-dialog').showModal();
  };
  $('close-microphone').onclick = () => $('microphone-dialog').close();
  $('microphone-toggle').onclick = () => {
    if (microphoneRunning) PhoneBoxBridge.stopUsbMicrophone();
    else if (link === 'usb' && prefs.token) PhoneBoxBridge.startUsbMicrophone(prefs.token);
  };
  window.phoneBoxMicrophoneStatus = (running, detail) => {
    microphoneRunning = running;
    microphoneDetail = detail;
    renderMicrophone();
  };
}

$('show-nozomi').checked = prefs.mascot;
$('animate-nozomi').checked = prefs.motion;
$('show-nozomi').onchange = event => { prefs.mascot = event.target.checked; if (!prefs.mascot) stopGreeting(); save(); render(); };
$('animate-nozomi').onchange = event => { prefs.motion = event.target.checked; if (!prefs.motion) stopGreeting(); save(); render(); };

if (demo) {
  $('demo-link').onchange = event => setLink(event.target.value);
  $('demo-obs').onchange = event => { snapshot.obs.connected = event.target.checked; render(); };
  $('demo-discord').onchange = event => { snapshot.discord.status = event.target.value; render(); };
  setInterval(() => {
    if (link === 'offline') return;
    const values = snapshot.system;
    values.cpu = 28 + Math.round(8 * Math.sin(Date.now() / 4600));
    values.disk = 14 + Math.round(7 * Math.cos(Date.now() / 3800));
    if (snapshot.spotify.status === 'playing')
      snapshot.spotify.position = Math.min(snapshot.spotify.duration, snapshot.spotify.position + 2);
    render();
  }, 1600);
} else {
  $('forget').onclick = () => {
    generation++;
    prefs.token = '';
    save();
    setLink('offline');
    $('pair-status').textContent = 'Enlace olvidado en este teléfono.';
  };
  $('pair').onclick = async () => {
    if (pairing || busy) return;
    const code = $('code').value.trim();
    const status = $('pair-status');
    if (!/^\d{6}$/.test(code)) {
      status.textContent = 'Introduce los seis dígitos del editor de Windows.';
      return;
    }
    pairing = true;
    $('pair').disabled = $('forget').disabled = true;
    generation++;
    setLink('offline');
    status.textContent = 'Conectando a Windows…';
    try {
      const result = await request('/api/pair', '', { code });
      if (result.status !== 200 || !result.data || !result.data.token) {
        status.textContent = (result.data && result.data.error) ||
          'Sin conexión. Revisa Stream Deck, el cable de datos y la autorización USB.';
        return;
      }
      prefs.token = result.data.token;
      save();
      $('code').value = '';
      status.textContent = 'Teléfono emparejado.';
      $('settings-dialog').close();
    } finally {
      pairing = false;
      $('pair').disabled = $('forget').disabled = false;
      void poll();
    }
  };
  setInterval(poll, 1200);
  void poll();
}
render();

const art = document.querySelector('.nozomi-art');
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

// El WebP tiene una sola vuelta de 25 fotogramas (1920 ms).
let greeting, greetingTimer, greetingId = 0;
function stopGreeting() {
  clearTimeout(greetingTimer);
  if (tracing && greeting) PhoneBoxBridge.timing('saludo fin ' + Math.round(performance.now()));
  if (greeting) greeting.remove();
  greeting = null;
  art.style.visibility = '';
}
function greet() {
  if (greeting || !prefs.mascot || document.hidden) return;
  const image = new Image();
  greeting = image;
  image.alt = '';
  image.className = 'nozomi-wave';
  image.onload = () => {
    if (greeting !== image) return;
    const box = art.parentElement;
    box.classList.remove('blink', 'idle-shift');
    box.append(image);
    art.style.visibility = 'hidden';
    if (tracing) PhoneBoxBridge.timing('saludo inicio ' + Math.round(performance.now()) + ' ancho=' + image.offsetWidth);
    greetingTimer = setTimeout(stopGreeting, 1920);
  };
  image.onerror = () => { if (greeting === image) stopGreeting(); };
  // Nueva URL para que Chromium vuelva al fotograma inicial del WebP.
  image.src = 'Nozomi_Saludo.webp?play=' + (++greetingId);
}
document.addEventListener('visibilitychange', () => { if (document.hidden) stopGreeting(); });
reducedMotion.addListener(() => { if (reducedMotion.matches) stopGreeting(); });

function idleAnimation(name, minimum, variation) {
  setTimeout(() => {
    if (!greeting && prefs.mascot && prefs.motion && !document.hidden && !reducedMotion.matches) {
      const portrait = art.parentElement;
      portrait.classList.add(name);
      setTimeout(() => portrait.classList.remove(name), name === 'blink' ? 210 : 2400);
    }
    idleAnimation(name, minimum, variation);
  }, minimum + Math.random() * variation);
}
idleAnimation('blink', 2900, 4000);
idleAnimation('idle-shift', 8500, 9000);
