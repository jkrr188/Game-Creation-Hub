// MX & Trackbuilding: Motocross in der Ego-Sicht. Strecke = Liste aus Geraden und Kurven, Sprünge hängen an den Geraden.
// Zahlen hier einfach ändern: Sprünge höher, Lücken weiter, Motorrad schneller …
// Karriere (sechs Events) steht in kampagne.js, die zwei anderen Strecken in strecken.js; hier ist Event 1, die Gipfelrunde.
import { defineGame } from '../../src/kit/spec.js'
import { kampagne } from '../dreckflug-mx/kampagne.js'

const pick = (g, list) => list[Math.floor(g.rnd() * list.length)]

export default defineGame({
  title: 'MX & Trackbuilding',
  pitch: 'Sechs Events auf drei Strecken: Rennen, K.O., Geisterjagd und die Flucht vor der Lawine. Oder bau mit schwerem Gerät deinen eigenen Track.',
  runtime: 'moto',
  kampagne,
  // Vorschläge für „Assets suchen“ im Hub, je Kategorie (all = Alles)
  // Bäume und Felsen: nach dem Laden auf „Einbauen lassen“ → world.natur (docs/kit-api.md §6)
  assetIdeas: { all: ['Fichte', 'Kiefer', 'Birke', 'Felsbrocken', 'Farn', 'Strohballen', 'Motocross-Bike', 'Transporter'], places: ['Tribüne', 'Almhütte', 'Scheune', 'Holzzaun', 'Steinbruch'], ground: ['Waldboden', 'Schlamm', 'Wiese', 'Schotter'], sky: ['Berge Morgen', 'Klarer Himmel', 'Bewölkt', 'Sonnenuntergang'] },
  artStyles: {
    realistic: { name: 'Alpine MX', description: 'Bergwiesen, Schnee und Gipfel in klarer Sonne', accent: '#ffcf2b', grass: 0xfff0c4, road: 0xeae2d2, leaves: 0xf2f2e2, kit: 0xffffff },
    goldstunde: { name: 'Red Clay', description: 'Roter Lehm im tiefen Abendlicht', accent: '#ff995a', grass: 0xe7be85, road: 0xffab7b, leaves: 0xffc073, kit: 0xffe6d0 },
    neon: { name: 'Night Circuit', description: 'Petrolblau mit leuchtenden Streckenrändern', accent: '#65efde', grass: 0x78a4c4, road: 0x99d1f6, leaves: 0x65a6bc, kit: 0xbfeaff },
    comic: { name: 'Race Ink', description: 'Tusche, Ocker und kräftige Kontraste', accent: '#ffda49', grass: 0x9cad52, road: 0xde8542, leaves: 0xb8ef97, kit: 0xffefb5 },
    lowpoly: { name: 'Timberline', description: 'Salbeigrün, Sand und klare Facetten', accent: '#bae6be', grass: 0x84a589, road: 0xd39b69, leaves: 0x99d4c0, kit: 0xd5eee0 },
  },
  style: 'realistic', quality: 'high',
  // Grafik-Profil + eigene Standardwerte (docs/kit-api.md §8): draw = Sichtgrenze in m (dahinter wird nichts gezeichnet, ab der Hälfte Dunst).
  // Bild vor Tempo (Jonis Wahl): weite Sicht, Boden-Relief, dichtes Gras, Bäume lange in der feinen Fassung, Texturfilter 16×. scale 'auto' = auf
  // Ultra überabgetastet; schafft die Grafikkarte die 60 FPS nicht, senkt der Hub nur die Auflösung (bis 72 %). Mehr Tempo: scale '100', draw 380
  graphics: { preset: 'rennspiel', draw: 520, fog: 75, scale: 'auto', relief: 165, grass: 250, shadowDist: 75, lod: 150, aniso: '16', aoAmt: 90, motionAmt: 35, bloomAmt: 35, bloomThr: 125, ca: 0, sharp: 30, vigAmt: 70, contrast: 107, saturation: 102 }, // Farben wie ein Foto: kaum Sättigung drauf, wenig Glühen
  // Böden aus der eingebauten Bibliothek (assets/library, CC0): Realistisch echte Fotos, Toon/Low-Poly bleibt gemalt
  // Himmel (HDRI) + Sonne nur in Realistisch: echter Wolkenhimmel, Spiegelungen, lange Schatten am Vormittag
  // Stimmung: klarer Morgen in den Alpen, die Strecke ist frisch gewässert (track.nass). Die Sonne steht tief und seitlich (azimuth 105): lange
  // Schatten quer über die Strecke, nasse Rillen glänzen, Grate bekommen Relief. Kühles Himmelslicht in den Schatten, weite Sicht mit wenig Dunst.
  // wand = Höhe der Dunstwand vor den Bergen, kontrast/saettigung = Entwicklung wie beim Foto: der Kino-Look legt schon zu, unter 1
  // bleibt der Dreck braun statt orange und Kunststoff sieht nicht nach Spielzeug aus (beides nur Realistisch)
  // sky.rotateY = azimuth − 56, damit das Leuchten im Himmelsbild zur Sonne passt
  // berge = Bergkette mit Wald, Fels und Schnee ringsum, alpin = Almhütten, Holzstapel und Seilbahn
  world: { berge: true, alpin: true, ground: { texture: 'assets/grass-001/', tile: 4 }, sky: { hdri: 'lib:mittag_wolken', intensity: 1, rotateY: 49, styles: ['realistic'] }, light: { elevation: 26, azimuth: 105, color: 0xffe7c8, intensity: 5.4, exposure: 1, sky: 0xa3c0e4, fog: 0.28, dunst: 0xb2c7dd, wand: 0.5, kontrast: 0.95, saettigung: 0.82 } },
  camera: ['ego', 'chase'], // Start in Helmsicht, C = Verfolger
  touchLabels: ['🦸', 'HOCH', '↺'],
  keys: [
    ['W / ↑', 'Gas (antippen = dosieren, halten = Vollgas)'], ['S / ↓', 'Bremse'], ['A D', 'lenken'],
    ['Shift', 'Zurücklehnen – mit Gas: Wheelie, balanciert sich selbst'], ['Leertaste', 'Handbremse (mit A / D: Heck rutscht rum)'],
    ['Q / F', 'Gewicht von Hand zurück / vor · X Hinterradbremse'], ['G + A/D', 'Scrub beim Absprung'],
    ['H', 'Schaltung wechseln · Bild ↑/↓ Gang'], ['RT / LT', 'Gas / Bremse · linker Stick lenken und balancieren'],
    ['W / S in der Luft', 'Gas dreht nach hinten / Bremse nach vorne (lange halten = Salto)'], ['A / D in der Luft', 'Whip (schon an der Kante halten = voller Style)'],
    ['E in der Luft', 'Superman, mit A / D zusammen: Nac-Nac – vor der Landung loslassen!'],
    ['FLOW', 'Perfekte Landungen, Whips und saubere Kurven füllen die Leiste: bis 8 % mehr Spitze'],
    ['C', 'Kamera · R zurück auf Strecke · P Pause'], ['R in der Pause', 'Wiederholung der letzten Runde'],
  ],

  // Motorrad: Tempo in m/s (Spitze 144 km/h). cruise = Gasstellung, für die normale Sprünge geplant sind (0.9 = auch mit Vollgas noch im Landehang)
  // grip = Seitenhalt der Reifen, assist = Ausricht-Hilfe in der Luft, weight = Gewicht in kg (schwerer = zieht langsamer hoch)
  // Mittelweg: am Boden echter (weniger Grip, in Kurven Gas dosieren und Linie treffen), in der Luft arcadig (etwas weniger
  // Schwerkraft als auf der Erde: Sprünge fliegen weiter). Starke Landehilfe richtet jeden Whip vor dem Aufsetzen gerade.
  // steerIn/steerOut = wie schnell der Lenker der Taste folgt, turnFade = Lenkung wird bei Tempo sanfter,
  // gasSlip = wie viel Seitenhalt Vollgas in der Kurve kostet. Controller: padSteer + padAssist (weniger Landehilfe = echter)
  // cam = Helmsicht: fov Sichtfeld (Grad), maxFov bei Vollgas, head = Kopf nickt/federt mit, rumble = Rütteln vom Boden
  // werk = selbst gebautes Werksbike (src/kit/moto/werksbike.js) mit Tacho am Lenker, auch für die Gegner in ihren Farben; Farben: WERKSTEAM dort,
  // Gegner: TEAMS in src/kit/moto/bike.js. Bike und Fahrer starten sauber und sind im Ziel leicht eingesaut (Jonis Wahl)
  // model: 'assets/…/model.glb' würde es durch ein heruntergeladenes Motorrad ersetzen
  // whipFlat = wie flach sich das Motorrad im Whip zusätzlich hinlegt (0 = gar nicht)
  bike: { topSpeed: 40, accel: 27, cruise: 0.9, brake: 24, turn: 1.75, grip: 18.5, gravity: 8.8, airPitch: 13, airSpin: 10.5, assist: 3.4, weight: 175,
    steerIn: 8, steerOut: 12, turnFade: 0.015, gasSlip: 0.12, gasUp: 6, padSteer: 8, padAssist: 1.6, whipFlat: 0.48,
    cam: { fov: 74, maxFov: 84, head: 0.5, rumble: 1 },
    werk: true },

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
    { group: 'Luft', key: 'bike.airSpin', label: 'Whip', min: 1, max: 12, step: 0.5, hint: 'Wie schnell und wie flach sich das Motorrad querlegt' },
    { group: 'Luft', key: 'bike.assist', label: 'Landehilfe', min: 0, max: 6, step: 0.1, hint: 'Richtet das Motorrad von selbst zur Landung aus' },
    { group: 'Rennen', key: 'race.opponents', label: 'Gegner', min: 0, max: 5, step: 1, restart: true, hint: '0 = freie Fahrt ohne Rennen' },
    { group: 'Rennen', key: 'race.laps', label: 'Runden', min: 1, max: 5, step: 1, restart: true },
  ],

  // Rennen: Gegner am Startgatter (0 = freie Fahrt wie früher), Runden bis zum Ziel. race.modus setzen die Events. Nach dem Ziel kommt die TV-Wiederholung.
  // Die Gegner fahren dasselbe Werksbike in den Farben ihrer Trikots: Rot, Grün, Orange, Gelb, Violett
  race: { opponents: 4, laps: 3 },

  // Strecke „Gipfelrunde“: Start im Wiesental, hoch in den Schnee, wieder runter.
  // ['S', Länge, [Hindernisse], { grade, paar }] = Gerade, ['L'/'R', Grad, Radius] = Kurve (Anlieger)
  // Die Runde schließt sich von selbst, solange die Kurven zusammen 360 Grad ergeben (rechts minus links).
  // Hindernis-Typen: start, table, double (Extras: fill = Lücke aufgefüllt, bus, cows, schlucht, huette, ring, name), whoops, rollers, turbo
  track: {
    width: 7,       // breit genug für zwei Linien: außen im Anlieger oder innen in der Rinne
    surface: { texture: 'lib:schlamm_reifenspuren', tile: 4, styles: ['realistic'] }, // echter Dreck mit Reifenspuren (Band über der Strecke)
    hell: 1.7,      // das Schlamm-Bild ist dunkel: so viel heller
    nass: 0.85,     // frisch gewässert: 0 = staubtrocken, 1 = Wasser steht in den Rillen (nur Aussehen, Realistisch)
    lines: true,    // Fahrlinien: dunkle, festgefahrene Spuren in den Kurven haben mehr Grip, die helle lose Mitte weniger
    skill: true,    // jeder Sprung passt zum Tempo, das man dort wirklich haben kann
    bank: 0.5,      // steile, hohle Anlieger: Neigung in der Mitte, außen fast doppelt so steil – dort hält es am meisten
    version: 6,    // hochzählen, wenn die Strecke neu ist (eigene Bestzeit)
    cornerSpeed: 22, // nur ohne skill: angenommenes Tempo am Kurvenausgang
    runout: 26,     // Platz vor der Kurve zum Bremsen
    // Große Landungen: landing = Landehang doppelt so lang, hit = geplantes Tempo setzt schon im oberen Drittel auf (long = eigener Wert je Sprung).
    // So landet man von gut 80 % Tempo bis Vollgas im Hang; wer bei fill zu langsam ist, kommt auf dem aufgefüllten Table runter.
    landing: 2, hit: 0.3,
    hills: 2, base: 0.5, rand: 0.35, // Hügel neben der Strecke, die Strecke selbst rollt nur sanft; flacher Rand, damit man die Berge sieht
    snow: { from: 7, to: 10.5 }, // Schneegrenze in m über dem Start
    // run = Anlauf davor, up = Rampenlänge, h = Höhe, slow: 0.88 = mit 88 % des möglichen Tempos geplant (Vollgas passt trotzdem),
    // gas: 1 = rote Tafel + Flammen. landH = Höhe der Landung (höher als h: Step-up, niedriger: Step-down).
    // Weite, Landehang und Tempo-Fenster rechnet der Streckenplaner aus.
    // Layout: zwei gleiche Hälften, deshalb schließt die Runde sauber. paar = gegenüberliegende Geraden werden gleich lang.
    // grade = Steigung: 0.06 = 6 % bergauf. Bergauf und bergab müssen sich aufheben.
    segments: [
      // 1 Wiesental: Vollgas aus dem Gatter über den Holeshot-Table, dann der erste Riese
      ['S', 300, [
        { at: 8, type: 'start' },
        { run: 45, type: 'double', up: 14, h: 1.9, landH: 2.4, long: 2.7, slow: 0.88, fill: true, name: 'HOLESHOT' },
        { run: 24, type: 'double', up: 18, h: 4.6, landH: 6, long: 1.4, slow: 0.9, gas: 1, fill: true, ring: true, name: 'GIPFELSTÜRMER' },
      ], { paar: 'lang' }],
      ['R', 110, 42],
      // 2 Bergauf bis in den Schnee: Step-up, dann über die Kühe
      ['S', 260, [
        { run: 26, type: 'double', up: 14, h: 2.6, landH: 4.2, long: 1.6, slow: 0.88, fill: true, name: 'SKYLIFT' },
        { run: 18, type: 'double', up: 14, h: 3, landH: 3.4, long: 1.8, slow: 0.88, cows: 3, ring: true, name: 'KUHFLUG' },
      ], { paar: 'quer', grade: 0.06 }],
      ['R', 70, 50], // weite, schnelle Kurve aufs Schneeplateau
      // 3 Oben im Schnee: über die Schlucht mit dem Bach, dann über die Almhütte
      ['S', 300, [
        { run: 34, type: 'double', up: 15, h: 3.4, landH: 3.6, long: 1.8, slow: 0.9, schlucht: 9, ring: true, name: 'SCHLUCHT' },
        { run: 24, type: 'double', up: 15, h: 3, landH: 3.4, long: 1.9, slow: 0.88, huette: true, ring: true, name: 'HÜTTENFLUG' },
      ], { paar: 'lang' }],
      ['R', 110, 42],
      // 4 Bergab zurück ins Tal: der zweite Riese, dann Wellen für den Wheelie
      ['S', 260, [
        { run: 30, type: 'double', up: 18, h: 4.6, landH: 5.4, long: 1.5, slow: 0.9, gas: 1, fill: true, ring: true, name: 'LAWINE' },
        { run: 18, type: 'rollers', n: 3, len: 14, h: 0.7 },
      ], { paar: 'quer', grade: -0.06 }],
      ['R', 70, 50],
    ],
  },

  text: {
    crash: ['Sturz!', 'Abflug!'],
    hard: ['Harte Landung'],
    tree: ['Baum getroffen'],
    wall: ['Zu kurz gesprungen'],
    hands: ['Trick zu spät beendet'],
    schlucht: ['Ab in die Schlucht!', 'Eiskaltes Bad im Bach!'],
  },

  on: {
    crash(g, why) { g.toast(pick(g, g.text[why] || g.text.crash), 1600) },
    hard(g) { g.toast(pick(g, g.text.hard), 900) },
    bus(g) { g.toast('Busdach-Landung! 🚌', 1400) },
    huette(g) { g.toast('Dachlandung! Der Senn schimpft 🏔️', 1500) },
    cow(g) { g.toast('MUUUH! 🐄', 1000) },
    lap(g, l) { g.toast(l.best ? `Neue Bestzeit! ${l.time}` : `Runde ${l.lap} · ${l.time}`, 2200) },
    finish(g, r) { if (r.place === 1) g.toast('Ganz oben auf dem Podest!', 2400) },
  },
})
