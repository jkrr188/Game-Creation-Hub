// Trupps für die Straßenrausch-Missionen: Gegner auf einem Straßenabschnitt und Angriffe aus den Seitenstraßen.
// Plätze kommen aus dem Viertel (g.city), geprüft mit frei() aus Häuserkampf – nie feste Koordinaten.
//
//   besetzen(g, M, teil, tag, { wach })   Abschnitt { x, z0, z1 } mit Gegnern hinter Autos und Sperren besetzen
//   angriff(g, M, um, n, tag, { schwere })  Trupp sammelt sich hinter den Hausecken um { x, z } und stürmt los
//   seitenStrassen(g, x)                   x der Längsstraßen außer x (dort warten die Angreifer)
import { frei, staerke } from '../haeuserkampf/orte.js'

const klemm = (v, a, z) => Math.max(a + 5, Math.min(z - 5, v))

export function seitenStrassen(g, x) {
  return [
    ...new Set((g.city?.strassen || []).filter((s) => s.a[0] === s.b[0] && s.a[0] !== x).map((s) => s.a[0])),
  ]
}

/** Abschnitt besetzen: bevorzugt dicht hinter Autos, mit Abstand zueinander. wach = sie erwarten den Spieler
 *  (stehen weiter vorn, ein Schwerer dabei), sonst schauen die meisten weg. → Liste der Gegner */
export function besetzen(g, M, teil, tag, { wach = false } = {}) {
  const { x: cx, z0, z1 } = teil,
    len = z1 - z0,
    da = [],
    autos = g.city?.autos || []
  return M.trupp(staerke(g, 5), (n) => {
    let best = null,
      bs = -1e9
    for (let t = 0; t < 40; t++) {
      const x = cx + (g.rnd() - 0.5) * 9,
        z = z1 - len * ((wach ? 0.15 : 0.35) + g.rnd() * (wach ? 0.8 : 0.6))
      if (!frei(g, x, z)) continue
      const deck = Math.min(6, ...autos.map((a) => Math.hypot(a.x - x, a.z - z) + (z < a.z ? 0 : 2)))
      const s = -deck + Math.min(5, ...da.map((p) => Math.hypot(p[0] - x, p[1] - z))) * 1.3
      if (s > bs) {
        bs = s
        best = [x, z]
      }
    }
    if (!best) return null
    da.push(best)
    const typ = wach && n === 1 ? 'schwer' : n === 3 ? 'sturm' : 'soldat'
    const yaw = (wach ? 0 : 180) + (g.rnd() - 0.5) * (wach ? 50 : 100)
    return M.tag(g.spawnEnemy({ pos: best, typ, yaw, hold: true }), tag)
  }).filter(Boolean)
}

/** Angriff: n Köpfe (mal Truppgröße und Schwierigkeit) hinter den Hausecken um den Punkt um, mindestens 18 m vom
 *  Spieler. Sie wissen, wo er ist, und kommen gelaufen. schwere = so viele Schwere vorneweg. → Liste der Gegner */
export function angriff(g, M, um, n, tag, { schwere = 0 } = {}) {
  const b = g.bounds,
    pp = g.player.pos,
    neben = seitenStrassen(g, um.x)
  return M.trupp(staerke(g, n), (i) => {
    const liste = []
    for (let t = 0; t < 24; t++) {
      const ecke = neben.length && t % 2
      const x = klemm(
        ecke
          ? neben[Math.floor(g.rnd() * neben.length)] + (g.rnd() - 0.5) * 4
          : um.x + (g.rnd() < 0.5 ? -1 : 1) * (24 + g.rnd() * 24),
        b.x0,
        b.x1,
      )
      const z = klemm(ecke ? um.z + (g.rnd() < 0.5 ? -1 : 1) * (9 + g.rnd() * 8) : um.z + (g.rnd() - 0.5) * 5, b.z0, b.z1)
      if (frei(g, x, z) && Math.hypot(x - pp.x, z - pp.z) > 18) liste.push([x, z])
    }
    if (!liste.length) return null
    const typ = i < schwere ? 'schwer' : i % 3 === 2 ? 'sturm' : 'soldat'
    return M.tag(g.spawnEnemy({ area: liste, typ, alert: true, hunt: true }), tag)
  }).filter(Boolean)
}
