// Bergpanorama rund um die Strecke (world.berge): ein echtes Gebirge aus Rauschen in 0,9–3,4 km Entfernung, auf eine Kugel
// knapp hinter der Dunstwand zusammengeschoben. Die Blickrichtung zu jedem Punkt bleibt, deshalb stimmen Umriss und Licht,
// und es passt trotzdem vor die Kamera-Ferne. Folgt der Kamera, kein Nebel, keine Schatten, ein Draw-Call.
import * as THREE from 'three/webgpu'
import { ImprovedNoise } from 'three/addons/math/ImprovedNoise.js'
import { styleBase } from '../styles.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
// Tönung je Stil (Realistisch: leicht bläulich durch die Luft)
const TON = { realistic: 0xf2f6ff, goldstunde: 0xffcfa6, neon: 0x2c3f63, regen: 0x2a3444, comic: 0xffffff, lowpoly: 0xe9f0ee, frost: 0xe4eefc, nebel: 0x59635f, endzeit: 0xb99c7c, retro: 0xb9a6d6, noir: 0x9a9a9a }

/** baueBerge(root, { hoehe, seed }) → { apply(style), folge(kamera, sichtgrenze) } */
export function baueBerge(root, { hoehe = 1, seed = 3 } = {}) {
  const NA = 440, NR = 38, R0 = 900, R1 = 3400, noise = new ImprovedNoise()
  // Grate: gefaltetes Rauschen in fünf Größen, große Formen bestimmen, wo feine Zacken stehen
  const grat = (x, z) => {
    let h = 0, amp = 0.62, f = 1 / 1500, vor = 1
    for (let o = 0; o < 5; o++) {
      let n = 1 - Math.abs(noise.noise(x * f + seed * 7.3 + o * 3.1, seed * 1.7 + o, z * f - seed * 2.9)) * 1.75
      n = clamp(n, 0, 1); n *= n * vor; h += n * amp; vor = clamp(n * 1.7, 0.15, 1); amp *= 0.42; f *= 2.05
    }
    return h
  }
  const P = [], I = [], D = []
  for (let i = 0; i < NR; i++) {
    const t = i / (NR - 1), r = R0 + (R1 - R0) * t ** 1.25
    for (let j = 0; j < NA; j++) {
      const a = j / NA * Math.PI * 2, x = Math.sin(a) * r, z = Math.cos(a) * r
      // Vorne Waldhügel, dahinter die hohen Ketten; ringsum verschieden hoch, damit einzelne Gipfel herausstehen
      const kette = 0.72 + 0.28 * Math.sin(a * 3 + seed) + 0.16 * Math.sin(a * 7 + 1.3)
      const y = -60 + (230 * smooth(R0, 1250, r) + 860 * smooth(1150, 2600, r) * kette) * grat(x, z) * hoehe
      P.push(x, y, z); D.push(t)
      if (i < NR - 1) { const q = i * NA + j, w = i * NA + (j + 1) % NA; I.push(q, q + NA, w, w, q + NA, w + NA) }
    }
  }
  const geo = new THREE.BufferGeometry()
  geo.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); geo.setIndex(I); geo.computeVertexNormals()
  // Farben: unten Bergwald, darüber Matten und Fels, oben Schnee, wo er liegen bleibt. In der Ferne blauer Dunst.
  const N = geo.attributes.normal, C = new Float32Array(P.length), c = new THREE.Color()
  const wald = new THREE.Color(0x2c4030), matte = new THREE.Color(0x64704a), fels = new THREE.Color(0x5e5f64), schnee = new THREE.Color(0xf4f8ff), luft = new THREE.Color(0x9db8d6)
  for (let q = 0; q < D.length; q++) {
    const x = P[q * 3], y = P[q * 3 + 1], z = P[q * 3 + 2], u = noise.noise(x * 0.006, 4.2, z * 0.006)
    c.copy(wald).lerp(matte, smooth(110, 250, y + u * 90)).lerp(fels, smooth(210, 400, y + u * 130))
    c.lerp(fels, smooth(0.78, 0.6, N.getY(q)) * 0.7)
    c.lerp(schnee, smooth(340, 500, y + u * 170) * smooth(0.5, 0.74, N.getY(q))) // steile Wände bleiben Fels
    c.lerp(luft, 0.08 + 0.2 * D[q])
    C.set([c.r, c.g, c.b], q * 3)
  }
  geo.setAttribute('color', new THREE.BufferAttribute(C, 3))
  // Auf die Kugel schieben: Richtung bleibt, Abstand 1,02–1,07 (Tiefen-Reihenfolge bleibt)
  for (let q = 0; q < D.length; q++) { const l = Math.hypot(P[q * 3], P[q * 3 + 1], P[q * 3 + 2]), k = (1.02 + 0.05 * D[q]) / l; geo.attributes.position.setXYZ(q, P[q * 3] * k, P[q * 3 + 1] * k, P[q * 3 + 2] * k) }
  const material = style => {
    const color = TON[style] ?? 0xffffff, o = { color, vertexColors: true, fog: false }
    return styleBase(style) === 'realistic' ? new THREE.MeshStandardMaterial({ ...o, roughness: 1, metalness: 0 }) : new THREE.MeshLambertMaterial(o) // nie flatShading: die Kugel-Lage hätte falsche Flächen-Normalen
  }
  const m = new THREE.Mesh(geo, material('realistic'))
  m.name = 'bergpanorama'; m.frustumCulled = false; m.raycast = () => { }; root.add(m)
  return {
    mesh: m,
    apply(style) { m.material.dispose(); m.material = material(style) },
    folge(kamera, ende) { m.position.copy(kamera.position); m.scale.setScalar(Number.isFinite(ende) ? ende : 550) },
  }
}
