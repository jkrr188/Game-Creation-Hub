// Sichtbare Schuss-Effekte: Einschläge je Oberfläche (Loch, Funken, Splitter, Staub), Leuchtspuren, Hülsen, Comic-Lautmalerei.
import * as THREE from 'three/webgpu'
import { fmat } from './mats.js'
import { clamp, entsorge } from './kontext.js'

// Einschlag je Oberfläche: staub = Farbe der Wolke, brocken = Farbe der Splitter, n = Zahl der Splitter, funken = Zahl der
// Funken, loch = Einschussloch bleibt stehen. Gras und Kies sind Böden wie Erde, nur anders gefärbt.
const SURF = {
  stein: { staub: 0x9a958c, brocken: 0xbdb7ab, n: 3, funken: 2, loch: true },
  metall: { staub: 0xb8b4ac, brocken: 0x8e8e90, n: 0, funken: 7, loch: true },
  holz: { staub: 0x8a6a46, brocken: 0xc9a26c, n: 5, funken: 0, loch: true },
  glas: { staub: 0xdfeaf0, brocken: 0xcfe8ff, n: 7, funken: 0, loch: true, glanz: true },
  erde: { staub: 0x6e5038, brocken: 0x6a4c30, n: 5, funken: 0, loch: false },
  gras: { staub: 0x5f6b3c, brocken: 0x5a6a34, n: 5, funken: 0, loch: false },
  kies: { staub: 0x8c867a, brocken: 0xa39d92, n: 5, funken: 1, loch: false },
  koerper: { staub: 0x6a1010, brocken: 0x5e0b0b, n: 5, funken: 0, loch: false },
}
const KLANG = { gras: 'erde', kies: 'erde' }
const SPUR_SEK = 0.09 // Lebensdauer einer Leuchtspur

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
  const dM = new THREE.Matrix4(), dQ = new THREE.Quaternion(), dQ2 = new THREE.Quaternion(), dS = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1)
  const nn = new THREE.Vector3(), q = new THREE.Vector3(), wurf = { x: 0, y: 0, z: 0 }
  // p = Ort, n = Flächennormale, surf = 'stein' | 'metall' | 'holz' | 'glas' | 'erde' | 'koerper' (auch 'gras', 'kies'),
  // mine = mit Klang (Schuss des Spielers), dist = Entfernung zum Hörer, gross = großes Loch und mehr Splitter (schwere Kaliber, Kopf)
  function impact(p, n, surf, mine, dist = 10, gross = false) {
    const A = SURF[surf] || SURF.stein, k = gross ? 1.6 : 1
    nn.set(n.x, n.y, n.z)
    if (A.loch) {
      dQ.setFromUnitVectors(Z, nn); dQ.multiply(dQ2.setFromAxisAngle(Z, rnd() * 6.28))
      dS.setScalar((0.7 + rnd() * 0.6) * (gross ? 2.1 : 1))
      dM.compose(q.copy(p).addScaledVector(nn, 0.012), dQ, dS)
      decals.setMatrixAt(decalI, dM); decalI = (decalI + 1) % 160; decals.count = Math.max(decals.count, decalI || 160); decals.instanceMatrix.needsUpdate = true
    }
    q.copy(p).addScaledVector(nn, 0.05)
    // alles fliegt von der Fläche weg
    wurf.x = nn.x * 1.6; wurf.y = nn.y * 1.6; wurf.z = nn.z * 1.6
    if (surf === 'koerper') {
      fx.spawn(q, { n: gross ? 9 : 5, color: A.brocken, speed: 2.5, size: 0.07, life: 0.45, up: 1.2, glow: false, gravity: 9 })
      if (mine) fx.spawn(q, { n: 1, color: A.staub, speed: 0.4, size: gross ? 0.4 : 0.28, life: 0.35, up: 0.2, glow: false, gravity: 0.5, soft: true, grow: 1.6 })
    } else {
      if (A.funken) fx.spawn(q, { n: Math.round(A.funken * k), color: 0xffd08a, speed: 3.5, size: 0.035, life: surf === 'metall' ? 0.32 : 0.22, up: 1.5, vel: wurf })
      if (A.n) fx.spawn(q, { n: Math.round(A.n * k), color: A.brocken, speed: 1.6, size: 0.045 * k, life: 0.55, up: 1, glow: !!A.glanz, gravity: 9, vel: wurf })
      if (surf !== 'glas') fx.spawn(q, { n: surf === 'metall' ? 1 : 2, color: A.staub, speed: 0.9, size: (surf === 'metall' ? 0.18 : 0.32) * k, life: surf === 'metall' ? 0.45 : 0.9, up: 0.5, glow: false, gravity: -0.3, soft: true, grow: 2.2 })
    }
    if (mine) sfx.impact(KLANG[surf] || surf, dist)
  }
  // Austritt hinter durchschlagener Deckung: Splitter und Staub in Schussrichtung, kein Loch
  function austritt(p, dir, surf) {
    const A = SURF[surf] || SURF.stein
    wurf.x = dir.x * 4; wurf.y = dir.y * 4; wurf.z = dir.z * 4
    fx.spawn(p, { n: A.n + 3, color: A.brocken, speed: 1.4, size: 0.045, life: 0.6, up: 0.6, glow: !!A.glanz, gravity: 9, vel: wurf })
    fx.spawn(p, { n: 2, color: A.staub, speed: 0.6, size: 0.3, life: 0.8, up: 0.3, glow: false, gravity: -0.2, soft: true, grow: 2.2, vel: wurf })
  }
  // Leuchtspuren: ein gestreckter Streifen je Schuss, der in 0,09 s von der Mündung zum Ziel schießt und dabei dünner
  // wird (eine Instanz je Spur, ein Draw-Call). Die Spitze ist nach einem Drittel der Zeit am Ziel, das Ende zieht nach.
  const trMesh = new THREE.InstancedMesh(new THREE.BoxGeometry(1, 1, 1).translate(0, 0, 0.5), fmat('tracer', S.style()), 48)
  trMesh.userData.footMat = 'tracer'; trMesh.count = 0; trMesh.frustumCulled = false; trMesh.castShadow = false; root.add(trMesh)
  const tracers = [], frei = [] // frei = abgelaufene Spuren zum Wiederverwenden
  function tracer(from, to, eigen = true) { // eigen = Schuss des Spielers (dünner), sonst Gegner
    const dx = to.x - from.x, dy = to.y - from.y, dz = to.z - from.z, dist = Math.hypot(dx, dy, dz); if (dist < 0.5) return
    const t = tracers.length >= 48 ? tracers.shift() : frei.pop() || { from: new THREE.Vector3(), dir: new THREE.Vector3() }
    t.from.copy(from); t.dir.set(dx / dist, dy / dist, dz / dist); t.dist = dist; t.t = 0; t.w = eigen ? 0.016 : 0.022; t.len = Math.min(dist, eigen ? 22 : 30)
    tracers.push(t)
  }
  const trM = new THREE.Matrix4(), trQ = new THREE.Quaternion(), trS = new THREE.Vector3(), trP = new THREE.Vector3(), trZ = new THREE.Vector3(0, 0, 1), trV = new THREE.Vector3()
  function updateTracers(dt) {
    let n = 0
    for (let i = tracers.length - 1; i >= 0; i--) {
      const t = tracers[i]
      if (t.t >= SPUR_SEK) { frei.push(t); tracers.splice(i, 1) } else t.neu = t.t === 0
    }
    for (const t of tracers) {
      // das erste Bild zeigt den Streifen schon ein Stück weit (sonst sähe man bei 60 Bildern nur zwei Zustände)
      t.t += t.neu ? Math.min(dt, SPUR_SEK * 0.4) : dt
      const u = Math.min(1, t.t / SPUR_SEK), head = t.dist * Math.min(1, u * 3), tail = Math.max(0, head - t.len * (1 - u)), len = head - tail
      if (len < 0.05) continue
      trP.copy(t.from).addScaledVector(t.dir, tail)
      // nah an der Kamera: dünner (sonst füllt ein vorbeifliegendes Geschoss das Bild)
      // kürzester Abstand Kamera ↔ Strich (nicht nur die Enden: eine vorbeifliegende Kugel geht mittendurch)
      const cp = trV.copy(camera.position).sub(trP), along = clamp(cp.dot(t.dir), 0, len), near = cp.addScaledVector(t.dir, -along).length()
      if (near < 0.6) continue
      const w = t.w * clamp((near - 0.6) / 5, 0.06, 1) * (1 - 0.7 * u)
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
  function effekteUpdate(dt) { updateShells(dt); updateTracers(dt); const pl = S.pl; if (pl) sfx.hoerer(pl.pos.x, pl.pos.z, pl.yaw) }
  function effekteDispose() { for (const m of [decals, trMesh, shellMesh]) entsorge(m); tracers.length = 0; frei.length = 0 }
  return { impact, austritt, tracer, shell: ejectShell, pow, update: effekteUpdate, dispose: effekteDispose }
}
