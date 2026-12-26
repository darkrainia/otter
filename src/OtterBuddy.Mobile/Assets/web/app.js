'use strict';
// ---------- Verbindung zum C#-Kern
const native = window.OtterNative;
function call(m, a) {
  let t;
  if (native) t = native.call(m, a ? JSON.stringify(a) : '');
  else { const x = new XMLHttpRequest(); x.open('POST', '/call?m=' + m, false); x.send(a ? JSON.stringify(a) : ''); t = x.responseText; }
  return JSON.parse(t);
}
const device = (what, arg = '') => native ? native.device(what, String(arg)) : '';

// ---------- Kleinkram
const $ = s => document.querySelector(s);
function h(tag, props, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) {
    if (v == null || v === false) continue;
    if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
    else if (k === 'value') e.value = v;
    else e.setAttribute(k, v === true ? '' : v);
  }
  for (const k of kids.flat(9)) if (k != null && k !== false) e.append(k);
  return e;
}
const ICON = {
  day: 'M3 11l9-8 9 8M5 9.5V21h14V9.5', cal: 'M4 5h16v16H4zM4 10h16M8 3v4M16 3v4', bell: 'M6 16V11a6 6 0 0112 0v5l2 2H4zM10 21h4', check: 'M4 4h16v16H4zM8 12l3 3 5-6',
  more: 'M5 12h.01M12 12h.01M19 12h.01', plus: 'M12 5v14M5 12h14', trash: 'M5 7h14M9 7V4h6v3M7 7l1 13h8l1-13', edit: 'M4 20l1-4L16 5l3 3L8 19z', left: 'M15 5l-7 7 7 7', right: 'M9 5l7 7-7 7',
  timer: 'M12 8v5l3 2M12 21a8 8 0 100-16 8 8 0 000 16zM10 2h4', chart: 'M4 20V10M10 20V4M16 20v-7M21 20H3', log: 'M4 12a8 8 0 108-8 8 8 0 00-7 4M4 4v4h4M12 8v4l3 2', gear: 'M4 7h10M18 7h2M4 17h2M10 17h10M16 9a2 2 0 100-4 2 2 0 000 4zM8 19a2 2 0 100-4 2 2 0 000 4z',
  phone: 'M7 2h10v20H7zM11 18h2', loop: 'M4 9a8 8 0 0114-3l2 2M20 4v4h-4M20 15a8 8 0 01-14 3l-2-2M4 20v-4h4', tick: 'M5 12l5 5 9-10',
};
function icon(n) {
  const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'), p = document.createElementNS(s.namespaceURI, 'path');
  s.setAttribute('viewBox', '0 0 24 24'); s.setAttribute('class', 'i'); s.setAttribute('aria-hidden', 'true');
  if (n === 'more') s.setAttribute('stroke-width', '3');
  p.setAttribute('d', ICON[n]); s.append(p); return s;
}
const btn = (t, f, c = '') => h('button', { class: 'btn ' + c, onclick: f }, t);
const ib = (i, label, f) => h('button', { class: 'ib', 'aria-label': label, onclick: f }, icon(i));
const many = (n, a, b) => n === 1 ? '1 ' + a : n + ' ' + b;
const two = n => String(n).padStart(2, '0');
const iso = d => `${d.getFullYear()}-${two(d.getMonth() + 1)}-${two(d.getDate())}`;
const full = d => iso(d) + `T${two(d.getHours())}:${two(d.getMinutes())}`;
const day = s => new Date(+s.slice(0, 4), s.slice(5, 7) - 1, +s.slice(8, 10));
const add = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
const fmt = (d, o) => d.toLocaleDateString('de-DE', o);
let toastT;
function toast(t) { const e = $('#toast'); e.textContent = t; e.classList.add('on'); clearTimeout(toastT); toastT = setTimeout(() => e.classList.remove('on'), 3500); }
function seg(items, value, pick) {
  const box = h('div', { class: 'seg' });
  for (const [v, t] of items) box.append(h('button', { type: 'button', 'aria-pressed': String(v === value), onclick: e => { for (const b of box.children) b.setAttribute('aria-pressed', String(b === e.currentTarget)); pick(v); } }, t));
  return box;
}
function toggle(label, on, set) {
  const b = h('button', { class: 'sw', role: 'switch', type: 'button', 'aria-label': label, 'aria-checked': String(on), onclick: () => { on = !on; b.setAttribute('aria-checked', String(on)); set(on); } });
  return b;
}
/** Aufruf mit Neuzeichnen; Fehler vom Kern zeigt der Hinweis. */
function act(m, a, joy) {
  const r = call(m, a);
  if (r.error) { toast(r.error); return false; }
  refresh();
  if (joy) celebrate();
  return true;
}

