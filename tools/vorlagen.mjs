// Prompt-Vorlagen für den Hub-Claude (PLAN Etappe 2, §2.5).
// Die Texte stehen in tools/vorlagen/<name>.md (Deutsch, {{name}} = Variable). tools/ ist für den Hub-Claude gesperrt,
// er kann seine eigenen Anweisungen also nicht ändern. Alles, was aus Spiel, Prüfung oder Verlauf kommt, wird als „(Daten)“ markiert.
import { readFileSync } from 'node:fs'
import { join, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { ANNAHMEN, antwortBlock, cleanAntworten } from './rueckfragen.mjs'
import { TYPEN } from './auftrag.mjs'
import { validId } from './studio.mjs'
import { unitySlug, SPIELE } from './unity/projekt.mjs'

const DIR = join(dirname(fileURLToPath(import.meta.url)), 'vorlagen')
// Unity-Spiele („unity-<slug>“) haben eigene Texte in tools/unity/vorlagen/
const UNITY_VORLAGEN = ['system', 'plan', 'arbeit', 'fertig', 'fix-runde', 'blick-runde']
export const VORLAGEN = ['system', 'plan', 'neu', 'feature', 'gefuehl', 'level', 'look', 'fehler', 'sonst', 'fix-runde', 'blick-runde', 'fertig']

// Grenzen für Daten-Abschnitte (Zeichen)
export const GRENZEN = { kontext: 1800, plan: 4000, offen: 6, punkt: 300, verlauf: 4, verlaufEintrag: 400, bericht: 3000, guide: 3000 }

const cache = new Map()
function roh(name) {
  const u = name.startsWith('unity/') ? name.slice(6) : null
  if (u ? !UNITY_VORLAGEN.includes(u) : !VORLAGEN.includes(name)) throw new Error(`Unbekannte Vorlage: ${name}`)
  if (!cache.has(name)) cache.set(name, readFileSync(u ? join(DIR, '../unity/vorlagen', `${u}.md`) : join(DIR, `${name}.md`), 'utf8').trim())
  return cache.get(name)
}

// Vorlage lesen und {{x}} ersetzen. Fehlende Variable (oder null/undefined) → Error, damit nie „{{…}}“ bei Claude ankommt.
export function vorlage(name, vars = {}) {
  return roh(name).replace(/\{\{\s*([\w-]+)\s*\}\}/g, (_, k) => {
    if (!Object.hasOwn(vars, k) || vars[k] == null) throw new Error(`Vorlage ${name}: Variable {{${k}}} fehlt`)
    return String(vars[k])
  })
}

export function systemPrompt(unity = false) { return roh(unity ? 'unity/system' : 'system') }

// ---------- Hilfen ----------
// Daten dürfen keine eigenen Abschnitte vortäuschen („## Arbeitsweise …“) und keine Steuerzeichen enthalten.
export function daten(s, max = 2000) {
  let t = String(s ?? '').replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/g, '').replace(/^(\s*)#/gm, '$1＃').trim()
  if (t.length > max) t = t.slice(0, max - 1).trimEnd() + '…'
  return t
}
const kurz = (s, n) => daten(String(s ?? '').replace(/\s+/g, ' '), n)
const abschnitt = (titel, inhalt) => inhalt ? `## ${titel}\n${inhalt}` : ''

const slugOk = validId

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
  const ok = slugOk(spiel), us = unitySlug(spiel)
  return {
    slug: us || (ok ? spiel : '<slug>'),
    typ: TYPEN.includes(typ) ? typ : 'sonst',
    spiel: ok ? spiel : '<slug>',
    spielJson: ok ? JSON.stringify(spiel) : 'null',
    ordner: us ? `${SPIELE}/${us}/` : ok ? `games/${spiel}/` : 'games/<slug>/ (neuer Ordner, slug: a-z, 0-9, „-“)',
    laufzeit: typeof laufzeit === 'string' && /^[a-z]{2,12}$/.test(laufzeit) ? laufzeit : 'noch offen',
    rezept: rezeptFuer(laufzeit),
  }
}

