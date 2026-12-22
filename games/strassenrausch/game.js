// Straßenrausch: die Straßenschlacht aus Häuserkampf als Arcade-Fassung (street(true) in games/haeuserkampf/strasse.js):
// Combo-Punkte, mehr Leben, schnellere Gegner. Importe über den Spielordner, damit auch Studio-Kopien sie finden.
import { street } from '../haeuserkampf/game.js'

const spiel = street(true)

export default {
  ...spiel,
  pitch: 'Kämpf eine Straße in drei Abschnitten frei: Verkette Abschüsse binnen 6 Sekunden für Combo-Punkte und Heilung.',
  // Ego-Shooter: höchstens 19 Regler in 5 Gruppen – die Nässe gibt die Tageszeit schon mit vor
  tune: spiel.tune.filter((t) => t.key !== 'world.nass'),
}
