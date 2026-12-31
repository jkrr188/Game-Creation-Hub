# Motocross: Prüfliste für den ersten Lauf auf dem Laptop

Stand 31.12.2026. Alles aus den Nachtrunden 9 bis 12 (Physik, Klang, Licht, Strecken, Park-Boden, bewegte Bike-Teile, Schattennetze, Outfits, Werkstatt, Einstellungen) ist nur ohne Unity geprüft: Es übersetzt, und die Rechentests sind grün. Shader, Bilder, Ton und Bildrate hat noch niemand gesehen. Von oben nach unten abarbeiten, bei einem Fehler in 1 oder 2 erst beheben.

## 1. Bauen (sonst geht nichts weiter)
Vom Projektordner aus:
```
node tools/unity/repertoire.mjs laden --spiel motocross
node unity/werkzeuge/uebersetzen/pruefe.mjs
```
Dann in `unity/GameCreationHub` (`Unity` = Pfad zum Editor, vor jeden Aufruf `__NV_PRIME_RENDER_OFFLOAD=1 __VK_LAYER_NV_optimus=NVIDIA_only`):
```
Unity -batchmode -quit -force-vulkan -projectPath . -executeMethod MotocrossBau.Bauen -hubSzenen freeride -logFile freeride.txt
Unity -batchmode -quit -force-vulkan -projectPath . -executeMethod MotocrossBau.Bauen -logFile bau.txt
Unity -batchmode -quit -force-vulkan -projectPath . -executeMethod MotocrossBau.Programm -logFile programm.txt
```
- Erst Freeride allein: Dort steckt fast alles Neue (Holzbauten, Trails, Berge), ein Fehler zeigt sich so am schnellsten.
- Der erste Bau dauert deutlich länger: Heide, Grube und Freeride rechnen je drei Bergbilder mit 16384 Punkten Breite. Danach liegen sie fertig da.
- Im Log suchen: `Shader error`, `Exception`, `fehlt`, `nicht gebaut`. Je Strecke muss eine Zeile `STRASSE Motocross … fertig in` stehen, dazu `BIKES`, `SCHLAMM`, `BODEN`, `ENDURO`, `FERNE` (außer Wald), bei Freeride auch `HOLZ` und `… Waldwurzeln in … Netzen` mit mehr als 0. `BIKES LOD` und `BODEN Detailstufen` sind Warnungen: Dann fehlen Detailstufen, das kostet Bildrate.
- Alle vier Szenen müssen neu gebaut sein: Bewegte Teile, Schattennetze und der Waldboden stecken in der Szene, eine alte zeigt sie nicht.
- Zuerst verdächtig bei Shaderfehlern: `Kleid.shader` (Outfits), `PflanzeDaten.hlsl`.

## 2. Läuft es überhaupt?
Mit `Build/motocross/motocross`:
```
motocross -batchmode -nographics -fahrtest fahrtest.txt
motocross -probe probe.png
motocross -menue menue.png
```
`probe.txt` darf keinen Fehler melden. Alle Menübilder ansehen: Schrift schräg und scharf, nichts abgeschnitten, Vorschaufotos und Ladebild nicht zu dunkel.

## 3. Klicken (rund 15 Minuten)
1. Menü mit der Maus, auch bei Auflösung 1080p auf dem 1440p-Bildschirm: Klicks treffen den Knopf unter dem Zeiger.
2. Freeride, mit C in die Ego-Sicht, Pause, Werkstatt und zurück, dann ins Hauptmenü: Brillenrahmen und Spritzer liegen nie über Menü oder Werkstatt.
3. Einstellungen, Kamera, „Brillenrahmen“ aus und an.
4. Werkstatt: jedes Bike, jeder Steckplatz (auch „Übersetzung“: andere Kette), jedes Outfit samt Brille. Jede Wahl ist sichtbar und bleibt nach dem Neustart.
5. Outfits schnell durchblättern: Das Muster darf kurz weich sein, nach höchstens 2 Sekunden ist es scharf. Dann fahren und mehrmals C drücken, auch nach einem Sturz: Die Ego-Arme tragen immer das gewählte Outfit, nie grau, kein Ruck beim Wechsel.
6. Park-Events: „Kammflug-Whips“ und „Enduro-Zeitjagd“ starten beim Durchfahren des Tors. Bei der Zeitjagd zeigt die Zeile oben Tor, Meter und Richtung, alle fünf Kontrollpunkte melden sich, ein verpasster kostet 5 Sekunden. Das Schild mit dem Weg ist lesbar und zeigt in die richtige Richtung. Danach stehen beide Medaillen im Menü.
7. Rennen und Geisterjagd mitten in der Fahrt neu starten: Gegner und Geist ziehen keine Rauchfahne hinter sich her.
8. T durch alle vier Stile und zurück: Fahrer, Brille und Bike behalten ihre Farben.
9. Einstellungen, Tasten: Taste umbelegen, dabei den Reiter wechseln. Der nächste Tastendruck darf nichts umbelegen.
10. F8 aus der Fahrt, aus der Pause und aus der Werkstatt. Danach geht es an derselben Stelle weiter, aus Pause und Werkstatt angehalten.

