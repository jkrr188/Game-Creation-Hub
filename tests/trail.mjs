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

// Bestzeit im Kit-Spielstand (spielwerk-save:<slug>, rekorde.zeit:<kurz>): Jonis alte Zeit unter 'trail:<slug>[seed, route]'
// wird übernommen (der alte Schlüssel bleibt), ein Probespiel speichert nichts, „Neuer Rekord“ erst beim Unterbieten.
{
  const { runTrail } = await import('../src/kit/trail.js')
  const { rekordeFuer, kurz } = await import('../src/kit/rekorde.js')
  const ls = new Map()
  globalThis.localStorage = {
    getItem: (k) => (ls.has(k) ? ls.get(k) : null),
    setItem: (k, v) => ls.set(k, String(v)),
    removeItem: (k) => ls.delete(k),
  }
  const spec = { ...downhill, slug: 'downhill' },
    id = JSON.stringify([spec.world.seed, spec.route]),
    alt = 'trail:downhill' + id
  ls.set(alt, '30.5')
  const fahre = (hud) => {
    const over = []
    const t = runTrail({ scene: null, camera: null, renderer: null, spec, hud: { toast() {}, update() {}, gameOver: (...a) => over.push(a), ...hud }, audio: { engine() {}, play() {} } })
    for (let n = 0; !t.g.over && n < 60 * 600; n++) {
      t.setInput({ throttle: 1, steer: Math.max(-1, Math.min(1, -t.state().ride.lane * 0.32)) })
      t.step(1 / 60)
    }
    assert.ok(t.g.over)
    return t
  }
  const t1 = fahre({})
  assert.deepEqual(t1.bestwerte(), [{ name: 'Bestzeit', wert: '30.50 s' }], 'alte Bestzeit erscheint im Startschirm')
  assert.equal(t1.g.ergebnis.werte[1].wert, '30.50 s', 'langsamere Fahrt: Bestzeit bleibt die alte')
  assert.equal(t1.g.ergebnis.rekord, false)
  const stand = JSON.parse(ls.get('spielwerk-save:downhill'))
  assert.equal(stand.rekorde['zeit:' + kurz(id)], 30.5)
  assert.equal(stand.migriert[alt], true)
  assert.equal(ls.get(alt), '30.5', 'alter Schlüssel bleibt stehen')
  // Schneller als gespeichert → neuer Rekord; im Probespiel (hud.shell.probe) wird nichts gespeichert
  const rek = rekordeFuer(null, 'downhill')
  rek.speicher.set(['rekorde', 'zeit:' + kurz(id)], 500)
  const t2 = fahre({ shell: { probe: true } })
  assert.equal(t2.g.ergebnis.rekord, true)
  assert.equal(rek.bestwert('zeit:' + kurz(id)), 500, 'Probespiel speichert keine Bestzeit')
  const t3 = fahre({})
  assert.equal(t3.g.ergebnis.rekord, true)
  assert.ok(rek.bestwert('zeit:' + kurz(id)) < 500)
  const t4 = fahre({})
  assert.equal(t4.g.ergebnis.rekord, false, 'gleiche Zeit ist kein Rekord')
  // Hüpfspiel-Muster (src/kit/huepf/index.js): spielwerk-rekord:<slug>:<name> → rekorde.<name>, JSON-Zahl
  ls.set('spielwerk-rekord:sprung:zeit', '41.25')
  const hp = rekordeFuer(null, 'sprung')
  hp.uebernehmeAlt([{ schluessel: 'spielwerk-rekord:sprung:zeit', nach: ['rekorde', 'zeit'], lese: (t) => JSON.parse(t) }])
  assert.equal(hp.bestwert('zeit'), 41.25)
  assert.deepEqual(hp.rekord('zeit', 50, { besser: 'kleiner' }), { neu: false, alt: 41.25, best: 41.25 })
  assert.deepEqual(hp.rekord('zeit', 40, { besser: 'kleiner' }), { neu: true, alt: 41.25, best: 40 })
  ls.set('spielwerk-rekord:sprung:zeit', '1') // später geändert: wird nicht noch einmal übernommen
  hp.uebernehmeAlt([{ schluessel: 'spielwerk-rekord:sprung:zeit', nach: ['rekorde', 'zeit'], lese: (t) => JSON.parse(t) }])
  assert.equal(hp.bestwert('zeit'), 40)
  delete globalThis.localStorage
  console.log('Bestzeiten: alte Schlüssel übernommen, Probespiel speichert nichts, Rekord erst beim Unterbieten')
}

