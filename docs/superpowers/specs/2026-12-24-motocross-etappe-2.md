# Motocross in Unity, Etappe 2: Grafik, Staub, Ton

Was j am Fahrgefühl stört, kommt zuerst dran, sonst direkt los. Höchstens 60 Minuten und zwei Blick-Runden (Plan §5).

Ziel: neben einem aktuellen Motocross-Spiel nicht abfallen, mindestens 60 Bilder/s in Full HD und unter 6,5 GB Grafikspeicher. Gemessen sind jetzt 139 Bilder/s und 2,2 GB, es ist also viel Luft.

## Zuerst: Vorarbeit holen
Der größte Teil ist schon geschrieben, aber **noch nie in Unity gelaufen**. Er liegt deshalb nicht hier, sondern im Zweig `claude/project-thread-muj0zo`:

`git fetch origin claude/project-thread-muj0zo && git merge --no-edit origin/claude/project-thread-muj0zo`

| Was | Wo |
|---|---|
| Wo Fichten, Felsen, Farn und Totholz stehen (reine Rechnung), freier Auslauf außen an Kurven | `Laufzeit/Bewuchs.cs` |
| Aufstellen beim Start, Hindernisse an `Fahrwerk.baeume` | `Laufzeit/Natur.cs` |
| Stoffe, LOD-Vorlagen, Grasbüschel aus `Material/` | `Editor/MotocrossNatur.cs` |
| Neue Bodenschichten, Spurrillen als Decal-Netz, Waldhügel, Reifenstapel, Banden, Mittagshimmel | `Editor/MotocrossBau.cs` |
| Eigener Himmel und Dunst je Spiel (Häuserkampf unverändert) | `Basis/Editor/Stimmung.cs` |
| Regler im Hub (`werte.json`, live über `HubWerte`), Bot fährt bei der Hub-Prüfung, fünf Foto-Punkte | `Laufzeit/Motocross.cs`, `Editor/MotocrossBau.cs` |
| Reifen, Wind, Aufprall, Sturz; zusammen mit dem Motor in `Laufzeit/Motorklang.cs` | `Basis/Ton/FahrKlang.cs` |

Dann `MotocrossBau.Bauen`, Fehler beheben, Bilder ansehen. Darauf achten:
- Zeilen `NATUR …` im Protokoll: Größen in Metern (Fichte rund 19 / 14 / 9 / 6 m, Felsen 1 bis 3 m) und Dreiecke.
- Spurrillen: flackern sie oder verschwinden sie in der Ferne, `_DecalMeshViewBias` in `Material()` ändern. Laufen sie längs?
- Licht: `lux`, `himmel`, `hell`, `sicht` in `Licht()` sind geschätzt.
- Bildrate: zuerst die LOD-Grenzen in `MotocrossNatur.Vorlagen`, dann Grasdichte und `detailObjectDistance`.
- `Unity` legt `.meta`-Dateien für `Material/`, `Basis/Ton/` und die neuen Skripte an: mit einchecken.
- Fahrtest ohne Unity (mit Hindernissen): sauberer Bot 70,8 / 69,9 / 69,9 s ohne Sturz wie vorher, grobe Fahrer 0,29 Stürze je Runde (vorher fast keine), alle an Bäumen neben der Strecke.

## Reihenfolge, größte Wirkung zuerst
1. **Licht und Himmel.** Die Bilder sind jetzt flach und dunstig. `Material/Himmel/mittag_huegel` ausprobieren, Sonne passend zum Himmel (etwa 43° hoch), Dunst stark verringern, kräftigere Schatten. Vergleich mit dem heutigen Abendlicht, das bessere bleibt.
2. **Boden.** Fahrbahn aus `lehm_fest`, Ränder, Rampen und Anlieger aus `lehm_locker`, echte Spurrillen mit `reifenspuren` längs zur Fahrtrichtung (heute laufen die Linien quer). Wiese aus `wiese` mit zweiter Lage, damit sich das Muster nicht sichtbar wiederholt. Kleine Rillen auch als Höhe, aber nur fürs Bild, nicht für die Physik.
3. **Pflanzen.** Gras nah an der Strecke dicht und mit Wind, Farn und Löwenzahn gestreut, Fichten als Waldrand auf den Hügeln (`fichten`, LOD3 nur ganz weit weg), dazu Felsen, Stümpfe und ein toter Stamm. Bäume mit Stamm-Kollision in `Fahrwerk.baeume` eintragen, nie näher als 6 m an die Strecke.
4. **Strecke lebt.** Zäune, Banner, Strohballen, Startgatter, Reifenstapel (`altreifen`), Schotter am Fahrerlager.
5. **Staub und Dreck.** Erdbrocken mit echter Form, Staubfahne nach Tempo und Untergrund, Dreck bleibt nach und nach an Motorrad und Fahrer hängen.
6. **Fahrer.** Falten im Stoff über Normalen, Schmutz, weichere Übergänge an Schultern und Knien.
7. **Ton.** `Assets/Basis/Ton/MotorTon.cs` gegen das heutige `Motorklang.cs` hören lassen und nur eins behalten. Reifen, Aufprall und Sturz aus `Motorklang.cs` übernehmen.

## Material
`Assets/Spiele/motocross/Material/liste.json` (CC0, Maße und Zweck je Eintrag). Beim Import beachten:
- `arm`-Bilder sind R = AO, G = Rauheit, B = Metall. HDRP braucht eine Maske mit Glätte = 1 − Rauheit.
- Pflanzen und Fichten: Alpha-Schnitt um 0,4, doppelseitig, Normalen-Modus „None“, Mipmaps mit erhaltener Deckung.
- `baumstumpf` (41.000 Dreiecke) mit Mesh-LOD importieren.
- Größe der FBX prüfen (Zentimeter), das ist noch nicht in Unity angesehen.

## Fertig, wenn
- Bilder an festen Punkten (`fahrt`, `nah`, `sprung`, dazu Start und Wald) angesehen und mit Etappe 1 verglichen sind,
- `-messen` und `-fahrtest` laufen: über 60 Bilder/s, Fahrwerte unverändert,
- j das Bild gut findet.
