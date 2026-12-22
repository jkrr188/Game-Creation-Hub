// Teilchen für Schuss-Effekte: Staub und Rauch (weiche Bilder, beleuchtet), Funken (Striche entlang der Flugbahn), Brocken.
// Alles liegt in festen Zahlenfeldern (Ringspeicher), je Art ein Instanz-Mesh = ein Draw-Call. Ein Schuss legt nichts neu an.
import * as THREE from 'three/webgpu'
import { attribute, cameraViewMatrix, positionView, smoothstep, texture, uv, vec3, vec4 } from 'three/tsl'
import { PREFS } from '../prefs.js'

// Vier Rauchbilder in einem: Kreis mit Wolken-Rauschen, Rand ausgefranst
let rauchTex = null
function rauchBild() {
  if (rauchTex) return rauchTex
  const N = 256, h = N / 2, c = document.createElement('canvas'); c.width = c.height = N
  const g = c.getContext('2d'), im = g.createImageData(N, N); let s = 4711; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  const G = 32, gitter = Array.from({ length: G * G }, rnd), w = t => t * t * (3 - 2 * t)
  const rausch = (x, y) => { const i = Math.floor(x), j = Math.floor(y), u = w(x - i), v = w(y - j), at = (a, b) => gitter[((a % G) + G) % G + (((b % G) + G) % G) * G]; return (at(i, j) * (1 - u) + at(i + 1, j) * u) * (1 - v) + (at(i, j + 1) * (1 - u) + at(i + 1, j + 1) * u) * v }
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const qx = x < h ? 0 : 1, qy = y < h ? 0 : 1, u = (x % h) / h * 2 - 1, v = (y % h) / h * 2 - 1, o = qx * 7.3 + qy * 13.1
    const n = rausch(u * 2.2 + 5 + o, v * 2.2 + 5 - o) * 0.5 + rausch(u * 4.7 + 9 + o, v * 4.7 + 3) * 0.3 + rausch(u * 10 + 2, v * 10 + 8 + o) * 0.2
    const r = Math.hypot(u, v) + (n - 0.5) * 0.7, a = Math.max(0, Math.min(1, (0.88 - r) / 0.62)), i = (y * N + x) * 4
    const l = 190 + 65 * n; im.data[i] = im.data[i + 1] = im.data[i + 2] = l; im.data[i + 3] = 255 * a * a * (0.45 + n * 0.75) * Math.min(1, Math.max(0, (1 - Math.hypot(u, v)) * 6))
  }
  g.putImageData(im, 0, 0)
  rauchTex = new THREE.CanvasTexture(c); rauchTex.colorSpace = THREE.SRGBColorSpace; return rauchTex
}

