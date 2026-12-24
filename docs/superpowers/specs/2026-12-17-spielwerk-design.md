# Spielwerk – Design

> Veraltet: beschreibt den Hub mit Browser-Spielen, die am 24.12.2026 entfernt wurden (letzter Stand: Commit `5f1dc3b`).

Stand: 17.12.2026 · Status: Entwurf, wartet auf Freigabe

## 1. Absicht und Warum

Spielwerk ist ein neues, kleines Git-Repo: ein Hub nur zum Spielebauen mit Claude Code.

- Joni wählt Art-Style und Perspektive und beschreibt das Spiel („Autospiel mit Waffen“). Nach wenigen Minuten läuft ein spielbares Spiel in einem Fenster neben dem Chat.
- Jede Änderung ist sofort im Fenster sichtbar. Es gibt keine Export- oder Install-Runde mehr wie heute bei Schacht-9.
- Gepusht wird erst, wenn Joni „passt“ sagt.

Warum:
- **Token sparen.** Die schweren Systeme sind fertig und getestet: Physik, Fahrzeuge, Waffen, Figuren, Kameras, KI, HUD. Assets liegen in einem durchsuchbaren Katalog. Claude schreibt pro Spiel nur eine kleine Datei und liest fast nichts.
- **Wichtigste Priorität: das Endprodukt.** Am Ende muss ein **lustiges** Spiel stehen, das sich später bis zu realistischer Top-Grafik ausbauen lässt, ohne neu zu schreiben.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Aus einer Beschreibung entsteht in unter 10 Minuten und mit unter ca. 15k Tokens ein spielbares Spiel, und `check` ist grün.
- Eine Änderung ist aus der Cloud in unter ca. 40 s sichtbar, lokal in unter 1 s.
- Der Look wird per Zeile gewechselt, z. B. Toon → realistisch für unter ca. 3k Tokens. Die Spiellogik bleibt dabei unverändert.
- Alle Perspektiven: Ego, Third-Person, Verfolger, Top-Down, Iso, Seitenansicht.
- Alle Werkzeuge sind eingebaut:
  - Blender headless für neue Modelle
  - freie Bibliotheken (Poly Haven, ambientCG, Kenney, Quaternius)
  - Klang aus Code
  - Selbsttest im Headless-Browser
  - Git
- Es läuft überall: im Claude-Seitenfenster (Desktop, Web, Handy) und lokal im Browser.
- Assets aus dem Hub sind in Schacht-9 (Godot) nutzbar.

**Nicht-Ziele (v1)**
- Kein eigener KI-Chat in der App. Der Chat bleibt Claude Code im Abo, ohne extra API-Schlüssel.
- Kein Multiplayer.
- Keine Umstellung von Schacht-9. Das Spiel bleibt ein eigenes Godot-Repo.
- Kein Bild- oder Text-zu-3D-Generator, denn den gibt es in den Werkzeugen nicht.

**Anti-Ziele (wäre ein Fehlschlag, selbst wenn es technisch läuft)**
- Spiele, die zwar starten, aber sich langweilig oder hakelig anfühlen.
- Claude muss pro Spiel doch wieder Engine- oder Kit-Code lesen und schreiben, sodass die Ersparnis weg ist.
- Jede Änderung braucht wieder einen Export- oder Install-Schritt.
- Assets mit unklarer Lizenz.

## 3. Rahmenbedingungen

- **Cloud-Sitzung:** Linux, keine GPU, kein Bildschirm.
  - Vorhanden: Node 22, Python 3, Chromium und Playwright 1.63.0 (vorinstalliert, nicht neu installieren).
  - Blender: bpy 5.3.1 per pip.
