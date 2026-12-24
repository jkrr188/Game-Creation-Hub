// Natur für die Motocross-Strecken: Fichten, Laubbäume, Birken, Büsche und Gras aus Karten mit gemalten Zweigen, Blättern und Halmen.
// Ein einziges Bild (2048²) trägt alle Pflanzen, die Rinde und die fernen Baum-Bilder: wenige Materialien, wenige Draw-Calls.
// Nah stehen echte Äste (2–3 Fassungen je Art), fern drei gekreuzte Bilder. Alles entsteht erst beim Aufruf (Tests laden die Datei ohne Browser).
import * as THREE from 'three/webgpu'
import { attribute, float, materialColor, materialRoughness, max, mix, mx_noise_float, normalMap as normalBild, normalWorld, positionGeometry, positionView, positionWorld, smoothstep, texture, uv, vec2, vec3, vec4 } from 'three/tsl'
import { PREFS } from '../prefs.js'
import { wenigDetail } from '../styles.js'
import { ImprovedNoise } from 'three/addons/math/ImprovedNoise.js'
import { mergeGeometries, mergeVertices } from 'three/addons/utils/BufferGeometryUtils.js'

const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
const zufall = seed => { let s = (seed * 48271) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }
const norm = v => { const l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l] }
const noise = new ImprovedNoise()

// ---------- Das Bild ----------
const BILD = 1024, SCHARF = 2 // gezeichnet und gerechnet in 1024er-Einheiten, das Bild selbst ist SCHARF-mal so groß
// Felder [x, y, Breite, Höhe]. ast/schneeast wachsen von links nach rechts, alles andere von unten nach oben
const FELD = {
  ast: [0, 0, 512, 256], laub: [512, 0, 256, 256], birke: [768, 0, 256, 256],
  gras: [0, 256, 256, 256], blumen: [256, 256, 256, 256], schneeast: [512, 256, 256, 256], rinde: [768, 256, 64, 256], birkenrinde: [832, 256, 64, 256], duerr: [896, 256, 128, 256],
  fichteFern: [0, 512, 256, 512], schneeFern: [256, 512, 256, 512], laubFern: [512, 512, 256, 512], birkeFern: [768, 512, 256, 512],
}
const QUER = { ast: 1, schneeast: 1 }

