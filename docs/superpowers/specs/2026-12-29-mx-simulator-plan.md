# Motocross zum Simulator: Plan (29.12.2026)

Auftrag von j: „kompletter motocross upgrade to simulator with ultra super high realism grafics“, Fahrgefühl „schon so 60 prozent realistisch“, Grafik und Bildrate schlecht. js Umbau vom 29.12. bleibt erhalten und ist die Grundlage.

## Befund
- **Boden:** breite glatte Fläche mit aufgemalten Streifen. Keine Tiefe, keine Klumpen, keine feuchten Stellen.
- **Umgebung:** leere Wiese, Gras wie Teppich und nur bis 58 m, gleiche Bäume, Berge wie Knete, Licht flach (Park: Mittagssonne).
- **Bild:** Der Monitor hat 2560 × 1440 bei 144 Hz, das Spiel lief in 1920 × 1080 hochgezogen. Das macht allein schon matschig.
- **Strecken:** 12 m breit, geräumig, wiederholen sich (js Worte). Die engen Waldtrails sehen viel besser aus.
- **Fahrwerk:** ein Aufstandspunkt mit Zuständen. Boden wirkt überall gleich, Rillen spürt man nicht.

## Ziele, die man messen kann
| Was | Ziel |
|---|---|
| Bildrate Laptop, Ausgabe 2560 × 1440 (STP), vier Gegner | Schnitt ≥ 90, langsamstes 1 % ≥ 60, kein Bild über 40 ms |
| Grafikspeicher | ≤ 6,5 GB |
| Rillen auf der Bahn | echte Geometrie, 5–20 cm tief, werfen Schatten, Räder verändern sie |
| Rad steht im Boden | ± 2 cm zum sichtbaren Boden, auch in Rillen |
| Bewuchs | dichtes Gras am Bahnrand bis ≥ 120 m, kein sichtbarer Rand, bewegt sich im Wind |
| Fahrwerk | zwei Räder mit eigenem Federweg (vorn und hinten rund 300 mm), Reifenkraft abhängig von Last, Boden und Schlupf |
| Tastatur | genauso leicht fahrbar wie jetzt: Bot-Rundenzeiten ± 5 %, Stürze nicht mehr als vorher |
| Strecken | halbe Breite 3,5–4,5 m statt 6, keine zwei gleichen Abschnitte hintereinander |

## Gemeinsames Gerüst
`Laufzeit/Relief.cs`: feines Höhenfeld der Fahrbahn (12,5 cm) in Kacheln zu 16 m, mit loser Erde und Feuchte. Das Fahrwerk liest es, `BodenNetz.cs` zeichnet es, die Räder drücken es ein. Darunter bleibt das Raster aus `Strecke.cs` (0,5 m) wie es ist.

## Aufteilung
boden · pflanzen · licht (Himmel, Dunst, Berge, Hügelland) · tempo (Bildrate) · physik · fahrer (Fahrer und Motorrad) · sinne (Kamera, Dreck, Klang) · strecken (Verläufe, Park, Streckenrand).

## Ablauf
Helfer liefern in Etappen, jede Etappe wird auf dem Laptop gebaut, fotografiert und gemessen, danach gezielt nachgebessert. Fertig ist es, wenn die Ziele oben erreicht sind und die Bilder neben den alten bestehen. Dann Tests, Übernahme nach `claude/spielwerk-design`.
