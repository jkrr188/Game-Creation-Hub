// Bergpanorama rund um die Strecke (world.berge): ein echtes Gebirge aus Rauschen in 0,8–3,6 km Entfernung, auf eine Kugel
// knapp hinter der Dunstwand zusammengeschoben. Die Blickrichtung zu jedem Punkt bleibt, deshalb stimmen Umriss und Licht,
// und es passt trotzdem vor die Kamera-Ferne. Folgt der Kamera, kein Nebel, keine Schatten, ein Draw-Call.
import * as THREE from 'three/webgpu'
import { attribute, float, mix, mx_noise_float, smoothstep, texture, vec2, vec3, vec4 } from 'three/tsl'
import { ImprovedNoise } from 'three/addons/math/ImprovedNoise.js'
import { styleBase } from '../styles.js'
import { libSet } from '../materials.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
// Tönung je Stil (Realistisch: Farben kommen aus Fels-Foto und Höhe, Dunst macht der Knoten unten)
const TON = { realistic: 0xffffff, goldstunde: 0xffcfa6, neon: 0x2c3f63, regen: 0x2a3444, comic: 0xffffff, lowpoly: 0xe9f0ee, frost: 0xe4eefc, nebel: 0x59635f, endzeit: 0xb99c7c, retro: 0xb9a6d6, noir: 0x9a9a9a }
// Landschaften: wald/matte/fels = Farben von unten nach oben, schnee = Schneegrenze in m (0 = keiner), baum = Baumgrenze (m), ton = Färbung des Fels-Fotos,
// huegel/kette = Höhe der Vorberge und der hohen Kette (m), scharf = 1 Grate, 0 runde Kuppen
const ARTEN = {
  alpen: { wald: 0x26382a, matte: 0x5d6a40, fels: 0x6a6b70, schnee: 470, baum: 260, ton: [0.8, 0.92, 1.12], huegel: 210, kette: 780, scharf: 0.78, luft: 0xb4c8de },
  lehm: { wald: 0x57482c, matte: 0x9a6a44, fels: 0xa8603e, schnee: 0, baum: 70, ton: [1.5, 0.86, 0.6], huegel: 330, kette: 620, scharf: 0.55, luft: 0xd9a688 },
  wald: { wald: 0x22342a, matte: 0x2f4431, fels: 0x4a5247, schnee: 0, baum: 900, ton: [0.8, 0.9, 0.82], huegel: 300, kette: 560, scharf: 0.12, luft: 0xa9bab0 },
}

