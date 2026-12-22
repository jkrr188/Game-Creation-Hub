// Nachtflut – eine Funkinsel, drei Bergungstrupps und ein Signal, das die Toten anlockt.
import { defineGame } from '../../src/kit/spec.js'
import { footSetup } from '../../src/kit/foot/data.js'

const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'schrotflinte', 'granate'] })
const home = { x: 0, y: 1.4, z: 0 }, exit = { x: 0, y: 1.4, z: 29 }
const near = (a, b) => Math.hypot(a.x - b.x, a.z - b.z) < 3.3
const spec = defineGame({
  ...base, title: 'Nachtflut', style: 'realistic', quality: 'high',
  pitch: 'Drei Batterien bergen und einzeln zum Funkmast bringen. Halte drei Wellen durch und flieh zum südlichen Leuchtfeuer oder bleib auf der Insel.',
  graphics: { preset: 'shooter' },
  player: { ...base.player, spawn: [0, 7], yaw: 0, hp: 140, regen: 2, regenDelay: 8 },
  enemies: { ...base.enemies, infected: true, speed: 2.45, damage: 14, hp: 70, drop: 0.25 },
  rules: { mode: 'free', count: 4, interval: 30, radius: 22, trees: 36 },
  world: { island: true, size: 74, walls: false, squad: 'infected', seed: 7, zeit: 'abend', ground: { texture: 'lib:gras_wild', tile: 3 } },
  tune: [
    ...base.tune.filter(r => ['Waffe', 'Aufsätze'].includes(r.group)),
    { group: 'Insel', key: 'world.zeit', label: 'Licht', type: 'choice', options: [['tag','Tag'],['abend','Abend'],['nacht','Nacht']], restart: true },
    { group: 'Insel', key: 'rules.count', label: 'Erste Welle', min: 2, max: 10, step: 1 },
    { group: 'Insel', key: 'rules.interval', label: 'Wellenabstand', min: 15, max: 60, step: 5, unit: 's' },
    { group: 'Infizierte', key: 'enemies.speed', label: 'Tempo', min: 1, max: 5, step: 0.1 },
    { group: 'Infizierte', key: 'enemies.damage', label: 'Schaden', min: 5, max: 40, step: 1 },
    { group: 'Spieler', key: 'player.hp', label: 'Leben', min: 30, max: 400, step: 10, restart: true },
  ],
  on: {
    saveRun(g) {
      const s = g.island
      if (!s) return
      return { power: s.power, cargo: s.cargo, wave: s.wave, next: s.next, unlocked: s.unlocked,
        empty: s.sites.map(o => !!o.empty), enemies: g.enemies().map(e => ({ pos: [e.pos.x, e.pos.y + 0.3, e.pos.z], hp: e.hp, runner: !!e.runner })) }
    },
    start(g, previous) {
      if (!g.marker) return
      const s = g.island = { sites: [], power: 0, cargo: false, wave: 0, next: 5, pulse: 0, unlocked: false }
      const T = g.THREE
      const parts = []
      const detail = (x, y, z, w, h, d, color, angle = 0) => parts.push({ x, y, z, w, h, d, color, angle })
      const box = (x, z, w, h, d, mat, y = h / 2) => {
        g.addBox({ x, z, w, h, d, y, mesh: false })
        detail(x, y, z, w, h, d, mat === 'crate' ? 0x794329 : 0x354752)
      }
      box(0, 0, 1.8, 1.4, 1.8, 'crate')
      g.addBox({ x: 0, z: 0, w: 0.9, h: 12, d: 0.9, mesh: false })
      // Gittermast, Warnlack und leuchtende Relais. Ein gemeinsamer Draw Call.
      for (const x of [-0.52, 0.52]) for (const z of [-0.52, 0.52]) {
        for (let i = 0; i < 6; i++) detail(x, 1 + i * 2, z, 0.11, 2, 0.11, i % 2 ? 0x983925 : 0xd7d0ac)
      }
      for (let i = 1; i < 11; i++) {
        detail(0, i + 0.5, 0.52, 0.08, 1.46, 0.08, 0xaba595, i % 2 ? 0.8 : -0.8)
        detail(0, i, 0, 1.1, 0.08, 1.1, 0x344354)
      }
      detail(0, 12, 0, 0.6, 0.7, 0.6, 0xff451e)
      for (let i = 0; i < 4; i++) detail(0, 0.34 + i * 0.25, 0.91, 1.35, 0.08, 0.05, i ? 0x2d2821 : 0x43f4be)
      for (const x of [-2, 2]) {
        detail(x, 2, 29, 0.22, 4, 0.22, 0x455b67)
        detail(x, 4, 29, 0.34, 0.6, 0.34, 0x58fed3)
      }
      for (let i = 0; i < 3; i++) {
        const a = i * 2 * Math.PI / 3 + (spec.world.seed % 7 - 3) * 0.065
        const x = Math.sin(a) * spec.rules.radius, z = -Math.cos(a) * spec.rules.radius
        const site = { x, y: 1.8, z, id: 'cell' + i }
        box(x, z, 1, 0.9, 1, 'crate')
        box(x, z - 2, 5, 2.6, 0.22, 'lib:wellblech')
        box(x - 2.4, z, 0.24, 2.6, 4, 'lib:wellblech')
        box(x, z, 5, 0.18, 4, 'lib:wellblech', 2.7)
        detail(x, 2.45, z + 2.02, 5, 0.3, 0.12, 0xaa4526)
        detail(x, 2.15, z + 2.02, 2, 0.12, 0.15, 0xffc954)
        for (const side of [-1, 1]) detail(x + 2.35 * side, 1.2, z + 1.95, 0.13, 2.4, 0.13, 0xdac38d)
        for (let k = 0; k < 10; k++) detail(x - 2.25 + k * 0.5, 1.24, z - 1.85, 0.08, 2.48, 0.1, 0x647787)
        site.cell = g.add(g.build.crate(0.52), { x, y: 1.18, z })
        s.sites.push(site)
        g.marker(site.id, site, { text: 'Batterie ' + (i + 1) })
      }
      for (let i = 0; i < spec.rules.trees; i++) {
        const a = (i + g.rnd() * 0.5) * Math.PI * 2 / spec.rules.trees, r = 32 + g.rnd() * 4
        const x = Math.cos(a) * r, z = Math.sin(a) * r
        if (Math.abs(x) < 4 && z > 0) continue
        g.add(g.build.tree(0.7 + g.rnd() * 0.8), { x, z, y: 0 })
        g.addBox({ x, z, w: 0.4, h: 2, d: 0.4, mesh: false, cover: false })
      }
      const frame = new T.InstancedMesh(new T.BoxGeometry(), new T.MeshStandardMaterial({ roughness: 0.75 }), parts.length)
      frame.userData.ownGeo = frame.userData.ownMat = true
      const piece = new T.Object3D()
      parts.forEach(({ x, y, z, w, h, d, angle, color }, i) => {
        piece.position.set(x, y, z); piece.scale.set(w, h, d); piece.rotation.z = angle; piece.updateMatrix()
        frame.setMatrixAt(i, piece.matrix); frame.setColorAt(i, new T.Color(color))
      })
      g.add(frame)
      if (previous?.empty?.length === 3 && Array.isArray(previous.enemies)) {
        const { power, cargo, wave, next, unlocked } = previous
        Object.assign(s, { power, cargo, wave, next, unlocked }); g.wave = wave
        s.sites.forEach((site, i) => {
          site.empty = previous.empty[i]
          if (site.empty) g.remove(site.cell)
          if (cargo || site.empty) g.marker(site.id, null)
        })
        if (cargo) g.marker('home', home, { text: 'Funkmast' })
        if (unlocked) g.marker('evac', exit, { text: 'Evakuierung' })
        for (const enemy of previous.enemies.slice(0, 20)) g.spawnEnemy(enemy).runner = enemy.runner
        for (let i = 1; i <= power; i++) addRelay(g, i)
        return
      }
      g.toast('Die Frequenz lockt sie an. Hol die erste Batterie!', 3400)
    },
    kill(g) { g.score += 25 },
    tick(g, dt) {
      const s = g.island
      if (!s || g.over) return
      const p = g.player.pos
      s.next -= dt
      if (s.next <= 0) {
        s.wave++; g.wave = s.wave; s.next = spec.rules.interval
        const count = Math.min(20 - g.enemies().length, spec.rules.count + 2 * (s.wave - 1))
        for (let i = 0; i < count; i++) {
          const a = (i + g.rnd() * 0.6) * Math.PI * 2 / count
          let x = Math.cos(a) * 29, z = Math.sin(a) * 29
          if (Math.hypot(x - p.x, z - p.z) < 10) { x *= -1; z *= -1 }
          const enemy = g.spawnEnemy({ pos: [x, z], hp: Math.min(180, 55 + s.wave * 9) })
          enemy.runner = s.wave >= 2 && i % 4 === 0
        }
        g.toast('Welle ' + s.wave + (s.wave > 1 ? ' · Läufer am Ufer!' : ' · Sie kommen!'), 1800)
      }
      if (!s.cargo) {
        const site = s.sites.find(o => !o.empty && near(o, p))
        if (site) {
          site.empty = true; s.cargo = true; g.remove(site.cell)
          for (const o of s.sites) g.marker(o.id, null)
          g.marker('home', home, { text: 'Funkmast' })
          g.toast('Batterie gesichert. Zurück zum Mast!', 2100)
        }
      } else if (near(home, p)) {
        s.cargo = false; s.power++; g.score += 250
        g.give('ammo', 45); g.give('health', 45)
        g.marker('home', null)
        for (const o of s.sites) if (!o.empty) g.marker(o.id, o, { text: 'Batterie' })
        addRelay(g, s.power)
        g.toast('Mast Stufe ' + s.power + ' · Versorgung und Abwehrimpuls', 2300)
      }
      s.pulse -= dt
      if (s.power && s.pulse <= 0) {
        s.pulse = 4 - s.power * 0.65
        const range = 3 + s.power * 2
        for (const enemy of g.enemies()) if (Math.hypot(enemy.pos.x, enemy.pos.z) < range) g.damage(enemy, s.power * 16)
        for (let i = 0; i < 16; i++) {
          const a = i * Math.PI / 8
          g.fx.spawn({ x: range * Math.sin(a), y: 0.35, z: range * Math.cos(a) }, { n: 1, color: 0x37edda, speed: 0.25, size: 0.3, life: 0.65, glow: true })
        }
      }
      if (!s.unlocked && s.power === 3 && (s.wave > 3 || (s.wave === 3 && !g.enemies().length))) {
        s.unlocked = true
        g.marker('evac', exit, { text: 'Evakuierung' })
        g.toast('Rettung am Südufer. Oder bleib und halte durch.', 3500)
      }
      if (s.unlocked && near(exit,p)){
const record=g.record('saved-waves',s.wave)
g.end({ title: 'Signal empfangen', text: 'Evakuiert nach ' + s.wave + ' Wellen · ' + g.score + ' Punkte · Rekord '+record.best+' Wellen' })}
      // Ziel für Probespiel und Musik: Batterie, Mast oder Ufer; beim Durchhalten am Mast bleiben
      const ziel = s.unlocked ? exit : s.cargo || s.power === 3 ? home : s.sites.find(o => !o.empty)
      g.ziel = ziel ? { typ: s.power === 3 && !s.unlocked ? 'halten' : 'erreichen', pos: ziel, r: 4 } : null
      g.info = 'Mast ' + s.power + '/3 · ' + (s.unlocked ? 'Zum Ufer' : s.cargo ? 'Zum Mast' : s.power === 3 ? 'Durchhalten' : 'Batterie holen') + ' · ' + Math.ceil(s.next) + ' s'
    },
  },
})
function addRelay(g, level) {
  const T = g.THREE
  const halo = new T.Mesh(new T.TorusGeometry(0.94, 0.065, 6, 24), new T.MeshBasicMaterial({ color: 0x43f4be }))
  halo.rotation.x = Math.PI / 2
  halo.userData.ownGeo = halo.userData.ownMat = true
  g.add(halo, { x: 0, y: 1.45 + level * 0.6, z: 0 })
}
export default spec
