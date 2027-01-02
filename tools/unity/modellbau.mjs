// Modelle ohne Unity bauen und ansehen: startet die Python-Skripte aus „Modellbau~“ eines Spiels (Unity übersieht Ordner mit ~)
// und aus den gemeinsamen Ordnern, die es in spiel.json unter „modelle“ nennt (Basis/Figuren, Basis/Kampf).
// Ein Bild dauert Sekunden statt Minuten, und mehrere Helfer können gleichzeitig arbeiten. Aufruf: node tools/unity/hub.mjs modell <spiel> …
// Python und Blender (als Paket) holt der erste Aufruf einmal nach ~/.cache/game-creation-hub/, geprüft und ohne etwas am Rechner zu installieren.
import { createHash } from 'node:crypto'
import { spawn } from 'node:child_process'
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync, renameSync, rmSync, statSync, statfsSync } from 'node:fs'
import { availableParallelism, freemem, homedir, setPriority } from 'node:os'
import { dirname, join, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { PROJEKT } from './projekt.mjs'
import { wirdGespielt } from './wunsch.mjs'

const HIER = dirname(fileURLToPath(import.meta.url))
export const BASIS = PROJEKT + '/Assets/Basis/Modellbau~', ORDNER = 'Modellbau~', BILDER = '.spielwerk/unity/modell'
const cache = (env = process.env) => join(env.HOME || homedir(), '.cache/game-creation-hub')
const UV = { url: 'https://github.com/astral-sh/uv/releases/download/0.14.0/uv-x86_64-unknown-linux-gnu.tar.gz', sha256: '5ef099434875a9c9178db4c6d058b829f9b0619aaf9258ee38dec848acc216b9' }
const INTER = { url: 'https://github.com/rsms/inter/releases/download/v4.1/Inter-4.1.zip', sha256: '9883fdd4a49d4fb66bd8177ba6625ef9a64aa45899767dde3d36aa425756b11e' }
const PYTHON = '3.13', PAKETE = ['bpy==5.3.1', 'numpy==2.6.0', 'scipy==1.18.1', 'pillow==13.1.0', 'trimesh==5.2.6', 'shapely==2.2.0', 'mapbox_earcut==2.1.0']
const ROH = 'https://raw.githubusercontent.com/jkrr188/Game-Creation-Hub/'
const MERKMAL = createHash('sha256').update([UV.sha256, INTER.sha256, PYTHON, ...PAKETE].join()).digest('hex').slice(0, 12)
// So viele Skripte rechnen gleichzeitig: auf starken Rechnern 5 (ab 20 Kernen und 10 GB frei), sonst und neben einem laufenden Spiel 3
export const plaetze = (spielt, kerne = availableParallelism(), frei = freemem()) => Array.from({ length: !spielt && kerne >= 20 && frei > 10e9 ? 5 : 3 }, (_, i) => `platz-${i + 1}`)
const schlaf = ms => new Promise(r => setTimeout(r, ms))
const lebt = pid => { try { process.kill(pid, 0); return true } catch (e) { return e.code === 'EPERM' } }

// Schloss als Datei mit Prozessnummer, auch über Prozesse hinweg. namen = gleichwertige Plätze, der erste freie gilt → Funktion zum Freigeben
async function platz(dir, namen, signal) {
  mkdirSync(dir, { recursive: true })
  for (;;) {
    for (const n of namen) {
      const f = join(dir, n)
      try { writeFileSync(f, String(process.pid), { flag: 'wx' }); return () => rmSync(f, { force: true }) } catch (e) { if (e.code !== 'EEXIST') throw e }
      try { const pid = +readFileSync(f, 'utf8'), alt = Date.now() - statSync(f).mtimeMs; if (pid ? !lebt(pid) : alt > 5000) rmSync(f, { force: true }) } catch { }
    }
    if (signal?.aborted) throw Error('abgebrochen')
    await schlaf(300)
  }
}
async function hole({ url, sha256 }, ziel, signal) {
  const r = await fetch(url, { signal, headers: { 'user-agent': 'asset-fetch/1.0' } })
  if (!r.ok) throw Error(`Laden ging nicht (${r.status}): ${url}`)
  const b = Buffer.from(await r.arrayBuffer())
  if (createHash('sha256').update(b).digest('hex') !== sha256) throw Error('Geladene Datei stimmt nicht: ' + url)
  mkdirSync(dirname(ziel), { recursive: true }); writeFileSync(ziel + '.neu', b); renameSync(ziel + '.neu', ziel)
}
// → { code, text }. Beendet bei Abbruch oder nach ms die ganze Gruppe
function starte(cmd, args, { cwd, env, signal, ms, leise = false }) {
  return new Promise(ok => {
    const c = spawn(cmd, args, { cwd, env, stdio: ['ignore', 'pipe', 'pipe'], detached: true })
    if (leise && c.pid) try { setPriority(c.pid, 10) } catch { }
    let text = '', grund = ''
    const dazu = d => { text = (text + d).slice(-200000) }, weg = g => { grund ||= g; try { process.kill(-c.pid, 'SIGKILL') } catch { } }
    const uhr = setTimeout(() => weg('zeit'), ms), stop = () => weg('abgebrochen')
    c.stdout.on('data', dazu); c.stderr.on('data', dazu)
    if (signal?.aborted) stop(); signal?.addEventListener('abort', stop, { once: true })
    const ende = code => { clearTimeout(uhr); signal?.removeEventListener('abort', stop); ok({ code: grund ? 1 : code, text, grund }) }
    c.on('error', e => { text += e.message; ende(1) }); c.on('close', ende)
  })
}

export const fertigDa = (env = process.env) => !!env.SPIELWERK_PYTHON || existsSync(join(cache(env), 'python', MERKMAL, 'fertig'))
// Python, Blender und Schrift bereitlegen → Pfad zu Python. Einmal rund 600 MB, danach sofort
export async function einrichten({ signal, melde = () => { }, env = process.env } = {}) {
  if (env.SPIELWERK_PYTHON) return env.SPIELWERK_PYTHON
  const basis = join(cache(env), 'python'), ziel = join(basis, MERKMAL), py = join(ziel, 'umgebung/bin/python')
  if (fertigDa(env)) return py
  const frei = await platz(basis, ['schloss'], signal)
  try {
    if (fertigDa(env)) return py
    if (process.platform !== 'linux' || process.arch !== 'x64') throw Error('Modelle bauen geht nur unter Linux (x86-64).')
    const s = statfsSync(basis); if (s.bavail * s.bsize < 5e9) throw Error('Für den Modellbau fehlen 5 GB freier Platz.')
    melde('Modellbau wird einmalig eingerichtet (rund 600 MB, ein paar Minuten) …')
    for (const e of readdirSync(basis)) if (e !== 'schloss') rmSync(join(basis, e), { recursive: true, force: true })
    await Promise.all([hole(UV, join(ziel, 'uv.tar.gz'), signal), hole(INTER, join(ziel, 'inter.zip'), signal)])
    const u = { ...env, UV_PYTHON_INSTALL_DIR: join(ziel, 'python'), UV_CACHE_DIR: join(ziel, 'puffer'), UV_NO_CONFIG: '1' }, uv = join(ziel, 'uv')
    const schritt = async (cmd, ...args) => { const r = await starte(cmd, args, { cwd: ziel, env: u, signal, ms: 30 * 60000 }); if (r.code !== 0) throw Error(r.grund || r.text.trim().slice(-600)) }
    await schritt('tar', 'xzf', 'uv.tar.gz', '--strip-components=1')
    await schritt(uv, 'venv', '--managed-python', '--python', PYTHON, 'umgebung')
    await schritt(uv, 'pip', 'install', '--python', py, '--only-binary', ':all:', ...PAKETE)
    await schritt(py, '-I', '-c', 'import zipfile\nz = zipfile.ZipFile("inter.zip")\nfor n in z.namelist():\n  if n.startswith("extras/otf/") and n.endswith(".otf"): open("schrift/" + n.split("/")[-1], "wb").write(z.read(n))'.replace('import zipfile\n', 'import zipfile, os\nos.makedirs("schrift", exist_ok=True)\n'))
    for (const x of ['puffer', 'uv.tar.gz', 'inter.zip', 'uv', 'uvx']) rmSync(join(ziel, x), { recursive: true, force: true })
    writeFileSync(join(ziel, 'fertig'), new Date().toISOString())
    return py
  } catch (e) { rmSync(ziel, { recursive: true, force: true }); throw e } finally { frei() }
}

const zweck = f => { const m = readFileSync(f, 'utf8').slice(0, 3000).match(/^(?:#![^\n]*\n)?\s*"""([^\n]*)/); return m ? m[1].replace(/"""$/, '').trim() : '' }
// Was gibt es? → [{ name, pfad, zweck, basis, heim }]. heim = Ordner, zu dem das Skript gehört und in den allein es schreiben darf
// gemein = Ordner für mehrere Spiele (spiel.json, „modelle“): Die Skripte heißen „figuren/schau.py“, so bleibt jeder Name eindeutig
export function skripte(root, spiel) {
  const aus = (d, mehr, vorn = '') => { let l = []; try { l = readdirSync(d) } catch { } return l.filter(n => n.endsWith('.py')).sort().map(n => ({ name: vorn + n, pfad: join(d, n), zweck: zweck(join(d, n)), ...mehr })) }
  const eigen = spiel && { ordner: spiel.ordner, rel: spiel.rel, lager: spiel.slug }
  return [...(spiel ? aus(join(spiel.ordner, ORDNER), { basis: false, heim: eigen }) : []),
    ...(spiel?.modelle || []).flatMap(m => aus(join(m.ordner, ORDNER), { basis: false, gemein: m.rel, heim: { ordner: m.ordner, rel: m.rel, lager: 'basis-' + m.name } }, m.name + '/')),
    ...aus(join(root, BASIS), { basis: true, heim: eigen })]
}
// „schau.py“ ohne Ordner davor geht auch, solange nur ein Skript so heißt
function welches(l, name) {
  const gleich = l.filter(x => x.pfad.endsWith('/' + name))
  return l.find(x => x.name === name) || (/^[\w.-]+$/.test(name) && gleich.length === 1 ? gleich[0] : undefined)
}
// Abschnitt für den Auftrag an Claude: was sich an den Modellen ändern lässt. Leer, wenn zum Spiel keine Modell-Skripte gehören
export function modellText(root, spiel) {
  const alle = skripte(root, spiel).filter(s => !s.basis)
  return [spiel, ...(spiel?.modelle || [])].map(o => {
    const l = alle.filter(s => s.heim.ordner === o?.ordner), vertrag = l.length && existsSync(join(o.ordner, ORDNER, 'VERTRAG.md'))
    if (!l.length) return ''
    return `${o.rel}/${ORDNER}/${l[0].gemein ? ' (gemeinsam: Änderungen gelten für alle Spiele, die es benutzen)' : ''}:\n` + l.map(s => `- ${s.name}: ${s.zweck}`).join('\n') +
      (vertrag ? `\nZuerst lesen: ${o.rel}/${ORDNER}/VERTRAG.md (Maße, Teile, Regeln).` : '')
  }).filter(Boolean).join('\n')
}

// Ein Skript laufen lassen → { ok, text, bilder:[Pfad ab Repo] }
export async function modell(root, spiel, skript, args, { signal, melde, env = process.env } = {}) {
  const s = welches(skripte(root, spiel), String(skript))
  if (!s) return { ok: false, text: `Skript „${skript}“ gibt es nicht. Da sind: ${skripte(root, spiel).map(x => x.name).join(', ') || 'keine'}`, bilder: [] }
  const lager = join(cache(env), s.heim.lager)
  let quellen = []; try { quellen = JSON.parse(readFileSync(join(s.heim.ordner, ORDNER, 'quellen.json'), 'utf8')) } catch { }
  quellen = (Array.isArray(quellen) ? quellen : []).filter(q => !existsSync(join(lager, String(q.datei))))
  for (const q of quellen) if (!/^[\w.-]+$/.test(q.datei) || !String(q.url).startsWith(ROH)) throw Error('quellen.json nennt eine fremde Adresse')
  if (quellen.length) {
    const frei = await platz(lager, ['schloss'], signal) // mehrere Helfer starten zugleich: nur einer lädt
    try { for (const q of quellen) if (!existsSync(join(lager, q.datei))) await hole(q, join(lager, q.datei), signal) } finally { frei() }
  }
  const py = await einrichten({ signal, melde, env })
  const nr = Date.now().toString(36) + process.pid.toString(36), aus = join(resolve(root), BILDER, spiel.slug, nr), tmp = join(aus, 'tmp')
  mkdirSync(tmp, { recursive: true })
  const spielt = wirdGespielt(root), voll = setTimeout(() => melde?.('Alle Plätze sind belegt, das Skript startet, sobald einer frei ist.'), 15000)
  const frei = await platz(join(resolve(root), BILDER), plaetze(spielt), signal).finally(() => clearTimeout(voll))
  try {
    const r = await starte(py, [join(HIER, 'modellbau/los.py'), s.pfad, ...args], { cwd: s.heim.ordner, signal, ms: 15 * 60000, leise: true, env: {
      PATH: env.PATH, HOME: env.HOME || homedir(), LANG: 'C.UTF-8', TMPDIR: tmp, PYTHONDONTWRITEBYTECODE: '1', PYTHONWARNINGS: 'ignore', PYTHONUNBUFFERED: '1',
      BLENDER_USER_RESOURCES: tmp, MODELL_AUS: aus, MODELL_SPIEL: s.heim.ordner, MODELL_LAGER: lager, MODELL_SCHRIFT: join(cache(env), 'python', MERKMAL, 'schrift'), ...(spielt || env.MODELL_GERAET === 'cpu' ? { MODELL_GERAET: 'cpu' } : {}),
      MODELL_DARF: [aus, s.heim.ordner, lager].join(':') } })
    const text = r.text.split('\n').filter(z => z.trim() && !/^\d\d:\d\d[.:]\d+ |^Bild |^Fra:|^Saved:/.test(z)).join('\n').slice(-6000)
    const bilder = readdirSync(aus).filter(n => /\.(jpg|png)$/.test(n)).sort().map(n => relative(resolve(root), join(aus, n)))
    return { ok: r.code === 0, text: (r.grund === 'zeit' ? 'Nach 15 Minuten abgebrochen.\n' : '') + text, bilder }
  } finally { frei(); rmSync(tmp, { recursive: true, force: true }); aufraeumen(join(resolve(root), BILDER, spiel.slug)) }
}
// Nur die letzten 40 Aufrufe behalten
function aufraeumen(d) { try { for (const n of readdirSync(d).sort().slice(0, -40)) rmSync(join(d, n), { recursive: true, force: true }) } catch { } }
