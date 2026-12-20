// Probespiel: ein Fahrer (Bot) spielt ein Spiel in festen 1/60-s-Schritten durch, ohne je zu zeichnen.
// Laufzeitneutral: gebraucht wird nur api.setInput(inp), api.step(dt) und optional api.errors().
//
//   const fahrer = footFahrer(api, { gott: true })               // src/kit/foot/bot.js
//   const bericht = await spieleDurch({ api, fahrer })           // schnell, ohne Bild
//   window.__hub.autopilot = createAutopilot(fahrer)             // oder in Echtzeit mit Bild
//
// Fahrer-Vertrag (jede Laufzeit kann einen eigenen liefern):
//   eingabe()  → Eingabe für genau einen Schritt (dasselbe Objekt darf wiederverwendet werden)
//   fertig()   → 'sieg' | 'tod' | 'gescheitert' | null (null = läuft noch)
//   befreie()  → true, wenn der Fahrer sich aus einem Hänger versetzt hat
//   versetzt   → Zahl der Versetzungen bisher
//   lage()     → optional: kurzer Text, wo der Fahrer gerade steht und was er will (für den Bericht)

const DT = 1 / 60
const MAX_VERSETZT = 6

const jetzt = () => performance.now()
const makrotask = () => new Promise(weiter => setTimeout(weiter, 0))

function schrittZeiten(zeiten, n) {
  if (!n) return { avg: 0, p95: 0, max: 0 }
  const sortiert = zeiten.slice(0, n).sort()
  let summe = 0
  for (let i = 0; i < n; i++) summe += sortiert[i]
  return { avg: summe / n, p95: sortiert[Math.min(n - 1, Math.ceil(n * 0.95) - 1)], max: sortiert[n - 1] }
}

/**
 * Spielt bis zum Ende, höchstens maxSchritte Schritte (14400 = 4 Minuten Spielzeit).
 * Alle `pause` Schritte kommt die Seite kurz dran, damit sie reagiert und Echtzeit-Zeitgeber laufen.
 * → { ok, grund: 'sieg' | 'tod' | 'gescheitert' | 'zeit' | 'haenger' | 'fehler', schritte, simSek,
 *     schrittMs: { avg, p95, max }, fehler: [{ hook, msg }], versetzt, stelle }
 */
export async function spieleDurch({ api, fahrer, maxSchritte = 14400, pause = 240 }) {
  const zeiten = new Float64Array(Math.max(0, maxSchritte))
  const eigene = []                       // Ausnahmen aus eingabe() oder step(): das Spiel hat sie nicht selbst gefangen
  let schritte = 0, grund = null
  try {
    while (!grund) {
      grund = fahrer.fertig()
      if (grund) break
      if (schritte >= maxSchritte) { grund = 'zeit'; break }
      try {
        api.setInput(fahrer.eingabe())
        const t0 = jetzt()
        api.step(DT)
        zeiten[schritte] = jetzt() - t0
      } catch (e) {
        eigene.push({ hook: 'schritt', msg: String(e?.message || e) })
      }
      schritte++
      if (eigene.length || api.errors?.().length > 0) grund = 'fehler'
      else if (fahrer.versetzt > MAX_VERSETZT) grund = 'haenger'
      else if (pause > 0 && schritte % pause === 0) await makrotask()
    }
  } finally {
    api.setInput({})
  }
  return {
    ok: grund === 'sieg', grund, schritte, simSek: schritte * DT,
    schrittMs: schrittZeiten(zeiten, Math.min(schritte, zeiten.length)),
    fehler: [...(api.errors?.() || []), ...eigene],
    versetzt: fahrer.versetzt,
    stelle: fahrer.lage?.() ?? null,
  }
}

/**
 * Eingabe-Funktion für den Echtzeit-Lauf: einmal je Bild rufen, das Ergebnis über die Spieler-Eingabe legen.
 * Der Fahrer rechnet in 1/60-s-Schritten; bei anderer Bildrate holt der Autopilot die Schritte nach (höchstens 4 je Bild).
 * Nach dem Ende des Spiels liefert er eine leere Eingabe.
 */
export function createAutopilot(fahrer, { uhr = jetzt } = {}) {
  const leer = {}
  let zuletzt = null, rest = 0, inp = leer
  return () => {
    if (fahrer.fertig()) return leer
    const t = uhr()
    rest += zuletzt == null ? DT : Math.min(4 * DT, Math.max(0, (t - zuletzt) / 1000))
    zuletzt = t
    while (rest >= DT * 0.5) { rest -= DT; inp = fahrer.eingabe() }
    return inp
  }
}
