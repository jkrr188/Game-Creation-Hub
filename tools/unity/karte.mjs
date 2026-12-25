// Karte eines Spiels für den Hub-Claude: je C#-Datei eine Zeile (Größe, Klasse, Zweck). Ein ausgewachsenes Spiel hat über 600 KB Code,
// alles zu lesen kostet Minuten und füllt das Gespräch. Mit der Karte liest er nur, was der Auftrag betrifft.
import { readFileSync, readdirSync } from 'node:fs'
import { join, relative, sep } from 'node:path'

const ZEILE = 170, GESAMT = 13000
const einzeilig = t => t.replace(/<see cref="([^"]+)"\s*\/>/g, '$1').replace(/<[^>]+>/g, '').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/\s+/g, ' ').trim()

// Zweck einer Datei: Kommentar direkt über der ersten Klasse, sonst die Kommentare ganz oben → { name, zweck }
export function zweck(code) {
  const l = code.split('\n'), k = l.findIndex(z => /^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|static|sealed|abstract|partial|readonly)\s+)*(?:class|struct|enum|interface)\s+\w+/.test(z))
  const name = k < 0 ? '' : l[k].match(/\b(?:class|struct|enum|interface)\s+(\w+)/)[1], text = []
  for (let i = k - 1; i >= 0 && /^\s*(\/\/|\[)/.test(l[i]); i--) if (!/^\s*\[/.test(l[i])) text.unshift(l[i])
  if (!text.length) for (const z of l) { if (/^\s*\/\//.test(z)) text.push(z); else if (z.trim()) break }
  return { name, zweck: einzeilig(text.map(z => z.replace(/^\s*\/{2,}\s?/, '')).join(' ')) }
}

// spiel = Beschreibung aus projekt.mjs → Text (höchstens GESAMT Zeichen), leer ohne C#-Dateien
export function karte(spiel) {
  const dateien = []
  const lauf = d => {
    let l; try { l = readdirSync(d, { withFileTypes: true }) } catch { return }
    for (const e of l) {
      if (e.name.startsWith('.') || e.name === 'Erzeugt') continue
      const p = join(d, e.name)
      if (e.isDirectory()) lauf(p); else if (e.name.endsWith('.cs')) try { dateien.push({ pfad: relative(spiel.ordner, p).split(sep).join('/'), code: readFileSync(p, 'utf8') }) } catch { }
    }
  }
  lauf(spiel.ordner)
  if (!dateien.length) return ''
  const z = dateien.sort((a, b) => a.pfad.localeCompare(b.pfad)).map(({ pfad, code }) => {
    const { name, zweck: t } = zweck(code), kopf = `${pfad} (${Math.max(1, Math.round(code.length / 1024))} KB)`
    const s = kopf + (name && !pfad.endsWith('/' + name + '.cs') && pfad !== name + '.cs' ? ` ${name}` : '') + (t ? ': ' + t : '')
    return s.length > ZEILE ? s.slice(0, ZEILE - 1).trimEnd() + '…' : s
  })
  const szenen = spiel.szenen?.length ? `Szenen: ${spiel.szenen.map(s => s.id).join(', ')}. Beim Ausprobieren nur die betroffene bauen: node tools/unity/hub.mjs fotos ${spiel.slug} <szene>\n` : ''
  let t = szenen, n = 0
  for (const s of z) { if (t.length + s.length + 1 > GESAMT) break; t += s + '\n'; n++ }
  return (t + (n < z.length ? `… und ${z.length - n} weitere Dateien (Glob)` : '')).trim()
}
