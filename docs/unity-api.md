# Unity-Spiele bauen (für den Hub-Claude)

Unity 6.3 LTS, HDRP 17.3, Linux/Vulkan, alte Eingabe (Input Manager) aktiv. Ein Projekt für alle Spiele: `unity/GameCreationHub/`. Meter, X = Ost, Y = oben, Z = Nord.

## Ordner eines Spiels: `Assets/Spiele/<slug>/`
| Datei | Zweck |
|---|---|
| `spiel.json` | `title`, `pitch` (Ziel in einem Satz), `genre`, `szene`, `bild`, `tasten: [["W A S D","Laufen"]]` |
| `werte.json` | `regler: [{ key, group, label, min, max, step, unit, hint, wert }]`, 6–12 Stück in 2–4 Gruppen |
| `welt.json` | freiwillig: Änderungen an Licht und Dingen ohne Bau, siehe unten |
| `Editor/Bauplan.cs` | statische Methode mit `[HubSzene("<slug>")]`, baut die ganze Szene |
| `Skripte/` | Spiel-Code, Namensraum `Spiele.<Name>` |
| `Texturen/<name>/`, `CC0/<id>/` | nur Eigenes, das es im Repertoire nicht gibt |
| `Erzeugt/` | Szene, Materialien, Netze. Schreibt nur der Bauplan, nicht im Repo |

Alle Spiele landen in einem gemeinsamen Programm-Teil: Ein C#-Fehler in einem Spiel sperrt alle.

## Werkzeug: `node tools/unity/hub.mjs …`
- `kompilieren` zeigt C#-Fehler mit Datei und Zeile (schnellster Test, immer zuerst).
- `bilder <slug> [szene] [--an "<Name>"]` baut die veraltete Szene und fotografiert sie im selben Unity-Start, ohne Programm und ohne Fenster, auch während gespielt wird. Gezeigt werden die `FotoPunkt`e der Szene, mit `--an` ein Ding von vier Seiten (Name des GameObjects, Teil reicht). Ist nichts veraltet, entstehen nur die Bilder. Es fehlt, was erst das laufende Spiel erzeugt: Gras, Publikum, Partikel, Anzeigen, `welt.json`.
- `szene <slug>` baut nur die Szene. `fotos <slug> [szene]` baut alles, startet das Spiel, macht Bilder (`start`, `spiel`, `mitte`, `foto-…`), misst die Bildrate und zeigt Fehler. Hat ein Spiel mehrere Szenen (`szenen` in `spiel.json`), baut und zeigt `[szene]` nur diese; den Rest baut am Ende der Dienst.
- `modell <slug> [skript.py …]` baut und zeigt Modelle ohne Unity, siehe „Modelle ohne Unity“. Darf mehrfach gleichzeitig laufen.
- `welt <slug>` prüft `welt.json` und sagt, ob das laufende Spiel alles gefunden hat.
- `suchen [modell|material|himmel|decal] <wörter>` zeigt zuerst das Repertoire (deutsch oder englisch) und nur bei wenig Treffern ganz Poly Haven (englische Wörter).
- `holen <id>` lädt einen Repertoire-Eintrag sofort; `holen <id> <slug> [1k|2k|4k]` holt etwas anderes von Poly Haven nach `CC0/<id>/`, die Zeile in `CREDITS.md` schreibt das Werkzeug.
- `material [wort]` listet alle Materialien des Repertoires.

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

## Repertoire: `using Rep = Basis.Repertoire.Repertoire;`
Gemeinsame CC0-Bibliothek für alle Spiele: Materialien, Modelle, Pflanzen, Himmel, Aufkleber. Alles über die Kennung (`backstein_alt`), Kachelmaß, Farbe, Glätte und Sichtweite kommen aus dem Katalog. **Zuerst hier schauen, erst dann `suchen`/`holen`.** Suchen: `node tools/unity/hub.mjs suchen [modell|material|himmel|decal] <wörter>` (deutsch oder englisch), Übersichtsbilder in `docs/bilder/repertoire/`. Was als Text im Code steht (`"rep:<id>"`, `Rep.…("<id>")`), lädt der Bau von selbst. Setzt der Code Kennungen erst zusammen (`Rep.Suche`), vorher `hub.mjs holen <id>`; sonst baut er ohne das Teil weiter und meldet es.

