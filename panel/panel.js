'use strict';
const demo = document.documentElement.dataset.mode === 'demo';
const $ = id => document.getElementById(id);
const names = { desktop: 'Escritorio', obs: 'OBS' };
const linkNames = { usb: 'USB', offline: 'PC desconectada' };
const control = (id, label, glyph) => `<button type="button" id="${id}" aria-label="${label}" title="${label}">${icon(glyph)}</button>`;
const meter = (key, label, glyph) => `<div class="metric">
  <div class="tile-line"><span>${icon(glyph)}${label}</span><output id="${key}-value" aria-label="${label}">—</output></div>
  <div id="${key}-track" class="track" aria-hidden="true"><i></i></div></div>`;

$('phonebox').innerHTML = `
  <header class="top glass">
    <div class="brand"><span class="brandmark">${icon('box')}</span><div><h1>PhoneBox</h1><small>Panel táctil para Windows</small></div></div>
    <div class="top-tools">
      ${demo ? '<span class="pill simulated">Datos simulados</span>' : ''}
      <span class="pill" id="active-profile">Escritorio</span>
      <span class="pill link-state" role="status"><i class="dot"></i><span id="link-state">PC desconectada</span></span>
      <button class="icon-btn" id="settings" aria-label="Ajustes" title="Ajustes">${icon('settings')}</button>
    </div>
  </header>
  <div class="grid">
    <section class="glass metrics" id="metrics" aria-labelledby="metrics-title">
      <div class="section-head">${icon('activity')}<h2 id="metrics-title">Rendimiento</h2></div>
      <div class="metric-list">${meter('cpu','CPU','cpu')}${meter('ram','RAM','ram')}${meter('disk','Disco','disk')}</div>
      <p class="metric-note" id="metric-note" role="status">Esperando datos de Windows</p>
    </section>
    <section class="glass mascot-panel" id="mascot-panel" aria-labelledby="nozomi-title">
      <div class="mascot-label"><span class="kicker">Mascota</span><h2 id="nozomi-title">Nozomi</h2></div>
      <button type="button" class="mascot" id="nozomi" aria-label="Nozomi, consultar estado">
        <span class="orb"></span><span class="portrait">
          <svg class="nozomi-art" width="560" height="1024" viewBox="0 0 560 1024"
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
      <div class="volume">
        <div class="volume-title"><span>Volumen de Windows</span><output id="volume-value" aria-label="Volumen de Windows">—</output></div>
        <div id="volume-track" class="track" aria-hidden="true"><i></i></div>
        <div class="volume-controls">${control('volume-down','Bajar volumen','minus')}${control('volume-mute','Silenciar salida','speaker')}${control('volume-up','Subir volumen','plus')}</div>
      </div>
    </section>
    <section class="glass actions" aria-labelledby="actions-title">
      <div class="actions-head"><div class="section-head">${icon('bolt')}<h2 id="actions-title">Acciones</h2></div></div>
      <nav class="tabs" aria-label="Perfiles">
        <button type="button" id="desktop-tab" aria-pressed="true">${icon('screen')} Escritorio</button>
        <button type="button" id="obs-tab" aria-pressed="false">${icon('obs')} OBS</button>
      </nav>
      <div id="action-grid" class="action-grid"></div>
      <div id="obs-details" class="obs-details" hidden>
        <strong id="obs-state">OBS desconectado</strong>
        <span id="scene-state"></span><span id="mic-state"></span><span id="record-state"></span>
      </div>
    </section>
  </div>
  <footer class="footer">
    <span>${icon('link')}<span id="hint"></span></span>
    <span id="feedback" role="status"></span>
  </footer>
  <dialog class="glass" id="settings-dialog" aria-labelledby="settings-title">
    <div class="dialog-head"><h2 id="settings-title">Ajustes</h2>
      <button class="icon-btn" id="close-settings" aria-label="Cerrar ajustes">${icon('close')}</button></div>
    <div class="dialog-body">
      <label class="toggle"><input type="checkbox" id="show-nozomi" checked> Mostrar a Nozomi</label>
      <label class="toggle"><input type="checkbox" id="animate-nozomi" checked> Animaciones de Nozomi</label>
      ${demo ? `
        <label for="demo-link">Estado simulado</label>
        <select id="demo-link"><option value="usb">USB</option><option value="offline">PC desconectada</option></select>
        <label class="toggle"><input type="checkbox" id="demo-obs" checked> OBS disponible</label>` : `
        <label>Código de emparejamiento<input id="code" autocomplete="off" spellcheck="false" inputmode="numeric" maxlength="6" placeholder="000000"></label>
        <small class="status-note" id="pair-help">Genera un código en el editor de Windows.</small>
        <p class="status-note" id="pair-status" role="status"></p>`}
    </div>
    ${demo ? '' : '<div class="dialog-actions"><button type="button" class="soft" id="forget">Olvidar enlace</button><button type="button" class="soft primary" id="pair">Emparejar</button></div>'}
  </dialog>
  <dialog class="glass" id="stop-dialog" aria-labelledby="stop-title">
    <h2 id="stop-title">¿Detener grabación?</h2>
    <p class="dialog-body">OBS finalizará y guardará la grabación actual.</p>
    <div class="dialog-actions">
      <button type="button" class="soft" id="keep-recording" autofocus>Seguir grabando</button>
      <button type="button" class="soft danger" id="stop-recording">Detener grabación</button>
    </div>
  </dialog>`;

