// Lokaler Spielwerk-Dienst: zeigt den Hub auf localhost, baut bei Änderungen neu und
// verbindet den Chat mit Claude Code auf diesem PC (dein eigener Claude-Login).
// Start: node tools/hub-server.mjs  (macht normalerweise start-spielwerk.sh)
import { createServer } from 'node:http'
import { spawn, execFile } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync, writeFileSync, existsSync, mkdirSync, watch, statSync } from 'node:fs'
import { join, extname, resolve, sep, dirname, basename } from 'node:path'
import { fileURLToPath } from 'node:url'

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const PORT = Number(process.env.SPIELWERK_PORT || 5178)
const CLAUDE = process.env.CLAUDE_BIN || 'claude'
const DIST = join(ROOT, 'dist/hub')
const STATE = resolve(process.env.SPIELWERK_STATE || join(ROOT, '.spielwerk'))
const IDLE_MS = Number(process.env.SPIELWERK_IDLE_MIN || 45) * 60000
const TOKEN = randomBytes(24).toString('hex')
const ORIGINS = new Set([`http://localhost:${PORT}`, `http://127.0.0.1:${PORT}`])
const HOSTS = new Set([`localhost:${PORT}`, `127.0.0.1:${PORT}`])
const TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.svg': 'image/svg+xml', '.json': 'application/json', '.wasm': 'application/wasm', '.glb': 'model/gltf-binary', '.jpg': 'image/jpeg', '.webp': 'image/webp', '.ktx2': 'image/ktx2' }
// Claude darf nur Spielcode und Oberfläche ändern – nicht Bau-Skripte, Pakete, Tests oder .git
// (die führt der Dienst selbst aus). Modus „default“: alles Nicht-Erlaubte wird abgelehnt.
const EDITABLE = ['./games/**', './src/**', './CREDITS.md', './docs/**']
const ALLOWED_TOOLS = ['Read(./**)', 'Glob', 'Grep', ...EDITABLE.flatMap(p => [`Edit(${p})`, `Write(${p})`]), 'Bash(git status)', 'Bash(git diff)', 'Bash(git diff --stat)', 'Bash(git log --oneline -20)']
const DENIED_TOOLS = ['Edit(./package.json)', 'Write(./package.json)', 'Edit(./package-lock.json)', 'Write(./package-lock.json)', 'Edit(./tools/**)', 'Write(./tools/**)', 'Edit(./tests/**)', 'Write(./tests/**)', 'Edit(./.git/**)', 'Write(./.git/**)', 'WebFetch', 'WebSearch']
const SYSTEM = [
  'Du arbeitest in Spielwerk über den lokalen Chat im Browser. Joni sieht das Spiel live daneben.',
  'Antworte auf Deutsch, kurz und klar. Ändere das Spiel direkt in den Dateien.',
  'Die Vorschau baut und lädt nach deiner Antwort automatisch neu; du musst nichts veröffentlichen und nichts pushen.',
  'Speichern und Hochladen macht Joni mit dem Knopf „Speichern“.',
  'Du darfst nur Dateien in games/, src/, docs/ und CREDITS.md ändern; Bash nur für git status/diff. Bau-Skripte, Pakete und Tests sind gesperrt – wenn dafür etwas nötig wäre, sag Joni, dass er es in einer Claude-Code-Sitzung machen lassen soll.',
].join(' ')

mkdirSync(STATE, { recursive: true })
const load = (f, d) => { try { return JSON.parse(readFileSync(join(STATE, f), 'utf8')) } catch { return d } }
const save = (f, v) => { try { writeFileSync(join(STATE, f), JSON.stringify(v)) } catch (e) { console.error('speichern', f, e.message) } }

let sessionId = load('session.json', {}).id || null
let history = load('chat.json', [])
let run = null            // laufender Claude-Aufruf
let pendingReload = false
let building = null, buildAgain = false, lastBuild = { ok: false, err: 'noch nicht gebaut' }
let saving = false
let watchOk = true
const clients = new Set()
let lastActive = Date.now()

// ---------- Ereignisse an den Browser ----------
function send(ev) { const line = `data: ${JSON.stringify(ev)}\n\n`; for (const c of clients) c.write(line) }
function push(item) { history.push(item); if (history.length > 400) history = history.slice(-400); save('chat.json', history); send({ type: 'msg', m: item }) }

