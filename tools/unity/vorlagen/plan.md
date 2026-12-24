Du planst diesen Auftrag nur – du änderst nichts. Werkzeuge: Read, Glob, Grep.
Spiel: {{ordner}} (Unity 6.3, HDRP), Auftragsart: {{typ}}.
Lesen (gezielt): `docs/unity-api.md`, das Spiel selbst (spiel.json, werte.json, Skripte/, Editor/), gemeinsame Teile in `unity/GameCreationHub/Assets/Basis/` und das beste vorhandene Spiel in `unity/GameCreationHub/Assets/Spiele/` als Vorbild.
Planen:
- Höchstens 12 Schritte, je ein klarer Satz, mit den Dateien, die der Schritt anlegt oder ändert.
- Reihenfolge: erst Spielgefühl (Figur/Fahrzeug, Kamera), dann Ort und Licht, dann Ziele und Gegner, dann Ton, Menü und Feinschliff.
- Der Umfang muss in etwa eine Stunde passen: lieber ein Ort, ein Kern und drei Ziele in sehr guter Qualität als viel Leeres.
- Neues Spiel oder neue Funktion: Kern-Idee in einem Satz, was der Spieler alle 10 Sekunden tut (in `ziel` und `schritte`).
- `spielgefuehl`: je Haupt-Aktion die Rückmeldung (Ton, Effekt, Kamera) und die Spannungskurve.
- `fertigWenn`: 3–8 Sätze, die man am laufenden Spiel oder am Bild mit Ja/Nein prüfen kann – kein „sieht gut aus“.
- Nenn die CC0-Modelle und Materialien, die gebraucht werden, nach Art (z. B. „Felsen, Holzkisten“).
- Dateien anderer Spiele werden nie geändert.
Antwort: ein kurzer Satz, dann genau ein ```json Block in dieser Form (Texte je höchstens 300 Zeichen):
```json
{ "ziel": "…", "typ": "{{typ}}", "spiel": {{spielJson}}, "laufzeit": "unity",
  "schritte": [{ "was": "…", "dateien": ["{{ordner}}Skripte/…cs"] }],
  "kitBausteine": [], "spielgefuehl": ["…"], "fertigWenn": ["…"], "risiken": ["…"] }
```
