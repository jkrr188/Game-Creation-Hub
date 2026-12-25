// Unity-Spiele im Repo: Liste, Regler, neues Spiel aus der Vorlage. Ein Unity-Projekt für alle Spiele (unity/GameCreationHub).
// Im Hub heißt ein Unity-Spiel „unity-<slug>“ – so kollidiert es nie mit einem Browser-Spiel gleichen Namens.
// Je Spiel: Assets/Spiele/<Ordner>/spiel.json { title, pitch, genre, szene, bild, tasten, start?, programm?, bauen? } und optional werte.json { regler }.
//   szenen? = mehrere Szenen [{ id, szene, nur? }]: „bauen“ bekommt „-hubSzenen id,id“ und baut nur diese (HubSzenenBau.Gewaehlt).
//     nur = Dateien (ab Spielordner), die nur diese Szene betreffen (oder nur die Szenen, die sie auch nennen). Die übrigen bleiben dann, wie sie sind.
//   daten? = weitere Ordner in Assets/Daten/, aus denen das Spiel seine Welt baut (der eigene, Assets/Daten/<Ordner>, zählt immer)
//   quellen? = Dateien außerhalb von Editor/, aus denen beim Bau Szenen entstehen (Streckenverlauf …): Sind sie neuer, wird neu gebaut
//   start = fertiges Programm (ab Projektordner), bauen / programm = eigene Methoden „Klasse.Methode“ für Szene und Programm; ohne sie baut HubWerkzeug.cs.
import { readFileSync, writeFileSync, mkdirSync, readdirSync, existsSync, statSync, copyFileSync, rmSync } from 'node:fs'
import { join, resolve, sep, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

export const PROJEKT = 'unity/GameCreationHub'
export const SPIELE = PROJEKT + '/Assets/Spiele'
const VORLAGE = join(dirname(fileURLToPath(import.meta.url)), 'vorlage')
export const GENRES = { shooter: 'Shooter', rennen: 'Rennen und Motorrad', abenteuer: 'Abenteuer', huepf: 'Hüpfspiel', frei: 'Eigene Idee' }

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

function regler(ordner) {
  const l = lies(join(ordner, 'werte.json'))?.regler
  if (!Array.isArray(l)) return []
  return l.filter(r => r && typeof r.key === 'string' && /^[\w.-]{1,60}$/.test(r.key) && ['number', 'boolean', 'string'].includes(typeof r.wert)).slice(0, 40)
}

function szenen(projekt, ordner, j) {
  const l = (Array.isArray(j.szenen) ? j.szenen : []).filter(s => s && /^[a-z0-9][a-z0-9-]{0,40}$/.test(s.id) && drin(projekt, s.szene))
  return l.slice(0, 20).map(s => ({ id: s.id, szene: s.szene, nur: (Array.isArray(s.nur) ? s.nur : []).map(f => drin(ordner, f)).filter(Boolean) }))
}

// Ein Spiel aus seinem Ordner lesen → Beschreibung mit absoluten Pfaden oder null
function ausOrdner(root, name) {
  const slug = name.toLowerCase(), ordner = join(root, SPIELE, name), projekt = join(root, PROJEKT)
  if (!SLUG.test(slug)) return null
  const j = lies(join(ordner, 'spiel.json'))
  if (!j || typeof j !== 'object' || Array.isArray(j)) return null
  return {
    id: 'unity-' + slug, slug, name, ordner, rel: SPIELE + '/' + name,
    title: text(j.title, 60) || name, pitch: text(j.pitch, 300), genre: text(j.genre, 40),
    tasten: (Array.isArray(j.tasten) ? j.tasten : []).filter(t => Array.isArray(t) && t.length >= 2).slice(0, 20).map(t => [text(t[0], 30), text(t[1], 80)]),
    szene: typeof j.szene === 'string' && drin(projekt, j.szene) ? j.szene : `Assets/Spiele/${name}/Erzeugt/${name}.unity`,
    programm: drin(projekt, j.start) || join(projekt, 'Builds', slug, slug + '.x86_64'),
    bauMethode: typeof j.programm === 'string' && METHODE.test(j.programm) ? j.programm : null,
    szeneMethode: typeof j.bauen === 'string' && METHODE.test(j.bauen) ? j.bauen : null,
    szenen: typeof j.bauen === 'string' ? szenen(projekt, ordner, j) : [],
    quellen: (Array.isArray(j.quellen) ? j.quellen : []).map(f => drin(ordner, f)).filter(Boolean),
    daten: [name, ...(Array.isArray(j.daten) ? j.daten : []).filter(d => typeof d === 'string' && SLUG.test(d))].map(d => join(projekt, 'Assets/Daten', d)),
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

// Fehlt die erzeugte Szene oder ist ein Bau-Skript neuer?
export function szeneAlt(root, spiel) {
  if (spiel.szenen?.length) return alteSzenen(root, spiel).length > 0
  return istAlt(root, spiel, spiel.szene)
}
function istAlt(root, spiel, szene, ohne) {
  let am; try { am = statSync(join(root, PROJEKT, szene)).mtimeMs } catch { return true }
  const zeit = f => { try { return statSync(f).mtimeMs } catch { return 0 } }
  return quellStand(root, { ordner: join(spiel.ordner, 'Editor'), daten: spiel.daten }, false, false, ohne) > am || (spiel.quellen || []).some(f => !ohne?.has(f) && zeit(f) > am)
}
// Bei Spielen mit mehreren Szenen (spiel.json „szenen“): Kennungen der Szenen, die neu gebaut werden müssen
export const alteSzenen = (root, spiel) => (spiel.szenen || []).filter(s =>
  istAlt(root, spiel, s.szene, new Set(spiel.szenen.flatMap(x => x.nur).filter(f => !s.nur.includes(f))))).map(s => s.id)
// Welche Szene zuerst, wenn Joni gerade in ihr spielt (name = Pfad der Szene, wie Unity ihn nennt) und noch andere veraltet sind? → Kennung oder null (alle zusammen).
// Hat sich etwas geändert, womit das Spiel auch rechnet (quellen, für mehrere Szenen), müssen alle zusammen neu sein.
export function zuerstSzene(root, spiel, name) {
  const alt = alteSzenen(root, spiel), s = spiel.szenen?.find(x => x.szene === name)
  if (!s || alt.length < 2 || !alt.includes(s.id)) return null
  const zeit = f => { try { return statSync(f).mtimeMs } catch { return 0 } }
  const datenAm = quellStand(root, { ordner: null, daten: spiel.daten }, false)
  if (spiel.szenen.some(x => x !== s && alt.includes(x.id) && datenAm > zeit(join(root, PROJEKT, x.szene)))) return null
  return spiel.szenen.some(x => x !== s && alt.includes(x.id) && spiel.quellen.some(f => (x.nur.includes(f) || !spiel.szenen.some(y => y.nur.includes(f))) && zeit(f) > zeit(join(root, PROJEKT, x.szene)))) ? null : s.id
}
// Jüngste Quelldatei, von der ein Spiel abhängt (für „veraltet“), samt seinen Daten. Erzeugtes und .meta schreibt Unity selbst.
// welt.json zählt nie: Das Spiel liest sie beim Laufen selbst (tools/unity/wunsch.mjs, legWelt)
// ohneWerte: werte.json zählt nicht mit (Werte wirken auch ohne Bau) · ohne: Menge von Dateien, die nicht zählen
export function quellStand(root, spiel, mitBasis = true, ohneWerte = false, ohne = null) {
  let neu = 0
  const welt = spiel.ordner && join(spiel.ordner, 'welt.json')
  // Eigenes Bau-Skript legt seine Szenen in den Spielordner (nie im Repo): Ergebnis, nicht Quelle – sonst gilt jeder frische Bau sofort als veraltet
  const erzeugt = n => !!spiel.szeneMethode && n.endsWith('.unity')
  const lauf = d => {
    let l; try { l = readdirSync(d, { withFileTypes: true }) } catch { return }
    for (const e of l) {
      // Dateien/ und die Masken im Repertoire entstehen erst beim Bau
      if (e.name === 'Erzeugt' || e.name === 'AssetStore' || e.name === 'Dateien' || /_(maske\w*|ausgestanzt)\.png$/.test(e.name) || e.name.startsWith('.') || e.name.endsWith('.meta') || erzeugt(e.name)) continue
      const p = join(d, e.name)
      if (p === welt || ohne?.has(resolve(p)) || (ohneWerte && p === join(spiel.ordner, 'werte.json'))) continue
      if (e.isDirectory()) lauf(p); else try { neu = Math.max(neu, statSync(p).mtimeMs) } catch { }
    }
  }
  if (spiel.ordner) lauf(spiel.ordner)
  for (const d of spiel.daten || []) lauf(d)
  if (mitBasis) lauf(join(root, PROJEKT, 'Assets/Basis'))
  return neu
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
