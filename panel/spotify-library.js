'use strict';

(() => {
  const controls = $('controls-scroll');
  const heading = controls.previousElementSibling;
  heading.insertAdjacentHTML('afterend', `
    <div id="spotify-library" class="spotify-library" hidden>
      <div class="spotify-library-tabs" role="group" aria-label="Biblioteca de Spotify">
        <button type="button" class="soft" id="spotify-find-tab" aria-pressed="true">Buscar</button>
        <button type="button" class="soft" id="spotify-lists-tab" aria-pressed="false">Mis playlists</button>
      </div>
      <form id="spotify-search-form" class="spotify-search" role="search">
        <input id="spotify-query" type="search" maxlength="120" placeholder="Canción, álbum o playlist" aria-label="Buscar en Spotify" autocomplete="off">
        <button type="submit" class="soft">Buscar</button>
      </form>
      <div id="spotify-playlist-header" class="spotify-search" hidden>
        <button type="button" class="soft" id="spotify-list-back" aria-label="Volver">←</button>
        <strong id="spotify-list-name"></strong>
      </div>
      <div id="spotify-organize" class="spotify-search" hidden>
        <form id="spotify-filter-form" class="spotify-search" role="search" hidden>
          <input id="spotify-filter" type="search" maxlength="120" placeholder="Filtrar canciones" aria-label="Buscar dentro de la playlist" autocomplete="off">
        </form>
        <button type="button" class="soft" id="spotify-sort" aria-haspopup="dialog" aria-expanded="false"></button>
        <dialog id="spotify-order" class="glass" aria-labelledby="spotify-order-title">
          <div class="dialog-head"><strong id="spotify-order-title">Ordenar por</strong><button type="button" aria-label="Cerrar">×</button></div>
          <button type="button" data-order="original">Orden original</button>
          <button type="button" data-order="alpha">Alfabético A–Z</button>
          <button type="button" data-order="new" id="spotify-sort-new"></button>
          <button type="button" data-order="old" id="spotify-sort-old"></button>
        </dialog>
      </div>
      <p id="spotify-library-status" class="status-note" role="status"></p>
      <ul id="spotify-library-results" class="spotify-library-results" aria-label="Resultados de Spotify"></ul>
      <div class="spotify-library-footer">
        <button type="button" id="spotify-more" class="soft" hidden>Cargar más</button>
        <button type="button" id="spotify-refresh" class="soft" hidden>Revisar vínculo</button>
        <button type="button" id="spotify-extra" class="soft">Más controles</button>
      </div>
    </div>`);
  heading.insertAdjacentHTML('beforeend',
    '<button type="button" id="spotify-library-back" class="soft" hidden aria-label="Volver a la biblioteca">←</button>');
  const panel = $('spotify-library');
  const form = $('spotify-search-form');
  const input = $('spotify-query');
  const filterForm = $('spotify-filter-form');
  const filterInput = $('spotify-filter');
  const sorting = $('spotify-sort');
  const order = $('spotify-order');
  const options = [...order.querySelectorAll('[data-order]')];
  sorting.onclick = () => {
    dismissKeyboard(filterInput);
    order.showModal();
    sorting.setAttribute('aria-expanded','true');
    order.querySelector('[aria-pressed="true"]').focus();
  };
  order.onclose = () => sorting.setAttribute('aria-expanded','false');
  order.querySelector('.dialog-head button').onclick = () => order.close();
  order.onclick = event => {
    if (event.target === order) order.close();
  };
  for (const option of options) option.onclick = () => {
    order.close();
    sorting.value = option.dataset.order;
    sorting.onchange();
  };
  const results = $('spotify-library-results');
  const status = $('spotify-library-status');
  const more = $('spotify-more');
  const refresh = $('spotify-refresh');
  const dj = { id: '37i9dQZF1EYkqdzj48dyYq', name: 'DJ X', detail: 'Abrir DJ en Spotify', kind: 'dj' };
  const demoItems = [
    { id: 'track-1', name: 'One More Time', detail: 'Daft Punk', kind: 'track' },
    { id: 'album-1', name: 'Discovery', detail: 'Daft Punk', kind: 'album' },
    { id: 'playlist-1', name: 'Para jugar', detail: 'Playlist de ejemplo', kind: 'playlist' },
    { id: 'track-2', name: 'Digital Love', detail: 'Daft Punk', kind: 'track' },
    { id: 'track-3', name: 'Around the World', detail: 'Daft Punk', kind: 'track' },
    { id: 'playlist-2', name: 'Enfoque', detail: 'Playlist de ejemplo', kind: 'playlist' },
    { id: 'track-4', name: 'Veridis Quo', detail: 'Daft Punk', kind: 'track' },
    { id: 'playlist-3', name: 'Noche tranquila', detail: 'Playlist de ejemplo', kind: 'playlist' },
    { id: 'album-2', name: 'Homework', detail: 'Daft Punk', kind: 'album' },
    { id: 'track-5', name: 'Aerodynamic', detail: 'Daft Punk', kind: 'track' }
  ];
  const kinds = { track: 'Canción', album: 'Álbum', playlist: 'Playlist' };
  const path = suffix => '/api/spotify/library/' + suffix;
  const artwork = new Map();
  // Solo metadatos de la sesión USB, acotados y sin persistir en disco.
  const trackPages = new Map();
  function tracksFor(id) {
    let saved = trackPages.get(id);
    trackPages.delete(id);
    if (!saved || Date.now() - saved.startedAt > 120000) saved = emptyPage();
    trackPages.set(id, saved);
    if (trackPages.size > 4) trackPages.delete(trackPages.keys().next().value);
    return saved;
  }
  const emptyPage = () => ({ items: [], nextOffset: 0, failed: false, busy: false, scanAll: false, shown: 100, startedAt: Date.now() });
  let active = false, online = false, linked = false, historyAllowed = false, expanded = false;
  let tab = 'search', playlist = null, query = '', revision = 0, cacheKey = '', acting = false;
  let recent = [], matches = [], playlists = emptyPage(), playlistTracks = emptyPage();
  const collator = new Intl.Collator('es', { sensitivity: 'base', numeric: true });
  let filter = '', listOrder = 'original', trackOrder = 'original';
  let pins = new Map(), firstSeen = new Map();

  const imageObserver = typeof IntersectionObserver === 'function' ? new IntersectionObserver(entries => {
    for (const entry of entries) {
      if (entry.isIntersecting) {
        imageObserver.unobserve(entry.target);
        void loadArt(entry.target, entry.target.dataset.cover);
      }
    }
  }, { root: results }) : null;

  function page() { return playlist ? playlistTracks : tab === 'playlist' ? playlists : null; }
  const keyOf = item => item.kind + ':' + item.id;
  const pinKey = () => 'phonebox.spotify.library.' + cacheKey;
  const normalize = text => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase('es');
  const matchesFilter = (item, term) => normalize(item.name + ' ' + item.detail).includes(term);

  function restoreFavorites() {
    pins = new Map();
    firstSeen = new Map();
    if (!cacheKey) return;
    try {
      const data = JSON.parse(localStorage.getItem(pinKey()));
      if (!data) return;
      pins = new Map(data.pins.filter(item => item &&
        (item.kind === 'track' || item.kind === 'playlist') && typeof item.id === 'string' &&
        typeof item.name === 'string' && typeof item.detail === 'string').map(item => [keyOf(item), item]));
      firstSeen = new Map(data.firstSeen.filter(entry => Array.isArray(entry) && typeof entry[0] === 'string' && Number.isFinite(entry[1])));
    } catch (_) { /* Una configuración dañada no impide abrir Spotify. */ }
  }

  function saveFavorites() {
    try {
      localStorage.setItem(pinKey(), JSON.stringify({ pins: [...pins.values()], firstSeen: [...firstSeen] }));
    } catch (_) { status.textContent = 'El teléfono no pudo guardar esta preferencia.'; }
  }

  function togglePin(item) {
    const key = keyOf(item);
    if (!pins.delete(key)) {
      const {id, kind, name, detail, art} = item;
      pins.set(key, {id, kind, name, detail, art});
    }
    saveFavorites();
    renderRows();
    visibility();
  }

  function rowsForView() {
    const current = page();
    const items = current ? current.items : query ? matches : recent;
    const visible = items.filter(item => item.id !== dj.id && (!playlist || !filter || matchesFilter(item, filter)));
    const known = new Set(visible.map(keyOf));
    if (!playlist && tab === 'search' && !query) {
      const kind = 'track';
      for (const [id, item] of pins) {
        if (item.kind === kind && !known.has(id)) visible.push(item);
      }
    }
    const chosen = playlist ? trackOrder : listOrder;
    const dateOf = item => playlist ? Date.parse(item.addedAt) || 0 : firstSeen.get(item.id) || 0;
    const ordered = visible.map((item, index) => ({ item, index, pinned: pins.has(keyOf(item)), date: dateOf(item) }));
    ordered.sort((a, b) => {
      if (a.pinned !== b.pinned) return Number(b.pinned) - Number(a.pinned);
      if (!current || chosen === 'original') return a.index - b.index;
      if (chosen === 'alpha') return collator.compare(a.item.name, b.item.name) || a.index - b.index;
      if (!a.date || !b.date) return Number(Boolean(b.date)) - Number(Boolean(a.date)) || a.index - b.index;
      return (chosen === 'new' ? b.date - a.date : a.date - b.date) || a.index - b.index;
    });
    return ordered.map(row => row.item);
  }

  function visibility() {
    panel.hidden = !active || expanded;
    heading.hidden = controls.hidden = active && !expanded;
    $('spotify-library-back').hidden = !active || !expanded;
    form.hidden = tab !== 'search' || playlist !== null;
    $('spotify-playlist-header').hidden = playlist === null;
    $('spotify-organize').hidden = !linked || (tab !== 'playlist' && playlist === null);
    filterForm.hidden = playlist === null;
    $('spotify-find-tab').parentElement.hidden = !!playlist;
    sorting.value = playlist ? trackOrder : listOrder;
    $('spotify-sort-new').textContent = playlist ? 'Añadidas recientemente' : 'Detectadas más tarde';
    $('spotify-sort-old').textContent = playlist ? 'Añadidas hace más tiempo' : 'Detectadas primero';
    for (const option of options) {
      const selected = sorting.value === option.dataset.order;
      option.setAttribute('aria-pressed', String(selected));
      if (selected) {
        sorting.textContent = option.textContent;
        sorting.setAttribute("aria-label", "Ordenar por · " + option.textContent);
      }
    }
    if (order.open && (!active || !online || !linked)) order.close();
    $('spotify-list-name').textContent = playlist ? playlist.name : '';
    $('spotify-find-tab').setAttribute('aria-pressed', String(tab === 'search'));
    $('spotify-lists-tab').setAttribute('aria-pressed', String(tab === 'playlist'));
    input.disabled = form.querySelector('button').disabled = !online || !linked;
    const current = page();
    const hasCachedRows = playlist && current && rowsForView().length > current.shown;
    more.hidden = !linked || !current || (!current.nextOffset && !current.failed && !hasCachedRows);
    more.disabled = Boolean(current && current.busy);
    more.textContent = current && current.failed ? 'Reintentar' : hasCachedRows ? 'Ver más' : 'Cargar más';
    refresh.hidden = !online || (linked && (historyAllowed || tab !== 'search' || playlist !== null));
  }

  function rowAction(glyph, label, callback) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'soft spotify-entry-' + (glyph === 'link' ? 'open' : glyph);
    button.innerHTML = icon(glyph);
    button.setAttribute('aria-label', label);
    button.title = label;
    button.disabled = acting || !online || !linked;
    button.onclick = callback;
    return button;
  }

  function renderRows(keepScroll = false) {
    const scroll = keepScroll ? results.scrollTop : 0;
    if (imageObserver) imageObserver.disconnect();
    results.textContent = '';
    if (!online || !linked) return;
    const current = page();
    const view = rowsForView();
    const items = playlist ? view.slice(0, current.shown) : view;
    const rows = items.slice();
    const pinCount = tab === 'playlist' ? rows.filter(item => pins.has(keyOf(item))).length : 0;
    if (!playlist) rows.splice(pinCount, 0, dj);
    for (const item of rows) {
      const row = document.createElement('li');
      const pinned = pins.has(keyOf(item));
      row.classList.toggle('spotify-pinned', pinned);
      const art = document.createElement('span');
      art.className = 'spotify-entry-art';
      art.innerHTML = icon('spotify');
      const browse = item.kind === 'playlist' && item !== playlist;
      const text = document.createElement(browse || item.kind === 'dj' ? 'button' : 'span');
      text.className = 'spotify-entry-copy';
      if (browse) {
        text.type = 'button';
        text.setAttribute('aria-label', 'Ver canciones de ' + item.name);
        text.onclick = () => openPlaylist(item);
      } else if (item.kind === 'dj') {
        text.type = 'button';
        text.onclick = () => act(item, true);
        text.disabled = acting;
      }
      const name = document.createElement('strong');
      name.textContent = item.name;
      const detail = document.createElement('small');
      detail.textContent = [kinds[item.kind], item.detail].filter(Boolean).join(' · ');
      text.append(name, detail);
      row.append(art, text);
      if (item.kind === 'track' || item.kind === 'playlist') {
        const pin = rowAction('pin', (pinned ? 'Desfijar ' : 'Fijar ') + item.name, () => togglePin(item));
        pin.setAttribute('aria-pressed', String(pinned));
        row.appendChild(pin);
      }
      row.appendChild(rowAction('link', 'Abrir ' + item.name + ' en Spotify', () => act(item, true)));
      if (item.kind !== 'dj')
        row.appendChild(rowAction('play', 'Reproducir ' + item.name + ' en la PC', () => act(item)));
      results.appendChild(row);
      if (item.art && /^[\da-f]{64}$/i.test(item.art)) {
        art.dataset.cover = item.art;
        if (imageObserver) imageObserver.observe(art);
        else void loadArt(art, item.art);
      }
    }
    results.scrollTop = scroll;
  }

  async function loadArt(element, id) {
    if (!artwork.has(id)) {
      if (artwork.size >= 48) artwork.delete(artwork.keys().next().value);
      const pending = request(path('art/' + id), prefs.token).then(reply => {
        const data = reply.data && reply.data.data;
        return reply.status === 200 && typeof data === 'string' && /^data:image\/(jpeg|png|webp);base64,/.test(data)
          ? data : '';
      });
      artwork.set(id, pending);
    }
    const data = await artwork.get(id);
    if (!data || !element.isConnected) return;
    const image = document.createElement('img');
    image.alt = '';
    image.src = data;
    element.classList.add('has-spotify-art');
    element.textContent = '';
    element.appendChild(image);
  }

  function error(reply, fallback) {
    return reply.data && typeof reply.data.error === 'string' ? reply.data.error : fallback;
  }

  async function connect() {
    const current = ++revision;
    linked = false;
    visibility();
    renderRows();
    status.textContent = 'Comprobando vínculo…';
    const response = demo ? { status: 200, data: { linked: true, historyAllowed: true, libraryVersion: 2 } }
      : await request(path('status'), prefs.token);
    if (current !== revision || !active || !online) return;
    if (response.status === 404 || (response.status === 200 && response.data && response.data.libraryVersion !== 2)) {
      status.textContent = 'Actualiza PhoneBox en Windows. Usa Salir en la bandeja y abre el EXE nuevo.';
      return;
    }
    if (response.status === 401) {
      status.textContent = 'Windows rechazó el vínculo. Vuelve a emparejar el teléfono desde Ajustes.';
      return;
    }
    if (response.status !== 200 || !response.data) {
      status.textContent = 'Windows no pudo confirmar Spotify. Revisa el USB y pulsa Revisar vínculo.';
      return;
    }
    if (!response.data.linked) {
      status.textContent = 'Vincula tu cuenta desde Spotify → Vincular Spotify en el editor de Windows.';
      return;
    }
    linked = true;
    historyAllowed = response.data.historyAllowed === true;
    playlists = emptyPage();
    recent = [];
    await showTab(tab);
  }

  async function search() {
    const current = ++revision;
    query = input.value.trim();
    matches = [];
    renderRows();
    if (!query) {
      if (!historyAllowed) {
        status.textContent = 'Vuelve a vincular Spotify en Windows para mostrar el historial.';
        return;
      }
      status.textContent = 'Cargando reproducciones recientes…';
      const reply = demo ? { status: 200, data: demoItems } : await request(path('recent'), prefs.token);
      if (current !== revision) return;
      if (reply.status === 200 && Array.isArray(reply.data)) {
        recent = reply.data.filter(item => item.kind === 'track' || item.kind === 'album');
        renderRows();
        status.textContent = recent.length ? 'Reproducidos recientemente' : 'Aún no hay reproducciones recientes.';
      } else status.textContent = error(reply, 'No se pudieron cargar las reproducciones recientes. Pulsa Buscar para reintentar.');
      return;
    }
    status.textContent = 'Buscando…';
    const reply = demo ? { status: 200, data: demoItems.filter(item =>
      (item.name + ' ' + item.detail).toLowerCase().includes(query.toLowerCase())) }
      : await request(path('search'), prefs.token, { query });
    if (current !== revision) return;
    if (reply.status === 200 && Array.isArray(reply.data)) {
      matches = reply.data;
      renderRows();
      status.textContent = matches.length ? '' : 'No se encontraron resultados.';
    } else status.textContent = error(reply, 'No se pudo completar la búsqueda.');
  }

  function applyPage(target, reply, offset, insidePlaylist) {
    const key = item => insidePlaylist ? (item.position == null ? item.id : item.position) : item.id;
    if (!target.keys) target.keys = new Set();
    const existing = target.keys;
    let discovered = false;
    for (const item of reply.items) {
      if (existing.has(key(item))) continue;
      existing.add(key(item));
      target.items.push(item);
      if (!insidePlaylist && !firstSeen.has(item.id)) {
        firstSeen.set(item.id, target.startedAt);
        discovered = true;
      }
    }
    target.nextOffset = Number.isInteger(reply.nextOffset) && reply.nextOffset > offset ? reply.nextOffset : null;
    target.failed = false;
    return discovered;
  }

  function pageMessage(target, selected) {
    if (target.busy) return selected && target.items.length
      ? 'Ordenando · ' + target.items.length + ' canciones cargadas…'
      : 'Cargando ' + (selected ? 'canciones…' : 'playlists…');
    if (selected && filter && !rowsForView().length)
      return target.nextOffset ? 'Buscando en la playlist…' : 'No se encontraron canciones.';
    if (!selected && target.items.length) return target.items.length + ' playlists';
    if (target.items.length || target.nextOffset) return '';
    return selected ? 'Esta playlist no tiene canciones disponibles.' : 'Tu cuenta no tiene playlists guardadas.';
  }

  async function loadPage(all = false) {
    const target = page();
    if (!target || target.nextOffset === null || !online || !linked) return;
    target.scanAll = target.scanAll || all || !playlist;
    if (target.busy) return;
    target.busy = true;
    visibility();
    const selected = playlist;
    const session = cacheKey;
    let failure = '';
    let discovered = false;
    try {
      do {
        const offset = target.nextOffset;
        status.textContent = pageMessage(target, selected);
        const data = selected ? { id: selected.id, offset } : { offset };
        const demoRows = selected ? demoItems.filter(item => item.kind === 'track').map((item, position) => ({
          ...item, position, addedAt: new Date(Date.UTC(2026, 0, 1 + position)).toISOString()
        })) : demoItems.filter(item => item.kind === 'playlist');
        const reply = demo ? { status: 200, data: { items: demoRows, nextOffset: null } }
          : await request(path(selected ? 'playlist-tracks' : 'playlists'), prefs.token, data);
        if (session !== cacheKey) return;
        if (reply.status !== 200 || !reply.data || !Array.isArray(reply.data.items)) {
          target.failed = true;
          failure = error(reply, 'No se pudo cargar el contenido.');
          break;
        }
        discovered = applyPage(target, reply.data, offset, Boolean(selected)) || discovered;
        if (target.nextOffset && active && target === page() && (offset === 0 ||
            (selected && Date.now() - target.lastPaint > 1200 && !results.scrollTop))) {
          target.lastPaint = Date.now();
          renderRows(true);
        }
      } while (target.scanAll && target.nextOffset !== null && active && linked && target === page());
    } finally {
      target.busy = false;
      target.scanAll = false;
      if (discovered && session === cacheKey) saveFavorites();
      if (session === cacheKey && active && linked && target === page()) {
        renderRows(true);
        status.textContent = failure || pageMessage(target, selected);
        visibility();
      }
    }
  }

  function dismissKeyboard(formInput) {
    formInput.blur();
    if (window.PhoneBoxBridge && typeof PhoneBoxBridge.hideKeyboard === 'function') PhoneBoxBridge.hideKeyboard();
  }

  async function showTab(next) {
    revision++;
    playlist = null;
    filter = filterInput.value = '';
    tab = next;
    visibility();
    if (!linked || !online) return;
    renderRows();
    if (tab === 'search') await search();
    else if (playlists.nextOffset !== null) await loadPage(true);
    else status.textContent = pageMessage(playlists, null);
  }

  function openPlaylist(item) {
    revision++;
    playlist = item;
    filter = filterInput.value = '';
    playlistTracks = tracksFor(item.id);
    playlistTracks.shown = 100;
    visibility();
    renderRows();
    status.textContent = pageMessage(playlistTracks, item);
    if (!playlistTracks.items.length || trackOrder !== 'original') void loadPage(trackOrder !== 'original');
  }

  async function act(item, open = false) {
    if (acting || !online || !linked) return;
    const current = revision;
    acting = true;
    renderRows(true);
    const payload = { kind: item.kind, id: item.id };
    try {
      if (!open && playlist && item.kind === 'track') {
        const target = playlistTracks;
        const nativeOrder = trackOrder === 'original' && !filter && !Array.from(pins.values()).some(pin => pin.kind === 'track');
        if (nativeOrder && Number.isInteger(item.position)) {
          payload.playlistId = playlist.id;
          payload.position = item.position;
        } else {
          // Esperar a las páginas pendientes sin bloquear los controles de transporte.
          if (target.nextOffset !== null) {
            await loadPage(true);
            while (target.busy && current === revision) await new Promise(resolve => setTimeout(resolve, 50));
          }
          if (current !== revision || target !== playlistTracks || !online) return;
          if (target.nextOffset !== null || target.failed) {
            status.textContent = 'Faltan canciones. Reintenta cargar la lista.';
            return;
          }
          const rows = rowsForView();
          payload.position = rows.indexOf(item);
          if (payload.position < 0) return;
          payload.trackIds = rows.map(row => row.id);
        }
      }
      if (demo && !open) {
        snapshot.spotify.title = item.name;
        snapshot.spotify.artist = item.detail;
        snapshot.spotify.status = 'playing';
        render();
      }
      const reply = demo ? { status: 200 } : await request(path(open ? 'open' : 'play'), prefs.token, payload);
      if (current === revision) status.textContent = reply.status === 200
        ? ''
        : error(reply, 'No se pudo completar la acción en Spotify.');
      if (reply.status === 200 && !open && !demo) void poll();
    } finally {
      acting = false;
      if (active && online && linked) renderRows(true);
    }
  }

  window.updateSpotifyLibrary = (visible, connected) => {
    const key = demo ? 'demo' : prefs.token;
    const changed = key !== cacheKey;
    if (changed) {
      cacheKey = key;
      trackPages.clear();
      restoreFavorites();
      recent = [];
      matches = [];
      playlists = emptyPage();
      playlistTracks = emptyPage();
      playlist = null;
      query = input.value = '';
      artwork.clear();
    }
    if (!changed && visible === active && connected === online) return;
    active = visible;
    online = connected;
    if (!connected) trackPages.clear();
    expanded = false;
    linked = false;
    revision++;
    visibility();
    if (visible && connected) void connect();
    else if (visible) {
      renderRows();
      status.textContent = 'Conecta la PC por USB para usar Spotify.';
    }
  };

  form.onsubmit = event => {
    event.preventDefault();
    dismissKeyboard(input);
    if (online && linked) void search();
  };
  filterInput.oninput = () => {
    filter = normalize(filterInput.value.trim());
    if (filter && playlist && online && linked) void loadPage(true);
    playlistTracks.shown = 100;
    renderRows();
    status.textContent = pageMessage(playlistTracks, playlist);
    visibility();
  };
  filterForm.onsubmit = event => {
    event.preventDefault();
    dismissKeyboard(filterInput);
    if (online && linked && playlist) void loadPage(Boolean(filter));
  };
  sorting.onchange = () => {
    if (playlist) trackOrder = sorting.value;
    else listOrder = sorting.value;
    if (page()) {
      renderRows();
      visibility();
      if (sorting.value !== 'original') void loadPage(true);
      else if (playlist && !filter) playlistTracks.scanAll = false;
    }
  };
  input.oninput = () => { if (!input.value.trim() && query && online && linked) void search(); };
  $('spotify-find-tab').onclick = () => showTab('search');
  $('spotify-lists-tab').onclick = () => showTab('playlist');
  $('spotify-list-back').onclick = () => showTab(tab);
  more.onclick = () => {
    const current = page();
    if (current && !current.failed && rowsForView().length > current.shown) {
      current.shown += 100;
      renderRows(true);
      visibility();
    } else void loadPage(Boolean(filter) || sorting.value !== 'original');
  };
  refresh.onclick = () => connect();
  $('spotify-extra').onclick = () => { expanded = true; visibility(); };
  $('spotify-library-back').onclick = () => { expanded = false; visibility(); };
  window.updateSpotifyLibrary(prefs.profile === 'spotify', link !== 'offline');
})();
