// Lokaler Dienst des Game Creation Hub: zeigt die Oberfläche auf localhost, baut und prüft Unity-Spiele (tools/unity/dienst.mjs)
// und verbindet den Chat mit Claude Code auf diesem PC (dein eigener Claude-Login).
// Start: node tools/hub-server.mjs  (macht normalerweise start-spielwerk.sh)
import { createServer } from 'node:http'
import { spawn, execFile } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync, writeFileSync, appendFileSync, existsSync, mkdirSync, watch, statSync, rmSync, readdirSync } from 'node:fs'
import { createTracker } from './claude-activity.mjs'
import { createSchrittzeiten } from './schrittzeiten.mjs'
import { mitNode } from './claude-env.mjs'
import { join, extname, resolve, sep, dirname, basename, relative } from 'node:path'
import { fileURLToPath } from 'node:url'
import { createRueckfragen, STUFEN, cleanAntworten, antwortBlock } from './rueckfragen.mjs'
import { TYPEN, TYP_NAMEN, WEG_NAMEN, einordnen, pfadOptionen } from './auftrag.mjs'
import { systemPrompt, helfer, planPrompt, bauPrompt, fixPrompt, blickPrompt, fortPrompt, spielStelle } from './vorlagen.mjs'
import { lauefeOrdner, neuerLauf, phase, parsePlan, planDateien, aufraeumen, entscheide, kurzBericht, BLICK_TYPEN } from './pipeline.mjs'
import { PUNKTE, bewerte, offenePunkte, fixAuftrag } from './checkliste.mjs'
import { createUnity } from './unity/dienst.mjs'
import { istUnity, SPIELE } from './unity/projekt.mjs'
import { karte } from './unity/karte.mjs'
import { modellText, einrichten, fertigDa } from './unity/modellbau.mjs'
import { createChatbilder, BILDNAME } from './chatbilder.mjs'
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
const TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.svg': 'image/svg+xml', '.json': 'application/json', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.webp': 'image/webp' }
// Claude ändert nur C#, Daten und Texturen im Unity-Projekt und steuert Unity über genau ein Werkzeug (tools/unity/hub.mjs) –
// nicht Bau-Skripte, Oberfläche, Pakete, Tests oder .git. Modus „default“: alles Nicht-Erlaubte wird abgelehnt.
const ASSETS = './unity/GameCreationHub/Assets'
const EDITABLE = [`${ASSETS}/Spiele/**`, `${ASSETS}/Basis/**`, `${ASSETS}/Daten/**`, './CREDITS.md']
// Internet nur zum Suchen und zum Lesen von Quellcode auf Code-Seiten (fremde Domains werden abgelehnt).
const WEB_HOSTS = ['github.com', 'raw.githubusercontent.com', 'gist.githubusercontent.com', 'gitlab.com', 'codeberg.org', 'www.npmjs.com', 'unpkg.com', 'cdn.jsdelivr.net', 'opensource.org', 'spdx.org']
const ALLOWED_TOOLS = ['WebSearch', ...WEB_HOSTS.map(d => `WebFetch(domain:${d})`), 'Read(./**)', 'Glob', 'Grep', 'Agent', 'Workflow', 'Skill', 'TodoWrite', ...EDITABLE.flatMap(p => [`Edit(${p})`, `Write(${p})`]), 'Bash(git status)', 'Bash(git diff)', 'Bash(git diff --stat)', 'Bash(git log --oneline -20)',
  ...['kompilieren', 'szene', 'bilder', 'fotos', 'modell', 'welt', 'suchen', 'holen', 'material'].map(b => `Bash(node tools/unity/hub.mjs ${b}:*)`)]
const DENIED_TOOLS = ['./package.json', './package-lock.json', './tools/**', './tests/**', './src/**', './app/**', './.git/**', `${ASSETS}/Basis/Hub/**`, `${ASSETS}/**/*.meta`, `${ASSETS}/Spiele/*/Erzeugt/**`].flatMap(p => [`Edit(${p})`, `Write(${p})`])
const SYSTEM = systemPrompt() // tools/unity/vorlagen/system.md
// Bauen dauert Minuten: der Bash-Aufruf darf so lange warten. Auf Helfer im Hintergrund wartet Claude Code sonst nur 10 Minuten
Object.assign(CLAUDE_ENV, { BASH_DEFAULT_TIMEOUT_MS: '2700000', BASH_MAX_TIMEOUT_MS: '3600000', CLAUDE_CODE_PRINT_BG_WAIT_CEILING_MS: '3600000' })
// Plan-Schritt: nur lesen (Read/Glob/Grep), alles Schreibende und Web zusätzlich gesperrt
const PLAN_ALLOWED = ['Read(./**)', 'Glob', 'Grep']
const PLAN_DENIED = [...DENIED_TOOLS, 'Edit(./**)', 'Write(./**)', 'Bash', 'WebFetch', 'WebSearch']

mkdirSync(STATE, { recursive: true })
const load = (f, d) => { try { return JSON.parse(readFileSync(join(STATE, f), 'utf8')) } catch { return d } }
const save = (f, v) => { try { writeFileSync(join(STATE, f), JSON.stringify(v)) } catch (e) { console.error('speichern', f, e.message) } }

// ---------- Sitzungen je Spiel (PLAN §2.4) ----------
// { "unity-<slug>": { id, runden, kontext, letzter:{plan,dateien}, zuletzt } } – ein Spielwechsel ist ein anderes Gespräch.
// kontext = Tokens, die Claude beim letzten Schritt wirklich im Gespräch hatte (nicht der Verbrauch: der zählt jeden Schritt neu).
// Ist das Fenster fast voll, beginnt ein neues Gespräch; der Auftrag bekommt dann die letzten Chat-Einträge, den letzten
// Plan und die zuletzt geänderten Dateien als Daten.
const SITZUNG_MAX = { kontext: 150000, runden: 25 }
let sitzungen = load('sessions.json', {})
// Gespräche der früheren Browser-Spiele fallen weg
sitzungen = Object.fromEntries(Object.entries(sitzungen && typeof sitzungen === 'object' ? sitzungen : {}).filter(([k]) => istUnity(k)))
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
// SPIELWERK_PRUEFUNG: '' = echter Prüflauf des gebauten Spiels, 'attrappe' = Bau und Prüfung nur gespielt (Tests), 'aus' = keine Prüfung.
const PRUEFUNG = String(process.env.SPIELWERK_PRUEFUNG || '').trim().toLowerCase()
const CL_DIR = join(STATE, 'checkliste')
const spielDa = slug => !!unity.finde(slug)
function ladeCl(slug) {
  if (!istUnity(slug)) return null
  try { const c = JSON.parse(readFileSync(join(CL_DIR, slug + '.json'), 'utf8')); return c && typeof c === 'object' && Array.isArray(c.punkte) ? c : null } catch { return null }
}
function speichereCl(slug, cl) {
  try { mkdirSync(CL_DIR, { recursive: true }); writeFileSync(join(CL_DIR, slug + '.json'), JSON.stringify(cl, null, 2) + '\n') } catch (e) { console.error('Checkliste', e.message) }
}
const spielTitel = slug => unity.finde(slug)?.title || null
function schreibeZeile(z) {
  const f = join(STATE, 'laeufe.jsonl')
  try {
    appendFileSync(f, JSON.stringify(z) + '\n')
    if (statSync(f).size > 1 << 20) writeFileSync(f, readFileSync(f, 'utf8').trim().split('\n').slice(-500).join('\n') + '\n')
  } catch (e) { console.error('laeufe.jsonl', e.message) }
}
// Hintergrund-Prüfung (Nachprüfung nach dem schnellen Weg oder „Jetzt prüfen“): höchstens eine, ein neuer Auftrag bricht sie ab.
let pruefJob = null // { slug, art: 'nach'|'hand'|'rest', ac }
const pruefLaeuft = slug => (pruefJob?.slug === slug && pruefJob.art !== 'rest') || (run?.pruefSlug === slug)
function stoppeHintergrund() { if (pruefJob) { pruefJob.ac.abort(); pruefJob = null } }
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
const unity = createUnity({ ROOT, STATE, send, melde: (project, text) => push({ role: 'error', text, project }), wunsch: (id, w) => annehmen(id, w), arbeit: id => arbeitAn(id) })
function push(item) { history.push(item); if (history.length > 400) history = history.slice(-400); save('chat.json', history); send({ type: 'msg', m: item }) }

