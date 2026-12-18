// Spielfigur „Pip“: runde Bohne mit großen Augen, rotem Schal, gelben Schuhen und Spross auf dem Kopf.
// Prozedural (keine Dateien), gut lesbare Silhouette vor Himmel und Gras. Vorne = +z, Füße bei y = 0.
// animateHero(h, s, dt): Lauf-Zyklus, Sprung/Fall, Salto (Doppelsprung), Dash, Wandrutschen, Stampfer, Jubel,
// Stauchen & Strecken (s.squash als Feder), Blinzeln, Schal flattert mit dem Tempo.
import * as THREE from 'three/webgpu'
import { defineMat, fmesh, fmat } from '../foot/mats.js'

const MATS = {
  h_body: { color: 0x3d9bff, colors: { toon: 0x46a8ff, lowpoly: 0x5aa9e6 }, rough: 0.42, metal: 0, role: 'player' },
  h_bauch: { color: 0xe8f4ff, rough: 0.5, metal: 0, role: 'player' },
  h_schal: { color: 0xff3d4f, colors: { lowpoly: 0xee6c6c }, rough: 0.75, metal: 0, role: 'enemy' },
  h_schuh: { color: 0xffbf1f, colors: { lowpoly: 0xf2c14e }, rough: 0.4, metal: 0, role: 'player' },
  h_sohle: { color: 0xf4f1ea, rough: 0.8, metal: 0, role: 'crate' },
  h_auge: { color: 0xffffff, rough: 0.15, metal: 0, role: 'player', emissive: 0x303030, ei: 0.4 },
  h_pupille: { color: 0x0e1116, rough: 0.08, metal: 0, role: 'wheel' },
  h_wange: { color: 0xff7d9c, rough: 0.6, metal: 0, role: 'player' },
  h_mund: { color: 0x3b1720, rough: 0.6, metal: 0, role: 'wheel' },
  h_blatt: { color: 0x4fcf4a, colors: { lowpoly: 0x77b255 }, rough: 0.6, metal: 0, role: 'tree' },
  h_geist: { color: 0x7fd8ff, basic: true, additive: true, mul: 0.55 },
}
for (const [k, d] of Object.entries(MATS)) defineMat(k, d)

const sph = (r, ws = 20, hs = 14) => new THREE.SphereGeometry(r, ws, hs)

