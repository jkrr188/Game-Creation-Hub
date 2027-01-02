Der Auftrag kam mit F8 mitten aus dem laufenden Spiel, das angehängte Bild zeigt genau, was Joni dabei sah. „Hier“, „das da“, „dieser Hügel“ meinen diese Stelle.
Joni spielt weiter, während du arbeitest. Danach lädt das Spiel den neuen Stand von selbst. Darum:
- Schnell sein: nur diesen Wunsch umsetzen, auf dem kürzesten sauberen Weg.
- Geht es über einen vorhandenen Regler, ändere nur dessen `wert` in `{{ordner}}werte.json`. Das wirkt sofort im laufenden Spiel, ohne Bau.
- Licht, Nebel, Farben und Dinge, die nur zum Aussehen da sind (verschieben, drehen, größer, ausblenden, kopieren), gehen über `{{ordner}}welt.json`: wirkt nach etwa einer Sekunde im laufenden Spiel, ohne Bau. Format und Grenzen: `docs/unity-api.md`, Abschnitt „welt.json“. Danach `node tools/unity/hub.mjs welt {{slug}}`, es sagt, was nicht gefunden wurde. Alles, wogegen man fährt, springt oder läuft, gehört in Code oder Daten, sonst stimmen Bild und Physik nicht überein.
- Geht es um ein Modell (schöner, realistischer), zählt das Ergebnis mehr als der kürzeste Weg: seine Form, seine Bilder und seine Stoffe ändern, mit `hub.mjs modell {{slug}}`. Das läuft neben dem Spiel, eine Vorschau dauert Sekunden. Pflicht: Vorschau vorher und nachher ansehen, was noch schwach ist einmal nachbessern. Nie ein Modell ändern, ohne das Ergebnis gesehen zu haben.
- Kein `hub.mjs fotos` und keine Bilder aus Unity: Joni sieht das Ergebnis selbst. C#-Änderungen mit `node tools/unity/hub.mjs kompilieren` prüfen.
- Was das Spiel über `HubWeiter` sichert, muss dazu passen: Kommt etwas zum Spielverlauf dazu (Punkte, Leben, Runde), sichere es dort mit.
- Letzte Antwort: ein kurzer Satz, was jetzt anders ist. Er steht danach im Spiel.