- **Netz:** npm, PyPI, GitHub, Poly Haven, ambientCG, kenney.nl, quaternius.com, Blender, Google Drive und itch.io sind freigegeben (Stand heute). Andere Hosts sind gesperrt.
- **Claude-Seiten (Artifacts):**
  - Mengen: bis 256 Dateien und 64 MiB pro Veröffentlichung, 32 MiB pro Datei.
  - Laden: Skripte nur aus eigenen Dateien oder wenigen CDNs. Kein fetch zu fremden Hosts.
  - Bedienung: Pointer-Lock, Vollbild und Audio nur nach einem Klick.
  - Neuladen: Eine neue Version lädt die Seite neu. Zustand bleibt per `claude.hot.snapshot/ready` erhalten.
- **Lizenzen:** Assets nur CC0, CC-BY oder MIT, jede Quelle in CREDITS.md. Code-Bibliotheken dürfen andere freie Lizenzen haben (Rapier: Apache-2.0) und kommen ebenfalls in die CREDITS.
- **Godot:** Godot importiert keine meshopt-komprimierten oder quantisierten glTF-Dateien (getestet auf 4.8, für 4.7.2 noch prüfen). WebP-Texturen gehen.

## 4. Wege, die erwogen wurden

Vier Entwürfe aus verschiedenen Blickwinkeln (Vorschau, Tokens, Grafik und Systeme, Assets) wurden bewertet.

| Weg | Stärke | Schwäche |
|---|---|---|
| **A. Browser-Baukasten: three.js + Rapier (gewählt)** | Läuft überall, Vorschau ohne Export, beste Token-Effizienz, Grafikstufen bis Ultra (WebGPU) | Grafik-Obergrenze unter nativem Godot |
| B. Godot-Hub mit denselben Bausteinen | Höchste Grafik, gleiche Engine wie Schacht-9 | Browser-Vorschau nur in abgespeckter Grafik, 32–40 MB pro Spiel (an der Grenze), Export bei jeder Änderung |
| C. Babylon.js + Havok | Engine bringt mehr fertig mit | Kein Fahrzeug-Controller, weniger Beispiele, mehr Fehlversuche |

**Gewählt: A.** Joni hat die Technik an Claude übergeben („Godot oder Browser, was zugänglicher und besser ist“). B würde genau den Export-Stress zurückbringen. C hat keinen Vorteil, der den fehlenden Fahrzeug-Controller aufwiegt. Godot bleibt das Ziel für Spiele, die dem Browser entwachsen (siehe 10).

## 5. Wie ein Spiel aussieht

Ein Spiel ist eine Datei, `games/<slug>/game.js`:

```js
export default defineGame({
  title: 'Schrott-Derby', style: 'toon', quality: 'high',
  camera: ['chase', 'topdown'],
  player: { prefab: 'vehicle/muscle-car', handling: 'arcade', weapons: ['weapon/roof-mg', 'weapon/rocket-pod'] },
  world: { generator: 'arena', size: 120, seed: 7, props: [['prop/barrel-explosive', 30], ['prop/ramp', 6]] },
  enemies: [{ prefab: 'vehicle/pickup', ai: 'rammer', count: '3+wave' }],
  rules: { mode: 'waves', lives: 3 },
  hud: ['health', 'ammo', 'score', 'wave'],
  on: {
    kill(g, e) { g.score += e.target.tags.has('boss') ? 500 : 100 },
    waveCleared(g, w) { g.toast(`Welle ${w + 1}!`) },
  },
})
```

- **Spec-Block (ca. 25–60 Zeilen):** benennt fertige Teile und Presets.
- **Hooks (`on:`):** die Regeln, die genau dieses Spiel lustig machen.
- **Keine feste Obergrenze** (Jonis Entscheidung). `game.js` bleibt die Übersicht mit Spec und Haupt-Hooks. Je mehr das Spiel wächst, desto mehr eigener Code kommt in weitere Dateien im Spielordner, z. B. `rules.js`, `levels.js`, `bosses.js`, `story.js`. Ein ausgebautes Spiel darf auch über 1000 Zeilen eigenen Code haben.
- **Dateigröße:** `check` warnt erst ab ca. 400 Zeilen pro Datei, damit Änderungen klein und billig bleiben.
- **Was ins Kit gehört:** Was eigentlich in jedes Spiel gehört, wandert ins Kit (siehe 6) und kommt nicht in den Spielordner.
- **Prüfung:** zod mit „Meintest du …?“-Fehlern, dazu `tsc --checkJs` gegen die Typen des Kits. Spiele bleiben einfaches JS.
- **Optional `tune.json`:** Feineinstellungen per Pfad, z. B. `handling.arcade.grip: 1.2`.
- **Grafik umstellen:** Für „Super-Grafik“ ändert man `style` und `quality`. Die Hooks bleiben, wie sie sind.

