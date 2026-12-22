// Geteilte Materialien für das Zu-Fuß-Kit: ein Material je (Stil, Schlüssel), egal wie viele Meshes es nutzen.
// Meshes tragen userData.footMat = Schlüssel (keine Stil-Rolle → applyStyle fasst sie nicht an); restyle() tauscht alle.
// Bibliotheks-Materialien erwarten UVs in Metern (boxGeo/uvMeters), dann teilen sich alle Wände eines Typs ein Material.
import * as THREE from 'three/webgpu'
import { attribute, cameraNear, cameraProjectionMatrix, cross, dFdx, dFdy, dot, float, Fn, fwidth, materialColor, materialEmissive, materialMetalness, materialRoughness, mix, mx_noise_float, normalMap, normalView, output, positionGeometry, positionView, positionViewDirection, pow, saturate, select, smoothstep, texture, uniform, uv, vec2, vec3, vec4 } from 'three/tsl'
import { makeMaterial, paletteColor, styleBase, styleIn } from '../styles.js'
import { ps1Figur, ps1Ort } from '../ps1.js'
import { libSet } from '../materials.js'
import { figurBild } from './figur.js'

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
  // Ego-Waffen und Arme (nur mit '#vm'): kante = Farbe und Glanz, die an abgenutzten Kanten durchkommt, korn = Relief der Oberfläche
  // lack = von Hand übergesprühte Streifen (Farbe), an Kanten und Kratzern wieder durchgescheuert
  stahl: { color: 0x36383a, rough: 0.56, metal: 0.35, role: 'metal', kante: 0x9a968c, korn: 0.14, lack: 0x6b6148 },
  schwarz: { color: 0x202224, rough: 0.58, metal: 0.25, role: 'metal', kante: 0x7c7a74, korn: 0.18 },
  kunst: { color: 0x25272a, rough: 0.74, metal: 0, role: 'wheel', kante: 0x4a4c4e, korn: 0.5, matt: true },
  sand: { color: 0x7d6a4b, rough: 0.78, metal: 0, role: 'crate', kante: 0x3a3732, korn: 0.3, matt: true, lack: 0x4a4b36 },
  // Handarbeit: Gewebeklebeband, schwarzes Isolierband, Stoffstreifen (Rost-Orange = Farbe der Leute aus dem Viertel)
  klebeband: { color: 0x6b6960, rough: 0.68, metal: 0, role: 'crate', kante: 0x9a978b, korn: 0.7, matt: true, stoff: 1900, dreck: 0.6 },
  isolier: { color: 0x17181a, rough: 0.5, metal: 0, role: 'wheel', kante: 0x3c3d3f, korn: 0.3, matt: true },
  stoff: { color: 0x7f3a22, rough: 0.95, metal: 0, role: 'crate', kante: 0xa8684a, korn: 1, matt: true, stoff: 1700, dreck: 1 },
  stoffoliv: { color: 0x4c4f36, rough: 0.95, metal: 0, role: 'tree', kante: 0x7b7a58, korn: 1, matt: true, stoff: 1700, dreck: 0.7 },
  zeichen: { zeichen: true, color: 0xd9d2bd },
  gummi: { color: 0x151618, rough: 0.95, metal: 0, role: 'wheel', kante: 0x2c2d2f, korn: 1, matt: true },
  blank: { color: 0xa2a5a9, rough: 0.27, metal: 1, role: 'metal', kante: 0xd8d8d4, korn: 0.08 },
  kupfer: { color: 0xb06a3c, rough: 0.3, metal: 1, role: 'metal' },
  hand: { color: 0xffffff, rough: 0.86, metal: 0, role: 'wheel', vc: true, korn: 0.7, matt: true, stoff: 900, kante: 0x8d8168, getragen: true },
  aermel: { color: 0x5b6148, rough: 0.92, metal: 0, role: 'tree', korn: 0.8, matt: true, tarn: true, stoff: 700 },
  holz: { color: 0x6b4426, rough: 0.46, metal: 0, role: 'crate', kante: 0xa87c50, korn: 0.25, matt: true, maser: true },
  olivb: { color: 0x4b5236, rough: 0.6, metal: 0.25, role: 'metal', kante: 0x9c9a88, korn: 0.25 },
  rot: { color: 0x9a1f18, rough: 0.45, metal: 0, role: 'barrel', kante: 0xc4574c, matt: true },
  gelb: { color: 0xc99a1c, rough: 0.6, metal: 0, role: 'crate' },
  flamme: { flamme: 'stern' }, zunge: { flamme: 'zunge' }, schein: { flamme: 'schein' },
  scheibe: { color: 0x9fc4c0, rough: 0.05, metal: 0.2, role: 'glass', opacity: 0.13 },
  beschlag: { color: 0xe6e2d6, basic: true, mul: 0.55 }, // Gravuren
  lens: { color: 0x0c1a22, rough: 0.05, metal: 0.6, role: 'glass', emissive: 0x0a2230, ei: 0.4 },
  laser: { color: 0xff2a1a, emissive: 0xff2a1a, ei: 6, role: 'glass', basic: true },
  sight: { color: 0x8dff5a, basic: true, mul: 1.15 }, // Leuchtpunkte auf Kimme und Korn (auch nachts lesbar)
  flash: { color: 0xffc66b, basic: true, additive: true, mul: 6 },
  tracer: { color: 0xffd49a, basic: true, additive: true, mul: 5 },
  soldier: { color: 0xffffff, rough: 0.85, metal: 0, role: 'enemy', vc: true },
  soldierHit: { color: 0xffe2d8, rough: 0.6, metal: 0, role: 'enemy', vc: true }, // kurzer Treffer-Schimmer (figurMaterial)
  grenade: { color: 0x3b4a2c, rough: 0.6, metal: 0.3, role: 'metal' },
  warhead: { color: 0x59633f, rough: 0.55, metal: 0.4, role: 'metal' },
  decal: { decal: true },
  crate: { lib: 'moebelholz', tint: 0xc7a27a, role: 'crate' },
  pickup: { color: 0x3d5a2c, rough: 0.6, metal: 0.2, role: 'crate', emissive: 0x2a3a10, ei: 0.3 },
}
// alte Materialien des Schlüssels freigeben (GPU), restyle() baut sie beim nächsten Zugriff neu
export const defineMat = (key, def) => { DEFS[key] = def; for (const m of cache.values()) for (const k of [key, key + '#vm']) { m.get(k)?.dispose?.(); m.delete(k) } }

