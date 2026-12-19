// Prozedurale Waffen für die Ego-Ansicht (Meter, vorne = −Z, Ursprung = Griff der Schusshand).
// Jede Waffe: verschmolzene Meshes je Material + bewegliche Teile (Magazin, Vorderschaft, Verschluss, Rakete)
// + Anker: muzzle (Mündung), eject (Hülsenauswurf), laser, sightY (Visierlinie), hands (linke Hand).
import * as THREE from 'three/webgpu'
import { Parts, roundBox, profile, cylZ, cylY } from './parts.js'
import { fmesh } from './mats.js'

const PI = Math.PI

function rail(p, len, y, z, x = 0, key = 'gunblack', group) {
  p.box(0.022, 0.008, len, key, [x, y, z], [], { group })
  const n = Math.floor(len / 0.012)
  for (let i = 0; i < n; i += 2) p.box(0.026, 0.006, 0.006, key, [x, y + 0.006, z - len / 2 + i * 0.012 + 0.006], [], { group })
}
function scope(p, y, z, len = 0.22, r = 0.017, big = 0.026) {
  p.add(cylZ(r, r, len, 16), 'gunblack', [0, y, z])
  p.add(cylZ(big, r, 0.06, 16), 'gunblack', [0, y, z - len / 2 - 0.02])
  p.add(cylZ(r, big * 0.85, 0.05, 16), 'gunblack', [0, y, z + len / 2 + 0.015])
  p.add(cylY(0.011, 0.011, 0.025, 10), 'gunmetal', [0, y + r + 0.008, z])
  p.add(cylY(0.011, 0.011, 0.025, 10), 'gunmetal', [r + 0.008, y, z], [0, 0, PI / 2])
  for (const dz of [-len * 0.3, len * 0.3]) { p.box(0.03, y - 0.085, 0.016, 'gunmetal', [0, (y + 0.085) / 2 - 0.004, z + dz]); p.add(cylZ(r + 0.004, r + 0.004, 0.016, 14), 'gunmetal', [0, y, z + dz]) }
  p.add(cylZ(big * 0.92, big * 0.92, 0.004, 16), 'lens', [0, y, z - len / 2 - 0.05])
  p.add(cylZ(r * 0.95, r * 0.95, 0.004, 16), 'lens', [0, y, z + len / 2 + 0.04])
}
// Offenes Visier: alles liegt auf der Visierlinie y (= sightY, beim Zielen genau die Bildmitte, dort trifft der Schuss).
// Leuchtpunkt am Korn: Mitte genau auf der Linie
function dotAt(p, y, z, r = 0.0014, x = 0, o) { p.add(new THREE.SphereGeometry(r, 12, 8), 'sight', [x, y, z], [], o) }
// Lochkimme: dünner runder Ring auf schmalem Fuß, Stellrad rechts; base = Oberkante der Waffe darunter
function ringSight(p, y, z, base, r = 0.0185) {
  p.add(new THREE.TorusGeometry(r, 0.0016, 10, 40), 'gunblack', [0, y, z])
  const foot = y - r - base
  p.box(0.026, 0.008, 0.022, 'gunblack', [0, base + 0.002, z]); if (foot > 0.004) p.box(0.008, foot, 0.007, 'gunblack', [0, base + foot / 2, z])
  p.add(cylY(0.005, 0.005, 0.006, 14), 'gunmetal', [0.016, base + 0.002, z], [0, 0, PI / 2])
}
function suppressor(p, z, y, r = 0.02, len = 0.17) {
  p.add(cylZ(r, r, len, 16), 'gunblack', [0, y, z - len / 2])
  for (const k of [0.02, len - 0.02]) p.add(cylZ(r + 0.002, r + 0.002, 0.008, 16), 'gunmetal', [0, y, z - k])
  return z - len
}
// Rotpunkt: offener Rahmen auf der Schiene, Leuchtpunkt genau auf der Visierlinie y; base = Oberkante der Waffe
function rotpunkt(p, y, z, base) {
  const w = 0.018, h = 0.016, u = y - h // halbe Breite/Höhe der Öffnung, Unterkante
  p.box(0.034, Math.max(0.006, u - base), 0.05, 'gunblack', [0, (u + base) / 2, z])
  for (const s of [-1, 1]) p.box(0.003, h * 2 - 0.004, 0.022, 'gunblack', [s * (w + 0.001), y, z])
  p.add(roundBox(w * 2 + 0.005, 0.0035, 0.026, 0.0015), 'gunblack', [0, y + h, z])
  for (const s of [-1, 1]) p.box(0.005, 0.003, 0.022, 'gunblack', [s * (w - 0.0015), y + h - 0.002, z], [0, 0, s * 0.7])
  p.add(cylY(0.006, 0.006, 0.007, 14), 'gunmetal', [w + 0.004, u - 0.004, z + 0.008], [0, 0, PI / 2])
  p.add(new THREE.SphereGeometry(0.0008, 10, 8), 'laser', [0, y, z])
}
// Mündungsbremse: kurzer Block mit seitlichen Schlitzen
function bremse(p, z, y, r = 0.017) {
  p.add(roundBox(r * 2, r * 1.8, 0.075, 0.005), 'gunblack', [0, y, z - 0.0375])
  for (let i = 0; i < 3; i++) for (const s of [-1, 1]) p.box(0.004, r * 1.1, 0.011, 'polymer', [s * r, y, z - 0.018 - i * 0.02])
  p.add(cylZ(r * 0.55, r * 0.55, 0.004, 12), 'polymer', [0, y, z - 0.076])
  return z - 0.078
}
// Schnellmagazin: Zuglasche unten am Magazin
function lasche(p, y, z) { p.box(0.034, 0.016, 0.044, 'tan', [0, y, z], [], { group: 'mag' }); p.box(0.008, 0.03, 0.006, 'tan', [0, y - 0.018, z + 0.012], [], { group: 'mag' }) }
function laserBox(p, x, y, z) {
  p.box(0.026, 0.024, 0.06, 'gunblack', [x, y, z]); p.add(cylZ(0.006, 0.006, 0.01, 8), 'laser', [x, y + 0.004, z - 0.032])
  return new THREE.Vector3(x, y + 0.004, z - 0.04)
}

