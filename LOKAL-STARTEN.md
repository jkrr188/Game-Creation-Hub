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

## Spielwerk startet jetzt als eigene App

Doppelklick öffnet die **Spielwerk-App**: ein eigenes Fenster (ohne Browser-Leisten) mit voller Grafik-Leistung – WebGPU, Vulkan und auf NVIDIA-Laptops die NVIDIA-Karte. Unter **System** steht „Volle Leistung: Spielwerk-App mit WebGPU auf …“, dann passt alles; der Grafik-Hinweis oben verschwindet.

- Beim ersten Start öffnet Spielwerk noch Chrome und lädt die App im Hintergrund nach (~110 MB, Meldung „Spielwerk-App ist bereit“). Ab dem nächsten Start kommt die App. Klappt das Laden nicht, bleibt es bei Chrome (neuer Versuch am nächsten Tag).
- Zum Laden der App braucht es **Node.js 22.12 oder neuer** (`node -v`). Älter? `sudo snap refresh node --channel=22` (bzw. `sudo snap install node --classic --channel=22`).
- Startet die App nicht oder bleibt ihr Fenster leer, öffnet Spielwerk nach höchstens 25 s Chrome (Details in `.spielwerk/app.log`).
- **F11** Vollbild · **F5** neu laden · **Strg +/−/0** Zoom. Links zu fremden Seiten (z. B. Sketchfab) öffnen im normalen Browser.
- Fenster zu → App aus; Claude arbeitet trotzdem fertig.
- Deine Regler-Werte aus dem alten Chrome-Fenster übernimmt die App nicht (eigenes Profil) – bei Bedarf neu einstellen.
- Stürzt die Grafik ab oder bleibt das Fenster schwarz, startet die App von selbst im **sicheren Grafik-Modus** neu (ohne Vulkan, 3 Tage lang). Von Hand: **System → „Sicherer Grafik-Modus“** bzw. **„Volle Grafik wieder probieren“**.
- Lieber Chrome? `SPIELWERK_BROWSER=chrome ./start-spielwerk.sh` (oder `=xdg` für den Standard-Browser). GPU-Extras aus: `SPIELWERK_GPU_FLAGS=off`.

## Benutzen

- **Doppelklick** → Spielwerk-App mit `http://localhost:5178`.
- Oben vier Bereiche: **Spielen** (Bibliothek, Blick, Ton, Tempo, Tasten) · **Bauen** (Werte, Fertig, neues Spiel, Bausteine, Versionen) · **Aussehen** (Stil & Grafik, Assets) · **Mehr** (System, Technik). Die Leisten links und rechts klappst du mit den Knöpfen ganz außen in der Kopfzeile ein und aus.
- Rechts beim **Bauen** der **Chat**: schreib, was sich ändern soll. Claude ändert die Dateien, die Vorschau lädt danach von selbst neu (du landest, wo du warst).
- **Kleine Aufträge** (Gefühl, Look, Fehler) sind schnell fertig, danach prüft Spielwerk im Hintergrund nach. **Große Aufträge** (neues Spiel, neues Level, neue Funktion) laufen gründlich: Plan → bauen → ein Bot spielt es → nachbessern. Das dauert länger; im Chat siehst du, welcher Schritt gerade läuft.
- **Fertig** (Bauen → Fertig): zeigt, was dem Spiel noch fehlt. „Jetzt prüfen“ ist kurz, „Gründlich prüfen“ lässt den Bot spielen und sieht sich beide Looks an. **„Beheben“** neben einem Punkt schickt Claude genau diesen Auftrag.
- Die Prüfung nutzt ein verstecktes Fenster der **Spielwerk-App**, du musst nichts extra installieren. Solange die App noch nicht geladen ist, steht im Chat „Die Spielprüfung ging nicht“; das Spiel ist dann nur ungeprüft, nicht kaputt.
- **Rückfragen** (neben „Senden“): 0 · 1–2 · 3–4 · so viele wie nötig. Ab 1–2 stellt Claude vor dem Auftrag kurze Fragen zum Anklicken (eine Antwort ist als „Empfohlen“ vorgewählt, „Eigene Antwort“ geht auch). „Los“ schickt alles ab, „Überspringen“ den Auftrag ohne Antworten. Bei 0 startet Claude sofort und nennt am Ende seine Annahmen.
- **Speichern** → speichert und lädt auf GitHub hoch (nie direkt auf `main`; dort entsteht ein `wip/…`-Zweig).
- **Neu** → neues Gespräch, das Spiel bleibt.
- Der Dienst beendet sich selbst, wenn 45 Minuten kein Spielwerk-Tab offen ist.

## Neue Version holen

Einfach das **Spielwerk-Symbol doppelklicken**. Es holt den neuesten Stand von GitHub und startet bei Bedarf neu. Deine eigenen Änderungen aus dem Chat sichert es vorher, es geht nichts verloren.

## Wenn was hakt

- Protokoll: `.spielwerk/server.log` (Dienst) und `.spielwerk/app.log` (App) im Repo-Ordner.
- Welcher Befehl würde starten? `SPIELWERK_DRYRUN=1 ./start-spielwerk.sh`.
- „Claude ist nicht angemeldet“ → im Terminal `claude` starten und anmelden.
- Port belegt → `SPIELWERK_PORT=5180 ./start-spielwerk.sh`.

Sicherheit: Der Dienst hört nur auf deinem PC (127.0.0.1), nimmt Befehle nur von der eigenen Seite mit geheimem Schlüssel an. Claude darf im Chat nur Dateien im Repo lesen/ändern sowie bauen und testen – nicht pushen.
