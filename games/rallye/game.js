export default {
  title: 'Pass 17',
  pitch:
    'Drei Wertungsprüfungen. Bremse vor der Kurve, lenke ein und geh erst am Scheitel wieder aufs Gas. Kurve 1 ist eng, 6 ist schnell.',
  runtime: 'trail',
  style: 'realistic',
  quality: 'high',
  // Zwei eigens abgestimmte Looks: Werks-Rallye (HDRI-Himmel, echte Materialien) und 32-Bit (Pixel, Dithering, Konsolen-Nebel)
  artStyles: {
    realistic: { name: 'Werks-Rallye', description: 'Echter Himmel, Schotterstaub, ruhiges Naturlicht' },
    retro: { name: '32-Bit Rallye', description: 'Wie auf der alten Konsole: grobe Pixel, Dithering, Nebel am Pass' },
  },
  camera: ['Cockpit', 'chase', 'Haube', 'Weit'],
  world: { seed: 17 },
  // steer = Lenkgefühl (mehr = direkter), head = Kopfbewegung im Cockpit, fov = Sichtfeld Cockpit/Haube (Grad)
  route: { bike: false, length: 2400, max: 47, width: 5, grip: 5, variant: 0, assist: 0.55, steer: 1, head: 1, fov: 62, voice: true },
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
    { group: 'Fahrt', key: 'route.assist', label: 'Stabilisierung', min: 0, max: 1, step: 0.05, show: 100, unit: '%', hint: 'Fängt das Heck ab und lenkt beim Rutschen etwas gegen' },
    { group: 'Fahrt', key: 'route.steer', label: 'Lenkgefühl', min: 0.6, max: 1.6, step: 0.05, show: 100, unit: '%', hint: 'Mehr = direkter und mehr Einschlag' },
    { group: 'Cockpit', key: 'route.head', label: 'Kopfbewegung', min: 0, max: 1.5, step: 0.05, show: 100, unit: '%', hint: 'Fliehkraft, Bremsen und Blick in die Kurve' },
    { group: 'Cockpit', key: 'route.fov', label: 'Sichtfeld', min: 50, max: 80, step: 1, unit: '°' },
    {
      group: 'Fahrt',
      key: 'route.voice',
      label: 'Lokale Beifahrerstimme',
      type: 'toggle',
      hint: 'Benötigt eine lokale deutsche Systemstimme. Kurven bleiben immer sichtbar.',
    },
  ],
}
