// Probespiel-Bot ohne Browser: src/kit/probebot.js und src/kit/foot/bot.js gegen eine Attrappe der Shooter-API.
import { spieleDurch, createAutopilot } from '../src/kit/probebot.js'
import { footFahrer } from '../src/kit/foot/bot.js'
import { fahrerFuer } from '../src/kit/fahrer.js'
import { trailFahrer } from '../src/kit/fahrer/trail.js'
import { rallyFahrer } from '../src/kit/fahrer/rally.js'
import { motoFahrer } from '../src/kit/fahrer/moto.js'
import { huepfFahrer } from '../src/kit/fahrer/huepf.js'
import { course, drive } from '../src/kit/trail-math.js'
import { buildStage } from '../src/kit/rally/stage.js'
import { spawn, recover, stepCar } from '../src/kit/rally/dynamics.js'

const t0 = performance.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const DT = 1 / 60

// --- Attrappe: ebene Welt, Spieler läuft nach moveX/moveY relativ zum Blick, Schüsse treffen nahe der Brust -------
// o: { gegner: [[x, z]], ziele: [{ typ, pos, r, sek }], kampagne, wand(x, z) → gesperrt, route(von, zu), beschuss,
//      unverwundbar, waffen, fehlerAb, wirftAb, teleportTot }
function attrappe(o = {}) {
  const waffen = o.waffen || [{ id: 'gewehr', type: 'hitscan', modes: ['auto'], mag: 30, reserve: 150 }, { id: 'pistole', type: 'hitscan', modes: ['semi'], mag: 12, reserve: 48 }]
  const pl = {
    alive: true, hp: 100, maxHp: 100, pos: { x: 0, y: 0, z: 0 }, yaw: 0, pitch: 0, crouched: false, cur: 0, modes: {},
    weapons: waffen.map(w => w.id), ammo: Object.fromEntries(waffen.map(w => [w.id, { mag: w.vollMag ?? w.mag, reserve: w.reserve }])),
  }
  const gegner = (o.gegner || []).map(([x, z]) => ({ alive: true, hp: o.hp || 60, pos: { x, y: 0, z } }))
  const ziele = (o.ziele || []).map(z => ({ ...z }))
  const log = { aim: [], inp: [], use: 0, schuesse: 0, routen: 0, schaden: 0, teleport: 0, geduckt: 0, sprint: 0, maxX: 0, strahlen: 0, useRoh: 0, ersterSchussZ: null }
  let inp = {}, schritte = 0, feuerCd = 0, ladeT = 0, abzug = false, fortschritt = 0
  const fehler = []
  const g = {
    over: false, ergebnis: null, ziel: null, time: 0,
    enemies: () => gegner.filter(e => e.alive),
    teleport: ({ x, z }) => { log.teleport++; if (!o.teleportTot) { pl.pos.x = x; pl.pos.z = z } },
    damage: () => { log.schaden++ },
  }
  const ende = geschafft => { g.over = true; if (o.kampagne) g.ergebnis = { geschafft, grund: geschafft ? '' : 'Frist abgelaufen' } }
  const setzeZiel = () => { const z = ziele[0]; g.ziel = z ? { typ: z.typ, pos: z.pos, r: z.r } : null; fortschritt = 0 }
  setzeZiel()

  function step(dt) {
    if (o.wirftAb != null && schritte >= o.wirftAb) throw new Error('Absturz im Schritt')
    schritte++; g.time += dt
    if (o.fehlerAb != null && schritte >= o.fehlerAb && !fehler.length) fehler.push({ hook: 'tick', msg: 'kaputt', zeit: g.time })
    if (!pl.alive || g.over) return
    log.inp.push(JSON.stringify(inp))
    if (inp.use) log.useRoh++
    // Bewegung
    pl.crouched = !!inp.crouch
    if (pl.crouched) log.geduckt++
    const mx = inp.moveX || 0, my = inp.moveY || 0, v = (inp.sprint && my > 0.3 ? 6 : 4) * dt
    if (inp.sprint && my > 0.3) log.sprint++
    const s = Math.sin(pl.yaw), c = Math.cos(pl.yaw)
    const nx = pl.pos.x + (-s * my + c * mx) * v, nz = pl.pos.z + (-c * my - s * mx) * v
    if (!o.wand?.(nx, nz)) { pl.pos.x = nx; pl.pos.z = nz }
    log.maxX = Math.max(log.maxX, pl.pos.x)
    // Waffe
    if (typeof inp.weapon === 'number' && inp.weapon !== pl.cur) { pl.cur = inp.weapon; ladeT = 0 }
    const w = waffen[pl.cur], a = pl.ammo[w.id]
    feuerCd -= dt
    if (ladeT > 0) { ladeT -= dt; if (ladeT <= 0) { const n = Math.min(w.mag - a.mag, a.reserve); a.mag += n; a.reserve -= n } }
    else if (inp.reload && a.mag < w.mag && a.reserve > 0) ladeT = 0.5
    const darf = w.modes[0] === 'auto' ? inp.fire : inp.fire && !abzug
    if (darf && ladeT <= 0 && feuerCd <= 0 && a.mag > 0 && w.type !== 'grenade') {
      a.mag--; feuerCd = 0.09; log.schuesse++; log.ersterSchussZ ??= pl.pos.z
      const ey = pl.pos.y + (pl.crouched ? 1.02 : 1.62), cp = Math.cos(pl.pitch)
      const dx = -Math.sin(pl.yaw) * cp, dy = Math.sin(pl.pitch), dz = -Math.cos(pl.yaw) * cp
      for (const e of gegner) {
        if (!e.alive) continue
        const rx = e.pos.x - pl.pos.x, ry = e.pos.y + 1.15 - ey, rz = e.pos.z - pl.pos.z, t = rx * dx + ry * dy + rz * dz
        if (t > 0 && Math.hypot(rx - dx * t, ry - dy * t, rz - dz * t) < 0.45) {
          if (!o.unverwundbar) { e.hp -= 25; if (e.hp <= 0) e.alive = false }
          break
        }
      }
    }
    abzug = !!inp.fire
    // Gegner schießen zurück
    if (o.beschuss && gegner.some(e => e.alive)) { pl.hp -= o.beschuss * dt; if (pl.hp <= 0) { pl.hp = 0; pl.alive = false; g.over = true } }
    // Ziele
    const z = ziele[0]
    if (z) {
      const zx = Array.isArray(z.pos) ? z.pos[0] : z.pos?.x, zz = Array.isArray(z.pos) ? z.pos[2] : z.pos?.z
      const d = z.pos ? Math.hypot(zx - pl.pos.x, zz - pl.pos.z) : 0
      let fertig = false
      if (z.typ === 'erreichen' || z.typ === 'begleiten') fertig = d <= z.r
      else if (z.typ === 'benutzen') { if (inp.use && d <= z.r) { fortschritt += dt; log.use++ } else fortschritt = 0; fertig = fortschritt >= z.sek }
      else if (z.typ === 'halten') { if (d <= z.r) fortschritt += dt; fertig = fortschritt >= z.sek }
      else if (z.typ === 'ausschalten') fertig = !gegner.some(e => e.alive)
      if (fertig) { ziele.shift(); setzeZiel(); if (!ziele.length) ende(true) }
    } else if (!o.ziele && gegner.length && !gegner.some(e => e.alive)) ende(true)
  }

  const api = {
    g, player: () => pl, step, setInput: i => { inp = i || {} },
    weapon: () => { const w = waffen[pl.cur]; return { ...w, ammo: { ...pl.ammo[w.id] } } },
    aimAt(x, y, z) {
      const ey = pl.pos.y + (pl.crouched ? 1.02 : 1.62), dx = x - pl.pos.x, dy = y - ey, dz = z - pl.pos.z
      pl.yaw = Math.atan2(-dx, -dz); pl.pitch = Math.atan2(dy, Math.hypot(dx, dz))
      log.aim.push(`${x.toFixed(4)},${y.toFixed(4)},${z.toFixed(4)}`)
    },
    errors: () => fehler,
    foot: { nav: () => (o.route ? { route: (von, zu) => { log.routen++; return o.route(von, zu) } } : null) },
  }
  // Sichtstrahl wie Rapier: o.verdeckt(pl) → true heißt, eine Wand steht 2 m vor dem Spieler
  if (o.verdeckt) {
    api.foot.R = { Ray: class { constructor(origin, dir) { this.origin = origin; this.dir = dir } }, QueryFilterFlags: { EXCLUDE_SENSORS: 8 } }
    api.foot.world = { castRay: (ray, d) => { log.strahlen++; return o.verdeckt(pl) ? { timeOfImpact: 2 } : { timeOfImpact: d - 0.35 } } }
  }
  return { api, g, pl, gegner, log, ende, schritte: () => schritte }
}

