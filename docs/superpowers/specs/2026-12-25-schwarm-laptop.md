# Laptop-Runde nach dem großen Schwarm (25.12.2026)

Stand: Zweig `claude/project-thread-muj0zo`. Alles übersetzt gegen die echten Quellen von Unity 6000.3.31f1, HDRP 17.3 und InputSystem 1.20.2 (Editor und Spieler, 0 Fehler), alle Rechentests sind grün. **Nichts davon lief schon in Unity.**

## Regeln
- Nur ein Unity-Lauf zur Zeit: jeder Aufruf mit `flock /tmp/gch-unity.lock`. Vor jedem Bau und Test nachsehen, ob ein Spiel von j läuft, dann warten und es nie beenden.
- Mindestens 15 GB frei lassen. js Hauptordner nicht anfassen. Kein sudo.
- Je Spiel höchstens etwa 25 Minuten, danach Meldung mit Bildern und Zahlen. Kleine Fehler gleich beheben, committen und auf `claude/unity-drei-spiele` pushen.
- Ziel je Spiel: mindestens 60 Bilder/s in Full HD, unter 6,5 GB Grafikspeicher.

## 0. Vorbereiten
1. `claude/project-thread-muj0zo` in `claude/unity-drei-spiele` mergen.
2. `node tools/unity/repertoire.mjs laden --spiel motocross` (etwa 300 MB).
3. Einmal nur übersetzen. Compilerfehler zuerst beheben, sie sperren alle Spiele.

## 1. Motocross (wichtigstes Spiel)
1. Zuerst nur die Heide bauen (`-strecke heide`). Bild mit `docs/bilder/unity/` vergleichen: **Licht und Aussehen der Waldheide dürfen sich nicht ändern.**
2. Dann Rote Grube und Waldkessel, danach das Programm mit allen drei Szenen. Der erste Bau backt das Publikum und die Himmel und dauert länger.
3. Bilder: `-menue`, je Strecke `-fotos`, ein Rennen mit fünf Gegnern, Sturmfront, K.O., Geisterjagd, Ergebnis.
4. Ansehen: Schärfe und Farbe der Felswände, Dunst und Lichtbahnen im Wald, Lesbarkeit der Sprünge, Gegner und Fahrer, Zuschauer, Lenker im Ego-Bild.
5. `-probe`, `-messen` je Strecke, Szenenwechsel über „Nächstes Event“, Pause beim Fensterwechsel (Alt+Tab).
6. Sparen, falls nötig: Schattenweite und Umschaltweiten der Fichten im Waldkessel, Zahl der Zuschauer.

## 2. MTB und Rallye
Schärferer Waldboden, hellere Kurven, beide Hände beim Whip, Taste T (Retro) mit Boden und Zuschauern, Rallye-Ansagen nach einer Pause, `-probe` und `-messen`.

## 3. Derby und Sternensprung
Tribünen mit etwa 900 Leuten (Bildrate dicht davor), Motoren der Gegner, Pause beim Fensterwechsel.

## 4. Häuserkampf, Straßenrausch, Nachtflut
Neuer Schussklang mit Begrenzer, Kartenrand (Übersteigen führt nicht mehr hinaus), Granate und leere Waffe nach dem Zurücksetzen, Nachtflut bei voller Insel, je ein `-probe`-Lauf.

## Nur ein Mensch kann es beurteilen
Klang (Hörproben liegen in der Bibliothek des Projekts), Fahrgefühl gegen die Gegner, Schwierigkeit der drei Stufen.
