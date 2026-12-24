// Körper des Motocross-Fahrers, modelliert aus glatten Flächen: Crosshelm mit Schirm, Kinnbügel und Brille, Nackenschutz,
// bedrucktes Trikot mit Falten, Hose, Knieschützer und Stiefel mit Schnallen. Handschuhe und Ärmel: ausruestung.js.
// Jedes Bauteil ist ein einziges Mesh: Druck kommt aus einem Bild je Team, Farben und Verdeckung stecken in den Ecken,
// das Attribut `fahrer` = (hart, Rauheit, Metall, Dreck) macht daraus Stoff, Kunststoff, Lack, Gummi oder Metall.
import * as THREE from 'three/webgpu'
import { attribute, cross, dFdx, dFdy, dot, float, fwidth, materialColor, max, mix, mx_noise_float, normalGeometry, normalView, positionGeometry, positionView, saturate, smoothstep, vec3, vec4 } from 'three/tsl'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js'
import { schmutz } from './ausruestung.js'
import { wenigDetail } from '../styles.js'

const TAU = Math.PI * 2, SCHWARZ = 0x1c1e22, WEISS = 0xf0f1ee, ERDE = [0.17, 0.105, 0.065]
const STOFF = [0, 0.92, 0, 0.3], HOSE = [0, 0.88, 0, 0.5], GUMMI = [1, 0.85, 0, 0.4], PLASTIK = [1, 0.36, 0, 0.3], LACK = [1, 0.16, 0, 0.12]
const METALL = [1, 0.34, 0.9, 0.25], GLAS = [1, 0.07, 0.9, 0], STIEFEL = [1, 0.44, 0, 0.75]
export const klemm = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x))
export const glatt = (a, b, x) => { const t = klemm((x - a) / (b - a)); return t * t * (3 - 2 * t) }
export const S = (x, e) => Math.sign(x) * Math.abs(x) ** e // e < 1 macht Querschnitte kastiger
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
export const glocke = x => Math.exp(-x * x)

// ---------- Material ----------
function fahrerNodes(bild) {
  return (m, style, base) => {
    if (bild && base === 'lowpoly') { m.colorNode = null; m.map = bild } // Trikot-Druck bleibt lesbar statt Mittelwert-Farbe
    if (base !== 'realistic') return
    const a = attribute('fahrer', 'vec4'), hart = a.x, weich = float(1).sub(hart), p = positionGeometry
    const weg = positionView.length(), nah = float(1).sub(smoothstep(1.2, 3, weg)), sichtbar = float(1).sub(smoothstep(4, 12, weg)) // Kratzer und Kanten nur, solange man sie auflösen kann
    const fein = mx_noise_float(p.mul(210)), mittel = mx_noise_float(p.mul(70)), fleck = mx_noise_float(p.mul(19)).add(mittel.mul(0.5))
    // Auf hartem Kunststoff liegt der Dreck in Flecken, in Stoff zieht er als feiner Schleier ein (weiche Flecken sähen dort aus wie Tarnmuster)
    const saum = a.w.sub(0.3).mul(1.1).add(schmutz)
    const matsch = mix(smoothstep(-0.3, 1.05, fleck.mul(0.4).add(mittel.mul(0.3)).add(fein.mul(0.35)).add(saum)).mul(mix(float(0.24), float(0.6), a.w)), smoothstep(0.1, 0.85, fleck.add(saum)).mul(mix(float(0.3), float(0.8), a.w)), hart)
    // Schlammspritzer: scharf begrenzte Tropfen in zwei Größen, viele unten und nach ein paar Runden, wenige am Gatter
    const einfach = wenigDetail(), spritz = einfach ? float(0) : max(smoothstep(0.42, 0.52, mx_noise_float(p.mul(46)).add(a.w.mul(0.35)).add(schmutz.mul(0.6)).sub(0.08)), smoothstep(0.46, 0.55, mx_noise_float(p.mul(128)).add(a.w.mul(0.3)).add(schmutz.mul(0.6)).sub(0.06)))
      .mul(smoothstep(0.08, 0.2, a.w)).mul(0.88)
    const staub = smoothstep(0.55, 0.98, normalGeometry.y).mul(hart).mul(smoothstep(0.08, 0.3, a.w)).mul(schmutz.mul(0.4).add(0.2)).max(0) // feiner Staub liegt auf Oberseiten
    const dreck = max(max(matsch, spritz), staub), sauber = float(1).sub(dreck)
    // Gebrauch: Kunststoff und Metall sind an gekrümmten Kanten blank gescheuert, dazu feine Kratzer in Fahrtrichtung
    const fest = hart.mul(sichtbar).mul(float(1).sub(smoothstep(0.62, 0.8, a.y))), rund = fwidth(normalGeometry).length().div(fwidth(positionGeometry).length().max(1e-6))
    const kante = einfach ? float(0) : smoothstep(110, 300, rund).mul(smoothstep(-0.05, 0.3, mittel.add(fein.mul(0.5)))).mul(fest)
    const kratzer = einfach ? float(0) : smoothstep(0.4, 0.62, mx_noise_float(p.mul(vec3(38, 260, 44)))).mul(smoothstep(-0.1, 0.45, fleck)).mul(fest)
    // three multipliziert die Eckenfarbe danach noch dazu, darum hier durch sie geteilt
    const ecke = attribute('color', 'vec3').max(0.02), roh = (m.colorNode || materialColor).rgb.mul(float(1).add(fein.mul(0.16).sub(0.03).mul(weich)))
    const blank = mix(roh.mul(0.72).add(vec3(0.11).div(ecke)), vec3(0.6, 0.61, 0.63).div(ecke), a.z), c = mix(roh, blank, saturate(kante.mul(mix(float(0.32), float(0.75), a.z)).add(kratzer.mul(mix(float(0.14), float(0.3), a.z))))) // Kunststoff nur leicht, sonst sieht er zerfetzt aus
    m.colorNode = vec4(mix(c, vec3(...ERDE).mul(float(0.92).add(mittel.mul(0.4))).div(ecke), dreck), 1)
    m.roughnessNode = mix(saturate(a.y.add(mittel.mul(0.05)).add(fleck.mul(hart).mul(0.07)).add(kante.add(kratzer).mul(mix(float(0.24), float(0.08), a.z)))), float(0.95), dreck).clamp(0.05, 1)
    m.metalnessNode = a.z.mul(sauber)
    m.clearcoatNode = hart.mul(saturate(float(1.15).sub(a.y.mul(2.2)))).mul(sauber).mul(float(1).sub(kante.mul(0.8))); m.clearcoatRoughnessNode = saturate(float(0.1).add(kratzer.mul(0.3)).add(fleck.max(0).mul(0.08)))
    // Stoff: weicher Flaum-Schimmer am Rand statt Plastik-Glanz
    m.sheenNode = roh.mul(ecke).mul(0.4).add(0.02).mul(weich).mul(sauber); m.sheenRoughnessNode = float(0.55)
    // Relief: Gewebe (nur Stoff, nur von nahem) und aufliegender Dreck
    const faden = p.x.add(p.y).add(p.z).mul(1500), quer = p.y.sub(p.z).add(p.x).mul(1500)
    const sicht = float(1).sub(smoothstep(0.7, 1.7, max(fwidth(faden), fwidth(quer))))
    const H = faden.sin().mul(quer.sin()).mul(sicht).mul(0.00012).add(fein.mul(0.0002)).mul(nah).mul(weich).add(max(matsch.mul(fein.mul(0.3).add(0.7)), spritz).mul(0.0006).mul(sichtbar))
    const sx = dFdx(positionView), sy = dFdy(positionView), r1 = cross(sy, normalView), r2 = cross(normalView, sx), det = dot(sx, r1)
    m.normalNode = normalView.mul(det.abs()).sub(r1.mul(dFdx(H)).add(r2.mul(dFdy(H))).mul(det.sign())).normalize()
  }
}
export function netz(teile, bild = null) {
  const geo = mergeGeometries(teile, false); for (const t of teile) t.dispose()
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, vertexColors: true, nodes: fahrerNodes(bild), ...(bild ? { map: bild } : {}) }
  return m
}