function male(c) {
  const r = zufall(1907), hsl = (h, s, l, a = 1) => `hsla(${h.toFixed(0)},${s.toFixed(0)}%,${l.toFixed(0)}%,${a})`
  const feld = (name, fn) => { const [x, y, w, h] = FELD[name]; c.save(); c.beginPath(); c.rect(x + 1, y + 1, w - 2, h - 2); c.clip(); c.translate(x, y); fn(w, h); c.restore() }
  const strich = (x, y, x2, y2, b, f) => { c.strokeStyle = f; c.lineWidth = b; c.beginPath(); c.moveTo(x, y); c.lineTo(x2, y2); c.stroke() }
  const nadel = (hell, weiss, k = 1) => r() < weiss ? hsl(212, 28, (84 + r() * 13) * Math.min(1, 0.55 + 0.45 * k)) : hsl(84 + r() * 34, 26 + r() * 18, (13 + hell * 15 + r() * 8) * k) // Fichtengrün wie auf Fotos: dunkel, Spitzen heller
  // Nadelzweig: Holz in der Mitte, Nadeln schräg nach vorn auf beiden Seiten
  const zweig = (x, y, w, len, nl, weiss = 0, dicht = 1.7, hell = 1) => { // hell = Helligkeit des ganzen Zweigs
    const cx = Math.cos(w), cy = Math.sin(w)
    strich(x, y, x + cx * len, y + cy * len, 2.2, hsl(26, 26, 20))
    for (let s = 0; s < len; s += dicht) for (const sd of [-1, 1]) {
      const t = s / len, a = w + sd * (0.62 + r() * 0.5), l = nl * (0.75 + r() * 0.45) * (1 - 0.45 * t), px = x + cx * s, py = y + cy * s
      strich(px, py, px + Math.cos(a) * l, py + Math.sin(a) * l, 1 + r() * 0.7, nadel(0.35 + 0.65 * t, weiss * (1.15 - t), hell))
    }
  }
  const ast = weiss => (w, h) => {
    const m = h / 2, L = w - 22
    c.lineCap = 'round'
    strich(0, m, L * 0.8, m, 5, hsl(24, 28, 17))
    for (let lage = 0; lage < 2; lage++) for (let s = 14, i = 0; s < L - 12; s += 256 / 24 * (w / 512 + 0.35), i++) {
      const sd = (i + lage) % 2 ? 1 : -1, t = s / L, l = m * (1.06 - 0.8 * t ** 1.5) * (0.82 + r() * 0.3)
      zweig(s, m, sd * (0.72 + r() * 0.26), l, 15, weiss)
    }
    zweig(0, m, 0, L, 17, weiss)
  }
  // Blatt: spitzes Oval mit heller Mittelrippe
  const blatt = (x, y, a, l, b, h, s, li) => {
    c.save(); c.translate(x, y); c.rotate(a)
    c.fillStyle = hsl(h, s, li); c.beginPath(); c.moveTo(0, 0); c.quadraticCurveTo(l * 0.45, -b, l, 0); c.quadraticCurveTo(l * 0.45, b, 0, 0); c.fill()
    c.fillStyle = hsl(h, s, li * 0.78, 0.55); c.beginPath(); c.moveTo(0, 0); c.quadraticCurveTo(l * 0.45, b, l, 0); c.lineTo(0, 0); c.fill()
    strich(l * 0.08, 0, l * 0.86, 0, 0.8, hsl(h - 6, s, li + 12, 0.7)); c.restore()
  }
  const buschel = ({ n, l, b, h, hs, s, li, ls, r0 }) => (w, hh) => {
    const x = w / 2, y = hh / 2
    for (let i = 0; i < 11; i++) { const a = i / 11 * 6.283 + r(), q = r0 * (0.6 + r() * 0.35); strich(x, y, x + Math.cos(a) * q, y + Math.sin(a) * q, 2, hsl(28, 24, 20)) }
    for (let i = 0; i < n; i++) {
      const t = i / n, a = r() * 6.283, q = r0 * Math.sqrt(r()) * (0.72 + 0.28 * Math.sin(a * 3 + 1)), sz = 0.75 + r() * 0.5
      blatt(x + Math.cos(a) * q, y + Math.sin(a) * q, a + (r() - 0.5) * 2.2, l * sz, b * sz, h + r() * hs, s + r() * 12, li + ls * t * (0.6 + r() * 0.6)) // zuletzt gemalt = vorn = heller
    }
  }
  const halm = (x, y, hoch, neig, b, f) => { c.fillStyle = f; c.beginPath(); c.moveTo(x - b, y); c.quadraticCurveTo(x - b * 0.6 + neig * 0.25, y - hoch * 0.6, x + neig, y - hoch); c.quadraticCurveTo(x + b * 0.9 + neig * 0.3, y - hoch * 0.55, x + b, y); c.fill() }
  const wiese = (n, f, ls = 1) => (w, h) => {
    for (let i = 0; i < n; i++) { const x = w * (0.1 + 0.8 * r()), rand = 1 - ((x / w - 0.5) * 1.5) ** 2; halm(x, h, h * (0.4 + 0.56 * r()) * (0.6 + 0.4 * rand), (x / w - 0.5) * w * 0.38 + (r() - 0.5) * 44, (3.1 + r() * 3.2) * ls, f(i / n)) }
  }
  const gruen = t => r() < 0.09 ? hsl(44 + r() * 12, 34 + r() * 12, 30 + 22 * t) : hsl(70 + r() * 28, 38 + r() * 18, 11 + 25 * t + r() * 9) // hinten dunkel, vorn hell, dazwischen einzelne trockene Halme

  feld('ast', ast(0)); feld('schneeast', ast(0.72))
  feld('laub', buschel({ n: 470, l: 25, b: 7.5, h: 74, hs: 30, s: 36, li: 12, ls: 20, r0: 104 }))
  feld('birke', buschel({ n: 360, l: 18, b: 6.4, h: 62, hs: 26, s: 42, li: 18, ls: 23, r0: 106 }))
  feld('gras', (w, h) => {
    wiese(92, gruen, 0.62)(w, h)
    for (let i = 0; i < 6; i++) { const x = w * (0.2 + 0.6 * r()), hh = h * (0.72 + r() * 0.24), k = (x / w - 0.5) * 70; halm(x, h, hh, k, 1.3, hsl(58, 34, 46)); for (let j = 0; j < 9; j++) blatt(x + k * (1 - j * 0.03), h - hh + j * 4, -1.57 + (j % 2 ? 0.5 : -0.5), 8, 2.4, 50, 34, 52) }
  })
  feld('blumen', (w, h) => {
    wiese(60, gruen, 0.65)(w, h)
    for (let i = 0; i < 13; i++) {
      const x = w * (0.14 + 0.72 * r()), hh = h * (0.42 + r() * 0.48), k = (x / w - 0.5) * 60, art = i % 3, X = x + k, Y = h - hh; halm(x, h, hh, k, 1.7, hsl(88, 34, 30))
      if (art === 0) { for (let j = 0; j < 9; j++) blatt(X, Y, j * 0.7, 14, 4, 48, 14, 90); c.fillStyle = hsl(46, 88, 52); c.beginPath(); c.arc(X, Y, 4.6, 0, 7); c.fill() } // Margerite
      else if (art === 1) for (let j = 0; j < 7; j++) blatt(X, Y, j * 0.9, 9.5, 5, 47, 82, 48 + r() * 10) // Hahnenfuß
      else for (let j = 0; j < 14; j++) blatt(X + (r() - 0.5) * 10, Y + j * 3.2, -1.57 + (r() - 0.5) * 2.4, 9, 3, 272 + r() * 26, 38, 50 + r() * 12) // Salbei
    }
  })
  feld('duerr', wiese(56,t => hsl(34 + r() * 14, 34 + r() * 14, 27 + 25 * t + r() * 8), 0.6))
  feld('rinde', (w, h) => {
    c.fillStyle = hsl(24, 20, 24); c.fillRect(0, 0, w, h)
    for (let i = 0; i < 420; i++) { const x = r() * w, y = r() * h, l = 8 + r() * 34, d = r() < 0.55; strich(x, y, x + (r() - 0.5) * 6, y + l, 1 + r() * 2.6, d ? hsl(22, 24, 10 + r() * 7, 0.8) : hsl(27, 18, 32 + r() * 15, 0.7)) }
    for (let i = 0; i < 26; i++) { c.fillStyle = hsl(84, 18, 36 + r() * 12, 0.35); c.beginPath(); c.ellipse(r() * w, r() * h, 2 + r() * 5, 2 + r() * 8, 0, 0, 7); c.fill() } // Flechten
  })
  feld('birkenrinde', (w, h) => {
    c.fillStyle = hsl(44, 14, 84); c.fillRect(0, 0, w, h)
    for (let i = 0; i < 70; i++) strich(0, r() * h, w, r() * h, 1, hsl(38, 14, 74 + r() * 14, 0.25))
    for (let i = 0; i < 74; i++) { const x = r() * w, y = r() * h, l = 4 + r() * 20; strich(x, y, x + l, y + (r() - 0.5) * 2, 0.8 + r() * 2.2, hsl(30, 10, 14 + r() * 16, 0.85)) }
    for (let i = 0; i < 5; i++) { const x = r() * w, y = 20 + r() * (h - 40); c.fillStyle = hsl(28, 14, 12, 0.9); c.beginPath(); c.moveTo(x - 9, y - 7); c.lineTo(x, y + 3); c.lineTo(x + 9, y - 7); c.lineTo(x, y - 2); c.fill() }
  })
  // Ferne Bäume: derselbe Baum als ein Bild
  const nadelbaum = weiss => (w, h) => {
    const m = w / 2; c.lineCap = 'round'; strich(m, h, m, 30, 6, hsl(24, 26, 17))
    // Dunkler Kern, davor einzelne Astlagen mit hellen Spitzen und Lücken: das bleibt auch klein als Fichte lesbar statt als glatter Kegel
    c.fillStyle = hsl(112, 24, 8); c.beginPath(); c.moveTo(m, 44); c.lineTo(m + m * 0.42, h - 46); c.lineTo(m - m * 0.42, h - 46); c.fill()
    for (let j = 0; j < 19; j++) {
      const t = j / 18, y = h - 34 - t * (h - 70), R = ((m - 10) * (1 - t) ** 0.85 + 8) * (0.8 + r() * 0.26)
      for (const [n, hell] of [[7, 0.5], [6, 1.2]]) for (let k = 0; k < n; k++) { // hintere Äste dunkel, vordere hell
        const q = (k / (n - 1) * 2 - 1) * (0.78 + r() * 0.28), len = Math.max(9, Math.abs(q) * R), a = q < 0 ? Math.PI - 0.42 + r() * 0.26 : 0.42 - r() * 0.26
        zweig(m, y - (hell > 1 ? 8 : 0) + (1 - Math.abs(q)) * 10, a, len, 7.5, weiss * (hell > 1 ? 1.2 : 0.4), 3, hell * (0.85 + r() * 0.3))
      }
    }
    zweig(m, 40, -Math.PI / 2, 32, 7, weiss)
  }
  feld('fichteFern', nadelbaum(0)); feld('schneeFern', nadelbaum(0.72))
  const krone = ({ stamm, breit, ballen, l, b, hh, hs, s, li, ls, n }) => (w, h) => {
    c.lineCap = 'round'; strich(w / 2, h, w / 2, h * 0.34, breit, stamm); for (const [x, y] of ballen) strich(w / 2, h * 0.66, x * w, y * h, breit * 0.42, stamm)
    // Erst dunkles Laub im Inneren, davor viele kleine Laubballen, jeder oben hell und unten dunkel: Tiefe, die auch klein sichtbar bleibt
    for (const [x, y, q] of ballen) for (let i = 0; i < n * 0.4; i++) {
      const a = r() * 6.283, d = q * w * Math.sqrt(r()) * 0.86
      blatt(x * w + Math.cos(a) * d, y * h + Math.sin(a) * d, r() * 6.283, l * (0.7 + r() * 0.6), b, hh + r() * hs, s, li * (0.45 + r() * 0.3))
    }
    for (let k = 0; k < 11; k++) for (const [x, y, q] of ballen) {
      const w0 = r() * 6.283, d0 = q * w * Math.sqrt(r()) * 0.76, X = x * w + Math.cos(w0) * d0, Y = y * h + Math.sin(w0) * d0, R = q * w * (0.24 + r() * 0.14), licht = 0.8 + r() * 0.35
      for (let i = 0; i < n / 7; i++) {
        const a = r() * 6.283, z = Math.sqrt(r()), oben = 0.5 - 0.5 * Math.sin(a) * z
        blatt(X + Math.cos(a) * R * z, Y + Math.sin(a) * R * z * 0.8, r() * 6.283, l * (0.7 + r() * 0.6), b, hh + r() * hs, s + r() * 10, (li * 0.7 + ls * 1.25 * oben ** 1.4) * licht)
      }
    }
  }
  feld('laubFern', krone({ stamm: hsl(24, 22, 20), breit: 15, ballen: [[0.5, 0.3, 0.33], [0.3, 0.42, 0.25], [0.71, 0.42, 0.25], [0.5, 0.15, 0.22], [0.5, 0.48, 0.27]], l: 12, b: 4.4, hh: 76, hs: 26, s: 36, li: 12, ls: 22, n: 460 }))
  feld('birkeFern', krone({ stamm: hsl(44, 12, 80), breit: 8, ballen: [[0.5, 0.17, 0.2], [0.42, 0.33, 0.25], [0.6, 0.38, 0.25], [0.48, 0.52, 0.25]], l: 9, b: 3.2, hh: 64, hs: 22, s: 40, li: 18, ls: 25, n: 250 }))
}