// Kampagne Falllinie (games/downhill/kampagne.js) über src/kit/lauf-kampagne.js, wie der Hub sie bindet: Jonis alte
// Bestzeit (Schlüssel 'trail:<slug>[seed, route]') zählt für Strecke 1 als geschafft und erscheint im Menü; eine Fahrt
// ins Ziel wird gewertet (Sterne, Zeitziel, Fortschritt); Strecke 2 hat eine eigene Bestzeit.
{
  const { runTrail } = await import('../src/kit/trail.js')
  const { bindeLauf, STUFEN } = await import('../src/kit/lauf-kampagne.js')
  const { missionSpec } = await import('../src/kit/mission.js')
  const { createSpeicher, createFortschritt } = await import('../src/kit/speicher.js')
  const ls = new Map()
  globalThis.localStorage = {
    getItem: (k) => (ls.has(k) ? ls.get(k) : null),
    setItem: (k, v) => ls.set(k, String(v)),
    removeItem: (k) => ls.delete(k),
  }
  const K = downhill.kampagne
  assert.equal(K.missionen.length, 3, 'drei Strecken')
  assert.deepEqual([...new Set(K.missionen.flatMap((m) => m.ziele.map((z) => z.typ)))].sort(), ['erreichen', 'zeit'])
  const basis = { ...downhill, slug: 'downhill' }
  ls.set('trail:downhill' + JSON.stringify([basis.world.seed, basis.route]), '61.25')
  const speicher = createSpeicher('downhill'),
    fortschritt = createFortschritt(speicher, K)
  const shell = { kampagne: K, fortschritt, speicher, probe: false, musik: null }
  assert.equal(fortschritt.offen('kehren'), false, 'Strecke 2 ist zu Beginn gesperrt')
  const fahre = (mission, stufe = 'normal', { ziel = true } = {}) => {
    const spec = missionSpec(basis, { mission, stufe }),
      over = [],
      toasts = []
    const hud = { shell, toast: (t) => toasts.push(t), update() {}, gameOver: (...a) => over.push(a) }
    const t = runTrail({ scene: null, camera: null, renderer: null, spec, hud, audio: { engine() {}, play() {} } })
    const lauf = bindeLauf({ api: t, kampagne: K, wahl: spec.einsatz, art: 'trail', fortschritt, shell, hud })
    for (let n = 0; ziel && !t.g.over && n < 60 * 600; n++) {
      t.setInput({ throttle: 1, steer: Math.max(-1, Math.min(1, -t.state().ride.lane * 0.32)) })
      t.step(1 / 60)
    }
    return { t, lauf, over, toasts, spec }
  }
  // Nur bauen (Startschirm): alte Zeit → Strecke 1 geschafft mit dieser Bestzeit, Strecke 2 offen
  const a = fahre('falllinie', 'normal', { ziel: false })
  assert.equal(a.lauf.def.ziele[1].text, 'Unter 1:08 ins Ziel', 'Sollzeit der Stufe im Zieltext')
  assert.deepEqual(fortschritt.mission('falllinie'), { geschafft: true, sterne: 1, bestZeit: 61.25, bestPunkte: 0 }, 'alte Bestzeit im Menü')
  assert.equal(fortschritt.offen('kehren'), true)
  // Pause-Schirm: Ziele der Mission über g.einsatz
  assert.deepEqual(a.t.g.einsatz.mission.ziele().map((z) => z.status), ['aktiv', 'aktiv'])
  a.lauf.dispose()
  // Fahrt auf Strecke 1: Bot-Fahrer ~60 s, Zeitziel 68 s geschafft
  const b = fahre('falllinie')
  assert.ok(b.t.g.over && b.over.length === 1)
  const e = b.lauf.ende(b.over[0][2].ergebnis)
  assert.equal(e.geschafft, true)
  assert.equal(e.mission, 'falllinie')
  assert.deepEqual(e.zeilen.map((z) => z.label), ['Im Ziel', 'Zeit', 'Tore und Airtime', 'Zeitziel'])
  assert.equal(e.zeilen[3].wert, 'geschafft')
  assert.ok(e.sterne >= 2, 'Sterne für eine saubere Fahrt: ' + e.sterne)
  assert.equal(b.lauf.ende(null), e, 'wertet nur einmal')
  assert.ok(fortschritt.mission('falllinie').bestZeit < 61.25, 'schnellere Zeit ersetzt die alte')
  assert.ok(fortschritt.mission('falllinie').sterne >= 2)
  // Schwer: Sollzeit 68 × 0,88 = 60 s; dieselbe Fahrt (~60 s) liegt knapp darüber oder darunter – Text und Faktor stimmen
  const c = fahre('kehren', 'schwer')
  assert.equal(c.lauf.def.ziele[1].sek, Math.round(72 * STUFEN.schwer.zeit))
  const ec = c.lauf.ende(c.over[0][2].ergebnis)
  assert.equal(ec.stufe, 'schwer')
  assert.equal(ec.zeilen.at(-1).label, 'Stufe', 'Stufen-Faktor als eigene Zeile')
  assert.notEqual(c.t.bestzeit(), b.t.bestzeit(), 'jede Strecke hat ihre eigene Bestzeit')
  // Probespiel: gewertet, aber nichts gespeichert
  const vorher = JSON.stringify(fortschritt.mission('kuppen'))
  shell.probe = true
  const d = fahre('kuppen')
  const ed = d.lauf.ende(d.over[0][2].ergebnis)
  assert.equal(ed.geschafft, true)
  assert.equal(JSON.stringify(fortschritt.mission('kuppen')), vorher, 'Probespiel speichert keinen Fortschritt')
  shell.probe = false
  // Abgebrochen (Ende ohne Ziel): gescheitert, 0 Sterne, kein Fortschritt
  const f = fahre('kuppen', 'normal', { ziel: false })
  for (let n = 0; n < 120; n++) f.t.step(1 / 60)
  const ef = f.lauf.ende({ geschafft: false, grund: 'ende', werte: [] })
  assert.equal(ef.geschafft, false)
  assert.equal(ef.sterne, 0)
  assert.equal(fortschritt.mission('kuppen').geschafft, false)
  delete globalThis.localStorage
  console.log('Kampagne Falllinie: alte Bestzeit im Menü, Wertung', e.punkte, 'Punkte /', e.sterne, 'Sterne, Stufe, Probespiel, Abbruch')
}

