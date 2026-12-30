# Motocross-Simulator: erster Bau in Unity, Bilder und Messung

Stand 30.12.2026, Zweig `claude/mx-simulator`. Alter Stand zum Vergleich: `2026-12-29-mx-messung.md`.

## Wie gemessen
RTX 4060 Laptop, 1920×1080 ohne Fenster, realistischer Stil, Ego-Sicht, 60 s Fahrt, Programm mit Messpunkten, sonst nichts auf der Grafikkarte.
Der Vergleich ist nicht ganz gleich: Im alten Lauf wurden Gras und Zuschauer nicht mitgezeichnet (Fehler im Prüfbild, behoben mit `Laufzeit/Handbild.cs`).
Im Fenster in 2560×1440 ist noch nicht gemessen. Ohne Fenster liefert Unity keine Zeiten der Grafikkarte je Durchgang.

| Strecke | Mittel alt → neu | langsamstes 1 % alt → neu | längstes Bild alt → neu |
|---|---|---|---|
| Waldheide | 60,9 → 88,8 | 27,9 → 57,7 | 59,4 → 32,5 ms |
| Freeride | 94,5 → 102,4 | 48,7 → 73,9 | 32,8 → 35,6 ms |
| Rote Grube | 102,5 → 106,8 | 52,5 → 60,1 | 32,2 → 30,6 ms |
| Waldkessel | 99,9 → 90,2 | 53,9 → 58,4 | 29,7 → 33,8 ms |

Ziel: 90 im Mittel, 60 beim langsamsten 1 %, kein Bild über 40 ms, höchstens 6,5 GB Grafikspeicher. Belegt sind auf der Karte rund 2,65 GB.
Unter dem Ziel liegen noch Waldheide (beide Werte knapp) und Waldkessel (nur das langsamste 1 %).

## Runde 3 und 4 (nach Schattentakt, Kleinschatten und Filmkurve)
Runde 4 in 2560×1440 ohne Fenster, Güte „Ausgewogen“ fest (rechnet mit 67 % der Kantenlänge), 60 s, vier Gegner (Freeride ohne):

| Strecke | Mittel | langsamstes 1 % | längstes Bild | Grafikspeicher |
|---|---|---|---|---|
| Waldheide | 89,2 | 62,5 | 21,6 ms | 3,0 GB |
| Waldkessel | 102,3 | 69,0 | 19,9 ms | 3,0 GB |
| Rote Grube | 119,1 | 78,2 | 17,5 ms | 2,9 GB |
| Freeride | 104,6 | 76,3 | 19,4 ms | 3,0 GB |

Runde 3 in 1920×1080, Güte „Schön“ fest. Nicht direkt mit der ersten Tabelle vergleichbar, dort lief die Güte von selbst mit („Ausgewogen“):

| Strecke | Mittel | langsamstes 1 % | längstes Bild | ohne Schattentakt und Kleinschatten |
|---|---|---|---|---|
| Waldheide | 94,1 | 66,6 | 20,9 ms | 88,3 / 61,0 / 21,3 ms |
| Waldkessel | 97,7 | 67,6 | 22,5 ms | 94,3 / 65,3 / 21,5 ms |

Zwei fast gleiche Läufe lagen in Runde 1 rund 5 bis 6 Bilder/s auseinander (Heide 88,8 und 83,7, Wald 90,2 und 84,1). Die Unterschiede in der letzten Spalte sind also nicht sicher.
Schattentakt flackert nicht messbar: 24 Bilder hintereinander, mittlere Änderung mit/ohne 16,74 / 16,82 (Heide) und 20,33 / 20,78 (Wald).

Helligkeit im Bild „strecke“ (0 bis 255, Runde 4): 1 % / 50 % / 99 % / reines Weiß. Heide 13 / 95 / 250 / 1,1 % (Runde 2: 7,9 % Weiß), Wald 31 / 94 / 245 / 0 %, Grube 36 / 137 / 233 / 0 %, Freeride 23 / 122 / 193 / 0 %.

