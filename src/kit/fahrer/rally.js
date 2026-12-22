// Fahrer für die Rallye (runRally, src/kit/rally/): folgt der Mittellinie der Prüfung, Tempo nach der Krümmung voraus.
// Liest nur state().rally (x, z, h, v, s, lane, started) und strecke ({ stage, route }); kein three, kein DOM.
//
//   const fahrer = rallyFahrer(api, { gott: true })
//   api.setInput(fahrer.eingabe()); api.step(1 / 60)
//
// Lenken: Zielpunkt auf der Mittellinie 7 m + 0,55 s voraus (Pure Pursuit), Lenkwinkel durch den Einschlag, den
// dynamics.js bei diesem Tempo zulässt (lock). Tempo: Kurventempo √(µ·g/|k|) · 0,8 für jeden Meter der nächsten
// Bremsstrecke, mit 0,55 µ·g Verzögerung zurückgerechnet. Handbremse nie. Splits, Kontakte und Strafzeit sind egal.
// Hänger: unter 1 m/s für 4 s nach dem Start → flip (zurück auf die Strecke, +3 s), versetzt + 1. gott ändert nichts.
// Fertig, sobald g.ergebnis steht (Zieleinlauf = 'sieg').

const HAENGER_SEK = 4
const G = 9.81
const RADSTAND = 2.58
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))

/** rallyFahrer(api, { seed, gott }) → Fahrer { eingabe, fertig, befreie, versetzt, lage } */
export function rallyFahrer(api) {
  const g = api.g
  const { stage, route: r } = api.strecke || {}
  const inp = { throttle: 0, steer: 0, brake: false, fire: false, flip: false }
  let versetzt = 0, stehT = 0, flipOffen = false, lageText = 'noch kein Schritt'
  // Haftung wie dynamics.js (ohne Rand-Schotter), danach das Kurventempo je Meter der Prüfung vorausberechnet
  const mu = stage ? stage.grip * (0.55 + 0.09 * (r.grip ?? 5)) : 1
  const tempo = []
  if (stage) {
    const h = d => stage.at(clamp(d, 0, stage.points.length - 1.001)).h
    for (let d = 0; d <= stage.length + 2; d++) {
      const k = Math.abs(wrap(h(d + 3) - h(d - 3))) / 6
      tempo.push(Math.min(r.max, k < 1e-4 ? r.max : Math.sqrt((mu * G) / k) * 0.8))
    }
  }
  const tempoBei = s => tempo[clamp(Math.floor(s), 0, tempo.length - 1)]

  function befreie() {
    flipOffen = true
    versetzt++
    stehT = 0
    return true
  }

  function eingabe() {
    inp.flip = false
    if (!stage) return inp
    const p = api.state().rally
    if (flipOffen) { inp.flip = true; flipOffen = false }
    const v = Math.abs(p.v)
    // Lenken: Pure Pursuit auf die Mittellinie
    const voraus = 7 + v * 0.55
    const z = stage.at(Math.min(p.s + voraus, stage.points.length - 1.001))
    const fehler = wrap(Math.atan2(z.x - p.x, z.z - p.z) - p.h)
    const abstand = Math.max(4, Math.hypot(z.x - p.x, z.z - p.z))
    const winkel = Math.atan((2 * RADSTAND * Math.sin(fehler)) / abstand)
    const lock = Math.min(0.52, Math.atan((RADSTAND * mu * G * 1.1) / Math.max(v * v, 1)) + 0.12) * (r.steer ?? 1)
    inp.steer = clamp(winkel / lock, -1, 1)
    // Tempo: Kurven voraus mit Bremsweg
    const bremse = 0.55 * mu * G
    let erlaubt = r.max
    for (let d = 0; d < 120; d += 2) erlaubt = Math.min(erlaubt, Math.sqrt(tempoBei(p.s + d) ** 2 + 2 * bremse * d))
    // Weit neben der Mittellinie (Böschung): langsam zurück
    if (Math.abs(p.lane) > stage.width) erlaubt = Math.min(erlaubt, 12)
    inp.throttle = !p.started ? 1 : v > erlaubt + 1 ? -1 : v > erlaubt - 0.5 ? 0.15 : 1
    stehT = p.started && v < 1 && !g.over ? stehT + 1 / 60 : 0
    if (stehT > HAENGER_SEK) befreie()
    lageText = `${Math.floor(p.s)} / ${stage.length} m · ${Math.round(v * 3.6)} km/h · Spur ${p.lane.toFixed(1)} m · ${p.hits} Kontakte`
    return inp
  }

  function fertig() {
    if (g.ergebnis) return g.ergebnis.geschafft ? 'sieg' : 'gescheitert'
    return null
  }

  return {
    eingabe, fertig, befreie,
    get versetzt() { return versetzt },
    lage: () => (stage ? lageText : 'Prüfung unbekannt (api.strecke fehlt)'),
  }
}
