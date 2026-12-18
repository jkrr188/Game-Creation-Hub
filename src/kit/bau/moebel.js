// Bau-Kit: Möbel-Katalog, prozedural. Jedes Teil zeichnet in eine Sammel-Geometrie (Batch) – im Haus landen so
// alle Möbel eines Materials in EINEM Mesh. Einzeln nutzbar: moebel.sofa({ stoff: 'stoff_blau' }) → THREE.Group.
// Lage: Ursprung auf dem Boden, Mitte in x; Wandmöbel stehen mit der Rückseite bei z = 0 und zeigen nach +z.
import * as THREE from 'three/webgpu'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { Batch, seeded } from './geo.js'
import { bauMesh } from './mats.js'

const V = (x, y, z) => new THREE.Vector3(x, y, z), _q = new THREE.Quaternion(), _e = new THREE.Euler()
const M4 = (x, y, z, sx = 1, sy = 1, sz = 1, ry = 0, rx = 0, rz = 0) => new THREE.Matrix4().compose(V(x, y, z), _q.setFromEuler(_e.set(rx, ry, rz, 'YXZ')).clone(), V(sx, sy, sz))
const CYL = new THREE.CylinderGeometry(1, 1, 1, 18), CYL8 = new THREE.CylinderGeometry(1, 1, 1, 8), CYL12 = new THREE.CylinderGeometry(1, 1, 1, 12)
const CONE = new THREE.CylinderGeometry(0.55, 1, 1, 18, 1, true), SPH = new THREE.IcosahedronGeometry(1, 2), SPH1 = new THREE.IcosahedronGeometry(1, 1)
const TORUS = new THREE.TorusGeometry(1, 0.08, 6, 20)
const rbCache = new Map()
const RB = (w, h, d, r) => { const k = [w, h, d, r].map(v => v.toFixed(3)).join('|'); let g = rbCache.get(k); if (!g) rbCache.set(k, (g = new RoundedBoxGeometry(w, h, d, 2, Math.min(r, w / 2 - 0.001, h / 2 - 0.001, d / 2 - 0.001)))); return g }

// Kurzformen (y = Unterkante)
export const box = (b, k, x, y, z, w, h, d, o) => b.box(k, [x, y + h / 2, z], [w, h, d], o)
export const rbox = (b, k, x, y, z, w, h, d, r = 0.04, o = {}) => b.geo(k, RB(w, h, d, r), M4(x, y + h / 2, z, 1, 1, 1, o.rotY || 0, o.rotX || 0, o.rotZ || 0), { uv: 'box', color: o.color })
export const cyl = (b, k, x, y, z, r, h, o = {}) => b.geo(k, o.seg8 ? CYL8 : o.seg12 ? CYL12 : CYL, M4(x, y + h / 2, z, r * (o.sx || 1), h, r * (o.sz || 1), o.rotY || 0, o.rotX || 0, o.rotZ || 0), { uv: 'box', color: o.color })
export const kugel = (b, k, x, y, z, rx, ry, rz, o = {}) => b.geo(k, o.grob ? SPH1 : SPH, M4(x, y, z, rx, ry, rz, o.rotY || 0, o.rotX || 0, o.rotZ || 0), { uv: 'box', color: o.color })
const kegel = (b, k, x, y, z, r, h) => b.geo(k, CONE, M4(x, y + h / 2, z, r, h, r), { uv: 'box' })
const ring = (b, k, x, y, z, r) => b.geo(k, TORUS, M4(x, y, z, r, r, r, 0, -Math.PI / 2), { uv: 'box' })
// Griff: kleine Stange, waagrecht (q) oder senkrecht
const griff = (b, x, y, z, len = 0.12, senk = false) => senk ? box(b, 'griff', x, y - len / 2, z + 0.012, 0.012, len, 0.012) : box(b, 'griff', x, y, z + 0.012, len, 0.012, 0.012)

// Gedeckte Buchfarben
const BUCH = [0x7a2e2a, 0x2c4a6b, 0x3f5f3a, 0xc9b48a, 0x8a6a3a, 0x222222, 0xb9b2a5, 0x5b3e5e, 0xa0522d, 0x1f3b4d, 0xd8d0c0, 0x6b6f2a]

