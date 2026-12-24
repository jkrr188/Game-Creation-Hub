# Browser-Spiele aus dem Hub entfernt

j, 24.12.2026: „gerne wenn die spiele alle auch in unity da sind dann auch die alten entfernen“. Und: „alles im hub auf unity, nicht alles auf meinem rechner“.

**Erledigt am 24.12.2026**, nachdem alle Spiele in Unity liefen (Häuserkampf, Straßenrausch, Nachtflut, Schrott-Derby, Sternensprung, Pass 17, Falllinie, Motocross). Entfernt wurde nur im Repo des Hubs, sonst nichts auf js Rechner.

## Wo die alten Spiele noch sind
- Letzter Commit mit allen Browser-Spielen, Engine, Doku und Tests: **`5f1dc3b`**.
- js eigener Motocross-Stand (Karriere mit sechs Events, K.o./Geisterjagd/Lawine, Strecken Rote Grube und Waldkessel, eigenes Motorrad mit Tacho): Zweig **`archiv/browser-spiele`** (`a143102`). Vorlage für die Unity-Fassung, Zweig nicht löschen.
- Etwas nachschlagen, ohne umzuschalten: `git show 5f1dc3b:src/kit/moto.js`, Dateien suchen mit `git ls-tree -r --name-only 5f1dc3b games src/kit`.
- Das alte Spiel laufen lassen, in einem eigenen Ordner: `git worktree add ../browser-spiele 5f1dc3b`, dort `npm install` und `npm start` (mit `SPIELWERK_PORT=5180`, falls der Hub läuft).
- Pfade wie `src/kit/foot/ki.js` in C#-Kommentaren meinen diesen Stand.

## Was weg ist
Spiele (`games/`), Browser-Engine (`src/kit/`), ihre Teile der Oberfläche (Aussehen, Asset-Suche, Versionen, Fotomodus, Pakete), Prüf-Bot, Messlatte, `docs/kit-api.md` und Rezepte, zugehörige Tests, die Pakete three.js, Rapier und nipplejs, die Exporter nach Unity und die Online-Vorschau-Datei `artifact.json`.

## Was absichtlich blieb
- `assets/library/`: Unity-Spiele nehmen Texturen daraus.
- `Assets/Daten/` ist jetzt selbst die Quelle für Straßen, Missionen, Gegner und Waffenwerte. Ebenso `Assets/Basis/Kampf/Modelle/waffen.*` (Arme und Waffennetze).
- `unity/werkzeuge/motorrad-quelle/`: Vorlage für `motorrad-zerlegen.py`. `unity/werkzeuge/kampftest/taktik.js`: Vergleichsrechnung für `Taktik.cs`.
- Die Bild-Werkzeuge `unity/werkzeuge/*/bilder.cjs` brauchen three.js nur zum Anschauen: `npm i --no-save three@0.187.0`.

## Nur auf js Laptop
- Regler-Werte, Rekorde und Spielstände der Browser-Spiele im App-Profil (`.spielwerk/app-profile`) und neun Versuchsstände in `.spielwerk/forge` bleiben liegen.
- js geänderte Motocross-Dateien ergeben beim ersten Holen „geändert/gelöscht“-Konflikte, `tools/stand-holen.sh` bricht dann richtig ab. Diesen einen Merge auf dem Laptop begleiten: Löschung übernehmen, der eigene Stand ist gesichert.
