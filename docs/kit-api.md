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
- Optionales `artStyles` gruppiert die eigens gestalteten Stile unter dem Spielnamen in der Ansicht. Ein Eintrag wie `artStyles: { realistic: { name: 'Alpine MX', description: 'Kühles Grün und Naturlicht' } }` verwendet den vorhandenen Hub-Stil als Basis. Unbekannte IDs werden übersprungen. Die Reihenfolge entspricht dem Objekt. Die Auswahl wird lokal pro Spiel gespeichert. Ohne Einträge bleibt die bisherige Einteilung erhalten.
- MX nutzt zusätzlich `accent` (CSS-Farbe), `grass`, `road`, `leaves` und `kit` (Hexzahlen) für Menü, Gelände, Vegetation und Ausrüstung. Vorschauen liegen im Spielordner unter `assets/looks/<id>.jpg`.
- Laufzeiten:
  - **Auto** (Standard, `runGame` in `runtime.js`): Rapier-Autophysik, Waffen, KI-Gegner, Wellen, Arena oder Modell-Strecke.
  - **Motorrad** (`runtime: 'moto'`, `runMoto` in `moto.js`): prozedurale Motocross-Strecke, Sprünge, Tricks, Rennen gegen KI-Fahrer mit Startgatter, TV-Wiederholung (Teile in `moto/`: `bike.js` Motorrad + Fahrer + Bedienteile (Hebel, Griffe, Züge), `koerper.js` Fahrer-Körper (Helm mit Brille und Schirm, bedrucktes Trikot, Hose, Stiefel, Farben aus `TEAMS`), `ausruestung.js` Handschuhe, Ärmel, Stoff- und Lackmaterial mit Dreck für eigene Motorrad-Modelle, `deko.js` Streckenrand/Tribünen/Fahrerlager, `race.js` KI + Aufzeichnung + Regie, `hud.js`).
  - **Downhill** (`runtime: 'trail'` + `route.bike: true`, `runTrail` in `trail.js`, Physik `trail-math.js`): Abfahrt mit Toren und Sprüngen. `route: { length, max, width, grip, variant }` (`variant` 0 ruhig · 1 kurvig · 2 viele Kuppen; aus `world.seed` + `route` entsteht der Schlüssel der Bestzeit), `fahrt: { antritt, sprung, bremse }` (live, optional).
  - **Rallye** (`runtime: 'trail'` + `route.bike: false`, `runRally` in `rally/`): Wertungsprüfung auf Zeit. `dynamics.js` Einspurmodell (Reifen mit Grenzbereich, Reibungskreis je Achse, Lastwechsel, Allrad, Handbremse hinten, Gegenlenk-Hilfe `route.assist`, Lenkgefühl `route.steer`), `interior.js` Cockpit (Lenkrad mit Händen, Käfig, Instrumente, `EYE`), Kamera `Cockpit`/`Haube` mit Kopfbewegung `route.head` und Sichtfeld `route.fov` (alle live).
  - **Zu Fuß / Ego-Shooter** (`runtime: 'foot'`, `runFoot` in `foot/index.js`): Laufen, Rutschen, Lehnen, Waffen mit Aufsätzen, Soldaten-KI in Trupps, Stadtviertel + begehbare Häuser (Bau-Kit §11), Kampagne mit Missionen (§12).
  - **Hüpfspiel / 3D-Jump'n'Run** (`runtime: 'huepf'`, `runHuepf` in `huepf/index.js`): Spielfigur Pip, Doppel-/Wandsprung, Dash, Stampfer, Level aus Bausteinen (Inseln, Plattformen, Sterne, Checkpoints, Ziel-Portal), Bestzeit + Geist.
- Vorlage: `games/_vorlage/game.js` (Auto, ohne Wellen). Neues Spiel: `docs/rezepte/neues-spiel.md`.
- Rezepte (`docs/rezepte/`): `motocross.md` · `arena-derby.md` · `drift-platz.md` · `rennstrecke.md` · `ego-shooter.md` · [`kampagne.md`](rezepte/kampagne.md) · [`huepfspiel.md`](rezepte/huepfspiel.md) · `neues-spiel.md`.
- Beispiel Ego-Shooter: `games/haeuserkampf/` (Kampagne mit sechs Einsätzen: `game.js` Spec, `kampagne.js`, `missionen/m1.js`–`m6.js`, `orte.js` Plätze aus dem Viertel; Sterne, Freischaltungen, Waffenschrank). `strasse.js` = Straßenschlacht als Fabrik `street(arcade, { kampagne })`; Straßenrausch (`games/strassenrausch`) nutzt sie mit eigener Kampagne. Zweite Kampagne ohne Stadt: `games/nachtflut/` (Insel, Wellen in `insel.js`).
- Beispiel Hüpfspiel: `games/sternensprung/` (drei Level in `level/*.js` als Kampagne `kampagne.js`: Abendrot-Inseln, Wolkenbrücken, Sternturm; Sterne, Checkpoints, Portal, Bestzeit + Geist je Level).

## 2. Gemeinsame Spec-Felder (alle Laufzeiten)

| Feld | Bedeutung |
|---|---|
| `title`, `pitch` | Name + ein Satz (Hub-Kopf, Startbild). Pflicht. |
| `style` | Start-Stil (Art-Style, §8): `'realistic'` · `'toon'` · `'comic'` · `'lowpoly'` · `'miniatur'` · `'retro'` · `'gemalt'` · `'aquarell'` · `'noir'` · `'neon'` · `'regen'` · `'goldstunde'` · `'endzeit'` · `'frost'` · `'nebel'` (alt `'pixel'` = `'retro'`). Pflicht. |
| `graphics` | Grafik-Standard des Spiels: `{ preset: 'rennspiel' }` (+ einzelne Werte, z. B. `bloomAmt: 140`, Schlüssel wie in §8). Optional. |
| `quality` | `'low'·'medium'·'high'·'ultra'·'kino'` – der Hub ersetzt das durch die GPU-Stufe. |
| `camera` | Pflicht, Liste. Auto: `'chase'`, `'topdown'`, `'ego'`. Motorrad: `'ego'`, `'chase'`. Zu Fuß: `['ego']`. C wechselt. |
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
bike: { topSpeed: 40, accel: 24, cruise: 0.9, brake: 22, turn: 1.6, grip: 16, gravity: 9.81,
        airPitch: 11, airSpin: 5, assist: 2.2, weight: 175, model?: { url, size: 2.1, rotateY, keepWheels, rider: false } },
track: { width: 6, cornerSpeed: 22, runout: 30, surface?: 'lib:…' | { texture, tile, styles },
         segments: [ ['S', länge, [hindernisse]], ['L'|'R', grad, radius], … ] },
