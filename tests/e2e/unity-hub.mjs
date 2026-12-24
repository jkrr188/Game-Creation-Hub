// Hub-Oberfläche: Bibliothek, Bühne, Start, Regler, Suche, Bereiche, Chat, „Neues Spiel“ – mit nachgebautem Dienst (kein Unity nötig).
// Braucht dist/hub (npm run build).
import { createServer } from 'node:http'
import { readFileSync, existsSync } from 'node:fs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
import { zeige, BEREICHE } from '../fixtures/bereiche.mjs'
const { chromium } = createRequire(import.meta.url)('playwright')
const TOKEN = 'test-schluessel', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.json': 'application/json', '.wasm': 'application/wasm' }
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

// ---------- Nachgebauter Dienst ----------
const spiel = (slug, o = {}) => ({ id: 'unity-' + slug, slug, title: slug, pitch: '', genre: '', tasten: [], bild: false, bildStand: 0, gebaut: false, veraltet: false, laeuft: false, fehler: null, regler: [], ...o })
const S = { bereit: true, grund: '', editorOffen: false, job: null, spiele: [
  spiel('motocross', { title: 'Motocross', pitch: 'Fahr die Strecke am Waldrand und lande jeden Sprung sauber.', genre: 'Motorrad', bild: true, bildStand: 7, gebaut: true, tasten: [['W A S D', 'fahren'], ['Leertaste', 'springen']],
    regler: [{ key: 'motorrad.tempo', group: 'Motorrad', label: 'Tempo', min: 5, max: 60, step: 1, unit: 'm/s', hint: 'Höchsttempo', wert: 28 }, { key: 'title', group: 'Welt', label: 'Staub', min: 0, max: 2, step: 0.1, wert: 1 },
      { key: 'welt.regen', group: 'Welt', label: 'Regen', type: 'toggle', wert: false }, { key: 'welt.zeit', group: 'Welt', label: 'Tageszeit', type: 'choice', options: [['tag', 'Tag'], ['abend', 'Abend']], restart: true, search: 'sonne', wert: 'tag' }] }),
  spiel('haeuserkampf', { title: 'Häuserkampf', genre: 'Shooter' }),
] }
const rufe = [], strom = new Set()
let verlauf = [], ausfall = false, ohneSchluessel = false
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
    if (p === '/api/unity/bild') { s.writeHead(200, { 'content-type': 'image/jpeg' }); return s.end(readFileSync('unity/GameCreationHub/Assets/Spiele/motocross/vorschau.jpg')) }
    let b = ''; for await (const d of q) b += d
    if (q.method === 'POST') rufe.push([p, b ? JSON.parse(b) : {}])
    if (p === '/api/unity') return ausfall ? json({ error: 'kaputt' }, 500) : json(S)
    if (p === '/api/unity/start') { S.spiele.find(x => x.id === JSON.parse(b).game).laeuft = true; json({ ok: true, gestartet: true }); return melde() }
    if (p === '/api/unity/stop') { S.spiele[0].laeuft = false; json({ ok: true }); return melde() }
    if (p === '/api/unity/neu') { S.spiele.push(spiel('nachtlager', { title: JSON.parse(b).title })); return json({ slug: 'unity-nachtlager' }) }
    if (p === '/api/checkliste') return json({ checkliste: null, laeuft: false })
    if (p === '/api/status') return json({ branch: 'test', changes: 0 })
    return json({ ok: true })
  }
  const f = join('dist/hub', p === '/' ? 'index.html' : decodeURIComponent(p))
  if (!existsSync(f)) { s.writeHead(404); return s.end() }
  s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' })
  s.end(f.endsWith('index.html') && !ohneSchluessel ? readFileSync(f, 'utf8').replace('<head>', `<head><meta name="spielwerk-token" content="${TOKEN}">`) : readFileSync(f))
}).listen(0, '127.0.0.1')
await new Promise(r => srv.once('listening', r))
const url = `http://127.0.0.1:${srv.address().port}/`
const browser = await chromium.launch()
const ctx = await browser.newContext({ viewport: { width: 1440, height: 900 } })
const page = await ctx.newPage()
page.setDefaultTimeout(8000)
const fehler = []
page.on('pageerror', e => fehler.push(String(e.stack).slice(0, 300)))
const bereit = () => page.waitForFunction(() => window.__hub?.ready, null, { timeout: 120000 })
const warte = async (fn, ms = 5000) => { for (const t = Date.now(); Date.now() - t < ms;) { if (await fn()) return true; await page.waitForTimeout(60) } return false }
const text = s => page.textContent(s)

