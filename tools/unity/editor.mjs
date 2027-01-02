// EINE Stelle für alles, was den Unity-Editor oder ein gebautes Unity-Spiel startet.
// Auftrag an Unity = Datei Library/Hub/auftrag.json, Antwort = Library/Hub/ergebnis-<id>.json (Gegenstück: Assets/Basis/Hub/Editor/HubWerkzeug.cs).
// Ist das Projekt im Editor offen, arbeitet der offene Editor den Auftrag ab (schnell); sonst startet Unity ohne Fenster (-batchmode).
import { spawn } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { existsSync, readFileSync, writeFileSync, renameSync, mkdirSync, rmSync, openSync, readSync, closeSync, fstatSync, statSync, readdirSync, copyFileSync } from 'node:fs'
import { join, dirname } from 'node:path'
import { homedir, setPriority } from 'node:os'
import { PROJEKT, alteSzenen, beginneSzenen } from './projekt.mjs'
import { sicherstellen } from './repertoire.mjs'
import { machPlatz, wirdGespielt, legWelt } from './wunsch.mjs'

const STANDARD = '6000.3.31f1'
const MIN = 60000
const json = f => { try { return JSON.parse(readFileSync(f, 'utf8')) } catch { return null } }
const lebt = pid => { if (!Number.isInteger(pid) || pid < 2) return false; try { process.kill(pid, 0); return true } catch (e) { return e.code === 'EPERM' } }
const schlaf = (ms, signal) => new Promise(ok => { const t = setTimeout(ende, ms); function ende() { clearTimeout(t); signal?.removeEventListener('abort', ende); ok() } signal?.addEventListener('abort', ende, { once: true }) })
export const atomar = (f, v) => { writeFileSync(f + '.neu', typeof v === 'string' ? v : JSON.stringify(v)); renameSync(f + '.neu', f) }

export function editorPfad(root, env = process.env) {
  if (env.SPIELWERK_UNITY) return env.SPIELWERK_UNITY
  let v = STANDARD
  try { v = readFileSync(join(root, PROJEKT, 'ProjectSettings/ProjectVersion.txt'), 'utf8').match(/m_EditorVersion:\s*(\S+)/)?.[1] || v } catch { }
  return join(env.HOME || homedir(), 'Unity/Hub/Editor', v, 'Editor/Unity')
}
// → { bereit, grund }: kann auf diesem Rechner gebaut werden?
export function bereit(root, env = process.env) {
  if (!existsSync(join(root, PROJEKT, 'ProjectSettings/ProjectVersion.txt'))) return { bereit: false, grund: 'Das Unity-Projekt ist noch nicht da.' }
  const p = editorPfad(root, env)
  return existsSync(p) ? { bereit: true, grund: null } : { bereit: false, grund: 'Unity ist auf diesem Rechner nicht installiert (gesucht: ' + p.replace(env.HOME || homedir(), '~') + ').' }
}
// Laptop mit zwei Grafikkarten: ohne diese Schalter rechnet die eingebaute
export const grafikEnv = (env = process.env) => (existsSync('/proc/driver/nvidia') ? { ...env, __NV_PRIME_RENDER_OFFLOAD: '1', __GLX_VENDOR_LIBRARY_NAME: 'nvidia', __VK_LAYER_NV_optimus: 'NVIDIA_only' } : { ...env })

const hubDir = root => join(root, PROJEKT, 'Library/Hub')
// Offener Editor mit diesem Projekt (Lebenszeichen vom HubWerkzeug + Prozess lebt wirklich und ist Unity)
export function editorOffen(root) {
  const e = json(join(hubDir(root), 'editor.json'))
  if (!e || !lebt(e.pid)) return null
  try { if (!/unity/i.test(readFileSync(`/proc/${e.pid}/cmdline`, 'utf8'))) return null } catch { }
  return e
}

// Arbeitet gerade ein Prozess (Dienst oder hub.mjs) mit Unity? Unity läuft weiter, wenn der Dienst dabei endet, darum steht seine Nummer mit im Schloss.
const unityLebt = pid => { if (!lebt(pid)) return false; try { return readFileSync(`/proc/${pid}/cmdline`, 'utf8').includes('-batchmode') } catch { return true } }
const haelt = w => lebt(w?.pid) || unityLebt(w?.unity)
export const wirdGebaut = root => haelt(json(join(hubDir(root), 'schloss.json')))

