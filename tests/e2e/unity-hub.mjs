// Unity-Spiele in der Hub-Oberfläche: Bibliothek, Bühne, Start, Regler, Checkliste, Chat, „Neues Spiel“ – mit nachgebautem Dienst (kein Unity nötig).
// Braucht dist/hub (npm run build).
import { createServer } from 'node:http'
import { readFileSync, existsSync } from 'node:fs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
import { zeige } from '../fixtures/bereiche.mjs'
const { chromium } = createRequire(import.meta.url)('playwright')
const TOKEN = 'test-schluessel', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.json': 'application/json', '.wasm': 'application/wasm' }
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

// ---------- Nachgebauter Dienst ----------
const spiel = (slug, o = {}) => ({ id: 'unity-' + slug, slug, title: slug, pitch: '', genre: '', tasten: [], bild: false, bildStand: 0, gebaut: false, veraltet: false, laeuft: false, fehler: null, regler: [], ...o })
const S = { bereit: true, grund: '', editorOffen: false, job: null, spiele: [
  spiel('motocross', { title: 'Motocross', pitch: 'Fahr die Strecke am Waldrand und lande jeden Sprung sauber.', genre: 'Motorrad', bild: true, bildStand: 7, gebaut: true, tasten: [['W A S D', 'fahren'], ['Leertaste', 'springen']],
    regler: [{ key: 'motorrad.tempo', group: 'Motorrad', label: 'Tempo', min: 5, max: 60, step: 1, unit: 'm/s', hint: 'Höchsttempo', wert: 28 }, { key: 'title', group: 'Welt', label: 'Staub', min: 0, max: 2, step: 0.1, wert: 1 }] }),
  spiel('haeuserkampf', { title: 'Häuserkampf', genre: 'Shooter' }),
] }
const rufe = [], strom = new Set()
let verlauf = []
const sende = ev => { for (const c of strom) c.write(`data: ${JSON.stringify(ev)}\n\n`) }
const melde = () => sende({ type: 'unity', ...S })
const srv = createServer(async (q, s) => {
  const u = new URL(q.url, 'http://x'), p = u.pathname
  const json = (v, c = 200) => { s.writeHead(c, { 'content-type': 'application/json' }); s.end(JSON.stringify(v)) }
  if (p.startsWith('/api/')) {
    if ((q.headers['x-spielwerk-token'] || u.searchParams.get('t')) !== TOKEN) return json({ error: 'Kein Zugriff' }, 403)
    if (p === '/api/events') {
      s.writeHead(200, { 'content-type': 'text/event-stream' }); strom.add(s); q.on('close', () => strom.delete(s))
      return s.write(`data: ${JSON.stringify({ type: 'hello', history: verlauf, busy: false, build: { ok: true }, watchOk: true, models: { opus: 'Opus' }, efforts: { high: 'Hoch' }, mode: 'normal', modeSaved: true, limits: {} })}\n\n`)
    }
    if (p === '/api/unity/bild') { s.writeHead(200, { 'content-type': 'image/jpeg' }); return s.end(readFileSync('src/hub/covers/dreckflug-mx.jpg')) }
    let b = ''; for await (const d of q) b += d
    if (q.method === 'POST') rufe.push([p, b ? JSON.parse(b) : {}])
    if (p === '/api/unity') return json(S)
    if (p === '/api/unity/start') { S.spiele.find(x => x.id === JSON.parse(b).game).laeuft = true; json({ ok: true, gestartet: true }); return melde() }
    if (p === '/api/unity/stop') { S.spiele[0].laeuft = false; json({ ok: true }); return melde() }
    if (p === '/api/unity/neu') { S.spiele.push(spiel('nachtlager', { title: JSON.parse(b).title })); return json({ slug: 'unity-nachtlager' }) }
    if (p === '/api/checkliste') return json({ checkliste: null, laeuft: false })
    if (p === '/api/forge') return json({ versions: [], current: null, tokens: 0 })
    if (p === '/api/status') return json({ branch: 'test', changes: 0 })
    return json({ ok: true })
  }
  const f = join('dist/hub', p === '/' ? 'index.html' : decodeURIComponent(p))
  if (!existsSync(f)) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' })
  s.end(f.endsWith('index.html') ? readFileSync(f, 'utf8').replace('<head>', `<head><meta name="spielwerk-token" content="${TOKEN}">`) : readFileSync(f))
}).listen(0, '127.0.0.1')
await new Promise(r => srv.once('listening', r))
const url = `http://127.0.0.1:${srv.address().port}/`
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
const ctx = await browser.newContext({ viewport: { width: 1440, height: 900 } })
const page = await ctx.newPage()
const fehler = []
page.on('pageerror', e => fehler.push(String(e.stack).slice(0, 300)))
const bereit = () => page.waitForFunction(() => window.__hub?.ready, null, { timeout: 120000 })
const warte = async (fn, ms = 5000) => { for (const t = Date.now(); Date.now() - t < ms;) { if (await fn()) return true; await page.waitForTimeout(60) } return false }
const text = s => page.textContent(s)

