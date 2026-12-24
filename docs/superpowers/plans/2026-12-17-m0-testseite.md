# M0 Testseite – Implementation Plan

> Veraltet: beschreibt den Hub mit Browser-Spielen, die am 24.12.2026 entfernt wurden (letzter Stand: Commit `5f1dc3b`).

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eine private Claude-Seite (Artifact) beweist, ob three.js (WebGPU/WebGL2), Rapier-WASM, ein meshopt-.glb, Klang, Pointer-Lock/Touch und `claude.hot` im echten Seitenfenster am PC und am Handy laufen, und misst fps und Ladezeiten. Der Code dafür ist zugleich das Fundament des Kits.

**Architecture:** Kleines TypeScript-Kit (`kit/src`) mit fester 60-Hz-Schleife, Rapier-Auto, umschaltbarem Renderer, Eingabe und Hot-State. Eine Probe-Seite (`probe/`) setzt es zusammen. esbuild bündelt alles in `dist/probe/` (Engine-Chunk mit Hash), das per `publish_files` als Artifact veröffentlicht wird. Logik-Tests laufen in Node (vitest), Seiten-Tests headless in Chromium (Playwright 1.63, SwiftShader/WebGL2).

**Tech Stack:** TypeScript 7, three 0.187.0 (`three/webgpu`), @dimforge/rapier3d-compat 0.21.0, nipplejs 1.0.4, esbuild 0.28, vitest 5, Playwright 1.63.0 (vorinstalliert), bpy 5.3.1, @gltf-transform/cli 4.5.1.

**Spec:** `docs/superpowers/specs/2026-12-17-spielwerk-design.md` (Abschnitte 3, 6, 9, 12, 13 M0)

## Global Constraints

- Versionen exakt pinnen: three 0.187.0, @types/three 0.187.0, @dimforge/rapier3d-compat 0.21.0, nipplejs 1.0.4, esbuild 0.28.x, vitest 5.1.x, typescript 7.0.x, @gltf-transform/cli 4.5.1.
- Playwright **nicht** per npm installieren: `require('playwright')` nutzt die globale 1.63.0, Browser in `/opt/pw-browsers`.
- Alles wird aus npm gebündelt, nichts per CDN laden. Keine fetch-Aufrufe an fremde Hosts, nur relative Pfade zu eigenen Dateien.
- Artifact-Grenzen: ≤ 256 Dateien und ≤ 64 MiB pro Veröffentlichung, ≤ 32 MiB pro Datei.
- URL-Zustand nur als einfacher Hash `#name` (z. B. `#webgl`), keine Query-Strings.
- Pointer-Lock, Vollbild und Audio nur aus einem Klick-Handler starten, Ablehnung abfangen.
- `localStorage` kann werfen, deshalb immer `try/catch`.
- Feste Physik-Schritte 1/60 s. Nichts in der Simulation hängt an `requestAnimationFrame`-Zeiten.
- Assets nur CC0/CC-BY/MIT. Code-Lizenzen kommen in `CREDITS.md` (Rapier: Apache-2.0).
- Texte auf der Seite auf Deutsch.

## Review Focus

1. **WebGPU fehlt** (Handy, ältere Browser): Die Seite fällt still auf WebGL2 zurück und zeigt `backend: webgl2` an, statt schwarz zu bleiben. → Test in Task 3.
2. **Kein `window.claude`** (lokal oder in Tests): Die Seite startet normal mit leerem Zustand. → Test in Task 5.
3. **Handy ohne Pointer-Lock und Tastatur:** Touch-Sticks erscheinen bei `pointer: coarse`, „Tippen zum Spielen“ startet Audio ohne Fehler. → Test in Task 4 und Task 6.
4. **Zustand von einer älteren Version** (anderes Schema): Er wird verworfen, die Seite startet frisch und stürzt nicht ab. → Test in Task 5.
5. **Physik bei schwankender Bildrate:** Dieselben Eingaben ergeben dieselbe Strecke, egal ob in 1 oder 4 Schritten pro Frame. → Test in Task 2.

