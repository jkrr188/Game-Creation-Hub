// Figuren für das Zu-Fuß-Kit: Körper, Uniform und Ausrüstung als EINE Geometrie je Uniform (1 Draw-Call je Figur).
// Weiche Körperteile sind Hüllen aus Ringen (huelle), Ausrüstung sind gefaste Kästen. Stoffmuster, Schmutz, Gesicht und
// Aufnäher macht das Material (mats.js, 'soldier') aus der Ruhelage und aus einem kleinen Bild (figurBild).
// Ecken-Attribute: color (Farbe × Verdeckung) · fig = (Stoffart, Leuchten, Seite, Tarnmuster) · uv (Gesicht, Aufnäher)
//   Stoffart 0 Stoff · 1 Hartschale · 2 Haut · 3 Metall · 4 Visier · Seite 0 Polizei · 1 Rebellen
// Ruhelage: Blick +Z, Füße auf y = 0, Arme hängen. Waffe und Schild liegen in der Ruhelage weit neben dem Körper
// (WAFFE0, SCHILD0), pose() in soldier.js holt sie an ihren Platz.
import * as THREE from 'three/webgpu'
import { fase } from './parts.js'
import { verdeckung } from './verdeckung.js'

// Knochen: [Name, Eltern-Index, Position relativ zum Eltern-Knochen]
export const WAFFE0 = [1.2, 1, 0], SCHILD0 = [-1.4, 1, 0]
export const BONES = [
  ['root', -1, [0, 0, 0]], ['hips', 0, [0, 0.95, 0]], ['spine', 1, [0, 0.12, 0]], ['head', 2, [0, 0.42, 0]],
  ['armL', 2, [0.205, 0.33, 0]], ['foreL', 4, [0, -0.27, 0]], ['armR', 2, [-0.205, 0.33, 0]], ['foreR', 6, [0, -0.27, 0]],
  ['legL', 1, [0.1, -0.03, 0]], ['shinL', 8, [0, -0.44, 0]], ['legR', 1, [-0.1, -0.03, 0]], ['shinR', 10, [0, -0.44, 0]],
  ['waffe', 2, [WAFFE0[0], WAFFE0[1] - 1.07, 0]], ['schild', 1, [SCHILD0[0], SCHILD0[1] - 0.95, 0]],
]
export const B = Object.fromEntries(BONES.map(([n], i) => [n, i]))

// ---------- Uniformen ----------
// bau = welche Teile die Figur trägt, der Rest sind Farben. KORDON ist die erfundene Sonderpolizei der Kampagne Häuserkampf:
// dunkelblau mit signalgelben Streifen; jede Einheit hat eine eigene Silhouette. Rebellen: Tarnjacke, Jeans, türkises Tuch.
const SOLDAT = { kopf: 'helm', weste: true, rucksack: true, waffe: 'gewehr' }
const SCHWER = { kopf: 'vollhelm', weste: true, platten: true, waffe: 'mg' }
export const SQUADS = {
  stadt: { bau: SOLDAT, cloth: 0x50555a, cloth2: 0x3c4045, vest: 0x26292c, helm: 0x2e3135, skin: 0xc09474, boots: 0x161616, gear: 0x1b1d1f, tarn: 0.5 },
  wald: { bau: SOLDAT, cloth: 0x4f5a3a, cloth2: 0x3d4630, vest: 0x2f3626, helm: 0x3e4732, skin: 0xb98a6a, boots: 0x1e1b18, gear: 0x24261f, tarn: 1 },
  wueste: { bau: SOLDAT, cloth: 0x9c8560, cloth2: 0x846f4e, vest: 0x6d5c41, helm: 0x8a7655, skin: 0xa77a58, boots: 0x3a2e22, gear: 0x4a3f2e, tarn: 0.7 },
  schwer: { bau: SCHWER, cloth: 0x33363a, cloth2: 0x2a2d30, vest: 0x16181a, helm: 0x1b1d20, skin: 0x22252a, boots: 0x101010, gear: 0x4a3326, platte: 0x24272b, zeichen: 0xc2571c },
  sturm: { bau: { ...SOLDAT, waffe: 'mp' }, cloth: 0x5d4a3c, cloth2: 0x3a3330, vest: 0x3a2320, helm: 0x3a2f2a, skin: 0xb88a6c, boots: 0x181412, gear: 0x7a2a20 },
  // Stil-Uniformen (squadFor tauscht sie beim Stilwechsel): Comic-Schurken in Rot/Gelb, Neon-Trupp dunkel mit Leucht-Teilen
  comic: { bau: SOLDAT, cloth: 0xe0342f, cloth2: 0x2f3f7a, vest: 0x27305a, helm: 0xffc21a, skin: 0xffcfa6, boots: 0x1c1c28, gear: 0x46518c },
  neon: { bau: SOLDAT, cloth: 0x241a44, cloth2: 0x1a1434, vest: 0x3a1250, helm: 0xff2bd6, skin: 0x8a6a9a, boots: 0x0c0a16, gear: 0x00b8d8 },
  comic_schwer: { bau: SCHWER, cloth: 0x5b2a86, cloth2: 0x3c1d5e, vest: 0x2a1445, helm: 0x3ad06a, skin: 0xffcfa6, boots: 0x1c1c28, gear: 0x7a4fb0, platte: 0x3ad06a, zeichen: 0xffd21f },
  neon_schwer: { bau: SCHWER, cloth: 0x1c1030, cloth2: 0x140b24, vest: 0x40200a, helm: 0xff8a1a, skin: 0x8a6a9a, boots: 0x0c0a16, gear: 0xffb02e, platte: 0x5a2c08, zeichen: 0xffd45a },
  infected: { bau: { kopf: 'glatze', augen: 0xff952a }, cloth: 0x493535, cloth2: 0x383731, vest: 0x33211e, helm: 0x575447, skin: 0x99a28a, boots: 0x20201f, gear: 0x84392c },
  // Zivilist (Geisel, Begleiter): Hemd und Jeans, ohne Helm, Weste und Gewehr
  zivil: { bau: { kopf: 'haar' }, cloth: 0x7f8ea3, cloth2: 0x2f3b55, vest: 0x7f8ea3, helm: 0x3a2a1c, skin: 0xc69a7a, boots: 0x3b2a1e, gear: 0x2f3b55 },
  // KORDON: Streife (hellblaues Hemd, Einsatzmütze), Schild (weißer Helm, großer Schild), Rammtrupp (breit, geschlossener Helm,
  // orange), Scharfschütze (grauer Umhang, Kapuze, langes Gewehr), Greifer (Sturmhaube, rote Armbinde)
  pol_streife: { bau: { kopf: 'muetze', weste: true, streifen: true, name: true, waffe: 'gewehr' }, cloth: 0xa6c4ea, cloth2: 0x26365a, vest: 0x161d2b, helm: 0x1a2338, skin: 0xc09474, boots: 0x121316, gear: 0x10141c, zeichen: 0xe6f25a },
  pol_schild: { bau: { kopf: 'visierhelm', weste: true, polster: true, streifen: true, schild: true, waffe: 'pistole' }, cloth: 0x2c3c5e, cloth2: 0x263452, vest: 0x2f3e5e, helm: 0xf2f5f8, skin: 0x9fb4c4, boots: 0x121316, gear: 0x151a24, platte: 0x4a5c80, zeichen: 0xe6f25a, schild: 0x3f5f98 },
  pol_schwer: { bau: { kopf: 'vollhelm', weste: true, platten: true, streifen: true, name: true, waffe: 'mg' }, cloth: 0x20242e, cloth2: 0x1a1e27, vest: 0x15181f, helm: 0x242934, skin: 0x22252a, boots: 0x0e0f11, gear: 0x14161b, platte: 0x2c3340, schulter: 0xd2601a, zeichen: 0xff7a1c },
  pol_schuetze: { bau: { kopf: 'kapuze', umhang: true, waffe: 'langgewehr' }, cloth: 0x3a4454, cloth2: 0x2a3240, vest: 0x2a3240, helm: 0xaeb8c0, skin: 0xb48a6c, boots: 0x15171b, gear: 0x20262f, tuch: 0xaeb8c0, zeichen: 0xff3a2a, tarn: 0.35 },
  pol_greifer: { bau: { kopf: 'haube', weste: true, binde: true, name: true, waffe: 'mp' }, cloth: 0x2b3852, cloth2: 0x1f2b45, vest: 0x161a22, helm: 0x14161b, skin: 0xb98a6a, boots: 0x121316, gear: 0x10141c, zeichen: 0xff3f2c },
  rebell: { bau: { kopf: 'zopf', jacke: true, tuch: true, binde: true, seite: 1 }, cloth: 0x7c7d5c, cloth2: 0x3a4c6c, vest: 0x5a5540, helm: 0x4a2f1e, skin: 0xc69a7a, boots: 0x4a3524, gear: 0x3b3226, tuch: 0x1fb8a6, zeichen: 0x1fb8a6, tarn: 1 },
}
// Farben je Art-Style; alles andere bleibt. Comic: satt, Neon: Polizei Magenta bis Orange, Rebellen Cyan (wie der Spieler)
const STIL = {
  comic: {
    pol_streife: { cloth: 0x4fa6ff, cloth2: 0x1f3a8a, vest: 0x1b2456, helm: 0x1b2f7a, skin: 0xffcfa6, zeichen: 0xffe21f },
    pol_schild: { cloth: 0x2d56c8, cloth2: 0x1f3a8a, vest: 0x24409a, helm: 0xffffff, platte: 0x3f6be0, schild: 0x2f6af0, zeichen: 0xffe21f },
    pol_schwer: { cloth: 0x39305e, cloth2: 0x2a234a, vest: 0x1f1938, helm: 0x4a3f86, platte: 0x4a3f86, schulter: 0xff7a1c, zeichen: 0xff7a1c },
    pol_schuetze: { cloth: 0x5a628c, cloth2: 0x3c4268, helm: 0xb9c2d8, tuch: 0xb9c2d8, skin: 0xffcfa6, zeichen: 0xff2d3a },
    pol_greifer: { cloth: 0x2d56c8, cloth2: 0x1f3a8a, vest: 0x1b1b2e, helm: 0x1b1b2e, skin: 0xffcfa6, zeichen: 0xff2d3a },
    rebell: { cloth: 0x6fc04a, cloth2: 0x3a5fa8, helm: 0x8a4a22, skin: 0xffcfa6, tuch: 0x14d6c0, zeichen: 0x14d6c0 },
  },
  neon: {
    pol_streife: { cloth: 0x8a1f7a, cloth2: 0x2a1240, vest: 0x1c0c30, helm: 0xff2bd6, skin: 0x8a6a9a, zeichen: 0xff5ae0 },
    pol_schild: { cloth: 0x4a1a5c, cloth2: 0x2a1240, vest: 0x3a1250, helm: 0xffb8f4, platte: 0x5c1a5c, schild: 0x7a1f8a, zeichen: 0xff2bd6 },
    pol_schwer: { cloth: 0x2a1420, cloth2: 0x1c0c18, vest: 0x2a1208, helm: 0x7a3408, platte: 0x5a2c08, schulter: 0xb85a10, zeichen: 0xff9a1a },
    pol_schuetze: { cloth: 0x3a1a3a, cloth2: 0x24102c, helm: 0x6a2a5a, tuch: 0x6a2a5a, skin: 0x8a6a9a, zeichen: 0xff2a3a },
    pol_greifer: { cloth: 0x3a1240, cloth2: 0x2a1240, vest: 0x1c0c30, helm: 0x1c0c20, skin: 0x8a6a9a, zeichen: 0xff2a3a },
    rebell: { cloth: 0x0a5a50, cloth2: 0x123a5a, helm: 0x0a3a44, skin: 0x6a8a9a, tuch: 0x00ffd0, zeichen: 0x00ffd0 },
  },
}
export const farben = (squad, style) => ({ ...(SQUADS[squad] || SQUADS.stadt), ...STIL[style]?.[squad] })
export const hatStil = (squad, style) => !!STIL[style]?.[squad]

