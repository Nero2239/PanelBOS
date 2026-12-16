'use strict';
// No leer contenido ni transmitir datos. Un foco automático no implica escritura.
const fields = 'textarea,input:not([type=file]),[contenteditable=true],[contenteditable=""]';
const original = new WeakMap();
function mode(field, enable) {
  if (!field) return;
  if (!enable) {
    if (!original.has(field)) original.set(field, field.getAttribute('inputmode'));
    field.setAttribute('inputmode', 'none');
  } else if (original.has(field)) {
    const value = original.get(field);
    if (value === null) field.removeAttribute('inputmode');
    else field.setAttribute('inputmode', value);
    original.delete(field);
  }
}
let tapped = null;
document.addEventListener('pointerdown', event => {
  if (!event.isTrusted) return;
  tapped = event.target.closest(fields);
  const active = document.activeElement?.closest(fields);
  if (active && active !== tapped) mode(active, false);
  mode(tapped, true);
}, true);
document.addEventListener('focusin', event => {
  const field = event.target.closest(fields);
  if (field) mode(field, field === tapped);
}, true);
document.addEventListener('click', event => {
  if (!event.isTrusted || event.target.closest(fields)) return;
  const field = document.activeElement?.closest(fields);
  if (field) field.blur();
}, true);
