// Motocross-Motorrad + Fahrer (prozedural). Fahrer mit Gelenken: Hände bleiben am Lenker, Füße auf den Rasten
// (2-Knochen-IK), Körper steht/sitzt/legt sich in die Kurve, Bein raus in engen Kurven und nach harten Landungen.
// Gleiche Funktion für Spieler und KI-Gegner (andere Farben + Startnummer). Statische Teile werden je Material
// zu einem Mesh verschmolzen (wenige Draw-Calls), Materialien folgen dem Stil über userData.role.
import {shell as loft} from './gear.js'
import {RoundedBoxGeometry} from 'three/addons/geometries/RoundedBoxGeometry.js'
import * as THREE from 'three/webgpu'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'

export function textTex(w, h, draw) {
  const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h)
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t
}
export function mesh(geo, color, pos, rot, role = 'metal') {
  const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial())
  m.userData.role = role; if (color != null) m.userData.matOpts = { color }
  if (role === 'player' && color != null) m.userData.matOpts.metalness = 0 // glänzender Kunststoff statt Metalliclack
  if (pos) m.position.set(...pos); if (rot) m.rotation.set(...rot)
  return m
}
export const box = (w, h, l, color, pos, rot, role) => mesh(new THREE.BoxGeometry(w, h, l), color, pos, rot, role)
const Y = new THREE.Vector3(0, 1, 0)
const hex = c => '#' + new THREE.Color(c).getHexString()

// Direkte Mesh-Kinder einer Gruppe je (Rolle, Bild, Glanz) zu einem Mesh verschmelzen; die Farbe wandert in
// Vertex-Farben (ein Draw-Call für alle Teile gleicher Rolle). Gruppen/Instanzen bleiben eigene Objekte.
// one = true: alle Rollen ohne Bild/Glas in ein Mesh (Rolle 'crate'), z. B. für Fahrer-Glieder
export function mergeStatic(group, one = false) {
  const by = new Map(), keep = [], col = new THREE.Color()
  for (const c of [...group.children]) {
    if (!c.isMesh || c.isInstancedMesh || !c.userData.role || c.userData.noMerge || c.children.length) continue
    const o = c.userData.matOpts || {}, solo = !one || o.map || c.userData.role === 'glass', k = [solo ? c.userData.role : '*', o.map?.uuid, solo ? o.metalness : ''].join('|')
    if (!by.has(k)) by.set(k, []); by.get(k).push(c)
  }
  for (const list of by.values()) {
    if (list.length < 2) continue
    const gs = list.map(m => {
      m.updateMatrix(); const g = (m.geometry.index ? m.geometry.toNonIndexed() : m.geometry.clone()).applyMatrix4(m.matrix)
      for (const a of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(a)) g.deleteAttribute(a)
      if (!g.attributes.uv) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2))
      col.set(m.userData.matOpts?.color ?? 0xffffff); const n = g.attributes.position.count, cs = new Float32Array(n * 3)
      for (let i = 0; i < n; i++) cs.set([col.r, col.g, col.b], i * 3)
      g.setAttribute('color', new THREE.BufferAttribute(cs, 3)); g.clearGroups(); return g
    })
    const geo = mergeGeometries(gs, false); if (!geo) continue
    const mixed = list.some(x => x.userData.role !== list[0].userData.role)
    const m = new THREE.Mesh(geo, new THREE.MeshBasicMaterial()); m.userData = { ...list[0].userData, ...(mixed ? { role: 'crate' } : {}), matOpts: { ...(list[0].userData.matOpts || {}), color: 0xffffff, vertexColors: true, ...(mixed ? { metalness: 0 } : {}) } }
    for (const x of list) { group.remove(x); x.geometry.dispose() }
    group.add(m); keep.push(m)
  }
  return keep
}

export const TEAMS = [
  { main: 0x184793, accent: 0xffbf22, pants: 0x18202d, helmet: 0xf6f2de }, // Spieler: Blau/Ocker
  { main: 0xd62828, accent: 0xf2f4f7, pants: 0x1d1f24, helmet: 0xd62828 },
  { main: 0x22a04b, accent: 0x16181d, pants: 0x16181d, helmet: 0x22a04b },
  { main: 0xff7b00, accent: 0x16181d, pants: 0xf2f4f7, helmet: 0xff7b00 },
  { main: 0xffc21a, accent: 0x1747c9, pants: 0x1747c9, helmet: 0xffc21a },
  { main: 0x7b2cbf, accent: 0xf2f4f7, pants: 0x2b2d42, helmet: 0xf2f4f7 },
]

