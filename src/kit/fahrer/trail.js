// Fahrer für Downhill (runTrail, src/kit/trail.js): hält die Spur, fährt durch die Tore, bremst vor engen Kurven.
// Liest nur state().ride (s, lane, side, v, air, gate) und strecke ({ route, kurs }); kein three, kein DOM.
//
//   const fahrer = trailFahrer(api, { gott: true })
//   api.setInput(fahrer.eingabe()); api.step(1 / 60)
//
// Physik (src/kit/trail-math.js drive): steer setzt das Soll der Seitengeschwindigkeit side (± min(v · 0,56, 7 Rad / 13 Auto)),
// die Kurve drückt side mit krümmung · v² · 0,65 nach außen. Der Fahrer rechnet das voraus (Vorsteuerung) und regelt die
// Spur dazu: Ziel-Spur 0, ab 30 m vor einem Tor dessen Mitte. Zu schnell für die Kurven der nächsten 45 m → Gas weg/bremsen.
// fire/brake drückt er nie (Rad: das wäre ein Sprung). Fertig, sobald g.ergebnis steht (Ziel = 'sieg').
// gott ändert nichts: Downhill hat keinen Sturz. Steht das Rad 4 s, setzt flip es zurück auf die Spur (versetzt + 1).

const HAENGER_SEK = 4
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))

/** trailFahrer(api, { seed, gott }) → Fahrer { eingabe, fertig, befreie, versetzt, lage } */
export function trailFahrer(api) {
  const g = api.g
  const { route: r, kurs: c } = api.strecke || {}
  const inp = { throttle: 0, steer: 0, flip: false }
  let versetzt = 0, stehT = 0, flipOffen = false, lageText = 'noch kein Schritt'
  const rad = !!r?.bike
  const lenkMax = rad ? 7 : 13
  const kruemmung = s => (c.heading(s + 2) - c.heading(s - 2)) * 0.25
  // Tempo, bei dem die Vorsteuerung für diese Krümmung 80 % des Lenk-Solls braucht
  const kurvenTempo = k => Math.abs(k) < 1e-5 ? Infinity : Math.sqrt((0.8 * lenkMax * r.grip) / (0.65 * Math.abs(k)))

  function befreie() {
    flipOffen = true
    versetzt++
    stehT = 0
    return true
  }

  function eingabe() {
    inp.flip = false
    if (!r || !c) return inp
    const p = api.state().ride
    if (flipOffen) { inp.flip = true; flipOffen = false }
    // Ziel-Spur: Tor-Mitte (wie drive() sie prüft), sonst die Mitte
    const bisTor = p.gate - p.s
    const torSpur = Math.sin(p.gate) * r.width * 0.4
    const sollSpur = p.gate < r.length && bisTor < 30 ? torSpur * clamp((30 - bisTor) / 12, 0, 1) : 0
    const v = Math.max(p.v, 0.5)
    const k = kruemmung(p.s)
    const sideSoll = clamp((sollSpur - p.lane) * 1.6, -lenkMax, lenkMax)
    const ziel = sideSoll + (k * v * v * 0.65) / r.grip + (sideSoll - p.side) * 0.15
    inp.steer = clamp(ziel / Math.min(v * 0.56, lenkMax), -1, 1)
    // Tempo: das Kleinste aus den Kurven voraus, mit Bremsweg (Bremse 19 m/s², hier vorsichtig 8 gerechnet)
    let erlaubt = r.max
    for (let d = 4; d <= 45; d += 3) erlaubt = Math.min(erlaubt, Math.sqrt(kurvenTempo(kruemmung(p.s + d)) ** 2 + 2 * 8 * d))
    inp.throttle = p.air ? 0 : p.v > erlaubt + 0.8 ? -clamp((p.v - erlaubt) * 0.4, 0.2, 1) : p.v > erlaubt - 0.5 ? 0 : 1
    // Hänger: steht, obwohl er fahren will
    stehT = p.v < 0.5 && !g.over ? stehT + 1 / 60 : 0
    if (stehT > HAENGER_SEK) befreie()
    lageText = `${Math.floor(p.s)} / ${r.length} m · ${Math.round(p.v * 3.6)} km/h · Spur ${p.lane.toFixed(1)} m`
    return inp
  }

  function fertig() {
    if (g.ergebnis) return g.ergebnis.geschafft ? 'sieg' : 'gescheitert'
    return null
  }

  return {
    eingabe, fertig, befreie,
    get versetzt() { return versetzt },
    lage: () => (r ? lageText : 'Strecke unbekannt (api.strecke fehlt)'),
  }
}