## 6. Was fertig im Kit steckt

Die Spielfreude steckt hier. Alles wird einmal von Hand auf echter Hardware abgestimmt.

- **Fahrzeuge** (Rapier Ray-Cast-Vehicle)
  - Presets: arcade, drift, kart, truck
  - Nitro, Selbst-Aufrichten, Bremsspuren, Schadensstufen
- **Figuren** (Rapier Character Controller)
  - Coyote-Time, Sprungpuffer
  - Animations-Zustände mit Standardnamen: idle, walk, run, jump, shoot, hit, die, drive
- **Waffen-Tabelle**
  - Pistole, MP, MG, Schrotflinte, Rakete mit Splash, Granate, Flammenwerfer, Laser, Nahkampf
  - Rückstoß, Streuung, Leuchtspur, Einschläge, Stoßkraft
- **Schaden und Leben,** zerstörbare Objekte
- **KI:** Steuerung, Zustandsautomat und Navmesh (recast-navigation)
  - Verhalten: rammen, jagen und schießen, kreisen, flankieren, Schwarm, Boss-Phasen
- **Modi:** Wellen, Rennen mit Checkpoints, Arena, Überleben
- **Kameras:** Ego, Third-Person (Federarm), Verfolger, Top-Down, Iso, Seite, Orbit
  - Jeweils mit Tastatur und Maus, Gamepad und Touch
- **Spielgefühl ab Werk:** Bildschirmwackeln, kurzes Einfrieren beim Treffer, Zeitlupe, Partikel, Schadenszahlen, FOV-Kick
- **Oberfläche:** HUD-Bausteine, Endbildschirm, Credits
- **Klang:** zzfx für Effekte (ca. 20 Zahlen pro Klang) und ein kleiner Sequencer für Musik
- **Feste Zeitschritte (60 Hz)** und ein Zufallsgenerator mit Startwert. Tests laufen dadurch bei jeder Bildrate gleich.
- **Regel:** Ein Hook-Muster, das in 2 oder mehr Spielen vorkommt, wandert mit Test ins Kit.

Grafikstufen: ein Render-Pfad, WebGPURenderer mit TSL-Effekten und automatischem Rückfall auf WebGL2.

| Stufe | Inhalt |
|---|---|
| low | ohne Effekte, Handy-Standard |
| medium | Schatten, FXAA, Bloom |
| high | Kaskadenschatten, Umgebungsverdeckung (GTAO), Kantenglättung, HDRI-Licht |
| ultra | nur WebGPU: Spiegelungen (SSR), indirektes Licht (SSGI), Tiefenschärfe, 2k–4k-Texturen |

Plan B, falls der WebGL2-Rückfall am Handy zu langsam ist: WebGLRenderer mit postprocessing für low und medium. Das wird in M0 entschieden.

## 7. Katalog und Assets

- **Ablage pro Asset:** `catalog/assets/<art>/<id>/` mit
  - `asset.json`: id, Rolle, Tags, Stile, Varianten, Dreiecke, Größe, Sockel, Animationen, Lizenz, Autor, Quelle, Rezept
  - `web.glb`: komprimiert (meshopt, WebP)
  - `src.glb`: unkomprimiert für Godot
  - Vorschaubild
  - optional `gen.py`
