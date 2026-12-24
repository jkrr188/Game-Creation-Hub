// Fahrer-Ausrüstung und Motorrad-Oberflächen: Handschuhe mit echten Fingern, Ärmel mit Falten, Stoff- und Lackmaterial mit Dreck.
import * as THREE from 'three/webgpu'
import { attribute, cross, dFdx, dFdy, dot, float, fwidth, materialColor, max, min, mix, mx_noise_float, normalView, positionGeometry, positionView, saturate, smoothstep, uniform, vec3, vec4 } from 'three/tsl'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { handStarr } from '../foot/haende.js'
import { styleBase } from '../styles.js'
import { shell } from './gear.js'

const ERDE = [0.17, 0.105, 0.065] // trockener Streckendreck (linear)
// Wie eingesaut Motorräder und Fahrer sind: −0,3 = frisch gewaschen, 0 = normal, +0,25 = nach drei Runden. Die Laufzeit zieht den Wert im Rennen hoch.
export const schmutz = uniform(0)

// Stoff und Leder (nur Stile mit echter Basis): Gewebe-Relief, Staub in Flecken. Hängt als matOpts.nodes an der Rolle 'crate'.
function stoffNodes(m, style, base) {
  if (base !== 'realistic') return
  const p = positionGeometry, fein = mx_noise_float(p.mul(210)), fleck = mx_noise_float(p.mul(24)).add(mx_noise_float(p.mul(95)).mul(0.45))
  const c = (m.colorNode || materialColor).rgb.mul(float(0.95).add(fein.mul(0.14)))
  // three multipliziert die Eckenfarbe danach noch dazu, darum hier durch sie geteilt
  m.colorNode = vec4(mix(c, vec3(...ERDE).div(attribute('color', 'vec3').max(0.02)), smoothstep(0.12, 0.75, fleck.add(schmutz)).mul(schmutz.mul(0.6).add(0.38))), 1)
  const faden = p.x.add(p.y).add(p.z).mul(1500), quer = p.y.sub(p.z).add(p.x).mul(1500)
  const sicht = float(1).sub(smoothstep(0.7, 1.7, max(fwidth(faden), fwidth(quer)))), nah = float(1).sub(smoothstep(0.9, 2, positionView.length()))
  const H = faden.sin().mul(quer.sin()).mul(sicht).mul(0.0001).add(fein.mul(0.00016)).mul(nah)
  const sx = dFdx(positionView), sy = dFdy(positionView), r1 = cross(sy, normalView), r2 = cross(normalView, sx), det = dot(sx, r1)
  m.normalNode = normalView.mul(det.abs()).sub(r1.mul(dFdx(H)).add(r2.mul(dFdy(H))).mul(det.sign())).normalize()
}
export function stoffMesh(geo) {
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, vertexColors: true, nodes: stoffNodes }; return m
}

// Handschuh um den Griff. Ursprung = Griffmitte, x = Stange, y = Handrücken, +z = Fingerseite; s = 1 linke Hand, −1 rechte.
const LEDER = 0x2b2724, SCHWARZ = 0x1c1e22, GUMMI = 0x2c2f35
export function handschuh(s, team) {
  const TEIL = { platte: GUMMI, tape: team.main, band: team.main, ruecken: SCHWARZ }
  const g = handStarr('lenker', ({ haut, gelenk, oben, teil }) => {
    if (!haut) return teil === 'platte' && gelenk % 5 === 0 ? team.accent : TEIL[teil] ?? SCHWARZ // Knöchelschutz in der Zweitfarbe
    if (oben < -0.15) return LEDER
    return gelenk === 0 || (gelenk >= 5 && gelenk % 5 === 0) ? team.main : SCHWARZ
  })
  const P = g.attributes.position, N = g.attributes.normal
  for (let i = 0; i < P.count; i++) { // Stulpe kürzer und schmaler: verschwindet im Ärmel, auch wenn das Handgelenk abknickt
    const z = P.getZ(i); if (z > 0.018) { const k = 1 - Math.min(0.12, (z - 0.018) * 5); P.setXYZ(i, P.getX(i) * k, P.getY(i) * k, 0.018 + (z - 0.018) * 0.42) }
  }
  g.translate(0, 0.03, 0.085).rotateY(Math.PI)
  if (s < 0) {
    for (let i = 0; i < P.count; i++) { P.setX(i, -P.getX(i)); N.setX(i, -N.getX(i)) }
    const I = g.index.array; for (let i = 0; i < I.length; i += 3) { const t = I[i + 1]; I[i + 1] = I[i + 2]; I[i + 2] = t }
  }
  return stoffMesh(g)
}

