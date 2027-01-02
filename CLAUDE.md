# Game Creation Hub

Antworten an Joni: Deutsch, kurz und klar. Seit dem 24.12.2026 gibt es nur noch Unity-Spiele (Unity 6.3 LTS, HDRP). Die alten Browser-Spiele stehen in der Git-Geschichte, siehe `docs/superpowers/specs/2026-12-24-browser-spiele-entfernen.md`.

## Befehle
- `npm run build` → `dist/hub/` (nur die Oberfläche des Hubs, esbuild).
- `npm run check:schnell` → beim Arbeiten: nur Tests, die die geänderten Dateien betreffen (Zuordnung `MAP` in `tools/check.mjs`; `--nur server,app` für einzelne, `--liste`, `--trocken` nur ansehen). `npm run check` = alles, nur vor `main`. Unbekannte Schalter starten den ganzen Check.
- Lokal (Joni, Ubuntu): `start-spielwerk.sh` / Desktop-Symbol → `tools/hub-server.mjs` auf localhost:5178, der Chat ruft `claude -p` auf. Anleitung `LOKAL-STARTEN.md`. Update beim Start: `tools/stand-holen.sh` (sichert eigene Änderungen als Commit, löst Konflikte nur in Unity-eigenen Dateien selbst, nennt sonst den Grund; Test `tests/stand-holen.mjs`).
- Hub-App (`app/`, Electron als optionale Abhängigkeit): `start-spielwerk.sh` → `app/start.cjs` → `app/main.cjs` (nur localhost:PORT im Fenster, Regeln in `app/policy.cjs`). Kein Lebenszeichen (`spielwerkApp.ready()`), einfarbiges Fenster oder wiederholte Abstürze → sicherer Grafik-Modus. Kommt die App nicht hoch, öffnet sich Chrome, dann der Standard-Browser (`SPIELWERK_BROWSER=chrome|xdg`, `SPIELWERK_GPU_FLAGS=off`, `SPIELWERK_DRYRUN=1` zeigt nur den Befehl). Test `tests/app.mjs`.

## Oberfläche und Dienst
- `src/hub/`: Startseite (`home.js`), Bühne (`unity.js`), drei Bereiche **Spielen · Bauen · Mehr** (`bereiche.js`, Tabelle `BEREICHE`), Regler (`tune.js`), Checkliste (`fertig.js`), Chat (`chat.js`). Neuer Reiter = Zeile in `BEREICHE` + `tests/fixtures/bereiche.mjs`.
- `tools/hub-server.mjs`: Dienst nur auf 127.0.0.1 mit Schlüssel. `tools/unity/dienst.mjs` = `/api/unity*`.
- Einzige Stelle, die Unity startet: `tools/unity/editor.mjs` (offener Editor über Dateien in `Library/Hub/`, sonst `-batchmode`); Gegenstück in Unity: `Assets/Basis/Hub/` (Bau-Werkzeug, Prüflauf mit Bildern, Regler, Szenen-Helfer).
- Ein Spiel = Ordner mit `spiel.json` in `Assets/Spiele/`, im Hub mit Kennung `unity-<slug>` (Felder in `tools/unity/projekt.mjs`). „Neues Spiel“ kopiert `tools/unity/vorlage/`.