- **Asset-Verträge pro Rolle,** damit ein Austausch per Zeile funktioniert:
  - Meter, +Y oben, vorne +Z, Ursprung unten mittig
  - feste Sockel: `wheel_FL/FR/RL/RR`, `seat`, `muzzle`, `grip`, `hand_R`, `roof_mount`
  - Kollisions-Proxies `*-colonly`, die in Rapier und in Godot funktionieren
- **Suche statt Lesen:** `hub find "pickup truck" --style toon` gibt höchstens 8 Zeilen aus. Den Katalog liest Claude nie ganz.
- **Einmaliges Befüllen:** Etwa 10 Pakete (Quaternius Cars, Ultimate Guns, Toon Shooter, Universal Animation Library + Base Characters, Zombies, City-Kits; Kenney Car Kit, Blaster Kit, Mini Characters) werden aus der Cloud geladen. Möglich ist das über Google Drive und itch.io, die jetzt freigegeben sind.
  - `hub ingest` bringt sie auf die Verträge, komprimiert sie, prüft die Lizenz und schreibt die CREDITS.
  - Ins Repo kommen nur die aufbereiteten Assets.
- **Poly Haven und ambientCG** liefern HDRIs, Texturen und Requisiten. Autos, Waffen und Figuren kommen aus Quaternius, Kenney und Blender.
- **Blender-Generatoren** (`blender/gen/*.py`): Familien für Auto, Truck, Waffenteile, Kiste, Fass, Rampe, Wand, Gebäude, Geschütz.
  - Materialien passen zum Stil: flache Palette, Toon oder ambientCG-PBR.
  - Ein neues Asset sind etwa 15–40 Zeilen Parameter und landet automatisch im Katalog.
  - **Menschen und Tiere werden nie aus Code gebaut.**
- **Ablauf:** erst `find` (billig), nur wenn nichts passt neu bauen (teurer). Neues landet danach im Katalog.
- **Größenbudget pro Spiel:** ≤ 25 MB (ultra ≤ 40 MB). Die Engine wiegt etwa 5 MB (1,9 MB gezippt) und wird pro Kit-Version nur einmal hochgeladen.

## 8. Stile

`styles/<stil>/style.json` legt pro Stil fest:
- Licht und HDRI, Tonemapping, Nebel
- Material-Regel (PBR behalten, flache Palette, Toon, Pixel)
- Effekte pro Stufe
- bevorzugte Asset-Variante, sonst Umfärben
- UI-Thema

Stile in v1: **toon**, **lowpoly-flat**, **realistic**.

**„realistic“ in M1** (Jonis Entscheidung): dieselben stilisierten Modelle wie bei toon, aber mit realistischem Licht (HDRI), PBR-Materialien und Texturen von ambientCG und Poly Haven sowie Effekten (Schatten, Umgebungsverdeckung, Bloom, Tonemapping). Echt aussehende Autos, Waffen und Figuren kommen später. Dafür braucht es weitere Quellen, z. B. CC-BY von Sketchfab mit Lizenzprüfung pro Modell und einer weiteren Netzfreigabe, oder aufwendigere Blender-Generatoren. Später kommen retro-pixel, neon und dark-horror (die Schacht-9-Stimmung).

## 9. Vorschau und Arbeitsablauf

**Aus der Cloud (Hauptweg)**
1. Claude ändert `game.js`.
2. `hub check <slug>` prüft:
   - statisch: Schema, Typen, IDs vorhanden, Lizenzen, Budgets
   - Simulation in Node: 30–60 s Spielzeit mit einem Bot in ca. 1–3 s; Gewinnen und Verlieren müssen erreichbar sein, und der Bot darf nicht hängen bleiben
   - Foto im Headless-Browser
   - Ergebnis: eine JSON-Zeile
3. `hub stage <slug>` baut mit esbuild (ca. 0,15 s).
4. Claude veröffentlicht nur die geänderten Dateien auf die private Claude-Seite des Spiels.
5. Das Seitenfenster lädt neu, und Spielstand, Position und Kamera bleiben erhalten.

Am Handy: dieselbe Seite in der Claude-App, mit Touch-Sticks und „Tippen zum Spielen“.

