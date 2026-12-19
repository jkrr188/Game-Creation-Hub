// Geteilte Materialien für das Zu-Fuß-Kit: ein Material je (Stil, Schlüssel), egal wie viele Meshes es nutzen.
// Meshes tragen userData.footMat = Schlüssel (keine Stil-Rolle → applyStyle fasst sie nicht an); restyle() tauscht alle.
// Bibliotheks-Materialien erwarten UVs in Metern (boxGeo/uvMeters), dann teilen sich alle Wände eines Typs ein Material.
import * as THREE from 'three/webgpu'
import { attribute, dot, float, normalView, positionViewDirection, pow, saturate, vec3 } from 'three/tsl'
import { makeMaterial, styleBase, styleIn } from '../styles.js'
import { libSet } from '../materials.js'

// Schlüssel → Beschreibung. 'lib:<id>' geht immer (UV in Metern, echte Kachelgröße).
const DEFS = {
  gunmetal: { lib: 'metall_gebuerstet', tint: 0x4a4e55, metal: 0.85, rough: 0.42, role: 'metal', tile: 0.35 },
  gunblack: { color: 0x1d1f22, rough: 0.55, metal: 0.25, role: 'metal' },
  polymer: { lib: 'beton_glatt', tint: 0x2b2d30, rough: 0.78, metal: 0, role: 'wheel', tile: 0.3 }, // fein genarbter Kunststoff statt glatter Farbe
  tan: { color: 0x8a7556, rough: 0.8, metal: 0, role: 'crate' },
  wood: { lib: 'holz_dunkel', tint: 0xb88a60, rough: 0.6, role: 'crate', tile: 0.6 },
  brass: { color: 0xc9a14a, rough: 0.3, metal: 1, role: 'metal' },
  glove: { color: 0x2b2a28, rough: 0.85, metal: 0, role: 'wheel' },
  sleeve: { color: 0x4f5640, rough: 0.9, metal: 0, role: 'tree' },
  lens: { color: 0x0c1a22, rough: 0.05, metal: 0.6, role: 'glass', emissive: 0x0a2230, ei: 0.4 },
  laser: { color: 0xff2a1a, emissive: 0xff2a1a, ei: 6, role: 'glass', basic: true },
  sight: { color: 0x8dff5a, basic: true, mul: 1.15 }, // Leuchtpunkte auf Kimme und Korn (auch nachts lesbar)
  flash: { color: 0xffc66b, basic: true, additive: true, mul: 6 },
  tracer: { color: 0xffd49a, basic: true, additive: true, mul: 5 },
  soldier: { color: 0xffffff, rough: 0.85, metal: 0, role: 'enemy', vc: true },
  soldierHit: { color: 0xffe2d8, rough: 0.6, metal: 0, role: 'enemy', vc: true, emissive: 0x2a0707, ei: 0.5 }, // kurzer Treffer-Schimmer, kein Comic-Rot
  grenade: { color: 0x3b4a2c, rough: 0.6, metal: 0.3, role: 'metal' },
  warhead: { color: 0x59633f, rough: 0.55, metal: 0.4, role: 'metal' },
  decal: { decal: true },
  crate: { lib: 'moebelholz', tint: 0xc7a27a, role: 'crate' },
  pickup: { color: 0x3d5a2c, rough: 0.6, metal: 0.2, role: 'crate', emissive: 0x2a3a10, ei: 0.3 },
}
// alte Materialien des Schlüssels freigeben (GPU), restyle() baut sie beim nächsten Zugriff neu
export const defineMat = (key, def) => { DEFS[key] = def; for (const m of cache.values()) { m.get(key)?.dispose?.(); m.delete(key) } }

const cache = new Map() // style → Map(key → Material)
let bulletTex = null
function bulletHole() {
  if (bulletTex) return bulletTex
  const c = document.createElement('canvas'); c.width = c.height = 64
  const g = c.getContext('2d')
  const r = g.createRadialGradient(32, 32, 0, 32, 32, 30)
  r.addColorStop(0, 'rgba(10,8,6,1)'); r.addColorStop(0.18, 'rgba(15,12,10,1)'); r.addColorStop(0.3, 'rgba(40,34,30,.85)'); r.addColorStop(0.62, 'rgba(70,62,55,.35)'); r.addColorStop(1, 'rgba(70,62,55,0)')
  g.fillStyle = r; g.fillRect(0, 0, 64, 64)
  g.strokeStyle = 'rgba(20,16,12,.7)'; g.lineWidth = 1.2
  let s = 99; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  for (let i = 0; i < 7; i++) { const a = rnd() * 6.28, l = 10 + rnd() * 14; g.beginPath(); g.moveTo(32 + Math.cos(a) * 6, 32 + Math.sin(a) * 6); g.lineTo(32 + Math.cos(a + 0.2) * l, 32 + Math.sin(a + 0.2) * l); g.stroke() }
  bulletTex = new THREE.CanvasTexture(c); bulletTex.colorSpace = THREE.SRGBColorSpace
  return bulletTex
}

