// Selbsttest Spielwerk-App (Electron): Regeln (Navigation, Sandbox, GPU), Startskript-Wahl, echter Start im Xvfb.
import { spawn, spawnSync } from 'node:child_process'
import { mkdtempSync, mkdirSync, cpSync, writeFileSync, symlinkSync, rmSync, existsSync, readFileSync, chmodSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const P = require('../app/policy.cjs')
const { buildLaunch, electronBin } = require('../app/start.cjs')
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const ROOT = resolve('.')

// ---------- Navigations-Sperre ----------
const PORT = 5178
for (const [url, want] of [
  ['http://localhost:5178/', 'allow'], ['http://127.0.0.1:5178/#q=ultra', 'allow'], ['http://localhost:5178/api/events?t=1', 'allow'],
  ['http://localhost:5179/', 'external'], ['https://localhost:5178/', 'external'], ['http://evil.example:5178/', 'external'],
  ['https://sketchfab.com/3d-models/abc', 'external'], ['https://sketchfab.com/settings/password', 'external'],
  ['file:///etc/passwd', 'deny'], ['javascript:alert(1)', 'deny'], ['data:text/html,x', 'deny'], ['chrome://gpu', 'deny'],
  ['http://user:pw@localhost:5178/', 'deny'], ['kaputt', 'deny'], ['', 'deny'],
]) check(P.linkAction(url, PORT) === want, `Link ${url || '(leer)'} → ${want}`)
check(P.permissionOk('pointerLock', 'http://localhost:5178/', PORT) && P.permissionOk('fullscreen', 'http://127.0.0.1:5178', PORT), 'Rechte: Maus fangen + Vollbild für die eigene Seite')
check(!P.permissionOk('pointerLock', 'https://evil.example/', PORT) && !P.permissionOk('notifications', 'http://localhost:5178/', PORT) && !P.permissionOk('media', 'http://localhost:5178/', PORT), 'Rechte: fremde Seite / Mikro / Mitteilungen nein')

// ---------- Sandbox-Erkennung (falsche stat-Daten) ----------
const SUID = { uid: 0, mode: 0o104755 }, NPM = { uid: 1000, mode: 0o100755 }
const sb = (o) => P.sandboxDecision({ platform: 'linux', uid: 1000, sandboxStat: NPM, restrictUserns: null, usernsClone: null, maxUserns: 63000, ...o })
check(sb({ restrictUserns: '1' }).noSandbox === true, 'Ubuntu 24.04 (AppArmor sperrt Namensräume, chrome-sandbox aus npm) → --no-sandbox')
check(sb({ restrictUserns: '1', sandboxStat: SUID }).noSandbox === false, 'chrome-sandbox root/4755 → Sandbox bleibt')
check(sb({ restrictUserns: '1', sandboxStat: { uid: 0, mode: 0o100755 } }).noSandbox === true, 'chrome-sandbox root ohne SUID → --no-sandbox')
check(sb({ restrictUserns: '1', sandboxStat: { uid: 1000, mode: 0o104755 } }).noSandbox === true, 'chrome-sandbox SUID, aber nicht root → --no-sandbox')
check(sb({ restrictUserns: '0' }).noSandbox === false && sb({}).noSandbox === false, 'Namensräume erlaubt (Ubuntu 22.04, ältere) → Sandbox bleibt')
check(sb({ usernsClone: '0' }).noSandbox === true && sb({ maxUserns: 0 }).noSandbox === true, 'Namensräume abgeschaltet (Debian-Schalter / max=0) → --no-sandbox')
check(sb({ restrictUserns: '1', sandboxStat: null }).noSandbox === true, 'chrome-sandbox fehlt + gesperrt → --no-sandbox')
check(sb({ uid: 0 }).noSandbox === true, 'als root → --no-sandbox')
check(P.sandboxDecision({ platform: 'darwin', sandboxStat: null }).noSandbox === false, 'kein Linux → nichts ändern')

// ---------- GPU-Schalter ----------
const flat = sw => sw.map(([k, v]) => v === undefined ? k : `${k}=${v}`)
const full = flat(P.gpuSwitches('full', 'linux')), safe = flat(P.gpuSwitches('safe', 'linux')), off = flat(P.gpuSwitches('off', 'linux'))
check(['enable-unsafe-webgpu', 'ignore-gpu-blocklist', 'enable-gpu-rasterization', 'force_high_performance_gpu', 'disable-renderer-backgrounding', 'disable-background-timer-throttling', 'enable-features=Vulkan,VulkanFromANGLE,DefaultANGLEVulkan'].every(f => full.includes(f)), `GPU voll: ${full.join(' ')}`)
check(!full.some(f => f.startsWith('use-angle')), 'GPU voll: kein --use-angle=vulkan (würde ohne Vulkan alles auf Software stellen)')
check(!safe.some(f => /Vulkan/.test(f)) && safe.includes('enable-unsafe-webgpu'), 'GPU sicher: ohne Vulkan-Extras')
check(!off.some(f => /webgpu|Vulkan|blocklist/.test(f)), 'SPIELWERK_GPU_FLAGS=off: keine GPU-Extras')
const now = 1e12
check(P.gpuMode({ env: { SPIELWERK_GPU_FLAGS: 'off' } }) === 'off' && P.gpuMode({ argv: ['--spielwerk-safe-gpu'] }) === 'safe' && P.gpuMode({}) === 'full', 'GPU-Modus: off / safe (Neustart) / voll')
check(P.gpuMode({ marker: { safe: true, at: now - 86400e3, electron: '45' }, electron: '45', now }) === 'safe', 'Nach Absturz: 3 Tage sicher')
check(P.gpuMode({ marker: { safe: true, at: now - 4 * 86400e3, electron: '45' }, electron: '45', now }) === 'full' && P.gpuMode({ marker: { safe: true, at: now, electron: '44' }, electron: '45', now }) === 'full', 'Nach 3 Tagen / neuer Electron-Version: wieder voll probieren')
check(P.gpuBroken({ webgl: 'disabled_off', gpu_compositing: 'disabled_software' }) && !P.gpuBroken({ webgl: 'enabled', gpu_compositing: 'enabled' }) && !P.gpuBroken(null), 'GPU-Ausfall erkannt (nur Software)')

// ---------- Absturz-Schleife, leeres Fenster, Node-Version ----------
{ const st = []; const r = [0, 1000, 2000, 3000].map(t => P.crashReloadOk(st, t)); check(r.join() === 'true,true,true,false' && P.crashReloadOk(st, 70000), `Seite stürzt ab: 3× pro Minute neu laden, dann nicht mehr (${r.join()})`) }
{ const w = 64, h = 48, one = new Uint8Array(w * h * 4).fill(0); const two = one.slice(); for (let i = 0; i < two.length / 2; i += 4) { two[i] = 200; two[i + 1] = 210; two[i + 2] = 220 }
  check(P.blankImage(one, w, h) && P.blankImage(new Uint8Array(0), 0, 0) && !P.blankImage(two, w, h), 'Fenster-Foto: einfarbig/leer = kaputt, mit Inhalt = gut') }
check(P.nodeCanDownloadApp('22.12.0') && P.nodeCanDownloadApp('24.1.0') && !P.nodeCanDownloadApp('22.11.0') && !P.nodeCanDownloadApp('20.18.1'), 'App-Download braucht Node ≥ 22.12')

// ---------- Fenster merken ----------
const D = [{ workArea: { x: 0, y: 0, width: 1920, height: 1080 } }]
check(JSON.stringify(P.sanitizeWindowState({ x: 100, y: 50, width: 1200, height: 800, maximized: true }, D)) === JSON.stringify({ width: 1200, height: 800, maximized: true, fullscreen: false, x: 100, y: 50 }), 'Fenster: Größe/Position/maximiert gemerkt')
check(P.sanitizeWindowState({ x: 5000, y: 50, width: 1200, height: 800 }, D).x === undefined, 'Fenster: Monitor weg → Position vergessen')
check(P.sanitizeWindowState('kaputt', D).width === 1440 && P.sanitizeWindowState({ width: 10, height: 1e9 }, D).width === 640, 'Fenster: Unsinn → Standard/Grenzen')

// ---------- Start-Befehl (app/start.cjs) ----------
const l = buildLaunch({ bin: '/x/electron', env: { DISPLAY: ':0', ELECTRON_RUN_AS_NODE: '1', NODE_OPTIONS: '--x', HOME: '/h' }, sandbox: { noSandbox: true }, nvidia: true, port: 5178 })
check(l.env.__NV_PRIME_RENDER_OFFLOAD === '1' && l.env.__GLX_VENDOR_LIBRARY_NAME === 'nvidia' && l.env.__VK_LAYER_NV_optimus === 'NVIDIA_only', 'NVIDIA da → PRIME-Umgebung')
check(l.args.includes('--no-sandbox') && l.args.includes('--ozone-platform=x11') && l.args.includes('--spielwerk-port=5178'), `Start-Argumente: ${l.args.slice(1).join(' ')}`)
check(!('ELECTRON_RUN_AS_NODE' in l.env) && !('NODE_OPTIONS' in l.env), 'ELECTRON_RUN_AS_NODE/NODE_OPTIONS (aus Claude Desktop geerbt) entfernt')
const l2 = buildLaunch({ bin: '/x/electron', env: { SPIELWERK_GPU_FLAGS: 'off' }, sandbox: { noSandbox: false }, nvidia: true, port: 5178 })
check(!l2.args.includes('--no-sandbox') && !l2.args.includes('--ozone-platform=x11') && !l2.env.__NV_PRIME_RENDER_OFFLOAD, 'Sandbox ok + GPU-Extras aus → schlichter Start')

// ---------- Sicherheits-Einstellungen im Hauptprozess ----------
const mainSrc = readFileSync('app/main.cjs', 'utf8'), pre = readFileSync('app/preload.cjs', 'utf8')
check(/contextIsolation: true, nodeIntegration: false, sandbox: true/.test(mainSrc), 'Fenster: contextIsolation, kein Node, Sandbox')
check(!/action: 'allow'/.test(mainSrc) && /web-contents-created[\s\S]{0,400}setWindowOpenHandler/.test(mainSrc) && /web-contents-created[\s\S]{0,400}will-frame-navigate/.test(mainSrc), 'Neue Fenster nie erlaubt; Sperre gilt für alle webContents (auch Unterrahmen)')
check(/setWindowOpenHandler/.test(mainSrc) && /'will-navigate', guard/.test(mainSrc) && /'will-redirect', guard/.test(mainSrc) && /requestSingleInstanceLock/.test(mainSrc), 'Navigations-Sperre, Fenster-Öffnen, nur eine Instanz')
check(!/require\('(fs|child_process|node:)/.test(pre) && /exposeInMainWorld\('spielwerkApp'/.test(pre), 'Preload: nur spielwerkApp, kein Node für die Seite')

// ---------- Startskript: welcher Weg? (Probe-Ordner, Platzhalter-Programme) ----------
const tmp = mkdtempSync(join(tmpdir(), 'spielwerk-app-'))
try {
  const repo = join(tmp, 'repo'), bin = join(tmp, 'bin'), home = join(tmp, 'home')
  mkdirSync(join(repo, 'tools'), { recursive: true }); mkdirSync(bin); mkdirSync(home)
  cpSync('start-spielwerk.sh', join(repo, 'start-spielwerk.sh')); cpSync('app', join(repo, 'app'), { recursive: true }); cpSync('tools/desktop-entry.sh', join(repo, 'tools/desktop-entry.sh'))
  // nur Grundwerkzeuge im PATH, kein echtes Chrome/nvidia-smi
  for (const t of ['bash', 'sh', 'env', 'dirname', 'readlink', 'mkdir', 'head', 'grep', 'cat', 'pwd', 'find', 'sleep', 'touch']) {
    const p = spawnSync('bash', ['-c', `command -v ${t}`], { encoding: 'utf8' }).stdout.trim(); if (p) symlinkSync(p, join(bin, t))
  }
  symlinkSync(process.execPath, join(bin, 'node'))
  const stub = (name, code = 0) => { writeFileSync(join(bin, name), `#!/bin/sh\nexit ${code}\n`); chmodSync(join(bin, name), 0o755) }
  const run = (extra = {}) => spawnSync('bash', [join(repo, 'start-spielwerk.sh')], { encoding: 'utf8', env: { PATH: bin, HOME: home, SPIELWERK_DRYRUN: '1', ...extra } }).stdout.trim()
  check(run() === 'xdg-open http://localhost:5178/', `Ohne App + ohne Chrome → xdg-open (${run()})`)
  stub('google-chrome-stable')
  check(/^google-chrome-stable --app=http:\/\/localhost:5178\/ .*--enable-unsafe-webgpu/.test(run()), 'Ohne App, Chrome da → Chrome-App-Fenster')
  // Halb geladene App (Programm da, aber path.txt fehlt – z. B. Entpacken abgebrochen) → nicht benutzen, neu laden
  const elDir = join(repo, 'node_modules/electron'), fakeEl = join(elDir, 'dist/electron')
  mkdirSync(join(elDir, 'dist'), { recursive: true }); writeFileSync(fakeEl, '#!/bin/sh\nexit 0\n'); chmodSync(fakeEl, 0o755)
  writeFileSync(join(elDir, 'package.json'), '{"version":"45.8.2"}'); writeFileSync(join(elDir, 'dist/version'), '45.8.2'); writeFileSync(join(elDir, 'install.js'), '')
  let out = run({ DISPLAY: ':0' })
  check(/^google-chrome-stable --app=/.test(out) && /App-Download: node_modules\/electron\/install.js/.test(out), `App halb geladen (ohne path.txt) → Chrome + neu laden (${out.split('\n').pop()})`)
  writeFileSync(join(elDir, 'path.txt'), 'electron'); writeFileSync(join(elDir, 'dist/version'), '45.0.0')
  check(/^google-chrome-stable --app=/.test(run()), 'App-Version passt nicht zum Paket → Chrome')
  writeFileSync(join(elDir, 'dist/version'), 'v45.8.2')
  out = run({ DISPLAY: ':0' })
  check(!/App-Download/.test(out), 'App vollständig → kein Download')
  check(out.split('\n')[0].startsWith(`${fakeEl} ${join(repo, 'app')} --spielwerk-port=5178`) && /--ozone-platform=x11/.test(out) && !/__NV_PRIME/.test(out), `App da → Spielwerk-App (${out.split('\n')[0].replace(tmp, '…')})`)
  stub('nvidia-smi')
  out = run({ DISPLAY: ':0', SPIELWERK_PORT: '5180' })
  check(/^__NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only .*electron .*--spielwerk-port=5180/.test(out), 'App + NVIDIA → PRIME-Umgebung, Port weitergegeben')
  stub('nvidia-smi', 1)
  check(!/__NV_PRIME/.test(run()), 'nvidia-smi geht nicht → kein PRIME')
  check(/^google-chrome-stable --app=/.test(run({ SPIELWERK_BROWSER: 'chrome' })), 'SPIELWERK_BROWSER=chrome erzwingt Chrome')
  check(run({ SPIELWERK_BROWSER: 'xdg' }) === 'xdg-open http://localhost:5178/', 'SPIELWERK_BROWSER=xdg erzwingt Standard-Browser')
  // ---------- Echter Start (ohne Probe) mit Platzhalter-Programmen: kommt das Fenster nicht, öffnet Chrome ----------
  const seen = join(tmp, 'seen'), chromeSeen = join(tmp, 'chrome-seen')
  stub('nvidia-smi')
  writeFileSync(join(bin, 'google-chrome-stable'), `#!/bin/sh\necho "$@" > '${chromeSeen}'\n`); chmodSync(join(bin, 'google-chrome-stable'), 0o755)
  const openOnly = (elScript, extra = {}) => {
    rmSync(chromeSeen, { force: true }); rmSync(seen, { force: true })
    writeFileSync(fakeEl, elScript); chmodSync(fakeEl, 0o755)
    const t0 = Date.now()
    const r = spawnSync('bash', [join(repo, 'start-spielwerk.sh')], { encoding: 'utf8', timeout: 60000, env: { PATH: bin, HOME: home, DISPLAY: ':0', SPIELWERK_OPEN_ONLY: '1', ELECTRON_RUN_AS_NODE: '1', ...extra } })
    for (let i = 0; i < 40 && !existsSync(chromeSeen); i++) spawnSync('sleep', ['0.05'])
    return { code: r.status, ms: Date.now() - t0, chrome: existsSync(chromeSeen) ? readFileSync(chromeSeen, 'utf8') : null, seen: existsSync(seen) ? readFileSync(seen, 'utf8') : '' }
  }
  let o = openOnly('#!/bin/sh\nexit 1\n')
  check(o.chrome && /--app=http:\/\/localhost:5178\//.test(o.chrome), `App stirbt beim Start (Exit 1) → Chrome öffnet (${o.ms} ms)`)
  o = openOnly(`#!/bin/sh\nenv > '${seen}'; echo "ARGS $@" >> '${seen}'; echo ok > "$SPIELWERK_READY"; exec sleep 3\n`)
  check(!o.chrome && o.code === 0, `App meldet „Fenster da“ → kein Chrome (${o.ms} ms)`)
  check(/__NV_PRIME_RENDER_OFFLOAD=1/.test(o.seen) && /__GLX_VENDOR_LIBRARY_NAME=nvidia/.test(o.seen) && /ARGS .*--ozone-platform=x11/.test(o.seen) && !/ELECTRON_RUN_AS_NODE/.test(o.seen), 'Echter Start gibt PRIME-Umgebung + X11 weiter, ohne ELECTRON_RUN_AS_NODE')
  o = openOnly('#!/bin/sh\nexec sleep 20\n', { SPIELWERK_APP_WAIT_MS: '1500' })
  check(o.chrome && o.ms < 10000, `App hängt ohne Fenster → nach Wartezeit Chrome (${o.ms} ms)`)
  o = openOnly('#!/bin/sh\nexit 0\n', { SPIELWERK_APP_WAIT_MS: '1500' })
  check(!o.chrome, 'App beendet sich mit 0 (schon offen) → kein zweites Fenster')
  stub('nvidia-smi', 1)
  // Läuft gerade ein Auftrag, startet nichts neu und holt nichts: nur das Fenster geht auf
  {
    const dienst = spawn(process.execPath, ['-e', "require('http').createServer((q,r)=>r.end('{\"app\":\"spielwerk\",\"arbeitet\":true}')).listen(0,'127.0.0.1',function(){console.log(this.address().port)})"], { stdio: ['ignore', 'pipe', 'inherit'] })
    const port = await new Promise(f => dienst.stdout.once('data', d => f(String(d).trim())))
    stub('flock'); stub('google-chrome-stable')
    writeFileSync(join(repo, 'tools/stand-holen.sh'), `touch '${join(tmp, 'geholt')}'\n`); writeFileSync(join(bin, 'pkill'), `#!/bin/sh\ntouch '${join(tmp, 'beendet')}'\n`); chmodSync(join(bin, 'pkill'), 0o755)
    const r = spawnSync('bash', [join(repo, 'start-spielwerk.sh')], { encoding: 'utf8', timeout: 60000, env: { PATH: bin, HOME: home, SPIELWERK_PORT: port, SPIELWERK_BROWSER: 'chrome' } })
    dienst.kill()
    check(r.status === 0 && /Claude arbeitet gerade/.test(r.stdout) && !existsSync(join(tmp, 'geholt')) && !existsSync(join(tmp, 'beendet')), `Start, während Claude arbeitet: kein Neustart, kein Update mittendrin (${r.stdout.trim().split('\n').pop()})`)
  }

  // Desktop-Eintrag
  const desk = spawnSync('bash', ['tools/desktop-entry.sh', '/home/joni/Spielwerk'], { encoding: 'utf8' }).stdout
  check(/StartupWMClass=Spielwerk/.test(desk) && /Exec="\/home\/joni\/Spielwerk\/start-spielwerk.sh"/.test(desk) && /Icon=\/home\/joni\/Spielwerk\/app\/icon.png/.test(desk), 'Desktop-Eintrag mit Fenster-Klasse + PNG-Symbol')
  check(existsSync('app/icon.png') && readFileSync('app/icon.png').subarray(1, 4).toString() === 'PNG', 'App-Symbol app/icon.png vorhanden')
} finally { rmSync(tmp, { recursive: true, force: true }) }

// ---------- Echter Start im Xvfb gegen den lokalen Dienst ----------
const el = electronBin(ROOT)
const xvfb = spawnSync('bash', ['-c', 'command -v xvfb-run'], { encoding: 'utf8' }).stdout.trim()
if (!el) console.log('SKIP Echter App-Start: Electron-Programm fehlt (node_modules/electron/dist)')
else if (!process.env.DISPLAY && !xvfb) console.log('SKIP Echter App-Start: kein Bildschirm und kein xvfb-run')
else {
  const r = spawnSync(process.env.DISPLAY ? process.execPath : xvfb, process.env.DISPLAY ? ['tests/app-smoke.mjs'] : ['-a', '-s', '-screen 0 1600x1000x24', process.execPath, 'tests/app-smoke.mjs'], { stdio: 'inherit', timeout: 300000 })
  check(r.status === 0, 'Echter App-Start (tests/app-smoke.mjs)')
}
console.log(fail ? `${fail} FEHLER` : 'APP GRÜN'); process.exit(fail ? 1 : 0)
