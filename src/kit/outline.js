// Umriss-Linien für Toon/Comic/Aquarell („inverted hull“): jedes feste Mesh bekommt ein Kind mit derselben Form, nur Rückseiten,
// entlang geglätteter Normalen ein Stück nach außen geschoben. Die Breite rechnet der Shader je Ecke aus dem Abstand zur Kamera
// (≈ gleich viele Pixel nah und fern, bezogen auf 1080 Zeilen) → Linien sitzen fest am Objekt, flimmern nicht wie Bildschirm-Kanten.
// Geht auch mit SkinnedMesh (Soldaten) und InstancedMesh (Bau-Kit). Nicht auf Teilchen, Glas, Böden, offene Flächen, Fern-LOD, > 60k Dreiecke.
// post.js ruft update() jeden Frame: Stilwechsel → sofort, sonst alle 20 Frames neue Meshes nachziehen. Hüllen tragen userData.isHull.
import * as THREE from 'three/webgpu'
import { positionLocal, normalLocal, modelWorldMatrix, cameraPosition, cameraProjectionMatrix, uniform, vec4, float, mix, smoothstep, Fn } from 'three/tsl'

const MAX_TRIS = 60000, MAX_INST_TRIS = 400000
const SKIP_ROLES = new Set(['ground', 'groundLine', 'glass'])
const SKIP_FOOT = new Set(['decal', 'flash', 'tracer', 'laser', 'lens', 'brass'])
const FLAT = new Set(['PlaneGeometry', 'ShapeGeometry', 'CircleGeometry', 'RingGeometry'])

// Ein Material für alle Hüllen (Breite/Farbe als Uniform je Stil). colorNode/positionNode: TSL.
const U = { w: uniform(2), col: uniform(new THREE.Color(0, 0, 0)), farK: uniform(0.4), h: uniform(1080) }
let material = null
function hullMaterial() {
  if (material) return material
  const m = new THREE.MeshBasicNodeMaterial({ side: THREE.BackSide })
  m.colorNode = vec4(U.col, 1)
  m.positionNode = Fn(() => {
    const p = positionLocal // schon mit Knochen/Instanz verschoben
    const d = cameraPosition.distance(modelWorldMatrix.mul(vec4(p, 1)).xyz)
    // Ein Bild-Pixel in Metern: perspektivisch 2·d/(P11·H), orthografisch 2/(P11·H); H = Bildhöhe, höchstens 1080 (darüber wachsen Linien mit, wie die Bildschirm-Kanten)
    const ortho = cameraProjectionMatrix.element(3).element(3)
    const px = mix(d, float(1), ortho).mul(2).div(cameraProjectionMatrix.element(1).element(1).mul(U.h))
    const far = mix(float(1), U.farK, smoothstep(50, 150, d)) // fern dünner (wie die Bildschirm-Kanten)
    // Objekt-Maßstab herausrechnen (Verschiebung passiert in lokalen Koordinaten)
    const sc = modelWorldMatrix.element(0).xyz.length().add(modelWorldMatrix.element(1).xyz.length()).add(modelWorldMatrix.element(2).xyz.length()).div(3).max(1e-4)
    return p.add(normalLocal.normalize().mul(px.mul(U.w).mul(far).div(sc)))
  })()
  m.fog = true
  m.userData.outlineHull = true // post.js: Hüllen schreiben keine Normalen (sonst doppelte Bildschirm-Kanten)
  material = m
  return m
}

