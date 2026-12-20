import assert from 'node:assert/strict'
import { spawn, stepCar, recover } from '../src/kit/rally/dynamics.js'
import { buildStage, clamp } from '../src/kit/rally/stage.js'
import spec from '../games/rallye/game.js'
const road = buildStage(spec.route, 17)
const tick = (p, input, n = 1, stage = road) => {
  for (let j = 0; j < n; j++) stepCar(p, input, spec.route, stage, 1 / 60)
}
const parked = spawn(road)
tick(parked, {}, 300)
assert.equal(parked.time, 0)
const left = spawn(road),
  right = spawn(road)
tick(left, { throttle: 1 }, 135)
Object.assign(right, left)
tick(left, { steer: 1 }, 22)
tick(right, { steer: -1 }, 22)
assert(left.x > 0 && right.x < 0 && left.h > 0 && right.h < 0)
const brakeDistances = []
for (let variant = 0; variant < 3; variant++) {
  const stage = buildStage({ ...spec.route, variant }, 17)
  const p = spawn(stage)
  Object.assign(p, { started: true, v: 22 })
  for (let j = 0; j < 600 && p.v > 0.35; j++) tick(p, { throttle: -1 }, 1, stage)
  assert(p.v <= 0.35)
  brakeDistances.push(p.s)
  const q = spawn(stage)
  tick(q, { throttle: 1 }, 850, stage)
  assert(q.hits > 0 && q.damage > 0, 'Driving straight through the first bend should hit the verge')
  recover(q, stage)
  assert.equal(q.penalty, 3)
  assert.equal(q.v, 0)
  assert.equal(q.lane, 0)
  // A feedback driver reads the same road, speed calls and tyre limits as the player.
  const r = { ...spec.route, variant },
    c = stage
  const car = spawn(c)
  for (let t = 0; t < 60 * 240 && car.s < c.length; t++) {
    const speed = car.v,
      dist = 6 + 0.51 * speed
    const a = c.at(car.s + dist),
      h = Math.atan2(a.x - car.x, a.z - car.z) - car.h
    const steer = clamp(h * 4.8 - 0.16 * car.yaw, -1, 1)
    const target = c.notes.reduce(
      (v, n) =>
        n.end < car.s
          ? v
          : Math.min(v, Math.sqrt(((n.speed / 3.6) * 0.87) ** 2 + Math.max(0, n.s - car.s - 10) * c.grip * 12)),
      34,
    )
    stepCar(car, { steer, throttle: clamp((target - speed) * 0.8, -1, 1) }, r, c, 1 / 60)
  }
  assert(car.s >= c.length && car.hits === 0)
  console.log(c.name, car.time.toFixed(2), 's', p.s.toFixed(1), 'm braking')
}
assert(brakeDistances[1] < brakeDistances[0] && brakeDistances[0] < brakeDistances[2])
const standard = spawn(road)
tick(standard, { throttle: 1 }, 200)
const slide = { ...standard }
tick(standard, { steer: 1 }, 30)
tick(slide, { steer: 1, fire: true }, 30)
assert(slide.slip > standard.slip)
const reverse = spawn(road)
tick(reverse, { throttle: 1 }, 80)
while (reverse.v > 0.25) tick(reverse, { throttle: -1 })
tick(reverse, { throttle: -1 }, 10)
assert.equal(reverse.v, 0)
tick(reverse, { throttle: -1 }, 30)
assert(reverse.v < 0)