// Ein Unity-Auftrag zur Zeit, auch über Prozesse hinweg (Dienst und tools/unity/hub.mjs)
async function schloss(root, signal) {
  const f = join(hubDir(root), 'schloss.json')
  mkdirSync(hubDir(root), { recursive: true })
  for (;;) {
    if (signal?.aborted) return null
    try { writeFileSync(f, JSON.stringify({ pid: process.pid }), { flag: 'wx' }); return () => rmSync(f, { force: true }) } catch (e) { if (e.code !== 'EEXIST') throw e }
    const w = json(f)
    if (w && !haelt(w)) rmSync(f, { force: true }); else await schlaf(400, signal)
  }
}

// Unity bleibt manchmal stehen (25.12.2026: 2 von 14 Starts): Burst lädt seine Bibliothek, während die Speicherbereinigung alle Threads anhält, beide warten für immer.
// Das passiert vor unserem Bau, letzte Log-Zeile ist „Unloading … Unused Serialized files“, dort reicht ein Sechstel der Wartezeit. Dann beenden und neu versuchen.
const BURST_HAENGER = /Unloading \d+ Unused Serialized files[^\n]*\s*$/, LAEUFE = 3
const STILL_MS = 120000, HAENGT = 'Unity ist dreimal hintereinander stehen geblieben. Versuch es gleich noch einmal.'
// Rechenzeit aller Prozesse eines Laufs (Unity, Shader-Compiler …) in Hundertstelsekunden: Map pid → Zeit, null = lässt sich nicht lesen
function rechenzeit(sitzung) {
  const m = new Map()
  try { for (const p of readdirSync('/proc')) if (/^\d+$/.test(p)) try { const s = readFileSync(`/proc/${p}/stat`, 'utf8'), f = s.slice(s.lastIndexOf(')') + 2).split(' '); if (+f[3] === sitzung) m.set(p, +f[11] + +f[12]) } catch { } } catch { return null }
  return m.size ? m : null
}
const logEnde = f => { let fd; try { fd = openSync(f, 'r'); const g = fstatSync(fd).size, b = Buffer.alloc(Math.min(g, 400)); readSync(fd, b, 0, b.length, g - b.length); return b.toString('utf8') } catch { return '' } finally { if (fd !== undefined) closeSync(fd) } }
// ruft haengt(), wenn stillMs lang weder das Log wächst noch gerechnet wird (unter 3 % eines Kerns) → Funktion zum Aufhören
function wacheStillstand(pid, log, stillMs, haengt) {
  const takt = stillMs / 24, groesse = () => { try { return statSync(log).size } catch { return 0 } }
  let cpu = rechenzeit(pid), gr = groesse(), seit = Date.now()
  const uhr = setInterval(() => {
    const c = rechenzeit(pid), g = groesse(); let mehr = 0
    for (const [p, z] of c || []) mehr += Math.max(0, z - (cpu?.get(p) || 0))
    if (!c || g !== gr || mehr > takt / 10 * 0.03) seit = Date.now()
    cpu = c; gr = g
    const still = Date.now() - seit
    if (still >= stillMs || (still >= stillMs / 6 && BURST_HAENGER.test(logEnde(log)))) { clearInterval(uhr); haengt() }
  }, takt)
  return () => clearInterval(uhr)
}
async function batch(root, args, o) {
  let r = await einLauf(root, args, o)
  for (let i = 1; i < LAEUFE && r.grund === 'haengt' && !o.signal?.aborted; i++) { console.error('Unity stand still und wird neu gestartet, Log: Library/Hub/batch-haengt.log'); r = await einLauf(root, args, o) }
  if (r.grund === 'haengt' && o.signal?.aborted) r.grund = 'abgebrochen'
  return r
}
// Unity ohne Fenster. → { code, log, grund: null | 'abgebrochen' | 'zeit' | 'haengt' }
function einLauf(root, args, { signal, timeout, env = process.env }) {
  const log = join(hubDir(root), 'batch.log')
  rmSync(log, { force: true })
  const erster = ersterStart(root) // richtet das Projekt ein und lädt Pakete: dabei darf es lange still sein
  return new Promise(ok => {
    const c = spawn(editorPfad(root, env), ['-batchmode', '-force-vulkan', '-projectPath', join(root, PROJEKT), '-logFile', log, ...args], { cwd: join(root, PROJEKT), env: grafikEnv(env), stdio: 'ignore', detached: true })
    if (c.pid) try { atomar(join(hubDir(root), 'schloss.json'), { pid: process.pid, unity: c.pid }) } catch { }
    // Spielt Joni nebenher, geht das Spiel vor
    if (c.pid && wirdGespielt(root)) try { setPriority(c.pid, 10) } catch { }
    let grund = null, fertig = false
    const toete = g => { grund ??= g; try { process.kill(-c.pid, 'SIGTERM') } catch { } setTimeout(() => { if (!fertig) try { process.kill(-c.pid, 'SIGKILL') } catch { } }, 8000).unref() }
    const stop = () => toete('abgebrochen'), uhr = setTimeout(() => toete('zeit'), timeout)
    const ruhe = !c.pid || erster ? () => { } : wacheStillstand(c.pid, log, Number(env.SPIELWERK_STILL_MS) || STILL_MS, () => { try { copyFileSync(log, join(hubDir(root), 'batch-haengt.log')) } catch { } toete('haengt') })
    const ende = code => { if (fertig) return; fertig = true; clearTimeout(uhr); ruhe(); signal?.removeEventListener('abort', stop); let t = ''; try { t = readFileSync(log, 'utf8') } catch { } ok({ code, log: t, grund }) }
    if (signal?.aborted) stop(); signal?.addEventListener('abort', stop, { once: true })
    c.on('error', () => ende(-1)); c.on('close', ende)
  })
}
// Woran arbeitet Unity gerade? Letzte bekannte Zeile am Ende des Logs → { text, still } (still = Sekunden ohne neue Log-Zeile) oder null
const PHASEN = [
  [/^Start importing |^Refreshing native plugins|^Asset Pipeline Refresh/, 'Dateien einlesen'],
  [/^\[Package Manager\] Done|^\[Licensing::Module\] Trying/, 'Unity startet'],
  [/^\[ScriptCompilation\]|^\*\*\* Tundra|^Reloading assemblies/, 'Code übersetzen'],
  [/^Compiling (compute )?shader|^\s*(Full|After \w+|After) .*variants?\b|Shader variants?/i, 'Grafik vorbereiten (Shader)'],
  [/^Opening scene|^Loaded scene (?!'Temp\/)/, 'Szene laden'],
  [/^Building scene|^Build Report|^Build Finished/, 'Programm schreiben'],
]
export function logPhase(text) {
  for (const z of String(text).split('\n').reverse()) { const t = PHASEN.find(([re]) => re.test(z)); if (t) return t[1] }
  return null
}
export function bauPhase(root) {
  let fd
  try { const f = join(hubDir(root), 'laden.txt'); return { text: readFileSync(f, 'utf8'), still: 0 } } catch { }
  try {
    fd = openSync(join(hubDir(root), 'batch.log'), 'r')
    const st = fstatSync(fd), n = Math.min(st.size, 65536), b = Buffer.alloc(n)
    readSync(fd, b, 0, n, st.size - n)
    return { text: logPhase(b.toString('utf8')) || 'Unity startet', still: Math.round((Date.now() - st.mtimeMs) / 1000) }
  } catch { return null } finally { if (fd !== undefined) closeSync(fd) }
}
// Noch nie geöffnet: Unity muss erst das ganze Projekt einlesen
export const ersterStart = root => !existsSync(join(root, PROJEKT, 'Library/ArtifactDB'))
// Fehler aus dem Unity-Log: C#-Fehler, sonst die bekannten Start-Probleme
export function logFehler(log) {
  const l = [...String(log).matchAll(/^(\S[^\n(]*\.cs)\((\d+),\d+\): error (CS\d+: [^\n]*)/gm)].map(m => ({ datei: m[1], zeile: +m[2], text: m[3].slice(0, 300) }))
  const da = new Set()
  return l.filter(f => { const k = f.datei + f.zeile + f.text; return !da.has(k) && da.add(k) }).slice(0, 20)
}
function logGrund(log) {
  if (/another Unity instance is running/i.test(log)) return 'Das Projekt ist im Unity-Editor offen, aber der Editor antwortet dem Hub nicht. Klick einmal ins Unity-Fenster oder schließ es.'
  if (/no valid.*license|license.*(expired|not found)|No ULF license/i.test(log)) return 'Unity findet keine Lizenz. Öffne einmal den Unity Hub und melde dich an.'
  if (/no space left on device|disk full/i.test(log)) return 'Die Festplatte ist voll.'
  const z = String(log).split('\n').filter(x => /exception|error/i.test(x) && !/^\s*at /.test(x)).at(-1)
  return 'Unity hat abgebrochen' + (z ? ': ' + z.trim().slice(0, 300) : '. Mehr steht in unity/GameCreationHub/Library/Hub/batch.log.')
}

// Szenen, die das Bau-Skript stehen ließ (Unity meldet dabei keinen Fehler): Namen und Grund stehen im Log
function ausgelassenText(log, ids) {
  const l = [...new Set([...String(log).matchAll(/^(?:[A-ZÄÖÜ]{3,} )?(.{1,60}?) nicht gebaut, (aus dem Repertoire fehlt .{1,300}?)(?:\. Laden:.*)?$/gm)].map(m => `${m[1]} (${m[2]})`))]
  return `Nicht neu gebaut: ${l.join(', ') || ids.join(', ')}. Dort bleibt der alte Stand. Der Hub versucht es in 30 Minuten wieder, oder sobald sich daran etwas ändert.`
}

// Nach einem Update des Hubs merkt sich Unity manchmal Skripte ohne ihre Klasse, dann stürzt das gebaute Spiel beim Start ab („level0 is corrupted“, 2.1.2027).
// Der normale Bau repariert das selbst (LiesLoseSkripteNeu), eigene Bau-Methoden nicht: darum davor ein kurzer Lauf, nur wenn sich die Hub-Skripte geändert haben.
async function skripteNachUpdate(root, o) {
  const d = join(root, PROJEKT, 'Assets/Basis/Hub/Runtime'), dir = hubDir(root), merk = join(dir, 'skripte.txt')
  let stand = ''
  try { stand = readdirSync(d).filter(n => n.endsWith('.cs')).sort().map(n => { const s = statSync(join(d, n)); return `${n} ${s.size} ${Math.round(s.mtimeMs)}` }).join('\n') } catch { }
  let alt = null; try { alt = readFileSync(merk, 'utf8') } catch { }
  if (!stand || stand === alt) return
  const id = 'skripte-' + randomBytes(3).toString('hex'), datei = join(dir, 'batch-auftrag.json'), antwort = join(dir, `ergebnis-${id}.json`)
  atomar(datei, { id, art: 'skripte', slug: '', szene: '', ausgabe: '' })
  await batch(root, ['-executeMethod', 'Basis.Hub.Editor.HubWerkzeug.Batch', '-hubAuftrag', datei], o)
  // Ging es schief (C#-Fehler), meldet das gleich der Bau selbst, und der nächste versucht es wieder
  if (json(antwort)?.ok === true) atomar(merk, stand)
  rmSync(antwort, { force: true })
}

// nurSzene = Kennung aus spiel.json „szenen“: nur diese Szene neu bauen, andere veraltete bleiben bis zum nächsten vollen Bau liegen
// art: 'kompilieren' | 'szene' | 'bauen' | 'bilder' → { ok, meldung, fehler:[{datei,zeile,text}], sekunden, zeit, abgebrochen?, ausgelassen? }. Wirft nicht.
//   bilder = ohne Programm und Fenster: veraltete Szenen bauen und im selben Unity-Start fotografieren (HubBilder.cs), nach „ordner“; an = Name eines Dings, das von nah gezeigt wird → dazu bilder:[Datei], meldungen:[]
//     Spiele ohne eigene Bau-Methode brauchen vorher einen Auftrag „szene“
//   zeit = Beginn des Baus (für „veraltet“): Was danach geändert wurde, steckt nicht sicher drin · ausgelassen = Satz, welche Szenen der Bau übersprungen hat
export async function auftrag(root, { art, spiel = null, nurSzene = null, ordner = null, an = null }, { signal, timeout = 60 * MIN, env = process.env } = {}) {
  let hinweise = [], platz = null, gut = false, ausgelassen = null, zeit = 0
  const start = Date.now(), erg = o => { gut = o.ok === true; return { ok: false, fehler: [], sekunden: Math.round((Date.now() - start) / 1000), zeit, ...(ausgelassen && { ausgelassen }), ...o, meldung: [o.meldung, ausgelassen, ...hinweise].filter(Boolean).join('\n') } }
  const b = bereit(root, env); if (!b.bereit) return erg({ meldung: b.grund })
  const auf = await schloss(root, signal)
  if (!auf) return erg({ meldung: 'abgebrochen', abgebrochen: true })
  zeit = Date.now() + 1 // Dateizeiten sind genauer als Date.now()
  try {
    // Materialien, Modelle und Himmel, die der Code als „rep:<id>“ nennt und die noch nicht auf der Platte sind
    if (spiel && art !== 'kompilieren') hinweise = await sicherstellen(root, spiel.ordner, { signal, melde: t => atomar(join(hubDir(root), 'laden.txt'), t) })
    if (signal?.aborted) return erg({ meldung: 'abgebrochen', abgebrochen: true })
    rmSync(join(hubDir(root), 'laden.txt'), { force: true })
    const offen = editorOffen(root)
    if (art === 'bauen' && spiel) platz = machPlatz(spiel)
    const lauf = async (...m) => {
      const r = await batch(root, ['-quit', '-executeMethod', ...m], { signal, timeout, env }), fehler = logFehler(r.log)
      return { log: r.log, wie: fehler.length ? 'nichts' : r.grund || r.code !== 1 ? 'abbruch' : 'fehler', err: r.grund ? { meldung: r.grund === 'zeit' ? 'Der Bau hat zu lange gedauert.' : r.grund === 'haengt' ? HAENGT : 'abgebrochen', abgebrochen: r.grund === 'abgebrochen' } : r.code !== 0 ? { meldung: logGrund(r.log), fehler } : null }
    }
    // Eigene Bau-Methode eines Spiels: läuft nur ohne offenen Editor
    if (art === 'bilder' || (art !== 'kompilieren' && spiel?.bauMethode)) {
      if (offen) return erg({ meldung: art === 'bilder' ? 'Diese Bilder gehen nur bei geschlossenem Unity-Editor.' : 'Dieses Spiel lässt sich nur bei geschlossenem Unity-Editor bauen.' })
      await skripteNachUpdate(root, { signal, timeout, env })
      if (signal?.aborted) return erg({ meldung: 'abgebrochen', abgebrochen: true })
      // Mehrere Szenen: nur die bauen, die sich geändert haben (szene ohne Angabe = alle). Ist alles Material da, bekommen auch zuletzt übersprungene eine neue Chance
      const alt = art === 'szene' ? spiel.szenen.length ? spiel.szenen.map(s => s.id) : ['szene'] : alteSzenen(root, spiel, !hinweise.length), dran = nurSzene ? alt.filter(s => s === nurSzene) : alt
      if (art === 'bilder') {
        const alle = spiel.szenen.length ? spiel.szenen : [{ id: 'szene', szene: spiel.szene }], bauen = spiel.szeneMethode ? dran : []
        const zeigen = (nurSzene ? [nurSzene] : bauen.length ? bauen.slice(0, an ? 1 : 3) : [alle[0].id]).map(id => alle.find(s => s.id === id).szene)
        rmSync(ordner, { recursive: true, force: true }); mkdirSync(ordner, { recursive: true })
        const fertig = bauen.length ? beginneSzenen(root, spiel, bauen, zeit) : () => []
        const r = await lauf('Basis.Hub.Editor.HubBilder.Lauf', '-hubSzenenPfade', zeigen.join(), '-hubFotos', ordner, ...(bauen.length ? ['-hubBau', spiel.szeneMethode, ...(spiel.szenen.length ? ['-hubSzenen', bauen.join()] : [])] : []), ...(an ? ['-hubAn', an] : []))
        const weg = fertig(r.err ? r.wie : 'ok'); if (r.err) return erg(r.err)
        if (weg.length) ausgelassen = ausgelassenText(r.log, weg)
        const b = json(join(ordner, 'bilder.json')), da = (b?.bilder || []).map(x => x.datei).filter(x => /^[a-z0-9_-]+\.jpg$/.test(x) && existsSync(join(ordner, x)))
        return erg({ ok: da.length > 0, bilder: da, meldung: [bauen.length || !spiel.szeneMethode ? '' : 'Die Szene war schon aktuell.', ...(b?.meldungen || []), da.length ? '' : 'Unity hat keine Bilder geschrieben.'].filter(Boolean).join('\n') })
      }
      if (dran.length && spiel.szeneMethode) {
        const fertig = beginneSzenen(root, spiel, dran, zeit), r = await lauf(spiel.szeneMethode, ...(spiel.szenen.length ? ['-hubSzenen', dran.join()] : []))
        const weg = fertig(r.err ? r.wie : 'ok')
        if (r.err) return erg(r.err)
        if (weg.length) ausgelassen = ausgelassenText(r.log, weg)
      }
      if (art === 'bauen') { const r = await lauf(spiel.bauMethode); if (r.err) return erg(r.err) }
      return art === 'szene' || existsSync(spiel.programm) ? erg({ ok: true }) : erg({ meldung: 'Unity hat kein Programm geschrieben.' })
    }
    const id = Date.now().toString(36) + randomBytes(3).toString('hex'), dir = hubDir(root), antwort = join(dir, `ergebnis-${id}.json`)
    const a = { id, art, slug: spiel?.name || '', szene: spiel?.szene || '', ausgabe: spiel?.programm || '' }
    const lies = () => { const r = json(antwort); if (r) rmSync(antwort, { force: true }); return r && erg({ ok: r.ok === true, meldung: String(r.meldung || ''), fehler: Array.isArray(r.fehler) ? r.fehler.slice(0, 20) : [] }) }
    if (spiel) mkdirSync(join(spiel.programm, '..'), { recursive: true })
    if (offen) {
      atomar(join(dir, 'auftrag.json'), a)
      while (Date.now() - start < timeout) {
        const r = lies(); if (r) return r
        if (signal?.aborted) { rmSync(join(dir, 'auftrag.json'), { force: true }); return erg({ meldung: 'abgebrochen', abgebrochen: true }) }
        if (!lebt(offen.pid)) { await schlaf(300); return lies() || erg({ meldung: 'Der Unity-Editor wurde während des Auftrags geschlossen.' }) }
        await schlaf(400, signal)
      }
      return erg({ meldung: 'Der Unity-Editor hat nicht geantwortet.' })
    }
    const datei = join(dir, 'batch-auftrag.json'); atomar(datei, a)
    const r = await batch(root, ['-executeMethod', 'Basis.Hub.Editor.HubWerkzeug.Batch', '-hubAuftrag', datei], { signal, timeout, env })
    if (r.grund) return erg({ meldung: r.grund === 'zeit' ? 'Unity hat zu lange gebraucht.' : r.grund === 'haengt' ? HAENGT : 'abgebrochen', abgebrochen: r.grund === 'abgebrochen' })
    const e = lies(); if (e) return e
    const f = logFehler(r.log)
    return erg({ meldung: f.length ? 'Der Code hat Fehler.' : r.code === -1 ? 'Unity ließ sich nicht starten.' : logGrund(r.log), fehler: f })
  } finally { try { const da = gut && !!spiel && existsSync(spiel.programm); platz?.(da); if (platz && da) legWelt(spiel, dirname(spiel.programm)) } catch (e) { console.error('Nach dem Bau', e.message) } finally { auf() } }
}
export const ergebnisText = r => [r.meldung, ...(r.fehler || []).map(f => f.datei ? `${f.datei}:${f.zeile}: ${f.text}` : f.text)].filter(Boolean).join('\n')

// Gebautes Spiel im eigenen Fenster starten → Kindprozess (läuft weiter, wenn der Dienst endet)
export function starte(spiel, { log, werte, env = process.env, args = [] } = {}) {
  const c = spawn(spiel.programm, ['-force-vulkan', ...(log ? ['-logFile', log] : []), ...(werte ? ['-hubWerte', werte] : []), ...args], { cwd: join(spiel.programm, '..'), env: grafikEnv(env), stdio: 'ignore', detached: true })
  c.unref()
  return c
}

// Prüflauf des echten Spiels: startet mit -hubPruefung, das Spiel fotografiert sich selbst und beendet sich (HubPruefung.cs).
// → Bericht für die Fertig-Checkliste (tools/checkliste.mjs). Wirft nicht.
export async function pruefe(spiel, { out, signal, dauer = 12, tiefe = 'kurz', szene = null, env = process.env } = {}) {
  const start = Date.now(), b = { version: 1, verfuegbar: true, slug: spiel.id, tiefe, bilder: [], pixel: {}, spielFehler: [] }
  const ende = o => Object.assign(b, o, { secs: Math.round((Date.now() - start) / 1000) })
  const startet = (ok, fehler = null, ladeSek = null) => ({ ok, fehler, titel: spiel.title, ladeSek })
  if (!env.DISPLAY && !env.WAYLAND_DISPLAY && !env.SPIELWERK_UNITY) return ende({ verfuegbar: false, grund: 'Kein Bildschirm da, das Spiel lässt sich nicht öffnen.' })
  mkdirSync(out, { recursive: true })
  try { legWelt(spiel, dirname(spiel.programm)) } catch (e) { console.error('welt.json', e.message) }
  const log = join(out, 'spiel.log'), bericht = join(out, 'spiel-bericht.json'); rmSync(bericht, { force: true })
  const code = await new Promise(ok => {
    let c; try { c = starte(spiel, { log, env, args: ['-hubPruefung', out, '-hubDauer', String(dauer), ...(szene ? ['-hubSzene', szene] : []), '-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '900'] }) } catch { return ok('start') }
    let grund = null
    const toete = g => { grund ??= g; try { process.kill(-c.pid, 'SIGKILL') } catch { } }
    const uhr = setTimeout(() => toete('zeit'), (dauer + 180) * 1000), stop = () => toete('abgebrochen')
    signal?.addEventListener('abort', stop, { once: true }); if (signal?.aborted) stop()
    const zu = x => { clearTimeout(uhr); signal?.removeEventListener('abort', stop); ok(grund ?? x) }
    c.on('error', () => zu('start')); c.on('close', zu)
  })
  if (code === 'abgebrochen') return ende({ abgebrochen: 'abgebrochen' })
  const r = json(bericht)
  if (!r) {
    let t = ''; try { t = readFileSync(log, 'utf8') } catch { }
    const z = t.split('\n').find(x => /exception|crash|fatal/i.test(x))
    return ende({ start: startet(false, code === 'start' ? 'Das Programm ließ sich nicht starten.' : code === 'zeit' ? 'Das Spiel hängt: nach ' + (dauer + 180) + ' s kam kein Bericht.' : `Das Spiel hat sich beendet (Code ${code})${z ? ': ' + z.trim().slice(0, 300) : ''}`) })
  }
  const l = v => (Array.isArray(v) ? v : [])
  return ende({
    start: startet(true, null, Number.isFinite(r.ladeSek) ? r.ladeSek : null),
    spielFehler: l(r.fehler).slice(0, 20).map(m => ({ hook: 'spiel', msg: String(m) })),
    bilder: l(r.bilder).filter(x => typeof x?.datei === 'string' && /^[a-z0-9_-]+\.jpg$/.test(x.datei) && existsSync(join(out, x.datei))).map(x => ({ name: String(x.name), datei: x.datei })),
    pixel: Object.fromEntries(l(r.pixel).filter(p => p && typeof p.name === 'string').map(({ name, ...p }) => [name, p])),
    unity: { fps: Number(r.fps) || null, p95: Number(r.p95ms) || null, pitchLen: spiel.pitch.length, tasten: spiel.tasten.length, regler: spiel.regler.length, gruppen: new Set(spiel.regler.map(x => x.group)).size },
  })
}
