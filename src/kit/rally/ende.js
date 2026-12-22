// Rallye: Zeitformat und Zieleinlauf (ohne DOM und three – läuft auch in node, tests/rally.mjs)
import { ergebnis } from '../ergebnis.js'
import { kurz } from '../rekorde.js'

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

// rallyBestzeit(rek, record) – Bestzeit und Zwischenzeiten einer Prüfung im Kit-Spielstand (rek = rekordeFuer(hud, slug)).
//   record = der alte localStorage-Schlüssel 'pass17:v3:<slug>:[…]' ({ time, splits }); er wird einmal übernommen und bleibt stehen.
//   Neu: rekorde['pruefung:<kurz(record)>'] = Zeit, zwischenzeiten['pruefung:<kurz(record)>'] = [Sektor 1, Sektor 2].
//   → { best() → { time, splits } | null, melde(time, splits) → { neu, alt } }
export function rallyBestzeit(rek, record) {
  const key = 'pruefung:' + kurz(record)
  const lies = (t) => {
    const it = JSON.parse(t)
    return it?.time > 0 && Array.isArray(it.splits) ? it : undefined
  }
  if (rek.uebernehmeAlt([{ schluessel: record, nach: ['rekorde', key], lese: (t) => lies(t)?.time }]).length) {
    try {
      rek.speicher.set(['zwischenzeiten', key], lies(localStorage.getItem(record)).splits)
    } catch {}
  }
  return {
    best() {
      const time = rek.bestwert(key)
      if (time === null) return null
      const splits = rek.speicher.get(['zwischenzeiten', key], [])
      return { time, splits: Array.isArray(splits) ? splits.filter(Number.isFinite) : [] }
    },
    melde(time, splits) {
      const r = rek.rekord(key, time, { besser: 'kleiner' })
      if (r.neu && !rek.probe) rek.speicher.set(['zwischenzeiten', key], [...splits])
      return r
    },
  }
}
