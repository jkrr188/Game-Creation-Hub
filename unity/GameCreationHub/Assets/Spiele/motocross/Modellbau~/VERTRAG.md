# Motorräder und Fahrer in Motocross: wer baut was
Erst die Motorräder, der Fahrer steht unten.

## Motorräder
Fünf Bikes aus gemeinsamen Baugruppen. Unity-Achsen, Meter (x rechts, y oben, z vorn, Boden = 0). Skripte starten: `node tools/unity/hub.mjs modell motocross <skript.py> …`
- `teile.py`: alle Baugruppen (Cockpit, Räder, Gabel, Auspuff, Plastik, Tuning-Teile), je Funktion ein Teil. `form.py`: Bausteine dafür. Rahmen, Motor und Verkleidung kommen aus `vorlagen/*.npz`.
- Vorschau: `schau.py <bike> <blick,blick>`. Bikes: ids in `Laufzeit/Bikes.cs`. Blicke: ego cockpit griff vorn hinten seite links nah_motor … (Liste `BLICK`). `dreck=0.6` zeigt Schlamm, `RUECK` falsch gedrehte Flächen.
- Stoffe (Farbe, Glätte, Metall, Normalbild): `Bike/stoffe.json`, gilt in Unity und in der Vorschau. Farben je Bike: `Laufzeit/Bikes.cs`.
- Zum Schluss einer für alle: `bauen.py` schreibt `Bike/bike.glb`. Danach erst Unity (`fotos motocross <strecke>`).
- `federn.py` prüft, ob beim vollen Einfedern etwas durchdringt: nach Änderungen an Rädern, Schutzblech oder Auspuff.
- `dekor.py` (Aufkleberbilder) und `backen.py`/`vorlagen.py` laufen nicht im Hub, sie brauchen Browser oder Originalmodelle.
Feste Punkte nicht verschieben, Code und Fahrer rechnen damit: Lenkkopf `STEUER`, Achsen `VORN`/`HINTEN`, `SCHWINGE`, Griffe, Rasten, Sitz. Der Lenker muss im Ego-Bild zu sehen sein. Dreiecke je Bike nicht über den jetzigen Stand, `bauen.py` zählt sie.
Aufteilung für Helfer: `teile.py` ist eine Datei. Einer ändert sie, die anderen übernehmen `Bike/stoffe.json`, Unity-Stoffe (`Editor/MotocrossBike.cs`), Schlamm (`Editor/MotocrossSchlamm.cs`) und Licht. Oder neue Teile kommen in eigene Dateien, die `teile.py` einliest.

## Fahrer
**VORGABE von Joni: Die Arme der Ego-Sicht hat er selbst eingestellt. Sie bleiben, wie sie sind.** Nicht anfassen: `CCBY/fahrer_arme.glb`, `Texturen/fahrer_arme_*`, `fahrer/ego_*.py` und alles zur Ego-Sicht in `Laufzeit/Fahrer.cs` (`EGO_BLICK`, `UNTERARM_EGO`, `AERMEL_*`, `HEBEL_*`, `KUPPE*`). `fahrer.py` lässt sie von selbst aus. Ändern nur, wenn Joni genau das verlangt. Nach jedem Umbau `--blick ego` ansehen: Hose und Stiefel sieht man dort auch, sie müssen zu den Armen passen.

Ansehen (Sekunden, zeigt die Dateien aus dem Spiel): `fahrer_schau.py --lage ruhe,sitzt --blick vorn,hinten,seite,nah,helm,hand,stiefel,ego --outfit werk`. Höchstens 6 Bilder je Aufruf, sonst dauert es ohne Grafikkarte über 2 Minuten.
Bauen: `fahrer.py` rechnet nur, was sich geändert hat (alles neu: rund 10 Minuten auf einem freien Rechner; ein Aufruf endet spätestens nach 15 Minuten, fertige Stufen bleiben, also einfach noch einmal aufrufen; die Stufe „bilder“ allein braucht 3 bis 8 Minuten). Ergebnis ansehen mit `fahrer_schau.py --neu`, dann `fahrer.py einbauen`. Netz und Bilder passen nur zusammen, deshalb baut „einbauen“ immer beides ein. Danach erst Unity (`fotos motocross <strecke>`).

