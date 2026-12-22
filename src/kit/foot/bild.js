// Bild: Kamera, Zwischenbilder, Soldaten stellen, Zielmarkierungen, HUD-Werte, Stil und Grafikstufe anwenden.
import * as THREE from 'three/webgpu'
import { applyStyle } from '../styles.js'
import { shadowsOn } from '../prefs.js'
import { WEAPONS, ATTACHMENTS, squadFor, MODE_NAMES } from './data.js'
import { fmat, restyle, settleTree } from './mats.js'
import { pose, setSquad } from './soldier.js'
import { clamp, lerp, wrap } from './kontext.js'

export function createBild(S) {
  const { root, scene, camera, hud, fx, sfx, fhud, g, enemies, markers, rndBild, canvas, touch, free, ctx, P, viewEye } = S
  // Zwischenbilder: Stand vor dem letzten Physikschritt merken, render() mischt mit S.alpha (Hub: setAlpha) → ruhiges Bild bei 75/120/144 Hz
  function keepPrev() {
    const pl = S.pl
    pl.prev.copy(pl.pos); pl.prevAds = pl.ads; pl.prevBob = pl.bob; pl.prevCrouch = pl.crouch; pl.stepNew = 0
    const v = S.view; altX = v.offX; altY = v.offY; altRoll = v.roll; altFov = v.fovAdd; altRutsch = pl.slideK
    for (const e of enemies) { e.prev.copy(e.pos); e.prevYaw = e.yaw }
  }
  const camE = new THREE.Euler(0, 0, 0, 'YXZ'), mkV = new THREE.Vector3()
  let fovRun = 0, envK = 1, envBase = 1, shadowN = 0
  let altX = 0, altY = 0, altRoll = 0, altFov = 0, altRutsch = 0 // S.view und Rutschen vor dem letzten Schritt
  const sunX = new THREE.Vector3(), sunY = new THREE.Vector3(), sunZ = new THREE.Vector3(), sunC = new THREE.Vector3()
  const rp = new THREE.Vector3() // gezeichnete Spielerposition (zwischen zwei Physikschritten)
  function render(dt) {
    const pl = S.pl
    if (!pl) return
    fx.update(dt)
    const p = P(), view = S.view
    // Blick (Maus/Touch) pro Bild – flüssiger als pro Physikschritt
    S.eingabe.takeLook(); S.eingabe.padBild()
    if (g.paused && S.eingabe.locked) document.exitPointerLock?.()
    S.curW = S.curW || S.waffen.stats()
    // Kamera: Augenhöhe + Wippen + Landen + Rückstoß + Wackeln
    pl.dip = lerp(pl.dip, 0, 1 - Math.exp(-dt * 7))
    const sk0 = Math.exp(-dt * 14); pl.stepOff *= sk0; pl.stepNew *= sk0
    const adsR = lerp(pl.prevAds, pl.ads, S.alpha), bob = lerp(pl.prevBob, pl.bob, S.alpha); rp.lerpVectors(pl.prev, pl.pos, S.alpha)
    const bobK = pl.bobAmt * (1 - adsR) * (pl.sprint ? 1.4 : 1)
    const shake = fx.shakeOffset()
    const deadK = pl.alive ? 0 : clamp(pl.deadT / 1.2, 0, 1)
    // S.view = Zusätze der Bewegung: offX seitlich (Lehnen), offY hoch/runter, roll Kippen (rad), fovAdd Sichtfeld (Grad).
    // Sie entstehen im Schritt und werden hier wie die Position gemischt. Beim Rutschen liegt das Auge noch 16 cm tiefer.
    const lebt = 1 - deadK, vX = lerp(altX, view.offX, S.alpha) * lebt, vRoll = lerp(altRoll, view.roll, S.alpha) * lebt
    const vY = lerp(altY, view.offY, S.alpha) - 0.16 * lerp(altRutsch, pl.slideK, S.alpha)
    const seit = Math.sin(bob) * 0.025 * bobK + vX
    viewEye.set(
      rp.x + Math.cos(pl.yaw) * seit,
      rp.y + lerp(S.bewegung.eyeH(lerp(pl.prevCrouch, pl.crouch, S.alpha)), 0.3, deadK) + pl.stepOff - pl.stepNew * (1 - S.alpha) - pl.dip + Math.abs(Math.cos(bob)) * 0.04 * bobK - 0.02 * bobK + vY,
      rp.z - Math.sin(pl.yaw) * seit)
    camera.position.set(viewEye.x + (rndBild() - 0.5) * shake * 0.3, viewEye.y + (rndBild() - 0.5) * shake * 0.3, viewEye.z)
    camE.set(pl.pitch + pl.punch.y, pl.yaw + pl.punch.x, Math.sin(bob) * 0.006 * bobK + deadK * 0.7 + vRoll + S.viewmodel.vm.roll.x) // roll = Kopfneigen beim Schuss, dreht nur um die Blickachse
    camera.quaternion.setFromEuler(camE)
    // Zoom hängt direkt am Anlegen (kein Nachziehen), nur das Sprint-Weitwinkel gleitet
    fovRun = lerp(fovRun, pl.sprint ? 6 : 0, 1 - Math.exp(-dt * 10))
    S.fovNow = lerp(p.fov + fovRun + lerp(altFov, view.fovAdd, S.alpha), Math.min(p.fov, S.curW.fov), adsR * adsR)
    // Schuss: das Bild rückt mit dem Rückstoß bis zu 1° heran und federt zurück (Bildmitte bleibt genau stehen)
    S.fovNow *= 1 - clamp(S.viewmodel.vm.stoss.x, 0, 0.05) * 0.32
    // Hochformat (Handy): Sichtfeld gilt waagrecht, sonst sieht man nur einen schmalen Streifen
    const asp = camera.aspect || 1
    camera.fov = asp < 1 ? Math.min(100, 2 * Math.atan(Math.tan(S.fovNow * Math.PI / 360) / asp) * 180 / Math.PI) : S.fovNow
    camera.updateProjectionMatrix(); camera.updateMatrixWorld(true)
    // Drinnen: Himmelslicht gedämpft (Räume nicht milchig hell), draußen voll
    if (S.bau) { envK = lerp(envK, S.bau.drinnen ? 0.4 : 1, 1 - Math.exp(-dt * 3)); if (scene.environment) scene.environmentIntensity = envBase * envK }
    const roomNow = S.bau?.drinnen ? 'innen' : 'aussen'; if (sfx.room !== roomNow) sfx.setRoom(roomNow) // Hall: drinnen kurz, draußen Echo
    if (ctx.sun) {
      // Schattenkarte wandert nur in ganzen Schattenpixeln mit: Schattenkanten krabbeln beim Laufen nicht
      const sc = ctx.sun.shadow.camera, tx = (sc.right - sc.left) / ctx.sun.shadow.mapSize.x
      sunZ.copy(ctx.sunOff).normalize(); sunX.set(0, 1, 0).cross(sunZ).normalize(); sunY.crossVectors(sunZ, sunX)
      sunC.set(pl.pos.x, 0, pl.pos.z); const a = sunC.dot(sunX), b = sunC.dot(sunY)
      sunC.addScaledVector(sunX, Math.round(a / tx) * tx - a).addScaledVector(sunY, Math.round(b / tx) * tx - b)
      ctx.sun.target.position.copy(sunC); ctx.sun.position.copy(sunC).add(ctx.sunOff)
    }
    // Leistung: Sonnenschatten nur jedes zweite Bild neu malen (die Stadt steht still, nur Soldaten bewegen sich); Kino malt immer
    if (ctx.sun?.castShadow && !ctx.csm && S.quality() !== 'kino') { const s = ctx.sun.shadow; s.autoUpdate = false; if ((shadowN ^= 1) || dt === 0) s.needsUpdate = true }
    S.viewmodel.update(dt)
    S.effekte.update(dt)
    // Soldaten stellen
    for (const e of enemies) {
      e.mesh.position.lerpVectors(e.prev, e.pos, S.alpha); e.mesh.rotation.y = e.prevYaw + wrap(e.yaw - e.prevYaw) * S.alpha
      const near = e.pos.distanceTo(pl.pos) < 70
      e.mesh.visible = near || !e.alive
      if (near) {
        // Feinheit nach Entfernung (Zoom zählt mit): fern und auf „Niedrig“ die einfache Figur
        const u = e.mesh.userData, weit = e.pos.distanceTo(pl.pos) * S.fovNow / 75
        const stufe = S.quality() === 'low' ? 1 : weit < (u.stufe === 2 ? 26 : 22) ? 2 : 1
        if (u.stufe !== stufe) setSquad(e.mesh, u.squad, u.style, stufe)
        e.anim.zeit = g.time; pose(e.mesh, e.anim)
      }
      const sk = e.mesh.userData.sk, want = e.flashT > 0 && e.alive ? 'soldierHit' : 'soldier'
      if (sk.userData.footMat !== want) { sk.userData.footMat = want; sk.material = fmat(want, S.style()) }
    }
    S.waffen.kistenBild(dt); S.welt.cullen()
    if (markers.size) { // Zielmarkierungen: auf den Bildschirm projizieren, hinter der Kamera an den Rand
      const W2 = canvas.clientWidth, H2 = canvas.clientHeight, list = []
      for (const [id, m] of markers) {
        const v = mkV.set(m.pos.x, m.pos.y ?? 0, m.pos.z).project(camera), behind = v.z > 1
        let x = v.x, y = v.y; if (behind) { x = -x; y = -y }
        const edge = behind || Math.abs(x) > 0.92 || Math.abs(y) > 0.86
        if (edge) { const k = Math.max(Math.abs(x) / 0.92, Math.abs(y) / 0.86, 1e-6); x /= k; y /= k; if (behind && Math.abs(y) < 0.86 && Math.abs(x) < 0.9) x = x < 0 ? -0.92 : 0.92 }
        const d = Math.round(Math.hypot(m.pos.x - pl.pos.x, (m.pos.y ?? 0) - pl.pos.y, m.pos.z - pl.pos.z))
        const lw = (m.text.length + String(d).length + 5) * (S.style() === 'retro' && !touch ? 11 : 6.6) + 8 // geschätzte Breite der Beschriftung (px)
        let px = (x * 0.5 + 0.5) * W2, py = (-y * 0.5 + 0.5) * H2
        if (!edge) px = clamp(px, lw / 2 + 4, W2 - lw / 2 - 4) // Beschriftung nie abgeschnitten
        list.push({ id, m, px, py, d, edge, lw, compact: false })
      }
      // Aufräumen: Rauten am selben Rand untereinander, überlappende Beschriftungen ohne Entfernung
      const ed = list.filter(a => a.edge).sort((a, b) => a.py - b.py)
      for (let i = 1; i < ed.length; i++) for (let k = 0; k < i; k++) if (Math.abs(ed[i].px - ed[k].px) < 20 && Math.abs(ed[i].py - ed[k].py) < 18) ed[i].py = ed[k].py + 18
      const on = list.filter(a => !a.edge).sort((a, b) => a.d - b.d)
      for (let i = 0; i < on.length; i++) for (let k = 0; k < i; k++) if (Math.abs(on[i].px - on[k].px) < (on[i].lw + on[k].lw) / 2 && Math.abs(on[i].py - on[k].py) < 34) { on[i].compact = on[k].compact = true; if (Math.abs(on[i].py - on[k].py) < 16) on[i].py = on[k].py + 16 }
      for (const a of list) fhud.marker(a.id, { x: a.px, y: a.py, text: a.m.text, short: a.m.short, dist: a.d, color: a.m.color, edge: a.edge, compact: a.compact })
    }
    // HUD
    const w = S.curW, a = pl.ammo[w.id]
    const spreadPx = S.waffen.spreadNow(w) / Math.tan(camera.fov * Math.PI / 360) * (canvas.clientHeight / 2)
    const mode = w.modes[(pl.modes[w.id] || 0) % w.modes.length]
    let hint = ''
    if (!pl.alive) hint = ''
    else if (pl.reloadT > 0 && w.type !== 'grenade') hint = 'Lädt nach …'
    else if (a.mag === 0 && a.reserve === 0 && w.type !== 'grenade') hint = 'Keine Munition – Waffe wechseln'
    else if (a.mag <= Math.ceil(w.mag * 0.25) && a.reserve > 0 && w.type !== 'grenade') hint = touch ? 'Nachladen: LADEN' : 'R – Nachladen'
    else if (!touch && !S.eingabe.locked && S.eingabe.running() && !g.paused) hint = 'Klicken – Maus fangen'
    else if (g.paused && S.eingabe.pausedByLock) hint = 'Pause – klicken zum Weiterspielen'
    else if (touch && asp < 0.8 && g.time < 8) hint = 'Tipp: Handy quer halten'
    else if (!touch && S.schrank.lager.length && g.time < 9 && !fhud.benutzbar) hint = 'E – Waffenschrank'
    fhud.update({ hp: pl.hp, maxHp: pl.maxHp, mag: a.mag, reserve: a.reserve, low: a.mag <= Math.ceil(w.mag * 0.25), weapon: w.name, mode: MODE_NAMES[mode] || mode,
      attach: w.attach.map(x => ATTACHMENTS[x].name).join(' · '), spreadPx, ads: pl.ads > 0.6 && w.type !== 'grenade', scope: S.viewmodel.vm.scoped, hint, stamina: pl.stamina,
      slots: pl.weapons.map((id, i) => [i + 1, WEAPONS[id].short || WEAPONS[id].name, i === pl.cur]) })
    hud.update?.({ hp: pl.hp, maxHp: pl.maxHp, score: g.score, wave: g.wave, info: g.info ?? (free || !S.waves ? `${S.ki.liste().length} Gegner` : undefined), combo: g.combo, chips: '', ammo: [], speed: 0, cam: 'ego', enemies: S.ki.liste().length })
  }
  function applyLook() {
    applyStyle(ctx, S.style(), S.quality()); envBase = scene.environmentIntensity ?? 1; fhud.look(S.style())
    for (const e of enemies) setSquad(e.mesh, squadFor(e.squad, S.style()), S.style())
    settleTree(scene)
    restyle(root, S.style()); S.viewmodel.rebuild()
    const sh = shadowsOn(S.quality())
    root.traverse(o => { if (o.isMesh && o.userData.footMat && !o.isInstancedMesh) { o.castShadow = sh && o.userData.castShadow !== false; o.receiveShadow = sh } })
  }
  function setAlpha(a) { S.alpha = clamp(+a || 0, 0, 1) } // Hub: Anteil bis zum nächsten Physikschritt (ohne Aufruf 1 = letzter Stand)
  // Himmel gewechselt: Licht und Umgebung neu
  function applyHimmel() { applyStyle(ctx, S.style(), S.quality()); envBase = scene.environmentIntensity ?? 1; settleTree(scene) }
  return { render, keepPrev, setAlpha, applyLook, himmel: applyHimmel }
}