// Geglättete Normalen je Geometrie (Ecken einer Kiste zeigen schräg nach außen → keine Lücken an harten Kanten).
// Dabei offene Ränder zählen: offene Flächen (einzelne Vierecke, Fassaden ohne Rückseite) würden von hinten als schwarze Fläche sichtbar.
const geoCache = new WeakMap()
function hullGeometry(g) {
  if (geoCache.has(g)) return geoCache.get(g)
  let out = null
  try { out = buildHullGeometry(g) } catch (e) { console.warn('Umriss: Geometrie geht nicht', e) }
  geoCache.set(g, out)
  if (out) g.addEventListener('dispose', () => { geoCache.delete(g); out.dispose() })
  return out
}
function buildHullGeometry(g) {
  const pos = g.attributes.position, nor = g.attributes.normal, n = pos.count
  const ids = new Int32Array(n), map = new Map()
  for (let i = 0; i < n; i++) {
    const k = `${Math.round(pos.getX(i) * 2000)},${Math.round(pos.getY(i) * 2000)},${Math.round(pos.getZ(i) * 2000)}`
    let id = map.get(k); if (id === undefined) { id = map.size; map.set(k, id) } ids[i] = id
  }
  // Je Punkt: Summe der verschiedenen Normalen (gleiche Normale an doppelten Ecken nur einmal)
  const nu = map.size, sum = new Float32Array(nu * 3), seen = new Array(nu)
  for (let i = 0; i < n; i++) {
    const id = ids[i], x = nor.getX(i), y = nor.getY(i), z = nor.getZ(i), l = Math.hypot(x, y, z) || 1
    const nx = x / l, ny = y / l, nz = z / l
    let list = seen[id], dup = false
    if (list) { for (let j = 0; j < list.length; j += 3) if (list[j] * nx + list[j + 1] * ny + list[j + 2] * nz > 0.999) { dup = true; break } } else list = seen[id] = []
    if (dup) continue
    list.push(nx, ny, nz); sum[id * 3] += nx; sum[id * 3 + 1] += ny; sum[id * 3 + 2] += nz
  }
  const arr = new Float32Array(n * 3)
  for (let i = 0; i < n; i++) {
    const id = ids[i]; let x = sum[id * 3], y = sum[id * 3 + 1], z = sum[id * 3 + 2]; const l = Math.hypot(x, y, z)
    if (l < 1e-5) { x = nor.getX(i); y = nor.getY(i); z = nor.getZ(i) } else { x /= l; y /= l; z /= l }
    arr[i * 3] = x; arr[i * 3 + 1] = y; arr[i * 3 + 2] = z
  }
  // Offene Ränder: Kante gehört nur zu einem Dreieck
  const idx = g.index, tri = idx ? idx.count : n, edges = new Map()
  const v = k => ids[idx ? idx.getX(k) : k]
  for (let t = 0; t + 2 < tri; t += 3) {
    const a = v(t), b = v(t + 1), c = v(t + 2)
    for (const [p, q] of [[a, b], [b, c], [c, a]]) { if (p === q) continue; const key = p < q ? p * 67108864 + q : q * 67108864 + p; edges.set(key, (edges.get(key) || 0) + 1) }
  }
  let open = 0; for (const c of edges.values()) if (c === 1) open++
  if (open > edges.size * 0.06) return null // ein paar offene Kanten (Unterseite fehlt) sind egal
  const h = new THREE.BufferGeometry()
  h.setAttribute('position', pos)
  for (const k of ['skinIndex', 'skinWeight']) if (g.attributes[k]) h.setAttribute(k, g.attributes[k])
  h.setAttribute('normal', new THREE.BufferAttribute(arr, 3))
  if (idx) h.setIndex(idx)
  h.setDrawRange(g.drawRange.start, g.drawRange.count)
  if (!g.boundingSphere) g.computeBoundingSphere()
  if (!g.boundingBox) g.computeBoundingBox()
  h.boundingSphere = g.boundingSphere; h.boundingBox = g.boundingBox
  return h
}