// ---------- Wohnen ----------
export function sofa(b, { w = 2.2, stoff = 'stoff_grau', kissen = 'stoff_beige', seed = 1 } = {}) {
  const r = seeded(seed), n = w > 1.9 ? 3 : 2, inner = w - 0.4
  for (const sx of [-1, 1]) for (const sz of [0.08, 0.84]) cyl(b, 'metall_schwarz', sx * (w / 2 - 0.12), 0, sz, 0.025, 0.12)
  rbox(b, stoff, 0, 0.12, 0.46, w, 0.28, 0.9, 0.04)                              // Unterbau
  rbox(b, stoff, 0, 0.4, 0.12, w - 0.04, 0.5, 0.22, 0.06)                         // Rücken
  for (const sx of [-1, 1]) rbox(b, stoff, sx * (w / 2 - 0.1), 0.38, 0.47, 0.2, 0.26, 0.88, 0.07) // Armlehnen
  for (let i = 0; i < n; i++) {
    const cx = -inner / 2 + inner * (i + 0.5) / n
    rbox(b, stoff, cx, 0.4, 0.55, inner / n - 0.015, 0.16, 0.62, 0.06)           // Sitzkissen
    rbox(b, stoff, cx, 0.52, 0.27, inner / n - 0.025, 0.42, 0.17, 0.07, { rotX: -0.16 }) // Rückenkissen
  }
  for (const sx of [-1, 1]) if (r() < 0.85) rbox(b, kissen, sx * (inner / 2 - 0.25), 0.56, 0.38, 0.42, 0.4, 0.13, 0.06, { rotX: -0.28, rotY: sx * 0.25 })
  if (r() < 0.5) rbox(b, 'stoff_rot', -inner / 2 + 0.35, 0.56, 0.6, 0.55, 0.05, 0.5, 0.02, { rotY: 0.3 }) // Decke
}
export function sessel(b, { stoff = 'stoff_blau' } = {}) {
  for (const sx of [-1, 1]) for (const sz of [0.1, 0.72]) cyl(b, 'holz_dunkel', sx * 0.36, 0, sz, 0.022, 0.16)
  rbox(b, stoff, 0, 0.16, 0.42, 0.86, 0.24, 0.8, 0.05)
  rbox(b, stoff, 0, 0.38, 0.12, 0.84, 0.56, 0.2, 0.06)
  for (const sx of [-1, 1]) rbox(b, stoff, sx * 0.35, 0.38, 0.43, 0.16, 0.24, 0.76, 0.06)
  rbox(b, stoff, 0, 0.4, 0.5, 0.54, 0.14, 0.58, 0.05)
}
export function couchtisch(b, { w = 1.1, d = 0.6, seed = 2 } = {}) {
  const r = seeded(seed)
  box(b, 'eiche', 0, 0.38, 0, w, 0.04, d)
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) box(b, 'metall_schwarz', sx * (w / 2 - 0.05), 0, sz * (d / 2 - 0.05), 0.03, 0.38, 0.03)
  box(b, 'eiche', 0, 0.1, 0, w - 0.08, 0.025, d - 0.08)
  // Deko: Bücher, Tasse, Fernbedienung, Schale
  let y = 0.42
  for (let i = 0; i < 2 + r.int(0, 2); i++) { const h = 0.025 + r() * 0.02; box(b, 'buch', -w / 4 + r() * 0.03, y, -0.05, 0.24 - i * 0.02, h, 0.17, { rotY: r() * 0.4 - 0.2, color: r.pick(BUCH) }); y += h }
  cyl(b, 'keramik', w / 4, 0.42, 0.08, 0.04, 0.09)
  box(b, 'kunststoff', w / 6, 0.42, -0.12, 0.05, 0.02, 0.17, { rotY: 0.4 })
  cyl(b, 'keramik', 0.05, 0.42, 0.12, 0.12, 0.05, { color: 0x6f8a9a })
}
export function esstisch(b, { w = 1.6, d = 0.9, stuehle = 4, seed = 3 } = {}) {
  const r = seeded(seed)
  box(b, 'eiche', 0, 0.71, 0, w, 0.045, d)
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) box(b, 'holz_dunkel', sx * (w / 2 - 0.08), 0, sz * (d / 2 - 0.08), 0.07, 0.71, 0.07)
  box(b, 'holz_dunkel', 0, 0.62, 0, w - 0.2, 0.08, 0.03)
  const seats = []
  const per = Math.max(1, Math.floor(stuehle / 2))
  for (let i = 0; i < per; i++) for (const s of [-1, 1]) seats.push([-w / 2 + w * (i + 0.5) / per, s])
  for (const [x, s] of seats.slice(0, stuehle)) b.at(x + (r() - 0.5) * 0.06, 0, s * (d / 2 + 0.12 + r() * 0.1), s > 0 ? Math.PI + (r() - 0.5) * 0.2 : (r() - 0.5) * 0.2, () => stuhl(b, {}))
  // Tischdeko
  cyl(b, 'keramik', 0, 0.755, 0, 0.16, 0.05, { color: 0xd9d3c6 })
  for (let i = 0; i < 3; i++) kugel(b, 'deko', (i - 1) * 0.07, 0.83, (r() - 0.5) * 0.06, 0.045, 0.045, 0.045, { color: [0xc2402a, 0xd9a53a, 0x7ea03a][i], grob: true })
  if (r() < 0.7) { box(b, 'kunststoff_weiss', w / 4, 0.755, -d / 5, 0.32, 0.01, 0.24); cyl(b, 'keramik', -w / 4, 0.755, d / 6, 0.04, 0.1) }
}
export function stuhl(b, { holz = 'holz_mittel', sitz = 'stoff_grau' } = {}) {
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) box(b, holz, sx * 0.19, 0, sz * 0.19, 0.035, sz < 0 ? 0.92 : 0.45, 0.035)
  box(b, holz, 0, 0.43, 0, 0.44, 0.03, 0.44)
  rbox(b, sitz, 0, 0.455, 0.01, 0.4, 0.04, 0.38, 0.015)
  box(b, holz, 0, 0.66, -0.19, 0.38, 0.06, 0.025); box(b, holz, 0, 0.82, -0.19, 0.38, 0.1, 0.025)
}
export function tvboard(b, { w = 1.8, seed = 4 } = {}) {
  const r = seeded(seed)
  box(b, 'lack_weiss', 0, 0.06, 0.2, w, 0.4, 0.4)
  box(b, 'holz_mittel', 0, 0, 0.2, w - 0.1, 0.06, 0.36)
  const n = Math.round(w / 0.6)
  for (let i = 0; i < n; i++) { const x = -w / 2 + w * (i + 0.5) / n; box(b, 'lack_weiss', x, 0.08, 0.405, w / n - 0.008, 0.36, 0.012); griff(b, x, 0.4, 0.41, 0.16) }
  // Fernseher
  box(b, 'kunststoff', 0, 0.46, 0.18, 0.3, 0.015, 0.18); box(b, 'kunststoff', 0, 0.46, 0.15, 0.05, 0.14, 0.03)
  box(b, 'schwarz_glanz', 0, 0.56, 0.16, 1.3, 0.76, 0.035)
  box(b, 'bildschirm', 0, 0.585, 0.178, 1.26, 0.71, 0.002)
  // Deko daneben
  if (r() < 0.8) { pflanzeKlein(b, w / 2 - 0.15, 0.46, 0.2) }
  if (r() < 0.7) { for (let i = 0; i < 6; i++) box(b, 'buch', -w / 2 + 0.12 + i * 0.035, 0.46, 0.2, 0.03, 0.2 + r() * 0.06, 0.16, { color: r.pick(BUCH) }) }
  box(b, 'kunststoff', -w / 2 + 0.55, 0.46, 0.22, 0.32, 0.06, 0.22)
}
export function regal(b, { w = 0.9, h = 2.0, d = 0.32, holz = 'holz_hell', seed = 5, inhalt = 'buecher' } = {}) {
  const r = seeded(seed), t = 0.022, n = Math.max(3, Math.round(h / 0.38))
  for (const sx of [-1, 1]) box(b, holz, sx * (w / 2 - t / 2), 0, d / 2, t, h, d)
  box(b, holz, 0, 0, d / 2, w, 0.06, d)
  box(b, holz, 0, 0.005, 0.012, w - 0.02, h - 0.01, 0.01)
  for (let i = 0; i <= n; i++) {
    const y = 0.06 + (h - 0.06 - t) * i / n
    box(b, holz, 0, y, d / 2, w - 2 * t, t, d - 0.01)
    if (i === n) break
    const gh = (h - 0.06) / n - t - 0.03
    let x = -w / 2 + t + 0.01
    while (x < w / 2 - t - 0.06) {
      if (inhalt === 'kartons' || (inhalt === 'buecher' && r() < 0.12)) {
        const bw = Math.min(0.3, w / 2 - t - x - 0.01); if (bw < 0.08) break
        box(b, inhalt === 'kartons' ? 'karton' : 'deko', x + bw / 2, y + t, d / 2, bw, Math.min(gh, 0.25), d - 0.06, { color: r.pick([0xd8d2c4, 0x9aa7ad, 0x6a5a4a, 0x384b5a]) })
        x += bw + 0.02; continue
      }
      if (r() < 0.1) { x += 0.08 + r() * 0.1; continue }
      const bw = 0.022 + r() * 0.035, bh = Math.min(gh, 0.17 + r() * 0.12), lean = r() < 0.08 ? 0.25 : 0
      if (x + bw > w / 2 - t) break
      box(b, 'buch', x + bw / 2 + lean * 0.1, y + t, d / 2 + 0.02, bw, bh, 0.15 + r() * 0.07, { rotZ: -lean, color: r.pick(BUCH) })
      x += bw + 0.002 + lean * 0.25
    }
  }
}
export function stehlampe(b, { h = 1.6 } = {}) {
  cyl(b, 'metall_schwarz', 0, 0, 0, 0.15, 0.025); cyl(b, 'metall_schwarz', 0, 0.025, 0, 0.012, h - 0.25)
  kegel(b, 'schirm', 0, h - 0.32, 0, 0.22, 0.3); kugel(b, 'lampe', 0, h - 0.24, 0, 0.05, 0.05, 0.05)
}
export function tischlampe(b, x = 0, y = 0, z = 0) {
  cyl(b, 'keramik', x, y, z, 0.07, 0.03, { color: 0x9aa5a8 }); cyl(b, 'keramik', x, y + 0.03, z, 0.035, 0.22, { color: 0x9aa5a8 })
  kegel(b, 'schirm', x, y + 0.22, z, 0.13, 0.17); kugel(b, 'lampe', x, y + 0.28, z, 0.03, 0.03, 0.03)
}
export function deckenlampe(b, { h = 2.78, art = 0 } = {}) {
  if (art === 0) { // Pendelleuchte
    cyl(b, 'metall_schwarz', 0, h - 0.03, 0, 0.07, 0.03); cyl(b, 'metall_schwarz', 0, h - 0.66, 0, 0.007, 0.64) // Baldachin + Pendel (sichtbar)
    b.geo('metall_schwarz', CONE, M4(0, h - 0.74, 0, 0.2, 0.16, 0.2), { uv: 'box' }); kugel(b, 'lampe', 0, h - 0.78, 0, 0.05, 0.05, 0.05)
    cyl(b, 'schirm', 0, h - 0.805, 0, 0.17, 0.004) // leuchtende Unterseite: liest sich als Lampe, nicht als dunkle Scheibe
  } else if (art === 1) { cyl(b, 'kunststoff_weiss', 0, h - 0.08, 0, 0.2, 0.08); cyl(b, 'lampe', 0, h - 0.085, 0, 0.17, 0.01) } // Deckenschale
  else { kegel(b, 'schirm', 0, h - 0.62, 0, 0.26, 0.24); cyl(b, 'metall_schwarz', 0, h - 0.4, 0, 0.004, 0.4); kugel(b, 'lampe', 0, h - 0.5, 0, 0.05, 0.05, 0.05) }
}
export function teppich(b, { w = 2, d = 1.4, farbe = 'teppich_beige' } = {}) {
  box(b, farbe, 0, 0, 0, w, 0.012, d)
}
export function pflanze(b, { h = 1.1, seed = 6 } = {}) {
  const r = seeded(seed)
  cyl(b, 'topf', 0, 0, 0, 0.17, 0.32); cyl(b, 'topf', 0, 0.3, 0, 0.19, 0.04); cyl(b, 'erde', 0, 0.3, 0, 0.165, 0.035)
  const n = 9 + r.int(0, 4)
  for (let i = 0; i < n; i++) {
    const a = i / n * Math.PI * 2 + r() * 0.5, t = 0.25 + r() * 0.55, len = 0.22 + r() * 0.16, y = 0.35 + (h - 0.35) * (0.3 + r() * 0.7)
    cyl(b, 'pflanze', Math.sin(a) * 0.05, 0.33, Math.cos(a) * 0.05, 0.008, y - 0.33, { seg8: true, rotY: a, rotX: t * 0.4 })
    kugel(b, r() < 0.5 ? 'pflanze' : 'pflanze_hell', Math.sin(a) * (0.08 + t * 0.25), y, Math.cos(a) * (0.08 + t * 0.25), len * 0.55, 0.012, len, { rotY: a, rotX: -t * 0.6, grob: true })
  }
}
function pflanzeKlein(b, x, y, z) {
  cyl(b, 'keramik', x, y, z, 0.07, 0.12, { color: 0xe6e1d6 })
  for (let i = 0; i < 6; i++) { const a = i * 1.05; kugel(b, 'pflanze', x + Math.sin(a) * 0.05, y + 0.17, z + Math.cos(a) * 0.05, 0.04, 0.008, 0.09, { rotY: a, rotX: -0.6, grob: true }) }
}
/** Bild an der Wand (Rückseite z = 0), Mitte auf Höhe y. art 0–3 = Motiv im Atlas. */
export function bild(b, { w = 0.8, h = 0.6, art = 0, y = 1.55, rahmen = 'lack_schwarz' } = {}) {
  box(b, rahmen, 0, y - h / 2, 0.015, w, h, 0.03)
  const g = new THREE.PlaneGeometry(w - 0.08, h - 0.08), uv = g.attributes.uv
  const ox = (art % 2) * 0.5, oy = 0.5 - Math.floor(art / 2) * 0.5
  for (let i = 0; i < uv.count; i++) uv.setXY(i, ox + uv.getX(i) * 0.5, oy + uv.getY(i) * 0.5)
  b.geo('bild', g, M4(0, y, 0.0315))
}
export function heizkoerper(b, { w = 1.0, h = 0.55 } = {}) {
  box(b, 'lack_weiss', 0, 0.15, 0.06, w, h, 0.05)
  for (let x = -w / 2 + 0.04; x < w / 2 - 0.02; x += 0.05) box(b, 'lack_weiss', x, 0.16, 0.088, 0.02, h - 0.02, 0.008)
  cyl(b, 'chrom', w / 2 + 0.03, 0.14, 0.06, 0.018, 0.08); cyl(b, 'lack_weiss', w / 2 + 0.03, 0.22, 0.06, 0.022, 0.06)
}

