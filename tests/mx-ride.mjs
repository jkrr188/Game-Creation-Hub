import assert from 'node:assert/strict'
import { riderInput, resetRide, wheelie, suspension, transmission } from '../src/kit/moto/ride.js'
const read = riderInput(),
  keys = () => false
const pad = {
  index: 1,
  axes: [0.09, 1, 0, 0],
  buttons: Array.from({ length: 17 }, () => ({ pressed: false, value: 0 })),
}
pad.buttons[7].value = 0.52
pad.buttons[3].pressed = true
const sample = () => read([null, pad], keys)
const first = sample()
assert.equal(first.steer, 0)
assert.equal(first.weight, 1)
assert.ok(first.rt > 0.49 && first.rt < 0.52)
assert.ok(first.cam && !sample().cam)
assert.equal(read([], keys).rt, 0)
assert.equal(read([], (k) => k === 'KeyQ').weight, 1)
for (const hz of [60, 120]) {
  const b = { speed: 14, gas: 0.8, ground: true, steer: 0, n: 1 }
  resetRide(b)
  function hold(weight, seconds, rear = false) {
    for (let i = 0; i < Math.round(hz * seconds); i++) if (wheelie(b, { weight, rear }, 1 / hz)) return true
    return false
  }
  hold(0, 2)
  assert.equal(b.lift, 0)
  assert.ok(!hold(1, 0.65) && !hold(0.43, 2))
  assert.ok(b.lift > 0.6 && b.balanceMetres > 25)
  hold(0, 0.6, true)
  assert.equal(b.lift, 0)
  assert.ok(hold(1, 2))
  resetRide(b)
  suspension(b, 1 / hz, 0.1, 0)
  assert.ok(b.fork > b.shock)
  transmission(b, {}, 1 / hz, false)
  assert.equal(b.gear, 2)
  transmission(b, { down: true }, 1 / hz, true)
  assert.equal(b.gear, 1)
}
