// Grafikstufen (ohne three.js, damit die Oberfläche sie sofort kennt). Wirkung siehe post.js.
// „Kino“ ist die Stufe über Ultra (nur von Hand wählbar): alles an, für Fotos und Hyper-Realismus.
export const TIERS = ['low', 'medium', 'high', 'ultra', 'kino']
export const TIER_NAMES = { low: 'Niedrig', medium: 'Mittel', high: 'Hoch', ultra: 'Ultra', kino: 'Kino' }
export const TIER_HINT = {
  low: 'Schnell: keine Schatten, keine Nachbearbeitung',
  medium: 'Schatten, leichtes Glühen, Kantenglättung',
  high: 'Weiche Schatten, Umgebungsverdeckung, Kino-Farben, Vignette',
  ultra: 'Alles an: 4K-Schatten, native Ausgabe in Fahrspielen, SMAA, Bewegungsunschärfe, Spiegelungen',
  kino: 'Über Ultra: TAA in voller Auflösung, 8K-Schatten, Tiefenunschärfe, Auto-Belichtung – mit WebGPU auch indirektes Licht, Spiegelungen, Lichtstrahlen',
}
// Rang zum Vergleichen: atLeast(q, 'ultra') gilt für Ultra und Kino
export const TIER_RANK = { low: 0, medium: 1, high: 2, ultra: 3, kino: 4 }
export const atLeast = (q, t) => (TIER_RANK[q] ?? 2) >= TIER_RANK[t]
// Pixeldichte je Stufe (× Bildschirm-Pixeldichte). Ultra/Kino rechnen feiner als der Bildschirm und glätten so Kanten.
export function tierPixelRatio(tier, dpr = 1) {
  const d = dpr || 1
  return tier === 'low' ? Math.min(d, 1) : tier === 'medium' ? Math.min(d, 1.5) : tier === 'high' ? Math.min(d, 2) : Math.min(Math.max(d * 1.5, 1.5), 2.5)
}
// Schattenkarte je Stufe (Kantenlänge), wenn in der Ansicht „Auto“ gewählt ist
export const tierShadowSize = q => ({ kino: 8192, ultra: 4096, high: 2048 })[q] || 1024
// Auflösung: ratio = Pixeldichte der Zeichenfläche, internal = Anteil, mit dem die Szene gerechnet wird
// (unter 1 = hochskalieren mit FSR 1 / TAAU). scale: 'auto' | Prozent (33…200), aa: Kantenglättung aus der Ansicht.
// Prozente unter 100 gelten auf die Pixeldichte der Stufe (nie mehr Pixel als „Auto“). direct = Niedrig ohne Nachbearbeitung:
// dann einfach die Zeichenfläche kleiner (der Browser vergrößert), statt die Kette nur fürs Hochskalieren anzuwerfen.
// Kino: volle Auflösung mit TAA, leicht überabgetastet (Standbilder scharf; Hochskalieren gehört zu „Leistung“).
export function renderRes(tier, dpr = 1, scale = 'auto', aa = 'auto', direct = false) {
  const native = Math.min(dpr || 1, 2), base = tierPixelRatio(tier, dpr)
  if (scale === 'auto') {
    if (aa === 'ssaa') return { ratio: Math.min(Math.max(native * 2, 2), 3), internal: 1 }
    if (tier === 'kino' && (aa === 'auto' || aa === 'taa')) return { ratio: Math.min(Math.max(native, 1) * 1.25, 2.5), internal: 1 }
    return { ratio: base, internal: 1 }
  }
  const s = Math.max(0.25, +scale / 100 || 1)
  if (s > 1) return { ratio: Math.min(native * s * (aa === 'ssaa' ? 1.5 : 1), 3), internal: 1 }
  if (s === 1) return { ratio: aa === 'ssaa' ? Math.min(native * 2, 3) : native, internal: 1 }
  const b = aa === 'ssaa' ? Math.min(base * 2, 3) : base
  return direct ? { ratio: b * s, internal: 1 } : { ratio: b, internal: s }
}
