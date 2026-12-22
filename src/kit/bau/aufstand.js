// Bau-Kit: Straßenkampf im Viertel. Auf der einen Seite die Sperren des KORDON (erfundene Sonderpolizei eines erfundenen
// Regimes), auf der anderen die Barrikaden der Bewohner. Alles gerechnet, ohne Vorbild; Marken aus zeichenAtlas() (spuren.js).
//
//   szene(name, { tier, seed, … }) → { b (Batch), colliders, hindernisse, feuer, rauch, lichter, kegel }   Ursprung in der Mitte, vorne = +z
//     'posten'   Kontrollposten: Schranke, Wachhäuschen, Gitter, Streifenwagen, Flutlicht   (breite = Fahrbahn)
//     'gekippt'  umgestürzter Mannschaftswagen, ausgebrannt und bemalt
//     'turm'     Turm der Bewohner: Reifenring, Möbel, Mast mit Banner
//     'wand'     Wand der Namen: Zettel, Kerzen, Blumen, großes Wandbild
//     'sprecher' Lautsprecherturm mit Lagetisch und Funk des KORDON
//     'bus'      quer stehender Linienbus als Barrikade
//     'barrikade' große Straßenbarrikade (breite), 'gitter' Gitterreihe (n), 'flutlicht', 'streife', 'transporter'
import * as THREE from 'three/webgpu'
import { Batch, Colliders, seeded } from './geo.js'
import { flaeche as roh, stange, sandsaecke, betonsperre, fass, brocken, wandFleck, bodenFleck } from './krieg.js'
import { zeichen as zeichenFeld } from './spuren.js'
import { aufdruck, bus, flaeche, KORDON, mannschaftswagen, streifenwagen } from './wagen.js'

const T = 'auto_teile', HOLZ = [0x8f7a5e, 0xa08a6a, 0x776550, 0x9c8160], ROT = 0x8e2f24, HELL = 0xd9d2bd
const M = (x, y, z, ry = 0, rx = 0, rz = 0, sx = 1, sy = 1, sz = 1) => new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')), new THREE.Vector3(sx, sy, sz))
const REIF = new THREE.TorusGeometry(0.25, 0.1, 6, 12), REIF_GROB = new THREE.TorusGeometry(0.25, 0.1, 4, 7), ZYL = new THREE.CylinderGeometry(1, 1, 1, 10)

/** Bühne: zeichnet und sammelt Kollision, Feuer, Licht im selben (verschachtelten) Koordinatensystem */
class Buehne {
  constructor(o) { this.b = o.batch || new Batch(); this.b.remap = { auto_lack: 'auto_lack_vc' }; this.b.grob = o.tier === 'low'; this.r = seeded(o.seed ?? 5); this.cs = new Colliders(); this.hindernisse = []; this.feuer = []; this.rauch = []; this.lichter = []; this.kegel = []; this.yaw = o.yaw || 0; this.o = o }
  auf(x, z, yaw, fn) { const y0 = this.yaw; this.yaw += yaw; this.b.at(x, 0, z, yaw, () => fn(this)); this.yaw = y0; return this }
  pt(x, y, z) { const p = new THREE.Vector3(x, y, z).applyMatrix4(this.b.m); return [p.x, p.y, p.z] }
  kasten(x, y, z, w, h, d, tag = 'barrikade', yaw = 0) { const p = this.pt(x, y, z); this.cs.box(p, [w, h, d], this.yaw + yaw, tag); if (y - h / 2 < 1.2) this.hindernisse.push({ x: p[0], z: p[2], yaw: this.yaw + yaw, w, l: d }) }
  brand(x, y, z, g = 1, rauch = true) { const p = this.pt(x, y, z), r = this.r; for (let i = 0; i < 3; i++) this.feuer.push({ x: p[0] + (r() - 0.5) * 0.6 * g, y: p[1] - 0.05, z: p[2] + (r() - 0.5) * 0.6 * g, w: (0.9 + r() * 0.5) * g, h: (1.15 + r() * 0.8) * g, s: r(), k: 1 }); if (rauch) this.rauch.push({ x: p[0], y: p[1] + 0.5, z: p[2], w: 5.5 * g, h: 17 * g, s: r(), k: 0.72 }); this.licht(x, y + 0.9, z, 0xff8238, 17, { feuer: r() * 40 }) }
  licht(x, y, z, color, distance, extra = {}) { this.lichter.push({ pos: this.pt(x, y, z), color, distance, ...extra }) }
}

