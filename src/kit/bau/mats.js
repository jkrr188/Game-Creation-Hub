// Bau-Kit: Material-Katalog. Ein Schlüssel = ein Material (geteilt, Bilder aus der Bibliothek einmal geladen).
// Meshes bekommen userData.role + matOpts → folgen Stilwechseln (Toon/Low-Poly/Realistisch) wie alle Kit-Teile.
// Feinheiten, die makeMaterial nicht kennt (Rauheit, Glanzlack, Glas-Deckkraft, Nachtlicht), setzt finish() vor dem ersten Malen.
import * as THREE from 'three/webgpu'
import { float, materialColor, materialRoughness, mix, mx_noise_float, normalWorld, positionWorld, smoothstep, uniform, vec3, vec4 } from 'three/tsl'
import { libSet, libEntry } from '../materials.js'
import { makeMaterial, currentStyle } from '../styles.js'

// lib = Bibliotheks-ID, tex = nur Relief (Normal/Rauheit) einer ID auf weißem Grund (getönt), color = einfarbig
// role = Stil-Rolle, r = Rauheit, me = Metall, cc = Klarlack, op = Deckkraft (Glas), em = Leuchtfarbe, ei = Leuchtstärke,
// nacht = Leuchten nur nachts (ei × Nacht-Wert), vc = Vertex-Farben, po = Polygon-Versatz (Markierungen), env = Umgebungs-Spiegelung (innen < 1)
export const BAU_MATS = {
  // Fassaden
  putz_weiss: { lib: 'putz_sauber', tint: 0xf4f1ea }, putz_creme: { lib: 'putz_sauber', tint: 0xeadcc0 }, putz_ocker: { lib: 'putz_sauber', tint: 0xd9b77e },
  putz_grau: { lib: 'putz_sauber', tint: 0xb9b8b2 }, putz_rosa: { lib: 'putz_sauber', tint: 0xe2bfae }, putz_salbei: { lib: 'putz_sauber', tint: 0xb9c4a8 },
  putz_blau: { lib: 'putz_sauber', tint: 0xaebdcc }, putz_alt: { lib: 'putz_schmutzig', tint: 0xd8d2c4 },
  ziegel_rot: { lib: 'backstein_rot' }, ziegel_hell: { lib: 'backstein_hell' }, ziegel_dunkel: { lib: 'backstein_rot', tint: 0x8a7a72 },
  beton: { lib: 'beton_glatt', tint: 0xd8d6d0 }, beton_roh: { lib: 'beton_roh' }, betonstein: { lib: 'betonstein_wand' },
  holz_fassade: { lib: 'holz_fassade' }, metall_fassade: { lib: 'metall_fassade', tint: 0x9aa0a6 }, sockel: { lib: 'beton_roh', tint: 0x8c8a86 },
  dachziegel: { lib: 'dachziegel' }, schiefer: { lib: 'schieferdach' }, flachdach: { lib: 'beton_glatt', tint: 0x7c7b78 },
  blech: { color: 0x6c7075, role: 'metal', r: 0.45, me: 0.7 }, zink: { color: 0x9aa0a4, role: 'metal', r: 0.35, me: 0.85 },
  // Fenster und Türen
  rahmen_weiss: { color: 0xf1f1ee, r: 0.35 }, rahmen_anthrazit: { color: 0x2c2f33, r: 0.4 }, rahmen_holz: { lib: 'holz_dunkel' },
  fensterbank: { lib: 'beton_glatt', tint: 0xe6e3dc }, glas: { color: 0x9fb7c4, role: 'glass', r: 0.03, op: 0.22 },
  glas_dunkel: { color: 0x161d24, role: 'metal', r: 0.05, me: 0.5, cc: 1, env: 1.2 }, glas_licht: { color: 0x2c2a26, role: 'metal', r: 0.1, me: 0.25, em: 0xffc985, ei: 0.04, nacht: 2.4 },
  glas_hell: { color: 0x4d5660, role: 'metal', r: 0.14, me: 0.25, em: 0xb8ccf0, ei: 0.0, nacht: 0.4 }, // kühler Schimmer (Fernseher, Flurlicht), nicht weiß
  schaufenster: { map: 'laden', role: 'metal', r: 0.12, me: 0.1, em: 0xfff0dc, ei: 0.02, nacht: 0.75 }, // Laden mit Regalen hinter der Scheibe, leuchtet abends
  glas_tag: { color: 0x222b33, role: 'metal', r: 0.05, me: 0.55, cc: 1, env: 1.3, em: 0xffd9a8, ei: 0.0, nacht: 0.05 }, // spiegelt den Himmel statt grauer Fläche
  rollladen: { color: 0x8d9094, r: 0.6 }, vorhang: { color: 0xd9d2c3, r: 0.95, role: 'crate' },
  tuer_weiss: { color: 0xeeeeea, r: 0.38 }, tuer_holz: { lib: 'moebelholz', tint: 0xd8c0a0 }, haustuer: { color: 0x31373c, r: 0.32, cc: 0.4 },
  griff: { color: 0xc8cacc, role: 'metal', r: 0.18, me: 1 },
  // Innen
  parkett: { lib: 'parkett', env: 0.35 }, dielen: { lib: 'eiche_dielen', env: 0.35 }, laminat: { lib: 'laminat', env: 0.3 }, fliesen_boden: { lib: 'bodenfliesen', env: 0.4 },
  badfliesen: { lib: 'badfliesen', env: 0.4 }, fliesen_weiss: { lib: 'fliesen_weiss', env: 0.4 }, teppichboden: { lib: 'teppich', tint: 0x9a9a9a, env: 0.3 },
  // Innenwände/Decke: Himmel-Licht stark gedämpft (env), Decke ohne Eigenleuchten → Kontrast kommt von den Lampen
  wand_weiss: { tex: 'wand_gestrichen', tint: 0xf0ede6, env: 0.25 }, wand_beige: { tex: 'wand_gestrichen', tint: 0xe2d6c0, env: 0.25 }, wand_salbei: { tex: 'wand_gestrichen', tint: 0xb8c2a9, env: 0.25 },
  wand_blau: { tex: 'wand_gestrichen', tint: 0xa9b8c6, env: 0.25 }, wand_grau: { tex: 'wand_gestrichen', tint: 0xc4c3bf, env: 0.25 }, wand_rosa: { tex: 'wand_gestrichen', tint: 0xe3c9bf, env: 0.25 },
  tapete: { tex: 'tapete_alt', tint: 0xd9ccb4, env: 0.25 }, tapete_alt: { lib: 'tapete_alt', env: 0.25 }, decke: { tex: 'wand_gestrichen', tint: 0xf6f5f1, em: 0xfff3e6, ei: 0.03, env: 0.2 }, sockelleiste: { color: 0xefefeb, r: 0.45 },
  beton_innen: { lib: 'beton_glatt', tint: 0xc9c7c2 }, stufe: { lib: 'eiche_dielen' },
  // Möbel
  holz_hell: { lib: 'laminat' }, holz_mittel: { lib: 'eiche_dielen', tint: 0xd8c0a0 }, nussbaum: { lib: 'moebelholz' }, holz_dunkel: { lib: 'holz_dunkel' }, eiche: { lib: 'eiche_dielen' },
  stoff_grau: { tex: 'polsterstoff', tint: 0x6f7378, r: 0.95, role: 'crate' }, stoff_blau: { tex: 'polsterstoff', tint: 0x3e5470, r: 0.95, role: 'crate' },
  stoff_beige: { tex: 'polsterstoff', tint: 0xb9a990, r: 0.95, role: 'crate' }, stoff_gruen: { tex: 'polsterstoff', tint: 0x4f6348, r: 0.95, role: 'crate' },
  stoff_rot: { lib: 'polsterstoff', tint: 0xb0a0a0, role: 'crate' }, leder: { lib: 'leder' }, leder_schwarz: { lib: 'leder', tint: 0x3a3a3a },
  bettwaesche: { tex: 'polsterstoff', tint: 0xe9e6df, r: 0.95, role: 'crate' }, decke_bett: { tex: 'polsterstoff', tint: 0x8fa3b8, r: 0.95, role: 'crate' },
  lack_weiss: { color: 0xeeedea, r: 0.32 }, lack_anthrazit: { color: 0x34373b, r: 0.35 }, lack_schwarz: { color: 0x121314, r: 0.3, cc: 0.3 },
  lack_salbei: { color: 0x8e9c86, r: 0.38 }, lack_blau: { color: 0x37506b, r: 0.38 },
  metall: { lib: 'metall_gebuerstet' }, chrom: { color: 0xdde0e2, role: 'metal', r: 0.08, me: 1 }, metall_schwarz: { color: 0x1e1f21, role: 'metal', r: 0.45, me: 0.8 },
  keramik: { color: 0xf4f4f2, r: 0.1, cc: 0.6 }, marmor: { lib: 'marmor' }, arbeitsplatte: { lib: 'holz_dunkel', tint: 0x9a8a78 },
  schwarz_glanz: { color: 0x08090a, r: 0.08, cc: 0.8 }, kunststoff: { color: 0x2a2b2d, r: 0.6 }, kunststoff_weiss: { color: 0xdedcd6, r: 0.5 },
  bildschirm: { color: 0x0a0c10, r: 0.05, em: 0x5d7fa8, ei: 0.25 }, spiegel: { color: 0xc9d2d8, role: 'metal', r: 0.02, me: 1 },
  buch: { color: 0xffffff, r: 0.7, vc: true, role: 'crate' }, deko: { color: 0xffffff, r: 0.55, vc: true, role: 'crate' },
  pflanze: { color: 0x3d6a2c, r: 0.7, role: 'tree' }, pflanze_hell: { color: 0x6a8f3a, r: 0.7, role: 'tree' }, topf: { color: 0xa65d3c, r: 0.8, role: 'crate' },
  erde: { color: 0x3a2a1e, r: 1, role: 'trunk' },
  lampe: { color: 0xfff4e0, em: 0xffe2b0, ei: 3.2 }, schirm: { color: 0xe9dfca, r: 0.9, em: 0xffd9a0, ei: 0.55, role: 'crate' },
  teppich_rot: { tex: 'teppich', tint: 0x9a4a3c, r: 0.98 }, teppich_blau: { tex: 'teppich', tint: 0x4a5f80, r: 0.98 }, teppich_beige: { tex: 'teppich', tint: 0xc8b89c, r: 0.98 },
  bild: { map: 'bilder', r: 0.6 }, handtuch: { tex: 'polsterstoff', tint: 0xdfe8ee, r: 1, role: 'crate' }, wasser: { color: 0x9cc3d4, role: 'glass', r: 0.02, op: 0.5 },
  karton: { color: 0xa3825a, r: 0.9, role: 'crate' },
  // Straße und Stadt
  asphalt: { lib: 'asphalt_alt', role: 'ground' }, asphalt_neu: { lib: 'asphalt_neu', role: 'ground' }, gehweg: { lib: 'gehwegplatten', role: 'ground' },
  pflaster: { lib: 'kopfstein', role: 'ground' }, bordstein: { lib: 'beton_glatt', tint: 0xb4b2ae }, gras: { lib: 'gras_kurz', role: 'ground' },
  markierung: { color: 0xcfcdc6, r: 0.6, po: true }, markierung_gelb: { color: 0xd9b23a, r: 0.6, po: true }, // Markierung abgefahren, nicht reinweiß (blendet sonst unter Laternen)
  mast: { color: 0x3a3d40, role: 'metal', r: 0.5, me: 0.7 }, laterne_licht: { color: 0xfff4dc, em: 0xffd9a0, ei: 0.4, nacht: 4 },
  rinde: { color: 0x4a3a2c, role: 'trunk', r: 0.95 }, laub: { color: 0x3f5f2a, role: 'tree', r: 0.85, vc: true },
  auto_lack: { color: 0xffffff, role: 'player', r: 0.25, me: 0.5, cc: 1 }, auto_lack_vc: { color: 0xffffff, role: 'player', r: 0.25, me: 0.5, cc: 1, vc: true }, auto_glas: { color: 0x10161c, role: 'metal', r: 0.05, me: 0.4 },
  reifen: { color: 0x151515, role: 'wheel', r: 0.85 }, felge: { color: 0xb8bcc0, role: 'metal', r: 0.25, me: 0.9 },
  auto_licht: { color: 0xf3f3ea, em: 0xfff4dc, ei: 0.3, nacht: 3 }, auto_rueck: { color: 0x7a0e0e, em: 0xff2010, ei: 0.4, nacht: 2 },
  tonne: { color: 0xffffff, r: 0.55 }, tonne_vc: { color: 0xffffff, r: 0.55, vc: true }, zaun: { color: 0x2b2e30, role: 'metal', r: 0.5, me: 0.6 }, holzzaun: { lib: 'holz_fassade', tint: 0xb59a7a },
  schild: { color: 0xffffff, r: 0.4, vc: true, em: 0xffffff, ei: 0.0, nacht: 0.6 }, markise: { color: 0xffffff, r: 0.9, vc: true, role: 'crate' },
}

