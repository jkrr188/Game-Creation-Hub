// Kit-Menü: Missionsauswahl, Pause, Einstellungen und Abschluss als reine Ansicht.
// Bekommt Daten, meldet Aktionen über auf(aktion, daten); kennt weder Speicher noch Laufzeit.
//
// createMenue({ startSlot, endeSlot, pauseSlot, titel, worte, auf }) -> { zeige(schirm, daten), zu(schirm), offen(schirm), dispose(), worte }
//   worte = kampagne.worte (siehe menueWorte); ohne sie gelten die Shooter-Wörter von Häuserkampf.
//   'start'         { titel, pitch, bild?, bestwerte: [{ name, wert }], knopf = 'Los' } -> 'start', 'einstellungen'
//                   Startschirm ohne Kampagne (Rennen, Hüpfspiel). knopf: null = kein eigener Start-Knopf.
//   'missionen'     { missionen: [{ id, name, ort, text, offen, sterne, bestZeit }], gewaehlt, stufe, stufen: [{ id, name }], sterneGesamt }
//                   -> 'mission' (id), 'stufe' (id), 'einstellungen'. Die schon gewählte Karte oder Stufe meldet nichts.
//   'pause'         { ziele: [{ text, status }], checkpoint, extra?: [{ id, name }] } -> 'weiter', 'neustart', 'checkpoint', 'einstellungen', 'menue'
//                   extra = eigene Knöpfe des Spiels, jeder meldet seine id
//   'einstellungen' { zeilen: [{ key, label, typ: 'bereich' | 'schalter' | 'wahl', wert, min, max, schritt, einheit, optionen }] }
//                   -> 'einstellung' ({ key, wert }), 'zurueck'. optionen: [{ id, name }] oder schlichte Werte.
//   'abschluss'     { geschafft, sterne, zeilen: [{ label, wert, punkte }], neu: [name], naechste, checkpoint, rekord? }
//                   ohne sterne keine großen Sterne; ohne punkte (in keiner Zeile, kein d.punkte) eine schlichte Liste Name · Wert
//                   -> 'naechste', 'checkpoint', 'menue'
//
// - zeige() auf einen offenen Schirm frischt ihn auf und hält den Fokus. zu() ohne Namen schließt alles.
// - offen() nennt den obersten offenen Schirm oder null, offen('pause') antwortet mit true/false.
// - Ein Slot ist sichtbar (hidden = false), solange ein Schirm darin offen ist. Der Pause-Slot wird dabei zur
//   Fläche über der ganzen Bühne und fängt jeden Klick ab.
// - 'einstellungen' legt sich über den gerade sichtbaren Schirm. Zurück (Knopf, Esc, B) schließt sie selbst
//   und meldet danach 'zurueck'; der Schirm darunter erscheint wieder.
// - Tasten: Pfeile/WASD bewegen den Fokus (auf einem Regler stellen links/rechts den Wert), Enter drückt,
//   Esc heißt in den Einstellungen 'zurueck' und in der Pause 'weiter' (dort auch P auf einem Knopf). Nur diese Tasten werden abgefangen
//   (Capture-Phase), alle anderen Kürzel des Hubs laufen weiter. Das Gamepad (Steuerkreuz/Stick, A, B) wird nur
//   abgefragt, solange ein Schirm offen ist.
// - Jede Aktion entsteht synchron im click-Handler eines echten <button>; Ton und Maus-Fang dürfen daran hängen.

const SCHIRME = ['einstellungen', 'pause', 'abschluss', 'missionen', 'start']
const STUFEN_IDS = ['leicht', 'normal', 'schwer']
// Standard-Wörter (Shooter): kopf über den Karten, einheit auf jeder Karte, einheiten auf dem Zurück-Knopf
export const WORTE = Object.freeze({
  einheit: 'Einsatz', einheiten: 'Missionen', kopf: 'Einsätze', besprechung: 'Einsatzbesprechung',
  naechste: 'Nächste Mission', starten: 'Einsatz starten', stufen: Object.freeze(['Rekrut', 'Soldat', 'Veteran']),
})
/** menueWorte(kampagne | worte) → alle Wörter, Lücken mit den Standard-Wörtern gefüllt. */
export function menueWorte(quelle) {
  const w = quelle && typeof quelle === 'object' ? (quelle.worte && typeof quelle.worte === 'object' ? quelle.worte : quelle) : {}
  const neu = { ...WORTE, stufen: [...WORTE.stufen] }
  for (const k of Object.keys(WORTE)) {
    if (k === 'stufen') { if (Array.isArray(w.stufen) && w.stufen.length === 3 && w.stufen.every(x => typeof x === 'string' && x)) neu.stufen = [...w.stufen] }
    else if (typeof w[k] === 'string' && w[k]) neu[k] = w[k]
  }
  return neu
}
const ZIEL_ZEICHEN = { geschafft: '✓', aktiv: '▸', offen: '·', verpasst: '–', gescheitert: '✕' }
const ZIEL_WORT = { geschafft: 'geschafft', aktiv: 'läuft', offen: 'offen', verpasst: 'verpasst', gescheitert: 'gescheitert' }
const RICHTUNG = {
  ArrowUp: [0, -1], KeyW: [0, -1], ArrowDown: [0, 1], KeyS: [0, 1],
  ArrowLeft: [-1, 0], KeyA: [-1, 0], ArrowRight: [1, 0], KeyD: [1, 0],
}
const PAD_RICHTUNG = [[12, 0, -1], [13, 0, 1], [14, -1, 0], [15, 1, 0]]

