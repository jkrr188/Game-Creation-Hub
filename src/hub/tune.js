// Regler im Hub: Spiel-Werte („tune“ in game.js) und Ansicht-Einstellungen, live verstellbar.
// Eintrag: { group, key: 'bike.topSpeed', label, min, max, step, show?, unit?, hint?, type?: 'range'|'toggle'|'choice', options?, invert?, restart?, digits? }
// min/max/step sind Rohwerte (wie in game.js); bei invert: true gelten sie für die Anzeige (Anzeige = show / Wert).

export const getPath = (o, key) => key.split('.').reduce((a, k) => (a == null ? undefined : a[k]), o)
export function setPath(o, key, v) {
  const ks = key.split('.'); let a = o
  for (const k of ks.slice(0, -1)) { if (a[k] == null || typeof a[k] !== 'object') a[k] = {}; a = a[k] }
  a[ks.at(-1)] = v
}
const store = {
  get(k, d) { try { const v = JSON.parse(localStorage.getItem(k)); return v ?? d } catch { return d } },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)) } catch { } },
}
export { store }

// ---------- Zahlen ----------
const kind = r => r.type || (typeof r.def === 'boolean' ? 'toggle' : r.options ? 'choice' : 'range')
const show = r => r.show ?? 1
export const toDisp = (r, v) => r.invert ? show(r) / v : v * show(r)
const fromDisp = (r, d) => r.invert ? show(r) / d : d / show(r)
const toSlider = (r, v) => r.invert ? toDisp(r, v) : v
const fromSlider = (r, s) => r.invert ? fromDisp(r, s) : s
const digits = r => { if (r.digits != null) return r.digits; const s = r.invert ? r.step : r.step * show(r); return !s || s >= 1 ? 0 : Math.min(3, Math.ceil(-Math.log10(s) - 1e-9)) }
export const fmt = (r, v) => kind(r) === 'toggle' ? (v ? 'an' : 'aus') : kind(r) === 'choice' ? (r.options.find(o => o[0] === v)?.[1] ?? String(v))
  : toDisp(r, v).toLocaleString('de-DE', { minimumFractionDigits: digits(r), maximumFractionDigits: digits(r), useGrouping: false })
const clean = n => +(+n).toPrecision(6)
const same = (a, b) => typeof a === 'number' && typeof b === 'number' ? Math.abs(a - b) <= 1e-9 * Math.max(1, Math.abs(a)) : Object.is(a, b)

