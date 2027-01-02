# Derby-Autos: Maße, Teile, Aufteilung
Vier Wagen und fünf Wracks. Grundform sind fertige Modelle (CC-BY, `CREDITS.md`), der Hub holt sie nach `quellen.json` in den Cache, nie ins Repo legen. `autos.py` zerlegt sie in Teile, passt die Maße an und malt Lack, Schrift, Rost und Dreck neu.
Panzerung, Rammbügel, Waffen, Fahrer, Armaturen und Käfig schweißt erst Unity an (`Editor/DerbyAutos.cs`, Stoffe in `Editor/DerbyTeile.cs`). Die Vorschau zeigt sie **nicht**: Vor größeren Umbauten dort nachlesen, was darüber liegt (beim Muscle z. B. ein Kompressor mitten in der Haube und Bleche auf den Türen).

## Achsen und Maße
glTF-Achsen: x = links, y = hoch, z = vorn, Meter, Boden = 0. Unity spiegelt x (dort x = rechts), Zahlen aus dem C#-Code also mit −x übernehmen.
Feste Maße (`Laufzeit/Vertrag.cs`, `Mass`; Fahrwerk und Treffer rechnen damit, nicht ändern):
| | Länge | Breite | Höhe | Radhalbmesser | halbe Spur | Achsen z |
|---|---|---|---|---|---|---|
| muscle | 4,7 | 1,95 | 1,35 | 0,36 | 0,82 | ±1,42 |
| pickup | 5,2 | 2,05 | 1,85 | 0,42 | 0,87 | ±1,60 |
| buggy | 3,7 | 1,95 | 1,65 | 0,42 | 0,84 | ±1,22 |
| bosstruck | 7,2 | 2,9 | 3,2 | 0,62 | 1,18 | +2,30 / −1,63 / −2,97 |

Räder federn etwa −0,20 … +0,15 m und lenken vorn ein: im Radkasten Platz lassen.

## Teile, die der C#-Code mit Namen sucht
Name des Knotens, dahinter der Drehpunkt (Ursprung `ort`). Fehlt einer, fehlt das Teil im Spiel. Zusätzliche Knoten zeigt Unity erst, wenn `DerbyAutos.cs` sie mit `b.Modell(…)` einbaut.
| Auto | Teile | Materialien → Bilder |
|---|---|---|
| muscle | karosse, glas, haube (0, .98, .72), tuer_r, tuer_l (∓.95, .65, .66), stoss_v (0, .58, 2.3), stoss_h (0, .6, −2.4), lenkrad (.42, .93, .16), rad | lack, chrom, innen, reifen, unten, teile → `muscle_*`; raeder → `raeder_*`; ohne Bild: glas, lampen (hinter z = 0 wird rot), klarglas (Scheinwerfer), rotglas (Rückleuchten). Scheinwerfer und Rückleuchten stecken im Teil glas |
| pickup | karosse, glas (Front und Heck, Türscheiben stecken in den Türen), motor, haube (0, 1.42, 1.04), tuer_l, tuer_r (±.98, 1.2, .74), stoss_v (0, .63, 2.33), stoss_h (0, .62, −2.85), klappe (0, .82, −2.85), lenkrad, rad_v, rad_h | pickup, pickup_innen → `pickup_*`, `pickup_innen_*`; glas_alt → `pickup_glas.png` (Staub und Risse, Deckung im Bild); raeder → `raeder_*`; ohne Bild: glaskante (Bruchkanten), klarglas, blinker, lampen, ruecklicht |
| buggy | karosse, haube (0, 1.1, .6), lenkrad, rad_v, rad_h | buggy → `buggy_*` |
| bosstruck | karosse (samt Pritsche, Kopfwand, Stoßbalken, Innenraum und Fahrer), glas, stoss_v (0, .6, 3.2), rad_v, rad_h (sitzt zweimal hinten) | lack, chrom, raeder, teile → `boss_*`; ohne Bild: glas_hell |
| wracks | wrack1 … wrack5, dazu wrackN_fern für weit weg | wrackN → `wrackN_*` |

