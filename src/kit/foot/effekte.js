// Sichtbare Schuss-Effekte: Einschläge (Loch, Funken, Staub), Leuchtspuren, Hülsen, Comic-Lautmalerei.
import * as THREE from 'three/webgpu'
import { fmat } from './mats.js'
import { clamp, entsorge } from './kontext.js'

const SURF_DUST = { stein: 0x9a958c, erde: 0x6e5038, gras: 0x5f6b3c, kies: 0x8c867a, holz: 0x7a5a3a, metall: 0xd8d0c0 }

export function createEffekte(S) {
  const { root, camera, fx, sfx, fhud, rnd, canvas } = S
  const mkV = new THREE.Vector3()
  // Comic: Lautmalerei über dem Geschehen („PENG!“)
  function pow(x, y, z, text) {
    if (S.style() !== 'comic') return
    const v = mkV.set(x, y, z).project(camera)
    if (v.z < 1 && Math.abs(v.x) < 1 && Math.abs(v.y) < 1) fhud.pow((v.x * 0.5 + 0.5) * canvas.clientWidth, (-v.y * 0.5 + 0.5) * canvas.clientHeight, text)
  }
  // Einschlag in der Welt: Loch, Funken, Staub
  const decals = new THREE.InstancedMesh(new THREE.PlaneGeometry(0.11, 0.11), fmat('decal', S.style()), 160)
  decals.userData.footMat = 'decal'; decals.count = 0; decals.frustumCulled = false; decals.receiveShadow = true; root.add(decals)
  let decalI = 0
  const dM = new THREE.Matrix4(), dQ = new THREE.Quaternion(), dS = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1)
  function impact(p, n, surf, mine, dist = 10) {
    const nn = new THREE.Vector3(n.x, n.y, n.z)
    dQ.setFromUnitVectors(Z, nn); dQ.multiply(new THREE.Quaternion().setFromAxisAngle(Z, rnd() * 6.28))
    dS.setScalar(0.7 + rnd() * 0.6)
    dM.compose(p.clone().addScaledVector(nn, 0.012), dQ, dS)
    decals.setMatrixAt(decalI, dM); decalI = (decalI + 1) % 160; decals.count = Math.max(decals.count, decalI); decals.instanceMatrix.needsUpdate = true
    const q = p.clone().addScaledVector(nn, 0.05)
    if (surf === 'metall' || surf === 'stein') fx.spawn(q, { n: surf === 'metall' ? 6 : 3, color: 0xffd08a, speed: 3.5, size: 0.035, life: 0.25, up: 1.5 })
    fx.spawn(q, { n: 2, color: SURF_DUST[surf] || 0x9a958c, speed: 0.8, size: 0.14, life: 0.5, up: 0.8, glow: false, gravity: -0.4 })
    fx.spawn(q, { n: 2, color: SURF_DUST[surf] || 0x9a958c, speed: 0.9, size: 0.32, life: 0.9, up: 0.5, glow: false, gravity: -0.3, soft: true, grow: 2.2 })
    if (mine) sfx.impact(dist, surf)
  }
  // Leuchtspuren: kurze, dünne Striche, die mit ~300 m/s fliegen (eine Instanz je Spur, ein Draw-Call)
  const trMesh = new THREE.InstancedMesh(new THREE.BoxGeometry(1, 1, 1).translate(0, 0, 0.5), fmat('tracer', S.style()), 48)
  trMesh.userData.footMat = 'tracer'; trMesh.count = 0; trMesh.frustumCulled = false; trMesh.castShadow = false; root.add(trMesh)
  const tracers = []
  function tracer(from, to, eigen = true) { // eigen = Schuss des Spielers (schneller, dünner), sonst Gegner
    const speed = eigen ? 320 : 230, w = eigen ? 0.014 : 0.018
    const d = to.clone().sub(from), dist = d.length(); if (dist < 0.5) return
    if (tracers.length >= 48) tracers.shift()
    tracers.push({ from: from.clone(), dir: d.divideScalar(dist), dist, t: 0, speed, w, len: Math.min(5, 1.5 + speed / 120) })
  }
  const trM = new THREE.Matrix4(), trQ = new THREE.Quaternion(), trS = new THREE.Vector3(), trP = new THREE.Vector3(), trZ = new THREE.Vector3(0, 0, 1), trV = new THREE.Vector3()
  function updateTracers(dt) {
    let n = 0
    for (let i = tracers.length - 1; i >= 0; i--) {
      const t = tracers[i]; t.t += dt
      const head = Math.min(t.dist, t.t * t.speed), tail = Math.max(0, head - t.len)
      if (tail >= t.dist - 0.01 || t.t > 2) { tracers.splice(i, 1); continue }
    }
    for (const t of tracers) {
      const head = Math.min(t.dist, t.t * t.speed), tail = Math.max(0, head - t.len), len = head - tail
      if (len < 0.05) continue
      trP.copy(t.from).addScaledVector(t.dir, tail)
      // nah an der Kamera: dünner (sonst füllt ein vorbeifliegendes Geschoss das Bild)
      // kürzester Abstand Kamera ↔ Strich (nicht nur die Enden: eine vorbeifliegende Kugel geht mittendurch)
      const cp = trV.copy(camera.position).sub(trP), along = clamp(cp.dot(t.dir), 0, len), near = cp.addScaledVector(t.dir, -along).length()
      if (near < 0.6) continue
      const w = t.w * clamp((near - 0.6) / 5, 0.06, 1)
      trQ.setFromUnitVectors(trZ, t.dir); trS.set(w, w, len); trM.compose(trP, trQ, trS); trMesh.setMatrixAt(n++, trM)
    }
    trMesh.count = n; trMesh.instanceMatrix.needsUpdate = true
  }
  // Hülsen: Instanzen, rein optisch
  const shellMesh = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.0055, 0.0055, 0.026, 6), fmat('brass', S.style()), 24)
  shellMesh.userData.footMat = 'brass'; shellMesh.count = 0; shellMesh.frustumCulled = false; root.add(shellMesh)
  const shells = []
  function ejectShell(pos, dir) { // pos = Auswurf der Waffe, dir = Blickrichtung des Schützen am Boden
    const r = new THREE.Vector3(-dir.z, 0, dir.x)
    // schnell nach rechts-vorn: die Hülse ist nur einen Augenblick nah vor der Kamera (sonst wirkt sie riesig)
    const v = r.multiplyScalar(2.8 + rnd() * 1.2).addScaledVector(dir, 0.3 + rnd() * 0.5); v.y = 1.3 + rnd() * 0.7
    if (shells.length >= 24) shells.shift()
    shells.push({ p: pos.clone(), v, rot: new THREE.Euler(rnd() * 6, rnd() * 6, rnd() * 6), spin: new THREE.Vector3(rnd() * 30, rnd() * 30, rnd() * 30), t: 0, floor: S.pl.pos.y + 0.01, bounced: false })
    sfx.shell(0.4 + rnd() * 0.2)
  }
  const huM = new THREE.Matrix4(), huQ = new THREE.Quaternion(), huS = new THREE.Vector3()
  function updateShells(dt) {
    const m = huM, q = huQ, one = huS
    for (let i = shells.length - 1; i >= 0; i--) {
      const s = shells[i]; s.t += dt
      if (s.t > 2.5) { shells.splice(i, 1); continue }
      s.v.y -= 9.81 * dt; s.p.addScaledVector(s.v, dt); s.rot.x += s.spin.x * dt; s.rot.y += s.spin.y * dt; s.rot.z += s.spin.z * dt
      if (s.p.y < s.floor) { s.p.y = s.floor; if (Math.abs(s.v.y) > 0.6) { s.v.y *= -0.35; s.v.x *= 0.5; s.v.z *= 0.5 } else { s.v.set(0, 0, 0); s.spin.set(0, 0, 0); s.rot.x = Math.PI / 2 } }
    }
    // dicht vor dem Auge kleiner zeichnen (die Waffe sitzt näher am Auge als in echt, die Hülse wirkte sonst riesig)
    for (let i = 0; i < shells.length; i++) { q.setFromEuler(shells[i].rot); one.setScalar(clamp(shells[i].p.distanceTo(camera.position) / 1.2, 0.35, 1)); m.compose(shells[i].p, q, one); shellMesh.setMatrixAt(i, m) }
    shellMesh.count = shells.length; shellMesh.instanceMatrix.needsUpdate = true
  }
  function effekteUpdate(dt) { updateShells(dt); updateTracers(dt) }
  function effekteDispose() { for (const m of [decals, trMesh, shellMesh]) entsorge(m); tracers.length = 0 }
  return { impact, tracer, shell: ejectShell, pow, update: effekteUpdate, dispose: effekteDispose }
}