// ---------- Schlafen ----------
export function bett(b, { w = 1.8, l = 2.05, decke = 'decke_bett', holz = 'holz_mittel', kopf = 'stoff_grau', seed = 7 } = {}) {
  const r = seeded(seed)
  box(b, holz, 0, 0.06, l / 2 + 0.03, w + 0.08, 0.26, l + 0.04)
  for (const sx of [-1, 1]) for (const sz of [0.05, l]) box(b, holz, sx * (w / 2 - 0.02), 0, sz, 0.06, 0.06, 0.06)
  rbox(b, kopf, 0, 0.25, 0.05, w + 0.1, 0.85, 0.1, 0.04)                          // Kopfteil gepolstert
  rbox(b, 'bettwaesche', 0, 0.3, l / 2 + 0.06, w - 0.02, 0.2, l - 0.04, 0.05)     // Matratze
  const fold = 0.5 + r() * 0.15
  rbox(b, decke, 0, 0.47, l / 2 + fold / 2 + 0.06, w + 0.02, 0.09, l - fold, 0.04) // Bettdecke
  rbox(b, decke, 0, 0.52, fold + 0.1, w - 0.04, 0.05, 0.26, 0.025, { rotX: 0.05 }) // Umschlag
  const nk = w > 1.2 ? 2 : 1
  for (let i = 0; i < nk; i++) rbox(b, 'bettwaesche', nk === 1 ? 0 : (i - 0.5) * w * 0.5, 0.5, 0.33, Math.min(0.7, w / nk - 0.1), 0.16, 0.42, 0.07, { rotX: -0.25 + r() * 0.1, rotY: (r() - 0.5) * 0.15 })
  if (r() < 0.6) rbox(b, 'stoff_beige', 0, 0.5, l - 0.25, w + 0.04, 0.03, 0.45, 0.012)
}
export function nachttisch(b, { lampe = true, seed = 8 } = {}) {
  const r = seeded(seed)
  box(b, 'holz_mittel', 0, 0, 0.2, 0.45, 0.5, 0.4); box(b, 'holz_hell', 0, 0.3, 0.405, 0.42, 0.17, 0.012); griff(b, 0, 0.39, 0.41, 0.1)
  if (lampe) tischlampe(b, -0.08, 0.5, 0.18)
  if (r() < 0.7) box(b, 'buch', 0.1, 0.5, 0.25, 0.15, 0.03, 0.21, { rotY: 0.3, color: r.pick(BUCH) })
}
export function kleiderschrank(b, { w = 1.8, h = 2.2, farbe = 'lack_weiss' } = {}) {
  box(b, farbe, 0, 0.08, 0.3, w, h - 0.08, 0.6); box(b, 'kunststoff', 0, 0, 0.32, w - 0.04, 0.08, 0.54)
  const n = Math.max(2, Math.round(w / 0.5))
  for (let i = 0; i < n; i++) {
    const x = -w / 2 + w * (i + 0.5) / n
    box(b, farbe, x, 0.09, 0.607, w / n - 0.006, h - 0.1, 0.018)
    griff(b, x + (i % 2 ? -1 : 1) * (w / n / 2 - 0.05), 1.12, 0.615, 0.35, true)
  }
}
export function kommode(b, { w = 1.2, farbe = 'holz_mittel', seed = 9 } = {}) {
  const r = seeded(seed)
  box(b, farbe, 0, 0.1, 0.22, w, 0.74, 0.45)
  for (const sx of [-1, 1]) box(b, 'metall_schwarz', sx * (w / 2 - 0.06), 0, 0.22, 0.03, 0.1, 0.4)
  for (let i = 0; i < 3; i++) { const y = 0.13 + i * 0.235; box(b, 'holz_hell', 0, y, 0.448, w - 0.03, 0.225, 0.012); griff(b, 0, y + 0.112, 0.455, 0.22) }
  if (r() < 0.8) bildAufsteller(b, -w / 4, 0.84, 0.2, r.int(0, 3))
  if (r() < 0.7) cyl(b, 'keramik', w / 4, 0.84, 0.22, 0.06, 0.24, { color: r.pick([0x3a5d6e, 0xc9b9a0, 0x6e3a3a]) })
}
function bildAufsteller(b, x, y, z, art) {
  b.at(x, y, z, 0.25, () => { box(b, 'holz_dunkel', 0, 0, 0, 0.2, 0.26, 0.02, { rotX: -0.12 }); box(b, 'holz_dunkel', 0, 0, -0.06, 0.03, 0.2, 0.02, { rotX: 0.4 })
    const g = new THREE.PlaneGeometry(0.16, 0.22), uv = g.attributes.uv, ox = (art % 2) * 0.5, oy = 0.5 - Math.floor(art / 2) * 0.5
    for (let i = 0; i < uv.count; i++) uv.setXY(i, ox + uv.getX(i) * 0.5, oy + uv.getY(i) * 0.5)
    b.geo('bild', g, M4(0, 0.13, 0.012, 1, 1, 1, 0, -0.12)) })
}

