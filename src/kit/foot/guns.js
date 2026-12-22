// Prozedurale Waffen für die Ego-Ansicht (Meter, vorne = −Z, Ursprung = Griff der Schusshand).
// Jede Waffe: verschmolzene Meshes je Material + bewegliche Teile (Magazin, Vorderschaft, Verschluss, Abzug, Spannhebel, Rakete)
// + Anker: muzzle (Mündung), eject (Hülsenauswurf), laser, sightY (Visierlinie), hand (Lage der beiden Hände).
// Bauteile in waffenteile.js, Hände und Ärmel in haende.js.
import * as THREE from 'three/webgpu'
import { Parts, roundBox, profile, cylZ, cylY, fase, platte, strang, ring, haut, dreh, knopf, grobGebaut } from './parts.js'
import { fmesh } from './mats.js'
import { PI, V, schiene, griffstueck, abzug, handschutz, magazin, patrone, lauf, feuerdaempfer, mbremse, daempfer, punkt, kimme, korn, rotpunkt, fernrohr, laserBox, stift, vordergriff, schulterstuetze, wickel, stoffband, zeichen } from './waffenteile.js'

const R = V(1, 0, 0), H = V(0, 1, 0)
// Hand am Pistolengriff (rechts): Mitte des Griffs, Finger nach vorn, Handfläche nach links
const RECHTS = (y = -0.036, z = 0.05) => ({ m: [0.003, y, z], finger: [-0.24, 0.12, -1], flaeche: [-1, 0, 0.16], abstand: [0.078, 0.031], haltung: 'pistole' })
// Linke Hand: am Vordergriff (Stab senkrecht) oder von unten am Schaft
const L_GRIFF = (y, z) => ({ m: [0, y, z], finger: [0.3, 0.04, -1], flaeche: [1, 0.05, 0.12], abstand: [0.086, 0.03], haltung: 'griff' })
const L_SCHAFT = (y, z, r = 0.0245) => ({ m: [-0.004, y, z], finger: [0.75, 0.3, -0.62], flaeche: [-0.2, 1, 0.1], abstand: [0.076, 0.022 + r * 0.62], haltung: 'schaft' })
const L_MAG = (y, z) => ({ m: [0, y, z], finger: [0.34, 0.2, -1], flaeche: [1, 0.12, 0.2], abstand: [0.082, 0.034], haltung: 'magazin' })

// Auswurffenster rechts mit sichtbarem Verschluss (Gruppe 'verschluss' läuft beim Schuss nach hinten)
function fenster(p, x, y, z, l = 0.062, h = 0.019) {
  const o = [[-l / 2 - 0.004, -h / 2 - 0.004], [l / 2 + 0.004, -h / 2 - 0.004], [l / 2 + 0.004, h / 2 + 0.003], [-l / 2 - 0.004, h / 2 + 0.003]], i = [[-l / 2, -h / 2], [l / 2, -h / 2], [l / 2, h / 2], [-l / 2, h / 2]]
  p.add(platte(o, 0.0024, { b: 0.0006, loecher: [i] }), 'stahl', [x + 0.0008, y, z]); p.add(fase(0.0006, h, l, 0.0001), 'gummi', [x - 0.0015, y, z])
  p.add(roundBox(0.006, h * 0.86, l * 0.92, 0.0026), 'blank', [x - 0.0012, y, z], [], { group: 'verschluss' })
  p.add(platte([[-l / 2, -0.014], [l / 2, -0.014], [l / 2, 0], [-l / 2, 0]], 0.0016, { b: 0.0004 }), 'stahl', [x + 0.0035, y - h / 2 - 0.003, z], [0, 0, -0.35]) // Staubschutzklappe, offen
}
// Gehäuse aus zwei gefrästen Hälften, mit Bolzen, Wählhebel, Verschlussfang und Spannhebel links (für den Spieler sichtbar)
function gehaeuse(p, { hinten = 0.058, vorn = -0.17, oben = 0.081, b = 0.038, key = 'stahl', schacht = [-0.176, -0.098], tief = -0.042 } = {}) {
  const y = 0.031
  // obere Hälfte
  p.add(platte([[vorn, y], [hinten, y], [hinten, 0.062], [hinten - 0.012, oben - 0.004], [vorn + 0.004, oben - 0.004], [vorn, oben - 0.012]], b, { b: 0.0036, seg: 2 }), key)
  p.add(fase(0.0215, 0.006, hinten - vorn - 0.016, 0.001), key, [0, oben - 0.003, (hinten + vorn) / 2])
  // untere Hälfte mit Magazinschacht
  p.add(platte([[schacht[0], y + 0.005], [schacht[0] - 0.003, tief], [schacht[1] + 0.003, tief + 0.004], [schacht[1] + 0.012, -0.0055], [0.022, -0.0065], [0.056, 0.012], [hinten - 0.006, y + 0.005]], b * 0.93, { b: 0.003, seg: 2 }), key)
  p.add(platte([[schacht[0] - 0.004, tief + 0.006], [schacht[0] - 0.007, tief - 0.004], [schacht[1] + 0.007, tief], [schacht[1] + 0.005, tief + 0.01]], b * 1.02, { b: 0.0016 }), key) // Schacht-Trichter
  for (const s of [-1, 1]) { // Felder und Verstärkungen
    const x = s * b * 0.5
    p.add(platte([[schacht[0] + 0.01, 0.02], [schacht[1] - 0.012, 0.02], [schacht[1] - 0.008, tief + 0.018], [schacht[0] + 0.006, tief + 0.014]], 0.0016, { b: 0.0006 }), key, [x * 0.955, 0, 0])
    for (const [yy, z, r] of [[0.014, 0.012, 0.0034], [0.018, 0.047, 0.0034], [0.02, -0.092, 0.003], [0.052, vorn + 0.014, 0.0026], [0.004, -0.052, 0.0022]]) stift(p, x * (yy > 0.031 ? 1 : 0.95), yy, z, r)
p.add(fase(0.0006, 0.0018, hinten - vorn - 0.05, 0.0002), 'gummi', [x, 0.0395, (hinten + vorn) / 2 - 0.01])
  }
  // Wählhebel links mit Stellungen
  p.add(knopf([[-0.0008, 0.0064], [-0.0008, 0.0072], [0.0024, 0.0066]], 16).rotateY(-PI / 2), 'schwarz', [-b * 0.475, 0.0135, 0.031])
  p.add(platte([[0.0025, -0.0034], [0.0025, 0.0034], [-0.0155, 0.0022], [-0.0155, -0.0022]], 0.0032, { b: 0.0008 }), 'schwarz', [-b * 0.475 - 0.0028, 0.0135, 0.031], [-0.35, 0, 0])
  punkt(p, 0.0262, 0.0185, 0.0011, -b * 0.468 - 0.0003)
  // Verschlussfang links, Magazinknopf rechts
  p.add(platte([[-0.0055, -0.014], [0.0055, -0.014], [0.0055, -0.004], [0.0025, 0], [0.0025, 0.012], [-0.0035, 0.012], [-0.0055, 0]], 0.0036, { b: 0.0008 }), 'schwarz', [-b * 0.49, 0.013, -0.077])
  p.add(cylY(0.0048, 0.005, 0.004, 14), 'schwarz', [b * 0.49, 0.008, -0.074], [0, 0, PI / 2]); p.add(platte([[-0.012, 0.004], [0.004, 0.006], [0.004, -0.007], [-0.012, -0.006]], 0.0022, { b: 0.0006 }), key, [b * 0.48, 0.008, -0.081])
}
// Spannhebel links in seiner Führung (Gruppe 'spann')
function spannhebel(p, x, y, z, l = 0.075) {
  p.add(fase(0.003, 0.0075, l + 0.02, 0.0008), 'gummi', [x + 0.0008, y, z + l / 2]); for (const s of [-1, 1]) p.add(fase(0.0036, 0.0016, l + 0.022, 0.0005), 'stahl', [x, y + s * 0.0046, z + l / 2])
  p.add(fase(0.009, 0.0058, 0.012, 0.001), 'schwarz', [x - 0.004, y, z], [], { group: 'spann' })
  p.add(knopf([[-0.0095, 0.0034], [-0.0085, 0.0052], [0.006, 0.0058], [0.0085, 0.0046], [0.0095, 0.003]], 16).rotateY(PI / 2), 'schwarz', [x - 0.0155, y, z], [], { group: 'spann' })
}
const riemenoese = (p, x, y, z) => { p.add(new THREE.TorusGeometry(0.0085, 0.0014, 8, 18), 'blank', [x, y - 0.009, z], [0, PI / 2, 0]); p.add(cylY(0.0034, 0.0034, 0.006, 10), 'schwarz', [x, y, z], [0, 0, PI / 2]) }
// Gravur links am Gehäuse: feine Striche und Rauten (keine echte Marke)
function gravur(p, x, y, z, k = 1) {
  const s = [[0, 7], [8.5, 4], [14, 9], [24, 3], [28, 6], [35.5, 2.5]]
  for (const [a, l] of s) p.add(fase(0.0002, 0.0022 * k, l * 0.00062 * k, 0.00005), 'beschlag', [x, y, z - (a + l / 2) * 0.00075 * k])
  for (let i = 0; i < 9; i++) p.add(fase(0.0002, 0.0014 * k, 0.0008 * k, 0.00005), 'beschlag', [x, y - 0.0042 * k, z - i * 0.0019 * k])
}
const optik = (p, a, o) => { // Visier-Auswahl: Fernrohr, Rotpunkt oder Kimme und Korn; Rückgabe = Visierlinie
  if (a.includes('zielfernrohr') && o.fern) { fernrohr(p, o.fern[0], o.fern[1], o.base, ...(o.fern[2] || [])); return o.fern[0] }
  if (a.includes('rotpunkt')) { rotpunkt(p, o.rot[0], o.rot[1], o.base); return o.rot[0] }
  kimme(p, o.y, o.kimme, o.base, o.r); korn(p, o.y, o.korn, o.kornBase ?? o.base, o.kr); return o.y
}

