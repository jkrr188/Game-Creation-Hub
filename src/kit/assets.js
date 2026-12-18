// Heruntergeladene 3D-Modelle (glTF/GLB) laden: skaliert auf eine Zielgröße, mittig, auf den Boden gestellt.
// Pfade sind relativ zum Spiel-Ordner: loadModel('assets/dirt-bike/model.glb', { spec, size: 2.1 })
// Nur eigene Dateien, keine fremden Adressen. Draco/Meshopt-komprimierte Modelle gehen nicht (kein Decoder per CDN).
import * as THREE from 'three/webgpu'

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
  const bad = ext.find(x => /draco|meshopt|basisu/i.test(x))
  if (bad) throw new Error(`Modell ${url} ist komprimiert (${bad}). Dafür gibt es hier keinen Decoder – bitte ein anderes Modell nehmen.`)
  const { GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js')
  const base = url.slice(0, url.lastIndexOf('/') + 1)
  return new Promise((res, rej) => new GLTFLoader().parse(buf, base, res, e => rej(new Error(`Modell ${url} ließ sich nicht lesen: ${e?.message || e}`))))
}

/**
 * Lädt ein Modell und gibt eine fertige Gruppe zurück (jedes Mal eine eigene Kopie).
 * size: Zielgröße in Metern für die längste Seite (oder fit: 'x' | 'y' | 'z' für eine bestimmte Achse)
 * ground: true = Unterkante auf y = 0, sonst Mitte auf 0. rotateY: Drehung in Grad (z. B. 90, wenn es seitlich steht)
 * y: zusätzlicher Höhenversatz in Metern. shadows: Schatten werfen/empfangen.
 */
export async function loadModel(url, { spec, size = 1, fit = 'max', ground = true, rotateY = 0, y = 0, shadows = true } = {}) {
  const full = assetUrl(url, spec)
  if (!cache.has(full)) cache.set(full, loadGltf(full).catch(e => { cache.delete(full); throw e }))
  const gltf = await cache.get(full)
  let inner
  let skinned = false; gltf.scene.traverse(o => { if (o.isSkinnedMesh) skinned = true })
  if (skinned) { const { clone } = await import('three/addons/utils/SkeletonUtils.js'); inner = clone(gltf.scene) } else inner = gltf.scene.clone(true)
  const turn = new THREE.Group(); turn.add(inner); turn.rotation.y = THREE.MathUtils.degToRad(rotateY || 0)
  turn.updateMatrixWorld(true)
  const box = new THREE.Box3().setFromObject(turn, true), dim = box.getSize(new THREE.Vector3())
  const along = fit === 'x' ? dim.x : fit === 'y' ? dim.y : fit === 'z' ? dim.z : Math.max(dim.x, dim.y, dim.z)
  const s = along > 1e-6 ? size / along : 1
  const c = box.getCenter(new THREE.Vector3())
  const out = new THREE.Group(); out.name = 'model:' + url
  turn.position.set(-c.x * s, (ground ? -box.min.y : -c.y) * s + (y || 0), -c.z * s); turn.scale.setScalar(s)
  out.add(turn)
  out.traverse(o => { if (o.isMesh) { o.castShadow = !!shadows; o.receiveShadow = !!shadows; o.frustumCulled = true } })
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
export function reportModelError(e, hud) {
  console.error(e)
  hud?.toast?.('Modell fehlt – eingebautes genommen', 2000)
  try { window.dispatchEvent(new ErrorEvent('error', { error: e, message: e?.message || String(e) })) } catch { }
}
