# Figuren und Geräte in Meridian: wer baut was
Zinnfiguren wie aus einer edlen Brettspiel-Schachtel: runder Sockel, Messingrand, Lack in der Spielerfarbe. Sie stehen klein auf dem Globus, die Silhouette zählt mehr als Einzelheiten.

Ansehen: `node tools/unity/hub.mjs modell meridian schau.py [--nur panzer --blick vorn,hinten,nah,brett]` (echte Bilder, Stoffe aus `Editor/BauplanVorlagen.cs`, Licht der Sternwarte).
Ändern: Funktion in `figuren.py` (`soldat()`, `panzer()` …), dann `schau.py --neu --nur panzer` (baut, ohne ins Spiel zu schreiben). Passt es: `figuren.py panzer` schreibt `Modelle/panzer.fbx` und seine Kachel im gemeinsamen Bild. Danach erst Unity (`fotos meridian`).
Der Globus: `vorschau.py [Länge] [Breite] [0 Globus … 1 Karte]`. Er entsteht in `unity/werkzeuge/meridian/` aus Geodaten, nicht im Hub.

## Achsen und Maße
In `figuren.py` (Blender): schaut nach −Y, steht auf z = 0, Maße frei. `fertig(HOEHE[…])` bringt die Figur auf die Höhe aus `Mass` in `Skripte/Vertrag.cs`. In Unity: schaut nach +Z, steht auf y = 0.
Höhen: Soldat .26, Panzer .20, Läufer .42, Bunker .16, Hauptstadt .46, Flugzeug .12, Vulkan .30, Würfel .62 (Ursprung in der Mitte). Der Globus hat Radius 5. Ring innen 5.55, Sonnenarm 7.4, Boden der Sternwarte −8.5: Code rechnet damit, nicht ändern.
Würfel: Augen +Y 1, +Z 2, +X 3, −X 4, −Z 5, −Y 6, je Auge eine Mulde. `figuren.py` prüft Höhen und Augen.

## Teile
Je Modell ein Netz, Dateiname = Funktionsname. Keine Knochen, Bewegung macht der Code mit der ganzen Figur.
| Modelle | Plätze (Materialnamen) |
|---|---|
| soldat, panzer, laeufer, bunker, hauptstadt, flugzeug, vulkan, wuerfel | Lack (Spielerfarbe), Messing, Dunkel, Stein, Elfenbein, Basalt, Licht, Lava, Augen |
| ring, sonne, teleskop, armillar, leuchte, regal | Raummessing, Raumdunkel, Skala, Sonne, Mond, Holz, Buchrot/-blau/-gruen/-braun, Pergament, Licht |
Neuer Platz: in `Editor/BauplanVorlagen.cs` (`plaetze`) eintragen, die Vorschau liest ihn dort. Unbekannte Plätze leuchten rosa.

## Bilder
`Texturen/figuren/` (2048², color, ao, rough): gebackene Schatten und helle Kanten, grau. Kacheln drei mal drei in der Reihenfolge `KACHEL`, die neunte ist frei (Platz für eine neue Figur). Die Farbe kommt aus der Tönung im Material, nie ins Bild malen. Geräte nutzen echte Maße (`rolle()`), `figuren.py bilder` rechnet Skala, Messing, Kuppel, Spalt und Umgebungslicht neu.

## Dreiecke höchstens
Stand heute, mehr soll es nicht werden (kleiner ist gut):

| Figur | Dreiecke | Gerät | Dreiecke |
|---|---|---|---|
| soldat | 5533 | ring | 22260 |
| panzer | 5130 | sonne | 4336 |
| laeufer | 5106 | teleskop | 4974 |
| bunker | 2084 | armillar | 4432 |
| hauptstadt | 6256 | leuchte | 736 |
| flugzeug | 2448 | regal | 2788 |
| vulkan | 5712 | | |
| wuerfel | 6398 | | |

Auf dem Globus stehen viele Figuren zugleich.

## Aufteilung für Helfer
`figuren.py` ist eine Datei und schreibt ein gemeinsames Bild. Jeder Helfer ändert nur seine Funktion und prüft mit `schau.py --neu --nur <figur>`, das stört niemanden. Zum Schluss schreibt einer für alle: `figuren.py soldat panzer …`. Stoffe und Licht in Unity: `Editor/BauplanVorlagen.cs`, `Editor/BauplanRaum.cs`.
Der Soldat kommt aus `Assets/Basis/Figuren/Modelle/soldat.glb` und `waffen.glb` (gemeinsam für mehrere Spiele). Ändern die sich, ändert er sich beim nächsten Bau mit.