const BUILD = {
  // Sturmgewehr: kurzer Karabiner, anthrazit gefrästes Gehäuse, sandfarbener Achteck-Handschutz mit freiem Lauf
  gewehr(p, a) {
    const my = 0.05
    gehaeuse(p); fenster(p, 0.019, 0.055, -0.062)
    schiene(p, 0.05, -0.17, 0.0805); schiene(p, -0.17, -0.44, 0.0805)
    handschutz(p, -0.172, -0.442, my, { r: 0.0265 })
    p.add(fase(0.017, 0.006, 0.268, 0.001), 'sand', [0, my + 0.0275, -0.307])
    p.add(cylZ(0.0042, 0.0042, 0.24, 10), 'blank', [0, my + 0.0145, -0.3]) // Gasrohr
    p.add(roundBox(0.021, 0.034, 0.03, 0.005), 'schwarz', [0, my + 0.006, -0.418]); lauf(p, -0.16, -0.505, my, 0.0092)
    spannhebel(p, -0.0205, 0.0655, -0.158)
    let mz
    if (a.includes('schalldaempfer')) mz = daempfer(p, -0.496, my)
    else if (a.includes('muendungsbremse')) mz = mbremse(p, -0.498, my)
    else mz = feuerdaempfer(p, -0.498, my)
    const sightY = optik(p, a, { y: 0.1215, base: 0.09, kimme: 0.022, korn: -0.415, rot: [0.1215, -0.055], fern: [0.127, -0.055] })
    griffstueck(p, -0.004, 0.036); abzug(p, -0.0055, -0.014)
    schulterstuetze(p, 0.058, 0.262, 0.046)
    const ext = a.includes('erweitertes_magazin'), l = ext ? 0.215 : 0.152
    magazin(p, -0.03, -0.137, { l, bogen: ext ? 0.52 : 0.38, zugl: a.includes('schnellmagazin') })
    wickel(p, 'klebeband', -0.436, -0.402, my, 0.0535, 0.0535, { e: 2.9 }); stoffband(p, 0.172, 0.047, 0.0305, 0.032, { l: 0.026 }); wickel(p, 'isolier', 0.112, 0.126, 0.046, 0.0244, 0.0244, { lagen: 1 })
    zeichen(p, -0.0191, 0.0545, -0.02, 0.04)
    gravur(p, -0.0181, 0.0245, -0.108); riemenoese(p, -0.0195, 0.034, 0.052)
    if (a.includes('griff')) vordergriff(p, my - 0.0275, -0.345)
    else { schiene(p, -0.27, -0.39, my - 0.0265, { rz: PI }) }
    const laser = a.includes('laser') ? laserBox(p, 0.0375, my, -0.39) : null
    return { muzzle: V(0, my, mz), eject: V(0.024, 0.057, -0.062), laser, sightY, hand: { rechts: RECHTS(), links: a.includes('griff') ? L_GRIFF(my - 0.076, -0.34) : L_SCHAFT(my - 0.012, -0.31, 0.028), mag: L_MAG(-0.1, -0.145), spann: { m: [-0.032, 0.0655, -0.158], finger: [0.55, -0.12, -0.85], flaeche: [0.35, -0.95, 0.1], abstand: [0.108, 0.034], haltung: 'haken' } }, hip: [0.098, -0.142, -0.365], adsZ: a.includes('zielfernrohr') ? -0.13 : -0.2 }
  },
  // Pistole: kantiger Schlitten mit Greifrillen, Schiene unter dem Lauf, rauer Griff
  pistole(p, a) {
    const sl = { group: 'slide' }, y = 0.0525, z0 = 0.036, z1 = -0.152
    p.add(strang([[-0.0132, -0.0135], [0.0132, -0.0135], [0.0132, 0.006], [0.0088, 0.0125], [-0.0088, 0.0125], [-0.0132, 0.006]], z0 - z1, { b: 0.0014 }), 'stahl', [0, y, (z0 + z1) / 2], [], sl)
    for (const s of [-1, 1]) {
      for (let i = 0; i < 7; i++) p.add(fase(0.0014, 0.0175, 0.0022, 0.0004), 'schwarz', [s * 0.0133, y - 0.003, 0.03 - i * 0.0048], [0.22, 0, 0], sl)
      for (let i = 0; i < 4; i++) p.add(fase(0.0014, 0.0165, 0.0022, 0.0004), 'schwarz', [s * 0.0133, y - 0.0035, -0.122 - i * 0.0048], [0.22, 0, 0], sl)
    }
    p.add(platte([[-0.082, -0.002], [-0.036, -0.002], [-0.036, 0.0128], [-0.082, 0.0128]], 0.0014, { b: 0.0004 }), 'blank', [0.0128, y, 0], [], sl) // Lauf im Auswurffenster
    p.add(fase(0.0165, 0.0012, 0.044, 0.0004), 'blank', [0, y + 0.0122, -0.059], [], sl)
    p.add(dreh([[z1 + 0.004, 0.0078], [z1 - 0.0036, 0.0074], [z1 - 0.0036, 0.0052], [z1 + 0.004, 0.005]], 18), 'blank', [0, y - 0.0005, 0]); p.add(cylZ(0.005, 0.005, 0.001, 12), 'gummi', [0, y - 0.0005, z1 + 0.002])
    p.add(dreh([[z1 + 0.002, 0.0042], [z1 - 0.0008, 0.004]], 12), 'schwarz', [0, y - 0.0112, 0]) // Federführung
    // Rahmen mit Staubschutz und Schiene
    p.add(platte([[-0.142, 0.0385], [-0.142, 0.0245], [-0.066, 0.02], [-0.03, 0.014], [0.03, 0.014], [0.052, 0.031], [0.05, 0.0385]], 0.0245, { b: 0.0024, seg: 2 }), 'kunst')
    for (let i = 0; i < 3; i++) p.add(fase(0.0215, 0.003, 0.0062, 0.0006), 'kunst', [0, 0.021, -0.132 + i * 0.013])
    p.add(platte([[0.036, 0.034], [0.058, 0.037], [0.066, 0.031], [0.052, 0.022]], 0.02, { b: 0.002 }), 'kunst') // Biberschwanz
    griffstueck(p, 0.012, 0.021, { key: 'kunst', l: 0.098, b: 0.0285, neig: 0.3 }); abzug(p, 0.016, -0.033, { key: 'kunst', b: 0.011, l: 0.062, t: 0.028 })
    p.add(platte([[-0.022, 0], [0.012, 0.0008], [0.016, 0.0035], [-0.018, 0.0042]], 0.0028, { b: 0.0006 }), 'schwarz', [-0.0142, 0.0325, -0.012]); stift(p, -0.0125, 0.027, -0.03, 0.0024); stift(p, -0.0125, 0.0235, 0.024, 0.0022)
    p.add(cylY(0.0042, 0.0042, 0.003, 12), 'schwarz', [-0.0138, 0.0045, -0.002], [0, 0, PI / 2])
    gravur(p, -0.0134, y + 0.0015, -0.045, 0.8); zeichen(p, -0.0134, y - 0.001, -0.088, 0.019, sl)
    // Korn und Kimme: Oberkanten gleich hoch, drei Leuchtpunkte in einer Reihe auf der Visierlinie
    const sy = 0.0745, top = y + 0.0125
    p.add(platte([[-0.006, top - 0.001], [0.005, top - 0.001], [0.0035, sy + 0.0028], [-0.0035, sy + 0.0028]], 0.0036, { b: 0.0004 }), 'schwarz', [0, 0, -0.139], [], sl); punkt(p, sy, -0.1352, 0.00115, 0, sl)
    for (const s of [-1, 1]) { p.add(platte([[-0.006, top - 0.001], [0.006, top - 0.001], [0.006, sy + 0.0028], [0, sy + 0.0028]], 0.0064, { b: 0.0005 }), 'schwarz', [s * 0.0069, 0, 0.023], [], sl); punkt(p, sy, 0.0292, 0.0009, s * 0.0069, sl) }
    p.add(fase(0.02, 0.0042, 0.012, 0.0005), 'schwarz', [0, top + 0.0012, 0.023], [], sl)
    // Magazin
    const o = { group: 'mag' }, ax = V(0, -Math.cos(0.3), Math.sin(0.3)), P = t => V(0, 0.012, 0.021).addScaledVector(ax, t), ext = a.includes('erweitertes_magazin')
    const m0 = P(0.05); p.add(roundBox(0.021, 0.1, 0.034, 0.003), 'stahl', [0, m0.y, m0.z], [0.3, 0, 0], o)
    const m1 = P(0.106 + (ext ? 0.014 : 0)); p.add(roundBox(0.0275, ext ? 0.034 : 0.0085, 0.047, 0.003), 'kunst', [0, m1.y, m1.z], [0.3, 0, 0], o)
    if (a.includes('schnellmagazin')) { const q = P(0.124 + (ext ? 0.022 : 0)); p.add(roundBox(0.018, 0.02, 0.006, 0.002), 'sand', [0, q.y, q.z], [0.3, 0, 0], o) }
    patrone(p, V(0, 0.0165, 0.004), 0.0046, 0.027, o)
    let mz = z1 - 0.004
    if (a.includes('schalldaempfer')) mz = daempfer(p, z1 - 0.003, y - 0.0005, 0.0155, 0.135)
    let sightY = sy
    if (a.includes('zielfernrohr')) { sightY = 0.0885; p.add(fase(0.024, 0.005, 0.044, 0.0012), 'schwarz', [0, top + 0.0015, -0.012], [], sl); for (const s of [-1, 1]) p.add(platte([[-0.008, 0.0665], [0.008, 0.0665], [0.003, 0.1005], [-0.008, 0.103]], 0.0026, { b: 0.0007 }), 'schwarz', [s * 0.0148, 0, -0.016], [], sl); p.add(platte([[-0.008, 0.1005], [0.004, 0.1005], [0.002, 0.1034], [-0.008, 0.1034]], 0.0322, { b: 0.0008 }), 'schwarz', [0, 0, -0.016], [], sl); p.add(new THREE.PlaneGeometry(0.027, 0.031), 'scheibe', [0, 0.0855, -0.02], [], sl); p.add(new THREE.SphereGeometry(0.0007, 10, 8), 'laser', [0, sightY, -0.016], [], sl) }
    const laser = a.includes('laser') ? laserBox(p, 0, 0.0075, -0.112) : null
    return { muzzle: V(0, y, mz), eject: V(0.015, 0.064, -0.055), laser, sightY, twoHand: true, hand: { rechts: RECHTS(-0.018, 0.037), links: { m: [-0.006, -0.03, 0.022], finger: [0.72, -0.12, -0.7], flaeche: [0.75, 0.05, 0.62], abstand: [0.09, 0.046], haltung: 'stuetz' }, mag: { ...L_MAG(-0.1, 0.055), haltung: 'magazin' }, spann: { m: [0, 0.075, 0.018], finger: [0.75, -0.1, -0.65], flaeche: [0.1, -1, 0], abstand: [0.095, 0.03], haltung: 'magazin' } }, hip: [0.085, -0.128, -0.33], adsZ: -0.33 }
  },
  // Vorderschaft-Repetierflinte: Stahl, dunkles Holz, gerippter Pumpgriff
  schrotflinte(p, a) {
    const my = 0.058, ext = a.includes('erweitertes_magazin'), pu = { group: 'pump' }
    p.add(platte([[-0.185, 0.012], [-0.185, 0.068], [-0.17, 0.0755], [0.018, 0.0755], [0.042, 0.066], [0.05, 0.04], [0.046, 0.006], [0.02, -0.004], [-0.15, -0.004]], 0.037, { b: 0.004, seg: 2 }), 'stahl')
    fenster(p, 0.0185, 0.05, -0.08, 0.068, 0.021)
    p.add(fase(0.021, 0.004, 0.056, 0.001), 'gummi', [0, -0.0035, -0.118]) // Ladeöffnung
    for (const [y, z] of [[0.012, -0.03], [0.012, 0.016], [0.05, -0.165]]) for (const s of [-1, 1]) stift(p, s * 0.0185, y, z, 0.003)
    lauf(p, -0.18, -0.62, my, 0.0125, 'stahl'); p.add(dreh([[-0.618, 0.0098], [-0.6215, 0.0132], [-0.612, 0.0138]], 20), 'schwarz', [0, my, 0]); p.add(cylZ(0.0092, 0.0092, 0.001, 14), 'gummi', [0, my, -0.6195])
    const rz = ext ? -0.61 : -0.5
    p.add(dreh([[-0.18, 0.0122], [rz + 0.01, 0.0122], [rz + 0.006, 0.0138], [rz - 0.012, 0.0138], [rz - 0.017, 0.0105]], 20), 'schwarz', [0, 0.0265, 0]); for (let i = 0; i < 10; i++) { const w = i * PI / 5; p.add(fase(0.0016, 0.0016, 0.016, 0.0004), 'schwarz', [Math.cos(w) * 0.0138, 0.0265 + Math.sin(w) * 0.0138, rz - 0.003]) }
    p.add(platte([[-0.006, 0.018], [0.006, 0.018], [0.006, 0.07], [-0.006, 0.07]], 0.012, { b: 0.002 }), 'schwarz', [0, 0, rz + 0.024])
    // belüftete Laufschiene
    p.add(fase(0.0085, 0.0024, 0.43, 0.0006), 'schwarz', [0, 0.0768, -0.4]); for (let i = 0; i < 11; i++) p.add(fase(0.005, 0.0056, 0.0075, 0.0006), 'schwarz', [0, 0.073, -0.2 - i * 0.04])
    let sightY
    if (a.includes('rotpunkt')) { schiene(p, 0.01, -0.13, 0.074); sightY = 0.1085; rotpunkt(p, sightY, -0.06, 0.0835) } else {
      sightY = 0.0935; kimme(p, sightY, -0.005, 0.0745, 0.0105)
      p.add(platte([[-0.014, 0.0765], [0.014, 0.0765], [0.002, 0.0895], [-0.006, 0.0895]], 0.0055, { b: 0.0007 }), 'schwarz', [0, 0, -0.605]); punkt(p, sightY - 0.001, -0.6035, 0.0022)
    }
    // Pumpgriff
    const S = []; for (let i = 0; i <= 26; i++) { const t = i / 26, r = i % 2 && i > 2 && i < 24 ? 0.0026 : 0, k = Math.min(1, Math.sin(Math.PI * Math.min(1, t * 6) / 2), Math.sin(Math.PI * Math.min(1, (1 - t) * 6) / 2)); S.push(ring(V(0, 0.0275, -0.255 - t * 0.165), R, H, 0.036 + 0.011 * k - r, 0.034 + 0.01 * k - r, 2.7, 24)) }
    p.add(haut(S, { wear: 0.15 }), 'holz', [], [], pu)
    for (const s of [-1, 1]) p.add(fase(0.003, 0.0075, 0.1, 0.0008), 'blank', [s * 0.0125, 0.0275, -0.215], [], pu)
    if (a.includes('griff')) vordergriff(p, 0.004, -0.345, 'kunst', 'pump')
    abzug(p, -0.004, -0.006, { b: 0.0125 })
    // Holzschaft mit Pistolengriff
    const holz = [[0.03, 0.034, 0.062, 0.032], [0.05, 0.026, 0.057, 0.033], [0.075, 0.012, 0.055, 0.0335], [0.105, 0.0, 0.056, 0.0335], [0.14, -0.006, 0.062, 0.034], [0.19, -0.0135, 0.076, 0.036], [0.25, -0.023, 0.096, 0.039], [0.295, -0.03, 0.112, 0.041], [0.302, -0.031, 0.11, 0.039]]
    p.add(haut(holz.map(([z, y, h, b]) => ring(V(0, y, z), R, H, b, h, 2.35, 28)), { wear: 0.08 }), 'holz')
    griffstueck(p, 0.0, 0.052, { key: 'holz', l: 0.086, b: 0.0325, neig: 0.52, einlage: 'holz' })
    wickel(p, 'klebeband', 0.082, 0.118, 0.006, 0.0338, 0.0565, { lagen: 3, e: 2.35 }); stoffband(p, 0.205, -0.016, 0.0372, 0.0815, { l: 0.034 }); zeichen(p, -0.0187, 0.044, 0.004, 0.026)
    p.add(platte([[0.301, 0.026], [0.314, 0.022], [0.3165, -0.03], [0.313, -0.086], [0.301, -0.088]], 0.041, { b: 0.003, seg: 2 }), 'gummi')
    // Patronenhalter links am Gehäuse: rote Hülsen, Blickfang
    p.add(fase(0.003, 0.03, 0.1, 0.001), 'gummi', [-0.0205, 0.034, -0.085])
    for (let i = 0; i < 4; i++) { p.add(cylY(0.0092, 0.0092, 0.046, 16), 'rot', [-0.0305, 0.041, -0.049 - i * 0.0235]); p.add(cylY(0.0096, 0.0098, 0.012, 16), 'brass', [-0.0305, 0.013, -0.049 - i * 0.0235]); p.add(fase(0.0035, 0.011, 0.0225, 0.001), 'gummi', [-0.0398, 0.03, -0.049 - i * 0.0235]) }
    // Patrone in der Ladehand (nur beim Nachladen sichtbar, hängt an der Hand)
    p.add(cylZ(0.0092, 0.0092, 0.046, 16), 'rot', [0, -0.012, -0.125], [], { group: 'patrone' }); p.add(cylZ(0.0098, 0.0096, 0.012, 16), 'brass', [0, -0.012, -0.097], [], { group: 'patrone' })
    const laser = a.includes('laser') ? laserBox(p, 0.03, 0.03, -0.2) : null
    return { muzzle: V(0, my, -0.625), eject: V(0.024, 0.05, -0.08), laser, sightY, leftGroup: 'pump', hand: { rechts: { ...RECHTS(-0.028, 0.074), finger: [-0.24, 0.02, -1] }, links: a.includes('griff') ? L_GRIFF(-0.045, -0.34) : L_SCHAFT(0.018, -0.335, 0.024), lade: { m: [0, -0.024, -0.11], finger: [0.35, 0.55, -0.75], flaeche: [0.2, 0.9, 0.35], abstand: [0.138, 0.022], haltung: 'patrone' } }, hip: [0.098, -0.14, -0.375], adsZ: -0.2 }
  },
  // Repetierbüchse: schwerer Lauf, sandfarbener Schaft mit Daumenloch, Kammerstängel
  scharfschuetze(p, a) {
    const my = 0.05
    p.add(knopf([[0.052, 0.012], [0.05, 0.0175], [-0.19, 0.0175], [-0.194, 0.0155]], 24), 'stahl', [0, my, 0]); fenster(p, 0.0165, 0.053, -0.06, 0.07, 0.017)
    p.add(dreh([[-0.19, 0.0165], [-0.26, 0.0138], [-0.34, 0.0115], [-0.62, 0.0105]], 22), 'schwarz', [0, my, 0])
    for (let k = 0; k < 6; k++) { const w = k * PI / 3 + PI / 6; p.add(cylZ(0.0016, 0.0016, 0.24, 6), 'gummi', [Math.cos(w) * 0.0108, my + Math.sin(w) * 0.0108, -0.47]) }
    let mz
    if (a.includes('schalldaempfer')) mz = daempfer(p, -0.61, my, 0.0215, 0.18)
    else mz = mbremse(p, -0.615, my, a.includes('muendungsbremse') ? 0.0165 : 0.0145, a.includes('muendungsbremse') ? 0.072 : 0.06)
    schiene(p, 0.045, -0.185, 0.067)
    // Schaft: Vorderteil, Mittelteil, Kolben mit Daumenloch
    p.add(haut([[-0.45, 0.036, 0.022, 0.024], [-0.44, 0.04, 0.027, 0.03], [-0.36, 0.045, 0.0235, 0.034], [-0.2, 0.047, 0.0185, 0.04], [-0.1, 0.044, 0.014, 0.043], [0.02, 0.041, 0.016, 0.044], [0.05, 0.038, 0.022, 0.036]].map(([z, b, y, h]) => ring(V(0, y, z), R, H, b, h, 3.2, 26)), { wear: 0.1 }), 'sand')
    p.add(platte([[0.03, 0.044], [0.12, 0.05], [0.3, 0.056], [0.312, 0.05], [0.312, -0.066], [0.3, -0.07], [0.22, -0.05], [0.13, -0.028], [0.1, -0.02], [0.05, 0.0], [0.03, 0.006]], 0.035, { b: 0.006, seg: 3, loecher: [[[0.082, 0.034], [0.128, 0.034], [0.142, 0.018], [0.13, -0.006], [0.098, -0.002]]] }), 'sand')
    griffstueck(p, 0.004, 0.045, { l: 0.098, neig: 0.26 }); abzug(p, 0.0, -0.01)
    p.add(haut([[0.135, 0.9], [0.142, 1], [0.255, 1], [0.262, 0.9]].map(([z, k]) => ring(V(0, 0.062, z), R, H, 0.03 * k, 0.022 * k, 2.8, 20)), { wear: 0.1 }), 'kunst'); for (const z of [0.165, 0.232]) p.add(cylY(0.0036, 0.0036, 0.03, 10), 'blank', [0, 0.045, z])
    p.add(platte([[0.311, 0.053], [0.325, 0.05], [0.3275, -0.01], [0.324, -0.066], [0.311, -0.069]], 0.036, { b: 0.003, seg: 2 }), 'gummi')
    // Kammerstängel (Gruppe 'bolt', Drehpunkt = Laufachse)
    const o = { group: 'bolt' }
    p.add(cylZ(0.0098, 0.0098, 0.06, 18), 'blank', [0, my, 0.045], [], o); p.add(knopf([[0.074, 0.0072], [0.088, 0.0095], [0.092, 0.008]], 16), 'schwarz', [0, my, 0], [], o)
    p.add(cylY(0.0044, 0.0052, 0.044, 12), 'blank', [0.028, my - 0.012, 0.03], [0, 0, PI / 2 - 0.55], o); p.add(new THREE.SphereGeometry(0.0098, 16, 12), 'schwarz', [0.049, my - 0.0255, 0.03], [], o)
    const ext = a.includes('erweitertes_magazin'); magazin(p, 0.0, -0.075, { l: ext ? 0.1 : 0.062, t: 0.082, b: 0.024, bogen: 0, neig: 0, rippen: 2, zugl: a.includes('schnellmagazin'), kal: 0.0062 })
    // Tarnstreifen um Lauf und Schaft, Zeichen am Kolben
    for (const [z, r, k] of [[-0.55, 0.0212, 'stoffoliv'], [-0.49, 0.0214, 'stoff'], [-0.4, 0.0222, 'stoffoliv']]) wickel(p, k, z - 0.02, z + 0.02, my, r, r, { lagen: 3, auf: 0.002, schief: 0.4 })
    wickel(p, 'klebeband', 0.264, 0.292, -0.006, 0.0352, 0.126, { lagen: 2, e: 5, schief: 0.05 }); zeichen(p, -0.0178, 0.004, 0.2, 0.036)
    // Zweibein, angeklappt
    for (const s of [-1, 1]) { p.add(dreh([[-0.4, 0.0052], [-0.29, 0.0052], [-0.29, 0.0038], [-0.2, 0.0038]], 12), 'schwarz', [s * 0.0165, 0.0, 0], [0.02, s * 0.03, 0]); p.add(roundBox(0.012, 0.011, 0.018, 0.003), 'gummi', [s * 0.021, 0.004, -0.196]) } p.add(fase(0.036, 0.014, 0.022, 0.002), 'schwarz', [0, 0.004, -0.405])
    const sightY = optik(p, a, { y: 0.1075, base: 0.0765, kimme: 0.03, korn: -0.6, kornBase: 0.061, rot: [0.108, -0.05], fern: [0.1145, -0.06, [0.25, 0.0165, 0.0285]] })
    return { muzzle: V(0, my, mz), eject: V(0.02, 0.06, -0.06), laser: null, sightY, bolt: V(0, my, 0), hand: { rechts: RECHTS(-0.028, 0.054), links: L_SCHAFT(0.012, -0.27, 0.02), mag: L_MAG(-0.05, -0.075), kammer: { m: [0.049, 0.0245, 0.03], finger: [-0.6, 0.35, -0.7], flaeche: [-0.5, -0.8, 0], abstand: [0.12, 0.04], haltung: 'haken' } }, hip: [0.098, -0.142, -0.385], adsZ: -0.13 }
  },
  // Maschinenpistole: Kastengehäuse, kurzer Lauf mit Lochmantel, langes Stangenmagazin vor dem Griff
  mp(p, a) {
    const my = 0.05
    p.add(strang([[-0.0165, -0.022], [0.0165, -0.022], [0.0195, -0.012], [0.0195, 0.014], [0.012, 0.026], [-0.012, 0.026], [-0.0195, 0.014], [-0.0195, -0.012]], 0.232, { b: 0.0025 }), 'stahl', [0, my, -0.062]); fenster(p, 0.0195, 0.053, -0.055, 0.05, 0.016)
    p.add(platte([[-0.14, 0.03], [-0.142, -0.034], [-0.094, -0.034], [-0.088, -0.004], [0.026, -0.005], [0.052, 0.014], [0.054, 0.03]], 0.0325, { b: 0.003, seg: 2 }), 'kunst')
    for (const s of [-1, 1]) for (const [y, z] of [[0.012, 0.012], [0.016, 0.044], [0.012, -0.08], [0.064, -0.168], [0.064, 0.04]]) stift(p, s * (y > 0.03 ? 0.0165 : 0.0163), y, z, 0.0028)
    handschutz(p, -0.178, -0.318, my - 0.001, { r: 0.0225, key: 'kunst', loch: 0.022 }); lauf(p, -0.16, -0.352, my, 0.0078)
    schiene(p, 0.045, -0.31, 0.0755); p.add(fase(0.016, 0.006, 0.136, 0.001), 'kunst', [0, 0.0735, -0.248])
    spannhebel(p, -0.0208, 0.062, -0.135, 0.06)
    p.add(knopf([[-0.0008, 0.006], [-0.0008, 0.0068], [0.0024, 0.0062]], 16).rotateY(-PI / 2), 'schwarz', [-0.0163, 0.0125, 0.027]); p.add(platte([[0.0022, -0.003], [0.0022, 0.003], [-0.014, 0.002], [-0.014, -0.002]], 0.003, { b: 0.0007 }), 'schwarz', [-0.019, 0.0125, 0.027], [-0.35, 0, 0]); punkt(p, 0.024, 0.0155, 0.001, -0.0165)
    let mz
    if (a.includes('schalldaempfer')) mz = daempfer(p, -0.344, my, 0.0185, 0.15)
    else if (a.includes('muendungsbremse')) mz = mbremse(p, -0.346, my, 0.0115, 0.05)
    else mz = feuerdaempfer(p, -0.346, my, 0.0098, 0.034)
    const sightY = optik(p, a, { y: 0.1155, base: 0.085, kimme: 0.02, korn: -0.292, rot: [0.1165, -0.045] })
    griffstueck(p, -0.003, 0.033, { key: 'kunst', b: 0.03, l: 0.102 }); abzug(p, -0.0045, -0.016, { b: 0.012 })
    // Klappschaft aus Draht mit Schulterplatte
    p.add(roundBox(0.036, 0.044, 0.018, 0.004), 'schwarz', [0, 0.045, 0.06])
    for (const s of [-1, 1]) p.add(cylZ(0.0042, 0.0042, 0.17, 10), 'schwarz', [s * 0.0125, 0.055, 0.15])
    p.add(platte([[0.232, 0.066], [0.24, 0.068], [0.246, 0.02], [0.241, -0.036], [0.232, -0.036]], 0.031, { b: 0.003, seg: 2 }), 'gummi'); p.add(cylY(0.0042, 0.0042, 0.08, 10), 'blank', [0, 0.012, 0.229])
    const ext = a.includes('erweitertes_magazin')
    magazin(p, -0.022, -0.117, { l: ext ? 0.23 : 0.162, b: 0.0195, t: 0.034, bogen: 0.24, neig: 0.06, zugl: a.includes('schnellmagazin'), rippen: 4, key: 'stahl' })
    gravur(p, -0.0197, 0.046, -0.0, 0.9); wickel(p, 'klebeband', 0.105, 0.15, 0.055, 0.0338, 0.0088, { lagen: 3, e: 3 }); stoffband(p, 0.188, 0.055, 0.0338, 0.0088, { l: 0.024, e: 3 }); zeichen(p, -0.0197, 0.05, -0.066, 0.024)
    wickel(p, 'isolier', -0.318, -0.294, my - 0.001, 0.0458, 0.0458, { lagen: 2, e: 2.9 })
    if (a.includes('griff')) vordergriff(p, my - 0.0235, -0.26)
    const laser = a.includes('laser') ? laserBox(p, 0.034, 0.046, -0.265) : null
    return { muzzle: V(0, my, mz), eject: V(0.024, 0.055, -0.055), laser, sightY, hand: { rechts: RECHTS(-0.035, 0.047), links: a.includes('griff') ? L_GRIFF(my - 0.07, -0.256) : L_SCHAFT(my - 0.012, -0.24, 0.022), mag: L_MAG(-0.1, -0.125), spann: { m: [-0.033, 0.062, -0.135], finger: [0.55, -0.12, -0.85], flaeche: [0.35, -0.95, 0.1], abstand: [0.108, 0.034], haltung: 'haken' } }, hip: [0.094, -0.136, -0.36], adsZ: -0.21 }
  },
  // Leichtes MG: breites Gehäuse mit Deckel, Lochmantel, Gurtkasten, Zweibein, Tragegriff
  mg(p, a) {
    const my = 0.052
    p.add(platte([[-0.215, 0.002], [-0.215, 0.066], [-0.2, 0.076], [0.05, 0.076], [0.062, 0.062], [0.062, 0.008], [0.03, -0.004], [-0.2, -0.006]], 0.05, { b: 0.0035, seg: 2 }), 'stahl')
    p.add(platte([[-0.208, 0.076], [0.02, 0.076], [0.02, 0.083], [0.01, 0.089], [-0.196, 0.089], [-0.208, 0.083]], 0.045, { b: 0.0025, seg: 2 }), 'schwarz'); for (let i = 0; i < 5; i++) p.add(fase(0.032, 0.0016, 0.006, 0.0006), 'schwarz', [0, 0.0896, -0.185 + i * 0.012]); for (const s of [-1, 1]) p.add(cylY(0.005, 0.005, 0.01, 12), 'schwarz', [s * 0.0235, 0.08, 0.012], [0, 0, PI / 2])
    fenster(p, 0.0252, 0.036, -0.07, 0.06, 0.02)
    for (const s of [-1, 1]) for (const [y, z] of [[0.02, 0.03], [0.05, 0.04], [0.06, -0.19], [0.014, -0.18], [0.02, -0.02]]) stift(p, s * 0.025, y, z, 0.0034)
    spannhebel(p, -0.0262, 0.055, -0.15, 0.075); schiene(p, 0.015, -0.12, 0.0885)
    handschutz(p, -0.216, -0.38, my - 0.012, { r: 0.031, key: 'kunst', loch: 0.026 })
    p.add(dreh([[-0.21, 0.0155], [-0.5, 0.0125], [-0.62, 0.0115]], 22), 'schwarz', [0, my, 0]); for (let i = 0; i < 9; i++) p.add(dreh([[-0.392 - i * 0.012, 0.0125], [-0.393 - i * 0.012, 0.0182], [-0.396 - i * 0.012, 0.0182], [-0.397 - i * 0.012, 0.0125]], 20), 'schwarz', [0, my, 0])
    p.add(cylZ(0.0062, 0.0062, 0.18, 12), 'schwarz', [0, 0.024, -0.45]); p.add(roundBox(0.024, 0.05, 0.026, 0.004), 'schwarz', [0, 0.04, -0.53])
    // Zweibein, angeklappt
    p.add(fase(0.04, 0.016, 0.02, 0.002), 'schwarz', [0, 0.022, -0.555]); for (const s of [-1, 1]) { p.add(dreh([[-0.55, 0.0062], [-0.44, 0.0062], [-0.44, 0.0046], [-0.33, 0.0046]], 12), 'schwarz', [s * 0.024, 0.0, 0], [0.03, s * 0.02, 0]); p.add(roundBox(0.014, 0.012, 0.022, 0.003), 'gummi', [s * 0.03, 0.012, -0.325]) }
    let mz
    if (a.includes('muendungsbremse')) mz = mbremse(p, -0.612, my, 0.0165, 0.07); else mz = feuerdaempfer(p, -0.612, my, 0.0142, 0.066)
    const sightY = optik(p, a, { y: 0.131, base: 0.098, kimme: -0.002, korn: -0.53, kornBase: 0.066, rot: [0.131, -0.055] })
    griffstueck(p, 0.0, 0.043, { key: 'kunst', b: 0.0325 }); abzug(p, -0.003, -0.008, { b: 0.014 })
    schulterstuetze(p, 0.06, 0.285, 0.044, { b: 0.029 })
    // Gurtkasten (geht beim Nachladen mit raus) und Gurt
    const ext = a.includes('erweitertes_magazin'), kh = ext ? 0.128 : 0.098, o = { group: 'mag' }
    p.add(roundBox(0.078, kh, 0.118, 0.008), 'olivb', [-0.012, -0.014 - kh / 2, -0.128], [], o); p.add(roundBox(0.082, 0.012, 0.122, 0.004), 'schwarz', [-0.012, -0.016, -0.128], [], o)
    for (let i = 0; i < 3; i++) p.add(fase(0.08, 0.004, 0.12, 0.0014), 'olivb', [-0.012, -0.034 - i * 0.02, -0.128], [], o); p.add(roundBox(0.03, 0.004, 0.05, 0.002), 'sand', [-0.052, -0.05, -0.128], [0, 0, PI / 2], o)
    for (let i = 0; i < 8; i++) { const t = i / 7; const x = -0.05 + t * 0.022 - Math.sin(t * PI) * 0.012, y = -0.006 + t * 0.058; patrone(p, V(x, y, -0.128), 0.0052, 0.056, o); p.add(fase(0.0115, 0.0035, 0.012, 0.001), 'blank', [x, y, -0.12], [0, 0, 0.9 - t * 0.6], o) }
    if (a.includes('schnellmagazin')) p.add(roundBox(0.024, 0.03, 0.008, 0.002), 'sand', [-0.012, -0.03 - kh, -0.1], [], o)
    wickel(p, 'klebeband', -0.176, -0.15, -0.014 - kh / 2, 0.0785, kh + 0.001, { x: -0.012, e: 9, lagen: 2, schief: 0.03, group: 'mag' }); zeichen(p, -0.0514, -0.014 - kh * 0.55, -0.115, 0.046, o)
    stoffband(p, 0.205, 0.045, 0.0322, 0.032, { l: 0.045 }); zeichen(p, -0.0252, 0.04, -0.03, 0.034)
    if (a.includes('griff')) vordergriff(p, my - 0.044, -0.3)
    return { muzzle: V(0, my, mz), eject: V(0.03, 0.036, -0.07), laser: null, sightY, hand: { rechts: RECHTS(-0.032, 0.057), links: a.includes('griff') ? L_GRIFF(my - 0.09, -0.296) : L_SCHAFT(my - 0.028, -0.3, 0.03), mag: { m: [-0.035, -0.075, -0.128], finger: [0.45, -0.1, -0.9], flaeche: [1, 0.25, 0.3], abstand: [0.09, 0.05], haltung: 'magazin' }, spann: { m: [-0.038, 0.055, -0.15], finger: [0.55, -0.12, -0.85], flaeche: [0.35, -0.95, 0.1], abstand: [0.108, 0.034], haltung: 'haken' } }, hip: [0.106, -0.158, -0.375], adsZ: -0.21 }
  },
  // Präzisionsgewehr (Halbautomat): langer freischwingender Lauf, sandfarbener langer Handschutz, Wangenauflage
  dmr(p, a) {
    const my = 0.05
    gehaeuse(p, { b: 0.04, schacht: [-0.18, -0.096] }); fenster(p, 0.02, 0.055, -0.062, 0.068, 0.02)
    schiene(p, 0.05, -0.17, 0.0805); schiene(p, -0.17, -0.49, 0.0805); handschutz(p, -0.172, -0.492, my, { r: 0.0265, loch: 0.036 }); p.add(fase(0.017, 0.006, 0.318, 0.001), 'sand', [0, my + 0.0275, -0.332])
    p.add(cylZ(0.0042, 0.0042, 0.28, 10), 'blank', [0, my + 0.0145, -0.32]); lauf(p, -0.16, -0.625, my, 0.0102); for (let i = 0; i < 5; i++) p.add(dreh([[-0.515 - i * 0.014, 0.0098], [-0.516 - i * 0.014, 0.0116], [-0.523 - i * 0.014, 0.0116], [-0.524 - i * 0.014, 0.0098]], 18), 'schwarz', [0, my, 0])
    spannhebel(p, -0.0215, 0.0655, -0.158)
    let mz
    if (a.includes('schalldaempfer')) mz = daempfer(p, -0.615, my, 0.0205, 0.175)
    else if (a.includes('muendungsbremse')) mz = mbremse(p, -0.618, my, 0.0145, 0.07)
    else mz = feuerdaempfer(p, -0.618, my, 0.0118, 0.054)
    const sightY = optik(p, a, { y: 0.1215, base: 0.09, kimme: 0.022, korn: -0.46, rot: [0.1215, -0.055], fern: [0.1285, -0.055, [0.235, 0.016, 0.0265]] })
    griffstueck(p, -0.004, 0.036, { key: 'kunst' }); abzug(p, -0.0055, -0.014)
    schulterstuetze(p, 0.058, 0.285, 0.046); p.add(haut([[0.15, 0.88], [0.157, 1], [0.235, 1], [0.242, 0.88]].map(([z, k]) => ring(V(0, 0.0655, z), R, H, 0.026 * k, 0.015 * k, 2.8, 20)), { wear: 0.1 }), 'kunst')
    stoffband(p, 0.196, 0.052, 0.031, 0.046, { l: 0.04, e: 3 }); wickel(p, 'klebeband', -0.487, -0.45, my, 0.0535, 0.0535, { e: 2.9 }); wickel(p, 'stoffoliv', -0.4, -0.362, my, 0.0538, 0.0538, { e: 2.9, auf: 0.0018, schief: 0.3 }); zeichen(p, -0.0201, 0.0545, -0.02, 0.04)
    const ext = a.includes('erweitertes_magazin'); magazin(p, -0.03, -0.138, { l: ext ? 0.175 : 0.112, t: 0.064, b: 0.025, bogen: 0.1, neig: 0.08, zugl: a.includes('schnellmagazin'), rippen: 3, kal: 0.0058 })
    gravur(p, -0.0191, 0.0245, -0.108); riemenoese(p, -0.0205, 0.034, 0.052)
    for (const s of [-1, 1]) { p.add(dreh([[-0.46, 0.005], [-0.36, 0.005], [-0.36, 0.0037], [-0.28, 0.0037]], 12), 'schwarz', [s * 0.0165, my - 0.0365, 0], [0.02, 0, 0]); p.add(roundBox(0.012, 0.011, 0.018, 0.003), 'gummi', [s * 0.0165, my - 0.034, -0.276]) } p.add(fase(0.04, 0.014, 0.022, 0.002), 'schwarz', [0, my - 0.034, -0.468])
    return { muzzle: V(0, my, mz), eject: V(0.025, 0.057, -0.062), laser: null, sightY, hand: { rechts: RECHTS(), links: L_SCHAFT(my - 0.012, -0.25, 0.028), mag: L_MAG(-0.085, -0.142), spann: { m: [-0.034, 0.0655, -0.158], finger: [0.55, -0.12, -0.85], flaeche: [0.35, -0.95, 0.1], abstand: [0.108, 0.034], haltung: 'haken' } }, hip: [0.098, -0.142, -0.365], adsZ: a.includes('zielfernrohr') ? -0.13 : -0.2 }
  },
  raketenwerfer(p, a) {
    const y = 0.085, r = 0.046
    p.add(dreh([[0.13, r * 0.94], [0.13, r * 1.22], [0.115, r * 1.24], [0.095, r], [-0.44, r], [-0.455, r * 1.16], [-0.5, r * 1.2], [-0.506, r * 1.14], [-0.506, r * 0.94]], 32), 'olivb', [0, y, 0])
    p.add(cylZ(r * 0.94, r * 0.94, 0.634, 28, true), 'gummi', [0, y, -0.1872], [], { scale: [-1, 1, 1] })
    p.add(dreh([[0.068, 0.0002], [0.07, r * 0.4], [0.088, r * 0.62], [0.104, r * 0.8], [0.108, r * 0.95]], 32, true), 'schwarz', [0, y, 0]); for (let i = 0; i < 6; i++) p.add(fase(0.0035, r * 0.42, 0.01, 0.0008), 'blank', [Math.cos(i * PI / 3) * r * 0.66, y + Math.sin(i * PI / 3) * r * 0.66, 0.1], [0, 0, i * PI / 3 + PI / 2]) // Düse hinten
    for (const z of [-0.045, -0.2, -0.36]) p.add(dreh([[z + 0.012, r], [z + 0.011, r + 0.0028], [z - 0.011, r + 0.0028], [z - 0.012, r]], 32), 'schwarz', [0, y, 0])
    p.add(dreh([[0.02, r + 0.001], [0.018, r + 0.007], [-0.1, r + 0.007], [-0.104, r + 0.001]], 32), 'kunst', [0, y, 0.07]) // Schulterpolster/Hitzeschutz
    wickel(p, 'klebeband', -0.318, -0.27, y, r * 2, r * 2, { e: 2, lagen: 3, schief: 0.06 }); wickel(p, 'stoff', -0.44, -0.4, y, r * 2, r * 2, { e: 2, lagen: 3, schief: 0.1, auf: 0.0022 }); zeichen(p, -r - 0.001, y - 0.004, -0.236, 0.05)
    p.add(platte([[-0.08, 0.046], [-0.07, 0.012], [0.05, 0.012], [0.062, 0.046]], 0.034, { b: 0.003, seg: 2 }), 'schwarz'); griffstueck(p, 0.012, 0.034, { key: 'kunst' }); abzug(p, 0.012, -0.014)
    p.add(roundBox(0.03, 0.03, 0.05, 0.005), 'schwarz', [0, 0.03, -0.27]); vordergriff(p, 0.018, -0.27)
    // Offenes Ringvisier links am Rohr, Leuchtpunkt in der Mitte
    p.add(platte([[-0.2, y - 0.01], [-0.02, y - 0.01], [-0.03, y + 0.006], [-0.19, y + 0.006]], 0.012, { b: 0.002 }), 'schwarz', [-r - 0.007, 0, 0]); p.add(fase(0.022, 0.006, 0.15, 0.0015), 'schwarz', [-r - 0.018, y - 0.002, -0.11])
    for (const [z, q] of [[-0.05, 0.02], [-0.17, 0.017]]) { p.add(new THREE.TorusGeometry(q, 0.0019, 8, 36), 'schwarz', [-0.072, 0.118, z]); p.add(fase(0.008, 0.014, 0.006, 0.001), 'schwarz', [-0.072, 0.0935, z]) }
    p.add(fase(0.0018, 0.017, 0.002, 0.0003), 'schwarz', [-0.072, 0.109, -0.17]); punkt(p, 0.118, -0.169, 0.0012, -0.072)
    const o = { group: 'rocket' }
    p.add(dreh([[-0.44, 0.03], [-0.47, 0.041], [-0.52, 0.041], [-0.56, 0.036], [-0.62, 0.016], [-0.632, 0.007], [-0.65, 0.006], [-0.652, 0.0002]], 28), 'olivb', [0, y, 0], [], o); p.add(dreh([[-0.522, 0.0412], [-0.523, 0.042], [-0.533, 0.041], [-0.534, 0.0398]], 28), 'gelb', [0, y, 0], [], o)
    return { muzzle: V(0, y, -0.53), eject: null, laser: null, sightY: 0.118, sightX: -0.072, hand: { rechts: RECHTS(-0.02, 0.048), links: L_GRIFF(-0.035, -0.266), rakete: { m: [0, y, -0.6], finger: [0.7, 0.35, 0.3], flaeche: [0.5, 0.8, 0.1], abstand: [0.09, 0.06], haltung: 'kugel' } }, hip: [0.15, -0.165, -0.3], adsZ: -0.37 }
  },
  granate(p) {
    const o = { group: 'nade' }
    const S = []; for (let i = 0; i <= 16; i++) { const t = i / 16 * PI; S.push([-Math.cos(t) * 0.036, Math.max(0.0004, Math.sin(t) ** 0.8 * 0.0295)]) }
    p.add(dreh(S, 24).rotateX(PI / 2), 'olivb', [0, 0.026, -0.03], [], o)
    for (let k = 0; k < 4; k++) p.add(dreh([[-0.0012, 0.0286 - Math.abs(k - 1.5) * 0.0035], [0, 0.0308 - Math.abs(k - 1.5) * 0.0035], [0.0012, 0.0286 - Math.abs(k - 1.5) * 0.0035]], 24).rotateX(PI / 2), 'olivb', [0, 0.011 + k * 0.01, -0.03], [], o)
    p.add(dreh([[-0.0012, 0.0225], [0, 0.0235], [0.0014, 0.0225]], 24).rotateX(PI / 2), 'gelb', [0, 0.049, -0.03], [], o)
    p.add(dreh([[-0.0052, 0.0296], [-0.0046, 0.0312], [0.0046, 0.0312], [0.0052, 0.0296]], 24).rotateX(PI / 2), 'klebeband', [0, 0.026, -0.03], [], o)
    p.add(cylY(0.0095, 0.0115, 0.017, 14), 'blank', [0, 0.066, -0.03], [], o); p.add(roundBox(0.015, 0.012, 0.018, 0.003), 'stahl', [0, 0.077, -0.03], [], o)
    p.add(platte([[-0.037, 0.082], [-0.008, 0.084], [0.002, 0.076], [0.007, 0.05], [0.009, 0.015], [0.006, 0.015], [0.003, 0.05], [-0.003, 0.072], [-0.012, 0.0795], [-0.037, 0.079]], 0.011, { b: 0.0006 }), 'blank', [0, 0, 0], [], o)
    p.add(new THREE.TorusGeometry(0.0115, 0.0012, 8, 24), 'blank', [0.02, 0.079, -0.03], [0.3, PI / 2 - 0.4, 0], o)
    return { muzzle: V(0, 0.03, -0.03), eject: null, laser: null, sightY: 0.05, hand: { rechts: { m: [0, 0.024, -0.03], finger: [-0.4, 0.75, -0.5], flaeche: [-0.9, -0.3, 0.3], abstand: [0.092, 0.037], haltung: 'kugel' } }, hip: [0.12, -0.13, -0.3], adsZ: -0.3 }
  },
}

