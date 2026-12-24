// Taktik der Gegner als reine Rechnung (kein three, kein DOM): Rollen im Trupp, Wert einer Deckung, Trefferchance,
// Granaten-Entscheid, Wurfbahn und die Wegpunkte eines Hauses. ki.js und navfoot.js liefern die Lage, hier wird nur gerechnet.

// ---------- Rollen ----------
// trupp = [{ pos: { x, z }, hp, maxHp, sees, typ }], lage = { spieler: { x, z } }
// → Map(e → 'feuer' | 'flanke' | 'vor' | 'halten'). Einer hält nieder, ab drei Mann flankiert einer (ab fünf zwei),
// der Rest rückt vor. Wer unter 30 % Leben hat, hält sich zurück. out wird wiederverwendet, wenn übergeben.
export function rollen(trupp, lage, out = new Map()) {
  out.clear()
  const sp = lage?.spieler || { x: 0, z: 0 }
  let n = 0, mx = 0, mz = 0
  for (const e of trupp) {
    if (e.hp < e.maxHp * 0.3) { out.set(e, 'halten'); continue }
    n++; mx += e.pos.x; mz += e.pos.z
  }
  if (!n) return out
  mx /= n; mz /= n
  // Achse Trupp → Spieler; quer dazu liegt die Flanke
  let ax = sp.x - mx, az = sp.z - mz
  const al = Math.hypot(ax, az) || 1; ax /= al; az /= al
  if (n >= 2) {
    let best = null, bs = Infinity
    for (const e of trupp) {
      if (out.has(e)) continue
      const d = Math.hypot(e.pos.x - sp.x, e.pos.z - sp.z)
      const s = (e.sees ? 0 : 30) + Math.abs(d - 22) + (e.typ === 'schwer' ? -15 : e.typ === 'schuetze' ? -25 : e.typ === 'sturm' || e.typ === 'schild' ? 15 : 0)
      if (s < bs) { bs = s; best = e }
    }
    out.set(best, 'feuer')
  }
  for (let k = n >= 5 ? 2 : n >= 3 ? 1 : 0; k > 0; k--) {
    let best = null, bs = -Infinity
    for (const e of trupp) {
      if (out.has(e)) continue
      const quer = Math.abs((e.pos.x - mx) * -az + (e.pos.z - mz) * ax)
      const s = quer + (e.typ === 'schwer' || e.typ === 'schild' || e.typ === 'schuetze' ? -100 : e.typ === 'sturm' ? 4 : 0)
      if (s > bs) { bs = s; best = e }
    }
    if (best) out.set(best, 'flanke')
  }
  for (const e of trupp) if (!out.has(e)) out.set(e, 'vor')
  return out
}

// ---------- Deckung ----------
// pt = { x, y, z, nx, nz, used, blockT } (n zeigt vom Block weg), lage = { von: { x, y, z }, spieler: { x, z }, ich, zeit, vor, zurueck }
// → Zahl, größer ist besser; -Infinity = unbrauchbar (besetzt, gesperrt, andere Etage, zu weit, zu nah am Spieler,
// oder der Block liegt nicht zwischen Punkt und Spieler). vor belohnt Punkte näher am Spieler, zurueck Punkte weiter weg.
export function deckungsWert(pt, lage) {
  const von = lage.von, sp = lage.spieler
  if (pt.used && pt.used !== lage.ich && pt.used.alive !== false) return -Infinity
  if (pt.blockT > (lage.zeit ?? 0)) return -Infinity
  if (pt.y != null && von.y != null && Math.abs(pt.y - von.y) > 1.5) return -Infinity
  const de = Math.hypot(pt.x - von.x, pt.z - von.z), dp = Math.hypot(pt.x - sp.x, pt.z - sp.z)
  if (de > 16 || dp < 6) return -Infinity
  const jetzt = Math.hypot(von.x - sp.x, von.z - sp.z)
  if ((lage.vor && dp > jetzt + 2) || (lage.zurueck && dp < jetzt - 2)) return -Infinity // nie in die falsche Richtung
  const schutz = ((sp.x - pt.x) * -pt.nx + (sp.z - pt.z) * -pt.nz) / dp
  if (schutz < 0.55) return -Infinity
  let w = schutz * 6 - de - dp * 0.2
  if (lage.vor) w += Math.min(10, jetzt - dp) * 1.2
  if (lage.zurueck) w += Math.min(10, dp - jetzt) * 1.2
  return w
}