const CSS = `
.sw-m{--sw-m-ink:var(--ink,#e8edef);--sw-m-leise:var(--mute,#97a5ab);--sw-m-linie:var(--line,#2a3236);--sw-m-feld:var(--chip,#232a2d);
  --sw-m-tafel:var(--panel,#191e21);--sw-m-akzent:var(--sig,#ffc21a);--sw-m-akzent-ink:var(--sig-ink,#14191c);--sw-m-ok:var(--ok,#45c7b0);--sw-m-rot:var(--red,#ff6a52);
  box-sizing:border-box;display:grid;gap:12px;margin:14px 0;text-align:left;color:var(--sw-m-ink);font-size:14px;line-height:1.35;text-shadow:none;font-weight:400}
.sw-m[hidden],.sw-m-flaeche[hidden]{display:none}
.sw-m *{box-sizing:border-box}
.sw-m-flaeche{position:absolute;inset:0;z-index:5;display:grid;place-items:center;padding:16px;background:rgba(8,11,13,.72);backdrop-filter:blur(4px);pointer-events:auto;touch-action:manipulation}
.sw-m-flaeche>.sw-m{--sw-m-ink:#e8edef;--sw-m-leise:#97a5ab;--sw-m-linie:#2f383d;--sw-m-feld:#232a2d;--sw-m-tafel:#171c1f;--sw-m-ok:#45c7b0;--sw-m-rot:#ff6a52;
  width:min(420px,100%);max-height:100%;overflow:auto;margin:0;padding:22px 24px;background:var(--sw-m-tafel);border-radius:16px;border-top:6px solid var(--sw-m-akzent);box-shadow:0 24px 60px rgba(0,0,0,.5)}
.photo .sw-m,.photo .sw-m-flaeche{display:none!important}
.sw-m button{font:inherit;color:inherit;margin:0;cursor:pointer;-webkit-tap-highlight-color:transparent}
.sw-m button:focus-visible,.sw-m input:focus-visible,.sw-m-tasten button:focus,.sw-m-tasten input:focus{outline:3px solid var(--sw-m-akzent);outline-offset:2px}
.sw-m-kopf{display:flex;align-items:baseline;justify-content:space-between;gap:12px}
.sw-m-titel{margin:0;font-size:22px;line-height:1.1;font-weight:800;letter-spacing:-.01em}
.sw-m-marke{font-size:11px;font-weight:700;letter-spacing:.09em;text-transform:uppercase;color:var(--sw-m-leise)}
.sw-m-summe{font-weight:700;font-variant-numeric:tabular-nums;white-space:nowrap}
.sw-m-summe b,.sw-m-stern.sw-m-an{color:var(--sw-m-akzent)}
.sw-m-stern{color:var(--sw-m-linie)}
.sw-m-karten{display:grid;grid-template-columns:repeat(auto-fill,minmax(118px,1fr));gap:8px}
.sw-m-karte{position:relative;display:grid;align-content:start;gap:2px;min-height:96px;padding:9px 10px 8px;text-align:left;background:var(--sw-m-feld);border:2px solid transparent;border-radius:10px}
.sw-m-karte:hover:not(:disabled){border-color:var(--sw-m-linie)}
.sw-m-karte.sw-m-gewaehlt{border-color:var(--sw-m-akzent);background:color-mix(in srgb,var(--sw-m-akzent) 13%,var(--sw-m-feld))}
.sw-m-karte:disabled{cursor:default;opacity:.55}
.sw-m-nr{font-size:11px;font-weight:700;letter-spacing:.09em;color:var(--sw-m-leise)}
.sw-m-name{font-weight:700;line-height:1.2;overflow-wrap:anywhere}
.sw-m-ort{font-size:12px;color:var(--sw-m-leise)}
.sw-m-sterne{font-size:15px;letter-spacing:1px;line-height:1.2}
.sw-m-zeit{display:flex;align-items:center;gap:4px;font-size:12px;color:var(--sw-m-leise);font-variant-numeric:tabular-nums}
.sw-m-zeit svg{width:11px;height:11px;flex:none;fill:currentColor}
.sw-m-brief{padding:11px 13px;border-left:4px solid var(--sw-m-akzent);border-radius:4px 10px 10px 4px;background:var(--sw-m-feld)}
.sw-m-brief h3{margin:2px 0 4px;font-size:16px;line-height:1.2}
.sw-m-brief p{margin:0;color:var(--sw-m-ink)}
.sw-m-reihe{display:flex;flex-wrap:wrap;gap:6px}
.sw-m-wahl{flex:1 1 0;min-width:72px;min-height:44px;padding:8px 10px;text-align:center;font-weight:700;background:var(--sw-m-feld);border:2px solid transparent;border-radius:10px}
.sw-m-wahl:hover{border-color:var(--sw-m-linie)}
.sw-m-wahl.sw-m-an{background:var(--sw-m-akzent);color:var(--sw-m-akzent-ink)}
.sw-m-knoepfe{display:grid;gap:8px}
.sw-m-knopf{min-height:46px;padding:10px 16px;text-align:center;font-weight:700;background:var(--sw-m-feld);border:2px solid transparent;border-radius:10px}
.sw-m-knopf:hover{border-color:var(--sw-m-linie)}
.sw-m-knopf.sw-m-haupt{background:var(--sw-m-akzent);color:var(--sw-m-akzent-ink)}
.sw-m-knopf.sw-m-schmal{min-height:44px;padding:8px 14px}
.sw-m-ziele{list-style:none;margin:0;padding:0;display:grid;gap:5px}
.sw-m-ziele li{display:grid;grid-template-columns:18px 1fr;gap:6px;color:var(--sw-m-leise)}
.sw-m-ziele i{font-style:normal;font-weight:700;text-align:center}
.sw-m-ziele .sw-m-z-aktiv{color:var(--sw-m-ink);font-weight:700}
.sw-m-ziele .sw-m-z-aktiv i{color:var(--sw-m-akzent)}
.sw-m-ziele .sw-m-z-geschafft i{color:var(--sw-m-ok)}
.sw-m-ziele .sw-m-z-gescheitert i{color:var(--sw-m-rot)}
.sw-m-ziele .sw-m-z-geschafft span,.sw-m-ziele .sw-m-z-verpasst span{text-decoration:line-through}
.sw-m-zeilen{display:grid;gap:4px}
.sw-m-zeile{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.3fr);align-items:center;gap:6px 12px;min-height:46px;padding:4px 0;border-top:1px solid var(--sw-m-linie)}
.sw-m-zeile>label,.sw-m-zeile>.sw-m-label{font-weight:600}
.sw-m-regler{display:grid;grid-template-columns:1fr auto;align-items:center;gap:10px}
.sw-m-regler input{width:100%;min-width:0;height:28px;margin:0;accent-color:var(--sw-m-akzent);touch-action:pan-y}
.sw-m-regler output{min-width:46px;text-align:right;font-variant-numeric:tabular-nums;color:var(--sw-m-leise)}
.sw-m-zeile .sw-m-wahl{min-width:52px;padding:6px 8px;font-weight:600}
.sw-m-gross{display:flex;justify-content:center;gap:10px;font-size:46px;line-height:1}
.sw-m-gross .sw-m-an{animation:sw-m-stern .5s cubic-bezier(.2,1.5,.4,1) backwards}
.sw-m-gross .sw-m-an:nth-child(2){animation-delay:.28s}
.sw-m-gross .sw-m-an:nth-child(3){animation-delay:.56s}
@keyframes sw-m-stern{from{opacity:0;transform:scale(2.4) rotate(-30deg)}}
.sw-m-wertung{display:grid;grid-template-columns:1fr auto auto;gap:3px 14px;font-variant-numeric:tabular-nums}
.sw-m-wertung span:nth-child(3n+2){color:var(--sw-m-leise);text-align:right}
.sw-m-wertung span:nth-child(3n){text-align:right;font-weight:700}
.sw-m-wertung .sw-m-gesamt{margin-top:4px;padding-top:6px;border-top:1px solid var(--sw-m-linie);font-size:16px;font-weight:800}
.sw-m-neu{display:flex;flex-wrap:wrap;align-items:center;gap:6px}
.sw-m-neu b{padding:3px 9px;border-radius:99px;background:color-mix(in srgb,var(--sw-m-ok) 22%,transparent);color:var(--sw-m-ink);font-weight:700}
.sw-m-rekord{justify-self:center;padding:4px 12px;border-radius:99px;background:var(--sw-m-akzent);color:var(--sw-m-akzent-ink);font-weight:800;letter-spacing:.04em}
.sw-m-bild{display:block;width:100%;max-height:180px;object-fit:cover;border-radius:12px;background:var(--sw-m-feld)}
.sw-m-pitch{margin:0;color:var(--sw-m-leise);font-size:15px}
.sw-m-best{display:grid;grid-template-columns:1fr auto;gap:4px 14px;margin:0;padding:10px 13px;border-radius:10px;background:var(--sw-m-feld);font-variant-numeric:tabular-nums}
.sw-m-best dt{color:var(--sw-m-leise)}
.sw-m-best dd{margin:0;text-align:right;font-weight:700}
@media (prefers-reduced-motion:reduce){.sw-m-gross .sw-m-an{animation:none}}
`

