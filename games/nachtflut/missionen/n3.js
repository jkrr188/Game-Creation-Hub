// Mission 3 „Flucht“: im Nebel vom Mast zum Leuchtfeuer am Südufer, dort 45 Sekunden durchhalten, bis das Boot anlegt,
// dann in 20 Sekunden einsteigen. Die Wellen kommen alle 14 Sekunden und größer – der Mast schützt hier nicht mehr.
import { baueInsel, nimm, strom, wellen, FEUER, BOOT } from '../insel.js'

export default {
  id: 'n3',
  name: 'Flucht',
  ort: 'Südufer, Nacht und Nebel',
  text: 'Lauf zum Leuchtfeuer am Südufer, halte dort aus, bis das Boot anlegt, und spring an Bord, bevor es wieder ablegt.',
  patch: { world: { zeit: 'nacht', light: { fog: 0.8 } } },
  par: { zeit: 90, punkte: 2600 },
  ziele: [
    { id: 'feuer', typ: 'erreichen', ort: 'feuer', r: 3.5, checkpoint: true, marke: 'Leuchtfeuer', text: 'Zum Leuchtfeuer am Südufer' },
    { id: 'warten', typ: 'zeit', sek: 45, ort: 'ufer', marke: 'Leuchtfeuer', text: 'Durchhalten, bis das Boot anlegt' },
    { id: 'boot', typ: 'zeit', sek: 20, dann: 'erreichen', ort: 'boot', r: 3, marke: 'Boot', text: 'Ins Boot – es legt in 20 s ab' },
  ],

  aufbau(g, M) {
    baueInsel(g)
    for (let i = 0; i < 3; i++) nimm(g, i)
    strom(g, 3)
    M.ort('feuer', [FEUER.x, FEUER.z], 3.5)
    M.ort('ufer', [FEUER.x, FEUER.z - 2], 6)
    M.ort('boot', [BOOT.x, BOOT.z], 3)
    M.ring('ufer')
    M.ring('boot', '#6ff0bd')
    M.start({ x: 0, z: -3, yaw: 180 })
    wellen(g, M, { erste: 5, zusatz: 2, abstand: () => Math.min(14, g.spec.rules?.interval ?? 30) })
    if (!M.fortgesetzt) M.nach(1.5, () => g.toast('Das Boot kommt zum Leuchtfeuer. Lauf!', 2600))
  },

  phase: {
    warten(g) {
      g.give('ammo')
      g.give('health', 40)
    },
    boot(g) {
      g.toast('Das Boot ist da – rein!', 2200)
    },
  },
}