// ---------- Bibliothek ----------
await page.goto(url)
await page.waitForSelector('#swHome[open]')
const karten = await page.$$eval('#swHome .shelf button', l => l.map(b => ({ t: b.querySelector('b').textContent, k: b.querySelector('small').textContent, bild: b.querySelector('img')?.getAttribute('src') || '' })))
check(karten[0].t === 'Motocross' && karten[0].k === 'Unity · Motorrad' && karten[0].bild.includes('/api/unity/bild?game=unity-motocross'), `Bibliothek: Unity-Spiel zuerst, mit Bild und Kennzeichen (${JSON.stringify(karten[0])})`)
check(karten[1].k === 'Unity · Shooter' && !karten[1].bild && karten.filter(k => k.t === 'Häuserkampf').length === 2 && karten.length > 6, `Bibliothek: Unity ohne Bild, Browser-Spiele danach (${karten.length} Karten)`)
await page.waitForTimeout(400)
await page.locator('#swHome .shelf').scrollIntoViewIfNeeded(); await page.screenshot({ path: '/tmp/unity-ui-bibliothek.png' })

// ---------- Bühne ----------
await page.click('#swHome .shelf button:first-child')
await page.waitForSelector('#unityStage'); await bereit()
check(await text('#unityStage h1') === 'Motocross' && /Bereit/.test(await text('#unityStand')), 'Bühne: Titel und Stand')
const sichtbar = await page.evaluate(() => ['#c', '#startOv', '#gpuBanner', '.transport'].filter(x => document.querySelector(x).getClientRects().length))
check(!sichtbar.length, 'Bühne: keine WebGL-Fläche, kein GPU-Hinweis, keine Pause-Knöpfe' + (sichtbar.length ? ': ' + sichtbar : ''))
check(await page.evaluate(() => document.querySelector('#areas [data-area=aussehen]').offsetParent === null), '„Aussehen“ ist bei Unity-Spielen weg')
check(await warte(() => page.evaluate(() => { const i = document.getElementById('unityBild'); return !i.hidden && i.naturalWidth > 0 })), 'Vorschaubild geladen')
check(/danach neu gebaut/.test(await text('.m.welcome')) && await page.isHidden('.desk-open') && await page.isHidden('.forge-launch') && await page.evaluate(() => document.getElementById('technikBtn').hidden), 'Chat: Unity-Text, Bausteine/Versionen/Technik weg')
await zeige(page, 'tab-werte')
await page.waitForTimeout(300); await page.screenshot({ path: '/tmp/unity-ui-buehne.png' })

// ---------- Regler ----------
await page.fill('#tune [data-key="werte.motorrad.tempo"] .num', '35'); await page.keyboard.press('Enter')
check(await warte(() => rufe.some(([p, d]) => p === '/api/unity/werte' && d.game === 'unity-motocross' && d.werte['motorrad.tempo'] === 35 && Object.keys(d.werte).length === 1)), 'Regler: nur geänderte Werte gehen an den Dienst')
await page.click('#tuneClaude')
const entwurf = await page.inputValue('#chatIn')
check(entwurf.includes('unity/GameCreationHub/Assets/Spiele/motocross/werte.json') && entwurf.includes('- motorrad.tempo 28 → 35'), '„An Claude geben“ nennt werte.json: ' + entwurf.replace(/\n/g, ' | '))
await page.fill('#chatIn', '')

// ---------- Start, Stand per Ereignis ----------
rufe.length = 0
await page.click('#unityPlay')
check(await warte(async () => /eigenem Fenster/.test(await text('#unityStand')) && await text('#unityPlay') === 'Läuft'), 'Spielen: startet, Stand „läuft“')
check(rufe[0]?.[0] === '/api/unity/werte' && rufe[1]?.[0] === '/api/unity/start', 'Werte gehen vor dem Start raus')
await page.click('#unityStop'); check(await warte(() => page.isEnabled('#unityPlay')), 'Beenden: wieder startbar')
S.job = { game: 'unity-motocross', art: 'bauen', text: 'Wird gebaut', seit: Date.now() - 65000 }; melde()
check(await warte(async () => /Wird gebaut · 1:0\d/.test(await text('#unityStand'))) && await page.isDisabled('#unityPlay'), 'Bau läuft: Zeit zählt, Spielen gesperrt (' + await text('#unityStand') + ')')
S.job = null; S.spiele[0].fehler = 'Assets/Spiele/motocross/Fahrer.cs(12,5): error CS1002: ; expected'; melde()
check(await warte(async () => /CS1002/.test(await text('#unityStand'))) && await page.getAttribute('#unityStand', 'data-art') === 'fehler', 'Bau-Fehler steht auf der Bühne')
S.spiele[0].fehler = null; melde()
await warte(async () => /Bereit/.test(await text('#unityStand')))
sende({ type: 'msg', m: { role: 'done', ok: true, secs: 62, steps: 3, files: ['unity/GameCreationHub/Assets/Spiele/motocross/Fahrer.cs'], project: 'unity-motocross', mode: 'normal' } })
await page.waitForSelector('.m.done button'); rufe.length = 0
await page.click('.m.done button:has-text("Spielen")')
check(await warte(() => rufe.some(([p]) => p === '/api/unity/start')), 'Fertiger Auftrag: „Spielen“ startet das Spiel')
await page.click('#unityStop'); await warte(() => page.isEnabled('#unityPlay'))
// Claude ändert die Regler: die Seite holt sie sich
S.spiele[0].regler[0].wert = 30; melde()
check(await warte(() => page.evaluate(() => window.__hub?.ready && window.__hub.gameDef?.()?.werte?.motorrad?.tempo === 30).catch(() => false), 15000), 'Neuer Standard in werte.json: Regler neu geladen')

