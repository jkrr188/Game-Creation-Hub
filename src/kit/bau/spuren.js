// Bau-Kit: gerechnete Bilder für Verwitterung und Kampfspuren (alles prozedural, keine Downloads, kachelbar wo nötig).
//   rauschen()  RGBA-Rauschen 256² (R große Flecken, G andere Flecken, B feine Körnung, A senkrechte Schlieren) – ein Bild
//               statt vieler mx_noise-Rechnungen je Pixel
//   treffer()   Einschüsse 512² je 5 m Wand (R = dunkler Kern, G = helle Abplatzung)
//   atlas()     Deckkraft-Atlas 4 × 4 (Ruß, Brandfleck, Riss, Öl, Schutt-Staub …) für aufgelegte Flecken
//   laubTex()   Blattbüschel 2 × 2 (Deckkraft) für Baumkronen aus Karten
//   plakatTex() vier Aushänge, zimmerTex() vier erleuchtete Fenster mit Vorhang
//   zeichenAtlas() Marken und Sprüche (Deckkraft): KORDON-Schrift und -Ring, Zeichen und Parolen der Bewohner – alles erfunden
//   fensterTex() Autoscheiben mit Innenraum (Seite, Front, je heil und zersprungen)
import * as THREE from 'three/webgpu'

const zufall = s => () => (s = (s * 16807) % 2147483647) / 2147483647
const glatt = t => t * t * (3 - 2 * t)
const fertig = (t, repeat = true) => { if (repeat) t.wrapS = t.wrapT = THREE.RepeatWrapping; t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearMipmapLinearFilter; t.generateMipmaps = true; t.anisotropy = 4; t.needsUpdate = true; return t }

// kachelbares Werterauschen mit Oktaven; fx/fy = Gitterweite der ersten Oktave
function fbm(n, fx, fy, okt, r) {
  const out = new Float32Array(n * n); let amp = 1, sum = 0
  for (let o = 0; o < okt; o++) {
    const gx = fx << o, gy = fy << o, g = new Float32Array(gx * gy); for (let i = 0; i < g.length; i++) g[i] = r()
    for (let y = 0; y < n; y++) {
      const v = y / n * gy, y0 = Math.floor(v), ty = glatt(v - y0), ya = y0 % gy * gx, yb = (y0 + 1) % gy * gx
      for (let x = 0; x < n; x++) {
        const u = x / n * gx, x0 = Math.floor(u), tx = glatt(u - x0), xa = x0 % gx, xb = (x0 + 1) % gx
        const a = g[ya + xa] + (g[ya + xb] - g[ya + xa]) * tx, b = g[yb + xa] + (g[yb + xb] - g[yb + xa]) * tx
        out[y * n + x] += (a + (b - a) * ty) * amp
      }
    }
    sum += amp; amp *= 0.55
  }
  // auf 0..1 spreizen (sonst klebt alles um 0,5)
  let lo = 1e9, hi = -1e9; for (const v of out) { if (v < lo) lo = v; if (v > hi) hi = v }
  for (let i = 0; i < out.length; i++) out[i] = (out[i] - lo) / (hi - lo)
  return out
}
let _r = null
export function rauschen() {
  if (_r) return _r
  const n = 256, r = zufall(4711), ch = [fbm(n, 4, 4, 6, r), fbm(n, 5, 5, 6, r), fbm(n, 24, 24, 3, r), fbm(n, 32, 2, 3, r)], d = new Uint8Array(n * n * 4)
  for (let i = 0; i < n * n; i++) for (let c = 0; c < 4; c++) d[i * 4 + c] = ch[c][i] * 255
  return (_r = fertig(new THREE.DataTexture(d, n, n)))
}
let _t = null
export function treffer() {
  if (_t) return _t
  const n = 512, d = new Uint8Array(n * n * 4), r = zufall(99)
  const loch = (cx, cy, rad) => { // Kern + ausgefranste Abplatzung
    const w = Array.from({ length: 7 }, () => 0.65 + r() * 0.6), R = Math.ceil(rad * 3.2)
    for (let y = -R; y <= R; y++) for (let x = -R; x <= R; x++) {
      const e = Math.hypot(x, y), a = (Math.atan2(y, x) / 6.2832 + 1) * 7, i0 = Math.floor(a) % 7, k = w[i0] + (w[(i0 + 1) % 7] - w[i0]) * (a % 1), i = (((cy + y + n) % n | 0) * n + ((cx + x + n) % n | 0)) * 4
      const kern = Math.max(0, Math.min(1, rad * 0.75 - e + 0.7)), platz = Math.max(0, Math.min(1, rad * 2.1 * k - e + 0.7))
      d[i] = Math.max(d[i], kern * 255); d[i + 1] = Math.max(d[i + 1], platz * 255)
    }
  }
  for (let k = 0; k < 9; k++) { // Garben: Reihen aus Einschüssen und lockere Haufen
    const cx = r() * n, cy = r() * n, reihe = k % 3 !== 0, w = (r() - 0.5) * 0.7, m = 6 + r() * 9
    for (let i = 0; i < m; i++) reihe ? loch(cx + i * (13 + r() * 9), cy + i * 14 * w + (r() - 0.5) * 16, 1.8 + r() * 2.6) : loch(cx + (r() + r() - 1) * 75, cy + (r() + r() - 1) * 75, 1.6 + r() * 3.4)
  }
  for (let i = 3; i < d.length; i += 4) d[i] = 255
  return (_t = fertig(new THREE.DataTexture(d, n, n)))
}

