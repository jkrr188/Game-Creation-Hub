// Fahrer für den Shooter: spielt über die öffentliche API (setInput-Felder, aimAt, weapon(), player(), g.enemies(),
// g.ziel, g.ergebnis, foot.nav(), foot.groundY, g.teleport). Kein three, kein DOM, nie g.damage.
//
//   const fahrer = footFahrer(api, { seed: 1, gott: true })
//   api.setInput(fahrer.eingabe()); api.step(1 / 60)        // eingabe() genau einmal je Schritt
//
// Was er tut:
//   Ziel      g.ziel ({ typ, pos, r }), sonst der nächste lebende Gegner. Weg über foot.nav().route, sonst Luftlinie.
//   Kampf     sichtbarer Gegner unter 45 m: stehen (ab 10 m geduckt), träge nachgeführtes Zielen auf die Brust,
//             Feuerstöße, nachladen, bei leerer Waffe wechseln. Granaten wirft er nicht.
//   Zieltypen 'erreichen' hinlaufen · 'benutzen' hinlaufen und inp.use halten · 'halten' in der Zone bleiben ·
//             'begleiten' mit Wartepausen hinlaufen · 'ausschalten' zum nächsten Gegner.
//   Hänger    unter 1 m in 4 s: erst Sprung mit Seitschritt, dann befreie() (3 m Richtung Wegpunkt versetzen).
//   gott      füllt das Leben je Schritt auf: der Lauf soll Fehler finden, nicht an der Schwierigkeit scheitern.
//
// eingabe() gibt immer dasselbe Objekt zurück (keine Anlage je Schritt); wer es aufheben will, kopiert es.

const DT = 1 / 60
const SICHT = 45          // m: weiter weg wird nicht gekämpft
const BRUST = 1.15        // m über den Füßen des Gegners
const AUGE = 1.62, AUGE_GEDUCKT = 1.02
const TRAEGE = 0.15       // s: Reaktion auf einen neuen Gegner und Nachlauf des Zielpunkts

