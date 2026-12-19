import assert from 'node:assert/strict'
import { soil, drive } from '../src/kit/moto/soil.js'
const n = 65
const T = { x0: -32, z0: -32, nx: n, nz: n, H: new Float32Array(n * n).fill(5), cell: (x, z) => x + 32 + n * (z + 32) }
const mass = () => T.H.reduce((a, b) => a + b, 0)
const original = mass()
const ground = soil(T, (i, v) => {
  assert.ok(i >= 0 && i < T.H.length)
  T.H[i] = v
})
const near = (a, b) => assert.ok(Math.abs(a - b) < 0.001, `${a} vs ${b}`)
near(ground.scoop(0, 0, 12, 8, 0.1), 0)
let bucket = 0
for (let i = 0; i < 180; i++) bucket += ground.scoop(0, 0, Math.max(0, 12 - bucket), -3, 1 / 60)
near(bucket, 12)
near(mass() + bucket, original)
near(ground.spill(14, 12, bucket), bucket)
near(mass(), original)
assert.equal(ground.blade(-8, 0, 0, 4.4, 0), 0)
for (let i = 0; i < 80; i++) ground.blade(-8, i / 10, 0, 4.5, 0.1)
near(mass(), original)
assert.ok(T.H[T.cell(-8, 9)] > 5)
assert.ok(T.H[T.cell(-8, 1)] < 5)
for (let i = 0; i < 90; i++) ground.spill(30, i / 6, 0.5, true)
near(mass(), original + 45)
for (const type of [2, 3, 4]) {
  const a = { yaw: 0 }
  for (let i = 0; i < 120; i++) drive(a, type, 0, 1, 0, 0, 1 / 60)
  if (type === 4) assert.equal(a.yaw, 0)
  else assert.ok(a.yaw > 1)
  for (let i = 0; i < 120; i++) drive(a, type, 1, 0, 0, 0, 1 / 60)
  const forward = a.speed
  for (let i = 0; i < 120; i++) drive(a, type, 0, 0, 0, 0, 1 / 60)
  assert.ok(forward > 0)
  near(a.speed, 0)
}
console.log('Bucket, spill, blade, material balance, steering and braking OK')
