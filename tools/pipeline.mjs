// Pipeline eines Chat-Auftrags (PLAN Etappe 2, §2.6/§2.7) – Teil A: Lauf-Verzeichnis, Phasen-Protokoll, Plan-Parser.
// Der Dienst (tools/hub-server.mjs) legt je Auftrag einen Lauf an: .spielwerk/laeufe/<id>/ mit auftrag.json, plan.json,
// zeiten.json (später auch Prüfbilder und Checkliste). Datei liegt in tools/ und ist damit für den Hub-Claude gesperrt.
import { mkdirSync, writeFileSync, readFileSync, readdirSync, rmSync, statSync, existsSync } from 'node:fs'
import { join, resolve, relative, sep, isAbsolute } from 'node:path'
import { randomBytes } from 'node:crypto'
import { TYPEN } from './auftrag.mjs'

// Läufe müssen innerhalb des Projekts liegen: der Hub-Claude darf nur Read(./**).
export function lauefeOrdner(root, env = process.env) {
  const R = resolve(root)
  const standard = join(R, '.spielwerk', 'laeufe')
  const wunsch = env?.SPIELWERK_LAEUFE
  if (typeof wunsch !== 'string' || !wunsch.trim()) return standard
  const abs = resolve(R, wunsch)
  return abs.startsWith(R + sep) ? abs : standard
}

const ID = /^r-\d{8}-\d{6}-[0-9a-f]{4}$/
const p2 = n => String(n).padStart(2, '0')
export function laufId(d = new Date()) {
  return `r-${d.getFullYear()}${p2(d.getMonth() + 1)}${p2(d.getDate())}-${p2(d.getHours())}${p2(d.getMinutes())}${p2(d.getSeconds())}-${randomBytes(2).toString('hex')}`
}

function schreibe(datei, wert) {
  try { writeFileSync(datei, JSON.stringify(wert, null, 2) + '\n') } catch (e) { console.error('Lauf', datei, e.message) }
}

// → { id, dir, rel, phasen }  rel = Pfad relativ zu root (für „Read <rel>/…“ in Prompts)
export function neuerLauf(ordner, meta = {}, root = null) {
  mkdirSync(ordner, { recursive: true })
  let id = laufId()
  for (let i = 0; existsSync(join(ordner, id)) && i < 20; i++) id = laufId()
  const dir = join(ordner, id)
  mkdirSync(dir, { recursive: true })
  schreibe(join(dir, 'auftrag.json'), { id, ...meta, zeit: new Date().toISOString() })
  const rel = root ? relative(resolve(root), dir).split(sep).join('/') : dir
  return { id, dir, rel, phasen: [] }
}

// Phase starten: SSE {type:'phase', state:'start'}; ende(ok, info) schreibt zeiten.json und meldet {state:'ende', secs}.
export function phase(lauf, name, notify = () => { }) {
  const start = Date.now()
  let fertig = false
  try { notify({ type: 'phase', lauf: lauf?.id || null, name, state: 'start' }) } catch { }
  return {
    ende(ok = true, info = '') {
      if (fertig) return null
      fertig = true
      const secs = Math.round((Date.now() - start) / 100) / 10
      const text = typeof info === 'string' ? info.slice(0, 300) : ''
      const eintrag = { name, start: new Date(start).toISOString(), secs, ok: ok === true, ...(text ? { info: text } : {}) }
      if (lauf) {
        lauf.phasen ??= []
        lauf.phasen.push({ name, secs, ok: ok === true })
        if (lauf.dir) {
          const datei = join(lauf.dir, 'zeiten.json')
          let alt = []
          try { alt = JSON.parse(readFileSync(datei, 'utf8')); if (!Array.isArray(alt)) alt = [] } catch { }
          schreibe(datei, [...alt, eintrag])
        }
      }
      try { notify({ type: 'phase', lauf: lauf?.id || null, name, state: 'ende', ok: ok === true, secs, ...(text ? { text } : {}) }) } catch { }
      return eintrag
    },
  }
}

// ---------- Plan (nur lesender Claude-Aufruf, gründlicher Weg) ----------
export const PLAN_GRENZEN = { schritte: 12, text: 300, dateien: 8, datei: 200, liste: 8, gesamt: 4000 }
export const LAUFZEITEN = ['foot', 'huepf', 'trail', 'rally', 'moto', 'car']
const SLUG = /^[a-z0-9][a-z0-9-]{0,40}$/
const KIT = ['shell', 'musik', 'speicher', 'mission', 'fahrer', 'menue']

