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

// Laufzeit-Ende (src/kit/trail.js): g.ergebnis nach dem Zieleinlauf, Endkarte mit demselben Objekt, errors() bei Fehler im Schritt
{
  const { runTrail } = await import('../src/kit/trail.js')
  const over = [],
    toasts = []
  let boom = 0
  const hud = {
    toast(t) {
      toasts.push(t)
      if (boom > 0) {
        boom--
        throw new Error('Toast kaputt')
      }
    },
    gameOver: (...a) => over.push(a),
    update() {},
  }
  const t = runTrail({ scene: null, camera: null, renderer: null, spec: downhill, hud, audio: { engine() {}, play() {} } })
  assert.deepEqual(t.errors(), [])
  assert.equal(t.g.ergebnis, null)
  const log = console.error,
    geloggt = []
  console.error = (...a) => geloggt.push(a[1]) // erwartete Meldungen nicht in die Ausgabe
  boom = 2 // die ersten zwei Meldungen (Tore) werfen – das Spiel muss trotzdem weiterlaufen und ins Ziel kommen
  let n = 0
  for (; !t.g.over && n < 60 * 600; n++) {
    const p = t.state().ride
    t.setInput({ throttle: 1, steer: Math.max(-1, Math.min(1, -p.lane * 0.32)) })
    t.step(1 / 60)
  }
  console.error = log
  assert.ok(t.g.over, 'Trail kommt ins Ziel')
  assert.deepEqual(geloggt, ['step', 'step'])
  assert.equal(t.errors().length, 2)
  assert.deepEqual(
    t.errors().map((e) => [e.hook, e.msg]),
    [
      ['step', 'Toast kaputt'],
      ['step', 'Toast kaputt'],
    ],
  )
  assert.ok(t.errors()[0].zeit > 0)
  const e = t.g.ergebnis
  assert.equal(e.geschafft, true)
  assert.equal(e.grund, 'ziel')
  assert.deepEqual(
    e.werte.map((w) => w.name),
    ['Zeit', 'Bestzeit', 'Punkte'],
  )
  assert.equal(e.werte[2].wert, t.g.score)
  assert.match(e.werte[0].wert, /^\d+\.\d\d s$/)
  assert.equal(over.length, 1)
  assert.equal(over[0][2].title, 'Ziel erreicht')
  assert.equal(over[0][2].ergebnis, e)
  assert.match(over[0][2].text, /Bestzeit .* Punkte$/)
  const s = t.state().ride.s
  t.step(1 / 60) // nach dem Ende passiert nichts mehr
  assert.equal(t.state().ride.s, s)
  assert.equal(over.length, 1)
  console.log('Trail-Ende: g.ergebnis', JSON.stringify(e.werte), '· errors()', t.errors().length, 'nach', n, 'Schritten')
}
