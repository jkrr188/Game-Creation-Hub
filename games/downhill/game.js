import { kampagne } from '../downhill/kampagne.js'

export default {
  title: 'Falllinie',
  pitch: 'Drei Abfahrten durch den Wald. Pedaliere durchs Tor, spring an der Kuppe ab und lande im Gefälle für Airtime-Punkte.',
  runtime: 'trail',
  style: 'realistic',
  quality: 'high',
  camera: ['chase', 'topdown'],
  world: { seed: 17 },
  // route bleibt wie früher: aus seed + route entsteht der Schlüssel der Bestzeit (alte Zeiten gehen sonst verloren)
  route: { bike: true, length: 1200, max: 23, width: 2.7, grip: 5, variant: 0 },
  // Fahrgefühl (live): antritt = Pedalkraft (m/s²), sprung = Absprung (m/s), bremse = Bremskraft (m/s²)
  fahrt: { antritt: 5, sprung: 4, bremse: 19 },
  kampagne,
  touchLabels: ['Sprung', '', '↺'],
  keys: [
    ['W / S · Pad RT / LT', 'Tempo / Bremse'],
    ['A / D · Stick', 'Lenken'],
    ['Leertaste · Pad A', 'Absprung'],
    ['C', 'Kamera'],
    ['R', 'Zurücksetzen +2 s'],
  ],
  tune: [
    { group: 'Fahrt', key: 'route.max', label: 'Tempo (m/s)', min: 15, max: 50, step: 1 },
    { group: 'Fahrt', key: 'fahrt.antritt', label: 'Antritt', min: 3, max: 9, step: 0.5, hint: 'Wie kräftig du in die Pedale trittst' },
    { group: 'Fahrt', key: 'fahrt.bremse', label: 'Bremse', min: 8, max: 30, step: 1 },
    { group: 'Fahrt', key: 'route.grip', label: 'Seitenhalt', min: 2, max: 9, step: 0.5 },
    { group: 'Sprung', key: 'fahrt.sprung', label: 'Absprung', min: 2, max: 7, step: 0.25, unit: 'm/s', hint: 'Mehr = höher und weiter, aber härtere Landungen' },
    { group: 'Strecke', key: 'world.seed', label: 'Linie', min: 1, max: 50, step: 1, restart: true },
    { group: 'Strecke', key: 'route.width', label: 'Wegbreite', min: 2, max: 4.5, step: 0.1, unit: 'm', restart: true },
    { group: 'Strecke', key: 'route.length', label: 'Länge', min: 600, max: 2400, step: 100, unit: 'm', restart: true },
  ],
}
