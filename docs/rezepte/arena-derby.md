# Rezept: Arena-Derby / Auto-Kampf (Wellen)

Laufzeit Auto (Standard, kein `runtime`). Vollständiges Beispiel: `games/schrott-derby/game.js`.

```js
export default defineGame({
  title: 'Blech-Arena', pitch: 'Welle um Welle überleben: rammen, ballern, Fässer zünden.',
  style: 'toon', quality: 'high', camera: ['chase', 'topdown', 'ego'],
  player: { handling: 'arcade', car: { engine: 2600, grip: 2.4, maxSteer: 0.55, brake: 40 }, weapons: ['weapon/roof-mg', 'weapon/rocket-pod'] },
  weaponStats: { 'weapon/roof-mg': { dmg: 7, cooldown: 0.09 }, 'weapon/rocket-pod': { dmg: 70, splash: 7, ammo: 10 } },
  world: { size: 120, seed: 7,
    ground: { texture: 'lib:asphalt_alt', tile: 6, styles: ['realistic'] },
    sky: { hdri: 'lib:abendrot', intensity: 0.55, rotateY: 95, styles: ['realistic'] },
    light: { elevation: 16, azimuth: 35, color: 0xffb070, intensity: 4.6, exposure: 0.85, fog: 0.35 },
    props: [['prop/ramp', 5], ['prop/barrel-explosive', 22], ['prop/crate', 14], ['nature/rock', 8]] },
  enemies: [{ prefab: 'vehicle/pickup', ai: 'rammer', count: '2+wave' }, { prefab: 'vehicle/buggy', ai: 'gunner', count: '0+wave' }],
  boss: { prefab: 'vehicle/boss-truck', every: 4 },
  rules: { ramDamage: 1 },
  tune: [ /* siehe unten */ ],
  on: {
    kill(g, e) { if (g.rnd() < 0.3) g.spawn('pickup/health', e.pos); if (e.target.tags.has('boss')) g.toast('BOSS ZERLEGT!') },
    waveCleared(g, w) { g.score += 250 * w },
  },
})
```

Gute Regler: Auto `player.car.engine` (show 0.1, PS) · `player.car.grip` · `player.car.maxSteer` (show 57.3, °) · `player.car.brake` · `player.handling` (choice, restart) — Waffen `weaponStats.weapon/roof-mg.dmg` · MG-Feuerrate `weaponStats.weapon/roof-mg.cooldown` (invert, Schuss/s) · Raketen `dmg`/`splash` · Magazin `ammo` (restart) — Regeln `rules.ramDamage` (show 100, %) · `boss.every`.

Orte: Schrottplatz `kies_parkplatz` + `rost`-Wände · Industriehof `beton_roh` · Parkhaus-Dach `beton_gestrichen` · Wüste `sand` + Abend-Himmel.
Eigene Arena als Modell: `world.model: { url: 'assets/<name>/model.glb', size: 120, collide: true }` (≤ 300 k Dreiecke).
