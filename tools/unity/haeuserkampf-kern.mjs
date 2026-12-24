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
import RAUSCH from '../../games/strassenrausch/game.js'
import s1 from '../../games/strassenrausch/missionen/s1.js'
import s2 from '../../games/strassenrausch/missionen/s2.js'
import s3 from '../../games/strassenrausch/missionen/s3.js'
import { missionSpec } from '../../src/kit/mission.js'
import { innenraum, neueAufnahme } from './haeuserkampf-innen.mjs'

THREE.TextureLoader.prototype.load = () => new THREE.Texture() // ohne DOM keine Bilder

const GRAD = 180 / Math.PI
const rund = (v, n = 1) => { const r = Math.round(v * 10 ** n) / 10 ** n; return r === 0 ? 0 : r }
const m = (v) => rund(v, 3)
export const ort = (x, z, y = 0) => [m(x), m(y), m(-z)]
const winkel = (g) => rund(((((g + 180) % 360) + 360) % 360) - 180, 2)
export const yawFigur = (grad) => winkel(180 - grad)
export const yawSpieler = (grad) => winkel(-grad)

const tabelle = (o) => Object.entries(o).map(([id, w]) => ({ Name: id, ...w }))

const HINWEIS = 'Erzeugt von tools/unity/export-haeuserkampf.mjs – nicht von Hand ändern. Unity: X = Ost, Y = oben, Z = Nord, Meter, Grad.'
const hex = (f) => '#' + f.toString(16).padStart(6, '0')

/** Straßen, Häuser, Autos, Deckung, Szenen, Laternen: für jeden Einsatz gleich aufgebaut. licht = Sonne oder Mond */
function ausWelt(city, licht, { sperren, szenen, gegner, start, ziele, def, zeit, innen = false }) {
  const b = city.bounds
  return {
    hinweis: HINWEIS,
    mission: def.id,
    grenze: { min: ort(b.x0, b.z1), max: ort(b.x1, b.z0) },
    bordstein: m(city.kerb),
    zeit,
    sonne: { rotation: [licht.elevation, winkel(-licht.azimuth), 0], farbe: hex(licht.color) }, // Richtung, in die das Licht fällt
    start: { ort: ort(start.x, start.z), yaw: yawSpieler(start.yaw) },
    ziele: def.ziele.map((z) => { const o = ziele[z.ort]; return { id: z.id, typ: z.typ, text: z.text, ort: o && ort(...o.p), ...(z.r ? { radius: m(z.r) } : {}) } }),
    strassen: city.strassen.map((s) => ({ von: ort(...s.a), bis: ort(...s.b), breite: m(s.breite) })),
    haeuser: city.grundstuecke.map((l) => ({
      ort: ort(l.x, l.z), breite: m(l.w), tiefe: m(l.d), yaw: yawFigur(l.yaw * GRAD), begehbar: !!l.haus,
      ...(l.haus ? { etagen: l.haus.plan.etagen } : {}), ...(l.haus && innen ? { innen: innenraum(l.haus, city) } : {}),
    })),
    autos: city.autos.map((a) => ({ art: a.kind, ort: ort(a.x, a.z), yaw: yawFigur(a.yaw * GRAD), laenge: m(a.l), breite: m(a.w), hoehe: m(a.h), wrack: a.wrack, streife: !!a.streife, leben: a.hp })),
    deckung: [
      ...city.hindernisse.map((h) => ({ art: 'parkluecke', ort: ort(h.x, h.z), yaw: yawFigur(h.yaw * GRAD), breite: m(h.w), tiefe: m(h.l) })),
      ...sperren.map((s) => ({ art: s.form, ort: ort(s.x, s.z), yaw: yawFigur(s.yaw || 0), breite: m(s.w), tiefe: m(s.d), hoehe: m(s.h) })),
    ],
    szenen: szenen.map((s) => ({ art: s.name, ort: ort(s.x, s.z, s.y || 0), yaw: yawFigur(s.yaw || 0), brand: innen && s.name === 'barrikade' ? s.brand !== false : !!s.brand, ...(innen ? szenenArt(s) : {}) })),
    laternen: city.lights.filter((l) => l.strasse).map((l) => ({ ort: ort(l.pos[0], l.pos[2], l.pos[1]) })),
    gegner: gegner.map(alsGegner),
  }
}
const szenenArt = ({ breite, banner, an, um }) => ({ ...(breite ? { breite } : {}), ...(banner ? { banner } : {}), ...(an ? { an } : {}), ...(um ? { um } : {}) })
function alsGegner(e) {
  const p = e.pos ? [e.pos.x ?? e.pos[0], e.pos.y ?? (e.pos.length > 2 ? e.pos[1] : 0), e.pos.z ?? e.pos[e.pos.length - 1]] : [e.platz[0], 0, e.platz[1]]
  // Höhe nur im Haus: draußen steht jeder auf der Straße, Unity sucht den Boden selbst
  return { typ: e.typ, gruppe: e.tag, ort: ort(p[0], p[2], p[1] > 0.4 || e.drin ? p[1] : 0), yaw: e.yaw == null ? null : yawFigur(e.yaw), wartet: !!e.hold, jagt: !!e.hunt }
}
/** Der n-te Gegner derselben Platzliste bekommt den n-ten Platz */
function platzWaehler() {
  const wievielte = new Map()
  return (liste) => { const n = wievielte.get(liste) || 0; wievielte.set(liste, n + 1); const l = liste.length, s = [5, 3, 7].find((k) => l > k && l % k) || 1; return liste[(n * s) % l] }
}