const lauf = async (o, { seed = 1, gott = false, maxSchritte = 6000, pause = 240 } = {}) => {
  const a = attrappe(o), fahrer = footFahrer(a.api, { seed, gott })
  const b = await spieleDurch({ api: a.api, fahrer, maxSchritte, pause })
  return { ...a, fahrer, b }
}
const zahl = x => typeof x === 'number' && Number.isFinite(x) && x >= 0

// --- Sieg ohne Kampagne (Straßenrausch): Gegner suchen und ausschalten ---------------------------------------------
{
  const { b, log, gegner, pl } = await lauf({ gegner: [[0, -30], [14, -60], [-10, -85]], hp: 300 })
  check(b.grund === 'sieg' && b.ok === true, `Sieg: drei Gegner ausgeschaltet, grund 'sieg', ok (${b.schritte} Schritte)`)
  check(gegner.every(e => !e.alive) && log.schuesse > 0 && log.schaden === 0, 'Sieg: mit der Waffe, nie über g.damage')
  check(zahl(b.schrittMs.avg) && zahl(b.schrittMs.p95) && zahl(b.schrittMs.max) && b.schrittMs.avg <= b.schrittMs.max && b.schrittMs.p95 <= b.schrittMs.max, 'Bericht: schrittMs mit avg, p95, max')
  check(b.simSek === b.schritte / 60 && b.versetzt === 0 && Array.isArray(b.fehler) && b.fehler.length === 0 && typeof b.stelle === 'string', 'Bericht: simSek, versetzt, fehler, stelle')
  check(log.geduckt > 0 && log.sprint > 0, 'Fahrer: duckt sich im Kampf auf Entfernung und sprintet auf freier Strecke')
  check(pl.ammo.gewehr.mag + pl.ammo.gewehr.reserve < 180 && log.inp.some(s => s.includes('"reload":true')), 'Fahrer: lädt nach')
}

