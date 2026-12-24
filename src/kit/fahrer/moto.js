// Fahrer für Motocross (runMoto, src/kit/moto.js): fährt das Rennen über die Linie der KI-Fahrer.
// Liest nur öffentliche Werte: player() (Motorrad: speed, ground, crash), state().race, g.ergebnis und
// moto.pilot() (Eingabe, die der Autopilot jetzt am Boden geben würde: Linie 9 m voraus, Tempo-Profil der Gegner).
//
//   const fahrer = motoFahrer(api, { gott: true })
//   api.setInput(fahrer.eingabe()); api.step(1 / 60)
//
// Start      Gatter: Gas halten (guter Start), bis es fällt.
// Boden      moto.pilot() – Lenkung und Bremse wie die KI-Fahrer, Teilgas als Vollgas.
// Luft       neutral: nicht lenken (kein Whip); Gas bleibt nur stehen, wenn es beim Absprung schon stand (sonst würde es
//            das Motorrad nach hinten drehen), sonst 0. So richtet die Landehilfe das Motorrad aus.
// Sturz      ohne gott wartet er, bis das Spiel ihn wieder aufsetzt (Rennen läuft weiter, zählt nicht als versetzt);
//            mit gott setzt flip ihn sofort zurück auf die Strecke (versetzt + 1).
// Hänger     unter 1 m/s am Boden für 4 s im Rennen → flip (versetzt + 1).
// Fertig     g.ergebnis: Zieleinlauf = 'sieg', K.O. oder Lawine = 'gescheitert'. Freie Fahrt ohne Rennen: 'sieg' nach einer ganzen Runde.

const HAENGER_SEK = 4
const DT = 1 / 60

/** motoFahrer(api, { seed, gott }) → Fahrer { eingabe, fertig, befreie, versetzt, lage } */
export function motoFahrer(api, { gott = false } = {}) {
  const g = api.g
  g.gott = gott // Lawine holt den Prüf-Bot nicht ein
  const inp = { throttle: 0, steer: 0, flip: false }
  let versetzt = 0, stuerze = 0, stehT = 0, flipOffen = false, gasLuft = false, warBoden = true, warSturz = false
  let lageText = 'noch kein Schritt'
  const startRunde = api.state().race?.lap ?? 1

  function befreie() {
    flipOffen = true
    versetzt++
    stehT = 0
    return true
  }

  function eingabe() {
    const b = api.player(), race = api.state().race || {}
    inp.flip = false
    // Sturz: zählen; mit gott sofort zurücksetzen
    if (b.crash > 0) {
      if (!warSturz) { stuerze++; if (gott) befreie() }
      warSturz = true
      inp.throttle = 0; inp.steer = 0
      if (flipOffen) { inp.flip = true; flipOffen = false }
      lageText = `Sturz ${stuerze} · Runde ${race.lap ?? '?'}`
      return inp
    }
    warSturz = false
    if (flipOffen) { inp.flip = true; flipOffen = false; return inp }
    if (race.phase === 'start') { inp.throttle = 1; inp.steer = 0; return inp }
    if (b.ground) {
      const p = api.moto?.pilot?.() || { throttle: 0.8, steer: 0 }
      // Teilgas (0,4 = knapp über dem Tempo-Profil) als Vollgas: das Motorrad verliert in Kurven ohnehin Tempo, gebremst
      // wird erst, wenn pilot() bremst (ab 1,5 m/s zu schnell). Gemessen auf Dreckflug: 3 Runden 205 s statt 218 s, kein Sturz
      inp.throttle = p.throttle >= 0.4 ? 1 : p.throttle; inp.steer = p.steer
      gasLuft = inp.throttle > 0
    } else {
      if (warBoden) gasLuft = inp.throttle > 0 // Absprung: Gas stand → darf stehen bleiben, ohne zu drehen
      inp.steer = 0
      inp.throttle = gasLuft ? 0.5 : 0
    }
    warBoden = b.ground
    stehT = race.phase !== 'ziel' && b.ground && Math.abs(b.speed) < 1 ? stehT + DT : 0
    if (stehT > HAENGER_SEK) befreie()
    lageText = `Runde ${race.lap ?? '?'}/${race.laps || '–'} · Platz ${race.place ?? '?'} · ${Math.round(Math.abs(b.speed) * 3.6)} km/h · ${stuerze} Stürze`
    return inp
  }

  function fertig() {
    if (g.ergebnis) return g.ergebnis.geschafft ? 'sieg' : 'gescheitert'
    const race = api.state().race
    if (race && !race.on && race.lap > startRunde) return 'sieg'
    return null
  }

  return {
    eingabe, fertig, befreie,
    get versetzt() { return versetzt },
    get stuerze() { return stuerze },
    lage: () => lageText,
  }
}
