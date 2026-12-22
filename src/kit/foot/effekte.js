// Sichtbare Schuss-Effekte: Einschläge je Oberfläche (Loch, Funken, Splitter, Staub), Leuchtspuren, Hülsen, Comic-Lautmalerei.
import * as THREE from 'three/webgpu'
import { fmat } from './mats.js'
import { createTeilchen } from './teilchen.js'
import { dreh } from './parts.js'
import { clamp, entsorge } from './kontext.js'

// Einschlag je Oberfläche: staub = Farbe der Wolke, brocken = Farbe der Splitter, n = Zahl der Splitter, funken = Zahl der
// Funken, loch = Bild des Einschusslochs (0 Stein, 1 Blech, 2 Holz, 3 Glas, −1 keins). Gras und Kies sind Böden wie Erde, nur anders gefärbt.
const SURF = {
  stein: { staub: 0xc9c2b4, brocken: 0xcfc8ba, n: 8, funken: 3, loch: 0 },
  metall: { staub: 0xb8b4ac, brocken: 0x8e8e90, n: 0, funken: 11, loch: 1 },
  holz: { staub: 0xb39468, brocken: 0xd8b27c, n: 9, funken: 0, loch: 2, lang: 3.5 },
  glas: { staub: 0xdfeaf0, brocken: 0xd6ecf5, n: 12, funken: 2, loch: 3 },
  erde: { staub: 0x6e5038, brocken: 0x5a4028, n: 9, funken: 0, loch: -1, boden: true },
  gras: { staub: 0x6a6a44, brocken: 0x4c4a2a, n: 9, funken: 0, loch: -1, boden: true },
  kies: { staub: 0x9c968a, brocken: 0xa39d92, n: 10, funken: 1, loch: -1, boden: true },
  koerper: { staub: 0x6a1512, brocken: 0x560c0a, n: 4, funken: 0, loch: -1 },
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
  const T = createTeilchen(root, camera, S.rndBild)
  // Einschlag in der Welt: Loch, Funken, Staub
  const LOECHER = 220, lochGeo = new THREE.PlaneGeometry(0.15, 0.15), zelle = new THREE.InstancedBufferAttribute(new Float32Array(LOECHER * 2), 2); lochGeo.setAttribute('zelle', zelle)
  const decals = new THREE.InstancedMesh(lochGeo, fmat('decal', S.style()), LOECHER)
  decals.userData.footMat = 'decal'; decals.count = 0; decals.frustumCulled = false; decals.receiveShadow = true; decals.renderOrder = 1; root.add(decals)
  let decalI = 0
  const dM = new THREE.Matrix4(), dQ = new THREE.Quaternion(), dQ2 = new THREE.Quaternion(), dS = new THREE.Vector3(), Z = new THREE.Vector3(0, 0, 1)
  const nn = new THREE.Vector3(), q = new THREE.Vector3(), wurf = { x: 0, y: 0, z: 0 }
  // Vorgaben je Teilchen-Art: ein Satz Objekte, je Einschlag nur neu gefüllt
  const oS = { farbe: 0, streu: 0.5, dauer: 0.9, gr: 0.1, wachs: 4, auf: 0.2, deck: 0.5, bremse: 5 }, oJ = { ...oS }, oF = { farbe: 0xffc06a, streu: 3, dauer: 0.28, dick: 0.006, schwere: 9, boden: 0 }, oB = { farbe: 0, streu: 1.6, dauer: 1.3, gr: 0.02, schwere: 9.8, lang: 0, boden: 0 }
  const stoss = v => { wurf.x = nn.x * v; wurf.y = nn.y * v; wurf.z = nn.z * v; return wurf }
  // p = Ort, n = Flächennormale, surf = 'stein' | 'metall' | 'holz' | 'glas' | 'erde' | 'koerper' (auch 'gras', 'kies'),
  // mine = mit Klang (Schuss des Spielers), dist = Entfernung zum Hörer, gross = großes Loch und mehr Splitter (schwere Kaliber, Kopf)
  function impact(p, n, surf, mine, dist = 10, gross = false) {
    const A = SURF[surf] || SURF.stein, k = gross ? 1.5 : 1, boden = Math.min(p.y, S.pl?.pos.y ?? p.y) + 0.012
    nn.set(n.x, n.y, n.z)
    if (A.loch >= 0) {
      dQ.setFromUnitVectors(Z, nn); dQ.multiply(dQ2.setFromAxisAngle(Z, rnd() * 6.28))
      dS.setScalar((0.75 + rnd() * 0.55) * (gross ? 1.9 : 1) * (A.loch === 1 ? 0.62 : A.loch === 3 ? 1.7 : 1))
      dM.compose(q.copy(p).addScaledVector(nn, 0.006), dQ, dS)
      decals.setMatrixAt(decalI, dM); zelle.setXY(decalI, A.loch % 2 * 0.5, A.loch < 2 ? 0.5 : 0); zelle.needsUpdate = true
      decalI = (decalI + 1) % LOECHER; decals.count = Math.max(decals.count, decalI || LOECHER); decals.instanceMatrix.needsUpdate = true
    }
    q.copy(p).addScaledVector(nn, 0.03)
    // weit weg etwas größer zeichnen: der Treffer bleibt auch auf 60 m als Wölkchen lesbar
    const fern = 1 + clamp((dist - 12) / 50, 0, 1) * 1.1
    if (surf === 'koerper') {
      oS.farbe = A.staub; oS.streu = 0.7; oS.dauer = 0.34; oS.gr = (gross ? 0.1 : 0.07) * fern; oS.wachs = 3; oS.auf = -0.6; oS.deck = 0.75; oS.bremse = 6; T.staub(q, stoss(1.3), gross ? 4 : 2, oS)
      oJ.farbe = 0x8a8478; oJ.streu = 0.4; oJ.dauer = 0.5; oJ.gr = 0.07 * fern; oJ.wachs = 3; oJ.auf = 0; oJ.deck = 0.3; oJ.bremse = 5; T.staub(q, stoss(0.8), 1, oJ) // Staub aus der Uniform
      oB.farbe = A.brocken; oB.streu = 1.8; oB.dauer = 0.5; oB.gr = 0.014 * fern; oB.lang = 0; oB.boden = boden; T.splitter(q, stoss(1.6), gross ? 8 : A.n, oB)
    } else {
      const auf = A.boden ? 2.6 : 1.7
      if (A.funken) { oF.streu = surf === 'metall' ? 4.5 : 2.6; oF.dauer = surf === 'metall' ? 0.34 : 0.18; oF.dick = 0.008 * fern; oF.boden = boden; T.funkeln(q, stoss(surf === 'metall' ? 5 : 3.5), A.funken * k, oF) }
      if (A.n) { oB.farbe = A.brocken; oB.streu = surf === 'glas' ? 2.2 : 1.5; oB.dauer = 1.5; oB.gr = (surf === 'glas' ? 0.014 : A.lang ? 0.014 : 0.021) * k * Math.sqrt(fern); oB.lang = A.lang || 0; oB.boden = boden; T.splitter(q, stoss(auf * 1.1), A.n * k, oB) }
      // Staubstoß senkrecht aus der Wand, danach eine träge Wolke, die stehen bleibt
      oJ.farbe = A.staub; oJ.streu = 0.35; oJ.dauer = surf === 'metall' ? 0.3 : 0.5; oJ.gr = 0.075 * k * fern; oJ.wachs = 3.8; oJ.auf = A.boden ? -3 : 0; oJ.deck = surf === 'metall' ? 0.35 : 0.7; oJ.bremse = 5; T.staub(q, stoss(auf * 1.7), surf === 'glas' ? 1 : 3, oJ)
      if (surf !== 'glas' && surf !== 'metall') { oS.farbe = A.staub; oS.streu = 0.5; oS.dauer = 1.6; oS.gr = 0.13 * k * fern; oS.wachs = 4.4; oS.auf = 0.1; oS.deck = 0.28; oS.bremse = 3.2; T.staub(q, stoss(auf * 0.55), 2, oS) }
    }
    if (mine) sfx.impact(KLANG[surf] || surf, dist)
  }
  // Austritt hinter durchschlagener Deckung: Splitter und Staub in Schussrichtung, kein Loch
  function austritt(p, dir, surf) {
    const A = SURF[surf] || SURF.stein
    nn.set(dir.x, dir.y, dir.z); oB.farbe = A.brocken; oB.streu = 1.6; oB.dauer = 1.2; oB.gr = 0.018; oB.lang = A.lang || 0; oB.boden = (S.pl?.pos.y ?? 0) + 0.012
    T.splitter(p, stoss(3.4), A.n + 4, oB); oJ.farbe = A.staub; oJ.streu = 0.4; oJ.dauer = 0.6; oJ.gr = 0.08; oJ.wachs = 4; oJ.auf = 0; oJ.deck = 0.6; oJ.bremse = 4; T.staub(p, stoss(2.6), 3, oJ)
  }
  // Explosion: Blitz und Feuerball, Splitter und Funken, dunkle Rauchsäule, Staubring am Boden. r = Wirkradius (m)
  const eV = { x: 0, y: 0, z: 0 }
  function explosion(p, r = 5.5) {
    const k = r / 5.5, boden = Math.min(p.y, S.pl?.pos.y ?? p.y) + 0.02, v = (x, y, z) => { eV.x = x; eV.y = y; eV.z = z; return eV }
    q.set(p.x, p.y + 0.35, p.z)
    fx.flash(q, 0xff9a4d, 170, 0.32, r * 4); fx.shake(0.7)
    T.feuer(q, v(0, 2.2 * k, 0), 7, { streu: 5 * k, dauer: 0.16, gr: 1.5 * k, wachs: 1.1, auf: 0, bremse: 6 })
    T.feuer(q, v(0, 4.5 * k, 0), 16, { streu: 9 * k, dauer: 0.5, gr: 0.75 * k, wachs: 1.7, auf: 3, bremse: 5 })
    T.funkeln(q, v(0, 6, 0), 46, { streu: 26 * k, dauer: 0.75, dick: 0.016, schwere: 12, boden })
    T.splitter(q, v(0, 6 * k, 0), 30, { farbe: 0x4a443c, streu: 13 * k, dauer: 1.9, gr: 0.05, boden })
    T.staub(q, v(0, 3.6 * k, 0), 12, { farbe: 0x37322d, streu: 4.5 * k, dauer: 2.6, gr: 0.75 * k, wachs: 3, auf: 0.9, deck: 0.85, bremse: 2.4 })
    for (let i = 0; i < 14; i++) { const w = i / 14 * 6.283 + rnd() * 0.3; q.set(p.x + Math.cos(w) * 0.4, p.y + 0.18, p.z + Math.sin(w) * 0.4); T.staub(q, v(Math.cos(w) * 11 * k, 0.5, Math.sin(w) * 11 * k), 1, { farbe: 0xa79c8b, streu: 0.6, dauer: 1.5, gr: 0.5 * k, wachs: 3.2, auf: 0.15, deck: 0.5, bremse: 3.6 }) }
  }
  // Mündung: kleiner Stoß nach vorn; nach einer Salve raucht der Lauf nach (heiss sinkt, dabei steigen dünne Fäden auf)
  let heiss = 0, fadenT = 0
  const mz = new THREE.Vector3(), oM = { farbe: 0xb9b5ae, streu: 0.18, dauer: 0.5, gr: 0.035, wachs: 5, auf: 0.35, deck: 0.22, bremse: 7 }, oW = { farbe: 0xc4c2be, streu: 0.05, dauer: 0.95, gr: 0.012, wachs: 5, auf: 0.55, deck: 0.2, bremse: 1.6 }
  function muendung(pos, dir, w) {
    const gross = w.pellets > 1 || w.type === 'rocket' || w.dmg >= 50
    heiss = Math.min(8, heiss + (gross ? 4 : 1)); fadenT = 0.16
    nn.set(dir.x, dir.y, dir.z); oM.gr = gross ? 0.07 : 0.035; oM.deck = w.flash > 0.5 ? (gross ? 0.36 : 0.2) : 0.1; oM.dauer = gross ? 0.9 : 0.45
    T.staub(mz.copy(pos).addScaledVector(nn, 0.12), stoss(gross ? 3.2 : 2.4), gross ? 4 : 1, oM)
    if (w.flash > 0.5) { oF.streu = gross ? 3.4 : 2.6; oF.dauer = gross ? 0.18 : 0.11; oF.dick = 0.004; oF.boden = -1e9; T.funkeln(mz, stoss(9), gross ? 9 : 3, oF) } // glühende Pulverkörner
  }
  function laufRauch(dt) {
    if (heiss <= 0) return
    fadenT -= dt; heiss = Math.max(0, heiss - dt * 2.2)
    if (heiss < 1.2 || fadenT > 0 || !S.viewmodel || !S.pl) return
    fadenT = 0.045; S.viewmodel.muzzleWorld(mz, camera.position); nn.set(0, 0, 0); wurf.x = S.pl.vel.x * 0.4; wurf.y = 0.12; wurf.z = S.pl.vel.z * 0.4; oW.deck = 0.05 + heiss * 0.02; T.staub(mz, wurf, 1, oW)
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
  // Hülsen: Instanzen in festen Feldern, rein optisch. Je Hülse: Ort 0–2, Tempo 3–5, Drehung 6–8, Drehtempo 9–11, Alter 12, Boden 13, Größe 14, liegt 15
  const HN = 40, HK = 16, hd = new Float32Array(HN * HK); for (let i = 0; i < HN; i++) hd[i * HK + 12] = 99
  const shellGeo = dreh([[0.0225, 0.0002], [0.0225, 0.0046], [0.0215, 0.0056], [0.0195, 0.0056], [0.0185, 0.0047], [0.0172, 0.0055], [-0.012, 0.0051], [-0.0165, 0.0036], [-0.0225, 0.0035], [-0.0225, 0.0024]], 10)
  const shellMesh = new THREE.InstancedMesh(shellGeo, fmat('brass', S.style()), HN)
  shellMesh.userData.footMat = 'brass'; shellMesh.count = 0; shellMesh.frustumCulled = false; root.add(shellMesh)
  let huI = 0, huN = 0
  const GROSS = { pistole: 0.62, mp: 0.6, schrot: 1.5, sniper: 1.55, mg: 1.15, dmr: 1.15 }
  function ejectShell(pos, dir, art = 'gewehr') { // pos = Auswurf der Waffe, dir = Blickrichtung des Schützen am Boden
    const o = huI * HK; huI = (huI + 1) % HN; huN = Math.max(huN, 1)
    // schnell nach rechts und etwas zurück: die Hülse ist nur einen Augenblick nah vor der Kamera
    const r = 2.3 + rnd() * 1.1, v = 0.1 + rnd() * 0.7, pv = S.pl.vel
    hd[o] = pos.x; hd[o + 1] = pos.y; hd[o + 2] = pos.z; hd[o + 3] = -dir.z * r + dir.x * v + pv.x; hd[o + 4] = 1.5 + rnd() * 0.8; hd[o + 5] = dir.x * r + dir.z * v + pv.z
    hd[o + 6] = Math.PI / 2; hd[o + 7] = Math.atan2(dir.x, dir.z); hd[o + 8] = 0; for (let k = 9; k < 12; k++) hd[o + k] = (rnd() - 0.3) * 34
    hd[o + 12] = 0; hd[o + 13] = S.pl.pos.y + 0.008; hd[o + 14] = GROSS[art] || 1; hd[o + 15] = 0
    sfx.shell(0.4 + rnd() * 0.2)
  }
  const huM = new THREE.Matrix4(), huQ = new THREE.Quaternion(), huS = new THREE.Vector3(), huP = new THREE.Vector3(), huE = new THREE.Euler()
  function updateShells(dt) {
    if (!huN && !shellMesh.count) return
    let n = 0
    for (let i = 0; i < HN; i++) {
      const o = i * HK; if (hd[o + 12] > 9) continue
      hd[o + 12] += dt
      if (!hd[o + 15]) {
        hd[o + 4] -= 9.81 * dt; for (let k = 0; k < 3; k++) { hd[o + k] += hd[o + 3 + k] * dt; hd[o + 6 + k] += hd[o + 9 + k] * dt }
        if (hd[o + 1] < hd[o + 13]) { hd[o + 1] = hd[o + 13]; if (Math.abs(hd[o + 4]) > 0.6) { hd[o + 4] *= -0.38; hd[o + 3] *= 0.5; hd[o + 5] *= 0.5; hd[o + 9] *= -0.6 } else { hd[o + 15] = 1; hd[o + 6] = 0; hd[o + 8] = 0 } }
      }
      huP.set(hd[o], hd[o + 1], hd[o + 2])
      // dicht vor dem Auge kleiner zeichnen (die Waffe sitzt näher am Auge als in echt, die Hülse wirkte sonst riesig)
      const g = hd[o + 14] * clamp(huP.distanceTo(camera.position) / 1.1, 0.5, 1) * Math.min(1, (9 - hd[o + 12]) * 2)
      shellMesh.setMatrixAt(n++, huM.compose(huP, huQ.setFromEuler(huE.set(hd[o + 6], hd[o + 7], hd[o + 8], 'YXZ')), huS.setScalar(Math.max(0.001, g))))
    }
    huN = shellMesh.count = n; if (n) shellMesh.instanceMatrix.needsUpdate = true
  }
  // Leere Magazine: fallen aus der Waffe, bleiben ein paar Sekunden liegen (höchstens 3 je Waffe, Geometrie geteilt)
  const mags = new Map(), liegt = []
  const skaliert = new THREE.Vector3(), magQ = new THREE.Quaternion(), magK = new THREE.Vector3()
  function magazin(key, gruppe, welt) {
    let l = mags.get(key); if (!l) mags.set(key, l = { i: 0, o: [] })
    let m = l.o[l.i]
    if (!m) { m = { g: gruppe.clone(), v: new THREE.Vector3(), s: new THREE.Vector3(), mitte: 0, t: 0 }; const b = new THREE.Box3().setFromObject(gruppe.clone().removeFromParent()); m.mitte = (b.min.y + b.max.y) / 2; m.g.traverse(x => { x.castShadow = false }); for (const c of m.g.children) c.position.y -= m.mitte; l.o[l.i] = m }
    l.i = (l.i + 1) % 3
    if (!m.g.parent) root.add(m.g)
    welt.decompose(m.g.position, m.g.quaternion, skaliert); m.g.position.add(magK.set(0, m.mitte, -0.13).applyQuaternion(m.g.quaternion)); m.g.scale.setScalar(1); m.g.visible = true
    for (const c of m.g.children) c.position.z = 0.13
    m.v.set(0, -1.1, 0).applyQuaternion(m.g.quaternion).add(S.pl.vel); m.s.set(1.5 + rnd() * 2, (rnd() - 0.5) * 3, (rnd() - 0.5) * 5); m.t = 0; m.boden = S.pl.pos.y + 0.016; m.ruht = false
    if (!liegt.includes(m)) liegt.push(m)
  }
  function updateMags(dt) {
    for (let i = liegt.length - 1; i >= 0; i--) {
      const m = liegt[i]; m.t += dt
      if (m.t > 14) { m.g.visible = false; liegt.splice(i, 1); continue }
      if (m.ruht) continue
      m.v.y -= 9.81 * dt; m.g.position.addScaledVector(m.v, dt); m.g.quaternion.multiply(magQ.setFromEuler(huE.set(m.s.x * dt, m.s.y * dt, m.s.z * dt, 'XYZ')))
      if (m.g.position.y < m.boden) {
        m.g.position.y = m.boden
        if (Math.abs(m.v.y) > 1.2) { m.v.y *= -0.25; m.v.x *= 0.5; m.v.z *= 0.5; if (m.v.y > 0.4) sfx.impact('metall', 3) } else { m.ruht = true; huE.setFromQuaternion(m.g.quaternion, 'YXZ'); m.g.quaternion.setFromEuler(huE.set(0, huE.y, Math.PI / 2, 'YXZ')) } // bleibt auf der Seite liegen
      }
    }
  }
  function effekteUpdate(dt) { updateShells(dt); updateMags(dt); updateTracers(dt); laufRauch(dt); T.update(dt); const pl = S.pl; if (pl) sfx.hoerer(pl.pos.x, pl.pos.z, pl.yaw) }
  function effekteDispose() { for (const m of [decals, trMesh, shellMesh, ...T.meshes]) entsorge(m); tracers.length = 0; frei.length = 0 }
  return { impact, austritt, explosion, muendung, magazin, tracer, shell: ejectShell, pow, update: effekteUpdate, dispose: effekteDispose, teilchen: T }
}
