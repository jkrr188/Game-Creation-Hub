// Art-Styles: ein Stil = Licht + Material-Regel + Himmel + Nebel. Wechsel per Zeile, Spiel bleibt gleich.
import * as THREE from 'three/webgpu'
import { PREFS, shadowsOn } from './prefs.js'

// Rollen-Farben pro Stil. Spiele nennen nur Rollen, nie Materialien.
const PALETTES = {
  toon: { ground: 0xe9c46a, groundLine: 0xd4a94a, wall: 0xe76f51, ramp: 0xf4a261, player: 0x2a9df4, enemy: 0xe63946, boss: 0x7b2cbf, wheel: 0x22223b, glass: 0xa8dadc, barrel: 0xd62828, crate: 0xb5835a, metal: 0x8d99ae, rock: 0x9c8f7a, tree: 0x52b788, trunk: 0x7f5539, sky: 0x8ecae6, fog: 0xbde0fe },
  lowpoly: { ground: 0x8aa66b, groundLine: 0x7a965b, wall: 0xc9b79c, ramp: 0xd9c5a0, player: 0x3d5a80, enemy: 0xee6c4d, boss: 0x6d597a, wheel: 0x293241, glass: 0x98c1d9, barrel: 0xc8553d, crate: 0xa98467, metal: 0x9a8c98, rock: 0x8d8178, tree: 0x588157, trunk: 0x6f4e37, sky: 0xc6dbe8, fog: 0xd8e6ee },
  realistic: { ground: 0x4a4a48, groundLine: 0x3a3a38, wall: 0x7d7468, ramp: 0x6b6258, player: 0x1d4e89, enemy: 0x8c1c13, boss: 0x2b2d42, wheel: 0x141414, glass: 0x223344, barrel: 0x8a2a1a, crate: 0x6e5137, metal: 0x777b80, rock: 0x6c665d, tree: 0x2f4f2f, trunk: 0x3b2a1e, sky: 0x9fb4c7, fog: 0xa9b7c2 },
}
const ROUGH = { ground: 0.92, wall: 0.85, ramp: 0.8, player: 0.32, enemy: 0.35, boss: 0.3, wheel: 0.9, glass: 0.05, barrel: 0.55, crate: 0.85, metal: 0.35, rock: 0.95, tree: 0.9, trunk: 0.95 }
const METAL = { player: 0.55, enemy: 0.5, boss: 0.6, metal: 0.9, barrel: 0.4, glass: 0.2 }

export const STYLES = {
  toon: { name: 'Toon', hint: 'knallige Farben, weiche Stufen-Schatten' },
  lowpoly: { name: 'Low-Poly', hint: 'flache Flächen, Pastell, ruhiges Licht' },
  realistic: { name: 'Realistisch', hint: 'echtes Licht, Spiegelungen, harte Schatten' },
}

let gradientMap
function toonGradient() {
  if (gradientMap) return gradientMap
  const d = new Uint8Array([70, 150, 255])
  gradientMap = new THREE.DataTexture(d, 3, 1, THREE.RedFormat)
  gradientMap.minFilter = gradientMap.magFilter = THREE.NearestFilter
  gradientMap.needsUpdate = true
  return gradientMap
}

// Prozedurale Textur für Boden (Asphalt/Sand) ohne Download.
const texCache = {}
function noiseTex(style, base, line) {
  const key = style + base
  if (texCache[key]) return texCache[key]
  const c = document.createElement('canvas'); c.width = c.height = 256
  const g = c.getContext('2d')
  const col = new THREE.Color(base), col2 = new THREE.Color(line)
  g.fillStyle = '#' + col.getHexString(); g.fillRect(0, 0, 256, 256)
  let s = 1234567
  const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  const n = style === 'realistic' ? 9000 : style === 'lowpoly' ? 0 : 2500
  for (let i = 0; i < n; i++) {
    const k = rnd() * 0.18 - 0.09
    g.fillStyle = `rgba(${k > 0 ? 255 : 0},${k > 0 ? 255 : 0},${k > 0 ? 255 : 0},${Math.abs(k)})`
    g.fillRect(rnd() * 256, rnd() * 256, 1 + rnd() * 2, 1 + rnd() * 2)
  }
  g.strokeStyle = '#' + col2.getHexString(); g.lineWidth = style === 'realistic' ? 2 : 4
  g.strokeRect(0, 0, 256, 256)
  const t = new THREE.CanvasTexture(c)
  t.wrapS = t.wrapT = THREE.RepeatWrapping
  t.colorSpace = THREE.SRGBColorSpace
  t.anisotropy = 4
  return (texCache[key] = t)
}

