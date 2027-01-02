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
# Fenster öffnen, in dieser Reihenfolge:
#  1. Spielwerk-App (Electron aus node_modules, app/start.cjs): eigenes Fenster mit WebGPU/Vulkan, NVIDIA per PRIME.
#  2. Chrome/Chromium als App-Fenster mit denselben Schaltern, eigenes Profil (.spielwerk/browser).
#  3. xdg-open (Standard-Browser; Firefox kann unter Linux kein WebGPU).
# SPIELWERK_BROWSER=chrome oder =xdg erzwingt 2 bzw. 3. Test ohne Starten: SPIELWERK_DRYRUN=1 ./start-spielwerk.sh
# (SPIELWERK_OPEN_ONLY=1: nur das Fenster öffnen, ohne Update/Dienst – für tests/app.mjs)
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
# App vollständig geladen? (dist/version passt + path.txt da, wie electron/install.js – nicht nur „Programm existiert“)
has_app() { [ -f "$DIR/app/main.cjs" ] && command -v node >/dev/null 2>&1 && node "$DIR/app/start.cjs" --installed 2>/dev/null; }
open_browser() {
  local chrome profile flags run
  case "${SPIELWERK_BROWSER:-}" in chrome | xdg) ;; *)
    if has_app; then
      if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then SPIELWERK_PORT="$PORT" node "$DIR/app/start.cjs" --dry-run; return 0; fi
      # start.cjs wartet, bis das Fenster da ist (bis 25 s); stirbt die App vorher → Exit 1 → Chrome
      SPIELWERK_PORT="$PORT" node "$DIR/app/start.cjs" >>"$DIR/$LOG" 2>&1 9>&- && return 0
      echo "Spielwerk-App startet nicht – nehme Chrome (Details: .spielwerk/app.log)." >>"$DIR/$LOG"
    fi ;;
  esac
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
# Spielwerk-App (Electron, ~110 MB) nachladen: im Hintergrund, NACHDEM das Fenster (Chrome) offen ist.
# Bei Fehler höchstens 1× pro Tag neu versuchen. Das Lade-Programm braucht Node ≥ 22.12.
fetch_app() {
  has_app && return 0
  [ -z "$(find "$DIR/.spielwerk/app-download.try" -mmin -1440 2>/dev/null)" ] || return 0
  if ! node "$DIR/app/start.cjs" --can-download 2>/dev/null; then
    if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then echo "App-Download: Node $(node -v) zu alt"; return 0; fi
    touch "$DIR/.spielwerk/app-download.try"
    say "Für die Spielwerk-App bitte Node.js 22 installieren (siehe LOKAL-STARTEN.md) – bis dahin öffnet Spielwerk Chrome."
    return 0
  fi
  [ -f "$DIR/node_modules/electron/install.js" ] || return 0
  if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then echo "App-Download: node_modules/electron/install.js (im Hintergrund)"; return 0; fi
  touch "$DIR/.spielwerk/app-download.try"
  (
    say "Lade die Spielwerk-App im Hintergrund (einmalig, ~110 MB). Bis dahin läuft Spielwerk im Browser."
    if (cd "$DIR/node_modules/electron" && timeout 600 node install.js) >>"$DIR/$LOG" 2>&1 && has_app; then
      say "Spielwerk-App ist bereit – ab dem nächsten Start öffnet Spielwerk sie."
    else
      say "Spielwerk-App konnte nicht geladen werden – Spielwerk öffnet weiter Chrome. Neuer Versuch morgen."
    fi
  ) </dev/null >/dev/null 2>&1 9>&- &
}
if [ "${SPIELWERK_DRYRUN:-}" = 1 ]; then open_browser; fetch_app; exit 0; fi
if [ "${SPIELWERK_OPEN_ONLY:-}" = 1 ]; then open_browser; exit 0; fi

command -v node >/dev/null || fail "Node.js fehlt. Bitte einmal tools/install-ubuntu.sh im Terminal ausführen."
[ "$(node -p 'process.versions.node.split(".")[0]')" -ge 20 ] || fail "Node.js $(node -v) ist zu alt (mindestens 20). Siehe LOKAL-STARTEN.md."

