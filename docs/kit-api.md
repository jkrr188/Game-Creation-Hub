# Kit-API – alles, was ein `game.js` nutzen darf

Kurzfassung des Kits (`src/kit/`). Erst hier nachsehen, dann das passende Rezept in `docs/rezepte/`.
`src/kit` nur öffnen, wenn ein Spiel etwas braucht, das hier fehlt (dann das Kit erweitern und diese Datei mitpflegen).

## 1. Aufbau eines Spiels

```js
// games/<slug>/game.js   (slug: a-z, 0-9, „-“)
import { defineGame } from '../../src/kit/runtime.js'
export default defineGame({ title, pitch, runtime?, style, quality, camera, …, tune: [...], on: { … } })
```
- `defineGame(spec)` gibt nur den Spec zurück. Der Hub lädt ihn über `src/hub/main.js` (`import` + Eintrag in `GAMES`).
- Zwei Laufzeiten:
  - **Auto** (Standard, `runGame` in `runtime.js`): Rapier-Autophysik, Waffen, KI-Gegner, Wellen, Arena oder Modell-Strecke.
  - **Motorrad** (`runtime: 'moto'`, `runMoto` in `moto.js`): prozedurale Motocross-Strecke, Sprünge, Tricks, Runden.
- Vorlage: `games/_vorlage/game.js` (Auto, ohne Wellen). Neues Spiel: `docs/rezepte/neues-spiel.md`.
- Rezepte (`docs/rezepte/`): `motocross.md` · `arena-derby.md` · `drift-platz.md` · `rennstrecke.md` · `neues-spiel.md`.

## 2. Gemeinsame Spec-Felder (beide Laufzeiten)

| Feld | Bedeutung |
|---|---|
| `title`, `pitch` | Name + ein Satz (Hub-Kopf, Startbild). Pflicht. |
| `style` | Start-Stil: `'toon'` · `'lowpoly'` · `'realistic'`. Pflicht (muss existieren). |
| `quality` | `'low'·'medium'·'high'·'ultra'` – der Hub ersetzt das durch die GPU-Stufe. |
| `camera` | Pflicht, Liste. Auto: `'chase'`, `'topdown'`, `'ego'`. Motorrad: `'ego'`, `'chase'`. C wechselt. |
| `keys` | `[[taste, text], …]` – nur Anzeige im Hub. |
| `touchLabels` | 3 Knöpfe `[fire, alt, flip]`, `''` blendet einen aus. Standard `['MG','🚀','↺']`. |
| `assetIdeas` | `{ all, places, ground, sky }`: Suchvorschläge im Hub-Reiter „Assets suchen“. |
| `text` | Freie Texte. Motorrad: als `g.text` in Hooks. Auto: `text.wave(n)` → eigener Wellen-Text. |
| `world.ground` | Boden (§6). |
| `world.sky` | HDRI-Himmel (§6). |
| `world.light` | Sonne in Realistisch (§6). |
| `tune` | Regler im Hub (§5). 6–12 Stück, 2–4 Gruppen. |
| `on` | Hooks (§4). |

## 3. Laufzeit-spezifische Felder

