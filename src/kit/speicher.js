// Spielstand je Spiel: ein JSON-Objekt unter 'spielwerk-save:<slug>' mit dem Feld v (Version).
// Rein: kein three, kein DOM. Jeder Zugriff auf localStorage steckt in try/catch; fehlt der Speicher, wirft er
// oder ist der Inhalt kaputt, läuft alles im Arbeitsspeicher weiter (sauberer Neuanfang, keine Ausnahme).
// Die älteren Schlüssel spielwerk-rekord, -schrank und -tune bleiben unberührt; uebernehmeAlt() liest sie einmal herüber.
//
//   const sp = createSpeicher('haeuserkampf')
//   sp.set('ansicht.musik', 0.6); sp.get('ansicht.musik', 1)
//   const f = createFortschritt(sp, kampagne)
//   f.melde('m1', { sterne: 2, zeit: 201, punkte: 1900 })  →  { sterne: 2, rekord: false, neu: ['waffe:mp'] }
//
//   Ohne Kampagne (Rennen, Hüpfspiel): createFortschritt(sp, null).rekord('strecke:wald', 83.4, { besser: 'kleiner' })
//   sp.uebernehmeAlt([{ schluessel: 'rallye-best', nach: 'rekorde.strecke:wald', lese: Number }])   (einmalig)

const VERBOTEN = new Set(['__proto__', 'constructor', 'prototype'])
const istObjekt = v => !!v && typeof v === 'object' && !Array.isArray(v)
const kopie = v => (v && typeof v === 'object' ? JSON.parse(JSON.stringify(v)) : v)
const teile = pfad => (Array.isArray(pfad) ? pfad.map(String) : String(pfad ?? '').split('.')).filter(Boolean)

/** createSpeicher(slug, { version }) → { get(pfad, ersatz), set(pfad, wert), alles(), reset(), uebernehmeAlt(liste) }.
 *  pfad: 'a.b.c' oder ['a', 'b', 'c']. get liefert Kopien, set(pfad, undefined) löscht den Eintrag.
 *  set und reset melden true, wenn der Stand wirklich im Browser liegt (false = nur Arbeitsspeicher). */
export function createSpeicher(slug, { version = 1 } = {}) {
  const key = 'spielwerk-save:' + slug
  let daten = { v: version }, roh = null, nurRam = false

  // Liest nur neu ein, wenn sich der gespeicherte Text geändert hat (zweite Instanz, anderes Fenster).
  function lies() {
    if (nurRam) return
    let text
    try { text = localStorage.getItem(key) } catch { nurRam = true; return }
    if (text === roh) return
    roh = text
    let neu = null
    try { neu = JSON.parse(text) } catch { /* kaputter Inhalt: Neuanfang */ }
    daten = istObjekt(neu) && neu.v === version ? neu : { v: version }
  }
  // Nach einem gescheiterten Schreiben gilt der Arbeitsspeicher, sonst käme beim nächsten Lesen der alte Stand zurück.
  function schreibe() {
    try { const text = JSON.stringify(daten); localStorage.setItem(key, text); roh = text; nurRam = false; return true }
    catch { nurRam = true; return false }
  }

  function get(pfad, ersatz) {
    lies()
    let o = daten
    for (const k of teile(pfad)) {
      if (!istObjekt(o) || VERBOTEN.has(k) || !Object.hasOwn(o, k)) return ersatz
      o = o[k]
    }
    return o === undefined || o === null ? ersatz : kopie(o)
  }
  function set(pfad, wert) {
    const ks = teile(pfad)
    if (!ks.length || ks.some(k => VERBOTEN.has(k)) || (ks.length === 1 && ks[0] === 'v')) return false
    lies()
    let o = daten
    for (const k of ks.slice(0, -1)) {
      if (!istObjekt(o[k]) || !Object.hasOwn(o, k)) o[k] = {}
      o = o[k]
    }
    const letzter = ks[ks.length - 1]
    if (wert === undefined) delete o[letzter]; else o[letzter] = kopie(wert)
    return schreibe()
  }
  /** uebernehmeAlt([{ schluessel, nach, lese }]) – holt Werte aus alten localStorage-Schlüsseln in den Spielstand.
   *  Jeder Schlüssel wird genau einmal gelesen (danach steht migriert[schluessel] im Stand), auch wenn er fehlt oder
   *  lese() wirft. lese(text) → Wert; undefined = nichts übernehmen. Ein Wert, der unter nach schon steht, bleibt.
   *  Der alte Schlüssel bleibt stehen. Ist localStorage gar nicht lesbar, wird nichts markiert (später neu versuchen).
   *  Liefert die Pfade, unter die wirklich etwas geschrieben wurde. */
  function uebernehmeAlt(liste = []) {
    const neu = []
    for (const e of Array.isArray(liste) ? liste : []) {
      const alt = e?.schluessel, nach = e?.nach
      if (typeof alt !== 'string' || !alt || !teile(nach).length) continue
      if (get(['migriert', alt], false)) continue
      let text
      try { text = localStorage.getItem(alt) } catch { continue }
      if (text !== null && text !== undefined) {
        let wert
        try { wert = typeof e.lese === 'function' ? e.lese(text) : text } catch { wert = undefined }
        if (wert !== undefined && wert !== null && !(typeof wert === 'number' && !Number.isFinite(wert)) && get(nach) === undefined) {
          set(nach, wert); neu.push(Array.isArray(nach) ? nach.join('.') : String(nach))
        }
      }
      set(['migriert', alt], true)
    }
    return neu
  }
  return {
    get, set, uebernehmeAlt,
    alles() { lies(); return kopie(daten) },
    reset() { daten = { v: version }; return schreibe() },
  }
}

