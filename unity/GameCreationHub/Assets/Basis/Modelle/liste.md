# Modelle für die Unity-Spiele

Alles GLB, Farbe/Normal höchstens 2K, Lizenz CC0 oder CC-BY 4.0. Genaue Teile, Animationen und Quelle stehen je Modell in `herkunft.json`. Bilder aller Modelle: `unity/modelle-uebersicht.jpg`. Diese Liste schreibt `unity/werkzeuge/modell-liste.py`.

## Waffen (`waffen/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `dmr` | 27.287 | 3.6 | 1.00 · 0.34 · 0.23 | – | – | 7 | Magazin, Zielfernrohr, Zweibein einzeln |
| `gewehr_ak` | 9.152 | 4.1 | 0.88 · 0.27 · 0.06 | – | – | 31 | 31 Einzelteile |
| `gewehr_ar15_teile` | 62.029 | 7.1 | 0.06 · 0.29 · 0.95 | – | – | 49 | sehr viele Einzelteile: Magazin, Verschluss, Abzug, Visier, Schalldämpfer |
| `gewehr_hk416` | 24.900 | 5.3 | 0.89 · 0.26 · 0.23 | – | – | 2 | Magazin einzeln |
| `gewehr_m4_ego` | 14.814 | 4.1 | 0.43 · 0.41 · 0.98 | 56 | Draw, Reload, Fire, Reload_Empty, Holster | 11 | Ego-Arme mit Handschuhen, Magazin, Verschluss und Abzug getrennt; beste Wahl für das Sturmgewehr |
| `mg` | 26.848 | 3.5 | 0.13 · 0.24 · 1.04 | – | – | 33 | Teile für Animation getrennt |
| `mp5` | 14.248 | 3.8 | 0.07 · 0.27 · 0.68 | – | – | 8 | Magazin, Verschluss, Abzug einzeln |
| `mp_ego` | 29.282 | 11.9 | 0.81 · 0.78 · 1.17 | 83 | KDW_DPose_Idle, KDW_Draw, KDW_Ispect, KDW_Reload_fast, KDW_Reload_full, KDW_Run, KDW_Shot, KDW_Walk | 4 | Arme mit Handschuhen und Knochen, zwei Magazine getrennt |
| `pistole_ego` | 32.670 | 7.5 | 0.58 · 0.30 · 0.64 | 81 | FPS_Pistol_Idle, FPS_Pistol_Walk, FPS_Pistol_Fire, FPS_Pistol_Reload_easy, FPS_Pistol_Reload_full | 4 | Arme mit Handschuhen und Knochen, Pistole, Nachladen |
| `pistole_g19` | 9.080 | 3.7 | 0.28 · 0.20 · 0.57 | – | – | 3 | Magazin und Schlitten einzeln beweglich |
| `raketenwerfer` | 13.594 | 4.6 | 0.16 · 0.31 · 0.95 | – | – | 6 | Rakete einzeln |
| `scharfschuetzengewehr` | 13.087 | 4.4 | 0.08 · 0.23 · 1.18 | – | – | 8 | Verschluss, Magazin, Abzug, Zielfernrohr einzeln |
| `schrotflinte` | 6.202 | 2.9 | 1.00 · 0.20 · 0.04 | – | – | 1 | ein Teil, Repetierflinte |
| `schrotflinte_ego` | 45.748 | 9.8 | 0.50 · 0.87 · 1.13 | 60 | M4_Idle, M4_Walk, M4_Run, M4_Fire, M4_Fire_LastRoundCheck, M4_ReloadOne_type1, M4_ReloadFull_type1, M4_ReloadOne_type2 | 6 | Arme mit Hartknöchel-Handschuhen; Waffe war im Original 100-fach zu groß, behoben. Kleiner Markenschriftzug an der Seite |

## Ego-Arme ohne Waffe (`arme/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `arme_schwarz` | 4.760 | 1.3 | 0.50 · 0.29 · 0.65 | – | – | 1 | ohne Knochen |
| `handschuh_taktisch` | 4.354 | 4.9 | 0.56 · 0.70 · 0.17 | 47 | – | 2 | einfache Knochen für Hände und Finger, keine Animation |

