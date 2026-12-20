export default {
  title: 'Pass 17',
  pitch:
    'Drei Wertungsprüfungen. Bremse vor der Kurve, lenke ein und geh erst am Scheitel wieder aufs Gas. Kurve 1 ist eng, 6 ist schnell.',
  runtime: 'trail',
  style: 'realistic',
  quality: 'high',
  camera: ['chase', 'Cockpit', 'Haube', 'Weit'],
  world: { seed: 17 },
  route: { bike: false, length: 2400, max: 47, width: 5, grip: 5, variant: 0, assist: 0.55, voice: true },
  touchLabels: ['HB', 'C', '↺'],
  keys: [
    ['W / S · RT / LT', 'Gas und Bremse · halten für Rückwärtsgang'],
    ['A / D · Stick', 'Lenken und Gegenlenken'],
    ['Leertaste · A', 'Handbremse'],
    ['C · Y', 'Kamera'],
    ['R · B', 'Zurücksetzen +3 s'],
  ],
  tune: [
    {
      group: 'Strecke',
      key: 'route.variant',
      label: 'Wertungsprüfung',
      type: 'choice',
      options: [
        [0, 'Kozji Pass · Schotter'],
        [1, 'Kehrenwand · Asphalt'],
        [2, 'Bijeli Vrh · Schnee'],
      ],
      restart: true,
    },
    { group: 'Strecke', key: 'world.seed', label: 'Linie', min: 1, max: 50, step: 1, restart: true },
    { group: 'Fahrt', key: 'route.max', label: 'Tempo (m/s)', min: 15, max: 50, step: 1 },
    { group: 'Fahrt', key: 'route.grip', label: 'Reifenhaftung', min: 2, max: 9, step: 0.5 },
    { group: 'Fahrt', key: 'route.assist', label: 'Stabilisierung', min: 0, max: 1, step: 0.05, show: 100, unit: '%' },
    {
      group: 'Fahrt',
      key: 'route.voice',
      label: 'Lokale Beifahrerstimme',
      type: 'toggle',
      hint: 'Benötigt eine lokale deutsche Systemstimme. Kurven bleiben immer sichtbar.',
    },
  ],
}
