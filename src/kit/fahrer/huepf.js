// Fahrer für das Hüpfspiel (runHuepf, src/kit/huepf/): hüpft von Plattform zu Plattform bis ins Ziel-Portal.
// Liest nur öffentliche Werte: player() (pos, vel, grounded, ground, airJumps, airDash, dead, cp), huepf.level
// (parts, checkpoints, hazards, goal, start) und g.ergebnis; versetzt über huepf.teleport. Kein three, kein DOM.
//
//   const fahrer = huepfFahrer(api, { gott: true })
//   api.setInput(fahrer.eingabe()); api.step(1 / 60)
//
// Weg        die Plattformen in Listen-Reihenfolge des Levels (wie level.js seinen Laufweg legt), am Ende das Portal.
//            Unerreichbar Hohes (mehr als Sprung + Doppelsprung über der letzten Plattform, ohne Sprungkissen davor oder
//            Aufzug) fällt weg, ebenso alles hinter der Insel mit dem Portal. Sterne sammelt er nicht – das Ziel reicht.
// Erreicht   auf dem Teil stehen (Inseln, Blöcke, Scheiben …), Fahne: Checkpoint aktiv, Sprungkissen: darauf gelandet.
// Laufen     inp.dir = Weltrichtung zum Ziel; Stacheln und Drehbalken werden als Kreis umlaufen.
// Springen   vor einer Lücke (unter dem nächsten Schritt kein Boden auf Fußhöhe) oder vor einer Stufe. Ist das Ziel von
//            hier nicht zu schaffen und bewegt es sich (Fähre, Aufzug, Drehplanke, Bröckelplatte), wartet er stehend.
//            In der Luft: Doppelsprung, wenn er sonst zu kurz fällt, danach Dash.
// Sturz      das Spiel setzt ihn an den letzten Checkpoint, er macht ab dort weiter (zählt nicht als versetzt).
//            Drei Stürze am selben Ziel: dieses Ziel fällt weg (Bonus-Abstecher), außer es ist das letzte vor dem Portal.
// Hänger     4 s kein Meter näher ans Ziel (Warten zählt nicht): huepf.teleport an den nächsten Checkpoint – hinter dem
//            letzten an die Plattform vor dem Portal –, versetzt + 1. Ins Portal muss er immer selbst laufen.
// gott       ändert nichts: Stürze kosten hier nur Zeit.
// Fertig     g.ergebnis (Portal = 'sieg').

import { HERO } from '../huepf/data.js'

const DT = 1 / 60
const HAENGER_SEK = 4
const WARTEN_MAX = 12
const WEG = ['insel', 'block', 'scheibe', 'band', 'wackel', 'bruecke', 'trampolin', 'checkpoint']
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const rhoAt = (rho, a) => { const N = rho.length, f = ((a / (Math.PI * 2)) % 1 + 1) % 1 * N, i = Math.floor(f) % N; return rho[i] + (rho[(i + 1) % N] - rho[i]) * (f - Math.floor(f)) }

