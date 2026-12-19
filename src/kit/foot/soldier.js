// Prozeduraler Low-Poly-Soldat: ein SkinnedMesh (1 Draw-Call), starre Knochen, Vertex-Farben.
// Blickrichtung +Z, Füße auf y = 0. pose(s, st) stellt Gehen, Ducken, Zielen, Treffer und Umfallen.
import * as THREE from 'three/webgpu'
import { Parts, roundBox, cylZ } from './parts.js'
import { fmesh } from './mats.js'

// Knochen: [Name, Eltern-Index, Position relativ zum Eltern-Knochen]
const BONES = [
  ['root', -1, [0, 0, 0]], ['hips', 0, [0, 0.95, 0]], ['spine', 1, [0, 0.12, 0]], ['head', 2, [0, 0.42, 0]],
  ['armL', 2, [0.205, 0.33, 0]], ['foreL', 4, [0, -0.27, 0]], ['armR', 2, [-0.205, 0.33, 0]], ['foreR', 6, [0, -0.27, 0]],
  ['legL', 1, [0.1, -0.03, 0]], ['shinL', 8, [0, -0.44, 0]], ['legR', 1, [-0.1, -0.03, 0]], ['shinR', 10, [0, -0.44, 0]],
]
const B = Object.fromEntries(BONES.map(([n], i) => [n, i]))
// Tarnfarben je Trupp (Hose/Jacke, Weste, Helm)
export const SQUADS = {
  infected: { cloth: 0x493535, cloth2: 0x383731, vest: 0x33211e, helm: 0x575447, skin: 0x99a28a, boots: 0x20201f, gear: 0x84392c },
  wald: { cloth: 0x4f5a3a, cloth2: 0x3d4630, vest: 0x2f3626, helm: 0x3e4732, skin: 0xb98a6a, boots: 0x1e1b18, gear: 0x24261f },
  wueste: { cloth: 0x9c8560, cloth2: 0x846f4e, vest: 0x6d5c41, helm: 0x8a7655, skin: 0xa77a58, boots: 0x3a2e22, gear: 0x4a3f2e },
  // Stil-Uniformen (setSquad tauscht sie beim Stilwechsel): Comic-Schurken in Rot/Gelb, Neon-Trupp dunkel mit Leucht-Teilen
  comic: { cloth: 0xe0342f, cloth2: 0x2f3f7a, vest: 0x27305a, helm: 0xffc21a, skin: 0xffcfa6, boots: 0x1c1c28, gear: 0x46518c },
  neon: { cloth: 0x241a44, cloth2: 0x1a1434, vest: 0x3a1250, helm: 0xff2bd6, skin: 0x8a6a9a, boots: 0x0c0a16, gear: 0x00b8d8 },
  // Gegner-Arten (spawnEnemy({ typ })): Schwerer mit Panzerplatten und Visier, Stürmer mit rotem Halstuch-Ton
  schwer: { cloth: 0x33363a, cloth2: 0x2a2d30, vest: 0x16181a, helm: 0x1b1d20, skin: 0x22252a, boots: 0x101010, gear: 0x4a3326, platte: 0x24272b, zeichen: 0xc2571c },
  sturm: { cloth: 0x5d4a3c, cloth2: 0x3a3330, vest: 0x3a2320, helm: 0x3a2f2a, skin: 0xb88a6c, boots: 0x181412, gear: 0x7a2a20 },
  comic_schwer: { cloth: 0x5b2a86, cloth2: 0x3c1d5e, vest: 0x2a1445, helm: 0x3ad06a, skin: 0xffcfa6, boots: 0x1c1c28, gear: 0x7a4fb0, platte: 0x3ad06a, zeichen: 0xffd21f },
  neon_schwer: { cloth: 0x1c1030, cloth2: 0x140b24, vest: 0x40200a, helm: 0xff8a1a, skin: 0x8a6a9a, boots: 0x0c0a16, gear: 0xffb02e, platte: 0x5a2c08, zeichen: 0xffd45a },
  stadt: { cloth: 0x50555a, cloth2: 0x3c4045, vest: 0x26292c, helm: 0x2e3135, skin: 0xc09474, boots: 0x161616, gear: 0x1b1d1f },
}

