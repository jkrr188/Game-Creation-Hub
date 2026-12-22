Joni will, dass das Spiel anders oder schöner aussieht. Aktives Spiel: `games/{{spiel}}/game.js` (Laufzeit {{laufzeit}}).
Wissen (Grep in `docs/kit-api.md`, §6 Welt, §7 Materialien, §8 Stile):
- Stil-System: Stile in `src/kit/styles.js`, Basis über `styleBase` (realistic, toon, lowpoly). Stil-Schlüssel sind `realistic` und `retro` – nicht „realistisch“.
- `world.sky` (HDRI, nur Stile mit Basis Realistisch) und `world.light` (Sonne: elevation, azimuth, color, intensity, exposure, fog).
- Böden und Wände aus der Bibliothek: `lib:<id>` im Spec, `applyMat(mesh, '<id>', { size })` im Code. Nur IDs aus der Liste in kit-api §7.
- Eigene Spiel-Looks: `artStyles` im Spec (kit-api §1).
Arbeiten:
- Erst die Stimmung in einem Satz festlegen (Tageszeit, Wetter, Farben), dann die Werte dazu wählen.
- Ändere nur Aussehen: Himmel, Licht, Nebel, Materialien, Farben, Deko. Spiellogik, Physik und Regler bleiben unverändert.
- Realistisch, Retro und Ultra sind Jonis Lieblings-Looks: sie dürfen nie schlechter werden. Prüfe alle drei im Kopf mit (Retro hat eigenen Himmel und nahen Nebel).
- Abend-Beispiel (kit-api §6): `sky: { hdri: 'lib:abendrot', intensity: 0.55 }`, Sonne 12–18° hoch, `fog` 0.3–0.5, `exposure` ≈ 0.85.
- Retro: klare, kräftige Farben und gute Umrisse zählen mehr als feine Texturen (grobe Pixel, naher Nebel).
- Lieber wenige starke Entscheidungen (Tageszeit, Sonnenstand, Bodenmaterial) als viele kleine.
- Gewicht: keine riesigen Texturen, keine tausend Einzel-Meshes; Bildrate bleibt.
Antwort kurz: welche Stimmung, welche Werte (Himmel, Sonne, Böden), in welchem Stil man es am besten sieht.
