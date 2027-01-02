# Rallye-Auto „Vuk 17 Evo“: wer baut was
Basis der Form: `rallye_delta.glb` (TARANTULA, CC-BY 4.0), liegt außerhalb des Repos, der Hub holt sie selbst (`quellen.json`, im Code `quelle()` aus `schau.py`).
Ziel: glaubwürdiges Werks-Rallyeauto der Gruppe A (um 1992), nah an AAA. Alle echten Marken müssen weg (Martini, Toyo/Proxes, Lancia/HF, delta, integrale, Kennzeichen, Elefant, Shield), nur erfundene Namen: VUK (Hersteller), BURA reifen, KARST ÖL, PASS 17 RALLYE, Startnummer 17. Fahrzeugname „Vuk 17 Evo“.

## Achsen und Maße
glTF-Achsen wie `formen.py`: x = links, y = hoch, z = vorn, Meter. Glb.cs spiegelt x.
Umrechnung vom Delta (glTF-Weltachsen g): x = gx·1.13, y = gy·1.0366 + 0.022, z = (gz + 0.01)·1.0366 + 0.003. → Achsen bei z = +1.278 / −1.272, Radmitte y = 0.325, Radmitte |x| = 0.825, Radradius 0.325, Radbreite ≤ 0.215. Räder schlucken Federweg +0.11 (rein) / −0.16 und vorn ±33° Einschlag, ohne durch das Blech zu kommen.
Feste Punkte (nicht ändern, Code rechnet damit): Lenkradmitte (0.35, 0.945, 0.29), 20° geneigt, Radius 0.175; Augpunkt Fahrer (0.35, 1.18, −0.25); Tafel-Mitte (0.35, 0.957, 0.438), 16° geneigt; Haubenkamera (0, 1.18, 0.80) muss über dem Blech liegen. Fahrer sitzt links (x > 0).

## Teile: je Modul `def baue() -> [Netz]`
| Modul | Knoten | Materialnamen |
|---|---|---|
| `karosse.py` | karosse, innenblech, scheiben, frontschmutz | lack (Bogen unten), kunststoff, gummi, schwarz, chrom, chromdunkel, alu, carbon, auspuff, lappen, haken, netz (Luftgitter), streuglas, birne, blinker, ruecklicht, spiegel, unterboden; innenblech; frontscheibe, glas; scheibenschmutz (UV 0..1 über die Frontscheibe) |
| `rad.py` | rad, sattel (Ursprung Radmitte, x = Außenseite) | reifen, felge, chromdunkel, bremse; sattel, schwarz, feder |
| `cockpit.py` | cockpit, zeiger, tempo0–2, gang, led0–9 | wie bisher: kaefig, polster, boden, flock, carbon, gurt, alu, zifferblatt, schwarz, display, schalter_rot/gelb/gruen, trip, griff, sitzstoff, spiegel, dazu innenblech, kunststoff, kabel, aufkleber |
| `fahrer.py` | lenkrad, hand_l, hand_r, oberarm, unterarm, fahrer | wildleder, mittelmarke, carbon, nabe, schwarz, schalter_*; handschuh, handschuh_grau, handschuh_rot; anzug, anzug_weiss, anzug_rot; gurt, helm, visier |
Ursprünge und Drehachsen von lenkrad, hand_*, oberarm, unterarm, zeiger, tempo*, gang, led* genau wie im alten `rallye-auto.py`.
Dreiecke höchstens: karosse gesamt 130 000, rad 16 000, sattel 3 000, cockpit 90 000, fahrer.py gesamt 60 000.

## Lackbogen `lack.png` (4096², Quadrat, 0,0 = links oben im Bild)
Der Bogen steht als Code in `schau.py`: `LACK_FELDER`, `lack_uv(punkte, feld)`. Nur diese Funktion benutzen.
Bilder in `Assets/Spiele/rallye/Texturen/`: lack.png (Farbe), lack_normal.png (Blechfugen, Nieten, Tangentenraum, +Y), lack_ao.png (grau, Fugen und Kanten dunkel), schmutz.png (grau, 1 = hier zuerst dreckig).

## Regeln
Rückseiten sind in Unity unsichtbar. `schau.py` zeigt sie deshalb auch nicht (`EINSEITIG`).
Skripte starten: `node tools/unity/hub.mjs modell rallye <skript.py> …` (Sekunden, ohne Unity, mehrere gleichzeitig).
1. Modul ändern, Vorschau ansehen: `schau.py --modul rad --blick radnah,vorn`. Nachbessern, bis es wie ein Foto wirkt. Ganzes Auto: ohne `--modul`.
2. Form der Karosserie geändert: `karosse.py backen` (Schatten in den Fugen, 90 s), danach immer `rallye-lack.py lack schmutz`. Sonst liegen dunkle Linien neben den Kanten.
   Bilder neu, falls geändert: `rallye-lack.py` (Lack und Schmutz), `rad.py bilder`, `cockpit.py bilder`, `fahrer.py bilder`.
3. Zum Schluss einer für alle: `rallye-auto.py` prüft Teile, Namen und Dreiecke und schreibt `Modelle/rallyeauto.glb`. Danach erst Unity (`fotos rallye kozji`, Bilder „Auto vorn“ und „Auto hinten“).
Jeder ändert nur seine eigenen Dateien. Aufteilung für Helfer: Karosserie (`karosse.py`), Räder und Fahrwerk (`rad.py`), Innenraum (`cockpit.py`), Fahrer und Hände (`fahrer.py`), Lack und Schmutz (`rallye-lack.py`), Stoffe, Licht und Spiegelung in Unity (`Editor/RallyeAuto.cs`, `Editor/RallyeBau.cs`).
Neue Materialnamen: in `Editor/RallyeAuto.cs` (`Material`) und in `schau.py` (`STOFF`) eintragen.
