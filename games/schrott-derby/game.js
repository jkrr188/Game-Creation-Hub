// Schrott-Derby: das erste Spiel aus dem Hub. Spec benennt fertige Teile, Hooks machen es lustig.
import { defineGame } from '../../src/kit/runtime.js'

export default defineGame({
  title: 'Schrott-Derby',
  pitch: 'Autospiel mit Waffen: Überlebe Welle um Welle in der Arena. Rammen, ballern, Fässer hochjagen.',
  style: 'toon', quality: 'high',
  camera: ['chase', 'topdown', 'ego'],
  player: { prefab: 'vehicle/muscle-car', handling: 'arcade', weapons: ['weapon/roof-mg', 'weapon/rocket-pod'] },
  world: { generator: 'arena', size: 120, seed: 7, props: [['prop/ramp', 5], ['prop/barrel-explosive', 22], ['prop/crate', 14], ['nature/rock', 8]] },
  enemies: [
    { prefab: 'vehicle/pickup', ai: 'rammer', count: '2+wave' },
    { prefab: 'vehicle/buggy', ai: 'gunner', count: '0+wave' },
  ],
  boss: { prefab: 'vehicle/boss-truck', every: 4 },
  rules: { mode: 'waves', ramDamage: 1 },
  hud: ['health', 'ammo', 'score', 'wave'],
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
