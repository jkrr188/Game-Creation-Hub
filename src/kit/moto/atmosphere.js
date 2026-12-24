import * as T from 'three/webgpu'

// A local rain volume follows the camera. One draw call, no world-sized emitter.
export function atmosphere(root, stage, ctx) {
  let sky = 0,
    wet = 0,
    base = null,
    sun = null,
    road = null,
    baseRoad = null,
    elapsed = 0
  const rainGeo = new T.BufferGeometry(),
    lines = new Float32Array(960 * 6)
  rainGeo.setAttribute('position', new T.BufferAttribute(lines, 3))
  const rain = new T.LineSegments(
    rainGeo,
    new T.LineBasicMaterial({ color: 0xc2ddff, transparent: true, opacity: 0.46, depthWrite: false }),
  )
  rain.frustumCulled = false
  rain.visible = false
  root.add(rain)
  const visor = document.createElement('div')
  visor.style.cssText = 'position:absolute;inset:0;pointer-events:none;opacity:0;z-index:1'
  const spots = []
  for (let i = 0; i < 32; i++) {
    const x = (i % 2 ? 85 : 0) + Math.random() * 15,
      y = Math.random() * 100
    spots.push(
      'radial-gradient(ellipse ' +
        (4 + Math.random() * 17) +
        'px ' +
        (4 + Math.random() * 12) +
        'px at ' +
        x +
        '% ' +
        y +
        '%,#392313dc 0%,#51331ab0 57%,transparent 80%)',
    )
  }
  visor.style.background = spots.join(',')
  stage.append(visor)
  const gold = new T.Color(0xffa154),
    storm = new T.Color(0xa6c8ef)
  let mud = 0
  return {
    set(id) {
      sky = id
      elapsed = 0
      wet = sky === 2 ? 1 : 0
    },
    get wet() {
      return wet
    },
    get mud() {
      return mud
    },
    splash(strength) {
      mud = Math.min(0.94, mud + strength)
    },
    update(dt, camera, quality, ribbon, ego) {
      elapsed += dt
      if (sun !== ctx.sun && ctx.sun) {
        sun = ctx.sun
        base = {
          color: sun.color.clone(),
          power: sun.intensity,
          offset: ctx.sunOff.clone(),
          light: ctx.scene.backgroundIntensity,
        }
      }
      const dusk = sky === 1 ? 1 : sky === 3 ? 0.5 - 0.5 * Math.cos(elapsed * 0.025) : 0
      wet = sky === 3 ? T.MathUtils.smoothstep(Math.sin(elapsed * 0.042), 0.1, 0.95) : sky === 2 ? 1 : 0
      if (sun) {
        sun.color
          .copy(base.color)
          .lerp(gold, dusk * 0.8)
          .lerp(storm, wet)
        sun.intensity = base.power * (1 - 0.18 * dusk - 0.55 * wet)
        ctx.sunOff.copy(base.offset)
        ctx.sunOff.y *= 1 - 0.56 * dusk
        ctx.scene.backgroundIntensity = base.light * (1 - 0.24 * dusk - 0.4 * wet)
      }
      if (ribbon?.material?.color) {
        if (road !== ribbon.material) {
          road = ribbon.material
          baseRoad = { color: road.color.clone(), roughness: road.roughness }
        }
        road.color.copy(baseRoad.color).multiplyScalar(1 - 0.42 * wet)
        if (Number.isFinite(baseRoad.roughness)) road.roughness = baseRoad.roughness * (1 - 0.65 * wet)
      }
      mud = Math.max(0, mud - dt * 0.17)
      visor.style.opacity = ego ? String(mud) : '0'
      rain.visible = wet > 0.04
      if (!rain.visible) return
      const n = Math.floor(wet * (quality === 'low' ? 175 : quality === 'medium' ? 360 : 960))
      for (let i = 0; i < n; i++) {
        const j = i * 6,
          x = ((i * 17.213 + elapsed * 2) % 32) - 16,
          y = 10 - ((i * 11.35 + elapsed * 17) % 20),
          z = ((i * 5.77) % 32) - 16
        lines[j] = x
        lines[j + 1] = y
        lines[j + 2] = z
        lines[j + 3] = x + 0.043
        lines[j + 4] = y - 0.37
        lines[j + 5] = z
      }
      rain.position.copy(camera.position)
      rainGeo.setDrawRange(0, n * 2)
      rainGeo.attributes.position.needsUpdate = true
    },
    dispose() {
      visor.remove()
    },
  }
}
