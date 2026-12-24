# Modelle für die Unity-Spiele

Alles GLB, Farbe/Normal höchstens 2K, Lizenz CC0 oder CC-BY 4.0. Genaue Teile, Animationen und Quelle stehen je Modell in `herkunft.json`. Diese Liste schreibt `unity/werkzeuge/modell-liste.py`.

## Waffen (`waffen/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `gewehr_ak` | 9.152 | 4.1 | 0.88 · 0.27 · 0.06 | – | – | 31 |  |
| `gewehr_ar15_teile` | 62.029 | 7.1 | 0.06 · 0.29 · 0.95 | – | – | 49 |  |
| `gewehr_hk416` | 30.088 | 5.6 | 0.89 · 0.26 · 0.23 | – | – | 2 | Reservemagazin und zwei Patronen liegen daneben, alles ein Netz |
| `gewehr_m4_ego` | 14.814 | 4.1 | 0.43 · 0.41 · 0.98 | 56 | Draw, Reload, Fire, Reload_Empty, Holster | 11 | Ego-Arme mit Handschuhen, Magazin, Verschluss und Abzug getrennt; beste Wahl für das Sturmgewehr |
| `mp_ego` | 29.282 | 10.3 | 0.81 · 0.78 · 1.17 | 83 | KDW_DPose_Idle, KDW_Draw, KDW_Ispect, KDW_Reload_fast, KDW_Reload_full, KDW_Run, KDW_Shot, KDW_Walk | 4 | Arme mit Handschuhen und Knochen, zwei Magazine getrennt |
| `pistole_ego` | 32.670 | 8.0 | 0.58 · 0.30 · 0.64 | 81 | FPS_Pistol_Idle, FPS_Pistol_Walk, FPS_Pistol_Fire, FPS_Pistol_Reload_easy, FPS_Pistol_Reload_full | 4 | Arme mit Handschuhen und Knochen, Pistole, Nachladen |
| `pistole_g19` | 20.382 | 4.4 | 0.28 · 0.20 · 0.57 | – | – | 2 | zwei Pistolen und zwei Magazine nebeneinander in einem Netz |
| `schrotflinte_ego` | 45.748 | 9.8 | 0.50 · 0.87 · 1.13 | 60 | M4_Idle, M4_Walk, M4_Run, M4_Fire, M4_Fire_LastRoundCheck, M4_ReloadOne_type1, M4_ReloadFull_type1, M4_ReloadOne_type2 | 6 | Arme mit Hartknöchel-Handschuhen; Waffe war im Original 100-fach zu groß, behoben. Kleiner Markenschriftzug an der Seite |

## Ego-Arme ohne Waffe (`arme/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `arme_schwarz` | 4.760 | 1.3 | 0.50 · 0.29 · 0.65 | – | – | 1 |  |
| `handschuh_taktisch` | 4.354 | 4.9 | 0.56 · 0.70 · 0.17 | 47 | – | 2 |  |

## Figuren und Schilde (`figuren/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `polizist_swat` | 106.711 | 14.7 | 0.71 · 1.85 · 0.66 | 66 | Animation | 42 |  |
| `scharfschuetze_tarn` | 10.464 | 1.7 | 1.43 · 1.80 · 0.36 | – | – | 5 | ohne Knochen, T-Pose |
| `schild_polizei` | 1.614 | 3.6 | 0.66 · 1.10 · 0.10 | – | – | 4 |  |
| `schilde` | 6.394 | 2.3 | 2.60 · 1.20 · 0.11 | – | – | 3 |  |
| `soldat_spezialkraft` | 71.803 | 8.2 | 0.76 · 1.88 · 0.68 | 65 | – | 34 | mit Gewehr in der Hand; Knochen, aber keine Animation |
| `soldat_volle_ausruestung` | 84.154 | 8.9 | 0.85 · 1.88 · 0.56 | 114 | Mark_Idle_Pose | 23 |  |

Zusammen 16 Modelle, 99 MB.