// ---------- Seiten
let S, page = 'heute', sub = null, sel = null, month = null, asking = null, quickText = '', quickNote = '';
const NAV = [['heute', 'Heute', 'day'], ['kalender', 'Kalender', 'cal'], ['erinnern', 'Erinnern', 'bell'], ['todos', 'Todos', 'check'], ['mehr', 'Mehr', 'more']];
function go(p, s = null) { page = p; sub = s; asking = null; if (p === 'kalender' && !sel) today(); refresh(); $('main').scrollTop = 0; }
function today() { sel = day(S.now); month = new Date(sel.getFullYear(), sel.getMonth(), 1); }
function refresh() {
  S = call('state');
  const f = document.activeElement, typing = f && f.id === 'quick' ? f.selectionStart : null, top = $('main').scrollTop;
  $('#page').replaceChildren(...[PAGES[sub || page]()].flat(9).filter(Boolean));
  $('main').scrollTop = top;
  if (typing != null && $('#quick')) { $('#quick').focus(); $('#quick').setSelectionRange(typing, typing); }
  const n = { erinnern: S.reminders.filter(r => r.overdue).length, todos: S.todos.filter(t => !t.done).length, kalender: S.today.filter(o => !o.past).length };
  $('#nav').replaceChildren(...NAV.map(([id, t, i]) => h('button', { 'aria-current': id === page && 'page', onclick: () => go(id) }, h('span', { class: 'ic' }, icon(i)), t, n[id] ? h('span', { class: 'n' }, n[id]) : null)));
}
const head = (t, back) => back ? h('div', { class: 'row', style: 'margin:-6px 0 8px -10px' }, ib('left', 'Zurück', () => go('mehr')), h('h1', { style: 'margin:0' }, t)) : h('h1', {}, t);

