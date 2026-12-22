// Rallye: Zeitformat und Zieleinlauf (ohne DOM und three – läuft auch in node, tests/rally.mjs)
import { ergebnis } from '../ergebnis.js'

export const clock = (t) => Math.floor(t / 60) + ':' + (t % 60).toFixed(2).padStart(5, '0')

// rallyEnde({ time, hits, penalty, name, best, eligible }) → { ergebnis, title, text }
//   time = Fahrzeit + Strafsekunden, best = Bestzeit in s (nach dem Eintragen dieser Fahrt) oder null,
//   eligible = false: Fahrwerte geändert, die Zeit zählt nicht als Bestzeit.
export function rallyEnde({ time, hits, penalty, name, best, eligible }) {
  return {
    ergebnis: ergebnis(true, 'ziel', [
      { name: 'Zeit', wert: clock(time) },
      { name: 'Bestzeit', wert: eligible && best != null ? clock(best) : null },
      { name: 'Kontakte', wert: hits },
      { name: 'Strafe', wert: '+' + penalty + ' s' },
      { name: 'Wertung', wert: eligible ? 'Bestzeit-Wertung' : 'Training' },
    ]),
    title: clock(time),
    text:
      name +
      ' · ' +
      hits +
      ' Kontakte · +' +
      penalty +
      ' s · ' +
      (eligible ? 'Bestzeit ' + clock(best) : 'Training mit geänderten Fahrwerten'),
  }
}