export function buildHero(style = 'toon', { ghost = false } = {}) {
  const M = key => ghost ? 'h_geist' : key
  const part = (geo, key, pos = [0, 0, 0], scale, rot) => {
    const m = fmesh(geo, M(key), style); m.position.set(...pos)
    if (scale) m.scale.set(...scale); if (rot) m.rotation.set(...rot)
    if (!ghost) m.castShadow = true; else { m.renderOrder = 3 }
    return m
  }
  const root = new THREE.Group(); root.name = ghost ? 'geist' : 'held'
  const sq = new THREE.Group(); root.add(sq)
  const tilt = new THREE.Group(); tilt.position.y = 0.7; sq.add(tilt)
  const core = new THREE.Group(); core.position.y = -0.7; tilt.add(core)
  // Körper: Bohne (Kapsel), Bauch, Wangen, Mund
  core.add(part(new THREE.CapsuleGeometry(0.42, 0.45, 10, 24), 'h_body', [0, 0.72, 0]))
  core.add(part(sph(0.3), 'h_bauch', [0, 0.58, 0.2], [1, 1.12, 0.62]))
  for (const s of [-1, 1]) core.add(part(sph(0.065, 12, 8), 'h_wange', [s * 0.25, 0.9, 0.33], [1, 0.62, 0.35], [0, s * 0.62, 0]))
  core.add(part(new THREE.TorusGeometry(0.055, 0.016, 6, 14, Math.PI), 'h_mund', [0, 0.895, 0.405], null, [0, 0, Math.PI]))
  // Augen (Gruppe zum Blinzeln)
  const eyes = new THREE.Group(); eyes.position.set(0, 1.03, 0); core.add(eyes)
  const pupils = []
  for (const s of [-1, 1]) {
    const e = new THREE.Group(); e.position.set(s * 0.15, 0, 0.355); e.rotation.y = s * 0.36; eyes.add(e)
    e.add(part(sph(0.105, 16, 12), 'h_auge', [0, 0, 0], [1, 1.28, 0.55]))
    const p = part(sph(0.058, 12, 10), 'h_pupille', [0, -0.012, 0.045], [1, 1.25, 0.5]); e.add(p); pupils.push(p)
    e.add(part(sph(0.02, 8, 6), 'h_auge', [0.022, 0.03, 0.075]))
  }
  // Schal: Ring + flatternder Zipfel aus zwei Gliedern
  core.add(part(new THREE.TorusGeometry(0.425, 0.075, 10, 28), 'h_schal', [0, 0.82, 0], [1, 1, 0.9], [Math.PI / 2, 0, 0]))
  const tail1 = new THREE.Group(); tail1.position.set(0.12, 0.82, -0.42); core.add(tail1)
  tail1.add(part(new THREE.BoxGeometry(0.17, 0.045, 0.3), 'h_schal', [0, 0, -0.14]))
  const tail2 = new THREE.Group(); tail2.position.set(0, 0, -0.28); tail1.add(tail2)
  tail2.add(part(new THREE.BoxGeometry(0.15, 0.04, 0.26), 'h_schal', [0, 0, -0.12]))
  // Spross auf dem Kopf
  const sprout = new THREE.Group(); sprout.position.set(0, 1.34, -0.02); core.add(sprout)
  sprout.add(part(new THREE.CylinderGeometry(0.018, 0.022, 0.14, 6), 'h_blatt', [0, 0.06, 0]))
  for (const s of [-1, 1]) sprout.add(part(sph(0.1, 12, 8), 'h_blatt', [s * 0.085, 0.14, 0], [1, 0.22, 0.5], [0, 0, s * 0.45]))
  // Arme (Schulter-Gelenk) + Füße (Hüft-Gelenk)
  const arms = [], feet = []
  for (const s of [-1, 1]) {
    const a = new THREE.Group(); a.position.set(s * 0.4, 0.74, 0); core.add(a)
    a.add(part(new THREE.CapsuleGeometry(0.07, 0.16, 4, 10), 'h_body', [s * 0.05, -0.13, 0], null, [0, 0, s * 0.35]))
    a.add(part(sph(0.095, 12, 10), 'h_bauch', [s * 0.1, -0.26, 0]))
    arms.push(a)
    const f = new THREE.Group(); f.position.set(s * 0.17, 0.12, 0); core.add(f)
    f.add(part(sph(0.13, 16, 10), 'h_schuh', [0, -0.02, 0.05], [1, 0.78, 1.5]))
    f.add(part(new THREE.CylinderGeometry(0.12, 0.13, 0.05, 14), 'h_sohle', [0, -0.1, 0.05], [1, 1, 1.5]))
    feet.push(f)
  }
  root.userData.hero = { sq, tilt, core, eyes, pupils, arms, feet, tail1, tail2, sprout, phase: 0, blinkT: 2, blink: 0, spring: 1, springV: 0, flip: 0, spin: 0, t: 0, ghost }
  return root
}

const lerp = (a, b, t) => a + (b - a) * t
const damp = (a, b, k, dt) => lerp(a, b, 1 - Math.exp(-k * dt))

