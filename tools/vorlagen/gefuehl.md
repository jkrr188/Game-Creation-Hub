Joni will, dass sich das Spiel anders anfühlt. Aktives Spiel: `games/{{spiel}}/game.js` (Laufzeit {{laufzeit}}).
Lesen:
- `games/{{spiel}}/game.js` und höchstens die eine Kit-Datei, die den Wert liest.
- `docs/kit-api.md` nicht ganz lesen – nur Grep nach dem Stichwort (z. B. `jump`, `grip`, `recoil`, `topSpeed`).
Ändern:
- Werte ändern statt umbauen. Keine neuen Systeme, keine anderen Spiele.
- Gibt es einen Regler für den Wert, ändere den Standardwert im Spec (dort, wo sein `key` hinzeigt).
- Fehlt einer, leg ihn an (`tune`, kit-api §5: `group`, `key`, `label`, `min`, `max`, `step`) – er wirkt live.
- Deutlich spürbar ändern (meist 15–40 %), nicht kosmetisch; Grenzen (`min`/`max`) so, dass Joni weiter nachstellen kann.
- Physik-Werte nur so weit, dass die festen 1/60-s-Schritte stabil bleiben (keine extremen Kräfte, kein Durchtunneln).
- Nur ändern, was der Auftrag nennt; der Rest des Spielgefühls bleibt gleich.
- Passt der Wunsch nicht zu einem Wert (z. B. „mehr Wucht“), nimm die zwei, drei Werte, die es am stärksten tragen.
Antwort:
- Kurz: was geändert wurde (alt → neu).
- Welcher Regler es ist (Gruppe und Name), damit Joni selbst nachstellen kann.
