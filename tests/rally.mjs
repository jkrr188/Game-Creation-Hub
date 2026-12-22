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

// Laufzeit-Ende: runRally setzt g.ergebnis aus rallyEnde (src/kit/rally/ende.js) und gibt es mit der Endkarte weiter.
// runRally selbst braucht DOM und Bibliothek – hier die Bausteine, die es benutzt (Browser: tests/e2e).
{
  const { rallyEnde, clock } = await import('../src/kit/rally/ende.js')
  const { fehlerListe, ergebnis } = await import('../src/kit/ergebnis.js')
  assert.equal(clock(83.456), '1:23.46')
  const e = rallyEnde({ time: 83.456, hits: 2, penalty: 3, name: 'Testprüfung', best: 80, eligible: true })
  assert.equal(e.title, '1:23.46')
  assert.equal(e.text, 'Testprüfung · 2 Kontakte · +3 s · Bestzeit 1:20.00')
  assert.deepEqual(e.ergebnis, {
    geschafft: true,
    grund: 'ziel',
    werte: [
      { name: 'Zeit', wert: '1:23.46' },
      { name: 'Bestzeit', wert: '1:20.00' },
      { name: 'Kontakte', wert: 2 },
      { name: 'Strafe', wert: '+3 s' },
      { name: 'Wertung', wert: 'Bestzeit-Wertung' },
    ],
  })
  // Training (Fahrwerte geändert): keine Bestzeit in Text und Werten
  const tr = rallyEnde({ time: 70, hits: 0, penalty: 0, name: 'X', best: null, eligible: false })
  assert.equal(tr.text, 'X · 0 Kontakte · +0 s · Training mit geänderten Fahrwerten')
  assert.deepEqual(
    tr.ergebnis.werte.map((w) => w.name),
    ['Zeit', 'Kontakte', 'Strafe', 'Wertung'],
  )
  assert.equal(tr.ergebnis.werte.at(-1).wert, 'Training')
  // Ein echter Zieleinlauf: Fahrer-Schleife wie oben, Ende-Werte aus dem Wagen
  const c = buildStage(spec.route, 17),
    car = spawn(c)
  for (let t = 0; t < 60 * 240 && car.s < c.length; t++) {
    const a = c.at(car.s + 6 + 0.51 * car.v),
      h = Math.atan2(a.x - car.x, a.z - car.z) - car.h
    const target = c.notes.reduce(
      (v, n) =>
        n.end < car.s
          ? v
          : Math.min(v, Math.sqrt(((n.speed / 3.6) * 0.87) ** 2 + Math.max(0, n.s - car.s - 10) * c.grip * 12)),
      34,
    )
    stepCar(car, { steer: clamp(h * 4.8 - 0.16 * car.yaw, -1, 1), throttle: clamp((target - car.v) * 0.8, -1, 1) }, spec.route, c, 1 / 60)
  }
  assert(car.s >= c.length)
  const ziel = rallyEnde({ time: car.time + car.penalty, hits: car.hits, penalty: car.penalty, name: c.name, best: car.time + car.penalty, eligible: true })
  assert.equal(ziel.ergebnis.geschafft, true)
  assert.equal(ziel.ergebnis.werte[0].wert, clock(car.time + car.penalty))
  assert.equal(ziel.title, ziel.ergebnis.werte[0].wert)
  // errors(): ein Fehler im Schritt wird abgefangen und gesammelt (höchstens 50), danach geht es weiter
  const log = console.error
  console.error = () => {}
  const f = fehlerListe({ zeit: () => 1.5 })
  let weiter = 0
  for (let i = 0; i < 60; i++) {
    f.fang('step', () => {
      if (i % 2 === 0) throw new Error('kaputt ' + i)
      weiter++
    })
  }
  assert.equal(weiter, 30)
  assert.equal(f.liste.length, 30)
  assert.deepEqual(f.liste[0], { hook: 'step', msg: 'kaputt 0', zeit: 1.5 })
  for (let i = 0; i < 60; i++) f.fang('tick', () => { throw 'Text statt Error' }) // eslint-disable-line no-throw-literal
  console.error = log
  assert.equal(f.liste.length, 50)
  assert.equal(f.liste.at(-1).msg, 'Text statt Error')
  assert.equal(f.fang('ok', () => 7), 7)
  // ergebnis(): Werte ohne Inhalt fallen weg, Grund ergänzt
  assert.deepEqual(ergebnis(false, null, [{ name: 'A', wert: 0 }, { name: 'B', wert: '' }, { name: 'C', wert: NaN }, null]), {
    geschafft: false,
    grund: 'ende',
    werte: [{ name: 'A', wert: 0 }],
  })
  console.log('Rallye-Ende:', ziel.title, JSON.stringify(ziel.ergebnis.werte), '· errors()-Liste OK')
}

// Bestzeit + Zwischenzeiten im Kit-Spielstand (src/kit/rally/ende.js rallyBestzeit): der alte Schlüssel
// 'pass17:v3:<slug>:[…]' mit { time, splits } wird einmal übernommen und bleibt stehen; das Probespiel speichert nichts.
{
  const { rallyBestzeit } = await import('../src/kit/rally/ende.js')
  const { rekordeFuer, kurz } = await import('../src/kit/rekorde.js')
  const ls = new Map()
  globalThis.localStorage = {
    getItem: (k) => (ls.has(k) ? ls.get(k) : null),
    setItem: (k, v) => ls.set(k, String(v)),
    removeItem: (k) => ls.delete(k),
  }
  const record = 'pass17:v3:rallye:' + JSON.stringify([spec.world.seed, 0, 1800, 7, 1, 1, 1, 1])
  ls.set(record, JSON.stringify({ time: 101.5, splits: [33.1, 68.2] }))
  const b = rallyBestzeit(rekordeFuer({}, 'rallye'), record)
  assert.deepEqual(b.best(), { time: 101.5, splits: [33.1, 68.2] }, 'alte Bestzeit samt Zwischenzeiten übernommen')
  const stand = JSON.parse(ls.get('spielwerk-save:rallye'))
  assert.equal(stand.rekorde['pruefung:' + kurz(record)], 101.5)
  assert.ok(stand.migriert[record])
  assert.ok(ls.has(record), 'alter Schlüssel bleibt stehen')
  assert.deepEqual(b.melde(110, [40, 80]), { neu: false, alt: 101.5, best: 101.5 })
  const probe = rallyBestzeit(rekordeFuer({ shell: { probe: true, speicher: rekordeFuer({}, 'rallye').speicher } }), record)
  assert.equal(probe.melde(90, [30, 60]).neu, true)
  assert.deepEqual(b.best(), { time: 101.5, splits: [33.1, 68.2] }, 'Probespiel speichert nichts')
  assert.deepEqual(b.melde(99.25, [32, 66]), { neu: true, alt: 101.5, best: 99.25 })
  assert.deepEqual(rallyBestzeit(rekordeFuer({}, 'rallye'), record).best(), { time: 99.25, splits: [32, 66] })
  // kaputter alter Eintrag: nichts übernommen, keine Ausnahme
  const kaputt = 'pass17:v3:rallye:kaputt'
  ls.set(kaputt, '{nicht json')
  assert.equal(rallyBestzeit(rekordeFuer({}, 'rallye'), kaputt).best(), null)
  delete globalThis.localStorage
  console.log('Rallye-Bestzeit: alter Schlüssel mit Zwischenzeiten übernommen, Probespiel speichert nichts')
}
