# Unity-Spiele

Unity 6000.3.31f1, HDRP, Vulkan, linearer Farbraum. Ein Projekt für alle Spiele: `unity/GameCreationHub`. Plan: `docs/superpowers/specs/2026-12-24-unity-umstieg-design.md`.

| Spiel | Ordner | Bauen im Menü | Stand |
|---|---|---|---|
| Häuserkampf | `Assets/Spiele/haeuserkampf` | Häuserkampf → Straße neu bauen | sechs Missionen, neun Waffen, in Unity geprüft (72–81 Bilder/s) |
| Straßenrausch | `Assets/Spiele/strassenrausch` | Straßenrausch → Alles neu bauen | Einsätze s1–s3 mit Combos, Shooter und Schauplätze vom Häuserkampf, in Unity geprüft (69–72 Bilder/s) |
| Motocross | `Assets/Spiele/motocross` | Motocross → Strecke neu bauen | fahrbar, 2,1 km mit Wald, Fahrerlager, Zuschauern und Ego-Sicht (Etappe 2) |
| Pass 17 (Rallye) | `Assets/Spiele/rallye` | `Rallye.RallyeBau.Bauen` | drei Prüfungen, Cockpit, Beifahrer, in Unity geprüft (70–117 Bilder/s) |
| Falllinie (MTB) | `Assets/Spiele/falllinie` | `Falllinie.FalllinieBau.Bauen` | drei Abfahrten, in Unity geprüft (63–65 Bilder/s) |
| Nachtflut | `Assets/Spiele/nachtflut` | `NachtflutBau.Bauen` | drei Einsätze gegen Infizierte, in Unity geprüft (61–113 Bilder/s) |
| Schrott-Derby | `Assets/Spiele/schrott-derby` | `Derby.DerbyBau.Bauen` | Wellen, Boss, drei Kameras, in Unity geprüft (67 Bilder/s) |
| Sternensprung | `Assets/Spiele/sternensprung` | `Sternensprung.SternBau.Bauen` | vier Level, in Unity geprüft (140 Bilder/s) |
| Inselreiche | `Assets/Spiele/inselreiche` | Hub → Bauen (Bauplan) | Brettspiel für zwei Teams an einem Laptop, ganze Partie spielbar |
| Meridian | `Assets/Spiele/meridian` | Hub → Bauen (Bauplan) | Kampf um die Welt auf einem Globus, 2 bis 6 Spieler; in Unity geprüft (57 bis 75 Bilder/s, drei ganze Partien), Klang noch nicht angehört |

## Zum ersten Mal öffnen
1. Projekt in Unity öffnen (`Add project from disk`). Der erste Import dauert ein paar Minuten.
2. Im Menü das Spiel bauen (je etwa 1 Minute), die Szene aus `spiel.json` öffnen und Play drücken.