// Gekachelte Kopien einmal je (Bild, Wiederholung) anlegen und teilen: jede Kopie ist für die GPU eine
// eigene Textur (volle Größe + Mipmaps). Ohne Teilen lädt jedes Gelände-Stück und jeder Stilwechsel das
// Bild neu hoch – Material.dispose() gibt die Bilder nicht frei, der Speicher wüchse mit jedem Wechsel.
const repCache = new WeakMap()
function repeated(t, r) {
  let m = repCache.get(t)
  if (!m) repCache.set(t, (m = new Map()))
  let c = m.get(r)
  if (!c) { c = t.clone(); c.wrapS = c.wrapT = THREE.RepeatWrapping; c.repeat.set(r, r); if (t.image) c.needsUpdate = true; else c.version = 0; m.set(r, c) } // ohne Bild nicht hochladen (WebGPU wirft sonst)
  return c
}
// Bild kam nach dem Kopieren an (Bibliothek lädt im Hintergrund): Kopien neu hochladen
export function refreshRepeats(t) { for (const c of repCache.get(t)?.values() || []) c.needsUpdate = true }

export const texFor = (set, style) => !set?.styles || set.styles.includes(style)
export function makeMaterial(style, role, opts = {}) {
  const pal = PALETTES[style] || PALETTES.toon
  const color = opts.color ?? pal[role] ?? 0xff00ff
  let m
  if (style === 'toon') {
    m = new THREE.MeshToonMaterial({ color, gradientMap: toonGradient() })
  } else if (style === 'lowpoly') {
    m = new THREE.MeshStandardMaterial({ color, flatShading: true, roughness: 0.95, metalness: 0 })
  } else {
    m = new THREE.MeshPhysicalMaterial({ color, roughness: ROUGH[role] ?? 0.7, metalness: METAL[role] ?? 0, clearcoat: ['player', 'enemy', 'boss'].includes(role) ? 0.8 : 0, clearcoatRoughness: 0.15 })
  }
  // Bildsatz nur in den Stilen, für die er gedacht ist (texSet.styles, z. B. ['realistic']), sonst Stil-Standard
  const T = opts.texSet && texFor(opts.texSet, style) ? opts.texSet : null
  if (T) {
    // Heruntergeladener Boden (world.ground): Realistisch mit Normal-, Rauheits- und AO-Bild,
    // Toon/Low-Poly nur das Farbbild, leicht in der Stil-Farbe getönt (damit es zum Look passt).
    const r = opts.texRepeat ?? 1
    const rep = t => repeated(t, r)
    m.map = rep(T.map)
    m.color = new THREE.Color(0xffffff)
    if (style === 'realistic') {
      if (T.normalMap) m.normalMap = rep(T.normalMap)
      if (T.roughnessMap) { m.roughnessMap = rep(T.roughnessMap); m.roughness = 1 }
      if (T.aoMap) m.aoMap = rep(T.aoMap)
      if (T.metal != null) { m.metalness = T.metal; if (T.metal > 0.5) m.envMapIntensity = 1.2 }
    } else if (!opts.vertexColors) m.color.lerp(new THREE.Color(pal[role] ?? 0xffffff), style === 'toon' ? 0.25 : 0.15)
    if (T.tint != null) m.color.multiply(new THREE.Color(T.tint))
  } else if (role === 'ground') {
    m.map = repeated(noiseTex(style, pal.ground, pal.groundLine), opts.repeat ?? 30)
    m.color = new THREE.Color(0xffffff)
  }
  if (opts.vertexColors) m.vertexColors = true
  if (opts.map && !T) m.map = opts.map
  if (opts.polygonOffset) { m.polygonOffset = true; m.polygonOffsetFactor = -2; m.polygonOffsetUnits = -4 }
  if (opts.metalness != null && 'metalness' in m) m.metalness = opts.metalness
  if (role === 'glass' && style !== 'toon') { m.transparent = true; m.opacity = 0.75 }
  if (opts.emissive) { m.emissive = new THREE.Color(opts.emissive); m.emissiveIntensity = opts.emissiveIntensity ?? 2; if (opts.emissiveMap && 'emissiveMap' in m) m.emissiveMap = opts.emissiveMap }
  m.userData.role = role
  return m
}

