import assert from 'node:assert/strict'
import { compress } from '../src/kit/moto/lines.js'
import { shell, spruce, canopy } from '../src/kit/moto/gear.js'

const ground = { H: new Float32Array([6, 6, -5]), cell: (x) => x }
const depth = new Float32Array(3)
assert.equal(compress(ground, depth, 2, 0, 1, 0.75), false)
compress(ground, depth, 0, 0, 1, 0.75)
compress(ground, depth, 1, 0, 0, 0.75)
assert.ok(ground.H[0] < ground.H[1])
for (let i = 0; i < 200; i++) compress(ground, depth, 0, 0, 1, 0.8)
assert.ok(Math.abs(ground.H[0] - 5.925) < 1e-5)
assert.ok(Math.abs(ground.H[0] + depth[0] - 6) < 1e-5)
for (const g of [
  spruce(),
  canopy(2, 0.5),
  shell([
    [0, 0.2, 0.1],
    [0.5, 0.18, 0.12],
  ]),
]) {
  g.computeBoundingSphere()
  assert.ok(Number.isFinite(g.boundingSphere.radius) && g.boundingSphere.radius > 0)
  assert.ok(g.attributes.normal.array.every(Number.isFinite))
  g.dispose()
}
