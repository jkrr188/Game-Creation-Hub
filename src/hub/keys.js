// Reiter „Tasten“: Tastenbelegung des laufenden Spiels lesen und ändern.
// Die Spiele lesen feste Tasten (e.code, z. B. KeyW). Eine neue Belegung übersetzt der Hub vorher:
// gedrückte Taste → Spiel-Taste (eigenes Tastatur-Ereignis), die alte Taste ist dann frei/gesperrt.
// Gespeichert je Spiel in 'spielwerk-tasten:<slug>' als { Spiel-Taste: neue Taste }.
import { store, ICON } from './tune.js'

const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const MOVE = (go, back) => [
  { code: 'KeyW', label: go, alt: 'ArrowUp' }, { code: 'KeyS', label: back, alt: 'ArrowDown' },
  { code: 'KeyA', label: 'Links', alt: 'ArrowLeft' }, { code: 'KeyD', label: 'Rechts', alt: 'ArrowRight' },
]
// Belegung je Laufzeit (aus src/kit/input.js, foot/index.js, huepf/index.js). fixed = nur Anzeige.
export const CONTROLS = {
  rally:[['Rallye',[...MOVE('Gas','Bremsen / Rückwärts'),{code:'Space',label:'Handbremse',fixed2:'Pad A'},{code:'KeyC',label:'Kamera',fixed2:'Pad Y'},{code:'KeyR',label:'Zurücksetzen +3 s',fixed2:'Pad B'},{code:'KeyP',label:'Pause',fixed2:'Start'}]]],
  trail:[['Fahren',[...MOVE('Gas / Treten','Bremsen'),{code:'Space',label:'Sprung / Handbremse'},{code:'KeyJ',label:'Sprung / Handbremse',fixed2:'Pad A'},{code:'KeyR',label:'Zurücksetzen'}]]],
  car: [
    ['Fahren', [...MOVE('Gas', 'Bremse / Rückwärts'), { code: 'Space', label: 'Handbremse' }, { code: 'ShiftLeft', label: 'Nitro' }]],
    ['Waffen', [{ code: 'KeyJ', label: 'MG', fixed2: 'Maus L' }, { code: 'KeyK', label: 'Rakete', fixed2: 'Maus R' }]],
    ['Spiel', [{ code: 'KeyC', label: 'Kamera wechseln' }, { code: 'KeyR', label: 'Aufrichten' }, { code: 'KeyP', label: 'Pause' }]],
  ],
  moto: [
    ['Bike & Tricks', [
      { code: 'KeyQ', label: 'Wheelie · manuell' },
      { fixed: 'F', label: 'Gewicht vor' },
      { code: 'KeyX', label: 'Hinterradbremse' },
      { fixed: 'A / D', label: 'Whip in der Luft' },
      { code: 'KeyG', label: 'Scrub + lenken' },
      { code: 'KeyH', label: 'Automatik / manuell' },
      { fixed: 'Bild ↑↓', label: 'Gang wechseln' },
      { fixed: 'RT + ↓', label: 'Pad · Wheelie (linker Stick)' },
      { fixed: 'RB', label: 'Pad · Hinterradbremse' },
    ]],
    ['Streckenbau · Track Builder', [
      { fixed: '1–4', label: 'Bike / Bagger / Raupe / Kipper' },
      { fixed: 'F2', label: 'Bagger · Einfach / Profi' },
      { fixed: 'Shift / Strg', label: 'Höher / tiefer' },
      { fixed: 'G', label: 'Bagger · Form wechseln' },
      { fixed: 'H', label: 'Bagger · glätten' },
      { fixed: 'Z', label: 'Rückgängig' },
      { fixed: 'B / N', label: 'Sprung auswählen' },
      { fixed: 'T / Y', label: 'Probefahrt / zurück' },
      { fixed: 'K / J', label: 'Profi · graben / leeren' },
    ]],
    ['Fahren', [...MOVE('Gas', 'Bremse'), { code: 'Space', label: 'Handbremse' }, { code: 'ShiftLeft', label: 'Wheelie · mit Gas (Hilfe)' }, { code: 'KeyE', label: 'Superman / Nac-Nac' }]],
    ['Spiel', [{ code: 'KeyC', label: 'Kamera wechseln' }, { code: 'KeyR', label: 'Zurück auf Strecke' }, { code: 'KeyP', label: 'Pause' }]],
  ],
  foot: [
    ['Bewegen', [...MOVE('Vorwärts', 'Rückwärts'), { code: 'Space', label: 'Springen' }, { code: 'ShiftLeft', label: 'Sprinten' }, { code: 'KeyC', label: 'Ducken', fixed2: 'Strg' }, { fixed: 'Ducken im Sprint', label: 'Rutschen' }]],
    ['Waffe', [{ fixed: 'Maus links', label: 'Schießen' }, { fixed: 'Maus rechts', label: 'Zielen' }, { fixed: 'Q / E beim Zielen', label: 'Lehnen links / rechts' }, { code: 'KeyR', label: 'Nachladen' }, { code: 'KeyG', label: 'Granate' }, { code: 'KeyB', label: 'Feuermodus' }, { fixed: '1–9 / Rad', label: 'Waffe wählen' }, { code: 'KeyE', label: 'Benutzen / Waffenschrank' }]],
    ['Spiel', [{ code: 'KeyT', label: 'Stil wechseln' }, { code: 'KeyP', label: 'Pause' }]],
  ],
  huepf: [
    ['Bewegen', [...MOVE('Vorwärts', 'Rückwärts'), { code: 'Space', label: 'Springen' }, { code: 'ShiftLeft', label: 'Dash' }, { code: 'KeyC', label: 'Stampfer' }]],
    ['Kamera', [{ fixed: 'Maus', label: 'Umsehen' }, { code: 'KeyQ', label: 'Nach links drehen' }, { code: 'KeyE', label: 'Nach rechts drehen' }]],
    ['Spiel', [{ code: 'KeyR', label: 'Zum Checkpoint' }, { code: 'KeyP', label: 'Pause' }]],
  ],
}
// Werkstatt-Tasten: nicht umbelegbar
const HUB = [{ fixed: 'F', label: 'Fotomodus' }, { fixed: 'V', label: 'A/B-Vergleich' }, { fixed: 'Esc', label: 'Maus freigeben' }]
const RESERVED = new Set(['Escape', 'KeyF', 'KeyV', 'Tab', 'MetaLeft', 'MetaRight', 'AltLeft', 'AltRight', 'ContextMenu'])
const NAMES = { Space: 'Leertaste', ShiftLeft: 'Shift', ShiftRight: 'Shift rechts', ControlLeft: 'Strg', ControlRight: 'Strg rechts', ArrowUp: '↑', ArrowDown: '↓', ArrowLeft: '←', ArrowRight: '→', Enter: 'Enter', Backspace: 'Rück', CapsLock: 'Feststell', Backquote: '^', Minus: 'ß', Equal: '´', BracketLeft: 'Ü', BracketRight: '+', Semicolon: 'Ö', Quote: 'Ä', Backslash: '#', Comma: ',', Period: '.', Slash: '-', IntlBackslash: '<' }
export const keyName = c => NAMES[c] || (/^Key[A-Z]$/.test(c) ? c.slice(3) : /^Digit\d$/.test(c) ? c.slice(5) : /^Numpad/.test(c) ? 'Num ' + c.slice(6) : c)