// ---------- Bibliothek ----------
await page.goto(url)
await page.waitForSelector('#swHome[open]'); await page.screenshot({ path: '/tmp/unity-ui-start.png' })
const karten = await page.$$eval('#swHome .shelf button', l => l.map(b => ({ t: b.querySelector('b').textContent, k: b.querySelector('small').textContent, bild: b.querySelector('img')?.getAttribute('src') || '' })))
check(karten[0].t === 'Motocross' && karten[0].k === 'Motorrad' && karten[0].bild.includes('/api/unity/bild?game=unity-motocross'), `Bibliothek: Spiel mit Bild und Art (${JSON.stringify(karten[0])})`)
check(karten.length === 2 && karten[1].k === 'Shooter' && !karten[1].bild, 'Bibliothek: nur die Unity-Spiele, auch ohne Bild')
check(await text('#swHome h1') === 'Motocross' && await page.$eval('#swHome .swHero', e => getComputedStyle(e).backgroundImage.includes('/api/unity/bild')), 'Bibliothek: Startbild mit dem aktuellen Spiel')
await page.waitForTimeout(400)
await page.locator('#swHome .shelf').scrollIntoViewIfNeeded(); await page.screenshot({ path: '/tmp/unity-ui-bibliothek.png' })

// ---------- Bühne ----------
await page.click('#swHome .shelf button:first-child')
await page.waitForSelector('#unityStage'); await bereit()
check(await text('#unityStage h1') === 'Motocross' && /Bereit/.test(await text('#unityStand')), 'Bühne: Titel und Stand')
check(await page.locator('canvas').count() === 0 && (await page.locator('#areas button span').allTextContents()).join() === 'Spielen,Bauen,Mehr', 'Bühne: keine Browser-Grafik, drei Bereiche')
check(await warte(() => page.evaluate(() => { const i = document.getElementById('unityBild'); return !i.hidden && i.naturalWidth > 0 })), 'Vorschaubild geladen')
check(/danach neu gebaut/.test(await text('.m.welcome')), 'Chat: Begrüßung')
await zeige(page, 'tab-werte')
await page.waitForTimeout(300); await page.screenshot({ path: '/tmp/unity-ui-buehne.png' })

// ---------- Regler ----------
await page.fill('#tune [data-key="werte.motorrad.tempo"] .num', '35'); await page.keyboard.press('Enter')
check(await warte(() => rufe.some(([p, d]) => p === '/api/unity/werte' && d.game === 'unity-motocross' && d.werte['motorrad.tempo'] === 35 && Object.keys(d.werte).length === 1)), 'Regler: nur geänderte Werte gehen an den Dienst')
await page.click('#tuneClaude')
const entwurf = await page.inputValue('#chatIn')
check(entwurf.includes('unity/GameCreationHub/Assets/Spiele/motocross/werte.json') && entwurf.includes('- motorrad.tempo 28 → 35'), '„An Claude geben“ nennt werte.json: ' + entwurf.replace(/\n/g, ' | '))
await page.fill('#chatIn', '')

