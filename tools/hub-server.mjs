// Lokaler Spielwerk-Dienst: zeigt den Hub auf localhost, baut bei Änderungen neu und
// verbindet den Chat mit Claude Code auf diesem PC (dein eigener Claude-Login).
// Start: node tools/hub-server.mjs  (macht normalerweise start-spielwerk.sh)
import { createServer } from 'node:http'
import { spawn, execFile } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync, writeFileSync, appendFileSync, existsSync, mkdirSync, watch, statSync, rmSync } from 'node:fs'
import { createTracker } from './claude-activity.mjs'
import { mitNode } from './claude-env.mjs'
import { createAssets } from './asset-search.mjs'
import { normalize, briefText, provision } from './quality.mjs'
import { inventory } from './inventory.mjs'
import { join, extname, resolve, sep, dirname, basename } from 'node:path'
import { fileURLToPath } from 'node:url'

import { createForge } from './forge.mjs'
import { createProject, validId } from './studio.mjs'
import { createRueckfragen, STUFEN, cleanAntworten, antwortBlock } from './rueckfragen.mjs'
import { TYPEN, TYP_NAMEN, WEG_NAMEN, einordnen, pfadOptionen } from './auftrag.mjs'
import { systemPrompt, planPrompt, bauPrompt, fixPrompt, blickPrompt } from './vorlagen.mjs'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, laufzeitVon, aufraeumen, entscheide, kurzBericht, BLICK_TYPEN } from './pipeline.mjs'
import { PUNKTE, ALLE_PUNKTE, bewerte, zusammenfuehren, offenePunkte, fixAuftrag } from './checkliste.mjs'
import { pruefeSpiel } from './spielpruefung.mjs'
import { createUnity } from './unity/dienst.mjs'
import { istUnity, SPIELE as UNITY_SPIELE } from './unity/projekt.mjs'
const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const PORT = Number(process.env.SPIELWERK_PORT || 5178)
const CLAUDE = process.env.CLAUDE_BIN || 'claude'
// „opus“ ist nur ein Alias: hier festgelegt, damit immer dieses Modell arbeitet (auch Hilfs-Agenten). Eigene Umgebungsvariable gewinnt.
const CLAUDE_ENV = { ...mitNode(process.env), ANTHROPIC_DEFAULT_OPUS_MODEL: process.env.ANTHROPIC_DEFAULT_OPUS_MODEL || 'claude-opus-5-6' }
const DIST = join(ROOT, 'dist/hub')
const STATE = resolve(process.env.SPIELWERK_STATE || join(ROOT, '.spielwerk'))
const IDLE_MS = Number(process.env.SPIELWERK_IDLE_MIN || 45) * 60000
const TOKEN = randomBytes(24).toString('hex')
const ORIGINS = new Set([`http://localhost:${PORT}`, `http://127.0.0.1:${PORT}`])
const HOSTS = new Set([`localhost:${PORT}`, `127.0.0.1:${PORT}`])
const TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.svg': 'image/svg+xml', '.json': 'application/json', '.wasm': 'application/wasm', '.glb': 'model/gltf-binary', '.jpg': 'image/jpeg', '.webp': 'image/webp', '.ktx2': 'image/ktx2', '.gltf': 'model/gltf+json', '.bin': 'application/octet-stream', '.jpeg': 'image/jpeg', '.hdr': 'application/octet-stream' }
// Claude darf nur Spielcode und Oberfläche ändern – nicht Bau-Skripte, Pakete, Tests oder .git
// (die führt der Dienst selbst aus). Modus „default“: alles Nicht-Erlaubte wird abgelehnt.
const EDITABLE = ['./games/**', './src/**', './CREDITS.md', './docs/**']
// Internet nur zum Suchen und zum Lesen von Quellcode auf Code-Seiten (fremde Domains werden abgelehnt).
const WEB_HOSTS = ['github.com', 'raw.githubusercontent.com', 'gist.githubusercontent.com', 'gitlab.com', 'codeberg.org', 'www.npmjs.com', 'unpkg.com', 'cdn.jsdelivr.net', 'opensource.org', 'spdx.org']
const ALLOWED_TOOLS = ['WebSearch', ...WEB_HOSTS.map(d => `WebFetch(domain:${d})`), 'Read(./**)', 'Glob', 'Grep', 'Workflow', 'Skill', 'TodoWrite', ...EDITABLE.flatMap(p => [`Edit(${p})`, `Write(${p})`]), 'Bash(git status)', 'Bash(git diff)', 'Bash(git diff --stat)', 'Bash(git log --oneline -20)']
const DENIED_TOOLS = ['Edit(./package.json)', 'Write(./package.json)', 'Edit(./package-lock.json)', 'Write(./package-lock.json)', 'Edit(./tools/**)', 'Write(./tools/**)', 'Edit(./tests/**)', 'Write(./tests/**)', 'Edit(./.git/**)', 'Write(./.git/**)']
// Systemprompt (Rolle, Rechte, Web/Lizenz-Regeln) steht in tools/vorlagen/system.md – wortgleiche Rechte-Sätze prüft tests/auftrag.mjs.
const SYSTEM = systemPrompt()
// Unity-Spiele: Claude ändert nur C#, Daten und Texturen im Unity-Projekt und steuert Unity über genau ein Werkzeug (tools/unity/hub.mjs).
const UNITY_BASIS = './unity/GameCreationHub/Assets'
const UNITY_EDITABLE = [`${UNITY_BASIS}/Spiele/**`, `${UNITY_BASIS}/Basis/**`, `${UNITY_BASIS}/Daten/**`, './CREDITS.md']
const UNITY_ALLOWED = [...ALLOWED_TOOLS.filter(t => !/^(Edit|Write)\(/.test(t)), ...UNITY_EDITABLE.flatMap(p => [`Edit(${p})`, `Write(${p})`]),
  ...['kompilieren', 'szene', 'fotos', 'suchen', 'holen', 'material'].map(b => `Bash(node tools/unity/hub.mjs ${b}:*)`)]
const UNITY_DENIED = [...DENIED_TOOLS, ...['Edit', 'Write'].flatMap(w => [`${w}(${UNITY_BASIS}/Basis/Hub/**)`, `${w}(${UNITY_BASIS}/**/*.meta)`, `${w}(${UNITY_BASIS}/Spiele/*/Erzeugt/**)`, `${w}(./games/**)`, `${w}(./src/**)`])]
const UNITY_SYSTEM = systemPrompt(true)
// Bauen dauert Minuten: der Bash-Aufruf darf so lange warten
const UNITY_ENV = { ...CLAUDE_ENV, BASH_DEFAULT_TIMEOUT_MS: '2700000', BASH_MAX_TIMEOUT_MS: '3600000' }
// Plan-Schritt: nur lesen (Read/Glob/Grep), alles Schreibende und Web zusätzlich gesperrt
const PLAN_ALLOWED = ['Read(./**)', 'Glob', 'Grep']
const PLAN_DENIED = [...DENIED_TOOLS, 'Edit(./**)', 'Write(./**)', 'Bash', 'WebFetch', 'WebSearch']

mkdirSync(STATE, { recursive: true })
const load = (f, d) => { try { return JSON.parse(readFileSync(join(STATE, f), 'utf8')) } catch { return d } }
const save = (f, v) => { try { writeFileSync(join(STATE, f), JSON.stringify(v)) } catch (e) { console.error('speichern', f, e.message) } }

// ---------- Sitzungen je Spiel (PLAN §2.4) ----------
// { "<slug>|_": { id, runden, kontext, letzter:{plan,dateien}, zuletzt } } – ein Spielwechsel ist ein anderes Gespräch.
// kontext = Tokens, die Claude beim letzten Schritt wirklich im Gespräch hatte (nicht der Verbrauch: der zählt jeden Schritt neu).
// Ist das Fenster fast voll, beginnt ein neues Gespräch; der Auftrag bekommt dann die letzten Chat-Einträge, den letzten
// Plan und die zuletzt geänderten Dateien als Daten.
const SITZUNG_MAX = { kontext: 150000, runden: 25 }
const sitzungKey = project => validId(project) ? project : '_'
let sitzungen = load('sessions.json', null)
if (!sitzungen || typeof sitzungen !== 'object' || Array.isArray(sitzungen)) {
  sitzungen = {}
  const alt = load('session.json', {}).id   // Stand vor Etappe 2: eine Sitzung für alles
  if (typeof alt === 'string' && alt) sitzungen._ = { id: alt, runden: 0, kontext: 0, zuletzt: Date.now() }
  save('sessions.json', sitzungen)
}
function setzeSitzung(key, id) {
  const s = sitzungen[key]
  if (s?.id === id) return
  // Gibt es schon eine, wurde sie fortgesetzt und hat nur eine neue Nummer bekommen: Stand behalten
  sitzungen[key] = { runden: 0, kontext: 0, ...s, id, zuletzt: Date.now() }
  save('sessions.json', sitzungen)
}
function loescheSitzung(key) { if (key in sitzungen) { delete sitzungen[key]; save('sessions.json', sitzungen) } }
const LAEUFE = lauefeOrdner(ROOT)
// ---------- Fertig-Checkliste je Spiel (PLAN §2.9) ----------
// STATE/checkliste/<slug>.json = letzter Stand; STATE/laeufe.jsonl = eine Zeile je Auftrag.
// SPIELWERK_PRUEFUNG: '' = echte Prüfung (Browser), 'attrappe' = Test-Fixtures, 'aus' = nur statische Checkliste.
const PRUEFUNG = String(process.env.SPIELWERK_PRUEFUNG || '').trim().toLowerCase()
const CL_DIR = join(STATE, 'checkliste')
const spielDa = slug => istUnity(slug) ? !!unity.finde(slug) : validId(slug) && existsSync(join(ROOT, 'games', slug, 'game.js'))
function ladeCl(slug) {
  if (!validId(slug)) return null
  try { const c = JSON.parse(readFileSync(join(CL_DIR, slug + '.json'), 'utf8')); return c && typeof c === 'object' && Array.isArray(c.punkte) ? c : null } catch { return null }
}
function speichereCl(slug, cl) {
  try { mkdirSync(CL_DIR, { recursive: true }); writeFileSync(join(CL_DIR, slug + '.json'), JSON.stringify(cl, null, 2) + '\n') } catch (e) { console.error('Checkliste', e.message) }
}
function spielTitel(slug) {
  if (istUnity(slug)) return unity.finde(slug)?.title || null
  try { return readFileSync(join(ROOT, 'games', slug, 'game.js'), 'utf8').match(/\btitle\s*:\s*(['"])(.{1,60}?)\1/)?.[2] || null } catch { return null }
}
function schreibeZeile(z) {
  const f = join(STATE, 'laeufe.jsonl')
  try {
    appendFileSync(f, JSON.stringify(z) + '\n')
    if (statSync(f).size > 1 << 20) writeFileSync(f, readFileSync(f, 'utf8').trim().split('\n').slice(-500).join('\n') + '\n')
  } catch (e) { console.error('laeufe.jsonl', e.message) }
}
// Hintergrund-Prüfung (Nachprüfung nach dem schnellen Weg oder „Jetzt prüfen“): höchstens eine, ein neuer Auftrag bricht sie ab.
let pruefJob = null // { slug, art: 'nach'|'hand', ac }
const pruefLaeuft = slug => (pruefJob?.slug === slug) || (run?.pruefSlug === slug)
function stoppeHintergrund() { if (pruefJob) { pruefJob.ac.abort(); pruefJob = null } }
let history = load('chat.json', [])
let run = null            // laufender Claude-Aufruf
let pendingReload = false
let building = null, buildAgain = false, lastBuild = { ok: false, err: 'noch nicht gebaut' }
let saving = false
const assets = createAssets({ ROOT, STATE, CLAUDE })
let watchOk = true
const clients = new Set()
let lastActive = Date.now()

// ---------- Ereignisse an den Browser ----------
function send(ev) { const line = `data: ${JSON.stringify(ev)}\n\n`; for (const c of clients) c.write(line) }
const unity = createUnity({ ROOT, STATE, send, melde: (project, text) => push({ role: 'error', text, project }) })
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
// Kein Doppel-Build (PLAN §2.12): bauen nur, wenn sich die Spiel-Dateien seit dem letzten erfolgreichen Bau geändert haben
// (Vergleich über denselben Git-Baum wie „Rückgängig“).
let builtSnap = null
async function buildWennNoetig() {
  const snap = await snapshot().catch(() => null)
  if (snap && snap === builtSnap && lastBuild.ok && !building) return { ok: true, uebersprungen: true }
  const r = await build()
  if (r.ok && snap) builtSnap = snap
  return r
}
async function rebuildAndReload(nurWennNoetig = false) {
  const r = nurWennNoetig ? await buildWennNoetig() : await build()
  send({ type: 'build', ok: r.ok, err: r.err })
  if (r.ok) send({ type: 'reload' })
}
let creating = null
let watchTimer
function onChange() {
  clearTimeout(watchTimer)
  watchTimer = setTimeout(() => { if (run) pendingReload = true; else rebuildAndReload() }, 350)
}
// Heruntergeladene Modelle lösen kein Neuladen aus (kommt mit der nächsten Code-Änderung)
function beobachte(d) {
  try {
    const w = watch(join(ROOT, d), { recursive: true }, (ev, f) => {
      if (d === 'games' && f) {
        const parts = String(f).split(/[\\/]/)
        // /api/studio baut selbst und wechselt erst danach ins neue Projekt.
        if (parts[0] === creating || parts.includes('assets')) return
      }
      onChange()
    })
    // Ein Ordner, der gleich nach dem Anlegen wieder verschwindet (Rückgängig bei einem neuen Spiel), ist ein Fehler-Ereignis:
    // ohne Zuhörer beendet es den ganzen Dienst. Hier: neu anfangen und den aktuellen Stand bauen.
    w.on('error', e => { console.error('watch', d, e.message); try { w.close() } catch { } setTimeout(() => { beobachte(d); onChange() }, 500).unref() })
  } catch (e) { watchOk = false; console.error('watch', d, e.message) }
}
for (const d of ['src', 'games']) beobachte(d)

// ---------- Claude ----------
const MODELS = { '': 'Standard', sonnet: 'Sonnet', opus: 'Opus', haiku: 'Haiku' }
const EFFORTS = { '': 'Standard', low: 'Niedrig', medium: 'Mittel', high: 'Hoch', xhigh: 'Sehr hoch', max: 'Maximal' }
// Vier Modi für Joni; „Erweitert“ (Modell/Denken/Ultracode einzeln) ergibt den Modus „eigen“.
// Meisterwerk gilt nur für einen Auftrag, danach wieder Normal.
const MODES = {
  schnell: { model: 'sonnet', effort: 'low', ultracode: false },
  normal: { model: 'opus', effort: 'medium', ultracode: false },
  gruendlich: { model: 'opus', effort: 'high', ultracode: false },
  meisterwerk: { model: 'opus', effort: 'xhigh', ultracode: true },
}
const DEFAULT_MODE = 'normal'
// Passender Modus zu Modell/Denken/Ultracode (Meisterwerk nie automatisch), sonst „eigen“
const modeFor = o => Object.keys(MODES).find(k => k !== 'meisterwerk' && ['model', 'effort', 'ultracode'].every(f => MODES[k][f] === o[f])) || 'eigen'
const saved = load('settings.json', null)
let settings = { mode: DEFAULT_MODE, ...MODES[DEFAULT_MODE] }
if (saved && typeof saved === 'object') {
  const fine = { model: saved.model in MODELS ? saved.model : '', effort: saved.effort in EFFORTS ? saved.effort : '', ultracode: saved.ultracode === true }
  // Alte Datei ohne Modus (vor den Modi): Wahl behalten und dem passenden Modus zuordnen
  const mode = saved.mode in MODES || saved.mode === 'eigen' ? saved.mode : modeFor(fine)
  settings = { mode, ...fine }
  if (mode in MODES) Object.assign(settings, MODES[mode])
}
const view = () => ({ mode: settings.mode, model: settings.model, effort: settings.effort, ultracode: settings.ultracode, modeSaved: existsSync(join(STATE, 'settings.json')) })
function setMode(mode) { settings = { mode, ...MODES[mode] } }
// allowed/denied: Standard = volle Hub-Rechte (oben); der Plan-Schritt gibt PLAN_ALLOWED/PLAN_DENIED mit.
function claudeArgs(o = settings, project, { resume = null, allowed, denied, system } = {}) {
  const u = istUnity(project) ? unity.finde(project) : null
  allowed ??= u ? UNITY_ALLOWED : ALLOWED_TOOLS; denied ??= u ? UNITY_DENIED : DENIED_TOOLS; system ??= u ? UNITY_SYSTEM : SYSTEM
  const active = u ? `\nAktives Spiel: ${u.rel}/ („${u.title}“, im Werkzeug „${u.slug}“). Ändere bei Spielwünschen nur dieses Spiel.` : validId(project) && existsSync(join(ROOT, 'games', project, 'game.js'))
    ? `\nAktives Spiel: games/${project}/game.js. Ändere bei Spielwünschen dieses Projekt. Nutze zuerst vorhandene Kit-Bausteine. Studio-Projekte sind automatisch registriert.` : ''
  const a = ['-p', '--output-format', 'stream-json', '--verbose', '--include-partial-messages', '--permission-mode', 'default',
    '--allowedTools', ...allowed, '--disallowedTools', ...denied, '--append-system-prompt', system + active]
  if (o.model) a.push('--model', o.model)
  if (o.effort) a.push('--effort', o.effort)
  // Opus ausgelastet → Claude Code weicht für diesen Auftrag auf Sonnet aus, statt abzubrechen.
  if (o.model === 'opus') a.push('--fallback-model', 'sonnet')
  if (resume) a.push('--resume', resume)
  return a
}
// Limit-Ampel: letzte Auslastung je Fenster aus den rate_limit_event-Meldungen (0..1), nur im Speicher.
// Jedes Fenster merkt sich, wann es zurückgesetzt wird (resetsAt); danach zählt der Wert nicht mehr.
const win = () => ({ u: null, resetsAt: null, at: null })
const limitWin = { five: win(), week: win() }
const util = v => { if (v == null || v === '') return null; v = Number(v); if (!Number.isFinite(v) || v < 0) return null; if (v > 1.5) v /= 100; return Math.min(1, v) }
const ms = t => { t = Number(t); return Number.isFinite(t) && t > 0 ? (t < 1e12 ? t * 1000 : t) : null } // Sekunden oder ms
function limitsView(now = Date.now()) {
  const o = {}
  for (const [k, w] of Object.entries(limitWin)) {
    if (w.resetsAt && now > w.resetsAt) Object.assign(w, win()) // Fenster ist abgelaufen
    o[k] = w.u; o[k + 'At'] = w.at
  }
  o.at = Math.max(limitWin.five.at || 0, limitWin.week.at || 0) || null
  return o
}
function setWin(k, u, status, resetsAt) {
  const w = limitWin[k]
  if (status === 'rejected') u = 1                              // Limit erreicht
  if (u == null && status === 'allowed') { Object.assign(w, win()); return true } // wieder frei, Wert unbekannt
  if (u == null) { if (resetsAt) w.resetsAt = resetsAt; return false }
  Object.assign(w, { u, resetsAt: resetsAt || w.resetsAt, at: Date.now() }); return true
}
// Abgelaufene Fenster auch ohne neue Meldung aus der Ampel nehmen
setInterval(() => { const before = limitWin.five.u + '/' + limitWin.week.u, v = limitsView(); if (v.five + '/' + v.week !== before) send({ type: 'limits', ...v }) }, 60000).unref()
function readLimits(info) {
  if (!info || typeof info !== 'object') return false
  let changed = false
  const w = info.unifiedWindows || info.unified_windows
  if (w && typeof w === 'object') {
    for (const [k, keys] of [['five', ['five_hour', 'fiveHour']], ['week', ['seven_day', 'sevenDay']]]) {
      const x = keys.map(n => w[n]).find(Boolean); if (!x) continue
      changed = setWin(k, util(x.utilization), x.status, ms(x.resetsAt ?? x.resets_at)) || changed
    }
  }
  // Übliche Form: ein Fenster pro Meldung { status, resetsAt, rateLimitType, utilization? }
  const type = String(info.rateLimitType || info.rate_limit_type || '')
  const k = /five|5h/i.test(type) ? 'five' : /seven|week|7d/i.test(type) ? 'week' : null
  if (k) changed = setWin(k, util(info.utilization), info.status, ms(info.resetsAt ?? info.resets_at)) || changed
  return changed
}
// Verbrauch eines Auftrags aus dem result-Ereignis (Tokens ohne Cache-Lesen, Kosten nur als API-Gegenwert).
// modelUsage enthält auch die Hilfs-Agenten (Ultracode/Workflows), usage nur den Haupt-Agenten.
function readUsage(ev) {
  const n = (o, ...ks) => ks.reduce((a, k) => a + (Number(o?.[k]) || 0), 0)
  const mu = ev.modelUsage && typeof ev.modelUsage === 'object' ? ev.modelUsage : {}
  let tokens = Object.values(mu).reduce((a, m) => a + n(m, 'inputTokens', 'outputTokens', 'cacheCreationInputTokens'), 0)
  if (!tokens) tokens = n(ev.usage, 'input_tokens', 'output_tokens', 'cache_creation_input_tokens')
  const cost = Number(ev.total_cost_usd ?? ev.cost_usd)
  // Nur Modelle, die wirklich gearbeitet haben (Ausweich-Modell erkennen)
  const models = Object.entries(mu).filter(([, m]) => !m || typeof m !== 'object' || !Object.keys(m).length || n(m, 'inputTokens', 'outputTokens', 'cacheReadInputTokens', 'cacheCreationInputTokens') > 0).map(([k]) => k).slice(0, 4)
  return tokens || Number.isFinite(cost) ? { tokens: tokens || null, cost: Number.isFinite(cost) ? Math.round(cost * 100) / 100 : null, models } : null
}
const LOGIN_MSG = 'Claude ist nicht angemeldet. Einmal im Terminal „claude auth login“ ausführen.'
const isLoginErr = t => /\/login|log ?in|not authenticated|unauthori|credential/i.test(t)
const isLimitErr = t => /usage limit|rate limit|limit reached|hit your limit/i.test(t)

// Live-Anzeige höchstens 4× pro Sekunde senden.
let actTimer = null, liveText = ''
function sendActivity() {
  if (actTimer || !run) return
  actTimer = setTimeout(() => { actTimer = null; if (run) send({ type: 'activity', a: { ...run.tracker.state(), now: Date.now(), ...run.opts }, live: liveText }) }, 250)
}
function handleEvent(ev) {
  if (ev.session_id && run?.sitzungKey) setzeSitzung(run.sitzungKey, ev.session_id)
  if (ev.type === 'rate_limit_event' && readLimits(ev.rate_limit_info)) send({ type: 'limits', ...limitsView() })
  const imPlan = run.phase === 'plan'
  const u = ev.type === 'assistant' && !ev.parent_tool_use_id ? ev.message?.usage : null
  if (u && sitzungen[run.sitzungKey]) {
    const n = ['input_tokens', 'cache_read_input_tokens', 'cache_creation_input_tokens'].reduce((a, k) => a + (Number(u[k]) || 0), 0)
    if (n) sitzungen[run.sitzungKey].kontext = n // gespeichert wird am Ende des Auftrags
  }
  if (ev.type === 'result') {
    if (imPlan) { run.planUsage = readUsage(ev) || run.planUsage; if (!ev.is_error) run.planErgebnis = String(ev.result || '') }
    else run.usage = readUsage(ev) || run.usage
  }
  if (ev.type === 'result' && ev.is_error) {
    const t = String(ev.result || ev.subtype || 'Fehler')
    const weg = /no conversation found|session.*not found/i.test(t)
    if (weg) loescheSitzung(run.sitzungKey)
    // Fehler im Plan: der Bau entscheidet danach (Anmelde-/Limit-Fehler brechen dort ab)
    if (imPlan) { run.planFehler = t; return }
    run.errShown = true
    if (weg) push({ role: 'error', text: 'Das alte Gespräch gibt es nicht mehr. Schick die Nachricht noch einmal, dann beginnt ein neues.', ...projektFeld(run.project) })
    else push({ role: 'error', text: isLoginErr(t) ? LOGIN_MSG : isLimitErr(t) ? 'Dein Claude-Limit ist gerade erreicht. Später nochmal versuchen.' : t, ...projektFeld(run.project) })
    return
  }
  const { msgs, live } = run.tracker.feed(ev)
  if (imPlan) {
    // Plan: Schritte (gelesene Dateien) zeigen, den Plan-Text selbst nicht (kommt als kurze Zeile „Plan · …“)
    if (ev.type === 'assistant' && !ev.parent_tool_use_id) for (const c of ev.message?.content || []) if (c.type === 'text' && c.text?.trim()) run.planTexte.push(c.text)
    for (const m of msgs) if (m.role === 'tool') push({ ...m, ...projektFeld(run.project) })
  } else {
    if (live !== undefined) liveText = live
    for (const m of msgs) { if (m.role === 'claude') run.letzterText = m.text; push({ ...m, ...projektFeld(run.project) }) }
  }
  sendActivity()
}
const projektFeld = project => validId(project) ? { project } : {}
function notice(text) { push({ role: 'info', text, ...projektFeld(run?.project) }) }
const fehlerText = t => isLoginErr(t) ? LOGIN_MSG : isLimitErr(t) ? 'Dein Claude-Limit ist gerade erreicht. Später nochmal versuchen.' : null
// Verbrauch mehrerer Aufrufe (Plan + Bau) zusammenzählen
function plusUsage(...l) {
  l = l.filter(Boolean)
  if (!l.length) return null
  if (l.length === 1) return l[0]
  const sum = k => l.some(u => Number.isFinite(u[k])) ? Math.round(l.reduce((a, u) => a + (Number(u[k]) || 0), 0) * 100) / 100 : null
  return { tokens: sum('tokens'), cost: sum('cost'), models: [...new Set(l.flatMap(u => u.models || []))].slice(0, 4) }
}
// Letzte Chat-Einträge eines Spiels für ein neues Gespräch (PLAN §2.4)
const verlaufVon = project => history.filter(m => (m.role === 'user' || m.role === 'claude') && typeof m.text === 'string' && (m.project || null) === (validId(project) ? project : null))
  .slice(-4).map(m => ({ role: m.role === 'claude' ? 'assistant' : 'user', text: m.text }))

// Pipeline-Vorderseite (PLAN §2.1): Auftrag einordnen → Weg/Modell → (Asset-Suche) → (Plan, nur lesend) → Bauen mit Vorlage
async function startRun(text, project, context, quality, client, antworten = [], annahmen = false, { typ, fix } = {}) {
  pendingFragen?.stop(); pendingFragen = null
  const mode = settings.mode
  const spiel = validId(project) ? project : null
  // Studio („Mit Claude entwickeln“) = neues Spiel, gründlich – Meisterwerk nur, wenn Joni den Modus wählt.
  const studio = quality?.develop === true && !!spiel && (spiel.startsWith('studio-') || istUnity(spiel))
  const fixPunkt = typeof fix?.punkt === 'string' ? fix.punkt : null
  // Klick auf „Beheben“: den Auftrag baut der Dienst selbst aus der gespeicherten Checkliste (Typ und Weg aus dem Prüfpunkt).
  const fa = fixPunkt ? fixAuftrag(ladeCl(spiel) || { slug: spiel || '', titel: (spiel && spielTitel(spiel)) || spiel || 'Spiel', punkte: [] }, fixPunkt) : null
  if (fa) { text = fa.text; typ ??= fa.typ }
  const a = einordnen({ text, typ, develop: studio, project: spiel, mode })
  if (fa && (mode === 'normal' || mode === 'eigen') && !studio) a.pfad = fa.pfad
  const q = normalize(quality || {})
  const popt = pfadOptionen({ ...a, mode, settings, q, unity: istUnity(spiel) })
  const opts = { mode, model: popt.model, effort: popt.effort, ultracode: popt.ultracode }
  // Fehler und Checklisten-Klick laufen ohne Rückfragen – dann auch kein Annahmen-Hinweis.
  if (a.typ === 'fehler' || fixPunkt) annahmen = false
  const key = sitzungKey(project)
  let verlauf = null, vorarbeit = null
  const s = sitzungen[key]
  if (s && (s.kontext > SITZUNG_MAX.kontext || s.runden > SITZUNG_MAX.runden)) { verlauf = verlaufVon(project); vorarbeit = s.letzter || null; loescheSitzung(key) }
  // Im Verlauf steht Jonis Auftrag mit den gewählten Antworten; Claude bekommt beides als einen Text.
  push({ role: 'user', text, ...(antworten.length ? { antworten } : {}), ...opts, ...projektFeld(project) })
  const original = text + antwortBlock(antworten)
  let lauf = null
  try {
    lauf = neuerLauf(LAEUFE, { slug: spiel, typ: a.typ, pfad: a.pfad, grund: a.grund, mode, model: popt.model, effort: popt.effort, text: original.slice(0, 4000), ...(fixPunkt ? { fix: fixPunkt } : {}) }, ROOT)
  } catch (e) { console.error('Lauf', e.message) }
  lauf ??= { id: null, dir: null, rel: null, phasen: [] }
  run = { child: null, stopped: false, errShown: false, tracker: createTracker(ROOT), snap: null, opts, usage: null, usageSumme: null,
    project, client, q, original, round: 1, annahmen, startMs: Date.now(), previousSteps: 0, previousAgents: 0,
    lauf, typ: a.typ, pfad: a.pfad, popt, plan: null, phasen: lauf.phasen, sitzungKey: key, fix: fixPunkt, phase: 'auftrag',
    clStart: ladeCl(spiel), pruefAc: null, pruefSlug: null, buildOk: null, endCode: null }
  phase(lauf, 'auftrag', send).ende(true, a.grund)
  notice('Auftrag · ' + (TYP_NAMEN[a.typ] || a.typ) + ' · ' + WEG_NAMEN[a.pfad])
  if (verlauf) notice('Neues Gespräch für dieses Spiel (das alte war sehr lang) · die letzten Nachrichten gehen mit')
  // Meisterwerk gilt nur für diesen einen Auftrag.
  if (settings.mode === 'meisterwerk') { setMode(DEFAULT_MODE); save('settings.json', settings); send({ type: 'settings', ...view(), reset: 'meisterwerk' }) }
  liveText = ''
  send({ type: 'busy', v: true, kind: 'run' }); sendActivity()
  run.snap = run.letzterSnap = await snapshot(istUnity(spiel)).catch(() => null)   // Stand vor Claudes Änderungen (für „Rückgängig“)
  if (run.stopped) return finishRun(null)
  let guide = ''
  if (popt.provision && spiel) {
    const loaded = await provision({ root: ROOT, project, q, text, assets, notify: notice, stopped: () => !!run?.stopped })
      .catch(e => { notice('Asset-Suche · ' + e.message); return [] })
    if (loaded.some(x => x.path)) pendingReload = true
    if (run.stopped) return finishRun(null)
    try { guide = briefText(ROOT, project, text, q, loaded) } catch (e) { notice('Bibliothek · ' + e.message) }
  }
  const laufzeit = laufzeitVon(ROOT, spiel)
  if (popt.plan) {
    const abbruch = await planSchritt(original, verlauf, laufzeit, vorarbeit)
    if (run.stopped) return finishRun(null)
    if (abbruch) return finishRun(1)
  }
  // Offene Punkte der gespeicherten Checkliste gehen als Daten mit (nur gründlich, höchstens 6)
  let prompt = bauPrompt({ text, antworten, typ: a.typ, pfad: a.pfad, spiel, laufzeit, plan: run.plan, verlauf, vorarbeit, offen: run.clStart ? offenMitPflicht(run.clStart, 6) : null,
    kontext: spiel && typeof context === 'string' ? context : '', guide, punkteListe: a.pfad === 'gruendlich' ? PUNKTE : null, annahmen: run.annahmen })
  // „ultracode“ am Anfang schaltet bei Claude Code die Mehr-Agenten-Arbeit (Workflows) frei – nur in Runde 1.
  if (popt.ultracode) prompt = 'ultracode\n\n' + prompt
  return finishRun(await claudeRunde(prompt))
}

// Claude-Aufruf mit Live-Ereignissen; → { code, err }
function spawnClaude(args, input, image) {
  return new Promise(done => {
    const child = spawn(CLAUDE, args, { cwd: ROOT, env: istUnity(run.project) ? UNITY_ENV : CLAUDE_ENV, stdio: ['pipe', 'pipe', 'pipe'] })
    run.child = child
    child.stdout.setEncoding('utf8'); child.stderr.setEncoding('utf8')
    let buf = '', errBuf = ''
    child.stdout.on('data', d => {
      buf += d; let i
      while ((i = buf.indexOf('\n')) >= 0) {
        const line = buf.slice(0, i).trim(); buf = buf.slice(i + 1)
        if (!line) continue
        let ev; try { ev = JSON.parse(line) } catch { continue }
        try { handleEvent(ev) } catch (e) { console.error('Ereignis', e) }
      }
    })
    child.stderr.on('data', d => { errBuf = (errBuf + d).slice(-3000) })
    child.on('error', e => { errBuf += e.code === 'ENOENT' ? 'Claude Code (Befehl „claude“) wurde nicht gefunden.' : e.message })
    child.on('close', code => done({ code, err: errBuf }))
    child.stdin.on('error', () => { })
    child.stdin.end(image ? JSON.stringify({ type: 'user', message: { role: 'user', content: [
      { type: 'image', source: { type: 'base64', media_type: 'image/jpeg', data: image.split(',')[1] } },
      { type: 'text', text: input },
    ] } }) + '\n' : input)
  })
}

// Plan-Schritt (gründlicher Weg, PLAN §2.6): nur lesen, Plan als JSON. → true = Auftrag abbrechen (Anmeldung/Limit)
async function planSchritt(text, verlauf, laufzeit, vorarbeit) {
  const r = run
  const ph = phase(r.lauf, 'plan', send)
  Object.assign(r, { phase: 'plan', planTexte: [], planErgebnis: '', planFehler: null })
  const args = claudeArgs({ model: r.popt.planModel, effort: r.popt.planEffort }, r.project,
    { resume: sitzungen[r.sitzungKey]?.id || null, allowed: PLAN_ALLOWED, denied: PLAN_DENIED })
  const spiel = validId(r.project) ? r.project : null
  const { code, err } = await spawnClaude(args, planPrompt({ text, typ: r.typ, spiel, laufzeit, verlauf, vorarbeit, offen: r.clStart ? offenMitPflicht(r.clStart, 6) : null }))
  r.phase = 'bauen'; r.child = null
  if (r.stopped) { ph.ende(false, 'gestoppt'); return false }
  const roh = r.planErgebnis || r.planTexte.at(-1) || ''
  if (r.lauf.dir && roh) try { writeFileSync(join(r.lauf.dir, 'plan-antwort.md'), roh.slice(0, 20000)) } catch { }
  const plan = parsePlan(roh) || parsePlan(r.planTexte.join('\n\n'))
  if (plan) {
    r.plan = plan
    if (r.lauf.dir) try { writeFileSync(join(r.lauf.dir, 'plan.json'), JSON.stringify(plan, null, 2) + '\n') } catch { }
    const dateien = planDateien(plan)
    const n = plan.schritte.length
    notice('Plan · ' + n + (n === 1 ? ' Schritt' : ' Schritte') + (dateien.length ? ' · ' + dateien.slice(0, 4).join(', ') + (dateien.length > 4 ? ' …' : '') : ''))
    ph.ende(true, n + ' Schritte')
    return false
  }
  const grund = r.planFehler || (code !== 0 ? err : '')
  const schlimm = fehlerText(grund)
  if (schlimm) { r.errShown = true; push({ role: 'error', text: schlimm, ...projektFeld(r.project) }); ph.ende(false, 'abgebrochen'); return true }
  notice('Plan · nicht lesbar, baue ohne Plan')
  ph.ende(false, 'nicht lesbar')
  return false
}

// Ein Claude-Aufruf mit vollen Hub-Rechten: Bau (Runde 1) oder Fix-Runde derselben Sitzung. → Exit-Code
async function claudeRunde(prompt, image) {
  const r = run
  const args = claudeArgs(r.opts, r.project, { resume: sitzungen[r.sitzungKey]?.id || null })
  if (image) args.push('--input-format', 'stream-json')
  const ph = phase(r.lauf, r.round === 1 ? 'bauen' : 'fix', send)
  r.phase = 'bauen'
  const { code, err } = await spawnClaude(args, prompt, image)
  r.child = null
  ph.ende(code === 0 && !r.stopped)
  if (!r.stopped && code !== 0 && !r.errShown) push({ role: 'error', text: fehlerText(err) || `Claude ist abgebrochen (Code ${code}). ${err.trim().slice(-600)}`, ...projektFeld(r.project) })
  return code
}

// ---------- Prüfen (PLAN §2.8–2.11) ----------
const PRUEF_TMP = join(STATE, 'pruefung')
const rundeDir = (lauf, n) => lauf?.dir ? join(lauf.dir, 'runde-' + n) : join(PRUEF_TMP, 'runde-' + n)
const kuerzen = (t, n) => { t = String(t ?? '').trim(); return t.length > n ? '…' + t.slice(-(n - 1)) : t }
const warteAb = (ms, signal) => new Promise(ok => {
  if (signal?.aborted) return ok(false)
  const t = setTimeout(() => ok(true), ms)
  signal?.addEventListener('abort', () => { clearTimeout(t); ok(false) }, { once: true })
})
// Test-Attrappe (SPIELWERK_PRUEFUNG=attrappe): Fixture statt Browser, keine Bilder. PRUEFROT im Auftrag → Runde 1 rot,
// PRUEFWARTEN → die Prüfung dauert 3 s (zum Testen von Stopp und Abbruch), PRUEFBILD → vier Bild-Dateien, PRUEFWEG → Prüf-Browser fällt aus.
async function attrappe({ slug, tiefe, out, signal, runde, original }) {
  if (/PRUEFWARTEN/.test(original) && !(await warteAb(3000, signal))) return { version: 1, verfuegbar: true, slug, tiefe, abgebrochen: 'abgebrochen' }
  if (signal?.aborted) return { version: 1, verfuegbar: true, slug, tiefe, abgebrochen: 'abgebrochen' }
  const name = runde === 1 && /PRUEFROT/.test(original) ? 'rot' : 'gruen'
  const b = JSON.parse(readFileSync(join(ROOT, 'tests', 'fixtures', 'pruefung', name + '.json'), 'utf8'))
  if (/PRUEFWEG/.test(original)) return { version: 1, verfuegbar: false, grund: 'Prüf-Browser (Electron) beendet (Code 7)', slug, tiefe }
  const bilder = /PRUEFBILD/.test(original) ? ['start', 'spiel', 'mitte', 'realistisch', 'retro'].map(n => ({ name: n, datei: n + '.jpg' })) : []
  Object.assign(b, { slug, tiefe, bilder, attrappe: name })
  try { mkdirSync(out, { recursive: true }); for (const x of bilder) writeFileSync(join(out, x.datei), 'bild'); writeFileSync(join(out, 'bericht.json'), JSON.stringify(b, null, 2)) } catch { }
  return b
}
// → Bericht (PLAN §2.8). Wirft nicht; ohne Prüf-Browser { verfuegbar:false, grund }.
async function pruefeJetzt({ slug, tiefe, out, signal, runde = 1, original = '', mission = null }) {
  if (istUnity(slug)) return PRUEFUNG === 'aus' ? { version: 1, verfuegbar: false, grund: 'Die Spielprüfung ist ausgeschaltet.', slug, tiefe } : unity.pruefen(slug, { out, signal, tiefe })
  if (PRUEFUNG === 'attrappe') return attrappe({ slug, tiefe, out, signal, runde, original })
  if (PRUEFUNG === 'aus') return { version: 1, verfuegbar: false, grund: 'Die Spielprüfung ist ausgeschaltet (SPIELWERK_PRUEFUNG=aus).', slug, tiefe }
  try { return await pruefeSpiel({ dist: DIST, slug, tiefe, out, signal, ...(mission ? { mission } : {}) }) }
  catch (e) { return { version: 1, verfuegbar: false, grund: 'Die Prüfung ging nicht: ' + kuerzen(e?.message || e, 300), slug, tiefe } }
}
// Ging die Prüfung nicht (kein oder kaputter Prüf-Browser), sagt der Chat das einmal je Grund – das Spiel gilt dann als ungeprüft.
let ausfallGesagt = null
function ohneBrowserHinweis(bericht, project) {
  if (bericht?.verfuegbar !== false || ausfallGesagt === String(bericht.grund)) return
  ausfallGesagt = String(bericht.grund)
  push({ role: 'info', text: 'Die Spielprüfung ging nicht: ' + kuerzen(bericht.grund || 'kein Prüf-Browser', 300).replace(/[^.!?]$/, '$&.') + ' Das liegt nicht am Spiel – es ist nur ungeprüft.', ...projektFeld(project) })
}
// Bericht → Checkliste (mit dem gespeicherten Stand zusammengeführt), speichern, SSE. Ohne Browser überschreibt sie keinen echten Stand.
function checklisteAus(slug, bericht, lauf, out) {
  const alt = ladeCl(slug)
  const cl = zusammenfuehren(alt, bewerte(bericht, { slug, titel: spielTitel(slug), lauf: lauf?.id || null, laufzeit: bericht?.start?.laufzeit || laufzeitVon(ROOT, slug) }))
  if (bericht?.verfuegbar !== false || !alt) speichereCl(slug, cl)
  if (out) try { mkdirSync(out, { recursive: true }); writeFileSync(join(out, 'checkliste.json'), JSON.stringify(cl, null, 2) + '\n') } catch { }
  send({ type: 'checkliste', slug, checkliste: bericht?.verfuegbar !== false || !alt ? cl : alt })
  return cl
}
const offenMitPflicht = (cl, n) => offenePunkte(cl, n).map(o => ({ ...o, pflicht: cl.punkte.find(p => p.id === o.id)?.pflicht === true }))
function clZeile(cl) {
  if (cl.verfuegbar === false) return 'Fertig-Checkliste · nicht messbar, die Prüfung ging nicht'
  const offen = offenePunkte(cl, 3).map(o => o.text)
  return 'Fertig-Checkliste ' + cl.score + ' %' + (cl.fertig ? ' · alles Wichtige erfüllt' : offen.length ? ' · offen: ' + offen.join(', ') : '')
}
// Erste Mission aus dem Plan (games/<slug>/missionen/<id>.js), sonst null = erste Mission des Spiels.
// Nur wenn die Datei nach dem Bau da ist und die Mission diese id trägt (sonst prüft der Bot die erste Mission).
function missionAusPlan(plan, slug) {
  for (const s of plan?.schritte || []) for (const d of s.dateien || []) {
    const m = d.match(/^games\/([a-z0-9-]+)\/missionen\/([a-z0-9_-]+)\.js$/i)
    if (!m || m[1] !== slug) continue
    try { if (new RegExp(`\\bid\\s*:\\s*['"]${m[2]}['"]`).test(readFileSync(join(ROOT, d), 'utf8'))) return m[2] } catch { }
  }
  return null
}
// Bilder für die Fix-Runde: Spielbild zuerst (inline), die übrigen als volle Pfade zum Lesen
// blick: Reihenfolge der Blick-Runde (Spiel, Mitte, Realistisch, Retro), sonst Startbild an zweiter Stelle
function pruefBilder(bericht, lauf, n, blick = false) {
  const l = (Array.isArray(bericht?.bilder) ? bericht.bilder : []).filter(b => typeof b?.datei === 'string' && /^[a-z0-9_-]+\.jpg$/i.test(b.datei))
  const rang = b => (blick ? { spiel: 0, mitte: 1, realistisch: 2, retro: 3 } : { spiel: 0, start: 1 })[b.name] ?? (blick ? 4 : 2)
  l.sort((x, y) => rang(x) - rang(y))
  const dir = rundeDir(lauf, n)
  const pfade = l.map(b => lauf?.rel ? `${lauf.rel}/runde-${n}/${b.datei}` : join(dir, b.datei))
  let erstes = null
  if (l.length) try { const buf = readFileSync(join(dir, l[0].datei)); if (buf.length < 4e6) erstes = 'data:image/jpeg;base64,' + buf.toString('base64') } catch { }
  return { pfade, erstes }
}
async function buildPhase(r, slug = r.project) {
  const ph = phase(r.lauf, 'build', send)
  // Unity-Spiel: das Programm bauen (abbrechbar), Browser-Spiel: den Hub neu bündeln
  let b
  if (istUnity(slug)) {
    r.pruefAc = new AbortController()
    try { b = await unity.bauen(slug, { signal: r.pruefAc.signal, nurWennNoetig: true }) } finally { r.pruefAc = null }
  } else b = await buildWennNoetig()
  r.buildOk = b.ok; r.buildErr = b.ok ? null : b.err || lastBuild.err
  ph.ende(b.ok, b.ok ? (b.uebersprungen ? 'unverändert' : '') : 'Build-Fehler')
  return b
}

const buildFehlerBericht = (slug, tiefe, err = lastBuild.err) => ({ version: 1, verfuegbar: true, slug, tiefe, start: { ok: false, fehler: 'Build fehlgeschlagen: ' + (istUnity(slug) ? String(err).slice(0, 1200) : kuerzen(err, 1200)), titel: null, laufzeit: null, ladeSek: null } })
// Hat Claude seit dem letzten Aufruf Dateien geändert? Ohne Git unbekannt → ja
async function geaendertSeitRunde(r) {
  if (!r.letzterSnap) return true
  const jetzt = await snapshot(istUnity(r.project)).catch(() => null)
  if (!jetzt) return true
  const neu = jetzt !== r.letzterSnap
  r.letzterSnap = jetzt
  return neu
}
const zwischenDateien = async (von, bis, filter) => (await git('diff-tree', '-r', '-z', '--name-only', '--no-renames', ...(filter ? ['--diff-filter=' + filter] : []), von, bis)).out.split('\0').filter(Boolean)
// „Bau mir ein neues Spiel“, während ein anderes offen ist: geprüft wird das neue, nicht das offene
async function neuesSpiel(r) {
  if (r.typ !== 'neu' || !r.snap || !r.letzterSnap) return null
  const neu = (await zwischenDateien(r.snap, r.letzterSnap, 'A')).map(f => f.match(/^games\/([^/]+)\/game\.js$/)?.[1]).filter(spielDa)
  return neu.length === 1 ? neu[0] : null
}

// Gründlicher Weg: Build → Prüfen → Checkliste → entscheide() → Fix- oder Blick-Runde → … (blockiert, Joni sieht die Phasen). → letzte Checkliste
async function pruefSchleife(r, slug) {
  const tiefe = r.popt.pruefTiefe, mission = missionAusPlan(r.plan, slug)
  let cl = null, clVorher = null, fixTokens = 0, geblickt = false, imBlick = false
  for (;;) {
    const b = await buildPhase(r, slug)
    if (r.stopped) return cl
    const out = rundeDir(r.lauf, r.round)
    let bericht
    if (b.ok) {
      const ph = phase(r.lauf, 'pruefen', send)
      r.pruefAc = new AbortController(); r.pruefSlug = slug
      send({ type: 'pruefung', v: true })
      try { bericht = await pruefeJetzt({ slug, tiefe, out, signal: r.pruefAc.signal, runde: r.round, original: r.original, mission }) }
      finally { send({ type: 'pruefung', v: false }); r.pruefAc = null; r.pruefSlug = null }
      ph.ende(!r.stopped && !bericht.abgebrochen && bericht.verfuegbar !== false, r.stopped ? 'gestoppt' : bericht.abgebrochen || (bericht.verfuegbar === false ? 'ohne Browser' : `${bericht.secs ?? 0} s`))
      if (r.stopped) return cl
      ohneBrowserHinweis(bericht, slug)
    } else bericht = buildFehlerBericht(slug, tiefe, r.buildErr)
    const phc = phase(r.lauf, 'checkliste', send)
    cl = checklisteAus(slug, bericht, r.lauf, out)
    phc.ende(true, cl.score + ' %')
    notice(clZeile(cl))
    const blick = !geblickt && !r.fix && BLICK_TYPEN.includes(r.typ) && (bericht.bilder || []).some(x => x.name === 'spiel')
    const e = entscheide({ runde: r.round, maxFixRunden: r.popt.maxFixRunden, startMs: r.startMs, wandMs: r.popt.wandMs, cl, clVorher, pfad: r.pfad,
      clBasis: slug === r.project ? r.clStart : null, typ: r.typ, fixPunkt: r.fix, blick, grund: bericht.verfuegbar === false ? kuerzen(bericht.grund, 200) : '',
      tokens: fixTokens, budget: r.popt.budget, gestoppt: r.stopped, buildOk: b.ok })
    if (!e.weiter) { if (!['fertig', 'alles Wichtige erfüllt'].includes(e.grund) && cl.verfuegbar !== false) notice('Keine weitere Runde · ' + e.grund); return cl }
    // Fix-Runde: gleiche Sitzung, Bericht + offene Punkte als Daten, erstes Bild inline.
    // Blick-Runde (einmal, wenn die Technik grün ist): Claude sieht sich das Ergebnis an und bessert die schwächsten Stellen nach.
    imBlick = e.blick === true
    if (imBlick) geblickt = true
    clVorher = cl
    r.usageSumme = plusUsage(r.usageSumme, r.usage); r.usage = null
    const prev = r.tracker.state()
    r.previousSteps += prev.steps || 0; r.previousAgents += prev.agents || 0; r.started ??= prev.started
    r.tracker = createTracker(ROOT); liveText = ''
    const bilder = pruefBilder(bericht, r.lauf, r.round, imBlick)
    r.round++
    const max = r.popt.maxFixRunden + 1
    notice(imBlick ? `Runde ${r.round}/${max} · Claude sieht sich das Ergebnis an` : `Runde ${r.round}/${max} · ${e.grund}`)
    r.letzterText = ''
    const prompt = imBlick ? blickPrompt({ runde: r.round, max, ziel: r.original, plan: r.plan, bericht: kurzBericht(bericht, cl), bilder: bilder.pfade, spiel: slug }) : fixPrompt({ runde: r.round, max, ziel: r.original, plan: r.plan, offen: offenMitPflicht(cl, 6), bericht: kurzBericht(bericht, cl), bilder: bilder.pfade, spiel: slug })
    const code = await claudeRunde(prompt, bilder.erstes)
    fixTokens += r.usage?.tokens || 0
    if (code !== 0 || r.errShown) { r.endCode = code; return cl }
    if (r.stopped) return cl
    if (imBlick) {
      const m = String(r.letzterText || '').match(/Auftrag erfüllt:\D{0,5}(\d+)\s*von\s*(\d+)/i)
      if (m) notice(`Auftrag erfüllt: ${m[1]} von ${m[2]}`)
    }
    // Nichts geändert: der letzte Prüfstand gilt weiter, eine neue Prüfung brächte dasselbe
    if (!(await geaendertSeitRunde(r))) { if (!imBlick) notice('Keine weitere Runde · Claude hat nichts mehr geändert'); return cl }
  }
}

// Schneller Weg: Prüfung erst nach „Fertig“, im Hintergrund, ohne Fix-Runde. Offene Pflicht → Karte mit „Beheben“.
function starteNachpruefung(r, zeile, slug) {
  stoppeHintergrund()
  const ac = new AbortController(), job = pruefJob = { slug, art: 'nach', ac }
  const melde = ev => send({ ...ev, nach: true })
  ;(async () => {
    const out = rundeDir(r.lauf, 1)
    const ph = phase(r.lauf, 'pruefen', melde)
    send({ type: 'pruefung', v: true })
    let bericht
    try { bericht = await pruefeJetzt({ slug, tiefe: r.popt.pruefTiefe || 'kurz', out, signal: ac.signal, runde: 1, original: r.original }) }
    finally { send({ type: 'pruefung', v: false }) }
    if (ac.signal.aborted) { ph.ende(false, 'abgebrochen'); return }
    ph.ende(!bericht.abgebrochen && bericht.verfuegbar !== false, bericht.abgebrochen || (bericht.verfuegbar === false ? 'ohne Browser' : `${bericht.secs ?? 0} s`))
    ohneBrowserHinweis(bericht, slug)
    const phc = phase(r.lauf, 'checkliste', melde)
    const cl = checklisteAus(slug, bericht, r.lauf, out)
    phc.ende(true, cl.score + ' %')
    if (cl.verfuegbar !== false) Object.assign(zeile, { scoreNachher: cl.score, fertig: cl.fertig })
    const p = offenePunkte(cl, 6).find(o => cl.punkte.find(x => x.id === o.id)?.pflicht)
    if (p && !ac.signal.aborted) push({ role: 'error', text: `Nachprüfung ${cl.titel}: „${p.text}“ ist nicht erfüllt.` + (p.detail ? ' ' + p.detail : ''), fix: { punkt: p.id, typ: p.fix?.typ || 'fehler' }, ...projektFeld(slug) })
  })().catch(e => console.error('Nachprüfung', e)).finally(() => {
    if (pruefJob === job) pruefJob = null
    zeile.phasen = (r.lauf?.phasen || []).map(x => ({ ...x }))
    schreibeZeile(zeile)
  })
}

// „Jetzt prüfen“ (POST /api/checkliste): dieselbe Prüfung ohne Claude, Ergebnis per SSE.
function starteHandpruefung(slug, tiefe) {
  stoppeHintergrund()
  const ac = new AbortController(), job = pruefJob = { slug, art: 'hand', ac }
  let lauf = null
  try { lauf = neuerLauf(LAEUFE, { slug, typ: 'pruefung', tiefe, text: 'Jetzt prüfen' }, ROOT); aufraeumen(LAEUFE, 20) } catch (e) { console.error('Lauf', e.message) }
  ;(async () => {
    const out = rundeDir(lauf, 1)
    const ph = phase(lauf, 'pruefen', send)
    send({ type: 'pruefung', v: true })
    let bericht
    try {
      // Erst bauen (falls sich etwas geändert hat): sonst prüft „Jetzt prüfen“ den alten Stand
      const b = istUnity(slug) ? await unity.bauen(slug, { signal: ac.signal, nurWennNoetig: true }) : await buildWennNoetig()
      bericht = ac.signal.aborted ? null : b.ok ? await pruefeJetzt({ slug, tiefe, out, signal: ac.signal }) : buildFehlerBericht(slug, tiefe, b.err || lastBuild.err)
    }
    finally { send({ type: 'pruefung', v: false }) }
    if (ac.signal.aborted) { ph.ende(false, 'abgebrochen'); return }
    ph.ende(!bericht.abgebrochen && bericht.verfuegbar !== false, bericht.abgebrochen || (bericht.verfuegbar === false ? 'ohne Browser' : `${bericht.secs ?? 0} s`))
    ohneBrowserHinweis(bericht, slug)
    const phc = phase(lauf, 'checkliste', send)
    const cl = checklisteAus(slug, bericht, lauf, out)
    phc.ende(true, cl.score + ' %')
  })().catch(e => console.error('Prüfung', e)).finally(() => { if (pruefJob === job) pruefJob = null })
}

async function finishRun(code) {
  const r = run
  let cl = null
  const fertigGebaut = code === 0 && !r.stopped && !r.errShown && !!r.popt?.pruefTiefe
  const geaendert = fertigGebaut && await geaendertSeitRunde(r)
  const pruefSpiel = fertigGebaut ? await neuesSpiel(r).catch(() => null) || (spielDa(r.project) ? r.project : null) : null
  // Eine reine Frage ändert nichts – dann gibt es auch nichts zu bauen und zu prüfen
  const pruefbar = !!pruefSpiel && geaendert && !r.stopped
  if (pruefbar) {
    try {
      if (r.popt.nachpruefung) await buildPhase(r, pruefSpiel) // schneller Weg: erst „Fertig“, dann Nachprüfung
      else cl = await pruefSchleife(r, pruefSpiel)
    } catch (e) { console.error('Prüfung', e); notice('Prüfung beendet · ' + e.message) }
  }
  const st = r.tracker.state()
  clearTimeout(actTimer); actTimer = null
  // Geänderte Dateien über Vorher/Nachher-Vergleich – erfasst auch Änderungen von Hilfs-Agenten (Ultracode).
  let files = r.tracker.files()
  if (r.snap) {
    try {
      const after = await snapshot(istUnity(r.project))
      files = await zwischenDateien(r.snap, after)
      // Ein Auftrag gehört zu einem Spiel: hat Claude dabei ein anderes verändert, muss Joni das wissen
      if (istUnity(r.project)) {
        const eigen = unity.finde(r.project)?.rel + '/', fremd = [...new Set((await zwischenDateien(r.snap, after, 'MD')).filter(f => f.startsWith(UNITY_SPIELE + '/') && !f.startsWith(eigen)).map(f => f.split('/')[4]))]
        if (fremd.length) notice('Achtung: Dabei wurde auch ein anderes Unity-Spiel geändert (' + fremd.join(', ') + '). Mit „Rückgängig“ holst du den Stand davor zurück.')
      } else if (validId(r.project)) {
        const fremd = [...new Set((await zwischenDateien(r.snap, after, 'MD')).map(f => f.match(/^games\/([a-z0-9][a-z0-9-]*)\//)?.[1]).filter(x => x !== r.project && spielDa(x)))]
        if (fremd.length) notice('Achtung: Dabei wurde auch ein anderes Spiel geändert (' + fremd.map(x => spielTitel(x) || x).join(', ') + '). Mit „Rückgängig“ holst du den Stand davor zurück.')
      }
    } catch (e) { console.error('Vergleich', e.message) }
  }
  run = null; liveText = ''
  const gemessen = cl && cl.verfuegbar !== false
  const secs = Math.round((Date.now() - (r.started || st.started || r.startMs)) / 1000)
  const usage = plusUsage(r.planUsage, r.usageSumme, r.usage)
  // Sitzung zählt Runden und merkt sich den letzten Auftrag (für ein neues Gespräch, wenn dieses voll ist)
  const sz = sitzungen[r.sitzungKey]
  if (sz && code !== null) { sz.runden = (sz.runden || 0) + 1; if (files.length || r.plan) sz.letzter = { plan: r.plan, dateien: files.slice(0, 12) }; sz.zuletzt = Date.now(); save('sessions.json', sitzungen) }
  const ok = !r.stopped && (r.endCode ?? code) === 0
  const scoreVorher = Number.isFinite(r.clStart?.score) ? r.clStart.score : null
  push({ role: 'done', ok, stopped: r.stopped, secs, steps: st.steps + r.previousSteps, agents: st.agents + r.previousAgents, files, snap: files.length && r.snap ? r.snap : null, usage, ...r.opts,
    lauf: r.lauf?.id || null, typ: r.typ, pfad: r.pfad, phasen: (r.lauf?.phasen || []).map(x => ({ ...x })), runden: r.round,
    ...(gemessen ? { checkliste: { score: cl.score, fertig: cl.fertig, pflichtOffen: cl.pflichtOffen } } : {}), scoreVorher, ...projektFeld(r.project) })
  send({ type: 'busy', v: false })
  if (r.buildOk === false && !r.stopped) send({ type: 'build', ok: false, err: r.buildErr })
  if (istUnity(r.project)) unity.zeige()
  if (pendingReload) { pendingReload = false; rebuildAndReload(true) }
  try { aufraeumen(LAEUFE, 20) } catch { }
  const zeile = { id: r.lauf?.id || null, slug: validId(r.project) ? r.project : null, typ: r.typ, pfad: r.pfad, mode: r.opts.mode, model: r.opts.model, effort: r.opts.effort,
    phasen: (r.lauf?.phasen || []).map(x => ({ ...x })), runden: r.round, scoreVorher, scoreNachher: gemessen ? cl.score : null, fertig: gemessen ? cl.fertig : null,
    tokens: usage?.tokens ?? null, cost: usage?.cost ?? null, files: files.length, ok }
  if (pruefbar && r.popt.nachpruefung && r.buildOk && ok) starteNachpruefung(r, zeile, pruefSpiel)
  else schreibeZeile(zeile)
}

const gitStdin = (env, input, ...a) => new Promise(res => {
  const c = execFile('git', a, { cwd: ROOT, env: { ...process.env, ...env }, timeout: 60000 }, (err, out, e) => res({ ok: !err, out: (out || '').trim(), err: (e || err?.message || '').trim() }))
  c.stdin.end(input)
})
// ---------- Rückgängig: Schnappschüsse der Spiel-Dateien als Git-Baum (ohne Commit) ----------
const SNAP_PATHS = ['games', 'src', 'docs', 'CREDITS.md']
// Unity-Aufträge haben einen eigenen Schnappschuss (nur Spiel-Quellen, .gitignore gilt). Der Index bleibt liegen: so liest Git nur geänderte Dateien neu.
const UNITY_SNAP = ['unity/GameCreationHub/Assets', 'CREDITS.md']
// Nacheinander: ein gemeinsamer Index (Auftrag, Prüf-Build und Nachprüfung können sich überschneiden)
let snapKette = Promise.resolve()
function snapshot(unity = false) { const p = snapKette.then(() => snapshotJetzt(unity)); snapKette = p.catch(() => { }); return p }
async function snapshotJetzt(unity) {
  const idx = join(STATE, unity ? 'snap-unity.idx' : 'snap.idx'); if (!unity) rmSync(idx, { force: true })
  const paths = (unity ? UNITY_SNAP : SNAP_PATHS).filter(x => existsSync(join(ROOT, x)))
  const add = await git({ GIT_INDEX_FILE: idx }, 'add', '-A', '--', ...paths)
  if (!add.ok) throw new Error(add.err)
  const t = await git({ GIT_INDEX_FILE: idx }, 'write-tree')
  if (!t.ok || !/^[0-9a-f]{40,64}$/.test(t.out)) throw new Error(t.err)
  return t.out
}
// Gibt den Stand vor dem Zurücksetzen zurück (für „Doch wiederherstellen“) – auch wenn etwas schiefgeht.
async function restore(tree) {
  if (!/^[0-9a-f]{40,64}$/.test(tree) || (await git('cat-file', '-t', tree)).out !== 'tree') throw new Error('Unbekannter Stand')
  // Der Stand sagt selbst, was er umfasst: Unity-Quellen oder Browser-Spiele. Verglichen wird nur Gleiches mit Gleichem.
  const u = (await git('ls-tree', '--name-only', tree, 'unity')).out === 'unity', pfade = u ? UNITY_SNAP : SNAP_PATHS
  const now = await snapshot(u)
  const names = async filter => (await git('diff-tree', '-r', '-z', '--name-only', '--no-renames', `--diff-filter=${filter}`, tree, now)).out.split('\0').filter(Boolean)
  try {
    // Erst geänderte/gelöschte Dateien zurückschreiben, dann neu dazugekommene entfernen.
    const changed = await names('MDT')
    if (changed.length) {
      const idx = join(STATE, 'restore.idx'); rmSync(idx, { force: true })
      const rt = await git({ GIT_INDEX_FILE: idx }, 'read-tree', tree)
      if (!rt.ok) throw new Error(rt.err.slice(-300))
      const co = await gitStdin({ GIT_INDEX_FILE: idx }, changed.join('\0') + '\0', 'checkout-index', '-f', '-z', '--stdin')
      if (!co.ok) throw new Error(co.err.slice(-300))
    }
    for (const f of await names('A')) {
      const abs = resolve(ROOT, f)
      if (pfade.some(x => abs === join(ROOT, x) || abs.startsWith(join(ROOT, x) + sep))) rmSync(abs, { force: true })
    }
  } catch (e) { e.redo = now; throw e }
  return now
}

// ---------- Git ----------
// git(...args) oder git({ENV}, ...args)
const git = (...a) => {
  const env = typeof a[0] === 'object' ? { ...process.env, ...a.shift() } : process.env
  return new Promise(res => execFile('git', a, { cwd: ROOT, env, timeout: 60000, maxBuffer: 8 << 20 }, (err, out, e) => res({ ok: !err, out: (out || '').trim(), err: (e || err?.message || '').trim() })))
}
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
const hello = () => ({ type: 'hello', history, busy: !!run || saving, kind: run ? 'run' : saving ? 'save' : null, build: lastBuild, watchOk, models: MODELS, efforts: EFFORTS, modes: Object.keys(MODES), limits: limitsView(), ...view(), activity: run ? { ...run.tracker.state(), now: Date.now(), ...run.opts } : null, live: liveText })
function json(res, code, v) { res.writeHead(code, { 'content-type': 'application/json', 'cache-control': 'no-store' }); res.end(JSON.stringify(v)) }
function body(req, limit = 100000) {
  return new Promise((res, rej) => { let b = ''; req.on('data', d => { b += d; if (b.length > limit) { rej(new Error('zu groß')); req.destroy() } }); req.on('end', () => { try { res(b ? JSON.parse(b) : {}) } catch (e) { rej(e) } }) })
}
// Frisch geladene Assets gibt es sofort, auch bevor der nächste Bau sie nach dist kopiert hat („Sofort anwenden“).
const GAMES_DIR = join(ROOT, 'games')
function assetFallback(rel) {
  if (!/^\/games\/[a-z0-9][a-z0-9-]{0,63}\/assets\//.test(rel) || /(^|\/)\./.test(rel)) return null
  const f = resolve(ROOT, '.' + rel)
  return f.startsWith(GAMES_DIR + sep) && f.split(sep).includes('assets') ? f : null
}
function serveFile(res, rel) {
  let f = resolve(DIST, '.' + rel)
  let data
  try {
    if (!f.startsWith(DIST + sep)) throw 0
    if (!existsSync(f)) f = assetFallback(rel) || f
    if (!statSync(f).isFile()) throw 0
    data = readFileSync(f)
  } catch { res.writeHead(404); return res.end('Nicht gefunden') }
  const hashed = /^(engine|hub)\.[A-Z0-9]{6,}\.js$/i.test(basename(f))
  const headers = { 'content-type': TYPES[extname(f)] || 'application/octet-stream', 'cache-control': hashed ? 'max-age=31536000, immutable' : 'no-store' }
  if (f.endsWith('index.html')) data = data.toString().replace('<head>', `<head>\n<meta name="spielwerk-token" content="${TOKEN}">`)
  res.writeHead(200, headers); res.end(data)
}

const rueckfragen = createRueckfragen({ root: ROOT, claude: CLAUDE })
let pendingFragen = null // laufende Rückfragen-Runde (höchstens eine)
const forge = createForge({ root: ROOT, state: STATE, claude: CLAUDE, build, settings: () => settings })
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
      res.write(`data: ${JSON.stringify(hello())}\n\n`)
      clients.add(res)
      const ka = setInterval(() => res.write(': ka\n\n'), 20000)
      req.on('close', () => { clearInterval(ka); clients.delete(res); lastActive = Date.now() })
      return
    }
    if (p.startsWith('/api/assets/')) return await assetRoute(req, res, p, url)
    if (p === '/api/unity' && req.method === 'GET') return json(res, 200, unity.stand())
    if (p === '/api/unity/bild' && req.method === 'GET') {
      const f = unity.bild(url.searchParams.get('game'))
      if (!f) return json(res, 404, { error: 'Kein Bild' })
      res.writeHead(200, { 'content-type': TYPES[extname(f)] || 'image/jpeg', 'cache-control': 'private, max-age=86400', 'x-content-type-options': 'nosniff' })
      return res.end(readFileSync(f))
    }
    if (p.startsWith('/api/unity/') && req.method === 'POST') {
      const [code, antwort] = await unity.route(p, await body(req), run ? 'Claude arbeitet noch.' : saving || creating ? 'Werkstatt beschäftigt.' : pruefJob ? 'Es läuft gerade eine Prüfung.' : null)
      return json(res, code, antwort)
    }
    // Fertig-Checkliste: GET = gespeicherter Stand, POST = jetzt prüfen (ohne Claude, Ergebnis per SSE „checkliste“)
    if (p === '/api/checkliste' && req.method === 'GET') {
      const game = url.searchParams.get('game')
      if (!validId(game)) return json(res, 400, { error: 'Unbekanntes Spiel' })
      return json(res, 200, { checkliste: ladeCl(game), laeuft: pruefLaeuft(game) })
    }
    if (req.method !== 'POST' && p !== '/api/status') return json(res, 405, { error: 'POST erwartet' })
    if (p === '/api/checkliste') {
      const { game, tiefe = 'kurz' } = await body(req)
      if (!spielDa(game)) return json(res, 400, { error: 'Unbekanntes Spiel' })
      if (tiefe !== 'kurz' && tiefe !== 'voll') return json(res, 400, { error: 'Prüftiefe ist kurz oder voll' })
      if (run || saving || creating || pruefJob?.art === 'hand') return json(res, 409, { error: run ? 'Claude arbeitet noch' : saving || creating ? 'Werkstatt beschäftigt' : 'Es läuft schon eine Prüfung' })
      starteHandpruefung(game, tiefe)
      return json(res, 202, { ok: true })
    }
    if (p === '/api/status') return json(res, 200, { ...(await gitStatus()), busy: !!run, session: !!sitzungen[sitzungKey(url.searchParams.get('game'))], build: lastBuild })
    if (p === '/api/forge') {
      const data = await body(req, 400000)
      try {
        if (data.action === 'inspect') return json(res, 200, forge.inspect(data))
        if (data.action === 'status') return json(res, 200, forge.status(data.id))
        if (data.action === 'stop') return json(res, 200, forge.stop(data.id))
        if (run || saving || creating || building) return json(res, 409, { error: 'Werkstatt beschäftigt.' })
        if (data.action === 'start') return json(res, 200, forge.start(data))
        if (data.action === 'apply') {
          creating = data.id
          try { return json(res, 200, await forge.apply(data)) } finally { creating = null }
        }
        return json(res, 400, { error: 'Unbekannte Aktion.' })
      } catch (e) { return json(res, 400, { error: e.message }) }
    }
    if (p === '/api/studio') {
      const data = await body(req)
      if (run || saving || creating || building) return json(res, 409, { error: 'Werkstatt beschäftigt. Bitte gleich erneut versuchen.' })
      try { creating = createProject(ROOT, data) }
      catch (e) { return json(res, 400, { error: e.code ? 'Projekt konnte nicht geschrieben werden.' : e.message }) }
      try {
        const result = await build()
        if (!result.ok) return json(res, 500, { error: 'Projekt gespeichert, Bau fehlgeschlagen: ' + result.err })
        return json(res, 200, { slug: creating })
      } finally { creating = null }
    }
    // Rückfragen vor dem Auftrag: kurze Fragen zum Anklicken. Fehler → leere Liste, der Chat läuft dann direkt.
    if (p === '/api/fragen') {
      const { text, project, context, stufe } = await body(req)
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      if (typeof stufe !== 'string' || !Object.hasOwn(STUFEN, stufe)) return json(res, 400, { error: 'Unbekannte Stufe' })
      if (run || saving || creating) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      pendingFragen?.stop()
      // Nur das Gespräch dieses Spiels, sonst fragt die KI nach dem falschen
      const verlauf = history.filter(m => (m.role === 'user' || m.role === 'claude') && typeof m.text === 'string' && (m.project || null) === (validId(project) ? project : null)).slice(-4)
      const job = pendingFragen = rueckfragen.ask({ text, stufe, verlauf, project: validId(project) ? project : null, context: typeof context === 'string' ? context : '' })
      res.on('close', () => { if (!res.writableEnded) job.stop() }) // Browser wartet nicht mehr
      const r = await job.result
      if (pendingFragen === job) pendingFragen = null
      return json(res, 200, r)
    }
    if (p === '/api/chat') {
      const { text: roh, project, context, quality, client, antworten, annahmen, typ, fix } = await body(req)
      // Mit fix (Klick auf „Beheben“) baut der Dienst den Text selbst – ein eigener Text darf dann fehlen.
      const text = typeof roh === 'string' && roh.trim() ? roh : fix ? 'Beheben' : roh
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      // typ: Auftragsart aus der Oberfläche (gewinnt immer); fix: Klick auf „Beheben“ in der Fertig-Checkliste
      if (typ != null && !TYPEN.includes(typ)) return json(res, 400, { error: 'Unbekannte Auftragsart' })
      if (fix != null && !(fix && typeof fix === 'object' && typeof fix.punkt === 'string' && /^[a-z][a-z0-9.-]{0,60}$/.test(fix.punkt) && ALLE_PUNKTE.some(x => x.id === fix.punkt))) return json(res, 400, { error: 'Unbekannter Prüfpunkt' })
      if (run || saving || creating) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      const qa = cleanAntworten(antworten)
      stoppeHintergrund() // laufende Nachprüfung/Prüfung abbrechen: der neue Auftrag hat Vorrang
      startRun(text.trim().slice(0, 20000), project, context, quality, client, qa, annahmen === true && !qa.length, { typ: typ ?? undefined, fix: fix ? { punkt: fix.punkt } : null })
      return json(res, 200, { ok: true })
    }
    if (p === '/api/stop') { if (run) { run.stopped = true; run.pruefAc?.abort(); run.child?.kill('SIGTERM') } else { stoppeHintergrund(); unity.stoppe() }; return json(res, 200, { ok: true }) }
    if (p === '/api/settings') {
      const b = await body(req)
      if ('mode' in b) { if (!(b.mode in MODES)) return json(res, 400, { error: 'Unbekannter Modus' }); setMode(b.mode) }
      const fine = ['model', 'effort', 'ultracode'].some(k => k in b)
      if ('model' in b && !(b.model in MODELS)) return json(res, 400, { error: 'Unbekanntes Modell' })
      if ('effort' in b && !(b.effort in EFFORTS)) return json(res, 400, { error: 'Unbekannte Denkstufe' })
      if ('model' in b) settings.model = b.model
      if ('effort' in b) settings.effort = b.effort
      if ('ultracode' in b) settings.ultracode = b.ultracode === true
      // Feineinstellung, die keinem Modus entspricht → „eigen“
      if (fine) settings.mode = modeFor(settings)
      save('settings.json', settings); send({ type: 'settings', ...view() })
      return json(res, 200, { ok: true })
    }
    if (p === '/api/undo') {
      if (run || saving || creating) return json(res, 409, { error: 'Claude arbeitet noch' })
      const { snap } = await body(req)
      if (!history.some(m => m.snap === snap)) return json(res, 400, { error: 'Diesen Stand kenne ich nicht' })
      saving = true; send({ type: 'busy', v: true, kind: 'undo' })
      try { const back = await restore(snap); push({ role: 'info', text: 'Zurückgesetzt auf den Stand davor. Die Vorschau lädt gleich neu.', snap: back, redo: true }) }
      catch (e) { push(e.redo ? { role: 'error', text: 'Rückgängig ging nur teilweise: ' + e.message + ' Mit dem Knopf holst du den Stand von vorher zurück.', snap: e.redo, redo: true } : { role: 'error', text: 'Rückgängig ging nicht: ' + e.message }) }
      finally { saving = false; send({ type: 'busy', v: false }) }
      return json(res, 200, { ok: true })
    }
    if (p === '/api/new') {
      if (run || saving || creating) return json(res, 409, { error: 'Claude arbeitet noch' })
      // Mit Spiel: nur dessen Gespräch (Sitzung + Chat-Einträge); ohne: alles
      const { project } = await body(req).catch(() => ({}))
      if (validId(project)) { loescheSitzung(project); history = history.filter(m => m.project !== project) }
      else { sitzungen = {}; save('sessions.json', sitzungen); history = [] }
      save('session.json', {}); save('chat.json', history); send(hello())
      return json(res, 200, { ok: true })
    }
    if (p === '/api/save') {
      if (run || saving || creating) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      saving = true; send({ type: 'busy', v: true, kind: 'save' })
      let r
      try { r = await saveWork() } finally { saving = false; send({ type: 'busy', v: false }) }
      push({ role: r.ok ? 'info' : 'error', text: r.text })
      return json(res, 200, r)
    }
    json(res, 404, { error: 'Unbekannt' })
  } catch (e) { json(res, 400, { error: e.message }) }
}

// ---------- Modelle suchen + herunterladen ----------
async function assetRoute(req, res, p, url) {
  const m = req.method
  try {
    if (p === '/api/assets/inventory' && m === 'GET') return json(res, 200, { items: await inventory(assets.gameDir(url.searchParams.get('game'))) })
    if (p === '/api/assets/status' && m === 'GET') return json(res, 200, assets.status())
    if (p === '/api/assets/thumb' && m === 'GET') {
      const t = await assets.thumb(url.searchParams.get('u') || '')
      res.writeHead(200, { 'content-type': t.type, 'cache-control': 'private, max-age=86400', 'x-content-type-options': 'nosniff', 'content-security-policy': "default-src 'none'" })
      return res.end(t.data)
    }
    if (p === '/api/assets/token') {
      if (m === 'DELETE') { assets.clearToken(); return json(res, 200, assets.status()) }
      if (m === 'POST') { const { token } = await body(req); assets.setToken(token); return json(res, 200, assets.status()) }
    }
    if (p === '/api/assets/search' && m === 'POST') {
      const { q, game, category } = await body(req)
      return json(res, 200, await assets.search(q, game, category))
    }
    if (p === '/api/assets/import' && m === 'POST') {
      const b = await body(req)
      send({ type: 'import', state: 'start', name: String(b.name || '').slice(0, 120) })
      try {
        const r = await assets.importAsset(b, step => send({ type: 'import', state: step, name: String(b.name || '').slice(0, 120) }))
        send({ type: 'import', state: 'done', name: r.name, path: r.path })
        const what = { ground: 'Boden', sky: 'Himmel', world: 'Strecke/Ort' }[r.kind] || 'Modell'
        push({ role: 'info', text: `${what} „${r.name}“ (${r.license}, ${r.author}) geladen: ${r.path}`, ...projektFeld(b.game) })
        build() // Datei in die Vorschau kopieren, ohne die Seite neu zu laden
        return json(res, 200, r)
      } catch (e) { send({ type: 'import', state: 'error', name: String(b.name || '').slice(0, 120), error: e.message }); throw e }
    }
    return json(res, 404, { error: 'Unbekannt' })
  } catch (e) {
    if (!e.status) console.error('Modelle', e.message)
    return json(res, e.status && e.status >= 400 && e.status < 600 ? e.status : 500, { error: e.status ? e.message : 'Da ging etwas schief: ' + e.message, needToken: e.needToken || undefined })
  }
}

// Beendet sich selbst, wenn lange kein Browser mehr offen ist.
setInterval(() => { if (!run && !pruefJob && !unity.job && clients.size === 0 && Date.now() - lastActive > IDLE_MS) { console.log('Leerlauf – beende.'); process.exit(0) } }, 60000).unref()

process.on('unhandledRejection', e => console.error('unhandledRejection', e))
server.on('error', e => { console.error(e.code === 'EADDRINUSE' ? `Port ${PORT} ist belegt.` : e.message); process.exit(1) })
// Erst den Port belegen (verhindert zwei Dienste gleichzeitig), dann bauen.
server.listen(PORT, '127.0.0.1', async () => {
  console.log(`Spielwerk läuft: http://localhost:${PORT}`)
  const snap = await snapshot().catch(() => null)
  // SKIP_BUILD (Tests): dist gilt als aktuell, auch für den Vergleich „seit dem letzten Bau geändert?“
  if (process.env.SPIELWERK_SKIP_BUILD && existsSync(join(DIST, 'index.html'))) { lastBuild = { ok: true }; builtSnap = snap; return }
  console.log('Baue …'); const r = await build(); console.log(r.ok ? 'Gebaut.' : 'Bau fehlgeschlagen:\n' + r.err)
  if (r.ok && snap) builtSnap = snap
  send({ type: 'build', ok: r.ok, err: r.err })
})