| Ändern | Datei in `fahrer/` | Stufe |
|---|---|---|
| Körperbau (Muskeln, Größe) | `mensch.py` (`ZIELE`), `pose.py` (`hoehe`) | trikot, hose und alles danach |
| Schnitt und Falten von Trikot und Hose | `kleid.py` | trikot, hose |
| Stiefel, Nackenstütze, Dreiecke je Teil | `stiefel.py`, `teile.py` | teile |
| Muster, Nähte, Schrift, Schmutz, Gegnerfarben | `farbe.py` | bilder |
| Brille, Gesicht · weite Ärmel, Glättung · Hände am Griff | `brille.py` · `export.py` · `griff.py` | netz |
| Panzer, Nackenschutz, Rucksack | `zusatz.py` | zusatz |
| Gewebe, Kratzer, Schlammflecken | `kacheln.py` | kacheln |
| Farben der Outfits | `Laufzeit/Outfits.cs` (kein Neubau) | – |

- **Achsen**: Unity (x rechts, y oben, z vorn), Meter, im Raum des Motorrads. In der Datei ist x gespiegelt. Gebunden ist das Netz in der Haltung aus `fahrer/bauhaltung.json`.
- **Feste Maße** aus `Laufzeit/Fahrer.cs`: Arm .282 + .268, Bein .435 + .430, Knöchel .098 über der Sohle, Griff (±.325, 1.165, .225), Raste (±.185, .45, −.10), Helmmitte (0, .166, .030) über dem Kopfgelenk, Helm 27,5 cm breit.
- **Knochen** in `fahrer.glb`: Becken, Torso, Brust, Kopf; je „ links“ und „ rechts“: Oberarm, Unterarm, Stulpe, Hand, Finger, Oberschenkel, Unterschenkel, Fuß. Namen nicht ändern, `Editor/MotocrossFahrer.cs` sucht danach.
- **Netze**: Rumpf, Arme, Beine (Material `fahrer`), Brille (`brillenrahmen`, `brille`, `ocker`, `gesicht`). `fahrer_zusatz.glb`: Panzer, Nackenschutz, Rucksack (`panzer`, `gurt`, `rucksack`), im Raum von Brust.
- **Dreiecke höchstens**: Rumpf 10 500, Arme 12 500, Beine 19 500, Brille 3 500; Panzer 7 500, Nackenschutz 3 000, Rucksack 5 700. Fünf Gegner tragen dasselbe Netz.
- **Bilder** (`Texturen/`): `fahrer.jpg` (Werksfarben), `fahrer_normal.jpg`, `fahrer_maske.png` (Metall, Schatten, Gewebe, Glätte), `fahrer_schlamm.jpg`, `fahrer_rennen|retro|karo.png` (Anteile Haupt, Akzent, hell; A = Schatten und Staub), `fahrer_teile.png` (0 Trikot, 1 Hose, 2 Handschuh, 3 Stiefel), `gegner/<nr>_fahrer.jpg`.
- `fahrer/bauhaltung.json`: die Haltung, in der Tuch und Netz entstehen (aus `fahrer.glb` gelesen). Nicht ändern, sonst fallen alle Falten neu. Die Grundhaltung im Spiel (`Fahrer.cs`) ist seit dem 1.1. tiefer und weiter hinten, das Netz biegt sich dorthin.
- `fahrer/posen.json`: Lagen für die Vorschau, gerechnet aus `Fahrer.cs`. Ändert sich dort die Haltung, neu schreiben (`dotnet run -c Release --project unity/werkzeuge/fahrertest -- posen <datei>`), das geht nicht im Hub-Chat. Gebaut wird dafür nichts neu.
- Das Tuch fällt bei jedem Neubau etwas anders (Mittel 1 bis 4 mm, einzelne Falten bis 2 cm). Nur einbauen, wenn sich wirklich etwas ändern soll.
- Nur von Hand, nicht im Hub: `ego_*.py` (braucht das Handschuh-Modell aus CREDITS.md), `folge_schau.py`, `sturz_schau.py`, `knie.py`, `finger.py`, `aussen.py` (brauchen Abläufe aus `fahrertest`).
- Aufteilung für Helfer: Farben und Muster (`farbe.py`), Stiefel (`stiefel.py`), Tuch (`kleid.py`), Brille und Extras (`brille.py`, `zusatz.py`), Stoffe in Unity (`Editor/MotocrossFahrer.cs`). Helfer ändern nur ihre Datei, `fahrer.py` startet immer nur einer: Alle teilen sich die Zwischenstände.
