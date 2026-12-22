// Lokaler Spielwerk-Dienst: zeigt den Hub auf localhost, baut bei Änderungen neu und
// verbindet den Chat mit Claude Code auf diesem PC (dein eigener Claude-Login).
// Start: node tools/hub-server.mjs  (macht normalerweise start-spielwerk.sh)
import { createServer } from 'node:http'
import { spawn, execFile } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync, writeFileSync, existsSync, mkdirSync, watch, statSync, rmSync } from 'node:fs'
import { createTracker } from './claude-activity.mjs'
import { createAssets } from './asset-search.mjs'
import { normalize, briefText, provision, decision } from './quality.mjs'
import { inventory } from './inventory.mjs'
import { join, extname, resolve, sep, dirname, basename } from 'node:path'
import { fileURLToPath } from 'node:url'

import { createForge } from './forge.mjs'
import { createProject, validId } from './studio.mjs'
import { createRueckfragen, STUFEN, cleanAntworten, antwortBlock } from './rueckfragen.mjs'
import { TYPEN, TYP_NAMEN, einordnen, pfadOptionen } from './auftrag.mjs'
import { systemPrompt, planPrompt, bauPrompt } from './vorlagen.mjs'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, laufzeitVon, aufraeumen } from './pipeline.mjs'
import { PUNKTE } from './checkliste.mjs'
const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const PORT = Number(process.env.SPIELWERK_PORT || 5178)
const CLAUDE = process.env.CLAUDE_BIN || 'claude'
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
// Plan-Schritt: nur lesen (Read/Glob/Grep), alles Schreibende und Web zusätzlich gesperrt
const PLAN_ALLOWED = ['Read(./**)', 'Glob', 'Grep']
const PLAN_DENIED = [...DENIED_TOOLS, 'Edit(./**)', 'Write(./**)', 'Bash', 'WebFetch', 'WebSearch']

mkdirSync(STATE, { recursive: true })
const load = (f, d) => { try { return JSON.parse(readFileSync(join(STATE, f), 'utf8')) } catch { return d } }
const save = (f, v) => { try { writeFileSync(join(STATE, f), JSON.stringify(v)) } catch (e) { console.error('speichern', f, e.message) } }

