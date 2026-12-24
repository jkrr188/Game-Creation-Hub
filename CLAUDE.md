# Spielwerk – Game Creation Hub

Antworten an Joni: Deutsch, kurz und klar. Design: `docs/superpowers/specs/2026-12-17-spielwerk-design.md`.

## Befehle
- `npm run build` → `dist/hub/` (Hub + aktives Spiel, Engine-Chunks gehasht)
- `npm run check` → ganzer Selbsttest headless (WebGL2/SwiftShader), vor dem Veröffentlichen: baut `dist/hub`, Node-Tests parallel, Browser-Tests nacheinander, Zeit-Tabelle (`--stopp` = beim ersten Fehler aufhören). Fotos `dist/shot-*.png`
- `npm run check:schnell` → beim Arbeiten: nur Tests, die die geänderten Dateien betreffen (Zuordnung `MAP` in `tools/check.mjs`; `--nur hub,moto` für einzelne). Testliste = `TESTS` in `tools/check.mjs`.
- Lokal (Joni, Ubuntu): `start-spielwerk.sh` / Desktop-Symbol → `tools/hub-server.mjs` auf localhost:5178, Chat ruft `claude -p` auf. Anleitung `LOKAL-STARTEN.md`. Update beim Start: `tools/stand-holen.sh` (sichert eigene Änderungen als Commit, löst Konflikte nur in Unity-eigenen Dateien selbst, nennt sonst den Grund; Test `tests/stand-holen.mjs`).
- Spielwerk-App (`app/`, Electron als optionale Abhängigkeit): `start-spielwerk.sh` → `app/start.cjs` (Sandbox/X11/PRIME) → `app/main.cjs` (GPU-Schalter, Navigations-Sperre, nur localhost:PORT im Fenster, Regeln in `app/policy.cjs`). `start.cjs` wartet auf `.spielwerk/app-ready` (main schreibt es, wenn das Fenster da ist), sonst Exit 1 → Fallback Chrome-App-Fenster, dann xdg-open; `SPIELWERK_BROWSER=chrome|xdg`, `SPIELWERK_GPU_FLAGS=off`. „Installiert“ = `start.cjs --installed` (dist/version + path.txt); Download im Hintergrund nach dem Fensteröffnen, 1×/Tag, braucht Node ≥ 22.12. Kein Lebenszeichen (`spielwerkApp.ready()`) / einfarbiges Fenster / wiederholte Abstürze → sicherer Grafik-Modus; System-Reiter schaltet von Hand um. Test `tests/app.mjs` (+ echter Start im Xvfb).
- Chat-Modi (`MODES` in `tools/hub-server.mjs`, je Weg `pfadOptionen` in `tools/auftrag.mjs`): Schnell = Sonnet/low · Normal = Opus/medium auf dem schnellen, sonst Opus/high (Standard) · Gründlich = Opus/high, immer gründlicher Weg · Meisterwerk = Opus/xhigh + Ultracode, nur 1 Auftrag. Opus mit `--fallback-model sonnet`; Version festgelegt in `CLAUDE_ENV` (`ANTHROPIC_DEFAULT_OPUS_MODEL`, bei neuem Opus dort ändern), das benutzte Modell steht unter jedem Auftrag. „Erweitert“ = Modell/Denken/Ultracode einzeln. Limit-Ampel aus `rate_limit_event`, Verbrauch pro Auftrag aus dem `result`-Ereignis. Kein Zeitlimit, nur Stopp.
- Prüf-Browser (`tools/probespiel-kern.mjs`): Playwright, wenn installiert, sonst das Electron der App (Jonis Rechner). `SPIELWERK_PRUEF_TREIBER=playwright|electron` erzwingt einen, `SPIELWERK_PRUEF_GPU=0` = Software-Grafik. Von Hand: Hub → Bauen → Fertig → „Gründlich prüfen“ oder nur der Bot mit `npm run build && node tools/probespiel.mjs <slug>`. Fällt der Prüf-Browser aus, gilt das Spiel als ungeprüft, nicht als kaputt.
- Browser-Lock: Auf kleinen Rechnern (≤ 16 GB) immer nur ein Prüf-Browser gleichzeitig, sonst Speicher-Absturz. Arbeiten mehrere Agenten parallel, startet jeder Browser-Befehl mit `flock <gemeinsame Datei> <Befehl>`. `tools/check.mjs` kennt kein `--help` (unbekannte Schalter starten den ganzen Check); nur ansehen: `--liste`, `--trocken`.
- Messlatte (`tools/messlatte.mjs`, 6 feste Aufträge in `tools/messlatte/prompts.json`): `MESSLATTE_ECHT=1 node tools/messlatte.mjs erzeugen --lauf <name> --basis <ref>` → `bewerten --lauf <name> --urteil` → `vergleichen <a> <b>`. Kostet echtes Abo (1–2 h), nie Teil vom Check, nur auf Jonis Wunsch. Fair nur mit gleichem Modell: „opus“ ist ein Alias, festlegen mit `ANTHROPIC_DEFAULT_OPUS_MODEL=<id>`; benutztes Modell steht je Auftrag unter `models`. Ergebnisse in `tools/messlatte/ergebnisse/`.
- Rückfragen-Karten (`src/hub/rueckfragen.js`, `tools/rueckfragen.mjs`): Auswahl „Rückfragen“ neben „Senden“ (0 · 1–2 · 3–4 · so viele wie nötig, `spielwerk-rueckfragen`). Ab 1–2 fragt `POST /api/fragen` zuerst Haiku ohne Werkzeuge nach Fragen zum Anklicken (`{fragen:[{frage,antworten,empfohlen}]}`); „Los“ schickt Auftrag + „Antworten auf Rückfragen:“. Keine/kaputte Fragen oder „Überspringen“ → Auftrag direkt, Claude nennt am Ende „Annahmen: …“ (wie bei 0). Test `tests/rueckfragen.mjs`.
- Hub-Chat-Internet: `WebSearch` + `WebFetch` nur für Code-Seiten (`WEB_HOSTS` in `tools/hub-server.mjs`). Gefundener Code nur mit MIT/ISC/BSD/Zlib/Apache-2.0/CC0/Unlicense nach `src/vendor/<name>/` (+ LICENSE, Zeile in `CREDITS.md`), nie zur Laufzeit nachladen.
- Vorschau: `dist/hub/*` per `publish_files` auf das Artifact aus `artifact.json` (Slug + Version). Nach jedem Veröffentlichen `version` dort aktualisieren.

