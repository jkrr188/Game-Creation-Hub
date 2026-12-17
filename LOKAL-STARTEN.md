# Spielwerk auf deinem PC (Ubuntu)

Doppelklick auf **Spielwerk** startet alles: neuester Stand aus GitHub, Vorschau im Browser, Chat mit Claude.
Claude läuft dabei über **dein eigenes Claude-Konto** (Claude Code), kein API-Schlüssel nötig.

## Einmal einrichten (ca. 5 Minuten)

1. Terminal öffnen (Strg+Alt+T) und Git und Node installieren:
   ```bash
   sudo apt install -y git && sudo snap install node --classic --channel=22
   ```
2. Repo holen (am einfachsten mit der GitHub-App `gh`):
   ```bash
   sudo apt install -y gh && gh auth login && gh auth setup-git
   ```
   ```bash
   gh repo clone jkrr188/Game-Creation-Hub ~/Spielwerk && cd ~/Spielwerk && git switch claude/spielwerk-design
   ```
3. Einrichtung starten (installiert bei Bedarf Claude Code, meldet dich an, legt das Symbol an):
   ```bash
   bash tools/install-ubuntu.sh
   ```

Danach liegt **Spielwerk** im App-Menü und auf dem Schreibtisch. Beim ersten Mal ggf. Rechtsklick → „Start erlauben“.

## Benutzen

- **Doppelklick** → Browser öffnet `http://localhost:5178`.
- Rechts der **Chat**: schreib, was sich ändern soll. Claude ändert die Dateien, die Vorschau lädt danach von selbst neu (du landest, wo du warst).
- **Speichern** → speichert und lädt auf GitHub hoch (nie direkt auf `main`; dort entsteht ein `wip/…`-Zweig).
- **Neu** → neues Gespräch, das Spiel bleibt.
- Der Dienst beendet sich selbst, wenn 45 Minuten kein Spielwerk-Tab offen ist.

## Neue Version holen

Einfach das **Spielwerk-Symbol doppelklicken**. Es holt den neuesten Stand von GitHub und startet bei Bedarf neu. Deine eigenen Änderungen aus dem Chat sichert es vorher, es geht nichts verloren.

## Wenn was hakt

- Protokoll: `.spielwerk/server.log` im Repo-Ordner.
- „Claude ist nicht angemeldet“ → im Terminal `claude` starten und anmelden.
- Port belegt → `SPIELWERK_PORT=5180 ./start-spielwerk.sh`.

Sicherheit: Der Dienst hört nur auf deinem PC (127.0.0.1), nimmt Befehle nur von der eigenen Seite mit geheimem Schlüssel an. Claude darf im Chat nur Dateien im Repo lesen/ändern sowie bauen und testen – nicht pushen.
