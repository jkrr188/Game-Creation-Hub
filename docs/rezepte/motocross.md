# Rezept: Motocross / Offroad (Motorrad)

Laufzeit `runtime: 'moto'` (`runMoto`). Vollständiges Beispiel: `games/dreckflug-mx/game.js`.

```js
export default defineGame({
  title: 'Schlamm-Cup', pitch: 'Matschige Motocross-Runde mit großen Sprüngen.', runtime: 'moto',
  style: 'realistic', quality: 'high', camera: ['ego', 'chase'], touchLabels: ['🦸', 'HOCH', '↺'],
  world: { ground: { texture: 'lib:gras_wild', tile: 3, styles: ['realistic'] },
           sky: { hdri: 'lib:mittag_wolken', styles: ['realistic'] },
           light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 } },
  bike: { topSpeed: 40, accel: 24, cruise: 0.9, brake: 22, turn: 1.6, grip: 16, gravity: 9.81, airPitch: 11, airSpin: 5, assist: 2.2, weight: 175 },
  track: { width: 6, cornerSpeed: 22, runout: 30,
    surface: { texture: 'lib:schlamm_reifenspuren', tile: 4, styles: ['realistic'] },
    segments: [
      ['S', 0, [{ at: 8, type: 'start' }, { run: 50, type: 'double', up: 16, h: 3.8, fill: true }]],
      ['R', 180, 40],
      ['S', 0, [{ run: 30, type: 'double', up: 16, h: 4.4, bus: 2, ring: true }, { run: 20, type: 'whoops', n: 6, len: 3, h: 0.8 }]],
      ['R', 180, 40],
    ] },
  race: { opponents: 4, laps: 3 },   // 0 = freie Fahrt
  text: { crash: ['Sturz!'], hard: ['Harte Landung'] },
  tune: [ /* siehe unten */ ],
  on: { crash(g, why) { g.toast((g.text[why] || g.text.crash)[0]) }, lap(g, l) { g.toast(`Runde ${l.lap} · ${l.time}`) },
        finish(g, r) { if (r.place === 1) g.toast('Ganz oben auf dem Podest!') } },
})
```

Kurven netto 360° (R − L), auch schräge Kurven (z. B. `['L', 35, 40]` + `['R', 125, 42]`) für eine Schikane nach dem Start. Nicht mehr als 2–3 `fill`-Tables hintereinander; ein offener Double früh in der Runde liest sich am besten als Sprung. Sprünge: `double` (+ `fill` Table, `landH` Step-up/-down, `gas: 1` Vollgas-Sprung), `whoops`, `rollers`, `table`, `turbo`.

Taktische Strecke: `track.skill: true`, Kurvenradien 18–30 mischen, Sprünge mit `slow: 0.6–0.75` (vorher bremsen) und 1–2 ohne `slow` direkt nach einer Kurve (sauberer Ausgang nötig). Parallele Geraden mindestens 34 m auseinander (Haarnadel-Radius ≥ 17).

Gute Regler (live, alle `bike.*`): Leistung `accel` (show 4.5, PS) · Spitze `topSpeed` (show 3.6, km/h) · Gewicht `weight` (kg) · Bremse `brake` · Grip `grip` · Lenkung `turn` · Schwerkraft `gravity` (m/s²) · Rotation `airPitch` · Whip `airSpin` · Landehilfe `assist`. Strecken-Werte (`track.width`, `track.cornerSpeed`) nur mit `restart: true`.

Böden: Gelände `gras_wild`, `gras_kurz`, `waldboden`, `sand`, `schnee`; Fahrbahn `schlamm_reifenspuren`, `schlamm_nass`, `erde_trocken`, `piste_steinig`, `lehm_rissig`, `kies`.
Wüste: Gelände `sand`, Fahrbahn `piste_steinig`, Abend-Himmel. Winter: Gelände `schnee`, Fahrbahn `schlamm_nass`.
Deko-Modelle: `world.scenery: [{ url: 'assets/<name>/model.glb', size: 12, along: 120, side: 18, rotateY: 90 }]`.

Rennen: `race.opponents` (0–5 KI-Fahrer, 0 = freie Fahrt ohne Gatter) und `race.laps` (1–9). Start: Startgatter mit Ampel, Gas halten beim Fallen = guter Start, erster in Kurve 1 = Holeshot. Ziel → TV-Wiederholung der letzten Runde (Strecken-, Sprung-, Drohnen- und Heli-Kamera, Zeitlupe bei großen Sprüngen) → Ende-Karte mit Platz und Zeiten. R in der Pause zeigt die Wiederholung jederzeit.
Regler-Gruppe „Rennen“: Gegner `race.opponents` (0–5, `restart: true`, hint '0 = freie Fahrt') · Runden `race.laps` (1–5, `restart: true`).
Streckenrand kommt automatisch: Absteckstäbe + Flatterband, Strohballen/Reifen in Kurven, Banner, Tribünen mit Zuschauern, Fahrerlager, Zielbogen – keine eigenen Teile nötig.