// Ärmel eines Trikots: Achse +y (0 = Schulter bzw. Ellbogen). fein = Helmsicht (viele Ecken), sonst grob für Gegner.
const OBEN = [[0, 0.06], [0.062, 0.074], [0.147, 0.07], [0.22, 0.063], [0.3, 0.058]]
const UNTEN = [[0, 0.057], [0.07, 0.063], [0.16, 0.057], [0.23, 0.051], [0.262, 0.0475], [0.276, 0.046], [0.2765, 0.042], [0.27, 0.031]]
export function aermel(unten, team, s, fein) {
  const prof = unten ? UNTEN : OBEN, kern = unten ? 0.276 : 0.3, NU = fein ? 40 : 18, NV = fein ? 72 : 22, rows = []
  const radius = y => { for (let i = 1; i < prof.length; i++) if (y <= prof[i][0]) { const [a, ra] = prof[i - 1], [b, rb] = prof[i], k = (y - a) / (b - a); return ra + (rb - ra) * k * k * (3 - 2 * k) } return prof.at(-1)[1] }
  for (let j = 0; j <= NV; j++) { const y = j / NV * kern; rows.push([y, radius(y), radius(y) * 0.95]) }
  if (unten) for (const [y, r] of UNTEN.slice(-2)) rows.push([y, r, r * 0.95]) // Saum nach innen umgeschlagen
  const g = shell(rows, NU), P = g.attributes.position, col = new Float32Array(P.count * 3), c = new THREE.Color(), w = new THREE.Color()
  let q = (unten ? 71 : 137) + (s > 0 ? 11 : 0); for (let i = 0; i < 6; i++) q = q * 16807 % 2147483647
  const rnd = () => (q = q * 16807 % 2147483647) / 2147483647
  // Falten: am Ellbogen dicht und tief, am Unterarm lang und flach
  const F = Array.from({ length: 26 }, (_, i) => { const knick = i < 13, y = knick ? (unten ? rnd() * 0.09 : 0.21 + rnd() * 0.09) : 0.03 + rnd() * 0.2; return { y, br: 0.006 + rnd() * 0.007, h: (knick ? 0.0052 : 0.003) * (0.6 + rnd() * 0.7), a: rnd() * 6.283, weit: 0.8 + rnd() * 1.3, neig: (rnd() - 0.5) * 0.06 } })
  for (let j = 0; j < rows.length; j++) for (let u = 0; u <= NU; u++) {
    const i = j * (NU + 1) + u, a = (u % NU) / NU * Math.PI * 2, y = rows[j][0], saum = j > NV
    let h = 0
    if (!saum) for (const f of F) {
      let d = Math.abs(a - f.a); d = Math.min(d, Math.PI * 2 - d); if (d > f.weit) continue
      const t = (y - f.y - Math.sin(a - f.a) * f.neig) / f.br; if (Math.abs(t) < 2.6) h += f.h * Math.exp(-t * t) * (1 - (d / f.weit) ** 2)
    }
    const bund = unten && y > 0.246 && !saum
    if (bund) h = Math.max(0, Math.sin((y - 0.246) * 620)) * 0.0011 // gerippter Bund
    h = Math.min(0.009, h) * Math.min(1, y / 0.02)
    const r = rows[j][1]; P.setX(i, P.getX(i) * (1 + h / r)); P.setZ(i, P.getZ(i) * (1 + h / r))
    // Trikot: Grundfarbe, ein dunkler Keil und ein schmaler Streifen in der Zweitfarbe
    const keil = y - (unten ? 0.15 : 0.1) - Math.cos(a) * 0.03
    c.setHex(saum || bund ? SCHWARZ : unten ? (keil > 0 ? 0x22262e : keil > -0.014 ? team.accent : team.main) : Math.abs(keil) < 0.008 ? team.accent : team.main)
    c.multiplyScalar(saum ? 0.35 : bund ? 0.8 + h * 200 : 0.7 + Math.min(0.42, h * 75)).toArray(col, i * 3)
  }
  g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.computeVertexNormals()
  const N = g.attributes.normal, n = new THREE.Vector3(), o = new THREE.Vector3()
  for (let j = 0; j < rows.length; j++) { const i = j * (NU + 1), k = i + NU; n.fromBufferAttribute(N, i).add(o.fromBufferAttribute(N, k)).normalize(); N.setXYZ(i, n.x, n.y, n.z); N.setXYZ(k, n.x, n.y, n.z) }
  if (unten) return stoffMesh(g)
  // Ellbogen: füllt die Fuge zwischen Ober- und Unterarm
  const e = new THREE.SphereGeometry(0.0585, fein ? 20 : 12, fein ? 14 : 8).translate(0, 0.3, 0), ec = new Float32Array(e.attributes.position.count * 3)
  w.setHex(team.main).multiplyScalar(0.78); for (let i = 0; i < ec.length; i += 3) w.toArray(ec, i)
  e.setAttribute('color', new THREE.BufferAttribute(ec, 3))
  return stoffMesh(mergeGeometries([g, e], false))
}