// Schlichte weiße Farbfläche für „nur Relief“-Materialien (Stoff, Wandfarbe): Farbe kommt aus tint
let white = null
function whiteTex() {
  if (white) return white
  white = new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1); white.needsUpdate = true
  white.wrapS = white.wrapT = THREE.RepeatWrapping; white.colorSpace = THREE.SRGBColorSpace
  return white
}
// Laden-Innenraum hinter Schaufenstern (prozedural, eine Kachel = 3 × 3 m, UV in Metern ab Gehweg):
// Rückwand mit Deckenlicht-Verlauf, Regale voller bunter Waren, Theke, heller Boden
let laden = null
function ladenTex() {
  if (laden || typeof document === 'undefined') return laden
  const c = document.createElement('canvas'); c.width = c.height = 256
  const g = c.getContext?.('2d')
  if (!g) return null
  let s = 7; const r = () => (s = (s * 16807) % 2147483647) / 2147483647
  const Y = m => 256 - m / 3 * 256 // Meter über Gehweg → Bildzeile
  const wall = g.createLinearGradient(0, Y(3), 0, Y(0)); wall.addColorStop(0, '#f2e8d2'); wall.addColorStop(0.35, '#bfb4a0'); wall.addColorStop(1, '#6e675e')
  g.fillStyle = wall; g.fillRect(0, 0, 256, 256)
  // Deckenlampen-Streifen
  g.fillStyle = '#fffaf0'; for (const x of [40, 168]) g.fillRect(x, Y(2.95), 50, 5)
  // zwei Regale mit Brettern und Waren
  for (const [x0, x1] of [[8, 118], [138, 248]]) {
    g.fillStyle = '#5a4a3c'; g.fillRect(x0, Y(2.5), x1 - x0, Y(0.35) - Y(2.5))
    for (const h of [0.45, 0.9, 1.35, 1.8, 2.25]) {
      g.fillStyle = '#d9d2c6'; g.fillRect(x0, Y(h), x1 - x0, 3)
      let x = x0 + 3
      while (x < x1 - 6) { const w = 5 + r() * 10, hh = 14 + r() * 16; g.fillStyle = `hsl(${Math.floor(r() * 360)},${18 + r() * 30}%,${28 + r() * 30}%)`; g.fillRect(x, Y(h) - hh, w, hh); x += w + 1 + r() * 3 }
    }
  }
  // Theke vorn links, heller Boden
  g.fillStyle = '#e9e4da'; g.fillRect(0, Y(0.35), 256, 256 - Y(0.35))
  g.fillStyle = '#3c3530'; g.fillRect(20, Y(1.05), 70, Y(0.35) - Y(1.05)); g.fillStyle = '#b9b0a2'; g.fillRect(16, Y(1.1), 78, 6)
  laden = new THREE.CanvasTexture(c); laden.colorSpace = THREE.SRGBColorSpace
  laden.wrapS = laden.wrapT = THREE.RepeatWrapping; laden.repeat.set(1 / 3, 1 / 3); laden.anisotropy = 4
  return laden
}
// Bilder-Atlas (4 kleine Gemälde, prozedural gemalt) für Bilderrahmen
let atlas = null
function bilderAtlas() {
  if (atlas || typeof document === 'undefined') return atlas
  const c = document.createElement('canvas'); c.width = c.height = 512
  const g = c.getContext?.('2d')
  if (!g) return null
  let s = 99; const r = () => (s = (s * 16807) % 2147483647) / 2147483647
  // 0: Landschaft, 1: abstrakt, 2: Meer, 3: Stadt bei Nacht
  const cell = (i, fn) => { g.save(); g.translate((i % 2) * 256, Math.floor(i / 2) * 256); g.beginPath(); g.rect(0, 0, 256, 256); g.clip(); fn(); g.restore() }
  cell(0, () => {
    const sky = g.createLinearGradient(0, 0, 0, 160); sky.addColorStop(0, '#9cb6cf'); sky.addColorStop(1, '#f1d9b0'); g.fillStyle = sky; g.fillRect(0, 0, 256, 256)
    for (const [y, col] of [[120, '#6f7f6a'], [150, '#55704a'], [190, '#3d5a35']]) { g.fillStyle = col; g.beginPath(); g.moveTo(0, 256); for (let x = 0; x <= 256; x += 16) g.lineTo(x, y + Math.sin(x * 0.03 + y) * 18 + r() * 8); g.lineTo(256, 256); g.fill() }
  })
  cell(1, () => {
    g.fillStyle = '#ece6da'; g.fillRect(0, 0, 256, 256)
    for (const [col, x, y, w, h] of [['#c2532f', 30, 40, 120, 90], ['#263d5c', 110, 110, 110, 120], ['#e1b53c', 40, 150, 60, 70], ['#222', 150, 30, 8, 200]]) { g.fillStyle = col; g.fillRect(x, y, w, h) }
    g.strokeStyle = '#111'; g.lineWidth = 3; g.beginPath(); g.arc(170, 80, 40, 0, 7); g.stroke()
  })
  cell(2, () => {
    const sky = g.createLinearGradient(0, 0, 0, 256); sky.addColorStop(0, '#f6c79a'); sky.addColorStop(0.45, '#f2e2c6'); sky.addColorStop(0.5, '#4f7f9a'); sky.addColorStop(1, '#1f3d55'); g.fillStyle = sky; g.fillRect(0, 0, 256, 256)
    g.fillStyle = 'rgba(255,240,210,.8)'; g.beginPath(); g.arc(180, 100, 22, 0, 7); g.fill()
    for (let i = 0; i < 60; i++) { g.fillStyle = `rgba(255,255,255,${0.1 + r() * 0.2})`; g.fillRect(r() * 256, 130 + r() * 120, 10 + r() * 30, 1.5) }
  })
  cell(3, () => {
    g.fillStyle = '#121826'; g.fillRect(0, 0, 256, 256)
    for (let i = 0; i < 14; i++) { const x = i * 19 + r() * 6, h = 60 + r() * 140; g.fillStyle = '#1d2433'; g.fillRect(x, 256 - h, 17, h); for (let k = 0; k < 30; k++) if (r() < 0.4) { g.fillStyle = r() < 0.5 ? '#f3c96b' : '#9fc4e8'; g.fillRect(x + 2 + Math.floor(r() * 4) * 3.5, 256 - h + 6 + Math.floor(r() * (h / 9)) * 9, 2, 3) } }
  })
  atlas = new THREE.CanvasTexture(c); atlas.colorSpace = THREE.SRGBColorSpace; atlas.anisotropy = 4
  return atlas
}

