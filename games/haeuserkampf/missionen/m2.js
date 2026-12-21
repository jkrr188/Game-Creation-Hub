// Mission 2 „Hausbesuch“ – Grundfassung: Nacht im Viertel, die Wachen vor dem besetzten Haus ausschalten.
import { haus, kreuzung, kampfstrasse, posten } from '../orte.js'

export default {
  id: 'm2',
  name: 'Hausbesuch',
  ort: 'Viertel bei Nacht',
  text: 'Das besetzte Haus wird bewacht. Schalte die Wachen vor der Haustür aus.',
  patch: { world: { zeit: 'nacht' } },
  par: { zeit: 300, punkte: 2600 },
  schaltetFrei: ['waffe:schrotflinte', 'aufsatz:schalldaempfer'],
  ziele: [{ id: 'wachen', typ: 'ausschalten', tag: 'wachen', text: 'Wachen am Haus ausschalten' }],
  aufbau(g, M) {
    const h = haus(g, { etagen: 2 }),
      um = h ? h.vor : kreuzung(g, 0)
    M.start(kampfstrasse(g).start)
    posten(g, M, { um, n: 5, tag: 'wachen', radius: 4, typ: (i) => (i === 2 ? 'sturm' : 'soldat') })
  },
}
