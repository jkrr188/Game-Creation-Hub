// Liest Strecke, Sprünge und Fahrwerte aus dem Browser-Motocross und rechnet sie in Unity-Achsen um (gebündelt von export-motocross.mjs).
// Achsen: Browser x = Ost, y = oben, z = Süd → Unity X = Ost, Y = oben, Z = Nord (Meter). Richtung 0° zeigt im Browser nach Süden → Unity = 180° − yaw.
import SPIEL from '../../games/dreckflug-mx/game.js'
import { buildTrack, design } from '../../src/kit/moto/strecke.js'

export const RASTER = 0.5
const GRAD = 180 / Math.PI
const m = (v, n = 3) => { const r = Math.round(v * 10 ** n) / 10 ** n; return r === 0 ? 0 : r }
const winkel = (g) => m(((((g + 180) % 360) + 360) % 360) - 180, 2)

export default () => {
  const B = SPIEL.bike, T = buildTrack(design(SPIEL.track, B), RASTER), { nx, nz } = T
  const ort = (p) => [m(p.x), m(T.height(p.x, p.z)), m(-p.z)]
  const beiS = (s, d = 0) => { const p = T.at(s); return { x: p.x + Math.cos(p.yaw) * d, z: p.z - Math.sin(p.yaw) * d, yaw: p.yaw, s: p.s } }
  const stelle = (s) => { const p = beiS(s); return { s: m(s), ort: ort(p), yaw: winkel(180 - p.yaw * GRAD) } }
  // Absprungkante: dahinter fällt eine offene Lücke sofort ab, darum zählt die höchste Stelle auf dem letzten Meter der Rampe
  const kante = (s) => { const k = stelle(s); k.ort[1] = m(Math.max(...[0, 0.5, 1].map((d) => { const p = beiS(s - d); return T.height(p.x, p.z) }))); return k }
  // Raster: Zeile 0 = Südrand (Browser: größtes z), Spalte 0 = Westrand
  const gitter = (quelle) => { const g = new Float32Array(nx * nz); for (let j = 0; j < nz; j++) g.set(quelle.subarray((nz - 1 - j) * nx, (nz - j) * nx), j * nx); return Buffer.from(g.buffer) }
  let min = Infinity, max = -Infinity
  for (const h of T.H) { min = Math.min(min, h); max = Math.max(max, h) }
  const { model, ...rad } = B
  const strecke = {
    hinweis: 'Erzeugt von tools/unity/export-motocross.mjs – nicht von Hand ändern. Unity: X = Ost, Y = oben, Z = Nord, Meter, Grad, m/s.',
    laenge: m(T.L), halbeBreite: T.W,
    gelaende: {
      hoehe: 'gelaende-hoehe.bytes', erde: 'gelaende-erde.bytes', format: 'float32 little-endian, Zeile für Zeile von Süd nach Nord, jede Zeile von West nach Ost',
      spalten: nx, zeilen: nz, raster: RASTER, ursprung: [T.x0, 0, m(-(T.z0 + (nz - 1) * RASTER))], tiefste: m(min), hoechste: m(max), erdeBedeutung: '0 = Wiese, 1 = Erde',
    },
    start: { ...stelle((T.feats.find((f) => f.type === 'start')?.s ?? 0) - 6), startplaetzeQuer: [-0.75, 0.75, -2.25, 2.25, -3.75, 3.75] },
    // Mittellinie, ein Punkt je Meter. kurve = 1/Radius, positiv = Rechtskurve
    linie: T.pts.filter((_, i) => i % 2 === 0).map((p) => ({ s: m(p.s), ort: ort(p), yaw: winkel(180 - p.yaw * GRAD), kurve: m(-p.k, 5) })),
    hindernisse: T.feats.map((f) => ({
      art: f.type, ...(f.name ? { name: f.name } : {}), start: stelle(f.s), ende: m(f.end),
      ...(f.type === 'double' ? {
        rampe: { laenge: f.up, hoehe: f.h, winkelKante: m(f.theta * GRAD, 1) }, luecke: m(f.gap), gefuellt: !!f.fill, landung: { hoehe: m(f.landH), laenge: m(f.land) },
        kante: kante(f.s + f.up), landehang: stelle(f.s + f.up + f.gap), busse: f.bus || 0, kuehe: f.cows || 0, ring: !!f.ring,
        // Tempo am Rampenfuß: geplant; darunter zu kurz, darüber zu weit
        tempo: { geplant: m(f.v0, 2), mindestens: m(f.min, 2), hoechstens: m(f.max, 2), anKante: m(f.vLip, 2) },
      } : {}),
      ...(f.type === 'whoops' || f.type === 'rollers' ? { wellen: f.n, wellenlaenge: f.len, hoehe: f.h } : {}),
    })),
  }
  return {
    'strecke.json': strecke,
    'motorrad.json': { hinweis: 'Fahrwerte aus dem Browser-Spiel als Ausgangspunkt (m, s, kg).', werte: rad, regler: SPIEL.tune.map(({ group, key, label, min: von, max: bis, step, show, unit, hint }) => ({ key, group, label, min: von, max: bis, step, wert: key.split('.').reduce((o, k) => o?.[k], SPIEL), ...(show ? { anzeigeFaktor: show } : {}), ...(unit ? { einheit: unit } : {}), ...(hint ? { hinweis: hint } : {}) })) },
    'gelaende-hoehe.bytes': gitter(T.H),
    'gelaende-erde.bytes': gitter(T.dirt),
  }
}
