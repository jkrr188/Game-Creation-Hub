# Motocross, Runde 17 „Das gewisse Etwas“: Ablauf am Laptop

Stand: Zweig `claude/project-thread-muj0zo`, ohne Unity geprüft (Compiler, Ablauf, Fahrphysik, Kamera, Klang, Fahrer, Publikum). In Unity ist noch nichts davon gelaufen.
Erst beginnen, wenn j sagt, dass der Laptop an ist. Sperren `/tmp/gch-unity.lock` und `/tmp/gch-unity-2.lock` mit dem Straßenkampf abstimmen.

## 1. Bauen (rund 15 min)
1. `claude/mx-simulator` auf den Stand bringen, alle vier Strecken bauen (`Strecke.cs` ist geändert, deshalb voller Bau).
2. Programm bauen, `-probe` und `-fahrtest` laufen lassen.

## 2. Ansehen und fahren (je ein Bild oder kurzer Lauf)
| Was | Worauf achten | Stellschraube |
|---|---|---|
| Federung beim Laden vor der Rampe (Strg halten) | sichtbar tief, kein Zittern | `Federung.cs` |
| Abdruck (Strg loslassen an der Kante) | spürbar höher, Fahrer streckt sich | `kick` in `FahrwerkTreffer.cs`, `Motorrad.cs` |
| Scrub (Strg + A/D) | Motorrad klappt flach weg, kein Clipping der Beine | `FahrwerkTreffer.cs` |
| Landung | Kamera sackt einmal durch, kein Nachwackeln | `WUCHT` in `Kameramann.cs` |
| Kamera im Flug seitlich | Landepunkt frei, wirkt nicht schwebend | `NEBEN` in `Kameramann.cs` |
| Ego-Sicht im Wald | Nicken nicht unangenehm, Lenker im Bild | `NICKT`, `SCHUB_NICK` in `Helmsicht.cs` |
| Ärmel in der Ego-Sicht beim Abdruck | keine Lücken, keine Knicke | `Fahrer.cs` |
| Zeitlupe | nur freies Fahren, nur große Tricks, abschaltbar | Einstellungen |
| Anzeige: Kette im Park, Zwischenzeiten, Hinweise | liest sich in der Fahrt, nichts überlappt (1080p und 1440p) | `AnzeigeGefuehl.cs` |
| Einstellungen „Anzeige beim Fahren“ und „Hilfstexte“ | jeder Wert wirkt sofort, Klick trifft | `MenueEinstellungen.cs` |
| Knapp an Gegner oder Baum vorbei | Geräusch von der richtigen Seite, nicht dauernd | `MotocrossSinne.Seite` |
| Serie „Perfekt ×3“ und Flow zusammen | nicht zwei Meldungen übereinander | `Motocross.BeiLandung` |

## 3. Hören
Aufnahme je Bike (Donner 450, Furie 500, Zweitakter, Volt E) bei Lautstärke 100 % und 35 %: Stille im Flug gegen Wucht der Landung, nichts übersteuert.

## 4. Messen (beide Sperren halten)
Alle vier Strecken in 1440p „Ausgewogen“. Vorher ohne Fenster (Schnitt / langsamstes 1 % / längstes Bild): Heide 105/76/18, Grube 119/82/16, Wald 108/76/18, Freeride 98/71/20. Ziel: Schnitt ab 90, 1 % ab 60, kein Bild über 40 ms, Grafikspeicher bis 6,5 GB.
Braucht j den Laptop 5 Minuten nicht: einmal im echten Vollbild messen.

## 5. In den Hub
Tests, Zusammenführen nach `claude/spielwerk-design`, neue Bilder ins Album. j vorher sagen: Der erste Start danach baut die Strecken neu, rund 14 Minuten.