---

### Task 1: Repo-Grundgerüst und Build

**Files:**
- Create: `package.json`, `tsconfig.json`, `.gitignore`, `CLAUDE.md`, `CREDITS.md`, `vitest.config.ts`, `tools/build-probe.mjs`, `probe/index.html`, `probe/main.ts` (Platzhalter), `tests/build.test.ts`

**Interfaces:**
- Produces: `npm run build:probe` → `dist/probe/index.html`, `dist/probe/engine.<hash>.js`, `dist/probe/probe.<hash>.js`; `npm test` (vitest); `npm run e2e` (Playwright-Skripte unter `tests/e2e/*.mjs`).

- [ ] **Step 1: Write the failing test** `tests/build.test.ts`: `it('build:probe schreibt index.html und gehashte Chunks')` führt `node tools/build-probe.mjs` aus und prüft:
  - `dist/probe/index.html` existiert
  - genau eine Datei passt auf `/^engine\.[a-f0-9]{8}\.js$/`, genau eine auf `/^probe\.[a-f0-9]{8}\.js$/`
  - index.html referenziert beide per relativem Pfad
- [ ] **Step 2:** `npx vitest run tests/build.test.ts` → FAIL (Skript fehlt)
- [ ] **Step 3:** `tools/build-probe.mjs` mit esbuild schreiben:
  - Einstieg `probe/main.ts`, `splitting: true`, `format: 'esm'`, `minify: true`, `entryNames: 'probe.[hash]'`, `chunkNames: 'engine.[hash]'`
  - Hashes auf 8 Hex-Zeichen kürzen
  - `three`, `three/webgpu` und Rapier landen im Engine-Chunk: per dynamischem Import aus `kit/src/engine.ts` als gemeinsamer Chunk
  - `probe/index.html` mit eingesetzten Dateinamen nach `dist/probe/` kopieren

  Außerdem `.gitignore` (`node_modules`, `dist`, `vendor-drop`, `.venv`) anlegen, `CLAUDE.md` (≤ 60 Zeilen: Zweck, Befehle, Nie-lesen-Liste `kit/src` · `node_modules` · `dist`, Regeln aus Global Constraints) und `CREDITS.md` mit den Code-Bibliotheken.
- [ ] **Step 4:** `npm i` und `npx vitest run tests/build.test.ts` → PASS
- [ ] **Step 5:** Commit `chore: Repo-Grundgerüst und Probe-Build`

### Task 2: Feste Schleife und Rapier-Auto

**Files:**
- Create: `kit/src/core/loop.ts`, `kit/src/physics/world.ts`, `kit/src/physics/car.ts`, `tests/physics/car.test.ts`, `tests/core/loop.test.ts`

**Interfaces:**
- Produces:
  - `createFixedLoop(step: (dt: number) => void, hz = 60): { advance(realDtSec: number): number /* Schritte */, stepN(n: number): void }`. Pro `advance` höchstens 5 Schritte (Spiralschutz).
  - `initPhysics(): Promise<RAPIER>` und `createWorld(R: RAPIER): World` mit Schwerkraft `(0,-9.81,0)` und Bodenplatte 200×200 m.
  - `createCar(R, world, opts?: { mass?: number; enginePower?: number; maxSteer?: number }): Car` mit `Car = { body: RigidBody; controller: DynamicRayCastVehicleController; setInput(i: { throttle: number; steer: number; brake: number }): void; update(dt: number): void; speed(): number; position(): {x:number;y:number;z:number} }`.
  - Startwerte: Masse 1200 kg, 4 Räder an `(±0.8, 0, ±1.3)`, Radius 0.35.

