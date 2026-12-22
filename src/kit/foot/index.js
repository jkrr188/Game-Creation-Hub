// Zu-Fuß-/Ego-Shooter-Laufzeit (runtime: 'foot'): Rapier-Charakter-Controller, Waffen mit Aufsätzen,
// Soldaten-KI (Patrouille → Alarm → Deckung/Seitwärts → Feuer), deutsches HUD, Handy-Steuerung.
// Gleicher Vertrag wie runGame/runMoto (init/step/render/setInput/…/retune/setGround/setSky/world/dispose).
import { setPs1Mats } from './mats.js'
import * as THREE from 'three/webgpu'
import { loeseLichter } from '../styles.js'
import { reportModelError, loadSky } from '../assets.js'
import { MODE_NAMES, weaponStats } from './data.js'
import { createKontext, clamp, surfaceOf } from './kontext.js'
import { createWelt } from './welt.js'
import { createBewegung } from './bewegung.js'
import { createEingabe } from './eingabe.js'
import { createWaffen } from './waffen.js'
import { createEffekte } from './effekte.js'
import { createKi } from './ki.js'
import { createAutos } from './autos.js'
import { createSchrank } from './schrank.js'
import { createViewmodel } from './viewmodel.js'
import { createBild } from './bild.js'

export { footSetup, WEAPONS, ATTACHMENTS, weaponStats, ZEITEN } from './data.js'
export { surfaceOf } from './kontext.js'
export const defineGame = spec => spec

export function runFoot(opts) {
  const S = createKontext(opts)
  const { R, world, spec, root, scene, camera, hud, fx, sfx, fhud, g, enemies, coverPts, cars, stage, W, free, ctx, P, call, skySpec } = S
  const cams = ['ego']
  const oldNear = camera.near; camera.near = 0.03; camera.updateProjectionMatrix()
  scene.add(camera)
  S.welt = createWelt(S)
  S.bewegung = createBewegung(S)
  S.eingabe = createEingabe(S, stage)
  S.waffen = createWaffen(S)
  S.effekte = createEffekte(S)
  S.ki = createKi(S)
  S.autos = createAutos(S)
  S.schrank = createSchrank(S)
  S.viewmodel = createViewmodel(S)
  S.bild = createBild(S)

  const reihe = [], orte = [] // Scratch für den Schritt

  // ---------- Hauptschritt ----------
  function step(dt) {
    const pl = S.pl
    if (!pl) return
    S.frisch()
    S.bild.keepPrev()
    if (g.paused || S.schrank.auf) return
    S.eingabe.takeLook()
    g.time += dt
    S.tickZeit(dt)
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
    // erst die Liste festhalten: wer in diesem Schritt dazukommt, läuft ab dem nächsten mit
    reihe.length = 0; for (const e of enemies) reihe.push(e)
    for (let i = 0; i < reihe.length; i++) S.ki.stepEnemy(reihe[i], dt, i)
    S.waffen.stepProjs(dt)
    if (cars.length) S.autos.stepCars(dt)
    if (S.bau) { orte.length = 0; for (const e of enemies) if (e.alive) orte.push(e.pos); S.bau.update(dt, pl.pos, orte) }
    world.step()
    // Welle geschafft?
    if (!free && S.waves && !g.over && g.wave > 0 && S.ki.liste().length === 0) {
      g.waveDelay = (g.waveDelay ?? 3) - dt
      if (g.waveDelay <= 0) { call('waveCleared', g.wave); g.waveDelay = undefined; S.ki.startWave() }
    }
  }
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
      S.viewmodel.vorbau(S.pl.weapons.map(id => weaponStats(spec, id))) // alle Waffen jetzt bauen: kein Ruckler beim ersten Wechsel
      for (const s of spec.enemies?.place || []) S.ki.spawnEnemy(s)
      S.waves = !free && (!!spec.enemies?.waves || !(spec.enemies?.place?.length))
      S.bild.applyLook()
      if (S.quality() !== 'low') for (let i = 0; i < 4; i++) fx.flash(new THREE.Vector3(0, -50, 0), 0xffb060, 0, 0.001, 1) // Licht-Pool vorab: kein Ruckler beim ersten Schuss
      S.bild.render(0)
      call('start', restore?.mission)
      world.step()
      if (S.waves) { g.wave = Math.max(0, (restore?.wave || 1) - 1); S.ki.startWave() }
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
      S.welt.dispose(); S.effekte.dispose(); S.viewmodel.dispose(); S.waffen.dispose(); setPs1Mats(false)
      fx.clear(); scene.remove(root); scene.remove(camera); loeseLichter(S.ctx)
      camera.near = oldNear; camera.updateProjectionMatrix()
      world.free()
    },
  }
}