// ---------- ein Regler ----------
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const ICON_RESET = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3.5 8a4.5 4.5 0 1 0 1.4-3.3" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/><path d="M2.5 2.5v3.2h3.2" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></svg>'
let uid = 0
// Baut eine Zeile; onChange(v) übernimmt den Wert. Gibt { el, set(v) } zurück.
export function control(r, value, onChange) {
  const id = 'tc' + ++uid, k = kind(r)
  const row = h('div', 'trow'); row.dataset.key = r.key; row.dataset.type = k
  const head = h('div', 'trow-head')
  const dot = h('span', 'dot'); dot.setAttribute('aria-hidden', 'true')
  const lab = h('label', 'tl', r.label); lab.htmlFor = id
  head.append(dot, lab)
  if (r.restart) head.append(h('span', 'tag', 'ab Neustart'))
  const rst = h('button', 'rst'); rst.type = 'button'; rst.innerHTML = ICON_RESET; rst.title = 'Zurück auf ' + fmt(r, r.def) + (r.unit && k === 'range' ? ' ' + r.unit : ''); rst.setAttribute('aria-label', r.label + ' zurücksetzen')
  rst.onclick = () => onChange(r.def)
  // Erklärung sichtbar unter der Zeile (auch auf Touch) und als Beschreibung für Screenreader
  let hint = null
  if (r.hint) { hint = h('div', 'th', r.hint); hint.id = id + 'h' }
  const describe = (el, ...ids) => { const s = ids.filter(Boolean).join(' '); if (s) el.setAttribute('aria-describedby', s) }
  let set
  if (k === 'toggle') {
    const sw = h('button', 'switch'); sw.type = 'button'; sw.id = id; sw.setAttribute('role', 'switch')
    sw.append(h('i')); sw.onclick = () => onChange(!value)
    head.append(h('span', 'grow'), sw, rst); row.append(head); describe(sw, hint?.id)
    set = v => { sw.setAttribute('aria-checked', !!v) }
  } else if (k === 'choice') {
    head.append(h('span', 'grow'), rst); row.append(head)
    const seg = segmented(r.options, value, v => onChange(v), r.label); seg.el.id = id; seg.el.classList.add('trow-seg'); row.append(seg.el); describe(seg.el, hint?.id)
    set = v => seg.set(v)
  } else {
    const box = h('span', 'tv'), num = h('input', 'num'); num.id = id; num.inputMode = 'decimal'; num.autocomplete = 'off'; num.spellcheck = false
    box.append(num)
    let uid2 = null; if (r.unit) { const u = h('span', 'unit', r.unit); uid2 = u.id = id + 'u'; box.append(u) }
    describe(num, uid2, hint?.id)
    head.append(h('span', 'grow'), box, rst)
    const sl = h('div', 'trow-slide'), rng = h('input'); rng.type = 'range'; rng.setAttribute('aria-label', r.label); rng.tabIndex = -1; describe(rng, hint?.id)
    const smin = r.min, smax = r.max
    rng.min = smin; rng.max = smax; rng.step = r.step || 'any'
    const tick = h('i', 'def'); tick.title = 'Standard: ' + fmt(r, r.def) + (r.unit ? ' ' + r.unit : '')
    const pc = s => Math.max(0, Math.min(1, (s - smin) / (smax - smin || 1)))
    sl.style.setProperty('--d', pc(toSlider(r, r.def)))
    sl.append(rng, tick); row.append(head, sl)
    const clampS = s => Math.max(Math.min(smin, smax), Math.min(Math.max(smin, smax), s))
    rng.oninput = () => onChange(clean(fromSlider(r, +rng.value)))
    const commit = () => {
      const d = parseFloat(num.value.replace(/\s/g, '').replace(',', '.'))
      if (!isFinite(d) || (r.invert && d <= 0)) { num.value = fmt(r, value); return }
      const v = clean(fromSlider(r, clampS(toSlider(r, fromDisp(r, d)))))
      if (!same(v, value)) onChange(v); else num.value = fmt(r, value)
    }
    num.addEventListener('change', commit)
    num.addEventListener('keydown', e => {
      if (e.key === 'Enter') { e.preventDefault(); commit(); num.select() }
      else if (e.key === 'Escape') { num.value = fmt(r, value); num.blur() }
      else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
        e.preventDefault(); const st = (r.step || 0.01) * (e.shiftKey ? 10 : 1) * (e.key === 'ArrowUp' ? 1 : -1)
        onChange(clean(fromSlider(r, clampS(toSlider(r, value) + st)))); num.select()
      }
    })
    num.addEventListener('focus', () => num.select())
    set = v => {
      if (document.activeElement !== num) num.value = fmt(r, v)
      const s = toSlider(r, v); rng.value = s; sl.style.setProperty('--p', pc(s))
      rng.setAttribute('aria-valuetext', fmt(r, v) + (r.unit ? ' ' + r.unit : ''))
    }
    // Ziehen am Wertfeld (wie in Blender/Figma): links/rechts verschieben ändert den Wert
    let drag = null
    num.addEventListener('pointerdown', e => { if (document.activeElement === num || e.pointerType !== 'mouse') return; drag = { x: e.clientX, s: toSlider(r, value), moved: false }; num.setPointerCapture(e.pointerId); e.preventDefault() })
    num.addEventListener('pointermove', e => {
      if (!drag) return; const dx = e.clientX - drag.x; if (Math.abs(dx) > 2) drag.moved = true; if (!drag.moved) return
      const span = smax - smin, st = r.step || span / 200
      const s = clampS(Math.round((drag.s + dx / 160 * span * (e.shiftKey ? 0.1 : 1)) / st) * st)
      const v = clean(fromSlider(r, s)); if (!same(v, value)) onChange(v)
    })
    const end = () => { if (drag && !drag.moved) { num.focus() } drag = null }
    num.addEventListener('pointerup', end); num.addEventListener('pointercancel', () => { drag = null })
  }
  if (hint) row.append(hint)
  const api = { el: row, set(v) { value = v; set(v); const ch = !same(v, r.def); row.classList.toggle('changed', ch); rst.disabled = !ch } }
  api.set(value)
  return api
}