// R (zurücksetzen) gilt genau einen Physikschritt: weder verloren (Bild ohne Schritt, 144 Hz) noch doppelt (mehrere Schritte je Bild)
{
  const { runTrail } = await import('../src/kit/trail.js')
  const hud = { toast() {}, gameOver() {}, update() {} }
  const t = runTrail({ scene: null, camera: null, renderer: null, spec: downhill, hud, audio: { engine() {}, play() {} } })
  const fahr = (n) => { for (let i = 0; i < n; i++) t.step(1 / 60) }
  t.setInput({ throttle: 1 }); fahr(60)
  const zeit = () => t.state().ride.time
  const a = zeit()
  t.setInput({ throttle: 1, flip: true }) // Bild mit R, aber ohne Physikschritt
  t.setInput({ throttle: 1 }); fahr(1)
  const einmal = zeit() - a
  t.setInput({ throttle: 1, flip: true }); const b = zeit(); fahr(3)
  const drei = zeit() - b
  assert.ok(Math.abs(einmal - 2 - 1 / 60) < 1e-6, `R ohne Schritt im selben Bild geht nicht verloren (${einmal})`)
  assert.ok(Math.abs(drei - 2 - 3 / 60) < 1e-6, `R bei drei Schritten je Bild zählt einmal (${drei})`)
  console.log('Trail: R wirkt genau einmal')
}
