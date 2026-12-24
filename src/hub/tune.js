// Inspektor der Werkstatt: Regler-Zeilen, einklappbare Gruppen, Suche, Voreinstellungen, A/B-Vergleich.
// Eintrag: { group, key: 'bike.topSpeed', label, min, max, step, show?, unit?, hint?, type?: 'range'|'toggle'|'choice'|'tiles', options?, swatch?, invert?, restart?, digits? }
// 'tiles' = Bild-Auswahl (Kacheln, z. B. Art-Style); swatch: { key: [3 Farben] } bis ein Vorschaubild da ist (api.thumb(key, url))
// min/max/step sind Rohwerte (wie in game.js); bei invert: true gelten sie für die Anzeige (Anzeige = show / Wert).
// Bedienung eines Zahlenfelds (wie Blender/Figma): ziehen = verstellen (Shift fein), klicken = tippen,
// Pfeiltasten = 1 Schritt (Strg = 10), Doppelklick = Standard. Gelber Strich links = geändert, Pfeil vor dem Feld = zurücksetzen.
// Auswahl: bis 3 kurze Einträge (≤ 6 Zeichen, z. B. Auto/An/Aus) als Segment-Schalter, sonst als Ausklappliste – immer in der Zeile.

export const getPath = (o, key) => key.split('.').reduce((a, k) => (a == null ? undefined : a[k]), o)
export function setPath(o, key, v) {
  const ks = key.split('.'); let a = o
  for (const k of ks.slice(0, -1)) { if (a[k] == null || typeof a[k] !== 'object') a[k] = {}; a = a[k] }
  a[ks.at(-1)] = v
}
const store = {
  get(k, d) { try { const v = JSON.parse(localStorage.getItem(k)); return v ?? d } catch { return d } },
  // Gespeicherte Daten können aus einer älteren Version stammen oder von Hand geändert sein: Form prüfen
  list(k) { const v = this.get(k, []); return Array.isArray(v) ? v : [] },
  obj(k) { const v = this.get(k, {}); return v && typeof v === 'object' && !Array.isArray(v) ? v : {} },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)) } catch { } },
}
export { store }

// ---------- Zahlen ----------
export const kind = r => r.type || (typeof r.def === 'boolean' ? 'toggle' : r.options ? 'choice' : 'range')
const show = r => r.show ?? 1
export const toDisp = (r, v) => r.invert ? show(r) / v : v * show(r)
const fromDisp = (r, d) => r.invert ? show(r) / d : d / show(r)
const toSlider = (r, v) => r.invert ? toDisp(r, v) : v
const fromSlider = (r, s) => r.invert ? fromDisp(r, s) : s
const digits = r => { if (r.digits != null) return r.digits; const s = r.invert ? r.step : r.step * show(r); return !s || s >= 1 ? 0 : Math.min(3, Math.ceil(-Math.log10(s) - 1e-9)) }
export const fmt = (r, v) => kind(r) === 'toggle' ? (v ? 'an' : 'aus') : kind(r) === 'choice' || kind(r) === 'tiles' ? (r.options.find(o => o[0] === v)?.[1] ?? String(v))
  : toDisp(r, v).toLocaleString('de-DE', { minimumFractionDigits: digits(r), maximumFractionDigits: digits(r), useGrouping: false })
const clean = n => +(+n).toPrecision(6)
export const same = (a, b) => typeof a === 'number' && typeof b === 'number' ? Math.abs(a - b) <= 1e-9 * Math.max(1, Math.abs(a)) : Object.is(a, b)