const BUILD = {
  gewehr(p, a) {
    const muzzleY = 0.045
    p.add(roundBox(0.056, 0.062, 0.3, 0.008), 'gunmetal', [0, 0.046, -0.1])
    p.add(roundBox(0.05, 0.04, 0.24, 0.006), 'gunblack', [0, 0.004, -0.08])
    p.box(0.012, 0.022, 0.05, 'gunmetal', [0.03, 0.055, -0.06]) // Auswurffenster-Deckel
    p.add(roundBox(0.064, 0.064, 0.32, 0.016), 'polymer', [0, 0.046, -0.41])
    for (let i = 0; i < 6; i++) p.box(0.066, 0.012, 0.02, 'gunblack', [0, 0.032 + (i % 2) * 0.02, -0.3 - i * 0.04])
    rail(p, 0.62, 0.081, -0.27)
    p.add(cylZ(0.011, 0.011, 0.26, 12), 'gunmetal', [0, muzzleY, -0.69])
    p.add(cylY(0.006, 0.006, 0.05), 'gunblack', [0, 0.07, -0.6]) // Gasblock
    let mz = -0.82
    if (a.includes('schalldaempfer')) mz = suppressor(p, -0.82, muzzleY, 0.021, 0.19)
    else if (a.includes('muendungsbremse')) mz = bremse(p, -0.815, muzzleY)
    else { p.add(cylZ(0.016, 0.014, 0.06, 6), 'gunblack', [0, muzzleY, -0.85]); mz = -0.88 }
    if (a.includes('rotpunkt')) rotpunkt(p, 0.124, -0.1, 0.09)
    else if (!a.includes('zielfernrohr')) {
      // Korn im runden Schutzring, dahinter die größere Lochkimme: zwei Kreise um denselben Mittelpunkt (0,124)
      p.box(0.024, 0.012, 0.016, 'gunblack', [0, 0.092, -0.55]); p.box(0.009, 0.014, 0.01, 'gunblack', [0, 0.104, -0.55])
      p.add(new THREE.TorusGeometry(0.0135, 0.0013, 10, 36), 'gunblack', [0, 0.124, -0.55])
      p.box(0.0024, 0.0125, 0.003, 'gunblack', [0, 0.1168, -0.55]); dotAt(p, 0.124, -0.549)
      ringSight(p, 0.124, -0.02, 0.09)
    } else scope(p, 0.128, -0.14)
    p.add(profile([[0.02, 0.005], [-0.025, 0.005], [-0.02, -0.03], [0.035, -0.12], [0.075, -0.11], [0.04, -0.005]], 0.034), 'polymer', [0, -0.008, 0.03])
    p.box(0.006, 0.004, 0.06, 'gunblack', [0, -0.03, -0.045]); p.box(0.004, 0.02, 0.004, 'gunmetal', [0, -0.018, -0.035])
    p.add(cylZ(0.016, 0.016, 0.26, 12), 'gunblack', [0, 0.04, 0.17])
    p.add(profile([[0.06, 0.065], [0.33, 0.055], [0.34, 0.035], [0.34, -0.075], [0.3, -0.08], [0.14, -0.005], [0.06, 0.012]], 0.042), 'polymer', [0, 0, 0])
    p.box(0.046, 0.12, 0.012, 'gunblack', [0, 0.0, 0.335])
    const ext = a.includes('erweitertes_magazin')
    p.add(profile([[-0.035, 0.012], [0.032, 0.012], [0.05, ext ? -0.26 : -0.17], [0.0, ext ? -0.285 : -0.19], [-0.03, 0.0]], 0.03), 'gunblack', [0, -0.02, -0.15], [], { group: 'mag' })
    if (a.includes('schnellmagazin')) lasche(p, -0.203, -0.126)
    if (a.includes('griff')) { p.add(cylY(0.016, 0.018, 0.1, 10), 'polymer', [0, -0.035, -0.42]); p.box(0.024, 0.012, 0.03, 'gunblack', [0, 0.012, -0.42]) }
    const laser = a.includes('laser') ? laserBox(p, 0.045, 0.046, -0.46) : null
    return { muzzle: new THREE.Vector3(0, muzzleY, mz), eject: new THREE.Vector3(0.035, 0.05, -0.06), laser, sightY: a.includes('zielfernrohr') ? 0.128 : 0.124, left: new THREE.Vector3(-0.005, 0.0, a.includes('griff') ? -0.42 : -0.4), hip: [0.15, -0.165, -0.36], adsZ: a.includes('zielfernrohr') ? -0.16 : -0.24 }
  },
  pistole(p, a) {
    p.add(roundBox(0.03, 0.032, 0.19, 0.006), 'gunmetal', [0, 0.05, -0.065], [], { group: 'slide' })
    for (let i = 0; i < 6; i++) p.box(0.032, 0.024, 0.003, 'gunblack', [0, 0.05, 0.0 - i * 0.007], [], { group: 'slide' })
    p.add(roundBox(0.028, 0.024, 0.165, 0.005), 'gunblack', [0, 0.024, -0.06])
    p.add(profile([[0.03, 0.02], [-0.02, 0.02], [-0.02, -0.02], [0.0, -0.1], [0.045, -0.1], [0.05, 0.0]], 0.031), 'polymer', [0, 0, 0])
    p.box(0.005, 0.004, 0.045, 'gunblack', [0, -0.002, -0.045])
    // Korn + Kimme mit Kerbe, Oberkanten gleich hoch; drei Leuchtpunkte in einer Reihe auf der Visierlinie (0,076)
    const sl = { group: 'slide' }
    p.box(0.0034, 0.012, 0.006, 'gunblack', [0, 0.0715, -0.15], [], sl); dotAt(p, 0.076, -0.1468, 0.0012, 0, sl)
    p.box(0.021, 0.004, 0.009, 'gunblack', [0, 0.067, 0.02], [], sl)
    for (const s of [-1, 1]) { p.box(0.0064, 0.0085, 0.009, 'gunblack', [s * 0.0072, 0.07325, 0.02], [], sl); dotAt(p, 0.076, 0.0246, 0.0009, s * 0.0072, sl) }
    p.box(0.028, 0.014, 0.05, 'gunblack', [0, -0.105, 0.02], [], { group: 'mag' })
    if (a.includes('schnellmagazin')) lasche(p, -0.118, 0.02)
    let mz = -0.163
    p.add(cylZ(0.007, 0.007, 0.01, 10), 'gunmetal', [0, 0.05, -0.158])
    if (a.includes('schalldaempfer')) mz = suppressor(p, -0.163, 0.05, 0.016, 0.14)
    if (a.includes('zielfernrohr')) { p.box(0.026, 0.006, 0.05, 'gunblack', [0, 0.07, -0.05]); p.box(0.03, 0.003, 0.024, 'gunblack', [0, 0.1035, -0.05]); for (const s of [-1, 1]) p.box(0.003, 0.032, 0.024, 'gunblack', [s * 0.0135, 0.088, -0.05]); p.add(new THREE.SphereGeometry(0.0007, 10, 8), 'laser', [0, 0.089, -0.05]) } // Rotpunkt: offener Rahmen, Punkt auf der Visierlinie
    const laser = a.includes('laser') ? laserBox(p, 0, 0.0, -0.11) : null
    return { muzzle: new THREE.Vector3(0, 0.05, mz), eject: new THREE.Vector3(0.02, 0.06, -0.04), laser, sightY: a.includes('zielfernrohr') ? 0.089 : 0.076, left: new THREE.Vector3(-0.022, -0.05, 0.03), hip: [0.13, -0.15, -0.34], adsZ: -0.26, twoHand: true }
  },
  schrotflinte(p, a) {
    p.add(roundBox(0.05, 0.072, 0.24, 0.01), 'gunmetal', [0, 0.034, -0.08])
    p.add(cylZ(0.015, 0.015, 0.52, 14), 'gunmetal', [0, 0.058, -0.46])
    const ext = a.includes('erweitertes_magazin')
    p.add(cylZ(0.013, 0.013, ext ? 0.48 : 0.36, 12), 'gunblack', [0, 0.024, ext ? -0.44 : -0.38])
    p.add(cylZ(0.016, 0.016, 0.02, 12), 'gunblack', [0, 0.024, ext ? -0.69 : -0.57])
    // Perlkorn auf kleiner Rampe + Lochkimme, Mitte = Visierlinie (0,088)
    p.box(0.008, 0.008, 0.03, 'gunblack', [0, 0.075, -0.705]); p.box(0.0024, 0.009, 0.004, 'gunblack', [0, 0.082, -0.71]); dotAt(p, 0.088, -0.71, 0.0026)
    if (a.includes('rotpunkt')) rotpunkt(p, 0.1, -0.08, 0.07); else ringSight(p, 0.088, -0.02, 0.07, 0.0155)
    p.add(roundBox(0.054, 0.046, 0.17, 0.016), 'wood', [0, 0.03, -0.37], [], { group: 'pump' })
    for (let i = 0; i < 5; i++) p.box(0.056, 0.004, 0.006, 'polymer', [0, 0.008, -0.31 - i * 0.03], [], { group: 'pump' })
    if (a.includes('griff')) p.add(cylY(0.016, 0.018, 0.09, 10), 'polymer', [0, -0.03, -0.38], [], { group: 'pump' })
    p.add(profile([[0.02, 0.01], [-0.02, 0.01], [-0.015, -0.03], [0.03, -0.11], [0.07, -0.1], [0.04, 0.0]], 0.034), 'wood', [0, -0.002, 0.04])
    p.add(profile([[0.03, 0.07], [0.33, 0.035], [0.35, 0.03], [0.35, -0.09], [0.31, -0.095], [0.1, -0.01], [0.03, 0.0]], 0.044), 'wood', [0, 0, 0])
    p.box(0.048, 0.13, 0.014, 'polymer', [0, -0.03, 0.355])
    p.box(0.006, 0.004, 0.06, 'gunblack', [0, -0.03, -0.045])
    const laser = a.includes('laser') ? laserBox(p, 0.038, 0.03, -0.3) : null
    return { muzzle: new THREE.Vector3(0, 0.058, -0.73), eject: new THREE.Vector3(0.03, 0.045, -0.07), laser, sightY: a.includes('rotpunkt') ? 0.1 : 0.088, left: new THREE.Vector3(-0.005, 0.005, -0.37), leftGroup: 'pump', hip: [0.15, -0.16, -0.36], adsZ: -0.24 }
  },
  scharfschuetze(p, a) {
    p.add(cylZ(0.022, 0.022, 0.26, 16), 'gunmetal', [0, 0.05, -0.07])
    p.add(cylZ(0.017, 0.013, 0.62, 14), 'gunmetal', [0, 0.05, -0.5])
    let mz = -0.81
    if (a.includes('schalldaempfer')) mz = suppressor(p, -0.81, 0.05, 0.022, 0.2)
    else if (a.includes('muendungsbremse')) mz = bremse(p, -0.805, 0.05, 0.02)
    else { p.add(roundBox(0.034, 0.03, 0.07, 0.008), 'gunblack', [0, 0.05, -0.845]); for (const s of [-1, 1]) p.box(0.006, 0.02, 0.012, 'polymer', [s * 0.017, 0.05, -0.85]); mz = -0.88 }
    p.add(profile([[-0.4, 0.035], [-0.12, 0.045], [0.0, 0.04], [0.08, 0.06], [0.36, 0.06], [0.37, -0.1], [0.33, -0.105], [0.2, -0.06], [0.1, -0.07], [0.06, -0.01], [0.0, 0.0], [-0.12, 0.0], [-0.4, 0.008]], 0.05), 'tan', [0, 0, 0])
    p.add(profile([[0.03, 0.0], [0.06, -0.09], [0.1, -0.085], [0.09, -0.005]], 0.034), 'tan', [0, 0, 0])
    p.box(0.052, 0.14, 0.014, 'polymer', [0, -0.02, 0.37])
    p.add(cylY(0.007, 0.007, 0.05), 'gunmetal', [0.04, 0.05, 0.0], [0, 0, -PI / 2.6], { group: 'bolt' })
    p.add(new THREE.SphereGeometry(0.012, 10, 8), 'gunblack', [0.065, 0.038, 0.0], [], { group: 'bolt' })
    const ext = a.includes('erweitertes_magazin')
    p.box(0.034, ext ? 0.09 : 0.055, 0.08, 'gunblack', [0, ext ? -0.03 : -0.015, -0.08], [], { group: 'mag' })
    for (const s of [-1, 1]) p.add(cylZ(0.006, 0.006, 0.18, 8), 'gunblack', [s * 0.012, -0.005, -0.5], [0, 0, 0])
    if (a.includes('zielfernrohr')) scope(p, 0.13, -0.1, 0.3, 0.02, 0.032)
    else { // Kimme mit Kerbe + Korn, Leuchtpunkt auf der Visierlinie (0,1)
      p.box(0.016, 0.024, 0.012, 'gunblack', [0, 0.072, -0.74]); p.box(0.003, 0.016, 0.005, 'gunblack', [0, 0.091, -0.74]); dotAt(p, 0.1, -0.739, 0.0018)
      p.box(0.026, 0.023, 0.014, 'gunblack', [0, 0.081, 0.0]); for (const s of [-1, 1]) p.box(0.0085, 0.01, 0.014, 'gunblack', [s * 0.00875, 0.097, 0.0])
    }
    return { muzzle: new THREE.Vector3(0, 0.05, mz), eject: new THREE.Vector3(0.03, 0.06, -0.06), laser: null, sightY: a.includes('zielfernrohr') ? 0.13 : 0.1, left: new THREE.Vector3(-0.005, 0.0, -0.34), hip: [0.15, -0.165, -0.37], adsZ: -0.2 }
  },
  // Kompakte Maschinenpistole: runder Verschluss, kurzer Lauf, gebogenes Magazin vor dem Griff, Klappschaft
  mp(p, a) {
    const my = 0.046
    p.add(roundBox(0.046, 0.056, 0.26, 0.012), 'gunmetal', [0, 0.046, -0.07])
    p.add(roundBox(0.042, 0.036, 0.2, 0.006), 'gunblack', [0, 0.004, -0.05])
    p.box(0.01, 0.016, 0.045, 'gunblack', [0.023, 0.054, -0.06])
    p.add(roundBox(0.05, 0.05, 0.15, 0.014), 'polymer', [0, 0.04, -0.275])
    for (let i = 0; i < 4; i++) p.box(0.052, 0.01, 0.014, 'gunblack', [0, 0.034, -0.225 - i * 0.032])
    p.add(cylZ(0.009, 0.009, 0.1, 12), 'gunmetal', [0, my, -0.39])
    p.add(cylZ(0.006, 0.006, 0.03, 10), 'gunmetal', [-0.026, 0.066, -0.2], [0, PI / 2, 0]) // Ladehebel
    rail(p, 0.34, 0.078, -0.14)
    let mz = -0.44
    if (a.includes('schalldaempfer')) mz = suppressor(p, -0.425, my, 0.02, 0.17)
    else if (a.includes('muendungsbremse')) mz = bremse(p, -0.43, my, 0.015)
    else p.add(cylZ(0.012, 0.012, 0.026, 10), 'gunblack', [0, my, -0.435])
    if (a.includes('rotpunkt')) rotpunkt(p, 0.118, -0.09, 0.087)
    else {
      p.box(0.02, 0.01, 0.014, 'gunblack', [0, 0.089, -0.295]); p.box(0.007, 0.01, 0.008, 'gunblack', [0, 0.0975, -0.295])
      p.add(new THREE.TorusGeometry(0.0115, 0.0012, 10, 36), 'gunblack', [0, 0.114, -0.295])
      p.box(0.0022, 0.0105, 0.003, 'gunblack', [0, 0.108, -0.295]); dotAt(p, 0.114, -0.294, 0.0011)
      ringSight(p, 0.114, 0.0, 0.087, 0.0165)
    }
    p.add(profile([[0.02, 0.005], [-0.024, 0.005], [-0.018, -0.03], [0.026, -0.112], [0.066, -0.104], [0.038, -0.005]], 0.032), 'polymer', [0, -0.006, 0.03])
    p.box(0.006, 0.004, 0.056, 'gunblack', [0, -0.028, -0.04]); p.box(0.004, 0.018, 0.004, 'gunmetal', [0, -0.016, -0.03])
    // Klappschaft: zwei Streben und Schulterstück
    for (const y of [0.06, 0.012]) p.add(cylZ(0.005, 0.005, 0.2, 8), 'gunmetal', [0, y, 0.15])
    p.add(roundBox(0.026, 0.1, 0.018, 0.006), 'polymer', [0, 0.02, 0.255]); p.box(0.04, 0.05, 0.02, 'gunblack', [0, 0.04, 0.06])
    const ext = a.includes('erweitertes_magazin'), L = ext ? 0.27 : 0.18
    p.add(profile([[-0.018, 0.012], [0.02, 0.012], [0.012, -L * 0.5], [-0.004, -L], [-0.04, -L + 0.008], [-0.024, -L * 0.5]], 0.025), 'gunblack', [0, -0.012, -0.125], [], { group: 'mag' })
    if (a.includes('schnellmagazin')) lasche(p, -0.012 - L, -0.146)
    if (a.includes('griff')) { p.add(cylY(0.014, 0.016, 0.075, 10), 'polymer', [0, -0.018, -0.3]); p.box(0.022, 0.01, 0.028, 'gunblack', [0, 0.016, -0.3]) }
    const laser = a.includes('laser') ? laserBox(p, 0.038, 0.042, -0.3) : null
    return { muzzle: new THREE.Vector3(0, my, mz), eject: new THREE.Vector3(0.03, 0.054, -0.06), laser, sightY: a.includes('rotpunkt') ? 0.118 : 0.114, left: new THREE.Vector3(-0.005, 0.0, -0.275), hip: [0.145, -0.155, -0.34], adsZ: -0.24 }
  },
  // Leichtes MG: schwerer Lauf mit Kühlschlitzen, Trommelkasten links unten, Zweibein, Tragegriff, breiter Schaft
  mg(p, a) {
    const my = 0.05
    p.add(roundBox(0.07, 0.078, 0.34, 0.008), 'gunmetal', [0, 0.042, -0.1])
    p.add(roundBox(0.062, 0.012, 0.22, 0.004), 'gunblack', [0, 0.085, -0.1]) // Deckel
    p.box(0.014, 0.026, 0.06, 'gunblack', [0.037, 0.05, -0.08])
    p.add(roundBox(0.066, 0.056, 0.2, 0.012), 'polymer', [0, 0.034, -0.37])
    for (let i = 0; i < 5; i++) for (const s of [-1, 1]) p.box(0.004, 0.022, 0.016, 'gunblack', [s * 0.033, 0.04, -0.3 - i * 0.034])
    p.add(cylZ(0.014, 0.016, 0.42, 14), 'gunmetal', [0, my, -0.66])
    for (let i = 0; i < 7; i++) p.add(cylZ(0.019, 0.019, 0.006, 14), 'gunblack', [0, my, -0.5 - i * 0.03])
    p.add(cylZ(0.008, 0.008, 0.24, 10), 'gunblack', [0, 0.02, -0.58]) // Gasrohr
    rail(p, 0.24, 0.093, -0.1)
    // Zweibein, angeklappt
    for (const s of [-1, 1]) { p.add(cylZ(0.006, 0.006, 0.24, 8), 'gunblack', [s * 0.022, 0.004, -0.62], [0.03, s * 0.04, 0]); p.box(0.018, 0.008, 0.02, 'polymer', [s * 0.026, 0.0, -0.5]) }
    let mz = -0.93
    if (a.includes('muendungsbremse')) mz = bremse(p, -0.865, my, 0.021)
    else p.add(cylZ(0.021, 0.015, 0.07, 10), 'gunblack', [0, my, -0.895])
    if (a.includes('rotpunkt')) rotpunkt(p, 0.136, -0.12, 0.102)
    else {
      p.box(0.02, 0.05, 0.014, 'gunblack', [0, 0.083, -0.6]); p.box(0.008, 0.014, 0.01, 'gunblack', [0, 0.113, -0.6])
      p.add(new THREE.TorusGeometry(0.0145, 0.0014, 10, 36), 'gunblack', [0, 0.133, -0.6])
      p.box(0.0026, 0.0135, 0.003, 'gunblack', [0, 0.1252, -0.6]); dotAt(p, 0.133, -0.599, 0.0015)
      ringSight(p, 0.133, -0.02, 0.102)
    }
    p.add(profile([[0.02, 0.005], [-0.025, 0.005], [-0.02, -0.03], [0.035, -0.12], [0.075, -0.11], [0.04, -0.005]], 0.036), 'polymer', [0, -0.004, 0.04])
    p.box(0.006, 0.004, 0.06, 'gunblack', [0, -0.026, -0.035]); p.box(0.004, 0.02, 0.004, 'gunmetal', [0, -0.014, -0.025])
    p.add(profile([[0.06, 0.075], [0.31, 0.07], [0.34, 0.05], [0.34, -0.08], [0.3, -0.085], [0.16, -0.02], [0.06, 0.0]], 0.05), 'polymer', [0, 0, 0])
    p.box(0.054, 0.13, 0.014, 'gunblack', [0, -0.005, 0.34])
    // Munitionskasten + Gurtstück (geht beim Nachladen mit raus)
    const ext = a.includes('erweitertes_magazin'), kh = ext ? 0.15 : 0.11, m = { group: 'mag' }
    p.add(roundBox(0.1, kh, 0.13, 0.01), 'grenade', [-0.02, -0.012 - kh / 2, -0.13], [], m)
    p.box(0.104, 0.01, 0.134, 'gunblack', [-0.02, -0.016, -0.13], [], m)
    for (let i = 0; i < 6; i++) p.add(cylZ(0.0052, 0.0052, 0.05, 8), 'brass', [-0.066 + i * 0.0035, -0.008 + i * 0.0115, -0.1], [], m)
    if (a.includes('schnellmagazin')) p.box(0.02, 0.04, 0.02, 'tan', [-0.02, -0.02 - kh, -0.13], [], m)
    if (a.includes('griff')) { p.add(cylY(0.016, 0.018, 0.1, 10), 'polymer', [0, -0.04, -0.38]); p.box(0.026, 0.012, 0.03, 'gunblack', [0, 0.006, -0.38]) }
    return { muzzle: new THREE.Vector3(0, my, mz), eject: new THREE.Vector3(0.045, 0.045, -0.08), laser: null, sightY: a.includes('rotpunkt') ? 0.136 : 0.133, left: new THREE.Vector3(-0.005, -0.008, -0.37), hip: [0.16, -0.18, -0.35], adsZ: -0.24 }
  },
  // Präzisionsgewehr (Halbautomat): langer freischwingender Lauf, Lochschaft vorn, sandfarbener Schaft mit Wangenauflage
  dmr(p, a) {
    const my = 0.048
    p.add(roundBox(0.054, 0.064, 0.3, 0.008), 'gunmetal', [0, 0.046, -0.1])
    p.add(roundBox(0.05, 0.038, 0.22, 0.006), 'gunblack', [0, 0.005, -0.08])
    p.box(0.012, 0.022, 0.055, 'gunblack', [0.029, 0.055, -0.06])
    p.add(roundBox(0.056, 0.056, 0.36, 0.018), 'tan', [0, 0.046, -0.43])
    for (let i = 0; i < 7; i++) for (const s of [-1, 1]) p.box(0.004, 0.012, 0.03, 'gunblack', [s * 0.0275, 0.046, -0.29 - i * 0.045])
    rail(p, 0.66, 0.081, -0.28)
    p.add(cylZ(0.0115, 0.0125, 0.3, 14), 'gunmetal', [0, my, -0.74])
    let mz = -0.9
    if (a.includes('schalldaempfer')) mz = suppressor(p, -0.885, my, 0.021, 0.2)
    else if (a.includes('muendungsbremse')) mz = bremse(p, -0.885, my, 0.018)
    else { p.add(cylZ(0.016, 0.014, 0.05, 8), 'gunblack', [0, my, -0.905]); mz = -0.93 }
    const fern = a.includes('zielfernrohr')
    if (fern) scope(p, 0.13, -0.13, 0.25, 0.018, 0.028)
    else if (a.includes('rotpunkt')) rotpunkt(p, 0.124, -0.1, 0.09)
    else {
      p.box(0.022, 0.012, 0.016, 'gunblack', [0, 0.092, -0.57]); p.box(0.008, 0.014, 0.01, 'gunblack', [0, 0.104, -0.57])
      p.add(new THREE.TorusGeometry(0.0125, 0.0012, 10, 36), 'gunblack', [0, 0.124, -0.57])
      p.box(0.002, 0.0115, 0.003, 'gunblack', [0, 0.1172, -0.57]); dotAt(p, 0.124, -0.569, 0.0012)
      ringSight(p, 0.124, -0.02, 0.09, 0.0165)
    }
    p.add(profile([[0.02, 0.005], [-0.025, 0.005], [-0.02, -0.03], [0.03, -0.12], [0.072, -0.112], [0.04, -0.005]], 0.034), 'polymer', [0, -0.008, 0.03])
    p.box(0.006, 0.004, 0.06, 'gunblack', [0, -0.03, -0.045]); p.box(0.004, 0.02, 0.004, 'gunmetal', [0, -0.018, -0.035])
    p.add(cylZ(0.016, 0.016, 0.2, 12), 'gunblack', [0, 0.036, 0.14])
    p.add(profile([[0.1, 0.066], [0.34, 0.066], [0.36, 0.05], [0.36, -0.085], [0.31, -0.09], [0.17, -0.02], [0.1, 0.005]], 0.046), 'tan', [0, 0, 0])
    p.add(roundBox(0.036, 0.016, 0.13, 0.007), 'polymer', [0, 0.072, 0.22]); p.box(0.05, 0.14, 0.014, 'gunblack', [0, -0.01, 0.362])
    const ext = a.includes('erweitertes_magazin'), L = ext ? 0.2 : 0.13
    p.add(profile([[-0.04, 0.012], [0.036, 0.012], [0.044, -L], [-0.032, -L - 0.008]], 0.032), 'gunblack', [0, -0.018, -0.15], [], { group: 'mag' })
    if (a.includes('schnellmagazin')) lasche(p, -0.026 - L, -0.144)
    return { muzzle: new THREE.Vector3(0, my, mz), eject: new THREE.Vector3(0.035, 0.05, -0.06), laser: null, sightY: fern ? 0.13 : 0.124, left: new THREE.Vector3(-0.005, 0.0, -0.4), hip: [0.15, -0.165, -0.36], adsZ: fern ? -0.17 : -0.24 }
  },
  raketenwerfer(p, a) {
    p.add(cylZ(0.055, 0.055, 1.0, 20, true), 'grenade', [0, 0.08, -0.25])
    for (const z of [-0.74, 0.24]) p.add(cylZ(0.064, 0.064, 0.05, 20), 'gunblack', [0, 0.08, z])
    p.add(cylZ(0.05, 0.05, 0.98, 16), 'gunblack', [0, 0.08, -0.25], [], { scale: [0.98, 0.98, 1] })
    p.box(0.032, 0.11, 0.045, 'polymer', [0, -0.03, 0.0], [-0.25, 0, 0]); p.box(0.03, 0.09, 0.04, 'polymer', [0, -0.02, -0.32])
    // Offenes Ringvisier links am Rohr (durchsehen statt auf einen Block schauen), Leuchtpunkt in der Mitte
    p.box(0.03, 0.012, 0.12, 'gunblack', [-0.07, 0.076, -0.15]); for (const z of [-0.1, -0.2]) p.add(new THREE.TorusGeometry(0.022, 0.0018, 10, 40), 'gunblack', [-0.075, 0.105, z])
    p.box(0.0016, 0.022, 0.002, 'gunblack', [-0.075, 0.093, -0.2]); dotAt(p, 0.105, -0.199, 0.0012, -0.075)
    if (a.includes('griff')) p.add(cylY(0.016, 0.018, 0.09, 10), 'polymer', [0, -0.0, -0.45])
    p.add(new THREE.ConeGeometry(0.045, 0.16, 14).rotateX(-PI / 2), 'warhead', [0, 0.08, -0.83], [], { group: 'rocket' })
    p.add(cylZ(0.045, 0.045, 0.06, 14), 'warhead', [0, 0.08, -0.73], [], { group: 'rocket' })
    return { muzzle: new THREE.Vector3(0, 0.08, -0.78), eject: null, laser: null, sightY: 0.105, sightX: -0.075, left: new THREE.Vector3(-0.005, -0.02, -0.32), hip: [0.17, -0.2, -0.32], adsZ: -0.2 }
  },
  granate(p) {
    const pts = []; for (let i = 0; i <= 10; i++) { const t = i / 10 * PI; pts.push(new THREE.Vector2(Math.sin(t) * 0.032 * (1 + 0.1 * Math.sin(t * 6)), -Math.cos(t) * 0.04)) }
    p.add(new THREE.LatheGeometry(pts, 14), 'grenade', [0, 0.03, -0.03], [], { group: 'nade' })
    p.add(cylY(0.012, 0.012, 0.02, 10), 'gunmetal', [0, 0.078, -0.03], [], { group: 'nade' })
    p.box(0.012, 0.006, 0.07, 'gunmetal', [0, 0.065, -0.0], [0.4, 0, 0], { group: 'nade' })
    p.add(new THREE.TorusGeometry(0.012, 0.0025, 6, 14), 'gunmetal', [0.022, 0.082, -0.03], [0, PI / 2, 0], { group: 'nade' })
    return { muzzle: new THREE.Vector3(0, 0.03, -0.03), eject: null, laser: null, sightY: 0.05, left: null, hip: [0.16, -0.17, -0.3], adsZ: -0.3 }
  },
}