// ---------- Baukasten ----------
const st = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t) }
const LEER = [0.97, 0.03] // weiße Stelle im Figurenbild
class Bau {
  constructor(stufe) { this.stufe = stufe; this.pos = []; this.nor = []; this.uv = []; this.col = []; this.fig = []; this.si = []; this.sw = []; this.idx = []; this.n = 0 }
  // o = { farbe, art, leucht, seite, tarn, knochen: 'name' | (x, y, z) => [a, b, anteil b], uv: (x, y, z) => [u, v] }
  nimm(pos, nor, idx, o) {
    const c = new THREE.Color(o.farbe ?? 0xffffff), fest = typeof o.knochen === 'string' ? B[o.knochen] : -1, s = this.n, n = pos.length / 3
    for (let i = 0; i < n; i++) {
      const x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2]
      this.pos.push(x, y, z); this.nor.push(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]); this.col.push(c.r, c.g, c.b)
      this.uv.push(...(o.uv ? o.uv(x, y, z) : LEER)); this.fig.push(o.art || 0, o.leucht || 0, this.seite || 0, o.tarn || 0)
      if (fest >= 0) { this.si.push(fest, 0, 0, 0); this.sw.push(1, 0, 0, 0) }
      else { const [a, b, k] = o.knochen(x, y, z); this.si.push(B[a], B[b ?? a], 0, 0); this.sw.push(1 - k, k, 0, 0) }
    }
    for (const i of idx) this.idx.push(i + s)
    this.n += n
  }
  // Hülle über Ringe gleicher Punktzahl ([[x, y, z], …] je Ring), Enden mit Deckel; Normalen laufen weich um den Ring
  huelleP(ringe, o) {
    const n = ringe[0].length, pos = [], idx = []
    for (const r of ringe) for (const p of r) pos.push(p[0], p[1], p[2])
    for (let k = 0; k + 1 < ringe.length; k++) for (let i = 0; i < n; i++) { const j = (i + 1) % n, a = k * n + i, b = k * n + j; idx.push(a, a + n, b, b, a + n, b + n) }
    for (const [k, um] of [[0, false], [ringe.length - 1, true]]) {
      if (o.offen) break
      const m = [0, 0, 0]; for (const p of ringe[k]) for (let q = 0; q < 3; q++) m[q] += p[q] / n
      const s = pos.length / 3; pos.push(...m); for (const p of ringe[k]) pos.push(...p)
      for (let i = 0; i < n; i++) { const j = (i + 1) % n; um ? idx.push(s, s + 1 + j, s + 1 + i) : idx.push(s, s + 1 + i, s + 1 + j) }
    }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setIndex(idx)
    // Umlaufsinn nach außen: Vorzeichen des Volumens
    let v = 0
    for (let i = 0; i < idx.length; i += 3) { const a = idx[i] * 3, b = idx[i + 1] * 3, c = idx[i + 2] * 3; v += pos[a] * (pos[b + 1] * pos[c + 2] - pos[b + 2] * pos[c + 1]) - pos[a + 1] * (pos[b] * pos[c + 2] - pos[b + 2] * pos[c]) + pos[a + 2] * (pos[b] * pos[c + 1] - pos[b + 1] * pos[c]) }
    if (v < 0) { for (let i = 0; i < idx.length; i += 3) [idx[i + 1], idx[i + 2]] = [idx[i + 2], idx[i + 1]]; g.setIndex(idx) }
    g.computeVertexNormals(); this.nimm(pos, g.attributes.normal.array, idx, o); g.dispose()
  }
  // Ringe aus Maßen: [y, rx, rz, cx = 0, cz = 0, e = 2.2 (Superellipse, größer = kantiger)]; falten = Tiefe der Stofffalten (m)
  huelle(masse, o) {
    let l = masse, n = o.seg || 12
    if (this.stufe === 1) { n = Math.max(6, Math.round(n * 0.6)); l = masse.length > 5 ? masse.filter((_, i) => i % 2 === 0 || i === masse.length - 1) : masse }
    if (this.stufe === 0) { n = Math.min(6, Math.max(4, Math.round(n * 0.4))); l = masse.length > 4 ? masse.filter((_, i) => i % 3 === 0 || i === masse.length - 1) : masse }
    if (this.stufe === 2 && o.fein) { // Zwischenringe für Falten
      l = []; for (let i = 0; i < masse.length; i++) { l.push(masse[i]); if (i + 1 < masse.length) l.push(masse[i].map((v, k) => k === 5 ? v : ((v || 0) + (masse[i + 1][k] || 0)) / 2)) }
      l = l.map(m => { const q = [...m]; for (let k = 3; k < 5; k++) q[k] ??= 0; return q })
    }
    this.huelleP(l.map(([y, rx, rz, cx = 0, cz = 0, e = 2.2]) => {
      const ring = []
      for (let i = 0; i < n; i++) {
        const a = (i + 0.5) / n * Math.PI * 2, c = Math.cos(a), s = Math.sin(a)
        const f = o.falten && this.stufe === 2 ? 1 + o.falten / Math.max(rx, 0.03) * (Math.sin(y * 71 + a * 2.1) * 0.6 + Math.sin(y * 43 - a * 3.2 + 1.7) * 0.6) : 1
        ring.push([cx + Math.sign(c) * Math.abs(c) ** (2 / e) * rx * f, y, cz + Math.sign(s) * Math.abs(s) ** (2 / e) * rz * f])
      }
      return ring
    }), o)
  }
  // Gefaster Kasten; auf den einfachen Stufen glatt
  kasten(w, h, d, pos, o, rot = [0, 0, 0], c = Math.min(w, h, d) * 0.18) {
    this.geo(this.stufe === 2 ? fase(w, h, d, c) : new THREE.BoxGeometry(w, h, d), pos, o, rot)
  }
  geo(g, [x, y, z], o, [rx, ry, rz] = [0, 0, 0], sk = [1, 1, 1]) {
    g.applyMatrix4(new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz)), new THREE.Vector3(...sk)))
    const p = g.attributes.position.array, idx = g.index ? g.index.array : Array.from({ length: p.length / 3 }, (_, i) => i)
    this.nimm(p, g.attributes.normal.array, idx, o); g.dispose()
  }
  rohr(r1, r2, l, pos, o, rot = [0, 0, 0], seg = 10) { this.geo(new THREE.CylinderGeometry(r2, r1, l, this.stufe === 2 ? seg : this.stufe ? 6 : 4).rotateX(Math.PI / 2), pos, o, rot) } // entlang +Z, r1 hinten
  // Aufnäher: Rechteck mit Bildausschnitt [u0, v0, u1, v1], zeigt nach +Z (rot dreht)
  bild(w, h, pos, feld, o, rot) {
    const [u0, v0, u1, v1] = feld, g = new THREE.PlaneGeometry(w, h), uv = g.attributes.uv; let i = 0
    const werte = []; for (let k = 0; k < 4; k++) werte.push([u0 + uv.getX(k) * (u1 - u0), v0 + uv.getY(k) * (v1 - v0)])
    this.geo(g, pos, { ...o, uv: () => werte[i++] }, rot)
  }
  fertig() {
    const g = new THREE.BufferGeometry(), f = (a, k) => new THREE.Float32BufferAttribute(a, k)
    // Verdeckung: Achseln, unter der Weste, zwischen den Beinen dunkler – in die Eckfarbe gerechnet
    if (this.stufe) {
      const P = new Float32Array(this.idx.length * 3), N = new Float32Array(this.idx.length * 3)
      this.idx.forEach((v, i) => { for (let k = 0; k < 3; k++) { P[i * 3 + k] = this.pos[v * 3 + k]; N[i * 3 + k] = this.nor[v * 3 + k] } })
      const t = new THREE.BufferGeometry(); t.setAttribute('position', f(P, 3)); t.setAttribute('normal', f(N, 3)); t.setAttribute('wear', f(new Float32Array(this.idx.length), 1))
      verdeckung([t], 0.021); const vw = t.attributes.vw.array
      const ao = new Float32Array(this.n).fill(1); this.idx.forEach((v, i) => { ao[v] = vw[i * 2 + 1] }); t.dispose()
      for (let i = 0; i < this.n; i++) { const k = 0.34 + 0.66 * Math.min(1, ao[i] * 1.12); for (let q = 0; q < 3; q++) this.col[i * 3 + q] *= k }
    }
    g.setAttribute('position', f(this.pos, 3)); g.setAttribute('normal', f(this.nor, 3)); g.setAttribute('uv', f(this.uv, 2)); g.setAttribute('color', f(this.col, 3)); g.setAttribute('fig', f(this.fig, 4))
    g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(this.si, 4)); g.setAttribute('skinWeight', f(this.sw, 4)); g.setIndex(this.idx)
    g.computeBoundingSphere()
    return g
  }
}