// Bildsätze je (ID, Stufe): Niedrig nur Farbe, Mittel + Normal, Hoch/Ultra alles. Jede ID hat nur EINE Wiederholung
// (UVs in Metern → 1 / Kachelgröße), so lädt die GPU jedes Bild genau einmal.
const sets = new Map()
function texSet(def, tier) {
  const id = def.lib || def.tex, k = `${id}|${def.tex ? 'relief' : 'voll'}|${tier}`
  if (sets.has(k)) return sets.get(k)
  const s = libSet(id)
  const full = tier === 'high' || tier === 'ultra' || tier === 'kino'
  const set = { ...s, map: def.tex ? whiteTex() : s.map, normalMap: tier === 'low' ? null : s.normalMap, roughnessMap: full || (def.tex && tier !== 'low') ? s.roughnessMap : null, aoMap: full && !def.tex ? s.aoMap : null }
  sets.set(k, set); return set
}
export function matOptsFor(key, tier = 'medium') {
  const def = BAU_MATS[key]
  if (!def) throw new Error(`Bau-Material unbekannt: ${key}`)
  const o = {}
  if (def.lib || def.tex) {
    const id = def.lib || def.tex, e = libEntry(id)
    const s = texSet(def, tier)
    o.texSet = def.tint != null ? { ...s, tint: def.tint } : s
    o.texRepeat = Math.max(0.01, Math.round(1 / (e.scale || 2) * 100) / 100)
  } else if (def.map === 'bilder') { o.map = bilderAtlas(); o.color = 0xffffff }
  else if (def.map === 'laden') { o.map = ladenTex(); o.color = 0xffffff }
  else o.color = def.color
  if (def.vc) o.vertexColors = true
  if (def.po) o.polygonOffset = true
  if (def.em != null) { o.emissive = def.em; o.emissiveIntensity = def.ei }
  return o
}

