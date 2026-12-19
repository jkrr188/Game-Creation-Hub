// Hüpfspiel-Level aus Daten (spec.level): schwebende Inseln, Plattformen (fest, fahrend, drehend, bröckelnd), Trampoline,
// Förderbänder, Stacheln, Drehbalken, Checkpoints, Sterne, Münzen, Ziel-Portal, Wolken + ferne Inseln als Kulisse.
// Jedes Teil = eigener Rapier-Körper (fest oder kinematisch) mit Kollidern in Teil-Koordinaten; feste Teile werden
// je Material zu EINEM Mesh verschmolzen (wenige Draw-Calls, läuft auch auf Niedrig/SwiftShader).
// Koordinaten: pos = Oberkante (Plattformen) bzw. Fußpunkt (Fahne, Trampolin, Stacheln, Deko, Ziel), Sterne/Münzen = Mitte.
import * as THREE from 'three/webgpu'
import { defineMat, fmat, fmesh, restyle, uvMeters, settleMat } from '../foot/mats.js'
import { Parts, roundBox } from '../foot/parts.js'
import { makeMaterial } from '../styles.js'
import { PREFS } from '../prefs.js'

const R3 = ['realistic']
const LMATS = {
  l_gras: { lib: 'gras_kurz', styles: R3, color: 0x5d9e43, colors: { toon: 0x72d14f, lowpoly: 0x8cbf68 }, role: 'tree', tile: 2.5, rough: 0.9 },
  l_erde: { lib: 'erde_trocken', styles: R3, color: 0x8a5d3b, colors: { toon: 0xc07c4b, lowpoly: 0xb88a62 }, role: 'trunk', tile: 2 },
  l_fels: { lib: 'fels', styles: R3, color: 0x8a8079, colors: { toon: 0xa39389, lowpoly: 0xa59a8e }, role: 'rock', tile: 3.5, tint: 0xd8c8bc },
  l_stein: { lib: 'steinmauer', styles: R3, color: 0xb8b0a2, colors: { toon: 0xd9cdb8, lowpoly: 0xcbbfa8 }, role: 'wall', tile: 2 },
  l_holz: { lib: 'holz_fassade', styles: R3, color: 0xa0714a, colors: { toon: 0xd59357, lowpoly: 0xc9a074 }, role: 'crate', tile: 1.6 },
  l_holz_dunkel: { lib: 'holz_dunkel', styles: R3, color: 0x6b4a33, colors: { toon: 0x9c6640, lowpoly: 0x8f6a4b }, role: 'trunk', tile: 1.5 },
  l_metall: { lib: 'riffelblech', styles: R3, color: 0x9aa7b4, colors: { toon: 0x9fc0e0, lowpoly: 0xa7b8c8 }, role: 'metal', tile: 0.6, metal: 0.75 },
  l_kante: { color: 0xffc21a, colors: { lowpoly: 0xf2c14e }, rough: 0.5, metal: 0.1, role: 'crate' },
  l_wackel: { lib: 'lehm_rissig', styles: R3, color: 0xc99a6b, colors: { toon: 0xf0b070, lowpoly: 0xe0b082 }, role: 'ramp', tile: 1.5, tint: 0xffe0c0 },
  l_gummi: { color: 0xff4f86, colors: { lowpoly: 0xee6c94 }, rough: 0.45, metal: 0, role: 'barrel' },
  l_weiss: { color: 0xf2efe6, rough: 0.6, metal: 0, role: 'crate' },
  l_stachel: { color: 0xdfe4ea, rough: 0.22, metal: 0.9, role: 'metal' },
  l_gefahr: { color: 0xe23b3b, colors: { lowpoly: 0xd9534f }, rough: 0.45, metal: 0.1, role: 'enemy' },
  l_stern: { color: 0xffd21f, rough: 0.22, metal: 0.55, role: 'player', emissive: 0xffa000, ei: 0.75 },
  l_muenze: { color: 0xffc533, rough: 0.28, metal: 0.95, role: 'metal', emissive: 0x6a4200, ei: 0.5 },
  l_fahne_aus: { color: 0xe9e4d8, rough: 0.8, metal: 0, role: 'crate' },
  l_fahne_an: { color: 0x2fdc7c, rough: 0.6, metal: 0, role: 'tree', emissive: 0x0a5a2a, ei: 0.6 },
  l_mast: { color: 0xf4f4f4, rough: 0.35, metal: 0.4, role: 'metal' },
  l_stamm: { color: 0x7a4e31, colors: { toon: 0x8f5a36 }, rough: 0.9, metal: 0, role: 'trunk' },
  l_laub: { color: 0xffffff, rough: 0.85, metal: 0, role: 'tree', vc: true },
  l_halm: { color: 0xffffff, rough: 0.9, metal: 0, role: 'tree', vc: true },
  l_blume: { color: 0xffffff, rough: 0.6, metal: 0, role: 'tree', vc: true },
  l_seil: { color: 0xd8c39a, rough: 0.9, metal: 0, role: 'crate' },
  l_wolke: { color: 0xfff6ef, rough: 1, metal: 0, role: 'crate', emissive: 0xffb487, ei: 0.22 },
  l_gold: { color: 0xffcf3a, rough: 0.25, metal: 1, role: 'metal', emissive: 0x6a4a00, ei: 0.3 },
}
for (const [k, d] of Object.entries(LMATS)) defineMat(k, d)
// Boden aus world.ground / Assets („Sofort anwenden“) auf die Gras-Deckel der Inseln: set = Bildsatz oder null = Standard
let topKey = null
export function setTopSet(set, { styles, tile } = {}) {
  const key = set ? [set.dir, set.tint, set.metal, set.styles, styles, tile].join('|') : '-'
  if (key === topKey) return // gleich wie vorher (Neustart): Material behalten statt neu bauen
  topKey = key
  defineMat('l_gras', set ? { ...LMATS.l_gras, lib: undefined, set, styles: styles || set.styles || R3, tile: tile || set.scale || LMATS.l_gras.tile } : LMATS.l_gras)
}
const MAT_ALIAS = { stein: 'l_stein', holz: 'l_holz', metall: 'l_metall', wackel: 'l_wackel', fels: 'l_fels', gras: 'l_gras', gold: 'l_gold', gummi: 'l_gummi' }
const matKey = m => !m ? null : MAT_ALIAS[m] || (m.startsWith('lib:') ? m : 'lib:' + m)

