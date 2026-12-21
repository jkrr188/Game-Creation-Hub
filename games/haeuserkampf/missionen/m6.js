// Mission 6 „Letzter Wagen“ – Grundfassung: Nacht, Regen, viele Autos; den Sperrtrupp am Nordrand ausschalten.
import { rand, posten } from '../orte.js'

export default {
  id: 'm6',
  name: 'Letzter Wagen',
  ort: 'Nacht und Regen',
  text: 'Am Nordrand wartet ein Sperrtrupp. Schlag dich von Süden durch und schalte ihn aus.',
  patch: { world: { zeit: 'nacht', nass: 0.8, viertel: { autos: 1 } } },
  par: { zeit: 270, punkte: 2600 },
  schaltetFrei: ['waffe:raketenwerfer', 'aufsatz:muendungsbremse'],
  ziele: [{ id: 'sperrtrupp', typ: 'ausschalten', tag: 'sperrtrupp', text: 'Sperrtrupp am Nordrand ausschalten' }],
  aufbau(g, M) {
    M.start(rand(g, 'sued'))
    posten(g, M, {
      um: rand(g, 'nord'),
      n: 6,
      tag: 'sperrtrupp',
      radius: 4,
      typ: (i) => (i === 0 ? 'schwer' : i % 3 === 2 ? 'sturm' : 'soldat'),
    })
  },
}