let bild = null
/** Das gemeinsame Pflanzen-Bild. Durchsichtige Pixel tragen die Mittelwert-Farbe ihres Felds, sonst bekämen ferne Blätter dunkle Säume. */
export function pflanzenBild() {
  if (bild) return bild
  const P = BILD * SCHARF, k = document.createElement('canvas'); k.width = k.height = P
  const c = k.getContext('2d', { willReadFrequently: true }); c.scale(SCHARF, SCHARF); male(c)
  const D = c.getImageData(0, 0, P, P), d = D.data
  for (const [x, y, w, h] of Object.values(FELD).map(f => f.map(v => v * SCHARF))) {
    let R = 0, G = 0, B = 0, n = 0
    for (let j = y; j < y + h; j++) for (let i = x; i < x + w; i++) { const q = (j * P + i) * 4; if (d[q + 3] > 200) { R += d[q]; G += d[q + 1]; B += d[q + 2]; n++ } }
    if (!n) continue
    R /= n; G /= n; B /= n
    for (let j = y; j < y + h; j++) for (let i = x; i < x + w; i++) { const q = (j * P + i) * 4, a = d[q + 3] / 255; if (a < 1) { d[q] = d[q] * a + R * (1 - a); d[q + 1] = d[q + 1] * a + G * (1 - a); d[q + 2] = d[q + 2] * a + B * (1 - a) } }
  }
  bild = new THREE.DataTexture(new Uint8Array(d.buffer.slice(0)), P, P)
  bild.colorSpace = THREE.SRGBColorSpace; bild.generateMipmaps = true; bild.minFilter = THREE.LinearMipmapLinearFilter; bild.magFilter = THREE.LinearFilter; bild.anisotropy = 8; bild.needsUpdate = true
  return bild
}

