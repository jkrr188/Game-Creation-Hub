# Umstieg auf Unity 6.3 LTS – Design

Stand: 24.12.2026 · Von j entschieden: alle Spiele und alle künftigen neuen Spiele verlassen den Browser, wegen der Grafik. Zuerst war Unreal 5.9 geplant; j hat auf Unity gewechselt, weil Unreal zu viel Platz braucht und Unity kostenlos ist. Alles andere hier sind Vorschläge von Claude und noch änderbar.

## 1. Ziel

Die Spiele sollen deutlich besser aussehen als im Browser und auf js Laptop flüssig laufen: Ubuntu 24.04, RTX 4060 Laptop (8 GB), 32 GB RAM, NVIDIA-Treiber 595, 47 GB frei (geprüft am 24.12.).

**Fehlschlag wäre:** ein Unity-Spiel, das nicht klar besser aussieht als die Browser-Version, oder Kosten, denen j nicht zugestimmt hat.

## 2. Kosten

Unity Personal ist kostenlos, solange Umsatz und Finanzierung in 12 Monaten unter 200.000 USD bleiben. Die Unity CLI ist kostenlos. Der bezahlte „Unity AI Assistant“ wird nicht gebraucht. Kostet ein Modell Geld, entscheidet j vorher.

## 3. Grafik: HDRP

| Weg | Dafür | Dagegen |
|---|---|---|
| **HDRP (gewählt)** | Beste Grafik in Unity: indirektes Licht und Spiegelungen in Echtzeit (SSGI, SSR), DLSS | Nur noch Wartung. In Unity 7 als veraltet markiert, volle Unterstützung laut Unity bis mindestens Ende 2029 |
| URP | Unitys Zukunft, läuft auch auf Handy und im Web | In 6.3 kein SSGI, kein SSR |

- **Grenze unter Ubuntu:** kein Raytracing. Das kann HDRP nur unter Windows und auf Konsolen. An Unreals Lumen-Licht kommt es damit nicht heran.
- Version: Unity 6.3 LTS, Unterstützung bis Dezember 2027.
- Startwerte, werden auf dem Laptop gemessen: 1080p, 60 Bilder pro Sekunde, STP oder DLSS, Texturen höchstens 2K (Hände und Waffe 4K), unter 6,5 GB Grafikspeicher.

## 4. Aufbau

- **Ein Unity-Projekt für alle Spiele:** `unity/GameCreationHub/`, je Spiel ein Ordner `Assets/Spiele/<Name>/`. Modelle, Shader und Waffen-Code liegen so nur einmal auf der Platte. Nachteil: Ein Fehler im gemeinsamen Code trifft alle Spiele, deshalb wird vor jedem Speichern gebaut.
- **Spiellogik in C#**, Werte aus JSON.
- **Level entstehen per Editor-Skript** aus `Assets/Daten/`. `tools/unity/export-haeuserkampf.mjs` liefert schon Straße von Mission 1, Waffen, Aufsätze, Gegner und alle sechs Missionstexte.
- **Claude im Editor:** Unity CLI mit dem Paket `com.unity.pipeline` (noch experimentell). `unity eval` führt C# im offenen Editor aus, `unity test` und `unity build` prüfen. Reicht das nicht, gibt es das freie „MCP for Unity“ (MIT).
- **Modelle:** zuerst die vorhandene CC0-Bibliothek und freie CC0-Modelle, dann der Asset Store. Dateien aus dem Asset Store kommen nie ins Repo, denn es ist öffentlich. Im Repo steht nur eine Liste mit Link.

## 5. Qualität und Tempo

Vorgabe von j (24.12.): Grafik und Spielgefühl fast auf AAA-Niveau, aber keine 2–3 Stunden Arbeit pro Auftrag. Beides soll von Anfang an zusammen gedacht sein.

**Gemeinsame Basis statt jedes Mal neu** (`Assets/Basis/`). Verbesserungen dort helfen allen Spielen:
- Licht und Kamera: fertige Stimmungen (Tag, Abend, Nacht, Regen) mit Belichtung, Nebel und Nachbearbeitung
- Material: geprüfte Oberflächen mit Schmutz, Nässe und Abnutzung
- Figuren: Laufen, Zielen, Treffer, Ragdoll
- Waffen: Rückstoß, Mündungsfeuer, Einschläge, Klang
- Fahren: Reifen, Federung, Gelände, Staub (für Rallye, MTB und Motocross)

