// Falllinie: drei Strecken als Kampagne (docs/rezepte/kampagne.md, Abschnitt „Rennen und Hüpfen“).
// Jede Strecke = Patch route.variant (0 ruhig · 1 kurvig · 2 viele Kuppen, src/kit/trail-math.js). Strecke 1 patcht nichts:
// aus seed + route entsteht der Schlüssel der Bestzeit, so bleibt die alte Zeit erhalten. Der Hub bindet die Kampagne
// über src/kit/lauf-kampagne.js: Uhr = Fahrzeit (mit Strafsekunden), „ziel“ beim Zieleinlauf, „schnell“ = Sollzeit der Stufe.
import { defineKampagne } from '../../src/kit/mission.js'

const sek = t => t.toFixed(2).replace('.', ',') + ' s'
const geschafft = (s, id) => s.ziele?.some(z => z.id === id && z.status === 'geschafft')

// Punkte: Ankunft 1000 · Zeit gegen par.zeit (Sollzeit 1000, doppelt so schnell 1500) · Tore und Airtime (die Punkte der
// Fahrt, halb gezählt, höchstens 1200) · Zeitziel 300
function wertung(par) {
  return s => {
    if (!s.geschafft) return [{ name: 'Abfahrt abgebrochen', wert: sek(s.zeit), punkte: 0 }]
    return [
      { name: 'Im Ziel', wert: '', punkte: 1000 },
      { name: 'Zeit', wert: sek(s.zeit), punkte: Math.round(1000 * Math.min(1.5, Math.max(0, 2 - s.zeit / par))) },
      { name: 'Tore und Airtime', wert: String(s.punkte), punkte: Math.min(1200, Math.round(s.punkte / 2)) },
      { name: 'Zeitziel', wert: geschafft(s, 'schnell') ? 'geschafft' : 'verpasst', punkte: geschafft(s, 'schnell') ? 300 : 0 },
    ]
  }
}

function strecke({ id, name, ort, text, patch, zeit, punkte }) {
  return {
    id, name, ort, text, patch,
    par: { zeit, punkte },
    ziele: [
      { id: 'ziel', typ: 'erreichen', ort: 'ziel', parallel: true, text: 'Ins Ziel fahren' },
      { id: 'schnell', typ: 'zeit', sek: zeit, dann: 'erreichen', optional: true, parallel: true, text: 'Unter {zeit} ins Ziel' },
    ],
    wertung: wertung(zeit),
  }
}

export const kampagne = defineKampagne({
  titel: 'Falllinie',
  worte: {
    einheit: 'Strecke', einheiten: 'Strecken', kopf: 'Strecken', besprechung: 'Streckeninfo',
    naechste: 'Nächste Strecke', starten: 'Abfahrt starten', stufen: ['Locker', 'Flott', 'Profi'],
  },
  missionen: [
    strecke({
      id: 'falllinie', name: 'Falllinie', ort: 'Waldhang · ruhig', patch: {}, zeit: 68, punkte: 3200,
      text: 'Der Klassiker: weite Bögen, elf Tore und Kuppen zum Abspringen. Tor verpasst kostet 2 s.',
    }),
    strecke({
      id: 'kehren', name: 'Kehrenwald', ort: 'Waldhang · kurvig', patch: { route: { variant: 1 } }, zeit: 72, punkte: 3200,
      text: 'Kurve an Kurve. Vor den engen Bögen Tempo raus, sonst rutschst du über den Rand.',
    }),
    strecke({
      id: 'kuppen', name: 'Kuppenrausch', ort: 'Waldhang · Sprünge', patch: { route: { variant: 2 } }, zeit: 72, punkte: 3400,
      text: 'Kuppe folgt auf Kuppe. Spring früh ab und lande im Gefälle – das gibt Airtime-Punkte.',
    }),
  ],
})