// ---------- Ego-Waffen: Abnutzung, Schmutz und Verdeckung (Schlüssel '…#vm') ----------
// Geometrie bringt vw = (Abnutzung, Licht) mit (parts.js, verdeckung.js). waffenLicht = wie viel Sonne die Waffe gerade
// abbekommt (viewmodel.js misst das am Auge): im Hausschatten wird sie dunkler wie die Umgebung.
export const waffenLicht = uniform(1)
// Farbausgleich: tief stehende Sonne ist kräftig orange, graues Metall sähe damit aus wie Rost. waffenTon nimmt einen Teil der
// Sonnenfarbe aus der Waffe heraus (viewmodel.js setzt ihn aus der Farbe der Sonne), die Abendstimmung bleibt.
export const waffenTon = uniform(new THREE.Color(1, 1, 1))
// Die normale Kamera schneidet alles weg, was näher als 10 cm ist – bei Waffe und Armen fehlte dadurch das hintere Ende und man
// sah in den hohlen Schaft. Teile der Ego-Ansicht schneiden darum erst bei 1,2 cm: ab TIEF_AB bleibt die Tiefe unverändert,
// davor läuft sie geradlinig bis zur Bildebene (nur Rechnung je Ecke, kein weiterer Durchgang).
const TIEF_AB = 0.16, TIEF_BIS = 0.012
export const vmWackel = uniform(0) // Retro: so stark springen die Ecken der Waffe (viewmodel.js: im Visier 0)
const nahTiefe = Fn(([retro]) => {
  const d = positionView.z.negate(), P = cameraProjectionMatrix, z = x => P.element(2).z.mul(x.negate()).add(P.element(3).z)
  const vorn = z(cameraNear).div(cameraNear).mul(TIEF_BIS), hin = z(float(TIEF_AB)) // WebGL: −n, WebGPU: 0 (Lage der Bildebene)
  const tief = select(d.greaterThan(TIEF_AB), z(d), mix(vorn, hin, d.sub(TIEF_BIS).div(TIEF_AB - TIEF_BIS)))
  const c = P.mul(vec4(positionView, 1)).toVar()
  const k = vmWackel.mul(retro).mul(smoothstep(0.14, 0.22, d)), w = c.w.max(0.05), raster = vec2(213, 120)
  return vec4(mix(c.xy, c.xy.div(w).mul(raster).round().div(raster).mul(w), k), tief, c.w)
})
export const nahSchnitt = (m, style) => { m.vertexNode = nahTiefe(float(style === 'retro' ? 1 : 0)); return m }
function egoMaterial(m, d, style) {
  const base = styleBase(style), vw = attribute('vw', 'vec2'), p = style === 'retro' ? ps1Ort(positionGeometry, 90) : positionGeometry // Retro: Muster in 11-mm-Klötzchen
  const grob = mx_noise_float(p.mul(34)), fein = mx_noise_float(p.mul(210))
  // Kratzer nur auf Fasen (vw.x), vom Rauschen in Stücke gebrochen: vorstehende Kanten sind blank, geschützte nicht
  const ab = smoothstep(0.7, 1.08, vw.x.mul(0.72).add(grob.mul(0.42)).add(fein.mul(0.22)).mul(vw.y.mul(0.5).add(0.5)))
  const licht = mix(float(0.22), float(1), pow(vw.y, 1.35))
  // Retro: Farbe je grobem Texel (4,5 mm) statt fein – sieht aus wie ein winziges Bild ohne Filter; ohne Bilddatei
  const retro = style === 'retro', texel = v => p.mul(1 / v).add(0.371).floor().mul(v), q = retro ? texel(0.0045) : p
  let c = (m.colorNode ? vec4(m.colorNode).rgb : materialColor.rgb)
  if (d.tarn) { // Tarnstoff: drei Farben in weichen Flecken
    const s = retro ? texel(0.011) : p, f1 = mx_noise_float(s.mul(vec3(17, 17, 11)).add(3.1)), f2 = mx_noise_float(s.mul(vec3(26, 26, 15)).add(9.7))
    const t = v => new THREE.Color(v), k = style === 'neon' ? 0.4 : 1, C = v => { const x = t(v); return vec3(x.r * k, x.g * k, x.b * k) }
    c = mix(mix(C(0x6e6f52), C(0x434a34), smoothstep(-0.02, 0.05, f1)), C(0x4b3d2e), smoothstep(0.16, 0.22, f2))
  }
  const eck = d.vc ? attribute('color', 'vec3').max(0.012) : vec3(1)
  if (d.lack) { // Sprühstreifen aus der Dose: schräg über die Waffe, weicher Rand, an Kanten abgewetzt
    const L = new THREE.Color(d.lack), schraeg = q.z.mul(19).add(q.y.mul(26)).add(mx_noise_float(q.mul(21)).mul(0.9)).sin()
    c = mix(c, vec3(L.r, L.g, L.b).mul(style === 'neon' ? 0.4 : 1), smoothstep(0.35, 0.75, schraeg).mul(float(1).sub(smoothstep(0.1, 0.45, mx_noise_float(q.mul(vec3(120, 120, 40)))))).mul(0.72))
  }
  if (d.dreck) { // Stoff und Klebeband: Ruß und Staub in Flecken, ausgeblichen dazwischen
    const f = mx_noise_float(q.mul(44).add(5.2)).add(mx_noise_float(q.mul(150)).mul(0.5))
    c = mix(c, c.mul(vec3(0.34, 0.33, 0.32)), smoothstep(0.02, 0.55, f).mul(d.dreck * 0.85)); c = mix(c, vec3(0.33, 0.27, 0.2), smoothstep(0.1, 0.7, f.negate()).mul(d.dreck * 0.4))
  }
  if (d.getragen) { // Handschuh: helle Scheuerstellen und eingetrockneter Dreck
    const S = new THREE.Color(0x8d8168)
    c = mix(c, vec3(S.r, S.g, S.b).div(eck), smoothstep(0.12, 0.5, mx_noise_float(q.mul(62)).add(mx_noise_float(q.mul(230)).mul(0.45))).mul(0.32)) // durch die Eckenfarbe geteilt: three malt sie danach wieder drauf
  }
  if (d.maser) { // Holz: Maserung entlang des Laufs, dunkle Jahresringe
    const g1 = mx_noise_float(p.mul(vec3(95, 60, 5))), g2 = mx_noise_float(p.mul(vec3(420, 300, 14)))
    c = c.mul(float(0.86).add(g1.mul(0.5)).add(g2.mul(0.28)).max(0.3))
  }
  const an = m.emissive && m.emissiveIntensity && m.emissive.getHex() // Neon: Figuren-Leuchten bleibt, Waffe nicht
  if (retro) { // gebackenes Licht je Ecke, dazu grobe Helligkeits-Sprünge von Texel zu Texel
    const kachel = mx_noise_float(q.mul(170)).mul(0.5).add(mx_noise_float(q.mul(47)).mul(0.35)).mul(5).round().div(5)
    m.colorNode = vec4(c.mul(float(1).add(kachel.mul(0.5))).mul(mix(float(0.55), float(1.6), vw.y)).mul(mix(float(0.62), float(1), waffenLicht)), 1)
    return m
  }
  if (base !== 'realistic') {
    // gezeichnete Stile: helle Kante statt Kratzern, Verdeckung sanfter
    const K = new THREE.Color(d.kante ?? 0xffffff)
    m.colorNode = vec4(mix(c, vec3(K.r, K.g, K.b), d.kante ? vw.x.mul(0.5) : 0).mul(mix(float(0.5), float(1), vw.y)).mul(mix(float(0.62), float(1), waffenLicht)), 1)
    return m
  }
  const K = new THREE.Color(d.kante ?? 0xffffff), staub = smoothstep(0.05, 0.5, grob.add(fein.mul(0.3)))
  c = c.mul(float(0.9).add(fein.mul(0.1))).mul(mix(float(1), float(1.16), staub))
  if (d.kante) c = mix(c, vec3(K.r, K.g, K.b), ab.mul(d.matt ? 0.55 : 0.85))
  if (style === 'neon') c = c.mul(0.45)
  m.colorNode = vec4(c.mul(waffenTon).mul(licht).mul(d.tarn ? mix(float(1.75), float(1.5), waffenLicht) : mix(float(0.62), float(1), waffenLicht)), 1) // Tarnärmel: im Schatten aufgehellt, sonst sieht man das Muster nicht
  m.roughnessNode = saturate(materialRoughness.add(grob.mul(0.1)).add(fein.mul(0.05)).add(staub.mul(0.07)).sub(d.kante && !d.matt ? ab.mul(0.16) : 0)).max(0.12)
  if (d.kante && !d.matt) m.metalnessNode = mix(materialMetalness, float(1), ab)
  m.aoNode = licht.mul(mix(float(0.75), float(1), waffenLicht))
  // Relief ohne Bild: Körnung (Kunststoff, Leder) oder Gewebe, Steigung aus den Bildschirm-Ableitungen
  if (d.korn) {
    // Gewebe nur, solange ein Faden breiter als ein Pixel ist (sonst flimmert es im Mündungslicht)
    const faden = d.stoff ? p.x.add(p.z).mul(d.stoff) : null, fadenK = d.stoff ? float(1).sub(smoothstep(0.7, 1.7, fwidth(faden).max(fwidth(p.y.mul(d.stoff))))) : null
    const h = d.stoff ? faden.sin().mul(p.y.sub(p.z).mul(d.stoff).sin()).mul(fadenK).mul(0.00011).add(fein.mul(0.00016)) : mx_noise_float(p.mul(900)).mul(smoothstep(0.16, 0.4, positionView.length())).mul(float(1).sub(smoothstep(0.2, 0.5, fwidth(p).length().mul(900)))).mul(0.00011).add(fein.mul(0.00005))
    const nah = float(1).sub(smoothstep(0.35, 0.8, positionView.length())), H = h.mul(d.korn).mul(nah)
    const sx = dFdx(positionView), sy = dFdy(positionView), r1 = cross(sy, normalView), r2 = cross(normalView, sx), det = dot(sx, r1)
    m.normalNode = normalView.mul(det.abs()).sub(r1.mul(dFdx(H)).add(r2.mul(dFdy(H))).mul(det.sign())).normalize()
  }
  // Finstere Stile: ein Hauch Eigenhelligkeit, damit Waffe und Handschuhe kein schwarzer Umriss werden
  const hauch = { nebel: 0.13, regen: 0.09, endzeit: 0.05, noir: 0.035, neon: 0.06 }[style]
  if (hauch) { m.emissive?.set(0); m.emissiveNode = c.mul(eck).mul(licht).mul(hauch) } else if (!an) m.emissiveNode = null
  return m
}