Überall, wo ein `ordner` steht (Material, BodenLage, Modell, Sorten, `HimmelWerte.hdri`), geht auch `"rep:<id>"`. Maße 0 oder weggelassen = aus dem Katalog.
```csharp
Material Rep.Oberflaeche(string id, float glaette=1, Color? toenung=null, float kachelMeter=0, bool tiefe=false, float nass=0, string name=null)   // mit Detailkarte für nahe Kameras; tiefe = echte Fugen (nur große, nahe Flächen), nass 0–1 = Regen
Material Rep.Untergrund(string name, float breite, float laenge, Func<float,float,Color> anteile, params BodenLage[] lagen)   // wie BodenGemisch, aber Kies steht aus dem Schlamm heraus, und große Flecken brechen die Wiederholung
Material Rep.Untergrund(…, anteile, new UntergrundWerte { uebergangCm=0.8f, flecken=0.35f, fleckenMeter=47, abwechslung=true, keim=1 }, params BodenLage[] lagen)
new BodenLage("rep:<id>")
Volume Rep.Stimmung(string id, float sonnenRichtung=235, HimmelWerte abweichung=null, float sonnenHoehe=0)   // Himmel, Sonne, Nebel, Belichtung, Farblook in einem; ersetzt Sonne() UND Himmel()
HimmelWerte Rep.StimmungsWerte(string id, float sonnenRichtung=235)   // dieselben Werte zum Ändern
DecalProjector Rep.Aufkleber(string id, Vector3 ort, Vector3 richtung, float breite=0, float drehung=0, float deckung=1, float hoehe=0, float tiefe=0.3f, float sicht=70, Color? toenung=null, float glaette=1, int reihenfolge=0, Transform eltern=null)   // richtung = in die Fläche hinein
Transform Rep.Verwittern(string name, Vector3 von, Vector3 bis, float hoehe, float staerke=0.5f, int keim=1, bool feucht=false, Transform eltern=null)   // Läufer, Schmutzkante, Risse, Moos; von → bis = links nach rechts, wenn man vor der Wand steht
Transform Rep.BodenSchmutz(string name, Vector2 mitte, Vector2 groesse, float staerke=0.5f, float nass=0, bool laub=false, Func<float,float,float> hoehe=null, Func<float,float,float> wo=null, int keim=1, Transform eltern=null)
GameObject[] Rep.Sorten(string id, float weite=0, float stamm=0, bool fest=false, Color? toenung=null, float glaette=0.6f, int maxDreiecke=0)   // für Setze und Streuen; stamm -1 = ohne Kollision
GameObject Modell(string name, "rep:<id>", Vector3 fuss, …, string teil=null)   // teil = nur ein Stück aus einem Satz (Namen stehen im Katalog unter teile)
RepertoireEintrag[] Rep.Suche(string art, params string[] woerter)   RepertoireEintrag Rep.Eintrag(string id)   // art: material, modell, himmel, decal, detail
```
Beispiele:
```csharp
Rep.Stimmung("abend_gold", 235, new HimmelWerte { nebelSicht = 600 });   // nur Felder, die vom Standard abweichen, überschreiben den Katalog
Material wand = Rep.Oberflaeche("backstein_alt", tiefe: true);
Quader("Hauswand", new Vector3(0, 0, 6), new Vector3(12, 5, 0.4f), wand);
Rep.Verwittern("Hauswand alt", new Vector3(-6, 0, 5.8f), new Vector3(6, 0, 5.8f), 5, 0.6f);
Quader("Straße", new Vector3(0, -0.05f, 0), new Vector3(30, 0.1f, 7), Rep.Oberflaeche("asphalt_alt", nass: 0.6f));
Rep.BodenSchmutz("Straße alt", Vector2.zero, new Vector2(28, 6), 0.5f, nass: 0.6f, hoehe: (x, z) => 0.05f);
Rep.Aufkleber("russ_fenster_01", new Vector3(2, 3, 5.8f), Vector3.forward, breite: 1.6f);
Material boden = Rep.Untergrund("Boden", 200, 200, (x, z) => new Color(Mathf.PerlinNoise(x * 0.05f, z * 0.05f), 0, 0), new BodenLage("rep:gras_kurz"), new BodenLage("rep:kies"));
Boden("Gelände", 200, 200, boden);
Modell("Hydrant", "rep:hydrant", new Vector3(4, 0, 3), 30, teil: "fire_hydrant_aged");
foreach (RepertoireEintrag e in Rep.Suche("modell", "baum"))
    Streuen(e.id, Rep.Sorten(e.id), Vector2.zero, new Vector2(150, 150), 9, wo: (x, z) => 0.4f);
```
- Immer den Alias `Rep` nehmen: `using Basis.Repertoire;` allein lässt die Klasse mit ihrem Namensraum zusammenstoßen.
- Sparsam mit `tiefe`: 1 bis 3 Materialien je Spiel, sie kosten Bildrate. Aufkleber höchstens ein paar Hundert je Szene.
- Bei `Rep.Stimmung` ist `sonnenRichtung` der Kompasswinkel, aus dem die Sonne scheint. Der Himmel dreht sich mit, Sonne im Bild und Schatten passen zusammen. `sonnenHoehe` nur setzen, wenn der Himmel die Sonne nicht zeigt.
- Alles auf einmal ansehen: `Unity -batchmode -force-vulkan -projectPath unity/GameCreationHub -executeMethod Basis.Repertoire.Schaukasten.Bilder -fotos <ordner> [-nur <ids|gruppe|art>]` (ohne `-nographics`). Bilder und `bericht.json` mit Fehlern und Grafikspeicher liegen im Ordner. `-nur fern` stellt bei Bäumen die letzten beiden Detailstufen aus 150 m nebeneinander.
- Modelle schauen mit ihrer Vorderseite nach +Z (Norden).