## Runde 5 (Endstand: Fichtenfarbe, neuer Waldhimmel, Wiese, Pfützen in Senken, feinere Baumschatten)
2560×1440 ohne Fenster, „Ausgewogen“ fest, 60 s:

| Strecke | Mittel | langsamstes 1 % | längstes Bild | Grafikspeicher |
|---|---|---|---|---|
| Waldheide | 93,4 | 64,8 | 26,8 ms | 3,0 GB |
| Freeride | 101,0 | 70,3 | 19,7 ms | 3,2 GB |

Reines Weiß ist in allen gemessenen Bildern 0,0 %. Wald und Grube wurden mit Runde 5 nicht neu gemessen, Vollbild steht noch aus.

- Fichten waren nah blauschwarz: Der Nadelton war linear gerechnet, die Materialfarbe ist sRGB (`.gamma` in `MotocrossGras.cs`).
- Sägezahn im Schatten naher Bäume (Park, Holzweg): Netz „Schatten“ mit 170 Büscheln und Kern 6 × 4, jetzt 480 und 16 × 7 (`Schattennetz.cs`, `MotocrossNatur.cs`).
- Probelauf ohne Fenster (`-batchmode … -probe`): Karriere (Rennen, K.o., Geist, Sturmfront) und eine Minute Freeride ohne Fehler. Menü und Streckenwechsel prüft er nur im Fenster.
- Häuserkampf (Mission 1) baut und sieht aus wie vorher.
- Noch offen: Baumschatten im Anlieger des Waldkessels sind noch spitz, die Ärmel in der Ego-Sicht haben fransige dunkle Flecken.

## Was an der langsamsten Stelle kostet (ms weniger, wenn der Teil fehlt)
| | Heide 1000 m | Freeride 1100 m | Grube 625 m | Waldkessel 775 m |
|---|---|---|---|---|
| ganzes Bild | 15,3 | 9,9 | 12,0 | 13,7 |
| alle Schatten | 6,7 | 2,0 | 3,9 | 5,3 |
| Schatten nur bis 60 m | 2,9 | 0,6 | 1,7 | 1,5 |
| drei Viertel der Bildpunkte | 2,8 | 2,0 | 2,5 | 2,9 |
| alle Pflanzen und Felsen | 2,4 | 2,0 | 1,1 | 1,9 |

„Schatten der Pflanzen“ war in diesem Lauf zu klein gemessen: Die eigenen Schattennetze der Bäume wurden nicht abgeschaltet. Das ist behoben, dazu gibt es jetzt „Schatten der Fahrbahn“.

## Behoben
- Gegner hingen hinter einem Stehenden fest.
- Waldboden orange (Farbton mal helles Bild): `Schicht("waldboden_nadeln")` in `MotocrossBau.cs` und `MotocrossPark.cs`.
- Nadelkarten weiß im Gegenlicht: voller Glanz am Rand, jetzt fast ohne Glanz (`PflanzeDaten.hlsl`).
- Wurzeln hingen frei über den Rillen: folgen jetzt dem Relief (`MotocrossEnduro.cs`, `Rahmen.Rille`).
- Gras, Zuschauer und Klumpen fehlten auf Bildern ohne Fenster.

## Noch hässlich (Stand Runde 1, das meiste ist seit Runde 4 behoben)
- Stiefel: weiß mit harten braunen Flecken.
- Laubbäume im Freeride-Park haben aus der Nähe Riesenblätter.
- Rillen im Waldkessel sind gleichmäßig und glänzen stark.
- Boden unter den Bäumen der Waldheide ist kahl.
- Schatten entfernter Bäume sind weiter kantig, auch mit mehr Zacken (`MotocrossNatur.Schatten`), am deutlichsten im Anlieger der Waldheide.
- Einzelne ferne Kiefern am Rand der Grube zerfallen noch in Punkte, weniger als vorher (`PflanzeDaten.hlsl`, `mxSchnitt`).
- Weit weg im Gegenlicht sind in der Waldheide noch einige Bäume zu hell.
