// Retro als PS1-Shooter: alles, was der Ego-Shooter im Stil „Retro“ zusätzlich bekommt (styles.js, post.js, foot/, bau/).
// Eine Laufzeit schaltet es mit ctx.ps1 = { zeit: 'tag'|'abend'|'nacht', nebel } ein; andere Spiele behalten ihr Retro.
//   Bilder    grobe Bildpunkte aus dem Bibliotheksbild (rund 3 cm), harte Kanten, in der Ferne ruhiger
//   Licht     flache Facetten, je Tageszeit eigene Werte; Wände laufen zum Boden hin dunkel zu
//   Trennung  Boden dunkel, Deckung hell mit heller Oberkante, Gegner immer gegen die Helligkeit der Straße
//   Nebel     beginnt hinter der Kampfentfernung (48 m) und hat die Farbe des Horizonts
import * as THREE from 'three/webgpu'
import { attribute, dot, float, floor, log2, materialColor, materialEmissive, mix, normalView, normalWorld, positionView, positionViewDirection, positionWorld, pow, saturate, smoothstep, texture, textureSize, uniform, uv, vec2, vec3, vec4 } from 'three/tsl'

export const PS1_NEBEL = [48, 135] // Meter: Anfang, ganz zu
// fig: Gegner = Uniformfarbe × mal + dazu (nachts hell vor dunkler Straße, sonst dunkel vor hellem Dunst)
// luft: so hell wird Schwarz in der Welt ab 25 m (tags und abends) – richtig dunkel sind dann nur noch die Gegner
export const PS1_ZEIT = {
  tag: { sonne: [2.9, 0xfff0d0], himmel: [3.1, 0xd4dce8, 0x8c8274], el: 44, az: 146, nebel: 0xb9bdba, oben: '#5f7f9c', mitte: '#93a6b0', stadt: '#a3a9a8', luft: [0.05, 0.053, 0.055], fig: { mal: 0.42, dazu: [0, 0, 0], rand: 0.1 } },
  abend: { sonne: [2.9, 0xffb676], himmel: [2.7, 0xccbcc8, 0x98826e], el: 30, az: 167, nebel: 0xc9946c, oben: '#4a4670', mitte: '#9a6c78', stadt: '#a67560', luft: [0.066, 0.05, 0.043], fig: { mal: 0.42, dazu: [0, 0, 0], rand: 0.12 } },
  nacht: { sonne: [1.3, 0xa8c0ff], himmel: [2.3, 0x7288ba, 0x434a62], el: 42, az: 215, nebel: 0x2c3a56, oben: '#0b1020', mitte: '#182238', stadt: '#1b2438', luft: [0, 0, 0], fig: { mal: 1.5, dazu: [0.2, 0.21, 0.225], rand: 0.35 } },
}
const F = { mal: uniform(1), dazu: uniform(new THREE.Vector3()), rand: uniform(0), luft: uniform(new THREE.Vector3()) }
/** 1, solange die Szene im PS1-Look läuft (Rauch und Feuer in krieg.js werden dann grobe Bildchen) */
export const ps1An = uniform(0)

/** Licht, Himmel und Nebel setzen. Rückgabe null = Look aus. */
export function ps1Zeit(ctx, style) {
  const an = style === 'retro' && !!ctx.ps1
  ps1An.value = an ? 1 : 0
  if (!an) return null
  const Z = PS1_ZEIT[ctx.ps1.zeit] || PS1_ZEIT.abend
  F.mal.value = Z.fig.mal; F.dazu.value.set(...Z.fig.dazu); F.rand.value = Z.fig.rand; F.luft.value.set(...Z.luft)
  return Z
}