// ---------- Sitzungen je Spiel (PLAN §2.4) ----------
// { "<slug>|_": { id, runden, tokens, zuletzt } } – ein Spielwechsel ist ein anderes Gespräch.
// Wird ein Gespräch zu lang, beginnt ein neues; der Auftrag bekommt dann die letzten Chat-Einträge als Daten.
const SITZUNG_MAX = { tokens: 150000, runden: 25 }
const sitzungKey = project => validId(project) ? project : '_'
let sitzungen = load('sessions.json', null)
if (!sitzungen || typeof sitzungen !== 'object' || Array.isArray(sitzungen)) {
  sitzungen = {}
  const alt = load('session.json', {}).id   // Stand vor Etappe 2: eine Sitzung für alles
  if (typeof alt === 'string' && alt) sitzungen._ = { id: alt, runden: 0, tokens: 0, zuletzt: Date.now() }
  save('sessions.json', sitzungen)
}
function setzeSitzung(key, id) {
  const s = sitzungen[key]
  if (s?.id === id) return
  sitzungen[key] = { id, runden: 0, tokens: 0, zuletzt: Date.now() }
  save('sessions.json', sitzungen)
}
function loescheSitzung(key) { if (key in sitzungen) { delete sitzungen[key]; save('sessions.json', sitzungen) } }
const LAEUFE = lauefeOrdner(ROOT)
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
let creating = null
let watchTimer
function onChange() {
  clearTimeout(watchTimer)
  watchTimer = setTimeout(() => { if (run) pendingReload = true; else rebuildAndReload() }, 350)
}
// Heruntergeladene Modelle lösen kein Neuladen aus (kommt mit der nächsten Code-Änderung)
for (const d of ['src', 'games']) {
  try {
    watch(join(ROOT, d), { recursive: true }, (ev, f) => {
      if (d === 'games' && f) {
        const parts = String(f).split(/[\\/]/)
        // /api/studio baut selbst und wechselt erst danach ins neue Projekt.
        if (parts[0] === creating || parts.includes('assets')) return
      }
      onChange()
    })
  } catch (e) { watchOk = false; console.error('watch', d, e.message) }
}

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
function claudeArgs(o = settings, project, { resume = null, allowed = ALLOWED_TOOLS, denied = DENIED_TOOLS, system = SYSTEM } = {}) {
  const active = validId(project) && existsSync(join(ROOT, 'games', project, 'game.js'))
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
  if (ev.type === 'result' && run.loop && !imPlan) run.accepted = /\bSTUDIO_OK\b/.test(String(ev.result || ''))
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
    if (weg) push({ role: 'error', text: 'Das alte Gespräch gibt es nicht mehr. Schick die Nachricht noch einmal, dann beginnt ein neues.' })
    else push({ role: 'error', text: isLoginErr(t) ? LOGIN_MSG : isLimitErr(t) ? 'Dein Claude-Limit ist gerade erreicht. Später nochmal versuchen.' : t })
    return
  }
  const { msgs, live } = run.tracker.feed(ev)
  if (imPlan) {
    // Plan: Schritte (gelesene Dateien) zeigen, den Plan-Text selbst nicht (kommt als kurze Zeile „Plan · …“)
    if (ev.type === 'assistant' && !ev.parent_tool_use_id) for (const c of ev.message?.content || []) if (c.type === 'text' && c.text?.trim()) run.planTexte.push(c.text)
    for (const m of msgs) if (m.role === 'tool') push({ ...m, ...projektFeld(run.project) })
  } else {
    if (live !== undefined) liveText = live
    for (const m of msgs) push(m.role === 'claude' ? { ...m, ...projektFeld(run.project) } : m)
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
  const studio = quality?.develop === true && !!spiel && spiel.startsWith('studio-')
  const fixPunkt = typeof fix?.punkt === 'string' ? fix.punkt : null
  const a = einordnen({ text, typ, develop: studio, project: spiel, mode })
  const q = normalize(quality || {})
  const popt = pfadOptionen({ ...a, mode, settings, q })
  const opts = { mode, model: popt.model, effort: popt.effort, ultracode: popt.ultracode }
  // Fehler und Checklisten-Klick laufen ohne Rückfragen – dann auch kein Annahmen-Hinweis.
  if (a.typ === 'fehler' || fixPunkt) annahmen = false
  const key = sitzungKey(project)
  let verlauf = null
  const s = sitzungen[key]
  if (s && (s.tokens > SITZUNG_MAX.tokens || s.runden > SITZUNG_MAX.runden)) { verlauf = verlaufVon(project); loescheSitzung(key) }
  // Im Verlauf steht Jonis Auftrag mit den gewählten Antworten; Claude bekommt beides als einen Text.
  push({ role: 'user', text, ...(antworten.length ? { antworten } : {}), ...opts, ...projektFeld(project) })
  const original = text + antwortBlock(antworten)
  const loop = mode === 'meisterwerk' && !!popt.pruefTiefe && quality?.review === true && !!spiel && typeof client === 'string'
  let lauf = null
  try {
    lauf = neuerLauf(LAEUFE, { slug: spiel, typ: a.typ, pfad: a.pfad, grund: a.grund, mode, model: popt.model, effort: popt.effort, text: original.slice(0, 4000), ...(fixPunkt ? { fix: fixPunkt } : {}) }, ROOT)
    aufraeumen(LAEUFE, 20)
  } catch (e) { console.error('Lauf', e.message) }
  lauf ??= { id: null, dir: null, rel: null, phasen: [] }
  run = { child: null, stopped: false, errShown: false, tracker: createTracker(ROOT), snap: null, opts, usage: null,
    project, client, q, loop, original, round: 1, spent: 0, annahmen,
    lauf, typ: a.typ, pfad: a.pfad, popt, plan: null, phasen: lauf.phasen, sitzungKey: key, fix: fixPunkt, phase: 'auftrag' }
  phase(lauf, 'auftrag', send).ende(true, a.grund)
  notice('Auftrag · ' + (TYP_NAMEN[a.typ] || a.typ) + ' · ' + (a.pfad === 'schnell' ? 'schneller Weg' : 'gründlicher Weg'))
  if (verlauf) notice('Neues Gespräch für dieses Spiel (das alte war sehr lang) · die letzten Nachrichten gehen mit')
  // Meisterwerk gilt nur für diesen einen Auftrag.
  if (settings.mode === 'meisterwerk') { setMode(DEFAULT_MODE); save('settings.json', settings); send({ type: 'settings', ...view(), reset: 'meisterwerk' }) }
  liveText = ''
  send({ type: 'busy', v: true, kind: 'run' }); sendActivity()
  run.snap = await snapshot().catch(() => null)   // Stand vor Claudes Änderungen (für „Rückgängig“)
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
    const abbruch = await planSchritt(original, verlauf, laufzeit)
    if (run.stopped) return finishRun(null)
    if (abbruch) return finishRun(1)
  }
  let prompt = bauPrompt({ text, antworten, typ: a.typ, pfad: a.pfad, spiel, laufzeit, plan: run.plan, verlauf,
    kontext: spiel && typeof context === 'string' ? context : '', guide, punkteListe: a.pfad === 'gruendlich' ? PUNKTE : null, annahmen: run.annahmen })
  // „ultracode“ am Anfang schaltet bei Claude Code die Mehr-Agenten-Arbeit (Workflows) frei – nur in Runde 1.
  if (popt.ultracode) prompt = 'ultracode\n\n' + prompt
  return invoke(prompt)
}

