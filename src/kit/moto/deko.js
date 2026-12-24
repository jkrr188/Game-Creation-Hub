// Streckenrand für Motocross: Absteckstäbe + Flatterband, Strohballen/Reifenstapel in Kurven, Banner + Beachflags,
// Startgatter mit Boxen, Zielbogen (Schachbrett), Tribünen mit Publikum, Holzzaun, Fahrerlager mit Zelten + Bussen.
// Alles instanziert oder je Material verschmolzen (wenige Draw-Calls). Rollen-Materialien folgen dem Stil.
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { applyMat } from '../materials.js'
import { uvMeters } from '../foot/mats.js'
import { textTex } from './bike.js'
import { PREFS } from '../prefs.js'
import { slots } from './distance.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const E = new THREE.Euler(), Q = new THREE.Quaternion(), M = new THREE.Matrix4(), P = new THREE.Vector3(), S = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0)
// Blickrichtung (+z) zur Strecke hin für ein Objekt bei Seitenabstand d
export const faceTrack = (yaw, d) => Math.atan2(-Math.sign(d) * Math.cos(yaw), Math.sign(d) * Math.sin(yaw))

// Sammelt Teile (mit Farbe je Teil) und verschmilzt sie je Schlüssel zu einem Mesh mit Vertex-Farben
export function builder() {
  const parts = new Map()
  const api = {
    add(geo, color, key, pos, rot = [0, 0, 0], scale = [1, 1, 1], uvm = false) {
      E.set(rot[0], rot[1], rot[2], 'YXZ'); Q.setFromEuler(E); M.compose(P.set(...pos), Q, S.set(...scale))
      const g = (geo.index ? geo.toNonIndexed() : geo.clone()).applyMatrix4(M); g.clearGroups()
      for (const a of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(a)) g.deleteAttribute(a)
      if (uvm) uvMeters(g); else if (!g.attributes.uv) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2))
      const n = g.attributes.position.count, c = new THREE.Color(color), col = new Float32Array(n * 3)
      for (let i = 0; i < n; i++) col.set([c.r, c.g, c.b], i * 3)
      g.setAttribute('color', new THREE.BufferAttribute(col, 3))
      if (!parts.has(key)) parts.set(key, []); parts.get(key).push(g)
      return api
    },
    box(w, h, d, color, key, pos, rot, uvm) { return api.add(new THREE.BoxGeometry(w, h, d), color, key, pos, rot, undefined, uvm) },
    meshes(defs) {
      const out = []
      for (const [key, gs] of parts) {
        const geo = mergeGeometries(gs, false); gs.forEach(g => g.dispose())
        const d = defs[key] || { role: key }
        const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial()); m.userData.role = d.role || 'crate'; m.userData.matOpts = { color: 0xffffff, vertexColors: true, ...(d.opts || {}) }
        if (d.lib) applyMat(m, d.lib, { size: 1, role: m.userData.role })
        if (d.noShadow) m.userData.castShadow = false
        out.push(m)
      }
      parts.clear(); return out
    },
  }
  return api
}

// Menschen: Körper (Hose, Schuhe, Haut, Haare) + Shirt mit Armen (unten / jubelnd oben). Instanzfarbe = Shirt bzw. Hautton.
function personGeos() {
  const pick = (list) => { const gs = list.map(([geo, col, pos, rot, sc]) => { E.set(...(rot || [0, 0, 0])); Q.setFromEuler(E); M.compose(P.set(...pos), Q, S.set(...(sc || [1, 1, 1]))); const g = (geo.index ? geo.toNonIndexed() : geo).applyMatrix4(M); for (const a of Object.keys(g.attributes)) if (!['position', 'normal'].includes(a)) g.deleteAttribute(a); const c = new THREE.Color(col), n = g.attributes.position.count, arr = new Float32Array(n * 3); for (let i = 0; i < n; i++) arr.set([c.r, c.g, c.b], i * 3); g.setAttribute('color', new THREE.BufferAttribute(arr, 3)); return g }); return mergeGeometries(gs, false) }
  const SK = 0xe9b896, HAIR = 0x3a2a1e, PANTS = 0x3b4a66, SHOE = 0x2a2a2a
  const body = pick([
    [new THREE.CylinderGeometry(0.075, 0.065, 0.82, 6), PANTS, [-0.1, 0.43, 0]], [new THREE.CylinderGeometry(0.075, 0.065, 0.82, 6), PANTS, [0.1, 0.43, 0]],
    [new THREE.BoxGeometry(0.12, 0.08, 0.24), SHOE, [-0.1, 0.04, 0.04]], [new THREE.BoxGeometry(0.12, 0.08, 0.24), SHOE, [0.1, 0.04, 0.04]],
    [new THREE.SphereGeometry(0.115, 10, 8), SK, [0, 1.6, 0], 0, [0.95, 1.08, 1]], [new THREE.SphereGeometry(0.12, 10, 6, 0, Math.PI * 2, 0, Math.PI * 0.55), HAIR, [0, 1.63, -0.01]],
    [new THREE.CylinderGeometry(0.05, 0.055, 0.1, 6), SK, [0, 1.47, 0]],
  ])
  const shirt = (up) => pick([
    [new THREE.CylinderGeometry(0.19, 0.16, 0.62, 8), 0xffffff, [0, 1.13, 0], 0, [1, 1, 0.62]],
    ...[-1, 1].map(s => up ? [new THREE.CylinderGeometry(0.05, 0.045, 0.62, 6), 0xffffff, [s * 0.26, 1.67, 0], [0, 0, -s * 0.35]] : [new THREE.CylinderGeometry(0.05, 0.045, 0.62, 6), 0xffffff, [s * 0.24, 1.12, 0.02], [0.12, 0, s * 0.1]]),
    ...[-1, 1].map(s => up ? [new THREE.SphereGeometry(0.05, 6, 5), SK, [s * 0.36, 1.97, 0]] : [new THREE.SphereGeometry(0.05, 6, 5), SK, [s * 0.26, 0.8, 0.06]]),
  ])
  const cap = pick([
    [new THREE.CylinderGeometry(.098,.126,.069,8),0xffffff,[0,1.71,-.005]],
    [new THREE.BoxGeometry(.185,.013,.112),0xffffff,[0,1.679,.115],[.12,0,0]],
    [new THREE.BoxGeometry(.18,.044,.06),0x15191d,[0,1.617,.079]],
  ])
  return { body, shirt: shirt(false), up: shirt(true), cap }
}
const SHIRTS = [0xe63946, 0xf1faee, 0x1d3557, 0xffb703, 0x2a9d8f, 0xff6b9d, 0x8ac926, 0xf77f00, 0x6a4c93, 0x222222, 0xd62828, 0x48cae4, 0xfdf0d5, 0x3a86ff]