// ---------- Arbeiten / Kinder ----------
export function schreibtisch(b, { w = 1.4, d = 0.7, seed = 10 } = {}) {
  const r = seeded(seed)
  box(b, 'eiche', 0, 0.72, d / 2, w, 0.03, d)
  for (const sx of [-1, 1]) { box(b, 'metall_schwarz', sx * (w / 2 - 0.06), 0, d / 2, 0.04, 0.72, d - 0.08); box(b, 'metall_schwarz', sx * (w / 2 - 0.06), 0, d / 2, 0.06, 0.03, d - 0.06) }
  box(b, 'kunststoff', 0, 0.75, 0.15, 0.25, 0.01, 0.18); box(b, 'kunststoff', 0, 0.75, 0.12, 0.05, 0.35, 0.03)
  box(b, 'schwarz_glanz', 0, 0.95, 0.12, 0.62, 0.37, 0.025); box(b, 'bildschirm', 0, 0.965, 0.134, 0.59, 0.34, 0.002)
  box(b, 'kunststoff', 0, 0.75, 0.4, 0.44, 0.02, 0.14); box(b, 'kunststoff', 0.32, 0.75, 0.42, 0.06, 0.02, 0.1)
  if (r() < 0.7) { for (let i = 0; i < 3; i++) box(b, 'deko', -w / 2 + 0.2, 0.75 + i * 0.012, 0.42, 0.21, 0.01, 0.297, { rotY: (r() - 0.5) * 0.3, color: 0xf2f0ea }) }
  cyl(b, 'keramik', w / 2 - 0.2, 0.75, 0.45, 0.04, 0.1, { color: r.pick([0xffffff, 0x2a4a6a, 0xb03a2a]) })
  tischlampe(b, w / 2 - 0.15, 0.75, 0.15)
  b.at(0.05, 0, d + 0.25, Math.PI + (r() - 0.5) * 0.5, () => buerostuhl(b))
}
export function buerostuhl(b) {
  for (let i = 0; i < 5; i++) { const a = i / 5 * Math.PI * 2; box(b, 'metall_schwarz', Math.sin(a) * 0.15, 0.04, Math.cos(a) * 0.15, 0.04, 0.03, 0.3, { rotY: a }); kugel(b, 'kunststoff', Math.sin(a) * 0.29, 0.03, Math.cos(a) * 0.29, 0.03, 0.03, 0.03, { grob: true }) }
  cyl(b, 'chrom', 0, 0.06, 0, 0.025, 0.36)
  rbox(b, 'stoff_grau', 0, 0.42, 0, 0.5, 0.08, 0.48, 0.03); rbox(b, 'stoff_grau', 0, 0.56, -0.23, 0.46, 0.55, 0.07, 0.03, { rotX: -0.1 })
  box(b, 'kunststoff', 0, 0.45, -0.23, 0.05, 0.2, 0.04)
}
export function spielkiste(b, { seed = 11 } = {}) {
  const r = seeded(seed)
  box(b, 'lack_blau', 0, 0, 0.2, 0.7, 0.4, 0.4); box(b, 'lack_weiss', 0, 0.4, 0.2, 0.72, 0.03, 0.42)
  for (let i = 0; i < 4; i++) box(b, 'deko', (r() - 0.5) * 0.5, 0.43, 0.2 + (r() - 0.5) * 0.2, 0.08, 0.08, 0.08, { rotY: r() * 3, color: r.pick([0xd23a2a, 0x2a6ad2, 0xe0b020, 0x3aa04a]) })
  kugel(b, 'deko', 0.5, 0.11, 0.35, 0.11, 0.11, 0.11, { color: 0xc8352a })
}