## Modelle ohne Unity: `node tools/unity/hub.mjs modell <slug> …`
Unity liest Ordner mit `~` am Ende nicht. In `Assets/Spiele/<slug>/Modellbau~/` liegen Python-Skripte, die ein Modell bauen (`.glb` nach `Modelle/`, Bilder nach `Texturen/`), gemeinsame in `Assets/Basis/Modellbau~/`.
- Ohne Skript zeigt der Befehl, was es gibt. Ein VERTRAG im Ordner nennt Maße, Teile und Regeln, zuerst lesen.
- `modell <slug> zeig.py Modelle/auto.glb --blick vorn,nah --liste` zeigt jedes `.glb`: Form, Teile, Dreiecke, Größe. Stoffe ohne Bilder bekommen dort nur eine Merkfarbe.
- Rallye: `modell rallye schau.py --modul rad --blick radnah` zeigt das Auto mit Lack und Stoffen.
- Schrott-Derby: `modell schrott-derby schau.py muscle --blick vorn,hinten` zeigt ein Auto mit Bildern und Stoffen, `autos.py muscle` baut es neu (`--form`: nur die Form, Sekunden).
- Motocross: `modell motocross fahrer_schau.py --lage ruhe,sitzt --blick vorn,helm,ego` zeigt den Fahrer auf dem Bike, `fahrer.py <stufe>` baut ihn, erst `fahrer.py einbauen` schreibt ins Spiel. Die Arme der Ego-Sicht bleiben, wie sie sind (Vorgabe von Joni).
- Meridian: `modell meridian schau.py --nur panzer --blick vorn,nah` zeigt die Figuren im Licht der Sternwarte, mit `--neu` frisch gebaut, ohne etwas zu schreiben. `figuren.py panzer` schreibt ins Spiel.
- Gemeinsame Figuren und Ego-Waffen: Feld `modelle` in `spiel.json` (erlaubt nur `Basis/Figuren`, `Basis/Kampf`) gibt dem Spiel deren Skripte, immer mit Ordner genannt: `modell haeuserkampf figuren/schau.py soldat --blick vorn,gesicht,haende`, `modell haeuserkampf kampf/schau.py gewehr --blick ego,seite,nah`. Jedes Skript schreibt nur in seinen eigenen Basis-Ordner. Eine Änderung trifft alle Spiele damit: vorher die VERTRAG.md dort lesen.
- Neues Modell: eigenes Skript in `Modellbau~/` mit `formen.py` (`Netz`: `rohr`, `loft`, `gitter`, `drehteil` …, `glb_schreiben`) und Vorschau mit `studio.py` (`aufbau`, `foto`, Bilder nach `studio.aus(name)`). Da sind numpy, scipy, Pillow, trimesh, shapely und Blender (`bpy`). In Unity liest `Basis/Editor/Glb.cs` die Teile.
- **Veredeln statt selbst malen:** `modell <slug> veredeln.py Modelle/x.glb --zeigen vorn,nah` fast harte Kanten, backt den Umgebungsschatten und rechnet `x_farbe/_normal/_maske.png` für HDRP (Normal +Y; Maske R Metall, G Schatten, B Detail, A Glätte) mit Abrieb, Kratzern, Rost, Staub und Ablaufspuren. Fasen, Schmutz und Abnutzung nicht neu erfinden.
  - Ohne `--nach` liegt alles nur im Bilder-Ordner unter `fertig/`. Übernehmen: `--nach Modelle --bilder-nach Texturen`. Immer vom unveredelten Modell ausgehen, sonst wird doppelt gefast. Ein geschriebenes `.glb` verliert Knotenbaum und Drehungen, Figuren mit Knochen nur mit `bilder`.
  - `--zustand neu|gebraucht|alt|schrott` (Vorgabe gebraucht), einzeln 0..1: `--kanten --kratzer --rost --staub --laeufer --fugen --abwechslung`.
  - Stoffe: `--stoff "lack=#7a1f1a,lack,.6;griff=gummi"` (Farbe, Art, Glätte). Arten: lack, metall, kunststoff, gummi, holz, stein, stoff, glas; ohne Angabe nach dem Namen geraten, sonst lack.
  - Vorhandene Bilder als Grund: `--bilder Texturen/pickup` (findet _farbe, _normal/_nor_gl, _maske/_arm). Eingebettete nimmt es von selbst.
  - `fasen` oder `bilder` einzeln; `--fase 0.008` (Meter), `--budget 1.6` (höchstens 1,6-mal so viele Dreiecke), `--groesse 2048`, `--atlas auto|neu|behalten`, `--allein rad` (drehende Teile ohne Schatten der Nachbarn).
  - Im Skript: `from veredeln import fasen, atlas, bilder`.
