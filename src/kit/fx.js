// Spielgefühl: Partikel, Leuchtspuren, Explosionen, Bildschirmwackeln, Zeitlupe.
import * as THREE from 'three/webgpu'

export function createFx(scene) {
  const parts = []
  const geo = new THREE.BoxGeometry(1, 1, 1)
  const pool = []
  const matCache = new Map()
  const mat = (color, glow) => {
    const k = color + ':' + glow
    if (!matCache.has(k)) matCache.set(k, new THREE.MeshBasicMaterial({ color: new THREE.Color(color).multiplyScalar(glow ? 2.5 : 1), transparent: true, depthWrite: false }))
    return matCache.get(k)
  }
  function spawn(pos, { n = 10, color = 0xffaa33, speed = 8, size = 0.25, life = 0.6, up = 4, glow = true, gravity = 12 } = {}) {
    for (let i = 0; i < n; i++) {
      const m = pool.pop() || new THREE.Mesh(geo)
      m.material = mat(color, glow)
      m.position.set(pos.x, pos.y, pos.z)
      const s = size * (0.6 + Math.random() * 0.8); m.scale.setScalar(s)
      m.visible = true
      scene.add(m)
      const a = Math.random() * Math.PI * 2, e = Math.random() * 0.9
      parts.push({ m, v: new THREE.Vector3(Math.cos(a) * speed * (1 - e), up + Math.random() * up, Math.sin(a) * speed * (1 - e)), life, t: 0, s, gravity })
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
  function flash(pos, color = 0xffaa55, intensity = 60, life = 0.15, dist = 14) {
    let f = flashes.find(f => f.t >= f.life)
    if (!f) { if (flashes.length >= 4) f = flashes[0]; else { const l = new THREE.PointLight(color, 0, dist, 2); scene.add(l); f = { l, t: 0, life }; flashes.push(f) } }
    f.l.color.set(color); f.l.distance = dist; f.l.position.copy(pos); f.peak = intensity; f.t = 0; f.life = life
  }
  let shake = 0, slowmo = 0, hitstop = 0
  return {
    spawn, tracer, flash,
    explosion(pos, r = 6) {
      spawn(pos, { n: 26, color: 0xff7b00, speed: r * 2.2, size: 0.5, life: 0.7, up: 6 })
      spawn(pos, { n: 14, color: 0xffd60a, speed: r * 1.2, size: 0.35, life: 0.45, up: 3 })
      spawn(pos, { n: 12, color: 0x333333, speed: r, size: 0.7, life: 1.2, up: 5, glow: false, gravity: -1 })
      flash(pos, 0xff8a3d, 160, 0.35, r * 4)
      shake = Math.min(1.2, shake + 0.7)
    },
    shake(a) { shake = Math.min(1.2, shake + a) },
    slowmo(t) { slowmo = Math.max(slowmo, t) },
    hitstop(t) { hitstop = Math.max(hitstop, t) },
    timeScale() { return hitstop > 0 ? 0.05 : slowmo > 0 ? 0.35 : 1 },
    shakeOffset() { return shake * shake },
    update(dt) {
      hitstop = Math.max(0, hitstop - dt); slowmo = Math.max(0, slowmo - dt); shake = Math.max(0, shake - dt * 2.2)
      for (let i = parts.length - 1; i >= 0; i--) {
        const p = parts[i]; p.t += dt
        if (p.t >= p.life) { p.m.visible = false; scene.remove(p.m); pool.push(p.m); parts.splice(i, 1); continue }
        p.v.y -= p.gravity * dt; p.m.position.addScaledVector(p.v, dt)
        if (p.m.position.y < 0.05) { p.m.position.y = 0.05; p.v.y *= -0.3; p.v.x *= 0.7; p.v.z *= 0.7 }
        p.m.scale.setScalar(p.s * (1 - p.t / p.life))
        p.m.rotation.x += dt * 6; p.m.rotation.y += dt * 4
      }
      for (let i = tracers.length - 1; i >= 0; i--) {
        const t = tracers[i]; t.t += dt
        if (t.t > 0.06) { scene.remove(t.m); tracers.splice(i, 1) }
      }
      for (const f of flashes) { f.t += dt; f.l.intensity = f.t < f.life ? f.peak * (1 - f.t / f.life) : 0 }
    },
    clear() { for (const p of parts) scene.remove(p.m); parts.length = 0; for (const t of tracers) scene.remove(t.m); tracers.length = 0 },
  }
}