world: { ground, sky, light, scenery?: [{ url, size, along, side, rotateY } | { url, size, pos: [x,y,z] }] },
race: { opponents: 4, laps: 3 },   // 0 Gegner = freie Fahrt ohne Gatter (Regler „Gegner“/„Runden“ mit restart: true) · models: [{ url, rotateY }] = eigene Gegner-Motorräder, reihum
```
- Alle `bike.*` werden jeden Schritt live gelesen (Regler ohne `restart`). `track.*` wird beim Start geplant → Regler mit `restart: true`.
- Runde schließt sich selbst, wenn Kurven netto 360° ergeben (R minus L). Geraden-Länge `0` = automatisch so lang wie nötig.
- Hindernisse auf einer Geraden (`run` = Anlauf davor in m):
  - `{ at: 8, type: 'start' }` Startlinie + Schild mit `title`.
  - `{ run, type: 'double', up, h, landH?, fill?, gas?, bus?, cows?, ring?, name? }` – Weite/Landehang rechnet der Planer aus. `landH > h` Step-up, `< h` Step-down; `fill: true` = Table; `gas: 1` = für Vollgas; `bus: 2` = Busse in der Lücke; `cows: 3`; `ring: true` = Punkte-Ring; `name` = Schild.
  - `{ run, type: 'table', up, top, down, h }`, `{ run, type: 'whoops'|'rollers', n, len, h }`, `{ run, type: 'turbo', speed }` (Schub auf `speed` m/s).
- `track.skill: true` = anspruchsvolle Strecke: Kurventempo folgt aus Radius + Grip (R 18 ≈ 60 km/h, R 24 ≈ 72), weniger Spurhilfe, Vollgas kostet in Kurven Seitenhalt, neben der Strecke ist es sehr langsam. Jeder `double` wird für das Tempo gebaut, das nach der Kurve davor mit Vollgas möglich ist; `slow: 0.7` = nur 70 % davon (bremsen, orange Tafel). Tempo-Fenster `min`–`max` steht auf Tafel und HUD, zu kurz/zu weit kostet Schwung. Saubere Kurve +200. `cornerSpeed` zählt dann nicht. `track.version` hochzählen = neue Bestzeit.
- Alpen-Strecke (alles freiwillig, Beispiel `games/dreckflug-mx/game.js`; Track Builder und Jump Lab lassen es weg):
  - Vierter Wert einer Geraden `['S', länge, […], { grade: 0.06, paar: 'lang' }]`: `grade` = Steigung (0.06 = 6 % bergauf; bergauf und bergab müssen sich aufheben), `paar` = alle Geraden mit demselben Namen werden gleich lang.
  - `track.snow: { from, to }` = Schneegrenze in m über dem Start (Boden mischt Wiese, Fels, Erde und Schnee; verschneite Fichten, Schnee statt Dreck in der Luft). `track.rand` (1) = Höhe der Hügel am Kartenrand. `track.hell` (1) = Fahrbahn-Bild aufhellen.
  - `track.lines: true` = Fahrlinien: festgefahrene dunkle Spuren in Kurven (außen im Anlieger +16 % Seitenhalt, innen +9 %), helle lose Mitte −6 %.
  - `track.bank: 0.5` = steile, hohle Anlieger (Neigung in der Mitte, außen 1,8-fach) mit weichem Ein- und Auslauf (28 m vor und hinter der Kurve): außen mehr Seitenhalt, der Hang trägt zurück in die Kurve. Ohne Angabe 0,46 gerade.
  - `double` mit `schlucht: 9` = 9 m tiefer Graben mit Bach in der Lücke (Sturz mit Grund `'schlucht'`, danach geht es vor dem Sprung weiter), mit `huette: true` = Almhütte in der Lücke, Dach befahrbar (Hook `huette(g)`).
  - `world.berge: true | { hoehe, seed }` = Bergkette mit Schneekappen ringsum (dazu `graphics.draw` ab rund 300), `world.alpin: true` = Almhütten, Holzstapel, Seilbahn.
- `bike.model` / `race.models` mit `zerlegen: true` (`moto/zerlegen.js`): für Modelle, die nur nach Farbe getrennt sind. Räder und Lenker werden beim Laden abgetrennt, das Modell auf 180 k (Gegner 45 k) Dreiecke vereinfacht. `farbe: 0x1650c8` färbt alles Rote um. Beispiel `games/dreckflug-mx/game.js`.
- `bike.whipFlat` (0) = so viel flacher legt sich das Motorrad im Whip zusätzlich hin (0.5 = deutlich). Whip-Punkte wachsen mit der Zeit im Querstand, lange Wheelies geben alle 25 m einen Bonus.
- `bike.cruise` = Gasstellung, für die der Planer normale Sprünge auslegt (W halten ist immer Vollgas); 0.9 lässt Vollgas noch im Landehang ankommen.
- Eingabe: W Gas (antippen = dosieren, halten = Vollgas), S Bremse, Leertaste Handbremse (Heck rutscht), Shift zurücklehnen (mit Gas: Wheelie, hält sich selbst), A/D lenken; in der Luft W/S Salto, A/D Whip (Motorrad legt sich flach, Lenker dagegen; `airSpin` = Tempo + Weite, `assist` holt es vor der Landung zurück), E Superman (+A/D Nac-Nac), R zurück auf die Strecke. Eigene Modelle lenken sichtbar, wenn ihre Gruppen `fork…`, `throttle…`, `front_wheel…` heißen; die Griffe werden dabei ausgemessen, die Handschuhe schließen sich um die Stange.
- Rennen (`race.opponents` 1–5): Startgatter mit Ampel 3·2·1 (Gas halten = guter Start, Tacho mit Drehzahl, Gas und Gang, Holeshot +500), KI mit eigener Linie, Können ±6 %, Fahrfehlern, sanftem Gummiband und Abstand zueinander, Stürze (Motorrad überschlägt sich) + Aufsteigen, Rempler; HUD Platz x/n, Runde, Zeit, Bestrunde (Browser), TV-Rangliste. Ziel → `finish`-Hook → TV-Wiederholung der letzten Runde (Kinobalken, Zeitlupe in der Luft, Leertaste/Tippen = weiter) → Ende-Karte mit Zeiten, „Wiederholung ansehen“ + „Nochmal“. R in der Pause = Wiederholung bis jetzt.
- Rückgabe zusätzlich `moto`: `skipStart()`, `race()` (Phase `'start'|'race'|'ziel'|'frei'`, Platz, Gegner, Ergebnis), `finishNow()`, `replay` (`start/stop/on/t/range/shot/seek(t)`), `recorded()`, `view({ x,y,z,tx,ty,tz,fov } | null)` feste Kamera, `autopilot(on)`, `spots()` (Gatter, Ziel, Fahrerlager, Kameras, Sprünge).

### Zu Fuß (`runFoot`, `runtime: 'foot'`) – Ego-Shooter, Stadt, Häuser
```js
import { footSetup } from '../../src/kit/foot/data.js'
export default defineGame({ title, pitch, style: 'realistic', ...footSetup({ main: 'gewehr' }),   // runtime, camera, player, weapons, loadout, enemies, tune, keys
  world: { zeit: 'tag'|'abend'|'nacht', ground, sky?, light?,                                  // zeit = fertige Stimmung (Himmel+Sonne+Fenster-/Laternenlicht)
           viertel?: { seed, bloecke: [3, 3], begehbar: 0.35, … },  haeuser?: [{ seed, x, z, yaw, etagen }],   // Bau-Kit §11, haeuser-yaw in rad!
           nacht?: 0..1, nass?: 0..1, rand: 2, umland: true, platz: 25,                                          // siehe unten
           size: 80, cover: 8, squad: 'stadt'|'wald'|'wueste', walls: true, wallMat: 'lib:betonstein_wand',  // Platz ohne Stadt
           blocks: [{ pos: [x, z], size: [w, h, d], yaw, mat: 'lib:beton_glatt'|'crate', y?, cover? },
                    { type: 'stairs', pos, yaw, steps: 8, rise: 0.18, run: 0.3, width: 1.6, mat }, { type: 'ramp', pos, yaw, size: [w, h, l], mat }],
           model?: { url, size, … } },                       // wie Auto: begehbares Modell (Trimesh)
  enemies: { hp: 100, damage: 9, accuracy: 0.5, reaction: 0.55, sight: 48, speed: 3.4, burst: 4, cover: true, drop: 0.45,
             place: [{ pos: [x, z] | [x, y, z], yaw, patrol: [[x, z], …], hold, hp, squad }], waves: { count: '2+wave', max: 10 }, spawns: [[x, z], …] },
  rules: { mode?: 'free', difficulty?: 'leicht'|'normal'|'schwer' } })   // 'free' = keine Wellen; ohne place → Wellen
```
- `footSetup({ main, weapons, attach, on })` = fertiger Baustein **inkl. 12 Regler** (Waffe: Schaden, Feuerrate, Rückstoß, Magazin, Nachladen · bis 3 Aufsätze als Schalter, `on` zuerst · Spieler: Tempo, Sprung, Sichtfeld · Gegner: Treffsicherheit). Mit eigener `attach`-Liste bis 4 Aufsätze (13 Regler). Alle live.
- Waffen (`spec.weapons.<id>` überschreibt einzeln): `pistole` · `gewehr` (Dauer/Feuerstoß/Einzel) · `schrotflinte` (9 Schrot) · `scharfschuetze` (Fernrohr ab Werk) · `granate` (Wurfbahn beim Halten) · `mp` (schnell, beweglich) · `mg` (80 Schuss, schwer) · `dmr` (Präzisionsgewehr, Einzelfeuer) · `raketenwerfer`. Werte: `dmg rpm mag reserve reload spread ads kick:[hoch, seite] recoil range falloff fov adsTime mobility pellets splash`, dazu `push` (Stoß im Bild, 0,55), `car` (Faktor gegen Autos, 1) und `pierce` (Durchschlag, s. u.).
- **Trefferzonen** (`ZONEN` in `foot/waffen.js`): Kopf ×2 · Rumpf ×1 · Beine ×0,8; Panzerplatten (`typ: 'schwer'`) klingen und blitzen anders, zählen aber wie Rumpf. **Durchschlag** `weapons.<id>.pierce: n` (Scharfschützengewehr 1): die Kugel geht durch n Gegner oder dünne Deckung (Türen, Bretter, Bleche bis 25 cm), danach mit 60 % Schaden; Autos halten immer.
- Aufsätze `spec.loadout.<waffe>.<aufsatz>: true`, je Einbauplatz wirkt einer (der erste in der Liste): Optik `zielfernrohr` · `rotpunkt` | Mündung `schalldaempfer` (leise, −10 % Schaden) · `muendungsbremse` (−32 % Rückstoß, lauter) | Magazin `erweitertes_magazin` (+50 %) · `schnellmagazin` (−32 % Nachladezeit) | `griff` (−38 % Rückstoß) | `laser` | `panzermunition` (+15 % Schaden, Autos ×2). Welcher wo passt: `ATTACHMENTS[…].fits` in `foot/data.js`. `loadout.weapons` = Slots 1–9, `loadout.start`.
- **Waffenschrank** (Taste E, Handy SCHRANK; Spiel steht still): `loadout.schrank: true | ['gewehr', 'mp', …]` = Waffen zur Wahl, `loadout.max` = gleichzeitig (3, Granate zählt nicht). Zeigt Werte mit/ohne Aufsätze; volle Tasche → ersetzt die Waffe in der Hand. Wahl im Browser (`spielwerk-schrank:<slug>`), schreibt `spec.loadout`. Neue Waffen kommen einmal voll, danach zählt der eigene Vorrat.
- `player`: `hp speed sprint crouch jump gravity fov regen regenDelay stamina sens spawn: [x, z] yaw` (Grad, 0 = Blick nach −z). Live, außer `hp` (Neustart). `fov` gilt waagrecht, wenn das Bild hochkant ist (Handy).
- **Bewegung** (automatisch): **Rutschen** = im Sprint ducken (0,75 s, Richtung liegt fest, Sprung nimmt das Tempo mit); **Lehnen** = beim Zielen Q/E (Auge 0,38 m zur Seite, Gegner sehen den Kopf dort; nicht im Sprint); Sprung-Puffer, Kanten-Gnade, Hochziehen an Kanten. Für Tests und Bot: Eingabe `lean` (−1…1), `use`, `crouch`, `sprint`; Zustand `player().slideT`, `.lean`.
- **Benutzen** (E halten, Handy-Knopf BENUTZEN erscheint nur am Ziel): Ereignis `use` (§4) – antwortet ein Hörer mit `true`, bleibt der Waffenschrank zu. Missions-Ziele vom Typ `benutzen` (§12) nutzen das von selbst.
- **Schwierigkeit** `rules.difficulty` (`SCHWIERIGKEIT` in `foot/data.js`, je Schritt gelesen): `leicht` „Rekrut“ · `normal` „Soldat“ · `schwer` „Veteran“ – Faktoren auf Schaden, Treffsicherheit, Reaktion, Leben, Truppgröße (`anzahl`), Erholung und Punkte. Die Zahlen im Spec bleiben stehen; in Hooks `g.schwierigkeit`.
- Mit `world.viertel`/`haeuser`: Boden, Wände, Treppen, Türen kommen aus dem Bau-Kit; Türen gehen für Spieler und Gegner auf; Glas hält Laufen auf, nicht Kugeln. Rand = unsichtbare Mauer `world.rand` m innerhalb der Grenze (Standard 2), außen Kulisse-Viertel (ab Mittel) + ferner Häuserring (alle Stufen), `world.umland: false` = beides aus. `world.ground` = Boden ringsum. `world.nacht` (0–1) überschreibt den Nacht-Wert von `zeit`. `world.nass` (0–1, live) = nasse Straße mit spiegelnden Pfützen (nur Stil Realistisch, ab Mittel).
  - **Ohne `player.spawn`**: Viertel → Start auf einer Kreuzung, nur Häuser → vor der Haustür des ersten Hauses (Blick zur Stadtmitte/zum Haus). Wellen ohne `enemies.spawns` kommen von Gehweg-/Hof-Plätzen des Viertels (nie auf Dächern).
  - **Nur `world.haeuser`** (ohne Viertel): Grenze = Haus + `world.platz` m ringsum (Standard 25), Gelände auf Höhe 0. `g.city` ist dann `null` → Räume über `g.houses[i].spawns`.
  - Weitere Werte: `enemies.squad` (Uniform `'stadt'|'wald'|'wueste'`), `enemies.uniform` (eigene Uniform und Name je Typ: `{ soldat: { squad: 'pol_streife', name: 'Streife' }, … }`; erfundene Sonderpolizei: `pol_streife`, `pol_greifer`, `pol_schwer`, `pol_schild`, `pol_schuetze`, neue Uniformen als Zeile in `SQUADS` in `foot/figur.js`), `enemies.drop` (Anteil Munitionskisten, 0,45), `enemies.cover` (Deckung suchen).
  - Spielgefühl (automatisch): Getroffene oder knapp verfehlte Soldaten gehen in Deckung, ducken sich und zielen schlechter (Niederhalten). Schüsse mit Druck-Schlag, Hall und Häuser-Echo (drinnen kurzer Hall), Mündungsrauch, Staubwolken beim Einschlag. Voll im Visier steht die Waffe still auf der Bildmitte (nur Rückstoß nach hinten); Zielen/Schießen bricht Sprinten ab; Klicks kurz vor Ende der Schusspause zählen. Gegner laufen in der Stadt über die Straßen, weichen Hindernissen aus, schießen nach Sichtverlust kurz nieder.
  - **Ego-Ansicht** (automatisch): `foot/viewmodel.js` führt Waffe und zwei Arme. Waffen stehen in `foot/guns.js` (`BUILD.<id>(p, aufsaetze)` → `{ muzzle, eject, laser, sightY, hip, adsZ, hand }`, Bauteile in `foot/waffenteile.js`), `hand` = Griffpunkte je Hand (`rechts`, `links`, `mag`, `spann`, `lade`, `kammer`: Mitte `m`, Fingerrichtung, Handfläche, `haltung` aus `foot/haende.js`). Bewegliche Teile über `{ group: 'mag' | 'slide' | 'pump' | 'bolt' | 'spann' | 'verschluss' | 'rocket' | 'patrone' }`. Eigenes Sichtfeld (`VM_FOV`), im Visier liegen Kimme und Korn exakt auf der Bildmitte. Ego-Materialien = Schlüssel + `#vm` in `foot/mats.js` (Kantenabrieb und Verdeckung aus dem Attribut `vw`, das `new Parts({ vw: true })` selbst rechnet). `S.viewmodel.vorbau(waffen)` baut Waffen im Voraus. Handarbeit der Rebellen: `wickel` (Klebeband), `stoffband` (Stoff mit Knoten), `zeichen` (aufgemaltes Zeichen) in `foot/waffenteile.js`. `#vm`-Materialien schneiden erst 1,2 cm vor dem Auge ab statt bei 10 cm (`nahSchnitt`), die Waffe kann hinten also nicht aufreißen. Retro und Low-Poly bauen Waffe und Hände grob (`grobGebaut` in `foot/parts.js`, `grobStil` in `foot/guns.js`).
  - **Einschläge**: `S.effekte.impact(ort, normale, art, klang, dist, gross)` mit Art `stein` · `metall` · `holz` · `glas` · `erde` · `gras` · `kies` · `koerper` (Staub, Splitter, Funken, eigenes Loch-Bild), `S.effekte.explosion(ort, radius)`. Teilchen aus festen Feldern (`foot/teilchen.js`: `staub`, `funkeln`, `splitter`, `feuer`; Menge folgt „Partikel“ in Ansicht → Details).
  - Gegner-Arten (`TYPEN` in `foot/data.js`): `typ: 'soldat'` · `'schwer'` (Panzerplatten, 3,2× Leben, lange Salven, geht nicht in Deckung) · `'sturm'` (schnell, drängt nach vorn) · `'schild'` (Schild fängt Kugeln von vorn; Lücken: Unterschenkel, Seite, Rücken, und solange er schießt – schwere Treffer drücken ihn auf, nach 320 Schaden zerbricht er) · `'schuetze'` (hält gut 30 m Abstand; sein Zielfernrohr blitzt vor jedem Schuss eine Sekunde auf). Wer zusammen aufgestellt wird (oder dasselbe `trupp: 'name'` trägt), teilt sich Rollen (einer hält nieder, ab drei Mann flankiert einer, der Rest rückt vor); in Häusern laufen Gegner über ein Wegenetz aus Türen und Treppen (`foot.nav()`), sie werfen Granaten auf Spieler, die in Deckung bleiben.
  - Autos des Viertels: Haube 0,92 m (drüberschießen geht), 420 HP; unter der Hälfte qualmen sie, bei 0 brennen sie ~2 s und explodieren (5,5 m, auch Kettenreaktion), das Wrack bleibt Deckung. Liste `g.cars`, Hook `car(g, auto)`.
  - Stile: Taste **T** schaltet durch `styleKeys` (Standard Realistisch → Neon-Nacht → Comic); Neon und Comic haben eigene Uniformen (`setSquad`), Comic dazu „PENG!“-Schriftzüge. Leuchtpunkte an Kimme/Korn: Material `sight` in `foot/mats.js`.
  - Leistung: Rauch/Staub = ein Instanz-Mesh, Blitz-Lichter fest angelegt (kein Haken beim ersten Schuss), Sonnenschatten jedes zweite Bild (außer Kino).
