// Mission 3 „Zünder“ – Grundfassung: anderer Stadtteil bei Tag und Regen, die Verteidiger auf der Straße ausschalten.
import { kampfstrasse, posten } from '../orte.js'

export default {
  id: 'm3',
  name: 'Zünder',
  ort: 'Tag, nasse Straßen',
  text: 'Die Straße ist vermint und verteidigt. Schalte die Verteidiger aus.',
  patch: { world: { zeit: 'tag', nass: 0.6, viertel: { seed: 7 } } },
  par: { zeit: 210, punkte: 2600 },
  schaltetFrei: ['waffe:dmr', 'aufsatz:zielfernrohr'],
  ziele: [{ id: 'verteidiger', typ: 'ausschalten', tag: 'verteidiger', text: 'Verteidiger ausschalten' }],
  aufbau(g, M) {
    const str = kampfstrasse(g),
      t = str.teile[Math.min(1, str.teile.length - 1)]
    M.start(str.start)
    posten(g, M, {
      um: { x: str.x, z: (t.z0 + t.z1) / 2 },
      n: 5,
      tag: 'verteidiger',
      radius: 5,
      typ: (i) => (i === 3 ? 'sturm' : 'soldat'),
    })
  },
}