**Fertige Modelle vor selbst gebauten.** Autos, Figuren, Pflanzen und Trümmer kommen aus freien Quellen mit passender Lizenz. Skripte bauen, was sich wiederholt: Straßen, Häuserreihen, Strecken.

**Zeitrahmen je Auftrag** (Zielwerte, werden gemessen):

| Auftrag | Ziel |
|---|---|
| Wert, Farbe, kleiner Fehler | bis 5 Minuten |
| Neue Waffe, neuer Gegner, neuer Ort | bis 30 Minuten |
| Große Etappe, etwa eine Mission oder Strecke | bis 60 Minuten, danach immer ein spielbarer Stand mit Bildern |

Passt etwas nicht in 60 Minuten, wird es vorher in Etappen geteilt.

**Qualitätsprüfung vor jedem „Fertig“:** feste Kamerapunkte je Spiel, Bilder ansehen, höchstens zwei gezielte Runden nachbessern, die größte Wirkung zuerst. Dazu Bildrate und Grafikspeicher messen. Kein Dauer-Feilen.

## 6. Reihenfolge

Von j am 24.12. neu festgelegt: erst Hub und Motocross, dann Pause. Alles darunter wartet, bis j sich meldet.

| Schritt | Ergebnis | Stand |
|---|---|---|
| 0. Einrichten | Unity CLI, Editor 6.3, HDRP | fertig |
| 1. Häuserkampf-Straße | Mission 1 bei Abendlicht, begehbar | fertig, 65–80 Bilder/s in Full HD (`docs/bilder/unity/`) |
| 2. Hub | Unity-Spiele starten, neu anlegen und im Chat ändern | fertig |
| 3. Motocross | Etappe 1 Fahrgefühl, Etappe 2 Grafik, Staub, Ton (`2026-12-24-motocross-etappe-2.md`) | fertig (PR 44) |
| 4. Mission 1 spielbar | Laufen, Gewehr, fünf KORDON-Typen, Ziele, Gegenangriff; bessere Autos und Trümmer | fertig (PR 51), Autos und Trümmer im Feinschliff |
| 5. Häuserkampf komplett | Alle Missionen, Waffen, Aufsätze | fertig (PR 55), 72–81 Bilder/s |
| 6. Pass 17 (Rallye), Falllinie (MTB) | auf der Gelände- und Fahrbasis aus Motocross | fertig (PR 51) |
| 7. Straßenrausch, Nachtflut, Schrott-Derby, Sternensprung | Rest | Schrott-Derby (PR 53), Sternensprung (PR 54), Nachtflut (PR 56) fertig; Straßenrausch in Arbeit |

Jede Browser-Version bleibt spielbar, bis ihr Ersatz da ist. Die Gegner bleiben in Art und Verhalten, wie sie sind, bis j etwas anderes sagt.

## 7. Hub (Schritt 2)

- Die Bibliothek zeigt beide Sorten. Ein Unity-Spiel öffnet ein eigenes Fenster statt der Vorschau.
- „Neues Spiel“ legt einen Ordner in `Assets/Spiele/` und eine Startszene an. Bis dahin legt der Hub weiter Browser-Spiele an.
- Zeitrahmen und Qualitätsprüfung aus Abschnitt 5 gelten auch für Aufträge im Hub.
- „Fertig“ kommt erst, wenn das Projekt baut und Claude Bilder der Szene angesehen hat.
- Die Regler (`tune`) schreiben in die JSON-Werte, die das Spiel liest.
- Änderungen am Hub-Code vorher mit dem Hub-Thread abstimmen.

## Quellen

- [Unity Personal](https://unity.com/products/unity-personal)
- [Anforderungen Unity 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements)
- [Vergleich URP und HDRP](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/feature-comparison)
- [Zukunft von HDRP](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908)
- [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli), [kostenlos auch für Personal](https://dev.to/indiebots/unitys-mcp-server-is-deprecated-what-to-use-instead-2026-3khl)
