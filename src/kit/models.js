// Prozedurale Platzhalter-Modelle mit festen Verträgen (Meter, +Y oben, vorne +Z, Rad-Sockel).
// Später ersetzt durch Katalog-.glb (Blender/Kenney/Quaternius) mit denselben Sockelnamen.
import * as THREE from 'three/webgpu'
import { CAR_DIMS } from './physics.js'

function mesh(geo, role, opts) {
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = role
  if (opts) m.userData.matOpts = opts
  return m
}

function bevelBox(w, h, l, r = 0.12) {
  const s = new THREE.Shape(), x = w / 2, y = h / 2
  s.moveTo(-x + r, -y); s.lineTo(x - r, -y); s.quadraticCurveTo(x, -y, x, -y + r); s.lineTo(x, y - r)
  s.quadraticCurveTo(x, y, x - r, y); s.lineTo(-x + r, y); s.quadraticCurveTo(-x, y, -x, y - r); s.lineTo(-x, -y + r); s.quadraticCurveTo(-x, -y, -x + r, -y)
  const g = new THREE.ExtrudeGeometry(s, { depth: l, bevelEnabled: true, bevelSize: 0.06, bevelThickness: 0.06, bevelSegments: 2, curveSegments: 4 })
  g.translate(0, 0, -l / 2)
  return g
}

// Rollen: 'muscle' (Spieler), 'pickup', 'buggy', 'boss'
export function buildCar(kind = 'muscle', role = 'player', d = CAR_DIMS) {
  const g = new THREE.Group(); g.name = kind
  const body = mesh(bevelBox(d.w, d.h * 0.7, d.l - 0.2), role); body.position.y = 0.05; g.add(body)
  if (kind === 'pickup' || kind === 'boss') {
    const cab = mesh(bevelBox(d.w * 0.92, 0.6, 1.5, 0.1), role); cab.position.set(0, 0.55, 0.55); g.add(cab)
    const win = mesh(new THREE.BoxGeometry(d.w * 0.86, 0.38, 0.05), 'glass'); win.position.set(0, 0.6, 1.33); g.add(win)
    const bed = mesh(new THREE.BoxGeometry(d.w * 0.9, 0.3, 1.5), 'metal'); bed.position.set(0, 0.35, -1.05); g.add(bed)
    if (kind === 'boss') { const plow = mesh(new THREE.BoxGeometry(d.w * 1.15, 0.6, 0.25), 'metal'); plow.position.set(0, 0.0, d.l / 2 + 0.15); plow.rotation.x = -0.3; g.add(plow) }
  } else if (kind === 'buggy') {
    const cage = mesh(new THREE.BoxGeometry(d.w * 0.8, 0.08, 1.6), 'metal'); cage.position.set(0, 0.95, -0.1); g.add(cage)
    for (const sx of [-1, 1]) for (const sz of [-1, 1]) { const p = mesh(new THREE.CylinderGeometry(0.05, 0.05, 0.75), 'metal'); p.position.set(sx * d.w * 0.38, 0.6, -0.1 + sz * 0.75); g.add(p) }
  } else {
    const cab = mesh(bevelBox(d.w * 0.85, 0.5, 1.8, 0.15), 'glass'); cab.position.set(0, 0.5, -0.2); g.add(cab)
    const roof = mesh(new THREE.BoxGeometry(d.w * 0.8, 0.08, 1.3), role); roof.position.set(0, 0.78, -0.3); g.add(roof)
    const stripe = mesh(new THREE.BoxGeometry(0.35, 0.02, d.l - 0.3), 'wheel'); stripe.position.set(0, d.h * 0.35 + 0.08, 0); g.add(stripe)
    const spoiler = mesh(new THREE.BoxGeometry(d.w * 0.9, 0.06, 0.35), role); spoiler.position.set(0, 0.62, -d.l / 2 + 0.25); g.add(spoiler)
  }
  // Scheinwerfer
  for (const sx of [-1, 1]) { const l = mesh(new THREE.BoxGeometry(0.35, 0.14, 0.05), 'glass', { emissive: 0xfff3c4, emissiveIntensity: 1.5 }); l.position.set(sx * 0.6, 0.1, d.l / 2 - 0.05); g.add(l) }
  // Räder mit Sockelnamen
  const wheels = []
  const names = ['wheel_FL', 'wheel_FR', 'wheel_RL', 'wheel_RR'], pos = [[-1, 1], [1, 1], [-1, -1], [1, -1]]
  for (let i = 0; i < 4; i++) {
    const w = new THREE.Group(); w.name = names[i]
    const tire = mesh(new THREE.CylinderGeometry(d.wheelR, d.wheelR, 0.32, 14), 'wheel'); tire.rotation.z = Math.PI / 2; w.add(tire)
    const rim = mesh(new THREE.CylinderGeometry(d.wheelR * 0.55, d.wheelR * 0.55, 0.34, 8), 'metal'); rim.rotation.z = Math.PI / 2; w.add(rim)
    w.position.set(pos[i][0] * d.wheelX, d.wheelY, pos[i][1] * d.wheelZ)
    g.add(w); wheels.push(w)
  }
  // Waffen-Sockel
  const roofMount = new THREE.Object3D(); roofMount.name = 'roof_mount'; roofMount.position.set(0, kind === 'muscle' ? 0.85 : 1.0, 0.2); g.add(roofMount)
  g.userData.wheels = wheels
  return g
}

