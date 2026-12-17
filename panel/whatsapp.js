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
  if (PhoneBoxWhatsApp.prepare) {
    const key = "phonebox.waPreload";
    const label = document.createElement("label");
    label.className = "toggle";
    const togglePreload = document.createElement("input");
    togglePreload.type = "checkbox";
    try { togglePreload.checked = localStorage.getItem(key) === "1"; } catch {}
    label.append(togglePreload, " Precargar WhatsApp al iniciar (usa internet)");
    document.getElementById("animate-nozomi").parentNode.after(label);
    function prepare() {
      const width = prefs.mascot ? innerWidth * .21 : 0;
      const left = prefs.waSlot < 0 ? -1 : Math.round(width * (devicePixelRatio || 1));
      PhoneBoxWhatsApp.prepare(left, togglePreload.checked);
    }
    togglePreload.onchange = () => {
      try { localStorage.setItem(key, togglePreload.checked ? "1" : "0"); } catch {}
      prepare();
    };
    requestAnimationFrame(prepare);
    if (tracing) {
      // Solo coordenadas de la ficha local para las pruebas por USB.
      setTimeout(() => {
        const tile = shell.querySelector(".wa-tile");
        if (!tile || !slot.hidden) return;
        const r = tile.getBoundingClientRect();
        if (r.width && r.height) PhoneBoxBridge.timing("waTile " +
          Math.round((r.left + r.width / 2) * devicePixelRatio) + " " +
          Math.round((r.top + r.height / 2) * devicePixelRatio));
      }, 5000);
    }
  }
  render();
}