// ---------- Werkstatt: Zahlenfeld, Voreinstellungen, A/B, Suche, Bereiche ----------
const F = '#tune [data-key="werte.motorrad.tempo"]', tempo = () => page.evaluate(() => window.__hub.gameDef().werte.motorrad.tempo)
await page.click('#tuneReset'); check(await tempo() === 28 && /Alles Standard/.test(await text('#tuneCount')), 'Alle zurücksetzen')
const box = await page.locator(F + ' .field').boundingBox()
await page.mouse.move(box.x + 30, box.y + 10); await page.mouse.down(); await page.mouse.move(box.x + 70, box.y + 10, { steps: 6 }); await page.mouse.up()
const gezogen = await tempo(); check(gezogen > 28 && /1 Wert geändert/.test(await text('#tuneCount')), `Ziehen am Feld erhöht den Wert (28 → ${gezogen})`)
await page.click(F + ' .num'); await page.keyboard.press('Control+a'); await page.keyboard.type('999'); await page.keyboard.press('Enter')
check(await tempo() === 60 && await page.inputValue(F + ' .num') === '60', 'Zu großer Wert wird begrenzt')
await page.keyboard.press('ArrowDown'); check(await tempo() === 59, 'Pfeiltaste: ein Schritt'); await page.keyboard.press('Escape')
await page.click('#tune [data-key="werte.welt.regen"] .switch'); await page.click('#tune [data-key="werte.welt.zeit"] .chip:has-text("Abend")')
check(await page.evaluate(() => { const w = window.__hub.gameDef().werte.welt; return w.regen === true && w.zeit === 'abend' }) && await text('#tune [data-key="werte.welt.zeit"] .tag') === 'Neustart', 'Schalter und Auswahl, Schild „Neustart“')
await page.click('#presetSave'); await page.fill('#presetName', 'Schnell'); await page.keyboard.press('Enter')
rufe.length = 0
await page.click('#abBtn'); check(await tempo() === 28 && await page.isVisible('#abBadge') && await page.isDisabled('#presetSel'), 'A/B: Standard läuft, Leiste gesperrt')
check(await warte(() => rufe.some(([p, d]) => p === '/api/unity/werte' && !Object.keys(d.werte).length)), 'A/B wirkt im laufenden Spiel')
await page.keyboard.press('v'); check(await tempo() === 59 && await page.isHidden('#abBadge'), 'Taste V: zurück auf deine Werte')
await page.selectOption('#presetSel', ''); check(await tempo() === 28, 'Standard laden')
await page.selectOption('#presetSel', 'p:Schnell'); check(await tempo() === 59, 'Eigene Voreinstellung laden')
await page.reload(); await page.waitForSelector('#swHome[open]'); await page.click('#swHome .play'); await bereit()
check(await tempo() === 59, 'Werte bleiben nach Neuladen'); await zeige(page, 'tab-werte')
await page.click('#presetDel'); await page.click('#tuneReset')
await page.keyboard.press('/'); await page.keyboard.type('sonne')
check(await page.isVisible('#tune [data-key="werte.welt.zeit"]') && await page.isHidden(F) && /passt zu/.test(await text('#tune [data-key="werte.welt.zeit"]')), 'Suche findet über Stichworte')
await page.fill('#setSearch', 'springen'); check(await page.getAttribute('#tab-tasten', 'aria-selected') === 'true' && await page.isVisible('#keymap .krow:has-text("springen")'), 'Suche springt zur Taste in „Spielen“')
await page.fill('#setSearch', 'tokenbudget'); check(await page.isVisible('#settingsBtn'), 'Suche „tokenbudget“ findet die Einstellungen')
await page.keyboard.press('Escape')
const gesehen = []
for (const [b, tabs] of Object.entries(BEREICHE)) for (const id of tabs) { await zeige(page, id); if (await page.locator('#side [role=tabpanel]:visible').count() === 1 && await page.isVisible('#' + id.replace('tab-', 'pv-')) && await page.evaluate(() => document.body.dataset.area) === b) gesehen.push(id) }
check(gesehen.length === await page.locator('#side [role=tab]').count(), `Jeder Reiter in genau einem Bereich (${gesehen})`)
await zeige(page, 'tab-system'); await page.click('#settingsBtn')
await page.fill('.swStorage [name=profile]', 'Ruhige Kamera'); await page.fill('.swStorage [name=budget]', '90000'); await page.click('.swStorage form button'); await page.screenshot({ path: '/tmp/unity-ui-einstellungen.png' }); await page.emulateMedia({ colorScheme: 'light' }); await page.screenshot({ path: '/tmp/unity-ui-einstellungen-hell.png' }); await page.emulateMedia({ colorScheme: 'dark' }); await page.click('.swStorage > button')
await page.click('#areas [data-area=bauen]'); await page.fill('#chatIn', 'Mach es schöner'); await page.selectOption('#chatFragen', '0'); rufe.length = 0; await page.click('#chatSend')
check(await warte(() => rufe.some(([p, d]) => p === '/api/chat' && d.context.includes('Ruhige Kamera') && d.quality.budget === 90000)), 'Einstellungen gehen mit dem Auftrag an Claude')
await page.click('#panelBtn'); check(await page.isHidden('#side'), 'Werkstatt einklappen'); await page.click('#areas [data-area=bauen]'); check(await page.isVisible('#side'), 'Bereich holt sie zurück')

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
await page.waitForSelector('.studio [name=play]:enabled')
check(await page.isVisible('.studio .genres') && await page.locator('.studio .basis, .studio [data-art], .studio [name=draft]').count() === 0 && await page.isDisabled('.studio [name=develop]') && await text('.studio [name=play]') === 'Anlegen', 'Neues Spiel: nur Unity')
await page.fill('.studio [name=title]', 'Nachtlager'); await page.fill('.studio [name=idea]', 'Schleichen im Wald bei Nacht'); await page.click('.studio [data-genre=abenteuer]')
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
await page.click('#newGame'); await warte(async () => /geht gerade nicht/.test(await text('.studio .zeile')))
check(await page.isDisabled('.studio [name=play]') && await page.isDisabled('.studio [name=develop]') && /nicht gefunden/.test(await text('.studio .zeile')), 'Ohne Unity: Neues Spiel nennt den Grund')
await page.click('.studio header button')