## Unity-Umstieg (ab 24.12.2026)
- Alle Spiele und neue Spiele gehen nach Unity 6.3 LTS mit HDRP, Plan und Reihenfolge: `docs/superpowers/specs/2026-12-24-unity-umstieg-design.md`. Browser-Spiele bleiben, bis ihr Ersatz da ist.
- Ein Unity-Projekt für alle Spiele: `unity/GameCreationHub/`. Claude steuert den Editor mit der kostenlosen Unity CLI (`unity eval`, `unity test`, `unity build`).
- `node tools/unity/export-haeuserkampf.mjs` schreibt Straße, Waffen, Gegner und Missionen nach `unity/GameCreationHub/Assets/Daten/haeuserkampf/` (Meter, X = Ost, Z = Nord); nach Änderungen am Häuserkampf neu laufen lassen. Test `tests/unity.mjs`.
- Ebenso nach Änderungen an der Browser-Vorlage: `node tools/unity/export-nachtflut.mjs`, `export-strassenrausch.mjs`, `export-sternensprung.mjs`, `export-waffen.mjs`. Rechentests ohne Unity je Spiel: `dotnet run -c Release --project unity/werkzeuge/<name>` (Liste in `unity/README.md`).
- Bauen, Bilder, Bildrate ohne Fenster: `unity/README.md`; Methoden und Programm je Spiel stehen in `Assets/Spiele/<slug>/spiel.json`. Motocross plant seine Strecke selbst (`Laufzeit/Strecke.cs`). Freies Material für Motocross: `Assets/Spiele/motocross/Material/liste.json`; Motorklang: `Assets/Basis/Ton/`.