// --- Kampagne: alle Zieltypen der Reihe nach, Weg über das Wegenetz ------------------------------------------------
{
  const o = {
    kampagne: true, gegner: [[60, -52]],
    ziele: [
      { typ: 'erreichen', pos: { x: 20, y: 0, z: 0 }, r: 3 },
      { typ: 'benutzen', pos: { x: 20, y: 0, z: -20 }, r: 2, sek: 2 },
      { typ: 'halten', pos: [40, 0, -20], r: 6, sek: 4 },
      { typ: 'begleiten', pos: { x: 40, y: 0, z: -50 }, r: 3 },
      { typ: 'ausschalten', pos: null, r: 0 },
    ],
    // Umweg über einen Knoten bei x = 10, z = 8, Punkte als Felder wie in navfoot
    route: (von, zu) => (von.x < 9 && zu.x === 20 && zu.z === 0 ? [[von[0], von[1], von[2]], [10, 0, 8], [zu[0], zu[1], zu[2]]] : null),
  }
  let ueberKnoten = false
  o.wand = (x, z) => { if (Math.hypot(x - 10, z - 8) < 1) ueberKnoten = true; return false }
  const { b, log, g } = await lauf(o)
  check(b.grund === 'sieg' && b.ok && g.ergebnis.geschafft === true, `Kampagne: erreichen, benutzen, halten, begleiten, ausschalten → 'sieg' (${b.schritte} Schritte)`)
  check(log.routen > 0 && ueberKnoten, 'Fahrer: fragt foot.nav().route und läuft über den Wegpunkt')
  check(log.use >= 120 && log.use < 200 && log.useRoh === log.use, `Fahrer: hält inp.use nur am Benutzen-Ziel (${log.use} Schritte)`)
  check(b.versetzt === 0 && log.teleport === 0, 'Kampagne: ohne Versetzen')
}

// --- Gescheiterter Einsatz: g.over, Spieler lebt, geschafft falsch -------------------------------------------------
{
  const a = attrappe({ kampagne: true, ziele: [{ typ: 'erreichen', pos: { x: 500, y: 0, z: 0 }, r: 3 }] })
  const fahrer = footFahrer(a.api)
  const step = a.api.step
  a.api.step = dt => { step(dt); if (a.schritte() === 120) a.ende(false) }
  const b = await spieleDurch({ api: a.api, fahrer, maxSchritte: 2000 })
  check(b.grund === 'gescheitert' && b.ok === false && b.schritte === 120 && a.pl.alive, "Gescheitert: g.over bei lebendem Spieler ist kein Sieg (grund 'gescheitert')")
  check(b.stelle.startsWith('Frist abgelaufen'), 'Gescheitert: der Bericht nennt den Grund der Mission')
}