- **Prüfen:** `modell <slug> messen.py Modelle/x.glb` meldet in Sekunden umgestülpte und entartete Flächen, fehlende oder verzerrte Bildkoordinaten, harte Kanten ohne Fase, schwebende Teile, Dreiecke je Teil und Stoff.
- **Ansehen:** `zeig.py x.glb --blatt` zeigt alle Blicke in einem Bild, `--vergleich alt.glb` oder `--vergleich git:HEAD` Vorher | Nachher mit gleicher Kamera, `--bilder Texturen/x` legt die Bilder auf. Rückseiten sind unsichtbar wie in Unity (`--rueckseiten` zeigt sie).
- Runden, Fasen und Fugen machen ein Modell echt: keine scharfen 90-Grad-Kanten, Spaltmaße sichtbar, Schrauben, Dichtungen, Gebrauchsspuren.

## Im Spiel: `using Basis.Hub;`
- `HubWerte.Zahl("tempo", 4.6f)`, `.An(…)`, `.Ganz(…)`, `.Text(…)`: Regler lesen, jedes Mal neu (sie ändern sich live), oder auf `HubWerte.Geaendert` hören.
- `HubEingabe`: `Bewegung`, `Blick` (Grad in diesem Bild), `SpringenGedrueckt/Gehalten`, `RennenGehalten`, `AktionGedrueckt/Gehalten`, `FeuerGedrueckt/Gehalten`, `PauseGedrueckt`, `NeustartGedrueckt`. Tastatur, Maus und Gamepad.
- Bildschirme über Full HD: `HubAufloesung` (Basis) rechnet dort von selbst kleiner und setzt mit STP ein scharfes Bild zusammen. Im Spiel nichts dafür tun, `allowDynamicResolution` nicht selbst setzen. Zum Vergleichen: Startargument `-hubSchaerfe 100` (aus) oder `-hubSchaerfe 60`.
- `HubWeiter`: Joni drückt im Spiel F8, schreibt einen Wunsch und spielt weiter, danach lädt das Spiel den neuen Stand. Damit es an derselben Stelle weitergeht, meldet sich jedes Spiel an: `HubWeiter.Sichern = () => laeuft ? new Verlauf { … } : null;` ([Serializable], öffentliche Felder) und beim Start `if (HubWeiter.Hole(out Verlauf v)) { … dorthin setzen, gleich loslegen }`. Alles zum Spielverlauf gehört hinein (Ort, Blick, Zeit, Punkte, Leben, Welle), nie Stellwerte. Ein fortgesetzter Lauf zählt nicht als Bestzeit. Beispiel: `Spiel.cs` jedes neuen Spiels. F8 und F9 gehören dem Hub.
- `HubWeiter.VonSelbst = () => …`: false, solange sich der Lauf nicht fortsetzen lässt (Geisterjagd, Ergebnisseite). Dann lädt der neue Stand erst mit F9.
- `HubStopp.JedesBild`: läuft einmal je Bild, solange F8 das Spiel anhält. Nur nötig, wenn etwas mit `Graphics.RenderMesh…` jedes Bild neu gezeichnet wird, sonst verschwindet es dabei (Beispiel: `Basis/Figuren/Publikum.cs`).
- `HubPruefung.Aktiv` / `HubPruefung.Beginn`: Bei der Prüfung läuft das Spiel allein. Dann Menü überspringen und selbst spielen (`HubEingabe.Ersatz` setzt künstliche Eingaben), sonst zeigen die Bilder nur das Menü.