/** matOpts für eine Pflanze (role 'tree'). art: 'fichte' | 'laub' | 'birke' | 'busch' | 'gras'; sinkt = Entfernung (m), ab der Gras im Boden verschwindet */
export function pflanzenMaterial(art, { color = 0xffffff, sinkt = null } = {}) {
  const L = { fichte: { wind: 0.07, hoch: 1 / 7.6, licht: 0.08, dicht: 0.17 }, laub: { wind: 0.1, hoch: 1 / 6, licht: 0.2, dicht: 0.17 }, birke: { wind: 0.16, hoch: 1 / 6.6, licht: 0.24, dicht: 0.17 }, busch: { wind: 0.05, hoch: 0.8, licht: 0.18, dicht: 0.17 }, gras: { wind: 0.07, hoch: 2, licht: 0.26, schnitt: 0.36, dicht: 0.12 } }[art] || {}
  return { color, map: pflanzenBild(), vertexColors: true, laub: { ...L, sinkt }, nodes: heller }
}
// Das Bild ist so dunkel wie echtes Laub. Stile ohne Fotolicht (Retro, Toon, Low-Poly) brauchen es kräftiger, sonst versinken die Bäume im Dunkeln
const heller = (m, style, base) => { if (base !== 'realistic') m.color.multiplyScalar(1.6) }