## Chat
- Modi (`MODES` in `tools/hub-server.mjs`, je Weg `pfadOptionen` in `tools/auftrag.mjs`): Schnell = Sonnet · Normal = Opus (Standard) · Gründlich = Opus, immer gründlicher Weg · Meisterwerk = Opus/xhigh + Ultracode, nur 1 Auftrag. Version festgelegt in `CLAUDE_ENV` (`ANTHROPIC_DEFAULT_OPUS_MODEL`, bei neuem Opus dort ändern), das benutzte Modell steht unter jedem Auftrag.
- Jeder Auftrag wird eingeordnet (`tools/auftrag.mjs`): neu · feature · level · gefuehl · look · fehler · sonst. **Schneller Weg** (Gefühl, Fehler): bauen, „Fertig“, Nachprüfung im Hintergrund. **Mittlerer Weg** (Look, Sonstiges): bauen, Bilder ansehen, eine Runde nachbessern. **Gründlicher Weg** (neu, feature, level, lang): Plan → bauen → prüfen → höchstens 2 weitere Runden (Gründlich 3, Meisterwerk 6), mit Zeitgrenze und Stopp ohne Fortschritt (`tools/pipeline.mjs`).
- Texte für den Hub-Claude: `tools/unity/vorlagen/` (gebaut von `tools/vorlagen.mjs`), Anleitung `docs/unity-api.md`. Schreibrecht nur auf `Assets/Spiele|Basis|Daten` (nicht `Basis/Hub`), Bash nur `node tools/unity/hub.mjs …` (kompilieren, szene, bilder, fotos, modell, welt, suchen, holen, material).
- Tempo: Optik-Wünsche (`vorlagen/schwarm.md`) und alles, was sich in Teile schneiden lässt, verteilt Claude auf 3–6 `helfer` (`helfer()` in `tools/vorlagen.mjs`, ohne Unity).
- Bilder ohne Fenster: `hub.mjs bilder <spiel> [szene] [--an <Ding>]` baut die Szene und fotografiert sie im selben Unity-Start (`Basis/Hub/Editor/HubBilder.cs`), auch während Joni spielt. `fotos` startet dagegen das fertige Spiel im Fenster und misst die Bildrate.
- Modelle ohne Unity: `hub.mjs modell <spiel> <skript.py>` startet Python-Skripte aus `Assets/Spiele/<spiel>/Modellbau~/` (Regeln je Spiel in VERTRAG.md dort), ein Bild dauert Sekunden. Gemeinsame Figuren und Ego-Waffen: Feld `modelle` in `spiel.json`. Für alle Spiele in `Assets/Basis/Modellbau~/`: `formen.py`, `veredeln.py` (Kanten, Rost, Schmutz), `messen.py` (Fehler im Modell), `zeig.py` (Vorher | Nachher). `tools/unity/modellbau.mjs` holt Python und Blender einmal nach `~/.cache/game-creation-hub/`, `modellbau/los.py` sperrt Schreiben außerhalb des Spiels, Netz und Programme. Zwischenbilder im Chat: `tools/chatbilder.mjs`. Test `tests/modellbau.mjs`.
- Die Karte des Spiels (`tools/unity/karte.mjs`) sagt ihm, welche Datei was macht. Spiele mit mehreren Szenen bauen nur die geänderten (`szenen` und `quellen` in `spiel.json`; neue Datei, die nur eine Strecke betrifft → dort bei `nur` eintragen). Bei F8 kommt zuerst die Szene, in der gespielt wird, der Rest folgt im Hintergrund. Wo die Zeit bleibt: `zeiten` in `.spielwerk/laeufe.jsonl` und `schritte.json` je Lauf (`tools/schrittzeiten.mjs`).
- Fertig-Checkliste (`tools/checkliste.mjs`): Schwellen nur dort, für den Hub-Claude gesperrt. Unity baut das Spiel, startet es, macht Bilder und misst die Bildrate.
- Rückfragen-Karten: `src/hub/rueckfragen.js`, `tools/rueckfragen.mjs`. Läufe: `.spielwerk/laeufe/<id>/` (die letzten 20), Gespräch je Spiel in `sessions.json`.
- F8 im laufenden Spiel (`tools/unity/wunsch.mjs`, in Unity `Basis/Hub/Runtime/HubWunsch|HubStopp|HubWeiter.cs`): Das Spiel läuft aus einer Kopie (`Builds/.laeuft/`, feste Verknüpfungen), Unity baut daneben, danach lädt es neu und macht an derselben Stelle weiter (`HubWeiter`, je Spiel). Geänderte Werte in `werte.json` und Licht/Dinge in `welt.json` (`HubWelt.cs`, Format in `docs/unity-api.md`) wirken sofort und lösen nie einen Bau aus. Während gespielt wird, öffnet niemand ein Prüffenster.
- Internet im Chat: `WebSearch` + `WebFetch` nur für Code-Seiten (`WEB_HOSTS` in `tools/hub-server.mjs`).

## Unity (`unity/GameCreationHub/`, ein Projekt für alle Spiele)
- Bauen, Bilder, Bildrate ohne Fenster und Rechentests ohne Unity (`dotnet run -c Release --project unity/werkzeuge/<name>`): `unity/README.md`. `Erzeugt/` ist nie im Repo, der Bauplan baut die Szene neu. Ein C#-Fehler in einem Spiel sperrt alle.
- `Assets/Daten/<spiel>/`: Straßen, Missionen, Gegner, Inseln als JSON. Das ist die Quelle, direkt ändern (Meter, X = Ost, Z = Nord). Zählt als Baugrund, fremde Ordner über `daten` in `spiel.json`. Test `tests/unity.mjs`.
- **Unity-Repertoire** (gemeinsame Materialien, Modelle, Pflanzen, Himmel, Aufkleber in 4K, 418 Stück): im Code `using Rep = Basis.Repertoire.Repertoire;` bzw. `"rep:<id>"`, Beschreibung `docs/unity-api.md`, Übersichtsbilder `docs/bilder/repertoire/`. Auswahl von Hand in `tools/unity/repertoire/auswahl-*.json`, danach `node tools/unity/repertoire.mjs katalog` (schreibt `Assets/Basis/Repertoire/katalog.json` und den Block in `CREDITS.md`). Dateien lädt der Bau geprüft nach `Repertoire/Dateien/` (nicht im Repo), Eigenes liegt in `Repertoire/Eigen/` (erzeugt von `unity/werkzeuge/repertoire/`). Alles ansehen: `Basis.Repertoire.Schaukasten.Bilder`. Modelle mit Namensnennung: `Assets/Basis/Modelle/nachladen.json` (`repertoire.mjs modelle <commit>`). Test `tests/repertoire.mjs`.
- `assets/library/`: 53 CC0-Materialien und 2 Himmel, von mehreren Spielen benutzt (`Stoffe.cs`, `Materialien.cs`). Nicht löschen.
- Regler: `werte.json`, 6–12 Stück in 2–4 Gruppen, jeder muss spürbar wirken. Freies Material für Motocross: `Assets/Spiele/motocross/Material/liste.json`; Motorklang: `Assets/Basis/Ton/`.
- Tests ohne Unity: `tests/unity-dienst.mjs` (Ersatz-Editor `tests/fixtures/fake-unity.mjs`, `SPIELWERK_UNITY=<Pfad>` erzwingt einen Editor), `tests/e2e/unity-hub.mjs`. `server` und `unity-dienst` nie gleichzeitig laufen lassen.

## Regeln
- Oberfläche: nichts per CDN laden, `localStorage` immer in try/catch.
- Assets nur CC0/CC-BY/MIT, jede Quelle in `CREDITS.md`. Das Repo ist öffentlich: nie Dateien aus dem Unity Asset Store einchecken.
- Zwischenstände auf `wip/*`- oder `claude/*`-Zweig pushen, nach `main` erst bei Jonis „passt“ und wenn `npm run check` „ALLES GRÜN“ meldet.