## welt.json: Licht und Dinge ohne Bau ändern
`Assets/Spiele/<slug>/welt.json`. Das Spiel liest sie beim Start und sofort, wenn sie sich ändert, gebaut wird dafür nie. Sie gilt dauerhaft, immer ausgehend vom gebauten Stand: Eintrag weg = Änderung weg, nichts summiert sich. Alle Felder außer `ding` sind freiwillig.
```json
{ "licht": [{ "szene": "Heide", "sonne": 1.4, "sonnenfarbe": "#ffd9a8", "nebel": 2, "helligkeit": 0.5, "saettigung": 10, "kontrast": 5, "farbton": "#fff0e0" }],
  "dinge": [{ "szene": "Heide", "ding": "Kulisse/Zelt", "nahe": [12, 3, -40], "schieb": [5, 0, 0], "dreh": 30, "groesse": 1.5, "farbe": "#c04020", "aus": false,
              "kopien": [{ "ort": [20, -44], "dreh": 90, "groesse": 0.8, "farbe": "#2040c0" }] }] }
```
- `szene`: Name oder Pfad, ohne gilt es überall. `licht`: der letzte passende Eintrag gilt. `sonne` und `nebel` sind Faktoren (2 = doppelt so stark/dicht), `helligkeit` in Blendenstufen, `saettigung`/`kontrast` −100 bis 100 dazu.
- `ding`: Name oder Ende des Pfads, genau wie in der Liste am F8-Wunsch. Mit `nahe` (dem `ort` aus der Liste) nur das nächste, ohne `nahe` alle, die so heißen.
- `ort` = Mitte der Unterseite, `[x, y, z]` oder `[x, z]` (dann steht es auf dem Boden). `schieb` = Meter dazu. `dreh` = Grad um die Hochachse oder `[x, y, z]`. `farbe` tönt die Textur.
- Prüfen: `node tools/unity/hub.mjs welt <slug>`.
- Grenzen: In Motocross, Rallye, Falllinie, Sternensprung und Schrott-Derby rechnet die Physik ohne Unity-Kollision, dort ändert sich nur das Bild. In den Kampfspielen wandert die Kollision mit, die Wege der Gegner nicht. Nicht erreichbar: Gelände, Gras, Zuschauer und Teile, die zu einem Netz zusammengefasst sind (Strohballen und Pfosten in Motocross, Kurventafeln in Rallye). Was das Spiel jedes Bild selbst setzt (Fässer im Derby, Münzen und bewegte Teile in Sternensprung), bleibt nicht stehen.

