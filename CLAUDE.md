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

## Regeln
- Nichts per CDN laden, alles bündeln. Keine fetch-Aufrufe an fremde Hosts.
- Audio/Pointer-Lock nur aus Klick-Handlern. `localStorage` immer in try/catch.
- Physik nur in festen 1/60-s-Schritten.
- Assets nur CC0/CC-BY/MIT, jede Quelle in `CREDITS.md`.
- Vor jedem Veröffentlichen: `npm run check` muss „ALLES GRÜN“ melden.
- Zwischenstände auf `wip/*`- oder `claude/*`-Zweig pushen, nach `main` erst bei Jonis „passt“.
