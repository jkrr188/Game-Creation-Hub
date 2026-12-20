// Kleine, kombinierbare Pakete aus den echten Reglern der aktiven Laufzeit.
export const modules = {
  trail: [['Drift', /drift/i, { 'route.grip': 2 }], ['Training', /training/i, { 'route.max': 18 }]],
  car: [
    ['Drift', /drift|rutsch/i, { 'player.car.grip': 1.25, 'player.car.maxSteer': 0.75 }],
    ['Turbo', /turbo|boost/i, { 'player.car.engine': 4200 }],
    ['Rallye', /rally|grip/i, { 'player.car.grip': 3.5, 'player.car.brake': 85 }],
    ['Präzision', /präzision|slalom/i, { 'player.car.maxSteer': 0.55, 'player.car.brake': 100 }],
    ['Abrissbirne', /rammen|abrissbirne/i, { 'rules.ramDamage': 2.5, 'player.car.engine': 4100 }],
    ['Raketenregen', /raketenregen|raketensalve/i, { 'weaponStats.weapon/rocket-pod.ammo': 18, 'weaponStats.weapon/rocket-pod.splash': 8 }],
    ['Bossjagd', /bossjagd|bossrush/i, { 'boss.every': 2, 'weaponStats.weapon/roof-mg.dmg': 13 }],
    ['Sperrfeuer', /sperrfeuer|feuerrate/i, { 'weaponStats.weapon/roof-mg.cooldown': 3, 'weaponStats.weapon/roof-mg.dmg': 5 }],
  ],
  moto: [
    ['Sprint', /sprint|kurz/i, { 'race.laps': 1, 'race.opponents': 5 }],
    ['Freie Fahrt', /solo|freie fahrt/i, { 'race.opponents': 0 }],
    ['Enduro', /enduro|ausdauer/i, { 'race.laps': 5, 'bike.grip': 22 }],
    ['Turbo', /turbo|boost/i, { 'bike.accel': 35, 'bike.topSpeed': 55 }],
    ['Whip', /whip|freestyle/i, { 'bike.airSpin': 8.5, 'bike.airPitch': 15, 'bike.assist': 3.2 }],
    ['Fahrschule', /fahrschule|landehilfe/i, { 'bike.assist': 5, 'bike.brake': 32 }],
    ['Duell', /duell|eins gegen eins/i, { 'race.opponents': 1, 'race.laps': 2 }],
    ['Haarnadel', /haarnadel|enge kurven/i, { 'bike.turn': 2.3, 'bike.grip': 21 }],
  ],
  foot: [
    ['Ansturm', /ansturm|horde/i, { 'rules.count': 8, 'rules.interval': 20 }],
    ['Bergung', /bergung|pause/i, { 'rules.interval': 50, 'enemies.speed': 1.8 }],
    ['Sprinter', /sprinter|schnelle zombies/i, { 'enemies.speed': 3.8, 'enemies.damage': 12 }],
    ['Seuche', /seuche|tödlich/i, { 'rules.interval': 25, 'enemies.damage': 35 }],
    ['Einstieg', /einfach|leicht/i, { 'rules.count': 2, 'enemies.speed': 1.5 }],
    ['Wellenlauf', /wellenlauf/i, { 'rules.interval': 15, 'rules.count': 3 }],
    ['Eiserner Wille', /eiserner wille/i, { 'player.hp': 240, 'enemies.damage': 25, 'rules.count': 7 }],
    ['Nachtschicht', /nacht|dunkel/i, { 'world.zeit': 'nacht' }],
    ['Belagerung', /belagerung|hardcore/i, { 'mission.gegner': 7, 'enemies.reaction': 0.35 }],
    ['Training', /training|leicht/i, { 'player.hp': 200, 'enemies.accuracy': 0.2 }],
    ['Häuserjagd', /häuserjagd|offene häuser/i, { 'world.viertel.begehbar': 0.55, 'world.viertel.seed': 17 }],
    ['Tageslicht', /tageslicht|bei tag/i, { 'world.zeit': 'tag', 'world.viertel.seed': 28 }],
    ['Letzte Chance', /letzte chance|wenig leben/i, { 'player.hp': 40, 'enemies.accuracy': 0.35 }],
    ['Schnelle Eingreiftruppe', /blitzangriff|eingreiftruppe/i, { 'player.speed': 7.5, 'player.jump': 6 }],
    ['Scharfschützen', /scharfschützen|sniper/i, { 'enemies.reaction': 1.1, 'enemies.accuracy': 0.85 }],
  ],
  huepf: [
    ['Mondgravitation', /mond|schweb/i, { 'player.gravity': 13, 'player.jumpHeight': 4 }],
    ['Parkour', /parkour|sprint/i, { 'player.speed': 12, 'player.accel': 100 }],
    ['Einzelsprung', /einzelsprung|ohne doppelsprung/i, { 'player.doubleJump': false }],
    ['Sanfte Landung', /leicht|anfänger/i, { 'player.coyote': 0.25, 'player.doubleJump': true }],
    ['Langsame Plattformen', /langsame plattformen|zeitlupe/i, { 'world.platformSpeed': 0.5 }],
    ['Entdecker', /entdecker|ohne gefahren/i, { 'world.hazards': false, 'cam.distance': 10 }],
    ['Höhenflug', /höhenflug|hohe sprünge/i, { 'player.jumpHeight': 4.5, 'player.dash': 20 }],
    ['Speedrun', /speedrun|zeitrennen/i, { 'player.speed': 11, 'player.dash': 24, 'world.platformSpeed': 1.35 }],
  ],
}

export const read = (game, key) => key.split('.').reduce((v, k) => v?.[k], game)

export function available(runtime, rows) {
  return (modules[runtime] || []).filter(([, , values]) => Object.entries(values).every(([key, v]) => {
    const row = rows.find(r => r.key === key)
    if (!row) return false
    if (row.type === 'choice') return row.options.some(([id]) => id === v)
    if (row.type === 'toggle') return typeof v === 'boolean'
    return v >= row.min && v <= row.max && Math.abs((v - row.min) / row.step - Math.round((v - row.min) / row.step)) < 1e-6
  }))
}

export function combine(list) {
  const values = {}, conflicts = new Set()
  for (const [, , settings] of list) {
    for (const [key, value] of Object.entries(settings)) {
      if (Object.hasOwn(values, key) && values[key] !== value) conflicts.add(key)
      values[key] = value
    }
  }
  return { values, conflicts: [...conflicts] }
}

export const fields = { goal: 'Spielziel', look: 'Bildsprache', rules: 'Unveränderliche Regeln' }
export function memory(slug) {
  try { return JSON.parse(localStorage.getItem('spielwerk-dna:' + slug)) || {} } catch { return {} }
}

export function context(slug, { runtime, game, rows }) {
  const dna = memory(slug)
  const changes = rows.filter(r => read(game, r.key) !== r.def).slice(0, 20)
  if (!changes.length && !Object.keys(fields).some(k => dna[k])) return ''
  return JSON.stringify({
    runtime, style: game.style,
    ...Object.fromEntries(Object.keys(fields).filter(k => dna[k]).map(k => [k, String(dna[k]).slice(0, 220)])),
    localOverrides: Object.fromEntries(changes.map(r => [r.key, read(game, r.key)])),
  }).slice(0, 1800)
}
