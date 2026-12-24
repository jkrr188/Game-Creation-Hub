// Leben am Streckenrand: wehende Fahnen und Rauchfackeln im Publikum (alle Strecken) und die Ausstattung der Orte
// (spec.world.ort): 'grube' = Felsblöcke, Flutlichtmasten, Bagger · 'wald' = Farn, bemooste Stämme, Pfützen, Bodennebel.
// Alles instanziert (je Sorte ein Draw-Call); auf Niedrig entfallen Farn und Nebel, der Rauch wird dünner.
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { builder, faceTrack } from './deko.js'
import { applyMat } from '../materials.js'
import { felsForm, wolkenBild } from './natur.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
const NACHT = { neon: 0.3, noir: 0.45, regen: 0.35, nebel: 0.6 } // unbeleuchtete Wolken in dunklen Stilen abdunkeln

/** wolkenFeld(root, n, { opacity, name }) – n weiche Wolken als ein Instanz-Mesh, immer zur Kamera gedreht.
 *  Je Bild: beginne(camera), setze(i, x, y, z, breite, höhe, farbe, drehung) oder leer(i), fertig(). */
export function wolkenFeld(root, n, { opacity = 0.5, name = 'wolken' } = {}) {
  const mat = new THREE.MeshBasicMaterial({ map: wolkenBild(), transparent: true, opacity, depthWrite: false })
  const m = new THREE.InstancedMesh(new THREE.PlaneGeometry(1, 1), mat, n), M = new THREE.Matrix4(), P = new THREE.Vector3(), Q = new THREE.Quaternion(), QZ = new THREE.Quaternion(), S = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1), LEER = new THREE.Matrix4().makeScale(0, 0, 0), WEISS = new THREE.Color(0xffffff)
  m.frustumCulled = false; m.renderOrder = 2; m.name = name; m.castShadow = false
  for (let i = 0; i < n; i++) { m.setMatrixAt(i, LEER); m.setColorAt(i, WEISS) }
  root.add(m)
  const blick = new THREE.Quaternion()
  return {
    mesh: m,
    beginne(camera) { blick.copy(camera.quaternion) },
    setze(i, x, y, z, w, h, farbe, dreh = 0) { m.setMatrixAt(i, M.compose(P.set(x, y, z), Q.copy(blick).multiply(QZ.setFromAxisAngle(Z, dreh)), S.set(w, h, 1))); m.setColorAt(i, farbe) },
    leer(i) { m.setMatrixAt(i, LEER) },
    fertig() { m.instanceMatrix.needsUpdate = true; m.instanceColor.needsUpdate = true },
    setStyle(style) { mat.color.setScalar(NACHT[style] ?? 1) },
  }
}

// Farn: neun überhängende Wedel, unten dunkel, Spitzen hell, von beiden Seiten sichtbar
function farn() {
  const P = [], N = [], C = []
  for (let i = 0; i < 9; i++) {
    const a = i * 2.4, ca = Math.cos(a), sa = Math.sin(a), L = 0.62 + (i % 3) * 0.13
    const reihe = t => { const o = L * t, y = 0.62 * Math.sin(t * 2.1) * (0.8 + (i % 2) * 0.25), w = 0.13 * Math.sin(Math.PI * clamp(t * 0.9 + 0.1, 0, 1)); return [[ca * o - sa * w, y, sa * o + ca * w], [ca * o + sa * w, y, sa * o - ca * w]] }
    for (let k = 0; k < 4; k++) {
      const [a0, b0] = reihe(k / 4), [a1, b1] = reihe((k + 1) / 4)
      for (const v of [a0, b0, a1, b0, b1, a1, b0, a0, a1, b1, b0, a1]) { P.push(...v); N.push(0, 1, 0); const h = 0.5 + 0.55 * Math.hypot(v[0], v[2]) / L; C.push(h, h, h * 0.85) }
    }
  }
  const g = new THREE.BufferGeometry()
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(N, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3))
  return g
}