// --- Tod, und derselbe Lauf mit gott -------------------------------------------------------------------------------
{
  const o = { gegner: [[0, -25]], unverwundbar: true, beschuss: 40 }
  const { b, pl } = await lauf(o, { maxSchritte: 900 })
  check(b.grund === 'tod' && !b.ok && !pl.alive && b.schritte < 200, `Tod: grund 'tod' nach ${b.schritte} Schritten`)
  const m = await lauf(o, { gott: true, maxSchritte: 900 })
  check(m.b.grund === 'zeit' && m.pl.alive && m.pl.hp > 99 && m.log.schaden === 0, 'gott: Leben wird je Schritt aufgefüllt, ohne g.damage')
}

// --- Zeitlimit ----------------------------------------------------------------------------------------------------
{
  const { b, schritte } = await lauf({ kampagne: true, ziele: [{ typ: 'erreichen', pos: { x: 900, y: 0, z: 0 }, r: 3 }] }, { maxSchritte: 300 })
  check(b.grund === 'zeit' && !b.ok && b.schritte === 300 && schritte() === 300 && b.simSek === 5, "Zeitlimit: grund 'zeit' nach genau maxSchritte")
}

// --- Fehlerabbruch: gemeldeter Hook-Fehler und Ausnahme im Schritt -------------------------------------------------
{
  const { b } = await lauf({ gegner: [[0, -300]], fehlerAb: 50 })
  check(b.grund === 'fehler' && !b.ok && b.schritte === 50 && b.fehler.length === 1 && b.fehler[0].msg === 'kaputt', "Fehler: api.errors() bricht ab, grund 'fehler'")
  const w = await lauf({ gegner: [[0, -300]], wirftAb: 20 })
  check(w.b.grund === 'fehler' && w.b.schritte === 21 && w.b.fehler[0].msg === 'Absturz im Schritt', 'Fehler: Ausnahme in step() wird gefangen und gemeldet')
}

// --- Hänger -------------------------------------------------------------------------------------------------------
{
  const ziele = [{ typ: 'erreichen', pos: { x: 30, y: 0, z: 0 }, r: 2 }]
  const fest = await lauf({ kampagne: true, ziele, wand: x => x > 5, teleportTot: true }, { maxSchritte: 9000 })
  check(fest.b.grund === 'haenger' && !fest.b.ok && fest.b.versetzt === 7 && fest.log.teleport === 7, `Hänger: mehr als 6 Versetzungen → grund 'haenger' (${fest.b.schritte} Schritte)`)
  check(fest.log.inp.some(s => s.includes('"jump":true')), 'Hänger: vor dem Versetzen Sprung mit Seitschritt')
  const mauer = await lauf({ kampagne: true, ziele, wand: x => x > 5 && x < 6 }, { maxSchritte: 9000 })
  check(mauer.b.grund === 'sieg' && mauer.b.versetzt === 1 && mauer.log.maxX > 28, 'Hänger: ein Versetzen über die Mauer, danach Sieg')
  const frei = footFahrer(attrappe().api)
  check(frei.befreie() === false && frei.versetzt === 0, 'befreie(): ohne Wegpunkt kein Versetzen')
}

// --- Waffenwechsel ------------------------------------------------------------------------------------------------
{
  const waffen = [
    { id: 'gewehr', type: 'hitscan', modes: ['auto'], mag: 30, vollMag: 0, reserve: 0 },
    { id: 'granate', type: 'grenade', modes: ['wurf'], mag: 1, reserve: 3 },
    { id: 'pistole', type: 'hitscan', modes: ['semi'], mag: 12, reserve: 48 },
  ]
  const { b, pl, log } = await lauf({ gegner: [[0, -20], [4, -30]], waffen })
  check(b.grund === 'sieg' && pl.cur === 2 && pl.ammo.granate.reserve === 3, 'Waffen: leeres Gewehr → Pistole, die Granate bleibt liegen')
  check(log.schuesse >= 6 && log.schuesse <= 30, `Waffen: Einzelfeuer löst je Abzug einen Schuss (${log.schuesse})`)
}

// --- Sicht: hinter einer Wand wird nicht geschossen, sondern hingelaufen ------------------------------------------
{
  const { b, log } = await lauf({ gegner: [[0, -40]], verdeckt: pl => pl.pos.z > -15 })
  check(b.grund === 'sieg' && log.strahlen > 0 && log.ersterSchussZ <= -15, `Sicht: erster Schuss erst mit freier Sicht (z ${log.ersterSchussZ?.toFixed(1)})`)
}