// ---------- Flächen ----------
const FREI = [0.969, 0.031] // weiße Ecke im Bild: Teile ohne Druck
// Gitterfläche: f(u, v, o) setzt o.p (Punkt), auf Wunsch o.c (Farbe), o.m (Material), o.uv. Außen = weg von `mitte`.
export function flaeche(NU, NV, f, mitte = null) {
  const W = NU + 1, n = W * (NV + 1), pos = new Float32Array(n * 3), uv = new Float32Array(n * 2), col = new Float32Array(n * 3), mat = new Float32Array(n * 4), I = []
  const o = { p: new THREE.Vector3(), c: new THREE.Color(), m: STOFF, uv: FREI }, M = new THREE.Vector3()
  for (let j = 0, k = 0; j <= NV; j++) for (let i = 0; i <= NU; i++, k++) {
    o.c.setRGB(1, 1, 1); o.m = STOFF; o.uv = FREI; f(i / NU, j / NV, o)
    o.p.toArray(pos, k * 3); o.c.toArray(col, k * 3); mat.set(o.m, k * 4); uv.set(o.uv, k * 2); M.add(o.p)
    if (i && j) I.push(k - W - 1, k - W, k, k - W - 1, k, k - 1)
  }
  if (mitte) M.set(...mitte); else M.divideScalar(n)
  // Umlaufsinn über das Volumen bestimmen, damit keine Fläche nach innen zeigt
  const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3(); let vol = 0
  for (let t = 0; t < I.length; t += 3) { a.fromArray(pos, I[t] * 3).sub(M); b.fromArray(pos, I[t + 1] * 3).sub(M); c.fromArray(pos, I[t + 2] * 3).sub(M); vol += a.dot(b.cross(c)) }
  if (vol < 0) for (let t = 0; t < I.length; t += 3) { const q = I[t + 1]; I[t + 1] = I[t + 2]; I[t + 2] = q }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.BufferAttribute(uv, 2)); g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.setAttribute('fahrer', new THREE.BufferAttribute(mat, 4))
  g.setIndex(I); g.computeVertexNormals()
  // Naht und Pole: gleiche Punkte bekommen dieselbe Normale
  const N = g.attributes.normal, gleich = (k, l) => Math.abs(pos[k * 3] - pos[l * 3]) + Math.abs(pos[k * 3 + 1] - pos[l * 3 + 1]) + Math.abs(pos[k * 3 + 2] - pos[l * 3 + 2]) < 1e-5
  const mitteln = ks => { a.set(0, 0, 0); for (const k of ks) a.add(b.fromBufferAttribute(N, k)); if (a.lengthSq() < 1e-12) a.set(0, 1, 0); a.normalize(); for (const k of ks) N.setXYZ(k, a.x, a.y, a.z) }
  for (let j = 0; j <= NV; j++) {
    const s = j * W
    if (gleich(s, s + (NU >> 1)) && gleich(s, s + (NU >> 2))) mitteln(Array.from({ length: W }, (_, i) => s + i))
    else if (gleich(s, s + NU)) mitteln([s, s + NU])
  }
  return g
}
// Fertige three-Geometrie einfärben und platzieren
export function fest(geo, farbe, m = PLASTIK, pos = [0, 0, 0], rot = [0, 0, 0], sc = [1, 1, 1]) {
  const n = geo.attributes.position.count, c = new THREE.Color(farbe), col = new Float32Array(n * 3), mat = new Float32Array(n * 4), uv = new Float32Array(n * 2)
  for (let i = 0; i < n; i++) { c.toArray(col, i * 3); mat.set(m, i * 4); uv.set(FREI, i * 2) }
  for (const k of Object.keys(geo.attributes)) if (k !== 'position' && k !== 'normal') geo.deleteAttribute(k)
  geo.setAttribute('uv', new THREE.BufferAttribute(uv, 2)); geo.setAttribute('color', new THREE.BufferAttribute(col, 3)); geo.setAttribute('fahrer', new THREE.BufferAttribute(mat, 4))
  if (!geo.index) geo.setIndex(Array.from({ length: n }, (_, i) => i))
  geo.clearGroups()
  return geo.applyMatrix4(new THREE.Matrix4().compose(new THREE.Vector3(...pos), new THREE.Quaternion().setFromEuler(new THREE.Euler(...rot)), new THREE.Vector3(...sc)))
}
export const kasten = (w, h, l, r, ...rest) => fest(new RoundedBoxGeometry(w, h, l, 2, r), ...rest)
const schlauch = (pts, r, farbe, m, zu = false, n = 48) => fest(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts, zu), n, r, 6, zu), farbe, m)