const PAGES = {
  heute() {
    const open = S.todos.filter(t => !t.done), due = S.reminders.filter(r => r.at.slice(0, 10) <= S.now.slice(0, 10));
    const hint = h('p', { class: 'hint' }, quickNote || 'Mit Tag: Kalender. Nur mit Uhrzeit: Erinnerung. Sonst: Todo.');
    const f = h('input', { id: 'quick', placeholder: 'z. B. morgen 9 Uhr Zahnarzt', value: quickText, enterkeyhint: 'done', autocomplete: 'off', 'aria-label': 'Schnell eintragen',
      oninput: () => { quickText = f.value; quickNote = ''; hint.textContent = quickText.trim() ? call('quickPreview', { text: quickText }).label : 'Mit Tag: Kalender. Nur mit Uhrzeit: Erinnerung. Sonst: Todo.'; },
      onkeydown: e => { if (e.key === 'Enter') save(); } });
    const save = () => {
      if (!quickText.trim()) return f.focus();
      const p = call('quickPreview', { text: quickText });
      if (!p.ok) return;
      call('quickAdd', { text: quickText });
      quickText = ''; quickNote = 'Eingetragen: ' + p.label; f.blur(); refresh();
    };
    return [stage(), h('div', { class: 'row' }, f, btn('Merken', save, 'p')), hint,
      S.saveError && h('p', { class: 'hint err' }, 'Speichern klappt gerade nicht: ' + S.saveError),
      S.today.length > 0 && [h('h2', {}, 'Termine'), S.today.map(o => occCard(o))],
      h('h2', {}, 'Erinnerungen'), due.length ? due.map(remCard) : h('p', { class: 'empty' }, 'Heute klingelt nichts mehr.'),
      h('h2', {}, 'Offene Todos'), open.length ? open.slice(0, 5).map(todoCard) : h('p', { class: 'empty' }, 'Alles erledigt.'),
      open.length > 5 && btn(`Alle ${open.length} anzeigen`, () => go('todos'), 'w')];
  },
  kalender() {
    if (!sel) today();
    const first = add(month, -((month.getDay() + 6) % 7)), next = new Date(month.getFullYear(), month.getMonth() + 1, 1), weeks = Math.ceil(Math.round((next - first) / 864e5) / 7);
    const items = call('range', { from: full(first), to: full(add(first, weeks * 7 - 1)) }).items;
    const on = d => items.filter(o => o.start.slice(0, 10) <= iso(d) && o.lastDay.slice(0, 10) >= iso(d)), rem = d => S.reminders.filter(r => r.at.slice(0, 10) === iso(d));
    const turn = n => { month = new Date(month.getFullYear(), month.getMonth() + n, 1); const t = day(S.now); sel = t.getMonth() === month.getMonth() && t.getFullYear() === month.getFullYear() ? t : month; asking = null; refresh(); };
    const g = h('div', { class: 'cal' }, ['Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So'].map(d => h('b', {}, d)));
    for (let i = 0; i < weeks * 7; i++) {
      const d = add(first, i), n = on(d).length;
      g.append(h('button', { class: (d.getMonth() !== month.getMonth() ? 'out ' : '') + (iso(d) === S.now.slice(0, 10) ? 'now' : ''), 'aria-pressed': String(iso(d) === iso(sel)), 'aria-label': fmt(d, { day: 'numeric', month: 'long' }) + (n ? ', ' + many(n, 'Termin', 'Termine') : ''),
        onclick: () => { sel = d; if (d.getMonth() !== month.getMonth()) month = new Date(d.getFullYear(), d.getMonth(), 1); asking = null; refresh(); } },
        d.getDate(), h('span', { class: 'dots' }, Array.from({ length: Math.min(n, 3) }, () => h('i')), rem(d).length ? h('i', { class: 'r' }) : null)));
    }
    const list = on(sel), rs = rem(sel);
    return [h('div', { class: 'row', style: 'margin-bottom:10px' }, h('h1', { class: 'grow', style: 'margin:0;font-size:21px' }, fmt(month, { month: 'long', year: 'numeric' })), btn('Heute', () => { today(); refresh(); }), ib('left', 'Voriger Monat', () => turn(-1)), ib('right', 'Nächster Monat', () => turn(1))),
      g, h('div', { class: 'row', style: 'margin:16px 0 9px' }, h('h2', { class: 'grow', style: 'margin:0 2px' }, (iso(sel) === S.now.slice(0, 10) ? 'Heute, ' : '') + fmt(sel, iso(sel) === S.now.slice(0, 10) ? { day: 'numeric', month: 'long' } : { weekday: 'long', day: 'numeric', month: 'long' })), btn('Neuer Termin', () => editOcc(null), 'p')),
      list.length || rs.length ? [list.map(o => occCard(o, true)), rs.map(remCard)] : h('p', { class: 'empty' }, 'Nichts eingetragen.')];
  },
  erinnern: () => [head('Erinnerungen'), btn('Neue Erinnerung', () => editRem(null), 'p w'), h('h2', {}, 'Geplant'), S.reminders.length ? S.reminders.map(remCard) : h('p', { class: 'empty' }, 'Noch keine Erinnerungen.')],
  todos() {
    const f = h('input', { placeholder: 'Was ist zu tun?', enterkeyhint: 'done', 'aria-label': 'Neues Todo', onkeydown: e => e.key === 'Enter' && save() }), open = S.todos.filter(t => !t.done), done = S.todos.filter(t => t.done);
    const save = () => { if (f.value.trim()) act('todoAdd', { text: f.value }); };
    return [head('Todos'), h('div', { class: 'row' }, f, btn('Dazu', save, 'p')), h('h2', {}, 'Offen'), open.length ? open.map(todoCard) : h('p', { class: 'empty' }, done.length ? 'Alles erledigt.' : 'Noch keine Todos.'),
      done.length > 0 && [h('h2', {}, 'Erledigt'), done.map(todoCard), btn('Erledigte entfernen', () => act('todoClear'), 'w')]];
  },
  mehr: () => [head('Mehr'), [['pomodoro', 'Pomodoro', 'timer', 'Konzentriert arbeiten, dann Pause'], ['statistik', 'Statistik', 'chart', 'Deine geschafften Blöcke'], ['verlauf', 'Verlauf', 'log', 'Was du hier zuletzt erledigt hast'],
    ['verbinden', 'PC verbinden', 'phone', S.sync.paired ? S.sync.error || (S.sync.ok ? 'Abgeglichen um ' + S.sync.ok : 'Verbinde …') : 'Dieselben Einträge auf beiden Geräten'], ['einstellungen', 'Einstellungen', 'gear', 'Erinnerungen, Längen, Version']]
    .map(([id, t, i, s]) => h('button', { class: 'card', style: 'width:100%;text-align:left', onclick: () => go('mehr', id) }, icon(i), h('span', { class: 'grow' }, h('span', { class: 't' }, t), h('br'), h('span', { class: 's' + (id === 'verbinden' && S.sync.error ? ' warn' : '') }, s))))],
  pomodoro() {
    const p = S.pomodoro, idle = p.phase === 0, st = S.settings, b = (t, d, c) => btn(t, () => act('pomodoro', { do: d }), c);
    const step = (label, key, min, max, by) => h('div', { class: 'row', style: 'padding:2px 0' }, h('span', { class: 'grow' }, label), h('button', { class: 'ib', 'aria-label': label + ' weniger', onclick: () => act('settings', { [key]: Math.max(min, st[key] - by) }) }, '−'), h('b', { style: 'width:30px;text-align:center' }, st[key]), h('button', { class: 'ib', 'aria-label': label + ' mehr', onclick: () => act('settings', { [key]: Math.min(max, st[key] + by) }) }, '+'));
    const r = h('div', { class: 'ring' }); r.innerHTML = '<svg viewBox="0 0 210 210" aria-hidden="true"><circle cx="105" cy="105" r="98" fill="none" stroke="rgba(255,255,255,.11)" stroke-width="10"/><circle id="arc" cx="105" cy="105" r="98" fill="none" stroke-width="10" stroke-linecap="round" transform="rotate(-90 105 105)" pathLength="1"/></svg>';
    r.append(h('div', {}, h('span', { class: 's' }, ['Bereit', 'Arbeiten', 'Pause', 'Lange Pause'][p.phase] + (p.paused && !idle ? ' (angehalten)' : '')), h('span', { class: 'z', id: 'clock' }), h('span', { class: 'rd' }, Array.from({ length: st.blocks }, (_, i) => h('i', { class: i < p.round && 'on' })))));
    pomoAt = Date.now(); setTimeout(paintPomo);
    return [head('Pomodoro', true), r, idle ? b('Block starten', 'start', 'p w') : h('div', { class: 'row', style: 'justify-content:center;flex-wrap:wrap' }, b(p.paused ? 'Weiter' : 'Anhalten', 'pause', p.paused && 'p'), b('Überspringen', 'skip'), b('Beenden', 'stop')),
      h('h2', {}, 'Längen, gelten ab der nächsten Phase'), h('div', { class: 'card', style: 'display:block' }, step('Arbeiten (Minuten)', 'work', 5, 120, 5), step('Pause (Minuten)', 'short', 1, 60, 1), step('Lange Pause (Minuten)', 'long', 5, 120, 5), step('Blöcke bis zur langen Pause', 'blocks', 1, 10, 1))];
  },
  statistik() {
    const max = Math.max(4, ...S.days.map(d => d.n));
    return [head('Statistik', true), h('div', { class: 'tiles' }, [[S.days[6].n, 'Heute'], [S.week, 'Diese Woche'], [S.total, 'Insgesamt']].map(([n, t]) => h('div', {}, h('b', {}, n), t))),
      h('h2', {}, 'Blöcke, letzte 7 Tage, alle Geräte'), h('div', { class: 'bars' }, S.days.map(d => h('div', { class: d.n ? '' : 'z' }, d.n, h('i', { style: `height:${Math.max(3, 105 * d.n / max)}px` }), d.label)))];
  },
  verlauf() {
    const out = [head('Verlauf', true)]; let last = '';
    if (!S.log.length) out.push(h('p', { class: 'empty' }, 'Hier erscheint, was du auf dem Handy erledigst.'));
    for (const l of S.log) {
      const d = l.at.slice(0, 10);
      if (d !== last) out.push(h('h2', {}, d === S.now.slice(0, 10) ? 'Heute' : fmt(day(d), { weekday: 'long', day: 'numeric', month: 'long' })));
      last = d;
      out.push(h('div', { class: 'log' }, icon({ todo: 'check', pomodoro: 'timer', termin: 'cal' }[l.kind] || 'bell'), l.text, h('time', {}, l.at.slice(11))));
    }
    return out;
  },
  verbinden() {
    if (S.sync.paired) return [head('PC verbinden', true), h('div', { class: 'card' }, icon('phone'), h('div', { class: 'grow' }, h('div', { class: 't' }, S.sync.error ? 'Verbindung hakt' : S.sync.ok ? 'Verbunden' : 'Verbinde …'), h('div', { class: 's' + (S.sync.error ? ' warn' : '') }, S.sync.error || (S.sync.ok ? 'Zuletzt abgeglichen um ' + S.sync.ok : 'Einen Moment')))),
      btn('Jetzt abgleichen', () => device('sync'), 'p w'), h('h2', {}, 'Trennen'),
      asking === 'unpair' ? [h('p', { class: 'hint' }, 'Deine Einträge bleiben auf beiden Geräten, werden aber nicht mehr abgeglichen.'), h('div', { class: 'row', style: 'margin-top:8px' }, btn('Ja, trennen', () => { asking = null; act('unpair'); }), btn('Abbrechen', () => { asking = null; refresh(); }))]
        : btn('Abgleich beenden', () => { asking = 'unpair'; refresh(); }, 'w')];
    const f = h('input', { placeholder: 'otter1:…', autocapitalize: 'none', autocomplete: 'off', 'aria-label': 'Code' }), pair = c => { if (act('pair', { code: c })) { toast('Verbunden. Ich gleiche ab …'); device('sync'); } };
    return [head('PC verbinden', true), h('p', {}, 'Klicke am PC mit rechts auf den Otter, öffne „Handy“ und lass dir den Code anzeigen.'), btn('Code scannen', () => scan(pair), 'p w'), h('h2', {}, 'Oder den Code als Text einfügen'), h('div', { class: 'row' }, f, btn('Verbinden', () => pair(f.value)))];
  },
  einstellungen() {
    const info = JSON.parse(device('info') || '{}'), warn = (t, s, b, k) => h('div', { class: 'card' }, h('div', { class: 'grow' }, h('div', { class: 't' }, t), h('div', { class: 's warn' }, s), h('div', { class: 'do' }, btn(b, () => device(k), 'p'))));
    return [head('Einstellungen', true),
      info.notify === false && warn('Benachrichtigungen sind aus', 'So kann sich der Otter nicht melden.', 'Einschalten', 'askNotify'),
      info.exact === false && warn('Genaue Wecker sind nicht erlaubt', 'Erinnerungen kommen sonst zu spät.', 'Erlauben', 'askExact'),
      info.battery === false && warn('Akkusparen kann mich ausbremsen', 'Damit Neues vom PC zuverlässig ankommt, nimm mich vom Akkusparen aus.', 'Ausnehmen', 'askBattery'),
      h('h2', {}, 'Erinnerung bei neuen Terminen'), leadPicker(S.settings.lead, v => call('settings', { lead: v })).view, h('p', { class: 'hint' }, 'Nur die Vorgabe. Bei jedem Termin kannst du sie ändern.'),
      h('h2', {}, 'Klang und Vibration'), btn('In den Android-Einstellungen ändern', () => device('channel'), 'w'),
      h('h2', {}, 'Version ' + (info.version || 'Vorschau')), info.update ? btn(`Version ${info.update} herunterladen`, () => device('download'), 'p w') : btn('Nach Updates suchen', () => { device('checkUpdate'); toast('Ich sehe nach …'); }, 'w')];
  },
};

