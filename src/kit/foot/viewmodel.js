// Ego-Ansicht: Waffe und Arme vor der Kamera (Zielen, Schwanken, Rückstoß-Feder, Nachladen mit Handgriffen, Lehnen, Rutschen),
// Mündungsfeuer je Waffenklasse, Laser, Wurfbahn der Granate.
// Aufbau: vm.root (an der Kamera) → Waffe (gun) + zwei Arme (haende.js). Die Hände folgen Griffpunkten im System der Waffe,
// die Ärmel laufen von dort zur Schulter hinter der Kamera.
import * as THREE from 'three/webgpu'
import { fmat, fmesh, restyle, vmWackel, waffenLicht, waffenTon } from './mats.js'
import { buildGun, grobStil } from './guns.js'
import { createArm, greife } from './haende.js'
import { LADE_MARKEN } from './waffen.js'
import { G_WORLD, G_ENEMY, G_HEAD, G_PROP, qmask, clamp, lerp, wrap, entsorge } from './kontext.js'

// Mündungsfeuer je Waffenklasse (w.sound): [Breite, Länge entlang des Laufs, Drehung: 0 = frei, n = rastet in n Stellungen, Schein]
const BLITZ = { pistole: [1.25, 0.95, 0, 3.2], mp: [1.15, 1.1, 0, 3.2], gewehr: [1.6, 1.6, 0, 4.4], mg: [1.9, 2.1, 4, 5.2], dmr: [1.8, 2, 0, 5], schrot: [2.3, 1.7, 0, 6], sniper: [2.2, 2.6, 0, 6.2], rakete: [2.4, 0.8, 0, 6] }
const FEUER_VOLL = 0.026 // s: danach folgt noch ein Bild mit kleinem, dunklem Nachbrand
// Feder zweiter Ordnung: Auslenkung x, Tempo v, Eigenfrequenz om (rad/s), Dämpfung d (unter 1 = schwingt nach)
const feder = (f, om, d, dt) => { f.v += (-om * om * f.x - 2 * d * om * f.v) * dt; f.x += f.v * dt }
const stufe = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
const [mRaus, mRein, mZu] = LADE_MARKEN
const puls = (x, mitte, breite) => { const t = clamp(1 - Math.abs(x - mitte) / breite, 0, 1); return t * t * (3 - 2 * t) }
// Waffe und Arme behalten ihr eigenes Sichtfeld (Grad): beim Rennen, Zoomen oder mit weitem Regler werden sie nicht verzerrt.
const VM_FOV = 60
const SCHULTER_L = new THREE.Vector3(-0.2, -0.42, 0.06), SCHULTER_R = new THREE.Vector3(0.25, -0.33, 0.14)
// Linke Hand beim Nachladen: [Zeit, Griff] – dazwischen weich. 'gurt' = unten an der Weste, 'unter' = Magazin kurz unter dem Schacht
const ABLAUF = [[0, 'links'], [0.03, 'links'], [0.24, 'gurt'], [0.27, 'gurt'], [mRein - 0.08, 'unter'], [mRein, 'mag'], [mRein + 0.055, 'mag'], [mZu - 0.1, 'spann'], [mZu - 0.075, 'spann'], [mZu, 'zug'], [mZu + 0.03, 'zug'], [1, 'links']]
// Handgranate mit G: die linke Hand holt aus und wirft, die Waffe bleibt oben
const WURF = [[0, 'links'], [0.2, 'aus'], [0.45, 'hoch'], [0.62, 'vor'], [1, 'links']]

