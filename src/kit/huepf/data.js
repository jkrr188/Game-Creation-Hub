// Hüpfspiel-Kit (runtime 'huepf'): Daten ohne three.js (Spiele, Doku-Test und Tests dürfen das direkt importieren).
// huepfSetup() = fertiger Spec-Baustein: Laufzeit, Kamera, Spielfigur-Werte, 13 Regler (Sprung · Laufen · Kamera · Welt), Tasten.

// Spielfigur: alle Werte werden jeden Physik-Schritt neu gelesen (Regler wirken sofort)
// jumpHeight/doubleJumpHeight in m · gravity m/s² · fallMul = schneller fallen als steigen · coyote/buffer in s
// speed m/s · accel m/s² · airControl = Anteil der Beschleunigung in der Luft · dash m/s (0 = aus)
export const HERO = {
  speed: 8, accel: 70, airControl: 0.65, jumpHeight: 2.6, doubleJump: true, doubleJumpHeight: 1.9,
  gravity: 34, fallMul: 1.55, maxFall: 34, coyote: 0.12, buffer: 0.14,
  dash: 17, dashTime: 0.17, wallJump: true, pound: true,
}
// Folge-Kamera: Abstand + Höhe über der Figur (m), align = wie stark sie sich selbst hinter die Figur dreht (0–1)
export const CAM = { distance: 7.5, height: 2.6, align: 0.55, fov: 62 }
// Welt: Tempo der beweglichen Plattformen (Faktor), Gefahren (Stacheln, Balken) an/aus, Geist der Bestzeit
export const WORLD = { platformSpeed: 1, hazards: true, ghost: true }

// Bausteine (level.teile[].typ) – Kurzbeschreibung für Doku/Hub
export const TEILE = {
  insel: 'schwebende Insel (Gras oben, Fels unten, Bäume/Blumen automatisch)',
  block: 'Plattform (Quader, Kanten gerundet)', scheibe: 'runde Plattform', bruecke: 'Holzbrücke von pos nach bis',
  wackel: 'bröckelt nach kurzem Stehen weg, kommt wieder', trampolin: 'Sprungkissen', band: 'Förderband',
  stacheln: 'Stachelfeld (Gefahr)', balken: 'drehender Stachelbalken (Gefahr)',
  checkpoint: 'Fahne = Neustartpunkt', stern: 'Stern (zählt)', muenze: 'Münze (Punkte)', deko: 'Baum, Fels, Pilz, Blumen',
}

export function huepfSetup({ dash = true, doubleJump = true } = {}) {
  return {
    runtime: 'huepf', camera: ['chase'],
    player: { ...HERO, dash: dash ? HERO.dash : 0, doubleJump },
    cam: { ...CAM },
    world: { ...WORLD },
    touchLabels: ['', '', ''],
    tune: [
      { group: 'Sprung', key: 'player.jumpHeight', label: 'Sprunghöhe', min: 1, max: 6, step: 0.1, unit: 'm', hint: 'Taste lang halten = ganz hoch, kurz = kleiner Hüpfer' },
      { group: 'Sprung', key: 'player.doubleJump', label: 'Doppelsprung', type: 'toggle', hint: 'In der Luft nochmal springen (mit Salto)' },
      { group: 'Sprung', key: 'player.gravity', label: 'Schwerkraft', min: 10, max: 70, step: 1, unit: 'm/s²', hint: 'Mehr = knackiger, weniger = schwebend wie auf dem Mond' },
      { group: 'Sprung', key: 'player.coyote', label: 'Kanten-Gnade', min: 0, max: 0.3, step: 0.01, show: 1000, unit: 'ms', hint: 'So lange darf man nach der Kante noch springen' },
      { group: 'Laufen', key: 'player.speed', label: 'Tempo', min: 3, max: 16, step: 0.1, show: 3.6, unit: 'km/h' },
      { group: 'Laufen', key: 'player.accel', label: 'Antritt', min: 10, max: 160, step: 1, unit: 'm/s²', hint: 'Wie schnell die Figur los- und wieder anhält' },
      { group: 'Laufen', key: 'player.airControl', label: 'Luft-Lenkung', min: 0, max: 1, step: 0.05, show: 100, unit: '%', search: 'lenken in der luft air control' },
      { group: 'Laufen', key: 'player.dash', label: 'Dash', min: 0, max: 35, step: 0.5, show: 3.6, unit: 'km/h', hint: '0 = aus · Shift / DASH, auch einmal in der Luft' },
      { group: 'Kamera', key: 'cam.distance', label: 'Abstand', min: 3, max: 16, step: 0.1, unit: 'm' },
      { group: 'Kamera', key: 'cam.height', label: 'Höhe', min: 0.3, max: 8, step: 0.1, unit: 'm' },
      { group: 'Kamera', key: 'cam.align', label: 'Nachführen', min: 0, max: 1, step: 0.05, show: 100, unit: '%', hint: 'Kamera dreht sich beim Laufen von selbst hinter die Figur' },
      { group: 'Welt', key: 'world.platformSpeed', label: 'Plattform-Tempo', min: 0, max: 3, step: 0.05, show: 100, unit: '%', hint: 'Fahrende, drehende Plattformen und Balken' },
      { group: 'Welt', key: 'world.hazards', label: 'Gefahren', type: 'toggle', hint: 'Stacheln und Drehbalken an/aus' },
    ],
    keys: [['W A S D / Pfeile', 'laufen'], ['Leertaste', 'springen (halten = höher, in der Luft = Doppelsprung)'], ['Shift', 'Dash'], ['C', 'Stampfer (in der Luft)'],
      ['umdrehen + Leertaste', 'Salto (extra hoch)'],
      ['an der Wand', 'Leertaste = Wandsprung'], ['Maus', 'Kamera (klicken fängt die Maus) · Q / E drehen'], ['R', 'zum Checkpoint'], ['F', 'Fotomodus · P Pause']],
  }
}

// Zeit als 1:23,4
export const zeit = t => t == null || !isFinite(t) ? '–' : `${Math.floor(t / 60)}:${(t % 60).toFixed(1).padStart(4, '0').replace('.', ',')}`