// Claude-Aufruf mit Live-Ereignissen; → { code, err }
function spawnClaude(args, input, image) {
  return new Promise(done => {
    const child = spawn(CLAUDE, args, { cwd: ROOT, env: process.env, stdio: ['pipe', 'pipe', 'pipe'] })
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
async function planSchritt(text, verlauf, laufzeit) {
  const r = run
  const ph = phase(r.lauf, 'plan', send)
  Object.assign(r, { phase: 'plan', planTexte: [], planErgebnis: '', planFehler: null })
  const args = claudeArgs({ model: r.popt.planModel, effort: r.popt.planEffort }, r.project,
    { resume: sitzungen[r.sitzungKey]?.id || null, allowed: PLAN_ALLOWED, denied: PLAN_DENIED })
  const spiel = validId(r.project) ? r.project : null
  const { code, err } = await spawnClaude(args, planPrompt({ text, typ: r.typ, spiel, laufzeit, verlauf }))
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
  if (schlimm) { r.errShown = true; push({ role: 'error', text: schlimm }); ph.ende(false, 'abgebrochen'); return true }
  notice('Plan · nicht lesbar, baue ohne Plan')
  ph.ende(false, 'nicht lesbar')
  return false
}

// Bau-Aufruf (volle Hub-Rechte) bzw. weitere Runde derselben Sitzung
async function invoke(prompt, image) {
  const r = run
  const args = claudeArgs(r.opts, r.project, { resume: sitzungen[r.sitzungKey]?.id || null })
  if (image) args.push('--input-format', 'stream-json')
  const ph = phase(r.lauf, r.round === 1 ? 'bauen' : 'fix', send)
  r.phase = 'bauen'
  const { code, err } = await spawnClaude(args, prompt, image)
  ph.ende(code === 0 && !r.stopped)
  if (!r.stopped && code !== 0 && !r.errShown) push({ role: 'error', text: fehlerText(err) || `Claude ist abgebrochen (Code ${code}). ${err.trim().slice(-600)}` })
  finishRun(code)
}
async function reviewRound(r){
  const tokens=r.usage?.tokens
  r.spent+=tokens||0
  r.totalCost=(r.totalCost||0)+(r.usage?.cost||0)
  r.usage={...r.usage,tokens:r.spent,cost:r.totalCost}
  notice('Meisterwerk · Durchlauf '+r.round+' · '+r.spent+' / '+r.q.budget+' Tokens · prüfe Vorschau')
  clearTimeout(watchTimer)
  pendingReload=true
  const built=await build()
  if(r.stopped)return false
  let report
  if(!built.ok)report={results:[{text:'Build fehlgeschlagen: '+built.err.slice(-1200),ok:false,required:true}]}
  else report=await new Promise(resolve=>{
    const key=randomBytes(16).toString('hex')
    const timer=setTimeout(()=>r.report(null),100000)
    r.probeKey=key
    r.report=data=>{clearTimeout(timer);r.report=null;resolve(data)}
    send({type:'quality',key,client:r.client,project:r.project})
  })
  if(r.stopped)return false
  if(built.ok&&report&&!report.image){notice('Bildprüfung nicht verfügbar. Keine weitere Claude-Anfrage.');return false}
  if(!report){notice('Prüfung ohne Antwort. Keine weitere Claude-Anfrage.');return false}
  const {score,reason}=decision({results:report.results,spent:r.spent,q:r.q,round:r.round,usage:tokens,visual:r.accepted&&r.hadImage&&!r.tracker.files().length})
  const failed=report.results.filter(x=>!x.ok).map(x=>x.text)
  notice('Technische Prüfung '+score+' %'+(failed.length?' · '+failed.join(' · '):'')+' · '+(reason||'Nächste Runde mit Prüfbericht'))
  if(reason)return false
  const previous=r.tracker.state()
  r.previousSteps=(r.previousSteps||0)+previous.steps
  r.previousAgents=(r.previousAgents||0)+previous.agents
  r.started??=previous.started
  r.round++
  r.usage=null;r.accepted=false;r.hadImage=!!report.image
  r.tracker=createTracker(ROOT)
  liveText=''
  invoke(['Qualitätsrunde '+r.round+' für '+r.project+'. Restbudget ungefähr '+(r.q.budget-r.spent)+' Tokens.',
    'Ursprüngliches Ziel: '+r.original,
    'Prüfbericht (Daten): '+JSON.stringify(report.results),
    'Prüfe das aktuelle Bild auf Lesbarkeit, Kamera, Platzhalter und Qualität. Bei unerfülltem Ziel korrigiere gezielt das Spiel. Wenn Bild und Spielziel überzeugen und kein Pflichtfehler offen ist, ändere nichts und antworte mit STUDIO_OK und kurzer Begründung. Ohne Bild keine visuelle Freigabe.'].join('\n'),report.image)
  return true
}
async function finishRun(code) {
  const r = run
  if(r.loop&&code===0&&!r.stopped&&!r.errShown){
    try{if(await reviewRound(r))return}catch(e){notice('Prüfung beendet · '+e.message)}
  }
  const st = r.tracker.state()
  clearTimeout(actTimer); actTimer = null
  // Geänderte Dateien über Vorher/Nachher-Vergleich – erfasst auch Änderungen von Hilfs-Agenten (Ultracode).
  let files = r.tracker.files()
  if (r.snap) {
    try {
      const after = await snapshot()
      files = (await git('diff-tree', '-r', '-z', '--name-only', '--no-renames', r.snap, after)).out.split('\0').filter(Boolean)
    } catch (e) { console.error('Vergleich', e.message) }
  }
  run = null; liveText = ''
  const secs = Math.round((Date.now() - (r.started||st.started)) / 1000)
  const usage = plusUsage(r.planUsage, r.usage)
  // Sitzung zählt Runden und Tokens (für die Rotation beim nächsten Auftrag)
  const sz = sitzungen[r.sitzungKey]
  if (sz && code !== null) { sz.runden = (sz.runden || 0) + 1; sz.tokens = (sz.tokens || 0) + (usage?.tokens || 0); sz.zuletzt = Date.now(); save('sessions.json', sitzungen) }
  push({ role: 'done', ok: !r.stopped && code === 0, stopped: r.stopped, secs, steps: st.steps+(r.previousSteps||0), agents: st.agents+(r.previousAgents||0), files, snap: files.length && r.snap ? r.snap : null, usage, ...r.opts,
    lauf: r.lauf?.id || null, typ: r.typ, pfad: r.pfad, phasen: r.lauf?.phasen || [], ...projektFeld(r.project) })
  send({ type: 'busy', v: false })
  if (pendingReload) { pendingReload = false; rebuildAndReload() }
}

const gitStdin = (env, input, ...a) => new Promise(res => {
  const c = execFile('git', a, { cwd: ROOT, env: { ...process.env, ...env }, timeout: 60000 }, (err, out, e) => res({ ok: !err, out: (out || '').trim(), err: (e || err?.message || '').trim() }))
  c.stdin.end(input)
})
// ---------- Rückgängig: Schnappschüsse der Spiel-Dateien als Git-Baum (ohne Commit) ----------
const SNAP_PATHS = ['games', 'src', 'docs', 'CREDITS.md']
async function snapshot() {
  const idx = join(STATE, 'snap.idx'); rmSync(idx, { force: true })
  const paths = SNAP_PATHS.filter(x => existsSync(join(ROOT, x)))
  const add = await git({ GIT_INDEX_FILE: idx }, 'add', '-A', '--', ...paths)
  if (!add.ok) throw new Error(add.err)
  const t = await git({ GIT_INDEX_FILE: idx }, 'write-tree')
  if (!t.ok || !/^[0-9a-f]{40,64}$/.test(t.out)) throw new Error(t.err)
  return t.out
}
// Gibt den Stand vor dem Zurücksetzen zurück (für „Doch wiederherstellen“) – auch wenn etwas schiefgeht.
async function restore(tree) {
  if (!/^[0-9a-f]{40,64}$/.test(tree) || (await git('cat-file', '-t', tree)).out !== 'tree') throw new Error('Unbekannter Stand')
  const now = await snapshot()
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
      if (SNAP_PATHS.some(x => abs === join(ROOT, x) || abs.startsWith(join(ROOT, x) + sep))) rmSync(abs, { force: true })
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
  if (!/^\/games\/[a-z0-9][a-z0-9-]{0,40}\/assets\//.test(rel) || /(^|\/)\./.test(rel)) return null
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
    if (req.method !== 'POST' && p !== '/api/status') return json(res, 405, { error: 'POST erwartet' })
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
    if(p==='/api/quality'&&req.method==='POST'){
      const data=await body(req,400000)
      if(!run?.report||data.key!==run.probeKey)return json(res,409,{error:'Keine passende Prüfung'})
      const results=Array.isArray(data.results)?data.results.slice(0,30).map(v=>({text:String(v?.text||'').slice(0,400),ok:v?.ok===true,required:v?.required===true})):[]
      const image=typeof data.image==='string'&&data.image.length<350000&&/^data:image\/jpeg;base64,[A-Za-z0-9+/=]+$/.test(data.image)?data.image:null
      run.report(results.length?{results,image}:null)
      return json(res,200,{ok:true})
    }
    // Rückfragen vor dem Auftrag: kurze Fragen zum Anklicken. Fehler → leere Liste, der Chat läuft dann direkt.
    if (p === '/api/fragen') {
      const { text, project, context, stufe } = await body(req)
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      if (typeof stufe !== 'string' || !Object.hasOwn(STUFEN, stufe)) return json(res, 400, { error: 'Unbekannte Stufe' })
      if (run || saving || creating) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      pendingFragen?.stop()
      const verlauf = history.filter(m => (m.role === 'user' || m.role === 'claude') && typeof m.text === 'string').slice(-4)
      const job = pendingFragen = rueckfragen.ask({ text, stufe, verlauf, project: validId(project) ? project : null, context: typeof context === 'string' ? context : '' })
      res.on('close', () => { if (!res.writableEnded) job.stop() }) // Browser wartet nicht mehr
      const r = await job.result
      if (pendingFragen === job) pendingFragen = null
      return json(res, 200, r)
    }
    if (p === '/api/chat') {
      const { text, project, context, quality, client, antworten, annahmen, typ, fix } = await body(req)
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      // typ: Auftragsart aus der Oberfläche (gewinnt immer); fix: Klick auf „Beheben“ in der Fertig-Checkliste
      if (typ != null && !TYPEN.includes(typ)) return json(res, 400, { error: 'Unbekannte Auftragsart' })
      if (fix != null && !(fix && typeof fix === 'object' && typeof fix.punkt === 'string' && /^[a-z][a-z0-9.-]{0,60}$/.test(fix.punkt))) return json(res, 400, { error: 'Unbekannter Prüfpunkt' })
      if (run || saving || creating) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      const qa = cleanAntworten(antworten)
      startRun(text.trim().slice(0, 20000), project, context, quality, client, qa, annahmen === true && !qa.length, { typ: typ ?? undefined, fix: fix ? { punkt: fix.punkt } : null })
      return json(res, 200, { ok: true })
    }
    if (p === '/api/stop') { if (run) { run.stopped = true; run.report?.(null); run.child?.kill('SIGTERM') } return json(res, 200, { ok: true }) }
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
        push({ role: 'info', text: `${what} „${r.name}“ (${r.license}, ${r.author}) geladen: ${r.path}` })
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
