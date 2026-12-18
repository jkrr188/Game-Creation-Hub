# Rezept: Drift-Platz (Punkte fürs Querfahren)

Laufzeit Auto, `rules.mode: 'free'` (keine Wellen). Start: `games/_vorlage/game.js`.

```js
const spec = defineGame({
  title: 'Nacht-Drift', pitch: 'Quer über den nassen Hafen-Platz – je länger der Drift, desto mehr Punkte.',
  style: 'realistic', quality: 'high', camera: ['chase', 'topdown', 'ego'], touchLabels: ['', '', '↺'],
  player: { handling: 'drift', car: { engine: 2600, grip: 1.25, maxSteer: 0.65, brake: 35 }, weapons: [] },
  world: { size: 160, seed: 3,
    ground: { texture: 'lib:asphalt_nass', tile: 5, styles: ['realistic'] },
    sky: { hdri: 'lib:abendrot', intensity: 0.5, rotateY: 95, styles: ['realistic'] },
    light: { elevation: 12, azimuth: 35, color: 0xffb070, intensity: 4, exposure: 0.8, fog: 0.4 },
    props: [['prop/crate', 12], ['prop/ramp', 2]] },
  rules: { mode: 'free', ramDamage: 0 },
  drift: { minAngle: 17, points: 20 },
  tune: [ /* siehe unten */ ],
  on: {
    start(g) { g.info = 'Drift!' },
    tick(g, dt) {
      const p = g.player, v = p.body.linvel(), f = p.car.forward(), sp = Math.hypot(v.x, v.z), D = spec.drift
      const slip = sp > 6 ? Math.abs(Math.atan2(f.x * v.z - f.z * v.x, f.x * v.x + f.z * v.z)) : 0
      if (slip * 57.3 > D.minAngle && slip < 1.4) { g.score += Math.round(sp * slip * dt * D.points) * g.combo; g.info = `Drift ${Math.round(slip * 57.3)}°` }
      else g.info = ''
    },
  },
})
export default spec
```
Eigene Werte (`drift.*`) stehen im Spec und werden in Hooks über `spec.drift` gelesen – so wirken Regler mit `key: 'drift.points'` sofort.

Gute Regler: `player.car.engine` · `player.car.grip` (wenig = quer) · `player.car.maxSteer` · `player.car.brake` · `drift.minAngle` (°) · `drift.points` · `world.size` (restart).
Böden: `asphalt_nass` (Spiegelung), `asphalt_neu`, `beton_glatt`, `kies_parkplatz`; Abend- oder Mittag-Himmel.