const text = (s, n = PLAN_GRENZEN.text) => typeof s === 'string' ? s.replace(/[\u0000-\u001f\u007f]+/g, ' ').replace(/\s+/g, ' ').trim().slice(0, n) : ''
// Nur relative Projektpfade ohne „..“ (der Plan ist Daten, wird aber im Chat gezeigt und an Claude zurückgegeben)
function datei(s) {
  const t = text(s, PLAN_GRENZEN.datei).replace(/\\/g, '/').replace(/^\.\//, '')
  if (!t || isAbsolute(t) || /^[a-z]:/i.test(t) || t.split('/').includes('..') || /[\s"'`<>|]/.test(t)) return ''
  return t
}
const liste = (l, f = text) => Array.isArray(l) ? [...new Set(l.map(x => f(x)).filter(Boolean))].slice(0, PLAN_GRENZEN.liste) : []

// Letzten ```json-Block aus dem Endtext lesen → Plan oder null. Grenzen werden erzwungen (kürzen statt ablehnen),
// ohne Ziel oder ohne Schritte ist der Plan ungültig.
export function parsePlan(roh) {
  if (typeof roh !== 'string' || !roh.trim()) return null
  const bloecke = [...roh.matchAll(/```(?:json)?[ \t]*\r?\n([\s\S]*?)```/gi)].map(m => m[1])
  const quelle = bloecke.length ? bloecke.at(-1) : roh.trim().startsWith('{') ? roh.trim() : null
  if (!quelle) return null
  let j
  try { j = JSON.parse(quelle) } catch { return null }
  if (!j || typeof j !== 'object' || Array.isArray(j)) return null
  const ziel = text(j.ziel)
  const schritte = (Array.isArray(j.schritte) ? j.schritte : []).map(s => {
    if (typeof s === 'string') return { was: text(s), dateien: [] }
    if (!s || typeof s !== 'object') return null
    return { was: text(s.was), dateien: Array.isArray(s.dateien) ? [...new Set(s.dateien.map(datei).filter(Boolean))].slice(0, PLAN_GRENZEN.dateien) : [] }
  }).filter(s => s && s.was).slice(0, PLAN_GRENZEN.schritte)
  if (!ziel || !schritte.length) return null
  const plan = {
    ziel,
    typ: TYPEN.includes(j.typ) ? j.typ : null,
    spiel: typeof j.spiel === 'string' && SLUG.test(j.spiel) ? j.spiel : null,
    laufzeit: LAUFZEITEN.includes(j.laufzeit) ? j.laufzeit : null,
    schritte,
    kitBausteine: liste(j.kitBausteine, x => KIT.includes(x) ? x : ''),
    fertigWenn: liste(j.fertigWenn),
    risiken: liste(j.risiken),
  }
  // Gesamtgröße: erst Risiken, dann Fertig-Kriterien, dann hintere Schritte kürzen
  const groesse = () => JSON.stringify(plan).length
  while (groesse() > PLAN_GRENZEN.gesamt && plan.risiken.length) plan.risiken.pop()
  while (groesse() > PLAN_GRENZEN.gesamt && plan.fertigWenn.length) plan.fertigWenn.pop()
  while (groesse() > PLAN_GRENZEN.gesamt && plan.schritte.length > 1) plan.schritte.pop()
  return groesse() > PLAN_GRENZEN.gesamt ? null : plan
}

// Alle Dateien, die der Plan nennt (für die Chat-Zeile „Plan · N Schritte · …“)
export const planDateien = plan => [...new Set((plan?.schritte || []).flatMap(s => s.dateien || []))]

// Laufzeit eines Spiels aus games/<slug>/game.js (für Rezept-Hinweise in den Vorlagen); null wenn unbekannt
export function laufzeitVon(root, slug) {
  if (typeof slug !== 'string' || !SLUG.test(slug)) return null
  let src
  try { src = readFileSync(join(root, 'games', slug, 'game.js'), 'utf8') } catch { return null }
  const rt = src.match(/\bruntime\s*:\s*['"](\w+)['"]/)?.[1]
  if (rt === 'trail') return /\bbike\s*:\s*false\b/.test(src) ? 'rally' : 'trail'
  if (['foot', 'huepf', 'moto'].includes(rt)) return rt
  if (/src\/kit\/foot\//.test(src)) return 'foot'
  if (/src\/kit\/huepf\//.test(src)) return 'huepf'
  return 'car'
}

// Behält die letzten `behalte` Läufe (Ordnernamen sind zeitlich sortierbar), → Anzahl gelöschter
export function aufraeumen(ordner, behalte = 20) {
  let namen
  try { namen = readdirSync(ordner).filter(n => ID.test(n)) } catch { return 0 }
  namen = namen.filter(n => { try { return statSync(join(ordner, n)).isDirectory() } catch { return false } }).sort()
  const weg = namen.slice(0, Math.max(0, namen.length - Math.max(0, behalte)))
  for (const n of weg) rmSync(join(ordner, n), { recursive: true, force: true })
  return weg.length
}