// ---------- Figurenbild (Gesicht, Aufnäher) ----------
// 256 × 128, v = 0 unten: links das Gesicht (0…0,5 × 0…1), rechts oben KORDON, Mitte Nummer und Zeichen, rechts unten weiß
export const FELD = { gesicht: [0, 0, 0.5, 1], name: [0.5, 0.75, 1, 1], nummer: [0.5, 0.5, 0.75, 0.75], zeichen: [0.75, 0.5, 1, 0.75], schraffe: [0.5, 0.25, 0.75, 0.5], sicht: [0.75, 0.25, 1, 0.5] }
let bilder = null
export function figurBild(grob) {
  if (!bilder) {
    const c = document.createElement('canvas'); c.width = 512; c.height = 256
    const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, 512, 256)
    // Gesicht: 256 × 256, Stirn oben. Die Hautfarbe kommt aus der Ecke, hier stehen nur Schatten und Züge
    const el = (x, y, rx, ry, f) => { g.fillStyle = f; g.beginPath(); g.ellipse(x, y, rx, ry, 0, 0, 7); g.fill() }
    const weich = (x, y, r, a) => { const q = g.createRadialGradient(x, y, 0, x, y, r); q.addColorStop(0, `rgba(70,30,20,${a})`); q.addColorStop(1, 'rgba(70,30,20,0)'); g.fillStyle = q; g.fillRect(x - r, y - r, r * 2, r * 2) }
    g.save(); g.beginPath(); g.rect(20, 0, 216, 256); g.clip()
    for (const s of [-1, 1]) {
      const x = 128 + s * 47; weich(x, 112, 42, 0.42); el(x, 114, 20, 8.5, '#ebe6de'); el(x - s * 2, 114, 8.5, 8.5, '#2a1c14'); el(x + 1, 111, 2.6, 2.6, '#fff')
      g.strokeStyle = '#3a2418'; g.lineWidth = 4; g.beginPath(); g.moveTo(x - 19, 112); g.quadraticCurveTo(x, 100, x + 19, 112); g.stroke()
      g.lineWidth = 9; g.strokeStyle = 'rgba(48,28,18,.9)'; g.beginPath(); g.moveTo(x - s * 22, 94); g.quadraticCurveTo(x, 84, x + s * 24, 92); g.stroke()
      weich(128 + s * 17, 158, 12, 0.6); weich(128 + s * 66, 172, 44, 0.24)
    }
    weich(128, 214, 60, 0.42) // Bartschatten
    g.fillStyle = 'rgba(150,78,66,.6)'; g.beginPath(); g.moveTo(88, 192); g.quadraticCurveTo(128, 184, 168, 192); g.quadraticCurveTo(128, 205, 88, 192); g.fill()
    g.strokeStyle = 'rgba(60,22,16,.85)'; g.lineWidth = 3.5; g.beginPath(); g.moveTo(84, 192); g.quadraticCurveTo(128, 195, 172, 192); g.stroke()
    g.restore()
    // KORDON: heller Aufnäher mit dunkler Schrift
    g.fillStyle = '#10141c'; g.fillRect(256, 0, 256, 64); g.fillStyle = '#f2f4ea'; g.font = '900 50px "Arial Narrow", Arial, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'
    g.save(); g.translate(384, 35); g.scale(Math.min(1.1, 236 / g.measureText('KORDON').width), 1); g.fillText('KORDON', 0, 0); g.restore()
    g.fillStyle = '#10141c'; g.fillRect(256, 64, 128, 64); g.fillStyle = '#f2f4ea'; g.font = '900 52px Arial, sans-serif'; g.fillText('K7', 320, 99)
    // Zeichen: offener Ring mit Balken (erfunden)
    g.fillStyle = '#10141c'; g.fillRect(384, 64, 128, 64); g.strokeStyle = '#f2f4ea'; g.lineWidth = 9; g.beginPath(); g.arc(448, 96, 21, -1.1, 4.24); g.stroke(); g.fillStyle = '#f2f4ea'; g.fillRect(443, 68, 10, 34)
    // Schraffe: gelb-dunkle Streifen (Schild), Farbe aus der Ecke
    g.save(); g.beginPath(); g.rect(256, 128, 128, 64); g.clip(); g.fillStyle = '#15181f'; g.fillRect(256, 128, 128, 64); g.fillStyle = '#fff'; for (let x = -64; x < 192; x += 42) { g.beginPath(); g.moveTo(256 + x, 192); g.lineTo(256 + x + 21, 192); g.lineTo(256 + x + 85, 128); g.lineTo(256 + x + 64, 128); g.fill() } g.restore()
    // Sichtfenster: heller Verlauf mit Spiegelung
    const q = g.createLinearGradient(384, 128, 512, 192); q.addColorStop(0, '#8fa6b8'); q.addColorStop(0.45, '#dfeaf2'); q.addColorStop(0.5, '#5a6c7c'); q.addColorStop(1, '#a9bccb'); g.fillStyle = q; g.fillRect(384, 128, 128, 64)
    const k = document.createElement('canvas'); k.width = 128; k.height = 64; k.getContext('2d').drawImage(c, 0, 0, 128, 64)
    bilder = [c, k].map((b, i) => { const t = new THREE.CanvasTexture(b); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; if (i) { t.magFilter = THREE.NearestFilter; t.minFilter = THREE.NearestFilter; t.generateMipmaps = false } return t })
  }
  return bilder[grob ? 1 : 0]
}

