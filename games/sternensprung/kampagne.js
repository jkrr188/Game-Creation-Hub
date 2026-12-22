// Sternensprung: drei Level als Kampagne (docs/rezepte/kampagne.md, Abschnitt „Rennen und Hüpfen“).
// Level 1 ist das Level aus game.js (kein Patch), Level 2 und 3 patchen level und die Welt (Himmel, Licht, Nebel).
// Der Hub bindet die Kampagne über src/kit/lauf-kampagne.js: „portal“ beim Ziel-Portal, jeder Stern zählt als
// sammle('stern'), „schnell“ = Sollzeit der Stufe. Bestzeit und Geist gelten je Level (level.id, src/kit/huepf/index.js).
import { defineKampagne } from '../../src/kit/mission.js'
import { zeit } from '../../src/kit/huepf/data.js'
import { inseln } from '../sternensprung/level/inseln.js'
import { wolken } from '../sternensprung/level/wolken.js'
import { turm } from '../sternensprung/level/turm.js'

const sternZahl = level => level.teile.filter(t => t.typ === 'stern').length
const geschafft = (s, id) => s.ziele?.some(z => z.id === id && z.status === 'geschafft')

// Punkte: Portal 1000 · Zeit gegen par.zeit (Sollzeit 1000, doppelt so schnell 1500) · je Stern 100, alle Sterne +300
// · ohne Absturz 300 (je Absturz −100) · Zeitziel 200
function wertung(par) {
  return s => {
    if (!s.geschafft) return [{ name: 'Nicht im Portal', wert: zeit(s.zeit), punkte: 0 }]
    return [
      { name: 'Portal erreicht', wert: '', punkte: 1000 },
      { name: 'Zeit', wert: zeit(s.zeit), punkte: Math.round(1000 * Math.min(1.5, Math.max(0, 2 - s.zeit / par))) },
      { name: 'Sterne', wert: `${s.sterne} von ${s.sterneGesamt}`, punkte: 100 * s.sterne + (geschafft(s, 'sterne') ? 300 : 0) },
      { name: 'Abstürze', wert: String(s.stuerze), punkte: Math.max(0, 300 - 100 * s.stuerze) },
      { name: 'Zeitziel', wert: geschafft(s, 'schnell') ? 'geschafft' : 'verpasst', punkte: geschafft(s, 'schnell') ? 200 : 0 },
    ]
  }
}

function level({ id, name, ort, text, level: L, patch, zeit: sek, punkte }) {
  const n = sternZahl(L)
  return {
    id, name, ort, text, patch,
    par: { zeit: sek, punkte },
    ziele: [
      { id: 'portal', typ: 'erreichen', ort: 'portal', parallel: true, text: 'Durchs Portal springen' },
      { id: 'sterne', typ: 'sammeln', tag: 'stern', anzahl: n, optional: true, parallel: true, text: `Alle ${n} Sterne sammeln` },
      { id: 'schnell', typ: 'zeit', sek, dann: 'erreichen', optional: true, parallel: true, text: 'Unter {zeit} ins Portal' },
    ],
    wertung: wertung(sek),
  }
}

export const kampagne = defineKampagne({
  titel: 'Sternensprung',
  worte: {
    einheit: 'Level', einheiten: 'Level', kopf: 'Level', besprechung: 'Levelinfo',
    naechste: 'Nächstes Level', starten: 'Level starten', stufen: ['Gemütlich', 'Flink', 'Blitz'],
  },
  missionen: [
    level({
      id: 'inseln', name: 'Abendrot-Inseln', ort: 'Abendrot', level: inseln, patch: {}, zeit: 120, punkte: 3600,
      text: 'Fähre, Sprungkissen, Förderband und Drehbalken – bis hinauf zum Portal auf dem Gipfel.',
    }),
    level({
      id: 'wolken', name: 'Wolkenbrücken', ort: 'Mittag', level: wolken, zeit: 60, punkte: 3400,
      text: 'Hängebrücken und Wolkenfähren. Der Bröckelsteg hält nicht lange – nicht stehen bleiben!',
      patch: {
        level: wolken,
        world: {
          ground: 'lib:gras_wild', fogColor: 0xcfe3f2,
          sky: { hdri: 'lib:mittag_wolken', intensity: 1, rotateY: 40 },
          light: { elevation: 42, azimuth: 140, color: 0xfff2dc, intensity: 3.6, exposure: 1, fog: 0.25 },
        },
      },
    }),
    level({
      id: 'turm', name: 'Sternturm', ort: 'Dämmerung', level: turm, zeit: 50, punkte: 3400,
      text: 'Anderthalb Runden Wendeltreppe um die Felssäule. Der letzte Stern liegt oben auf einem Drehbalken.',
      patch: {
        level: turm,
        world: {
          ground: 'lib:fels_bemoost', fogColor: 0x8e7aa6,
          sky: { hdri: 'lib:abendrot', intensity: 0.5, rotateY: 30 },
          light: { elevation: 7, azimuth: 60, color: 0xff8a5c, intensity: 3.2, exposure: 0.8, fog: 0.5 },
        },
      },
    }),
  ],
})