// ---------- Küche ----------
/** Küchenzeile mit Länge w (inkl. Kühlschrank am rechten Ende, wenn kuehl). */
export function kueche(b, { w = 3, front = 'lack_weiss', platte = 'arbeitsplatte', ober = true, kuehl = true, seed = 12 } = {}) {
  const r = seeded(seed)
  const kw = kuehl ? 0.62 : 0, zw = w - kw, mods = Math.max(2, Math.floor(zw / 0.6)), mw = zw / mods
  const left = -w / 2
  box(b, 'kunststoff', left + zw / 2, 0, 0.27, zw, 0.1, 0.5)                    // Sockel
  box(b, front, left + zw / 2, 0.1, 0.28, zw, 0.76, 0.56)                        // Korpus
  box(b, platte, left + zw / 2, 0.86, 0.31, zw, 0.04, 0.62)                      // Arbeitsplatte
  const sinkM = Math.min(mods - 1, 1), hobM = mods > 2 ? mods - 2 : 0
  for (let i = 0; i < mods; i++) {
    const x = left + mw * (i + 0.5)
    if (i === hobM) { // Backofen + Schubladen
      box(b, 'schwarz_glanz', x, 0.3, 0.565, mw - 0.01, 0.5, 0.012); box(b, 'metall', x, 0.13, 0.565, mw - 0.01, 0.15, 0.012); griff(b, x, 0.76, 0.57, mw * 0.7)
      box(b, 'schwarz_glanz', x, 0.9, 0.3, 0.58, 0.006, 0.52)                     // Kochfeld
      for (const [dx, dz, rr] of [[-0.14, 0.18, 0.09], [0.14, 0.18, 0.07], [-0.14, 0.42, 0.07], [0.14, 0.42, 0.1]]) ring(b, 'kunststoff', x + dx, 0.907, dz, rr)
      if (r() < 0.8) { cyl(b, 'metall', x - 0.14, 0.907, 0.18, 0.1, 0.12); cyl(b, 'metall_schwarz', x - 0.14 + 0.1, 0.99, 0.18, 0.012, 0.18, { rotZ: Math.PI / 2 }) }
    } else if (i === sinkM) {
      box(b, front, x, 0.11, 0.565, mw - 0.006, 0.74, 0.012); griff(b, x, 0.78, 0.57, mw * 0.5)
      box(b, 'metall', x, 0.9, 0.3, 0.5, 0.004, 0.44); box(b, 'metall_schwarz', x, 0.901, 0.3, 0.44, 0.002, 0.38) // Becken (vertieft wirkend)
      cyl(b, 'chrom', x, 0.9, 0.06, 0.022, 0.28); box(b, 'chrom', x, 1.15, 0.14, 0.03, 0.03, 0.18)
      if (r() < 0.7) box(b, 'deko', x + 0.32, 0.9, 0.3, 0.12, 0.06, 0.3, { color: 0x6aa0c0 })
    } else if (i % 2) { for (let k = 0; k < 3; k++) { const y = 0.12 + k * 0.245; box(b, front, x, y, 0.565, mw - 0.006, 0.235, 0.012); griff(b, x, y + 0.2, 0.57, mw * 0.5) } }
    else { box(b, front, x, 0.11, 0.565, mw - 0.006, 0.74, 0.012); griff(b, x, 0.78, 0.57, mw * 0.5) }
  }
  // Rückwand-Fliesen, Oberschränke, Dunstabzug
  box(b, 'fliesen_weiss', left + zw / 2, 0.9, 0.006, zw, 0.55, 0.012)
  if (ober) {
    for (let i = 0; i < mods; i++) {
      const x = left + mw * (i + 0.5)
      if (i === hobM) { box(b, 'metall', x, 1.55, 0.25, 0.6, 0.1, 0.5); box(b, 'metall', x, 1.65, 0.12, 0.25, 0.6, 0.24); continue }
      box(b, front, x, 1.45, 0.18, mw - 0.004, 0.72, 0.36); box(b, front, x, 1.46, 0.365, mw - 0.01, 0.7, 0.012); griff(b, x, 1.5, 0.372, mw * 0.4)
    }
    box(b, 'lampe', left + zw / 2, 1.44, 0.3, zw - 0.2, 0.01, 0.03)              // Unterbauleuchte
  }
  // Kleinkram auf der Platte
  const x0 = left + 0.25
  if (r() < 0.9) { cyl(b, 'metall', x0, 0.9, 0.2, 0.08, 0.22); box(b, 'kunststoff', x0, 1.12, 0.2, 0.06, 0.02, 0.04) }  // Wasserkocher
  if (r() < 0.8) box(b, 'holz_hell', left + zw - 0.35, 0.9, 0.3, 0.38, 0.02, 0.26, { rotY: 0.15 })
  if (r() < 0.8) { for (let i = 0; i < 3; i++) cyl(b, 'keramik', left + zw - 0.18 - i * 0.1, 0.9, 0.1, 0.045, 0.16 + i * 0.02, { color: [0xf2f2f0, 0xcfd6d8, 0x2a2a2a][i] }) }
  if (kuehl) kuehlschrank(b, { x: w / 2 - kw / 2 })
}
export function kuehlschrank(b, { x = 0, farbe = 'lack_weiss' } = {}) {
  box(b, farbe, x, 0, 0.33, 0.6, 1.86, 0.64)
  box(b, farbe, x, 0.02, 0.652, 0.594, 1.12, 0.012); box(b, farbe, x, 1.15, 0.652, 0.594, 0.7, 0.012)
  griff(b, x - 0.24, 1.25, 0.66, 0.3, true); griff(b, x - 0.24, 1.05, 0.66, 0.3, true)
  for (let i = 0; i < 3; i++) box(b, 'deko', x - 0.1 + i * 0.09, 1.5 + (i % 2) * 0.12, 0.659, 0.06, 0.06, 0.004, { color: [0xd94a2a, 0x2a7ad9, 0xe0c030][i] })
}

