// Werksbike: selbst modelliertes Motocross-Motorrad (spec.bike.werk). Gewölbte Verkleidung mit Dekor, Alu-Rahmen, Motor mit Deckeln,
// Titan-Auspuff, Kette, Speichenräder mit Stollen, Wellen-Bremsscheiben und eine Federung, die wirklich arbeitet. Der Tacho (nur km/h)
// sitzt in der Startnummer-Tafel. Flächen und Material kommen aus koerper.js, deshalb passen Fahrer und Motorrad im Bild zusammen.
// Motorrad-Raum: +z vorn, +y oben, +x links (Kette, Schalthebel), −x rechts (Auspuff, Kupplungsdeckel).
import * as THREE from 'three/webgpu'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { fest, flaeche, glatt, glocke, kasten, klemm, netz, S } from './koerper.js'

const TAU = Math.PI * 2, V = (x, y, z) => new THREE.Vector3(x, y, z), vec = p => V(...p)
/** Farben des Spielers: Kobaltblau, Weiß, Neongelb; Fahrer voll geschützt mit verspiegeltem Vollvisier */
export const WERKSTEAM = { main: 0x0d4a96, accent: 0xd2f000, pants: 0xdfe2e0, helmet: 0xf6f2de, visier: true, schutz: true }

// Oberflächen: [hart, Rauheit, Metall, Dreck]
const ALU = [1, 0.38, 0.9, 0.3], GUSS = [1, 0.55, 0.75, 0.42], CHROM = [1, 0.13, 1, 0.12], ELOX = [1, 0.3, 0.85, 0.2], KUNST = [1, 0.27, 0, 0.28], MATT = [1, 0.7, 0, 0.3], INNEN = [1, 0.55, 0, 0.36], GLATT = [1, 0.8, 0, 0.06], SITZ = [1, 0.8, 0, 0.24], REIFEN = [1, 0.92, 0, 0.62], RAD = [1, 0.32, 0.85, 0.45]
const F = { alu: 0xa2a8b0, guss: 0x666b72, magnesium: 0x2d3035, titan: 0xa99d8e, stahl: 0xc4c9cf, gold: 0xa8782a, schwarz: 0x17181b, weiss: 0xf0f1ee, gummi: 0x151516 }

// ---------- Bausteine ----------
const zug = (pts, r, farbe, m, n = 28, k = 10) => fest(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(vec)), n, r, k), farbe, m)
function stab(a, b, r, farbe, m, r2 = r, k = 14) {
  const A = vec(a), d = vec(b).sub(A), l = d.length(), g = new THREE.CylinderGeometry(r2, r, l, k)
  return fest(g.applyQuaternion(new THREE.Quaternion().setFromUnitVectors(V(0, 1, 0), d.normalize())).translate(...A.addScaledVector(d, l / 2).toArray()), farbe, m)
}
// Drehteil um die Querachse: Punkte [Radius, x] mit wachsendem x = Außenseite. weich = runde statt scharfe Kanten
function dreh(pts, farbe, m, pos, seg = 36, weich = false) {
  const p = weich ? pts : pts.flatMap((q, i) => i && i < pts.length - 1 ? [q, q] : [q])
  return fest(new THREE.LatheGeometry(p.map(([r, x]) => new THREE.Vector2(r, x)), seg).rotateZ(-Math.PI / 2), farbe, m, pos)
}
const deckel = (x0, x1, r, y, z, farbe, m, seg) => dreh([[0, x0], [r - 0.006, x0], [r, x0 + 0.005], [r, x1 - 0.005], [r - 0.006, x1], [0, x1]], farbe, m, [0, y, z], seg)
// Flache Scheibe quer zur Fahrtrichtung: aussen/innen = Radius je Winkel, loch = [Anzahl, Lochkreis, Lochradius, Versatz]
function scheibe(aussen, innen, dicke, n, farbe, m, pos, loecher = []) {
  const kreis = (f, k = n) => Array.from({ length: k }, (_, i) => { const a = i / k * TAU, r = f(a, i); return new THREE.Vector2(Math.cos(a) * r, Math.sin(a) * r) })
  const s = new THREE.Shape(kreis(aussen)); s.holes.push(new THREE.Path(kreis(innen, 48).reverse()))
  for (const [zahl, R, r, vers] of loecher) for (let i = 0; i < zahl; i++) { const a = (i + vers) / zahl * TAU; s.holes.push(new THREE.Path(Array.from({ length: 7 }, (_, k) => new THREE.Vector2(Math.cos(a) * R + Math.cos(-k / 7 * TAU) * r, Math.sin(a) * R + Math.sin(-k / 7 * TAU) * r)))) }
  return fest(new THREE.ExtrudeGeometry(s, { depth: dicke, bevelEnabled: false, curveSegments: 1 }).translate(0, 0, -dicke / 2).rotateY(Math.PI / 2), farbe, m, pos)
}
// Körper entlang einer Linie: masse = halbe [Breite, Höhe] je Punkt, e = Kantigkeit (1 rund, 0,5 kastig), Enden mit Fase geschlossen
function koerper(pts, masse, farbe, m, { seite = [1, 0, 0], e = 0.7, NU = 20, NV = 24, off, mal } = {}) {
  const K = new THREE.CatmullRomCurve3(pts.map(vec)), Q = vec(seite), c = V(), T = V(), q = V(), up = V()
  return flaeche(NU, NV, (u, v, o) => {
    const j = Math.round(v * NV), t = klemm((j - 2) / (NV - 4)), rand = Math.min(j, NV - j), k = rand === 0 ? 0 : rand === 1 ? 0.88 : 1, a = u * TAU
    const w = t * (masse.length - 1), i = Math.min(masse.length - 2, Math.floor(w)), f = w - i, A = masse[i], B = masse[i + 1]
    K.getPoint(t, c); K.getTangent(t, T); q.copy(Q).addScaledVector(T, -T.dot(Q)).normalize(); up.crossVectors(T, q)
    const h = off ? off(a, t) : 0, x = S(Math.cos(a), e), y = S(Math.sin(a), e)
    o.p.copy(c).addScaledVector(q, x * (A[0] + (B[0] - A[0]) * f + h) * k).addScaledVector(up, y * (A[1] + (B[1] - A[1]) * f + h) * k)
    o.c.setHex(farbe); o.m = m; mal?.(o, a, t)
  })
}
// Verkleidungsteil zwischen Ober- und Unterkante: gewölbt, mit echter Dicke und runden Rändern. aus = Richtung nach außen
function panel(oben, unten, aus, { dick = 0.005, bauch = 0.012, linie, NU = 28, NV = 32, mal } = {}) {
  const A = new THREE.CatmullRomCurve3(oben.map(vec)), B = new THREE.CatmullRomCurve3(unten.map(vec)), R = vec(aus), a = V(), b = V(), c = V(), d = V(), n = V()
  const mitte = (v, out) => out.copy(A.getPoint(v, c)).add(B.getPoint(v, d))
  return flaeche(NU, NV, (u, v, o) => {
    const w = u * TAU, t = Math.cos(w), ende = Math.sqrt(Math.max(0, 1 - Math.abs(2 * v - 1) ** 10))
    mitte(Math.min(1, v + 0.02), a).sub(mitte(Math.max(0, v - 0.02), b)); A.getPoint(v, c); B.getPoint(v, d)
    n.crossVectors(c.clone().sub(d), a).normalize(); if (n.dot(R) < 0) n.negate()
    o.p.copy(d).lerp(c, (t + 1) / 2).addScaledVector(n, (bauch * (1 - t * t) + (linie ? linie(t, v) : 0)) * ende + dick * S(Math.sin(w), 0.45) * ende)
    o.m = KUNST; mal?.(o, t, v, Math.sin(w) < 0)
  })
}
// Kotflügel und Schutzbleche: Weg [y, z, halbe Breite, Kante nach unten], immer von hinten nach vorn
function blech(weg, dick, mal, { rippe = 0.006, NU = 32, NV = 36 } = {}) {
  const K = new THREE.CatmullRomCurve3(weg.map(([y, z, w]) => V(w, y, z))), c = V(), T = V()
  return flaeche(NU, NV, (u, v, o) => {
    const b = u * TAU, t = S(Math.cos(b), 0.8), i = Math.min(weg.length - 2, Math.floor(v * (weg.length - 1))), f = v * (weg.length - 1) - i
    K.getPoint(v, c); K.getTangent(v, T); const l = Math.hypot(T.y, T.z) || 1
    const h = dick * S(Math.sin(b), 0.5) * Math.sqrt(Math.max(0, 1 - Math.abs(2 * v - 1) ** 12)) - (weg[i][3] + (weg[i + 1][3] - weg[i][3]) * f) * t * t + rippe * glocke(t / 0.22) * glatt(0, 0.2, v) * glatt(1, 0.8, v)
    o.p.set(c.x * t, c.y + T.z / l * h, c.z - T.y / l * h); o.m = KUNST; mal(o, t, v, Math.sin(b) < 0)
  })
}
// Mehr Dreck nach unten, wenig Licht zwischen Rahmen und Motor
function fertig(teile, bild, tief = false) {
  for (const g of teile) {
    const P = g.attributes.position, M = g.attributes.fahrer, C = g.attributes.color
    for (let i = 0; i < P.count; i++) {
      const x = Math.abs(P.getX(i)), y = P.getY(i), z = P.getZ(i)
      M.setW(i, Math.min(0.85, M.getW(i) + 0.3 * glatt(0.85, 0.3, y)))
      if (tief) { const k = 1 - 0.55 * glatt(0.13, 0.03, x) * glatt(0.3, 0.42, y) * glatt(0.94, 0.82, y) * glatt(0.42, 0.28, Math.abs(z)); C.setXYZ(i, C.getX(i) * k, C.getY(i) * k, C.getZ(i) * k) }
    }
  }
  return netz(teile, bild)
}

