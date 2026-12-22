// Die Funkinsel für alle Nachtflut-Missionen: Funkmast in der Mitte, drei Batterie-Schuppen im Kreis, Leuchtfeuer und
// Boot am Südufer, Bäume am Rand. Dazu die Wellen der Infizierten und der Abwehrimpuls des Masts.
// Maße kommen aus der laufenden Spec (g.spec.rules.radius, .trees, world.seed): Studio-Welten und Regler wirken mit.
//
//   baueInsel(g)                         → I = { sites: [{ x, z, cell }], mast, feuer, boot, welle, strom }
//   wellen(g, M, { erste, abstand, zusatz })   Wellen starten; abstand(I) → Sekunden bis zur nächsten (live gelesen)
//   strom(g, stufe)                      Relais am Mast leuchten; ab Stufe 1 schlägt der Abwehrimpuls zu
// Zustand je Spiel in einer WeakMap an g (Neustart = neues g).

const LAGE = new WeakMap()
export const MAST = { x: 0, y: 1.4, z: 0 }
export const FEUER = { x: 0, z: 29 }
export const BOOT = { x: 0, z: 33.5 }

export const insel = (g) => LAGE.get(g)

export function baueInsel(g) {
  const T = g.THREE,
    sp = g.spec,
    radius = sp.rules?.radius ?? 22,
    seed = sp.world?.seed ?? 7
  const I = { sites: [], welle: 0, strom: 0, impuls: 0, relais: [] }
  LAGE.set(g, I)
  const parts = []
  // angle kippt um z (Streben), yaw dreht um die Hochachse (Bogenmaß, wie three)
  const detail = (x, y, z, w, h, d, color, angle = 0, yaw = 0) => parts.push({ x, y, z, w, h, d, color, angle, yaw })
  const box = (x, z, w, h, d, holz, y = h / 2, yaw = 0) => {
    g.addBox({ x, z, w, h, d, y, yaw: (yaw * 180) / Math.PI, mesh: false })
    detail(x, y, z, w, h, d, holz ? 0x794329 : 0x354752, 0, yaw)
  }
  // Funkmast: Sockel, Gitter mit Warnlack, Relais-Leiste. Alles zusammen ein Draw Call (InstancedMesh unten).
  box(0, 0, 1.8, 1.4, 1.8, true)
  g.addBox({ x: 0, z: 0, w: 0.9, h: 12, d: 0.9, mesh: false })
  for (const x of [-0.52, 0.52])
    for (const z of [-0.52, 0.52])
      for (let i = 0; i < 6; i++) detail(x, 1 + i * 2, z, 0.11, 2, 0.11, i % 2 ? 0x983925 : 0xd7d0ac)
  for (let i = 1; i < 11; i++) {
    detail(0, i + 0.5, 0.52, 0.08, 1.46, 0.08, 0xaba595, i % 2 ? 0.8 : -0.8)
    detail(0, i, 0, 1.1, 0.08, 1.1, 0x344354)
  }
  detail(0, 12, 0, 0.6, 0.7, 0.6, 0xff451e)
  for (let i = 0; i < 4; i++) detail(0, 0.34 + i * 0.25, 0.91, 1.35, 0.08, 0.05, i ? 0x2d2821 : 0x43f4be)
  // Leuchtfeuer: zwei Masten mit grünen Lampen am Südufer
  for (const x of [-2, 2]) {
    detail(x, 2, FEUER.z, 0.22, 4, 0.22, 0x455b67)
    detail(x, 4, FEUER.z, 0.34, 0.6, 0.34, 0x58fed3)
  }
  // Boot am Steg: Rumpf, Bordwände, Steg-Planken
  detail(BOOT.x, 0.25, BOOT.z + 1.2, 2.2, 0.5, 4.2, 0xd8d2c0)
  for (const s of [-1, 1]) detail(BOOT.x + s * 1.05, 0.7, BOOT.z + 1.2, 0.12, 0.5, 4.2, 0x8b2f24)
  for (let k = 0; k < 6; k++) detail(BOOT.x - 2.2, 0.08, BOOT.z - 1.5 + k * 0.6, 1.4, 0.08, 0.5, 0x6e5233)
  // Drei Schuppen mit je einer Batterie; die offene Seite zeigt zum Mast (Rückwand außen, Seitenwand links)
  for (let i = 0; i < 3; i++) {
    const a = (i * 2 * Math.PI) / 3 + ((seed % 7) - 3) * 0.065
    const x = Math.sin(a) * radius,
      z = -Math.cos(a) * radius,
      yaw = Math.atan2(-x, -z),
      c = Math.cos(yaw),
      s = Math.sin(yaw)
    // lokale Lage (lx, lz) im Schuppen → Welt; lokal +z = zum Mast
    const bei = (lx, lz) => [x + lx * c + lz * s, z - lx * s + lz * c]
    const teil = (lx, lz, w, h, d, holz, y) => box(...bei(lx, lz), w, h, d, holz, y, yaw)
    const zier = (lx, y, lz, w, h, d, color) => detail(...bei(lx, lz).flatMap((v, k) => (k ? [y, v] : [v])), w, h, d, color, 0, yaw)
    teil(0, 0, 1, 0.9, 1, true)
    teil(0, -2, 5, 2.6, 0.22)
    teil(-2.4, 0, 0.24, 2.6, 4)
    teil(0, 0, 5, 0.18, 4, false, 2.7)
    zier(0, 2.45, 2.02, 5, 0.3, 0.12, 0xaa4526)
    zier(0, 2.15, 2.02, 2, 0.12, 0.15, 0xffc954)
    for (const side of [-1, 1]) zier(2.35 * side, 1.2, 1.95, 0.13, 2.4, 0.13, 0xdac38d)
    for (let k = 0; k < 10; k++) zier(-2.25 + k * 0.5, 1.24, -1.85, 0.08, 2.48, 0.1, 0x647787)
    I.sites.push({ x, y: 1.8, z, cell: g.add(g.build.crate(0.52), { x, y: 1.18, z, yaw: (yaw * 180) / Math.PI }) })
  }
  // Bäume am Ufer; die Gasse zum Südufer bleibt frei
  const baeume = sp.rules?.trees ?? 36
  for (let i = 0; i < baeume; i++) {
    const a = ((i + g.rnd() * 0.5) * Math.PI * 2) / baeume,
      r = 32 + g.rnd() * 4
    const x = Math.cos(a) * r,
      z = Math.sin(a) * r
    if (Math.abs(x) < 5 && z > 0) continue
    g.add(g.build.tree(0.7 + g.rnd() * 0.8), { x, z, y: 0 })
    g.addBox({ x, z, w: 0.4, h: 2, d: 0.4, mesh: false, cover: false })
  }
  const frame = new T.InstancedMesh(new T.BoxGeometry(), new T.MeshStandardMaterial({ roughness: 0.75 }), parts.length)
  frame.userData.ownGeo = frame.userData.ownMat = true
  const piece = new T.Object3D()
  parts.forEach(({ x, y, z, w, h, d, angle, yaw, color }, i) => {
    piece.position.set(x, y, z)
    piece.scale.set(w, h, d)
    piece.rotation.set(0, yaw, angle)
    piece.updateMatrix()
    frame.setMatrixAt(i, piece.matrix)
    frame.setColorAt(i, new T.Color(color))
  })
  g.add(frame)
  return I
}