- Unity im Hub: Kennung `unity-<slug>`, Spiel = Ordner mit `spiel.json` in `Assets/Spiele/` (Felder in `tools/unity/projekt.mjs`, `start`/`bauen`/`programm` nur für Spiele mit eigenem Bau-Skript). „Neues Spiel“ macht nur noch Unity-Spiele (aus `tools/unity/vorlage/`).
- Einzige Stelle, die Unity startet: `tools/unity/editor.mjs` (offener Editor über Dateien in `Library/Hub/`, sonst `-batchmode`); Gegenstück in Unity: `Assets/Basis/Hub/` (Bau-Werkzeug, Prüflauf mit Bildern, Regler, Szenen-Helfer). `tools/unity/dienst.mjs` = `/api/unity*`.
- Chat bei Unity-Spielen: eigene Texte `tools/unity/vorlagen/`, Schreibrecht nur auf `Assets/Spiele|Basis|Daten` (nicht `Basis/Hub`), Bash nur `node tools/unity/hub.mjs …` (kompilieren, szene, fotos, suchen, holen, material). Doku für den Hub-Claude: `docs/unity-api.md`. Eigene Checkliste `UNITY_PUNKTE`. `Erzeugt/` ist nie im Repo, der Bauplan baut die Szene neu.
- **Unity-Repertoire** (gemeinsame Materialien, Modelle, Pflanzen, Himmel, Aufkleber in 4K, 418 Stück): im Code `using Rep = Basis.Repertoire.Repertoire;` bzw. `"rep:<id>"`, Beschreibung `docs/unity-api.md`, Übersichtsbilder `docs/bilder/repertoire/`. Auswahl von Hand in `tools/unity/repertoire/auswahl-*.json`, danach `node tools/unity/repertoire.mjs katalog` (schreibt `Assets/Basis/Repertoire/katalog.json` und den Block in `CREDITS.md`). Dateien lädt der Bau geprüft nach `Repertoire/Dateien/` (nicht im Repo), Eigenes liegt in `Repertoire/Eigen/` (erzeugt von `unity/werkzeuge/repertoire/`). Alles ansehen: `Basis.Repertoire.Schaukasten.Bilder`. Modelle mit Namensnennung: `Assets/Basis/Modelle/nachladen.json` (`repertoire.mjs modelle <commit>`). Test `tests/repertoire.mjs`.
- Tests ohne Unity: `tests/unity-dienst.mjs` (Ersatz-Editor `tests/fixtures/fake-unity.mjs`, `SPIELWERK_UNITY=<Pfad>` erzwingt einen Editor), `tests/e2e/unity-hub.mjs`.

## Spiel bauen oder ändern – zuerst lesen
**Lies zuerst `docs/kit-api.md` und das passende Rezept in `docs/rezepte/`; `src/kit` nur bei Bedarf.**
- `games/<slug>/game.js`: Spec (Teile per ID) + Hooks (`on:`). Neues Spiel: `docs/rezepte/neues-spiel.md` (Vorlage `games/_vorlage/`, Eintrag in `src/hub/main.js`).
- Hooks sehen die Szene nur über `g`: eigene Teile mit `g.add(g.build.gate(…), { x, z, yaw, solid })` oder `g.THREE`-Meshes (kit-api §4); feste Requisiten `world.props: [{ id, pos: [x, z], yaw }]`.
- `src/kit/`: fertige Systeme (runtime = Auto, moto = Motorrad, foot = Ego-Shooter, huepf = 3D-Hüpfspiel, bau = Häuser/Möbel/Stadtviertel, physics, styles, materials, assets, models, fx, audio, input, post, tiers). Wenn ein Spiel etwas Neues braucht: Kit erweitern und `docs/kit-api.md` mitpflegen.
- `src/hub/`: Oberfläche (Werkstatt-Leiste + Vorschau). Oben vier Bereiche (`src/hub/bereiche.js`, Tabelle `BEREICHE`): **Spielen** (Spiel: Blick/Ton/Tempo + Bibliothek, Tasten) · **Bauen** (Werte, Fertig, Neues Spiel/Bausteine/Versionen, Chat) · **Aussehen** (Stil & Grafik = `#tab-ansicht`, Assets) · **Mehr** (System, Einstellungen, Technik). Zu einem Reiter springen: `zeigeReiter('tab-…')`. Neuer Reiter = Zeile in `BEREICHE` + `tests/fixtures/bereiche.mjs`.
- `npm run check` prüft u. a., dass Doku, Rezepte, Bibliotheks-Liste und Spiele zusammenpassen (`tests/docs.mjs`, `--fix` schreibt die Material-Liste neu).