### Auto (`runGame`)
```js
player: { handling: 'arcade'|'drift'|'truck', car: { engine, grip, maxSteer, brake, mass, stiffness, rest, travel, downforce, steerSpeed },
          weapons: ['weapon/roof-mg', 'weapon/rocket-pod'], model?: 'assets/<name>/model.glb' | { url, size, rotateY, y, keepWheels } },
weaponStats: { 'weapon/roof-mg': { dmg, cooldown, spread, range }, 'weapon/rocket-pod': { dmg, splash, speed, ammo, cooldown } },
world: { size: 120, seed: 1, ground, sky, light,
         props: [['prop/ramp', n], ['prop/barrel-explosive', n], ['prop/crate', n], ['nature/rock', n],   // zufällig verteilt
                 { id: 'prop/ramp', pos: [x, z], yaw: 90 }],                                                 // feste Stelle, yaw in Grad
         model?: { url, size: 120 | scale, y, rotateY, collide: true, spawn?: [x,y,z], spawnYaw?, walls?: true, maxTriangles? } },
enemies: [{ prefab: 'vehicle/pickup'|'vehicle/buggy'|'vehicle/boss-truck', ai: 'rammer'|'gunner'|'boss', count: 3 | '2+wave' | '1+2*wave' }],
boss: { prefab: 'vehicle/boss-truck', every: 5 },
rules: { ramDamage: 1, mode?: 'free' },   // 'free' = keine Wellen (Drift, Rennen, Sandkasten)
```
- Fahrverhalten-Presets (`physics.js` `HANDLING`): arcade `engine 2600 grip 2.4 maxSteer 0.55 brake 40`, drift `2400 / 1.25 / 0.65 / 35`, truck `mass 1500 engine 3600 grip 2.0 maxSteer 0.45 brake 60`. `player.car` überschreibt einzeln.
- Waffen: `roof-mg` hitscan (cooldown 0.09, dmg 7, range 90), `rocket-pod` Rakete (cooldown 0.9, dmg 70, splash 7, speed 55, ammo 10). Erste Waffe = Feuer (Maus links/J), zweite = Alt (Maus rechts/K/Q).
- Gegner: pickup 45 HP (Rammer), buggy 30 HP (Drift), boss-truck 420 HP (×1,35). HP + 4 je Welle. KI rammer/gunner (hält 16 m, schießt)/boss.
- Eingabe: W/S Gas/rückwärts, A/D lenken, Leertaste Bremse, Shift Boost (+60 % Motor), R aufrichten, C Kamera, P Pause.
- `world.model` mit `collide: true`: Auto fährt auf dem Modell (Trimesh ≤ 300 k Dreiecke), Spawn automatisch auf der Hauptfläche, Mauern nur mit `walls: true`. `collide: false` = Deko in der Arena.

### Motorrad (`runMoto`, `runtime: 'moto'`)
```js
bike: { topSpeed: 40, accel: 24, cruise: 0.8, brake: 22, turn: 1.6, grip: 16, gravity: 9.81,
        airPitch: 11, airSpin: 5, assist: 2.2, weight: 175, model?: { url, size: 2.1, rotateY, keepWheels, rider: false } },
track: { width: 6, cornerSpeed: 22, runout: 30, surface?: 'lib:…' | { texture, tile, styles },
         segments: [ ['S', länge, [hindernisse]], ['L'|'R', grad, radius], … ] },
world: { ground, sky, light, scenery?: [{ url, size, along, side, rotateY } | { url, size, pos: [x,y,z] }] },
```
- Alle `bike.*` werden jeden Schritt live gelesen (Regler ohne `restart`). `track.*` wird beim Start geplant → Regler mit `restart: true`.
- Runde schließt sich selbst, wenn Kurven netto 360° ergeben (R minus L). Geraden-Länge `0` = automatisch so lang wie nötig.
- Hindernisse auf einer Geraden (`run` = Anlauf davor in m):
  - `{ at: 8, type: 'start' }` Startlinie + Schild mit `title`.
  - `{ run, type: 'double', up, h, landH?, fill?, gas?, bus?, cows?, ring?, name? }` – Weite/Landehang rechnet der Planer aus. `landH > h` Step-up, `< h` Step-down; `fill: true` = Table; `gas: 1` = für Vollgas; `bus: 2` = Busse in der Lücke; `cows: 3`; `ring: true` = Punkte-Ring; `name` = Schild.
  - `{ run, type: 'table', up, top, down, h }`, `{ run, type: 'whoops'|'rollers', n, len, h }`, `{ run, type: 'turbo', speed }` (Schub auf `speed` m/s).
- Eingabe: W Gas (dosiert), Leertaste Vollgas, S Bremse, A/D lenken; in der Luft W/S Salto, A/D Whip, Shift Superman (+A/D Nac-Nac), R zurück auf die Strecke.

## 4. Hooks `on: { name(g, …) }` und `g`

Fehler in Hooks werden abgefangen (Meldung im Spiel), das Spiel läuft weiter.

| Hook | Auto | Motorrad |
|---|---|---|
| `start(g)` | ✔ | ✔ |
| `tick(g, dt)` – jeder Physik-Schritt (1/60 s) | ✔ | ✔ |
| `waveStart(g, n)` · `waveCleared(g, n)` | ✔ | – |
| `kill(g, { target, pos })` – `target.tags.has('boss')`, `target.prefab` | ✔ | – |
| `ram(g, enemy, relSpeed)` · `playerHit(g, dmg, src)` · `pickup(g, 'health'|'ammo')` · `gameOver(g, score)` | ✔ | – |
| `jump(g, { air, flips, spins, name, quality: 0..2, points })` | – | ✔ |
| `crash(g, why)` (`'crash'·'wall'·'hands'·'tree'`) · `hard(g)` · `bus(g)` · `cow(g)` | – | ✔ |
| `lap(g, { lap, time: '1:23.4', best })` – `best`: `true`/`false` = neue Bestzeit (je Spiel gespeichert) | – | ✔ |

