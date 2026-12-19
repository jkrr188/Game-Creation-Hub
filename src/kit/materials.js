// Textur-Bibliothek (assets/library, 53 CC0-Materialien von Poly Haven) + PBR-Materialien daraus.
// Im Spec reicht ein Kürzel:  world.ground: 'lib:gras_kurz'  ·  track.surface: 'lib:schlamm_reifenspuren'
// Im Code:                    applyMat(mesh, 'asphalt_alt', { size: 20 })  oder  mat('backstein_rot', { size: 4 })
// Liste aller IDs (Name, Gruppe, Kachelgröße in Metern): assets/library/library.json
import * as THREE from 'three/webgpu'
import LIB from '../../assets/library/library.json'
import { makeMaterial, refreshRepeats, currentStyle } from './styles.js'
import { PREFS } from './prefs.js'

export const LIBRARY = LIB.map(({ id, group, name_de, tags_de, source, url, authors, license, scale_m, maps, metal }) => ({ id, group, name: name_de, tags: tags_de, source, url, authors, license, scale: scale_m, maps, metal }))
export const LIB_GROUPS = [['gelaende', 'Gelände'], ['stadt', 'Stadt'], ['aussen', 'Außen'], ['innen', 'Innen']]
const byId = new Map(LIBRARY.map(e => [e.id, e]))

export const isLib = v => typeof v === 'string' && v.startsWith('lib:')
export function libEntry(id) {
  const e = byId.get(String(id || '').replace(/^lib:/, '').replace(/\/$/, ''))
  if (!e) throw new Error(`Unbekanntes Material in der Bibliothek: ${id} (Liste: assets/library/library.json)`)
  return e
}
export const libDir = id => { const e = libEntry(id); return `assets/library/${e.group}/${e.id}/` }
export const libThumb = id => libDir(id) + 'thumb.jpg'

// Ein Bild = eine Textur, egal wie viele Materialien es nutzen. Farbe sRGB, Daten (Normal/Rauheit/AO) linear.
const imgCache = new Map(), ready = new WeakMap()
export function imageTex(url, srgb) {
  let t = imgCache.get(url)
  if (t) return t
  let ok, bad
  const p = new Promise((a, b) => { ok = a; bad = b }); p.catch(() => { })
  t = new THREE.TextureLoader().load(url, tex => { shrink(tex); refreshRepeats(tex); ok(tex) }, undefined, () => { imgCache.delete(url); bad(new Error(`Bild fehlt: ${url}`)) })
  t.wrapS = t.wrapT = THREE.RepeatWrapping
  t.anisotropy = 16 // wird auf das Maximum der Grafikkarte begrenzt
  t.colorSpace = srgb ? THREE.SRGBColorSpace : THREE.NoColorSpace
  t.generateMipmaps = true; t.minFilter = THREE.LinearMipmapLinearFilter
  ready.set(t, p); imgCache.set(url, t)
  return t
}
export const texReady = t => ready.get(t) || Promise.resolve(t)
// Texturqualität (Ansicht → Details, wirkt für neu geladene Bilder): halb/viertel = kleiner hochladen, spart Grafikspeicher
function shrink(tex) {
  const k = +PREFS.texq || 1, img = tex.image
  if (k >= 1 || !img?.width || typeof document === 'undefined') return
  const c = document.createElement('canvas'); c.width = Math.max(16, Math.round(img.width * k)); c.height = Math.max(16, Math.round(img.height * k))
  c.getContext('2d').drawImage(img, 0, 0, c.width, c.height); tex.image = c; tex.needsUpdate = true
}

// Bildsatz { map, normalMap, roughnessMap, aoMap } aus einem Ordner (sofort nutzbar, Bilder kommen nach)
export function texSetFrom(dir, maps = ['color', 'normal', 'rough', 'ao'], extra = {}) {
  const [map, normalMap, roughnessMap, aoMap] = ['color', 'normal', 'rough', 'ao'].map(k => maps.includes(k) ? imageTex(dir + k + '.jpg', k === 'color') : null)
  return { dir, map, normalMap, roughnessMap, aoMap, ...extra }
}
const libSets = new Map()
export const forgetLib = id => { try { libSets.delete(libEntry(id).id) } catch { } }
export function libSet(id) {
  const e = libEntry(id)
  if (!libSets.has(e.id)) libSets.set(e.id, texSetFrom(libDir(e.id), e.maps, { scale: e.scale, metal: e.metal }))
  return libSets.get(e.id)
}

/**
 * PBR-Material aus der Bibliothek. size = Meter, die die UV-Fläche 0..1 abdeckt (Box 4 m breit → size: 4;
 * UVs schon in Metern → size: 1). tile = Meter je Kachel (Standard: echte Größe der Vorlage).
 * tint = Farbe zum Abtönen, metal = Metallanteil, style = Art-Style (Standard: der aktuell laufende Stil; Toon/Low-Poly: nur Farbbild, getönt).
 */
export function mat(id, { size = 1, tile, tint, metal, style, role = 'wall' } = {}) {
  return makeMaterial(style || currentStyle(), role, matOpts(id, { size, tile, tint, metal }))
}
function matOpts(id, { size = 1, tile, tint, metal } = {}) {
  const s = libSet(id), t = tile > 0 ? tile : s.scale || 2
  return { texSet: tint != null || metal != null ? { ...s, tint, metal: metal ?? s.metal } : s, texRepeat: Math.max(0.01, Math.round(size / t * 100) / 100) }
}
// Wie mat(), aber der Mesh behält das Material auch beim Stilwechsel (applyStyle baut nach Rolle neu).
export function applyMat(mesh, id, opts = {}) {
  const style = opts.style || currentStyle()
  mesh.userData.role = opts.role || mesh.userData.role || 'wall'
  mesh.userData.matOpts = { ...(mesh.userData.matOpts || {}), ...matOpts(id, opts) }
  const old = mesh.material; mesh.material = makeMaterial(style, mesh.userData.role, mesh.userData.matOpts); old?.dispose?.()
  return mesh
}
