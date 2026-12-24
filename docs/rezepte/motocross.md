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
  race: { opponents: 4, laps: 3 },   // 0 = freie Fahrt · modus: 'ko' | 'geist' | 'lawine'
  text: { crash: ['Sturz!'], hard: ['Harte Landung'] },
  tune: [ /* siehe unten */ ],
  on: { crash(g, why) { g.toast((g.text[why] || g.text.crash)[0]) }, lap(g, l) { g.toast(`Runde ${l.lap} · ${l.time}`) },
        finish(g, r) { if (r.place === 1) g.toast('Ganz oben auf dem Podest!') } },
})
```

Kurven netto 360° (R − L), auch schräge Kurven (z. B. `['L', 35, 40]` + `['R', 125, 42]`) für eine Schikane nach dem Start. Nicht mehr als 2–3 `fill`-Tables hintereinander; ein offener Double früh in der Runde liest sich am besten als Sprung. Sprünge: `double` (+ `fill` Table, `landH` Step-up/-down, `gas: 1` Vollgas-Sprung), `whoops`, `rollers`, `table`, `turbo`.

Taktische Strecke: `track.skill: true`, Kurvenradien 18–30 mischen, Sprünge mit `slow: 0.6–0.75` (vorher bremsen) und 1–2 ohne `slow` direkt nach einer Kurve (sauberer Ausgang nötig). Parallele Geraden mindestens 34 m auseinander (Haarnadel-Radius ≥ 17).

Gute Regler (live, alle `bike.*`): Leistung `accel` (show 4.5, PS) · Spitze `topSpeed` (show 3.6, km/h) · Gewicht `weight` (kg) · Bremse `brake` · Grip `grip` · Lenkung `turn` · Schwerkraft `gravity` (m/s²) · Rotation `airPitch` · Whip `airSpin` · Landehilfe `assist`. Strecken-Werte (`track.width`, `track.cornerSpeed`) nur mit `restart: true`.
Helmsicht (`camera: 'ego'`) einstellbar über `bike.cam: { fov: 76, maxFov: 84, head: 0, rumble: 1 }` (Standardwerte): `head` 0–1 = Kopf nickt beim Gas/Bremsen und federt beim Landen nach, `rumble` = Rütteln vom Boden.
Fahrgefühl (freiwillig, ohne Angabe wie bisher): `bike.steerIn` / `bike.steerOut` (Standard 9) = wie weich der Lenker der Tastatur folgt (4/6 = ruhig), `bike.padSteer` (9) dasselbe für Controller, `bike.turnFade` (0.02) = Lenkung wird mit Tempo sanfter, `bike.gasSlip` (0.5) = Seitenhalt-Verlust bei Vollgas in Kurven (nur `track.skill`), `bike.padAssist` = eigene Landehilfe mit Controller (sonst `assist`). Autopilot lenkt immer direkt. `bike.gasUp` (z. B. 6) = Gas geht beim Durchdrücken sofort ganz auf (Arcade; ohne Angabe weich wie bisher).
Große Sprünge mit weitem Tempo-Fenster (nur `track.skill`): `track.landing` (1) = Landehang länger, `track.hit` (0.45) = wo das geplante Tempo aufsetzt; je Sprung auch `long` / `hit`. Beispiel `landing: 2, hit: 0.3, slow: 0.85` = von gut 80 % Tempo bis Vollgas im Hang. Gelände: `track.hills` (1) = Hügel neben der Strecke, `track.base` (1) = wie stark die Strecke selbst rollt. Feste Längen für Geraden (`['S', 280, …]`) gelten als Mindestlänge; ein Layout aus zwei gleichen Hälften schließt immer sauber.

Alpen (Berge, Schnee, Höhenmeter): `world: { berge: true, alpin: true }`, `graphics: { draw: 380 }`, `track: { snow: { from: 7, to: 10.5 }, rand: 0.35, lines: true }` und Geraden mit Steigung:
```js
['S', 260, [{ run: 26, type: 'double', up: 14, h: 2.6, landH: 4.2, fill: true }], { paar: 'quer', grade: 0.06 }],  // rauf
['S', 300, [{ run: 34, type: 'double', up: 15, h: 3.4, schlucht: 9 }, { run: 24, type: 'double', up: 15, h: 3, huette: true }], { paar: 'lang' }],
['S', 260, [{ run: 30, type: 'double', up: 18, h: 4.6, landH: 5.4, gas: 1, fill: true }], { paar: 'quer', grade: -0.06 }], // runter
```

Böden: Gelände `gras_wild`, `gras_kurz`, `waldboden`, `sand`, `schnee`; Fahrbahn `schlamm_reifenspuren`, `schlamm_nass`, `erde_trocken`, `piste_steinig`, `lehm_rissig`, `kies`.
Wüste: Gelände `sand`, Fahrbahn `piste_steinig`, Abend-Himmel. Winter: Gelände `schnee`, Fahrbahn `schlamm_nass`.
Landschaft: `world.berge: { art: 'alpen' | 'lehm' | 'wald' }` = Gebirge passend zum Ort. Boden mischt neben der Fahrbahn von selbst Wiese, Erde und Fels.
Deko-Modelle: `world.scenery: [{ url: 'assets/<name>/model.glb', size: 12, along: 120, side: 18, rotateY: 90 }]`.
Eigene Bäume und Felsen: `world.natur: { fichte: { url: 'assets/<name>/model.glb', hoch: 9 }, birke: …, laub: …, fels: … }` ersetzt die gebauten Pflanzen in der Nähe (bis 40 000 Dreiecke je Modell, leichte Modelle sind weiter zu sehen).

Rennen: `race.opponents` (0–5 KI-Fahrer, 0 = freie Fahrt ohne Gatter) und `race.laps` (1–9). Start: Startgatter mit Ampel, Gas halten beim Fallen = guter Start, erster in Kurve 1 = Holeshot. Ziel → TV-Wiederholung der letzten Runde (Strecken-, Sprung-, Drohnen- und Heli-Kamera, Zeitlupe bei großen Sprüngen) → Ende-Karte mit Platz und Zeiten. R in der Pause zeigt die Wiederholung jederzeit.
Modi: `race.modus: 'ko'` (je Runde fällt der Letzte raus), `'geist'` (eine Runde gegen die eigene Bestfahrt), `'lawine'` (Flucht vom höchsten Punkt auf halber Strecke bis ins Ziel). Karriere mit Sternen: `kampagne` wie in `games/dreckflug-mx/kampagne.js`, je Event ein `patch` mit Strecke und Modus (`strecken.js`: Grube und Wald über `world.ort`); Ziele `erreichen` + `zeit` + `sammeln` mit `tag: 'perfekt'`.
Regler-Gruppe „Rennen“: Gegner `race.opponents` (0–5, `restart: true`, hint '0 = freie Fahrt') · Runden `race.laps` (1–5, `restart: true`).
Streckenrand kommt automatisch: Absteckstäbe + Flatterband, Strohballen/Reifen in Kurven, Banner, Tribünen mit Zuschauern, Fahrerlager, Zielbogen – keine eigenen Teile nötig.