// ---------- Dekor: ein Bild je Motorrad, in Metern gezeichnet ----------
// Oben die linke, unten die rechte Seite (z −1,2 … 0,8 · y 0,25 … 1,25). Die Startnummer-Tafel liegt links unten in einer freien Ecke.
const seitenBild = (o, s) => { o.uv = [(s > 0 ? 0.8 - o.p.z : o.p.z + 1.2) / 2, 1 - ((s > 0 ? 0 : 1) + 1.25 - o.p.y) / 2] }
// Freie Stellen im Bild: Sitzbezug (Streifen ganz oben, x = Länge), Tankschultern (rechts neben der Tafel), Lenkerpolster (unten links)
const sitzBild = (o, a, t) => { o.uv = [(0.02 + 1.96 * t) / 2, 1 - (0.01 + 0.17 * (1 + Math.cos(a)) / 2) / 2] }
const schulterBild = (o, s, t, v) => { o.uv = [(1.28 + 0.66 * (s > 0 ? v : 1 - v)) / 2, 1 - ((s > 0 ? 0.62 : 0.8) + 0.15 * (1 - t) / 2) / 2] }
// Polster: Druck aus Sicht des Fahrers aufgelegt, die abgewandte Seite bleibt einfarbig
function polsterBild(g, y0, z0, b) {
  const P = g.attributes.position, N = g.attributes.normal, U = g.attributes.uv
  for (let i = 0; i < P.count; i++) {
    const hin = N.getY(i) * 0.55 - N.getZ(i) * 0.834 > -0.05, c = (P.getY(i) - y0) * 0.834 + (P.getZ(i) - z0) * 0.55
    U.setXY(i, (0.06 + 0.46 * klemm(0.5 - P.getX(i) / b)) / 2, 1 - (hin ? 1.32 + 0.15 * klemm(0.5 - c / 0.064) : 1.312) / 2)
  }
  return g
}
const tafelBild = o => { o.uv = [(0.9 + 0.3 * klemm(o.p.x / 0.22 + 0.5)) / 2, 1 - (0.68 + 0.3 * klemm((1.255 - o.p.y) / 0.31)) / 2] }
function dekor(team, nummer, fein) {
  const c = document.createElement('canvas'); c.width = c.height = fein ? 2048 : 1024
  const g = c.getContext('2d'), k = c.width / 2, hex = (f, h = 1) => '#' + new THREE.Color(f).multiplyScalar(h).getHexString()
  const M = hex(team.main), A = hex(team.accent), D = hex(team.main, 0.22), W = '#f2f3f0', N = '#141518'
  g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineJoin = 'round'
  const schrift = (t, x, y, h, farbe, rand, dreh = 0) => { g.save(); g.translate(x * k, y * k); g.rotate(dreh); g.font = `italic 900 ${h * k}px sans-serif`; if (rand) { g.strokeStyle = rand; g.lineWidth = h * k * 0.16; g.strokeText(t, 0, 0) } g.fillStyle = farbe; g.fillText(t, 0, 0); g.restore() }
  for (const s of [1, -1]) {
    const X = z => s > 0 ? 0.8 - z : z + 1.2, Y = y => (s > 0 ? 0 : 1) + 1.25 - y
    const form = (farbe, pts) => { g.fillStyle = farbe; g.beginPath(); pts.forEach(([z, y], i) => g[i ? 'lineTo' : 'moveTo'](X(z) * k, Y(y) * k)); g.closePath(); g.fill() }
    const text = (t, z, y, h, farbe, rand, steigt = 0) => schrift(t, X(z), Y(y), h, farbe, rand, steigt * s)
    g.save(); g.beginPath(); g.rect(0, s > 0 ? 0 : k, 2 * k, k); g.clip()
    g.fillStyle = M; g.fillRect(0, 0, 2 * k, 2 * k)
    // Kühlerverkleidung: Kobalt oben, dunkler Keil unten, dazwischen ein weißer und ein neongelber Blitz
    form(D, [[0.5, 0.85], [0.22, 0.81], [-0.1, 0.905], [-0.1, 0.6], [0.5, 0.6]])
    g.fillStyle = M; for (let i = 0; i < 34; i++) for (let j = 0; j < 14; j++) { const r = 0.0062 * (1 - j / 14); g.beginPath(); g.arc(X(0.49 - i * 0.0175 - (j % 2) * 0.00875) * k, Y(0.835 - j * 0.0155) * k, r * k, 0, 7); g.fill() } // Punkte laufen nach unten aus
    form(W, [[0.5, 0.876], [0.22, 0.838], [-0.1, 0.93], [-0.1, 0.904], [0.22, 0.808], [0.5, 0.85]])
    form(A, [[0.5, 0.842], [0.22, 0.798], [-0.1, 0.896], [-0.1, 0.882], [0.22, 0.778], [0.5, 0.826]])
    for (let i = 0; i < 5; i++) form(i ? M : W, [[0.42 - i * 0.03, 0.79 - i * 0.006], [0.405 - i * 0.03, 0.789 - i * 0.006], [0.33 - i * 0.03, 0.64], [0.345 - i * 0.03, 0.64]])
    text('SPIELWERK', 0.235, 0.922, 0.047, W, null, 0.13); text('MX1', 0.2, 0.735, 0.062, W, null, 0.1)
    // Seitenteil mit Startnummer
    form(W, [[-0.095, 1.05], [-0.095, 0.5], [-1.2, 0.5], [-1.2, 1.05]])
    form(A, [[-0.095, 0.752], [-0.28, 0.722], [-0.46, 0.765], [-0.64, 0.92], [-0.64, 0.5], [-0.095, 0.5]])
    form(M, [[-0.095, 0.742], [-0.28, 0.711], [-0.462, 0.752], [-0.64, 0.905], [-0.64, 0.5], [-0.095, 0.5]])
    text(String(nummer), -0.28, 0.812, 0.135, N); text('FACTORY RACING', -0.28, 0.694, 0.018, W)
    // Gabelschützer
    form(W, [[0.8, 0.78], [0.52, 0.78], [0.52, 0.25], [0.8, 0.25]]); form(A, [[0.8, 0.53], [0.52, 0.67], [0.52, 0.645], [0.8, 0.505]]); form(M, [[0.8, 0.505], [0.52, 0.645], [0.52, 0.6], [0.8, 0.46]])
    g.restore()
  }
  // Startnummer-Tafel vorn
  g.fillStyle = W; g.fillRect(0.88 * k, 0.66 * k, 0.34 * k, 0.33 * k); g.fillStyle = M; g.fillRect(0.88 * k, 0.945 * k, 0.34 * k, 0.045 * k); g.fillStyle = A; g.fillRect(0.88 * k, 0.936 * k, 0.34 * k, 0.009 * k)
  schrift(String(nummer), 1.05, 0.845, 0.17, N); schrift('SPIELWERK', 1.05, 0.725, 0.032, M)
  const feld = (farbe, x, y, w, h) => { g.fillStyle = farbe; g.fillRect(x * k, y * k, w * k, h * k) }
  // Sitzbezug: schwarze, griffige Mitte mit Noppen, Flanken in Teamfarbe, weißer Keder, Schriftzug zum Heck hin
  feld(N, 0, 0, 2, 0.195); if (fein) { g.fillStyle = '#2b2d32'; for (let i = 0; i < 180; i++) for (let j = 0; j < 9; j++) g.fillRect((0.01 + i * 0.011 + (j % 2) * 0.0055) * k, (0.05 + j * 0.0108) * k, 0.0042 * k, 0.0042 * k) }
  for (const s of [1, -1]) { feld(M, 0, s > 0 ? 0.149 : 0, 2, 0.046); feld(W, 0, s > 0 ? 0.145 : 0.041, 2, 0.004); for (const x of [0.5, 1.35]) schrift('SPIELWERK', x, s > 0 ? 0.171 : 0.02, 0.026, W, null, s > 0 ? 0 : Math.PI) }
  // Tankschultern: f = 0 vorn … 1 hinten, e = 0 Tankmitte … 1 Außenkante
  for (const s of [1, -1]) {
    const y0 = s > 0 ? 0.62 : 0.8, bahn = (farbe, pts) => { g.fillStyle = farbe; g.beginPath(); pts.forEach(([f, e], i) => g[i ? 'lineTo' : 'moveTo']((1.28 + 0.66 * (s > 0 ? f : 1 - f)) * k, (y0 + 0.15 * e) * k)); g.closePath(); g.fill() }
    feld(M, 1.26, y0 - 0.014, 0.7, 0.178)
    bahn(D, [[0.5, 0], [1, 0], [1, 0.42], [0.78, 0.2]]); bahn(W, [[0, 0.62], [0.45, 0.5], [1, 0.66], [1, 0.84], [0.45, 0.66], [0, 0.84]]); bahn(A, [[0, 0.9], [0.45, 0.72], [1, 0.9], [1, 0.96], [0.45, 0.78], [0, 0.96]])
    schrift('SPIELWERK', 1.28 + 0.66 * (s > 0 ? 0.32 : 0.68), y0 + 0.04, 0.036, W)
  }
  // Lenkerpolster
  feld(M, 0.03, 1.3, 0.52, 0.2); for (const [f, x] of [[W, 0.085], [A, 0.115], [W, 0.468], [A, 0.438]]) { g.fillStyle = f; g.beginPath(); g.moveTo((x + 0.03) * k, 1.31 * k); g.lineTo((x + 0.046) * k, 1.31 * k); g.lineTo((x - 0.014) * k, 1.48 * k); g.lineTo((x - 0.03) * k, 1.48 * k); g.fill() }
  schrift('SPIELWERK', 0.29, 1.395, 0.044, W)
  g.fillStyle = '#fff'; g.fillRect(1.875 * k, 1.875 * k, 0.125 * k, 0.125 * k) // weiße Ecke für Teile ohne Druck
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t
}