// ---------- Bilder ----------
let nr = 0
const eigen = m => { const id = 'ps1:' + ++nr; m.customProgramCacheKey = () => id } // sonst teilen sich Materialien mit verschiedenen Bildern einen Shader
/** Farbe aus einem Bild wie auf der alten Konsole. at = Bildkoordinate (1 = eine Kachel), meter = Größe der Kachel */
export function ps1Bild(map, at, meter = 2) {
  const n = 2 ** Math.max(4, Math.min(7, Math.round(Math.log2(30 * meter))))
  const stufe = k => log2(float(textureSize(texture(map), 0).x).div(k)).max(0) // die Verkleinerung, in der das Bild genau k Punkte breit ist
  const punkt = k => texture(map, floor(at.mul(k)).add(0.5).div(k)).level(stufe(k)).rgb
  const d = positionView.z.negate(), mittel = texture(map, vec2(0.5, 0.5)).level(16).rgb
  const c = mix(punkt(n), punkt(n / 4), smoothstep(9, 20, d))
  return mittel.add(c.sub(mittel).mul(mix(float(1.2), float(0.45), smoothstep(14, 55, d)))).max(0)
}
/** Ort auf 6-cm-Klötzchen gerundet: Flecken, Einschüsse und Tarnmuster werden grobe Bildpunkte */
export const ps1Ort = (p, je = 16) => floor(p.mul(je)).add(0.5).div(je)

// ---------- Flächen ----------
/** Grundhelligkeit der Welt (nicht der Gegner), mit der Entfernung mehr */
export const ps1Luft = m => { m.emissiveNode = materialEmissive.add(F.luft.mul(mix(float(0.25), float(1), smoothstep(4, 25, positionView.z.negate())))) }
const ART = {
  boden: { ton: [0.8, 0.81, 0.85], oben: 1, fuss: 1 },
  gehweg: { ton: [1.02, 1.0, 0.98], oben: 1, fuss: 1 },
  kante: { ton: [1.5, 1.48, 1.42], oben: 1.05, fuss: 0.7 },
  wand: { ton: [1, 1, 1], oben: 1.12, fuss: 0.6 },
  deckung: { ton: [1.32, 1.24, 1.08], oben: 1.45, fuss: 0.45 },
  auto: { ton: [1.15, 1.13, 1.1], oben: 1.3, fuss: 0.5 },
}
const DECKUNG = /^(schutt|sandsack|bretter|wrack|karton|crate|tonne|pickup|rollladen|lib:)/, AUTO = /^(auto_lack|felge)/
/** Art der Fläche aus Rolle und Material-Schlüssel: Boden, Gehweg, Bordstein, Wand, Deckung oder Auto */
export function ps1Art(role, key = '') {
  if (key === 'bordstein' || key.startsWith('markierung')) return 'kante'
  if (key === 'gehweg' || key === 'pflaster') return 'gehweg'
  if (role === 'ground') return 'boden'
  if (AUTO.test(key)) return 'auto'
  if (DECKUNG.test(key)) return 'deckung'
  return 'wand'
}
/** Farbknoten auf ein fertiges Lambert-Material legen (Bild, Trennung, dunkler Fuß). map = Bibliotheksbild oder null */
export function ps1Flaeche(m, { map = null, rep = 1, art = 'wand' } = {}) {
  const A = ART[art] || ART.wand, auf = smoothstep(0.55, 0.8, normalWorld.y)
  const steil = float(1).sub(smoothstep(0.3, 0.6, normalWorld.y.abs()))
  const fuss = mix(float(1), mix(float(A.fuss), float(1), smoothstep(0, art === 'deckung' || art === 'auto' ? 0.55 : 1.3, positionWorld.y)), steil)
  const c = map ? materialColor.rgb.mul(ps1Bild(map, uv().mul(rep), 1 / rep)) : materialColor.rgb
  m.colorNode = vec4(c.mul(vec3(...A.ton)).mul(mix(float(1), float(A.oben), auf)).mul(fuss), 1)
  ps1Luft(m)
  eigen(m)
}
/** Gegner und Zivilisten: Uniformfarbe gegen die Straße gesetzt, mit der Entfernung stärker; schmaler heller Rand ganz nah */
export function ps1Figur(m, treffer, leucht = null) {
  const d = positionView.z.negate(), fern = smoothstep(4, 18, d), c = attribute('color', 'vec3')
  const rand = pow(float(1).sub(saturate(dot(normalView, positionViewDirection))), 3).mul(F.rand).mul(float(1).sub(smoothstep(10, 22, d)))
  // colorNode wird noch mit der Vertex-Farbe malgenommen
  m.colorNode = vec4((m.colorNode ? m.colorNode.rgb : vec3(1)).mul(mix(float(1), F.mal, fern.mul(0.6).add(0.4))), 1)
  m.emissiveNode = F.dazu.mul(c.mul(2.6).add(0.42)).mul(mix(float(0.68), float(1.3), fern)).add(vec3(1, 0.95, 0.85).mul(rand)).add(vec3(0.5, 0.12, 0.08).mul(treffer ? 1 : 0))
  if (leucht) m.emissiveNode = m.emissiveNode.add(leucht)
  eigen(m)
}

