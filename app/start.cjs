#!/usr/bin/env node
// Startet die Spielwerk-App (Electron) losgelöst vom Startskript.
//   node app/start.cjs            starten und warten, bis das Fenster da ist (Exit 0) – sonst Exit 1 → Startskript nimmt Chrome
//   node app/start.cjs --dry-run  nur den Befehl zeigen
//   node app/start.cjs --installed     Exit 0, wenn die App vollständig geladen ist
//   node app/start.cjs --can-download  Exit 0, wenn dieses Node die App laden kann (≥ 22.12)
// Entscheidet vorher, was nur auf der Befehlszeile geht: Sandbox (siehe policy.cjs), X11 für Vulkan/WebGPU,
// NVIDIA-PRIME-Umgebung. Die GPU-Schalter selbst setzt main.cjs.
'use strict'
const fs = require('node:fs'), path = require('node:path'), cp = require('node:child_process')
const { sandboxDecision, gpuMode, PRIME_ENV, electronInstalled, nodeCanDownloadApp } = require('./policy.cjs')
const APP = __dirname, REPO = path.resolve(APP, '..')
const STATE = process.env.SPIELWERK_STATE ? path.resolve(REPO, process.env.SPIELWERK_STATE) : path.join(REPO, '.spielwerk')

function electronBin(repo = REPO) { return electronInstalled(repo) }
const readSys = f => { try { return fs.readFileSync(f, 'utf8').trim() } catch { return null } }
function sandboxInfo(bin) {
  let st = null
  try { const s = fs.statSync(path.join(path.dirname(bin), 'chrome-sandbox')); st = { uid: s.uid, mode: s.mode } } catch { }
  const max = readSys('/proc/sys/user/max_user_namespaces')
  return { platform: process.platform, uid: process.getuid?.(), sandboxStat: st, restrictUserns: readSys('/proc/sys/kernel/apparmor_restrict_unprivileged_userns'), usernsClone: readSys('/proc/sys/kernel/unprivileged_userns_clone'), maxUserns: max === null ? null : Number(max) }
}
function hasNvidia() { try { return cp.spawnSync('nvidia-smi', ['-L'], { stdio: 'ignore', timeout: 4000 }).status === 0 } catch { return false } }

// Reiner Teil: aus Lage → Befehl. (tests/app.mjs)
function buildLaunch({ bin, env, sandbox, nvidia, port }) {
  const mode = gpuMode({ env })
  const args = [APP, `--spielwerk-port=${port}`]
  if (sandbox.noSandbox) args.push('--no-sandbox')
  // Vulkan/WebGPU + NVIDIA-PRIME (GLX) laufen unter X11 erprobt; unter Wayland über XWayland.
  if (process.platform === 'linux' && mode !== 'off' && env.DISPLAY) args.push('--ozone-platform=x11')
  const e = { ...env, SPIELWERK_PORT: String(port) }
  delete e.ELECTRON_RUN_AS_NODE // aus Claude Desktop/VS Code geerbt → Electron liefe als Node
  delete e.NODE_OPTIONS
  if (nvidia && mode !== 'off') Object.assign(e, PRIME_ENV)
  return { bin, args, env: e, prime: nvidia && mode !== 'off' }
}

function main() {
  if (process.argv.includes('--installed')) process.exit(electronBin() ? 0 : 1)
  if (process.argv.includes('--can-download')) process.exit(nodeCanDownloadApp() ? 0 : 1)
  const dry = process.argv.includes('--dry-run') || process.env.SPIELWERK_DRYRUN === '1'
  const bin = electronBin()
  if (!bin) { console.error('Spielwerk-App fehlt (node_modules/electron).'); process.exit(2) }
  const port = Number(process.env.SPIELWERK_PORT || 5178)
  const sandbox = sandboxDecision(sandboxInfo(bin))
  const l = buildLaunch({ bin, env: process.env, sandbox, nvidia: hasNvidia(), port })
  if (dry) {
    console.log(`${l.prime ? Object.entries(PRIME_ENV).map(([k, v]) => `${k}=${v} `).join('') : ''}${l.bin} ${l.args.join(' ')}`)
    if (sandbox.noSandbox) console.log(`# ohne Sandbox: ${sandbox.why}`)
    return
  }
  fs.mkdirSync(STATE, { recursive: true })
  const log = fs.openSync(path.join(STATE, 'app.log'), 'a')
  const note = m => { try { fs.writeSync(log, m + '\n') } catch { } }
  note(`--- App-Start ${new Date().toISOString()} ${sandbox.noSandbox ? '(ohne Sandbox: ' + sandbox.why + ')' : ''}`)
  // main.cjs schreibt diese Datei, sobald das Fenster zu sehen ist (oder ein laufendes Fenster nach vorn geholt wurde).
  const ready = path.join(STATE, 'app-ready')
  try { fs.rmSync(ready, { force: true }) } catch { }
  const child = cp.spawn(l.bin, l.args, { env: { ...l.env, SPIELWERK_READY: ready }, detached: true, stdio: ['ignore', log, log], cwd: REPO })
  let exited = null
  child.on('exit', (code, signal) => { exited = { code, signal } })
  child.on('error', e => { exited = { code: 127, signal: null }; note('App-Start ging nicht: ' + e.message) })
  child.unref()
  const wait = Number(process.env.SPIELWERK_APP_WAIT_MS) || 25000, t0 = Date.now()
  const tick = setInterval(() => {
    if (fs.existsSync(ready)) { clearInterval(tick); process.exit(0) }
    if (exited && (exited.code !== 0 || exited.signal)) {
      clearInterval(tick); note(`App beendet sich beim Start (${exited.signal || 'Code ' + exited.code}) – Startskript nimmt Chrome.`); process.exit(1)
    }
    if (Date.now() - t0 < wait) return
    clearInterval(tick)
    if (exited) { note('App beendet (Code 0) ohne eigenes Fenster – vermutlich schon offen.'); process.exit(0) }
    note(`Kein App-Fenster nach ${Math.round(wait / 1000)} s – beende die App, Startskript nimmt Chrome.`)
    try { process.kill(-child.pid, 'SIGTERM') } catch { }
    setTimeout(() => { try { process.kill(-child.pid, 'SIGKILL') } catch { } process.exit(1) }, 1500)
  }, 150)
}
if (require.main === module) main()
module.exports = { buildLaunch, electronBin, sandboxInfo }