function skyTexture(style) {
  const c = document.createElement('canvas'); c.width = 2048; c.height = 1024
  const g = c.getContext('2d'); g.scale(4, 4)
  const grd = g.createLinearGradient(0, 0, 0, 256)
  if (style === 'realistic') { grd.addColorStop(0, '#3d6ea5'); grd.addColorStop(0.45, '#a9c3dc'); grd.addColorStop(0.5, '#e8dcc8'); grd.addColorStop(0.52, '#55524c'); grd.addColorStop(1, '#2a2926') }
  else if (style === 'lowpoly') { grd.addColorStop(0, '#9cc3dd'); grd.addColorStop(0.5, '#e6eef2'); grd.addColorStop(1, '#8aa66b') }
  else { grd.addColorStop(0, '#48b5f0'); grd.addColorStop(0.5, '#cdeffd'); grd.addColorStop(1, '#e9c46a') }
  g.fillStyle = grd; g.fillRect(0, 0, 512, 256)
  if (style === 'realistic') { // Sonne für Spiegelungen
    const s = g.createRadialGradient(370, 95, 0, 370, 95, 40); s.addColorStop(0, 'rgba(255,250,235,1)'); s.addColorStop(1, 'rgba(255,250,235,0)')
    g.fillStyle = s; g.fillRect(300, 40, 140, 110)
    // Wolken aus weichen Tupfern, unten flacher und grauer
    let n = 4242; const rnd = () => (n = (n * 16807) % 2147483647) / 2147483647
    for (let i = 0; i < 30; i++) {
      const cx = rnd() * 512, cy = 62 + rnd() * 50, w = 12 + rnd() * 30
      for (let k = 0; k < 22; k++) {
        const x = cx + (rnd() - 0.5) * w * 2, y = cy - rnd() * w * 0.22, r = 3 + rnd() * w * 0.22, v = 225 + Math.floor((cy - y) * 5)
        for (const o of [-512, 0, 512]) {
          const p = g.createRadialGradient(x + o, y, 0, x + o, y, r); p.addColorStop(0, `rgba(${v},${v},${Math.min(255, v + 4)},.3)`); p.addColorStop(1, `rgba(${v},${v},${v},0)`)
          g.fillStyle = p; g.fillRect(x + o - r, y - r, r * 2, r * 2)
        }
      }
    }
  }
  const t = new THREE.CanvasTexture(c)
  t.mapping = THREE.EquirectangularReflectionMapping; t.colorSpace = THREE.SRGBColorSpace
  return t
}

