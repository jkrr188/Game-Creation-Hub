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

## Zweite Ladung (Helfer, 24.12. nachmittags), ebenfalls nie in Unity gelaufen
| Was | Wo | Darauf achten |
|---|---|---|
| **Fahrer** neu: durchgehende Haut mit Knochen, Federn statt Starre | `Laufzeit/Fahrer.cs`, `Editor/MotocrossFahrer.cs` | Sitzt er auf dem Motorrad (auf einem Hub-Prüfbild fehlte er)? Trick und Sturz ansehen. Beim großen Whip füllt der linke Arm viel vom Ego-Bild, notfalls Schulter weiter weg |
| **Staub und Brocken**, eigener Shader | `Basis/Shader/Staub.shader`, `Laufzeit/Dreck.cs`, `Editor/MotocrossDreck.cs` | Übersetzt der Shader? Sonst steht „DRECK Shader“ im Protokoll und der alte Staub kommt. Helligkeit: `_Glut`, `_Dichte` |
| **Berge** am Horizont | `Editor/MotocrossFerne.cs` | Helligkeit passend zum Abendhimmel, keine Kante zum Wald |
| **279 Zuschauer**, Gitter, Posten | `Laufzeit/Zuschauer.cs`, `Editor/MotocrossZuschauer.cs` | Sichtbar auch im fertigen Programm (Instancing), Jubel bei Sprüngen, Bildrate |
| **Klang**: Knallen beim Whip, Wind, Wald, Publikum | `Basis/Ton/`, `Laufzeit/Umgebungsklang.cs` | Kein Knacksen, Audiolast klein |
| **Tastatur-Lenkung** | `Fahrwerk.cs` | Abschnitt `TASTATUR` im Fahrtest: fünf der sechs Fahrweisen höchstens 1 Sturz |

Schon behoben: Fotos blieben an der Startlinie, Startbogen-Schrift war gespiegelt, Reifenstapel waren ein einziges Riesennetz, Gamepad rüttelte in der Pause, Tastenhinweise abgeschnitten.

Bei zu niedriger Bildrate zusätzlich: `detailObjectDistance` 65 → 40, dann Schatten der Zuschauer aus. Lücken in den Spurrillen: `heightmapPixelError` 2 → 1.

## Fertig, wenn
- alle Bilder angesehen sind (die sechs Ego-Bilder, `whip`, `sprung`, `start`, die Foto-Punkte) und die sechs Ego-Bilder plus `whip` und `sprung` als JPG in `docs/bilder/unity/` liegen,
- `-fahrtest`, `-messen` und `-probe` laufen,
- alles samt neuer `.meta`-Dateien auf dem eigenen Zweig gepusht ist, mit ehrlicher Mängelliste, größte Wirkung zuerst. js laufender Ordner bleibt unberührt.
