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

## Noch hässlich
- Stiefel: weiß mit harten braunen Flecken.
- Laubbäume im Freeride-Park haben aus der Nähe Riesenblätter.
- Rillen im Waldkessel sind gleichmäßig und glänzen stark.
- Boden unter den Bäumen der Waldheide ist kahl.
- Schatten entfernter Bäume sind weiter kantig, auch mit mehr Zacken (`MotocrossNatur.Schatten`), am deutlichsten im Anlieger der Waldheide.
- Einzelne ferne Kiefern am Rand der Grube zerfallen noch in Punkte, weniger als vorher (`PflanzeDaten.hlsl`, `mxSchnitt`).
- Weit weg im Gegenlicht sind in der Waldheide noch einige Bäume zu hell.