`g` (beide): `score`, `combo` (1–8), `over`, `paused`, `rnd()` (Zufall mit Seed), `toast(text, ms)`, `fx`, `enemies()`.
- Auto zusätzlich: `wave`, `time` (s), `info` (eigene HUD-Zeile statt „Welle …“), `player` (`.hp`, `.maxHp`, `.ammo`, `.body` Rapier, `.car.speed()` m/s, `.car.forward()`, `.car.flip()`), `spawn('pickup/health'|'pickup/ammo', {x,z})`, `damage(ent, n, src)`.
- Motorrad zusätzlich: `text` (= `spec.text`), `bike` (`x,y,z`, `speed` m/s, `ground`, `crash`, `yaw`).
- **Eigene Objekte** (beide): Hooks haben keinen direkten Zugriff auf die Szene, nur über `g`:
  - `g.add(obj, { x, z, y?, yaw?, solid? })` → setzt `obj` in die Welt (ohne `y` auf den Boden, `yaw` in Grad) und gibt es zurück. Meshes mit `userData.role` bekommen das Stil-Material und folgen Stilwechseln. `solid: true` = feste Kollision je Mesh (nur Auto). `g.remove(obj)` nimmt es wieder raus.
  - `g.build.*` = fertige Teile (§7): `gate(breite, höhe)`, `ramp(w, l, h)`, `crate(s)`, `barrel()`, `rock(seed, s)`, `tree(s)`, `car(kind, role)`.
  - `g.THREE` = three.js für eigene Formen (kein Import nötig): `const m = new g.THREE.Mesh(new g.THREE.BoxGeometry(2, 1, 8)); m.userData.role = 'wall'; g.add(m, { x: 10, z: 0 })`. Bibliotheks-Look: `applyMat(m, 'beton_roh', { size: 8 })` (§7) vor `g.add`.
  - Am besten in `start(g)` bauen (läuft nach jedem Neustart neu, die Welt ist dann frisch).
- `g.fx`: `spawn(pos, { n, color, speed, size, life, up, glow, gravity })`, `explosion(pos, r)`, `flash(pos, color, intensity, life, dist)`, `shake(a)`, `slowmo(s)`, `hitstop(s)`. `pos` = `{x,y,z}`.

Beispiel Drift-Punkte (Auto, `rules.mode: 'free'`):
```js
tick(g, dt) {
  const p = g.player, v = p.body.linvel(), f = p.car.forward(), sp = Math.hypot(v.x, v.z)
  const slip = sp > 6 ? Math.abs(Math.atan2(f.x * v.z - f.z * v.x, f.x * v.x + f.z * v.z)) : 0
  if (slip > 0.3 && slip < 1.4) g.score += Math.round(sp * slip * dt * 20) * g.combo
  g.info = `Drift ${Math.round(slip * 57)}°`
},
```

## 5. Regler `tune`

`{ group, key, label, min, max, step, show?, unit?, hint?, type?: 'toggle'|'choice', options?: [[wert, text]], invert?, restart?, digits? }`
- `key` = Pfad im Spec (`'bike.topSpeed'`, `'weaponStats.weapon/roof-mg.dmg'`). Der Wert muss im Spec stehen (das ist der Standard).
- Anzeige = Wert × `show` (m/s→km/h `3.6`, rad→° `57.3`, Faktor→% `100`). `invert: true`: Anzeige = `show / Wert`, `min/max` dann in Anzeige-Einheit (Pause → Schuss/s).
- Live wirksam: alles, was die Laufzeit pro Schritt liest (`bike.*`, `weaponStats.*`, `rules.ramDamage`, `boss.every`) und `player.car.*` (per `api.retune`). Sonst `restart: true` (z. B. `player.handling`, `ammo`, `track.*`, `world.*`).
- Eigene Werte (z. B. `drift.points`): im Spec ablegen, `const spec = defineGame({...}); export default spec`, in Hooks `spec.drift.points` lesen → Regler wirkt live.
- Joni-Werte liegen im Browser (`spielwerk-tune:<slug>`). „Übernimm diese Werte fest …“ → Zahlen als neue Standardwerte in `game.js`.

