# Rezept: 3D-Hüpfspiel (Jump'n'Run)

Laufzeit `runtime: 'huepf'` (`runHuepf`). Vollständiges Beispiel: `games/sternensprung/` (`game.js` + drei Level in `level/*.js`, als Kampagne in `kampagne.js`; Sterne, Checkpoints, Portal, Bestzeit + Geist je Level).
`huepfSetup()` bringt die Spielfigur Pip mit fertigem Lauf-Gefühl, Kamera, Tasten und 13 Regler (Sprung · Laufen · Kamera · Welt) für die linke Spalte mit – nur noch das Level dazuschreiben.

```js
import { huepfSetup } from '../../src/kit/huepf/data.js'
const base = huepfSetup()
export default defineGame({
  title: 'Wolkenhüpfer', pitch: 'Spring über die Wolkeninseln und hol alle Sterne.', style: 'toon', quality: 'high',
  ...base,
  world: { ...base.world, ground: 'lib:gras_kurz', sky: { hdri: 'lib:abendrot', intensity: 0.85 } },
  level: {
    start: [0, 0, 5], yaw: 0, ziel: [0, 6, -60],
    teile: [
      { typ: 'insel', pos: [0, 0, 0], r: 8 },
      { typ: 'muenze', pos: [0, 1, -2], bis: [0, 1, -6], n: 3 },
      { typ: 'block', pos: [0, 1, -12], size: [3, 1, 3] },
      { typ: 'stern', pos: [0, 2.3, -12] },
      { typ: 'scheibe', pos: [2, 2, -20], r: 1.6, weg: [[0, 0, -8]], tempo: 2.5 },   // Fähre
      { typ: 'insel', pos: [2, 3, -36], r: 7 },
      { typ: 'checkpoint', pos: [2, 3, -32] },
      { typ: 'wackel', pos: [0, 3.5, -45] },
      { typ: 'trampolin', pos: [4, 3, -38], kraft: 7 },
      { typ: 'stern', pos: [4, 9.5, -38] },
      { typ: 'insel', pos: [0, 6, -58], r: 6 },
      { typ: 'stern', pos: [3, 7.3, -56] },
    ],
  },
  on: {
    start(g) { g.toast('Hol alle Sterne!', 2200) },
    star(g, n) { if (n === g.starsTotal) g.big('Alle Sterne!') },
    goal(g, r) { return { title: r.stars === g.starsTotal ? 'Perfekt!' : 'Geschafft!' } },
  },
})
```

- **Abstände** (Standardwerte): Sprung 2,6 m hoch, flach ~5,5 m weit; mit Doppelsprung ~9,5 m weit und 4,3 m hoch; Dash +3 m. Lücken 2–4 m sind leicht, 5–7 m brauchen Doppelsprung, 8+ m Doppelsprung + Dash.
- **Ablauf**: Insel → Trittsteine → bewegte Plattform → Checkpoint-Insel → neue Idee (Wackel-Platten, Förderband, Drehplanke, Balken, Wandsprung-Schacht, Aufzug) → Checkpoint → … → Gipfel mit Portal. Pro Abschnitt eine neue Idee, Sterne als Belohnung auf Umwegen (Trampolin, Schacht-Spitze, Bonus-Scheibe).
- **Wandsprung-Schacht**: zwei hohe `block`s (`size: [4, 8, 1]`, `mat: 'fels'`) mit 2–3 m Abstand, Stern oben dazwischen.
- **Bewegung**: `weg` = Versatz-Liste ab `pos` (hin und her, `rund: true` = Rundkurs), `tempo` m/s, `start` 0–1 versetzt mehrere gleiche Plattformen, `dreh` °/s dreht (Figur fährt mit). Regler „Plattform-Tempo“ wirkt auf alle.
- **Gefahren**: `stacheln`, `balken` (Nabe ist sicher). Regler „Gefahren“ schaltet sie aus. Wer unter `level.tief` fällt, startet am letzten Checkpoint (R = freiwillig).
- **Wertung**: `g.record` speichert Bestzeit und meiste Sterne; neue Bestzeit speichert den Geist (durchsichtige Figur läuft beim nächsten Mal mit). Ende-Bild über den `goal`-Hook anpassen.
- **Look**: Toon/Low-Poly nehmen kräftige Stil-Farben, Realistisch die Bibliotheks-Bilder (Gras, Fels, Holz). Bäume, Felsen, Gras und Blumen wachsen automatisch auf den Inseln (nie auf dem Laufweg); Kulisse-Inseln und Wolken ringsum (`level.kulisse: false`, `level.wolken: false` = aus).
- **Assets**: `assetIdeas: { all: ['Stern', 'Comic-Figur'], places: ['Schwebende Insel'], ground: ['Gras'], sky: ['Sonnenuntergang'] }`.
