// Mission 1 „Batterien“: drei Batterien aus den Schuppen am Ufer holen (Reihenfolge frei, jede ein Zwischenstand) und am
// Funkmast einsetzen (E halten, ein Biss bricht ab). Ab der sechsten Sekunde kommen Wellen vom Ufer, im Takt des Reglers
// „Wellenabstand“. Die Welt-Regler der Werkstatt wirken hier voll, darum ist der patch leer.
import { baueInsel, nimm, wellen, MAST } from '../insel.js'

const BATTERIEN = ['b1', 'b2', 'b3']
const batterie = (i) => ({
  id: BATTERIEN[i],
  typ: 'erreichen',
  ort: BATTERIEN[i],
  r: 2.4,
  parallel: true,
  checkpoint: true,
  marke: 'Batterie ' + (i + 1),
  text: `Batterie ${i + 1} bergen`,
})

export default {
  id: 'n1',
  name: 'Batterien',
  ort: 'Funkinsel, Abend',
  text: 'Hol die drei Batterien aus den Schuppen am Ufer und setz sie am Funkmast ein. Die Frequenz lockt die Infizierten an.',
  patch: {},
  par: { zeit: 150, punkte: 2600 },
  ziele: [
    batterie(0),
    batterie(1),
    batterie(2),
    {
      id: 'einsetzen',
      typ: 'benutzen',
      ort: 'mast',
      dauer: 3,
      abbruchBeiTreffer: true,
      marke: 'Funkmast',
      text: 'Batterien am Mast einsetzen (E halten)',
    },
  ],

  aufbau(g, M) {
    const I = baueInsel(g)
    I.sites.forEach((s, i) => M.ort(BATTERIEN[i], [s.x, s.z], 2.4))
    M.ort('mast', [MAST.x, MAST.z], 2.8)
    M.start({ x: 0, z: 7, yaw: 0 })
    wellen(g, M, { erste: 6 })
    // Geborgene Batterien verschwinden aus dem Schuppen – auch die aus einem Zwischenstand (dann ohne Meldung)
    let takt = 0,
      erst = true
    g.on('step', (dt) => {
      if ((takt -= dt) > 0) return
      takt = 0.2
      const ziele = g.einsatz?.mission?.ziele()
      if (!ziele) return
      let n = 0
      ziele.forEach((z, i) => {
        if (i > 2 || z.status !== 'geschafft') return
        n++
        if (I.sites[i].cell) {
          nimm(g, i)
          if (!erst && n < 3) g.toast(`Batterie gesichert · ${n}/3`, 2000) // nach der dritten zeigt das neue Ziel den Weg
        }
      })
      erst = false
    })
    if (!M.fortgesetzt) M.nach(1.5, () => g.toast('Die Frequenz lockt sie an. Hol die Batterien!', 3000))
  },
}
