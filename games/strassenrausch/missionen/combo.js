// Nebenziel jeder Straßenrausch-Mission: eine Combo ×5. Erfüllt wird es in rausch() (games/haeuserkampf/strasse.js),
// sobald fünf Abschüsse binnen je 6 Sekunden aufeinander folgen. Steht vorn und läuft parallel zum ersten Ziel.
export const COMBO = {
  id: 'combo',
  typ: 'sammeln',
  tag: 'combo',
  optional: true,
  parallel: true,
  text: 'Nebenziel: Combo ×5',
}
