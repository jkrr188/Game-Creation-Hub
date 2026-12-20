// Zu-Fuß-/Ego-Shooter-Laufzeit (runtime: 'foot'): Rapier-Charakter-Controller, Waffen mit Aufsätzen,
// Soldaten-KI (Patrouille → Alarm → Deckung/Seitwärts → Feuer), deutsches HUD, Handy-Steuerung.
// Gleicher Vertrag wie runGame/runMoto (init/step/render/setInput/…/retune/setGround/setSky/world/dispose).
import * as THREE from 'three/webgpu'
import { styleBase } from '../styles.js'
import { shadowsOn } from '../prefs.js'
import { reportModelError, loadSky } from '../assets.js'
import { WEAPONS, TYPEN, evalCount, squadFor, MODE_NAMES, POW } from './data.js'
import { buildSoldier } from './soldier.js'
import { createKontext, G_WORLD, G_PLAYER, G_ENEMY, G_HEAD, G_PROP, G_GLASS, grp, qmask, clamp, lerp, wrap, surfaceOf } from './kontext.js'
import { createWelt } from './welt.js'
import { createBewegung } from './bewegung.js'
import { createEingabe } from './eingabe.js'
import { createWaffen } from './waffen.js'
import { createEffekte } from './effekte.js'
import { createAutos } from './autos.js'
import { createSchrank } from './schrank.js'
import { createViewmodel } from './viewmodel.js'
import { createBild } from './bild.js'

export { footSetup, WEAPONS, ATTACHMENTS, weaponStats, ZEITEN } from './data.js'
export { surfaceOf } from './kontext.js'
export const defineGame = spec => spec

