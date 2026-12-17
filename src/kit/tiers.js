// Grafikstufen (ohne three.js, damit die Oberfläche sie sofort kennt). Wirkung siehe post.js.
export const TIERS = ['low', 'medium', 'high', 'ultra']
export const TIER_NAMES = { low: 'Niedrig', medium: 'Mittel', high: 'Hoch', ultra: 'Ultra' }
export const TIER_HINT = {
  low: 'Schnell: keine Schatten, keine Nachbearbeitung',
  medium: 'Schatten, leichtes Glühen, Kantenglättung',
  high: 'Weiche Schatten, Umgebungsverdeckung, Kino-Farben, Vignette',
  ultra: 'Alles an: 4K-Schatten, Überabtastung, SMAA, Bewegungsunschärfe',
}
// Pixeldichte je Stufe (× Bildschirm-Pixeldichte). Ultra rechnet feiner als der Bildschirm und glättet so Kanten.
export function tierPixelRatio(tier, dpr = 1) {
  const d = dpr || 1
  return tier === 'low' ? Math.min(d, 1) : tier === 'medium' ? Math.min(d, 1.5) : tier === 'high' ? Math.min(d, 2) : Math.min(Math.max(d * 1.5, 1.5), 2.5)
}