export function buildRoofGun(role = 'metal') {
  const g = new THREE.Group(); g.name = 'weapon/roof-mg'
  const base = mesh(new THREE.CylinderGeometry(0.22, 0.28, 0.18, 10), 'metal'); g.add(base)
  const box = mesh(new THREE.BoxGeometry(0.32, 0.24, 0.6), role); box.position.set(0, 0.2, 0.05); g.add(box)
  const barrel = mesh(new THREE.CylinderGeometry(0.05, 0.06, 0.9, 8), 'wheel'); barrel.rotation.x = Math.PI / 2; barrel.position.set(0, 0.22, 0.75); g.add(barrel)
  const muzzle = new THREE.Object3D(); muzzle.name = 'muzzle'; muzzle.position.set(0, 0.22, 1.25); g.add(muzzle)
  return g
}

export function buildBarrel() {
  const g = new THREE.Group()
  const b = mesh(new THREE.CylinderGeometry(0.45, 0.45, 1.1, 14), 'barrel'); g.add(b)
  for (const y of [-0.3, 0.3]) { const r = mesh(new THREE.TorusGeometry(0.46, 0.035, 6, 18), 'metal'); r.rotation.x = Math.PI / 2; r.position.y = y; g.add(r) }
  const sign = mesh(new THREE.BoxGeometry(0.3, 0.3, 0.02), 'glass', { color: 0xffd60a, emissive: 0xffb703, emissiveIntensity: 0.4 }); sign.position.set(0, 0, 0.46); g.add(sign)
  return g
}

export function buildCrate(s = 1.2) {
  const g = new THREE.Group()
  g.add(mesh(new THREE.BoxGeometry(s, s, s), 'crate'))
  for (const ax of ['x', 'z']) { const p = mesh(new THREE.BoxGeometry(ax === 'x' ? s * 1.02 : 0.12, s * 1.02, ax === 'z' ? s * 1.02 : 0.12), 'trunk'); g.add(p) }
  return g
}

export function buildRamp(w = 6, l = 8, h = 2) {
  const s = new THREE.Shape(); s.moveTo(0, 0); s.lineTo(l, 0); s.lineTo(l, h); s.lineTo(0, 0)
  const geo = new THREE.ExtrudeGeometry(s, { depth: w, bevelEnabled: false }); geo.translate(-l / 2, 0, -w / 2); geo.rotateY(Math.PI / 2)
  const m = mesh(geo, 'ramp'); const g = new THREE.Group(); g.add(m); return g
}