// s: { speed (waagrecht m/s), maxSpeed, grounded, vy, flip (0..1 Salto-Fortschritt, -1 = keiner), dash (0..1), wall (bool), wallSide,
//      pound (0 = nein, 1 = Ausholen, 2 = Fallen), happy (Jubel 0..1), squash (Stoß: + = strecken, − = stauchen) }
export function animateHero(root, s, dt) {
  const H = root.userData.hero; if (!H) return
  H.t += dt
  // Feder fürs Stauchen/Strecken
  if (s.squash) { H.springV += s.squash * 9; s.squash = 0 }
  H.springV += (-(H.spring - 1) * 260 - H.springV * 15) * dt; H.spring += H.springV * dt
  const k = Math.max(0.55, Math.min(1.6, H.spring))
  const run = s.grounded ? Math.min(1, s.speed / Math.max(1, s.maxSpeed)) : 0
  H.phase += dt * (s.grounded ? 3.2 + s.speed * 1.45 : 0)
  const ph = H.phase
  // Grundhaltung
  let lean = 0, armX = [0, 0], armZ = [0.15, 0.15], footZ = [0, 0], footY = [0, 0], footRX = [0, 0], bob = 0, sx = 1, sy = 1, sz = 1, spinY = 0
  if (s.grounded) {
    const a = run
    lean = 0.2 * a
    for (let i = 0; i < 2; i++) {
      const p = ph + i * Math.PI
      footZ[i] = Math.sin(p) * 0.2 * a; footY[i] = Math.max(0, Math.cos(p)) * 0.12 * a; footRX[i] = -Math.cos(p) * 0.5 * a
      armX[i] = -Math.sin(p) * 1.1 * a; armZ[i] = 0.15 + 0.2 * a
    }
    bob = Math.abs(Math.sin(ph)) * 0.06 * a + Math.sin(H.t * 2.2) * 0.012 * (1 - a)
    if (a < 0.1) { armZ[0] = armZ[1] = 0.12 + Math.sin(H.t * 2.2) * 0.04 }
  } else {
    const up = s.vy > 0
    armZ[0] = armZ[1] = up ? 1.9 : 2.5 + Math.sin(H.t * 22) * 0.25 // hoch und zappeln beim Fallen
    armX[0] = armX[1] = up ? -0.3 : 0.2
    footZ[0] = 0.12; footZ[1] = -0.14; footY[0] = 0.12; footY[1] = 0.02; footRX[0] = -0.4; footRX[1] = 0.5
    lean = up ? -0.08 : 0.1
  }
  if (s.skid && s.grounded) { lean = -0.38; armZ[0] = armZ[1] = 1.35; armX[0] = armX[1] = -0.5; footZ[0] = 0.26; footZ[1] = 0.12; footY[0] = footY[1] = 0; footRX[0] = footRX[1] = -0.5; bob = 0 } // Rutschbremse: zurücklehnen, Arme raus
  if (s.wall) { armZ[s.wallSide > 0 ? 1 : 0] = 2.2; lean = -0.15 }
  if (s.dash > 0) { lean = 0.55; armZ[0] = armZ[1] = 0.6; armX[0] = armX[1] = 1.2; sz = 1.25; sx = sy = 0.88 }
  if (s.pound === 1) { spinY = H.t * 30; armZ[0] = armZ[1] = 0.1; footY[0] = footY[1] = 0.2; sx = sy = sz = 0.92 }
  if (s.pound === 2) { armZ[0] = armZ[1] = 2.8; lean = 0; sy = 1.18; sx = sz = 0.9 }
  if (s.happy > 0) { armZ[0] = armZ[1] = 2.6 + Math.sin(H.t * 14) * 0.3; armX[0] = armX[1] = -0.2; spinY = s.happy * Math.PI * 2 }
  // Salto (Doppelsprung)
  const flip = s.flip >= 0 ? s.flip : 0
  H.tilt.rotation.x = damp(H.tilt.rotation.x, lean, 14, dt)
  H.flip = flip
  H.tilt.rotation.z = s.wall ? s.wallSide * 0.12 : damp(H.tilt.rotation.z, 0, 10, dt)
  H.core.rotation.x = flip * Math.PI * 2
  H.core.rotation.y = spinY
  // Stauchen/Strecken: Volumen bleibt ungefähr
  const sqY = k * sy, sqXZ = 1 / Math.sqrt(k)
  H.sq.scale.set(sqXZ * sx, sqY, sqXZ * sz)
  H.sq.position.y = bob
  for (let i = 0; i < 2; i++) {
    const sd = i === 0 ? -1 : 1, a = H.arms[i], f = H.feet[i]
    a.rotation.x = damp(a.rotation.x, armX[i], 16, dt); a.rotation.z = damp(a.rotation.z, sd * armZ[i], 16, dt)
    f.position.z = damp(f.position.z, footZ[i], 20, dt); f.position.y = damp(f.position.y, 0.12 + footY[i], 20, dt); f.rotation.x = damp(f.rotation.x, footRX[i], 16, dt)
  }
  // Schal: hebt sich mit dem Tempo, flattert
  const wind = Math.min(1, (s.speed + Math.max(0, -s.vy) * 0.6) / 10)
  H.tail1.rotation.x = damp(H.tail1.rotation.x, -0.95 + wind * 0.85 + Math.sin(H.t * 15) * 0.12 * wind + (s.vy > 2 ? -0.4 : 0), 10, dt)
  H.tail2.rotation.x = damp(H.tail2.rotation.x, wind * 0.2 + Math.sin(H.t * 15 - 1.2) * 0.25 * wind, 10, dt)
  H.tail1.rotation.y = Math.sin(H.t * 7) * 0.12 * wind
  // Spross wippt
  H.sprout.rotation.x = damp(H.sprout.rotation.x, -s.vy * 0.025 + Math.sin(H.t * 3) * 0.06 + lean * -0.6, 8, dt)
  H.sprout.rotation.z = Math.sin(H.t * 2.3) * 0.08
  // Blinzeln
  H.blinkT -= dt
  if (H.blinkT <= 0) { H.blink = 0.13; H.blinkT = 1.8 + ((H.t * 7.13) % 2.6) }
  H.blink = Math.max(0, H.blink - dt)
  H.eyes.scale.y = H.blink > 0 ? 0.12 : (s.pound === 2 ? 0.7 : 1)
}

export function heroMaterialKeys() { return Object.keys(MATS) }
export { fmat }
