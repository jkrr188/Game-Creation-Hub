# Motocross in Unity, Etappe 2: auf dem Laptop bauen, ansehen, feilen

j nach der ersten Fahrt (24.12.2026): Licht und Grafik „sehr cool“, Unity war „eine gute Entscheidung“. Verbessern: Map, Kulisse, Fahrgefühl, POV („man sieht den Lenker nicht“, „gerne Kameraeffekte … full immersion“), Sprünge auf Höchsttempo. Jetzt zählt die Tastatur: A/D lenkt, „Spielspaß und geile Whips“. Später linker Stick = lenken, rechter Stick = Gewicht.

Höchstens 60 Minuten und zwei Blick-Runden. Ziel: mindestens 60 Bilder/s in Full HD, unter 6,5 GB Grafikspeicher (Etappe 1: 139 Bilder/s, 2,2 GB).

## Zuerst
1. Läuft gerade ein Unity-Prozess oder js Spiel (`pgrep -af 'Unity|motocross'`)? Dann warten, nichts davon beenden. Der Hub-Thread nutzt den Laptop auch.
2. Im eigenen Worktree `.claude/worktrees/unity-umstieg`: `git fetch origin claude/project-thread-muj0zo && git merge --no-edit origin/claude/project-thread-muj0zo`
3. `MotocrossBau.Bauen`, Fehler beheben, `MotocrossBau.Bilder`, alle Bilder ansehen.

Der Code ist fertig geschrieben und auf Typfehler geprüft, **lief aber noch nie in Unity**. Nur die Rechnung (Strecke, Fahrwerk, Bewuchs) ist mit dem Fahrtest geprüft.

## Nicht anfassen
- **Das Licht.** `Licht()` in `MotocrossBau.cs` ist wieder genau das Abendlicht aus Etappe 1, das gefällt j.
- **Die Sprungrechnung.** Der Fahrtest muss danach weiter „zu kurz 0, zu weit 0“ in der Zeile `VOLLGAS` zeigen. Sonst liegt es an der Änderung.

## Neu und zu prüfen, Wichtigstes zuerst
| Was | Wo | Darauf achten |
|---|---|---|
| **Ego-Kamera** (Taste C) | `Laufzeit/Helmsicht.cs`, `Fahrer.ego` | Bilder `ego-ebene`, `ego-sprung`, `ego-landung`, `ego-kurve`, `ego-wheelie`, `ego-whip`: Lenker, beide Hände und Kotflügel in jedem Bild. Arme ohne Löcher oder Knick, Schultern unsichtbar, Schatten des Fahrers noch da. Werte oben in der Datei |
| **Kameraeffekte** | dort, Regler „Kameraeffekte“ | Bei 60 % dezent, bei 0 % ganz ruhig. Bewegungsunschärfe darf Lenker und Hände nicht verwischen |
| **Whips** | `Fahrwerk.cs` (`WHIP`, `LEGEN`), Bild `whip` | Motorrad dreht sich um den Schwerpunkt, legt sich flach, kommt vor der Landung zurück, Arme folgen dem Lenker |
| **Neue Strecke**, 2,1 km, Hügel, 12 Sprünge, Schikane | `Strecke.cs` | Rampen sauber geformt, keine Löcher oder Stufen, Spurrillen laufen mit |
| **Wald, Gras, Felsen** | `Bewuchs.cs`, `Natur.cs`, `Editor/MotocrossNatur.cs` | Protokollzeilen `NATUR …`: Fichte rund 19 / 14 / 9 / 6 m, Felsen 1 bis 3 m. Im Westen Waldschneise, im Osten offene Wiese |
| **Fahrerlager** am Start | `Editor/MotocrossKulisse.cs` | Tribüne, Zelte, Turm, Fahnen: nichts schwebt, Flächen von beiden Seiten sichtbar. Wirkt es billig, lieber weniger davon |
| Boden mit Spurrillen, Banden, Reifenstapel | `Editor/MotocrossBau.cs` | Flackern in der Ferne: `_DecalMeshViewBias` |
| Reifen, Wind, Aufprall | `Basis/Ton/FahrKlang.cs` | mit dem Motor zusammen ausgewogen |

Das Abendlicht ist schwächer als der Mittagshimmel, auf den Wiese und Wald abgestimmt wurden: Wirken sie zu dunkel oder blass, die Farben der Stoffe ändern, nicht das Licht.

Bildrate zu niedrig: zuerst die LOD-Grenzen in `MotocrossNatur.Vorlagen`, dann Grasdichte und `detailObjectDistance`.

## Danach, wenn Zeit bleibt
1. Staubfahne nach Tempo und Untergrund, Dreck, der am Motorrad hängen bleibt.
2. Fahrer: Falten und Schmutz über Normalen, weichere Schultern und Knie. In der Ego-Sicht zählen Handschuhe und Ärmel am meisten.
3. Berge in der Ferne, damit der Horizont nicht leer ist.

## Fertig, wenn
- alle Bilder angesehen sind (die sechs Ego-Bilder, `whip`, `sprung`, `start`, die Foto-Punkte) und die sechs Ego-Bilder plus `whip` und `sprung` als JPG in `docs/bilder/unity/` liegen,
- `-fahrtest`, `-messen` und `-probe` laufen,
- alles samt neuer `.meta`-Dateien auf dem eigenen Zweig gepusht ist, mit ehrlicher Mängelliste, größte Wirkung zuerst. js laufender Ordner bleibt unberührt.