// ---------- Netze ----------
function netz() {
  const P = [], N = [], U = [], C = [], I = []
  const ecke = (p, n, u, v, f) => { P.push(p[0], p[1], p[2]); N.push(n[0], n[1], n[2]); U.push(u, v); C.push(f, f, f); return P.length / 3 - 1 }
  return {
    // Karte von `von` (Ansatz) nach `bis` (Spitze), quer dazu ± breit. Beide Seiten zeigen dieselbe Normale: Laub leuchtet von beiden Seiten gleich.
    karte(zelle, von, bis, breit, normale, ton, { teile = 1, bogen = 0 } = {}) {
      const [x, y, w, h] = FELD[zelle], q = QUER[zelle], e = 1.5; let alt = null
      for (let k = 0; k <= teile; k++) {
        const t = k / teile, m = [0, 1, 2].map(i => von[i] + (bis[i] - von[i]) * t); m[1] += bogen * Math.sin(Math.PI * t)
        const neu = [-1, 1].map(s => {
          const p = [m[0] + breit[0] * s, m[1] + breit[1] * s, m[2] + breit[2] * s], a = (s + 1) / 2
          const u = q ? x + e + t * (w - 2 * e) : x + e + a * (w - 2 * e), v = q ? y + e + a * (h - 2 * e) : y + h - e - t * (h - 2 * e)
          return ecke(p, typeof normale === 'function' ? normale(p) : normale, u / BILD, v / BILD, ton(p, t))
        })
        if (alt) { const [a, b] = alt, [c, d] = neu; I.push(a, b, c, c, b, d, b, a, c, b, c, d) }
        alt = neu
      }
    },
    // Runder Stamm mit Rinde: reihen = [[Höhe, Radius], …]
    stamm(zelle, reihen, { f = 6, x = 0, z = 0, neig = 0 } = {}) {
      const [X, Y, w, h] = FELD[zelle]
      for (let j = 0; j + 1 < reihen.length; j++) for (let i = 0; i < f; i++) {
        const E = [[j, i, 1], [j, i + 1, 1], [j + 1, i + 1, 0], [j + 1, i, 0]].map(([r, k, v]) => {
          const a = k / f * Math.PI * 2, [y, R] = reihen[r], s = Math.sin(a), o = Math.cos(a)
          return ecke([x + s * R + neig * y * y, y, z + o * R], [s, 0.1, o], (X + 3 + k / f * (w - 6)) / BILD, (Y + 3 + v * (h - 6)) / BILD, 0.55 + 0.35 * clamp(1 - y / 7, 0, 1))
        })
        I.push(E[0], E[1], E[2], E[0], E[2], E[3])
      }
    },
    fertig() {
      const g = new THREE.BufferGeometry()
      g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(N, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setIndex(I)
      return g
    },
  }
}

/** Fichte, 7,6 m hoch: Astquirle aus je zwei gekippten Zweig-Karten, unten hängend, oben aufrecht. schnee = beladene Äste */
export function fichte(seed = 1, schnee = false) {
  const r = zufall(seed * 131), B = netz(), H = 7.6, n = 20, zelle = schnee ? 'schneeast' : 'ast', schlank = 0.9 + r() * 0.22
  B.stamm('rinde', [[-1.3, 0.25], [1.2, 0.19], [4, 0.12], [7.1, 0.03]])
  for (let j = 0; j < n; j++) {
    const t = j / (n - 1), y = 0.8 + (H - 1.45) * t ** 0.94, R = (1.95 * (1 - t) ** 0.82 + 0.26) * schlank * (0.82 + r() * 0.32), k = Math.round(6.6 - 2.2 * t), hang = 0.42 - 0.75 * t // jeder Quirl anders weit: unruhiger Umriss statt Kegel
    for (let i = 0; i < k; i++) {
      if (r() < 0.07) continue // fehlende Äste
      const a = i / k * 6.283 + j * 2.4 + r() * 0.5, L = R * (0.72 + r() * 0.46), h = hang + (r() - 0.5) * 0.26, sx = Math.sin(a), cz = Math.cos(a), w = L * 0.27 + 0.1, nn = norm([sx, 0.75, cz]), y0 = y + (r() - 0.5) * 0.24
      const bis = [sx * L * Math.cos(h), y0 - L * Math.sin(h), cz * L * Math.cos(h)]
      for (const kipp of [-0.62, 0.62]) { const q = Math.cos(kipp) * w, o = Math.sin(kipp) * w; B.karte(zelle, [sx * 0.04, y0, cz * 0.04], bis, [cz * q, o, -sx * q], nn, (p, s) => (0.42 + 0.58 * s) * (0.72 + 0.28 * clamp(p[1] / H, 0, 1)), { teile: 2, bogen: 0.09 * L }) }
    }
  }
  for (const a of [0, 1.57]) B.karte(zelle, [0, H - 1.1, 0], [0, H + 0.1, 0], [Math.sin(a) * 0.24, 0, Math.cos(a) * 0.24], [0, 1, 0], () => 0.95)
  return B.fertig()
}

const richtung = r => { const y = r() * 2 - 1, a = r() * 6.283, q = Math.sqrt(1 - y * y); return [q * Math.cos(a), y, q * Math.sin(a)] }
const kreuz = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]
// Krone aus Ballen: Zweig-Karten in alle Richtungen, Normalen vom Kronen-Mittelpunkt weg (eine große, runde Lichtform), innen und unten dunkel
function krone(B, r, zelle, ballen, { n, gross, mitte, unten, oben, haengt = 0 }) {
  for (const [x, y, z, R] of ballen) for (let i = 0; i < n; i++) {
    const d = richtung(r), q = R * (0.45 + 0.55 * Math.sqrt(r())), p = [x + d[0] * q, y + d[1] * q * 0.88, z + d[2] * q], s = gross * (0.8 + r() * 0.45)
    let e1 = richtung(r); if (haengt) e1 = norm([e1[0], e1[1] * 0.4 - haengt, e1[2]])
    const e2 = norm(kreuz(e1, richtung(r)))
    B.karte(zelle, p.map((v, k) => v - e1[k] * s), p.map((v, k) => v + e1[k] * s), e2.map(v => v * s), v => norm([v[0] - mitte[0], (v[1] - mitte[1]) * 0.8 + 0.7, v[2] - mitte[2]]),
      v => 0.45 + 0.27 * clamp((v[1] - unten) / (oben - unten), 0, 1) + 0.33 * clamp(q / R, 0, 1) * clamp(0.4 + d[1] * 0.6 + 0.3, 0.2, 1))
  }
}
export function laubbaum(seed = 1) {
  const r = zufall(seed * 977), B = netz(), w = () => (r() - 0.5) * 0.5
  B.stamm('rinde', [[-1.2, 0.32], [0.4, 0.21], [2.4, 0.16], [4.4, 0.07]], { f: 7, neig: (r() - 0.5) * 0.02 })
  krone(B, r, 'laub', [[w(), 4.5, w(), 1.5], [1.1 + w(), 3.7, 0.4 + w(), 1.15], [-1 + w(), 3.8, -0.5 + w(), 1.2], [w(), 3.5, -1.1 + w(), 1.1], [-0.2 + w(), 3.6, 1.1 + w(), 1.1], [w(), 5.5, w(), 0.95]], { n: 17, gross: 0.62, mitte: [0, 3.4, 0], unten: 2.4, oben: 6.2 })
  return B.fertig()
}
export function birke(seed = 1) {
  const r = zufall(seed * 577), B = netz(), w = () => (r() - 0.5) * 0.5
  B.stamm('birkenrinde', [[-1.2, 0.17], [1.8, 0.12], [4.2, 0.08], [6.3, 0.02]], { neig: (r() - 0.5) * 0.02 })
  krone(B, r, 'birke', [[w(), 5.9, w(), 0.72], [0.35 + w(), 5, 0.2 + w(), 0.95], [-0.4 + w(), 4.4, -0.2 + w(), 1], [0.3 + w(), 3.6, -0.4 + w(), 0.95], [-0.1 + w(), 3.1, 0.4 + w(), 0.8]], { n: 13, gross: 0.52, mitte: [0, 4, 0], unten: 2.2, oben: 6.6, haengt: 0.7 })
  return B.fertig()
}
export function busch(seed = 1) {
  const r = zufall(seed * 313), B = netz()
  krone(B, r, seed % 3 === 2 ? 'birke' : 'laub', [[0, 0.5, 0, 0.62], [0.6, 0.38, 0.2, 0.46], [-0.5, 0.4, -0.3, 0.48]], { n: 10, gross: 0.42, mitte: [0, -0.2, 0], unten: -0.2, oben: 1.2 })
  return B.fertig()
}
/** Fernes Bild eines Baums (drei gekreuzte Karten). art: 'fichte' | 'schnee' | 'laub' | 'birke' */
export function fernbaum(art) {
  const [zelle, h, w] = { fichte: ['fichteFern', 7.8, 2], schnee: ['schneeFern', 7.8, 2], laub: ['laubFern', 6.7, 2.35], birke: ['birkeFern', 6.9, 1.5] }[art], B = netz()
  for (let i = 0; i < 3; i++) { const a = i * Math.PI / 3; B.karte(zelle, [0, -0.25, 0], [0, h, 0], [Math.sin(a) * w, 0, Math.cos(a) * w], p => norm([p[0], 2.6, p[2]]), p => 0.5 + 0.32 * clamp(p[1] / h, 0, 1), { teile: 2 }) }
  return B.fertig()
}
/** Grasbüschel aus gekreuzten Halm-Karten. art: 'gras' | 'blumen' | 'duerr' */
export function grasbueschel(art = 'gras') {
  const B = netz(), [w, h, n] = { gras: [0.42, 0.54, 3], blumen: [0.4, 0.56, 2], duerr: [0.3, 0.56, 3] }[art]
  for (let i = 0; i < n; i++) { const a = i * Math.PI / n + 0.3, s = Math.sin(a), c = Math.cos(a); B.karte(art, [c * 0.05, -0.05, -s * 0.05], [c * 0.13, h, -s * 0.13], [s * w, 0, c * w], [0, 1, 0], (p, t) => 0.4 + 0.75 * t) }
  return B.fertig()
}

