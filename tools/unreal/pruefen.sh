#!/usr/bin/env bash
# Passt dieser Laptop zu Unreal Engine 5.9? Liest nur, ändert und installiert nichts.
#   bash tools/unreal/pruefen.sh
# Grenzen: Epic „Linux Development Requirements“ 5.9 (Treiber ab 570, glibc ab 2.35 empfohlen, 32 GB RAM).
# Der freie Platz (150 GB) ist unsere Schätzung für Engine, Fab-Modelle und Zwischenspeicher.
set -u -o pipefail
export LC_ALL=C
schlecht=0; warnung=0
ok()   { echo "  ✔ $1"; }
warn() { echo "  ! $1"; warnung=$((warnung + 1)); }
no()   { echo "  ✘ $1"; schlecht=$((schlecht + 1)); }
ab()   { [ "$(printf '%s\n%s\n' "$2" "$1" | sort -V | head -1)" = "$2" ]; } # ab IST SOLL → IST >= SOLL

echo "Unreal 5.9 – Prüfung"
os="$(. "${OS_RELEASE:-/etc/os-release}" 2>/dev/null && echo "${PRETTY_NAME:-unbekannt}")"
case "$os" in *"Ubuntu 22.04"*) ok "$os (von Epic empfohlen)";; *) warn "$os (Epic testet mit Ubuntu 22.04, andere gehen meist auch)";; esac
[ "${XDG_SESSION_TYPE:-}" = wayland ] && warn "Bildschirm läuft über Wayland (Unreal starten wir deshalb über X11)"

if gpu="$(nvidia-smi --query-gpu=name,driver_version,memory.total --format=csv,noheader,nounits 2>/dev/null | head -1)" && [ -n "$gpu" ]; then
  IFS=, read -r name treiber vram <<<"$gpu"; treiber="${treiber// /}"; vram="${vram// /}"
  ok "Grafikkarte $name"
  if ab "$treiber" 570; then ok "NVIDIA-Treiber $treiber"; else no "NVIDIA-Treiber $treiber ist zu alt (ab 570)"; fi
  if [ "${vram%.*}" -ge 7500 ]; then ok "Grafikspeicher $vram MB"; else no "Grafikspeicher $vram MB (8 GB nötig)"; fi
else no "NVIDIA-Treiber antwortet nicht (nvidia-smi)"; fi

ram=$(awk '/^MemTotal/ {printf "%d", $2 / 1000000}' "${MEMINFO:-/proc/meminfo}")
if [ "$ram" -ge 30 ]; then ok "Arbeitsspeicher $ram GB"; else warn "Arbeitsspeicher $ram GB (32 GB empfohlen)"; fi
frei=$(df -Pk "$HOME" | awk 'NR == 2 {printf "%d", $4 / 1000000}')
if [ "$frei" -ge 150 ]; then ok "Freier Platz $frei GB"; else no "Freier Platz $frei GB (etwa 150 GB einplanen)"; fi
glibc="$(getconf GNU_LIBC_VERSION 2>/dev/null | awk '{print $2}')"
if ab "${glibc:-0}" 2.35; then ok "glibc $glibc"; else warn "glibc ${glibc:-unbekannt} (unter 2.35 startet der Editor sehr langsam)"; fi

editor="$(find "${UNREAL_ORDNER:-$HOME}" -maxdepth 6 -path '*/Engine/Binaries/Linux/UnrealEditor' -print -quit 2>/dev/null)"
if [ -n "$editor" ]; then ok "Unreal gefunden: $editor"
else
  zip="$(find "${UNREAL_ORDNER:-$HOME}" -maxdepth 3 -name 'Linux_Unreal_Engine_5.9*.zip' -print -quit 2>/dev/null)"
  if [ -n "$zip" ]; then ok "Download gefunden, noch nicht entpackt: $zip"; else warn "Unreal noch nicht heruntergeladen (https://www.unrealengine.com/en-US/linux)"; fi
fi

echo
if [ "$schlecht" -gt 0 ]; then echo "Ergebnis: $schlecht Punkt(e) müssen wir zuerst lösen."; exit 1; fi
h=""; [ "$warnung" -gt 0 ] && h=" (Hinweise: $warnung)"
echo "Ergebnis: passt für Unreal 5.9$h."