// ---------- Bausteine ----------
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const svg = d => `<svg viewBox="0 0 16 16" aria-hidden="true">${d}</svg>`
export const ICON = {
  // Neu starten (Spiel) und „wirkt erst nach Neustart“: Kreis im Uhrzeigersinn mit Start-Dreieck. Zurücksetzen: Pfeil gegen den Uhrzeigersinn.
  restart: svg('<path d="M13.2 8.6A5.2 5.2 0 1 1 11.6 4.3"/><path d="M12.2 1.9v2.8H9.4"/><path d="M6.6 5.9v4.4L10 8.1z" class="fc"/>'),
  reset: svg('<path d="M3.5 8a4.5 4.5 0 1 0 1.3-3.2"/><path d="M3 2.6v2.6h2.6"/>'),
  chevron: svg('<path d="M6 4l4 4-4 4"/>'),
  search: svg('<circle cx="7" cy="7" r="4.2"/><path d="M10.2 10.2L13.5 13.5"/>'),
  x: svg('<path d="M4.5 4.5l7 7M11.5 4.5l-7 7"/>'),
  check: svg('<path d="M3.2 8.4l3 3 6.6-6.8"/>'),
  save: svg('<path d="M3 2.5h8l2.5 2.5v8.5h-10.5z"/><path d="M5.5 2.5v3.5h5v-3.5M5.5 13.5v-4h5v4"/>'),
  trash: svg('<path d="M3 4.5h10M6.5 4.5v-2h3v2M4.5 4.5l.6 9h5.8l.6-9"/>'),
  compare: svg('<path d="M8 2v12"/><path d="M2.5 4h4v8h-4z"/><path d="M9.5 4h4v8h-4z" stroke-dasharray="1.6 1.4"/>'),
  sliders: svg('<path d="M2.5 4.5h11M2.5 11.5h11"/><circle cx="6" cy="4.5" r="1.6" class="f"/><circle cx="10.5" cy="11.5" r="1.6" class="f"/>'),
  eye: svg('<path d="M1.5 8s2.4-4.5 6.5-4.5S14.5 8 14.5 8s-2.4 4.5-6.5 4.5S1.5 8 1.5 8z"/><circle cx="8" cy="8" r="2"/>'),
  keys: svg('<rect x="1.5" y="4" width="13" height="8" rx="1.5"/><path d="M4 6.5h1M7.5 6.5h1M11 6.5h1M5 9.5h6"/>'),
  box: svg('<path d="M8 1.8l5.5 3v6.4L8 14.2l-5.5-3V4.8z"/><path d="M2.5 4.8L8 7.8l5.5-3M8 7.8v6.4"/>'),
  gauge: svg('<path d="M2.5 11a5.5 5.5 0 1 1 11 0"/><path d="M8 11l2.5-3.5"/>'),
  camera: svg('<path d="M2 5h2.5l1.2-1.5h4.6L11.5 5H14v7.5H2z"/><circle cx="8" cy="8.6" r="2.3"/>'),
}
let uid = 0
const nextId = p => p + ++uid
// Wert-Bereich: Kein Wert außerhalb des Schiebers, auch wenn invert die Richtung dreht
const clampS = (r, s) => Math.max(Math.min(r.min, r.max), Math.min(Math.max(r.min, r.max), s))

