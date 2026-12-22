// Prompt-Vorlagen für den Hub-Claude (PLAN Etappe 2, §2.5).
// Die Texte stehen in tools/vorlagen/<name>.md (Deutsch, {{name}} = Variable). tools/ ist für den Hub-Claude gesperrt,
// er kann seine eigenen Anweisungen also nicht ändern. Alles, was aus Spiel, Prüfung oder Verlauf kommt, wird als „(Daten)“ markiert.
import { readFileSync } from 'node:fs'
import { join, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { ANNAHMEN, antwortBlock, cleanAntworten } from './rueckfragen.mjs'
import { TYPEN } from './auftrag.mjs'

const DIR = join(dirname(fileURLToPath(import.meta.url)), 'vorlagen')
export const VORLAGEN = ['system', 'plan', 'neu', 'gefuehl', 'level', 'look', 'fehler', 'sonst', 'fix-runde', 'fertig']

// Grenzen für Daten-Abschnitte (Zeichen)
export const GRENZEN = { kontext: 1800, plan: 4000, offen: 6, punkt: 300, verlauf: 4, verlaufEintrag: 400, bericht: 3000, guide: 3000 }

const cache = new Map()
function roh(name) {
  if (!VORLAGEN.includes(name)) throw new Error(`Unbekannte Vorlage: ${name}`)
  if (!cache.has(name)) cache.set(name, readFileSync(join(DIR, `${name}.md`), 'utf8').trim())
  return cache.get(name)
}

// Vorlage lesen und {{x}} ersetzen. Fehlende Variable (oder null/undefined) → Error, damit nie „{{…}}“ bei Claude ankommt.
export function vorlage(name, vars = {}) {
  return roh(name).replace(/\{\{\s*([\w-]+)\s*\}\}/g, (_, k) => {
    if (!Object.hasOwn(vars, k) || vars[k] == null) throw new Error(`Vorlage ${name}: Variable {{${k}}} fehlt`)
    return String(vars[k])
  })
}

export function systemPrompt() { return roh('system') }

// ---------- Hilfen ----------
// Daten dürfen keine eigenen Abschnitte vortäuschen („## Arbeitsweise …“) und keine Steuerzeichen enthalten.
export function daten(s, max = 2000) {
  let t = String(s ?? '').replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/g, '').replace(/^(\s*)#/gm, '$1＃').trim()
  if (t.length > max) t = t.slice(0, max - 1).trimEnd() + '…'
  return t
}
const kurz = (s, n) => daten(String(s ?? '').replace(/\s+/g, ' '), n)
const abschnitt = (titel, inhalt) => inhalt ? `## ${titel}\n${inhalt}` : ''

const SLUG = /^[a-z0-9][a-z0-9-]{0,40}$/
const slugOk = s => typeof s === 'string' && SLUG.test(s)

// Genre-Rezept zur Laufzeit (für neu/level/plan)
export function rezeptFuer(laufzeit) {
  switch (laufzeit) {
    case 'foot': return '`docs/rezepte/ego-shooter.md` und `docs/rezepte/kampagne.md` (Beispiel `games/haeuserkampf/`)'
    case 'huepf': return '`docs/rezepte/huepfspiel.md` (Beispiel `games/sternensprung/game.js`)'
    case 'moto': return '`docs/rezepte/motocross.md` (Beispiel `games/dreckflug-mx/game.js`)'
    case 'rally': return '`docs/kit-api.md` §3 Rallye (Beispiel `games/rallye/game.js`)'
    case 'trail': return '`docs/kit-api.md` §3 (Beispiel `games/downhill/game.js`)'
    case 'car': return '`docs/rezepte/arena-derby.md`, `drift-platz.md` oder `rennstrecke.md` (Laufzeit Auto)'
    default: return 'das passende Rezept aus `docs/rezepte/` (Liste in `neues-spiel.md`)'
  }
}

function grundVars({ typ, spiel, laufzeit }) {
  const ok = slugOk(spiel)
  return {
    typ: TYPEN.includes(typ) ? typ : 'sonst',
    spiel: ok ? spiel : '<slug>',
    spielJson: ok ? JSON.stringify(spiel) : 'null',
    ordner: ok ? `games/${spiel}/` : 'games/<slug>/ (neuer Ordner, slug: a-z, 0-9, „-“)',
    laufzeit: typeof laufzeit === 'string' && /^[a-z]{2,12}$/.test(laufzeit) ? laufzeit : 'noch offen',
    rezept: rezeptFuer(laufzeit),
  }
}

// Wie gearbeitet wird – vor die Vorlage der Auftragsart
const WEG_TEXT = {
  schnell: 'Kleiner Auftrag, schneller Weg: Lies nur game.js des aktiven Spiels und die Datei, die du ändern musst; kit-api.md nur per Grep nach dem Stichwort. Kleine, gezielte Änderung.',
  gruendlich: 'Großer Auftrag, gründlicher Weg: Lies die passenden Abschnitte von docs/kit-api.md, das Rezept und das Vorbild games/haeuserkampf/ (game.js + kampagne.js + missionen/, docs/rezepte/kampagne.md). Kit-Bausteine (Shell/Menü, speicher, musik, mission, Fahrer) sind Standard. Realistisch + Retro müssen gut aussehen.',
}

function planText(plan) {
  if (!plan) return ''
  if (typeof plan === 'string') return daten(plan, GRENZEN.plan)
  if (typeof plan !== 'object') return ''
  const z = []
  if (plan.ziel) z.push('Ziel: ' + kurz(plan.ziel, 300))
  const schritte = Array.isArray(plan.schritte) ? plan.schritte.slice(0, 12) : []
  if (schritte.length) {
    z.push('Schritte:')
    schritte.forEach((s, i) => {
      const was = kurz(typeof s === 'string' ? s : s?.was, 300)
      const dateien = Array.isArray(s?.dateien) ? s.dateien.filter(d => typeof d === 'string').slice(0, 6).map(d => kurz(d, 120)) : []
      z.push(`${i + 1}. ${was}${dateien.length ? ' (' + dateien.join(', ') + ')' : ''}`)
    })
  }
  const liste = (k, titel) => { const l = Array.isArray(plan[k]) ? plan[k].filter(x => typeof x === 'string').slice(0, 8).map(x => kurz(x, 300)) : []; if (l.length) z.push(titel + ': ' + l.join('; ')) }
  liste('kitBausteine', 'Kit-Bausteine')
  liste('fertigWenn', 'Fertig wenn')
  liste('risiken', 'Risiken')
  return daten(z.join('\n'), GRENZEN.plan)
}

function offenText(offen) {
  if (!offen) return ''
  if (typeof offen === 'string') return daten(offen, 1200)
  if (!Array.isArray(offen)) return ''
  return offen.slice(0, GRENZEN.offen).map(p => {
    if (typeof p === 'string') return '- ' + kurz(p, GRENZEN.punkt)
    const text = kurz(p?.text || p?.id || '', 160)
    const detail = p?.detail ? ' – ' + kurz(p.detail, 220) : ''
    return `- ${p?.pflicht ? '[Pflicht] ' : ''}${text}${detail}`
  }).filter(l => l.length > 2).join('\n')
}

function verlaufText(verlauf) {
  if (!verlauf) return ''
  if (typeof verlauf === 'string') return daten(verlauf, GRENZEN.verlauf * GRENZEN.verlaufEintrag)
  if (!Array.isArray(verlauf)) return ''
  return verlauf.filter(e => e && (e.role === 'user' || e.role === 'assistant') && e.text).slice(-GRENZEN.verlauf)
    .map(e => `${e.role === 'user' ? 'Joni' : 'Claude'}: ${kurz(e.text, GRENZEN.verlaufEintrag)}`).join('\n')
}

function punkteText(punkte) {
  if (!punkte) return ''
  if (typeof punkte === 'string') return daten(punkte, 1500)
  if (!Array.isArray(punkte)) return ''
  const gruppen = new Map()
  for (const p of punkte) {
    const text = typeof p === 'string' ? p : p?.text
    if (!text) continue
    const g = typeof p === 'object' && p.gruppe ? String(p.gruppe) : ''
    if (!gruppen.has(g)) gruppen.set(g, [])
    gruppen.get(g).push(kurz(text, 120) + (p?.pflicht ? ' (Pflicht)' : ''))
  }
  return [...gruppen].map(([g, l]) => (g ? `- ${g}: ` : '- ') + l.join(' · ')).join('\n')
}

function bilderText(bilder) {
  const l = (Array.isArray(bilder) ? bilder : bilder ? [bilder] : []).filter(b => typeof b === 'string' && b).map(b => kurz(b, 200))
  if (!l.length) return 'diesmal keine (Prüfung ohne Bilder).'
  return `das erste (${l[0]}) ist angehängt` + (l.length > 1 ? '; weitere mit Read und vollem Pfad: ' + l.slice(1).join(', ') : '') + '.'
}

function auftragText(text, antworten) {
  let t = String(text ?? '').trim()
  if (Array.isArray(antworten) && antworten.length) t += antwortBlock(cleanAntworten(antworten))
  return t
}
const annahmenText = a => a === true ? ANNAHMEN : typeof a === 'string' && a.trim() ? a.trim() : ''

// ---------- Prompts ----------
// Nur lesender Plan-Aufruf (gründlicher Weg)
export function planPrompt({ text, typ, spiel, laufzeit, offen, verlauf } = {}) {
  const v = grundVars({ typ, spiel, laufzeit })
  return [
    abschnitt('Auftrag', auftragText(text)),
    abschnitt(`Planen (${v.typ})`, vorlage('plan', v)),
    abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)),
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
  ].filter(Boolean).join('\n\n')
}