export function buildBike({ team = TEAMS[0], number = 7, dash: withDash = true } = {}) {
  const bike = new THREE.Group(), bars = new THREE.Group(), rider = new THREE.Group(), detail = [] // detail: Kleinteile, die in der Ferne ausgeblendet werden
  const BLUE = team.main, NEON = team.accent, WHITE = 0xf2f4f7, BLACK = 0x16181d, STEEL = 0xb9c0c9, GOLD = 0xd9a520
  // Rohr zwischen zwei Punkten
  const rod = (a, b, r, color, role = 'metal', r2 = r) => {
    const A = new THREE.Vector3(...a), d = new THREE.Vector3(...b).sub(A), m = mesh(new THREE.CylinderGeometry(r2, r, d.length(), 10), color, null, null, role)
    m.position.copy(A).addScaledVector(d, 0.5); m.quaternion.setFromUnitVectors(Y, d.normalize()); return m
  }
  // Verkleidungsteil: Seitenansicht als [z, y]-Punkte, Breite w, um x versetzt
  const panel = (pts, w, color, x = 0, role = 'player') => {
    const s = new THREE.Shape(pts.map(p => new THREE.Vector2(...p)))
    const geo = new THREE.ExtrudeGeometry(s, { depth: w, bevelEnabled: true, bevelSize: 0.012, bevelThickness: 0.012, bevelSegments: 2 })
    return mesh(geo.translate(0, 0, -w / 2).rotateY(-Math.PI / 2), color, [x, 0, 0], null, role)
  }
  const wheel = (r, t) => {
    const g = new THREE.Group(), turned = geo => geo.rotateY(Math.PI / 2)
    g.add(mesh(turned(new THREE.TorusGeometry(r - t, t, 10, 32)), BLACK, null, null, 'wheel'), mesh(turned(new THREE.TorusGeometry(r - t * 2, 0.016, 8, 32)), BLACK, null, null, 'metal'),
      rod([-0.07, 0, 0], [0.07, 0, 0], 0.045, STEEL), mesh(turned(new THREE.TorusGeometry(0.1, 0.012, 6, 24)), STEEL, [0.08, 0, 0]))
    // Speichen und Stollen als je ein Instanz-Mesh
    const M = new THREE.Matrix4(), R = new THREE.Matrix4()
    const ring = (geo, n, y, color, role, xs) => { const m = new THREE.InstancedMesh(geo, new THREE.MeshBasicMaterial(), n); m.userData.role = role; m.userData.matOpts = { color }; for (let i = 0; i < n; i++) m.setMatrixAt(i, M.makeRotationX(i / n * Math.PI * 2).multiply(R.makeTranslation(xs[i % xs.length], y, 0))); g.add(m); detail.push(m) }
    ring(new THREE.BoxGeometry(0.007, r - t * 2, 0.007), 18, (r - t * 2) / 2, STEEL, 'metal', [-0.025, 0.025])
    ring(new THREE.BoxGeometry(0.045, 0.035, 0.04), 48, r, BLACK, 'wheel', [-0.045, 0, 0.045])
    mergeStatic(g)
    return g
  }
  const wf = wheel(0.35, 0.05), wr = wheel(0.34, 0.062); wr.position.set(0, 0.35, -0.7)
  bike.add(wr,
    // Motor mit Kühlrippen, Rahmen, Schwinge
    box(0.2, 0.22, 0.36, 0x3a3f47, [0, 0.46, 0.02]), rod([-0.14, 0.47, -0.02], [0.14, 0.47, -0.02], 0.1, 0x2a2e35),
    ...[0, 1, 2, 3, 4].map(i => box(0.2, 0.014, 0.2, STEEL, [0, 0.6 + i * 0.035, 0.08], [0.2, 0, 0])), box(0.15, 0.2, 0.15, 0x3a3f47, [0, 0.67, 0.08], [0.2, 0, 0]),
    rod([0, 1.02, 0.36], [0, 0.4, 0.27], 0.028, STEEL), rod([0, 1, 0.34], [0, 0.82, -0.3], 0.03, STEEL), rod([0, 0.84, -0.22], [0, 0.4, -0.22], 0.035, STEEL),
    rod([0, 0.85, -0.26], [0, 0.5, -0.38], 0.04, NEON, 'player'),
    ...[-0.1, 0.1].flatMap(x => [rod([x, 0.42, -0.2], [x, 0.35, -0.72], 0.028, STEEL), rod([x * 1.1, 0.34, -0.08], [x * 2.2, 0.34, -0.08], 0.02, STEEL)]),
    rod([0.1, 0.5, -0.04], [0.1, 0.41, -0.7], 0.009, GOLD), rod([0.1, 0.39, -0.04], [0.1, 0.29, -0.7], 0.009, GOLD),
    // Krümmer und Endtopf
    mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3([[0, 0.7, 0.16], [-0.06, 0.66, 0.3], [-0.14, 0.48, 0.22], [-0.16, 0.58, -0.1], [-0.15, 0.74, -0.38]].map(p => new THREE.Vector3(...p))), 28, 0.024, 8), 0xa9793f),
    rod([-0.15, 0.73, -0.36], [-0.15, 0.87, -0.82], 0.05, STEEL, 'metal', 0.058), rod([-0.15, 0.868, -0.81], [-0.15, 0.885, -0.86], 0.052, BLACK, 'wheel', 0.04),
    // Verkleidung: Tank, Kühler-Spoiler, Sitzbank, Seitenteile, Heck
    panel([[0.36, 1.02], [0.3, 0.86], [-0.1, 0.84], [-0.16, 0.96], [0.08, 1.06], [0.28, 1.07]], 0.2, BLUE), rod([0, 1.06, 0.2], [0, 1.1, 0.2], 0.035, BLACK),
    panel([[0.2, 1.05], [-0.15, 0.97], [-0.8, 0.99], [-0.84, 0.94], [-0.2, 0.87], [0.12, 0.96]], 0.15, BLACK, 0, 'crate'),
    ...[-0.13, 0.13].flatMap(x => [
      panel([[0.5, 1.0], [0.46, 0.84], [0.16, 0.6], [0.04, 0.68], [0.0, 0.9], [0.22, 1.02]], 0.035, BLUE, x), panel([[0.44, 0.93], [0.38, 0.83], [0.12, 0.68], [0.1, 0.75]], 0.045, NEON, x),
      panel([[-0.14, 0.9], [-0.2, 0.7], [-0.42, 0.66], [-0.66, 0.9], [-0.62, 0.95]], 0.025, WHITE, x * 0.85)]),
    panel([[-0.5, 0.93], [-0.8, 0.95], [-1.16, 1.05], [-1.17, 1.02], [-0.82, 0.9], [-0.5, 0.88]], 0.17, BLUE))

  bars.position.set(0, 0, 0.42); wf.position.set(0, 0.35, 0.33)
  for (const x of [-0.105, 0.105]) bars.add(rod([x, 0.35, 0.33], [x, 0.74, 0.17], 0.03, BLACK), rod([x, 0.7, 0.187], [x, 1.1, 0.02], 0.025, GOLD), panel([[0.34, 0.36], [0.4, 0.4], [0.24, 0.72], [0.19, 0.7]], 0.02, WHITE, x * 1.3))
  bars.add(wf, box(0.27, 0.035, 0.1, BLACK, [0, 1.07, 0.03]), box(0.26, 0.035, 0.1, BLACK, [0, 0.82, 0.14]),
    // Hoher Kotflügel und Startnummer-Tafel
    panel([[-0.12, 0.8], [0.1, 0.85], [0.4, 0.86], [0.68, 0.77], [0.69, 0.74], [0.4, 0.82], [0.1, 0.81], [-0.12, 0.76]], 0.17, BLUE), panel([[0.12, 0.865], [0.4, 0.875], [0.6, 0.815], [0.4, 0.865]], 0.05, NEON),
    panel([[0.13, 1.16], [0.19, 0.9], [0.17, 0.89], [0.1, 1.15]], 0.2, WHITE),
    // Lenker mit Strebe und Polster
    rod([-0.13, 1.1, 0.02], [0.13, 1.1, 0.02], 0.014, NEON, 'player'), rod([-0.2, 1.19, 0], [0.2, 1.19, 0], 0.011, STEEL), rod([-0.12, 1.195, 0], [0.12, 1.195, 0], 0.032, BLUE, 'crate'))
  for (const q of [-1, 1]) {
    bars.add(rod([q * 0.13, 1.1, 0.02], [q * 0.24, 1.2, 0], 0.014, NEON, 'player'), rod([q * 0.24, 1.2, 0], [q * 0.42, 1.21, -0.05], 0.013, NEON, 'player'), rod([q * 0.3, 1.205, -0.02], [q * 0.43, 1.212, -0.052], 0.02, BLACK, 'wheel'),
      rod([q * 0.27, 1.2, 0.03], [q * 0.41, 1.19, 0.05], 0.007, STEEL), rod([q * 0.25, 1.2, 0.02], [q * 0.08, 1.0, 0.1], 0.006, BLACK, 'wheel'))
  }
  // Handschützer, Startnummern, Bremsen, Kühler, Motorschutz
  const tube = (pts, r, color, role = 'player') => mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(p => new THREE.Vector3(...p))), 20, r, 8), color, null, null, role)
  const num = textTex(128, 128, c => { c.fillStyle = '#f2f4f7'; c.fillRect(0, 0, 128, 128); c.fillStyle = '#16181d'; c.font = 'italic 900 112px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(String(number), 62, 70, 120) })
  const plate = (w, h, pos, rot) => { const m = mesh(new THREE.PlaneGeometry(w, h), 0xffffff, pos, rot, 'player'); m.userData.matOpts.map = num; return m }
  bars.add(plate(0.17, 0.2, [0, 1.02, 0.187], [-0.23, 0, 0]), mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.008, 28).rotateZ(Math.PI / 2), STEEL, [-0.075, 0.35, 0.33]), box(0.04, 0.1, 0.07, NEON, [-0.085, 0.42, 0.24], null, 'player'))
  for (const q of [-1, 1]) {
    bars.add(tube([[q * 0.22, 1.2, 0.03], [q * 0.28, 1.2, 0.1], [q * 0.38, 1.2, 0.1], [q * 0.46, 1.21, 0.02], [q * 0.45, 1.212, -0.05]], 0.016, BLACK), tube([[q * 0.26, 1.23, 0.1], [q * 0.34, 1.235, 0.125], [q * 0.43, 1.23, 0.075]], 0.026, BLUE), tube([[q * 0.27, 1.19, 0.105], [q * 0.34, 1.19, 0.13], [q * 0.43, 1.19, 0.08]], 0.02, NEON))
    bike.add(plate(0.17, 0.15, [q * 0.139, 0.82, -0.43], [0, q * Math.PI / 2, 0]), box(0.07, 0.26, 0.12, 0x23272e, [q * 0.11, 0.78, 0.3], [-0.2, 0, 0]), ...[0, 1, 2, 3].map(i => box(0.075, 0.008, 0.125, STEEL, [q * 0.11, 0.69 + i * 0.055, 0.315 - i * 0.011], [-0.2, 0, 0])))
  }
  bike.add(panel([[0.33, 0.5], [0.28, 0.33], [-0.12, 0.28], [-0.14, 0.31], [0.24, 0.37], [0.3, 0.51]], 0.22, BLACK, 0, 'wheel'))
  // Digital-Tacho am Lenker (nur Spieler)
  let dash = () => { }
  if (withDash) {
    const dc = document.createElement('canvas'); dc.width = 192; dc.height = 96
    const dg = dc.getContext('2d'), dt = new THREE.CanvasTexture(dc); dt.colorSpace = THREE.SRGBColorSpace
    const screen = new THREE.Mesh(new THREE.PlaneGeometry(0.13, 0.065), new THREE.MeshBasicMaterial({ map: dt }))
    screen.position.set(0, 1.262, 0.045); screen.rotation.set(0.75, Math.PI, 0)
    bars.add(box(0.15, 0.085, 0.02, BLACK, [0, 1.253, 0.056], [0.75, 0, 0], 'wheel'), screen)
    let shown = -1
    dash = (kmh, gas) => {
      const key = kmh * 100 + Math.round(gas * 10); if (key === shown) return; shown = key
      dg.fillStyle = '#0b1220'; dg.fillRect(0, 0, 192, 96); dg.fillStyle = '#d8f21d'; dg.font = '900 62px sans-serif'; dg.textAlign = 'right'; dg.textBaseline = 'alphabetic'; dg.fillText(kmh, 132, 62)
      dg.font = '700 20px sans-serif'; dg.fillText('km/h', 186, 62); dg.fillStyle = gas > 0.95 ? '#ff4d2e' : '#37a7ff'; dg.fillRect(8, 76, 176 * gas, 12); dt.needsUpdate = true
    }
  }
  bike.add(bars)
  mergeStatic(bike); mergeStatic(bars)
  const R = buildRider(team, number)
  bike.add(R.rider)
  detail.push(...R.detail)
  let far = false
  // lod(true) = weit weg: Speichen, Stollen, Handschuhe, Stiefel aus (spart Draw-Calls bei vielen Fahrern)
  const lod = f => { if (f === far) return; far = f; for (const m of detail) m.visible = !f }
  return { bike, bars, rider: R.rider, wf, wr, dash, armsOnly: R.armsOnly, lod, pose: p => R.pose(p, bars) }
}

