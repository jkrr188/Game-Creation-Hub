// Baugruppen für die Ego-Waffen (Meter, vorne = −Z): Schiene, Griffstück, Abzug, Handschutz mit Schlitzen, Magazine,
// Schäfte, Mündungen, Visiere. guns.js setzt daraus die Waffen zusammen – alle eigene Entwürfe, keine echte Waffe als Vorlage.
import * as THREE from 'three/webgpu'
import { roundBox, cylZ, cylY, fase, platte, strang, ring, haut, dreh, knopf, istGrob } from './parts.js'

export const PI = Math.PI
export const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z)
const R = V(1, 0, 0), H = V(0, 1, 0)

// Montageschiene: Fuß + Zähne mit schwalbenschwanzförmigem Querschnitt, y = Unterkante, Oberkante = y + 0.0095
export function schiene(p, z0, z1, y, { key = 'schwarz', group, x = 0, rz = 0 } = {}) {
  const l = Math.abs(z1 - z0), m = (z0 + z1) / 2, o = { group }
  p.add(fase(0.0156, 0.0055, l, 0.0006), key, [x, y + 0.0027, m], [0, 0, rz], o)
  const q = [[-0.0078, 0], [0.0078, 0], [0.0106, 0.0026], [0.0106, 0.0036], [0.0078, 0.0058], [-0.0078, 0.0058], [-0.0106, 0.0036], [-0.0106, 0.0026]]
  const t = istGrob() ? 0.034 : 0.01, n = Math.floor(l / t), dx = -Math.sin(rz) * 0.0037, dy = Math.cos(rz) * 0.0037
  for (let i = 0; i < n; i++) p.add(strang(q, t * 0.53, { b: 0.0005 }), key, [x + dx, y + dy, m - l / 2 + t / 2 + i * t], [0, 0, rz], o)
}
// Pistolengriff: nach hinten geneigt, Handballen und Fingermulden; oben an (y, z)
export function griffstueck(p, y, z, { key = 'sand', l = 0.108, b = 0.031, neig = 0.34, group, einlage = 'gummi' } = {}) {
  const a = V(0, -Math.cos(neig), Math.sin(neig)), h = V(0, Math.sin(neig), Math.cos(neig)), rs = [], ein = []
  const S = [[-0.006, 0.05, 0.98], [0.008, 0.046, 0.94], [0.022, 0.0445, 0.96], [0.036, 0.0465, 1], [0.05, 0.0455, 1.02], [0.064, 0.0475, 1.03], [0.078, 0.0465, 1.02], [0.092, 0.0475, 1], [l - 0.004, 0.0485, 0.98], [l, 0.044, 0.9]]
  for (const [t, tief, k] of S) rs.push(ring(V(0, y, z).addScaledVector(a, t).addScaledVector(h, (t > 0.03 && t < 0.09 ? Math.cos((t - 0.036) * 220) * 0.0009 : 0)), R, h, b * k, tief, 2.7, 26))
  p.add(haut(rs, { wear: 0.12 }), key, [], [], { group })
  // rutschfeste Seitenfelder
  for (const s of [-1, 1]) for (let i = 0; i < 9; i++) { const c = V(s * b * 0.492, y, z).addScaledVector(a, 0.024 + i * 0.0072).addScaledVector(h, 0.002); p.add(fase(0.0018, 0.0044, 0.027, 0.0007), einlage, [c.x, c.y, c.z], [neig, 0, 0], { group }); ein.push(c) }
  const e = V(0, y, z).addScaledVector(a, l + 0.001); p.add(roundBox(b * 0.94, 0.005, 0.044, 0.002), 'schwarz', [0, e.y, e.z], [neig, 0, 0], { group })
}
// Abzugsbügel + Abzug (eigene Gruppe 'abzug', dreht beim Schuss); z = Abzugsblatt, y = Unterkante Gehäuse
export function abzug(p, y, z, { key = 'schwarz', b = 0.0125, l = 0.058, t = 0.027 } = {}) {
  const v = z - l * 0.56, h = z + l * 0.44
  const aussen = [[v - 0.003, y + 0.004], [v - 0.003, y - t * 0.55], [v + 0.007, y - t - 0.0028], [h - 0.008, y - t - 0.0028], [h + 0.003, y - t * 0.6], [h + 0.003, y + 0.004]]
  const innen = [[v + 0.0005, y + 0.001], [h - 0.0005, y + 0.001], [h - 0.0005, y - t * 0.55], [h - 0.0095, y - t], [v + 0.0085, y - t], [v + 0.0005, y - t * 0.5]]
  p.add(platte(aussen, b, { b: 0.001, loecher: [innen] }), key)
  const blatt = [[0.004, 0.006], [0.0065, -0.004], [0.004, -0.012], [-0.0005, -0.0185], [-0.004, -0.019], [-0.0025, -0.0125], [-0.0012, -0.004], [-0.003, 0.006]]
  p.add(platte(blatt, 0.0066, { b: 0.0008 }), 'blank', [0, y - 0.001, z], [], { group: 'abzug' })
}
// Achteckiger Handschutz: Platten mit echten Langlöchern, dahinter liegen Lauf und Gasrohr frei
export function handschutz(p, z0, z1, y, { r = 0.0245, key = 'sand', loch = 0.03, steg = 0.0125, oben = false, group, d = 0.0032 } = {}) {
  const l = Math.abs(z1 - z0), m = (z0 + z1) / 2, w = 2 * r * Math.tan(PI / 8), n = Math.floor((l - 0.024) / (loch + steg)), o = { group }
  const lo = []
  for (let i = 0; i < n; i++) {
    const c = (i - (n - 1) / 2) * (loch + steg), hh = w * 0.21, a = loch / 2 - hh, L = []
    for (let k = 0; k <= 5; k++) L.push([c + a + Math.sin(k / 5 * PI) * hh, Math.cos(k / 5 * PI) * hh]); for (let k = 0; k <= 5; k++) L.push([c - a - Math.sin(k / 5 * PI) * hh, -Math.cos(k / 5 * PI) * hh])
    lo.push(L)
  }
  for (let k = 0; k < 8; k++) {
    const a = k * PI / 4, top = k === 2; if (top && oben) continue
    const pts = [[-l / 2, -w / 2], [l / 2, -w / 2], [l / 2, w / 2], [-l / 2, w / 2]]
    p.add(platte(pts, d, { b: 0.0007, loecher: top ? [] : lo }), key, [Math.cos(a) * (r - d / 2), y + Math.sin(a) * (r - d / 2), m], [0, 0, a], o)
    // Kantenleiste zwischen zwei Platten (sonst klafft die Ecke)
    const e = a + PI / 8, rr = (r - 0.0012) / Math.cos(PI / 8); p.add(cylZ(0.0013, 0.0013, l - 0.002, 6, true), key, [Math.cos(e) * rr, y + Math.sin(e) * rr, m], [], o)
  }
  // Stirnringe
  const okt = f => Array.from({ length: 8 }, (_, k) => { const a = PI / 8 + k * PI / 4, q = f / Math.cos(PI / 8); return [Math.cos(a) * q, Math.sin(a) * q] })
  for (const z of [z0, z1]) p.add(strang(okt(r + 0.0012), 0.008, { b: 0.001, loecher: [okt(r - 0.005)] }), 'schwarz', [0, y, z + Math.sign(m - z) * 0.003], [], o)
}
// Gebogenes Stangenmagazin mit Rippen, Bodenplatte, Sichtfenster und Patronen obenauf. oben = [y, z], tief = Länge, bogen (rad)
export function magazin(p, y, z, { l = 0.165, b = 0.0225, t = 0.058, bogen = 0.38, neig = 0.1, key = 'kunst', kal = 0.0048, zugl = null, rippen = 5 } = {}) {
  const o = { group: 'mag' }, rs = [], N = 12, c = V(0, y, z), a = neig, pt = []
  for (let i = 0; i <= N; i++) { const w = a + bogen * i / N, d = V(0, -Math.cos(w), Math.sin(w) * -1), h = V(0, -Math.sin(w), Math.cos(w)); pt.push([c.clone(), d, h]); rs.push(ring(c, R, h, b, t * (1 - i / N * 0.02), 6, 20)); c.addScaledVector(d, l / N) }
  p.add(haut(rs, { wear: 0.1 }), key, [], [], o)
  const lage = (i, dx, dz, geo, k) => { const [m, , h] = pt[i], w = Math.atan2(-h.y, h.z); p.add(geo, k, [dx, m.y + h.y * dz, m.z + h.z * dz], [w, 0, 0], o) }
  for (let i = 0; i < rippen; i++) lage(Math.round(3 + i * (N - 4) / rippen), 0, 0, roundBox(b + 0.0022, 0.0034, t * 0.985 + 0.0012, 0.0014), key)
  for (const s of [-1, 1]) { const [m, , h] = pt[5], w = Math.atan2(-h.y, h.z); p.add(fase(0.0012, l * 0.5, 0.0042, 0.0004), 'lens', [s * (b / 2 + 0.0004), m.y + h.y * t * 0.3, m.z + h.z * t * 0.3], [w, 0, 0], o) }
  const [m, d, h] = pt[N], w = Math.atan2(-h.y, h.z); p.add(roundBox(b + 0.006, 0.011, t + 0.007, 0.003), 'schwarz', [0, m.y + d.y * 0.004, m.z + d.z * 0.004], [w, 0, 0], o)
  if (zugl) { const q = m.clone().addScaledVector(d, 0.016); p.add(roundBox(b * 0.7, 0.022, 0.006, 0.002), 'sand', [0, q.y, q.z + 0.018], [w, 0, 0], o); p.add(roundBox(b + 0.008, 0.013, t * 0.7, 0.003), 'sand', [0, m.y + d.y * 0.004, m.z + d.z * 0.004], [w, 0, 0], o) }
  for (let i = 0; i < 2; i++) patrone(p, V((i ? -1 : 1) * b * 0.16, y + 0.004 - i * kal * 1.3, z + 0.002), kal, t * 0.86, o)
  return { ende: m }
}
// Patrone, Geschoss nach vorn; m = Mitte
export function patrone(p, m, r, l, o) {
  p.add(dreh([[l * 0.5, 0.0002], [l * 0.5, r * 0.9], [l * 0.47, r], [l * 0.44, r * 0.86], [l * 0.41, r], [-l * 0.16, r * 0.94], [-l * 0.22, r * 0.62], [-l * 0.3, r * 0.6]], 12), 'brass', [m.x, m.y, m.z], [], o)
  p.add(dreh([[-l * 0.28, r * 0.58], [-l * 0.36, r * 0.55], [-l * 0.45, r * 0.32], [-l * 0.5, 0.0002]], 10), 'kupfer', [m.x, m.y, m.z], [], o)
}
export function lauf(p, z0, z1, y, r, key = 'schwarz') { const l = z0 - z1; p.add(dreh([[z0, r * 1.18], [z0 - l * 0.3, r * 1.1], [z0 - l * 0.34, r], [z1, r * 0.96]], 18), key, [0, y, 0]) }
// Mündungsfeuerdämpfer: Käfig mit vier echten Zinken
export function feuerdaempfer(p, z, y, r = 0.0108, l = 0.05) {
  p.add(dreh([[z + 0.004, r * 0.7], [z + 0.002, r], [z - 0.013, r], [z - 0.0145, r * 0.86]], 18), 'schwarz', [0, y, 0])
  for (let k = 0; k < 5; k++) { const a = k * PI * 2 / 5 + 0.3; p.add(roundBox(r * 0.62, 0.0034, l - 0.014, 0.0012), 'schwarz', [Math.cos(a) * (r - 0.0017), y + Math.sin(a) * (r - 0.0017), z - 0.014 - (l - 0.014) / 2], [0, 0, a + PI / 2]) }
  p.add(dreh([[z - l + 0.007, r * 0.72], [z - l + 0.007, r * 1.03], [z - l, r * 0.98], [z - l, r * 0.7]], 18), 'schwarz', [0, y, 0])
  p.add(cylZ(r * 0.6, r * 0.6, 0.002, 14), 'gummi', [0, y, z - 0.016])
  return z - l
}
export function mbremse(p, z, y, r = 0.0125, l = 0.062) {
  const loch = i => [[-l / 2 + 0.012 + i * 0.016, -r * 0.55], [-l / 2 + 0.021 + i * 0.016, -r * 0.55], [-l / 2 + 0.018 + i * 0.016, r * 0.55], [-l / 2 + 0.009 + i * 0.016, r * 0.55]]
  for (const s of [-1, 1]) p.add(platte([[-l / 2, -r], [l / 2, -r], [l / 2, r], [-l / 2, r]], 0.004, { b: 0.0008, loecher: [loch(0), loch(1), loch(2)] }), 'schwarz', [s * (r - 0.001), y, z - l / 2])
  for (const s of [-1, 1]) p.add(fase(r * 2 - 0.002, 0.004, l, 0.001), 'schwarz', [0, y + s * (r - 0.001), z - l / 2])
  for (let i = 0; i < 4; i++) p.add(fase(r * 1.8, r * 1.8, 0.004, 0.0006), 'schwarz', [0, y, z - 0.004 - i * 0.0165])
  p.add(cylZ(0.0045, 0.0045, 0.002, 12), 'gummi', [0, y, z - l - 0.0006])
  return z - l
}
export function daempfer(p, z, y, r = 0.0195, l = 0.165) {
  p.add(dreh([[z + 0.012, r * 0.62], [z + 0.01, r * 0.84], [z - 0.004, r * 0.86], [z - 0.008, r], [z - l + 0.006, r], [z - l, r * 0.9], [z - l, r * 0.34]], 28), 'schwarz', [0, y, 0])
  for (let i = 0; i < 4; i++) p.add(dreh([[z - 0.024 - i * 0.0058, r], [z - 0.0246 - i * 0.0058, r + 0.0008], [z - 0.0272 - i * 0.0058, r + 0.0008], [z - 0.0278 - i * 0.0058, r]], 28), 'schwarz', [0, y, 0])
  p.add(cylZ(r * 0.34, r * 0.34, 0.001, 14), 'gummi', [0, y, z - l + 0.0006])
  return z - l
}
// ---------- Visiere: alles auf der Visierlinie y (= sightY, beim Zielen die Bildmitte, dort trifft der Schuss) ----------
export function punkt(p, y, z, r = 0.0012, x = 0, o) { p.add(new THREE.SphereGeometry(r, 10, 8), 'sight', [x, y, z], [], o) }
// Klapp-Lochkimme: Sockel auf der Schiene, zwei Ohren, dünner Ring
export function kimme(p, y, z, base, r = 0.0135) {
  p.add(fase(0.023, 0.009, 0.03, 0.0012), 'schwarz', [0, base + 0.0045, z + 0.002])
  p.add(cylY(0.0034, 0.0034, 0.027, 10), 'blank', [0, base + 0.0065, z + 0.009], [0, 0, PI / 2])
  const u = y - r, h = u - base - 0.006
  if (h > 0.002) p.add(fase(0.0105, h + 0.003, 0.0048, 0.0008), 'schwarz', [0, base + 0.007 + h / 2, z])
  p.add(new THREE.TorusGeometry(r, 0.00165, 8, 36), 'schwarz', [0, y, z])
  for (const s of [-1, 1]) p.add(platte([[-0.006, base + 0.008], [0.006, base + 0.008], [0.0045, u + 0.004], [-0.003, u + 0.004]], 0.0026, { b: 0.0005 }), 'schwarz', [s * 0.0098, 0, z])
  p.add(knopf([[-0.003, 0.0048], [0.003, 0.0048]], 12).rotateY(PI / 2), 'schwarz', [0.0135, base + 0.0065, z])
}
// Klapp-Korn: Stift mit Leuchtpunkt zwischen zwei gebogenen Ohren
export function korn(p, y, z, base, r = 0.0115) {
  p.add(fase(0.022, 0.009, 0.026, 0.0012), 'schwarz', [0, base + 0.0045, z])
  p.add(fase(0.012, Math.max(0.004, y - r - base - 0.006), 0.009, 0.001), 'schwarz', [0, base + 0.007 + (y - r - base - 0.006) / 2, z])
  for (const s of [-1, 1]) { const g = new THREE.TorusGeometry(r, 0.0013, 8, 14, PI * 0.72); p.add(g, 'schwarz', [0, y, z], [0, 0, s > 0 ? -PI / 2 + 0.05 : PI / 2 + PI * 0.23]) }
  p.add(fase(0.0021, r, 0.0024, 0.0003), 'schwarz', [0, y - r / 2 - 0.0008, z]); punkt(p, y, z + 0.0004, 0.00115)
}
// Rotpunkt: offener Rahmen mit gerundetem Dach, getönte Scheibe, Leuchtpunkt genau auf der Visierlinie
export function rotpunkt(p, y, z, base) {
  const w = 0.0165, h = 0.0145, u = y - h
  p.add(fase(0.029, Math.max(0.006, u - base + 0.001), 0.046, 0.002), 'schwarz', [0, (u + base) / 2, z + 0.004])
  for (const s of [-1, 1]) p.add(platte([[-0.013, u - 0.002], [0.012, u - 0.002], [0.006, y + h - 0.003], [-0.013, y + h + 0.0005]], 0.0028, { b: 0.0008 }), 'schwarz', [s * (w + 0.0012), 0, z])
  p.add(platte([[-0.0135, y + h - 0.0016], [0.0065, y + h - 0.0016], [0.0045, y + h + 0.0014], [-0.0135, y + h + 0.0018]], w * 2 + 0.0054, { b: 0.0009 }), 'schwarz', [0, 0, z])
  p.add(knopf([[-0.004, 0.0062], [-0.0035, 0.0068], [0.0035, 0.0068], [0.004, 0.0062]], 16).rotateY(PI / 2), 'schwarz', [0.0185, u - 0.0045, z + 0.012])
  for (const s of [-1, 1]) p.add(cylY(0.0022, 0.0022, 0.003, 8), 'blank', [s * 0.0146, u - 0.004, z - 0.01], [0, 0, PI / 2])
  p.add(new THREE.PlaneGeometry(w * 2, h * 2), 'scheibe', [0, y, z - 0.006], [-0.06, 0, 0])
  p.add(new THREE.SphereGeometry(0.00075, 10, 8), 'laser', [0, y, z])
}
// Zielfernrohr mit Ringen, Verstelltürmen und vergüteten Linsen
export function fernrohr(p, y, z, base, l = 0.21, r = 0.0152, gross = 0.0245) {
  p.add(dreh([[z + l / 2 + 0.03, r * 1.02], [z + l / 2 + 0.03, r * 1.32], [z + l / 2 - 0.004, r * 1.36], [z + l / 2 - 0.018, r], [z + 0.022, r], [z + 0.018, r * 1.16], [z - 0.018, r * 1.16], [z - 0.022, r], [z - l / 2 + 0.03, r], [z - l / 2 - 0.004, gross], [z - l / 2 - 0.045, gross * 1.04], [z - l / 2 - 0.047, gross * 0.95], [z - l / 2 - 0.036, gross * 0.88]], 28), 'schwarz', [0, y, 0])
  for (const [a, x, yy] of [[0, 0, 1], [PI / 2, 1, 0]]) { p.add(knopf([[-0.013, 0.0088], [-0.012, 0.0098], [0.004, 0.0098], [0.006, 0.0084], [0.013, 0.0084]], 20).rotateX(PI / 2).rotateZ(-a), 'schwarz', [x * (r + 0.01), y + yy * (r + 0.01), z]) }
  for (const dz of [-l * 0.27, l * 0.27]) {
    p.add(dreh([[-0.0075, r + 0.0005], [-0.0075, r + 0.004], [0.0075, r + 0.004], [0.0075, r + 0.0005]], 24), 'stahl', [0, y, z + dz])
    p.add(fase(0.024, y - r - base + 0.002, 0.015, 0.0015), 'stahl', [0, (y - r + base) / 2, z + dz])
    for (const s of [-1, 1]) p.add(cylY(0.0024, 0.0024, 0.034, 8), 'blank', [s * 0.0165, y, z + dz], [], { scale: [1, 0.5, 1] })
  }
  p.add(new THREE.SphereGeometry(gross * 2.4, 20, 6, 0, PI * 2, 0, 0.4).rotateX(-PI / 2), 'lens', [0, y, z - l / 2 - 0.036 + gross * 2.36])
  for (const [q, dz] of [[r * 1.31, l / 2 + 0.0282], [gross * 0.97, -l / 2 - 0.03]]) p.add(cylZ(q, q, 0.001, 20), 'gummi', [0, y, z + dz]) // dunkler Grund hinter dem Glas, sonst sieht man durchs Rohr
  p.add(cylZ(r * 1.02, r * 1.02, 0.001, 20), 'lens', [0, y, z + l / 2 + 0.0294])
}
export function laserBox(p, x, y, z) {
  p.add(roundBox(0.022, 0.024, 0.056, 0.003), 'schwarz', [x, y, z]); p.add(dreh([[0.002, 0.007], [-0.004, 0.0078], [-0.007, 0.0072], [-0.007, 0.004]], 14), 'stahl', [x, y + 0.004, z - 0.028]); p.add(cylZ(0.0036, 0.0036, 0.001, 10), 'laser', [x, y + 0.004, z - 0.0345])
  p.add(fase(0.012, 0.003, 0.018, 0.0008), 'gummi', [x, y + 0.0135, z + 0.008])
  return V(x, y + 0.004, z - 0.036)
}
export function stift(p, x, y, z, r = 0.0028, key = 'blank') { p.add(knopf([[-0.0008, r * 0.6], [-0.0008, r * 0.92], [0.001, r], [0.003, r]], 12).rotateY(-Math.sign(x) * PI / 2), key, [x, y, z]) }
// Vordergriff (Aufsatz) unter dem Handschutz
export function vordergriff(p, y, z, key = 'kunst', group) {
  p.add(fase(0.021, 0.008, 0.044, 0.0014), 'schwarz', [0, y - 0.003, z], [], { group })
  const rs = [[0, 0.0265, 0.031], [0.006, 0.0255, 0.029], [0.02, 0.0245, 0.0275], [0.034, 0.0262, 0.0295], [0.048, 0.025, 0.028], [0.062, 0.0262, 0.0295], [0.076, 0.0255, 0.0285], [0.084, 0.0275, 0.031], [0.088, 0.025, 0.028]].map(([t, w, h]) => ring(V(0, y - 0.006 - t, z + t * 0.12), R, V(0, 0, 1), w, h, 2.4, 22))
  p.add(haut(rs, { wear: 0.15 }), key, [], [], { group })
}
// Schulterstütze: schlankes Rohr, flacher Kolben mit Durchbruch, schmale Wange und Gummikappe. Rohr ab z0, Kolben bis z1.
// Der Kolben ist bewusst schmal und dunkel: er sitzt dicht am Auge und soll als angelegter Schaft lesbar sein, nicht als Klotz.
export function schulterstuetze(p, z0, z1, y, { key = 'kunst', b = 0.027 } = {}) {
  p.add(dreh([[z0 - 0.004, 0.0165], [z0 + 0.004, 0.0172], [z0 + 0.007, 0.013], [z0 + 0.016, 0.013], [z0 + 0.0165, 0.0122], [z1 - 0.02, 0.0122]], 22), 'schwarz', [0, y, 0])
  p.add(dreh([[z0 + 0.017, 0.0126], [z0 + 0.018, 0.0152], [z0 + 0.026, 0.0152], [z0 + 0.027, 0.0126]], 22), 'stahl', [0, y, 0]) // Rändelring
  for (let i = 0; i < 4; i++) p.add(cylY(0.0026, 0.0026, 0.002, 8), 'gummi', [0, y - 0.0121, z0 + 0.036 + i * 0.013])
  const v = z0 + 0.078, h = z1
  const umriss = [[v, y + 0.0135], [h - 0.012, y + 0.0165], [h, y + 0.013], [h, y - 0.098], [h - 0.012, y - 0.103], [h - 0.028, y - 0.095], [v + 0.03, y - 0.021], [v, y - 0.0145]]
  const luecke = [[v + 0.05, y - 0.017], [h - 0.024, y - 0.017], [h - 0.024, y - 0.074]]
  p.add(platte(umriss, b * 0.8, { b: 0.0026, loecher: [luecke], seg: 2 }), key)
  p.add(haut([[v + 0.002, 0.9], [v + 0.007, 1], [h - 0.02, 1.02], [h - 0.012, 0.96]].map(([z, k]) => ring(V(0, y + 0.001, z), R, H, b * 1.1 * k, 0.031 * k, 3, 24)), { wear: 0.1 }), key)
  p.add(platte([[h - 0.002, y + 0.0175], [h + 0.009, y + 0.015], [h + 0.0125, y - 0.04], [h + 0.009, y - 0.1], [h - 0.002, y - 0.104]], b, { b: 0.003, seg: 2 }), 'gummi')
  for (let i = 0; i < 7; i++) p.add(fase(b * 0.9, 0.0028, 0.003, 0.0008), 'gummi', [0, y - 0.008 - i * 0.0125, h + 0.0125])
  p.add(cylY(0.0036, 0.0036, b * 0.84, 12), 'blank', [0, y - 0.022, v + 0.02], [0, 0, PI / 2])
}
// ---------- Handarbeit der Rebellen: Klebeband, Stoffwickel, aufgemaltes Zeichen ----------
// Schräg gewickeltes Band um ein Rohr oder einen Schaft: Mitte (x, y), z0 → z1, w × h = Querschnitt darunter, e = Kantigkeit
export function wickel(p, key, z0, z1, y, w, h, { x = 0, lagen = 3, e = 2.4, schief = 0.12, auf = 0.0011, group } = {}) {
  const l = (z1 - z0) / lagen, n = istGrob() ? 1 : lagen
  for (let i = 0; i < n; i++) {
    const a = z0 + (n === 1 ? 0 : i * l), b = n === 1 ? z1 : a + l * 1.22, d = auf * (1 + (i % 2) * 0.55), s = schief * (i % 2 ? 0.7 : 1), r = V(1, 0, s).normalize(), q = V(0, 1, s * 0.4)
    p.add(haut([[a, 0.2], [a + 0.0007, 1], [(a + b) / 2, 1.18], [b - 0.0007, 1], [b, 0.2]].map(([z, k]) => ring(V(x, y, z), r, q, w + d * 2 * k, h + d * 2 * k, e, 24)), { wear: 0.15 }), key, [], [], { group })
  }
}
// Stoffstreifen mit Knoten und zwei flatternden Enden; seite = Richtung des Knotens (−1 links, 1 rechts)
export function stoffband(p, z, y, w, h, { l = 0.03, seite = -1, key = 'stoff', group, e = 2.4, enden = 1 } = {}) {
  wickel(p, key, z - l / 2, z + l / 2, y, w, h, { lagen: 3, e, auf: 0.0019, schief: 0.22, group })
  const kx = seite * (w / 2 + 0.004), ky = y + h * 0.12
  p.add(haut([[-0.006, 0.4], [-0.003, 1], [0.003, 1], [0.006, 0.4]].map(([t, k]) => ring(V(kx, ky, z + t), R, H, 0.0105 * k, 0.013 * k, 2.2, 14)), { wear: 0.2 }), key, [], [], { group })
  for (const [dz, len, br] of [[0.012, 0.05, 0.011], [-0.007, 0.036, 0.009]]) {
    const S = []
    for (let i = 0; i <= 5; i++) { const t = i / 5; S.push(ring(V(kx + seite * Math.sin(t * 2.6) * 0.007, ky - t * len * enden, z + dz * t * 1.6 + Math.sin(t * 5) * 0.002), V(0, 0, 1), V(1, 0.3, 0).normalize(), br * (0.75 + t * 0.4), 0.0016, 3, 10)) }
    p.add(haut(S, { wear: 0.3 }), key, [], [], { group })
  }
}
// Zeichen der Leute aus dem Viertel (frei erfunden): Hausgiebel über einem gebrochenen Balken, mit dem Pinsel aufgemalt.
export function zeichen(p, x, y, z, k = 0.034, { group, neig = 0, key = 'zeichen' } = {}) { const s = Math.sign(x) || 1; p.add(new THREE.PlaneGeometry(k * 1.35, k).rotateY(s * PI / 2), key, [x + s * 0.0004, y, z], [neig, 0, 0], { group }) }
