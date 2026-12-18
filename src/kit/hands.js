// Legt die Hände eines Modells mit Skelett um die Lenkergriffe und backt die Haltung in feste Netze (kein Skelett zur Laufzeit nötig).
// Erwartet Knochen-Namen wie hand.R, forearm.R, f_index.01.R, thumb.01.R (Blender-Rigify-Schema).
import * as THREE from 'three/webgpu'

const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z)
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const FINGERS = ['index', 'middle', 'ring', 'pinky']

/**
 * obj: Gruppe aus loadModel. Koordinaten wie am Lenker: +z vorne, +y oben, linke Hand bei +x.
 * grip: Griffmitte der linken Seite, elbow: linker Ellbogen (rechts jeweils gespiegelt)
 * palm: Länge Handgelenk–Knöchel in m, radius: Abstand der Fingergelenke von der Griffmitte
 * tilt: Neigung des Handrückens nach vorne in Grad
 */
export function poseHands(obj, { grip = [0.36, 1.21, -0.036], elbow = [0.46, 1.34, -0.4], palm = 0.098, radius = 0.03, tilt = 25 } = {}) {
  obj.updateMatrixWorld(true)
  const bones = [], skins = []
  obj.traverse(o => { if (o.isBone) bones.push(o); if (o.isSkinnedMesh) skins.push(o) })
  const bone = start => { const b = bones.find(b => b.name.startsWith(start)); if (!b) throw new Error(`Hände-Modell: Knochen „${start}“ fehlt`); return b }
  const pos = b => V().setFromMatrixPosition(b.matrixWorld)
  // Weltbewegung X auf einen Knochen (samt allem, was daran hängt) anwenden
  const move = (b, X) => {
    const M = b.parent.matrixWorld.clone().invert().multiply(X).multiply(b.matrixWorld)
    M.decompose(b.position, b.quaternion, b.scale); b.updateMatrixWorld(true)
  }
  const about = (p, q) => new THREE.Matrix4().makeTranslation(p.x, p.y, p.z).multiply(new THREE.Matrix4().makeRotationFromQuaternion(q)).multiply(new THREE.Matrix4().makeTranslation(-p.x, -p.y, -p.z))

  for (const side of ['R', 'L']) {
    const q = side === 'L' ? 1 : -1, G = V(grip[0] * q, grip[1], grip[2]), E = V(elbow[0] * q, elbow[1], elbow[2])
    const chains = Object.fromEntries(FINGERS.map(f => [f, [1, 2, 3].map(i => bone(`f_${f}0${i}${side}_0`)).concat(bone(`f_${f}03${side}_end`))]))
    const thumb = [1, 2, 3].map(i => bone(`thumb0${i}${side}_0`)).concat(bone(`thumb03${side}_end`))
    const armRoot = bone(`clavicle${side}_`), fore = bone(`forearm${side}_0`), foreEnd = bone(`forearm${side}_end`), handRoot = bone(`forearm${side}001_`)
    const W = pos(bone(`hand${side}_`))
    // Handachsen: f = zu den Fingern, s = zum Daumen, n = aus der Handfläche heraus
    const basis = (f, s) => { s = s.clone().addScaledVector(f, -s.dot(f)).normalize(); const n = V().crossVectors(f, s).multiplyScalar(q); return { f, s, n, M: new THREE.Matrix4().makeBasis(f, s, n.clone().multiplyScalar(q)) } }
    const knuckle = f => pos(chains[f][0])
    const from = basis(knuckle('middle').sub(W).normalize(), knuckle('index').sub(knuckle('pinky')))
    const t = THREE.MathUtils.degToRad(tilt), inner = V(-q * Math.cos(0.14), 0, Math.sin(0.14)) // Griff zeigt nach innen und leicht nach vorne
    const fw = V(0, -Math.sin(t), Math.cos(t)); fw.addScaledVector(inner, -fw.dot(inner)).normalize()
    const to = basis(fw, inner)
    const scale = palm / knuckle('middle').distanceTo(W)
    const anchor = FINGERS.reduce((a, f) => a.add(knuckle(f)), V()).multiplyScalar(0.25), target = G.clone().addScaledVector(to.n, -radius)
    const R = to.M.clone().multiply(from.M.clone().transpose())
    const place = (p0, p1, rot) => new THREE.Matrix4().makeTranslation(p1.x, p1.y, p1.z).multiply(rot).multiply(new THREE.Matrix4().makeScale(scale, scale, scale)).multiply(new THREE.Matrix4().makeTranslation(-p0.x, -p0.y, -p0.z))

    // Unterarm: Ende ans Handgelenk, Richtung zum Ellbogen. Erst wie die Hand drehen, dann einschwenken (so verdreht sich die Haut kaum)
    const armEnd = pos(foreEnd), armDir = armEnd.clone().sub(pos(fore)).normalize()
    const X = place(anchor, target, R), wrist = W.clone().applyMatrix4(X)
    const swing = new THREE.Quaternion().setFromUnitVectors(armDir.transformDirection(R), wrist.clone().sub(E).normalize())
    const armRot = new THREE.Matrix4().makeRotationFromQuaternion(swing).multiply(R)
    move(armRoot, place(armEnd, wrist, armRot)); move(handRoot, X)

    // Glied für Glied auf einen Kreis um den Griff legen: Finger vorne herum, Daumen von hinten unten herum
    const curl = (chain, turn, spread) => {
      for (let i = 0; i < 3; i++) {
        const O = pos(chain[i]), N = pos(chain[i + 1]), seg = N.clone().sub(O), rel = O.clone().sub(G)
        const up = -rel.dot(to.n), ahead = rel.dot(to.f), R0 = Math.max(1e-4, Math.hypot(up, ahead)), len = seg.length() * Math.cos(spread[i])
        const a = Math.atan2(ahead, up) + turn * Math.acos(clamp((R0 * R0 + radius * radius - len * len) / (2 * R0 * radius), -1, 1))
        const dir = to.n.clone().multiplyScalar(-Math.cos(a) * radius + up).addScaledVector(to.f, Math.sin(a) * radius - ahead)
        if (dir.lengthSq() < 1e-12) continue
        dir.normalize().multiplyScalar(Math.cos(spread[i])).addScaledVector(to.s, Math.sin(spread[i])).normalize()
        move(chain[i], about(O, new THREE.Quaternion().setFromUnitVectors(seg.normalize(), dir)))
      }
    }
    for (const f of FINGERS) curl(chains[f], 1, [0, 0, 0])
    curl(thumb, -1, [0.6, 0.45, 0.2])
  }

  // ---------- Haltung backen ----------
  obj.updateMatrixWorld(true)
  const out = new THREE.Group(); out.name = 'hands'
  for (const m of skins) {
    const src = m.geometry.attributes, n = src.position.count, P = new Float32Array(n * 3), N = new Float32Array(n * 3), p = V(), e = V(), eps = 1e-3
    for (let i = 0; i < n; i++) {
      p.fromBufferAttribute(src.position, i); e.copy(p)
      if (src.normal) e.addScaledVector(V().fromBufferAttribute(src.normal, i), eps)
      m.applyBoneTransform(i, p); p.applyMatrix4(m.matrixWorld); p.toArray(P, i * 3)
      m.applyBoneTransform(i, e); e.applyMatrix4(m.matrixWorld).sub(p).normalize().toArray(N, i * 3)
    }
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.BufferAttribute(P, 3)); geo.setAttribute('normal', new THREE.BufferAttribute(N, 3))
    if (src.uv) geo.setAttribute('uv', src.uv.clone())
    if (m.geometry.index) geo.setIndex(m.geometry.index.clone())
    if (!src.normal) geo.computeVertexNormals()
    if (P.some(v => !Number.isFinite(v))) throw new Error('Hände-Modell: Haltung ließ sich nicht berechnen')
    const part = new THREE.Mesh(geo, m.material.clone()); part.castShadow = part.receiveShadow = true
    if ('roughness' in part.material) part.material.roughness = 0.65 // Haut glänzt weniger
    out.add(part)
  }
  if (!out.children.length) throw new Error('Hände-Modell: kein Netz mit Skelett gefunden')
  return out
}
