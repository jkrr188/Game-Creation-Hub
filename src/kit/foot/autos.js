// Autos aus dem Bau-Kit: Treffer sammeln → qualmen → brennen → explodieren (Kettenreaktion möglich); das Wrack bleibt als Deckung.
import * as THREE from 'three/webgpu'
import { CAR } from './data.js'

export function createAutos(S) {
  const { fx, g, coverPts, cars, rnd, call } = S
  // Autos: Treffer sammeln → qualmen → brennen → explodieren (Kettenreaktion möglich); das Wrack bleibt als Deckung stehen
  function damageCar(a, n, fast = false) {
    if (!a || n <= 0 || a.state === 'brennt' || a.state === 'wrack') return
    a.hp -= n
    if (a.hp > 0) return
    a.state = 'brennt'; a.t = fast ? 0.35 + rnd() * 0.5 : 2.2
    for (const c of coverPts) if (Math.hypot(c.x - a.x, c.z - a.z) < 4.2) { // wer dort hockt, rennt weg
      c.blockT = g.time + a.t + 2.5
      if (c.used?.alive) { const e = c.used; c.used = null; e.cover = null; e.state = 'combat'; e.decideT = 0 }
    }
  }
  function blowCar(a) {
    a.state = 'wrack'; a.t = 12
    S.bau.city.autoFarbe?.(a, 0x12100f)
    const p = new THREE.Vector3(a.x, 0.9, a.z)
    S.waffen.explode(p, { id: 'auto', dmg: CAR.dmg, splash: CAR.splash }, a)
    fx.spawn(p, { n: 10, color: 0x26221f, speed: 7, size: 0.22, life: 1.6, up: 6, glow: false })
    call('car', a)
  }
  function stepCars(dt) {
    const pl = S.pl
    for (const a of cars) {
      if (a.state === 'heil' && a.hp > CAR.hp * 0.5 || a.state === 'wrack' && a.t <= 0) continue
      if (a.state !== 'heil') { a.t -= dt; if (a.state === 'brennt' && a.t <= 0) { blowCar(a); continue } }
      if ((a.fxT -= dt) > 0) continue
      const weg = Math.hypot(a.x - pl.pos.x, a.z - pl.pos.z) // weit weg genügt weniger Rauch (jede Schwade ist ein eigener Draw-Call)
      a.fxT = (a.state === 'heil' ? 0.22 : 0.1) * (weg > 45 ? 2.5 : weg > 25 ? 1.5 : 1)
      const q = a.l * 0.36, p = { x: a.x + Math.sin(a.yaw) * q + (rnd() - 0.5) * 0.8, y: 1, z: a.z + Math.cos(a.yaw) * q + (rnd() - 0.5) * 0.8 }
      if (a.state === 'wrack') { p.x = a.x + (rnd() - 0.5) * 1.6; p.z = a.z + (rnd() - 0.5) * 1.6; p.y = 1.3 }
      fx.spawn(p, { n: 1, color: a.state === 'heil' ? 0x8a8782 : 0x24211f, speed: 0.4, size: a.state === 'heil' ? 0.3 : 0.55, life: 1.5, up: 0.9, glow: false, gravity: -1.2, soft: true, grow: 3 })
      if (a.state !== 'heil') {
        fx.spawn(p, { n: 2, color: rnd() < 0.5 ? 0xff7b1a : 0xffb02e, speed: 0.6, size: 0.1, life: 0.5, up: 1.6, gravity: -1 })
        fx.spawn(p, { n: 1, color: 0xff7a1e, hell: 2.6, speed: 0.4, size: 0.55, life: 0.45, up: 1.2, glow: false, gravity: -1.5, soft: true, grow: 1 })
        if (S.quality() !== 'low' && weg < 45) fx.flash({ x: p.x, y: 1.7, z: p.z }, 0xff7a24, 22 + rnd() * 16, 0.28, 13, true) // Feuerschein flackert über die Straße
      }
    }
  }
  // Sofort hochjagen (Einsatz-Skripte: g.sprenge(auto)); ein Wrack bleibt ein Wrack
  function sprenge(a) { if (a && a.state !== 'wrack') blowCar(a) }
  return { damageCar, blowCar, stepCars, sprenge }
}
