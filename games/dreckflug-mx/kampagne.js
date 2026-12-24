// Karriere: sechs Events auf drei Strecken. frei: true = von Anfang an offen, damit Lawine und K.O. sofort spielbar sind;
// Waldkessel und Geisterjagd gehen auf, sobald das Event davor geschafft ist.
// Event 1 ist das normale Rennen ohne Patch: Regler „Gegner“ und „Runden“ wirken dort, in der Grube und im Waldkessel direkt.
// Der Hub bindet die Events über src/kit/lauf-kampagne.js: Uhr = Rennzeit, 'perfekt' = perfekte Landungen.
// race.modus: 'ko' | 'geist' | 'lawine' (src/kit/moto/modi.js)
import { defineKampagne } from '../../src/kit/mission.js'
import { ROTE_GRUBE, WALDKESSEL } from '../dreckflug-mx/strecken.js'

const uhr = t => Math.floor(t / 60) + ':' + (t % 60).toFixed(1).padStart(4, '0')
const geschafft = (s, id) => s.ziele?.some(z => z.id === id && z.status === 'geschafft')
const landungen = (s, max) => ({ name: 'Perfekte Landungen', wert: String(s.perfekt), punkte: Math.min(max, s.perfekt) * 60 })
const zeitPunkte = (zeit, par) => Math.round(800 * Math.min(1.4, Math.max(0, 2 - zeit / par)))
const PLATZ = [1200, 850, 600, 400, 250, 150]

const ZIEL = text => ({ id: 'ziel', typ: 'erreichen', ort: 'ziel', parallel: true, text })
const SCHNELL = (sek, wohin = 'ins Ziel') => ({ id: 'schnell', typ: 'zeit', sek, dann: 'erreichen', optional: true, parallel: true, text: `Unter {zeit} ${wohin}` })
const PERFEKT = anzahl => ({ id: 'perfekt', typ: 'sammeln', tag: 'perfekt', anzahl, optional: true, parallel: true, text: `${anzahl} perfekte Landungen` })

const zeitZeile = s => ({ name: 'Zeitziel', wert: geschafft(s, 'schnell') ? 'geschafft' : 'verpasst', punkte: geschafft(s, 'schnell') ? 300 : 0 })

// Drei Sterne im Rennen: Sieg oder Platz 2 in guter Zeit mit einigen perfekten Landungen
const rennen = ({ zeit, ...m }) => ({
  ...m, par: { zeit, punkte: 2600 },
  ziele: [ZIEL('Alle Runden zu Ende fahren'), SCHNELL(zeit), PERFEKT(8)],
  wertung: s => s.geschafft ? [
    { name: 'Platz', wert: `${s.platz}. von ${s.gesamt}`, punkte: PLATZ[s.platz - 1] ?? 100 },
    { name: 'Zeit', wert: uhr(s.zeit), punkte: zeitPunkte(s.zeit, zeit) },
    landungen(s, 10), zeitZeile(s),
  ] : [{ name: 'Rennen abgebrochen', wert: uhr(s.zeit), punkte: 0 }],
})

export const kampagne = defineKampagne({
  titel: 'MX & Trackbuilding',
  worte: {
    einheit: 'Event', einheiten: 'Zu den Events', kopf: 'Karriere', besprechung: 'Streckeninfo',
    naechste: 'Nächstes Event', starten: 'Rennen', stufen: ['Rookie', 'Amateur', 'Profi'],
  },
  missionen: [
    rennen({
      id: 'gipfel', name: 'Gipfelrunde', ort: 'Alpen', zeit: 230, patch: {},
      text: 'Vier Gegner. Vom Wiesental hoch in den Schnee und zurück. Perfekte Landungen geben Schub und füllen den Flow.',
    }),
    rennen({
      id: 'grube', name: 'Rote Grube', ort: 'Lehm · Abend', zeit: 240, patch: ROTE_GRUBE, frei: true,
      text: 'Enge Anlieger und kurze Sprünge im Takt. Hier gewinnt Rhythmus, nicht Vollgas.',
    }),
    {
      id: 'lawine', name: 'Lawine', ort: 'Alpen · Gipfel', frei: true,
      text: 'Der Hang hinter dir bricht ab. Vom Gipfelplateau bis ins Tal – ein Sturz zu viel, und der Schnee hat dich.',
      patch: { race: { modus: 'lawine' } },
      par: { zeit: 48, punkte: 2100 },
      ziele: [ZIEL('Ins Tal entkommen'), PERFEKT(3)],
      wertung: s => s.geschafft ? [
        { name: 'Entkommen', wert: uhr(s.zeit), punkte: 1200 },
        { name: 'Knappster Abstand', wert: Math.round(s.knapp) + ' m', punkte: Math.round(Math.min(60, Math.max(0, s.knapp)) * 8) },
        landungen(s, 6), { name: 'Flow', wert: Math.round(s.flowMax * 100) + ' %', punkte: Math.round(s.flowMax * 300) },
      ] : [{ name: 'Verschüttet nach', wert: uhr(s.zeit), punkte: 0 }],
    },
    {
      id: 'ko', name: 'K.O. in der Grube', ort: 'Lehm · Abend', frei: true,
      text: 'Wer eine Runde als Letzter beendet, ist raus. Halte dich vor mindestens einem Gegner, bis nur du übrig bist.',
      patch: { ...ROTE_GRUBE, race: { modus: 'ko' } },
      par: { zeit: 320, punkte: 2200 },
      ziele: [ZIEL('Als Letzter übrig bleiben'), PERFEKT(8)],
      wertung: s => s.geschafft ? [
        { name: 'Alle ausgeschieden', wert: '', punkte: 1500 }, landungen(s, 14), { name: 'Flow', wert: Math.round(s.flowMax * 100) + ' %', punkte: Math.round(s.flowMax * 300) },
      ] : [{ name: 'Durchgehalten', wert: `Runde ${s.runde}`, punkte: 150 * Math.max(0, s.runde - 1) }],
    },
    rennen({
      id: 'wald', name: 'Waldkessel', ort: 'Nasser Wald', zeit: 230, patch: WALDKESSEL,
      text: 'Wellen, Step-ups und Pfützen unter hohen Fichten. Im Dunst siehst du den Absprung spät.',
    }),
    {
      id: 'geist', name: 'Geisterjagd', ort: 'Nasser Wald',
      text: 'Eine Runde allein gegen die Uhr. Deine beste Fahrt fährt beim nächsten Versuch als Geist mit.',
      patch: { ...WALDKESSEL, race: { modus: 'geist' } },
      par: { zeit: 82, punkte: 2100 },
      ziele: [ZIEL('Die Runde beenden'), SCHNELL(82), PERFEKT(4)],
      wertung: s => s.geschafft ? [
        { name: 'Runde beendet', wert: '', punkte: 600 },
        { name: 'Zeit', wert: uhr(s.zeit), punkte: zeitPunkte(s.zeit, 82) },
        // erste Fahrt: es gibt noch keinen Geist, sie legt ihn erst an
        { name: 'Gegen deinen Geist', wert: s.geist == null ? 'erste Fahrt' : `${s.geist < 0 ? '−' : '+'}${Math.abs(s.geist).toFixed(1)} s`, punkte: s.geist != null && s.geist < 0 ? 300 : 0 },
        landungen(s, 6), zeitZeile(s),
      ] : [{ name: 'Fahrt abgebrochen', wert: uhr(s.zeit), punkte: 0 }],
    },
  ],
})