## Was wo liegt
- `Assets/Spiele/<slug>/spiel.json`: Titel, Kurztext, Genre, Szene, Bild. Dazu `bauen`, `programm` und `fotos`: die Methoden, die Szene, Linux-Programm und Bilder erzeugen (`-executeMethod`), und `start`: das fertige Programm, ab `unity/GameCreationHub`. Mehrere Szenen stehen in `szenen` (`id`, `szene`, `nur` = Dateien, die nur diese Szene betreffen), in `quellen` die Dateien und Ordner außerhalb von `Editor/`, die beim Bau in die Szene eingehen (Streckenverlauf, Level, Maße von Modellen). Pfade ab Spielordner, Daten mit `Assets/Daten/…` ab Projektordner. JSON, auf das die Szene nur verweist (Waffen, Missionstexte), gehört nicht hinein. Der Hub baut damit nur die veralteten Szenen (`-hubSzenen a,b`, im Bau-Skript `HubSzenenBau.Gewaehlt(id)`; `-hubSzene a` wählt die Szene im Prüflauf, `HubPruefung.Szene`).
- `Assets/Daten/<slug>/`: Straßen, Missionen, Gegner und Inseln als JSON. Das ist die Quelle, direkt ändern; `node tests/unity.mjs` prüft sie.
- `Assets/Spiele/<slug>/Editor` baut die Szene, `Laufzeit` läuft im Spiel. Die `.unity`-Szenen werden erzeugt und liegen nicht im Repo.
- `Assets/Basis/`: gemeinsam für alle Spiele. `Stimmung.cs` (Licht, Himmel, Nebel, Nachbearbeitung), `Stoffe.cs` (Materialien, auch aus `assets/library`), `Netz.cs` und `Form.cs` (Netze aus Code), `Glb.cs` (GLB lesen), `Fotograf.cs`, Rauch und Feuer.
- `Assets/Basis/Repertoire/`: Bibliothek für alle Spiele (Materialien, Modelle, Pflanzen, Himmel, Aufkleber). Im Code `"rep:<id>"`, der Hub lädt fehlende Dateien vor dem Bau. Wer ohne Hub baut, ruft vorher `node tools/unity/repertoire.mjs laden --spiel <slug>` auf. Alles auf Bildern: `-executeMethod Basis.Repertoire.Schaukasten.Bilder -fotos <ordner> [-nur <ids|gruppe|art>]` (ohne `-nographics` und `-quit`).
- `Assets/Erzeugt/`: Ergebnis der Bau-Skripte, nicht im Repo. Nie von Hand ändern, der nächste Bau überschreibt es.
- `unity/werkzeuge/`: `cc0-laden.mjs` (fremde CC0-Dateien nachladen), `texturen.py`, `motocross-texturen.py`, `motocross-boden.py` (Spurrillen, Waldhügel), `boxenmatte.py` (Gummimatte unter dem Bike in der Werkstatt), `werkstatt-bilder.py` (Bilder der Bikes auf den Werkstatt-Karten, nach jeder Änderung an den Bikes neu), `outfit-bilder.py` (Bilder der Outfits, nach Änderungen an Fahrer oder Outfits neu), `../GameCreationHub/Assets/Spiele/motocross/Modellbau~/` (die fünf Bikes samt Tuning-Teilen: `teile.py` Formen, `dekor.py` Bilder, `bauen.py` → `Bike/bike.glb` in drei Stufen (nah, mittel, fern), `federn.py` rechnet nach, ob die Räder ganz eingefedert frei laufen, `schau.py` Vorschau, auch bewegt und dreckig: `schau.py donner vorn gabel=.2 daempfer=.2 lenk=25 zug=1 gas=1 dreck=1`, mit `RUECK=1` leuchten falsch herum liegende Flächen rosa; `vorlagen_lesen.py` und `vorlagen.py` machen aus den CC-BY-Modellen die Baugruppen in `vorlagen/*.npz`, `backen.py` überträgt dabei die Feinheiten der Motoren in Bilder `bike_motor_*`, nur bei neuer Auswahl nötig; Farben und Glanz stehen in `Bike/stoffe.json` und brauchen keinen neuen Modellbau), `motorrad-zerlegen.py` (früheres Motorrad, Vorlage in `motorrad-quelle/`), ebendort `fahrer.py` (Fahrer: Körper, Tuch, Stiefel, Bilder → `CCBY/fahrer.glb`; nur nach Änderungen an Körperbau, Grundhaltung oder Muster, Vorschau `fahrer_schau.py`), `fahrertest` (Haltung des Fahrers ohne Unity: `dotnet run -c Release --project unity/werkzeuge/fahrertest lauf heide|grube|wald`), `kameratest` (beide Kameras ohne Unity: Motorrad und Landepunkt im Bild, Drehraten, 60 gegen 144 Bilder; `-- kurve` zeigt den Verlauf der längsten Sprünge). Quellen aller fremden Dateien: `CREDITS.md`.

## Motocross
| | Tastatur | Gamepad |
|---|---|---|
| Gas / Bremse | W / S | RT / LT |
| Lenken, in der Luft Whip | A / D | linker Stick |
| In der Luft Nase hoch / runter | W / S | rechter Stick |
| Gewicht verlagern | Umschalt (hinten), Q / F | rechter Stick, auch seitlich |
| Handbremse | Leertaste | – |
| Trick (in der Luft halten) · Scrub | E · G | A · X |
| Zurücksetzen · Neustart | R · N oder Rücktaste | B · Back |
| Ego-Sicht · Regler · Pause | C · F2 · Esc | Y · – · Start |
| Menü: wählen · bestätigen · zurück | Pfeile · Enter · Esc | Steuerkreuz · A · B |

