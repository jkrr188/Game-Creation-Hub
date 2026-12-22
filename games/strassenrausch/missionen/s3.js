// Mission 3 „Gegenangriff“: bei Tag und Regen in einem anderen Stadtteil zur ersten Kreuzung vorrücken, den
// Gegenangriff binnen 2:30 zerschlagen (zwei Trupps, der zweite mit zwei Schweren, sobald vom ersten nur noch zwei
// stehen) und dann in 45 Sekunden zur Abholung am Nordende. Auf dem Weg lauert ein Nachzügler-Trupp.
import { kampfstrasse, sperre } from '../../haeuserkampf/orte.js'
import { angriff } from '../trupps.js'
import { COMBO } from './combo.js'

const LAGE = new WeakMap() // g → { kreuz, zweite, aktiv }

export default {
  id: 's3',
  name: 'Gegenangriff',
  ort: 'Anderer Stadtteil, Regen',
  text: 'Rück zur Kreuzung vor, zerschlag den Gegenangriff in zweieinhalb Minuten und erreich die Abholung, bevor sie abfährt.',
  patch: { world: { zeit: 'tag', nass: 0.55, viertel: { seed: 12 } } },
  par: { zeit: 200, punkte: 2800 },
  schaltetFrei: ['waffe:raketenwerfer', 'waffe:dmr'],
  ziele: [
    COMBO,
    { id: 'vor', typ: 'erreichen', ort: 'kreuzung', r: 6, parallel: true, marke: 'Kreuzung', text: 'Zur Kreuzung vorrücken' },
    { id: 'konter', typ: 'ausschalten', tag: 'konter', frist: 150, checkpoint: true, text: 'Gegenangriff zerschlagen' },
    { id: 'abholung', typ: 'zeit', sek: 45, dann: 'erreichen', ort: 'abholung', r: 5, marke: 'Abholung', text: 'In 45 s zur Abholung' },
  ],

  aufbau(g, M) {
    const str = kampfstrasse(g),
      { x, start } = str,
      t0 = str.teile[0]
    const kreuz = { x, z: t0.z0 - str.halb }
    LAGE.set(g, { kreuz, zweite: false, aktiv: false })
    // Deckung an der Kreuzung und auf dem Weg nach Norden
    sperre(g, x - 2.2, kreuz.z + 5, 10)
    sperre(g, x + 2.4, kreuz.z + 3, -12)
    for (const t of str.teile.slice(1)) sperre(g, x + (g.rnd() - 0.5) * 6, (t.z0 + t.z1) / 2, (g.rnd() - 0.5) * 40)
    M.ort('kreuzung', [kreuz.x, kreuz.z], 6)
    M.ort('abholung', [str.nord.x, str.nord.z], 5)
    M.ring('kreuzung')
    M.ring('abholung', '#6ff0bd')
    M.start(start)
    // Zweiter Trupp, sobald vom ersten nur noch zwei stehen – so reißt der Druck nicht ab
    g.on('step', () => {
      const L = LAGE.get(g)
      if (!L.aktiv || L.zweite || g.ergebnis || M.lebend('konter') > 2) return
      L.zweite = true
      angriff(g, M, kreuz, 5, 'konter', { schwere: 2 })
      g.toast('Zweiter Trupp – zwei Schwere!', 2400)
    })
  },

  phase: {
    konter(g, M) {
      const L = LAGE.get(g)
      angriff(g, M, L.kreuz, 5, 'konter')
      L.aktiv = true
      g.give('ammo')
      M.nach(0.5, () => g.toast('Gegenangriff aus den Seitenstraßen!', 2400))
      if (!M.lebend('konter')) M.erfuelle('konter') // kein Platz für einen Trupp gefunden
    },
    abholung(g, M) {
      const L = LAGE.get(g),
        str = kampfstrasse(g)
      g.give('health', 50)
      // Nachzügler auf halbem Weg nach Norden
      angriff(g, M, { x: L.kreuz.x, z: (L.kreuz.z + str.nord.z) / 2 }, 3, 'nachzug')
      M.nach(1, () => g.toast('Die Abholung wartet nicht – lauf!', 2200))
    },
  },
}