## Figuren und Schilde (`figuren/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `infiziert_schutzanzug` | 15.521 | 4.8 | 0.85 · 1.82 · 1.04 | 53 | Zombie_EnemySpotted, Zombie_Skill, Zombie_Idle, Zombie_Walk_Root | 2 | Gehen, Angriff |
| `infiziert_soldat` | 7.176 | 3.0 | 0.94 · 1.82 · 0.34 | 56 | zombie_02_Idle, zombie_02_Run, zombie_02_Walk, zombie_02_Attack, zombie_02_Death, zombie_02_Idle2 | 1 | Stehen, Gehen, Rennen, Angriff, Sterben |
| `polizist_swat` | 106.711 | 12.7 | 0.71 · 1.85 · 0.66 | 66 | Animation | 42 | schwarze Uniform, Gewehr in der Hand, eine Haltung als Animation; Stoff glänzt zu stark, wenn KHR_materials_specular (0.16) nicht gelesen wird |
| `scharfschuetze_tarn` | 10.464 | 1.7 | 1.43 · 1.80 · 0.36 | – | – | 5 | ohne Knochen, T-Pose |
| `schilde` | 6.394 | 2.3 | 2.60 · 1.20 · 0.11 | – | – | 3 | drei Schilde nebeneinander, einzeln verwendbar; für Schildträger |
| `soldat_spezialkraft` | 71.803 | 9.4 | 0.76 · 1.88 · 0.68 | 65 | – | 34 | neuere Fassung des Polizisten in Tarnfarbe, schwere Weste, mit Gewehr in der Hand; Knochen, aber keine Animation |
| `soldat_volle_ausruestung` | 84.154 | 12.1 | 0.85 · 1.88 · 0.56 | 114 | Mark_Idle_Pose | 23 | beste Figur für Gegner und Trupp; Knochen für alle Finger |

## Granaten und Visiere (`zubehoer/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `acog` | 14.000 | 1.4 | 0.15 · 0.07 · 0.05 | – | – | 1 |  |
| `blendgranate` | 8.289 | 2.1 | 0.12 · 0.24 · 0.11 | – | – | 8 |  |
| `rauchgranate` | 1.704 | 2.4 | 0.20 · 0.15 · 0.32 | – | – | 1 | eine Granate |
| `rotpunkt` | 5.182 | 2.2 | 0.05 · 0.05 · 0.07 | – | – | 10 |  |
| `splittergranate` | 10.092 | 2.8 | 0.21 · 0.17 · 0.13 | – | – | 10 | zwei Granaten, Sicherungsbügel einzeln |
| `zielfernrohr` | 7.412 | 1.9 | 0.06 · 0.07 · 0.35 | – | – | 1 |  |

## Fahrzeuge (`fahrzeuge/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `boot_kajuete` | 12.083 | 3.8 | 4.70 · 1.43 · 1.70 | – | – | 6 | offenes Motorboot mit Außenborder und Scheibe |
| `buggy` | 29.282 | 6.5 | 3.01 · 1.64 · 3.40 | – | – | 6 | Rohrrahmen mit Sitzen, Räder und Lenkrad einzeln, fährt Richtung +z |
| `mtb_v10` | 149.902 | 11.0 | 0.78 · 1.09 · 1.95 | – | – | 15 | vollgefedert, Drehpunkte der Räder in der Achse, fährt Richtung -z; Markenschriftzug auf dem Rahmen |
| `muscle_car` | 51.382 | 6.8 | 4.90 · 1.37 · 2.22 | – | – | 6 | Räder und Scheiben einzeln, fährt Richtung +x, einfacher Innenraum |
| `pickup` | 9.728 | 3.3 | 2.44 · 2.01 · 5.20 | – | – | 14 | rostig, mit Innenraum, Motor, Türen, Haube, Lenkrad und Rädern einzeln, fährt Richtung +z |
| `rallye_delta` | 94.999 | 9.5 | 1.70 · 1.71 · 3.90 | – | – | 25 | außen sehr gut, Scheiben dunkel, kein Innenraum; Schriftzug eines Sponsors am Heckflügel |
| `rallye_quattro` | 148.992 | 6.3 | 1.84 · 1.31 · 4.40 | – | – | 21 | Cockpit mit Sitzen, Käfig und Armaturen; Lenkrad und Räder einzeln, fährt Richtung +z; Sponsor-Aufkleber sind drauf |
| `truck` | 40.023 | 5.7 | 3.08 · 3.42 · 6.50 | – | – | 8 | Zugmaschine, sechs Räder einzeln, fährt Richtung +z, kein Innenraum |

## Wracks (`wracks/`)

| Name | Dreiecke | MB | Maße x·y·z | Knochen | Animationen | Teile | Hinweis |
|---|---|---|---|---|---|---|---|
| `ausgebrannt` | 3.451 | 3.5 | 4.21 · 1.29 · 4.40 | – | – | 2 | zwei Autos, einzeln platzierbar |
| `kombi` | 8.330 | 4.7 | 2.96 · 1.68 · 4.40 | – | – | 10 | Türen einzeln, Innenraum |
| `limousine` | 9.995 | 3.6 | 4.70 · 1.43 · 2.45 | – | – | 1 | aus echtem Scan |
| `limousine_blau` | 9.591 | 2.5 | 2.75 · 1.67 · 4.60 | – | – | 16 | Türen, Haube einzeln, ein Rad fehlt absichtlich |
| `polizeiautos` | 21.578 | 4.2 | 6.01 · 1.97 · 6.90 | – | – | 2 | zwei Autos, eins auf dem Dach, einzeln platzierbar |

Zusammen 42 Modelle, 213 MB.
