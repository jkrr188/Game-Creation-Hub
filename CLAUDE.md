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

## Modelle (3D-Assets)
- Hub → Assets → „Modelle suchen“ (nur lokal): KI (Haiku, ohne Werkzeuge) macht aus Jonis Begriff englische Suchwörter, `tools/asset-search.mjs` sucht auf Sketchfab + Poly Haven, nur CC0/CC-BY. Bilder laufen über `/api/assets/thumb`.
- „Einbauen lassen“ lädt nach `games/<slug>/assets/<name>/` (`model.glb` oder `model.gltf`, `herkunft.json`), schreibt eine Zeile in `CREDITS.md` und schickt Claude den Auftrag. Sketchfab-Token liegt in `.spielwerk/sketchfab-token` (nie ausgeben).
- Einbauen: im Spec `bike: { model: 'assets/<name>/model.glb' }` (Motorrad) bzw. `player: { model: … }` (Auto), auch als `{ url, size, rotateY, y, keepWheels, rider }`. Sonst `loadModel(url, { spec, size, rotateY })` aus `src/kit/assets.js`. Pfade relativ zu `games/<slug>/`, keine fremden Adressen, kein Draco/Meshopt.
- `npm run build` kopiert `games/*/assets/**` nach `dist/hub/games/…`. Neue Modelle lösen kein Neuladen aus, erst die Code-Änderung.

## Regeln
- Nichts per CDN laden, alles bündeln. Keine fetch-Aufrufe an fremde Hosts.
- Audio/Pointer-Lock nur aus Klick-Handlern. `localStorage` immer in try/catch.
- Physik nur in festen 1/60-s-Schritten.
- Assets nur CC0/CC-BY/MIT, jede Quelle in `CREDITS.md`.
- Vor jedem Veröffentlichen: `npm run check` muss „ALLES GRÜN“ melden.
- Zwischenstände auf `wip/*`- oder `claude/*`-Zweig pushen, nach `main` erst bei Jonis „passt“.