**Karriere:** Events, Stufen und Texte stehen in `Laufzeit/Kampagne.cs`, Punkte und Sterne in `Wertung.cs`, die Regeln der Modi (Rennen, K.O., Sturmfront, Geist) in `Rennen.cs`. Nach Änderungen `dotnet run -c Release --project unity/werkzeuge/mxtest`, es muss „ALLES GRÜN“ melden. Bild und Ablauf: `Motocross.cs` (Ablauf), `Kameramann.cs`, `Anzeige.cs`, `Menue.cs`, `MotocrossPruefung.cs`. Jede Strecke hat eine eigene Szene. Fehlt sie im Programm, ist das Event sichtbar gesperrt.

Startschalter ohne Menü: `-event gipfel|grube|lawine|ko|wald|geist`, `-stufe 0` bis `2`, `-strecke heide|grube|wald` (alle auch mit `-messen`, `-fotos`, `-vorfuehren`). `-menue <bild.png>` macht Bilder aller Menüseiten.

**Bildrate:** `motocross -event gipfel -messen m.txt` fährt eine Runde in 2560 × 1440 und schreibt daneben `m-teile.txt`: Prozessor nach Abschnitten, längste Bilder mit Streckenmeter, Zähler, Grafikspeicher. `-reihe` misst dieselbe Stelle immer wieder und lässt je ein Teil weg (etwa 3 Minuten, zeigt, was wie viel kostet). Dazu `-ohne ssgi,ssr,schatten,gras,nebel,gegner`, `-guete schoen|ausgewogen|schnell` (fest statt geregelt; `schoen` rechnet volle 1920 × 1080 und passt zum Vergleich mit alten Messungen), `-bild 1920x1080`, `-dauer <s>`, `-ab <s>`. `schattentakt` und `kleinschatten` schalten je eine Ersparnis ab, dort wird es also langsamer. Alle Namen: `MotocrossAbschalten.cs`. Zeit je HDRP-Durchgang nur im Programm mit Profil: `-executeMethod MotocrossBau.Programm -mitprofil` → `Build/motocross-profil/`. Die Regelung selbst steht in `Laufzeit/Guete.cs`. Hänger beim ersten Anblick: einmal je Strecke im Programm mit Profil `-psospur <ordner>` dazuschreiben und die Datei nach den Ordner `Pso` unter `Resources` von Motocross legen (`Laufzeit/PsoVorrat.cs`).

`Strecke.cs` plant Strecke und Gelände: Jeder Sprung wird so berechnet, dass man mit vollem Gas im Landehang ankommt, gebremst wird nur für Kurven. `Fahrwerk.cs` rechnet in festen 1/60-s-Schritten, Werte und Verfahren stammen aus dem früheren Browser-Spiel. `Fahrtest.cs` lässt einen sauberen Bot, vier Vollgas-Fahrer, Whips und zwölf ungenaue Fahrer laufen und schreibt Rundenzeit, Stürze und Landestellen auf. Nach jeder Änderung an Strecke oder Fahrwerk laufen lassen, geht auch ohne Unity: `dotnet run -c Release --project unity/werkzeuge/fahrtest`. In der Zeile `VOLLGAS` müssen „zu kurz“ und „zu weit“ 0 sein.

`Helmsicht.cs` ist die Ego-Kamera: Augenpunkt fest am Motorrad, damit Lenker, Hände und Kotflügel immer im Bild sind. Wackeln und Unschärfe hängen am Regler „Kameraeffekte“ (0 = aus).

## Häuserkampf
`Assets/Basis/Kampf` ist die gemeinsame Grundlage aller Ego-Shooter: `Vertrag.cs` (wer was voneinander weiß), `Spieler` (Bewegung, Klang der Welt), `Einsatz` (Ziele, Wertung, Spielstand, Waffenschrank, Ablauf), `Anzeige` (HUD und Menüs, eigene Zeichenschicht über IMGUI). Ein Spiel leitet von `Spielablauf` ab und nennt seine Kampagne, siehe `Haeuserkampf.cs`.

Neue Mission: Klasse wie `Laufzeit/Mission1.cs` (`Aufbau`, `Phase`, `Schritt`) und eine Zeile in `Haeuserkampf.Beschreibe`. Texte, Ziele und Sollwerte kommen aus `Daten/haeuserkampf/missionen.json`.

