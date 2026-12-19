#!/usr/bin/env bash
# Gibt den Inhalt von spielwerk.desktop für den Repo-Ordner $1 aus (genutzt von install-ubuntu.sh und start-spielwerk.sh).
# StartupWMClass = Fenster-Klasse der Spielwerk-App (Electron, app.setName('Spielwerk')) → Dock zeigt das Spielwerk-Symbol.
DIR="${1:?Repo-Ordner fehlt}"
cat <<DESK
[Desktop Entry]
Type=Application
Name=Spielwerk
Comment=Spiele bauen mit Claude
Exec="$DIR/start-spielwerk.sh"
Icon=$DIR/app/icon.png
Terminal=false
Categories=Development;Game;
StartupNotify=false
StartupWMClass=Spielwerk
DESK