## Chat-Pipeline (`tools/hub-server.mjs`)
- Jeder Auftrag wird eingeordnet (`tools/auftrag.mjs`): neu · feature · level · gefuehl · look · fehler · sonst. Der Prompt kommt aus `tools/vorlagen/<typ>.md`.
- **Schneller Weg** (Gefühl, Fehler; Modus Schnell immer): bauen, sofort „Fertig“, danach kurze Nachprüfung im Hintergrund. Keine automatische Fix-Runde; ist ein Pflichtpunkt offen, kommt eine Karte mit „Beheben“.
- **Mittlerer Weg** (Look, Sonstiges, also offene Wünsche wie „mach die Gegner cooler“): ohne Plan bauen → kurze Prüfung mit Bildern → eine Runde (Pflichtpunkt beheben, sonst Blick-Runde) → „Fertig“. Höchstens 15 min bis zum Start der Runde.
- **Gründlicher Weg** (neu, feature, level, lange Aufträge, großer Umbau): Plan (nur lesend) → bauen → Prüfung mit Bot und Bildern → Checkliste → höchstens 2 weitere Runden (Gründlich 3, Meisterwerk 6), davon eine Blick-Runde, wenn die Technik grün ist. Stopp ohne Fortschritt oder nach 30 min (45/90).
- Studio („Mit Claude entwickeln“) = gründlicher Weg, nicht mehr automatisch Meisterwerk.
- Fertig-Checkliste (`tools/checkliste.mjs`): 19 Punkte, Score, 4 Pflichtpunkte; Fakten aus `tools/spielpruefung.mjs`, Anzeige `src/hub/fertig.js`. Schwellen stehen nur in `tools/` (für den Hub-Claude gesperrt).
- Läufe: `.spielwerk/laeufe/<id>/` (`auftrag.json`, `plan.json`, `zeiten.json`, `runde-N/` mit Bildern und Bericht, die letzten 20), dazu `.spielwerk/laeufe.jsonl` und `.spielwerk/checkliste/<slug>.json`. Gespräch je Spiel getrennt (`sessions.json`).
- Tests: `auftrag`, `pipeline`, `checkliste`, `server` (Prüfung als Attrappe: `SPIELWERK_PRUEFUNG=attrappe`), `spielpruefung`, `probespiel-alle`.

## Regler (tune)
- Jedes Spiel: `tune: [...]` mit 6–12 Reglern in 2–4 Gruppen (Format in `docs/kit-api.md` §5); Ausnahme Ego-Shooter: bis 19 in 5 Gruppen (`footSetup` gibt 12, dazu eigene Gruppe „Welt“); Hüpfspiel: `huepfSetup` gibt 13 in 4 Gruppen. Wert live lesen oder per `api.retune` nachziehen, sonst `restart: true`.
- Joni-Werte liegen im Browser (`spielwerk-tune:<slug>`) und verfallen, sobald sich der Standard in `game.js` ändert. „Übernimm diese Werte fest …“ → Zahlen als neue Standardwerte eintragen.