function zufall(seed) {
  let a = (seed >>> 0) || 1
  return () => {
    a = (a + 0x6D2B79F5) | 0
    let t = Math.imul(a ^ (a >>> 15), 1 | a)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}
// Punkte kommen als { x, y, z } oder [x, y, z]
const p3 = p => (!p ? null : Array.isArray(p) ? { x: p[0], y: p[1] ?? 0, z: p[2] ?? 0 } : p)
// Für foot.nav().route: als Feld und über .x/.y/.z lesbar
const punkt = p => Object.assign([p.x, p.y, p.z], { x: p.x, y: p.y, z: p.z })

/** footFahrer(api, { seed = 1, gott = false }) → Fahrer { eingabe, fertig, befreie, versetzt, lage } */
export function footFahrer(api, { seed = 1, gott = false } = {}) {
  const g = api.g
  const rnd = zufall(seed)
  const R = api.foot?.R, welt = api.foot?.world
  const inp = { moveX: 0, moveY: 0, fire: false, aim: false, jump: false, sprint: false, crouch: false, reload: false, use: false, weapon: undefined }
  let schritt = 0, versetzt = 0
  // Wahrnehmung
  let strahl = null, feind = null, naechster = null
  // Kampf
  let letzter = null, reaktion = 0, feindHp = 0, ohneWirkung = 0, feuert = false, stossT = 0, wechselT = 0
  const zielP = { x: 0, y: 0, z: 0 }, streu = { x: 0, y: 0, z: 0 }
  const gemieden = new Set()
  // Weg
  let route = null, routeI = 0, planT = 0, wegpunkt = null, begleitT = 0
  const planZiel = { x: 0, z: 0 }
  // Hänger
  let pause = false // begleiten: steht absichtlich
  let laeuft = false, ankerT = 0, ankerX = 0, ankerZ = 0, stufe = 0, hopT = 0, hopSeite = 1
  let lageText = 'noch kein Schritt'

  const augeY = pl => pl.pos.y + (pl.crouched ? AUGE_GEDUCKT : AUGE)

  function sieht(pl, x, y, z, d) {
    if (!R || !welt) return true
    const ay = augeY(pl)
    strahl ||= new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
    strahl.origin = { x: pl.pos.x, y: ay, z: pl.pos.z }
    strahl.dir = { x: (x - pl.pos.x) / d, y: (y - ay) / d, z: (z - pl.pos.z) / d }
    const h = welt.castRay(strahl, d, true, R.QueryFilterFlags.EXCLUDE_SENSORS, undefined, undefined, pl.body)
    return !h || h.timeOfImpact > d - 0.9   // der Strahl endet am Körper des Gegners selbst
  }

  // Nächster lebender Gegner überhaupt und nächster sichtbarer unter 45 m
  function schaue(pl) {
    let nah = null, nahD = Infinity, sicht = null, sichtD = SICHT
    const ay = augeY(pl)
    for (const e of g.enemies()) {
      if (!e.alive) continue
      const d = Math.hypot(e.pos.x - pl.pos.x, e.pos.y + BRUST - ay, e.pos.z - pl.pos.z)
      if (d < nahD) { nahD = d; nah = e }
      if (d < sichtD && d > 0.01 && sieht(pl, e.pos.x, e.pos.y + BRUST, e.pos.z, d)) { sichtD = d; sicht = e }
    }
    naechster = nah; feind = sicht
  }

  // Waffe schussbereit halten: nachladen, bei leerer Waffe oder Granate wechseln. → true, wenn sie schießen kann
  function waffe(pl, w) {
    if (wechselT > 0) wechselT -= DT
    if (!w) return false
    const a = w.ammo, leer = a.mag <= 0 && a.reserve <= 0
    if (w.type === 'grenade' || leer) {
      if (w.type === 'grenade') gemieden.add(w.id)
      if (wechselT <= 0) {
        const i = pl.weapons.findIndex(id => id !== w.id && !gemieden.has(id) && (pl.ammo[id].mag > 0 || pl.ammo[id].reserve > 0))
        if (i >= 0) { inp.weapon = i; wechselT = 0.6 }
      }
      return false
    }
    if (a.reserve > 0 && (a.mag <= 0 || (!feind && a.mag < w.mag * 0.4))) inp.reload = true
    return wechselT <= 0
  }

  function neueStreuung(d) {
    const s = 0.05 + d * 0.004
    streu.x = (rnd() - rnd()) * s; streu.y = (rnd() - rnd()) * s; streu.z = (rnd() - rnd()) * s
  }

  // Zielen und Feuern auf den sichtbaren Gegner. → Entfernung
  function kaempfe(pl, w, bereit) {
    const e = feind, bx = e.pos.x, by = e.pos.y + BRUST, bz = e.pos.z
    const d = Math.hypot(bx - pl.pos.x, by - augeY(pl), bz - pl.pos.z)
    if (e !== letzter) {
      letzter = e; reaktion = TRAEGE; feindHp = e.hp + (e.schildHp || 0); ohneWirkung = 0; feuert = false; stossT = 0
      zielP.x = bx; zielP.y = by; zielP.z = bz
      neueStreuung(d)
    }
    const k = 1 - Math.exp(-DT / TRAEGE)
    zielP.x += (bx - zielP.x) * k; zielP.y += (by - zielP.y) * k; zielP.z += (bz - zielP.z) * k
    api.aimAt(zielP.x + streu.x, zielP.y + streu.y, zielP.z + streu.z)
    if (e.hp + (e.schildHp || 0) < feindHp) { feindHp = e.hp + (e.schildHp || 0); ohneWirkung = 0 } else ohneWirkung += DT
    inp.aim = d > 15
    if (reaktion > 0) reaktion -= DT
    else if (bereit && w.ammo.mag > 0) {
      const dauer = w.modes?.[(pl.modes?.[w.id] || 0) % w.modes.length] === 'auto'
      stossT -= DT
      if (stossT <= 0) {
        feuert = !feuert
        // Dauerfeuer in Stößen, alles andere als einzelne Abzüge (der Abzug muss dazwischen los)
        stossT = feuert ? (dauer ? 0.25 + rnd() * 0.25 : 0.05) : (dauer ? 0.12 + rnd() * 0.15 : 0.1 + rnd() * 0.08)
        if (feuert) neueStreuung(d)
      }
      inp.fire = feuert
    }
    return d
  }

  // Nächster Punkt auf dem Weg zu zp. Neu geplant wird bei neuem Ziel, nach einem Versetzen und alle 2,5 s.
  function naechsterWegpunkt(pl, zp) {
    planT -= DT
    if (!route || planT <= 0 || Math.hypot(zp.x - planZiel.x, zp.z - planZiel.z) > 2) {
      planT = 2.5; planZiel.x = zp.x; planZiel.z = zp.z
      const start = { x: pl.pos.x, y: pl.pos.y, z: pl.pos.z }, ende = { x: zp.x, y: zp.y ?? pl.pos.y, z: zp.z }
      const r = api.foot?.nav?.()?.route?.(punkt(start), punkt(ende))
      route = r?.length ? r.map(p3) : [ende]
      routeI = 0
      // Liegt der erste Knoten hinter uns (wir stehen schon auf der Kante zum zweiten), gleich den zweiten nehmen
      if (route.length > 1) {
        const a = route[0], b = route[1]
        if (Math.hypot(b.x - pl.pos.x, b.z - pl.pos.z) < Math.hypot(b.x - a.x, b.z - a.z)) routeI = 1
      }
    }
    while (routeI < route.length - 1) {
      const p = route[routeI]
      if (Math.hypot(p.x - pl.pos.x, p.z - pl.pos.z) > 0.8 || Math.abs((p.y ?? pl.pos.y) - pl.pos.y) > 1.5) break
      routeI++
    }
    return route[routeI]
  }

  function laufe(pl, zp, { blick, sprint }) {
    const wp = wegpunkt = naechsterWegpunkt(pl, zp)
    const dx = wp.x - pl.pos.x, dz = wp.z - pl.pos.z, d = Math.hypot(dx, dz)
    if (d < 0.05) return
    if (blick && d > 0.6) api.aimAt(wp.x, augeY(pl), wp.z)
    // Weltrichtung in die Blickrichtung umrechnen: vorn = (-sin, -cos), rechts = (cos, -sin)
    const s = Math.sin(pl.yaw), c = Math.cos(pl.yaw), ux = dx / d, uz = dz / d
    inp.moveY = -ux * s - uz * c; inp.moveX = ux * c - uz * s
    inp.sprint = sprint && inp.moveY > 0.3
    laeuft = true
  }

  function befreie() {
    const pl = api.player(), wp = wegpunkt
    if (!pl || !wp || typeof g.teleport !== 'function') return false
    const dx = wp.x - pl.pos.x, dz = wp.z - pl.pos.z, d = Math.hypot(dx, dz)
    if (d < 0.05) return false
    const k = Math.min(1, 3 / d), x = pl.pos.x + dx * k, z = pl.pos.z + dz * k
    // Boden knapp über der eigenen Höhe suchen (im Haus sonst das Dach); am Wegpunkt selbst auf dessen Höhe
    const y = api.foot?.groundY?.(x, z, (k >= 1 ? wp.y ?? pl.pos.y : pl.pos.y) + 1.2)
    g.teleport({ x, y: Number.isFinite(y) ? y : undefined, z })
    versetzt++
    route = null; ankerT = 0; stufe = 0; hopT = 0
    return true
  }

  function pruefeHaenger(pl) {
    if (pause) return // Wartepause beim Begleiten: weder Fortschritt noch Hänger (sonst fiele ein Festhängen nie auf)
    if (!laeuft) { ankerT = 0; stufe = 0; hopT = 0; return }
    if (ankerT === 0) { ankerX = pl.pos.x; ankerZ = pl.pos.z }
    ankerT += DT
    if (hopT > 0) {
      inp.jump = hopT % 0.4 > 0.3   // Sprung braucht einen frischen Tastendruck
      inp.moveX = hopSeite; inp.sprint = false
      hopT -= DT
    }
    if (ankerT < (stufe ? 2 : 4)) return
    ankerT = 0
    if (Math.hypot(pl.pos.x - ankerX, pl.pos.z - ankerZ) >= 1) stufe = 0
    else if (stufe === 0) { stufe = 1; hopT = 0.8; hopSeite = rnd() < 0.5 ? -1 : 1 }
    else befreie()
  }

  function eingabe() {
    inp.moveX = inp.moveY = 0
    inp.fire = inp.aim = inp.jump = inp.sprint = inp.crouch = inp.reload = inp.use = false
    inp.weapon = undefined
    laeuft = pause = false
    const pl = api.player()
    if (!pl || !pl.alive || g.over) return inp
    if (gott) pl.hp = pl.maxHp
    const w = api.weapon()
    const bereit = waffe(pl, w)
    if (schritt++ % 6 === 0 || (feind && !feind.alive) || (naechster && !naechster.alive)) schaue(pl)
    const kampf = !!feind && !!w && w.type !== 'grenade' && (w.ammo.mag > 0 || w.ammo.reserve > 0)
    if (!kampf) letzter = null
    const dFeind = kampf ? kaempfe(pl, w, bereit) : 0

    // Wohin: das Ziel der Mission, sonst (und bei 'ausschalten' immer) der nächste Gegner
    const z = g.ziel
    let typ = z?.typ || null, zp = p3(z?.pos)
    const r = z?.r ?? 2
    if (naechster && (!zp || typ === 'ausschalten')) { typ = 'ausschalten'; zp = naechster.pos }
    if (!zp) { lageText = 'kein Ziel'; pruefeHaenger(pl); return inp }
    typ ||= 'erreichen'
    const d = Math.hypot(zp.x - pl.pos.x, zp.z - pl.pos.z)
    const hoehe = Math.abs((zp.y ?? pl.pos.y) - pl.pos.y) < 2
    const zaeh = kampf && ohneWirkung > 5   // Gegner fällt nicht: nicht ewig stehen bleiben

    let gehen
    if (typ === 'benutzen') {
      gehen = d > Math.max(0.6, r * 0.6) || !hoehe
      inp.use = d <= r && hoehe && (!kampf || zaeh)
    } else if (typ === 'halten') gehen = d > r * 0.5 || !hoehe
    else if (typ === 'begleiten') {
      begleitT = (begleitT + DT) % 4.5   // 3 s gehen, 1,5 s warten: der Begleiter kommt nach
      gehen = d > r * 0.5 || !hoehe
      if (gehen && begleitT >= 3) { gehen = false; pause = true }
    } else if (typ === 'ausschalten') gehen = true
    else gehen = d > Math.max(0.4, r * 0.5) || !hoehe
    // Im Kampf nur weiterlaufen, wenn das Ziel es verlangt
    if (kampf && !zaeh && (typ === 'benutzen' || typ === 'ausschalten' || (typ === 'halten' && !gehen))) gehen = false

    if (gehen) laufe(pl, zp, { blick: !kampf, sprint: !kampf && d > 8 })
    else if (kampf) inp.crouch = dFeind > 10
    else if (typ === 'halten' && naechster) api.aimAt(naechster.pos.x, naechster.pos.y + BRUST, naechster.pos.z)

    pruefeHaenger(pl)
    lageText = `${typ}${kampf ? ' im Kampf' : ''}, ${d.toFixed(0)} m bis zum Ziel, bei x ${pl.pos.x.toFixed(1)} y ${pl.pos.y.toFixed(1)} z ${pl.pos.z.toFixed(1)}`
    return inp
  }

  // Ergebnis der Kampagne geht vor: g.over gilt auch bei abgelaufener Frist, obwohl der Spieler lebt
  function fertig() {
    const pl = api.player()
    if (!pl) return null
    if (!pl.alive) return 'tod'
    if (g.ergebnis) return g.ergebnis.geschafft ? 'sieg' : 'gescheitert'
    return g.over ? 'sieg' : null
  }

  return {
    eingabe, fertig, befreie,
    get versetzt() { return versetzt },
    lage: () => (g.ergebnis?.grund ? `${g.ergebnis.grund} · ${lageText}` : lageText),
  }
}