Jede Mission ist eine Szene (auch in `Strasse.Missionen` eintragen). `szenen` steht hier bewusst nicht in `spiel.json`: Nur M2 zu bauen dauerte gemessen 124 s statt 144 s für alle sechs, das Programm wuchs dabei von 1,99 auf 2,36 GB. Von Hand geht es mit `-hubSzenen m2`. Ein voller Bau legt gleiche Häuser und Autos einmal in `Erzeugt/Netze.asset` ab. Werden nur einzelne Missionen gebaut, bekommt jede alles in ihre eigene Datei, damit die übrigen heil bleiben; `Netze_Bauart.json` sorgt dafür, dass die Häuser dabei gleich aussehen. Straßenrausch macht es genauso (`Netze_Rausch`), auch ohne `szenen`: S2 allein 83 s statt 99 s für alle drei, dafür 274 MB mehr.

Startschalter: `-mission 1`, `-stufe 0` bis `2`. Ego-Bilder: `-fotos <ordner> -nur menue,huefte,visier,gegner,gefecht,menschen,ergebnis` (im Fenster, nur dann ist die Anzeige mit drauf).

**Menschen:** Liegt `Assets/Daten/haeuserkampf/menschen.json` am Spiel (`KampfDaten.menschen`), hat jeder Gegner Name, Alter und einen Satz, gibt auf, liegt verwundet da und lässt sich verbinden. Statt Punkten stehen am Ende Namen. Die Fäden laufen in `Basis/Kampf/Einsatz/Gewissen.cs` zusammen (Nachhall, Zittern, Farbe, Handy, Nachruf). Ohne die Datei (Straßenrausch, Nachtflut) bleibt alles wie vorher. Waffenwucht: `Laufzeit/Wucht/`, `WaffenKlang.hart`.

## Inselreiche
Regeln, Aufbau und Look: `docs/superpowers/specs/2026-12-24-inselreiche-design.md`. Alle Zahlen stehen in `Skripte/Regeln/Typen.cs` (Klasse `Zahlen`).
- Regeln geändert? `dotnet run -c Release --project unity/werkzeuge/inselreiche-test` spielt 3000 Partien Computer gegen Computer. Es muss „GRÜN“ melden, die Mitte soll bei 7 bis 11 Runden liegen.
- Bilderprobe des fertigen Programms: `-inselProbe <Ordner>`, Auswahl mit `-inselNur titel,spiel,wetter,nah,bauen,kampf,drache,auftritt,ende`. Bildraten und Fehler stehen in `bericht.txt`.
- Klänge und Wetterbilder rechnen `unity/werkzeuge/inselreiche-klang.py` und `inselreiche-wetter.py`.

## Meridian
Regeln, Aufbau und Look: `docs/superpowers/specs/2026-12-26-meridian-design.md`, wer was voneinander weiß: `…-meridian-schnittstellen.md`. Alle Zahlen stehen in `Skripte/Regeln/Typen.cs` (Klasse `Zahlen`).
| Geändert | Probe ohne Unity (`unity/werkzeuge/…`) | Gut, wenn |
|---|---|---|
| Regeln, Computergegner | `dotnet run -c Release --project meridiantest` (Tausende Partien) | „GRÜN“ |
| Ablauf, Erde, Kamera, Armeen | `dotnet run -c Release --project meridiantest-lauf`: spielt ganze Partien mit dem echten Code in einem nachgebauten Unity, auch mit blindem Klicken, Speichern und Zurücknehmen (etwa 1 Minute; `-- partien` oder `-- affe` nur eine Hälfte) | „ALLES GUT“ |
| Würfel, Schlacht | `dotnet run -c Release --project meridiantest-wurf` | „ALLES GUT“ |
| Anzeigen | `node meridiantest-ui/bilder.cjs <Ordner> --jpg`: Bilder aller Seiten, meldet abgeschnittene und überlappende Texte | keine Meldung |

- Bilder des ganzen Spiels ohne Unity (braucht `pip install bpy`): die drei Aufrufe oben in `meridiantest-lauf/szene.py`.
- Bilderprobe des fertigen Programms: `-meridianProbe <Ordner>`, Auswahl mit `-meridianNur titel,auftritt,spiel,nah,karte,angriff,kampf,welt,ende,partie`. Bildraten und Fehler stehen in `bericht.txt`.
- Figuren und Geräte: `Assets/Spiele/meridian/Modellbau~/` (`figuren.py`, Vorschau `schau.py`, läuft im Hub). Erde, Klänge und Bilder der Anzeigen rechnen die Skripte in `unity/werkzeuge/meridian/` neu.