## 6. Welt: Boden, Fahrbahn, Himmel, Licht, Modelle

- **Boden** `world.ground` / **Fahrbahn** `track.surface` (nur Motorrad, Band über der Strecke):
  `'lib:<id>'` · `{ texture: 'lib:<id>' | 'assets/<name>/', tile?, repeat?, tint?, metal?, styles?: ['realistic'] }`.
  `tile` = Meter je Kachel (Bibliothek ohne tile = echte Größe `scale_m`); Auto auch `repeat` = Kacheln über die Arena. `styles` = nur in diesen Stilen, sonst gemalter Stil-Boden. Realistisch nutzt Farbe+Normal+Rauheit+AO, Toon/Low-Poly nur Farbe, leicht getönt. Auf einer Modell-Strecke gibt es keinen eigenen Boden.
- **Himmel** `world.sky`: `{ hdri: 'lib:mittag_wolken' | 'lib:abendrot' | 'assets/<name>/sky.hdr', intensity: 1, background: true, rotateY: grad, styles? }`. Hintergrund in allen Stilen, Licht/Spiegelung voll in Realistisch, halb in Low-Poly, Nebelfarbe vom Horizont.
- **Sonne** `world.light` (nur Realistisch): `{ elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4, exposure?, sky?: hemi-farbe, fog?: faktor }`. Standard elevation 52, azimuth 56. Goldene Stunde 12–18°, Sonne seitlich zur Kamera; Abend-HDRI → `fog: 0.3–0.5`, `exposure ≈ 0.85`.
  - Mittag: `sky: { hdri: 'lib:mittag_wolken' }, light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 }`
  - Abend: `sky: { hdri: 'lib:abendrot', intensity: 0.55, rotateY: 95 }, light: { elevation: 16, azimuth: 35, color: 0xffb070, intensity: 4.6, exposure: 0.85, fog: 0.35 }`
- **Modelle** (Pfade relativ zu `games/<slug>/`, nur eigene Dateien, kein Draco/Meshopt): Spec `player.model` / `bike.model` / `world.model` / `world.scenery`, im Code `loadModel(url, { spec, size | scale, fit?, rotateY, y, ground, shadows })` aus `assets.js` → `THREE.Group`. Richtgrößen: Motorrad 2,1 m, Auto 4,5 m, Helm 0,3 m.
- Download-Ordner `games/<slug>/assets/<name>/` mit `herkunft.json` (`kind`, `maps`) + Zeile in `CREDITS.md` (muss bleiben): Modell `model.glb`/`model.gltf`, Boden `color.jpg` (+ `normal.jpg`, `rough.jpg`, `ao.jpg`), Himmel `sky.hdr`. Fehlt eine Datei: Standard bleibt, Meldung im Spiel + Fehlerkarte im Chat.

## 7. Materialien im Code (`src/kit/materials.js`)

```js
import { mat, applyMat, LIBRARY, libEntry } from '../../src/kit/materials.js'
applyMat(mesh, 'backstein_rot', { size: 4 })        // bleibt beim Stilwechsel erhalten (empfohlen)
mesh.material = mat('rost', { size: 2, tint: 0xffddcc, metal: 0.6 })  // einmalig, Stil = aktueller
```
- `size` = Meter, die UV 0..1 abdecken (Box 4 m → 4; UVs schon in Metern → 1). `tile` = Meter je Kachel (Standard `scale_m`). `tint`, `metal`, `style`, `role` (Stil-Rolle, Standard `'wall'`).
- Stil-Rollen (Farbe je Stil, `styles.js`): `ground wall ramp player enemy boss wheel glass barrel crate metal rock tree trunk`. Eigene Meshes: `mesh.userData.role = 'metal'` (+ `userData.matOpts = { color }`) → Material folgt dem Stil.
- Eingebaute Modelle (`models.js`): `buildCar(kind, role)`, `buildRoofGun()`, `buildBarrel()`, `buildCrate(s)`, `buildRamp(w, l, h)`, `buildRock(seed, s)`, `buildTree(s)`, `buildPickup(kind)`, `buildGate(w, h)`. In Hooks als `g.build.*`.
- Wichtig: Ein Mesh erscheint erst mit `g.add(mesh, …)` (§4). `applyMat`/`mat` nur färben, nicht hinzufügen.

