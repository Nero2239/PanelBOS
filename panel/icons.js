'use strict';
const glyphs = {
  discord: '<path d="M7 6 4 7c-2 3-3 7-2 10 2 1 4 2 6 2l1-2m8-11 3 1c2 3 3 7 2 10-2 1-4 2-6 2l-1-2M7 16c3 1 7 1 10 0M8 6c2 1 6 1 8 0"/><circle cx="9" cy="12" r="1"/><circle cx="15" cy="12" r="1"/>',
  whatsapp: '<path d="M4 19l1-4a8 8 0 1 1 3 4l-4 1z"/><path d="M9 8c-1 1 0 3 1 4 1 1 3 2 4 1l1-1-2-1-.7 1c-1-.5-1.8-1.4-2.2-2.4l.8-.6-1-2z"/>',
  headphones: '<path d="M4 14v-3a8 8 0 0 1 16 0v3"/><rect x="3" y="12" width="5" height="7" rx="2"/><rect x="16" y="12" width="5" height="7" rx="2"/>',
  camera: '<rect x="3" y="6" width="12" height="12" rx="2"/><path d="m15 10 6-3v10l-6-3"/>',
  hangup: '<path d="M3 16v-3c2-5 16-5 18 0v3h-5l-1-4H9l-1 4z"/>',
  back: '<path d="m15 5-7 7 7 7"/>',
  next: '<path d="m9 5 7 7-7 7"/>',
  pause: '<path d="M9 5v14m6-14v14" stroke-width="3"/>',
  spotify: '<circle cx="12" cy="12" r="9"/><path d="M6 9c4-1 8-1 12 1m-11 2c3-1 7-.5 10 1m-9 2c3-.5 5-.2 8 1"/>',
  box: '<rect x="6" y="3" width="12" height="18" rx="3"/><path d="M9 11h6m-3-3v6m-1 4h2"/>',
  cpu: '<rect x="6" y="6" width="12" height="12" rx="2"/><rect x="9" y="9" width="6" height="6" rx="1"/><path d="M9 3v3m6-3v3m-6 12v3m6-3v3M3 9h3m-3 6h3m12-6h3m-3 6h3"/>',
  ram: '<rect x="3" y="6" width="18" height="11" rx="2"/><path d="M7 10v3m5-3v3m5-3v3M7 17v3m5-3v3m5-3v3"/>',
  disk: '<rect x="3" y="6" width="18" height="12" rx="3"/><path d="M4 13h16m-12 2h.01m3 0h.01"/>',
  minus: '<path d="M5 12h14"/>', plus: '<path d="M5 12h14m-7-7v14"/>',
  speaker: '<path d="M3 10v4h4l5 4V6l-5 4H3zm13-1a4 4 0 0 1 0 6m2-8a7 7 0 0 1 0 10"/>',
  muted: '<path d="M3 10v4h4l5 4V6l-5 4H3zm13 0 5 5m0-5-5 5"/>',
  globe: '<circle cx="12" cy="12" r="9"/><ellipse cx="12" cy="12" rx="4" ry="9"/><path d="M3 12h18"/>',
  folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 3h8a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z"/>',
  obs: '<circle cx="12" cy="12" r="9"/><path d="M12 12c-3-1-4-3-2-5m2 5c2-2 5-2 6 1m-6-1c1 3 0 5-3 5"/>',
  layers: '<path d="m3 8 9-4 9 4-9 5-9-5zm0 4 9 5 9-5M3 16l9 5 9-5"/>',
  mic: '<rect x="9" y="3" width="6" height="12" rx="3"/><path d="M5 11a7 7 0 0 0 14 0m-7 7v3m-3 0h6"/>',
  record: '<circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="3" fill="currentColor"/>',
  stop: '<rect x="6" y="6" width="12" height="12" rx="2"/>',
  bolt: '<path d="m13 2-8 12h6l-1 8 9-12h-6l1-8Z"/>',
  star: '<path d="m12 3 3 6 7 1-5 5 1 6-6-3-6 3 1-6-5-5 7-1Z"/>',
  play: '<path d="m9 5 12 7-12 7z"/>',
  screen: '<rect x="3" y="4" width="18" height="13" rx="2"/><path d="M12 17v4m-4 0h8"/>',
  settings: '<circle cx="12" cy="12" r="3"/><path d="m10 3-1 3-3 1-3 3v4l3 3 3 1 1 3h4l1-3 3-1 3-3v-4l-3-3-3-1-1-3Z"/>',
  link: '<path d="M10 13a4 4 0 0 0 6 0l3-3a4 4 0 0 0-6-6l-2 2m3 5a4 4 0 0 0-6 0l-3 3a4 4 0 0 0 6 6l2-2"/>',
  pin: '<path d="m15 3 6 6-3 1-3 4v4L6 9h4l4-3 1-3ZM3 21l7-7"/>',
  search: '<circle cx="10.5" cy="10.5" r="6"/><path d="m15 15 5 5"/>',
  check: '<path d="m5 12 4 4L19 6"/>',
  close: '<path d="m6 6 12 12M18 6 6 18"/>',
  shuffle: '<path d="M3 6h3c5 0 7 12 12 12h3m-4-4 4 4-4 4M3 18h3c1 0 3-1 4-3m4-6c1-2 3-3 4-3h3m-4-4 4 4-4 4"/>',
  repeat: '<path d="M17 2l4 4-4 4m4-4H7a4 4 0 0 0-4 4m4 12-4-4 4-4m-4 4h14a4 4 0 0 0 4-4"/>',
  activity: '<path d="M2 12h5l3-7 4 14 3-7h5"/>',
  usb: '<path d="M12 20V3m-3 3 3-3 3 3m-3 11-5-4v-3m5 5 5-4V8"/><circle cx="12" cy="20" r="1.5"/><path d="M5.5 7h3v3h-3zm10-2h3v3h-3z"/>',
  sparkle: '<path d="M12 2c0 6 4 10 10 10-6 0-10 4-10 10 0-6-4-10-10-10 6 0 10-4 10-10Z"/>'
};
function icon(name) {
  return '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round">' +
    (Object.prototype.hasOwnProperty.call(glyphs, name) ? glyphs[name] : glyphs.bolt) + '</svg>';
}

function actionGroup(action) {
  if (action.indexOf('spotify-') === 0) return 'Reproducción';
  if (action === 'open') return 'Programas';
  if (action === 'hotkey') return 'Atajos';
  if (action === 'scene') return 'Escenas';
  if (action === 'mic' || action === 'record') return 'Micrófono y grabación';
  if (action === 'discord-sound') return 'Sonidos';
  if (action.indexOf('discord-') === 0) return 'Llamada';
  return 'Volumen de Windows';
}