// Segment-Schalter (Radiogruppe mit Pfeiltasten)
export function segmented(items, current, onPick, label) {
  const el = h('div', 'seg'); el.setAttribute('role', 'radiogroup'); if (label) el.setAttribute('aria-label', label)
  const set = v => { for (const b of el.children) { const on = b.dataset.k === String(v); b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1 } }
  el.innerHTML = ''
  for (const [k, t] of items) { const b = h('button', 'chip', t); b.type = 'button'; b.setAttribute('role', 'radio'); b.dataset.k = k; el.append(b) }
  const val = k => items.find(i => String(i[0]) === k)?.[0]
  el.onclick = e => { const b = e.target.closest('.chip'); if (!b) return; set(b.dataset.k); onPick(val(b.dataset.k)) }
  el.onkeydown = e => {
    const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return
    e.preventDefault(); const bs = [...el.children], i = bs.indexOf(document.activeElement), n = bs[(Math.max(0, i) + d + bs.length) % bs.length]
    n.focus(); n.click()
  }
  set(current)
  return { el, set }
}

// ---------- Spiel-Werte ----------
// Vor dem Start: gespeicherte Werte anwenden, wenn der Standard in game.js noch derselbe ist.
export function loadTune(slug, game) {
  const rows = (Array.isArray(game.tune) ? game.tune : []).filter(r => r && typeof r.key === 'string' && getPath(game, r.key) !== undefined)
    .map(r => ({ group: 'Werte', ...r, def: getPath(game, r.key) }))
  const saved = store.get('spielwerk-tune:' + slug, {}), keep = {}
  for (const r of rows) {
    const o = saved[r.key]
    if (o && same(o.d, r.def) && typeof o.v === typeof r.def) { setPath(game, r.key, o.v); keep[r.key] = o }
  }
  store.set('spielwerk-tune:' + slug, keep)
  return rows
}

