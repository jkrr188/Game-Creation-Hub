// Spieler: Charakter-Controller (laufen, sprinten, ducken, springen, rutschen, lehnen, hochziehen), Augpunkt, Schaden.
import * as THREE from 'three/webgpu'
import { WEAPONS, weaponStats } from './data.js'
import { G_WORLD, G_PLAYER, G_ENEMY, G_PROP, G_GLASS, grp, qmask, clamp, lerp, wrap } from './kontext.js'

export function createBewegung(S) {
  const { R, world, spec, hud, fx, sfx, fhud, g, rnd, free, P, call, later, spawn, viewEye } = S
  const bewAuge = new THREE.Vector3()
  const pd = P()
  const STAND = 0.55, CROUCH = 0.25, RAD = 0.33
  const cc = world.createCharacterController(0.02)
  cc.setUp({ x: 0, y: 1, z: 0 }); cc.enableAutostep(0.38, 0.12, false); cc.enableSnapToGround(0.35)
  cc.setMaxSlopeClimbAngle(48 * Math.PI / 180); cc.setMinSlopeSlideAngle(55 * Math.PI / 180); cc.setSlideEnabled(true); cc.setApplyImpulsesToDynamicBodies(true)
  const spawnY = () => spawn.y != null ? S.welt.groundY(spawn.x, spawn.z, spawn.y + 1.2) : S.welt.groundY(spawn.x, spawn.z)
  // Ohne player.spawn in Stadt/Haus: auf eine Kreuzung im Viertel bzw. vor die Haustür des ersten Hauses (nie aufs Dach)
  function bauSpawn() {
    const b = S.bau.bounds, c = { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
    let p = null
    if (S.bau.city) {
      const want = { x: c.x, z: b.z0 + (b.z1 - b.z0) * 0.3 }
      for (const st of S.bau.city.strassen) for (const q of [st.a, st.b]) if (!p || Math.hypot(q[0] - want.x, q[1] - want.z) < Math.hypot(p.x - want.x, p.z - want.z)) p = { x: q[0], z: q[1] }
    } else if (S.bau.houses[0]?.spawns?.[0]) { const s0 = S.bau.houses[0].spawns[0]; p = { x: s0.pos[0], y: s0.pos[1], z: s0.pos[2] }; c.x = S.bau.houses[0].group.position.x; c.z = S.bau.houses[0].group.position.z }
    if (!p) return null
    if (pd.yaw == null) p.yaw = Math.atan2(-(c.x - p.x), -(c.z - p.z))
    return p
  }
  function makePlayer(st) {
    if (S.bau && !Array.isArray(pd.spawn)) { const s = bauSpawn(); if (s) Object.assign(spawn, s) }
    const y = spawnY()
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(spawn.x, y + 0.9 + 0.05, spawn.z))
    const col = world.createCollider(R.ColliderDesc.capsule(STAND, RAD).setCollisionGroups(grp(G_PLAYER)), body)
    // Waffen der Startausrüstung, die noch nicht freigeschaltet sind, bleiben daheim (g.frei; ohne Einsatz ist alles frei)
    const alle = S.loadout(), offen = alle.filter(id => S.frei('waffe:' + id))
    const weapons = offen.some(id => WEAPONS[id].type !== 'grenade') ? offen : alle, ammo = {}
    for (const id of weapons) { const w = weaponStats(spec, id); ammo[id] = { mag: w.mag, reserve: w.reserve } }
    const start = Math.max(0, weapons.indexOf(spec.loadout?.start))
    S.pl = {
      type: 'player', body, col, pos: new THREE.Vector3(spawn.x, y + 0.05, spawn.z), vel: new THREE.Vector3(), yaw: spawn.yaw, pitch: 0, punch: new THREE.Vector2(),
      hp: pd.hp, maxHp: pd.hp, alive: true, grounded: true, crouch: 0, crouched: false, lean: 0, leanOff: 0, slideT: 0, slideLock: 0, slideV: 0, slideYaw: 0, slideBlick: 0, slideK: 0, stamina: 1, sprint: false, ads: 0, weapons, cur: start, ammo, modes: {},
      reloadT: 0, reloadTotal: 0, fireCd: 0, burst: 0, trig: false, pumpT: 0, swapT: 0, lastHurt: -99, bob: 0, bobAmt: 0, dip: 0, lastStep: 0, bloom: 0, shots: 0, nadeHeld: false, deadT: 0, fallV: 0,
      jumpBuf: 0, jumpHeld: false, coyote: 0, airTop: y, absprungY: y, nick: 0, nickV: 0, ziehT: 0,
      prev: new THREE.Vector3(), prevAds: 0, prevBob: 0, prevCrouch: 0, stepOff: 0, stepNew: 0, wantT: 0,
    }
    if (st?.p) { S.pl.pos.set(...st.p); body.setTranslation({ x: st.p[0], y: st.p[1] + 0.9, z: st.p[2] }, true); S.pl.yaw = st.yaw ?? S.pl.yaw; S.pl.pitch = st.pitch ?? 0; S.pl.hp = st.hp ?? S.pl.hp; for (const [k, v] of Object.entries(st.ammo || {})) if (S.pl.ammo[k]) Object.assign(S.pl.ammo[k], v); if (st.weapon) S.pl.cur = Math.max(0, weapons.indexOf(st.weapon)) }
    S.bild.keepPrev()
  }
  const eyeH = (crouch = S.pl.crouch) => lerp(1.62, 1.02, crouch) // Augenhöhe: 0 = stehend, 1 = geduckt
  function aimDir(out, extraYaw = 0, extraPitch = 0) {
    const pl = S.pl
    const yw = pl.yaw + pl.punch.x + extraYaw, pt = pl.pitch + pl.punch.y + extraPitch
    return out.set(-Math.sin(yw) * Math.cos(pt), Math.sin(pt), -Math.cos(yw) * Math.cos(pt))
  }
  function standBlocked() {
    const pl = S.pl
    let hit = false
    const p = pl.body.translation()
    world.intersectionsWithShape({ x: p.x, y: p.y + 0.02, z: p.z }, { x: 0, y: 0, z: 0, w: 1 }, new R.Capsule(STAND, RAD - 0.03), () => { hit = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY), pl.col)
    return hit
  }
  function setCrouch(c) {
    const pl = S.pl
    if (c === pl.crouched) return
    if (!c && standBlocked()) return
    pl.crouched = c
    pl.col.setHalfHeight(c ? CROUCH : STAND); pl.col.setTranslationWrtParent({ x: 0, y: c ? -(STAND - CROUCH) : 0, z: 0 })
  }
  // Rutschen: Ducken im Sprint. Zeit, Sperre danach, Reibung (m/s²), Lenkbereich
  const RUTSCH_T = 0.75, RUTSCH_SPERRE = 0.4, RUTSCH_REIB = 6, RUTSCH_LENK = 25 * Math.PI / 180
  // Lehnen: seitlicher Versatz des Auges, Kippen, Abstand, den das Auge von Wänden hält
  const LEHN_M = 0.38, LEHN_ROLL = 8 * Math.PI / 180, LEHN_RAND = 0.25
  const ZIEH_T = 0.3 // Hochziehen an einer Kante
  const HINDERNIS = qmask(G_WORLD | G_PROP | G_GLASS)
  const strahl = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }), steh = new R.Capsule(STAND, RAD - 0.03), ohneDreh = { x: 0, y: 0, z: 0, w: 1 }
  const ziehVon = new THREE.Vector3(), ziehNach = new THREE.Vector3()
  const weich = t => t * t * (3 - 2 * t)
  function treffer(x, y, z, dx, dy, dz, len) {
    strahl.origin.x = x; strahl.origin.y = y; strahl.origin.z = z; strahl.dir.x = dx; strahl.dir.y = dy; strahl.dir.z = dz
    const h = world.castRay(strahl, len, true, R.QueryFilterFlags.EXCLUDE_SENSORS, HINDERNIS)
    return h ? h.timeOfImpact : -1
  }
  // Kante vor dem Spieler, 0,6 bis 1,3 m über dem Absprung und mit Platz zum Stehen? Dann Ziel nach ziehNach.
  function kante() {
    const pl = S.pl, fx = -Math.sin(pl.yaw), fz = -Math.cos(pl.yaw)
    const wand = treffer(pl.pos.x, pl.pos.y + 0.35, pl.pos.z, fx, 0, fz, 0.8)
    if (wand < 0) return false
    const kx = pl.pos.x + fx * (wand + 0.32), kz = pl.pos.z + fz * (wand + 0.32), von = pl.absprungY + 1.45
    const tief = treffer(kx, von, kz, 0, -1, 0, 0.9)
    if (tief < 0.02) return false // nichts da oder mitten in der Wand
    const oben = von - tief
    if (oben - pl.absprungY < 0.6 || oben < pl.pos.y + 0.05) return false
    let voll = false
    world.intersectionsWithShape({ x: kx, y: oben + 0.97, z: kz }, ohneDreh, steh, () => { voll = true; return false }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP | G_GLASS), pl.col)
    if (voll) return false
    ziehVon.copy(pl.pos); ziehNach.set(kx, oben + 0.05, kz)
    return true
  }
  // erst hoch, dann nach vorn – feste Bahn, die Kapsel streift die Kante nicht
  function zieheHoch(dt) {
    const pl = S.pl
    pl.ziehT = Math.max(0, pl.ziehT - dt)
    const t = 1 - pl.ziehT / ZIEH_T, h = weich(Math.min(1, t / 0.65)), v = weich(Math.max(0, (t - 0.35) / 0.65))
    pl.pos.set(lerp(ziehVon.x, ziehNach.x, v), lerp(ziehVon.y, ziehNach.y, h), lerp(ziehVon.z, ziehNach.z, v))
    pl.body.setNextKinematicTranslation({ x: pl.pos.x, y: pl.pos.y + 0.9, z: pl.pos.z })
    pl.vel.set(0, 0, 0); pl.sprint = false; pl.airTop = pl.absprungY = pl.pos.y
    pl.bobAmt = lerp(pl.bobAmt, 0, 1 - Math.exp(-dt * 8))
    if (pl.ziehT <= 0) { pl.grounded = true; pl.dip = 0.06; sfx.land(0.3) }
  }
  // Lehnen, Landungs-Nicken und Rutsch-Sicht: S.view trägt die Zusätze, bild.js mischt sie zwischen den Schritten
  function sicht(dt, I) {
    const pl = S.pl, view = S.view
    const soll = pl.sprint || pl.slideT > 0 || pl.ziehT > 0 || !pl.alive ? 0 : clamp(+I.lean || 0, -1, 1)
    pl.lean = lerp(pl.lean, soll, 1 - Math.exp(-dt * 12)); if (!soll && Math.abs(pl.lean) < 0.002) pl.lean = 0
    let off = pl.lean * LEHN_M
    if (off) { // vor einer Wand bleibt das Auge auf Abstand, sonst schaut man durch sie hindurch
      const sg = Math.sign(off), d = treffer(pl.pos.x, pl.pos.y + eyeH(), pl.pos.z, Math.cos(pl.yaw) * sg, 0, -Math.sin(pl.yaw) * sg, Math.abs(off) + LEHN_RAND)
      if (d >= 0) off = sg * Math.max(0, d - LEHN_RAND)
    }
    pl.leanOff = off
    pl.nickV += (-180 * pl.nick - 22 * pl.nickV) * dt; pl.nick += pl.nickV * dt // gedämpfte Feder
    pl.slideK = lerp(pl.slideK, pl.slideT > 0 ? 1 : 0, 1 - Math.exp(-dt * 10))
    view.offX = off; view.roll = -pl.lean * LEHN_ROLL; view.offY = pl.nick; view.fovAdd = 6 * pl.slideK
  }
  // Steilste Wand im Weg (Normale am Boden, Länge 1); Kanten und Schrägen, über die es weitergeht, zählen nicht
  const wand = { n: 0, x: 0, z: 0, kante: false }
  function merkeWand(n, want) {
    let tief = -1e-4; wand.n = 0; wand.kante = false
    for (let i = 0; i < n; i++) {
      const c = cc.computedCollision(i)?.normal1; if (!c) continue
      const l = Math.hypot(c.x, c.z); if (l < 0.95) { if (l > 0.2 && c.y > 0) wand.kante = true; continue }
      const d = (want.x * c.x + want.z * c.z) / l
      if (d < tief) { tief = d; wand.n = 1; wand.x = c.x / l; wand.z = c.z / l }
    }
  }
  // Ecke aus Wand und niedriger Stufe: die Stufenhilfe von Rapier braucht freie Bahn in Laufrichtung und gibt hier auf.
  // Liegt neben der Wand eine Stufe bis 0,38 m, heben wir den Körper beim Entlanggehen selbst an.
  function stufeNeben(pl, want, mv, dt) {
    const d = want.x * wand.x + want.z * wand.z, x = want.x - wand.x * d, z = want.z - wand.z * d, v = Math.hypot(x, z)
    if (v < 1e-3 || (mv.x * x + mv.z * z) / v > v * 0.7) return null
    const p = pl.body.translation(), fuss = p.y - 0.9
    const hit = world.castRay(new R.Ray({ x: p.x + x / v * 0.42, y: fuss + 0.6, z: p.z + z / v * 0.42 }, { x: 0, y: -1, z: 0 }), 0.7, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    const h = hit ? 0.6 - hit.timeOfImpact : 0
    if (h < 0.03 || h > 0.38) return null
    const alt = { x: mv.x, y: mv.y, z: mv.z }
    cc.computeColliderMovement(pl.col, { x, y: Math.min(h + 0.02, 3 * dt), z }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP | G_GLASS))
    const neu = cc.computedMovement()
    return neu.y > alt.y + 1e-3 || neu.x * x + neu.z * z > alt.x * x + alt.z * z ? neu : null
  }
  function movePlayer(dt, I) {
    const pl = S.pl
    const p = P(), w = S.curW
    if (pl.ziehT > 0) { zieheHoch(dt); sicht(dt, I); return }
    const vx = -Math.sin(pl.yaw), fz = -Math.cos(pl.yaw), rx = Math.cos(pl.yaw), rz = -Math.sin(pl.yaw) // vorn und rechts am Boden
    let mx = I.mx, my = I.my; const ml = Math.hypot(mx, my); if (ml > 1) { mx /= ml; my /= ml }
    // Rutschen beginnt mit Ducken im Sprint (pl.sprint = Stand des letzten Schritts)
    if (pl.slideLock > 0) pl.slideLock -= dt
    if (I.crouch && pl.sprint && pl.grounded && pl.slideT <= 0 && pl.slideLock <= 0 && Math.hypot(pl.vel.x, pl.vel.z) >= 5) {
      pl.slideT = RUTSCH_T; pl.slideV = p.speed * p.sprint * 1.2 * (w?.mobility ?? 1)
      pl.slideYaw = Math.atan2(-pl.vel.x, -pl.vel.z); pl.slideBlick = pl.yaw; sfx.slide?.()
    }
    const rutscht = pl.slideT > 0
    setCrouch(rutscht || !!I.crouch)
    pl.crouch = lerp(pl.crouch, pl.crouched ? 1 : 0, 1 - Math.exp(-dt * 12))
    // Zielen und Schießen gehen vor: wer bei gehaltenem Shift zielt oder feuert, hört sofort auf zu sprinten
    const sprintOk = !rutscht && I.sprint && my > 0.3 && !pl.crouched && !I.aim && !I.fire
    pl.sprint = sprintOk && ((pl.ads < 0.3 && pl.reloadT <= 0 && pl.stamina > 0.05 && pl.grounded) || (pl.sprint && pl.stamina > 0))
    if (p.stamina > 0) pl.stamina = clamp(pl.stamina + (pl.sprint ? -dt / p.stamina : dt / (p.stamina * 1.5)), 0, 1)
    if (rutscht) { // Richtung liegt fest, der Blick lenkt nur wenig; die Reibung bremst
      const a = pl.slideYaw + clamp(wrap(pl.yaw - pl.slideBlick), -RUTSCH_LENK, RUTSCH_LENK)
      pl.slideV = Math.max(0, pl.slideV - RUTSCH_REIB * dt)
      pl.vel.x = -Math.sin(a) * pl.slideV; pl.vel.z = -Math.cos(a) * pl.slideV
    } else {
      const spd = p.speed * (pl.sprint ? p.sprint : 1) * (pl.crouched ? p.crouch : 1) * lerp(1, 0.55, pl.ads) * (w?.mobility ?? 1)
      let tx = (rx * mx + vx * my) * spd, tz = (rz * mx + fz * my) * spd
      // Lief der letzte Schritt gegen eine Wand: nur noch an ihr entlang wollen. Sonst frisst die gesperrte Richtung die ganze
      // Beschleunigung, und zum Ausweichen (über den Bordstein neben dem Autoheck) bleibt keine – man hing dort fest.
      if (pl.grounded && wand.n) { const d = tx * wand.x + tz * wand.z; if (d < 0) { tx -= wand.x * d; tz -= wand.z * d } }
      const acc = pl.grounded ? (ml > 0.05 ? 62 : 46) : 6
      const dvx = tx - pl.vel.x, dvz = tz - pl.vel.z, dl = Math.hypot(dvx, dvz), st = Math.min(dl, acc * dt)
      if (dl > 1e-6) { pl.vel.x += dvx / dl * st; pl.vel.z += dvz / dl * st }
    }
    // Sprung: ein Druck kurz vor der Landung zählt noch (Puffer), ebenso kurz nach der Kante (Kantenzeit)
    if (I.jump && !pl.jumpHeld) pl.jumpBuf = 0.12; else if (pl.jumpBuf > 0) pl.jumpBuf -= dt
    pl.jumpHeld = !!I.jump
    if ((pl.jumpBuf > 0 || (I.jump && !pl.jumpLock)) && (pl.grounded || pl.coyote > 0)) {
      pl.vel.y = p.jump; pl.grounded = false; pl.jumpLock = true; pl.jumpBuf = 0; pl.coyote = 0
      if (rutscht) { pl.slideT = 0; pl.slideLock = RUTSCH_SPERRE } // Sprung aus dem Rutschen nimmt das Tempo mit
      if (pl.crouched) setCrouch(false)
    }
    if (!I.jump) pl.jumpLock = false
    pl.vel.y -= p.gravity * dt
    const wasGround = pl.grounded, vy0 = pl.vel.y
    const want = { x: pl.vel.x * dt, y: pl.vel.y * dt, z: pl.vel.z * dt }
    cc.computeColliderMovement(pl.col, want, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP | G_GLASS))
    let mv = cc.computedMovement()
    pl.grounded = cc.computedGrounded()
    const kn = cc.numComputedCollisions()
    merkeWand(kn, want)
    if (wasGround && wand.n && wand.kante) { const st = stufeNeben(pl, want, mv, dt); if (st) { mv = st; pl.grounded = true } }
    if (kn > 0) { pl.vel.x = mv.x / dt; pl.vel.z = mv.z / dt }
    if (pl.grounded && pl.vel.y < 0) pl.vel.y = -0.5
    if (want.y > 0 && mv.y < want.y * 0.5) pl.vel.y = Math.min(pl.vel.y, 0) // Kopf gestoßen
    const b = pl.body.translation()
    const nx = b.x + mv.x, ny = b.y + mv.y, nz = b.z + mv.z
    pl.body.setNextKinematicTranslation({ x: nx, y: ny, z: nz })
    pl.pos.set(nx, ny - 0.9, nz)
    if (wasGround && pl.grounded && Math.abs(mv.y) > 0.05) { const o = pl.stepOff; pl.stepOff = clamp(o - mv.y, -0.4, 0.4); pl.stepNew = pl.stepOff - o } // Bordstein/Treppe: Kamera gleitet statt zu springen
    if (pl.grounded && !wasGround && vy0 < -3.5) {
      pl.dip = Math.min(0.2, -vy0 * 0.016); sfx.land(Math.min(1, -vy0 / 10)); fx.shake(Math.min(0.15, -vy0 * 0.01))
      if (vy0 < -13) hurtPlayer((-vy0 - 13) * 7, null, 'fall')
    }
    // Fallhöhe: ab gut einem Meter nickt die Kamera nach (zusätzlich zum kurzen Einsacken oben)
    if (pl.grounded) {
      if (pl.vel.y <= 0) pl.coyote = 0.1
      const fall = pl.airTop - pl.pos.y; if (!wasGround && fall > 1.1) pl.nickV -= Math.min(4, 0.6 + (fall - 1.1) * 1.4)
      pl.airTop = pl.absprungY = pl.pos.y
    } else { pl.coyote -= dt; if (pl.pos.y > pl.airTop) pl.airTop = pl.pos.y }
    if (rutscht && pl.slideT > 0) { // Wand, Abgrund oder Zeit beenden das Rutschen (eine Bodenwelle nicht)
      pl.slideT -= dt; pl.slideV = Math.min(pl.slideV, Math.hypot(pl.vel.x, pl.vel.z))
      if (pl.slideT <= 0 || pl.coyote <= 0 || pl.slideV < 2.5) { pl.slideT = 0; pl.slideLock = RUTSCH_SPERRE }
    }
    // Hochziehen: im Sprung vorwärts gegen eine Kante, Sprungtaste gehalten
    const wh = Math.hypot(want.x, want.z)
    if (!pl.grounded && I.jump && my > 0.3 && pl.vel.y < 3.5 && wh > 1e-4 && Math.hypot(mv.x, mv.z) < wh * 0.5 && kante()) { pl.ziehT = ZIEH_T; pl.slideT = 0; pl.jumpLock = true; pl.jumpBuf = 0; if (pl.crouched) setCrouch(false) }
    if (ny < -30) { pl.body.setTranslation({ x: spawn.x, y: spawnY() + 1, z: spawn.z }, true); pl.vel.set(0, 0, 0) }
    // Schritte
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    if (pl.grounded && hs > 0.5 && pl.slideT <= 0) {
      const before = Math.floor(pl.bob / Math.PI)
      pl.bob += dt * hs * (pl.sprint ? 1.55 : 1.9)
      if (Math.floor(pl.bob / Math.PI) !== before) { const s = S.welt.underfoot(); sfx.step(s, (pl.crouched ? 0.35 : pl.sprint ? 1 : 0.7), ((Math.floor(pl.bob / Math.PI) % 2) ? 0.15 : -0.15)) }
    }
    pl.bobAmt = lerp(pl.bobAmt, pl.grounded && pl.slideT <= 0 ? Math.min(1, hs / 5) : 0, 1 - Math.exp(-dt * 8))
    sicht(dt, I)
  }
  // Auge samt Lehn-Versatz (auch die Gegner sehen den Kopf dort)
  function eyePos(out) { const pl = S.pl; return out.set(pl.pos.x + Math.cos(pl.yaw) * pl.leanOff, pl.pos.y + eyeH(), pl.pos.z - Math.sin(pl.yaw) * pl.leanOff) }
  // Schüsse starten genau dort, wo das letzte Bild gezeichnet wurde (ohne Wackeln) – Treffer sitzen auf der Visierspitze
  function shotEye(out) { eyePos(out); return viewEye.distanceTo(out) < 0.5 ? out.copy(viewEye) : out }
  function teleport(x, y, z, yaw) {
    const pl = S.pl
    if (y == null) y = S.welt.groundY(x, z)
    pl.body.setTranslation({ x, y: y + 0.9 + 0.05, z }, true); pl.pos.set(x, y + 0.05, z); pl.vel.set(0, 0, 0)
    pl.slideT = pl.ziehT = 0; pl.airTop = pl.absprungY = pl.pos.y
    if (yaw != null) pl.yaw = yaw * Math.PI / 180
    S.bild.keepPrev()
  }
  // ---------- Spieler: Schaden ----------
  function hurtPlayer(n, src, why) {
    const pl = S.pl
    if (!pl.alive || n <= 0 || g.over) return
    pl.hp -= n; pl.lastHurt = g.time; S.stats.erlitten += n
    hud.hurt?.(); sfx.hurt(); fx.shake(Math.min(0.35, n / 40))
    if (src?.pos) { const dx = src.pos.x - pl.pos.x, dz = src.pos.z - pl.pos.z; fhud.damageFrom(Math.atan2(dx * Math.cos(pl.yaw) - dz * Math.sin(pl.yaw), -dx * Math.sin(pl.yaw) - dz * Math.cos(pl.yaw))) }
    pl.punch.y += 0.02 * (rnd() - 0.3); pl.punch.x += 0.02 * (rnd() - 0.5)
    call('playerHit', n, src)
    if (pl.hp <= 0) {
      pl.hp = 0; pl.alive = false; g.over = true; fx.slowmo(1.2)
      const o = call('gameOver', g.score) // ein Objekt als Antwort ergänzt Titel und Text des Ende-Schirms
      later(() => S.zeigeEnde(free ? 0 : g.wave, { title: spec.text?.over || 'Ausgeschaltet!', ...(o && typeof o === 'object' ? o : null) }), 1400)
    }
  }
  // Blick auf einen Punkt richten (Tests, Probespiel)
  function aimAt(x, y, z) { const e = shotEye(bewAuge), dx = x - e.x, dy = y - e.y, dz = z - e.z; S.pl.yaw = Math.atan2(-dx, -dz); S.pl.pitch = Math.atan2(dy, Math.hypot(dx, dz)); S.pl.punch.set(0, 0) }
  return { makePlayer, movePlayer, setCrouch, standBlocked, teleport, eyePos, shotEye, eyeH, aimDir, aimAt, hurtPlayer }
}