export function createViewmodel(S) {
  const { R, world, root, camera, rndBild, stage } = S
  const ray = new R.Ray({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 1 })
  const fireDir = new THREE.Vector3(), vmAuge = new THREE.Vector3(), vmVon = new THREE.Vector3()
  const nf = () => ({ x: 0, v: 0 })
  const vm = { root: new THREE.Group(), gun: null, key: '', guns: new Map(), kick: 0, stoss: nf(), kipp: nf(), dreh: nf(), roll: nf(), fall: nf(), rutsch: 0, blitzN: 0, flashT: 0, flashScale: 1, sway: new THREE.Vector2(), quer: 0, lastYaw: 0, lastPitch: 0, ads: 0, retract: 0, t: 0, blitzAn: false, zug: 0, lauf: 0, wurfT: 0, wurfArt: '', magWeg: false, licht: 1, lichtN: 0, laser: null, dot: null, arc: null }
  const armL = createArm(true, S.style()), armR = createArm(false, S.style())
  vm.arme = [armL, armR]; vm.root.add(armL.root, armR.root)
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
  // Waffe bauen (einmal je Aufsatz-Kombination) und ihre Griffpunkte ausrechnen
  const schluessel = w => w.id + ':' + w.attach.join(',') + (grobStil(S.style()) ? ':grob' : '')
  function baue(w) {
    const key = schluessel(w)
    let gun = vm.guns.get(key)
    if (gun) return gun
    gun = buildGun(w.id, w.attach, S.style()); vm.guns.set(key, gun)
    const H = gun.userData.info.hand, G = gun.userData.griffe = {}
    for (const k of Object.keys(H)) { const h = H[k]; G[k] = { ...greife(k !== 'rechts' && k !== 'kammer', h.m, h.finger, h.flaeche, h.abstand), haltung: h.haltung } }
    const l = G.links || G.rechts, neu = (von, x, y, z, haltung = von.haltung, rx = 0, ry = 0, rz = 0) => ({ ort: von.ort.clone().add(new THREE.Vector3(x, y, z)), dreh: new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz)).multiply(von.dreh), haltung })
    if (!G.links) G.links = neu(l, -0.42, -0.4, 0.2, 'offen')
    const m = G.mag || G.lade || l
    G.gurt = { ort: new THREE.Vector3(-0.17, -0.36, 0.13), dreh: m.dreh.clone().premultiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(-0.5, 0.35, 0.3))), haltung: G.lade ? 'patrone' : 'magazin' }
    if (G.mag) G.unter = neu(G.mag, -0.012, -0.075, 0.012, 'magazin', 0.12, 0, 0.1)
    if (G.lade) G.vorlade = neu(G.lade, -0.045, -0.085, 0.02)
    if (G.spann) G.zug = neu(G.spann, 0, 0, gun.userData.groups.slide ? 0.028 : 0.066)
    G.aus = neu(l, -0.1, -0.06, 0.12, 'kugel', 0.5, 0.2, 0.4); G.hoch = neu(l, -0.13, 0.13, 0.16, 'kugel', 1.4, 0.2, 0.3); G.vor = neu(l, -0.06, 0.1, -0.12, 'offen', 0.2, -0.1, 0.2)
    return gun
  }
  function ensureGun() {
    const w = S.curW, key = schluessel(w)
    if (vm.key === key) return vm.gun
    if (vm.gun) vm.root.remove(vm.gun)
    const gun = baue(w)
    vm.root.add(gun); vm.gun = gun; vm.key = key; vm.magWeg = false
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
  // ---------- Hände ----------
  const L = { ort: new THREE.Vector3(), dreh: new THREE.Quaternion(), key: '' }, RH = { ort: new THREE.Vector3(), dreh: new THREE.Quaternion(), key: '' }
  const zO = new THREE.Vector3(), zQ = new THREE.Quaternion(), hO = new THREE.Vector3(), hQ = new THREE.Quaternion(), mQ = new THREE.Quaternion(), mO = new THREE.Vector3(), sch = new THREE.Vector3()
  let zH = 'griff'
  // Ablauf [[Zeit, Griff], …] an der Stelle t → zO, zQ, zH
  function ablauf(plan, t, G) {
    let i = 0; while (i + 2 < plan.length && plan[i + 1][0] <= t) i++
    const [t0, a] = plan[i], [t1, b] = plan[i + 1], A = G[a] || G.links, B = G[b] || G.links, k = stufe(t0, t1, t)
    zO.lerpVectors(A.ort, B.ort, k); zQ.slerpQuaternions(A.dreh, B.dreh, k); zH = k > 0.4 ? B.haltung : A.haltung
  }
  // Zielgriff weich anfahren (im System der Waffe: die Hand hinkt der Waffe nie hinterher)
  function folge(H, dt, rate) { if (H.key !== vm.key) { H.ort.copy(zO); H.dreh.copy(zQ); H.key = vm.key } else { const k = 1 - Math.exp(-dt * rate); H.ort.lerp(zO, k); H.dreh.slerp(zQ, k) } }
  function setzeArm(arm, H, gun, schulter) { hO.copy(H.ort).applyQuaternion(gun.quaternion).add(gun.position); hQ.copy(gun.quaternion).multiply(H.dreh); arm.stelle(hO, hQ, schulter) }
  const pos = new THREE.Vector3(), rot = new THREE.Euler()
  function updateViewModel(dt) {
    const pl = S.pl
    const w = S.curW, gun = ensureGun(), info = gun.userData.info, gr = gun.userData.groups, G = gun.userData.griffe
    vm.t += dt
    // Zielen: Visierlinie auf die Bildmitte
    const hip = info.hip
    const aR = lerp(pl.prevAds, pl.ads, S.alpha), e = aR * aR * (3 - 2 * aR), sw = 1 - e // voll im Visier: kein Schwanken, Pendeln oder Kippen → Kimme und Korn bleiben genau auf der Bildmitte
    pos.set(lerp(hip[0], -(info.sightX || 0), e), lerp(hip[1], -info.sightY, e), lerp(hip[2], info.adsZ, e))
    // Hüfthaltung: Mündung leicht angehoben und kaum eingedreht – der Schaft läuft unten aus dem Bild statt unter die Munitionsanzeige
    // Auf dem Weg ins Visier kippt die Waffe kurz an (0 an beiden Enden)
    const bogen = Math.sin(e * Math.PI)
    rot.set(0.046 * sw + bogen * 0.02, 0.026 * sw, -0.045 * sw - bogen * 0.05); pos.y -= bogen * 0.006
    // Schwanken nach Blickbewegung (träge)
    const dyaw = wrap(pl.yaw - vm.lastYaw), dpit = pl.pitch - vm.lastPitch; vm.lastYaw = pl.yaw; vm.lastPitch = pl.pitch
    vm.sway.x = lerp(vm.sway.x, clamp(dyaw / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    vm.sway.y = lerp(vm.sway.y, clamp(dpit / Math.max(dt, 1e-3) * 0.02, -0.08, 0.08), 1 - Math.exp(-dt * 10))
    pos.x -= vm.sway.x * 0.2 * sw; pos.y -= vm.sway.y * 0.2 * sw; rot.y += vm.sway.x * 0.6 * sw; rot.x += vm.sway.y * 0.6 * sw; rot.z += vm.sway.x * 0.7 * sw
    // Seitwärts laufen neigt die Waffe, Springen und Landen lässt sie nachfedern
    const seit = pl.vel.x * Math.cos(pl.yaw) - pl.vel.z * Math.sin(pl.yaw)
    vm.quer = lerp(vm.quer, clamp(seit / 5, -1, 1), 1 - Math.exp(-dt * 8)); rot.z -= vm.quer * 0.05 * sw; pos.x -= vm.quer * 0.004 * sw
    vm.fall.v += (clamp(-pl.vel.y * 0.006, -0.03, 0.045) - vm.fall.x) * Math.min(1, dt * 60) * 3
    // Atmen und Gehen: liegende Acht, im Stand kaum, im Lauf deutlich
    const b = lerp(pl.prevBob, pl.bob, S.alpha), k = pl.bobAmt * sw * (pl.sprint ? 1.7 : 1), at = vm.t
    pos.x += Math.sin(b) * 0.0085 * k + Math.sin(at * 0.83) * 0.0008 * sw; pos.y += -Math.abs(Math.cos(b)) * 0.0095 * k + Math.sin(at * 1.6) * 0.0014 * sw
    rot.z += Math.sin(b) * 0.022 * k; rot.x += Math.sin(at * 1.6 + 0.9) * 0.0032 * sw + Math.cos(b * 2) * 0.008 * k; rot.y += Math.sin(b) * 0.014 * k + Math.sin(at * 0.83 + 1) * 0.003 * sw
    // Sprint-Haltung: Waffe quer vor der Brust, Mündung nach links oben
    const rutscht = pl.slideT > 0
    vm.sprint = lerp(vm.sprint || 0, pl.sprint && !rutscht ? 1 : 0, 1 - Math.exp(-dt * 9))
    const sp = vm.sprint * sw, kurz = info.twoHand || w.type === 'grenade'
    if (kurz) { pos.y -= sp * 0.03; rot.x += sp * 0.55; rot.y += sp * 0.15; pos.z += sp * 0.03 } else { pos.x -= sp * 0.02; pos.y -= sp * 0.036; pos.z += sp * 0.035; rot.y += sp * 0.72; rot.x += sp * 0.1; rot.z += sp * 0.34 }
    // Rutschen: Waffe schräg und tief vor der Brust, bleibt schussbereit nach vorn gerichtet
    vm.rutsch = lerp(vm.rutsch, rutscht ? 1 : 0, 1 - Math.exp(-dt * 11))
    const ru = vm.rutsch * sw
    pos.x -= ru * 0.025; pos.y -= ru * 0.02; pos.z += ru * 0.03; rot.z += ru * 0.42; rot.y += ru * 0.1
    // Rückstoß: jeder Schuss stößt die Federn an. stoss = Waffe nach hinten (straff), kipp = Mündung hoch (weicher,
    // schwingt nach), dreh = kleiner seitlicher Schlag, roll = Kopf neigt sich kurz um die Blickachse (bild.js liest das:
    // der Zielpunkt bleibt dabei genau in der Bildmitte). Ein Teil wirkt sofort, damit der Schuss hart ansetzt.
    if (vm.kick > 0) {
      const k = vm.kick; vm.kick = 0
      vm.stoss.x += k * 0.019; vm.stoss.v += k * 1.15
      vm.kipp.x += k * 0.018; vm.kipp.v += k * 1.2
      const r = rndBild() - 0.5; vm.dreh.v += k * r * 2; vm.roll.v += k * (r > 0 ? 0.13 + r * 0.1 : r * 0.1 - 0.13)
      vm.lauf = 1; vm.zug = 1
      if (w.type === 'grenade') { vm.wurfT = 0.34; vm.wurfArt = 'rechts' }
    }
    for (let rest = Math.min(dt, 0.1); rest > 1e-5; rest -= 1 / 120) { const h = Math.min(rest, 1 / 120); feder(vm.stoss, 25, 0.58, h); feder(vm.kipp, 17, 0.4, h); feder(vm.dreh, 21, 0.42, h); feder(vm.roll, 26, 0.45, h); feder(vm.fall, 13, 0.5, h) }
    vm.stoss.x = clamp(vm.stoss.x, -0.03, 0.07); vm.kipp.x = clamp(vm.kipp.x, -0.05, 0.13); vm.dreh.x = clamp(vm.dreh.x, -0.08, 0.08); vm.roll.x = clamp(vm.roll.x, -0.012, 0.012); vm.fall.x = clamp(vm.fall.x, -0.03, 0.05) // Dauerfeuer schaukelt sich nicht auf
    pos.z += vm.stoss.x * lerp(1, 0.6, e); rot.x += vm.kipp.x * sw; pos.y += vm.kipp.x * 0.05 * sw; rot.z += vm.dreh.x * 0.7 * sw; rot.y += vm.dreh.x * 0.35 * sw // im Visier nur gerade nach hinten
    pos.y += vm.fall.x * 0.5 * sw; rot.x -= vm.fall.x * 0.9 * sw
    // Nachladen in drei Abschnitten (Marken wie die Klänge): Magazin raus – Magazin rein – durchladen
    const laedt = pl.reloadT > 0 && pl.reloadTotal > 0, rl = laedt ? 1 - pl.reloadT / pl.reloadTotal : 0, magLaden = laedt && !w.perShell && w.type !== 'grenade'
    vm.schrot = lerp(vm.schrot || 0, laedt && w.perShell ? 1 : 0, 1 - Math.exp(-dt * 12))
    if (vm.schrot > 0.001) { const q = vm.schrot * sw; rot.z -= q * 0.62; rot.x += q * (0.16 + puls(rl, 0.96, 0.14) * 0.05); rot.y += q * 0.2; pos.y += q * (0.028 + puls(rl, 0.96, 0.14) * 0.006); pos.x -= q * 0.03 }
    if (magLaden) {
      // 1 Waffe hoch und auf die Seite gekippt, Magazin fällt · 2 neues Magazin schlägt von unten ein · 3 Waffe rollt
      // zurück auf die andere Seite, Spannhebel wird gezogen und schnellt vor, dann wieder in den Anschlag
      const halt = stufe(0, mRaus + 0.03, rl) * (1 - stufe(mRein + 0.05, mZu - 0.09, rl))
      const ruck = puls(rl, mRaus + 0.03, 0.06), rein = puls(rl, mRein + 0.015, 0.05), such = puls(rl, mRaus + 0.2, 0.2)
      const spann = stufe(mRein + 0.08, mZu - 0.08, rl) * (1 - stufe(mZu + 0.05, 1, rl)), zug = stufe(mZu - 0.075, mZu, rl) * (1 - stufe(mZu + 0.025, mZu + 0.05, rl)), schnapp = puls(rl, mZu + 0.055, 0.035)
      rot.z += (-halt * 0.5 + spann * 0.3 - ruck * 0.07) * sw; rot.x += (halt * 0.24 - such * 0.05 + rein * 0.085 - ruck * 0.05 + spann * 0.08 - schnapp * 0.05) * sw; rot.y += (halt * 0.26 - spann * 0.16) * sw
      pos.y += (halt * 0.03 - such * 0.008 + rein * 0.016 - ruck * 0.01 + spann * 0.012) * sw; pos.x -= (halt * 0.03 + spann * 0.012) * sw; if (info.twoHand) { pos.y += halt * 0.062 * sw; pos.x -= halt * 0.035 * sw; pos.z += halt * 0.03 * sw }
      pos.z += (halt * 0.012 + zug * 0.03 - schnapp * 0.022) * sw
    }
    // Wechseln: neue Waffe kommt von unten hoch und fängt sich
    const wt = pl.swapT > 0 ? clamp(pl.swapT / 0.42, 0, 1) : 0
    if (wt > 0) { const s = wt * wt * (3 - 2 * wt), u = Math.sin(wt * Math.PI); pos.y -= s * 0.3; rot.x -= s * 0.75; rot.z += s * 0.5 - u * 0.06; pos.x += s * 0.03 }
    // Granate: gehalten = ausgeholt neben dem Kopf, nach dem Wurf schwingt der Arm nach vorn durch
    if (vm.wurfT > 0) vm.wurfT -= dt
    vm.hoch = lerp(vm.hoch || 0, w.type === 'grenade' && pl.nadeHeld ? 1 : 0, 1 - Math.exp(-dt * 16))
    if (vm.hoch > 0.001) { pos.z += vm.hoch * 0.09; pos.y += vm.hoch * 0.07; pos.x += vm.hoch * 0.05; rot.x += vm.hoch * 0.7; rot.z -= vm.hoch * 0.25 }
    if (w.type === 'grenade' && vm.wurfT > 0) { const q = 1 - vm.wurfT / 0.34, u = Math.sin(q * Math.PI); pos.z -= u * 0.2; pos.y += u * 0.05 - q * 0.12; pos.x -= u * 0.06; rot.x -= u * 0.9 }
    // Wand vor der Nase: Waffe zurückziehen
    const eye = S.bewegung.eyePos(vmAuge); S.bewegung.aimDir(fireDir)
    ray.origin.x = eye.x; ray.origin.y = eye.y; ray.origin.z = eye.z; ray.dir.x = fireDir.x; ray.dir.y = fireDir.y; ray.dir.z = fireDir.z
    const wh = world.castRay(ray, 1.2, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP), undefined, pl.body)
    vm.retract = lerp(vm.retract, wh ? clamp((0.95 - wh.timeOfImpact) / 0.6, 0, 1) : 0, 1 - Math.exp(-dt * 12))
    pos.z += vm.retract * 0.12 * sw; pos.y -= vm.retract * 0.03 * sw; rot.x += vm.retract * 0.62 * sw // dicht vor der Wand geht das Visier runter (step)
    // Lehnen: die Waffe kippt weiter als das Bild, gedreht um die Visierlinie – Kimme und Korn bleiben auf der Bildmitte
    if (pl.lean) {
      const th = -pl.lean * 0.16, sx = info.sightX || 0, sy = info.sightY, c = Math.cos(th), sn = Math.sin(th)
      rot.z += th; pos.x += sx - (sx * c - sy * sn); pos.y += sy - (sx * sn + sy * c)
    }
    gun.position.copy(pos); gun.rotation.copy(rot)
    const fk = Math.tan(camera.fov * Math.PI / 360) / Math.tan(VM_FOV * Math.PI / 360); vm.root.scale.set(fk, fk, 1)
    // ---------- bewegliche Teile und Hände ----------
    vm.lauf = Math.max(0, vm.lauf - dt * 15); vm.zug = Math.max(0, vm.zug - dt * 7)
    const munition = pl.ammo[w.id].mag, hub = vm.lauf > 0 ? Math.sin(Math.min(1, vm.lauf * 1.25) * Math.PI) : 0
    const pumpt = pl.pumpT > 0 ? clamp(1 - pl.pumpT / (w.interval * 0.9), 0, 1) : 0
    if (gr.pump) gr.pump.position.z = pumpt > 0 ? (stufe(0.22, 0.42, pumpt) - stufe(0.5, 0.72, pumpt)) * 0.078 : 0
    if (gr.abzug) { gr.abzug.rotation.x = 0; gr.abzug.position.z = vm.zug * 0.004 }
    // Hände: links nach Ablauf, rechts am Griff (Repetierer: greift an die Kammer)
    if (magLaden) ablauf(ABLAUF, rl, G)
    else if (laedt && w.perShell && G.lade) { const q = rl < 0.42 ? stufe(0.08, 0.42, rl) : 1 - stufe(0.55, 0.93, rl), t = rl < 0.42 ? 'gurt' : 'vorlade'; const A = G.lade, B = G[t]; zO.lerpVectors(A.ort, B.ort, q * (t === 'gurt' ? 0.55 : 1)); zQ.slerpQuaternions(A.dreh, B.dreh, q * 0.6); zH = 'patrone' }
    else if (vm.wurfT > 0 && w.type !== 'grenade') ablauf(WURF, 1 - vm.wurfT / 0.5, G)
    else { const A = G.links; zO.copy(A.ort); zQ.copy(A.dreh); zH = A.haltung; if (wt > 0.3) { zO.lerp(G.gurt.ort, stufe(0.3, 0.75, wt)); zQ.slerp(G.gurt.dreh, stufe(0.3, 0.75, wt)) } if (info.leftGroup && gr[info.leftGroup]) zO.z += gr[info.leftGroup].position.z }
    folge(L, dt, magLaden || vm.wurfT > 0 ? 55 : 24)
    armL.haltung(zH, dt)
    let bolt = 0
    zO.copy(G.rechts.ort); zQ.copy(G.rechts.dreh); zH = pl.sprint || (magLaden && rl < 0.9) ? 'lang' : G.rechts.haltung
    if (gr.bolt && pumpt > 0 && G.kammer) {
      const hin = stufe(0.12, 0.28, pumpt) * (1 - stufe(0.82, 0.98, pumpt)), auf = stufe(0.28, 0.38, pumpt) * (1 - stufe(0.7, 0.8, pumpt)); bolt = (stufe(0.38, 0.5, pumpt) - stufe(0.56, 0.7, pumpt)) * 0.075
      gr.bolt.rotation.z = auf * 0.95; const by = info.bolt.y; gr.bolt.position.set(Math.sin(auf * 0.95) * by, by - Math.cos(auf * 0.95) * by, bolt)
      zO.lerp(G.kammer.ort, hin); zO.y += auf * 0.035; zO.z += bolt; zQ.slerp(G.kammer.dreh, hin); if (hin > 0.4) zH = 'haken'
    } else if (gr.bolt) { gr.bolt.rotation.z = 0; gr.bolt.position.set(0, 0, 0) }
    folge(RH, dt, 60); armR.haltung(zH, dt, zH === 'pistole' ? vm.zug : 0)
    setzeArm(armL, L, gun, SCHULTER_L); setzeArm(armR, RH, gun, SCHULTER_R)
    if (gr.patrone) {
      const an = laedt && w.perShell && rl > 0.3 && rl < 0.95; gr.patrone.visible = an
      if (an) { mQ.copy(L.dreh).multiply(hQ.copy(G.lade.dreh).invert()); mO.copy(G.lade.ort).applyQuaternion(mQ); gr.patrone.quaternion.copy(mQ); gr.patrone.position.copy(L.ort).sub(mO) }
    }
    // Magazin: fällt bei der ersten Marke (als eigenes Teil in die Welt), das neue hängt an der Hand und rastet bei der zweiten ein
    if (gr.mag) {
      if (!magLaden || rl < mRaus || rl >= mRein) { gr.mag.visible = true; gr.mag.position.set(0, 0, 0); gr.mag.quaternion.identity(); vm.magWeg = false }
      else {
        if (!vm.magWeg) { vm.magWeg = true; gun.updateWorldMatrix(true, false); S.effekte?.magazin(vm.key, gr.mag, gun.matrixWorld) }
        gr.mag.visible = rl > 0.25
        mQ.copy(L.dreh).multiply(hQ.copy(G.mag.dreh).invert()); mO.copy(G.mag.ort).applyQuaternion(mQ); gr.mag.quaternion.copy(mQ); gr.mag.position.copy(L.ort).sub(mO)
      }
    }
    // Spannhebel und Verschluss
    const gezogen = magLaden ? stufe(mZu - 0.075, mZu, rl) * (1 - stufe(mZu + 0.03, mZu + 0.045, rl)) : 0, leerauf = munition <= 0 && !(magLaden && rl > mZu + 0.03) ? 1 : 0
    if (gr.spann) gr.spann.position.z = gezogen * 0.066
    if (gr.verschluss) gr.verschluss.position.z = Math.max(hub, gezogen, leerauf * 0.9, gr.pump ? stufe(0.22, 0.42, pumpt) - stufe(0.5, 0.72, pumpt) : 0) * 0.05
    if (gr.slide) gr.slide.position.z = Math.max(hub * 0.03, gezogen * 0.03, leerauf * 0.026)
    if (gr.rocket) { const drin = munition > 0 || (magLaden && rl > mRein); gr.rocket.visible = drin; gr.rocket.position.z = magLaden && rl > mRein ? -0.16 * (1 - stufe(mRein, mRein + 0.1, rl)) : 0 }
    if (gr.nade) gr.nade.visible = munition > 0 && pl.reloadT <= 0
    // Sonne an der Waffe: alle paar Bilder ein Strahl vom Auge zur Sonne, dazwischen weich
    if (S.ctx.sun && S.ctx.sunOff && --vm.lichtN <= 0) {
      const sf = S.ctx.sun.color, gl = Math.max(0.05, sf.r * 0.35 + sf.g * 0.5 + sf.b * 0.15), ton = x => clamp((gl / Math.max(0.05, x)) ** 0.4, 0.6, 1.5)
      waffenTon.value.setRGB(ton(sf.r), ton(sf.g), ton(sf.b))
      vm.lichtN = 6; const o = S.ctx.sunOff, l = Math.hypot(o.x, o.y, o.z) || 1; ray.dir.x = o.x / l; ray.dir.y = o.y / l; ray.dir.z = o.z / l
      vm.lichtZiel = world.castRay(ray, 90, true, R.QueryFilterFlags.EXCLUDE_SENSORS, qmask(G_WORLD | G_PROP), undefined, pl.body) ? 0 : 1
    }
    vmWackel.value = sw // Retro: Ecken springen, im Visier stehen sie still
    vm.licht = lerp(vm.licht, vm.lichtZiel ?? 1, 1 - Math.exp(-dt * 9)); waffenLicht.value = vm.licht
    // Mündungsfeuer
    // Erstes Bild: volles Feuer mit Schein, zweites Bild: kleiner Nachbrand. Dazwischen ist das Ziel frei.
    const voll = vm.flashT > FEUER_VOLL
    vm.flashT -= dt
    const fl = gun.userData.flash, { kern, schein } = gun.userData
    fl.visible = (voll || vm.flashT > 0) && vm.flashScale > 0.3
    if (fl.visible) {
      // Form je Waffenklasse nur über Skalierung und Drehung (ein Material, keine neuen Meshes). Mündungsbremse: flach zur Seite.
      const eckig = S.style() === 'retro', B = BLITZ[w.sound] || BLITZ.gewehr, bremse = w.attach.includes('muendungsbremse')
      const gr2 = (0.82 + rndBild() * 0.4) * lerp(1, 0.42, e) * (voll ? 1 : 0.5) * (eckig ? 0.62 : 1) // im Visier kleiner: Ziel bleibt sichtbar
      if (!vm.blitzAn) vm.blitzN++
      kern.rotation.z = eckig ? (vm.blitzN % 4) * Math.PI / 2 : bremse ? (rndBild() - 0.5) * 0.3 : B[2] ? (vm.blitzN % B[2]) * Math.PI / B[2] + (rndBild() - 0.5) * 0.2 : rndBild() * 6.28
      kern.scale.set(B[0] * gr2 * (bremse ? 1.5 : 1), B[0] * gr2 * (bremse ? 0.6 : 1), B[1] * (0.85 + rndBild() * 0.3) * (bremse ? 0.7 : 1) * (voll ? 1 : 0.6))
      schein.visible = voll && !eckig; schein.scale.setScalar(B[3] * lerp(1, 0.55, e))
    }
    vm.blitzAn = fl.visible
    // Fernrohr: Waffe aus, Overlay an
    vm.scoped = pl.alive && w.scope && w.id !== 'pistole' && aR > 0.9
    gun.visible = armR.root.visible = armL.root.visible = !vm.scoped && pl.alive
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
  // Vor dem ersten Bild: alle Waffen des Spielers bauen, damit der erste Wechsel nicht hakt
  let letzte = []
  function vorbau(liste) { letzte = liste; for (const w of liste) baue(w) }
  // Stil gewechselt: Materialien tauschen; Retro und Low-Poly haben eigene, grobe Modelle (gleich mitbauen, damit der erste Wechsel nicht hakt)
  function vmRebuild() { for (const a of vm.arme) a.bauart(grobStil(S.style()), S.style()); vorbau(letzte); restyle(vm.root, S.style()); for (const gun of vm.guns.values()) restyle(gun, S.style()) }
  function vmDispose() { for (const m of [vm.laser, vm.dot, vm.arc]) entsorge(m); for (const gun of vm.guns.values()) entsorge(gun); armL.entsorgen(); armR.entsorgen(); camera.remove(vm.root) }
  return { vm, vorbau, rebuild: vmRebuild, update: updateViewModel, muzzleWorld, ankerWelt: vmWorld, wirfLinks() { vm.wurfT = 0.5; vm.wurfArt = 'links' }, dispose: vmDispose }
}
