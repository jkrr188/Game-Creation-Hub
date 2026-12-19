// Häuserkampf: realistischer Ego-Shooter im Stadtviertel am Abend. Drei markierte Häuser säubern (Gegner halten
// die Räume), Streifen auf den Straßen, alle paar Sekunden Nachschub – dann zurück zum Sammelpunkt. Bestzeit je Browser.
// Laufzeit 'foot' (docs/kit-api.md §3 Zu Fuß), Stadt + Häuser aus dem Bau-Kit (world.viertel), Rezept docs/rezepte/ego-shooter.md
import { defineGame } from '../../src/kit/runtime.js'
import { footSetup } from '../../src/kit/foot/data.js'

const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'schrotflinte', 'scharfschuetze', 'granate'], attach: ['zielfernrohr', 'schalldaempfer', 'griff', 'laser'], on: ['griff'] })
const S = {} // Spielstand (wird in start() neu gesetzt)
const mmss = t => `${Math.floor(t / 60)}:${String(Math.floor(t % 60)).padStart(2, '0')}`
const dist = (a, b) => Math.hypot(a.x - b.x, a.z - b.z)
const P2 = p => Array.isArray(p) ? (p.length === 2 ? { x: p[0], z: p[1] } : { x: p[0], y: p[1], z: p[2] }) : p

