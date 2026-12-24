// Unity-Seite des Hub-Dienstes: Zustand für die Oberfläche (GET /api/unity), Bauen, Starten, Prüfen, Regler, neues Spiel.
import { existsSync, readFileSync, writeFileSync, mkdirSync, statSync, copyFileSync } from 'node:fs'
import { spawn } from 'node:child_process'
import { join } from 'node:path'
import { liste, finde, neu, quellStand, PROJEKT } from './projekt.mjs'
import { auftrag, bereit, editorOffen, editorPfad, ergebnisText, starte, pruefe, atomar, grafikEnv, bauPhase, ersterStart } from './editor.mjs'

const mtime = f => { try { return statSync(f).mtimeMs } catch { return 0 } }
const TEXT = { bauen: 'Unity baut das Spiel', szene: 'Unity baut die Szene', pruefen: 'Das Spiel wird geprüft' }

export function createUnity({ ROOT, STATE, send, melde }) {
  const DIR = join(STATE, 'unity')
  const datei = (art, s, endung = '.json') => join(DIR, `${art}-${s.slug}${endung}`)
  mkdirSync(DIR, { recursive: true })
  const laufend = new Map() // slug → Kindprozess
  const fehler = new Map()  // slug → letzter Bau-/Start-Fehler
  let job = null            // { game, art, text, seit, ac }
  const gebautAm = s => (existsSync(s.programm) ? JSON.parse(lies(datei('stand', s)) || 'null')?.zeit || mtime(s.programm) : 0)
  const lies = f => { try { return readFileSync(f, 'utf8') } catch { return '' } }
  const bildVon = s => [datei('bild', s, '.jpg'), s.bildDatei].find(f => f && existsSync(f)) || null

  function stand() {
    const b = bereit(ROOT)
    return {
      ...b, editorOffen: b.bereit && !!editorOffen(ROOT), job: job && { game: job.game, art: job.art, text: job.text, seit: job.seit, zuletzt: job.zuletzt },
      spiele: liste(ROOT).map(s => {
        const am = gebautAm(s), bild = bildVon(s)
        return { id: s.id, slug: s.slug, title: s.title, pitch: s.pitch, genre: s.genre, tasten: s.tasten, regler: s.regler, bild: !!bild, bildStand: bild ? Math.round(mtime(bild)) : 0,
          gebaut: am > 0, veraltet: am > 0 && quellStand(ROOT, s) > am, laeuft: laufend.has(s.slug), fehler: fehler.get(s.slug) || null }
      }),
    }
  }
  const zeige = () => send({ type: 'unity', ...stand() })
  function beginne(s, art) {
    const ac = new AbortController(), j = job = { game: s.id, art, text: TEXT[art], seit: Date.now(), ac }
    // Beim Bauen zeigen, woran Unity arbeitet, und wie lange es beim letzten Mal dauerte
    let uhr
    if (art === 'bauen') {
      const erst = ersterStart(ROOT)
      try { j.zuletzt = JSON.parse(lies(datei('stand', s)) || 'null')?.sekunden || 0 } catch { j.zuletzt = 0 }
      if (erst) j.text = 'Erster Bau: Unity richtet das Projekt ein, das dauert länger'
      uhr = setInterval(() => {
        const p = editorOffen(ROOT) ? null : bauPhase(ROOT); if (!p) return
        const t = `${erst ? 'Erster Bau, dauert länger' : TEXT[art]}: ${p.text}${p.still >= 180 ? ` (seit ${Math.floor(p.still / 60)} min keine neue Meldung von Unity)` : ''}`
        if (t !== j.text) { j.text = t; zeige() }
      }, 2000)
      uhr.unref()
    }
    zeige()
    return { j, ende() { clearInterval(uhr); if (job === j) job = null; zeige() } }
  }
  const mitSignal = (ac, signal) => { if (signal?.aborted) ac.abort(); signal?.addEventListener('abort', () => ac.abort(), { once: true }) }

  // → { ok, err, abgebrochen }. Das laufende Spiel wird vorher beendet: ein offenes Programm lässt sich nicht überschreiben.
  async function bauen(id, { signal, nurWennNoetig = false } = {}) {
    const s = finde(ROOT, id); if (!s) return { ok: false, err: 'Dieses Unity-Spiel gibt es nicht.' }
    const quelle = quellStand(ROOT, s)
    if (nurWennNoetig && gebautAm(s) >= quelle && gebautAm(s)) return { ok: true, uebersprungen: true }
    beende(s)
    const b = beginne(s, 'bauen'); mitSignal(b.j.ac, signal)
    const zeit = Date.now()
    try {
      const r = await auftrag(ROOT, { art: 'bauen', spiel: s }, { signal: b.j.ac.signal })
      if (r.ok && existsSync(s.programm)) {
        // Zeitpunkt vor dem Bau: was währenddessen geändert wurde, gilt als noch nicht gebaut
        atomar(datei('stand', s), { zeit, sekunden: r.sekunden }); fehler.delete(s.slug)
        return { ok: true, secs: r.sekunden, hinweis: r.meldung }
      }
      const err = ergebnisText(r) || 'Unity hat kein Programm geschrieben.'
      if (!r.abgebrochen) fehler.set(s.slug, err.slice(0, 600))
      return { ok: false, err, abgebrochen: r.abgebrochen }
    } finally { b.ende() }
  }

  async function pruefen(id, { out, signal, tiefe = 'kurz' } = {}) {
    const s = finde(ROOT, id); if (!s) return { version: 1, verfuegbar: false, grund: 'Dieses Unity-Spiel gibt es nicht.', slug: id, tiefe }
    if (!existsSync(s.programm)) return { version: 1, verfuegbar: false, grund: 'Das Spiel ist noch nicht gebaut.', slug: id, tiefe }
    beende(s)
    const b = beginne(s, 'pruefen'); mitSignal(b.j.ac, signal)
    try {
      const r = await pruefe(s, { out, signal: b.j.ac.signal, tiefe, dauer: tiefe === 'voll' ? 25 : 12 })
      const bild = r.bilder.find(x => x.name === 'spiel')
      if (bild) try { copyFileSync(join(out, bild.datei), datei('bild', s, '.jpg')) } catch { }
      return r
    } catch (e) { return { version: 1, verfuegbar: false, grund: 'Die Prüfung ging nicht: ' + e.message, slug: id, tiefe } }
    finally { b.ende() }
  }

  const WERT = v => typeof v === 'number' ? Number.isFinite(v) : typeof v === 'boolean' || (typeof v === 'string' && v.length <= 200)
  function werte(id, w) {
    const s = finde(ROOT, id); if (!s) throw Error('Unbekanntes Spiel')
    if (!w || typeof w !== 'object' || Array.isArray(w)) throw Error('Werte fehlen')
    const l = s.regler.filter(r => Object.hasOwn(w, r.key) && typeof w[r.key] === typeof r.wert && WERT(w[r.key])).map(r => ({ key: r.key, wert: w[r.key] }))
    atomar(datei('werte', s), { werte: l })
  }

  function beende(s) { const c = laufend.get(s.slug); if (!c) return false; c.beendet = true; laufend.delete(s.slug); try { process.kill(-c.pid, 'SIGTERM') } catch { } return true }
  function oeffne(s) {
    if (laufend.has(s.slug)) return
    if (!existsSync(datei('werte', s))) atomar(datei('werte', s), { werte: [] })
    const c = starte(s, { log: join(DIR, `spiel-${s.slug}.log`), werte: datei('werte', s) }), seit = Date.now()
    laufend.set(s.slug, c); fehler.delete(s.slug)
    const zu = (code, sig) => {
      if (laufend.get(s.slug) === c) laufend.delete(s.slug)
      if (!c.beendet && (code || sig)) fehler.set(s.slug, code === -1 ? 'Das Spiel ließ sich nicht starten.' : `Das Spiel ist ${Date.now() - seit < 15000 ? 'gleich nach dem Start' : 'unerwartet'} abgestürzt (${sig || 'Code ' + code}).`)
      zeige()
    }
    c.on('error', () => zu(-1)); c.on('close', zu)
    zeige()
  }

  // Bau im Hintergrund (Knopf in der Oberfläche), danach auf Wunsch gleich starten
  function bauImHintergrund(id, dannStarten) {
    bauen(id).then(r => {
      const s = finde(ROOT, id)
      if (r.ok && dannStarten && s) oeffne(s)
      else if (!r.ok && !r.abgebrochen) melde(id, 'Unity-Bau ging nicht: ' + r.err)
    }).catch(e => { console.error('Unity', e); melde(id, 'Unity-Bau ging nicht: ' + e.message) })
  }

  // API: → [status, antwort]. belegt = Grund, warum gerade nicht gebaut werden darf (Claude arbeitet, speichert …)
  async function route(p, data, belegt) {
    if (p === '/api/unity/neu') {
      if (belegt || job) return [409, { error: belegt || 'Unity arbeitet noch.' }]
      const b = bereit(ROOT); if (!b.bereit) return [409, { error: b.grund }]
      const n = neu(ROOT, data)
      if (data.develop !== true) bauImHintergrund(n.id, false)
      zeige()
      return [200, { slug: n.id }]
    }
    const s = finde(ROOT, data.game)
    if (p === '/api/unity/editor') {
      const b = bereit(ROOT); if (!b.bereit) return [409, { error: b.grund }]
      if (editorOffen(ROOT)) return [200, { ok: true, offen: true }]
      if (job || belegt) return [409, { error: job ? 'Unity arbeitet gerade ohne Fenster. Gleich noch einmal versuchen.' : belegt }]
      const c = spawn(editorPfad(ROOT), ['-projectPath', join(ROOT, PROJEKT), '-force-vulkan'], { env: grafikEnv(), stdio: 'ignore', detached: true })
      c.on('error', e => console.error('Unity-Editor', e.message)); c.unref()
      return [200, { ok: true }]
    }
    if (!s) return [400, { error: 'Unbekanntes Spiel' }]
    if (p === '/api/unity/werte') { werte(s.id, data.werte); return [200, { ok: true }] }
    if (p === '/api/unity/stop') { beende(s); if (job?.game === s.id && !belegt) job.ac.abort(); zeige(); return [200, { ok: true }] }
    if (p === '/api/unity/start') {
      if (job?.game === s.id) return [409, { error: 'Das Spiel wird gerade gebaut oder geprüft.' }]
      // Veraltet: erst neu bauen. Ging der letzte Bau schief oder kann gerade nicht gebaut werden, startet das vorhandene Programm.
      const am = gebautAm(s), frisch = am > 0 && quellStand(ROOT, s) <= am
      if (existsSync(s.programm) && (frisch || laufend.has(s.slug) || fehler.has(s.slug) || belegt || job || !bereit(ROOT).bereit)) { oeffne(s); return [200, { ok: true, gestartet: true }] }
    } else if (p !== '/api/unity/bauen') return [404, { error: 'Unbekannt' }]
    if (belegt || job) return [409, { error: belegt || 'Unity arbeitet noch.' }]
    const b = bereit(ROOT); if (!b.bereit) return [409, { error: b.grund }]
    bauImHintergrund(s.id, p === '/api/unity/start')
    return [202, { ok: true, baut: true }]
  }
  return { stand, zeige, bauen, pruefen, route, finde: id => finde(ROOT, id), bild: id => { const s = finde(ROOT, id); return s && bildVon(s) }, get job() { return job }, stoppe() { job?.ac.abort() } }
}
