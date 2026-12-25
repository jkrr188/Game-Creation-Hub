// Unity-Seite des Hub-Dienstes: Zustand für die Oberfläche (GET /api/unity), Bauen, Starten, Prüfen, Regler, neues Spiel.
import { existsSync, readFileSync, mkdirSync, statSync, copyFileSync, rmSync } from 'node:fs'
import { spawn } from 'node:child_process'
import { join, sep, resolve } from 'node:path'
import { liste, finde, neu, quellStand, programmAlt, zuerstSzene, PROJEKT } from './projekt.mjs'
import { auftrag, bereit, editorOffen, editorPfad, ergebnisText, starte, pruefe, atomar, grafikEnv, bauPhase, ersterStart, wirdGebaut } from './editor.mjs'
import { laufKopie, merkeLauf, laufende, kopieLebt, raeumeKopien, holeZurueck, nebenanGebaut, programmPfad, neuerAustausch, kannF8, willNeustart, schreibeStand, holeWuensche, werteWache, setzeWerte, weltWache } from './wunsch.mjs'

const mtime = f => { try { return statSync(f).mtimeMs } catch { return 0 } }
const WARTE_MS = 20000 // so lange darf ein Spiel laden, bis es sich meldet (da.json)
const TEXT = { bauen: 'Unity baut das Spiel', szene: 'Unity baut die Szene', pruefen: 'Das Spiel wird geprüft' }