- [ ] **Step 1: Write the failing tests**
  - `loop.test.ts`: `advance(0.1)` mit 60 Hz liefert 5 Schritte, nicht 6 (Spiralschutz). `advance(1/60)` liefert 1.
  - `car.test.ts`:
    - `it('fährt bei Vollgas los')`: nach 180 Schritten mit `throttle: 1` ist `speed() > 8` m/s und `position().z` hat sich um > 10 m verändert.
    - `it('ist deterministisch')`: zwei Welten mit denselben Eingaben, eine per `stepN(180)`, die andere per 45× `stepN(4)`. Die Endpositionen sind auf 1e-4 gleich.
    - `it('steht still ohne Gas')`: nach 120 Schritten ist `speed() < 0.05`.
- [ ] **Step 2:** `npx vitest run tests/physics tests/core` → FAIL
- [ ] **Step 3:** Implementieren. Rapier-Compat lädt per `await RAPIER.init()`. `world.timestep = 1/60`.
- [ ] **Step 4:** Tests → PASS
- [ ] **Step 5:** Commit `feat(kit): feste Schleife und Rapier-Auto`

### Task 3: Renderer mit Backend-Umschalter und Messwerten

**Files:**
- Create: `kit/src/render/renderer.ts`, `kit/src/render/stats.ts`, `tests/e2e/renderer.mjs`, `probe/main.ts` (Szene: Boden, Licht, Würfel)

**Interfaces:**
- Produces:
  - `createRenderer(canvas: HTMLCanvasElement, want: 'auto' | 'webgpu' | 'webgl'): Promise<{ renderer: WebGPURenderer; backend: 'webgpu' | 'webgl2'; adapter: string }>`. Die Wahl kommt aus `location.hash === '#webgl'`, sonst `'auto'`. Bei `'webgl'` gilt `forceWebGL: true`. `adapter` ist der GPU-Name, sonst `'unbekannt'`.
  - `createStats(): { frame(cpuMs: number): void; snapshot(): { fps: number; p95FrameMs: number } }` mit gleitendem Fenster über 120 Frames.
  - `window.__hub = { backend, adapter, stepFrames(n: number): void, stats(): object, ready: boolean }` als Testschnittstelle.

- [ ] **Step 1:** `tests/e2e/renderer.mjs` schreiben: Playwright öffnet `dist/probe/index.html#webgl` über einen kleinen statischen Server (`node:http`, Port 0) und wartet auf `window.__hub.ready`. Geprüft wird:
  - `backend === 'webgl2'`
  - Screenshot ist nicht einfarbig (≥ 2 verschiedene Pixelwerte in der Mitte)

  Zweiter Lauf ohne Hash mit `navigator.gpu` per `addInitScript` gelöscht: `backend === 'webgl2'` (Review Focus 1).
- [ ] **Step 2:** `npm run build:probe && node tests/e2e/renderer.mjs` → FAIL
- [ ] **Step 3:** Implementieren. `await renderer.init()` aufrufen und im `catch` mit `forceWebGL` neu versuchen.
- [ ] **Step 4:** → PASS (gibt `OK renderer` aus)
- [ ] **Step 5:** Commit `feat(kit): Renderer mit WebGPU/WebGL2-Wahl und Messwerten`

### Task 4: Eingabe (Tastatur, Gamepad, Touch) und Klang

**Files:**
- Create: `kit/src/input/input.ts`, `kit/src/audio/audio.ts`, `tools/make-wav.mjs`, `probe/assets/horn.wav` (erzeugt), `tests/input/input.test.ts`