const cache = new Map() // style → Map(key → Material)
let ps1 = false // Retro als PS1-Shooter: nur solange ein Ego-Shooter läuft (kontext.js) – das Hüpfspiel nutzt dieselben Materialien
export const setPs1Mats = an => { ps1 = !!an }
// Einschusslöcher: 2×2 Bilder in einem (oben links Stein, oben rechts Blech, unten links Holz, unten rechts Glas),
// dazu ein Relief aus denselben Höhen, damit Krater im Licht wirklich hohl aussehen
let lochTex = null
function loecher() {
  if (lochTex) return lochTex
  const N = 128, B = N * 2, farb = document.createElement('canvas'), rel = document.createElement('canvas'); farb.width = farb.height = rel.width = rel.height = B
  const gf = farb.getContext('2d'), gr = rel.getContext('2d'), F = gf.createImageData(B, B), H = gr.createImageData(B, B), hoch = new Float32Array(B * B)
  let s = 99; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  const wellen = (n, f0, f1) => { const w = Array.from({ length: n }, () => [Math.round(f0 + rnd() * (f1 - f0)), rnd() * 6.28, 0.4 + rnd() * 0.6]); return a => w.reduce((x, [f, p, k]) => x + Math.sin(a * f + p) * k, 0) / n }
  const w1 = wellen(6, 2, 13), w2 = wellen(6, 3, 17), w3 = wellen(5, 2, 9), risse = Array.from({ length: 9 }, (_, i) => [(i + rnd() * 0.7) / 9 * 6.28, 0.5 + rnd() * 0.5]), fein = Float32Array.from({ length: N * N }, rnd)
  const st = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t) }
  for (let art = 0; art < 4; art++) for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const X = x + art % 2 * N, Y = y + (art < 2 ? 0 : N), i = Y * B + X, u = (x + 0.5) / N * 2 - 1, v = (y + 0.5) / N * 2 - 1, r = Math.hypot(u, v), a = Math.atan2(v, u), k = fein[y * N + x]
    let c = [0, 0, 0], al = 0, h = 0
    if (art === 0) { // Krater: dunkles Loch, helle frische Bruchfläche mit ausgefranstem Rand, Staubhof
      const R1 = 0.17 + w2(a) * 0.05, R2 = 0.5 + w1(a) * 0.24, innen = 1 - st(R1 * 0.75, R1 * 1.25, r), bruch = 1 - st(R2 * 0.9, R2 * 1.04, r), hof = (1 - st(R2, 0.98, r)) * 0.34
      const q = (0.6 + k * 0.16 + w1(a * 2 + r * 5) * 0.14) * (0.62 + 0.38 * st(R1, R2, r)); c = [q * 1.02, q * 0.98, q * 0.9].map(z => z * (1 - innen) + 0.03 * innen); al = Math.max(innen, bruch * 0.96, hof); if (al === hof) c = [0.2, 0.18, 0.16]
      h = -innen * 1 - bruch * (0.55 * (1 - r / R2) + 0.22) + k * 0.05 * bruch
    } else if (art === 1) { // Blech: rundes Loch, blanker eingedrückter Rand, abgeplatzter Lack
      const R1 = 0.3 + w2(a) * 0.02, R2 = 0.5 + w1(a) * 0.12, innen = 1 - st(R1 * 0.92, R1 * 1.05, r), rand = 1 - st(R2 * 0.94, R2 * 1.03, r), hof = (1 - st(R2, 0.92, r)) * 0.4
      const q = 0.62 + k * 0.1 + Math.sin(a * 23) * 0.05; c = innen > 0.5 ? [0.015, 0.015, 0.018] : rand > 0.5 ? [q, q, q * 1.02] : [0.1, 0.09, 0.08]; al = Math.max(innen, rand, hof); h = -innen - rand * 0.5 * (1 - st(R1, R2, r))
    } else if (art === 2) { // Holz: Loch, längs der Faser (u) aufgesplittert
      const e = Math.hypot(u * 0.6, v * 1.5), R1 = 0.2 + w3(a) * 0.04, faser = Math.sin(v * 46 + Math.sin(u * 5) * 1.2), R2 = 0.46 + faser * 0.13 + w1(a) * 0.1, innen = 1 - st(R1 * 0.85, R1 * 1.2, e), bruch = 1 - st(R2 * 0.92, R2 * 1.04, e)
      const q = 0.5 + faser * 0.12 + k * 0.1; c = [q * 1.15, q * 0.86, q * 0.56].map(z => z * (1 - innen) + 0.03 * innen); al = Math.max(innen, bruch * 0.95); h = -innen - bruch * (0.35 + faser * 0.2)
    } else { // Glas: Loch, matter Ring, Sprünge strahlenförmig und zwei Ringe
      let riss = 0; for (const [w, l] of risse) { let d = Math.abs(a - w + Math.sin(r * 9 + w) * 0.06); d = Math.max(0, Math.min(d, 6.283 - d)) * r; if (r < l) riss = Math.max(riss, (1 - st(0.004, 0.02, d)) * (1 - r / l * 0.6)) }
      for (const R of [0.3, 0.52]) riss = Math.max(riss, (1 - st(0.004, 0.018, Math.abs(r - R - w2(a) * 0.05))) * 0.6 * (Math.sin(a * 5 + R * 20) > -0.2 ? 1 : 0))
      const innen = 1 - st(0.07, 0.1, r), matt = (1 - st(0.1, 0.24 + w1(a) * 0.05, r)) * 0.8; c = innen > 0.5 ? [0.02, 0.02, 0.02] : [0.86, 0.93, 0.95]; al = Math.max(innen, matt, riss * 0.85); h = -innen * 0.3
    }
    hoch[i] = h; for (let z = 0; z < 3; z++) F.data[i * 4 + z] = 255 * Math.min(1, Math.max(0, c[z])); F.data[i * 4 + 3] = 255 * al * (r > 0.97 ? 0 : 1)
  }
  for (let y = 0; y < B; y++) for (let x = 0; x < B; x++) {
    const i = y * B + x, dx = (hoch[i + (x < B - 1 ? 1 : 0)] - hoch[i - (x ? 1 : 0)]) * 5, dy = (hoch[i + (y < B - 1 ? B : 0)] - hoch[i - (y ? B : 0)]) * 5, l = Math.hypot(dx, dy, 1)
    H.data[i * 4] = 127.5 - dx / l * 127.5; H.data[i * 4 + 1] = 127.5 + dy / l * 127.5; H.data[i * 4 + 2] = 127.5 + 127.5 / l; H.data[i * 4 + 3] = 255
  }
  gf.putImageData(F, 0, 0); gr.putImageData(H, 0, 0)
  const map = new THREE.CanvasTexture(farb), relief = new THREE.CanvasTexture(rel); map.colorSpace = THREE.SRGBColorSpace; map.anisotropy = relief.anisotropy = 4
  return (lochTex = { map, relief })
}