**Lokal am PC**
- `npm run dev` startet Vite mit Hot Reload (unter 1 s pro Änderung).
- Ein Tuning-Regler (lil-gui) schreibt Werte direkt in `tune.json`. In der Claude-Seite gibt es stattdessen einen Knopf „Tuning kopieren“.
- Die Ultra-Stufe beurteilt Joni am eigenen PC.

**Zwischenstände** (Claudes Entscheidung): Cloud-Sitzungen sind kurzlebig. Halbfertige Arbeit wird deshalb auf einen Nebenzweig `wip/<slug>` gepusht, damit nichts verloren geht. `main` bleibt sauber.

**„Passt so“:** `hub ship` prüft, aktualisiert CREDITS und bringt den Stand nach `main`. Optional später: GitHub Pages oder ein Zip für itch.io.

**Was Claude pro Spiel liest:**
- CLAUDE.md (≤ 60 Zeilen) mit einer Nie-lesen-Liste: Kit-Quellcode, node_modules, Katalog-Index, Build-Ordner
- `hub api <thema>` für kurze, generierte Doku
- `hub find` für Assets

## 10. Brücke zu Schacht-9

- `hub export-godot <ids> --to <pfad>` kopiert `src.glb`, schreibt die CREDITS-Zeilen im Schacht-9-Format und wandelt Waffen-, Fahr- und KI-Tabellen in JSON für GDScript.
- `hub bake-sfx` rendert Klänge als WAV.
- Die Blender-Generatoren sind reines bpy und laufen auch mit `blender -b -P`.
- Der Hub schreibt nie selbst ins Schacht-9-Repo.
- Später möglich: ein Spiel, das dem Browser entwächst, als Godot-Gerüst exportieren.

## 11. Repo-Aufbau

```
CLAUDE.md
.claude/skills/{new-game,new-asset,tune-and-ship}
kit/src            (TypeScript, Claude liest das im Spielalltag nicht)
kit/docs           (generiert)
data/{handling,weapons,ai,characters,cameras,sfx,juice}.json
styles/<stil>/style.json
catalog/assets/<art>/<id>/...
catalog/index.tsv  (generiert)
templates/<genre>/game.js
games/<slug>/{game.js,*.js?,tune.json?,artifact.json}
blender/{lib/hubgen.py,gen/*.py}
tools/hub.mjs
```

## 12. Technik (gepinnt, aus npm gebündelt, nie per CDN)

- **Grafik:** three 0.187.0 mit WebGPURenderer und TSL
- **Physik:** @dimforge/rapier3d-compat 0.21.0
- **Navigation und Treffer:** recast-navigation 0.44.0, three-mesh-bvh 0.10.1
- **Klang:** zzfx 1.4.0
- **Bedienung und Tuning:** nipplejs 1.0.4, lil-gui 0.21.0
- **Spiel-Schema:** zod 4
- **Build:** esbuild 0.28 (Cloud), Vite 8.4 (lokal)
- **Assets:** @gltf-transform/cli 4.5.1 mit `--join false --flatten false --instance false`, damit die Räder einzeln bleiben
- **Blender:** bpy 5.3.1 in einer venv. Vorschaubilder kommen aus Cycles auf der CPU, weil EEVEE headless nicht läuft.
- **Tests:** Playwright 1.63.0 (vorinstalliert, nicht die npm-Version 1.66) und vitest für das Kit

## 13. Meilensteine

**M0, Testseite (ca. ½ Tag, blockiert alles andere).** Eine private Claude-Seite mit:
- three (WebGPU und WebGL umschaltbar)
- Rapier-Auto, eine .glb, ein Klang
- Pointer-Lock und Touch
- Zustand halten über `claude.hot`

Joni öffnet sie am PC und am Handy. Gemessen wird:
- ob 3D und WASM laufen
- fps auf beiden Wegen
- wie lange eine neue Version braucht
- ob die 5-MB-Engine jedes Mal neu geladen wird

