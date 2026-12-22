// Kampagne Häuserkampf: sechs Einsätze erzählen, wie die Kesselwehr das Kesselviertel vom KORDON zurückholt, der
// Sonderpolizei des Direktorats (alles erfunden). Jede Mission steht in missionen/mN.js und beschreibt sich
// selbst (Ziele, Welt-Patch, Aufbau); die Reihenfolge hier ist die Freischalt-Kette. Geprüft von defineKampagne.
import { defineKampagne } from '../../src/kit/mission.js'
import m1 from './missionen/m1.js'
import m2 from './missionen/m2.js'
import m3 from './missionen/m3.js'
import m4 from './missionen/m4.js'
import m5 from './missionen/m5.js'
import m6 from './missionen/m6.js'

export const kampagne = defineKampagne({
  titel: 'Häuserkampf',
  startFrei: ['waffe:gewehr', 'waffe:pistole', 'waffe:granate', 'aufsatz:griff'],
  sterneFrei: [
    { ab: 9, keys: ['aufsatz:schnellmagazin'] },
    { ab: 14, keys: ['aufsatz:panzermunition'] },
  ],
  missionen: [m1, m2, m3, m4, m5, m6],
})