const D2R = Math.PI / 180
const V = (a, d = [0, 0, 0]) => new THREE.Vector3(...(Array.isArray(a) ? (a.length === 2 ? [a[0], 0, a[1]] : a) : d))
const ease = t => t * t * (3 - 2 * t)
function seeded(seed) { let s = (Math.floor(seed * 7919) * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }

// ---------- Geometrie-Helfer ----------
// Ringe (Listen von [x, y, z]) zu einem Band verbinden; first = Fächer-Mitte (optional)
function ringGeo(rings, center = null, tip = null) {
  const pos = [], idx = [], N = rings[0].length
  let base = 0
  if (center) { pos.push(...center); base = 1 }
  for (const r of rings) for (const p of r) pos.push(...p)
  if (center) for (let i = 0; i < N; i++) idx.push(0, base + (i + 1) % N, base + i)
  for (let k = 0; k < rings.length - 1; k++) {
    const a = base + k * N, b = base + (k + 1) * N
    for (let i = 0; i < N; i++) { const j = (i + 1) % N; idx.push(a + i, a + j, b + i, b + i, a + j, b + j) }
  }
  if (tip) { const t = pos.length / 3; pos.push(...tip); const a = base + (rings.length - 1) * N; for (let i = 0; i < N; i++) idx.push(a + i, a + (i + 1) % N, t) }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx)
  g.computeVertexNormals(); uvMeters(g)
  return g
}
// Insel-Umriss: Radius je Winkel (Kreis r oder abgerundetes Rechteck size [w, d]) mit leichtem Wellenrand
function outline(p, N, rnd) {
  const ph = [rnd() * 6.3, rnd() * 6.3, rnd() * 6.3], wob = p.wellig ?? 0.05
  const rho = []
  for (let i = 0; i < N; i++) {
    const a = i / N * Math.PI * 2, c = Math.cos(a), s = Math.sin(a)
    let r
    if (p.size) { const w = p.size[0] / 2, d = (p.size[1] ?? p.size[0]) / 2, n = 4; r = 1 / Math.pow(Math.pow(Math.abs(c / w), n) + Math.pow(Math.abs(s / d), n), 1 / n) }
    else r = p.r || 6
    r *= 1 + wob * (0.5 * Math.sin(3 * a + ph[0]) + 0.3 * Math.sin(5 * a + ph[1]) + 0.2 * Math.sin(9 * a + ph[2]))
    rho.push(r)
  }
  return rho
}
const rhoAt = (rho, a) => { const N = rho.length, f = ((a / (Math.PI * 2)) % 1 + 1) % 1 * N, i = Math.floor(f) % N; return rho[i] + (rho[(i + 1) % N] - rho[i]) * (f - Math.floor(f)) }
// Schwebende Insel: Gras-Deckel (gerundete Kante, Gras hängt etwas über), Erdschicht, Fels-Zapfen nach unten
function islandParts(P, p, rnd, segs) {
  const N = segs || (Math.max(p.r || 0, ...(p.size || [0])) > 12 ? 56 : 40)
  const rho = outline(p, N, rnd), ang = i => i / N * Math.PI * 2
  const ring = (k, y, f = () => 0) => rho.map((r, i) => { const a = ang(i); return [Math.cos(a) * r * k, y + f(i, a), Math.sin(a) * r * k] })
  const ph = rnd() * 6
  const top0 = ring(0.965, 0), top1 = ring(1, -0.08), skirt = ring(1.012, -0.26, (i, a) => -0.1 * (0.5 + 0.5 * Math.sin(a * 7 + ph)) - 0.05 * Math.sin(a * 13))
  P.add(ringGeo([top0, top1, skirt], [0, 0, 0]), 'l_gras')
  const dirt0 = ring(1.0, -0.22), dirt1 = ring(0.975, -0.8, (i, a) => -0.12 * Math.sin(a * 5 + ph))
  P.add(ringGeo([dirt0, dirt1]), 'l_erde')
  const depth = p.tiefe ?? Math.max(3, (p.r || Math.max(...p.size) / 2) * 0.95)
  const K = 6, drift = [(rnd() - 0.5) * depth * 0.25, (rnd() - 0.5) * depth * 0.25], rock = [ring(0.975, -0.78)]
  const lumps = [rnd() * 6, rnd() * 6]
  for (let k = 1; k < K; k++) {
    const t = k / K, y = -0.8 - t * depth
    rock.push(rho.map((r, i) => { const a = ang(i), rr = r * 0.97 * Math.pow(1 - t, 0.75) * (1 + 0.16 * Math.sin(a * 4 + lumps[0] + t * 3) + 0.08 * Math.sin(a * 9 + lumps[1])); return [Math.cos(a) * rr + drift[0] * t * t, y + Math.sin(a * 6 + k) * 0.15, Math.sin(a) * rr + drift[1] * t * t] }))
  }
  P.add(ringGeo(rock, null, [drift[0], -0.8 - depth * 1.06, drift[1]]), 'l_fels')
  // Kollision: konvexe Hülle aus Deckel + Unterkante der Erde
  const hull = new Float32Array([...top0, ...top1, ...dirt1].flat())
  return { rho, hull }
}