export function mountKeys(root, { slug, runtime }) {
  const reserved = runtime === 'moto' ? new Set([...RESERVED,'F2','F7','F9']) : RESERVED
  const groups = CONTROLS[runtime] || CONTROLS.car
  const KEY = 'spielwerk-tasten:' + slug
  const actions = groups.flatMap(([, list]) => list).filter(a => a.code)
  const byCode = new Map(actions.map(a => [a.code, a]))
  let map = {} // Spiel-Taste → neue Taste
  { const s = store.obj(KEY); for (const [k, v] of Object.entries(s)) if (byCode.has(k) && typeof v === 'string' && !reserved.has(v)) map[k] = v }
  const phys = a => map[a.code] || a.code // aktuell gedrückte Taste für eine Aktion
  // Übersetzung: neue Taste → Spiel-Taste; gesperrt: umbelegte Spiel-Tasten, die keine andere Aktion übernommen hat
  let toGame = new Map(), blocked = new Set()
  const rebuild = () => {
    toGame = new Map(Object.entries(map).map(([g, p]) => [p, g]))
    blocked = new Set(Object.keys(map).filter(g => !toGame.has(g)))
  }
  rebuild()
  const mine = new WeakSet()
  let capture = null // { a, btn } während auf eine Taste gewartet wird
  const typing = t => t?.closest?.('input,textarea,select,[contenteditable]')
  const onKey = e => {
    if (mine.has(e)) return
    // Warten auf eine Taste nur, solange der Tasten-Knopf den Fokus hat und der Reiter offen ist; Tippen in Feldern bricht ab
    if (capture && (typing(e.target) || document.activeElement !== capture.b || !root.isConnected || !root.offsetParent)) cancel()
    if (capture && e.type === 'keydown') { e.preventDefault(); e.stopImmediatePropagation(); finish(e.code); return }
    if (capture) { e.stopImmediatePropagation(); return }
    if (typing(e.target) || e.ctrlKey && e.code !== 'ControlLeft' && e.code !== 'ControlRight') return
    const g = toGame.get(e.code)
    if (g) {
      e.stopImmediatePropagation()
      if (!e.target?.closest?.('button,a[href],[role=tab],[role=radio],[role=switch],select')) e.preventDefault()
      const ev = new KeyboardEvent(e.type, { code: g, key: e.key, repeat: e.repeat, bubbles: true, cancelable: true, shiftKey: e.shiftKey, altKey: e.altKey, ctrlKey: e.ctrlKey, metaKey: e.metaKey })
      mine.add(ev); (e.target || window).dispatchEvent(ev)
    } else if (blocked.has(e.code)) e.stopImmediatePropagation()
  }
  addEventListener('keydown', onKey, true); addEventListener('keyup', onKey, true)
  // Klick woanders hin beendet das Warten (auch auf Touch/Safari, wo Knöpfe beim Klicken keinen Fokus bekommen)
  addEventListener('pointerdown', e => { if (capture && !capture.b.contains(e.target)) cancel() }, true)
  function cancel() { if (!capture) return; capture = null; msg.textContent = ''; render() }

  // ---------- Oberfläche ----------
  root.textContent = ''
  const intro = h('p', 'pane-note', 'Taste anklicken, dann die neue drücken. Rechts: zweite Taste, die auch geht.')
  root.append(intro)
  const msg = h('p', 'pane-msg'); msg.id = 'keysMsg'; msg.setAttribute('role', 'status'); msg.setAttribute('aria-live', 'polite')
  const rows = new Map()
  const zu = new Set(store.list('spielwerk-tasten-zu').filter(x => typeof x === 'string'))
  const section = (name, list, editable) => {
    const sec = h('section', 'tgroup'), hd = h('div', 'tg-head'), tg = h('button', 'tg-toggle'), body = h('div', 'tg-body')
    tg.type = 'button'; const caret = h('span', 'caret'); caret.innerHTML = ICON.chevron
    body.id = 'kg-' + name.toLowerCase().replace(/\W+/g, '-'); tg.setAttribute('aria-controls', body.id)
    tg.append(caret, h('span', 'tg-name', name), h('span', 'tg-n'))
    hd.append(tg)
    let gr = null
    if (editable) {
      gr = h('button', 'rst'); gr.type = 'button'; gr.innerHTML = ICON.reset; gr.title = 'Gruppe auf Standard'; gr.setAttribute('aria-label', name + ' zurücksetzen')
      gr.onclick = () => { for (const a of list) if (a.code) delete map[a.code]; save() }
      hd.append(gr)
    }
    const setOpen = o => { tg.setAttribute('aria-expanded', o); body.hidden = !o; sec.classList.toggle('closed', !o) }
    setOpen(!zu.has(name)); tg.onclick = () => { const o = body.hidden; setOpen(o); o ? zu.delete(name) : zu.add(name); store.set('spielwerk-tasten-zu', [...zu]) }
    sec.append(hd, body); root.append(sec)
    for (const a of list) {
      const row = h('div', 'trow krow'); row.dataset.search = [a.label, name, a.fixed, a.fixed2, a.code && keyName(a.code), 'taste tasten steuerung'].filter(Boolean).join(' ').toLowerCase()
      const mk = h('span', 'mk'); mk.setAttribute('aria-hidden', 'true')
      const lab = h('span', 'tl'); const lt = h('span', 'tl-t', a.label); lt.title = a.label; lab.append(lt)
      const ctl = h('div', 'tctl kctl')
      // Eine Tastenkappe für alles: umbelegbar = Knopf, fest (Maus, Werkstatt) = gleiche Kappe ohne Klick, Zweittaste = leise Kappe
      if (a.code) {
        const b = h('button', 'kbd-btn'); b.type = 'button'; b.dataset.code = a.code
        b.onclick = () => start(a, b)
        b.addEventListener('blur', () => { if (capture?.b === b) setTimeout(() => { if (capture?.b === b && document.activeElement !== b) cancel() }) })
        const alt = h('span', 'kbd-btn alt'); alt.setAttribute('role', 'img')
        ctl.append(b, alt); row._alt = alt
        const rst = h('button', 'rst'); rst.type = 'button'; rst.innerHTML = ICON.reset; rst.setAttribute('aria-label', a.label + ': Standard-Taste')
        rst.onclick = () => { delete map[a.code]; save() }
        row.append(mk, lab, rst, ctl)
        rows.set(a.code, { row, b, rst, a })
      } else {
        const k = h('span', 'kbd-btn fixed', a.fixed); k.title = 'Feste Taste'
        ctl.append(k); row.append(mk, lab, h('span'), ctl)
      }
      body.append(row)
    }
    return { sec, gr, list }
  }
  const secs = groups.map(([n, list]) => section(n, list, true))
  section('Werkstatt', runtime === 'moto' ? [{...HUB[0], fixed:'F7'}, {...HUB[1], fixed:'F9'}, HUB[2]] : HUB, false)
  const foot = h('div', 'pane-row')
  const all = h('button', 'btn sm', 'Alle Tasten auf Standard'); all.type = 'button'; all.id = 'keysReset'
  all.onclick = () => { map = {}; save() }
  foot.append(all); root.append(foot, msg)

  function render() {
    for (const { row, b, rst, a } of rows.values()) {
      const p = phys(a), ch = p !== a.code
      b.textContent = capture?.a === a ? 'Taste drücken …' : keyName(p)
      b.classList.toggle('wait', capture?.a === a)
      b.setAttribute('aria-label', `${a.label}: ${keyName(p)}. Klicken zum Ändern`)
      row.classList.toggle('changed', ch); rst.disabled = !ch
      rst.title = ch ? 'Zurück auf ' + keyName(a.code) : 'Standard'
      // Zweite Taste (Pfeil) nur, solange sie nicht anders belegt ist
      { const alt = [a.alt && !toGame.has(a.alt) && keyName(a.alt), a.fixed2].filter(Boolean); row._alt.textContent = alt.join(' / '); row._alt.hidden = !alt.length || capture?.a === a; row._alt.title = alt.length ? 'Geht auch: ' + alt.join(' oder ') : ''; row._alt.setAttribute('aria-label', alt.length ? 'oder ' + alt.join(' oder ') : '') }
    }
    for (const s of secs) { const n = s.list.filter(a => a.code && map[a.code]).length; s.sec.querySelector('.tg-n').textContent = n ? String(n) : ''; if (s.gr) s.gr.disabled = !n; s.sec.classList.toggle('has-changed', n > 0) }
    all.disabled = !Object.keys(map).length
  }
  function save() { for (const [k, v] of Object.entries(map)) if (k === v) delete map[k]; store.set(KEY, map); rebuild(); render() }
  function start(a, b) {
    if (capture?.a === a) { capture = null; render(); return }
    capture = { a, b }; if (document.activeElement !== b) b.focus(); msg.textContent = `Neue Taste für „${a.label}“ drücken (Esc = abbrechen).`; render()
  }
  function finish(code) {
    const { a, b } = capture; capture = null
    if (code === 'Escape') { msg.textContent = 'Abgebrochen.'; render(); b.focus(); return }
    if (reserved.has(code)) { msg.textContent = `${keyName(code)} gehört der Werkstatt – bitte eine andere Taste.`; render(); b.focus(); return }
    const old = phys(a)
    // Taste schon vergeben? Dann tauschen die beiden Aktionen ihre Tasten.
    const other = actions.find(x => x !== a && phys(x) === code)
    map[a.code] = code
    if (other) { map[other.code] = old; msg.textContent = `${a.label}: ${keyName(code)} – getauscht mit „${other.label}“ (jetzt ${keyName(old)}).` }
    else msg.textContent = `${a.label}: ${keyName(code)}.`
    save(); b.focus()
  }
  render()
  return { map: () => ({ ...map }), keyFor: c => phys(byCode.get(c) || { code: c }) }
}