## Assets (Modelle, Böden, Himmel)
- **Textur-Bibliothek zuerst**: 53 CC0-PBR-Materialien + 2 HDRI-Himmel in `assets/library/` (Liste in `docs/kit-api.md` §7, Quelle `assets/library/library.json`). Spec `world.ground: 'lib:gras_kurz'`, Code `applyMat(mesh, 'backstein_rot', { size: 4 })`. `npm run build` kopiert sie nach `dist/hub/assets/library/`.
- Hub → Aussehen → Assets → „Assets suchen“ (nur lokal): KI (Haiku, ohne Werkzeuge) macht Suchwörter, `tools/asset-search.mjs` sucht auf Sketchfab + Poly Haven + ambientCG (nur CC0/CC-BY), Bilder über `/api/assets/thumb`. Vorschläge: `assetIdeas` im Spec.
- Download nach `games/<slug>/assets/<name>/` + `herkunft.json` + Zeile in `CREDITS.md` (muss bleiben). Sketchfab-Token liegt in `.spielwerk/sketchfab-token` (nie ausgeben).
- „Einbauen lassen“ schickt Claude den Auftrag; Böden/Himmel auch „Sofort anwenden“ (live bis Neuladen), „Behalten“ schickt die Spec-Zeile. Einbau-Felder (`player.model`, `bike.model`, `world.model`, `world.ground`, `track.surface`, `world.sky`, `world.scenery`): `docs/kit-api.md` §3 + §6.
- `npm run build` kopiert `games/*/assets/**` nach `dist/hub/games/…`; der lokale Dienst liefert neue Assets sofort. Neue Assets lösen kein Neuladen aus, erst die Code-Änderung.

## Grafik (Kino-Look, GPU)
- Stufen Niedrig · Mittel · Hoch · Ultra · Kino (Kino nur von Hand; `src/kit/tiers.js`), Nachbearbeitung in `src/kit/post.js` (TSL/RenderPipeline: GTAO/SSGI, SSR, Lichtstrahlen, Kanten, TAA/TAAU, FSR 1, Tiefen-/Bewegungsunschärfe, Glühen, Linsenreflexe, Auto-Belichtung, Farblook, Stil-Looks). 15 Art-Styles (Basis Toon/Low-Poly/Realistisch, `styleBase`; Stil-Kacheln mit Vorschaubild in Aussehen → Stil & Grafik → Darstellung), Looks in `src/kit/looks.js`.
- Grafik-Regler + Profile je Spiel-Art: `src/hub/gfx.js` (Spec `graphics: { preset }`), eigene Werte in `spielwerk-grafik-eigen`, Profil in `spielwerk-grafik-profil`. Auf „Auto“ laufen SSR/SSGI/Strahlen nur mit WebGPU.
- Sonne + Himmel für Realistisch: `world.light` / `world.sky` (Werte und Beispiele `docs/kit-api.md` §6). Spiele sollen in Realistisch + Ultra schön sein.
- Stufe beim ersten Start automatisch nach GPU (`src/hub/gpu.js`: Software → Niedrig, eingebaut → Mittel, RTX/RX → Ultra), Jonis Wahl bleibt (`spielwerk-grafik`), auf Hoch/Ultra 5 s unter 40 fps → eine Stufe runter. Tests: `#q=ultra` erzwingt.
- GPU-Hinweis oben im Spiel bei Software/eingebauter GPU/ohne WebGPU. `start-spielwerk.sh` öffnet die Spielwerk-App (sonst Chrome als App-Fenster) mit WebGPU/Vulkan, NVIDIA per PRIME-Offload (`SPIELWERK_DRYRUN=1` zeigt nur den Befehl). System-Reiter zeigt „Läuft in“ + WebGPU; in der App nennt der Hinweis keine Chrome-Schalter.
- Fotomodus: F / Aussehen → Stil & Grafik → Darstellung → Fotomodus „Starten“ (Esc raus), `__hub.photo`.

## Regeln
- Nichts per CDN laden, alles bündeln. Keine fetch-Aufrufe an fremde Hosts.
- Audio/Pointer-Lock nur aus Klick-Handlern. `localStorage` immer in try/catch.
- Physik nur in festen 1/60-s-Schritten.
- Assets nur CC0/CC-BY/MIT, jede Quelle in `CREDITS.md`.
- Vor jedem Veröffentlichen: `npm run check` muss „ALLES GRÜN“ melden.
- Zwischenstände auf `wip/*`- oder `claude/*`-Zweig pushen, nach `main` erst bei Jonis „passt“.
