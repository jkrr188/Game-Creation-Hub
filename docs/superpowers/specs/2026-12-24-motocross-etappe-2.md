# Motocross in Unity, Etappe 2: Grafik, Staub, Ton

Start erst, wenn j ein paar Runden gefahren ist. Was j am Fahrgefühl stört, kommt zuerst dran. Danach höchstens 60 Minuten und zwei Blick-Runden (Plan §5).

Ziel: neben einem aktuellen Motocross-Spiel nicht abfallen, mindestens 60 Bilder/s in Full HD und unter 6,5 GB Grafikspeicher. Gemessen sind jetzt 139 Bilder/s und 2,2 GB, es ist also viel Luft.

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