export function runFoot(opts) {
  const S = createKontext(opts)
  const { R, world, spec, root, scene, camera, audio, hud, fx, sfx, fhud, g, enemies, coverPts, surfOf, carOf, byCol, cars, rnd, stage, W, size, free, ctx, P, E, call, skySpec, spawn } = S
  const cams = ['ego']
  const oldNear = camera.near; camera.near = 0.03; camera.updateProjectionMatrix()
  scene.add(camera)
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const tmpA = new THREE.Vector3(), tmpB = new THREE.Vector3(), augeKi = new THREE.Vector3(), bewAuge = new THREE.Vector3()
  const fireDir = new THREE.Vector3(), eyeTmp = new THREE.Vector3(), schussAuge = new THREE.Vector3(), muendung = new THREE.Vector3(), wurfV = new THREE.Vector3(), vorn = new THREE.Vector3()
  const vmAuge = new THREE.Vector3(), vmVon = new THREE.Vector3()
  S.welt = createWelt(S)
  S.bewegung = createBewegung(S)
  S.eingabe = createEingabe(S, stage)
  S.waffen = createWaffen(S)
  S.effekte = createEffekte(S)
  // ---------- ki ----------
  const squad = W.squad || (styleBase(S.style()) === 'realistic' ? 'stadt' : 'wald')
  // area = [[x, z], …] (Ort daraus wählen, möglichst außer Sicht) · alert = weiß sofort, wo der Spieler ist · hunt = verliert die Spur nie
  // typ = 'soldat' | 'schwer' (Panzerplatten, lange Salven, langsam) | 'sturm' (schnell, drängt nach vorn)
  function spawnEnemy({ pos, yaw, patrol, hp, squad: sq, hold, area, alert, hunt, typ } = {}) {
    const pl = S.pl
    const e0 = E(), TY = TYPEN[typ] || TYPEN.soldat
    sq ||= TY.squad; hp ??= (e0.hp + g.wave * 6) * (TY.hp || 1)
    let x, z
    let y0 = null // pos: [x, z] (Boden von oben) oder [x, y, z] (z. B. im Haus, Boden unter y)
    if (pos?.length === 3) [x, y0, z] = pos
    else if (pos) [x, z] = pos
    else { const s = spawnPoint(area); x = s.x; z = s.z; if (s.y != null) y0 = s.y }
    const y = y0 != null ? S.welt.groundY(x, z, y0 + 1.2) : S.welt.groundY(x, z)
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(x, y + 0.82, z))
    const col = world.createCollider(R.ColliderDesc.capsule(0.45, 0.3).setCollisionGroups(grp(G_ENEMY)), body)
    const head = world.createCollider(R.ColliderDesc.ball(0.15).setTranslation(0, 0.81, 0).setSensor(true).setCollisionGroups(grp(G_HEAD)), body)
    const mesh = buildSoldier(S.style(), squadFor(sq || squad, S.style())); mesh.scale.setScalar(TY.gross || 1); root.add(mesh)
    mesh.traverse(o => { if (o.isMesh) { o.castShadow = shadowsOn(S.quality()); o.receiveShadow = shadowsOn(S.quality()) } })
    const yy = yaw != null ? yaw * Math.PI / 180 : Math.atan2(pl.pos.x - x, pl.pos.z - z)
    const e = {
      type: 'enemy', alive: true, typ: TYPEN[typ] ? typ : 'soldat', art: TY, hp, maxHp: hp, body, col, head, mesh, pos: new THREE.Vector3(x, y, z), vel: new THREE.Vector3(), vy: 0,
      yaw: yy, wantYaw: yy, state: 'patrol', t: 0, react: 0, patrol: (patrol || []).map(([a, b]) => new THREE.Vector3(a, 0, b)), pi: 0, hold: !!hold,
      fireCd: 1 + rnd(), burst: 0, seeT: 0, sees: false, lookT: rnd() * 0.2, last: null, cover: null, crouch: 0, crouched: false, strafe: rnd() < 0.5 ? 1 : -1, decideT: 0, stuck: 0, goal: null,
      anim: { walk: 0, phase: rnd() * 6, crouch: 0, aim: 0, pitch: 0, hitT: 0, hitSide: 1, dead: 0, deadDir: 1, deadSide: 0 }, deadT: 0, flashT: 0, tags: new Set(),
      prev: new THREE.Vector3(x, y, z), prevYaw: yy, squad: sq || squad, hunt: !!hunt, huntT: 0, route: null, routeT: 0, lostT: 99, dodgeT: -1, dodgeS: 1, blockN: 0, flank: Math.floor(rnd() * 3) - 1,
    }
    byCol.set(col.handle, { e, head: false }); byCol.set(head.handle, { e, head: true })
    enemies.add(e); listeAlt = true
    if (alert) alertEnemy(e, pl.pos, 0.2 + rnd() * 0.5)
    return e
  }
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
  function alertEnemy(e, from, delay = null) {
    if (!e.alive) return
    e.last = from.clone ? from.clone() : new THREE.Vector3(from.x, from.y, from.z)
    if (e.state === 'patrol') { e.state = 'alert'; e.react = delay ?? E().reaction * (0.7 + rnd() * 0.6); e.hold = false }
  }
  function findCover(e) {
    if (!E().cover) return null
    const pp = S.pl.pos
    let best = null, bd = 1e9
    for (const c of coverPts) {
      if (c.used && c.used !== e && c.used.alive) continue
      if (c.blockT > g.time) continue // zuletzt nicht erreichbar
      if (c.y != null && Math.abs(c.y - e.pos.y) > 1.5) continue // andere Etage / Dach
      const de = Math.hypot(c.x - e.pos.x, c.z - e.pos.z), dp = Math.hypot(c.x - pp.x, c.z - pp.z)
      if (de > 16 || dp < 6) continue
      // Deckung zeigt vom Spieler weg (Block liegt zwischen Punkt und Spieler)
      const toP = ((pp.x - c.x) * -c.nx + (pp.z - c.z) * -c.nz) / dp
      if (toP < 0.55) continue
      const y = c.y ?? S.welt.groundY(c.x, c.z)
      if (S.welt.losTo({ x: c.x, y: y + Math.min(0.95, (c.h ?? 1.2) - 0.15), z: c.z }, { x: pp.x, y: pp.y + 1.2, z: pp.z })) continue
      if (!S.welt.losTo({ x: c.x, y: y + 1.22, z: c.z }, { x: pp.x, y: pp.y + 1.25, z: pp.z })) continue // im Stehen muss man drüberschießen können
      const s = de + dp * 0.2
      if (s < bd) { bd = s; best = c }
    }
    return best
  }
  function stepEnemy(e, dt, i) {
    const pl = S.pl
    const e0 = E()
    if (!e.alive) {
      e.deadT += dt; e.anim.dead = Math.min(1.2, e.anim.dead + dt * 1.6)
      if (e.deadT > 14) { e.pos.y -= dt * 0.25; if (e.deadT > 18) removeEnemy(e) }
      return
    }
    e.t += dt; e.anim.hitT -= dt; e.flashT -= dt; e.supp = e.art.zaeh ? 0 : Math.max(0, (e.supp || 0) - dt)
    const pe = S.bewegung.eyePos(augeKi), ep = { x: e.pos.x, y: e.pos.y + (e.crouched ? 1.05 : 1.55), z: e.pos.z }
    const dx = pl.pos.x - e.pos.x, dz = pl.pos.z - e.pos.z, dist = Math.hypot(dx, dz)
    // Sehen (gestaffelt, alle 0,15 s)
    e.lookT -= dt
    if (e.lookT <= 0) {
      e.lookT = 0.15
      const face = Math.abs(wrap(Math.atan2(dx, dz) - e.yaw))
      const inView = pl.alive && dist < e0.sight * (pl.crouched ? 0.75 : 1) && (face < 1.15 || dist < 7 || e.state !== 'patrol')
      e.sees = inView && (S.welt.losTo(ep, pe) || S.welt.losTo(ep, { x: pl.pos.x, y: pl.pos.y + 0.9, z: pl.pos.z }))
    }
    if (e.sees) { e.seeT += dt; e.last = pl.pos.clone(); e.lostT = 0; e.route = null; e.routeT = 0 }
    else {
      e.seeT = 0; e.lostT += dt
      if (e.hunt && e.state !== 'patrol' && (e.huntT -= dt) <= 0) { e.huntT = 3 + rnd() * 2; e.last = pl.pos.clone() }
    }
    const weit = !e0.infected && !e.sees && !!e.last && Math.hypot(e.last.x - e.pos.x, e.last.z - e.pos.z) > 12 // unterwegs zum Einsatzort
    // Zustände
    let goal = null, speed = 0, faceTo = null, wantCrouch = false
    if (e0.infected) {
      // Nahkampfangriff nur bei freier Sicht. Bei Hindernissen seitlich ausweichen.
      e.fireCd -= dt
      faceTo = pl.pos
      speed = e0.speed * (e.runner ? 1.48 : 1)
      goal = pl.pos
      if (e.stuck > 0.22) e.detour = 0.65
      if (e.detour > 0) {
        e.detour -= dt
        goal = { x: e.pos.x + dz * e.strafe, z: e.pos.z - dx * e.strafe }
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
      if (e.react <= 0) { e.state = 'combat'; e.decideT = 0; e.fireCd = 0.15 + rnd() * 0.3 }
    } else {
      faceTo = e.last || pl.pos
      e.decideT -= dt
      if (e.decideT <= 0) {
        e.decideT = 1.8 + rnd() * 2
        if (e.cover && e.cover.used === e) e.cover.used = null
        e.cover = null
        if (weit && !(e.supp > 0)) { e.state = 'combat'; e.decideT = 0.6 } // erst hinlaufen, dann kämpfen
        else if ((!e.art.zaeh && !e.art.nah && e.hp < e.maxHp * 0.75 || e.supp > 0 || rnd() < (e.art.zaeh || e.art.nah ? 0.25 : 0.65)) &&(e.cover = findCover(e))) { e.cover.used = e; e.state = 'cover'; e.peekT = 1.2 + rnd(); e.decideT = 4 + rnd() * 3 }
        else { e.state = 'combat'; e.strafe = rnd() < 0.5 ? -e.strafe : e.strafe }
      }
      if (e.state === 'cover' && e.cover) {
        const c = e.cover, dc = Math.hypot(c.x - e.pos.x, c.z - e.pos.z)
        if (dc > 0.45) { goal = new THREE.Vector3(c.x, 0, c.z); speed = e0.speed * 1.1 }
        else {
          e.peekT -= dt
          // unter Beschuss unten bleiben – aber höchstens ~2 s am Stück, dann kurz hoch und zurückschießen
          e.upT = Math.max(0, (e.upT || 0) - dt)
          const pinned = e.supp > 0.4 && e.upT <= 0
          if (pinned) { e.pinT = (e.pinT || 0) + dt; if (e.pinT > 2.2) { e.pinT = 0; e.upT = 1.2 + rnd() * 0.5 } } else e.pinT = Math.max(0, (e.pinT || 0) - dt)
          wantCrouch = (e.peekT > 0 && e.upT <= 0) || pinned
          if (e.peekT < -1.3 - rnd() * 0.4) e.peekT = 1 + rnd() * 1.5
        }
      } else if (e.last) {
        const lx = e.last.x - e.pos.x, lz = e.last.z - e.pos.z, ld = Math.hypot(lx, lz) || 1
        if (!e.sees && ld > 3) {
          if ((e.routeT -= dt) <= 0 || !e.route) { e.routeT = 3.5 + rnd(); e.route = weit ? streetRoute(e, e.last) : [] }
          while (e.route.length && Math.hypot(e.route[0].x - e.pos.x, e.route[0].z - e.pos.z) < 2.4) e.route.shift()
          goal = e.route[0] || e.last; speed = e0.speed * (weit ? 1.25 : 1)
        }
        else {
          const want = ld > (e.art.nah ? 9 : 22) ? 1 : ld < (e.art.nah ? 4 : 9) ? -1 : 0
          goal = new THREE.Vector3(e.pos.x + (-lz / ld) * e.strafe * 3 + lx / ld * want * 3, 0, e.pos.z + (lx / ld) * e.strafe * 3 + lz / ld * want * 3); speed = e0.speed * 0.6
        }
      }
      // Schießen in Salven
      e.fireCd -= dt
      // Kurz nach Sichtverlust: ein paar ungezielte Feuerstöße auf die letzte bekannte Stelle (treffen nie, halten nur nieder)
      const blind = !e.sees && e.lostT < 3.5 && e.last, tx = blind ? e.last.x - e.pos.x : dx, tz = blind ? e.last.z - e.pos.z : dz
      if ((e.sees || blind) && pl.alive && !wantCrouch && e.fireCd <= 0 && Math.abs(wrap(Math.atan2(tx, tz) - e.yaw)) < 0.35) {
        // Mündung hinter Dach oder Mauer? Nicht ins eigene Versteck schießen, sondern besser hinstellen
        const mz = enemyMuzzle(e, tmpA), frei = blind || S.welt.losTo(mz, { x: pl.pos.x, y: pl.pos.y + (pl.crouched ? 0.8 : 1.25), z: pl.pos.z }) || S.welt.losTo(mz, pe)
        if (!frei) {
          e.fireCd = 0.2
          if (++e.blockN > 4) { e.blockN = 0; if (e.cover) { e.cover.blockT = g.time + 10; e.cover.used = null; e.cover = null } e.state = 'combat'; e.decideT = 0.9; e.strafe *= -1 }
        } else {
          e.blockN = 0; enemyShoot(e, dist, blind)
          e.burst++
          if (e.burst >= e0.burst * (e.art.salve || 1) + Math.floor(rnd() * 3)) { e.burst = 0; e.fireCd = (blind ? 1.1 : 0.7) + rnd() * 0.9 } else e.fireCd = 0.11 + rnd() * 0.05
        }
      }
    }
    speed *= e.art.tempo || 1
    if (e.anim.hitT > 0.15 && !e.art.zaeh) speed *= 0.2 // Treffer: kurz ins Stocken
    // Ducken (Kopf-Kollider wandert mit)
    if (wantCrouch !== e.crouched) { e.crouched = wantCrouch; e.col.setHalfHeight(wantCrouch ? 0.22 : 0.45); e.col.setTranslationWrtParent({ x: 0, y: wantCrouch ? -0.23 : 0, z: 0 }); e.head.setTranslationWrtParent({ x: 0, y: wantCrouch ? 0.33 : 0.81, z: 0 }) }
    e.anim.crouch = lerp(e.anim.crouch, wantCrouch ? 1 : 0, 1 - Math.exp(-dt * 8))
    // Bewegen
    let vx = 0, vz = 0
    if (goal && speed > 0) { const gx = goal.x - e.pos.x, gz = goal.z - e.pos.z, gl = Math.hypot(gx, gz); if (gl > 0.2) {
      let ux = gx / gl, uz = gz / gl
      // Hindernis voraus (Auto, Tonne, Wand): seitlich vorbei, auf der freieren Seite (Infizierte haben ihr eigenes Ausweichen)
      e.dodgeT -= dt
      if (!e0.infected && e.dodgeT <= 0 && e.lookT === 0.15 && gl > 1.4) {
        const frei = a => { const c = Math.cos(a), s = Math.sin(a), l = Math.min(2.4, gl); ray.origin = { x: e.pos.x, y: e.pos.y + 0.6, z: e.pos.z }; ray.dir = { x: ux * c + uz * s, y: 0, z: -ux * s + uz * c }; const h = world.castRay(ray, l, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD)); return h ? h.timeOfImpact : 9 }
        if (frei(0) < 9) { // Seite beim Weiter-Ausweichen beibehalten, sonst pendelt er vor breiten Wänden hin und her
          if (e.dodgeT < -0.6) { const a = frei(0.95), b = frei(-0.95); e.dodgeS = a === b ? e.dodgeS : a > b ? 1 : -1 }
          e.dodgeT = 0.5
        }
      }
      if (!e0.infected && e.dodgeT > 0) { const a = e.dodgeS * 1.1, c = Math.cos(a), s = Math.sin(a); [ux, uz] = [ux * c + uz * s, -ux * s + uz * c] }
      vx = ux * speed; vz = uz * speed
    } }
    e.vel.x = lerp(e.vel.x, vx, 1 - Math.exp(-dt * 8)); e.vel.z = lerp(e.vel.z, vz, 1 - Math.exp(-dt * 8))
    e.vy = e.grounded ? -0.5 : e.vy - 15 * dt
    ecc.computeColliderMovement(e.col, { x: e.vel.x * dt, y: e.vy * dt, z: e.vel.z * dt }, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_ENEMY | G_PROP | G_GLASS))
    const mv = ecc.computedMovement(); e.grounded = ecc.computedGrounded()
    const b = e.body.translation()
    e.body.setNextKinematicTranslation({ x: b.x + mv.x, y: b.y + mv.y, z: b.z + mv.z })
    e.pos.set(b.x + mv.x, b.y + mv.y - 0.82, b.z + mv.z)
    const moved = Math.hypot(mv.x, mv.z) / dt
    if (speed > 0.5 && moved < speed * 0.3) { e.stuck += dt; if (e.stuck > 0.7) { e.stuck = 0; e.strafe *= -1; e.decideT = 0; e.dodgeS *= -1; e.dodgeT = 0.9; e.flank = 0; e.routeT = 0; if (e.state === 'patrol') e.pi++; if (e.state === 'cover' && e.cover) { e.cover.blockT = g.time + 12; e.cover.used = null; e.cover = null; e.state = 'combat' } } } else e.stuck = 0
    // Drehen
    if (faceTo && !(weit && e.lostT > 3.5 && moved > 0.5)) e.wantYaw = Math.atan2(faceTo.x - e.pos.x, faceTo.z - e.pos.z)
    else if (moved > 0.3) e.wantYaw = Math.atan2(e.vel.x, e.vel.z)
    e.yaw += clamp(wrap(e.wantYaw - e.yaw), -dt * 5, dt * 5)
    const aimPitch = faceTo ? Math.atan2(pl.pos.y + 1.2 - (e.pos.y + 1.4), Math.max(1, dist)) : 0
    e.anim.walk = lerp(e.anim.walk, Math.min(1, moved / 3), 1 - Math.exp(-dt * 6)); e.anim.phase += dt * moved * 2.1
    e.anim.aim = lerp(e.anim.aim, e.state === 'patrol' ? 0.35 : 1, 1 - Math.exp(-dt * 5)); e.anim.pitch = aimPitch
    if (e.pos.y < -20) removeEnemy(e)
  }
  function enemyMuzzle(e, out) {
    const s = Math.sin(e.yaw), c = Math.cos(e.yaw), lx = -0.08, lz = 0.78, y = e.pos.y + (e.crouched ? 0.85 : 1.22)
    return out.set(e.pos.x + lx * c + lz * s, y, e.pos.z - lx * s + lz * c)
  }
  function enemyShoot(e, dist, blind = false) {
    const pl = S.pl
    const e0 = E(), from = enemyMuzzle(e, tmpA)
    const moving = Math.hypot(pl.vel.x, pl.vel.z) > 3
    let chance = e0.accuracy * (e.art.ziel || 1) * clamp(1 - (dist - 8) / (e0.sight * 1.3), 0.2, 1) * (moving ? 0.7 : 1) * (pl.crouched ? 0.8 : 1) * (e.seeT < 0.8 ? 0.55 : 1) * (e.supp > 0 ? 0.5 : 1)
    const hitIt = !blind && rnd() < chance, zp = blind ? e.last : pl.pos
    const target = new THREE.Vector3(zp.x, zp.y + (pl.crouched ? 0.8 : 1.25), zp.z)
    if (!hitIt) { const a = rnd() * Math.PI * 2, r = 0.5 + rnd() * 1.1; target.x += Math.cos(a) * r; target.y += Math.sin(a) * r * 0.6 + 0.2; target.z += Math.sin(a) * r }
    const d = target.clone().sub(from), len = d.length(); d.divideScalar(len)
    ray.origin = { x: from.x, y: from.y, z: from.z }; ray.dir = { x: d.x, y: d.y, z: d.z }
    const h = world.castRayAndGetNormal(ray, len + 30, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PLAYER | G_PROP), undefined, e.body)
    if (blind && h && h.timeOfImpact < 3) return // Wand direkt vor der Mündung
    const t = h ? h.timeOfImpact : len + 30, to = from.clone().addScaledVector(d, t)
    S.effekte.tracer(from, to, false)
    e.flashT = 0.05
    const pan = clamp(sideOf(from), -1, 1)
    sfx.shot('gegner', { dist, pan: pan * 0.8 })
    if (S.quality() !== 'low' && dist < 45) fx.flash(from, 0xffb060, 16, 0.06, 9, true) // Mündungsfeuer beleuchtet Autos und Wände
    if (h && h.collider.handle === pl.col.handle) { if (!blind) S.bewegung.hurtPlayer(e0.damage * (0.8 + rnd() * 0.4), e) }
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
    e.hp -= n; e.anim.hitT = 0.3; e.anim.hitSide = rnd() < 0.5 ? 1 : -1
    // Getroffen im Freien: gleich neu entscheiden (meist Deckung suchen), nicht stehen bleiben
    e.supp = Math.max(e.supp || 0, 1.5); if (e.state === 'combat' && !e.art.zaeh) e.decideT = Math.min(e.decideT, 0.12 + rnd() * 0.2)
    if (src === pl || src == null) { alertEnemy(e, pl.pos, 0.2); if (e.state === 'patrol' || e.state === 'alert') { e.state = 'combat'; e.decideT = 0.4 } e.last = pl.pos.clone() }
    if (e.hp <= 0) killEnemy(e, { head, dir, weapon })
    return e.hp <= 0
  }
  function killEnemy(e, { head, dir, weapon }) {
    e.alive = false; e.state = 'dead'; listeAlt = true
    e.col.setEnabled(false); e.head.setEnabled(false)
    if (e.cover) e.cover.used = null
    const rel = dir ? wrap(Math.atan2(dir.x, dir.z) - e.yaw) : Math.PI
    e.anim.deadDir = Math.abs(rel) < Math.PI / 2 ? -1 : 1; e.anim.deadSide = Math.sin(rel) > 0 ? 1 : -1; e.anim.hitT = 0
    g.combo = g.comboT > 0 ? Math.min(8, g.combo + 1) : 1; g.comboT = 4
    const pts = (head ? 150 : 100) * (e.typ === 'schwer' ? 3 : 1) * g.combo
    g.score += pts; hud.pop?.(`+${pts}${g.combo > 1 ? ' ×' + g.combo : ''}`)
    fhud.hitmarker(true, head); sfx.kill()
    S.effekte.pow(e.pos.x, e.pos.y + 2, e.pos.z, S.pick(head ? POW.kopf : POW.kill))
    fhud.feed(`Du <em>✕</em> ${E().infected ? 'Infizierter' : e.art.name}${head ? ' · <em>Kopfschuss</em>' : ''}${weapon ? ' · ' + (WEAPONS[weapon]?.name || 'Auto-Explosion') : ''}`)
    if (rnd() < (E().drop ?? 0.45)) S.waffen.kiste(e.pos)
    // Alle in Hörweite sind alarmiert
    for (const o of enemies) if (o !== e && o.alive && o.pos.distanceTo(e.pos) < 20) alertEnemy(o, S.pl.pos)
    call('kill', { target: e, pos: { x: e.pos.x, y: e.pos.y, z: e.pos.z }, headshot: !!head, weapon })
  }
  function removeEnemy(e) {
    enemies.delete(e); listeAlt = true; byCol.delete(e.col.handle); byCol.delete(e.head.handle)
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
  S.autos = createAutos(S)
  S.schrank = createSchrank(S)
  S.viewmodel = createViewmodel(S)
  S.bild = createBild(S)

  // ---------- Hauptschritt ----------
  // ---------- Hauptschritt ----------
  function step(dt) {
    const pl = S.pl
    if (!pl) return
    S.frisch()
    S.bild.keepPrev()
    if (g.paused || S.schrank.auf) return
    S.eingabe.takeLook()
    g.time += dt
    call('tick', dt); call('step', dt)
    if (g.comboT > 0) g.comboT -= dt; else g.combo = 1
    const I = S.I = S.eingabe.readInput()
    S.curW = S.waffen.stats()
    if (pl.alive) {
      if (I.lookX || I.lookY) { pl.yaw -= I.lookX; pl.pitch = clamp(pl.pitch - I.lookY, -1.5, 1.5) }
      if (I.slot != null && I.slot >= 0) S.waffen.selectWeapon(I.slot)
      if (I.next) S.waffen.selectWeapon(pl.cur + I.next)
      S.curW = S.waffen.stats()
      if (I.mode) { pl.modes[S.curW.id] = ((pl.modes[S.curW.id] || 0) + 1) % S.curW.modes.length; hud.toast?.(MODE_NAMES[S.curW.modes[pl.modes[S.curW.id]]] || '', 600) }
      pl.ads = clamp(pl.ads + (I.aim && pl.swapT <= 0 && S.viewmodel.vm.retract < 0.35 && (pl.reloadT <= 0 || S.curW.perShell) ? 1 : -1) * dt / Math.max(0.05, S.curW.adsTime), 0, 1)
      S.bewegung.movePlayer(dt, I)
      S.waffen.weaponStep(dt, I)
      // Erholung
      const p = P()
      if (p.regen > 0 && g.time - pl.lastHurt > p.regenDelay && pl.hp < pl.maxHp) pl.hp = Math.min(pl.maxHp, pl.hp + p.regen * dt)
      S.waffen.stepKisten(dt)
    } else {
      pl.deadT += dt; pl.vel.set(0, 0, 0); pl.ads = Math.max(0, pl.ads - dt / 0.15); pl.sprint = false
      if (!pl.grounded) S.bewegung.movePlayer(dt, { mx: 0, my: 0 })
    }
    let i = 0
    for (const e of [...enemies]) stepEnemy(e, dt, i++)
    S.waffen.stepProjs(dt)
    if (cars.length) S.autos.stepCars(dt)
    if (S.bau) { const others = []; for (const e of enemies) if (e.alive) others.push(e.pos); S.bau.update(dt, pl.pos, others) }
    world.step()
    // Welle geschafft?
    if (!free && S.waves && !g.over && g.wave > 0 && kiListe().length === 0) {
      g.waveDelay = (g.waveDelay ?? 3) - dt
      if (g.waveDelay <= 0) { call('waveCleared', g.wave); g.waveDelay = undefined; startWave() }
    }
  }
  S.ki = { spawnEnemy, stepEnemy, damageEnemy, killEnemy, alertEnemy, findCover, enemyShoot, startWave, liste: kiListe }
  return {
    async init(restore) {
      const { makeMaterial } = await import('../styles.js')
      S.makeMat = o => makeMaterial(S.style(), o.userData.role, o.userData.matOpts)
      await S.welt.laden()
      if (skySpec) { try { ctx.sky = await loadSky(skySpec, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      if (restore) { S.look.style = restore.style || S.look.style; S.look.quality = restore.quality || S.look.quality; g.score = restore.score || 0 }
      S.welt.build()
      world.step() // Kollider für Abfragen bekannt machen
      S.schrank.laden()
      S.bewegung.makePlayer(restore?.player)
      world.step()
      S.curW = S.waffen.stats()
      for (const s of spec.enemies?.place || []) spawnEnemy(s)
      S.waves = !free && (!!spec.enemies?.waves || !(spec.enemies?.place?.length))
      S.bild.applyLook()
      if (S.quality() !== 'low') for (let i = 0; i < 4; i++) fx.flash(new THREE.Vector3(0, -50, 0), 0xffb060, 0, 0.001, 1) // Licht-Pool vorab: kein Ruckler beim ersten Schuss
      S.bild.render(0)
      call('start', restore?.mission)
      world.step()
      if (S.waves) { g.wave = Math.max(0, (restore?.wave || 1) - 1); startWave() }
    },
    setInput: i => S.eingabe.setInput(i),
    step, render: dt => S.bild.render(dt),
    setAlpha: a => S.bild.setAlpha(a),
    setStyle(s) { S.look.style = s; S.bild.applyLook() },
    setQuality(q) { S.look.quality = q; S.bild.applyLook() },
    setCamera() { },
    get style() { return S.style() }, get quality() { return S.quality() }, get camera() { return 'ego' }, get cameras() { return cams },
    state() {
      return { style: S.look.style, quality: S.look.quality, cam: 'ego', mission: spec.on?.saveRun?.(g), wave: g.wave, score: g.score, player: { p: [S.pl.pos.x, S.pl.pos.y, S.pl.pos.z], yaw: S.pl.yaw, pitch: S.pl.pitch, hp: S.pl.hp, ammo: Object.fromEntries(Object.entries(S.pl.ammo).map(([k, v]) => [k, { ...v }])), weapon: S.waffen.curId(), grounded: S.pl.grounded, crouch: S.pl.crouched, ads: S.pl.ads, world: W.model?.url || null } }
    },
    // Regler: Waffenwerte werden pro Schuss gelesen; Aufsätze/Magazin hier nachziehen
    retune(key) {
      if (!S.pl) return
      S.frisch(); S.curW = S.waffen.stats()
      if (key === 'world.nass') S.bau?.setNass(spec.world?.nass)
      if (/^(weapons|loadout)\./.test(key)) S.waffen.magKappen()
      S.schrank.nachRegler(key) // Regler und Schrank bleiben gleich
    },
    setGround: v => S.welt.setGround(v),
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; S.bild.himmel(); return true },
    world: () => S.welt.info(),
    g, player: () => S.pl,
    // Helfer für Bau-Kit, Tests und Probespiel
    foot: { addCollider: (o, opts) => S.welt.addCollider(o, opts), addBox: o => S.welt.addBox(o), addObject: (obj, o) => S.welt.addObject(obj, o), removeObject: obj => S.welt.removeObject(obj), groundY: (x, z, from) => S.welt.groundY(x, z, from), R, world, cover: coverPts, surfaceOf, nav: () => S.nav },
    weapon: () => S.curW && { ...S.curW, ammo: { ...S.pl.ammo[S.curW.id] } },
    aimAt: (x, y, z) => S.bewegung.aimAt(x, y, z),
    errors: () => S.fehler, lock: () => S.eingabe.lock(), stats: () => ({ ...S.stats }),
    dispose() {
      call('dispose')
      S.eingabe.dispose()
      fhud.dispose(); sfx.dispose(); S.ende()
      S.welt.dispose(); S.effekte.dispose(); S.viewmodel.dispose(); S.waffen.dispose()
      fx.clear(); scene.remove(root); scene.remove(camera)
      camera.near = oldNear; camera.updateProjectionMatrix()
      world.free()
    },
  }
}