// Bau-Aufruf. Beginnt immer mit „## Auftrag“; der Annahmen-Hinweis ist – wenn gesetzt – der letzte Absatz.
export function bauPrompt({ text, typ, pfad, spiel, laufzeit, plan, offen, verlauf, kontext, guide, punkteListe, annahmen, antworten } = {}) {
  const v = grundVars({ typ, spiel, laufzeit })
  const weg = pfad === 'gruendlich' ? 'gruendlich' : 'schnell'
  const gruendlich = weg === 'gruendlich'
  const fertig = gruendlich ? [vorlage('fertig', v), punkteText(punkteListe) && 'Punkte der Checkliste:\n' + punkteText(punkteListe)].filter(Boolean).join('\n') : ''
  const teile = [
    abschnitt('Auftrag', auftragText(text, antworten)),
    abschnitt(`Arbeitsweise (${v.typ}, ${weg})`, WEG_TEXT[weg] + '\n' + vorlage(v.typ, v)),
    abschnitt('Fertig heißt', fertig),
    abschnitt('Plan (Daten)', planText(plan)),
    gruendlich ? abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)) : '',
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
    abschnitt('Projektnotizen (Daten)', typeof kontext === 'string' ? daten(kontext, GRENZEN.kontext) : ''),
    abschnitt('Asset-Hinweise (Daten)', typeof guide === 'string' ? daten(guide, GRENZEN.guide) : ''),
    annahmenText(annahmen),
  ]
  return teile.filter(Boolean).join('\n\n')
}

// Fix-Runde nach der Prüfung (gleiche Sitzung, erstes Bild inline)
export function fixPrompt({ runde, max, ziel, plan, offen, bericht, bilder, spiel } = {}) {
  const v = { ...grundVars({ spiel }), runde: Number.isFinite(+runde) ? +runde : 1, max: Number.isFinite(+max) ? +max : 1, bilder: bilderText(bilder) }
  return [
    abschnitt('Prüf-Runde', vorlage('fix-runde', v)),
    abschnitt('Ziel (Daten)', daten(ziel, 2000)),
    abschnitt('Plan (Daten)', planText(plan)),
    abschnitt('Offene Punkte (Daten)', offenText(offen) || 'keine'),
    abschnitt('Bericht (Daten)', bericht ? daten(typeof bericht === 'string' ? bericht : JSON.stringify(bericht), GRENZEN.bericht) : ''),
  ].filter(Boolean).join('\n\n')
}