// Bagger als Blickfang der Grube: Ketten, Oberwagen, Kabine, zweiteiliger Arm, Löffel
function bagger(root, T, side, frei) {
  let ort = null
  for (let s = 60; s < T.L && !ort; s += 14) for (const sd of [1, -1]) { const d = sd * (T.W + 17), p = side(s, d); if (!T.at(s).k && frei(p.x, p.z, T.W + 13)) { ort = { ...p, r: faceTrack(p.yaw, d) }; break } }
  if (!ort) return
  const B = builder(), GELB = 0xc98a1e, DUNKEL = 0x2a2d31, grp = new THREE.Group()
  for (const x of [-1.25, 1.25]) {
    B.box(0.6, 0.8, 3.4, DUNKEL, 'kette', [x, 0.5, 0])
    for (const z of [-1.7, 1.7]) B.add(new THREE.CylinderGeometry(0.4, 0.4, 0.6, 14).rotateZ(Math.PI / 2), DUNKEL, 'kette', [x, 0.5, z])
  }
  B.add(new THREE.CylinderGeometry(0.8, 0.9, 0.35, 18), DUNKEL, 'kette', [0, 1.05, 0])
  B.box(2.7, 1.15, 3.1, GELB, 'lack', [0, 1.8, -0.4]).box(2.7, 0.9, 0.7, DUNKEL, 'lack', [0, 1.7, -2.2])
  B.box(1.1, 1.5, 1.5, GELB, 'lack', [-0.75, 2.75, 0.55]).box(1.14, 0.8, 1.2, 0x223344, 'glass', [-0.75, 2.95, 0.62]).box(1.2, 0.1, 1.65, DUNKEL, 'lack', [-0.75, 3.54, 0.55])
  // Arm: vom Drehkranz hoch nach vorn, dann hinunter zum Löffel
  B.box(0.42, 0.6, 3.9, GELB, 'lack', [0.5, 3.35, 2.5], [-0.72, 0, 0]).box(0.34, 0.45, 2.9, GELB, 'lack', [0.5, 3.55, 4.75], [1.02, 0, 0])
  B.box(0.14, 0.14, 2.3, 0xb9c0c9, 'metal', [0.5, 2.75, 2.55], [-0.95, 0, 0])
  B.box(1.1, 0.75, 0.8, DUNKEL, 'kette', [0.5, 2.0, 5.55], [0.4, 0, 0])
  for (const x of [0.1, 0.36, 0.64, 0.9]) B.box(0.1, 0.3, 0.12, 0xb9c0c9, 'metal', [x, 1.6, 5.85], [0.4, 0, 0])
  for (const m of B.meshes({ kette: { role: 'wheel' }, lack: { role: 'player', opts: { metalness: 0 } } })) grp.add(m)
  grp.position.set(ort.x, T.height(ort.x, ort.z), ort.z); grp.rotation.y = ort.r + 0.5; grp.scale.setScalar(1.25); grp.name = 'bagger'; root.add(grp)
}

/** baueOrte({ T, root, side, instanced, bestand, felsStoff, scatter, crowd, blocked, ort, rnd, startS }) → { update, setStyle, setQuality, pfuetze }
 *  bestand/felsStoff kommen aus moto.js: Felsen nah fein, fern grob, mit Fels-Foto in der Farbe des Ortes */
