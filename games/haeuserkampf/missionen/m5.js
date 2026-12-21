// Mission 5 „Drei Offiziere“ – Grundfassung: anderer Stadtteil bei Tag, einen Offizier mit Leibwache vor seinem Haus ausschalten.
import { haus, kreuzung, kampfstrasse, posten } from '../orte.js'

export default {
  id: 'm5',
  name: 'Drei Offiziere',
  ort: 'Viertel bei Tag',
  text: 'Ein Offizier steht mit seiner Leibwache vor seinem Quartier. Schalte ihn aus.',
  patch: { world: { zeit: 'tag', viertel: { seed: 12 } } },
  par: { zeit: 300, punkte: 2600 },
  schaltetFrei: ['waffe:scharfschuetze', 'aufsatz:laser'],
  ziele: [{ id: 'offizier', typ: 'ausschalten', tag: 'offizier', text: 'Offizier und Leibwache ausschalten' }],
  aufbau(g, M) {
    const h = haus(g, { n: 0 }),
      um = h ? h.vor : kreuzung(g, 1)
    M.start(kampfstrasse(g).start)
    posten(g, M, { um, n: 3, tag: 'offizier', radius: 4, typ: (i) => (i === 0 ? 'schwer' : 'soldat') })
  },
}
