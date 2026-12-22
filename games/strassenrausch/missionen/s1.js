// Mission 1 „Vorstoß“: drei Straßenabschnitte nacheinander räumen und zum Nordende durchbrechen. Der erste Abschnitt
// schaut weg (erster Schuss gehört dem Spieler), die hinteren erwarten ihn mit einem Schweren. Nach jedem Abschnitt
// gibt es Leben und Munition. Die Welt-Regler der Werkstatt wirken hier voll, darum ist der patch leer.
import { kampfstrasse, sperre } from '../../haeuserkampf/orte.js'
import { besetzen } from '../trupps.js'
import { COMBO } from './combo.js'

const LAGE = new WeakMap() // g → { str, gesetzt: Set }

function teil(g, k) {
  const t = LAGE.get(g).str.teile
  return t[Math.min(k, t.length - 1)]
}
function setze(g, M, k) {
  const L = LAGE.get(g),
    tag = 'a' + (k + 1)
  if (L.gesetzt.has(tag)) return
  L.gesetzt.add(tag)
  // Gibt es weniger als drei Abschnitte, bleibt der fehlende leer und gilt als geräumt
  if (k < L.str.teile.length) besetzen(g, M, teil(g, k), tag, { wach: k > 0 })
}
function abschnitt(k) {
  return (g, M) => {
    setze(g, M, k)
    if (k < 2) setze(g, M, k + 1) // der nächste Abschnitt steht schon, bevor man ihn sieht
    if (!M.lebend('a' + (k + 1))) return M.erfuelle('a' + (k + 1))
    if (k) {
      g.give('health', 30)
      g.give('ammo')
      M.nach(2.5, () => g.toast('Leben und Munition aufgefüllt', 1800))
    }
  }
}
const ziel = (k, extra) => ({
  id: 'a' + (k + 1),
  typ: 'ausschalten',
  tag: 'a' + (k + 1),
  ort: 'a' + (k + 1),
  marke: 'Abschnitt ' + (k + 1),
  text: ['Ersten', 'Zweiten', 'Dritten'][k] + ' Abschnitt räumen',
  ...extra,
})

export default {
  id: 's1',
  name: 'Vorstoß',
  ort: 'Längsstraße, Abend',
  text: 'Kämpf dich durch drei Straßenabschnitte bis zum Nordende. Verkette Abschüsse – jede dritte Combo-Stufe heilt.',
  patch: {},
  par: { zeit: 240, punkte: 2800 },
  schaltetFrei: ['waffe:mp', 'aufsatz:rotpunkt'],
  ziele: [
    COMBO,
    ziel(0, { parallel: true, checkpoint: true }),
    ziel(1, { checkpoint: true }),
    ziel(2),
    { id: 'ende', typ: 'erreichen', ort: 'ende', r: 4, marke: 'Nordende', text: 'Zum Nordende durchbrechen' },
  ],

  aufbau(g, M) {
    const str = kampfstrasse(g),
      { x, start } = str
    LAGE.set(g, { str, gesetzt: new Set() })
    // Betonsperren: zwei als erste Deckung am Start, bis zu zwei je Abschnitt
    sperre(g, x - 1.8, start.z - 2.4, 6)
    sperre(g, x + 2, start.z - 4, -8)
    for (const t of str.teile)
      for (const p of [0.3, 0.7]) sperre(g, x + (g.rnd() - 0.5) * 6, t.z1 - (t.z1 - t.z0) * p, (g.rnd() - 0.5) * 50)
    for (let k = 0; k < 3; k++) {
      const t = teil(g, k)
      M.ort('a' + (k + 1), [x, 1.1, (t.z0 + t.z1) / 2])
    }
    M.ort('ende', [str.nord.x, str.nord.z], 4)
    M.ring('ende')
    M.start(start)
    if (M.fortgesetzt) return // die Phase des aktiven Ziels stellt auf, was noch fehlt
    setze(g, M, 0)
    setze(g, M, 1)
    M.nach(4, () => g.toast('Abschüsse binnen 6 s verketten: Combo', 2800))
  },

  phase: { a1: abschnitt(0), a2: abschnitt(1), a3: abschnitt(2) },
}
