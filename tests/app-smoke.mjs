// Echter Start der Spielwerk-App (Electron) gegen den lokalen Dienst. Aufruf über tests/app.mjs (im Xvfb).
import { spawn } from 'node:child_process'
import { existsSync, rmSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { _electron } = require('playwright')
const { buildLaunch, electronBin, sandboxInfo } = require('../app/start.cjs')
const { sandboxDecision } = require('../app/policy.cjs')
const PORT = 5197, BASE = `http://127.0.0.1:${PORT}`, STATE = 'dist/test-app-state'
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const sleep = ms => new Promise(r => setTimeout(r, ms))
rmSync(STATE, { recursive: true, force: true })
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_SKIP_BUILD: existsSync('dist/hub/index.html') ? '1' : '' }, stdio: ['ignore', 'ignore', 'inherit'] })
for (let i = 0; i < 240; i++) { try { if ((await fetch(BASE + '/api/ping')).ok) break } catch { } await sleep(250) }
const bin = electronBin(resolve('.'))
const l = buildLaunch({ bin, env: { ...process.env, SPIELWERK_STATE: STATE }, sandbox: sandboxDecision(sandboxInfo(bin)), nvidia: false, port: PORT })
let app
try {
  app = await _electron.launch({ executablePath: l.bin, args: l.args, env: l.env, timeout: 60000 })
  const w = await app.firstWindow()
  // Die App startet mit der Bibliothek (wie bei Joni): Spiel starten wie per Klick
  await w.waitForFunction(() => document.querySelector('#swHome[open]') || window.__hub?.ready || window.__hub?.error, null, { timeout: 60000 })
  if (await w.isVisible('#swHome[open]')) await w.click('#swHome .play')
  // Auf „bereit“ ODER einen Fehler warten: ein kaputter Start meldet sich sofort mit Grund statt nach 150 s Zeitlimit
  await w.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 150000 }).catch(async e => { throw Error(e.message.split('\n')[0] + ' | ' + await w.evaluate(() => location.href + ' | ' + document.title + ' | ' + (document.body?.innerText || '').slice(0, 200)).catch(x => x.message)) })
  const startErr = await w.evaluate(() => window.__hub?.error)
  if (startErr) throw Error('Hub meldet Fehler: ' + String(startErr).slice(0, 300))
  check(await w.title() === 'Spielwerk' || /Spielwerk/.test(await w.title()), `Fenstertitel (${await w.title()})`)
  const s = await w.evaluate(() => ({ app: window.spielwerkApp?.app, mode: window.spielwerkApp?.gpuMode, req: typeof require, proc: typeof process, m: window.__hub.metrics(), perf: document.getElementById('perfState').textContent, url: location.href }))
  check(s.app === 'Spielwerk-App' && s.req === 'undefined' && s.proc === 'undefined', `Hub läuft in der App, ohne Node (${s.app}, GPU-Modus ${s.mode})`)
  check(/^Spielwerk-App/.test(s.m.laeuft) && /Spielwerk-App/.test(s.perf), `System zeigt „Spielwerk-App“ (${s.m.laeuft} | ${s.perf})`)
  const ui = await w.evaluate(() => ({ ready: typeof window.spielwerkApp.ready, set: typeof window.spielwerkApp.setGpuMode, btn: !document.getElementById('gpuMode').hidden && document.getElementById('gpuMode').textContent }))
  check(ui.ready === 'function' && ui.set === 'function' && ui.btn === 'Sicherer Grafik-Modus', `System-Reiter: Knopf „${ui.btn}“, Lebenszeichen vorhanden`)
  const st = await w.evaluate(() => window.spielwerkApp.gpuStatus())
  check(st && typeof st.status?.webgpu === 'string', `GPU-Status über die App (webgpu: ${st?.status?.webgpu}, webgl: ${st?.status?.webgl})`)
  const info = await app.evaluate(({ BrowserWindow }) => { const b = BrowserWindow.getAllWindows()[0]; return { menu: b.isMenuBarVisible(), n: BrowserWindow.getAllWindows().length } })
  check(!info.menu, 'Keine Menüleiste')
  // Fremde Links → System-Browser (hier abgefangen), nie im Fenster
  await app.evaluate(({ shell }) => { globalThis.__opened = []; shell.openExternal = async u => { globalThis.__opened.push(u) } })
  await w.evaluate(() => { window.open('https://sketchfab.com/3d-models/test-123', '_blank') })
  await w.evaluate(() => { const a = document.createElement('a'); a.href = 'https://sketchfab.com/settings/password'; a.target = '_blank'; a.rel = 'noopener noreferrer'; document.body.append(a); a.click(); a.remove() })
  await w.evaluate(() => { location.href = 'https://evil.example/' }).catch(() => { })
  await w.evaluate(() => { location.href = 'file:///etc/passwd' }).catch(() => { })
  await sleep(1500)
  const opened = await app.evaluate(() => globalThis.__opened)
  check(opened.includes('https://sketchfab.com/3d-models/test-123') && opened.includes('https://sketchfab.com/settings/password') && opened.includes('https://evil.example/'), `Fremde Links gehen an den System-Browser (${opened.join(" ")})`)
  check(!opened.some(u => u.startsWith('file:')), 'file:-Adressen werden nie geöffnet')
  const after = await app.evaluate(({ BrowserWindow }) => ({ n: BrowserWindow.getAllWindows().length, url: BrowserWindow.getAllWindows()[0].webContents.getURL() }))
  check(after.n === 1 && after.url.startsWith(`http://localhost:${PORT}/`), `Fenster bleibt auf dem Hub (${after.url})`)
  // Fenster-da-Zeichen für start.cjs; Lebenszeichen + Foto-Prüfung lösen keinen sicheren Modus aus
  check(existsSync(`${STATE}/app-ready`), 'App meldet „Fenster da“ (app-ready für start.cjs)')
  await sleep(2500)
  const still = await app.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows().length).catch(() => 0)
  check(still === 1 && !existsSync(`${STATE}/app-gpu.json`), 'Lebenszeichen + Fenster-Foto ok → kein sicherer Grafik-Modus')
  rmSync(`${STATE}/app-ready`, { force: true })
  // Zweiter Start: beendet sich sofort, das vorhandene Fenster bleibt
  const t0 = Date.now()
  const code = await new Promise(r => { const c = spawn(l.bin, l.args, { env: l.env, stdio: 'ignore' }); const t = setTimeout(() => { c.kill(); r('hängt') }, 20000); c.on('exit', x => { clearTimeout(t); r(x) }) })
  check(code === 0 && (await app.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows().length)) === 1, `Zweiter Start holt nur das Fenster nach vorn (Exit ${code}, ${Date.now() - t0} ms)`)
  await sleep(300)
  check(existsSync(`${STATE}/app-ready`), 'Zweiter Start: laufendes Fenster meldet „da“ (Startskript nimmt kein Chrome)')
  await app.evaluate(({ BrowserWindow }) => BrowserWindow.getAllWindows()[0].setBounds({ x: 40, y: 30, width: 1300, height: 820 }))
  await sleep(700)
  await app.close(); app = null
  let ws = null; try { ws = JSON.parse(readFileSync(`${STATE}/app-window.json`, 'utf8')) } catch { }
  check(ws && ws.width === 1300 && ws.height === 820, `Fenstergröße gemerkt (${ws && ws.width}×${ws && ws.height})`)
  check((await fetch(BASE + '/api/ping')).ok, 'Dienst läuft nach dem Schließen weiter')
} catch (e) { check(false, 'Ausnahme: ' + e.message) }
finally { if (app) await app.close().catch(() => { }); srv.kill(); rmSync(STATE, { recursive: true, force: true }) }
console.log(fail ? `${fail} FEHLER (App-Start)` : 'App-Start GRÜN'); process.exit(fail ? 1 : 0)
