// Unity-Spiele im Repo: Liste, Regler, neues Spiel aus der Vorlage. Ein Unity-Projekt für alle Spiele (unity/GameCreationHub).
// Im Hub heißt ein Unity-Spiel „unity-<slug>“ – so kollidiert es nie mit einem Browser-Spiel gleichen Namens.
// Je Spiel: Assets/Spiele/<Ordner>/spiel.json { title, pitch, genre, szene, bild, tasten, start?, programm?, bauen? } und optional werte.json { regler }.
//   szenen? = mehrere Szenen [{ id, szene, nur? }]: „bauen“ bekommt „-hubSzenen id,id“ und baut nur diese (HubSzenenBau.Gewaehlt).
//     nur = Dateien (ab Spielordner), die nur diese Szene betreffen (oder nur die Szenen, die sie auch nennen). Die übrigen bleiben dann, wie sie sind.
//   daten? = weitere Ordner in Assets/Daten/, aus denen das Spiel seine Welt baut (der eigene, Assets/Daten/<Ordner>, zählt immer)
//   quellen? = Dateien oder Ordner außerhalb von Editor/, aus denen beim Bau Szenen entstehen (Streckenverlauf …): Sind sie neuer, wird neu gebaut.
//     Pfade ab Spielordner („Laufzeit/Strecke.cs“) oder ab Projektordner unter Assets/Daten („Assets/Daten/haeuserkampf/m1.json“), bei „nur“ genauso.
//     Nennen die quellen Daten, bauen nur diese die Szenen neu, sonst jede Datei aus den Daten-Ordnern. Das Programm wird bei beidem neu gebaut.
//   modelle? = gemeinsame Ordner aus MODELL_ORDNER, deren „Modellbau~“ auch zu diesem Spiel gehört (tools/unity/modellbau.mjs)
//   start = fertiges Programm (ab Projektordner), bauen / programm = eigene Methoden „Klasse.Methode“ für Szene und Programm; ohne sie baut HubWerkzeug.cs.
import { readFileSync, writeFileSync, mkdirSync, readdirSync, existsSync, statSync, copyFileSync, rmSync, renameSync, utimesSync } from 'node:fs'
import { join, resolve, sep, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

export const PROJEKT = 'unity/GameCreationHub'
export const SPIELE = PROJEKT + '/Assets/Spiele'
const VORLAGE = join(dirname(fileURLToPath(import.meta.url)), 'vorlage')
export const GENRES = { shooter: 'Shooter', rennen: 'Rennen und Motorrad', abenteuer: 'Abenteuer', huepf: 'Hüpfspiel', frei: 'Eigene Idee' }

// Ordner unter Assets/Basis mit Modell-Skripten, die mehrere Spiele benutzen. Nur diese darf „modelle“ nennen
export const MODELL_ORDNER = ['Basis/Figuren', 'Basis/Kampf']

const SLUG = /^[a-z0-9][a-z0-9-]{0,56}$/
export const unitySlug = id => (typeof id === 'string' && id.startsWith('unity-') && SLUG.test(id.slice(6)) ? id.slice(6) : null)
export const istUnity = id => unitySlug(id) !== null

const lies = f => { try { return JSON.parse(readFileSync(f, 'utf8')) } catch { return null } }
const text = (v, n) => String(v ?? '').replace(/[\u0000-\u001f\u007f]+/g, ' ').trim().slice(0, n)
const METHODE = /^[A-Za-z_]\w*(\.[A-Za-z_]\w*)+$/
// Pfad aus spiel.json: nur unterhalb des Projektordners
function drin(basis, p) {
  if (typeof p !== 'string' || !p.trim()) return null
  const abs = resolve(basis, p)
  return abs.startsWith(resolve(basis) + sep) ? abs : null
}
// Einträge in „quellen“ und „nur“: ab Spielordner, mit „Assets/Daten/“ davor ab Projektordner → absolute Pfade
const DATEN = 'Assets/Daten/'
const quellPfade = (projekt, ordner, l) => (Array.isArray(l) ? l : []).map(f => typeof f === 'string' && f.startsWith(DATEN) ? drin(join(projekt, DATEN), f.slice(DATEN.length)) : drin(ordner, f)).filter(Boolean)

function regler(ordner) {
  const l = lies(join(ordner, 'werte.json'))?.regler
  if (!Array.isArray(l)) return []
  return l.filter(r => r && typeof r.key === 'string' && /^[\w.-]{1,60}$/.test(r.key) && ['number', 'boolean', 'string'].includes(typeof r.wert)).slice(0, 40)
}

function szenen(projekt, ordner, j) {
  const l = (Array.isArray(j.szenen) ? j.szenen : []).filter(s => s && /^[a-z0-9][a-z0-9-]{0,40}$/.test(s.id) && drin(projekt, s.szene))
  return l.slice(0, 20).map(s => ({ id: s.id, szene: s.szene, nur: quellPfade(projekt, ordner, s.nur) }))
}

// Ein Spiel aus seinem Ordner lesen → Beschreibung mit absoluten Pfaden oder null
function ausOrdner(root, name) {
  const slug = name.toLowerCase(), ordner = join(root, SPIELE, name), projekt = join(root, PROJEKT)
  if (!SLUG.test(slug)) return null
  const j = lies(join(ordner, 'spiel.json'))
  if (!j || typeof j !== 'object' || Array.isArray(j)) return null
  const mehrere = typeof j.bauen === 'string' ? szenen(projekt, ordner, j) : [], daten = resolve(projekt, DATEN) + sep, istDaten = f => f.startsWith(daten)
  const eigene = quellPfade(projekt, ordner, j.quellen), ordnerDaten = [name, ...(Array.isArray(j.daten) ? j.daten : []).filter(d => typeof d === 'string' && SLUG.test(d))].map(d => join(projekt, DATEN, d))
  return {
    id: 'unity-' + slug, slug, name, ordner, rel: SPIELE + '/' + name,
    title: text(j.title, 60) || name, pitch: text(j.pitch, 300), genre: text(j.genre, 40),
    tasten: (Array.isArray(j.tasten) ? j.tasten : []).filter(t => Array.isArray(t) && t.length >= 2).slice(0, 20).map(t => [text(t[0], 30), text(t[1], 80)]),
    szene: typeof j.szene === 'string' && drin(projekt, j.szene) ? j.szene : `Assets/Spiele/${name}/Erzeugt/${name}.unity`,
    programm: drin(projekt, j.start) || join(projekt, 'Builds', slug, slug + '.x86_64'),
    bauMethode: typeof j.programm === 'string' && METHODE.test(j.programm) ? j.programm : null,
    szeneMethode: typeof j.bauen === 'string' && METHODE.test(j.bauen) ? j.bauen : null,
    szenen: mehrere,
    // Daten, die nur bei „nur“ stehen, sind auch Quellen: Sonst liefe eine Änderung daran ins Leere
    quellen: [...new Set([...eigene, ...mehrere.flatMap(s => s.nur).filter(istDaten), ...(eigene.some(istDaten) ? [] : ordnerDaten)])],
    daten: ordnerDaten,
    modelle: MODELL_ORDNER.filter(m => Array.isArray(j.modelle) && j.modelle.includes(m)).map(m => ({ name: m.split('/').pop().toLowerCase(), ordner: join(projekt, 'Assets', m), rel: `${PROJEKT}/Assets/${m}` })),
    bildDatei: drin(ordner, j.bild), regler: regler(ordner),
  }
}
export function liste(root) {
  let namen = []
  try { namen = readdirSync(join(root, SPIELE), { withFileTypes: true }).filter(e => e.isDirectory()).map(e => e.name).sort() } catch { }
  const da = new Map()
  for (const n of namen) { const s = ausOrdner(root, n); if (s && !da.has(s.slug)) da.set(s.slug, s) }
  return [...da.values()]
}
export const finde = (root, id) => { const s = unitySlug(id); return s ? liste(root).find(x => x.slug === s) || null : null }

// ---------- Welche Szenen sind veraltet? (nur Spiele mit eigener Bau-Methode) ----------
const zeitVon = f => { try { return statSync(f).mtimeMs } catch { return 0 } }
const TOLERANZ = 5 // Millisekunden: Dateizeiten sind gröber als die Uhr
const szenenDatei = (root, s) => join(root, PROJEKT, s.szene)
// Alle Szenen eines Spiels, auch wenn spiel.json nur die eine nennt
const jede = spiel => spiel.szenen?.length ? spiel.szenen : [{ id: 'szene', szene: spiel.szene, nur: [] }]
const deckt = (l, f) => l.some(x => f === x || f.startsWith(x + sep))
// Library/Hub/szenen-<slug>.json, für Dienst und hub.mjs gemeinsam:
//   halb = Szenen, deren Bau angefangen, aber nicht geklappt hat: Netze und Gelände können schon weg sein, also immer neu bauen
//   fehlt = { Kennung: Zeitpunkt }: hat der Bau übersprungen (Material nicht da). Ruht RUHE lang, sonst würde bei jedem Start neu gebaut
const RUHE = 30 * 60000
const markeDatei = (root, spiel) => join(root, PROJEKT, 'Library/Hub', `szenen-${spiel.slug}.json`)
const marke = (root, spiel) => { const m = lies(markeDatei(root, spiel)); return { halb: jede(spiel).map(s => s.id).filter(id => m?.halb?.includes?.(id)), fehlt: m?.fehlt && typeof m.fehlt === 'object' ? m.fehlt : {} } }
function setzeMarke(root, spiel, m) {
  const f = markeDatei(root, spiel)
  if (!m.halb.length && !Object.keys(m.fehlt).length) return rmSync(f, { force: true })
  mkdirSync(dirname(f), { recursive: true }); writeFileSync(f + '.neu', JSON.stringify(m)); renameSync(f + '.neu', f)
}

// Was nur andere Szenen betrifft
const fremd = (spiel, s) => new Set(jede(spiel).flatMap(x => x.nur).filter(f => !deckt(s.nur, f)))
function istAlt(root, spiel, s, m, ohneRuhe) {
  if (m.halb.includes(s.id)) return true
  const quelle = Math.max(quellStand(root, { ordner: join(spiel.ordner, 'Editor'), quellen: spiel.quellen }, false, false, fremd(spiel, s)), ...s.nur.map(f => neuste(f))), am = zeitVon(szenenDatei(root, s)), ruht = m.fehlt[s.id]
  if (!ohneRuhe && ruht <= Date.now() && Date.now() - ruht < RUHE && quelle <= ruht) return false
  return !am || quelle > am
}
// Kennungen der Szenen, die neu gebaut werden müssen (ein Spiel mit nur einer: ['szene']). ohneRuhe = auch die, die zuletzt übersprungen wurden
export const alteSzenen = (root, spiel, ohneRuhe = false) => { const m = marke(root, spiel); return jede(spiel).filter(s => istAlt(root, spiel, s, m, ohneRuhe)).map(s => s.id) }
// Ist das Programm (gebaut zum Zeitpunkt am) älter als seine Szenen? Dann stecken sie nicht darin, auch wenn sie selbst aktuell sind
export const programmAlt = (root, spiel, am) => !!spiel.szeneMethode && !!spiel.bauMethode && (alteSzenen(root, spiel).length > 0 || jede(spiel).some(s => zeitVon(szenenDatei(root, s)) > am + TOLERANZ))

// Vor dem Szenenbau aufrufen (zeit = Beginn), danach mit dem Ergebnis: 'ok' · 'fehler' = Bau-Skript hat geworfen (was es vorher gespeichert hat, ist fertig)
// · 'nichts' = C#-Fehler, es lief gar nicht · 'abbruch' = alles kann halb sein. → Kennungen, die der Bau übersprungen hat
// Gebaute Szenen bekommen den Beginn als Dateizeit: Was währenddessen geändert wurde, gilt so noch als neuer.
export function beginneSzenen(root, spiel, ids, zeit) {
  const vorher = marke(root, spiel), dran = jede(spiel).filter(s => ids.includes(s.id)), ohne = weg => vorher.halb.filter(id => !weg.includes(id))
  setzeMarke(root, spiel, { ...vorher, halb: [...ohne(ids), ...ids] })
  return wie => {
    if (wie === 'nichts') setzeMarke(root, spiel, vorher)
    if (wie === 'nichts' || wie === 'abbruch') return []
    const da = dran.filter(s => zeitVon(szenenDatei(root, s)) >= zeit - TOLERANZ), offen = dran.filter(s => !da.includes(s)).map(s => s.id), fehlt = { ...vorher.fehlt }
    for (const s of da) { delete fehlt[s.id]; utimesSync(szenenDatei(root, s), zeit / 1000, zeit / 1000) }
    if (wie === 'ok') for (const id of offen) fehlt[id] = zeit
    setzeMarke(root, spiel, { halb: wie === 'ok' ? ohne(ids) : [...ohne(ids), ...offen], fehlt })
    return wie === 'ok' ? offen : []
  }
}
// Welche Szene zuerst, wenn Joni gerade in ihr spielt (name = Pfad der Szene, wie Unity ihn nennt) und noch andere veraltet sind? → Kennung oder null (alle zusammen).
// Hat sich etwas geändert, womit das Spiel auch rechnet (quellen, für mehrere Szenen), oder ist eine andere nur halb gebaut, müssen alle zusammen neu sein.
export function zuerstSzene(root, spiel, name) {
  const alt = alteSzenen(root, spiel), s = spiel.szenen?.find(x => x.szene === name)
  if (!s || alt.length < 2 || !alt.includes(s.id) || marke(root, spiel).halb.some(id => id !== s.id)) return null
  return spiel.szenen.some(x => x !== s && alt.includes(x.id) && quellStand(root, { quellen: spiel.quellen }, false, false, fremd(spiel, x)) > zeitVon(szenenDatei(root, x))) ? null : s.id
}
// Jüngste Quelldatei, von der ein Spiel abhängt (für „veraltet“), samt seinen Daten. Erzeugtes und .meta schreibt Unity selbst.
// welt.json zählt nie: Das Spiel liest sie beim Laufen selbst (tools/unity/wunsch.mjs, legWelt)
// ohneWerte: werte.json zählt nicht mit (Werte wirken auch ohne Bau) · ohne: Menge von Dateien, die nicht zählen
export function quellStand(root, spiel, mitBasis = true, ohneWerte = false, ohne = null) {
  // Eigenes Bau-Skript legt seine Szenen in den Spielordner (nie im Repo): Ergebnis, nicht Quelle – sonst gilt jeder frische Bau sofort als veraltet
  // Dateien/ und die Masken im Repertoire entstehen erst beim Bau
  const egal = (n, p) => n === 'Erzeugt' || n === 'AssetStore' || n === 'Dateien' || /_(maske\w*|ausgestanzt)\.png$/.test(n) || n.startsWith('.') || n.endsWith('~') || n.endsWith('.meta') || (!!spiel.szeneMethode && n.endsWith('.unity')) ||
    ohne?.has(p) || (!!spiel.ordner && p === resolve(spiel.ordner, 'welt.json')) || (ohneWerte && p === resolve(spiel.ordner, 'werte.json'))
  const extra = [...(spiel.quellen || []), ...(spiel.daten || [])].filter(f => !ohne || !deckt([...ohne], f))
  return Math.max(spiel.ordner ? neuste(resolve(spiel.ordner), egal) : 0, mitBasis ? neuste(resolve(root, PROJEKT, 'Assets/Basis'), egal) : 0, ...extra.map(f => neuste(f, egal)))
}
// Jüngste Datei in einem Ordner (oder die Datei selbst), 0 = nichts da. egal(name, pfad) = zählt nicht mit
function neuste(p, egal = n => n.startsWith('.') || n.endsWith('.meta')) {
  let l; try { l = readdirSync(p, { withFileTypes: true }) } catch { return zeitVon(p) }
  return l.reduce((m, e) => { const f = join(p, e.name); return egal(e.name, f) ? m : Math.max(m, e.isDirectory() ? neuste(f, egal) : zeitVon(f)) }, 0)
}

// ---------- Neues Spiel ----------
const ascii = t => t.replace(/[äÄ]/g, 'ae').replace(/[öÖ]/g, 'oe').replace(/[üÜ]/g, 'ue').replace(/ß/g, 'ss').normalize('NFKD').replace(/\p{M}/gu, '')
// Je Spielart zwei Materialien aus dem Repertoire: [Weg, Mauer]
const MATERIAL = { shooter: ['piste_steinig', 'backstein_alt'], rennen: ['schlamm_reifenspuren', 'steinmauer'], abenteuer: ['waldweg', 'steinmauer_moos'], huepf: ['waldweg', 'sandstein_quader'], frei: ['waldweg', 'steinmauer_moos'] }

export function kopiereMaterial(root, von, ziel) {
  mkdirSync(ziel, { recursive: true })
  for (const m of ['color', 'normal', 'rough', 'ao', 'metal']) {
    const f = join(root, 'assets/library', von, m + '.jpg')
    if (existsSync(f)) copyFileSync(f, join(ziel, m + '.jpg'))
  }
}
// → { id, slug, title }. Wirft mit verständlichem Text. Die Idee kommt nicht ins Repo, nur in den Chat.
export function neu(root, { title, genre = 'frei' } = {}) {
  if (typeof title !== 'string' || !title.trim() || title.length > 56) throw Error('Bitte einen Titel eingeben (höchstens 56 Zeichen).')
  if (!Object.hasOwn(GENRES, genre)) throw Error('Unbekannte Spielart.')
  title = text(title, 56)
  const worte = ascii(title).split(/[^A-Za-z0-9]+/).filter(Boolean)
  const slug = worte.join('-').toLowerCase().slice(0, 48).replace(/-$/, '') || 'spiel'
  let ns = worte.map(w => w[0].toUpperCase() + w.slice(1)).join('').slice(0, 48) || 'Spiel'
  if (/^\d/.test(ns)) ns = 'Spiel' + ns
  let da = []; try { da = readdirSync(join(root, SPIELE)).map(n => n.toLowerCase()) } catch { }
  if (da.includes(slug)) throw Error('Titel schon vergeben. Wähle einen anderen Namen.')
  const ziel = join(root, SPIELE, slug), esc = t => JSON.stringify(t).slice(1, -1)
  const werte = { SLUG: slug, NAMENSRAUM: ns, TITEL: esc(title), GENRE: genre, BODEN: MATERIAL[genre][0], WAND: MATERIAL[genre][1], PITCH: esc('Finde den Weg durch die Anlage und erreiche das Ziel, bevor die Zeit abläuft.') }
  const ersetze = t => t.replace(/__(SLUG|NAMENSRAUM|TITEL|GENRE|PITCH|BODEN|WAND)__/g, (_, k) => werte[k])
  const kopiere = (von, nach) => {
    mkdirSync(nach, { recursive: true })
    for (const e of readdirSync(von, { withFileTypes: true })) {
      const a = join(von, e.name), b = join(nach, ersetze(e.name))
      if (e.isDirectory()) kopiere(a, b); else writeFileSync(b, ersetze(readFileSync(a, 'utf8')))
    }
  }
  try {
    kopiere(VORLAGE, ziel)
  } catch (e) { rmSync(ziel, { recursive: true, force: true }); throw e }
  return { id: 'unity-' + slug, slug, title }
}