// Mündungsfeuer-Bilder: 'stern' = Blick auf die Mündung (heller Kern, ungleiche Zacken), 'zunge' = von der Seite
const flammen = {}
function flammenTex(art) {
  if (flammen[art]) return flammen[art]
  const N = 128, c = document.createElement('canvas'); c.width = N; c.height = N
  const g = c.getContext('2d'), im = g.createImageData(N, N)
  if (art === 'schein') { // nur Helligkeit, fällt weich ab: Blendung um die Mündung
    for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const r = Math.hypot((x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1), k = Math.max(0, 1 - r) ** 2.4, i = (y * N + x) * 4; im.data[i] = 255 * Math.min(1, k * 0.95); im.data[i + 1] = 255 * k * 0.5; im.data[i + 2] = 255 * k * 0.17; im.data[i + 3] = 255 * k }
    g.putImageData(im, 0, 0); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return (flammen[art] = t)
  }
  let s = art === 'stern' ? 41 : 87; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  const z = Array.from({ length: 11 }, (_, i) => ({ a: (i + rnd() * 0.7) / 11 * Math.PI * 2, l: 0.4 + rnd() * 0.58, b: 0.1 + rnd() * 0.16 }))
  const rau = Array.from({ length: 6 }, () => [3 + rnd() * 9, rnd() * 6.28, 5 + rnd() * 14, rnd() * 6.28])
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const u = (x + 0.5) / N * 2 - 1, v = (y + 0.5) / N * 2 - 1; let k = 0
    if (art === 'stern') {
      const r = Math.hypot(u, v), a = Math.atan2(v, u)
      for (const q of z) { let d = Math.abs(a - q.a) % (Math.PI * 2); d = Math.min(d, Math.PI * 2 - d); const w = q.b * (1 - r / q.l); if (w > 0) k += Math.max(0, 1 - d * (0.35 + r) / w) ** 1.8 * (1 - r / q.l) ** 1.5 }
      k += Math.exp(-r * r * 26) * 1.6 + Math.exp(-r * r * 7) * 0.22 * (1 - r)
    } else { // Zunge: links die Mündung (heiß, dick), nach rechts dünn und zerrissen
      const t = (1 + u) / 2, w = 0.5 * Math.sin(Math.min(1, t * 2.4 + 0.18) * Math.PI / 2) * (1 - t) ** 0.7; let n = 0
      for (const [f, p, h, q] of rau) n += Math.sin(t * f + p + v * h + q) / 6
      k = Math.max(0, 1 - Math.abs(v + n * 0.12 * t) / Math.max(0.02, w * (1 + n * 0.5))) ** 1.2 * (1 - t) ** 0.8 * 1.5
    }
    k *= Math.max(0, 1 - Math.max(Math.abs(u), Math.abs(v)) ** 8); const i = (y * N + x) * 4
    k = Math.min(1.6, k); im.data[i] = 255 * Math.min(1, k * 1.3); im.data[i + 1] = 255 * Math.min(1, k * k * 0.7 + k * 0.22); im.data[i + 2] = 255 * Math.min(1, k ** 3 * 0.4 + k * 0.05); im.data[i + 3] = 255 * Math.min(1, k * 1.1)
  }
  g.putImageData(im, 0, 0)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace
  return (flammen[art] = t)
}

