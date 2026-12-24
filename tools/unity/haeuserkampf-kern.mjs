// Liest Straße, Waffen, Gegner und Missionen aus dem Browser-Häuserkampf und rechnet sie in Unity-Achsen um.
// Wird von export-haeuserkampf.mjs gebündelt (Kit-Module ziehen Bilder und three.js über den Bündler).
//
// Achsen: Browser x = Ost, y = oben, z = Süd → Unity X = Ost, Y = oben, Z = Nord (beide in Metern).
// Drehung: Autos, Häuser und Gegner schauen im Browser bei 0° nach Süden → Unity-Drehung um Y = 180° − yaw.
// Der Spieler-Start schaut bei 0° nach Norden → −yaw.
import * as THREE from 'three/webgpu'
import { viertel, seeded } from '../../src/kit/bau/index.js'
import { WEAPONS, ATTACHMENTS, TYPEN, SCHWIERIGKEIT, ZEITEN } from '../../src/kit/foot/data.js'
import SPIEL from '../../games/haeuserkampf/game.js'
import m1 from '../../games/haeuserkampf/missionen/m1.js'
import m2 from '../../games/haeuserkampf/missionen/m2.js'
import m3 from '../../games/haeuserkampf/missionen/m3.js'
import m4 from '../../games/haeuserkampf/missionen/m4.js'
import m5 from '../../games/haeuserkampf/missionen/m5.js'
import m6 from '../../games/haeuserkampf/missionen/m6.js'

THREE.TextureLoader.prototype.load = () => new THREE.Texture() // ohne DOM keine Bilder

const GRAD = 180 / Math.PI
const rund = (v, n = 1) => { const r = Math.round(v * 10 ** n) / 10 ** n; return r === 0 ? 0 : r }
const m = (v) => rund(v, 3)
export const ort = (x, z, y = 0) => [m(x), m(y), m(-z)]
const winkel = (g) => rund(((((g + 180) % 360) + 360) % 360) - 180, 2)
export const yawFigur = (grad) => winkel(180 - grad)
export const yawSpieler = (grad) => winkel(-grad)

const tabelle = (o) => Object.entries(o).map(([id, w]) => ({ Name: id, ...w }))

function strasse() {
  const V = SPIEL.world.viertel, city = viertel({ tier: 'high', ...V })
  const sperren = [], szenen = [], gegner = [], ziele = {}
  let start = null
  const g = {
    city, houses: city.haeuser, bounds: city.bounds, rnd: seeded(4), spec: SPIEL, hud: {}, player: { pos: { x: 0, y: 0, z: 0 } },
    cars: city.autos.map((a) => Object.assign(a, { hp: 420 })),
    szenen: (l) => szenen.push(...l), addBox: (b) => sperren.push(b),
    enemies: () => gegner, on() {}, toast() {}, give() {},
    spawnEnemy(o) { const e = { ...o }; gegner.push(e); return e },
  }
  const M = {
    ort: (id, p, r) => { ziele[id] = { p: p.length > 2 ? [p[0], p[2]] : p, r } },
    start: (p) => { start = p }, ring() {}, nach() {}, funk() {}, erfuelle() {}, lebend: () => 1, fortgesetzt: false,
    trupp: (n, f) => Array.from({ length: Math.round(n) }, (_, i) => f(i)),
    tag: (e, tag) => Object.assign(e, { tag }),
  }
  m1.aufbau(g, M)
  g.player.pos = { x: start.x, y: 0, z: start.z }
  m1.phase.konter(g, M) // Gegenangriff aus den Seitenstraßen
  const b = city.bounds, licht = ZEITEN[SPIEL.world.zeit].light
  return {
    hinweis: 'Erzeugt von tools/unity/export-haeuserkampf.mjs – nicht von Hand ändern. Unity: X = Ost, Y = oben, Z = Nord, Meter, Grad.',
    mission: m1.id,
    grenze: { min: ort(b.x0, b.z1), max: ort(b.x1, b.z0) },
    bordstein: m(city.kerb),
    zeit: SPIEL.world.zeit,
    sonne: { rotation: [licht.elevation, winkel(-licht.azimuth), 0], farbe: '#' + licht.color.toString(16).padStart(6, '0') }, // Richtung, in die das Licht fällt
    start: { ort: ort(start.x, start.z), yaw: yawSpieler(start.yaw) },
    ziele: m1.ziele.map((z) => { const o = ziele[z.ort]; return { id: z.id, typ: z.typ, text: z.text, ort: o && ort(...o.p), ...(z.r ? { radius: m(z.r) } : {}) } }),
    strassen: city.strassen.map((s) => ({ von: ort(...s.a), bis: ort(...s.b), breite: m(s.breite) })),
    haeuser: city.grundstuecke.map((l) => ({ ort: ort(l.x, l.z), breite: m(l.w), tiefe: m(l.d), yaw: yawFigur(l.yaw * GRAD), begehbar: !!l.haus, ...(l.haus ? { etagen: l.haus.plan.etagen } : {}) })),
    autos: city.autos.map((a) => ({ art: a.kind, ort: ort(a.x, a.z), yaw: yawFigur(a.yaw * GRAD), laenge: m(a.l), breite: m(a.w), hoehe: m(a.h), wrack: a.wrack, streife: !!a.streife, leben: a.hp })),
    deckung: [
      ...city.hindernisse.map((h) => ({ art: 'parkluecke', ort: ort(h.x, h.z), yaw: yawFigur(h.yaw * GRAD), breite: m(h.w), tiefe: m(h.l) })),
      ...sperren.map((s) => ({ art: s.form, ort: ort(s.x, s.z), yaw: yawFigur(s.yaw || 0), breite: m(s.w), tiefe: m(s.d), hoehe: m(s.h) })),
    ],
    szenen: szenen.map((s) => ({ art: s.name, ort: ort(s.x, s.z, s.y || 0), yaw: yawFigur(s.yaw || 0), brand: !!s.brand })),
    laternen: city.lights.filter((l) => l.strasse).map((l) => ({ ort: ort(l.pos[0], l.pos[2], l.pos[1]) })),
    gegner: gegner.map((e) => {
      const p = e.pos || e.area[0], x = p[0], z = p[p.length - 1]
      return { typ: e.typ, gruppe: e.tag, ort: ort(x, z), yaw: e.yaw == null ? null : yawFigur(e.yaw), wartet: !!e.hold, jagt: !!e.hunt }
    }),
  }
}

export default () => ({
  'strasse-m1.json': strasse(),
  'waffen.json': tabelle(Object.fromEntries(Object.entries(WEAPONS).map(([id, w]) => [id, { ...w, ...SPIEL.weapons[id] }]))),
  'aufsaetze.json': tabelle(ATTACHMENTS),
  'gegner.json': { basis: SPIEL.enemies, typen: tabelle(TYPEN), schwierigkeit: tabelle(SCHWIERIGKEIT) },
  'spieler.json': { ...SPIEL.player, loadout: SPIEL.loadout },
  'missionen.json': [m1, m2, m3, m4, m5, m6].map((q) => ({ id: q.id, name: q.name, ort: q.ort, text: q.text, epilog: q.epilog, par: q.par, schaltetFrei: q.schaltetFrei, welt: q.patch?.world || {}, ziele: q.ziele })),
})
