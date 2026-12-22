// Kampagne Nachtflut: drei Einsätze auf der Funkinsel – Batterien bergen, Notruf senden und halten, flüchten.
// Jede Mission steht in missionen/nN.js, die Insel (Mast, Schuppen, Boot, Wellen) in insel.js.
import { defineKampagne } from '../../src/kit/mission.js'
import n1 from './missionen/n1.js'
import n2 from './missionen/n2.js'
import n3 from './missionen/n3.js'

export const kampagne = defineKampagne({
  titel: 'Nachtflut',
  startFrei: [
    'waffe:gewehr',
    'waffe:pistole',
    'waffe:schrotflinte',
    'waffe:granate',
    'aufsatz:griff',
    'aufsatz:zielfernrohr',
    'aufsatz:schalldaempfer',
  ],
  missionen: [n1, n2, n3],
})