/** huepfFahrer(api, { seed, gott }) → Fahrer { eingabe, fertig, befreie, versetzt, lage } */
export function huepfFahrer(api) {
  const g = api.g, H = api.huepf
  const level = H?.level
  const inp = { dir: null, moveX: 0, moveY: 0, jump: false, dash: false }
  const P = { ...HERO, ...(api.spec?.player || {}) }
  let versetzt = 0, lageText = 'noch kein Schritt'

  // ---------- Geometrie der Teile (Oberkante, Grundfläche) ----------
  const oben = p => p.typ === 'trampolin' ? p.pos.y + 0.35 : p.typ === 'ziel' ? p.pos.y + 0.3 : p.typ === 'checkpoint' ? p.pos.y + 0.16 : p.pos.y
  const weg = p => p.crumble && (p.crumble.st === 'fall' || p.crumble.st === 'gone')
  // Abstand (m) des Punkts zur Grundfläche, ≤ 0 = darüber (rand > 0 verkleinert die Fläche)
  function aussen(p, x, z, rand = 0) {
    const dx = x - p.pos.x, dz = z - p.pos.z
    const cs = Math.cos(p.yaw || 0), sn = Math.sin(p.yaw || 0)
    const lx = dx * cs - dz * sn, lz = dx * sn + dz * cs
    switch (p.typ) {
      case 'insel': {
        const r = p.rho ? rhoAt(p.rho, Math.atan2(lz, lx)) : (p.spec?.r || 6)
        return Math.hypot(lx, lz) - r * 0.92 + rand
      }
      case 'block': case 'wackel': case 'band': {
        const [w, , d] = p.size || [3, 1, 3]
        const ax = Math.abs(lx) - w / 2 + rand, az = Math.abs(lz) - d / 2 + rand
        return ax > 0 && az > 0 ? Math.hypot(ax, az) : Math.max(ax, az)
      }
      case 'bruecke': {
        const b = p.spec?.bis, br = (p.spec?.breite || 1.8) / 2
        if (!b) return Infinity
        const bx = b[0] - p.base.x, bz = b[2] - p.base.z, l2 = bx * bx + bz * bz || 1
        const u = clamp(((x - p.pos.x) * bx + (z - p.pos.z) * bz) / l2, 0, 1)
        return Math.hypot(x - p.pos.x - bx * u, z - p.pos.z - bz * u) - br + rand
      }
      case 'scheibe': return Math.hypot(lx, lz) - (p.spec?.r || 1.8) + rand
      case 'trampolin': return Math.hypot(lx, lz) - (p.spec?.r || 1.1) + rand
      case 'ziel': return Math.hypot(lx, lz) - 2.4 + rand
      case 'checkpoint': return Math.hypot(lx, lz) - 0.8 + rand
      default: return Infinity
    }
  }
  const obenBei = (p, x, z) => {
    if (p.typ !== 'bruecke' || !p.spec?.bis) return oben(p)
    const b = p.spec.bis, bx = b[0] - p.base.x, bz = b[2] - p.base.z, l2 = bx * bx + bz * bz || 1
    const u = clamp(((x - p.pos.x) * bx + (z - p.pos.z) * bz) / l2, 0, 1)
    return p.pos.y + (b[1] - p.base.y) * u
  }
  const tragend = level ? level.parts.filter(p => WEG.includes(p.typ) || p.typ === 'ziel') : []
  // Höchste Oberkante unter (x, z) bis höchstens y + 0,5 – null = Leere
  function boden(x, z, y) {
    let best = null
    for (const p of tragend) {
      if (weg(p) || aussen(p, x, z) > 0) continue
      const t = obenBei(p, x, z)
      if (t <= y + 0.5 && (best === null || t > best)) best = t
    }
    return best
  }
  // Höhenbereich, den ein Teil erreicht (Aufzug, Fähre)
  const hubBereich = p => {
    let lo = p.base.y, hi = p.base.y
    for (const o of p.spec?.weg || []) { lo = Math.min(lo, p.base.y + (o[1] || 0)); hi = Math.max(hi, p.base.y + (o[1] || 0)) }
    return [lo, hi]
  }

  // ---------- Sprungweite ----------
  const g0 = P.gravity, fall = P.gravity * P.fallMul
  const vSprung = Math.sqrt(2 * g0 * P.jumpHeight), hMax = P.jumpHeight + (P.doubleJump ? P.doubleJumpHeight : 0)
  // Waagrechte Weite (m) für einen Höhenunterschied dy (Ziel minus Füße), mit Doppelsprung; -1 = zu hoch
  function weite(dy) {
    if (dy > hMax - 0.15) return -1
    let t = vSprung / g0, h = P.jumpHeight
    if (P.doubleJump) { const v2 = Math.sqrt(2 * g0 * P.doubleJumpHeight); t += v2 / g0; h += P.doubleJumpHeight }
    t += Math.sqrt(2 * Math.max(0, h - dy) / fall)
    return P.speed * t * 0.85
  }

  // ---------- Weg ----------
  const wegpunkte = []
  if (level) {
    let letzte = null
    const liste = level.parts.filter(p => WEG.includes(p.typ))
    for (let i = 0; i < liste.length; i++) {
      const p = liste[i]
      const [, hi] = hubBereich(p)
      const vorher = letzte ? hubBereich(letzte)[1] : level.start.y
      const kissen = letzte?.typ === 'trampolin' ? letzte.bounce ?? 7 : 0 // Sprungkissen wirft so hoch, wie seine Kraft sagt
      const zuHoch = p.typ !== 'checkpoint' && hi - vorher > hMax + 0.3 + kissen && !(p.spec?.weg?.length)
      if (zuHoch) continue
      wegpunkte.push(p)
      letzte = p
    }
    // Alles hinter der Plattform mit dem Portal fällt weg
    const gl = level.goal
    if (gl) {
      const i = wegpunkte.findLastIndex(p => p.typ !== 'checkpoint' && aussen(p, gl.pos.x, gl.pos.z) <= 0 && Math.abs(oben(p) - gl.pos.y) < 0.8)
      if (i >= 0) {
        // dahinter nur noch Fahnen, die auf derselben Plattform stehen
        const gp = wegpunkte[i], rest = wegpunkte.slice(i + 1).filter(p => p.typ === 'checkpoint' && aussen(gp, p.pos.x, p.pos.z) <= 0)
        wegpunkte.length = i + 1
        wegpunkte.push(...rest)
      }
      wegpunkte.push(gl.part || { typ: 'ziel', pos: gl.pos, base: gl.pos, yaw: 0 })
    }
  }
  const cpIndex = p => level.checkpoints.findIndex(c => c.part === p)
  const istZiel = p => p?.typ === 'ziel'
  let wi = 0
  const stuerzeAn = new Map()
  let warTot = false, bestD = Infinity, hangT = 0, wartT = 0, letzterCp = -1, wartet = false
  let sprungT = 0, loslassen = false, dashPuls = false

  function erreicht(p, pl) {
    if (!p || istZiel(p)) return false
    if (p.typ === 'checkpoint') { const i = cpIndex(p); return i >= 0 && pl.cp >= i }
    const f = pl.pos
    if (p.typ === 'trampolin') return aussen(p, f.x, f.z) < 0.3 && Math.abs(f.y - oben(p)) < 1.6
    return pl.grounded && pl.ground === p
  }
  // Nach dem Neustart an Checkpoint i: weiter mit dem Wegpunkt hinter dessen Fahne
  function abCheckpoint(i) {
    if (i < 0) return 0
    const j = wegpunkte.indexOf(level.checkpoints[i]?.part)
    return j >= 0 ? j + 1 : wi
  }

  function befreie() {
    const pl = api.player()
    if (!level || !pl || !H?.teleport) return false
    // nächster Checkpoint vor dem aktuellen Ziel, sonst die Plattform vor dem Portal
    let j = -1
    for (let k = wi; k < wegpunkte.length; k++) if (wegpunkte[k].typ === 'checkpoint') { j = k; break }
    if (j < 0) j = Math.max(0, wegpunkte.length - 2)
    const p = wegpunkte[j]
    if (!p || istZiel(p)) return false
    const cp = level.checkpoints.find(c => c.part === p)
    H.teleport(p.pos.x, oben(p) + 0.4, p.pos.z, cp?.yaw != null ? cp.yaw + Math.PI : null)
    versetzt++
    wi = j + (p.typ === 'checkpoint' ? 0 : 1)
    bestD = Infinity; hangT = 0; wartT = 0; wartet = false
    return true
  }

  // Steht an (x, z) etwas Hohes im Weg (Wand, Felsblock), das ihn auf Fußhöhe y aufhält?
  function wand(x, z, y) {
    for (const p of level.parts) {
      if (!p.size || weg(p) || aussen(p, x, z, -0.6) > 0) continue
      const top = oben(p)
      if (top > y + 0.6 && top - p.size[1] < y + 1.8) return true
    }
    return false
  }
  const frei = (x, z, y) => boden(x, z, y + 1) !== null && !wand(x, z, y)
  // Punkt, auf den er zuläuft: Ziel-Mitte, bei Gefahren auf dem Weg ein Umweg-Punkt neben dem Gefahrenkreis
  function laufPunkt(f, ziel) {
    let tx = ziel.x, tz = ziel.z
    for (const h of level.hazards || []) {
      if (Math.abs(h.pos.y - f.y) > 2.5) continue
      const R = h.hazard?.kind === 'feld' ? Math.hypot(h.hazard.w, h.hazard.d) / 2 + 0.55 : (h.hazard?.len || 7) / 2 + 0.75
      const ax = tx - f.x, az = tz - f.z, l2 = ax * ax + az * az
      if (l2 < 1e-6) continue
      const u = clamp(((h.pos.x - f.x) * ax + (h.pos.z - f.z) * az) / l2, 0, 1)
      const cx = f.x + ax * u, cz = f.z + az * u, d = Math.hypot(cx - h.pos.x, cz - h.pos.z)
      if (d >= R) continue
      // Ziel selbst im Kreis: Ziel vom Kreis weg an den Rand schieben (wenn dort Boden ist)
      if (Math.hypot(tx - h.pos.x, tz - h.pos.z) < R) {
        const n = Math.hypot(tx - h.pos.x, tz - h.pos.z) || 1, px = h.pos.x + (tx - h.pos.x) / n * (R + 0.4), pz = h.pos.z + (tz - h.pos.z) / n * (R + 0.4)
        if (frei(px, pz, f.y)) { tx = px; tz = pz; continue }
      }
      let nx = cx - h.pos.x, nz = cz - h.pos.z
      const nl = Math.hypot(nx, nz)
      if (nl < 1e-3) { nx = -az; nz = ax } // genau mittendurch: rechts herum
      const k = Math.hypot(nx, nz)
      for (const s of [1, -1]) {
        const px = h.pos.x + s * nx / k * (R + 0.5), pz = h.pos.z + s * nz / k * (R + 0.5)
        if (frei(px, pz, f.y)) { tx = px; tz = pz; break }
      }
    }
    return { x: tx, z: tz }
  }

  function eingabe() {
    inp.dash = false
    if (!level) return inp
    const pl = api.player()
    if (!pl) return inp
    // Sturz: warten, dann ab dem Checkpoint weiter
    if (pl.dead) {
      if (!warTot) { const z = wegpunkte[wi]; if (z) stuerzeAn.set(z, (stuerzeAn.get(z) || 0) + 1) }
      warTot = true; inp.dir = null; inp.jump = false
      return inp
    }
    if (warTot) {
      warTot = false
      wi = abCheckpoint(pl.cp)
      // dreimal am selben Ziel gestürzt: Abstecher überspringen (nie das letzte vor dem Portal)
      for (let n = 0; n < wegpunkte.length; n++) {
        const z = wegpunkte[wi]
        if (z && !istZiel(z) && wi < wegpunkte.length - 2 && (stuerzeAn.get(z) || 0) >= 3) wi++
        else break
      }
      bestD = Infinity; hangT = 0; wartet = false; wartT = 0
    }
    if (pl.cp > letzterCp) { letzterCp = pl.cp; const j = wegpunkte.indexOf(level.checkpoints[pl.cp]?.part); if (j >= wi) wi = j + 1 }
    // Erreichte Wegpunkte (auch ein paar voraus, z. B. nach einem weiten Sprung) überspringen
    for (let k = Math.min(wegpunkte.length - 1, wi + 3); k >= wi; k--) if (erreicht(wegpunkte[k], pl)) { wi = k + 1; bestD = Infinity; hangT = 0; wartet = false; wartT = 0; break }
    wi = Math.min(wi, wegpunkte.length - 1)
    const ziel = wegpunkte[wi]
    const f = pl.pos, zOben = obenBei(ziel, f.x, f.z), dy = zOben - f.y
    const rand = aussen(ziel, f.x, f.z, 0.45), d = Math.hypot(ziel.pos.x - f.x, ziel.pos.z - f.z)
    // Laufrichtung
    const lp = pl.grounded ? laufPunkt(f, ziel.pos) : { x: ziel.pos.x, z: ziel.pos.z }
    let rx = lp.x - f.x, rz = lp.z - f.z
    const rl = Math.hypot(rx, rz) || 1
    rx /= rl; rz /= rl
    let laufen = true, springen = false, gegen = null
    if (pl.grounded) {
      sprungT = 0; loslassen = false
      // Fährt das Ziel waagrecht (Fähre, Drehplanke), kann es sich im Flug entfernen: dann nur bei gut halber Weite springen.
      // Auf- und abfahrende Ziele und Bröckelplatten: warten, bis Höhe bzw. Platte passen.
      const waag = !!(ziel.spec?.dreh || ziel.spec?.weg?.some(o => o[0] || o[2]))
      const bewegt = waag || !!ziel.spec?.weg?.length || weg(ziel) || !!(pl.ground?.spec?.weg?.length || pl.ground?.spec?.dreh)
      const w = weite(dy) * (waag ? 0.6 : 1)
      const schafft = w >= 0 && !weg(ziel) && rand <= w
      if (wartet) {
        // einmal am Rand angehalten: stehen bleiben, bis es passt (kein Hin und Her)
        if (schafft || wartT >= WARTEN_MAX) wartet = false
      } else {
        const vorX = f.x + rx * 0.75, vorZ = f.z + rz * 0.75
        const b = boden(vorX, vorZ, f.y + 0.4)
        const luecke = rand > 0 && (b === null || b < f.y - 1.0)
        const stufe = rand > 0 && rand < 2.5 && dy > 0.3 && dy < hMax
        if ((luecke || stufe) && !schafft && bewegt && wartT < WARTEN_MAX) wartet = true
        else springen = luecke || stufe
      }
      if (wartet) {
        laufen = false
        // auf einem Förderband auf der Stelle laufen, sonst trägt es ihn vom Rand weg
        const gp = pl.ground
        if (gp?.band) { const sp = gp.band.tempo * (gp.mulNow ?? 1) / P.speed; gegen = [Math.sin(gp.yaw) * sp, Math.cos(gp.yaw) * sp] }
      }
      // Sprungtaste als Flanke: drücken, im nächsten Schritt am Boden loslassen
      inp.jump = springen && !inp.jump
      springen = false
    } else {
      // In der Luft: halten für volle Höhe, Doppelsprung wenn er sonst zu kurz kommt, danach Dash
      sprungT += DT
      const kommtAn = rand <= 0.2 || (boden(f.x + pl.vel.x * 0.25, f.z + pl.vel.z * 0.25, f.y) ?? -Infinity) >= zOben - 0.3
      // gleich unter ihm Boden (Landung, Sprungkissen): kein Doppelsprung – der würde den Wurf des Kissens überschreiben
      const unten = boden(f.x, f.z, f.y)
      const sinkt = pl.vel.y < 1.5 && sprungT > 0.12 && !(unten !== null && f.y - unten < 1.5)
      if (loslassen) { inp.jump = true; loslassen = false }
      else if (P.doubleJump && pl.airJumps > 0 && sinkt && !kommtAn && f.y < zOben + 1.2 && ziel.typ !== 'trampolin' && pl.vel.y > -14) { inp.jump = false; loslassen = true }
      else if (pl.airJumps === 0 && P.dash > 0 && pl.airDash > 0 && pl.vel.y < 0 && !kommtAn && rand > 1.5 && f.y > zOben - 0.3 && !dashPuls) { inp.dash = true; dashPuls = true }
      else inp.jump = pl.vel.y > -2 ? true : inp.jump
      if (pl.airDash > 0) dashPuls = false
      // Noch unter der Kante, steigt aber darüber (Sprungkissen): Abstand halten, sonst stößt er von unten an die Insel
      const scheitel = f.y + Math.max(0, pl.vel.y) ** 2 / (2 * g0)
      if (f.y < zOben + 0.3 && rand < 3 && pl.vel.y > 0 && scheitel > zOben + 0.6) { rx = -rx * 0.4; rz = -rz * 0.4 }
      // über dem Ziel: zur Mitte, nicht drüber hinaus
      else if (rand <= 0) { const l = Math.hypot(ziel.pos.x - f.x, ziel.pos.z - f.z); if (l > 0.05) { rx = (ziel.pos.x - f.x) / l; rz = (ziel.pos.z - f.z) / l } }
    }
    inp.dir = laufen ? [rx, rz] : gegen
    // Hänger: kein Fortschritt zum Ziel (Warten und Fliegen zählen nicht)
    const abst = Math.hypot(d, Math.max(0, dy))
    if (wartet) { wartT += DT; hangT = 0 }
    if (abst < bestD - 0.5) { bestD = abst; hangT = 0 } else if (!wartet) hangT += DT
    if (hangT > HAENGER_SEK) befreie()
    const name = istZiel(ziel) ? 'Portal' : ziel.typ === 'checkpoint' ? `Fahne ${cpIndex(ziel) + 1}` : ziel.typ
    lageText = `Ziel ${wi + 1}/${wegpunkte.length} (${name}) · ${d.toFixed(1)} m entfernt · Höhe ${f.y.toFixed(1)} m · Checkpoint ${pl.cp + 1}/${level.checkpoints.length} · ${g.deaths ?? 0} Stürze${wartet ? ' · wartet' : ''}`
    return inp
  }

  function fertig() {
    if (g.ergebnis) return g.ergebnis.geschafft ? 'sieg' : 'gescheitert'
    return null
  }

  return {
    eingabe, fertig, befreie,
    get versetzt() { return versetzt },
    lage: () => (level ? lageText : 'Level unbekannt (api.huepf fehlt)'),
    // für Tests: der geplante Weg
    weg: () => wegpunkte.map(p => ({ typ: p.typ, x: p.pos.x, y: oben(p), z: p.pos.z })),
  }
}