### Bibliothek: alle IDs (`lib:<id>`, Kachelgröße in m)
<!-- lib:start (automatisch aus assets/library/library.json – node tests/docs.mjs --fix) -->
- **gelaende** (13): `erde_trocken` 2 · `schlamm_nass` 1.3 · `schlamm_reifenspuren` 2.25 · `piste_steinig` 2 · `kies` 2 · `waldboden` 3 · `gras_kurz` 2.51 · `gras_wild` 2 · `sand` 1.5 · `fels` 2.7 · `lehm_rissig` 1.5 · `schnee` 2 · `fels_bemoost` 3
- **stadt** (13): `asphalt_neu` 2.1 · `asphalt_alt` 3 · `asphalt_nass` 3 · `strasse_flicken` 2.2 · `beton_glatt` 3 · `beton_roh` 2.71 · `gehwegplatten` 1.8 · `betonpflaster` 1.92 · `kopfstein` 1.5 · `klinkerpflaster` 2 · `riffelblech` 0.5 · `kies_parkplatz` 2 · `beton_gestrichen` 4
- **aussen** (12): `backstein_rot` 1.4 · `backstein_hell` 1.5 · `putz_sauber` 2 · `putz_schmutzig` 2 · `holz_fassade` 1.57 · `wellblech` 2.7 · `dachziegel` 2.5 · `schieferdach` 3 · `betonstein_wand` 2 · `steinmauer` 2 · `metall_fassade` 2 · `rost` 1
- **innen** (15): `eiche_dielen` 1.7 · `parkett` 3.4 · `laminat` 1.7 · `bodenfliesen` 3 · `badfliesen` 2 · `fliesen_weiss` 1.27 · `teppich` 0.6 · `wand_gestrichen` 3 · `tapete_alt` 2.5 · `moebelholz` 0.6 · `holz_dunkel` 2 · `marmor` 1.5 · `polsterstoff` 0.28 · `leder` 0.4 · `metall_gebuerstet` 0.5
- **himmel** (2, nur `world.sky.hdri`): `abendrot` · `mittag_wolken`
<!-- lib:end -->

## 8. Stile, Grafikstufen, Fotomodus

- Stile (`styles.js`): Toon (knallig, Stufen-Schatten), Low-Poly (flach, Pastell), Realistisch (PBR, HDRI, Sonne). Joni wechselt live; ein Spiel nennt nur Rollen, nie feste Materialien.
- Stufen (`tiers.js`): Niedrig (keine Schatten/Nachbearbeitung) · Mittel · Hoch (GTAO, Kino-Farben, Vignette) · Ultra (4K-Schatten, Überabtastung, SMAA, Bewegungsunschärfe). Automatisch nach GPU, Test erzwingt mit `#q=ultra`.
- Nachbearbeitung (`post.js`) läuft automatisch – ein Spiel muss nichts tun. Schön in Realistisch + Ultra = passender HDRI + Sonne + Bibliotheks-Böden.
- Fotomodus: Taste F / Ansicht → „Fotomodus starten“ (Esc raus).

## 9. Laufzeit-Objekt (für Hub/Tests, nicht für Hooks)

`runGame`/`runMoto` geben zurück: `init(restore)`, `step(dt)`, `render(dt)`, `setInput(i)`, `setStyle(s)`, `setQuality(q)`, `setCamera(c)`, `style`, `quality`, `camera`, `cameras`, `state()`, `g`, `player()`, `setGround(v)`, `setSky(v)`, `world()`, `dispose()`. Nur Auto: `retune(key)`. Nur Motorrad: `setTrackSurface(v)`, `bikeModel()`. Der Hub ruft `retune(key, value)` nach jedem Regler ohne `restart`.

## 10. Regeln (hart)

- Nichts per CDN, keine `fetch` an fremde Hosts. Assets nur CC0/CC-BY/MIT + `CREDITS.md`.
- `localStorage` nur in `try/catch`. Audio/Pointer-Lock nur aus Klick-Handlern. Physik nur in festen 1/60-s-Schritten (`tick` läuft darin).
- Texte für Joni: Deutsch, kurz.
