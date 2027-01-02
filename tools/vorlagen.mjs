// Prompt-Vorlagen für den Hub-Claude (PLAN Etappe 2, §2.5).
// Die Texte stehen in tools/unity/vorlagen/<name>.md (Deutsch, {{name}} = Variable). tools/ ist für den Hub-Claude gesperrt,
// er kann seine eigenen Anweisungen also nicht ändern. Alles, was aus Spiel, Prüfung oder Verlauf kommt, wird als „(Daten)“ markiert.
import { readFileSync } from 'node:fs'
import { join, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { ANNAHMEN, antwortBlock, cleanAntworten } from './rueckfragen.mjs'
import { TYPEN } from './auftrag.mjs'
import { unitySlug, SPIELE } from './unity/projekt.mjs'

const DIR = join(dirname(fileURLToPath(import.meta.url)), 'unity/vorlagen')
export const VORLAGEN = ['system', 'plan', 'arbeit', 'fertig', 'fix-runde', 'fort-runde', 'blick-runde', 'live', 'helfer', 'schwarm']

// Grenzen für Daten-Abschnitte (Zeichen)
export const GRENZEN = { kontext: 1800, plan: 4000, offen: 6, punkt: 300, verlauf: 4, verlaufEintrag: 400, bericht: 3000, karte: 21000, modelle: 2500 }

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
// Helfer (claude --agents): bauen gleichzeitig je einen Teil. Bash erlaubt der Dienst nur für hub.mjs; damit sehen sie ihre Modelle selbst an. Unity starten sie nicht: das geht nur einmal zur gleichen Zeit.
export const helfer = () => ({ helfer: { description: 'Baut einen klar abgegrenzten Teil eines Auftrags (eigene Dateien: C#, Modell-Skripte, Daten) nach vorgegebenen Namen. Immer mehrere gleichzeitig starten.', prompt: roh('helfer'), tools: ['Read', 'Glob', 'Grep', 'Edit', 'Write', 'Bash'] } })

// ---------- Hilfen ----------
// Daten dürfen keine eigenen Abschnitte vortäuschen („## Arbeitsweise …“) und keine Steuerzeichen enthalten.
export function daten(s, max = 2000) {
  let t = String(s ?? '').replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\u007f]/g, '').replace(/^(\s*)#/gm, '$1＃').trim()
  if (t.length > max) t = t.slice(0, max - 1).trimEnd() + '…'
  return t
}
const kurz = (s, n) => daten(String(s ?? '').replace(/\s+/g, ' '), n)
const abschnitt = (titel, inhalt) => inhalt ? `## ${titel}\n${inhalt}` : ''

function grundVars({ typ, spiel }) {
  const slug = unitySlug(spiel)
  if (!slug) throw new Error('Kein Unity-Spiel: ' + spiel)
  return { slug, typ: TYPEN.includes(typ) ? typ : 'sonst', spielJson: JSON.stringify(spiel), ordner: `${SPIELE}/${slug}/` }
}