// ---------- Bauen + Neuladen ----------
function build() {
  if (building) { buildAgain = true; return building }
  building = new Promise(done => {
    execFile(process.execPath, ['tools/build.mjs'], { cwd: ROOT, timeout: 120000 }, (err, out, errOut) => {
      lastBuild = err ? { ok: false, err: (errOut || out || err.message).slice(-2000) } : { ok: true }
      building = null
      if (buildAgain) { buildAgain = false; build().then(done) } else done(lastBuild)
    })
  })
  return building
}
async function rebuildAndReload() {
  const r = await build()
  send({ type: 'build', ok: r.ok, err: r.err })
  if (r.ok) send({ type: 'reload' })
}
let watchTimer
function onChange() {
  clearTimeout(watchTimer)
  watchTimer = setTimeout(() => { if (run) pendingReload = true; else rebuildAndReload() }, 350)
}
for (const d of ['src', 'games']) { try { watch(join(ROOT, d), { recursive: true }, onChange) } catch (e) { watchOk = false; console.error('watch', d, e.message) } }

// ---------- Claude ----------
function claudeArgs() {
  const a = ['-p', '--output-format', 'stream-json', '--verbose', '--permission-mode', 'default',
    '--allowedTools', ...ALLOWED_TOOLS, '--disallowedTools', ...DENIED_TOOLS, '--append-system-prompt', SYSTEM]
  if (sessionId) a.push('--resume', sessionId)
  return a
}
const short = s => String(s ?? '').replace(ROOT + sep, '').slice(0, 120)
function toolLabel(name, inp = {}) {
  const icon = { Edit: '✎', Write: '✎', Read: '👁', Glob: '🔎', Grep: '🔎', Bash: '⚙' }[name] || '•'
  const what = inp.file_path || inp.command || inp.pattern || inp.path || ''
  return `${icon} ${name} ${short(what)}`.trim()
}
function handleEvent(ev) {
  if (ev.session_id && ev.session_id !== sessionId) { sessionId = ev.session_id; save('session.json', { id: sessionId }) }
  if (ev.type === 'assistant') {
    for (const c of ev.message?.content || []) {
      if (c.type === 'text' && c.text?.trim()) push({ role: 'claude', text: c.text.trim() })
      else if (c.type === 'tool_use') push({ role: 'tool', text: toolLabel(c.name, c.input) })
    }
  } else if (ev.type === 'result' && ev.is_error) {
    if (run) run.errShown = true
    const t = String(ev.result || ev.subtype || 'Fehler')
    if (/no conversation found|session.*not found/i.test(t)) { sessionId = null; save('session.json', {}); push({ role: 'error', text: 'Altes Gespräch nicht mehr da – bitte Nachricht nochmal senden (neues Gespräch).' }) }
    else push({ role: 'error', text: isLoginErr(t) ? LOGIN_MSG : t })
  }
}
const LOGIN_MSG = 'Claude ist nicht angemeldet. Einmal im Terminal „claude“ starten und anmelden.'
const isLoginErr = t => /\/login|log ?in|not authenticated|unauthori|credential/i.test(t)
function startRun(text) {
  push({ role: 'user', text })
  const child = spawn(CLAUDE, claudeArgs(), { cwd: ROOT, env: process.env, stdio: ['pipe', 'pipe', 'pipe'] })
  run = { child, stopped: false, errShown: false }
  child.stdout.setEncoding('utf8'); child.stderr.setEncoding('utf8')
  send({ type: 'busy', v: true })
  let buf = '', errBuf = ''
  child.stdout.on('data', d => {
    buf += d; let i
    while ((i = buf.indexOf('\n')) >= 0) {
      const line = buf.slice(0, i).trim(); buf = buf.slice(i + 1)
      if (!line) continue
      try { handleEvent(JSON.parse(line)) } catch { }
    }
  })
  child.stderr.on('data', d => { errBuf = (errBuf + d).slice(-3000) })
  child.on('error', e => { errBuf += e.code === 'ENOENT' ? 'Claude Code (Befehl „claude“) wurde nicht gefunden.' : e.message })
  child.on('close', code => {
    const { stopped, errShown } = run || {}
    run = null
    if (stopped) push({ role: 'info', text: 'Gestoppt.' })
    else if (code !== 0 && !errShown) push({ role: 'error', text: isLoginErr(errBuf) ? LOGIN_MSG : `Claude ist abgebrochen (Code ${code}). ${errBuf.trim().slice(-600)}` })
    send({ type: 'busy', v: false })
    if (pendingReload) { pendingReload = false; rebuildAndReload() }
  })
  child.stdin.end(text)
}

