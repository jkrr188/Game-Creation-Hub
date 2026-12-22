// Waffen: Schuss, Streuung, Rückstoß-Verlauf, Trefferzonen, Durchschlag, Nachladen, Wechsel, Granaten und Raketen,
// Explosionen, Munitionskisten.
import * as THREE from 'three/webgpu'
import { shadowsOn } from '../prefs.js'
import { styleBase } from '../styles.js'
import { weaponStats, POW } from './data.js'
import { fmesh, boxGeo } from './mats.js'
import { buildProjectile } from './guns.js'
import { G_WORLD, G_ENEMY, G_HEAD, G_PROP, qmask, clamp, lerp, wrap, entsorge } from './kontext.js'

// Nachladen in drei Abschnitten (Anteil der Nachladezeit): Magazin raus, Magazin rein, durchladen.
// Bei jeder Marke spielt ein Klang; die Waffe im Bild bewegt sich nach denselben Marken.
export const LADE_MARKEN = [0.1, 0.55, 0.84]
// Trefferzonen: Faktor auf den Schaden. 'panzer' = Rumpf beim Typ 'schwer' (nur andere Rückmeldung, gleicher Schaden).
export const ZONEN = { kopf: 2, rumpf: 1, panzer: 1, beine: 0.8 }
const RANG = { beine: 0, rumpf: 1, panzer: 1, kopf: 2 }
const DURCH_REST = 0.6   // Restschaden nach einem Durchschlag
const DURCH_DICKE = 0.25 // so dünn darf Deckung höchstens sein (m)
const RK_PAUSE = 0.25    // Feuerpause, nach der der Rückstoß zurückgeholt wird (s)