// Licht und Umgebung. quality: low | medium | high
// Zuletzt gesetzter Art-Style (für mat()/applyMat() ohne style)
let activeStyle = 'realistic'
export const currentStyle = () => activeStyle
export function applyStyle(ctx, style, quality = 'high') {
  const { scene, renderer, lights } = ctx
  const pal = PALETTES[style]
  activeStyle = style
  // Alte Lichter samt Schattenkarte (Ultra: 4096²) sofort freigeben, nicht erst beim GC
  for (const l of lights) { scene.remove(l); l.dispose?.() } // DirectionalLight.dispose() gibt auch shadow.map frei
  lights.length = 0
  // Werkstatt (Ansicht → Grafik-Details): 'auto' = wie die Stufe (Niedrig: aus), 'off' = aus, Zahl = eigene Schärfe auf jeder Stufe
  const shadows = shadowsOn(quality)
  renderer.shadowMap.enabled = shadows
  renderer.shadowMap.type = style === 'toon' ? THREE.BasicShadowMap : THREE.PCFShadowMap
  const sun = new THREE.DirectionalLight(0xffffff, 1)
  sun.position.set(30, 50, 20)
  sun.castShadow = shadows
  const size = typeof PREFS.shadows === 'number' ? PREFS.shadows : { ultra: 4096, high: 2048 }[quality] || 1024
  sun.shadow.mapSize.set(size, size)
  sun.shadow.radius = quality === 'ultra' ? 3 : 2
  Object.assign(sun.shadow.camera, { left: -45, right: 45, top: 45, bottom: -45, near: 1, far: 140 })
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.03
  sun.target.position.set(0, 0, 0)
  const hemi = new THREE.HemisphereLight(0xffffff, 0x444444, 1)
  if (style === 'toon') {
    sun.intensity = 2.2; sun.color.set(0xfff4e0); hemi.intensity = 1.4; hemi.color.set(0xcdeffd); hemi.groundColor.set(0xe9c46a)
    renderer.toneMapping = THREE.NoToneMapping; scene.environment = null
    scene.fog = new THREE.Fog(pal.fog, 90, 220)
  } else if (style === 'lowpoly') {
    sun.intensity = 2.0; sun.color.set(0xfff1dc); hemi.intensity = 1.1; hemi.color.set(0xe6eef2); hemi.groundColor.set(0x6b7f52)
    renderer.toneMapping = THREE.NeutralToneMapping; scene.environment = null
    scene.fog = new THREE.Fog(pal.fog, 60, 180)
  } else {
    sun.intensity = 3.2; sun.color.set(0xffe8c8); hemi.intensity = 0.35; hemi.color.set(0xbcd4ee); hemi.groundColor.set(0x3a352f)
    renderer.toneMapping = THREE.AgXToneMapping; renderer.toneMappingExposure = 1.25
    scene.environment = skyTexture('realistic'); scene.environmentIntensity = 0.9
    scene.fog = new THREE.FogExp2(pal.fog, 0.0035)
  }
  // Heruntergeladener Himmel (world.sky, HDRI): Hintergrund in jedem Stil; Licht/Spiegelungen nur in
  // Realistisch (voll) und Low-Poly (gedämpft) – Toon-Materialien nutzen keine Umgebung.
  const sky = ctx.sky && (!ctx.sky.styles || ctx.sky.styles.includes(style)) ? ctx.sky : null // styles: nur in diesen Art-Styles
  if (sky?.tex) {
    const k = sky.intensity ?? 1
    if (style !== 'toon') { scene.environment = sky.tex; scene.environmentIntensity = k * (style === 'realistic' ? 1 : 0.5) }
    if (style === 'realistic') hemi.intensity = 0.2
    scene.background = sky.background === false ? skyTexture(style) : sky.tex
    scene.backgroundIntensity = sky.background === false ? 1 : k * (style === 'toon' ? 0.8 : 1)
    // Nebel in der Himmelsfarbe am Horizont wäre schöner; hier einfach etwas weiter weg, damit das HDRI wirkt
    const hz = sky.tex.userData?.horizon
    if (hz && scene.fog && style !== 'toon') { const c = hz.clone().multiplyScalar(k); const m = Math.max(c.r, c.g, c.b); if (m > 0.85) c.multiplyScalar(0.85 / m); scene.fog.color.copy(c) }
    if (scene.fog?.isFogExp2) scene.fog.density *= 0.6; else if (scene.fog) { scene.fog.near *= 1.5; scene.fog.far *= 1.5 }
    // rotateY (Grad): Himmel drehen, damit das Sonnenleuchten im HDRI zur Sonne (world.light.azimuth) passt
    const ry = (sky.rotateY || 0) * Math.PI / 180
    scene.backgroundRotation?.set(0, ry, 0); scene.environmentRotation?.set(0, ry, 0)
  } else { scene.background = skyTexture(style); scene.backgroundIntensity = 1; scene.backgroundRotation?.set(0, 0, 0); scene.environmentRotation?.set(0, 0, 0) }
  scene.backgroundBlurriness = 0
  // Sonnenstand in Realistisch (world.light: { elevation: 30, azimuth: 40, color, intensity }) – flach = lange Schatten, warmes Licht
  const L = (style === 'realistic' && ctx.light) || {} // Toon/Low-Poly: fester, hoher Sonnenstand (kurze, saubere Schatten)
  const el = (L.elevation ?? 52) * Math.PI / 180, az = (L.azimuth ?? 56) * Math.PI / 180
  ctx.sunOff = new THREE.Vector3(Math.cos(el) * Math.sin(az), Math.sin(el), Math.cos(el) * Math.cos(az)).multiplyScalar(62)
  sun.position.copy(ctx.sunOff)
  if (style === 'realistic') { if (L.color) sun.color.set(L.color); if (L.intensity) sun.intensity = L.intensity; if (L.sky) hemi.color.set(L.sky); if (L.exposure) renderer.toneMappingExposure = L.exposure
    if (L.fog != null && scene.fog) { if (scene.fog.isFogExp2) scene.fog.density *= L.fog; else { scene.fog.near /= Math.max(0.05, L.fog); scene.fog.far /= Math.max(0.05, L.fog) } } } // fog: Faktor Nebeldichte (0.5 = halb so dicht)
  // Sichtweite (Ansicht): Nebel weiter weg (Faktor > 1) oder näher
  const vw = Math.max(0.25, +PREFS.view || 1)
  if (vw !== 1 && scene.fog) { if (scene.fog.isFogExp2) scene.fog.density /= vw; else { scene.fog.near *= vw; scene.fog.far *= vw } }
  lights.push(sun, sun.target, hemi)
  for (const l of lights) scene.add(l)
  ctx.sun = sun
  // Alle Materialien neu nach Rolle setzen
  scene.traverse(o => {
    if (o.isMesh && o.userData.role) {
      const old = o.material
      // userData.restyle(style) = geteiltes Material (z. B. Bau-Kit), sonst eigenes Material je Mesh
      if (o.userData.restyle) o.material = o.userData.restyle(style)
      else { o.material = makeMaterial(style, o.userData.role, o.userData.matOpts); old?.dispose?.() }
      o.castShadow = shadows && o.userData.castShadow !== false
      o.receiveShadow = shadows
    }
  })
}

export function paletteColor(style, role) { return (PALETTES[style] || PALETTES.toon)[role] }
