// Schrott-Derby: das erste Spiel aus dem Hub. Spec benennt fertige Teile, Hooks machen es lustig.
import { defineGame } from '../../src/kit/runtime.js'

export default defineGame({
  title: 'Schrott-Derby',
  pitch: 'Autospiel mit Waffen: Überlebe Welle um Welle in der Arena. Rammen, ballern, Fässer hochjagen.',
  style: 'toon', quality: 'high',
  graphics: { preset: 'rennspiel' }, // Grafik-Profil (Ansicht → Grafik-Profil), siehe docs/kit-api.md §6
  // Vorschläge für „Assets suchen“ im Hub, je Kategorie (all = Alles)
  assetIdeas: { all: ['Muscle-Car', 'Monstertruck', 'Raketenwerfer', 'Ölfass'], places: ['Drift-Platz', 'Parkplatz', 'Schrottplatz', 'Industriehof'], ground: ['Asphalt', 'Beton', 'Schotter', 'Sand'], sky: ['Sonnenuntergang', 'Bewölkt', 'Wüste', 'Nacht'] },
  camera: ['chase', 'topdown', 'ego'],
  // car = Feinwerte über dem Fahrverhalten (engine = Motorkraft, maxSteer = Lenkwinkel in rad)
  player: { prefab: 'vehicle/muscle-car', handling: 'arcade', car: { engine: 2600, grip: 2.4, maxSteer: 0.55, brake: 40 }, weapons: ['weapon/roof-mg', 'weapon/rocket-pod'] },
  // Waffenwerte nur für dieses Spiel (cooldown = Sekunden zwischen Schüssen, splash = Explosionsradius in m)
  weaponStats: {
    'weapon/roof-mg': { dmg: 7, cooldown: 0.09 },
    'weapon/rocket-pod': { dmg: 70, splash: 7, ammo: 10 },
  },
  world: { generator: 'arena', size: 120, seed: 7, ground: { texture: 'lib:asphalt_alt', tile: 6, styles: ['realistic'] }, sky: { hdri: 'lib:abendrot', intensity: 0.55, rotateY: 95, styles: ['realistic'] }, light: { elevation: 16, azimuth: 35, color: 0xffb070, intensity: 4.6, exposure: 0.85, fog: 0.35 }, props: [['prop/ramp', 5], ['prop/barrel-explosive', 22], ['prop/crate', 14], ['nature/rock', 8]] },
  enemies: [
    { prefab: 'vehicle/pickup', ai: 'rammer', count: '2+wave' },
    { prefab: 'vehicle/buggy', ai: 'gunner', count: '0+wave' },
  ],
  boss: { prefab: 'vehicle/boss-truck', every: 4 },
  rules: { mode: 'waves', ramDamage: 1 },
  hud: ['health', 'ammo', 'score', 'wave'],
  // Regler links im Hub („Werte“). show = Anzeige-Faktor, invert = Anzeige ist 1/Wert (Feuerrate statt Pause)
  tune: [
    { group: 'Auto', key: 'player.car.engine', label: 'Motor', min: 1000, max: 6000, step: 50, show: 0.1, unit: 'PS' },
    { group: 'Auto', key: 'player.car.grip', label: 'Grip', min: 0.8, max: 5, step: 0.05, hint: 'Weniger = mehr Rutschen' },
    { group: 'Auto', key: 'player.car.maxSteer', label: 'Lenkung', min: 0.25, max: 0.9, step: 0.01, show: 57.3, unit: '°', hint: 'Größter Lenkeinschlag' },
    { group: 'Auto', key: 'player.car.brake', label: 'Bremse', min: 10, max: 120, step: 1 },
    { group: 'Auto', key: 'player.handling', label: 'Fahrverhalten', type: 'choice', options: [['arcade', 'Arcade'], ['drift', 'Drift'], ['truck', 'Schwer']], restart: true, hint: 'Gewicht und Federung' },
    { group: 'Waffen', key: 'weaponStats.weapon/roof-mg.dmg', label: 'MG Schaden', min: 1, max: 40, step: 1 },
    { group: 'Waffen', key: 'weaponStats.weapon/roof-mg.cooldown', label: 'MG Feuerrate', invert: true, min: 2, max: 25, step: 0.5, unit: '/s' },
    { group: 'Waffen', key: 'weaponStats.weapon/rocket-pod.dmg', label: 'Raketen Schaden', min: 10, max: 300, step: 5 },
    { group: 'Waffen', key: 'weaponStats.weapon/rocket-pod.splash', label: 'Explosionsradius', min: 2, max: 20, step: 0.5, unit: 'm' },
    { group: 'Waffen', key: 'weaponStats.weapon/rocket-pod.ammo', label: 'Raketen', min: 1, max: 40, step: 1, restart: true },
    { group: 'Regeln', key: 'rules.ramDamage', label: 'Ramm-Schaden', min: 0, max: 5, step: 0.05, show: 100, unit: '%' },
    { group: 'Regeln', key: 'boss.every', label: 'Boss alle', min: 1, max: 10, step: 1, unit: 'Wellen' },
  ],
  on: {
    kill(g, e) {
      // 30 % Chance auf ein Geschenk aus dem Wrack
      if (g.rnd() < 0.3) g.spawn(g.rnd() < 0.5 ? 'pickup/health' : 'pickup/ammo', e.pos)
      if (e.target.tags.has('boss')) g.toast('BOSS ZERLEGT!', 2200)
    },
    waveCleared(g, w) {
      g.score += 250 * w
      g.toast(`Welle ${w} überlebt! +${250 * w}`)
    },
    ram(g, e, speed) {
      if (speed > 18) { g.toast('VOLLTREFFER!', 700); g.fx.hitstop(0.06) }
    },
  },
})