// Eine Zeile: Markierung · Name · Zurücksetzen · Bedienelement. onChange(v) übernimmt den Wert. Gibt { el, set(v), r } zurück.
// Zurücksetzen steht vor dem Feld, damit alle Felder rechts bündig mit Suche und Werkzeugleiste enden.
export const useSeg = r => r.options.length <= 3 && r.options.every(o => String(o[1]).length <= 6)
export function control(r, value, onChange) {
  const id = r.id || nextId('tc'), k = kind(r)
  const row = h('div', 'trow'); row.dataset.key = r.key; row.dataset.type = k
  row.dataset.search = [r.label, r.group, r.hint, r.unit, r.search].filter(Boolean).join(' ').toLowerCase()
  const mk = h('span', 'mk'); mk.setAttribute('aria-hidden', 'true')
  const lab = h('label', 'tl'); lab.htmlFor = id; const lt = h('span', 'tl-t', r.label); lt.title = r.label; lab.append(lt)
  // „Wirkt erst nach Neustart“: kleines Text-Schild (kein Pfeil – Pfeile heißen hier immer „zurücksetzen“)
  if (r.restart) { const t = h('span', 'tag', 'Neustart'); t.title = 'Wirkt erst nach „Neu starten“ (Knopf oben)'; lab.append(t) }
  const def = () => fmt(r, r.def) + (r.unit && k === 'range' ? ' ' + r.unit : '')
  const rst = h('button', 'rst'); rst.type = 'button'; rst.innerHTML = ICON.reset; rst.setAttribute('aria-label', r.label + ' zurücksetzen')
  rst.onclick = () => onChange(r.def)
  // Erklärung: Tooltip beim Zeigen/Fokus, für Screenreader als Beschreibung, auf Touch als eine leise Zeile
  let hint = null
  if (r.hint) { hint = h('div', 'th', r.hint); hint.id = id + 'h'; row.classList.add('has-hint') }
  const describe = (el, ...ids) => { const s = ids.filter(Boolean).join(' '); if (s) el.setAttribute('aria-describedby', s) }
  const ctl = h('div', 'tctl')
  row.append(mk, lab, rst, ctl)
  let set
  const extra = {}
  if (k === 'toggle') {
    const sw = h('button', 'switch'); sw.type = 'button'; sw.id = id; sw.setAttribute('role', 'switch')
    sw.append(h('i')); sw.onclick = () => onChange(!value); describe(sw, hint?.id)
    ctl.append(sw)
    set = v => { sw.setAttribute('aria-checked', !!v) }
  } else if (k === 'tiles') {
    // Bild-Auswahl (Art-Style): Kacheln mit Vorschaubild (oder Farbverlauf, solange es keins gibt) + Name, Pfeiltasten wie eine Radiogruppe
    const now = h('span', 'tiles-now'); ctl.append(now)
    const grid = h('div', 'tiles'); grid.id = id; grid.setAttribute('role', 'radiogroup'); grid.setAttribute('aria-label', r.label); describe(grid, hint?.id)
    const tiles = new Map()
    for (const [v, t, tip] of r.options) {
      // tileGroups: { key: 'Überschrift' } → kleine Zwischen-Überschrift vor dieser Kachel (z. B. Basis Realistisch/Toon/Low-Poly)
      if (r.tileGroups?.[v]) { const sub = h('span', 'tile-sub', r.tileGroups[v]); sub.setAttribute('aria-hidden', 'true'); grid.append(sub) }
      const b = h('button', 'tile'); b.type = 'button'; b.setAttribute('role', 'radio'); b.dataset.k = v; b.title = tip ? `${t} – ${tip}` : t
      const th = h('span', 'thumb'); th.setAttribute('aria-hidden', 'true')
      const sw = r.swatch?.[v]; if (sw) th.style.background = `linear-gradient(165deg, ${sw[0]} 0 38%, ${sw[1]} 38% 62%, ${sw[2]} 62%)`
      const img = h('img'); img.alt = ''; img.hidden = true; img.decoding = 'async'; th.append(img)
      b.append(th, h('span', 'tn', t)); grid.append(b); tiles.set(String(v), { b, img })
    }
    const val = kk => r.options.find(o => String(o[0]) === kk)?.[0]
    grid.onclick = e => { const b = e.target.closest('.tile'); if (b) onChange(val(b.dataset.k)) }
    grid.onkeydown = e => {
      const bs = [...grid.querySelectorAll('.tile')], i = Math.max(0, bs.indexOf(document.activeElement))
      const cols = Math.max(1, bs.filter(b => b.offsetTop === bs[0].offsetTop).length)
      const d = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: cols, ArrowUp: -cols, Home: -i, End: bs.length - 1 - i }[e.key]; if (d === undefined) return
      e.preventDefault(); const n = bs[Math.max(0, Math.min(bs.length - 1, i + d))]; n.focus(); onChange(val(n.dataset.k))
    }
    lab.onclick = e => { e.preventDefault(); grid.querySelector('[tabindex="0"]')?.focus() }
    row.classList.add('has-tiles'); row.append(grid)
    set = v => { for (const [kk, { b }] of tiles) { const on = kk === String(v); b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1 } now.textContent = fmt(r, v) }
    extra.thumb = (kk, url) => { const t = tiles.get(String(kk)); if (!t || !url) return; t.img.src = url; t.img.hidden = false; t.b.classList.add('shot') }
  } else if (k === 'choice' && useSeg(r)) {
    const seg = segmented(r.options, value, v => onChange(v), r.label); seg.el.id = id; seg.el.classList.add('trow-seg'); describe(seg.el, hint?.id)
    ctl.append(seg.el); lab.onclick = e => { e.preventDefault(); seg.el.querySelector('[tabindex="0"]')?.focus() }
    set = v => seg.set(v)
  } else if (k === 'choice') {
    // Ausklappliste (wie in Blender): lange oder viele Einträge, eine Zeile hoch
    const wrap = h('div', 'select sm'), sel = h('select'); sel.id = id; describe(sel, hint?.id)
    for (const [v, t, tip] of r.options) { const o = h('option', null, t); o.value = String(v); if (tip) o.title = tip; sel.append(o) }
    sel.onchange = () => { const o = r.options.find(x => String(x[0]) === sel.value); if (o) onChange(o[0]) }
    wrap.append(sel); ctl.append(wrap)
    set = v => { sel.value = String(v) }
  } else {
    // Zahlenfeld mit Fortschrittslinie (Anteil am Bereich) und Standard-Marke
    const field = h('div', 'field'), fill = h('span', 'fill'), mark = h('span', 'defmark'), num = h('input', 'num')
    num.id = id; num.inputMode = 'decimal'; num.autocomplete = 'off'; num.spellcheck = false
    num.setAttribute('role', 'spinbutton'); num.setAttribute('aria-valuemin', Math.min(toDisp(r, r.min), toDisp(r, r.max))); num.setAttribute('aria-valuemax', Math.max(toDisp(r, r.min), toDisp(r, r.max)))
    fill.setAttribute('aria-hidden', 'true'); mark.setAttribute('aria-hidden', 'true'); mark.title = 'Standard: ' + def()
    field.append(fill, mark, num)
    let unitId = null; if (r.unit) { const u = h('span', 'unit', r.unit); unitId = u.id = id + 'u'; u.setAttribute('aria-hidden', 'true'); field.append(u) }
    describe(num, hint?.id)
    if (r.unit) num.setAttribute('aria-label', `${r.label} (${r.unit})`)
    ctl.append(field)
    // Schieber nur für Touch (eigene Zeile darunter); mit Maus zieht man direkt am Feld
    const sl = h('div', 'trow-slide'), rng = h('input'); rng.type = 'range'; rng.setAttribute('aria-label', r.label); rng.tabIndex = -1; describe(rng, unitId, hint?.id)
    rng.min = r.min; rng.max = r.max; rng.step = r.step || 'any'
    sl.append(rng); row.append(sl)
    const pc = s => Math.max(0, Math.min(1, (s - r.min) / (r.max - r.min || 1)))
    field.style.setProperty('--d', pc(toSlider(r, r.def)))
    rng.oninput = () => onChange(clean(fromSlider(r, +rng.value)))
    const stepBy = n => onChange(clean(fromSlider(r, clampS(r, Math.round((toSlider(r, value) + n * (r.step || 0.01)) / (r.step || 0.01)) * (r.step || 0.01)))))
    const commit = () => {
      const d = parseFloat(num.value.replace(/\s/g, '').replace(',', '.'))
      if (isFinite(d) && !(r.invert && d <= 0)) {
        const v = clean(fromSlider(r, clampS(r, toSlider(r, fromDisp(r, d)))))
        if (!same(v, value)) onChange(v)
      }
      // Immer den Wert zeigen, der wirklich gilt (begrenzt, gerundet oder unverändert) – auch wenn das Feld den Fokus behält
      num.value = fmt(r, value)
    }
    num.addEventListener('change', commit)
    num.addEventListener('keydown', e => {
      const big = e.ctrlKey || e.metaKey ? 10 : 1
      if (e.key === 'Enter') { e.preventDefault(); commit(); num.select() }
      else if (e.key === 'Escape') { num.value = fmt(r, value); num.blur() }
      else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') { e.preventDefault(); stepBy((e.key === 'ArrowUp' ? 1 : -1) * big); num.value = fmt(r, value); num.select() }
      else if (e.key === 'PageUp' || e.key === 'PageDown') { e.preventDefault(); stepBy((e.key === 'PageUp' ? 10 : -10)); num.value = fmt(r, value); num.select() }
    })
    num.addEventListener('focus', () => { field.classList.add('edit'); num.select() })
    num.addEventListener('blur', () => { field.classList.remove('edit'); num.value = fmt(r, value) })
    field.addEventListener('dblclick', e => { e.preventDefault(); onChange(r.def); num.blur() })
    set = v => {
      if (document.activeElement !== num) num.value = fmt(r, v)
      const s = toSlider(r, v); rng.value = s; field.style.setProperty('--p', pc(s))
      const vt = fmt(r, v) + (r.unit ? ' ' + r.unit : ''); num.setAttribute('aria-valuenow', toDisp(r, v)); num.setAttribute('aria-valuetext', vt); rng.setAttribute('aria-valuetext', vt)
    }
    // Ziehen am Feld: ganze Feldbreite = ganzer Bereich, Shift = zehnmal feiner, Strg = in 10er-Schritten
    let drag = null
    field.addEventListener('pointerdown', e => {
      if (e.button !== 0 || document.activeElement === num || e.pointerType !== 'mouse') return
      drag = { x: e.clientX, s: toSlider(r, value), moved: false, w: field.getBoundingClientRect().width || 120, acc: 0, lx: e.clientX }
      field.setPointerCapture(e.pointerId); e.preventDefault()
    })
    field.addEventListener('pointermove', e => {
      if (!drag) return
      const dx = e.clientX - drag.lx; drag.lx = e.clientX
      drag.acc += dx * (e.shiftKey ? 0.1 : 1)
      if (Math.abs(e.clientX - drag.x) > 2) { drag.moved = true; field.classList.add('scrub') }
      if (!drag.moved) return
      const span = r.max - r.min, st = (r.step || span / 200) * (e.ctrlKey ? 10 : 1)
      const s = clampS(r, Math.round((drag.s + drag.acc / drag.w * span) / st) * st)
      const v = clean(fromSlider(r, s)); if (!same(v, value)) onChange(v)
    })
    const end = () => { if (drag && !drag.moved) num.focus(); drag = null; field.classList.remove('scrub') }
    field.addEventListener('pointerup', end); field.addEventListener('pointercancel', () => { drag = null; field.classList.remove('scrub') })
  }
  // Doppelklick auf den Namen = Standard
  lab.addEventListener('dblclick', e => { e.preventDefault(); onChange(r.def) })
  if (hint) row.append(hint)
  const api = { ...extra, el: row, r, set(v) { value = v; set(v); const ch = !same(v, r.def); row.classList.toggle('changed', ch); rst.disabled = !ch; rst.title = ch ? 'Zurück auf ' + def() + ' (Doppelklick auf den Wert)' : 'Standard' } }
  api.set(value)
  return api
}

