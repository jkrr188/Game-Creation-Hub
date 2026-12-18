# Rezept: Rennstrecke (Runden auf Zeit)

Zwei Wege:
- **Motorrad/Offroad-Rennen** → `motocross.md` (Runden, Bestzeit und `lap`-Hook sind eingebaut).
- **Auto-Rennen** → Laufzeit Auto mit `rules.mode: 'free'`, sichtbare Tore per `g.add(g.build.gate(…))` in `start`, Checkpoints im `tick`-Hook. Strecke: eingebaute Arena (Tore + feste Requisiten `{ id, pos: [x, z], yaw }`) oder ein geladenes Strecken-Modell `world.model: { url, size, collide: true, spawn: [x, y, z], spawnYaw }`.

```js
const CP = [[0, -20], [40, 30], [0, 50], [-40, 30]] // Tore (x, z) in Reihenfolge, letztes = Ziel. Start: Auto bei (0, -52), Blick nach +z
const spec = defineGame({
  title: 'Kreisel-GP', pitch: 'Vier Tore, eine Bestzeit.', style: 'realistic', quality: 'high',
  camera: ['chase', 'ego', 'topdown'], touchLabels: ['', '', '↺'],
  player: { handling: 'arcade', car: { engine: 3000, grip: 2.6, maxSteer: 0.5, brake: 45 }, weapons: [] },
  world: { size: 140, ground: { texture: 'lib:asphalt_neu', tile: 6, styles: ['realistic'] },
           sky: { hdri: 'lib:mittag_wolken', styles: ['realistic'] }, light: { elevation: 34, azimuth: 150, color: 0xfff0dc, intensity: 3.4 },
           props: [{ id: 'prop/ramp', pos: [22, 5], yaw: 45 }, { id: 'nature/rock', pos: [0, 25] }, { id: 'nature/rock', pos: [-8, 32] }] },
  rules: { mode: 'free', ramDamage: 0, gate: 14 }, // gate = Torbreite in m (restart)
  tune: [ /* Motor, Grip, Lenkung, Bremse, rules.gate (restart: true) */ ],
  on: {
    start(g) {
      g.cp = 0; g.lapT = 0
      // Tor quer zur Fahrtrichtung (vom vorigen Tor aus), Pfosten fest
      g.gates = CP.map(([x, z], i) => {
        const [px, pz] = CP[(i + CP.length - 1) % CP.length]
        return g.add(g.build.gate(spec.rules.gate, 4.5), { x, z, yaw: Math.atan2(x - px, z - pz) * 57.3, solid: true })
      })
    },
    tick(g, dt) {
      g.lapT += dt; const p = g.player.body.translation(), [x, z] = CP[g.cp]
      if (g.time % 0.15 < dt) g.fx.spawn({ x, y: 5.2, z }, { n: 3, color: 0x4cc9f0, speed: 2, size: 0.3, life: 0.6, up: 2, gravity: 0 }) // nächstes Tor funkelt
      if (Math.hypot(p.x - x, p.z - z) < spec.rules.gate / 2) {
        g.fx.flash({ x, y: 3, z }, 0x4cc9f0, 60, 0.3, 20)
        g.cp = (g.cp + 1) % CP.length
        if (g.cp === 0) { g.best = Math.min(g.best ?? Infinity, g.lapT); g.toast(`Runde ${g.lapT.toFixed(1)} s`, 2000); g.lapT = 0 }
      }
      g.info = `Tor ${g.cp + 1}/${CP.length} · ${g.lapT.toFixed(1)} s${g.best ? ' · Beste ' + g.best.toFixed(1) : ''}`
    },
  },
})
export default spec
```
Böden: `asphalt_neu`, `asphalt_alt`, `strasse_flicken`, `betonpflaster`.
Ränder/Mauern: eigene Meshes mit `g.THREE` bauen, mit `applyMat(m, 'beton_roh', { size })` färben und per `g.add(m, { x, z, yaw, solid: true })` setzen (`docs/kit-api.md` §4).
Gute Regler: `player.car.engine` · `grip` · `maxSteer` · `brake` · `player.handling` (restart) · `rules.gate` (restart).