// ---------- Git ----------
const git = (...a) => new Promise(res => execFile('git', a, { cwd: ROOT, timeout: 60000 }, (err, out, e) => res({ ok: !err, out: (out || '').trim(), err: (e || err?.message || '').trim() })))
async function gitStatus() {
  const b = await git('rev-parse', '--abbrev-ref', 'HEAD'), s = await git('status', '--porcelain')
  return { branch: b.ok ? b.out : null, changes: s.ok ? s.out.split('\n').filter(Boolean).length : null }
}
async function saveWork() {
  let { branch } = await gitStatus()
  if (!branch) return { ok: false, text: 'Kein Git-Repo gefunden.' }
  const log = []
  if (branch === 'main' || branch === 'master' || branch === 'HEAD') {
    const d = new Date(), p = n => String(n).padStart(2, '0')
    const nb = `wip/spielwerk-${d.getFullYear()}${p(d.getMonth() + 1)}${p(d.getDate())}-${p(d.getHours())}${p(d.getMinutes())}`
    const r = await git('switch', '-c', nb)
    if (!r.ok) return { ok: false, text: 'Neuer Zweig ging nicht: ' + r.err }
    branch = nb; log.push(`Neuer Zweig ${nb} (main bleibt unberührt).`)
  }
  await git('add', '-A')
  const staged = await git('diff', '--cached', '--quiet')
  if (!staged.ok) {
    const c = await git('commit', '-m', `Spielwerk: Zwischenstand ${new Date().toLocaleString('de-DE')}`)
    if (!c.ok) return { ok: false, text: 'Commit ging nicht: ' + (c.err || c.out) }
    log.push('Änderungen gespeichert.')
  } else log.push('Keine neuen Änderungen.')
  let p = await git('push', '-u', 'origin', 'HEAD')
  if (!p.ok && /rejected|non-fast-forward|fetch first/i.test(p.err)) {
    // Auf GitHub gibt es Neueres: erst holen und eigene Änderungen obendrauf setzen.
    const r = await git('pull', '--rebase', 'origin', branch)
    if (!r.ok) { await git('rebase', '--abort'); return { ok: false, text: log.join(' ') + ' Auf GitHub gibt es andere Änderungen, die sich mit deinen beißen. Lokal ist alles gespeichert – frag Claude im Chat, ob er das zusammenführt.' } }
    log.push('Neueres von GitHub übernommen.')
    p = await git('push', '-u', 'origin', 'HEAD')
  }
  if (!p.ok) return { ok: false, text: log.join(' ') + ' Hochladen ging nicht (lokal ist gespeichert): ' + p.err.slice(-400) }
  log.push(`Hochgeladen auf ${branch}.`)
  return { ok: true, text: log.join(' ') }
}

// ---------- HTTP ----------
function json(res, code, v) { res.writeHead(code, { 'content-type': 'application/json', 'cache-control': 'no-store' }); res.end(JSON.stringify(v)) }
function body(req) {
  return new Promise((res, rej) => { let b = ''; req.on('data', d => { b += d; if (b.length > 100000) { rej(new Error('zu groß')); req.destroy() } }); req.on('end', () => { try { res(b ? JSON.parse(b) : {}) } catch (e) { rej(e) } }) })
}
function serveFile(res, rel) {
  const f = resolve(DIST, '.' + rel)
  let data
  try { if (!f.startsWith(DIST + sep) || !statSync(f).isFile()) throw 0; data = readFileSync(f) } catch { res.writeHead(404); return res.end('Nicht gefunden') }
  const hashed = /^(engine|hub)\.[A-Z0-9]{6,}\.js$/i.test(basename(f))
  const headers = { 'content-type': TYPES[extname(f)] || 'application/octet-stream', 'cache-control': hashed ? 'max-age=31536000, immutable' : 'no-store' }
  if (f.endsWith('index.html')) data = data.toString().replace('<head>', `<head>\n<meta name="spielwerk-token" content="${TOKEN}">`)
  res.writeHead(200, headers); res.end(data)
}

