import * as THREE from 'three/webgpu'
const clamp = THREE.MathUtils.clamp
export function machineView(canvas, camera, T, enabled, keys) {
  const ctl = new AbortController(),
    options = { signal: ctl.signal }
  let orbit = 1.09,
    pitch = 0.39,
    distance = 9,
    dragging = false,
    overhead = false
  const look = new THREE.Vector3(),
    eye = new THREE.Vector3()
  canvas.addEventListener(
    'pointerdown',
    (e) => {
      if (!enabled()) return
      if (e.button === 0) {
        keys.add('MouseWork')
        canvas.setPointerCapture(e.pointerId)
      }
      if (e.button === 2) {
        dragging = true
        canvas.setPointerCapture(e.pointerId)
      }
    },
    options,
  )
  canvas.addEventListener(
    'pointermove',
    (e) => {
      if (!dragging || !enabled()) return
      orbit -= e.movementX * 0.006
      pitch = clamp(pitch + e.movementY * 0.006, 0.06, 1.42)
      overhead = false
    },
    options,
  )
  const release = () => {
    dragging = false
    keys.delete('MouseWork')
  }
  for (const ev of ['pointerup', 'lostpointercapture', 'pointercancel']) canvas.addEventListener(ev, release, options)
  addEventListener('blur', release, options)
  canvas.addEventListener(
    'wheel',
    (e) => {
      if (!enabled() || e.ctrlKey) return
      e.preventDefault()
      distance = clamp(distance * Math.exp(e.deltaY * 0.0012), 4, 24)
    },
    { ...options, passive: false },
  )
  return {
    toggle() {
      overhead = !overhead
    },
    reset() {
      pitch = 0.39
      orbit = 1.09
      distance = 9
      overhead = false
    },
    update(a, truck, dt, pad) {
      if (pad?.pad) {
        orbit -= pad.rx * dt * 2
        pitch = clamp(pitch + pad.ry * dt, .06, 1.42)
      }
      orbit += dt * 1.95 * (Number(keys.has('KeyF')) - Number(keys.has('KeyR')))
      const dig = !!a.tread && !!a.load
      const facing = a.yaw + (dig ? a.deck.rotation.y : 0)
      const yaw = facing + orbit,
        angle = overhead ? Math.PI / 2 - 0.025 : pitch
      const radius = overhead ? Math.max(14, distance) : distance * (dig ? 1.27 : truck ? 1.13 : 1)
      const offset = truck ? -1.5 : dig ? 1.9 : 1.55
      const x = a.x + Math.sin(facing) * offset,
        z = a.z + Math.cos(facing) * offset
      look.set(x, T.height(a.x, a.z) + (dig ? 2.45 : truck ? 1.85 : 1.28), z)
      eye.set(
        x - radius * Math.cos(angle) * Math.sin(yaw),
        look.y + radius * Math.sin(angle),
        z - radius * Math.cos(angle) * Math.cos(yaw),
      )
      // Raise the eye until even the near lip of a berm clears the viewing ray.
      for (let i = 1; i <= 12; i++) {
        const f = i / 12
        const floor = T.height(x + (eye.x - x) * f, z + (eye.z - z) * f) + 0.52
        eye.y = Math.max(eye.y, look.y + (floor - look.y) / f)
      }
      camera.position.copy(eye)
      camera.lookAt(look)
    },
    dispose() {
      ctl.abort()
    },
  }
}
