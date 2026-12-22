// Nachtflut – eine Funkinsel, drei Einsätze und ein Signal, das die Toten anlockt. Kampagne in kampagne.js (Missionen in
// missionen/, Insel und Wellen in insel.js). Importe über den Spielordner, damit auch Studio-Kopien sie finden.
// Laufzeit 'foot' (docs/kit-api.md §3 Zu Fuß), Rezept docs/rezepte/kampagne.md.
import { defineGame } from '../../src/kit/spec.js'
import { footSetup } from '../../src/kit/foot/data.js'
import { starteEinsatz } from '../../src/kit/foot/einsatz.js'
import { kampagne } from '../nachtflut/kampagne.js'
import { insel } from '../nachtflut/insel.js'

const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'schrotflinte', 'granate'] })
const WELT = 'Gilt in Einsatz 1 – die anderen spielen nachts'

export default defineGame({
  ...base,
  title: 'Nachtflut',
  style: 'realistic',
  quality: 'high',
  pitch:
    'Drei Einsätze auf der Funkinsel: Batterien bergen, den Notruf senden und halten, dann mit dem Boot fliehen, bevor die Flut der Infizierten dich erreicht.',
  graphics: { preset: 'shooter' },
  musik: 'einsatz',
  player: { ...base.player, spawn: [0, 7], yaw: 0, hp: 140, regen: 2, regenDelay: 8 },
  enemies: { ...base.enemies, infected: true, speed: 2.45, damage: 14, hp: 70, drop: 0.25 },
  // count = erste Welle, interval = Sekunden zwischen den Wellen, radius = Abstand der Schuppen zum Mast, trees = Bäume am Ufer
  rules: { mode: 'free', count: 4, interval: 30, radius: 22, trees: 36 },
  world: {
    island: true,
    size: 74,
    walls: false,
    squad: 'infected',
    seed: 7,
    zeit: 'abend',
    ground: { texture: 'lib:gras_wild', tile: 3 },
  },
  kampagne,
  // Soll-Bildrate je Grafikstufe; gemessen wird in der App mit dem Knopf „Probespiel“ (Reiter System)
  leistung: { low: 60, medium: 60, high: 90, ultra: 60 },
  tune: [
    ...base.tune.filter((r) => ['Waffe', 'Aufsätze'].includes(r.group)),
    {
      group: 'Insel',
      key: 'world.zeit',
      label: 'Licht',
      type: 'choice',
      options: [
        ['tag', 'Tag'],
        ['abend', 'Abend'],
        ['nacht', 'Nacht'],
      ],
      restart: true,
      hint: WELT,
    },
    { group: 'Insel', key: 'rules.count', label: 'Erste Welle', min: 2, max: 10, step: 1, hint: 'Infizierte in der ersten Welle, jede weitere bringt zwei mehr' },
    { group: 'Insel', key: 'rules.interval', label: 'Wellenabstand', min: 15, max: 60, step: 5, unit: 's' },
    { group: 'Infizierte', key: 'enemies.speed', label: 'Tempo', min: 1, max: 5, step: 0.1 },
    { group: 'Infizierte', key: 'enemies.damage', label: 'Schaden', min: 5, max: 40, step: 1 },
    { group: 'Spieler', key: 'player.hp', label: 'Leben', min: 30, max: 400, step: 10, restart: true },
  ],
  keys: [...base.keys, ['E', 'benutzen (halten)'], ['F', 'Fotomodus']],
  on: {
    // zustand = Rückgabe von saveRun (Neuladen, „Ab Checkpoint“). Ohne Kampagnen-Mission im Spec (Doku-Test) passiert nichts.
    start(g, zustand) {
      g.einsatz = starteEinsatz(g, kampagne, { zustand })
      // Wellenzählung nach dem Neuladen fortsetzen, wenn der Einsatz am Zwischenstand weitergeht
      const I = g.einsatz && insel(g)
      if (I && g.einsatz.zustand().checkpoint && Number.isFinite(zustand?.welle)) I.welle = Math.max(0, Math.min(12, zustand.welle))
    },
    // Spielstand = Einsatz (Ziele, Zwischenstand) + die Welle der Insel
    saveRun: (g) => {
      const z = g?.einsatz?.zustand()
      return z && { ...z, welle: insel(g)?.welle ?? 0 }
    },
  },
})