/** Batterie aus dem Schuppen nehmen (Kiste verschwindet). */
export function nimm(g, i) {
  const s = insel(g).sites[i]
  if (s?.cell) {
    g.remove(s.cell)
    s.cell = null
  }
}

/** Strom am Mast: Stufe 0–3. Jede Stufe ein leuchtender Ring; der Impuls schlägt öfter und weiter zu. */
export function strom(g, stufe) {
  const I = insel(g),
    T = g.THREE
  while (I.relais.length < stufe) {
    const n = I.relais.length + 1
    const halo = new T.Mesh(new T.TorusGeometry(0.94, 0.065, 6, 24), new T.MeshBasicMaterial({ color: 0x43f4be }))
    halo.rotation.x = Math.PI / 2
    halo.userData.ownGeo = halo.userData.ownMat = true
    g.add(halo, { x: 0, y: 1.45 + n * 0.6, z: 0 })
    I.relais.push(halo)
  }
  I.strom = Math.max(I.strom, stufe)
}

/** Wellen: die erste nach `erste` Sekunden, danach alle abstand(I) Sekunden. Jede Welle kommt vom Ufer, abgewandt
 *  vom Spieler; ab Welle 2 ist jeder vierte ein Läufer (tag 'laeufer'). Alle tragen den tag 'welle'.
 *  zusatz = so viele Köpfe mehr je Welle. Läuft, bis der Einsatz endet. */
export function wellen(g, M, { erste = 5, abstand = () => g.spec.rules?.interval ?? 30, zusatz = 0 } = {}) {
  const I = insel(g)
  let bis = erste
  g.on('step', (dt) => {
    if (g.ergebnis || g.over) return
    impuls(g, I, dt)
    if ((bis -= dt) > 0) return
    I.welle++
    bis = abstand(I)
    const p = g.player.pos,
      grund = g.spec.rules?.count ?? 4
    const n = Math.min(20 - g.enemies().length, grund + zusatz + 2 * (I.welle - 1))
    for (let i = 0; i < n; i++) {
      const a = ((i + g.rnd() * 0.6) * Math.PI * 2) / n
      let x = Math.cos(a) * 29,
        z = Math.sin(a) * 29
      if (Math.hypot(x - p.x, z - p.z) < 10) {
        x *= -1
        z *= -1
      }
      const e = M.tag(g.spawnEnemy({ pos: [x, z], hp: Math.min(180, 55 + I.welle * 9) }), 'welle')
      if (e && I.welle >= 2 && i % 4 === 0) {
        e.runner = true
        M.tag(e, 'laeufer')
      }
    }
    g.toast('Welle ' + I.welle + (I.welle > 1 ? ' · Läufer am Ufer!' : ' · Sie kommen!'), 1800)
  })
}

// Abwehrimpuls: trifft alles nahe am Mast, je mehr Strom, desto öfter und weiter
function impuls(g, I, dt) {
  if (!I.strom || (I.impuls -= dt) > 0) return
  I.impuls = 4 - I.strom * 0.65
  const weite = 3 + I.strom * 2
  for (const e of g.enemies()) if (Math.hypot(e.pos.x, e.pos.z) < weite) g.damage(e, I.strom * 16)
  for (let i = 0; i < 16; i++) {
    const a = (i * Math.PI) / 8
    g.fx.spawn(
      { x: weite * Math.sin(a), y: 0.35, z: weite * Math.cos(a) },
      { n: 1, color: 0x37edda, speed: 0.25, size: 0.3, life: 0.65, glow: true },
    )
  }
}
