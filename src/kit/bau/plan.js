// Bau-Kit: Grundriss-Generator (reine Daten, ohne three.js). Haus lokal: Mitte (0,0), vorne = +z (Straße), x quer.
// Aufbau je Etage: links und rechts je 1–2 Räume, in der Mitte ein Streifen mit Flur (vorne) und Treppenhaus (hinten,
// zweiläufige Podesttreppe). Alle Etagen haben dieselben Wandachsen → Wände stehen übereinander.
import { seeded } from './geo.js'

export const H = 3.0            // Geschosshöhe (Boden bis Boden)
export const DECKE = 0.22       // Deckenstärke
export const AW = 0.3           // Außenwand
export const IW = 0.12          // Innenwand
export const TUER = { w: 0.9, h: 2.1 }
export const HAUSTUER = { w: 1.05, h: 2.2 }
export const TREPPE = { lauf: 1.0, spalt: 0.12, podest: 1.15, stufen: 8, tiefe: 0.28 }

// Raum-Ausstattung: Boden, Wand, Fenster-Art
export const RAUM_TYP = {
  Flur: { boden: ['fliesen_boden', 'dielen'], wand: ['wand_weiss', 'wand_beige'] },
  Treppenhaus: { boden: ['fliesen_boden'], wand: ['wand_weiss'] },
  Wohnzimmer: { boden: ['parkett', 'dielen'], wand: ['wand_weiss', 'tapete', 'wand_salbei', 'wand_beige'] },
  Küche: { boden: ['fliesen_boden', 'laminat'], wand: ['wand_weiss', 'wand_grau'] },
  Bad: { boden: ['fliesen_boden'], wand: ['badfliesen', 'fliesen_weiss'] },
  Schlafzimmer: { boden: ['dielen', 'teppichboden', 'parkett'], wand: ['wand_blau', 'wand_weiss', 'tapete', 'wand_rosa'] },
  Kinderzimmer: { boden: ['laminat', 'teppichboden'], wand: ['wand_salbei', 'wand_rosa', 'wand_blau'] },
  Arbeitszimmer: { boden: ['parkett', 'laminat'], wand: ['wand_grau', 'wand_weiss', 'tapete'] },
  Abstellraum: { boden: ['laminat'], wand: ['wand_weiss'] },
}

/**
 * Grundriss. w, d = Außenmaße (m), etagen 1–3, seed, seiten = Fenster in den Seitenwänden (frei stehend).
 * Ergebnis: { w, d, etagen, rooms, walls, stair, entrance } – Wände mit Öffnungen (Türen, Fenster, Durchgänge).
 */