// Segment-Schalter (Radiogruppe mit Pfeiltasten)
export function segmented(items, current, onPick, label) {
  const el = h('div', 'seg'); el.setAttribute('role', 'radiogroup'); if (label) el.setAttribute('aria-label', label)
  const set = v => { for (const b of el.children) { const on = b.dataset.k === String(v); b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1 } }
  el.innerHTML = ''
  for (const [k, t, tip] of items) { const b = h('button', 'chip', t); b.type = 'button'; b.setAttribute('role', 'radio'); b.dataset.k = k; if (tip) b.title = tip; el.append(b) }
  const val = k => items.find(i => String(i[0]) === k)?.[0]
  el.onclick = e => { const b = e.target.closest('.chip'); if (!b || b.disabled) return; set(b.dataset.k); onPick(val(b.dataset.k)) }
  el.onkeydown = e => {
    const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return
    e.preventDefault(); const bs = [...el.children], i = bs.indexOf(document.activeElement), n = bs[(Math.max(0, i) + d + bs.length) % bs.length]
    n.focus(); n.click()
  }
  set(current)
  return { el, set }
}

// ---------- Gruppen ----------
// rows: Einträge mit group; o = { value(r), apply(r, v), closedKey, extra?(group, body) }. Einträge mit type 'custom' bringen el mit.
export function mountGroups(root, rows, o) {
  const closed = new Set(store.list(o.closedKey).filter(x => typeof x === 'string'))
  const ctl = new Map(), groups = new Map()
  for (const r of rows) {
    let g = groups.get(r.group)
    if (!g) {
      const sec = h('section', 'tgroup'), hd = h('div', 'tg-head'), tg = h('button', 'tg-toggle'), body = h('div', 'tg-body')
      tg.type = 'button'; const gid = nextId('tg'); body.id = gid; tg.setAttribute('aria-controls', gid)
      const caret = h('span', 'caret'); caret.innerHTML = ICON.chevron
      tg.append(caret, h('span', 'tg-name', r.group), h('span', 'tg-n'))
      const gr = h('button', 'rst'); gr.type = 'button'; gr.innerHTML = ICON.reset; gr.title = 'Gruppe auf Standard'; gr.setAttribute('aria-label', r.group + ' zurücksetzen')
      hd.append(tg, gr); sec.append(hd, body); root.append(sec); sec.dataset.group = r.group
      g = { name: r.group, sec, tg, body, gr, rows: [] }; groups.set(r.group, g)
      const setOpen = op => { tg.setAttribute('aria-expanded', op); body.hidden = !op; sec.classList.toggle('closed', !op) }
      g.setOpen = setOpen
      setOpen(!closed.has(r.group))
      tg.onclick = () => { const op = body.hidden; setOpen(op); op ? closed.delete(r.group) : closed.add(r.group); store.set(o.closedKey, [...closed]) }
      gr.onclick = () => { for (const x of g.rows) if (x.type !== 'custom' && !same(o.value(x), x.def)) o.apply(x, x.def) }
    }
    if (r.type === 'custom') { r.el.dataset.search ??= [r.label, r.group, r.search].filter(Boolean).join(' ').toLowerCase(); g.body.append(r.el); continue }
    g.rows.push(r)
    const c = control(r, o.value(r), v => o.apply(r, v)); ctl.set(r.key, c); g.body.append(c.el)
  }
  function refresh() {
    for (const [, g] of groups) {
      const m = g.rows.filter(r => !same(o.value(r), r.def)).length
      g.tg.querySelector('.tg-n').textContent = m ? String(m) : ''
      g.tg.setAttribute('aria-label', g.name + (m ? `, ${m} geändert` : ''))
      g.gr.disabled = !m; g.sec.classList.toggle('has-changed', m > 0)
    }
  }
  refresh()
  return { ctl, groups, refresh }
}