// Querschnitte [y, halbe Breite, Tiefe vorn, Tiefe hinten, Versatz z], dazwischen weich
function profil(R, y, out) {
  let i = 1; while (i < R.length - 1 && y > R[i][0]) i++
  const a = R[i - 1], b = R[i], p = R[i - 2], q = R[i + 1], h = b[0] - a[0], t = klemm((y - a[0]) / h), t2 = t * t, t3 = t2 * t
  for (let c = 1; c < 5; c++) {
    const A = a[c] || 0, B = b[c] || 0, m0 = p ? (B - (p[c] || 0)) / (b[0] - p[0]) * h : B - A, m1 = q ? ((q[c] || 0) - A) / (q[0] - a[0]) * h : B - A
    out[c - 1] = (2 * t3 - 3 * t2 + 1) * A + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * B + (t3 - t2) * m1
  }
  return out
}
const P4 = [0, 0, 0, 0]
function punkt(R, a, y, off, out) { // a = 0 vorn (+z), a = π/2 Seite +x
  const [w, v, h, z] = profil(R, y, P4), s = Math.sin(a), c = Math.cos(a)
  return out.set(S(s, 0.92) * Math.max(0, w) + s * off, y, z + S(c, 0.92) * Math.max(0, c > 0 ? v : h) + c * off)
}
function rohr(R, NU, NV, { dreh = 0, off = () => 0, mal = () => { } } = {}) {
  const y0 = R[0][0], y1 = R.at(-1)[0]
  return flaeche(NU, NV, (u, v, o) => { const a = (u - 0.5) * TAU + dreh, y = y0 + (y1 - y0) * v, h = off(a, y); punkt(R, a, y, h, o.p); mal(a, y, o, h, u) })
}
// Aufgesetzte Platte auf einem Querschnitt: Mitte (a0, y0), halbe Größe (da, dy), Ränder laufen in die Fläche hinein
// mal(o, Winkel, y, s, t) färbt oder bedruckt nach Wunsch weiter
function platte(R, a0, y0, da, dy, hoch, farbe, m, NU = 14, NV = 12, mal = null) {
  const [, , , z] = profil(R, y0, P4)
  return flaeche(NU, NV, (u, v, o) => {
    const s = u * 2 - 1, t = v * 2 - 1, rand = glatt(1, 0.72, Math.abs(s)) * glatt(1, 0.72, Math.abs(t))
    punkt(R, a0 + s * da, y0 + t * dy, -0.004 + (hoch + 0.004) * rand, o.p); o.c.setHex(farbe).multiplyScalar(0.55 + 0.45 * rand); o.m = m; mal?.(o, a0 + s * da, y0 + t * dy, s, t)
  }, [0, y0, z])
}
// Stoff-Falten: Summe schmaler Wülste; zonen = [Anzahl, y von, y bis, Höhe]
function falten(seed, zonen) {
  let q = seed; for (let i = 0; i < 6; i++) q = q * 16807 % 2147483647
  const rnd = () => (q = q * 16807 % 2147483647) / 2147483647
  const F = zonen.flatMap(([n, y0, y1, h]) => Array.from({ length: n }, () => ({ y: y0 + rnd() * (y1 - y0), br: 0.007 + rnd() * 0.009, h: h * 1.35 * (0.55 + rnd() * 0.75), a: rnd() * TAU, weit: 0.5 + rnd() * 1.1, neig: (rnd() - 0.5) * 0.13 })))
  return (a, y) => {
    let h = 0
    for (const f of F) { const d = wrap(a - f.a); if (Math.abs(d) > f.weit) continue; const t = (y - f.y - Math.sin(d) * f.neig) / f.br; if (Math.abs(t) < 2.6) h += f.h * glocke(t) * (1 - (d / f.weit) ** 2) }
    return Math.min(0.0135, h)
  }
}
const faltenLicht = h => 0.66 + Math.min(0.5, h * 62) // Täler dunkel, Grate hell: Tiefe auch in Stilen ohne Relief (Retro)

