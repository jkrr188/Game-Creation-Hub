# Drei Spiele zum ersten Mal in Unity bauen (Laptop)

Häuserkampf mit Mission 1, Rallye „Pass 17“ und MTB „Falllinie“ sind fertig geschrieben, auf Typfehler geprüft und ohne Unity durchgerechnet. **In Unity lief davon noch nichts.** Ziel: alle drei gebaut, angesehen, spielbar, gepusht.

## Regeln
- Eigener Worktree, js Ordner bleibt unberührt. Kein sudo, keine Dateien von j löschen, mindestens 15 GB frei lassen.
- Jeder Unity-Aufruf beginnt mit `flock /tmp/gch-unity.lock …`, immer nur einer. Wartet der Brettspiel-Bau (Inselreiche), darf er zwischen zwei Spielen vor.
- Reihenfolge: Häuserkampf, Rallye, MTB. **Nach jedem Spiel sofort pushen und melden**, nicht auf das letzte warten.
- Fehler gleich im Code beheben (kleine, saubere Änderungen). Hängt etwas länger als 20 Minuten, aufschreiben und weiter.
- Gemeinsames (`Assets/Basis/Repertoire`, `Assets/Basis/Hub`) nicht ändern.
- Die geladenen Modelle vom Nachmittag (`Assets/Basis/Modelle`, 213 MB) bleiben auf ihrem Zweig, nicht hineinmischen.

## Je Spiel
1. Bauen (`bauen` aus `spiel.json`), Protokoll nach `error`, `Shader error`, `fehlt` durchsuchen. Rosa Flächen = Shader-Fehler.
2. Bilder machen und **wirklich ansehen**: Maßstab, schwebende Teile, falsche Achsen, Löcher, zu hell/dunkel, billige Flächen.
3. Programm bauen (`programm`), Prüflauf, Bildrate messen. Ziel: 60 Bilder/s im Schnitt bei 1920 × 1080, nie unter 45.
4. Die 6 bis 8 besten Bilder als JPG nach `docs/bilder/unity/<slug>-*.jpg`, das schönste als `vorschau.jpg` neben `spiel.json`.
5. Alles samt neuer `.meta`-Dateien pushen, Kurzbericht mit ehrlicher Mängelliste, größte Wirkung zuerst.

| | Häuserkampf | Rallye | MTB |
|---|---|---|---|
| Bauen | `Strasse.Bauen` | `Rallye.RallyeBau.Bauen` | `Falllinie.FalllinieBau.Bauen` |
| Programm | `Strasse.Programm` → `Build/Haeuserkampf/` | `Rallye.RallyeBau.Programm` → `Build/rallye/` | `Falllinie.FalllinieBau.Programm` → `Build/falllinie/` |
| Prüfen | `-probe <bild.png>` (mit Fenster, spielt die ganze Mission, Zeilen `PROBE` in `.txt`) | `-strecke 0`, `1`, `2` mit `-probe`; `-rallyetest <datei>` | `-probe`; `-batchmode -nographics -mtbtest <datei>` |
| Bilder | `-fotos <ordner> -nur menue,huefte,visier,gegner,gefecht,ergebnis`, dazu einmal `-stil retro` | `-strecke 0..2 -fotos <ordner>`, einmal `-stil retro` | `-fotos <ordner>` |
| Messen | `-messen <datei>` | `-strecke 0..2 -messen <datei>` | `-messen <datei>` |

## Worauf achten
**Häuserkampf**
- Protokollzeile `KI Wegenetz: … Hindernisse, … Deckungspunkte` muss dreistellig viele Deckungspunkte haben, sonst laufen Gegner nur geradeaus.
- Ego-Sicht: Waffe und beide Hände sauber im Bild, Visier genau auf der Bildmitte, Mündungsfeuer an der Mündung, Hülsen fliegen nach rechts.
- Gegner: stehen auf dem Boden, Gewehr in beiden Händen, laufen ohne Rutschen. Tote fallen als Ragdoll (noch nie simuliert): kein Zittern, kein Wegfliegen.
- Retro (Taste T): 360 Zeilen, Gegner auf 50 m gut erkennbar. Das Fadenkreuz bleibt scharf.
- Mission mit dem Testspieler bis zum Ergebnis, danach „nochmal“ ohne Neustart.

**Rallye**
- Bis zu 30.000 Pflanzen: bei zu wenig Bildern zuerst dort kürzen (`Landschaft.Bepflanzen`), dann Schattenweite.
- Cockpit: Hände am Lenkrad, Anzeigen lesbar, Dach verdeckt nicht die Sicht. Schrift am Auto nicht gespiegelt.
- Ansagen des Beifahrers hörbar und rechtzeitig, Staub bzw. Schnee hinter dem Wagen.

**MTB**
- Drei Gelände in einer Szene: Speicher der Grafikkarte im Blick behalten (höchstens 6 GB), sonst nur das gewählte aktiv laden.
- Lenker und Hände in jedem Ego-Bild, Reifen auf dem Boden, Tore stehen richtig herum, Wald dicht, aber die Linie erkennbar.
- Weite Berge ohne Kante, Lichtstrahlen dezent.

## Fertig, wenn
alle drei Programme starten, je Spiel eine Prüfung durchläuft, Bilder und Messwerte da sind und alles auf dem eigenen Zweig liegt.
