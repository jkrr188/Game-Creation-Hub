// Kleine, kombinierbare Pakete aus den echten Reglern der aktiven Laufzeit.
export const modules = {
  car: [
    ['Drift', /drift|rutsch/i, { 'player.car.grip': 1.25, 'player.car.maxSteer': 0.75 }],
    ['Turbo', /turbo|boost/i, { 'player.car.engine': 4200 }],
    ['Rallye', /rally|grip/i, { 'player.car.grip': 3.5, 'player.car.brake': 85 }],
    ['Präzision', /präzision|slalom/i, { 'player.car.maxSteer': 0.55, 'player.car.brake': 100 }],
  ],
  moto: [
    ['Sprint', /sprint|kurz/i, { 'race.laps': 1, 'race.opponents': 5 }],
    ['Freie Fahrt', /solo|freie fahrt/i, { 'race.opponents': 0 }],
    ['Enduro', /enduro|ausdauer/i, { 'race.laps': 5, 'bike.grip': 22 }],
    ['Turbo', /turbo|boost/i, { 'bike.accel': 35, 'bike.topSpeed': 55 }],
  ],
  foot: [
    ['Nachtschicht', /nacht|dunkel/i, { 'world.zeit': 'nacht' }],
    ['Belagerung', /belagerung|hardcore/i, { 'mission.gegner': 7, 'enemies.reaction': 0.35 }],
    ['Training', /training|leicht/i, { 'player.hp': 200, 'enemies.accuracy': 0.2 }],
    ['Häuserjagd', /häuserjagd|offene häuser/i, { 'world.viertel.begehbar': 0.55, 'world.viertel.seed': 17 }],
  ],
  huepf: [
    ['Mondgravitation', /mond|schweb/i, { 'player.gravity': 13, 'player.jumpHeight': 4 }],
    ['Parkour', /parkour|sprint/i, { 'player.speed': 12, 'player.accel': 100 }],
    ['Einzelsprung', /einzelsprung|ohne doppelsprung/i, { 'player.doubleJump': false }],
    ['Sanfte Landung', /leicht|anfänger/i, { 'player.coyote': 0.25, 'player.doubleJump': true }],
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