// Wie gearbeitet wird – vor die Vorlage der Auftragsart
const WEG_TEXT = {
  schnell: 'Kleiner Auftrag: nur die betroffene Stelle ändern, kurz kompilieren, fertig.',
  mittel: 'Offener Wunsch: Der Unterschied muss im Spiel sofort auffallen. Danach zeigt dir der Dienst Bilder aus dem Spiel und du besserst einmal nach.',
  gruendlich: 'Großer Auftrag: bau ihn zu Ende, in der Reihenfolge des Plans, und prüf ihn selbst mit Bildern. Danach prüft der Dienst und du besserst nach.',
}
const TYP_TEXT = {
  neu: 'Neues Spiel: Die Vorlage ist nur der Anfang. Ersetz Ort, Ziel und Figur durch das, was Joni beschrieben hat, bis nichts mehr nach Vorlage aussieht. Ein kompakter Ort mit echten Modellen, starkem Licht, Ton und klarem Ziel schlägt eine große leere Welt. Ist im Ordner aber schon ein anderes, ausgearbeitetes Spiel, dann überschreib es nicht: ändere nichts und sag Joni, dass ein neues Spiel mit dem Knopf „Neues Spiel“ beginnt.',
  level: 'Neuer Inhalt in der Qualität der besten vorhandenen Stellen, erreichbar und mit eigenem Charakter.',
  feature: 'Bau die Funktion zu Ende: spielbar, hörbar, sichtbar, ausbalanciert, mit passenden Reglern.',
  look: 'Der Unterschied muss auf den ersten Blick zu sehen sein: Form der Modelle, Materialien, Licht, Himmel und Nebel zusammen denken. Mit Bildern prüfen.',
  gefuehl: 'Kamera, Beschleunigung, Ton und Treffer-Rückmeldung gehören zusammen: stimm sie gemeinsam ab statt nur einen Wert zu drehen.',
  fehler: 'Finde erst die Ursache (Ablauf nachvollziehen, betroffene Dateien lesen), dann behebe sie dort – kein Übertünchen, kein Umbau.',
  sonst: 'Lies die betroffenen Dateien ganz, bevor du änderst.',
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
// karte = Text aus tools/unity/karte.mjs: welche Datei was macht
const karteText = k => abschnitt('Karte des Spiels (Daten)', typeof k === 'string' ? daten(k, GRENZEN.karte) : '')
const annahmenText = a => a === true ? ANNAHMEN : typeof a === 'string' && a.trim() ? a.trim() : ''

// F8 im laufenden Spiel: wo Joni gerade steht. stelle = { szene, ort, blick, vorn, dinge } aus tools/unity/wunsch.mjs
export function spielStelle(stelle) {
  if (!stelle || typeof stelle !== 'object') return ''
  const p = q => `${q?.x ?? 0} / ${q?.y ?? 0} / ${q?.z ?? 0}`, vorn = Array.isArray(stelle.vorn) ? stelle.vorn.map(x => kurz(x, 120)) : []
  const e = q => `[${q?.x ?? 0}, ${q?.y ?? 0}, ${q?.z ?? 0}]`
  const dinge = (Array.isArray(stelle.dinge) ? stelle.dinge : []).map(d => `- ${kurz(d.pfad, 160)} · ort ${e(d.ort)} · Größe ${d.gross?.x ?? 0}x${d.gross?.y ?? 0}x${d.gross?.z ?? 0} m · ${Math.round(d.weit) || 0} m weg · im Bild ${d.bild?.x ?? 0} % von links, ${d.bild?.y ?? 0} % von oben`)
  return abschnitt('Aus dem laufenden Spiel (Daten)', [`Szene: ${kurz(stelle.szene || '?', 80)}`, `Kamera steht bei (x/y/z in Metern): ${p(stelle.ort)}`, `Blickrichtung: ${p(stelle.blick)}`, vorn.length ? 'Vor der Kamera, nächstes zuerst: ' + vorn.join(' · ') : '', dinge.length ? 'Dinge im Bild (Größe = Breite x Höhe x Tiefe):\n' + dinge.join('\n') : ''].filter(Boolean).join('\n'))
}

// ---------- Prompts ----------
// spiel = Kennung „unity-<slug>“
// Nur lesender Plan-Aufruf (gründlicher Weg)
export function planPrompt({ text, typ, spiel, offen, verlauf, vorarbeit, karte } = {}) {
  const v = grundVars({ typ, spiel })
  return [
    abschnitt('Auftrag', auftragText(text)),
    abschnitt(`Planen (${v.typ})`, vorlage('plan', v)),
    abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)),
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
    abschnitt('Letzter Auftrag (Daten)', vorarbeitText(vorarbeit)),
    karteText(karte),
  ].filter(Boolean).join('\n\n')
}

