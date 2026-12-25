// F8 im laufenden Spiel: Das Spiel läuft aus einer eigenen Kopie, Unity baut daneben den neuen Stand, danach lädt das Spiel neu.
// Austausch über Dateien im Ordner hinter „-hubWunsch“ (Gegenstück: Assets/Basis/Hub/Runtime/HubWunsch.cs):
//   Spiel → Hub: da.json (kann F8), wunsch-<id>.json/.jpg, weiter.json (Spielverlauf), neustart.json (bin gleich zu, starte mich neu)
//   Hub → Spiel: stand.json { zeit (Lebenszeichen), lage: ruhe|arbeit|fehler|fertig, text, auftrag, seit, wartend, neu }
import { existsSync, readFileSync, readdirSync, writeFileSync, mkdirSync, rmSync, statSync, linkSync, copyFileSync, renameSync } from 'node:fs'
import { join, dirname, basename } from 'node:path'
import { PROJEKT } from './projekt.mjs'

const KOPIEN = PROJEKT + '/Builds/.laeuft'
const json = f => { try { return JSON.parse(readFileSync(f, 'utf8')) } catch { return null } }
const schreibe = (f, v) => { writeFileSync(f + '.neu', JSON.stringify(v)); renameSync(f + '.neu', f) }
const lebt = pid => { if (!Number.isInteger(pid) || pid < 2) return false; try { process.kill(pid, 0); return true } catch (e) { return e.code === 'EPERM' } }
const mtime = f => { try { return statSync(f).mtimeMs } catch { return 0 } }

// ---------- Kopie zum Spielen ----------
// Feste Verknüpfungen statt echter Kopien: kostet keinen Platz und keine Zeit. Geht das nicht (andere Platte), wird kopiert.
function spiegle(von, nach) {
  mkdirSync(nach, { recursive: true })
  for (const e of readdirSync(von, { withFileTypes: true })) {
    const a = join(von, e.name), b = join(nach, e.name)
    if (e.isDirectory()) { if (!/_DoNotShip$|_BackUpThisFolder/.test(e.name)) spiegle(a, b) }
    else if (e.isFile()) try { linkSync(a, b) } catch { copyFileSync(a, b) }
  }
}
// → { ordner, programm }. Liegt das Programm nicht in einem eigenen Ordner, null: dann startet es wie früher direkt.
export function laufKopie(root, s) {
  const quelle = dirname(s.programm)
  if (['Build', 'Builds'].includes(basename(quelle))) return null
  const ordner = join(root, KOPIEN, s.slug + '-' + Date.now().toString(36))
  try {
    spiegle(quelle, ordner)
    // Manche Spiele liefern werte.json nicht mit, dann kämen geänderte Werte nie an
    if (!existsSync(join(ordner, 'werte.json')) && existsSync(join(s.ordner, 'werte.json'))) copyFileSync(join(s.ordner, 'werte.json'), join(ordner, 'werte.json'))
    return { ordner, programm: join(ordner, basename(s.programm)) }
  } catch (e) { console.error('Kopie zum Spielen', e.message); rmSync(ordner, { recursive: true, force: true }); return null }
}
export const merkePid = (kopie, pid) => schreibe(join(kopie.ordner, 'lauf.json'), { pid })
const kopien = root => { try { return readdirSync(join(root, KOPIEN)).map(n => ({ name: n, ordner: join(root, KOPIEN, n) })) } catch { return [] } }
// Wird gerade gespielt? Auch aus einem anderen Prozess (hub.mjs) zu sehen. Ohne slug: irgendein Spiel
export const wirdGespielt = (root, slug = null) => kopien(root).some(k => (!slug || k.name.replace(/-[a-z0-9]+$/, '') === slug) && lebt(json(join(k.ordner, 'lauf.json'))?.pid))
export function raeumeKopien(root) { for (const k of kopien(root)) if (!lebt(json(join(k.ordner, 'lauf.json'))?.pid)) rmSync(k.ordner, { recursive: true, force: true }) }

