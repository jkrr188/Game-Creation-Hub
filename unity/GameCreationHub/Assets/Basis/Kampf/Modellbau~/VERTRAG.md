# Ego-Waffen: wer baut was
Gilt für **alle** Shooter: Häuserkampf, Straßenrausch, Nachtflut. Eine Änderung hier sieht man in jedem.
Neun Waffen: `gewehr pistole mp schrotflinte scharfschuetze mg dmr raketenwerfer granate`. Grundlage sind CC-BY-Modelle, der Hub holt sie selbst (`quellen.json`, 45 MB, nur beim ersten Mal). Firmenzeichen, Schriften und Nummern müssen weg bleiben (`weg`, `schrift` bei `satz`).

## Achsen und feste Punkte
Im Skript gilt Unity: x = rechts, y = hoch, z = vorn, Meter. `schreibe()` spiegelt x für die `.glb`, `Glb.cs` spiegelt zurück. Ursprung = Griff der Schusshand (Mulde zwischen Daumen und Zeigefinger).
Der Code rechnet mit dem, was in `Modelle/netze.json` steht, also beim Umformen mitziehen:
- `anker`: `sichtX/sichtY` Visierlinie, `zielZ` Abstand beim Zielen, `muendung`, `auswurf`, `laser`. Zielen heißt: Visierlinie auf die Bildmitte. Steht das Korn nicht im Blick `visier` in der Mitte, stimmt `sichtY` nicht.
- `griffe`: `links rechts mag spann zug gurt unter …`, Ort und Drehung der Hände. Ändert sich Schaft, Magazin oder Spannhebel, die Hand mit `w.griff(...)` nachsetzen.
- `huefte`: Lage vor der Kamera (steht in `waffen.json`).

## Teile
`w.leg(teil, stoff, gruppe, an=…, ohne=…)`. Gruppen, die das Spiel bewegt: `mag slide verschluss spann abzug pump bolt rocket nade patrone deckel`, alles andere `base`. `an` = nur mit diesem Aufsatz, `ohne` = nur ohne ihn: `rotpunkt zielfernrohr schalldaempfer muendungsbremse erweitertes_magazin schnellmagazin griff laser`. Diese Namen nicht ändern.
`w.alt(...)` behält gerechnete Teile aus `waffen.json/.bytes` (Laser, Bremse, Klappvisier), `w.glas(...)` setzt die Scheibe eines Visiers.
Stoffe der Netze: je Name drei Bilder `<name>_farbe|normal|orm.jpg` in `Modelle/netze/` (ORM: R Schatten, G Rauheit, B Metall). Neuer Name: `stoff('name')`. Helligkeit je Waffe: `Ton()` in `Editor/WaffenNetze.cs` und gleich in `schau.py`. Handschuhe und Ärmel: `Texturen/` (`waffen-texturen.py`) und `BaueStoffe()` in `Editor/WaffenBau.cs`, Farben dazu in `schau.py` (`STOFF`).

## Dreiecke höchstens (samt allen Aufsätzen)
gewehr 80 000 · mg 40 000 · dmr 35 000 · mp 25 000 · scharfschuetze 20 000 · raketenwerfer, pistole, schrotflinte 16 000 · granate 6 000. Bilder 2048 (Farbe, Normale), 1024 (ORM).

## Ablauf
Aufruf immer `node tools/unity/hub.mjs modell <spiel> …`, mehrere gleichzeitig geht.
1. Vorher ansehen: `kampf/schau.py gewehr --blick ego,visier,seite,nah --an rotpunkt`. Blicke: `ego visier seite links nah hinten`.
2. Abschnitt der Waffe in `waffen-modelle-liste.py` ändern (Form, Maßstab, Teile, Bilder). Eigene Teile mit `formen.py` aus `Basis/Modellbau~` bauen und mit `w.leg((P, N, U, I), stoff)` einsetzen.
3. `waffen-modelle.py gewehr --netze` (nur Form, 2 s) oder ohne `--netze` (auch Bilder, 10 s), dann wieder ansehen. Handarbeit an den fertigen Bildern geht beim nächsten Lauf verloren, darum im Skript ändern.
4. Zum Schluss einer für alle in Unity: `fotos` des Spiels.
Rückseiten sind unsichtbar, hier wie in Unity. Urteil fällt im Blick `ego`: Hinterkante, Kasten, Schiene und Hände füllen das Bild, die Mündung ist klein.

## Aufteilung für Helfer
Je Helfer eine Waffe. Alle Abschnitte stehen in einer Datei: nur den eigenen mit Edit ändern, nie die Datei neu schreiben. Handschuhe und Ärmel (`waffen-texturen.py`) macht einer allein. `Modelle/netze.json` schreibt nur das Skript.
