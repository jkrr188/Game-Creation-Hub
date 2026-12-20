export default {
  title: 'Pass 17',
  pitch: 'Lies die Kurvenansage. Bremse vor dem Scheitel und zieh das Heck mit der Handbremse herum.',
  runtime: 'trail',
  style: 'realistic',
  quality: 'high',
  camera: ['chase', 'topdown'],
  world: { seed: 17 },
  route: { bike: false, length: 2400, max: 42, width: 5, grip: 5, variant: 0 },
  keys: [
    ['W / S', 'Tempo / Bremse'],
    ['A / D', 'Lenken'],
    ['Leertaste / Pad A', 'Handbremse'],
    ['R', 'Zurücksetzen +2 s'],
  ],
  tune: [
    { group: 'Fahrt', key: 'route.max', label: 'Tempo (m/s)', min: 15, max: 50, step: 1 },
    { group: 'Fahrt', key: 'route.grip', label: 'Seitenhalt', min: 2, max: 9, step: 0.5 },
    { group: 'Strecke', key: 'world.seed', label: 'Linie', min: 1, max: 50, step: 1, restart: true },
  ],
}