// ---------- Teile des KORDON ----------
function gitter(S, w = 2.3, umgekippt = false) { // Absperrgitter mit Blechschild
  const b = S.b, h = 1.1; b.push(umgekippt ? M(0, 0.06, 0, 0, Math.PI / 2 - 0.05) : M(0, 0, 0)); const K = 'zaun'
  for (const s of [-1, 1]) { b.box(K, [s * w / 2, h / 2, 0], [0.04, h, 0.04]); if (!umgekippt) b.box(K, [s * (w / 2 - 0.3), 0.03, 0], [0.05, 0.05, 0.62]) }
  for (const y of [0.14, h]) b.box(K, [0, y, 0], [w, 0.04, 0.04]); if (!b.grob) for (let x = -w / 2 + 0.14; x < w / 2 - 0.05; x += 0.14) b.box({ px: K, nx: K, pz: K, nz: K }, [x, h / 2 + 0.06, 0], [0.018, h - 0.16, 0.018])
  b.box(T, [0, 0.76, 0.03], [w * 0.72, 0.42, 0.015], { color: KORDON.weiss }); aufdruck(b, 'sperrzone', [0, 0.82, 0.041], [1, 0, 0], [0, 1, 0], w * 0.64, 0.24, KORDON.blau, [0, 0, 1]); aufdruck(b, 'schraffe', [0, 0.61, 0.041], [1, 0, 0], [0, 1, 0], w * 0.7, 0.1, KORDON.gelb, [0, 0, 1])
  b.pop(); if (!umgekippt) S.kasten(0, 0.6, 0, w, 1.2, 0.12, 'zaun')
}
function flutlicht(S, { hoehe = 4.2, neig = 0.42, an = true, kegel = 13 } = {}) { // Mast auf Anhänger mit Aggregat, vier Strahler nach +z
  const b = S.b, g = b.grob
  b.box(T, [0, 0.55, -0.1], [1.0, 0.62, 1.3], { color: 0xb5a63c }); b.box(T, [0, 0.9, -0.1], [0.9, 0.08, 1.2], { color: 0x2a2b2c }); b.box('zaun', [0, 0.3, 0], [1.1, 0.08, 1.7])
  if (!g) { for (let i = 0; i < 6; i++) b.box({ px: T, nx: T }, [0, 0.4 + i * 0.06, 0.1], [1.006, 0.02, 0.6], { color: 0x4a4420 }); aufdruck(b, 'k7', [0.504, 0.6, -0.5], [0, 0, -1], [0, 1, 0], 0.4, 0.26, 0x22242a, [1, 0, 0]) }
  for (const s of [-1, 1]) { b.geo(T, ZYL, M(s * 0.56, 0.24, -0.1, 0, 0, Math.PI / 2, 0.24, 0.14, 0.24), { uv: 'box', color: 0x151515 }); for (const t of [-1, 1]) stange(b, 'zaun', [s * 0.4, 0.3, t * 0.6], [s * 0.85, 0.02, t * 0.95], 0.025, 0.025, 4) }
  stange(b, 'zaun', [0, 0.9, 0.1], [0, hoehe, 0.1], 0.05, 0.035, 6); b.box('zaun', [0, hoehe - 0.05, 0.12], [1.5, 0.06, 0.06])
  for (const x of [-0.55, 0.55]) for (const y of [-0.24, 0.24]) { b.push(M(x, hoehe + y, 0.24, 0, neig)); b.box(T, [0, 0, 0], [0.5, 0.38, 0.12], { color: 0x2c2e30 }); b.box({ pz: an ? 'flutlicht' : 'glas_dunkel' }, [0, 0, 0.065], [0.44, 0.32, 0.006]); b.pop() }
  if (an) { const p = S.pt(0, hoehe, 0.35), z = S.pt(0, hoehe - Math.sin(neig) * kegel, 0.35 + Math.cos(neig) * kegel); S.kegel.push({ p, z, r: kegel * 0.36 }); S.licht(0, hoehe - 1.1, 4.4, 0xe6eeff, 26, { flut: true }) }
  S.kasten(0, 0.5, -0.05, 1.2, 1.0, 1.7, 'wagen')
}
const wagenKasten = S => { S.kasten(0, 0.46, 0, 1.8, 0.92, 4.4, 'wagen'); S.kasten(0, 1.18, 0.1, 1.58, 0.52, 2.66, 'wagen') }
function streife(S, { an = true, schuss = false } = {}) { streifenwagen(S.b, { an, schuss: schuss ? S.r : null }); if (an) S.licht(0, 1.9, 0.1, 0x5a8cff, 13, { blink: true }); wagenKasten(S) }
function transporter(S, o = {}) { mannschaftswagen(S.b, { r: S.r, ...o }); if (o.an) S.licht(0, 3.0, 0.7, 0x5a8cff, 14, { blink: true }); S.kasten(0, 1.25, -0.45, 2.1, 2.5, 4.4, 'wagen'); S.kasten(0, 0.62, 2.2, 2.0, 1.24, 1.0, 'wagen') }
function haeuschen(S) { // Wachhäuschen
  const b = S.b, w = 1.7, h = 2.45, W = 'rollladen'; b.box(T, [0, 0.06, 0], [w + 0.2, 0.12, w + 0.2], { color: 0x5c5e5c })
  for (const s of [-1, 1]) { b.box(T, [s * w / 2, 0.62, 0], [0.07, 1.04, w], { color: KORDON.blau }); b.box(T, [0, 0.62, s * w / 2], [s > 0 ? w : 0.5, 1.04, 0.07], { color: KORDON.blau }) }
  for (const x of [-1, 1]) for (const z of [-1, 1]) b.box(T, [x * w / 2, h / 2, z * w / 2], [0.1, h, 0.1], { color: KORDON.weiss })
  b.box(T, [0, h + 0.05, 0], [w + 0.5, 0.12, w + 0.5], { color: 0x3a3d42 }); b.box(T, [0, h - 0.14, 0], [w + 0.12, 0.24, w + 0.12], { color: KORDON.weiss }); void W
  for (const s of [-1, 1]) aufdruck(b, 'kontrolle', [0, h - 0.14, s * (w / 2 + 0.066)], [s, 0, 0], [0, 1, 0], 1.5, 0.2, KORDON.blau, [0, 0, s])
  b.box('glas_dunkel', [0, 1.55, w / 2], [w - 0.12, 0.78, 0.02]); wandFleck(b, 'garbe1', 0.2, 0.7, w / 2 + 0.04, 1.2, 0.9, 0x0f0e0d); b.box(T, [0, 1.12, 0.35], [w - 0.2, 0.05, 0.5], { color: 0x6a5a48 }); b.box({ ny: 'flutlicht' }, [0, h - 0.27, 0], [0.7, 0.01, 0.12])
  aufdruck(b, 'ring', [w / 2 + 0.038, 0.66, 0], [0, 0, -1], [0, 1, 0], 0.7, 0.7, KORDON.weiss, [1, 0, 0]); aufdruck(b, 'ring', [-w / 2 - 0.038, 0.66, 0], [0, 0, 1], [0, 1, 0], 0.7, 0.7, KORDON.weiss, [-1, 0, 0])
  S.kasten(0, h / 2, 0, w, h, w, 'wagen')
}
function schranke(S, w, zu = 0) { // Schlagbaum: Drehpunkt bei x = 0, Baum nach +x; zu = Neigung (0 = waagrecht)
  const b = S.b; b.box(T, [0, 0.55, 0], [0.3, 1.1, 0.34], { color: 0xc9b43a }); b.box(T, [-0.45, 1.0, 0], [0.5, 0.3, 0.24], { color: 0x33363a })
  const n = Math.round(w / 0.5); b.push(M(0, 1.0, 0, 0, 0, zu)); for (let i = 0; i < n; i++) b.box(T, [0.2 + (i + 0.5) * w / n, 0, 0], [w / n, 0.1, 0.07], { color: i % 2 ? 0xb8371f : KORDON.weiss }); b.pop()
  S.kasten(0, 0.55, 0, 0.4, 1.1, 0.4, 'mast')
}
function kegelhut(b, x, z, um = false) { b.push(um ? M(x, 0.13, z, x * 3, Math.PI / 2) : M(x, 0, z)); b.geo(T, KEGEL, M(0, 0.26, 0, 0, 0, 0, 0.14, 0.5, 0.14), { uv: 'box', color: 0xd8541e }); b.geo(T, KEGEL, M(0, 0.3, 0, 0, 0, 0, 0.112, 0.14, 0.112), { uv: 'box', color: 0xe6e4da }); b.box(T, [0, 0.015, 0], [0.34, 0.03, 0.34], { color: 0x1c1c1d }); b.pop() }
const KEGEL = new THREE.CylinderGeometry(0.22, 1, 1, 9, 1, true)