// ---------- Treffer ----------
// dist (m), quer = Tempo des Ziels quer zur Schusslinie (m/s), deckung 0..1 (wie viel vom Ziel verdeckt ist),
// supp = Schütze liegt unter Feuer, genau = Grundwert des Schützen, salve = wievielte Salve seit Sichtkontakt (0 = erste).
// Die erste Salve trifft nie, die zweite selten: Man sieht und hört den Beschuss, bevor er weh tut.
export function trefferChance({ dist = 20, quer = 0, deckung = 0, supp = false, genau = 0.5, salve = 2 } = {}) {
  if (salve < 1) return 0
  const weit = Math.min(1, Math.max(0.15, 1 - (dist - 8) / 62))
  const p = genau * weit / (1 + Math.max(0, quer) * 0.22) * (1 - 0.6 * Math.min(1, Math.max(0, deckung))) * (supp ? 0.5 : 1) * (salve < 2 ? 0.55 : 1)
  return Math.min(0.95, Math.max(0, p))
}

// ---------- Granate ----------
// Wurf nur, wenn der Spieler länger als 4 s in derselben Deckung bleibt, die Bahn frei ist und keine Sperre läuft.
export function willGranate({ sekInDeckung = 0, dist = 0, bahnFrei = false, sperre = false } = {}) {
  return !sperre && bahnFrei && sekInDeckung > 4 && dist >= 8 && dist <= 30
}
// Wurfgeschwindigkeit für eine Strecke (dx, dy, dz) bei Flugzeit t (Schwerkraft 9,81): out = [vx, vy, vz]
export function wurf(dx, dy, dz, t, out = [0, 0, 0]) {
  out[0] = dx / t; out[1] = dy / t + 0.5 * 9.81 * t; out[2] = dz / t
  return out
}

// ---------- Wegpunkte eines Hauses ----------
// plan = grundriss() aus dem Bau-Kit (lokal: Mitte 0/0, vorne +z), lage = { x, y, z, yaw } der Haus-Gruppe,
// zu = true sperrt die Haustür (abgeschlossen). Ergebnis in Weltkoordinaten:
// { knoten: [{ x, y, z, tag, etage }], kanten: [[i, j]] }. Die Kanten (durch Türen, über die Treppe) gelten ohne
// Sichtprüfung; alles andere verbindet navfoot.js per Sichtlinie.
export function hausKnoten(plan, lage = {}, { zu = false } = {}) {
  const X = lage.x || 0, Y = lage.y || 0, Z = lage.z || 0, c = Math.cos(lage.yaw || 0), s = Math.sin(lage.yaw || 0)
  const H = plan.H ?? 3, knoten = [], kanten = []
  const k = (lx, ly, lz, tag, etage) => knoten.push({ x: X + lx * c + lz * s, y: Y + ly, z: Z - lx * s + lz * c, tag, etage }) - 1
  for (const r of plan.rooms || []) {
    if (r.name === 'Treppenhaus') continue
    k((r.x0 + r.x1) / 2, r.etage * H, (r.z0 + r.z1) / 2, 'raum', r.etage)
  }
  // Türen und Durchgänge: je ein Punkt 0,8 m vor und hinter der Wand, entlang der Wand-Normalen (lokal, dann gedreht)
  for (const w of plan.walls || []) for (const op of w.openings || []) {
    if (op.kind !== 'tuer' && op.kind !== 'haustuer' && op.kind !== 'durchgang') continue
    const ab = w.t / 2 + 0.8, fl = w.etage * H, haus = op.kind === 'haustuer'
    const a = w.axis === 'x' ? k(op.at, fl, w.c - ab, 'tuer', w.etage) : k(w.c - ab, fl, op.at, 'tuer', w.etage)
    const b = w.axis === 'x' ? k(op.at, fl, w.c + ab, 'tuer', w.etage) : k(w.c + ab, fl, op.at, 'tuer', w.etage)
    if (haus) knoten[w.c > 0 ? b : a].tag = 'vortuer'
    if (!(haus && zu)) kanten.push([a, b])
  }
  // Treppe je Etage: Fuß (im Flur vor Lauf 1), Podest hinter Lauf 1, Podest vor Lauf 2, Kopf (im Flur der nächsten Etage)
  const t = plan.stair
  if (t) {
    const x1 = (t.lauf1.x0 + t.lauf1.x1) / 2, x2 = (t.lauf2.x0 + t.lauf2.x1) / 2
    const zp = (t.zb + t.zt - (t.stufen - 1) * t.tiefe) / 2
    for (let e = 0; e < plan.etagen - 1; e++) {
      const fl = e * H
      const fuss = k(x1, fl, t.zt + 0.55, 'treppe', e), p1 = k(x1, fl + H / 2, zp, 'treppe', e)
      const p2 = k(x2, fl + H / 2, zp, 'treppe', e), kopf = k(x2, fl + H, t.zt + 0.6, 'treppe', e + 1)
      kanten.push([fuss, p1], [p1, p2], [p2, kopf])
    }
  }
  return { knoten, kanten }
}
