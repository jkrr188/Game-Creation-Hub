# Rezept: neues Spiel anlegen

1. Genre wählen → passendes Rezept lesen (`motocross.md`, `arena-derby.md`, `drift-platz.md`, `rennstrecke.md`, `ego-shooter.md`, `huepfspiel.md`).
2. Ordner `games/<slug>/` anlegen (slug: klein, a-z, 0-9, „-“, z. B. `nacht-drift`).
3. `games/<slug>/game.js` schreiben: Grundgerüst aus dem Rezept oder `games/_vorlage/game.js` (Auto) kopieren.
   Motorrad: `games/dreckflug-mx/game.js` als Vorlage, `runtime: 'moto'`. Ego-Shooter: `games/haeuserkampf/game.js`, `...footSetup()` (`runtime: 'foot'`).
   3D-Hüpfspiel: `games/sternensprung/game.js`, `...huepfSetup()` (`runtime: 'huepf'`) + `level.teile`.
4. In `src/hub/main.js` eintragen:
   ```js
   import nachtDrift from '../../games/nacht-drift/game.js'
   const GAMES = { 'dreckflug-mx': moto, 'schrott-derby': derby, 'haeuserkampf': haeuserkampf, 'nacht-drift': nachtDrift }
   ```
   **Schlüssel in `GAMES` = Ordnername (slug)**, sonst finden Modelle, Böden, Himmel und Regler ihre Dateien nicht.
5. Pflicht im Spec: `title`, `pitch`, `style`, `camera: [...]`, `tune: [...]` (6–12 Regler, 2–4 Gruppen; Shooter: `footSetup` gibt 12, eigene Gruppe „Welt“ dazu, bis ~19; Hüpfspiel: `huepfSetup` gibt 13 in 4 Gruppen; jeder `key` steht mit Standardwert im Spec).
6. Schön machen: Realistisch-Look mit `world.sky` + `world.light` + `lib:`-Boden (siehe `docs/kit-api.md` §6, Abschnitt Bibliothek).
7. `assetIdeas` für die Asset-Suche setzen, `keys` für die Tastenhilfe.
8. Joni sagen: oben im Hub im Spiel-Menü das neue Spiel wählen.

Prüfen (vor dem Fertig-Melden): jeder `lib:`-Name existiert in der Liste in `docs/kit-api.md`; jeder `tune`-`key` zeigt auf einen Wert im Spec; keine fremden Adressen.
