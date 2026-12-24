# Browser-Spiele aus dem Hub entfernen (Vorbereitung)

j, 24.12.2026: „gerne wenn die spiele alle auch in unity da sind dann auch die alten entfernen“. Und: „alles im hub auf unity, nicht alles auf meinem rechner“.

**Noch nichts löschen.** Start erst, wenn alle Spiele in Unity da und in `claude/spielwerk-design` sind. Entfernt wird nur im Repo des Hubs, sonst nichts auf js Rechner.

## Vorher
1. Je Spiel: Unity-Ersatz ist da, gebaut und von j gespielt.
2. Spiele, die j im Hub selbst angelegt oder geändert hat (liegen nur auf dem Laptop): Liste unten. Vorher sichern (js Entscheidung, ob auf GitHub oder nur lokal; das Repo ist öffentlich), dazu ein Zweig `archiv/browser-spiele` vom letzten gemeinsamen Stand.
3. Tauschen, bevor etwas gelöscht wird (Unity braucht es noch):
   - `tools/unity/export-haeuserkampf.mjs` + `haeuserkampf-kern.mjs` lesen `games/haeuserkampf/` und `src/kit/{bau,foot}`. Die erzeugten Daten liegen in `Assets/Daten/haeuserkampf/`. Entweder Daten ab dann als Quelle behandeln und Export samt `tests/unity.mjs`-Teil löschen, oder den Export behalten.
   - `unity/werkzeuge/motorrad-zerlegen.py` liest `games/dreckflug-mx/assets/2-stroke-dirt-bike/model.glb`: Datei nach `unity/werkzeuge/` umziehen (mit Zeile in `CREDITS.md`).

## Kann weg
| Was | Wofür |
|---|---|
| `games/` (66 MB, fast alles `dreckflug-mx/assets`) | Browser-Spiele und Vorlage |
| `src/kit/` | Browser-Engine |
| `src/hub/`: `assets`, `benchmark`, `blueprints`, `forge`, `game-looks`, `gfx`, `gpu` (nur Spiel-Teil), `keys`, `library`, `modules`, `mx-ride`, `packs`, `packs-sw`, `photo`, `playcheck`, `scene-export`, `workbench`, `world-picker`, `worlds`, `covers/` | nur für Browser-Spiele (`world-picker` benutzt schon jetzt nichts mehr) |
| `tools/`: `forge`, `game-packs`, `inventory`, `probespiel*`, `pruef-*`, `static-lod.*`, `studio`, `spielpruefung`, `messlatte*` | Bau, Prüfung und Messung der Browser-Spiele |
| `tools/vorlagen/` | Chat-Texte für Browser-Spiele (Unity: `tools/unity/vorlagen/`) |
| `docs/kit-api.md`, `docs/rezepte/` | Doku der Browser-Engine |
| Tests: `alpine`, `bot-kern`, `forge`, `kit-kern`, `messlatte`, `musik`, `mx-*`, `packs`, `probespiel-alle`, `rally`, `spielpruefung`, `studio`, `taktik`, `trail`, `viertel`, `worlds`, `e2e/{bau,foot,haeuserkampf,huepf,moto,mx-*,yard}` | gehören dazu |
| Pakete `three` und Physik in `package.json` | nur Browser-Spiele (`three` steckt noch im Export oben) |

## Bleibt
- `assets/library/` (41 MB): Unity-Spiele nehmen ihre Texturen daraus (`Stoffe.cs`, `Materialien.cs`, `tools/unity/projekt.mjs`, `hub.mjs material`).
- `unity/`, `tools/unity/`, `docs/unity-api.md`.
- Dienst und Chat: `hub-server`, `auftrag`, `pipeline`, `checkliste`, `vorlagen.mjs`, `rueckfragen`, `quality`, `asset-search`, `claude-activity`, `claude-env`, `build`, `check`, Start-Skripte, `app/`.
- Oberfläche: `unity`, `home`, `studio`, `chat`, `fertig`, `tune`, `bereiche`, `rueckfragen`, `storage`, `recover`, `quality`, `index.html`, `hub.css`.

## Muss umgebaut werden
- `src/hub/main.js` (1034 Zeilen) startet Browser-Spiele und die Oberfläche gemeinsam, importiert viel aus `src/kit`. Neu und klein schreiben: Spiele nur aus `/api/unity`, Bühne aus `unity.js`. Ohne Unity-Spiel braucht der Hub eine leere Startseite.
- `tune.js`, `fertig.js`, `chat.js`, `storage.js`, `bereiche.js`: Teile für Browser-Spiele herausnehmen (Reiter Aussehen, Tasten-Belegung, Fotomodus, Versionen/Forge).
- `hub-server.mjs`, `pipeline.mjs`, `checkliste.mjs`, `auftrag.mjs`, `vorlagen.mjs`: Browser-Zweige und Schreibrechte auf `games/`, `src/` streichen, `/api/studio` und `/api/forge` entfernen.
- `tests/e2e/hub.mjs` und `tests/server.mjs` testen über Browser-Spiele: auf Unity-Attrappe umstellen, nicht nur löschen.
- `CLAUDE.md`, `README.md`, `LOKAL-STARTEN.md`, `CREDITS.md` (nur Zeilen gelöschter Assets), `artifact.json` (Vorschau im Netz zeigt Browser-Spiele und fällt weg).

## Nur auf js Laptop
Durchsicht am 24.12.2026, nur gelesen:
- **Motocross (`games/dreckflug-mx`)**: 36 geänderte Dateien aus js Chat-Aufträgen, nicht auf GitHub. Karriere mit sechs Events, K.o./Geisterjagd/Lawine, Strecken Rote Grube und Waldkessel, eigenes Motorrad mit Tacho, neuer Fahrer, Alpen-Kulisse. Ideen für die Unity-Fassung.
- **Kritzel-Klopper**: Strichmännchen-Prügelei in Ego-Sicht auf einem Schulheft, nur im lokalen Zweig `wip/sicherung-2`, braucht `src/kit/foot/{strich,heft}.js` aus demselben Zweig.
- Regler-Werte, Rekorde und Spielstände der Browser-Spiele im App-Profil (`.spielwerk/app-profile`), neun Versuchsstände in `.spielwerk/forge`. Beides bleibt liegen.
- Achtung beim Entfernen: js geänderte Motocross-Dateien ergeben beim Holen „geändert/gelöscht“-Konflikte, `tools/stand-holen.sh` bricht dann (richtig) ab. Diesen einen Merge auf dem Laptop begleiten.
