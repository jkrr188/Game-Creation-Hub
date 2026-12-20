// Ego-Ansicht: Waffe vor der Kamera (Zielen, Schwanken, Rückstoß, Nachladen), Laser, Wurfbahn der Granate.
import * as THREE from 'three/webgpu'
import { fmat, fmesh, restyle } from './mats.js'
import { buildGun } from './guns.js'
import { G_WORLD, G_ENEMY, G_HEAD, G_PROP, qmask, clamp, lerp, wrap, entsorge } from './kontext.js'

export function createViewmodel(S) {
  const { R, world, root, camera, rndBild, stage } = S
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const fireDir = new THREE.Vector3(), vmAuge = new THREE.Vector3(), vmVon = new THREE.Vector3()
  const vm = { root: new THREE.Group(), gun: null, key: '', guns: new Map(), kick: 0, flashT: 0, flashScale: 1, sway: new THREE.Vector2(), lastYaw: 0, lastPitch: 0, ads: 0, retract: 0, t: 0, laser: null, dot: null, arc: null }
  camera.add(vm.root)
  // Fotomodus (Hub setzt .photo an die Bühne und ruft S.bild.render() nicht): Waffe, Laser und Wurfbahn ausblenden
  // Prüfung beim Malen (Renderer ruft updateMatrixWorld vor dem Sichtbarkeits-Test), also auch im allerersten Fotomodus-Bild
  const vmUpdate = vm.root.updateMatrixWorld.bind(vm.root)
  vm.root.updateMatrixWorld = force => { const ph = stage.classList.contains('photo'); vm.root.visible = !ph; if (ph) { vm.laser.visible = vm.dot.visible = false; vm.arc.count = 0 } vmUpdate(force) }
  {
    const lm = fmesh(new THREE.BoxGeometry(0.004, 0.004, 1).translate(0, 0, -0.5), 'laser', S.style()); lm.visible = false; lm.frustumCulled = false; root.add(lm); vm.laser = lm
    const dot = fmesh(new THREE.SphereGeometry(0.02, 8, 6), 'laser', S.style()); dot.visible = false; root.add(dot); vm.dot = dot
    const arc = new THREE.InstancedMesh(new THREE.SphereGeometry(0.035, 6, 4), fmat('flash', S.style()), 40); arc.userData.footMat = 'flash'; arc.count = 0; arc.frustumCulled = false; root.add(arc); vm.arc = arc
  }
  function ensureGun() {
    const w = S.curW, key = w.id + ':' + w.attach.join(',')
    if (vm.key === key) return vm.gun
    if (vm.gun) vm.root.remove(vm.gun)
    let gun = vm.guns.get(key)
    if (!gun) { gun = buildGun(w.id, w.attach, S.style()); vm.guns.set(key, gun) }
    vm.root.add(gun); vm.gun = gun; vm.key = key
    return gun
  }
  // Weltposition eines Ankers der Waffe im Bild ('muzzle', 'eject', 'laser'); ohne Anker: ersatz
  function vmWorld(anchor, ersatz, out) {
    const gun = vm.gun, info = gun?.userData.info
    if (!info?.[anchor]) return out.copy(ersatz)
    gun.updateWorldMatrix(true, false)
    return out.copy(info[anchor]).applyMatrix4(gun.matrixWorld)
  }
  const muzzleWorld = (out, ersatz) => vmWorld('muzzle', ersatz, out)
  function updateViewModel(dt) {
    const pl = S.pl
    const w = S.curW, gun = ensureGun(), info = gun.userData.info, gr = gun.userData.groups
    vm.t += dt
    // Zielen: Visierlinie auf die Bildmitte
    const hip = info.hip, ads = [-(info.sightX || 0), -info.sightY, info.adsZ]
    const aR = lerp(pl.prevAds, pl.ads, S.alpha), e = aR * aR * (3 - 2 * aR)
    const pos = new THREE.Vector3(lerp(hip[0], ads[0], e), lerp(hip[1], ads[1], e), lerp(hip[2], ads[2], e))
    const rot = new THREE.Euler(0, 0, 0)
    // Schwanken nach Blickbewegung (träge)
    const dyaw = wrap(pl.yaw - vm.lastYaw), dpit = pl.pitch - vm.lastPitch; vm.lastYaw = pl.yaw; vm.lastPitch = pl.pitch
    vm.sway.x = lerp(vm.sway.x, clamp(dyaw / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    vm.sway.y = lerp(vm.sway.y, clamp(dpit / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    const sw = 1 - e // voll im Visier: kein Schwanken, Pendeln oder Kippen → Kimme und Korn bleiben genau auf der Bildmitte
    pos.x -= vm.sway.x * 0.25 * sw; pos.y -= vm.sway.y * 0.25 * sw; rot.y += vm.sway.x * 0.6 * sw; rot.x += vm.sway.y * 0.6 * sw
    // Gehen: Waffe pendelt
    const b = lerp(pl.prevBob, pl.bob, S.alpha), k = pl.bobAmt * sw * (pl.sprint ? 1.6 : 1)
    pos.x += Math.sin(b) * 0.011 * k; pos.y += -Math.abs(Math.cos(b)) * 0.012 * k + Math.sin(vm.t * 1.6) * 0.0018 * (1 - e)
    rot.z += Math.sin(b) * 0.02 * k
    // Sprint-Haltung
    vm.sprint = lerp(vm.sprint || 0, pl.sprint ? 1 : 0, 1 - Math.exp(-dt * 9))
    const sp = vm.sprint * sw
    pos.x -= sp * 0.04; pos.y -= sp * 0.05; rot.y += sp * 0.75; rot.x -= sp * 0.25; rot.z += sp * 0.2
    // Rückstoß
    vm.kick *= Math.exp(-dt * 14)
    pos.z += vm.kick * 0.045 * lerp(1, 0.6, e); rot.x += vm.kick * 0.07 * sw; pos.y += vm.kick * 0.006 * sw // im Visier nur gerade nach hinten
    // Nachladen
    const rl = pl.reloadT > 0 && pl.reloadTotal > 0 ? 1 - pl.reloadT / pl.reloadTotal : 0
    const rs = Math.sin(Math.min(1, rl) * Math.PI)
    if (w.perShell) { rot.z += ((pl.reloadT > 0 ? 0.35 : 0) + rs * 0.08) * sw; pos.y -= pl.reloadT > 0 ? 0.03 * sw : 0 }
    else if (w.type !== 'grenade') { rot.z += rs * 0.55 * sw; rot.x += rs * 0.25 * sw; pos.y -= rs * 0.05 * sw; pos.x -= rs * 0.03 * sw }
    if (gr.mag) { const out = rl > 0.12 && rl < 0.62 ? Math.min(1, (rl - 0.12) / 0.12) * (rl < 0.5 ? 1 : 1 - (rl - 0.5) / 0.12) : 0; gr.mag.position.y = -out * 0.22; gr.mag.visible = out < 0.95 }
    if (gr.pump) gr.pump.position.z = pl.pumpT > 0 ? Math.sin(clamp(1 - pl.pumpT / (w.interval * 0.9), 0, 1) * Math.PI) * 0.09 : 0
    if (gr.bolt) { const bt = pl.pumpT > 0 ? Math.sin(clamp(1 - pl.pumpT / (w.interval * 0.9), 0, 1) * Math.PI) : 0; gr.bolt.position.z = bt * 0.07; gr.bolt.rotation.z = bt * 0.9 }
    if (gr.slide) gr.slide.position.z = vm.flashT > 0 ? 0.025 : lerp(gr.slide.position.z, pl.ammo[w.id].mag > 0 ? 0 : 0.025, 1 - Math.exp(-dt * 30))
    if (gr.rocket) gr.rocket.visible = pl.ammo[w.id].mag > 0
    if (gr.nade) gr.nade.visible = pl.ammo[w.id].mag > 0 && pl.reloadT <= 0
    if (w.type === 'grenade' && pl.nadeHeld) { pos.z += 0.1; pos.y += 0.04; rot.x -= 0.5 }
    // Wechseln: runter und wieder hoch
    if (pl.swapT > 0) { const s = Math.sin(clamp(pl.swapT / 0.42, 0, 1) * Math.PI); pos.y -= s * 0.25; rot.x -= s * 0.6 }
    // Wand vor der Nase: Waffe zurückziehen
    const eye = S.bewegung.eyePos(vmAuge); S.bewegung.aimDir(fireDir)
    ray.origin = { x: eye.x, y: eye.y, z: eye.z }; ray.dir = { x: fireDir.x, y: fireDir.y, z: fireDir.z }
    const wh = world.castRay(ray, 1.2, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP), undefined, pl.body)
    vm.retract = lerp(vm.retract, wh ? clamp((0.95 - wh.timeOfImpact) / 0.6, 0, 1) : 0, 1 - Math.exp(-dt * 12))
    pos.z += vm.retract * 0.18 * sw; pos.y -= vm.retract * 0.06 * sw; rot.x += vm.retract * 0.55 * sw // dicht vor der Wand geht das Visier runter (step)
    gun.position.copy(pos); gun.rotation.copy(rot)
    // Mündungsfeuer
    vm.flashT -= dt
    const fl = gun.userData.flash
    fl.visible = vm.flashT > 0 && vm.flashScale > 0.3
    if (fl.visible) { fl.rotation.z = rndBild() * 6.28; fl.scale.setScalar((0.7 + rndBild() * 0.6) * (w.pellets > 1 || w.id === 'scharfschuetze' ? 1.6 : 1) * lerp(1, 0.5, e)) } // im Visier kleiner: Ziel bleibt sichtbar
    // Fernrohr: Waffe aus, Overlay an
    vm.scoped = pl.alive && w.scope && w.id !== 'pistole' && aR > 0.9
    gun.visible = !vm.scoped && pl.alive
    // Laser
    const showLaser = w.laser && pl.alive && pl.swapT <= 0 && info.laser
    vm.laser.visible = vm.dot.visible = !!showLaser
    if (showLaser) {
      const from = vmWorld('laser', eye, vmVon)
      const dir = fireDir.clone(); ray.origin = { x: eye.x, y: eye.y, z: eye.z }
      const lh = world.castRay(ray, 80, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_ENEMY | G_HEAD | G_PROP), undefined, pl.body)
      const to = eye.clone().addScaledVector(dir, lh ? lh.timeOfImpact - 0.02 : 80)
      vm.laser.position.copy(from); vm.laser.lookAt(to); vm.laser.scale.set(1, 1, from.distanceTo(to))
      vm.dot.position.copy(to); vm.dot.scale.setScalar(clamp(from.distanceTo(to) * 0.05, 0.3, 2)); vm.dot.visible = !!lh
    }
    // Wurfbahn der Granate
    if (w.type === 'grenade' && pl.nadeHeld) {
      S.bewegung.aimDir(fireDir, 0, 0.12); const p = eye.clone().addScaledVector(fireDir, 0.5), v = fireDir.clone().multiplyScalar(w.throw), m = new THREE.Matrix4()
      let n = 0
      for (let i = 0; i < 40 && n < 40; i++) {
        const st = 0.05; v.y -= 9.81 * st
        ray.origin = { x: p.x, y: p.y, z: p.z }; const l = v.length() * st; ray.dir = { x: v.x / v.length(), y: v.y / v.length(), z: v.z / v.length() }
        const h = world.castRay(ray, l, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP))
        p.addScaledVector(v, h ? h.timeOfImpact / v.length() : st)
        m.makeScale(1, 1, 1).setPosition(p); vm.arc.setMatrixAt(n++, m)
        if (h) break
      }
      vm.arc.count = n; vm.arc.instanceMatrix.needsUpdate = true
    } else vm.arc.count = 0
  }
  function vmRebuild() { restyle(vm.root, S.style()); for (const gun of vm.guns.values()) restyle(gun, S.style()) }
  function vmDispose() { for (const m of [vm.laser, vm.dot, vm.arc]) entsorge(m); camera.remove(vm.root) }
  return { vm, rebuild: vmRebuild, update: updateViewModel, muzzleWorld, ankerWelt: vmWorld, dispose: vmDispose }
}