- Eingabe: WASD, Maus (Klick fängt die Maus), links schießen, rechts zielen, Leertaste, Shift sprinten, C/Strg ducken, Shift dann C rutschen, Q/E beim Zielen lehnen, R nachladen, 1–9/Rad Waffe, G Granate, B Feuermodus, E benutzen (halten) · sonst Waffenschrank, T Stil. Handy: Stick links, rechts wischen = umsehen, FEUER · ZIEL · ⤒ · ▼ · LADEN · WAFFE · GRAN · SCHRANK · BENUTZEN (kein Lehnen). Gamepad: Sticks, LT zielen, RT feuern, A springen, B ducken, X laden, Y Waffe, RB Granate, LB benutzen, L3 sprinten, Steuerkreuz ←/→ lehnen, Start Pause.

### Hüpfspiel (`runHuepf`, `runtime: 'huepf'`) – 3D-Jump'n'Run
```js
import { huepfSetup } from '../../src/kit/huepf/data.js'
export default defineGame({ title, pitch, style: 'toon', ...huepfSetup(),        // runtime, camera, player, cam, world, 13 Regler, keys
  world: { ...huepfSetup().world, ground: 'lib:gras_kurz', sky: { hdri: 'lib:abendrot', rotateY }, light },  // Bild auf Gras nur in Realistisch
  level: { start: [x, y, z], yaw: 0, ziel: [x, y, z], zielYaw: 0, tief?, seed?, kulisse?: true, wolken?: true,
    teile: [{ typ: 'insel', pos: [0, 0, 0], r: 10 }, { typ: 'stern', pos: [0, 1.3, -4] }, …] } })
```
- `huepfSetup({ dash, doubleJump })`. Lauf-Gefühl fertig: Anlauf-Kurve, Kanten-Gnade (`coyote`), Sprung-Puffer, Taste halten = höher, Doppelsprung mit Salto, Rutschbremse beim Umdrehen (+ Sprung = Salto ×1,4 höher), Dash (auch 1× in der Luft), Wandrutschen + Wandsprung, Stampfer (zerschlägt Wackel-Platten, Trampolin ×1,4), Stauchen beim Landen, Staub, Sterne/Münzen ziehen in der Nähe zur Figur, Sterne glitzern, Kamera mit Kollision + Nachführen + Blick voraus (schaut über Abgründen etwas von oben), Kreis-Schatten.
- `player`: `speed accel airControl jumpHeight doubleJump doubleJumpHeight gravity fallMul maxFall coyote buffer dash dashTime wallJump pound` · `cam`: `distance height align fov` · `world`: `platformSpeed hazards ghost` – alles live; dazu `world.fogColor` (Nebelfarbe passend zum Himmel, z. B. Abendrot `0xf2c4b4`; Toon mit Himmel-HDRI nutzt Neutral-Tonemapping, damit das Sonnenleuchten nicht weiß ausbrennt).
- `pos` = Oberkante (Plattformen) bzw. Fußpunkt (Rest), in m, y nach oben. `yaw`/`dreh` in Grad. Reihen: `bis: [x, y, z], n: 5, bogen: 1` legt `n` Stück von `pos` bis `bis` (Bogen = m nach oben).
  - `insel` `r` oder `size: [w, d]`, `tiefe`, `baeume`, `baumart: 'rund'|'tanne'|'kirsche'`, `deko: false` (Bäume, Felsen, Gras, Blumen automatisch, nie auf dem Laufweg) · `block` `size: [w, h, d]`, `mat: 'stein'|'holz'|'metall'|'fels'|'lib:<id>'`, `gras` · `scheibe` `r`, `h` · `bruecke` `pos → bis`, `breite`
  - `wackel` `size`, `halt` (0,55 s wackeln, dann fällt sie), `zurueck` (3 s) · `trampolin` `kraft` (m Sprunghöhe; wirft auch beim seitlichen Anlaufen) · `band` `size`, `yaw`, `tempo` (trägt in Richtung −z gedreht um `yaw`)
  - `stacheln` `size: [w, d]` · `balken` `laenge`, `dreh` (°/s), `hoehe` (über `pos`; auf der Nabe ist man sicher) · `checkpoint` · `stern` · `muenze` · `deko` `art: 'baum'|'tanne'|'kirsche'|'fels'|'pilz'|'blumen'`, `s`
  - Bewegen (jedes Plattform-Teil): `weg: [[dx, dy, dz], …]` (hin und her, `rund: true` = Kreis), `tempo` m/s, `start` 0–1 (Versatz), `dreh` °/s. Figur fährt mit (auch im Aufzug nach oben). Wandsprung nur abwechselnd von verschiedenen Wänden (keine Wand endlos hochklettern).
- `level.id` (optional): eigene Bestzeit und eigener Geist je Level (`rekorde['zeit:<id>']`, `spielwerk-geist:<slug>:<id>`); ohne `id` die alten Schlüssel. Mehrere Level = Kampagne mit `patch: { level }` je Mission (`games/sternensprung/kampagne.js`).
- Unter `level.tief` (Standard 22 m unter dem tiefsten Teil) = abgestürzt → letzter Checkpoint. Ziel-Portal: alle Sterne nicht nötig, Ende-Bild mit Sternen, Zeit, Bestzeit, „Nochmal“.
- `g` zusätzlich: `time`, `stars`, `starsTotal`, `coins`, `deaths`, `checkpoint`, `level`, `big(text)`, `teleport({ x, y, z, yaw })` (Grad), `respawn()`, `record(name, wert, { lower })`, `end({ title, text, geschafft, grund })`.
- Eingabe: WASD/Pfeile, Leertaste, Shift Dash, C Stampfer (nicht Strg: Strg+W schließt den Tab), Maus Kamera (Q/E drehen), R zum Checkpoint. Handy: Stick links, rechts wischen = Kamera, SPRUNG · DASH · ⤓ · ↺ (zum Checkpoint). Gamepad: A Sprung, X/RB Dash, B/LB Stampfer.

## 4. Hooks `on: { name(g, …) }` und `g`

Fehler in Hooks werden abgefangen (Meldung im Spiel, Liste in `errors()`, §9), das Spiel läuft weiter. Am Ende steht `g.ergebnis` (§9 Laufzeit-Ende).