export function buildDeko({ T, root, rnd, side, spec, startS, gateS }) {
  const W = T.W, B = builder(), out = { cams: [], zones: [], crowd: [] } // zones = Plätze ohne Bäume (Tribünen, Lager) · crowd = Zuschauer-Abschnitte { s0, s1, sd } (TV-Kameras meiden sie)
  const H = T.height
  const free = (x, z, m = 0.3) => T.lat[T.cell(x, z)] >= W + m && !(T.schlucht?.[T.cell(x, z)] > 0.02) // nichts in die Schlucht stellen
  const inst = (geo, n, role, color, list = null) => { const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), n); m.userData.role = role; m.userData.matOpts = { color: color ?? 0xffffff }; m.frustumCulled = false; root.add(m); return m }
  // ---------- Absteckstäbe + Flatterband ----------
  const stakes = [], tapeP = [], tapeC = []
  const tapeCol = [new THREE.Color(0xe8e8e8), new THREE.Color(0xe23a2e)]
  for (const sd of [-1, 1]) {
    let prev = null
    for (let s = 0; s < T.L; s += 3.2) {
      const p = side(s, sd * (W + 0.45))
      // Auf Tischen/Rampen kein Band (sonst schwebt es als rote Brücke in 4 m Höhe), wie an echten Sprüngen
      const raised = H(p.x, p.z) - T.base[T.near[T.cell(p.x, p.z)]] > 0.9
      if (!free(p.x, p.z, -0.6) || Math.abs(s - gateS) < 1.2 || raised) { prev = null; continue }
      const y = H(p.x, p.z); stakes.push({ x: p.x, y, z: p.z, r: p.yaw })
      if (prev && Math.hypot(prev.x - p.x, prev.z - p.z) < 5) {
        const c = tapeCol[Math.floor(s / 6.4) % 2] // Band wechselt alle zwei Stäbe die Farbe
        for (let k = 0; k < 3; k++) {
          const t0 = k / 3, t1 = (k + 1) / 3, sag = t => Math.sin(t * Math.PI) * 0.09
          const a = [prev.x + (p.x - prev.x) * t0, prev.y + (y - prev.y) * t0 + 0.78 - sag(t0), prev.z + (p.z - prev.z) * t0]
          const b = [prev.x + (p.x - prev.x) * t1, prev.y + (y - prev.y) * t1 + 0.78 - sag(t1), prev.z + (p.z - prev.z) * t1]
          const q = [[...a], [...b], [b[0], b[1] + 0.12, b[2]], [a[0], a[1] + 0.12, a[2]]]
          for (const tri of [[0, 1, 2], [0, 2, 3], [0, 2, 1], [0, 3, 2]]) for (const i of tri) { tapeP.push(...q[i]); tapeC.push(c.r, c.g, c.b) }
        }
      }
      prev = { x: p.x, y, z: p.z }
    }
  }
  { const m = inst(new THREE.CylinderGeometry(0.05, 0.06, 1.0, 6).translate(0, 0.45, 0), stakes.length, 'crate', 0xff7b1c); stakes.forEach((t, i) => m.setMatrixAt(i, M.compose(P.set(t.x, t.y, t.z), Q.setFromAxisAngle(UP, t.r), S.set(1, 1, 1)))); m.userData.castShadow = false }
  {
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(tapeP, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(tapeC, 3)); g.computeVertexNormals()
    const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial()); m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, vertexColors: true }; m.userData.castShadow = false; root.add(m)
  }
  // ---------- Kurven: Strohballen (außen) und Reifenstapel ----------
  const hay = [], tires = []
  T.pts.forEach((p, i) => {
    if (!p.k || i % 5) return
    const d = -Math.sign(p.k) * (W + 2.1), x = p.x + Math.cos(p.yaw) * d, z = p.z - Math.sin(p.yaw) * d
    if (!free(x, z, 1.2)) return
    if (Math.floor(i / 40) % 3 === 2) { for (let k = 0; k < 3; k++) tires.push({ x, y: H(x, z) + 0.12 + k * 0.22, z, r: rnd() * 3 }) }
    else { hay.push({ x, z, y: H(x, z) + 0.3, r: p.yaw, c: 0.85 + rnd() * 0.25 }); if (i % 15 === 0) hay.push({ x, z, y: H(x, z) + 0.9, r: p.yaw + 0.1, c: 0.9 + rnd() * 0.2 }) }
  })
  { const m = inst(new THREE.BoxGeometry(0.85, 0.6, 1.9), hay.length, 'crate', 0xd8b25a); const c = new THREE.Color(); hay.forEach((t, i) => { m.setMatrixAt(i, M.compose(P.set(t.x, t.y, t.z), Q.setFromAxisAngle(UP, t.r), S.set(1, 1, 1))); m.setColorAt(i, c.setRGB(t.c, t.c * 0.97, t.c * 0.85)) }) }
  { const m = inst(new THREE.TorusGeometry(0.36, 0.13, 6, 14).rotateX(Math.PI / 2), tires.length, 'wheel', 0x1b1b1d); tires.forEach((t, i) => m.setMatrixAt(i, M.compose(P.set(t.x, t.y, t.z), Q.setFromAxisAngle(UP, t.r), S.set(1, 1, 1)))) }

  // ---------- Banner (Atlas: 8 Motive, ohne Marken) ----------
  const title = (spec.title || 'MX').toUpperCase()
  const atlas = textTex(1024, 1024, (c) => {
    const motifs = [
      ['#11191e', '#ffc22b', title], ['#f1e7cf', '#151e29', 'LINEWORKS'], ['#111', '#fff', 'MX CUP'], ['#ffbd25', '#111', 'RACE DIVISION'],
      ['#273f57', '#f4efd9', 'TRACK CREW'], ['#ffbd25', '#111', 'HOLESHOT'], ['#efe9dd', '#262f32', 'MOTOCROSS'], ['checker'],
    ]
    motifs.forEach((m, i) => {
      const y = i * 128
      if (m[0] === 'checker') { for (let a = 0; a < 32; a++) for (let b = 0; b < 4; b++) { c.fillStyle = (a + b) % 2 ? '#111' : '#fff'; c.fillRect(a * 32, y + b * 32, 32, 32) } return }
      c.fillStyle = m[0]; c.fillRect(0, y, 1024, 128)
      c.fillStyle = m[1]; c.fillRect(0, y + 6, 1024, 8); c.fillRect(0, y + 114, 1024, 8)
      for (let k = 0; k < 6; k++) { c.beginPath(); c.moveTo(24 + k * 22, y + 26); c.lineTo(40 + k * 22, y + 64); c.lineTo(24 + k * 22, y + 102); c.lineTo(34 + k * 22, y + 102); c.lineTo(50 + k * 22, y + 64); c.lineTo(34 + k * 22, y + 26); c.fill() }
      c.font = 'italic 900 84px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(m[2], 560, y + 68, 760)
    })
  })
  atlas.anisotropy = 8
  const banP = [], banUV = [], banN = []
  const banner = (x, y, z, yaw, w, h, motif) => {
    const cx = Math.cos(yaw), sz = -Math.sin(yaw), v0 = 1 - (motif + 1) / 8, v1 = 1 - motif / 8
    const nx = Math.sin(yaw), nz = Math.cos(yaw)
    const c = [[x - cx * w / 2, y, z - sz * w / 2], [x + cx * w / 2, y, z + sz * w / 2], [x + cx * w / 2, y + h, z + sz * w / 2], [x - cx * w / 2, y + h, z - sz * w / 2]]
    const uv = [[0, v0], [1, v0], [1, v1], [0, v1]]
    for (const i of [0, 1, 2, 0, 2, 3]) { banP.push(...c[i]); banUV.push(...uv[i]); banN.push(nx, 0, nz) }
    const uvb = [[1, v0], [0, v0], [0, v1], [1, v1]] // Rückseite: Schrift auch von hinten lesbar
    for (const i of [0, 2, 1, 0, 3, 2]) { banP.push(...c[i]); banUV.push(...uvb[i]); banN.push(-nx, 0, -nz) }
  }
  const posts = []
  let motif = 0
  for (let s = 18; s < T.L - 10; s += 27) {
    const sd = Math.floor(s / 27) % 2 ? 1 : -1, d = sd * (W + 3.2), p = side(s, d)
    if (!free(p.x, p.z, 2.5) || T.pts[T.near[T.cell(p.x, p.z)]]?.k) continue
    const y = H(p.x, p.z), yaw = faceTrack(p.yaw, d), w = 4.2
    banner(p.x, y + 0.35, p.z, yaw, w, 1.0, motif++ % 7)
    const ax = Math.cos(yaw), az = -Math.sin(yaw)
    for (const k of [-1, 1]) posts.push({ x: p.x + ax * k * w / 2, y, z: p.z + az * k * w / 2 })
  }
  // Beachflags (gebogene Fahnen) an Start/Ziel
  const flagP = [], flagUV = [], flagN = []
  const flag = (x, y, z, yaw, motifI) => {
    const segs = 6, hgt = 3.2, wid = 0.75, v0 = 1 - (motifI + 1) / 8, v1 = 1 - motifI / 8
    const ox = Math.sin(yaw), oz = Math.cos(yaw)
    for (let i = 0; i < segs; i++) for (const side2 of [0, 1]) {
      const t0 = i / segs, t1 = (i + 1) / segs, wd = t => wid * (0.55 + 0.45 * Math.sin(t * Math.PI * 0.9 + 0.2)), bend = t => t * t * 0.35
      const q = [[x + ox * bend(t0), y + 0.4 + t0 * hgt, z + oz * bend(t0)], [x + ox * (bend(t0) + wd(t0)), y + 0.4 + t0 * hgt - 0.05, z + oz * (bend(t0) + wd(t0))], [x + ox * (bend(t1) + wd(t1)), y + 0.4 + t1 * hgt - 0.05, z + oz * (bend(t1) + wd(t1))], [x + ox * bend(t1), y + 0.4 + t1 * hgt, z + oz * bend(t1)]]
      const vm = (v0 + v1) / 2, uv = side2 ? [[0.985, vm], [0.985, vm], [0.985, vm], [0.985, vm]] : [[t0, v0], [t0, v1], [t1, v1], [t1, v0]] // Rückseite: Stoff ohne Spiegelschrift
      const nx = Math.cos(yaw) * (side2 ? -1 : 1), nz = -Math.sin(yaw) * (side2 ? -1 : 1)
      for (const k of side2 ? [0, 2, 1, 0, 3, 2] : [0, 1, 2, 0, 2, 3]) { flagP.push(...q[k]); flagUV.push(...uv[k]); flagN.push(nx, 0, nz) }
    }
    posts.push({ x, y, z, tall: 1 })
  }
  const mkAtlasMesh = (Pa, UVa, Na) => { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(Pa, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(UVa, 2)); g.setAttribute('normal', new THREE.Float32BufferAttribute(Na, 3)); const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial()); m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, map: atlas, metalness: 0 }; root.add(m); return m }

  // ---------- Startgatter + Boxen dahinter ----------
  const gp = side(gateS, 0), gyaw = gp.yaw, fx = Math.sin(gyaw), fz = Math.cos(gyaw), lx = Math.cos(gyaw), lz = -Math.sin(gyaw)
  const at = (s, d) => { const p = side(s, d); return [p.x, H(p.x, p.z), p.z] }
  const nBars = 8, barW = (W * 2) / nBars
  const gateBars = inst(mergeGeometries([
    ...[-1,1].map(s=>new THREE.CylinderGeometry(.032,.032,.52,8).translate(s*(barW/2-.11),.26,0)),
    ...[.055,.52].map(y=>new THREE.CylinderGeometry(.034,.034,barW-.16,8).rotateZ(Math.PI/2).translate(0,y,0))
  ]), nBars, 'metal', 0x686f70)
  const gateGrid = inst(new THREE.BoxGeometry(barW - 0.3, 0.035, 0.07).translate(0, 0.42, 0.005), nBars, 'player', 0xf2c230)
  const gateBase = []
  for (let i = 0; i < nBars; i++) { const d = -W + barW * (i + 0.5), [x, y, z] = at(gateS, d); gateBase.push({ x, y, z }) }
  const setGate = (drop) => { // drop 0 = steht, 1 = umgeklappt (nach vorn)
    for (let i = 0; i < nBars; i++) { const g = gateBase[i], a = clamp(drop * 1.15 - i * 0.02, 0, 1) * (Math.PI / 2 - 0.08); M.compose(P.set(g.x, g.y + 0.05, g.z), Q.setFromEuler(E.set(a, gyaw, 0, 'YXZ')), S.set(1, 1, 1)); gateBars.setMatrixAt(i, M); gateGrid.setMatrixAt(i, M) }
    gateBars.instanceMatrix.needsUpdate = gateGrid.instanceMatrix.needsUpdate = true
  }
  out.setGate = setGate; setGate(1)
  // Sockel-Balken über die ganze Breite, seitliche Pfosten mit Startbrett, Trennwände der Boxen
  { const [x, y, z] = at(gateS - 0.12, 0); B.box(W * 2 + 0.6, 0.12, 0.3, 0x4a4f56, 'metal', [x, y + 0.05, z], [0, gyaw, 0]) }
  for (const sd of [-1, 1]) { const [x, y, z] = at(gateS, sd * (W + 0.5)); B.box(0.18, 2.4, 0.18, 0x30343c, 'metal', [x, y + 1.2, z], [0, gyaw, 0]) }
  { const [x, y, z] = at(gateS + 0.4, -(W + 1.6)); B.box(0.12, 2.2, 0.12, 0x30343c, 'metal', [x, y + 1.1, z], [0, gyaw, 0]); out.board = { x, y: y + 2.3, z, yaw: gyaw } }
  for (let i = 0; i <= nBars; i++) { const d = -W + barW * i, [x, y, z] = at(gateS - 1.6, d); B.box(0.05, 0.35, 3.0, 0xe8e8e8, 'crate', [x, y + 0.18, z], [0, gyaw, 0]) }
  // Startbrett „30 s“ / Ampel: Tafel, die der Countdown umdreht
  const boardTex = textTex(256, 160, (c, w, h) => { c.fillStyle = '#ffd60a'; c.fillRect(0, 0, w, h); c.strokeStyle = '#111'; c.lineWidth = 10; c.strokeRect(5, 5, w - 10, h - 10); c.fillStyle = '#111'; c.font = '900 110px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText('30', w / 2, h / 2 + 6) })
  const board = new THREE.Mesh(new THREE.PlaneGeometry(1.1, 0.7), new THREE.MeshBasicMaterial()); board.userData.role = 'crate'; board.userData.matOpts = { color: 0xffffff, map: boardTex, metalness: 0 }
  board.position.set(out.board.x, out.board.y, out.board.z); board.rotation.y = gyaw + Math.PI; root.add(board); out.boardMesh = board

  // ---------- Zielbogen mit Schachbrett ----------
  {
    const sF = startS, ah = 6.2
    for (const sd of [-1, 1]) { const [x, y, z] = at(sF, sd * (W + 1.3)); B.box(0.9, ah + 0.4, 0.9, 0x23262c, 'metal', [x, y + (ah + 0.4) / 2 - 0.2, z], [0, gyaw, 0]).box(1.1, 0.3, 1.1, 0xe63946, 'player', [x, y + 0.15, z], [0, gyaw, 0]) }
    const [x, y, z] = at(sF, 0), yA = Math.max(H(...at(sF, -(W + 1.3)).filter((_, i) => i !== 1)), H(...at(sF, W + 1.3).filter((_, i) => i !== 1)), y)
    B.box((W + 1.3) * 2 + 0.9, 0.5, 0.9, 0x23262c, 'metal', [x, yA + ah, z], [0, side(sF, 0).yaw, 0])
    const fin = textTex(1024, 192, (c, w, h) => { for (let a = 0; a < 32; a++) for (let b = 0; b < 6; b++) { c.fillStyle = (a + b) % 2 ? '#111' : '#fff'; c.fillRect(a * 32, b * 32, 32, 32) } c.fillStyle = '#e63946'; c.fillRect(300, 20, 424, 152); c.fillStyle = '#fff'; c.font = 'italic 900 120px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText('ZIEL', 512, 100) })
    const py = side(sF, 0).yaw
    for (const k of [1, -1]) {
      const m = new THREE.Mesh(new THREE.PlaneGeometry((W + 1.3) * 2, 1.25), new THREE.MeshBasicMaterial()); m.userData.role = 'crate'; m.userData.matOpts = { color: 0xffffff, map: fin, metalness: 0 }
      m.position.set(x - Math.sin(py) * 0.47 * k, yA + ah - 0.85, z - Math.cos(py) * 0.47 * k); m.rotation.y = py + (k > 0 ? Math.PI : 0); root.add(m)
    }
    out.cams.push({ x: x + lx * (W + 6), y: yA + 4, z: z + lz * (W + 6), kind: 'ziel' })
    // Beachflags am Ziel
    for (const sd of [-1, 1]) for (const ds of [-5, -2.5, 2.5]) { const p = side(sF + ds, sd * (W + 2.4)); flag(p.x, H(p.x, p.z), p.z, p.yaw + Math.PI, (motif++ % 7)) }
  }

  // ---------- Tribünen + Publikum + Holzzaun ----------
  const people = [], fence = []
  const addPeople = (x, y, z, yaw, n, spread = 0.6) => { for (let i = 0; i < n; i++) if (rnd() < 0.82) people.push({ x: x + (rnd() - 0.5) * spread * 0.2, y, z: z + (rnd() - 0.5) * spread * 0.2, r: yaw + (rnd() - 0.5) * 0.7, ph: rnd() * 6.3, sp: 0.7 + rnd() * 0.9, c: SHIRTS[Math.floor(rnd() * SHIRTS.length)], k: 0.55 + rnd() * 0.5, s: 0.86 + rnd() * 0.24, w: 0.85 + rnd() * 0.35, tilt: (rnd() - 0.5) * 0.12, arms: rnd() }) }
  const stand = (s0, len, sd, roof) => {
    const d0 = sd * (W + 8.5), c = side(s0 + len / 2, d0), yaw = faceTrack(c.yaw, d0), ax = Math.cos(yaw), az = -Math.sin(yaw), bx = -Math.sin(yaw), bz = -Math.cos(yaw) // a = längs, b = nach hinten
    // Fußpunkt: höchster Boden unter der Tribüne (Stützen reichen bis zum Boden)
    let base = -1e9, low = 1e9; for (let u = -len / 2; u <= len / 2; u += 3) for (let v = 0; v <= 6; v += 2) { const h = H(c.x + ax * u + bx * v, c.z + az * u + bz * v); base = Math.max(base, h); low = Math.min(low, h) }
    for (let u = -len / 2; u <= len / 2; u += 4) for (let v = 0; v <= 6; v += 2) if (!free(c.x + ax * u + bx * v, c.z + az * u + bz * v, 2)) return false
    const rows = 6
    for (let r = 0; r < rows; r++) {
      const h = 0.5 + r * 0.45, back = 0.4 + r * 0.85, cx = c.x + bx * back, cz = c.z + bz * back
      B.box(len, 0.12, 0.85, 0x9aa1a8, 'metal', [cx, base + h, cz], [0, yaw, 0]) // Stufe
      B.box(len, 0.42, 0.06, 0x5b616a, 'metal', [cx - bx * 0.4, base + h - 0.27, cz - bz * 0.4], [0, yaw, 0])
      for (let u = -len / 2 + 0.4; u < len / 2; u += 0.62) addPeople(cx + ax * u, base + h + 0.06, cz + az * u, yaw, 1)
    }
    // Stützen + Rückwand + Seitenwände (bis zum Gelände)
    const depth = 0.4 + rows * 0.85, top = 0.5 + rows * 0.45
    for (let u = -len / 2; u <= len / 2 + 0.01; u += len / Math.max(2, Math.round(len / 5))) for (const v of [0.2, depth - 0.2]) {
      const x = c.x + ax * u + bx * v, z = c.z + az * u + bz * v, g = H(x, z), hh = base + (v > 1 ? top : 0.5) - g + 0.1
      B.box(0.16, hh, 0.16, 0x3d434b, 'metal', [x, g + hh / 2, z], [0, yaw, 0])
    }
    // Wände bis ganz zum Boden (kein hohler, dunkler Unterbau): Rückwand, Seiten, Sockel-Schürze vorn
    const bot = low - 0.3, wallH = base + top + 1.2 - bot
    B.box(len, wallH, 0.12, 0x7a5a3a, 'wood', [c.x + bx * (depth + 0.05), bot + wallH / 2, c.z + bz * (depth + 0.05)], [0, yaw, 0], true)
    for (const k of [-1, 1]) B.box(0.1, base + top + 0.4 - bot, depth, 0x7a5a3a, 'wood', [c.x + ax * k * len / 2 + bx * depth / 2, bot + (base + top + 0.4 - bot) / 2, c.z + az * k * len / 2 + bz * depth / 2], [0, yaw, 0], true)
    B.box(len, base + 0.45 - bot, 0.1, 0x5b616a, 'metal', [c.x + bx * 0.05, bot + (base + 0.45 - bot) / 2, c.z + bz * 0.05], [0, yaw, 0])
    for (let r = 1; r < rows; r++) { const h = 0.5 + r * 0.45, back = 0.4 + r * 0.85; B.box(len, h - 0.4, 0.06, 0x4a4f56, 'metal', [c.x + bx * (back - 0.42), base + (h - 0.4) / 2 + 0.4, c.z + bz * (back - 0.42)], [0, yaw, 0]) }
    if (roof) {
      for (let u = -len / 2; u <= len / 2 + 0.01; u += len / 3) { const x = c.x + ax * u + bx * (depth - 0.1), z = c.z + az * u + bz * (depth - 0.1); B.box(0.14, 3.2, 0.14, 0x30343c, 'metal', [x, base + top + 1.6, z], [0, yaw, 0]) }
      B.box(len + 1, 0.14, depth + 1.4, 0xd8dde2, 'metal', [c.x + bx * (depth / 2 - 0.2), base + top + 3.2, c.z + bz * (depth / 2 - 0.2)], [-0.12, yaw, 0])
      B.box(len + 1, 0.55, 0.08, 0xe63946, 'player', [c.x - bx * 0.5, base + top + 3.0, c.z - bz * 0.5], [0, yaw, 0])
    }
    out.crowd.push({ s0: s0 - 4, s1: s0 + len + 4, sd })
    // Zaun zwischen Strecke und Tribüne, Leute stehen auch davor
    fenceLine(s0 - 4, s0 + len + 4, sd * (W + 4.2))
    for (let s = s0; s < s0 + len; s += 1.1) { const p = side(s, sd * (W + 5.2 + rnd() * 1.2)); if (rnd() < 0.55) addPeople(p.x, H(p.x, p.z), p.z, faceTrack(p.yaw, sd), 1) }
    // Kamera-Turm neben der Tribüne (TV-Kamera für die Wiederholung, frei über den Köpfen)
    { const tx = c.x + ax * (len / 2 + 2.2) + bx * 1.2, tz = c.z + az * (len / 2 + 2.2) + bz * 1.2, g0 = H(tx, tz), th = base - g0 + top + 2.6
      for (const [u, v] of [[-0.6, -0.6], [0.6, -0.6], [-0.6, 0.6], [0.6, 0.6]]) B.box(0.1, th, 0.1, 0x3d434b, 'metal', [tx + ax * u + bx * v, g0 + th / 2, tz + az * u + bz * v], [0, yaw, 0])
      B.box(1.6, 0.12, 1.6, 0x9aa1a8, 'metal', [tx, g0 + th, tz], [0, yaw, 0])
      B.box(0.5, 0.35, 0.3, 0x24282e, 'metal', [tx, g0 + th + 1.3, tz], [0, yaw, 0])
      out.cams.push({ x: tx - bx * 0.6, y: g0 + th + 1.5, z: tz - bz * 0.6, kind: 'tribuene' }) }
    out.zones.push({ x: c.x + bx * depth / 2, z: c.z + bz * depth / 2, r: len / 2 + 7 })
    return true
  }
  function fenceLine(s0, s1, d) {
    let prev = null
    for (let s = s0; s <= s1; s += 2.4) {
      const p = side(((s % T.L) + T.L) % T.L, d)
      if (!free(p.x, p.z, 1.5)) { prev = null; continue }
      const y = H(p.x, p.z); fence.push({ post: 1, x: p.x, y, z: p.z, r: p.yaw })
      if (prev) for (const h of [0.55, 1.0]) fence.push({ rail: 1, a: prev, b: { x: p.x, y, z: p.z }, h })
      prev = { x: p.x, y, z: p.z }
    }
  }
  // Haupttribüne an der Startgeraden, weitere an den großen Sprüngen
  const jumps = T.feats.filter(f => f.type === 'double').sort((a, b) => b.h - a.h)
  let stands = 0
  for (const sd of [-1, 1]) if (stand(startS + 6, 34, sd, true)) { stands++; break }
  for (const f of jumps) { if (stands >= 3) break; const sd = stands % 2 ? 1 : -1; if (stand(f.s + f.up - 6, 22, sd, false) || stand(f.s + f.up - 6, 22, -sd, false)) stands++ }
  // Zuschauer an allen Sprüngen hinter einem Holzzaun
  for (const f of T.feats.filter(f => f.type === 'double')) {
    const sd = rnd() < 0.5 ? -1 : 1
    fenceLine(f.s + f.up - 4, f.s + f.up + f.gap + 6, sd * (W + 4.2)); out.crowd.push({ s0: f.s + f.up - 4, s1: f.s + f.up + f.gap + 6, sd })
    for (let s = f.s + f.up - 2; s < f.s + f.up + f.gap + 4; s += 0.9) { const p = side(s, sd * (W + 5.1 + rnd() * 1.6)); if (free(p.x, p.z, 4.5) && rnd() < 0.7) addPeople(p.x, H(p.x, p.z), p.z, faceTrack(p.yaw, sd), 1) }
  }
  // Zaun-Instanzen
  {
    const postsF = fence.filter(f => f.post), rails = fence.filter(f => f.rail)
    const pm = inst(new THREE.BoxGeometry(0.12, 1.25, 0.12).translate(0, 0.6, 0), postsF.length, 'trunk', 0x8a6a48)
    postsF.forEach((f, i) => pm.setMatrixAt(i, M.compose(P.set(f.x, f.y, f.z), Q.setFromAxisAngle(UP, f.r), S.set(1, 1, 1))))
    const rm = inst(new THREE.BoxGeometry(1, 0.11, 0.05), rails.length, 'trunk', 0xa07a52)
    const dir = new THREE.Vector3()
    rails.forEach((f, i) => { const ax = (f.a.x + f.b.x) / 2, az = (f.a.z + f.b.z) / 2, ay = (f.a.y + f.b.y) / 2 + f.h; dir.set(f.b.x - f.a.x, f.b.y - f.a.y, f.b.z - f.a.z); const l = dir.length(); Q.setFromUnitVectors(new THREE.Vector3(1, 0, 0), dir.normalize()); rm.setMatrixAt(i, M.compose(P.set(ax, ay, az), Q, S.set(l + 0.1, 1, 1))) })
  }

  // ---------- Fahrerlager: Zelte, Transporter, Kies ----------
  {
    let spot = null
    for (const sd of [1, -1]) {
      for (let s = startS + 50; s < startS + 160 && !spot; s += 10) {
        const d = sd * (W + 30), c = side(s, d), yaw = faceTrack(c.yaw, d), ax = Math.cos(yaw), az = -Math.sin(yaw), bx = -Math.sin(yaw), bz = -Math.cos(yaw)
        let ok = true
        for (let u = -20; u <= 20 && ok; u += 5) for (let v = -6; v <= 10 && ok; v += 4) if (!free(c.x + ax * u + bx * v, c.z + az * u + bz * v, 14)) ok = false
        if (ok) spot = { c, yaw, ax, az, bx, bz }
      }
      if (spot) break
    }
    if (spot) {
      const { c, yaw, ax, az, bx, bz } = spot
      const TENT = [0xc92f3b, 0x1d4ed8, 0xe0a100, 0x24897d, 0xb8bcc2], VAN = [0xbfc3c8, 0x1d3557, 0x9ea3a9] // Weiß < 0,8: kein Ausbrennen im Glühen
      for (let i = 0; i < 5; i++) {
        const u = -16 + i * 8, x = c.x + ax * u, z = c.z + az * u, y = H(x, z), col = TENT[i % TENT.length]
        for (const [a, b] of [[-1.5, -1.5], [1.5, -1.5], [-1.5, 1.5], [1.5, 1.5]]) { const px = x + ax * a + bx * b, pz = z + az * a + bz * b; B.box(0.06, 2.3, 0.06, 0xb9c0c9, 'metal', [px, H(px, pz) + 1.15, pz], [0, yaw, 0]) }
        B.add(new THREE.ConeGeometry(2.25, 0.8, 4, 1).rotateY(Math.PI / 4), col, 'tent', [x, y + 2.7, z], [0, yaw, 0])
        B.box(3.1, 0.3, 0.02, col, 'tent', [x - bx * 1.52, y + 2.15, z - bz * 1.52], [0, yaw, 0])
        // Transporter dahinter
        const vx = x + bx * 5.5, vz = z + bz * 5.5, vy = H(vx, vz), vc = VAN[i % VAN.length], vyaw = yaw + Math.PI / 2
        B.box(5.2, 2.1, 2.1, vc, 'van', [vx, vy + 1.45, vz], [0, vyaw, 0]).box(5.24, 0.5, 2.14, 0x2b2d33, 'van', [vx, vy + 0.6, vz], [0, vyaw, 0])
        B.box(0.05, 0.6, 1.8, 0x223344, 'glass', [vx + Math.sin(vyaw) * 2.63, vy + 2.0, vz + Math.cos(vyaw) * 2.63], [0, vyaw, 0])
        for (const a of [-1.7, 1.7]) for (const b of [-1.06, 1.06]) B.add(new THREE.CylinderGeometry(0.38, 0.38, 0.24, 12).rotateZ(Math.PI / 2), 0x1b1b1d, 'wheels', [vx + Math.sin(vyaw) * a + Math.cos(vyaw) * b, vy + 0.38, vz + Math.cos(vyaw) * a - Math.sin(vyaw) * b], [0, vyaw, 0])
        // Kisten, Tisch, ein paar Leute im Lager
        B.box(1.2, 0.75, 0.6, 0x6e5137, 'wood', [x + ax * 0.6, y + 0.375, z + az * 0.6], [0, yaw, 0], true)
        addPeople(x + bx * 0.5 - ax * 0.8, y, z + bz * 0.5 - az * 0.8, yaw + 2, 1); addPeople(x + bx * 2, y, z + bz * 2, yaw + 1, 1)
      }
      // Kiesfläche, folgt dem Gelände
      const gw = 46, gd = 16, nx = 24, nz = 8, Pp = [], I = []
      for (let j = 0; j <= nz; j++) for (let i = 0; i <= nx; i++) { const u = -gw / 2 + gw * i / nx, v = -4 + gd * j / nz, x = c.x + ax * u + bx * v, z = c.z + az * u + bz * v; Pp.push(x, H(x, z) + 0.04, z) }
      for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) { const a = j * (nx + 1) + i, b = a + nx + 1; I.push(a, b, a + 1, a + 1, b, b + 1) }
      const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(Pp, 3)); g.setIndex(I); g.computeVertexNormals()
      const uv = new Float32Array(Pp.length / 3 * 2); for (let i = 0; i < Pp.length / 3; i++) { uv[i * 2] = Pp[i * 3]; uv[i * 2 + 1] = Pp[i * 3 + 2] } g.setAttribute('uv', new THREE.BufferAttribute(uv, 2))
      const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial()); m.userData.role = 'rock'; m.userData.matOpts = { color: 0xb0a898, polygonOffset: true }; m.userData.castShadow = false
      applyMat(m, 'kies_parkplatz', { size: 1, role: 'rock' }); root.add(m)
      out.pits = { x: c.x, z: c.z }; out.zones.push({ x: c.x + bx * 3, z: c.z + bz * 3, r: 30 })
    }
  }

  // ---------- zusammenbauen ----------
  for (const m of B.meshes({ wood: { role: 'crate', lib: 'holz_dunkel' }, tent: { role: 'crate' }, van: { role: 'player' }, wheels: { role: 'wheel' } })) root.add(m)
  if (banP.length) mkAtlasMesh(banP, banUV, banN)
  if (flagP.length) { const m = mkAtlasMesh(flagP, flagUV, flagN); m.userData.castShadow = false; Object.assign(m.userData.matOpts, { emissive: 0xffffff, emissiveIntensity: 0.18, emissiveMap: atlas }) } // Fahnen leuchten leicht durch
  { const m = inst(new THREE.CylinderGeometry(0.035, 0.04, 1, 6).translate(0, 0.5, 0), posts.length, 'metal', 0x6b7078); posts.forEach((p, i) => m.setMatrixAt(i, M.compose(P.set(p.x, p.y, p.z), Q.identity(), S.set(1, p.tall ? 3.7 : 1.45, 1)))) }

  // Publikum: Körper (Hautton je Person) + Shirt (Farbe je Person), Arme unten oder jubelnd oben
  const pg = personGeos(), n = people.length
  for (let i = n - 1; i > 0; i--) { const j = Math.floor(rnd() * (i + 1)); [people[i], people[j]] = [people[j], people[i]] } // gemischt, damit „count“ gleichmäßig ausdünnt
  const body = inst(pg.body, n, 'crate', 0xffffff), shirt = inst(pg.shirt, n, 'crate', 0xffffff), up = inst(pg.up, n, 'crate', 0xffffff)
  for (const m of [body, shirt, up]) m.userData.matOpts.vertexColors = true
  // A single accessory batch for the front-row fans.
  const caps = inst(pg.cap, n, 'crate', 0xffffff)
  const col = new THREE.Color()
  let hats = 0
  for (const p of people) if (p.ph < 2.4) p.cap = hats++ % 2 ? 0x232e3b : p.c
  const ZERO = new THREE.Matrix4().makeScale(0, 0, 0)
  // Nur Zuschauer bis zur Sichtgrenze: alle vier Meshes teilen sich den Platz einer Person
  const seats = slots(n, {
    at: i => people[i],
    put(i, s) { const p = people[i]; body.setColorAt(s, col.setRGB(p.k, p.k * 0.92, p.k * 0.86)); shirt.setColorAt(s, col.set(p.c)); up.setColorAt(s, col.set(p.c)); caps.setColorAt(s, col.set(p.cap ?? p.c)) },
    clear(s) { for (const m of [body, shirt, up, caps]) m.setMatrixAt(s, ZERO) },
  })
  let frame = 0, reaction = -Infinity, cheering = false, limit = n
  out.people = n
  // eye = Kamera-Ort, range = so weit Zuschauer zeichnen (m)
  out.update = (clock, cheer, focus, eye = null, range = Infinity) => {
    if (cheer && (!cheering || clock < reaction)) reaction = clock
    cheering = !!cheer
    if (++frame % 2 && !cheer) return
    if (seats.update(eye?.x ?? 0, eye?.z ?? 0, eye ? range : Infinity, limit)) for (const m of [body, shirt, up, caps]) if (m.instanceColor) m.instanceColor.needsUpdate = true
    for (const m of [body, shirt, up, caps]) m.count = seats.top
    for (let i = 0; i < n; i++) {
      const s = seats.of[i]; if (s < 0) continue
      const p = people[i]
      const dx = focus ? focus.x - p.x : 99, dz = focus ? focus.z - p.z : 99
      const d2 = dx*dx + dz*dz
      const ch = cheer && d2 < 2025 && p.arms > .2 && clock - reaction > .035*p.ph + .004*Math.sqrt(d2)
      const turn = d2 < 1600 ? clamp((dx*Math.cos(p.r)-dz*Math.sin(p.r))*.038,-.5,.5)*(1-d2/1600) : 0
      const jump = ch ? Math.abs(Math.sin(clock * 7 * p.sp + p.ph)) * 0.26 * p.sp : Math.abs(Math.sin(clock * 1.3 * p.sp + p.ph)) * 0.015
      M.compose(P.set(p.x, p.y + jump, p.z), Q.setFromEuler(E.set(0, p.r+turn, p.tilt + (ch ? Math.sin(clock * 5 + p.ph) * 0.06 : 0), 'YXZ')), S.set(p.s * p.w, p.s, p.s * p.w))
      body.setMatrixAt(s, M)
      caps.setMatrixAt(s, p.cap != null ? M : ZERO)
      const armsUp = ch ? p.arms > 0.45 || Math.sin(clock * 3 + p.ph) > 0.3 : p.arms > 0.96 // einzelne winken auch ohne Anlass
      shirt.setMatrixAt(s, armsUp ? ZERO : M); up.setMatrixAt(s, armsUp ? M : ZERO)
    }
    caps.instanceMatrix.needsUpdate = body.instanceMatrix.needsUpdate = shirt.instanceMatrix.needsUpdate = up.instanceMatrix.needsUpdate = true
  }
  out.update(0, 0, null); out.update(0, 0, null)
  out.setQuality = q => { const k = Math.min(1, (q === 'low' ? 0.45 : q === 'medium' ? 0.75 : 1) * Math.max(0, PREFS.deco ?? 1)); limit = Math.round(n * k)
    seats.reset(); caps.visible = q !== 'low'
    frame = 1 } // nächstes update() verteilt die Plätze neu
  return out
}
