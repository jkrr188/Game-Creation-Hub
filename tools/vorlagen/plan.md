Du planst diesen Auftrag nur – du änderst nichts. Werkzeuge: Read, Glob, Grep.
Spiel: {{ordner}} (Laufzeit {{laufzeit}}), Auftragsart: {{typ}}.
Lesen (gezielt):
- Das Spiel selbst (`game.js` und seine Dateien), falls es schon existiert.
- `docs/kit-api.md`: die Abschnitte, die der Auftrag braucht (§12 für Kampagne/Menü/Musik/Spielstand).
- Rezept: {{rezept}}; bei Missionen/Level `docs/rezepte/kampagne.md`.
- Vorbild für Aufbau und Shell: `games/haeuserkampf/` (`game.js`, `kampagne.js`, `missionen/`).
Planen:
- Höchstens 12 Schritte, je ein klarer Satz, mit den Dateien, die der Schritt anlegt oder ändert.
- Nenne die Kit-Bausteine, die genutzt werden: `shell` (Menü, Pause, Abschluss), `speicher`, `musik`, `mission`, `fahrer`.
- Fertig heißt: startet fehlerfrei, Ziel erklärt, Menü/Pause/Abschluss, mind. 3 Level mit 2 Zielarten (bei neuen Spielen), Realistisch + Retro sehen gut aus.
- Neues Spiel oder neue Funktion: Kern-Idee in einem Satz, was der Spieler alle 10 Sekunden tut, 3 Unterschiede zum Basis-Spiel (in `ziel` und `schritte`).
- `spielgefuehl`: je Haupt-Aktion die Rückmeldung (Ton, Effekt, Kamera), mind. 2 Verhalten von Gegnern/Hindernissen, Spannungskurve je Level.
- `fertigWenn`: 3–8 Sätze, die man am laufenden Spiel oder am Bild mit Ja/Nein prüfen kann – kein „sieht gut aus“.
- Dateien anderer Spiele werden nie geändert.
- Eigene Dateien eines Spiels werden als `'../<slug>/datei.js'` importiert; Studio-Projekte brauchen keinen Eintrag in `src/hub/main.js`.
- Risiken: was schiefgehen kann (z. B. unerreichbare Ziele, fehlende Bibliotheks-IDs).
Antwort: ein kurzer Satz, dann genau ein ```json Block in dieser Form (Texte je höchstens 300 Zeichen):
```json
{ "ziel": "…", "typ": "{{typ}}", "spiel": {{spielJson}}, "laufzeit": "foot|huepf|trail|rally|moto|car|null",
  "schritte": [{ "was": "…", "dateien": ["games/…/game.js"] }],
  "kitBausteine": ["shell", "musik", "speicher", "mission", "fahrer"],
  "spielgefuehl": ["…"], "fertigWenn": ["…"], "risiken": ["…"] }
```