// ---------- Oberfläche eigener Motorrad-Modelle ----------
// Die Farbe entscheidet das Material: bunt und weiß = lackierter Kunststoff, grau = Metall, schwarz = Gummi. Dazu Dreck von unten,
// am meisten an den Rädern. Nur Stile mit echter Basis, sonst bleibt das Material der Datei. Vor steerPivot() aufrufen.
export function echtesMotorrad(obj) {
  obj.updateMatrixWorld(true)
  const v = new THREE.Vector3()
  obj.traverse(o => {
    if (!o.isMesh || Array.isArray(o.material) || !o.geometry?.attributes.position) return
    let rad = false; for (let q = o; q && q !== obj; q = q.parent) if (/^(front|rear)_wheel/.test(q.name)) rad = true
    const P = o.geometry.attributes.position, a = new Float32Array(P.count * 4)
    for (let i = 0; i < P.count; i++) { v.fromBufferAttribute(P, i).applyMatrix4(o.matrixWorld); a.set([v.x, v.y, v.z, rad ? 0.62 : 0.72 * (1 - THREE.MathUtils.smoothstep(v.y, 0.3, 1))], i * 4) }
    o.geometry.setAttribute('mxort', new THREE.BufferAttribute(a, 4))
    const alt = o.material; let neu = null
    o.userData.role = 'player'
    o.userData.restyle = style => styleBase(style) === 'realistic' && style !== 'neon' && style !== 'regen' ? (neu ||= lack(alt)) : alt
  })
}
function lack(alt) {
  const m = new THREE.MeshPhysicalNodeMaterial({ color: alt.color, map: alt.map, side: alt.side, transparent: alt.transparent, opacity: alt.opacity, vertexColors: alt.vertexColors && !alt.userData.eckfarben })
  m.envMapIntensity = 1.1
  // eckfarben (zerlegen.js): ein Mesh mit allen Farben in den Ecken – hier einrechnen, damit Lack, Metall und Gummi erkannt werden
  const c = alt.userData.eckfarben ? materialColor.rgb.mul(attribute('color', 'vec3')) : materialColor.rgb, hell = max(max(c.r, c.g), c.b), tief = min(min(c.r, c.g), c.b), satt = hell.sub(tief).div(hell.max(0.02))
  const bunt = smoothstep(0.35, 0.6, satt).mul(smoothstep(0.02, 0.06, hell)), grau = float(1).sub(bunt)
  const metall = grau.mul(smoothstep(0.08, 0.2, hell)).mul(float(1).sub(smoothstep(0.62, 0.8, hell))), gummi = grau.mul(float(1).sub(smoothstep(0.04, 0.09, hell)))
  const d = attribute('mxort', 'vec4'), p = d.xyz, grob = mx_noise_float(p.mul(9)), mittel = mx_noise_float(p.mul(38)), fein = mx_noise_float(p.mul(170))
  const dreck = smoothstep(0, 0.42, d.w.mul(1.1).sub(0.55).add(schmutz).add(grob.mul(0.5)).add(mittel.mul(0.4)).add(fein.mul(0.15)))
  const kratzer = smoothstep(0.38, 0.6, mx_noise_float(p.mul(vec3(26, 190, 34)))).mul(float(1).sub(gummi))
  const erde = vec3(...ERDE).mul(float(0.9).add(mittel.mul(0.35)))
  // Tiefe: zwischen Rahmen, Motor und Kühler (nah an der Mittelebene, unter Tank und Sitz) kommt wenig Licht hin
  const innen = float(1).sub(smoothstep(0.02, 0.15, p.x.abs())).mul(smoothstep(0.28, 0.4, p.y)).mul(float(1).sub(smoothstep(0.74, 0.86, p.y))).mul(float(1).sub(smoothstep(0.32, 0.48, p.z.abs())))
  const tiefe = float(1).sub(innen.mul(0.55)), sauber = float(1).sub(dreck), kunststoff = max(bunt, smoothstep(0.62, 0.8, hell).mul(grau))
  m.colorNode = vec4(mix(c.add(kratzer.mul(0.06)), erde, dreck.mul(0.85)).mul(tiefe), 1)
  m.metalnessNode = metall.mul(0.9).mul(sauber)
  m.roughnessNode = mix(saturate(float(0.3).add(gummi.mul(0.55)).add(metall.mul(0.04)).add(fein.mul(0.06)).add(kratzer.mul(0.2))), float(0.95), dreck)
  m.clearcoatNode = kunststoff.mul(0.9).mul(sauber); m.clearcoatRoughnessNode = float(0.1).add(kratzer.mul(0.3))
  return m
}
