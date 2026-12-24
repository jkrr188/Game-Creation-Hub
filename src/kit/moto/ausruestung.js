// Fahrer-Ausrüstung und Motorrad-Oberflächen: Handschuhe mit echten Fingern, Ärmel mit Falten, Stoff- und Lackmaterial mit Dreck.
import * as THREE from 'three/webgpu'
import { attribute, cross, dFdx, dFdy, dot, float, fwidth, materialColor, max, min, mix, mx_noise_float, normalView, positionGeometry, positionView, saturate, smoothstep, uniform, vec3, vec4 } from 'three/tsl'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { handStarr } from '../foot/haende.js'
import { styleBase, wenigDetail } from '../styles.js'
import { shell } from './gear.js'

const ERDE = [0.17, 0.105, 0.065] // trockener Streckendreck (linear)
// Wie eingesaut Motorräder und Fahrer sind: −0,3 = frisch gewaschen, −0,08 = leicht eingesaut (im Ziel), +0,25 = Schlammschlacht. Die Laufzeit (moto.js) zieht den Wert im Rennen hoch.
export const schmutz = uniform(0)

// Stoff und Leder (nur Stile mit echter Basis): Gewebe-Relief, Staub in Flecken. Hängt als matOpts.nodes an der Rolle 'crate'.
const stoffNodes = bild => (m, style, base) => {
  if (bild && base === 'lowpoly') { m.colorNode = null; m.map = bild } // Druck bleibt lesbar statt Mittelwert-Farbe
  if (base !== 'realistic') return
  const p = positionGeometry, fein = mx_noise_float(p.mul(210)), fleck = mx_noise_float(p.mul(24)).add(mx_noise_float(p.mul(95)).mul(0.45))
  const c = (m.colorNode || materialColor).rgb.mul(float(0.95).add(fein.mul(0.2)).add(fleck.mul(0.06)))
  // Dreck: Staubflecken und scharf begrenzte Spritzer. three multipliziert die Eckenfarbe danach noch dazu, darum hier durch sie geteilt
  const ecke = attribute('color', 'vec3').max(0.02), staub = smoothstep(-0.35, 1, fleck.mul(0.45).add(fein.mul(0.4)).add(schmutz)).mul(schmutz.mul(0.5).add(0.32)) // feiner Schleier: große weiche Flecken sähen aus wie Tarnmuster
  const spritz = wenigDetail() ? float(0) : smoothstep(0.44, 0.54, mx_noise_float(p.mul(105)).add(schmutz.mul(0.6)).add(0.06)).mul(0.85), dreck = max(staub, spritz)
  m.colorNode = vec4(mix(c, vec3(...ERDE).div(ecke), dreck), 1)
  if (m.sheen !== undefined) { m.sheenNode = c.mul(ecke).mul(0.4).add(0.015).mul(float(1).sub(dreck)); m.sheenRoughnessNode = float(0.5) } // weicher Stoff-Schimmer am Rand
  const faden = p.x.add(p.y).add(p.z).mul(1500), quer = p.y.sub(p.z).add(p.x).mul(1500)
  const sicht = float(1).sub(smoothstep(0.7, 1.7, max(fwidth(faden), fwidth(quer)))), nah = float(1).sub(smoothstep(0.9, 2, positionView.length()))
  const H = faden.sin().mul(quer.sin()).mul(sicht).mul(0.00012).add(fein.mul(0.0002)).add(spritz.mul(0.0005)).mul(nah)
  const sx = dFdx(positionView), sy = dFdy(positionView), r1 = cross(sy, normalView), r2 = cross(normalView, sx), det = dot(sx, r1)
  m.normalNode = normalView.mul(det.abs()).sub(r1.mul(dFdx(H)).add(r2.mul(dFdy(H))).mul(det.sign())).normalize()
}
export function stoffMesh(geo, bild = null) {
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, vertexColors: true, nodes: stoffNodes(bild), ...(bild ? { map: bild } : {}) }; return m
}