// wunsch(id, {text, bild, stelle}) = F8 im laufenden Spiel · arbeit(id) → { text, auftrag, seit, wartend } solange Claude daran sitzt, sonst null
export function createUnity({ ROOT, STATE, send, melde, wunsch = () => { }, arbeit = () => null }) {
  const DIR = resolve(STATE, 'unity')
  const datei = (art, s, endung = '.json') => join(DIR, `${art}-${s.slug}${endung}`)
  mkdirSync(DIR, { recursive: true })
  const laufend = new Map() // slug → Kindprozess (c.spiel = Austausch mit dem Spiel, siehe takt)
  const kommtWieder = new Map() // slug → { weiter }: Spiel hat sich zum Neuladen beendet
  const fehler = new Map()  // slug → letzter Bau-/Start-Fehler
  let job = null            // { game, art, text, seit, ac }
  const gebautAm = s => { const p = programmPfad(s); return p ? JSON.parse(lies(datei('stand', s)) || 'null')?.zeit || mtime(p) || 1 : 0 }
  const lies = f => { try { return readFileSync(f, 'utf8') } catch { return '' } }
  raeumeKopien(ROOT)
  // Reste eines abgebrochenen Baus. Arbeitet ein Unity vom vorigen Dienst noch, erst danach
  function aufraeumen() { for (const s of liste(ROOT)) try { holeZurueck(s) } catch (e) { console.error('Alter Stand', e.message) } }
  if (!wirdGebaut(ROOT)) aufraeumen()
  else { const u = setInterval(() => { if (wirdGebaut(ROOT)) return; clearInterval(u); aufraeumen(); zeige() }, 2000); u.unref() }
  const bildVon = s => [datei('bild', s, '.jpg'), s.bildDatei].find(f => f && existsSync(f)) || null

  function stand() {
    const b = bereit(ROOT)
    return {
      ...b, editorOffen: b.bereit && !!editorOffen(ROOT), job: job && { game: job.game, art: job.art, text: job.text, seit: job.seit, zuletzt: job.zuletzt },
      spiele: liste(ROOT).map(s => {
        const am = gebautAm(s), bild = bildVon(s)
        return { id: s.id, slug: s.slug, title: s.title, pitch: s.pitch, genre: s.genre, tasten: s.tasten, regler: s.regler, bild: !!bild, bildStand: bild ? Math.round(mtime(bild)) : 0,
          gebaut: am > 0, veraltet: am > 0 && veraltet(s, am), laeuft: laeuft(s), f8: !!laufend.get(s.slug)?.spiel, fehler: fehler.get(s.slug) || null }
      }),
    }
  }
  // Veraltet: Quellen neuer als das Programm, eine Szene veraltet (Claude baut beim Ausprobieren nur eine von mehreren), oder neue Szenen stecken noch nicht im Programm
  const veraltet = (s, am = gebautAm(s), ohneWerte = false) => quellStand(ROOT, s, true, ohneWerte) > am || programmAlt(ROOT, s, am)
  const laeuft = s => laufend.has(s.slug) || kommtWieder.has(s.slug)
  const zeige = () => send({ type: 'unity', ...stand() })
  function beginne(s, art) {
    const ac = new AbortController(), j = job = { game: s.id, art, text: TEXT[art], seit: Date.now(), ac }
    let zu; j.zuEnde = new Promise(r => { zu = r })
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
    return { j, ende() { clearInterval(uhr); if (job === j) job = null; zu(); zeige() } }
  }
  const mitSignal = (ac, signal) => { if (signal?.aborted) ac.abort(); signal?.addEventListener('abort', () => ac.abort(), { once: true }) }

  // szene = Pfad der Szene, in der Joni gerade spielt: Sind mehrere veraltet, wird nur diese gebaut, damit er nicht auf die anderen wartet (rest: true → danach bauRest)
  // → { ok, err, abgebrochen, rest }. Ein laufendes Spiel läuft weiter und lädt danach neu (F8). Kann es das nicht, wird es vorher beendet.
  async function bauen(id, { signal, nurWennNoetig = false, szene = null, still = false } = {}) {
    const s = finde(ROOT, id); if (!s) return { ok: false, err: 'Dieses Unity-Spiel gibt es nicht.' }
    const c = laufend.get(s.slug)
    // live = das laufende Spiel hat schon alles (Werte, Licht und Dinge liest es selbst), es muss nicht neu laden
    const schonDrin = () => !!c?.spiel && laufend.get(s.slug) === c && kannF8(c.spiel.dir) && gebautAm(s) > 0 && gebautAm(s) <= c.spiel.am
    if (nurWennNoetig && gebautAm(s) && !veraltet(s)) return { ok: true, uebersprungen: true, live: schonDrin() }
    // Eben erst gestartet: Ob das Spiel neben sich bauen lässt, meldet es nach dem Laden
    while (c?.spiel && laufend.get(s.slug) === c && !kannF8(c.spiel.dir) && Date.now() - c.spiel.seit < WARTE_MS && !signal?.aborted) await new Promise(r => setTimeout(r, 200))
    const live = c?.spiel && kannF8(c.spiel.dir)
    // Nur Werte geändert: Die wirken im laufenden Spiel schon, gebaut wird beim nächsten Start
    if (schonDrin() && nurWennNoetig && !veraltet(s, gebautAm(s), true) && !c.spiel.neueRegler) return { ok: true, uebersprungen: true, live: true }
    if (!live) beende(s)
    const b = beginne(s, 'bauen'); mitSignal(b.j.ac, signal); b.j.still = still
    const nurSzene = live && szene ? zuerstSzene(ROOT, s, szene) : null
    try {
      const r = await auftrag(ROOT, { art: 'bauen', spiel: s, nurSzene }, { signal: b.j.ac.signal })
      if (r.ausgelassen) melde(id, r.ausgelassen)
      if (r.ok && existsSync(s.programm)) {
        // Beginn des Baus: was währenddessen geändert wurde, gilt als noch nicht gebaut
        atomar(datei('stand', s), { zeit: r.zeit, sekunden: r.sekunden }); fehler.delete(s.slug)
        return { ok: true, secs: r.sekunden, hinweis: r.meldung, rest: !!nurSzene }
      }
      const err = ergebnisText(r) || 'Unity hat kein Programm geschrieben.'
      if (!r.abgebrochen) fehler.set(s.slug, err.slice(0, 600))
      return { ok: false, err, abgebrochen: r.abgebrochen }
    } finally { b.ende() }
  }

  // Die übrigen Szenen nachholen, während Joni schon im neuen Stand spielt. Das Spiel lädt dafür nicht von selbst neu, es zeigt nur, dass es mehr gibt (rest in stand.json).
  async function bauRest(id, { signal } = {}) {
    const s = finde(ROOT, id); if (!s) return
    const da = () => { const z = laufend.get(s.slug)?.spiel; return z && z.am >= gebautAm(s) && kannF8(z.dir) }
    for (let i = 0; i < 240 && laeuft(s) && !da(); i++) { if (signal?.aborted) return; await new Promise(r => setTimeout(r, 500)) }
    if (signal?.aborted || job || (laeuft(s) && !da())) return
    const r = await bauen(id, { signal, nurWennNoetig: true, still: true }), c = laufend.get(s.slug)
    if (r.ok && !r.uebersprungen && c?.spiel) { c.spiel.restAm = gebautAm(s); merke(c) }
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

  function beende(s) { kommtWieder.delete(s.slug); const c = laufend.get(s.slug); if (!c) return false; c.beendet = true; laufend.delete(s.slug); try { process.kill(-c.pid, 'SIGTERM') } catch { } return true }
  // weiter = nach dem Neuladen an derselben Stelle weiterspielen
  function oeffne(s, { weiter = false, text = '' } = {}) {
    if (laufend.has(s.slug)) return
    kommtWieder.delete(s.slug)
    if (!existsSync(datei('werte', s))) atomar(datei('werte', s), { werte: [] })
    const am = gebautAm(s), kopie = laufKopie(ROOT, s); if (!kopie && !existsSync(s.programm)) { fehler.set(s.slug, 'Das Spiel ließ sich nicht starten.'); return zeige() }
    const dir = kopie && neuerAustausch(join(DIR, 'spiel-' + s.slug), { weiter })
    const args = kopie ? ['-hubWunsch', dir, ...(weiter ? ['-hubWeiter', join(dir, 'weiter.json')] : [])] : []
    const c = starte(kopie ? { ...s, programm: kopie.programm } : s, { log: join(DIR, `spiel-${s.slug}.log`), werte: datei('werte', s), args }), seit = Date.now()
    if (kopie) {
      c.spiel = { id: s.id, dir, kopie, am, seit, restAm: 0, wache: werteWache(s), welt: weltWache(s, kopie.ordner), text: text ? { lage: 'fertig', text, bis: Date.now() + 25000 } : null, geschrieben: 0, zuletzt: '' }
      merke(c); wecke()
    }
    laufend.set(s.slug, c); fehler.delete(s.slug)
    const zu = (code, sig) => ende(s, c, seit, code, sig)
    c.on('error', () => zu(-1)); c.on('close', zu)
    zeige()
  }
  const merke = c => { if (c.pid) merkeLauf(c.spiel.kopie, { pid: c.pid, id: c.spiel.id, dir: c.spiel.dir, am: c.spiel.am, restAm: c.spiel.restAm }) }
  // Das Spiel ist zu: aufräumen und, wenn es sich zum Neuladen beendet hat, im neuen Stand wieder öffnen
  function ende(s, c, seit, code, sig) {
    if (laufend.get(s.slug) === c) laufend.delete(s.slug)
    if (c.spiel) rmSync(c.spiel.kopie.ordner, { recursive: true, force: true })
    const n = c.spiel && !c.beendet && willNeustart(c.spiel.dir)
    if (n) { kommtWieder.set(s.slug, { id: s.id, weiter: n.weiter === true, text: c.spiel.antwort || '' }); return takt() }
    if (!c.beendet && (code || sig)) fehler.set(s.slug, code === -1 ? 'Das Spiel ließ sich nicht starten.' : `Das Spiel ist ${Date.now() - seit < 15000 ? 'gleich nach dem Start' : 'unerwartet'} abgestürzt (${sig || 'Code ' + code}).`)
    zeige()
  }
  // Der Dienst wurde neu gestartet, während gespielt wird: Spiele wieder übernehmen (nur eigene, erkennbar am Austauschordner)
  function uebernimm() {
    for (const l of laufende(ROOT)) {
      const s = finde(ROOT, l.id); if (!s || laufend.has(s.slug) || typeof l.dir !== 'string' || !l.dir.startsWith(DIR + sep) || !existsSync(l.dir)) continue
      laufend.set(s.slug, { pid: l.pid, uebernommen: true, spiel: { id: s.id, dir: l.dir, kopie: { ordner: l.ordner }, am: l.am || 0, seit: Date.now(), restAm: l.restAm || 0, wache: werteWache(s, l.ordner), welt: weltWache(s, l.ordner, false), text: null, geschrieben: 0, zuletzt: '' } })
      wecke()
    }
  }

  // ---------- Während gespielt wird: F8-Wünsche, Stand für die Anzeige im Spiel, Werte live, Neuladen ----------
  let uhr = null
  function wecke() { uhr ??= setInterval(() => { try { takt() } catch (e) { console.error('Spiel-Takt', e.message) } }, 400) }
  function takt() {
    for (const [slug, k] of [...kommtWieder]) {
      const s = finde(ROOT, k.id); if (!s) { kommtWieder.delete(slug); continue }
      if (job?.game === s.id) continue
      if (nebenanGebaut(s)) { if (!wirdGebaut(ROOT)) holeZurueck(s); continue } // hub.mjs baut noch, oder wurde dabei beendet
      if (!programmPfad(s)) { kommtWieder.delete(slug); zeige(); continue }
      oeffne(s, { weiter: k.weiter, text: 'Neuer Stand ist geladen' + (k.text ? ' · ' + k.text : '') })
    }
    for (const c of laufend.values()) if (c.spiel) begleite(c)
    if (!laufend.size && !kommtWieder.size) { clearInterval(uhr); uhr = null }
  }
  function begleite(c) {
    const z = c.spiel, s = finde(ROOT, z.id); if (!s) return
    const jetzt = Date.now()
    // Übernommen: Von diesem Programm kommt kein „close“
    if (c.uebernommen && !kopieLebt(z.kopie.ordner, c.pid)) return ende(s, c, z.seit, 0)
    if (willNeustart(z.dir)) { // Hängt es beim Beenden, hilft der Hub nach: Der Spielverlauf ist schon gesichert
      z.zuSeit ??= jetzt
      if (jetzt - z.zuSeit > 8000) try { process.kill(-c.pid, 'SIGKILL') } catch { }
      return
    }
    const w = z.wache.geaendert()
    if (w.length) {
      const da = new Set(s.regler.map(r => r.key)); z.neueRegler ||= w.some(x => !da.has(x.key))
      setzeWerte(join(z.kopie.ordner, 'werte.json'), w)
      // Ein früher verstellter Regler würde den neuen Wert sonst überdecken
      const f = datei('werte', s), alt = JSON.parse(lies(f) || '{}').werte || [], rest = alt.filter(x => !w.some(y => y.key === x.key))
      if (rest.length !== alt.length) atomar(f, { werte: rest })
    }
    z.welt.uebertrage()
    for (const x of holeWuensche(z.dir)) { z.text = null; wunsch(z.id, x) }
    const a = arbeit(z.id), baut = job?.game === z.id && job.art === 'bauen' && !job.still ? job : null
    if (z.text && jetzt > z.text.bis) z.text = null
    const st = a || baut ? { lage: 'arbeit', text: baut?.text || a.text, auftrag: a?.auftrag || '', seit: a?.seit || baut.seit, wartend: a?.wartend || 0 } : { lage: z.text?.lage || 'ruhe', text: z.text?.text || '' }
    st.neu = !a && !baut && !job && kannF8(z.dir) && !nebenanGebaut(s) && existsSync(s.programm) && gebautAm(s) > z.am
    st.rest = st.neu && gebautAm(s) === z.restAm // nur Szenen, in denen gerade nicht gespielt wird: kein Neuladen von selbst
    const t = JSON.stringify(st)
    if (t === z.zuletzt && jetzt - z.geschrieben < 1500) return
    z.zuletzt = t; z.geschrieben = jetzt; schreibeStand(z.dir, st)
  }
  // Ergebnis eines Auftrags für die Anzeige im Spiel: lage 'fertig' | 'fehler'
  function sage(id, lage, text) { for (const c of laufend.values()) if (c.spiel?.id === id) { c.spiel.antwort = lage === 'fertig' ? text : ''; c.spiel.text = { lage, text, bis: Date.now() + (lage === 'fehler' ? 25000 : 15000) } } }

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
      // Nur die übrigen Szenen werden noch nachgeholt: Joni will spielen, das geht vor. Danach startet das vorhandene Programm, der nächste Bau holt den Rest nach
      if (job?.game === s.id && job.still && !laeuft(s)) {
        const j = job; j.ac.abort(); await j.zuEnde
        if (!job && programmPfad(s)) { oeffne(s); return [200, { ok: true, gestartet: true }] }
      }
      if (job?.game === s.id) return [409, { error: 'Das Spiel wird gerade gebaut oder geprüft.' }]
      // Veraltet: erst neu bauen. Ging der letzte Bau schief oder kann gerade nicht gebaut werden, startet das vorhandene Programm.
      const am = gebautAm(s), frisch = am > 0 && !veraltet(s, am)
      if (am > 0 && (frisch || laufend.has(s.slug) || fehler.has(s.slug) || belegt || job || !bereit(ROOT).bereit)) { oeffne(s); return [200, { ok: true, gestartet: true }] }
    } else if (p !== '/api/unity/bauen') return [404, { error: 'Unbekannt' }]
    if (belegt || job) return [409, { error: belegt || 'Unity arbeitet noch.' }]
    const b = bereit(ROOT); if (!b.bereit) return [409, { error: b.grund }]
    bauImHintergrund(s.id, p === '/api/unity/start')
    return [202, { ok: true, baut: true }]
  }
  uebernimm()
  return { stand, zeige, bauen, bauRest, pruefen, route, finde: id => finde(ROOT, id), bild: id => { const s = finde(ROOT, id); return s && bildVon(s) }, sage, spielt: id => { const s = finde(ROOT, id); return !!s && laeuft(s) }, get gespielt() { return laufend.size + kommtWieder.size > 0 }, get job() { return job }, stoppe() { job?.ac.abort() } }
}