// --- Gleiches Seed, gleiche Eingabefolge --------------------------------------------------------------------------
{
  const o = { gegner: [[0, -30], [14, -60], [-10, -85]] }
  const a = await lauf(o, { seed: 3 }), b = await lauf(o, { seed: 3 }), c = await lauf(o, { seed: 4 })
  check(a.log.inp.length > 100 && a.log.inp.join('|') === b.log.inp.join('|') && a.log.aim.join('|') === b.log.aim.join('|') && a.b.schritte === b.b.schritte, 'Seed: gleiches Seed liefert dieselbe Eingabe- und Zielfolge')
  check(a.log.aim.join('|') !== c.log.aim.join('|'), 'Seed: anderes Seed streut anders')
}

// --- Seite kommt dran: alle `pause` Schritte ein Makrotask --------------------------------------------------------
{
  const a = attrappe({ kampagne: true, ziele: [{ typ: 'erreichen', pos: { x: 900, y: 0, z: 0 }, r: 3 }] })
  let lief = -1
  setTimeout(() => { lief = a.schritte() }, 0)
  const b = await spieleDurch({ api: a.api, fahrer: footFahrer(a.api), maxSchritte: 200, pause: 50 })
  check(b.grund === 'zeit' && lief === 50, `Pause: ein Zeitgeber der Seite läuft nach 50 Schritten (${lief})`)
  let roh = null
  const zuletzt = a.api.setInput; a.api.setInput = i => { roh = i; zuletzt(i) }
  await spieleDurch({ api: a.api, fahrer: footFahrer(a.api), maxSchritte: 5 })
  check(roh && Object.keys(roh).length === 0, 'Ende: die Eingabe wird geleert')
}

// --- Autopilot für den Echtzeit-Lauf ------------------------------------------------------------------------------
{
  let rufe = 0, ende = null, t = 1000
  const fahrer = { eingabe: () => ({ nr: ++rufe }), fertig: () => ende, befreie: () => false, versetzt: 0 }
  const auto = createAutopilot(fahrer, { uhr: () => t })
  const erste = auto()
  t += 1000 / 60; auto()
  check(erste.nr === 1 && rufe === 2, 'Autopilot: bei 60 Bildern ein Schritt je Bild')
  t += 1000 / 30; auto()
  check(rufe === 4, 'Autopilot: bei 30 Bildern zwei Schritte je Bild')
  t += 5000; auto()
  check(rufe === 8, 'Autopilot: nach einem Hänger höchstens vier Schritte')
  ende = 'sieg'
  check(Object.keys(auto()).length === 0 && rufe === 8, 'Autopilot: nach dem Ende leere Eingabe')
  const a = attrappe({ gegner: [[0, -30]] }), echt = createAutopilot(footFahrer(a.api))
  check('moveY' in echt() && 'fire' in echt(), 'Autopilot: liefert die Eingabe des Fahrers')
}


// --- Fahrer der anderen Laufzeiten gegen Attrappen ----------------------------------------------------------------
{
  const arten = ['foot', 'trail', 'rally', 'moto', 'huepf', 'car']
  const da = await Promise.all(arten.map(a => fahrerFuer(a)))
  check(da.slice(0, 5).every(f => typeof f === 'function') && da[5] === null, `Register: Fahrer für ${arten.filter((a, i) => da[i]).join(', ')}, keiner für car`)
}