// ---------- Neues Spiel ----------
await page.waitForSelector('#unityStage'); await zeige(page, 'tab-werte'); await page.click('#newGame')
await page.waitForSelector('.studio [data-art=unity][aria-pressed=true]')
check(await page.isVisible('.studio .genres') && await page.isHidden('.studio .basis') && await page.isHidden('.studio [name=draft]') && await text('.studio [name=play]') === 'Anlegen', 'Neues Spiel: Unity ist Standard')
await page.click('.studio [data-art=browser]')
check(await page.isVisible('.studio .basis') && await page.isHidden('.studio .genres') && await text('.studio [name=play]') === 'Lokal starten', 'Neues Spiel: Browser bleibt wählbar')
await page.click('.studio [data-art=unity]'); await page.fill('.studio [name=title]', 'Nachtlager'); await page.fill('.studio [name=idea]', 'Schleichen im Wald bei Nacht'); await page.click('.studio [data-genre=abenteuer]')
await page.screenshot({ path: '/tmp/unity-ui-neu.png' })
rufe.length = 0
await page.click('.studio [name=develop]')
check(await warte(() => rufe.some(([p, d]) => p === '/api/chat' && d.project === 'unity-nachtlager' && d.typ === 'neu' && d.quality.develop && /Entwickle das Unity-Spiel „Nachtlager“/.test(d.text) && d.text.includes('Schleichen im Wald')), 20000), 'Mit Claude entwickeln: Spiel angelegt, Auftrag gesendet')
const neu = rufe.find(([p]) => p === '/api/unity/neu')?.[1]
check(neu?.genre === 'abenteuer' && neu.develop === true && neu.title === 'Nachtlager', 'Anlegen schickt Titel, Art und Idee')
check(/Noch nicht gebaut/.test(await text('#unityStand')) && /Noch keine Regler/.test(await text('#tune')), 'Neues Spiel: Stand „nicht gebaut“, ohne Regler')

// ---------- Unity nicht bereit ----------
S.bereit = false; S.grund = 'Der Unity-Editor wurde nicht gefunden.'; melde()
check(await warte(async () => /nicht gefunden/.test(await text('#unityStand'))) && await page.isDisabled('#unityPlay'), 'Ohne Unity: Grund auf der Bühne')
await page.click('#newGame'); await page.waitForSelector('.studio .art:not([hidden])')
check(await page.isDisabled('.studio [data-art=unity]') && await page.isVisible('.studio .basis') && /nicht gefunden/.test(await text('.studio .zeile')), 'Ohne Unity: Neues Spiel bietet Browser an')
await page.click('.studio header button')

// ---------- Schmales Fenster ----------
await page.setViewportSize({ width: 390, height: 780 }); await page.waitForTimeout(300)
check(await page.evaluate(() => { const b = document.getElementById('unityPlay').getBoundingClientRect(), s = document.getElementById('unityStage'); return b.right <= innerWidth && b.bottom <= innerHeight && s.scrollWidth <= s.clientWidth }), 'Handy-Breite: Bühne passt')
await page.setViewportSize({ width: 1440, height: 900 })

// ---------- Browser-Spiel und verschwundenes Unity-Spiel ----------
S.bereit = true; S.spiele = S.spiele.filter(s => s.slug === 'motocross')
await page.evaluate(() => { sessionStorage.setItem('sw-play', 'dreckflug-mx') }); await page.reload(); await bereit()
check(await page.evaluate(() => !document.getElementById('unityStage') && !!window.__hub.backend && document.querySelector('#areas [data-area=aussehen]').offsetParent !== null && document.querySelector('.transport').offsetParent !== null), 'Spiel weg: Hub startet das Standard-Spiel im Browser')
check(await page.evaluate(() => [...document.getElementById('games').options].some(o => o.textContent === 'Motocross · Unity')), 'Spiel-Auswahl nennt das Unity-Spiel')
check(!fehler.length, 'Keine Seitenfehler' + (fehler.length ? ': ' + fehler.join(' | ') : ''))

await browser.close(); srv.closeAllConnections(); srv.close()
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
