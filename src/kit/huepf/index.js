// Hüpfspiel-Laufzeit (runtime: 'huepf'): 3D-Jump'n'Run aus der Verfolger-Sicht. Rapier-Charakter-Controller mit
// Spielgefühl (Beschleunigung, Kanten-Gnade, Sprung-Puffer, variable Sprunghöhe, Doppelsprung mit Salto, Dash, Wandrutschen +
// Wandsprung, Stampfer, Stauchen & Strecken, Staubwölkchen), Feder-Kamera mit Kollision und Nachführen, Schatten-Fleck,
// Level aus Daten (level.js), Sterne/Checkpoints/Ziel, Bestzeit + Geist der Bestzeit (läuft als durchsichtige Figur mit).
// Gleicher Vertrag wie runGame/runMoto/runFoot (init/step/render/setInput/…/retune/setGround/setSky/world/dispose).
import * as THREE from 'three/webgpu'
import { createWorld } from '../physics.js'
import { applyStyle, loeseLichter, styleBase, styleCam } from '../styles.js'
import { PREFS, shadowsOn } from '../prefs.js'
import { createFx } from '../fx.js'
import { BUILD } from '../models.js'
import { loadTextureSet, groundSpec, loadSky, reportModelError } from '../assets.js'
import { restyle, settleTree } from '../foot/mats.js'
import { createSfx } from '../foot/sfx.js'
import { HERO, CAM, zeit } from './data.js'
import { buildHero, animateHero } from './held.js'
import { createLevel, blobTex, setTopSet } from './level.js'
import { createHuepfHud } from './hud.js'
import { ergebnis, fehlerListe } from '../ergebnis.js'
import { rekordeFuer } from '../rekorde.js'

export { huepfSetup, HERO, CAM, TEILE, zeit } from './data.js'

