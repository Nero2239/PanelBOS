'use strict';
const $ = id => document.getElementById(id);
const iconNames = {
  minus: 'Menos', plus: 'Más', speaker: 'Altavoz', globe: 'Globo', folder: 'Carpeta',
  obs: 'OBS', layers: 'Capas', mic: 'Micrófono', record: 'Grabación', bolt: 'Rayo', star: 'Estrella', play: 'Reproducir',
  discord: 'Discord', headphones: 'Auriculares', camera: 'Cámara', hangup: 'Colgar',
  spotify: 'Spotify', back: 'Anterior', next: 'Siguiente', pause: 'Pausa'
};
const programs = { browser: 'Navegador predeterminado', explorer: 'Explorador de Windows', obs: 'OBS (instalación estándar)' };
const fixedTargets = { up: 'Volumen +5 puntos', down: 'Volumen −5 puntos', mute: 'Salida de audio predeterminada', record: 'Grabación de OBS',
  'spotify-toggle': 'Reproducción de Spotify', 'spotify-previous': 'Pista anterior de Spotify',
  'spotify-next': 'Siguiente pista de Spotify', 'spotify-open': 'Cliente de Spotify en Windows' };
let config, icons, profile = 'desktop';
let catalog = { scenes: [], audioInputs: [] };
let savedProfiles;
let saving = false;

function setText(id, text) { $(id).textContent = text; }
async function api(path, method = 'GET', body) {
  const headers = { 'X-PhoneBox-Editor': '1' };
  if (body) headers['Content-Type'] = 'application/json';
  const res = await fetch('/editor/' + path, { method, headers, body: body ? JSON.stringify(body) : undefined });
  const data = res.status === 204 ? null : await res.json().catch(() => null);
  if (!res.ok) throw new Error(data?.error ?? 'El editor no pudo completar la solicitud.');
  return data;
}

function field(label, element) {
  const wrapper = document.createElement('label');
  wrapper.append(label, element);
  return wrapper;
}
function button(title, action) {
  const element = document.createElement('button');
  element.type = 'button';
  element.textContent = title;
  element.onclick = action;
  return element;
}
function select(choices, value, update) {
  const el = document.createElement('select');
  for (const [key, name] of choices) el.add(new Option(name, key));
  el.value = value;
  el.onchange = () => update(el.value);
  return el;
}

function createTarget(item) {
  if (item.action === 'discord-mute' || item.action === 'discord-deafen') {
    const shortcut = document.createElement('input');
    shortcut.value = item.target;
    shortcut.placeholder = item.action === 'discord-mute' ? 'Ctrl+Shift+M' : 'Ctrl+Shift+D';
    shortcut.maxLength = 40;
    shortcut.oninput = () => { item.target = shortcut.value.trim(); };
    return field('Atajo configurado en Discord', shortcut);
  }
  if (item.action === 'discord-open')
    return field('Destino', select([['voice', 'Canal de voz activo'], ['window', 'Ventana de Discord']], item.target, value => { item.target = value; }));
  if (item.action === 'discord-sound') {
    const target = document.createElement('div');
    target.className = 'target';
    const file = document.createElement('input');
    file.readOnly = true;
    file.value = item.target;
    file.placeholder = 'Sin archivo';
    const actions = document.createElement('div');
    actions.className = 'order';
    actions.append(button('Elegir WAV…', async () => {
      try {
        const { path } = await api('pick?kind=audio', 'POST');
        if (path) { item.target = path; render(); }
      } catch (err) { setText('profile-message', err.message); }
    }), button('Quitar', () => { item.target = ''; render(); }));
    target.append(field('Sonido local en la PC', file), actions);
    return target;
  }
  if (item.action === 'open') {
    const target = document.createElement('div');
    target.className = 'target';
    const choices = Object.entries(programs);
    if (!Object.hasOwn(programs, item.target)) choices.push([item.target, item.target]);
    target.append(field('Programa permitido', select(choices, item.target, value => { item.target = value; })),
      button('Elegir .exe…', async () => {
        setText('profile-message', 'Elige un programa en el selector de archivos de Windows.');
        try {
          const { path } = await api('pick', 'POST');
          if (path) { item.target = path; render(); }
          setText('profile-message', path ? 'Programa seleccionado. Guarda el perfil para aplicarlo.' : '');
        } catch (err) { setText('profile-message', err.message); }
      }));
    return target;
  }
  if (item.action === 'scene' || item.action === 'mic') {
    const values = item.action === 'scene' ? catalog.scenes : catalog.audioInputs;
    const choices = [['', 'Sin configurar'], ...values.map(name => [name, name])];
    if (item.target && !values.includes(item.target))
      choices.push([item.target, item.target + ' (guardado)']);
    return field(item.action === 'scene' ? 'Escena permitida' : 'Fuente de audio permitida',
      select(choices, item.target, value => { item.target = value; }));
  }
  const caption = document.createElement('span');
  caption.className = 'fixed';
  caption.textContent = fixedTargets[item.action] || (item.action === 'discord-camera'
    ? 'Controles de cámara del cliente de escritorio' : 'Requiere una integración aprobada por Discord');
  return field('Destino', caption);
}