Danach fällt die Entscheidung über WebGPU oder Plan B. Falls 3D im Seitenfenster gar nicht läuft, wird die Ersatz-Vorschau (öffentliche GitHub-Pages-Seite oder lokales Vite am PC) erst dann mit Joni entschieden (Claudes Entscheidung: nicht vorab planen).

**M1, „Autospiel mit Waffen in zwei Looks“**
- Kit v0:
  - Schleife, Eingaben, Zustand halten
  - Fahrzeug (arcade und drift), MG und Rakete, explodierende Fässer
  - Schaden, KI (rammen, jagen und schießen), Wellen, Pickups
  - HUD, Spielgefühl, Klänge
  - Arena-Generator, Kameras Verfolger und Top-Down
  - Stufen low, medium und high
- Stile toon und realistic, etwa 40 Assets
- Werkzeuge: new, find, api, tune, check, stage, ship, ingest, credits
- CLAUDE.md, Skill new-game, eine Vorlage
- Erste Blender-Familien: Auto, Kiste, Fass, Rampe, MG-Aufsatz, Raketenwerfer, plus Skill new-asset
- **Joni spielt an und stellt das Fahr- und Waffengefühl ein.**
- **Abnahme M1** (Claudes Entscheidung): Die Ziele aus Abschnitt 2 gelten erst für das fertige Projekt. M1 ist abgenommen, wenn
  1. aus „Autospiel mit Waffen, toon, Verfolger“ in unter 10 Minuten und mit unter ca. 15k Tokens eine spielbare Claude-Seite entsteht und `check` grün ist;
  2. der Wechsel auf realistic eine Zeile ist und unter ca. 3k Tokens kostet;
  3. eine Änderung aus der Cloud in unter ca. 40 s sichtbar ist;
  4. das Spiel am Handy mit Touch spielbar ist;
  5. ein neues Modell per Blender-Generator entsteht und im Katalog landet.

  Weitere Perspektiven und export-godot folgen in M2.

**M2:** Figuren, Ego- und Third-Person-Kamera, Navmesh-KI, Vorlagen Zombie-Überleben und Arena-Shooter, Tuning-Regler, export-godot.

**M3:** Ultra-Stufe, Seiten- und Iso-Kamera, Plattformer-Vorlage, mehr Blender-Familien, GitHub Pages.

## 14. Risiken

1. **3D im echten Seitenfenster und am Handy ist ungetestet.** Dafür gibt es M0.
2. **Spaß kommt nicht automatisch.** Das Feintuning braucht Joni am echten PC. Zeit dafür ist in M1 eingeplant.
3. **„Alle Systeme fertig“ ist viel Arbeit.** Deshalb wird nur gebaut, was die aktuelle Vorlage braucht. Was mehrfach vorkommt, wandert ins Kit, und `check --all` schützt alte Spiele.
4. **Echt aussehende Modelle** gibt es frei kaum, vor allem keine Menschen. Bis zu einer späteren Quellen-Entscheidung bleibt „realistic“ realistisches Licht auf stilisierten Modellen.
5. **Engine-Größe und neue Versionen:** Lädt eine neue Version die 5 MB Engine jedes Mal neu? Gegenmittel: externe .wasm und mehrere Änderungen pro Veröffentlichung bündeln.
6. **Token-Kriechen:** Wenn die Spec zu eng ist, liest Claude doch den Kit-Code. Gegenmittel: `hub api`, die Nie-lesen-Liste und Muster ins Kit befördern.
7. **three.js ändert sich oft (TSL/WebGPU).** Gegenmittel: Versionen pinnen, Updates quartalsweise hinter Tests.

## 15. Dem Bauenden überlassen

- genaue Kit-Interna, Dateinamen innerhalb `kit/src`, Testaufbau
- Werte der Presets (die Erstabstimmung macht Joni)
- Auswahl der etwa 40 M1-Assets aus den Paketen
- Name und Sichtbarkeit des GitHub-Repos (Vorschlag: `spielwerk`, privat)