const G_WORLD = 1, G_PLAYER = 2
const grp = member => (member << 16) | 0xffff
const qmask = mask => (0xffff << 16) | mask
const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const lerp = (a, b, t) => a + (b - a) * t
const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
const damp = (a, b, k, dt) => lerp(a, b, 1 - Math.exp(-k * dt))
function seeded(seed) { let s = (seed * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }
const HALF = 0.36, RAD = 0.38, CENTER = HALF + RAD // Kapsel: Mitte 0,74 m über den Füßen
const SURF = { l_gras: 'gras', l_holz: 'holz', l_holz_dunkel: 'holz', l_metall: 'metall', l_wackel: 'erde', l_stein: 'stein' }
const DUST = 0xf1dcc0

export function runHuepf({ R, scene, camera, renderer, spec, audio, hud }) {
  const world = createWorld(R)
  const ctx = { scene, renderer, lights: [], light: spec.world?.light }
  const fx = createFx(scene)
  const root = new THREE.Group(); root.name = 'huepf'; scene.add(root)
  const rnd = seeded(spec.world?.seed ?? 1)
  let style = spec.style || 'toon', quality = spec.quality || 'high'
  const W = () => spec.world || {}
  const P = () => ({ ...HERO, ...spec.player })
  const C = () => ({ ...CAM, ...spec.cam })
  const canvas = renderer.domElement, stage = canvas.parentElement || document.body
  const touch = (() => { try { return matchMedia('(pointer: coarse)').matches } catch { return false } })()
  const hh = createHuepfHud(stage, { touch })
  const sfx = createSfx(audio)
  const oldFar = camera.far, oldNear = camera.near; camera.far = 2000; camera.near = 0.1; camera.updateProjectionMatrix()
  const slug = spec.slug || spec.title
  const timers = new Set(); let disposed = false
  const later = (fn, ms) => { const id = setTimeout(() => { timers.delete(id); if (!disposed) fn() }, ms); timers.add(id); return id }

  // ---------- Hooks + g ----------
  const on = spec.on || {}
  // Fehler in Hooks: abgefangen, in errors() gesammelt (höchstens 50), Meldung im Spiel, das Spiel läuft weiter
  const fehler = fehlerListe({ zeit: () => g.time })
  const call = (name, ...a) => { try { return on[name]?.(g, ...a) } catch (e) { fehler.melde(name, e); hud.toast?.('Fehler im Hook ' + name) } }
  const g = {
    score: 0, combo: 1, time: 0, over: false, paused: false, info: undefined, wave: 0,
    stars: 0, coins: 0, deaths: 0, checkpoint: -1, ergebnis: null,
    fx, rnd, THREE, build: BUILD, text: spec.text || {},
    toast: (t, ms = 1400) => hud.toast?.(t, ms), big: t => hh.big(t),
    get player() { return pl }, enemies: () => [],
    get level() { return level }, get scene() { return root },
    get starsTotal() { return level?.stars.length || 0 },
    add: (obj, o) => addObject(obj, o), remove: obj => removeObject(obj),
    teleport: ({ x, y, z, yaw }) => teleport(x, y, z, yaw == null ? null : yaw * Math.PI / 180 + Math.PI), // yaw in Grad, 0 = Blick nach −z
    respawn: () => die(null),
    record: (name, v, { lower = false } = {}) => record(name, v, lower),
    end: (o = {}) => finish(o),
  }
  // Rekorde im Kit-Spielstand (rekorde.<name>); der alte Schlüssel spielwerk-rekord:<slug>:<name> wird beim ersten Zugriff
  // auf diesen Namen übernommen und bleibt stehen. Der Geist der Bestzeit bleibt unter spielwerk-geist:<slug>.
  // Mit spec.level.id (mehrere Level, z. B. aus einer Kampagne) gelten Rekorde und Geist je Level: '<name>:<id>'.
  const rek = rekordeFuer(hud, slug), lk = spec.level?.id ? ':' + spec.level.id : ''
  const rekKey = name => {
    const key = String(name) + lk
    rek.uebernehmeAlt([{ schluessel: `spielwerk-rekord:${slug}:${key}`, nach: ['rekorde', key], lese: t => { const v = JSON.parse(t); return typeof v === 'number' ? v : undefined } }])
    return key
  }
  function record(name, v, lower) {
    const r = rek.rekord(rekKey(name), v, { besser: lower ? 'kleiner' : 'groesser' })
    return { best: r.best, neu: r.neu, alt: r.alt }
  }
  const peek = name => rek.bestwert(rekKey(name))

  // ---------- Welt ----------
  let level = null, groundTex = null
  const fixed = world.createRigidBody(R.RigidBodyDesc.fixed())
  const own = []
  function addObject(obj, o = {}) {
    if (!obj?.isObject3D) throw new Error('g.add braucht ein 3D-Objekt (z. B. g.build.crate())')
    if (o.x != null || o.z != null) obj.position.set(o.x ?? 0, o.y ?? groundY(o.x ?? 0, o.z ?? 0), o.z ?? 0)
    if (o.yaw != null) obj.rotation.y = o.yaw * Math.PI / 180
    root.add(obj)
    obj.traverse(m => { if (m.isMesh) { m.castShadow = m.receiveShadow = shadowsOn(quality); if (m.userData.role && !m.userData.footMat) m.material = makeMat(m) } })
    settleTree(obj)
    if (o.solid) {
      obj.updateMatrixWorld(true)
      const out = obj.userData.colliders = []
      obj.traverse(m => {
        if (!m.isMesh || !m.geometry?.attributes.position) return
        const pa = m.geometry.attributes.position, idx = m.geometry.index, v = new THREE.Vector3(), vs = new Float32Array(pa.count * 3)
        for (let k = 0; k < pa.count; k++) { v.fromBufferAttribute(pa, k).applyMatrix4(m.matrixWorld); vs.set([v.x, v.y, v.z], k * 3) }
        const is = idx ? new Uint32Array(idx.array) : Uint32Array.from({ length: pa.count }, (_, k) => k)
        out.push(world.createCollider(R.ColliderDesc.trimesh(vs, is).setCollisionGroups(grp(G_WORLD)), fixed))
      })
    }
    return obj
  }
  function removeObject(obj) { for (const c of obj?.userData.colliders || []) world.removeCollider(c, false); obj?.parent?.remove(obj) }
  let makeMat = () => new THREE.MeshBasicMaterial()
  const down = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: -1, z: 0 })
  function groundY(x, z, from = 200) {
    down.origin = { x, y: from, z }
    const h = world.castRay(down, from + 200, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return h ? from - h.timeOfImpact : 0
  }

  // ---------- Spielfigur ----------
  const cc = world.createCharacterController(0.03)
  cc.setUp({ x: 0, y: 1, z: 0 }); cc.enableAutostep(0.32, 0.2, false); cc.enableSnapToGround(0.3)
  cc.setMaxSlopeClimbAngle(50 * Math.PI / 180); cc.setMinSlopeSlideAngle(60 * Math.PI / 180); cc.setSlideEnabled(true)
  let pl = null, hero = null, ghostMesh = null
  function makePlayer(st) {
    const s = level.start
    const body = world.createRigidBody(R.RigidBodyDesc.kinematicPositionBased().setTranslation(s.x, s.y + CENTER + 0.05, s.z))
    const col = world.createCollider(R.ColliderDesc.capsule(HALF, RAD).setCollisionGroups(grp(G_PLAYER)), body)
    pl = {
      body, col, pos: new THREE.Vector3(s.x, s.y + 0.05, s.z), vel: new THREE.Vector3(), yaw: s.yaw + Math.PI, grounded: false, wasGround: false,
      ground: null, groundSurf: 'gras', coyoteT: 0, bufferT: 0, jumpHeld: false, cutOk: false, airJumps: 1, airDash: 1, dashT: 0, dashCd: 0, dashDir: new THREE.Vector3(),
      wallT: 0, wallN: new THREE.Vector3(), lastWallN: null, wallLock: 0, sliding: false, pound: 0, poundT: 0, flipT: -1, squash: 0, invulT: 0, deadT: 0, dead: false, happyT: 0,
      stepT: 0, runDustT: 0, skidT: 0, skidding: 0, below: 0, cp: -1, lastJumpKind: '', airT: 0, alive: true,
    }
    if (st?.p) { teleport(st.p[0], st.p[1], st.p[2], st.yaw ?? null); pl.cp = st.cp ?? -1 }
  }
  function teleport(x, y, z, yaw) {
    if (y == null) y = groundY(x, z)
    pl.body.setTranslation({ x, y: y + CENTER + 0.05, z }, true); pl.pos.set(x, y + 0.05, z); pl.vel.set(0, 0, 0)
    pl.ground = null; pl.grounded = false; pl.dashT = 0; pl.pound = 0
    if (yaw != null) { pl.yaw = yaw; cam.yaw = yaw + Math.PI; }
    cam.snap = true
  }
  const fwdV = new THREE.Vector3(), rightV = new THREE.Vector3(), wish = new THREE.Vector3()
  function movePlayer(dt, I) {
    const p = P(), g0 = p.gravity
    pl.wasGround = pl.grounded
    // Plattform trägt mit (fahren + drehen), Förderband schiebt
    let carry = { x: 0, y: 0, z: 0 }
    const rider = pl.grounded ? pl.ground : null
    if (pl.grounded && pl.ground) {
      const c = level.carry(pl.ground, pl.pos)
      if (c) { carry = c; if (c.yaw) { pl.yaw += c.yaw; cam.yaw += c.yaw * 0.85 } }
      if (pl.ground.band) { const b = pl.ground, sp = b.band.tempo * (W().platformSpeed ?? 1); carry.x += -Math.sin(b.yaw) * sp * dt; carry.z += -Math.cos(b.yaw) * sp * dt; b.mulNow = W().platformSpeed ?? 1 }
    }
    // Eingabe relativ zur Kamera
    fwdV.set(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)); rightV.set(Math.cos(cam.yaw), 0, -Math.sin(cam.yaw))
    let mx = I.mx, my = I.my; const ml = Math.hypot(mx, my); if (ml > 1) { mx /= ml; my /= ml }
    wish.set(0, 0, 0).addScaledVector(rightV, mx).addScaledVector(fwdV, my)
    if (I.dir) wish.set(I.dir[0], 0, I.dir[1]).clampLength(0, 1)
    const wl = wish.length()
    // Zeiten
    pl.bufferT -= dt; pl.coyoteT -= dt; pl.dashCd -= dt; pl.wallT -= dt; pl.wallLock -= dt; pl.invulT -= dt
    if (I.jumpPressed) pl.bufferT = p.buffer
    if (pl.grounded) { pl.coyoteT = p.coyote; pl.airJumps = 1; pl.airDash = 1; pl.airT = 0; pl.lastWallN = null } else pl.airT += dt
    // Dash
    if (I.dashPressed && p.dash > 0 && pl.dashCd <= 0 && pl.dashT <= 0 && pl.pound === 0 && (pl.grounded || pl.airDash > 0)) {
      if (wl > 0.2) pl.dashDir.copy(wish).normalize(); else pl.dashDir.set(Math.sin(pl.yaw), 0, Math.cos(pl.yaw))
      pl.dashT = p.dashTime; pl.dashCd = 0.45; if (!pl.grounded) pl.airDash--
      pl.squash = 0.25; sound('dash'); fx.shake(0.05)
      fx.spawn(center(), { n: 6, color: 0xffffff, speed: 1.2, size: 0.35, life: 0.45, up: 0.3, glow: false, gravity: 0, soft: true, grow: 2 })
    }
    // Stampfer
    if (I.poundPressed && p.pound && !pl.grounded && pl.pound === 0 && pl.dashT <= 0 && pl.airT > 0.08) { pl.pound = 1; pl.poundT = 0.17; sound('poundStart'); pl.flipT = -1 }
    const hv = Math.hypot(pl.vel.x, pl.vel.z)
    if (pl.dashT > 0) {
      pl.dashT -= dt
      pl.vel.x = pl.dashDir.x * p.dash; pl.vel.z = pl.dashDir.z * p.dash; pl.vel.y = Math.max(pl.vel.y, 0) * 0.2
      if (pl.dashT <= 0) { const k = Math.min(p.dash, p.speed * 1.08) / p.dash; pl.vel.x *= k; pl.vel.z *= k }
      if ((g.time * 60 | 0) % 2 === 0 && quality !== 'low') fx.spawn(center(), { n: 1, color: 0xdff4ff, speed: 0.2, size: 0.5, life: 0.35, up: 0, glow: false, gravity: 0, soft: true, grow: 1.2 })
    } else if (pl.pound) {
      pl.vel.x = pl.vel.z = 0
      if (pl.pound === 1) { pl.vel.y = 0; pl.poundT -= dt; if (pl.poundT <= 0) { pl.pound = 2; pl.vel.y = -34 } }
      else pl.vel.y = -34
    } else {
      // Laufen: Beschleunigungs-Kurve, Umkehr-Schub, wenig Lenken in der Luft
      const tx = wish.x * p.speed, tz = wish.z * p.speed
      let a = p.accel * (pl.grounded ? 1 : p.airControl)
      if (wl < 0.05) a = pl.grounded ? p.accel * 1.5 : p.accel * p.airControl * 0.15
      else if (pl.vel.x * tx + pl.vel.z * tz < 0) a *= 1.9
      if (pl.wallLock > 0) a *= 0.2
      // Rutschbremse beim Umdrehen aus vollem Lauf: Staubfahne + Quietschen (liest sich wie ein echtes Abbremsen)
      pl.skidding = Math.max(0, pl.skidding - dt); pl.skidT -= dt
      if (pl.grounded && wl > 0.5 && hv > p.speed * 0.55 && pl.vel.x * wish.x + pl.vel.z * wish.z < -0.45 * hv * wl) {
        if (pl.skidding <= 0) sound('skid')
        if (pl.skidT <= 0 && quality !== 'low') { pl.skidT = 0.05; fx.spawn(feet(0.06), { n: 2, color: DUST, speed: 0.9, size: 0.3, life: 0.5, up: 0.6, glow: false, gravity: 0, soft: true, grow: 1.8 }) }
        pl.skidding = 0.18
      }
      // in der Luft schneller als Laufen (nach Dash/Trampolin) nicht abbremsen, nur lenken
      const keep = !pl.grounded && hv > p.speed && wl > 0.05
      const dvx = tx - pl.vel.x, dvz = tz - pl.vel.z, dl = Math.hypot(dvx, dvz), st = Math.min(dl, a * dt)
      if (dl > 1e-6 && !keep) { pl.vel.x += dvx / dl * st; pl.vel.z += dvz / dl * st }
      else if (keep) { const ang = Math.atan2(tx, tz), cur = Math.atan2(pl.vel.x, pl.vel.z), na = cur + clamp(wrap(ang - cur), -dt * 2.5, dt * 2.5); pl.vel.x = Math.sin(na) * hv * (1 - dt * 0.6); pl.vel.z = Math.cos(na) * hv * (1 - dt * 0.6) }
      // Springen (Puffer + Kanten-Gnade), Wandsprung, Doppelsprung
      if (pl.bufferT > 0) {
        const jv = h => Math.sqrt(2 * g0 * h)
        // Salto: beim Rutschbremsen (Umdrehen aus vollem Lauf) springen = extra hoch, mit Überschlag in die neue Richtung
        if (pl.grounded && pl.skidding > 0 && wl > 0.5) { pl.vel.y = jv(p.jumpHeight * 1.4); const k = p.speed * 0.45; pl.vel.x = wish.x / wl * k; pl.vel.z = wish.z / wl * k; pl.yaw = Math.atan2(wish.x, wish.z); pl.flipT = 0; pl.skidding = 0; jumped('salto') }
        else if (pl.grounded || pl.coyoteT > 0) { pl.vel.y = jv(p.jumpHeight); jumped('boden') }
        // Wandsprung nur von einer ANDEREN Wand als der letzten (Schacht: links-rechts-links), sonst klettert man eine Wand endlos hoch
        else if (p.wallJump && pl.wallT > 0 && !(pl.lastWallN && pl.lastWallN.dot(pl.wallN) > 0.866)) {
          (pl.lastWallN ||= new THREE.Vector3()).copy(pl.wallN)
          pl.vel.y = jv(p.jumpHeight * 0.85); pl.vel.x = pl.wallN.x * 8; pl.vel.z = pl.wallN.z * 8; pl.wallLock = 0.2; pl.yaw = Math.atan2(pl.wallN.x, pl.wallN.z); pl.airDash = 1
          jumped('wand')
        } else if (p.doubleJump && pl.airJumps > 0) { pl.airJumps--; pl.vel.y = jv(p.doubleJumpHeight); pl.flipT = 0; jumped('doppel'); if (wl > 0.2) { const k = Math.max(hv, p.speed * 0.8); pl.vel.x = wish.x / wl * k; pl.vel.z = wish.z / wl * k } }
      }
      // Variable Sprunghöhe: früh loslassen = kleiner Hüpfer
      if (!I.jump && pl.cutOk && pl.vel.y > 0) { pl.vel.y *= 0.45; pl.cutOk = false }
      if (pl.vel.y <= 0) pl.cutOk = false
      // Schwerkraft: fallen schneller als steigen, oben am Scheitel kurz schweben (Taste gehalten)
      let gm = pl.vel.y < 0 ? p.fallMul : 1
      if (I.jump && Math.abs(pl.vel.y) < 2.2 && !pl.grounded) gm *= 0.6
      pl.vel.y = Math.max(-p.maxFall, pl.vel.y - g0 * gm * dt)
      // Wandrutschen: in der Luft gegen eine Wand drücken bremst den Fall
      pl.sliding = !pl.grounded && pl.wallT > 0.06 && pl.vel.y < 0 && p.wallJump && wl > 0.2 && wish.x * -pl.wallN.x + wish.z * -pl.wallN.z > 0.3
      if (pl.sliding) { pl.vel.y = Math.max(pl.vel.y, -3.2); if ((g.time * 60 | 0) % 6 === 0) fx.spawn(center().addScaledVector(pl.wallN, -0.35), { n: 1, color: DUST, speed: 0.3, size: 0.25, life: 0.5, up: 0.4, glow: false, gravity: 0, soft: true, grow: 1.6 }) }
    }
    if (pl.flipT >= 0) { pl.flipT += dt / 0.42; if (pl.flipT >= 1) pl.flipT = -1 }
    // Bewegen (Rapier-Charakter-Controller), Boden einrasten nur ohne Steigen
    // Aufzug: steigt der Boden, NICHT zusätzlich nach unten ziehen – der Controller prüft gegen die alte Lage der Plattform,
    // die Schwerkraft würde die Figur sonst Schritt für Schritt in die Scheibe sinken lassen (und am Ende durchfallen)
    const riseUp = carry.y > 0 && pl.vel.y <= 0
    if (pl.grounded && pl.vel.y <= 0 && !riseUp) cc.enableSnapToGround(0.3); else cc.disableSnapToGround()
    const want = { x: pl.vel.x * dt + carry.x, y: (riseUp ? 0 : pl.vel.y * dt) + carry.y, z: pl.vel.z * dt + carry.z }
    const vy0 = pl.vel.y
    cc.computeColliderMovement(pl.col, want, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    const mv = cc.computedMovement()
    pl.grounded = cc.computedGrounded()
    let wall = null, groundCol = null, sideBounce = null
    for (let i = 0, n = cc.numComputedCollisions(); i < n; i++) {
      const c = cc.computedCollision(i); if (!c?.collider) continue
      const nn = c.normal1
      if (nn.y > 0.55) groundCol = c.collider
      else {
        const part = level.byHandle.get(c.collider.handle)
        if (part?.bounce) sideBounce = part // Trampolin seitlich angelaufen: hüpft trotzdem (Rand ist höher als eine Stufe)
        else if (Math.abs(nn.y) < 0.35) wall = nn
      }
    }
    if (cc.numComputedCollisions() > 0 && pl.dashT <= 0) { const rx = (mv.x - carry.x) / dt, rz = (mv.z - carry.z) / dt; if (Math.abs(rx) < Math.abs(pl.vel.x) - 0.05) pl.vel.x = rx; if (Math.abs(rz) < Math.abs(pl.vel.z) - 0.05) pl.vel.z = rz }
    if (want.y > 0 && mv.y < want.y * 0.4 && pl.vel.y > 0) { pl.vel.y = 0; pl.cutOk = false } // Kopf gestoßen
    if (wall && !pl.grounded) { const l = Math.hypot(wall.x, wall.z) || 1; pl.wallN.set(wall.x / l, 0, wall.z / l); pl.wallT = 0.14 }
    const b = pl.body.translation(), nx = b.x + mv.x, nz = b.z + mv.z
    let ny = b.y + mv.y
    // Aufzug: Füße auf die NEUE Oberkante der Plattform setzen (Strahl trifft sie noch an der alten Stelle, + ihr Hub)
    if (riseUp && rider?.moving) {
      down.origin = { x: nx, y: ny, z: nz }
      const h = world.castRay(down, CENTER + 0.6, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD), undefined, undefined, c => c.handle !== pl.col.handle)
      if (h && level.byHandle.get(h.collider.handle) === rider) {
        const top = ny - h.timeOfImpact + (rider.pos.y - rider.prevPos.y)
        ny = Math.max(ny, top + CENTER + 0.01); pl.grounded = true; groundCol = h.collider
      }
    }
    pl.body.setNextKinematicTranslation({ x: nx, y: ny, z: nz })
    pl.pos.set(nx, ny - CENTER, nz)
    // Boden-Teil (für Mitfahren, Trampolin, Wackel-Platten)
    if (pl.grounded) {
      if (!groundCol) { down.origin = { x: nx, y: ny, z: nz }; const h = world.castRay(down, CENTER + 0.2, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD), undefined, undefined, c => c.handle !== pl.col.handle); groundCol = h?.collider || null }
      pl.ground = groundCol ? level.byHandle.get(groundCol.handle) || null : null
      if (pl.vel.y < 0) pl.vel.y = 0
    } else pl.ground = null
    // Landen
    if (pl.grounded && !pl.wasGround) landed(vy0)
    // Wackel-Platte fängt an zu bröckeln, Trampolin wirft hoch
    if (sideBounce && pl.vel.y <= 0.5 && !pl.dead) { pl.grounded = true; pl.ground = sideBounce }
    const gp = pl.ground
    if (pl.grounded && gp?.crumble?.st === 'idle') { gp.crumble.st = 'shake'; gp.crumble.t = 0; sound('crack') }
    if (pl.grounded && gp?.bounce) {
      const boost = pl.lastPound ? 1.4 : 1
      pl.vel.y = Math.sqrt(2 * g0 * gp.bounce * boost); pl.grounded = false; pl.ground = null; pl.airJumps = 1; pl.airDash = 1; pl.cutOk = false; pl.flipT = pl.lastPound ? 0 : -1
      gp.squish = 1; pl.squash = 0.6; sound('boing'); fx.spawn(center(), { n: 10, color: 0xff8fb8, speed: 4, size: 0.12, life: 0.5, up: 3, glow: true, gravity: 9 })
      call('bounce', gp)
    }
    pl.lastPound = false
    // Schritte + Laufstaub
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    if (pl.grounded && hs > 1) {
      pl.stepT -= dt * hs
      if (pl.stepT <= 0) { pl.stepT = 1.25; sfx.step(pl.ground ? surfOf(pl.ground) : 'gras', 0.35 + hs * 0.03, 0) }
      pl.runDustT -= dt
      if (hs > p.speed * 0.75 && pl.runDustT <= 0 && quality !== 'low') { pl.runDustT = 0.12; fx.spawn(feet(0.05), { n: 1, color: DUST, speed: 0.4, size: 0.22, life: 0.45, up: 0.5, glow: false, gravity: 0, soft: true, grow: 1.5 }) }
    }
    // Blickrichtung der Figur
    if (pl.dashT > 0) pl.yaw = Math.atan2(pl.dashDir.x, pl.dashDir.z)
    else if (hs > 0.6 && pl.wallLock <= 0) pl.yaw += clamp(wrap(Math.atan2(pl.vel.x, pl.vel.z) - pl.yaw), -dt * 14, dt * 14)
  }
  function surfOf(part) { for (const e of part.P?.list || []) return SURF[e.key] || 'stein'; return part.typ === 'insel' ? 'gras' : part.typ === 'bruecke' ? 'holz' : part.typ === 'wackel' ? 'erde' : 'metall' }
  function jumped(kind) {
    pl.bufferT = 0; pl.coyoteT = 0; pl.grounded = false; pl.cutOk = kind !== 'doppel' ? true : true; pl.lastJumpKind = kind
    pl.squash = kind === 'doppel' ? 0.35 : 0.5
    sound(kind === 'doppel' || kind === 'salto' ? 'double' : kind === 'wand' ? 'wall' : 'jump')
    if (kind === 'salto') { sound('jump'); fx.spawn(feet(0.08), { n: 8, color: 0xffffff, speed: 2, size: 0.3, life: 0.5, up: 0.3, glow: false, gravity: 0, soft: true, grow: 1.8 }) }
    const n = kind === 'doppel' ? 8 : 5
    fx.spawn(kind === 'doppel' ? center().add(new THREE.Vector3(0, -0.6, 0)) : feet(0.08), { n, color: kind === 'doppel' ? 0xffffff : DUST, speed: kind === 'doppel' ? 2.2 : 1.3, size: 0.3, life: 0.5, up: 0.25, glow: false, gravity: 0, soft: true, grow: 1.8 })
    call('jump', kind)
  }
  function landed(vy0) {
    const imp = Math.max(0, -vy0), pounded = pl.pound === 2
    pl.pound = 0; pl.flipT = -1
    pl.squash = -Math.min(0.5, 0.08 + imp * 0.022) * (pounded ? 1.4 : 1)
    if (imp > 4 || pounded) {
      const n = pounded ? 14 : Math.min(8, 2 + imp * 0.3)
      for (let i = 0; i < n; i++) { const a = i / n * Math.PI * 2, p = feet(0.1); fx.spawn({ x: p.x + Math.cos(a) * 0.4, y: p.y, z: p.z + Math.sin(a) * 0.4 }, { n: 1, color: DUST, speed: pounded ? 3.2 : 1.6, size: pounded ? 0.45 : 0.3, life: 0.55, up: 0.3, glow: false, gravity: 0, soft: true, grow: 2 }) }
      sfx.land(Math.min(1, imp / 22 + (pounded ? 0.5 : 0)))
    }
    if (pounded) {
      fx.shake(0.32); sound('poundHit'); pl.lastPound = true
      const gp = pl.ground; if (gp?.crumble && (gp.crumble.st === 'idle' || gp.crumble.st === 'shake')) { gp.crumble.st = 'fall'; gp.crumble.t = 0; gp.crumble.vy = 2 }
      call('pound', gp)
    } else if (imp > 16) fx.shake(0.08)
  }
  const cV = new THREE.Vector3(), fV = new THREE.Vector3()
  const center = () => cV.set(pl.pos.x, pl.pos.y + CENTER, pl.pos.z).clone()
  const feet = (dy = 0) => fV.set(pl.pos.x, pl.pos.y + dy, pl.pos.z).clone()

  // ---------- Sterne, Checkpoints, Gefahren, Ziel ----------
  function checks(dt) {
    const c = center()
    // Sog: Sterne und Münzen in der Nähe fliegen die letzten Meter auf Pip zu (knapp daneben zählt trotzdem, fühlt sich saftig an)
    for (const s of level.stars) if (!s.taken) { const d = s.pos.distanceTo(c); if (d < 2.4) s.pos.lerp(c, 1 - Math.exp(-dt * (2.4 - d) * 9)) }
    for (const m of level.coins) if (!m.taken) { const d = m.pos.distanceTo(c); if (d < 1.9) m.pos.lerp(c, 1 - Math.exp(-dt * (1.9 - d) * 12)) }
    for (const s of level.stars) if (!s.taken && s.pos.distanceTo(c) < 1.3) {
      s.taken = true; s.t = 0; g.stars++; g.score += 100
      hh.starPop(); sound('star', g.stars); fx.hitstop(0.06)
      fx.spawn(s.pos, { n: 18, color: 0xffd21f, speed: 4, size: 0.12, life: 0.7, up: 3, glow: true, gravity: 6 })
      fx.spawn(s.pos, { n: 3, color: 0xfff1b0, speed: 0.5, size: 0.8, life: 0.5, up: 0.2, glow: false, gravity: 0, soft: true, grow: 2.5 })
      if (quality !== 'low') fx.flash(s.pos.clone(), 0xffd060, 8, 0.25, 6)
      if (g.stars === level.stars.length) { hh.big('Alle Sterne!'); later(() => sound('fanfare'), 250) }
      call('star', g.stars)
    }
    for (const m of level.coins) if (!m.taken && m.pos.distanceTo(c) < 1.1) { m.taken = true; m.t = 0; g.coins++; g.score += 10; sound('coin'); fx.spawn(m.pos, { n: 6, color: 0xffc533, speed: 2.5, size: 0.08, life: 0.4, up: 2, glow: true, gravity: 6 }); call('coin', g.coins) }
    for (const cp of level.checkpoints) {
      if (cp.active || Math.hypot(cp.pos.x - pl.pos.x, cp.pos.z - pl.pos.z) > 1.7 || Math.abs(cp.pos.y - pl.pos.y) > 2.5) continue
      for (const o of level.checkpoints) if (o.i <= cp.i) o.active = true
      if (cp.i > pl.cp) pl.cp = cp.i; g.checkpoint = pl.cp
      sound('checkpoint'); hh.big('Checkpoint ' + (cp.i+1) + '/' + level.checkpoints.length + ' · ' + Math.floor(g.time) + ' s')
      fx.spawn(cp.pos.clone().add(new THREE.Vector3(0, 2.4, 0)), { n: 22, color: 0x2fdc7c, speed: 4, size: 0.1, life: 0.8, up: 4, glow: true, gravity: 7 })
      call('checkpoint', cp.i)
    }
    const hz = level.hazardAt(pl.pos, W().hazards !== false)
    if (hz && pl.invulT <= 0) return die(hz.typ)
    if (pl.pos.y < level.killY) return die('tief')
    const gl = level.goal
    if (gl && c.distanceTo(gl.center) < 1.8) win()
  }
  // Sturz/Stacheln → kurz ausblenden, am letzten Checkpoint (oder Start) wieder rein
  function die(why) {
    if (pl.dead || g.over) return
    pl.dead = true; pl.deadT = 0
    if (why) { g.deaths++; sound(why === 'tief' ? 'fall' : 'ouch'); hud.toast?.(why === 'tief' ? 'Plumps!' : 'Autsch!', 900) }
    if (why && why !== 'tief') { fx.spawn(center(), { n: 14, color: 0x7fd8ff, speed: 3, size: 0.12, life: 0.6, up: 3, glow: true, gravity: 6 }); fx.shake(0.2) }
    hh.fade(true)
    call('fall', why || 'zurueck')
  }
  function respawn() {
    const cp = level.checkpoints[pl.cp], s = cp ? { x: cp.pos.x, y: cp.pos.y + 0.3, z: cp.pos.z, yaw: cp.yaw } : level.start
    teleport(s.x, s.y + 0.1, s.z, s.yaw + Math.PI)
    pl.dead = false; pl.invulT = 1; pl.squash = 0.5; pl.airJumps = 1; pl.airDash = 1
    hh.fade(false); sound('respawn')
    fx.spawn(center(), { n: 12, color: 0xffffff, speed: 2, size: 0.3, life: 0.5, up: 0.5, glow: false, gravity: 0, soft: true, grow: 2 })
  }
  // Ziel: Jubel, Feuerwerk, Bestzeit, Endbild
  let winInfo = null
  function win() {
    if (g.over) return
    const t = g.time, all = g.stars >= level.stars.length
    const best = record('zeit', t, { lower: true }), sb = record('sterne', g.stars, {})
    if (best.neu) saveGhost()
    winInfo = { t, best: best.best, neu: best.neu, stars: g.stars, all }
    pl.happyT = 0.001; pl.vel.set(0, 0, 0)
    sound('goal'); fx.slowmo(0.6)
    for (let i = 0; i < 7; i++) later(() => firework(), 150 + i * 280)
    const o = call('goal', { time: t, stars: g.stars, best: best.best, neu: best.neu, starRecord: sb.best }) || {}
    const starsTxt = '★'.repeat(g.stars) + '☆'.repeat(Math.max(0, level.stars.length - g.stars))
    const card = o.text ? null : { stars: g.stars, total: level.stars.length, coins: g.coins, deaths: g.deaths, time: zeit(t), best: zeit(best.best), neu: best.neu }
    finish({
      card,
      ergebnis: { ...ergebnis(true, 'ziel', [
        { name: 'Zeit', wert: zeit(t) },
        { name: 'Bestzeit', wert: zeit(best.best) },
        { name: 'Sterne', wert: `${g.stars} von ${level.stars.length}` },
        { name: 'Münzen', wert: g.coins },
        { name: 'Abstürze', wert: g.deaths },
        { name: 'Punkte', wert: g.score },
      ]), rekord: best.neu && best.alt != null }, // Rekord = eine frühere Zeit unterboten, nicht der erste Lauf
      title: o.title || (all ? 'Perfekt!' : 'Geschafft!'),
      text: o.text || `${starsTxt}\n${g.stars} von ${level.stars.length} Sternen${g.coins ? ` · ${g.coins} Münzen` : ''}\nZeit ${zeit(t)}${best.neu ? ' · Neue Bestzeit!' : ` · Bestzeit ${zeit(best.best)}`}${g.deaths ? `\n${g.deaths}× abgestürzt` : ''}`,
    }, 2600)
  }
  // Ende (Ziel oder g.end aus einem Hook): g.end({ title, text, geschafft, grund }) – ohne geschafft zählt es als nicht geschafft
  function finish(o, ms = 900) {
    if (g.over && !winInfo) return
    g.over = true
    g.ergebnis = o.ergebnis || ergebnis(!!o.geschafft, o.grund || (o.geschafft ? 'ziel' : 'ende'), [
      { name: 'Zeit', wert: zeit(g.time) },
      { name: 'Sterne', wert: `${g.stars} von ${level?.stars.length ?? 0}` },
      { name: 'Münzen', wert: g.coins },
      { name: 'Abstürze', wert: g.deaths },
      { name: 'Punkte', wert: g.score },
    ])
    o = { ...o, ergebnis: g.ergebnis }
    later(() => {
      if (locked) document.exitPointerLock?.() // Maus frei für „Nochmal“
      const e = document.getElementById('overTxt'); e?.classList.add('hp-end'); hud.gameOver?.(g.score, 0, o)
      if (o.card) hh.endCard(e, o.card)
    }, ms)
  }
  const FW = [0xff4d5e, 0xffd21f, 0x46a8ff, 0x2fdc7c, 0xff8fd8, 0xffffff]
  function firework() {
    const gl = level.goal, base = gl ? gl.center : center()
    const p = { x: base.x + (rnd() - 0.5) * 8, y: base.y + 5 + rnd() * 4, z: base.z + (rnd() - 0.5) * 8 }
    const col = FW[Math.floor(rnd() * FW.length)]
    fx.spawn(p, { n: quality === 'low' ? 18 : 36, color: col, speed: 7, size: 0.14, life: 1.1, up: 2, glow: true, gravity: 4 })
    if (quality !== 'low') fx.flash(new THREE.Vector3(p.x, p.y, p.z), col, 30, 0.35, 30)
    sound('boom')
  }

  // ---------- Geist der Bestzeit ----------
  const ghostKey = `spielwerk-geist:${slug}${lk}`
  const rec = []
  let ghost = null, ghostOk = true // nach Neuladen mitten im Lauf fehlt der Anfang → diesen Lauf nicht als Geist speichern
  function saveGhost() { if (!ghostOk || rec.length < 8) return; try { localStorage.setItem(ghostKey, JSON.stringify({ dt: 0.1, d: rec })) } catch { } }
  function loadGhost() { try { const v = JSON.parse(localStorage.getItem(ghostKey)); if (v?.d?.length > 8) return v } catch { } return null }
  function recordGhost() {
    if (g.over || pl.dead) return
    // Probe k gehört zur Zeit k/10 s; Lücken (Sturz, Pause) mit der letzten Probe füllen → Geist bleibt im Takt der Uhr
    const k = Math.round(g.time * 10), n = rec.length / 4
    if (k < n) return
    if (n > 0) for (let j = n; j < k; j++) rec.push(rec[(n - 1) * 4], rec[(n - 1) * 4 + 1], rec[(n - 1) * 4 + 2], rec[(n - 1) * 4 + 3])
    else if (k > 0) ghostOk = false
    rec.push(+pl.pos.x.toFixed(2), +pl.pos.y.toFixed(2), +pl.pos.z.toFixed(2), +wrap(pl.yaw).toFixed(2))
  }

  // ---------- Klänge (WebAudio aus Code) ----------
  const NOTE = n => 523.25 * Math.pow(2, n / 12)
  function sound(kind, n = 0) {
    sfx.custom(({ out, burst, tone }) => {
      const d = out(0.55)
      switch (kind) {
        case 'jump': tone(d, { f0: 260, f1: 560, dur: 0.13, vol: 0.28, type: 'sine' }); burst(d, { dur: 0.06, freq: 1800, q: 0.7, vol: 0.08 }); break
        case 'double': tone(d, { f0: 520, f1: 1040, dur: 0.14, vol: 0.22, type: 'triangle' }); tone(d, { f0: 1560, f1: 2100, dur: 0.12, vol: 0.08, type: 'sine', delay: 0.05 }); burst(d, { dur: 0.18, freq: 2600, q: 1.5, vol: 0.1, sweep: 1.6 }); break
        case 'wall': tone(d, { f0: 380, f1: 760, dur: 0.12, vol: 0.24, type: 'sine' }); burst(d, { dur: 0.05, freq: 900, q: 1, vol: 0.2 }); break
        case 'dash': burst(d, { dur: 0.26, freq: 1400, q: 0.9, vol: 0.32, sweep: 0.25, attack: 0.02 }); tone(d, { f0: 180, f1: 90, dur: 0.15, vol: 0.12, type: 'sine' }); break
        case 'poundStart': tone(d, { f0: 900, f1: 260, dur: 0.17, vol: 0.18, type: 'triangle' }); break
        case 'poundHit': tone(d, { f0: 85, f1: 32, dur: 0.38, vol: 0.7, type: 'sine' }); burst(d, { dur: 0.3, freq: 500, q: 0.5, vol: 0.5, type: 'lowpass', sweep: 0.3 }); break
        case 'boing': tone(d, { f0: 140, f1: 720, dur: 0.38, vol: 0.32, type: 'sine' }); tone(d, { f0: 280, f1: 1100, dur: 0.3, vol: 0.08, type: 'triangle', delay: 0.02 }); break
        case 'star': { const b = Math.min(n, 12); [0, 4, 7, 12].forEach((s, i) => tone(d, { f0: NOTE(b + s), f1: NOTE(b + s), dur: 0.16, vol: 0.16, type: 'triangle', delay: i * 0.055 })); tone(d, { f0: NOTE(b + 24), f1: NOTE(b + 26), dur: 0.4, vol: 0.05, type: 'sine', delay: 0.2 }); break }
        case 'coin': tone(d, { f0: 988, f1: 988, dur: 0.07, vol: 0.12, type: 'square' }); tone(d, { f0: 1319, f1: 1319, dur: 0.22, vol: 0.1, type: 'square', delay: 0.07 }); break
        case 'checkpoint': [0, 7, 12, 16].forEach((s, i) => tone(d, { f0: NOTE(s), f1: NOTE(s), dur: 0.3, vol: 0.13, type: 'triangle', delay: i * 0.09 })); break
        case 'fanfare': [0, 4, 7, 12, 7, 12].forEach((s, i) => tone(d, { f0: NOTE(s + 7), f1: NOTE(s + 7), dur: i === 5 ? 0.6 : 0.14, vol: 0.13, type: 'square', delay: i * 0.11 })); break
        case 'goal': [0, 4, 7, 12, 16, 19, 24].forEach((s, i) => tone(d, { f0: NOTE(s), f1: NOTE(s), dur: i === 6 ? 0.9 : 0.16, vol: 0.14, type: 'triangle', delay: i * 0.09 })); [0, 4, 7].forEach(s => tone(d, { f0: NOTE(s + 12), f1: NOTE(s + 12), dur: 1.1, vol: 0.07, type: 'sine', delay: 0.65 })); break
        case 'boom': burst(d, { dur: 0.6, freq: 700, q: 0.4, vol: 0.35, type: 'lowpass', sweep: 0.2 }); burst(d, { dur: 0.5, freq: 4000, q: 0.5, vol: 0.06, delay: 0.08, attack: 0.05 }); break
        case 'skid': burst(d, { dur: 0.22, freq: 2600, q: 2.2, vol: 0.12, sweep: 0.6 }); tone(d, { f0: 900, f1: 700, dur: 0.16, vol: 0.04, type: 'triangle' }); break
        case 'crack': burst(d, { dur: 0.12, freq: 900, q: 2, vol: 0.25 }); burst(d, { dur: 0.08, freq: 1600, q: 3, vol: 0.15, delay: 0.1 }); break
        case 'fall': tone(d, { f0: 700, f1: 120, dur: 0.6, vol: 0.18, type: 'triangle' }); break
        case 'ouch': tone(d, { f0: 520, f1: 180, dur: 0.25, vol: 0.22, type: 'square' }); burst(d, { dur: 0.12, freq: 2400, q: 1, vol: 0.15 }); break
        case 'respawn': tone(d, { f0: 400, f1: 900, dur: 0.18, vol: 0.15, type: 'sine' }); break
      }
    })
  }

  // ---------- Eingabe ----------
  let inp = {}
  const keys = new Set(), edges = { jump: false, dash: false, pound: false, back: false }
  let look = { x: 0, y: 0 }, locked = false, dragging = false
  const typing = t => t?.closest?.('input,textarea,select,[contenteditable]')
  const kd = e => {
    if (typing(e.target)) return
    if (e.target?.closest?.('button,a[href],[role=tab],[role=radio],[role=switch],[role=slider]') && ['Space', 'Enter'].includes(e.code)) return
    if (!e.repeat) {
      if (e.code === 'Space') edges.jump = true
      if (e.code === 'ShiftLeft' || e.code === 'ShiftRight') edges.dash = true
      if (e.code === 'KeyC') edges.pound = true // nicht Strg: Strg+W schließt sonst mitten im Sprung den Tab
      if (e.code === 'KeyR') edges.back = true
    }
    keys.add(e.code)
    if (e.code === 'KeyF' && locked) document.exitPointerLock?.()
  }
  const ku = e => keys.delete(e.code)
  const mm = e => { if (locked || dragging) { look.x += e.movementX || 0; look.y += e.movementY || 0 } }
  const mdn = e => { if (!locked && e.button === 0) dragging = true }
  const mup = () => { dragging = false }
  const blur = () => { keys.clear(); dragging = false }
  const click = () => {
    if (touch || locked || g.over || stage.classList.contains('photo')) return
    try { const r = canvas.requestPointerLock?.(); r?.catch?.(() => { }) } catch { }
  }
  const plc = () => { locked = document.pointerLockElement === canvas }
  addEventListener('keydown', kd); addEventListener('keyup', ku); addEventListener('blur', blur); document.addEventListener('mousemove', mm)
  canvas.addEventListener('mousedown', mdn); addEventListener('mouseup', mup); canvas.addEventListener('click', click); document.addEventListener('pointerlockchange', plc)
  const prev = { jump: false, dash: false, pound: false }
  function readInput() {
    const k = c => keys.has(c), T = hh.touch
    const I = {
      mx: (k('KeyD') || k('ArrowRight') ? 1 : 0) - (k('KeyA') || k('ArrowLeft') ? 1 : 0),
      my: (k('KeyW') || k('ArrowUp') ? 1 : 0) - (k('KeyS') || k('ArrowDown') ? 1 : 0),
      jump: k('Space') || !!inp.jump || T.jump, dash: k('ShiftLeft') || k('ShiftRight') || !!inp.dash || T.dash,
      pound: k('KeyC') || !!inp.pound || T.pound,
      dir: inp.dir || null,
    }
    if (!I.mx && !I.my) { I.mx = inp.moveX ?? 0; I.my = inp.moveY ?? 0 }
    if (T.move.x || T.move.y) { I.mx = T.move.x; I.my = T.move.y }
    try {
      const gp = navigator.getGamepads?.()[0]
      if (gp) {
        const ax = i => Math.abs(gp.axes[i] || 0) > 0.15 ? gp.axes[i] : 0
        if (ax(0) || ax(1)) { I.mx = ax(0); I.my = -ax(1) }
        look.x += ax(2) * 12; look.y += ax(3) * 8
        if (gp.buttons[0]?.pressed) I.jump = true; if (gp.buttons[2]?.pressed || gp.buttons[5]?.pressed) I.dash = true; if (gp.buttons[1]?.pressed || gp.buttons[4]?.pressed) I.pound = true
      }
    } catch { }
    // Tipp-Flanken vom Handy merken (Finger kann zwischen zwei Schritten schon wieder oben sein)
    I.jumpPressed = (I.jump && !prev.jump) || edges.jump || T.edge.jump; I.dashPressed = (I.dash && !prev.dash) || edges.dash || T.edge.dash; I.poundPressed = (I.pound && !prev.pound) || edges.pound || T.edge.pound
    if (T.edge.jump && !I.jump) I.jump = true // kurzer Tipp = voller Sprung für diesen Schritt
    I.back = edges.back || !!inp.back || T.edge.back
    T.edge.jump = T.edge.dash = T.edge.pound = T.edge.back = false
    prev.jump = I.jump; prev.dash = I.dash; prev.pound = I.pound
    edges.jump = edges.dash = edges.pound = edges.back = false
    I.camTurn = (k('KeyE') ? 1 : 0) - (k('KeyQ') ? 1 : 0)
    return I
  }

  // ---------- Hauptschritt ----------
  let camTurn = 0
  function step(dt) {
    if (g.paused || !pl) return
    if (!g.over) g.time += dt
    if (on.tick) call('tick', dt)
    const I = readInput(); camTurn = I.camTurn
    level.step(dt, W().platformSpeed ?? 1)
    if (pl.dead) { pl.deadT += dt; if (pl.deadT > 0.45) respawn() }
    else if (g.over) { pl.vel.x = pl.vel.z = 0; if (pl.happyT > 0) { pl.happyT += dt; if (cam.winYaw != null) pl.yaw += clamp(wrap(cam.winYaw - pl.yaw), -dt * 5, dt * 5) } if (!pl.grounded) movePlayer(dt, { mx: 0, my: 0 }); else movePlayer(dt, { mx: 0, my: 0, jumpPressed: pl.happyT > 0.3 && pl.happyT < 0.33, jump: true }) }
    else {
      movePlayer(dt, I)
      if (I.back) { die(null) }
      else checks(dt)
    }
    recordGhost()
    world.step()
  }

  // ---------- Bild ----------
  const cam = { yaw: 0, pitchOff: 0, lift: 0, down: 0, lead: new THREE.Vector3(), winYaw: null, dist: 7, tgt: new THREE.Vector3(), manualT: 9, snap: true, fov: 62 }
  const ball = new R.Ball(0.28), camDir = new THREE.Vector3(), camWant = new THREE.Vector3(), lookAt = new THREE.Vector3()
  let blob = null, t = 0
  function updateCamera(dt) {
    const c = C(), T = hh.touch
    const sens = 0.0026 * (PREFS.sens || 1) // Werkstatt → Kamera: Maus-Empfindlichkeit
    const lx = look.x + T.look.x * 1.7, ly = look.y + T.look.y * 1.7
    look.x = look.y = 0; T.look.x = T.look.y = 0
    if (!g.paused) {
      if (lx || ly || camTurn) cam.manualT = 0; else cam.manualT += dt
      cam.yaw -= lx * sens + camTurn * dt * 2.4
      cam.pitchOff = clamp(cam.pitchOff + ly * sens * (PREFS.invertY ? -1 : 1), -0.6, 0.9)
    }
    const base = Math.atan2(c.height, c.distance), dist = Math.hypot(c.height, c.distance)
    // Nachführen: beim Laufen langsam hinter die Figur, Neigung zurück
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    if (cam.manualT > 0.9 && c.align > 0 && hs > 1.5 && !g.over && !pl.dead) {
      const behind = Math.atan2(pl.vel.x, pl.vel.z) + Math.PI, d = wrap(behind - cam.yaw)
      const k = Math.abs(d) > 2.4 ? 0 : c.align * 2.2 * Math.min(1, hs / 6)
      cam.yaw += d * (1 - Math.exp(-dt * k))
    }
    if (cam.manualT > 2.5 && !(pl.happyT > 0)) cam.pitchOff = damp(cam.pitchOff, 0, 1.2, dt)
    // Ziel-Punkt: waagrecht schnell, senkrecht weich (beim Springen wackelt das Bild nicht)
    const px = pl.pos.x, py = pl.pos.y + 1.15, pz = pl.pos.z
    if (cam.snap) { cam.tgt.set(px, py, pz); cam.dist = dist }
    else {
      cam.tgt.x = damp(cam.tgt.x, px, 14, dt); cam.tgt.z = damp(cam.tgt.z, pz, 14, dt)
      cam.tgt.y = damp(cam.tgt.y, py, pl.grounded || py < cam.tgt.y - 1.2 ? 6 : 2.2, dt)
      cam.tgt.y = clamp(cam.tgt.y, py - 2.5, py + 2.5)
    }
    // Sieg: Kamera schwenkt auf einen freien Platz vor der Figur (ohne Baum im Bild), flacher Blick
    if (pl.happyT > 0) { if (cam.winYaw == null) cam.winYaw = pickWinYaw(dist); cam.yaw += wrap(cam.winYaw - cam.yaw) * (1 - Math.exp(-dt * 1.6)); cam.pitchOff = damp(cam.pitchOff, 0.25 - base, 2, dt) }
    // Tiefe lesen: hoch in der Luft über einer Lücke (Abgrund, ferne Landestelle) schaut die Kamera etwas mehr von oben
    const gap = !pl.grounded && !pl.dead && !g.over && (pl.below > 3.2 || pl.below < 0) && pl.vel.y < 1
    cam.down = damp(cam.down || 0, gap ? 0.2 : 0, gap ? 1.8 : 3, dt)
    let pitch = clamp(base + cam.pitchOff + cam.down + styleCam().pitch, -0.25, 1.35)
    // Enge (Schacht, unter Inseln): statt bis an den Kopf heranzurücken über das Hindernis hinweg nach oben schwenken
    if (!g.over && !cam.snap) {
      let lift = 0
      if (freeDist(cam.yaw, pitch, dist) < dist * 0.55) {
        let best = 0, bestD = 0
        for (let k = 1; k <= 6; k++) { const pk = Math.min(1.45, pitch + k * 0.18), d = freeDist(cam.yaw, pk, dist); if (d > bestD + 0.3) { bestD = d; best = pk - pitch } if (d >= dist * 0.8) break }
        lift = best
      }
      cam.lift = damp(cam.lift, lift, lift > cam.lift ? 5 : 1.5, dt)
    } else cam.lift = 0
    pitch = Math.min(1.45, pitch + cam.lift)
    camDir.set(Math.sin(cam.yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(cam.yaw) * Math.cos(pitch))
    // Kollision: Kugel vom Ziel zur Kamera schieben, vor Wänden/Inseln stoppen
    const want = Math.max(1.2, freeDist(cam.yaw, pitch, dist))
    cam.dist = want < cam.dist || cam.snap ? want : damp(cam.dist, want, 2.5, dt)
    camWant.copy(cam.tgt).addScaledVector(camDir, cam.dist)
    camera.position.copy(camWant)
    const sh = fx.shakeOffset(); if (sh) camera.position.add(new THREE.Vector3((rnd() - 0.5) * sh * 0.5, (rnd() - 0.5) * sh * 0.5, (rnd() - 0.5) * sh * 0.5))
    // Blick ein Stück voraus in Laufrichtung (man sieht mehr von dem, wo man hinläuft)
    const lk = Math.min(1, hs / 8) * 1.1
    cam.lead.x = damp(cam.lead.x, pl.dead || g.over ? 0 : pl.vel.x / Math.max(hs, 1e-3) * lk, 2.5, dt); cam.lead.z = damp(cam.lead.z, pl.dead || g.over ? 0 : pl.vel.z / Math.max(hs, 1e-3) * lk, 2.5, dt)
    if (cam.snap) cam.lead.set(0, 0, 0)
    lookAt.copy(cam.tgt).add(cam.lead); lookAt.y += 0.1
    camera.lookAt(lookAt)
    cam.fov = damp(cam.fov, c.fov + (pl.dashT > 0 ? 8 : 0) + Math.min(6, hs * 0.25), 8, dt)
    const asp = camera.aspect || 1
    camera.fov = asp < 1 ? Math.min(100, 2 * Math.atan(Math.tan(cam.fov * Math.PI / 360) / asp) * 180 / Math.PI) : cam.fov
    camera.updateProjectionMatrix(); camera.updateMatrixWorld(true)
    cam.snap = false
  }
  const cd = new THREE.Vector3()
  function freeDist(yaw, pitch, dist) {
    cd.set(Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch))
    const hit = world.castShape({ x: cam.tgt.x, y: cam.tgt.y, z: cam.tgt.z }, { x: 0, y: 0, z: 0, w: 1 }, { x: cd.x, y: cd.y, z: cd.z }, ball, 0, dist, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    return hit ? (hit.time_of_impact ?? hit.timeOfImpact ?? dist) : dist
  }
  // Sieg-Bild: Richtung mit freier Sicht und ohne Baumkrone zwischen Kamera und Figur, nah an der jetzigen Richtung
  function pickWinYaw(dist) {
    let best = cam.yaw, bestS = -1e9
    const seg = new THREE.Line3(), q = new THREE.Vector3()
    for (let k = 0; k < 24; k++) {
      const yaw = cam.yaw + wrap(k * Math.PI / 12), d = freeDist(yaw, 0.25, dist)
      cd.set(Math.sin(yaw) * Math.cos(0.25), Math.sin(0.25), Math.cos(yaw) * Math.cos(0.25))
      seg.set(cam.tgt, cam.tgt.clone().addScaledVector(cd, dist + 2))
      let s = d / dist - Math.abs(wrap(yaw - cam.yaw)) * 0.08
      for (const tr of level.trees || []) if (seg.closestPointToPoint(tr.p, true, q).distanceTo(tr.p) < tr.r + 0.6) s -= 1
      if (s > bestS) { bestS = s; best = yaw }
    }
    return best
  }
  const heroState = { speed: 0, maxSpeed: 8, grounded: true, vy: 0, flip: -1, dash: 0, wall: false, wallSide: 1, pound: 0, happy: 0, squash: 0 }
  function render(dt) {
    if (!pl) return
    t += dt
    fx.update(dt)
    if (g.paused && locked) document.exitPointerLock?.()
    updateCamera(dt)
    level.render(dt, t, W().hazards !== false)
    // Figur
    hero.position.copy(pl.pos); hero.rotation.y = pl.yaw
    hero.visible = !pl.dead && !(pl.invulT > 0 && Math.floor(pl.invulT * 14) % 2 === 0 && pl.invulT < 0.9)
    const p = P()
    Object.assign(heroState, { speed: Math.hypot(pl.vel.x, pl.vel.z), maxSpeed: p.speed, grounded: pl.grounded, vy: pl.vel.y, flip: pl.flipT, dash: pl.dashT > 0 ? 1 : 0, wall: pl.sliding, pound: pl.pound, happy: pl.happyT > 0 ? Math.min(1, pl.happyT / 1.2) : 0 })
    if (pl.sliding) { const s = Math.sin(pl.yaw), c = Math.cos(pl.yaw); heroState.wallSide = -(pl.wallN.x * c - pl.wallN.z * s) > 0 ? 1 : -1 }
    if (pl.squash) { heroState.squash = pl.squash; pl.squash = 0 }
    heroState.skid = pl.skidding > 0 ? 1 : 0
    animateHero(hero, heroState, dt)
    // Schatten-Fleck unter der Figur (Tiefe lesen beim Springen)
    down.origin = { x: pl.pos.x, y: pl.pos.y + 0.5, z: pl.pos.z }
    const h = world.castRayAndGetNormal(down, 60, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD))
    if (h && !pl.dead) {
      const d = h.timeOfImpact - 0.5, y = pl.pos.y + 0.5 - h.timeOfImpact
      blob.visible = true; blob.position.set(pl.pos.x, y + 0.03, pl.pos.z)
      blob.lookAt(pl.pos.x + h.normal.x, y + 0.03 + h.normal.y, pl.pos.z + h.normal.z)
      const k = clamp(1 - d / 14, 0.25, 1); blob.scale.setScalar(1.05 * k + 0.15); blob.material.opacity = 0.55 * k
      pl.below = d
    } else { blob.visible = false; pl.below = -1 }
    // Geist der Bestzeit
    if (ghostMesh && ghost) {
      const d = ghost.d, n = d.length / 4, f = g.time / ghost.dt, i = Math.min(n - 2, Math.floor(f)), u = clamp(f - i, 0, 1)
      const show = W().ghost !== false && i >= 0 && f < n - 1
      ghostMesh.visible = show
      if (show) {
        const a = i * 4, b = a + 4
        ghostMesh.position.set(lerp(d[a], d[b], u), lerp(d[a + 1], d[b + 1], u), lerp(d[a + 2], d[b + 2], u))
        ghostMesh.rotation.y = d[a + 3] + wrap(d[b + 3] - d[a + 3]) * u
        const sp = Math.hypot(d[b] - d[a], d[b + 2] - d[a + 2]) / ghost.dt, vy = (d[b + 1] - d[a + 1]) / ghost.dt
        animateHero(ghostMesh, { speed: sp, maxSpeed: p.speed, grounded: Math.abs(vy) < 0.6, vy, flip: -1, dash: 0, wall: false, pound: 0, happy: 0, squash: 0 }, dt)
      }
    }
    if (ctx.sun) { ctx.sun.position.set(pl.pos.x + ctx.sunOff.x, pl.pos.y + ctx.sunOff.y, pl.pos.z + ctx.sunOff.z); ctx.sun.target.position.set(pl.pos.x, pl.pos.y, pl.pos.z) }
    // HUD
    const best = peek('zeit')
    let hint = ''
    if (!g.over && g.time < 8 && !g.paused) hint = touch ? 'Links laufen · rechts wischen = Kamera · SPRUNG zweimal = Doppelsprung' : 'Leertaste springen (zweimal = Doppelsprung) · Shift Dash · C Stampfer · R zurück · Maus = Kamera'
    else if (g.paused) hint = 'Pause'
    hh.update({ stars: g.stars, starsTotal: level.stars.length, coins: g.coins, coinsTotal: level.coins.length, cp: Math.max(0, pl.cp + 1), cpTotal: level.checkpoints.length,
      timeText: zeit(winInfo ? winInfo.t : g.time), bestText: winInfo?.neu ? 'Neue Bestzeit!' : best != null ? `Bestzeit ${zeit(best)}` : 'Bestzeit –', hint })
  }

  function applyLook() {
    applyStyle(ctx, style, quality)
    // Abendhimmel im Toon-Stil: Neutral-Tonemapping lässt die Toon-Farben fast gleich, aber das Sonnenleuchten im Himmel
    // brennt nicht mehr weiß aus; Nebel in der Himmelsfarbe (world.fogColor) statt Hellblau → ferne Inseln im Abendlicht
    if (styleBase(style) === 'toon' && ctx.sky) renderer.toneMapping = THREE.NeutralToneMapping
    if (W().fogColor != null && scene.fog && !['noir', 'neon', 'retro', 'regen', 'goldstunde', 'endzeit', 'frost', 'nebel'].includes(style)) scene.fog.color.set(W().fogColor) // Stile mit eigener Stimmung behalten ihre Nebelfarbe
    settleTree(scene)
    level.setStyle(style); restyle(hero, style); if (ghostMesh) restyle(ghostMesh, style)
    const sh = shadowsOn(quality)
    // Schatten nur um die Figur (Sonne läuft mit): engerer Ausschnitt = schärfere Kanten, weiche Kanten statt Treppen
    if (sh && ctx.sun) {
      const e = quality === 'ultra' || quality === 'kino' ? 40 : 30
      Object.assign(ctx.sun.shadow.camera, { left: -e, right: e, top: e, bottom: -e }); ctx.sun.shadow.camera.updateProjectionMatrix()
      renderer.shadowMap.type = THREE.PCFShadowMap
    }
    level.setShadows(sh)
    hero.traverse(o => { if (o.isMesh) o.castShadow = sh })
  }

  return {
    async init(restore) {
      const { makeMaterial } = await import('../styles.js')
      makeMat = o => makeMaterial(style, o.userData.role, o.userData.matOpts)
      const W0 = W()
      const gs = groundSpec(W0.ground)
      if (gs) { try { groundTex = { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } } catch (e) { reportModelError(e, hud, 'Boden fehlt – Standard genommen') } }
      setTopSet(groundTex?.set || null, { styles: gs?.styles, tile: gs?.tile })
      if (W0.sky) { try { ctx.sky = await loadSky(W0.sky, { spec }) } catch (e) { reportModelError(e, hud, 'Himmel fehlt – Standard genommen') } }
      if (restore) { style = restore.style || style; quality = restore.quality || quality; g.score = restore.score || 0 }
      level = createLevel({ R, world, root, spec, style, quality, grp: grp(G_WORLD) })
      world.step()
      hero = buildHero(style); root.add(hero)
      ghost = loadGhost()
      if (ghost) { ghostMesh = buildHero(style, { ghost: true }); ghostMesh.visible = false; root.add(ghostMesh) }
      blob = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ map: blobTex(), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -4, fog: false }))
      blob.renderOrder = 1; root.add(blob); own.push(blob.geometry, blob.material)
      makePlayer(restore?.player)
      if (restore?.player?.taken) for (const i of restore.player.taken) { const s = level.stars[i]; if (s) { s.taken = true; s.t = 9; g.stars++ } }
      if (restore?.player?.cp >= 0) for (const c of level.checkpoints) c.active = c.i <= restore.player.cp
      if (restore?.player?.coinsTaken) for (const i of restore.player.coinsTaken) { const m = level.coins[i]; if (m) { m.taken = true; m.t = 9 } }
      if (restore?.player) { g.coins = restore.player.coins || 0; g.deaths = restore.player.deaths || 0 }
      if (restore?.time) { g.time = restore.time; ghostOk = false }
      cam.yaw = pl.yaw + Math.PI
      world.step()
      applyLook()
      if (quality !== 'low') for (let i = 0; i < 4; i++) fx.flash(new THREE.Vector3(0, -500, 0), 0xffd060, 0, 0.001, 1)
      render(0)
      call('start')
    },
    setInput(i) { inp = i || {} },
    step, render,
    setStyle(s) { style = s; applyLook() },
    setQuality(q) { quality = q; applyLook() },
    setCamera() { },
    get style() { return style }, get quality() { return quality }, get camera() { return 'chase' }, get cameras() { return ['chase'] },
    state() {
      return { style, quality, cam: 'chase', score: g.score, time: g.time, player: { p: [pl.pos.x, pl.pos.y, pl.pos.z], yaw: pl.yaw, v: [pl.vel.x, pl.vel.y, pl.vel.z], grounded: pl.grounded, cp: pl.cp, stars: g.stars, coins: g.coins, deaths: g.deaths, taken: level.stars.filter(s => s.taken).map(s => s.i), coinsTaken: level.coins.filter(m => m.taken).map(m => m.i), dead: pl.dead, over: g.over, airJumps: pl.airJumps, pound: pl.pound, dash: pl.dashT > 0, sliding: pl.sliding, ground: pl.ground?.typ || null } }
    },
    retune() { },
    async setGround(v) {
      const gs = groundSpec(v)
      groundTex = gs ? { set: await loadTextureSet(gs.texture, { spec, gs }), spec: gs } : null
      setTopSet(groundTex?.set || null, { styles: gs?.styles, tile: gs?.tile }); restyle(root, style)
      return true
    },
    async setSky(v) { ctx.sky = v ? await loadSky(v, { spec }) : null; applyLook(); return true },
    world: () => ({ model: null, ground: groundTex?.set.dir || null, sky: !!ctx.sky, size: Math.round(level.bounds.getSize(new THREE.Vector3()).length()), groundY: (x, z) => groundY(x, z) }),
    g, errors: () => fehler.liste, player: () => pl,
    // Für den Startschirm: [{ name, wert }]
    bestzeit: () => peek('zeit'), // Sekunden oder null (Kampagne: src/kit/lauf-kampagne.js)
    bestwerte: () => { const z = peek('zeit'), st = peek('sterne'); return [{ name: 'Bestzeit', wert: z == null ? null : zeit(z) }, { name: 'Meiste Sterne', wert: st == null ? null : level ? `${st} von ${level.stars.length}` : String(st) }] },
    // Helfer für Tests und eigene Spiele
    huepf: { get level() { return level }, teleport: (x, y, z, yaw) => teleport(x, y, z, yaw), cam, freeDist: (yaw, pitch, dist) => freeDist(yaw, pitch, dist), die: w => die(w), win: () => win(), hero: () => hero, ghost: () => ghostMesh },
    dispose() {
      removeEventListener('keydown', kd); removeEventListener('keyup', ku); removeEventListener('blur', blur); document.removeEventListener('mousemove', mm)
      canvas.removeEventListener('mousedown', mdn); removeEventListener('mouseup', mup); canvas.removeEventListener('click', click); document.removeEventListener('pointerlockchange', plc)
      if (locked) document.exitPointerLock?.()
      hh.dispose(); sfx.dispose()
      disposed = true; for (const id of timers) clearTimeout(id); timers.clear()
      level?.dispose()
      hero?.traverse(o => o.geometry?.dispose()); ghostMesh?.traverse(o => o.geometry?.dispose())
      for (const x of own) x.dispose?.()
      fx.clear(); scene.remove(root); loeseLichter(ctx)
      camera.far = oldFar; camera.near = oldNear; camera.updateProjectionMatrix()
      world.free()
    },
  }
}