// ---------- Teile der Bewohner ----------
const reif = (b, x, y, z, ry = 0, rx = Math.PI / 2, s = 1.15) => b.geo(T, b.grob ? REIF_GROB : REIF, M(x, y, z, ry, rx, 0, s, s, s), { uv: 'box', color: 0x17171a })
function reifenstapel(b, r, x, z, n) { for (let i = 0; i < n; i++) reif(b, x + (r() - 0.5) * 0.12, 0.12 + i * 0.21, z + (r() - 0.5) * 0.12, r() * 6, Math.PI / 2 + (r() - 0.5) * 0.14) }
function palette(b, r, m) { b.push(m); const f = r.pick(HOLZ); for (let i = 0; i < 7; i++) b.box('bretter', [-0.52 + i * 0.173, 0, 0.06], [0.12, 1.2, 0.022], { color: r() < 0.3 ? 0x6d5c47 : f }); for (const y of [-0.5, 0, 0.5]) b.box('bretter', [0, y, 0], [1.2, 0.1, 0.09], { color: 0x86725a }); if (!b.grob) for (let i = 0; i < 3; i++) b.box('bretter', [-0.5 + i * 0.5, 0, -0.06], [0.12, 1.2, 0.022], { color: f }); b.pop() }
const MOEBEL = {
  schrank(b, r, c = 0x6b4f38) { b.box('bretter', [0, 0, 0], [1.1, 1.9, 0.55], { color: c }); for (const s of [-1, 1]) { b.box('bretter', [s * 0.27, 0, 0.285], [0.5, 1.8, 0.03], { color: 0x7d5f45 }); b.box(T, [s * 0.06, 0, 0.31], [0.02, 0.2, 0.02], { color: 0xb8a070 }) } },
  sofa(b, r, c = 0x6e3b32) { b.box('sandsack', [0, -0.12, 0], [1.9, 0.36, 0.8], { color: c }); b.box('sandsack', [0, 0.24, -0.32], [1.9, 0.6, 0.2], { color: c }); for (const s of [-1, 1]) { b.box('sandsack', [s * 0.9, 0.08, 0.02], [0.2, 0.5, 0.8], { color: c }); b.box('sandsack', [s * 0.42, 0.1, 0.06], [0.8, 0.14, 0.62], { color: 0x82493d }) } },
  matratze(b, r) { b.box('sandsack', [0, 0, 0], [0.95, 1.95, 0.2], { color: 0xb9b2a0 }); for (let i = 0; i < 5; i++) b.box({ pz: 'sandsack', nz: 'sandsack' }, [0, -0.8 + i * 0.4, 0], [0.95, 0.05, 0.206], { color: 0x6d7f94 }) },
  tisch(b, r) { b.box('bretter', [0, 0, 0], [1.5, 0.05, 0.85], { color: 0x8a6b4a }); for (const s of [-1, 1]) for (const t of [-1, 1]) b.box('bretter', [s * 0.68, -0.36, t * 0.36], [0.07, 0.7, 0.07], { color: 0x775a3e }) },
  stuhl(b, r) { b.box('bretter', [0, 0, 0], [0.42, 0.04, 0.42], { color: 0x9a7a52 }); for (const s of [-1, 1]) { b.box('bretter', [s * 0.18, -0.22, 0.18], [0.04, 0.44, 0.04], { color: 0x8a6b46 }); b.box('bretter', [s * 0.18, 0.05, -0.18], [0.04, 0.96, 0.04], { color: 0x8a6b46 }) } b.box('bretter', [0, 0.42, -0.18], [0.36, 0.16, 0.03], { color: 0x9a7a52 }) },
  kuehlschrank(b, r) { b.box(T, [0, 0, 0], [0.62, 1.6, 0.6], { color: 0xc9cbc4 }); b.box(T, [0, 0.35, 0.305], [0.6, 0.01, 0.01], { color: 0x4a4a48 }); b.box(T, [0.24, 0.05, 0.325], [0.03, 0.4, 0.03], { color: 0x55585a }); if (!b.grob) wandFleck(b, 'garbe2', 0, -0.2, 0.31, 0.7, 0.8, 0x141210) },
  tuer(b, r) { b.box('bretter', [0, 0, 0], [0.86, 1.98, 0.05], { color: r.pick([0x4f6b62, 0x7a4a36, 0x8b8a7c]) }); for (const y of [-0.45, 0.45]) b.box('bretter', [0, y, 0.03], [0.6, 0.68, 0.015], { color: 0x5b5a50 }); b.box(T, [0.36, -0.03, 0.05], [0.1, 0.03, 0.05], { color: 0xb0a88c }) },
  wagen(b) { // Einkaufswagen
    for (const y of [0.45, 0.62, 0.8, 0.98]) for (const s of [-1, 1]) { b.box('zaun', [s * 0.27, y, 0], [0.015, 0.015, 0.8]); b.box('zaun', [0, y, s * 0.4], [0.54, 0.015, 0.015]) } for (let i = 0; i < 6; i++) for (const s of [-1, 1]) b.box('zaun', [s * 0.27, 0.7, -0.4 + i * 0.16], [0.012, 0.56, 0.012])
    b.box('zaun', [0, 0.44, 0], [0.52, 0.02, 0.78]); for (const s of [-1, 1]) for (const t of [-1, 1]) b.box(T, [s * 0.24, 0.08, t * 0.34], [0.04, 0.13, 0.13], { color: 0x18181a }); b.box(T, [0, 1.06, -0.46], [0.56, 0.035, 0.035], { color: ROT }) },
}
const setze = (b, r, art, m, ...a) => { b.push(m); MOEBEL[art](b, r, ...a); b.pop() }
// Tuch zwischen zwei Punkten mit Schrift (hängt durch, weht nicht: Schrift und Tuch bleiben deckungsgleich)
export function banner(b, p, q, h, name, tuch = HELL, farbe = 0x7a1f16) {
  const n = b.grob ? 4 : 10, dx = q[0] - p[0], dz = q[2] - p[2], L = Math.hypot(dx, dz), nx = -dz / L, nz = dx / L, pt = (u, v, o = 0) => { const s = Math.sin(u * Math.PI), f = Math.sin(u * 19) * 0.05 * v; return [p[0] + dx * u + nx * (f + o), p[1] + (q[1] - p[1]) * u - s * 0.24 - v * h * (1 + 0.04 * Math.sin(u * 11)), p[2] + dz * u + nz * (f + o)] }
  const [u0, v0, u1, v1] = zeichenFeld(name)
  for (let i = 0; i < n; i++) for (let j = 0; j < 2; j++) {
    const a = i / n, c = (i + 1) / n, v = j / 2, w = (j + 1) / 2
    for (const s of [1, -1]) {
      if (s > 0) roh(b, 'papier', [pt(a, w), pt(c, w), pt(c, v), pt(a, v)], { color: new THREE.Color(tuch).multiplyScalar(1 - 0.16 * ((i + j) % 2)).getHex() })
      const U = t => s > 0 ? u0 + (u1 - u0) * Math.max(0, Math.min(1, (t - 0.05) / 0.9)) : u0 + (u1 - u0) * Math.max(0, Math.min(1, (0.95 - t) / 0.9)), V = t => v1 - (v1 - v0) * t
      if (a >= 0.0) roh(b, 'zeichen', s > 0 ? [pt(a, w, 0.02), pt(c, w, 0.02), pt(c, v, 0.02), pt(a, v, 0.02)] : [pt(c, w, -0.02), pt(a, w, -0.02), pt(a, v, -0.02), pt(c, v, -0.02)], { uvs: s > 0 ? [[U(a), V(w)], [U(c), V(w)], [U(c), V(v)], [U(a), V(v)]] : [[U(c), V(w)], [U(a), V(w)], [U(a), V(v)], [U(c), V(v)]], color: farbe })
    }
  }
  for (const [e, u] of [[p, 0], [q, 1]]) { const o = pt(u, 1); stange(b, 'metall_schwarz', e, o, 0.02, 0.02, 4) }
}

