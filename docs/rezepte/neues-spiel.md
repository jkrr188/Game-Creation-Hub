# Rezept: neues Spiel anlegen

Im Studio angelegt (`games/studio-…`)? Dann gibt es Ordner und Kopie des Basis-Spiels schon: weiter bei Schritt 3, **ohne** Eintrag in `src/hub/main.js`.

1. Genre wählen → passendes Rezept lesen (`motocross.md`, `arena-derby.md`, `drift-platz.md`, `rennstrecke.md`, `ego-shooter.md`, `huepfspiel.md`).
2. Ordner `games/<slug>/` anlegen (slug: klein, a-z, 0-9, „-“, z. B. `nacht-drift`).
3. `games/<slug>/game.js` schreiben: Grundgerüst aus dem Rezept oder `games/_vorlage/game.js` (Auto) kopieren.
   Motorrad: `games/dreckflug-mx/game.js` als Vorlage, `runtime: 'moto'`. Ego-Shooter: `games/haeuserkampf/game.js`, `...footSetup()` (`runtime: 'foot'`).
   3D-Hüpfspiel: `games/sternensprung/game.js`, `...huepfSetup()` (`runtime: 'huepf'`) + `level.teile`.
   `game.js` enthält nur Spec, Regler und Hooks. Missionen, Level und Orte kommen in eigene Dateien (`kampagne.js`, `missionen/`, `level/`), importiert als `'../<slug>/datei.js'`, nie als `./datei.js`.
4. Nur außerhalb des Studios: in `src/hub/main.js` eintragen:
   ```js
   import nachtDrift from '../../games/nacht-drift/game.js'
   const GAMES = { 'dreckflug-mx': moto, 'schrott-derby': derby, 'haeuserkampf': haeuserkampf, 'nacht-drift': nachtDrift }
   ```
   **Schlüssel in `GAMES` = Ordnername (slug)**, sonst finden Modelle, Böden, Himmel und Regler ihre Dateien nicht.
5. Pflicht im Spec: `title`, `pitch`, `style`, `camera: [...]`, `tune: [...]` (6–12 Regler, 2–4 Gruppen; Shooter: `footSetup` gibt 12, eigene Gruppe „Welt“ dazu, bis ~19; Hüpfspiel: `huepfSetup` gibt 13 in 4 Gruppen; jeder `key` steht mit Standardwert im Spec).
6. Schön machen: Realistisch-Look mit `world.sky` + `world.light` + `lib:`-Boden (siehe `docs/kit-api.md` §6, Abschnitt Bibliothek).
7. `assetIdeas` für die Asset-Suche setzen, `keys` für die Tastenhilfe.
8. Rahmen aus dem Kit nutzen, nicht nachbauen (`docs/kit-api.md` §12, Rezept `kampagne.md`):
   - **Shell**: Startschirm, Pause, Einstellungen und Abschluss kommen von selbst (`spec.shell` nicht auf `false` setzen).
   - **Kampagne**: `kampagne: defineKampagne({ … })` mit mindestens 3 Missionen, Leveln oder Strecken und 2 Ziel-Arten.
   - **Musik**: läuft passend zur Laufzeit; anderes Stück mit `musik: 'einsatz' | 'rennen' | 'huepf'`.
   - **Speicher**: Fortschritt schreibt die Kampagne; eigene Bestwerte über `rekordeFuer(hud, slug)`, nie direkt in `localStorage`.
   - **Fahrer**: der Prüf-Bot spielt `foot`, `trail`, `rally`, `moto` und `huepf`. Ziele so bauen, dass er sie erreicht (Ort mit `ort` + `r`, Plattformen in Listen-Reihenfolge).
   - **Ende**: `hud.gameOver(punkte, 0, { title, text, ergebnis })`, `ergebnis = { geschafft, grund, werte }`.
9. Joni sagen: unter **Spielen → Spiel** in der Bibliothek das neue Spiel wählen.

## Fertig heißt …
- Startet und läuft ohne Fehler, das Bild ist klar, die Steuerung reagiert auf Tastatur und Handy.
- `pitch` nennt das Ziel in einem Satz, `keys` erklärt die Tasten.
- Jede Mission ist zu schaffen und endet auf dem Ergebnis-Schirm.
- Die Missionen unterscheiden sich in Ort, Ziel oder Ablauf und werden schwerer.
- Realistisch hat Himmel, Licht und Bibliotheks-Böden; Retro bleibt gut lesbar. Keine Platzhalter-Würfel.
- Jeder Treffer, Sprung oder Fund hat Ton und sichtbare Wirkung.

Prüfen (vor dem Fertig-Melden): jeder Import-Pfad stimmt; jeder `lib:`-Name existiert in der Liste in `docs/kit-api.md`; jeder `tune`-`key` zeigt auf einen Wert im Spec; keine fremden Adressen.