function geometry(squad) {
  const c = SQUADS[squad] || SQUADS.stadt, p = new Parts()
  const add = (geo, bone, color, pos, rot, scale) => p.add(geo, 'soldier', pos, rot, { bone: B[bone], color, scale })
  const cap = (r, l, seg = 7) => new THREE.CapsuleGeometry(r, l, 3, seg)
  for (const s of [1, -1]) {
    const L = s > 0 ? 'L' : 'R', x = 0.1 * s
    add(roundBox(0.11, 0.08, 0.25, 0.03), 'shin' + L, c.boots, [x, 0.045, 0.035])
    add(cap(0.062, 0.3), 'shin' + L, c.cloth2, [x, 0.29, 0])
    add(roundBox(0.09, 0.09, 0.05, 0.02), 'shin' + L, c.gear, [x, 0.5, 0.06])
    add(cap(0.078, 0.28), 'leg' + L, c.cloth2, [x, 0.71, 0])
    add(roundBox(0.06, 0.1, 0.08, 0.02), 'leg' + L, c.gear, [x + 0.07 * s, 0.7, 0.02])
    add(cap(0.056, 0.17), 'arm' + L, c.cloth, [0.215 * s, 1.31, 0])
    add(cap(0.05, 0.18), 'fore' + L, c.cloth, [0.215 * s, 1.04, 0])
    add(new THREE.SphereGeometry(0.052, 8, 6), 'fore' + L, c.gear, [0.215 * s, 0.9, 0.0])
    add(roundBox(0.1, 0.06, 0.12, 0.03), 'spine', c.vest, [0.18 * s, 1.47, 0])
  }
  add(roundBox(0.34, 0.17, 0.21, 0.05), 'hips', c.cloth2, [0, 0.94, 0])
  add(roundBox(0.36, 0.05, 0.22, 0.02), 'hips', c.gear, [0, 1.02, 0])
  add(roundBox(0.32, 0.42, 0.2, 0.08), 'spine', c.cloth, [0, 1.25, 0])
  add(roundBox(0.37, 0.33, 0.26, 0.05), 'spine', c.vest, [0, 1.25, 0.01])
  for (const x of [-0.11, 0, 0.11]) add(roundBox(0.085, 0.11, 0.06, 0.015), 'spine', c.gear, [x, 1.17, 0.15])
  add(roundBox(0.27, 0.32, 0.13, 0.04), 'spine', c.gear, [0, 1.27, -0.19])
  add(new THREE.CylinderGeometry(0.052, 0.06, 0.1, 8), 'head', c.skin, [0, 1.52, 0])
  add(new THREE.SphereGeometry(0.105, 12, 9), 'head', c.skin, [0, 1.63, 0.01], [], [0.95, 1.08, 1])
  if (squad === 'infected') {
    for (const x of [-0.04, 0.04]) add(new THREE.SphereGeometry(0.018, 6, 4), 'head', 0xff952a, [x, 1.65, 0.105])
    add(roundBox(0.09, 0.065, 0.04, 0.01), 'head', 0x46140e, [0, 1.575, 0.09])
    return { geo: p.merged().base[0][0], muzzle: new THREE.Vector3() }
  }
  add(new THREE.SphereGeometry(0.135, 12, 8, 0, Math.PI * 2, 0, Math.PI * 0.55), 'head', c.helm, [0, 1.655, -0.005], [], [1, 0.95, 1.05])
  add(roundBox(0.25, 0.016, 0.06, 0.008), 'head', c.helm, [0, 1.66, 0.12])
  add(roundBox(0.17, 0.045, 0.04, 0.015), 'head', 0x111518, [0, 1.635, 0.1])
  if (c.platte != null) { // Schwerer: Brust- und Schulterplatten, Oberschenkel-Schutz, geschlossenes Visier, Rückenkasten
    add(roundBox(0.4, 0.34, 0.07, 0.03), 'spine', c.platte, [0, 1.3, 0.15]); add(roundBox(0.12, 0.05, 0.02, 0.008), 'spine', c.zeichen, [0.1, 1.41, 0.19])
    add(roundBox(0.36, 0.4, 0.16, 0.04), 'spine', c.platte, [0, 1.28, -0.22])
    for (const s of [1, -1]) {
      const L = s > 0 ? 'L' : 'R'
      add(roundBox(0.15, 0.13, 0.19, 0.04), 'arm' + L, c.platte, [0.245 * s, 1.4, 0]); add(roundBox(0.02, 0.06, 0.1, 0.008), 'arm' + L, c.zeichen, [0.322 * s, 1.4, 0])
      add(roundBox(0.13, 0.2, 0.06, 0.025), 'leg' + L, c.platte, [0.1 * s, 0.73, 0.075]); add(roundBox(0.11, 0.2, 0.05, 0.02), 'shin' + L, c.platte, [0.1 * s, 0.31, 0.065])
    }
    add(roundBox(0.2, 0.15, 0.05, 0.03), 'head', c.platte, [0, 1.6, 0.105]); add(roundBox(0.15, 0.028, 0.012, 0.005), 'head', c.zeichen, [0, 1.635, 0.134])
    add(new THREE.CylinderGeometry(0.1, 0.12, 0.09, 10), 'spine', c.platte, [0, 1.49, 0])
  }
  // Gewehr am Oberkörper (rechte Seite, zeigt nach vorne)
  const gx = -0.08, gy = 1.18, gz = 0.32
  add(roundBox(0.045, 0.06, 0.34, 0.01), 'spine', 0x23262a, [gx, gy, gz])
  add(cylZ(0.012, 0.012, 0.3), 'spine', 0x1a1c1e, [gx, gy + 0.012, gz + 0.3])
  add(roundBox(0.035, 0.1, 0.04, 0.008), 'spine', 0x1a1c1e, [gx, gy - 0.07, gz + 0.02], [0.25, 0, 0])
  add(roundBox(0.04, 0.08, 0.2, 0.01), 'spine', 0x23262a, [gx, gy - 0.01, gz - 0.25])
  return { geo: p.merged().base[0][0], muzzle: new THREE.Vector3(gx, gy + 0.012, gz + 0.46) }
}