const modelKey = demo ? 'phonebox-demo' : 'phonebox-live';
let saved = {};
try { saved = JSON.parse(localStorage.getItem(modelKey) || '{}') || {}; } catch {}
const prefs = {
  profile: saved.profile === 'obs' ? 'obs' : 'desktop',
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
let snapshot = demo ? {
  system: { cpu: 32, ram: 58, disk: 17, volume: 64, muted: false },
  obs: { connected: true, scene: 'Principal', recording: false, micMuted: false },
  desktop, obsButtons
} : null;
let link = demo ? 'usb' : 'offline';
let busy = false;
let polling = false;
let pairing = false;
let generation = 0;
let tileSignature = '';
let reactionTimer, messageTimer, reactionLabel;
const callbacks = new Map();

window.phoneBoxResponse = (id, status, body) => {
  const entry = callbacks.get(id);
  if (!entry) return;
  callbacks.delete(id);
  clearTimeout(entry.timeout);
  try { entry.finish({ status, data: body ? JSON.parse(body) : null }); }
  catch { entry.finish({ status: 0, data: null }); }
};

function request(path, token, payload) {
  if (!window.PhoneBoxBridge) return Promise.resolve({ status: 0, data: null });
  return new Promise(resolve => {
    const id = String(++request.counter);
    const timeout = setTimeout(() => {
      callbacks.delete(id);
      resolve({ status: 0, data: null });
    }, 8500);
    callbacks.set(id, { finish: resolve, timeout });
    PhoneBoxBridge.request(id, token, path, payload == null ? '' : JSON.stringify(payload));
  });
}
request.counter = 0;

function setLink(next) {
  if (next === link) return;
  link = next;
  reactionLabel = null;
  $('mascot-panel').dataset.reaction = 'false';
  if (next === 'offline' && $('stop-dialog').open) $('stop-dialog').close();
  render();
}

function setMeter(key, value, label = null) {
  const output = $(key + '-value');
  output.textContent = value == null ? '—' : (label || (value + '%'));
  $(key + '-track').style.setProperty('--fill', (value == null ? 0 : value) + '%');
}

function statusLine() {
  if (link === 'offline') return 'PC desconectada';
  if (prefs.profile === 'obs') {
    if (!snapshot || !snapshot.obs.connected) return `${linkNames[link]} · OBS desconectado`;
    return `${linkNames[link]} · ${snapshot.obs.recording ? 'Grabando' : 'Sin grabación'}`;
  }
  return `PC conectada por ${linkNames[link]}`;
}

function canUse(button) {
  if (link === 'offline' || busy || !snapshot || button.configured === false) return false;
  if (['up','down','mute'].includes(button.action)) return snapshot.system.volume != null;
  if (button.action === 'mic') return snapshot.obs.connected && snapshot.obs.micMuted != null;
  if (['scene','record'].includes(button.action)) return snapshot.obs.connected;
  return true;
}

function render() {
  const active = prefs.profile === 'obs';
  const online = link !== 'offline';
  const system = snapshot ? snapshot.system : {};
  const obs = snapshot ? snapshot.obs : {};
  const obsAvailable = online && obs.connected;
  $('phonebox').dataset.link = link;
  $('phonebox').dataset.motion = prefs.motion ? 'on' : 'off';
  $('active-profile').textContent = names[prefs.profile];
  $('link-state').textContent = linkNames[link];
  $('desktop-tab').setAttribute('aria-pressed', String(!active));
  $('obs-tab').setAttribute('aria-pressed', String(active));

  $('metrics').dataset.stale = String(!online);
  $('metric-note').textContent = online ? 'Disco · actividad total' : snapshot ? 'Datos desactualizados' : 'Esperando datos de Windows';
  for (const key of ['cpu','ram','disk']) setMeter(key, system[key]);
  setMeter('volume', system.volume, system.muted ? `${system.volume}% · Silenciado` : null);
  $('volume-mute').innerHTML = icon(system.muted ? 'muted' : 'speaker');
  $('volume-mute').setAttribute('aria-pressed', String(Boolean(system.muted)));
  $('volume-mute').setAttribute('aria-label', system.muted ? 'Restaurar salida' : 'Silenciar salida');
  for (const key of ['down','mute','up']) $('volume-' + key).disabled = !canUse({ action: key });

  $('nozomi').hidden = !prefs.mascot;
  $('mascot-info').hidden = !prefs.mascot;
  document.querySelector('.mascot-label').hidden = !prefs.mascot;
  $('mascot-info').textContent = reactionLabel || statusLine();
  if (!$('mascot-message').hidden) $('mascot-message').textContent = statusLine();
  $('hint').textContent = demo ? 'Demostración interactiva' : online ? 'Enlace local activo' : 'Conecta desde Ajustes';

  $('obs-details').hidden = !active;
  $('obs-details').dataset.recording = String(Boolean(obsAvailable && obs.recording));
  $('obs-state').textContent = obsAvailable ? 'OBS conectado' : 'OBS desconectado';
  $('scene-state').textContent = obsAvailable ? `Escena · ${obs.scene || '—'}` : '';
  $('mic-state').textContent = obsAvailable ? `Micrófono · ${obs.micMuted == null ? 'sin configurar' : obs.micMuted ? 'silenciado' : 'activo'}` : '';
  $('record-state').textContent = obsAvailable ? (obs.recording ? '● Grabando' : 'Sin grabación') : '';

  const buttons = active ? (snapshot ? snapshot.obsButtons : obsButtons) : (snapshot ? snapshot.desktop : desktop);
  const views = buttons.map(button => ({
    ...button,
    enabled: Boolean(canUse(button)),
    selected: online && (button.action === 'mute' && system.muted || obsAvailable &&
      (button.action === 'scene' && obs.scene === button.detail || button.action === 'mic' && obs.micMuted)),
    recording: Boolean(button.action === 'record' && obsAvailable && obs.recording)
  }));
  const signature = JSON.stringify([prefs.profile, views]);
  if (signature === tileSignature) return;
  tileSignature = signature;
  const grid = $('action-grid');
  grid.dataset.profile = prefs.profile;
  const focusedId = document.activeElement && document.activeElement.getAttribute('data-id');
  grid.textContent = '';
  grid.append(...views.map(view => {
    const tile = document.createElement('button');
    tile.type = 'button';
    tile.className = 'tile';
    tile.dataset.id = view.id;
    tile.dataset.active = String(Boolean(view.selected));
    tile.dataset.recording = String(view.recording);
    tile.disabled = !view.enabled;
    tile.innerHTML = icon(view.recording && view.icon === 'record' ? 'stop' : view.icon);
    const label = document.createElement('span');
    label.textContent = view.name;
    tile.append(label);
    if (view.action === 'record' || view.configured === false || view.detail && !demo) {
      const detail = document.createElement('small');
      detail.textContent = view.action === 'record' ? (view.recording ? 'Detener' : 'Iniciar')
        : view.configured === false ? 'Configurar en Windows' : view.detail;
      tile.append(detail);
    }
    tile.addEventListener('click', () => run(view));
    return tile;
  }));
  if (focusedId) {
    const focused = Array.from(grid.children).find(tile => tile.dataset.id === focusedId);
    if (focused) focused.focus({ preventScroll: true });
  }
}

function feedback(message, confirmed = false) {
  $('feedback').textContent = message;
  if (!confirmed) return;
  clearTimeout(reactionTimer);
  reactionLabel = demo ? 'Acción simulada' : 'Acción confirmada';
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
  if (demo || busy || polling || pairing) return;
  if (!prefs.token) { setLink('offline'); return; }
  polling = true;
  const version = generation;
  try {
    const response = await request('/api/state', prefs.token);
    if (generation !== version) return;
    if (response.status === 200 && response.data && response.data.system) {
      snapshot = response.data;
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
}

function simulate(button, intent) {
  const { system, obs } = snapshot;
  if (button.action === 'down') system.volume = Math.max(0, system.volume - 5);
  if (button.action === 'up') system.volume = Math.min(100, system.volume + 5);
  if (button.action === 'mute') system.muted = !system.muted;
  if (button.action === 'scene') obs.scene = button.detail;
  if (button.action === 'mic') obs.micMuted = !obs.micMuted;
  if (button.action === 'record') obs.recording = intent === 'start';
  feedback(button.action === 'open' ? 'Solicitud de apertura simulada.' : 'Acción simulada.', true);
  render();
}

let pendingStop;
async function run(button, confirmed = false) {
  if (!canUse(button)) return;
  let intent = null;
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
  if (demo) { simulate(button, intent); return; }
  const token = prefs.token;
  const version = generation;
  const payload = { session: snapshot.session, revision: snapshot.revision,
    requestId: requestId(), buttonId: button.id, intent };
  busy = true;
  feedback('Enviando solicitud…');
  render();
  try {
    let reply = await request('/api/action', token, payload);
    if (reply.status === 0 && version === generation)
      reply = await request('/api/action', token, payload);
    if (version !== generation) return;
    if (reply.status === 200 && reply.data) feedback(reply.data.message, reply.data.ok);
    else {
      setLink('offline');
      feedback('No llegó la confirmación. Revisa el estado al reconectar.');
    }
  } finally {
    busy = false;
    await poll();
    render();
  }
}

function setProfile(profile) {
  prefs.profile = profile;
  save();
  render();
}

$('desktop-tab').onclick = () => setProfile('desktop');
$('obs-tab').onclick = () => setProfile('obs');
$('volume-down').onclick = () => run(desktop[0]);
$('volume-up').onclick = () => run(desktop[1]);
$('volume-mute').onclick = () => run(desktop[2]);
$('nozomi').onclick = () => {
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
$('show-nozomi').checked = prefs.mascot;
$('animate-nozomi').checked = prefs.motion;
$('show-nozomi').onchange = event => { prefs.mascot = event.target.checked; save(); render(); };
$('animate-nozomi').onchange = event => { prefs.motion = event.target.checked; save(); render(); };

if (demo) {
  $('demo-link').onchange = event => setLink(event.target.value);
  $('demo-obs').onchange = event => { snapshot.obs.connected = event.target.checked; render(); };
  setInterval(() => {
    if (link === 'offline') return;
    const values = snapshot.system;
    values.cpu = 28 + Math.round(8 * Math.sin(Date.now() / 4600));
    values.disk = 14 + Math.round(7 * Math.cos(Date.now() / 3800));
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
          'Sin conexión. Revisa PhoneBox, el cable de datos y la autorización USB.';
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
const compactPortrait = matchMedia('(max-height:455px) and (min-width:550px)');
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
function fitPortrait() {
  art.setAttribute('preserveAspectRatio', compactPortrait.matches ? 'xMidYMin slice' : 'xMidYMid meet');
}
fitPortrait();
window.addEventListener('resize', fitPortrait);

function idleAnimation(name, minimum, variation) {
  setTimeout(() => {
    if (prefs.mascot && prefs.motion && !document.hidden && !reducedMotion.matches) {
      const portrait = art.parentElement;
      portrait.classList.add(name);
      setTimeout(() => portrait.classList.remove(name), name === 'blink' ? 210 : 2400);
    }
    idleAnimation(name, minimum, variation);
  }, minimum + Math.random() * variation);
}
idleAnimation('blink', 2900, 4000);
idleAnimation('idle-shift', 8500, 9000);
