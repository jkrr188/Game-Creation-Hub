import assert from 'node:assert/strict'
import { course, drive } from '../src/kit/trail-math.js'
import downhill from '../games/downhill/game.js'
import rallye from '../games/rallye/game.js'
import { plan } from '../src/hub/blueprints.js'
assert.equal(plan('MX Autopilot mit cleanen Whips').changes['bike.assist'], 3.2)
assert.equal(plan('Survival').id, 'nachtflut')
assert.equal(plan('Downhill Bike').id, 'downhill')
for (const spec of [downhill, rallye]) {
  for (const variant of [0, 1, 2]) {
    const route = { ...spec.route, variant }
    const c = course(spec)
    const p = { s: 0, y: 0, lane: 0, v: 0, vy: 0, side: 0, flight: 0, time: 0, gate: 100, points: 0 }
    let air = false
    for (let j = 0; j < 18000 && p.s < route.length; j++) {
      drive(p, { throttle: 1, steer: Math.max(-1, Math.min(1, -p.lane * 0.32)), fire: j === 140 }, route, c, 1 / 60)
      air ||= p.air
      assert(Number.isFinite(p.y) && Math.abs(p.lane) <= route.width + 1.4)
    }
    assert.equal(p.s, route.length)
    assert.equal(air, route.bike)
    assert.ok(p.gate >= route.length)
  }
}
console.log('Six courses, gates, jump and landing OK')
