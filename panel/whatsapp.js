'use strict';

if (window.PhoneBoxWhatsApp) {
  const waBridge = window.PhoneBoxWhatsApp;
  const waShell = document.getElementById('phonebox');
  const waDefaults = ['👍 De acuerdo','🚀 Revisando','⏳ En un momento','❌ Ocupado','🔥 ¡Listo!','📞 En llamada'];
  const waLimit = 'Solo chats con notificaciones. Grupos, Archivados y lista completa en WhatsApp oficial.';
  const waSettingsKey = 'phonebox-whatsapp-preferences';
  let waPrefs = {};
  try { waPrefs = JSON.parse(localStorage.getItem(waSettingsKey) || '{}') || {}; } catch {}
  let hidePreviews = Boolean(waPrefs.hidePreviews);
  let presets = waDefaults.map((fallback, index) => Array.isArray(waPrefs.presets) && typeof waPrefs.presets[index] === 'string'
    ? waPrefs.presets[index].slice(0, 40) : fallback);
  let waState = { installed: true, access: false, ready: false, unread: 0, chats: [] };
  let visible = false, selected = '', pending = null, composing = '', awaiting = false;

  const wa = id => document.getElementById(id);
  const element = (tag, text = '', className = '') => {
    const item = document.createElement(tag);
    if (className) item.className = className;
    item.textContent = text;
    return item;
  };

  waShell.querySelector('.grid').insertAdjacentHTML('beforeend', '\
    <section class="glass wa-chats" id="wa-chats" hidden aria-labelledby="wa-list-title">\
      <header class="wa-panel-head wa-list-head">\
        <button type="button" id="wa-back" class="wa-icon" aria-label="Volver al Escritorio" title="Volver"></button>\
        <h2 id="wa-list-title">Chats recientes</h2>\
        <button type="button" id="wa-new" class="wa-icon" aria-label="Mensaje nuevo" title="Mensaje nuevo"></button>\
      </header>\
      <label class="sr-only" for="wa-search">Buscar chats</label>\
      <input type="search" id="wa-search" placeholder="Buscar chats…" autocomplete="off">\
      <div class="wa-list" id="wa-list" aria-label="Chats recibidos">\
        <p class="wa-hint" id="wa-setup"></p>\
        <button type="button" class="soft" id="wa-access" hidden>Dar acceso a notificaciones</button>\
      </div>\
    </section>\
    <section class="glass wa-thread" id="wa-thread" hidden aria-labelledby="wa-thread-title">\
      <header class="wa-panel-head wa-thread-head">\
        <span id="wa-thread-avatar" hidden></span>\
        <div class="wa-thread-identity"><h2 id="wa-thread-title">Conversación</h2><strong id="wa-chat-name" hidden></strong></div>\
        <button type="button" id="wa-archives" class="wa-icon" aria-label="Abrir WhatsApp" aria-describedby="wa-archives-help" title="Abrir WhatsApp"></button>\
        <button type="button" id="wa-config" class="wa-icon" aria-label="Configuración de WhatsApp" title="Configuración"></button>\
      </header>\
      <div class="wa-messages" id="wa-messages" role="log" aria-label="Mensajes recibidos">\
        <p class="wa-hint wa-source" id="wa-archives-help"></p>\
        <p class="wa-hint" id="wa-limit" hidden></p>\
      </div>\
      <div class="wa-quick" id="wa-quick" role="group" aria-label="Respuestas rápidas" hidden></div>\
      <div class="wa-undo" id="wa-undo" hidden><span id="wa-undo-status" role="status">Se enviará en 3 s</span>\
        <button type="button" class="soft" id="wa-cancel">Deshacer</button></div>\
      <div class="wa-composer">\
        <button type="button" id="wa-write">Escribe un mensaje rápido…</button>\
        <button type="button" id="wa-compose-send">Send</button>\
      </div>\
      <p class="wa-hint" id="wa-result" role="status" hidden></p>\
    </section>');

  waShell.insertAdjacentHTML('beforeend', '\
    <dialog class="glass wa-full" id="wa-compose" aria-labelledby="wa-compose-title">\
      <div class="dialog-head"><h2 id="wa-compose-title">Responder</h2>\
        <button type="button" class="wa-icon" id="wa-close-compose" aria-label="Cerrar escritura"></button></div>\
      <form id="wa-form">\
        <div class="wa-recipient" id="wa-recipient" hidden>\
          <div class="wa-recipient-options">\
            <button type="button" class="soft" id="wa-pick">Contactos del teléfono</button>\
            <button type="button" class="soft" id="wa-pick-whatsapp">Elegir en WhatsApp</button>\
            <button type="button" class="soft" id="wa-manual" aria-controls="wa-number-label">Escribir número</button>\
          </div>\
          <label id="wa-number-label" hidden>Teléfono con código de país\
            <input type="tel" id="wa-number" autocomplete="off" maxlength="26" inputmode="tel"></label>\
          <p class="wa-hint" id="wa-recipient-name" hidden></p>\
        </div>\
        <div class="wa-draft-row">\
          <label class="wa-draft-label" for="wa-draft">Mensaje\
            <textarea id="wa-draft" maxlength="2000" rows="2" autocomplete="off" autocapitalize="sentences"></textarea></label>\
          <button type="submit" class="soft primary" id="wa-send">Enviar</button>\
        </div>\
        <button type="button" class="soft" id="wa-compose-open" hidden>Abrir en WhatsApp</button>\
        <p class="wa-hint" id="wa-compose-status" role="status"></p>\
      </form>\
    </dialog>\
    <dialog class="glass wa-full" id="wa-settings" aria-labelledby="wa-settings-title">\
      <div class="dialog-head"><h2 id="wa-settings-title">Ajustes de WhatsApp</h2>\
        <button type="button" class="wa-icon" id="wa-close-settings" aria-label="Cerrar ajustes de WhatsApp"></button></div>\
      <label class="wa-privacy"><input type="checkbox" id="wa-private"> Ocultar vistas previas</label>\
      <h3>Respuestas rápidas</h3><div id="wa-presets"></div>\
      <button type="button" class="soft primary" id="wa-save-presets">Guardar respuestas</button>\
    </dialog>');

  function fillIcon(id, glyph) { wa(id).innerHTML = icon(glyph); }
  fillIcon('wa-back', 'back');
  fillIcon('wa-new', 'plus');
  fillIcon('wa-archives', 'whatsapp');
  wa('wa-archives-help').textContent = waLimit;
  fillIcon('wa-config', 'settings');
  fillIcon('wa-close-compose', 'close');
  fillIcon('wa-close-settings', 'close');

  const settingsButton = element('button','WhatsApp','soft');
  settingsButton.type = 'button';
  settingsButton.onclick = openSettings;
  const settingsActions = wa('settings-dialog').querySelector('.dialog-actions');
  settingsActions.prepend(settingsButton);

  function savePrefs() {
    try { localStorage.setItem(waSettingsKey, JSON.stringify({ hidePreviews, presets })); } catch {}
  }

  function refreshNative() { waBridge.refresh(visible, hidePreviews, selected); }
  function active() { return waState.chats.find(chat => chat.id === selected); }

  function openSettings() {
    cancelPending();
    wa('settings-dialog').close();
    wa('wa-private').checked = hidePreviews;
    const fields = wa('wa-presets');
    fields.textContent = '';
    presets.forEach((text, index) => {
      const label = element('label','Respuesta ' + (index + 1));
      const input = element('input');
      input.type = 'text';
      input.autocomplete = 'off';
      input.maxLength = 40;
      input.value = text;
      label.append(input);
      fields.append(label);
    });
    wa('wa-settings').showModal();
  }

  function showWhatsApp() {
    visible = true;
    waShell.dataset.whatsapp = 'open';
    wa('wa-chats').hidden = wa('wa-thread').hidden = false;
    wa('metrics').hidden = waShell.querySelector('.actions').hidden = true;
    renderWhatsApp();
    refreshNative();
    wa('wa-back').focus({ preventScroll: true });
  }

  function closeWhatsApp() {
    if (!visible) return false;
    cancelPending();
    if (wa('wa-compose').open) wa('wa-compose').close();
    visible = false;
    delete waShell.dataset.whatsapp;
    wa('wa-chats').hidden = wa('wa-thread').hidden = true;
    wa('metrics').hidden = waShell.querySelector('.actions').hidden = false;
    wa('wa-list').querySelectorAll('.wa-chat,.wa-no-results').forEach(item => item.remove());
    wa('wa-messages').querySelectorAll('.wa-bubble').forEach(item => item.remove());
    wa('wa-thread-avatar').textContent = '';
    wa('wa-chat-name').textContent = '';
    wa('wa-search').value = '';
    wa('wa-thread-title').textContent = 'Conversación';
    waState.chats = [];
    selected = '';
    refreshNative();
    const tile = waShell.querySelector('[data-id="android-whatsapp"]');
    if (tile) tile.focus({ preventScroll: true });
    return true;
  }

  function decode(payload) {
    return JSON.parse(new TextDecoder().decode(Uint8Array.from(atob(payload), char => char.charCodeAt(0))));
  }

  window.phoneBoxWhatsAppState = payload => {
    waState = decode(payload);
    if (visible) {
      const chat = active();
      if (selected && !chat) {
        cancelPending();
        selected = '';
        if (composing === 'reply' && wa('wa-compose').open) wa('wa-compose').close();
      }
      renderWhatsApp();
      if (chat && chat.unread) waBridge.readChat(chat.id);
    }
    render();
  };

  window.phoneBoxWhatsAppResult = payload => {
    const result = decode(payload);
    if (result.type === 'reply' || result.type === 'new') {
      awaiting = false;
      wa('wa-send').disabled = false;
      if (result.ok && wa('wa-compose').open) wa('wa-compose').close();
    }
    if (!visible) return;
    if (!result.ok && wa('wa-compose').open) {
      wa('wa-compose-status').textContent = result.message;
      wa('wa-compose-open').hidden = result.type !== 'reply';
    }
    else note(result.message);
    renderWhatsApp();
  };

  function timeOf(stamp) {
    return stamp ? new Date(stamp).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : '';
  }

  function avatar(chat) {
    const words = chat.name.match(/\p{L}[\p{L}\p{M}]*/gu) || [];
    const initials = words.slice(0, 2).map(part => Array.from(part)[0]).join('').toUpperCase();
    const box = element('span', initials, 'wa-avatar');
    if (!hidePreviews && /^data:image\/png;base64,[A-Za-z0-9+/=]+$/.test(chat.avatar)) {
      const picture = element('img');
      picture.src = chat.avatar;
      picture.alt = '';
      box.append(picture);
    }
    return box;
  }

  function renderChats() {
    const search = wa('wa-search').value.trim().toLocaleLowerCase();
    const list = wa('wa-list');
    const scroll = list.scrollTop;
    list.querySelectorAll('.wa-chat,.wa-no-results').forEach(item => item.remove());
    for (const chat of waState.chats) {
      const preview = chat.preview || "";
      if (search && !chat.name.toLocaleLowerCase().includes(search) &&
          (hidePreviews || !preview.toLocaleLowerCase().includes(search))) continue;
      const button = element('button', '', 'wa-chat');
      button.type = 'button';
      button.setAttribute('aria-pressed', String(chat.id === selected));
      const labels = element('span', '', 'wa-chat-labels');
      labels.append(element('strong', chat.name));
      labels.append(element('span', hidePreviews ? 'Vista previa oculta' : preview, 'wa-preview'));
      const tail = element('span', '', 'wa-meta');
      tail.append(element('time', timeOf(chat.stamp)));
      if (chat.unread) tail.append(element('span', String(chat.unread), 'wa-badge'));
      button.append(avatar(chat), labels, tail);
      button.onclick = () => {
        cancelPending();
        selected = chat.id;
        note('');
        renderWhatsApp(true);
        refreshNative();
        waBridge.readChat(chat.id);
      };
      list.append(button);
    }
    if (!list.querySelector('.wa-chat') && waState.chats.length)
      list.append(element('p', 'Sin chats que coincidan.', 'wa-hint wa-no-results'));
    list.scrollTop = scroll;
  }

  function renderWhatsApp(scrollToEnd = false) {
    if (!visible) return;
    const chat = active();
    const setup = !waState.installed ? 'Instala WhatsApp oficial y vincula este teléfono.'
      : !waState.access ? 'Para recibir mensajes, concede acceso a notificaciones a Stream Deck.'
      : !waState.ready ? 'Esperando el servicio de notificaciones de Android.'
      : waState.chats.length ? '' : 'Todavía no han llegado notificaciones de mensajes.';
    wa('wa-setup').textContent = setup;
    wa('wa-setup').hidden = !setup;
    wa('wa-access').hidden = waState.access || !waState.installed;
    wa('wa-new').disabled = !waState.installed || awaiting || Boolean(pending);
    wa('wa-archives').disabled = !waState.installed;
    wa('wa-search').disabled = waState.chats.length === 0;
    const name = wa('wa-chat-name');
    name.textContent = chat ? chat.name : '';
    name.title = name.textContent;
    name.hidden = !chat;
    const portrait = wa('wa-thread-avatar');
    portrait.textContent = '';
    portrait.hidden = !chat;
    if (chat) portrait.append(avatar(chat));
    const limitation = wa('wa-limit');
    limitation.textContent = chat && chat.replyHint ? chat.replyHint : '';
    limitation.hidden = !limitation.textContent;
    const canReply = Boolean(chat && chat.canReply && !awaiting && !pending);
    wa('wa-write').disabled = !canReply;
    wa('wa-compose-send').disabled = !canReply;
    renderChats();

    const thread = wa('wa-messages');
    const nearEnd = thread.scrollHeight - thread.scrollTop - thread.clientHeight < 26;
    const offset = thread.scrollTop;
    thread.querySelectorAll('.wa-bubble').forEach(item => item.remove());
    if (chat) for (const message of chat.messages) {
      const bubble = element('article', '', message.own ? 'wa-bubble own' : 'wa-bubble');
      if (!hidePreviews && message.sender && message.sender !== chat.name)
        bubble.append(element('strong', message.sender));
      bubble.append(element('p', hidePreviews ? 'Mensaje oculto' : message.text), element('time', timeOf(message.stamp)));
      thread.append(bubble);
    }
    thread.scrollTop = scrollToEnd || nearEnd ? thread.scrollHeight : offset;

    const quick = wa('wa-quick');
    quick.hidden = Boolean(pending) || !presets.some(Boolean);
    if (!quick.hidden) {
      quick.textContent = '';
      for (const preset of presets) {
        if (!preset) continue;
        const button = element('button', preset, 'soft');
        button.type = 'button';
        button.disabled = !canReply;
        button.title = preset;
        button.onclick = () => { if (canReply) queueReply(chat.id, preset); };
        quick.append(button);
      }
      quick.hidden = !quick.childElementCount;
    }
    wa('wa-undo').hidden = !pending;
  }

  function note(text) {
    wa('wa-result').textContent = text;
    wa('wa-result').hidden = !text;
  }

  function cancelPending() {
    if (!pending) return;
    clearTimeout(pending.timer);
    pending = null;
    renderWhatsApp();
  }

  function queueReply(id, text) {
    if (pending || awaiting || selected !== id) return;
    note('');
    pending = { timer: setTimeout(() => {
      pending = null;
      const chat = active();
      if (visible && !document.hidden && chat && chat.id === id && chat.canReply) {
        awaiting = true;
        waBridge.reply(id, text);
      } else if (visible) note('La notificación ya no permite responder. Abre WhatsApp.');
      renderWhatsApp();
    }, 3000) };
    renderWhatsApp();
    wa('wa-cancel').focus({ preventScroll: true });
  }

  function openCompose(mode) {
    cancelPending();
    composing = mode;
    wa('wa-recipient').hidden = mode !== 'new';
    wa('wa-number-label').hidden = true;
    wa('wa-recipient-name').hidden = true;
    wa('wa-compose-open').hidden = true;
    wa('wa-compose-title').textContent = mode === 'new' ? 'Mensaje nuevo' : 'Responder · ' + active().name;
    wa('wa-send').textContent = mode === 'new' ? 'Preparar en WhatsApp' : 'Enviar';
    wa('wa-compose-status').textContent = mode === 'new' ? 'Podrás revisar el texto y pulsar Enviar en WhatsApp.' : '';
    wa('wa-compose').showModal();
    wa(mode === 'new' ? 'wa-pick' : 'wa-draft').focus();
  }

  wa('wa-form').onsubmit = event => {
    event.preventDefault();
    if (awaiting) return;
    const draft = wa('wa-draft').value.trim();
    if (composing === 'new') {
      const number = wa('wa-number').value.replace(/[\s()+-]/g, '');
      if (!/^[1-9]\d{6,14}$/.test(number) || (wa('wa-number').dataset.national === 'true' && !wa('wa-number').value.trim().startsWith('+'))) {
        wa('wa-number-label').hidden = false;
        wa('wa-number').focus();
        wa('wa-compose-status').textContent = 'Introduce un número válido con código de país.';
        return;
      }
      awaiting = true;
      waBridge.newMessage(number, draft);
    } else {
      if (!draft) return;
      const chat = active();
      if (!chat || !chat.canReply) {
        wa('wa-compose-status').textContent = 'La notificación ya no permite responder. Abre WhatsApp.';
        wa('wa-compose-open').hidden = false;
        return;
      }
      awaiting = true;
      waBridge.reply(chat.id, draft);
    }
    wa('wa-send').disabled = true;
  };

  wa('wa-compose').addEventListener('close', () => {
    composing = '';
    wa('wa-number').value = wa('wa-draft').value = wa('wa-compose-status').textContent = '';
    wa('wa-recipient-name').textContent = '';
    delete wa('wa-number').dataset.national;
  });
  window.phoneBoxContactSelected = payload => {
    if (composing !== 'new' || !wa('wa-compose').open) return;
    const contact = decode(payload);
    wa('wa-number-label').hidden = false;
    wa('wa-number').value = contact.number;
    wa('wa-number').dataset.national = String(!contact.number.startsWith('+'));
    wa('wa-recipient-name').textContent = contact.name || '';
    wa('wa-recipient-name').hidden = !contact.name;
    wa('wa-compose-status').textContent = contact.number.startsWith('+') ? '' : 'Confirma el número con el prefijo internacional, incluido el signo +.';
    wa('wa-draft').focus({ preventScroll: true });
  };

  wa('wa-pick').onclick = () => waBridge.pickPhoneContact();
  wa('wa-archives').onclick = wa('wa-pick-whatsapp').onclick = () => waBridge.openWhatsApp('');
  wa('wa-manual').onclick = () => {
    wa('wa-number-label').hidden = false;
    wa('wa-number').focus();
  };
  wa('wa-number').oninput = () => {
    wa('wa-recipient-name').textContent = '';
    wa('wa-recipient-name').hidden = true;
  };
  wa('wa-draft').addEventListener('focus', () => wa('wa-compose').classList.add('wa-writing'));
  wa('wa-draft').addEventListener('blur', () => wa('wa-compose').classList.remove('wa-writing'));
  wa('wa-search').oninput = renderChats;
  wa('wa-back').onclick = closeWhatsApp;
  wa('wa-config').onclick = openSettings;
  wa('wa-cancel').onclick = () => { cancelPending(); note('Envío cancelado.'); };
  wa('wa-close-compose').onclick = () => wa('wa-compose').close();
  wa('wa-close-settings').onclick = () => wa('wa-settings').close();
  wa('wa-access').onclick = () => waBridge.allowNotifications();
  wa('wa-compose-send').onclick = wa('wa-write').onclick = () => { if (active() && active().canReply) openCompose('reply'); };
  wa('wa-new').onclick = () => openCompose('new');
  wa('wa-compose-open').onclick = () => {
    if (selected) waBridge.openWhatsApp(selected);
  };
  wa('wa-private').onchange = event => {
    hidePreviews = event.target.checked;
    savePrefs();
    refreshNative();
    if (visible) renderWhatsApp();
  };
  wa('wa-save-presets').onclick = () => {
    presets = Array.from(wa('wa-presets').querySelectorAll('input'), input => input.value.trim());
    savePrefs();
    wa('wa-settings').close();
    if (visible) renderWhatsApp();
  };
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) {
      cancelPending();
      awaiting = false;
      wa('wa-send').disabled = false;
    } else refreshNative();
  });

  window.phoneBoxWhatsAppBack = closeWhatsApp;
  window.phoneBoxWhatsApp = { open: showWhatsApp, close: closeWhatsApp, unread: () => waState.unread };
  refreshNative();
  render();
}