// ---------- Fahrer ----------
// Bike-Raum: +z vorne, +y oben. Rider-Gruppe = Becken (Drehpunkt Hüfte). Torso dreht um x (vorbeugen).
const SEAT = new THREE.Vector3(0, 1.0, -0.36), STAND = new THREE.Vector3(0, 1.17, -0.2)
const PEG = [new THREE.Vector3(-0.2, 0.43, -0.07), new THREE.Vector3(0.2, 0.43, -0.07)]
// Griffe des eingebauten Lenkers: Mitte + Stangenrichtung (nach +x). Eigene Modelle werden ausgemessen (race.js findGrips)
const GRIPS = Object.fromEntries([-1, 1].map(s => [s, { at: new THREE.Vector3(s * 0.355, 1.207, 0.386), axis: new THREE.Vector3(0.18, s * 0.01, s * -0.05).normalize() }]))
const WRIST = 0.085 // Abstand Handgelenk – Griffmitte
function helmetTex(team, number) {
  return textTex(256, 128, (c, w, h) => {
    c.fillStyle = hex(team.helmet); c.fillRect(0, 0, w, h)
    c.fillStyle = hex(team.accent); c.fillRect(0, 0, w, 22) // Scheitel
    for (const u of [0.25, 0.75]) { c.fillStyle = hex(team.main === team.helmet ? team.accent : team.main); c.fillRect(u * w - 14, 0, 28, h * 0.62); c.fillStyle = hex(team.accent); c.fillRect(u * w - 4, 0, 8, h * 0.62) }
    c.fillStyle = 'rgba(0,0,0,.18)'; c.fillRect(0, h * 0.62, w, 6)
    c.fillStyle = hex(team.main === team.helmet ? team.accent : team.main); c.font = 'italic 900 34px sans-serif'; c.textAlign = 'center'; c.fillText(String(number), w * 0.5, 56)
  })
}
function backTex(team, number) {
  return textTex(128, 128, (c, w, h) => {
    c.fillStyle = hex(team.main); c.fillRect(0, 0, w, h); c.fillStyle = hex(team.accent); c.fillRect(0, 0, w, 18)
    c.fillStyle = '#fff'; c.strokeStyle = '#111'; c.lineWidth = 6; c.font = 'italic 900 78px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.strokeText(String(number), 64, 74); c.fillText(String(number), 64, 74)
  })
}
function buildRider(team, number) {
  const rider = new THREE.Group(), torso = new THREE.Group(), head = new THREE.Group()
  const M = team.main, A = team.accent, P = team.pants, BLACK = 0x16181d, WHITE = 0xf2f4f7
  const sph = (r, c, pos, sc = [1, 1, 1], role = 'crate', seg = 14) => { const m = mesh(new THREE.SphereGeometry(r, seg, Math.round(seg * 0.75)), c, pos, null, role); m.scale.set(...sc); return m }
  const cyl = (r1, r2, h, c, pos, rot, role = 'crate', seg = 12) => mesh(new THREE.CylinderGeometry(r1, r2, h, seg), c, pos, rot, role)
  // Becken + Hose, Torso (Trikot mit Farbblöcken), Nackenschutz, Rückennummer
  rider.add(torso)
  torso.add(sph(0.16, P, [0, 0.03, -0.01], [1.15, 0.8, 1.05]),
    mesh(loft([[.032,.137,.102],[.14,.145,.11],[.23,.154,.119],[.37,.19,.127],[.445,.211,.119],[.49,.18,.1],[.535,.087,.078]]),M,[0,0,0],null,'crate'),
    (() => { const m = cyl(0.172, 0.17, 0.12, A, [0, 0.16, 0]); m.scale.set(1.08, 1, 0.76); return m })(),
    box(0.2, 0.14, 0.05, A, [0, 0.36, 0.1], null, 'crate'), box(0.17, 0.035, 0.05, WHITE, [0, 0.28, 0.105], null, 'crate'),
    sph(0.088, M, [-0.19, 0.45, 0]), sph(0.088, M, [0.19, 0.45, 0]),
    (() => { const m = mesh(new THREE.TorusGeometry(0.095, 0.04, 8, 18), BLACK, [0, 0.53, 0.01], [Math.PI / 2 - 0.25, 0, 0], 'wheel'); return m })())
  for (const s of [-1,1]) {
    torso.add(sph(.098,BLACK,[s*.18,.455,0],[1,.87,1.12]),sph(.093,A,[s*.19,.479,.008],[1,.76,1.07]))
    for(let i=0;i<3;i++)torso.add(box(.086,.015,.013,BLACK,[s*.123,.36-i*.034,.105],[0,s*.32,s*.21],'crate'))
  }
  torso.add(mesh(loft([[.06,.153,.107],[.105,.157,.112],[.13,.144,.108]]),BLACK,[0,0,0],null,'crate'))
  const back = mesh(new THREE.PlaneGeometry(0.22, 0.22), 0xffffff, [0, 0.31, -0.128], [0, Math.PI, 0], 'crate'); back.userData.matOpts.map = backTex(team, number); torso.add(back)
  // Kopf: Helm mit Kinnbügel, Schirm, Brille (Glas) + Band
  head.position.set(0, 0.6, 0.03); torso.add(head)
  const shell = sph(0.158, 0xffffff, [0, 0.05, 0], [0.92, 1, 1.12], 'player', 20); shell.userData.matOpts.map = helmetTex(team, number); shell.rotation.y = -Math.PI / 2
  head.add(shell, sph(0.095, team.helmet, [0, -0.05, 0.12], [1, 0.72, 1.35], 'player'),
    mesh(new RoundedBoxGeometry(.265,.021,.195,2,.009),BLACK,[0,.14,.164],[-.17,0,0],'player'),
    mesh(new RoundedBoxGeometry(.249,.017,.19,2,.008),A,[0,.151,.164],[-.17,0,0],'player'),
    mesh(loft([[-.113,.036,.048,.155],[-.092,.088,.092,.127],[-.048,.116,.095,.134],[-.013,.111,.084,.118]]),BLACK,[0,0,0],null,'crate'),
    mesh(new RoundedBoxGeometry(.25,.099,.063,3,.03),BLACK,[0,.045,.147],null,'wheel'),
    mesh(new RoundedBoxGeometry(.222,.074,.044,3,.021), 0xe9a957, [0, 0.035, 0.18], null, 'glass'),
    (() => { const m = mesh(new THREE.TorusGeometry(0.148, 0.014, 6, 28), A, [0, 0.035, 0], [Math.PI / 2, 0, 0], 'crate'); m.scale.set(0.95, 1.13, 1); return m })())
  for (const s of [-1,1]){
    head.add(box(.018,.014,.131,M,[s*.076,.165,.137],[-.17,s*.16,0],'crate'))
    head.add(cyl(.029,.029,.012,BLACK,[s*.144,.061,.033],[0,0,1.57]))
    for(let i=0;i<3;i++)head.add(box(.012,.036,.008,A,[s*(.014+i*.019),-.055,.228-i*.004],[.1,s*.16,-s*.25],'crate'))
  }
  mergeStatic(torso, true); mergeStatic(head, true)
  // Glieder: Gruppe je Segment, Geometrie entlang +y von 0 bis Länge
  const seg = (parts) => { const g = new THREE.Group(); g.add(...parts); mergeStatic(g, true); rider.add(g); return g }
  const limbs = []
  for (const s of [-1, 1]) {
    const upper = seg([mesh(loft([[0,.059,.059],[.062,.076,.073],[.147,.071,.067],[.22,.056,.055],[.28,.062,.059],[.3,.048,.05]],12),M,[0,0,0],null,'crate'),cyl(.068,.073,.035,BLACK,[0,.17,0]), sph(0.058, A, [0, 0.3, 0])])
    const fore = seg([mesh(loft([[0,.047,.05],[.075,.061,.057],[.16,.054,.047],[.27,.039,.037]],12),M,[0,0,0],null,'crate'),cyl(.055,.058,.032,WHITE,[0,.14,0]), cyl(0.05, 0.046, 0.06, A, [0, 0.25, 0])])
    // Handschuh als Faust um die Stange: Ursprung = Griffmitte, x = Stange, y = Handrücken, +z = Fingerseite, Handgelenk hinten
    const glove = new THREE.Group()
    const finger = (pts, r, c) => [mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(p => new THREE.Vector3(...p))), 12, r, 7), c, null, null, 'crate'), sph(r, c, pts[0], [1, 1, 1], 'crate', 8), sph(r, c, pts.at(-1), [1, 1, 1], 'crate', 8)]
    glove.add(mesh(new RoundedBoxGeometry(0.096, 0.034, 0.082, 3, 0.015), BLACK, [0, 0.037, -0.034], [0.06, 0, 0], 'crate'),
      mesh(new RoundedBoxGeometry(0.07, 0.012, 0.05, 2, 0.005), M, [0, 0.055, -0.038], [0.06, 0, 0], 'crate'),
      sph(0.038, BLACK, [0, 0.03, -0.078], [1, 0.9, 1]))
    for (let i = 0; i < 4; i++) {
      const x = (i - 1.5) * 0.023
      glove.add(...finger([[x, 0.041, 0.002], [x, 0.036, 0.028], [x, 0.011, 0.042], [x, -0.018, 0.036], [x, -0.034, 0.012], [x, -0.03, -0.012]], 0.0115, BLACK),
        mesh(new RoundedBoxGeometry(0.018, 0.01, 0.022, 2, 0.004), A, [x, 0.051, 0.012], [0.5, 0, 0], 'crate')) // Knöchelschutz
    }
    // Daumen innen: greift von hinten unter der Stange durch den Fingern entgegen
    glove.add(...finger([[-s * 0.036, 0.024, -0.05], [-s * 0.052, 0, -0.04], [-s * 0.057, -0.025, -0.022], [-s * 0.057, -0.035, 0.004], [-s * 0.053, -0.026, 0.026]], 0.0125, BLACK))
    mergeStatic(glove, true); rider.add(glove)
    limbs.push({ kind: 'arm', s, a: 0.3, b: 0.29, s1: upper, s2: fore, end: glove })
  }
  for (const s of [-1, 1]) {
    const thigh = seg([mesh(loft([[0,.082,.077],[.12,.093,.099],[.25,.084,.089],[.38,.074,.071],[.43,.072,.064]],12),P,[0,0,0],null,'crate'), sph(.078,BLACK,[0,.42,.019],[1,1.1,1]), cyl(0.084, 0.085, 0.12, M, [0, 0.33, 0])])
    const shin = seg([cyl(0.058, 0.07, 0.16, P, [0, 0.08, 0]), box(0.1, 0.16, 0.06, A, [0, 0.08, 0.05], null, 'crate'), cyl(0.07, 0.062, 0.26, WHITE, [0, 0.29, 0]), box(0.13, 0.025, 0.13, BLACK, [0, 0.2, 0], null, 'wheel'), box(0.13, 0.025, 0.13, BLACK, [0, 0.32, 0], null, 'wheel')])
    const foot = new THREE.Group(); foot.add(mesh(new RoundedBoxGeometry(.126,.112,.267,2,.044), WHITE, [0,-.015,.05],null,'crate'),box(.125,.03,.066,BLACK,[0,-.022,.161],null,'crate'), box(0.11, 0.03, 0.28, BLACK, [0, -0.07, 0.05], null, 'wheel')); mergeStatic(foot, true); rider.add(foot)
    limbs.push({ kind: 'leg', s, a: 0.44, b: 0.43, s1: thigh, s2: shin, end: foot })
  }
  const inv = new THREE.Matrix4(), tA = new THREE.Vector3(), tC = new THREE.Vector3(), u = new THREE.Vector3(), v = new THREE.Vector3(), kB = new THREE.Vector3(), pole = new THREE.Vector3(), d = new THREE.Vector3(), tmp = new THREE.Vector3()
  const place = (g, from, to) => { g.position.copy(from); d.subVectors(to, from); g.quaternion.setFromUnitVectors(Y, d.normalize()) }
  function solve(L, A0, C0, P0, stretch = 1) {
    const la = L.a * stretch, lb = L.b * stretch; L.s1.scale.y = L.s2.scale.y = stretch
    const dist = tC.subVectors(C0, A0).length(), dd = Math.min(Math.max(dist, Math.abs(la - lb) + 0.01), la + lb - 0.002)
    u.copy(tC).divideScalar(dist || 1); const cosA = (la * la + dd * dd - lb * lb) / (2 * la * dd), sinA = Math.sqrt(Math.max(0, 1 - cosA * cosA))
    v.copy(P0).addScaledVector(u, -P0.dot(u)).normalize()
    kB.copy(A0).addScaledVector(u, la * cosA).addScaledVector(v, la * sinA)
    tmp.copy(A0).addScaledVector(u, dd)
    place(L.s1, A0, kB); place(L.s2, kB, tmp); L.end.position.copy(tmp)
  }
  // p: { stand, pitch, lean, shift, dab, dabSide, legsOut, trick, side, crash, flail, t, steer }
  const gripB = new THREE.Vector3(), feetB = new THREE.Vector3(), hip = new THREE.Vector3(), sh = new THREE.Vector3(), shB = new THREE.Vector3()
  // Griff-Punkt im Motorrad-Raum (dreht mit dem Lenker)
  const gripAt = (s, bars, out, axis) => {
    const G = (bars?.userData.grips || GRIPS)[s], sa = bars?.userData.steer
    out.copy(G.at); axis?.copy(G.axis)
    if (bars) {
      const at = sa ? sa.at : bars.position, ax = sa ? sa.axis : Y
      out.sub(at).applyAxisAngle(ax, bars.rotation.y).add(at); axis?.applyAxisAngle(ax, bars.rotation.y)
    }
    return out
  }
  // Hand um die Stange legen: x folgt der Stange, das Handgelenk zeigt zum Ellbogen (begrenzt, damit es nicht abknickt).
  // Alles im Motorrad-Raum; schreibt handQ und gibt das Handgelenk in out zurück
  const hx = new THREE.Vector3(), hy = new THREE.Vector3(), hz = new THREE.Vector3(), up = new THREE.Vector3(), to = new THREE.Vector3(), basis = new THREE.Matrix4(), handQ = new THREE.Quaternion(), riderQ = new THREE.Quaternion(), FOLD = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), -Math.PI / 2)
  const holdBar = (grip, shoulder, out) => {
    hz.set(0, 0, -1).addScaledVector(hx, hx.z).normalize(); up.crossVectors(hx, hz) // nach hinten und nach oben, quer zur Stange
    to.subVectors(shoulder, grip)
    const a = Math.min(0.7, Math.max(-0.3, Math.atan2(to.dot(up), to.dot(hz)) - 0.3))
    hz.multiplyScalar(-Math.cos(a)).addScaledVector(up, -Math.sin(a)); hy.crossVectors(hz, hx)
    handQ.setFromRotationMatrix(basis.makeBasis(hx, hy, hz))
    return out.copy(grip).addScaledVector(hz, -WRIST).addScaledVector(hy, 0.03)
  }
  // Helmsicht: nur Arme und Handschuhe zeigen; die Schultern sitzen dann neben der Kamera statt vor ihr
  let arms = false
  const armsOnly = on => { if (on === arms) return; arms = on; torso.visible = !on; for (const L of limbs) if (L.kind === 'leg') L.s1.visible = L.s2.visible = L.end.visible = !on }
  function pose(p, bars) {
    const st = p.stand || 0, tr = p.trick || 0, wh = p.crash ? 0 : p.whip || 0 // whip: −1…1, + = Nase links
    if (!p.crash) {
      rider.position.lerpVectors(SEAT, STAND, st); rider.position.y += tr * 0.32 - (p.crouch || 0) * 0.12; rider.position.z -= tr * 0.25 + (p.weight || 0) * .16; rider.position.x = (p.shift || 0) + (p.side || 0) * tr * 0.3
      // Whip: das Motorrad liegt flach, der Körper richtet sich dagegen auf und dreht sich zur Landung
      rider.position.x -= wh * 0.05; rider.position.y -= Math.abs(wh) * 0.05
      rider.rotation.set(0, 0, (p.lean || 0) + wh * 0.36)
      torso.rotation.set(0.55 + st * 0.2 + (p.pitch || 0) + tr * 0.6 + (p.crouch || 0) * 0.3 + Math.abs(wh) * 0.1, -wh * 0.2, (p.side || 0) * tr * 0.25)
    } else torso.rotation.set(0.2 + Math.sin(p.t * 7) * 0.4, 0, Math.sin(p.t * 5) * 0.3)
    head.rotation.x = -torso.rotation.x * .78 + (p.lift || 0) * .59
    head.rotation.y = (p.look || 0)*.39 - wh * .5
    head.rotation.z = -(p.lean || 0)*.64 + wh * .45
    rider.updateMatrix(); torso.updateMatrix()
    // Hände bleiben am Lenker: sind die Arme zu kurz, rutscht der Körper so weit nach vorn, bis sie lang gestreckt reichen
    if (!p.crash && bars) for (let i = 0; i < 3; i++) {
      for (const s of [-1, 1]) {
        sh.set(s * 0.19, 0.45, 0).applyMatrix4(torso.matrix).applyMatrix4(rider.matrix)
        const len = gripAt(s, bars, gripB).sub(sh).length()
        if (len > 0.65) { gripB.multiplyScalar(0.7 * (1 - 0.65 / len)); rider.position.x += gripB.x; rider.position.y += gripB.y * 0.3; rider.position.z += gripB.z; rider.updateMatrix() }
      }
    }
    inv.copy(rider.matrix).invert()
    for (const L of limbs) {
      const s = L.s
      if (L.kind === 'arm') {
        const own = arms && !p.crash
        if (own) sh.set(s * 0.2 - wh * 0.1, 1.34, -0.34).applyMatrix4(inv); else sh.set(s * 0.19, 0.45, 0).applyMatrix4(torso.matrix)
        if (p.crash) { tC.set(s * (0.5 + Math.sin(p.t * 9 + s) * 0.15), 0.6 + Math.cos(p.t * 8 + s) * 0.35, 0.15); pole.set(s, -0.4, -0.4) }
        else {
          gripAt(s, bars, gripB, hx); holdBar(gripB, shB.copy(sh).applyMatrix4(rider.matrix), tC).applyMatrix4(inv); pole.set(s * 1, -0.35, -0.5)
        }
        // Fehlen ein paar Zentimeter, streckt sich der Arm minimal, damit zwischen Ärmel und Handschuh nie eine Lücke klafft
        solve(L, sh, tC, pole, p.crash ? 1 : Math.min(1.35, Math.max(own ? 1.2 : 1, sh.distanceTo(tC) / 0.58)))
        // Die Faust sitzt immer genau am Griff; beim Sturz hängt sie lose am Unterarm
        if (p.crash) { L.end.quaternion.copy(L.s2.quaternion).multiply(FOLD); L.end.position.add(to.set(0, WRIST, 0).applyQuaternion(L.s2.quaternion)) }
        else { L.end.position.copy(gripB).applyMatrix4(inv); L.end.quaternion.copy(riderQ.copy(rider.quaternion).invert()).multiply(handQ) }
      } else {
        hip.set(s * 0.1, -0.02, 0.02)
        if (p.crash) { tC.set(s * (0.35 + Math.sin(p.t * 6 + s) * 0.2), -0.75, 0.2 + Math.cos(p.t * 7 + s * 2) * 0.35); pole.set(0, 0, 1) }
        else {
          feetB.copy(PEG[s < 0 ? 0 : 1])
          const dab = p.dabSide === s ? p.dab || 0 : 0, out = p.legsOut || 0
          feetB.x += s * (dab * 0.32 + out * 0.3); feetB.z += dab * 0.42 + out * 0.08; feetB.y += dab * 0.06 + out * 0.12
          if (tr) {
            const nac = p.side ? (s === p.side ? 1 : 0) : 0 // Nac-Nac: ein Bein über den Sitz auf die andere Seite
            if (nac) feetB.lerp(tmp.set(-s * 0.42, 1.05, -0.35), tr)
            else feetB.lerp(tmp.set(s * 0.16, 1.25, -1.15), tr * (p.side ? 0.25 : 1)) // Superman: Beine nach hinten
          }
          tC.copy(feetB).applyMatrix4(inv); pole.set(s * 0.25, 0.1, 1)
        }
        solve(L, hip, tC, pole)
        if (p.crash) L.end.quaternion.copy(L.s2.quaternion); else L.end.quaternion.copy(rider.quaternion).invert()
      }
    }
  }
  pose({ stand: 0 }, null)
  const detail = limbs.map(L => L.end)
  return { rider, torso, head, pose, armsOnly, detail }
}
