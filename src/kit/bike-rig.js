// Zerlegt ein fertiges Motorrad-Modell (ein starrer Block) in bewegliche Teile: Rahmen, Lenkung, Vorder- und Hinterrad.
// Maßstab und Höhe kommen von den Reifen: beide stehen danach genau auf dem Boden, vorne zeigt nach +z.
import * as THREE from 'three/webgpu'

/**
 * obj: Gruppe aus loadModel (schon mit rotateY nach +z gedreht)
 * tyre: Materialname der Reifen, wheels: Materialnamen, die ganz zu den Rädern gehören, grips: Materialname der Griffe
 * wheelbase: Radstand in m, front: z der Vorderachse, rake: Lenkkopfwinkel in Grad
 */
export function rigBike(obj, { tyre = 'Rubber', wheels = [tyre], grips = 'Grips', wheelbase = 1.5, front = 0.77, rake = 26 } = {}) {
  obj.updateMatrixWorld(true)
  const src = []; obj.traverse(o => { if (o.isMesh && o.geometry?.attributes.position) src.push(o) })
  const name = m => (Array.isArray(m.material) ? m.material[0] : m.material)?.name || ''
  // Alle Punkte eines Teils in Motorrad-Koordinaten
  const points = (m, M) => {
    const at = m.geometry.attributes.position, P = new Float32Array(at.count * 3), v = new THREE.Vector3()
    for (let i = 0; i < at.count; i++) { v.fromBufferAttribute(at, i).applyMatrix4(M); P[i * 3] = v.x; P[i * 3 + 1] = v.y; P[i * 3 + 2] = v.z }
    return P
  }
  const bounds = (list, test = () => true) => {
    const b = new THREE.Box3(), v = new THREE.Vector3()
    for (const P of list) for (let i = 0; i < P.length; i += 3) if (test(P[i], P[i + 1], P[i + 2])) b.expandByPoint(v.set(P[i], P[i + 1], P[i + 2]))
    return b
  }

  // ---------- Reifen messen ----------
  const tyres = src.filter(m => name(m) === tyre).map(m => points(m, m.matrixWorld))
  if (!tyres.length) throw new Error(`Motorrad-Modell: kein Teil mit Material „${tyre}“ gefunden`)
  const all = bounds(tyres), mid = (all.min.z + all.max.z) / 2
  const bf = bounds(tyres, (x, y, z) => z > mid), br = bounds(tyres, (x, y, z) => z <= mid)
  const cf = bf.getCenter(new THREE.Vector3()), cr = br.getCenter(new THREE.Vector3()), k = wheelbase / (cf.z - cr.z)
  if (!(k > 0 && Number.isFinite(k))) throw new Error('Motorrad-Modell: Radstand nicht messbar')
  const A = new THREE.Matrix4().makeScale(k, k, k).setPosition(-(all.min.x + all.max.x) / 2 * k, -all.min.y * k, front - cf.z * k)
  for (const c of [cf, cr]) { c.applyMatrix4(A); c.x = 0 }
  const rf = (bf.max.y - bf.min.y) / 2 * k, rr = (br.max.y - br.min.y) / 2 * k, half = (all.max.x - all.min.x) / 2 * k

  // ---------- Lenkachse ----------
  const sin = Math.sin(THREE.MathUtils.degToRad(rake)), cos = Math.cos(THREE.MathUtils.degToRad(rake))
  const axis = new THREE.Vector3(0, cos, -sin), pivot = new THREE.Vector3(0, cf.y - sin * 0.05, cf.z - cos * 0.05) // Achse läuft 5 cm hinter der Radmitte
  const behind = (y, z) => -(y - pivot.y) * sin - (z - pivot.z) * cos // Abstand hinter der Lenkachse

  const group = new THREE.Group(), steer = new THREE.Group(), wf = new THREE.Group(), wr = new THREE.Group()
  steer.position.copy(pivot); wf.position.copy(cf).sub(pivot); wr.position.copy(cr); steer.add(wf); group.add(steer, wr)
  const homes = [[group, new THREE.Vector3()], [steer, pivot], [wf, cf], [wr, cr]] // 0 Rahmen, 1 Lenkung, 2 Vorderrad, 3 Hinterrad
  const grip = new THREE.Box3()

  for (const m of src) {
    const M = new THREE.Matrix4().multiplyMatrices(A, m.matrixWorld), P = points(m, M), n = P.length / 3, mat = name(m)
    const ix = m.geometry.index?.array ?? Uint32Array.from({ length: n }, (_, i) => i)
    if (mat === grips) grip.union(bounds([P], x => x > 0))
    const isWheel = wheels.includes(mat), root = isWheel ? null : islands(P, n, ix)
    // Zusammenhängende Teile rund um die Lenkachse (Gabel, Lenker, Kotflügel …) lenken mit, weit nach hinten reichende nicht
    const sum = root && new Float32Array(n), cnt = root && new Uint32Array(n), far = root && new Float32Array(n).fill(-1e9)
    if (root) for (let i = 0; i < n; i++) { const s = behind(P[i * 3 + 1], P[i * 3 + 2]), r = root[i]; sum[r] += s; cnt[r]++; if (s > far[r]) far[r] = s }
    const inWheel = (i, c, r) => Math.abs(P[i * 3]) < half * 0.95 && Math.hypot(P[i * 3 + 1] - c.y, P[i * 3 + 2] - c.z) < r * 0.97
    const out = [[], [], [], []]
    for (let t = 0; t + 2 < ix.length; t += 3) {
      const a = ix[t], b = ix[t + 1], c = ix[t + 2]
      let to = 0
      if (isWheel) to = P[a * 3 + 2] > (cf.z + cr.z) / 2 ? 2 : 3
      else if (inWheel(a, cf, rf) && inWheel(b, cf, rf) && inWheel(c, cf, rf)) to = 2
      else if (inWheel(a, cr, rr) && inWheel(b, cr, rr) && inWheel(c, cr, rr)) to = 3
      else { const r = root[a]; if (sum[r] / cnt[r] < 0.11 && far[r] < 0.25) to = 1 }
      out[to].push(a, b, c)
    }
    out.forEach((list, j) => {
      if (!list.length) return
      const geo = new THREE.BufferGeometry(), [home, o] = homes[j]
      for (const [key, at] of Object.entries(m.geometry.attributes)) geo.setAttribute(key, at)
      geo.setIndex(new THREE.BufferAttribute(new Uint32Array(list), 1))
      const part = new THREE.Mesh(geo, m.material)
      part.matrixAutoUpdate = false; part.matrix.makeTranslation(-o.x, -o.y, -o.z).multiply(M)
      part.castShadow = list.length < 90000; part.receiveShadow = true // sehr feine Teile werfen keinen Schatten: spart viel Rechenzeit
      home.add(part)
    })
  }
  group.userData.model = { ...obj.userData.model, scale: k, dims: undefined }
  return { group, steer, wf, wr, axis, pivot, grip: grip.isEmpty() ? null : grip.getCenter(new THREE.Vector3()), radius: rf, yf: wf.position.y, yr: cr.y }
}

