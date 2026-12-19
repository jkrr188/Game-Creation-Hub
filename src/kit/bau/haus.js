// Bau-Kit: begehbares Haus (Grundriss → Wände mit Öffnungen, Böden/Decken, Treppe, Fenster, Türen, Dach, Möbel).
// Ergebnis: { group, colliders, spawns, doors, lights, update(dt, spielerPos), plan, stats }.
// Haus lokal: Mitte (0,0), Boden EG bei y = 0, vorne (Straße, Haustür) = +z. Platzierung über opts.x/y/z/yaw.
// Draw-Calls: Außenhülle = 1 Mesh je Material (oder in eine fremde Sammel-Geometrie opts.aussen, z. B. vom Viertel),
// Innenleben = 1 Mesh je Material und wird ab ~40 m ausgeblendet (dann dunkle Scheiben hinter dem Glas).
import * as THREE from 'three/webgpu'
import { Batch, Colliders, seeded } from './geo.js'
import { grundriss, H, DECKE, AW, IW, TREPPE } from './plan.js'
import { Einrichter, einrichten } from './einrichten.js'
import { bauMesh } from './mats.js'
import { batchGroup } from './moebel.js'
import { PREFS } from '../prefs.js'

export const FASSADEN = ['putz_weiss', 'putz_creme', 'putz_ocker', 'putz_grau', 'putz_rosa', 'putz_salbei', 'putz_blau', 'putz_alt', 'ziegel_rot', 'ziegel_hell', 'ziegel_dunkel', 'beton', 'betonstein', 'holz_fassade']
const ROOM_WALL = 'wand_weiss'

/** Wand → Stücke ohne Öffnungen: [a0, a1, y0, y1] (y relativ zum Geschossboden), dazu die Öffnungen selbst. */
export function wallPieces(wl, top, cuts = []) {
  const ops = [...wl.openings].sort((a, b) => a.at - b.at)
  const out = []
  let a = wl.a0
  const solid = (a0, a1) => {
    if (a1 - a0 < 0.005) return
    const cs = cuts.filter(c => c > a0 + 0.01 && c < a1 - 0.01).sort((p, q) => p - q)
    let s = a0
    for (const c of [...cs, a1]) { out.push([s, c, 0, top]); s = c }
  }
  for (const op of ops) {
    const o0 = op.at - op.w / 2, o1 = op.at + op.w / 2
    solid(a, o0)
    if (op.y0 > 0.005) out.push([o0, o1, 0, op.y0, op])
    if (op.y1 < top - 0.005) out.push([o0, o1, op.y1, top, op])
    a = o1
  }
  solid(a, wl.a1)
  return out
}

// Außen-Seite einer Außenwand → Kasten-Seite
const OUT_FACE = { vorne: 'pz', hinten: 'nz', links: 'nx', rechts: 'px' }
const IN_FACE = { pz: 'nz', nz: 'pz', px: 'nx', nx: 'px' }

/**
 * Begehbares Haus.
 * opts: seed, etagen (1–3), w, d (Außenmaße m), fassade (Bau-Material), dach 'sattel'|'flach', rahmen, tier,
 *       x, y, z, yaw (rad), sockel (EG-Boden über y, Standard 0.12 m), moebel (true), tueren 'auto'|'taste', lichter (echte Punktlichter, Standard: Hoch/Ultra 3),
 *       seiten (Fenster in Seitenwänden, false für Reihenhäuser), lod (m, Innenleben ausblenden), aussen (fremde Batch).
 */