// ---------- Schmales Fenster ----------
await page.setViewportSize({ width: 390, height: 780 }); await page.waitForTimeout(300)
check(await page.evaluate(() => { const b = document.getElementById('unityPlay').getBoundingClientRect(), s = document.getElementById('unityStage'); return b.right <= innerWidth && b.bottom <= innerHeight && s.scrollWidth <= s.clientWidth }), 'Handy-Breite: Bühne passt')
await page.screenshot({ path: '/tmp/unity-ui-handy.png' })
await page.setViewportSize({ width: 1440, height: 900 })

// ---------- Verschwundenes Spiel, leerer Hub, kein Dienst ----------
S.bereit = true; S.spiele = S.spiele.filter(s => s.slug === 'motocross')
await page.evaluate(() => { sessionStorage.setItem('sw-play', 'unity-motocross') }); await page.reload(); await bereit()
check(await text('#unityStage h1') === 'Motocross' && await page.locator('#games option').count() === 1, 'Gewähltes Spiel weg: Hub öffnet ein anderes')
const alle = S.spiele; S.spiele = []
await page.reload(); await page.waitForSelector('#leer:not([hidden])'); await bereit()
await page.screenshot({ path: '/tmp/unity-ui-leer.png' }); await page.click('#leerKnopf')
check(await page.waitForSelector('.studio[open]').then(() => true, () => false) && await page.isHidden('#side'), 'Ohne Spiele: „Neues Spiel“ geht trotzdem')
S.spiele = alle; ausfall = true
await page.reload(); await page.waitForSelector('#leer:not([hidden])')
check(/antwortet nicht/.test(await text('#leerTitel')), 'Dienst stumm: verständliche Meldung')
ausfall = false; check(await page.waitForSelector('#swHome[open]', { timeout: 8000 }).then(() => true, () => false), 'Dienst wieder da: Hub macht von selbst weiter')
ohneSchluessel = true; await page.reload(); await page.waitForSelector('#leer:not([hidden])')
check(/Nur auf deinem Rechner/.test(await text('#leerTitel')), 'Ohne Dienst geöffnet: Hinweis statt leerer Seite'); ohneSchluessel = false
check(!fehler.length, 'Keine Seitenfehler' + (fehler.length ? ': ' + fehler.join(' | ') : ''))

await browser.close(); srv.closeAllConnections(); srv.close()
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
