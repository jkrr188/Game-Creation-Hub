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
open_browser() { xdg-open "$URL" >/dev/null 2>&1 & }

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
