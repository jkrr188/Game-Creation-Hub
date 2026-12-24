# Unity-Repertoire – Design

Stand: 24.12.2026 · Wunsch von j: „das Repertoire, auf das standardmäßig zugegriffen wird, soll besser overkill als underkill aussehen“. Vorgehen (Auswahl, Aufbau) von Claude vorgeschlagen und jederzeit änderbar.

## Ziel
Jedes neue Unity-Spiel und jeder Auftrag im Hub greift von selbst auf Material, Modelle, Himmel und Schmutz in sehr hoher Qualität zu. Maßstab: aus 1 m Entfernung noch scharf, Licht und Himmel passen zusammen, keine glatten sauberen Flächen.

**Fehlschlag wäre:** schöne Dateien, die niemand benutzt, weil der alte Weg der bequemere bleibt. Oder ein Repo, das um Gigabytes wächst.

## Wege
| Weg | Dafür | Dagegen |
|---|---|---|
| **Katalog im Repo, Dateien nachladen (gewählt)** | 4K möglich, Repo bleibt klein, Laptop hält nur, was Spiele benutzen | Erster Bau mit neuem Material braucht Internet |
| Alles einchecken | geht offline | mehrere GB in einem öffentlichen Repo, 4K unmöglich |
| Asset Store | teils bessere Modelle | darf nicht ins öffentliche Repo, kostet oft Geld |

## Aufbau
`unity/GameCreationHub/Assets/Basis/Repertoire/`
| Pfad | Inhalt | Im Repo |
|---|---|---|
| `katalog.json` | alle Einträge, erzeugt von `node tools/unity/repertoire.mjs katalog` | ja |
| `Dateien/<id>/` | aus dem Netz geladene Dateien, Prüfsumme geprüft | nein |
| `Eigen/<id>/` | selbst aufbereitet: spielfertige Bäume, Felsen, Trümmer, Decals, Detailkarten | ja, zusammen höchstens etwa 150 MB |
| `Editor/` | C#: `rep:<id>` auflösen, Oberflächen, Stimmungen, Decals, Schaukasten | ja |

Auswahl von Hand: `tools/unity/repertoire/auswahl-{materialien,modelle,natur,himmel,decals}.json`, je ein Feld aus Einträgen. Vorschau-Tafeln: `docs/bilder/repertoire/`.

### Ein Eintrag
Pflicht: `id` (deutsch, klein, a–z 0–9 _), `art` (`material` | `modell` | `himmel` | `decal` | `detail`), `gruppe`, `name`, `tags` (deutsche und englische Suchwörter), `wofuer` (ein Satz: wofür gut, wofür nicht), `quelle` (`polyhaven` | `eigen`), `quellId`.
- material: `kachelMeter`, `stufe` (Standard `4k`), wenn sinnvoll `toenung` [r,g,b], `glaette` 0–1, `tiefeCm`, `detail` (id einer Detailkarte)
- modell: `masse` [Breite, Höhe, Tiefe] in Unity-Metern, `dreiecke`, `stufe` (Standard `2k`), bei Pflanzen `streuen: true`, `weite`, `stamm`
- himmel: `stimmung` (`morgen` | `tag` | `abend` | `nacht` | `bedeckt` | `regen` | `innen`), `sonne` { `hoehe`, `u` } (u = Stelle im Bild 0–1), `sonnenLux`, `himmelLux`, `kelvin`, `nebelSicht`, `nebelFarbe`, `belichtung` [min, max], `korrektur`
- eigen: `autoren`, `lizenz` und `quellen` (Ausgangsmaterial mit Link)

### Dateinamen in `Dateien/<id>/` und `Eigen/<id>/`
Material: `<id>_color.jpg`, `_normal.jpg` (OpenGL), `_arm.jpg` (Schatten, Rauheit, Metall), `_disp.jpg`. Modell: `<id>.fbx` und Bilder als `<materialplatz>_diff|_nor_gl|_arm|_alpha.(jpg|png)` in `textures/`; Pflanzen mit Durchsicht als `_diff.png` mit Alpha. Himmel: `<id>.hdr`. Decal: `<id>_color.png` (mit Alpha), `_normal.png`, `_arm.png`.

## Benutzung im Spiel
- Überall, wo ein Ordner steht, geht `"rep:<id>"`: `Material`, `BodenGemisch`, `Modell`, `Sorten`, `hdri`.
- Neu in `Basis.Repertoire`: `Oberflaeche(id)` (4K, Detailkarte, Tiefe, Kachelmaß aus dem Katalog), `Stimmung(id)` (Himmel + passende Sonne + Nebel + Belichtung in einem Aufruf), `Aufkleber(id, …)` und `Verwittern(…)` für Schmutz, Risse und Nässe.
- Vor jedem Unity-Start lädt `tools/unity/editor.mjs` alles, was als `rep:<id>` im Code der Spiele steht und noch fehlt.
- `hub.mjs suchen` zeigt zuerst das Repertoire, danach ganz Poly Haven.

## Grenzen
- Nur CC0 (Poly Haven, eigene Arbeit). Modelle vom Unity-Thread in `Assets/Basis/Modelle/` (CC-BY) kommen über ihr `herkunft.json` in die Suche.
- RTX 4060 Laptop, 8 GB: 4K-Texturen mit Mip-Streaming, Bäume und Felsen mit Detailstufen, Ziel weiter 60 Bilder bei 1080p.
- `Assets/Spiele/*` ändert dieser Umbau nicht; die Spiele stellen selbst um.

## Prüfung
Test `tests/repertoire.mjs` (Katalog vollständig, Lizenzen, Größe, Laden mit Prüfsumme gegen Ersatz-Server). Auf dem Laptop: Schaukasten-Szene mit allen Materialien und Modellen, Vorlage vorher und nachher, Bildrate.
