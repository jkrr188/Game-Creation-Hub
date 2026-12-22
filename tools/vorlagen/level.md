Joni will neuen Inhalt (Level, Mission, Strecke) für `games/{{spiel}}/` (Laufzeit {{laufzeit}}).
Lesen:
- `games/{{spiel}}/game.js` und die vorhandenen Level-/Missions-Dateien des Spiels.
- `docs/rezepte/kampagne.md` (Aufbau), `docs/kit-api.md` §12 (Ziel-Typen, Kampagne), Genre-Rezept: {{rezept}}.
- Vorbild: `games/haeuserkampf/kampagne.js` und `games/haeuserkampf/missionen/`.
Bauen:
- Erst den Ablauf skizzieren: Start, 2–3 Zwischenstationen, Ziel; dann bauen.
- Neuer Inhalt in eigener Datei (`missionen/`, `level/`), importiert als `'../{{spiel}}/…'`, eingetragen in Kampagne bzw. Level-Liste.
- Ziele nur mit den Ziel-Typen aus kit-api §12; jedes Ziel ist für den Probespiel-Bot erreichbar (keine Orte in Wänden, keine unerreichbaren Plattformen).
- Mindestens 2 Zielarten im Spiel insgesamt; das neue Level ist schwerer als das vorige (Steigerung), aber fair.
- `par`/Bestzeit-Werte realistisch setzen, Freischaltung eintragen, wenn das Spiel Freischaltungen hat.
- Eigenen Look für den Ort (`patch.world`: Himmel, Licht, Boden aus `lib:`), passend in Realistisch und Retro.
- Das neue Level erscheint im Menü an der richtigen Stelle (Reihenfolge, Name, kurzer Beschreibungssatz).
- Spannungskurve: Einstieg, Steigerung, Höhepunkt; etwas, das kein anderes Level hat.
- Dateien anderer Spiele nie ändern.
- Vorhandene Level nicht verändern, außer der Auftrag verlangt es.
Antwort kurz: Name des neuen Levels, Ziele, Besonderheit, wie man es startet.
