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

// Kampagne Pass 17 (games/rallye/kampagne.js) über src/kit/lauf-kampagne.js: drei Prüfungen = route.variant 0–2.
// Die alte Bestzeit einer Prüfung (Schlüssel wie in src/kit/rally/index.js) zählt als geschafft und steht im Menü;
// eine Fahrt wird aus Uhr (Fahrzeit + Strafe) und Kontakten gewertet. Die Laufzeit ist hier ein Ersatz ohne three.
{
  const { rallyBestzeit } = await import('../src/kit/rally/ende.js')
  const { rekordeFuer } = await import('../src/kit/rekorde.js')
  const { bindeLauf } = await import('../src/kit/lauf-kampagne.js')
  const { missionSpec } = await import('../src/kit/mission.js')
  const { createSpeicher, createFortschritt } = await import('../src/kit/speicher.js')
  const ls = new Map()
  globalThis.localStorage = {
    getItem: (k) => (ls.has(k) ? ls.get(k) : null),
    setItem: (k, v) => ls.set(k, String(v)),
    removeItem: (k) => ls.delete(k),
  }
  const K = spec.kampagne
  assert.deepEqual(K.missionen.map((m) => m.patch.route.variant), [0, 1, 2], 'drei Prüfungen = route.variant 0–2')
  assert.ok(!spec.tune.some((t) => t.key === 'route.variant'), 'kein Prüfungs-Regler mehr (die Kampagne wählt)')
  const basis = { ...spec, slug: 'rallye' }
  const schluessel = (s) => { const r = s.route; return 'pass17:v3:rallye:' + JSON.stringify([s.world.seed, r.variant, r.length, r.width, r.grip, r.max, r.assist, r.steer ?? 1]) }
  ls.set(schluessel(missionSpec(basis, { mission: 'kozji' })), JSON.stringify({ time: 128.4, splits: [40, 85] }))
  ls.set(schluessel(missionSpec(basis, { mission: 'kehrenwand' })), JSON.stringify({ time: 117.9, splits: [38, 80] }))
  const speicher = createSpeicher('rallye'),
    fortschritt = createFortschritt(speicher, K)
  const shell = { kampagne: K, fortschritt, speicher, probe: false, musik: null }
  // Ersatz-Laufzeit: Uhr, Strafe und Kontakte wie runRally.state().rally, Bestzeit über rallyBestzeit wie im Spiel
  const baue = (mission, stufe = 'normal') => {
    const s = missionSpec(basis, { mission, stufe }),
      p = { time: 0, penalty: 0, hits: 0, damage: 0 }
    const hud = { shell, toast() {} }
    const bz = rallyBestzeit(rekordeFuer(hud, 'rallye'), schluessel(s))
    const api = { g: { over: false }, state: () => ({ rally: { ...p } }), step(dt) { if (!this.g.over) p.time += dt }, bestzeit: () => bz.best()?.time ?? null }
    return { api, p, lauf: bindeLauf({ api, kampagne: K, wahl: s.einsatz, art: 'rally', fortschritt, shell, hud }) }
  }
  baue('kozji').lauf.dispose()
  assert.equal(fortschritt.mission('kozji').bestZeit, 128.4, 'alte Bestzeit Prüfung 1 im Menü')
  assert.equal(fortschritt.offen('kehrenwand'), true)
  baue('kehrenwand').lauf.dispose()
  assert.equal(fortschritt.mission('kehrenwand').bestZeit, 117.9, 'alte Bestzeit Prüfung 2 im Menü')
  assert.equal(fortschritt.mission('bijeli').geschafft, false)
  // Fahrt: 100 s Fahrzeit + 6 s Strafe, 2 Kontakte → Uhr 106 s, unter dem Zeitziel 130 s
  const f = baue('kozji')
  for (let i = 0; i < 6000; i++) f.api.step(1 / 60)
  f.p.penalty = 6
  f.p.hits = 2
  f.api.g.over = true
  const e = f.lauf.ende({ geschafft: true, grund: 'ziel', werte: [] })
  assert.equal(e.geschafft, true)
  assert.ok(Math.abs(e.zeit - 106) < 0.01, 'Uhr = Fahrzeit + Strafe: ' + e.zeit)
  assert.deepEqual(e.zeilen.map((z) => [z.label, z.wert]), [['Im Ziel', ''], ['Zeit', '1:46.00 (+6 s)'], ['Kontakte', '2'], ['Zeitziel', 'geschafft']])
  assert.equal(e.sterne, 3)
  assert.ok(Math.abs(fortschritt.mission('kozji').bestZeit - 106) < 0.01, 'neue Bestzeit im Menü')
  // Zu langsam auf Profi: Sollzeit 125 × 0,88 = 110 s, Zeitziel verpasst (Meldung schon während der Fahrt)
  const toasts = []
  const h = (() => {
    const s = missionSpec(basis, { mission: 'kehrenwand', stufe: 'schwer' }),
      p = { time: 0, penalty: 0, hits: 0, damage: 0 }
    const hud = { shell, toast: (t) => toasts.push(t) }
    const api = { g: { over: false }, state: () => ({ rally: { ...p } }), step() { p.time += 1 / 60 }, bestzeit: () => null }
    return { api, lauf: bindeLauf({ api, kampagne: K, wahl: s.einsatz, art: 'rally', fortschritt, shell, hud }) }
  })()
  assert.equal(h.lauf.def.ziele[1].text, 'Unter 1:50 ins Ziel')
  for (let i = 0; i < 60 * 112; i++) h.api.step(1 / 60)
  assert.deepEqual(toasts, ['Verpasst: Unter 1:50 ins Ziel'])
  const eh = h.lauf.ende({ geschafft: true, grund: 'ziel', werte: [] })
  assert.equal(eh.zeilen.find((z) => z.label === 'Zeitziel').wert, 'verpasst')
  assert.equal(eh.stufe, 'schwer')
  assert.ok(eh.sterne >= 1 && eh.sterne <= 2)
  delete globalThis.localStorage
  console.log('Kampagne Pass 17: alte Bestzeiten je Prüfung im Menü, Uhr mit Strafe, Zeitziel je Stufe')
}