## So wird es gut
- Erst ins Repertoire schauen: `Rep.Oberflaeche`, `Rep.Untergrund`, `Rep.Stimmung`, `Rep.Sorten`, danach `Rep.Verwittern`, `Rep.BodenSchmutz` und Aufkleber gegen saubere, leere Flächen.
- Echte Modelle (`suchen`) für alles, was man aus der Nähe sieht. Quader nur für Mauern, Wände und Böden.
- Licht zuerst: tiefe Sonne von der Seite, klare Schatten, Nebel für die Tiefe, eine Lichtquelle als Blickfang.
- Kachelmaß stimmt mit echten Größen, Flächen über 10 m brauchen Abwechslung (zweites Material, Kies, Gras, Schmutz am Rand).
- Bruchstein (`steinmauer`) nur auf Mauern. Säulen, Stufen und Platten brauchen glatten Werkstein, sonst wirken sie tapeziert.
- Bäume Richtung Sonne weglassen: Bei tiefer Sonne wirft eine Fichte 60 m Schatten und der Ort wird dunkel.
- Dinge sitzen im Boden (5 bis 30 % versenkt), sind verschieden gedreht und stehen in Gruppen.
- Leistung auf der RTX 4060 Laptop: 60 Bilder bei 1080p, höchstens etwa 2 Millionen sichtbare Dreiecke, wenige Lampen mit Schatten, Texturen aus dem Repertoire in 4K (Unity hält nur scharf, was nah ist, höchstens 2 GB). HDRP hat unter Linux kein Raytracing.

## Stile (Taste T)
Jedes Spiel kann vier Looks haben: Realistisch, Retro (PS1), Neon, Comic. Umgeschaltet wird im laufenden Spiel, eine eigene Szene je Stil braucht es nicht.
- Einrichten im Szenenbau: `StilBau.Baue(welt, kamera, "<slug>", "realistisch", "retro", "neon", "comic");` Der erste ist die Vorgabe.
- Zur Laufzeit erzeugte Dinge anmelden: `Stil.Schalter.Melde(objekt);` Materialvergleiche über `Stil.Schalter.Original(material)`.
- Im Freien `stil.neon = new(.9f, 1, 1)` (Laub beruhigen, Leuchtfarben behalten, Himmel dunkel). Wege und Strecken mit `StilBau.Leuchtspur(…)` säumen, sonst sieht man sie in Neon schlecht.
- Hohes Gras vor der Kamera (Ego-Shooter): vierter Wert 1, `stil.neon = new(.9f, 1, .6f, 1)`, sonst leuchten nahe Halme türkis. Lebende Gegner (`Kampf.Lage.gegner`) werden in Neon von selbst rot, dafür ist nichts einzustellen.
- Nur in Neon: `StilNeon.Bahn(fahrzeug, farbe, hoch, breit, punkte…)` zieht ein Lichtband hinter einem Fahrzeug her (Farbe im Lauf: `Stil.Lichtbahn.Faerbe`), `new StilNeon.Kanten().Linie(…).Fertig(eltern, name, StilNeon.GELB)` baut feste Leuchtkanten. Beides kostet in den anderen Stilen nichts. Farben: Türkis Rand und Boden, Pink Bauwerk, Gelb Absprung, Grün fährt, Orange bröckelt, Rot Gefahr.
- Anzeigen und Menüs ziehen mit (`Stil.Kleid`: Pixelschrift, Neonrand, Tuschekontur): Wer `Kampf.Zeichner` benutzt, bekommt das geschenkt. Eigene IMGUI-Helfer fragen zuerst nach: `if (Stil.Kleid.Flaeche(r, farbe)) return;` und `if (Stil.Kleid.Text(r, text, stil, farbe)) return;`. Farben, die es in der Welt gibt (Fahrer, Lack), mit `Zeichner.Echt` zeichnen.
- Bilder in einem Stil: Startschalter `-stil neon`. Den Hinweis auf T zeigt `Basis/Stil` selbst.
