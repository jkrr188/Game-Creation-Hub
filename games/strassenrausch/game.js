// Straßenrausch: die Straßenschlacht aus Häuserkampf als Arcade-Kampagne in drei Einsätzen (street(true, { kampagne })
// in games/haeuserkampf/strasse.js): Combo-Punkte, mehr Leben, schnellere Gegner. Missionen in kampagne.js + missionen/.
// Importe über den Spielordner, damit auch Studio-Kopien (games/studio-…/game.js) sie finden.
import { street } from '../haeuserkampf/game.js'
import { kampagne } from '../strassenrausch/kampagne.js'

const spiel = street(true, { kampagne })
const WELT = 'Gilt in Einsatz 1 – die anderen bringen Tageszeit und Stadtteil selbst mit'

export default {
  ...spiel,
  pitch: 'Drei Einsätze auf der Straße: Verkette Abschüsse binnen 6 Sekunden zu Combos, die heilen, und hol dir drei Sterne.',
  // Ego-Shooter: höchstens 19 Regler in 5 Gruppen – die Nässe bringen die Einsätze selbst mit
  tune: spiel.tune
    .filter((t) => t.key !== 'world.nass')
    .map((t) => (t.group === 'Welt' ? { ...t, hint: (t.hint ? t.hint + '. ' : '') + WELT } : t)),
}
