// Orte für die Missionen. Alles wird zur Laufzeit aus dem Viertel gelesen (g.city, g.houses, g.bounds) – nie feste
// Koordinaten, denn Stadtteil-Regler und Missions-Patch bauen jedes Mal andere Straßen. Findet eine Suche nichts,
// nimmt sie einen Ausweichplatz und meldet das kurz per g.toast, statt die Mission zu brechen.
//
//   kampfstrasse(g)             → { x, teile: [{ x, z0, z1 }] von Süd nach Nord, start: { x, z, yaw }, nord: { x, z }, halb }
//   kreuzung(g, n)              → { x, z }            n = 0 ist die mittlere, danach nach Abstand zur Mitte
//   haus(g, { etagen, n })      → { haus, etagen, tuer: [x, y, z], vor: { x, z }, raeume: [{ pos, etage, name }], oben: [x, y, z] | null } | null
//   rand(g, seite)              → { x, z, yaw }       'nord' | 'sued' | 'ost' | 'west', Blick ins Viertel
//   frei(g, x, z, rand)         → steht dort kein Auto und keine Sperre?
//   sperre(g, x, z, yaw)        → Betonsperre setzen (Deckung), false, wenn dort kein Platz ist
//   posten(g, M, o)             → Gegner um einen Punkt verteilen und einem Ziel zuordnen
//   staerke(g, n)               → n mal Regler „Truppgröße“ (mission.gegner, 5 = wie gedacht); gehört in M.trupp(...)
// Winkel in Grad wie bei g.teleport: 0 = Blick nach Norden (−z), 90 = nach Westen.

const HINDERNISSE = new WeakMap() // g → [{ x, z, yaw (rad), w, l }]: Autos und Deckung des Viertels, gesetzte Sperren
const GEMELDET = new WeakMap() // g → Set: jeder Ausweich-Hinweis nur einmal je Einsatz