const server = createServer((req, res) => { handle(req, res).catch(e => { console.error(e); try { if (!res.headersSent) res.writeHead(500); res.end() } catch { } }) })
async function handle(req, res) {
  // Nur Anfragen an localhost (schützt vor DNS-Rebinding).
  if (!HOSTS.has(req.headers.host || '')) { res.writeHead(403); return res.end('Nur lokal') }
  const url = new URL(req.url, `http://${req.headers.host}`)
  const p = url.pathname
  if (p === '/api/ping') return json(res, 200, { app: 'spielwerk' })
  if (!p.startsWith('/api/')) {
    if (req.method !== 'GET' && req.method !== 'HEAD') { res.writeHead(405); return res.end() }
    if (!existsSync(join(DIST, 'index.html'))) {
      const esc = t => String(t).replace(/[&<>]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' })[c])
      res.writeHead(503, { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store' })
      return res.end(`<!DOCTYPE html><meta charset="utf-8"><meta http-equiv="refresh" content="2"><title>Spielwerk</title><body style="font:16px system-ui;padding:40px;background:#101614;color:#e8efec"><h1>Spielwerk startet …</h1><p>${building ? 'Wird gebaut, Seite lädt gleich neu.' : 'Bau fehlgeschlagen:'}</p><pre style="white-space:pre-wrap">${building ? '' : esc(lastBuild.err || '')}</pre>`)
    }
    let rel; try { rel = decodeURIComponent(p) } catch { res.writeHead(400); return res.end() }
    return serveFile(res, rel === '/' ? '/index.html' : rel)
  }
  // API: nur mit Schlüssel aus der Seite und nur von der eigenen Seite.
  const origin = req.headers.origin
  const tok = req.headers['x-spielwerk-token'] || url.searchParams.get('t')
  if ((origin && !ORIGINS.has(origin)) || tok !== TOKEN) return json(res, 403, { error: 'Kein Zugriff' })
  lastActive = Date.now()
  try {
    if (p === '/api/events' && req.method === 'GET') {
      res.writeHead(200, { 'content-type': 'text/event-stream', 'cache-control': 'no-store', connection: 'keep-alive' })
      res.write(`data: ${JSON.stringify({ type: 'hello', history, busy: !!run, build: lastBuild, watchOk })}\n\n`)
      clients.add(res)
      const ka = setInterval(() => res.write(': ka\n\n'), 20000)
      req.on('close', () => { clearInterval(ka); clients.delete(res); lastActive = Date.now() })
      return
    }
    if (req.method !== 'POST' && p !== '/api/status') return json(res, 405, { error: 'POST erwartet' })
    if (p === '/api/status') return json(res, 200, { ...(await gitStatus()), busy: !!run, session: !!sessionId, build: lastBuild })
    if (p === '/api/chat') {
      const { text } = await body(req)
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      if (run || saving) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      startRun(text.trim().slice(0, 20000))
      return json(res, 200, { ok: true })
    }
    if (p === '/api/stop') { if (run) { run.stopped = true; run.child.kill('SIGTERM') } return json(res, 200, { ok: true }) }
    if (p === '/api/new') {
      if (run || saving) return json(res, 409, { error: 'Claude arbeitet noch' })
      sessionId = null; save('session.json', {}); history = []; save('chat.json', history); send({ type: 'hello', history, busy: false, build: lastBuild })
      return json(res, 200, { ok: true })
    }
    if (p === '/api/save') {
      if (run || saving) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      saving = true; send({ type: 'busy', v: true })
      let r
      try { r = await saveWork() } finally { saving = false; send({ type: 'busy', v: false }) }
      push({ role: r.ok ? 'info' : 'error', text: r.text })
      return json(res, 200, r)
    }
    json(res, 404, { error: 'Unbekannt' })
  } catch (e) { json(res, 400, { error: e.message }) }
}

// Beendet sich selbst, wenn lange kein Browser mehr offen ist.
setInterval(() => { if (!run && clients.size === 0 && Date.now() - lastActive > IDLE_MS) { console.log('Leerlauf – beende.'); process.exit(0) } }, 60000).unref()

process.on('unhandledRejection', e => console.error('unhandledRejection', e))
server.on('error', e => { console.error(e.code === 'EADDRINUSE' ? `Port ${PORT} ist belegt.` : e.message); process.exit(1) })
// Erst den Port belegen (verhindert zwei Dienste gleichzeitig), dann bauen.
server.listen(PORT, '127.0.0.1', async () => {
  console.log(`Spielwerk läuft: http://localhost:${PORT}`)
  if (process.env.SPIELWERK_SKIP_BUILD && existsSync(join(DIST, 'index.html'))) { lastBuild = { ok: true }; return }
  console.log('Baue …'); const r = await build(); console.log(r.ok ? 'Gebaut.' : 'Bau fehlgeschlagen:\n' + r.err)
  send({ type: 'build', ok: r.ok, err: r.err })
})