| Hook | Auto | Motorrad | Zu Fuß | Hüpf |
|---|---|---|---|---|
| `start(g)` | ✔ | ✔ | ✔ | ✔ |
| `tick(g, dt)` – jeder Physik-Schritt (1/60 s) | ✔ | ✔ | ✔ | ✔ |
| `waveStart(g, n)` · `waveCleared(g, n)` | ✔ | – | ✔ | – |
| `kill(g, { target, pos })` – Auto: `target.tags.has('boss')`, `target.prefab`; Zu Fuß: `+ headshot, weapon` | ✔ | – | ✔ | – |
| `playerHit(g, dmg, src)` · `pickup(g, 'health'|'ammo')` · `gameOver(g, score)` | ✔ | – | ✔ | – |
| `ram(g, enemy, relSpeed)` | ✔ | – | – | – |
| `fire(g, waffe)` · `reload(g, waffe)` · `car(g, auto)` (Auto explodiert) | – | – | ✔ | – |
| `hit(g, { e, zone, dmg, kill, kopf, dist })` · `use(g)` (Taste E; `true` = verbraucht) · `begleiterTot(g, e)` · `saveRun(g)` → Zustand, kommt nach Neuladen als `start(g, zustand)` zurück | – | – | ✔ | – |
| `jump(g, { air, flips, spins, name, quality: 0..2, points })` | – | ✔ | – | – |
| `crash(g, why)` (`'crash'·'wall'·'hands'·'tree'·'schlucht'`) · `hard(g)` · `bus(g)` · `huette(g)` · `cow(g)` | – | ✔ | – | – |
| `lap(g, { lap, time: '1:23.4', best })` – `best`: `true`/`false` = neue Bestzeit (je Spiel gespeichert) | – | ✔ | – | – |
| `finish(g, { place, total, time, best })` – Rennen fertig; darf `{ title, text }` fürs Ende-Bild zurückgeben | – | ✔ | – | – |
| `jump(g, 'boden'|'doppel'|'wand')` · `bounce(g, teil)` · `pound(g, teil)` · `star(g, n)` · `coin(g, n)` · `checkpoint(g, i)` · `fall(g, why)` | – | – | – | ✔ |
| `goal(g, { time, stars, best, neu })` – darf `{ title, text }` fürs Ende-Bild zurückgeben | – | – | – | ✔ |

`g` (alle): `score`, `combo` (1–8), `over`, `paused`, `rnd()` (Zufall mit Seed), `toast(text, ms)`, `fx`, `enemies()`.
- Auto zusätzlich: `wave`, `time` (s), `info` (eigene HUD-Zeile statt „Welle …“), `player` (`.hp`, `.maxHp`, `.ammo`, `.body` Rapier, `.car.speed()` m/s, `.car.forward()`, `.car.flip()`), `spawn('pickup/health'|'pickup/ammo', {x,z})`, `damage(ent, n, src)`.
- Motorrad zusätzlich: `text` (= `spec.text`), `bike` (`x,y,z`, `speed` m/s, `ground`, `crash`, `yaw`), `race` (`on, phase, place, total, lap, laps, time`).
- Zu Fuß zusätzlich: `wave`, `time` (s), `info` (eigene HUD-Zeile), `player` (`.hp .pos .yaw .ammo .weapons`), `spawnEnemy({ pos, yaw, patrol, hold, typ, area, alert, hunt })` → Gegner (`area: [[x, z], …]` statt `pos` = möglichst versteckter Platz daraus, `alert` = greift sofort an, `hunt` = verliert die Spur nie; `pos` `[x, z]` oder `[x, y, z]`, `yaw` in **Grad**; eigene Felder erlaubt, z. B. `e.haus = 1`; `begleiter: true, squad: 'zivil'|'rebell'` = kämpft nicht, zählt nicht in `g.enemies()`, folgt `e.folge = g.player`; `e.flieht = { x, z }` = läuft dorthin), `give('health'|'ammo', n)`, `teleport({ x, z, y?, yaw })` (Grad),
  `marker(id, { x, y, z } | null, { text, color, short })` (Ziel-Raute im HUD mit Entfernung; `short` = Zeichen in der Raute, Standard = Zahl am Ende von `text`), `record(name, wert, { lower })` → `{ best, neu }` (Bestwert im Browser), `end({ title, text })` (Sieg-Bild),
  `city` (= `viertel()`-Ergebnis: `spawns`, `strassen`, `haeuser`), `houses` (alle begehbaren `haus()`), `bounds`, `addBox({ x, z, w, h, d, yaw, mat, form? })` (`form: 'betonsperre' | 'sandsaecke'` = fertige Deckung statt Quader, Normalmaß 2,4 × 1,05 × 0,5 m), `addCollider(mesh | box)`, `cover([{ x, y?, z, nx, nz }])` (y = Boden der Deckung; Gegner nehmen nur Deckung auf ihrer Etage), `mat('beton_roh')`, `boxGeo(w, h, d)`. `g.add(obj, { …, solid, cull: 60 })` (`cull` = ab m ausgeblendet).
  **Ereignis-Bus** `g.on(name, fn)` → Abmelde-Funktion: hört neben dem Hook mit (`fn` ohne `g`), auf alle Hooks der Tabelle und zusätzlich `'step'` (dt, nach `tick`) und `'dispose'`; Fehler landen in `errors()` (§9), das Spiel läuft weiter. `g.after(sek, fn)` = später in Spielzeit (steht in der Pause). `g.damage(ziel, n, src)` (Spieler, Gegner oder Auto aus `g.cars`), `g.sprenge(auto)`, `g.cars` (`x z yaw hp state`), `g.spec` (laufender Spec), `g.input` (letzte Eingabe: `mx my fire aim jump sprint crouch use lean`), `g.stats` (`schuesse treffer kopf kills schaden erlitten alarme`), `g.schwierigkeit`, `g.scene` (Gruppe der Laufzeit), `g.physics` (`{ R, world }` Rapier), `g.hud` (Shooter-HUD: `ziele timer balken banner benutzen feed`), `g.sfx`.
  Einsatz-Felder (setzt `starteEinsatz`, §12): `g.ziel` (`{ id, typ, pos, r }` | `null`, liest der Bot), `g.spannung` (0…1, steuert die Musik), `g.ergebnis` (`{ geschafft, grund }` am Ende), `g.frei(key)`, `g.shell` (§12).
- **Eigene Objekte** (alle): Hooks haben keinen direkten Zugriff auf die Szene, nur über `g`:
  - `g.add(obj, { x, z, y?, yaw?, solid? })` → setzt `obj` in die Welt (ohne `y` auf den Boden, `yaw` in Grad) und gibt es zurück. Meshes mit `userData.role` bekommen das Stil-Material und folgen Stilwechseln. `solid: true` = feste Kollision je Mesh (nur Auto). `g.remove(obj)` nimmt es wieder raus.
  - `g.build.*` = fertige Teile (§7): `gate(breite, höhe)`, `ramp(w, l, h)`, `crate(s)`, `barrel()`, `rock(seed, s)`, `tree(s)`, `car(kind, role)`.
  - `g.THREE` = three.js für eigene Formen (kein Import nötig): `const m = new g.THREE.Mesh(new g.THREE.BoxGeometry(2, 1, 8)); m.userData.role = 'wall'; g.add(m, { x: 10, z: 0 })`. Bibliotheks-Look: `applyMat(m, 'beton_roh', { size: 8 })` (§7) vor `g.add`.
  - Am besten in `start(g)` bauen (läuft nach jedem Neustart neu, die Welt ist dann frisch).
- `g.fx`: `spawn(pos, { n, color, speed, size, life, up, glow, gravity, soft, grow, hell })` (`soft: true` = weiche Rauch-/Staubwolke, wächst um `grow` und blendet aus; `hell` > 1 = leuchtend (Feuer, nur Zu Fuß); sonst kleine Brocken/Funken, ein Instanz-Mesh je Art), `explosion(pos, r)`, `flash(pos, color, intensity, life, dist)`, `shake(a)`, `slowmo(s)`, `hitstop(s)`. `pos` = `{x,y,z}`.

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
- 6–12 Regler in 2–4 Gruppen; Ego-Shooter bis ~19 in 5 Gruppen (`footSetup` liefert 12 in Waffe · Aufsätze · Spieler · Gegner, dazu eigene Gruppe Welt), Hüpfspiel 13 in 4 (`huepfSetup`: Sprung · Laufen · Kamera · Welt), Gruppen sind zuklappbar.
- Anzeige = Wert × `show` (m/s→km/h `3.6`, rad→° `57.3`, Faktor→% `100`). `invert: true`: Anzeige = `show / Wert`, `min/max` dann in Anzeige-Einheit (Pause → Schuss/s).
- Live wirksam: alles, was die Laufzeit pro Schritt liest (`bike.*`, `weaponStats.*`, `rules.ramDamage`, `boss.every`; Zu Fuß `weapons.*`, `loadout.*`, `player.*`, `enemies.*`; Hüpf `player.*`, `cam.*`, `world.*`) und `player.car.*` (per `api.retune`). Sonst `restart: true` (z. B. `player.handling`, `ammo`, `track.*`, `world.*`).
- Eigene Werte (z. B. `drift.points`): im Spec ablegen, `const spec = defineGame({...}); export default spec`, in Hooks `spec.drift.points` lesen → Regler wirkt live.
- Joni-Werte liegen im Browser (`spielwerk-tune:<slug>`). „Übernimm diese Werte fest …“ → Zahlen als neue Standardwerte in `game.js`.
- Werkstatt (Hub): Gruppen in der Reihenfolge des ersten Auftretens in `tune` – wichtigste Gruppe zuerst. `hint` erscheint als Tooltip, kurz halten (≤ 50 Zeichen). Joni kann Werte als Voreinstellung speichern (`spielwerk-presets:<slug>`), mit A/B gegen Standard vergleichen und alles durchsuchen; `label`/`hint` sind Suchwörter. `label` kurz (≤ 16 Zeichen), `unit` kurz (`'/min'` statt `'Schuss/min'`). `choice`: bis 3 Einträge mit ≤ 6 Zeichen = Segment-Schalter, sonst Ausklappliste.

## 6. Welt: Boden, Fahrbahn, Himmel, Licht, Modelle

- **Boden** `world.ground` / **Fahrbahn** `track.surface` (nur Motorrad, Band über der Strecke):
  `'lib:<id>'` · `{ texture: 'lib:<id>' | 'assets/<name>/', tile?, repeat?, tint?, metal?, styles?: ['realistic'] }`.
  `tile` = Meter je Kachel (Bibliothek ohne tile = echte Größe `scale_m`); Auto auch `repeat` = Kacheln über die Arena. `styles` = nur in diesen Stilen, sonst gemalter Stil-Boden. Realistisch nutzt Farbe+Normal+Rauheit+AO, Toon/Low-Poly nur Farbe, leicht getönt. Auf einer Modell-Strecke gibt es keinen eigenen Boden.
