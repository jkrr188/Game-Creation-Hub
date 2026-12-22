// Soldaten, Polizei, Rebellen und Zivilisten: ein SkinnedMesh (1 Draw-Call) mit Knochen; Körper und Uniform baut figur.js.
// Blickrichtung +Z, Füße auf y = 0. pose(s, st) stellt Gehen, Sprinten, Knien, Zielen, Spähen, Blindfeuer, Wurf, Schild,
// Treffer und Umfallen. Die Waffe hat einen eigenen Knochen, beide Hände greifen sie (Arme werden dafür ausgerechnet).
import * as THREE from 'three/webgpu'
import { fmesh } from './mats.js'
import { BONES, B, WAFFEN, SQUADS, baueFigur, hatStil } from './figur.js'

export { SQUADS } from './figur.js'

const geoCache = new Map()
// Geometrie je Uniform, Stil und Feinheit (2 nah · 1 fern · 0 Retro), einmal gebaut und für alle geteilt
function geometrie(squad, style, stufe) {
  if (!SQUADS[squad]) squad = 'stadt'
  if (style === 'retro') stufe = 0
  const key = squad + '|' + (hatStil(squad, style) ? style : '') + '|' + stufe
  let g = geoCache.get(key); if (!g) geoCache.set(key, g = baueFigur(squad, style, stufe))
  return g
}
// Uniformen vorab bauen, damit im Einsatz nichts stockt, wenn eine neue Art dazukommt
export function vorbauen(squads, style, fein = true) { for (const q of squads) { if (fein) geometrie(q, style, 2); geometrie(q, style, 1) } }
// Mündungsfeuer: zwei gekreuzte Flächen, für alle Soldaten dieselbe Geometrie
let blitzGeo = null
function blitzGeometrie() {
  if (blitzGeo) return blitzGeo
  const pos = [], idx = []
  for (const [ax, ay] of [[1, 0], [0, 1], [0.7, 0.7], [-0.7, 0.7]]) {
    const n = pos.length / 3, b = 0.075
    pos.push(-ax * b, -ay * b, 0, ax * b, ay * b, 0, ax * b * 0.25, ay * b * 0.25, 0.3, -ax * b * 0.25, -ay * b * 0.25, 0.3)
    idx.push(n, n + 1, n + 2, n, n + 2, n + 3, n + 2, n + 1, n, n + 3, n + 2, n)
  }
  blitzGeo = new THREE.BufferGeometry()
  blitzGeo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); blitzGeo.setIndex(idx); blitzGeo.computeVertexNormals()
  return blitzGeo
}
const KUGEL = new THREE.Sphere(new THREE.Vector3(0, 0.9, 0), 2.2) // feste Hülle fürs Ausblenden: steht, duckt, liegt
export function buildSoldier(style, squad = 'stadt', stufe = 2) {
  const geo = geometrie(squad, style, stufe), bau = (SQUADS[squad] || SQUADS.stadt).bau, w = WAFFEN[bau.waffe]
  const bones = BONES.map(([n, , pos]) => { const b = new THREE.Bone(); b.name = n; b.position.set(...pos); return b })
  BONES.forEach(([, parent], i) => { if (parent >= 0) bones[parent].add(bones[i]) })
  const mesh = fmesh(geo, 'soldier', style)
  const sk = new THREE.SkinnedMesh(geo, mesh.material); sk.userData.footMat = 'soldier'
  sk.add(bones[0]); sk.updateMatrixWorld(true)
  sk.bind(new THREE.Skeleton(bones))
  sk.castShadow = true; sk.receiveShadow = true
  sk.boundingSphere = KUGEL.clone() // sonst rechnet three die Hülle je Bild aus allen Knochen neu
  const root = new THREE.Group(), fall = new THREE.Group(); fall.add(sk); root.add(fall)
  const mz = new THREE.Object3D(); if (w) mz.position.set(...w.muendung); bones[B.waffe].add(mz)
  // Mündungsfeuer (klein, aus dem vorhandenen Leucht-Material); pose() schaltet es über st.blitz, das Aufblitzen des Zielfernrohrs über st.glanz
  let blitz = null
  if (w) {
    blitz = fmesh(blitzGeometrie(), 'flash', style); blitz.visible = false
    blitz.castShadow = blitz.receiveShadow = false; blitz.userData.castShadow = false; mz.add(blitz)
  }
  root.userData = { infected: squad === 'infected', sk, fall, bones: Object.fromEntries(BONES.map(([n], i) => [n, bones[i]])), muzzle: mz, blitz, squad, style, stufe, waffe: w || null, pistole: bau.waffe === 'pistole', schild: !!bau.schild }
  return root
}