export function grundriss({ w = 11, d = 10, etagen = 2, seed = 1, seiten = true } = {}) {
  const r = seeded(seed * 7 + 3)
  etagen = Math.max(1, Math.min(3, Math.round(etagen)))
  w = Math.max(9, w); d = Math.max(etagen > 1 ? 9.5 : 8, d)
  const x0 = -w / 2 + AW, x1 = w / 2 - AW, zb = -d / 2 + AW, zf = d / 2 - AW
  const S = etagen > 1 ? 2 * TREPPE.lauf + TREPPE.spalt + 0.06 : 1.5   // Streifenbreite (lichte)
  const rest = x1 - x0 - S - 2 * IW
  const L = rest * r.range(0.46, 0.58)
  const xL = x0 + L + IW / 2, xR = xL + IW / 2 + S + IW / 2              // Achsen der Streifen-Wände
  const sx0 = xL + IW / 2, sx1 = xR - IW / 2                              // Streifen lichte Kanten
  const zt = etagen > 1 ? zb + TREPPE.podest + TREPPE.stufen * TREPPE.tiefe + 0.05 : zb  // Treppenhaus vorne
  // Teilung links/rechts (hinten | vorne): hinterer Raum muss eine Tür zum Flur haben → Teilung ≥ zt + Türbreite + 2 × 0,25
  const minSplit = Math.max(zt + 0.25 + TUER.w + 0.25 + IW / 2 + 0.05, zb + 3.2), maxSplit = Math.max(minSplit, zf - 2.6)
  const split = (a) => Math.min(maxSplit, Math.max(minSplit, zb + (zf - zb) * a))
  const zsL = split(r.range(0.5, 0.6)), zsR = split(r.range(0.38, 0.55))
  const flip = r.chance(0.5) // Seiten tauschen (Wohnzimmer rechts)

  // Raum-Namen je Etage
  const namen = []
  for (let e = 0; e < etagen; e++) {
    if (e === 0) namen.push(etagen === 1 ? { lb: 'Wohnzimmer', lf: 'Küche', rb: 'Schlafzimmer', rf: 'Bad' } : { lb: 'Wohnzimmer', lf: 'Küche', rb: 'Bad', rf: 'Arbeitszimmer' })
    else if (e === 1) namen.push({ lb: 'Schlafzimmer', lf: 'Kinderzimmer', rb: 'Bad', rf: r.chance(0.5) ? 'Arbeitszimmer' : 'Kinderzimmer' })
    else namen.push({ lb: 'Schlafzimmer', lf: 'Arbeitszimmer', rb: 'Bad', rf: 'Abstellraum' })
  }
  const rooms = []
  let id = 0
  const add = (name, e, a, b, c, dd) => {
    const t = RAUM_TYP[name], rr = seeded(seed * 31 + id * 17 + e * 5)
    const room = { id: id++, name, etage: e, x0: a, x1: b, z0: c, z1: dd, boden: rr.pick(t.boden), wand: rr.pick(t.wand) }
    rooms.push(room); return room
  }
  for (let e = 0; e < etagen; e++) {
    const n = namen[e]
    const left = flip ? { b: n.rb, f: n.rf } : { b: n.lb, f: n.lf }, right = flip ? { b: n.lb, f: n.lf } : { b: n.rb, f: n.rf }
    add(left.b, e, x0, xL - IW / 2, zb, zsL - IW / 2); add(left.f, e, x0, xL - IW / 2, zsL + IW / 2, zf)
    add(right.b, e, xR + IW / 2, x1, zb, zsR - IW / 2); add(right.f, e, xR + IW / 2, x1, zsR + IW / 2, zf)
    add('Flur', e, sx0, sx1, zt, zf)
    if (etagen > 1) { const th = add('Treppenhaus', e, sx0, sx1, zb, zt); th.offen = true; th.void = e > 0 }
  }
  const roomAt = (e, x, z) => rooms.find(q => q.etage === e && x >= q.x0 - 0.01 && x <= q.x1 + 0.01 && z >= q.z0 - 0.01 && z <= q.z1 + 0.01)

  // ---------- Wände ----------
  // axis 'x' = läuft entlang x bei z = c; 'z' = entlang z bei x = c. Öffnungen: { at, w, y0, y1, kind }
  const walls = []
  const wall = (e, axis, c, a0, a1, t, aussen, seite) => { const wl = { etage: e, axis, c, a0, a1, t, aussen, seite, openings: [] }; walls.push(wl); return wl }
  const stairs = etagen > 1
  for (let e = 0; e < etagen; e++) {
    const front = wall(e, 'x', d / 2 - AW / 2, -w / 2, w / 2, AW, true, 'vorne')
    const back = wall(e, 'x', -d / 2 + AW / 2, -w / 2, w / 2, AW, true, 'hinten')
    const lw = wall(e, 'z', -w / 2 + AW / 2, zb, zf, AW, true, 'links')
    const rw = wall(e, 'z', w / 2 - AW / 2, zb, zf, AW, true, 'rechts')
    const sl = wall(e, 'z', xL, zb, zf, IW, false), sr = wall(e, 'z', xR, zb, zf, IW, false)
    const ql = wall(e, 'x', zsL, x0, xL - IW / 2, IW, false), qr = wall(e, 'x', zsR, xR + IW / 2, x1, IW, false)
    // Türen zum Flur (Flur: z ∈ [zt, zf])
    const doorIn = (wl, z0, z1) => {
      const lo = Math.max(z0, zt) + 0.25 + TUER.w / 2, hi = z1 - 0.25 - TUER.w / 2
      if (hi < lo) return
      // Nähe der Teilungswand (Raumecke) – Tür neben der Ecke, Platz für Möbel
      const at = z1 - z0 > 3.4 ? (z0 >= zsL - 0.2 || z0 >= zsR - 0.2 ? lo : hi) : (lo + hi) / 2
      wl.openings.push({ at, w: TUER.w, y0: 0, y1: TUER.h, kind: 'tuer' })
    }
    doorIn(sl, zb, zsL - IW / 2); doorIn(sl, zsL + IW / 2, zf)
    doorIn(sr, zb, zsR - IW / 2); doorIn(sr, zsR + IW / 2, zf)
    // Wohnzimmer ↔ Küche: Durchgang ohne Tür
    for (const [q, x0q, x1q] of [[ql, x0, xL - IW / 2], [qr, xR + IW / 2, x1]]) {
      const a = roomAt(e, (x0q + x1q) / 2, q.c - 0.5), b = roomAt(e, (x0q + x1q) / 2, q.c + 0.5)
      const names = [a?.name, b?.name]
      if (names.includes('Wohnzimmer') && names.includes('Küche')) q.openings.push({ at: x0q + Math.min(1.4, (x1q - x0q) / 2), w: 1.1, y0: 0, y1: 2.15, kind: 'durchgang' })
    }
    // Haustür (Erdgeschoss) + Fenster
    const sc = (sx0 + sx1) / 2
    if (e === 0) front.openings.push({ at: sc, w: HAUSTUER.w, y0: 0, y1: HAUSTUER.h, kind: 'haustuer' })
    else front.openings.push({ at: sc, w: 1.0, y0: 0.95, y1: 2.25, kind: 'fenster' })
    if (stairs) back.openings.push({ at: sc, w: 1.2, y0: 1.95, y1: 2.65, kind: 'fenster', podest: true })
    // Raumfenster
    for (const room of rooms.filter(q => q.etage === e && q.name !== 'Flur' && q.name !== 'Treppenhaus')) {
      const bad = room.name === 'Bad', rw0 = room.x1 - room.x0, rd = room.z1 - room.z0
      const win = (wl, a0, a1, big) => {
        const len = a1 - a0, n = len > 4.6 ? 2 : 1
        const ww = bad ? 0.8 : Math.min(big ? 2.2 : 1.5, len / n - 0.8)
        const y0 = bad ? 1.45 : big && e === 0 && room.name === 'Wohnzimmer' ? 0.05 : room.name === 'Küche' ? 1.05 : 0.9, y1 = bad ? 2.15 : 2.25
        for (let i = 0; i < n; i++) wl.openings.push({ at: a0 + len * (i + 0.5) / n, w: ww, y0, y1, kind: 'fenster', tuer: y0 < 0.1 })
      }
      if (Math.abs(room.z1 - zf) < 0.01) win(front, room.x0, room.x1, false)
      if (Math.abs(room.z0 - zb) < 0.01) win(back, room.x0, room.x1, true)
      if (seiten && Math.abs(room.x0 - x0) < 0.01 && rd > 2.4) win(lw, room.z0, room.z1, false)
      if (seiten && Math.abs(room.x1 - x1) < 0.01 && rd > 2.4) win(rw, room.z0, room.z1, false)
      void rw0
    }
    // Wände neben dem Treppenhaus haben keine Türen; Grenze Flur/Treppenhaus ist offen (keine Wand)
  }
  // ---------- Treppe ----------
  let stair = null
  if (stairs) {
    const T = TREPPE, rise = H / (2 * T.stufen)
    stair = {
      rise, tiefe: T.tiefe, stufen: T.stufen, breite: T.lauf, zt, zb, zp: zb + T.podest,
      // Lauf 1: links im Streifen, von zt nach hinten hoch; Lauf 2: rechts, vom Podest nach vorne hoch
      lauf1: { x0: sx0, x1: sx0 + T.lauf }, lauf2: { x0: sx1 - T.lauf, x1: sx1 },
      sx0, sx1,
    }
  }
  return { w, d, etagen, H, x0, x1, zb, zf, xL, xR, sx0, sx1, zsL, zsR, zt, rooms, walls, stair, flip, roomAt,
    entrance: { x: (sx0 + sx1) / 2, z: d / 2 } }
}