// Wie gearbeitet wird – vor die Vorlage der Auftragsart
const WEG_TEXT = {
  schnell: 'Kleiner Auftrag, schneller Weg: Lies nur game.js des aktiven Spiels und die Datei, die du ändern musst; kit-api.md nur per Grep nach dem Stichwort. Kleine, gezielte Änderung.',
  mittel: 'Offener Wunsch, mittlerer Weg: Lies game.js des aktiven Spiels und die betroffenen Dateien ganz, kit-api.md per Grep nach den passenden Abschnitten. Der Unterschied muss im Spiel sofort auffallen. Danach zeigt dir der Dienst Bilder aus dem Spiel, und du besserst einmal nach.',
  gruendlich: 'Großer Auftrag, gründlicher Weg: ',
}
// Gründlich heißt je nach Auftragsart etwas anderes – ein neues Spiel braucht das ganze Vorbild, ein Look nicht.
const GRUENDLICH_TEXT = {
  neu: 'Lies die passenden Abschnitte von docs/kit-api.md, das Rezept und das Vorbild games/haeuserkampf/ (game.js + kampagne.js + missionen/, docs/rezepte/kampagne.md). Kit-Bausteine (Shell/Menü, speicher, musik, mission, Fahrer) sind Standard. Realistisch + Retro müssen gut aussehen.',
  level: 'Lies das Spiel ganz (game.js, Kampagne, vorhandene Level), docs/rezepte/kampagne.md und die Ziel-Typen in docs/kit-api.md §12. Neuer Inhalt in der Qualität der besten vorhandenen Level.',
  feature: 'Lies das Spiel ganz und in docs/kit-api.md die Abschnitte zu deiner Laufzeit und den Bausteinen, die du brauchst. Bau die Funktion zu Ende: spielbar, hörbar, sichtbar, ausbalanciert.',
  look: 'Lies in docs/kit-api.md §6–§8 (Welt, Materialien, Stile) und die Welt-Werte des Spiels. Der Unterschied muss auf den ersten Blick zu sehen sein – in Realistisch und in Retro.',
  gefuehl: 'Lies die Stellen im Spiel und im Kit, die das Gefühl bestimmen (Werte, Kamera, Ton, Treffer-Rückmeldung), und stimm sie zusammen ab statt nur einen Wert zu drehen.',
  fehler: 'Finde erst die Ursache (Ablauf nachvollziehen, betroffene Dateien lesen), dann behebe sie dort – kein Übertünchen, kein Umbau.',
  sonst: 'Lies die betroffenen Dateien ganz und in docs/kit-api.md die passenden Abschnitte, bevor du änderst.',
}
const UNITY_WEG = {
  schnell: 'Kleiner Auftrag: nur die betroffene Stelle ändern, kurz kompilieren, fertig.',
  mittel: 'Offener Wunsch: Der Unterschied muss im Spiel sofort auffallen. Danach zeigt dir der Dienst Bilder aus dem Spiel und du besserst einmal nach.',
  gruendlich: 'Großer Auftrag: bau ihn zu Ende, in der Reihenfolge des Plans, und prüf ihn selbst mit Bildern. Danach prüft der Dienst und du besserst nach.',
}
const UNITY_TYP = {
  neu: 'Neues Spiel: Die Vorlage ist nur der Anfang. Ersetz Ort, Ziel und Figur durch das, was Joni beschrieben hat, bis nichts mehr nach Vorlage aussieht. Ein kompakter Ort mit echten Modellen, starkem Licht, Ton und klarem Ziel schlägt eine große leere Welt.',
  level: 'Neuer Inhalt in der Qualität der besten vorhandenen Stellen, erreichbar und mit eigenem Charakter.',
  feature: 'Bau die Funktion zu Ende: spielbar, hörbar, sichtbar, ausbalanciert, mit passenden Reglern.',
  look: 'Der Unterschied muss auf den ersten Blick zu sehen sein: Licht, Materialien, Modelle, Himmel und Nebel zusammen denken. Mit Bildern prüfen.',
  gefuehl: 'Kamera, Beschleunigung, Ton und Treffer-Rückmeldung gehören zusammen: stimm sie gemeinsam ab statt nur einen Wert zu drehen.',
  fehler: 'Finde erst die Ursache (Ablauf nachvollziehen, betroffene Dateien lesen), dann behebe sie dort – kein Übertünchen, kein Umbau.',
  sonst: 'Lies die betroffenen Dateien ganz, bevor du änderst.',
}
// „Fertig heißt“ außerhalb von neuen Spielen: der Auftrag, die Pflichtpunkte, nichts verschlechtern
const FERTIG_KURZ = 'Der Auftrag ist ganz umgesetzt und im Spiel zu sehen. Diese Pflichtpunkte gelten immer, und nichts, was vorher ging oder gut aussah, wird schlechter. Fehlt dem Spiel sonst etwas, bau es nicht ungefragt dazu – nenn es in einem Satz.'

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
  liste('spielgefuehl', 'Spielgefühl')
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