// Arme: Ärmel (zum Ellbogen hin dicker, Bündchen) + Handschuh von der Hand nach hinten unten (aus dem Bild heraus)
function arm(p, hand, elbow, group = 'base') {
  const d = new THREE.Vector3().subVectors(elbow, hand), len = d.length()
  const q = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), d.clone().normalize()), e = new THREE.Euler().setFromQuaternion(q)
  const g = new THREE.CylinderGeometry(0.06, 0.04, len - 0.06, 12); g.translate(0, 0.06 + (len - 0.06) / 2, 0) // Unterarm im Ärmel
  p.add(g, 'sleeve', [hand.x, hand.y, hand.z], [e.x, e.y, e.z], { group })
  const cuff = new THREE.CylinderGeometry(0.043, 0.043, 0.03, 12); cuff.translate(0, 0.075, 0)                // Bündchen
  p.add(cuff, 'sleeve', [hand.x, hand.y, hand.z], [e.x, e.y, e.z], { group })
  const c = new THREE.CylinderGeometry(0.036, 0.031, 0.06, 10); c.translate(0, 0.035, 0)                     // Handgelenk
  p.add(c, 'glove', [hand.x, hand.y, hand.z], [e.x, e.y, e.z], { group })
  p.add(roundBox(0.055, 0.032, 0.095, 0.012), 'glove', [hand.x, hand.y, hand.z], [e.x, e.y, e.z], { group }) // Handfläche
}
// Stützhand am Vorderschaft: Finger legen sich rechts um den Schaft, Daumen oben links (sichtbar statt „Stock“)
function grip(p, at, group = 'base') {
  for (let i = 0; i < 4; i++) p.add(roundBox(0.017, 0.019, 0.019, 0.007), 'glove', [at.x + 0.037, at.y + 0.028 - i * 0.002, at.z - 0.032 + i * 0.021], [0, 0, -0.25], { group })
  p.add(roundBox(0.03, 0.016, 0.085, 0.007), 'glove', [at.x + 0.018, at.y + 0.008, at.z - 0.001], [0, 0, -0.6], { group }) // Fingerglieder unten
  p.add(roundBox(0.016, 0.017, 0.05, 0.007), 'glove', [at.x - 0.03, at.y + 0.05, at.z - 0.025], [0, 0.15, 0.2], { group }) // Daumen
}

