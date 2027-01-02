# Figuren: wer baut was
Gilt für **alle** Spiele, die diese Figuren benutzen: Häuserkampf, Straßenrausch, Nachtflut, die Zivilisten auch als Publikum anderer Spiele. Eine Änderung hier sieht man überall.
- Soldaten (KORDON) `soldat sturm schwer schild schuetze`, dazu `mara`: Aussehen in `typen.py`, gebaut von `baue.py`. Ihre Waffen und der Schild: `waffen.py`.
- Infizierte `infiziert laeufer brocken` mit Fassung a, b, c: `infizierte.py`.
- Zivilisten `jacke hoodie karo shirt regen rucksack muetze grau` mit drei Farben: `zivil.py`.
Körper, Haut und Grundkleidung: MakeHuman (CC0). KORDON ist erfunden: keine echten Abzeichen, Marken oder Wappen.

## Achsen, Maße, Namen
Wie glTF: Meter, x = links der Figur, y = hoch, z = Blick, Füße auf 0. `Glb.cs` spiegelt x. Höhe rund 1.77 (schwer 1.85), Zivil 1.48–1.84.
Der Code sucht diese Namen, nichts davon umbenennen oder umhängen:
- 21 Knochen, Reihenfolge fest: becken bauch brust hals kopf · schulter oberarm unterarm hand (L, dann R) · oberschenkel unterschenkel fuss zehen (L, dann R). In Ruhe ohne Drehung, Arme schräg nach unten.
- Knoten `griffL griffR` (Mitte der Faust, Y = Zeigefinger, Z = Finger nach vorn), `augen`, `scheitel`. Netze `<typ>_0 _1 _2`, höchstens vier Knochen je Ecke.
- Materialien: `<typ>` (ein Texturblatt), `glas`; bei Zivil `koerper haar` nah und `koerperfest haarfest` fern.
- `waffen.glb`: `gewehr mp mg langgewehr pistole schild`, darunter `muendung vorn magazin`. Ursprung = Pistolengriff, Lauf nach +z.
Trefferzonen und Ragdoll setzt `Editor/FigurenBau.cs` nach Maßen: Helm und Weste dürfen wachsen, der Körper darunter soll so groß bleiben.

## Dreiecke und Bilder
| | nah | ab 10 m | ab 35 m | Blatt |
|---|---|---|---|---|
| Soldaten, Mara | 15 000 | 5 200 | 1 500 | 2048 |
| Infizierte | 14 000 | 4 200 | 1 100 | 2048 |
| Zivilisten | 9 500 | 2 700 | 1 500 | 1024 |
| Waffen der Soldaten | 55 % | 35 % | 25 % | 2048 zusammen |

Gebaut wird feiner (rund 40 000), `stufen.py` vereinfacht danach von selbst. Mehr Nähe heißt: Zahl in `baue.py` bei `vereinfache` erhöhen, höchstens 25 000 nah, denn oft stehen viele Figuren im Bild.
Bilder: `<typ>_farbe|normal|orm|leucht.jpg` (ORM: R Schatten, G Rauheit, B Metall). `leucht` leuchtet im Spiel stark.

## So malt und baut das Skript
Jedes Teil bringt eine Funktion mit, die je Bildpunkt Farbe, Rauheit, Metall, Höhe und Leuchten füllt (`q.farbe q.rau q.met q.hoehe q.leucht`, Ort `q.p`, Karte `q.u q.v` in Metern). Aus der Höhe wird die Normale, Schatten in Ritzen kommen dazu.
Fertige Bausteine: `stoff hart leucht` (Oberflächen), `altern naht molle aufdruck` (Gebrauch, Nähte, Gurtband, Schrift) in `figuren.py`; `F.flaeche F.tasche F.kasten F.rohr F.kuppel F.bogen` hängen Ausrüstung an den Körper und nehmen seine Gewichte mit. Helm, Weste, Taschen und Kopfbedeckung stehen in `typen.py` (`ruesten`, `kopf`).

## Ablauf
Aufruf immer `node tools/unity/hub.mjs modell <spiel> …`, mehrere gleichzeitig geht.
1. Vorher ansehen: `figuren/schau.py soldat --blick vorn,gesicht,haende`. Blicke: `vorn hinten seite gesicht haende nah`. Links Grundhaltung, rechts im Anschlag. `--stufe 1` zeigt die Fernstufe, `--fassung b` andere Farben.
2. Skript ändern, dann `figuren/schau.py soldat --neu --blick …`: baut die Figur nur für dieses Bild (Bilder halb so groß), `Modelle/` bleibt unberührt. Nachbessern, bis es wie ein Foto wirkt.
3. Wenn es gut ist: `figuren/baue.py soldat` (bei Waffen `figuren/waffen.py`, bei Infizierten `figuren/infizierte.py infiziert`). Danach erst Unity (`fotos`).
Rückseiten sind unsichtbar wie in Unity: Platten brauchen Dicke (`schale`, `kissen`), sonst fehlt ihre Innenseite.
**Zivilisten:** Vorlagen in `zivil.zip` (CC0), ganz neu bauen mit `figuren/zivil.py`. Kleine Änderungen gehen auch ohne Neubau: Bilder in `Modelle/Zivil/` in Python ändern, Netze mit `stufen.Datei(pfad)` lesen (`teil`), ändern, schreiben (`lege_teil`, `schreibe`) und mit `stufen.py <datei> 9500 2700 1500 --neu` die Fernstufen neu rechnen.

## Aufteilung für Helfer
`typen.py` enthält alle Soldaten: je Helfer ein Bereich (Kopf und Helm · Weste und Taschen · Farben und Stoffe in `figuren.py` · Waffen in `waffen.py` · Infizierte in `infizierte.py`), nur mit Edit ändern. Was in `ruesten` oder `kopf` steht, trifft mehrere Typen: danach alle betroffenen ansehen.
Eine Figur baut am Ende genau ein Helfer oder der Haupt-Claude, nie zwei dieselbe.
