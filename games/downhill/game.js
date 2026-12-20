export default {
  title: 'Falllinie',
  pitch: 'Pedaliere durchs Tor. Spring an der Kuppe ab und lande im Gefälle für Airtime-Punkte.',
  runtime: 'trail',
  style: 'realistic',
  quality: 'high',
  camera: ['chase', 'topdown'],
  world: { seed: 17 },
  route: { bike: true, length: 1200, max: 23, width: 2.7, grip: 5, variant: 0 },
  keys: [
    ['W / S', 'Tempo / Bremse'],
    ['A / D', 'Lenken'],
    ['Leertaste / Pad A', 'Absprung'],
    ['R', 'Zurücksetzen +2 s'],
  ],
  tune: [
    { group: 'Fahrt', key: 'route.max', label: 'Tempo (m/s)', min: 15, max: 50, step: 1 },
    { group: 'Fahrt', key: 'route.grip', label: 'Seitenhalt', min: 2, max: 9, step: 0.5 },
    { group: 'Strecke', key: 'world.seed', label: 'Linie', min: 1, max: 50, step: 1, restart: true },
  ],
}