// ---------- Druck: ein Bild je Fahrer ----------
// Obere Hälfte Trikot (Rücken in der Mitte), unten links Oberschenkel, unten rechts Knie, Ecke unten rechts weiß
// Gezeichnet in 1024er-Einheiten; der eigene Fahrer (fein) bekommt dasselbe Bild doppelt so scharf
function druck(team, nummer, fein) {
  const c = document.createElement('canvas'), K = fein ? 2 : 1; c.width = c.height = 1024 * K
  const g = c.getContext('2d'); g.scale(K, K)
  const hex = (f, k = 1) => '#' + new THREE.Color(f).multiplyScalar(k).getHexString()
  const M = hex(team.main), A = hex(team.accent), D = hex(team.main, 0.35), N = '#16181d', H = hex(team.pants), W = '#f4f5f2'
  const form = (farbe, pts) => { g.fillStyle = farbe; g.beginPath(); pts.forEach((p, i) => g[i ? 'lineTo' : 'moveTo'](...p)); g.closePath(); g.fill() }
  const text = (t, x, y, px, farbe, rand, breit) => { g.font = `italic 900 ${px}px sans-serif`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineJoin = 'round'; if (rand) { g.strokeStyle = rand; g.lineWidth = px * 0.16; g.strokeText(t, x, y, breit) } g.fillStyle = farbe; g.fillText(t, x, y, breit) }
  // Doppelnaht: dunkle Kante, daneben ein heller Faden in Stichen
  const naht = pts => { for (const [v, b, f, stich] of [[0, 2.2, 'rgba(0,0,0,.5)', []], [2.6, 1.1, 'rgba(255,255,255,.42)', [5, 3]], [-2.6, 1.1, 'rgba(255,255,255,.3)', [5, 3]]]) { g.strokeStyle = f; g.lineWidth = b; g.setLineDash(stich); g.beginPath(); pts.forEach((p, i) => g[i ? 'lineTo' : 'moveTo'](p[0] + v, p[1] + v)); g.stroke() } g.setLineDash([]) }
  // Trikot
  g.save(); g.beginPath(); g.rect(0, 0, 1024, 512); g.clip()
  // Grund: Verlauf von dunkel (Bund) nach hell (Schulter)
  const vl = g.createLinearGradient(0, 512, 0, 0); vl.addColorStop(0, hex(team.main, 0.55)); vl.addColorStop(0.55, M); vl.addColorStop(1, hex(team.main, 1.12)); g.fillStyle = vl; g.fillRect(0, 0, 1024, 512)
  let q = 4711; const rnd = () => (q = q * 16807 % 2147483647) / 2147483647
  // Wenige breite Bahnen Ton in Ton, auf beiden Hälften gespiegelt, und ein Punktraster, das vom Bund nach oben ausläuft
  for (let i = 0; i < 9; i++) { const x = 20 + rnd() * 150, y = 150 + i * 42, l = 150 + rnd() * 130, b = 12 + rnd() * 26; g.globalAlpha = 0.14 + rnd() * 0.14; for (const m of [0, 512, 1024]) for (const r of [1, -1]) form(i % 2 ? D : hex(team.main, 1.6), [[m + r * x, y], [m + r * (x + l), y - l * 0.6], [m + r * (x + l + b * 0.5), y - l * 0.6 + b], [m + r * (x + b * 0.5), y + b * 1.6]]) } g.globalAlpha = 1
  g.fillStyle = D; for (let j = 0; j < 14; j++) for (let i = 0; i < 74; i++) { const r = 5.4 * (1 - j / 14); g.beginPath(); g.arc(i * 14 + (j % 2) * 7, 504 - j * 12, r, 0, 7); g.fill() }
  for (const x of [256, 768]) { // Seiten: weiße Bahn, dunkler Keil mit schmalem Streifen, nach oben schmaler
    form(W, [[x - 122, 512], [x + 122, 512], [x + 52, 140], [x - 52, 140]]); form(M, [[x - 98, 512], [x + 98, 512], [x + 40, 146], [x - 40, 146]]); form(A, [[x - 90, 512], [x + 90, 512], [x + 33, 156], [x - 33, 156]]); form(N, [[x - 82, 512], [x + 82, 512], [x + 26, 165], [x - 26, 165]])
    g.fillStyle = 'rgba(255,255,255,.07)'; for (let y = 180; y < 512; y += 11) for (let k = -80; k < 80; k += 11) g.fillRect(x + k, y, 4, 4) // Netzstoff
  }
  for (const x of [0, 512, 1024]) { // Vorder- und Rückseite gleich gebaut
    form(D, [[x - 150, 512], [x + 150, 512], [x + 118, 408], [x, 452], [x - 118, 408]]); form(A, [[x - 122, 410], [x, 454], [x + 122, 410], [x + 118, 392], [x, 436], [x - 118, 392]])
    form(N, [[x - 200, 0], [x + 200, 0], [x + 150, 62], [x, 96], [x - 150, 62]]); form(A, [[x - 150, 62], [x, 96], [x + 150, 62], [x + 147, 72], [x, 107], [x - 147, 72]])
  }
  text(String(nummer), 512, 264, 180, W, N, 240); text('SPIELWERK', 512, 376, 32, W, null, 220) // oben sitzt die Strebe vom Nackenschutz
  for (const x of [0, 1024]) { text('MX', x, 170, 74, W, N); text(String(nummer), x, 290, 120, A, N, 170); text('RACING', x, 372, 30, W) }
  for (const [x, r] of [[150, 1], [362, -1], [662, 1], [874, -1]]) naht([[x, 512], [x + r * 36, 150], [x + r * 30, 40]])
  naht([[0, 500], [1024, 500]])
  g.restore()
  // Oberschenkel: Knie oben im Bild, vorn = Mitte
  g.fillStyle = H; g.fillRect(0, 512, 1024, 512)
  form(M, [[150, 512], [362, 512], [330, 700], [256, 760], [182, 700]]); form(A, [[182, 700], [256, 760], [330, 700], [327, 716], [256, 778], [185, 716]])
  for (const [x, r] of [[128, -1], [384, 1]]) { form(A, [[x - 30, 512], [x + 30, 512], [x + 18, 952], [x - 18, 952]]); form(M, [[x - 22, 512], [x + 22, 512], [x + 11, 952], [x - 11, 952]]); g.save(); g.translate(x, 700); g.rotate(r * Math.PI / 2); text('MX TRACK', 0, 0, 34, W, null, 220); g.restore() }
  for (let y = 520; y < 610; y += 13) { g.fillStyle = 'rgba(0,0,0,.42)'; g.fillRect(176, y, 160, 6); g.fillStyle = 'rgba(255,255,255,.13)'; g.fillRect(176, y + 6, 160, 3) } // Dehnfalten über dem Knie
  for (const x of [172, 340]) naht([[x, 512], [x + (x < 256 ? 22 : -22), 700], [x, 990]])
  // Knie und Schienbein-Ansatz
  form(M, [[660, 512], [876, 512], [850, 1000], [686, 1000]]); form(N, [[690, 700], [846, 700], [826, 960], [710, 960]]); g.strokeStyle = A; g.lineWidth = 7; g.strokeRect(700, 712, 136, 236)
  // Hosenbund rundum (x 0 … 940, Rücken in der Mitte): Sattel mit Schriftzug, Seiten in Teamfarbe, Dehnfalten über dem Steiß
  g.save(); g.beginPath(); g.rect(0, 954, 942, 70); g.clip(); g.fillStyle = H; g.fillRect(0, 954, 942, 70)
  for (const x of [235, 705]) { form(A, [[x - 74, 954], [x + 74, 954], [x + 50, 1024], [x - 50, 1024]]); form(M, [[x - 66, 954], [x + 66, 954], [x + 42, 1024], [x - 42, 1024]]) }
  form(N, [[318, 954], [622, 954], [594, 990], [346, 990]]); form(A, [[346, 990], [594, 990], [592, 993], [348, 993]]); text('SPIELWERK', 470, 973, 25, W, null, 210)
  for (let y = 997; y < 1022; y += 6) { g.fillStyle = 'rgba(0,0,0,.35)'; g.fillRect(372, y, 196, 2.5); g.fillStyle = 'rgba(255,255,255,.14)'; g.fillRect(372, y + 2.5, 196, 1.5) }
  g.restore()
  g.fillStyle = '#fff'; g.fillRect(960, 960, 64, 64)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t
}
function helmDruck(team, nummer, fein) {
  const c = document.createElement('canvas'), K = fein ? 2 : 1; c.width = 1024 * K; c.height = 512 * K
  const g = c.getContext('2d'); g.scale(K, K)
  const hex = (f, k = 1) => '#' + new THREE.Color(f).multiplyScalar(k).getHexString()
  const zweit = team.main === team.helmet ? team.accent : team.main, F = hex(team.helmet), Z = hex(zweit), A = hex(team.accent), N = '#16181d'
  const bogen = (farbe, x, r, pts) => { g.fillStyle = farbe; g.beginPath(); pts.forEach(([px, py, qx, qy], i) => i ? g.quadraticCurveTo(x + r * qx, qy, x + r * px, py) : g.moveTo(x + r * px, py)); g.closePath(); g.fill() }
  g.fillStyle = F; g.fillRect(0, 0, 1024, 512)
  for (const [x, r] of [[256, -1], [768, 1]]) { // je Seite: Schwünge von der Stirn nach hinten unten
    bogen(N, x, r, [[-150, 90], [190, 250, 30, 90], [230, 420, 230, 330], [90, 300, 170, 330], [-150, 90, -20, 250]])
    bogen(Z, x, r, [[-140, 100], [180, 270, 30, 110], [205, 400, 210, 330], [80, 280, 150, 310], [-140, 100, -10, 230]])
    bogen(A, x, r, [[-120, 250], [70, 350, -20, 270], [150, 500, 140, 420], [20, 400, 90, 420], [-120, 250, -60, 370]])
    g.fillStyle = team.helmet === 0xf6f2de ? N : '#fff'; g.strokeStyle = N; g.lineWidth = 10; g.lineJoin = 'round'; g.font = 'italic 900 74px sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'
    g.strokeStyle = team.helmet === 0xf6f2de ? '#fff' : N; g.strokeText(String(nummer), x + r * 52, 408); g.fillText(String(nummer), x + r * 52, 408) // unter dem Brillenband
  }
  g.fillStyle = N; g.fillRect(0, 0, 1024, 26); g.fillStyle = A; g.fillRect(0, 26, 1024, 8)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t
}

