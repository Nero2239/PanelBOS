// Solo comunica geometría local y estado visual. No cambia las acciones ni la sesión web.
(() => {
  if (!window.AeroDisplay) {
    const refresh = () => {
      const motion = prefs.motion && !reducedMotion.matches && !document.hidden;
      document.documentElement.classList.toggle('aero-background', motion);
      document.documentElement.classList.toggle('aero-demo', motion);
    };
    document.addEventListener('visibilitychange', refresh);
    reducedMotion.addListener(refresh);
    window.refreshAero = refresh;
    refresh();
    return;
  }
  const shell = $('phonebox');
  const portrait = shell.querySelector('.portrait');
  const lift = document.createElement('span');
  lift.className = 'aero-lift';
  portrait.parentNode.insertBefore(lift,portrait);
  lift.appendChild(portrait);
  let last = '', scheduled = false, foreground = true;
  function place() {
    scheduled = false;
    const page = shell.classList.contains('clock-open') ? 'clock'
      : shell.dataset.whatsapp || prefs.profile;
    const motion = prefs.motion && !reducedMotion.matches && !document.hidden && foreground && !shell.querySelector('#spotify-order[open],#weather-dialog[open]');
    const playing = spotifyStatus().status === 'playing';
    const talking = !$('microphone-indicator').hidden;
    const boxes = {}, levels = {};
    const scale = window.devicePixelRatio || 1;
    function box(key, element) {
      if (!element) return;
      const r = element.getBoundingClientRect();
      if (r.width > 0 && r.height > 0 && r.bottom <= innerHeight + 1 && r.top >= 0)
        boxes[key] = [r.left,r.top,r.right,r.bottom].map(n => Math.round(n * scale));
    }
    if (motion) {
      box('capsule', $('nozomi'));
      box('seated', $('clock-mascot'));
      box('wave', shell.querySelector('.wave'));
      shell.querySelectorAll('.glass,.ice').forEach((el,i) => box('panel'+i, el));
      shell.querySelectorAll('.tile[data-active="true"]:enabled,.tabs [aria-pressed="true"]').forEach((el,i) => box('glow'+i,el));
      for (const id of ['cpu','ram','gpu','disk','fan']) {
        const meter = $(id+'-track');
        if (!meter || !meter.classList.contains('measured')) continue;
        box(id,meter);
        levels[id] = parseFloat(meter.style.getPropertyValue('--fill')) / 100;
      }
      for (const action of ['previous','toggle','next']) {
        const button = $((page === 'clock' ? 'clock-' : 'media-') + action);
        if (button && !button.disabled) box('icon'+action, button);
      }
    }
    const scene = JSON.stringify({page,motion,playing,talking,boxes,levels});
    if (scene === last) return;
    last = scene;
    AeroDisplay.update(scene);
    shell.classList.toggle('aero-motion',motion);
    shell.classList.toggle('aero-playing',playing);
    document.documentElement.classList.toggle('aero-background',motion && page !== 'clock');
  }
  function schedule() {
    if (!scheduled) { scheduled = true; requestAnimationFrame(place); }
  }
  new MutationObserver(schedule).observe(shell, {subtree:true,childList:true,attributes:true,
    attributeFilter:['hidden','open','data-profile','data-link','data-motion','data-whatsapp','aria-pressed','disabled']});
  window.addEventListener('resize',schedule);
  document.addEventListener('scroll',schedule,true);
  document.addEventListener('visibilitychange',place);
  window.setAeroForeground = active => { foreground = active; place(); };
  reducedMotion.addListener(schedule);
  $('clock-mascot').addEventListener('load',schedule);
  window.refreshAero = schedule;
  schedule();
})();
