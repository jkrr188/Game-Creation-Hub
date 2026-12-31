# Motocross: Prüfliste für den ersten Lauf auf dem Laptop

Stand 31.12.2026. Alles seit 83e64e0 (Physik, Klang, Licht, Strecken, Werkstatt, Einstellungen) ist nur ohne Unity geprüft: Es übersetzt, und die Rechentests sind grün. Shader, Bilder, Ton und Bildrate hat noch niemand gesehen. Von oben nach unten abarbeiten, bei einem Fehler in 1 oder 2 erst beheben.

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
- Im Log suchen: `Shader error`, `Exception`, `fehlt`, `nicht gebaut`. Je Strecke muss eine Zeile `STRASSE Motocross … fertig in` stehen, dazu `BIKES`, `SCHLAMM`, `FERNE`, `ENDURO`, bei Freeride auch `HOLZ`.
- Zuerst verdächtig bei Shaderfehlern: `Kleid.shader` (Outfits), `PflanzeDaten.hlsl`.

## 2. Läuft es überhaupt?
Mit `Build/motocross/motocross`:
```
motocross -batchmode -nographics -fahrtest fahrtest.txt
motocross -probe probe.png
motocross -menue menue.png
```
`probe.txt` darf keinen Fehler melden. Alle Menübilder ansehen: Schrift schräg und scharf, nichts abgeschnitten, Vorschaufotos und Ladebild nicht zu dunkel.

## 3. Klicken (rund 10 Minuten)
1. Menü mit der Maus, auch bei Auflösung 1080p auf dem 1440p-Bildschirm: Klicks treffen den Knopf unter dem Zeiger.
2. Freeride, mit C in die Ego-Sicht, Pause, Werkstatt und zurück, dann ins Hauptmenü: Brillenrahmen und Spritzer liegen nie über Menü oder Werkstatt.
3. Einstellungen, Kamera, „Brillenrahmen“ aus und an.
4. Werkstatt: jedes Bike, jeder Steckplatz, jedes Outfit samt Brille. Jede Wahl ist sichtbar und bleibt nach dem Neustart.
5. T durch alle vier Stile und zurück: Fahrer, Brille und Bike behalten ihre Farben.
6. Einstellungen, Tasten: Taste umbelegen, dabei den Reiter wechseln. Der nächste Tastendruck darf nichts umbelegen.
7. F8 aus der Fahrt, aus der Pause und aus der Werkstatt. Danach geht es an derselben Stelle weiter, aus Pause und Werkstatt angehalten.

## 4. Ansehen
Bilder: `Unity -batchmode -force-vulkan -projectPath . -executeMethod MotocrossBau.Bilder -fotos <ordner>` (ohne `-quit`), aus dem Programm `motocross -strecke freeride -fotos <ordner> -punkte -bild 2560x1440`. Vergleich: `docs/bilder/unity/mx-neu5-*.jpg`.
- **Ego:** Arme, Handschuhe und Zeigefinger am Hebel stimmen, der Brillenrahmen ist unten nur eine dünne Leiste.
- **Bikes:** Detailstufen wechseln unauffällig (eigenes ab 9 m, Gegner ab 2,6 m), auch bei Sichtweite 40 %. Getunte Teile werden schmutzig. Geist und Gegner haben die richtigen Farben.
- **Werkstatt:** Bike nicht überstrahlt, Kamera steckt in nichts. Beim Fahren sind die vier Lichter aus.
- **Gipfel im Freeride:** Rampe, Hütte, Holzstapel, Wegweiser. Räder liegen auf den Brettern, weder schweben noch versinken. Dasselbe bei Holzwänden, Felsstufen und Knüppeldamm.
- **Berge:** Fels, Schneereste und Baumgrenze sauber, keine Naht, kein Flimmern.
- **Licht je Strecke:** Wald und Grube brennen nicht aus, Grubenschatten nicht violett, Freeride nicht zu dunkel.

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

Zu langsam: denselben Aufruf mit `-reihe`, das zeigt, welcher Teil wie viel kostet. Zuerst verdächtig sind die Bergbilder und die engeren Trails. Die Werkstatt mit vier Flächenlichtern mit „Bildrate anzeigen“ ansehen (Menüs sind auf 72 begrenzt), unter 60 ein Licht streichen.

## 6. Hören und fühlen (mit Controller)
- Fünf Bikes klar verschieden, Auspuff-Teile hörbar, Anlasser und Einbautöne in der Werkstatt nicht zu laut, Atem im Helm dezent, kein Knacken bei Reglern über 100 %.
- In der Werkstatt nach einer Fahrt durch Matsch: keine Fahrgeräusche mehr unter dem Motor.
- Vorderrad klappt nur bei echten Fehlern ein, Drift lässt sich halten, Seitenhang ist beherrschbar, Vibration am Begrenzer nicht nervig.