**Interfaces:**
- Produces:
  - `createInput(el: HTMLElement, opts: { touch: boolean }): { read(): { throttle: number; steer: number; brake: number }; dispose(): void }`. Belegung: W/S oder Pfeil hoch/runter → throttle ±1, A/D → steer ∓1, Leertaste → brake 1. Gamepad: Achse 0 → steer, RT minus LT → throttle. Touch: zwei nipplejs-Sticks (links lenken, rechts Gas/Bremse).
  - `isCoarsePointer(): boolean` aus `matchMedia('(pointer: coarse)')`.
  - `createAudio(): { unlock(): Promise<boolean>; play(name: 'horn'): void }`. `unlock` wird nur aus dem Klick- oder Tipp-Handler aufgerufen und liefert `false` statt zu werfen.
  - `tools/make-wav.mjs`: 0,4 s Hupen-Ton als WAV (2 Sinus-Töne 400/500 Hz, 22050 Hz, 16 bit mono).

- [ ] **Step 1:** `input.test.ts` (jsdom):
  - Keydown `KeyW` ergibt `throttle 1`, Keyup ergibt `0`.
  - `KeyA` und `KeyD` zusammen ergeben `steer 0`.
  - Mit `touch: true` gibt es 2 nipplejs-Zonen im DOM.
- [ ] **Step 2:** → FAIL
- [ ] **Step 3:** Implementieren und WAV erzeugen.
- [ ] **Step 4:** → PASS
- [ ] **Step 5:** Commit `feat(kit): Eingabe und Klang`

### Task 5: Zustand halten über `claude.hot`

**Files:**
- Create: `kit/src/core/hot.ts`, `tests/core/hot.test.ts`

**Interfaces:**
- Produces: `bootWithHot<S>(opts: { schema: number; getState: () => S; start: (restored: S | null) => void }): void`.
  - Mit `window.claude?.hot`: `snapshot(() => ({ schema, state: getState() }))` registrieren, dann `ready(d => start(d?.schema === schema ? d.state : null))`.
  - Ohne: `start(null)`.
- Probe-Zustand: `{ seed: number; car: { p: [x,y,z]; q: [x,y,z,w]; v: [x,y,z] }; backend: string }`.

- [ ] **Step 1:** `hot.test.ts`:
  - Ohne `window.claude` wird `start(null)` aufgerufen (Review Focus 2).
  - Mit einem Mock, dessen `ready` `{schema:1,state:{a:1}}` liefert, wird `start({a:1})` aufgerufen.
  - Bei Schema 0 wird `start(null)` aufgerufen (Review Focus 4).
  - Der registrierte Snapshot liefert `{schema:1,state:getState()}`.
- [ ] **Step 2:** → FAIL
- [ ] **Step 3:** Implementieren.
- [ ] **Step 4:** → PASS
- [ ] **Step 5:** Commit `feat(kit): Hot-State über claude.hot`

### Task 6: Blender-Auto als meshopt-.glb und fertige Probe-Seite

**Files:**
- Create: `blender/gen/probe_car.py`, `tools/build-asset.sh`, `probe/assets/car.glb` (erzeugt), `probe/main.ts` (vollständig), `probe/ui.ts`, `tests/e2e/probe.mjs`

**Interfaces:**
- Consumes: alles aus Tasks 2–5.
- Produces:
  - `probe_car.py` (bpy, headless) baut eine Karosserie aus Würfeln und Fasen sowie 4 Räder als eigene Objekte `wheel_FL/FR/RL/RR`. Maße: Meter, +Y oben, vorne +Z, Ursprung unten mittig. Export als `src.glb`.
  - `build-asset.sh`: `gltf-transform optimize src.glb car.glb --compress meshopt --texture-compress webp --join false --flatten false --instance false`.
  - Die Probe-Seite zeigt:
    - Auto auf Boden mit Rampe, Verfolgerkamera
    - Overlay: Backend, GPU, fps, p95-Frame, Ladezeit bis erstes Bild, Engine-Bytes (`performance.getEntriesByType('resource')`), ob der Engine-Chunk aus dem Cache kam (`transferSize === 0`), Hot-Zustand wiederhergestellt ja/nein
    - Knöpfe „Tippen zum Spielen“ (Audio freischalten und bei Maus Pointer-Lock anfordern), „WebGL erzwingen“ (setzt `#webgl` und lädt neu), „Hupe“, „Messwerte kopieren“ (`navigator.clipboard.writeText` im Klick-Handler mit Rückmeldung bei Ablehnung)
    - Touch-Sticks bei `isCoarsePointer()`
  - Titel und `<meta name="claude:search">` laut Spec-Regeln.

