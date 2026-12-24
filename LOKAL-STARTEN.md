# Game Creation Hub auf deinem PC (Ubuntu)

Doppelklick auf das Symbol **Spielwerk** startet alles: neuester Stand aus GitHub, Hub-Fenster, Chat mit Claude.
Claude läuft dabei über **dein eigenes Claude-Konto** (Claude Code), kein API-Schlüssel nötig.

## Einmal einrichten

1. Terminal öffnen (Strg+Alt+T) und Git und Node installieren:
   ```bash
   sudo apt install -y git && sudo snap install node --classic --channel=22
   ```
2. Repo holen (am einfachsten mit der GitHub-App `gh`):
   ```bash
   sudo apt install -y gh && gh auth login && gh auth setup-git
   ```
   ```bash
   gh repo clone jkrr188/Game-Creation-Hub && cd Game-Creation-Hub && git switch claude/spielwerk-design
   ```
3. Einrichtung starten (installiert bei Bedarf Claude Code, meldet dich an, legt das Symbol an):
   ```bash
   bash tools/install-ubuntu.sh
   ```
4. Unity 6000.3 (LTS) mit Linux-Bau und kostenloser Personal-Lizenz installieren (Unity Hub). Ob der Hub es findet, steht unter **Mehr → System**. Für alle Spiele zusammen etwa 15 GB frei lassen.

Danach liegt **Spielwerk** im App-Menü und auf dem Schreibtisch. Beim ersten Mal ggf. Rechtsklick → „Start erlauben“.

## Das Fenster

- Der Hub läuft als eigene App ohne Browser-Leisten. Beim ersten Start öffnet er noch Chrome und lädt die App im Hintergrund (~110 MB, braucht **Node.js 22.12 oder neuer**: `node -v`, sonst `sudo snap refresh node --channel=22`). Ab dem nächsten Start kommt die App.
- Startet die App nicht, öffnet sich nach höchstens 25 s Chrome (Details in `.spielwerk/app.log`). Bleibt das Fenster schwarz, startet sie von selbst im sicheren Grafik-Modus neu. Die Spiele laufen in ihrem eigenen Fenster und sind davon nicht betroffen.
- **F11** Vollbild · **F5** neu laden · **Strg +/−/0** Zoom. Fenster zu → App aus, Claude arbeitet trotzdem fertig.
- Lieber Chrome? `SPIELWERK_BROWSER=chrome ./start-spielwerk.sh` (oder `=xdg` für den Standard-Browser).

## Benutzen

- **Startseite**: Spiel aussuchen, **Spielen** drücken. Wurde etwas geändert, baut Unity das Spiel vorher neu. Der allererste Bau dauert etwa 5 bis 6 Minuten, danach meist unter einer Minute. Woran Unity gerade arbeitet, steht dabei.
- Drei Bereiche: **Spielen** (Spiel, Tasten, Bibliothek) · **Bauen** (Werte, Fertig, neues Spiel) · **Mehr** (System, Einstellungen).
- **Werte**: Regler ändern das Spiel, auch wenn es gerade läuft.
- **Chat** beim Bauen: schreib, was sich ändern soll. **Kleine Aufträge** sind schnell fertig. **Große Aufträge** (neues Spiel, neues Level, neue Funktion) laufen gründlich: planen, bauen, mit Bildern prüfen, nachbessern. Im Chat siehst du, welcher Schritt läuft.
- **Fertig**: zeigt, was dem Spiel noch fehlt. **„Beheben“** neben einem Punkt schickt Claude genau diesen Auftrag.
- **Rückfragen** (neben „Senden“): 0 · 1–2 · 3–4 · so viele wie nötig. Claude stellt dann vorher kurze Fragen zum Anklicken. Bei 0 legt es sofort los und nennt am Ende seine Annahmen.
- **Neues Spiel**: Titel, Idee und Spielart angeben. **Anlegen** baut einen spielbaren Anfang, **Mit Claude entwickeln** gibt deine Idee gleich an Claude weiter.
- **Speichern** → speichert und lädt auf GitHub hoch (nie direkt auf `main`). **Neu** → neues Gespräch, das Spiel bleibt.
- Der Dienst beendet sich selbst, wenn 45 Minuten kein Hub-Fenster offen ist.

## Neue Version holen

Einfach das **Symbol doppelklicken**. Es holt den neuesten Stand von GitHub und startet bei Bedarf neu. Deine eigenen Änderungen aus dem Chat sichert es vorher, es geht nichts verloren.

## Wenn was hakt

- Protokoll: `.spielwerk/server.log` (Dienst) und `.spielwerk/app.log` (App) im Repo-Ordner.
- Welcher Befehl würde starten? `SPIELWERK_DRYRUN=1 ./start-spielwerk.sh`.
- „Claude ist nicht angemeldet“ → im Terminal `claude` starten und anmelden.
- Unity wird nicht gefunden → Pfad zum Editor angeben: `SPIELWERK_UNITY=<Pfad> ./start-spielwerk.sh`.
- Unity ist mit dem Projekt schon offen → der Hub benutzt dann das offene Fenster.
- Port belegt → `SPIELWERK_PORT=5180 ./start-spielwerk.sh`.

Sicherheit: Der Dienst hört nur auf deinem PC (127.0.0.1), nimmt Befehle nur von der eigenen Seite mit geheimem Schlüssel an. Claude darf im Chat nur die Spiel-Ordner im Unity-Projekt ändern und Unity über das Hub-Werkzeug aufrufen, nicht pushen.