`rad*`: Ursprung = Radmitte, gezeichnet ist das **rechte** Rad (Außenseite x < 0), links dreht Unity es um 180°. Muscle und Pickup haben eigene Räder aus `raeder.py`, Stoff `raeder` → `raeder_*` (beim Truck heißt der Stoff auch `raeder`, zeigt aber auf `boss_raeder_*`). Haube, Türen, Stoßstangen und Klappe fallen im Spiel ab: sauber trennen, darunter darf kein Loch ins Leere zeigen.
Cockpit-Kamera (Augpunkt, glTF): muscle (.44, 1.165, −.18), pickup (.45, 1.62, .28), buggy (0, 1.30, −.12); der Truck hat einen Innenraum mit Fahrer, aber keine Cockpit-Sicht (in C# deshalb keinen zweiten Fahrer einbauen). Der Spieler fährt nur den Muscle. Dessen Lenkradkranz bleibt bei (.4475, .93, .154), 15° geneigt, sonst greifen die Hände daneben.
Bilder je Satz: `<name>_farbe_2k.jpg`, `_arm_2k.jpg` (Schatten, Rauheit, Metall), `_nor_gl_2k.jpg` (+Y). Neuer Materialname: in `DerbyAutos.cs` (`b.stoffe`), `DerbyTeile.cs` (`Material()`) und `schau.py` (`BILD` oder `GLATT`) eintragen. Der Name in Unity muss „lack“ enthalten, damit der Wagen umgefärbt wird.

## Anbauteile aus C#, die an der Form hängen
Wer diese Flächen verschiebt, zieht in `Editor/DerbyAutos.cs` nach:
- pickup: Fenstergitter liegt knapp vor der Frontscheibe (Mitte y 1,50 → z 1,00; y 1,90 → z 0,70) und endet am Dach. Fensterstäbe an den Türen, Bleche an der Seite (x ≈ 1,0).
- bosstruck: Die Blechwanne steht auf der Bohlen-Pritsche (Oberkante y 1,50), Geschützsockel hinter der Kopfwand (z −0,58). Das Räumschild stützt sich auf die Stoßstange (x 1,40, y 0,70).
- muscle: Radlaufbleche 0,45 m um die Radmitte, Kompressor auf der Haube (y 0,98), Ersatzrad auf dem Kofferraum (y 1,04).

## Dreiecke
| | jetzt (Modell, jedes Rad einmal) | im Spiel (4 bis 6 Räder, ohne Panzerung) | erlaubt im Spiel, ohne Panzerung |
|---|---|---|---|
| muscle | 76 941 | 103 941 | 120 000 (der Spieler, nur einmal da) |
| pickup | 30 688 | 38 432 | 40 000 |
| davon ein Rad aus `raeder.py` | muscle 9 000, pickup 3 872 | 36 000 und 15 488 | je Rad 9 000 und 4 000 |
| buggy | 23 126 | 29 282 | 40 000 |
| bosstruck | 59 128 | 68 856 | 80 000 |
| wrack nah / fern | 1 494 – 9 212 | | 12 000 / 4 000 |

Mit allem, was C# anschweißt: muscle 120 245, pickup 48 324, buggy 38 194, bosstruck 82 994.

„Erlaubt“ ist ein Vorschlag, noch nicht mit der Bildrate in Unity geprüft: Pickups und Buggys stehen zu mehreren in der Arena, und Beulen verformen jede Ecke zur Laufzeit. Nach dem Umbau `-messen` ansehen.

## Wer macht was (jeder nur seine Datei)
| Datei | Inhalt |
|---|---|
| `auto_muscle.py`, `auto_pickup.py`, `auto_buggy.py`, `auto_bosstruck.py` | je ein Auto: `baue()` = Form, dann Lack. Vier Helfer können gleichzeitig arbeiten |
| `muscle_teile.py`, `pickup_teile.py`, `buggy_teile.py`, `boss_teile.py` | neue Formen und Lack zum jeweiligen Auto, gehören dem Helfer dieses Autos |
| `auto_wracks.py` | die fünf Wracks |
| `raeder.py` | Räder für Muscle und Pickup. `rad_teil()` baut die Form bei jedem `autos.py` mit, die Bilder nur `raeder.py` allein (1 min, `--kante 1024` schneller). Form geändert → Bilder neu, der Bogen verschiebt sich |
| `gemeinsam.py` (Alterung, Bilder, Teile trennen), `malen.py` (Ort je Bildpunkt, Rauschen, Schrift), `glb.py` (lesen, schreiben), `schau.py` | trifft alle: nur einer, und vor den anderen |
| `arena.py` | Boden, Spuren, Banner, Blech, Anzeigen |
| `Editor/DerbyAutos.cs`, `Editor/DerbyTeile.cs` | Panzerung und Stoffe in Unity: nur einer |

Neue Formen: `formen.py` aus `Assets/Basis/Modellbau~` (`Netz`, `rohr`, `loft`, `kasten` …). Achtung: `formen.py` zählt v im Bild von unten, `glb.py` von oben (v → 1 − v).

## Ablauf (`node tools/unity/hub.mjs modell schrott-derby …`)
1. `autos.py muscle --form` baut nur das `.glb` (unter 1 s), die Bilder bleiben. Passt, solange die Bildkoordinaten gleich bleiben.
2. `schau.py muscle --blick vorn,nah,cockpit` ansehen, nachbessern. Einzelne Teile: `--teil rad,haube`. Für das Urteil am Ende `--probe 64 --breite 1600`.
3. `autos.py muscle` malt auch die Bilder neu (1 bis 2 min), `--kante 1024` schneller zum Probieren, zum Schluss immer ohne `--kante`.
4. Danach erst Unity: `fotos schrott-derby`.

Rückseiten: Die Stoffe der Modelle sind in Unity beidseitig, die Vorschau zeigt sie auch so. Einseitig (von hinten unsichtbar) sind nur `lampen` und `ruecklicht` und fast alles, was `DerbyAutos.cs` anschweißt.
Ohne Änderung am Skript kommen `.glb` und Autobilder byte-gleich heraus. Bei `arena.py` nicht: `anzeigen`, `banner` (neuere Schrift), `spuren` (neuere Bildbibliothek) und `arena_maske` (die eingecheckte ist älter als die beiden mittleren Rampen in `arena.json`) ändern sich. Deshalb nur bauen, was gebraucht wird, z. B. `arena.py banner` (es gibt maske, spuren, banner, blech, klein).