// ---------- Bauen, während gespielt wird ----------
// Unity schreibt Dateien an Ort und Stelle neu, das träfe über die Verknüpfungen auch das laufende Spiel. Darum den alten Stand
// beiseite legen und in einen leeren Ordner bauen. → fertig(ok): bei Erfolg weg damit, sonst zurück.
const beiseite = s => dirname(s.programm) + '.vorher'
export function holeZurueck(s) {
  const alt = beiseite(s)
  if (!existsSync(alt)) return
  rmSync(dirname(s.programm), { recursive: true, force: true })
  renameSync(alt, dirname(s.programm))
}
export function machPlatz(s) {
  holeZurueck(s) // Rest eines abgebrochenen Baus
  try { if (statSync(s.programm).nlink < 2) return () => { } } catch { return () => { } }
  renameSync(dirname(s.programm), beiseite(s))
  return ok => { if (ok) rmSync(beiseite(s), { recursive: true, force: true }); else holeZurueck(s) }
}
// Gibt es ein Programm? Auch während daneben gebaut wird
export const programmDa = s => existsSync(s.programm) || existsSync(join(beiseite(s), basename(s.programm)))

// ---------- Austausch mit dem Spiel ----------
export function neuerAustausch(dir, { weiter = false } = {}) {
  mkdirSync(dir, { recursive: true })
  for (const n of readdirSync(dir)) if (!(weiter && n === 'weiter.json')) rmSync(join(dir, n), { recursive: true, force: true })
  return dir
}
export const kannF8 = dir => existsSync(join(dir, 'da.json'))
export const willNeustart = dir => json(join(dir, 'neustart.json'))
export const schreibeStand = (dir, st) => schreibe(join(dir, 'stand.json'), { zeit: Date.now(), lage: 'ruhe', text: '', auftrag: '', seit: 0, wartend: 0, neu: false, ...st })

const zahl = v => (Number.isFinite(v) ? Math.round(v * 100) / 100 : 0)
const punkt = p => ({ x: zahl(p?.x), y: zahl(p?.y), z: zahl(p?.z) })
const kurz = (t, n) => String(t ?? '').replace(/[\u0000-\u001f\u007f]+/g, ' ').trim().slice(0, n)
// Neue Wünsche abholen (und löschen) → [{ text, bild: data-URL|null, stelle: {szene, ort, blick, vorn} }]
export function holeWuensche(dir) {
  let namen; try { namen = readdirSync(dir).filter(n => /^wunsch-\d{14}-[0-9a-f]{6}\.json$/.test(n)).sort() } catch { return [] }
  return namen.map(n => {
    const f = join(dir, n), foto = f.replace(/json$/, 'jpg'), w = json(f)
    let bild = null
    try { const b = readFileSync(foto); if (b.length > 100 && b.length < 4e6) bild = 'data:image/jpeg;base64,' + b.toString('base64') } catch { }
    rmSync(f, { force: true }); rmSync(foto, { force: true })
    const text = typeof w?.text === 'string' ? w.text.trim().slice(0, 4000) : ''
    return text && { text, bild, stelle: { szene: kurz(w.szene, 80), ort: punkt(w.ort), blick: punkt(w.blick), vorn: (Array.isArray(w.vorn) ? w.vorn : []).slice(0, 6).map(x => kurz(x, 120)).filter(Boolean) } }
  }).filter(Boolean)
}

// ---------- Werte live ----------
const REGLER = s => { const m = new Map(); for (const r of json(join(s.ordner, 'werte.json'))?.regler || []) if (typeof r?.key === 'string') m.set(r.key, r.wert); return m }
// Beobachtet werte.json des Spiels. geaendert() → [{key, wert}] seit dem letzten Mal
export function werteWache(s) {
  const f = join(s.ordner, 'werte.json')
  let am = mtime(f), alt = REGLER(s)
  return {
    geaendert() {
      const jetzt = mtime(f); if (jetzt === am) return []
      const neu = REGLER(s); if (!neu.size) return [] // gerade halb geschrieben
      const l = [...neu].filter(([k, w]) => alt.get(k) !== w).map(([key, wert]) => ({ key, wert }))
      am = jetzt; alt = neu
      return l
    },
  }
}
// Werte in die werte.json neben dem laufenden Programm (liste „regler“) oder in die Hub-Datei (liste „werte“) eintragen
export function setzeWerte(f, werte, liste = 'regler') {
  const j = json(f) || {}, l = Array.isArray(j[liste]) ? j[liste] : []
  for (const { key, wert } of werte) { const r = l.find(x => x?.key === key); if (r) r.wert = wert; else l.push({ key, wert }) }
  schreibe(f, { ...j, [liste]: l })
}