export function buildRock(seed = 1, s = 2) {
  const geo = new THREE.IcosahedronGeometry(s, 0); const p = geo.attributes.position
  let k = seed * 9301
  for (let i = 0; i < p.count; i++) { k = (k * 16807) % 2147483647; const f = 0.75 + (k / 2147483647) * 0.5; p.setXYZ(i, p.getX(i) * f, p.getY(i) * f * 0.7, p.getZ(i) * f) }
  geo.computeVertexNormals()
  const g = new THREE.Group(); g.add(mesh(geo, 'rock')); return g
}

export function buildTree(s = 1) {
  const g = new THREE.Group()
  const t = mesh(new THREE.CylinderGeometry(0.2 * s, 0.3 * s, 2 * s, 7), 'trunk'); t.position.y = s; g.add(t)
  const c = mesh(new THREE.ConeGeometry(1.4 * s, 3.2 * s, 8), 'tree'); c.position.y = 3.2 * s; g.add(c)
  const c2 = mesh(new THREE.ConeGeometry(1.0 * s, 2.4 * s, 8), 'tree'); c2.position.y = 4.4 * s; g.add(c2)
  return g
}

export function buildPickup(kind) {
  const g = new THREE.Group()
  const color = kind === 'health' ? 0x06d6a0 : 0xffd166
  const m = mesh(new THREE.OctahedronGeometry(0.55, 0), 'glass', { color, emissive: color, emissiveIntensity: 1.2 })
  g.add(m); g.userData.spin = m
  return g
}

// Katalog-Einträge des Prototyps (dieselben IDs bleiben, wenn echte .glb kommen).
export const CATALOG = [
  { id: 'vehicle/muscle-car', kind: 'Fahrzeug', tags: 'auto, schnell, spieler', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'vehicle/pickup', kind: 'Fahrzeug', tags: 'gegner, rammer', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'vehicle/buggy', kind: 'Fahrzeug', tags: 'gegner, schütze, wendig', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'vehicle/boss-truck', kind: 'Fahrzeug', tags: 'boss, panzerung, schild', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'weapon/roof-mg', kind: 'Waffe', tags: 'dach, schnellfeuer', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'weapon/rocket-pod', kind: 'Waffe', tags: 'rakete, splash', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'prop/barrel-explosive', kind: 'Requisite', tags: 'fass, explodiert', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'prop/crate', kind: 'Requisite', tags: 'kiste, schiebbar', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'prop/ramp', kind: 'Requisite', tags: 'rampe, sprung', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'nature/rock', kind: 'Natur', tags: 'fels, deckung', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'nature/pine', kind: 'Natur', tags: 'baum, deko', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'pickup/health', kind: 'Pickup', tags: 'leben', source: 'prozedural (Platzhalter)', license: 'MIT' },
  { id: 'pickup/ammo', kind: 'Pickup', tags: 'raketen', source: 'prozedural (Platzhalter)', license: 'MIT' },
]

// Tor/Checkpoint: zwei Pfosten + Banner oben (Durchfahrt in Mitte, Breite w, Höhe h). Für Rennen, Parcours.
export function buildGate(w = 12, h = 4.5) {
  const g = new THREE.Group()
  for (const x of [-w / 2, w / 2]) {
    const p = mesh(new THREE.CylinderGeometry(0.28, 0.34, h, 10), 'metal'); p.position.set(x, h / 2, 0); g.add(p)
    const f = mesh(new THREE.CylinderGeometry(0.6, 0.7, 0.3, 10), 'wall'); f.position.set(x, 0.15, 0); g.add(f)
  }
  const b = mesh(new THREE.BoxGeometry(w + 0.8, 1, 0.3), 'barrel'); b.position.set(0, h + 0.2, 0); g.add(b)
  const s = mesh(new THREE.BoxGeometry(w + 0.82, 0.16, 0.32), 'wheel'); s.position.set(0, h - 0.24, 0); g.add(s)
  g.userData.banner = b
  return g
}

// Fertige Teile für Hooks (g.build.*): eigene Objekte ohne Import, Material folgt dem Stil.
export const BUILD = { gate: buildGate, ramp: buildRamp, crate: buildCrate, barrel: buildBarrel, rock: buildRock, tree: buildTree, car: buildCar }