function haufen(S, w, d, h, dicht = 1) { // Barrikaden-Kern: Paletten und Möbel ineinander verkeilt, Reifen davor
  const { b, r } = S, n = Math.round(w / 1.15), arten = ['schrank', 'matratze', 'tuer', 'sofa', 'kuehlschrank', 'tisch', 'stuhl', 'wagen', 'stuhl']
  for (let i = 0; i < n; i++) {
    const x = -w / 2 + (i + 0.5) * w / n, s = i % 2 ? 1 : -1
    palette(b, r, M(x, 0.58, s * 0.18, (r() - 0.5) * 0.3, s * -0.22, (r() - 0.5) * 0.16)); if (r() < 0.8 * dicht) palette(b, r, M(x + 0.2, 0.62, -s * 0.24, Math.PI + (r() - 0.5) * 0.4, -s * 0.25, (r() - 0.5) * 0.3))
    if (h > 1.4) { const a = arten[(i * 5 + Math.floor(r() * 3)) % arten.length], hoch = a === 'schrank' || a === 'matratze' || a === 'tuer' || a === 'kuehlschrank'; setze(b, r, a, M(x + (r() - 0.5) * 0.5, hoch ? 1.05 + r() * 0.35 : 1.25 + r() * 0.3, (r() - 0.5) * d * 0.4, (r() - 0.5) * 1.4, (r() - 0.5) * 0.5, hoch ? (r() - 0.5) * 1.3 + (r() < 0.4 ? 1.4 : 0) : (r() - 0.5) * 0.9)) }
    if (r() < 0.75) reifenstapel(b, r, x + (r() - 0.5) * 0.4, (r() < 0.5 ? -1 : 1) * d * 0.5, 1 + r.int(1, 3))
  }
  for (let i = 0; i < n * 1.5; i++) { const x = (r() - 0.5) * w; b.box('bretter', [x, 0.7 + r() * (h - 0.7), (r() - 0.5) * d * 0.6], [0.14, 1.6 + r() * 1.2, 0.04], { rotZ: (r() - 0.5) * 2.4, rotY: (r() - 0.5) * 0.9, rotX: (r() - 0.5) * 0.6, color: r.pick(HOLZ) }) }
  for (let i = 0; i < (b.grob ? 4 : 26); i++) brocken(b, r, (r() - 0.5) * (w + 1), 0, (r() - 0.5) * (d + 1.8), 0.05 + r() * 0.13)
}
const zettel = (b, r, x, y, z, w = 0.21, h = 0.29) => { const d = (r() - 0.5) * 0.24, P = [[-w / 2, -h / 2], [w / 2, -h / 2], [w / 2, h / 2], [-w / 2, h / 2]].map(([p, q]) => [x + p - q * d, y + q + p * d, z + (q < 0 ? 0.012 : 0)]); flaeche(b, 'papier', P, { n: [0, 0, 1], color: r.pick([0xd8d2c0, 0xc9c0a8, 0xe0dccf, 0xb9b39f]) }) }