// ---------- Rumpf ----------
const TRIKOT = [[0.045, 0.148, 0.098, 0.1], [0.075, 0.158, 0.108, 0.11], [0.11, 0.169, 0.121, 0.119], [0.16, 0.166, 0.119, 0.117], [0.23, 0.167, 0.119, 0.123], [0.31, 0.181, 0.125, 0.131], [0.38, 0.196, 0.125, 0.131], [0.435, 0.203, 0.114, 0.123], [0.475, 0.183, 0.098, 0.109], [0.505, 0.138, 0.082, 0.096], [0.53, 0.092, 0.072, 0.082], [0.56, 0.07, 0.064, 0.072]]
const BECKEN = [[-0.112, 0.002, 0.002, 0.002], [-0.106, 0.07, 0.06, 0.068], [-0.085, 0.128, 0.1, 0.112], [-0.045, 0.16, 0.124, 0.136], [0.01, 0.168, 0.127, 0.136], [0.05, 0.164, 0.12, 0.124], [0.088, 0.158, 0.111, 0.113]]
function rumpf(team, bild, fein) {
  const F = falten(91, [[16, 0.09, 0.19, 0.006], [9, 0.2, 0.34, 0.0032], [12, 0.33, 0.46, 0.0048]]), B = falten(57, [[14, -0.08, 0.06, 0.0042]])
  const teile = [
    rohr(TRIKOT, fein ? 112 : 48, fein ? 120 : 48, { dreh: Math.PI, off: (a, y) => Math.min(team.schutz ? 0.0095 : 1, F(a, y)) * glatt(0.05, 0.09, y) * glatt(0.53, 0.46, y), mal(a, y, o, h, u) {
      o.uv = [u, 0.502 + 0.497 * klemm((y - 0.045) / 0.515)]; o.c.multiplyScalar(faltenLicht(h) * (0.62 + 0.38 * glatt(0.08, 0.13, y)))
    } }),
    rohr(BECKEN, fein ? 72 : 30, fein ? 60 : 24, { dreh: Math.PI, off: B, mal(a, y, o, h, u) { o.uv = [0.001 + u * 0.916, (2 + 66 * klemm((y + 0.112) / 0.2)) / 1024]; o.c.multiplyScalar(Math.min(1, faltenLicht(h) + 0.12)); o.m = HOSE } }),
    rohr([[0.062, 0.161, 0.116, 0.119], [0.066, 0.165, 0.12, 0.123], [0.092, 0.163, 0.118, 0.121], [0.096, 0.157, 0.112, 0.115]], 36, 6, { mal(a, y, o) { o.c.setHex(SCHWARZ); o.m = GUMMI } }), // Bund
    kasten(0.05, 0.026, 0.014, 0.004, 0xaab0b8, METALL, [0, 0.079, 0.121]),
    fest(new THREE.CylinderGeometry(0.056, 0.062, 0.13, 20), SCHWARZ, STOFF, [0, 0.565, 0.008]),
    // Nackenschutz: gepolsterter Ring, hinten Strebe, vorn zwei Stützen
    flaeche(fein ? 56 : 32, 12, (u, v, o) => {
      const a = u * TAU, b = v * TAU, s = Math.sin(a), k = Math.cos(a), r = 0.027 * S(Math.cos(b), 0.7)
      o.p.set(s * (0.121 + r), 0.505 + 0.015 * S(Math.sin(b), 0.7) + 0.018 * s * s + (k < 0 ? 0.012 * k * k : 0), 0.004 + k * ((k > 0 ? 0.112 : 0.118) + r))
      const streif = Math.sin(b) > 0.3 && Math.abs(k) > 0.55; o.c.setHex(streif ? team.accent : SCHWARZ).multiplyScalar(streif ? 0.9 : 1); o.m = streif ? PLASTIK : GUMMI
    }),
    kasten(0.058, 0.125, 0.02, 0.008, SCHWARZ, PLASTIK, [0, 0.452, -0.127], [-0.12, 0, 0]),
    ...[-1, 1].map(s => kasten(0.036, 0.085, 0.018, 0.007, SCHWARZ, PLASTIK, [s * 0.052, 0.462, 0.107], [-0.25, 0, 0])),
  ]
  const dunkel = new THREE.Color(team.main).multiplyScalar(0.8)
  for (const s of [-1, 1]) teile.push(fest(new THREE.SphereGeometry(1, fein ? 28 : 16, fein ? 20 : 12), dunkel, STOFF, [s * 0.172, 0.446, -0.002], [0, 0, 0], [0.092, 0.084, 0.092]))
  if (team.schutz) { // Brust- und Rückenpanzer (hinten mit dem Trikot-Druck, die Nummer bleibt lesbar), Schulterkappen
    const N = fein ? 1 : 0.6, z = n => Math.round(n * N)
    teile.push(
      platte(TRIKOT, 0, 0.325, 0.98, 0.135, 0.017, WEISS, PLASTIK, z(48), z(40), (o, a, y, s, t) => { if (Math.abs(s) > 0.62) o.c.setHex(Math.abs(s) < 0.7 ? team.accent : SCHWARZ) }),
      platte(TRIKOT, 0, 0.375, 0.52, 0.06, 0.024, team.main, PLASTIK, z(30), z(20)),
      ...[0.215, 0.243, 0.271].map(y => platte(TRIKOT, 0, y, 0.42, 0.0085, 0.022, SCHWARZ, GUMMI, z(24), 6)),
      platte(TRIKOT, Math.PI, 0.285, 0.95, 0.165, 0.015, WEISS, PLASTIK, z(56), z(48), (o, a, y) => { o.uv = [klemm(a / TAU), 0.502 + 0.497 * klemm((y - 0.045) / 0.515)] }),
      ...[-1, 1].flatMap(s => [
        fest(new THREE.SphereGeometry(1, z(32), z(18), 0, TAU, 0, Math.PI * 0.45), SCHWARZ, PLASTIK, [s * 0.18, 0.456, -0.002], [0, 0, -s * 0.62], [0.098, 0.092, 0.1]),
        fest(new THREE.SphereGeometry(1, z(28), z(12), 0, TAU, 0, Math.PI * 0.25), team.main, PLASTIK, [s * 0.182, 0.46, -0.002], [0, 0, -s * 0.62], [0.1, 0.094, 0.102]),
      ]))
  }
  return netz(teile, bild)
}
// Ellbogenschützer am Unterarm (Achse +y ab Ellbogen), sitzt außen und oben
const ARM = [[-0.01, 0.06, 0.057, 0.057], [0.06, 0.064, 0.061, 0.061], [0.15, 0.056, 0.053, 0.053], [0.22, 0.05, 0.047, 0.047]] // knapp über dem Ärmel (ausruestung.js UNTEN)
function ellbogen(s, team, fein) {
  const a = Math.atan2(s * 0.9, -0.45), N = fein ? 1 : 0.6
  return netz([platte(ARM, a, 0.075, 1.05, 0.072, 0.012, SCHWARZ, GUMMI, Math.round(30 * N), Math.round(28 * N)), platte(ARM, a, 0.07, 0.72, 0.052, 0.017, WEISS, PLASTIK, Math.round(28 * N), Math.round(26 * N), (o, w, y, p, q) => { if (q > 0.35) o.c.setHex(q < 0.5 ? team.accent : team.main) })])
}

