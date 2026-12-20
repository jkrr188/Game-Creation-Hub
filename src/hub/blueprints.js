// Gemeinsamer, deterministischer Plan für Vorschau und lokalen Projektgenerator.
export const kits = {
  downhill: {
    name: 'Downhill',
    parts: 'MTB · Absprung · Flugkontrolle',
    match: /downhill|mountainbike|mtb/,
    rules: [[/schnell|profi/, 'route.max', 29, 'Profi-Tempo']],
  },
  rallye: {
    name: 'Rallye',
    parts: 'Schotter · Drift · Zeitprüfung',
    match: /rally|drift|auto(?!pilot)|wagen|car\b/,
    rules: [[/drift/, 'route.grip', 2, 'Lockereres Heck']],
  },
  strassenrausch: {
    name: 'Straßenrausch',
    parts: 'Arcade · Combo · Heilung',
    match: /straßenrausch|strassenrausch|arcade.*(shooter|kampf|fps)|(shooter|kampf|fps).*arcade/,
    rules: [[/nacht/, 'world.zeit', 'nacht', 'Nacht']],
  },
  nachtflut: {
    name: 'Zombie-Insel',
    parts: 'Infizierte · Funkbasis · Evakuierung',
    match: /survival|zombie|infizierte|nachtflut|insel.*survival|survival.*insel/i,
    rules: [
      [/nacht|night|dunkel/, 'world.zeit', 'nacht', 'Nacht'],
      [/schwer|hardcore/, 'rules.count', 8, '8 Infizierte zu Beginn'],
      [/leicht|easy/, 'player.hp', 220, '220 HP'],
    ],
  },
  haeuserkampf: {
    name: 'Häuserkampf',
    parts: 'Stadt · Waffen · Gegner-KI',
    match: /häuserkampf|straßenkampf|strassenkampf|shooter|\bfps\b|zombie|schieß|schiess|gewehr|bunker|gunfight/,
    rules: [
      [/nacht|night|dunkel/, 'world.zeit', 'nacht', 'Nacht'],
      [/schwer|hardcore|hart\b/, 'mission.gegner', 7, '7 Gegner pro Abschnitt'],
      [/einfach|easy|anfänger/, 'player.hp', 200, '200 Lebenspunkte'],
    ],
  },
  'schrott-derby': {
    name: 'Auto-Arena',
    parts: 'Fahrphysik · Kollisionen · Arena',
    match: /derby|crash/,
    rules: [
      [/drift|rutsch|eisbahn/, 'player.car.grip', 1.25, 'Wenig Grip'],
      [/turbo|schnell|fast|boost/, 'player.car.engine', 4200, '420 PS'],
    ],
  },
  'dreckflug-mx': {
    name: 'Motocross',
    parts: 'Bike · Rennstrecke · Rivalen',
    match: /whip|wheelie|motorrad|motocross|bike|\bmx\b|dirtbike/,
    rules: [
      [/whip/, 'bike.airSpin', 8.5, 'Flow Whip · A/D'],
      [/whip/, 'bike.assist', 3.2, 'Landekorrektur'],
      [/solo|allein|ohne gegner|freie fahrt/, 'race.opponents', 0, 'Freie Fahrt'],
      [/sprint|kurz|short/, 'race.laps', 1, '1 Runde'],
    ],
  },
  sternensprung: {
    name: '3D-Plattformer',
    parts: 'Sprünge · Checkpoints · Sammelobjekte',
    match: /jump|hüpf|spring|plattform|platform|parkour|insel|mond/,
    rules: [
      [/mond|moon|schweb|low gravity/, 'player.gravity', 13, 'Geringe Schwerkraft'],
      [/hoch|high jump/, 'player.jumpHeight', 4, '4 m Sprunghöhe'],
      [/ohne doppelsprung|single jump/, 'player.doubleJump', false, 'Einzelsprung'],
    ],
  },
}

export function plan(idea, choice = '') {
  const text = idea.toLowerCase()
  const id = choice || Object.keys(kits).find((k) => kits[k].match.test(text))
  if (!Object.hasOwn(kits, id)) return null
  const changes = {},
    labels = {}
  for (const [pattern, key, value, label] of kits[id].rules) {
    if (pattern.test(text)) {
      changes[key] = value
      labels[key] = label
    }
  }
  // Explizite Zahlen haben Vorrang vor Beschreibungen wie „schwer“.
  function number(pattern, key, min, max, step, unit, factor = 1) {
    const match = text.match(pattern)
    if (!match) return
    const n = Number(match[1].replace(',', '.'))
    if (n < min || n > max || Math.abs(n / step - Math.round(n / step)) > 1e-6) return
    changes[key] = n * factor
    labels[key] = n + ' ' + unit
  }
  if (id === 'nachtflut') {
    number(/(?<![\d.,-])(\d+)\s*hp\b/, 'player.hp', 30, 400, 10, 'HP')
    number(/(?<![\d.,-])(\d+)\s*(?:zombies|infizierte)\b/, 'rules.count', 2, 10, 1, 'Infizierte zu Beginn')
  } else if (id === 'haeuserkampf') {
    number(/(?<![\d.,-])(\d+)\s*(?:hp|lebenspunkte)\b/, 'player.hp', 30, 400, 10, 'HP')
    number(
      /(?<![\d.,-])(\d+)\s*gegner (?:je|pro) (?:haus|abschnitt)/,
      'mission.gegner',
      1,
      8,
      1,
      'Gegner pro Abschnitt',
    )
  } else if (id === 'dreckflug-mx') {
    number(/(?<![\d.,-])(\d+)\s*(?:runden?|laps?)\b/, 'race.laps', 1, 5, 1, 'Runden')
    number(/(?<![\d.,-])(\d+)\s*(?:gegnern?|opponents?)\b/, 'race.opponents', 0, 5, 1, 'Gegner')
  } else if (id === 'schrott-derby') {
    number(/(?<![\d.,-])(\d+)\s*ps\b/, 'player.car.engine', 100, 600, 5, 'PS', 10)
  } else if (id === 'sternensprung') {
    number(
      /(?<![\d.,-])(\d+(?:[.,]\d+)?)\s*m(?:eter)?\s*(?:sprunghöhe|hoch)/,
      'player.jumpHeight',
      1,
      6,
      0.1,
      'm Sprunghöhe',
    )
  }
  return { id, changes, labels: Object.values(labels) }
}