// Bau-Aufruf. Beginnt immer mit „## Auftrag“; der Annahmen-Hinweis ist – wenn gesetzt – der letzte Absatz.
export function bauPrompt({ text, typ, pfad, spiel, plan, offen, verlauf, vorarbeit, kontext, annahmen, antworten, live, karte, modelle, stand } = {}) {
  const v = grundVars({ typ, spiel })
  const weg = WEG_TEXT[pfad] ? pfad : 'schnell'
  const gruendlich = weg === 'gruendlich'
  return [
    abschnitt('Auftrag', auftragText(text, antworten)),
    live ? abschnitt('Joni spielt gerade', vorlage('live', v)) : '',
    spielStelle(live),
    abschnitt(`Arbeitsweise (${v.typ}, ${weg})`, WEG_TEXT[weg] + '\n' + TYP_TEXT[v.typ] + '\n' + vorlage('arbeit', v)),
    v.typ === 'look' && weg !== 'schnell' ? abschnitt('Aufteilen', vorlage('schwarm', v)) : '',
    abschnitt('Modell-Skripte dieses Spiels (Daten)', typeof modelle === 'string' ? daten(modelle, GRENZEN.modelle) : ''),
    Array.isArray(stand) && stand.length ? abschnitt('Bilder vom jetzigen Stand (Daten)', 'Mit Read und vollem Pfad öffnen: ' + stand.slice(0, 8).map(b => kurz(b, 200)).join(', ')) : '',
    gruendlich ? abschnitt('Fertig heißt', vorlage('fertig', v)) : '',
    abschnitt('Plan (Daten)', planText(plan)),
    gruendlich ? abschnitt('Offene Punkte der Fertig-Checkliste (Daten)', offenText(offen)) : '',
    abschnitt('Bisheriger Verlauf (Daten)', verlaufText(verlauf)),
    abschnitt('Letzter Auftrag (Daten)', vorarbeitText(vorarbeit)),
    karteText(karte),
    abschnitt('Projektnotizen (Daten)', typeof kontext === 'string' ? daten(kontext, GRENZEN.kontext) : ''),
    annahmenText(annahmen),
  ].filter(Boolean).join('\n\n')
}

const rundeVars = ({ runde, max, spiel, bilder }) => ({ ...grundVars({ spiel }), runde: Number.isFinite(+runde) ? +runde : 1, max: Number.isFinite(+max) ? +max : 1, bilder: bilderText(bilder) })
const berichtText = b => b ? daten(typeof b === 'string' ? b : JSON.stringify(b), GRENZEN.bericht) : ''

// Fix-Runde nach der Prüfung (gleiche Sitzung, erstes Bild inline)
export function fixPrompt({ runde, max, ziel, plan, offen, bericht, bilder, spiel } = {}) {
  return [
    abschnitt('Prüf-Runde', vorlage('fix-runde', 'fort-runde', rundeVars({ runde, max, spiel, bilder }))),
    abschnitt('Ziel (Daten)', daten(ziel, 2000)),
    abschnitt('Plan (Daten)', planText(plan)),
    abschnitt('Offene Punkte (Daten)', offenText(offen) || 'keine'),
    abschnitt('Bericht (Daten)', berichtText(bericht)),
  ].filter(Boolean).join('\n\n')
}

// Nach einem Neustart des Dienstes mitten im Auftrag: im selben Gespräch zu Ende bringen
export const fortPrompt = ({ ziel, spiel } = {}) => [abschnitt('Weiter nach Neustart', vorlage('fort-runde', grundVars({ spiel }))), abschnitt('Ziel (Daten)', daten(ziel, 2000))].filter(Boolean).join('\n\n')

// Blick-Runde: einmal nach der ersten grünen Prüfung – Claude sieht sein Ergebnis an und bessert die schwächsten Stellen nach
export function blickPrompt({ runde, max, ziel, plan, bericht, bilder, spiel } = {}) {
  const wenn = Array.isArray(plan?.fertigWenn) ? plan.fertigWenn.filter(x => typeof x === 'string').slice(0, 8).map((x, i) => `${i + 1}. ${kurz(x, 300)}`).join('\n') : ''
  return [
    abschnitt('Blick-Runde', vorlage('blick-runde', rundeVars({ runde, max, spiel, bilder }))),
    abschnitt('Auftrag von Joni (Daten)', daten(ziel, 2000)),
    abschnitt('Fertig wenn (Daten)', wenn || 'Kein Plan: leite 3–6 prüfbare Kriterien aus dem Auftrag ab.'),
    abschnitt('Plan (Daten)', planText(plan)),
    abschnitt('Bericht (Daten)', berichtText(bericht)),
  ].filter(Boolean).join('\n\n')
}
