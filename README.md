<div align="center">

# Spielwerk

### Describe a game. Claude builds it. You play it live.

**An AI game creation hub for 3D browser games:** you chat, [Claude Code](https://claude.com/claude-code) edits the game, and the preview right next to the chat reloads on its own, with your game state kept.

[![three.js](https://img.shields.io/badge/three.js-0.187-000000?logo=threedotjs&logoColor=white)](https://threejs.org)
[![WebGPU](https://img.shields.io/badge/WebGPU-WebGL2_fallback-005A9C)](https://www.w3.org/TR/webgpu/)
[![Rapier](https://img.shields.io/badge/physics-Rapier_0.21-orange)](https://rapier.rs)
[![Claude Code](https://img.shields.io/badge/built_with-Claude_Code-D97757?logo=anthropic&logoColor=white)](https://claude.com/claude-code)
[![Node](https://img.shields.io/badge/node-%E2%89%A520-339933?logo=nodedotjs&logoColor=white)](https://nodejs.org)
![Status](https://img.shields.io/badge/status-prototype-yellow)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

<img src="docs/images/hero.jpg" alt="Spielwerk hub: tuning sliders on the left, the motocross game Dreckflug MX in realistic style from the helmet cam on the right" width="100%">

<sub><i>Dreckflug MX, the motocross example, seen from the helmet cam. The sidebar on the left has live sliders for engine, chassis and air control.</i></sub>

</div>

---

## What is Spielwerk?

Spielwerk (German for "game works") is a **no-code AI game maker** for people who would rather play games than set up build tools. You write something like *"a car game with weapons where you survive waves in an arena"* or *"make the bike heavier and the jumps longer"*. Claude Code edits the game files, the hub rebuilds them, and the game updates in your browser a moment later.

Under the hood it is a small **three.js game engine kit** (WebGPU with automatic WebGL2 fallback, Rapier physics, touch controls) that a game *uses* rather than *rewrites*. A whole game lives in a single `game.js`: it names ready-made parts and adds a few rules. Claude writes very little code per change, so changes are fast and cheap. You can call it **vibe coding for 3D browser games**, with the guard rails built in.

> **Heads-up:** the hub UI and the example games are currently in **German** (for example *Werte* = values, *Ansicht* = view, *Werkstatt* = workshop, *Welle* = wave). The code and this README are easy to follow anyway.

---

## Why it is easy

| You do | Spielwerk does |
|---|---|
| **Double-click** the Spielwerk icon (Ubuntu) | Pulls the latest version from GitHub (backs up your own changes first), starts a local server, opens the browser |
| **Type** what you want in the chat | Runs Claude Code with your own Claude subscription, no API key needed |
| **Watch** | A live activity bar shows what Claude is doing: thinking, editing, how many steps, elapsed time |
| **Play** | The preview rebuilds and reloads by itself, and you land where you were |
| Don't like it? Click **undo** | Every Claude run snapshots the game files first, so one click restores them |
| Happy? Click **Speichern** (save) | Commits and pushes your branch to GitHub. If you are on `main`, it first switches to a new `wip/…` branch, so `main` is never touched |
| Something broke? | Build and runtime errors show up as a card with a *"let Claude fix it"* button |

There is no bundler config, no dev server to babysit and no export step. If the build fails, the preview keeps showing the last good version.

---

## Example games

Both games ship in this repo. Dreckflug MX was built entirely through the hub chat.

### Schrott-Derby: car combat in an arena

<img src="docs/images/derby-chase.jpg" alt="Schrott-Derby: an enemy pickup explodes against the arena wall in front of the player's blue car" width="100%">

Survive wave after wave: ram, shoot and blow up barrels. You get a roof MG and a rocket pod; the enemies are pickups that ram you and buggies that shoot, with a boss truck every fourth wave. Wrecks sometimes drop health or ammo, and a flipped car rights itself. Cameras: chase, top-down and first-person.

<img src="docs/images/topdown.jpg" alt="Schrott-Derby from the top-down camera, firing at an enemy pickup" width="100%">

### Dreckflug MX: motocross from the helmet

A motocross track with tables, doubles, whoops, rollers and banked corners. Hit the take-off, control pitch in the air (hold for a backflip), whip, do a *Superman* or *Nac-Nac*, and land on the downslope to keep your flow. The track is described as a short list of straights and corners in `game.js`, and the lap closes by itself. *(See the hero image above.)*

---

## Features

### One line changes the whole look

<img src="docs/images/styles.jpg" alt="The same Schrott-Derby frame in Toon, Low-Poly and Realistic style" width="100%">

`style: 'toon' | 'lowpoly' | 'realistic'` switches materials, light, shadows and colours. The game logic stays untouched. The image shows the same frame in all three styles.

### Live tuning sliders

<img align="right" src="docs/images/tune.jpg" alt="Schrott-Derby tuning sidebar with engine, grip, steering, brake and weapon sliders" width="240">

Every game declares 6–12 **tune** sliders in 2–4 groups. The hub shows them in the *Werte* tab, and they apply **while you play**: engine power, grip, steering, gravity, MG fire rate, rocket splash radius, and so on.

- Your slider values are saved in the browser per game.
- **"An Claude geben"** (*hand to Claude*) sends your numbers to Claude, which writes them into `game.js` as the new defaults.
- Choices and toggles work too, for example the handling preset *Arcade / Drift / Heavy*.

Claude is told to give every **new** game its own set of sliders, so tuning is there from the first minute.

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

The chat lets you pick the **model** (Sonnet, Opus, Haiku or default) and the **reasoning level** (low to max). Turn on **Ultracode** for big tasks: Claude can then run multi-agent workflows (draft several approaches, build in parallel, review). The live bar shows how many agents are working.

### Plays on your phone

<img align="right" src="docs/images/phone.jpg" alt="Schrott-Derby on an iPhone with touch buttons" width="220">

Touch controls are built in: a floating stick that appears wherever you put your thumb, plus action buttons (MG, rocket, flip). The sidebar folds into a **Werkstatt** (*workshop*) button. On desktop you get keyboard and mouse, pointer lock and fullscreen.

### Hot reload that keeps your run

When Claude changes the game, the page reloads **with your state restored** (position, score, wave). You see the change in the middle of a run instead of starting over.

### Self-test

`npm run check` launches a headless Chromium through Playwright (WebGL2 on SwiftShader, no GPU needed). It drives and shoots, switches all three styles, tests touch on a phone viewport, runs without WebGPU, rides the motocross track and saves screenshots. When everything passes it prints **ALLES GRÜN** (all green).

<br clear="right">

---

## How a game is defined

Shortened excerpt from [`games/schrott-derby/game.js`](games/schrott-derby/game.js):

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

Spielwerk is a **prototype today**. Two small games prove the loop: describe, watch, play, tune. The design is meant to grow, though:

- **No line limit per game.** `game.js` stays the overview, and bigger games split into `rules.js`, `levels.js`, `bosses.js`, `story.js` and so on in the same folder.
- **Patterns move into the kit.** Anything two games need becomes a tested kit system, so every later game gets it for free.
- **Graphics scale up without a rewrite.** WebGPU renderer, style switch, and real 3D models through the model search.
- **License-clean assets.** Only CC0, CC-BY and MIT, each one credited.

### Roadmap

| | Item |
|---|---|
| ✅ Done | Hub with live chat, activity bar, undo, save to GitHub, error cards with a fix button |
| ✅ Done | Ubuntu double-click launcher with self-update |
| ✅ Done | Two example games, three art styles, live tune sliders, phone touch controls |
| ✅ Done | AI 3D model search (Sketchfab + Poly Haven, CC0/CC-BY) with "build it in" |
| ✅ Done | Model and reasoning level choice, Ultracode multi-agent mode, headless self-test |
| 🚧 In progress | Racetracks and drift areas with proper collision, ground textures and HDRI skies |
| 🗺️ Planned | Self-playtesting bots: simulate a run and check that winning and losing are reachable |
| 🗺️ Planned | Genre templates (racing, shooter, platformer …) to start new games faster |
| 🗺️ Planned | Bigger asset pipeline: curated packs, Blender generators, a searchable catalog |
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

After that, **double-click "Spielwerk"** in the app menu or on the desktop. The browser opens `http://localhost:5178`. The full guide (in German) is in [LOKAL-STARTEN.md](LOKAL-STARTEN.md).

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
src/kit/                 engine kit: physics, runtime (weapons, AI, waves, cameras),
                         moto, styles, models, fx, audio, input, hot reload, asset loader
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
- All models in the example games are **procedural** (code in `src/kit/models.js`).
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