- **Himmel** `world.sky`: `{ hdri: 'lib:mittag_wolken' | 'lib:abendrot' | 'assets/<name>/sky.hdr', intensity: 1, background: true, rotateY: grad, styles? }`. Hintergrund in allen Stilen, Licht/Spiegelung voll in Realistisch, halb in Low-Poly, Nebelfarbe vom Horizont.
- **Sonne** `world.light` (nur Realistisch): `{ elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4, exposure?, sky?: hemi-farbe, fog?: faktor, dunst?: nebelfarbe }`. Standard elevation 52, azimuth 56. Goldene Stunde 12–18°, Sonne seitlich zur Kamera; Leuchten im Himmelsbild trifft die Sonne bei `rotateY` = azimuth − 52 (`abendrot`) bzw. − 56 (`mittag_wolken`); Abend-HDRI → `fog: 0.3–0.5`, `exposure ≈ 0.85`.
  - Mittag: `sky: { hdri: 'lib:mittag_wolken' }, light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 }`
  - Abend: `sky: { hdri: 'lib:abendrot', intensity: 0.55, rotateY: 95 }, light: { elevation: 16, azimuth: 147, color: 0xffb070, intensity: 4.6, exposure: 0.85, fog: 0.35 }`
- **Modelle** (Pfade relativ zu `games/<slug>/`, nur eigene Dateien, EXT_meshopt_compression unterstützt, kein Draco): Spec `player.model` / `bike.model` / `world.model` / `world.scenery`, im Code `loadModel(url, { spec, size | scale, fit?, rotateY, y, ground, shadows, hide: [Knotenname], only: Knotenname })` aus `assets.js` → `THREE.Group`. Richtgrößen: Motorrad 2,1 m, Auto 4,5 m, Helm 0,3 m.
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

- Stile (`styles.js` `STYLES`, Bild-Look in `post.js` `STYLE_LOOK`). Ein Stil = Material-Art + Licht + Himmel + Nebel + Bild-Look; Spiele bleiben gleich. Jeder Stil hat eine Basis für die Material-Art (`styleBase`):
  - Basis Realistisch: `'realistic'` (PBR, HDRI, Sonne, Spiegelungen) · `'gemalt'` (Ölbild: Kuwahara-Pinsel, Pinselstriche + Leinwand, warmes tiefes Licht) · `'noir'` (Schwarz-Weiß, gedrückte Schwärzen, starke Vignette, wenig Dunst, ohne Auto-Belichtung) · `'neon'` (Synthwave-Nacht: Leucht-Gitter am Boden, Neon-Kanten, starkes Glühen, eigener Himmel) · `'regen'` (Cyberpunk-Regen: nasse dunkle Flächen, spiegelnde Pfützen auf flachem Boden, Neon-Kanten, Regenstreifen im Bild, Stadtglühen) · `'goldstunde'` (Sonne 8° über dem Horizont, lange Schatten, warmer Dunst, Teal-Orange) · `'endzeit'` (Staubschicht auf Oberseiten, dichter Orange-Dunst, Bodennebel) · `'frost'` (Schnee auf Oberseiten mit Glitzern, kalte tiefe Sonne) · `'nebel'` (Nebelgrauen: dichter Boden-Nebel, entsättigt, starke Vignette). Die fünf Stimmungs-Stile malen immer ihren eigenen Himmel (auch als Spiegelung), `world.sky` gilt dort nicht; Schnee/Staub über `weather()` in `styles.js` (nicht auf Figuren, Glas, Rädern), Nässe/Pfützen in Regen und Noir (nicht auf Figuren, Glas). Stil auf Oberflächen (`surface()`, Welt-Koordinaten): Gemalt Pinselstriche + Lasuren (nicht auf Figuren/Rädern), Aquarell Pigment-Körnung, Low-Poly/Miniatur Facetten + Kantenlicht, Toon Farbflecken; Noir zusätzlich Regen im Bild. Auf Niedrig ohne `weather()`/`surface()` (Leistung)
  - Basis Toon: `'toon'` (Cel-Shading 3 Stufen, Randlicht, Tusche-Kanten, Bilder nur als grobe Farbflecken) · `'comic'` (Tuschelinien, 3 helle Stufen, Bilder als kräftige gemalte Flächen, violette Rasterpunkte nur im Schatten, warmes Licht, Himmel gedeckelt) · `'aquarell'` (auslaufende Farben, Pigmentränder, Papierkorn, weiche Kanten)
  - Basis Low-Poly: `'lowpoly'` (flache Facetten ohne Bilder = Mittelwert-Farbe als Pastell-Ton, Pastell-Himmel mit Bergen, weicher Dunst, sanfte AO, kein Korn) · `'miniatur'` (Spielzeug: glänzendes Plastik, satte Farben, Tilt-Shift nur hinter dem Fokus, Verfolger-Kamera höher) · `'retro'` (PS1/N64: ≈ 240 Zeilen, geglättet gegen Flimmern; Ecken rasten ein außer an Waffe, Boden und in der Ferne; Bayer-Dithering, 16 Farbstufen, naher Nebel; ohne AO/Unschärfe/FSR)
    - **Retro im Ego-Shooter = PS1-Shooter** (`src/kit/ps1.js`, die Laufzeit `foot` schaltet es mit `ctx.ps1 = { zeit, nebel }` ein, andere Laufzeiten behalten ihr Retro): eigenes Licht, Himmel und Nebel je `world.zeit` (Nebel 48–135 m, also hinter der Kampfentfernung, Farbe = Horizont), Bibliotheksbilder als grobe harte Bildpunkte, flache Facetten, 32 Farbstufen je Kanal, wirklich klein gerechnetes Bild (2 × 2 Proben je Pixel), Rauch und Feuer als grobe Bildchen. Trennung über `ps1Art(role, key)`: Boden dunkel, Gehweg und Bordstein heller, Deckung hell mit heller Oberkante, Wände zum Boden hin dunkel; Gegner tags und abends dunkel vor hellem Dunst, nachts hell. Wackeln erst ab 2,5 m, voll ab 9 m. Anzeige: `foot/retro-hud.js` (Klasse `foot-retro` an der Bühne, eigene Pixelschrift aus `tools/pixelschrift.py`, scharf bei Vielfachen von 10px)
  - `STYLE_LOOK` je Stil: `grade`, `line`, `bloom`, `grain` (0 = kein Korn), `ao`, `noCa` (Farbsäume nur, wenn Joni sie selbst stellt), `noEye` (keine Auto-Belichtung), Stil-Pässe `halftone`/`paper`/`paint`/`retro`/`tilt`, `needs` (läuft auch auf Niedrig). Teilchen (`fx`) schreiben keine Tiefe → keine Tusche-Ränder.
  - HDRI aus `world.sky` nur in Stilen mit Basis Realistisch, die anderen malen ihren Stil-Himmel. `styles: ['realistic']` bei Boden/Himmel/Material gilt für alle Stile dieser Basis (`styleIn`). Stil-Kamera: Laufzeiten mit Verfolger-Kamera multiplizieren die Höhe mit `styleCam().h` (Hüpf: + `pitch`). Joni wählt den Stil in Ansicht → Darstellung als Bild-Kacheln (Vorschaubilder je Spiel in `spielwerk-stilbild:<slug>`, „Alle ansehen“ malt jeden Stil einmal).
  - Niedrig: Toon/Low-Poly/Realistisch malen direkt; Stile, die vom Bild-Look leben (Comic, Aquarell, Retro, Gemalt, Miniatur, Neon), laufen mit ihrem Look, aber ohne schwere Effekte.
- Stufen (`tiers.js`): Niedrig (keine Schatten/Nachbearbeitung) · Mittel · Hoch (GTAO, Kino-Farben, Vignette) · Ultra (4K-Schatten, Überabtastung, SMAA, Bewegungsunschärfe; mit WebGPU + Spiegelungen, Lichtstrahlen, Bodennebel) · Kino (nur von Hand: 8K weiche Schatten, TAA in voller Auflösung ×1,25, Tiefenunschärfe, Linsenreflexe, Auto-Belichtung, keine Bewegungsunschärfe; mit WebGPU + indirektes Licht). `atLeast(q, 'ultra')` statt `q === 'ultra'`. Automatisch nach GPU (höchstens Ultra), Test erzwingt mit `#q=ultra` / `#q=kino`.
- Nachbearbeitung (`post.js`) läuft automatisch – ein Spiel muss nichts tun. Schön in Realistisch + Ultra = passender HDRI + Sonne + Bibliotheks-Böden. Auf „Auto“ laufen SSR/SSGI/Lichtstrahlen nur mit echtem WebGPU; im WebGL2-Ersatz nur, wenn Joni sie anschaltet. `renderRes(tier, dpr, scale, aa, direct)`: Prozente < 100 auf die Pixeldichte der Stufe; FSR 1 bekommt Stil-Pässe + FXAA in Render-Auflösung. SSGI färbt nur Schatten/Ecken (Albedo × GI), Lichtstrahlen nur Richtung Sonne.
- Grafik-Profile (`src/hub/gfx.js` `PROFILES`, Spec `graphics.preset`): `'ausgewogen'` · `'rennspiel'` (Bewegungsunschärfe, Glühen, Ziel 60 FPS) · `'shooter'` (nichts verwischt, scharf, SMAA statt TAA, Ziel 90 FPS = wenig Eingabeverzögerung) · `'huepf'` (Glühen, dezente Tiefenunschärfe, satt) · `'strategie'` (weite Sicht, lange Schatten) · `'foto'` (Kino-Look, TAA) · `'leistung'` (67 % + FSR 1, ohne teure Effekte; auf Niedrig nur kleinere Zeichenfläche) · `'qualitaet'`. Auf Niedrig erzwingt ein Profil keine Nachbearbeitung.
- Fotomodus: Taste F / Aussehen → Stil & Grafik → Darstellung → Fotomodus „Starten“ (Esc raus).
- Spieler-Einstellungen (`prefs.js`, Hub → Aussehen → Stil & Grafik; Blick/Ton/Tempo unter Spielen → Spiel; für alle Spiele; Zeilen + Umrechnung in `src/hub/gfx.js`). Auflösung: `scale` ('auto'|33…200 %, unter 100 hochskalieren), `upscaler` ('auto'|'fsr'|'taau'|'bilinear'), `sharp`, `aa` ('auto'|'off'|'fxaa'|'smaa'|'taa'|'ssaa'), `fpsTarget`, nur Retro: `pixel` ('fein'|'normal'|'grob' ≈ 360/250/180 Zeilen), `wackeln` (0–2, 1 = Standard, 0 = aus). Licht: `shadows` ('auto'|'off'|1024…8192; feste Schärfe gilt auch auf Niedrig – Meshes per `shadowsOn(quality)`), `shadowSoft`, `shadowDist`, `csm`, `ao`/`ssr`/`ssgi`/`rays` + Stärken, `sun`, `sunEl`, `sky`. Nebel: `view`, `fog`, `heightFog`, `fogColor`, `draw` (Sichtgrenze 120…600 m, 600 = aus: ab der Hälfte Dunst, dahinter wird nichts gezeichnet; `scene.userData.drawEnd`, `ctx.noCut` schaltet sie ab; Motorrad lässt auch Bäume/Zuschauer dahinter weg). Kamera: `bloom` (+`bloomAmt`/`bloomThr`), `motion`, `dof`, `flare`, `ca`, `vigAmt`, `grain`, `eye`. Farbe: `look`, `tonemap`, `ev`, `contrast`, `saturation`, `temp`, `tint`, `styleFx`. Details: `relief` (Tiefe der Normal-Bilder, mit `matOpts.nearDetail` feine Zeichnung unter 30 m), `grass` (Gras + Steinchen, Motorrad), `aniso`, `texq`, `lod` (Haus-Innenleben, Fahrer-Details), `particles` (`fx.spawn`), `deco` (Zuschauer, Gras, Autos, Bäume). Ein-/Aus-Schalter: 'auto'|'on'|'off'. Dazu `camDist` (Verfolger-Kamera Auto/Motorrad), `sens` + `invertY` (Maus-Blick Zu Fuß/Hüpf). `styles.js`/`post.js` lesen sie selbst; eine neue Laufzeit mit Verfolger-Kamera oder Maus-Blick multipliziert mit `PREFS.camDist` bzw. `PREFS.sens`. Ton: `audio.setVolume(gesamt)`, `audio.setMix({ sfx, engine, music })` (0…1; `music` = dritter Bus für `musik.js`, §12). Tasten (Hub → Tasten) übersetzt der Hub vor dem Spiel – Spiele lesen weiter feste `e.code`; neue Tasten in `src/hub/keys.js` (`CONTROLS`) eintragen.