// Downhill: echte Fahrphysik (trail-math drive), erst eine Gerade, dann der kurvige Kurs eines Seeds
function trailAttrappe(route, kurs) {
  const p = { s: 0, y: kurs.y(0), v: 0, vy: 0, side: 0, lane: 0, time: 0, gate: 100, points: 0, flight: 0 }
  const g = { over: false, ergebnis: null }, log = { tore: 0, verpasst: 0, fire: 0, maxSpur: 0 }
  let inp = {}
  const api = {
    g, strecke: { route, kurs },
    state: () => ({ ride: { ...p } }),
    setInput: i => { inp = { ...i } },
    step(dt) {
      if (g.over) return
      if (inp.fire || inp.brake) log.fire++
      const m = drive(p, inp, route, kurs, dt)
      if (m.startsWith('Tor ·')) log.tore++
      if (m.startsWith('Tor verpasst')) log.verpasst++
      log.maxSpur = Math.max(log.maxSpur, Math.abs(p.lane))
      if (p.s >= route.length) { g.over = true; g.ergebnis = { geschafft: true, grund: 'ziel', werte: [] } }
    },
  }
  return { api, p, log }
}
{
  const route = { bike: true, length: 400, max: 23, width: 2.7, grip: 5, variant: 0 }
  const gerade = { x: () => 0, y: s => -s * 0.145, slope: () => -0.145, heading: () => 0 }
  const a = trailAttrappe(route, gerade)
  const b = await spieleDurch({ api: a.api, fahrer: trailFahrer(a.api, { gott: true }), maxSchritte: 3600 })
  check(b.grund === 'sieg' && b.versetzt === 0 && a.log.fire === 0, `Downhill-Fahrer: Gerade bis ins Ziel (${b.grund}, ${b.simSek.toFixed(1)} s, nie Sprungtaste)`)
  check(a.log.tore === 3 && a.log.verpasst === 0, `Downhill-Fahrer: fährt durch alle Tore (${a.log.tore} von 3)`)
  const route2 = { ...route, length: 900 }, c = trailAttrappe(route2, course({ world: { seed: 3 }, route: route2 }))
  const b2 = await spieleDurch({ api: c.api, fahrer: trailFahrer(c.api), maxSchritte: 7200 })
  check(b2.grund === 'sieg' && c.log.tore >= 7 && c.log.maxSpur < route.width + 1.4, `Downhill-Fahrer: kurviger Kurs (${b2.grund}, Tore ${c.log.tore}/8, größte Spur ${c.log.maxSpur.toFixed(1)} m)`)
}

// Rallye: echte Prüfung (stage.js) und echte Fahrdynamik (dynamics.js), Kurven inklusive
function rallyAttrappe(route, { stehtFest = false } = {}) {
  const stage = buildStage(route, 1), p = spawn(stage)
  const g = { over: false, ergebnis: null }, log = { flip: 0, hand: 0 }
  let inp = {}
  const api = {
    g, strecke: { stage, route },
    state: () => ({ rally: { ...p, splits: [...p.splits] } }),
    setInput(i) { inp = { ...i }; if (i.flip) { log.flip++; recover(p, stage) } },
    step(dt) {
      if (g.over) return
      if (inp.fire || inp.brake) log.hand++
      if (stehtFest) { p.started ||= inp.throttle > 0; return }
      stepCar(p, inp, route, stage, dt)
      if (p.s >= stage.length) { g.over = true; g.ergebnis = { geschafft: true, grund: 'ziel', werte: [] } }
    },
  }
  return { api, p, log, stage }
}
{
  const route = { bike: false, length: 900, max: 47, width: 5, grip: 5, variant: 0, assist: 0.55, steer: 1 }
  const a = rallyAttrappe(route)
  const b = await spieleDurch({ api: a.api, fahrer: rallyFahrer(a.api, { gott: true }), maxSchritte: 7200 })
  check(b.grund === 'sieg' && b.versetzt === 0 && a.log.hand === 0, `Rallye-Fahrer: ${a.stage.length} m mit ${a.stage.notes.length} Kurven bis ins Ziel (${b.grund}, ${b.simSek.toFixed(1)} s)`)
  check(a.p.hits === 0, `Rallye-Fahrer: ohne Kontakt mit der Böschung (${a.p.hits})`)
  const c = rallyAttrappe(route, { stehtFest: true })
  const b2 = await spieleDurch({ api: c.api, fahrer: rallyFahrer(c.api), maxSchritte: 60 * 9 })
  check(b2.grund === 'zeit' && b2.versetzt === 2 && c.log.flip === 2, `Rallye-Fahrer: steht fest → alle 4 s zurück auf die Strecke (versetzt ${b2.versetzt})`)
}

