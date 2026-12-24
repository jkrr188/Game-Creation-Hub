// Steht beim Export an der Stelle von src/kit/bau/moebel.js (nur für einrichten.js, siehe export-haeuserkampf.mjs):
// baut jedes Möbel wie sonst und schreibt dazu auf, welches es ist, wo es steht und mit welchen Werten.
import * as M from '../../src/kit/bau/moebel.js'

const jeHaus = new Map() // Batch des Innenlebens → Möbel; Einfüge-Reihenfolge = Reihenfolge der Häuser
export const leeren = () => jeHaus.clear()
export const aufnahme = () => [...jeHaus.values()]

function notiere(art, b, werte = {}) {
  let l = jeHaus.get(b)
  if (!l) jeHaus.set(b, (l = []))
  const e = b.m.elements // Spalte 2 = Blickrichtung +z
  l.push({ art, x: e[12], y: e[13], z: e[14], yaw: Math.atan2(e[8], e[10]), werte })
}
const mit = (art) => (b, werte) => { notiere(art, b, werte); return M[art](b, werte) }

export const [sofa, sessel, couchtisch, esstisch, stuhl, tvboard, regal, stehlampe, deckenlampe, teppich, pflanze, bild, heizkoerper, bett, nachttisch] =
  ['sofa', 'sessel', 'couchtisch', 'esstisch', 'stuhl', 'tvboard', 'regal', 'stehlampe', 'deckenlampe', 'teppich', 'pflanze', 'bild', 'heizkoerper', 'bett', 'nachttisch'].map(mit)
export const [kleiderschrank, kommode, schreibtisch, spielkiste, kueche, badewanne, toilette, waschtisch, waschmaschine, garderobe, kartons, regalMetall] =
  ['kleiderschrank', 'kommode', 'schreibtisch', 'spielkiste', 'kueche', 'badewanne', 'toilette', 'waschtisch', 'waschmaschine', 'garderobe', 'kartons', 'regalMetall'].map(mit)
export function box(b, k, x, y, z, w, h, d, o) {
  if (k === 'lack_anthrazit') notiere('muelleimer', b)
  return M.box(b, k, x, y, z, w, h, d, o)
}