// ---------- Körper ----------
const armKn = (L) => (x, y) => y > 1.36 ? ['arm' + L, 'spine', st(1.4, 1.5, y) * 0.7] : ['arm' + L, 'fore' + L, st(1.17, 1.09, y)]
const beinKn = L => (x, y) => y > 0.7 ? ['leg' + L, 'hips', st(0.84, 0.99, y)] : ['leg' + L, 'shin' + L, st(0.53, 0.43, y)]
function koerper(p, c, k) {
  const dick = k.platten ? 1.12 : 1, hose = { farbe: c.cloth2, falten: 0.0045, fein: true, seg: 12, tarn: k.jacke ? 0 : (c.tarn || 0) * 0.8 }, jacke = { farbe: c.cloth, falten: 0.004, fein: true, tarn: c.tarn || 0 }
  for (const s of [1, -1]) {
    const L = s > 0 ? 'L' : 'R', x = 0.1 * s
    p.huelle([[0.985, 0.082, 0.1, x * 0.85], [0.9, 0.094, 0.105, x * 0.95], [0.8, 0.09, 0.098, x], [0.68, 0.08, 0.086, x], [0.57, 0.07, 0.075, x, 0.004], [0.49, 0.067, 0.073, x, 0.008], [0.42, 0.068, 0.073, x, -0.004], [0.34, 0.07, 0.076, x, -0.014], [0.26, 0.069, 0.076, x, -0.012], [0.2, 0.073, 0.079, x, -0.006], [0.155, 0.06, 0.066, x, -0.004]].map(m => [m[0], m[1] * dick, m[2] * dick, m[3], m[4]]), { ...hose, knochen: beinKn(L) })
    // Stiefel aus waagrechten Schnitten, Sohle dunkler
    const kn = 'shin' + L
    p.huelle([[0.235, 0.056, 0.062, x, -0.006], [0.17, 0.053, 0.06, x, -0.006], [0.115, 0.05, 0.07, x, 0.008], [0.08, 0.05, 0.1, x, 0.036, 2.6], [0.05, 0.053, 0.128, x, 0.052, 2.8], [0.028, 0.054, 0.132, x, 0.052, 2.8]], { farbe: c.boots, knochen: kn, art: 1, seg: 12 })
    p.huelle([[0.03, 0.057, 0.137, x, 0.052, 2.8], [0, 0.055, 0.134, x, 0.052, 2.8]], { farbe: 0x0c0c0d, knochen: kn, seg: 12 })
    // Arme
    p.huelle([[1.475, 0.03, 0.036, 0.185 * s], [1.45, 0.056, 0.062, 0.194 * s], [1.4, 0.066, 0.07, 0.206 * s], [1.32, 0.061, 0.066, 0.212 * s], [1.23, 0.054, 0.059, 0.214 * s], [1.14, 0.052, 0.056, 0.214 * s], [1.07, 0.052, 0.055, 0.214 * s, 0.002], [0.99, 0.046, 0.049, 0.214 * s], [0.93, 0.041, 0.043, 0.214 * s], [0.905, 0.036, 0.038, 0.214 * s]].map(m => [m[0], m[1] * dick, m[2] * dick, m[3], m[4]]), { ...jacke, knochen: armKn(L) })
    // Hand: Handteller und eingerollte Finger, bereit zum Greifen
    const H = { farbe: k.kopf === 'haar' || k.kopf === 'glatze' || k.seite ? c.skin : 0x1b1d21, art: k.kopf === 'haar' || k.seite ? 2 : 0, knochen: 'fore' + L }, hx = 0.214 * s
    p.huelle([[0.925, 0.03, 0.032, hx], [0.89, 0.026, 0.04, hx], [0.85, 0.027, 0.045, hx, 0.004], [0.815, 0.022, 0.04, hx, 0.006]], { ...H, seg: 9 })
    if (p.stufe === 2) for (let f = 0; f < 4; f++) { p.kasten(0.05, 0.03, 0.019, [hx - 0.018 * s, 0.808 - (f === 3 ? -0.006 : 0), -0.026 + f * 0.0215], H, [0, 0, 0.25 * s], 0.006); p.kasten(0.024, 0.04, 0.018, [hx - 0.042 * s, 0.828, -0.026 + f * 0.0215], H, [0, 0, 0.1 * s], 0.006) }
    else p.kasten(0.05, 0.035, 0.08, [hx - 0.02 * s, 0.812, 0.006], H)
    p.kasten(0.022, 0.055, 0.022, [hx - 0.022 * s, 0.862, 0.046], H, [-0.5, 0, 0.35 * s], 0.006)
  }
  // Becken und Rumpf
  p.huelle([[0.85, 0.07, 0.075], [0.89, 0.13, 0.1], [0.95, 0.158, 0.112], [1.03, 0.153, 0.108]], { ...hose, falten: 0, knochen: 'hips', seg: 16 })
  p.huelle([[1.0, 0.156, 0.112, 0, 0, 2.5], [1.08, 0.15, 0.108, 0, 0, 2.5], [1.17, 0.158, 0.112, 0, 0, 2.5], [1.27, 0.172, 0.12, 0, 0, 2.6], [1.36, 0.178, 0.118, 0, 0, 2.6], [1.42, 0.17, 0.105, 0, -0.004, 2.4], [1.465, 0.125, 0.085, 0, -0.008], [1.495, 0.07, 0.066, 0, -0.01]].map(m => [m[0], m[1] * dick, m[2] * dick, m[3], m[4], m[5]]), { ...jacke, seg: 18, knochen: (x, y) => ['spine', 'hips', st(1.12, 1.0, y)] })
  p.huelle([[1.045, 0.166 * dick, 0.12 * dick], [0.995, 0.167 * dick, 0.121 * dick]], { farbe: c.gear, art: 1, knochen: 'hips', seg: 16 })
  p.kasten(0.05, 0.04, 0.02, [0, 1.02, 0.122 * dick], { farbe: 0x6c7076, art: 3, knochen: 'hips' })
}