// Motocross: Gerade, zwei Runden, ein Sprung je Runde, Sturz in Runde 1
function motoAttrappe({ L = 200 } = {}) {
  const b = { speed: 0, ground: true, crash: 0 }, race = { on: true, phase: 'start', lap: 1, laps: 2, place: 1 }
  const g = { over: false, ergebnis: null }, log = { luftLenkung: 0, luftGasWechsel: 0, flip: 0, sturz: 0, startGas: 0 }
  let inp = {}, s = 0, t = 0, gestuerzt = false, gasAbsprung = null
  const api = {
    g, player: () => b, state: () => ({ race: { ...race } }),
    moto: { pilot: () => ({ throttle: 0.4, steer: 0.3 }) },
    setInput(i) { inp = { ...i } },
    step(dt) {
      if (g.over) return
      if (race.phase === 'start') { if (inp.throttle > 0) log.startGas++; if ((t += dt) > 1) race.phase = 'race'; return }
      if (b.crash > 0) { b.crash -= dt; if (inp.flip) log.flip++; if (b.crash <= 0 || inp.flip) { b.crash = 0; b.speed = 5 } return }
      if (inp.flip) { log.flip++; return }
      if (!b.ground) { if (inp.steer) log.luftLenkung++; if ((inp.throttle > 0) !== gasAbsprung) log.luftGasWechsel++ }
      b.speed = Math.max(0, Math.min(30, b.speed + (inp.throttle > 0 ? 12 * inp.throttle : 25 * (inp.throttle || 0)) * dt))
      s += b.speed * dt
      const u = s % L, warBoden = b.ground
      b.ground = !(u > 80 && u < 95)
      if (warBoden && !b.ground) gasAbsprung = inp.throttle > 0
      if (!gestuerzt && s > 150) { gestuerzt = true; b.crash = 2.1; log.sturz++ }
      race.lap = Math.floor(s / L) + 1
      if (race.lap > race.laps) { race.phase = 'ziel'; g.over = true; g.ergebnis = { geschafft: true, grund: 'ziel', werte: [] } }
    },
  }
  return { api, log }
}
{
  const a = motoAttrappe()
  const f = motoFahrer(a.api, { gott: true })
  const b = await spieleDurch({ api: a.api, fahrer: f, maxSchritte: 3600 })
  check(b.grund === 'sieg' && b.versetzt === 1 && a.log.flip === 1 && f.stuerze === 1, `MX-Fahrer: zwei Runden, mit gott nach dem Sturz sofort zurückgesetzt (${b.grund}, versetzt ${b.versetzt})`)
  check(a.log.startGas >= 50 && a.log.luftLenkung === 0 && a.log.luftGasWechsel === 0, `MX-Fahrer: Gas am Gatter, in der Luft neutral (Lenkung ${a.log.luftLenkung}, Gaswechsel ${a.log.luftGasWechsel})`)
  const c = motoAttrappe(), f2 = motoFahrer(c.api)
  const b2 = await spieleDurch({ api: c.api, fahrer: f2, maxSchritte: 3600 })
  check(b2.grund === 'sieg' && b2.versetzt === 0 && c.log.flip === 0 && f2.stuerze === 1, `MX-Fahrer: ohne gott wartet er nach dem Sturz auf das Spiel (${b2.grund}, versetzt ${b2.versetzt})`)
}