// ---------- Bad ----------
export function badewanne(b, { w = 1.7, d = 0.75 } = {}) {
  box(b, 'badfliesen', 0, 0, d / 2, w, 0.52, d)                                   // gefliester Wannenträger
  box(b, 'keramik', 0, 0.52, 0.04, w, 0.06, 0.08); box(b, 'keramik', 0, 0.52, d - 0.04, w, 0.06, 0.08)
  for (const sx of [-1, 1]) box(b, 'keramik', sx * (w / 2 - 0.04), 0.52, d / 2, 0.08, 0.06, d)
  box(b, 'keramik', 0, 0.42, d / 2, w - 0.16, 0.11, d - 0.16)                     // Wannenboden (innen)
  cyl(b, 'chrom', -w / 2 + 0.3, 0.6, 0.04, 0.02, 0.12); box(b, 'chrom', -w / 2 + 0.3, 0.7, 0.09, 0.03, 0.03, 0.12)
  box(b, 'chrom', w / 2 - 0.25, 0.9, 0.02, 0.03, 1.0, 0.03); cyl(b, 'chrom', w / 2 - 0.25, 1.9, 0.12, 0.1, 0.015) // Brausestange
  box(b, 'handtuch', -w / 2 + 0.12, 0.5, d - 0.02, 0.14, 0.18, 0.05)
}
export function toilette(b) {
  box(b, 'keramik', 0, 0.85, 0.01, 0.24, 0.16, 0.012)                            // Drückerplatte
  box(b, 'chrom', 0, 0.9, 0.018, 0.16, 0.06, 0.004)
  b.geo('keramik', CYL, M4(0, 0.25, 0.3, 0.18, 0.34, 0.26), { uv: 'box' })        // Keramik-Körper
  box(b, 'keramik', 0, 0.08, 0.13, 0.36, 0.34, 0.26)
  b.geo('lack_weiss', CYL, M4(0, 0.43, 0.32, 0.185, 0.025, 0.27), { uv: 'box' })  // Sitz
  b.geo('lack_weiss', CYL, M4(0, 0.6, 0.06, 0.18, 0.02, 0.24, 0, -1.45), { uv: 'box' }) // Deckel hochgeklappt
  cyl(b, 'chrom', 0.32, 0.7, 0.05, 0.012, 0.15, { rotX: Math.PI / 2 }); cyl(b, 'kunststoff_weiss', 0.32, 0.64, 0.12, 0.055, 0.11, { rotX: Math.PI / 2, rotZ: 0 })
}
export function waschtisch(b, { w = 0.8 } = {}) {
  box(b, 'holz_mittel', 0, 0.3, 0.23, w, 0.5, 0.46); box(b, 'holz_hell', 0, 0.32, 0.463, w - 0.02, 0.46, 0.012); griff(b, 0, 0.7, 0.47, 0.25)
  box(b, 'keramik', 0, 0.8, 0.24, w + 0.02, 0.06, 0.48); box(b, 'kunststoff_weiss', 0, 0.858, 0.26, w - 0.25, 0.003, 0.3)
  cyl(b, 'chrom', 0, 0.86, 0.07, 0.02, 0.18); box(b, 'chrom', 0, 1.02, 0.12, 0.025, 0.025, 0.12)
  box(b, 'spiegel', 0, 1.15, 0.012, w, 0.75, 0.02); box(b, 'lampe', 0, 1.95, 0.04, w * 0.8, 0.03, 0.05)
  cyl(b, 'keramik', w / 2 - 0.1, 0.86, 0.12, 0.035, 0.12, { color: 0x7ab0b8 })
  box(b, 'handtuch', w / 2 + 0.25, 0.75, 0.04, 0.4, 0.5, 0.04); cyl(b, 'chrom', w / 2 + 0.25, 1.25, 0.03, 0.01, 0.42, { rotZ: Math.PI / 2 })
}
export function waschmaschine(b) {
  box(b, 'kunststoff_weiss', 0, 0, 0.3, 0.6, 0.85, 0.6); cyl(b, 'schwarz_glanz', 0, 0.42, 0.6, 0.18, 0.02, { rotX: Math.PI / 2 }); ring(b, 'chrom', 0, 0.42, 0.612, 0.2)
  box(b, 'kunststoff', 0.15, 0.76, 0.6, 0.22, 0.05, 0.01)
}