const SZENEN = {
  gitter(S) { const n = S.o.n ?? 3; for (let i = 0; i < n; i++) S.auf((i - (n - 1) / 2) * 2.38, 0, (S.r() - 0.5) * 0.12, s => gitter(s, 2.3, S.r() < (S.o.um ?? 0))) },
  flutlicht(S) { flutlicht(S, S.o) },
  streife(S) { streife(S, S.o) },
  transporter(S) { transporter(S, S.o) },
  barrikade(S) { const w = S.o.breite ?? 6, h = S.o.hoehe ?? 1.9; haufen(S, w, 1.1, h); S.kasten(0, h * 0.42, 0, w, h * 0.84, 1.15, 'barrikade'); if (S.o.brand !== false) S.brand(w * 0.36, 0.7, 0.3, 0.8); if (S.o.banner) banner(S.b, [-w / 2, h + 1.7, 0], [w / 2, h + 1.7, 0], 0.95, S.o.banner), [-1, 1].forEach(s => stange(S.b, 'bretter', [s * w / 2, 0, 0], [s * w / 2, h + 1.9, 0], 0.05, 0.04, 5, 0x7d6a50)) },

  // Kontrollposten quer zur Straße; der KORDON schaut nach +z. breite = Fahrbahn; frei = Durchgang für Fußgänger rechts
  posten(S) {
    const w = S.o.breite ?? 11, h = w / 2, { b, r } = S
    S.auf(-h + 1.2, -0.4, 0, haeuschen); S.auf(-h + 2.45, 0.25, 0, s => schranke(s, 3.7, S.o.zu ?? 0.0)); S.kasten(-h + 4.5, 1.0, 0.25, 3.8, 0.16, 0.12, 'zaun')
    b.box(T, [-h + 6.3, 0.5, 0.25], [0.12, 1.0, 0.12], { color: 0x33363a })
    S.auf(h - 1.5, 0.3, -0.16, s => gitter(s)); S.auf(-h + 1.4, 1.5, 0.1, s => { sandsaecke(b, 2.2, 1.05, 31, 0.5, b.grob); s.kasten(0, 0.52, 0, 2.2, 1.05, 0.5, 'sandsack') })
    S.auf(h - 1.7, -3.6, 0.42, s => streife(s, { an: true }))
    if (S.o.licht !== false) S.auf(-h + 1.2, -3.2, 0.16, s => flutlicht(s))
    for (const [x, z, u] of [[-h + 3.2, 1.9], [-h + 4.4, 2.2], [-h + 5.6, 2.0, 1], [h - 3.4, 1.6]]) kegelhut(b, x, z, u)
    for (let i = 0; i < 5; i++) bodenFleck(b, i % 2 ? 'reifen' : 'staub', (r() - 0.5) * w * 0.7, 0.012 + i * 0.001, (r() - 0.5) * 6, 2, 4, 0x15130f, r() * 3)
    aufdruck(b, 'halt', [-h + 4.4, 0.02, 4.0], [1, 0, 0], [0, 0, -1], 3.0, 1.5, 0xc9c4b2, [0, 1, 0])
  },
  // Mannschaftswagen auf der Seite: Dach zeigt nach +z, die Unterseite nach −z
  gekippt(S) {
    const { b, r } = S; b.push(M(0, 1.06, 0, -Math.PI / 2, 0, 0)); b.push(M(-0.95, 0, 0)); b.push(new THREE.Matrix4().makeRotationZ(-Math.PI / 2)); mannschaftswagen(b, { brand: true, r }); b.pop(); b.pop(); b.pop()
    S.kasten(0.25, 1.05, 0.3, 5.1, 2.1, 2.45, 'wagen')
    // Zeichen der Bewohner quer über das Dach
    aufdruck(b, 'giebel', [1.7, 1.1, 1.63], [1, 0, 0], [0, 1, 0], 1.75, 1.75, HELL, [0, 0, 1]); aufdruck(b, 'nein', [-0.2, 1.15, 1.63], [0.995, 0.09, 0], [-0.09, 0.995, 0], 1.9, 0.62, 0xb8402c, [0, 0, 1])
    for (let i = 0; i < 3; i++) reifenstapel(b, r, -2.5 + i * 2.3, 2.2 + r() * 0.4, 1 + r.int(1, 2)); palette(b, r, M(-2.95, 0.6, 1.3, 0.5, -0.3, 0.1)); palette(b, r, M(3.35, 0.55, 0.5, -0.9, -0.35, -0.1)); S.kasten(-2.9, 0.55, 1.2, 1.0, 1.1, 0.6)
    bodenFleck(b, 'brand1', 0, 0.013, 0.4, 8, 6.5, 0x0d0b0a); bodenFleck(b, 'brand2', 1.5, 0.014, 2.6, 4, 4, 0x14110f); bodenFleck(b, 'oel', -1.4, 0.015, 2.9, 2.6, 2, 0x0c0b0b)
    for (let i = 0; i < (b.grob ? 6 : 34); i++) brocken(b, r, (r() - 0.5) * 8, 0, 0.4 + (r() - 0.3) * 5, 0.03 + r() * 0.09, r() < 0.5 ? 0x2c2825 : undefined)
    S.brand(1.9, 1.2, -1.15, 1.25); S.brand(-3.0, 0.75, 0.9, 0.75, false); S.brand(2.6, 2.0, 0.2, 0.7, false)
  },
  // Turm der Bewohner mitten auf der Kreuzung: Reifenring, Möbelberg, Mast mit Zeichen und vier Bannern
  turm(S) {
    const { b, r } = S, n = 16, H = 8.2
    for (let i = 0; i < n; i++) { const a = i / n * 6.283; if (i % 4 === 2) continue; reifenstapel(b, r, Math.cos(a) * 2.5, Math.sin(a) * 2.5, 3 + (i % 3 === 0)); if (i % 2) S.auf(Math.cos(a) * 2.5, Math.sin(a) * 2.5, -a, s => s.kasten(0, 0.42, 0, 0.75, 0.84, 1.5)) }
    const teile = [['schrank', 0, 0.95, 0.4, 0.2, 0.12, 0], ['kuehlschrank', -0.75, 0.8, -0.2, 1.4, 0, 0.1], ['sofa', 0.7, 0.75, -0.55, 0.7, 0.35, 0.1], ['schrank', 0.35, 1.7, -0.35, 1.9, 0, 1.5], ['matratze', -0.5, 1.75, 0.25, 0.5, -0.4, 0.4], ['tuer', 0.75, 1.5, 0.55, -0.7, -0.35, 0.3], ['stuhl', -0.3, 2.65, 0, 0.5, 0.3, 0.5], ['tisch', 0.2, 2.35, 0.25, 0.9, 0.5, 0.2], ['stuhl', 0.5, 2.75, -0.2, 2.1, 2.6, 0.2], ['wagen', -1.05, 0.5, 0.9, 0.7, 0, 1.45], ['tuer', -1.15, 1.0, -0.75, 2.4, -0.3, 0.1]]
    for (const [a, x, y, z, ry, rx, rz] of teile) setze(b, r, a, M(x, y, z, ry, rx, rz))
    for (let i = 0; i < 6; i++) { const a = i / 6 * 6.283 + 0.4; palette(b, r, M(Math.cos(a) * 1.35, 0.62, Math.sin(a) * 1.35, -a + Math.PI / 2, -0.3, (r() - 0.5) * 0.2)) }
    for (let i = 0; i < 9; i++) { const a = r() * 6.283, y = 1 + r() * 2; b.box('bretter', [Math.cos(a) * 0.8, y, Math.sin(a) * 0.8], [0.13, 2.2, 0.04], { rotY: -a, rotZ: 0.5 + r() * 0.5, color: r.pick(HOLZ) }) }
    S.kasten(0, 1.2, 0, 2.5, 2.4, 2.5)
    stange(b, 'mast', [0, 0, 0], [0.06, H, 0], 0.09, 0.055, 8); b.box('mast', [0.05, H - 0.4, 0], [3.6, 0.07, 0.07]); b.box('mast', [0.05, H - 0.4, 0], [0.07, 0.07, 3.6])
    // Zeichen auf vier Tafeln in alle Richtungen, Tücher an den Auslegern
    for (let i = 0; i < 4; i++) b.at(0.05, 0, 0, i * Math.PI / 2, q => { q.box({ pz: 'bretter', nz: 'bretter' }, [0, H + 0.75, 0.5], [1.5, 1.5, 0.04], { color: 0x39332c }); aufdruck(q, 'giebel', [0, H + 0.72, 0.53], [1, 0, 0], [0, 1, 0], 1.35, 1.35, HELL, [0, 0, 1]); stange(q, 'mast', [-0.7, H + 0.1, 0.48], [0, H - 0.4, 0], 0.02, 0.02, 3); stange(q, 'mast', [0.7, H + 0.1, 0.48], [0, H - 0.4, 0], 0.02, 0.02, 3) })
    for (let i = 0; i < 4; i++) b.at(0.05, 0, 0, i * Math.PI / 2, q => { q.box({ pz: 'papier' }, [0, H - 1.5, 1.82], [1.5, 2.1, 0.01], { color: i % 2 ? 0x2b5552 : 0xc8bfa6 }); aufdruck(q, i % 2 ? 'hand' : 'schluessel', [0, H - 1.5, 1.835], [1, 0, 0], [0, 1, 0], 1.3, 1.5, i % 2 ? HELL : 0x2b3f55, [0, 0, 1]) })
    bodenFleck(b, 'staub', 0, 0.013, 0, 9, 9, 0x5c554b); bodenFleck(b, 'brand2', 1.4, 0.014, 2.6, 4, 4, 0x100e0c)
    aufdruck(b, 'viertel', [0, 0.022, 4.6], [1, 0, 0], [0, 0, -1], 5.4, 1.35, HELL, [0, 1, 0]); aufdruck(b, 'bleiben', [0, 0.022, -4.6], [-1, 0, 0], [0, 0, 1], 5.4, 1.1, HELL, [0, 1, 0])
    S.brand(1.85, 0.8, 1.75, 0.8); S.brand(-1.9, 0.75, -1.7, 0.65, false)
  },
  // Wand der Namen, 7 m breit, Rücken bei z = 0, Blick nach +z
  wand(S) {
    const { b, r } = S, w = 7
    for (let i = 0; i < 6; i++) { const x = -w / 2 + (i + 0.5) * w / 6; b.box('bretter', [x, 1.45, 0.05], [w / 6 - 0.02, 2.5 + (i % 2) * 0.16, 0.05], { color: [0x8f8c80, 0xa09684, 0x868a8a][i % 3] }); b.box('bretter', [x, 0.7, -0.35], [0.09, 1.7, 0.09], { rotX: 0.5, color: 0x6d5c47 }) }
    aufdruck(b, 'hand', [0, 1.4, 0.085], [1, 0, 0], [0, 1, 0], 1.75, 1.75, 0xe0ac3c, [0, 0, 1]); for (const s of [-1, 1]) aufdruck(b, 'namen', [s * 2.25, 1.55, 0.085], [1, 0, 0], [0, 1, 0], 1.9, 1.9, 0xd6d0bf, [0, 0, 1])
    aufdruck(b, 'banner', [0, 2.46, 0.088], [1, 0, 0], [0, 1, 0], 2.7, 0.38, HELL, [0, 0, 1])
    for (let i = 0; i < (b.grob ? 14 : 44); i++) { const x = (r() - 0.5) * (w - 0.5), y = 0.75 + r() * 1.2; if (Math.abs(x) < 1) continue; zettel(b, r, x, y, 0.1 + r() * 0.01); if (!b.grob && r() < 0.6) b.box({ pz: T }, [x, y + 0.03, 0.118], [0.11, 0.13, 0.001], { color: r.pick([0x5a5148, 0x6e6257, 0x4b5560]) }) }
    // Stufen aus Kisten mit Kerzen, Blumen in Eimern
    for (let i = 0; i < 5; i++) b.box('bretter', [-2.6 + i * 1.3, 0.2, 0.55], [1.2, 0.4, 0.5], { rotY: (r() - 0.5) * 0.1, color: r.pick(HOLZ) })
    for (let i = 0; i < (b.grob ? 16 : 46); i++) { const oben = r() < 0.6, x = (r() - 0.5) * 6.2, z = oben ? 0.36 + r() * 0.36 : 0.95 + r() * 0.7, y = oben ? 0.4 : 0, h = 0.07 + r() * 0.14; b.geo(T, ZYL, M(x, y + h / 2, z, 0, 0, 0, 0.032, h, 0.032), { uv: 'box', color: r() < 0.3 ? 0xa03428 : 0xe4dcc6 }); b.geo('kerze', ZYL, M(x, y + h + 0.03, z, 0, 0, 0, 0.012, 0.05, 0.012), { uv: 'box' }) }
    for (const x of [-3.1, -1.5, 1.7, 3.0]) { b.geo(T, ZYL, M(x, 0.16, 1.0, 0, 0, 0, 0.14, 0.32, 0.14), { uv: 'box', color: 0x5a6a70 }); for (let i = 0; i < (b.grob ? 4 : 11); i++) { const a = r() * 6.28, d = 0.05 + r() * 0.2, y = 0.5 + r() * 0.24; stange(b, T, [x, 0.3, 1.0], [x + Math.cos(a) * d, y, 1.0 + Math.sin(a) * d], 0.006, 0.006, 3, 0x3f5a30); b.box(T, [x + Math.cos(a) * d, y, 1.0 + Math.sin(a) * d], [0.07, 0.06, 0.07], { rotY: a, rotX: 0.6, color: r.pick([0xc0392b, 0xd9b13a, 0xd8d3c6, 0x9b4f86]) }) } }
    S.kasten(0, 1.4, 0.05, w, 2.8, 0.16, 'barrikade'); S.kasten(0, 0.2, 0.55, 6.5, 0.4, 0.5, 'barrikade'); S.licht(0, 0.9, 1.5, 0xffb060, 9, { feuer: 3, kerze: true }); S.licht(-2.4, 0.9, 1.4, 0xffb060, 8, { feuer: 17, kerze: true })
  },
  // Befehlsstelle: Lautsprecherturm, Lagetisch unter Plane, Kisten, Antenne
  sprecher(S) {
    const { b, r } = S, H = 7, g = 0.62
    for (const x of [-1, 1]) for (const z of [-1, 1]) stange(b, 'mast', [x * g, 0, z * g], [x * g * 0.62, H, z * g * 0.62], 0.045, 0.035, 5)
    for (let i = 0; i < 6; i++) { const y = 0.5 + i * 1.15, k = 1 - 0.38 * y / H, k2 = 1 - 0.38 * (y + 1.15) / H; for (let q = 0; q < 4; q++) b.at(0, 0, 0, q * Math.PI / 2, c => { stange(c, 'mast', [-g * k, y, g * k], [g * k, y, g * k], 0.022, 0.022, 4); if (i < 5) stange(c, 'mast', [(i % 2 ? 1 : -1) * g * k, y, g * k], [(i % 2 ? -1 : 1) * g * k2, y + 1.15, g * k2], 0.018, 0.018, 3) }) }
    const horn = new THREE.CylinderGeometry(0.42, 0.09, 0.62, b.grob ? 8 : 14, 1, true)
    for (let i = 0; i < 4; i++) for (const y of [H + 0.1, H - 0.85]) b.at(0, 0, 0, i * Math.PI / 2 + (y > H ? 0 : 0.35), c => { c.geo(T, horn, M(0, y, 0.75, 0, Math.PI / 2 + 0.12), { uv: 'box', color: 0xb9bcb8 }); c.geo('innen_dunkel', ZYL, M(0, y - 0.03, 0.98, 0, Math.PI / 2 + 0.12, 0, 0.37, 0.01, 0.37), { uv: 'box' }); c.box(T, [0, y + 0.02, 0.36], [0.24, 0.24, 0.26], { color: 0x3b3e42 }) })
    horn.dispose(); stange(b, 'mast', [0, H, 0], [0, H + 3, 0], 0.03, 0.012, 4); b.box('blaulicht', [0, H + 0.62, 0], [0.18, 0.2, 0.18])
    for (let q = 0; q < 4; q++) b.at(0, 0, 0, q * Math.PI / 2, c => { c.box({ pz: T, nz: T }, [0, 2.6, 0.62], [1.5, 1.1, 0.03], { color: KORDON.blau }); aufdruck(c, 'ring', [-0.42, 2.6, 0.64], [1, 0, 0], [0, 1, 0], 0.62, 0.62, KORDON.weiss, [0, 0, 1]); aufdruck(c, 'kordon', [0.3, 2.6, 0.64], [1, 0, 0], [0, 1, 0], 0.66, 0.19, KORDON.weiss, [0, 0, 1]); if (q % 2 === 0) aufdruck(c, 'giebel', [0.05, 2.55, 0.65], [1, 0, 0], [0, 1, 0], 1.15, 1.15, 0xd6a640, [0, 0, 1]) })
    S.kasten(0, 1.5, 0, 1.3, 3, 1.3, 'mast')
    // Lagetisch mit Karte unter einer Plane
    S.auf(0, 3.0, 0, s => {
      for (const x of [-1.9, 1.9]) for (const z of [-1.2, 1.2]) stange(b, 'mast', [x, 0, z], [x, 2.3, z], 0.03, 0.03, 4)
      const P = [[-2.1, 2.2, -1.4], [2.1, 2.2, -1.4], [2.1, 2.2, 1.4], [-2.1, 2.2, 1.4]], m = [0, 2.75, 0]; for (let i = 0; i < 4; i++) { const p = P[i], q = P[(i + 1) % 4]; for (const s of [1, -1]) flaeche(b, 'sandsack', [p, q, m], { n: [0, s, 0], color: s > 0 ? 0x3e4a5c : 0x262d38 }) }
      b.box('bretter', [0, 0.88, 0], [2.2, 0.06, 1.15], { color: 0x6f5e48 }); for (const x of [-1, 1]) for (const z of [-0.45, 0.45]) b.box('bretter', [x, 0.43, z], [0.07, 0.86, 0.07], { color: 0x5f503d })
      b.box({ py: 'papier' }, [-0.1, 0.915, 0.02], [1.6, 0.004, 0.95], { color: 0xcfc6a8 }); for (let i = 0; i < 4; i++) for (let j = 0; j < 3; j++) b.box({ py: T }, [-0.68 + i * 0.39, 0.92, -0.3 + j * 0.31], [0.3, 0.002, 0.2], { color: (i + j) % 3 ? 0x9a8f74 : 0xa8503c })
      for (const [x, z, c] of [[-0.5, 0.1, 0x1f3f9a], [0.1, -0.2, 0x1f3f9a], [0.35, 0.22, ROT]]) b.box(T, [x, 0.95, z], [0.05, 0.07, 0.05], { color: c }); b.box(T, [0.88, 1.06, -0.2], [0.34, 0.3, 0.4], { color: 0x2f3a2f }); b.box({ ny: 'flutlicht' }, [0, 2.32, 0], [0.5, 0.01, 0.1]); s.licht(0, 2.0, 0, 0xffe2b0, 8, { flut: true, k: 0.35 }); s.kasten(0, 0.45, 0, 2.2, 0.9, 1.15, 'barrikade')
    })
    for (const [x, z, y, c] of [[-1.7, 0.7, 0, 0x3f4a38], [-1.75, 0.72, 0.5, 0x46523e], [-1.6, -0.2, 0, 0x2f3a4a]]) { b.box(T, [x, y + 0.25, z], [0.95, 0.48, 0.55], { rotY: x, color: c }); aufdruck(b, 'k7', [x, y + 0.495, z], [Math.cos(x), 0, -Math.sin(x)], [-Math.sin(x), 0, -Math.cos(x)], 0.4, 0.26, 0xc9c4b2, [0, 1, 0]) } S.kasten(-1.7, 0.5, 0.3, 1.1, 1.0, 1.4)
    S.auf(2.6, 0.2, 0.5, s => { sandsaecke(b, 2.4, 1.05, 77, 0.5, b.grob); s.kasten(0, 0.52, 0, 2.4, 1.05, 0.5, 'sandsack') })
  },
  // Linienbus quer: 10,5 m entlang x, bemalte Seite nach +z
  bus(S) {
    const { b, r } = S; b.push(M(0, 0, 0, -Math.PI / 2, 0, 0)); bus(b, { r }); b.pop(); S.kasten(0, 1.4, 0, 10.4, 2.8, 2.4, 'wagen')
    for (const s of [1, -1]) { const x = 1.262 * s, u = [s, 0, 0]; aufdruck(b, 'strasse', [0.3 * s, 0.86, x], u, [0, 1, 0], 6.2, 0.86, HELL, [0, 0, s]); aufdruck(b, 'giebel', [-3.9 * s, 0.95, x], u, [0, 1, 0], 1.3, 1.3, 0xd6a640, [0, 0, s]) }
    banner(b, [-3.6, 3.95, 0.5], [3.6, 3.95, 0.5], 0.95, 'licht'); for (const x of [-3.6, 3.6]) stange(b, 'bretter', [x, 2.7, 0.5], [x, 4.1, 0.5], 0.05, 0.04, 5, 0x7d6a50)
    S.auf(-3.4, -1.95, 0.12, s => { const h = 1.2; for (let i = 0; i < 3; i++) palette(b, r, M(-0.9 + i * 0.95, 0.6, 0, (r() - 0.5) * 0.3, -0.25, (r() - 0.5) * 0.15)); s.kasten(0, h / 2, 0, 2.8, h, 0.6) }); for (let i = 0; i < 4; i++) reifenstapel(b, r, 2.9 + i * 0.7, 1.75 + r() * 0.3, 2 + r.int(0, 2)); S.kasten(3.95, 0.4, 1.8, 2.8, 0.8, 0.7)
    if (!b.grob) for (let i = 0; i < 5; i++) setze(b, r, i % 2 ? 'stuhl' : 'matratze', M(-3 + i * 1.7, 2.95 + (i % 2 ? 0.35 : 0.1), -0.3, r() * 3, i % 2 ? 0.3 : Math.PI / 2, 0.2))
    bodenFleck(b, 'brand1', 0, 0.013, 0, 12, 7, 0x0e0c0b); for (let i = 0; i < (b.grob ? 6 : 30); i++) brocken(b, r, (r() - 0.5) * 11, 0, (r() < 0.5 ? -1 : 1) * (1.4 + r() * 1.6), 0.04 + r() * 0.1)
    S.brand(3.1, 2.55, 0, 1.1); S.brand(-3.9, 0.55, 2.35, 0.7, false); reif(b, -3.9, 0.13, 2.35); reif(b, -3.8, 0.34, 2.4); S.brand(4.2, 0.7, 1.9, 0.7, false)
  },
}
export const szenen = Object.keys(SZENEN)
/** Zeichnet eine Szene bei x, z mit Drehung yaw (rad) in o.batch (oder einen neuen Batch). Alles Zurückgegebene steht in Weltmaßen. */
export function szene(name, o = {}) {
  if (!SZENEN[name]) throw new Error(`Szene unbekannt: ${name} (es gibt ${szenen.join(', ')})`)
  const S = new Buehne(o); S.b.at(o.x || 0, o.y || 0, o.z || 0, o.yaw || 0, () => SZENEN[name](S))
  return { b: S.b, colliders: S.cs.list, hindernisse: S.hindernisse, feuer: S.feuer, rauch: S.rauch, lichter: S.lichter, kegel: S.kegel }
}
/** Lichtkegel der Flutlichter: additive Kegelmäntel, nur bei Nacht zu sehen */
export function lichtkegel(liste, staerke = 1) {
  const g = new THREE.BufferGeometry(), P = [], C = [], I = [], n = 14, a = new THREE.Vector3(), z = new THREE.Vector3(), u = new THREE.Vector3(), v = new THREE.Vector3()
  for (const k of liste) { a.set(...k.p); z.set(...k.z).sub(a); u.set(-z.z, 0, z.x).normalize(); v.crossVectors(z, u).normalize(); const b0 = P.length / 3
    for (let i = 0; i <= n; i++) { const w = i / n * 6.283, x = Math.cos(w), y = Math.sin(w); P.push(a.x + u.x * x * 0.8 + v.x * y * 0.4, a.y + u.y * x * 0.8 + v.y * y * 0.4, a.z + u.z * x * 0.8 + v.z * y * 0.4, a.x + z.x + (u.x * x + v.x * y) * k.r, a.y + z.y + (u.y * x + v.y * y) * k.r, a.z + z.z + (u.z * x + v.z * y) * k.r); C.push(staerke, staerke, staerke, 0, 0, 0); if (i < n) { const q = b0 + i * 2; I.push(q, q + 1, q + 3, q, q + 3, q + 2) } } }
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setIndex(I)
  const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ color: 0x8fa0bc, vertexColors: true, transparent: true, opacity: 0.12, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false }))
  m.name = 'lichtkegel'; m.castShadow = m.receiveShadow = m.userData.castShadow = false; m.userData.ownMat = true; m.renderOrder = 4; m.raycast = () => { }; return m
}