// ---------- Himmel ----------
const himmel = {}
/** Himmelsbild je Tageszeit (512 × 256): Verlauf, klobige Wolken, ferne Dächer. Horizont = Nebelfarbe, damit keine Kante entsteht */
export function ps1Himmel(zeit) {
  const key = PS1_ZEIT[zeit] ? zeit : 'abend', Z = PS1_ZEIT[key]
  if (himmel[key]) return himmel[key]
  const c = document.createElement('canvas'); c.width = 512; c.height = 256
  const g = c.getContext('2d'), dunst = '#' + new THREE.Color(Z.nebel).getHexString()
  const v = g.createLinearGradient(0, 0, 0, 256)
  for (const [o, f] of [[0, Z.oben], [0.2, Z.oben], [0.36, Z.mitte], [0.47, dunst], [1, dunst]]) v.addColorStop(o, f)
  g.fillStyle = v; g.fillRect(0, 0, 512, 256)
  let s = 71; const r = () => (s = (s * 16807) % 2147483647) / 2147483647
  if (key === 'nacht') for (let i = 0; i < 130; i++) { g.fillStyle = `rgba(200,215,255,${0.25 + r() * 0.6})`; g.fillRect(r() * 512 | 0, r() * 92 | 0, 1, 1) }
  // Sonne bzw. Mond als eckige Scheibe, wo das Licht herkommt
  const a = Z.az * Math.PI / 180, sx = (Math.atan2(Math.cos(a), Math.sin(a)) / (2 * Math.PI) + 0.5) * 512 | 0, sy = (0.5 - (key === 'abend' ? 11 : Z.el) / 180) * 256 | 0
  const [hof, kern, R] = { tag: ['255,250,232', '#fffdf2', 4], abend: ['255,196,128', '#ffe6b4', 5], nacht: ['120,146,210', '#dfe8ff', 3] }[key]
  for (const [q, o] of [[R * 5, 0.12], [R * 3.4, 0.16], [R * 2.2, 0.22]]) { g.fillStyle = `rgba(${hof},${o})`; g.beginPath(); g.arc(sx, sy, q, 0, 7); g.fill() }
  g.fillStyle = kern; for (let y = -R; y <= R; y++) { const w = Math.round(Math.sqrt(R * R + 1 - y * y)); g.fillRect(sx - w, sy + y, w * 2 + 1, 1) }
  // Wolken aus flachen Balken
  const hell = { tag: 'rgba(232,234,230,.5)', abend: 'rgba(255,186,140,.4)', nacht: 'rgba(66,84,124,.4)' }[key], tief = { tag: 'rgba(120,136,148,.35)', abend: 'rgba(92,66,96,.4)', nacht: 'rgba(16,22,38,.5)' }[key]
  for (let i = 0; i < 26; i++) {
    const x = r() * 512 | 0, y = 58 + r() * 46 | 0, w = 14 + r() * 40
    for (let k = 0; k < 5; k++) { const b = w * (1 - Math.abs(k - 1.5) * 0.24) | 0, dx = (r() - 0.5) * 12 | 0; g.fillStyle = k < 3 ? hell : tief; for (const o of [-512, 0, 512]) g.fillRect(x + dx - (b >> 1) + o, y + k * 2, b, 2) }
  }
  // Ferne Dächer im Dunst
  g.globalAlpha = 0.55; g.fillStyle = Z.stadt
  for (let x = 0; x < 512;) { const w = 5 + r() * 12 | 0, h = 5 + r() * 9 | 0; g.fillRect(x, 128 - h, w, h); if (r() < 0.3) g.fillRect(x + (w >> 1), 125 - h, 1, 3); x += w }
  const t = new THREE.CanvasTexture(c)
  t.mapping = THREE.EquirectangularReflectionMapping; t.colorSpace = THREE.SRGBColorSpace
  t.magFilter = THREE.NearestFilter; t.minFilter = THREE.LinearFilter; t.generateMipmaps = false
  return (himmel[key] = t)
}