// ---------- Fels, Staub, Fahrbahn ----------
/** Felsbrocken (Radius rund 1): abgeplattete Bruchflächen, UV in Metern für ein Felsfoto */
export function felsForm(seed = 1, fein = 3) {
  let g = new THREE.IcosahedronGeometry(1, fein); g.deleteAttribute('uv'); g.deleteAttribute('normal'); g = mergeVertices(g, 1e-3)
  const r = zufall(seed * 71), p = g.attributes.position, flaechen = Array.from({ length: 9 }, () => ({ n: richtung(r), d: 0.62 + r() * 0.3 }))
  for (let i = 0; i < p.count; i++) {
    const v = [p.getX(i), p.getY(i), p.getZ(i)]; let k = 1
    for (const f of flaechen) { const s = v[0] * f.n[0] + v[1] * f.n[1] + v[2] * f.n[2]; if (s * k > f.d) k = f.d / s } // Kugel an Ebenen abschneiden = Bruchkanten
    k *= 1 + 0.13 * noise.noise(v[0] * 2.3 + seed, v[1] * 2.3, v[2] * 2.3) + 0.05 * noise.noise(v[0] * 7, v[1] * 7 + seed, v[2] * 7) + (fein > 4 ? 0.028 * noise.noise(v[0] * 17, v[1] * 26 + seed, v[2] * 17) : 0) // feine Schichten nur, wo das Netz sie zeigen kann
    p.setXYZ(i, v[0] * k * 1.35, Math.max(-0.45, v[1] * k), v[2] * k * 1.12)
  }
  g = g.toNonIndexed(); g.computeVertexNormals()
  // Eine Normale je Dreieck = kantiger Bruch; UV je Dreieck auf die Hauptrichtung gelegt
  const q = g.attributes.position, n = g.attributes.normal, U = new Float32Array(q.count * 2)
  for (let i = 0; i < q.count; i += 3) {
    const a = [Math.abs(n.getX(i)), Math.abs(n.getY(i)), Math.abs(n.getZ(i))], m = a.indexOf(Math.max(...a))
    for (let k = i; k < i + 3; k++) { U[k * 2] = m === 0 ? q.getZ(k) : q.getX(k); U[k * 2 + 1] = m === 1 ? q.getZ(k) : q.getY(k) }
  }
  g.setAttribute('uv', new THREE.BufferAttribute(U, 2))
  return g
}

