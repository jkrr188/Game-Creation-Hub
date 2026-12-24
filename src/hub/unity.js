// Unity-Spiele im Hub: Bühne mit Vorschaubild und Knöpfen statt WebGL-Vorschau. Das Spiel selbst läuft in einem eigenen Fenster.
// Daten kommen vom lokalen Dienst (GET /api/unity, Ereignis „unity“ über „spielwerk:server“). Ohne Dienst gibt es keine Unity-Spiele.
import { starteBereiche, suchbareReiter, aktiverReiter, zeigeReiter, zeigeSuchbar, zeigeTreffer } from './bereiche.js'
import { mountTune, setupSearch, setPath, getPath, same } from './tune.js'

const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const $ = id => document.getElementById(id)
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const mmss = s => { s = Math.max(0, Math.round(s)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}` }

export const istUnity = id => typeof id === 'string' && id.startsWith('unity-')

export async function unityApi(weg, data, signal) {
  try {
    const r = await fetch('/api/unity' + weg, { method: data ? 'POST' : 'GET', signal, headers: { 'x-spielwerk-token': TOKEN, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
    const j = await r.json().catch(() => ({}))
    return r.ok ? j : { error: j.error || 'HTTP ' + r.status }
  } catch { return { error: 'Der Dienst antwortet nicht.' } }
}

// Stand aller Unity-Spiele oder null (Online-Hub, alter Dienst, keine Antwort). Der Start des Hubs wartet höchstens 3 s darauf.
export async function ladeUnity() {
  if (!TOKEN) return null
  const ac = new AbortController(), t = setTimeout(() => ac.abort(), 3000)
  const r = await unityApi('', null, ac.signal)
  clearTimeout(t)
  return Array.isArray(r.spiele) ? r : null
}
export const bildUrl = s => s.bild ? `/api/unity/bild?game=${encodeURIComponent(s.id)}&t=${encodeURIComponent(TOKEN)}&v=${encodeURIComponent(s.bildStand ?? 0)}` : ''

// Spiel-Beschreibung in der Form der Browser-Spiele. Regler liegen unter „werte.“, damit ein Name wie „title“ nichts überschreibt.
export function unitySpec(s) {
  const spec = { title: s.title, pitch: s.pitch || '', keys: s.tasten || [], runtime: 'unity', style: 'realistic', quality: 'high', camera: ['ego'], unity: s, werte: {} }
  spec.tune = (s.regler || []).map(({ wert, ...r }) => { setPath(spec, 'werte.' + r.key, wert); return { ...r, key: 'werte.' + r.key } })
  return spec
}

export function starteUnity({ slug, game, games, rows, hud, settings }) {
  let stand = game.unity, daten = { bereit: true }, meldung = '', wartet = false
  const nameVon = id => games[id]?.title || 'ein anderes Spiel'

  // ---------- Bühne ----------
  const stage = $('stage'); stage.classList.add('unity')
  const buehne = h('section', 'ubuehne'); buehne.id = 'unityStage'; buehne.setAttribute('aria-label', 'Unity-Spiel')
  const bild = h('img', 'ubild'); bild.id = 'unityBild'; bild.alt = ''; bild.hidden = true
  bild.onload = () => { bild.hidden = false }; bild.onerror = () => { bild.hidden = true }
  const text = h('div', 'utext'), titel = h('h1'), pitch = h('p', 'upitch')
  const knopf = (id, cls, t, fn) => { const b = h('button', cls, t); b.type = 'button'; b.id = id; b.onclick = fn; return b }
  const ruf = async weg => {
    meldung = ''; wartet = true; zeichne()
    if (weg === '/start') await sendeWerte()
    const r = await unityApi(weg, { game: slug })
    wartet = false; if (r.error) meldung = r.error
    zeichne()
  }
  const play = knopf('unityPlay', 'play', 'Spielen', () => ruf('/start'))
  const neu = knopf('unityBauen', 'ub', 'Neu bauen', () => ruf('/bauen'))
  const editor = knopf('unityEditor', 'ub', 'In Unity öffnen', () => ruf('/editor'))
  const ende = knopf('unityStop', 'ub', 'Beenden', () => ruf('/stop'))
  const reihe = h('div', 'ureihe'); reihe.append(play, neu, editor, ende)
  const zeile = h('p', 'ustand'); zeile.id = 'unityStand'; zeile.setAttribute('role', 'status')
  const zeit = h('span', 'uzeit'); zeit.setAttribute('aria-hidden', 'true')
  const zText = h('span'); zeile.append(zText, zeit)
  text.append(titel, pitch, reihe, zeile); buehne.append(bild, text); stage.append(buehne)

  // ---------- Regler: geänderte Werte gehen gesammelt an den Dienst und wirken im laufenden Spiel ----------
  let werteUhr = null
  function sendeWerte() {
    clearTimeout(werteUhr); werteUhr = null
    if (!rows.length) return
    const werte = Object.fromEntries(rows.map(r => [r, getPath(game, r.key)]).filter(([r, v]) => !same(v, r.def)).map(([r, v]) => [r.key.slice('werte.'.length), v]))
    return unityApi('/werte', { game: slug, werte }).then(r => { if (r.error) { meldung = 'Regler: ' + r.error; zeichne() } })
  }
  const api = { retune() { clearTimeout(werteUhr); werteUhr = setTimeout(sendeWerte, 150) } }

  // ---------- Leiste ----------
  $('gameTitle').textContent = $('pitch').title = ''
  const sel = $('games'); sel.textContent = ''
  for (const [k, v] of Object.entries(games)) { const o = h('option', null, v.unity ? v.title + ' · Unity' : v.title); o.value = k; o.selected = k === slug; sel.append(o) }
  sel.onchange = () => { const k = sel.value; if (k === slug) return; try { sessionStorage.setItem('sw-play', k); localStorage.setItem('spielwerk-spiel', k) } catch { } location.reload() }
  document.querySelector('.transport').hidden = true
  let sucht = false
  const syncBar = () => { $('tuneBar').hidden = aktiverReiter()?.id !== 'tab-werte' || sucht || !rows.length }
  const tasten = game.keys.filter(k => Array.isArray(k) && k.length > 1)
  starteBereiche({ ohneTasten: !tasten.length, ohneAussehen: true, lokal: true, wahl: syncBar })
  const kopf = h('section', 'tgroup'), body = h('div', 'tg-body')
  for (const [k, t] of tasten) {
    const row = h('div', 'trow krow'), lab = h('span', 'tl'), ctl = h('div', 'tctl kctl')
    row.dataset.search = `${t} ${k} taste tasten steuerung`.toLowerCase()
    lab.append(h('span', 'tl-t', t)); ctl.append(h('span', 'kbd-btn fixed', k)); row.append(h('span', 'mk'), lab, h('span'), ctl); body.append(row)
  }
  kopf.append(body); $('keymap').replaceChildren(kopf)
  const karte = $('spielBild'); karte.onload = () => { karte.hidden = false }; karte.onerror = () => { karte.hidden = true }
  const tuneUI = mountTune($('tune'), $('tuneFoot'), rows, { slug, game, live: () => null, api: () => api, restart() { }, bar: $('tuneBar'),
    datei: `unity/GameCreationHub/Assets/Spiele/${slug.replace(/^unity-/, '')}/werte.json`, name: r => r.key.slice('werte.'.length), onCompare: on => { $('abBadge').hidden = !on } })
  setupSearch($('setSearch'), $('setSearchX'), suchbareReiter().map(id => ({ pane: $(id.replace('tab-', 'pv-')), tab: $(id) })), on => { sucht = on; syncBar(); zeigeTreffer(on) })
  $('setSearch').addEventListener('input', () => {
    const t = aktiverReiter()?.id, treffer = x => +($(x).querySelector('.hits')?.textContent || 0)
    if (!$('setSearch').value.trim() || !t || treffer(t) > 0) return
    const andere = suchbareReiter().find(x => treffer(x) > 0); if (andere) { zeigeReiter(andere, { ruhig: true }); zeigeTreffer(true) }
  })
  addEventListener('keydown', e => {
    if (e.key !== '/' || e.ctrlKey || e.metaKey || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    e.preventDefault(); zeigeSuchbar(); $('setSearch').focus()
  })
  $('settingsBtn').onclick = () => settings(slug, games)
  $('perfState').textContent = 'Unity-Spiele rechnen in einem eigenen Fenster direkt auf deiner Grafikkarte.'
  $('perfState').classList.add('ok')
  for (const id of ['copyMetrics', 'forceWebgl', 'gpuMode']) $(id).hidden = true

  // ---------- Anzeige ----------
  function lage() {
    const job = daten.job
    if (meldung) return [meldung, 'fehler']
    if (daten.bereit === false) return [daten.grund || 'Unity ist auf diesem Rechner noch nicht eingerichtet.', 'fehler']
    if (job?.game === slug) return [job.text || { bauen: 'Wird gebaut', szene: 'Szene wird angelegt', pruefen: 'Wird geprüft' }[job.art] || 'Unity arbeitet', 'laeuft', job.seit]
    if (stand.laeuft) return ['Läuft in eigenem Fenster', 'ok']
    if (stand.fehler) return [stand.fehler, 'fehler']
    if (job) return [`Unity arbeitet gerade an „${nameVon(job.game)}“`, 'laeuft', job.seit]
    if (!stand.gebaut) return ['Noch nicht gebaut. „Spielen“ baut es zuerst, beim ersten Mal dauert das länger.', '']
    if (stand.veraltet) return ['Seit dem letzten Bau hat sich etwas geändert. „Neu bauen“ holt den neuesten Stand.', 'warn']
    return ['Bereit. Öffnet ein eigenes Fenster.', 'ok']
  }
  let seit = null
  const tick = () => { zeit.textContent = seit ? ' · ' + mmss((Date.now() - seit) / 1000) + (daten.job?.game === slug && daten.job.zuletzt ? ` (letztes Mal ${mmss(daten.job.zuletzt)})` : '') : '' }
  function zeichne() {
    titel.textContent = $('gameTitle').textContent = stand.title
    pitch.textContent = $('pitch').textContent = $('pitch').title = stand.pitch || ''
    const url = bildUrl(stand)
    for (const im of [bild, karte]) if ((im.getAttribute('src') || '') !== url) { if (url) im.src = url; else { im.removeAttribute('src'); im.hidden = true } }
    const [t, art, ab] = lage(), arbeitet = !!daten.job, aus = daten.bereit === false
    if (zText.textContent !== t) zText.textContent = t
    zeile.dataset.art = art; seit = ab ? +new Date(ab) || null : null; tick()
    // Ein fertiges Spiel startet auch, während Unity an etwas anderem arbeitet
    const meins = arbeitet && daten.job.game === slug
    play.textContent = stand.laeuft ? 'Läuft' : meins && daten.job.art !== 'pruefen' ? 'Wird gebaut …' : 'Spielen'
    play.disabled = wartet || stand.laeuft || (stand.gebaut ? meins : arbeitet || aus)
    neu.disabled = wartet || arbeitet || aus; editor.disabled = wartet || aus || daten.editorOffen === true
    editor.textContent = daten.editorOffen ? 'Unity ist offen' : 'In Unity öffnen'
    neu.hidden = !stand.gebaut && !stand.fehler; ende.hidden = !stand.laeuft; ende.disabled = wartet
    const dl = $('metrics'); dl.replaceChildren()
    for (const [k, v] of [['Läuft in', 'Unity (eigenes Fenster)'], ['Unity', aus ? 'nicht bereit' : 'bereit'], ['Editor', daten.editorOffen ? 'offen' : 'zu'], ['Spiel', stand.laeuft ? 'läuft' : !stand.gebaut ? 'nicht gebaut' : stand.veraltet ? 'gebaut, nicht der neueste Stand' : 'gebaut']]) {
      const row = h('div', 'mrow'); row.append(h('dt', null, k), h('dd', null, v)); dl.append(row)
    }
  }
  const reglerBild = s => JSON.stringify((s.regler || []))
  function uebernimm(d) {
    if (!Array.isArray(d?.spiele)) return
    daten = d
    const s = d.spiele.find(x => x.id === slug)
    if (!s) { meldung = 'Dieses Spiel gibt es nicht mehr. Wähle in der Bibliothek ein anderes.'; return zeichne() }
    // Neue oder geänderte Regler: Seite neu aufbauen, das laufende Spiel stört das nicht
    const andere = reglerBild(s) !== reglerBild(stand)
    stand = s; meldung = ''
    if (andere && !$('chat')?.classList.contains('busy')) { window.__hub.neuLaden?.(); return }
    zeichne()
  }
  window.__hub.neuLaden = () => {
    try { const t = $('chatIn')?.value; if (t) sessionStorage.setItem('spielwerk-draft', t); sessionStorage.setItem('sw-play', slug) } catch { }
    location.reload()
  }
  let nachholen = false
  addEventListener('spielwerk:server', e => {
    const ev = e.detail || {}
    if (ev.type === 'unity') { const vorher = reglerBild(stand); uebernimm(ev); nachholen ||= reglerBild(stand) !== vorher }
    // Nach einem neu gestarteten Dienst oder einer Pause der Verbindung den Stand frisch holen
    else if (ev.type === 'hello') unityApi('').then(uebernimm)
    else if (ev.type === 'busy' && !ev.v && nachholen) window.__hub.neuLaden()
  })
  // „Spielen“ unter einem fertigen Auftrag im Chat
  addEventListener('spielwerk:spielen', () => { if (!play.disabled) play.click(); else hud?.toast?.(zText.textContent, 1800) })
  setInterval(tick, 1000)
  zeichne()
  unityApi('').then(uebernimm)
  if (rows.some(r => !same(getPath(game, r.key), r.def))) sendeWerte()
  $('loading').classList.add('hidden')
  Object.assign(window.__hub, { ready: true, unity: () => ({ ...stand }), tune: () => tuneUI, gameDef: () => game, errors: () => [], laufzeit: () => 'unity' })
  return tuneUI
}