- [ ] **Step 1:** `tests/e2e/probe.mjs`:
  - Seite mit `#webgl` laden, `__hub.ready` abwarten.
  - Gas per `keyboard.down('KeyW')` drücken, `__hub.stepFrames(180)` aufrufen.
  - Die Auto-Position hat sich um > 5 m verändert, die .glb ist geladen (4 `wheel_*`-Knoten vorhanden), Screenshot nach `dist/probe-shot.png`.
  - Zweiter Lauf mit `hasTouch: true, isMobile: true`: nipplejs-Zone sichtbar, Klick auf „Tippen zum Spielen“ wirft keinen Seitenfehler (`page.on('pageerror')` bleibt leer) (Review Focus 3).
- [ ] **Step 2:** `python -m venv .venv && .venv/bin/pip install bpy==5.3.1`, dann `tools/build-asset.sh` → `probe/assets/car.glb` existiert, ≤ 200 KB.
- [ ] **Step 3:** `npm run build:probe && node tests/e2e/probe.mjs` → FAIL, dann implementieren.
- [ ] **Step 4:** → PASS, Screenshot ansehen: Auto und Boden erkennbar.
- [ ] **Step 5:** Commit `feat(probe): vollständige Testseite mit Blender-Auto`

### Task 7: Veröffentlichen und Messprotokoll

**Files:**
- Create: `tools/stage-probe.mjs`, `docs/m0-messung.md`, `probe/artifact.json` (erzeugt)

**Interfaces:**
- Produces:
  - `stage-probe.mjs` schreibt `dist/probe/.publish.json` mit `[{ as, path }]` für alle Dateien und prüft die Grenzen (≤ 256 Dateien, Datei ≤ 32 MiB, gesamt ≤ 64 MiB). Bei Verstoß Exit-Code 1.
  - `probe/artifact.json`: `{ slug, version }` nach dem ersten Veröffentlichen.

- [ ] **Step 1:** `node tools/stage-probe.mjs` → gibt Dateiliste und Gesamtgröße aus, Exit 0.
- [ ] **Step 2:** Mit `publish_files` veröffentlichen (Titel „Spielwerk Testseite“, Icon `game`) und Slug und Version in `probe/artifact.json` speichern.
- [ ] **Step 3:** Kleine Änderung, z. B. die Overlay-Farbe, neu bauen und nur die geänderten Dateien im Patch-Modus veröffentlichen. Die Zeit vom Befehl bis zum Ergebnis in `docs/m0-messung.md` eintragen.
- [ ] **Step 4:** `docs/m0-messung.md` als Vorlage für Joni anlegen. Pro Gerät (PC Desktop-App, PC Browser, Handy) gibt es eine Zeile mit:
  - 3D läuft?
  - Backend, fps, p95
  - Ladezeit, Engine aus Cache?
  - Zustand nach neuer Version erhalten?
  - Touch und Klang ok?

  Darunter der Entscheidungsweg laut Spec M0:
  - fps am Handy auf WebGL2 schlecht → Plan B (WebGLRenderer + postprocessing für low/medium)
  - kein 3D im Seitenfenster → Ersatz-Vorschau mit Joni klären
- [ ] **Step 5:** Commit `feat(probe): Veröffentlichung und Messprotokoll` und Push auf `claude/spielwerk-design`.
- [ ] **Step 6:** Joni öffnet den Link am PC und am Handy und schickt die kopierten Messwerte. Ergebnis in `docs/m0-messung.md` eintragen und Renderer-Entscheidung festhalten. Danach folgt der Plan für M1.