// ---------- Flur / Lager ----------
export function garderobe(b, { w = 1.0, seed = 13 } = {}) {
  const r = seeded(seed)
  box(b, 'lack_weiss', 0, 0.05, 0.18, w, 0.9, 0.35); for (let i = 0; i < 2; i++) { box(b, 'lack_weiss', (i - 0.5) * w / 2, 0.08, 0.357, w / 2 - 0.008, 0.84, 0.012); griff(b, (i - 0.5) * w / 2, 0.85, 0.36, 0.12) }
  box(b, 'holz_hell', 0, 1.7, 0.02, w, 0.08, 0.04)
  for (let i = 0; i < 4; i++) { const x = -w / 2 + 0.15 + i * (w - 0.3) / 3; cyl(b, 'chrom', x, 1.72, 0.06, 0.01, 0.06, { rotX: Math.PI / 2 }); if (r() < 0.65) rbox(b, r.pick(['stoff_blau', 'stoff_grau', 'stoff_gruen', 'leder_schwarz']), x, 0.95, 0.1, 0.38, 0.75, 0.12, 0.05, { rotY: (r() - 0.5) * 0.3 }) }
  for (let i = 0; i < 2; i++) box(b, 'leder_schwarz', -0.2 + i * 0.22, 0, 0.55, 0.11, 0.09, 0.28, { rotY: (r() - 0.5) * 0.4 })
}
export function kartons(b, { seed = 14, n = 5 } = {}) {
  const r = seeded(seed); let y = 0
  for (let i = 0; i < n; i++) { const s = 0.35 + r() * 0.25; box(b, 'karton', (r() - 0.5) * 0.15, y, 0.3 + (r() - 0.5) * 0.1, s, s * 0.7, s, { rotY: (r() - 0.5) * 0.5 }); y += s * 0.7; if (y > 1.3) break }
}
export function regalMetall(b, { w = 1.0, seed = 15 } = {}) {
  const r = seeded(seed)
  for (const sx of [-1, 1]) for (const sz of [0.03, 0.42]) box(b, 'zink', sx * (w / 2 - 0.02), 0, sz, 0.03, 1.9, 0.03)
  for (let i = 0; i < 5; i++) {
    const y = 0.1 + i * 0.44; box(b, 'zink', 0, y, 0.225, w, 0.02, 0.45)
    if (i < 4) for (let k = 0; k < 2; k++) if (r() < 0.75) box(b, r() < 0.6 ? 'karton' : 'deko', -w / 4 + k * w / 2, y + 0.02, 0.22, w / 2 - 0.06, 0.2 + r() * 0.15, 0.38, { color: r.pick([0x3a5a8a, 0xc8c0b0, 0x8a3a2a]) })
  }
}

