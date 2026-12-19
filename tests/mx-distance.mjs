import assert from 'node:assert/strict'
import * as THREE from 'three'
import { terrainRange } from '../src/kit/moto/distance.js'
import { machine } from '../src/kit/moto/plant.js'
for (const [w, h] of [
  [60, 60],
  [59, 58],
  [4, 3],
  [1, 60],
  [17, 29],
]) {
  const geo = new THREE.PlaneGeometry(w, h, w, h).rotateX(-Math.PI / 2)
  const update = terrainRange(geo, w, h)
  const dense = geo.drawRange.count
  update(500, 500, 112)
  const { start, count } = geo.drawRange,
    indices = geo.index.array.subarray(start, start + count)
  const edges = new Set(indices)
  let area = 0
  for (let i = 0; i < indices.length; i += 3) {
    const [a, b, c] = indices.subarray(i, i + 3)
    const z = (j) => Math.floor(j / (w + 1)),
      x = (j) => j % (w + 1)
    const size = (z(b) - z(a)) * (x(c) - x(a)) - (z(c) - z(a)) * (x(b) - x(a))
    assert.ok(size > 0)
    area += size / 2
  }
  assert.equal(area, w * h)
  for (let i = 0; i <= w; i++) assert.ok(edges.has(i) && edges.has(h * (w + 1) + i))
  for (let i = 0; i <= h; i++) assert.ok(edges.has(i * (w + 1)) && edges.has(i * (w + 1) + w))
  update(0, 0, 112)
  assert.equal(geo.drawRange.count, dense)
  assert.equal(geo.drawRange.start, 0)
  console.log(w, h, dense / 3, count / 3)
}
for (const id of [2, 3, 4]) {
  const { detail, proxy } = machine(new THREE.Group(), id)
  let triangles = 0
  detail.traverse((m) => {
    if (m.isMesh) triangles += m.geometry.attributes.position.count / 3
  })
  assert.ok(triangles < 9000 && triangles > 1000)
  assert.ok(proxy.children[0].geometry.attributes.position.count / 3 < 100)
}