// ---------- Karten
function todoCard(t) {
  return h('div', { class: 'card' + (t.done ? ' done' : '') }, h('button', { class: 'tick', role: 'checkbox', 'aria-checked': String(t.done), 'aria-label': t.text, onclick: () => act('todoSet', { id: t.id, done: !t.done }, !t.done) }, h('i', {}, icon('tick'))),
    h('div', { class: 'grow t', style: 'font-weight:400' }, t.text), ib('trash', 'Löschen: ' + t.text, () => act('todoRemove', { id: t.id })));
}
const REPEAT = ['', ', täglich', ', Mo–Fr', ', wöchentlich'], SERIES = ['', ', wöchentlich', ', monatlich', ', jährlich'];
function remCard(r) {
  return h('div', { class: 'card' }, icon(r.repeat ? 'loop' : 'bell'), h('div', { class: 'grow' }, h('div', { class: 't' }, r.text), h('div', { class: 's' + (r.overdue ? ' warn' : '') }, r.snoozed ? 'schlummert bis ' + r.at.slice(11) : r.when + REPEAT[r.repeat]),
    r.overdue && h('div', { class: 'do' }, btn('Erledigt', () => act('reminderDone', { id: r.id }, true), 'p'), btn('10 Min.', () => act('reminderSnooze', { id: r.id, minutes: 10 })))),
    ib('edit', 'Bearbeiten: ' + r.text, () => editRem(r)), ib('trash', 'Löschen: ' + r.text, () => act('reminderRemove', { id: r.id })));
}
function occCard(o, edit) {
  const key = o.id + o.start;
  return h('div', { class: 'card' + (o.past ? ' past' : '') }, icon('cal'), h('div', { class: 'grow' }, h('div', { class: 't' }, o.title), h('div', { class: 's' }, o.span + SERIES[o.series]), o.place && h('div', { class: 's' }, o.place), edit && o.note && h('div', { class: 's', style: 'white-space:pre-line' }, o.note),
    asking === key && [h('div', { class: 's warn' }, 'Welche Termine löschen?'), h('div', { class: 'do' }, btn('Nur diesen', () => { asking = null; act('appointmentSkip', { id: o.id, start: o.start }); }), btn('Ganze Serie', () => { asking = null; act('appointmentRemove', { id: o.id }); }), btn('Behalten', () => { asking = null; refresh(); }))]),
    edit && asking !== key && [ib('edit', 'Bearbeiten: ' + o.title, () => editOcc(o)), ib('trash', 'Löschen: ' + o.title, () => { if (o.series) { asking = key; refresh(); } else act('appointmentRemove', { id: o.id }); })]);
}