const NR = 260, NF = 260, NB = 260, NG = 60
export function createTeilchen(root, camera, rnd) {
  const M = new THREE.Matrix4(), P = new THREE.Vector3(), Q = new THREE.Quaternion(), Q2 = new THREE.Quaternion(), S = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1), A = new THREE.Vector3(), C = new THREE.Color(), E = new THREE.Euler()
  const dichte = n => { const x = n * Math.max(0, +PREFS.particles || 0); return Math.floor(x) + (rnd() < x % 1 ? 1 : 0) }
  // Felder je Teilchen: 0–2 Ort, 3–5 Tempo, 6 Alter, 7 Dauer, 8 Größe, 9 Wachstum, 10 Schwere, 11 Bremse, 12 Drehung, 13 Drehtempo, 14–16 Farbe, 17 Deckkraft, 18 Bild, 19 Boden
  const K = 20
  const pool = n => ({ n, d: new Float32Array(n * K).fill(0), i: 0, lebt: 0 })
  const rauch = pool(NR), funken = pool(NF), brocken = pool(NB), glut = pool(NG)
  for (const p of [rauch, funken, brocken, glut]) for (let i = 0; i < p.n; i++) p.d[i * K + 6] = 1 // Alter ≥ Dauer 0 = frei
  // ---------- Meshes ----------
  const gR = new THREE.PlaneGeometry(1, 1), aA = new THREE.InstancedBufferAttribute(new Float32Array(NR), 1), aB = new THREE.InstancedBufferAttribute(new Float32Array(NR * 2), 2)
  aA.setUsage(THREE.DynamicDrawUsage); aB.setUsage(THREE.DynamicDrawUsage); gR.setAttribute('tA', aA); gR.setAttribute('tB', aB)
  // Licht wie von oben auf eine Kugel: Staub ist mittags hell, im Abend warm, nachts dunkel
  const mR = new THREE.MeshStandardNodeMaterial({ color: 0xffffff, roughness: 1, metalness: 0, transparent: true, depthWrite: false })
  const t = texture(rauchBild(), uv().mul(0.5).add(attribute('tB', 'vec2')))
  mR.colorNode = vec4(t.rgb, 1); mR.opacityNode = t.a.mul(attribute('tA', 'float')).mul(smoothstep(0.12, 0.8, positionView.z.negate()))
  mR.normalNode = cameraViewMatrix.mul(vec4(0, 1, 0, 0)).xyz.add(vec3(0, 0, 0.55)).normalize()
  const mk = (g, m, n, name) => { const x = new THREE.InstancedMesh(g, m, n); x.count = 0; x.frustumCulled = false; x.castShadow = x.receiveShadow = false; x.name = name; x.setColorAt(0, C.set(0xffffff)); x.instanceMatrix.setUsage(THREE.DynamicDrawUsage); x.instanceColor.setUsage(THREE.DynamicDrawUsage); root.add(x); return x }
  const mRauch = mk(gR, mR, NR, 'schuss-rauch'); mRauch.renderOrder = 3; mRauch.userData.ownMat = true
  const mFunken = mk(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false, fog: false }), NF, 'schuss-funken'); mFunken.renderOrder = 4; mFunken.userData.ownMat = true
  const gB = new THREE.IcosahedronGeometry(0.62, 0), pb = gB.attributes.position; for (let i = 0; i < pb.count; i++) { const h = Math.sin(pb.getX(i) * 91 + pb.getY(i) * 47 + pb.getZ(i) * 13); pb.setXYZ(i, pb.getX(i) * (0.75 + h * 0.3), pb.getY(i) * (0.5 + h * 0.2), pb.getZ(i) * (0.9 - h * 0.25)) } gB.computeVertexNormals()
  const mBrocken = mk(gB, new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.9, metalness: 0, flatShading: true }), NB, 'schuss-brocken'); mBrocken.userData.ownMat = true
  // Glut (Feuerbälle): gleiche Wolkenbilder, additiv und selbst leuchtend, Farbe läuft von Weißgelb nach Dunkelrot
  const gG = new THREE.PlaneGeometry(1, 1), gA = new THREE.InstancedBufferAttribute(new Float32Array(NG), 1), gQ = new THREE.InstancedBufferAttribute(new Float32Array(NG * 2), 2)
  gA.setUsage(THREE.DynamicDrawUsage); gQ.setUsage(THREE.DynamicDrawUsage); gG.setAttribute('tA', gA); gG.setAttribute('tB', gQ)
  const mG = new THREE.MeshBasicNodeMaterial({ color: 0xffffff, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false, fog: false }), tg = texture(rauchBild(), uv().mul(0.5).add(attribute('tB', 'vec2')))
  mG.opacityNode = tg.a.mul(attribute('tA', 'float')).mul(smoothstep(0.12, 0.8, positionView.z.negate()))
  const mGlut = mk(gG, mG, NG, 'schuss-glut'); mGlut.renderOrder = 4; mGlut.userData.ownMat = true
  // ---------- Erzeugen: Richtung n mit Streuung ----------
  function neu(p) { const i = p.i; p.i = (i + 1) % p.n; p.lebt = Math.max(p.lebt, 1); return i * K }
  function setze(p, o, x, y, z, vx, vy, vz, dauer, gr, wachs, schwere, bremse, farbe, deck, boden) {
    const d = p.d; d[o] = x; d[o + 1] = y; d[o + 2] = z; d[o + 3] = vx; d[o + 4] = vy; d[o + 5] = vz; d[o + 6] = 0; d[o + 7] = dauer; d[o + 8] = gr; d[o + 9] = wachs; d[o + 10] = schwere; d[o + 11] = bremse
    d[o + 12] = rnd() * 6.28; d[o + 13] = (rnd() - 0.5) * 2; C.setHex(farbe); const h = 0.85 + rnd() * 0.3; d[o + 14] = C.r * h; d[o + 15] = C.g * h; d[o + 16] = C.b * h; d[o + 17] = deck; d[o + 18] = Math.floor(rnd() * 4); d[o + 19] = boden
  }
  // n Wolken von p aus in Richtung r (Länge = Tempo), streu = seitliche Streuung
  function staub(p, r, anzahl, { farbe = 0x9a958c, streu = 0.5, dauer = 0.9, gr = 0.12, wachs = 4, auf = 0.25, deck = 0.5, bremse = 4 } = {}) {
    for (let k = dichte(anzahl); k > 0; k--) { const f = 0.4 + rnd() * 0.9; setze(rauch, neu(rauch), p.x, p.y, p.z, r.x * f + (rnd() - 0.5) * streu, r.y * f + (rnd() - 0.5) * streu, r.z * f + (rnd() - 0.5) * streu, dauer * (0.7 + rnd() * 0.6), gr * (0.7 + rnd() * 0.6), wachs, -auf, bremse, farbe, deck, -1e9) }
  }
  function feuer(p, r, anzahl, { streu = 3, dauer = 0.4, gr = 0.6, wachs = 1.6, auf = 2, bremse = 5 } = {}) {
    for (let k = dichte(anzahl); k > 0; k--) { const f = 0.4 + rnd() * 0.9; setze(glut, neu(glut), p.x, p.y, p.z, r.x * f + (rnd() - 0.5) * streu, r.y * f + (rnd() - 0.3) * streu, r.z * f + (rnd() - 0.5) * streu, dauer * (0.6 + rnd() * 0.7), gr * (0.6 + rnd() * 0.7), wachs, -auf, bremse, 0xffffff, 1, -1e9) }
  }
  function funkeln(p, r, anzahl, { farbe = 0xffc06a, streu = 3, dauer = 0.28, dick = 0.006, schwere = 9, boden = -1e9 } = {}) {
    for (let k = dichte(anzahl); k > 0; k--) { const f = 0.35 + rnd() * 1.1; setze(funken, neu(funken), p.x, p.y, p.z, r.x * f + (rnd() - 0.5) * streu, r.y * f + (rnd() - 0.4) * streu, r.z * f + (rnd() - 0.5) * streu, dauer * (0.5 + rnd()), dick, 0, schwere, 1.5, farbe, 1, boden) }
  }
  function splitter(p, r, anzahl, { farbe = 0xbdb7ab, streu = 1.6, dauer = 1.3, gr = 0.02, schwere = 9.8, lang = 0, boden = -1e9 } = {}) {
    for (let k = dichte(anzahl); k > 0; k--) { const f = 0.4 + rnd() * 1.1; setze(brocken, neu(brocken), p.x, p.y, p.z, r.x * f + (rnd() - 0.5) * streu, r.y * f + rnd() * streu * 0.7, r.z * f + (rnd() - 0.5) * streu, dauer * (0.6 + rnd() * 0.8), gr * (0.45 + rnd()), lang, schwere, 0.4, farbe, 1, boden) }
  }
  // ---------- Bild ----------
  function lauf(p, mesh, dt, male) {
    if (!p.lebt && !mesh.count) return
    const d = p.d; let m = 0
    for (let i = 0; i < p.n; i++) {
      const o = i * K; if (d[o + 6] >= d[o + 7]) continue
      d[o + 6] += dt; if (d[o + 6] >= d[o + 7]) continue
      const b = Math.exp(-d[o + 11] * dt); d[o + 3] *= b; d[o + 5] *= b; d[o + 4] = d[o + 4] * b - d[o + 10] * dt
      d[o] += d[o + 3] * dt; d[o + 1] += d[o + 4] * dt; d[o + 2] += d[o + 5] * dt; d[o + 12] += d[o + 13] * dt
      if (d[o + 1] < d[o + 19]) { d[o + 1] = d[o + 19]; d[o + 4] = Math.abs(d[o + 4]) > 0.7 ? -d[o + 4] * 0.32 : 0; d[o + 3] *= 0.55; d[o + 5] *= 0.55; if (!d[o + 4]) d[o + 10] = 0 }
      male(d, o, m++)
    }
    mesh.count = m; p.lebt = m
    if (m) { mesh.instanceMatrix.needsUpdate = true; mesh.instanceColor.needsUpdate = true }
  }
  const mR1 = (d, o, m) => {
    const u = d[o + 6] / d[o + 7], s = d[o + 8] * (1 + d[o + 9] * (1 - (1 - u) ** 2.2))
    Q.copy(camera.quaternion).multiply(Q2.setFromAxisAngle(Z, d[o + 12])); mRauch.setMatrixAt(m, M.compose(P.set(d[o], d[o + 1], d[o + 2]), Q, S.setScalar(s)))
    mRauch.setColorAt(m, C.setRGB(d[o + 14], d[o + 15], d[o + 16])); aA.setX(m, d[o + 17] * Math.min(1, d[o + 6] * 30 + 0.4) * (1 - u) ** 1.5); const q = d[o + 18]; aB.setXY(m, q % 2 * 0.5, Math.floor(q / 2) * 0.5)
  }
  const mF1 = (d, o, m) => {
    const v = Math.hypot(d[o + 3], d[o + 4], d[o + 5]), u = d[o + 6] / d[o + 7], h = (1 - u) * 5
    Q.setFromUnitVectors(Z, A.set(d[o + 3], d[o + 4], d[o + 5]).divideScalar(v || 1)); P.set(d[o], d[o + 1], d[o + 2]); const w = d[o + 8] * Math.min(1.6, 0.6 + P.distanceTo(camera.position) * 0.07) * (1 - u * 0.6)
    mFunken.setMatrixAt(m, M.compose(P, Q, S.set(w, w, Math.max(w, v * 0.022)))); mFunken.setColorAt(m, C.setRGB(d[o + 14] * h, d[o + 15] * h * (1 - u * 0.5), d[o + 16] * h * (1 - u * 0.8)))
  }
  const mB1 = (d, o, m) => {
    const u = d[o + 6] / d[o + 7], s = d[o + 8] * (u > 0.8 ? (1 - u) * 5 : 1), l = d[o + 9], r = d[o + 12] * 5
    Q.setFromEuler(E.set(r, r * 0.7 + o, r * 0.3)); mBrocken.setMatrixAt(m, M.compose(P.set(d[o], d[o + 1], d[o + 2]), Q, S.set(l ? s * 0.45 : s, l ? s * 0.45 : s, s * (1 + l))))
    mBrocken.setColorAt(m, C.setRGB(d[o + 14], d[o + 15], d[o + 16]))
  }
  const mG1 = (d, o, m) => {
    const u = d[o + 6] / d[o + 7], s = d[o + 8] * (1 + d[o + 9] * (1 - (1 - u) ** 2.4)), h = 3.2 * (1 - u) ** 1.6
    Q.copy(camera.quaternion).multiply(Q2.setFromAxisAngle(Z, d[o + 12])); mGlut.setMatrixAt(m, M.compose(P.set(d[o], d[o + 1], d[o + 2]), Q, S.setScalar(s)))
    mGlut.setColorAt(m, C.setRGB(h, h * (0.62 - u * 0.42), h * 0.24 * (1 - u) ** 2)); gA.setX(m, Math.min(1, (1 - u) * 1.6)); const q = d[o + 18]; gQ.setXY(m, q % 2 * 0.5, Math.floor(q / 2) * 0.5)
  }
  function update(dt) { lauf(glut, mGlut, dt, mG1); if (mGlut.count) { gA.needsUpdate = true; gQ.needsUpdate = true } lauf(rauch, mRauch, dt, mR1); if (mRauch.count) { aA.needsUpdate = true; aB.needsUpdate = true } lauf(funken, mFunken, dt, mF1); lauf(brocken, mBrocken, dt, mB1) }
  return { staub, feuer, funkeln, splitter, update, meshes: [mGlut, mRauch, mFunken, mBrocken], get zahl() { return mGlut.count + mRauch.count + mFunken.count + mBrocken.count } }
}
