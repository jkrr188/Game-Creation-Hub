import * as THREE from 'three/webgpu'

// Marker lights use a single unlit instanced mesh, no dynamic lights or shadows.
export function artDirection(root, terrain, spec) {
  let lamps
  const machines = new WeakMap()
  function nightMarkers() {
    const n = Math.ceil(terrain.L / 6)
    const lights = new THREE.InstancedMesh(
      new THREE.BoxGeometry(0.14, 0.43, 0.12),
      new THREE.MeshBasicMaterial({ toneMapped: false }),
      n * 2,
    )
    const m = new THREE.Matrix4()
    const ice = new THREE.Color(0x71fff2),
      amber = new THREE.Color(0xffb146)
    for (let i = 0; i < n; i++) {
      const p = terrain.at((i * terrain.L) / n)
      for (let side = 0; side < 2; side++) {
        const d = (side ? 1 : -1) * (terrain.W + 0.62)
        const x = p.x + Math.cos(p.yaw) * d,
          z = p.z - Math.sin(p.yaw) * d
        m.makeRotationY(p.yaw).setPosition(x, terrain.height(x, z) + 0.48, z)
        lights.setMatrixAt(2 * i + side, m)
        lights.setColorAt(2 * i + side, Math.abs(p.k) > 0.001 && Math.sign(p.k) !== Math.sign(d) ? amber : ice)
      }
    }
    root.add(lights)
    return lights
  }
  return {
    apply(style) {
      const look = spec.artStyles?.[style]
      const night = !!look && style === 'neon'
      if (night && !lamps && !spec.mxMode) lamps = nightMarkers()
      if (lamps) lamps.visible = night
      root.traverse((o) => {
        if (!o.isMesh || !o.material?.color) return
        const mat = o.material
        // Role materials have just been rebuilt by applyStyle. Machinery keeps its material.
        if (o.userData.mxPlant) {
          if (!machines.has(mat)) machines.set(mat, mat.map)
          mat.color.set(look?.kit ?? 0xffffff)
          const simplified = !!look && (style === 'comic' || style === 'lowpoly')
          const map = simplified ? null : machines.get(mat)
          if (map !== mat.map) {
            mat.map = map
            mat.needsUpdate = true
          }
          mat.roughness = simplified ? 0.84 : 0.52
          mat.metalness = simplified ? 0.04 : 0.28
          mat.emissive.set(night ? 0x11232a : 0)
          return
        }
        if (!look || o.userData.restyle) return
        if (o.userData.role === 'tree') mat.color.multiply(new THREE.Color(look.leaves))
        if (o.userData.role === 'crate' && mat.vertexColors) mat.color.multiply(new THREE.Color(look.kit))
        if (night && mat.emissive && o.userData.role === 'player') {
          mat.emissive.set(0x134456)
          mat.emissiveIntensity = 0.55
        }
      })
    },
    dispose() {
      lamps?.dispose()
    },
  }
}