export function createWaffen(S) {
  const schildP = new THREE.Vector3()
  const { R, world, spec, root, audio, hud, fx, sfx, fhud, g, enemies, surfOf, carOf, byCol, cars, rnd, call } = S
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const ray2 = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const fireDir = new THREE.Vector3(), eyeTmp = new THREE.Vector3(), schussAuge = new THREE.Vector3(), muendung = new THREE.Vector3(), wurfV = new THREE.Vector3(), vorn = new THREE.Vector3()
  const segO = new THREE.Vector3(), segTo = new THREE.Vector3()
  const KUGEL = qmask(G_WORLD | G_ENEMY | G_HEAD | G_PROP)
  const durchCols = new Set(), nichtDurch = c => !durchCols.has(c.handle)
  const curId = () => S.pl.weapons[S.pl.cur]
  const stats = () => weaponStats(spec, curId())
  function give(what, n) {
    const pl = S.pl
    if (what === 'health') pl.hp = Math.min(pl.maxHp, pl.hp + (n ?? 50))
    else for (const id of pl.weapons) { const w = weaponStats(spec, id); pl.ammo[id].reserve = Math.min(w.reserve * 3, pl.ammo[id].reserve + (n ?? w.mag)) }
  }
  const crates = []
  function dropCrate(p) {
    const m = new THREE.Group()
    const box = fmesh(boxGeo(0.42, 0.24, 0.3), 'pickup', S.style()); box.position.y = 0.12; m.add(box)
    const lid = fmesh(boxGeo(0.44, 0.04, 0.32), 'gunblack', S.style()); lid.position.y = 0.25; m.add(lid)
    // Boden knapp über dem Gefallenen suchen (im Haus sonst das Dach), Versatz nur, wenn dort derselbe Boden ist
    let x = p.x + (rnd() - 0.5) * 0.8, z = p.z + (rnd() - 0.5) * 0.8, y = S.welt.groundY(x, z, p.y + 1.2)
    if (Math.abs(y - p.y) > 0.4) { x = p.x; z = p.z; y = S.welt.groundY(x, z, p.y + 1.2) }
    m.position.set(x, y + 0.02, z); m.rotation.y = rnd() * 6
    m.traverse(o => { o.castShadow = shadowsOn(S.quality()) }); root.add(m); crates.push({ m, t: 0 })
  }
  // Munitionskisten: einsammeln im Vorbeilaufen, nach 40 s verschwinden sie
  function stepKisten(dt) {
    for (let i = crates.length - 1; i >= 0; i--) { const c = crates[i]; c.t += dt; if (c.m.position.distanceTo(S.pl.pos) < 1.3) { give('ammo'); sfx.swap(); audio.play?.('pickup'); hud.toast?.('+ Munition', 700); root.remove(c.m); c.m.traverse(o => o.geometry?.dispose()); crates.splice(i, 1); call('pickup', 'ammo') } else if (c.t > 40) { root.remove(c.m); c.m.traverse(o => o.geometry?.dispose()); crates.splice(i, 1) } }
  }
  function kistenBild(dt) { for (const c of crates) c.m.rotation.y += dt * 1.2 }
  function waffenDispose() { for (const c of crates) entsorge(c.m); for (const r of projs) root.remove(r.mesh) }
  // Niederhalten: Kugeln, die knapp an einem Soldaten vorbeigehen, lassen ihn in Deckung gehen und schlechter zielen
  function suppress(from, dir, range, hits) {
    for (const e of enemies) {
      if (!e.alive || hits.has(e)) continue
      const rx = e.pos.x - from.x, ry = e.pos.y + 1.2 - from.y, rz = e.pos.z - from.z, t = rx * dir.x + ry * dir.y + rz * dir.z
      if (t < 2 || t > range) continue
      const off = Math.hypot(rx - dir.x * t, ry - dir.y * t, rz - dir.z * t)
      if (off > 2.2) continue
      e.supp = Math.max(e.supp || 0, 1.6); S.ki.alertEnemy(e, S.pl.pos, 0.25)
      if (e.state === 'combat' && !e.cover && !e.art.zaeh) e.decideT = Math.min(e.decideT, 0.25 + rnd() * 0.3)
    }
  }
  function spreadNow(w = S.curW) {
    const pl = S.pl
    const hs = Math.hypot(pl.vel.x, pl.vel.z)
    let s = lerp(w.spread, w.ads, pl.ads) + pl.bloom + (pl.grounded ? 0 : 0.05) + Math.min(1, hs / 5) * lerp(w.spread * 1.2, w.ads * 2, pl.ads)
    if (pl.crouched) s *= 0.75
    if (w.laser && pl.ads < 0.5) s *= 0.75
    return s
  }
  function fire(w) {
    const pl = S.pl, vm = S.viewmodel.vm
    const ammo = pl.ammo[w.id]
    if (w.type === 'grenade') return throwNade(w)
    ammo.mag--
    pl.fireCd = w.interval; pl.shots++; S.stats.schuesse++
    const eye = S.bewegung.shotEye(schussAuge), muzzle = S.viewmodel.ankerWelt('muzzle', eye, muendung)
    if (w.type === 'rocket') fireRocket(w, eye)
    else {
      const sp = spreadNow(w), hits = new Map(), schilde = new Map(), gross = w.dmg >= 40
      for (let k = 0; k < (w.pellets || 1); k++) {
        const a = rnd() * Math.PI * 2, r = Math.sqrt(rnd()) * sp
        S.bewegung.aimDir(fireDir, Math.cos(a) * r, Math.sin(a) * r)
        ray.dir = { x: fireDir.x, y: fireDir.y, z: fireDir.z }
        // Der Strahl läuft bis zum ersten Hindernis. Mit Durchschlag (w.pierce) geht er durch einen Gegner oder durch
        // dünne Deckung weiter und trifft dahinter mit 60 % Schaden.
        let rest = w.range, weg = 0, mult = 1, durch = Math.max(0, w.pierce | 0)
        segO.copy(eye); durchCols.clear()
        while (rest > 0.01) {
          ray.origin = { x: segO.x, y: segO.y, z: segO.z }
          const h = world.castRayAndGetNormal(ray, rest, true, undefined, KUGEL, undefined, pl.body, durchCols.size ? nichtDurch : undefined)
          const t = h ? h.timeOfImpact : rest
          segTo.copy(segO).addScaledVector(fireDir, t); weg += t
          if (!h) break
          const hit = byCol.get(h.collider.handle)
          if (hit?.e?.alive) {
            const e = hit.e
            const vorSchild = S.ki.schildFaengt(e, segO, fireDir, schildP)
            const f = w.falloff ? lerp(1, w.falloff[2], clamp((weg - w.falloff[0]) / (w.falloff[1] - w.falloff[0]), 0, 1)) : 1
            if (vorSchild) { // Schild: Funken statt Treffer; nur Durchschlag kommt mit 60 % durch
              const t2 = segO.distanceTo(schildP)
              schilde.set(e, (schilde.get(e) || 0) + w.dmg * f * mult)
              if (k < 4) fx.spawn(schildP, { n: k ? 2 : 6, color: 0xffd9a0, hell: 2, speed: 3.2, size: 0.05, life: 0.22, up: 0.6 }); segTo.copy(schildP)
              if (durch <= 0) break
              durch--; mult *= DURCH_REST; segO.copy(schildP).addScaledVector(fireDir, 0.05); rest -= t2 + 0.05; weg -= t - t2
              continue
            }
            const zone = zoneVon(e, hit.head, segTo.y)
            const cur = hits.get(e) || { dmg: 0, zone, dist: weg }
            cur.dmg += w.dmg * f * mult * ZONEN[zone]; if (RANG[zone] > RANG[cur.zone]) cur.zone = zone
            hits.set(e, cur)
            S.effekte.impact(segTo, h.normal, 'koerper', k === 0, weg, zone === 'kopf')
            if (durch <= 0) break
            durch--; mult *= DURCH_REST; durchCols.add(e.col.handle); durchCols.add(e.head.handle)
            segO.copy(segTo); rest -= t
            continue
          }
          const car = carOf.get(h.collider.handle), surf = surfOf.get(h.collider.handle) || 'stein'
          S.autos.damageCar(car, w.dmg * mult * (w.car || 1)); S.effekte.impact(segTo, h.normal, surf, true, weg, gross)
          if (durch <= 0 || car || !duenn(h.collider, segTo, fireDir)) break
          // dünne Deckung: Splitter auf der Rückseite, dahinter geht es weiter
          durch--; mult *= DURCH_REST; durchCols.add(h.collider.handle)
          segO.copy(segTo).addScaledVector(fireDir, DURCH_DICKE); rest -= t + DURCH_DICKE; weg += DURCH_DICKE
          S.effekte.austritt(segO, fireDir, surf)
        }
        if (k === 0 || k % 3 === 0) S.effekte.tracer(muzzle, segTo)
      }
      suppress(eye, fireDir, w.range, hits)
      for (const [e, n] of schilde) {
        S.ki.schildTreffer(e, n)
        if (!hits.has(e)) { S.stats.treffer++; fhud.hitmarker(false, false, { zone: 'panzer' }); sfx.schild?.(false) }
      }
      for (const [e, r] of hits) {
        const kopf = r.zone === 'kopf'
        const kill = !!S.ki.damageEnemy(e, r.dmg, { head: kopf, dir: fireDir.clone(), src: pl, weapon: w.id, zone: r.zone })
        if (kill) { if (kopf) fx.hitstop(0.03) } else {
          // Taumeln in Schussrichtung: Winkel der Kugel gegen die Blickrichtung des Getroffenen (0 = von hinten)
          const rel = wrap(Math.atan2(fireDir.x, fireDir.z) - e.yaw)
          e.anim.hitDir = rel; if (Math.abs(Math.sin(rel)) > 0.3) e.anim.hitSide = Math.sin(rel) > 0 ? 1 : -1
          fhud.hitmarker(false, kopf, r); sfx.hit(kopf, r.zone); e.flashT = 0.08
        }
        call('hit', { e, zone: r.zone, dmg: r.dmg, kill, kopf, dist: r.dist })
      }
    }
    rueckstoss(w)
    pl.bloom = Math.min(w.spread * 2, pl.bloom + w.spread * 0.22 * (w.pellets > 1 ? 0 : 1))
    vm.kick += w.type === 'rocket' ? 1.4 : w.pellets > 1 ? 1.2 : w.id === 'scharfschuetze' ? 1.4 : w.push ?? 0.55
    vm.flashT = w.flash > 0.5 ? 0.044 : 0.02; vm.flashScale = w.flash // zwei Bilder: volles Feuer, dann Nachbrand – verdeckt das Ziel bei Dauerfeuer nicht
    if (w.flash > 0.5 && S.quality() !== 'low') fx.flash(muzzle, 0xffb060, (w.pellets > 1 || w.type === 'rocket' || w.dmg >= 50 ? 46 : 26) * (styleBase(S.style()) === 'toon' ? 0.16 : 1), 0.075, 13) // beleuchtet Waffe, Arme und Wände
    fx.shake(w.type === 'rocket' ? 0.12 : w.pellets > 1 ? 0.08 : 0.02)
    if (S.quality() !== 'low') S.effekte.muendung(muzzle, S.bewegung.aimDir(fireDir), w) // Rauch am Lauf
    if (w.id !== 'raketenwerfer' && w.id !== 'schrotflinte' && w.id !== 'scharfschuetze') huelse()
    if (w.modes[0] === 'pump' || w.modes[0] === 'bolt') { pl.pumpT = w.interval * 0.9; S.after(0.22, () => { sfx.pump(w.id); if (w.id !== 'raketenwerfer') huelse() }) }
    sfx.shot(w.sound, { loud: w.loud })
    // Lärm weckt Gegner
    const loudR = 40 * w.loud
    for (const e of enemies) if (e.alive && e.pos.distanceTo(pl.pos) < loudR) S.ki.alertEnemy(e, pl.pos)
    if (ammo.mag <= 0 && ammo.reserve > 0) pl.autoReload = 0.25
    call('fire', w.id)
  }
  // Trefferzone aus der Trefferhöhe am Gegner: Kopf (eigene Kugel am Körper), Beine unter der Hüfte, sonst Rumpf
  function zoneVon(e, head, y) {
    if (head) return 'kopf'
    if (y - e.pos.y < 0.72 - 0.25 * (e.anim?.crouch || 0)) return 'beine'
    return e.typ === 'schwer' ? 'panzer' : 'rumpf'
  }
  // Dünne Deckung? Nur Quader (Türen, Bretter, Bleche): 25 cm hinter dem Einschlag muss wieder Luft sein.
  function duenn(col, p, d) {
    if (col.shapeType() !== R.ShapeType.Cuboid) return false
    ray2.origin = { x: p.x + d.x * DURCH_DICKE, y: p.y + d.y * DURCH_DICKE, z: p.z + d.z * DURCH_DICKE }; ray2.dir = { x: -d.x, y: -d.y, z: -d.z }
    const h = world.castRay(ray2, DURCH_DICKE, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP))
    return !h || h.timeOfImpact > 1e-3
  }
  // Rückstoß als Verlauf: die ersten 3 Schuss einer Salve gehen steil hoch, danach wandert die Waffe seitlich (einige Schuss
  // in eine Richtung, dann zurück). Die Summe je Schuss ist kick[0] + kick[1]; Aufsätze wirken darüber wie bisher.
  // 35 % bleiben im Blick, 65 % federn sofort zurück. Was im Blick blieb, holt rueckhol() nach einer Feuerpause zurück.
  function rueckstoss(w) {
    const pl = S.pl
    const ads = lerp(1, 0.75, pl.ads) * (pl.crouched ? 0.85 : 1), sum = (w.kick[0] + w.kick[1]) * ads
    let side
    if (pl.rkN < 3) side = (rnd() - 0.5) * 0.16 * sum
    else {
      if (--pl.rkLauf <= 0) { pl.rkSeite = pl.rkSeite ? -pl.rkSeite : rnd() < 0.5 ? -1 : 1; pl.rkLauf = 3 + Math.floor(rnd() * 4) }
      side = pl.rkSeite * Math.min(sum * 0.45, w.kick[1] * ads * (0.7 + rnd() * 0.6))
    }
    const up = sum - Math.abs(side), p0 = pl.pitch
    pl.pitch = clamp(pl.pitch + up * 0.35, -1.5, 1.5); pl.punch.y += up * 0.65
    pl.yaw += side * 0.4; pl.punch.x += side * 0.6
    pl.rkP += pl.pitch - p0; pl.rkY += side * 0.4; pl.rkAltP = pl.pitch; pl.rkAltY = pl.yaw
    pl.rkN++; pl.rkT = 0
  }
  // Rückholung: nach 0,25 s Feuerpause kehrt der Blick dorthin zurück, wo die Salve begann. Zieht der Spieler selbst
  // gegen den Rückstoß, zählt das mit – sonst würde der Blick danach unter das Ziel rutschen.
  function rueckhol(dt) {
    const pl = S.pl
    if (pl.rkT == null) { pl.rkT = 9; pl.rkN = 0; pl.rkP = 0; pl.rkY = 0; pl.rkSeite = 0; pl.rkLauf = 0; pl.rkAltP = pl.pitch; pl.rkAltY = pl.yaw }
    const dP = pl.pitch - pl.rkAltP, dY = wrap(pl.yaw - pl.rkAltY)
    if (pl.rkP > 0 && dP < 0) pl.rkP = Math.max(0, pl.rkP + dP)
    if (pl.rkY * dY < 0) pl.rkY = Math.abs(dY) >= Math.abs(pl.rkY) ? 0 : pl.rkY + dY
    pl.rkT += dt
    if (pl.rkT > RK_PAUSE) {
      pl.rkN = 0; pl.rkSeite = 0; pl.rkLauf = 0
      const k = 1 - Math.exp(-dt * 9), p = pl.rkP * k, y = pl.rkY * k
      pl.pitch -= p; pl.rkP -= p; pl.yaw -= y; pl.rkY -= y
      if (Math.abs(pl.rkP) < 1e-5) pl.rkP = 0
      if (Math.abs(pl.rkY) < 1e-5) pl.rkY = 0
    }
    pl.rkAltP = pl.pitch; pl.rkAltY = pl.yaw
  }
  // Hülse aus dem Auswurf der Waffe im Bild
  function huelse() { S.effekte.shell(S.viewmodel.ankerWelt('eject', S.bewegung.eyePos(eyeTmp), eyeTmp), vorn.set(-Math.sin(S.pl.yaw), 0, -Math.cos(S.pl.yaw)), S.curW.sound) }
  // Granaten + Raketen
  const projs = []
  function throwNade(w) {
    const pl = S.pl
    const ammo = pl.ammo[w.id]; if (ammo.mag <= 0) return
    ammo.mag--; S.stats.schuesse++
    const eye = S.bewegung.eyePos(eyeTmp); S.bewegung.aimDir(fireDir, 0, 0.12)
    wurfV.copy(fireDir).multiplyScalar(w.throw); wurfV.x += pl.vel.x * 0.5; wurfV.z += pl.vel.z * 0.5
    wirf(eye.addScaledVector(fireDir, 0.5), wurfV, { w })
    pl.fireCd = w.interval; S.viewmodel.vm.kick += 0.8; sfx.swap()
    pl.reloadT = pl.reloadTotal = ammo.reserve > 0 ? w.reload : 0
    call('fire', w.id)
  }
  // Granate in die Welt setzen: pos = Start, vel = Tempo, src = Werfer (Standard: Spieler), w = Werte der Granate
  function wirf(pos, vel, { src = S.pl, w = weaponStats(spec, 'granate') } = {}) {
    const m = buildProjectile('granate', S.style()); m.position.copy(pos); root.add(m)
    projs.push({ kind: 'nade', w, src, p: pos.clone(), v: vel.clone(), t: 0, mesh: m, spin: new THREE.Vector3(rnd() * 9, rnd() * 9, 0) })
  }
  function fireRocket(w, eye) {
    S.bewegung.aimDir(fireDir)
    const m = buildProjectile('rakete', S.style()); root.add(m)
    const from = S.viewmodel.ankerWelt('muzzle', eye, muendung)
    projs.push({ kind: 'rocket', w, p: from.clone(), v: fireDir.clone().multiplyScalar(w.speed), t: 0, mesh: m })
  }
  function stepProjs(dt) {
    const pl = S.pl
    for (let i = projs.length - 1; i >= 0; i--) {
      const r = projs[i]; r.t += dt
      if (r.kind === 'nade') r.v.y -= 9.81 * dt
      const len = r.v.length() * dt
      if (len > 1e-5) {
        ray.origin = { x: r.p.x, y: r.p.y, z: r.p.z }; ray.dir = { x: r.v.x / r.v.length(), y: r.v.y / r.v.length(), z: r.v.z / r.v.length() }
        const h = world.castRayAndGetNormal(ray, len, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_PROP), undefined, pl.body)
        if (h) {
          if (r.kind === 'rocket') { r.p.addScaledVector(r.v, h.timeOfImpact / r.v.length()); explode(r.p, r.w, null, r.src); root.remove(r.mesh); projs.splice(i, 1); continue }
          // abprallen
          const n = new THREE.Vector3(h.normal.x, h.normal.y, h.normal.z)
          r.p.addScaledVector(ray.dir, Math.max(0, h.timeOfImpact - 0.03)).addScaledVector(n, 0.03)
          r.v.reflect(n).multiplyScalar(0.38); if (n.y > 0.6 && Math.abs(r.v.y) < 1.2) { r.v.y = 0; r.v.multiplyScalar(0.6) }
          if (r.v.length() > 2) sfx.impact('metall', r.p.distanceTo(pl.pos))
        } else r.p.addScaledVector(r.v, dt)
      }
      if (r.kind === 'rocket' && (r.t * 60 | 0) % 2 === 0) fx.spawn(r.p, { n: 1, color: 0xb0b0b0, speed: 0.4, size: 0.35, life: 0.7, up: 0.4, glow: false, gravity: -0.6 })
      r.mesh.position.copy(r.p)
      if (r.kind === 'rocket') r.mesh.lookAt(r.p.clone().add(r.v))
      else if (r.spin) { r.mesh.rotation.x += r.spin.x * dt * Math.min(1, r.v.length() / 4); r.mesh.rotation.y += r.spin.y * dt * Math.min(1, r.v.length() / 4) }
      if ((r.kind === 'nade' && r.t >= r.w.fuse) || r.t > 6) { explode(r.p, r.w, null, r.src); root.remove(r.mesh); projs.splice(i, 1) }
    }
  }
  function explode(p, w, car = null, wer = S.pl) { // car = dieses Auto explodiert selbst (verdeckt seine eigene Druckwelle nicht) · wer = Verursacher
    const pl = S.pl
    const skip = car?.skip
    S.effekte.explosion(p, w.splash); audio.play?.('boom')
    S.effekte.pow(p.x, p.y + 1.5, p.z, S.pick(POW.boom))
    if (!car) S.effekte.impact(p.clone().add(new THREE.Vector3(0, 0.02, 0)), { x: 0, y: 1, z: 0 }, 'stein', false, 10, true)
    for (const a of cars) if (a !== car) { const d = Math.max(0, Math.hypot(a.x - p.x, a.z - p.z) - 1.2); if (d < w.splash && p.y < 4) S.autos.damageCar(a, w.dmg * 2.6 * (1 - d / w.splash), true) }
    for (const e of [...enemies]) {
      if (!e.alive || (e.begleiter && wer !== pl)) continue // Begleiter (Geisel) trifft nur die eigene Sprengung des Spielers
      const c = new THREE.Vector3(e.pos.x, e.pos.y + 1, e.pos.z), d = c.distanceTo(p)
      if (d > w.splash || !S.welt.losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), c, skip)) continue
      const r0 = c.clone().sub(p).normalize()
      const vorn = S.ki.schildFaengt(e, p, r0, schildP), kraft = w.dmg * (1 - d / w.splash) ** 0.7
      if (vorn) S.ki.schildTreffer(e, kraft * 1.6) // von vorn fängt der Schild die Hälfte ab
      S.ki.damageEnemy(e, kraft * (vorn ? 0.5 : 1), { dir: c.clone().sub(p).normalize(), src: wer, weapon: w.id })
    }
    const pc = new THREE.Vector3(pl.pos.x, pl.pos.y + 1, pl.pos.z), dp = pc.distanceTo(p)
    if (dp < w.splash && S.welt.losTo(p.clone().add(new THREE.Vector3(0, 0.2, 0)), pc, skip)) S.bewegung.hurtPlayer(w.dmg * 0.5 * (1 - dp / w.splash), { pos: p })
    fx.shake(clamp(1 - dp / (w.splash * 4), 0, 0.9))
    for (const e of enemies) if (e.alive && e.pos.distanceTo(p) < 30) S.ki.alertEnemy(e, pl.pos)
  }
  function startReload(w) {
    const pl = S.pl
    const a = pl.ammo[w.id]
    if (pl.reloadT > 0 || a.mag >= w.mag || a.reserve <= 0 || w.type === 'grenade') return
    pl.reloadTotal = pl.reloadT = w.reload; pl.burst = 0
    // Schrot lädt Patrone für Patrone (ein Klang je Patrone); alle anderen bekommen ihre Klänge an den drei Marken
    if (w.perShell) sfx.reload(); else sfx.lade(-1, w.id)
    call('reload', w.id)
  }
  function finishReload(w) {
    const pl = S.pl
    const a = pl.ammo[w.id]
    if (w.type === 'grenade') { if (a.reserve > 0 && a.mag <= 0) { a.mag = 1; a.reserve-- } return }
    if (w.perShell) { if (a.reserve > 0 && a.mag < w.mag) { a.mag++; a.reserve--; sfx.reload() } if (a.mag < w.mag && a.reserve > 0) pl.reloadT = pl.reloadTotal = w.reload; return }
    const n = Math.min(w.mag - a.mag, a.reserve); a.mag += n; a.reserve -= n
  }
  function selectWeapon(i) {
    const pl = S.pl
    i = ((i % pl.weapons.length) + pl.weapons.length) % pl.weapons.length
    if (i === pl.cur || !pl.alive) return
    pl.cur = i; pl.swapT = 0.42; pl.reloadT = 0; pl.burst = 0; pl.nadeHeld = false; pl.wantT = 0; sfx.swap()
    const w = stats(), a = pl.ammo[w.id]
    pl.autoReload = w.type !== 'grenade' && a.mag <= 0 && a.reserve > 0 ? 0.25 : null // das Nachladen der alten Waffe gilt nicht für die neue
    if (w.type === 'grenade' && pl.ammo[w.id].mag <= 0 && pl.ammo[w.id].reserve > 0) { pl.ammo[w.id].mag = 1; pl.ammo[w.id].reserve-- }
  }
  // Magazin kleiner geworden (Aufsatz raus, Regler): überzählige Schuss zurück in den Vorrat
  function magKappen() { for (const id of Object.keys(S.pl.ammo)) { const w = weaponStats(spec, id), a = S.pl.ammo[id]; if (a.mag > w.mag) { a.reserve += a.mag - w.mag; a.mag = w.mag } } }
  function weaponStep(dt, I) {
    const pl = S.pl
    const w = S.curW, a = pl.ammo[w.id], mag0 = a.mag
    pl.fireCd -= dt; pl.pumpT -= dt
    rueckhol(dt)
    // Klick kurz merken: ein Druck knapp vor dem Ende der Schusspause geht nicht verloren (Einzelfeuer, Pumpe, Repetierer)
    // (während des Waffenwechsels läuft die Frist nicht ab – der Schuss fällt gleich danach)
    pl.wantT = I.fire && !pl.trig ? 0.14 : pl.swapT > 0 ? pl.wantT : pl.wantT - dt
    pl.bloom = Math.max(0, pl.bloom - dt * w.spread * 3)
    pl.punch.multiplyScalar(Math.exp(-dt * 9))
    if (pl.swapT > 0) { pl.swapT -= dt; pl.trig = !!I.fire; return }
    if (pl.reloadT > 0) {
      const vor = 1 - pl.reloadT / pl.reloadTotal
      pl.reloadT -= dt
      if (!w.perShell && w.type !== 'grenade') { const nach = 1 - Math.max(0, pl.reloadT) / pl.reloadTotal; for (let i = 0; i < 3; i++) if (vor < LADE_MARKEN[i] && nach >= LADE_MARKEN[i]) sfx.lade(i, w.id) }
      if (w.perShell && I.fire && !pl.trig && a.mag > 0) { pl.reloadT = 0 } // Schrot: Nachladen mit Schuss abbrechen
      else if (pl.reloadT <= 0) finishReload(w)
    }
    if (pl.autoReload != null) { pl.autoReload -= dt; if (pl.autoReload <= 0) { pl.autoReload = null; startReload(w) } }
    if (I.reload) startReload(w)
    const mode = w.modes[(pl.modes[w.id] || 0) % w.modes.length]
    const ready = pl.fireCd <= 0 && pl.reloadT <= 0 && pl.pumpT <= 0 && pl.alive && !g.over
    if (pl.sprint && I.fire) pl.sprint = false
    if (w.type === 'grenade') {
      if (I.fire && ready && a.mag > 0) pl.nadeHeld = true
      if (!I.fire && pl.nadeHeld) { pl.nadeHeld = false; fire(w) }
    } else if (mode === 'auto') { if (I.fire && ready && a.mag > 0) fire(w) }
    else if (mode === 'burst') {
      if (pl.wantT > 0 && pl.burst <= 0 && ready && a.mag > 0) { pl.wantT = 0; pl.burst = 3 }
      if (pl.burst > 0 && pl.fireCd <= 0 && a.mag > 0 && pl.reloadT <= 0) { pl.burst--; fire(w); if (pl.burst === 0) pl.fireCd = w.interval * 2.5 }
    } else if (pl.wantT > 0 && ready && a.mag > 0) { pl.wantT = 0; fire(w) }
    if (I.fire && !pl.trig && mag0 <= 0 && a.mag <= 0 && pl.reloadT <= 0 && w.type !== 'grenade') { sfx.empty(); if (a.reserve > 0) startReload(w); else hud.toast?.('Keine Munition', 700) }
    pl.trig = !!I.fire
    // Granate per G: kurz wechseln, werfen, zurück
    if (I.nade && pl.weapons.includes('granate')) {
      const gw = weaponStats(spec, 'granate'), ga = pl.ammo.granate
      if (ga.mag <= 0 && ga.reserve > 0) { ga.mag = 1; ga.reserve-- }
      if (ga.mag > 0 && pl.fireCd <= 0) {
        const rT = pl.reloadT, rG = pl.reloadTotal // ein laufendes Nachladen geht nach dem Wurf weiter
        throwNade(gw); if (S.curW.type !== 'grenade') { S.viewmodel.vm.kick = 0; S.viewmodel.wirfLinks() } pl.reloadT = rT; pl.reloadTotal = rG
        if (ga.reserve > 0 && ga.mag <= 0) { ga.mag = 1; ga.reserve-- }
      }
    }
  }
  return { stats, curId, weaponStep, fire: () => fire(S.curW), reload: () => startReload(S.curW), selectWeapon, spreadNow, stepProjs, explode, suppress, give, magKappen, wirf, kiste: dropCrate, stepKisten, kistenBild, dispose: waffenDispose }
}