function kopf(p, c, k) {
  const K = 'head', zu = ['visierhelm', 'vollhelm'].includes(k.kopf), haut = c.skin
  p.huelle([[1.575, 0.05, 0.054, 0, -0.008], [1.44, 0.056, 0.058, 0, -0.012]], { farbe: k.kopf === 'haube' ? c.helm : haut, art: 2, knochen: (x, y) => ['head', 'spine', st(1.53, 1.47, y)], seg: 10 })
  // Schädel; das Gesicht ist ein Bild, von vorn aufgelegt
  const [u0, , u1] = FELD.gesicht, gesicht = (x, y, z) => { const u = z > -0.01 ? 0.5 + x / 0.165 : x > 0 ? 0.985 : 0.015; return [u0 + Math.min(0.985, Math.max(0.015, u)) * (u1 - u0), Math.min(0.99, Math.max(0.01, (y - 1.515) / 0.25))] }
  p.huelle([[1.522, 0.026, 0.03, 0, 0.05], [1.535, 0.042, 0.05, 0, 0.036], [1.56, 0.056, 0.074, 0, 0.018], [1.595, 0.066, 0.088, 0, 0.007], [1.635, 0.072, 0.094, 0, 0.002], [1.675, 0.075, 0.097, 0, -0.002], [1.715, 0.073, 0.094, 0, -0.006], [1.75, 0.058, 0.076, 0, -0.008], [1.772, 0.03, 0.04, 0, -0.01]], { farbe: haut, art: 2, knochen: K, seg: 16, uv: gesicht })
  if (!zu) {
    p.geo(new THREE.ConeGeometry(0.015, 0.052, p.stufe ? 6 : 4), [0, 1.628, 0.102], { farbe: k.kopf === 'haube' ? c.helm : k.kopf === 'kapuze' ? c.gear : haut, art: 2, knochen: K }, [-0.3, 0, 0], [1, 1, 0.8]) // Nase
    if (p.stufe) for (const s of [1, -1]) p.kasten(0.014, 0.05, 0.028, [0.078 * s, 1.635, -0.004], { farbe: haut, art: 2, knochen: K }, [0, 0.25 * s, 0])
  }
  const kappe = (y0, rx, rz, hoch, o, cz = -0.006) => p.huelle([[y0, rx, rz, 0, cz], [y0 + hoch * 0.35, rx * 0.985, rz * 0.985, 0, cz], [y0 + hoch * 0.65, rx * 0.86, rz * 0.87, 0, cz], [y0 + hoch * 0.86, rx * 0.6, rz * 0.62, 0, cz], [y0 + hoch, rx * 0.16, rz * 0.18, 0, cz]], { seg: 16, knochen: K, ...o })
  const ohr = f => { for (const s of [1, -1]) p.rohr(0.034, 0.03, 0.028, [0.088 * s, 1.632, -0.004], { farbe: f, art: 1, knochen: K }, [0, Math.PI / 2 * s, 0], 12) }
  if (k.augen) for (const x of [-0.034, 0.034]) p.geo(new THREE.SphereGeometry(0.013, 6, 4), [x, 1.652, 0.09], { farbe: k.augen, leucht: 1, knochen: K })
  if (k.kopf === 'haar' || k.kopf === 'zopf') {
    p.huelle([[1.62, 0.076, 0.058, 0, -0.05], [1.68, 0.085, 0.085, 0, -0.03], [1.72, 0.086, 0.107, 0, -0.008], [1.765, 0.07, 0.09, 0, -0.01], [1.795, 0.032, 0.045, 0, -0.014]], { farbe: c.helm, knochen: K, seg: 14, falten: 0.004, fein: true })
    if (k.kopf === 'zopf') p.huelle([[1.7, 0.02, 0.02, 0, -0.1], [1.66, 0.034, 0.03, 0, -0.125], [1.56, 0.032, 0.026, 0, -0.135], [1.47, 0.02, 0.016, 0, -0.125], [1.43, 0.006, 0.006, 0, -0.12]], { farbe: c.helm, knochen: K, seg: 8, falten: 0.004, fein: true })
  }
  if (k.kopf === 'muetze') { // Einsatzmütze mit Schirm, Hörschutz
    kappe(1.692, 0.086, 0.108, 0.112, { farbe: c.helm })
    p.huelle([[1.702, 0.088, 0.11, 0, -0.006], [1.69, 0.088, 0.11, 0, -0.006]], { farbe: c.zeichen, leucht: 0.25, knochen: K, seg: 16 })
    p.huelleP([0, 1].map(o => Array.from({ length: 14 }, (_, i) => { const a = i < 7 ? (i / 6 - 0.5) * 2 : ((13 - i) / 6 - 0.5) * 2, vor = i < 7; return [a * (vor ? 0.07 : 0.078), 1.7 - o * 0.008 - (vor ? 0.022 : 0) - Math.abs(a) ** 2 * 0.012, vor ? 0.095 + 0.078 * Math.sqrt(1 - (a * 0.86) ** 2) : 0.095 - a * a * 0.05] })), { farbe: c.helm, art: 1, knochen: K })
    p.bild(0.056, 0.034, [0, 1.742, 0.1], FELD.zeichen, { knochen: K }, [-0.18, 0, 0]); ohr(0x15181e)
    if (p.stufe) p.rohr(0.004, 0.004, 0.08, [0.07, 1.585, 0.05], { farbe: 0x15181e, art: 1, knochen: K }, [0.35, -0.55, 0], 6)
  }
  if (k.kopf === 'helm') {
    kappe(1.672, 0.11, 0.132, 0.145, { farbe: c.helm, art: 1, tarn: c.tarn }); ohr(c.gear)
    p.huelle([[1.725, 0.114, 0.137, 0, -0.004], [1.685, 0.115, 0.138, 0, -0.004]], { farbe: c.gear, knochen: K, seg: 16 })
    p.kasten(0.13, 0.05, 0.04, [0, 1.706, 0.13], { farbe: 0x14181c, art: 1, knochen: K }, [-0.15, 0, 0], 0.012)
    if (p.stufe) p.kasten(0.04, 0.05, 0.03, [0, 1.75, 0.122], { farbe: 0x1b1f22, art: 3, knochen: K }, [-0.3, 0, 0])
    for (const s of [1, -1]) p.kasten(0.006, 0.14, 0.012, [0.07 * s, 1.605, 0.03], { farbe: c.gear, knochen: K }, [0.5, 0, -0.2 * s])
  }
  if (k.kopf === 'haube' || k.kopf === 'kapuze') { // Sturmhaube: nur der Augenstreifen bleibt frei
    p.huelle([[1.5, 0.062, 0.066, 0, -0.004], [1.525, 0.048, 0.062, 0, 0.026], [1.56, 0.062, 0.08, 0, 0.019], [1.6, 0.071, 0.0935, 0, 0.0075], [1.63, 0.0765, 0.0985, 0, 0.0035]], { farbe: k.kopf === 'haube' ? c.helm : c.gear, knochen: K, seg: 16 })
    if (k.kopf === 'haube') { p.huelle([[1.672, 0.08, 0.102, 0, -0.002], [1.72, 0.0785, 0.1, 0, -0.006], [1.755, 0.064, 0.083, 0, -0.008], [1.782, 0.03, 0.04, 0, -0.01]], { farbe: c.helm, knochen: K, seg: 16 }); p.huelle([[1.69, 0.08, 0.05, 0, -0.056], [1.6, 0.078, 0.05, 0, -0.05]], { farbe: c.helm, knochen: K, seg: 12 }); ohr(0x23272e); p.huelle([[1.755, 0.084, 0.018, 0, 0], [1.64, 0.092, 0.016, 0, 0]], { farbe: 0x23272e, art: 1, knochen: K, seg: 8 }) }
  }
  if (k.kopf === 'kapuze') { // Kapuze über dem Kopf, Schutzbrille mit rotem Glas
    p.huelleP([[1.47, 0.115, 0.1, -0.02], [1.56, 0.112, 0.12, -0.012], [1.66, 0.114, 0.132, -0.01], [1.74, 0.104, 0.132, -0.008], [1.795, 0.07, 0.1, -0.012], [1.825, 0.02, 0.04, -0.03]].map(([y, rx, rz, cz], q) => {
      const n = p.stufe === 2 ? 16 : p.stufe ? 10 : 6, w = q < 4 ? 0.62 : 0.2, r = [] // vorn offen: Außen- und Innenbogen
      for (let i = 0; i < n; i++) { const a = Math.PI / 2 + w + i / (n - 1) * (Math.PI * 2 - 2 * w); r.push([Math.cos(a) * rx, y, cz + Math.sin(a) * rz]) }
      for (let i = n - 1; i >= 0; i--) { const a = Math.PI / 2 + w + i / (n - 1) * (Math.PI * 2 - 2 * w); r.push([Math.cos(a) * rx * 0.88, y - 0.004, cz + Math.sin(a) * rz * 0.88]) }
      return r
    }), { farbe: c.helm, tarn: c.tarn, knochen: K, offen: true })
    p.kasten(0.142, 0.05, 0.05, [0, 1.655, 0.086], { farbe: 0x14181c, art: 1, knochen: K }, [0, 0, 0], 0.014)
    for (const s of [1, -1]) p.rohr(0.021, 0.023, 0.012, [0.034 * s, 1.655, 0.115], { farbe: c.zeichen, art: 1, leucht: 0.55, knochen: K }, [0, 0, 0], 10)
  }
  if (k.kopf === 'visierhelm') { // Einsatzhelm mit großem Klappvisier und Nackenschutz
    p.huelle([[1.575, 0.106, 0.096, 0, -0.045], [1.64, 0.116, 0.128, 0, -0.014], [1.7, 0.119, 0.137, 0, -0.008], [1.755, 0.11, 0.126, 0, -0.01], [1.805, 0.078, 0.092, 0, -0.014], [1.832, 0.02, 0.026, 0, -0.016]], { farbe: c.helm, art: 1, knochen: K, seg: 18 })
    const bogen = (r0, y) => { const n = p.stufe === 2 ? 12 : p.stufe ? 8 : 5, r = []; for (let i = 0; i < n; i++) { const a = Math.PI / 2 - 1.12 + i / (n - 1) * 2.24; r.push([Math.cos(a) * r0 * 0.93, y, -0.004 + Math.sin(a) * r0 * 1.12]) } for (let i = n - 1; i >= 0; i--) { const a = Math.PI / 2 - 1.12 + i / (n - 1) * 2.24; r.push([Math.cos(a) * (r0 - 0.008) * 0.93, y, -0.004 + Math.sin(a) * (r0 - 0.008) * 1.12]) } return r }
    p.huelleP([bogen(0.13, 1.512), bogen(0.137, 1.56), bogen(0.139, 1.63), bogen(0.136, 1.705)], { farbe: 0x5f7a92, art: 4, knochen: K, offen: true })
    p.huelleP([bogen(0.142, 1.7), bogen(0.141, 1.728)], { farbe: c.vest, art: 1, knochen: K, offen: true }); p.huelleP([bogen(0.134, 1.505), bogen(0.1345, 1.518)], { farbe: c.vest, art: 1, knochen: K, offen: true })
    p.bild(0.07, 0.036, [0, 1.766, 0.112], FELD.nummer, { knochen: K }, [-0.42, 0, 0])
    p.huelle([[1.59, 0.09, 0.05, 0, -0.082], [1.5, 0.1, 0.05, 0, -0.078]], { farbe: c.gear, knochen: K, seg: 10 })
  }
  if (k.kopf === 'vollhelm') { // geschlossener Panzerhelm: Kinnteil, leuchtender Sehschlitz, hoher Kragen
    p.huelle([[1.515, 0.07, 0.07, 0, 0.022, 2.6], [1.55, 0.098, 0.112, 0, 0.018, 2.8], [1.6, 0.11, 0.134, 0, 0.006, 2.8], [1.64, 0.114, 0.137, 0, 0.002, 2.6], [1.7, 0.118, 0.138, 0, -0.004, 2.5], [1.76, 0.11, 0.128, 0, -0.008], [1.81, 0.076, 0.09, 0, -0.012], [1.836, 0.02, 0.026, 0, -0.014]], { farbe: c.helm, art: 1, knochen: K, seg: 18 })
    p.kasten(0.19, 0.034, 0.03, [0, 1.662, 0.128], { farbe: 0x08090b, art: 1, knochen: K }, [0, 0, 0], 0.008); p.kasten(0.15, 0.012, 0.012, [0, 1.662, 0.142], { farbe: c.zeichen, art: 1, leucht: 0.9, knochen: K }, [0, 0, 0], 0.003)
    p.kasten(0.075, 0.05, 0.05, [0, 1.565, 0.13], { farbe: c.gear, art: 1, knochen: K }, [0.25, 0, 0], 0.014)
    for (const s of [1, -1]) { p.rohr(0.024, 0.02, 0.036, [0.056 * s, 1.552, 0.12], { farbe: 0x0c0d10, art: 1, knochen: K }, [0.2, 0.7 * s, 0], 10); p.kasten(0.02, 0.09, 0.11, [0.117 * s, 1.67, -0.01], { farbe: c.platte ?? c.gear, art: 1, knochen: K }, [0, 0, 0], 0.008) }
    p.huelle([[1.56, 0.148, 0.14, 0, -0.012], [1.52, 0.156, 0.148, 0, -0.01], [1.44, 0.165, 0.15, 0, -0.004]], { farbe: c.platte ?? c.gear, art: 1, knochen: 'spine', seg: 16 })
  }
  if (k.tuch) { p.huelle([[1.545, 0.074, 0.08, 0, 0.008], [1.515, 0.092, 0.098, 0, 0.006], [1.475, 0.1, 0.104, 0, 0.004], [1.445, 0.08, 0.088, 0, 0.006]], { farbe: c.tuch, falten: 0.007, fein: true, knochen: 'spine', seg: 14 }); p.huelle([[1.48, 0.03, 0.012, 0.045, 0.104], [1.4, 0.042, 0.012, 0.055, 0.128], [1.32, 0.03, 0.008, 0.06, 0.13]], { farbe: c.tuch, falten: 0.004, fein: true, knochen: 'spine', seg: 8 }) }
}

