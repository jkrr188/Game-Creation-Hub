# Rezept: Ego-Shooter (Stadt, Häuser, Arena)

Laufzeit `runtime: 'foot'` (`runFoot`). Vollständiges Beispiel: `games/haeuserkampf/` (Kampagne mit sechs Einsätzen, Sternen und Freischaltungen); die Straßenschlacht ohne Kampagne steht in `games/haeuserkampf/strasse.js` (drei Abschnitte, Gegenangriffe aus Seitenstraßen, explodierende Autos, Waffenschrank, Bestzeit).
`footSetup()` bringt Waffen, Aufsätze, Spieler, Gegner, Tasten und die Regler für die linke Spalte mit – nur noch Welt + Ziel dazuschreiben.

```js
import { footSetup } from '../../src/kit/foot/data.js'
const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'schrotflinte', 'granate'], on: ['griff'] })
const S = {}
export default defineGame({
  title: 'Straßenkampf', pitch: 'Halte die Kreuzung, bis Verstärkung kommt.', style: 'realistic', quality: 'high',
  ...base,
  enemies: { ...base.enemies, accuracy: 0.4, waves: { count: '2+wave', max: 8 } },   // ohne place → Wellen
  world: { zeit: 'abend', ground: { texture: 'lib:asphalt_alt', tile: 4 },
           viertel: { seed: 3, bloecke: [3, 3], begehbar: 0.3, maxBegehbar: 6 } },
  on: {
    start(g) { S.t = 0; if (g.city) g.marker('ziel', { x: 0, y: 2, z: 0 }, { text: 'Kreuzung' }) },
    tick(g, dt) { S.t += dt; g.info = `Welle ${g.wave} · ${Math.floor(S.t)} s` },
    waveCleared(g, n) { if (n >= 5) g.end({ title: 'Gehalten!', text: `${g.score} Punkte` }) },
  },
})
```

Ohne `player.spawn` startet der Spieler auf einer Kreuzung, Wellen kommen von den Gehwegen (getestet: `tests/e2e/foot.mjs` „Rezept Stadt“).

**Ein einzelnes Haus bei Nacht** (detaillierte Innenräume, Gegner in den Räumen; `g.city` ist hier `null`):
```js
const base = footSetup({ main: 'pistole', weapons: ['pistole', 'schrotflinte'], on: ['laser'] })
export default defineGame({ title: 'Hausdurchsuchung', pitch: '…', style: 'realistic', quality: 'high', ...base,
  enemies: { ...base.enemies, place: [] }, rules: { mode: 'free' },
  world: { zeit: 'nacht', ground: 'lib:gras_kurz', haeuser: [{ seed: 2, x: 0, z: 0, yaw: 0, etagen: 2, lichter: 3 }] },  // yaw in rad
  on: { start(g) { for (const h of g.houses) for (const s of h.spawns.slice(1)) g.spawnEnemy({ pos: s.pos, yaw: s.yaw * 57.3 + 180, hold: true }) } },
})
```
Start ist automatisch vor der Haustür (`spawns[0]` = draußen), ringsum 25 m Platz (`world.platz`). Nachts auf Mittel gibt es ohne `lichter` keine echten Lampen.

- **Ort**: `world.viertel` = ganzes Stadtviertel (Straßen, Autos, Laternen, Blockrand) mit einem Anteil begehbarer Häuser; `world.haeuser: [{ seed, x, z, yaw, etagen }]` = einzelne, voll eingerichtete Häuser (detaillierte Innenräume, Treppen, Türen). Beides geht zusammen. Ohne Stadt: Arena mit `world.size`, `cover`, `blocks` (kit-api §3).
- **Stimmung**: `world.zeit: 'tag' | 'abend' | 'nacht'` (Himmel, Sonne, Fenster/Laternen). Einzelwerte mit `world.light`/`world.sky` ändern.
- **Gegner**: `enemies.place` für feste Posten (`hold: true` = bleibt bis Alarm, `patrol` = Streife), sonst Wellen. Im Haus (Viertel): `g.city.spawns.filter(s => s.art === 'haus' && s.room !== 'draußen')` → `g.spawnEnemy({ pos: s.pos, hold: true })` (3D-Position, richtige Etage). Nur `world.haeuser`: `g.houses[i].spawns.slice(1)` (Index 0 = vor der Tür). Bau-Kit-`yaw` ist Radiant, `spawnEnemy`/`teleport` wollen Grad (`* 57.3`).
- **Straßenschlacht**: `viertel: { autos: 0.8, sperren: 1 }` = viel Deckung, quer stehende Autos auf der Fahrbahn. Nachschub aus der Seitenstraße: `g.spawnEnemy({ area: [[x, z], …], typ: 'sturm', alert: true, hunt: true })` (läuft über die Straßen zum Spieler). Autos in `g.cars` (`hp` senken = qualmt schon). `world.nass: 0.75` = nasse Straße.
- **Waffenwahl**: `loadout: { ...base.loadout, schrank: true, max: 3, mp: { rotpunkt: true } }` → Taste E öffnet den Waffenschrank mit allen Waffen und Aufsätzen.
- **Ziele**: `g.marker(id, pos, { text })` zeigt eine Raute mit Entfernung, `g.end({ title, text })` = Sieg, `g.record('zeit', s, { lower: true })` = Bestzeit. Mehrere Einsätze mit Zielliste, Frist-Uhr, Zwischenstand, Sternen und Freischaltungen: Rezept [`kampagne.md`](kampagne.md).
- **Schwierigkeit**: `rules: { mode: 'free', difficulty: 'leicht' | 'normal' | 'schwer' }` skaliert Gegner und Erholung, ohne die Zahlen im Spec zu ändern (kit-api §3).
- **Regler**: `base.tune` hat 12: Waffe (5) · Aufsätze (bis 3, `on` zuerst) · Spieler (3) · Gegner (Treffsicherheit). Eigene Gruppe „Welt“ mit `world.zeit` (`type: 'choice'`), `world.viertel.seed`, `world.viertel.begehbar` (alle `restart: true`).
- **Leistung**: Niedrig ohne Schatten/Kulisse-Viertel (nur ferner Häuserring), Innenräume nur nah (40 m, im Haus andere nur 12 m), Stadt je Material zusammengefasst – große Viertel (5×5) nur mit `begehbar` ≤ 0,2.
- **Assets**: `assetIdeas: { all: ['Sturmgewehr', 'Soldat'], places: ['Altbau-Straße'], ground: ['Asphalt'], sky: ['Abendrot'] }`.
