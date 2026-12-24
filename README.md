<div align="center">

# Game Creation Hub

**Describe a game, Claude builds it in Unity, you play it.**

[![Unity](https://img.shields.io/badge/Unity-6.3_LTS_HDRP-black?logo=unity&logoColor=white)](https://unity.com)
[![Claude Code](https://img.shields.io/badge/built_with-Claude_Code-D97757?logo=anthropic&logoColor=white)](https://claude.com/claude-code)
[![Node](https://img.shields.io/badge/node-%E2%89%A520-339933?logo=nodedotjs&logoColor=white)](https://nodejs.org)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

<img src="docs/bilder/unity/17-motocross-whip.jpg" alt="Motocross rider throwing a whip over a jump" width="100%">

<sub><i>All images are captures from the running games.</i></sub>

</div>

A local app for making 3D games by chatting. You write what you want, [Claude Code](https://claude.com/claude-code) edits the Unity project, and the hub builds the game, takes pictures, measures the frame rate and lets you start it. The interface is in **German**.

## What it does

| You do | The hub does |
|---|---|
| **Pick a game** on the start page and press *Spielen* | Builds it if something changed and starts it in its own window |
| **Type** what should change | Runs Claude Code with your own Claude subscription, no API key needed. Bigger jobs are planned, built, checked with screenshots and improved |
| **Drag a slider** under *Bauen → Werte* | The running game picks the value up |
| Open **Fertig** | A checklist shows what is still missing. *Beheben* hands one point to Claude |
| Click **undo** | Restores the files from before the last job |
| Click **Speichern** | Commits and pushes your branch, never `main` |
| Choose **Neues Spiel** | Creates a playable Unity game from your title, idea and genre |

Chat modes range from *Schnell* (quick fixes) to *Meisterwerk* (multi-agent). A traffic light shows how much of your usage limit is left.

## Games

| | |
|---|---|
| **Motocross**: whips, scrubs, helmet camera <br> ![Motocross](docs/bilder/unity/12-motocross-ego-sprung.jpg) | **Häuserkampf**: tactical shooter, six missions <br> ![Häuserkampf](docs/bilder/unity/haeuserkampf-gefecht.jpg) |
| **Pass 17**: rally on gravel, asphalt and snow <br> ![Pass 17](docs/bilder/unity/rallye-schnee-kurve.jpg) | **Falllinie**: downhill mountain biking <br> ![Falllinie](docs/bilder/unity/mtb-anlieger.jpg) |
| **Nachtflut**: island survival at night <br> ![Nachtflut](docs/bilder/unity/nachtflut-horde.jpg) | **Sternensprung**: 3D platformer above the clouds <br> ![Sternensprung](docs/bilder/unity/stern-pip.jpg) |
| **Schrott-Derby**: arena car combat with a boss <br> ![Schrott-Derby](docs/bilder/unity/derby-ramme.jpg) | **Straßenrausch**: arcade street shooter with combos <br> ![Straßenrausch](docs/bilder/unity/strassenrausch-combo.jpg) |

There is also **Inselreiche**, a board game for two teams on one laptop.

## Quick start (Ubuntu)

You need git, Node.js 20+ (22.12+ for the desktop app), the [Claude Code](https://claude.com/claude-code) CLI signed in with your own account, and Unity 6000.3 with a free Personal licence.

```bash
sudo apt install -y git gh && sudo snap install node --classic --channel=22
gh auth login && gh auth setup-git
gh repo clone jkrr188/Game-Creation-Hub && cd Game-Creation-Hub
git switch claude/spielwerk-design
bash tools/install-ubuntu.sh   # Claude Code if needed, sign-in, desktop icon
```

Then double-click the icon. Full guide in German: [LOKAL-STARTEN.md](LOKAL-STARTEN.md). Without the icon: `npm install && npm start`, then open `http://localhost:5178`.

## Where things are

```
unity/GameCreationHub/   one Unity project: Assets/Spiele/<game>, shared code in Assets/Basis
unity/README.md          building, pictures and tests without opening Unity
docs/unity-api.md        what Claude reads before it builds
assets/library/          CC0 materials and skies
src/hub/                 the interface
tools/hub-server.mjs     local service: chat, checks, undo, save
tools/unity/             drives the Unity editor, game template, asset repertoire
app/                     desktop app (Electron)
tests/                   npm run check
```

## Safety of the local chat

- The service listens on 127.0.0.1 only and accepts calls only from its own page, with a random key per start.
- Claude may change files only in the Unity game folders. It cannot change `tools/`, `tests/` or `.git`, and its only shell command is the Unity helper.
- Claude never pushes. That happens when you click *Speichern*.

## Licence

Code: [MIT](LICENSE). Third-party assets are CC0, CC-BY or MIT and keep their own licence, all listed in [CREDITS.md](CREDITS.md).

The earlier version of this project made three.js browser games. That code was removed on 24 December 2026 and is still in the git history (commit `5f1dc3b`).
