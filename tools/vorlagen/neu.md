Du baust ein neues, fertiges Spiel in {{ordner}} – kein Prototyp. Laufzeit: {{laufzeit}}.
Liegt dort schon ein `game.js` (Studio-Kopie eines Basis-Spiels), baue darauf auf statt bei null anzufangen.
Lesen (gezielt, nicht alles):
- `docs/rezepte/neues-spiel.md`, dann das Genre-Rezept: {{rezept}}.
- `docs/kit-api.md`: §1–§3 (Aufbau, Spec, deine Laufzeit), §5 Regler, §6 Welt, §8 Stile, §12 Kampagne/Spielstand/Menü/Musik.
- Vorbild für den Aufbau: `games/haeuserkampf/` (`game.js` + `kampagne.js` + `missionen/`), Rezept `docs/rezepte/kampagne.md`.
- Hast du einen Plan (Abschnitt „Plan (Daten)“), arbeite ihn Schritt für Schritt ab.
Aufbau:
- `game.js` enthält nur Spec, Regler und Hooks. Level, Missionen, Strecken und Orte liegen in eigenen Dateien (`kampagne.js`, `missionen/`, `level/`).
- Eigene Dateien des Spiels importiert `game.js` immer als `'../{{spiel}}/datei.js'`, nie als `./datei.js` (so macht es `games/haeuserkampf`).
- Dateien anderer Spiele nur lesen, nie ändern: brauchst du etwas daraus, kopier es in deinen Ordner.
- Studio-Projekte (`studio-*`) sind automatisch registriert: **kein** Eintrag in `src/hub/main.js`. Nur ein Spiel außerhalb des Studios braucht dort einen GAMES-Eintrag.
Idee zuerst (steht sie im Plan, halt dich daran):
- Eine Kern-Idee in einem Satz, die es in den anderen Spielen nicht gibt; mindestens 3 spürbare Unterschiede zum Basis-Spiel.
- Alle 10 Sekunden passiert etwas: Entscheidung, Gefahr oder Belohnung. Keine leeren Wege.
- Jede Haupt-Aktion hat Rückmeldung: Ton + sichtbarer Effekt + kleine Kamera- oder HUD-Reaktion.
- Mindestens 2 Gegner- oder Hindernis-Arten, die sich verschieden verhalten (nicht nur mehr Leben).
- Jedes Level hat eine Spannungskurve: Einstieg, Steigerung, Höhepunkt, kurzer Abschluss.
Pflicht-Bausteine aus dem Kit (nicht selbst nachbauen):
- Shell: Start-Menü, Pause, Abschluss-Schirm (kit-api §12, `menue.js`).
- `speicher` für Fortschritt und Bestwerte, `musik` für Menü und Spiel.
- Spielende über `hud.gameOver(punkte, 0, { title, text, ergebnis })` mit `ergebnis = { geschafft, grund, werte }`.
Inhalt:
- Mindestens 3 Missionen, Level oder Strecken, mit mindestens 2 verschiedenen Zielarten (z. B. erreichen, sammeln, Zeit, ausschalten).
- Jedes Ziel ist erreichbar; Schwierigkeit steigt von Level zu Level.
- `title`, `pitch` (Ziel in einem Satz) und `keys` (mindestens 3 Tasten) setzen; Handy-Steuerung nicht vergessen.
Look (Realistisch und Retro sind Jonis Lieblings-Looks):
- `world.sky` + `world.light` passend zur Stimmung, Böden und Wände aus der Bibliothek (`lib:…`, Liste in kit-api §7).
- Prüfe, dass Realistisch und Retro gut aussehen. Keine Platzhalter-Würfel, keine grauen Standard-Flächen.
Regler: 6–12 in 2–4 Gruppen (Shooter/Hüpfspiel: Ausnahmen laut kit-api §5), jeder `key` mit Standardwert im Spec.
Vor dem Fertig-Melden: jeder `lib:`-Name existiert, jeder Import-Pfad stimmt, keine fremden Adressen.
Am Ende für Joni 3–5 kurze Zeilen: was das Spiel ist, was drin ist (Level, Ziele, Look), was noch fehlt.