function ausruestung(p, c, k) {
  const S = 'spine', d = k.platten ? 1.12 : 1, hart = { farbe: c.gear, art: 1, knochen: S }, stoff = { farbe: c.gear, knochen: S }
  if (k.weste) {
    const V = { farbe: c.vest, knochen: S, seg: 18 }
    p.huelle([[1.09, 0.168, 0.128, 0, 0.002, 3.4], [1.12, 0.176, 0.137, 0, 0.002, 3.6], [1.24, 0.182, 0.142, 0, 0.002, 3.6], [1.34, 0.176, 0.139, 0, 0.002, 3.4], [1.41, 0.145, 0.126, 0, 0, 3]].map(m => [m[0], m[1] * d, m[2] * d, m[3], m[4], m[5]]), V)
    for (const s of [1, -1]) p.huelleP([[-0.1, 1.4], [-0.05, 1.475], [0.02, 1.488], [0.085, 1.45], [0.118, 1.38]].map(([z, y]) => [[0.075, 0], [0.128, -0.008], [0.128, -0.03], [0.075, -0.024]].map(([x, o]) => [x * s * d, y + o * 0.6 + 0.012, z * d])), V)
    // Taschen: drei Magazine vorn, Funkgerät, Verbandstasche
    if (!k.platten) for (const x of [-0.092, 0, 0.092]) { p.kasten(0.078, 0.125, 0.044, [x, 1.165, 0.156 - Math.abs(x) * 0.1], stoff, [0, x * 1.2, 0], 0.01); if (p.stufe === 2) p.kasten(0.08, 0.034, 0.05, [x, 1.218, 0.157 - Math.abs(x) * 0.1], { ...stoff, farbe: c.vest }, [0, x * 1.2, 0], 0.008) }
    p.kasten(0.052, 0.1, 0.036, [0.112, 1.33, 0.13 * d], hart, [0.05, 0.3, 0]); p.rohr(0.004, 0.003, 0.17, [0.13, 1.45, 0.12 * d], hart, [-Math.PI / 2, 0, 0], 5)
    p.kasten(0.06, 0.1, 0.12, [-0.19 * d, 1.14, 0.01], stoff)
  }
  // Holster und Beintasche
  if (k.weste || k.umhang) { p.kasten(0.05, 0.15, 0.09, [-0.2, 0.86, 0.01], { farbe: c.gear, art: 1, knochen: 'legR' }, [0, 0, -0.06], 0.012); p.kasten(0.045, 0.13, 0.12, [0.19, 0.8, 0.0], { farbe: c.cloth2, knochen: 'legL' }, [0, 0, 0.06], 0.012) }
  if (k.weste || k.jacke) for (const s of [1, -1]) p.huelle([[0.545, 0.066, 0.04, 0.1 * s, 0.045, 2.8], [0.5, 0.068, 0.046, 0.1 * s, 0.05, 3], [0.44, 0.06, 0.04, 0.1 * s, 0.043, 2.8]], { farbe: c.gear, art: 1, knochen: 'shin' + (s > 0 ? 'L' : 'R'), seg: 10 })
  if (k.rucksack) { p.huelle([[1.12, 0.12, 0.05, 0, -0.17, 3], [1.18, 0.135, 0.07, 0, -0.185, 3.4], [1.38, 0.13, 0.068, 0, -0.185, 3.4], [1.44, 0.11, 0.045, 0, -0.165, 3]], { farbe: c.gear, tarn: c.tarn, knochen: S, seg: 14 }); p.kasten(0.16, 0.12, 0.05, [0, 1.22, -0.26], { ...stoff, tarn: c.tarn }) }
  if (k.streifen) { // Signalstreifen um Brust, Rücken und Arme: leuchten schwach, damit man die Polizei auch nachts erkennt
    const Z = { farbe: c.zeichen, leucht: 0.35, knochen: S }
    p.huelle([[1.302, 0.1835 * d, 0.1445 * d, 0, 0.002, 3.6], [1.272, 0.185 * d, 0.1455 * d, 0, 0.002, 3.6]], { ...Z, seg: 18 })
    for (const s of [1, -1]) { p.huelle([[1.27, 0.062 * d, 0.067 * d, 0.213 * s], [1.245, 0.061 * d, 0.066 * d, 0.213 * s]], { ...Z, knochen: s > 0 ? 'armL' : 'armR', seg: 12 }); p.huelle([[0.3, 0.074 * d, 0.08 * d, 0.1 * s, -0.013], [0.275, 0.074 * d, 0.08 * d, 0.1 * s, -0.013]], { ...Z, leucht: 0.22, knochen: s > 0 ? 'shinL' : 'shinR', seg: 12 }) }
  }
  if (k.name) { p.bild(0.25, 0.066, [0, 1.36, -0.139 * d], FELD.name, { knochen: S }, [0, Math.PI, 0]); p.bild(0.13, 0.036, [-0.055, 1.345, 0.1445 * d], FELD.name, { knochen: S }) }
  if (k.binde) for (const s of k.seite ? [1] : [1, -1]) p.huelle((k.seite ? [[1.335, 0.066, 0.071, 0.211 * s], [1.27, 0.062, 0.067, 0.213 * s]] : [[1.4, 0.071, 0.075, 0.206 * s], [1.32, 0.066, 0.071, 0.212 * s], [1.22, 0.058, 0.063, 0.214 * s]]), { farbe: c.zeichen, leucht: 0.3, knochen: s > 0 ? 'armL' : 'armR', seg: 12 })
  if (k.jacke) { // offene Feldjacke mit Kragen und Brusttaschen, Riemen quer
    for (const s of [1, -1]) { p.kasten(0.09, 0.075, 0.018, [0.088 * s, 1.31, 0.122], { farbe: c.cloth, tarn: c.tarn, knochen: S }, [0, 0.25 * s, 0]); p.kasten(0.095, 0.09, 0.02, [0.09 * s, 1.09, 0.112], { farbe: c.cloth, tarn: c.tarn, knochen: S }, [0, 0.25 * s, 0]) }
    p.huelle([[1.06, 0.166, 0.12, 0, 0, 2.5], [0.93, 0.176, 0.13, 0, 0, 2.5]], { farbe: c.cloth, tarn: c.tarn, falten: 0.004, fein: true, knochen: 'hips', seg: 16 })
    p.kasten(0.045, 0.5, 0.01, [0, 1.24, 0.126], { farbe: c.gear, knochen: S }, [-0.02, 0, 0.75]); p.kasten(0.16, 0.13, 0.07, [0.2, 0.99, -0.02], { farbe: c.vest, knochen: 'hips' }, [0, 0.4, 0])
  }
  if (k.polster || k.platten) { // Schutzpolster: Schultern, Unterarme, Oberschenkel, Schienbeine
    const P = c.platte, g = k.platten ? 1.12 : 1
    for (const s of [1, -1]) {
      const L = s > 0 ? 'L' : 'R'
      p.huelle([[1.49, 0.03 * g, 0.045 * g, 0.19 * s], [1.465, 0.07 * g, 0.08 * g, 0.212 * s, 0, 2.6], [1.4, 0.085 * g, 0.092 * g, 0.226 * s, 0, 2.8], [1.33, 0.08 * g, 0.086 * g, 0.226 * s, 0, 2.8]], { farbe: c.schulter ?? P, art: 1, knochen: 'arm' + L, seg: 12 })
      p.huelle([[1.1, 0.06 * g, 0.064 * g, 0.216 * s], [1.0, 0.055 * g, 0.06 * g, 0.216 * s], [0.95, 0.05 * g, 0.053 * g, 0.216 * s]], { farbe: P, art: 1, knochen: 'fore' + L, seg: 10 })
      p.huelle([[0.86, 0.07 * g, 0.035 * g, 0.103 * s, 0.072 * g, 3], [0.8, 0.082 * g, 0.045 * g, 0.105 * s, 0.075 * g, 3], [0.64, 0.066 * g, 0.036 * g, 0.102 * s, 0.066 * g, 3]], { farbe: P, art: 1, knochen: 'leg' + L, seg: 10 })
      p.huelle([[0.43, 0.058 * g, 0.035 * g, 0.1 * s, 0.05 * g, 3], [0.34, 0.066 * g, 0.042 * g, 0.1 * s, 0.05 * g, 3], [0.2, 0.05 * g, 0.03 * g, 0.1 * s, 0.05 * g, 3]], { farbe: P, art: 1, knochen: 'shin' + L, seg: 10 })
      if (k.platten) p.kasten(0.012, 0.03, 0.11, [0.322 * s, 1.41, 0], { farbe: c.zeichen, leucht: 0.45, knochen: 'arm' + L }, [0, 0, 0], 0.003)
    }
  }
  if (k.platten) { // Brustpanzer, Bauchglieder, Rückenkasten
    const P = { farbe: c.platte, art: 1, knochen: S }
    p.huelle([[1.19, 0.15, 0.05, 0, 0.138, 3.2], [1.23, 0.178, 0.064, 0, 0.142, 3.4], [1.36, 0.182, 0.066, 0, 0.138, 3.4], [1.43, 0.14, 0.045, 0, 0.126, 3]], { ...P, seg: 16 })
    for (const y of [1.155, 1.1, 1.045]) p.huelle([[y + 0.024, 0.15, 0.04, 0, 0.135, 3.2], [y - 0.024, 0.146, 0.036, 0, 0.132, 3.2]], { ...P, seg: 12 })
    p.huelle([[1.1, 0.15, 0.06, 0, -0.17, 3.6], [1.14, 0.165, 0.085, 0, -0.185, 3.8], [1.4, 0.16, 0.08, 0, -0.18, 3.8], [1.45, 0.13, 0.05, 0, -0.16, 3.4]], { ...P, seg: 14 })
    p.kasten(0.13, 0.022, 0.012, [0, 1.395, 0.193], { farbe: c.zeichen, leucht: 0.5, knochen: S }, [-0.12, 0, 0], 0.003)
    if (k.name) { p.bild(0.24, 0.062, [0, 1.32, -0.2655], FELD.name, { knochen: S }, [0, Math.PI, 0]); p.bild(0.16, 0.044, [0, 1.325, 0.2085], FELD.name, { knochen: S }) }
  }
  if (k.umhang) { // Umhang über Schultern und Rücken, vorn offen
    p.huelleP([[1.5, 0.1, 0.09, -0.01], [1.46, 0.2, 0.125, -0.005], [1.4, 0.272, 0.155, 0], [1.28, 0.29, 0.18, -0.004], [1.1, 0.3, 0.205, -0.015], [0.92, 0.315, 0.225, -0.03], [0.74, 0.33, 0.245, -0.045]].map(([y, rx, rz, cz], q) => {
      const n = p.stufe === 2 ? 22 : p.stufe ? 12 : 7, w = 0.35 + q * 0.12, r = [], P = (a, f) => { const z = p.stufe ? Math.sin(a * 9 + q * 0.4) * 0.012 * Math.min(1, q / 3) : 0; return [Math.cos(a) * (rx + z) * f, y - (f < 1 ? 0.003 : 0), cz + Math.sin(a) * (rz + z) * f] }
      for (let i = 0; i < n; i++) r.push(P(Math.PI / 2 + w + i / (n - 1) * (Math.PI * 2 - 2 * w), 1))
      for (let i = n - 1; i >= 0; i--) r.push(P(Math.PI / 2 + w + i / (n - 1) * (Math.PI * 2 - 2 * w), 0.95))
      return r
    }), { farbe: c.tuch, tarn: c.tarn, offen: true, knochen: (x, y) => ['spine', 'hips', st(1.2, 0.95, y)] })
    p.kasten(0.05, 0.42, 0.012, [0.02, 1.24, 0.122], stoff, [0, 0, -0.7]); for (const x of [-0.07, 0.0, 0.07]) p.kasten(0.05, 0.09, 0.03, [x, 1.13, 0.122], stoff)
  }
}

