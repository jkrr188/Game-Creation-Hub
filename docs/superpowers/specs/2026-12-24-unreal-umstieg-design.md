# Umstieg auf Unreal Engine 5.9 – Design

Stand: 24.12.2026 · Von j entschieden: alle Spiele und alle künftigen neuen Spiele nach Unreal, wegen der Grafik. Alles andere hier sind Vorschläge von Claude und noch änderbar.

## 1. Ziel

Die Spiele sollen aussehen, wie es nur Unreal kann (Lumen-Licht, Nanite-Modelle), und auf js Laptop flüssig laufen: RTX 4060 Laptop, 8 GB Grafikspeicher, 32 GB RAM.

**Nicht-Ziele:** Browser- und Handy-Versionen der neuen Spiele. Der Web-Export von 5.9 ist experimentell und kann kein Nanite, keine Virtual Shadow Maps und kein Hardware-Raytracing.

**Fehlschlag wäre:** ein Unreal-Spiel, das nicht klar besser aussieht als die Browser-Version, oder ein Editor, der ständig abstürzt.

## 2. Wege

| Weg | Dafür | Dagegen |
|---|---|---|
| **A. Unreal unter Ubuntu (gewählt)** | Spielwerk, Claude Code und Repo sind schon dort | Unter 5.8 gab es Vulkan-Abstürze mit NVIDIA; für 5.9 ist keine Behebung bestätigt |
| B. Unreal unter Windows (Ausweichplan) | Epics Hauptplattform, DirectX 12, Epic-Launcher mit Fab | Auf dem Laptop ist kein Windows (geprüft 24.12.), der Hub müsste mit umziehen |
| C. Unreal mit Web-Export | Läuft weiter im Hub-Fenster | Verliert genau die Grafik, um die es geht |

Von Ubuntu aus entstehen nur Linux-Spiele. Windows-Versionen zum Weitergeben brauchen später einen Windows-Rechner.

## 3. Aufbau

- **Ein Unreal-Projekt für alle Spiele:** `unreal/Spielwerk/`, je Spiel ein Bereich `Content/Spiele/<Name>/`. Modelle, Shader und Waffen-Code gibt es so nur einmal auf der Platte. Nachteil: Ein Fehler im gemeinsamen C++ trifft alle Spiele, deshalb wird vor jedem Speichern gebaut.
- **Spiellogik in C++**, Werte aus JSON. Text lässt sich in Git vergleichen und von Claude sicher ändern, Blueprints nicht.
- **Level entstehen per Skript** (Python im Editor) aus `unreal/Spielwerk/Daten/`. Straße neu bauen heißt: Skript neu starten.
- **Daten aus den Browser-Spielen:** `tools/unreal/export-haeuserkampf.mjs` liefert schon Straße von Mission 1, Waffen, Aufsätze, Gegner und alle sechs Missionstexte in Unreal-Maßen.
- **Claude im Editor:** Unreal MCP (experimentell, nur lokal, `http://127.0.0.1:8000/mcp`) plus Epics Claude-Code-Plugin `unreal-engine-skills-for-claude-code`. Damit sieht Claude die Szene und macht Bilder. Der MCP-Server hat keine Anmeldung, jedes Programm auf dem Laptop könnte ihn nutzen.
- **Modelle:** zuerst Fab und die vorhandene CC0-Bibliothek. Fab-Dateien kommen nicht ins Repo (Größe, Lizenz), sondern als Liste mit Link. Kostet ein Modell Geld, entscheidet j vorher.

## 4. Grafikbudget (Startwerte, werden auf dem Laptop gemessen)

- Ziel: 1080p mit TSR, 60 Bilder pro Sekunde im Einsatz.
- Vulkan mit SM6, Lumen zuerst in der Software-Variante. Hardware-Raytracing und MegaLights nur, wenn Speicher und Bildrate reichen.
- Nanite für Häuser, Autos und Trümmer, Virtual Shadow Maps für die Sonne.
- Texturen höchstens 2K, Hände und Waffe 4K. Insgesamt unter 7 GB Grafikspeicher.

## 5. Reihenfolge

| Schritt | Ergebnis | Weiter, wenn |
|---|---|---|
| 0. Laptop-Test | `tools/unreal/pruefen.sh`, Unreal entpackt, Testszene mit Lumen | 30 Minuten ohne Absturz. Sonst Treiber 580 (open) und X11 probieren, dann Weg B |
| 1. Straße | Mission 1 bei Abendlicht, Bilder neben dem Browser-Stand | j findet es klar besser |
| 2. Mission 1 spielbar | Laufen, Gewehr, fünf KORDON-Typen, Ziele, Gegenangriff | j findet das Schießgefühl gut |
| 3. Hub | Unreal-Spiele starten, „Neues Spiel“ legt ein Unreal-Spiel an | – |
| 4. Häuserkampf komplett | Alle Missionen, Waffen, Aufsätze | – |
| 5. Straßenrausch | Gleicher Code wie Häuserkampf, Combo-Regeln | – |
| 6. Pass 17 (Rallye), Falllinie, MX & Trackbuilding | Gemeinsames Gelände, Fahrzeuge, Motorrad | – |
| 7. Nachtflut, Schrott-Derby, Sternensprung | Rest | – |

Jede Browser-Version bleibt spielbar, bis ihr Unreal-Ersatz da ist. Die Gegner bleiben in Art und Verhalten, wie sie sind, bis j etwas anderes sagt.

## 6. Hub (Schritt 3)

- Die Bibliothek zeigt beide Sorten. Ein Unreal-Spiel öffnet ein eigenes Fenster statt der Vorschau.
- „Neues Spiel“ legt einen Bereich in `Content/Spiele/` und eine Startszene an. Bis Schritt 3 legt der Hub weiter Browser-Spiele an.
- Aufträge im Chat laufen mit Unreal MCP. „Fertig“ kommt erst, wenn das Projekt baut und Claude Bilder der Szene angesehen hat.
- Die Regler (`tune`) schreiben in die JSON-Werte, die das Spiel beim Start liest.
- Änderungen am Hub-Code vorher mit dem Hub-Thread abstimmen.

## 7. Offen

- Laptop geprüft am 24.12.: Ubuntu 24.04, Treiber 595 (open), alles passt außer dem freien Platz (47 GB, etwa 150 GB nötig).
- Treiber 595 war bei den Abstürzen mit 5.8 dabei. Stürzt 5.9 ab: zuerst Treiber 580 (open).

## Quellen

- [Linux-Anforderungen 5.9](https://dev.epicgames.com/documentation/unreal-engine/linux-development-requirements-for-unreal-engine)
- [Release Notes 5.9](https://dev.epicgames.com/documentation/unreal-engine/unreal-engine-5-9-release-notes)
- [Unreal MCP](https://dev.epicgames.com/documentation/unreal-engine/unreal-mcp-in-unreal-editor?lang=en-US)
- [Abstürze mit 5.8 unter Linux](https://forums.unrealengine.com/t/ue-5-8-release-instant-vulkan-crash-vk-error-device-lost-on-linux-with-rtx-3090-ti-nvidia-driver/2729632?page=2)
- [Fab unter Linux](https://forums.unrealengine.com/t/how-to-get-assets-from-fab-into-my-project-on-linux/2692390)