// Retro und Low-Poly bauen dieselbe Waffe grob (parts.js, grobGebaut): wenige Ecken, harte Kanten – Silhouette wie auf der ersten 3D-Konsole.
export const grobStil = style => style === 'retro' || style === 'lowpoly'
export function buildGun(id, attach = [], style) {
  const [teile, info] = grobGebaut(grobStil(style), () => { const p = new Parts({ vw: true }), i = BUILD[id](p, attach); return [p.merged(), i] })
  const root = new THREE.Group(); root.name = 'gun:' + id
  const groups = {}
  for (const [grp, list] of Object.entries(teile)) {
    const g = grp === 'base' ? root : (groups[grp] = new THREE.Group())
    if (g !== root) { g.name = grp; root.add(g) }
    for (const [geo, key] of list) { const m = fmesh(geo, key + '#vm', style); m.castShadow = false; m.receiveShadow = false; m.frustumCulled = false; g.add(m) }
  }
  // Mündungsfeuer, alles additiv: weicher Schein (nur ein Hauch, Ziel bleibt sichtbar) + Stern nach vorn + drei gekreuzte Zungen
  // entlang des Laufs. Teile einzeln benannt: viewmodel.js macht das zweite Bild kleiner und dunkler.
  const fl = new THREE.Group(); fl.position.copy(info.muzzle); fl.visible = false
  const schein = fmesh(new THREE.PlaneGeometry(0.2, 0.2).translate(0, 0, -0.02), 'schein', style); schein.name = 'schein'; fl.add(schein)
  const kern = new THREE.Group(); kern.name = 'kern'; fl.add(kern)
  kern.add(fmesh(new THREE.PlaneGeometry(0.2, 0.2).translate(0, 0, -0.012), 'flamme', style))
  for (let i = 0; i < 3; i++) kern.add(fmesh(new THREE.PlaneGeometry(0.2, 0.085).rotateY(PI / 2).rotateZ(i * PI / 3 + 0.2).translate(0, 0, -0.092), 'zunge', style))
  fl.traverse(o => { o.frustumCulled = false; o.castShadow = false; o.renderOrder = 5 })
  root.add(fl)
  root.userData = { id, info, groups, flash: fl, kern, schein }
  return root
}

// Wurf-Granate / Rakete für die Welt (klein, ein Mesh je Material). Geometrie einmal bauen und teilen: kein Neubau je Wurf.
const wurf = new Map()
export function buildProjectile(kind, style) {
  let teile = wurf.get(kind)
  if (!teile) {
    const p = new Parts({ vw: true })
    if (kind === 'granate') BUILD.granate(p); else {
      p.add(dreh([[0.3, 0.03], [0.29, 0.034], [-0.2, 0.036], [-0.21, 0.044], [-0.26, 0.044], [-0.31, 0.03], [-0.4, 0.008], [-0.41, 0.0002]], 20), 'olivb')
      for (let i = 0; i < 4; i++) p.add(fase(0.004, 0.08, 0.1, 0.001), 'schwarz', [0, 0, 0.27], [0, 0, i * PI / 4])
    }
    wurf.set(kind, teile = Object.values(p.merged()).flat())
  }
  const g = new THREE.Group()
  for (const [geo, key] of teile) { const m = fmesh(geo, key + '#vm', style); m.castShadow = true; g.add(m) }
  return g
}
