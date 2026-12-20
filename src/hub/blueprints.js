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

// Keep exclusions out of keyword selection, preserving the original idea for Claude.
export function positive(idea) {
  return idea
    .toLowerCase()
    .replace(/\b\d+\s*fps\b/g, ' ')
    .replace(/\b(?:ohne|kein(?:e|en|em|er|es)?|nicht|without|no)\s+(?:[a-zäöüß-]+\s+und\s+)?[a-zäöüß-]+/g, ' ')
}
function choose(text) {
  // Explicit genre words outrank incidental words like "Auto" or "Insel".
  const primary = [
    ['downhill', /downhill|mountainbike|\bmtb\b/],
    ['dreckflug-mx', /motocross|motorrad|dirtbike|\bmx\b/],
    ['rallye', /rally/],
    ['nachtflut', /survival|nachtflut/],
    ['sternensprung', /platform|plattform|plattformer|jump.?n.?run/],
    ['strassenrausch', kits.strassenrausch.match],
    ['haeuserkampf', /häuserkampf|straßenkampf|strassenkampf|shooter|gunfight/],
  ]
  const specific = primary
    .map(([id, re]) => ({ id, at: text.search(re) }))
    .filter((x) => x.at >= 0)
    .sort((a, b) => a.at - b.at)
  return specific[0]?.id || Object.keys(kits).find((k) => kits[k].match.test(text))
}
export function plan(idea, choice = '') {
  const text = positive(idea)
  const id = choice || choose(text)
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
  function set(key, value, label) {
    changes[key] = value
    labels[key] = label
  }
  if (id === 'dreckflug-mx' && /ohne gegner|keine gegner|no opponents/i.test(idea))
    set('race.opponents', 0, 'Freie Fahrt')
  if (id === 'rallye' || id === 'downhill') {
    const bike = id === 'downhill'
    const speed = text.match(/\b(\d{2,3})\s*(?:km\/h|kmh|kph)\b/)
    if (speed && +speed[1] >= (bike ? 36 : 72) && +speed[1] <= (bike ? 108 : 216))
      set('route.max', Number((+speed[1] / 3.6).toFixed(3)), speed[1] + ' km/h')
    if (!bike) {
      if (/ohne (fahrhilfe|assistenz)|keine fahrhilfe/i.test(idea)) set('route.assist', 0, 'Fahrhilfe aus')
      else if (/einsteiger|anfänger|leicht zu fahren/.test(text)) set('route.assist', 0.85, 'Fahrhilfe erhöht')
      if (/ohne (beifahrer|ansagen)|keine ansagen/i.test(idea)) set('route.voice', false, 'Ansagen aus')
    }
  } else if (id === 'nachtflut') {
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
