'use strict';
if (window.PhoneBoxWhatsApp) {
  const shell = $('phonebox');
  const slot = document.createElement('section');
  slot.className = 'glass wa-web';
  slot.hidden = true;
  slot.textContent = 'Cargando WhatsApp…';
  shell.querySelector('.grid').append(slot);

  function toggle(open) {
    if (slot.hidden === !open) return false;
    shell.classList.toggle('wa-browsing', open);
    if (open) shell.dataset.whatsapp = 'open';
    else delete shell.dataset.whatsapp;
    slot.hidden = !open;
    $('metrics').hidden = shell.querySelector('.actions').hidden = open;
    const bounds = slot.getBoundingClientRect();
    const px = window.devicePixelRatio || 1;
    PhoneBoxWhatsApp.web(open ? Math.round(bounds.top * px) : 0, Math.round(bounds.left * px));
    if (window.updateClockPanel) window.updateClockPanel();
    return true;
  }
  $('settings').addEventListener('click', () => toggle(false), true);
  window.phoneBoxWhatsAppBack = () => toggle(false);
  window.phoneBoxWhatsApp = {open: () => toggle(true), close: window.phoneBoxWhatsAppBack};
  render();
}
