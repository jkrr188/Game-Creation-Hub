// Bau-Kit: Räume einrichten. Möbel werden an freie Wandstücke gestellt (keine Türen, Durchgänge oder Fenster
// darüber), Türbereiche bleiben frei. Jedes Möbel bekommt einen Kollisionskasten.
import * as M from './moebel.js'
import { seeded } from './geo.js'
import { H, DECKE } from './plan.js'

const SIDES = ['n', 's', 'w', 'o']
const OPP = { n: 's', s: 'n', w: 'o', o: 'w' }

/** Öffnungen auf den vier Seiten eines Raums (u = Lage entlang der Wand im Möbel-Rahmen). */
function sideOpenings(P, room) {
  const cx = (room.x0 + room.x1) / 2, cz = (room.z0 + room.z1) / 2, out = { n: [], s: [], w: [], o: [] }
  for (const wl of P.walls) {
    if (wl.etage !== room.etage) continue
    const h = wl.t / 2
    for (const op of wl.openings) {
      if (wl.axis === 'x') {
        if (op.at < room.x0 - 0.01 || op.at > room.x1 + 0.01) continue
        if (Math.abs(wl.c + h - room.z0) < 0.02) out.n.push({ ...op, u: op.at - cx })
        if (Math.abs(wl.c - h - room.z1) < 0.02) out.s.push({ ...op, u: cx - op.at })
      } else {
        if (op.at < room.z0 - 0.01 || op.at > room.z1 + 0.01) continue
        if (Math.abs(wl.c + h - room.x0) < 0.02) out.w.push({ ...op, u: cz - op.at })
        if (Math.abs(wl.c - h - room.x1) < 0.02) out.o.push({ ...op, u: op.at - cz })
      }
    }
  }
  // Offene Grenze Flur ↔ Treppenhaus = ganze Seite frei halten
  if (P.stair) {
    const full = len => ({ at: 0, u: 0, w: len + 1, y0: 0, y1: 3, kind: 'offen' })
    if (room.name === 'Flur') out.n.push(full(room.x1 - room.x0))
    if (room.name === 'Treppenhaus') out.s.push(full(room.x1 - room.x0))
  }
  return out
}
const isDoor = op => op.kind !== 'fenster' || op.tuer