// ---------- Formulare
function sheet(title, ...kids) {
  const box = h('div', { class: 'box', role: 'dialog', 'aria-label': title }, h('h1', {}, title), kids), s = $('#sheet');
  s.replaceChildren(box); s.hidden = false;
  s.onclick = e => { if (e.target === s) close(); };
}
let onClose = null;
function close() { $('#sheet').hidden = true; $('#sheet').replaceChildren(); if (onClose) { onClose(); onClose = null; } }
function form(title, fields, method, data) {
  const err = h('p', { class: 'hint err', role: 'alert' });
  sheet(title, fields, err, h('div', { class: 'row', style: 'margin-top:10px' }, btn('Abbrechen', close, 'grow'), btn('Speichern', () => {
    let d; try { d = data(); } catch (e) { err.textContent = e.message; return; }
    const r = call(method, d);
    if (r.error) { err.textContent = r.error; return; }
    close(); refresh(); toast('Gespeichert.');
  }, 'p grow')));
}
const when = (d, t) => { if (!d.value) throw Error('Es fehlt noch ein Datum.'); if (t && !t.value) throw Error('Es fehlt noch eine Uhrzeit.'); return d.value + 'T' + (t ? t.value : '00:00'); };
function editRem(r) {
  const n = new Date(); n.setHours(n.getHours() + 1, 0);
  const at = r ? r.due : full(n), t = h('input', { value: r ? r.text : '', placeholder: 'Woran soll ich dich erinnern?' }), d = h('input', { type: 'date', value: at.slice(0, 10) }), z = h('input', { type: 'time', value: at.slice(11) });
  let rep = r ? r.repeat : 0;
  form(r ? 'Erinnerung bearbeiten' : 'Neue Erinnerung', [t, h('label', {}, 'Wann'), h('div', { class: 'row' }, d, z), h('label', {}, 'Wiederholung'), seg([[0, 'Einmalig'], [1, 'Täglich'], [2, 'Mo–Fr'], [3, 'Wöchentlich']], rep, v => rep = v)],
    'reminderSave', () => ({ id: r ? r.id : '', text: t.value, due: when(d, z), repeat: rep }));
}
function leadPicker(value, set) {
  const steps = [[null, 'Keine'], [0, 'Zum Beginn'], [15, '15 Min.'], [60, '1 Std.'], [1440, '1 Tag'], [-1, 'Eigene']], known = steps.some(s => s[0] === value), v0 = value > 0 ? value : 30;
  let pick = known ? value : -1, unit = v0 % 1440 === 0 ? 1440 : v0 % 60 === 0 ? 60 : 1;
  const n = h('input', { type: 'number', inputmode: 'numeric', min: 0, max: 9999, value: v0 / unit, style: 'width:84px', 'aria-label': 'Zahl', oninput: () => put() });
  const own = h('div', { class: 'row', style: 'margin-top:8px' }, n, seg([[1, 'Min.'], [60, 'Std.'], [1440, 'Tage']], unit, u => { unit = u; put(); }), 'vorher');
  const get = () => { if (pick !== -1) return pick; const x = parseInt(n.value, 10); if (!(x >= 0)) throw Error('Die Erinnerung braucht eine Zahl.'); return Math.min(x * unit, 525600); };
  const put = () => { own.hidden = pick !== -1; own.style.display = pick === -1 ? '' : 'none'; if (set) try { set(get()); } catch { /* noch unvollständig */ } };
  const view = h('div', {}, seg(steps, pick, p => { pick = p; put(); if (p === -1) n.focus(); }), own);
  own.style.display = pick === -1 ? '' : 'none';
  return { view, get };
}
function editOcc(o) {
  let from, to;
  if (o) [from, to] = [o.seriesStart, o.seriesEnd];
  else { const n = new Date(), s = new Date(sel); s.setHours(iso(sel) === iso(n) && n.getHours() < 23 ? n.getHours() + 1 : 9); from = full(s); s.setHours(s.getHours() + 1); to = full(s); }
  let all = !!(o && o.allDay), series = o ? o.series : 0, last = from;
  const t = h('input', { value: o ? o.title : '', placeholder: 'Was steht an?' }), d1 = h('input', { type: 'date', value: from.slice(0, 10) }), z1 = h('input', { type: 'time', value: from.slice(11) }), d2 = h('input', { type: 'date', value: to.slice(0, 10) }), z2 = h('input', { type: 'time', value: to.slice(11) });
  const p = h('input', { value: o ? o.place : '', placeholder: 'Ort (freiwillig)' }), note = h('textarea', { rows: 2, placeholder: 'Notiz (freiwillig)', value: o ? o.note : '' }), lead = leadPicker(o ? o.lead : S.settings.lead);
  // Beginn verschoben: das Ende wandert mit
  const move = () => { if (!d1.value || !z1.value || !d2.value || !z2.value) return; const now = d1.value + 'T' + z1.value, e = new Date(new Date(d2.value + 'T' + z2.value).getTime() + (new Date(now) - new Date(last))); d2.value = iso(e); z2.value = full(e).slice(11); last = now; };
  d1.onchange = z1.onchange = move;
  const times = () => { z1.style.display = z2.style.display = all ? 'none' : ''; }; times();
  form(o ? 'Termin bearbeiten' : 'Neuer Termin', [t, h('div', { class: 'row', style: 'margin:12px 2px 2px' }, h('span', { class: 'grow' }, 'Ganztägig'), toggle('Ganztägig', all, v => { all = v; times(); })),
    h('label', {}, 'Von'), h('div', { class: 'row' }, d1, z1), h('label', {}, 'Bis'), h('div', { class: 'row' }, d2, z2), h('div', { style: 'height:10px' }), p, h('div', { style: 'height:8px' }), note,
    h('label', {}, 'Wiederholung'), seg([[0, 'Einmalig'], [1, 'Wöchentl.'], [2, 'Monatl.'], [3, 'Jährlich']], series, v => series = v), o && o.series ? h('p', { class: 'hint' }, 'Änderungen gelten für die ganze Serie.') : null, h('label', {}, 'Erinnerung vorher'), lead.view],
    'appointmentSave', () => { const r = { id: o ? o.id : '', title: t.value, start: when(d1, all ? null : z1), end: when(d2, all ? null : z2), allDay: all, series, lead: lead.get(), place: p.value, note: note.value }; if (!o) { sel = day(r.start); month = new Date(sel.getFullYear(), sel.getMonth(), 1); } return r; });
}