function hindernisse(g) {
  let h = HINDERNISSE.get(g)
  if (!h) HINDERNISSE.set(g, (h = [...(g.city?.autos || []), ...(g.city?.hindernisse || [])].map((a) => ({ x: a.x, z: a.z, yaw: a.yaw, w: a.w, l: a.l }))))
  return h
}
function ausweich(g, text) {
  let s = GEMELDET.get(g)
  if (!s) GEMELDET.set(g, (s = new Set()))
  if (s.has(text)) return
  s.add(text)
  g.toast?.(text, 2600)
}
const mitte = (g) => {
  const b = g.bounds
  return { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
}
const einzeln = (liste) => [...new Set(liste)].sort((a, b) => a - b)
const naechste = (liste, v) => liste.reduce((a, b) => (Math.abs(b - v) < Math.abs(a - v) ? b : a))
// Achsen der Längsstraßen (x fest, laufen entlang z) und der Querstraßen (z fest)
function achsen(g) {
  const s = g.city?.strassen || []
  return {
    xs: einzeln(s.filter((q) => q.a[0] === q.b[0]).map((q) => q.a[0])),
    zs: einzeln(s.filter((q) => q.a[1] === q.b[1]).map((q) => q.a[1])),
  }
}

/** Platz frei? Nicht in einem Auto oder einer Sperre; rand = Abstand in m. */
export function frei(g, x, z, rand = 0.55) {
  return hindernisse(g).every((a) => {
    const dx = x - a.x,
      dz = z - a.z,
      c = Math.cos(a.yaw),
      s = Math.sin(a.yaw)
    return Math.abs(dx * c - dz * s) > a.w / 2 + rand || Math.abs(dx * s + dz * c) > a.l / 2 + rand
  })
}

/** Betonsperre (2,4 m breit, hüfthoch) als Deckung; yaw in Grad. → true, wenn sie steht. */
export function sperre(g, x, z, yaw = 0) {
  const r = (yaw * Math.PI) / 180
  if (![-1.1, 0, 1.1].every((o) => frei(g, x + Math.cos(r) * o, z - Math.sin(r) * o, 0.75))) return false
  g.addBox({ x, z, w: 2.4, h: 1.05, d: 0.5, yaw, mat: 'lib:beton_glatt', form: hindernisse(g).length % 3 ? 'betonsperre' : 'sandsaecke', surface: hindernisse(g).length % 3 ? 'stein' : 'erde' })
  hindernisse(g).push({ x, z, yaw: r, w: 2.4, l: 0.5 })
  return true
}

/** Die Straße des Einsatzes: eine innere Längsstraße, in Abschnitten von Süden (+z) nach Norden (−z). */
export function kampfstrasse(g) {
  const laengs = (g.city?.strassen || []).filter((s) => s.a[0] === s.b[0]),
    xs = einzeln(laengs.map((s) => s.a[0]))
  if (!xs.length) {
    // Welt ohne Viertel: ein gerader Streifen durch die Mitte
    const b = g.bounds,
      x = (b.x0 + b.x1) / 2
    ausweich(g, 'Kein Straßennetz gefunden – der Einsatz läuft quer über das Gelände.')
    return {
      x,
      teile: [{ x, z0: b.z0 + 12, z1: b.z1 - 12 }],
      start: { x, z: b.z1 - 6, yaw: 0 },
      nord: { x, z: b.z0 + 6 },
      halb: 5.5,
    }
  }
  const seed = g.spec?.world?.viertel?.seed ?? 1
  const x = xs[Math.min(xs.length - 1, 1 + (seed % Math.max(1, xs.length - 2)))] // Randstraßen nur, wenn es keine innere gibt
  const eigene = laengs.filter((s) => s.a[0] === x),
    halb = (eigene[0].breite ?? 11) / 2
  const teile = eigene
    .map((s) => ({ x, z0: Math.min(s.a[1], s.b[1]), z1: Math.max(s.a[1], s.b[1]) }))
    .sort((a, b) => b.z1 - a.z1)
  return {
    x,
    teile,
    halb,
    start: { x, z: teile[0].z1 + halb, yaw: 0 },
    nord: { x, z: teile[teile.length - 1].z0 - halb },
  }
}

/** Kreuzung Nummer n: 0 liegt der Mitte des Viertels am nächsten, höhere Nummern weiter außen. */
export function kreuzung(g, n = 0) {
  const { xs, zs } = achsen(g),
    m = mitte(g)
  if (!xs.length || !zs.length) {
    ausweich(g, 'Keine Kreuzung gefunden – Treffpunkt ist die Mitte des Geländes.')
    return m
  }
  const alle = []
  for (const x of xs) for (const z of zs) alle.push({ x, z, d: Math.hypot(x - m.x, z - m.z) })
  alle.sort((a, b) => a.d - b.d || a.x - b.x || a.z - b.z)
  const k = alle[Math.max(0, Math.floor(n)) % alle.length]
  return { x: k.x, z: k.z }
}

/** Begehbares Haus mit mindestens `etagen` Geschossen; n zählt die passenden durch (0 = das erste).
 *  tuer = Platz draußen vor der Haustür, vor = 5 m weiter draußen (Gehweg, Platz für einen Posten),
 *  raeume = Standplätze in den Zimmern, oben = ein Zimmer im obersten Geschoss.
 *  Gibt es kein so hohes Haus, kommt ein niedrigeres (mit Hinweis); gibt es gar keins, null. */
export function haus(g, { etagen = 1, n = 0 } = {}) {
  const alle = (g.houses || []).filter((h) => h.plan && h.spawns?.length)
  if (!alle.length) {
    ausweich(g, 'Kein offenes Haus im Viertel – der Einsatz bleibt auf der Straße.')
    return null
  }
  let wahl = alle.filter((h) => h.plan.etagen >= etagen)
  if (!wahl.length) {
    ausweich(g, 'Kein Haus mit Obergeschoss gefunden – es geht ins Erdgeschoss.')
    wahl = alle
  }
  const h = wahl[Math.max(0, Math.floor(n)) % wahl.length]
  const raeume = h.spawns.filter((s) => s.room !== 'draußen').map((s) => ({ pos: s.pos, etage: s.etage, name: s.room }))
  const vor = h.spawns.find((s) => s.room === 'draußen') || h.spawns[0]
  const hoch = Math.max(0, ...raeume.map((r) => r.etage))
  // Richtung von der Hausmitte durch die Tür nach draußen
  const hx = vor.pos[0] - h.group.position.x,
    hz = vor.pos[2] - h.group.position.z,
    hl = Math.hypot(hx, hz) || 1
  return {
    haus: h,
    etagen: h.plan.etagen,
    tuer: vor.pos,
    vor: { x: vor.pos[0] + (hx / hl) * 5, z: vor.pos[2] + (hz / hl) * 5 },
    raeume,
    oben: hoch > 0 ? raeume.find((r) => r.etage === hoch).pos : null,
  }
}

/** Punkt am Rand des Viertels, mitten auf der äußersten Straße dieser Seite; yaw blickt ins Viertel. */
export function rand(g, seite = 'nord') {
  const { xs, zs } = achsen(g),
    m = mitte(g),
    b = g.bounds
  const YAW = { nord: 180, sued: 0, west: -90, ost: 90 }
  if (!(seite in YAW)) seite = 'nord'
  if (!xs.length || !zs.length) {
    ausweich(g, 'Kein Straßennetz gefunden – der Rand des Geländes muss reichen.')
    const p = { nord: [m.x, b.z0 + 6], sued: [m.x, b.z1 - 6], west: [b.x0 + 6, m.z], ost: [b.x1 - 6, m.z] }[seite]
    return { x: p[0], z: p[1], yaw: YAW[seite] }
  }
  const x = seite === 'west' ? xs[0] : seite === 'ost' ? xs[xs.length - 1] : naechste(xs, m.x)
  const z = seite === 'nord' ? zs[0] : seite === 'sued' ? zs[zs.length - 1] : naechste(zs, m.z)
  return { x, z, yaw: YAW[seite] }
}

/** n mal Regler „Truppgröße“ (mission.gegner, Werk 5). M.trupp rundet und rechnet die Schwierigkeit dazu. */
export const staerke = (g, n) => (n * (g.spec?.mission?.gegner ?? 5)) / 5

/** Gegner um einen Punkt verteilen: freie Plätze mit Abstand zueinander, alle mit tag dem Ziel zugeordnet.
 *  o = { um: { x, y, z }, n, tag, radius = 7, typ(i) → 'soldat' | 'sturm' | 'schwer', yaw (Grad), wach = false, jagt = false }
 *  um.y = Höhe des Bodens dort (Standard Straße); die Posten stehen auf diesem Geschoss, nie auf einem Dach.
 *  → Liste der Gegner. Findet sich kein freier Platz, steht der Posten genau auf dem Punkt. */
export function posten(g, M, { um, n, tag, radius = 7, typ = () => 'soldat', yaw, wach = false, jagt = false }) {
  const da = [],
    b = g.bounds,
    y = Number.isFinite(um.y) ? um.y : 0.2
  return M.trupp(staerke(g, n), (i) => {
    let best = null,
      bs = -1e9
    for (let t = 0; t < 30; t++) {
      const w = g.rnd() * Math.PI * 2,
        r = 1.5 + g.rnd() * (radius - 1.5),
        x = um.x + Math.cos(w) * r,
        z = um.z + Math.sin(w) * r
      // am Rand des Viertels steht die Häuserkulisse: 4 m Abstand halten
      if (x < b.x0 + 4 || x > b.x1 - 4 || z < b.z0 + 4 || z > b.z1 - 4 || !frei(g, x, z)) continue
      const s = Math.min(6, ...da.map((p) => Math.hypot(p[0] - x, p[1] - z)))
      if (s > bs) {
        bs = s
        best = [x, z]
      }
    }
    best ||= [um.x, um.z]
    da.push(best)
    return M.tag(
      g.spawnEnemy({ pos: [best[0], y, best[1]], typ: typ(i), yaw, hold: !jagt, alert: wach, hunt: jagt }),
      tag,
    )
  }).filter(Boolean)
}