export function baueOrte({ T, root, side, instanced, bestand, felsStoff, scatter, crowd, blocked, ort, rnd, startS }) {
  const W = T.W, frei = (x, z, ab) => T.lat[T.cell(x, z)] >= ab && !blocked(x, z)
  const M = new THREE.Matrix4(), P = new THREE.Vector3(), Q = new THREE.Quaternion(), E = new THREE.Euler(), S = new THREE.Vector3(1, 1, 1), LEER = new THREE.Matrix4().makeScale(0, 0, 0)
  let stufe = 'high'

  // ---------- Fahnen und Rauchfackeln im Publikum ----------
  const fahnen = [], fackeln = [], RAUCH = [0xb8685c, 0xc4a868, 0x7f98ae, 0xb98a62].map(c => new THREE.Color(c)), TUCH = [0xa23c3c, 0xc79a38, 0x2f4f86, 0xd2cfc4, 0x3f7358]
  crowd.forEach((q, i) => {
    const L = q.s1 - q.s0
    for (let k = 0; k < 3; k++) {
      const s = q.s0 + L * (0.18 + 0.32 * k), p = side(s, q.sd * (W + 7.5))
      if (T.lat[T.cell(p.x, p.z)] < W + 5 || fahnen.length >= 48) continue
      // Rauch zieht immer von der Strecke weg (wx, wz) und steht nie am Start: er verdeckt die Fahrbahn nicht
      const vomStart = Math.min(Math.abs(s - startS), T.L - Math.abs(s - startS))
      if (k === 1 && fackeln.length < 5 && vomStart > 70) fackeln.push({ ...p, wx: Math.cos(p.yaw) * q.sd, wz: -Math.sin(p.yaw) * q.sd, c: RAUCH[i % RAUCH.length], ph: rnd() })
      else fahnen.push({ ...p, r: p.yaw, ph: rnd() * 6.3, h: 3.6 + rnd() * 1.4, c: TUCH[(i + k) % TUCH.length] })
    }
  })
  let tuch = null
  if (fahnen.length) {
    const roh = (geo, rolle, n) => { const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), n); m.userData.role = rolle; m.userData.matOpts = { color: 0xffffff }; m.userData.castShadow = false; m.frustumCulled = false; root.add(m); return m }
    const stange = roh(new THREE.CylinderGeometry(0.03, 0.035, 1, 6).translate(0, 0.5, 0), 'metal', fahnen.length)
    fahnen.forEach((f, i) => stange.setMatrixAt(i, M.compose(P.set(f.x, f.y, f.z), Q.identity(), S.set(1, f.h, 1))))
    const g = new THREE.BoxGeometry(1.5, 0.95, 0.02, 8, 1, 1).translate(0.77, 0, 0), a = g.attributes.position
    for (let i = 0; i < a.count; i++) a.setZ(i, a.getZ(i) + 0.13 * Math.sin(a.getX(i) * 4.4) * Math.min(1, a.getX(i)))
    g.computeVertexNormals()
    tuch = roh(g, 'crate', fahnen.length); const c = new THREE.Color(); fahnen.forEach((f, i) => tuch.setColorAt(i, c.set(f.c)))
  }
  const JE = 16, rauch = fackeln.length ? wolkenFeld(root, fackeln.length * JE, { opacity: 0.34, name: 'rauchfackeln' }) : null

  // ---------- Rote Grube ----------
  if (ort === 'grube') {
    const steine = scatter(170, W + 15, W + 32, () => ({ s: 1.3 + rnd() ** 2 * 3.4 }), rnd).filter(t => !blocked(t.x, t.z)).map(t => ({ ...t, y: t.y - 0.25 * t.s }))
    if (steine.length) bestand('block', [11, 12, 13].map(s => () => felsForm(s, 4)), felsForm(11, 1), steine, felsStoff)
    const klein = scatter(420, W + 3, W + 14, () => ({ s: 0.18 + rnd() ** 2 * 0.5 }), rnd)
    if (klein.length) { const m = instanced(felsForm(14, 1), null, 'rock', klein, klein.length); felsStoff(m); m.userData.castShadow = false }
    const masten = []
    for (let s = 24, i = 0; s < T.L - 10; s += 52, i++) for (const sd of i % 2 ? [1, -1] : [-1, 1]) {
      const d = sd * (W + 9.2), p = side(s, d)
      if (!frei(p.x, p.z, W + 8)) continue
      masten.push({ ...p, r: faceTrack(p.yaw, d) }); break
    }
    if (masten.length) {
      const H = 10.5, paneele = []
      for (const x of [-0.95, 0, 0.95]) for (const y of [-0.42, 0.42]) paneele.push(new THREE.BoxGeometry(0.8, 0.68, 0.06).translate(x, y, 0.16).rotateX(0.5).translate(0, H, 0.25))
      const box = (w, h, l, x, y, z, rx = 0) => new THREE.BoxGeometry(w, h, l).rotateX(rx).translate(x, y, z)
      instanced(mergeGeometries([box(0.24, H, 0.24, 0, H / 2, 0), box(3.0, 1.75, 0.2, 0, H, 0.25, 0.5), box(1.5, 0.5, 1.5, 0, 0.15, 0)]), 0x3a3f46, 'metal', masten)
      const licht = instanced(mergeGeometries(paneele), 0xfff0d2, 'crate', masten)
      Object.assign(licht.userData.matOpts, { emissive: 0xffd9a0, emissiveIntensity: 3.2 }); licht.userData.castShadow = false
    }
    bagger(root, T, side, frei)
  }

  // ---------- Waldkessel ----------
  let farne = null, nebel = null
  const baenke = [], pfuetzen = []
  if (ort === 'wald') {
    const orte = scatter(2600, W + 2.6, W + 15, () => ({ s: 0.6 + rnd() * 0.95 }), rnd)
    farne = instanced(farn(), 0x6f9448, 'tree', orte, orte.length); farne.userData.matOpts.vertexColors = true; farne.userData.castShadow = false
    const staemme = scatter(80, W + 9, W + 24, () => ({ s: 0.7 + rnd() * 0.7 }), rnd).filter(t => !blocked(t.x, t.z)).map(t => ({ ...t, y: t.y + 0.22 * t.s }))
    if (staemme.length) {
      const holz = new THREE.CylinderGeometry(0.32, 0.42, 5.4, 12, 6), a = holz.attributes.position, h = holz.attributes.uv
      for (let i = 0; i < a.count; i++) { const x = a.getX(i), y = a.getY(i), z = a.getZ(i), k = 1 + 0.07 * Math.sin(Math.atan2(z, x) * 5 + y * 1.3) + 0.05 * Math.sin(y * 3.1); a.setXYZ(i, x * k + 0.07 * Math.sin(y * 0.9), y, z * k); h.setXY(i, h.getX(i) * 2.4, h.getY(i) * 5.4) }
      holz.rotateZ(Math.PI / 2); holz.computeVertexNormals()
      applyMat(instanced(holz, null, 'trunk', staemme), 'fels_bemoost', { size: 1, tile: 2.2, role: 'trunk', tint: new THREE.Color(0.8, 0.66, 0.5) }) // Rinde mit Moosflecken
      instanced(new THREE.CylinderGeometry(0.345, 0.445, 4.6, 10, 1, true, 0, Math.PI).rotateZ(Math.PI / 2), 0x6b8a3c, 'tree', staemme).userData.castShadow = false // Moos auf der Oberseite
    }
    // Pfützen auf den flachen Stücken der Fahrbahn: dunkel und spiegelnd
    for (let k = 0; k < 400 && pfuetzen.length < 22; k++) {
      const s = startS + 20 + rnd() * (T.L - 40), d = (rnd() * 2 - 1) * (W - 2.4)
      if (T.at(s).k || [-5, -2, 0, 2, 5].some(q => T.featAt((s + q) % T.L))) continue
      const p = side(s, d); if (pfuetzen.some(q => Math.hypot(q.x - p.x, q.z - p.z) < 9)) continue
      pfuetzen.push({ ...p, s: 0.8 + rnd() * 0.9 })
    }
    if (pfuetzen.length) {
      const g = new THREE.CircleGeometry(1, 26).rotateX(-Math.PI / 2), a = g.attributes.position
      for (let i = 1; i < a.count; i++) { const w = Math.atan2(a.getZ(i), a.getX(i)), r = 1 + 0.13 * Math.sin(w * 3 + 1) + 0.09 * Math.sin(w * 5); a.setX(i, a.getX(i) * r); a.setZ(i, a.getZ(i) * r) }
      const m = new THREE.InstancedMesh(g, new THREE.MeshBasicMaterial(), pfuetzen.length), N = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0), dreh = new THREE.Quaternion(), H = T.height
      m.userData.role = 'glass'; m.userData.matOpts = { color: 0x3a3128, polygonOffset: true }; m.userData.castShadow = false; m.frustumCulled = false; m.name = 'pfuetzen'
      pfuetzen.forEach((p, i) => { N.set(H(p.x - 1, p.z) - H(p.x + 1, p.z), 2, H(p.x, p.z - 1) - H(p.x, p.z + 1)).normalize(); m.setMatrixAt(i, M.compose(P.set(p.x, p.y + 0.112, p.z), Q.setFromUnitVectors(UP, N).multiply(dreh.setFromAxisAngle(UP, p.yaw)), S.set(p.s, 1, p.s * 1.7))) })
      root.add(m)
    }
    for (const t of scatter(46, W + 8, W + 26, () => ({ s: 11 + rnd() * 9 }), rnd)) baenke.push({ ...t, ph: rnd() * 6.3 })
    if (baenke.length) nebel = wolkenFeld(root, baenke.length, { opacity: 0.2, name: 'bodennebel' })
  }

  const DUNST = new THREE.Color(0xccd8cc)
  function update(clock, camera, weit = Infinity) {
    const e = camera.position
    if (tuch) {
      fahnen.forEach((f, i) => {
        if (Math.hypot(f.x - e.x, f.z - e.z) > weit) return tuch.setMatrixAt(i, LEER)
        // geschwenkt: weiter Bogen aus dem Handgelenk, dazu Flattern
        E.set(0, f.r + 0.75 * Math.sin(clock * 1.9 + f.ph) + 0.12 * Math.sin(clock * 9 + f.ph), 0.14 * Math.sin(clock * 3.7 + f.ph))
        tuch.setMatrixAt(i, M.compose(P.set(f.x, f.y + f.h - 0.5, f.z), Q.setFromEuler(E), S.set(1, 1, 0.6 + 0.6 * Math.abs(Math.sin(clock * 5 + f.ph)))))
      })
      tuch.instanceMatrix.needsUpdate = true
    }
    if (rauch) {
      const n = stufe === 'low' ? 9 : JE, dick = stufe === 'low' ? 0.85 : 0.65 // weniger Wolken, dafür größer: bleibt eine Fahne statt einzelner Tupfer
      rauch.beginne(camera)
      fackeln.forEach((f, j) => {
        const nah = Math.hypot(f.x - e.x, f.z - e.z) < Math.min(weit, 190)
        for (let i = 0; i < JE; i++) {
          const id = j * JE + i
          if (!nah || i >= n) { rauch.leer(id); continue }
          const q = (clock * 0.23 + i / n + f.ph) % 1, a = i * 2.4 + f.ph * 6, g = dick * (0.7 + 4.2 * q) * smooth(0, 0.08, q) * (1 - smooth(0.72, 1, q))
          const weg = 0.6 + q * 3 + q * q * 7
          rauch.setze(id, f.x + Math.sin(a) * q * 0.9 + f.wx * weg, f.y + 1.9 + q * 5, f.z + Math.cos(a) * q * 0.9 + f.wz * weg, g, g, f.c, a + clock * 0.25)
        }
      })
      rauch.fertig()
    }
    if (nebel?.mesh.visible) {
      nebel.beginne(camera)
      baenke.forEach((t, i) => {
        const x = t.x + Math.sin(clock * 0.07 + t.ph) * 5, z = t.z + Math.cos(clock * 0.05 + t.ph) * 5, d = Math.hypot(x - e.x, z - e.z), k = smooth(7, 20, d) // vor der Linse auflösen
        if (k <= 0 || d > weit) return nebel.leer(i)
        nebel.setze(i, x, t.y + 1.5, z, t.s * k, 4.6 * k, DUNST)
      })
      nebel.fertig()
    }
  }
  return {
    update,
    setStyle(style) { rauch?.setStyle(style); nebel?.setStyle(style) },
    setQuality(q) { stufe = q; if (farne) farne.visible = q !== 'low'; if (nebel) nebel.mesh.visible = q !== 'low' },
    // Fährt (x, z) gerade durch eine Pfütze?
    pfuetze: (x, z) => pfuetzen.some(p => (p.x - x) ** 2 + (p.z - z) ** 2 < (p.s * 1.25) ** 2),
  }
}
