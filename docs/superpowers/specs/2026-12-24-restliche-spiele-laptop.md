# Restliche Spiele zum ersten Mal in Unity bauen (Laptop)

Nach Häuserkampf (Mission 1), Rallye und MTB kommen: Häuserkampf mit allen sechs Missionen und allen Waffen, Schrott-Derby, Sternensprung, Nachtflut, Straßenrausch. Alles geschrieben, typgeprüft, mit Bots durchgerechnet (`unity/README.md`, Abschnitt „ganz ohne Unity“). **In Unity lief davon noch nichts.**

Es gelten die Regeln und Schritte „Je Spiel“ aus `2026-12-24-drei-spiele-laptop.md`: ein Unity-Aufruf zur Zeit mit `flock /tmp/gch-unity.lock`, Bilder wirklich ansehen, `-probe` und `-messen`, Bilder und `vorschau.jpg`, **nach jedem Spiel pushen und melden**. Rechentest des Spiels nach Änderungen an Regeln oder Bewegung noch einmal laufen lassen.

## Reihenfolge und worauf es ankommt

**1. Schrott-Derby** `Derby.DerbyBau.Bauen` · `.Programm` → `Build/schrott-derby/schrott-derby`
- Funken, Feuer, Reifenspuren sichtbar und nicht rosa; Beulen (Netze müssen lesbar sein), abfallende Teile, Rostwrack.
- Hitze der Abendsonne ohne ausgebrannten Boden. Bildrate mit 10 Gegnern, 8 Wracks und 930 Zuschauern.
- Cockpit: Hände, Armaturen, freie Sicht.

**2. Sternensprung** `Sternensprung.SternBau.Bauen` · `.Programm` → `Build/sternensprung/sternensprung` (`-level inseln|wolken|turm|finale`)
- Zwei eigene HDRP-Shader (`SternSchein`, `SternWolken`) wurden nie übersetzt: zuerst das Protokoll lesen.
- Pip im Bild gut sichtbar, Schattenpunkt auf Gras, Portal und Wasserfälle nicht überstrahlt, Kamera steckt nie in Felsen.

**3. Häuserkampf komplett** `Strasse.Bauen` (alle) oder `-einsatz m2`
- **Mission 1 zuerst mit den vorhandenen Bildern vergleichen**, der Bau-Code wurde umgestellt. Der Look soll gleich bleiben, nur der Vordergrund darf etwas heller werden: Gegner in dunkler Uniform müssen sich auf 30 m abheben (mehr Himmelslicht in `Schauplatz.Beleuchte`, nicht mehr Belichtung).
- Waffen haben jetzt geladene Netze (`WaffenNetze.Baue`): alle neun in Hüfte und Visier ansehen, schwarze Waffen nicht als Loch im Bild. Ist eine schlechter als vorher, die alte lassen.
- Schrift auf hellem Himmel hat jetzt dunkle Schilder, Menütext eine Fläche: lesbar?
- `-probe b.png -mission 2` bis `6`. Zeile „Weg zum Ort geisel“ muss ok sein, sonst passt das Wegenetz nicht durch Türen und über Treppen (`NavBau`).
- Nacht und Innenräume: weder schwarz noch taghell, kein Licht durch Wände.
- Bewegt sich der gefallene Schildträger noch Sekunden nach, die Gelenke früher einschlafen lassen.

**4. Nachtflut** `NachtflutBau.Bauen` · `.Programm` → `Build/nachtflut/nachtflut` (`-mission 1..3`)
- Infizierte auf 25 m bei Nacht erkennbar (`lux`, `hell`, `sicht` in `InselBau.Wetter`), Taschenlampe nicht überstrahlt.
- Horde auf Hügeln, am Strand und an Zäunen: niemand hängt. Bildrate mit 40 Infizierten und Gras (`Inselgras.raster`).

**5. Straßenrausch** `StrassenrauschBau.Bauen` · `.Programm` → `Build/strassenrausch/strassenrausch`
- Neon-Look, Combo-Anzeige, Bildrate in s1 auf „schwer“ (bis 18 Gegner).

Ziel je Spiel: 60 Bilder/s im Schnitt bei 1920 × 1080, nie unter 45, höchstens 6,5 GB Grafikspeicher.

Fehler in `Assets/Basis/Repertoire` und `Assets/Basis/Hub` nicht selbst ändern, sondern melden.

## Feinschliff, wenn alle laufen
| Spiel | Offen |
|---|---|
| Rallye | Felsplatten in der Wand an der Schotter-Kuppe stehen wie Regale heraus: dort weglassen oder tief einlassen (`Landschaft`, `Gewaechs.Wand`), sonst `rep:felswand_hoch`. Zuschauer durch die besseren Körper aus `Basis/Figuren` ersetzen (nah), Rückspiegel mit kleinem echten Bild oder dunkler Spiegelung, Aufkleber am Tankdeckel verschieben |
| Häuserkampf | Autos und Trümmer: `rep:` Schutthaufen, Betonbrocken, rissiger Putz; Wracks aus `Basis/Modelle`. Polizeiauto (m2) und PKW nah: Lack, Schmutz, Scheiben, Scheinwerfer und Fugen, heute glatte weiße Fläche. Ball aus Brettern in m4: Plane dahinter einfarbig. Räume am Tag heller (Fensterlicht), MP-Schaft beim Zielen kleiner im Bild |
| Nachtflut | Wald zu dünn und gleich: dichte Gruppen aus `rep:`-Bäumen in 3 bis 4 Arten und Größen mit Unterholz, Insel soll nach Küste aussehen (Meer und Strand vom Start aus sichtbar). Horde in mittlerer Entfernung besser vom Boden absetzen (Mondkante). Unbedingt 60 Bilder/s mit 40 Infizierten halten |
| Sternensprung | Abendrot und Dämmerung: Farbstich zurücknehmen, damit Grün, Pip und Sterne eigene Farben behalten. Ferne Wolkenballen plastischer |
| Schrott-Derby | Innenspiegel mit kleinem echten Bild (halbe Bildrate reicht), Boden im Schatten von oben heller |
| MTB | Bildrate im dichten Wald, dunkler Weg im Kehrenwald, Boden ganz nah, Retro-Stil |
| Alle | Über Full HD rechnet der Hub kleiner und setzt hoch (`HubAufloesung`). Einmal Häuserkampf in allen vier Stilen und Rallye mit `-hubSchaerfe 67` ansehen: Kanten in Comic und Neon müssen genau auf den Dingen liegen, Anzeige scharf |
