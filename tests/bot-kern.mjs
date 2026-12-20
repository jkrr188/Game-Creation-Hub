// Probespiel-Bot ohne Browser: src/kit/probebot.js und src/kit/foot/bot.js gegen eine Attrappe der Shooter-API.
import { spieleDurch, createAutopilot } from '../src/kit/probebot.js'
import { footFahrer } from '../src/kit/foot/bot.js'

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

const ms = performance.now() - t0
check(ms < 2000, `Laufzeit ${ms.toFixed(0)} ms (unter 2 s)`)
console.log(fail ? `\n${fail} FEHLER` : '\nBOT-KERN GRÜN')
process.exit(fail ? 1 : 0)