export function buildGun(id, attach = [], style) {
  const p = new Parts()
  const info = BUILD[id](p, attach)
  // Hände
  arm(p, new THREE.Vector3(0.0, -0.03, 0.035), new THREE.Vector3(0.12, -0.2, 0.36))
  if (info.left) {
    arm(p, info.left.clone().add(new THREE.Vector3(-0.012, -0.02, 0)), info.left.clone().add(new THREE.Vector3(-0.2, -0.22, 0.3)), info.leftGroup || 'base')
    if (!info.twoHand && id !== 'raketenwerfer') grip(p, info.left, info.leftGroup || 'base')
  }
  // Hüft-Haltung etwas weiter rechts/unten: mehr freie Sicht (Visier-Lage beim Zielen bleibt gleich)
  info.hip = [info.hip[0] + 0.016, info.hip[1] - 0.016, info.hip[2]]
  const root = new THREE.Group(); root.name = 'gun:' + id
  const groups = {}
  for (const [grp, list] of Object.entries(p.merged())) {
    const g = grp === 'base' ? root : (groups[grp] = new THREE.Group())
    if (g !== root) { g.name = grp; root.add(g) }
    for (const [geo, key] of list) { const m = fmesh(geo, key, style); m.castShadow = false; m.receiveShadow = false; m.frustumCulled = false; g.add(m) }
  }
  // Mündungsfeuer: zwei gekreuzte Sterne + Scheibe, additiv
  const fl = new THREE.Group(); fl.position.copy(info.muzzle); fl.visible = false
  const star = new THREE.PlaneGeometry(0.16, 0.16)
  const sg = new THREE.BufferGeometry(); {
    const pts = [], n = 7
    for (let i = 0; i < n; i++) { const a0 = i / n * PI * 2, a1 = (i + 0.5) / n * PI * 2, a2 = (i + 1) / n * PI * 2; pts.push(0, 0, 0, Math.cos(a0) * 0.03, Math.sin(a0) * 0.03, 0, Math.cos(a1) * 0.1, Math.sin(a1) * 0.1, 0, 0, 0, 0, Math.cos(a1) * 0.1, Math.sin(a1) * 0.1, 0, Math.cos(a2) * 0.03, Math.sin(a2) * 0.03, 0) }
    sg.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3))
  }
  const front = fmesh(sg, 'flash', style); fl.add(front)
  for (const ry of [PI / 2, 0]) { const s = fmesh(star, 'flash', style); s.rotation.set(0, ry, 0); s.position.z = -0.06; s.scale.set(ry ? 1.2 : 0.4, 0.5, 1); fl.add(s) }
  fl.traverse(o => { o.frustumCulled = false; o.castShadow = false })
  root.add(fl)
  root.userData = { id, info, groups, flash: fl }
  return root
}

// Gegner-Gewehr / Wurf-Granate / Rakete für die Welt (klein, ein Mesh je Material)
export function buildProjectile(kind, style) {
  const p = new Parts()
  if (kind === 'granate') { BUILD.granate(p) } else {
    p.add(cylZ(0.045, 0.045, 0.5, 12), 'grenade', [0, 0, 0.05]); p.add(new THREE.ConeGeometry(0.045, 0.18, 12).rotateX(-PI / 2), 'warhead', [0, 0, -0.29])
    for (let i = 0; i < 4; i++) p.box(0.004, 0.08, 0.1, 'gunblack', [0, 0, 0.27], [0, 0, i * PI / 4])
  }
  const g = new THREE.Group()
  for (const list of Object.values(p.merged())) for (const [geo, key] of list) { const m = fmesh(geo, key, style); m.castShadow = true; g.add(m) }
  return g
}
