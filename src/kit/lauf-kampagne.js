// Kampagne für Rennen und Hüpfspiel: verbindet eine Mission aus mission.js mit Trail, Rallye, Motocross oder Hüpf.
// Zu Fuß hat dafür foot/einsatz.js (Hook im Spiel); diese Laufzeiten haben keinen, darum bindet der Hub (src/hub/main.js)
// nach jedem Bau des Spiels:
//
//   const lauf = bindeLauf({ api, kampagne, wahl: spec.einsatz, art: __hub.laufzeit(), fortschritt, shell, hud })
//   hud.gameOver(…, { ergebnis })  →  lauf.ende(ergebnis) liefert die Wertung für den Abschluss-Schirm
//
// Die Laufzeit merkt nichts davon. Die Uhr der Mission ist die Uhr der Laufzeit (Rallye mit Strafsekunden), die Sterne
// des Hüpfspiels zählen als sammle('stern'). Ziele, die passen:
//   { id: 'ziel', typ: 'erreichen', ort: 'ziel', parallel: true, text }   Pflicht; erfüllt beim Zieleinlauf (g.ergebnis.geschafft)
//   { id: 'schnell', typ: 'zeit', sek, dann: 'erreichen', optional: true, parallel: true, text: 'Unter {zeit} ins Ziel' }
//                                                                 {zeit} wird zur Sollzeit der Stufe (leicht länger, schwer kürzer)
//   { id: 'sterne', typ: 'sammeln', tag: 'stern', anzahl, optional: true, parallel: true, text }   (nur Hüpf)
//   { id: 'perfekt', typ: 'sammeln', tag: 'perfekt', anzahl, … }                                            (nur Motocross)
// Alle Ziele mit parallel: true, sonst wird das Nebenziel erst nach dem Zieleinlauf aktiv (und gleich verpasst).
// Wertung: mission.wertung(stats, faktor) mit stats = Werte der Laufzeit (messe) + { geschafft, optional, ziele }.
// Alte Bestzeiten: hat die Mission noch keinen Abschluss, aber die Laufzeit kennt für diese Strecke eine Bestzeit
// (aus dem Spielstand oder einem alten Schlüssel übernommen), gilt sie als geschafft (1 Stern) mit dieser Bestzeit.
import { createMission, werte, GRUND_TEXT } from './mission.js'