## Ohne Fenster (Unity = Pfad zum Editor, in `unity/GameCreationHub`)
| Zweck | Häuserkampf | Motocross |
|---|---|---|
| Szene bauen | `Unity -batchmode -quit -force-vulkan -projectPath . -executeMethod Strasse.Bauen [-einsatz m2]` (ohne `-einsatz` alle sechs Missionen) | `… MotocrossBau.Bauen` |
| Nur Licht und Materialien | `… Strasse.NurLicht` | – |
| Bilder 1920 × 1080 (ohne `-quit`) | `… Strasse.Bilder -fotos <ordner> [-nur start,mitte]` | `… MotocrossBau.Bilder -fotos <ordner> [-nur sprung,nah]` |
| Programm bauen | `… Strasse.Programm` → `Build/Haeuserkampf/` | `… MotocrossBau.Programm` → `Build/motocross/` |
| Prüfen | `Haeuserkampf -probe <bild.png>` (mit Fenster): Tasten, ganze Mission 1 mit Testspieler, Zwischenstand; mit `-mission <n>` ein anderer Einsatz; Prüfzeilen in `<bild>.txt` | `motocross -batchmode -nographics -fahrtest <datei>`, `motocross -probe <bild.png>` (Tasten, Gamepad, Menü, ein ganzes Event, K.O., Geist, Sturmfront; Befund in `<bild>.txt`) |
| Bildrate messen | `Haeuserkampf -messen <datei>` | `motocross -messen <datei>` |

Auf dem Laptop rechnet die NVIDIA-Karte nur mit `__NV_PRIME_RENDER_OFFLOAD=1 __VK_LAYER_NV_optimus=NVIDIA_only` davor.

## Prüfen ganz ohne Unity
`dotnet run -c Release --project unity/werkzeuge/<name>` rechnet mit denselben Dateien wie das Spiel:

| Name | Prüft |
|---|---|
| `fahrtest` | Motocross: Sprünge, Whips, Tastatur; Abschnitt `RAD` (`-- rad`): Federweg bei Landungen, Whoops, Bremsen, Rillen, Drift, Motoren, Rechenzeit, Runden mit Relief am Controller; Abschnitt `GEFÜHL` (`-- gefuehl`): Whip und Scrub aus Gewicht und Schwung, Sprungweiten, Kurventempo in der Rille, Bremswellen, Kupplung, Vibration; Abschnitt `MOMENTE` (`-- momente`, 1 min): Abdruck, Scrub, Zeitpunkt, Rundenzeit treffsicher gegen faul; Abschnitt `WERKSTATT` (`-- werkstatt [bike]`, 1–2 min, läuft nur einzeln): Zeiten der Umbau-Pakete auf allen Strecken und Enduro-Wegen, Stürze an der Tastatur, Vollgas-Sprünge mit jedem Bike, dazu `SPÜRBAR` (`-- spuerbar`): was jedes Teil bringt und kostet (`-- werkstatt donner teile` = Zeiten je Teil, `… furie enduro` = nur die Enduro-Wege); Abschnitt `BIKES` (`-- bikes`, 2 min, nur einzeln): Beschleunigung, Spitze, Bremsweg, Kurve, Luft und Motor je Bike gegen echte Verhältnisse, dann jeder Sprung mit allen fünf Bikes an Tastatur und Controller; Abschnitt `ECHT` (`-- echt`): Vorderrad, Heck und Seitenhang am Controller auf festem, losem und nassem Boden; Abschnitt `FELD`: Rennen gegen fünf Gegner je Strecke und Stufe (`-- feld [heide]` nur dieser Teil, `-- alles grube` bzw. `wald` = Fahrtest auf einer anderen Strecke) |
| `mxtest` | Motocross: Karriere, Wertung, Freischaltung und alle Modi; dazu ganze Abläufe mit dem echten `Motocross.cs` auf einer nachgebauten Unity-Bühne (Menü, Szenenwechsel, Pause, Neustart, Schalter, kaputter Spielstand). **Am schnellsten alles:** `node unity/werkzeuge/mxtest/alle.mjs` (baut einmal, vier Teile gleichzeitig; `--vergleich` zählt am Stück nach). Einzeln: `-- teil 1/4`, `-- liste` und `-- <Name>` für ein Stück. `-- spass [grube,ko] [rookie]` misst, wie schwer jedes Event für verschieden gute Fahrer ist. `-- bilder <ordner> [1280x720 oder werkstatt]` schreibt jede Seite (Menüs, Laden, Fahrt) auf, `mxtest/malen.py <ordner> <ziel> [--grund bild] [namen, * erlaubt]` macht daraus Bilder ohne Unity |
| `stiltest` | Stile: Wechsel zu Retro und zurück, jede Fläche bekommt genau ihr Original |
| `rallyetest` | Rallye: Bots und Tastatur-Fahrer auf allen drei Prüfungen |
| `mtbtest` | MTB: Linie, Sprünge, Pumpen, Bremsen |
| `kampftest` | Ego-Shooter: Verhalten der Gegner, Mission 1 gegen einen Bot; mit `-- alles` auch m2–m6, Straßenrausch und Combos |
| `autolack` | Häuserkampf: malt Lack, Schmutz, Räder und KORDON-Beklebung der Autos (`python3 malen.py`) |
| `nachttest` | Nachtflut: Horde und drei Einsätze mit Bots |
| `derbytest` | Schrott-Derby: Fahrgefühl, Bot-Gefechte, Boss, Regler am Anschlag, Klang |
| `publikumtest` | Publikum: 67 eingebackene Haltungen je Figur (Knochenlängen, Füße, Hände, kein Zucken) |
| `sterntest` | Sternensprung: Sprünge, Sterne, Plattformen, Kamera, Bot in allen Leveln |
| `klangtest` | Alle Klänge: schreibt je Situation eine WAV, misst Lautheit, Übersteuern, Knackser, Zündfrequenz und Rechenzeit (`-- [Filter] -o <ordner>`); `python3 bilder.py <ordner>` malt Wellenform und Spektrogramm |