const stile = new WeakMap() // document -> { el, zahl }

const mss = s => { const t = Math.max(0, Math.round(s)); return Math.floor(t / 60) + ':' + String(t % 60).padStart(2, '0') }
const zahl = n => Math.round(n).toLocaleString('de-DE')
const stellen = schritt => { const s = String(schritt); return s.includes('.') ? s.length - s.indexOf('.') - 1 : 0 }
const option = o => o !== null && typeof o === 'object'
  ? { id: o.id ?? o.wert ?? o.value, name: String(o.name ?? o.label ?? o.id ?? o.wert ?? o.value) }
  : { id: o, name: String(o) }

export function createMenue({ startSlot = null, endeSlot = null, pauseSlot = null, titel = '', worte = null, auf = () => {} } = {}) {
  const doc = (startSlot || endeSlot || pauseSlot)?.ownerDocument
  if (!doc) throw new Error('menue: mindestens ein Slot (startSlot, endeSlot, pauseSlot) wird gebraucht')
  const win = doc.defaultView
  const feste = { missionen: startSlot, start: startSlot, pause: pauseSlot, abschluss: endeSlot }
  const W = menueWorte(worte)
  const STUFEN = STUFEN_IDS.map((id, i) => ({ id, name: W.stufen[i] }))
  const schirme = new Map() // name -> { name, root, slot, eltern, setzen, form }
  const slots = new Map() // slot -> { hidden, zahl }
  const taten = new WeakMap() // <button> -> Aktion
  let tot = false, bild = 0, padAlt = null, padNaechst = 0

  let stil = stile.get(doc)
  if (!stil) {
    stil = { el: doc.createElement('style'), zahl: 0 }
    stil.el.id = 'sw-m-css'; stil.el.textContent = CSS
    doc.head.append(stil.el); stile.set(doc, stil)
  }
  stil.zahl++

  // ---------- Bausteine ----------
  const h = (tag, klasse, text) => {
    const el = doc.createElement(tag)
    if (klasse) el.className = klasse
    if (text !== undefined && text !== null) el.textContent = text
    return el
  }
  const knopf = (klasse, text, tat, merk) => {
    const b = h('button', klasse, text)
    b.type = 'button'
    if (merk) b.dataset.f = merk
    taten.set(b, tat)
    return b
  }
  const melde = (aktion, daten) => { if (!tot) auf(aktion, daten) }
  const sterne = (n, klasse) => {
    const box = h('span', klasse)
    for (let i = 0; i < 3; i++) box.append(h('span', 'sw-m-stern' + (i < n ? ' sw-m-an' : ''), '★'))
    box.setAttribute('role', 'img'); box.setAttribute('aria-label', n + ' von 3 Sternen')
    return box
  }
  const schloss = () => {
    const ns = 'http://www.w3.org/2000/svg', svg = doc.createElementNS(ns, 'svg'), p = doc.createElementNS(ns, 'path')
    svg.setAttribute('viewBox', '0 0 12 12'); svg.setAttribute('aria-hidden', 'true')
    p.setAttribute('d', 'M3.5 5V3.6a2.5 2.5 0 0 1 5 0V5H9.6v6H2.4V5zm1.3 0h2.4V3.6a1.2 1.2 0 0 0-2.4 0z')
    svg.append(p)
    return svg
  }

  // ---------- Schirme ----------
  function baueMissionen(s, d) {
    const liste = d.missionen || [], stufen = d.stufen?.length ? d.stufen : STUFEN
    const gewaehlt = liste.find(m => m.id === d.gewaehlt) || null
    const kopf = h('div', 'sw-m-kopf'), summe = h('span', 'sw-m-summe')
    summe.append(h('b', null, '★ '), (d.sterneGesamt ?? liste.reduce((n, m) => n + (m.sterne || 0), 0)) + '/' + liste.length * 3)
    kopf.append(h('span', 'sw-m-marke', W.kopf), summe)

    const karten = h('div', 'sw-m-karten')
    liste.forEach((m, i) => {
      const k = knopf('sw-m-karte' + (m === gewaehlt ? ' sw-m-gewaehlt' : ''), null, () => { if (m.id !== d.gewaehlt) melde('mission', m.id) }, 'm:' + m.id)
      k.dataset.id = m.id
      k.disabled = !m.offen
      k.setAttribute('aria-pressed', String(m === gewaehlt))
      if (m === gewaehlt) k.dataset.std = ''
      const zeit = h('span', 'sw-m-zeit')
      if (!m.offen) zeit.append(schloss(), 'Gesperrt')
      else zeit.textContent = Number.isFinite(m.bestZeit) && m.bestZeit > 0 ? 'Bestzeit ' + mss(m.bestZeit) : 'Noch offen'
      k.append(h('span', 'sw-m-nr', W.einheit + ' ' + (i + 1)), h('span', 'sw-m-name', m.name), h('span', 'sw-m-ort', m.ort || ''), sterne(m.offen ? m.sterne || 0 : 0, 'sw-m-sterne'), zeit)
      karten.append(k)
    })
    s.root.append(kopf, karten)

    if (gewaehlt) {
      const brief = h('div', 'sw-m-brief')
      brief.append(h('span', 'sw-m-marke', W.besprechung), h('h3', null, gewaehlt.ort ? gewaehlt.name + ' · ' + gewaehlt.ort : gewaehlt.name), h('p', null, gewaehlt.text || ''))
      s.root.append(brief)
    }

    const reihe = h('div', 'sw-m-reihe')
    reihe.setAttribute('role', 'group'); reihe.setAttribute('aria-label', 'Schwierigkeit')
    for (const st of stufen) {
      const an = st.id === d.stufe
      const b = knopf('sw-m-wahl' + (an ? ' sw-m-an' : ''), st.name, () => { if (st.id !== d.stufe) melde('stufe', st.id) }, 's:' + st.id)
      b.dataset.id = st.id
      b.setAttribute('aria-pressed', String(an))
      if (an && !gewaehlt) b.dataset.std = ''
      reihe.append(b)
    }
    s.root.append(reihe, knopf('sw-m-knopf sw-m-schmal', 'Einstellungen', () => melde('einstellungen'), 'einstellungen'))
  }

  function bauePause(s, d) {
    const kopf = h('div', 'sw-m-kopf')
    kopf.append(h('h2', 'sw-m-titel', 'Pause'), h('span', 'sw-m-marke', titel))
    s.root.append(kopf)
    if (d.ziele?.length) {
      const ul = h('ul', 'sw-m-ziele')
      ul.setAttribute('aria-label', 'Ziele')
      for (const z of d.ziele) {
        const status = ZIEL_ZEICHEN[z.status] ? z.status : 'offen', li = h('li', 'sw-m-z-' + status), i = h('i', null, ZIEL_ZEICHEN[status])
        i.setAttribute('role', 'img'); i.setAttribute('aria-label', ZIEL_WORT[status])
        li.append(i, h('span', null, z.text))
        ul.append(li)
      }
      s.root.append(ul)
    }
    const box = h('div', 'sw-m-knoepfe'), weiter = knopf('sw-m-knopf sw-m-haupt', 'Weiter', () => melde('weiter'), 'weiter')
    weiter.dataset.std = ''
    box.append(weiter, knopf('sw-m-knopf', 'Neustart', () => melde('neustart'), 'neustart'))
    if (d.checkpoint) box.append(knopf('sw-m-knopf', 'Ab Checkpoint', () => melde('checkpoint'), 'checkpoint'))
    for (const x of d.extra || []) box.append(knopf('sw-m-knopf', x.name, () => melde(x.id), 'x:' + x.id))
    box.append(knopf('sw-m-knopf', 'Einstellungen', () => melde('einstellungen'), 'einstellungen'), knopf('sw-m-knopf', W.einheiten, () => melde('menue'), 'menue'))
    s.root.append(box)
  }

  function baueAbschluss(s, d) {
    const zeilen = d.zeilen || []
    // Sterne nur mit Kampagne (d.sterne gesetzt); ohne sie zeigt der Schirm nur Werte und Rekord
    if (d.sterne !== undefined && d.sterne !== null) s.root.append(sterne(d.geschafft ? Math.max(0, Math.min(3, d.sterne || 0)) : 0, 'sw-m-gross'))
    if (d.rekord) s.root.append(h('span', 'sw-m-rekord', 'Neuer Rekord'))
    // Mit Punkten je Zeile (Kampagne): Name · Wert · Punkte und Summe. Ohne (Rennen, Hüpfspiel): nur Name · Wert.
    const mitPunkten = Number.isFinite(d.punkte) || zeilen.some(z => Number.isFinite(z.punkte))
    if (zeilen.length && mitPunkten) {
      const w = h('div', 'sw-m-wertung')
      for (const z of zeilen) w.append(h('span', null, z.label), h('span', null, z.wert ?? ''), h('span', null, Number.isFinite(z.punkte) ? zahl(z.punkte) : ''))
      const summe = Number.isFinite(d.punkte) ? d.punkte : zeilen.reduce((n, z) => n + (Number.isFinite(z.punkte) ? z.punkte : 0), 0)
      w.append(h('span', 'sw-m-gesamt', 'Punkte'), h('span', 'sw-m-gesamt'), h('span', 'sw-m-gesamt', zahl(summe)))
      s.root.append(w)
    } else if (zeilen.length) {
      const w = h('dl', 'sw-m-best')
      for (const z of zeilen) w.append(h('dt', null, z.label), h('dd', null, z.wert ?? ''))
      s.root.append(w)
    }
    if (d.neu?.length) {
      const neu = h('div', 'sw-m-neu')
      neu.append(h('span', 'sw-m-marke', 'Neu frei'))
      for (const name of d.neu) neu.append(h('b', null, name))
      s.root.append(neu)
    }
    const box = h('div', 'sw-m-knoepfe')
    const weiter = d.geschafft && d.naechste ? knopf('sw-m-knopf sw-m-haupt', W.naechste, () => melde('naechste'), 'naechste') : null
    const punkt = d.checkpoint ? knopf('sw-m-knopf' + (weiter ? '' : ' sw-m-haupt'), 'Ab Checkpoint', () => melde('checkpoint'), 'checkpoint') : null
    const zurueck = knopf('sw-m-knopf', W.einheiten, () => melde('menue'), 'menue')
    ;(weiter || punkt || zurueck).dataset.std = ''
    box.append(...[weiter, punkt, zurueck].filter(Boolean))
    s.root.append(box)
  }

  function baueEinstellungen(s, d) {
    const zeilen = d.zeilen || []
    const form = zeilen.map(z => z.key + ':' + z.typ + ':' + (z.optionen || []).map(o => option(o).id).join(',')).join('|')
    if (s.form === form && s.setzen) { for (const z of zeilen) s.setzen.get(z.key)?.(z); return false }
    s.root.replaceChildren(); s.form = form; s.setzen = new Map()
    const kopf = h('div', 'sw-m-kopf'), zurueck = knopf('sw-m-knopf sw-m-schmal', 'Zurück', () => zurueckAus(s), 'zurueck')
    kopf.append(h('h2', 'sw-m-titel', 'Einstellungen'), zurueck)
    const box = h('div', 'sw-m-zeilen')
    zeilen.forEach((z, nr) => {
      const zeile = h('div', 'sw-m-zeile'), id = 'sw-m-e' + nr
      if (z.typ === 'bereich') {
        const label = h('label', null, z.label), feld = h('div', 'sw-m-regler'), ein = h('input'), aus = h('output')
        const schritt = z.schritt ?? 1, nk = stellen(schritt)
        ein.type = 'range'; ein.id = id; label.htmlFor = id; ein.dataset.f = 'e:' + z.key
        ein.min = z.min ?? 0; ein.max = z.max ?? 100; ein.step = schritt
        const text = () => { aus.textContent = Number(ein.value).toFixed(nk).replace('.', ',') + (z.einheit ? ' ' + z.einheit : '') }
        ein.addEventListener('input', () => { text(); melde('einstellung', { key: z.key, wert: Number(ein.value) }) })
        s.setzen.set(z.key, n => { if (Number(ein.value) !== Number(n.wert)) ein.value = n.wert; text() })
        feld.append(ein, aus); zeile.append(label, feld)
      } else if (z.typ === 'schalter') {
        let an = !!z.wert
        const b = knopf('sw-m-wahl', null, () => { an = !an; mal(); melde('einstellung', { key: z.key, wert: an }) }, 'e:' + z.key)
        const mal = () => { b.textContent = an ? 'An' : 'Aus'; b.classList.toggle('sw-m-an', an); b.setAttribute('aria-checked', String(an)) }
        b.setAttribute('role', 'switch'); b.setAttribute('aria-label', z.label)
        s.setzen.set(z.key, n => { an = !!n.wert; mal() })
        zeile.append(h('span', 'sw-m-label', z.label), b)
      } else if (z.typ === 'wahl') {
        const reihe = h('div', 'sw-m-reihe'), knoepfe = []
        let wert = z.wert
        reihe.setAttribute('role', 'group'); reihe.setAttribute('aria-label', z.label)
        const mal = () => { for (const [b, id] of knoepfe) { b.classList.toggle('sw-m-an', id === wert); b.setAttribute('aria-pressed', String(id === wert)) } }
        for (const o of (z.optionen || []).map(option)) {
          const b = knopf('sw-m-wahl', o.name, () => { if (o.id === wert) return; wert = o.id; mal(); melde('einstellung', { key: z.key, wert }) }, 'e:' + z.key + ':' + o.id)
          knoepfe.push([b, o.id]); reihe.append(b)
        }
        s.setzen.set(z.key, n => { wert = n.wert; mal() })
        zeile.append(h('span', 'sw-m-label', z.label), reihe)
      } else throw new Error(`menue: Einstellung "${z.key}" hat den unbekannten Typ "${z.typ}"`)
      box.append(zeile)
      s.setzen.get(z.key)(z)
    })
    s.root.append(kopf, box)
    ;(box.querySelector('input,button') || zurueck).dataset.std = ''
    return true
  }

  // Startschirm ohne Kampagne: Titel, Satz, Bild, Bestwerte, ein großer Knopf
  function baueStart(s, d) {
    if (d.bild) {
      const img = h('img', 'sw-m-bild')
      img.src = String(d.bild); img.alt = ''; img.decoding = 'async'
      s.root.append(img)
    }
    s.root.append(h('h2', 'sw-m-titel', d.titel ?? titel))
    if (d.pitch) s.root.append(h('p', 'sw-m-pitch', d.pitch))
    const best = (d.bestwerte || []).filter(b => b && b.name)
    if (best.length) {
      const dl = h('dl', 'sw-m-best')
      dl.setAttribute('aria-label', 'Bestwerte')
      for (const b of best) dl.append(h('dt', null, b.name), h('dd', null, b.wert === undefined || b.wert === null || b.wert === '' ? '–' : String(b.wert)))
      s.root.append(dl)
    }
    const box = h('div', 'sw-m-knoepfe'), text = d.knopf === undefined ? 'Los' : d.knopf
    if (text) {
      const los = knopf('sw-m-knopf sw-m-haupt', String(text), () => melde('start'), 'start')
      los.dataset.std = ''
      box.append(los)
    }
    box.append(knopf('sw-m-knopf sw-m-schmal', 'Einstellungen', () => melde('einstellungen'), 'einstellungen'))
    s.root.append(box)
  }

  const BAU = { missionen: baueMissionen, pause: bauePause, abschluss: baueAbschluss, start: baueStart }

  // ---------- Öffnen und Schließen ----------
  const sichtbar = el => !!el && el.getClientRects().length > 0
  const oben = () => { for (const n of SCHIRME) { const s = schirme.get(n); if (s) return s } return null }
  const aktiv = () => { for (const n of SCHIRME) { const s = schirme.get(n); if (s && sichtbar(s.root)) return s } return null }

  function slotAuf(slot) {
    let e = slots.get(slot)
    if (!e) {
      slots.set(slot, e = { hidden: slot.hidden, zahl: 0 })
      slot.hidden = false
      if (slot === pauseSlot) slot.classList.add('sw-m-flaeche')
    }
    e.zahl++
  }
  function slotZu(slot) {
    const e = slots.get(slot)
    if (!e || --e.zahl > 0) return
    slots.delete(slot)
    slot.hidden = e.hidden
    if (slot === pauseSlot) slot.classList.remove('sw-m-flaeche')
  }

  const tippt = () => { const a = doc.activeElement; return !!a?.closest?.('input:not([type=range]),textarea,select,[contenteditable]') }
  function fokus(el, tasten) {
    if (!el) return
    const box = el.closest('.sw-m')
    if (tasten !== undefined) box?.classList.toggle('sw-m-tasten', tasten)
    el.focus({ preventScroll: true })
    if (!box || box.scrollHeight <= box.clientHeight) return
    const r = el.getBoundingClientRect(), b = box.getBoundingClientRect()
    if (r.top < b.top + 8) box.scrollTop -= b.top + 8 - r.top
    else if (r.bottom > b.bottom - 8) box.scrollTop += r.bottom - b.bottom + 8
  }
  const standard = s => s.root.querySelector('[data-std]:not(:disabled)') || s.root.querySelector('button:not(:disabled),input')
  // Missionswahl und ein Startschirm ohne eigenen Knopf liegen über dem Start-Knopf des Hubs: der behält Fokus und Enter
  const eigenerFokus = s => s.name !== 'missionen' && (s.name !== 'start' || !!s.root.querySelector('[data-f="start"]'))

  function zeige(name, daten = {}) {
    if (tot) return
    if (!SCHIRME.includes(name)) throw new Error(`menue: unbekannter Schirm "${name}"`)
    let s = schirme.get(name)
    const neu = !s
    if (neu) {
      const eltern = name === 'einstellungen' ? aktiv() || oben() : null
      const slot = name === 'einstellungen' ? eltern?.slot || pauseSlot || startSlot || endeSlot : feste[name]
      if (!slot) throw new Error(`menue: für "${name}" fehlt der Slot`)
      s = { name, root: h('div', 'sw-m sw-m-' + name), slot, eltern, setzen: null, form: null }
      s.root.addEventListener('click', klick)
      s.root.addEventListener('pointerdown', zeiger)
      if (name === 'pause' || name === 'einstellungen') { s.root.setAttribute('role', 'dialog'); s.root.setAttribute('aria-label', name === 'pause' ? 'Pause' : 'Einstellungen') }
      if (eltern) eltern.root.hidden = true
      const ueber = schirme.get('einstellungen')
      if (ueber && ueber.slot === slot) { ueber.eltern = s; s.root.hidden = true }
      slotAuf(slot)
      slot.append(s.root)
      schirme.set(name, s)
      if (schirme.size === 1) horche(true)
    }
    const drin = s.root.contains(doc.activeElement), merk = drin ? doc.activeElement.dataset?.f : null
    if (name === 'einstellungen') { if (!baueEinstellungen(s, daten)) return }
    else { s.root.replaceChildren(); BAU[name](s, daten) }
    if (drin) fokus((merk && [...s.root.querySelectorAll('[data-f]')].find(el => el.dataset.f === merk && !el.disabled)) || standard(s))
    else if (neu && eigenerFokus(s) && !tippt() && sichtbar(s.root)) fokus(standard(s))
  }

  function zu(name) {
    if (name === undefined) { for (const n of [...schirme.keys()]) zu(n); return }
    const s = schirme.get(name)
    if (!s) return
    const ueber = schirme.get('einstellungen')
    if (ueber && ueber !== s && ueber.slot === s.slot) zu('einstellungen')
    const drin = s.root.contains(doc.activeElement)
    s.root.removeEventListener('click', klick)
    s.root.removeEventListener('pointerdown', zeiger)
    s.root.remove()
    schirme.delete(name)
    slotZu(s.slot)
    if (s.eltern && schirme.get(s.eltern.name) === s.eltern) {
      s.eltern.root.hidden = false
      if (drin) fokus(s.eltern.root.querySelector('[data-f="einstellungen"]') || standard(s.eltern))
    }
    if (!schirme.size) horche(false)
  }

  const offen = name => name === undefined ? oben()?.name ?? null : schirme.has(name)

  // ---------- Bedienung ----------
  function klick(e) {
    const b = e.target.closest?.('button')
    if (!b || b.disabled || !e.currentTarget.contains(b)) return
    taten.get(b)?.()
  }
  function zeiger(e) { e.currentTarget.classList.remove('sw-m-tasten') }

  function zurueckAus(s) {
    if (s.name === 'einstellungen') { zu('einstellungen'); melde('zurueck'); return true }
    if (s.name === 'pause') { s.root.querySelector('[data-f="weiter"]')?.click(); return true }
    return false
  }

  // Start- und Abschluss-Schirm liegen in einer Karte des Hubs: deren Knöpfe (Start, Nochmal) gehören zur Runde dazu.
  const bereich = s => s.slot === pauseSlot ? s.slot : s.slot.parentElement || s.slot
  const ziele = s => [...bereich(s).querySelectorAll('button:not(:disabled),input[type=range]:not(:disabled)')].filter(sichtbar)

  function nachbar(von, dx, dy, liste) {
    const a = von.getBoundingClientRect()
    let best = null, wert = Infinity
    for (const el of liste) {
      if (el === von) continue
      const b = el.getBoundingClientRect()
      const laengs = dx ? ((b.left + b.right) - (a.left + a.right)) / 2 * dx : ((b.top + b.bottom) - (a.top + a.bottom)) / 2 * dy
      if (laengs < 4) continue
      const quer = dx ? Math.max(0, b.top - a.bottom, a.top - b.bottom) : Math.max(0, b.left - a.right, a.left - b.right)
      const mitte = dx ? Math.abs((b.top + b.bottom) - (a.top + a.bottom)) / 2 : Math.abs((b.left + b.right) - (a.left + a.right)) / 2
      if (dx && quer > 0) continue // seitwärts nur in derselben Zeile
      const w = laengs + quer * 4 + mitte * 0.25
      if (w < wert) { wert = w; best = el }
    }
    return best
  }

  function stelle(ein, richtung) {
    const alt = ein.value
    if (richtung > 0) ein.stepUp(); else ein.stepDown()
    if (ein.value !== alt) ein.dispatchEvent(new win.Event('input', { bubbles: true }))
  }

  function bewege(s, dx, dy) {
    const liste = ziele(s), jetzt = doc.activeElement
    if (!liste.includes(jetzt)) { fokus(standard(s) || liste[0], true); return }
    if (dx && jetzt.type === 'range') { stelle(jetzt, dx); return }
    fokus(nachbar(jetzt, dx, dy, liste) || jetzt, true)
  }

  function druecke(s) {
    const jetzt = doc.activeElement
    if (jetzt?.tagName === 'BUTTON' && ziele(s).includes(jetzt)) { jetzt.click(); return true }
    return false
  }

  function taste(e) {
    if (e.ctrlKey || e.metaKey || e.altKey) return
    const s = aktiv()
    if (!s) return
    // Tasten in fremden Bedienelementen (Eingabefelder, Knöpfe, Auswahlgruppen des Hubs) gehören nicht dem Menü
    const fremd = e.target?.closest?.('input,textarea,select,[contenteditable],button,a[href],[role=radiogroup],[role=tablist],[role=listbox]')
    if (fremd && !s.root.contains(fremd)) return
    const schluck = () => { e.preventDefault(); e.stopImmediatePropagation() }
    const r = RICHTUNG[e.code]
    if (r) { schluck(); bewege(s, r[0], r[1]) }
    else if (e.code === 'Escape') {
      if (s.name !== 'einstellungen' && s.name !== 'pause') return
      schluck()
      if (!e.repeat) zurueckAus(s)
    } else if (e.code === 'KeyP' && s.name === 'pause' && s.root.contains(e.target)) { // Fokus auf einem Knopf: input.js überhört P dort
      schluck()
      if (!e.repeat) zurueckAus(s)
    } else if (e.code === 'Enter' || e.code === 'NumpadEnter') {
      const jetzt = doc.activeElement
      if (jetzt?.tagName === 'BUTTON' && ziele(s).includes(jetzt)) { schluck(); if (!e.repeat) jetzt.click() }
      else if (eigenerFokus(s) && !jetzt?.closest?.('button,a[href]')) { schluck(); fokus(standard(s), true) }
    }
  }

  // Gamepad: läuft nur, solange ein Schirm offen ist. Beim Öffnen gehaltene Knöpfe zählen erst nach dem Loslassen.
  function pad(t) {
    bild = win.requestAnimationFrame(pad)
    const s = aktiv()
    let gp = null
    try { const alle = win.navigator.getGamepads?.() || []; for (const p of alle) if (p?.connected) { gp = p; break } } catch { /* Gamepad gesperrt: ohne geht es auch */ }
    if (!gp || !s) { padAlt = null; return }
    const gedrueckt = i => !!gp.buttons[i]?.pressed
    const ax = gp.axes[0] || 0, ay = gp.axes[1] || 0
    let dx = 0, dy = 0
    for (const [i, x, y] of PAD_RICHTUNG) if (gedrueckt(i)) { dx = x; dy = y }
    if (!dx && !dy) { if (Math.abs(ay) > 0.6 && Math.abs(ay) >= Math.abs(ax)) dy = Math.sign(ay); else if (Math.abs(ax) > 0.6) dx = Math.sign(ax) }
    const jetzt = { a: gedrueckt(0), b: gedrueckt(1), dx, dy }
    const alt = padAlt || { a: true, b: true, dx, dy, still: true }
    padAlt = jetzt
    if (alt.still && (dx || dy)) { jetzt.still = true; return }
    if (dx || dy) {
      const frisch = dx !== alt.dx || dy !== alt.dy
      if (frisch || t >= padNaechst) { padNaechst = t + (frisch ? 380 : 130); bewege(s, dx, dy) }
    }
    if (jetzt.a && !alt.a) druecke(s)
    else if (jetzt.b && !alt.b) zurueckAus(s)
  }

  function horche(an) {
    if (an) {
      win.addEventListener('keydown', taste, true)
      padAlt = null
      bild = win.requestAnimationFrame(pad)
    } else {
      win.removeEventListener('keydown', taste, true)
      win.cancelAnimationFrame(bild)
      bild = 0
    }
  }

  function dispose() {
    if (tot) return
    zu()
    tot = true
    if (--stil.zahl <= 0) { stil.el.remove(); stile.delete(doc) }
  }

  return { zeige, zu, offen, dispose, worte: W }
}