// Zusammenhängende Flächen finden: gleiche Punkte verschmelzen (0,1 mm), dann über die Dreiecke verbinden. Gibt je Punkt die Nummer seiner Insel.
function islands(P, n, ix) {
  const up = new Int32Array(n).map((_, i) => i), find = i => { while (up[i] !== i) i = up[i] = up[up[i]]; return i }
  const join = (a, b) => { a = find(a); b = find(b); if (a !== b) up[b] = a }
  let size = 1024; while (size < n * 2) size *= 2
  const table = new Int32Array(size).fill(-1), q = Int32Array.from(P, v => Math.round(v * 10000))
  for (let i = 0; i < n; i++) {
    const x = q[i * 3], y = q[i * 3 + 1], z = q[i * 3 + 2]
    let h = (Math.imul(x, 73856093) ^ Math.imul(y, 19349663) ^ Math.imul(z, 83492791)) & (size - 1)
    for (; table[h] >= 0; h = (h + 1) & (size - 1)) { const o = table[h]; if (q[o * 3] === x && q[o * 3 + 1] === y && q[o * 3 + 2] === z) { join(o, i); break } }
    if (table[h] < 0) table[h] = i
  }
  for (let t = 0; t + 2 < ix.length; t += 3) { join(ix[t], ix[t + 1]); join(ix[t], ix[t + 2]) }
  return up.map((_, i) => find(i))
}