// ---------- Spiel-Werte ----------
// Vor dem Start: gespeicherte Werte anwenden, wenn der Standard in game.js noch derselbe ist.
export function loadTune(slug, game) {
  const rows = (Array.isArray(game.tune) ? game.tune : []).filter(r => r && typeof r.key === 'string' && getPath(game, r.key) !== undefined)
    .map(r => ({ group: 'Werte', ...r, def: getPath(game, r.key) }))
  const saved = store.obj('spielwerk-tune:' + slug), keep = {}
  for (const r of rows) {
    const o = saved[r.key]
    if (o && same(o.d, r.def) && typeof o.v === typeof r.def) { setPath(game, r.key, o.v); keep[r.key] = o }
  }
  store.set('spielwerk-tune:' + slug, keep)
  return rows
}

// Voreinstellungen je Spiel: [{ name, v: { key: wert } }] in 'spielwerk-presets:<slug>'. „Standard“ ist eingebaut.
export const presetKey = slug => 'spielwerk-presets:' + slug

// Werte-Panel: Werkzeugleiste (Voreinstellung, A/B), Gruppen, Fußzeile.
// ctx = { slug, game, live(), api(), restart(), bar?: Element für die Werkzeugleiste (bleibt oben stehen), onCompare?(on),
//         datei?: wohin Claude die Werte schreibt, name?(r): Name des Werts dort }
export function mountTune(root, foot, rows, ctx) {
  root.textContent = ''; foot.textContent = ''
  const barRoot = ctx.bar || root
  if (ctx.bar) ctx.bar.textContent = ''
  const KEY = 'spielwerk-tune:' + ctx.slug
  if (!rows.length) {
    const e = h('div', 'empty')
    e.append(h('b', null, 'Noch keine Regler'), h('p', null, 'Schreib Claude im Chat: „Gib dem Spiel Regler für …“'))
    root.append(e); foot.hidden = true; if (ctx.bar) ctx.bar.hidden = true
    return { refresh() { }, started() { }, rows, setAB() { }, get comparing() { return false } }
  }
  foot.hidden = false
  const value = r => getPath(ctx.game, r.key)
  // ---- Werkzeugleiste ----
  const bar = h('div', 'ptool'); bar.setAttribute('role', 'toolbar'); bar.setAttribute('aria-label', 'Voreinstellungen')
  const sel = h('select', 'psel'); sel.id = 'presetSel'; sel.setAttribute('aria-label', 'Voreinstellung laden')
  const selWrap = h('div', 'select sm'); selWrap.append(sel)
  const ib = (id, icon, label) => { const b = h('button', 'ib'); b.type = 'button'; if (id) b.id = id; b.innerHTML = icon; b.title = label; b.setAttribute('aria-label', label); return b }
  const bSave = ib('presetSave', ICON.save, 'Aktuelle Werte als Voreinstellung speichern')
  const bDel = ib('presetDel', ICON.trash, 'Voreinstellung löschen')
  const bAB = ib('abBtn', ICON.compare, 'Vergleich: zwischen deinen Werten (A) und Standard (B) umschalten (Taste V)'); bAB.setAttribute('aria-pressed', 'false')
  bAB.append(h('span', 'ib-t', 'A/B'))
  bar.append(selWrap, bSave, bDel, h('span', 'sep'), bAB)
  // Speichern: Name direkt in der Leiste eintippen (kein Browser-Dialog), Haken = speichern, x = abbrechen
  const form = h('form', 'pform'); form.hidden = true; form.id = 'presetForm'
  const nameIn = h('input'); nameIn.id = 'presetName'; nameIn.maxLength = 32; nameIn.placeholder = 'Name'; nameIn.setAttribute('aria-label', 'Name der Voreinstellung'); nameIn.autocomplete = 'off'
  const ok = ib('presetOk', ICON.check, 'Speichern'); ok.type = 'submit'
  const no = ib(null, ICON.x, 'Abbrechen')
  form.append(nameIn, ok, no)
  // Vergleich läuft: gelbes Band mit „Zurück zu A“
  const abNote = h('div', 'abbar'); abNote.hidden = true; abNote.id = 'abNote'; abNote.setAttribute('role', 'status')
  const abBack = h('button', 'btn sm', 'Zurück zu A'); abBack.type = 'button'; abBack.id = 'abBack'
  abNote.append(h('b', 'abpill', 'B'), h('span', 'abtx', 'Standardwerte laufen'), abBack)
  barRoot.append(bar, form, abNote)
  // ---- Neustart-Hinweis ----
  const note = h('div', 'tnote'); note.hidden = true; note.setAttribute('role', 'status')
  const noteTxt = h('span'), noteBtn = h('button', 'btn sm', 'Neu starten'); noteBtn.type = 'button'
  noteBtn.onclick = () => ctx.restart()
  note.append(noteTxt, noteBtn)
  root.append(note)
  let built = new Map()
  const started = () => { built = new Map(rows.filter(r => r.restart).map(r => [r.key, value(r)])); syncNote() }
  function syncNote() {
    const open = rows.filter(r => r.restart && built.has(r.key) && !same(value(r), built.get(r.key)))
    note.hidden = !open.length
    if (open.length) noteTxt.textContent = open.length === 1 ? `${open[0].label} wirkt erst nach Neustart.` : `${open.map(r => r.label).join(', ')} wirken erst nach Neustart.`
  }
  // Wert setzen; persist = false beim A/B-Vergleich (nur vorführen, nichts speichern)
  function setVal(r, v, persist = true) {
    setPath(ctx.game, r.key, v); const live = ctx.live(); if (live && live !== ctx.game) setPath(live, r.key, v)
    if (!r.restart) { try { ctx.api()?.retune?.(r.key, v) } catch (e) { console.error('retune', e) } }
    else syncNote()
    if (persist) {
      const all = store.obj(KEY)
      if (same(v, r.def)) delete all[r.key]; else all[r.key] = { v, d: r.def }
      store.set(KEY, all)
    }
    G.ctl.get(r.key).set(v)
  }
  function apply(r, v) { if (ab) return; setVal(r, v); refresh() }
  const G = mountGroups(root, rows, { value, apply, closedKey: 'spielwerk-tune-zu:' + ctx.slug })
  // ---- Fußzeile ----
  const count = h('span', 'tf-count'); count.id = 'tuneCount'; count.setAttribute('aria-live', 'polite')
  const all = h('button', 'ib'); all.id = 'tuneReset'; all.type = 'button'; all.innerHTML = ICON.reset; all.title = 'Alle Werte auf Standard'; all.setAttribute('aria-label', 'Alle zurücksetzen')
  const give = h('button', 'btn primary', 'An Claude geben'); give.id = 'tuneClaude'; give.type = 'button'
  give.title = 'Schreibt die geänderten Werte als Auftrag ins Chat-Feld, damit Claude sie fest ins Spiel übernimmt.'
  const msg = h('p', 'tf-msg'); msg.setAttribute('aria-live', 'polite')
  const line = h('div', 'tf-line'); line.append(count, all, give)
  foot.append(line, msg)
  const changed = () => rows.filter(r => !same(value(r), r.def))
  all.onclick = () => { for (const r of changed()) apply(r, r.def) }
  give.onclick = async () => {
    const list = changed(); if (!list.length || ab) return
    const text = `Übernimm diese Werte fest in ${ctx.datei || `games/${ctx.slug}/game.js`}:\n` + list.map(r => {
      const u = r.unit && kind(r) === 'range' ? ' ' + r.unit : ''
      const disp = kind(r) === 'range' && (r.show || r.invert) ? ` (${r.label}: ${fmt(r, r.def)} → ${fmt(r, value(r))}${u})` : ` (${r.label})`
      return `- ${ctx.name?.(r) ?? r.key} ${JSON.stringify(r.def)} → ${JSON.stringify(value(r))}${disp}`
    }).join('\n')
    window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text, typ: 'gefuehl' } }))
    if (document.getElementById('chatIn')) msg.textContent = 'Steht im Chat-Feld. Abschicken, wenn es passt.'
    else { try { await navigator.clipboard.writeText(text); msg.textContent = 'Kopiert – im Chat bei Claude einfügen.' } catch { msg.textContent = 'Kopieren blockiert.' } }
    setTimeout(() => { msg.textContent = '' }, 5000)
  }
  // ---- Voreinstellungen ----
  const PK = presetKey(ctx.slug)
  const presets = () => store.list(PK).filter(p => p && typeof p.name === 'string' && p.v && typeof p.v === 'object')
  const valuesOf = p => Object.fromEntries(rows.map(r => [r.key, p && Object.hasOwn(p.v, r.key) && typeof p.v[r.key] === typeof r.def ? p.v[r.key] : r.def]))
  const matches = vals => rows.every(r => same(value(r), vals[r.key]))
  function fillSel() {
    sel.textContent = ''
    const cur = matches(valuesOf(null)) ? '' : presets().find(p => matches(valuesOf(p)))?.name
    const add = (v, t) => { const op = h('option', null, t); op.value = v; sel.append(op); return op }
    const head = add('#', cur == null ? 'Eigene Werte' : cur || 'Standard'); head.disabled = true; head.hidden = true
    add('', 'Standard')
    for (const p of presets()) add('p:' + p.name, p.name)
    sel.value = cur == null ? '#' : cur === '' ? '' : 'p:' + cur
    bDel.disabled = !cur || !!ab
  }
  // Während des Vergleichs ist die Leiste gesperrt: Laden/Speichern würde sonst Standard statt deiner Werte nehmen
  sel.onchange = () => {
    const v = sel.value; if (v === '#' || ab) { fillSel(); return }
    const p = v ? presets().find(x => 'p:' + x.name === v) : null
    const vals = valuesOf(p)
    for (const r of rows) if (!same(value(r), vals[r.key])) setVal(r, vals[r.key])
    refresh(); flash(p ? `„${p.name}“ geladen` : 'Standard geladen')
  }
  bSave.onclick = () => { if (ab) return; form.hidden = false; bar.hidden = true; nameIn.value = sel.value.startsWith('p:') ? sel.value.slice(2) : ''; nameIn.focus(); nameIn.select() }
  const closeForm = focus => { form.hidden = true; bar.hidden = false; if (focus !== false) bSave.focus() }
  no.onclick = () => closeForm()
  form.addEventListener('keydown', e => { if (e.key === 'Escape') { e.preventDefault(); closeForm() } })
  form.onsubmit = e => {
    e.preventDefault(); if (ab) { closeForm(); return }
    const name = nameIn.value.trim().slice(0, 32); if (!name || name === 'Standard') { nameIn.focus(); return }
    const list = presets().filter(p => p.name !== name)
    list.push({ name, v: Object.fromEntries(rows.map(r => [r.key, value(r)])) })
    store.set(PK, list); closeForm(); fillSel(); flash(`„${name}“ gespeichert`)
  }
  bDel.onclick = () => {
    if (ab) return
    const name = sel.value.startsWith('p:') ? sel.value.slice(2) : (presets().find(p => matches(valuesOf(p)))?.name)
    if (!name) return
    store.set(PK, presets().filter(p => p.name !== name)); fillSel(); flash(`„${name}“ gelöscht`)
  }
  // ---- A/B-Vergleich: B = Standard, live vorgeführt, nichts gespeichert ----
  let ab = null
  function setAB(on) {
    if (!!ab === on) return
    if (on) {
      if (!form.hidden) closeForm(false)
      ab = new Map(rows.map(r => [r.key, value(r)]))
      for (const r of rows) if (!same(value(r), r.def)) setVal(r, r.def, false)
    } else {
      const keep = ab; ab = null
      for (const r of rows) if (!same(value(r), keep.get(r.key))) setVal(r, keep.get(r.key), false)
    }
    bAB.setAttribute('aria-pressed', on); root.classList.toggle('comparing', on); barRoot.classList.toggle('comparing', on)
    for (const g of G.groups.values()) g.sec.inert = on
    sel.disabled = bSave.disabled = on
    abNote.hidden = !on
    ctx.onCompare?.(on)
    refresh()
  }
  bAB.onclick = () => setAB(!ab)
  abBack.onclick = () => { setAB(false); bAB.focus() }
  addEventListener('keydown', e => {
    if (e.code !== (ctx.game.runtime === 'moto' ? 'F9' : 'KeyV') || e.repeat || e.ctrlKey || e.metaKey || e.altKey || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    if (!changed().length && !ab) return
    e.preventDefault(); setAB(!ab)
  })
  let flashT
  function flash(t) { msg.textContent = t; clearTimeout(flashT); flashT = setTimeout(() => { msg.textContent = '' }, 2500) }
  function refresh() {
    const n = ab ? [...ab].filter(([k]) => { const r = rows.find(x => x.key === k); return !same(ab.get(k), r.def) }).length : changed().length
    count.textContent = ab ? 'Vergleich: Standard' : n ? (n === 1 ? '1 Wert geändert' : `${n} Werte geändert`) : 'Alles Standard'
    count.classList.toggle('on', n > 0 && !ab); all.disabled = !n || !!ab; give.disabled = !n || !!ab
    bAB.disabled = !n && !ab
    G.refresh(); if (!ab) fillSel(); else bDel.disabled = true
  }
  refresh(); started()
  return { refresh, rows, started, apply, groups: G.groups, setAB, get comparing() { return !!ab } }
}

