// Spieler-Einstellungen aus der Werkstatt (Reiter „Stil & Grafik“ und „Spiel“), für alle Spiele gleich. Ohne three.js.
// Der Hub schreibt sie (gespeichert in 'spielwerk-ansicht' + 'spielwerk-grafik-eigen'), das Kit liest sie live:
// styles.js (Licht, Schatten, Nebel, Himmel), post.js (Effekte, Farbe, Auflösung), materials.js (Texturen),
// fx.js (Partikel), Deko/LOD in den Kits, Kameras (Abstand), Maus-Blick (Empfindlichkeit, Y umkehren).
// 'auto' = wie die Grafikstufe (und der Art-Style) es vorgibt. Faktoren: 1 = Standard.
export const PREFS = {
  // Licht & Schatten
  shadows: 'auto', // 'auto' | 'off' | 1024 | 2048 | 4096 | 8192 (Kantenlänge der Schattenkarte)
  shadowSoft: 'auto', // 'auto' | 'hart' | 'normal' | 'weich' | 'vsm'
  shadowDist: 1, // Reichweite der Schatten (Faktor auf den Schatten-Bereich um den Spieler)
  csm: 'auto', // Kaskaden-Schatten (große Welten): 'auto' | 'on' | 'off'
  ao: 'auto', aoAmt: 1, // Umgebungsverdeckung (GTAO) + Stärke
  ssr: 'auto', ssrAmt: 1, // Bildschirm-Spiegelungen
  ssgi: 'auto', giAmt: 1, // indirektes Licht (SSGI)
  rays: 'auto', raysAmt: 1, // Lichtstrahlen (Godrays)
  sun: 1, sunEl: 'auto', sky: 1, // Sonnenkraft, Sonnenstand ('auto' | Grad), Himmel-Helligkeit
  view: 1, // Sichtweite: Faktor auf die Nebel-Entfernung (2 = doppelt so weit)
  fog: 1, heightFog: 'auto', fogColor: 'auto', // Nebel-Dichte, Bodennebel, Nebelfarbe
  draw: 600, // Sichtgrenze in m: dahinter wird nichts gezeichnet, davor blendet Dunst aus (600 = keine Grenze)
  // Kamera-Effekte
  bloom: 'auto', bloomAmt: 1, bloomThr: 1,
  motion: 'auto', motionAmt: 1,
  dof: 'auto', // 'auto' | 'off' | 'dezent' | 'kino'
  flare: 'auto', ca: 0, grain: 'auto', grainAmt: 1, vigAmt: 1, eye: 'auto',
  // Farbe
  look: 'auto', tonemap: 'auto', ev: 0, contrast: 1, saturation: 1, temp: 0, tint: 0, styleFx: 'auto',
  // Auflösung & Kanten
  aa: 'auto', // 'auto' | 'off' | 'fxaa' | 'smaa' | 'taa' | 'ssaa'
  scale: 'auto', // 'auto' | Prozent (33…200): unter 100 = hochskalieren, über 100 = Überabtastung
  upscaler: 'auto', // 'auto' | 'fsr' | 'taau' | 'bilinear'
  sharp: 0.2, // Nachschärfen 0…1 (RCAS)
  // Retro (Stil): Pixelgröße 'fein' | 'normal' | 'grob', Wackeln der Ecken (0 aus … 2 stark)
  pixel: 'normal', wackeln: 1,
  // Details
  aniso: 'auto', texq: 1, lod: 1, particles: 1, deco: 1,
  relief: 1, // Boden-Relief: Tiefe der Normal-Bilder + Feinzeichnung der Böden ganz nah (matOpts.nearDetail)
  grass: 1, // Gras und Steinchen rund um die Kamera (Motorrad)
  fpsTarget: 'auto',
  // Blick
  camDist: 1, // Kamera-Abstand (Faktor) für Verfolger-Kameras
  sens: 1, // Maus-Empfindlichkeit (Faktor)
  invertY: false, // Maus hoch = nach unten schauen
}
export function setPrefs(o) { Object.assign(PREFS, o) }
// Schatten an? 'auto' = ab Stufe Mittel, 'off' = nie, feste Schärfe (1024…8192) = auf jeder Stufe
export const shadowsOn = quality => PREFS.shadows === 'off' ? false : typeof PREFS.shadows === 'number' ? true : quality !== 'low'
// Schalter mit Automatik: on/off erzwingen, sonst Standard der Stufe
export const pick = (v, auto) => v === 'on' ? true : v === 'off' ? false : auto
// Kennung der Effekt-Auswahl (post.js baut die Kette neu, wenn sie sich ändert). Stärken laufen live über Uniforms.
const BUILD_KEYS = ['ao', 'ssr', 'ssgi', 'rays', 'bloom', 'motion', 'dof', 'flare', 'grain', 'eye', 'aa', 'scale', 'upscaler', 'styleFx', 'tonemap', 'csm']
export const fxKey = () => BUILD_KEYS.map(k => PREFS[k]).join('|') + '|' + (PREFS.ca > 0) + '|' + (PREFS.sharp > 0)
// Licht-Einstellungen (styles.js wendet sie beim Stil-/Stufenwechsel an)
export const LIGHT_KEYS = ['shadows', 'shadowSoft', 'shadowDist', 'csm', 'sun', 'sunEl', 'sky', 'view', 'fog', 'heightFog', 'fogColor', 'draw', 'relief']