// ---------- Rad ----------
function rad(vorn, team, fein) {
  const R = vorn ? 0.35 : 0.34, B = vorn ? 0.041 : 0.056, H = vorn ? 0.062 : 0.078, r0 = R - 0.014, ri = R - H, w = vorn ? 0.025 : 0.034, seg = fein ? 72 : 36, g = new THREE.Group()
  const rund = [
    dreh([[ri, -0.72 * B], [ri + 0.3 * H, -B], [r0 - 0.32 * H, -0.97 * B], [r0 - 0.1 * H, -0.7 * B], [r0, -0.3 * B], [r0, 0.3 * B], [r0 - 0.1 * H, 0.7 * B], [r0 - 0.32 * H, 0.97 * B], [ri + 0.3 * H, B], [ri, 0.72 * B]], F.gummi, REIFEN, [0, 0, 0], seg, true),
    dreh([[ri + 0.006, -w], [ri + 0.006, w], [ri - 0.009, w], [ri - 0.013, w * 0.55], [ri - 0.018, 0], [ri - 0.013, -w * 0.55], [ri - 0.009, -w], [ri + 0.006, -w]], F.schwarz, RAD, [0, 0, 0], seg),
    // Nabe in Teamfarbe, Achse
    dreh([[0.012, -0.05], [0.044, -0.05], [0.044, -0.041], [0.025, -0.032], [0.021, 0], [0.025, 0.032], [0.044, 0.041], [0.044, 0.05], [0.012, 0.05]], team.main, ELOX, [0, 0, 0], fein ? 32 : 18),
    deckel(-0.074, 0.074, 0.011, 0, 0, F.stahl, CHROM, 14),
  ]
  // Reifenflanke: umlaufende Ringe wie in der Gussform, Ventil
  if (fein) {
    for (const s of [-1, 1]) for (const [k, x, d] of [[0.12, 0.84, 0.0014], [0.3, 1, 0.0011], [0.37, 0.995, 0.0008], [0.5, 0.985, 0.0014]]) rund.push(fest(new THREE.TorusGeometry(ri + k * H, d, 5, 96).rotateY(Math.PI / 2), F.gummi, REIFEN, [s * x * B, 0, 0]))
    rund.push(stab([0, ri - 0.014, 0], [0, ri - 0.048, 0], 0.0036, F.stahl, CHROM, 0.0036, 10), stab([0, ri - 0.044, 0], [0, ri - 0.058, 0], 0.0048, F.schwarz, MATT, 0.0044, 10))
  }
  // Bremsscheibe in Wellenform auf sechs Stegen
  const bs = vorn ? 1 : -1, br = vorn ? 0.132 : 0.12, bx = bs * 0.06
  rund.push(scheibe(a => br + 0.0035 * Math.cos(a * 12), a => br - 0.034 + 0.003 * Math.cos(a * 6), 0.0035, fein ? 96 : 48, F.stahl, CHROM, [bx, 0, 0], fein ? [[24, br - 0.01, 0.0036, 0], [24, br - 0.022, 0.0036, 0.5]] : []))
  for (let i = 0; i < 6; i++) { const a = i / 6 * TAU; rund.push(stab([bs * 0.049, Math.cos(a) * 0.036, Math.sin(a) * 0.036], [bx, Math.cos(a + 0.3) * (br - 0.03), Math.sin(a + 0.3) * (br - 0.03)], 0.005, F.schwarz, ELOX, 0.004, 6)) }
  if (!vorn) { // Kettenrad
    rund.push(scheibe((a, i) => 0.097 + (i % 4 < 2 ? 0.006 : 0), () => 0.078, 0.005, 192, team.accent, ELOX, [0.066, 0, 0]))
    for (let i = 0; i < 6; i++) { const a = i / 6 * TAU; rund.push(stab([0.05, Math.cos(a) * 0.036, Math.sin(a) * 0.036], [0.066, Math.cos(a) * 0.08, Math.sin(a) * 0.08], 0.007, team.accent, ELOX, 0.006, 6)) }
  }
  g.add(netz(rund))
  // Stollen in versetzten Reihen und gekreuzte Speichen: eigenes Mesh, fällt in der Ferne weg
  const kl = [], M = new THREE.Matrix4(), T = new THREE.Matrix4(), Z = new THREE.Matrix4()
  // Stollen: oben schmaler als am Fuß, beim eigenen Motorrad mit runden Kanten
  const klotz = (x, r, a, b, h, l, kipp) => { const roh = fein ? new RoundedBoxGeometry(b, h, l, 1, 0.0022) : new THREE.BoxGeometry(b, h, l), P = roh.attributes.position; for (let i = 0; i < P.count; i++) { const t = P.getY(i) / h + 0.5; P.setX(i, P.getX(i) * (1.1 - 0.2 * t)); P.setZ(i, P.getZ(i) * (1.14 - 0.28 * t)) }
    const q = fest(roh, F.gummi, REIFEN); kl.push(q.applyMatrix4(M.makeRotationX(a).multiply(T.makeTranslation(x, r, 0)).multiply(Z.makeRotationZ(kipp)))) }
  const n = vorn ? 40 : 34
  for (let i = 0; i < n; i++) {
    const a = i / n * TAU, h = 0.026
    if (i % 2) klotz(0, R - h / 2, a, B * 0.62, h, 0.023, 0); else for (const s of [-1, 1]) klotz(s * B * 0.42, R - h / 2 - 0.002, a, B * 0.36, h, 0.022, -s * 0.12)
    for (const s of [-1, 1]) klotz(s * B * 0.86, R - h / 2 - 0.013, a + (i % 2 ? 0 : 0.03), B * 0.36, h, i % 2 ? 0.026 : 0.018, -s * 0.5)
  }
  const m = fein ? 32 : 20
  for (let i = 0; i < m; i++) {
    const s = i % 2 ? 1 : -1, a = i / m * TAU, b = a + (i % 4 < 2 ? 0.42 : -0.42), r = ri - 0.016
    kl.push(stab([s * 0.043, Math.cos(a) * 0.04, Math.sin(a) * 0.04], [s * 0.006, Math.cos(b) * r, Math.sin(b) * r], 0.0021, F.stahl, CHROM, 0.0021, 5))
    if (fein) kl.push(stab([s * 0.009, Math.cos(b) * (r - 0.016), Math.sin(b) * (r - 0.016)], [s * 0.006, Math.cos(b) * r, Math.sin(b) * r], 0.0036, team.accent, ELOX, 0.0036, 6))
  }
  const d = netz(kl); g.add(d)
  return { g, d }
}

