// Häuserkampf: Kampagne in sechs Einsätzen durch ein besetztes Stadtviertel. Missionswahl, Schwierigkeit, Sterne und
// Freischaltungen kommen aus der Kampagne (kampagne.js, missionen/, Orte aus orte.js); Waffen und Aufsätze wählt man im
// Waffenschrank (Taste E, loadout.schrank) – was noch gesperrt ist, steht dort grau. Autos sind Deckung und explodieren.
// Laufzeit 'foot' (docs/kit-api.md §3 Zu Fuß), Stadt aus dem Bau-Kit (world.viertel), Rezept docs/rezepte/ego-shooter.md
import { defineGame } from '../../src/kit/spec.js'
import { footSetup } from '../../src/kit/foot/data.js'
import { starteEinsatz } from '../../src/kit/foot/einsatz.js'
// Über den Spielordner eingebunden: so findet auch eine Studio-Kopie (games/studio-…/game.js) die Dateien
import { kampagne } from '../haeuserkampf/kampagne.js'

// Straßenrausch baut auf derselben Straßenschlacht auf (games/strassenrausch/game.js)
export { street } from '../haeuserkampf/strasse.js'

// Startausrüstung der Kampagne: Gewehr mit Griff, Pistole, Granaten. Alles Weitere schalten die Einsätze frei.
const base = footSetup({
  main: 'gewehr',
  weapons: ['gewehr', 'pistole', 'granate'],
  attach: ['zielfernrohr', 'schalldaempfer', 'griff', 'laser'],
  on: ['griff'],
})
const WELT_HINWEIS = 'Gilt in Mission 1 – die späteren Einsätze bringen Tageszeit, Wetter und Stadtteil selbst mit'