// Uniform, Stil oder Feinheit wechseln (gleiche Knochen, andere Geometrie)
export function setSquad(root, squad = 'stadt', style = root.userData.style, stufe = root.userData.stufe) {
  const u = root.userData
  if (u.squad === squad && u.style === style && u.stufe === stufe) return
  u.squad = squad; u.style = style; u.stufe = stufe
  u.sk.geometry = geometrie(squad, style, stufe)
}
const lerp = (a, b, t) => a + (b - a) * t
// Arm mit zwei Gliedern: von der Schulter s zum Griffpunkt z (beides im Raum des Oberkörpers), Ellbogen Richtung (px, py, pz)
const OBER = 0.27, UNTER = 0.25, RUNTER = new THREE.Vector3(0, -1, 0)
const vZ = new THREE.Vector3(), vE = new THREE.Vector3(), vP = new THREE.Vector3(), qA = new THREE.Quaternion(), qB = new THREE.Quaternion(), qAlt = new THREE.Quaternion(), eul = new THREE.Euler()
const mG = new THREE.Matrix4(), vG = new THREE.Vector3()
function greife(arm, unter, zx, zy, zz, px, py, pz, k) {
  const s = arm.position
  vZ.set(zx - s.x, zy - s.y, zz - s.z)
  let d = vZ.length(); const max = OBER + UNTER - 0.004
  if (d > max) { vZ.multiplyScalar(max / d); d = max } else if (d < 0.06) d = 0.06
  const a = (OBER * OBER - UNTER * UNTER + d * d) / (2 * d), h = Math.sqrt(Math.max(0, OBER * OBER - a * a))
  vE.copy(vZ).divideScalar(d); vP.set(px, py, pz).addScaledVector(vE, -(px * vE.x + py * vE.y + pz * vE.z)).normalize()
  vP.multiplyScalar(h).addScaledVector(vE, a) // Ellbogen
  vE.copy(vP).divideScalar(OBER); qA.setFromUnitVectors(RUNTER, vE)
  vE.copy(vZ).sub(vP).normalize(); qB.setFromUnitVectors(RUNTER, vE).premultiply(qAlt.copy(qA).invert())
  if (k >= 1) { arm.quaternion.copy(qA); unter.quaternion.copy(qB) } else { arm.quaternion.slerp(qA, k); unter.quaternion.slerp(qB, k) }
}
// Waffe, Schild und Hände. aim 0.35 = locker vor der Brust, 1 = an der Schulter. Alles im Raum des Oberkörpers, dreh = dessen Drehung
function haltung(u, b, st, aim, sp, bl, hit, sw, dreh) {
  const w = u.waffe, W = b.waffe, z = Math.max(0, Math.min(1, (aim - 0.4) / 0.6)), zs = z * z * (3 - 2 * z), c = Math.cos(-dreh), s = Math.sin(-dreh)
  let x, y, t, rx, ry, rz
  if (u.schild) { // Pistole am Schildrand; mit Schild unten wird sie gestreckt gehalten
    const auf = Math.max(st.offen || 0, st.schildWeg || 0) * zs
    x = lerp(-0.25, -0.1, auf); y = lerp(0.12, 0.36, auf); t = lerp(0.2, 0.44, auf); rx = lerp(0.35, 0.02, auf); ry = lerp(0.25, 0.03, auf); rz = 0
    const S = b.schild, weg = st.schildWeg || 0
    if (weg >= 1) S.scale.setScalar(0.0001)
    else { // Schild: vor dem Körper, beim Schießen zur linken Seite gekippt, zerbrochen fällt er
      S.scale.setScalar(1); S.position.set(lerp(0.02, 0.37, st.offen || 0), lerp(0.15, 0.09, st.offen || 0) - weg * 0.6 + Math.abs(sw) * 0.012, lerp(0.44, 0.33, st.offen || 0) + weg * 0.3)
      S.rotation.set(-0.04 + hit * 0.12 + weg * 1.3 + (st.stoss || 0) * -0.16, lerp(0.02, 0.62, st.offen || 0), lerp(0, -0.1, st.offen || 0))
    }
  } else if (u.pistole) { x = lerp(-0.1, -0.02, zs); y = lerp(0.02, 0.36, zs); t = lerp(0.26, 0.46, zs); rx = lerp(0.8, 0.02, zs); ry = lerp(0.3, 0, zs); rz = 0 }
  else { x = lerp(-0.13, -0.085, zs); y = lerp(0.1, 0.355, zs); t = lerp(0.22, 0.29, zs); rx = lerp(0.42, 0.0, zs); ry = lerp(0.95, 0.02, zs); rz = lerp(-0.25, 0, zs) }
  // Sprint: quer vor der Brust, wippt mit · Blindfeuer: über den Kopf gehoben · Treffer: reißt weg
  y += -0.04 * sp + bl * 0.26 - hit * 0.06 + Math.abs(sw) * 0.012; x += sw * 0.02 * (1 - zs * 0.6); t += -0.02 * sp + bl * 0.05 - hit * 0.03; ry += sp * 0.7 + hit * 0.35; rx += hit * 0.4 + bl * 0.12; rz += bl * 0.5
  if (st.blitz > 0) { t -= 0.018; rx -= 0.03 }
  // gegen die Drehung des Oberkörpers: der Lauf zeigt immer nach vorn
  W.position.set(x * c + t * s, y, -x * s + t * c)
  W.quaternion.setFromEuler(eul.set(rx, ry, rz)).premultiply(qAlt.setFromAxisAngle(HOCH, -dreh))
  mG.compose(W.position, W.quaternion, EINS)
  vG.set(0, -0.045, -0.015).applyMatrix4(mG); greife(b.armR, b.foreR, vG.x, vG.y, vG.z, -0.75, -0.65, -0.25, 1)
  if (u.schild && !(st.schildWeg > 0.2)) { const S = b.schild; vG.set(0, 0.05, -0.15).applyQuaternion(S.quaternion).add(S.position); greife(b.armL, b.foreL, vG.x, vG.y - 0.12, vG.z, 0.6, -0.7, -0.1, 1) }
  else { vG.set(w.vorn[0], w.vorn[1], w.vorn[2]).applyMatrix4(mG); greife(b.armL, b.foreL, vG.x, vG.y, vG.z, 0.55, -0.85, 0, 1) }
}
const HOCH = new THREE.Vector3(0, 1, 0), EINS = new THREE.Vector3(1, 1, 1)
// st: { walk (0..1 Tempo), phase, crouch (0..1), aim (0..1), pitch, hitT, hitSide, dead (0..1), deadDir (±1), deadSide (±1) }
// Dazu, alles freiwillig (ohne diese Felder sieht der Soldat aus wie immer):
//   sprint 0..1 (vorgebeugt, Waffe gesenkt) · lean -1..1 (späht seitlich aus der Deckung) · blind 0..1 (Kopf unten, Waffe über
//   die Deckung) · throw 1→0 (Wurf: ausholen, schleudern) · hitDir (Winkel der Kugel gegen die Blickrichtung: taumelt in
//   Schussrichtung) · deadVar 1 (sackt zur Seite weg statt nach hinten oder vorn) · blitz > 0 (Mündungsfeuer) ·
//   schatten true/false (Schattenwurf, z. B. aus ab 40 m) · zeit, eigen (Atmen) · offen 0..1 (Schild zur Seite) · schildWeg 0..1
//   (Schild zerbrochen) · stoss 0..1 (Schild fängt Kugeln) · glanz 0..1 (Zielfernrohr blitzt, bevor der Scharfschütze schießt)
export function pose(s, st) {
  const u = s.userData, b = u.bones, w = st.walk, ph = st.phase
  const sp = st.sprint || 0, bl = st.blind || 0, ln = st.lean || 0
  const cr = st.crouch * (1 - 0.4 * bl), aim = st.aim * (1 - 0.6 * sp)
  const sw = Math.sin(ph) * w, weit = 0.6 + 0.3 * sp
  // Beine
  const kn = cr * (1 - w), ho = cr * w, stand = (1 - w) * (1 - cr) // stehend geduckt: rechtes Knie am Boden; im Gehen in die Hocke
  b.legL.rotation.set(-sw * weit - ho * 1.25 - kn * 1.52 - stand * 0.2, stand * 0.12, stand * 0.07 + kn * 0.12); b.legR.rotation.set(sw * weit - ho * 1.25 + kn * 0.06 + stand * 0.16, -stand * 0.3, -stand * 0.08 - kn * 0.1)
  b.shinL.rotation.set(Math.max(0, Math.sin(ph + 1.2)) * (0.9 + 0.4 * sp) * w + ho * 2.0 + kn * 1.5 + stand * 0.12, 0, 0)
  b.shinR.rotation.set(Math.max(0, Math.sin(ph + 1.2 + Math.PI)) * (0.9 + 0.4 * sp) * w + ho * 2.0 + kn * 1.5 + stand * 0.06, 0, 0)
  b.hips.position.y = 0.95 - ho * 0.4 - kn * 0.42 - stand * 0.008 - Math.abs(Math.sin(ph)) * (0.03 + 0.02 * sp) * w
  b.hips.position.x = -ln * 0.1
  b.hips.rotation.set(cr * 0.15 + sp * 0.12, Math.sin(ph) * 0.08 * w, 0)
  // Oberkörper: zielen (Neigung nach pitch), Treffer zuckt – mit hitDir in Richtung der Kugel
  // Der Schlag sitzt sofort (erste 30 ms) und federt dann aus: Schulter reißt herum, Kopf folgt, Knie geben kurz nach
  const ha = 0.3 - Math.max(0, st.hitT), hit = st.hitT > 0 ? Math.min(1, ha / 0.03 + 0.45) * Math.max(0, 1 - ha / 0.3) ** 1.3 * 1.35 : 0
  let hx = hit * 0.25, hy = hit * 0.3 * st.hitSide, hz = 0
  if (st.hitDir != null) { hx = hit * 0.32 * Math.cos(st.hitDir); hy = hit * 0.22 * Math.sin(st.hitDir); hz = -hit * 0.3 * Math.sin(st.hitDir) }
  const atem = Math.sin((st.zeit || 0) * 1.7 + (st.eigen || 0)) * 0.012 * (1 - 0.6 * aim), dreh = u.waffe && !u.schild ? -0.46 * aim : 0 // beim Zielen steht die linke Schulter vorn
  b.spine.rotation.set(-st.pitch * aim + cr * 0.12 + hx + 0.05 * aim + atem + sp * 0.3 - bl * 0.32, Math.sin(ph) * 0.05 * w + hy + dreh, hz + ln * 0.34)
  const ks = st.hitKopf ? 2.1 : -0.7 // Kopftreffer schleudert den Kopf mit, sonst bleibt er kurz zurück
  b.head.rotation.set(0.05 - sp * 0.22 + bl * 0.75 + hx * ks + 0.06 * aim, hy * ks * 0.8 - dreh, -ln * 0.28 + hz * ks * 0.7 + (u.waffe && !u.pistole ? -0.12 * aim : 0))
  if (hit > 0) { b.shinL.rotation.x += hit * 0.4; b.shinR.rotation.x += hit * 0.3; b.legL.rotation.x -= hit * 0.22; b.legR.rotation.x -= hit * 0.16; b.hips.position.y -= hit * 0.045; b.hips.rotation.y += hy * 0.5 }
  // Arme halten das Gewehr (aim = 1) oder hängen locker (0)
  b.armR.rotation.set(lerp(sw * 0.4 + 0.1, -1.05, aim), lerp(0, 0.25, aim), lerp(0.05, -0.1, aim))
  b.foreR.rotation.set(lerp(-0.42, -0.75, aim), 0, 0)
  b.armL.rotation.set(lerp(-sw * 0.4 + 0.1, -1.25, aim), lerp(0, -0.55, aim), lerp(-0.05, 0.25, aim))
  b.foreL.rotation.set(lerp(-0.42, -0.55, aim), 0, 0)
  if (hit > 0) { b.armR.rotation.x += hit * 0.38; b.armR.rotation.z -= hit * 0.2; b.armL.rotation.x += hit * 0.5; b.armL.rotation.z += hit * 0.3; b.foreL.rotation.x -= hit * 0.3 } // Waffe wird weggerissen
  if (u.waffe) haltung(u, b, st, aim, sp, bl, hit, sw, dreh)
  // Wurf: der linke Arm holt über den Kopf aus und schleudert nach vorn, der Körper dreht mit
  const th = st.throw || 0
  if (th > 0) {
    const a = 1 - th, aus = a < 0.5 ? a / 0.5 : 1, vor = a < 0.5 ? 0 : Math.min(1, (a - 0.5) / 0.25), ruh = a > 0.75 ? (a - 0.75) / 0.25 : 0
    const k = aus * (1 - ruh)
    b.armL.quaternion.slerp(qAlt.setFromEuler(eul.set(lerp(-3.3, -0.9, vor), 0, 0.35)), k)
    b.foreL.quaternion.slerp(qAlt.setFromEuler(eul.set(lerp(-1.3, -0.1, vor), 0, 0)), k)
    b.spine.rotation.y += k * lerp(0.45, -0.3, vor); b.spine.rotation.x += k * vor * 0.25
  }
  if (u.infected) {
    b.head.rotation.z = 0.24 + sw * 0.09
    b.spine.rotation.x += 0.28
    b.armR.rotation.x = -1.32 + sw * 0.25 - (st.swipe || 0) * 2
    b.armL.rotation.x = -1.18 - sw * 0.35
    b.foreR.rotation.x = b.foreL.rotation.x = -0.32
  }
  // Umfallen: ganzer Körper kippt nach hinten/vorn (Knie knicken, Arme fliegen) oder sackt zur Seite weg (deadVar 1)
  const d = st.dead
  if (d > 0) {
    const e = d < 1 ? 1 - Math.pow(1 - d, 3) : 1
    if (u.waffe) { // die Waffe rutscht aus den Händen und liegt neben ihm
      const f = Math.min(1, e * 1.3); b.waffe.position.lerp(vZ.set(-0.42, 0.02, -0.07 * st.deadDir), f); b.waffe.quaternion.slerp(qAlt.setFromEuler(eul.set(1.1, 0.5, 1.35)), f)
      if (u.schild) { b.schild.position.lerp(vZ.set(0.34, 0.25, 0.16 * st.deadDir), f); b.schild.quaternion.slerp(qAlt.setFromEuler(eul.set(0, 0.35 * st.deadDir, 0.3)), f) }
    }
    const bounce = d > 0.75 && d < 1 ? Math.sin((d - 0.75) * 4 * Math.PI) * 0.06 : 0
    if (st.deadVar === 1) {
      const seite = st.deadSide || 1, knie = Math.min(1, e * 2.2) // erst in die Knie, dann auf die Seite
      u.fall.rotation.set(-e * 0.18 * st.deadDir, 0, e * 1.5 * seite + bounce)
      b.legL.rotation.x = -knie * 0.9; b.legR.rotation.x = -knie * 0.55; b.shinL.rotation.x = knie * 1.5; b.shinR.rotation.x = knie * 1.1
      b.armL.rotation.set(-e * 0.7, 0, e * 0.5); b.armR.rotation.set(-e * 1.1, 0, -e * 0.3)
      b.foreL.rotation.x = -e * 1.3; b.foreR.rotation.x = -e * 0.9
      b.spine.rotation.set(e * 0.35, 0, -e * 0.2 * seite); b.head.rotation.set(e * 0.3, 0, e * 0.35 * seite)
      b.hips.position.y = lerp(b.hips.position.y, 0.3, e * 0.8)
    } else {
      u.fall.rotation.set(-e * 1.5 * st.deadDir + bounce, 0, e * 0.25 * st.deadSide)
      b.legL.rotation.x += e * 0.5; b.shinL.rotation.x += e * 0.7
      b.armL.rotation.set(-e * 2.4, 0, e * 0.8); b.armR.rotation.set(-e * 2.0, 0, -e * 0.9)
      b.head.rotation.x = e * 0.4 * st.deadDir
      b.hips.position.y = lerp(b.hips.position.y, 0.2, e * 0.75)
    }
  } else u.fall.rotation.set(0, 0, 0)
  if (u.blitz) {
    const an = st.blitz > 0 && !(d > 0)
    if (u.blitz.visible !== an) u.blitz.visible = an
    const gl = !an && st.glanz > 0 && !(d > 0)
    if (gl) { u.blitz.visible = true; u.blitz.position.set(0, 0.07, -0.66); u.blitz.rotation.z = (st.zeit || 0) * 3; u.blitz.scale.set(1, 1, 0.12).multiplyScalar(0.25 + st.glanz * 0.75 + Math.sin((st.zeit || 0) * 40) * 0.12) } else if (an) u.blitz.position.set(0, 0, 0)
    if (an) { u.blitz.rotation.z = ph * 7; u.blitz.scale.setScalar(0.8 + (Math.sin(ph * 13) + 1) * 0.25) }
  }
  if (st.schatten != null && u.sk.castShadow !== st.schatten) u.sk.castShadow = st.schatten
}