export class Einrichter {
  constructor({ P, room, I, cs, seed = 1, rect }) {
    Object.assign(this, { P, room, I, cs })
    this.r = seeded(seed)
    this.fl = room.etage * H
    this.cx = (room.x0 + room.x1) / 2; this.cz = (room.z0 + room.z1) / 2
    this.ops = sideOpenings(P, room)
    this.rects = []
    this.lights = []
    // Türbereiche freihalten
    for (const s of SIDES) for (const op of this.ops[s]) if (isDoor(op)) this.rects.push(this.rectFor(s, op.u, op.w + 0.3, op.kind === 'offen' ? 1.3 : 1.0))
    if (rect) this.rects.push(rect)
  }
  len(s) { return s === 'n' || s === 's' ? this.room.x1 - this.room.x0 : this.room.z1 - this.room.z0 }
  frame(s, u) {
    const { room, cx, cz } = this
    if (s === 'n') return [cx + u, room.z0, 0]
    if (s === 's') return [cx - u, room.z1, Math.PI]
    if (s === 'w') return [room.x0, cz - u, Math.PI / 2]
    return [room.x1, cz + u, -Math.PI / 2]
  }
  rectFor(s, u, w, d) {
    const { room, cx, cz } = this
    if (s === 'n') return [cx + u - w / 2, room.z0, cx + u + w / 2, room.z0 + d]
    if (s === 's') return [cx - u - w / 2, room.z1 - d, cx - u + w / 2, room.z1]
    if (s === 'w') return [room.x0, cz - u - w / 2, room.x0 + d, cz - u + w / 2]
    return [room.x1 - d, cz + u - w / 2, room.x1, cz + u + w / 2]
  }
  free(rc, pad = 0.01) {
    const { room } = this
    if (rc[0] < room.x0 - 0.001 || rc[2] > room.x1 + 0.001 || rc[1] < room.z0 - 0.001 || rc[3] > room.z1 + 0.001) return false
    return !this.rects.some(q => rc[0] < q[2] - pad && rc[2] > q[0] + pad && rc[1] < q[3] - pad && rc[3] > q[1] + pad)
  }
  /** Wandmöbel: Seite s, Breite w, Tiefe d, Höhe h; draw(b) zeichnet lokal (Rückseite z = 0). */
  place(s, w, d, h, draw, { pref = 'mitte', collide = true, reserve = 0 } = {}) {
    const L = this.len(s); if (w > L - 0.04) return null
    const lo = -L / 2 + w / 2 + 0.02, hi = L / 2 - w / 2 - 0.02
    const start = pref === 'links' ? lo : pref === 'rechts' ? hi : typeof pref === 'number' ? Math.max(lo, Math.min(hi, pref)) : 0
    const cands = []
    for (let k = 0; k <= Math.ceil((hi - lo) / 0.05) + 1; k++) for (const sg of k ? [1, -1] : [1]) { const u = start + sg * k * 0.05; if (u >= lo - 1e-6 && u <= hi + 1e-6) cands.push(u) }
    for (const u of cands) {
      const rc = this.rectFor(s, u, w, d + reserve)
      if (!this.free(rc)) continue
      if (this.ops[s].some(op => u - w / 2 < op.u + op.w / 2 + 0.08 && u + w / 2 > op.u - op.w / 2 - 0.08 && (isDoor(op) || h > op.y0 - 0.03))) continue
      this.rects.push(rc)
      const [x, z, yaw] = this.frame(s, u)
      this.I.at(x, this.fl, z, yaw, draw)
      if (collide) { const c = this.rectFor(s, u, w, d); this.cs.box([(c[0] + c[2]) / 2, this.fl + h / 2, (c[1] + c[3]) / 2], [c[2] - c[0], h, c[3] - c[1]], 0, 'moebel') }
      return { s, u, rect: rc }
    }
    return null
  }
  /** Frei stehend: Mitte (x, z), Größe w × d (nach Drehung), Drehung yaw. */
  placeAt(x, z, w, d, h, yaw, draw, { collide = true, search = 1.2, reg = true } = {}) {
    for (let rr = 0; rr <= search; rr += 0.1) for (let a = 0; a < (rr ? 8 : 1); a++) {
      const px = x + Math.cos(a * Math.PI / 4) * rr, pz = z + Math.sin(a * Math.PI / 4) * rr
      const rc = [px - w / 2, pz - d / 2, px + w / 2, pz + d / 2]
      if (!this.free(rc, 0.02)) continue
      if (reg) this.rects.push(rc)
      this.I.at(px, this.fl, pz, yaw, draw)
      if (collide) this.cs.box([px, this.fl + h / 2, pz], [w, h, d], 0, 'moebel')
      return { x: px, z: pz, rect: rc }
    }
    return null
  }
  /** Bild über einem Möbel / an freier Wand (ohne Fenster dort). */
  picture(s, u, w = 0.8, h = 0.6, y = 1.6) {
    if (this.ops[s].some(op => u - w / 2 < op.u + op.w / 2 + 0.05 && u + w / 2 > op.u - op.w / 2 - 0.05 && op.y1 > y - h / 2)) return
    const [x, z, yaw] = this.frame(s, u)
    this.I.at(x, this.fl, z, yaw, b => M.bild(b, { w, h, y, art: this.r.int(0, 3), rahmen: this.r.pick(['lack_schwarz', 'holz_dunkel', 'lack_weiss']) }))
  }
  lamp(art, x = this.cx, z = this.cz, intensity = 1) {
    this.I.at(x, this.fl, z, 0, b => M.deckenlampe(b, { h: H - DECKE, art }))
    this.lights.push({ pos: [x, this.fl + (art === 0 ? 1.95 : 2.45), z], color: 0xffdcb0, intensity, distance: 7, room: this.room.name })
  }
  /** Sockelleisten und Heizkörper unter Fenstern */
  basics() {
    const { room, I, fl } = this
    const bad = room.name === 'Bad'
    for (const s of SIDES) {
      const L = this.len(s), cuts = this.ops[s].filter(isDoor).map(op => [op.u - op.w / 2, op.u + op.w / 2]).sort((a, b) => a[0] - b[0])
      if (!bad) {
        let a = -L / 2
        for (const [c0, c1] of [...cuts, [L / 2, L / 2]]) {
          const b0 = a, b1 = Math.min(c0, L / 2)
          if (b1 - b0 > 0.05) { const [x, z, yaw] = this.frame(s, (b0 + b1) / 2); I.at(x, fl, z, yaw, b => b.box('sockelleiste', [0, 0.035, 0.007], [b1 - b0, 0.07, 0.014])) }
          a = Math.max(a, c1)
        }
      }
      if (room.name !== 'Flur' && room.name !== 'Treppenhaus') for (const op of this.ops[s]) if (op.kind === 'fenster' && !op.tuer && op.y0 >= 0.8) {
        const w = Math.min(1.0, op.w)
        this.place(s, w + 0.1, 0.12, op.y0 - 0.1, b => M.heizkoerper(b, { w, h: Math.min(0.55, op.y0 - 0.3) }), { pref: op.u, collide: false })
      }
    }
  }
  /** Vorhänge an Fenstern (Wohn-/Schlafräume) */
  curtains() {
    const { I, fl } = this
    for (const s of SIDES) for (const op of this.ops[s]) if (op.kind === 'fenster') {
      const [x, z, yaw] = this.frame(s, op.u)
      I.at(x, fl, z, yaw, b => {
        b.box('metall_schwarz', [0, op.y1 + 0.12, 0.1], [op.w + 0.7, 0.025, 0.025])
        for (const sx of [-1, 1]) b.box('vorhang', [sx * (op.w / 2 + 0.2), (op.y1 + 0.1 + 0.02) / 2, 0.11], [0.32, op.y1 + 0.1 - 0.02, 0.05])
      })
    }
  }
  spawn() {
    const { room } = this
    for (let k = 0; k < 60; k++) {
      const t = k / 60, x = room.x0 + 0.5 + (room.x1 - room.x0 - 1) * ((k * 0.618) % 1), z = room.z0 + 0.5 + (room.z1 - room.z0 - 1) * ((k === 0 ? 0.5 : (k * 0.382 + t) % 1))
      const px = k === 0 ? this.cx : x, pz = k === 0 ? this.cz : z
      if (this.free([px - 0.35, pz - 0.35, px + 0.35, pz + 0.35], 0)) return [px, this.fl + 0.05, pz]
    }
    return [this.cx, this.fl + 0.05, this.cz]
  }
}

