// Gegner: Aufstellen, Sehen, Zustände (Patrouille → Alarm → Deckung/Seitwärts → Feuer), Schießen, Treffer, Wellen.
// Dazu: Wege über das Wegenetz (S.nav, navfoot.js), Trupps mit Rollen (taktik.js: einer hält nieder, einer flankiert
// verdeckt, der Rest rückt von Deckung zu Deckung vor), faire Treffer (erste Salve daneben, höchstens zwei zielen
// gleichzeitig), Granaten gegen Spieler, die in der Deckung bleiben, und Begleiter (Geisel), die folgen statt zu kämpfen.
import * as THREE from 'three/webgpu'
import { styleBase } from '../styles.js'
import { shadowsOn } from '../prefs.js'
import { WEAPONS, TYPEN, evalCount, squadFor, POW } from './data.js'
import { buildSoldier, vorbauen } from './soldier.js'
import { SCHILD } from './figur.js'
import { baueNetz } from './navfoot.js'
import { rollen, deckungsWert, trefferChance, willGranate, wurf } from './taktik.js'
import { G_WORLD, G_PLAYER, G_ENEMY, G_HEAD, G_PROP, G_GLASS, grp, qmask, clamp, lerp, wrap } from './kontext.js'

export function createKi(S) {
  const { R, world, spec, root, audio, hud, fx, sfx, fhud, g, enemies, coverPts, surfOf, carOf, byCol, rnd, W, size, E, call, spawn } = S
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const tmpA = new THREE.Vector3(), tmpB = new THREE.Vector3(), augeKi = new THREE.Vector3(), zielV = new THREE.Vector3()
  // Scratch: im Schritt wird nichts angelegt
  const ep = { x: 0, y: 0, z: 0 }, pA = { x: 0, y: 0, z: 0 }, pB = { x: 0, y: 0, z: 0 }, zielP = { x: 0, y: 0, z: 0 }, schub = { x: 0, y: 0, z: 0 }
  const schussZiel = new THREE.Vector3(), schussDir = new THREE.Vector3(), schussBis = new THREE.Vector3(), wurfAb = new THREE.Vector3()
  const wv = [0, 0, 0], VERDECKT = { verdeckt: true }, OFFEN = {}
  const begleiter = []                  // lebende Begleiter (ducken sich, wenn Kugeln nah vorbeigehen)
  const trupps = []                     // { key, alle: [e], m: [e im Gefecht], rollen: Map, t, granateAb }
  let autoTrupp = null, autoNr = 0, truppZeiger = 0, spawnNr = 0
  let planungen = 0, gezielte = 0, kampfN = 0, granateAb = 0, rufAb = 0, schattenAn = false
  // Wo der Spieler sich festgesetzt hat: Anker wandert erst nach 2,5 m mit; sek zählt nur, solange gekämpft wird
  const lageS = { ax: 0, az: 0, sek: 0, da: false }
  const lageR = { spieler: null }, lageD = { von: null, spieler: null, ich: null, zeit: 0, vor: false, zurueck: false }
  const tcIn = { dist: 0, quer: 0, deckung: 0, supp: false, genau: 0, salve: 0 }, wgIn = { sekInDeckung: 0, dist: 0, bahnFrei: false, sperre: false }
  const squad = W.squad || (styleBase(S.style()) === 'realistic' ? 'stadt' : 'wald')
  // area = [[x, z], …] (Ort daraus wählen, möglichst außer Sicht) · alert = weiß sofort, wo der Spieler ist · hunt = verliert die Spur nie
  // typ = 'soldat' | 'schwer' (Panzerplatten, lange Salven, langsam) | 'sturm' (schnell, drängt nach vorn) | 'schild' (Schild
  // vorn, von der Seite oder beim Schießen offen) | 'schuetze' (hält Abstand, blitzt vor jedem Schuss)
  // spec.enemies.uniform = { typ: { squad, name } }: eigene Uniform und Name je Typ
  // trupp = Name: wer denselben Namen trägt, teilt sich die Rollen (ohne Angabe: wer zusammen aufgestellt wird, zu viert)
  // begleiter = kämpft nicht, folgt e.folge (Objekt mit .pos, z. B. g.player) · später e.flieht = { x, z }: läuft dorthin
  const uniform = spec.enemies?.uniform || null
  if (uniform) vorbauen(new Set(Object.values(uniform).map(u => squadFor(u.squad, S.style()))), S.style(), S.quality() !== 'low')
  // zäh = Treffer bringen ihn nicht aus dem Tritt (Schildträger nur, solange der Schild hält)
  const zaeh = e => e.art.zaeh && !(e.art.schild && e.schildHp <= 0)
  function spawnEnemy({ pos, yaw, patrol, hp, squad: sq, hold, area, alert, hunt, typ, begleiter: begl = false, trupp } = {}) {
    const pl = S.pl
    const e0 = E(), T0 = TYPEN[typ] || TYPEN.soldat, uni = !begl && !sq && uniform?.[TYPEN[typ] ? typ : 'soldat'], TY = uni?.name ? { ...T0, name: uni.name } : T0
    sq ||= uni?.squad || TY.squad; hp ??= (e0.hp + g.wave * 6) * (TY.hp || 1)
    let x, z
    let y0 = null // pos: [x, z] (Boden von oben) oder [x, y, z] (z. B. im Haus, Boden unter y)
    if (pos?.length === 3) [x, y0, z] = pos
    else if (pos) [x, z] = pos
    else { const s = spawnPoint(area); x = s.x; z = s.z; if (s.y != null) y0 = s.y }
    const y = y0 != null ? S.welt.groundY(x, z, y0 + 1.2) : S.welt.groundY(x, z)
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(x, y + 0.82, z))
    const col = world.createCollider(R.ColliderDesc.capsule(0.45, 0.3).setCollisionGroups(grp(G_ENEMY)), body)
    const head = world.createCollider(R.ColliderDesc.ball(0.15).setTranslation(0, 0.81, 0).setSensor(true).setCollisionGroups(grp(G_HEAD)), body)
    const mesh = buildSoldier(S.style(), squadFor(sq || squad, S.style()), S.quality() === 'low' ? 1 : 2); mesh.scale.setScalar(TY.gross || 1); root.add(mesh)
    mesh.traverse(o => { if (o.isMesh) { o.castShadow = shadowsOn(S.quality()) && o.userData.castShadow !== false; o.receiveShadow = shadowsOn(S.quality()) } })
    const yy = yaw != null ? yaw * Math.PI / 180 : Math.atan2(pl.pos.x - x, pl.pos.z - z)
    const e = {
      type: 'enemy', alive: true, typ: TYPEN[typ] ? typ : 'soldat', art: TY, hp, maxHp: hp, body, col, head, mesh, pos: new THREE.Vector3(x, y, z), vel: new THREE.Vector3(), vy: 0,
      yaw: yy, wantYaw: yy, state: 'patrol', t: 0, react: 0, patrol: (patrol || []).map(([a, b]) => new THREE.Vector3(a, 0, b)), pi: 0, hold: !!hold,
      fireCd: 1 + rnd(), burst: 0, seeT: 0, sees: false, lookT: (spawnNr++ % 9) / 60, last: null, cover: null, crouch: 0, crouched: false, strafe: rnd() < 0.5 ? 1 : -1, decideT: (spawnNr % 7) * 0.05, stuck: 0, goal: null,
      anim: { walk: 0, phase: rnd() * 6, crouch: 0, aim: 0, pitch: 0, hitT: 0, hitSide: 1, hitDir: null, dead: 0, deadDir: 1, deadSide: 0, deadVar: 0, sprint: 0, lean: 0, blind: 0, throw: 0, blitz: 0, schatten: true, zeit: 0, eigen: rnd() * 6, offen: 0, schildWeg: 0, stoss: 0, glanz: 0 },
      deadT: 0, flashT: 0, tags: new Set(),
      prev: new THREE.Vector3(x, y, z), prevYaw: yy, squad: sq || squad, hunt: !!hunt, huntT: 0, route: null, routeT: 0, lostT: 99, dodgeT: -1, dodgeS: 1, blockN: 0, flank: Math.floor(rnd() * 3) - 1,
      begleiter: !!begl, folge: null, flieht: null, trupp: null, rolle: null, supp: 0,
      weg: null, wi: 0, planT: 0, wzx: 0, wzy: 0, wzz: 0, fox: 0, foz: 0, flankT: 0,     // Weg übers Netz, Flankenziel
      schildHp: TY.schild || 0, schildMax: TY.schild || 0, offenT: 0, druck: 0, ladeT: 0, // Schild, Vorlauf des Scharfschützen
      zielBis: 0, zielAb: 0, salveN: 0, blindT: 0, wurfT: 0, wurfCd: 0, wurfV: null,     // Zielen, Blindfeuer, Wurf
    }
    if (begl) { e.state = 'begleiter'; begleiter.push(e) }
    else if (!e0.infected) {
      let t = null
      if (trupp != null) { t = trupps.find(q => q.key === trupp); if (!t) trupps.push(t = neuerTrupp(trupp)) }
      else { if (!autoTrupp || autoTrupp.alle.length >= 4 || g.time - autoTrupp.zeit > 1 || !trupps.includes(autoTrupp)) trupps.push(autoTrupp = neuerTrupp('auto' + ++autoNr)); t = autoTrupp }
      t.alle.push(e); e.trupp = t
    }
    byCol.set(col.handle, { e, head: false }); byCol.set(head.handle, { e, head: true })
    enemies.add(e); listeAlt = true
    if (alert) alertEnemy(e, pl.pos, 0.2 + rnd() * 0.5)
    return e
  }
  const neuerTrupp = key => ({ key, alle: [], m: [], rollen: new Map(), t: -9, granateAb: 0, zeit: g.time })
  const ecc = world.createCharacterController(0.02) // Gegner
  ecc.setUp({ x: 0, y: 1, z: 0 }); ecc.enableAutostep(0.4, 0.1, false); ecc.enableSnapToGround(0.4); ecc.setMaxSlopeClimbAngle(50 * Math.PI / 180); ecc.setSlideEnabled(true)
  // Wellen-Gegner: enemies.spawns ([x, z] oder [x, y, z]) · Stadt: Gehweg-/Hof-Plätze des Viertels · sonst Zufall auf dem Boden
  // (nie auf Dächern: Punkte über Gebäuden fallen weg), bevorzugt weit weg und außer Sicht
  function spawnPoint(area) {
    const pl = S.pl
    let list = area?.length ? area : spec.enemies?.spawns, own = !!list?.length
    if (!own && S.bau?.city) list = S.bau.city.spawns.filter(s => s.art === 'gehweg' || s.art === 'hof').map(s => s.pos)
    const b = S.bau?.bounds, m = (W.rand ?? 2) + 2
    const rx = () => b ? b.x0 + m + rnd() * (b.x1 - b.x0 - 2 * m) : (rnd() - 0.5) * (size - 8)
    const rz = () => b ? b.z0 + m + rnd() * (b.z1 - b.z0 - 2 * m) : (rnd() - 0.5) * (size - 8)
    let best = null, bestS = -1
    for (let k = 0; k < 24; k++) {
      const c = list?.length ? list[Math.floor(rnd() * list.length)] : [rx(), rz()]
      const x = c[0], z = c[c.length - 1], d = Math.hypot(x - pl.pos.x, z - pl.pos.z)
      if (!own && d < 22) continue
      const gy = c.length === 3 ? S.welt.groundY(x, z, c[1] + 1.2) : S.welt.groundY(x, z)
      if (!own && !list?.length && S.bau && gy > 0.6) continue // Dach/Gebäude
      let blocked = false
      world.intersectionsWithShape({ x, y: gy + 0.9, z }, { x: 0, y: 0, z: 0, w: 1 }, new R.Capsule(0.45, 0.32), () => { blocked = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PLAYER))
      // wer im selben Schritt aufgestellt wurde, steht noch nicht in der Abfrage: Abstand zu allen Lebenden selbst prüfen
      for (const o of enemies) if (o.alive && Math.abs(o.pos.y - gy) < 2 && Math.hypot(o.pos.x - x, o.pos.z - z) < 1.3) { blocked = true; break }
      if (blocked) continue
      const hidden = !S.welt.losTo({ x, y: gy + 1.5, z }, S.bewegung.eyePos(tmpB))
      const s = d + (hidden ? 40 : 0) + rnd() * 5
      if (s > bestS) { bestS = s; best = { x, y: gy, z } }
    }
    return best || (area?.length ? { x: area[0][0], z: area[0][area[0].length - 1] } : { x: -spawn.x, z: -spawn.z })
  }
  // Weg durch die Stadt: über die Straßenachsen (Kreuzung für Kreuzung) statt quer in die Häuser hinein
  let axes = null
  function streetRoute(e, to) {
    const st = S.bau?.city?.strassen; if (!st?.length) return []
    if (!axes) { const xs = new Set(), zs = new Set(); for (const s of st) s.a[0] === s.b[0] ? xs.add(s.a[0]) : zs.add(s.a[1]); axes = { xs: [...xs], zs: [...zs] } }
    const next = (l, v) => l.reduce((b, a) => Math.abs(a - v) < Math.abs(b - v) ? a : b, l[0] ?? v)
    const at = p => { const x = next(axes.xs, p.x), z = next(axes.zs, p.z), dx = Math.abs(x - p.x), dz = Math.abs(z - p.z); return { x, z, v: dx <= dz, d: Math.min(dx, dz) } }
    const A = at(e.pos), B = at(to), out = [], j = e.flank * 2.2
    const push = (x, z) => out.push(new THREE.Vector3(x + j, 0, z + j))
    if (A.d > 7) A.v ? push(A.x, e.pos.z) : push(e.pos.x, A.z) // aus Hof/Haus erst auf die Straße
    if (A.v && B.v) { if (A.x !== B.x) { const z = axes.zs.reduce((b, a) => Math.abs(a - e.pos.z) + Math.abs(a - to.z) < Math.abs(b - e.pos.z) + Math.abs(b - to.z) ? a : b); push(A.x, z); push(B.x, z) } }
    else if (!A.v && !B.v) { if (A.z !== B.z) { const x = axes.xs.reduce((b, a) => Math.abs(a - e.pos.x) + Math.abs(a - to.x) < Math.abs(b - e.pos.x) + Math.abs(b - to.x) ? a : b); push(x, A.z); push(x, B.z) } }
    else A.v ? push(A.x, B.z) : push(B.x, A.z)
    return out
  }
  // Letzte bekannte Stelle des Spielers: je Gegner ein Vektor, der nur überschrieben wird
  function merke(e, p) { if (e.last) e.last.set(p.x, p.y, p.z); else e.last = new THREE.Vector3(p.x, p.y, p.z) }
  function alertEnemy(e, from, delay = null) {
    if (!e.alive || e.begleiter) return
    merke(e, from)
    if (e.state === 'patrol') {
      S.stats.alarme++; e.state = 'alert'; e.react = delay ?? E().reaction * (0.7 + rnd() * 0.6); e.hold = false
      if (!E().infected && g.time > rufAb) { rufAb = g.time + 4; sfx.ruf?.('kontakt', e.pos) }
    }
  }
  // Deckung suchen: Raster über die Deckungspunkte (Zellen 8 m), die 12 besten nach deckungsWert, dann erst Sichtprüfungen.
  // rolle 'vor' zieht Punkte näher am Spieler vor, 'halten' (Rückzug) Punkte weiter weg.
  const zellen = new Map(), kandP = new Array(12).fill(null), kandW = new Float64Array(12)
  let rasterN = -1
  const zkey = (cx, cz) => (cx + 4096) * 8192 + cz + 4096
  function findCover(e, rolle = e.rolle) {
    if (!E().cover) return null
    if (rasterN !== coverPts.length) {
      zellen.clear(); rasterN = coverPts.length
      for (const c of coverPts) { const k = zkey(Math.floor(c.x / 8), Math.floor(c.z / 8)); let l = zellen.get(k); if (!l) zellen.set(k, l = []); l.push(c) }
    }
    const pp = S.pl.pos
    lageD.von = e.pos; lageD.spieler = pp; lageD.ich = e; lageD.zeit = g.time; lageD.vor = rolle === 'vor'; lageD.zurueck = rolle === 'halten'
    let n = 0
    const cx = Math.floor(e.pos.x / 8), cz = Math.floor(e.pos.z / 8)
    for (let a = cx - 2; a <= cx + 2; a++) for (let b = cz - 2; b <= cz + 2; b++) {
      const l = zellen.get(zkey(a, b)); if (!l) continue
      for (let i = 0; i < l.length; i++) {
        const w = deckungsWert(l[i], lageD)
        if (w === -Infinity || (n === 12 && w <= kandW[11])) continue
        let p = n < 12 ? n++ : 11
        while (p > 0 && kandW[p - 1] < w) { kandP[p] = kandP[p - 1]; kandW[p] = kandW[p - 1]; p-- }
        kandP[p] = l[i]; kandW[p] = w
      }
    }
    for (let i = 0; i < n; i++) {
      const c = kandP[i], y = c.y ?? S.welt.groundY(c.x, c.z)
      pA.x = c.x; pA.z = c.z; pB.x = pp.x; pB.z = pp.z
      pA.y = y + Math.min(0.95, (c.h ?? 1.2) - 0.15); pB.y = pp.y + 1.2
      if (S.welt.losTo(pA, pB)) continue                       // geduckt muss man verdeckt sein
      pA.y = y + 1.22; pB.y = pp.y + 1.25
      if (!S.welt.losTo(pA, pB)) continue                      // im Stehen muss man drüberschießen können
      return c
    }
    return null
  }
  // ---------- Je Schritt einmal (vor allen Gegnern): Netz, Zähler, Lage des Spielers, Rollen ----------
  S.on('step', dt => {
    const pl = S.pl; if (!pl) return
    if (!S.nav) S.nav = baueNetz(S, { budget: 80 })
    planungen = 0; schattenAn = shadowsOn(S.quality())
    gezielte = 0; let kampf = 0
    for (const e of enemies) { if (!e.alive || e.begleiter) continue; if (e.zielBis > g.time) gezielte++; if (e.state === 'combat' || e.state === 'cover') kampf++ }
    kampfN = kampf
    if (!lageS.da || Math.hypot(pl.pos.x - lageS.ax, pl.pos.z - lageS.az) > 2.5) { lageS.da = true; lageS.ax = pl.pos.x; lageS.az = pl.pos.z; lageS.sek = 0 }
    else if (kampf && pl.alive) lageS.sek += dt
    // Rollen: reihum ein Trupp je Schritt, jeder alle 2 s
    if (!trupps.length) return
    truppZeiger = (truppZeiger + 1) % trupps.length
    const t = trupps[truppZeiger]
    if (g.time - t.t < 2) return
    t.t = g.time; t.m.length = 0
    let k = 0
    for (let i = 0; i < t.alle.length; i++) { const e = t.alle[i]; if (!e.alive) { e.rolle = null; continue } t.alle[k++] = e; if ((e.state === 'combat' || e.state === 'cover') && !e.flieht) t.m.push(e); else e.rolle = null }
    t.alle.length = k
    if (!k) { trupps.splice(truppZeiger, 1); return }
    if (!t.m.length) return
    lageR.spieler = pl.pos; rollen(t.m, lageR, t.rollen)
    for (let i = 0; i < t.m.length; i++) {
      const e = t.m[i], neu = t.rollen.get(e)
      if (neu === e.rolle) continue
      e.rolle = neu; e.decideT = Math.min(e.decideT, 0.2 + rnd() * 0.3)
      if (neu === 'flanke') { // Ziel 11 m seitlich des Spielers, auf der Seite, auf der dieser Gegner schon steht
        const dx = pl.pos.x - e.pos.x, dz = pl.pos.z - e.pos.z, l = Math.hypot(dx, dz) || 1
        let mx = 0, mz = 0; for (const o of t.m) { mx += o.pos.x; mz += o.pos.z } mx /= t.m.length; mz /= t.m.length
        const seite = ((e.pos.x - mx) * -dz + (e.pos.z - mz) * dx) >= 0 ? 1 : -1
        e.fox = -dz / l * 11 * seite; e.foz = dx / l * 11 * seite; e.flankT = 14; e.weg = null; e.planT = 0
      }
    }
  })
  // Nächster Punkt auf dem Weg übers Netz zum Ziel (zielV) – oder null: kein Netz, kein Weg oder schon da.
  // Neu geplant wird je Gegner höchstens alle 0,6 s und insgesamt höchstens zweimal je Schritt.
  function wegZiel(e, tx, ty, tz, verdeckt, dt) {
    const nav = S.nav
    if (!nav || !nav.fertig()) return null
    e.planT -= dt
    const alt = !e.weg || Math.hypot(e.wzx - tx, e.wzz - tz) > 3 || Math.abs(e.wzy - ty) > 1.5
    if (alt && e.planT <= 0 && planungen < 2) {
      planungen++; e.planT = 0.6 + rnd() * 0.3
      zielP.x = tx; zielP.y = ty; zielP.z = tz
      e.weg = nav.route(e.pos, zielP, verdeckt ? VERDECKT : OFFEN); e.wi = 0; e.wzx = tx; e.wzy = ty; e.wzz = tz
      if (!e.weg) e.planT = 1.5
    }
    const w = e.weg; if (!w) return null
    while (e.wi < w.length) {
      const p = w[e.wi]
      if (Math.hypot(p[0] - e.pos.x, p[2] - e.pos.z) < (e.wi === w.length - 1 ? 0.5 : 0.75) && Math.abs(p[1] - e.pos.y) < 1.3) e.wi++; else break
    }
    if (e.wi >= w.length) return null
    const p = w[e.wi]
    return zielV.set(p[0], p[1], p[2])
  }
  // Hindernis voraus? Strahl in Kniehöhe, um a gedreht; 9 = frei
  function voraus(e, ux, uz, a, gl) {
    const c = Math.cos(a), s = Math.sin(a)
    ray.origin.x = e.pos.x; ray.origin.y = e.pos.y + 0.6; ray.origin.z = e.pos.z
    ray.dir.x = ux * c + uz * s; ray.dir.y = 0; ray.dir.z = -ux * s + uz * c
    const h = world.castRay(ray, Math.min(2.4, gl), true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return h ? h.timeOfImpact : 9
  }
  // Granate: nur wenn der Spieler seit über 4 s an derselben Stelle sitzt, die Bahn frei ist und keine Sperre läuft
  // (je Trupp 12 s, insgesamt 5 s, auf „leicht“ nie). Der Wurf selbst kommt 0,3 s später aus der Hand.
  function pruefeWurf(e, dist) {
    const t = e.trupp, pl = S.pl
    if (!t || g.time < e.wurfCd || g.schwierigkeit === 'leicht') return
    e.wurfCd = g.time + 1.2
    const sperre = g.time < t.granateAb || g.time < granateAb || e.lostT > 6 || !!e.art.nah || !!e.flieht
    if (sperre || lageS.sek <= 4 || dist < 8 || dist > 30) return
    const T = clamp(dist / 12, 0.9, 1.7), yaw = Math.atan2(lageS.ax - e.pos.x, lageS.az - e.pos.z)
    pA.x = e.pos.x + Math.sin(yaw) * 0.5; pA.y = e.pos.y + 1.75; pA.z = e.pos.z + Math.cos(yaw) * 0.5
    const zx = lageS.ax + (rnd() - 0.5) * 2.4, zz = lageS.az + (rnd() - 0.5) * 2.4, zy = pl.pos.y + 0.2
    // Nicht auf die Geisel: steht ein Begleiter im Wirkkreis, bleibt die Granate am Gürtel
    for (const b of enemies) if (b.begleiter && b.alive && Math.hypot(b.pos.x - zx, b.pos.z - zz) < 8) return
    wurf(zx - pA.x, zy - pA.y, zz - pA.z, T, wv)
    pB.x = pA.x + wv[0] * T / 2; pB.y = pA.y + wv[1] * T / 2 - 0.5 * 9.81 * (T / 2) ** 2; pB.z = pA.z + wv[2] * T / 2
    let frei = S.welt.losTo(pA, pB)
    if (frei) { pA.x = zx; pA.y = zy + 0.4; pA.z = zz; frei = S.welt.losTo(pB, pA) }
    wgIn.sekInDeckung = lageS.sek; wgIn.dist = dist; wgIn.bahnFrei = frei; wgIn.sperre = sperre
    if (!willGranate(wgIn)) return
    t.granateAb = g.time + 12; granateAb = g.time + 5
    e.wurfT = 0.3; e.anim.throw = 1; e.wantYaw = yaw; e.fireCd = Math.max(e.fireCd, 0.9)
    if (!e.wurfV) e.wurfV = new THREE.Vector3()
    e.wurfV.set(wv[0], wv[1], wv[2])
    sfx.ruf?.('granate', e.pos); hud.toast?.('Granate!', 900)
  }
  function stepEnemy(e, dt) {
    const pl = S.pl
    const e0 = E()
    if (!e.alive) {
      e.deadT += dt; e.anim.dead = Math.min(1.2, e.anim.dead + dt * 1.6); e.anim.blitz = 0; e.anim.glanz = 0
      if (e.deadT > 14) { e.pos.y -= dt * 0.25; if (e.deadT > 18) removeEnemy(e) }
      return
    }
    e.t += dt; e.anim.hitT -= dt; e.flashT -= dt; e.anim.blitz -= dt; e.blindT -= dt; e.supp = zaeh(e) ? 0 : Math.max(0, (e.supp || 0) - dt)
    const pe = S.bewegung.eyePos(augeKi)
    ep.x = e.pos.x; ep.y = e.pos.y + (e.crouched ? 1.05 : 1.55); ep.z = e.pos.z
    const dx = pl.pos.x - e.pos.x, dz = pl.pos.z - e.pos.z, dist = Math.hypot(dx, dz)
    e.anim.schatten = schattenAn && dist < 40
    // Sehen (gestaffelt, alle 0,15 s)
    e.lookT -= dt
    if (e.lookT <= 0) {
      e.lookT = 0.15
      if (!e.begleiter) {
        const face = Math.abs(wrap(Math.atan2(dx, dz) - e.yaw))
        const inView = pl.alive && dist < e0.sight * (pl.crouched ? 0.75 : 1) && (face < 1.15 || dist < 7 || e.state !== 'patrol')
        e.sees = inView && S.welt.losTo(ep, pe)
        if (inView && !e.sees) { pA.x = pl.pos.x; pA.y = pl.pos.y + 0.9; pA.z = pl.pos.z; e.sees = S.welt.losTo(ep, pA) }
      }
    }
    if (e.sees) { e.seeT += dt; merke(e, pl.pos); e.lostT = 0; e.route = null; e.routeT = 0 }
    else {
      e.seeT = 0; e.lostT += dt
      if (e.lostT > 3) e.salveN = 0 // Sicht verloren: beim nächsten Mal muss er sich wieder einschießen
      if (e.hunt && e.state !== 'patrol' && (e.huntT -= dt) <= 0) { e.huntT = 3 + rnd() * 2; merke(e, pl.pos) }
    }
    const weit = !e0.infected && !e.sees && !!e.last && Math.hypot(e.last.x - e.pos.x, e.last.z - e.pos.z) > 12 // unterwegs zum Einsatzort
    if (e.flieht && (e.state === 'patrol' || e.state === 'alert')) { e.state = 'combat'; e.hold = false }
    // Zustände
    let goal = null, speed = 0, faceTo = null, wantCrouch = false, aufWeg = false, eilt = false, pinned = false, spaeht = false
    if (e.begleiter) {
      // Begleiter: folgt mit gut 2 m Abstand, duckt sich unter Beschuss, kämpft nie
      const f = e.folge?.pos
      wantCrouch = e.supp > 0
      if (f) {
        const d = Math.hypot(f.x - e.pos.x, f.z - e.pos.z)
        if (d > 2.4 || Math.abs(f.y - e.pos.y) > 1.5) {
          goal = wegZiel(e, f.x, f.y, f.z, false, dt); aufWeg = !!goal
          if (!goal) goal = zielV.set(f.x, f.y, f.z)
          speed = (d > 7 ? 5.4 : d > 3.6 ? 3.6 : 2.2) * (wantCrouch ? 0.6 : 1); eilt = d > 7
        } else { faceTo = f; e.weg = null }
      }
    } else if (e0.infected) {
      // Nahkampfangriff nur bei freier Sicht. Bei Hindernissen seitlich ausweichen.
      e.fireCd -= dt
      faceTo = pl.pos
      speed = e0.speed * (e.runner ? 1.48 : 1)
      goal = pl.pos
      if (e.stuck > 0.22) e.detour = 0.65
      if (e.detour > 0) {
        e.detour -= dt
        goal = zielV.set(e.pos.x + dz * e.strafe, 0, e.pos.z - dx * e.strafe)
      }
      if (dist < 1.48 && Math.abs(pl.pos.y - e.pos.y) < 1.5 && pl.alive && S.welt.losTo(ep, pe)) {
        speed = 0
        if (e.fireCd <= 0) {
          e.fireCd = 1.1; e.anim.swipe = 0.42
          S.bewegung.hurtPlayer(e0.damage, e, 'Infizierter')
        }
      }
      e.anim.swipe = Math.max(0, (e.anim.swipe || 0) - dt)
    } else if (e.state === 'patrol') {
      if (e.sees && e.seeT > 0.12) alertEnemy(e, pl.pos)
      if (!e.hold && e.patrol.length) {
        const t = e.patrol[e.pi % e.patrol.length]
        if (Math.hypot(t.x - e.pos.x, t.z - e.pos.z) < 0.8) { e.pi++; e.wait = 1 + rnd() * 2 }
        if ((e.wait -= dt) <= 0) { goal = t; speed = 1.45 }
      } else if (rnd() < dt * 0.3) e.wantYaw = e.yaw + (rnd() - 0.5) * 2
    } else if (e.state === 'alert') {
      faceTo = e.last; e.react -= dt
      if (e.react <= 0) { e.state = 'combat'; e.decideT = Math.min(e.decideT, rnd() * 0.2); e.fireCd = 0.15 + rnd() * 0.3 }
    } else {
      faceTo = e.last || pl.pos
      const rolle = e.rolle
      // Flanke läuft, solange das Ziel seitlich des Spielers noch nicht erreicht ist (höchstens 14 s)
      e.flankT -= dt
      const fx0 = e.last ? e.last.x + e.fox : 0, fz0 = e.last ? e.last.z + e.foz : 0
      const flankt = rolle === 'flanke' && e.flankT > 0 && !!e.last && !!S.nav?.fertig() && Math.hypot(fx0 - e.pos.x, fz0 - e.pos.z) > 4
      if (rolle === 'flanke' && !flankt) e.flankT = 0
      e.decideT -= dt
      if (e.flieht) {
        if (e.cover) { if (e.cover.used === e) e.cover.used = null; e.cover = null }
        e.state = 'combat'
      } else if (e.decideT <= 0) {
        e.decideT = 1.8 + rnd() * 2
        if (e.cover && e.cover.used === e) e.cover.used = null
        e.cover = null
        const zurueck = rolle === 'halten' && !(e.schildHp > 0), derb = zaeh(e) || e.art.nah
        if (flankt) { e.state = 'combat'; e.decideT = 1 }
        else if (weit && !(e.supp > 0) && !zurueck) { e.state = 'combat'; e.decideT = 0.6 } // erst hinlaufen, dann kämpfen
        else if (e.hunt && dist > 16 && !(e.supp > 0) && !zurueck && e.hp >= e.maxHp * 0.75) { e.state = 'combat'; e.decideT = 0.8 } // Jäger rückt ohne Beschuss zügig bis auf 12 m heran
        else if (!(e.schildHp > 0) && (zurueck || (rolle === 'vor' && !derb) || (!derb && e.hp < e.maxHp * 0.75) || e.supp > 0 || rnd() < (derb ? 0.25 : e.art.fern ? 0.85 : 0.65)) && (e.cover = findCover(e, rolle))) {
          e.cover.used = e; e.state = 'cover'; e.peekT = 1.2 + rnd()
          e.decideT = zurueck ? 6 + rnd() * 3 : rolle === 'vor' ? 2.6 + rnd() * 1.6 : 4 + rnd() * 3 // vorrücken: kurz halten, dann zur nächsten Deckung
        }
        else { e.state = 'combat'; e.strafe = rnd() < 0.5 ? -e.strafe : e.strafe }
      }
      if (e.flieht) {
        // Flucht: zum Fluchtpunkt rennen, höchstens blind zurückschießen
        const fd = Math.hypot(e.flieht.x - e.pos.x, e.flieht.z - e.pos.z)
        if (fd > 1.5) {
          const fy = e.flieht.y ?? e.pos.y
          goal = wegZiel(e, e.flieht.x, fy, e.flieht.z, false, dt); aufWeg = !!goal
          if (!goal) goal = zielV.set(e.flieht.x, fy, e.flieht.z)
          speed = e0.speed * 1.35; eilt = true
        }
      } else if (e.wurfT > 0) {
        // Wurf: stehen bleiben, zum Ziel drehen, nach 0,3 s fliegt die Granate
        faceTo = null
        if ((e.wurfT -= dt) <= 0) {
          wurfAb.set(e.pos.x + Math.sin(e.yaw) * 0.5, e.pos.y + 1.75, e.pos.z + Math.cos(e.yaw) * 0.5)
          S.waffen.wirf(wurfAb, e.wurfV, { src: e })
        }
      } else if (e.state === 'cover' && e.cover) {
        const c = e.cover, dc = Math.hypot(c.x - e.pos.x, c.z - e.pos.z)
        if (dc > 0.45) {
          goal = dc > 5 ? wegZiel(e, c.x, c.y ?? e.pos.y, c.z, false, dt) : null; aufWeg = !!goal
          if (!goal) goal = zielV.set(c.x, 0, c.z)
          speed = e0.speed * 1.1
        } else {
          e.peekT -= dt
          // unter Beschuss unten bleiben – aber höchstens ~2 s am Stück, dann kurz hoch und zurückschießen
          e.upT = Math.max(0, (e.upT || 0) - dt)
          pinned = e.supp > 0.4 && e.upT <= 0
          if (pinned) { e.pinT = (e.pinT || 0) + dt; if (e.pinT > 2.2) { e.pinT = 0; e.upT = 1.2 + rnd() * 0.5 } } else e.pinT = Math.max(0, (e.pinT || 0) - dt)
          wantCrouch = (e.peekT > 0 && e.upT <= 0) || pinned
          spaeht = wantCrouch && !pinned && e.peekT < 0.45 // kurz vor dem Hochkommen: seitlich aus der Deckung schauen
          if (e.peekT < (e.art.fern ? -2.6 : -1.3) - rnd() * 0.4 && e.ladeT <= 0) e.peekT = 1 + rnd() * 1.5
        }
      } else if (e.last) {
        const lx = e.last.x - e.pos.x, lz = e.last.z - e.pos.z, ld = Math.hypot(lx, lz) || 1
        if (flankt) {
          // verdeckter Weg in die Flanke: Knoten in Sicht des Spielers kosten extra
          goal = wegZiel(e, fx0, e.last.y, fz0, true, dt); aufWeg = !!goal
          if (!goal) goal = zielV.set(fx0, e.last.y, fz0)
          speed = e0.speed * 1.3; eilt = true
        } else if (!e.sees && (ld > 3 || Math.abs(e.last.y - e.pos.y) > 1.5) && !(rolle === 'feuer' && e.lostT < 6)) { // wer niederhält, bleibt erst stehen
          goal = wegZiel(e, e.last.x, e.last.y, e.last.z, false, dt); aufWeg = !!goal
          if (!goal) { // ohne Netz wie früher: Straßenachsen, dann Direktlinie
            if ((e.routeT -= dt) <= 0 || !e.route) { e.routeT = 3.5 + rnd(); e.route = weit ? streetRoute(e, e.last) : [] }
            while (e.route.length && Math.hypot(e.route[0].x - e.pos.x, e.route[0].z - e.pos.z) < 2.4) e.route.shift()
            goal = e.route[0] || e.last
          }
          speed = e0.speed * (weit ? 1.25 : 1); eilt = weit
        }
        else {
          // Abstand halten: Stürmer bis 9 m, wer vorrückt oder jagt bis 12 m, sonst 22 m. Weit draußen zügig ran, kaum seitwärts.
          const nahG = e.art.fern ? 34 : e.art.nah ? 9 : rolle === 'vor' || e.hunt ? 12 : 22
          const want = ld > nahG ? 1 : ld < (e.art.fern ? 16 : e.art.nah ? 4 : 9) ? -1 : 0, vor = rolle === 'feuer' ? 0 : want, drang = vor > 0 && ld > nahG + 4
          const seit = e.strafe * (drang ? 1 : 3)
          // weit draußen übers Netz heran (die Direktlinie endet zwischen Autos), sonst seitwärts pendeln
          if (drang) { goal = wegZiel(e, e.last.x, e.last.y, e.last.z, false, dt); aufWeg = !!goal } else e.weg = null
          if (!goal) goal = zielV.set(e.pos.x + (-lz / ld) * seit + lx / ld * vor * 3, 0, e.pos.z + (lx / ld) * seit + lz / ld * vor * 3)
          speed = e0.speed * (rolle === 'feuer' ? 0.35 : drang ? 1 : 0.6)
        }
      }
      if (eilt && (!e.sees || dist > 14)) faceTo = null // im Lauf nach vorn schauen
      if (!e.flieht && e.wurfT <= 0 && e.lookT === 0.15 && e.lostT < 6) pruefeWurf(e, dist)
      // Schießen in Salven
      e.fireCd -= dt
      // Kurz nach Sichtverlust: ein paar ungezielte Feuerstöße auf die letzte bekannte Stelle (treffen nie, halten nur nieder).
      // Wer niederhält, bleibt länger dran. Festgenagelt in der Deckung: blind über die Deckung feuern. Auf der Flucht nur blind.
      const ueber = pinned && !!e.last
      const blind = !e.art.fern && !(e.schildHp > 0) && (ueber || (!!e.flieht && e.sees) || (!e.sees && e.lostT < (rolle === 'feuer' ? 6 : 3.5) && !!e.last))
      const tx = blind ? e.last.x - e.pos.x : dx, tz = blind ? e.last.z - e.pos.z : dz
      const zielt = e.sees && pl.alive && !wantCrouch && e.wurfT <= 0 && !eilt && Math.abs(wrap(Math.atan2(dx, dz) - e.yaw)) < 0.35
      if (e.art.fern) { // Scharfschütze: erst eine Sekunde aufblitzen, dann ein Schuss; ohne Sicht bricht er ab
        if (!zielt) e.ladeT = 0
        else if (e.ladeT > 0) { speed = 0; e.ladeT -= dt; if (e.ladeT <= 0) { e.ladeT = 0; e.fireCd = 0 } else e.fireCd = 0.01 }
        else if (e.fireCd <= 0) { e.ladeT = e.art.vorlauf; e.fireCd = 0.01 }
      } else if (e.schildHp > 0 && zielt && e.fireCd <= 0) { // Schild zur Seite, dann erst schießen
        e.offenT = Math.max(e.offenT, 0.42); if (e.anim.offen < 0.85) e.fireCd = 0.01
      }
      if ((e.sees || blind) && pl.alive && (!wantCrouch || ueber) && e.wurfT <= 0 && e.fireCd <= 0 && Math.abs(wrap(Math.atan2(tx, tz) - e.yaw)) < (eilt ? 0.9 : 0.35)) {
        if (ueber) e.blindT = 0.6
        // Mündung hinter Dach oder Mauer? Nicht ins eigene Versteck schießen, sondern besser hinstellen
        const mz = enemyMuzzle(e, tmpA)
        let brust = true, kopf = true
        if (!blind) {
          pA.x = pl.pos.x; pA.y = pl.pos.y + (pl.crouched ? 0.8 : 1.25); pA.z = pl.pos.z
          brust = S.welt.losTo(mz, pA); kopf = S.welt.losTo(mz, pe)
        }
        if (!brust && !kopf) {
          e.fireCd = 0.2
          if (++e.blockN > 4) { e.blockN = 0; if (e.cover) { e.cover.blockT = g.time + 10; e.cover.used = null; e.cover = null } e.state = 'combat'; e.decideT = 0.9; e.strafe *= -1 }
        } else {
          e.blockN = 0; enemyShoot(e, dist, blind, (brust && kopf ? 0 : 0.6) + (pl.crouched ? 0.25 : 0))
          e.burst++
          if (e.art.fern) { e.burst = 0; e.salveN++; e.fireCd = 2.3 + rnd() * 1.4 }
          else if (e.burst >= (ueber ? 3 : e0.burst * (e.art.salve || 1)) + Math.floor(rnd() * 3)) { e.burst = 0; if (!blind) e.salveN++; e.fireCd = (blind ? 1.1 : e.schildHp > 0 ? 1.4 : 0.7) + rnd() * 0.9 } else e.fireCd = 0.11 + rnd() * 0.05
        }
      }
    }
    speed *= e.art.schild && !(e.schildHp > 0) ? 1 : e.art.tempo || 1
    if (e.offenT > 0) speed *= 0.5
    if (e.anim.hitT > 0.15 && !zaeh(e)) speed *= 0.2 // Treffer: kurz ins Stocken
    // Ducken (Kopf-Kollider wandert mit)
    if (wantCrouch !== e.crouched) {
      e.crouched = wantCrouch; e.col.setHalfHeight(wantCrouch ? 0.22 : 0.45)
      schub.x = 0; schub.z = 0; schub.y = wantCrouch ? -0.23 : 0; e.col.setTranslationWrtParent(schub)
      schub.y = wantCrouch ? 0.33 : 0.81; e.head.setTranslationWrtParent(schub)
    }
    e.anim.crouch = lerp(e.anim.crouch, wantCrouch ? 1 : 0, 1 - Math.exp(-dt * 8))
    // Bewegen
    let vx = 0, vz = 0
    if (goal && speed > 0) { const gx = goal.x - e.pos.x, gz = goal.z - e.pos.z, gl = Math.hypot(gx, gz); if (gl > 0.2) {
      let ux = gx / gl, uz = gz / gl
      // Hindernis voraus (Auto, Tonne, Wand): seitlich vorbei, auf der freieren Seite (Infizierte haben ihr eigenes Ausweichen).
      // Auf einem Weg übers Netz ist die Bahn schon geprüft – dort würde das Ausweichen nur vor Türen stören.
      e.dodgeT -= dt
      if (!e0.infected && !aufWeg && e.dodgeT <= 0 && e.lookT === 0.15 && gl > 1.4) {
        if (voraus(e, ux, uz, 0, gl) < 9) { // Seite beim Weiter-Ausweichen beibehalten, sonst pendelt er vor breiten Wänden hin und her
          if (e.dodgeT < -0.6) { const a = voraus(e, ux, uz, 0.95, gl), b = voraus(e, ux, uz, -0.95, gl); e.dodgeS = a === b ? e.dodgeS : a > b ? 1 : -1 }
          e.dodgeT = 0.5
        }
      }
      if (!e0.infected && !aufWeg && e.dodgeT > 0) { const a = e.dodgeS * 1.1, c = Math.cos(a), s = Math.sin(a), nx = ux * c + uz * s; uz = -ux * s + uz * c; ux = nx }
      vx = ux * speed; vz = uz * speed
    } }
    e.vel.x = lerp(e.vel.x, vx, 1 - Math.exp(-dt * 8)); e.vel.z = lerp(e.vel.z, vz, 1 - Math.exp(-dt * 8))
    e.vy = e.grounded ? -0.5 : e.vy - 15 * dt
    schub.x = e.vel.x * dt; schub.y = e.vy * dt; schub.z = e.vel.z * dt
    ecc.computeColliderMovement(e.col, schub, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_ENEMY | G_PROP | G_GLASS))
    const mv = ecc.computedMovement(); e.grounded = ecc.computedGrounded()
    const b = e.body.translation()
    schub.x = b.x + mv.x; schub.y = b.y + mv.y; schub.z = b.z + mv.z
    e.body.setNextKinematicTranslation(schub)
    e.pos.set(schub.x, schub.y - 0.82, schub.z)
    const moved = Math.hypot(mv.x, mv.z) / dt
    if (speed > 0.5 && moved < speed * 0.3) {
      e.stuck += dt
      if (e.stuck > 0.7) {
        e.stuck = 0; e.strafe *= -1; e.decideT = 0; e.dodgeS *= -1; e.dodgeT = 0.9; e.flank = 0; e.routeT = 0
        // am Weg hängen geblieben: einmal neu planen, beim zweiten Mal 4 s ohne Netz weiter (Direktlinie mit Ausweichen)
        if (aufWeg) { e.weg = null; e.planT = (e.haenger = (e.haenger || 0) + 1) % 2 ? 0.2 : 4 }
        if (e.state === 'patrol') e.pi++
        if (e.state === 'cover' && e.cover) { e.cover.blockT = g.time + 12; e.cover.used = null; e.cover = null; e.state = 'combat' }
      }
    } else e.stuck = 0
    // Drehen
    if (faceTo && !(weit && e.lostT > 3.5 && moved > 0.5)) e.wantYaw = Math.atan2(faceTo.x - e.pos.x, faceTo.z - e.pos.z)
    else if (moved > 0.3 && e.wurfT <= 0) e.wantYaw = Math.atan2(e.vel.x, e.vel.z)
    e.yaw += clamp(wrap(e.wantYaw - e.yaw), -dt * (e.schildHp > 0 ? e.art.dreh : 5), dt * (e.schildHp > 0 ? e.art.dreh : 5))
    const aimPitch = faceTo ? Math.atan2(pl.pos.y + 1.2 - (e.pos.y + 1.4), Math.max(1, dist)) : 0
    const an = e.anim
    an.walk = lerp(an.walk, Math.min(1, moved / 3), 1 - Math.exp(-dt * 6)); an.phase += dt * moved * 2.1
    an.aim = lerp(an.aim, e.begleiter ? 0 : e.state === 'patrol' ? 0.35 : 1, 1 - Math.exp(-dt * 5)); an.pitch = aimPitch
    an.sprint = lerp(an.sprint, eilt && moved > 2.5 ? 1 : 0, 1 - Math.exp(-dt * 6))
    an.lean = lerp(an.lean, spaeht ? e.strafe : 0, 1 - Math.exp(-dt * 7))
    an.blind = lerp(an.blind, e.blindT > 0 ? 1 : 0, 1 - Math.exp(-dt * 9))
    if (e.art.fern) an.glanz = e.ladeT > 0 ? 1 - e.ladeT / e.art.vorlauf * 0.5 : 0
    if (e.art.schild) {
      e.offenT -= dt; e.druck = Math.max(0, e.druck - dt * 70); an.stoss = Math.max(0, an.stoss - dt * 6)
      an.offen = clamp(an.offen + (e.offenT > 0 ? dt * 4 : -dt * 3), 0, 1)
      if (e.schildHp <= 0 && an.schildWeg < 1) an.schildWeg = Math.min(1, an.schildWeg + dt * 2)
    }
    if (an.throw > 0) an.throw = Math.max(0, an.throw - dt / 0.65)
    if (e.pos.y < -20) removeEnemy(e)
  }
  function enemyMuzzle(e, out) {
    const s = Math.sin(e.yaw), c = Math.cos(e.yaw), lx = -0.08, lz = 0.78, y = e.pos.y + (e.blindT > 0 ? 1.3 : e.crouched ? 0.85 : 1.22)
    return out.set(e.pos.x + lx * c + lz * s, y, e.pos.z - lx * s + lz * c)
  }
  // Höchstens zwei Gegner zielen gleichzeitig wirklich (je 2,5–3,5 s, dann 1,2 s Pause); alle anderen halten nur nieder
  function darfZielen(e) {
    if (e.zielBis > g.time) return true
    if (e.zielAb > g.time || gezielte >= 2) return false
    e.zielBis = g.time + 2.5 + rnd(); e.zielAb = e.zielBis + 1.2; gezielte++
    return true
  }
  // blind = ungezielt auf die letzte bekannte Stelle · deckung 0..1 = wie viel vom Spieler verdeckt ist
  function enemyShoot(e, dist, blind = false, deckung = 0) {
    const pl = S.pl
    const e0 = E(), from = enemyMuzzle(e, tmpA)
    let hitIt = false
    if (!blind && darfZielen(e)) {
      // Tempo des Spielers quer zur Schusslinie; Rutschen zählt wie vier Meter je Sekunde mehr
      const quer = dist > 0.5 ? Math.abs(pl.vel.x * (pl.pos.z - e.pos.z) - pl.vel.z * (pl.pos.x - e.pos.x)) / dist : 0
      tcIn.dist = dist; tcIn.quer = quer + (pl.slideT > 0 ? 4 : 0); tcIn.deckung = deckung; tcIn.supp = e.supp > 0
      tcIn.genau = e0.accuracy * (e.art.ziel || 1); tcIn.salve = e.salveN
      hitIt = rnd() < trefferChance(tcIn)
    }
    const zp = blind ? e.last : pl.pos
    const target = schussZiel.set(zp.x, zp.y + (pl.crouched ? 0.8 : 1.25), zp.z)
    if (!hitIt) { const a = rnd() * Math.PI * 2, r = 0.5 + rnd() * 1.1; target.x += Math.cos(a) * r; target.y += Math.sin(a) * r * 0.6 + 0.2; target.z += Math.sin(a) * r }
    const d = schussDir.copy(target).sub(from), len = d.length(); d.divideScalar(len)
    ray.origin.x = from.x; ray.origin.y = from.y; ray.origin.z = from.z; ray.dir.x = d.x; ray.dir.y = d.y; ray.dir.z = d.z
    const h = world.castRayAndGetNormal(ray, len + 30, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_PROP), undefined, e.body)
    if (blind && h && h.timeOfImpact < 3) return // Wand direkt vor der Mündung
    const t = h ? h.timeOfImpact : len + 30, to = schussBis.copy(from).addScaledVector(d, t)
    S.effekte.tracer(tmpB.copy(from).setY(from.y + 0.17), to, false) // die Waffe liegt an der Schulter, gerechnet wird aus Brusthöhe
    e.flashT = 0.05; e.anim.blitz = 0.05
    const pan = clamp(sideOf(from), -1, 1)
    sfx.shot('gegner', { dist, pan: pan * 0.8 })
    if (S.quality() !== 'low' && dist < 45) fx.flash(from, 0xffb060, 16, 0.06, 9, true) // Mündungsfeuer beleuchtet Autos und Wände
    // Begleiter in der Nähe der Schussbahn ducken sich
    for (let i = 0; i < begleiter.length; i++) {
      const o = begleiter[i], rx = o.pos.x - from.x, ry = o.pos.y + 1 - from.y, rz = o.pos.z - from.z, pr = rx * d.x + ry * d.y + rz * d.z
      if (pr > 0 && pr < t + 2 && Math.hypot(rx - d.x * pr, ry - d.y * pr, rz - d.z * pr) < 2.5) o.supp = Math.max(o.supp, 1.5)
    }
    if (h && h.collider.handle === pl.col.handle) { if (hitIt) S.bewegung.hurtPlayer(e0.damage * (e.art.schaden || 1) * (0.8 + rnd() * 0.4), e) }
    else {
      if (h) S.autos.damageCar(carOf.get(h.collider.handle), e0.damage * 0.35)
      if (h) S.effekte.impact(to, h.normal, surfOf.get(h.collider.handle) || 'stein', false)
      // Fast-Treffer: Pfeifen
      const closest = S.bewegung.eyePos(tmpB).sub(from), proj = closest.dot(d)
      if (proj > 0 && proj < t && closest.addScaledVector(d, -proj).length() < 2.2) sfx.whiz(pan)
    }
  }
  function sideOf(p) { const dx = p.x - S.pl.pos.x, dz = p.z - S.pl.pos.z, l = Math.hypot(dx, dz) || 1; return (dx * Math.cos(S.pl.yaw) - dz * Math.sin(S.pl.yaw)) / l }
  function damageEnemy(e, n, { head = false, dir = null, src = null, weapon = null } = {}) {
    const pl = S.pl
    if (!e?.alive || n <= 0) return
    const rel = dir ? wrap(Math.atan2(dir.x, dir.z) - e.yaw) : null
    e.anim.hitT = 0.3; e.anim.hitKopf = head; e.anim.hitDir = rel; e.anim.hitSide = rel != null && Math.abs(Math.sin(rel)) > 0.3 ? (Math.sin(rel) > 0 ? 1 : -1) : rnd() < 0.5 ? 1 : -1
    if (e.begleiter) { // Begleiter: nur Schaden und Ducken – kein Alarm, keine Wertung
      e.hp -= n; e.supp = Math.max(e.supp, 2.5)
      if (e.hp <= 0) killEnemy(e, { head, dir, weapon })
      return e.hp <= 0
    }
    if (src === pl) { S.stats.treffer++; S.stats.schaden += Math.min(n, e.hp); if (head) S.stats.kopf++ }
    e.hp -= n
    // Getroffen im Freien: gleich neu entscheiden (meist Deckung suchen), nicht stehen bleiben
    e.supp = Math.max(e.supp || 0, 1.5); if (e.state === 'combat' && !zaeh(e)) e.decideT = Math.min(e.decideT, 0.12 + rnd() * 0.2)
    if (src === pl || src == null) { alertEnemy(e, pl.pos, 0.2); if (e.state === 'patrol' || e.state === 'alert') { e.state = 'combat'; e.decideT = 0.4 } }
    if (e.hp <= 0) killEnemy(e, { head, dir, weapon })
    return e.hp <= 0
  }
  // ---------- Schild ----------
  // Fängt der Schild die Kugel von o in Richtung d ab? Ebene 42 cm vor dem Mann; offen oder zerbrochen lässt er alles durch.
  // out bekommt den Einschlagspunkt
  function schildFaengt(e, o, d, out) {
    if (!(e.schildHp > 0) || e.anim.offen > 0.5) return false
    const s = Math.sin(e.yaw), c = Math.cos(e.yaw), ox = o.x - e.pos.x, oz = o.z - e.pos.z
    const vorn = ox * s + oz * c, dv = d.x * s + d.z * c
    if (vorn <= SCHILD.vor || dv >= -0.05) return false
    const t = (SCHILD.vor - vorn) / dv, quer = ox * c - oz * s + (d.x * c - d.z * s) * t, y = o.y + d.y * t - e.pos.y
    if (Math.abs(quer) > SCHILD.breite / 2 + 0.03 || y < SCHILD.unten || y > SCHILD.oben) return false
    out.set(o.x + d.x * t, o.y + d.y * t, o.z + d.z * t)
    return true
  }
  // Schaden am Schild. Viel in kurzer Zeit drückt ihn 0,8 s lang auf, bei 0 zerbricht er. → true, wenn er gerade zerbrach
  function schildTreffer(e, n) {
    if (!(e.schildHp > 0)) return false
    e.schildHp -= n; e.druck += n; e.anim.stoss = 1
    alertEnemy(e, S.pl.pos, 0.2)
    if (e.schildHp <= 0) {
      e.offenT = 0; e.art = { ...e.art, nah: false }
      fhud.feed('Schild <em>zerbrochen</em>'); sfx.schild?.(true)
      return true
    }
    if (e.druck > 105) { e.druck = 0; e.offenT = 0.85 }
    if (!schildTipp) { schildTipp = true; hud.toast?.('Schild: von der Seite, auf die Beine – oder wenn er schießt', 3200) }
    return false
  }
  let schildTipp = false
  function killEnemy(e, { head, dir, weapon } = {}) {
    e.alive = false; e.state = 'dead'; listeAlt = true
    e.col.setEnabled(false); e.head.setEnabled(false)
    if (e.cover) e.cover.used = null
    const rel = dir ? wrap(Math.atan2(dir.x, dir.z) - e.yaw) : Math.PI
    e.anim.deadDir = Math.abs(rel) < Math.PI / 2 ? -1 : 1; e.anim.deadSide = Math.sin(rel) > 0 ? 1 : -1; e.anim.hitT = 0
    e.anim.deadVar = Math.abs(Math.sin(rel)) > 0.6 || e.crouched ? 1 : 0 // von der Seite getroffen oder geduckt: sackt seitlich weg
    if (e.begleiter) { // kein Abschuss: keine Punkte, keine Meldung, keine Kiste – das Spiel erfährt es über 'begleiterTot'
      const i = begleiter.indexOf(e); if (i >= 0) begleiter.splice(i, 1)
      call('begleiterTot', e)
      return
    }
    S.stats.kills++
    g.combo = g.comboT > 0 ? Math.min(8, g.combo + 1) : 1; g.comboT = 4
    const pts = (head ? 150 : 100) * (e.typ === 'schwer' ? 3 : e.art.punkte || 1) * g.combo
    g.score += pts; hud.pop?.(`+${pts}${g.combo > 1 ? ' ×' + g.combo : ''}`)
    fhud.hitmarker(true, head); sfx.kill()
    S.effekte.pow(e.pos.x, e.pos.y + 2, e.pos.z, S.pick(head ? POW.kopf : POW.kill))
    fhud.feed(`Du <em>✕</em> ${E().infected ? 'Infizierter' : e.art.name}${head ? ' · <em>Kopfschuss</em>' : ''}${weapon ? ' · ' + (WEAPONS[weapon]?.name || 'Auto-Explosion') : ''}`)
    if (rnd() < (E().drop ?? 0.45)) S.waffen.kiste(e.pos)
    // Alle in Hörweite sind alarmiert
    for (const o of enemies) if (o !== e && o.alive && o.pos.distanceTo(e.pos) < 20) alertEnemy(o, S.pl.pos)
    // Jeder dritte Verlust: ein Kamerad ruft es weiter
    if (!E().infected && S.stats.kills % 3 === 0 && g.time > rufAb) for (const o of enemies) if (o.alive && !o.begleiter && o.pos.distanceTo(e.pos) < 25) { rufAb = g.time + 5; sfx.ruf?.('mann', o.pos); break }
    call('kill', { target: e, pos: { x: e.pos.x, y: e.pos.y, z: e.pos.z }, headshot: !!head, weapon })
  }
  function removeEnemy(e) {
    enemies.delete(e); listeAlt = true; byCol.delete(e.col.handle); byCol.delete(e.head.handle)
    const i = begleiter.indexOf(e); if (i >= 0) begleiter.splice(i, 1)
    world.removeRigidBody(e.body); root.remove(e.mesh)
  }
  function startWave() {
    g.wave++
    const wv = spec.enemies?.waves || {}
    const n = Math.min(wv.max || 10, evalCount(wv.count ?? '2+wave', g.wave - 1))
    for (let i = 0; i < n; i++) { const e = spawnEnemy({}); alertEnemy(e, S.pl.pos, 1.5 + rnd() * 2) }
    sfx.swap(); audio.play?.('wave'); hud.toast?.(spec.text?.wave?.(g.wave) || `Welle ${g.wave}`, 1600)
    call('waveStart', g.wave)
  }
  // Lebende Gegner ohne Begleiter. Die Liste wird nur neu gebaut, wenn jemand dazukam, fiel oder verschwand.
  const lebende = []
  let listeAlt = true
  function kiListe() {
    if (listeAlt) { listeAlt = false; lebende.length = 0; for (const e of enemies) if (e.alive && !e.begleiter) lebende.push(e) }
    return lebende
  }
  // Zahlen für Tests und Probespiel
  const kiInfo = () => ({ trupps: trupps.length, gezielt: gezielte, kampf: kampfN, sekInDeckung: lageS.sek })
  return { schildFaengt, schildTreffer, spawnEnemy, stepEnemy, damageEnemy, killEnemy, alertEnemy, findCover, enemyShoot, startWave, liste: kiListe, info: kiInfo }
}