## 4. Ansehen
Bilder: `Unity -batchmode -force-vulkan -projectPath . -executeMethod MotocrossBau.Bilder -fotos <ordner>` (ohne `-quit`), aus dem Programm `motocross -strecke freeride -fotos <ordner> -punkte -bild 2560x1440`. Vergleich: `docs/bilder/unity/mx-neu5-*.jpg`.
- **Ego:** Arme, Handschuhe und Zeigefinger am Hebel stimmen, der Brillenrahmen ist unten nur eine dünne Leiste.
- **Bewegte Teile (nah, am besten in der Werkstatt und in der Ego-Sicht):** Bremse und Kupplung ziehen Hebel und Finger zusammen, der Gasgriff dreht. Die Kette läuft beim Rollen vorwärts und springt nicht, auch nicht beim langsamen Anfahren. Feder und Umlenkung bleiben beim Einfedern verbunden.
- **Rauch:** Zweitakter blaue Fahne, Viertakter fast nichts und beim Gaswegnehmen ein paar Puffer, Elektrobike keiner. Er kommt aus dem Auspuffende, nicht daneben.
- **Schatten der Bikes:** Umriss passt zu Bike und Tuningteilen, keine Löcher, keine dunklen Flecken auf dem Bike selbst. Kein graues, klobiges zweites Bike im Bild, auch nicht beim Geist, bei fernen Gegnern und bei den fünf geparkten Bikes. Das wäre ein sichtbares Schattennetz.
- **Bikes:** Detailstufen wechseln unauffällig (eigenes ab 9 m, Gegner ab 2,6 m, geparkte ab 5 m), auch bei Sichtweite 40 %. Getunte Teile werden schmutzig. Geist und Gegner haben die richtigen Farben.
- **Werkstatt:** Bike nicht überstrahlt, Kamera steckt in nichts. Beim Fahren sind die vier Lichter aus.
- **Gipfel im Freeride:** Rampe, Hütte, Holzstapel, Wegweiser. Räder liegen auf den Brettern, weder schweben noch versinken. Dasselbe bei Holzwänden, Felsstufen und Knüppeldamm. Ab 45 m blendet die einfache Fassung ohne Sprung ein.
- **Park-Boden:** ausgefahrene Spuren, im Wald Nadeln, am Grat Fels, am Bach feuchter Lehm. Keine gerade Kante alle 32 m zwischen Wald- und Wiesenboden, nah und fern gleiche Farbe. Wurzeln liegen auf dem Boden und schweben nicht. Sprungkanten sind glatt.
- **Tore:** Namen auf den Tüchern lesbar, grünes Tor für die Whips, „KONTROLLPUNKT“ und „ZIEL“ richtig herum, keine zwei Tore ineinander.
- **Berge:** Fels, Schneereste und Baumgrenze sauber, keine Naht. Der Bergwald flimmert beim Fahren nicht, ferne Bäume sind im Gegenlicht nicht weiß.
- **Wiesen:** ferne Kuppen haben Flecken, Hecken und Fahrspuren, aber nicht zu braun. Mähbahnen flimmern nicht, der Übergang ins Hügelland ist weich. Durch Holzbauten wächst nichts.
- **Bilder in der Werkstatt:** Bikes und Outfits hell genug, saubere Ränder, der Werksfahrer wechselt mit dem Bike.
- **Licht je Strecke:** Wald und Grube brennen nicht aus, Grubenschatten nicht violett, Freeride auch im Schatten lesbar (sonst `aufhellung` erhöhen), Himmel über der Grube blau (sonst `himmelsblick` auf .55).

## 5. Messen
```
motocross -batchmode -force-vulkan -event gipfel -messen heide.txt -guete ausgewogen -dauer 60
```
So wie bei den alten Werten: immer 2560×1440, ohne Fenster, mit Gegnern. Ebenso mit `-event grube`, `-event wald` und `-strecke freeride`. Netzteil dran, sonst nichts offen. Zwei gleiche Läufe weichen bis zu 6 Bilder/s ab.

| Strecke | Schnitt mindestens | langsamstes 1 % |
|---|---|---|
| Heide | 93 | 65 |
| Freeride | 101 | 70 |
| Grube | 119 | 78 |
| Wald | 102 | 69 |

**Ladezeit:** vom Klick auf „Freeride“ bis zum Fahren stoppen, zweimal (das zweite Mal zählt). Der Park rechnet jetzt beim Laden seinen Bodenplan aus dem Wald. Über 10 Sekunden oder deutlich länger als die Heide: melden.

Zu langsam: denselben Aufruf mit `-reihe`, das zeigt, welcher Teil wie viel kostet. Zuerst verdächtig sind das zweite Bodenmaterial im Park, die Bergbilder und die engeren Trails. Die Schattennetze sollten Zeit sparen, vor allem mit Gegnern. Die Werkstatt mit vier Flächenlichtern mit „Bildrate anzeigen“ ansehen (Menüs sind auf 72 begrenzt), unter 60 ein Licht streichen.

## 6. Hören und fühlen (mit Controller)
- Fünf Bikes klar verschieden, Auspuff-Teile hörbar, Anlasser und Einbautöne in der Werkstatt nicht zu laut, Atem im Helm dezent, kein Knacken bei Reglern über 100 %.
- In der Werkstatt nach einer Fahrt durch Matsch: keine Fahrgeräusche mehr unter dem Motor.
- Vorderrad klappt nur bei echten Fehlern ein, Drift lässt sich halten, Seitenhang ist beherrschbar, Vibration am Begrenzer nicht nervig.
- Park: Bremszonen und Wurzeln spürt man, sie hebeln aber nicht über den Lenker. Auf Brettern rollt es ruhig.