// ---------- Oberfläche bauen + neu laden (die Spiele baut unity.bauen) ----------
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
// Ändert sich die Oberfläche (src), baut der Dienst sie neu und die Seite lädt neu – während eines Auftrags erst danach
try {
  watch(join(ROOT, 'src'), { recursive: true }, onChange).on('error', e => console.error('watch', e.message))
} catch (e) { watchOk = false; console.error('watch', e.message) }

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
function claudeArgs(o, project, { resume = null, allowed = ALLOWED_TOOLS, denied = DENIED_TOOLS } = {}) {
  const s = unity.finde(project)
  const active = s ? `\nAktives Spiel: ${s.rel}/ („${s.title}“, im Werkzeug „${s.slug}“). Ändere bei Spielwünschen nur dieses Spiel.` : ''
  const a = ['-p', '--output-format', 'stream-json', '--verbose', '--include-partial-messages', '--permission-mode', 'default',
    '--allowedTools', ...allowed, '--disallowedTools', ...denied, '--append-system-prompt', SYSTEM + active]
  if (allowed === ALLOWED_TOOLS) a.push('--agents', JSON.stringify(helfer()))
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
  if (ev.session_id && run?.project) setzeSitzung(run.project, ev.session_id)
  if (ev.type === 'rate_limit_event' && readLimits(ev.rate_limit_info)) send({ type: 'limits', ...limitsView() })
  const imPlan = run.phase === 'plan'
  const u = ev.type === 'assistant' && !ev.parent_tool_use_id ? ev.message?.usage : null
  if (u && sitzungen[run.project]) {
    const n = ['input_tokens', 'cache_read_input_tokens', 'cache_creation_input_tokens'].reduce((a, k) => a + (Number(u[k]) || 0), 0)
    if (n) sitzungen[run.project].kontext = n // gespeichert wird am Ende des Auftrags
  }
  if (ev.type === 'result') {
    if (imPlan) { run.planUsage = readUsage(ev) || run.planUsage; if (!ev.is_error) run.planErgebnis = String(ev.result || '') }
    else run.usage = readUsage(ev) || run.usage
  }
  if (ev.type === 'result' && ev.is_error) {
    const t = String(ev.result || ev.subtype || 'Fehler')
    const weg = /no conversation found|session.*not found/i.test(t)
    if (weg) loescheSitzung(run.project)
    // Fehler im Plan: der Bau entscheidet danach (Anmelde-/Limit-Fehler brechen dort ab)
    if (imPlan) { run.planFehler = t; return }
    run.errShown = true
    if (weg) push({ role: 'error', text: 'Das alte Gespräch gibt es nicht mehr. Schick die Nachricht noch einmal, dann beginnt ein neues.', ...projektFeld(run.project) })
    else push({ role: 'error', text: isLoginErr(t) ? LOGIN_MSG : isLimitErr(t) ? 'Dein Claude-Limit ist gerade erreicht. Später nochmal versuchen.' : t, ...projektFeld(run.project) })
    return
  }
  run.zeiten.feed(ev); run.bilder.feed(ev)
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
const projektFeld = project => istUnity(project) ? { project } : {}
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
const CHATBILDER = join(STATE, 'chatbilder')
// Jüngste Bilder aus dem Spiel (Prüfung oder Foto-Lauf), damit Claude sofort sieht, wovon die Rede ist → Pfade ab Projekt
function standBilder(slug) {
  const dirs = [], s = unity.finde(slug)
  if (s) dirs.push(join(ROOT, '.spielwerk/unity/fotos', s.slug), join(ROOT, '.spielwerk/unity/bilder', s.slug))
  try { for (const id of readdirSync(LAEUFE).sort().reverse()) { const d = join(LAEUFE, id); try { if (JSON.parse(readFileSync(join(d, 'auftrag.json'), 'utf8')).slug === slug) for (const r of readdirSync(d)) if (r.startsWith('runde-')) dirs.push(join(d, r)) } catch { } } } catch { }
  const zeit = d => { for (const n of ['spiel.jpg', 'bilder.json']) try { return statSync(join(d, n)).mtimeMs } catch { } return 0 }
  const d = dirs.map(d => [d, zeit(d)]).filter(x => x[1]).sort((a, b) => b[1] - a[1])[0]?.[0]
  return d && d.startsWith(ROOT + sep) ? readdirSync(d).filter(n => n.endsWith('.jpg') && n !== 'start.jpg').sort().map(n => relative(ROOT, join(d, n)).split(sep).join('/')) : []
}
// Letzte Chat-Einträge eines Spiels für ein neues Gespräch (PLAN §2.4)
const verlaufVon = project => history.filter(m => (m.role === 'user' || m.role === 'claude') && typeof m.text === 'string' && m.project === project)
  .slice(-4).map(m => ({ role: m.role === 'claude' ? 'assistant' : 'user', text: m.text }))

// Pipeline-Vorderseite (PLAN §2.1): Auftrag einordnen → Weg/Modell → (Plan, nur lesend) → Bauen mit Vorlage
// spiel = Kennung eines vorhandenen Unity-Spiels (prüft /api/chat) · develop = „Mit Claude entwickeln“: neues Spiel, gründlich
const neuerRun = ({ opts, spiel, original, annahmen, lauf, typ, pfad, popt, fix, live }) => ({ child: null, stopped: false, errShown: false, tracker: createTracker(ROOT), zeiten: createSchrittzeiten(), bilder: createChatbilder({ root: ROOT, dir: CHATBILDER, zeige: m => push({ role: 'bilder', ...m, ...projektFeld(spiel) }) }), snap: null, opts, usage: null, usageSumme: null,
  project: spiel, original, round: 1, annahmen, startMs: Date.now(), previousSteps: 0, previousAgents: 0,
  lauf, typ, pfad, popt, plan: null, phasen: lauf.phasen, fix, phase: 'auftrag',
  live, clStart: ladeCl(spiel), pruefAc: null, pruefSlug: null, buildOk: null, endCode: null, mal: 0 })
async function startRun(text, spiel, context, antworten = [], annahmen = false, { typ, fix, develop = false, budget, live = null } = {}) {
  pendingFragen?.stop(); pendingFragen = null
  const mode = settings.mode
  const fixPunkt = typeof fix?.punkt === 'string' ? fix.punkt : null
  // Klick auf „Beheben“: den Auftrag baut der Dienst selbst aus der gespeicherten Checkliste (Typ und Weg aus dem Prüfpunkt).
  const fa = fixPunkt ? fixAuftrag(ladeCl(spiel) || { slug: spiel, titel: spielTitel(spiel), punkte: [] }, fixPunkt) : null
  if (fa) { text = fa.text; typ ??= fa.typ }
  const a = einordnen({ text, typ, develop, mode })
  if (fa && (mode === 'normal' || mode === 'eigen')) a.pfad = fa.pfad
  const popt = pfadOptionen({ pfad: a.pfad, mode, settings, budget })
  // F8: Joni spielt weiter und sieht das Ergebnis selbst. Ein Baufehler wird trotzdem behoben, sonst käme der Wunsch nie an.
  if (live) Object.assign(popt, { nachpruefung: false, maxFixRunden: Math.max(1, popt.maxFixRunden) })
  const opts = { mode, model: popt.model, effort: popt.effort, ultracode: popt.ultracode }
  // Fehler und Checklisten-Klick laufen ohne Rückfragen – dann auch kein Annahmen-Hinweis.
  if (a.typ === 'fehler' || fixPunkt) annahmen = false
  let verlauf = null, vorarbeit = null
  const s = sitzungen[spiel]
  if (s && (s.kontext > SITZUNG_MAX.kontext || s.runden > SITZUNG_MAX.runden)) { verlauf = verlaufVon(spiel); vorarbeit = s.letzter || null; loescheSitzung(spiel) }
  // Neues Gespräch: Karte des Spiels mitgeben, dann muss Claude nicht erst alle Dateien lesen
  const uebersicht = !sitzungen[spiel] && spielDa(spiel) ? karte(unity.finde(spiel)) : ''
  // Im Verlauf steht Jonis Auftrag mit den gewählten Antworten; Claude bekommt beides als einen Text.
  push({ role: 'user', text, ...(antworten.length ? { antworten } : {}), ...opts, project: spiel })
  const original = text + antwortBlock(antworten)
  // Modell-Skripte brauchen Python und Blender: beim ersten Mal nebenher holen, während Claude noch liest
  const modelle = spielDa(spiel) ? modellText(ROOT, unity.finde(spiel)) : ''
  if (modelle && a.typ !== 'fehler' && a.typ !== 'gefuehl' && !fertigDa() && PRUEFUNG !== 'attrappe' && !process.env.SPIELWERK_UNITY) einrichten().catch(e => console.error('Modellbau', e.message))
  let lauf = null
  try {
    lauf = neuerLauf(LAEUFE, { slug: spiel, typ: a.typ, pfad: a.pfad, grund: a.grund, mode, model: popt.model, effort: popt.effort, text: original.slice(0, 4000), ...(fixPunkt ? { fix: fixPunkt } : {}) }, ROOT)
  } catch (e) { console.error('Lauf', e.message) }
  lauf ??= { id: null, dir: null, rel: null, phasen: [] }
  run = neuerRun({ opts, spiel, original, annahmen, lauf, typ: a.typ, pfad: a.pfad, popt, fix: fixPunkt, live })
  phase(lauf, 'auftrag', send).ende(true, a.grund)
  notice('Auftrag · ' + (TYP_NAMEN[a.typ] || a.typ) + ' · ' + WEG_NAMEN[a.pfad] + (live ? ' · aus dem laufenden Spiel' : ''))
  if (verlauf) notice('Neues Gespräch für dieses Spiel (das alte war sehr lang) · die letzten Nachrichten gehen mit')
  // Meisterwerk gilt nur für diesen einen Auftrag.
  if (settings.mode === 'meisterwerk') { setMode(DEFAULT_MODE); save('settings.json', settings); send({ type: 'settings', ...view(), reset: 'meisterwerk' }) }
  liveText = ''
  send({ type: 'busy', v: true, kind: 'run' }); sendActivity()
  merkeLauf('start')
  run.snap = run.letzterSnap = await snapshot().catch(() => null)   // Stand vor Claudes Änderungen (für „Rückgängig“)
  merkeLauf('start')
  if (run.stopped) return finishRun(null)
  if (popt.plan) {
    const abbruch = await planSchritt(original + (live ? '\n\n' + spielStelle(live.stelle) : ''), verlauf, vorarbeit, uebersicht)
    if (run.stopped) return finishRun(null)
    if (abbruch) return finishRun(1)
  }
  // Offene Punkte der gespeicherten Checkliste gehen als Daten mit (nur gründlich, höchstens 6)
  let prompt = bauPrompt({ text, antworten, typ: a.typ, pfad: a.pfad, spiel, plan: run.plan, verlauf, vorarbeit, offen: run.clStart ? offenMitPflicht(run.clStart, 6) : null,
    kontext: typeof context === 'string' ? context : '', annahmen: run.annahmen, live: live?.stelle, karte: sitzungen[spiel] ? '' : uebersicht, modelle: a.typ === 'fehler' ? '' : modelle, stand: a.typ === 'look' ? standBilder(spiel) : null })
  // „ultracode“ am Anfang schaltet bei Claude Code die Mehr-Agenten-Arbeit (Workflows) frei – nur in Runde 1.
  if (popt.ultracode) prompt = 'ultracode\n\n' + prompt
  return finishRun(await claudeRunde(prompt, live?.bild))
}

// ---------- F8 im laufenden Spiel (tools/unity/wunsch.mjs) ----------
// Wünsche, die warten: { id, w }. Liegt auch auf der Platte: Ein Neustart des Dienstes verliert keinen
const schlange = (l => (Array.isArray(l) ? l : []).filter(x => istUnity(x?.id) && typeof x.w?.text === 'string' && x.w.text.trim()))(load('schlange.json', []))
const sichereSchlange = () => save('schlange.json', schlange)
const kontexte = {} // letzter Zusatz-Text der Oberfläche je Spiel, den ein Wunsch aus dem Spiel nicht mitbringen kann
function annehmen(id, w) {
  if (run || saving) {
    if (schlange.length < 10) { schlange.push({ id, w }); sichereSchlange() }
    else verworfen([{ id, w }], 'Es warten schon 10 Wünsche')
    return
  }
  if (!spielDa(id)) return naechsterWunsch()
  stoppeHintergrund()
  lastActive = Date.now()
  startRun(w.text, id, kontexte[id] || '', [], true, { live: w }).catch(e => { console.error('Wunsch', e); push({ role: 'error', text: 'Der Wunsch aus dem Spiel ging nicht: ' + e.message, project: id }); if (run?.live === w) return finishRun(1) })
}
function naechsterWunsch() { const n = !run && !saving && schlange.shift(); if (n) { sichereSchlange(); annehmen(n.id, n.w) } }
// Wünsche, aus denen nichts wird, bleiben im Chat stehen, und im Spiel steht es auch
function verworfen(l, grund) {
  for (const { id, w } of l) push({ role: 'info', text: `${grund}. Nicht bearbeitet: „${w.text}“`, project: id })
  for (const id of new Set(l.map(x => x.id))) { const n = l.filter(x => x.id === id).length; unity.sage(id, 'fehler', `${grund} · ${n === 1 ? 'dein Wunsch steht' : n + ' Wünsche stehen'} im Hub-Chat`) }
}
// Was die Anzeige im Spiel zeigt, solange Claude an diesem Spiel arbeitet
function arbeitAn(id) {
  const wartend = schlange.filter(x => x.id === id).length
  if (run?.project === id) return { text: run.phase === 'plan' ? 'Claude plant' : run.round > 1 ? 'Claude bessert nach' : 'Claude arbeitet daran', auftrag: run.original.replace(/\s+/g, ' ').slice(0, 60), seit: run.startMs, wartend }
  return wartend ? { text: 'Dein Wunsch wartet, Claude ist noch an einem anderen Auftrag', auftrag: '', seit: 0, wartend: wartend - 1 } : null
}
// Claudes Antwort als eine kurze Zeile
const zeileAus = t => { const s = String(t || '').replace(/[*_`#>]+/g, '').replace(/\s+/g, ' ').trim(), e = s.search(/[.!?](\s|$)/); return kuerzenVorn(e > 0 && e < 150 ? s.slice(0, e + 1) : s, 150) }
const kuerzenVorn = (t, n) => (t.length > n ? t.slice(0, n - 1) + '…' : t)
function sageImSpiel(r, ok) {
  if (r.stopped) return r.nichtMehr ? undefined : unity.sage(r.project, 'fehler', 'Gestoppt')
  if (r.buildOk === false) return unity.sage(r.project, 'fehler', 'Der neue Stand hat noch einen Fehler, du spielst den alten weiter')
  if (ok && r.geaendert && !r.buildOk) return unity.sage(r.project, 'fehler', 'Claude ist fertig, aber der neue Stand ist nicht gebaut. Mehr steht im Hub')
  if (ok && r.errShown) ok = false
  if (ok && !r.geaendert) return unity.sage(r.project, 'fertig', 'Nichts am Spiel geändert' + (r.letzterText ? ' · ' + zeileAus(r.letzterText) : ''))
  unity.sage(r.project, ok ? 'fertig' : 'fehler', ok ? (r.imSpiel ? 'Schon im Spiel' + (r.letzterText ? ' · ' + zeileAus(r.letzterText) : '') : zeileAus(r.letzterText) || 'Fertig') : 'Das hat nicht geklappt, mehr steht im Hub')
}

// ---------- Auftrag übersteht einen Neustart des Dienstes ----------
// lauf.json = der laufende Auftrag. Liegt sie beim Start noch da, wurde der Dienst mittendrin beendet: Claude arbeitet dann oft
// allein weiter, aber niemand baut das Ergebnis. bei: start (Claude lief noch nicht) · claude · bau (Claude ist fertig)
const LAUF_DATEI = join(STATE, 'lauf.json')
// Startzeit des Prozesses (Linux): dieselbe Nummer kann später ein anderes Programm haben
const prozessStart = pid => { try { const t = readFileSync(`/proc/${pid}/stat`, 'utf8').split(') ').pop().split(' '); return t[0] === 'Z' ? null : t[19] } catch { return null } } // Z = beendet, nur noch nicht abgeholt
const lebtNoch = x => !!x.pid && !!x.pidStart && prozessStart(x.pid) === x.pidStart
function merkeLauf(bei) {
  const r = run; if (!r) return
  r.bei = bei
  const pid = bei === 'claude' ? r.child?.pid : null
  save('lauf.json', { bei, pid: pid || null, pidStart: pid ? prozessStart(pid) : null, project: r.project, original: r.original, typ: r.typ, pfad: r.pfad, popt: r.popt, opts: r.opts, fix: r.fix,
    live: r.live ? { text: r.live.text, stelle: r.live.stelle } : null, lauf: r.lauf, snap: r.snap, startMs: r.startMs, plan: r.plan, mal: r.mal })
}
const vergissLauf = () => rmSync(LAUF_DATEI, { force: true })
async function setzeFort() {
  const x = load('lauf.json', null)
  if (!x) return false
  if (!istUnity(x.project) || !spielDa(x.project) || typeof x.original !== 'string' || !x.popt || !x.opts) { vergissLauf(); return false }
  const lauf = x.lauf?.dir && existsSync(x.lauf.dir) ? { ...x.lauf, phasen: x.lauf.phasen || [] } : { id: null, dir: null, rel: null, phasen: [] }
  run = neuerRun({ ...x, spiel: x.project, annahmen: false, lauf })
  const r = run
  Object.assign(r, { mal: (x.mal || 0) + 1, plan: x.plan || null, startMs: x.startMs || Date.now(), snap: x.snap || null, letzterSnap: x.snap || null, phase: 'bauen' })
  // Zeitgrenze ab jetzt: Der Hub kann lange zu gewesen sein
  const lebt = lebtNoch(x)
  if (!lebt) r.startMs = Date.now()
  send({ type: 'busy', v: true, kind: 'run' }); sendActivity()
  if (r.mal > 2) {
    vergissLauf()
    push({ role: 'error', text: `Der Hub wurde bei diesem Auftrag mehrmals beendet, ich versuche es nicht weiter: „${r.original.slice(0, 200)}“`, project: r.project })
    return finishRun(1).then(() => true)
  }
  save('lauf.json', { ...x, mal: r.mal })
  if (x.bei === 'claude' && lebt) {
    notice('Der Hub wurde mitten im Auftrag neu gestartet · Claude arbeitet weiter, danach wird gebaut')
    r.child = { pid: x.pid, kill: sig => { try { process.kill(x.pid, sig) } catch { } } }
    const ende = Date.now() + Math.min(x.popt.wandMs || 45 * 60000, 60 * 60000)
    while (lebtNoch(x) && !r.stopped) {
      if (Date.now() > ende) r.child.kill('SIGTERM')
      await new Promise(f => setTimeout(f, 500))
    }
    r.child = null
  } else if (x.bei !== 'claude') notice('Der Hub wurde mitten im Auftrag neu gestartet · ' + (x.bei === 'bau' ? 'Die Änderung wird jetzt gebaut' : 'Claude fängt jetzt an'))
  else notice('Der Hub wurde mitten im Auftrag beendet · Claude macht dort weiter, wo er war')
  if (!r.snap && x.bei === 'start') r.snap = r.letzterSnap = await snapshot().catch(() => null)
  if (r.stopped) return finishRun(null).then(() => true)
  if (x.bei === 'bau') return finishRun(0).then(() => true)
  // Ob Claude fertig war, weiß niemand: Im selben Gespräch nachsehen lassen, ohne Gespräch beginnt der Auftrag neu
  const fort = x.bei === 'claude' && !!sitzungen[r.project]
  const prompt = fort ? fortPrompt({ ziel: r.original, spiel: r.project }) : bauPrompt({ text: r.original, antworten: [], typ: r.typ, pfad: r.pfad, spiel: r.project, plan: r.plan, kontext: '', annahmen: true, live: r.live?.stelle, karte: sitzungen[r.project] ? '' : karte(unity.finde(r.project)), modelle: r.typ === 'fehler' ? '' : modellText(ROOT, unity.finde(r.project)) })
  await finishRun(await claudeRunde(prompt))
  return true
}

// Claude-Aufruf mit Live-Ereignissen; → { code, err }
function spawnClaude(args, input, image) {
  return new Promise(done => {
    const child = spawn(CLAUDE, args, { cwd: ROOT, env: CLAUDE_ENV, stdio: ['pipe', 'pipe', 'pipe'] })
    run.child = child
    merkeLauf('claude')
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
async function planSchritt(text, verlauf, vorarbeit, karte) {
  const r = run
  const ph = phase(r.lauf, 'plan', send)
  Object.assign(r, { phase: 'plan', planTexte: [], planErgebnis: '', planFehler: null })
  const args = claudeArgs({ model: r.popt.planModel, effort: r.popt.planEffort }, r.project,
    { resume: sitzungen[r.project]?.id || null, allowed: PLAN_ALLOWED, denied: PLAN_DENIED })
  const { code, err } = await spawnClaude(args, planPrompt({ text, typ: r.typ, spiel: r.project, verlauf, vorarbeit, karte, offen: r.clStart ? offenMitPflicht(r.clStart, 6) : null }))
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
  const args = claudeArgs(r.opts, r.project, { resume: sitzungen[r.project]?.id || null })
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
// Test-Attrappe (SPIELWERK_PRUEFUNG=attrappe): Fixture statt gebautem Spiel. PRUEFROT im Auftrag → Runde 1 rot,
// PRUEFWARTEN → die Prüfung dauert 3 s (zum Testen von Stopp und Abbruch), PRUEFBILD → mit Bildern (Blick-Runde), PRUEFWEG → Prüfung fällt aus.
async function attrappe({ slug, tiefe, out, signal, runde, original }) {
  if ((/PRUEFWARTEN/.test(original) && !(await warteAb(3000, signal))) || signal?.aborted) return { version: 1, verfuegbar: true, slug, tiefe, abgebrochen: 'abgebrochen' }
  if (/PRUEFWEG/.test(original)) return { version: 1, verfuegbar: false, grund: 'Kein Bildschirm da', slug, tiefe }
  const b = JSON.parse(readFileSync(join(ROOT, 'tests', 'fixtures', 'pruefung', (runde === 1 && /PRUEFROT/.test(original) ? 'rot' : 'gruen') + '.json'), 'utf8'))
  Object.assign(b, { slug, tiefe })
  if (!/PRUEFBILD/.test(original)) b.bilder = b.bilder.map(x => ({ ...x, name: 'x-' + x.name })) // ohne „spiel“ gibt es keine Blick-Runde
  try { mkdirSync(out, { recursive: true }); for (const x of b.bilder) writeFileSync(join(out, x.datei), 'bild'); writeFileSync(join(out, 'bericht.json'), JSON.stringify(b, null, 2)) } catch { }
  return b
}
// → Bericht für die Checkliste. Wirft nicht; ging die Prüfung nicht: { verfuegbar:false, grund }.
async function pruefeJetzt({ slug, tiefe, out, signal, runde = 1, original = '' }) {
  if (PRUEFUNG === 'attrappe') return attrappe({ slug, tiefe, out, signal, runde, original })
  if (PRUEFUNG === 'aus') return { version: 1, verfuegbar: false, grund: 'Die Spielprüfung ist ausgeschaltet.', slug, tiefe }
  return unity.pruefen(slug, { out, signal, tiefe })
}
const baueSpiel = (slug, signal, szene) => PRUEFUNG === 'attrappe' ? { ok: true, uebersprungen: true } : unity.bauen(slug, { signal, nurWennNoetig: true, szene })
// Ging die Prüfung nicht (kein Bildschirm, Spiel nicht gebaut), sagt der Chat das einmal je Grund – das Spiel gilt dann als ungeprüft.
let ausfallGesagt = null
function ungeprueftHinweis(bericht, project) {
  if (bericht?.verfuegbar !== false || ausfallGesagt === String(bericht.grund)) return
  ausfallGesagt = String(bericht.grund)
  push({ role: 'info', text: 'Die Spielprüfung ging nicht: ' + kuerzen(bericht.grund || 'unbekannter Grund', 300).replace(/[^.!?]$/, '$&.') + ' Das liegt nicht am Spiel – es ist nur ungeprüft.', ...projektFeld(project) })
}
// Bericht → Checkliste, speichern, SSE. Ging die Prüfung nicht, bleibt der letzte echte Stand.
function checklisteAus(slug, bericht, lauf, out) {
  const alt = ladeCl(slug)
  const cl = bewerte(bericht, { slug, titel: spielTitel(slug), lauf: lauf?.id || null })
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
// Bilder für die Fix-Runde: Spielbild zuerst (inline), die übrigen als volle Pfade zum Lesen
// blick: danach Mitte und die Blickpunkte, das Startbild zuletzt; sonst Startbild an zweiter Stelle
function pruefBilder(bericht, lauf, n, blick = false) {
  const l = (Array.isArray(bericht?.bilder) ? bericht.bilder : []).filter(b => typeof b?.datei === 'string' && /^[a-z0-9_-]+\.jpg$/i.test(b.datei))
  const rang = b => (blick ? { spiel: 0, mitte: 1, start: 3 } : { spiel: 0, start: 1 })[b.name] ?? 2
  l.sort((x, y) => rang(x) - rang(y))
  const dir = rundeDir(lauf, n)
  const pfade = l.map(b => lauf?.rel ? `${lauf.rel}/runde-${n}/${b.datei}` : join(dir, b.datei))
  let erstes = null
  if (l.length) try { const buf = readFileSync(join(dir, l[0].datei)); if (buf.length < 4e6) erstes = 'data:image/jpeg;base64,' + buf.toString('base64') } catch { }
  return { pfade, erstes }
}
async function buildPhase(r) {
  const ph = phase(r.lauf, 'build', send)
  r.pruefAc = new AbortController()
  let b
  try { b = await baueSpiel(r.project, r.pruefAc.signal, r.live?.stelle?.szene) } finally { r.pruefAc = null }
  r.buildOk = b.ok; r.buildErr = b.ok ? null : b.err; r.rest = b.rest === true
  ph.ende(b.ok, b.ok ? (b.live ? 'nicht nötig' : b.uebersprungen ? 'unverändert' : '') : 'Build-Fehler')
  // Nur Werte, Licht oder Dinge geändert: Das liest das laufende Spiel selbst
  r.imSpiel = b.live === true
  if (r.imSpiel) notice('Ohne Bau · Die Änderung ist schon im Spiel')
  return b
}

const buildFehlerBericht = (slug, tiefe, err) => ({ version: 1, verfuegbar: true, slug, tiefe, start: { ok: false, fehler: 'Build fehlgeschlagen: ' + String(err).slice(0, 1200), titel: null, ladeSek: null } })
// Hat Claude seit dem letzten Aufruf Dateien geändert? Ohne Git unbekannt → ja
async function geaendertSeitRunde(r) {
  if (!r.letzterSnap) return true
  const jetzt = await snapshot().catch(() => null)
  if (!jetzt) return true
  const neu = jetzt !== r.letzterSnap
  r.letzterSnap = jetzt
  return neu
}
const zwischenDateien = async (von, bis, filter) => (await git('diff-tree', '-r', '-z', '--name-only', '--no-renames', ...(filter ? ['--diff-filter=' + filter] : []), von, bis)).out.split('\0').filter(Boolean)
// Gründlicher Weg: Build → Prüfen → Checkliste → entscheide() → Fix- oder Blick-Runde → … (blockiert, Joni sieht die Phasen). → letzte Checkliste
async function pruefSchleife(r) {
  const slug = r.project, tiefe = r.popt.pruefTiefe
  let cl = null, clVorher = null, fixTokens = 0, geblickt = false, imBlick = false
  for (;;) {
    const b = await buildPhase(r)
    if (r.stopped) return cl
    const out = rundeDir(r.lauf, r.round)
    let bericht
    // Solange gespielt wird, geht kein Prüffenster auf, auch nicht für ein anderes Spiel
    if (b.ok && unity.gespielt) { if (!b.live) notice('Ohne Prüfung, du spielst gerade' + (unity.spielt(slug) ? ' · Das Spiel lädt den neuen Stand' : ' ein anderes Spiel')); return cl }
    if (b.ok) {
      const ph = phase(r.lauf, 'pruefen', send)
      r.pruefAc = new AbortController(); r.pruefSlug = slug
      send({ type: 'pruefung', v: true })
      try { bericht = await pruefeJetzt({ slug, tiefe, out, signal: r.pruefAc.signal, runde: r.round, original: r.original }) }
      finally { send({ type: 'pruefung', v: false }); r.pruefAc = null; r.pruefSlug = null }
      ph.ende(!r.stopped && !bericht.abgebrochen && bericht.verfuegbar !== false, r.stopped ? 'gestoppt' : bericht.abgebrochen || (bericht.verfuegbar === false ? 'ging nicht' : `${bericht.secs ?? 0} s`))
      if (r.stopped) return cl
      ungeprueftHinweis(bericht, slug)
    } else bericht = buildFehlerBericht(slug, tiefe, r.buildErr)
    const phc = phase(r.lauf, 'checkliste', send)
    cl = checklisteAus(slug, bericht, r.lauf, out)
    phc.ende(true, cl.score + ' %')
    notice(clZeile(cl))
    // Mittlerer Weg: Hat Claude sein Ergebnis beim Bauen schon fotografiert und angesehen, wäre eine Blick-Runde dasselbe noch einmal
    const blick = !geblickt && !r.fix && !(r.pfad === 'mittel' && r.zeiten.selbstGesehen()) && BLICK_TYPEN.includes(r.typ) && (bericht.bilder || []).some(x => x.name === 'spiel')
    const e = entscheide({ runde: r.round, maxFixRunden: r.popt.maxFixRunden, startMs: r.startMs, wandMs: r.popt.wandMs, cl, clVorher, pfad: r.pfad,
      clBasis: r.clStart, typ: r.typ, fixPunkt: r.fix, blick, grund: bericht.verfuegbar === false ? kuerzen(bericht.grund, 200) : '',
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
function starteNachpruefung(r, zeile) {
  const slug = r.project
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
    ph.ende(!bericht.abgebrochen && bericht.verfuegbar !== false, bericht.abgebrochen || (bericht.verfuegbar === false ? 'ging nicht' : `${bericht.secs ?? 0} s`))
    ungeprueftHinweis(bericht, slug)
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

// F8: Joni spielt schon im neuen Stand, die übrigen Szenen baut Unity daneben. Ein neuer Auftrag bricht das ab, dann holt der nächste Bau es nach.
function starteRestbau(slug) {
  stoppeHintergrund()
  const ac = new AbortController(), job = pruefJob = { slug, art: 'rest', ac }
  unity.bauRest(slug, { signal: ac.signal }).catch(e => console.error('Restbau', e)).finally(() => { if (pruefJob === job) pruefJob = null })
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
      const b = await baueSpiel(slug, ac.signal)
      bericht = ac.signal.aborted ? null : b.ok ? await pruefeJetzt({ slug, tiefe, out, signal: ac.signal }) : buildFehlerBericht(slug, tiefe, b.err)
    }
    finally { send({ type: 'pruefung', v: false }) }
    if (ac.signal.aborted) { ph.ende(false, 'abgebrochen'); return }
    ph.ende(!bericht.abgebrochen && bericht.verfuegbar !== false, bericht.abgebrochen || (bericht.verfuegbar === false ? 'ging nicht' : `${bericht.secs ?? 0} s`))
    ungeprueftHinweis(bericht, slug)
    const phc = phase(lauf, 'checkliste', send)
    const cl = checklisteAus(slug, bericht, lauf, out)
    phc.ende(true, cl.score + ' %')
  })().catch(e => console.error('Prüfung', e)).finally(() => { if (pruefJob === job) pruefJob = null })
}

async function finishRun(code) {
  const r = run
  merkeLauf('bau')
  r.bilder.ende()
  let cl = null
  const fertigGebaut = code === 0 && !r.stopped && !r.errShown && !!r.popt?.pruefTiefe
  const geaendert = r.geaendert = fertigGebaut && await geaendertSeitRunde(r)
  // Eine reine Frage ändert nichts – dann gibt es auch nichts zu bauen und zu prüfen
  const pruefbar = geaendert && !r.stopped && spielDa(r.project)
  if (pruefbar) {
    try {
      if (r.popt.nachpruefung) await buildPhase(r) // schneller Weg: erst „Fertig“, dann Nachprüfung
      else cl = await pruefSchleife(r)
    } catch (e) { console.error('Prüfung', e); notice('Prüfung beendet · ' + e.message) }
  }
  const st = r.tracker.state()
  clearTimeout(actTimer); actTimer = null
  // Geänderte Dateien über Vorher/Nachher-Vergleich – erfasst auch Änderungen von Hilfs-Agenten (Ultracode).
  let files = r.tracker.files()
  if (r.snap) {
    try {
      const after = await snapshot()
      files = await zwischenDateien(r.snap, after)
      // Ein Auftrag gehört zu einem Spiel: hat Claude dabei ein anderes verändert, muss Joni das wissen
      const eigen = unity.finde(r.project)?.rel + '/', fremd = [...new Set((await zwischenDateien(r.snap, after, 'MD')).filter(f => f.startsWith(SPIELE + '/') && !f.startsWith(eigen)).map(f => f.split('/')[4]))]
      if (fremd.length) notice('Achtung: Dabei wurde auch ein anderes Spiel geändert (' + fremd.join(', ') + '). Mit „Rückgängig“ holst du den Stand davor zurück.')
    } catch (e) { console.error('Vergleich', e.message) }
  }
  run = null; liveText = ''; vergissLauf()
  const gemessen = cl && cl.verfuegbar !== false
  const secs = Math.round((Date.now() - (r.started || st.started || r.startMs)) / 1000)
  const usage = plusUsage(r.planUsage, r.usageSumme, r.usage)
  // Sitzung zählt Runden und merkt sich den letzten Auftrag (für ein neues Gespräch, wenn dieses voll ist)
  const sz = sitzungen[r.project]
  if (sz && code !== null) { sz.runden = (sz.runden || 0) + 1; if (files.length || r.plan) sz.letzter = { plan: r.plan, dateien: files.slice(0, 12) }; sz.zuletzt = Date.now(); save('sessions.json', sitzungen) }
  const ok = !r.stopped && (r.endCode ?? code) === 0
  const scoreVorher = Number.isFinite(r.clStart?.score) ? r.clStart.score : null
  // Fertig heißt: gebaut. Sonst steht dabei, dass im Spiel noch der alte Stand läuft
  push({ role: 'done', ok, ...(ok && pruefbar && !r.buildOk ? { nichtGebaut: true } : {}), stopped: r.stopped, secs, steps: st.steps + r.previousSteps, agents: st.agents + r.previousAgents, files, snap: files.length && r.snap ? r.snap : null, usage, ...r.opts,
    lauf: r.lauf?.id || null, typ: r.typ, pfad: r.pfad, phasen: (r.lauf?.phasen || []).map(x => ({ ...x })), runden: r.round,
    ...(gemessen ? { checkliste: { score: cl.score, fertig: cl.fertig, pflichtOffen: cl.pflichtOffen } } : {}), scoreVorher, ...projektFeld(r.project) })
  send({ type: 'busy', v: false })
  if (r.buildOk === false && !r.stopped) send({ type: 'build', ok: false, err: r.buildErr })
  unity.zeige()
  if (pendingReload) { pendingReload = false; rebuildAndReload() }
  try { aufraeumen(LAEUFE, 20) } catch { }
  const zeile = { id: r.lauf?.id || null, slug: r.project, typ: r.typ, pfad: r.pfad, mode: r.opts.mode, model: r.opts.model, effort: r.opts.effort,
    phasen: (r.lauf?.phasen || []).map(x => ({ ...x })), runden: r.round, scoreVorher, scoreNachher: gemessen ? cl.score : null, fertig: gemessen ? cl.fertig : null,
    tokens: usage?.tokens ?? null, cost: usage?.cost ?? null, files: files.length, ok, zeiten: r.zeiten.summe() }
  if (r.lauf?.dir) try { writeFileSync(join(r.lauf.dir, 'schritte.json'), JSON.stringify(r.zeiten.schritte()) + '\n') } catch { }
  sageImSpiel(r, ok)
  if (pruefbar && r.popt.nachpruefung && r.buildOk && ok && !unity.gespielt) starteNachpruefung(r, zeile)
  else schreibeZeile(zeile)
  if (r.rest && r.buildOk && !r.stopped) starteRestbau(r.project)
  naechsterWunsch()
}

const gitStdin = (env, input, ...a) => new Promise(res => {
  const c = execFile('git', a, { cwd: ROOT, env: { ...process.env, ...env }, timeout: 60000 }, (err, out, e) => res({ ok: !err, out: (out || '').trim(), err: (e || err?.message || '').trim() }))
  c.stdin.end(input)
})
// ---------- Rückgängig: Schnappschüsse der Spiel-Dateien als Git-Baum (ohne Commit) ----------
// Nur die Quellen der Unity-Spiele, .gitignore gilt. Der Index bleibt liegen: so liest Git nur geänderte Dateien neu.
const SNAP_PATHS = ['unity/GameCreationHub/Assets', 'CREDITS.md']
// Nacheinander: ein gemeinsamer Index (Auftrag, Prüf-Build und Nachprüfung können sich überschneiden)
let snapKette = Promise.resolve()
function snapshot() { const p = snapKette.then(snapshotJetzt); snapKette = p.catch(() => { }); return p }
async function snapshotJetzt() {
  const idx = join(STATE, 'snap-unity.idx'), paths = SNAP_PATHS.filter(x => existsSync(join(ROOT, x)))
  const add = await git({ GIT_INDEX_FILE: idx }, 'add', '-A', '--', ...paths)
  if (!add.ok) throw new Error(add.err)
  const t = await git({ GIT_INDEX_FILE: idx }, 'write-tree')
  if (!t.ok || !/^[0-9a-f]{40,64}$/.test(t.out)) throw new Error(t.err)
  return t.out
}
// Gibt den Stand vor dem Zurücksetzen zurück (für „Doch wiederherstellen“) – auch wenn etwas schiefgeht.
async function restore(tree) {
  if (!/^[0-9a-f]{40,64}$/.test(tree) || (await git('cat-file', '-t', tree)).out !== 'tree') throw new Error('Unbekannter Stand')
  if ((await git('ls-tree', '--name-only', tree, 'unity')).out !== 'unity') throw new Error('Dieser Stand gehört zu einem alten Browser-Spiel, die gibt es nicht mehr.')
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
function serveFile(res, rel) {
  const f = resolve(DIST, '.' + rel)
  let data
  try {
    if (!f.startsWith(DIST + sep)) throw 0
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
const server = createServer((req, res) => { handle(req, res).catch(e => { console.error(e); try { if (!res.headersSent) res.writeHead(500); res.end() } catch { } }) })
async function handle(req, res) {
  // Nur Anfragen an localhost (schützt vor DNS-Rebinding).
  if (!HOSTS.has(req.headers.host || '')) { res.writeHead(403); return res.end('Nur lokal') }
  const url = new URL(req.url, `http://${req.headers.host}`)
  const p = url.pathname
  if (p === '/api/ping') return json(res, 200, { app: 'spielwerk', arbeitet: !!(run || saving || pruefJob || unity.job || schlange.length) }) // Startskript: dann nicht neu starten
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
    if (p === '/api/unity' && req.method === 'GET') return json(res, 200, unity.stand())
    if (p === '/api/unity/bild' && req.method === 'GET') {
      const f = unity.bild(url.searchParams.get('game'))
      if (!f) return json(res, 404, { error: 'Kein Bild' })
      res.writeHead(200, { 'content-type': TYPES[extname(f)] || 'image/jpeg', 'cache-control': 'private, max-age=86400', 'x-content-type-options': 'nosniff' })
      return res.end(readFileSync(f))
    }
    if (p === '/api/bild' && req.method === 'GET') { // Zwischenbild aus dem Chat
      const n = url.searchParams.get('n') || '', f = join(CHATBILDER, n)
      if (!BILDNAME.test(n) || !existsSync(f)) return json(res, 404, { error: 'Kein Bild' })
      res.writeHead(200, { 'content-type': TYPES[extname(f)], 'cache-control': 'private, max-age=86400', 'x-content-type-options': 'nosniff' })
      return res.end(readFileSync(f))
    }
    if (p.startsWith('/api/unity/') && req.method === 'POST') {
      const [code, antwort] = await unity.route(p, await body(req), run ? 'Claude arbeitet noch.' : saving ? 'Werkstatt beschäftigt.' : pruefJob ? pruefJob.art === 'rest' ? 'Unity baut noch die übrigen Szenen.' : 'Es läuft gerade eine Prüfung.' : null)
      return json(res, code, antwort)
    }
    // Fertig-Checkliste: GET = gespeicherter Stand, POST = jetzt prüfen (ohne Claude, Ergebnis per SSE „checkliste“)
    if (p === '/api/checkliste' && req.method === 'GET') {
      const game = url.searchParams.get('game')
      if (!istUnity(game)) return json(res, 400, { error: 'Unbekanntes Spiel' })
      return json(res, 200, { checkliste: ladeCl(game), laeuft: pruefLaeuft(game) })
    }
    if (req.method !== 'POST' && p !== '/api/status') return json(res, 405, { error: 'POST erwartet' })
    if (p === '/api/checkliste') {
      const { game, tiefe = 'kurz' } = await body(req)
      if (!spielDa(game)) return json(res, 400, { error: 'Unbekanntes Spiel' })
      if (tiefe !== 'kurz' && tiefe !== 'voll') return json(res, 400, { error: 'Prüftiefe ist kurz oder voll' })
      if (run || saving || pruefJob?.art === 'hand') return json(res, 409, { error: run ? 'Claude arbeitet noch' : saving ? 'Werkstatt beschäftigt' : 'Es läuft schon eine Prüfung' })
      starteHandpruefung(game, tiefe)
      return json(res, 202, { ok: true })
    }
    if (p === '/api/status') return json(res, 200, { ...(await gitStatus()), busy: !!run, session: Object.hasOwn(sitzungen, url.searchParams.get('game') || ''), build: lastBuild })
    // Rückfragen vor dem Auftrag: kurze Fragen zum Anklicken. Fehler → leere Liste, der Chat läuft dann direkt.
    if (p === '/api/fragen') {
      const { text, project, context, stufe } = await body(req)
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      if (typeof stufe !== 'string' || !Object.hasOwn(STUFEN, stufe)) return json(res, 400, { error: 'Unbekannte Stufe' })
      if (run || saving) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      pendingFragen?.stop()
      // Nur das Gespräch dieses Spiels, sonst fragt die KI nach dem falschen
      const verlauf = history.filter(m => (m.role === 'user' || m.role === 'claude') && typeof m.text === 'string' && m.project === project).slice(-4)
      const job = pendingFragen = rueckfragen.ask({ text, stufe, verlauf, project, context: typeof context === 'string' ? context : '' })
      res.on('close', () => { if (!res.writableEnded) job.stop() }) // Browser wartet nicht mehr
      const r = await job.result
      if (pendingFragen === job) pendingFragen = null
      return json(res, 200, r)
    }
    if (p === '/api/chat') {
      const { text: roh, project, context, quality, antworten, annahmen, typ, fix } = await body(req)
      // Mit fix (Klick auf „Beheben“) baut der Dienst den Text selbst – ein eigener Text darf dann fehlen.
      const text = typeof roh === 'string' && roh.trim() ? roh : fix ? 'Beheben' : roh
      if (typeof text !== 'string' || !text.trim()) return json(res, 400, { error: 'Leere Nachricht' })
      // typ: Auftragsart aus der Oberfläche (gewinnt immer); fix: Klick auf „Beheben“ in der Fertig-Checkliste
      if (typ != null && !TYPEN.includes(typ)) return json(res, 400, { error: 'Unbekannte Auftragsart' })
      if (fix != null && !(fix && typeof fix === 'object' && typeof fix.punkt === 'string' && /^[a-z][a-z0-9.-]{0,60}$/.test(fix.punkt) && PUNKTE.some(x => x.id === fix.punkt))) return json(res, 400, { error: 'Unbekannter Prüfpunkt' })
      if (run || saving) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      if (!spielDa(project)) return json(res, 400, { error: 'Dieses Spiel gibt es nicht (mehr). Wähl oben ein Spiel oder leg mit „Neues Spiel“ eins an.' })
      const qa = cleanAntworten(antworten)
      if (typeof context === 'string') kontexte[project] = context
      stoppeHintergrund() // laufende Nachprüfung/Prüfung abbrechen: der neue Auftrag hat Vorrang
      startRun(text.trim().slice(0, 20000), project, context, qa, annahmen === true && !qa.length, { typ: typ ?? undefined, fix: fix ? { punkt: fix.punkt } : null, develop: quality?.develop === true, budget: quality?.budget })
      return json(res, 200, { ok: true })
    }
    if (p === '/api/stop') { const weg = schlange.splice(0); if (weg.length) { sichereSchlange(); verworfen(weg, 'Gestoppt') } if (run) run.nichtMehr = weg.some(x => x.id === run.project); if (run) { run.stopped = true; run.pruefAc?.abort(); run.child?.kill('SIGTERM') } else { stoppeHintergrund(); unity.stoppe() }; return json(res, 200, { ok: true }) }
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
      if (run || saving) return json(res, 409, { error: 'Claude arbeitet noch' })
      const { snap } = await body(req)
      if (!history.some(m => m.snap === snap)) return json(res, 400, { error: 'Diesen Stand kenne ich nicht' })
      stoppeHintergrund(); unity.stoppe() // sonst baut Unity mit einer Mischung aus altem und neuem Stand weiter
      saving = true; send({ type: 'busy', v: true, kind: 'undo' })
      try { const back = await restore(snap); unity.zeige(); push({ role: 'info', text: 'Zurückgesetzt auf den Stand davor. „Spielen“ baut das Spiel vorher neu.', snap: back, redo: true }) }
      catch (e) { push(e.redo ? { role: 'error', text: 'Rückgängig ging nur teilweise: ' + e.message + ' Mit dem Knopf holst du den Stand von vorher zurück.', snap: e.redo, redo: true } : { role: 'error', text: 'Rückgängig ging nicht: ' + e.message }) }
      finally { saving = false; send({ type: 'busy', v: false }); naechsterWunsch() }
      return json(res, 200, { ok: true })
    }
    if (p === '/api/new') {
      if (run || saving) return json(res, 409, { error: 'Claude arbeitet noch' })
      // Mit Spiel: nur dessen Gespräch (Sitzung + Chat-Einträge); ohne: alles
      const { project } = await body(req).catch(() => ({}))
      if (istUnity(project)) { loescheSitzung(project); history = history.filter(m => m.project !== project) }
      else { sitzungen = {}; save('sessions.json', sitzungen); history = [] }
      save('chat.json', history); send(hello())
      return json(res, 200, { ok: true })
    }
    if (p === '/api/save') {
      if (run || saving) return json(res, 409, { error: saving ? 'Speichere gerade' : 'Claude arbeitet noch' })
      saving = true; send({ type: 'busy', v: true, kind: 'save' })
      let r
      try { r = await saveWork() } finally { saving = false; send({ type: 'busy', v: false }) }
      push({ role: r.ok ? 'info' : 'error', text: r.text })
      naechsterWunsch()
      return json(res, 200, r)
    }
    json(res, 404, { error: 'Unbekannt' })
  } catch (e) { json(res, 400, { error: e.message }) }
}

// Beendet sich selbst, wenn lange kein Browser mehr offen ist.
setInterval(() => { if (!run && !pruefJob && !unity.job && !unity.gespielt && clients.size === 0 && Date.now() - lastActive > IDLE_MS) { console.log('Leerlauf – beende.'); process.exit(0) } }, 60000).unref()

process.on('unhandledRejection', e => console.error('unhandledRejection', e))
server.on('error', e => { console.error(e.code === 'EADDRINUSE' ? `Port ${PORT} ist belegt.` : e.message); process.exit(1) })
// Erst den Port belegen (verhindert zwei Dienste gleichzeitig), dann bauen.
server.listen(PORT, '127.0.0.1', async () => {
  console.log(`Spielwerk läuft: http://localhost:${PORT}`)
  // Erst der unterbrochene Auftrag, dann der Rest aus der Zeit vor dem Neustart
  setzeFort().catch(e => { console.error('Fortsetzen', e); vergissLauf(); if (run) return finishRun(1) }).then(x => { if (!x) naechsterWunsch() })
  // SKIP_BUILD (Tests): dist gilt als aktuell
  if (process.env.SPIELWERK_SKIP_BUILD && existsSync(join(DIST, 'index.html'))) { lastBuild = { ok: true }; return }
  console.log('Baue …'); const r = await build(); console.log(r.ok ? 'Gebaut.' : 'Bau fehlgeschlagen:\n' + r.err)
  send({ type: 'build', ok: r.ok, err: r.err })
})
