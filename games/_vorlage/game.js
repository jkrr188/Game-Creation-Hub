// VORLAGE für ein neues Auto-Spiel (Laufzeit runGame). Kopieren nach games/<slug>/game.js,
// dann in src/hub/main.js eintragen (import + GAMES). Schritte: docs/rezepte/neues-spiel.md
// Alles, was hier stehen darf: docs/kit-api.md
import { defineGame } from '../../src/kit/runtime.js'

export default defineGame({
  title: 'Neues Spiel',
  pitch: 'Ein Satz, worum es geht.',
  style: 'realistic', quality: 'high',
  camera: ['chase', 'topdown', 'ego'],
  assetIdeas: { all: ['Sportwagen'], places: ['Parkplatz'], ground: ['Asphalt'], sky: ['Sonnenuntergang'] },
  player: { handling: 'arcade', car: { engine: 2600, grip: 2.4, maxSteer: 0.55, brake: 40 }, weapons: [] },
  world: {
    size: 120, seed: 1,
    ground: { texture: 'lib:asphalt_alt', tile: 6, styles: ['realistic'] },
    sky: { hdri: 'lib:mittag_wolken', styles: ['realistic'] },
    light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 },
    props: [['prop/ramp', 4], ['prop/crate', 10]],
  },
  // 'free' = ohne Gegner-Wellen. Für Wellen: mode weglassen und enemies: [{ prefab, ai, count }] ergänzen.
  rules: { mode: 'free', ramDamage: 1 },
  touchLabels: ['', '', '↺'],
  keys: [['W A S D', 'fahren'], ['Leertaste', 'Bremse'], ['C', 'Kamera · R aufrichten · P Pause']],
  tune: [
    { group: 'Auto', key: 'player.car.engine', label: 'Motor', min: 1000, max: 6000, step: 50, show: 0.1, unit: 'PS' },
    { group: 'Auto', key: 'player.car.grip', label: 'Grip', min: 0.8, max: 5, step: 0.05, hint: 'Weniger = mehr Rutschen' },
    { group: 'Auto', key: 'player.car.maxSteer', label: 'Lenkung', min: 0.25, max: 0.9, step: 0.01, show: 57.3, unit: '°' },
    { group: 'Auto', key: 'player.car.brake', label: 'Bremse', min: 10, max: 120, step: 1 },
    { group: 'Auto', key: 'player.handling', label: 'Fahrverhalten', type: 'choice', options: [['arcade', 'Arcade'], ['drift', 'Drift'], ['truck', 'Schwer']], restart: true },
    { group: 'Welt', key: 'world.size', label: 'Platzgröße', min: 60, max: 240, step: 10, unit: 'm', restart: true },
  ],
  on: {
    start(g) { g.info = 'Freie Fahrt'; g.toast('Los geht’s!') },
  },
})
