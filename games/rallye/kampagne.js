// Pass 17: drei Wertungsprüfungen als Kampagne (docs/rezepte/kampagne.md, Abschnitt „Rennen und Hüpfen“).
// Jede Prüfung = Patch route.variant (Strecken in src/kit/rally/stage.js). Der Hub bindet sie über src/kit/lauf-kampagne.js:
// Uhr = Fahrzeit + Strafsekunden, „ziel“ ist beim Zieleinlauf erfüllt, „schnell“ ist die Sollzeit der Stufe.
import { defineKampagne } from '../../src/kit/mission.js'

const uhr = t => Math.floor(t / 60) + ':' + (t % 60).toFixed(2).padStart(5, '0')
const geschafft = (s, id) => s.ziele?.some(z => z.id === id && z.status === 'geschafft')

// Punkte: Ankunft 1000 · Zeit gegen par.zeit (in der Sollzeit 1000, doppelt so schnell 1500, doppelt so langsam 0)
// · sauber gefahren 400 (je Kontakt −100) · Zeitziel 300
function wertung(par) {
  return s => {
    if (!s.geschafft) return [{ name: 'Prüfung abgebrochen', wert: uhr(s.zeit), punkte: 0 }]
    return [
      { name: 'Im Ziel', wert: '', punkte: 1000 },
      { name: 'Zeit', wert: uhr(s.zeit) + (s.strafe ? ` (+${s.strafe} s)` : ''), punkte: Math.round(1000 * Math.min(1.5, Math.max(0, 2 - s.zeit / par))) },
      { name: 'Kontakte', wert: String(s.kontakte), punkte: Math.max(0, 400 - 100 * s.kontakte) },
      { name: 'Zeitziel', wert: geschafft(s, 'schnell') ? 'geschafft' : 'verpasst', punkte: geschafft(s, 'schnell') ? 300 : 0 },
    ]
  }
}

function pruefung({ id, name, ort, text, variant, zeit }) {
  return {
    id, name, ort, text,
    patch: { route: { variant } },
    // 3 Sterne: in der Sollzeit, höchstens ein Kontakt; 2 Sterne ab 60 %
    par: { zeit, punkte: 2600 },
    ziele: [
      { id: 'ziel', typ: 'erreichen', ort: 'ziel', parallel: true, text: 'Ins Ziel fahren' },
      { id: 'schnell', typ: 'zeit', sek: zeit, dann: 'erreichen', optional: true, parallel: true, text: 'Unter {zeit} ins Ziel' },
    ],
    wertung: wertung(zeit),
  }
}

export const kampagne = defineKampagne({
  titel: 'Pass 17',
  worte: {
    einheit: 'Prüfung', einheiten: 'Prüfungen', kopf: 'Wertungsprüfungen', besprechung: 'Streckeninfo',
    naechste: 'Nächste Prüfung', starten: 'Prüfung starten', stufen: ['Locker', 'Sportlich', 'Profi'],
  },
  missionen: [
    pruefung({
      id: 'kozji', name: 'Kozji Pass', ort: 'Schotter · Morgen', variant: 0, zeit: 130,
      text: 'Lose Steine, enge erste Kurve. Früh bremsen, am Scheitel aufs Gas – Kurve 6 geht voll.',
    }),
    pruefung({
      id: 'kehrenwand', name: 'Kehrenwand', ort: 'Asphalt · Bergauf', variant: 1, zeit: 125,
      text: 'Griffiger Asphalt und Haarnadeln bergauf. Wer zu spät bremst, fliegt in der Kehre ab.',
    }),
    pruefung({
      id: 'bijeli', name: 'Bijeli Vrh', ort: 'Schnee · Gipfel', variant: 2, zeit: 140,
      text: 'Kaum Haftung. Sanft lenken, Gas dosieren und das Heck mit Gegenlenken fangen.',
    }),
  ],
})
