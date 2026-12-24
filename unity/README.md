# Unity-Fassung (Häuserkampf, Mission 1)

Unity 6000.3.31f1, HDRP, Vulkan, linearer Farbraum. Projekt: `unity/GameCreationHub`. Plan: `docs/superpowers/specs/2026-12-24-unity-umstieg-design.md`.

## Zum ersten Mal öffnen
1. Projekt in Unity öffnen (`Add project from disk`). Der erste Import dauert ein paar Minuten.
2. Menü **Häuserkampf → Straße neu bauen** (etwa 1 Minute). Danach `Assets/Erzeugt/Strasse.unity` öffnen und Play drücken.

Laufen mit WASD, Umsehen mit der Maus, Umschalt = rennen, F1 = Bildrate, Esc = Maus frei.

## Was wo liegt
- `Assets/Daten/haeuserkampf/strasse-m1.json`: Vorgabe aus dem Browser-Spiel (Meter, X = Ost, Z = Nord).
- `Assets/Spiele/Haeuserkampf/Editor/`: Bau-Skripte. `Strasse.cs` steuert alles, `Haus.cs`, `Autos.cs`, `Requisiten.cs` bauen die Netze, `Materialien.cs` und `Licht.cs` das Aussehen.
- `Assets/Spiele/Haeuserkampf/CC0/`: fremde Modelle und Texturen (nur CC0, Quellen in `CREDITS.md`), nachladen mit `node tools/unity/cc0-laden.mjs`.
- `Assets/Spiele/Haeuserkampf/Texturen/`: eigene Texturen, neu rechnen mit `python3 tools/unity/texturen.py [abschnitt …]`.
- `Assets/Erzeugt/`: Ergebnis des Bau-Skripts, nicht im Repo. Nie von Hand ändern, der nächste Bau überschreibt es.

## Ohne Fenster (Unity = Pfad zum Editor, in `unity/GameCreationHub`)
| Zweck | Aufruf |
|---|---|
| Straße bauen | `Unity -batchmode -quit -force-vulkan -projectPath . -executeMethod Strasse.Bauen` |
| Nur Licht und Materialien | `… -executeMethod Strasse.NurLicht` |
| Bilder 1920 × 1080 | `Unity -batchmode -force-vulkan -projectPath . -executeMethod Strasse.Bilder -fotos <ordner> [-nur start,mitte]` (ohne `-quit`) |
| Programm bauen | `… -quit … -executeMethod Strasse.Programm` → `Build/Haeuserkampf/` |
| Laufen prüfen | `Build/Haeuserkampf/Haeuserkampf -batchmode -laufprobe` |
| Bildrate messen | `Build/Haeuserkampf/Haeuserkampf -messen <datei>` |

Auf dem Laptop rechnet die NVIDIA-Karte nur mit `__NV_PRIME_RENDER_OFFLOAD=1 __VK_LAYER_NV_optimus=NVIDIA_only` davor.