// Nacht-Wert 0..1 (Fenster/Laternen leuchten), gilt für alle Bau-Materialien mit nacht
// nass = Straßennässe 0..1 (Uniform, live): dunkler, glatter Asphalt mit spiegelnden Pfützen – nur Stil Realistisch, ab Mittel
export const licht = { nacht: 0, nass: uniform(0) }
const NASS = new Set(['asphalt', 'asphalt_neu', 'gehweg', 'pflaster', 'markierung', 'markierung_gelb'])
function nassMachen(m, key) {
  if (m.colorNode || m.roughnessNode || !('roughness' in m)) return
  const n = licht.nass, gehweg = key === 'gehweg'
  // große Pfützen, am Rand von feinerem Rauschen zerfranst; auf dem Gehweg kleiner
  const p = positionWorld, r = mx_noise_float(vec3(p.x.mul(0.17), 0.5, p.z.mul(0.17))).add(mx_noise_float(vec3(p.x.mul(1.1), 2.5, p.z.mul(1.1))).mul(0.14))
  const pud = smoothstep(gehweg ? 0.26 : 0.1, gehweg ? 0.36 : 0.24, r).mul(smoothstep(0.6, 0.9, normalWorld.y)).mul(n)
  m.colorNode = vec4(materialColor.rgb.mul(mix(float(1), mix(float(0.66), float(0.4), pud), n)), 1)
  m.roughnessNode = mix(materialRoughness, mix(materialRoughness.mul(0.6), float(0.05), pud), n)
}