// Retro: Mündungsfeuer als grobes Bildchen (16 × 16, vier Farben, harte Kante) wie in alten Konsolen-Spielen
function flammenGrob(art) {
  const key = art + '-grob'; if (flammen[key]) return flammen[key]
  const N = 16, c = document.createElement('canvas'); c.width = c.height = N
  const g = c.getContext('2d'), F = ['#fffbe0', '#ffe05a', '#ff9420', '#c83a10']
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const u = (x + 0.5) / N * 2 - 1, v = (y + 0.5) / N * 2 - 1, r = Math.hypot(u, v), a = Math.atan2(v, u)
    const k = art === 'stern' ? (0.42 + 0.56 * Math.abs(Math.cos(a * 2.5 + 0.4)) ** 2.2) - r : art === 'zunge' ? (1 - (1 + u) / 2) * 0.75 - Math.abs(v) * 0.9 + ((x * 7 + y * 5) % 3) * 0.05 : -1
    if (k <= 0) continue
    g.fillStyle = F[k > 0.42 ? 0 : k > 0.27 ? 1 : k > 0.12 ? 2 : 3]; g.fillRect(x, y, 1, 1)
  }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.magFilter = t.minFilter = THREE.NearestFilter; t.generateMipmaps = false
  return (flammen[key] = t)
}
// Zeichen der Rebellen (frei erfunden): Hausgiebel über einem gebrochenen Balken, mit breitem Pinsel, Farbe läuft und blättert
let zeichenBild = null
function zeichenTex(retro) {
  zeichenBild ||= {}; const key = retro ? 'grob' : 'fein'; if (zeichenBild[key]) return zeichenBild[key]
  const N = retro ? 16 : 128, c = document.createElement('canvas'); c.width = c.height = N
  const g = c.getContext('2d'); let s = 23; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  g.strokeStyle = g.fillStyle = '#fff'; g.lineCap = 'butt'; g.lineJoin = 'miter'; g.scale(N / 128, N / 128); g.lineWidth = 15
  const zug = (...q) => { g.beginPath(); q.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.stroke() }
  zug([12, 66], [62, 18], [114, 62]); zug([24, 92], [56, 88]); zug([70, 100], [106, 95]); zug([57, 74], [70, 112])
  if (!retro) {
    for (const [x, y, l] of [[30, 98, 14], [88, 102, 18], [40, 46, 12]]) { g.fillRect(x, y, 3, l); g.beginPath(); g.arc(x + 1.5, y + l, 2.4, 0, 7); g.fill() } // Farbnasen
    g.globalCompositeOperation = 'destination-out'
    for (let i = 0; i < 260; i++) { g.globalAlpha = 0.35 + rnd() * 0.65; g.fillRect(rnd() * 128, rnd() * 128, 1 + rnd() * 5, 1 + rnd() * 1.6) } // Pinselriefen, abgeplatzt
  }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; if (retro) { t.magFilter = t.minFilter = THREE.NearestFilter; t.generateMipmaps = false } else t.anisotropy = 4
  return (zeichenBild[key] = t)
}
// Figuren (figur.js): Stoff, Tarnmuster, Schmutz und Falten aus der Ruhelage (wandert mit dem Körper mit), Gesicht und Aufnäher aus
// dem Figurenbild. Retro rechnet alles auf 2,4-cm-Blöcken: grobe Textur wie auf der PS1.
function figurMaterial(m, style, hit) {
  const base = styleBase(style), real = base === 'realistic', retro = style === 'retro', fig = attribute('fig', 'vec4'), farbe = attribute('color', 'vec3')
  const p0 = positionGeometry, p = retro ? p0.mul(42).floor().add(0.5).div(42) : p0, bild = texture(figurBild(retro), uv())
  const stoff = float(1).sub(saturate(fig.x)), hart = saturate(fig.x).mul(float(1).sub(saturate(fig.x.sub(1)))), haut = saturate(fig.x.sub(1)).mul(float(1).sub(saturate(fig.x.sub(2)))), visier = saturate(fig.x.sub(3))
  // Tarnmuster: drei Töne in weichen Flecken, als Faktor auf die Stofffarbe
  const f1 = mx_noise_float(p.mul(vec3(11, 8, 11)).add(3.1)), f2 = mx_noise_float(p.mul(vec3(17, 12, 17)).add(9.7)), w = retro ? 0.01 : 0.05
  const tarn = mix(mix(vec3(1), vec3(0.5, 0.56, 0.5), smoothstep(-0.02, w, f1)), vec3(0.56, 0.42, 0.34), smoothstep(0.17, 0.17 + w, f2))
  let f = bild.rgb.mul(mix(vec3(1), tarn, fig.w))
  if (real || retro) {
    const grob = mx_noise_float(p.mul(7).add(1.3)), fein = mx_noise_float(p.mul(retro ? 40 : 95)), staub = smoothstep(0.55, 0.02, p.y.add(grob.mul(0.16)))
    f = f.mul(float(1).add(grob.mul(retro ? 0.24 : 0.16)).add(fein.mul(retro ? 0.3 : 0.14)))
    f = mix(f, f.mul(0.7).add(vec3(0.09, 0.075, 0.055)), staub.mul(0.6)) // Straßenstaub an Stiefeln und Hosenbeinen
    if (real) {
      m.clearcoat = 0
      const kratz = smoothstep(0.28, 0.5, mx_noise_float(p.mul(vec3(60, 18, 60)))).mul(hart)
      f = f.add(kratz.mul(0.05))
      m.roughnessNode = stoff.mul(0.93).add(hart.mul(float(0.5).add(grob.mul(0.16)))).add(haut.mul(0.6)).add(saturate(fig.x.sub(2)).mul(0.42)).sub(visier.mul(0.32)).clamp(0.1, 1)
      // Relief: weiche Falten im Stoff und Gewebe, Steigung aus den Bildschirm-Ableitungen
      const falte = mx_noise_float(p.mul(vec3(26, 13, 26)).add(f1.mul(1.6))).mul(0.0042).add(mx_noise_float(p.mul(330)).mul(0.0004)).mul(stoff), nah = float(1).sub(smoothstep(9, 22, positionView.length())), H = falte.mul(nah)
      const sx = dFdx(positionView), sy = dFdy(positionView), r1 = cross(sy, normalView), r2 = cross(normalView, sx), det = dot(sx, r1)
      m.normalNode = normalView.mul(det.abs()).sub(r1.mul(dFdx(H)).add(r2.mul(dFdy(H))).mul(det.sign())).normalize()
    }
  }
  if (style === 'neon') f = f.mul(0.6)
  if (retro && !ps1) f = f.mul(1.4) // die groben Farbstufen schlucken dunkles Blau: etwas heller, damit man sie auf 40 m sieht
  m.colorNode = vec4(materialColor.rgb.mul(f), 1) // die Eckfarbe kommt im Material dazu
  // Leuchtteile (Signalstreifen, Sehschlitz) und Stil-Licht: Neon mit Rand in der Farbe der Seite, Comic mit warmem Rand
  const rand = pow(float(1).sub(saturate(dot(normalView, positionViewDirection))), 2.5), leucht = farbe.mul(bild.rgb).mul(fig.y)
  let e = leucht.mul(real ? 0.9 : 0.5)
  const fern = smoothstep(10, 40, positionView.length())
  if (style !== 'neon') e = e.add(farbe.mul(f).mul(fern).mul(retro ? 0.5 : 0.2)) // fern heben sie sich aus dem Häuserschatten ab
  const dunst = { nebel: 0.026, endzeit: 0.02 }[style]
  if (dunst) { // der Bodennebel dieser Stile verschluckt Figuren schon auf 15 m: sie bekommen nur den Dunst nach Entfernung, und die Streifen glimmen durch
    e = e.add(leucht.mul(smoothstep(6, 26, positionView.length())).mul(2)).add(farbe.mul(f).mul(style === 'nebel' ? 0.1 : 0))
    m.fog = false
    const tiefe = positionView.length().mul(dunst), k = float(1).sub(tiefe.mul(tiefe).negate().exp()).mul(0.85)
    m.outputNode = vec4(mix(output.rgb, vec3(...new THREE.Color(paletteColor(style, 'fog')).toArray()), k), output.a)
  }
  if (hit) e = e.add(style === 'comic' ? vec3(1, 0.85, 0.75).mul(0.5) : vec3(0.07, 0.014, 0.012))
  if (style === 'neon') e = e.add(farbe.mul(0.5 + hit)).add(leucht.mul(2.2)).add(mix(vec3(1, 0.12, 0.75), vec3(0, 0.95, 1), fig.z).mul(rand).mul(1.6))
  else if (style === 'regen') e = e.add(mix(vec3(1, 0.12, 0.75), vec3(0, 0.95, 1), fig.z).mul(rand).mul(0.35))
  else if (style === 'comic') e = e.add(vec3(1, 0.9, 0.7).mul(rand).mul(0.45))
  else if (style === 'toon') e = e.add(vec3(1, 0.96, 0.88).mul(rand).mul(0.35))
  else if (style === 'noir') e = e.add(vec3(1, 1, 1).mul(rand).mul(0.1)) // heller Umriss vor schwarzen Schatten
  m.emissiveNode = e
  if (retro && ps1) ps1Figur(m, hit, leucht.mul(0.5)) // PS1-Shooter: Helligkeit gegen die Straße gesetzt, Texturblöcke bleiben
}

