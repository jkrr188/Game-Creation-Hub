import * as T from 'three/webgpu'

// Cockpit für die Ego-Sicht. Koordinaten wie das Auto: +z vorn, +x links (Fahrer sitzt links), y = Höhe über Boden.
// root folgt dem Auto, body zusätzlich dem Wanken/Nicken der Karosserie. eye = Kopf des Fahrers (Kamera hängt daran).
export const EYE = [0.37, 1.235, -0.34]
export function cabin() {
  const root = new T.Group(),
    body = new T.Group()
  root.add(body)
  const std = (color, roughness = 0.75, metalness = 0) => new T.MeshStandardMaterial({ color, roughness, metalness })
  const mat = {
    dash: std(0x1a1d21, 0.88),
    trim: std(0x2a2e34, 0.7),
    paint: std(0x1742ac, 0.42, 0.25),
    white: std(0xf1ece0, 0.5, 0.1),
    cage: std(0xb9bec4, 0.38, 0.75),
    foam: std(0x111214, 0.95),
    liner: std(0x3a3e44, 0.95),
    suede: std(0x15171a, 0.98),
    suit: std(0x1f3f9a, 0.85),
    glove: std(0x1b1c1f, 0.8),
    red: std(0xd8301c, 0.6),
    yellow: new T.MeshBasicMaterial({ color: 0xffc834 }),
    mirror: std(0x9aa4ad, 0.06, 1),
  }
  const shadowy = new Set()
  function mesh(geo, material, x = 0, y = 0, z = 0, parent = body, cast = false) {
    const m = new T.Mesh(geo, material)
    m.position.set(x, y, z)
    m.receiveShadow = true
    if (cast) shadowy.add(m)
    parent.add(m)
    return m
  }
  const box = (x, y, z) => new T.BoxGeometry(x, y, z)
  // Rohr zwischen zwei Punkten (für Käfig, Säulen, Arme)
  const Y = new T.Vector3(0, 1, 0)
  function tube(a, b, r, material, cast = true, parent = body) {
    const A = new T.Vector3(...a),
      d = new T.Vector3(...b).sub(A)
    const m = mesh(new T.CylinderGeometry(r, r, 1, 12).translate(0, 0.5, 0), material, A.x, A.y, A.z, parent, cast)
    m.quaternion.setFromUnitVectors(Y, d.clone().normalize())
    m.scale.y = d.length()
    return m
  }

  // Armaturenbrett: Seitenprofil (z, y), über die Breite gezogen. Vorderkante bleibt flach unter der Scheibe,
  // damit die Straße ab rund 7 m vor dem Auto sichtbar ist.
  const prof = new T.Shape()
  ;[
    [0.3, 0.6],
    [0.3, 0.86],
    [0.35, 0.94],
    [0.46, 0.99],
    [0.8, 0.975],
    [1.12, 0.945],
    [1.12, 0.6],
  ].forEach(([z, y], j) => (j ? prof.lineTo(z, y) : prof.moveTo(z, y)))
  const dashGeo = new T.ExtrudeGeometry(prof, { depth: 1.5, bevelEnabled: true, bevelSize: 0.012, bevelThickness: 0.012, bevelSegments: 2 })
  dashGeo.rotateY(-Math.PI / 2).translate(0.75, 0, 0)
  mesh(dashGeo, mat.dash)
  // Instrumententräger vor dem Fahrer mit Anzeige (Schaltblitze, Drehzahl, Gang, Tempo)
  mesh(box(0.46, 0.085, 0.2), mat.dash, EYE[0], 1.035, 0.47, body, true).rotation.x = -0.08
  const canvas = document.createElement('canvas')
  canvas.width = 512
  canvas.height = 192
  const ink = canvas.getContext('2d'),
    face = new T.CanvasTexture(canvas)
  face.colorSpace = T.SRGBColorSpace
  face.anisotropy = 8
  const gauge = mesh(new T.PlaneGeometry(0.4, 0.15), new T.MeshBasicMaterial({ map: face, toneMapped: false }), EYE[0], 0.99, 0.385)
  gauge.rotation.set(-0.32, Math.PI, 0, 'YXZ')
  // Mittelkonsole mit Schalterfeld, Tripmaster für den Beifahrer
  mesh(box(0.26, 0.24, 0.3), mat.trim, 0, 0.78, 0.5).rotation.x = 0.35
  const lamps = [0xd8301c, 0xffc834, 0x3ccf6e, 0xe9edf2]
  for (let j = 0; j < 8; j++) mesh(box(0.028, 0.02, 0.03), std(lamps[j % 4], 0.5), -0.075 + (j % 4) * 0.05, 0.86 + Math.floor(j / 4) * 0.05, 0.36).rotation.x = 0.35
  const trip = document.createElement('canvas')
  trip.width = 256
  trip.height = 96
  const tctx = trip.getContext('2d')
  tctx.fillStyle = '#0b130d'
  tctx.fillRect(0, 0, 256, 96)
  tctx.fillStyle = '#7dff9a'
  tctx.font = 'bold 54px monospace'
  tctx.fillText('00.00', 30, 66)
  const tripTex = new T.CanvasTexture(trip)
  tripTex.colorSpace = T.SRGBColorSpace
  mesh(box(0.24, 0.08, 0.12), mat.trim, -0.42, 1.03, 0.58)
  const tripFace = mesh(new T.PlaneGeometry(0.2, 0.065), new T.MeshBasicMaterial({ map: tripTex, toneMapped: false }), -0.42, 1.03, 0.519)
  tripFace.rotation.y = Math.PI

  // Lenkrad: Wildleder-Kranz, drei Speichen, gelbe Mittelmarke. spin dreht mit, die Handschuhe greifen den Kranz.
  const column = new T.Group()
  column.position.set(EYE[0], 0.985, 0.13)
  column.rotation.x = 0.36 // oben weiter vorn
  body.add(column)
  tube([EYE[0], 0.985, 0.13], [EYE[0], 0.88, 0.42], 0.03, mat.trim, false)
  const spin = new T.Group()
  column.add(spin)
  const R = 0.18
  mesh(new T.TorusGeometry(R, 0.022, 12, 48), mat.suede, 0, 0, 0, spin)
  mesh(box(0.03, 0.045, 0.05), mat.yellow, 0, R, 0, spin)
  mesh(new T.CylinderGeometry(0.05, 0.055, 0.05, 20).rotateX(Math.PI / 2), mat.trim, 0, 0, 0.01, spin)
  for (const a of [0, Math.PI, -Math.PI / 2]) {
    const s = mesh(box(R - 0.03, 0.032, 0.012), mat.trim, Math.cos(a) * (R / 2), Math.sin(a) * (R / 2), 0.006, spin)
    s.rotation.z = a
  }
  // Handschuhe auf 10 und 2 Uhr. side 1 = linke Hand: liegt auf der linken Kranzhälfte (+x), Winkel ab 3-Uhr-Lage
  // gemessen, also π/2 − 0,95 (vorher stand hier +, dadurch griff jede Hand die falsche Seite und die Arme kreuzten).
  // Im Griff-Rahmen zeigt x vom Lenkrad-Mittelpunkt nach außen, y entlang des Kranzes, −z zum Fahrer.
  const grips = []
  for (const side of [1, -1]) {
    const a = Math.PI / 2 - side * 0.95,
      g = new T.Group()
    g.position.set(Math.cos(a) * R, Math.sin(a) * R, 0)
    g.rotation.z = a
    spin.add(g)
    mesh(new T.CapsuleGeometry(0.031, 0.06, 4, 12), mat.glove, 0.004, 0, -0.004, g, true) // Faust um den Kranz
    mesh(box(0.05, 0.078, 0.036), mat.glove, 0.024, 0, -0.03, g, true).rotation.y = 0.35 // Handrücken
    mesh(box(0.052, 0.012, 0.037), mat.red, 0.025, 0.026, -0.03, g).rotation.y = 0.35 // Klettriemen
    mesh(new T.CapsuleGeometry(0.012, 0.032, 3, 8), mat.glove, -0.026, -side * 0.012, -0.012, g).rotation.z = -side * 0.5 // Daumen innen
    const wrist = new T.Object3D()
    wrist.position.set(0.034, 0, -0.068)
    g.add(wrist)
    grips.push({ wrist, side })
  }
  // Arme: Schulter → Ellbogen → Handgelenk. Zwei Knochen mit fester Länge (Oberarm 29 cm, Unterarm 28 cm), der
  // Ellbogen knickt nach außen-unten. Kugeln in den Gelenken, Ärmel verjüngt sich zum Handgelenk.
  function limb(r0, r1, material) {
    const m = mesh(new T.CylinderGeometry(r1, r0, 1, 14).translate(0, 0.5, 0), material, 0, 0, 0, body, true)
    return m
  }
  const arms = grips.map(({ side, wrist }) => ({
    side,
    wrist,
    upper: limb(0.058, 0.05, mat.suit),
    elbowBall: mesh(new T.SphereGeometry(0.05, 14, 10), mat.suit, 0, 0, 0, body, true),
    fore: limb(0.049, 0.039, mat.suit),
    cuff: limb(0.042, 0.036, mat.glove),
  }))

  // Scheibenrahmen, Säulen, Dach, Türen – lackiertes Blech wie im echten Rallyeauto
  for (const d of [-1, 1]) {
    tube([d * 0.75, 0.95, 1.12], [d * 0.67, 1.45, 0.35], 0.05, mat.paint)
    tube([d * 0.69, 0.62, 1.02], [d * 0.61, 1.4, 0.3], 0.022, mat.cage) // Käfig vorn
    tube([d * 0.64, 1.15, 0.55], [d * 0.615, 1.37, 0.33], 0.034, mat.foam) // Polster
    tube([d * 0.7, 0.55, 0.98], [d * 0.7, 0.96, -0.75], 0.022, mat.cage) // Türkreuz
    tube([d * 0.7, 0.95, 0.98], [d * 0.7, 0.55, -0.75], 0.022, mat.cage)
    tube([d * 0.61, 1.4, 0.3], [d * 0.62, 1.41, -0.7], 0.022, mat.cage) // Dachholm
    mesh(box(0.05, 0.4, 2), mat.trim, d * 0.78, 0.76, -0.15)
    mesh(box(0.11, 0.035, 2), mat.paint, d * 0.75, 0.975, -0.15)
    mesh(box(0.025, 0.12, 0.03), mat.red, d * 0.745, 0.86, 0.2) // Türschlaufe
  }
  tube([0.61, 1.4, 0.3], [-0.61, 1.4, 0.3], 0.022, mat.cage)
  mesh(box(1.52, 0.025, 1.75), mat.liner, 0, 1.465, -0.5, body, true)
  mesh(box(1.52, 0.07, 0.09), mat.paint, 0, 1.44, 0.37, body, true)
  // Innenspiegel
  tube([0, 1.44, 0.38], [0, 1.38, 0.4], 0.008, mat.trim, false)
  mesh(box(0.25, 0.075, 0.025), mat.trim, 0, 1.36, 0.405)
  mesh(new T.PlaneGeometry(0.23, 0.058), mat.mirror, 0, 1.36, 0.392).rotation.set(0.1, Math.PI, 0.03)
  // Scheibe: kaum sichtbar, spiegelt nur leicht den Himmel
  const glass = new T.MeshStandardMaterial({ color: 0xc9d8e4, roughness: 0.04, metalness: 0, transparent: true, opacity: 0.07, depthWrite: false })
  const screen = mesh(new T.PlaneGeometry(1.46, 0.92), glass, 0, 1.2, 0.74)
  screen.rotation.set(Math.atan2(0.77, 0.5), Math.PI, 0, 'YXZ') // unten vorn (z 1,12), oben hinten (z 0,35)
  screen.receiveShadow = false
  // Motorhaube mit Streifen und Lufthutze, Scheibenwischer
  const hood = mesh(box(1.62, 0.035, 0.92), mat.paint, 0, 0.885, 1.57)
  hood.rotation.x = 0.17
  const stripe = mesh(box(0.34, 0.005, 0.92), mat.white, 0, 0.905, 1.57)
  stripe.rotation.x = 0.17
  mesh(box(0.42, 0.05, 0.26), mat.dash, 0, 0.935, 1.42).rotation.x = 0.1
  for (const x of [0.36, -0.2]) mesh(box(0.5, 0.012, 0.022), mat.dash, x, 0.965, 1.11).rotation.set(0.05, 0.12, 0)

  const elbow = new T.Vector3(),
    hand = new T.Vector3(),
    shoulder = new T.Vector3(),
    tmp = new T.Vector3(),
    dir = new T.Vector3(),
    pole = new T.Vector3()
  const L1 = 0.29,
    L2 = 0.28
  function stretch(m, a, b) {
    const d = dir.copy(b).sub(a)
    m.position.copy(a)
    m.quaternion.setFromUnitVectors(Y, d.normalize())
    m.scale.y = a.distanceTo(b)
  }
  let last = ''
  function draw(p) {
    const gear = p.v < -0.2 ? 'R' : String(p.gear),
      km = Math.round(Math.abs(p.v) * 3.6),
      rpm = Math.round(p.rpm / 250)
    const code = gear + '/' + km + '/' + rpm
    if (code === last) return
    last = code
    ink.fillStyle = '#0c1116'
    ink.fillRect(0, 0, 512, 192)
    // Schaltblitze
    const lit = Math.max(0, (p.rpm - 4200) / 3300) * 10
    for (let j = 0; j < 10; j++) {
      ink.fillStyle = j >= lit ? '#1d262e' : j < 5 ? '#3ce07a' : j < 8 ? '#ffd23c' : '#ff3b2b'
      ink.beginPath()
      ink.arc(66 + j * 42, 18, 11, 0, Math.PI * 2)
      ink.fill()
    }
    // Drehzahlbogen
    ink.lineWidth = 16
    ink.strokeStyle = '#26313b'
    ink.beginPath()
    ink.arc(120, 140, 82, Math.PI * 0.8, Math.PI * 2.2)
    ink.stroke()
    ink.strokeStyle = p.rpm > 6600 ? '#ff4a35' : '#f4f6f8'
    ink.beginPath()
    ink.arc(120, 140, 82, Math.PI * 0.8, Math.PI * (0.8 + 1.4 * Math.min(1, p.rpm / 8000)))
    ink.stroke()
    ink.fillStyle = '#ffcf2c'
    ink.font = 'bold 96px sans-serif'
    ink.textAlign = 'center'
    ink.fillText(gear, 120, 172)
    ink.fillStyle = '#fff'
    ink.font = 'bold 104px monospace'
    ink.textAlign = 'right'
    ink.fillText(km, 452, 160)
    ink.font = 'bold 30px sans-serif'
    ink.fillStyle = '#9fb0bf'
    ink.fillText('km/h', 500, 186)
    face.needsUpdate = true
  }
  return {
    root,
    body,
    // Auto unsichtbar, aber Schatten wirft es weiter (car.js ghost)
    shadows(on) {
      for (const m of shadowy) m.castShadow = on
    },
    update(p) {
      body.rotation.set(p.pitch, 0, p.roll)
      spin.rotation.z = Math.max(-2.6, Math.min(2.6, -p.steer * 9))
      root.updateMatrixWorld(true)
      for (const a of arms) {
        // Handgelenk am Handschuh (dreht mit dem Lenkrad), Schulter hinter und unter dem Auge
        a.wrist.getWorldPosition(hand)
        body.worldToLocal(hand)
        shoulder.set(EYE[0] + a.side * 0.19, EYE[1] - 0.22, EYE[2] - 0.08)
        const reach = tmp.copy(hand).sub(shoulder),
          D = Math.min(reach.length(), L1 + L2 - 0.001)
        reach.normalize()
        // Ellbogen per Kosinussatz, Knickrichtung außen-unten (senkrecht zur Schulter-Hand-Linie)
        const along = (L1 * L1 - L2 * L2 + D * D) / (2 * D),
          lift = Math.sqrt(Math.max(0, L1 * L1 - along * along))
        pole.set(a.side * 0.75, -0.65, -0.1)
        pole.addScaledVector(reach, -pole.dot(reach)).normalize()
        elbow.copy(shoulder).addScaledVector(reach, along).addScaledVector(pole, lift)
        const wristAt = elbow.clone().addScaledVector(hand.clone().sub(elbow).normalize(), L2)
        stretch(a.upper, shoulder, elbow)
        a.elbowBall.position.copy(elbow)
        stretch(a.fore, elbow, wristAt)
        // Stulpe vom Ärmelende bis in den Handrücken
        stretch(a.cuff, elbow.clone().lerp(wristAt, 0.82), hand)
      }
      draw(p)
    },
  }
}