// Hüpfspiel: Insel – Lücke – Block – Lücke – Insel mit Fahne und Portal, einfache Sprungphysik wie runHuepf (HERO-Werte)
function huepfAttrappe({ luecke = 4 } = {}) {
  const V = (x, y, z) => ({ x, y, z })
  const teil = (typ, pos, extra = {}) => ({ typ, pos: V(...pos), base: V(...pos), yaw: 0, spec: {}, moving: false, ...extra })
  const A = teil('insel', [0, 0, 0], { spec: { r: 6 } })
  const B = teil('block', [0, 0.5, -(5.5 + luecke + 1.5)], { size: [3, 1, 3] })
  const zC = B.pos.z - 1.5 - luecke - 5.5
  const C = teil('insel', [0, 1, zC], { spec: { r: 6 } })
  const F = teil('checkpoint', [0, 1, zC + 3])
  const Z = teil('ziel', [0, 1, zC - 3])
  const level = {
    parts: [A, B, C, F, Z], hazards: [], start: { x: 0, y: 0, z: 4, yaw: 0 },
    checkpoints: [{ i: 0, pos: F.pos, yaw: 0, part: F }],
    goal: { pos: Z.pos, center: V(0, 2.9, zC - 3), part: Z },
  }
  const pl = { pos: V(0, 0, 4), vel: V(0, 0, 0), grounded: true, ground: A, airJumps: 1, airDash: 1, dead: false, cp: -1 }
  const g = { over: false, ergebnis: null, deaths: 0, time: 0 }, log = { sprung: 0, doppel: 0, teleport: 0 }
  let inp = {}, vorher = false, totT = 0
  const traeger = () => {
    for (const p of [A, B, C]) {
      const dx = pl.pos.x - p.pos.x, dz = pl.pos.z - p.pos.z
      const drin = p.typ === 'insel' ? Math.hypot(dx, dz) < p.spec.r : Math.abs(dx) < 1.5 && Math.abs(dz) < 1.5
      if (drin && pl.pos.y >= p.pos.y - 0.4) return p
    }
    return null
  }
  const neu = (x, y, z) => { Object.assign(pl.pos, { x, y, z }); Object.assign(pl.vel, { x: 0, y: 0, z: 0 }); pl.grounded = false; pl.ground = null }
  const api = {
    g, player: () => pl,
    huepf: { level, teleport: (x, y, z) => { log.teleport++; neu(x, y, z) } },
    setInput(i) { inp = { ...i } },
    step(dt) {
      if (g.over) return
      g.time += dt
      if (pl.dead) { if ((totT += dt) > 0.45) { pl.dead = false; const cp = level.checkpoints[pl.cp]; neu(cp ? cp.pos.x : 0, cp ? cp.pos.y + 0.4 : 0.4, cp ? cp.pos.z : 4) } return }
      const d = inp.dir || [0, 0], l = Math.hypot(d[0], d[1]) || 1, k = Math.min(1, Math.hypot(d[0], d[1]))
      pl.vel.x = d[0] / l * k * 8; pl.vel.z = d[1] / l * k * 8
      const druck = !!inp.jump && !vorher; vorher = !!inp.jump
      if (druck && pl.grounded) { pl.vel.y = Math.sqrt(2 * 34 * 2.6); pl.grounded = false; log.sprung++ }
      else if (druck && pl.airJumps > 0) { pl.vel.y = Math.sqrt(2 * 34 * 1.9); pl.airJumps = 0; log.doppel++ }
      if (!pl.grounded) pl.vel.y -= 34 * (pl.vel.y < 0 ? 1.55 : 1) * dt
      pl.pos.x += pl.vel.x * dt; pl.pos.y += pl.vel.y * dt; pl.pos.z += pl.vel.z * dt
      const t = traeger()
      if (t && pl.pos.y <= t.pos.y + 0.01 && pl.vel.y <= 0) { pl.pos.y = t.pos.y; pl.vel.y = 0; pl.grounded = true; pl.ground = t; pl.airJumps = 1 }
      else if (!t || pl.pos.y > t.pos.y + 0.01) { pl.grounded = false; pl.ground = null }
      if (Math.hypot(pl.pos.x - F.pos.x, pl.pos.z - F.pos.z) < 1.7 && Math.abs(pl.pos.y - F.pos.y) < 2.5) pl.cp = 0
      if (pl.pos.y < -20) { pl.dead = true; totT = 0; g.deaths++ }
      const c = level.goal.center
      if (Math.hypot(pl.pos.x - c.x, pl.pos.y + 0.74 - c.y, pl.pos.z - c.z) < 1.8) { g.over = true; g.ergebnis = { geschafft: true, grund: 'ziel', werte: [] } }
    },
  }
  return { api, pl, log }
}
{
  const a = huepfAttrappe({ luecke: 4 })
  const f = huepfFahrer(a.api, { gott: true })
  check(f.weg().map(w => w.typ).join(' ') === 'insel block insel checkpoint ziel', `Hüpf-Fahrer: Weg aus dem Level (${f.weg().map(w => w.typ).join(' ')})`)
  const b = await spieleDurch({ api: a.api, fahrer: f, maxSchritte: 3600 })
  check(b.grund === 'sieg' && b.versetzt === 0 && a.api.g.deaths === 0 && a.log.sprung >= 2, `Hüpf-Fahrer: zwei Lücken, Fahne, Portal (${b.grund}, ${b.simSek.toFixed(1)} s, ${a.log.sprung} Sprünge, ${a.log.doppel} Doppelsprünge)`)
  check(a.pl.cp === 0, 'Hüpf-Fahrer: Checkpoint unterwegs aktiviert')
  const c = huepfAttrappe({ luecke: 7 })
  const b2 = await spieleDurch({ api: c.api, fahrer: huepfFahrer(c.api), maxSchritte: 3600 })
  check(b2.grund === 'sieg' && c.log.doppel >= 1, `Hüpf-Fahrer: 7-m-Lücke nur mit Doppelsprung (${b2.grund}, ${c.log.doppel} Doppelsprünge)`)
  const d = huepfAttrappe({ luecke: 4 }), f3 = huepfFahrer(d.api)
  f3.eingabe()
  check(f3.befreie() && f3.versetzt === 1 && d.log.teleport === 1 && Math.abs(d.pl.pos.z - d.api.huepf.level.checkpoints[0].pos.z) < 0.01, 'Hüpf-Fahrer: befreie() setzt an den nächsten Checkpoint (versetzt 1)')
}

const ms = performance.now() - t0
check(ms < 2000, `Laufzeit ${ms.toFixed(0)} ms (unter 2 s)`)
console.log(fail ? `\n${fail} FEHLER` : '\nBOT-KERN GRÜN')
process.exit(fail ? 1 : 0)
