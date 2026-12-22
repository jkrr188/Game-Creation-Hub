// Mission 2 „Funkmast“: nachts den Notruf senden (E 4 s am Mast halten, ein Biss bricht ab) und dann 75 Sekunden am
// Mast durchhalten (9 m, höchstens 8 s am Stück draußen). Der Mast hat vollen Strom: sein Impuls trifft alles in der
// Nähe. Während des Haltens kommen die Wellen alle 16 Sekunden. Nebenziel: alle Läufer erledigen.
import { baueInsel, nimm, strom, wellen, insel, MAST } from '../insel.js'

const LAGE = new WeakMap() // g → { druck }

export default {
  id: 'n2',
  name: 'Funkmast',
  ort: 'Funkinsel, Nacht',
  text: 'Sende den Notruf vom Funkmast und halte die Stellung, bis die Antwort kommt. Der Mast schützt dich – bleib in seiner Nähe.',
  patch: { world: { zeit: 'nacht' } },
  par: { zeit: 110, punkte: 2600 },
  ziele: [
    {
      id: 'funk',
      typ: 'benutzen',
      ort: 'mast',
      dauer: 4,
      abbruchBeiTreffer: true,
      checkpoint: true,
      marke: 'Funkmast',
      text: 'Notruf senden (E halten)',
    },
    {
      id: 'halten',
      typ: 'halten',
      ort: 'stellung',
      r: 9,
      dauer: 75,
      maxDraussen: 8,
      parallel: true,
      marke: 'Stellung',
      text: 'Am Mast durchhalten',
    },
    { id: 'laeufer', typ: 'ausschalten', tag: 'laeufer', optional: true, parallel: true, text: 'Nebenziel: alle Läufer erledigen' },
  ],

  aufbau(g, M) {
    baueInsel(g)
    for (let i = 0; i < 3; i++) nimm(g, i) // die Batterien stecken schon im Mast (Mission 1)
    strom(g, 3)
    const L = { druck: false }
    LAGE.set(g, L)
    M.ort('mast', [MAST.x, MAST.z], 2.8)
    M.ort('stellung', [MAST.x, MAST.z], 9)
    M.ring('stellung')
    M.start({ x: 0, z: 6, yaw: 0 })
    const takt = g.spec.rules?.interval ?? 30
    wellen(g, M, { erste: M.fortgesetzt ? 6 : 14, zusatz: 1, abstand: () => (L.druck ? Math.min(16, takt) : takt) })
    if (!M.fortgesetzt) M.nach(2, () => g.toast('Notruf senden, bevor die erste Welle da ist', 2600))
  },

  phase: {
    halten(g) {
      LAGE.get(g).druck = true
      g.give('ammo')
      g.toast('Notruf gesendet – halte durch!', 2200)
      insel(g).impuls = 0 // der Mast zeigt sofort, wie weit er schützt
    },
  },
}