function build(style, key) {
  const d = DEFS[key] || (key.startsWith('lib:') ? { lib: key.slice(4) } : { color: 0xff00ff })
  if (d.decal) {
    const m = new THREE.MeshStandardMaterial({ map: bulletHole(), transparent: false, alphaTest: 0.35, roughness: 0.9, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4, depthWrite: false })
    return m
  }
  if (d.basic) {
    const m = new THREE.MeshBasicMaterial({ color: new THREE.Color(d.color).multiplyScalar(d.mul || d.ei || 1), transparent: !!d.additive, depthWrite: !d.additive, blending: d.additive ? THREE.AdditiveBlending : THREE.NormalBlending, toneMapped: false, side: THREE.DoubleSide, fog: false })
    return m
  }
  // colors: { toon, lowpoly } = eigene Farbe je Stil; styles: ['realistic'] = Bild nur in diesen Stilen; set = fertiger Bildsatz (z. B. world.ground)
  const opts = { color: d.colors?.[style] ?? d.colors?.[styleBase(style)] ?? d.color }
  if ((d.lib || d.set) && styleIn(d.styles, style)) {
    let s; try { s = d.set || libSet(d.lib) } catch { s = null }
    if (s) { opts.texSet = d.tint != null || d.metal != null ? { ...s, tint: d.tint, metal: d.metal ?? s.metal } : s; opts.texRepeat = 1 / (d.tile || s.scale || 2) }
  }
  if (d.vc) opts.vertexColors = true
  if (d.emissive) { opts.emissive = d.emissive; opts.emissiveIntensity = d.ei ?? 1 }
  const m = makeMaterial(style, d.role || 'wall', opts)
  if (!opts.texSet && 'roughness' in m) { if (d.rough != null) m.roughness = d.rough; if (d.metal != null) m.metalness = d.metal }
  else if (opts.texSet && 'roughness' in m && d.rough != null && styleBase(style) !== 'realistic') m.roughness = d.rough
  if (d.vc && styleBase(style) !== 'realistic') m.color.set(0xffffff) // Farben kommen aus den Vertex-Farben
  // Gegner lesbar machen: Neon leuchtet in den Uniformfarben mit Magenta-Rand, Comic bekommt einen warmen Lichtrand
  if (key === 'soldier' || key === 'soldierHit') {
    const rand = pow(float(1).sub(saturate(dot(normalView, positionViewDirection))), 2.5), hit = key === 'soldierHit' ? 1 : 0
    if (style === 'neon') { m.emissive?.set(0x000000); m.emissiveNode = attribute('color', 'vec3').mul(0.55 + hit).add(vec3(1, 0.12, 0.75).mul(rand).mul(1.6)) }
    else if (style === 'comic') m.emissiveNode = vec3(1, 0.9, 0.7).mul(rand).mul(0.45).add(vec3(1, 0.85, 0.75).mul(hit * 0.5))
  }
  return m
}
// three: Texture.clone() setzt needsUpdate – eine Kachel-Kopie eines noch ladenden Bibliotheksbilds hätte dann
// version 1 ohne Bild, und der Renderer bricht ab („reading 'complete'“). Solche Kopien zurück auf „noch nicht da“;
// refreshRepeats() lädt sie hoch, sobald das Bild da ist.
const MAPS = ['map', 'normalMap', 'roughnessMap', 'aoMap', 'metalnessMap', 'emissiveMap']
export function settleMat(m) { for (const k of MAPS) { const t = m?.[k]; if (t?.isTexture && t.image == null && t.version > 0) t.version = 0 } return m }
export function settleTree(root) { root.traverse(o => { if (o.material) for (const m of [].concat(o.material)) settleMat(m) }) }
export function fmat(key, style) {
  let m = cache.get(style); if (!m) cache.set(style, (m = new Map()))
  if (!m.has(key)) m.set(key, settleMat(build(style, key)))
  return m.get(key)
}
// Mesh mit geteiltem Material (folgt restyle)
export function fmesh(geo, key, style) { const o = new THREE.Mesh(geo, fmat(key, style)); o.userData.footMat = key; return o }
export function restyle(root, style) { root.traverse(o => { if (o.userData.footMat && o.material) o.material = fmat(o.userData.footMat, style) }) }
export function disposeMats() { for (const m of cache.values()) for (const x of m.values()) x.dispose?.(); cache.clear() }

// Box mit UVs in Metern (jede Fläche: u/v = echte Breite/Höhe) → Bibliotheks-Material kachelt in echter Größe
export function boxGeo(w, h, d) {
  const g = new THREE.BoxGeometry(w, h, d)
  const uv = g.attributes.uv, dims = [[d, h], [d, h], [w, d], [w, d], [w, h], [w, h]] // +x -x +y -y +z -z
  for (let f = 0; f < 6; f++) for (let i = 0; i < 4; i++) { const k = f * 4 + i; uv.setXY(k, uv.getX(k) * dims[f][0], uv.getY(k) * dims[f][1]) }
  return g
}
// UVs beliebiger Geometrie in Metern (Würfel-Projektion nach Normalen), z. B. für gemergte Wände
export function uvMeters(g) {
  const p = g.attributes.position, n = g.attributes.normal, uv = new Float32Array(p.count * 2)
  for (let i = 0; i < p.count; i++) {
    const ax = Math.abs(n.getX(i)), ay = Math.abs(n.getY(i)), az = Math.abs(n.getZ(i))
    const [u, v] = ay >= ax && ay >= az ? [p.getX(i), p.getZ(i)] : ax >= az ? [p.getZ(i), p.getY(i)] : [p.getX(i), p.getY(i)]
    uv[i * 2] = u; uv[i * 2 + 1] = v
  }
  g.setAttribute('uv', new THREE.BufferAttribute(uv, 2)); return g
}
