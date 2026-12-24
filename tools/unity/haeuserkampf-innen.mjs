// Begehbare Häuser für Unity: Räume, Wände mit Öffnungen, Treppe, Türen, Fenster, Lampen und Möbel eines Bau-Kit-Hauses.
// Maße im Haus: Ursprung = Mitte auf dem Erdgeschoss-Boden, +Z = Straße, X gespiegelt wie überall (Browser rechtshändig, Unity links).
import { DECKE, AW, IW, TREPPE } from '../../src/kit/bau/plan.js'
import { aufnahme, leeren } from './moebel-aufnahme.mjs'

const GRAD = 180 / Math.PI
const m = (v) => { const r = Math.round(v * 1000) / 1000; return r === 0 ? 0 : r }
const grad = (v) => { const r = Math.round((((v % 360) + 540) % 360 - 180) * 10) / 10; return r === 0 ? 0 : r }

export const neueAufnahme = leeren

// Lampen und Bilder haben selbst eine Nummer „art“ → muster
const ohneArt = ({ art, ...rest }) => (art === undefined ? rest : { ...rest, muster: art })

/** haus = Ergebnis von haus() aus dem Bau-Kit. Die Möbel hat moebel-aufnahme.mjs beim Bauen mitgeschrieben, ein Eintrag je Haus. */
export function innenraum(haus, city) {
  const P = haus.plan, moebel = aufnahme()[city.haeuser.indexOf(haus)] || []
  return {
    boden: m(haus.group.position.y), // Erdgeschoss über der Straße
    breite: m(P.w), tiefe: m(P.d), etagen: P.etagen, geschoss: P.H, decke: DECKE, aussenwand: AW, innenwand: IW,
    fassade: haus.fassade, dach: haus.dach,
    raeume: P.rooms.map((r) => ({ id: r.id, name: r.name, etage: r.etage, x0: m(-r.x1), x1: m(-r.x0), z0: m(r.z0), z1: m(r.z1), boden: r.boden, wand: r.wand, ...(r.void ? { offen: true } : {}) })),
    // achse x: läuft entlang X bei Z = lage; achse z: entlang Z bei X = lage. von/bis entlang der Achse
    waende: P.walls.map((w) => ({
      etage: w.etage, achse: w.axis, lage: m(w.axis === 'x' ? w.c : -w.c), von: m(w.axis === 'x' ? -w.a1 : w.a0), bis: m(w.axis === 'x' ? -w.a0 : w.a1),
      dicke: w.t, aussen: !!w.aussen, ...(w.seite ? { seite: { vorne: 'vorn', hinten: 'hinten', links: 'rechts', rechts: 'links' }[w.seite] } : {}),
      oeffnungen: w.openings.map((o) => ({ art: o.kind, bei: m(w.axis === 'x' ? -o.at : o.at), breite: m(o.w), unten: m(o.y0), oben: m(o.y1) })),
    })),
    // Podesttreppe: Lauf 1 von z = vorn nach hinten hoch, Podest, Lauf 2 zurück nach vorn
    treppe: P.stair && {
      hoehe: m(P.stair.rise), tiefe: TREPPE.tiefe, stufen: TREPPE.stufen, vorn: m(P.stair.zt), hinten: m(P.stair.zb), podest: m(P.stair.zp),
      lauf1: { x0: m(-P.stair.lauf1.x1), x1: m(-P.stair.lauf1.x0) }, lauf2: { x0: m(-P.stair.lauf2.x1), x1: m(-P.stair.lauf2.x0) },
    },
    lampen: haus.lights.map((l) => ({ ort: [m(-l.local[0]), m(l.local[1]), m(l.local[2])], raum: l.room, staerke: l.intensity })),
    plaetze: haus.spawns.map((s) => ({ raum: s.room, etage: s.etage, ort: [m(-s.local[0]), m(s.local[1]), m(s.local[2])] })),
    moebel: moebel.map((q) => ({ ...ohneArt(q.werte), art: q.art, ort: [m(-q.x), m(q.y), m(q.z)], yaw: grad(-q.yaw * GRAD) })),
  }
}
