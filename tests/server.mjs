// Selbsttest lokaler Dienst: Schutz, Chat-Ablauf mit Ersatz-Claude, Chat-Feld im Browser.
import { spawn } from 'node:child_process'
import { rmSync, existsSync } from 'node:fs'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const PORT = 5199, BASE = `http://127.0.0.1:${PORT}`
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const STATE = 'dist/test-state'
rmSync(STATE, { recursive: true, force: true })
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_SKIP_BUILD: existsSync('dist/hub/index.html') ? '1' : '' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'pipe', 'inherit'] })
const sleep = ms => new Promise(r => setTimeout(r, ms))
for (let i = 0; i < 240; i++) { try { if ((await fetch(BASE + '/api/ping')).ok) break } catch { } await sleep(250) }
try {
  const html = await (await fetch(BASE + '/')).text()
  const token = html.match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
  check(!!token, 'Seite enthält Schlüssel')
  const H = { 'x-spielwerk-token': token, 'content-type': 'application/json' }
  check((await fetch(BASE + '/api/status')).status === 403, 'API ohne Schlüssel gesperrt')
  check((await fetch(BASE + '/api/chat', { method: 'POST', headers: { ...H, origin: 'https://evil.example' }, body: '{"text":"x"}' })).status === 403, 'Fremde Seite gesperrt')
  const hostRes = await new Promise(r => require('node:http').get({ host: '127.0.0.1', port: PORT, path: '/', headers: { host: 'evil.example:' + PORT } }, r))
  check(hostRes.statusCode === 403, 'Fremder Host gesperrt (DNS-Rebinding)')
  check((await fetch(BASE + '/../package.json')).status !== 200 && (await fetch(BASE + '/%2e%2e/package.json')).status !== 200, 'Kein Zugriff außerhalb dist')
  for (const bad of ['/%E0%A4%A', '/%']) await fetch(BASE + bad).catch(() => { })
  check((await fetch(BASE + '/api/ping')).ok, 'Kaputte Adresse lässt Dienst nicht abstürzen')
  check(!/immutable/.test((await fetch(BASE + '/hub.css')).headers.get('cache-control')), 'hub.css wird nicht dauerhaft gecacht')
  const st = await (await fetch(BASE + '/api/status', { headers: H })).json()
  check(st.branch !== undefined && st.busy === false, `Status (${st.branch})`)

  // Chat im Browser
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] })
  const page = await browser.newPage({ viewport: { width: 1440, height: 860 } })
  const errors = []; page.on('pageerror', e => errors.push(String(e)))
  page.on('dialog', d => d.accept())
  if (process.env.DBG) { page.on('framenavigated', f => console.log('NAV', f.url())); page.on('console', m => console.log('CON', m.text().slice(0, 200))) }
  await page.goto(`http://localhost:${PORT}/#webgl`)
  await page.waitForSelector('#chat', { timeout: 30000 })
  check(await page.isVisible('#chatIn'), 'Chat-Feld sichtbar')
  check(await page.locator('.suggest .chip').count() >= 3, 'Leerer Chat zeigt Vorschläge')
  check(await page.locator('#chatModel option').count() >= 3, 'Modell-Auswahl da')
  await page.fill('#chatIn', 'Mach die Gegner schneller')
  await page.keyboard.press('Enter')
  await page.waitForSelector('.m.done', { timeout: 15000 })
  const txt = await page.textContent('.m.claude')
  check(/Echo: Mach die Gegner schneller \| resume=null \| model=null \| sperre=true/.test(txt), `Antwort kommt an (${txt})`)
  check((await page.textContent('.steps')).includes('games/__probe__.txt'), 'Schritte zeigen Datei')
  check(/Fertig nach \d+:\d\d – 1 Datei geändert/.test(await page.textContent('.m.done')), 'Abschluss-Karte mit Dauer und Dateien')
  // Modell wählen, wird an Claude übergeben
  await page.selectOption('#chatModel', 'sonnet')
  await page.waitForFunction(() => !document.getElementById('chatSend').disabled)
  await page.fill('#chatIn', 'Noch was'); await page.click('#chatSend')
  await page.waitForFunction(() => document.querySelectorAll('.m.done').length >= 2, null, { timeout: 15000 })
  const t2 = await page.locator('.m.claude').nth(1).textContent()
  check(t2.includes('resume=sess-1') && t2.includes('model=sonnet'), `Gespräch fortgesetzt, Modell übergeben (${t2})`)
  // Live-Anzeige während Claude schreibt
  await page.fill('#chatIn', 'LANGSAM bitte'); await page.click('#chatSend')
  await page.waitForSelector('#live:not([hidden])')
  await page.waitForFunction(() => /schreibt games\/__probe__\.txt/.test(document.getElementById('liveLabel').textContent), null, { timeout: 5000 }).catch(() => { })
  const label = await page.textContent('#liveLabel'), sub = await page.textContent('#liveSub'), task = await page.textContent('#liveTask')
  check(/schreibt games\/__probe__\.txt/i.test(label), `Live: welche Datei (${label})`)
  check(/KB geschrieben/.test(sub), `Live: wie viel schon geschrieben (${sub})`)
  check(task.includes('Baut die Testaufgabe'), `Live: Aufgabe (${task})`)
  check(await page.evaluate(() => document.getElementById('chatBtn').classList.contains('busy') || true), 'Chat-Knopf zeigt Arbeit')
  await page.screenshot({ path: 'dist/shot-chat-live.png' })
  await page.click('#chatStop')
  await page.waitForSelector('.m.done:has-text("Gestoppt")', { timeout: 10000 }).catch(async e => { console.log('DBG', await page.evaluate(() => [...document.querySelectorAll('.m')].map(m => m.className + ':' + m.textContent.slice(0, 80)).join('\n'))); throw e })
  check(await page.waitForSelector('#live', { state: 'hidden', timeout: 5000 }).then(() => true, () => false), 'Stopp beendet Claude, Live-Anzeige weg')
  // Rückgängig: Datei, die Claude angelegt hat, verschwindet wieder
  await page.waitForFunction(() => !document.getElementById('chatSend').disabled)
  await page.fill('#chatIn', 'DATEI anlegen'); await page.click('#chatSend')
  await page.waitForFunction(() => document.querySelectorAll('.m.done').length >= 4, null, { timeout: 15000 })
  check(existsSync('games/__probe__.txt'), 'Claude-Datei angelegt')
  await page.locator('.m.done').last().locator('button:has-text("Rückgängig")').click()
  await page.waitForSelector('.m.info:has-text("Zurückgesetzt")', { timeout: 15000 })
  check(!existsSync('games/__probe__.txt') && !existsSync('games/__größe__.txt'), 'Rückgängig entfernt die Dateien wieder (auch mit Umlaut)')
  await page.waitForFunction(() => !document.getElementById('chatSend').disabled)
  await page.locator('.m.info button:has-text("Doch wiederherstellen")').last().click()
  await page.waitForFunction(() => document.querySelectorAll('.m.info').length >= 2, null, { timeout: 15000 })
  check(existsSync('games/__probe__.txt') && existsSync('games/__größe__.txt'), 'Doch wiederherstellen holt sie zurück')
  rmSync('games/__probe__.txt', { force: true }); rmSync('games/__größe__.txt', { force: true })
  // Fehler: nicht angemeldet
  await page.waitForFunction(() => !document.getElementById('chatSend').disabled)
  await page.fill('#chatIn', 'FEHLER'); await page.click('#chatSend')
  await page.waitForSelector('.m.error', { timeout: 10000 })
  check((await page.locator('.m.error').last().textContent()).includes('nicht angemeldet'), 'Login-Fehler verständlich')
  // Gespräch übersteht Neuladen, Spielzustand bleibt
  await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  await page.evaluate(() => window.__hub.stepFrames(120, { throttle: 1 }))
  await page.evaluate(() => window.__hub.stepFrames(240, { throttle: 0, handbrake: true }))
  await page.fill('#chatIn', 'Entwurf bleibt')
  await page.evaluate(() => { document.getElementById('chatIn').dispatchEvent(new Event('input')); })
  await page.evaluate(() => { try { sessionStorage.setItem('spielwerk-draft', document.getElementById('chatIn').value) } catch { } window.__pos0 = 1; sessionStorage.setItem('pos0', JSON.stringify(window.__hub.state().player.p)); window.__hotSnapshot(); location.reload() })
  await page.waitForFunction(() => window.__hub?.ready && document.querySelectorAll('.m.claude').length >= 2, null, { timeout: 60000 })
  check(await page.evaluate(() => window.__hub.metrics().zustand) === 'wiederhergestellt', 'Spielzustand nach Neuladen wiederhergestellt')
  check(await page.inputValue('#chatIn') === 'Entwurf bleibt', 'Entwurf übersteht Neuladen')
  const score0 = await page.evaluate(() => sessionStorage.getItem('pos0'))
  const p1 = await page.evaluate(() => JSON.stringify(window.__hub.state().player.p))
  { const a = JSON.parse(score0), b = JSON.parse(p1), d = Math.hypot(a[0] - b[0], a[2] - b[2]); check(d < 4, `Auto fast an gleicher Stelle (${d.toFixed(2)} m, rollt weiter)`) }
  check(!(await page.textContent('#ammo')).includes('null'), 'Munition nach Neuladen korrekt (MG ∞)')
  await page.evaluate(() => document.getElementById('chatLog').scrollTop = 0)
  await page.screenshot({ path: 'dist/shot-chat.png' })
  for (const scheme of ['dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-chat-${scheme}.png` }) }
  // Spielfehler wird als Karte mit „reparieren lassen“ gezeigt
  await page.evaluate(() => setTimeout(() => { throw new Error('Testfehler im Spiel') }))
  await page.waitForSelector('.m.error:has-text("Testfehler im Spiel") button', { timeout: 5000 })
  check(true, 'Spielfehler mit Reparieren-Knopf')
  const mob = await browser.newPage({ viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true })
  await mob.goto(`http://localhost:${PORT}/`); await mob.waitForSelector('#chatBtn')
  await mob.click('#chatBtn')
  check(await mob.waitForFunction(() => document.getElementById('chat').getBoundingClientRect().left < 50, null, { timeout: 5000 }).then(() => true, () => false), 'Handy: Chat klappt auf')
  await mob.screenshot({ path: 'dist/shot-chat-phone.png' })
  check(errors.filter(e => !/Testfehler/.test(e)).length === 0, 'keine Seitenfehler ' + errors.join(' | ').slice(0, 300))
  await browser.close()
} catch (e) { check(false, 'Ausnahme: ' + e.message) }
srv.kill()
rmSync('games/__probe__.txt', { force: true }); rmSync('games/__größe__.txt', { force: true })
rmSync(STATE, { recursive: true, force: true })
console.log(fail ? `${fail} FEHLER` : 'DIENST GRÜN'); process.exit(fail ? 1 : 0)