// ---------- Kette ----------
function kette(fy, fz, hy, hz, x, fein) {
  const r1 = 0.034, r2 = 0.1, D = Math.hypot(hy - fy, hz - fz), uy = (hy - fy) / D, uz = (hz - fz) / D, ny = -uz, nz = uy, W = Math.acos(-(r2 - r1) / D), pts = [] // n steht senkrecht auf u und zeigt nach oben (uz < 0)
  const bogen = (cy, cz, r, a0, a1) => { for (let i = 0; i <= 14; i++) { const a = a0 + (a1 - a0) * i / 14; pts.push([cy + r * (uy * Math.cos(a) + ny * Math.sin(a)), cz + r * (uz * Math.cos(a) + nz * Math.sin(a))]) } }
  bogen(hy, hz, r2, W, -W); bogen(fy, fz, r1, -W, W - TAU); pts.push(pts[0])
  const teile = [], schritt = fein ? 0.0159 : 0.032; let rest = 0, z = 0
  for (let i = 1; i < pts.length; i++) {
    const [ay, az] = pts[i - 1], [by, bz] = pts[i], l = Math.hypot(by - ay, bz - az); if (l < 1e-6) continue
    for (; rest < l; rest += schritt, z++) { const t = rest / l; teile.push(fest(new THREE.BoxGeometry(z % 2 ? 0.0125 : 0.0085, z % 2 ? 0.0115 : 0.0085, schritt * 0.94), z % 2 ? F.gold : 0x6d6a63, ALU, [x, ay + (by - ay) * t, az + (bz - az) * t], [Math.atan2(-(by - ay), bz - az), 0, 0])) }
    rest -= l
  }
  return teile
}

