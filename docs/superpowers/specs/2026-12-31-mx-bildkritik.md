# Motocross: Bildkritik vom 31.12.2026

Grundlage: 135 Bilder vom Stand 8872df84 (Park 38, Heide, Grube, Wald, Menü 97), einzeln angesehen. Pixel bei 2560×1440. Pfade unter `unity/GameCreationHub/Assets/Spiele/motocross`.
„Belegt“ heißt: Codestelle gelesen und passend zum Bild. Am Laptop nachgeprüft sind die Punkte mit ✔.
Wer: **L** = Laptop (Thread am Rechner), **S** = Schwarm, nächste Runde.

## Kaputt

| # | Was | Wo zu sehen | Ursache, Vorschlag | Wer |
|---|---|---|---|---|
| 1 ✔ | Gipfel im Park abgeschnitten, Felsstücke schweben | ego-kurve 1510–1660, 230–310 | `farClipPlane` 4000 bei Bergen bis 4900 m; jetzt 6500 | behoben (cb996bfc) |
| 2 ✔ | Baumfüße wie Trichter, Moosplatten schweben am Hang | punkt-felsband, punkt-holzweg, punkt-steinbach | `Schattennetz.Wurzeln`; neu gerechnet, in Unity angesehen | behoben |
| 3 ✔ | Linke Hand hält den Lenker nicht, äußere Griffhälfte leer | hinten in Heide, Wald, Grube | Faust war ohne Griff geballt; `griff.py` legt sie um den Gummi | behoben |
| 4 ✔ | „VOLLGAS“ auf dem linken Oberschenkel steht kopf | hinten in allen Strecken, outfit-3, outfit-4 | `Spiele/motocross/Modellbau~/fahrer/farbe.py`, Zeile `druck(wort2, …)`: links beide Achsen drehen | S (mit Optik-Punkt 9) |
| 5 ✔ | Blasse Sonnenscheibe mit harter Kante | Wald punkt-überblick 1220,200 | `MotocrossLicht.cs`: Himmel nur unter 6 Grad gekappt; weich auslaufen lassen, `STAND` erhöhen | behoben |
| 6 ✔ | Fahnen mit Klötzchenmuster | start in Heide und Grube | `MotocrossKulisse.cs`: jede Fläche eigene Normale; gemittelt | behoben |
| 7 | Felsen liegen auf statt im Hang, schwarze Schnittflächen | punkt-fuchsbau 650,740; punkt-felsband 1800,740 | `Natur.cs`: Höhe nur am Mittelpunkt, nur 0,22 m versenkt; tiefsten Punkt nehmen, 30–40 % versenkt, dunkle Seite zeigt bergwärts | behoben |
| 8 | Pflanzen wachsen waagrecht aus der Wand | Grube punkt-baggerwellen 195,560 | `Natur.cs`: 80 % Hangneigung für alles; Pflanzen höchstens 30 % | behoben, Rest siehe unten |
| 9 | Strohballen wie gelber Fels | Heide landung 640,800 | `MotocrossBau.cs`: Sandtextur; echtes Stroh | behoben |
| 10 | Schuttkegel mit gezogenen Streifen und harter Kante | Grube ego-ebene 2290,620 | `MotocrossSteinbruch.cs`: Textur nur von oben; triplanar, Fuß mit Steinen | S |
| 11 | Bannerdreck als harte braune Schablone über der Schrift | Heide ego-sprung 540,850; Wald nah 600,790 | `MotocrossStreckenrand.cs`: Schlammflächen; weiche Maske im Tuch | S |
| 12 | Auspuffqualm als weiße Wattebälle | Wald anlieger 1495,310; nah 725,710 | `Fuhrpark.cs`: Deckung .75 bei 2 Teilchen; unter .2, größer, mehr | S |
| 13 | Pfützen wie graue Farbe über Buckeln | Wald wellen 1260,1175; nah 2200,1130 | `MotocrossOrt.cs`: Aufkleber folgt dem Relief; Höhenmaske, flache Normale | S |
| 14 | Gras als grüne Balken und Kreuze auf der Erde | punkt-knüppeldamm 1690–2110, 1160–1380; ego-kurve 750,950 | Karten-Stufe des kurzen Grases von oben; auf Erde nur echte Büschel | S |
| 15 | Knüppeldamm versinkt schräg | punkt-knüppeldamm 880–1570, 700–980 | `MotocrossHolz.cs` `Knueppel`; Boden quer eben | S |
| 16 | Gezackte Kante außen am Anlieger | Grube wellen 1550–1950, 740 | Bahnnetz taucht ins grobe Gelände, `Bodenkachel.cs`; Farbe überblenden | S |
| 17 | Rote unscharfe Punkte im Himmel | Grube whip 925,206; ego-wheelie 902,208 | Vermutung Schwebstaub, `Dreck.cs`; gegen Himmel ausblenden | S |
| 18 | Senkrechte harte Nebelkante | Wald strecke 290, 0–400 | offen, Dunstfelder in `MotocrossLicht.cs` einzeln abschalten | S |

Rest zu Nr. 8: In der Grube (punkt-baggerwellen 195,560) steht noch ein grüner Streifen schräg in der Wand, vermutlich die flache Fernstufe eines Buschs. **S**

## Größter Gewinn für die Optik

1. **Ferne Wiese** (alle offenen Strecken): ab 25–50 m kahl und glatt mit einzelnen Fladen. Mittlere Grasstufe bis 90 m, Bodenbild mit Halmstruktur und Farbflecken, Büschelfarbe an den Boden. Heide und Wald haben die Zwischenstufe des Parks (`MotocrossGras.cs` `PARKWIESE`) noch nicht.
2. **Erde in der Ferne**: gleichmäßige Noppen-Kachel, wirkt wie Sanddüne (punkt-quarterpipe-mulde, punkt-sprungwiese). Zweite Kachel mit 15–25 m, Spuren, Steine.
3. **Waldboden und nackte Hügel**: Farn, Jungwuchs, Totholz und Streu in Gruppen, Moos dunkler (`Graskarte.cs`). Streu im Park halb so groß.
4. **Kante Erde/Wiese**: Saum aus kurzem Gras und Krümeln, 0,5–1 m ausgefranst.
5. **Grube**: Felsplatten an die Wandfarbe angleichen, große Schichtvariation, Himmel mit Wolken und wärmerer Sonne; „Goldene Stunde“ zeigt Mittagsblau.
6. **Nadelbäume im Gegenlicht**: im Park nah zu schwarz, in Heide und Wald mintweiß. Glanz senken, Durchlicht gelbgrün; Laub weniger giftig.
7. **Bergfels** wirkt geschmolzen: schärfere Fugen, Schnee nur auf Absätzen und in Rinnen (`MotocrossFerne.cs`).
8. **Dreckwurf**: harte Einzelkugeln, die weiche Erdfahne fehlt (`Dreck.cs`, `Erdwurf.cs`).
9. **Ego-Hose und Stiefel**: verwaschen neben scharfem Sitz; Nähte, Gewebe, saubere Stiefelfarbe.
10. **Kleinteile**: Bauholz fast schwarz, Baumaschinen mit Rost-Tarnmuster, Zelte ohne Falten, eckige Moosklötze auf dem Hüttendach.

## Gut, so lassen

Streckenboden mit Rillen, Motorräder, Lenker, Startbereich, Wolken, Bergsilhouetten, Lichtstrahlen im Wald, Menü und Werkstatt.