const bySize = (E, sides) => [...sides].sort((a, b) => E.len(b) - E.len(a))

/** Raum nach Typ einrichten. Gibt { lights, spawn } zurück. */
export function einrichten(E) {
  const { room, r } = E
  E.basics()
  const area = (room.x1 - room.x0) * (room.z1 - room.z0)
  const T = room.name
  if (T === 'Wohnzimmer') {
    E.curtains()
    let sofaAt = null
    for (const s of bySize(E, SIDES)) { const w = Math.min(2.4, E.len(s) - 1.4); if (w < 1.6) continue; sofaAt = E.place(s, w, 0.95, 0.88, b => M.sofa(b, { w, stoff: r.pick(['stoff_grau', 'stoff_blau', 'stoff_beige', 'stoff_gruen']), kissen: r.pick(['stoff_beige', 'stoff_rot', 'stoff_grau']), seed: r.int(1, 99) })); if (sofaAt) { sofaAt.w = w; break } }
    if (sofaAt) {
      const o = OPP[sofaAt.s]
      const tv = E.place(o, 1.8, 0.45, 1.4, b => M.tvboard(b, { w: 1.8, seed: r.int(1, 99) }), { pref: -sofaAt.u })
      // Couchtisch + Teppich zwischen Sofa und TV
      const [fx, fz, yaw] = E.frame(sofaAt.s, sofaAt.u), dx = Math.sin(yaw), dz = Math.cos(yaw)
      const tx = fx + dx * 1.45, tz = fz + dz * 1.45, rot = Math.abs(dx) > 0.5
      E.I.at(tx, E.fl, tz, yaw, b => M.teppich(b, { w: Math.min(2.6, sofaAt.w + 0.4), d: 1.9, farbe: r.pick(['teppich_beige', 'teppich_rot', 'teppich_blau']) }))
      E.placeAt(tx, tz, rot ? 0.6 : 1.1, rot ? 1.1 : 0.6, 0.45, yaw, b => M.couchtisch(b, { seed: r.int(1, 99) }), { search: 0.3 })
      E.place(sofaAt.s, 0.45, 0.45, 1.6, b => M.stehlampe(b), { pref: sofaAt.u + sofaAt.w / 2 + 0.3, collide: false })
      E.picture(sofaAt.s, sofaAt.u, 1.0, 0.7, 1.55)
      // Sessel seitlich, zum Tisch gedreht
      const sg = r() < 0.5 ? 1 : -1, off = sofaAt.w / 2 + 0.55, sx = tx + dz * off * sg, sz = tz - dx * off * sg
      if (r() < 0.75) E.placeAt(sx, sz, 0.9, 0.9, 0.9, yaw - sg * Math.PI / 2, b => b.at(0, 0, -0.42, 0, () => M.sessel(b, { stoff: r.pick(['stoff_blau', 'leder', 'stoff_beige']) })), { search: 0.4 })
      void tv
    }
    for (let i = 0; i < 2; i++) { const s = r.pick(SIDES); E.place(s, 0.92, 0.33, 2.0, b => M.regal(b, { w: 0.9, seed: r.int(1, 99), holz: r.pick(['holz_hell', 'holz_mittel', 'lack_weiss']) }), { pref: r.pick(['links', 'rechts']) }) }
    if (area > 21) E.placeAt(E.cx + (r() - 0.5), E.cz + (r() - 0.5), 1.8, 1.8, 0.8, r() < 0.5 ? 0 : Math.PI / 2, b => M.esstisch(b, { seed: r.int(1, 99) }), { search: 1.6 })
    E.place(r.pick(SIDES), 0.45, 0.45, 1.2, b => M.pflanze(b, { seed: r.int(1, 99) }), { pref: r.pick(['links', 'rechts']) })
    E.place(r.pick(SIDES), 0.45, 0.45, 1.2, b => M.pflanze(b, { h: 0.8, seed: r.int(1, 99) }), { pref: r.pick(['links', 'rechts']) })
    E.lamp(0, E.cx, E.cz, 1.2)
  } else if (T === 'Küche') {
    let k = null
    for (const s of bySize(E, SIDES)) { const w = Math.min(3.6, E.len(s) - 0.15); if (w < 1.8) continue; k = E.place(s, w, 0.64, 2.2, b => M.kueche(b, { w, front: r.pick(['lack_weiss', 'lack_anthrazit', 'lack_salbei', 'holz_hell']), platte: r.pick(['arbeitsplatte', 'marmor', 'eiche']), seed: r.int(1, 99) }), { pref: 'links' }); if (k) break }
    if (!k) for (const s of bySize(E, SIDES)) { const w = Math.min(3.0, E.len(s) - 0.15); if (w < 1.6) continue; if (E.place(s, w, 0.64, 0.95, b => M.kueche(b, { w, ober: false, kuehl: false, seed: r.int(1, 99) }), { pref: 'links' })) break }
    E.placeAt(E.cx, E.cz + 0.2, 1.3, 1.3, 0.8, 0, b => M.esstisch(b, { w: 1.1, d: 0.75, stuehle: 2 + r.int(0, 1) * 2, seed: r.int(1, 99) }), { search: 1.4 })
    E.place(r.pick(SIDES), 0.4, 0.4, 0.7, b => { M.box(b, 'lack_anthrazit', 0, 0, 0.2, 0.32, 0.65, 0.32); M.box(b, 'metall', 0, 0.65, 0.2, 0.33, 0.03, 0.33) }, { pref: 'rechts' })
    E.lamp(1)
  } else if (T === 'Bad') {
    for (const s of bySize(E, SIDES)) if (E.place(s, 1.72, 0.76, 0.62, b => M.badewanne(b), { pref: 'links' })) break
    for (const s of SIDES) if (E.place(s, 1.3, 0.52, 2.0, b => b.at(-0.22, 0, 0, 0, () => M.waschtisch(b)), { pref: 'mitte' })) break
    for (const s of SIDES) if (E.place(s, 0.5, 0.68, 1.02, b => M.toilette(b), { pref: 'rechts' })) break
    if (r() < 0.6) E.place(r.pick(SIDES), 0.62, 0.62, 0.86, b => M.waschmaschine(b))
    E.lamp(1, E.cx, E.cz, 0.8)
  } else if (T === 'Schlafzimmer' || T === 'Kinderzimmer') {
    E.curtains()
    const kid = T === 'Kinderzimmer', bw = kid ? 0.9 : 1.8, tot = kid ? bw + 0.6 : bw + 1.06
    let bed = null
    for (const s of bySize(E, SIDES)) { bed = E.place(s, tot, 2.15, 1.1, b => {
      b.at(kid ? -0.27 : 0, 0, 0, 0, () => M.bett(b, { w: bw, decke: r.pick(['decke_bett', 'stoff_beige', 'stoff_gruen', 'bettwaesche']), kopf: r.pick(['stoff_grau', 'stoff_blau', 'holz_dunkel']), seed: r.int(1, 99) }))
      for (const sx of kid ? [1] : [-1, 1]) b.at(sx * (bw / 2 + 0.29) + (kid ? -0.27 : 0), 0, 0, 0, () => M.nachttisch(b, { seed: r.int(1, 99) }))
    }, { pref: 'mitte' }); if (bed) break }
    if (bed) { E.picture(bed.s, bed.u, kid ? 0.6 : 1.1, kid ? 0.5 : 0.7, 1.65); const [x, z, yaw] = E.frame(bed.s, bed.u), dx = Math.sin(yaw), dz = Math.cos(yaw); E.I.at(x + dx * 1.3 + dz * (bw / 2 + 0.5), E.fl, z + dz * 1.3 - dx * (bw / 2 + 0.5), yaw + Math.PI / 2, b => M.teppich(b, { w: 1.6, d: 0.8, farbe: kid ? 'teppich_blau' : 'teppich_beige' })) }
    for (const s of bySize(E, SIDES)) { const w = kid ? 1.2 : Math.min(2.0, E.len(s) - 1.2); if (w < 1.0) continue; if (E.place(s, w, 0.62, 2.2, b => M.kleiderschrank(b, { w, farbe: r.pick(['lack_weiss', 'holz_mittel', 'holz_hell']) }), { pref: r.pick(['links', 'rechts']) })) break }
    if (kid) {
      for (const s of SIDES) if (E.place(s, 1.2, 0.7, 1.2, b => M.schreibtisch(b, { w: 1.2, seed: r.int(1, 99) }), { reserve: 0.6 })) break
      E.place(r.pick(SIDES), 0.75, 0.45, 0.6, b => M.spielkiste(b, { seed: r.int(1, 99) }))
      E.place(r.pick(SIDES), 0.82, 0.33, 1.6, b => M.regal(b, { w: 0.8, h: 1.6, seed: r.int(1, 99), holz: 'lack_weiss' }))
    } else {
      E.place(r.pick(SIDES), 1.2, 0.46, 0.95, b => M.kommode(b, { seed: r.int(1, 99) }))
      E.place(r.pick(SIDES), 0.45, 0.45, 1.2, b => M.pflanze(b, { seed: r.int(1, 99) }), { pref: 'rechts' })
      const ss = E.place(r.pick(SIDES), 0.9, 0.85, 0.9, b => M.sessel(b, { stoff: r.pick(['stoff_beige', 'stoff_gruen', 'stoff_blau']) }), { pref: r.pick(['links', 'rechts']) })
      if (ss) E.place(ss.s, 0.45, 0.45, 1.6, b => M.stehlampe(b), { pref: ss.u + 0.7, collide: false })
    }
    E.lamp(kid ? 1 : 2)
  } else if (T === 'Arbeitszimmer') {
    E.curtains()
    for (const s of bySize(E, SIDES)) if (E.place(s, 1.4, 0.7, 1.2, b => M.schreibtisch(b, { seed: r.int(1, 99) }), { reserve: 0.6 })) break
    for (let i = 0; i < 3; i++) E.place(r.pick(SIDES), 0.92, 0.33, 2.0, b => M.regal(b, { w: 0.9, seed: r.int(1, 99), holz: r.pick(['holz_dunkel', 'holz_mittel']) }), { pref: r.pick(['links', 'rechts', 'mitte']) })
    E.I.at(E.cx, E.fl, E.cz, r() < 0.5 ? 0 : Math.PI / 2, b => M.teppich(b, { w: Math.min(2.4, (room.x1 - room.x0) - 1.6), d: Math.min(1.7, (room.z1 - room.z0) - 1.6), farbe: r.pick(['teppich_rot', 'teppich_blau', 'teppich_beige']) }))
    const ss = E.place(r.pick(SIDES), 0.9, 0.85, 0.9, b => M.sessel(b, { stoff: 'leder' }), { pref: 'rechts' })
    if (ss) E.place(ss.s, 0.45, 0.45, 1.6, b => M.stehlampe(b), { pref: ss.u + 0.7, collide: false })
    E.place(r.pick(SIDES), 1.2, 0.46, 0.95, b => M.kommode(b, { seed: r.int(1, 99), farbe: 'nussbaum' }))
    E.place(r.pick(SIDES), 0.45, 0.45, 1.2, b => M.pflanze(b, { seed: r.int(1, 99) }))
    E.place(r.pick(SIDES), 0.45, 0.45, 1.2, b => M.pflanze(b, { h: 0.8, seed: r.int(1, 99) }), { pref: 'links' })
    for (const s of SIDES) E.picture(s, (r() - 0.5) * 0.6, 0.7, 0.5, 1.6)
    E.lamp(2)
  } else if (T === 'Abstellraum') {
    for (let i = 0; i < 3; i++) E.place(r.pick(SIDES), 1.02, 0.46, 1.95, b => M.regalMetall(b, { seed: r.int(1, 99) }), { pref: r.pick(['links', 'rechts']) })
    for (let i = 0; i < 2; i++) E.place(r.pick(SIDES), 0.7, 0.7, 1.3, b => M.kartons(b, { seed: r.int(1, 99) }))
    E.lamp(1, E.cx, E.cz, 0.6)
  } else if (T === 'Flur') {
    const haustuer = E.ops.s.find(op => op.kind === 'haustuer')
    for (const s of ['w', 'o']) if (E.place(s, 1.0, 0.62, 1.8, b => M.garderobe(b, { seed: r.int(1, 99) }), { pref: haustuer ? 'links' : 'mitte' })) break
    const len = room.z1 - room.z0
    E.I.at(E.cx, E.fl, (room.z0 + room.z1) / 2 + 0.4, Math.PI / 2, b => M.teppich(b, { w: Math.max(1.2, len - 2.4), d: 0.8, farbe: 'teppich_rot' }))
    E.picture(r.pick(['w', 'o']), 0, 0.6, 0.8, 1.6)
    E.lamp(1, E.cx, room.z0 + len * 0.62, 0.9)
  } else if (T === 'Treppenhaus') {
    E.lights.push({ pos: [E.cx, E.fl + 2.4, (room.z0 + room.z1) / 2], color: 0xffe6c8, intensity: 0.6, distance: 6, room: T })
  }
  return { lights: E.lights, spawn: E.spawn() }
}