## 9. Laufzeit-Objekt (für Hub/Tests, nicht für Hooks)

`runGame`/`runMoto`/`runFoot`/`runHuepf` geben zurück: `init(restore)`, `step(dt)`, `render(dt)`, `setInput(i)`, `setStyle(s)`, `setQuality(q)`, `setCamera(c)`, `style`, `quality`, `camera`, `cameras`, `state()`, `g`, `errors()` (alle Laufzeiten, auch `runTrail`/`runRally`, siehe Laufzeit-Ende), `player()`, `setGround(v)`, `setSky(v)`, `world()`, `dispose()`. Nur Auto: `retune(key)`. Nur Motorrad: `setTrackSurface(v)`, `bikeModel()`, `moto` (Rennen/Wiederholung, §3; `moto.pilot()` → `{ throttle, steer }` = was der Autopilot jetzt am Boden geben würde, für den Probespiel-Fahrer). Nur Trail/Rallye: `strecke` (nur lesen, für den Probespiel-Fahrer): Trail `{ route, kurs }` (`kurs.heading(s)`, `kurs.y(s)`), Rallye `{ stage, route }` (`stage.at(s, seite)`, `length`, `width`, `grip`). Nur Zu Fuß: `setAlpha(a)` (0…1, Hub vor jedem Bild: Anteil bis zum nächsten Physikschritt → Zwischenbilder; ohne Aufruf 1), `retune(key)`, `weapon()` (Werte + Munition), `aimAt(x, y, z)`, `foot` (`addCollider, addBox, groundY, R, world, cover, surfaceOf`, `nav()` → Wegenetz oder `null`: `route(von, zu, { verdeckt })` → `[[x, y, z], …]`), `errors()` (abgefangene Fehler aus Hooks, Hörern und Missionen: `[{ hook, msg, zeit }]`, höchstens 50), `lock()` (Maus fangen, nur aus einem Klick), `stats()` (Kopie von `g.stats`). Nur Hüpf: `huepf` (`level, teleport(x, y, z, yaw rad), cam, die(why), win(), hero(), ghost()`). Der Hub ruft `retune(key, value)` nach jedem Regler ohne `restart`.

**Laufzeit-Ende** (Trail, Rallye, Motorrad, Hüpf, Auto; gemeinsam in `src/kit/ergebnis.js`. Zu Fuß setzt der Einsatz `g.ergebnis = { geschafft, grund }`, §12): Am Ende steht `g.over = true` und `g.ergebnis = { geschafft, grund, werte: [{ name, wert }] }` (`grund`: `'ziel'`, Auto `'wrack'`, `g.end` ohne `geschafft` `'ende'`; `wert` = Zahl oder fertiger Text wie `'1:23.45'`), danach `hud.gameOver(punkte, welle, { title, text, ergebnis })` – Titel und Text wie bisher, `ergebnis` ist dasselbe Objekt. Werte je Laufzeit: Trail `Zeit Bestzeit Punkte`, Rallye `Zeit Bestzeit Kontakte Strafe Wertung`, Motorrad (Rennen) `Platz Zeit`, `Beste Runde`, `Punkte`, Hüpf `Zeit Bestzeit Sterne Münzen Abstürze Punkte`, Auto `Punkte Welle`. Hüpf: `g.end({ title, text, geschafft, grund })`. `errors()` → `[{ hook, msg, zeit }]` (höchstens 50): Auto, Motorrad, Hüpf fangen Fehler in Hooks ab, Trail und Rallye Fehler im Schritt (`hook: 'step'`); das Spiel läuft weiter, Bot und Prüfung lesen die Liste.

Tests (`window.__hub`): `ready`, `manual`, `stepFrames(n, eingabe)`, `state()`, `spec()`, `game()`, `restart()`, `setTier(q)`, `drawInfo()` (`calls`, `tris` des letzten Bilds), `errors()`, `laufzeit()`, `musik()` (`{ stueck }`); mit Rahmen (`spec.shell !== false`) `shell`, `neustart({ mission, stufe }, { checkpoint })` (ohne Kampagne: zurück zum Startschirm); mit Fahrer `probespiel(opts)` (§12). Trail, Rallye und Hüpf haben zusätzlich `bestwerte()` → `[{ name, wert }]` für den Startschirm und `bestzeit()` → Sekunden oder `null` (Bestzeit des gebauten Specs, für die Kampagne).

## 10. Regeln (hart)

- Nichts per CDN, keine `fetch` an fremde Hosts. Assets nur CC0/CC-BY/MIT + `CREDITS.md`.
- `localStorage` nur in `try/catch`. Audio/Pointer-Lock nur aus Klick-Handlern. Physik nur in festen 1/60-s-Schritten (`tick` läuft darin).
- Texte für Joni: Deutsch, kurz.

## 11. Bau-Kit (`src/kit/bau/`) – begehbare Häuser, Möbel, Stadtviertel

Reine Bauteile (three.js-Gruppen + Kollisions-Beschreibungen). Zu Fuß: einfach `world.viertel` / `world.haeuser` setzen (§3). Eigener Code:
```js
import { haus, viertel, moebel, bauRapier } from '../../src/kit/bau/index.js'
const v = viertel({ seed: 1, bloecke: [4, 4], begehbar: 0.2, nacht: 0 }); scene.add(v.group); const phys = bauRapier(R, world, v)
// jeden Physik-Schritt: v.update(dt, spielerPos, andere?); phys.sync()   (andere = Positionen, für die Türen auch aufgehen)
```
- Ergebnis (beide): `{ group, colliders, spawns, doors, lights, update(dt, pos, andere), stats }`.
  - `colliders`: `{ type: 'box', center, halfExtents, rotationY, quat?, tag, dynamic? }` (Welt-Koordinaten; Tags `wand · boden · decke · treppe · gelaender · glas · moebel · tuer · stufe · dach · gebaeude · gehweg · auto · kabine · baum · mast · tonne · zaun`; Türen `dynamic`).
  - `spawns`: `[{ pos: [x,y,z], yaw (rad), room, etage, art: 'haus'|'gehweg'|'hof', haus }]` – je Raum ein freier Platz (Gegner/Kisten setzen). Bei `haus()` ist `spawns[0]` der Platz **draußen** vor der Haustür (`room: 'draußen'`), `art`/`haus` setzt erst das Viertel – Gegner im Haus: `s.room !== 'draußen'`.
  - **Winkel**: `yaw` im Bau-Kit (Häuser, `spawns`) = Radiant; Zu-Fuß-Felder (`player.yaw`, `enemies.place.yaw`, `spawnEnemy`, `teleport`) = Grad → `s.yaw * 57.3`.
  - `doors`: `{ kind: 'tuer'|'haustuer', center, offen, angle, open(von), close(), toggle(von), locked, auto }` – `tueren: 'auto'` (geht beim Herangehen auf) oder `'taste'` (`tuerBei(pos)?.toggle(pos)`).
  - Lichter: feste Anzahl echter Punktlichter, wandern zu den Lampen beim Spieler; sonst leuchten Lampen nur. Viertel: Hoch 4, Ultra 6 (für alle Häuser + Laternen). Einzelnes `haus()`: Hoch/Ultra 3, Niedrig/Mittel 0 (`lichter: n` setzt selbst) – nachts auf Mittel also dunkel: `lichter: 2` oder `g.fx.flash(…)`.
  - Innenleben ab `lod` (40 m) aus; steht der Spieler in einem Haus, sind die Innenräume der anderen Häuser schon ab 12 m aus (`h.lodNah`). Innenmöbel werfen keine Sonnenschatten.
