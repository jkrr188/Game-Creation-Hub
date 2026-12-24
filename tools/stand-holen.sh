#!/usr/bin/env bash
# Neuesten Stand holen (aufgerufen von start-spielwerk.sh, im Repo-Ordner). Eigene Änderungen werden vorher als Commit gesichert, nichts geht verloren.
# Exit 0 = aktuell. Exit 1 = ging nicht, die letzte Ausgabezeile nennt den Grund. Einzelheiten gehen nach $1.
LOG="${1:-/dev/null}"
export LC_ALL=C LANGUAGE= # Git-Meldungen auf Englisch, damit die Erkennung unten passt
# Schreibt Unity beim Bauen selbst: Bei Konflikt gilt der geholte Stand, eigene Spiele und Skripte sind nie dabei.
UNITY='^unity/([^/]+/Assets/.*\.meta|[^/]+/ProjectSettings/.*|[^/]+/Packages/packages-lock\.json|[^/]+/Assets/HDRPDefaultResources/.*)$'

raus() { echo "$1"; echo "Stand holen: $1" >>"$LOG"; exit 1; }
konflikte() { git -c core.quotePath=false diff --name-only --diff-filter=U; }
if [ -z "$(git config user.email)" ]; then export GIT_AUTHOR_NAME=Hub GIT_AUTHOR_EMAIL=hub@localhost GIT_COMMITTER_NAME=Hub GIT_COMMITTER_EMAIL=hub@localhost; fi

if [ -n "$(git status --porcelain 2>/dev/null)" ]; then
  { git add -A && git commit -q -m "Stand aus dem Hub (automatisch vor Update)"; } >>"$LOG" 2>&1 || raus "Deine Änderungen ließen sich nicht sichern, deshalb wurde nichts geholt: $(tail -n 1 "$LOG")"
fi
ZIEL="$(git rev-parse --abbrev-ref --symbolic-full-name '@{upstream}' 2>/dev/null)" || raus "Der Zweig $(git branch --show-current) ist mit keinem Zweig auf GitHub verbunden."
if ! FEHLER="$(git fetch --quiet "${ZIEL%%/*}" 2>&1)"; then
  echo "$FEHLER" >>"$LOG"
  case "$FEHLER" in
    *"resolve host"* | *"unable to access"* | *"timed out"* | *"onnect"*) raus "GitHub ist nicht erreichbar (offline?)." ;;
    *) raus "GitHub hat abgelehnt: $(printf '%s\n' "$FEHLER" | grep -v '^$' | head -n 1)" ;;
  esac
fi
git merge-base --is-ancestor "$ZIEL" HEAD && exit 0
VORHER="$(git rev-parse HEAD)"
git merge --no-edit --quiet "$ZIEL" >>"$LOG" 2>&1 && exit 0

ALLE="$(konflikte)"
if [ -z "$ALLE" ]; then
  git merge --abort >/dev/null 2>&1
  raus "Das Zusammenführen ging nicht: $(grep -E '^(error|fatal):' "$LOG" | tail -n 1)"
fi
EIGENE="$(printf '%s\n' "$ALLE" | grep -vE "$UNITY")"
if [ -n "$EIGENE" ]; then
  git merge --abort >/dev/null 2>&1
  N="$(printf '%s\n' "$EIGENE" | wc -l)"
  raus "Du und das Update habt dieselbe Datei geändert: $(printf '%s\n' "$EIGENE" | head -n 2 | paste -sd ' ')$([ "$N" -gt 2 ] && echo " und $((N - 2)) weitere"). Deine Änderungen sind unberührt."
fi
git branch "sicherung/$(date +%Y%m%d-%H%M%S)" "$VORHER" >>"$LOG" 2>&1
printf '%s\n' "$ALLE" | while IFS= read -r f; do
  if git cat-file -e ":3:$f" 2>/dev/null; then git checkout --theirs -- "$f" && git add -- "$f"; else git rm -q -f -- "$f"; fi
done >>"$LOG" 2>&1
if [ -n "$(konflikte)" ] || ! git commit -q --no-edit >>"$LOG" 2>&1; then
  git merge --abort >/dev/null 2>&1
  raus "Unity-Dateien ließen sich nicht zusammenführen. Deine Änderungen sind unberührt."
fi
echo "Stand holen: $(printf '%s\n' "$ALLE" | wc -l) Unity-Datei(en) vom neuen Stand übernommen" >>"$LOG"