let wolke = null
/** Staub- und Rauchwolke mit Struktur (Ballen, dunklere Unterseite) statt eines runden Tupfers */
export function wolkenBild() {
  if (wolke) return wolke
  const G = 128, k = document.createElement('canvas'); k.width = k.height = G
  const c = k.getContext('2d'), D = c.createImageData(G, G)
  for (let j = 0; j < G; j++) for (let i = 0; i < G; i++) {
    const x = (i + 0.5) / G * 2 - 1, y = (j + 0.5) / G * 2 - 1, rad = Math.hypot(x, y); let f = 0, a = 0.5, s = 2.2
    for (let o = 0; o < 4; o++) { f += a * noise.noise(x * s + 3.1, y * s + 7.7, o * 5.3 + 1.7); a *= 0.55; s *= 2.1 }
    const dicht = clamp((1 - rad - 0.12 + f * 0.75) * 1.7, 0, 1) * clamp((1 - rad) * 5, 0, 1), hell = clamp(218 - y * 30 + f * 90, 120, 255), q = (j * G + i) * 4
    D.data[q] = D.data[q + 1] = D.data[q + 2] = hell; D.data[q + 3] = 235 * dicht * dicht * (3 - 2 * dicht)
  }
  c.putImageData(D, 0, 0)
  wolke = new THREE.CanvasTexture(k); wolke.colorSpace = THREE.SRGBColorSpace
  return wolke
}

// Belag auf Felsen (linear): oben Moos bzw. Staub, unten die Erde, in der sie stecken
const BELAG = { alpen: [[0.075, 0.09, 0.028], [0.11, 0.075, 0.045]], wald: [[0.05, 0.095, 0.02], [0.07, 0.05, 0.032]], grube: [[0.36, 0.16, 0.085], [0.27, 0.105, 0.055]] }
/** Felsen in Realistisch (matOpts.nodes): Moos oder Staub auf den Oberseiten, Erde am Fuß. ort = 'alpen' | 'wald' | 'grube' */
export function felsNodes(ort = 'alpen') {
  const [oben, unten] = BELAG[ort] || BELAG.alpen
  return (m, style, base) => {
    if (base !== 'realistic' || wenigDetail()) return
    const grob = mx_noise_float(positionWorld.mul(1.7)), fein = mx_noise_float(positionWorld.mul(9))
    const auf = smoothstep(0.4, 0.85, normalWorld.y.add(grob.mul(0.5)).add(fein.mul(0.25))).mul(0.8), fuss = float(1).sub(smoothstep(0, 0.34, positionGeometry.y.add(grob.mul(0.14)).add(fein.mul(0.06)))).mul(0.85)
    const c = (m.colorNode || materialColor).rgb.mul(fein.mul(0.22).add(grob.mul(0.18)).add(1))
    m.colorNode = vec4(mix(mix(c, vec3(...oben).mul(fein.mul(0.5).add(1)), auf), vec3(...unten).mul(fein.mul(0.3).add(1)), fuss), 1)
    m.roughnessNode = mix(m.roughnessNode || materialRoughness, float(0.95), max(auf, fuss))
  }
}

/** Fahrbahn in Realistisch (matOpts.nodes): große Flecken aus feuchter und trockener Erde, zweite Kachelgröße gegen Wiederholung.
 *  Rillen (dunkle Vertex-Farbe) sind nass und glänzen, lose helle Erde bleibt matt. relief = Relief-Bild: kommt nah noch einmal feiner dazu.
 *  naesse (track.nass) = 0 staubtrocken … 1 frisch gewässert */
