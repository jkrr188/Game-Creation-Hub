# Motorräder in Motocross: wer baut was
Fünf Bikes aus gemeinsamen Baugruppen. Unity-Achsen, Meter (x rechts, y oben, z vorn, Boden = 0). Skripte starten: `node tools/unity/hub.mjs modell motocross <skript.py> …`
- `teile.py`: alle Baugruppen (Cockpit, Räder, Gabel, Auspuff, Plastik, Tuning-Teile), je Funktion ein Teil. `form.py`: Bausteine dafür. Rahmen, Motor und Verkleidung kommen aus `vorlagen/*.npz`.
- Vorschau: `schau.py <bike> <blick,blick>`. Bikes: ids in `Laufzeit/Bikes.cs`. Blicke: ego cockpit griff vorn hinten seite links nah_motor … (Liste `BLICK`). `dreck=0.6` zeigt Schlamm, `RUECK` falsch gedrehte Flächen.
- Stoffe (Farbe, Glätte, Metall, Normalbild): `Bike/stoffe.json`, gilt in Unity und in der Vorschau. Farben je Bike: `Laufzeit/Bikes.cs`.
- Zum Schluss einer für alle: `bauen.py` schreibt `Bike/bike.glb`. Danach erst Unity (`fotos motocross <strecke>`).
- `federn.py` prüft, ob beim vollen Einfedern etwas durchdringt: nach Änderungen an Rädern, Schutzblech oder Auspuff.
- `dekor.py` (Aufkleberbilder) und `backen.py`/`vorlagen.py` laufen nicht im Hub, sie brauchen Browser oder Originalmodelle.
Feste Punkte nicht verschieben, Code und Fahrer rechnen damit: Lenkkopf `STEUER`, Achsen `VORN`/`HINTEN`, `SCHWINGE`, Griffe, Rasten, Sitz. Der Lenker muss im Ego-Bild zu sehen sein. Dreiecke je Bike nicht über den jetzigen Stand, `bauen.py` zählt sie.
Aufteilung für Helfer: `teile.py` ist eine Datei. Einer ändert sie, die anderen übernehmen `Bike/stoffe.json`, Unity-Stoffe (`Editor/MotocrossBike.cs`), Schlamm (`Editor/MotocrossSchlamm.cs`) und Licht. Oder neue Teile kommen in eigene Dateien, die `teile.py` einliest.
