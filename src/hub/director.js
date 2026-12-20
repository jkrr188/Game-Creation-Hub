// The same intent is shown in the editor and rebuilt from user text on the server.
const themes = [
  [
    'Fahrgefühl',
    /fahrphysik|handling|lenkung|kurven|drift|brems|beschleunig|gasannahme|grip|fahrgefühl/i,
    'Prüfe Anfahren, kontrolliertes Einlenken, Bremsweg und Wiederanfahren. Erhalte die Unterschiede zwischen Untergründen.',
  ],
  [
    'Bike',
    /whip|wheelie|bunnyhop|spr[uü]ng|landung|absprung/i,
    'Teste Anlauf, Absprung, Korrektur in der Luft und Landung. Halte den Horizont stabil und trenne Lenken von Tricks.',
  ],
  [
    'Kampf',
    /gegner|boss|ziel(en|hilfe)|waffe|schuss|treffer|zombie/i,
    'Prüfe Zielerkennung, Trefferreaktion, Gegenwehr, Niederlage und Neustart. Gefahren müssen rechtzeitig lesbar sein.',
  ],
  [
    'Bildgestaltung',
    /optik|grafik|realist|licht|schatten|atmosph|landschaft|textur|beleuchtung|nacht|schöner|look|modelle/i,
    'Vergleiche Start und Bewegung. Beachte Silhouette, Bodenkontakt, Lichtführung, Materialmaßstab und freien Blick auf das Ziel.',
  ],
  [
    'Steuerung',
    /steuerung|tastatur|controller|gamepad|keybind|touch/i,
    'Vergleiche Belegung und angezeigte Hinweise. Prüfe Loslassen, Totzonen und wechselnde Eingabegeräte.',
  ],
  [
    'Leistung',
    /fps|performance|ruckel|optimier|leistung/i,
    'Identifiziere den Engpass. Vergleiche identische Szenen und Einstellungen. Keine FPS-Versprechen ohne echte Messung.',
  ],
  [
    'Einstieg',
    /tutorial|anfang|einstieg|mission|einleitung|story|onboarding/i,
    'Zeige im ersten Spielmoment ein erreichbares Ziel, eine passende Eingabe und eine erkennbare Reaktion.',
  ],
]
export function direct(text, create = false) {
  const idea = text.split('Meine Idee:\n').at(-1)
  const goals = themes.filter(([, re]) => re.test(idea))
  const limits = idea
    .split(/[.!?\n]+/)
    .filter((s) => /\b(nur|ohne|behalte|nicht|unverändert|keine?|ausschließlich|only|keep|without)\b/i.test(s))
    .slice(0, 4)
    .map((s) => s.trim().slice(0, 200))
  const measures = []
  if (!create) {
    for (const [id, re, sign] of [
      ['speed', /schneller beschleunig|mehr beschleunigung|stärker beschleunig|bessere beschleunigung/i, 1],
      ['brake', /stärker brems|kürzer(er|en)? bremsweg|stärkere brems|bremsweg (verkürzen|kürzen)/i, 1],
      ['jump', /höher spring|mehr sprung(höhe|kraft)|sprunghöhe erhöh/i, 1],
      ['jump', /niedriger spring|weniger sprung(höhe|kraft)/i, -1],
      ['steer', /direkter lenk|stärker einlenk/i, 1],
    ]) {
      const clauses = idea.split(/[.,!?\n]+/)
      if (clauses.some((s) => re.test(s) && !/\b(nicht|kein\w*|ohne)\b/i.test(s))) measures.push({ id, sign })
    }
  }
  const focus = goals.map(([name]) => name)
  if (create) focus.unshift('Erste Spielminute')
  if (!focus.length) focus.push('Gezielte Änderung')
  const brief = [
    create
      ? 'Entwickle eine kurze, vollständig spielbare Runde mit einem eigenen Höhepunkt, verständlichem Ziel, Erfolg oder Scheitern und schnellem Neustart. Nutze die bestehende Vorlage als Basis.'
      : 'Begrenze den Patch auf den Auftrag. Erhalte funktionierende Mechaniken, Spielstände, Steuerung und Artstyle, soweit keine Änderung gewünscht ist.',
    'Explizite Wünsche und Ausschlüsse haben Vorrang. Prüfe vorhandene Bausteine vor neuen Abhängigkeiten. Wähle nur für diesen Auftrag passende Prüfungen.',
    ...goals.map((g) => g[2]),
    'Berichte konkret, was geändert und getestet wurde. Trenne ungetestete Punkte von bestätigten Ergebnissen.',
  ].join('\n')
  return { brief, focus, limits, measures }
}
export const metricNames = {
  speed: 'Tempo nach 1,5 s (m/s)',
  brake: 'Anteil abgebautes Tempo',
  jump: 'Höhengewinn (m)',
  steer: 'Lenkreaktion',
}
export function compare(plan, before, after) {
  return plan.measures.flatMap(({ id, sign }) => {
    const a = before?.[id],
      b = after?.[id]
    if (!Number.isFinite(a)) return []
    if (!Number.isFinite(b))
      return [{ ok: false, required: true, text: metricNames[id] + ' · Messwert fehlt nach der Änderung' }]
    const delta = (b - a) * sign
    return [
      {
        ok: delta > Math.max(0.0001, Math.abs(a) * 0.005),
        required: true,
        text:
          metricNames[id] +
          ' · ' +
          a.toFixed(3) +
          ' → ' +
          b.toFixed(3) +
          ' (' +
          (sign > 0 ? 'höher' : 'niedriger') +
          ' gewünscht)',
      },
    ]
  })
}