// Deko-Bausteine (lokal, Fußpunkt 0)
const LEAF = [0x5cb848, 0x79c843, 0x4b9d3c, 0x8ccf4d], BLOSSOM = [0xffa8c8, 0xff8fb8, 0xffc4da]
function tree(P, x, z, s, rnd, kind = 'rund') {
  const h = (kind === 'tanne' ? 1.6 : 1.9) * s
  P.add(new THREE.CylinderGeometry(0.12 * s, 0.2 * s, h, 7), 'l_stamm', [x, h / 2, z])
  if (kind === 'tanne') {
    const col = new THREE.Color(0x2f7d4a).offsetHSL((rnd() - 0.5) * 0.04, 0, (rnd() - 0.5) * 0.08)
    for (let i = 0; i < 3; i++) P.add(new THREE.ConeGeometry((1.25 - i * 0.3) * s, 1.4 * s, 8), 'l_laub', [x, h * 0.55 + i * 0.75 * s + 0.6 * s, z], [0, rnd() * 3, 0], { color: col })
    return
  }
  const pal = kind === 'kirsche' ? BLOSSOM : LEAF
  const base = new THREE.Color(pal[Math.floor(rnd() * pal.length)])
  const blobs = [[0, h + 0.55 * s, 0, 1.05], [0.6, h + 0.25 * s, 0.2, 0.72], [-0.5, h + 0.35 * s, -0.3, 0.78], [0.1, h + 1.15 * s, -0.1, 0.7]]
  for (const [bx, by, bz, br] of blobs) {
    const c = base.clone().offsetHSL((rnd() - 0.5) * 0.03, 0, (rnd() - 0.3) * 0.08)
    P.add(new THREE.IcosahedronGeometry(br * s, 1), 'l_laub', [x + bx * s, by, z + bz * s], [rnd() * 3, rnd() * 3, 0], { color: c, scale: [1, 0.85, 1] })
  }
}
function rockDeco(P, x, z, s, rnd) {
  P.add(new THREE.DodecahedronGeometry(0.55 * s, 0), 'l_fels', [x, 0.25 * s, z], [rnd() * 3, rnd() * 3, rnd() * 3], { scale: [1.2, 0.7, 1] })
}
function grassTuft(P, x, z, rnd, col) {
  for (let i = 0; i < 3; i++) { const a = rnd() * 6.28; P.add(new THREE.ConeGeometry(0.05, 0.38 + rnd() * 0.2, 3), 'l_halm', [x + Math.cos(a) * 0.08, 0.18, z + Math.sin(a) * 0.08], [Math.cos(a) * 0.3, 0, Math.sin(a) * 0.3], { color: col }) }
}
const FLOWER = [0xffffff, 0xffd93d, 0xff7eb6, 0xb48cff, 0xff6b4a]
function flower(P, x, z, rnd) {
  P.add(new THREE.CylinderGeometry(0.015, 0.015, 0.26, 4), 'l_halm', [x, 0.13, z], undefined, { color: 0x4f9e3f })
  P.add(new THREE.SphereGeometry(0.085, 7, 5), 'l_blume', [x, 0.28, z], undefined, { color: FLOWER[Math.floor(rnd() * FLOWER.length)], scale: [1, 0.55, 1] })
}
function mushroom(P, x, z, s) {
  P.add(new THREE.CylinderGeometry(0.1 * s, 0.13 * s, 0.4 * s, 8), 'l_weiss', [x, 0.2 * s, z])
  P.add(new THREE.SphereGeometry(0.32 * s, 12, 8, 0, Math.PI * 2, 0, Math.PI / 2), 'l_gefahr', [x, 0.36 * s, z], undefined, { scale: [1, 0.75, 1] })
}
// Stern (5 Zacken, gerundet)
function starGeo(R = 0.42, r = 0.19, depth = 0.12) {
  const s = new THREE.Shape()
  for (let i = 0; i < 10; i++) { const a = Math.PI / 2 + i * Math.PI / 5, rr = i % 2 ? r : R; i ? s.lineTo(Math.cos(a) * rr, Math.sin(a) * rr) : s.moveTo(Math.cos(a) * rr, Math.sin(a) * rr) }
  const g = new THREE.ExtrudeGeometry(s, { depth, bevelEnabled: true, bevelSize: 0.05, bevelThickness: 0.06, bevelSegments: 2 })
  g.translate(0, 0, -depth / 2); g.computeVertexNormals(); return g
}
// Weiche Leucht-Textur (Glanz um Sterne, Schatten-Fleck)
const texCache = {}
function radialTex(key, stops) {
  if (texCache[key]) return texCache[key]
  const c = document.createElement('canvas'); c.width = c.height = 128
  const g = c.getContext('2d'), r = g.createRadialGradient(64, 64, 0, 64, 64, 64)
  for (const [o, col] of stops) r.addColorStop(o, col)
  g.fillStyle = r; g.fillRect(0, 0, 128, 128)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return (texCache[key] = t)
}
export const blobTex = () => radialTex('blob', [[0, 'rgba(0,0,0,0.75)'], [0.45, 'rgba(0,0,0,0.5)'], [1, 'rgba(0,0,0,0)']])
const glowTex = () => radialTex('glow', [[0, 'rgba(255,240,190,1)'], [0.25, 'rgba(255,210,90,0.55)'], [1, 'rgba(255,190,60,0)']])
// Funkel-Kreuz (4 schmale Strahlen + 2 kurze schräge) für Sterne: dreht und pulsiert, liest sich wie Glitzern
function twinkleTex() {
  if (texCache.twinkle) return texCache.twinkle
  const c = document.createElement('canvas'); c.width = c.height = 256
  const g = c.getContext('2d'); g.globalCompositeOperation = 'lighter'
  const ray = (a, len, w, al) => {
    g.save(); g.translate(128, 128); g.rotate(a)
    const lg = g.createLinearGradient(-len, 0, len, 0)
    lg.addColorStop(0, 'rgba(255,230,160,0)'); lg.addColorStop(0.5, `rgba(255,252,235,${al})`); lg.addColorStop(1, 'rgba(255,230,160,0)')
    g.fillStyle = lg; g.beginPath(); g.moveTo(-len, 0); g.quadraticCurveTo(0, -w, len, 0); g.quadraticCurveTo(0, w, -len, 0); g.fill(); g.restore()
  }
  ray(0, 126, 10, 1); ray(Math.PI / 2, 126, 10, 1); ray(Math.PI / 4, 70, 6, 0.7); ray(-Math.PI / 4, 70, 6, 0.7)
  const r = g.createRadialGradient(128, 128, 0, 128, 128, 22); r.addColorStop(0, 'rgba(255,255,255,1)'); r.addColorStop(1, 'rgba(255,240,200,0)')
  g.fillStyle = r; g.fillRect(0, 0, 256, 256)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return (texCache.twinkle = t)
}
function swirlTex() {
  if (texCache.swirl) return texCache.swirl
  const c = document.createElement('canvas'); c.width = c.height = 256
  const g = c.getContext('2d'), r = g.createRadialGradient(128, 128, 0, 128, 128, 128)
  r.addColorStop(0, 'rgba(255,250,230,1)'); r.addColorStop(0.3, 'rgba(120,220,255,1)'); r.addColorStop(0.7, 'rgba(110,70,240,0.95)'); r.addColorStop(0.93, 'rgba(70,30,170,0.9)'); r.addColorStop(1, 'rgba(60,20,150,0)')
  g.fillStyle = r; g.fillRect(0, 0, 256, 256)
  g.globalCompositeOperation = 'lighter'; g.lineCap = 'round'
  for (let k = 0; k < 5; k++) { g.beginPath(); for (let i = 0; i < 80; i++) { const t = i / 80, a = k * 1.2566 + t * 5.5, rr = 8 + t * 112; g.lineTo(128 + Math.cos(a) * rr, 128 + Math.sin(a) * rr) } g.strokeStyle = 'rgba(255,255,255,0.45)'; g.lineWidth = 7; g.stroke() }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return (texCache.swirl = t)
}
function arrowTex() {
  if (texCache.arrow) return texCache.arrow
  const c = document.createElement('canvas'); c.width = 128; c.height = 128
  const g = c.getContext('2d'); g.fillStyle = '#2b2f36'; g.fillRect(0, 0, 128, 128)
  g.fillStyle = '#3a3f48'; for (let y = 0; y < 128; y += 16) g.fillRect(0, y, 128, 3)
  g.fillStyle = '#ffc21a'; g.beginPath(); g.moveTo(64, 18); g.lineTo(104, 66); g.lineTo(82, 66); g.lineTo(82, 108); g.lineTo(46, 108); g.lineTo(46, 66); g.lineTo(24, 66); g.closePath(); g.fill()
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; return (texCache.arrow = t)
}
function cloudTex() {
  if (texCache.cloud) return texCache.cloud
  const c = document.createElement('canvas'); c.width = c.height = 512
  const g = c.getContext('2d'); let s = 77; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  for (let i = 0; i < 260; i++) {
    const x = rnd() * 512, y = rnd() * 512, r = 18 + rnd() * 60, a = 0.07 + rnd() * 0.1
    for (const ox of [-512, 0, 512]) for (const oy of [-512, 0, 512]) { const p = g.createRadialGradient(x + ox, y + oy, 0, x + ox, y + oy, r); p.addColorStop(0, `rgba(255,255,255,${a})`); p.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = p; g.fillRect(x + ox - r, y + oy - r, r * 2, r * 2) }
  }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; return (texCache.cloud = t)
}