const geoCache = new Map()
export function buildSoldier(style, squad = 'stadt') {
  if (!geoCache.has(squad)) geoCache.set(squad, geometry(squad))
  const { geo, muzzle } = geoCache.get(squad)
  const bones = BONES.map(([n, , pos]) => { const b = new THREE.Bone(); b.name = n; b.position.set(...pos); return b })
  BONES.forEach(([, parent], i) => { if (parent >= 0) bones[parent].add(bones[i]) })
  const mesh = fmesh(geo, 'soldier', style)
  const sk = new THREE.SkinnedMesh(geo, mesh.material); sk.userData.footMat = 'soldier'
  sk.add(bones[0]); sk.updateMatrixWorld(true)
  sk.bind(new THREE.Skeleton(bones))
  sk.castShadow = true; sk.receiveShadow = true; sk.frustumCulled = false
  const root = new THREE.Group(), fall = new THREE.Group(); fall.add(sk); root.add(fall)
  const mz = new THREE.Object3D(); mz.position.copy(muzzle).sub(new THREE.Vector3(0, 1.07, 0)); bones[B.spine].add(mz)
  // Mündungsfeuer (klein)
  root.userData = { infected: squad === 'infected', sk, fall, bones: Object.fromEntries(BONES.map(([n], i) => [n, bones[i]])), muzzle: mz }
  return root
}