# Nur ein Start gleichzeitig (doppelter Doppelklick).
exec 9>.spielwerk/launch.lock
if ! flock -n 9; then for i in $(seq 1 120); do alive && { open_browser; exit 0; }; sleep 0.5; done; exit 0; fi

# Läuft gerade ein Auftrag oder ein Bau? Dann nur das Fenster öffnen: Ein Neustart (oder neue Dateien mittendrin) würde ihn abbrechen.
arbeitet() { node -e "fetch('http://127.0.0.1:$PORT/api/ping').then(r=>r.json()).then(j=>process.exit(j.arbeitet?0:1)).catch(()=>process.exit(1))" 2>/dev/null; }
if arbeitet; then say "Claude arbeitet gerade, das Update kommt beim nächsten Start."; open_browser; exit 0; fi

# Neuesten Stand holen. Eigene Änderungen aus dem Hub werden vorher lokal gesichert (Commit), nichts geht verloren.
# Halb fertiges Zusammenführen nie festschreiben.
if [ -f .git/MERGE_HEAD ] || [ -n "$(git diff --name-only --diff-filter=U 2>/dev/null)" ]; then git merge --abort >/dev/null 2>&1; fi
if git grep -qE '^(<<<<<<<|>>>>>>>) ' -- games src tools 2>/dev/null; then
  fail "Konflikt-Reste in den Dateien (<<<<<<<). Bitte Claude Code fragen – Spielwerk startet so nicht."
fi
OLD="$(git rev-parse HEAD 2>/dev/null)"
if ! GRUND="$(bash tools/stand-holen.sh "$DIR/$LOG")"; then
  GRUND="$(printf '%s\n' "$GRUND" | tail -n 1)"
  say "Neuester Stand konnte nicht geholt werden. ${GRUND:-Details: $DIR/$LOG} Der Hub startet mit dem Stand, den du schon hast."
fi
NEW="$(git rev-parse HEAD 2>/dev/null)"

# Läuft schon? Bei neuem Stand neu starten, sonst nur Browser öffnen.
if alive; then
  # server.stand = Stand, mit dem der Dienst läuft (der Ordner kann inzwischen von Hand aktualisiert sein)
  if [ "$OLD" = "$NEW" ] && [ "$(cat .spielwerk/server.stand 2>/dev/null)" = "$NEW" ]; then open_browser; fetch_app; exit 0; fi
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

# Desktop-Symbol aktuell halten (Fenster-Klasse der App fürs Dock). Nur vorhandene Spielwerk-Einträge dieses Ordners.
refresh_desktop() {
  local want f
  want="$(bash "$DIR/tools/desktop-entry.sh" "$DIR" 2>/dev/null)" || return 0
  for f in "$HOME/.local/share/applications/spielwerk.desktop" "$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")/spielwerk.desktop"; do
    [ -f "$f" ] && grep -qF "$DIR/start-spielwerk.sh" "$f" || continue
    [ "$(cat "$f")" = "$want" ] && continue
    printf '%s\n' "$want" >"$f" && chmod +x "$f"
    case "$f" in "$HOME/.local/share/applications/"*) ;; *) gio set "$f" metadata::trusted true 2>/dev/null || true ;; esac
  done
}
refresh_desktop

command -v claude >/dev/null || say "Hinweis: Claude Code fehlt – Vorschau geht, Chat nicht. Siehe LOKAL-STARTEN.md"

echo "--- Start $(date) ---" >>"$LOG"
nohup node tools/hub-server.mjs >>"$LOG" 2>&1 9>&- &
PID=$!
echo "$NEW" >.spielwerk/server.stand
for i in $(seq 1 120); do
  alive && break
  kill -0 "$PID" 2>/dev/null || fail "Spielwerk startet nicht: $(tail -n 3 "$LOG")"
  sleep 0.5
done
alive || fail "Spielwerk startet nicht. Details: $DIR/$LOG"
open_browser
fetch_app