// ---------- Motorrad ----------
/** Baut das Motorrad. Rückgabe: { root, innen, lenkung, at, achse, griffe, wf, wr, detail, dash(kmh), federung() } – zusammengesetzt in bike.js */
export function werksbike(team, nummer, fein) {
  const n = x => Math.max(8, 2 * Math.round(x * (fein ? 0.5 : 0.28))), bild = dekor(team, nummer, fein), detail = []
  const root = new THREE.Group(), lenkung = new THREE.Group(), innen = new THREE.Group(), gabel = new THREE.Group(), schwinge = new THREE.Group()
  const at = V(0, 0.35, 0.715), achse = V(0, Math.cos(0.45), -Math.sin(0.45)), fz = y => 0.735 - 0.483 * (y - 0.35) // Lenkachse, Gabellinie
  const beide = f => [-1, 1].flatMap(f)

  // --- Rahmen, Motor, Verkleidung ---
  const fest0 = [
    // Alu-Brückenrahmen, Unterzüge, Heckrahmen, Steuerkopf
    ...beide(s => [
      koerper([[s * 0.03, 0.965, 0.405], [s * 0.095, 0.905, 0.29], [s * 0.112, 0.765, 0.07], [s * 0.106, 0.6, -0.1], [s * 0.092, 0.42, -0.165]], [[0.012, 0.045], [0.011, 0.043], [0.011, 0.034], [0.012, 0.036], [0.014, 0.045]], F.alu, ALU, { e: 0.55, NU: n(20), NV: n(36) }),
      zug([[0, 0.89, 0.42], [s * 0.012, 0.62, 0.35], [s * 0.055, 0.36, 0.26], [s * 0.08, 0.292, 0.08], [s * 0.088, 0.33, -0.12]], 0.0155, F.alu, ALU, n(36), n(12)),
      zug([[s * 0.075, 0.855, 0.02], [s * 0.075, 0.885, -0.3], [s * 0.055, 0.915, -0.62]], 0.011, F.alu, ALU, n(20)), zug([[s * 0.095, 0.56, -0.12], [s * 0.082, 0.72, -0.3], [s * 0.066, 0.885, -0.5]], 0.0095, F.alu, ALU, n(20)),
      // Fußrasten mit Zacken
      kasten(0.088, 0.016, 0.046, 0.004, F.stahl, GUSS, [s * 0.195, 0.325, -0.005]), stab([s * 0.09, 0.335, -0.06], [s * 0.16, 0.324, -0.005], 0.012, F.guss, GUSS),
      ...(fein ? Array.from({ length: 12 }, (_, i) => fest(new THREE.ConeGeometry(0.0045, 0.009, 4), F.stahl, GUSS, [s * (0.16 + (i % 6) * 0.014), 0.337, i < 6 ? 0.012 : -0.022])) : []),
      // Kühler mit Rahmen und Lamellen
      kasten(0.088, 0.225, 0.026, 0.006, 0x202226, MATT, [s * 0.105, 0.775, 0.3], [-0.12, 0, 0]), kasten(0.094, 0.018, 0.036, 0.005, F.alu, ALU, [s * 0.105, 0.888, 0.286], [-0.12, 0, 0]), kasten(0.094, 0.018, 0.036, 0.005, F.alu, ALU, [s * 0.105, 0.662, 0.314], [-0.12, 0, 0]),
      ...Array.from({ length: fein ? 27 : 7 }, (_, i, k = i / (fein ? 26 : 6)) => fest(new THREE.BoxGeometry(0.084, fein ? 0.0018 : 0.0035, 0.033), F.alu, ALU, [s * 0.105, 0.68 + k * 0.19, 0.3125 - k * 0.023], [-0.12, 0, 0])),
    ]),
    stab([0, 0.9, 0.449], [0, 1.045, 0.379], 0.029, F.alu, ALU, 0.029, 20),
    // Motorgehäuse, Zylinder, Kopf
    koerper([[-0.078, 0.415, 0.05], [0, 0.42, 0.05], [0.078, 0.415, 0.05]], [[0.155, 0.1], [0.17, 0.112], [0.155, 0.1]], F.guss, GUSS, { seite: [0, 0, 1], e: 0.72, NU: n(40), NV: 16 }),
    koerper([[0, 0.48, 0.1], [0, 0.6, 0.115], [0, 0.7, 0.13]], [[0.07, 0.075], [0.064, 0.068], [0.066, 0.072]], F.alu, GUSS, { e: 0.5, NU: n(28), NV: n(30), off: (a, t) => 0.0028 * Math.sign(Math.sin(t * 34)) * glatt(0.1, 0.2, t) }),
    koerper([[0, 0.695, 0.13], [0, 0.76, 0.138], [0, 0.815, 0.145]], [[0.07, 0.078], [0.071, 0.08], [0.056, 0.064]], F.magnesium, GUSS, { e: 0.45, NU: n(28), NV: 16 }),
    // rechts Kupplungsdeckel, Ölfilter, Wasserpumpe · links Lichtmaschine, Ritzel
    deckel(-0.115, -0.07, 0.079, 0.425, -0.03, 0x6f5c3a, GUSS, n(44)), deckel(-0.122, -0.11, 0.05, 0.425, -0.03, team.main, ELOX, n(36)), deckel(-0.106, -0.07, 0.034, 0.47, 0.115, 0x6f5c3a, GUSS, n(28)), deckel(-0.1, -0.07, 0.032, 0.385, 0.14, F.guss, GUSS, n(28)),
    deckel(0.07, 0.106, 0.066, 0.415, 0.09, 0x6f5c3a, GUSS, n(40)), deckel(0.1, 0.112, 0.035, 0.415, 0.09, team.main, ELOX, n(30)), deckel(0.05, 0.075, 0.036, 0.43, -0.11, F.stahl, GUSS, 18),
    // Schalthebel links, Bremspedal rechts
    zug([[0.1, 0.355, 0.02], [0.125, 0.36, 0.08], [0.145, 0.375, 0.145]], 0.006, F.alu, ALU, 12, 8), stab([0.135, 0.378, 0.148], [0.175, 0.38, 0.148], 0.0085, F.schwarz, MATT),
    zug([[-0.11, 0.33, -0.05], [-0.128, 0.31, 0.04], [-0.145, 0.33, 0.14]], 0.0065, F.alu, ALU, 14, 8), kasten(0.04, 0.012, 0.03, 0.003, F.alu, ALU, [-0.16, 0.337, 0.148]),
    // Krümmer mit Anlassfarben, Endtopf aus Titan mit schwarzer Kappe
    ...(() => {
      const k = zug([[-0.02, 0.72, 0.19], [-0.03, 0.675, 0.275], [-0.07, 0.575, 0.3], [-0.112, 0.52, 0.21], [-0.134, 0.545, 0.06], [-0.14, 0.6, -0.07], [-0.118, 0.66, -0.17], [-0.097, 0.735, -0.28], [-0.1, 0.785, -0.385]], 0.0205, F.titan, ALU, n(80), n(16)), C = k.attributes.color, P = k.attributes.position, c = new THREE.Color(), h = new THREE.Color()
      for (let i = 0; i < P.count; i++) { const z = P.getZ(i); c.setHex(F.titan).lerp(h.setHex(0xb07a34), 0.75 * glatt(-0.12, 0.08, z)).lerp(h.setHex(0x6a4a86), 0.7 * glatt(0.1, 0.2, z)).lerp(h.setHex(0x3f5f92), 0.7 * glatt(0.21, 0.28, z)); C.setXYZ(i, c.r, c.g, c.b) }
      return [k]
    })(),
    koerper([[-0.1, 0.783, -0.375], [-0.112, 0.81, -0.45], [-0.128, 0.835, -0.53]], [[0.021, 0.022], [0.03, 0.036], [0.04, 0.05]], F.titan, ALU, { NU: n(24), NV: 14 }),
    koerper([[-0.129, 0.832, -0.52], [-0.132, 0.868, -0.66], [-0.136, 0.903, -0.8]], [[0.042, 0.053], [0.044, 0.056], [0.041, 0.052]], F.titan, ALU, { e: 0.6, NU: n(28), NV: n(20), mal: (o, a, t) => { if (Math.abs(t - 0.06) < 0.035 || Math.abs(t - 0.95) < 0.04) o.c.setHex(F.schwarz) } }),
    koerper([[-0.136, 0.901, -0.79], [-0.137, 0.914, -0.835], [-0.138, 0.922, -0.865]], [[0.043, 0.054], [0.038, 0.046], [0.026, 0.03]], F.schwarz, MATT, { e: 0.6, NU: n(28), NV: 12 }), stab([-0.138, 0.918, -0.85], [-0.138, 0.926, -0.882], 0.019, 0x050505, MATT, 0.019, 16),
    // Federbein
    stab([0, 0.8, -0.13], [0, 0.6, -0.17], 0.026, F.gold, ELOX), stab([0, 0.6, -0.17], [0, 0.43, -0.2], 0.009, F.stahl, CHROM), fest(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(Array.from({ length: 57 }, (_, i) => { const a = i / 8 * TAU, k = i / 56; return V(Math.cos(a) * 0.036, 0.74 - k * 0.27, -0.142 - k * 0.052 + Math.sin(a) * 0.036) })), fein ? 150 : 70, 0.0055, 6), team.accent, KUNST),
    // Luftfilterkasten, Tank mit Deckel und Entlüftung
    koerper([[0, 0.79, -0.13], [0, 0.82, -0.32], [0, 0.87, -0.52]], [[0.07, 0.085], [0.078, 0.07], [0.06, 0.035]], 0x1b1c1f, MATT, { e: 0.6, NU: n(20), NV: 14 }),
    koerper([[0, 0.925, 0.36], [0, 0.955, 0.24], [0, 0.945, 0.08], [0, 0.9, -0.08]], [[0.075, 0.04], [0.112, 0.07], [0.1, 0.066], [0.075, 0.05]], 0x1d1e21, MATT, { e: 0.75, NU: n(36), NV: n(28) }),
    // Tankdeckel: Gummiring, schwarz eloxierter Körper mit Rändelung, Einlage in Teamfarbe, Entlüftung mit Nippel
    fest(new THREE.CylinderGeometry(0.033, 0.037, 0.014, n(32)), 0x111214, MATT, [0, 1.029, 0.23]), fest(new THREE.CylinderGeometry(0.0275, 0.0285, 0.018, n(32)), F.schwarz, ELOX, [0, 1.044, 0.23]), fest(new THREE.CylinderGeometry(0.019, 0.021, 0.0035, n(28)), team.main, ELOX, [0, 1.0545, 0.23]), stab([0, 1.055, 0.23], [0, 1.067, 0.23], 0.0065, F.stahl, CHROM, 0.0045, 10),
    ...(fein ? Array.from({ length: 22 }, (_, i) => { const a = i / 22 * TAU; return kasten(0.0042, 0.015, 0.0042, 0.0012, F.schwarz, ELOX, [Math.sin(a) * 0.0288, 1.044, 0.23 + Math.cos(a) * 0.0288], [0, a, 0]) }) : []),
    zug([[0, 1.062, 0.23], [0.004, 1.092, 0.25], [0.012, 1.094, 0.32], [0, 1.05, 0.372]], 0.004, 0x111214, MATT, 22, 8),
    // Sitzbank: läuft bis an den Tankdeckel hoch; Rippen gegen Rutschen, Bezug mit Flanken in Teamfarbe aus dem Dekor
    koerper([[0, 1.006, 0.172], [0, 0.984, 0.06], [0, 0.943, -0.08], [0, 0.908, -0.24], [0, 0.905, -0.44], [0, 0.935, -0.66]], [[0.042, 0.02], [0.058, 0.03], [0.07, 0.036], [0.08, 0.04], [0.084, 0.038], [0.062, 0.022]], 0xffffff, SITZ, { e: 0.62, NU: n(52), NV: fein ? 160 : 44,
      off: (a, t) => fein && t > 0.1 && t < 0.92 ? 0.0024 * glatt(0.2, 0.7, Math.sin(t * 150)) * glatt(0.35, 0.7, Math.abs(Math.sin(a))) : 0, mal: sitzBild }),
    // Kühlerverkleidung und Seitenteile mit Dekor
    ...beide(s => {
      // Durchgefärbter Kunststoff: innen dieselbe Farbe, nur matt und im Schatten
      const innenMatt = (o, t, v, inn) => { if (inn) { o.c.setHex(team.main).multiplyScalar(0.55); o.m = INNEN } else seitenBild(o, s) }, x = p => p.map(([a, y, z]) => [s * a, y, z]), opt = { NU: n(40), NV: n(48), mal: innenMatt }
      return [
        panel(x([[0.138, 0.985, 0.47], [0.158, 1.003, 0.36], [0.142, 0.99, 0.18], [0.108, 0.96, 0.02], [0.09, 0.935, -0.1]]), x([[0.148, 0.865, 0.445], [0.172, 0.735, 0.37], [0.162, 0.665, 0.22], [0.122, 0.775, 0.04], [0.09, 0.885, -0.1]]), [s, 0, 0], { ...opt, dick: 0.0045, bauch: 0.014, linie: (t, v) => 0.011 * glatt(-0.06, 0.06, t + 0.5 - v * 0.9) * glatt(1, 0.6, v) }),
        panel(x([[0.1, 0.898, -0.07], [0.108, 0.895, -0.22], [0.108, 0.9, -0.36], [0.098, 0.91, s < 0 ? -0.45 : -0.6]]), x([[0.102, 0.74, -0.09], [0.12, 0.675, -0.21], [0.128, 0.7, -0.33], [0.112, 0.85, s < 0 ? -0.45 : -0.59]]), [s, 0, 0], { ...opt, dick: 0.004, bauch: 0.008 }),
        // Tankschulter: schließt die Lücke zwischen Verkleidung und Tank, vorn schmal, damit die Gabel beim Einlenken frei bleibt
        panel(x([[0.118, 1, 0.345], [0.074, 1.02, 0.27], [0.054, 1.027, 0.18], [0.057, 1.004, 0.04], [0.064, 0.968, -0.1]]), x([[0.157, 1.003, 0.352], [0.152, 0.998, 0.26], [0.142, 0.99, 0.18], [0.111, 0.963, 0.03], [0.09, 0.936, -0.1]]), [s * 0.3, 1, 0], { ...opt, NU: n(28), dick: 0.0035, bauch: 0.005, mal: (o, t, v, inn) => { schulterBild(o, s, t, v); if (inn) o.c.setScalar(0.4) } }),
        // Lufteinlass: drei Lamellen vor dem Kühler
        ...[0, 1, 2].map(i => kasten(0.06, 0.005, 0.03, 0.002, F.schwarz, MATT, [s * 0.112, 0.73 + i * 0.055, 0.345 - i * 0.006], [0.45, 0, 0])),
      ]
    }),
    // Heck
    blech([[1.06, -1.16, 0.05, 0.008], [0.995, -0.98, 0.074, 0.018], [0.945, -0.78, 0.084, 0.028], [0.915, -0.56, 0.078, 0.022]], 0.004, (o, t, v, unten) => { const a = Math.abs(t); o.c.setHex(unten ? 0x1a1b1e : a < 0.42 ? F.weiss : a < 0.5 ? team.accent : team.main); if (unten) o.m = MATT }, { NU: n(48), NV: n(40) }),
    // Motorschutz
    blech([[0.272, -0.13, 0.085, -0.03], [0.262, 0.08, 0.1, -0.04], [0.29, 0.22, 0.095, -0.035], [0.4, 0.325, 0.07, -0.02], [0.5, 0.35, 0.05, -0.01]], 0.004, (o, t, v, unten) => { o.c.setHex(0x1b1c1f); o.m = MATT }, { rippe: 0, NU: n(28), NV: n(28) }),
  ]
  root.add(fertig(fest0, bild, true))
  // Kleinteile: Schrauben, Schläuche (in der Ferne aus)
  const klein = [
    ...beide(s => [zug([[s * 0.09, 0.9, 0.28], [s * 0.05, 0.875, 0.26], [s * 0.02, 0.83, 0.2]], 0.0115, F.schwarz, MATT, 14, 8), zug([[s * 0.1, 0.655, 0.31], [s * 0.095, 0.56, 0.24], [-0.08, 0.485, 0.14]], 0.011, F.schwarz, MATT, 18, 8),
      ...[[0.122, 0.955, 0.12], [0.166, 0.85, 0.36], [0.116, 0.86, -0.11]].map(([x, y, z]) => stab([s * (x - 0.01), y, z], [s * (x + 0.013), y, z], 0.0075, team.accent, ELOX, 0.006, 6))]),
    ...Array.from({ length: 9 }, (_, i) => { const a = i / 9 * TAU, y = 0.425 + Math.cos(a) * 0.07, z = -0.03 + Math.sin(a) * 0.07; return stab([-0.11, y, z], [-0.12, y, z], 0.005, F.stahl, CHROM, 0.005, 6) }),
    ...Array.from({ length: 7 }, (_, i) => { const a = i / 7 * TAU, y = 0.415 + Math.cos(a) * 0.057, z = 0.09 + Math.sin(a) * 0.057; return stab([0.1, y, z], [0.111, y, z], 0.005, F.stahl, CHROM, 0.005, 6) }),
  ]
  if (fein) { // nur am eigenen Motorrad: Schweißnähte, Schellen, Nieten, Lagerschrauben
    const raupe = (a, b, r, k = 16) => { // Ring aus kleinen Schweißperlen um die Achse a → b
      const A = vec(a), d = vec(b).sub(A).normalize(), q = V(1, 0, 0); if (Math.abs(d.x) > 0.9) q.set(0, 1, 0)
      const e1 = q.addScaledVector(d, -q.dot(d)).normalize(), e2 = V().crossVectors(d, e1)
      return Array.from({ length: k }, (_, i) => { const w = i / k * TAU, p = A.clone().addScaledVector(e1, Math.cos(w) * r).addScaledVector(e2, Math.sin(w) * r); return fest(new THREE.SphereGeometry(0.0042, 7, 5), F.alu, ALU, p.toArray()) })
    }
    const niete = (x, y, z, w, h) => Array.from({ length: 12 }, (_, i) => { const a = (i + 0.5) / 12 * TAU; return fest(new THREE.SphereGeometry(0.0034, 8, 6), F.stahl, CHROM, [x + S(Math.cos(a), 0.6) * w, y + S(Math.sin(a), 0.6) * h, z]) })
    klein.push(
      ...raupe([0, 0.915, 0.4417], [0, 1.045, 0.379], 0.0295, 22), ...raupe([0, 1.028, 0.3872], [0, 1.045, 0.379], 0.0295, 22),
      ...niete(-0.1294, 0.8395, -0.536, 0.0425, 0.0535), ...niete(-0.1354, 0.8975, -0.782, 0.0418, 0.0527),
      ...beide(s => [
        ...raupe([s * 0.075, 0.857, 0], [s * 0.075, 0.885, -0.3], 0.0112, 12), ...raupe([s * 0.0943, 0.569, -0.13], [s * 0.082, 0.72, -0.3], 0.0098, 12),
        stab([s * 0.084, 0.898, 0.277], [s * 0.074, 0.892, 0.272], 0.0127, F.stahl, CHROM, 0.0127, 14), // Schlauchschelle
        stab([s * 0.09, 0.43, -0.17], [s * 0.122, 0.43, -0.17], 0.0145, F.stahl, CHROM, 0.0125, 6), // Schwingenlager
        stab([s * 0.108, 0.685, -0.015], [s * 0.126, 0.685, -0.015], 0.0072, F.stahl, CHROM, 0.0066, 6), stab([s * 0.1, 0.8, 0.125], [s * 0.126, 0.8, 0.125], 0.0072, F.stahl, CHROM, 0.0066, 6), // Motorhalter
      ]))
  }
  const kleinMesh = fertig(klein); root.add(kleinMesh); detail.push(kleinMesh)

  // --- Schwinge mit Hinterrad ---
  const PY = 0.43, PZ = -0.17, HZ = -0.7, L = Math.hypot(PY - 0.35, HZ - PZ), th0 = Math.asin((PY - 0.35) / L), lokal = g => g.translate(0, -PY, -PZ)
  const arm = [
    ...beide(s => [
      koerper([[s * 0.082, 0.43, -0.15], [s * 0.086, 0.42, -0.4], [s * 0.087, 0.355, -0.74]], [[0.013, 0.036], [0.011, 0.034], [0.009, 0.019]], F.alu, ALU, { e: 0.5, NU: n(20), NV: n(24) }),
      kasten(0.012, 0.042, 0.07, 0.004, team.main, ELOX, [s * 0.093, 0.35, -0.7]), stab([s * 0.09, 0.35, -0.7], [s * 0.108, 0.35, -0.7], 0.015, F.stahl, CHROM, 0.015, 6), stab([s * 0.09, 0.352, -0.735], [s * 0.09, 0.348, -0.775], 0.005, F.stahl, CHROM, 0.005, 6),
    ]),
    koerper([[-0.085, 0.43, -0.26], [0, 0.44, -0.26], [0.085, 0.43, -0.26]], [[0.04, 0.03], [0.034, 0.024], [0.04, 0.03]], F.alu, GUSS, { seite: [0, 0, 1], e: 0.6, NU: n(20), NV: 14 }),
    // Kettenführung, Bremssattel mit Leitung
    kasten(0.028, 0.05, 0.075, 0.006, F.schwarz, MATT, [0.068, 0.295, -0.585], [0.15, 0, 0]), kasten(0.036, 0.045, 0.085, 0.008, F.schwarz, ELOX, [-0.066, 0.425, -0.6], [0.5, 0, 0]), kasten(0.004, 0.02, 0.05, 0.002, team.accent, ELOX, [-0.086, 0.425, -0.6], [0.5, 0, 0]),
    zug([[-0.074, 0.44, -0.57], [-0.1, 0.455, -0.4], [-0.098, 0.44, -0.2]], 0.0035, F.schwarz, MATT, 14, 6),
  ]
  schwinge.position.set(0, PY, PZ); schwinge.add(fertig(arm.map(lokal)))
  const glieder = netz(kette(0.43, -0.11, 0.35, HZ, 0.066, fein).map(lokal)); schwinge.add(glieder); detail.push(glieder)
  const hinten = rad(false, team, fein), vorne = rad(true, team, fein), wr = hinten.g, wf = vorne.g; detail.push(hinten.d, vorne.d)
  wr.position.set(0, 0.35, HZ); wf.position.set(0, 0.35, 0.75); root.add(schwinge, wr)

  // --- Lenkung: Standrohre, Brücken, Lenker, Kotflügel, Tafel (dreht um die Lenkachse) ---
  const griffe = Object.fromEntries([-1, 1].map(s => [s, { at: V(s * 0.355, 1.2, 0.326), axis: V(0.963, s * 0.036, -s * 0.26).normalize() }]))
  const bruecke = (y, h, t) => koerper([[-0.128, y, fz(y)], [-0.09, y, fz(y)], [0, y, fz(y) - 0.012], [0.09, y, fz(y)], [0.128, y, fz(y)]], [[0.034, h], [0.042, h], [t, h * 0.85], [0.042, h], [0.034, h]], 0x3a3e45, ELOX, // gefrästes Alu, dunkel eloxiert: trennt Lenker und Gabel von der farbigen Verkleidung
 { seite: [0, 0, 1], e: 0.6, NU: n(24), NV: n(36) })
  const T = V(0, 1.232, 0.425), nT = V(0, Math.sin(0.5), -Math.cos(0.5)), oT = V(0, Math.cos(0.5), Math.sin(0.5)), amTacho = (x, h, d) => T.clone().addScaledVector(oT, h).addScaledVector(nT, d).setX(x).toArray()
  const vorn = [
    ...beide(s => [
      stab([s * 0.1, 0.64, fz(0.64)], [s * 0.1, 0.9, fz(0.9)], 0.0285, F.gold, ELOX, 0.03, n(28)), stab([s * 0.1, 0.9, fz(0.9)], [s * 0.1, 1.082, fz(1.082)], 0.027, F.gold, ELOX, 0.027, n(28)), stab([s * 0.1, 0.628, fz(0.628)], [s * 0.1, 0.655, fz(0.655)], 0.031, F.schwarz, MATT, 0.031, n(28)),
      // Gabelkappe: schwarz eloxierter Deckel, Sechskant aus Stahl, kleiner Klicker in der Zweitfarbe; dazu Klemmschrauben der oberen Brücke
      stab([s * 0.1, 1.08, fz(1.08)], [s * 0.1, 1.087, fz(1.087)], 0.0262, F.schwarz, ELOX, 0.0245, n(28)), stab([s * 0.1, 1.086, fz(1.086)], [s * 0.1, 1.093, fz(1.093)], 0.0145, F.stahl, CHROM, 0.0138, 6), stab([s * 0.1, 1.092, fz(1.092)], [s * 0.1, 1.0965, fz(1.0965)], 0.0068, team.accent, ELOX, 0.0062, 14),
      ...(fein ? [0.079, 0.113].map(x => stab([s * x, 1.055, 0.362], [s * x, 1.0555, 0.3465], 0.0055, F.stahl, CHROM, 0.0055, 6)) : []),
      stab([s * 0.045, 1.06, 0.392], [s * 0.045, 1.128, 0.386], 0.014, F.schwarz, ELOX), kasten(0.03, 0.022, 0.05, 0.005, F.schwarz, ELOX, [s * 0.045, 1.143, 0.385]),
      // Handschutz mit Halter
      koerper([[s * 0.245, 1.188, 0.415], [s * 0.3, 1.203, 0.452], [s * 0.37, 1.207, 0.45], [s * 0.437, 1.203, 0.395]], [[0.016, 0.0035], [0.036, 0.004], [0.04, 0.004], [0.02, 0.0035]], F.weiss, KUNST, { seite: [0, 1, 0], e: 0.8, NU: n(24), NV: n(26), mal: (o, a, t) => { if (Math.sin(a) * s < -0.12) { o.c.setHex(0x1b1d21); o.m = GLATT; return } const q = Math.cos(a) + (t - 0.5) * 0.9; o.c.setHex(q < -0.15 ? team.main : q < 0.08 ? team.accent : F.weiss) } }),
      stab([s * 0.235, 1.196, 0.366], [s * 0.262, 1.194, 0.428], 0.006, F.schwarz, ELOX, 0.006, 8),
      ...(fein ? [] : [stab([s * 0.292, 1.198, 0.343], [s * 0.42, 1.2025, 0.309], 0.0175, F.gummi, MATT), stab([s * 0.27, 1.196, 0.395], [s * 0.4, 1.2, 0.375], 0.005, F.alu, ALU)]),
    ]),
    bruecke(0.885, 0.019, 0.05), bruecke(1.055, 0.013, 0.036), stab([0, 1.05, 0.376], [0, 1.076, 0.364], 0.016, F.stahl, CHROM, 0.016, 6),
    zug([[-0.425, 1.2025, 0.308], [-0.29, 1.198, 0.343], [-0.215, 1.193, 0.373], [-0.13, 1.15, 0.386], [-0.06, 1.136, 0.385], [0, 1.135, 0.385], [0.06, 1.136, 0.385], [0.13, 1.15, 0.386], [0.215, 1.193, 0.373], [0.29, 1.198, 0.343], [0.425, 1.2025, 0.308]], 0.0125, F.schwarz, ELOX, n(72), n(14)),
    polsterBild(fest(new RoundedBoxGeometry(0.19, 0.04, 0.052, 5, 0.015), 0xffffff, SITZ, [0, 1.16, 0.385]), 1.16, 0.385, 0.19),
    // Kotflügel vorn
    blech([[0.838, 0.42, 0.072, 0.012], [0.893, 0.58, 0.09, 0.026], [0.905, 0.76, 0.088, 0.03], [0.88, 0.96, 0.076, 0.024], [0.825, 1.14, 0.046, 0.01]], 0.004, (o, t, v, unten) => { const a = Math.abs(t); o.c.setHex(unten ? 0x1a1b1e : a > 0.62 ? team.main : a > 0.52 ? team.accent : F.weiss); if (unten) o.m = MATT }, { NU: n(56), NV: n(48) }),
    // Startnummer-Tafel: läuft oben als Haube um den Tacho
    panel([[-0.084, 1.222, 0.452], [-0.045, 1.243, 0.466], [0, 1.25, 0.471], [0.045, 1.243, 0.466], [0.084, 1.222, 0.452]], [[-0.07, 0.985, 0.478], [-0.042, 0.955, 0.505], [0, 0.945, 0.514], [0.042, 0.955, 0.505], [0.07, 0.985, 0.478]], [0, 0, 1], { dick: 0.004, bauch: 0.012, NU: n(32), NV: n(32), mal: (o, t, v, inn) => { if (inn) { o.c.setHex(0x1a1b1e); o.m = MATT } else tafelBild(o) } }),
  ]
  if (fein) vorn.push( // Tacho-Gehäuse mit Rahmen, Sonnenblende und Kabel
    kasten(0.152, 0.1, 0.026, 0.009, F.schwarz, MATT, T.toArray(), [0.5, 0, 0]), kasten(0.158, 0.007, 0.05, 0.003, F.schwarz, MATT, amTacho(0, 0.05, 0.012), [0.5, 0, 0]),
    ...[-1, 1].flatMap(s => [kasten(0.007, 0.094, 0.036, 0.003, team.main, ELOX, amTacho(s * 0.077, 0, 0.004), [0.5, 0, 0]), ...[-1, 1].map(h => stab(amTacho(s * 0.077, h * 0.036, 0.018), amTacho(s * 0.077, h * 0.036, 0.0245), 0.0032, F.stahl, CHROM, 0.0032, 6))]),
    zug([[0.03, 1.195, 0.418], [0.045, 1.15, 0.43], [0.03, 1.08, 0.425], [0.02, 0.98, 0.45]], 0.0035, F.schwarz, MATT, 18, 7))
  innen.position.copy(at).negate(); lenkung.position.copy(at); lenkung.add(innen); innen.add(fertig(vorn, bild), gabel, wf); root.add(lenkung)

  // Tauchrohre: federn mit dem Vorderrad ein
  gabel.add(fertig([
    ...beide(s => [
      stab([s * 0.1, 0.37, fz(0.37)], [s * 0.1, 0.77, fz(0.77)], 0.0235, F.stahl, CHROM, 0.0235, n(24)),
      koerper([[s * 0.098, 0.31, fz(0.31) + 0.008], [s * 0.098, 0.36, fz(0.36) + 0.006], [s * 0.1, 0.43, fz(0.43)]], [[0.018, 0.028], [0.022, 0.034], [0.026, 0.027]], F.alu, GUSS, { NU: n(20), NV: 14 }),
      panel([[s * 0.118, 0.625, fz(0.625) - 0.026], [s * 0.134, 0.63, fz(0.63) + 0.012], [s * 0.112, 0.625, fz(0.625) + 0.04]], [[s * 0.118, 0.4, fz(0.4) - 0.026], [s * 0.134, 0.4, fz(0.4) + 0.012], [s * 0.112, 0.4, fz(0.4) + 0.04]], [s, 0, 0.6], { dick: 0.003, bauch: 0.003, NU: n(32), NV: n(20), mal: (o, t, v, inn) => { if (inn) o.c.setHex(0x1a1b1e); else seitenBild(o, s) } }),
      stab([s * 0.075, 0.35, 0.75], [s * 0.125, 0.35, 0.75], 0.015, F.stahl, CHROM, 0.013, 6),
    ]),
    // Bremssattel links mit Leitung
    kasten(0.034, 0.1, 0.05, 0.01, F.schwarz, ELOX, [0.068, 0.42, 0.64], [-0.45, 0, 0]), kasten(0.004, 0.06, 0.02, 0.002, team.accent, ELOX, [0.087, 0.42, 0.64], [-0.45, 0, 0]),
    zug([[0.08, 0.47, 0.635], [0.128, 0.53, 0.63], [0.13, 0.66, 0.565]], 0.0035, F.schwarz, MATT, 16, 6),
  ], bild))

  // --- Tacho: nur das Tempo ---
  let dash = () => { }
  if (fein) {
    const c = document.createElement('canvas'); c.width = 320; c.height = 200
    const g = c.getContext('2d'), t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8
    const bildschirm = new THREE.Mesh(new THREE.PlaneGeometry(0.136, 0.085), new THREE.MeshBasicMaterial({ map: t })); bildschirm.name = 'tacho'
    bildschirm.position.set(...amTacho(0, -0.001, 0.0138)); bildschirm.rotation.set(0.5, Math.PI, 0); innen.add(bildschirm)
    let alt = -1
    dash = kmh => {
      if (kmh === alt) return; alt = kmh
      g.fillStyle = '#06080b'; g.fillRect(0, 0, 320, 200); g.textAlign = 'center'; g.textBaseline = 'middle'
      g.fillStyle = '#f6f9f4'; g.font = '900 142px system-ui,Ubuntu,sans-serif'; g.fillText(String(kmh), 160, 84, 300)
      g.fillStyle = '#' + new THREE.Color(team.accent).getHexString(); g.font = '800 34px system-ui,Ubuntu,sans-serif'; g.fillText('km/h', 160, 174); t.needsUpdate = true
    }
    dash(0)
  }
  // Räder stehen nach applyPose auf ihrer Höhe: Gabel und Schwinge folgen, das Rad bleibt auf seiner echten Bahn
  function federung() {
    const d = klemm(wf.position.y - 0.35, -0.06, 0.26) / achse.y; wf.position.set(0, 0.35 + d * achse.y, 0.75 + d * achse.z); gabel.position.set(0, d * achse.y, d * achse.z)
    const y = klemm(wr.position.y, 0.24, 0.62), th = Math.asin((PY - y) / L); schwinge.rotation.x = th0 - th; wr.position.set(0, y, PZ - L * Math.cos(th))
  }
  return { root, innen, lenkung, at, achse, griffe, wf, wr, detail, dash, federung }
}
