import assert from 'node:assert/strict'
import { direct, compare } from '../src/hub/director.js'
import { plan, positive } from '../src/hub/blueprints.js'
import { checkStart } from '../src/hub/playcheck.js'
import { drive, course } from '../src/kit/trail-math.js'

assert.equal(plan('MX mit einem Auto am Streckenrand bei 100 FPS').id, 'dreckflug-mx')
assert.equal(plan('Plattformer auf einer Insel mit Autos').id, 'sternensprung')
assert.equal(plan('Arcade Shooter mit einem Auto').id, 'strassenrausch')
assert.equal(plan('100 FPS'), null)
assert.equal(plan('Rallye ohne Drift').changes['route.grip'], undefined)
assert.equal(plan('Rallye ohne Ansagen mit 144 km/h').changes['route.max'], 40)
assert.equal(plan('Rallye ohne Ansagen').changes['route.voice'], false)
assert.equal(plan('Motocross ohne Gegner').changes['race.opponents'], 0)
assert.equal(plan('MTB mit 72 km/h').changes['route.max'], 20)
assert.equal(plan('Rallye mit 500 km/h').changes['route.max'], undefined)
assert.ok(!positive('Ohne Schnee, aber mit Asphalt').includes('schnee'))
assert.ok(direct('Schöneres Licht', true).focus.includes('Erste Spielminute'))
assert.ok(direct('Nur die Grafik ändern, nicht schneller beschleunigen').limits.length)
assert.deepEqual(direct('Nicht schneller beschleunigen').measures, [])
const faster = direct('Schneller beschleunigen')
assert.equal(compare(faster, { speed: 10 }, { speed: 10 })[0].ok, false)
assert.equal(compare(faster, { speed: 10 }, { speed: 12 })[0].ok, true)
assert.equal(compare(faster, { speed: 10 }, {})[0].ok, false)
assert.equal(compare(direct('Niedriger springen'), { jump: 1 }, { jump: 0.8 })[0].ok, true)
assert.equal(compare(direct('Höher springen'), { jump: 1 }, { jump: 0.8 })[0].ok, false)
const r = { bike: true, length: 1200, max: 23, width: 2.7, grip: 5, variant: 0 }
const c = course({ world: { seed: 7 }, route: r })
const p = { s: 0, y: c.y(0), time: 0, v: 0, vy: 0, side: 0, lane: 0, gate: 100, points: 0, flight: 0 }
let input,
  frames = 0
const api = {
  g: {},
  state: () => ({ ride: p }),
  step: (dt) => drive(p, input, r, c, dt),
  setInput: (i) => {
    input = i
  },
}
const metrics = {}
const checks = checkStart(api, 'trail', { route: r }, metrics, () => frames++)
assert.ok(
  checks.every((c) => !c.required || c.ok),
  JSON.stringify(checks),
)
assert.equal(frames, 3)
for (const key of ['speed', 'steer', 'jump', 'brake']) assert.ok(metrics[key] > 0, key)
console.log('Director and MTB comparisons passed')
