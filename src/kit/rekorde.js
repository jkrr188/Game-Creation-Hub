// Bestwerte der Laufzeiten ohne Kampagne (Trail, Rallye, Hüpf) im Kit-Spielstand 'spielwerk-save:<slug>' unter rekorde.<key>.
// Mit Hub-Rahmen (hud.shell) teilen sie sich Speicher und Fortschritt mit dem Menü; ohne (Node-Tests) legen sie eigene an.
//
//   const rek = rekordeFuer(hud, slug)
//   rek.uebernehmeAlt([{ schluessel: 'alter-key', nach: ['rekorde', 'zeit:abc'], lese: Number }])   (einmalig je Schlüssel)
//   rek.rekord('zeit:abc', 83.4, { besser: 'kleiner' })  →  { neu, alt, best }
//
// Probespiel (hud.shell.probe): rekord() vergleicht nur und speichert nichts.
import { createFortschritt, createSpeicher } from './speicher.js'

export function rekordeFuer(hud, slug) {
  const shell = hud?.shell || null
  const speicher = shell?.speicher || createSpeicher(String(slug || 'spiel'))
  const f = shell?.fortschritt || createFortschritt(speicher, null)
  const besserAls = (wert, alt, besser) => alt === null || (besser === 'kleiner' ? wert < alt : wert > alt)
  return {
    speicher,
    get probe() { return !!shell?.probe },
    uebernehmeAlt: liste => speicher.uebernehmeAlt(liste),
    bestwert: key => f.bestwert(key),
    /** rekord(key, wert, { besser }) → { neu, alt, best }: neu auch beim ersten Wert; alt = Bestwert vorher (oder null),
     *  best = Bestwert danach. Nur endliche Zahlen zählen. */
    rekord(key, wert, { besser = 'groesser' } = {}) {
      let r
      if (shell?.probe) { const alt = f.bestwert(key); r = { neu: Number.isFinite(wert) && besserAls(wert, alt, besser), alt } }
      else r = f.rekord(key, wert, { besser })
      return { ...r, best: r.neu ? wert : r.alt }
    },
  }
}

/** kurz(text) → 8 Hex-Zeichen (FNV-1a): kurzer, fester Schlüssel aus langen Streckenangaben. */
export function kurz(text) {
  let h = 0x811c9dc5
  const s = String(text)
  for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 0x01000193) >>> 0 }
  return h.toString(16).padStart(8, '0')
}
