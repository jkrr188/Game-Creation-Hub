// Spieler-Einstellungen aus der Werkstatt (Reiter „Ansicht“), für alle Spiele gleich. Ohne three.js.
// Der Hub schreibt sie (gespeichert in 'spielwerk-ansicht'), das Kit liest sie live:
// styles.js (Schatten, Sichtweite), post.js (Effekte einzeln), Kameras (Abstand), Maus-Blick (Empfindlichkeit, Y umkehren).
// 'auto' = wie die Grafikstufe es vorgibt.
export const PREFS = {
  shadows: 'auto', // 'auto' | 'off' | 1024 | 2048 | 4096 (Kantenlänge der Schattenkarte)
  view: 1, // Sichtweite: Faktor auf die Nebel-Entfernung (2 = doppelt so weit)
  ao: 'auto', bloom: 'auto', motion: 'auto', grain: 'auto', // 'auto' | 'on' | 'off'
  aa: 'auto', // 'auto' | 'off' | 'fxaa' | 'smaa'
  camDist: 1, // Kamera-Abstand (Faktor) für Verfolger-Kameras
  sens: 1, // Maus-Empfindlichkeit (Faktor)
  invertY: false, // Maus hoch = nach unten schauen
}
export function setPrefs(o) { Object.assign(PREFS, o) }
// Schatten an? 'auto' = ab Stufe Mittel, 'off' = nie, feste Schärfe (1024…4096) = auf jeder Stufe
export const shadowsOn = quality => PREFS.shadows === 'off' ? false : typeof PREFS.shadows === 'number' ? true : quality !== 'low'
// Schalter mit Automatik: on/off erzwingen, sonst Standard der Stufe
export const pick = (v, auto) => v === 'on' ? true : v === 'off' ? false : auto
// Kennung der Effekt-Auswahl (post.js baut neu, wenn sie sich ändert)
export const fxKey = () => `${PREFS.ao}|${PREFS.bloom}|${PREFS.motion}|${PREFS.grain}|${PREFS.aa}`
