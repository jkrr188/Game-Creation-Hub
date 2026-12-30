# Motocross: Messung vor dem Umbau (29.12.2026)

Stand: `wip/j-motocross-2912` (6c81d4a), unverändert. Dazu nur Messwerkzeug (`MotocrossMessung.cs`), kein Eingriff ins Bild. Nichts ist optimiert.

## Kurz

- **Überall bremst die Grafikkarte** (97–98 % Auslastung). Der Prozessor braucht 6–7 ms je Bild und reichte allein geschätzt für rund 140 Bilder/s.
- **Waldheide ist mit Abstand am langsamsten:** 61 Bilder/s im Mittel, an der schlimmsten Stelle 38. Die anderen liegen bei 95–103, an ihren schlimmsten Stellen bei 63–90.
- **Größte Kosten:** Schatten der Fichten (Waldheide), Gras und Gelände (Freeride, Waldheide, Waldkessel), Gegner ohne Detailstufen (Grube, Waldkessel), Umgebungslicht SSGI (überall rund 2 ms).
- **js Bild war nicht scharf:** Monitor 2560×1440, das Spiel lief in 1920×1080 und wurde vom Monitor hochgezogen.

## Rechner

| | |
|---|---|
| Bildschirm | 2560×1440, 144 Hz (Odyssey G5 32"), Laptop-Schirm aus |
| Grafikkarte | RTX 4060 Laptop, 8 GB, Treiber 595.99.02. Das Spiel läuft darauf (Vulkan-Gerät im Protokoll des Spiels und in der Messung) |
| Unter Last | rund 2550 MHz, 75 W, Grenze 80 W (die Karte darf laut Treiber bis 120 W), 56–66 Grad, höchstens 2,6 GB belegt |
| Drosselung | Die Karte hängt an der Leistungsgrenze (sw_power_cap), nicht an der Wärme |
| Prozessor | i7-14700HX, 31 GB RAM |
| Strom | Netzbetrieb, Leistungsprofil „performance“ |

`nvidia-powerd` (NVIDIAs Dienst, der unter Linux Watt vom Prozessor zur Karte schiebt) ist nicht installiert. Ob er hier mehr als 80 W bringt, ist nicht geprüft; einrichten müsste ihn j (Administratorrechte).

## Wie j gespielt hat

- Protokoll des letzten Spiels: `requesting fullscreen 1920 x 1080`, gemerkt in Unitys Einstellungen (`Screenmanager Resolution Use Native = 0`). Deshalb startet auch das nächste Spiel wieder so.
- `HubAufloesung` (gut Full HD rechnen, mit STP auf 2560×1440 zusammensetzen) greift dabei nicht, weil das Fenster selbst nur Full HD hat.
- Bildschirm-Synchronisation ist an (`vSyncCount = 1`). Bei 144 Hz heißt das ohne freie Bildrate: 144, 72, 48 oder 36 Bilder/s. 61 im Mittel springt also vermutlich zwischen 72 und 48 hin und her. Im Vollbild noch zu bestätigen.

## Bauzeit

| Strecke | Länge | Bau |
|---|---|---|
| Waldheide | 1393 m | 50,4 s |
| Rote Grube | 1484 m | 46,5 s |
| Waldkessel | 1310 m | 51,2 s |
| Freeride | 2680 m Runde | 61,3 s |

Dazu einmalig rund 5½ Minuten Einlesen nach dem Zweigwechsel und 24 s für das Programm.

## Bildrate

Ego-Sicht, Bot fährt, Stil Realistisch, 60 s, 1920×1080 (das ist js Auflösung), Rennen mit 4 Gegnern, im Freeride ohne.
**Ohne Fenster und im Entwicklungsbau gemessen**, weil der Laptop benutzt wurde: ohne Anzeige, ohne Synchronisation. Die Vollbild-Werte stehen darunter.

| Strecke | Mittel | langsamstes 1 % | längstes Bild | schlimmste Stelle |
|---|---|---|---|---|
| Waldheide | 60,9 | 27,9 | 59,4 ms | 375–400 m: 26,4 ms (38 Bilder/s) |
| Rote Grube | 102,5 | 52,5 | 32,2 ms | 1425–1450 m: 13,4 ms (75) |
| Waldkessel | 99,9 | 53,9 | 29,7 ms | 1250–1275 m: 15,8 ms (63) |
| Freeride, Große Runde | 94,5 | 48,7 | 32,8 ms | 1075–1100 m: 13,7 ms (73) |
| Freeride, Trail Wurzelgasse | 99,8 | 51,8 | 23,8 ms | rund 8200 m: 11,1 ms (90) |

**Im Vollbild** (normales Programm, 2560×1440, mit STP aus gut Full HD hochgerechnet, mit Anzeige, ohne Synchronisation, Ego, 60 s):

| Strecke | Mittel | langsamstes 1 % | längstes Bild | schlimmste Stelle | Grafikkarte |
|---|---|---|---|---|---|
| Waldheide | 57,2 | 46,1 | 39,8 ms | 1100–1125 m: 48 Bilder/s | 17,4 ms |
| Rote Grube | 85,4 | 64,7 | 28,8 ms | 150–175 m: 69 | 11,6 ms |
| Waldkessel | 85,6 | 70,2 | 28,3 ms | 125–150 m: 73 | 11,6 ms |
| Freeride, Große Runde | 76,7 | 63,6 | 29,1 ms | 250–275 m: 66 | nicht notiert |

Bei Waldheide, Grube und Waldkessel arbeitet der Hauptfaden 4 ms je Bild und wartet sonst auf die Karte (Grube und Waldkessel knapp 8 ms, Waldheide 13 ms). Der Müllsammler läuft dort im echten Spiel 9- bis 11-mal in 60 s, ohne Fenster war es höchstens einmal. Naheliegend ist die Anzeige, geprüft ist das nicht.

Das langsamste 1 % liegt ohne Fenster überall bei der Hälfte des Mittels: Im Vollbild ist der Abstand kleiner, dort sind die Werte verlässlicher.

## Was die Zeit frisst

Spiel an der langsamsten Stelle angehalten, je ein Teil weggelassen, Unterschied in ms je Bild. Genauigkeit rund ±1 ms, weil die Karte unterwegs den Takt ändert. Teile überschneiden sich (Fichten und ihre Schatten zählen doppelt), die Spalten darf man nicht addieren. „–“ = unter der Messgenauigkeit.

| weggelassen | Waldheide | Grube | Waldkessel | Freeride | Trail |
|---|---|---|---|---|---|
| *ganzes Bild im Stand* | *18,6–19,8* | *12,0–12,9* | *13,9–17,2* | *13,1–14,0* | *10,3–10,7* |
| alle Schatten | 7,5 | 4,1 | 3,0 | – | – |
| nur Schatten der Pflanzen | 6,3 | – | – | – | – |
| Schattenkarte 2048 statt 4096 | 4,2 | – | – | – | – |
| Fichten und Kiefern ganz | 6,6 | – | 4,5 | – | – |
| ganzes Gelände mit Gras | 6,1 | 1,2 | 3,3 | 7,4 | 4,3 |
| nur das Gras | 3,5 | – | 1,4 | 5,4 | 2,8 |
| Gegner | – | 4,0 | 2,6 | keine da | keine da |
| eigenes Bike und Fahrer | 1,1 | 1,7 | 1,1 | 1,5 | 1,0 |
| Umgebungslicht (SSGI, halbe Auflösung) | 2,1 | 1,8 | 1,9 | 1,8 | 1,8 |
| ein Viertel der Bildpunkte (960×540) | 5,9 | 3,1 | 3,5 | 4,2 | 3,8 |
| Detailstufen früher (`lodBias` 1 statt 1,5) | 1,3 | – | – | – | – |

Unter 1 ms oder nicht messbar: SSR, SSAO, Kontaktschatten, Bloom/Körnung/Rand, Farne, Felsen, Büsche, Stämme, Zuschauer, Reifenstapel. Beim Nebel widersprechen sich die Läufe (Grube 1,0, sonst um 0). Wolken gibt es nicht (Himmel ist ein Bild), DLSS ist nicht im Projekt, Kantenglättung ist TAA hoch.

**Lesart:** Selbst mit einem Viertel der Bildpunkte bleiben je nach Strecke 64 bis 79 % der Zeit. Es sind vor allem Dreiecke und Schatten, nicht Bildpunkte. Eine kleinere Auflösung oder Hochrechnen allein hilft daher wenig.

## Zahlen je Bild (Mittel / langsamste Stelle)

| | Waldheide | Grube | Waldkessel | Freeride | Trail |
|---|---|---|---|---|---|
| Dreiecke in Mio. | 16,7 / 16,3 | 3,0 / 7,2 | 4,7 / 15,2 | 14,9 / 25,0 | 12,1 / 15,5 |
| Zeichenaufrufe | 1480 / 1633 | 1616 / 3543 | 1655 / 3224 | 955 / 1240 | 1088 / 1285 |
| Schattenwerfer | 440 / 378 | 574 / 1589 | 296 / 851 | 221 / 211 | 254 / 262 |
| Grafikspeicher (Unity) | 2,1 GB | 2,3 GB | 1,8 GB | 1,7 GB | 1,7 GB |

- Ein Schattenlicht je Strecke (Sonne, 4096, drei Stufen; in der Waldheide 120 m weit).
- Reifenstapel, liegende Stämme, Stümpfe, Farne und die Felsen der Waldheide haben keine gröberen Stufen (`Library/Hub/kosten-*.txt`). Einzeln kosten sie hier wenig, zusammen sind es nach der Schätzung beim Bauen gut eine halbe Million Dreiecke.

## Prozessor

| ms je Bild | Waldheide | Grube | Waldkessel | Freeride | Trail |
|---|---|---|---|---|---|
| Bild vorbereiten und an die Karte schicken | 6,03 | 5,17 | 5,98 | 5,06 | 4,95 |
| davon Aussortieren (Culling) | 0,66 | 0,45 | 0,58 | 0,54 | 0,48 |
| Spiel-Skripte (Fahren, Gegner, Kamera) | 0,17 | 0,16 | 0,16 | 0,13 | 0,12 |
| Haut des Fahrers | 0,04 | 0,02 | 0,03 | 0,02 | 0,02 |
| Partikel | 0,01 | 0,01 | 0,01 | 0,01 | 0,01 |

Physik rechnet das Spiel selbst (in den Skripten), Unitys Physik läuft leer. Müllsammler ohne Fenster: 0- bis 1-mal in 60 s, im Vollbild öfter (siehe oben).

## Bilder

`docs/bilder/unity/mx-vorher-<heide|grube|wald|freeride>-<ego|verfolger|boden|weit|sprung>.jpg` und `mx-vorher-trail-<ego|verfolger|boden|seite>.jpg`, alle 1920×1080. „weit“ im Waldkessel zeigt fast nur Bäume.

Was darauf auffällt: Boden aus der Nähe weich und ohne echte Tiefe, Spurrillen nur aufgemalt. Kahle, gleichmäßige Hänge neben der Bahn. Berge am Horizont glatt und grob. Ärmel in der Ego-Sicht wie aufgeblasen. Bagger in der Grube mit kachelndem Rost.

## Offen

- **Vollbild:** Trail Wurzelgasse in 2560×1440 und alle Strecken so, wie j spielt (1920×1080 mit Synchronisation). Abgebrochen, weil der Laptop ausging.
- **GPU-Zeit je HDRP-Durchgang:** Der Entwicklungsbau kann sie abfragen (`-messenTeile`), ohne Fenster meldet Unity aber nur Nullen. Kommt mit dem Vollbild-Lauf, falls Vulkan sie dort liefert.

## Noch einmal messen

```bash
# Entwicklungsbau: Unity -batchmode -quit -executeMethod MotocrossBau.ProgrammMessen
Build/motocross-messen/motocross -batchmode -force-vulkan -stil realistisch -messen heide.txt -schirm -ego -event gipfel -dauer 60 -messenTeile
```

`-event gipfel|grube|wald` oder `-strecke freeride` (`-linie Wurzelgasse`). Ohne `-batchmode` im Fenster oder Vollbild, dann mit dem normalen Programm. `-takt` lässt die Synchronisation an.
