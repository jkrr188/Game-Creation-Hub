#!/usr/bin/env bash
# Spielwerk starten: Repo aktualisieren, lokalen Dienst starten, Browser öffnen.
# Wird vom Desktop-Symbol aufgerufen (einrichten: tools/install-ubuntu.sh).
DIR="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
cd "$DIR" || exit 1
PORT="${SPIELWERK_PORT:-5178}"
URL="http://localhost:$PORT/"
mkdir -p .spielwerk
LOG=".spielwerk/server.log"

# Vom Desktop aus fehlen oft Pfade aus .bashrc (nvm, ~/.local/bin, snap).
export PATH="$HOME/.local/bin:$HOME/.npm-global/bin:$HOME/bin:/snap/bin:$PATH"
[ -s "$HOME/.nvm/nvm.sh" ] && . "$HOME/.nvm/nvm.sh" >/dev/null 2>&1

say() { echo "$1"; command -v notify-send >/dev/null && notify-send -i "$DIR/tools/spielwerk.svg" "Spielwerk" "$1" || true; }
fail() { say "$1"; command -v zenity >/dev/null && zenity --error --title=Spielwerk --text="$1" 2>/dev/null; exit 1; }
alive() { node -e "fetch('http://127.0.0.1:$PORT/api/ping').then(r=>r.json()).then(j=>process.exit(j.app==='spielwerk'?0:1)).catch(()=>process.exit(1))" 2>/dev/null; }
# Browser: eigenes App-Fenster in Chrome/Chromium mit WebGPU + Vulkan, auf NVIDIA-Laptops über die NVIDIA-Karte.
# Eigenes Profil (.spielwerk/browser) → Flags greifen, normales Surfen bleibt unberührt. Sonst xdg-open.
# Test ohne Starten: SPIELWERK_DRYRUN=1 ./start-spielwerk.sh   (zeigt nur den Befehl)
find_chrome() {
  local b
  for b in google-chrome-stable google-chrome chromium chromium-browser microsoft-edge-stable; do
    command -v "$b" >/dev/null 2>&1 && { echo "$b"; return 0; }
  done
  return 1
}
is_snap() {
  local p real
  p="$(command -v "$1" 2>/dev/null)" || return 1
  real="$(readlink -f "$p" 2>/dev/null)"
  case "$p" in /snap/*) return 0 ;; esac
  case "$real" in /snap/* | /usr/bin/snap) return 0 ;; esac
  # Wrapper-Skript (#!…), das Snap startet
  if [ -f "$real" ] && [ "$(head -c 2 "$real" 2>/dev/null)" = '#!' ] && grep -qs '/snap' "$real"; then return 0; fi
  return 1
}
has_nvidia() { command -v nvidia-smi >/dev/null 2>&1 && nvidia-smi -L >/dev/null 2>&1; }
open_browser() {
  local chrome profile flags run
  chrome="$(find_chrome || true)"
  if [ -z "$chrome" ] || [ "${SPIELWERK_BROWSER:-}" = "xdg" ]; then
    if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then echo "xdg-open $URL"; else xdg-open "$URL" >/dev/null 2>&1 & fi
    return 0
  fi
  # Snap-Chromium darf nur in seinen eigenen Ordner schreiben
  # (/snap/bin/chromium ist ein Link auf /usr/bin/snap, /usr/bin/chromium-browser bei Ubuntu ein Snap-Wrapper-Skript)
  profile="$DIR/.spielwerk/browser"
  if is_snap "$chrome"; then profile="$HOME/snap/chromium/common/spielwerk-browser"; fi
  flags="--enable-unsafe-webgpu --enable-features=Vulkan --ignore-gpu-blocklist ${SPIELWERK_BROWSER_FLAGS:-}"
  run=""
  if has_nvidia; then run="__NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only"; fi
  if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then
    echo "${run:+$run }$chrome --app=$URL --user-data-dir=$profile --no-first-run --no-default-browser-check $flags"
    return 0
  fi
  # Fenster läuft schon (gleiches Profil)? Nur nach vorne holen.
  if pgrep -f -- "--user-data-dir=$profile" >/dev/null 2>&1 && command -v wmctrl >/dev/null 2>&1 && wmctrl -a Spielwerk 2>/dev/null; then return 0; fi
  mkdir -p "$profile"
  # shellcheck disable=SC2086
  if [ -n "$run" ]; then
    env __NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only \
      "$chrome" --app="$URL" --user-data-dir="$profile" --no-first-run --no-default-browser-check $flags >/dev/null 2>&1 &
  else
    "$chrome" --app="$URL" --user-data-dir="$profile" --no-first-run --no-default-browser-check $flags >/dev/null 2>&1 &
  fi
}
if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then open_browser; exit 0; fi

command -v node >/dev/null || fail "Node.js fehlt. Bitte einmal tools/install-ubuntu.sh im Terminal ausführen."
[ "$(node -p 'process.versions.node.split(".")[0]')" -ge 20 ] || fail "Node.js $(node -v) ist zu alt (mindestens 20). Siehe LOKAL-STARTEN.md."

# Nur ein Start gleichzeitig (doppelter Doppelklick).
exec 9>.spielwerk/launch.lock
if ! flock -n 9; then for i in $(seq 1 120); do alive && { open_browser; exit 0; }; sleep 0.5; done; exit 0; fi

# Neuesten Stand holen. Eigene Änderungen aus dem Hub werden vorher lokal gesichert (Commit), nichts geht verloren.
# Halb fertiges Zusammenführen nie festschreiben.
if [ -f .git/MERGE_HEAD ] || [ -n "$(git diff --name-only --diff-filter=U 2>/dev/null)" ]; then git merge --abort >/dev/null 2>&1; fi
if git grep -qE '^(<<<<<<<|>>>>>>>) ' -- games src tools 2>/dev/null; then
  fail "Konflikt-Reste in den Dateien (<<<<<<<). Bitte Claude Code fragen – Spielwerk startet so nicht."
fi
OLD="$(git rev-parse HEAD 2>/dev/null)"
if [ -n "$(git status --porcelain 2>/dev/null)" ]; then
  git add -A >>"$LOG" 2>&1 && git commit -q -m "Stand aus dem Hub (automatisch vor Update)" >>"$LOG" 2>&1
fi
if ! git pull --no-rebase --no-edit --quiet >>"$LOG" 2>&1; then
  git merge --abort >/dev/null 2>&1
  say "Neuester Stand konnte nicht geholt werden (offline oder Konflikt). Spielwerk startet mit dem lokalen Stand."
fi
NEW="$(git rev-parse HEAD 2>/dev/null)"

# Läuft schon? Bei neuem Stand neu starten, sonst nur Browser öffnen.
if alive; then
  if [ "$OLD" = "$NEW" ]; then open_browser; exit 0; fi
  say "Neue Version – starte Spielwerk neu …"
  pkill -f "node tools/hub-server.mjs" 2>/dev/null
  for i in $(seq 1 20); do alive || break; sleep 0.25; done
fi

# Pakete nur installieren, wenn nötig.
if [ ! -d node_modules ] || [ package-lock.json -nt node_modules/.package-lock.json ]; then
  say "Installiere Pakete … (einmalig)"
  if ! npm install --no-audit --no-fund >>"$LOG" 2>&1; then
    [ -d node_modules ] && say "Pakete konnten nicht aktualisiert werden – starte mit den vorhandenen." || fail "npm install ging nicht. Details: $DIR/$LOG"
  fi
fi

command -v claude >/dev/null || say "Hinweis: Claude Code fehlt – Vorschau geht, Chat nicht. Siehe LOKAL-STARTEN.md"

echo "--- Start $(date) ---" >>"$LOG"
nohup node tools/hub-server.mjs >>"$LOG" 2>&1 9>&- &
PID=$!
for i in $(seq 1 120); do
  alive && break
  kill -0 "$PID" 2>/dev/null || fail "Spielwerk startet nicht: $(tail -n 3 "$LOG")"
  sleep 0.5
done
alive || fail "Spielwerk startet nicht. Details: $DIR/$LOG"
open_browser