// Stufe: Sollzeit der Zeit-Ziele und Punkte-Faktor
export const STUFEN = {
  leicht: { zeit: 1.2, punkte: 0.8 },
  normal: { zeit: 1, punkte: 1 },
  schwer: { zeit: 0.88, punkte: 1.3 },
}
const mss = sek => { const s = Math.max(0, Math.round(sek)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }
const zahl = v => (Number.isFinite(v) ? v : 0)

/** messe(api, art) → Zahlen der Laufzeit: { zeit, … }. Rallye: fahrzeit, strafe, kontakte, schaden (zeit mit Strafe);
 *  Trail: punkte, weg; Hüpf: sterne, sterneGesamt, muenzen, stuerze, punkte; Motocross: platz, gesamt, runde, runden,
 *  punkte, perfekt (Landungen), flowMax 0..1, geist (Sekunden zum Geist, − = schneller, null = keiner), knapp (Lawine, m). */
export function messe(api, art) {
  const g = api?.g || {}
  if (art === 'huepf') return { zeit: zahl(g.time), sterne: zahl(g.stars), sterneGesamt: zahl(g.starsTotal), muenzen: zahl(g.coins), stuerze: zahl(g.deaths), punkte: zahl(g.score) }
  if (art === 'moto') {
    const r = g.race || {}
    return { zeit: zahl(r.time), platz: zahl(r.place) || 1, gesamt: zahl(r.total) || 1, runde: zahl(r.lap) || 1, runden: zahl(r.laps), punkte: zahl(g.score), perfekt: zahl(g.perfekt), flowMax: zahl(g.flowMax), geist: Number.isFinite(r.geist) ? r.geist : null, knapp: zahl(r.knapp) }
  }
  const st = api?.state?.() || {}
  if (art === 'rally') { const p = st.rally || {}; return { zeit: zahl(p.time) + zahl(p.penalty), fahrzeit: zahl(p.time), strafe: zahl(p.penalty), kontakte: zahl(p.hits), schaden: zahl(p.damage) } }
  if (art === 'trail') { const p = st.ride || {}; return { zeit: zahl(p.time), punkte: Math.floor(zahl(p.points)), weg: zahl(p.s) } }
  return { zeit: zahl(g.time), punkte: zahl(g.score) }
}

/** fuerStufe(def, stufe) → Mission mit Zeit-Zielen der Stufe ({zeit} im Text = neue Sollzeit) */
export function fuerStufe(def, stufe) {
  const f = (STUFEN[stufe] || STUFEN.normal).zeit
  return {
    ...def,
    ziele: def.ziele.map(z => {
      if (z.typ !== 'zeit') return z
      const sek = Math.round(z.sek * f)
      return { ...z, sek, text: z.text.replace('{zeit}', mss(sek)) }
    }),
  }
}

/** bindeLauf({ api, kampagne, wahl: { id, stufe }, art, fortschritt, shell, hud }) → { mission, def, stufe, ende(e), dispose() } | null */
export function bindeLauf({ api, kampagne, wahl, art, fortschritt, shell = null, hud = null }) {
  const roh = kampagne?.missionen?.find(m => m.id === wahl?.id)
  if (!api || !roh) return null
  const stufe = STUFEN[wahl.stufe] ? wahl.stufe : 'normal', faktor = STUFEN[stufe]
  const def = fuerStufe(roh, stufe)
  let weg = false, ergebnis = null, uhr = 0, sterne = 0, perfekt = 0
  const mission = createMission(def, {
    spieler: () => null, ort: () => null,
    melde(name, d) {
      if (weg || name !== 'fertig' || !d.ziel.optional) return
      if (d.status === 'geschafft') { hud?.toast?.('Geschafft: ' + d.ziel.text, 1600); shell?.musik?.akzent?.('ziel') }
      else if (!api.g?.over) hud?.toast?.('Verpasst: ' + d.ziel.text, 1600)
    },
  })
  mission.start()
  // Pause-Schirm zeigt die Ziele (wie im Einsatz zu Fuß)
  if (api.g) api.g.einsatz = { mission, def }

  // Alte Bestzeit dieser Strecke → Mission geschafft (ohne eigenen Abschluss), damit das Menü sie zeigt
  if (fortschritt && !shell?.probe && !fortschritt.mission(def.id).geschafft) {
    let best = null
    try { best = api.bestzeit?.() ?? null } catch (e) { console.error(e) }
    if (Number.isFinite(best) && best > 0) fortschritt.melde(def.id, { sterne: 1, zeit: best, punkte: 0 })
  }

  // Mit jedem Schritt der Laufzeit: Uhr und Sterne nachziehen (stehen in der Pause und nach dem Ende von selbst)
  const schritt = api.step
  const nachziehen = () => {
    if (weg || ergebnis) return
    const m = messe(api, art)
    if (art === 'huepf' && m.sterne > sterne) { mission.sammle('stern', m.sterne - sterne); sterne = m.sterne }
    if (art === 'moto' && m.perfekt > perfekt) { mission.sammle('perfekt', m.perfekt - perfekt); perfekt = m.perfekt }
    const dt = m.zeit - uhr
    if (dt > 0) { uhr = m.zeit; mission.tick(dt) }
  }
  api.step = function (dt) { const r = schritt.call(this, dt); nachziehen(); return r }
  nachziehen() // nach Neuladen mitten in der Fahrt: die Uhr steht schon

  /** ende(e) – e = g.ergebnis der Laufzeit ({ geschafft, grund, werte }). Wertet einmal, meldet den Fortschritt
   *  (nicht im Probespiel) und liefert die Wertung für den Abschluss-Schirm (wie foot/einsatz.js). */
  function ende(e) {
    if (ergebnis) return ergebnis
    nachziehen()
    const m = messe(api, art), geschafft = !!e?.geschafft
    if (geschafft) {
      // Nebenziele vor dem Pflicht-Ziel abschließen: das Pflicht-Ziel beendet die Mission
      mission.tick(1e-6)
      for (const z of mission.ziele()) if (z.status === 'aktiv' && z.optional && z.typ === 'zeit') mission.erfuelle(z.id)
      for (const z of mission.ziele()) if (z.status === 'aktiv' && !z.optional && (z.typ === 'erreichen' || z.typ === 'zeit')) mission.erfuelle(z.id)
      if (mission.status === 'laeuft') mission.scheitere('Nicht alle Ziele erfüllt')
    } else mission.scheitere(e?.grund || 'abbruch')
    const ok = mission.status === 'geschafft'
    const ziele = mission.ziele().map(z => ({ id: z.id, status: z.status }))
    const optional = ziele.filter((z, i) => def.ziele[i].optional && z.status === 'geschafft').length
    const w = werte({ ...m, geschafft: ok, optional, ziele }, def, faktor.punkte)
    ergebnis = { ...w, mission: def.id, stufe, grund: ok ? null : mission.grund || 'abbruch', text: ok ? `Zeit ${mss(w.zeit)} · ${w.punkte.toLocaleString('de-DE')} Punkte` : GRUND_TEXT[mission.grund] || String(mission.grund || ''), neu: [], rekord: false, checkpoint: null }
    if (ok && fortschritt && !shell?.probe) { const r = fortschritt.melde(def.id, ergebnis); ergebnis.neu = r.neu; ergebnis.rekord = r.rekord }
    return ergebnis
  }
  function dispose() {
    if (weg) return
    weg = true
    if (api.step !== schritt) api.step = schritt
  }
  return { mission, def, stufe, ende, dispose, ergebnis: () => ergebnis }
}
