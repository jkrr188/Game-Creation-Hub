# Spielwerk – Game Creation Hub

Antworten an Joni: Deutsch, kurz und klar. Design: `docs/superpowers/specs/2026-12-17-spielwerk-design.md`.

## Befehle
- `npm run build` → `dist/hub/` (Hub + aktives Spiel, Engine-Chunks gehasht)
- `npm run check` → Selbsttest headless (WebGL2/SwiftShader): fahren, schießen, Stile, Handy-Touch, Fotos `dist/shot-*.png`
- Lokal (Joni, Ubuntu): `start-spielwerk.sh` / Desktop-Symbol → `tools/hub-server.mjs` auf localhost:5178, Chat ruft `claude -p` auf. Anleitung `LOKAL-STARTEN.md`.
- Vorschau: `dist/hub/*` per `publish_files` auf das Artifact aus `artifact.json` (Slug + Version). Nach jedem Veröffentlichen `version` dort aktualisieren.

## Aufbau
- `games/<slug>/game.js`: Spec (Teile per ID) + Hooks (`on:`). Hier entsteht ein Spiel.
- `src/kit/`: fertige Systeme (physics, runtime mit Waffen/KI/Wellen/Kameras, styles, models, fx, audio, input, hot). Nur lesen, wenn ein Spiel etwas braucht, das es noch nicht gibt.
- `src/hub/`: Oberfläche (Werkstatt-Leiste + Vorschau).

## Regler (tune)
- Jedes Spiel hat in `game.js` eine Liste `tune: [...]` mit 6–12 Reglern in 2–4 Gruppen. Der Hub zeigt sie links unter „Werte“.
- Eintrag: `{ group, key: 'bike.topSpeed', label, min, max, step, show?, unit?, hint?, type?: 'toggle'|'choice', options?, invert?, restart? }`. `key` = Pfad im Spec, `min/max/step` in Rohwerten, Anzeige = Wert × `show` (bei `invert`: `show / Wert`, dann min/max in Anzeige-Einheit).
- Die Laufzeit muss den Wert live lesen oder in `api.retune(key, value)` nachziehen; sonst `restart: true`.
- Joni-Werte liegen im Browser (`spielwerk-tune:<slug>`) und verfallen, sobald sich der Standard in `game.js` ändert. „An Claude geben“ schickt „Übernimm diese Werte fest …“ → Zahlen als neue Standardwerte eintragen.

## Modelle, Strecken, Böden, Himmel (Assets)
- **Textur-Bibliothek zuerst** (eingebaut, CC0, kein Download): 53 PBR-Materialien in `assets/library/<gruppe>/<id>/` (Gruppen gelaende · stadt · aussen · innen; IDs, Namen, Kachelgröße `scale_m` in `assets/library/library.json`). Im Spec `world.ground: 'lib:gras_kurz'`, `track.surface: 'lib:schlamm_reifenspuren'` oder als Objekt `{ texture: 'lib:asphalt_alt', tile, tint, metal, styles: ['realistic'] }` (ohne tile = echte Größe; `styles` = nur in diesen Art-Styles, sonst Stil-Boden). Im Code `applyMat(mesh, 'backstein_rot', { size: 4 })` / `mat(id, { size, tile, tint, metal, style })` aus `src/kit/materials.js` (size = Meter, die UV 0..1 abdecken). Hub → Assets → „Bibliothek“: Klick → sofort als Boden/Streckenbelag, „Behalten“ schickt die Spec-Zeile. `npm run build` kopiert sie nach `dist/hub/assets/library/`.
- Hub → Assets → „Assets suchen“ (nur lokal): Kategorie wählen (Alles · Fahrzeuge · Figuren · Waffen · Strecken & Orte · Requisiten · Böden · Himmel). KI (Haiku, ohne Werkzeuge) macht aus Jonis Begriff + Kategorie englische Suchwörter, `tools/asset-search.mjs` sucht: Modelle/Orte auf Sketchfab (mit Kategorie-Filter) + Poly Haven, Böden auf Poly Haven (Texturen) + ambientCG, Himmel auf Poly Haven (HDRIs). Nur CC0/CC-BY. Bilder laufen über `/api/assets/thumb`. Vorschläge je Kategorie: `assetIdeas: { all: [...], places: [...], ground: [...], sky: [...] }` in `game.js`.
- Download nach `games/<slug>/assets/<name>/` + `herkunft.json` (mit `kind`) + Zeile in `CREDITS.md` (muss bleiben): Modell/Ort `model.glb`/`model.gltf`, Boden `color.jpg` (+ `normal.jpg`, `rough.jpg`, `ao.jpg`), Himmel `sky.hdr`. Sketchfab-Token liegt in `.spielwerk/sketchfab-token` (nie ausgeben).
- „Einbauen lassen“ schickt Claude den Auftrag. Böden und Himmel auch „Sofort anwenden“ (live, ohne Claude, bis zum Neuladen); „Behalten“ schickt Claude die eine Spec-Zeile.
- Einbauen im Spec (Pfade relativ zu `games/<slug>/`, keine fremden Adressen, kein Draco/Meshopt):
  - Fahrzeug: `bike: { model: 'assets/<name>/model.glb' }` (Motorrad) bzw. `player: { model: … }` (Auto), auch `{ url, size, rotateY, y, keepWheels, rider }`. Sonst `loadModel(url, { spec, size | scale, rotateY })` aus `src/kit/assets.js`.
  - Strecke/Ort (Auto-Arena): `world.model: { url, size: 120 | scale, y, rotateY, collide: true, spawn?: [x, y, z], spawnYaw?, walls?: false }`. Auto fährt auf dem Modell (fester Rapier-Trimesh, höchstens 300 k Dreiecke, sonst Arena + Meldung), Gegner/Requisiten/Pickups landen per Strahl auf der Oberfläche, Rausfallen → zurück zum Start. `collide: false` = nur Deko in der normalen Arena. Ohne `world.model` bleibt alles wie bisher.
  - Boden: `world.ground: { texture: 'assets/<name>/', tile: 4 }` (tile = Meter je Kachel; Derby auch `repeat` = Kacheln über die Arena). Motocross: `world.ground` = Gelände, `track.surface: { texture, tile }` = Fahrbahn (Band über der Strecke). Realistisch: Farbe + Normal + Rauheit + AO; Toon/Low-Poly: nur Farbbild, leicht in Stil-Farbe getönt.
  - Himmel: eingebaut `world.sky: { hdri: 'lib:mittag_wolken' | 'lib:abendrot', styles: ['realistic'] }` (CC0, `assets/library/himmel/`), sonst `world.sky: { hdri: 'assets/<name>/sky.hdr', intensity: 1, background: true, rotateY?, styles? }` (rotateY = Grad, Sonnenleuchten im HDRI zur Sonne drehen) → Hintergrund in allen Stilen, Licht/Spiegelungen in Realistisch (voll) und Low-Poly (halb), Toon nur Hintergrund. Ohne `sky` der eingebaute Himmel.
  - Motocross-Deko: `world.scenery: [{ url, size, along, side, rotateY } | { url, size, pos: [x, y, z] }]` (ohne Kollision). Eine ganze Modell-Strecke zum Fahren gibt es fürs Motorrad nicht – die Strecke bleibt prozedural.
  - Fehlt eine Datei: Standard bleibt, Meldung im Spiel + Fehlerkarte im Chat.
