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
GameObject Mauer(string name, Vector3 von, Vector3 bis, Func<float,float> hoehe, float dicke, Material material, float bruch=0.12f, int keim=1, Transform eltern=null)   // gebrochene Krone, Textur läuft durch
Material BodenGemisch(string name, float breite, float laenge, Func<float,float,Color> anteile, params BodenLage[] lagen)   // 2–4 Lagen, anteile: r = 2., g = 3., b = 4. Lage; für Boden() mit denselben Maßen
new BodenLage(string ordner, float kachelMeter, Color? toenung=null, float glaette=0.8f, float normalStaerke=1)
GameObject[] Sorten(string ordner, float weite=60, float stamm=0, bool fest=false, Color? toenung=null, float glaette=0.6f, int maxDreiecke=0)   // Pflanzen, Bäume, Felsen als Vorlagen mit Detailstufen; auch eine einzelne .fbx
GameObject Setze(string name, GameObject sorte, Vector3 fuss, float drehung=0, float groesse=1, Transform eltern=null, Quaternion? lage=null)
GameObject Lege(string name, GameObject sorte, float x, float z, Func<float,float,float> hoehe, float drehung=0, float groesse=1, float tiefer=0.08f, Transform eltern=null)   // Langes (Stamm, Balken): folgt der Bodenform, schwebt nicht
Transform Streuen(string name, GameObject[] sorten, Vector2 mitte, Vector2 groesse, float abstand, Func<float,float,float> hoehe=null, Func<float,float,float> wo=null, float klein=0.8f, float gross=1.2f, float tiefer=0, float anlehnen=0, bool schatten=true, int keim=1)   // wo(x,z) = Wahrscheinlichkeit 0–1
Transform Gras(string name, Vector2 mitte, Vector2 groesse, Material material, Func<float,float,float> hoehe=null, Func<float,float,bool> wo=null, float dichte=9, float halmHoehe=0.28f, int keim=1)
Transform Gruppe(string name, Transform eltern=null)   Mesh Netz(string name, Mesh netz)   GameObject Fest(GameObject go)
```

Schon im Projekt (CC0, ohne Laden), für `Sorten`: `Assets/Spiele/motocross/Material/Modelle/` mit `fichten/fichte_a.fbx`, `fichte_b.fbx` (14–19 m), `fichte_jung_a.fbx`, `fichte_jung_c.fbx`, `farn`, `gras_wiese`, `gras_hoch`, `loewenzahn`, `felsen_moos_grau`, `felsen_moos_braun` (1–2 m), `felswand`, `baumstamm_tot`, `baumstumpf`; für `BodenLage`: `…/Material/Boden/` mit `wiese`, `waldboden_nadeln`, `lehm_fest`, `lehm_locker` (2 m), `schotter` (3 m); Abendhimmel `Assets/Basis/CC0/belfast_sunset_puresky/belfast_sunset_puresky.hdr` (`hdriDrehung = 37.7f - Sonnenrichtung`, `hdriLux` etwa 5000).

## Im Spiel: `using Basis.Hub;`
- `HubWerte.Zahl("tempo", 4.6f)`, `.An(…)`, `.Ganz(…)`, `.Text(…)`: Regler lesen, jedes Mal neu (sie ändern sich live), oder auf `HubWerte.Geaendert` hören.
- `HubEingabe`: `Bewegung`, `Blick` (Grad in diesem Bild), `SpringenGedrueckt/Gehalten`, `RennenGehalten`, `AktionGedrueckt/Gehalten`, `FeuerGedrueckt/Gehalten`, `PauseGedrueckt`, `NeustartGedrueckt`. Tastatur, Maus und Gamepad.
- `HubPruefung.Aktiv` / `HubPruefung.Beginn`: Bei der Prüfung läuft das Spiel allein. Dann Menü überspringen und selbst spielen (`HubEingabe.Ersatz` setzt künstliche Eingaben), sonst zeigen die Bilder nur das Menü.

## So wird es gut
- Echte Modelle (`suchen`/`holen`) für alles, was man aus der Nähe sieht. Quader nur für Mauern, Wände und Böden.
- Licht zuerst: tiefe Sonne von der Seite, klare Schatten, Nebel für die Tiefe, eine Lichtquelle als Blickfang.
- Kachelmaß stimmt mit echten Größen, Flächen über 10 m brauchen Abwechslung (zweites Material, Kies, Gras, Schmutz am Rand).
- Bruchstein (`steinmauer`) nur auf Mauern. Säulen, Stufen und Platten brauchen glatten Werkstein, sonst wirken sie tapeziert.
- Bäume Richtung Sonne weglassen: Bei tiefer Sonne wirft eine Fichte 60 m Schatten und der Ort wird dunkel.
- Dinge sitzen im Boden (5 bis 30 % versenkt), sind verschieden gedreht und stehen in Gruppen.
- Leistung auf der RTX 4060 Laptop: 60 Bilder bei 1080p, höchstens etwa 2 Millionen sichtbare Dreiecke, wenige Lampen mit Schatten, Texturen meist 2k. HDRP hat unter Linux kein Raytracing.
