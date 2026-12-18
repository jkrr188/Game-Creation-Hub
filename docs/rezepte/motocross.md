# Rezept: Motocross / Offroad (Motorrad)

Laufzeit `runtime: 'moto'` (`runMoto`). Vollständiges Beispiel: `games/dreckflug-mx/game.js`.

```js
export default defineGame({
  title: 'Schlamm-Cup', pitch: 'Matschige Motocross-Runde mit großen Sprüngen.', runtime: 'moto',
  style: 'realistic', quality: 'high', camera: ['ego', 'chase'], touchLabels: ['🦸', 'VOLL', '↺'],
  world: { ground: { texture: 'lib:gras_wild', tile: 3, styles: ['realistic'] },
           sky: { hdri: 'lib:mittag_wolken', styles: ['realistic'] },
           light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 } },
  bike: { topSpeed: 40, accel: 24, cruise: 0.8, brake: 22, turn: 1.6, grip: 16, gravity: 9.81, airPitch: 11, airSpin: 5, assist: 2.2, weight: 175 },
  track: { width: 6, cornerSpeed: 22, runout: 30,
    surface: { texture: 'lib:schlamm_reifenspuren', tile: 4, styles: ['realistic'] },
    segments: [
      ['S', 0, [{ at: 8, type: 'start' }, { run: 50, type: 'double', up: 16, h: 3.8, fill: true }]],
      ['R', 180, 40],
      ['S', 0, [{ run: 30, type: 'double', up: 16, h: 4.4, bus: 2, ring: true }, { run: 20, type: 'whoops', n: 6, len: 3, h: 0.8 }]],
      ['R', 180, 40],
    ] },
  text: { crash: ['Sturz!'], hard: ['Harte Landung'] },
  tune: [ /* siehe unten */ ],
  on: { crash(g, why) { g.toast((g.text[why] || g.text.crash)[0]) }, lap(g, l) { g.toast(`Runde ${l.lap} · ${l.time}`) } },
})
```

Kurven netto 360° (R − L). Sprünge: `double` (+ `fill` Table, `landH` Step-up/-down, `gas: 1` Vollgas-Sprung), `whoops`, `rollers`, `table`, `turbo`.

Gute Regler (live, alle `bike.*`): Leistung `accel` (show 4.5, PS) · Spitze `topSpeed` (show 3.6, km/h) · Gewicht `weight` (kg) · Bremse `brake` · Grip `grip` · Lenkung `turn` · Schwerkraft `gravity` (m/s²) · Rotation `airPitch` · Whip `airSpin` · Landehilfe `assist`. Strecken-Werte (`track.width`, `track.cornerSpeed`) nur mit `restart: true`.

Böden: Gelände `gras_wild`, `gras_kurz`, `waldboden`, `sand`, `schnee`; Fahrbahn `schlamm_reifenspuren`, `schlamm_nass`, `erde_trocken`, `piste_steinig`, `lehm_rissig`, `kies`.
Wüste: Gelände `sand`, Fahrbahn `piste_steinig`, Abend-Himmel. Winter: Gelände `schnee`, Fahrbahn `schlamm_nass`.
Deko-Modelle: `world.scenery: [{ url: 'assets/<name>/model.glb', size: 12, along: 120, side: 18, rotateY: 90 }]`.