const opaque = m => m && !m.transparent && !m.polygonOffset && m.opacity >= 1 && m.side === THREE.FrontSide && m.blending === THREE.NormalBlending && m.depthWrite !== false && m.depthTest !== false && !m.wireframe && m.visible !== false && !m.userData?.outlineHull
function eligible(o) {
  if (!o.isMesh || o.userData.isHull || o.userData.noOutline || o.name === 'fx-teilchen') return false
  if (SKIP_ROLES.has(o.userData.role) || SKIP_FOOT.has(o.userData.footMat)) return false
  if (o.isSkinnedMesh && !o.skeleton) return false
  const g = o.geometry
  if (!g?.isBufferGeometry || !g.attributes.position || !g.attributes.normal || FLAT.has(g.type) || Object.keys(g.morphAttributes || {}).length) return false
  const tris = (g.index ? g.index.count : g.attributes.position.count) / 3
  if (tris > MAX_TRIS || tris < 4 || (o.isInstancedMesh && tris * o.count > MAX_INST_TRIS)) return false
  return Array.isArray(o.material) ? o.material.every(opaque) : opaque(o.material)
}
const NO = { get: () => false, set() { } }
function addHull(o) {
  const geo = hullGeometry(o.geometry); if (!geo) return null
  const mat = hullMaterial()
  let h
  if (o.isSkinnedMesh) { h = new THREE.SkinnedMesh(geo, mat); h.bindMode = o.bindMode; h.bind(o.skeleton, o.bindMatrix) }
  else if (o.isInstancedMesh) { h = new THREE.InstancedMesh(geo, mat, 0); h.instanceMatrix = o.instanceMatrix; h.count = o.count; h.frustumCulled = false }
  else { h = new THREE.Mesh(geo, mat); h.frustumCulled = o.frustumCulled }
  h.name = 'umriss'; h.userData.isHull = true; h.userData.noCollide = true; h.userData.geo = o.geometry
  h.raycast = () => { }
  Object.defineProperty(h, 'castShadow', NO); Object.defineProperty(h, 'receiveShadow', NO)
  h.renderOrder = o.renderOrder; h.layers.mask = o.layers.mask
  o.add(h); o.userData.outlineHull = h
  return h
}
function dropHull(o) { const h = o.userData.outlineHull; if (h) { h.parent?.remove(h); delete o.userData.outlineHull } }

export function createOutlines(scene) {
  let active = '', frame = 0, count = 0
  // Alle Meshes durchgehen: neue bekommen eine Hülle, unpassende (Material jetzt durchsichtig …) verlieren sie; Fern-LOD-Gruppen ('fern…') nie
  function sync(on) {
    const add = [], drop = [], keep = []
    const walk = (o, fern) => {
      if (o.userData.isHull) return
      fern = fern || (o.name && o.name.startsWith('fern'))
      if (o.isMesh) {
        const h = o.userData.outlineHull
        if (on && !fern && eligible(o) && o.userData.outlineHullOk !== o.geometry) { if (!h || h.parent !== o || h.userData.geo !== o.geometry) add.push(o); else keep.push(o) }
        else if (h) drop.push(o)
      }
      for (const c of o.children) walk(c, fern)
    }
    walk(scene, false)
    for (const o of drop) dropHull(o)
    count = keep.length
    for (const o of add) {
      if (o.userData.outlineHull) dropHull(o)
      if (addHull(o)) count++; else o.userData.outlineHullOk = o.geometry // Geometrie taugt nicht (offen) → nicht jedes Mal neu prüfen
    }
    for (const o of keep) { const h = o.userData.outlineHull; if (h.isInstancedMesh) { h.instanceMatrix = o.instanceMatrix; h.count = o.count } }
  }
  return {
    get count() { return count },
    // look = STYLE_LOOK[style].hull ({ w, col, far }) oder null; on = Stil-Effekte nicht ausgeschaltet; height = Bildhöhe in Render-Pixeln
    update(style, look, on, height = 1080) {
      U.h.value = Math.max(1, Math.min(1080, height))
      const want = look && on ? style : ''
      if (want !== active) {
        active = want; frame = 0
        if (want) { U.w.value = look.w; U.col.value.setRGB(...(look.col || [0, 0, 0])); U.farK.value = look.far ?? 0.4 }
        hullMaterial().visible = !!want
        sync(!!want); if (!want) count = 0
        return
      }
      if (want && ++frame % 20 === 0) sync(true)
    },
  }
}