export function fahrbahnNodes(map, r, relief = null, naesse = 0.5) {
  return (m, style, base) => {
    if (base !== 'realistic' || !m.normalMap && !m.map) return
    const fleck = smoothstep(-0.3, 0.45, mx_noise_float(positionWorld.mul(0.11)).add(mx_noise_float(positionWorld.mul(0.6)).mul(0.35)))
    const grob = texture(map, uv().mul(r * 0.23)).rgb.div(texture(map, vec2(0.5, 0.5)).level(16).rgb.max(0.02)).clamp(0.55, 1.6)
    // Wasser sammelt sich in den Rillen und in feuchten Flecken; Rauschen franst den Rand aus
    const rinne = float(1).sub(smoothstep(0.5, 0.95, attribute('color', 'vec3').r)), wasser = rinne.mul(0.8).add(float(1).sub(fleck).mul(0.42)).add(mx_noise_float(positionWorld.mul(2.3)).mul(0.2)).mul(Math.min(1.4, 0.35 + 0.65 * naesse))
    const feucht = smoothstep(0.12, 0.7, wasser), nass = smoothstep(0.58, 0.98, wasser)
    m.colorNode = vec4((m.colorNode || materialColor).rgb.mul(mix(vec3(1), grob, 0.6)).mul(mix(vec3(1.12, 1.14, 1.14), vec3(0.76, 0.76, 0.76), feucht)).mul(mix(float(1), float(0.74), nass)), 1)
    m.roughnessNode = mix((m.roughnessNode || materialRoughness).mul(float(1).sub(feucht.mul(0.3))), float(0.2), nass.mul(0.85)).clamp(0.16, 1)
    if (relief && m.normalMap) {
      const n = k => texture(relief, uv().mul(k)).rgb, nah = float(1).sub(smoothstep(6, 28, positionView.length())), N = n(r)
      const xy = N.xy.add(n(r * 4.3).xy.sub(0.5).mul(nah.mul(0.85))).add(n(r * 0.27).xy.sub(0.5).mul(0.55)) // Krümel ganz nah, große Mulden für die Weite
      m.normalMap = null
      m.normalNode = normalBild(mix(vec3(xy, N.z), vec3(0.5, 0.5, 1), nass.mul(0.5)), vec2(1, 1).mul(Math.max(0, PREFS.relief ?? 1))) // Wasser füllt die feinen Poren
    }
  }
}

// ---------- Eigene 3D-Modelle statt der gebauten Pflanzen (world.natur) ----------
/** Geladenes Modell → [{ geo, mat }] je Material, Fuß bei y = 0, Mitte über dem Ursprung, `hoch` Meter hoch. null = zu schwer (über 40 000 Dreiecke) */
export function modellTeile(obj, hoch) {
  const je = new Map(); let n = 0
  obj.updateMatrixWorld(true)
  obj.traverse(o => {
    if (!o.isMesh || o.isSkinnedMesh || !o.visible) return
    const mat = Array.isArray(o.material) ? o.material[0] : o.material, g = (o.geometry.index ? o.geometry.toNonIndexed() : o.geometry.clone()).applyMatrix4(o.matrixWorld); g.clearGroups()
    if (!g.attributes.normal) g.computeVertexNormals()
    if (!g.attributes.uv) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2))
    for (const a of Object.keys(g.attributes)) if (!['position', 'normal', 'uv'].includes(a)) g.deleteAttribute(a)
    for (const a of ['position', 'normal', 'uv']) { const q = g.attributes[a]; if (!(q.array instanceof Float32Array) || q.isInterleavedBufferAttribute) { const F = new Float32Array(q.count * q.itemSize); for (let i = 0; i < q.count; i++) for (let k = 0; k < q.itemSize; k++) F[i * q.itemSize + k] = q.getComponent(i, k); g.setAttribute(a, new THREE.BufferAttribute(F, q.itemSize)) } }
    n += g.attributes.position.count / 3
    if (!je.has(mat)) je.set(mat, []); je.get(mat).push(g)
  })
  if (!n || n > 40000) return null
  const teile = [...je].map(([mat, gs]) => ({ geo: gs.length > 1 ? mergeGeometries(gs, false) : gs[0], mat: mat.clone() })), box = new THREE.Box3()
  for (const t of teile) { t.geo.computeBoundingBox(); box.union(t.geo.boundingBox) }
  const s = hoch / Math.max(1e-3, box.max.y - box.min.y), x = -(box.min.x + box.max.x) / 2, z = -(box.min.z + box.max.z) / 2
  for (const t of teile) {
    t.geo.translate(x, -box.min.y, z).scale(s, s, s)
    if (t.mat.transparent || t.mat.alphaTest > 0 || t.mat.alphaMap) { t.mat.transparent = false; t.mat.depthWrite = true; t.mat.alphaTest = 0.45; t.mat.side = THREE.DoubleSide } // Blätter ausschneiden statt überblenden
  }
  return teile
}