function render() {
  for (const id of ['desktop', 'obs', 'discord', 'spotify']) $(id).setAttribute('aria-pressed', String(id === profile));
  $('discord-help').hidden = profile !== 'discord';
  const items = config[profile];
  const groups = Array.from(new Set(items.map(item => actionGroup(item.action))));
  const rows = [];
  for (const group of groups) {
    const heading = document.createElement('h3');
    heading.className = 'button-group';
    heading.textContent = group;
    rows.push(heading);
    const indices = items.map((item, index) => actionGroup(item.action) === group ? index : -1).filter(index => index >= 0);
    for (const [position, index] of indices.entries()) {
      const item = items[index];
      const row = document.createElement('div');
      row.className = 'button-row';
      row.dataset.buttonId = item.id;
      const name = document.createElement('input');
      name.value = item.name;
      name.maxLength = 32;
      name.oninput = () => { item.name = name.value; };
      const symbol = select(icons.map(key => [key, iconNames[key] ?? key]), item.icon, value => {
        item.icon = value;
        preview.innerHTML = icon(value);
      });
      const preview = document.createElement('span');
      preview.innerHTML = icon(item.icon);
      const iconField = document.createElement('div');
      iconField.className = 'target';
      iconField.append(field('Icono', symbol), preview);
      const order = document.createElement('div');
      order.className = 'order';
      for (const offset of [-1, 1]) {
        const other = indices[position + offset];
        const control = button(offset < 0 ? '↑' : '↓', () => {
          [items[other], items[index]] = [items[index], items[other]];
          render();
          document.querySelector(`[data-button-id="${item.id}"] .order button:not(:disabled)`)?.focus();
        });
        control.setAttribute('aria-label', (offset < 0 ? 'Subir ' : 'Bajar ') + item.name);
        control.disabled = other === undefined;
        order.append(control);
      }
      row.append(field('Nombre', name), iconField, createTarget(item), order);
      rows.push(row);
    }
  }
  $('buttons').replaceChildren(...rows);
}

function showObs(state) {
  const available = Boolean(state?.connected);
  $('obs-status').dataset.online = String(available);
  setText('obs-status', available ? 'OBS conectado · ' + (state.scene ?? 'Escena desconocida') : 'OBS desconectado');
}
async function refreshStatus() {
  try { showObs(await api('status')); } catch { showObs(null); }
}
async function refreshCatalog() {
  $('refresh').disabled = true;
  try {
    catalog = await api('catalog');
    render();
    setText('obs-message', `${catalog.scenes.length} escenas y ${catalog.audioInputs.length} fuentes de audio disponibles.`);
  } catch (err) { setText('obs-message', err.message); }
  finally { $('refresh').disabled = false; }
}
async function save(profiles) {
  if (saving || !config) return;
  const message = profiles ? 'profile-message' : 'obs-message';
  if (!profiles && !$('obs-port').reportValidity()) return;
  const next = profiles
    ? { ...config, ...copyProfiles(config) }
    : { ...config, ...savedProfiles, obsPort: Number($('obs-port').value), obsPassword: $('obs-password').value };
  saving = true;
  $('save-obs').disabled = $('save-profiles').disabled = true;
  try {
    await api('config', 'PUT', next);
    if (profiles) {
      savedProfiles = copyProfiles(next);
      setText(message, 'Perfiles guardados.');
    } else {
      config.obsPort = next.obsPort;
      config.obsPassword = next.obsPassword;
      catalog = { scenes: [], audioInputs: [] };
      await refreshStatus();
      await refreshCatalog();
    }
  } catch (err) { setText(message, err.message); }
  finally { saving = false; $('save-obs').disabled = $('save-profiles').disabled = false; }
}

$('mark').innerHTML = icon('box');
$('new-code').onclick = async () => {
  try {
    const codes = await api('pair', 'POST');
    $('codes').hidden = false;
    setText('usb-code', codes.usb);
    setText('pair-message', 'Código de un solo uso. Vence a las ' + new Date(codes.expires).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) + '.');
  } catch (err) { setText('pair-message', err.message); }
};
$('copy-usb').onclick = async () => {
  try {
    await navigator.clipboard.writeText($('usb-code').textContent);
    setText('pair-message', 'Código copiado.');
  } catch { setText('pair-message', 'Selecciona el código para copiarlo.'); }
};
$('revoke').onclick = async () => {
  if (!confirm('¿Desvincular todos los teléfonos guardados?')) return;
  try {
    await api('revoke', 'POST');
    $('codes').hidden = true;
    setText('pair-message', 'Enlaces revocados.');
  } catch (err) { setText('pair-message', err.message); }
};
$('desktop').onclick = () => { if (config) { profile = 'desktop'; render(); } };
$('obs').onclick = () => { if (config) { profile = 'obs'; render(); } };
$('discord').onclick = () => { if (config) { profile = 'discord'; render(); } };
$('spotify').onclick = () => { if (config) { profile = 'spotify'; render(); } };
$('save-profiles').onclick = () => save(true);
$('save-obs').onclick = () => save(false);
$('refresh').onclick = refreshCatalog;

async function start() {
  try {
    const data = await api('config');
    config = data.config;
    icons = data.icons;
    savedProfiles = copyProfiles(config);
    $('obs-port').value = config.obsPort;
    $('obs-password').value = config.obsPassword;
    setText('usb-help', `USB · Detección automática con ADB · Puerto ${data.usbPort}`);
    showObs(data.obs);
    render();
    if (data.obs?.connected) await refreshCatalog();
    setInterval(refreshStatus, 1800);
  } catch (err) { setText('profile-message', err.message); }
}
function copyProfiles({ desktop, obs, discord, spotify }) {
  return structuredClone({ desktop, obs, discord, spotify });
}
void start();