- **`haus(opts)`**: `seed`, `etagen` 1–3, `w`/`d` (≥ 9 × 9,5 m), `fassade` (`putz_weiss · putz_creme · putz_ocker · putz_grau · putz_rosa · putz_salbei · putz_blau · putz_alt · ziegel_rot · ziegel_hell · ziegel_dunkel · beton · betonstein · holz_fassade`), `dach: 'sattel'|'flach'`, `x, y, z, yaw` (rad), `moebel: false`, `seiten: false`, `abgeschlossen`, `tier`. Je Geschoss Flur + Treppenhaus, 4 Räume (Wohnzimmer, Küche, Bad, Arbeits-/Schlaf-/Kinderzimmer) voll eingerichtet; `h.plan.rooms` (lokal `x0 x1 z0 z1 etage name`), `h.inside`.
- **`viertel(opts)`**: `seed`, `backen` (Straßenmöbel/Autos in eine Sammel-Geometrie statt Instanzen – für reine Kulisse), `bloecke: [nx, nz]`, `block: [46, 40]`, `strasse` 11, `gehweg` 3,4, `unregelmaessig` 0–0,5, `begehbar` (Anteil oder Grundstücks-Liste), `maxBegehbar` 12, `etagenHaus`, `autos`, `sperren` 0–1 (quer stehende Autos auf der Fahrbahn, Standard 0), `krieg` 0–1 (umkämpfte Stadt: abgeplatzter Putz, Einschüsse, kaputte Fenster, Ruinen, Balkone, Wracks, Sandsäcke/Barrikaden/Schutt in Parklücken, Feuertonnen, Kabel, Rauch, Asche; Ergebnis `hindernisse` [{ x, z, yaw, w, l }]; Standard 0), `baeume`, `nacht` 0–1, `lod`, `tier`. Straßen mit Markierungen, Gehwege, Laternen, Bäume, Autos; Blockrand Altbau/Ziegel/Modern/Platte mit Läden. Zusätzlich `haeuser`, `grundstuecke`, `strassen` (`{ a: [x,z], b: [x,z], breite }`), `autos` (`{ kind, x, z, yaw (rad), w, l, h }`), `autoFarbe(auto, farbe)`, `bounds`, `setNacht(v)`.
- **`szene(name, { tier, seed, x, z, yaw (rad), batch, … })`** (`bau/aufstand.js`, `szenen` = Namen): Straßenkampf-Orte in Weltmaßen, vorne = +z → `{ b, colliders, hindernisse, feuer, rauch, lichter, kegel }`. KORDON (erfundene Sonderpolizei): `posten` (Schranke, Wachhäuschen, Flutlicht, Streifenwagen; `breite`), `sprecher` (Lautsprecherturm mit Lagetisch), `gitter` (`n`, `um` 0–1), `flutlicht`, `streife`, `transporter` (`an`, `brand`). Bewohner: `gekippt` (umgestürzter, brennender Mannschaftswagen), `turm`, `wand` (Wand der Namen), `bus`, `barrikade` (`breite`, `hoehe`, `banner`, `brand: false`). Zeichen und Schriften: `MARKE` in `bau/spuren.js`, malen mit `aufdruck(b, name, mitte, u, v, w, h, farbe, normale)` aus `bau/wagen.js`.
  - Zu Fuß: **`g.szenen([{ name, x, z, yaw (Grad), … }])`** (nur im Aufbau) stellt alle in EINE Geometrie, mit Kollision, Deckung, Feuer und Licht → belegte Flächen. Platzsuche und Merkorte je Mission: `szenen(g, wunsch)` in `games/haeuserkampf/orte.js`; `node tests/viertel.mjs` prüft, dass keine Kreuzung abgeschnitten wird.
- **Fahrzeuge** (`bau/wagen.js`, vorne = +z): `autoForm(b, L, W, H, art, { schuss: rng })`, `streifenwagen`, `streifenRest`, `mannschaftswagen(b, { brand, an })`, `bus`. `b.grob` = einfache Form.
- **`auswahlGruppe(batch, { tier, auge, sonne })`** (`bau/auswahl.js`): eine Geometrie je Material für ein ganzes Viertel; blendet Kleinteile nach Abstand, Fassaden von hinten und Fern-/Nahformen (`batch.seg`) über den Index aus, dazu EIN Schatten-Mesh auf Ebene 1. Das Fuß-Kit nutzt es für `world.viertel` von selbst; `viertel({ sammel: Batch })` schreibt hinein.
- **`moebel.<name>(opts)`** → Gruppe (vorne +z): `moebel.liste` = sofa, sessel, couchtisch, esstisch, stuhl, tvboard, regal, stehlampe, deckenlampe, teppich, pflanze, bild, heizkoerper, bett, nachttisch, kleiderschrank, kommode, schreibtisch, buerostuhl, spielkiste, kueche, kuehlschrank, badewanne, toilette, waschtisch, waschmaschine, garderobe, kartons, regalMetall, tischlampe. `g.add(moebel.sofa({ w: 2.2 }), { x: 4, z: 2, yaw: 90 })`.
- Materialien: ein Schlüssel = ein geteiltes Material (`BAU_MATS` in `bau/mats.js`), folgt Stilwechseln. Leistung: im Fuß-Kit alles Unbewegte je Material ein Mesh (`auswahlGruppe`); `viertel()` ohne `sammel` fasst Fassaden je Material und 3×3-Block-Kachel zusammen und instanziert Straßenmöbel (6×6 Blöcke ≈ 170 Draw-Calls auf Niedrig).
- Prüfen/ansehen: `node tests/e2e/bau.mjs`; danach Vorschau `dist/bau/index.html#haus&seed=3` bzw. `#viertel&n=4&nacht` (WASD + Maus).

## 12. Kampagne, Spielstand, Menü, Musik, Probespiel

**Wann ein Spiel fertig ist** – das misst der Hub nach einem Auftrag (Reiter „Fertig“). Was das Spiel dafür liefert:

| Gruppe | Was da sein muss | Woher |
|---|---|---|
| Läuft (Pflicht) | startet, keine Fehler im Lauf, Bild nicht leer, Steuerung bewegt den Spieler | Spec + Hooks ohne Fehler (`errors()` leer) |
| Spielbar | Ziel und Tasten erklärt · der Bot schafft es · Ergebnis-Schirm | `pitch`, `keys` · erreichbare Ziele (`g.ziel`, Fahrer unten) · `g.ergebnis` (§9) |
| Rahmen | Start-Menü, Pause, Spielstand, Musik, Handy-Steuerung | kommt aus dem Kit, solange `spec.shell` nicht `false` ist; `touchLabels` |
| Inhalt | mehrere Missionen, Level oder Strecken mit verschiedenen Ziel-Arten | `kampagne` |
| Look | Realistisch mit Himmel und Licht, Retro gut lesbar | `world.sky`/`world.light` oder `world.zeit` (§6), §8 |
| Technik | Regler im Rahmen, Schritte und Zeichenaufrufe sparsam | §5, „Leistung“ unten |

**Eigenes Spielende** (Schnittstelle zum Abschluss-Schirm): `hud.gameOver(punkte, welle, { title, text, ergebnis })` mit `ergebnis = { geschafft, grund, werte: [{ name, wert }], rekord? }`; Kampagnen-Spiele beenden über `M.erfuelle(id)` / `M.scheitere(text)`.

Rezept mit baubarem Beispiel: [`rezepte/kampagne.md`](rezepte/kampagne.md). Die Kern-Dateien sind rein (kein three, kein DOM) und für jede Laufzeit gedacht; fertig angebunden: alle Laufzeiten außer dem Motocross-Menü (`spec.shell = false`, eigenes `rideMenu`).
- **Rahmen für jedes Spiel** (`src/hub/main.js`): Startschirm, Pause (P/Esc), Einstellungen, Abschluss mit Ergebnis, Musik und Spielstand – auch ohne `kampagne`. Ohne Kampagne zeigt `#swStart` den Schirm `'start'` mit den Bestwerten der Laufzeit (`api.bestwerte()` → `[{ name, wert }]`: Trail/Rallye Bestzeit, Hüpf Bestzeit + meiste Sterne), `#playBtn` bleibt der Start-Knopf („Los“, mit Kampagne `worte.starten`). Am Ende zeigt `#swEnde` die Werte aus `g.ergebnis` (Name · Wert, „Neuer Rekord“ bei `g.ergebnis.rekord`), „Hauptmenü“ führt zum Startschirm. `spec.shell = false`: kein Startschirm und keine Pause aus dem Kit, Musik und Spielstand bleiben.
- **Kampagne** (`src/kit/mission.js`): Spec-Feld `kampagne: defineKampagne({ titel, startFrei: [key], sterneFrei: [{ ab, keys }], missionen: [Mission] })`, `key` = `'waffe:<id>'` | `'aufsatz:<id>'`. Der Hub zeigt dann Missionswahl, Pause- und Abschluss-Schirm und baut je Mission den Spec mit `missionSpec` (Patch drüber, `rules.difficulty`, `spec.einsatz = { id, stufe }`).
  - `Mission = { id, name, ort, text, patch: { world: … }, par: { zeit, punkte }, schaltetFrei: [key], ziele: [Ziel], aufbau(g, M), phase: { [zielId](g, M) } }`. `par` braucht beide Werte; `patch.loadout` ist verboten (die Ausrüstung gehört dem Waffenschrank). Ein `patch` überschreibt die Welt-Regler der Werkstatt.
  - `Ziel = { id, typ, text, ort?, r?, marke?, frist?, optional?, parallel?, checkpoint? }` mit `typ`: `'ausschalten'` (`tag`) · `'erreichen'` (`ort`) · `'benutzen'` (`dauer`, E halten; `abbruchBeiTreffer`) · `'halten'` (`dauer`, `ort?`, `maxDraussen`) · `'begleiten'` (`wer`, `ort`). `frist` zählt ab Aktivwerden des Ziels; aufeinanderfolgende `parallel`-Ziele laufen zugleich; `checkpoint` sichert einen Zwischenstand („Ab Checkpoint“).
  - `aufbau(g, M)` baut die Welt und merkt Orte; `phase[zielId]` läuft, sobald das Ziel aktiv wird (Gegner kommen je Abschnitt). Ab Checkpoint läuft `aufbau` mit `M.fortgesetzt = true`, danach nur die Phase des aktiven Ziels. `M`: `ort(key, pos, r)`, `tag(e, name)`, `trupp(n, fn)` (n × Schwierigkeit), `geisel(ortKey, name, { squad, text, tot })`, `funk(wer, text)` (Funkspruch mit Untertitel), `ring(ortKey, farbe)`, `nach(sek, fn)`, `erfuelle(id)`, `scheitere(text)`, `start({ x, z, yaw })`, `lebend(tag)`, `stufe`.
  - Trail, Rallye, Hüpf (`src/kit/lauf-kampagne.js`, bindet der Hub selbst an jedes neu gebaute Spiel): Uhr = Fahr- bzw. Laufzeit (Rallye mit Strafsekunden), Ziele `erreichen` (erfüllt beim Zieleinlauf bzw. im Portal), `zeit` mit `dann: 'erreichen'` (Sollzeit, Stufe Leicht ×1,2, Schwer ×0,88; `{zeit}` im Text wird m:ss) und `sammeln` mit `tag: 'stern'` (Hüpf). Alle Ziele brauchen `parallel: true`, die Zeilen kommen aus `wertung(stats, stufe)` (`stats`: `zeit`, Hüpf `sterne sterneGesamt stuerze muenzen`, Rallye `fahrzeit strafe kontakte schaden`, Trail `punkte weg`). Eine alte Bestzeit (`api.bestzeit()`) zählt einmal als geschafft (1 Stern), damit sie im Menü steht. Beispiele: `games/rallye/kampagne.js` (Prüfungen = `route.variant`), `games/downhill/kampagne.js`, `games/sternensprung/kampagne.js` (Level).
  - Zu Fuß: `on: { start(g, zustand) { g.einsatz = starteEinsatz(g, kampagne, { zustand }) }, saveRun: g => g?.einsatz?.zustand() }` (`foot/einsatz.js`) verbindet Mission, Ziel-HUD (Liste, Frist-Uhr, Balken, Marker), Wertung und Fortschritt. Wertung `werte()`: 1000 erfüllt + Zeit gegen `par.zeit` (0–1500) + Trefferquote + Kopftreffer + Unversehrt + Nebenziele, mal Stufen-Faktor; Sterne (vor dem Faktor): 1 geschafft, 2 ab 60 % von `par.punkte`, 3 ab 100 %.
