// Wegenetz der Zu-Fuß-Laufzeit: Knoten aus einem Gitter über die Fläche, Gehwegen, Haustüren, Räumen und Treppen,
// Kanten per Sichtprüfung in Kniehöhe. Der Aufbau läuft über viele Schritte verteilt (budget Prüfungen je Schritt),
// damit der Start nicht ruckelt; bis fertig() wahr ist, laufen die Gegner wie früher (Direktlinie, Straßenachsen).
//   S.nav = baueNetz(S)                         meldet sich selbst an S.on('step') an
//   S.nav.route(von, zu, { verdeckt: true })    → [[x, y, z], …] samt Ziel, oder null ohne Verbindung
import { createNetz } from '../wegenetz.js'
import { hausKnoten } from './taktik.js'
import { G_WORLD, G_GLASS, qmask } from './kontext.js'

const ZELLE = 8          // Raster für die Suche nach Nachbarn (m)
const REICH = 13         // weiter auseinander liegende Knoten werden nicht verbunden
const NACHBARN = 6       // je Knoten höchstens so viele Sichtprüfungen zu den nächsten Nachbarn
const BREIT = 0.25       // halbe Körperbreite: zwei Strahlen links und rechts der Linie

export function baueNetz(S, { budget = 40 } = {}) {
  const { R, world } = S
  const netz = createNetz()
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const MASKE = qmask(G_WORLD | G_GLASS)
  const roh = [], fest = []            // Rohknoten außerhalb des Gitters { x, y, z, tag, starr, id } und feste Kanten [rohA, rohB]
  const xs = [], ys = [], zs = [], grad = [], feld = [], eltern = []
  const raster = new Map()             // Zelle → Knoten-IDs
  const gesehen = new Set()
  let phase = 0, zeiger = 0, kanten = 0
  let gx0 = 0, gz0 = 0, gdx = 0, gdz = 0, gnx = 0, gnz = 0, gy0 = null, gitter = new Int32Array(0) // Gitter: Lage und Knoten-ID je Platz (-1 = leer)

  // freie Bahn in Kniehöhe (Welt und Glas halten auf), versetzt um seit quer zur Linie
  function strahl(ax, ay, az, bx, by, bz, seit) {
    const dx = bx - ax, dy = by - ay, dz = bz - az, d = Math.hypot(dx, dy, dz)
    if (d < 0.05) return true
    const h = Math.hypot(dx, dz) || 1, qx = -dz / h * seit, qz = dx / h * seit
    ray.origin.x = ax + qx; ray.origin.y = ay + 0.5; ray.origin.z = az + qz
    ray.dir.x = dx / d; ray.dir.y = dy / d; ray.dir.z = dz / d
    return !world.castRay(ray, d, true, R.QueryFilterFlags.EXCLUDE_SENSORS, MASKE)
  }
  const begehbar = (ax, ay, az, bx, by, bz) => strahl(ax, ay, az, bx, by, bz, BREIT) && strahl(ax, ay, az, bx, by, bz, -BREIT)

  // ---------- Gitter festlegen, Rohknoten der Häuser und Gehwege sammeln (nur Rechnung) ----------
  function sammle() {
    const R0 = (x, y, z, tag, starr = false) => roh.push({ x, y, z, tag, starr, id: -1 }) - 1
    // Gitter über die ganze Fläche (2 m, bei großen Welten gröber): Straßen stehen voller Autos und Sperren, eine Kette
    // auf der Straßenachse reißt dort ständig, und die Lücken zwischen zwei Autos sind kaum breiter als ein Mann.
    // Punkte in Häusern ohne Innenleben, auf Autos oder Möbeln fallen beim Setzen weg.
    const half = S.half, b = S.bau?.bounds || { x0: -half, x1: half, z0: -half, z1: half }, rand = 3
    const lx = b.x1 - b.x0 - 2 * rand, lz = b.z1 - b.z0 - 2 * rand, g = Math.max(2, Math.sqrt(lx * lz / 7000))
    gnx = Math.max(1, Math.floor(lx / g) + 1); gnz = Math.max(1, Math.floor(lz / g) + 1)
    gdx = gnx > 1 ? lx / (gnx - 1) : 0; gdz = gnz > 1 ? lz / (gnz - 1) : 0
    gx0 = b.x0 + rand + (gnx > 1 ? 0 : lx / 2); gz0 = b.z0 + rand + (gnz > 1 ? 0 : lz / 2)
    gy0 = S.bau ? 0 : null; gitter = new Int32Array(gnx * gnz).fill(-1)
    const city = S.bau?.city
    for (const s of city?.spawns || []) if (s.art === 'gehweg' || s.art === 'hof') R0(s.pos[0], s.pos[1], s.pos[2], s.art)
    for (const h of S.bau?.houses || []) {
      if (!h.plan || !h.group) continue
      const p = h.group.position, zu = (h.doors || []).some(d => d.kind === 'haustuer' && d.locked)
      const hk = hausKnoten(h.plan, { x: p.x, y: p.y, z: p.z, yaw: h.group.rotation.y }, { zu }), ab = roh.length
      for (const k of hk.knoten) R0(k.x, k.y, k.z, k.tag, k.tag === 'treppe')
      for (const [a, b] of hk.kanten) fest.push([ab + a, ab + b])
      for (const s of h.spawns || []) if (s.pos) R0(s.pos[0], s.pos[1], s.pos[2], 'raum')
    }
  }
  // ---------- Knoten auf den Boden setzen; Hausknoten, die auf einem anderen landen, zusammenlegen ----------
  // y = null: offenes Gelände, Boden von oben. Rückgabe: Knoten-ID oder -1 (steht in einem Haus ohne Innenleben,
  // auf einem Auto oder Möbel – oder über einem Loch)
  function setze(x, y, z, tag, starr) {
    if (y == null) y = S.welt.groundY(x, z)
    else if (!starr) {
      const gy = S.welt.groundY(x, z, y + 1)
      if (gy - y > 0.45 || y - gy > 0.6) return -1
      y = gy
    }
    const cx = Math.floor(x / ZELLE), cz = Math.floor(z / ZELLE)
    if (!starr && tag !== 'feld' && tag !== 'tuer' && tag !== 'vortuer') for (let i = cx - 1; i <= cx + 1; i++) for (let j = cz - 1; j <= cz + 1; j++) {
      const l = raster.get((i + 4096) * 8192 + j + 4096); if (!l) continue
      for (const k of l) if (Math.abs(ys[k] - y) < 0.5 && Math.hypot(xs[k] - x, zs[k] - z) < 0.9) return k
    }
    const id = netz.knoten(x, y, z, tag); xs.push(x); ys.push(y); zs.push(z); grad.push(0); feld.push(tag === 'feld'); eltern.push(id)
    const key = (cx + 4096) * 8192 + cz + 4096; let l = raster.get(key); if (!l) raster.set(key, l = [])
    l.push(id)
    return id
  }
  // ---------- Kanten; nebenbei wächst der Zusammenhang (wer hängt mit wem zusammen) ----------
  function wurzel(a) { while (eltern[a] !== a) { eltern[a] = eltern[eltern[a]]; a = eltern[a] } return a }
  function verbinde(a, b) {
    if (!netz.kante(a, b)) return
    grad[a]++; grad[b]++; kanten++
    const ra = wurzel(a), rb = wurzel(b); if (ra !== rb) eltern[ra] = rb
  }
  function pruefe(a, b) { if (a >= 0 && b >= 0 && Math.abs(ys[a] - ys[b]) <= 0.9 && begehbar(xs[a], ys[a], zs[a], xs[b], ys[b], zs[b])) verbinde(a, b) }
  // Knoten außerhalb des Gitters (Türen, Räume, Treppen, Gehwege) suchen auf gleicher Höhe ihre nächsten Nachbarn:
  // vier im Gitter und sechs unter den übrigen – getrennt, sonst belegen die Punkte im eigenen Haus alle Plätze
  // und die Haustür hängt nicht am Gitter. Rückgabe: Zahl der Prüfungen.
  const nb = new Int32Array(NACHBARN), nd = new Float64Array(NACHBARN)
  function naechste(i, imGitter) {
    let n = 0
    const max = imGitter ? 4 : NACHBARN, cx = Math.floor(xs[i] / ZELLE), cz = Math.floor(zs[i] / ZELLE)
    for (let a = cx - 2; a <= cx + 2; a++) for (let b = cz - 2; b <= cz + 2; b++) {
      const l = raster.get((a + 4096) * 8192 + b + 4096); if (!l) continue
      for (const k of l) {
        if (k === i || feld[k] !== imGitter || Math.abs(ys[k] - ys[i]) > 0.9) continue
        const d = Math.hypot(xs[k] - xs[i], zs[k] - zs[i])
        if (d > REICH || (n === max && d >= nd[max - 1])) continue
        let p = n < max ? n++ : max - 1
        while (p > 0 && nd[p - 1] > d) { nb[p] = nb[p - 1]; nd[p] = nd[p - 1]; p-- }
        nb[p] = k; nd[p] = d
      }
    }
    let m = 0
    for (let p = 0; p < n; p++) {
      const k = nb[p], key = i < k ? i * 65536 + k : k * 65536 + i
      if (gesehen.has(key)) continue
      gesehen.add(key); m++; pruefe(i, k)
    }
    return m
  }

  // ---------- Aufbau in Scheiben: höchstens budget Prüfungen (Bodenstrahl oder Kante) je Schritt ----------
  // 1 Gitterknoten setzen · 2 Hausknoten setzen, feste Kanten · 3 Gitterkanten zu den Nachbarn rechts, unten und
  // schräg · 4 Hausknoten anbinden · danach Teilnetze zählen
  let insel = new Int32Array(0), haupt = -1 // insel[k] = Nummer des Teilnetzes, haupt = das größte
  function schritt() {
    if (phase > 4) return
    let rest = budget
    if (phase === 0) { sammle(); phase = 1; zeiger = 0; return }
    if (phase === 1) {
      for (; rest > 0 && zeiger < gitter.length; zeiger++, rest--) gitter[zeiger] = setze(gx0 + gdx * Math.floor(zeiger / gnz), gy0, gz0 + gdz * (zeiger % gnz), 'feld', false)
      if (zeiger >= gitter.length) { phase = 2; zeiger = 0 }
      return
    }
    if (phase === 2) {
      for (; rest > 0 && zeiger < roh.length; zeiger++, rest--) { const r = roh[zeiger]; r.id = setze(r.x, r.y, r.z, r.tag, r.starr) }
      if (zeiger >= roh.length) { for (const [a, b] of fest) if (roh[a].id >= 0 && roh[b].id >= 0) verbinde(roh[a].id, roh[b].id); phase = 3; zeiger = 0 }
      return
    }
    if (phase === 3) {
      for (; rest > 0 && zeiger < gitter.length; zeiger++) {
        const a = gitter[zeiger]; if (a < 0) continue
        const i = Math.floor(zeiger / gnz), j = zeiger % gnz, r = i + 1 < gnx
        if (r) { pruefe(a, gitter[zeiger + gnz]); rest-- }
        if (j + 1 < gnz) { pruefe(a, gitter[zeiger + 1]); rest-- }
        if (r && j + 1 < gnz) { pruefe(a, gitter[zeiger + gnz + 1]); rest-- }
        if (r && j > 0) { pruefe(a, gitter[zeiger + gnz - 1]); rest-- }
      }
      if (zeiger >= gitter.length) { phase = 4; zeiger = 0 }
      return
    }
    for (; rest > 0 && zeiger < roh.length; zeiger++) { const k = roh[zeiger].id; if (k >= 0 && !feld[k]) rest -= naechste(k, true) + naechste(k, false) }
    if (zeiger < roh.length) return
    // Zusammenhang: zwischen Autos bleiben kleine Inseln übrig; Wege beginnen und enden deshalb möglichst im selben Teilnetz
    insel = new Int32Array(xs.length); const zahl = new Int32Array(xs.length)
    let groesste = 0
    for (let k = 0; k < xs.length; k++) { const w = wurzel(k); insel[k] = w; if (grad[k] && ++zahl[w] > groesste) { groesste = zahl[w]; haupt = w } }
    phase = 5; roh.length = 0; fest.length = 0; gesehen.clear(); eltern.length = 0; gitter = new Int32Array(0); ab()
  }
  const ab = S.on('step', schritt)

  // ---------- Wege ----------
  // nächster Knoten auf der Etage von p, möglichst im Teilnetz wunsch und mit freier Bahn dorthin
  const kand = new Int32Array(4), kandD = new Float64Array(4)
  function einstieg(p, wunsch) {
    let n = 0
    const py = p.y ?? 0, cx = Math.floor(p.x / ZELLE), cz = Math.floor(p.z / ZELLE)
    for (let a = cx - 1; a <= cx + 1; a++) for (let b = cz - 1; b <= cz + 1; b++) {
      const l = raster.get((a + 4096) * 8192 + b + 4096); if (!l) continue
      for (const k of l) {
        if (!grad[k] || Math.abs(ys[k] - py) > 1.5) continue
        const d = Math.hypot(xs[k] - p.x, zs[k] - p.z) + 2 * Math.abs(ys[k] - py) + (insel[k] === wunsch ? 0 : 12) // auf der Treppe zählt die Höhe: nicht den Knoten ein Geschoss tiefer nehmen
        if (n === 4 && d >= kandD[3]) continue
        let i = n < 4 ? n++ : 3
        while (i > 0 && kandD[i - 1] > d) { kand[i] = kand[i - 1]; kandD[i] = kandD[i - 1]; i-- }
        kand[i] = k; kandD[i] = d
      }
    }
    for (let i = 0; i < n; i++) if (insel[kand[i]] === wunsch && begehbar(p.x, py, p.z, xs[kand[i]], ys[kand[i]], zs[kand[i]])) return kand[i]
    if (n) return kand[0]
    let best = -1, bd = Infinity // weit ab vom Netz: alle Knoten durchsehen
    for (let k = 0; k < xs.length; k++) {
      if (!grad[k] || Math.abs(ys[k] - py) > 1.5) continue
      const d = (xs[k] - p.x) ** 2 + (zs[k] - p.z) ** 2 + (insel[k] === wunsch ? 0 : 400)
      if (d < bd) { bd = d; best = k }
    }
    return best
  }
  // Flankenweg: Knoten, die der Spieler einsehen kann, kosten extra. Sicht je Knoten 1 s lang gemerkt.
  // Höchstens SICHT_JE_WEG neue Sichtprüfungen je Suche: danach gilt der alte Wert, und ein nie geprüfter Knoten als
  // einsehbar (vorsichtig). So bleibt eine Suche über eine offene Straße bei wenigen Strahlen statt mehreren hundert.
  const SICHT_JE_WEG = 64
  let sichtZeit = new Float32Array(0), sicht = new Uint8Array(0), sichtRest = 0
  const auge = { x: 0, y: 0, z: 0 }, punkt = { x: 0, y: 0, z: 0 }
  function strafe(a, b) {
    const dx = xs[b] - auge.x, dz = zs[b] - auge.z
    if (dx * dx + dz * dz > 1000) return 0
    const t = S.g.time
    if (!(t - sichtZeit[b] < 1) || t < sichtZeit[b]) {
      if (sichtRest > 0) {
        sichtRest--
        punkt.x = xs[b]; punkt.y = ys[b] + 1.2; punkt.z = zs[b]
        sicht[b] = S.welt.losTo(punkt, auge) ? 1 : 0; sichtZeit[b] = t
      } else if (sichtZeit[b] < -1) sicht[b] = 1
    }
    return sicht[b] ? 4 + 3 * Math.hypot(xs[b] - xs[a], ys[b] - ys[a], zs[b] - zs[a]) : 0
  }
  const strafOpt = { strafe }
  function route(von, zu, { verdeckt = false } = {}) {
    if (phase <= 4) return null
    let a = einstieg(von, haupt)
    if (a < 0) return null
    const b = einstieg(zu, insel[a])
    if (b < 0) return null
    if (insel[a] !== insel[b]) { a = einstieg(von, insel[b]); if (a < 0 || insel[a] !== insel[b]) return null }
    if (verdeckt) {
      if (sicht.length < xs.length) { sichtZeit = new Float32Array(xs.length).fill(-9); sicht = new Uint8Array(xs.length) }
      const pl = S.pl; auge.x = pl.pos.x; auge.y = pl.pos.y + 1.5; auge.z = pl.pos.z; sichtRest = SICHT_JE_WEG
    }
    const ids = netz.weg(a, b, verdeckt ? strafOpt : undefined)
    if (!ids) return null
    // Anfang kürzen: nicht erst zurück zum Einstieg laufen, wenn ein späterer Punkt schon frei erreichbar ist
    let i0 = 0
    const vy = von.y ?? 0
    for (let i = Math.min(2, ids.length - 1); i > 0; i--) {
      const k = ids[i]
      // nie in einen Treppenlauf hinein abkürzen: die Luftlinie ginge quer über die Stufen des anderen Laufs
      let quer = false
      for (let j = 0; j < i; j++) if (netz.tag(ids[j]) === 'treppe' && netz.tag(ids[j + 1]) === 'treppe') quer = true
      if (quer) continue
      if (Math.abs(ys[k] - vy) < 0.9 && begehbar(von.x, vy, von.z, xs[k], ys[k], zs[k])) { i0 = i; break }
    }
    const out = []
    for (let i = i0; i < ids.length; i++) out.push([xs[ids[i]], ys[ids[i]], zs[ids[i]]])
    out.push([zu.x, zu.y ?? ys[b], zu.z])
    return out
  }

  return {
    netz, schritt, route,
    fertig: () => phase > 4,
    /** Zahlen für Tests und Probespiel */
    info: () => ({ fertig: phase > 4, knoten: xs.length, kanten }),
  }
}
