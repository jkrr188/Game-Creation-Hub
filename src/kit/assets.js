// Heruntergeladene 3D-Modelle (glTF/GLB) laden: skaliert auf eine Zielgröße, mittig, auf den Boden gestellt.
// Pfade sind relativ zum Spiel-Ordner: loadModel('assets/dirt-bike/model.glb', { spec, size: 2.1 })
// Nur eigene Dateien, keine fremden Adressen. Meshopt wird nur bei Bedarf aus dem lokalen Bundle geladen.
import * as THREE from 'three/webgpu'
import { isLib, libEntry, libSet, forgetLib, texReady, texSetFrom } from './materials.js'

const cache = new Map()

// 'assets/x/model.glb' → 'games/<slug>/assets/x/model.glb'
export function assetUrl(url, spec) {
  url = String(url || '')
  if (!url) throw new Error('Kein Modell-Pfad angegeben')
  if (/^[a-z][a-z0-9+.-]*:|^\/\//i.test(url)) throw new Error(`Modelle nur aus dem Spiel-Ordner laden, keine fremden Adressen: ${url}`)
  if (url.split(/[\\/]/).includes('..')) throw new Error(`Ungültiger Modell-Pfad: ${url}`)
  if (url.startsWith('/') || url.startsWith('games/')) return url.replace(/^\//, '')
  const slug = spec?.slug
  return slug ? `games/${slug}/${url.replace(/^\.\//, '')}` : url
}

async function loadGltf(url) {
  const r = await fetch(url)
  if (!r.ok) throw new Error(`Modell nicht gefunden: ${url} (HTTP ${r.status})`)
  const buf = await r.arrayBuffer()
  // Erweiterungen prüfen, bevor der Loader es mit unklarer Meldung abbricht
  const head = new Uint8Array(buf, 0, Math.min(4, buf.byteLength))
  let json
  if (String.fromCharCode(...head) === 'glTF') {
    const dv = new DataView(buf), len = dv.getUint32(12, true)
    json = JSON.parse(new TextDecoder().decode(new Uint8Array(buf, 20, len)))
  } else json = JSON.parse(new TextDecoder().decode(buf))
  const ext = [...(json.extensionsRequired || []), ...(json.extensionsUsed || [])]
  const bad = ext.find(x => /draco|basisu/i.test(x))
  if (bad) throw new Error(`Modell ${url} ist komprimiert (${bad}). Dafür gibt es hier keinen Decoder – bitte ein anderes Modell nehmen.`)
  const { GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js')
  const base = url.slice(0, url.lastIndexOf('/') + 1)
  const loader=new GLTFLoader()
  if(ext.includes('EXT_meshopt_compression')){
    const {MeshoptDecoder}=await import('three/addons/libs/meshopt_decoder.module.js')
    loader.setMeshoptDecoder(MeshoptDecoder)
  }
  return new Promise((res, rej) => loader.parse(buf, base, res, e => rej(new Error(`Modell ${url} ließ sich nicht lesen: ${e?.message || e}`))))
}

/**
 * Lädt ein Modell und gibt eine fertige Gruppe zurück (jedes Mal eine eigene Kopie).
 * size: Zielgröße in Metern für die längste Seite (oder fit: 'x' | 'y' | 'z' für eine bestimmte Achse)
 * ground: true = Unterkante auf y = 0, sonst Mitte auf 0. rotateY: Drehung in Grad (z. B. 90, wenn es seitlich steht)
 * y: zusätzlicher Höhenversatz in Metern. shadows: Schatten werfen/empfangen. scale: feste Vergrößerung (statt size).
 */
export async function loadModel(url, { spec, lod, size = 1, scale, fit = 'max', ground = true, rotateY = 0, y = 0, shadows = true, hide, only } = {}) {
  const simplified=lod&&['low','medium'].includes(spec?.quality)&&!hide&&!only
  const full = assetUrl(simplified?lod:url, spec)
  if (!cache.has(full)) cache.set(full, loadGltf(full).catch(e => { cache.delete(full); throw e }))
  const gltf = await cache.get(full)
  let inner
  let skinned = false; gltf.scene.traverse(o => { if (o.isSkinnedMesh) skinned = true })
  if (skinned) { const { clone } = await import('three/addons/utils/SkeletonUtils.js'); inner = clone(gltf.scene) } else inner = gltf.scene.clone(true)
  // hide: Knoten-Namen, die wegfallen (z. B. mitgelieferte Bodenplatte), vor dem Vermessen
  for (const name of hide || []) inner.getObjectByName(name)?.removeFromParent()
  // only: nur diesen Knoten nehmen (z. B. eine Farbe aus einer Datei mit mehreren Varianten), Lage bleibt
  if (only) {
    inner.updateMatrixWorld(true)
    const node = inner.getObjectByName(only)
    if (!node) throw new Error(`Modell ${url}: Teil „${only}“ fehlt`)
    const holder = new THREE.Group(); holder.applyMatrix4(node.parent.matrixWorld); holder.add(node); inner = holder
  }
  const turn = new THREE.Group(); turn.add(inner); turn.rotation.y = THREE.MathUtils.degToRad(rotateY || 0)
  turn.updateMatrixWorld(true)
  const box = new THREE.Box3().setFromObject(turn), dim = box.getSize(new THREE.Vector3())
  const along = fit === 'x' ? dim.x : fit === 'y' ? dim.y : fit === 'z' ? dim.z : Math.max(dim.x, dim.y, dim.z)
  const s = scale > 0 ? scale : along > 1e-6 ? size / along : 1 // scale = feste Vergrößerung statt Zielgröße
  const c = box.getCenter(new THREE.Vector3())
  const out = new THREE.Group(); out.name = 'model:' + url
  turn.position.set(-c.x * s, (ground ? -box.min.y : -c.y) * s + (y || 0), -c.z * s); turn.scale.setScalar(s)
  out.add(turn)
  out.traverse(o => { if (o.isMesh) { o.castShadow = !!shadows; o.receiveShadow = !!shadows; o.frustumCulled = true } })
  if(!simplified && !skinned && !gltf.animations?.length && spec?.runtime==='moto' && ['low','medium'].includes(spec.quality)){
    try {const {simplifyVisuals}=await import('./mesh-budget.js');await simplifyVisuals(out,spec.quality)}
    catch(e){console.warn('Originalmodell bleibt aktiv',e.message)}
  }
  out.userData.model = { url: full, size, scale: s, dims: [dim.x * s, dim.y * s, dim.z * s] }
  return out
}

// Spec-Eintrag lesen: 'assets/x.glb' oder { url, size, rotateY, y, fit }
export function modelSpec(v, defaults = {}) {
  if (!v) return null
  if (typeof v === 'string') return { ...defaults, url: v }
  if (typeof v === 'object' && (v.url || v.src)) return { ...defaults, ...v, url: v.url || v.src }
  return null
}

// Fehler sichtbar machen (Chat zeigt dann „Claude reparieren lassen“), Spiel läuft mit dem eingebauten Modell weiter.
export function reportModelError(e, hud, msg = 'Modell fehlt – eingebautes genommen') {
  console.error(e)
  hud?.toast?.(msg, 2200)
  try { window.dispatchEvent(new ErrorEvent('error', { error: e, message: e?.message || String(e) })) } catch { }
}

// ---------- Böden (Texturen) ----------
// Ordner mit color.jpg (+ normal.jpg, rough.jpg, ao.jpg), so wie „Modelle suchen“ ihn anlegt.
// Welche Bilder es gibt, steht in herkunft.json (maps); ohne die Datei wird nur color.jpg geladen.
// 'lib:<id>' = Material aus der eingebauten Bibliothek (assets/library, siehe materials.js).
const texCache = new Map()
// tint = Farbe zum Abtönen, metal = Metallanteil, styles = nur in diesen Art-Styles (z. B. ['realistic']), sonst Stil-Boden
const withExtra = (set, gs) => {
  if (!gs || (gs.tint == null && gs.metal == null && !gs.styles)) return set
  const styles = gs.styles == null ? undefined : [].concat(gs.styles)
  return { ...set, tint: gs.tint, metal: gs.metal ?? set.metal, styles }
}
async function whenLoaded(set) { await Promise.all([set.map, set.normalMap, set.roughnessMap, set.aoMap].filter(Boolean).map(texReady)); return set }
export async function loadTextureSet(path, { spec, gs } = {}) {
  if (isLib(path)) {
    const set = libSet(path)
    try { await whenLoaded(set) } catch (e) { forgetLib(path); throw new Error(`Bibliothek ${path} ließ sich nicht laden: ${e.message}`) }
    return withExtra(set, gs)
  }
  let dir = assetUrl(path, spec)
  if (/\.(jpe?g|png|webp)$/i.test(dir)) dir = dir.slice(0, dir.lastIndexOf('/') + 1)
  if (!dir.endsWith('/')) dir += '/'
  if (!texCache.has(dir)) texCache.set(dir, (async () => {
    let maps = ['color']
    try { const r = await fetch(dir + 'herkunft.json'); if (r.ok) { const h = await r.json(); if (Array.isArray(h.maps)) maps = h.maps.filter(m => ['color', 'normal', 'rough', 'ao'].includes(m)) } } catch { }
    if (!maps.includes('color')) throw new Error(`Boden ${dir} hat kein Farbbild (color.jpg)`)
    return whenLoaded(texSetFrom(dir, maps))
  })().catch(e => { texCache.delete(dir); throw new Error(`Boden ${dir} ließ sich nicht laden: ${e.message}`) }))
  return withExtra(await texCache.get(dir), gs)
}
// Spec-Eintrag lesen: 'assets/x/' oder { texture, tile, repeat }
// 'lib:gras_kurz' oder { texture: 'lib:gras_kurz', tile, tint, metal }: ohne tile/repeat gilt die echte Kachelgröße.
export function groundSpec(v) {
  if (!v) return null
  let g = null
  if (typeof v === 'string') g = { texture: v }
  else if (typeof v === 'object' && (v.texture || v.url)) g = { ...v, texture: v.texture || v.url }
  if (g && isLib(g.texture) && !(g.tile > 0) && !(g.repeat > 0)) g.tile = libEntry(g.texture).scale
  return g
}

// ---------- Himmel (HDRI) ----------
// world.sky: { hdri: 'assets/x/sky.hdr', intensity: 1, background: true }. Liefert eine Equirect-Textur
// für scene.environment (Spiegelungen/Licht) und scene.background.
const skyCache = new Map()
export function skySpec(v) {
  if (!v) return null
  if (typeof v === 'string') return { hdri: v }
  if (typeof v === 'object' && (v.hdri || v.url)) return { ...v, hdri: v.hdri || v.url }
  return null
}
export async function loadSky(v, { spec } = {}) {
  const s = skySpec(v); if (!s) return null
  // 'lib:abendrot' / 'lib:mittag_wolken' = eingebauter Himmel (assets/library/himmel/<id>/sky.hdr, CC0)
  const url = isLib(s.hdri) ? `assets/library/himmel/${s.hdri.slice(4).replace(/[^a-z0-9_-]/gi, '')}/sky.hdr` : assetUrl(s.hdri, spec)
  if (!skyCache.has(url)) skyCache.set(url, (async () => {
    const r = await fetch(url)
    if (!r.ok) throw new Error(`Himmel nicht gefunden: ${url} (HTTP ${r.status})`)
    const buf = await r.arrayBuffer()
    const { HDRLoader } = await import('three/addons/loaders/HDRLoader.js')
    const d = new HDRLoader().parse(buf)
    const t = new THREE.DataTexture(d.data, d.width, d.height, THREE.RGBAFormat, d.type)
    t.colorSpace = THREE.LinearSRGBColorSpace; t.minFilter = t.magFilter = THREE.LinearFilter; t.generateMipmaps = false; t.flipY = true
    t.mapping = THREE.EquirectangularReflectionMapping; t.needsUpdate = true
    // Horizont-Farbe (Mittel knapp über dem Horizont) → Nebelfarbe passt zum Himmel
    const half = d.type === THREE.HalfFloatType, f = half ? THREE.DataUtils.fromHalfFloat : v => v, c = [0, 0, 0]; let n = 0
    for (let y = Math.floor(d.height * 0.46); y < Math.floor(d.height * 0.5); y++) for (let x = 0; x < d.width; x += 4) { const i = (y * d.width + x) * 4; c[0] += f(d.data[i]); c[1] += f(d.data[i + 1]); c[2] += f(d.data[i + 2]); n++ }
    t.userData.horizon = new THREE.Color(c[0] / n, c[1] / n, c[2] / n)
    return t
  })().catch(e => { skyCache.delete(url); throw new Error(`Himmel ${url} ließ sich nicht laden: ${e.message}`) }))
  return { tex: await skyCache.get(url), intensity: Number(s.intensity) > 0 ? Number(s.intensity) : 1, background: s.background !== false, styles: s.styles == null ? null : [].concat(s.styles), rotateY: Number(s.rotateY) || 0 }
}

// ---------- Kollision aus einem Modell ----------
// Sammelt alle Dreiecke (Welt-Koordinaten) eines geladenen Modells für einen festen Rapier-Trimesh.
export function collectTriangles(obj, maxTris = 300000) {
  obj.updateMatrixWorld(true)
  const meshes = []; let tris = 0
  obj.traverse(o => {
    if (!o.isMesh || o.isSkinnedMesh || o.userData.noCollide || !o.geometry?.attributes?.position) return
    const g = o.geometry, n = (g.index ? g.index.count : g.attributes.position.count) / 3 | 0
    tris += n * (o.isInstancedMesh ? o.count : 1); meshes.push(o)
  })
  if (tris > maxTris) throw new Error(`Die Strecke hat zu viele Dreiecke für die Kollision (${Math.round(tris / 1000)} k, höchstens ${Math.round(maxTris / 1000)} k). Nimm ein einfacheres Modell oder setz collide: false.`)
  if (!tris) throw new Error('Das Modell hat keine Flächen für die Kollision.')
  const verts = [], idx = [], v = new THREE.Vector3(), m = new THREE.Matrix4(), im = new THREE.Matrix4()
  for (const o of meshes) {
    const g = o.geometry, pos = g.attributes.position, count = o.isInstancedMesh ? o.count : 1
    for (let k = 0; k < count; k++) {
      m.copy(o.matrixWorld); if (o.isInstancedMesh) { o.getMatrixAt(k, im); m.multiply(im) }
      const base = verts.length / 3
      for (let i = 0; i < pos.count; i++) { v.fromBufferAttribute(pos, i).applyMatrix4(m); verts.push(v.x, v.y, v.z) }
      if (g.index) for (let i = 0; i + 2 < g.index.count; i += 3) idx.push(base + g.index.getX(i), base + g.index.getX(i + 1), base + g.index.getX(i + 2))
      else for (let i = 0; i + 2 < pos.count; i += 3) idx.push(base + i, base + i + 1, base + i + 2)
    }
  }
  return { vertices: new Float32Array(verts), indices: new Uint32Array(idx), triangles: idx.length / 3 }
}