/** createFortschritt(speicher, kampagne | null) – Missionen, Sterne und Freischaltungen einer Kampagne.
 *  Ohne Kampagne (null) bleiben nur Bestwerte über rekord()/bestwert(); offen() und frei() sind dann false.
 *  Mission 1 ist immer offen (ebenso jede mit frei: true), jede weitere, sobald die Vorgängerin geschafft ist.
 *  Freigeschaltet ist, was kampagne.startFrei nennt, was geschaffte Missionen über schaltetFrei bringen und
 *  was kampagne.sterneFrei ab der erreichten Sternezahl freigibt – immer aus dem Stand berechnet, nie eigens gespeichert.
 *  melde(id, { sterne, zeit, punkte, geschafft = true }) → { sterne (Bestwert), rekord, neu: [key] }. */
export function createFortschritt(speicher, kampagne) {
  const missionen = kampagne?.missionen || []
  const idx = id => missionen.findIndex(m => m.id === id)
  const LEER = { geschafft: false, sterne: 0, bestZeit: null, bestPunkte: 0 }
  const zahl = (v, ersatz) => (Number.isFinite(v) ? v : ersatz)

  function ausStand(stand, id) {
    const e = istObjekt(stand) && Object.hasOwn(stand, id) && istObjekt(stand[id]) ? stand[id] : null
    if (!e || !e.geschafft) return { ...LEER }
    return {
      geschafft: true,
      sterne: Math.min(3, Math.max(1, Math.round(zahl(e.sterne, 1)))),
      bestZeit: Number.isFinite(e.bestZeit) && e.bestZeit > 0 ? e.bestZeit : null,
      bestPunkte: Math.max(0, zahl(e.bestPunkte, 0)),
    }
  }
  const objekt = pfad => { const o = speicher.get(pfad, {}); return istObjekt(o) ? o : {} }
  const stand = () => objekt('missionen')
  const sterneIn = st => missionen.reduce((n, m) => n + ausStand(st, m.id).sterne, 0)
  function freiIn(st) {
    const keys = new Set(kampagne?.startFrei || [])
    for (const m of missionen) if (ausStand(st, m.id).geschafft) for (const k of m.schaltetFrei || []) keys.add(k)
    const sterne = sterneIn(st)
    for (const s of kampagne?.sterneFrei || []) if (sterne >= s.ab) for (const k of s.keys || []) keys.add(k)
    return keys
  }
  function offenIn(st, id) {
    const i = idx(id)
    return i === 0 || (i > 0 && (missionen[i].frei === true || ausStand(st, missionen[i - 1].id).geschafft))
  }

  return {
    mission: id => ausStand(stand(), id),
    offen: id => offenIn(stand(), id),
    melde(id, ergebnis = {}) {
      const st = stand(), alt = ausStand(st, id)
      if (idx(id) < 0 || ergebnis.geschafft === false) return { sterne: alt.sterne, rekord: false, neu: [] }
      const vorher = freiIn(st)
      const sterne = Math.min(3, Math.max(1, Math.round(zahl(ergebnis.sterne, 1))))
      const zeit = Number.isFinite(ergebnis.zeit) && ergebnis.zeit > 0 ? ergebnis.zeit : null
      const punkte = Math.max(0, zahl(ergebnis.punkte, 0))
      const schneller = zeit !== null && (alt.bestZeit === null || zeit < alt.bestZeit)
      const neuStand = {
        geschafft: true,
        sterne: Math.max(alt.sterne, sterne),
        bestZeit: schneller ? zeit : alt.bestZeit,
        bestPunkte: Math.max(alt.bestPunkte, punkte),
      }
      speicher.set(['missionen', id], neuStand)
      st[id] = neuStand
      return {
        sterne: neuStand.sterne,
        // Rekord heißt: eine frühere Leistung überboten, nicht der erste Abschluss
        rekord: alt.geschafft && (punkte > alt.bestPunkte || (schneller && alt.bestZeit !== null)),
        neu: [...freiIn(st)].filter(k => !vorher.has(k)),
      }
    },
    frei: key => freiIn(stand()).has(key),
    freiListe: () => [...freiIn(stand())],
    sterneGesamt: () => sterneIn(stand()),
    // Zuletzt gewählte Mission und Stufe; ohne gültige Merkung die erste offene, noch nicht geschaffte Mission
    letzte() {
      const st = stand(), l = objekt('letzte')
      const offene = missionen.filter(m => offenIn(st, m.id))
      const vorschlag = offene.find(m => !ausStand(st, m.id).geschafft) || offene[offene.length - 1]
      return {
        mission: typeof l.mission === 'string' && offenIn(st, l.mission) ? l.mission : vorschlag?.id ?? null,
        stufe: typeof l.stufe === 'string' && l.stufe ? l.stufe : 'normal',
      }
    },
    merke({ mission, stufe } = {}) {
      const l = objekt('letzte')
      if (typeof mission === 'string' && idx(mission) >= 0) l.mission = mission
      if (typeof stufe === 'string' && stufe) l.stufe = stufe
      speicher.set('letzte', l)
    },
    /** rekord(key, wert, { besser: 'kleiner' | 'groesser' }) → { neu, alt } – Bestwert unter rekorde[key] (Zeit: kleiner,
     *  Punkte/Weite: groesser, Standard). Nur ein endlicher Wert zählt; neu ist auch der erste Wert. alt = Bestwert vorher. */
    rekord(key, wert, { besser = 'groesser' } = {}) {
      if (typeof key !== 'string' || !key) return { neu: false, alt: null }
      const altWert = speicher.get(['rekorde', key], null), alt = Number.isFinite(altWert) ? altWert : null
      if (!Number.isFinite(wert)) return { neu: false, alt }
      const neu = alt === null || (besser === 'kleiner' ? wert < alt : wert > alt)
      if (neu) speicher.set(['rekorde', key], wert)
      return { neu, alt }
    },
    /** bestwert(key) → Zahl oder null */
    bestwert(key) { const w = typeof key === 'string' && key ? speicher.get(['rekorde', key], null) : null; return Number.isFinite(w) ? w : null },
    // Löscht nur den Kampagnen-Stand; andere Einträge desselben Spiels (Einstellungen, Bestwerte) bleiben.
    reset() { speicher.set('missionen', undefined); speicher.set('letzte', undefined) },
  }
}