const spec = defineGame({
  title: 'Häuserkampf',
  pitch: 'Ego-Shooter in der Stadt am Abend: Säubere drei markierte Häuser Raum für Raum und schaff es zurück zum Sammelpunkt.',
  style: 'realistic', quality: 'high',
  graphics: { preset: 'shooter' }, // Grafik-Profil (Ansicht → Grafik-Profil), siehe docs/kit-api.md §6
  ...base,
  assetIdeas: { all: ['Sturmgewehr', 'Soldat', 'Schutzweste', 'Pistole'], places: ['Altbau-Straße', 'Hinterhof', 'Treppenhaus'], ground: ['Asphalt', 'Kopfsteinpflaster'], sky: ['Abendrot', 'Nacht'] },
  text: { over: 'Ausgeschaltet!' },
  player: { ...base.player, hp: 100, regen: 7, regenDelay: 5 },
  loadout: { ...base.loadout, start: 'gewehr', gewehr: { zielfernrohr: false, schalldaempfer: false, griff: true, laser: false } },
  enemies: { ...base.enemies, accuracy: 0.42, reaction: 0.6, damage: 8, sight: 55, drop: 0.5, squad: 'stadt' },
  rules: { mode: 'free' },
  // Mission: Gegner je Haus, Streifen auf der Straße, Nachschub alle n Sekunden
  mission: { haeuser: 3, gegner: 4, streifen: 6, nachschub: 50 },
  world: {
    zeit: 'abend', seed: 1, ground: { texture: 'lib:asphalt_alt', tile: 4 },
    viertel: { seed: 1, bloecke: [3, 3], begehbar: 0.35, maxBegehbar: 8, autos: 0.6, baeume: 0.8, etagenHaus: 2 },
  },
  tune: [
    ...base.tune.filter(t => t.group === 'Waffe' || t.group === 'Aufsätze'),
    { group: 'Spieler', key: 'player.speed', label: 'Lauftempo', min: 2, max: 9, step: 0.1, show: 3.6, unit: 'km/h' },
    { group: 'Spieler', key: 'player.jump', label: 'Sprungkraft', min: 2, max: 10, step: 0.1, unit: 'm/s' },
    { group: 'Spieler', key: 'player.hp', label: 'Leben', min: 30, max: 400, step: 10, restart: true },
    { group: 'Spieler', key: 'player.fov', label: 'Sichtfeld', min: 60, max: 100, step: 1, unit: '°' },
    { group: 'Gegner', key: 'mission.gegner', label: 'Gegner je Haus', min: 1, max: 8, step: 1, restart: true },
    { group: 'Gegner', key: 'enemies.accuracy', label: 'Treffsicherheit', min: 0, max: 1, step: 0.05, show: 100, unit: '%' },
    { group: 'Gegner', key: 'enemies.reaction', label: 'Reaktionszeit', min: 0.1, max: 2, step: 0.05, unit: 's', hint: 'Weniger = schneller am Abzug' },
    { group: 'Welt', key: 'world.zeit', label: 'Tageszeit', type: 'choice', options: [['tag', 'Tag'], ['abend', 'Abend'], ['nacht', 'Nacht']], restart: true },
    { group: 'Welt', key: 'world.viertel.seed', label: 'Stadtteil', min: 1, max: 50, step: 1, restart: true, hint: 'Andere Zahl = andere Straßen und Häuser' },
    { group: 'Welt', key: 'world.viertel.begehbar', label: 'Offene Häuser', min: 0.1, max: 0.6, step: 0.05, show: 100, unit: '%', restart: true },
  ],
  keys: [...base.keys, ['F', 'Fotomodus']],

  on: {
    start(g) {
      Object.assign(S, { targets: [], done: 0, exfil: null, exfilMark: false, hinT: null, won: false, nextWave: spec.mission.nachschub, wave: 0, smokeT: 0 })
      const city = g.city, b = g.bounds
      if (!city) return
      // Start + Sammelpunkt: Kreuzung nahe der Ecke unten links
      const corner = { x: b.x0 + 8, z: b.z1 - 8 }
      const ends = city.strassen.flatMap(s => [P2(s.a), P2(s.b)])
      const home = ends.sort((a, c) => dist(a, corner) - dist(c, corner))[0] || corner
      S.home = home
      const mid = { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
      g.teleport({ x: home.x, z: home.z, yaw: Math.atan2(-(mid.x - home.x), -(mid.z - home.z)) * 57.3 })
      // Ziel-Häuser: weit weg vom Start und voneinander
      const hs = g.houses.map((h, i) => ({ h, i, p: { x: h.group.position.x, z: h.group.position.z } })).sort((a, c) => dist(c.p, home) - dist(a.p, home))
      // erst streng (weit weg, verteilt), dann Grenzen lockern, falls zu wenige Häuser passen
      for (const [far, apart] of [[25, 22], [12, 8], [0, 0]]) for (const c of hs) if (S.targets.length < spec.mission.haeuser && !S.targets.some(t => t.i === c.i) && dist(c.p, home) > far && S.targets.every(t => dist(t.p, c.p) > apart)) S.targets.push({ ...c, left: 0, clear: false })
      S.targets.forEach((t, n) => {
        const door = t.h.doors.find(d => d.kind === 'haustuer') || t.h.doors[0]
        t.door = door ? { x: door.center[0], y: door.center[1] + 1.9, z: door.center[2] } : { ...t.p, y: 3 }
        // Gegner in den Räumen verteilen (verschiedene Etagen), halten die Stellung bis Alarm
        const rooms = city.spawns.filter(s => s.art === 'haus' && s.haus === t.i && s.room !== 'draußen').sort(() => g.rnd() - 0.5).sort((a, c) => (a.etage ?? 0) - (c.etage ?? 0))
        const pick = []
        for (let k = 0; k < rooms.length && pick.length < spec.mission.gegner; k += Math.max(1, Math.floor(rooms.length / spec.mission.gegner))) pick.push(rooms[k])
        for (const s of pick) { const e = g.spawnEnemy({ pos: s.pos, yaw: (s.yaw || 0) * 57.3 + 180, hold: true }); e.haus = n; t.left++ }
        g.marker('haus' + n, t.door, { text: `Haus ${n + 1}` })
      })
      // Streifen: zwei Punkte auf einer Straße, hin und her
      const streets = city.strassen.filter(s => dist(P2(s.a), home) > 30 && dist(P2(s.b), home) > 30)
      for (let k = 0; k < spec.mission.streifen && streets.length; k++) {
        const s = streets[Math.floor(g.rnd() * streets.length)], a = P2(s.a), c = P2(s.b)
        g.spawnEnemy({ pos: [a.x + (c.x - a.x) * 0.3, a.z + (c.z - a.z) * 0.3], patrol: [[a.x, a.z], [c.x, c.z]] })
      }
      if (S.targets.length) g.toast(`Säubere ${S.targets.length} markierte Häuser`, 2600)
      else { // kein Haus passt (z. B. Regler „Offene Häuser“ ganz unten): quer durch die Stadt zum Sammelpunkt
        const far = ends.slice().sort((a, c) => dist(c, home) - dist(a, home))[0] || home
        S.exfil = { x: far.x, y: 1.2, z: far.z }; g.toast('Keine begehbaren Häuser – lauf zum Sammelpunkt', 3000)
      }
    },
    tick(g, dt) {
      if (!S.home || g.over) return
      for (const [n, t] of S.targets.entries()) if (!t.clear && t.left <= 0) {
        t.clear = true; S.done++; g.score += 500; g.marker('haus' + n, null)
        g.toast(S.done < S.targets.length ? `Haus ${n + 1} gesichert · noch ${S.targets.length - S.done}` : 'Alle Häuser gesichert!', 2000)
        if (S.done === S.targets.length) { S.exfil = { ...S.home, y: 1.2 }; S.hinT = 2.1 }
      }
      if (S.hinT != null && (S.hinT -= dt) <= 0) { S.hinT = null; g.toast('Zum Sammelpunkt!', 1800) }
      if (S.exfil && !S.won && !S.exfilMark) { S.exfilMark = true; g.marker('exfil', S.exfil, { text: 'Sammelpunkt', color: '#4ade80', short: '✓' }) }
      // Rauchzeichen: rot über offenen Zielen, grün am Sammelpunkt
      if ((S.smokeT -= dt) <= 0) {
        S.smokeT = 0.18
        for (const t of S.targets) if (!t.clear) g.fx.spawn({ x: t.door.x, y: t.door.y + 5, z: t.door.z }, { n: 1, color: 0x9a2a1e, speed: 0.5, size: 1.6, life: 3.5, up: 2.2, glow: false, gravity: -0.4 })
        if (S.exfil) g.fx.spawn({ x: S.exfil.x, y: 0.4, z: S.exfil.z }, { n: 2, color: 0x2f8f4e, speed: 0.6, size: 1.4, life: 4, up: 2.6, glow: false, gravity: -0.5 })
      }
      // Nachschub: kleine Trupps von weit weg, laufen auf den Spieler zu
      if ((S.nextWave -= dt) <= 0 && spec.mission.nachschub > 0) {
        S.nextWave = spec.mission.nachschub; S.wave++
        const me = g.player.pos, far = g.city.spawns.filter(s => s.art === 'gehweg' && dist(P2(s.pos), me) > 45)
        const n = Math.min(5, 1 + S.wave)
        for (let k = 0; k < n && far.length; k++) { const s = P2(far[Math.floor(g.rnd() * far.length)].pos); g.spawnEnemy({ pos: [s.x, s.z], patrol: [[me.x, me.z]] }) }
        g.toast(`Nachschub! ${n} Soldaten`, 1600)
      }
      if (S.exfil && dist(g.player.pos, S.exfil) < 4 && !S.won) {
        S.won = true; g.marker('exfil', null)
        const t = g.time, bonus = Math.max(0, Math.round(3000 - t * 8)); g.score += bonus
        const r = g.record('zeit', Math.round(t * 10) / 10, { lower: true })
        g.end({ title: 'Geschafft!', text: `Zeit ${mmss(t)}${r.neu ? ' · neue Bestzeit!' : ` · Bestzeit ${mmss(r.best)}`} · ${g.score.toLocaleString('de-DE')} Punkte` })
      }
      g.info = S.exfil ? `Zum Sammelpunkt · ${mmss(g.time)}` : `Häuser ${S.done}/${S.targets.length} · ${mmss(g.time)}`
    },
    kill(g, { target }) {
      if (target.haus != null && S.targets[target.haus]) S.targets[target.haus].left--
    },
  },
})
export default spec