Im Programm: `rallye -strecke 0|1|2` mit `-probe`, `-fotos`, `-messen`, `-rallyetest`; `falllinie` mit denselben Schaltern und `-mtbtest`.

### C# übersetzen
`node unity/werkzeuge/uebersetzen/pruefe.mjs` übersetzt alle C#-Dateien wie Unity: fünf Assemblies für den Editor, zwei für das fertige Programm. Vor jedem Push laufen lassen, ein C#-Fehler sperrt alle Spiele. Fehler stehen als `Datei:Zeile` da, Ende mit 0 heißt alles übersetzt, sonst 1 (auch wenn der Compiler gar nichts liefert).

- Braucht `git`, Node und das .NET-SDK 8, kein Unity. Beim ersten Mal holt es die öffentlichen Unity-Quellen (rund 220 MB, etwa 1 Minute) nach `~/.cache/game-creation-hub/uebersetzen` (anderer Ort: `UEBERSETZEN_SPEICHER`), danach dauert es etwa 10 Sekunden. Davon kommt nie etwas ins Repo.
- `--wurzel <Repo>` prüft einen anderen Arbeitsordner, `--alle` zeigt mehr als 40 Fehler. Nach dem Beheben noch einmal laufen lassen: Solange Deklarationen falsch sind, prüft der Compiler keine Methodenrümpfe.
- Neue Unity-, HDRP- oder InputSystem-Version: Commits in `verweise.mjs` nachziehen, bis dahin bricht das Werkzeug ab. Nicht enthalten sind die Editor-Teile von HDRP (`UnityEditor.Rendering.*`). Shader, Szenen und Importe prüft nur Unity.

## Klang
Alles wird gerechnet, es gibt kaum Tondateien. Gemeinsames Lautstärke-Ziel in `Assets/Basis/Ton/Lautheit.cs` (LUFS am Ohr: eigener Schuss −11, Motor bei Vollgas −13, Nachladen −21, Musik −23, Schritte −26, Umgebung −29). Neue Clips mit `Lautheit.Bringe(…)` abschließen statt nur auf eine Spitze zu ziehen. `Endstufe` hängt sich in jedem Spiel selbst an den AudioListener und verhindert, dass die Summe übersteuert. Nach Änderungen `klangtest` laufen lassen, er muss „GRÜN“ melden.

## Stile
`Assets/Basis/Stil`: Taste T schaltet Realistisch, Retro, Comic und Neon um. Ein Spiel bekommt sie mit einer Zeile beim Szenenbau (`StilBau.Baue(welt, kamera, "slug", "realistisch", "retro")`). Zur Laufzeit Erzeugtes mit `Stil.Schalter.Melde(objekt)` anmelden, Zeichnen ohne Renderer über `Stil.Schalter.Stoff(material)`.