// Vor dem ersten Malen (und nach jedem Stilwechsel, der das Material neu baut): Feinheiten setzen
function finish(m, def) {
  if (!m || m.userData.bauDone === def) return
  m.userData.bauDone = def
  if ('roughness' in m && def.r != null && !m.roughnessMap) m.roughness = def.r
  if ('metalness' in m && def.me != null && !(m.map && def.lib && !def.me)) m.metalness = def.me
  if ('clearcoat' in m && def.cc != null) { m.clearcoat = def.cc; m.clearcoatRoughness = 0.12 }
  if (def.op != null && m.transparent) { m.opacity = def.op; m.depthWrite = false }
  if (def.role === 'glass') m.side = THREE.DoubleSide
  if (m.aoMap) m.aoMapIntensity = 0.7
  if (def.env != null && 'envMapIntensity' in m) m.envMapIntensity = def.env // Innenräume: Himmel spiegelt sich kaum
  if (def.map === 'laden' && m.map && 'emissiveMap' in m) { m.emissiveMap = m.map; m.needsUpdate = true } // Laden leuchtet in seinen Farben
}
function onBefore(renderer, scene, camera, geometry, material) {
  const def = this.userData.bauDef, m = this.material
  if (!def) return
  finish(m, def)
  if (def.nacht && 'emissiveIntensity' in m) m.emissiveIntensity = (def.ei || 0) + licht.nacht * (def.nacht === true ? 1.6 : def.nacht)
}

