Joni will eine neue Funktion (Waffe, Gegner, Boss, System, Modus) für `games/{{spiel}}/` (Laufzeit {{laufzeit}}).
Lesen: `games/{{spiel}}/game.js` und seine Dateien; `docs/kit-api.md` per Grep nach dem Stichwort. Erst schauen, was das Kit schon kann.
Bauen – eine Funktion ist erst fertig, wenn alles davon da ist:
- Mechanik: tut genau, was der Auftrag sagt, mit eigenem Charakter (Reichweite, Tempo, Kosten, Schwäche) – nicht nur andere Zahlen.
- Gegner und Welt reagieren darauf: Verhalten, Ausweichen, Schaden. Ein Boss hat Phasen, die man sieht und lernen kann.
- Rückmeldung: Ton, Treffer-Zeichen, Licht oder Partikel, kleiner Kamera-Impuls. Joni muss sofort merken, dass es wirkt.
- Balance: stark, aber nicht immer die beste Wahl; Munition, Abklingzeit oder Preis setzen Grenzen.
- Steuerung: freie Taste, Eintrag in `keys`, auch am Handy; kurzer Hinweis beim ersten Mal.
- Einbau: man trifft im normalen Spiel darauf (Mission, Welle, Fund, Menü), nicht nur im Code. Fortschritt über `speicher`.
- 1–3 Regler (`tune`) für die wichtigsten Werte.
Regeln:
- Eigene Dateien im Spiel-Ordner, importiert als `'../{{spiel}}/…'`. Dateien anderer Spiele nie ändern.
- Kit-Änderungen nur, wenn es anders nicht geht: neue Option, Standard bleibt gleich.
- Muss in Realistisch und Retro gut aussehen; keine Platzhalter-Würfel.
Antwort kurz: was es kann, Taste, wo man es im Spiel findet, welcher Regler.