// ---------- Suche über alle Einstellungen ----------
// Blendet in den Bereichen alle Zeilen ohne Treffer aus, Gruppen mit Treffern klappen auf; Reiter zeigen die Trefferzahl.
// Ohne Treffer zeigt jeder Bereich eine Zeile „Keine Einstellung für …“ mit „Suche leeren“. onRun(aktiv, treffer) meldet den Stand.
export function setupSearch(input, clear, panes, onRun = () => { }) {
  for (const p of panes) {
    const e = h('div', 'search-empty'); e.hidden = true; e.setAttribute('role', 'status')
    const t = h('p'), b = h('button', 'btn sm', 'Suche leeren'); b.type = 'button'
    b.onclick = () => { input.value = ''; run(); input.focus() }
    e.append(t, b); (p.pane.querySelector('.pane-scroll') || p.pane).prepend(e); p.empty = e; p.emptyTxt = t
  }
  // Treffer im Namen gelb unterlegen; passt nur ein Stichwort (z. B. „fov“ bei „Weitwinkel“), steht es leise darunter
  // Gruppenname und die Sammelwörter der Tasten erklären sich selbst und stehen nicht darunter.
  const GENERIC = 'taste tasten steuerung'
  const paint = (lt, name, words) => {
    const low = name.toLowerCase(), spans = []
    for (const w of words) { let i = low.indexOf(w); while (i >= 0) { spans.push([i, i + w.length]); i = low.indexOf(w, i + w.length) } }
    spans.sort((a, b) => a[0] - b[0])
    lt.textContent = ''
    let at = 0
    for (const [a, b] of spans) { if (b <= at) continue; const s = Math.max(a, at); lt.append(name.slice(at, s), h('mark', 'hl', name.slice(s, b))); at = b }
    lt.append(name.slice(at))
  }
  const mark = (el, words) => {
    const lt = el.querySelector('.tl-t'); if (!lt) return
    const name = lt.title || lt.textContent, low = name.toLowerCase()
    paint(lt, name, words)
    const grp = el.closest('.tgroup')?.querySelector('.tg-name')?.textContent.toLowerCase() || ''
    const other = words.filter(w => !low.includes(w) && !grp.includes(w) && !GENERIC.includes(w))
    let why = el.querySelector(':scope>.swhy')
    if (!other.length) { why?.remove(); return }
    const toks = el.dataset.search.split(/[\s,.:;()–-]+/)
    const found = other.map(w => toks.find(t => t.includes(w)) || w)
    if (!why) { why = h('span', 'swhy'); el.append(why) }
    why.textContent = 'passt zu „' + [...new Set(found)].join('“, „') + '“'
  }
  const run = () => {
    const q = input.value.trim(), words = q.toLowerCase().split(/\s+/).filter(Boolean)
    clear.hidden = !words.length
    let total = 0
    for (const p of panes) {
      const { pane, tab } = p
      let n = 0
      for (const el of pane.querySelectorAll('[data-search]')) {
        const hit = !words.length || words.every(w => el.dataset.search.includes(w))
        el.classList.toggle('miss', !hit); if (hit && words.length) n++
        mark(el, hit ? words : [])
      }
      for (const sec of pane.querySelectorAll('.tgroup')) {
        const any = !words.length || sec.querySelector('[data-search]:not(.miss)')
        const gn = sec.querySelector('.tg-name'); if (gn) { gn.dataset.name ??= gn.textContent; paint(gn, gn.dataset.name, any ? words : []) }
        sec.classList.toggle('miss', !any)
        sec.classList.toggle('found', !!words.length && !!any)
      }
      pane.classList.toggle('searching', !!words.length)
      const b = tab.querySelector('.hits'); if (b) b.textContent = words.length ? String(n) : ''
      tab.classList.toggle('nohit', !!words.length && !n)
      p.n = n; total += n
    }
    for (const p of panes) { p.empty.hidden = !words.length || p.n > 0; p.emptyTxt.textContent = total ? `Hier nichts zu „${q}“ – Treffer in anderen Reitern.` : `Keine Einstellung für „${q}“` }
    input.setAttribute('aria-description', words.length ? `${total} Treffer` : '')
    onRun(!!words.length, total)
    return total
  }
  input.addEventListener('input', run)
  input.addEventListener('keydown', e => { if (e.key === 'Escape' && input.value) { e.preventDefault(); input.value = ''; run() } })
  clear.onclick = () => { input.value = ''; run(); input.focus() }
  return { run }
}