const shared = new Map()
/** Geteiltes Material für einen Schlüssel (Stil = aktueller Stil). */
export function bauMaterial(key, tier = 'medium', style = currentStyle()) {
  const k = `${key}|${tier}|${style}`
  let m = shared.get(k)
  if (!m) { const def = BAU_MATS[key]; m = makeMaterial(style, def.role || 'wall', matOptsFor(key, tier)); finish(m, def); if (style === 'realistic' && tier !== 'low' && NASS.has(key)) nassMachen(m, key); shared.set(k, m) }
  return m
}
/** Mesh für Schlüssel + Geometrie (InstancedMesh, wenn count gesetzt). Folgt dem Stil über userData.role/matOpts. */
export function bauMesh(key, geometry, { tier = 'medium', count, shadow = true } = {}) {
  const def = BAU_MATS[key]
  const m = count != null ? new THREE.InstancedMesh(geometry, bauMaterial(key, tier), count) : new THREE.Mesh(geometry, bauMaterial(key, tier))
  m.userData.role = def.role || 'wall'
  m.userData.matOpts = matOptsFor(key, tier)
  m.userData.bauDef = def; m.userData.bauKey = key
  m.onBeforeRender = onBefore
  m.castShadow = shadow && !def.em && def.role !== 'glass' && !def.po
  m.userData.castShadow = m.castShadow // Stilwechsel (applyStyle) hält sich daran
  m.userData.restyle = s => bauMaterial(key, tier, s) // Stilwechsel: geteiltes Material statt Kopie je Mesh
  m.receiveShadow = true
  if (def.role === 'glass' || def.op) m.renderOrder = 2
  m.name = key
  return m
}
