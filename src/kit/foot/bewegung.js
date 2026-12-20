// Spieler: Charakter-Controller (laufen, sprinten, ducken, springen), Augpunkt, Schaden.
import * as THREE from 'three/webgpu'
import { WEAPONS, weaponStats } from './data.js'
import { G_WORLD, G_PLAYER, G_ENEMY, G_PROP, G_GLASS, grp, qmask, clamp, lerp } from './kontext.js'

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
      hp: pd.hp, maxHp: pd.hp, alive: true, grounded: true, crouch: 0, crouched: false, lean: 0, slideT: 0, stamina: 1, sprint: false, ads: 0, weapons, cur: start, ammo, modes: {},
      reloadT: 0, reloadTotal: 0, fireCd: 0, burst: 0, trig: false, pumpT: 0, swapT: 0, lastHurt: -99, bob: 0, bobAmt: 0, dip: 0, lastStep: 0, bloom: 0, shots: 0, nadeHeld: false, deadT: 0, fallV: 0,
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
  function movePlayer(dt, I) {
    const pl = S.pl
    const p = P(), w = S.curW
    const vx = -Math.sin(pl.yaw), fz = -Math.cos(pl.yaw), rx = Math.cos(pl.yaw), rz = -Math.sin(pl.yaw) // vorn und rechts am Boden
    let mx = I.mx, my = I.my; const ml = Math.hypot(mx, my); if (ml > 1) { mx /= ml; my /= ml }
    setCrouch(!!I.crouch)
    pl.crouch = lerp(pl.crouch, pl.crouched ? 1 : 0, 1 - Math.exp(-dt * 12))
    // Zielen und Schießen gehen vor: wer bei gehaltenem Shift zielt oder feuert, hört sofort auf zu sprinten
    const sprintOk = I.sprint && my > 0.3 && !pl.crouched && !I.aim && !I.fire
    pl.sprint = sprintOk && ((pl.ads < 0.3 && pl.reloadT <= 0 && pl.stamina > 0.05 && pl.grounded) || (pl.sprint && pl.stamina > 0))
    if (p.stamina > 0) pl.stamina = clamp(pl.stamina + (pl.sprint ? -dt / p.stamina : dt / (p.stamina * 1.5)), 0, 1)
    let spd = p.speed * (pl.sprint ? p.sprint : 1) * (pl.crouched ? p.crouch : 1) * lerp(1, 0.55, pl.ads) * (w?.mobility ?? 1)
    const tx = (rx * mx + vx * my) * spd, tz = (rz * mx + fz * my) * spd
    const acc = pl.grounded ? (ml > 0.05 ? 62 : 46) : 6
    const dvx = tx - pl.vel.x, dvz = tz - pl.vel.z, dl = Math.hypot(dvx, dvz), st = Math.min(dl, acc * dt)
    if (dl > 1e-6) { pl.vel.x += dvx / dl * st; pl.vel.z += dvz / dl * st }
    if (I.jump && pl.grounded && !pl.jumpLock) { pl.vel.y = p.jump; pl.grounded = false; pl.jumpLock = true; if (pl.crouched) setCrouch(false) }
    if (!I.jump) pl.jumpLock = false
    pl.vel.y -= p.gravity * dt
    const wasGround = pl.grounded, vy0 = pl.vel.y
    const want = { x: pl.vel.x * dt, y: pl.vel.y * dt, z: pl.vel.z * dt }
    cc.computeColliderMovement(pl.col, want, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP | G_GLASS))
    const mv = cc.computedMovement()
    pl.grounded = cc.computedGrounded()
    if (cc.numComputedCollisions() > 0) { pl.vel.x = mv.x / dt; pl.vel.z = mv.z / dt }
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
    if (ny < -30) { pl.body.setTranslation({ x: spawn.x, y: spawnY() + 1, z: spawn.z }, true); pl.vel.set(0, 0, 0) }
    // Schritte
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    if (pl.grounded && hs > 0.5) {
      const before = Math.floor(pl.bob / Math.PI)
      pl.bob += dt * hs * (pl.sprint ? 1.55 : 1.9)
      if (Math.floor(pl.bob / Math.PI) !== before) { const s = S.welt.underfoot(); sfx.step(s, (pl.crouched ? 0.35 : pl.sprint ? 1 : 0.7), ((Math.floor(pl.bob / Math.PI) % 2) ? 0.15 : -0.15)) }
    }
    pl.bobAmt = lerp(pl.bobAmt, pl.grounded ? Math.min(1, hs / 5) : 0, 1 - Math.exp(-dt * 8))
  }
  function eyePos(out) { return out.set(S.pl.pos.x, S.pl.pos.y + eyeH(), S.pl.pos.z) }
  // Schüsse starten genau dort, wo das letzte Bild gezeichnet wurde (ohne Wackeln) – Treffer sitzen auf der Visierspitze
  function shotEye(out) { eyePos(out); return viewEye.distanceTo(out) < 0.5 ? out.copy(viewEye) : out }
  function teleport(x, y, z, yaw) {
    const pl = S.pl
    if (y == null) y = S.welt.groundY(x, z)
    pl.body.setTranslation({ x, y: y + 0.9 + 0.05, z }, true); pl.pos.set(x, y + 0.05, z); pl.vel.set(0, 0, 0)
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
      later(() => hud.gameOver?.(g.score, free ? 0 : g.wave, { title: spec.text?.over || 'Ausgeschaltet!', ...(o && typeof o === 'object' ? o : null) }), 1400)
    }
  }
  // Blick auf einen Punkt richten (Tests, Probespiel)
  function aimAt(x, y, z) { const e = shotEye(bewAuge), dx = x - e.x, dy = y - e.y, dz = z - e.z; S.pl.yaw = Math.atan2(-dx, -dz); S.pl.pitch = Math.atan2(dy, Math.hypot(dx, dz)); S.pl.punch.set(0, 0) }
  return { makePlayer, movePlayer, setCrouch, standBlocked, teleport, eyePos, shotEye, eyeH, aimDir, aimAt, hurtPlayer }
}
