// Mission 4 „Kreuzung halten“ – Grundfassung: Abend mit dichtem Dunst, den Trupp an der zentralen Kreuzung ausschalten.
import { kreuzung, kampfstrasse, posten } from '../orte.js'

export default {
  id: 'm4',
  name: 'Kreuzung halten',
  ort: 'Abend im Dunst',
  text: 'Ein Trupp hält die zentrale Kreuzung. Schalte ihn aus.',
  patch: { world: { zeit: 'abend', light: { fog: 0.8 } } },
  par: { zeit: 180, punkte: 2400 },
  schaltetFrei: ['waffe:mg', 'aufsatz:erweitertes_magazin'],
  ziele: [{ id: 'trupp', typ: 'ausschalten', tag: 'trupp', text: 'Trupp an der Kreuzung ausschalten' }],
  aufbau(g, M) {
    M.start(kampfstrasse(g).start)
    posten(g, M, {
      um: kreuzung(g, 0),
      n: 6,
      tag: 'trupp',
      radius: 6,
      typ: (i) => (i === 0 ? 'schwer' : i === 3 ? 'sturm' : 'soldat'),
    })
  },
}