export default defineGame({
  title: 'Häuserkampf',
  pitch:
    'Straßenkampf gegen den KORDON: Hol mit der Kesselwehr in sechs Einsätzen dein Viertel zurück, Straße um Straße.',
  style: 'realistic',
  quality: 'high',
  styleKeys: ['realistic', 'neon', 'comic', 'retro'], // Taste T schaltet im Spiel durch
  // Grafik-Profil + eigene Standardwerte (Ansicht-Tab, docs/kit-api.md §6): klares Bild – wenig Dunst und Glühen,
  // kein weichgezeichnetes indirektes Licht, scharfe Böden
  graphics: {
    preset: 'shooter',
    ssgi: 'off',
    fog: 40,
    bloomAmt: 30,
    bloomThr: 160,
    ssr: 'off',
    ssrAmt: 0,
    aoAmt: 40,
    sharp: 0,
    grainAmt: 0,
    vigAmt: 45,
    contrast: 108,
    aniso: '16',
  },
  ...base,
  assetIdeas: {
    all: ['Sturmgewehr', 'Einsatzpolizist', 'Schutzschild', 'Autowrack'],
    places: ['Altbau-Straße', 'Straßensperre', 'Kreuzung'],
    ground: ['Asphalt', 'Kopfsteinpflaster'],
    sky: ['Abendrot', 'Nacht'],
  },
  text: { over: 'Der KORDON hat dich erwischt!' },
  player: { ...base.player, hp: 100, regen: 9, regenDelay: 4 },
  weapons: { ...base.weapons, gewehr: { ...base.weapons.gewehr, adsTime: 0.16 }, raketenwerfer: { reserve: 2 } },
  // schrank = Waffen zur Wahl (Taste E), max = so viele gleichzeitig (Granaten zählen nicht mit)
  loadout: {
    ...base.loadout,
    start: 'gewehr',
    max: 3,
    schrank: ['gewehr', 'mp', 'mg', 'dmr', 'schrotflinte', 'scharfschuetze', 'pistole', 'raketenwerfer', 'granate'],
    gewehr: { zielfernrohr: false, schalldaempfer: false, griff: true, laser: false },
    mp: { rotpunkt: true },
    mg: { griff: true },
    dmr: { zielfernrohr: true },
  },
  enemies: {
    ...base.enemies,
    accuracy: 0.35,
    reaction: 0.6,
    damage: 8,
    sight: 55,
    speed: 3.7,
    drop: 0.5,
    squad: 'stadt',
    // KORDON, die erfundene Sonderpolizei der Kampagne: jeder Typ mit eigener Silhouette (src/kit/foot/figur.js)
    uniform: {
      soldat: { squad: 'pol_streife', name: 'Streife' },
      sturm: { squad: 'pol_greifer', name: 'Greifer' },
      schwer: { squad: 'pol_schwer', name: 'Rammtrupp' },
      schild: { squad: 'pol_schild', name: 'Schildträger' },
      schuetze: { squad: 'pol_schuetze', name: 'Scharfschütze' },
    },
  },
  rules: { mode: 'free' },
  kampagne,
  // Soll-Bildrate je Grafikstufe; gemessen wird in der App mit dem Knopf „Probespiel“ (Reiter System)
  leistung: { low: 60, medium: 60, high: 90, ultra: 60 },
  mission: { gegner: 5 }, // Truppgröße: die Missionen rechnen ihre Trupps mit gegner / 5 (orte.js, staerke)
  world: {
    zeit: 'abend',
    seed: 1,
    nass: 0.15,
    ground: { texture: 'lib:asphalt_alt', tile: 4 },
    // autos = parkende Autos, sperren = quer stehende Autos mitten auf der Fahrbahn; wenige offene Häuser = mehr Bilder pro Sekunde
    viertel: {
      seed: 1,
      bloecke: [3, 3],
      begehbar: 0.35,
      maxBegehbar: 3,
      autos: 0.8,
      sperren: 1,
      baeume: 0.6,
      etagenHaus: 2,
      krieg: 1, // umkämpft: Schäden an den Fassaden, Wracks, Deckung in Parklücken, Rauch, Feuer, Asche
    },
  },
  tune: [
    ...base.tune.filter((t) => t.group === 'Waffe'),
    // Die Schalter wirken sofort; beim nächsten Einsatz nimmt die Kampagne wieder ab, was noch gesperrt ist
    ...base.tune
      .filter((t) => t.group === 'Aufsätze')
      .map((t) => ({ ...t, hint: t.hint + '. Zum Ausprobieren – im nächsten Einsatz zählt, was freigeschaltet ist' })),
    { group: 'Spieler', key: 'player.speed', label: 'Lauftempo', min: 2, max: 9, step: 0.1, show: 3.6, unit: 'km/h' },
    { group: 'Spieler', key: 'player.jump', label: 'Sprungkraft', min: 2, max: 10, step: 0.1, unit: 'm/s' },
    { group: 'Spieler', key: 'player.hp', label: 'Leben', min: 30, max: 400, step: 10, restart: true },
    { group: 'Spieler', key: 'player.fov', label: 'Sichtfeld', min: 60, max: 100, step: 1, unit: '°' },
    {
      group: 'Gegner',
      key: 'mission.gegner',
      label: 'Truppgröße',
      min: 1,
      max: 8,
      step: 1,
      restart: true,
      hint: 'Gegner je Trupp – 5 ist die gedachte Stärke, die Schwierigkeit rechnet obendrauf',
    },
    {
      group: 'Gegner',
      key: 'enemies.accuracy',
      label: 'Treffsicherheit',
      min: 0,
      max: 1,
      step: 0.05,
      show: 100,
      unit: '%',
    },
    {
      group: 'Gegner',
      key: 'enemies.reaction',
      label: 'Reaktionszeit',
      min: 0.1,
      max: 2,
      step: 0.05,
      unit: 's',
      hint: 'Weniger = schneller am Abzug',
    },
    {
      group: 'Welt',
      key: 'world.zeit',
      label: 'Tageszeit',
      type: 'choice',
      options: [
        ['tag', 'Tag'],
        ['abend', 'Abend'],
        ['nacht', 'Nacht'],
      ],
      restart: true,
      hint: WELT_HINWEIS,
    },
    {
      group: 'Welt',
      key: 'world.nass',
      label: 'Nasse Straße',
      min: 0,
      max: 1,
      step: 0.05,
      show: 100,
      unit: '%',
      hint: 'Pfützen und Spiegelung (Realistisch). ' + WELT_HINWEIS,
    },
    {
      group: 'Welt',
      key: 'world.viertel.seed',
      label: 'Stadtteil',
      min: 1,
      max: 50,
      step: 1,
      restart: true,
      hint: 'Andere Zahl = andere Straßen und Autos. ' + WELT_HINWEIS,
    },
    {
      group: 'Welt',
      key: 'world.viertel.begehbar',
      label: 'Offene Häuser',
      min: 0.1,
      max: 0.6,
      step: 0.05,
      show: 100,
      unit: '%',
      restart: true,
      hint: WELT_HINWEIS,
    },
  ],
  keys: [
    ...base.keys,
    ['Shift, dann C', 'rutschen'],
    ['Q / E beim Zielen', 'lehnen'],
    ['E', 'benutzen (halten) · Waffenschrank'],
    ['T', 'Stil wechseln'],
    ['F', 'Fotomodus'],
  ],

  on: {
    // zustand = Rückgabe von saveRun (Neuladen, „Ab Checkpoint“). Ohne Kampagnen-Mission im Spec (Doku-Test) passiert nichts.
    // g.einsatz liest auch der Pause-Schirm des Hubs (Zielliste).
    start(g, zustand) {
      g.einsatz = starteEinsatz(g, kampagne, { zustand })
    },
    saveRun: (g) => g?.einsatz?.zustand(),
  },
})