const leinwand = (w, h, malen, srgb) => {
  if (typeof document === 'undefined') return null
  const c = document.createElement('canvas'); c.width = w; c.height = h
  const g = c.getContext?.('2d'); if (!g) return null
  malen(g)
  const t = new THREE.CanvasTexture(c); if (srgb) t.colorSpace = THREE.SRGBColorSpace
  return fertig(t, false)
}
// Zellen des Flecken-Atlas (Spalte, Zeile von oben); fleck(name) → [u0, v0, u1, v1]
const ZELLE = { russ1: [0, 0], russ2: [1, 0], brand1: [2, 0], brand2: [3, 0], riss1: [0, 1], riss2: [1, 1], oel: [2, 1], staub: [3, 1], reifen: [0, 2], garbe1: [1, 2], garbe2: [2, 2], schatten: [3, 2], schmier: [0, 3], pfeil: [1, 3], kreuz: [2, 3], stern: [3, 3] }
export const fleck = name => { const [x, y] = ZELLE[name], e = 0.004; return [x / 4 + e, 1 - (y + 1) / 4 + e, (x + 1) / 4 - e, 1 - y / 4 - e] }
let _a
export function atlas() {
  return _a ??= leinwand(1024, 1024, g => {
    const r = zufall(31); g.fillStyle = '#000'; g.fillRect(0, 0, 1024, 1024)
    const zelle = (name, fn) => { const [x, y] = ZELLE[name]; g.save(); g.beginPath(); g.rect(x * 256, y * 256, 256, 256); g.clip(); g.translate(x * 256 + 128, y * 256 + 128); fn(); g.restore() }
    const tupf = (x, y, R, a) => { const p = g.createRadialGradient(x, y, 0, x, y, R); p.addColorStop(0, `rgba(255,255,255,${a})`); p.addColorStop(0.5, `rgba(255,255,255,${a * 0.45})`); p.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = p; g.fillRect(x - R, y - R, R * 2, R * 2) }
    for (const n of ['russ1', 'russ2']) zelle(n, () => { // Rußfahne: unten dicht und schmal, oben breit und dünn
      for (let i = 0; i < 230; i++) { const u = r(), y = 112 - u * 205, b = 26 + u * 46; tupf((r() + r() - 1) * b, y, 14 + u * 20 + r() * 10, (1 - u) ** 1.3 * 0.34) }
      for (let i = 0; i < 26; i++) { g.strokeStyle = `rgba(255,255,255,${0.05 + r() * 0.12})`; g.lineWidth = 2 + r() * 6; const x = (r() - 0.5) * 80; g.beginPath(); g.moveTo(x, 100); g.lineTo(x * 1.35, 60 - r() * 120); g.stroke() }
    })
    for (const n of ['brand1', 'brand2']) zelle(n, () => { // Explosionsfleck mit Strahlen
      for (let i = 0; i < 60; i++) tupf((r() + r() - 1) * 44, (r() + r() - 1) * 44, 24 + r() * 26, 0.2)
      for (let i = 0; i < 70; i++) { const w = r() * 6.28, a = 26 + r() * 20, b = a + 20 + r() * 52; g.strokeStyle = `rgba(255,255,255,${0.08 + r() * 0.3})`; g.lineWidth = 1 + r() * 7; g.beginPath(); g.moveTo(Math.cos(w) * a, Math.sin(w) * a); g.lineTo(Math.cos(w) * b, Math.sin(w) * b); g.stroke() }
      for (let i = 0; i < 90; i++) { const w = r() * 6.28, a = 30 + r() * 86; g.fillStyle = `rgba(255,255,255,${0.3 + r() * 0.5})`; g.fillRect(Math.cos(w) * a, Math.sin(w) * a, 1 + r() * 3, 1 + r() * 3) }
    })
    const riss = (x, y, w, l, b) => { for (let i = 0; i < l; i++) { const nx = x + Math.cos(w) * 7, ny = y + Math.sin(w) * 7; g.strokeStyle = 'rgba(255,255,255,.95)'; g.lineWidth = b * (1 - i / l * 0.8); g.beginPath(); g.moveTo(x, y); g.lineTo(nx, ny); g.stroke(); x = nx; y = ny; w += (r() - 0.5) * 1.1; if (b > 1.4 && r() < 0.16) riss(x, y, w + (r() < 0.5 ? 1 : -1) * 0.9, l * 0.45, b * 0.6) } }
    zelle('riss1', () => { for (let i = 0; i < 6; i++) riss(0, 0, i * 1.05 + r() * 0.6, 14, 4) })
    zelle('riss2', () => { riss(-20, -118, 1.5, 34, 4.5); riss(20, 118, -1.4, 16, 2.6) })
    zelle('oel', () => { for (let i = 0; i < 34; i++) { const x = (r() + r() - 1) * 66, y = (r() + r() - 1) * 50; g.fillStyle = 'rgba(255,255,255,.55)'; g.beginPath(); g.ellipse(x, y, 10 + r() * 30, 8 + r() * 20, r() * 3, 0, 7); g.fill() } })
    zelle('staub', () => { for (let i = 0; i < 130; i++) tupf((r() + r() - 1) * 84, (r() + r() - 1) * 84, 14 + r() * 26, 0.13); for (let i = 0; i < 260; i++) { g.fillStyle = `rgba(255,255,255,${r() * 0.8})`; const s = 1 + r() * 3.5; g.fillRect((r() + r() - 1) * 110, (r() + r() - 1) * 110, s, s) } })
    zelle('reifen', () => { for (const x of [-52, 38]) for (let y = -126; y < 126; y += 5) { g.fillStyle = `rgba(255,255,255,${0.3 + r() * 0.35})`; g.fillRect(x + Math.sin(y * 0.018) * 14, y, 15, 4) } })
    for (const n of ['garbe1', 'garbe2']) zelle(n, () => { for (let i = 0; i < 17; i++) { const x = (r() + r() - 1) * 104, y = (r() + r() - 1) * 84, R = 4 + r() * 6; g.fillStyle = '#fff'; g.beginPath(); for (let k = 0; k < 9; k++) { const w = k / 9 * 6.28, q = R * (0.6 + r() * 0.7); g.lineTo(x + Math.cos(w) * q, y + Math.sin(w) * q) } g.fill() } })
    zelle('schatten', () => { for (let i = 0; i < 40; i++) tupf(0, 0, 122, 0.03); tupf(0, 0, 90, 0.5) })
    // Sprühfarbe: Wischer, Pfeil, Kreuz, Kreis mit Punkt
    const spray = fn => { g.lineCap = 'round'; g.lineJoin = 'round'; for (const [b, a] of [[22, 0.2], [15, 0.55], [11, 1]]) { g.strokeStyle = `rgba(255,255,255,${a})`; g.lineWidth = b; g.beginPath(); fn(); g.stroke() } for (let i = 0; i < 9; i++) { g.lineWidth = 3; const x = (r() - 0.5) * 130, y = r() * 60; g.beginPath(); g.moveTo(x, y); g.lineTo(x, y + 14 + r() * 34); g.globalAlpha = 0.35; g.stroke(); g.globalAlpha = 1 } }
    zelle('schmier', () => spray(() => { g.moveTo(-96, 20); g.bezierCurveTo(-60, -80, -40, 70, -10, -20); g.bezierCurveTo(10, -70, 30, 60, 60, -10); g.lineTo(98, -34) }))
    zelle('pfeil', () => spray(() => { g.moveTo(-90, 10); g.lineTo(80, 0); g.moveTo(38, -44); g.lineTo(84, 0); g.lineTo(40, 44) }))
    zelle('kreuz', () => spray(() => { g.moveTo(-60, -60); g.lineTo(60, 60); g.moveTo(60, -62); g.lineTo(-62, 58) }))
    zelle('stern', () => spray(() => { g.arc(0, 0, 66, 0, 6.3); g.moveTo(-6, 0); g.lineTo(6, 0) }))
  })
}
let _l
export function laubTex() {
  return _l ??= leinwand(512, 512, g => {
    const r = zufall(77); g.fillStyle = '#000'; g.fillRect(0, 0, 512, 512); g.fillStyle = g.strokeStyle = '#fff'
    for (let c = 0; c < 4; c++) {
      g.save(); g.translate((c % 2) * 256 + 128, (c >> 1) * 256 + 128)
      for (let z = 0; z < 7; z++) { // Zweige vom Büschelfuß nach außen, daran einzelne Blätter
        const w = z / 7 * 6.28 + r() * 0.7, l = 62 + r() * 46
        g.lineWidth = 2.4; g.beginPath(); g.moveTo(0, 0); g.lineTo(Math.cos(w) * l, Math.sin(w) * l); g.stroke()
        for (let i = 0; i < 9; i++) {
          const t = 0.2 + i / 9 * 0.85, s = i % 2 ? 1 : -1, x = Math.cos(w) * l * t, y = Math.sin(w) * l * t, a = w + s * (0.7 + r() * 0.5), L = 19 + r() * 13
          g.save(); g.translate(x, y); g.rotate(a); g.beginPath(); g.moveTo(0, 0); g.quadraticCurveTo(L * 0.45, -L * 0.34, L, 0); g.quadraticCurveTo(L * 0.45, L * 0.34, 0, 0); g.fill(); g.restore()
        }
      }
      g.restore()
    }
  })
}
let _p
export function plakatTex() {
  return _p ??= leinwand(512, 512, g => {
    const r = zufall(5)
    const blatt = (i, bg, fn) => { g.save(); g.translate((i % 2) * 256, (i >> 1) * 256); g.beginPath(); g.rect(0, 0, 256, 256); g.clip(); g.fillStyle = bg; g.fillRect(0, 0, 256, 256); g.textAlign = 'center'; fn(); for (let k = 0; k < 60; k++) { g.fillStyle = `rgba(60,48,34,${r() * 0.14})`; g.fillRect(r() * 256, r() * 256, 6 + r() * 60, 3 + r() * 40) } g.restore() }
    const text = (s, y, px, f = '#1b1a18') => { g.fillStyle = f; g.font = `900 ${px}px Inter, Arial, sans-serif`; g.fillText(s, 128, y, 232) }
    blatt(0, '#d8cdb2', () => { g.fillStyle = '#8e2a1d'; g.fillRect(0, 0, 256, 62); text('ACHTUNG', 46, 42, '#efe6d0'); text('SPERR-', 118, 50); text('STUNDE', 166, 50); text('20 – 6 UHR', 218, 34) })
    blatt(1, '#e2dccb', () => { text('WASSER', 70, 46, '#24476b'); g.fillStyle = '#24476b'; g.beginPath(); g.moveTo(128, 92); g.quadraticCurveTo(186, 170, 128, 178); g.quadraticCurveTo(70, 170, 128, 92); g.fill(); text('AUSGABE HOF 3', 226, 26) })
    blatt(2, '#c9b98f', () => { text('VERMISST', 40, 38); g.fillStyle = '#4c463c'; g.fillRect(70, 56, 116, 126); g.fillStyle = '#b6a88a'; g.beginPath(); g.arc(128, 106, 26, 0, 7); g.fill(); g.fillRect(92, 138, 72, 44); g.fillStyle = '#3a352c'; for (let y = 198; y < 244; y += 14) g.fillRect(34, y, 188 - (y % 3) * 20, 5) })
    blatt(3, '#b4b7ae', () => { g.fillStyle = '#d6a92a'; g.beginPath(); g.moveTo(128, 26); g.lineTo(226, 176); g.lineTo(30, 176); g.fill(); text('!', 160, 118); text('EINSTURZGEFAHR', 222, 26) })
  }, true)
}
let _z
export function zimmerTex() {
  return _z ??= leinwand(512, 512, g => {
    const r = zufall(12)
    for (let i = 0; i < 4; i++) {
      g.save(); g.translate((i % 2) * 256, (i >> 1) * 256); g.beginPath(); g.rect(0, 0, 256, 256); g.clip()
      const p = g.createRadialGradient(128 + (i - 1.5) * 30, 60 + i * 14, 6, 128, 110, 210); p.addColorStop(0, '#ffe9b8'); p.addColorStop(0.25, '#e09a4a'); p.addColorStop(0.7, '#6d3d1c'); p.addColorStop(1, '#2a170c'); g.fillStyle = p; g.fillRect(0, 0, 256, 256)
      if (i === 1) for (let y = 0; y < 256; y += 13) { g.fillStyle = 'rgba(20,12,8,.72)'; g.fillRect(0, y, 256, 8) } // Jalousie
      else { // Vorhänge links und rechts, Möbel im Gegenlicht
        const b = [92, 0, 128, 64][i]
        g.fillStyle = 'rgba(18,10,8,.85)'; if (i === 0) g.fillRect(150, 168, 80, 90); if (i === 3) { g.fillRect(96, 190, 110, 70); g.beginPath(); g.arc(176, 150, 26, 0, 7); g.fill() }
        for (const s of [0, 1]) for (let x = 0; x < b; x += 5) { const h = 0.5 + 0.5 * Math.sin(x * 0.42 + i); g.fillStyle = `rgb(${70 + h * 90 | 0},${40 + h * 52 | 0},${22 + h * 26 | 0})`; g.fillRect(s ? 256 - x - 5 : x, 0, 5, 256 - r() * 5) }
      }
      g.restore()
    }
  }, true)
}

