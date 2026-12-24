# Unity-Spiele bauen (für den Hub-Claude)

Unity 6.3 LTS, HDRP 17.3, Linux/Vulkan, alte Eingabe (Input Manager) aktiv. Ein Projekt für alle Spiele: `unity/GameCreationHub/`. Meter, X = Ost, Y = oben, Z = Nord.

## Ordner eines Spiels: `Assets/Spiele/<slug>/`
| Datei | Zweck |
|---|---|
| `spiel.json` | `title`, `pitch` (Ziel in einem Satz), `genre`, `szene`, `bild`, `tasten: [["W A S D","Laufen"]]` |
| `werte.json` | `regler: [{ key, group, label, min, max, step, unit, hint, wert }]`, 6–12 Stück in 2–4 Gruppen |
| `Editor/Bauplan.cs` | statische Methode mit `[HubSzene("<slug>")]`, baut die ganze Szene |
| `Skripte/` | Spiel-Code, Namensraum `Spiele.<Name>` |
| `Texturen/<name>/`, `CC0/<id>/` | Material-Ordner und geladene Modelle |
| `Erzeugt/` | Szene, Materialien, Netze. Schreibt nur der Bauplan, nicht im Repo |

Alle Spiele landen in einem gemeinsamen Programm-Teil: Ein C#-Fehler in einem Spiel sperrt alle.

## Werkzeug: `node tools/unity/hub.mjs …`
- `kompilieren` zeigt C#-Fehler mit Datei und Zeile (schnellster Test, immer zuerst).
- `szene <slug>` baut nur die Szene. `fotos <slug>` baut alles, startet das Spiel, macht Bilder (`start`, `spiel`, `mitte`, `foto-…`), misst die Bildrate und zeigt Fehler.
- `suchen modell|material|himmel <englische Wörter>` und `holen <id> <slug> [1k|2k|4k]`: CC0 von Poly Haven nach `CC0/<id>/`, die Zeile in `CREDITS.md` schreibt das Werkzeug.
- `material [wort]` listet die eingebauten Materialien, `material <id> <slug>` kopiert eins nach `Texturen/<id>/`.

## Szene bauen: `using Basis.Hub.Editor; using static Basis.Hub.Editor.HubSzenenBau;`
„fuss“ ist immer die Mitte der Unterseite. Quelle mit allen Erklärungen: `Assets/Basis/Hub/Editor/HubSzenenBau.cs`, Beispiel: der `Bauplan.cs` jedes neuen Spiels.
```csharp
Light Sonne(float hoehe=14, float richtung=235, float lux=100000, float kelvin=5800)
Light Lampe(string name, Vector3 ort, float lumen=1500, float kelvin=2700, float reichweite=10, bool schatten=false)
Volume Himmel(HimmelWerte w=null)   // Himmel, Nebel, Belichtung, Farblook, SSGI/SSR; hdri = "CC0/<id>/<id>.hdr" für einen Foto-Himmel
ReflectionProbe Reflexionssonde(string name, Vector3 mitte, Vector3 groesse)
Camera Kamera(Vector3 ort, Vector3 blickAuf, float blickwinkel=60, Transform eltern=null)
FotoPunkt FotoPunkt(string titel, Vector3 ort, Vector3 blickAuf, float blickwinkel=0)   // Prüfbild von hier, 3 bis 6 je Spiel
GameObject Modell(string name, string ordner, Vector3 fuss, float drehung=0, float groesse=1, Transform eltern=null, bool fest=true)   // "CC0/<id>"
Material Material(string name, string ordner, float kachelMeter=2, float glaette=1, float normalStaerke=1, float metall=0, Color? toenung=null, float tiefeCm=0)
Material Farbe(string name, Color farbe, float glaette=0.35f, float metall=0, float leuchten=0)
Material GrasMaterial(string name, Color unten, Color oben)
GameObject Boden(string name, float breite, float laenge, Material material, Func<float,float,float> hoehe=null, float raster=1)
GameObject Quader(string name, Vector3 fuss, Vector3 groesse, Material material, float drehung=0, float fase=0.02f, Transform eltern=null, bool fest=true)
GameObject Zylinder(string name, Vector3 fuss, float radius, float hoehe, Material material, float radiusOben=-1, int seiten=28, Transform eltern=null, bool fest=true)
GameObject Fels(string name, Vector3 fuss, Vector3 groesse, Material material, int keim=1, float drehung=0, Transform eltern=null, bool fest=true)
Transform Gras(string name, Vector2 mitte, Vector2 groesse, Material material, Func<float,float,float> hoehe=null, Func<float,float,bool> wo=null, float dichte=9, float halmHoehe=0.28f, int keim=1)
Transform Gruppe(string name, Transform eltern=null)   Mesh Netz(string name, Mesh netz)   GameObject Fest(GameObject go)
```

## Im Spiel: `using Basis.Hub;`
- `HubWerte.Zahl("tempo", 4.6f)`, `.An(…)`, `.Ganz(…)`, `.Text(…)`: Regler lesen, jedes Mal neu (sie ändern sich live), oder auf `HubWerte.Geaendert` hören.
- `HubEingabe`: `Bewegung`, `Blick` (Grad in diesem Bild), `SpringenGedrueckt/Gehalten`, `RennenGehalten`, `AktionGedrueckt/Gehalten`, `FeuerGedrueckt/Gehalten`, `PauseGedrueckt`, `NeustartGedrueckt`. Tastatur, Maus und Gamepad.
- `HubPruefung.Aktiv` / `HubPruefung.Beginn`: Bei der Prüfung läuft das Spiel allein. Dann Menü überspringen und selbst spielen (`HubEingabe.Ersatz` setzt künstliche Eingaben), sonst zeigen die Bilder nur das Menü.

## So wird es gut
- Echte Modelle (`suchen`/`holen`) für alles, was man aus der Nähe sieht. Quader nur für Mauern, Wände und Böden.
- Licht zuerst: tiefe Sonne von der Seite, klare Schatten, Nebel für die Tiefe, eine Lichtquelle als Blickfang.
- Kachelmaß stimmt mit echten Größen, Flächen über 10 m brauchen Abwechslung (zweites Material, Kies, Gras, Schmutz am Rand).
- Dinge sitzen im Boden (5 bis 30 % versenkt), sind verschieden gedreht und stehen in Gruppen.
- Leistung auf der RTX 4060 Laptop: 60 Bilder bei 1080p, höchstens etwa 2 Millionen sichtbare Dreiecke, wenige Lampen mit Schatten, Texturen meist 2k. HDRP hat unter Linux kein Raytracing.