// Uniform wechseln (gleiche Knochen, andere Vertex-Farben)
export function setSquad(root, squad = 'stadt') {
  if (!geoCache.has(squad)) geoCache.set(squad, geometry(squad))
  root.userData.sk.geometry = geoCache.get(squad).geo
}
const lerp = (a, b, t) => a + (b - a) * t
// st: { walk (0..1 Tempo), phase, crouch (0..1), aim (0..1), pitch, hitT, hitSide, dead (0..1), deadDir (±1), t }
export function pose(s, st) {
  const b = s.userData.bones, w = st.walk, ph = st.phase, cr = st.crouch, aim = st.aim
  const sw = Math.sin(ph) * w
  // Beine
  b.legL.rotation.set(-sw * 0.6 - cr * 1.25, 0, 0); b.legR.rotation.set(sw * 0.6 - cr * 1.25, 0, 0)
  b.shinL.rotation.set(Math.max(0, Math.sin(ph + 1.2)) * 0.9 * w + cr * 2.0, 0, 0)
  b.shinR.rotation.set(Math.max(0, Math.sin(ph + 1.2 + Math.PI)) * 0.9 * w + cr * 2.0, 0, 0)
  b.hips.position.y = 0.95 - cr * 0.4 - Math.abs(Math.sin(ph)) * 0.03 * w
  b.hips.rotation.set(cr * 0.15, Math.sin(ph) * 0.08 * w, 0)
  // Oberkörper: zielen (Neigung nach pitch), Treffer zuckt
  const hit = Math.max(0, st.hitT) * 3
  b.spine.rotation.set(-st.pitch * aim + cr * 0.12 + hit * 0.25 - 0.08 * (1 - aim), Math.sin(ph) * 0.05 * w + hit * 0.3 * st.hitSide, 0)
  b.head.rotation.set(0.05, 0, 0)
  // Arme halten das Gewehr (aim = 1) oder hängen locker (0)
  b.armR.rotation.set(lerp(sw * 0.4 + 0.1, -1.05, aim), lerp(0, 0.25, aim), lerp(-0.05, -0.1, aim))
  b.foreR.rotation.set(lerp(-0.3, -0.75, aim), 0, 0)
  b.armL.rotation.set(lerp(-sw * 0.4 + 0.1, -1.25, aim), lerp(0, -0.55, aim), lerp(0.05, 0.25, aim))
  b.foreL.rotation.set(lerp(-0.3, -0.55, aim), 0, 0)
  // Umfallen: ganzer Körper kippt zur Seite/hinten, Knie knicken, Arme fliegen
  if (s.userData.infected) {
    b.head.rotation.z = 0.24 + sw * 0.09
    b.spine.rotation.x += 0.28
    b.armR.rotation.x = -1.32 + sw * 0.25 - (st.swipe || 0) * 2
    b.armL.rotation.x = -1.18 - sw * 0.35
    b.foreR.rotation.x = b.foreL.rotation.x = -0.32
  }
  const d = st.dead
  if (d > 0) {
    const e = d < 1 ? 1 - Math.pow(1 - d, 3) : 1
    const bounce = d > 0.75 && d < 1 ? Math.sin((d - 0.75) * 4 * Math.PI) * 0.06 : 0
    s.userData.fall.rotation.set(-e * 1.5 * st.deadDir + bounce, 0, e * 0.25 * st.deadSide)
    b.legL.rotation.x += e * 0.5; b.shinL.rotation.x += e * 0.7
    b.armL.rotation.set(-e * 2.4, 0, e * 0.8); b.armR.rotation.set(-e * 2.0, 0, -e * 0.9)
    b.head.rotation.x = e * 0.4 * st.deadDir
    b.hips.position.y = lerp(b.hips.position.y, 0.2, e * 0.75)
  } else s.userData.fall.rotation.set(0, 0, 0)
}