// ---------- Waffen der Figuren ----------
// Alles um den Waffen-Knochen (Pistolengriff), Lauf nach +Z. muendung und vorn (Griffplatz der linken Hand) relativ dazu
export const WAFFEN = {
  gewehr: { muendung: [0, 0.028, 0.56], vorn: [0.0, -0.022, 0.2] },
  mp: { muendung: [0, 0.028, 0.38], vorn: [0, -0.035, 0.16] },
  mg: { muendung: [0, 0.028, 0.68], vorn: [0, -0.045, 0.21] },
  langgewehr: { muendung: [0, 0.03, 0.92], vorn: [0, -0.03, 0.2] },
  pistole: { muendung: [0, 0.035, 0.17], vorn: [0.03, -0.035, 0.0] },
}
function waffe(p, art) {
  const o = (x, y, z) => [WAFFE0[0] + x, WAFFE0[1] + y, WAFFE0[2] + z], K = { knochen: 'waffe' }, M = { ...K, farbe: 0x22252a, art: 3 }, S = { ...K, farbe: 0x17191c, art: 1 }
  const griff = () => p.kasten(0.03, 0.095, 0.042, o(0, -0.05, -0.012), S, [-0.28, 0, 0], 0.008)
  if (art === 'pistole') { griff(); p.kasten(0.03, 0.036, 0.19, o(0, 0.034, 0.066), M, [0, 0, 0], 0.005); p.kasten(0.027, 0.022, 0.14, o(0, 0.008, 0.06), S); p.rohr(0.009, 0.009, 0.02, o(0, 0.036, 0.168), M); return }
  const mg = art === 'mg', lang = art === 'langgewehr', mp = art === 'mp', b = mg ? 0.062 : 0.044
  p.kasten(b, 0.07, 0.24, o(0, 0.022, 0.03), M, [0, 0, 0], 0.007); griff()
  p.kasten(b * 0.7, 0.012, 0.2, o(0, 0.063, 0.05), S)
  if (mp) { p.kasten(0.028, 0.17, 0.036, o(0, -0.07, 0.105), S, [0.12, 0, 0]); p.rohr(0.02, 0.02, 0.16, o(0, 0.028, 0.23), M); p.rohr(0.01, 0.01, 0.09, o(0, 0.028, 0.34), M); p.kasten(0.014, 0.05, 0.16, o(0, 0.025, -0.16), S); p.kasten(0.02, 0.09, 0.02, o(0, 0.012, -0.24), S) }
  else {
    p.kasten(b * 0.95, 0.052, mg ? 0.2 : 0.24, o(0, 0.026, mg ? 0.24 : 0.26), S, [0, 0, 0], 0.008)
    p.rohr(mg ? 0.017 : 0.011, mg ? 0.015 : 0.01, lang ? 0.5 : mg ? 0.32 : 0.2, o(0, 0.028, lang ? 0.6 : mg ? 0.48 : 0.45), M); p.rohr(0.017, 0.017, lang ? 0.09 : 0.06, o(0, 0.028, lang ? 0.86 : mg ? 0.64 : 0.53), M)
    p.kasten(0.034, 0.05, 0.12, o(0, 0.012, -0.14), S, [0, 0, 0], 0.008); p.kasten(0.036, 0.1, 0.09, o(0, -0.002, -0.22), S, [0, 0, 0], 0.01)
    if (mg) { p.kasten(0.12, 0.12, 0.12, o(0.02, -0.075, 0.1), { ...S, farbe: 0x2c3126 }, [0, 0, 0], 0.012); for (const s of [1, -1]) p.rohr(0.006, 0.006, 0.2, o(0.018 * s, -0.005, 0.48), M, [0.12, 0, 0], 5) }
    else if (lang) { p.kasten(0.03, 0.07, 0.07, o(0, -0.035, 0.1), S); for (const s of [1, -1]) p.rohr(0.006, 0.006, 0.2, o(0.02 * s, -0.012, 0.42), M, [0.1, 0, 0], 5) }
    else { p.kasten(0.027, 0.09, 0.052, o(0, -0.045, 0.098), S, [0.1, 0, 0]); p.kasten(0.027, 0.08, 0.05, o(0, -0.12, 0.115), S, [0.34, 0, 0]) }
  }
  if (lang) { p.rohr(0.02, 0.02, 0.24, o(0, 0.1, 0.05), S, [0, 0, 0], 12); p.rohr(0.021, 0.028, 0.07, o(0, 0.1, 0.2), S, [0, 0, 0], 12); p.rohr(0.024, 0.024, 0.004, o(0, 0.1, 0.236), { ...K, farbe: 0xff5a3a, art: 1, leucht: 0.6 }, [0, 0, 0], 12) }
  else { p.kasten(0.034, 0.046, 0.06, o(0, 0.092, 0.05), S, [0, 0, 0], 0.008); p.kasten(0.022, 0.024, 0.004, o(0, 0.096, 0.082), { ...K, farbe: 0x7a3a2a, art: 1 }) }
}

