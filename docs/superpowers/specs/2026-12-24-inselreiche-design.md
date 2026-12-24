# Inselreiche – Brettspiel für zwei Teams an einem Laptop

Wunsch von j (24.12.2026): ein Spiel in der Art von Siedler/Risiko für vier Erwachsene, 2 gegen 2, Brettspiel-Stimmung, der Laptop wird zum anderen Team gedreht (180 oder 150 Grad), niemand kann schummeln, „geile Karte oder Hologramm, alles Schickimicki“, „etwas, was man ohne Laptop nicht machen könnte“. Regeln, Namen und Grafik sind eigene.

## Was nur am Laptop geht
- Die Insel lebt: Wetter und Tageszeit ziehen auf, ändern Licht und Ernte, die Vorhersage zeigt zwei Züge voraus.
- Hologramm: Die Insel steigt aus der Seekarte, Bauten erscheinen erst als Licht und werden dann fest, Schlachten laufen als Lichtfiguren über dem Feld.
- Die Insel ist jedes Mal neu und punktsymmetrisch: Von beiden Seiten des Laptops sieht sie gleich aus, die Kamera dreht beim Übergeben mit.
- Rückblick: Nach dem Drehen läuft der Zug der anderen als kurzer Film. Dazu eine Chronik mit jedem Wurf.
- Ein Drache schläft im Berg in der Mitte und trifft bevorzugt die Führenden.

## Regeln (Zahlen: `Regeln/Typen.cs`, Klasse `Zahlen`)
Ziel: 12 Ruhm. Dorf 1, Burg 2, Wunder je Stufe 1 (höchstens 3), Drachenberg 2, größtes Reich ab 7 Feldern 1, drei zufällige offene Aufträge je 1.

Ein Zug: Wetter und Ernte laufen von selbst (Feld 1, Dorf 2, Burg 3 Waren). Dann beliebig viele Taten, solange die Waren reichen: Feld erschließen, Dorf, Burg, Hafen (Markt 2:1 statt 3:1), Wunder, Ritter ausbilden und verlegen, Markt, Handel mit dem anderen Team, Zauber (Wetter rufen, Blitz, Drachenhorn). Ein Angriffsziel je Zug.

Kampf: Angreifer 1 Würfel je Ritter (höchstens 3, im Nebel +1), Verteidiger 1 je Ritter (höchstens 3), Dorf +1, Burg +2. Seiten: 3 Schwert, 2 Schild, 1 Stern (beides). Schwerter minus gegnerische Schilde = Verluste. Ein Feld ohne Verteidiger fällt an einen lebenden Angreifer mit Treffer. Beute 1 Ware, eine Burg wird zum Dorf, ein Wunder geht verloren. Die Heimat ist uneinnehmbar.

Drache: Glut steigt je Zug und je Kampf um 1, durch das Drachenhorn um 3. Bei 9 fliegt er los: Er verbrennt ein Feld der Führenden (Ritter fallen, Burg wird Dorf, zwei Ernten fallen aus). Zähmen: 3 Treffer in einem Zug gegen 4 Würfel, bringt den Berg, 3 Gold und einen Drachen, der nur noch die Gegner trifft.

Probe ohne Unity: `unity/werkzeuge/inselreiche-test` (Computer gegen Computer). Ziel: 7 bis 11 Runden, wer beginnt gewinnt 45 bis 55 %.

## Aufbau (`Assets/Spiele/inselreiche/`)
| Teil | Aufgabe |
|---|---|
| `Skripte/Regeln/` | Reine Regeln ohne Unity. `Spielstand.Tue(Aktion)` liefert Ereignisse, die Anzeige spielt sie ab, der Rückblick noch einmal |
| `Spiel.cs`, `Tischkamera.cs` | Ablauf, Eingabe, Speichern, Kamera je Seite |
| `Brett*.cs` | Insel, Meer, Gebäude, Ritter, Markierungen, Bau-Hologramm |
| `Kampfbild*.cs`, `Wuerfel*.cs`, `DrachenBild*.cs` | Schlacht, Würfel, Drache |
| `Oberflaeche*.cs`, `UI/` | Anzeigen (UI Toolkit) |
| `WetterBild*.cs`, `Klang*.cs` | Wetter, Licht, Ton |
| `Editor/Bauplan*.cs` | Tisch, Kerzen, Raum, Vorlagen im `Katalog` |

Maßstab: Sechseck mit Radius 1 (`Mass` in `Vertrag.cs`), also etwa zehnfach.

## Look
Miniaturwelt auf einem dunklen Holztisch bei Kerzenlicht: handbemalte Figuren und Häuschen, echte Materialien (Holz, Messing, Pergament, Stein), geringe Schärfentiefe. Das Meer liegt in einem Messingring auf einer alten Seekarte. Hologramme sind cyan mit feinen Abtastzeilen, in Kämpfen in Teamfarbe. Anzeigen: Messing auf dunklem Nussholz, Pergament für Text, Hologramm-Cyan nur für Auswählbares.