export function haus(opts = {}) {
  const seed = opts.seed ?? 1, r = seeded(seed * 13 + 5)
  const tier = opts.tier || 'medium'
  const P = grundriss({ w: opts.w ?? r.range(10, 12.5), d: opts.d ?? r.range(9.5, 11.5), etagen: opts.etagen ?? r.int(1, 3), seed, seiten: opts.seiten ?? true })
  const fass = opts.fassade || r.pick(P.etagen > 2 ? FASSADEN.filter(f => f !== 'holz_fassade') : FASSADEN) // Holz nur bis 2 Geschosse
  const dach = opts.dach || (r.chance(0.6) ? 'sattel' : 'flach')
  const rahmen = opts.rahmen || (r.chance(0.6) ? 'rahmen_weiss' : 'rahmen_anthrazit')
  const X = opts.x || 0, Y = (opts.y || 0) + (opts.sockel ?? 0.12), Z = opts.z || 0, YAW = opts.yaw || 0 // EG-Boden eine Stufe über dem Gelände
  const lod = opts.lod ?? 40
  const top = P.etagen * H
  const group = new THREE.Group(); group.name = 'haus'
  group.position.set(X, Y, Z); group.rotation.y = YAW
  const M = new THREE.Matrix4().makeRotationY(YAW).setPosition(X, Y, Z)
  const ownExt = !opts.aussen
  const A = opts.aussen || new Batch()            // Außenhülle
  if (!ownExt) A.push(M)
  const I = new Batch()                           // Innenleben (Wände innen, Böden, Treppe, Möbel)
  const F = new Batch()                           // Fern-Ersatz: dunkle Scheiben hinter dem Glas
  const cs = new Colliders(X, Y, Z, YAW)
  const roomAt = P.roomAt
  const doors = [], _lm = new THREE.Matrix4(), _c = new THREE.Vector3(), _inv = new THREE.Matrix4().copy(M).invert(), _p = new THREE.Vector3()

  // ---------- Böden und Decken ----------
  for (const room of P.rooms) {
    const fl = room.etage * H, w = room.x1 - room.x0, d = room.z1 - room.z0, cx = (room.x0 + room.x1) / 2, cz = (room.z0 + room.z1) / 2
    const below = room.etage > 0 ? roomAt(room.etage - 1, cx, cz) : null
    if (!(room.name === 'Treppenhaus' && room.etage > 0)) {
      const th = room.etage === 0 ? 0.3 : DECKE
      I.box({ py: room.boden, ny: below ? 'decke' : null }, [cx, fl - th / 2, cz], [w + 0.02, th, d + 0.02])
      cs.box([cx, fl - th / 2, cz], [w + IW, th, d + IW], 0, 'boden')
    }
    if (room.etage === P.etagen - 1) I.box({ ny: 'decke' }, [cx, top - DECKE / 2, cz], [w + 0.02, DECKE, d + 0.02])
  }
  // Decke über den Wänden (oben) und Bodenplatte unter den Wänden
  cs.box([0, top - DECKE / 2, 0], [P.w - 2 * AW, DECKE, P.d - 2 * AW], 0, 'decke')

  // ---------- Wände ----------
  for (const wl of P.walls) {
    const fl = wl.etage * H, cuts = []
    for (const q of P.rooms) if (q.etage === wl.etage) { if (wl.axis === 'x') cuts.push(q.x0 - IW / 2, q.x1 + IW / 2); else cuts.push(q.z0 - IW / 2, q.z1 + IW / 2) }
    for (const [a0, a1, y0, y1, op] of wallPieces(wl, H, cuts)) {
      const am = (a0 + a1) / 2, len = a1 - a0, hh = y1 - y0
      const c = wl.axis === 'x' ? [am, fl + (y0 + y1) / 2, wl.c] : [wl.c, fl + (y0 + y1) / 2, am]
      const s = wl.axis === 'x' ? [len, hh, wl.t] : [wl.t, hh, len]
      const side = (sg) => { // Raum auf der Seite sg (+1/-1 der Normalen)
        const off = wl.t / 2 + 0.05
        const q = wl.axis === 'x' ? roomAt(wl.etage, am, wl.c + sg * off) : roomAt(wl.etage, wl.c + sg * off, am)
        return q ? q.wand : ROOM_WALL
      }
      if (wl.aussen) {
        const of = OUT_FACE[wl.seite], inf = IN_FACE[of]
        const ext = { px: fass, nx: fass, pz: fass, nz: fass, py: fass, ny: fass }
        ext[inf] = null
        const corner = a0 <= -P.w / 2 + 0.01 || a1 >= P.w / 2 - 0.01
        if (wl.axis === 'x') { if (!op && !corner) { ext.px = null; ext.nx = null } } else if (!op) { ext.pz = null; ext.nz = null }
        if (!op) { ext.py = wl.etage === P.etagen - 1 && y1 >= H - 0.01 ? fass : null; ext.ny = null } else { ext.py = null; ext.ny = null }
        A.box(ext, c, s)
        I.box({ [inf]: side(inf === 'pz' || inf === 'px' ? 1 : -1) }, c, s)
      } else {
        const m = wl.axis === 'x' ? { pz: side(1), nz: side(-1) } : { px: side(1), nx: side(-1) }
        const rev = side(1)
        if (op) { m.py = rev; m.ny = rev } else if (wl.axis === 'x') { m.px = rev; m.nx = rev } else { m.pz = rev; m.nz = rev }
        I.box(m, c, s)
      }
      cs.box(c, s, 0, 'wand')
    }
    // Öffnungen ausstatten
    for (const op of wl.openings) opening(wl, op, fl)
  }

  // ---------- Fenster, Türzargen, Türen ----------
  function wallFrame(wl, at, fl) { // lokales System: x entlang der Wand, z = Normale (nach außen bei Außenwänden)
    const sgn = wl.aussen ? (wl.seite === 'vorne' || wl.seite === 'rechts' ? 1 : -1) : 1
    if (wl.axis === 'x') return { x: at, z: wl.c, yaw: sgn > 0 ? 0 : Math.PI }
    return { x: wl.c, z: at, yaw: sgn > 0 ? Math.PI / 2 : -Math.PI / 2 }
  }
  function opening(wl, op, fl) {
    const f = wallFrame(wl, op.at, fl), t = wl.t, w = op.w, h = op.y1 - op.y0
    if (wl.aussen) { // Laibungen: außen Fassade, innen Wandfarbe des Raums (Trennung in Höhe des Rahmens)
      const zs = -0.05, lz = -t / 2 - 0.3
      const inner = roomAt(wl.etage, f.x + lz * Math.sin(f.yaw), f.z + lz * Math.cos(f.yaw))?.wand || ROOM_WALL
      const ym = op.y0 + h / 2
      const rev = (b, key, z0, z1) => {
        const dz = z1 - z0, zc = (z0 + z1) / 2
        b.box({ px: key }, [-w / 2 - 0.0005, ym, zc], [0.001, h, dz]); b.box({ nx: key }, [w / 2 + 0.0005, ym, zc], [0.001, h, dz])
        b.box({ ny: key }, [0, op.y1 + 0.0005, zc], [w, 0.001, dz])
        if (op.y0 > 0.005) b.box({ py: key }, [0, op.y0 - 0.0005, zc], [w, 0.001, dz])
      }
      A.at(f.x, fl, f.z, f.yaw, b => rev(b, fass, zs, t / 2)); I.at(f.x, fl, f.z, f.yaw, b => rev(b, inner, -t / 2, zs))
    }
    if (op.kind === 'fenster') {
      A.at(f.x, fl, f.z, f.yaw, b => {
        const fz = -t / 2 + 0.1, fd = 0.07, fw = 0.06
        // Rahmen (außen sichtbar), Glas, Sprosse
        b.box(rahmen, [0, op.y0 + fw / 2, fz], [w, fw, fd]); b.box(rahmen, [0, op.y1 - fw / 2, fz], [w, fw, fd])
        b.box(rahmen, [-w / 2 + fw / 2, op.y0 + h / 2, fz], [fw, h - 2 * fw, fd]); b.box(rahmen, [w / 2 - fw / 2, op.y0 + h / 2, fz], [fw, h - 2 * fw, fd])
        if (w > 1.15) b.box(rahmen, [0, op.y0 + h / 2, fz], [fw * 0.9, h - 2 * fw, fd])
        if (op.podest) b.box(rahmen, [0, op.y0 + h / 2, fz], [w - 2 * fw, fw * 0.8, fd])
        b.box({ pz: 'glas' }, [0, op.y0 + h / 2, fz], [w - fw, h - fw, 0.004])
        if (op.y0 > 0.1) b.box('fensterbank', [0, op.y0 - 0.02, t / 2 - 0.02], [w + 0.08, 0.04, 0.22 + 0.04])
        // Rollladenkasten auf Hoch/Ultra (kleines Detail)
        if (wl.aussen && op.y1 < H - 0.3 && !op.podest) b.box({ pz: 'rollladen', ny: 'rollladen' }, [0, op.y1 - 0.01, fz + 0.02], [w - 0.02, 0.02, 0.04])
      })
      F.at(f.x, fl, f.z, f.yaw, b => b.box({ pz: 'glas_tag' }, [0, op.y0 + h / 2, -t / 2 + 0.06], [w, h, 0.002]))
      // Innen: Fensterbank
      if (op.y0 > 0.1) I.at(f.x, fl, f.z, f.yaw, b => b.box('fensterbank', [0, op.y0 - 0.015, -t / 2 - 0.04], [w + 0.06, 0.03, 0.14]))
      cs.box(wl.axis === 'x' ? [op.at, fl + op.y0 + h / 2, wl.c] : [wl.c, fl + op.y0 + h / 2, op.at], wl.axis === 'x' ? [w, h, 0.06] : [0.06, h, w], 0, 'glas')
      return
    }
    // Zarge (beidseitig sichtbar) für Türen und Durchgänge
    const zm = op.kind === 'haustuer' ? 'rahmen_anthrazit' : op.kind === 'durchgang' ? 'sockelleiste' : 'tuer_weiss'
    const Z = wl.aussen ? A : I
    Z.at(f.x, fl, f.z, f.yaw, b => {
      const zw = 0.05, zt = t + 0.03
      b.box(zm, [-w / 2 + zw / 2, h / 2, 0], [zw, h, zt]); b.box(zm, [w / 2 - zw / 2, h / 2, 0], [zw, h, zt]); b.box(zm, [0, h - zw / 2, 0], [w, zw, zt])
      if (wl.aussen) { // Schwelle, Stufe, Vordach, Lampe, Hausnummer
        b.box('fensterbank', [0, 0.01, 0.0], [w, 0.02, t + 0.05])
        b.box('sockel', [0, -0.2, t / 2 + 0.6], [w + 1.0, 0.4, 1.0])
        b.box('metall_schwarz', [0, h + 0.35, t / 2 + 0.55], [w + 1.0, 0.06, 1.1])
        b.box({ py: 'glas', ny: 'glas' }, [0, h + 0.39, t / 2 + 0.55], [w + 0.9, 0.01, 1.0])
        b.box('lampe', [w / 2 + 0.35, h - 0.25, t / 2 + 0.06], [0.1, 0.22, 0.1])
        b.box('metall_schwarz', [-w / 2 - 0.35, h - 0.3, t / 2 + 0.01], [0.24, 0.16, 0.02])
      }
    })
    if (op.kind === 'haustuer') cs.box([f.x + Math.sin(f.yaw) * (t / 2 + 0.6), fl - 0.2, f.z + Math.cos(f.yaw) * (t / 2 + 0.6)], [w + 1.0, 0.4, 1.0], f.yaw, 'stufe')
    if (op.kind === 'durchgang') return
    // Tür
    const leafW = w - 0.1, leafH = h - 0.03
    // Band (Scharnier) an der Seite zur Hausfront bei Flurwänden: offene Türblätter stehen dann nie vor der Treppe
    const flip = wl.axis === 'z' && !wl.aussen
    const hingeA = flip ? op.at + w / 2 - 0.05 : op.at - w / 2 + 0.05
    const hinge = wl.axis === 'x' ? [hingeA, fl, wl.c] : [wl.c, fl, hingeA]
    const base = (wl.axis === 'x' ? 0 : -Math.PI / 2) + (flip ? Math.PI : 0)
    const nrm = wl.axis === 'x' ? [0, 1] : [1, 0]          // Normale der Wand (x,z lokal)
    const door = {
      id: doors.length, kind: op.kind, etage: wl.etage, w: leafW, h: leafH, base, hinge, normal: nrm,
      angle: 0, target: 0, swing: 1, locked: !!opts.abgeschlossen && op.kind === 'haustuer', auto: (opts.tueren || 'auto') === 'auto',
      center: cs.pt(wl.axis === 'x' ? op.at : wl.c, fl + leafH / 2, wl.axis === 'x' ? wl.c : op.at),
      collider: { type: 'box', center: [0, 0, 0], halfExtents: [leafW / 2, leafH / 2, 0.025], rotationY: 0, tag: 'tuer', dynamic: true },
      sw1: (wl.axis === 'x' ? -1 : 1) * (flip ? -1 : 1), // Richtung (entlang der Normalen), in die swing = +1 aufgeht
      open(from) { if (this.locked) return false; if (this.target === 0) this.swing = sideOf(this, from); this.target = 1.45; return true },
      close() { this.target = 0 },
      toggle(from) { return this.target ? (this.close(), true) : this.open(from) },
      get offen() { return this.angle > 0.6 },
    }
    door.room = [roomAt(wl.etage, ...(wl.axis === 'x' ? [op.at, wl.c - 0.4] : [wl.c - 0.4, op.at]))?.name, roomAt(wl.etage, ...(wl.axis === 'x' ? [op.at, wl.c + 0.4] : [wl.c + 0.4, op.at]))?.name]
    doors.push(door)
    placeDoor(door)
  }
  function sideOf(door, from) { // Spieler auf +Normalen-Seite → Tür schwingt zur anderen Seite
    if (!from) return 1
    const [lx, , lz] = toLocal(from)
    const dx = lx - door.hinge[0], dz = lz - door.hinge[2]
    const ps = dx * door.normal[0] + dz * door.normal[1] > 0 ? 1 : -1
    return -ps * door.sw1
  }
  function leafMatrix(door, out) {
    const yaw = door.base + door.swing * door.angle
    out.makeRotationY(yaw).setPosition(door.hinge[0], door.hinge[1], door.hinge[2])
    return out
  }
  function placeDoor(door) {
    leafMatrix(door, _lm)
    _c.set(door.w / 2, door.h / 2, 0).applyMatrix4(_lm)
    const wc = cs.pt(_c.x, _c.y, _c.z)
    door.collider.center[0] = wc[0]; door.collider.center[1] = wc[1]; door.collider.center[2] = wc[2]
    door.collider.rotationY = YAW + door.base + door.swing * door.angle
  }
  function toLocal(p) { _p.set(p.x ?? p[0], p.y ?? p[1], p.z ?? p[2]).applyMatrix4(_inv); return [_p.x, _p.y, _p.z] }

  // ---------- Treppe ----------
  const S = P.stair
  if (S) {
    const rise = S.rise, td = S.tiefe, n = S.stufen, zp2 = S.zt - (n - 1) * td
    const theta = Math.atan2(rise, td)
    for (let e = 0; e < P.etagen - 1; e++) {
      const fl = e * H, solid = e === 0
      const flight = (x0, x1, dir) => { // dir -1: Lauf 1 (nach hinten hoch), +1: Lauf 2 (nach vorne hoch)
        const lx = (x0 + x1) / 2, lw = x1 - x0, y0 = dir < 0 ? fl : fl + H / 2
        for (let i = 1; i < n; i++) {
          const ytop = y0 + i * rise
          const zA = dir < 0 ? S.zt - i * td : zp2 + (i - 1) * td, zc = zA + td / 2
          const yb = solid ? fl : ytop - rise - 0.2
          I.box({ py: 'stufe', pz: dir < 0 ? 'stufe' : 'wand_weiss', nz: dir < 0 ? 'wand_weiss' : 'stufe', px: 'wand_weiss', nx: 'wand_weiss', ny: 'wand_weiss' }, [lx, (yb + ytop) / 2, zc], [lw, ytop - yb, td + 0.02])
          if (solid) cs.box([lx, (yb + ytop - 0.6 * rise) / 2, zc], [lw, ytop - 0.6 * rise - yb, td], 0, 'treppe')
        }
        // Rampe (glatte Kollision über den Stufenkanten)
        const za = dir < 0 ? S.zt + td / 2 : zp2 - td / 2, zb = dir < 0 ? S.zt - (n - 0.5) * td : S.zt + td / 2
        const ya = dir < 0 ? fl : fl + H / 2, yb = dir < 0 ? fl + H / 2 : fl + H
        const len = Math.hypot(zb - za, yb - ya), th = 0.2
        const ny = Math.cos(theta), nz = dir < 0 ? Math.sin(theta) : -Math.sin(theta)
        const mc = [lx, (ya + yb) / 2 - ny * th / 2, (za + zb) / 2 - nz * th / 2]
        cs.tilted(mc, [lw, th, len], dir < 0 ? theta : -theta, 0, 'treppe')
        // Handlauf innen (zum Spalt) mit Stäben
        const xi = dir < 0 ? x1 + 0.03 : x0 - 0.03
        const pts = []
        for (let i = 0; i <= n - 1; i += 2) { const z = dir < 0 ? S.zt - (i + 0.5) * td : zp2 + (i - 0.5) * td; const y = y0 + (dir < 0 ? i + 1 : i) * rise; pts.push([z, y]) }
        for (const [z, y] of pts) I.box('metall_schwarz', [xi, y + 0.45, z], [0.03, 0.9, 0.03])
        I.box('holz_dunkel', [xi, (ya + yb) / 2 + 0.9, (za + zb) / 2], [0.05, 0.05, len], { rotX: dir < 0 ? theta : -theta })
        // Wandhandlauf
        const xw = dir < 0 ? x0 + 0.06 : x1 - 0.06
        I.box('metall', [xw, (ya + yb) / 2 + 0.9, (za + zb) / 2], [0.04, 0.04, len * 0.92], { rotX: dir < 0 ? theta : -theta })
      }
      flight(S.lauf1.x0, S.lauf1.x1, -1)
      // Podest
      const pz0 = S.zb, pz1 = zp2, py = fl + H / 2, pyb = solid ? fl : py - 0.2
      I.box({ py: 'fliesen_boden', all: 'wand_weiss' }, [(S.sx0 + S.sx1) / 2, (py + pyb) / 2, (pz0 + pz1) / 2], [S.sx1 - S.sx0, py - pyb, pz1 - pz0])
      cs.box([(S.sx0 + S.sx1) / 2, (py + pyb) / 2, (pz0 + pz1) / 2], [S.sx1 - S.sx0, py - pyb, pz1 - pz0], 0, 'treppe')
      flight(S.lauf2.x0, S.lauf2.x1, 1)
    }
    // Oberstes Geschoss: Geländer vor dem Treppenloch (über Lauf 1)
    const fl = (P.etagen - 1) * H, gx0 = S.lauf1.x0, gx1 = S.lauf1.x1 + TREPPE.spalt
    I.box('holz_dunkel', [(gx0 + gx1) / 2, fl + 0.98, S.zt + 0.03], [gx1 - gx0, 0.05, 0.06])
    for (let x = gx0 + 0.08; x < gx1; x += 0.12) I.box('metall_schwarz', [x, fl + 0.48, S.zt + 0.03], [0.02, 0.96, 0.02])
    cs.box([(gx0 + gx1) / 2, fl + 0.55, S.zt + 0.03], [gx1 - gx0, 1.1, 0.08], 0, 'gelaender')
    // Längsgeländer am Spalt oben (zwischen Loch und ankommendem Lauf 2)
    const sxm = S.lauf1.x1 + TREPPE.spalt / 2
    cs.box([sxm, fl + 0.55, (zp2 + S.zt) / 2], [0.08, 1.1, S.zt - zp2], 0, 'gelaender')
  }

  // ---------- Dach, Sockel, Gesimse ----------
  const ext = (fn) => A.at(0, 0, 0, 0, fn)
  ext(b => {
    const hw = P.w / 2, hd = P.d / 2
    // Sockel (vorne mit Lücke an der Haustür)
    const ht = P.walls.find(wl => wl.etage === 0 && wl.seite === 'vorne')?.openings.find(o => o.kind === 'haustuer')
    const sk = 0.45
    for (const [x0, x1] of ht ? [[-hw - 0.03, ht.at - ht.w / 2 - 0.05], [ht.at + ht.w / 2 + 0.05, hw + 0.03]] : [[-hw - 0.03, hw + 0.03]]) b.box('sockel', [(x0 + x1) / 2, sk / 2 - 0.2, hd + 0.015], [x1 - x0, sk + 0.4, 0.03])
    b.box('sockel', [0, sk / 2 - 0.2, -hd - 0.015], [P.w + 0.06, sk + 0.4, 0.03])
    for (const sx of [-1, 1]) b.box('sockel', [sx * (hw + 0.015), sk / 2 - 0.2, 0], [0.03, sk + 0.4, P.d])
    // Gesims zwischen den Geschossen
    const gm = fass.startsWith('ziegel') ? 'beton' : fass === 'holz_fassade' ? 'rahmen_weiss' : 'putz_weiss'
    for (let e = 1; e < P.etagen; e++) {
      b.box(gm, [0, e * H - 0.05, hd + 0.03], [P.w + 0.08, 0.14, 0.06]); b.box(gm, [0, e * H - 0.05, -hd - 0.03], [P.w + 0.08, 0.14, 0.06])
      for (const sx of [-1, 1]) b.box(gm, [sx * (hw + 0.03), e * H - 0.05, 0], [0.06, 0.14, P.d])
    }
    if (dach === 'sattel') {
      const pitch = (opts.dachNeigung ?? r.range(32, 42)) * Math.PI / 180, ov = 0.45, ovs = 0.35
      const run = hd + ov, rise = Math.tan(pitch) * hd, len = run / Math.cos(pitch), th = 0.2
      const mat = opts.dachMaterial || r.pick(['dachziegel', 'dachziegel', 'schiefer'])
      for (const sz of [-1, 1]) {
        const zc = sz * (run / 2), yc = top + rise - Math.tan(pitch) * (run / 2) + th / 2 * Math.cos(pitch)
        b.box({ py: mat, ny: 'holz_dunkel', px: 'blech', nx: 'blech', pz: 'blech', nz: 'blech' }, [0, yc, zc], [P.w + 2 * ovs, th, len], { rotX: sz * pitch })
        // Regenrinne
        b.box('zink', [0, top - Math.tan(pitch) * ov + 0.02, sz * (run + 0.06)], [P.w + 2 * ovs, 0.1, 0.12])
      }
      b.box({ all: 'blech', py: mat }, [0, top + rise + 0.08, 0], [P.w + 2 * ovs, 0.14, 0.34])  // First
      // Giebel
      for (const sx of [-1, 1]) b.poly(fass, [[sx * hw, top, -hd], [sx * hw, top, hd], [sx * hw, top + rise, 0]], { n: [sx, 0, 0] })
      b.box('ziegel_dunkel', [hw * 0.45, top + rise * 0.75, -hd * 0.25], [0.55, rise * 0.75 + 0.6, 0.55])
      b.box('blech', [hw * 0.45, top + rise * 1.13 + 0.32, -hd * 0.25], [0.65, 0.06, 0.65])
      cs.tilted([0, top + rise / 2, -run / 2], [P.w, 0.3, len], -pitch, 0, 'dach'); cs.tilted([0, top + rise / 2, run / 2], [P.w, 0.3, len], pitch, 0, 'dach')
    } else {
      b.box({ py: 'flachdach' }, [0, top + 0.1, 0], [P.w, 0.2, P.d])
      const at = 0.6, aw = 0.25
      for (const sz of [-1, 1]) b.box({ all: fass, py: 'blech' }, [0, top + at / 2, sz * (hd - aw / 2)], [P.w + 0.02, at, aw + 0.02])
      for (const sx of [-1, 1]) b.box({ all: fass, py: 'blech' }, [sx * (hw - aw / 2), top + at / 2, 0], [aw + 0.02, at, P.d - 2 * aw])
      b.box('blech', [-hw * 0.4, top + 0.45, -hd * 0.3], [1.2, 0.5, 0.8])
    }
  })

  // ---------- Einrichtung ----------
  const lightsLocal = [], spawns = []
  if (opts.moebel !== false) {
    for (const room of P.rooms) {
      if (room.name === 'Treppenhaus' && room.etage > 0) continue
      const E = new Einrichter({ P, room, I, cs, seed: seed * 101 + room.id * 7 })
      // Treppenhaus: Treppe freihalten
      if (room.name === 'Treppenhaus') E.rects.push([room.x0, room.z0, room.x1, room.z1])
      if (room.name === 'Flur' && S && room.etage > 0) E.rects.push([S.sx0, S.zt, S.sx1, S.zt + 1.0])
      if (room.name === 'Flur' && S) E.rects.push([S.sx0, S.zt, S.sx1, S.zt + 0.9])
      const res = einrichten(E)
      for (const l of res.lights) lightsLocal.push(l)
      if (room.name !== 'Treppenhaus') spawns.push({ local: res.spawn, room: room.name, etage: room.etage })
    }
  }
  // Außen-Spawn vor der Haustür
  spawns.unshift({ local: [P.entrance.x, 0.05, P.entrance.z + 1.6], room: 'draußen', etage: 0, yaw: Math.PI })

  // ---------- Meshes ----------
  if (ownExt) { const g = batchGroup(A, { tier, name: 'aussen' }); group.add(g) } else A.pop()
  const innen = batchGroup(I, { tier, name: 'innen' }); group.add(innen)
  for (const m of innen.children) m.castShadow = m.userData.castShadow = false // die Sonne kommt drinnen kaum hin: ~100 Schatten-Draw-Calls weniger
  const fern = batchGroup(F, { tier, name: 'fern' }); fern.visible = false; group.add(fern)
  for (const m of fern.children) m.castShadow = m.userData.castShadow = false
  // Türen: ein InstancedMesh je Material und Türart
  const doorGroup = new THREE.Group(); doorGroup.name = 'tueren'; group.add(doorGroup)
  const kinds = {}
  for (const d of doors) (kinds[d.kind] ||= []).push(d)
  const doorMeshes = []
  for (const [kind, list] of Object.entries(kinds)) {
    const b = new Batch(), lw = list[0].w, lh = list[0].h
    if (kind === 'haustuer') {
      b.box('haustuer', [lw / 2, lh / 2, 0], [lw, lh, 0.06])
      b.box({ pz: 'glas_dunkel', nz: 'glas_dunkel' }, [lw / 2 + 0.12, lh * 0.55, 0], [0.16, lh * 0.65, 0.065])
      for (const sz of [-1, 1]) { b.box('griff', [lw - 0.12, 1.05, sz * 0.06], [0.03, 0.6, 0.03]); b.box('griff', [lw - 0.12, 1.05, sz * 0.04], [0.02, 0.02, 0.05]) }
    } else {
      b.box('tuer_weiss', [lw / 2, lh / 2, 0], [lw, lh, 0.04])
      for (const [y0, y1] of [[0.2, 1.0], [1.15, lh - 0.18]]) for (const sz of [-1, 1]) {
        const yc = (y0 + y1) / 2, hh = y1 - y0
        b.box({ pz: sz > 0 ? 'tuer_weiss' : null, nz: sz < 0 ? 'tuer_weiss' : null, px: 'tuer_weiss', nx: 'tuer_weiss', py: 'tuer_weiss', ny: 'tuer_weiss' }, [lw / 2, yc, sz * 0.022], [lw - 0.24, hh, 0.006])
      }
      for (const sz of [-1, 1]) { b.box('griff', [lw - 0.1, 1.02, sz * 0.045], [0.12, 0.018, 0.018]); b.box('griff', [lw - 0.08, 1.02, sz * 0.03], [0.018, 0.018, 0.03]); b.box('griff', [lw - 0.08, 0.92, sz * 0.022], [0.035, 0.12, 0.006]) }
    }
    for (const [key, geo] of b.geometries()) {
      const im = bauMesh(key, geo, { tier, count: list.length })
      im.userData.doors = list
      doorGroup.add(im); doorMeshes.push(im)
    }
  }
  function syncDoorMeshes() {
    for (const im of doorMeshes) { im.userData.doors.forEach((d, i) => im.setMatrixAt(i, leafMatrix(d, _lm))); im.instanceMatrix.needsUpdate = true; im.computeBoundingSphere?.() }
  }
  syncDoorMeshes()

  // ---------- Licht ----------
  const toWorld = (l) => cs.pt(l[0], l[1], l[2])
  const lights = lightsLocal.map(l => ({ ...l, local: l.pos, pos: toWorld(l.pos), etage: Math.round((l.pos[1] - 1) / H) }))
  const nLights = opts.lichter ?? (tier === 'high' || tier === 'ultra' || tier === 'kino' ? 3 : 0)
  const pool = []
  for (let i = 0; i < nLights; i++) {
    const pl = new THREE.PointLight(0xffdcb0, 0, 7, 2); pl.castShadow = false; pool.push(pl); group.add(pl)
  }
  for (const s of spawns) { s.pos = toWorld(s.local); s.yaw = (s.yaw || 0) + YAW }

  // ---------- Laufzeit ----------
  let near = true, inside = false, sorted = [], lodNah = null // lodNah: kürzere Innen-Sichtweite (Spieler steckt in einem anderen Haus)
  const R0 = Math.hypot(P.w, P.d) / 2
  // andere = weitere Positionen (z. B. Gegner), für die Türen ebenfalls aufgehen
  function update(dt = 1 / 60, player, andere) {
    if (player) {
      const [lx, ly, lz] = toLocal(player)
      inside = Math.abs(lx) < P.w / 2 && Math.abs(lz) < P.d / 2 && ly > -1 && ly < top + 1
      const dist = Math.max(0, Math.hypot(Math.max(0, Math.abs(lx) - P.w / 2), Math.max(0, Math.abs(lz) - P.d / 2)))
      const want = inside || dist < (lodNah ?? lod * Math.max(0.25, PREFS.lod ?? 1)) // Detail-Entfernung (Ansicht)
      if (want !== near) { near = want; innen.visible = near; fern.visible = !near }
      // Türen: automatisch auf beim Herangehen
      for (const d of doors) {
        if (!d.auto || d.locked) continue
        let who = null, far = true
        for (const p of andere?.length ? [player, ...andere] : [player]) {
          const dx = d.center[0] - (p.x ?? p[0]), dz = d.center[2] - (p.z ?? p[2]), dy = (p.y ?? p[1]) - (d.center[1] - d.h / 2)
          const dd = Math.hypot(dx, dz), level = dy > -0.8 && dy < 2.2
          if (dd < 1.7 && level && !who) who = p
          if (dd <= 2.8 && level) far = false
        }
        if (who) { if (!d.target) d.open(who) } else if (far && d.target) d.close()
      }
      // Lichter: die nächsten Lampen bekommen die echten Punktlichter (feste Anzahl → kein Shader-Neubau)
      if (pool.length) {
        const on = inside || dist < 6
        if (on) sorted = lights.slice().sort((a, b) => d2(a.local, lx, ly, lz) - d2(b.local, lx, ly, lz))
        pool.forEach((pl, i) => {
          const l = on ? sorted[i] : null
          if (l) { pl.position.set(l.local[0], l.local[1] - 0.15, l.local[2]); pl.intensity = l.intensity * 4; pl.distance = l.distance } else pl.intensity = 0
        })
      }
    }
    let moved = false
    for (const d of doors) {
      if (d.angle === d.target) continue
      const sp = 2.6 * dt
      d.angle = d.target > d.angle ? Math.min(d.target, d.angle + sp) : Math.max(d.target, d.angle - sp)
      placeDoor(d); moved = true
    }
    if (moved) syncDoorMeshes()
    return moved
  }
  const d2 = (p, x, y, z) => (p[0] - x) ** 2 + ((p[1] - y) * 3) ** 2 + (p[2] - z) ** 2

  const colliders = cs.list
  for (const d of doors) colliders.push(d.collider)
  const stats = { aussen: ownExt ? A.buckets.size : 0, innen: innen.children.length, tueren: doorMeshes.length, dreiecke: (ownExt ? A.tris : 0) + I.tris }
  return {
    group, colliders, spawns, doors, lights, update, plan: P, stats, innen, fern, lichtPool: pool,
    get inside() { return inside }, get near() { return near },
    get lodNah() { return lodNah }, set lodNah(v) { lodNah = v },
    /** Tür in Reichweite (für Taste E): nächste Tür ≤ 2 m */
    tuerBei(p, max = 2) { let best = null, bd = max; for (const d of doors) { const dd = Math.hypot(d.center[0] - (p.x ?? p[0]), d.center[2] - (p.z ?? p[2])); if (dd < bd && Math.abs((p.y ?? p[1]) - d.center[1]) < 2) { bd = dd; best = d } } return best },
    radius: R0, fassade: fass, dach,
  }
}
