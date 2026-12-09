'use strict';
const $ = id => document.getElementById(id);
const iconNames = {
  minus: 'Menos', plus: 'Más', speaker: 'Altavoz', globe: 'Globo', folder: 'Carpeta',
  obs: 'OBS', layers: 'Capas', mic: 'Micrófono', record: 'Grabación', bolt: 'Rayo', star: 'Estrella', play: 'Reproducir'
};
const programs = { browser: 'Navegador predeterminado', explorer: 'Explorador de Windows', obs: 'OBS (instalación estándar)' };
const fixedTargets = { up: 'Volumen +5 puntos', down: 'Volumen −5 puntos', mute: 'Salida de audio predeterminada', record: 'Grabación de OBS' };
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
  caption.textContent = fixedTargets[item.action];
  return field('Destino', caption);
}

function render() {
  for (const id of ['desktop', 'obs']) $(id).setAttribute('aria-pressed', String(id === profile));
  const items = config[profile];
  $('buttons').replaceChildren(...items.map((item, index) => {
    const row = document.createElement('div');
    row.className = 'button-row';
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
      const other = index + offset;
      const control = button(offset < 0 ? '↑' : '↓', () => {
        [items[other], items[index]] = [items[index], items[other]];
        render();
        $('buttons').children[other].querySelector('.order button:not(:disabled)')?.focus();
      });
      control.setAttribute('aria-label', (offset < 0 ? 'Subir ' : 'Bajar ') + item.name);
      control.disabled = other < 0 || other >= items.length;
      order.append(control);
    }
    row.append(field('Nombre', name), iconField, createTarget(item), order);
    return row;
  }));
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
    ? { ...config, desktop: structuredClone(config.desktop), obs: structuredClone(config.obs) }
    : { ...config, ...savedProfiles, obsPort: Number($('obs-port').value), obsPassword: $('obs-password').value };
  saving = true;
  $('save-obs').disabled = $('save-profiles').disabled = true;
  try {
    await api('config', 'PUT', next);
    if (profiles) {
      savedProfiles = { desktop: next.desktop, obs: next.obs };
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
    $('wireless-code').hidden = !codes.wifi;
    setText('usb-code', codes.usb);
    setText('wifi-code', codes.wifi ?? '');
    setText('pair-message', 'Código de un solo uso. Vence a las ' + new Date(codes.expires).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) + '.');
  } catch (err) { setText('pair-message', err.message); }
};
for (const mode of ['usb','wifi']) $('copy-' + mode).onclick = async () => {
  try {
    await navigator.clipboard.writeText($(mode + '-code').textContent);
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
$('save-profiles').onclick = () => save(true);
$('save-obs').onclick = () => save(false);
$('refresh').onclick = refreshCatalog;

async function start() {
  try {
    const data = await api('config');
    config = data.config;
    icons = data.icons;
    savedProfiles = structuredClone({ desktop: config.desktop, obs: config.obs });
    $('obs-port').value = config.obsPort;
    $('obs-password').value = config.obsPassword;
    setText('usb-help', `USB · adb reverse tcp:${data.usbPort} tcp:${data.usbPort}`);
    setText('wifi-help', data.wifiAddress ? `Wi-Fi · ${data.wifiAddress} · Puerto ${data.wifiPort}`
      : 'Wi-Fi desactivado. Inicia PhoneBox con --lan y la IPv4 privada de esta PC.');
    showObs(data.obs);
    render();
    if (data.obs?.connected) await refreshCatalog();
    setInterval(refreshStatus, 1800);
  } catch (err) { setText('profile-message', err.message); }
}
void start();