// Handschuh um den Griff. Ursprung = Griffmitte, x = Stange, y = Handrücken, +z = Fingerseite; s = 1 linke Hand, −1 rechte.
const LEDER = 0x2b2724, SCHWARZ = 0x1c1e22, GUMMI = 0x2c2f35, WEISS = 0xdcddd8
export function handschuh(s, team) {
  const TEIL = { platte: GUMMI, tape: WEISS, band: SCHWARZ, ruecken: SCHWARZ }
  const g = handStarr('lenker', ({ haut, gelenk, oben, teil }) => {
    if (!haut) return teil === 'platte' && gelenk % 5 === 0 ? WEISS : TEIL[teil] ?? SCHWARZ // Knöchelschutz aus weißem Gummi, Fingerpolster dunkel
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
const UNTEN = [[0, 0.056], [0.06, 0.06], [0.15, 0.052], [0.22, 0.0455], [0.262, 0.043], [0.276, 0.042], [0.2765, 0.038], [0.27, 0.03]] // zum Handgelenk hin deutlich schmaler
// Druck der Ärmel, ein Bild je Fahrer: oben Oberarm (Ellbogen = Bildkante oben), unten Unterarm (Handgelenk oben); links der linke, rechts der rechte Arm.
// In jedem Viertel (512 × 512) läuft q einmal um den Arm: 0 = Unterseite, 128 außen, 256 oben, 384 innen – oben und innen sieht man in der Helmsicht.
export function aermelDruck(team, nummer, fein) {
  const c = document.createElement('canvas'), K = fein ? 2 : 0.5; c.width = c.height = 1024 * K
  const g = c.getContext('2d'); g.scale(K, K); g.textAlign = 'center'; g.textBaseline = 'middle'
  const hex = (f, k = 1) => '#' + new THREE.Color(f).multiplyScalar(k).getHexString()
  const M = hex(team.main), A = hex(team.accent), D = hex(team.main, 0.3), W = '#f1f2ef', N = '#17191d'
  for (const s of [1, -1]) for (const unten of [false, true]) {
    const X = q => s > 0 ? q : 512 - q
    g.save(); g.translate(s > 0 ? 0 : 512, unten ? 512 : 0); g.beginPath(); g.rect(0, 0, 512, 512); g.clip()
    const form = (farbe, pts) => { g.fillStyle = farbe; g.beginPath(); pts.forEach(([q, y], i) => g[i ? 'lineTo' : 'moveTo'](X(q), y)); g.closePath(); g.fill() }
    const text = (t, q, y, px, farbe, dreh) => { g.save(); g.translate(X(q), y); g.rotate(dreh); g.font = `italic 900 ${px}px sans-serif`; g.fillStyle = farbe; g.fillText(t, 0, 0, 212); g.restore() }
    const laengs = -s * Math.PI / 2 // Schrift läuft den Arm entlang und steht in der Helmsicht nicht auf dem Kopf
    const vl = g.createLinearGradient(0, 0, 0, 512)
    if (unten) { vl.addColorStop(0, hex(team.main, 0.5)); vl.addColorStop(0.5, M) } else vl.addColorStop(0, M)
    vl.addColorStop(1, M); g.fillStyle = vl; g.fillRect(0, 0, 512, 512)
    // Schräge Bahnen Ton in Ton
    g.globalAlpha = 0.3; for (let i = 0; i < 7; i++) form(i % 2 ? D : hex(team.main, 1.6), [[0, 90 + i * 84], [512, -110 + i * 84], [512, -88 + i * 84], [0, 124 + i * 84]]); g.globalAlpha = 1
    // Netzstoff an der Unterseite
    form(D, [[0, 0], [58, 0], [44, 512], [0, 512]]); form(D, [[512, 0], [454, 0], [468, 512], [512, 512]])
    if (fein) { g.fillStyle = 'rgba(255,255,255,.1)'; for (let y = 4; y < 512; y += 9) for (let q = 3; q < 52; q += 9) { g.fillRect(q, y, 3.5, 3.5); g.fillRect(508 - q, y, 3.5, 3.5) } }
    if (unten) {
      form(W, [[74, 512], [214, 512], [226, 300], [176, 78], [150, 78], [160, 290]]); form(N, [[96, 512], [188, 512], [202, 306], [168, 120], [176, 300]]); form(A, [[228, 512], [242, 512], [246, 296], [190, 78], [182, 78], [234, 298]])
      text('SPIELWERK', 316, 178, 39, W, laengs); text('FACTORY RACING', 350, 178, 17, A, laengs) // nah am Handgelenk: weiter hinten schneidet der Bildrand die Schrift ab
      g.fillStyle = N; g.fillRect(0, 0, 512, 56); g.fillStyle = 'rgba(255,255,255,.1)'; for (let q = 0; q < 512; q += 8) g.fillRect(q, 0, 3, 56) // Bündchen
      g.fillStyle = W; g.fillRect(0, 56, 512, 4)
    } else {
      form(W, [[58, 210], [256, 128], [454, 210], [454, 262], [256, 180], [58, 262]]); form(A, [[58, 276], [256, 194], [454, 276], [454, 288], [256, 206], [58, 288]])
      text(String(nummer), 128, 372, 104, W, Math.PI); text('MX', 350, 372, 58, W, Math.PI)
    }
    // Doppelnaht entlang der Netzbahn
    for (const q of [60, 452]) for (const [v, b, f, stich] of [[0, 2.4, 'rgba(0,0,0,.5)', []], [4, 1.3, 'rgba(255,255,255,.4)', [6, 3]]]) { g.strokeStyle = f; g.lineWidth = b; g.setLineDash(stich); g.beginPath(); g.moveTo(X(q + v), 0); g.lineTo(X((q < 256 ? 46 : 466) + v), 512); g.stroke() }
    g.setLineDash([]); g.restore()
  }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t
}
export function aermel(unten, bild, s, fein) {
  const prof = unten ? UNTEN : OBEN, kern = unten ? 0.276 : 0.3, NU = fein ? 64 : 24, NV = fein ? 96 : 32, rows = []
  const radius = y => { for (let i = 1; i < prof.length; i++) if (y <= prof[i][0]) { const [a, ra] = prof[i - 1], [b, rb] = prof[i], k = (y - a) / (b - a); return ra + (rb - ra) * k * k * (3 - 2 * k) } return prof.at(-1)[1] }
  for (let j = 0; j <= NV; j++) { const y = j / NV * kern; rows.push([y, radius(y), radius(y) * 0.95]) }
  if (unten) for (const [y, r] of UNTEN.slice(-2)) rows.push([y, r, r * 0.95]) // Saum nach innen umgeschlagen
  const g = shell(rows, NU), P = g.attributes.position, U = g.attributes.uv, col = new Float32Array(P.count * 3), c = new THREE.Color()
  let q = (unten ? 71 : 137) + (s > 0 ? 11 : 0); for (let i = 0; i < 6; i++) q = q * 16807 % 2147483647
  const rnd = () => (q = q * 16807 % 2147483647) / 2147483647
  // Falten: am Ellbogen dicht und tief, am Unterarm lang und flach
  const F = Array.from({ length: 26 }, (_, i) => { const knick = i < 13, y = knick ? (unten ? rnd() * 0.09 : 0.21 + rnd() * 0.09) : 0.03 + rnd() * 0.2; return { y, br: 0.006 + rnd() * 0.007, h: (knick ? 0.0068 : 0.004) * (0.6 + rnd() * 0.7), a: rnd() * 6.283, weit: 0.8 + rnd() * 1.3, neig: (rnd() - 0.5) * 0.06 } })
  for (let i = 0; i < 9; i++) F.push({ y: 0.03 + (i + rnd() * 0.7) * 0.022, br: 0.011 + rnd() * 0.008, h: 0.0042 + rnd() * 0.0035, a: rnd() * 6.283, weit: 1.1 + rnd() * 0.9, neig: (rnd() < 0.5 ? -1 : 1) * (0.02 + rnd() * 0.03) }) // breite Zugfalten schräg um den Arm: lockerer Stoff statt Rohr
  for (let j = 0; j < rows.length; j++) for (let u = 0; u <= NU; u++) {
    const i = j * (NU + 1) + u, a = (u % NU) / NU * Math.PI * 2, y = rows[j][0], saum = j > NV
    let h = 0
    if (!saum) for (const f of F) {
      let d = Math.abs(a - f.a); d = Math.min(d, Math.PI * 2 - d); if (d > f.weit) continue
      const t = (y - f.y - Math.sin(a - f.a) * f.neig) / f.br; if (Math.abs(t) < 2.6) h += f.h * Math.exp(-t * t) * (1 - (d / f.weit) ** 2)
    }
    const bund = unten && y > 0.246 && !saum
    if (bund) h = Math.max(0, Math.sin((y - 0.246) * 620)) * 0.0011 // gerippter Bund
    h = Math.min(0.0115, h) * Math.min(1, y / 0.02)
    const r = rows[j][1]; P.setX(i, P.getX(i) * (1 + h / r)); P.setZ(i, P.getZ(i) * (1 + h / r))
    // Die Farbe kommt aus dem Druck, in den Ecken stecken nur Falten-Täler und Verdeckung
    U.setXY(i, (s > 0 ? 0 : 0.5) + 0.002 + u / NU * 0.496, (unten ? 0.001 : 0.501) + 0.498 * Math.min(1, y / kern))
    c.setScalar(saum ? 0.35 : bund ? 0.8 + h * 200 : 0.66 + Math.min(0.5, h * 62)).toArray(col, i * 3)
  }
  g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.computeVertexNormals()
  const N = g.attributes.normal, n = new THREE.Vector3(), o = new THREE.Vector3()
  for (let j = 0; j < rows.length; j++) { const i = j * (NU + 1), k = i + NU; n.fromBufferAttribute(N, i).add(o.fromBufferAttribute(N, k)).normalize(); N.setXYZ(i, n.x, n.y, n.z); N.setXYZ(k, n.x, n.y, n.z) }
  if (unten) return stoffMesh(g, bild)
  // Ellbogen: füllt die Fuge zwischen Ober- und Unterarm, einfarbige Stelle im Druck
  const e = new THREE.SphereGeometry(0.0585, fein ? 20 : 12, fein ? 14 : 8).translate(0, 0.3, 0), EU = e.attributes.uv
  for (let i = 0; i < EU.count; i++) EU.setXY(i, s > 0 ? 0.25 : 0.75, 0.985)
  e.setAttribute('color', new THREE.BufferAttribute(new Float32Array(EU.count * 3).fill(0.78), 3))
  return stoffMesh(mergeGeometries([g, e], false), bild)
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