// Schild: gewölbt, 60 cm breit, 1,24 m hoch, Sichtfenster oben, Aufschrift, gelb-dunkle Schraffe. Maße auch in ki.js (SCHILD)
export const SCHILD = { breite: 0.6, unten: 0.48, oben: 1.72, vor: 0.44 }
function schild(p, c) {
  const [X, Y, Z] = SCHILD0, K = { knochen: 'schild' }, h = (SCHILD.oben - SCHILD.unten) / 2, b = SCHILD.breite / 2
  const n = p.stufe === 2 ? 11 : p.stufe ? 7 : 4, tief = x => -x * x * 1.1
  const ring = (y, w) => { const r = []; for (let i = 0; i < n; i++) { const x = (i / (n - 1) * 2 - 1) * w; r.push([X + x, Y + y, Z + tief(x)]) } for (let i = n - 1; i >= 0; i--) { const x = (i / (n - 1) * 2 - 1) * w; r.push([X + x, Y + y, Z + tief(x) - 0.022]) } return r }
  p.huelleP([ring(-h, b * 0.86), ring(-h + 0.03, b * 0.97), ring(-h + 0.07, b), ring(-0.1, b), ring(h - 0.07, b), ring(h - 0.03, b * 0.96), ring(h, b * 0.84)], { ...K, farbe: c.schild ?? 0x2f4570, art: 1 })
  // Auflagen folgen der Wölbung: senkrechte Streifen je Feld
  const auflage = (x0, x1, y0, y1, feld, o, ab = 0.004) => {
    const m = p.stufe === 2 ? 8 : p.stufe ? 5 : 3, pos = [], nor = [], idx = [], uvs = []; let i = 0
    for (let k = 0; k <= m; k++) { const t = k / m, x = x0 + (x1 - x0) * t, nx = 2.2 * x, l = Math.hypot(nx, 1); for (const v of [0, 1]) { pos.push(X + x, Y + (v ? y1 : y0), Z + tief(x) + ab); nor.push(nx / l, 0, 1 / l); uvs.push([feld[0] + (feld[2] - feld[0]) * t, feld[1] + (feld[3] - feld[1]) * v]) } if (k < m) { const a = k * 2; idx.push(a, a + 2, a + 1, a + 1, a + 2, a + 3) } }
    p.nimm(pos, nor, idx, { ...K, uv: () => uvs[i++], ...o })
  }
  auflage(-0.2, 0.2, h - 0.25, h - 0.09, FELD.sicht, { art: 4, farbe: 0xb8cede })
  auflage(-0.27, 0.27, 0.12, 0.255, FELD.name, { farbe: 0xffffff })
  auflage(-b * 0.985, b * 0.985, -0.06, 0.03, FELD.schraffe, { farbe: c.zeichen, leucht: 0.3 }); auflage(-b * 0.985, b * 0.985, -h + 0.08, -h + 0.14, FELD.schraffe, { farbe: c.zeichen, leucht: 0.3 })
  for (const y of [h - 0.075, h - 0.265]) p.kasten(0.42, 0.016, 0.02, [X, Y + y, Z - 0.008], { ...K, farbe: 0x11151b, art: 1 })
  for (const s of [1, -1]) p.kasten(0.02, 0.18, 0.03, [X + 0.06 * s, Y + 0.05, Z - 0.05], { ...K, farbe: 0x11151b, art: 1 })
}

// stufe 2 = nah, 1 = fern und Grafikstufe Niedrig, 0 = Retro (wenige grobe Flächen)
export function baueFigur(squad, style, stufe) {
  const c = farben(squad, style), k = c.bau, p = new Bau(stufe)
  p.seite = k.seite || 0
  koerper(p, c, k); kopf(p, c, k); ausruestung(p, c, k)
  if (k.waffe) waffe(p, k.waffe)
  if (k.schild) schild(p, c)
  return p.fertig()
}