function build(style, key) {
  if (key.endsWith('#vm')) { const k = key.slice(0, -3), d = DEFS[k], m = build(style, k); return nahSchnitt(d && !d.basic && !d.flamme && (!d.lib || d.bild) && !d.decal && !d.zeichen && k !== 'lens' && k !== 'scheibe' ? egoMaterial(m, d, style) : m, style) }
  const d = DEFS[key] || (key.startsWith('lib:') ? { lib: key.slice(4) } : { color: 0xff00ff })
  if (d.decal) {
    const { map, relief } = loecher(), real = styleBase(style) === 'realistic', at = uv().mul(0.5).add(attribute('zelle', 'vec2')), t = texture(map, at)
    const m = real ? new THREE.MeshStandardNodeMaterial({ roughness: 0.92 }) : new THREE.MeshLambertNodeMaterial()
    m.colorNode = vec4(t.rgb, 1); m.opacityNode = t.a; m.transparent = true; m.depthWrite = false; m.polygonOffset = true; m.polygonOffsetFactor = -4; m.polygonOffsetUnits = -4
    if (real) m.normalNode = normalMap(texture(relief, at), vec2(1.4, 1.4))
    return m
  }
  if (d.zeichen) {
    const o = { color: d.color, map: zeichenTex(style === 'retro'), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }
    return styleBase(style) === 'realistic' ? new THREE.MeshStandardNodeMaterial({ ...o, roughness: 0.85 }) : new THREE.MeshLambertNodeMaterial(o)
  }
  if (d.flamme && style === 'retro') return new THREE.MeshBasicMaterial({ map: flammenGrob(d.flamme), transparent: true, alphaTest: 0.5, depthWrite: false, toneMapped: false, side: THREE.DoubleSide, fog: false })
  if (d.flamme) return new THREE.MeshBasicMaterial({ map: flammenTex(d.flamme), color: new THREE.Color(style === 'neon' ? 0xff9adf : 0xffd2a0).multiplyScalar(2.4), transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false, side: THREE.DoubleSide, fog: false })
  if (d.basic) {
    const m = new THREE.MeshBasicMaterial({ color: new THREE.Color(d.color).multiplyScalar(d.mul || d.ei || 1), transparent: !!d.additive, depthWrite: !d.additive, blending: d.additive ? THREE.AdditiveBlending : THREE.NormalBlending, toneMapped: false, side: THREE.DoubleSide, fog: false })
    return m
  }
  // colors: { toon, lowpoly } = eigene Farbe je Stil; styles: ['realistic'] = Bild nur in diesen Stilen; set = fertiger Bildsatz (z. B. world.ground)
  const opts = { key, ps1, color: d.colors?.[style] ?? d.colors?.[styleBase(style)] ?? d.color }
  if ((d.lib || d.set) && styleIn(d.styles, style)) {
    let s; try { s = d.set || libSet(d.lib) } catch { s = null }
    if (s) { opts.texSet = d.tint != null || d.metal != null ? { ...s, tint: d.tint, metal: d.metal ?? s.metal } : s; opts.texRepeat = 1 / (d.tile || s.scale || 2) }
  }
  if (d.vc) opts.vertexColors = true
  if (d.emissive) { opts.emissive = d.emissive; opts.emissiveIntensity = d.ei ?? 1 }
  const m = makeMaterial(style, d.role || 'wall', opts)
  if (!opts.texSet && 'roughness' in m) { if (d.rough != null) m.roughness = d.rough; if (d.metal != null) m.metalness = d.metal }
  else if (opts.texSet && 'roughness' in m && d.rough != null && styleBase(style) !== 'realistic') m.roughness = d.rough
  if (d.opacity != null) { m.transparent = true; m.opacity = d.opacity; m.depthWrite = false }
  if (d.vc && (styleBase(style) !== 'realistic' || d.korn)) m.color.set(0xffffff) // Farben kommen aus den Vertex-Farben
  if (key === 'soldier' || key === 'soldierHit') figurMaterial(m, style, key === 'soldierHit' ? 1 : 0)
  return m
}
// three: Texture.clone() setzt needsUpdate – eine Kachel-Kopie eines noch ladenden Bibliotheksbilds hätte dann
// version 1 ohne Bild, und der Renderer bricht ab („reading 'complete'“). Solche Kopien zurück auf „noch nicht da“;
// refreshRepeats() lädt sie hoch, sobald das Bild da ist.
const MAPS = ['map', 'normalMap', 'roughnessMap', 'aoMap', 'metalnessMap', 'emissiveMap']
export function settleMat(m) { for (const k of MAPS) { const t = m?.[k]; if (t?.isTexture && t.image == null && t.version > 0) t.version = 0 } return m }
export function settleTree(root) { root.traverse(o => { if (o.material) for (const m of [].concat(o.material)) settleMat(m) }) }
export function fmat(key, style) {
  const ck = style === 'retro' && ps1 ? 'retro#ps1' : style
  let m = cache.get(ck); if (!m) cache.set(ck, (m = new Map()))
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