// Felder im Marken-Atlas in Bildpunkten [x, y von oben, Breite, Höhe]; zeichen(name) → [u0, v0, u1, v1]
const MARKE = {
  kordon: [0, 0, 512, 104], sperrzone: [512, 0, 512, 104], ring: [0, 104, 200, 200], k7: [200, 104, 200, 128], karo: [0, 304, 512, 40], schraffe: [512, 304, 512, 40], halt: [400, 104, 240, 104], kontrolle: [640, 104, 384, 104],
  giebel: [0, 344, 256, 256], schluessel: [256, 344, 256, 256], bleiben: [512, 208, 512, 96], viertel: [512, 344, 512, 128], sperre: [512, 472, 512, 128], strasse: [0, 600, 640, 128], nein: [640, 600, 384, 128],
  hand: [0, 728, 296, 296], namen: [296, 728, 296, 296], banner: [592, 728, 432, 148], licht: [592, 876, 432, 148],
}
export const zeichen = name => { const [x, y, w, h] = MARKE[name], e = 1.5; return [(x + e) / 1024, 1 - (y + h - e) / 1024, (x + w - e) / 1024, 1 - (y + e) / 1024] }
let _m
export function zeichenAtlas() {
  return _m ??= leinwand(1024, 1024, g => {
    const r = zufall(83); g.fillStyle = '#000'; g.fillRect(0, 0, 1024, 1024); g.fillStyle = g.strokeStyle = '#fff'
    const feld = (n, fn) => { const [x, y, w, h] = MARKE[n]; g.save(); g.beginPath(); g.rect(x, y, w, h); g.clip(); g.translate(x, y); g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineCap = g.lineJoin = 'round'; fn(w, h); g.restore() }
    const satz = (t, w, h, px = h * 0.92) => { g.font = `900 ${px}px "Arial Narrow", Arial, sans-serif`; const b = g.measureText(t).width; g.save(); g.translate(w / 2, h * 0.53); g.scale(Math.min(1.25, (w - 14) / b), 1); g.fillText(t, 0, 0); g.restore() }
    const schablone = (w, h, n) => { g.fillStyle = '#000'; for (let i = 1; i < n; i++) g.fillRect(w * i / n - 2, 0, 4, h); g.fillStyle = '#fff' } // Stege wie bei einer Schablone
    feld('kordon', (w, h) => satz('KORDON', w, h)); feld('sperrzone', (w, h) => { satz('SPERRZONE', w, h); schablone(w, h, 9) })
    feld('halt', (w, h) => satz('HALT', w, h)); feld('kontrolle', (w, h) => { satz('KONTROLLE', w, h); schablone(w, h, 9) })
    feld('k7', (w, h) => satz('K7', w, h)); feld('ring', (w, h) => { // Sechseck, von zwei Schlagbäumen durchzogen
      const m = w / 2, R = w * 0.43; g.lineJoin = 'miter'; g.lineWidth = w * 0.1; g.beginPath(); for (let i = 0; i < 6; i++) g.lineTo(m + Math.cos(i * Math.PI / 3 + Math.PI / 6) * R, h / 2 + Math.sin(i * Math.PI / 3 + Math.PI / 6) * R); g.closePath(); g.stroke()
      g.fillRect(m - R * 0.86, h / 2 - w * 0.13, R * 1.72 * 0.72, w * 0.1); g.fillRect(m - R * 0.86 + R * 1.72 * 0.28, h / 2 + w * 0.03, R * 1.72 * 0.72, w * 0.1) })
    feld('karo', (w, h) => { for (let x = 0; x < w; x += 20) for (let j = 0; j < 2; j++) if ((x / 20 + j) % 2) g.fillRect(x, j * h / 2, 20, h / 2) })
    feld('schraffe', (w, h) => { for (let x = -h; x < w; x += 52) { g.beginPath(); g.moveTo(x, h); g.lineTo(x + 26, h); g.lineTo(x + 26 + h, 0); g.lineTo(x + h, 0); g.fill() } })
    // Pinsel: mehrere leicht versetzte Striche, Farbnasen, dann Riefen und Abplatzer
    const pinsel = (zuege, dick, w, h) => {
      for (const z of zuege) for (let k = 0; k < 5; k++) { g.globalAlpha = k ? 0.7 : 1; g.lineWidth = dick * (k ? 0.5 : 0.86); g.beginPath(); z.forEach(([x, y], i) => { const a = x + (k ? (r() - 0.5) * dick * 0.6 : 0), c = y + (k ? (r() - 0.5) * dick * 0.6 : 0); i ? g.lineTo(a, c) : g.moveTo(a, c) }); g.stroke() }
      g.globalAlpha = 1; for (let i = 0; i < 7; i++) { const z = zuege[Math.floor(r() * zuege.length)], [x, y] = z[Math.floor(r() * z.length)], l = 14 + r() * 40; g.lineWidth = 2 + r() * 2.4; g.beginPath(); g.moveTo(x, y); g.lineTo(x, y + l); g.stroke(); g.beginPath(); g.arc(x, y + l, 2.6, 0, 7); g.fill() }
      altern(w, h, 420)
    }
    const altern = (w, h, n) => { g.fillStyle = '#000'; for (let i = 0; i < n; i++) { g.globalAlpha = 0.25 + r() * 0.6; g.fillRect(r() * w, r() * h, 2 + r() * 11, 0.8 + r() * 2) } g.globalAlpha = 1; g.fillStyle = '#fff' }
    feld('giebel', (w, h) => pinsel([[[26, 136], [124, 34], [228, 126]], [[48, 188], [112, 178]], [[140, 204], [212, 194]], [[114, 150], [140, 226]]], 30, w, h)) // Zeichen des Viertels: Hausgiebel über gebrochenem Balken
    feld('schluessel', (w, h) => { pinsel([[[56, 96], [56, 58], [98, 24], [140, 58], [140, 96], [56, 96]], [[98, 98], [98, 226]], [[98, 176], [138, 176]], [[98, 214], [150, 214]]], 22, w, h) })
    // Parolen: Druckbuchstaben mit breitem Pinsel, jede Letter etwas anders
    const parole = (n, t, px) => feld(n, (w, h) => {
      g.font = `900 ${px}px "Arial Narrow", Impact, Arial, sans-serif`; const f = Math.min(1, (w - 30) / (g.measureText(t).width * 1.04)); let x = 12
      for (const c of t) { const b = g.measureText(c).width * f; g.save(); g.translate(x + b / 2, h * 0.5 + (r() - 0.5) * h * 0.09); g.rotate((r() - 0.5) * 0.13); g.scale(f * (0.96 + r() * 0.12), 1); g.lineWidth = 7; g.fillText(c, 0, 0); g.strokeText(c, (r() - 0.5) * 3, (r() - 0.5) * 3); g.restore(); if (r() < 0.32 && c !== ' ') { const l = 8 + r() * 26; g.fillRect(x + b * 0.4, h * 0.72, 2.6, l) } x += b * 1.035 }
      altern(w, h, 260)
    })
    parole('bleiben', 'WIR BLEIBEN', 82); parole('viertel', 'UNSER VIERTEL', 104); parole('sperre', 'KEINE SPERRE', 104); parole('strasse', 'DIE STRASSE GEHÖRT UNS', 104); parole('nein', 'NICHT SO', 104); parole('banner', 'HIER WOHNEN WIR', 100); parole('licht', 'LICHT AN!', 116)
    feld('hand', (w, h) => { // Hand hält den Hausschlüssel hoch: großes Wandbild in einer Farbe
      g.lineWidth = 40; const zug = (...q) => { g.beginPath(); q.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y)); g.stroke() }
      zug([150, 296], [146, 218]); g.lineWidth = 58; zug([128, 196], [172, 196]); g.lineWidth = 25; for (const [x, y] of [[104, 150], [132, 140], [160, 140], [187, 150]]) zug([x, 190], [x, y]); zug([104, 208], [82, 176])
      g.lineWidth = 12; zug([146, 128], [146, 92]); zug([118, 92], [118, 52], [146, 26], [174, 52], [174, 92], [118, 92]); zug([146, 112], [168, 112])
      g.fillStyle = '#000'; for (const x of [117, 145, 173]) g.fillRect(x, 142, 3.4, 52); g.fillStyle = '#fff'
      g.lineWidth = 7; for (let i = 0; i < 9; i++) { const a = -2.75 + i * 0.29; zug([146 + Math.cos(a) * 96, 74 + Math.sin(a) * 82], [146 + Math.cos(a) * 124, 74 + Math.sin(a) * 104]) }
      altern(w, h, 300)
    })
    feld('namen', (w, h) => { for (let k = 0; k < 2; k++) for (let y = 16; y < h - 8; y += 17) { let x = 12 + k * 146; const e = x + 60 + r() * 62; g.lineWidth = 2.6; g.beginPath(); g.moveTo(x, y); while (x < e) { x += 4 + r() * 4; g.lineTo(x, y + (r() - 0.5) * 11) } g.stroke() } }) // Namen, von Hand geschrieben
  })
}
let _f
export function fensterTex() {
  return _f ??= leinwand(512, 512, g => {
    const r = zufall(61)
    for (let i = 0; i < 4; i++) {
      const front = i % 2, kaputt = i > 1; g.save(); g.translate(front * 256, (i >> 1) * 256); g.beginPath(); g.rect(0, 0, 256, 256); g.clip()
      const p = g.createLinearGradient(0, 0, 0, 256); p.addColorStop(0, '#3d4b56'); p.addColorStop(0.3, '#222c34'); p.addColorStop(1, '#0e1215'); g.fillStyle = p; g.fillRect(0, 0, 256, 256)
      if (!front) { g.fillStyle = '#56636b'; g.fillRect(18, 34, 92, 88); g.fillRect(140, 34, 74, 88) } else { g.fillStyle = '#46545d'; g.fillRect(40, 30, 176, 74) } // Durchblick zur anderen Seite
      g.fillStyle = '#0a0c0d'
      const sitz = (x, b) => { g.beginPath(); g.roundRect(x, 118, b, 150, 14); g.fill(); g.beginPath(); g.roundRect(x + b * 0.24, 76, b * 0.52, 34, 10); g.fill(); g.fillRect(x + b * 0.36, 106, 4, 16); g.fillRect(x + b * 0.6, 106, 4, 16) }
      if (front) { sitz(42, 66); sitz(148, 66); g.fillRect(0, 196, 256, 60); g.fillRect(106, 12, 46, 15); g.lineWidth = 6; g.strokeStyle = '#0a0c0d'; g.beginPath(); g.arc(184, 214, 36, 3.3, 6.1); g.stroke() } // Armaturenbrett, Spiegel, Lenkrad
      else { sitz(26, 52); sitz(126, 52); g.lineWidth = 7; g.strokeStyle = '#0a0c0d'; g.beginPath(); g.moveTo(196, 214); g.lineTo(216, 150); g.stroke(); g.fillRect(212, 206, 44, 50) }
      g.fillStyle = 'rgba(190,212,226,.2)'; g.beginPath(); g.moveTo(30, 0); g.lineTo(104, 0); g.lineTo(26, 256); g.lineTo(-60, 256); g.fill(); g.fillStyle = 'rgba(190,212,226,.1)'; g.beginPath(); g.moveTo(130, 0); g.lineTo(150, 0); g.lineTo(76, 256); g.lineTo(52, 256); g.fill() // Himmel in der Scheibe
      if (kaputt) for (let k = 0; k < 3; k++) { // Einschuss: Loch, Kranz aus Splittern, Risse bis zum Rand
        const x = 40 + r() * 176, y = 40 + r() * 150, n = 11 + Math.floor(r() * 5)
        g.strokeStyle = 'rgba(214,226,230,.85)'; for (let j = 0; j < n; j++) { let w = j / n * 6.283 + r() * 0.3, a = x, c = y; g.lineWidth = 1 + r() * 1.6; g.beginPath(); g.moveTo(a, c); for (let q = 0; q < 5; q++) { a += Math.cos(w) * (8 + r() * 15); c += Math.sin(w) * (8 + r() * 15); w += (r() - 0.5) * 0.5; g.lineTo(a, c) } g.stroke() }
        for (const R of [13, 26]) { g.lineWidth = 1.2; g.beginPath(); for (let j = 0; j <= n; j++) { const w = j / n * 6.283; g.lineTo(x + Math.cos(w) * R * (0.8 + r() * 0.4), y + Math.sin(w) * R * (0.8 + r() * 0.4)) } g.stroke() }
        g.fillStyle = 'rgba(224,234,238,.5)'; g.beginPath(); g.arc(x, y, 9, 0, 7); g.fill(); g.fillStyle = '#050607'; g.beginPath(); g.arc(x, y, 4.5, 0, 7); g.fill()
      }
      g.lineWidth = 9; g.strokeStyle = '#0b0c0d'; g.strokeRect(0, 0, 256, 256); g.restore()
    }
  }, true)
}
