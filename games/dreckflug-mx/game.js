// MX & Trackbuilding: Motocross in der Ego-Sicht. Strecke = Liste aus Geraden und Kurven, Sprünge hängen an den Geraden.
// Zahlen hier einfach ändern: Sprünge höher, Lücken weiter, Motorrad schneller …
import { defineGame } from '../../src/kit/runtime.js'

const pick = (g, list) => list[Math.floor(g.rnd() * list.length)]

export default defineGame({
  title: 'MX & Trackbuilding',
  pitch: 'Zieh deine Linie im Rennen, bau mit schwerem Gerät deinen eigenen Track oder meistere sechs Sprünge im Jump Lab.',
  runtime: 'moto',
  // Vorschläge für „Assets suchen“ im Hub, je Kategorie (all = Alles)
  assetIdeas: { all: ['Motocross-Bike', 'Helm', 'Rampe', 'Zuschauer'], places: ['Motocross-Strecke', 'Steinbruch', 'Scheune', 'Tribüne'], ground: ['Erde', 'Schlamm', 'Gras', 'Sand'], sky: ['Sonnenuntergang', 'Bewölkt', 'Klarer Himmel', 'Gewitter'] },
  artStyles: {
    realistic: { name: 'Alpine MX', description: 'Waldboden, kühles Grün und Naturlicht', accent: '#ffc22b', grass: 0xc7d5b6, road: 0xf3e3d6, leaves: 0xc1dbce, kit: 0xfff8ef },
    goldstunde: { name: 'Red Clay', description: 'Roter Lehm im tiefen Abendlicht', accent: '#ff995a', grass: 0xe7be85, road: 0xffab7b, leaves: 0xffc073, kit: 0xffe6d0 },
    neon: { name: 'Night Circuit', description: 'Petrolblau mit leuchtenden Streckenrändern', accent: '#65efde', grass: 0x78a4c4, road: 0x99d1f6, leaves: 0x65a6bc, kit: 0xbfeaff },
    comic: { name: 'Race Ink', description: 'Tusche, Ocker und kräftige Kontraste', accent: '#ffda49', grass: 0x9cad52, road: 0xde8542, leaves: 0xb8ef97, kit: 0xffefb5 },
    lowpoly: { name: 'Timberline', description: 'Salbeigrün, Sand und klare Facetten', accent: '#bae6be', grass: 0x84a589, road: 0xd39b69, leaves: 0x99d4c0, kit: 0xd5eee0 },
  },
  style: 'realistic', quality: 'high',
  // Grafik-Profil + eigene Standardwerte (docs/kit-api.md §6): kürzere Sicht mit Dunst, dafür nah schärfer
  // (dichtere Schatten, Details, Texturfilter), weniger Unschärfe und Glühen
  graphics: { preset: 'rennspiel', view: 80, fog: 180, shadowDist: 75, lod: 140, aniso: '16', aoAmt: 110, motionAmt: 60, bloomAmt: 70, bloomThr: 120, ca: 0, sharp: 25, vigAmt: 80, contrast: 106 },
  // Böden aus der eingebauten Bibliothek (assets/library, CC0): Realistisch echte Fotos, Toon/Low-Poly bleibt gemalt
  // Himmel (HDRI) + Sonne nur in Realistisch: echter Wolkenhimmel, Spiegelungen, lange Schatten am Vormittag
  world: { ground: { texture: 'assets/grass-001/', tile: 4 }, sky: { hdri: 'lib:mittag_wolken', intensity: 0.8, styles: ['realistic'] }, light: { elevation: 30, azimuth: 150, color: 0xffeccf, intensity: 4.2, fog: 0.55 } },
  camera: ['chase', 'ego'],
  touchLabels: ['🦸', 'VOLL', '↺'],
  keys: [
    ['Q / F', 'Gewicht zurück / vor · X Hinterradbremse'], ['G + A/D', 'Scrub beim Absprung'],
    ['H', 'Schaltung wechseln · Bild ↑/↓ Gang'], ['RT / LT', 'Gas / Bremse · linker Stick lenken und balancieren'],
    ['W / ↑', 'Gas (antippen = dosieren)'], ['Leertaste', 'Vollgas'], ['S / ↓', 'Bremse'], ['A D', 'lenken'],
    ['W / S in der Luft', 'Gas dreht nach hinten / Bremse nach vorne (lange halten = Salto)'], ['A / D in der Luft', 'Whip'],
    ['Shift', 'Superman, mit A / D zusammen: Nac-Nac – vor der Landung loslassen!'],
    ['C', 'Kamera · R zurück auf Strecke · P Pause'], ['R in der Pause', 'Wiederholung der letzten Runde'],
  ],

  // Motorrad: Tempo in m/s (W allein: rund 108 km/h, Vollgas: rund 134 km/h). cruise = Gasstellung bei W allein (Leertaste = 1.0)
  // grip = Seitenhalt der Reifen, assist = Ausricht-Hilfe in der Luft, weight = Gewicht in kg (schwerer = zieht langsamer hoch)
  // Spaß-Bike: dreht und whippt in der Luft flotter als echt, mehr Landehilfe. model = dein Motorrad (die blaue Variante der Datei)
  bike: { topSpeed: 40, accel: 28, cruise: 0.8, brake: 22, turn: 1.6, grip: 16, gravity: 9.81, airPitch: 15, airSpin: 8.5, assist: 3.2, weight: 175,
    model: { url: 'assets/mid-poly-dirt-bike/model.glb', rotateY: 180, only: 'dirt_bikeblue' } },

  // Regler links im Hub („Werte“). show = Anzeige-Faktor (m/s × 3,6 = km/h). Joni kann sie live verstellen.
  tune: [
    { group: 'Motor', key: 'bike.accel', label: 'Leistung', min: 6, max: 45, step: 0.5, show: 4.5, unit: 'PS', hint: 'Wie stark das Motorrad hochzieht' },
    { group: 'Motor', key: 'bike.topSpeed', label: 'Spitze', min: 15, max: 60, step: 0.5, show: 3.6, unit: 'km/h' },
    { group: 'Motor', key: 'bike.weight', label: 'Gewicht', min: 90, max: 300, step: 5, unit: 'kg', hint: 'Schwerer = zieht langsamer hoch' },
    { group: 'Fahrwerk', key: 'bike.brake', label: 'Bremse', min: 6, max: 45, step: 1, hint: 'Wie hart die Bremse zupackt' },
    { group: 'Fahrwerk', key: 'bike.grip', label: 'Grip', min: 4, max: 30, step: 0.5, hint: 'Seitenhalt der Reifen in Kurven' },
    { group: 'Fahrwerk', key: 'bike.turn', label: 'Lenkung', min: 0.6, max: 3.5, step: 0.05, hint: 'Wie schnell das Motorrad einlenkt' },
    { group: 'Luft', key: 'bike.gravity', label: 'Schwerkraft', min: 1.6, max: 20, step: 0.01, unit: 'm/s²', hint: 'Erde 9,81 · Mond 1,6' },
    { group: 'Luft', key: 'bike.airPitch', label: 'Rotation', min: 2, max: 20, step: 0.5, hint: 'Vor/zurück drehen in der Luft (Salto)' },
    { group: 'Luft', key: 'bike.airSpin', label: 'Whip', min: 1, max: 12, step: 0.5, hint: 'Seitlich drehen in der Luft' },
    { group: 'Luft', key: 'bike.assist', label: 'Landehilfe', min: 0, max: 6, step: 0.1, hint: 'Richtet das Motorrad von selbst zur Landung aus' },
    { group: 'Rennen', key: 'race.opponents', label: 'Gegner', min: 0, max: 5, step: 1, restart: true, hint: '0 = freie Fahrt ohne Rennen' },
    { group: 'Rennen', key: 'race.laps', label: 'Runden', min: 1, max: 5, step: 1, restart: true },
  ],

  // Rennen: Gegner am Startgatter (0 = freie Fahrt wie früher), Runden bis zum Ziel. Nach dem Ziel kommt die TV-Wiederholung.
  // models = echte Gegner-Motorräder, reihum verteilt (weitere einfach in die Liste)
  race: { opponents: 4, laps: 3, models: ['red', 'green', 'orange', 'yellow', 'black'].map(f => ({ url: 'assets/mid-poly-dirt-bike/model.glb', rotateY: 180, only: 'dirt_bike_' + f })) },

  // Strecke: ['S', Länge, [Hindernisse]] = Gerade, ['L'/'R', Grad, Radius] = Kurve (Anlieger)
  // Die Runde schließt sich von selbst, solange die Kurven zusammen 360 Grad ergeben (rechts minus links).
  // Hindernis-Typen: start, table, double (Extras: fill = Lücke aufgefüllt, bus, cows, ring, name), whoops, rollers, turbo
  track: {
    width: 6,
    surface: { texture: 'lib:schlamm_reifenspuren', tile: 4, styles: ['realistic'] }, // Fahrbahn-Belag (Band über der Strecke)
    cornerSpeed: 22, // angenommenes Tempo am Kurvenausgang (niedriger = leichtere Sprünge)
    runout: 30,     // Platz zum Bremsen vor der Kurve
    // run = Anlauf davor, up = Rampenlänge, h = Höhe, gas: 1 = für Vollgas gebaut (sonst normales Gas).
    // landH = Höhe der Landung (höher als h: Step-up, niedriger: Step-down). Weite und Landehang rechnet der Streckenplaner aus.
    segments: [
      ['S', 0, [
        { at: 8, type: 'start' },
        // 1 Startgerade: offener Double (echte Lücke!) – wer zu langsam ist, landet in der Grube
        { run: 55, type: 'double', up: 15, h: 3.6 },
      ]],
      // Schikane: links, kurze Wellen, rechts – dann Step-up auf den Tisch
      ['L', 35, 40],
      ['S', 0, [{ run: 6, type: 'rollers', n: 4, len: 7, h: 0.9 }]],
      ['R', 35, 40],
      ['S', 0, [
        { run: 22, type: 'double', up: 14, h: 3.2, landH: 4.4, fill: true, ring: true },
        { run: 14, type: 'whoops', n: 8, len: 3, h: 0.7 }, // Waschbrett: stehend und mit Gas drüber
        { run: 16, type: 'double', up: 15, h: 3.6 },
      ]],
      ['R', 90, 45],
      ['S', 0, [
        // 2 Großer Table, danach Step-down
        { run: 30, type: 'double', up: 16, h: 4, fill: true },
        { run: 12, type: 'double', up: 16, h: 4.2, landH: 2.8, fill: true, ring: true },
      ]],
      ['R', 90, 45],
      ['S', 0, [
        // 3 Über die Busse
        { run: 30, type: 'double', up: 16, h: 4.4, bus: 2 },
        { run: 12, type: 'double', up: 13, h: 2.8, fill: true },
      ]],
      ['L', 90, 45],
      ['S', 0, [
        // 4 Drei gleiche Sprünge im Takt
        { run: 28, type: 'double', up: 14, h: 3, fill: true },
        { run: 10, type: 'double', up: 14, h: 3, fill: true },
        { run: 10, type: 'double', up: 14, h: 3, fill: true, ring: true },
      ]],
      ['R', 90, 45],
      // 5 Anlauf und ein großer Vollgas-Table
      ['S', 0, [{ run: 40, type: 'double', up: 18, h: 4.8, gas: 1, fill: true, ring: true }]],
      ['R', 90, 45],
      ['S', 0, [
        // 6 Die lange Gerade: riesiger Vollgas-Sprung über die Kühe, dann Kette bis ins Ziel
        { run: 60, type: 'double', up: 19, h: 5.2, gas: 1, cows: 3, ring: true, name: 'VOLLGAS' },
        { run: 16, type: 'double', up: 14, h: 3, fill: true },
        { run: 20, type: 'double', up: 16.5, h: 4.4, bus: 2, ring: true },
        { run: 12, type: 'double', up: 15, h: 3.4, fill: true },
        { run: 14, type: 'double', up: 15, h: 3.4, landH: 4.6, fill: true },
      ]],
      ['R', 90, 45],
    ],
  },

  text: {
    crash: ['Sturz!', 'Abflug!'],
    hard: ['Harte Landung'],
    tree: ['Baum getroffen'],
    wall: ['Zu kurz gesprungen'],
    hands: ['Trick zu spät beendet'],
  },

  on: {
    crash(g, why) { g.toast(pick(g, g.text[why] || g.text.crash), 1600) },
    hard(g) { g.toast(pick(g, g.text.hard), 900) },
    bus(g) { g.toast('Busdach-Landung! 🚌', 1400) },
    cow(g) { g.toast('MUUUH! 🐄', 1000) },
    lap(g, l) { g.toast(l.best ? `Neue Bestzeit! ${l.time}` : `Runde ${l.lap} · ${l.time}`, 2200) },
    finish(g, r) { if (r.place === 1) g.toast('Ganz oben auf dem Podest!', 2400) },
  },
})