- `npm run build` kopiert `games/*/assets/**` nach `dist/hub/games/…`; der lokale Dienst liefert frisch geladene Assets auch vorher schon aus. Neue Assets lösen kein Neuladen aus, erst die Code-Änderung.

## Grafik (Kino-Look, GPU)
- Stufen Niedrig · Mittel · Hoch · Ultra (`src/kit/tiers.js`), Nachbearbeitung in `src/kit/post.js` (TSL/RenderPipeline: GTAO, Glühen, Farblook, Vignette, Korn, FXAA/SMAA, Bewegungsunschärfe auf Ultra, Tiefenunschärfe im Fotomodus). Realistisch = AgX + Look „Kino“, Toon/Low-Poly leichter.
- Sonne für Realistisch im Spec: `world.light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4, exposure?, sky?, fog? }` (flach = lange Schatten, goldene Stunde ≈ 12–18°; Sonne seitlich zur Kamera, nicht direkt voraus; `fog` = Faktor Nebeldichte, bei Abend-HDRI ≈ 0.3–0.5). Spiele sollen in Realistisch + Ultra schön sein: Himmel-HDRI + Sonne passend wählen.
- Stufe beim ersten Start automatisch nach GPU (`src/hub/gpu.js`: Software → Niedrig, eingebaut → Mittel, RTX/RX → Ultra), Jonis Wahl bleibt (`spielwerk-grafik`), auf Hoch/Ultra 5 s unter 40 fps → eine Stufe runter. Tests: `#q=ultra` erzwingt.
- GPU-Hinweis oben im Spiel bei Software/eingebauter GPU/ohne WebGPU. `start-spielwerk.sh` öffnet Chrome als App-Fenster mit WebGPU/Vulkan, NVIDIA per PRIME-Offload (`SPIELWERK_DRYRUN=1` zeigt nur den Befehl).
- Fotomodus: F / Ansicht → „Fotomodus starten“ (Esc raus), `__hub.photo`.

## Regeln
- Nichts per CDN laden, alles bündeln. Keine fetch-Aufrufe an fremde Hosts.
- Audio/Pointer-Lock nur aus Klick-Handlern. `localStorage` immer in try/catch.
- Physik nur in festen 1/60-s-Schritten.
- Assets nur CC0/CC-BY/MIT, jede Quelle in `CREDITS.md`.
- Vor jedem Veröffentlichen: `npm run check` muss „ALLES GRÜN“ melden.
- Zwischenstände auf `wip/*`- oder `claude/*`-Zweig pushen, nach `main` erst bei Jonis „passt“.