// Mission 1: die beiden Abschnitte und der Gegenangriff
function strasse() {
  const V = SPIEL.world.viertel, city = viertel({ tier: 'high', ...V })
  const sperren = [], szenen = [], gegner = [], ziele = {}
  let start = null
  const g = {
    city, houses: city.haeuser, bounds: city.bounds, rnd: seeded(4), spec: SPIEL, hud: {}, player: { pos: { x: 0, y: 0, z: 0 } },
    cars: city.autos.map((a) => Object.assign(a, { hp: 420 })),
    szenen: (l) => szenen.push(...l), addBox: (b) => sperren.push(b),
    enemies: () => gegner, on() {}, toast() {}, give() {},
    spawnEnemy(o) { const e = { ...o, platz: o.area?.[0] }; gegner.push(e); return e },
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
  return ausWelt(city, ZEITEN[SPIEL.world.zeit].light, { sperren, szenen, gegner, start, ziele, def: m1, zeit: SPIEL.world.zeit })
}

/** Einen Einsatz ohne Spieler durchspielen: Aufbau, dann jede Phase mit ihren Zeitgebern. So stehen alle Trupps in der Liste,
 *  auch Wellen und Jäger. Gruppe = Tag der Mission, sonst der Truppname, sonst das Ziel, bei dem sie kommen. */
function einsatz(spiel, def) {
  neueAufnahme()
  const spec = missionSpec(spiel, { mission: def }), W = spec.world, city = viertel({ tier: 'high', ...W.viertel })
  const sperren = [], szenen = [], gegner = [], orte = {}, dinge = [], schritte = [], platz = platzWaehler()
  let start = null, phase = def.ziele[0].id, warten = [], lebende = []
  const alsPunkt = (p) => Array.isArray(p) ? { x: p[0], y: p.length > 2 ? p[1] : undefined, z: p[p.length - 1] } : { x: p.x, y: p.y, z: p.z }
  const g = {
    THREE, city, houses: city.haeuser, bounds: city.bounds, rnd: seeded(4), spec, time: 0, ziel: null, ergebnis: null,
    hud: {}, sfx: {}, fx: {}, player: { pos: { x: 0, y: 0, z: 0 }, alive: true },
    cars: city.autos.map((a) => Object.assign(a, { hp: 420, state: a.wrack ? 'wrack' : 'heil' })),
    szenen: (l) => szenen.push(...l), enemies: () => lebende, toast() {}, give() {}, sprenge() {},
    addBox: (b) => (b.form ? sperren.push(b) : dinge.push({ art: b.mat === 'pickup' ? 'munition' : 'kiste', x: b.x, y: 0, z: b.z, yaw: b.yaw || 0 })),
    add: (o, p) => { dinge.push({ art: o.name, x: p.x, y: p.y || 0, z: p.z, yaw: p.yaw || 0 }); return o },
    on: (name, f) => { if (name === 'step') schritte.push(f) },
    spawnEnemy(o) {
      const w = alsPunkt(o.pos || platz(o.area))
      const e = { ...o, pos: { ...w, y: w.y ?? 0 }, drin: w.y != null && city.haeuser.some((h) => imHaus(h, w)), alive: true, tags: new Set(), tag: o.trupp || phase, art: { name: o.typ } }
      if (o.begleiter) return e // die Geisel steht unter orte
      gegner.push(e); lebende.push(e)
      return e
    },
  }
  const M = {
    ort(id, p, r = 2) { const q = alsPunkt(p); orte[id] = { ...q, r }; return orte[id] },
    start: (p) => { start = p }, ring() {}, funk() {}, erfuelle() {}, scheitere() {}, fortgesetzt: false, stufe: { anzahl: 1 },
    nach: (sek, f) => warten.push({ t: sek, f }), lebend: (tag) => lebende.filter((e) => e.tags.has(tag)).length,
    trupp: (n, f) => Array.from({ length: Math.max(1, Math.round(n)) }, (_, i) => f(i, Math.max(1, Math.round(n)))),
    tag(e, tag) { if (e) { e.tag = tag; e.tags.add(tag) } return e },
    geisel: (id) => g.spawnEnemy({ pos: [orte[id].x, orte[id].y, orte[id].z], begleiter: true, typ: 'geisel' }),
  }
  const laufe = (sek) => {
    for (let t = 0; t < sek; t += 0.5) {
      g.time += 0.5
      for (const w of warten) w.t -= 0.5
      const dran = warten.filter((w) => w.t <= 0)
      warten = warten.filter((w) => w.t > 0)
      for (const w of dran) w.f()
      for (const f of schritte) f(0.5)
      if (t % 8 > 7) lebende = [] // Nachrücker brauchen Platz: Wer 8 s steht, zählt nicht mehr
    }
  }
  def.aufbau(g, M)
  g.player.pos = { x: start.x, y: 0, z: start.z }
  // Der Prüflauf darf die festgelegten Wagen nicht verändern: den Stand der Autos jetzt merken
  const parallel = def.ziele.filter((z, i) => i === 0 || z.parallel)
  for (const z of parallel) { phase = z.id; def.phase?.[z.id]?.(g, M) }
  phase = parallel.find((z) => z.id !== 'combo')?.id || phase
  const dauer = (z) => z.typ === 'halten' ? z.dauer + 20 : Math.min(z.frist || 40, 60)
  laufe(Math.max(...parallel.map(dauer)))
  for (const z of def.ziele.filter((q) => !parallel.includes(q))) {
    phase = z.id
    lebende = []
    const o = orte[z.ort]
    def.phase?.[z.id]?.(g, M)
    laufe(dauer(z))
    if (o) g.player.pos = { x: o.x, y: o.y || 0, z: o.z }
  }
  const zt = ZEITEN[W.zeit], licht = { ...zt.light, ...W.light }
  const d = ausWelt(city, licht, { sperren, szenen, gegner, start, ziele: Object.fromEntries(Object.entries(orte).map(([id, o]) => [id, { p: [o.x, o.z, o.y ?? 0], r: o.r }])), def, zeit: W.zeit, innen: true })
  const { hinweis, mission, grenze, bordstein, zeit, sonne, ...rest } = d
  return {
    hinweis, mission, grenze, bordstein, zeit, sonne,
    wetter: { nass: W.nass || 0, nebel: licht.fog || 1, dunst: hex(licht.dunst ?? 0x888888), sonnenstaerke: licht.intensity, belichtung: licht.exposure || 1, nacht: zt.nacht },
    stadtteil: { seed: W.viertel.seed, krieg: W.viertel.krieg || 0 },
    ...rest,
    orte: Object.fromEntries(Object.entries(orte).map(([id, o]) => [id, { p: ort(o.x, o.z, o.y ?? 0), r: m(o.r), yaw: 0 }])),
    dinge: dinge.map((q) => ({ art: q.art, ort: ort(q.x, q.z, q.y), yaw: yawFigur(q.yaw) })),
  }
}
function imHaus(h, p) {
  const dx = p.x - h.group.position.x, dz = p.z - h.group.position.z, c = Math.cos(h.group.rotation.y), s = Math.sin(h.group.rotation.y)
  return Math.abs(dx * c - dz * s) < h.plan.w / 2 && Math.abs(dx * s + dz * c) < h.plan.d / 2
}

const HK = [m1, m2, m3, m4, m5, m6], SR = [s1, s2, s3]
const missionen = (liste) => liste.map((q) => ({ id: q.id, name: q.name, ort: q.ort, text: q.text, epilog: q.epilog, par: q.par, schaltetFrei: q.schaltetFrei, welt: q.patch?.world || {}, ziele: q.ziele }))

export default () => ({
  'strasse-m1.json': strasse(),
  'waffen.json': tabelle(Object.fromEntries(Object.entries(WEAPONS).map(([id, w]) => [id, { ...w, ...SPIEL.weapons[id] }]))),
  'aufsaetze.json': tabelle(ATTACHMENTS),
  'gegner.json': { basis: SPIEL.enemies, typen: tabelle(TYPEN), schwierigkeit: tabelle(SCHWIERIGKEIT) },
  'spieler.json': { ...SPIEL.player, loadout: SPIEL.loadout },
  'missionen.json': missionen(HK),
  ...Object.fromEntries(HK.slice(1).map((q) => [`strasse-${q.id}.json`, einsatz(SPIEL, q)])),
  // Straßenrausch: nur die Schauplätze, seine Werte schreibt export-strassenrausch.mjs
  ...Object.fromEntries(SR.map((q) => [`strasse-${q.id}.json`, einsatz(RAUSCH, q)])),
})
