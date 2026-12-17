#!/usr/bin/env bash
# Einmalige Einrichtung auf Ubuntu: prüft Node, Git, Claude Code und legt das Spielwerk-Symbol an.
# Ausführen im Terminal:  bash tools/install-ubuntu.sh
set -u -o pipefail
DIR="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
cd "$DIR"
export PATH="$HOME/.local/bin:$HOME/.npm-global/bin:/snap/bin:$PATH"
[ -s "$HOME/.nvm/nvm.sh" ] && . "$HOME/.nvm/nvm.sh" >/dev/null 2>&1
ok() { echo "  ✔ $1"; }
no() { echo "  ✘ $1"; }
missing=0
echo "Spielwerk einrichten in $DIR"

if command -v curl >/dev/null; then ok "curl"; else no "curl fehlt →  sudo apt install -y curl"; missing=1; fi
if command -v git >/dev/null; then ok "Git"; else no "Git fehlt →  sudo apt install -y git"; missing=1; fi

NODE_MAJOR=$(node -p 'process.versions.node.split(".")[0]' 2>/dev/null || echo 0)
if [ "$NODE_MAJOR" -ge 20 ]; then ok "Node.js $(node -v)"
else no "Node.js 20 oder neuer fehlt →  sudo snap install node --classic --channel=22"; missing=1; fi

if command -v claude >/dev/null; then ok "Claude Code $(claude --version 2>/dev/null | head -1)"
else
  no "Claude Code fehlt (der Chat braucht es)."
  read -r -p "    Jetzt mit dem offiziellen Installer installieren? [j/N] " a
  if [[ "$a" =~ ^[jJyY] ]]; then curl -fsSL https://claude.ai/install.sh | bash && export PATH="$HOME/.local/bin:$PATH"; fi
  command -v claude >/dev/null && ok "Claude Code installiert" || missing=1
fi
[ "$missing" = 1 ] && { echo; echo "Bitte das Fehlende installieren und dieses Skript nochmal starten."; exit 1; }

if claude auth status >/dev/null 2>&1; then ok "Bei Claude angemeldet"
else
  echo "  → Einmal bei Claude anmelden (mit deinem Claude-Konto, Browser öffnet sich):"
  claude auth login || echo "    Anmelden später: im Terminal 'claude' starten und /login eingeben."
fi

if git ls-remote --exit-code origin >/dev/null 2>&1; then ok "GitHub erreichbar"
else no "GitHub-Zugang fehlt (für „Speichern“). Tipp: sudo apt install gh && gh auth login && gh auth setup-git"; fi

echo "  … Pakete installieren"
npm install --no-audit --no-fund >/dev/null && ok "Pakete" || { no "npm install ging nicht"; exit 1; }

chmod +x start-spielwerk.sh
APPS="$HOME/.local/share/applications"; mkdir -p "$APPS"
cat > "$APPS/spielwerk.desktop" <<DESK
[Desktop Entry]
Type=Application
Name=Spielwerk
Comment=Spiele bauen mit Claude
Exec="$DIR/start-spielwerk.sh"
Icon=$DIR/tools/spielwerk.svg
Terminal=false
Categories=Development;Game;
StartupNotify=false
DESK
chmod +x "$APPS/spielwerk.desktop"
ok "Im App-Menü: Spielwerk"
DESKTOP="$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"
if [ -d "$DESKTOP" ]; then
  cp "$APPS/spielwerk.desktop" "$DESKTOP/spielwerk.desktop"; chmod +x "$DESKTOP/spielwerk.desktop"
  gio set "$DESKTOP/spielwerk.desktop" metadata::trusted true 2>/dev/null || true
  ok "Symbol auf dem Schreibtisch (falls nötig: Rechtsklick → „Start erlauben“)"
fi
echo; echo "Fertig! Doppelklick auf „Spielwerk“ startet alles."
