#!/usr/bin/env bash
# Meridian auf Jonis Laptop bauen, prüfen und Bilder machen. Rührt nur den eigenen Worktree an, nie Jonis Ordner.
# Aufruf aus Jonis Repo-Ordner (~/Dokumente/Game-Creation-Hub):
#   git fetch -q origin <Zweig> && git show FETCH_HEAD:unity/werkzeuge/meridian/laptop.sh > /tmp/meridian-laptop.sh && bash /tmp/meridian-laptop.sh <Zweig> [Teile]
# Teile = Auswahl für -meridianNur (titel,spiel,…). Der erste Lauf dauert länger (Import), danach etwa 1 bis 3 Minuten.
set -uo pipefail
ZWEIG=${1:?Zweig fehlt}; NUR=${2:-}; REPO=$(git rev-parse --show-toplevel); W=$REPO/.claude/worktrees/meridian; U=unity/GameCreationHub; AUS=/tmp/meridian-probe
export __NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only
frei() { df --output=avail -BG "$REPO" | tail -1 | tr -dc 0-9; }
git -C "$REPO" fetch -q origin "+refs/heads/$ZWEIG:refs/remotes/origin/$ZWEIG" || { echo "FEHLER: Zweig nicht geholt"; exit 1; }
[ -e "$W/.git" ] || git -C "$REPO" worktree add -q --detach "$W" "origin/$ZWEIG" || exit 1
# Eigener Worktree: Was Unity dort an .meta-Dateien umgeschrieben hat, darf weg
git -C "$W" reset -q --hard "origin/$ZWEIG" || exit 1; echo "Stand $(git -C "$W" log --oneline -1)"
# Importe eines anderen Worktrees übernehmen spart den ersten Import von etwa 5 Minuten
if [ ! -d "$W/$U/Library" ]; then
  Q=$(ls -dt "$REPO"/.claude/worktrees/*/$U/Library 2>/dev/null | head -1); [ -n "$Q" ] && G=$(du -sBG "$Q" | cut -f1 | tr -dc 0-9) && [ $(( $(frei) - G )) -gt 18 ] && { echo "Übernehme Importe aus $Q ($G GB)"; cp -a --reflink=auto "$Q" "$W/$U/Library"; rm -rf "$W/$U/Library/Hub"; }
fi
[ "$(frei)" -gt 15 ] || { echo "FEHLER: weniger als 15 GB frei"; exit 1; }
cd "$W" || exit 1; mkdir -p "$AUS"; rm -rf "${AUS:?}"/*
echo "== Bauen"; T=$SECONDS; flock /tmp/gch-unity.lock node tools/unity/hub.mjs fotos meridian 2>&1 | tee "$AUS/bau.txt"; echo "Bauen und Hub-Prüfung: $((SECONDS - T)) s" | tee -a "$AUS/bau.txt"
P=$W/$U/Builds/meridian/meridian.x86_64
if [ -x "$P" ]; then
  probe() { mkdir -p "$1"; timeout 900 "$P" -force-vulkan -screen-width 1920 -screen-height 1080 -screen-fullscreen "$3" -logFile "$1/spiel.log" -meridianProbe "$1" -meridianNur "$2"; echo "Probe $2: Ende $?" >> "$AUS/bau.txt"; }
  echo "== Bilderprobe"; T=$SECONDS
  exec 9>/tmp/gch-unity.lock; flock 9
  probe "$AUS" "${NUR:-titel,auftritt,spiel,nah,karte,angriff,kampf,welt,ende}" 1
  # Ganze Partien zugleich, jede mit eigener Speicherdatei. Zählt nicht für die Bildrate
  if [ -z "$NUR" ]; then for i in 1 2 3; do probe "$AUS/partie$i" "partie$i" 0 & L[$i]=$!; done; wait "${L[@]}"; for i in 1 2 3; do cat "$AUS/partie$i/bericht.txt" >> "$AUS/bericht.txt"; mv "$AUS/partie$i"/*.png "$AUS"/ 2>/dev/null; done; fi
  flock -u 9; echo "Probe: $((SECONDS - T)) s" | tee -a "$AUS/bau.txt"
  cat "$AUS/bericht.txt" 2>/dev/null
else echo "FEHLER: Es gibt kein Programm" | tee -a "$AUS/bau.txt"; fi
cp .spielwerk/unity/fotos/meridian/* "$AUS"/ 2>/dev/null
grep -hE "error CS|Exception|Shader error" $U/Library/Hub/*.log "$AUS"/spiel.log "$AUS"/partie*/spiel.log 2>/dev/null | sort | uniq -c | sort -rn | head -40 | tee "$AUS/fehler.txt"
# Spielprotokolle bleiben hier: Das Repo ist öffentlich, und darin stehen Pfade dieses Rechners
for f in "$AUS"/*.png; do [ -f "$f" ] && command -v convert >/dev/null && convert "$f" -quality 88 "${f%.png}.jpg" && rm "$f"; done
echo "Fertig: $AUS (hochladen nur *.jpg, bericht.txt, bau.txt)"
