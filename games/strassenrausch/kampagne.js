// Kampagne Straßenrausch: drei Einsätze auf der Straße, schnell und laut. Jede Mission steht in missionen/sN.js;
// die Reihenfolge hier ist die Freischalt-Kette. Nebenziel überall: eine Combo ×5 (missionen/combo.js).
import { defineKampagne } from '../../src/kit/mission.js'
import s1 from './missionen/s1.js'
import s2 from './missionen/s2.js'
import s3 from './missionen/s3.js'

export const kampagne = defineKampagne({
  titel: 'Straßenrausch',
  startFrei: ['waffe:gewehr', 'waffe:schrotflinte', 'waffe:pistole', 'waffe:granate', 'aufsatz:griff'],
  sterneFrei: [{ ab: 6, keys: ['aufsatz:schnellmagazin'] }],
  missionen: [s1, s2, s3],
})
