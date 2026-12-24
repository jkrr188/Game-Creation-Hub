# Credits

## Code-Bibliotheken
- three.js 0.187.0 – MIT – https://threejs.org
  - davon Grafik-Zusätze (TSL): FSR 1 (Portierung von AMD FidelityFX Super Resolution 1, © Advanced Micro Devices – MIT – https://github.com/GPUOpen-Effects/FidelityFX-FSR), TAAU/TRAA, SSR, SSGI, Godrays (nach three-good-godrays – MIT), Lensflare, CSM, GTAO, SMAA, FXAA – alle MIT
- Rapier (@dimforge/rapier3d-compat 0.21.0) – Apache-2.0 – https://rapier.rs
- nipplejs 1.0.4 – MIT
- esbuild 0.28 – MIT
- WebXR Input Profiles (`@webxr-input-profiles/assets` 1.0.20, Handmodell „generic-hand“, © 2019 Amazon) – MIT – https://github.com/immersive-web/webxr-input-profiles – Grundform und Gelenke der Ego-Hände in `src/kit/foot/hand-daten.js` (umgerechnet, für Unity auch in `unity/GameCreationHub/Assets/Basis/Kampf/Modelle/waffen.*`; Handschuh, Ärmel und Haltungen eigene Arbeit), Lizenztext in `src/kit/foot/hand-LICENSE.txt`

## Textur-Bibliothek (`assets/library/`, alle CC0)
Kürzel im Spec: `lib:<id>`. Fotos/Scans von Poly Haven (https://polyhaven.com), CC0, auf 1024 px verkleinert, Vorschaubilder 256 px.
### Gelände
- `erde_trocken` „Erde, trocken“ – Poly Haven `dirt` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/dirt
- `schlamm_nass` „Schlamm, nass“ – Poly Haven `brown_mud_03` von Rob Tuytel – CC0 – https://polyhaven.com/a/brown_mud_03
- `schlamm_reifenspuren` „Schlamm mit Reifenspuren“ – Poly Haven `muddy_tracks` von Amal Kumar – CC0 – https://polyhaven.com/a/muddy_tracks
- `piste_steinig` „Piste, steinig“ – Poly Haven `rocky_trail` von Amal Kumar – CC0 – https://polyhaven.com/a/rocky_trail
- `kies` „Kies, grau“ – Poly Haven `gravel_stones` von Amal Kumar – CC0 – https://polyhaven.com/a/gravel_stones
- `waldboden` „Waldboden mit Laub“ – Poly Haven `forest_leaves_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/forest_leaves_02
- `gras_kurz` „Rasen, kurz“ – Poly Haven `grass_ground` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/grass_ground
- `gras_wild` „Gras, wild“ – Poly Haven `leafy_grass` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/leafy_grass
- `sand` „Sand“ – Poly Haven `sand_01` von Rob Tuytel – CC0 – https://polyhaven.com/a/sand_01
- `fels` „Felswand“ – Poly Haven `rock_face_03` von Dario Barresi, Rico Cilliers – CC0 – https://polyhaven.com/a/rock_face_03
- `lehm_rissig` „Lehm, trocken und rissig“ – Poly Haven `mud_cracked_dry_03` von Dario Barresi, Dimitrios Savva – CC0 – https://polyhaven.com/a/mud_cracked_dry_03
- `schnee` „Schnee“ – Poly Haven `snow_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/snow_02
- `fels_bemoost` „Fels, bemoost“ – Poly Haven `mossy_rock` von Rob Tuytel – CC0 – https://polyhaven.com/a/mossy_rock
### Stadt
- `asphalt_neu` „Asphalt, neu“ – Poly Haven `clean_asphalt` von Dimitrios Savva – CC0 – https://polyhaven.com/a/clean_asphalt
- `asphalt_alt` „Asphalt, alt und rissig“ – Poly Haven `asphalt_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/asphalt_02
- `asphalt_nass` „Asphalt, nass (Regen)“ – Poly Haven `asphalt_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/asphalt_02 – abgeleitet (eigene Bearbeitung): Abgeleitet von Poly Haven asphalt_02: abgedunkelt, Rauheit stark reduziert, Pfützen in Senken (glatt, Normal flach).
- `strasse_flicken` „Straße, geflickt mit Schlaglöchern“ – Poly Haven `road_damaged` von Dimitrios Savva – CC0 – https://polyhaven.com/a/road_damaged
- `beton_glatt` „Beton, glatt“ – Poly Haven `concrete_floor_worn_001` von Dimitrios Savva, Rico Cilliers – CC0 – https://polyhaven.com/a/concrete_floor_worn_001
- `beton_roh` „Beton, roh und fleckig“ – Poly Haven `concrete_wall_008` von Dario Barresi, Charlotte Baglioni – CC0 – https://polyhaven.com/a/concrete_wall_008
- `gehwegplatten` „Gehwegplatten“ – Poly Haven `concrete_pavement` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/concrete_pavement
- `betonpflaster` „Verbundpflaster (Beton)“ – Poly Haven `concrete_pavers` von Amal Kumar – CC0 – https://polyhaven.com/a/concrete_pavers
- `kopfstein` „Kopfsteinpflaster“ – Poly Haven `cobblestone_floor_04` von Rob Tuytel – CC0 – https://polyhaven.com/a/cobblestone_floor_04
- `klinkerpflaster` „Klinkerpflaster“ – Poly Haven `brick_pavement_02` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/brick_pavement_02
- `riffelblech` „Riffelblech, grün lackiert, abgenutzt“ – Poly Haven `metal_plate` von Rob Tuytel – CC0 – https://polyhaven.com/a/metal_plate
- `kies_parkplatz` „Kiesfläche, hell (Parkplatz)“ – Poly Haven `gravel_floor_02` von Jenelle van Heerden, Dimitrios Savva – CC0 – https://polyhaven.com/a/gravel_floor_02
- `beton_gestrichen` „Betonboden, grau gestrichen“ – Poly Haven `painted_concrete_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/painted_concrete_02
### Außen
- `backstein_rot` „Backstein, rot“ – Poly Haven `red_brick` von Rob Tuytel – CC0 – https://polyhaven.com/a/red_brick
- `backstein_hell` „Backstein, hell verwittert“ – Poly Haven `white_bricks` von Rob Tuytel – CC0 – https://polyhaven.com/a/white_bricks
- `putz_sauber` „Putz, weiß, sauber“ – Poly Haven `white_stucco` von Amal Kumar – CC0 – https://polyhaven.com/a/white_stucco
- `putz_schmutzig` „Putz, verwittert (ocker)“ – Poly Haven `yellow_plaster` von Rob Tuytel – CC0 – https://polyhaven.com/a/yellow_plaster
- `holz_fassade` „Holzfassade (Bretter)“ – Poly Haven `weathered_plank_siding` von Dimitrios Savva – CC0 – https://polyhaven.com/a/weathered_plank_siding
- `wellblech` „Wellblech“ – Poly Haven `corrugated_iron_02` von Jenelle van Heerden, Sergej Majboroda – CC0 – https://polyhaven.com/a/corrugated_iron_02
- `dachziegel` „Dachziegel, Ton“ – Poly Haven `clay_roof_tiles_02` von Amal Kumar – CC0 – https://polyhaven.com/a/clay_roof_tiles_02
- `schieferdach` „Schieferdach“ – Poly Haven `roof_slates_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/roof_slates_02
- `betonstein_wand` „Betonsteinwand“ – Poly Haven `concrete_block_wall` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/concrete_block_wall
- `steinmauer` „Natursteinmauer“ – Poly Haven `stone_wall` von Dario Barresi, Charlotte Baglioni – CC0 – https://polyhaven.com/a/stone_wall
- `metall_fassade` „Trapezblech-Fassade, rot“ – Poly Haven `box_profile_metal_sheet` von Amal Kumar – CC0 – https://polyhaven.com/a/box_profile_metal_sheet
- `rost` „Rostiges Metall“ – Poly Haven `rusty_metal_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/rusty_metal_02
### Innen
- `eiche_dielen` „Holzdielen, Eiche“ – Poly Haven `wood_floor` von Dimitrios Savva – CC0 – https://polyhaven.com/a/wood_floor
- `parkett` „Fischgrät-Parkett“ – Poly Haven `herringbone_parquet` von Jenelle van Heerden, Sergej Majboroda – CC0 – https://polyhaven.com/a/herringbone_parquet
- `laminat` „Laminat“ – Poly Haven `laminate_floor_02` von Dario Barresi, Charlotte Baglioni – CC0 – https://polyhaven.com/a/laminate_floor_02
- `bodenfliesen` „Bodenfliesen“ – Poly Haven `floor_tiles_06` von Rob Tuytel – CC0 – https://polyhaven.com/a/floor_tiles_06
- `badfliesen` „Badfliesen (Wand)“ – Poly Haven `rounded_square_tiled_wall` von Charlotte Baglioni – CC0 – https://polyhaven.com/a/rounded_square_tiled_wall
- `fliesen_weiss` „Wandfliesen, weiß (länglich)“ – Poly Haven `long_white_tiles` von Jenelle van Heerden, Sergej Majboroda – CC0 – https://polyhaven.com/a/long_white_tiles
- `teppich` „Teppich, abgenutzt (Büro)“ – Poly Haven `dirty_carpet` von Rohit Seervi – CC0 – https://polyhaven.com/a/dirty_carpet
- `wand_gestrichen` „Wand, gestrichen“ – Poly Haven `beige_wall_001` von Dimitrios Savva, Rico Cilliers – CC0 – https://polyhaven.com/a/beige_wall_001
- `tapete_alt` „Tapete, alt und abblätternd“ – Poly Haven `decrepit_wallpaper` von Rob Tuytel – CC0 – https://polyhaven.com/a/decrepit_wallpaper
- `moebelholz` „Möbelholz, fein“ – Poly Haven `fine_grained_wood` von Rob Tuytel – CC0 – https://polyhaven.com/a/fine_grained_wood
- `holz_dunkel` „Holz, dunkel (Mahagoni)“ – Poly Haven `dark_wood` von Dario Barresi, Dimitrios Savva, Rico Cilliers – CC0 – https://polyhaven.com/a/dark_wood
- `marmor` „Marmorfliesen, beige“ – Poly Haven `marble_01` von Rob Tuytel – CC0 – https://polyhaven.com/a/marble_01
- `polsterstoff` „Samt, rot (Polster, Vorhang)“ – Poly Haven `velour_velvet` von colormass, Rico Cilliers – CC0 – https://polyhaven.com/a/velour_velvet
- `leder` „Leder, braun“ – Poly Haven `brown_leather` von Rob Tuytel – CC0 – https://polyhaven.com/a/brown_leather
- `metall_gebuerstet` „Edelstahl, gebürstet“ – eigene Arbeit (prozedural erzeugt in diesem Projekt) – CC0

## Himmel (`assets/library/himmel/`, CC0, 1k-HDRI von Poly Haven)
- `mittag_wolken` „Kloofendal 48d Partly Cloudy (Pure Sky)“ – Greg Zaal, Jarod Guest – CC0 – https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky
- `abendrot` „Belfast Sunset (Pure Sky)“ – Dimitrios Savva, Greg Zaal, Jarod Guest – CC0 – https://polyhaven.com/a/belfast_sunset_puresky

## Assets
- Alle Modelle außer der Handform (siehe oben) sind prozedural (Code in `src/kit/models.js`, `src/kit/foot/` – Waffen, Soldaten – und `src/kit/bau/` – Häuser, Möbel, Stadtviertel), MIT.
- Schrift: Rubik (Google Fonts) – OFL.
- Pixelschrift „Straßenblock“ (Anzeige im Stil Retro) – eigene Arbeit, Punktbilder in `tools/pixelschrift.py` – CC0 → src/kit/pixelschrift.js
- Honda CRF 250 4 stroke dirt-bike von moto man 135 (CC-BY 4.0, https://sketchfab.com/3d-models/honda-crf-250-4-stroke-dirt-bike-15207bdc3a6f47039c85efb7b3ce3f88) → games/dreckflug-mx/assets/honda-crf-250-4-stroke-dirt-bike/
- 2 stroke dirt-bike von moto man 135 (CC-BY 4.0, https://sketchfab.com/3d-models/2-stroke-dirt-bike-703c2391f70c47bea4f86412c8b4738b) → games/dreckflug-mx/assets/2-stroke-dirt-bike/
- Dirt Bike von KobieCaestecker (CC-BY 4.0, https://sketchfab.com/3d-models/dirt-bike-792295f9b1c347a09d776edab55f997e) → games/dreckflug-mx/assets/dirt-bike/
- Mid poly dirt bike von danilloribeiro (CC-BY 4.0, https://sketchfab.com/3d-models/mid-poly-dirt-bike-3009c80ec6cc47fcaad27cf96f2a0822) → games/dreckflug-mx/assets/mid-poly-dirt-bike/
- Grass 001 von ambientCG (CC0, https://ambientcg.com/a/Grass001) → games/dreckflug-mx/assets/grass-001/
- Brown Mud Dry von Rob Tuytel (CC0, https://polyhaven.com/a/brown_mud_dry) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/lehm_locker/
- Aerial Mud 1 von Rob Tuytel (CC0, https://polyhaven.com/a/aerial_mud_1) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/reifenspuren/
- Farm Soil von Amal Kumar (CC0, https://polyhaven.com/a/farm_soil) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/lehm_fest/
- Forest Ground 01 von Rob Tuytel (CC0, https://polyhaven.com/a/forrest_ground_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/wiese/
- Forest Ground 03 von Rob Tuytel (CC0, https://polyhaven.com/a/forrest_ground_03) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/waldboden_nadeln/
- Marble Cliff 05 von Amal Kumar (CC0, https://polyhaven.com/a/marble_cliff_05) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/fels_grau/
- Rock Ground 02 von Rob Tuytel (CC0, https://polyhaven.com/a/rock_ground_02) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Boden/schotter/
- Golden Gate Hills von Dimitrios Savva, Jarod Guest (CC0, https://polyhaven.com/a/golden_gate_hills) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Himmel/mittag_huegel/
- Rock Moss Set 01 von Kless Gyzen (CC0, https://polyhaven.com/a/rock_moss_set_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/felsen_moos_braun/
- Rock Moss Set 02 von Kless Gyzen (CC0, https://polyhaven.com/a/rock_moss_set_02) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/felsen_moos_grau/
- Rock Face 01 von Dario Barresi (CC0, https://polyhaven.com/a/rock_face_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/felswand/
- Grass Medium 01 von Rob Tuytel, Rico Cilliers (CC0, https://polyhaven.com/a/grass_medium_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/gras_wiese/
- Grass Medium 02 von Rico Cilliers (CC0, https://polyhaven.com/a/grass_medium_02) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/gras_hoch/
- Fern 02 von Rob Tuytel, Rico Cilliers (CC0, https://polyhaven.com/a/fern_02) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/farn/
- Dandelion 01 von Rob Tuytel, Rico Cilliers (CC0, https://polyhaven.com/a/dandelion_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/loewenzahn/
- Dead Tree Trunk 02 von Jenelle van Heerden, Rico Cilliers (CC0, https://polyhaven.com/a/dead_tree_trunk_02) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/baumstamm_tot/
- Tree Stump 01 von Rob Tuytel (CC0, https://polyhaven.com/a/tree_stump_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/baumstumpf/
- Old Tyre von MP (CC0, https://polyhaven.com/a/old_tyre) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/altreifen/
- Fir Tree 01 von Rob Tuytel, Rico Cilliers (CC0, https://polyhaven.com/a/fir_tree_01) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/fichten/ (bearbeitet: Zweig-Karten, vereinfachte Stufen)
- Fir Sapling Medium von Rob Tuytel, Rico Cilliers (CC0, https://polyhaven.com/a/fir_sapling_medium) → unity/GameCreationHub/Assets/Spiele/motocross/Material/Modelle/fichten/ (bearbeitet: Zweig-Karten, vereinfachte Stufen)


## Unity-Fassung Häuserkampf (`unity/GameCreationHub/Assets/Spiele/haeuserkampf/`)

Modelle, Böden, Schäden und Himmel (alles CC0, Ordner `CC0/`, maschinenlesbar in `CC0/herkunft.json`):
- `asphalt_02` „Asphalt 02“ – Poly Haven von Rob Tuytel – CC0 – https://polyhaven.com/a/asphalt_02
- `cobblestone_05` „Cobblestone 05“ – Poly Haven von Rob Tuytel – CC0 – https://polyhaven.com/a/cobblestone_05
- `plastered_wall_03` „Plastered Wall 03“ – Poly Haven von Rob Tuytel – CC0 – https://polyhaven.com/a/plastered_wall_03
- `painted_plaster_wall` „Painted Plaster Wall“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/painted_plaster_wall
- `broken_brick_wall` „Broken Brick Wall“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/broken_brick_wall
- `concrete_debris` „Concrete Debris“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/concrete_debris
- `damaged_plaster` „Damaged Plaster“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/damaged_plaster
- `concrete_road_barrier` „Concrete Road Barrier“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/concrete_road_barrier
- `concrete_road_barrier_02` „Concrete Road Barrier 02“ – Poly Haven von Amal Kumar – CC0 – https://polyhaven.com/a/concrete_road_barrier_02
- `metal_trash_can` „Metal Trash Can“ – Poly Haven von GurJas Studios – CC0 – https://polyhaven.com/a/metal_trash_can
- `water_manhole_cover` „Water Manhole Cover“ – Poly Haven von Raunox – CC0 – https://polyhaven.com/a/water_manhole_cover
- `old_tyre` „Old Tyre“ – Poly Haven von MP – CC0 – https://polyhaven.com/a/old_tyre
- `utility_box_01` „Utility Box 01“ – Poly Haven von James Ray Cock – CC0 – https://polyhaven.com/a/utility_box_01
- `utility_box_02` „Utility Box 02“ – Poly Haven von James Ray Cock – CC0 – https://polyhaven.com/a/utility_box_02
- `trashbag` „Trashbag“ – Poly Haven von Benny Weimer – CC0 – https://polyhaven.com/a/trashbag
- `barrel_03` „Barrel 03“ – Poly Haven von Serhii Khromov – CC0 – https://polyhaven.com/a/barrel_03
- `wooden_military_crate` „Wooden Military Crate“ – Poly Haven von Prabhjinder Singh – CC0 – https://polyhaven.com/a/wooden_military_crate
- `covered_car` „Covered Car“ – Poly Haven von MP – CC0 – https://polyhaven.com/a/covered_car
- `belfast_sunset_puresky` „Belfast Sunset (Pure Sky)“ – Poly Haven von Greg Zaal, Dimitrios Savva, Jarod Guest – CC0 – https://polyhaven.com/a/belfast_sunset_puresky (gemeinsam genutzt, liegt in `Assets/Basis/CC0/`)
- `AsphaltDamage001` „AsphaltDamage001“ – ambientCG von Lennart Demes – CC0 – https://ambientcg.com/a/AsphaltDamage001

Autos (CC0, Nozich auf Sketchfab, Ordner `CC0/autos/`, im Editor umgebaut: Schriftzüge entfernt, neue Materialien, Beulen, Brandschäden):
- `kleinwagen_a.glb` „Peugeot 205 GTi 1.6 (1984)“ – Nozich – CC0 – https://sketchfab.com/3d-models/54788c2293df4f6ba5f51c17336c893d
- `kleinwagen_b.glb` „Volkswagen Golf Mk1 GTI 1.6 (1976)“ – Nozich – CC0 – https://sketchfab.com/3d-models/cf7574440ab9462f94fe50a491c884f0
- `limousine_a.glb` „Renault 12 Toros Sedan (1989)“ – Nozich – CC0 – https://sketchfab.com/3d-models/aff16ccc5954483784224bc4d776eccf
- `limousine_b.glb` „Tofaş Şahin (Fiat 131)“ – Nozich – CC0 – https://sketchfab.com/3d-models/b659e65f80bb4cf38c6756b7cc9ee244
- `klein.glb` „Renault 5 (1972)“ – Nozich – CC0 – https://sketchfab.com/3d-models/04355f610a4f4d01a0c85773c6018ab4

Eigene Texturen (Fenster, Plakate, Schilder, Masken, Einschüsse, Ruß, Rauch, Feuer) in `Texturen/`: erzeugt mit `unity/werkzeuge/texturen.py` – CC0. Häuser, Sandsäcke, Barrikaden, Laternen, Mannschaftswagen: eigener Code in `Editor/`, MIT.

## Unity-Fassung Motocross (`unity/GameCreationHub/Assets/Spiele/motocross/`)

- `CCBY/motorrad.glb` „2 stroke dirt-bike“ – moto man 135 – CC-BY 4.0 – https://sketchfab.com/3d-models/2-stroke-dirt-bike-703c2391f70c47bea4f86412c8b4738b (geändert: in Rahmen, Lenkung, Gabel, Schwinge und Räder zerlegt, vereinfacht, neue Materialien)
- `CCBY/helm.glb` „Motocross Helmet (Final)“ – Sharpsterman – CC-BY 4.0 – https://sketchfab.com/3d-models/motocross-helmet-final-b8487c414e6641eda2bb4c952d3772f7 (geändert: Markenaufkleber entfernt, umgefärbt)
- Himmel `belfast_sunset_puresky` (siehe oben) und Böden aus der Textur-Bibliothek `assets/library/` (CC0, Quellen oben)
- Fahrer, Strecke, Startbogen, Motorklang: eigener Code, MIT. Trikot, Hose, Banner, Banden in `Texturen/`: erzeugt mit `unity/werkzeuge/motocross-texturen.py` – CC0
- `Texturen/spur_*`, `Texturen/wipfel_*`: gerechnet mit `unity/werkzeuge/motocross-boden.py` aus den Poly-Haven-Böden `brown_mud_dry`, `farm_soil`, `aerial_mud_1` (alle CC0) – CC0

## Unity-Figuren (`unity/GameCreationHub/Assets/Basis/Figuren/`)
- Grundkörper, Gewichte und Grundkleidung der Gegner in `Modelle/*.glb`: MakeHuman-Daten (© Data Collection AB, Joel Palmius, Jonas Hauquier) – CC0 – http://www.makehumancommunity.org, bezogen über das npm-Paket `ara3d-data` 1.4.0 (geändert: umgeformt, vereinfacht, neu gepackt)
- Ausrüstung, Waffen, Schild, Texturen, Bewegung: eigene Arbeit, erzeugt mit `unity/werkzeuge/figuren/` – MIT
- Fernstufen gerechnet mit meshoptimizer 1.3.0 (© Arseny Kapoulkine) – MIT – https://github.com/zeux/meshoptimizer (nur Werkzeug, nicht im Spiel)
## Unity-Fassung Ego-Shooter (`unity/GameCreationHub/Assets/Basis/Kampf/`)

- `Anzeige/Resources/Schrift/Aileron-*.ttf`: Schrift „Aileron“ (Regular, SemiBold, Heavy) – Sora Sagano / dotcolon – CC0 1.0 – über das npm-Paket `@fontsource/aileron` 5.3.1 (geändert: woff2 → ttf)
- Schritte, Funk, Zurufe, Wind, Feuer, ferne Schüsse (`Spieler/KlangBau.cs`): gerechnet, eigener Code, MIT
## Unity-Fassung Pass 17 (`unity/GameCreationHub/Assets/Spiele/rallye/`)

- Stimme des Beifahrers in `Resources/rallye/*.ogg`: vorab erzeugt mit `unity/werkzeuge/rallye-ansagen.py`, Sprachmodell Coqui VITS „de/css10/vits-neon“ von NeonGecko – BSD-3-Clause – https://github.com/coqui-ai/TTS (Umwandlung: https://github.com/k2-fsa/sherpa-onnx, Apache-2.0), gelernt aus CSS10 Deutsch (LibriVox-Aufnahmen, gemeinfrei). Das Modell selbst liegt nicht im Repo
- Strecken, Fahrwerk, Motorklang, Kurvenzeichen: eigener Code, MIT
## Unity-Fassung Rallye (`unity/GameCreationHub/Assets/Spiele/rallye/`)

- `Modelle/rallyeauto.glb`: Karosserie aus „Peugeot 205 GTi 1.6 (1984)“ – Nozich – CC0 – https://sketchfab.com/3d-models/54788c2293df4f6ba5f51c17336c893d (Markenzeichen, Grill, Räder und Innenraum entfernt, verbreitert, umgebaut); Cockpit, Käfig, Räder, Flügel, Fahrer: eigener Code `unity/werkzeuge/rallye/rallye-auto.py`, CC0
- `CC0/himmel/morgen.hdr` – Poly Haven `qwantani_morning_puresky` von Jarod Guest – CC0 – https://polyhaven.com/a/qwantani_morning_puresky (Sonne gekappt)
- `CC0/himmel/mittag.hdr` – Poly Haven `kloofendal_48d_partly_cloudy_puresky` von Greg Zaal, Jarod Guest – CC0 – https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky (Sonne gekappt)
- `CC0/himmel/klar.hdr` – Poly Haven `syferfontein_18d_clear_puresky` von Greg Zaal, Jarod Guest – CC0 – https://polyhaven.com/a/syferfontein_18d_clear_puresky (Sonne gekappt)
- `CC0/snow_02/` – Poly Haven `snow_02` von Rob Tuytel – CC0 – https://polyhaven.com/a/snow_02 (Kontrast verringert)
- `Texturen/`: Lack, Schmutz, Anzeigen, Schilder, erzeugt mit `unity/werkzeuge/rallye/rallye-lack.py`, erfundene Marken – CC0
- Fichten, Felsen, Gras, Böden und Staub aus `Assets/Spiele/motocross/` und `assets/library/` (Quellen oben)
## Unity-Fassung Falllinie (`unity/GameCreationHub/Assets/Spiele/falllinie/`)

- Rad, Fahrer, Stege, Tore, Wurzeln, Steine am Weg, Bergketten: eigener Code, MIT. `Texturen/` (Trikot, Hose, Helmfarbe, Fahnen, Laub): erzeugt mit `unity/werkzeuge/falllinie-texturen.py` – CC0
- Helm: `motocross/CCBY/helm.glb` „Motocross Helmet (Final)“ – Sharpsterman – CC-BY 4.0 (Quelle siehe Motocross; hier umgefärbt)
- Bäume, Felsen, Farn, Gras, Totholz, Böden, Himmel, Spuren und Staub: aus der Unity-Fassung Motocross und der Textur-Bibliothek (CC0, Quellen oben), nicht kopiert
## Unity-Fassung Schrott-Derby (`unity/GameCreationHub/Assets/Spiele/schrott-derby/`)

- `Modelle/muscle.glb`, `Texturen/muscle_*`: „American Muscle car“ – massive-graphisme – CC-BY 4.0 – https://sketchfab.com/3d-models/american-muscle-car-35d0e4c2310344f88823d7dbf955af26 (umgebaut, Texturen neu bemalt und gealtert, Kennzeichen entfernt)
- `Modelle/pickup.glb`, `Texturen/pickup_*`: „Rusty Abandoned Truck with Interior - Game Ready“ – Rashad Ibrahimli – CC-BY 4.0 – https://sketchfab.com/3d-models/rusty-abandoned-truck-with-interior-game-ready-68f715c39c07464db59e099bb8dc2d4e (umgebaut, Texturen neu bemalt und gealtert)
- `Modelle/buggy.glb`, `Texturen/buggy_*`: „Dune Buggy "jump"“ – XP_Frost – CC-BY 4.0 – https://sketchfab.com/3d-models/dune-buggy-jump-c9838cac69904010923d5024168b0893 (umgebaut, Texturen neu bemalt und gealtert)
- `Modelle/bosstruck.glb`, `Texturen/boss_*`: „Semi Truck Baked“ – 3DE_Study – CC-BY 4.0 – https://sketchfab.com/3d-models/semi-truck-baked-3e8c5275aeab487fa37d227ce0bd1a9a (umgebaut, Texturen neu bemalt und gealtert)
- `Modelle/wracks.glb` wrack1 + wrack2, `Texturen/wrack1_*`, `wrack2_*`: „Burned-out Cars“ – Renafox – CC-BY 4.0 – https://sketchfab.com/3d-models/burned-out-cars-701066df6b914fd08318524c7ccd96a7 (Netze vereinfacht, Texturen verkleinert, umgefärbt)
- `Modelle/wracks.glb` wrack3, `Texturen/wrack3_*`: „Crashed Abandoned Car - Game Ready“ – Rashad Ibrahimli – CC-BY 4.0 – https://sketchfab.com/3d-models/crashed-abandoned-car-game-ready-66ef51a84c9843dda53bf0b4b9020011 (Netz vereinfacht, Texturen verkleinert, umgefärbt)
- `Modelle/wracks.glb` wrack4, `Texturen/wrack4_*`: „Abandoned Generic Sedan 1 - Game Ready“ – Rashad Ibrahimli – CC-BY 4.0 – https://sketchfab.com/3d-models/abandoned-generic-sedan-1-game-ready-6a2169dafc254f399387a679305bb1bf (Netz vereinfacht, Texturen verkleinert, umgefärbt)
- `Modelle/wracks.glb` wrack5, `Texturen/wrack5_*`: „Destroyed Car 03 / Backrooms Car (Gameready ver)“ – Renafox – CC-BY 4.0 – https://sketchfab.com/3d-models/destroyed-car-03-backrooms-car-gameready-ver-efc4dfe2c7284a64bc9281eb4f61d402 (Netz vereinfacht, Texturen verkleinert, umgefärbt)
- Lizenztext CC-BY 4.0: https://creativecommons.org/licenses/by/4.0/
- Panzerung, Waffen, Cockpit, Arena, Tribünen, Kran, Presse: eigener Code, MIT. `Texturen/` (blech, spuren, arena_maske, banner, warn, fass, anzeigen): erzeugt mit `unity/werkzeuge/derby/arena.py`, erfundene Marken – CC0
- Böden, Rost, Beton, Stoffe, Himmel, Rauch, Feuer, Staub: Textur-Bibliothek und Unity-Fassungen Häuserkampf und Motocross (Quellen oben), nicht kopiert