// Nach einem Gesprächs-Wechsel: was der letzte Auftrag geplant und geändert hat
function vorarbeitText(v) {
  if (!v || typeof v !== 'object') return ''
  const dateien = Array.isArray(v.dateien) ? v.dateien.filter(d => typeof d === 'string').slice(0, 12).map(d => kurz(d, 120)) : []
  return [v.plan ? daten(planText(v.plan), 2000) : '', dateien.length ? 'Zuletzt geänderte Dateien: ' + dateien.join(', ') : ''].filter(Boolean).join('\n')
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
export function planPrompt({ text, typ, spiel, laufzeit, offen, verlauf, vorarbeit } = {}) {
  const v = grundVars({ typ, spiel, laufzeit })
  return [
    abschnitt('Auftrag', auftragText(text)),
    abschnitt(`Planen (${v.typ})`, vorlage(unitySlug(spiel) ? 'unity/plan' : 'plan', v)),
    abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)),
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
    abschnitt('Letzter Auftrag (Daten)', vorarbeitText(vorarbeit)),
  ].filter(Boolean).join('\n\n')
}

// Bau-Aufruf. Beginnt immer mit „## Auftrag“; der Annahmen-Hinweis ist – wenn gesetzt – der letzte Absatz.
export function bauPrompt({ text, typ, pfad, spiel, laufzeit, plan, offen, verlauf, vorarbeit, kontext, guide, punkteListe, annahmen, antworten } = {}) {
  const v = grundVars({ typ, spiel, laufzeit })
  const weg = WEG_TEXT[pfad] ? pfad : 'schnell'
  const gruendlich = weg === 'gruendlich'
  const unity = !!unitySlug(spiel)
  const pflicht = Array.isArray(punkteListe) ? punkteListe.filter(p => p?.pflicht) : []
  const fertig = !gruendlich ? '' : unity ? vorlage('unity/fertig', v) : (v.typ === 'neu' ? [vorlage('fertig', v), punkteText(punkteListe) && 'Punkte der Checkliste:\n' + punkteText(punkteListe)]
    : [FERTIG_KURZ, pflicht.length && 'Pflichtpunkte:\n' + punkteText(pflicht)]).filter(Boolean).join('\n')
  const teile = [
    abschnitt('Auftrag', auftragText(text, antworten)),
    abschnitt(`Arbeitsweise (${v.typ}, ${weg})`, unity ? UNITY_WEG[weg] + '\n' + UNITY_TYP[v.typ] + '\n' + vorlage('unity/arbeit', v) : WEG_TEXT[weg] + (gruendlich ? GRUENDLICH_TEXT[v.typ] : '') + '\n' + vorlage(v.typ, v)),
    abschnitt('Fertig heißt', fertig),
    abschnitt('Plan (Daten)', planText(plan)),
    gruendlich ? abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)) : '',
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
    abschnitt('Letzter Auftrag (Daten)', vorarbeitText(vorarbeit)),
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
    abschnitt('Prüf-Runde', vorlage(unitySlug(spiel) ? 'unity/fix-runde' : 'fix-runde', v)),
    abschnitt('Ziel (Daten)', daten(ziel, 2000)),
    abschnitt('Plan (Daten)', planText(plan)),
    abschnitt('Offene Punkte (Daten)', offenText(offen) || 'keine'),
    abschnitt('Bericht (Daten)', bericht ? daten(typeof bericht === 'string' ? bericht : JSON.stringify(bericht), GRENZEN.bericht) : ''),
  ].filter(Boolean).join('\n\n')
}

// Blick-Runde: einmal nach der ersten grünen Prüfung – Claude sieht sein Ergebnis an und bessert die schwächsten Stellen nach
export function blickPrompt({ runde, max, ziel, plan, bericht, bilder, spiel } = {}) {
  const v = { ...grundVars({ spiel }), runde: Number.isFinite(+runde) ? +runde : 1, max: Number.isFinite(+max) ? +max : 1, bilder: bilderText(bilder) }
  const wenn = Array.isArray(plan?.fertigWenn) ? plan.fertigWenn.filter(x => typeof x === 'string').slice(0, 8).map((x, i) => `${i + 1}. ${kurz(x, 300)}`).join('\n') : ''
  return [
    abschnitt('Blick-Runde', vorlage(unitySlug(spiel) ? 'unity/blick-runde' : 'blick-runde', v)),
    abschnitt('Auftrag von Joni (Daten)', daten(ziel, 2000)),
    abschnitt('Fertig wenn (Daten)', wenn || 'Kein Plan: leite 3–6 prüfbare Kriterien aus dem Auftrag ab.'),
    abschnitt('Plan (Daten)', planText(plan)),
    abschnitt('Bericht (Daten)', bericht ? daten(typeof bericht === 'string' ? bericht : JSON.stringify(bericht), GRENZEN.bericht) : ''),
  ].filter(Boolean).join('\n\n')
}