// ---------- Kopf ----------
const HY = 0.052, SEITE = Math.PI / 2 * 1.84
function schale(a, th, off, out) { // Helmschale: a rundum (0 = vorn), th = Winkel vom Scheitel
  const oben = th <= Math.PI / 2, k = oben ? 0 : th / (Math.PI / 2) - 1, r = oben ? Math.sin(th) : 1 - 0.2 * k * k, h = oben ? Math.cos(th) : -k, s = Math.sin(a), c = Math.cos(a)
  const grat = 0.0045 * glocke((Math.abs(s * r * 0.128) - 0.046) / 0.011) * glatt(0.25, 0.6, h) * glatt(0.35, -0.05, c * r) // zwei Rippen am Hinterkopf
  const d = off + grat
  return out.set(s * (0.128 * r + d), HY + h * 0.137 + Math.max(0, h) * d, c * ((c > 0 ? 0.138 : 0.157) * r + d))
}
const rand = a => 1.3 + (SEITE - 1.3) * glatt(0.95, 1.32, Math.abs(wrap(a))) // vorn endet die Schale an der Stirn: Platz für die Brille
function linse(ph, t, vor, out) { return out.set(0.104 * Math.sin(ph), 0.04 + 0.039 * t + (t < 0 ? -t * 0.013 * glocke(ph / 0.22) : 0), 0.047 + 0.113 * Math.cos(ph) - 0.007 * t * t + vor) }
// Vollvisier: verspiegelte Scheibe von der Stirn bis zum Kinnbügel, Dichtung ringsum, Drehpunkte an den Schläfen. Kein Gesicht zu sehen.
function vollvisier(team, z) {
  const A = 1.3, ort = (x, t, vor, out) => { const a = x * A, h = 0.5 + t * 0.5 * (1 - 0.42 * x ** 4); schale(a, 1.06 + h * 1.27, 0.005 + vor, out); out.z += 0.05 * h ** 1.6 * Math.max(0, Math.cos(a)) ** 2; return out } // x, t je −1…1
  const rahmen = Array.from({ length: 64 }, (_, i) => { const w = i / 64 * TAU; return ort(S(Math.cos(w), 0.4), S(Math.sin(w), 0.4), 0.0005, new THREE.Vector3()) })
  const blau = new THREE.Color(0x2f62ff), lila = new THREE.Color(0x9a45e8), gold = new THREE.Color(0xffa338), p = new THREE.Vector3()
  return [
    flaeche(z(64), z(28), (u, v, o) => { ort(u * 2 - 1, v * 2 - 1, 0, o.p); o.c.copy(blau).lerp(lila, glatt(0.1, 0.55, v)).lerp(gold, glatt(0.5, 1, v)); o.m = GLAS }, [0, 0.04, -0.05]),
    schlauch(rahmen, 0.0036, SCHWARZ, GUMMI, true, z(140)),
    ...[-1, 1].flatMap(s => { ort(s * 1.03, 0, 0.002, p); return [
      fest(new THREE.CylinderGeometry(0.021, 0.024, 0.012, 24), SCHWARZ, PLASTIK, [p.x, p.y, p.z], [0, 0, -s * Math.PI / 2]), fest(new THREE.CylinderGeometry(0.009, 0.009, 0.015, 16), team.accent, METALL, [p.x, p.y, p.z], [0, 0, -s * Math.PI / 2])] }),
  ]
}
function kopf(team, nummer, fein) {
  const V = () => new THREE.Vector3(), zweit = team.main === team.helmet ? team.accent : team.main, N = fein ? 1 : 0.55, z = n => Math.max(6, Math.round(n * N))
  const helm = netz([flaeche(z(84), z(48), (u, v, o) => {
    const a = (u - 0.5) * TAU, th = rand(a) * (1 - v); schale(a, th, 0, o.p); o.uv = [u, 1 - th / SEITE]; o.m = LACK
  })], helmDruck(team, nummer, fein))
  const rahmen = (n, k, vor) => Array.from({ length: n }, (_, i) => { const w = i / n * TAU; return linse(1.02 * k * S(Math.cos(w), 0.55), k * S(Math.sin(w), 0.6), vor, V()) })
  const teile = [
    schlauch(Array.from({ length: 64 }, (_, i) => { const a = i / 64 * TAU; return schale(a, rand(a), -0.001, V()) }), 0.0048, SCHWARZ, GUMMI, true, z(128)), // Kantengummi
    fest(new THREE.SphereGeometry(1, 24, 16), 0x0d0e10, STOFF, [0, 0.044, 0], [0, 0, 0], [0.115, 0.124, 0.124]), // Polster innen
    // Kinnbügel
    flaeche(z(24), z(60), (u, v, o) => {
      const ph = (v * 2 - 1) * 1.5, b = u * TAU, sp = Math.sin(ph), cp = Math.cos(ph), nx = sp / 0.112, nz = cp / 0.2, nl = Math.hypot(nx, nz), sb = Math.sin(b), cb = Math.cos(b)
      const dick = 0.016 * S(cb, 0.6) - 0.022 * Math.max(0, -sb) ** 1.5 - 0.006 * Math.max(0, sb), nase = 0.012 * glocke(ph / 0.28) * glatt(-0.9, 0.2, sb)
      o.p.set(0.112 * sp + nx / nl * dick, -0.056 + 0.006 * Math.abs(sp) + (0.044 + 0.009 * Math.abs(sp)) * S(sb, 0.65), 0.2 * cp + nz / nl * dick + nase)
      const aussen = cb > 0, unten = sb < -0.45, blitz = Math.abs(ph) > 0.5 && sb > -0.45 && sb < 0.25 - (Math.abs(ph) - 0.5) * 0.4
      o.c.setHex(!aussen || unten ? SCHWARZ : blitz ? zweit : team.helmet); o.m = !aussen || unten ? GUMMI : LACK
    }),
    // Mundgitter und seitliche Lufteinlässe
    kasten(0.054, 0.036, 0.024, 0.008, 0x0b0c0e, GUMMI, [0, -0.052, 0.219]),
    ...[-1, 0, 1].map(k => kasten(0.058, 0.0045, 0.012, 0.002, zweit, PLASTIK, [0, -0.052 + k * 0.0115, 0.227])),
    ...[-1, 1].flatMap(s => [0, 1].map(k => fest(new THREE.SphereGeometry(1, 12, 8), 0x0b0c0e, GUMMI, [s * (0.078 + k * 0.02), -0.05, 0.158 - k * 0.034], [0, s * (0.72 + k * 0.2), 0], [0.013, 0.0085, 0.006]))),
    // Schirm: gewölbt, vorn dünn auslaufend, unten schwarz
    flaeche(z(40), z(20), (u, v, o) => {
      const b = u * TAU, t = S(Math.cos(b), 0.7), dick = 0.0048 * S(Math.sin(b), 0.6) * Math.sqrt(1 - v ** 12), z0 = 0.075 * (1 - t * t) + 0.008, z1 = 0.24 - 0.035 * t * t
      o.p.set(0.102 * t * (1 - 0.1 * v * v), 0.164 - 0.031 * t * t + 0.016 * v - 0.026 * v * v + 0.006 * glocke(t / 0.28) * glatt(0, 0.25, v) + dick, z0 + (z1 - z0) * v)
      const an = Math.abs(t); o.c.setHex(Math.sin(b) < 0 ? SCHWARZ : an < 0.3 ? team.helmet : an < 0.4 ? team.accent : an < 0.86 ? zweit : SCHWARZ); o.m = Math.sin(b) < 0 ? GUMMI : LACK
    }),
    ...[-1, 1].map(s => fest(new THREE.CylinderGeometry(0.0115, 0.013, 0.009, 14), 0xaab0b8, METALL, [s * 0.117, 0.118, 0.018], [0, 0, -s * 1.15])),
    // Vollvisier (team.visier) oder Brille: verspiegeltes Glas, Rahmen, Schaumstoff, Band rund um den Helm
    ...(team.visier ? vollvisier(team, z) : [flaeche(z(44), 8, (u, v, o) => { const w = u * TAU, k = 1 - v; linse(1.02 * k * S(Math.cos(w), 0.55), k * S(Math.sin(w), 0.6), 0, o.p); o.c.setHex(0xff8a24).lerp(new THREE.Color(0xc02f8a), glatt(-0.03, 0.04, o.p.y - 0.04) * 0.55); o.m = GLAS }, [0, 0.04, 0]),
    schlauch(rahmen(48, 1.03, 0.001), 0.0085, SCHWARZ, PLASTIK, true, z(96)), schlauch(rahmen(48, 1.12, -0.002), 0.0045, team.accent, PLASTIK, true, z(96)), schlauch(rahmen(48, 1, -0.014), 0.013, 0x121316, STOFF, true, z(80)),
    flaeche(z(72), 6, (u, v, o) => {
      const t = v * 2 - 1, a = 1.02 + u * (TAU - 2.04); schale(a, Math.PI / 2 * (1.09 - t * 0.15), 0.0035 * Math.sqrt(1 - t ** 6) - 0.0005, o.p)
      o.c.setHex(Math.abs(t) > 0.6 ? SCHWARZ : team.accent); o.m = STOFF
    }, [0, HY, 0])]),
  ]
  return [helm, netz(teile)]
}