/** baueBerge(root, { art: 'alpen' | 'lehm' | 'wald', hoehe, seed, luft }) → { mesh, apply(style, stufe), folge(kamera, sichtgrenze) } */
export function baueBerge(root, { art = 'alpen', hoehe = 1, seed = 3, luft = null, fein: dicht = false } = {}) { // fein = engeres Netz (ab Stufe Hoch): scharfe Grate
  const L = ARTEN[art] || ARTEN.alpen, NA = dicht ? 1000 : 640, NR = dicht ? 80 : 52, R0 = 800, R1 = 3600, noise = new ImprovedNoise()
  const fbm = (x, z, f, n, o = 0) => { let h = 0, a = 0.5; for (let i = 0; i < n; i++) { h += a * noise.noise(x * f + seed * 3.7 + o, i * 4.1 + o, z * f - seed * 1.9); a *= 0.5; f *= 2.07 } return h }
  // Massiv: breite Formen entscheiden, wo es hoch ist; Grate sitzen nur oben drauf, Rinnen ziehen die Flanken hinunter
  const relief = (x, z) => {
    const wx = x + 260 * fbm(x, z, 1 / 900, 2, 11), wz = z + 260 * fbm(x, z, 1 / 900, 2, 23)
    const masse = smooth(-0.34, 0.42, fbm(wx, wz, 1 / 1500, 2)), n = fbm(wx, wz, 1 / 620, 4, 7), grat = 1 - Math.min(1, Math.abs(n) * 2.9), rund = 0.5 + n
    return masse * (0.5 + 0.5 * (L.scharf * grat ** 1.5 + (1 - L.scharf) * rund)) + 0.05 * fbm(wx, wz, 1 / 120, 3, 31)
  }
  const P = [], I = [], D = []
  for (let i = 0; i < NR; i++) {
    const t = i / (NR - 1), r = R0 + (R1 - R0) * t ** 1.3
    for (let j = 0; j < NA; j++) {
      const a = j / NA * Math.PI * 2, x = Math.sin(a) * r, z = Math.cos(a) * r
      // Vorne Waldhügel, dahinter die hohe Kette; ringsum verschieden hoch, damit einzelne Gipfel herausstehen
      const kette = 0.72 + 0.24 * Math.sin(a * 2 + seed) + 0.14 * Math.sin(a * 5 + 1.3)
      P.push(x, -60 + (L.huegel * smooth(R0, 1250, r) + L.kette * smooth(1250, 2700, r) * kette) * relief(x, z) * hoehe, z); D.push(t)
      if (i < NR - 1) { const q = i * NA + j, w = i * NA + (j + 1) % NA; I.push(q, q + NA, w, w, q + NA, w + NA) }
    }
  }
  const geo = new THREE.BufferGeometry()
  geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setIndex(I); geo.computeVertexNormals()
  geo.setAttribute('ort', new THREE.Float32BufferAttribute(P, 3)) // echter Ort in Metern, für Foto und Rauschen im Material
  // Farben: unten Bergwald, darüber Matten und Fels, oben Schnee, wo er liegen bleibt. Die Ferne wird luftig.
  const N = geo.attributes.normal, C = new Float32Array(P.length), B = new Float32Array(D.length * 4), c = new THREE.Color()
  const wald = new THREE.Color(L.wald), matte = new THREE.Color(L.matte), fels = new THREE.Color(L.fels), schnee = new THREE.Color(0xd3dce8), dunst = new THREE.Color(luft ?? L.luft)
  for (let q = 0; q < D.length; q++) {
    const x = P[q * 3], y = P[q * 3 + 1], z = P[q * 3 + 2], ny = N.getY(q), u = noise.noise(x * 0.006, 4.2, z * 0.006) + 0.5 * noise.noise(x * 0.019, 8.2, z * 0.019)
    const baum = (1 - smooth(L.baum - 50, L.baum + 40, y + u * 90)) * smooth(0.45, 0.7, ny), stein = Math.max(smooth(L.baum + 60, L.baum + 230, y + u * 110), smooth(0.86, 0.66, ny))
    const weiss = L.schnee ? smooth(L.schnee - 60, L.schnee + 90, y + u * 120) * smooth(0.62, 0.86, ny) : 0 // steile Wände bleiben Fels
    c.copy(matte).lerp(fels, stein).lerp(wald, baum).lerp(schnee, weiss)
    B.set([baum * (1 - weiss), stein * (1 - baum), weiss, 0.16 + 0.42 * D[q]], q * 4)
    c.lerp(dunst, B[q * 4 + 3]); C.set([c.r, c.g, c.b], q * 3)
  }
  geo.setAttribute('color', new THREE.BufferAttribute(C, 3)); geo.setAttribute('belag', new THREE.BufferAttribute(B, 4))
  // Auf die Kugel schieben: Richtung bleibt, Abstand 1,02–1,07 (Tiefen-Reihenfolge bleibt)
  for (let q = 0; q < D.length; q++) { const l = Math.hypot(P[q * 3], P[q * 3 + 1], P[q * 3 + 2]), k = (1.02 + 0.05 * D[q]) / l; geo.attributes.position.setXYZ(q, P[q * 3] * k, P[q * 3 + 1] * k, P[q * 3 + 2] * k) }
  // Realistisch: Fels-Foto von der Seite aufgelegt, Baumwipfel als feines Muster, Schnee mit ausgefranster Grenze, darüber Luft
  function echt(einfach) { // einfach (Stufe Niedrig): ein Rauschen statt drei
    const m = new THREE.MeshStandardNodeMaterial({ color: 0xffffff, fog: false, roughness: 1, metalness: 0 })
    const o = attribute('ort', 'vec3'), b = attribute('belag', 'vec4'), foto = libSet('fels').map, ton = vec3(...L.ton), f = hex => { const k = new THREE.Color(hex); return vec3(k.r, k.g, k.b) }
    const fein = mx_noise_float(o.mul(0.05)), grob = einfach ? fein.mul(0.6) : mx_noise_float(o.mul(0.012)), wipfel = einfach ? fein : mx_noise_float(o.mul(vec3(0.16, 0.05, 0.16)))
    const wand = texture(foto, vec2(o.x.add(o.z.mul(0.7)).mul(1 / 170), o.y.mul(1 / 120))).rgb.mul(texture(foto, vec2(o.x.sub(o.z).mul(1 / 46), o.y.mul(1 / 38))).rgb.mul(1.6).add(0.45)).mul(ton)
    let s = f(L.matte).mul(float(0.85).add(fein.mul(0.5)).add(grob.mul(0.3)))
    s = mix(s, wand, smoothstep(0.25, 0.7, b.y.add(fein.mul(0.35)).add(grob.mul(0.2))))
    s = mix(s, f(L.wald).mul(float(0.85).add(wipfel.mul(0.9)).add(fein.mul(0.3))).max(0.004), smoothstep(0.3, 0.62, b.x.add(fein.mul(0.4)).add(wipfel.mul(0.15))))
    const rinnen = einfach ? fein : mx_noise_float(o.mul(vec3(0.021, 0.0045, 0.021))) // steile Rinnen: dunkle Streifen in Fallrichtung
    s = s.mul(smoothstep(-0.45, 0.3, rinnen).mul(0.5).add(0.6))
    s = mix(s, vec3(0.74, 0.79, 0.88), smoothstep(0.38, 0.56, b.z.add(fein.mul(0.45)).add(grob.mul(0.25)).add(rinnen.mul(0.22))))
    const dunst = b.w.mul(0.62) // klare Luft: der Fels bleibt bis zum Gipfel lesbar
    m.colorNode = vec4(s.mul(float(1).sub(dunst)), 1)
    m.emissiveNode = f(luft ?? L.luft).mul(dunst).mul(0.62) // Luft leuchtet selbst: hellt auch die Schattenseiten auf
    return m
  }
  const material = (style, stufe) => {
    if (style === 'realistic') try { return echt(stufe === 'low') } catch (e) { console.warn('Berge ohne Fels-Foto', e) }
    const o = { color: TON[style] ?? 0xffffff, vertexColors: true, fog: false }
    return styleBase(style) === 'realistic' ? new THREE.MeshStandardMaterial({ ...o, roughness: 1, metalness: 0 }) : new THREE.MeshLambertMaterial(o) // nie flatShading: die Kugel-Lage hätte falsche Flächen-Normalen
  }
  const m = new THREE.Mesh(geo, material('retro'))
  m.name = 'bergpanorama'; m.frustumCulled = false; m.raycast = () => { }; root.add(m)
  return {
    mesh: m,
    apply(style, stufe) { m.material.dispose(); m.material = material(style, stufe) },
    folge(kamera, ende) { m.position.copy(kamera.position); m.scale.setScalar(Number.isFinite(ende) ? ende : 550) },
  }
}
