// Spielgefühl: Partikel, Leuchtspuren, Explosionen, Bildschirmwackeln, Zeitlupe.
import * as THREE from 'three/webgpu'
import { attribute, positionView, smoothstep, texture, uv } from 'three/tsl'
import { PREFS } from './prefs.js'

// opts.camera: weiche Wolken (Rauch, Staub) laufen als EIN Instanz-Mesh, das zur Kamera zeigt (ein Draw-Call statt bis zu 160)
// opts.lichter: so viele Blitz-Lichter gleich anlegen – kommt ein Licht erst beim ersten Schuss dazu, baut der Renderer alle
// Materialien neu und das Bild hakt
// opts.wolke: Funktion → Textur für weiche Wolken (z. B. wolkenBild aus moto/natur.js mit Ballen), sonst ein runder Verlauf
export function createFx(scene, { camera = null, lichter = 0, wolke = null } = {}) {
  const parts = []
  // Kleine Partikel (Funken, Splitter, Erdklumpen, Konfetti): zwei Instanz-Meshes statt je ein Mesh pro Teilchen
  // (ein Draw-Call je Art). glow = hell und unbeleuchtet (Funken), sonst beleuchtete Brocken mit leichter Farbstreuung.
  const CAP = 900, DUMMY = new THREE.Object3D(), TMP = new THREE.Color()
  const mkInst = (geo, mat) => { const m = new THREE.InstancedMesh(geo, mat, CAP); m.count = 0; m.frustumCulled = false; m.castShadow = false; m.name = 'fx-teilchen'; m.setColorAt(0, TMP.set(0xffffff)); return m }
  const inst = {
    // Teilchen schreiben keine Tiefe (durchsichtig markiert, Deckkraft 1): sonst zeichnen Tusche-Kanten (Toon/Comic) und AO
    // um jeden Brocken einen schwarzen Rand → schwarze Pünktchen in der Luft
    glow: mkInst(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, depthWrite: false })),
    solid: mkInst(new THREE.DodecahedronGeometry(0.62), new THREE.MeshLambertMaterial({ color: 0xffffff, transparent: true, depthWrite: false })),
  }
  const live = { glow: [], solid: [] }
  const attach = m => { if (m.parent !== scene) scene.add(m) }
  // Weiche Partikel (soft: true): runde Rauch-/Staubwolke als Billboard, wächst und blendet in Stufen aus
  // (ein Material je Farbe und Deckkraft-Stufe, geteilt). Ohne soft: kleine Würfel (Funken, Splitter).
  let softTex = null
  const softMats = new Map(), softPool = []
  const SOFT_STEPS = 6
  function softMap() {
    if (softTex || wolke) return (softTex ||= wolke())
    const c = document.createElement('canvas'); c.width = c.height = 64
    const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32)
    r.addColorStop(0, 'rgba(255,255,255,1)'); r.addColorStop(0.35, 'rgba(255,255,255,.7)'); r.addColorStop(0.7, 'rgba(255,255,255,.22)'); r.addColorStop(1, 'rgba(255,255,255,0)')
    g.fillStyle = r; g.fillRect(0, 0, 64, 64)
    softTex = new THREE.CanvasTexture(c); softTex.colorSpace = THREE.SRGBColorSpace
    return softTex
  }
  // Weiche Wolken als Instanzen (nur mit opts.camera): Deckkraft je Wolke als eigenes Attribut, dicht vor dem Auge ausgeblendet
  const SOFT_CAP = 420, clouds = []
  let cloudMesh = null, cloudA = null
  function cloudInst() {
    if (cloudMesh) return cloudMesh
    const geo = new THREE.PlaneGeometry(1, 1); cloudA = new THREE.InstancedBufferAttribute(new Float32Array(SOFT_CAP), 1); cloudA.setUsage(THREE.DynamicDrawUsage); geo.setAttribute('fxA', cloudA)
    const mat = new THREE.MeshBasicNodeMaterial({ color: 0xffffff, transparent: true, depthWrite: false })
    mat.opacityNode = texture(softMap(), uv()).a.mul(attribute('fxA', 'float')).mul(smoothstep(0.15, 0.7, positionView.z.negate()))
    cloudMesh = new THREE.InstancedMesh(geo, mat, SOFT_CAP); cloudMesh.count = 0; cloudMesh.frustumCulled = false; cloudMesh.castShadow = false; cloudMesh.renderOrder = 2; cloudMesh.name = 'fx-wolken'
    cloudMesh.setColorAt(0, TMP.set(0xffffff))
    return cloudMesh
  }
  function updateClouds(dt) {
    if (!clouds.length && !cloudMesh?.count) return
    let n = 0
    for (let i = 0; i < clouds.length; i++) {
      const p = clouds[i]; p.t += dt
      if (p.t >= p.life) continue
      p.v.y -= p.gravity * dt; p.v.multiplyScalar(Math.exp(-dt * 3)); p.p.addScaledVector(p.v, dt)
      const u = p.t / p.life
      DUMMY.position.copy(p.p); DUMMY.quaternion.copy(camera.quaternion); DUMMY.rotateZ(p.rot + p.t * p.dreh); DUMMY.scale.setScalar(p.s * (1 + u * p.grow)); DUMMY.updateMatrix()
      cloudMesh.setMatrixAt(n, DUMMY.matrix); cloudMesh.setColorAt(n, p.c); cloudA.setX(n, 0.55 * Math.min(1, p.t * 14 + 0.35) * (1 - u)); clouds[n++] = p
    }
    clouds.length = n; cloudMesh.count = n
    if (n) { cloudMesh.instanceMatrix.needsUpdate = true; cloudMesh.instanceColor.needsUpdate = true; cloudA.needsUpdate = true }
  }
  function softMat(color, k) {
    const key = color + ':' + k
    if (!softMats.has(key)) {
      softMap()
      softMats.set(key, new THREE.SpriteMaterial({ map: softTex, color, transparent: true, depthWrite: false, opacity: 0.55 * (k + 1) / SOFT_STEPS }))
    }
    return softMats.get(key)
  }
  // vel = gerichteter Grundschwung {x,y,z} (z. B. Dreck nach hinten), speed streut dann zufällig drumherum
  function spawn(pos, { n = 10, color = 0xffaa33, speed = 8, size = 0.25, life = 0.6, up = 4, glow = true, gravity = 12, soft = false, grow = 2.5, vel = null, hell = 1 } = {}) {
    // Partikel-Dichte (Ansicht → Details): Anzahl skalieren, Rest per Zufall (1,5 Teilchen = 1 oder 2)
    const pd = Math.max(0, +PREFS.particles || 0); if (pd !== 1) { const x = n * pd; n = Math.floor(x) + (Math.random() < x % 1 ? 1 : 0) }
    for (let i = 0; i < n; i++) {
      const a = Math.random() * Math.PI * 2, e = Math.random() * 0.9
      const v = new THREE.Vector3(Math.cos(a) * speed * (1 - e), up + Math.random() * up, Math.sin(a) * speed * (1 - e))
      if (vel) { const k = 0.7 + Math.random() * 0.5; v.x += vel.x * k; v.y += (vel.y || 0) * k; v.z += vel.z * k }
      const s = size * (0.6 + Math.random() * 0.8)
      if (!soft) {
        const kind = glow ? 'glow' : 'solid', L = live[kind]
        if (L.length >= CAP) L.shift()
        const c = new THREE.Color(color); if (glow) c.multiplyScalar(2.5); else c.multiplyScalar(0.8 + Math.random() * 0.4)
        L.push({ p: new THREE.Vector3(pos.x, pos.y, pos.z), v, life, t: 0, s, gravity, c, r: new THREE.Euler(Math.random() * 6, Math.random() * 6, 0), w: 3 + Math.random() * 6 })
        attach(inst[kind]); continue
      }
      if (camera) {
        attach(cloudInst()); if (clouds.length >= SOFT_CAP) clouds.shift()
        clouds.push({ p: new THREE.Vector3(pos.x, pos.y, pos.z), v, life, t: 0, s, gravity, grow, c: new THREE.Color(color).multiplyScalar(hell * (0.85 + Math.random() * 0.3)), rot: Math.random() * 6.28, dreh: Math.random() - 0.5 }); continue
      }
      if (parts.length > 160) continue // weiche Wolken: genug ist genug
      const m = softPool.pop() || new THREE.Sprite(softMat(color, SOFT_STEPS - 1))
      m.material = softMat(color, SOFT_STEPS - 1); m.renderOrder = 2
      m.position.set(pos.x, pos.y, pos.z); m.scale.setScalar(s); m.visible = true
      scene.add(m)
      parts.push({ m, v, life, t: 0, s, gravity, soft, color, grow })
    }
  }
  const tracers = []
  const tracerMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(0xfff1a8).multiplyScalar(3), transparent: true, depthWrite: false })
  const tracerGeo = new THREE.BoxGeometry(0.06, 0.06, 1); tracerGeo.translate(0, 0, 0.5)
  function tracer(from, to, color) {
    const m = new THREE.Mesh(tracerGeo, color ? new THREE.MeshBasicMaterial({ color: new THREE.Color(color).multiplyScalar(3), transparent: true, depthWrite: false }) : tracerMat)
    m.position.copy(from); m.lookAt(to); m.scale.z = from.distanceTo(to)
    scene.add(m); tracers.push({ m, t: 0 })
  }
  // Licht-Blitze (wenige, gepoolt)
  const flashes = []
  for (let i = 0; i < lichter; i++) { const l = new THREE.PointLight(0xffaa55, 0, 14, 2); scene.add(l); flashes.push({ l, t: 1, life: 0, peak: 0 }) }
  // weich = nur, wenn gerade ein Licht frei ist (Gegner-Mündungsfeuer, brennende Autos), sonst verdrängt es den eigenen Schuss
  function flash(pos, color = 0xffaa55, intensity = 60, life = 0.15, dist = 14, weich = false) {
    let f = flashes.find(f => f.t >= f.life)
    if (!f && weich) return
    if (!f) { if (flashes.length >= (lichter || 4)) f = flashes[0]; else { const l = new THREE.PointLight(color, 0, dist, 2); scene.add(l); f = { l, t: 0, life }; flashes.push(f) } }
    f.l.color.set(color); f.l.distance = dist; f.l.position.copy(pos); f.peak = intensity; f.t = 0; f.life = life
  }
  let groundAt = null // optional (x, z) => Bodenhöhe: Brocken springen auf dem Gelände statt bei y = 0
  function particles(dt) {
    if (camera) updateClouds(dt)
    for (let i = parts.length - 1; i >= 0; i--) {
      const p = parts[i]; p.t += dt
      if (p.t >= p.life) { p.m.visible = false; scene.remove(p.m); softPool.push(p.m); parts.splice(i, 1); continue }
      p.v.y -= p.gravity * dt; p.m.position.addScaledVector(p.v, dt)
      // Rauch: bremst ab, wächst, wird durchsichtiger
      p.v.multiplyScalar(Math.exp(-dt * 3)); const u = p.t / p.life
      p.m.scale.setScalar(p.s * (1 + u * p.grow)); p.m.material = softMat(p.color, Math.max(0, Math.min(SOFT_STEPS - 1, Math.floor((1 - u) * SOFT_STEPS))))
    }
    for (const k in inst) {
      const L = live[k], m = inst[k]
      let n = 0
      for (let i = 0; i < L.length; i++) {
        const p = L[i]; p.t += dt
        if (p.t >= p.life) continue
        p.v.y -= p.gravity * dt; p.p.addScaledVector(p.v, dt)
        const gy = groundAt ? groundAt(p.p.x, p.p.z) + 0.04 : 0.05
        if (p.p.y < gy) { p.p.y = gy; p.v.y *= -0.3; p.v.x *= 0.7; p.v.z *= 0.7 }
        p.r.x += dt * p.w; p.r.y += dt * p.w * 0.7
        DUMMY.position.copy(p.p); DUMMY.rotation.copy(p.r); DUMMY.scale.setScalar(Math.max(0.001, p.s * (1 - p.t / p.life))); DUMMY.updateMatrix()
        m.setMatrixAt(n, DUMMY.matrix); m.setColorAt(n, p.c); L[n++] = p
      }
      L.length = n; m.count = n
      if (n) { m.instanceMatrix.needsUpdate = true; m.instanceColor.needsUpdate = true }
    }
  }
  let shake = 0, slowmo = 0, hitstop = 0
  return {
    spawn, tracer, flash,
    explosion(pos, r = 6) {
      const k = camera ? 0.3 : 1 // mit weichen Wolken (Ego-Shooter) tragen die den Feuerball, die Brocken sind nur Splitter
      spawn(pos, { n: 26, color: 0xff7b00, speed: r * 2.2, size: 0.5 * k, life: 0.7, up: 6 })
      spawn(pos, { n: 14, color: 0xffd60a, speed: r * 1.2, size: 0.35 * k, life: 0.45, up: 3 })
      spawn(pos, { n: 12, color: 0x333333, speed: r, size: 0.7 * k, life: 1.2, up: 5, glow: false, gravity: camera ? 9 : -1 })
      flash(pos, 0xff8a3d, 160, 0.35, r * 4)
      shake = Math.min(1.2, shake + 0.7)
    },
    shake(a) { shake = Math.min(1.2, shake + a) },
    slowmo(t) { slowmo = Math.max(slowmo, t) },
    hitstop(t) { hitstop = Math.max(hitstop, t) },
    timeScale() { return hitstop > 0 ? 0.05 : slowmo > 0 ? 0.35 : 1 },
    shakeOffset() { return shake * shake },
    // update(dt) = alles; update(dt, true) ohne Teilchen (die laufen dann über particles(dt) im festen Schritt)
    update(dt, noParts = false) {
      hitstop = Math.max(0, hitstop - dt); slowmo = Math.max(0, slowmo - dt); shake = Math.max(0, shake - dt * 2.2)
      if (!noParts) particles(dt)
      for (let i = tracers.length - 1; i >= 0; i--) {
        const t = tracers[i]; t.t += dt
        if (t.t > 0.06) { scene.remove(t.m); tracers.splice(i, 1) }
      }
      for (const f of flashes) { f.t += dt; f.l.intensity = f.t < f.life ? f.peak * (1 - f.t / f.life) : 0 }
    },
    particles, setGround(fn) { groundAt = fn },
    clear() { clouds.length = 0; if (cloudMesh) { cloudMesh.count = 0; scene.remove(cloudMesh) } for (const f of flashes) f.l.intensity = 0; if (lichter) for (const f of flashes.splice(0)) scene.remove(f.l); for (const p of parts) scene.remove(p.m); parts.length = 0; for (const t of tracers) scene.remove(t.m); tracers.length = 0; for (const k in inst) { live[k].length = 0; inst[k].count = 0; scene.remove(inst[k]) } },
  }
}
