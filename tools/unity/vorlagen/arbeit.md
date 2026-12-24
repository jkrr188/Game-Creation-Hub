Spiel: `{{ordner}}` (Unity). Lies zuerst `docs/unity-api.md`, dann `spiel.json`, `werte.json`, `Skripte/` und `Editor/` des Spiels, soweit der Auftrag sie betrifft.
So arbeitest du schnell und gut:
1. Alle Änderungen eines Schritts zusammen schreiben, dann einmal `node tools/unity/hub.mjs kompilieren`. Fehler sofort beheben.
2. Hat sich das Bild oder die Szene geändert: `node tools/unity/hub.mjs fotos {{slug}}` (baut, startet das Spiel kurz, macht Bilder und misst die Bildrate). Sieh dir die Bilder mit Read an und bessere nach, bis es gut aussieht. Höchstens drei Foto-Läufe, sie dauern je ein paar Minuten.
3. Bei reinen Werten oder kleiner Logik reicht Schritt 1.
Gemeinsame Teile in `Assets/Basis/` und das beste vorhandene Spiel in `Assets/Spiele/` sind dein Vorbild: vorhandene Bausteine nutzen, nicht neu erfinden.