// ---------- Level ----------
export function createLevel({ R, world, root, spec, style, quality, grp }) {
  const L = spec.level || {}
  const rnd = seeded(L.seed ?? spec.world?.seed ?? 1)
  const statics = new Parts()
  const parts = [], byHandle = new Map(), hazards = [], movers = []
  const stars = [], coins = [], checkpoints = [], trees = [] // trees: Kronen-Kugeln { p, r } (Sieg-Kamera schaut daran vorbei)
  const own = [] // eigene Materialien/Geometrien zum Aufräumen
  const low = quality === 'low', deco = Math.max(0, PREFS.deco ?? 1) // Deko-Dichte (Ansicht → Details), wirkt beim Bauen
  const mkBody = (moving, pos, yaw) => {
    const q = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), yaw)
    const d = (moving ? R.RigidBodyDesc.kinematicPositionBased() : R.RigidBodyDesc.fixed()).setTranslation(pos.x, pos.y, pos.z).setRotation({ x: q.x, y: q.y, z: q.z, w: q.w })
    return world.createRigidBody(d)
  }
  const addCol = (part, desc, [x = 0, y = 0, z = 0] = [], rot) => {
    desc.setTranslation(x, y, z).setFriction(0.9).setCollisionGroups(grp)
    if (rot) desc.setRotation(rot)
    const c = world.createCollider(desc, part.body); part.cols.push(c); byHandle.set(c.handle, part); return c
  }
  const quatE = (x, y, z) => { const q = new THREE.Quaternion().setFromEuler(new THREE.Euler(x, y, z, 'YXZ')); return { x: q.x, y: q.y, z: q.z, w: q.w } }

  // Teile ausrollen: { …, bis: [x,y,z], n: 5, bogen: 2 } = n Stück von pos bis bis (bogen = Höhe in der Mitte)
  const list = []
  for (const t of L.teile || []) {
    if (t.bis && t.n > 1 && t.typ !== 'bruecke') {
      const a = V(t.pos), b = V(t.bis)
      for (let i = 0; i < t.n; i++) { const u = i / (t.n - 1), p = a.clone().lerp(b, u); p.y += (t.bogen || 0) * 4 * u * (1 - u); list.push({ ...t, pos: [p.x, p.y, p.z], bis: undefined, n: undefined }) }
    } else list.push(t)
  }
  const start = (() => { const s = V(L.start, [0, 0, 0]); return { x: s.x, y: s.y, z: s.z, yaw: (L.yaw ?? 0) * D2R } })()
  // Punkte, an denen keine Deko stehen darf
  const avoid = [{ p: new THREE.Vector3(start.x, start.y, start.z), r: 2.5 }]
  for (const t of list) if (t.typ !== 'insel' && t.typ !== 'deko') avoid.push({ p: V(t.pos), r: t.typ === 'stern' || t.typ === 'muenze' ? 1.4 : t.typ === 'balken' ? (t.laenge || 7) / 2 + 1 : 2.4 })
  if (L.ziel) avoid.push({ p: V(L.ziel), r: 3.5 })
  // Laufweg (Teile in Listen-Reihenfolge): Bäume nicht mitten in den Weg und nicht vor die Kamera stellen
  const WEG = ['insel', 'block', 'scheibe', 'band', 'wackel', 'bruecke', 'trampolin', 'checkpoint']
  const wegPts = [V(L.start, [0, 0, 0]), ...list.filter(t => WEG.includes(t.typ)).map(t => V(t.pos)), ...(L.ziel ? [V(L.ziel)] : [])]
  const lanes = []
  for (let i = 1; i < wegPts.length; i++) { const a = wegPts[i - 1], b = wegPts[i]; if (a.distanceTo(b) > 0.5 && a.distanceTo(b) < 40) lanes.push([a, b]) }
  const laneDist = (q, y) => { let m = 1e9; for (const [a, b] of lanes) { if (Math.abs(a.y - y) > 4 && Math.abs(b.y - y) > 4) continue; const abx = b.x - a.x, abz = b.z - a.z, l2 = abx * abx + abz * abz || 1, u = Math.max(0, Math.min(1, ((q.x - a.x) * abx + (q.z - a.z) * abz) / l2)); m = Math.min(m, Math.hypot(q.x - a.x - abx * u, q.z - a.z - abz * u)) } return m }
  const islands = []

  for (const t of list) {
    const pos = V(t.pos), yaw = (t.yaw || 0) * D2R
    const moving = !!(t.weg?.length || t.dreh || t.typ === 'wackel' || t.typ === 'balken')
    const P = new Parts()
    const part = { typ: t.typ, spec: t, cols: [], body: null, base: pos.clone(), baseYaw: yaw, pos: pos.clone(), yaw, prevPos: pos.clone(), prevYaw: yaw, obj: null, moving, visible: true }
    const box = (w, h, d, key, y = -h / 2, cap = false, r = Math.min(0.16, h / 3, w / 4)) => {
      P.add(roundBox(w, h, d, r), key, [0, y, 0])
      if (cap) P.add(roundBox(w + 0.12, key === 'l_fels' ? 0.26 : 0.16, d + 0.12, 0.07), 'l_gras', [0, key === 'l_fels' ? -0.11 : -0.07, 0])
      // hohe Fels-Wände: Gesteinsbrocken in den Flächen (bricht die glatte Platte auf, Kollider bleibt glatt für Wandsprünge)
      if (key === 'l_fels' && h > 2) {
        const n = Math.min(24, Math.round((w + d) * h / 3))
        for (let i = 0; i < n; i++) {
          const side = rnd() < w / (w + d) ? 'z' : 'x', sg = rnd() < 0.5 ? -1 : 1, s = 0.28 + rnd() * 0.3, yy = y - h / 2 + 0.3 + rnd() * (h - 0.7)
          const at = side === 'z' ? [(rnd() - 0.5) * (w - 0.5), yy, sg * (d / 2 - s * 0.75)] : [sg * (w / 2 - s * 0.75), yy, (rnd() - 0.5) * (d - 0.5)]
          P.add(new THREE.DodecahedronGeometry(s, 0), 'l_fels', at, [rnd() * 3, rnd() * 3, rnd() * 3], { scale: [1.3, 0.8, 1] })
        }
      }
      uvAll(P)
    }
    switch (t.typ) {
      case 'insel': {
        const isl = islandParts(P, t, rnd)
        part.body = mkBody(moving, pos, yaw)
        const hc = R.ColliderDesc.convexHull(isl.hull); if (hc) addCol(part, hc)
        part.rho = isl.rho; islands.push({ part, t, rho: isl.rho, P })
        break
      }
      case 'block': case 'wackel': case 'band': {
        const [w, h, d] = t.size || (t.typ === 'wackel' ? [2.6, 0.6, 2.6] : t.typ === 'band' ? [2.4, 0.5, 8] : [3, 1, 3])
        let key = matKey(t.mat) || (t.typ === 'wackel' ? 'l_wackel' : t.typ === 'band' ? 'l_metall' : moving ? 'l_metall' : 'l_stein')
        const cap = t.typ === 'block' && (t.gras ?? (key === 'l_stein'))
        box(w, h, d, key, -h / 2, cap)
        if (key === 'l_metall' && t.typ === 'block') for (const sx of [-1, 1]) P.add(roundBox(0.14, 0.12, d - 0.1, 0.05), 'l_kante', [sx * (w / 2 - 0.05), -0.02, 0])
        if (t.typ === 'wackel') for (let i = 0; i < 4; i++) P.add(new THREE.BoxGeometry(0.06, 0.02, w * 0.5), 'l_holz_dunkel', [(rnd() - 0.5) * w * 0.5, 0.005, (rnd() - 0.5) * d * 0.5], [0, rnd() * 3, 0])
        part.body = mkBody(moving, pos, yaw)
        addCol(part, R.ColliderDesc.cuboid(w / 2, h / 2, d / 2), [0, -h / 2, 0])
        part.size = [w, h, d]
        if (t.typ === 'band') {
          part.band = { tempo: t.tempo ?? 3 }
          const m = makeMaterial(style, 'wheel', { color: 0xbfc5cc, map: arrowTex() }); own.push(m)
          const tex = arrowTex().clone(); tex.needsUpdate = true; tex.repeat.set(1, d / Math.max(1, w)); m.map = tex; own.push(tex)
          const top = new THREE.Mesh(new THREE.PlaneGeometry(w - 0.3, d - 0.1), m); top.rotation.x = -Math.PI / 2; top.position.y = 0.012; top.receiveShadow = !low
          part.beltMesh = top; part.beltTex = tex
          for (const sz of [-1, 1]) P.add(new THREE.CylinderGeometry(h / 2, h / 2, w + 0.1, 14), 'l_stachel', [0, -h / 2, sz * d / 2], [0, 0, Math.PI / 2])
        }
        if (t.typ === 'wackel') part.crumble = { st: 'idle', t: 0, vy: 0 }
        break
      }
      case 'scheibe': {
        const r = t.r || 1.8, h = t.h || 0.6
        let key = matKey(t.mat) || (moving ? 'l_metall' : 'l_stein')
        P.add(new THREE.CylinderGeometry(r, r * 0.92, h, 28), key, [0, -h / 2, 0])
        if (key === 'l_metall') P.add(new THREE.TorusGeometry(r - 0.02, 0.07, 6, 28), 'l_kante', [0, -0.03, 0], [Math.PI / 2, 0, 0])
        else if (t.gras ?? true) P.add(new THREE.CylinderGeometry(r + 0.06, r + 0.04, 0.16, 28), 'l_gras', [0, -0.07, 0])
        uvAll(P)
        part.body = mkBody(moving, pos, yaw)
        addCol(part, R.ColliderDesc.cylinder(h / 2, r), [0, -h / 2, 0])
        break
      }
      case 'bruecke': {
        const b = V(t.bis), dx = b.x - pos.x, dy = b.y - pos.y, dz = b.z - pos.z, len = Math.hypot(dx, dy, dz), byaw = Math.atan2(dx, dz), pitch = -Math.atan2(dy, Math.hypot(dx, dz))
        const w = t.breite || 1.8, n = Math.max(2, Math.round(len / 0.5))
        const Q = quatE(pitch, byaw, 0), qT = new THREE.Quaternion(Q.x, Q.y, Q.z, Q.w)
        for (let i = 0; i < n; i++) { const u = (i + 0.5) / n, p = new THREE.Vector3(0, -0.06, 0).applyQuaternion(qT).add(new THREE.Vector3(dx * u, dy * u, dz * u)); const e = new THREE.Euler().setFromQuaternion(qT.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), (rnd() - 0.5) * 0.04))); P.add(roundBox(w, 0.1, len / n - 0.06, 0.03), 'l_holz', [p.x, p.y, p.z], [e.x, e.y, e.z]) }
        for (const sx of [-1, 1]) {
          for (const u of [0, 1]) { const p = new THREE.Vector3(sx * (w / 2 + 0.05), 0, 0).applyAxisAngle(new THREE.Vector3(0, 1, 0), byaw).add(new THREE.Vector3(dx * u, dy * u, dz * u)); P.add(new THREE.CylinderGeometry(0.08, 0.1, 1.3, 7), 'l_holz_dunkel', [p.x, p.y + 0.4, p.z]) }
          const off = new THREE.Vector3(sx * (w / 2 + 0.05), 0.85, 0).applyAxisAngle(new THREE.Vector3(0, 1, 0), byaw)
          const g = new THREE.CylinderGeometry(0.035, 0.035, len, 5); g.rotateX(Math.PI / 2)
          const e = new THREE.Euler().setFromQuaternion(qT); P.add(g, 'l_seil', [off.x + dx / 2, off.y + dy / 2, off.z + dz / 2], [e.x, e.y, e.z])
        }
        uvAll(P)
        part.body = mkBody(false, pos, 0)
        addCol(part, R.ColliderDesc.cuboid(w / 2, 0.06, len / 2), [dx / 2, dy / 2 - 0.06, dz / 2], Q)
        for (const u of [0, 1]) { const p = new THREE.Vector3(dx * u, dy * u, dz * u); avoid.push({ p: p.add(pos), r: 1.6 }) }
        break
      }
      case 'trampolin': {
        const r = t.r || 1.1
        P.add(new THREE.CylinderGeometry(r, r * 1.05, 0.3, 24), 'l_weiss', [0, 0.15, 0])
        for (let i = 0; i < 6; i++) { const a = i / 6 * Math.PI * 2; P.add(new THREE.CylinderGeometry(0.06, 0.06, 0.3, 6), 'l_stachel', [Math.cos(a) * r * 0.8, 0.12, Math.sin(a) * r * 0.8]) }
        uvAll(P)
        const pad = new THREE.Group(), padM = fmesh(new THREE.CylinderGeometry(r * 0.9, r * 0.92, 0.16, 24), 'l_gummi', style); padM.position.y = 0.08
        const ring = fmesh(new THREE.TorusGeometry(r * 0.55, 0.06, 6, 24), 'l_weiss', style); ring.rotation.x = Math.PI / 2; ring.position.y = 0.165
        pad.add(padM, ring); pad.position.y = 0.3; part.pad = pad; part.bounce = t.kraft ?? 7; part.squish = 0
        part.body = mkBody(moving, pos, yaw)
        addCol(part, R.ColliderDesc.cylinder(0.23, r), [0, 0.23, 0])
        break
      }
      case 'stacheln': {
        const [w, d] = t.size || [3, 3]
        P.add(roundBox(w, 0.2, d, 0.06), 'l_stein', [0, 0.1, 0]); uvAll(P)
        const sp = new Parts(), nx = Math.max(1, Math.round(w / 0.55)), nz = Math.max(1, Math.round(d / 0.55))
        for (let i = 0; i < nx; i++) for (let k = 0; k < nz; k++) sp.add(new THREE.ConeGeometry(0.17, 0.55, 6), 'l_stachel', [(i + 0.5) / nx * w - w / 2, 0.47, (k + 0.5) / nz * d - d / 2])
        part.spikes = groupOf(sp, style, !low); part.hazard = { kind: 'feld', w, d }
        part.body = mkBody(moving, pos, yaw)
        addCol(part, R.ColliderDesc.cuboid(w / 2, 0.1, d / 2), [0, 0.1, 0])
        hazards.push(part)
        break
      }
      case 'balken': {
        const len = t.laenge || 7, hh = t.hoehe ?? 0.9
        P.add(new THREE.CylinderGeometry(0.28, 0.4, hh + 0.2, 10), 'l_stein', [0, (hh + 0.2) / 2, 0]); uvAll(P)
        const bar = new Parts(), n = Math.max(4, Math.round(len / 0.6))
        for (let i = 0; i < n; i++) { const g = new THREE.CylinderGeometry(0.17, 0.17, len / n, 10); g.rotateZ(Math.PI / 2); bar.add(g, i % 2 ? 'l_weiss' : 'l_gefahr', [(i + 0.5) / n * len - len / 2, hh, 0]) }
        for (let i = 0; i < n; i++) for (const [a, b] of [[0, 1], [0, -1], [1, 0], [-1, 0]]) { const c = new THREE.ConeGeometry(0.07, 0.22, 5); c.rotateX(b > 0 ? Math.PI / 2 : b < 0 ? -Math.PI / 2 : 0); if (a) c.rotateZ(a > 0 ? Math.PI : 0); bar.add(c, 'l_stachel', [(i + 0.5) / n * len - len / 2, hh + a * 0.24, b * 0.24]) }
        bar.add(new THREE.SphereGeometry(0.3, 12, 8), 'l_gold', [0, hh, 0])
        part.spikes = groupOf(bar, style, !low); part.hazard = { kind: 'balken', len, hh }
        part.spec = { ...t, dreh: t.dreh ?? 70 }
        part.body = mkBody(true, pos, yaw)
        addCol(part, R.ColliderDesc.cylinder((hh + 0.2) / 2, 0.32), [0, (hh + 0.2) / 2, 0])
        hazards.push(part)
        break
      }
      case 'checkpoint': {
        P.add(new THREE.CylinderGeometry(0.75, 0.85, 0.16, 20), 'l_stein', [0, 0.08, 0]); uvAll(P)
        P.add(new THREE.CylinderGeometry(0.05, 0.06, 2.7, 8), 'l_mast', [0, 1.35, 0])
        P.add(new THREE.SphereGeometry(0.1, 10, 8), 'l_gold', [0, 2.75, 0])
        const flag = new THREE.Group(), fm = fmesh(flagGeo(), 'l_fahne_aus', style); flag.add(fm); flag.position.set(0.05, 0.75, 0)
        part.flag = flag; part.flagMesh = fm
        part.body = mkBody(false, pos, yaw)
        addCol(part, R.ColliderDesc.cylinder(0.08, 0.8), [0, 0.08, 0])
        checkpoints.push({ i: checkpoints.length, pos: pos.clone(), yaw: t.yaw != null ? yaw : null, active: false, part, lift: 0 })
        break
      }
      case 'stern': stars.push({ i: stars.length, pos: pos.clone(), taken: false, t: 0, ph: rnd() * 6 }); continue
      case 'muenze': coins.push({ i: coins.length, pos: pos.clone(), taken: false, t: 0, ph: rnd() * 6 }); continue
      case 'deko': {
        const s = t.s || 1, art = t.art || 'baum'
        if (art === 'baum' || art === 'tanne' || art === 'kirsche') { tree(P, 0, 0, s, rnd, art === 'baum' ? 'rund' : art); trees.push({ p: pos.clone().add(new THREE.Vector3(0, 2.4 * s, 0)), r: 2 * s }) }
        else if (art === 'fels') rockDeco(P, 0, 0, s * 1.6, rnd)
        else if (art === 'pilz') mushroom(P, 0, 0, s * 1.6)
        else if (art === 'blumen') for (let i = 0; i < 9; i++) flower(P, (rnd() - 0.5) * 2 * s, (rnd() - 0.5) * 2 * s, rnd)
        uvAll(P)
        part.body = mkBody(false, pos, yaw)
        if (art !== 'blumen') addCol(part, R.ColliderDesc.cylinder(0.9 * s, art === 'fels' ? 0.7 * s : 0.22 * s), [0, 0.9 * s, 0])
        break
      }
      default: console.warn('Unbekanntes Teil', t.typ); continue
    }
    part.P = P
    parts.push(part)
    if (moving) movers.push(part)
  }

  // Deko auf Inseln (Bäume am Rand, Felsen, Grasbüschel, Blumen) – nicht auf Wegen, Sternen, Fahnen
  for (const { part, t, rho, P } of islands) {
    if (t.deko === false) continue
    const r0 = t.r || Math.min(...t.size) / 2, area = Math.PI * r0 * r0 * (t.size ? 1.25 : 1)
    const cs = Math.cos(part.yaw), sn = Math.sin(part.yaw)
    const toWorld = (x, z) => new THREE.Vector3(part.base.x + x * cs + z * sn, part.base.y, part.base.z - x * sn + z * cs)
    const free = (x, z, r) => avoid.every(a => Math.abs(a.p.y - part.base.y) > 3 || toWorld(x, z).distanceTo(new THREE.Vector3(a.p.x, part.base.y, a.p.z)) > a.r + r)
    const at = (kmin, kmax) => { const a = rnd() * Math.PI * 2, k = kmin + rnd() * (kmax - kmin), rr = rhoAt(rho, a) * k; return [Math.cos(a) * rr, Math.sin(a) * rr] }
    const nTrees = t.baeume ?? Math.min(5, Math.floor(area / 45))
    const placed = []
    for (let i = 0, tries = 0; i < nTrees && tries < 60; tries++) {
      const [x, z] = at(0.5, 0.85); if (!free(x, z, 1.4) || laneDist(toWorld(x, z), part.base.y) < 3.2 || placed.some(p => Math.hypot(p[0] - x, p[1] - z) < 3)) continue
      const kind = t.baumart || (rnd() < 0.22 ? 'kirsche' : rnd() < 0.35 ? 'tanne' : 'rund'), s = 0.8 + rnd() * 0.5
      tree(P, x, z, s, rnd, kind); placed.push([x, z]); i++; trees.push({ p: toWorld(x, z).add(new THREE.Vector3(0, 2.4 * s, 0)), r: 2 * s })
      addCol(part, R.ColliderDesc.cylinder(1, 0.2 * s), [x, 1, z])
    }
    for (let i = 0, n = Math.round(area / 70) + 1; i < n; i++) { const [x, z] = at(0.55, 0.88); if (free(x, z, 0.8)) rockDeco(P, x, z, 0.6 + rnd() * 0.7, rnd) }
    if (rnd() < 0.5) { const [x, z] = at(0.4, 0.8); if (free(x, z, 0.6)) mushroom(P, x, z, 0.8 + rnd() * 0.6) }
    const nG = Math.round(area * (low ? 0.25 : 0.7) * deco), gcol = new THREE.Color(0x78cc55)
    for (let i = 0; i < nG; i++) { const [x, z] = at(0.05, 0.93); grassTuft(P, x, z, rnd, gcol.clone().offsetHSL(0, 0, (rnd() - 0.5) * 0.12)) }
    for (let i = 0, n = Math.round(area * (low ? 0.15 : 0.4) * deco); i < n; i++) { const [x, z] = at(0.1, 0.9); if (free(x, z, 0.3)) flower(P, x, z, rnd) }
    uvAll(P)
  }

  // Ziel-Portal: Steinbogen, wirbelnde Scheibe, goldener Stern oben
  let goal = null
  if (L.ziel) {
    const pos = V(L.ziel), yaw = (L.zielYaw ?? 0) * D2R, P = new Parts()
    P.add(new THREE.CylinderGeometry(2.4, 2.6, 0.3, 32), 'l_stein', [0, 0.15, 0])
    for (const sx of [-1, 1]) P.add(roundBox(0.6, 3.1, 0.7, 0.12), 'l_stein', [sx * 1.75, 0.3 + 1.55, 0])
    const arch = new THREE.TorusGeometry(1.75, 0.33, 10, 24, Math.PI); P.add(arch, 'l_stein', [0, 3.35, 0])
    P.add(new THREE.TorusGeometry(1.75, 0.12, 6, 32, Math.PI), 'l_gold', [0, 3.35, 0.3])
    uvAll(P)
    P.add(starGeo(0.6, 0.27, 0.16), 'l_stern', [0, 5.35, 0])
    const part = { typ: 'ziel', cols: [], body: mkBody(false, pos, yaw), base: pos, pos, yaw, moving: false, P }
    addCol(part, R.ColliderDesc.cylinder(0.15, 2.5), [0, 0.15, 0])
    for (const sx of [-1, 1]) addCol(part, R.ColliderDesc.cuboid(0.3, 1.55, 0.35), [sx * 1.75, 1.85, 0])
    parts.push(part)
    const m = new THREE.MeshBasicMaterial({ map: swirlTex(), transparent: true, depthWrite: false, side: THREE.DoubleSide, toneMapped: false, color: new THREE.Color(1.25, 1.25, 1.35), fog: false }); own.push(m)
    const disc = new THREE.Mesh(new THREE.CircleGeometry(1.5, 40), m); disc.position.set(0, 1.9, 0)
    const holder = new THREE.Group(); holder.position.copy(pos); holder.rotation.y = yaw; holder.add(disc); root.add(holder)
    goal = { pos: pos.clone(), yaw, center: new THREE.Vector3(0, 1.9, 0).applyAxisAngle(new THREE.Vector3(0, 1, 0), yaw).add(pos), disc, holder, part }
  }

  // ---------- Meshes ----------
  const shadows = !low
  for (const p of parts) {
    if (p.moving || p.pad || p.flag || p.spikes || p.beltMesh) {
      const grpObj = new THREE.Group(); grpObj.position.copy(p.pos); grpObj.rotation.y = p.yaw
      if (p.P.list.length) grpObj.add(groupOf(p.P, style, shadows))
      if (p.pad) grpObj.add(p.pad); if (p.flag) grpObj.add(p.flag); if (p.spikes) grpObj.add(p.spikes); if (p.beltMesh) grpObj.add(p.beltMesh)
      root.add(grpObj); p.obj = grpObj
    } else {
      // fest: in die Sammel-Geometrie (Welt-Koordinaten)
      const M = new THREE.Matrix4().compose(p.pos, new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), p.yaw), new THREE.Vector3(1, 1, 1))
      for (const e of p.P.list) { e.g.applyMatrix4(M); statics.list.push(e) }
    }
  }
  // Kulisse: ferne Inseln + Wolken
  const bb = new THREE.Box3(); for (const p of parts) bb.expandByPoint(p.base); bb.expandByPoint(new THREE.Vector3(start.x, start.y, start.z))
  const ctr = bb.getCenter(new THREE.Vector3()), ext = bb.getSize(new THREE.Vector3())
  const killY = L.tief ?? bb.min.y - 22
  if (L.kulisse !== false) {
    const nI = low ? 5 : 9, far = Math.max(ext.x, ext.z) / 2 + 90
    for (let i = 0; i < nI; i++) {
      const a = i / nI * Math.PI * 2 + rnd() * 0.5, d = far + rnd() * 160, r = 14 + rnd() * 26
      const P = new Parts(), isl = { r, tiefe: r * (1.1 + rnd() * 0.6), wellig: 0.1 }
      islandParts(P, isl, rnd, 28)
      for (let k = 0, n = Math.round(r / 5); k < n; k++) { const aa = rnd() * 6.28, rr = r * (0.2 + rnd() * 0.6); tree(P, Math.cos(aa) * rr, Math.sin(aa) * rr, 2 + rnd() * 1.5, rnd, rnd() < 0.3 ? 'kirsche' : 'rund') }
      const M = new THREE.Matrix4().makeTranslation(ctr.x + Math.cos(a) * d, ctr.y - 10 + (rnd() - 0.4) * 50, ctr.z + Math.sin(a) * d)
      for (const e of P.list) { e.g.applyMatrix4(M); e.group = 'kulisse'; statics.list.push(e) }
    }
  }
  const clouds = []
  if (L.wolken !== false) {
    const nC = low ? 8 : 22
    for (let i = 0, tries = 0; i < nC && tries < 200; tries++) {
      const x = ctr.x + (rnd() - 0.5) * (ext.x + 140), z = ctr.z + (rnd() - 0.5) * (ext.z + 140), y = killY + 6 + rnd() * (bb.max.y - killY + 25)
      const p = new THREE.Vector3(x, y, z)
      if (parts.some(q => q.base.distanceTo(p) < 16) || p.distanceTo(new THREE.Vector3(start.x, start.y, start.z)) < 20) continue
      const P = new Parts(), s = 2 + rnd() * 3, n = 4 + Math.floor(rnd() * 5)
      for (let k = 0; k < n; k++) { const g = new THREE.IcosahedronGeometry(s * (0.6 + rnd() * 0.6), low ? 1 : 2); P.add(g, 'l_wolke', [(k - n / 2) * s * 0.8 + rnd() * s * 0.4, rnd() * s * 0.4, (rnd() - 0.5) * s * 1.2], undefined, { scale: [1, 0.62, 1] }) }
      const M = new THREE.Matrix4().makeTranslation(x, y, z)
      for (const e of P.list) { e.g.applyMatrix4(M); e.group = 'wolke'; statics.list.push(e) }
      clouds.push(p); i++
    }
    // Wolkenmeer tief unten
    const m = new THREE.MeshBasicMaterial({ map: cloudTex(), transparent: true, depthWrite: false, color: 0xffe2c8, opacity: 0.95 }); own.push(m)
    for (const [dy, rep, k] of low ? [[0, 5, 1]] : [[0, 5, 1], [9, 3, 0.7]]) {
      const tex = cloudTex().clone(); tex.needsUpdate = true; tex.repeat.set(rep, rep); own.push(tex)
      const mm = k === 1 ? m : m.clone(); mm.map = tex; mm.opacity = 0.95 * k; if (mm !== m) own.push(mm)
      const sea = new THREE.Mesh(new THREE.PlaneGeometry(1400, 1400), mm); sea.rotation.x = -Math.PI / 2; sea.position.set(ctr.x, killY - 18 + dy, ctr.z); sea.renderOrder = -1; sea.userData.seaTex = tex
      root.add(sea); clouds.sea = (clouds.sea || []).concat(sea)
    }
  }
  const staticMeshes = []
  for (const [group, arr] of Object.entries(statics.merged())) for (const [geo, key] of arr) {
    const m = fmesh(geo, key, style); m.userData.static = true
    m.userData.group = group; m.castShadow = shadows && group === 'base'; m.receiveShadow = shadows && group !== 'wolke'
    root.add(m); staticMeshes.push(m)
  }

  // Sterne + Münzen: je eine InstancedMesh
  const starMesh = new THREE.InstancedMesh(starGeo(), fmat('l_stern', style), Math.max(1, stars.length)); starMesh.userData.footMat = 'l_stern'
  starMesh.count = stars.length; starMesh.castShadow = shadows; starMesh.frustumCulled = false; root.add(starMesh)
  const coinGeo = new THREE.CylinderGeometry(0.3, 0.3, 0.07, 20); coinGeo.rotateX(Math.PI / 2)
  const coinMesh = new THREE.InstancedMesh(coinGeo, fmat('l_muenze', style), Math.max(1, coins.length)); coinMesh.userData.footMat = 'l_muenze'
  coinMesh.count = coins.length; coinMesh.castShadow = shadows; coinMesh.frustumCulled = false; root.add(coinMesh)
  const glowMat = new THREE.SpriteMaterial({ map: glowTex(), color: 0xffe08a, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, opacity: 0.85 }); own.push(glowMat)
  const glows = low ? [] : stars.map(s => { const sp = new THREE.Sprite(glowMat); sp.scale.setScalar(2.1); sp.position.copy(s.pos); root.add(sp); return sp })
  // Glitzern: je Stern ein drehendes Funkel-Kreuz + 3 kreisende Fünkchen (eigenes Material je Stern wegen Drehung)
  const sparkles = low ? [] : stars.map(s => {
    const m = new THREE.SpriteMaterial({ map: twinkleTex(), color: new THREE.Color(1.7, 1.5, 1.1), transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, opacity: 0.9, toneMapped: false, fog: false }); own.push(m)
    const x = new THREE.Sprite(m); x.renderOrder = 3; root.add(x)
    const dots = [0, 1, 2].map(() => { const dm = new THREE.SpriteMaterial({ map: twinkleTex(), color: new THREE.Color(1.6, 1.4, 0.9), transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false, fog: false }); own.push(dm); const d = new THREE.Sprite(dm); d.renderOrder = 3; root.add(d); return d })
    return { x, dots }
  })

  // Checkpoint-Blickrichtung: zum nächsten Checkpoint bzw. Ziel
  for (const c of checkpoints) if (c.yaw == null) {
    const next = checkpoints[c.i + 1]?.pos || goal?.pos
    c.yaw = next ? Math.atan2(-(next.x - c.pos.x), -(next.z - c.pos.z)) : start.yaw
  }

  // ---------- Bewegung ----------
  const up = new THREE.Vector3(0, 1, 0)
  for (const p of movers) {
    const w = p.spec.weg
    if (w?.length) {
      const pts = [p.base.clone(), ...w.map(o => p.base.clone().add(V(o)))]
      const loop = !!p.spec.rund, segs = []
      let L0 = 0
      for (let i = 0; i < pts.length - (loop ? 0 : 1); i++) { const a = pts[i], b = pts[(i + 1) % pts.length], l = a.distanceTo(b); segs.push({ a, b, l, s0: L0 }); L0 += l }
      p.path = { segs, len: Math.max(0.01, L0), loop, ph: p.spec.start ?? 0 }
    }
    p.spin = (p.spec.dreh || 0) * D2R
  }
  const sample = (path, u, out) => { let s = u * path.len; for (const sg of path.segs) { if (s <= sg.l || sg === path.segs.at(-1)) return out.copy(sg.a).lerp(sg.b, Math.min(1, s / Math.max(1e-6, sg.l))); s -= sg.l } return out }
  function step(dt, mul) {
    for (const p of movers) {
      p.prevPos.copy(p.pos); p.prevYaw = p.yaw
      const tempo = p.spec.tempo ?? 2.5
      if (p.path) {
        p.path.ph += dt * tempo * mul / (p.path.loop ? p.path.len : 2 * p.path.len)
        const u = p.path.loop ? ((p.path.ph % 1) + 1) % 1 : (1 - Math.cos(p.path.ph * Math.PI * 2)) / 2
        sample(p.path, u, p.pos)
      }
      if (p.spin) p.yaw += p.spin * mul * dt
      const c = p.crumble
      if (c) {
        c.t += dt
        if (c.st === 'shake' && c.t > (p.spec.halt ?? 0.55)) { c.st = 'fall'; c.t = 0; c.vy = 0 }
        if (c.st === 'fall') { c.vy += 22 * dt; p.pos.y -= c.vy * dt; if (c.t > 0.35) for (const k of p.cols) k.setEnabled(false); if (c.t > 1.4) { c.st = 'gone'; c.t = 0; p.obj.visible = false } }
        if (c.st === 'gone' && c.t > (p.spec.zurueck ?? 3)) { c.st = 'back'; c.t = 0; p.pos.copy(p.base); p.prevPos.copy(p.base); p.obj.visible = true; for (const k of p.cols) k.setEnabled(true) }
        if (c.st === 'back' && c.t > 0.35) { c.st = 'idle'; c.t = 0 }
      }
      p.body.setNextKinematicTranslation({ x: p.pos.x, y: p.pos.y, z: p.pos.z })
      if (p.spin) { const q = new THREE.Quaternion().setFromAxisAngle(up, p.yaw); p.body.setNextKinematicRotation({ x: q.x, y: q.y, z: q.z, w: q.w }) }
    }
  }
  // Verschiebung eines Punkts, der auf dem Teil steht, in diesem Schritt (fahren + drehen) → { x, y, z, yaw }
  const tv = new THREE.Vector3()
  function carry(p, pt) {
    if (!p?.moving) return null
    const dy = p.yaw - p.prevYaw
    tv.set(pt.x - p.prevPos.x, pt.y - p.prevPos.y, pt.z - p.prevPos.z)
    if (dy) tv.applyAxisAngle(up, dy)
    return { x: tv.x + p.pos.x - pt.x, y: tv.y + p.pos.y - pt.y, z: tv.z + p.pos.z - pt.z, yaw: dy }
  }
  // Gefahr am Fußpunkt f (Spieler-Kapsel ≈ Radius 0.38, Höhe 1.45)?
  const lp = new THREE.Vector3()
  function hazardAt(f, on) {
    if (!on) return null
    for (const p of hazards) {
      lp.copy(f).sub(p.pos).applyAxisAngle(up, -p.yaw)
      const h = p.hazard
      if (h.kind === 'feld') { if (Math.abs(lp.x) < h.w / 2 + 0.25 && Math.abs(lp.z) < h.d / 2 + 0.25 && lp.y > -0.4 && lp.y < 0.75) return p }
      else if (Math.abs(lp.x) < h.len / 2 + 0.3 && Math.abs(lp.x) > 0.4 && Math.abs(lp.z) < 0.55 && lp.y > h.hh - 1.45 && lp.y < h.hh + 0.4) return p
    }
    return null
  }
  // ---------- Bild ----------
  const mtx = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), ps = new THREE.Vector3()
  function render(dt, t, hazOn) {
    for (const p of parts) {
      if (!p.obj) continue
      p.obj.position.copy(p.pos); p.obj.rotation.y = p.yaw
      const c = p.crumble
      if (c) {
        if (c.st === 'shake') { p.obj.position.x += Math.sin(t * 70) * 0.05; p.obj.position.z += Math.cos(t * 63) * 0.05 }
        p.obj.scale.setScalar(c.st === 'back' ? ease(Math.min(1, c.t / 0.35)) : 1)
      }
      if (p.pad) { p.squish = Math.max(0, p.squish - dt * 4); const k = Math.sin(p.squish * Math.PI * 3) * p.squish; p.pad.scale.set(1 + k * 0.15, 1 - k * 0.6, 1 + k * 0.15) }
      if (p.beltTex) p.beltTex.offset.y = (p.beltTex.offset.y - dt * p.band.tempo / p.size[0] * (p.mulNow ?? 1)) % 1
      if (p.spikes) p.spikes.visible = hazOn
      if (p.flag) {
        const cp = checkpoints.find(c => c.part === p)
        cp.lift = Math.min(1, cp.lift + dt * (cp.active ? 1.8 : -3))
        p.flag.position.y = 0.75 + ease(Math.max(0, cp.lift)) * 1.65
        p.flagMesh.rotation.y = Math.sin(t * 3 + cp.i) * 0.18
        const want = cp.active ? 'l_fahne_an' : 'l_fahne_aus'; if (p.flagMesh.userData.footMat !== want) { p.flagMesh.userData.footMat = want; p.flagMesh.material = fmat(want, curStyle) }
      }
    }
    for (const s of stars) {
      if (s.taken) s.t += dt
      const k = s.taken ? Math.max(0, 1 - s.t / 0.45) : 1
      ps.copy(s.pos); ps.y += Math.sin(t * 2 + s.ph) * 0.15 + (s.taken ? s.t * 4 : 0)
      q.setFromAxisAngle(up, t * 2.2 + s.ph + (s.taken ? s.t * 20 : 0)); sc.setScalar(k * (s.taken ? 1 + s.t : 1))
      mtx.compose(ps, q, sc); starMesh.setMatrixAt(s.i, mtx)
      if (glows[s.i]) { glows[s.i].position.copy(ps); glows[s.i].visible = k > 0.02; glows[s.i].material.opacity = 0.85; glows[s.i].scale.setScalar(2.1 * k * (1 + Math.sin(t * 3 + s.ph) * 0.08)) }
      const sk = sparkles[s.i]
      if (sk) {
        const on = k > 0.02, tw = Math.pow(Math.max(0, Math.sin(t * 2.6 + s.ph * 3)), 6) // ab und zu ein heller Blitz
        sk.x.visible = on; sk.x.position.copy(ps); sk.x.material.rotation = t * 0.7 + s.ph
        sk.x.scale.setScalar(k * (1.9 + tw * 1.8)); sk.x.material.opacity = 0.6 + tw * 0.4
        sk.dots.forEach((d, j) => {
          const a = t * (1.6 + j * 0.35) + s.ph + j * 2.094, fl = Math.max(0, Math.sin(t * 5.3 + j * 1.7 + s.ph))
          d.visible = on; d.position.set(ps.x + Math.cos(a) * 0.78, ps.y + Math.sin(t * 1.9 + j * 2) * 0.35, ps.z + Math.sin(a) * 0.78)
          d.scale.setScalar(k * 0.42 * fl); d.material.rotation = a * 2; d.material.opacity = fl
        })
      }
    }
    starMesh.instanceMatrix.needsUpdate = true
    for (const c of coins) {
      if (c.taken) c.t += dt
      const k = c.taken ? Math.max(0, 1 - c.t / 0.3) : 1
      ps.copy(c.pos); ps.y += Math.sin(t * 2.5 + c.ph) * 0.08 + (c.taken ? c.t * 3 : 0)
      q.setFromAxisAngle(up, t * 3 + c.ph + (c.taken ? c.t * 30 : 0)); sc.setScalar(k)
      mtx.compose(ps, q, sc); coinMesh.setMatrixAt(c.i, mtx)
    }
    coinMesh.instanceMatrix.needsUpdate = true
    if (goal) { goal.disc.rotation.z -= dt * 1.6; goal.disc.scale.setScalar(1 + Math.sin(t * 2.4) * 0.03) }
    for (const s of clouds.sea || []) { s.userData.seaTex.offset.x += dt * 0.0016; s.userData.seaTex.offset.y += dt * 0.0009 }
  }
  let curStyle = style
  function setStyle(s) { curStyle = s; restyle(root, s); for (const p of parts) if (p.beltMesh) { const old = p.beltMesh.material; const m = makeMaterial(s, 'wheel', { color: 0xbfc5cc, map: p.beltTex }); p.beltMesh.material = settleMat(m); own.push(m); old?.dispose?.() } }
  function setShadows(on) { for (const m of staticMeshes) { m.castShadow = on && m.userData.group === 'base'; m.receiveShadow = on && m.userData.group !== 'wolke' } }
  function dispose() {
    for (const m of staticMeshes) m.geometry.dispose()
    root.traverse(o => { if (o.isMesh && o.geometry && !staticMeshes.includes(o)) o.geometry.dispose?.() })
    for (const x of own) x.dispose?.()
  }
  return { parts, byHandle, stars, coins, checkpoints, trees, goal, start, killY, bounds: bb, center: ctr, movers, hazards, step, carry, hazardAt, render, setStyle, setShadows, dispose, starMesh, coinMesh }
}

// Teile einer Parts-Sammlung je Material zu Meshes in einer Gruppe
function groupOf(P, style, shadows) {
  const g = new THREE.Group()
  for (const arr of Object.values(P.merged())) for (const [geo, key] of arr) { const m = fmesh(geo, key, style); m.castShadow = shadows; m.receiveShadow = shadows; g.add(m) }
  P.list.length = 0
  return g
}
// UVs in Metern für alle Teile ohne eigene UVs (Box/Zylinder haben 0..1-UVs → Bibliotheks-Bilder wären verzerrt)
function uvAll(P) { for (const e of P.list) if (!e.uvm) { if (!e.g.attributes.normal) e.g.computeVertexNormals(); uvMeters(e.g); e.uvm = true } }
// Fahne: Dreieck-Wimpel, leicht gewellt
function flagGeo() {
  const g = new THREE.PlaneGeometry(1.1, 0.7, 6, 2), p = g.attributes.position
  for (let i = 0; i < p.count; i++) { const x = p.getX(i) + 0.55, y = p.getY(i); p.setXYZ(i, x, y * (1 - x / 1.25), Math.sin(x * 4) * 0.06) }
  g.computeVertexNormals(); return g
}