// ---------- QR-Code scannen
async function scan(done) {
  const v = h('video', { playsinline: true, muted: true }), info = h('p', { class: 'hint' }, 'Halte die Kamera auf den Code am PC.');
  sheet('Code scannen', v, info, btn('Abbrechen', close, 'w'));
  let stream, run = true;
  onClose = () => { run = false; if (stream) stream.getTracks().forEach(t => t.stop()); };
  try { stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment', width: { ideal: 1280 } } }); }
  catch { info.textContent = 'Ich darf die Kamera nicht benutzen. Du kannst den Code auch als Text einfügen.'; return; }
  if (!run) { stream.getTracks().forEach(t => t.stop()); return; }
  v.srcObject = stream; await v.play();
  const c = document.createElement('canvas'), x = c.getContext('2d', { willReadFrequently: true });
  const look = () => {
    if (!run) return;
    if (v.videoWidth) {
      const k = Math.min(1, 720 / Math.max(v.videoWidth, v.videoHeight)); c.width = v.videoWidth * k; c.height = v.videoHeight * k; x.drawImage(v, 0, 0, c.width, c.height);
      const q = jsQR(x.getImageData(0, 0, c.width, c.height).data, c.width, c.height, { inversionAttempts: 'dontInvert' });
      if (q && q.data) { if (q.data.startsWith('otter1:')) { close(); done(q.data); return; } info.textContent = 'Das ist ein anderer Code. Ich brauche den vom Otter am PC.'; }
    }
    setTimeout(look, 180);
  };
  look();
}

// ---------- Der Otter
let mode = '', rolled = null, tossT;
function stage() {
  const img = (n, c) => h('img', { src: n + '.png', alt: '', class: c }), p = S.pomodoro, rest = p.phase > 1 && !p.paused;
  const area = (l, x, y, w, hh, f) => h('button', { 'aria-label': l, style: `left:${x}%;top:${y}%;width:${w}%;height:${hh}%`, onclick: f });
  const o = h('div', { class: 'otter' + (rest ? ' sleep' : '') + (joyUntil > Date.now() ? ' joy' : '') }, h('div', { class: 'in' }, img('tail', 'tail'), img('body'), img('eyes', 'eyes'), img('lids_closed', 'shut'), img('lids_happy', 'happy'), img('mouth_closed', 'mouth')),
    area('Otter streicheln', 5, 0, 90, 58, () => { mode = ''; rolled = null; celebrate(); }), area('Würfel auswählen', 10, 60, 36, 40, () => { mode = mode === 'dice' ? '' : 'dice'; refresh(); }), area('Münze werfen', 48, 60, 32, 40, () => throwIt(2)));
  const s = h('div', { class: 'stage' + (mode === 'dice' ? ' dice' : '') }, o);
  if (mode === 'dice') {
    const W = innerWidth, cx = W / 2, rx = Math.min(W / 2 - 34, 150);
    [4, 6, 8, 10, 12, 20, 100].forEach((n, i) => { const a = Math.PI * (1.04 - i * 1.08 / 6), b = h('button', { class: 'die', 'aria-label': 'D' + n, style: `left:${cx + rx * Math.cos(a)}px;top:${158 - 122 * Math.sin(a)}px;animation-delay:${i * .04}s,${-i * .7}s`, onclick: () => throwIt(n) }); b.innerHTML = dieSvg(n, 'D' + n); s.append(b); });
  } else s.append(bubble());
  if (rolled) { const t = h('div', { class: 'toss' }); t.innerHTML = rolled.n === 2 ? coinSvg(rolled.v) : dieSvg(rolled.n, rolled.v); o.append(t); }
  return s;
}
function bubble() {
  if (rolled && rolled.done) {
    const { n, v } = rolled, [a, b] = n === 2 ? [v === 1 ? 'Kopf!' : 'Zahl!', ''] : n === 20 && v === 20 ? ['Natürliche 20!', 'Kritischer Erfolg.'] : n === 20 && v === 1 ? ['Eine 1 …', 'Kritischer Patzer. Das war bestimmt der Würfel.'] : [`Du würfelst eine ${v}`, `mit dem D${n}`];
    return h('div', { class: 'bubble' }, h('strong', {}, a), h('p', {}, b), h('button', { onclick: () => throwIt(n) }, 'Nochmal'));
  }
  const late = S.reminders.find(r => r.overdue), next = S.today.find(o => !o.past), open = S.todos.filter(t => !t.done).length, rem = S.reminders.filter(r => !r.overdue && r.at.slice(0, 10) === S.now.slice(0, 10)).length;
  if (late) return h('div', { class: 'bubble' }, h('strong', {}, late.text), h('p', {}, 'War fällig: ' + late.when), h('button', { onclick: () => act('reminderDone', { id: late.id }, true) }, 'Erledigt'));
  const l = [next && next.span.replace(/^ganztägig$/, 'Heute') + ' ' + next.title, rem && many(rem, 'Erinnerung', 'Erinnerungen') + ' heute', open && many(open, 'Todo', 'Todos') + ' offen', S.days[6].n && many(S.days[6].n, 'Pomodoro-Block', 'Pomodoro-Blöcke') + ' geschafft'].filter(Boolean);
  return h('div', { class: 'bubble' }, h('strong', {}, 'Dein Tag'), l.length ? l.slice(0, 4).map(x => h('p', {}, x)) : h('p', {}, 'Heute steht nichts an. Drück mal meine Pfoten!'));
}
let joyUntil = 0;
function celebrate() {
  joyUntil = Date.now() + 2000; const o = $('.otter'); if (!o) return;
  o.classList.remove('joy'); void o.offsetWidth; o.classList.add('joy');
  for (let i = 0; i < 4; i++) { const e = h('span', { class: 'joyful', style: `left:${10 + i * 32}px;top:${50 - i % 2 * 24}px;animation-delay:${i * .15}s` }, '♥'); o.append(e); setTimeout(() => e.remove(), 2000); }
  setTimeout(() => { const x = $('.otter'); if (x && Date.now() >= joyUntil) x.classList.remove('joy'); }, 2050);
}
function random(n) { const max = Math.floor(4294967296 / n) * n, a = new Uint32Array(1); do crypto.getRandomValues(a); while (a[0] >= max); return a[0] % n + 1; }
function throwIt(n) {
  if (rolled && !rolled.done) return;
  clearTimeout(tossT); mode = ''; const v = random(n); rolled = { n, v, done: false }; refresh();
  const t = $('.toss'); if (!t) return;
  const t0 = performance.now(), paint = () => {
    const p = Math.min(1, (performance.now() - t0) / 1000), e = 1 - (1 - p) ** 2, flip = (1 - e) * Math.PI * 9, el = $('.toss');
    if (!el || !rolled) { rolled = null; return; }
    if (n === 2) { const side = Math.cos(flip) < 0 ? 3 - v : v; el.innerHTML = coinSvg(side); el.style.transform = `translateY(${-Math.sin(p * Math.PI) * 95}px) scaleY(${Math.max(.06, Math.abs(Math.cos(flip)))})`; }
    else { el.innerHTML = dieSvg(n, p < .85 ? 1 + Math.floor(Math.random() * n) : v); el.style.transform = `translateY(${-Math.sin(p * Math.PI) * 95}px) rotate(${(1 - e) * -900}deg)`; }
    if (p < 1) return requestAnimationFrame(paint);
    rolled.done = true; refresh(); if ((n === 20 && v === 20) || (n === 100 && v === 100)) celebrate();
    tossT = setTimeout(() => { rolled = null; if (page === 'heute' && !sub) refresh(); }, 8000);
  };
  requestAnimationFrame(paint);
}
const BASE = { 4: [46, 158, 107], 6: [217, 83, 79], 8: [47, 134, 214], 10: [217, 130, 43], 12: [194, 72, 155], 20: [122, 96, 216], 100: [75, 90, 107] };
function dieSvg(n, label) {
  const c = BASE[n], sh = x => 'rgb(' + c.map(v => Math.round(x >= 0 ? v + (255 - v) * x : v * (1 + x))).join() + ')', ln = sh(-.62);
  const P = (r, a) => `${(100 + r * Math.sin(a * Math.PI / 180)).toFixed(1)},${(100 - r * Math.cos(a * Math.PI / 180)).toFixed(1)}`, ring = (k, r, t = 0) => Array.from({ length: k }, (_, i) => P(r, t + i * 360 / k)).join(' ');
  const F = (x, p, w = 4) => `<polygon points="${p}" fill="${sh(x)}" stroke="${ln}" stroke-width="${w}" stroke-linejoin="round"/>`;
  let s = '', x = 100, y = 100;
  if (n === 4) { s = F(0, '100,10 192,174 8,174', 8) + F(0, '100,10 156,150 44,150'); y = 118; }
  else if (n === 6) { s = F(0, '20,60 62,18 182,18 182,138 140,180 20,180', 8) + F(.28, '20,60 62,18 182,18 140,60') + F(-.24, '140,60 182,18 182,138 140,180') + F(0, '20,60 140,60 140,180 20,180'); x = 80; y = 120; }
  else if (n === 8) { s = F(0, '100,6 180,62 180,142 100,194 20,142 20,62', 8) + F(.24, '100,6 20,62 20,142') + F(.1, '100,6 180,62 180,142') + F(-.26, '20,142 180,142 100,194') + F(0, '100,6 180,142 20,142'); y = 104; }
  else if (n === 10) { s = F(0, '100,6 190,86 190,116 100,194 10,116 10,86', 8) + F(.24, '100,6 10,86 10,116 44,112') + F(.1, '100,6 190,86 190,116 156,112') + F(-.26, '10,116 44,112 100,142 100,194') + F(-.36, '190,116 156,112 100,142 100,194') + F(0, '100,6 156,112 100,142 44,112'); y = 94; }
  else if (n === 12) { s = F(0, ring(10, 94), 8); [.2, .02, -.28, -.2, .28].forEach((q, i) => s += F(q, [P(58, i * 72), P(94, i * 72), P(94, i * 72 + 36), P(94, i * 72 + 72), P(58, i * 72 + 72)].join(' '))); s += F(0, ring(5, 58)); }
  else if (n === 20) { s = F(0, ring(6, 96), 8) + F(.24, '100,4 17,52 42,136 100,36') + F(.12, '100,4 183,52 158,136 100,36') + F(-.2, '17,52 17,148 42,136') + F(-.26, '183,52 183,148 158,136') + F(-.32, '17,148 42,136 158,136 183,148 100,196') + F(-.22, '42,136 158,136 100,196') + F(0, '100,36 158,136 42,136'); y = 104; }
  else { s = F(0, ring(18, 95), 8); [.2, .04, -.2, -.3, -.12, .3].forEach((q, i) => s += F(q, [P(60, i * 60 + 30), P(95, i * 60 + 20), P(95, i * 60 + 40), P(95, i * 60 + 60), P(95, i * 60 + 80), P(60, i * 60 + 90)].join(' '))); s += F(0, ring(6, 60, 30)); }
  const l = String(label).length;
  return `<svg viewBox="0 0 200 200" aria-hidden="true">${s}<text x="${x}" y="${y}" fill="#fff" font-weight="700" font-size="${l < 3 ? 54 : l === 3 ? 42 : 36}" text-anchor="middle" dominant-baseline="central">${label}</text></svg>`;
}
const coinSvg = v => `<svg viewBox="0 0 200 200" aria-hidden="true"><circle cx="100" cy="100" r="95" fill="#f2b632" stroke="#7a4b08" stroke-width="8"/><circle cx="100" cy="100" r="77" fill="#ffd466" stroke="#c98a17" stroke-width="4"/>${v === 1 ? '<image href="head.png" x="40" y="40" width="120" height="120"/>' : '<text x="100" y="102" fill="#7a4b08" font-weight="900" font-size="104" text-anchor="middle" dominant-baseline="central">1</text>'}</svg>`;

// ---------- Pomodoro-Uhr und Takt
let pomoAt = 0, minute = '';
function paintPomo() {
  const c = $('#clock'); if (!c) return;
  const p = S.pomodoro, idle = p.phase === 0, left = idle ? S.settings.work * 6e4 : Math.max(0, p.left - (p.paused ? 0 : Date.now() - pomoAt)), s = Math.ceil(left / 1000), a = $('#arc');
  c.textContent = two(Math.floor(s / 60)) + ':' + two(s % 60);
  a.style.stroke = p.phase > 1 ? 'var(--ok)' : 'var(--accent)'; a.style.strokeDasharray = idle ? '0 1' : `${left / p.total} 1`; a.style.visibility = idle || left <= 0 ? 'hidden' : '';
  if (!idle && !p.paused && left <= 0) { device('tick'); refresh(); }
}
setInterval(() => { paintPomo(); const n = full(new Date()); if (n !== minute && $('#sheet').hidden && !(document.activeElement && document.activeElement.tagName === 'INPUT') && !(rolled && !rolled.done)) { minute = n; refresh(); } }, 1000);

// ---------- Aufrufe aus Android
window.otterRefresh = () => { if ($('#sheet').hidden && !(rolled && !rolled.done) && !(document.activeElement && document.activeElement.tagName === 'INPUT' && document.activeElement.value && document.activeElement.id !== 'quick')) refresh(); };
window.otterBack = () => { if (!$('#sheet').hidden) { close(); return true; } if (mode) { mode = ''; refresh(); return true; } if (sub) { go('mehr'); return true; } if (page !== 'heute') { go('heute'); return true; } return false; };
window.otterToast = toast;
window.otterOpen = p => { close(); go(p); };
minute = full(new Date());
refresh();
if (new URLSearchParams(location.search).get('hallo') === '1') sheet('Hallo! Ich wohne jetzt auch hier.', h('p', {}, 'Damit ich mich melden kann, brauche ich gleich deine Erlaubnis für Benachrichtigungen. Und wenn du mich mit dem PC verbindest, sind deine Einträge auf beiden Geräten.'),
  h('div', { class: 'row', style: 'margin-top:12px' }, btn('Später verbinden', () => { close(); device('welcomed'); }, 'grow'), btn('Mit PC verbinden', () => { close(); device('welcomed'); go('mehr', 'verbinden'); }, 'p grow')));