// ---------- Katalog: einzeln als THREE.Group ----------
const KATALOG = { sofa, sessel, couchtisch, esstisch, stuhl, tvboard, regal, stehlampe, deckenlampe, teppich, pflanze, bild, heizkoerper, bett, nachttisch, kleiderschrank, kommode, schreibtisch, buerostuhl, spielkiste, kueche, kuehlschrank, badewanne, toilette, waschtisch, waschmaschine, garderobe, kartons, regalMetall,
  tischlampe: (b, o = {}) => tischlampe(b, 0, o.y || 0, 0) }
/** Mesh-Gruppe aus einer Batch (ein Mesh je Material). */
export function batchGroup(batch, { tier = 'medium', name = 'bau' } = {}) {
  const g = new THREE.Group(); g.name = name
  for (const [key, geo] of batch.geometries()) g.add(bauMesh(key, geo, { tier }))
  return g
}
/** moebel.<name>(opts) → THREE.Group (Ursprung am Boden, vorne +z). moebel.liste = alle Namen. */
export const moebel = Object.fromEntries(Object.entries(KATALOG).map(([k, fn]) => [k, (opts = {}) => { const b = new Batch(); fn(b, opts); return batchGroup(b, { tier: opts.tier, name: 'moebel-' + k }) }]))
moebel.liste = Object.keys(KATALOG)
moebel.zeichnen = KATALOG // Rohform: (batch, opts) – für eigene Sammel-Geometrie
