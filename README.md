<div align="center">

# Spielwerk

### Build a playable first version. Try each patch. Change direction while you play.

**An AI game creation hub for 3D browser games:** you chat, [Claude Code](https://claude.com/claude-code) edits the game, and the preview right next to the chat reloads on its own, with your game state kept.

[![three.js](https://img.shields.io/badge/three.js-0.187-000000?logo=threedotjs&logoColor=white)](https://threejs.org)
[![WebGPU](https://img.shields.io/badge/WebGPU-WebGL2_fallback-005A9C)](https://www.w3.org/TR/webgpu/)
[![Rapier](https://img.shields.io/badge/physics-Rapier_0.21-orange)](https://rapier.rs)
[![Claude Code](https://img.shields.io/badge/built_with-Claude_Code-D97757?logo=anthropic&logoColor=white)](https://claude.com/claude-code)
[![Node](https://img.shields.io/badge/node-%E2%89%A520-339933?logo=nodedotjs&logoColor=white)](https://nodejs.org)
![Status](https://img.shields.io/badge/status-prototype-yellow)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

<img src="docs/images/hero.jpg" alt="Three real in-engine captures: a city street at dusk with lit windows, a furnished living room you can walk into, and the platformer hero Pip flipping between floating islands" width="100%">

<sub><i>Every image in this README is a real capture from the engine running in a browser. No paintovers, no concept art.</i></sub>

**4 game types · enterable houses · cinematic graphics · photo mode · 53 PBR materials · runs in your browser**

</div>

---

## What is Spielwerk?

Spielwerk (German for "game works") is a **no-code AI game maker** for people who would rather play games than set up build tools. You write something like *"a shooter in a city at dusk where I clear three houses"* or *"make the jumps floatier and add a star on the roof"*. Claude Code edits the game files, the hub rebuilds them, and the game updates in your browser a moment later.

Under the hood it is a **three.js game engine kit** (WebGPU with automatic WebGL2 fallback, Rapier physics, touch controls, post-processing) that a game *uses* rather than *rewrites*. A whole game lives in a single `game.js`: it names ready-made parts and adds a few rules. Claude writes very little code per change, so changes are fast and cheap. Call it **vibe coding for 3D browser games**, with the guard rails built in.

> **Heads-up:** the hub UI and the example games are currently in **German** (for example *Werte* = values, *Ansicht* = view, *Werkstatt* = workshop). The code and this README are easy to follow anyway.

---

<img src="docs/images/hub-dark.jpg" alt="The Spielwerk hub in dark mode: inspector with weapon, attachment and player groups next to the Häuserkampf start screen" width="100%">

## Why it is easy

| You do | Spielwerk does |
|---|---|
| **Double-click** the Spielwerk icon (Ubuntu) | Pulls the latest version from GitHub (backs up your own changes first), starts a local server, opens a GPU-accelerated browser window |
| **Type** what you want in the chat | Runs Claude Code with your own Claude subscription, no API key needed |
| **Pick a mode** | *Schnell*, *Normal*, *Gründlich* or *Meisterwerk* (multi-agent). A traffic light shows how much of your usage limit is left |
| **Watch** | A live activity bar shows what Claude is doing: thinking, editing, steps, time and tokens for this job |
| **Play** | The preview rebuilds and reloads by itself, and you land where you were |
| Don't like it? Click **undo** | Every Claude run snapshots the game files first, so one click restores them |
| Happy? Click **Speichern** (save) | Commits and pushes your branch to GitHub. On `main` it first switches to a new `wip/…` branch |
| Something broke? | Build and runtime errors show up as a card with a *"let Claude fix it"* button |

---

## Start here

The library opens before the 3D scene. Choose a cover, reopen a recent project or type “MX mit sauberen Whips”. In the local Studio the prompt carries into a project you can name and start. In the static browser build it finds the matching sample.

![Library with game previews](docs/images/spielwerk-library.jpg)

**Einstellungen → Speicher** lists on-demand runtime files and licensed game assets by size. On localhost or HTTPS a service worker stores supported files as the game requests them. You can also install a listed pack ahead of time. Removing a pack deletes its browser copy and stops automatic storage of those files until you reinstall. It does not erase the working tree, browser HTTP cache or saves. The project still contains the original bundled assets. No third-party code is installed from prompt text. Rapier is loaded separately for games that use it.

**Direkt spielen** in the local chat applies compatible live controls without a Claude request. Use **Rückgängig** to revert. **Lokal prüfen** opens the full comparison. For custom changes send the prompt as usual.

## Versionen · Live Forge

Open **Versionen** (F8) in the local hub to test intermediate patches. Enter a goal, choose how closely Claude should follow it, and select **Mit Claude entwickeln**. This sends the active game.js, a compact project context and your request to your own Claude Code CLI. Forge uses the selected model and effort. The regular chat remains available for multi-file edits.

- **Play during development.** Select **Weiterspielen**. Claude streams a plan and up to five sequential edits in one request. The header shows how many are ready. Each edit is applied to an isolated in-memory copy, checked for syntax and a default export, and saved independently. Stop a job to keep its completed patches.
- **Review and switch.** Open **Code** to inspect the changed range compared with the current game. **Spielen** replaces only this project's game.js after confirmation. A failed build restores the previous file. If startup stalls, a recovery button appears after 12 seconds. The usual hot reload attempts to keep compatible player state. Saved versions contain source, not full save games.
- **Change direction.** Select an earlier version, then start a new request to branch from it. The latest 24 distinct sources are stored per project under the local state directory. Unrelated files and local slider overrides are not versioned. Check generated code before running it.
- **Instant local changes.** Matching non-restart settings such as “Whip” can be applied without contacting Claude. Opt in to automatic local changes when submitting a Forge request. Code patches always require confirmation.
- **F8 feedback.** Review the captured game view and optionally click a target. Starting the request includes the image, position, direction and FPS. Remove the image to omit those data. Dictation is available only when the runtime supports speech recognition and may use an external speech service.

The patch protocol depends on Claude producing valid JSON lines. Interrupted or malformed output can leave fewer patches than requested. Token counts exclude cache usage. This is a local development workflow, not a sandbox for running untrusted JavaScript.

## Start a project locally

Choose **＋ Neues Spiel** in the local app. Enter a title and try “Motocross mit 2 Runden und 3 Gegnern”, “Shooter bei Nacht mit 150 HP”, “Drift mit 350 PS” or “Plattformer mit Mondgravitation”. Choose a kit manually if needed. The preview lists the settings applied locally. Other ideas need further editing.

**Lokal starten** builds a playable copy without contacting Claude. **Mit Chat-Entwurf öffnen** also prepares your request for review. Send it when ready. Each project has its own `games/studio-…/game.js`. It shares the engine and asset library. The build discovers projects through `studio.json` and loads their code on demand. The manifest records the starting kit and applied settings. The free-form prompt stays out of project files.

## Studio workflow

In the local app, try typing “Whip” in the MX chat and choose **Lokal prüfen**. Studio suggests compatible settings without sending a message. Review the values, apply them together, or reopen Studio to reverse the last application in this page session. Local tuning persists on this device. The restart button is labeled explicitly when a change requires rebuilding the level.

On wide windows (1241 px and above), switch between draft, editing, system and game-only layouts. **Escape** exits the game-only layout. Smaller windows retain the existing drawers.

Under **Projekt-DNA**, save the goal, visual direction and rules for this game. The notes stay in local storage and accompany messages to Claude for this project, alongside up to 20 local tuning overrides. Clear the fields and save to remove the notes. **Technik** shows current metrics and exports a JSON profile with the saved notes and game settings. It contains no scene geometry or game code.

## From a prompt to a verified patch

The studio and chat show a live focus summary while you type. Explicit kit selection wins. Automatic matching prioritizes genres over incidental mentions, ignores common exclusions and distinguishes a frame rate like “100 FPS” from a shooter. Examples for the German prompt matcher include “Rallye mit 144 km/h ohne Ansagen” and “Motocross ohne Gegner”. The original request still goes to Claude.

- New project briefs cover a playable first minute, a goal, a distinctive moment and a retry. Patch briefs prioritize preserving existing behavior. Recognized topics add specific guidance for controls, driving, tricks, combat, visuals, onboarding and performance.
- In Meisterwerk, try “Lass die Rallye schneller beschleunigen”. The hub samples the current preview and the rebuilt game with the same scripted inputs. It compares speed after 1.5 seconds, fractional braking response, steering response or jump height gain when requested and supported. A change must exceed 0.5% in the requested direction and the small numerical tolerance. Unavailable measurements are flagged for manual review. These are short scenarios, not comprehensive handling or balance tests.
- Expand a test card in the live chat to see start, movement and action frames. The review uses Low by default. Enable **Bildprüfung auf Hoch** for visual work. The server sends the three frames as one JPEG and checks for changed project or engine files before accepting a review. Repeated unchanged rounds with failing checks stop automatically. Screenshots are from the game canvas and omit HTML overlays.
## Alpine graphics and performance

Rally, Downhill and MX share instanced roadside vegetation and revised conifer silhouettes. Downhill has separate trail and forest floor textures. High and above add normal and roughness maps to Downhill and Rally surfaces. Ultra uses native output in driving games at automatic scale. Kino and explicit SSAA remain available.

For a 100 FPS target select **Werkstatt → Ansicht → Ziel-FPS → 100** and leave resolution on Auto. During gameplay, sustained misses reduce pixel density in steps to 72% of the starting value. Sustained recovery increases it again. Explicit scales, SSAA and Kino bypass this adjustment. Display refresh and hardware still limit actual FPS. Compare the same course and camera at native resolution before enabling adaptation.

New installations default to 15 GiB for automatic imports. Existing saved limits are preserved. When enabled in the library settings, Blender on PATH can produce a separate low-detail GLB for eligible self-contained static Sketchfab meshes. The original remains available. Use the optional game-relative `lod` path in `loadModel` for Low and Medium. CC BY imports include attribution in CREDITS.md. Keep the credits with distributed builds.

## Studio quality settings

Use **Lokal starten** for a local template or **Mit Claude entwickeln** to submit your idea as a Meisterwerk task. The latter uses your Claude account. Under **Bibliothek → Einstellungen**, choose a style, project references and limits before starting a task. Selected project summaries and a saved reference excerpt (up to 1,200 characters) become prompt context. This selection controls the brief, not Claude Code's filesystem permissions.

- The studio suggests existing mechanics, tuning presets and local materials. For recognized model and material requests, automatic search can import up to two matching CC0 or enabled CC BY 4.0 assets from supported catalogs. Provider credentials may still be required. Disable automatic search to stay local for assets.
- Browser packs and automatic project imports have separate default limits of 2,048 and 15,360 MiB. Zero disables new automatic storage in that category. Existing files remain in place. Manual project imports are separate.
- With review enabled, Meisterwerk rebuilds the preview and runs game-specific checks in an isolated preview frame. The next Claude round receives the report and a three-frame JPEG of the game. Keep the hub open. The default 95% target measures technical checks only. Mandatory checks and a visual review without further edits are required for acceptance.
- The default 60,000-token budget is checked **between responses**. One response can exceed it. Cached reads are excluded. Missing usage, a preview timeout or eight rounds stop the loop. Use an actual play session to judge handling, difficulty and fun.

## Worlds, assets and play checks

- **Neues Spiel → Weltgenerator** offers three blueprints per kit. Pick a seed from 1 to 50, toggle compact mode, or choose the unchanged layout. The diagram is schematic. Generated settings are saved in the project alongside the original kit logic.
- **Assets → Assets suchen** lets you add up to 20 results to a per-project download queue. Review the licenses and click **Paket laden**. Existing imports are skipped. You can stop after the current item and resume later. The inventory counts files in completed download folders, excluding the built-in library.
- **System → Leistung vergleichen** measures frame intervals for ten seconds. Repeat with the same window and camera. A lower quality trial is temporary. The target is a comparison criterion, not a frame limiter.
- **Studio → Technik → Start testen** simulates movement before starting a run, checks runtime-specific conditions, and reloads the preview. It does not prove that the entire game can be completed.
- **Studio → Technik → Szene als GLB** exports visible static meshes with base colors for Blender and glTF tools. It skips animated skins and custom shader meshes. Textures, logic, physics and animation are not transferred. Review asset licenses before sharing. The exporter stops at 25,000 objects or 96 MiB of source geometry.

## Example games

Seven games ship with Spielwerk. Each defines its gameplay in a single `game.js` file on top of the shared engine.

### Nachtflut – island survival

Select **Nachtflut** to play immediately. To make your own version, try “Zombie-Survival auf einer Insel mit 6 Zombies” in **Neues Spiel**. Choose **Mit Live Forge öffnen** to carry the idea into the editor. Review the prompt and send it when you’re ready to use Claude.

Walk up to a battery crate and carry it back to the radio mast. Each delivery restores health and ammo and strengthens the mast’s defensive pulse. Bring back all three batteries and survive three waves to unlock evacuation at the southern beacon. Stay on the island to keep fighting.

Try a first patch while playing. Mark a spot with **F8** and ask for cover between the battery and the mast. Compatible reloads retain mission progress so you can test the route again.

### Häuserkampf: tactical shooter in a city you can walk into

<img src="docs/images/shooter-firefight.jpg" alt="Häuserkampf: first-person rifle view in a firefight on a city street" width="100%">

Clear three marked houses, then reach the extraction point. The district is generated: streets, sidewalks, parked cars, street lamps and shops. **Some houses are fully enterable**, with rooms, doors, stairs and furniture; the rest are solid facades, so the city stays fast. Six weapons (pistol, rifle, shotgun, sniper, grenade, rocket launcher) and attachments (scope, suppressor, extended mag, grip, laser), all adjustable live in the sidebar. Enemy soldiers patrol, take cover and shoot back.

<table><tr>
<td><img src="docs/images/shooter-interior.jpg" alt="Furnished living room inside an enterable house: sofa, dining table, bookshelf, TV, lamp"></td>
<td><img src="docs/images/shooter-street.jpg" alt="City street at dusk with lit windows and parked cars"></td>
</tr></table>

### Sternensprung: a 3D platformer above the clouds

<img src="docs/images/platformer-star.jpg" alt="Pip jumping up to a glowing star at sunset" width="100%">

Run, double jump, flip, dash, wall jump and ground pound across floating islands. Collect 10 stars, hit the checkpoints and jump into the portal on the summit. Your best time is saved, and a **ghost of your best run** races you next time. Ferries, crumbling plates, trampolines, conveyor belts, spinning beams and spikes are all ready-made parts you place by name.

<table><tr>
<td><img src="docs/images/platformer-flip.jpg" alt="Pip doing a flip over a gap next to stepping stones"></td>
<td><img src="docs/images/platformer-course.jpg" alt="Wide view over the course from a bonus island up to the summit"></td>
</tr></table>

### Falllinie & Pass 17

| Downhill · Falllinie | Rallye · Pass 17 |
|---|---|
| ![Downhill in the forest](src/hub/covers/downhill.jpg) | ![Pass 17 on gravel](src/hub/covers/rallye.jpg) |
| Pedal into a lip and tap Space or pad A for a jump. Land along the slope. | Read the next bend and hold Space or pad A for the handbrake. Score drift points on gravel. |

Downhill uses split gates at 100 m intervals. R recentres the bike with a two-second penalty.

#### Pass 17 · Rally

| Stage selection | Cockpit |
|---|---|
| ![Stage selection](docs/images/pass17-start.jpg) | ![Snow stage](docs/images/pass17-cockpit.jpg) |

Choose Kozji Pass (gravel), Kehrenwand (asphalt) or Bijeli Vrh (snow) before the start. The clock starts on throttle. The car has its own heading and lateral velocity, separate front and rear tyre forces, load transfer, six automatic gears and a rear handbrake. It is a simplified planar simulation. The suspension and body movement are visual.

| Action | Keyboard | Standard controller |
| --- | --- | --- |
| Accelerate / brake, then hold to reverse | W / S | RT / LT |
| Steer | A / D | Left stick |
| Handbrake | Space | A |
| Chase, cockpit, hood, wide view | C | Y |
| Recover (+3 s) | R | B |
| Pause | P | Start |

A 1 is tight, a 6 is fast. The navigator shows approach speed and braking cues. Spoken calls require an installed local German speech voice. Gravel and snow reduce grip. Impacts cost engine power and recovery adds three seconds. Compare sector splits against your best run with the same stage and handling. Live handling changes make that attempt a practice run.

### Straßenrausch

Choose this separately from Häuserkampf for a faster arcade run. Chain eliminations within six seconds for up to 12× bonus points. Every third combo tier grants health. The tactical game retains its own time record and regeneration.

### MX & Trackbuilding – Race, Track Builder and Jump Lab

<img src="docs/images/mx-paddock.jpg" alt="MX &amp; Trackbuilding at the starting gate" width="100%">

**Five MX looks** live in the paddock. Use the arrows or LB/RB to preview them. **Ansicht → Darstellung → Art-Style** groups the five under the game name, with the remaining Hub styles below. The selection is saved locally per game. Weather and quality are independent.

Alpine MX is the default. Below, clockwise from top left, are Red Clay, Night Circuit, Timberline and Race Ink. On the race circuit, Night Circuit marks the track edges in cyan and the outside of turns in amber.

<img src="docs/images/mx-looks.jpg" alt="The same MX start gate in Red Clay, Night Circuit, Race Ink and Timberline" width="100%">

**Build a line and ride it.** In Track Builder, take the excavator with **2**, choose a jump with **N**, then shape the takeoff. Press **T** for a test run and **Y** to return to the machine. On larger displays the side profile overlays your last nearby flight in white over the current terrain in amber. The zero mark is the work point. The chart shows a measured attempt, so it only appears with a flight path once you have landed a jump over 5 m.

<img src="docs/images/mx-worksite.jpg" alt="Excavator and live side elevation at Sunrise" width="100%">

Repeated passes compress the surface in Track Builder by up to 7.5 cm. Wet dirt, steering and braking increase wear. Save your construction with **V**. Tyre marks and compaction are session effects. Race and Jump Lab retain their original riding surfaces.

**Ride by ear.** Single-cylinder exhaust pulses, filtered intake and rolling noise respond to revs, gear changes, surface and wheel contact. The rider shifts under braking, looks into turns and absorbs landings.

Select the 250 F or the stronger low-speed 450 F and choose daylight, sunset, rain or changing weather. Wet dirt has less grip. Jump Lab keeps its fixed speed and dry handling across presets.

**Flow Whip** — Steer with A/D or stick X in the air. Let go before landing. The bike now turns its tail out with limited roll and recovery near the ground.

**Easy excavator** — Press 2 in Track Builder. Use N/B to move between features. Hold click or Shift to raise, Ctrl to lower. G cycles takeoff, landing and smoothing. H smooths, Z undoes. F2 switches to manual digging.

**Wheelies** — Hold Shift with throttle for assistance. For manual balance, roll straight at 25–65 km/h, give it gas and pull back for about half a second. Ease the stick toward the middle as the front rises. On a keyboard, pulse Q. Tap the rear brake to recover before you loop out. Set the front down to bank the distance.

| Action | Standard gamepad | Keyboard |
| --- | --- | --- |
| Throttle / brake, steering | RT / LT, left stick X | W / S, A / D |
| Shift weight back / forward | Left stick down / up | Q / F |
| Rear brake, trick, scrub with steering at takeoff | RB, A, X | X, Shift, G |
| Toggle manual, change gear | R3, D-pad up/down | H, Page Up/Down |
| Camera, reset, pause | Y, B, Start | C, R, P |

In the menu, use D-pad left/right for mode, up/down for park, X for weather, Y for engine and A to launch. In Track Builder click the left stick to cycle vehicles. On machines use the right stick for camera, up/down for tool height, LB/RB for digging and depositing, X for profile, A to test and B to exit. In Jump Lab Y switches ends, LB/RB shape the terrain and A starts the attempt.

Use **F7** for photo mode and **F9** for the workshop comparison in MX. Press **M** or **View** to return to the mode menu. Switching modes rebuilds the scene. Save your changes first.

- **Rennen** keeps the original race, opponents and replay.
- **Track Builder** starts on foot. Move with WASD, use E near a vehicle or press 1–4 for the bike, excavator, bulldozer or unlimited dump truck. Use V to save one local layout, L to load, Z to undo and Shift+Delete to reset the terrain.
- **Jump Lab** gives you six fixed-speed jumps. Use G to switch between takeoff and landing, W/S to position the tool, J/K to shape the ramp and T to test. Aim for the descending side of the green marker. Compare the yellow trajectory with your new profile. B/N select unlocked challenges.

Choose **Prairie Run** for long sweepers, **Switchback** for rhythm sections or **Red Ridge** for higher jumps. **Original** opens the earlier circuit and its saved terrain. Each map has a separate local save slot. Save with V before switching maps.

In Track Builder, press 3 for the dozer and N/B to move between features. G cycles takeoff, landing and rollers. Hold J briefly to raise the profile. Press T for a running start and hold W to ride. Y returns to the machine. R/F orbit the work vehicle. The bike reports distance and airtime on landing. Leave room to brake when building outside the prepared lines.

**Machine controls** — Right-drag to orbit, scroll to zoom, C for the overhead camera and Home to reset. F1 shows additional controls. Shift raises the tool and Ctrl lowers it. Use X to lower while driving to avoid browser shortcuts.

| Vehicle | How to use it |
| --- | --- |
| Excavator | Hold K to dig, raise the arm, swing with U/O and empty with J. I/Q controls reach. Holding left click digs when empty and unloads when carrying soil. Capacity is 12 m³. |
| Bulldozer | Lower the blade and drive forward to move existing soil. Raise it to travel. H or left click smooths. G and J/K remain available as assisted jump shaping controls. |
| Dump truck | Raise the bed and drive to spread unlimited material. Lower the bed to stop. Tap J or hold left click for a momentary pour with the bed down. G switches between wide and narrow streams. |

Soil uses a height grid with local settling and simplified traction. The assisted profiles and Jump Lab allow adding and removing material freely. Dirt edits affect the same height field used by the bike. Your saved layout is separate from the race.

<img src="docs/images/mx-whip.jpg" alt="MX & Trackbuilding: two riders whip over a big table jump in front of a cheering grandstand" width="100%">

Line up at the start gate with four AI rivals, wait for the lights and go for the holeshot. Three laps over tables, doubles, whoops and rutted berms, with a live position tower, lap times and a saved best lap. Whip, scrub, do a *Superman* or *Nac-Nac*, and land on the downslope to keep your flow. Rivals jump, battle and sometimes crash. After the finish, a **TV-style replay** of your lap plays with trackside, jump, drone and heli cameras. Set rivals to 0 for free riding.

<table><tr>
<td><img src="docs/images/mx-gate.jpg" alt="Five riders launching out of the start gate"></td>
<td><img src="docs/images/mx-replay.jpg" alt="TV replay with letterbox bars: jump camera in slow motion"></td>
</tr></table>

---

## Features

### Cinematic graphics that pick themselves

Four quality tiers: *Niedrig*, *Mittel*, *Hoch* and *Ultra*. Ultra adds ambient occlusion (GTAO), bloom, a filmic colour grade, SMAA, motion blur and 4K shadow maps. On first start Spielwerk detects your GPU and picks the tier: an RTX or Radeon card goes straight to Ultra, and the game steps down by itself if the frame rate drops. If the browser runs on software rendering or the integrated GPU, a banner tells you how to fix it.

### Photo mode

<img src="docs/images/photo-mode.jpg" alt="Photo mode panel with focus distance, blur, exposure, focal length and colour looks over a blurred game scene" width="100%">

Press **F** in any game. Fly the camera freely, set focus distance and depth of field, exposure and focal length, pick a look (*Natural, Cinema, Warm, Cold, Noir*) and save a high-resolution image.

### 53 real materials and HDRI skies

<img src="docs/images/derby-realistic.jpg" alt="Schrott-Derby on cracked asphalt with realistic light" width="100%">

A built-in library of **53 CC0 PBR materials** (grass, dirt, mud, asphalt, concrete, brick, plaster, wood, tiles, metal …) and HDRI skies. One line puts them in a game: `world.ground: 'lib:asphalt_nass'`.

### One line changes the whole look

<img src="docs/images/styles.jpg" alt="The same Schrott-Derby frame in Toon, Low-Poly and Realistic style" width="100%">

`style: 'toon' | 'lowpoly' | 'realistic'` switches materials, light, shadows and colours. The game logic stays untouched. The image shows the same frame in all three styles.

### A real inspector, not a settings page

<img align="right" src="docs/images/tune.jpg" alt="Werkstatt sidebar for MX & Trackbuilding: compact rows with value bars, two changed values marked, search, presets and A/B" width="240">

Every game declares its own **tune** values in groups (engine, chassis, weapons, jump …), and the sidebar shows them as a compact inspector that applies **while you play**:

- **Drag** a number to change it (Shift = fine), click to type, double-click to reset. Changed values are marked.
- **Search** across all settings (`/`), **presets** per game ("Drift-Monster", "Mein Setup"), and **A/B** to flip between your values and the defaults live.
- **Ansicht:** art style, camera, quality tier and every effect on its own (shadows, view distance, AO, bloom, motion blur, anti-aliasing, render scale), FPS graph, field of view, mouse speed, volumes.
- **Tasten:** the key map of each game, rebindable.
- **"An Claude geben"** (*hand to Claude*) writes your numbers into `game.js` as the new defaults.

<br clear="right">

### AI 3D model search with "build it in"

<img align="right" src="docs/images/assets.jpg" alt="Assets tab: model search notice and the built-in parts catalog with category filters" width="240">

Type a word such as *motocross* or *rocket launcher* in the **Assets** tab:

1. A small Claude model (Haiku, with no tools) turns it into English search terms.
2. The local server searches **Sketchfab** and **Poly Haven** in parallel and keeps only **CC0 and CC-BY** models that can be downloaded. Sketchfab downloads use your own free Sketchfab token, which is stored locally and never shown.
3. Click **"Einbauen lassen"** (*build it in*). The model is downloaded into `games/<game>/assets/<name>/`, its source and license are recorded in `herkunft.json` and `CREDITS.md`, and Claude gets the job of putting it into the game. For example: *"use this dirt bike, I want to ride it now"*.

Below the search is the built-in parts catalog (vehicles, weapons, props, nature, pickups), with search and filters. The model search runs only in the local hub; in a hosted preview (as in the screenshot) the tab shows a notice instead.

<br clear="right">

### Choose how hard Claude thinks

Four chat modes: **Schnell** (Sonnet, quick fixes), **Normal** (Opus, the default), **Gründlich** (Opus, deeper reasoning) and **Meisterwerk** (Opus at the highest level with **Ultracode** multi-agent workflows: draft several approaches, build in parallel, review), which is used for one job and then switches back. Every job shows its time and token count, and a traffic light warns you before your usage limit runs out. *Erweitert* lets you set model and reasoning level by hand.

### Plays on your phone

<img align="right" src="docs/images/phone.jpg" alt="Schrott-Derby on an iPhone with touch buttons" width="220">

Touch controls are built in: a floating stick that appears wherever you put your thumb, plus action buttons (MG, rocket, flip). The sidebar folds into a **Werkstatt** (*workshop*) button. On desktop you get keyboard and mouse, pointer lock and fullscreen.

### Hot reload that keeps your run

When Claude changes the game, the page reloads **with your state restored** (position, score, wave). You see the change in the middle of a run instead of starting over.

### Self-test

`npm run check` launches a headless Chromium through Playwright (WebGL2 on SwiftShader, no GPU needed). It drives and shoots, clears a house, plays through the platformer sections, switches all styles and quality tiers, tests touch on a phone viewport, runs without WebGPU and saves screenshots. Around 400 checks in total. When everything passes it prints **ALLES GRÜN** (all green).

<br clear="right">

---

## How a game is defined

Legacy example (Derby is retired from the library but retained for older projects). Shortened excerpt from [`games/schrott-derby/game.js`](games/schrott-derby/game.js):

```js
import { defineGame } from '../../src/kit/runtime.js'

export default defineGame({
  title: 'Schrott-Derby',
  style: 'toon', quality: 'high',
  camera: ['chase', 'topdown', 'ego'],
  player: { prefab: 'vehicle/muscle-car', handling: 'arcade',
            car: { engine: 2600, grip: 2.4, maxSteer: 0.55, brake: 40 },
            weapons: ['weapon/roof-mg', 'weapon/rocket-pod'] },
  world: { generator: 'arena', size: 120, seed: 7,
           props: [['prop/ramp', 5], ['prop/barrel-explosive', 22], ['prop/crate', 14]] },
  enemies: [
    { prefab: 'vehicle/pickup', ai: 'rammer', count: '2+wave' },
    { prefab: 'vehicle/buggy',  ai: 'gunner', count: '0+wave' },
  ],
  boss: { prefab: 'vehicle/boss-truck', every: 4 },
  rules: { mode: 'waves', ramDamage: 1 },
  hud: ['health', 'ammo', 'score', 'wave'],

  // sliders in the hub's "Werte" tab
  tune: [
    { group: 'Auto', key: 'player.car.engine', label: 'Motor', min: 1000, max: 6000, step: 50, show: 0.1, unit: 'PS' },
    { group: 'Waffen', key: 'weaponStats.weapon/roof-mg.cooldown', label: 'MG Feuerrate', invert: true, min: 2, max: 25, step: 0.5, unit: 'Schuss/s' },
    // …
  ],

  // the rules that make *this* game fun
  on: {
    kill(g, e) { if (g.rnd() < 0.3) g.spawn(g.rnd() < 0.5 ? 'pickup/health' : 'pickup/ammo', e.pos) },
    waveCleared(g, w) { g.score += 250 * w; g.toast(`Welle ${w} überlebt! +${250 * w}`) },
    ram(g, e, speed) { if (speed > 18) { g.toast('VOLLTREFFER!', 700); g.fx.hitstop(0.06) } },
  },
})
```

**Spec** = which ready-made parts to use. **Hooks** (`on:`) = the few rules that make this game special. The heavy systems (vehicle physics, weapons, enemy AI, waves, cameras, juice, audio) stay in the kit.

---

## From toy to big game

Spielwerk is a **prototype today**. Seven games across four active kits prove the loop: describe, watch, play, tune. The design is meant to grow, though:

- **No line limit per game.** `game.js` stays the overview, and bigger games split into `rules.js`, `levels.js`, `bosses.js`, `story.js` and so on in the same folder.
- **Patterns move into the kit.** Anything two games need becomes a tested kit system, so every later game gets it for free.
- **Graphics scale up without a rewrite.** WebGPU renderer, style switch, and real 3D models through the model search.
- **License-clean assets.** Only CC0, CC-BY and MIT, each one credited.

### Roadmap

| | Item |
|---|---|
| ✅ Done | Hub with live chat, activity bar, undo, save to GitHub, error cards with a fix button |
| ✅ Done | Ubuntu double-click launcher with self-update |
| ✅ Done | Example games, three art styles, live tune sliders, phone touch controls |
| ✅ Done | AI 3D model search (Sketchfab + Poly Haven, CC0/CC-BY) with "build it in" |
| ✅ Done | Model and reasoning level choice, Ultracode multi-agent mode, headless self-test |
| ✅ Done | Racetracks, drift areas, 53 PBR materials and HDRI skies |
| ✅ Done | Cinematic post-processing, 4 quality tiers, GPU auto-detection, photo mode |
| ✅ Done | Chat modes with usage traffic light, kit cheat sheet and recipes for fewer tokens |
| ✅ Done | First-person shooter kit with enterable, furnished houses and city districts |
| ✅ Done | 3D platformer kit with stars, checkpoints, best time and ghost |
| 🗺️ Planned | Self-playtesting bots: simulate a run and check that winning and losing are reachable |
| 🗺️ Planned | Bigger asset pipeline: curated packs, Blender generators |
| 🗺️ Planned | Bridge to Godot for games that outgrow the browser |

---

## Quick start

### Requirements

- **Node.js 20+** and **git**
- **[Claude Code](https://claude.com/claude-code)** CLI, logged in with **your own Claude subscription**. Spielwerk calls `claude -p` locally and needs no separate API key.
- A browser with WebGPU or WebGL2 (any current Chrome, Edge or Firefox)

### Ubuntu: one-time setup, then double-click

```bash
sudo apt install -y git gh && sudo snap install node --classic --channel=22
gh auth login && gh auth setup-git   # GitHub access, needed for "Speichern"
gh repo clone jkrr188/Game-Creation-Hub ~/Spielwerk && cd ~/Spielwerk
git switch claude/spielwerk-design
bash tools/install-ubuntu.sh   # installs Claude Code if needed, signs you in, adds the desktop icon
```

After that, **double-click "Spielwerk"** in the app menu or on the desktop. It opens the **Spielwerk desktop app** (Electron, `app/`) showing `http://localhost:5178` with WebGPU, Vulkan and the NVIDIA GPU (PRIME offload), falling back to a Chrome app window or your default browser. The full guide (in German) is in [LOKAL-STARTEN.md](LOKAL-STARTEN.md).

### Manual (any OS with Node)

```bash
npm install
npm start       # builds, watches and serves the hub with chat on http://localhost:5178
```

For the self-test, build once and make sure Playwright with Chromium is available (it is not listed in `package.json`):

```bash
npm run build   # → dist/hub/ (hub + games)
npm run check   # headless self-test, prints "ALLES GRÜN" when everything passes
```

Use another port with `SPIELWERK_PORT=5180`. The server log is in `.spielwerk/server.log`.

---

## Architecture

```
games/<slug>/game.js     one game = spec + hooks + tune sliders (+ assets/)
src/kit/                 engine kit: physics, runtime (cars, weapons, AI, waves), moto,
                         foot (shooter), huepf (platformer), bau (houses, furniture,
                         districts), materials, post (graphics), styles, fx, audio, input
assets/library/          53 CC0 PBR materials + HDRI skies
docs/kit-api.md          cheat sheet Claude reads first; recipes in docs/rezepte/
src/hub/                 hub UI: sidebar (Werte / Ansicht / Assets / System), chat, tuning
tools/hub-server.mjs     local server: build + watch, runs Claude Code, undo, save, model search
tools/asset-search.mjs   Sketchfab + Poly Haven search and download (CC0 / CC-BY only)
tools/build.mjs          esbuild bundle → dist/hub/
tests/                   headless end-to-end self-test (Playwright)
```

```mermaid
flowchart LR
    U["You"] -->|chat| H["Hub in the browser"]
    H -->|"localhost + token"| S["hub-server.mjs"]
    S -->|"claude -p"| C["Claude Code"]
    C -->|edits| G["games/ and src/"]
    S -->|"watch + esbuild"| B["dist/hub"]
    B -->|"auto reload, state kept"| H
    S -->|Speichern| GH[("GitHub branch")]
    S -->|"model search"| A["Sketchfab / Poly Haven"]
```

### Safety model of the local chat

- The server listens on **127.0.0.1 only** and accepts API calls only from its own page, with a random per-start **token** and an origin check.
- Claude may **edit only** `games/`, `src/`, `docs/` and `CREDITS.md`. It cannot change `tools/`, `tests/`, `package.json` or `.git`. It gets **no shell** beyond read-only `git status / diff / log`, and no web access. Anything not allowed is refused.
- Claude never pushes. Pushing happens only when **you** click *Speichern*, and never to `main`: on `main` it first creates a `wip/…` branch.
- The server shuts itself down after 45 minutes without an open Spielwerk tab.

---

## Credits and licensing of assets

- Libraries: [three.js](https://threejs.org) (MIT), [Rapier](https://rapier.rs) (Apache-2.0), nipplejs (MIT), esbuild (MIT).
- All models in the example games are **procedural** (code in `src/kit/`). Materials and skies in `assets/library/` are CC0 from [Poly Haven](https://polyhaven.com).
- Downloaded models must be **CC0 or CC-BY** (MIT for code). Each one gets a line in [CREDITS.md](CREDITS.md) with author, license and source.

## License

[MIT](LICENSE). Use it, fork it, build your own games with it. Third-party assets keep their own licenses (see [CREDITS.md](CREDITS.md)).

## Contributing

Ideas, bug reports and pull requests are welcome. Good first contributions:

- a new **tune slider** or hook for one of the example games
- a new **kit system** that more than one game can use (with a test in `tests/`)
- translating the hub UI to **English**

Please run `npm run check` before opening a PR. Work lives on `claude/*` and `wip/*` branches, and `main` only gets reviewed changes.

---

<div align="center">

**If you like the idea of making 3D games just by describing them, please ⭐ star the repo.** It helps other people find Spielwerk.

<sub>AI game generator · game creation with Claude Code · three.js + WebGPU browser 3D games · made by <a href="https://github.com/jkrr188">jkrr188</a></sub>

</div>