// ---------- Beine ----------
// Achse +y von der Hüfte zum Knie bzw. vom Knie zum Knöchel, +z = vorn, außen = lokal −s·x (bike.js place)
const OBEN = [[-0.04, 0.03, 0.03, 0.03], [-0.02, 0.074, 0.074, 0.07], [0.02, 0.091, 0.096, 0.09], [0.09, 0.098, 0.106, 0.1], [0.2, 0.092, 0.1, 0.092], [0.3, 0.083, 0.091, 0.079], [0.38, 0.077, 0.086, 0.069], [0.43, 0.073, 0.083, 0.06], [0.465, 0.06, 0.068, 0.048], [0.485, 0.012, 0.014, 0.01]]
const KNIE = [[-0.062, 0.004, 0.004, 0.004], [-0.052, 0.04, 0.05, 0.03], [-0.03, 0.062, 0.08, 0.048], [0, 0.072, 0.096, 0.06], [0.045, 0.071, 0.092, 0.066], [0.1, 0.067, 0.08, 0.068], [0.15, 0.062, 0.072, 0.064]]
const SCHAFT = [[0.118, 0.066, 0.076, 0.07], [0.124, 0.075, 0.086, 0.081], [0.15, 0.075, 0.084, 0.081], [0.21, 0.071, 0.077, 0.08], [0.28, 0.063, 0.069, 0.074], [0.34, 0.055, 0.063, 0.066], [0.39, 0.051, 0.063, 0.061], [0.43, 0.049, 0.064, 0.059], [0.465, 0.04, 0.05, 0.045]]
function schenkel(s, team, bild, fein) {
  const F = falten(s > 0 ? 23 : 41, [[13, 0, 0.12, 0.0062], [9, 0.12, 0.3, 0.0034], [6, 0.36, 0.45, 0.004]])
  return netz([rohr(OBEN, fein ? 68 : 28, fein ? 104 : 38, { off: F, mal(a, y, o, h, u) { o.uv = [0.004 + u * 0.492, 0.07 + 0.427 * klemm((y + 0.04) / 0.525)]; o.c.multiplyScalar(faltenLicht(h) + 0.1); o.m = HOSE } })], bild)
}
function schienbein(s, team, bild, fein) {
  const F = falten(s > 0 ? 67 : 83, [[9, 0.03, 0.13, 0.005]]), aussen = -s * Math.PI / 2, teile = [
    rohr(KNIE, fein ? 60 : 26, fein ? 60 : 24, { off: F, mal(a, y, o, h, u) { o.uv = [0.53 + u * 0.44, 0.07 + 0.427 * klemm((y + 0.062) / 0.212)]; o.c.multiplyScalar(faltenLicht(h) + 0.12); o.m = HOSE } }),
    // Stiefelschaft: hell, innen Gummi gegen den heißen Motor
    rohr(SCHAFT, fein ? 48 : 26, fein ? 44 : 22, { off: (a, y) => 0.0016 * glatt(0.3, 0.6, Math.sin(y * 150)) * glatt(-0.2, -0.6, Math.cos(a)), mal(a, y, o) {
      const innen = Math.sin(a) * s > 0.5 && y > 0.16; o.c.setHex(innen || y < 0.134 || y > 0.4 ? SCHWARZ : WEISS); o.m = innen || y > 0.4 ? GUMMI : STIEFEL
    } }),
    platte(SCHAFT, 0, 0.255, 0.95, 0.112, 0.0085, WEISS, STIEFEL), platte(SCHAFT, 0, 0.235, 0.5, 0.07, 0.0125, team.main, PLASTIK), platte(SCHAFT, 0, 0.392, 0.8, 0.03, 0.007, SCHWARZ, GUMMI),
    platte(SCHAFT, Math.PI, 0.3, 0.6, 0.09, 0.006, team.accent, PLASTIK),
  ], p = new THREE.Vector3()
  for (const y of [0.175, 0.25, 0.325]) {
    punkt(SCHAFT, aussen, y, 0.011, p)
    teile.push(platte(SCHAFT, aussen, y, 1.25, 0.0125, 0.01, SCHWARZ, GUMMI, 18, 5), kasten(0.01, 0.024, 0.04, 0.003, 0xb4bac2, METALL, [p.x, y, p.z + 0.012]), kasten(0.012, 0.012, 0.052, 0.003, team.accent, PLASTIK, [p.x, y, p.z - 0.008]))
  }
  return netz(teile, bild)
}
// Fuß: Ursprung = Knöchel, +z = Spitze, +y = oben, außen = s·x. [z, halbe Breite, Oberkante]
const FUSS = [[-0.098, 0, -0.045], [-0.09, 0.026, -0.012], [-0.066, 0.041, 0.03], [-0.01, 0.047, 0.048], [0.045, 0.048, 0.024], [0.09, 0.05, 0], [0.135, 0.049, -0.018], [0.17, 0.039, -0.03], [0.186, 0.02, -0.042], [0.192, 0, -0.05]]
function fuss(s, team, fein) {
  const laengs = (z, c) => { let i = 1; while (i < FUSS.length - 1 && z > FUSS[i][0]) i++; const a = FUSS[i - 1], b = FUSS[i], t = glatt(a[0], b[0], z); return a[c] + (b[c] - a[c]) * t }
  const huelle = (NU, NV, oben, unten, mehr, mal) => flaeche(NU, NV, (u, v, o) => {
    const a = u * TAU, z = FUSS[0][0] + (FUSS.at(-1)[0] - FUSS[0][0]) * v, w = laengs(z, 1), k = glatt(0, 0.02, w), top = oben ?? laengs(z, 2), m = oben == null ? Math.min(-0.045, (top + unten) / 2) : (top + unten) / 2, c = Math.cos(a)
    o.p.set(S(Math.sin(a), 0.75) * (w + mehr * k), m + (c > 0 ? top - m : m - unten) * S(c, 0.75) * k, z * (1 + mehr)); mal(o, a, z)
  })
  return netz([
    huelle(fein ? 32 : 20, fein ? 44 : 24, null, -0.074, 0, (o, a, z) => { const spitze = z > 0.128, innen = Math.sin(a) * s < -0.6; o.c.setHex(spitze || innen || (z > 0.02 && z < 0.036) ? SCHWARZ : WEISS); o.m = spitze || innen ? GUMMI : STIEFEL }),
    huelle(28, 28, -0.066, -0.09, 0.005, o => { o.c.setHex(SCHWARZ); o.m = GUMMI }), // Sohle
    fest(new THREE.SphereGeometry(1, 18, 12), SCHWARZ, GUMMI, [0, 0.004, -0.004], [0, 0, 0], [0.051, 0.05, 0.063]),
    fest(new THREE.TorusGeometry(0.05, 0.006, 6, 18, Math.PI), SCHWARZ, GUMMI, [0, -0.022, 0.05], [0, 0, 0], [1.02, 1, 2]),
    kasten(0.009, 0.022, 0.034, 0.003, 0xb4bac2, METALL, [s * 0.053, -0.01, 0.05]), kasten(0.01, 0.026, 0.075, 0.003, team.main, PLASTIK, [s * 0.046, -0.045, 0.095]),
  ])
}

/** Alle Körperteile für buildRider (bike.js): { rumpf, kopf: [Mesh], schenkel(s), schienbein(s), fuss(s) }. fein = eigener Fahrer. */
export function fahrerKoerper(team, nummer, fein) {
  const bild = druck(team, nummer, fein)
  return { rumpf: rumpf(team, bild, fein), kopf: kopf(team, nummer, fein), schenkel: s => schenkel(s, team, bild, fein), schienbein: s => schienbein(s, team, bild, fein), fuss: s => fuss(s, team, fein), ellbogen: team.schutz ? s => ellbogen(s, team, fein) : null }
}
