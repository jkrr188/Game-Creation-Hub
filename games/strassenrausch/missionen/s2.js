// Mission 2 „Kreuzung halten“: nachts die zentrale Kreuzung 90 Sekunden halten (13 m, höchstens 10 s am Stück draußen),
// drei Wellen aus den Seitenstraßen, die letzte mit einem Schweren. Danach die letzten Angreifer ausschalten.
// Vier Betonsperren um die Mitte; zu jeder Welle gibt es Munition.
import { kreuzung, sperre, frei } from '../../haeuserkampf/orte.js'
import { angriff } from '../trupps.js'
import { COMBO } from './combo.js'

const RADIUS = 13
const WELLEN = [
  { ab: 8, n: 4, schwere: 0, text: 'Erste Welle!' },
  { ab: 36, n: 4, schwere: 0, text: 'Zweite Welle – sie kommen von den Seiten' },
  { ab: 64, n: 5, schwere: 1, text: 'Letzte Welle – mit Schwerem!' },
]

export default {
  id: 's2',
  name: 'Kreuzung halten',
  ort: 'Kreuzung, Nacht',
  text: 'Halte die zentrale Kreuzung 90 Sekunden gegen drei Wellen. Wer länger als zehn Sekunden draußen ist, verliert die Stellung.',
  patch: { world: { zeit: 'nacht' } },
  par: { zeit: 120, punkte: 2600 },
  schaltetFrei: ['waffe:mg', 'aufsatz:erweitertes_magazin'],
  ziele: [
    COMBO,
    {
      id: 'halten',
      typ: 'halten',
      ort: 'kreuzung',
      r: RADIUS,
      dauer: 90,
      maxDraussen: 10,
      parallel: true,
      marke: 'Stellung',
      text: 'Kreuzung 90 s halten',
    },
    { id: 'rest', typ: 'ausschalten', tag: 'welle', text: 'Letzte Angreifer ausschalten' },
  ],

  aufbau(g, M) {
    const k = kreuzung(g, 0)
    M.ort('kreuzung', [k.x, 0.1, k.z], RADIUS)
    M.ring('kreuzung')
    for (const [dx, dz, yaw] of [
      [0, -4.6, 0],
      [0, 4.6, 0],
      [-4.6, 0, 90],
      [4.6, 0, 90],
    ])
      for (const f of [1, 1.45, 0.6, 1.9]) if (sperre(g, k.x + dx * f, k.z + dz * f, yaw)) break
    let sx = k.x
    for (const dx of [0, -2.5, 2.5, -4.5, 4.5]) {
      sx = k.x + dx
      if (frei(g, sx, k.z + 7, 0.8)) break
    }
    M.start({ x: sx, z: k.z + 7, yaw: 0 })
    WELLEN.forEach((w) =>
      M.nach(w.ab, () => {
        angriff(g, M, k, w.n, 'welle', { schwere: w.schwere })
        g.give('ammo')
        g.toast(w.text, 2400)
      }),
    )
    M.nach(3, () => g.toast('Angriff in wenigen Sekunden – rein in die Stellung', 2400))
  },

  phase: {
    // Alle schon erledigt, wenn die Zeit um ist: dann gibt es nichts mehr auszuschalten
    rest(g, M) {
      if (!M.lebend('welle')) M.erfuelle('rest')
    },
  },
}