// Werte-Panel: Gruppen, Zeilen, Fußzeile. ctx = { slug, game, live(), api(), restart() }
export function mountTune(root, foot, rows, ctx) {
  root.textContent = ''; foot.textContent = ''
  const KEY = 'spielwerk-tune:' + ctx.slug, ZU = 'spielwerk-tune-zu:' + ctx.slug
  if (!rows.length) {
    const e = h('div', 'empty')
    e.append(h('b', null, 'Dieses Spiel hat noch keine Regler.'), h('p', null, 'Bitte Claude: „Gib dem Spiel Regler für …“'))
    root.append(e); foot.hidden = true; return { refresh() { }, started() { } }
  }
  foot.hidden = false
  const closed = new Set(store.get(ZU, []))
  const ctl = new Map(), groups = new Map()
  const note = h('div', 'tnote'); note.hidden = true; note.setAttribute('role', 'status')
  const noteTxt = h('span'), noteBtn = h('button', 'ghost sm', 'Jetzt neu starten'); noteBtn.type = 'button'
  noteBtn.onclick = () => ctx.restart()
  note.append(noteTxt, noteBtn)
  root.append(note)
  const value = r => getPath(ctx.game, r.key)
  // Werte, mit denen das laufende Spiel gebaut wurde: Hinweis nur, solange ein Neustart-Wert davon abweicht.
  let built = new Map()
  const started = () => { built = new Map(rows.filter(r => r.restart).map(r => [r.key, value(r)])); syncNote() }
  function syncNote() {
    const open = rows.filter(r => r.restart && built.has(r.key) && !same(value(r), built.get(r.key)))
    note.hidden = !open.length
    if (open.length) noteTxt.textContent = open.length === 1 ? `${open[0].label} wirkt ab Neustart.` : `${open.map(r => r.label).join(', ')} wirken ab Neustart.`
  }
  function apply(r, v) {
    setPath(ctx.game, r.key, v); const live = ctx.live(); if (live && live !== ctx.game) setPath(live, r.key, v)
    if (!r.restart) { try { ctx.api()?.retune?.(r.key, v) } catch (e) { console.error('retune', e) } }
    else syncNote()
    const all = store.get(KEY, {})
    if (same(v, r.def)) delete all[r.key]; else all[r.key] = { v, d: r.def }
    store.set(KEY, all)
    ctl.get(r.key).set(v); refresh()
  }
  for (const r of rows) {
    let g = groups.get(r.group)
    if (!g) {
      const sec = h('section', 'tgroup'), hd = h('div', 'tg-head'), tg = h('button', 'tg-toggle'), body = h('div', 'tg-body')
      tg.type = 'button'; const gid = 'tg' + ++uid; body.id = gid; tg.setAttribute('aria-controls', gid)
      tg.append(h('span', 'caret'), h('span', 'tg-name', r.group), h('span', 'tg-n'))
      const gr = h('button', 'rst'); gr.type = 'button'; gr.innerHTML = ICON_RESET; gr.title = 'Gruppe zurücksetzen'; gr.setAttribute('aria-label', r.group + ' zurücksetzen')
      hd.append(tg, gr); sec.append(hd, body); root.append(sec)
      g = { name: r.group, sec, tg, body, gr, rows: [] }; groups.set(r.group, g)
      const setOpen = o => { tg.setAttribute('aria-expanded', o); body.hidden = !o; sec.classList.toggle('closed', !o) }
      setOpen(!closed.has(r.group))
      tg.onclick = () => { const o = body.hidden; setOpen(o); o ? closed.delete(r.group) : closed.add(r.group); store.set(ZU, [...closed]) }
      gr.onclick = () => { for (const x of g.rows) if (!same(value(x), x.def)) apply(x, x.def) }
    }
    g.rows.push(r)
    const c = control(r, value(r), v => apply(r, v)); ctl.set(r.key, c); g.body.append(c.el)
  }
  // Fußzeile
  const count = h('span', 'tf-count'); count.id = 'tuneCount'; count.setAttribute('aria-live', 'polite')
  const all = h('button', 'ghost sm', 'Alle zurücksetzen'); all.id = 'tuneReset'; all.type = 'button'
  const give = h('button', 'ghost sm strong', 'An Claude geben'); give.id = 'tuneClaude'; give.type = 'button'
  give.title = 'Schreibt die geänderten Werte als Auftrag ins Chat-Feld, damit Claude sie fest ins Spiel übernimmt.'
  const msg = h('p', 'tf-msg'); msg.setAttribute('aria-live', 'polite')
  const btns = h('div', 'tf-btns'); btns.append(all, give)
  foot.append(count, btns, msg)
  const changed = () => rows.filter(r => !same(value(r), r.def))
  all.onclick = () => { for (const r of changed()) apply(r, r.def) }
  give.onclick = async () => {
    const list = changed(); if (!list.length) return
    const text = `Übernimm diese Werte fest in games/${ctx.slug}/game.js:\n` + list.map(r => {
      const u = r.unit && kind(r) === 'range' ? ' ' + r.unit : ''
      const disp = kind(r) === 'range' && (r.show || r.invert) ? ` (${r.label}: ${fmt(r, r.def)} → ${fmt(r, value(r))}${u})` : ` (${r.label})`
      return `- ${r.key} ${JSON.stringify(r.def)} → ${JSON.stringify(value(r))}${disp}`
    }).join('\n')
    window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: text }))
    if (document.getElementById('chatIn')) msg.textContent = 'Steht im Chat-Feld. Abschicken, wenn es passt.'
    else { try { await navigator.clipboard.writeText(text); msg.textContent = 'Kopiert – im Chat bei Claude einfügen.' } catch { msg.textContent = 'Kopieren blockiert.' } }
    setTimeout(() => { msg.textContent = '' }, 5000)
  }
  function refresh() {
    const n = changed().length
    count.textContent = n ? (n === 1 ? '1 Wert geändert' : `${n} Werte geändert`) : 'Alles Standard'
    count.classList.toggle('on', n > 0); all.disabled = !n; give.disabled = !n
    for (const [, g] of groups) { const m = g.rows.filter(r => !same(value(r), r.def)).length; g.tg.querySelector('.tg-n').textContent = m ? String(m) : ''; g.tg.setAttribute('aria-label', g.name + (m ? `, ${m} geändert` : '')); g.gr.disabled = !m }
  }
  refresh(); started()
  return { refresh, rows, started }
}
