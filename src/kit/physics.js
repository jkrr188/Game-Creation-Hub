// Physik-Grundlage: Rapier-Welt, feste 60-Hz-Schleife, Fahrzeuge.

export const HZ = 60
export const DT = 1 / HZ

export async function initPhysics() {
  const {default:RAPIER}=await import('@dimforge/rapier3d-compat')
  await RAPIER.init()
  return RAPIER
}

export function createWorld(R) {
  const world = new R.World({ x: 0, y: -9.81, z: 0 })
  world.timestep = DT
  return world
}

// Feste Schleife: Simulation hängt nie an der Bildrate.
export function createFixedLoop(step, maxSteps = 5) {
  let acc = 0
  return {
    advance(realDt) {
      acc = Math.min(acc + realDt, maxSteps * DT)
      let n = 0
      while (acc >= DT - 1e-9 && n < maxSteps) { step(DT); acc -= DT; n++ }
      return n
    },
    stepN(n) { for (let i = 0; i < n; i++) step(DT) },
  }
}

// Fahrgefühl-Presets. Werte einmal von Hand abstimmen, dann in jedem Spiel wiederverwenden.
export const HANDLING = {
  arcade: { mass: 900, engine: 2600, brake: 40, maxSteer: 0.55, grip: 2.4, stiffness: 28, rest: 0.35, travel: 0.3, downforce: 6, steerSpeed: 4.5 },
  drift: { mass: 900, engine: 2400, brake: 35, maxSteer: 0.65, grip: 1.25, stiffness: 26, rest: 0.35, travel: 0.3, downforce: 5, steerSpeed: 5.5 },
  truck: { mass: 1500, engine: 3600, brake: 60, maxSteer: 0.45, grip: 2.0, stiffness: 34, rest: 0.4, travel: 0.35, downforce: 4, steerSpeed: 3.2 },
}

export const CAR_DIMS = { w: 1.9, h: 0.7, l: 4.0, wheelR: 0.38, wheelX: 0.85, wheelZ: 1.3, wheelY: -0.15 }

export function createCar(R, world, { pos = { x: 0, y: 1.5, z: 0 }, yaw = 0, handling = 'arcade', dims = CAR_DIMS } = {}) {
  const h = typeof handling === 'string' ? HANDLING[handling] : handling
  const q = { x: 0, y: Math.sin(yaw / 2), z: 0, w: Math.cos(yaw / 2) }
  const body = world.createRigidBody(
    R.RigidBodyDesc.dynamic().setTranslation(pos.x, pos.y, pos.z).setRotation(q)
      .setLinearDamping(0.08).setAngularDamping(0.6).setCcdEnabled(true))
  const col = world.createCollider(
    R.ColliderDesc.cuboid(dims.w / 2, dims.h / 2, dims.l / 2).setMass(h.mass)
      .setFriction(0.5).setRestitution(0.1)
      .setActiveEvents(R.ActiveEvents.COLLISION_EVENTS | R.ActiveEvents.CONTACT_FORCE_EVENTS), body)
  // Schwerpunkt tief legen: Auto kippt nicht so leicht.
  body.setAdditionalMassProperties(0, { x: 0, y: -0.45, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0, w: 1 }, true)

  const vc = world.createVehicleController(body)
  vc.indexUpAxis = 1
  vc.setIndexForwardAxis = 2
  const wheels = [[-1, 1], [1, 1], [-1, -1], [1, -1]] // FL FR RL RR (vorne = +Z)
  for (const [sx, sz] of wheels) {
    vc.addWheel({ x: sx * dims.wheelX, y: dims.wheelY, z: sz * dims.wheelZ }, { x: 0, y: -1, z: 0 }, { x: -1, y: 0, z: 0 }, h.rest, dims.wheelR)
  }
  for (let i = 0; i < 4; i++) {
    vc.setWheelSuspensionStiffness(i, h.stiffness)
    vc.setWheelMaxSuspensionTravel(i, h.travel)
    vc.setWheelFrictionSlip(i, i < 2 ? h.grip : h.grip * 0.9)
    vc.setWheelSuspensionCompression(i, 2.3)
    vc.setWheelSuspensionRelaxation(i, 2.8)
    vc.setWheelMaxSuspensionForce(i, 1e5)
  }

  let input = { throttle: 0, steer: 0, brake: 0, boost: 0 }
  let steer = 0
  const car = {
    body, collider: col, controller: vc, handling: h,
    setInput(i) { input = { ...input, ...i } },
    get input() { return input },
    update(dt) {
      steer += Math.max(-h.steerSpeed * dt, Math.min(h.steerSpeed * dt, input.steer * h.maxSteer - steer))
      const v = vc.currentVehicleSpeed()
      const t = input.throttle
      // Rückwärts nur wenn fast stehend, sonst bremst „zurück“.
      const braking = (t < 0 && v > 1.5) || (t > 0 && v < -1.5)
      const force = braking ? 0 : t * h.engine * (t < 0 ? 0.6 : 1) * (1 + 0.6 * (input.boost || 0))
      const brake = Math.max(input.brake ? h.brake : 0, braking ? h.brake * 0.6 : 0, t === 0 ? 0.6 : 0)
      vc.setWheelSteering(0, steer); vc.setWheelSteering(1, steer)
      for (let i = 0; i < 4; i++) {
        vc.setWheelEngineForce(i, i >= 2 ? force : force * 0.5)
        vc.setWheelBrake(i, i >= 2 ? brake : brake * 0.7)
        // Handbremse: Hinterräder rutschen.
        vc.setWheelFrictionSlip(i, input.brake && i >= 2 ? h.grip * 0.35 : (i < 2 ? h.grip : h.grip * 0.9))
      }
      // Anpressdruck mit Tempo: liegt bei Speed ruhiger.
      const down = h.downforce * Math.abs(v) * body.mass() * dt
      body.applyImpulse({ x: 0, y: -down * 0.05, z: 0 }, true)
      vc.updateVehicle(dt)
    },
    speed() { return vc.currentVehicleSpeed() },
    position() { return body.translation() },
    rotation() { return body.rotation() },
    forward() { const r = body.rotation(); return rotate(r, { x: 0, y: 0, z: 1 }) },
    up() { return rotate(body.rotation(), { x: 0, y: 1, z: 0 }) },
    // Selbst-Aufrichten: zurück auf die Räder, Richtung behalten.
    flip() {
      const f = car.forward(); const yaw = Math.atan2(f.x, f.z); const p = body.translation()
      body.setTranslation({ x: p.x, y: p.y + 1.2, z: p.z }, true)
      body.setRotation({ x: 0, y: Math.sin(yaw / 2), z: 0, w: Math.cos(yaw / 2) }, true)
      body.setLinvel({ x: 0, y: 0, z: 0 }, true); body.setAngvel({ x: 0, y: 0, z: 0 }, true)
    },
    remove() { world.removeVehicleController(vc); world.removeRigidBody(body) },
  }
  return car
}

export function rotate(q, v) {
  const { x, y, z, w } = q
  const ix = w * v.x + y * v.z - z * v.y, iy = w * v.y + z * v.x - x * v.z
  const iz = w * v.z + x * v.y - y * v.x, iw = -x * v.x - y * v.y - z * v.z
  return { x: ix * w + iw * -x + iy * -z - iz * -y, y: iy * w + iw * -y + iz * -x - ix * -z, z: iz * w + iw * -z + ix * -y - iy * -x }
}