- **Spielstand** (`src/kit/speicher.js`): `createSpeicher(slug)` → `get(pfad, ersatz)`, `set(pfad, wert)`, `alles()`, `reset()` unter `spielwerk-save:<slug>` (try/catch, Rückfall auf Arbeitsspeicher). `createFortschritt(speicher, kampagne)` → `mission(id)` (`geschafft sterne bestZeit bestPunkte`), `offen(id)`, `melde(id, ergebnis)` → `{ sterne, rekord, neu: [key] }`, `frei(key)`, `sterneGesamt()`, `letzte()`/`merke({ mission, stufe })`.
- **Menü** (`src/kit/menue.js`, reine Ansicht): `createMenue({ startSlot, endeSlot, pauseSlot, titel, auf(aktion, daten) })` → `zeige(schirm, daten)`, `zu(schirm)`, `offen()`; Schirme `'missionen'` · `'pause'` · `'einstellungen'` · `'abschluss'`, bedienbar mit Maus, Tasten und Gamepad. Der Hub hängt es in `#swStart`, `#swPause`, `#swEnde`.
- **`hud.shell`** (jedes Spiel außer `spec.shell = false`; in Hooks `g.shell`): `{ kampagne, fortschritt, speicher, musik, probe, auswahl() → { mission, stufe } (ohne Kampagne null), neustart(auswahl, { checkpoint }) (ohne Kampagne: zurück zum Startschirm), laeuft(), beimStart(fn) → abmelden }`. `neustart` prüft die Sperre nicht (die liegt im Menü); `probe: true` = Probespiel, dann wird gewertet, aber nichts gespeichert.
- **Musik** (`src/kit/musik.js`, aus Code, ohne Dateien): `createMusik(audio)` → `start('menue'|'einsatz'|'rennen'|'huepf')` (nur aus einem Klick; der Hub spielt im Menü `menue`, im Spiel `stueckFuer(__hub.laufzeit(), spec)`), `intensitaet(0…1)` (Schichten: Fläche, Bass ab 0,25, Schlagwerk ab 0,5, Motiv ab 0,8 – der Hub speist `g.spannung` ein, Laufzeiten ohne `g.spannung` spielen mit 0,55), `akzent('sieg'|'niederlage'|'ziel')`, `stopp(blendeSek)`, `tick()`. Lautstärke: `audio.setMix({ music })`, Regler „Musik“ in Ansicht und Einstellungen.
- **Probespiel** (`src/kit/probebot.js`, Fahrer `foot/bot.js`): ein Bot spielt in festen 1/60-s-Schritten. `await __hub.probespiel({ mission, stufe, gott, echt, seed })` → `{ ok, grund: 'sieg'|'tod'|'gescheitert'|'zeit'|'haenger'|'fehler', schritte, simSek, schrittMs: { avg, p95, max }, fehler, versetzt, stelle }`; der Spielstand bleibt unberührt. Kommandozeile: `npm run build && npm run bot` (alle Missionen von Häuserkampf; `-- --stufe leicht`, `-- --mission m3`, `-- --gott` = unverwundbar, sucht Fehler statt Schwierigkeit; anderes Spiel: `node tools/probespiel.mjs <slug>`). Fahrer-Register `src/kit/fahrer.js`: `await fahrerFuer(art)` → `(api, { seed, gott }) => fahrer` oder `null` (`art` = `__hub.laufzeit()`); `probespiel()` und der Knopf „Probespiel starten“ im System-Reiter gibt es, sobald die Laufzeit einen Fahrer hat. Fahrer-Vertrag: `{ eingabe() → Eingabe für einen Schritt, fertig() → 'sieg'|'tod'|'gescheitert'|null, befreie() → bool, versetzt, lage() }`. Bei Strecken heißt `sieg` Zieleinlauf (`g.ergebnis.geschafft`). Fahrer je Laufzeit:

| `art` | Datei | was er tut | `gott` | versetzt (`befreie`) |
|---|---|---|---|---|
| `foot` | `foot/bot.js` | Ziel der Mission (`g.ziel`) oder nächster Gegner, Weg über `foot.nav()`, kämpft | Leben voll | 4 s kein Meter → 3 m Richtung Wegpunkt |
| `trail` | `fahrer/trail.js` | Spur halten, durch die Tore, vor Kurven Gas weg/bremsen (Krümmung der nächsten 45 m) | – (kein Sturz) | steht 4 s → zurück auf die Spur |
| `rally` | `fahrer/rally.js` | Mittellinie der Prüfung (Zielpunkt 7 m + 0,55 s voraus), Kurventempo aus der Haftung, nie Handbremse | – | unter 1 m/s für 4 s → zurück auf die Strecke (+3 s) |
| `moto` | `fahrer/moto.js` | Gatter: Gas halten; Boden: `moto.pilot()` (Linie und Tempo-Profil der KI-Fahrer), in der Luft neutral; ohne Rennen `sieg` nach einer Runde | Sturz → sofort zurücksetzen | Sturz mit `gott`, oder steht 4 s |
| `huepf` | `fahrer/huepf.js` | Plattformen in Listen-Reihenfolge bis ins Portal, springt vor Lücken und Stufen, Doppelsprung/Dash wenn nötig, wartet auf fahrende Plattformen, umläuft Stacheln und Drehbalken; Sterne sammelt er nicht | – (Stürze kosten Zeit) | 4 s kein Fortschritt → nächster Checkpoint (`huepf.teleport`) |

`car` (Auto-Arena) hat noch keinen Fahrer. Selbsttest aller Fahrer im Browser: `npm run build && node tests/e2e/probespiel-alle.mjs`.
- **Für alle Genres** (Rennen, Hüpfspiel; ohne diese Felder bleibt alles wie bei Häuserkampf):

| Wo | Feld | Bedeutung |
|---|---|---|
| Kampagne | `worte: { einheit, einheiten, kopf, besprechung, naechste, starten, stufen: [3] }` | Wörter im Menü, Standard `Einsatz`/`Missionen`/`Einsätze`/`Einsatzbesprechung`/`Nächste Mission`/`Einsatz starten`/`Rekrut, Soldat, Veteran`; `menueWorte(kampagne)` füllt Lücken |
| Kampagne | Schlüssel `'art:id'` | jede Art: `strecke:wald`, `level:1-2`, `auto:kaefer` (Regel `/^[a-z]+:[\w-]+$/`) |
| Mission | `wertung(stats, stufe) → [{ name, wert, punkte }]` | ersetzt die Shooter-Zeilen von `werte()`; Stufen-Faktor und Sterne bleiben |
| Ziel | `{ typ: 'zeit', sek, dann: 'überleben' \| 'erreichen', ort?, r? }` | überleben: nach `sek` geschafft; erreichen: Ort (oder `erfuelle(id)`) vor Ablauf, sonst gescheitert mit Grund `'zeit'` |
| Ziel | `{ typ: 'sammeln', tag, anzahl = 1 }` | zählt `mission.sammle(tag, n)`, solange das Ziel aktiv ist |
| Menü | Schirm `'start'` `{ titel, pitch, bild?, bestwerte: [{ name, wert }], knopf = 'Los' }` | Startschirm ohne Kampagne → `'start'`, `'einstellungen'`; `knopf: null` = Start-Knopf des Hubs. `'abschluss'` zeigt mit `rekord: true` „Neuer Rekord“ |
| Musik | `'rennen'` (140 BPM, mixolydisch), `'huepf'` (120 BPM, Dur), `stueckFuer(art, spec)` | `art` = `__hub.laufzeit()`: foot → einsatz, trail/rally/moto/car → rennen, huepf → huepf; `spec.musik` gewinnt |
| Speicher | `createFortschritt(sp, null)`, `rekord(key, wert, { besser: 'kleiner' \| 'groesser' }) → { neu, alt }`, `bestwert(key)` | Bestwerte ohne Kampagne unter `rekorde.<key>` |
| Speicher | `rekordeFuer(hud, slug)` (`src/kit/rekorde.js`) → `rekord(key, wert, { besser }) → { neu, alt, best }`, `bestwert`, `uebernehmeAlt`, `probe` | so speichern Trail (`rekorde['zeit:<kurz>']`), Rallye (`rekorde`/`zwischenzeiten['pruefung:<kurz>']`) und Hüpf (`rekorde.<name>`, Geist bleibt `spielwerk-geist:<slug>`); alte Schlüssel `trail:<slug>[…]`, `pass17:v3:<slug>:[…]`, `spielwerk-rekord:<slug>:<name>` werden einmal übernommen; im Probespiel wird nichts gespeichert |
| Spec | `shell: false` | eigenes Menü statt Startschirm/Pause aus dem Kit (Motocross) |
| Speicher | `sp.uebernehmeAlt([{ schluessel, nach, lese }])` | liest alte localStorage-Schlüssel genau einmal herüber (`migriert.<schluessel>`), alte bleiben stehen |

- **Leistung**: `spec.leistung = { low: 60, medium: 60, high: 90, ultra: 60 }` = Soll-Bildrate je Stufe. Gemessen wird in der App: Mehr → System → „Probespiel starten“ (Bot in Echtzeit auf der gewählten Stufe, ohne Nachregeln). „Erreicht“ heißt: Bildrate ≥ Soll und Bildzeit p95 ≤ 1,5 × Sollzeit; das Ergebnis je Stufe liegt im Spielstand (`leistung.<stufe>`) und steht in der Liste darunter. Im Selbsttest (SwiftShader, keine echte Bildrate) gelten auf Niedrig feste Budgets (`tests/e2e/haeuserkampf.mjs`): Mission 1 ≤ 143 Zeichenaufrufe und 425.900 Dreiecke, jede Mission ≤ 220 und 470.000, Schrittzeit p95 ≤ 8 ms.
  - Stand Etappe 1 (Bot auf Niedrig, `npm run bot`): alle sechs Missionen von Häuserkampf ehrlich auf „leicht“ geschafft, 0 Fehler; Schrittzeit p95 0,6–1,0 ms (größter Einzelschritt 17,6 ms); am Endbild 73–198 Zeichenaufrufe und 307.000–406.000 Dreiecke. Echte Bildraten je Stufe: noch nicht gemessen (braucht Jonis Grafikkarte, Knopf „Probespiel“).
