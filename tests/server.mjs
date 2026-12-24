// Selbsttest lokaler Dienst: Schutz, Chat-Ablauf mit Ersatz-Claude, Chat-Feld im Browser.
import { spawn } from 'node:child_process'
import { rmSync, mkdirSync, existsSync, readFileSync, writeFileSync, statSync, readdirSync } from 'node:fs'
import { startAssetFixture, SF_TOKEN, UID } from './fixtures/asset-server.mjs'
import { createRequire } from 'node:module'
import { zeige } from './fixtures/bereiche.mjs'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const PORT = 5199, BASE = `http://127.0.0.1:${PORT}`
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const STATE = 'dist/test-state'
rmSync(STATE, { recursive: true, force: true })
const fx = await startAssetFixture()
// Was der Test anlegt, wird am Ende wieder entfernt
const CREDITS0 = readFileSync('CREDITS.md', 'utf8'), ASSETS = 'games/schrott-derby/assets', assetsBefore = existsSync(ASSETS) ? readdirSync(ASSETS) : null
function cleanAssets() {
  writeFileSync('CREDITS.md', CREDITS0)
  if (!existsSync(ASSETS)) return
  if (!assetsBefore) rmSync(ASSETS, { recursive: true, force: true })
  else for (const f of readdirSync(ASSETS)) if (!assetsBefore.includes(f)) rmSync(`${ASSETS}/${f}`, { recursive: true, force: true })
}
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, ...fx.env, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, SPIELWERK_LAEUFE: STATE + '/laeufe', CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_PRUEFUNG: 'attrappe', SPIELWERK_SKIP_BUILD: existsSync('dist/hub/index.html') ? '1' : '' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'pipe', 'inherit'] })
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

  // ---------- Modelle suchen + herunterladen (gegen Ersatz-Sketchfab/Poly-Haven) ----------
  const api = (path, data, method) => fetch(BASE + path, { method: method || (data ? 'POST' : 'GET'), headers: H, body: data ? JSON.stringify(data) : undefined })
  check((await (await api('/api/assets/status')).json()).sketchfabToken === false, 'Modelle: noch kein Sketchfab-Token')
  check((await fetch(BASE + '/api/assets/status')).status === 403, 'Modelle: API ohne Schlüssel gesperrt')
  const sr = await (await api('/api/assets/search', { q: 'motocross', game: 'schrott-derby' })).json()
  check(sr.ai === true && sr.queries.join() === 'dirt bike,motocross helmet,enduro', `KI macht Suchwörter (bereinigt, ohne Doppelte): ${sr.queries}`)
  check(/Schrott-Derby/.test(sr.note), `KI bekommt das Spiel als Zusammenhang (${sr.note})`)
  const ids = sr.results.map(r => r.id)
  check(ids.includes(UID.cc0) && ids.includes(UID.by) && ids.includes('dirt_bike_test'), `Treffer aus Sketchfab und Poly Haven (${sr.results.length})`)
  check(!ids.includes(UID.nc) && !ids.includes(UID.sa), 'Nicht freie Lizenzen (by-nc, by-sa) fliegen raus')
  check(new Set(sr.results.map(r => r.source + r.id)).size === sr.results.length, 'Keine doppelten Treffer')
  const bike = sr.results.find(r => r.id === UID.cc0), helm = sr.results.find(r => r.id === UID.by)
  check(bike.license === 'CC0' && helm.license === 'CC-BY 4.0' && bike.faces === 12400 && /-480\.png$/.test(bike.thumb), 'Lizenz, Dreiecke und passendes Vorschaubild gelesen')
  check(sr.providers.every(p => p.ok), 'Beide Quellen erreichbar')
  const sr2 = await (await api('/api/assets/search', { q: 'KAPUTT', game: 'schrott-derby' })).json()
  check(sr2.ai === false && sr2.queries[0] === 'KAPUTT' && /unbrauchbar/.test(sr2.note), `KI-Fehler: sucht direkt nach dem Wort (${sr2.note})`)
  check((await api('/api/assets/search', { q: '  ', game: 'schrott-derby' })).status === 400, 'Leere Suche abgelehnt')
  // Vorschaubilder nur über den Dienst und nur von erlaubten Servern
  const th = await fetch(`${BASE}/api/assets/thumb?t=${token}&u=${encodeURIComponent(bike.thumb)}`)
  check(th.status === 200 && th.headers.get('content-type') === 'image/png', 'Vorschaubild über den Dienst')
  for (const bad of ['https://evil.example/x.png', `http://127.0.0.1:${PORT}/api/ping`, 'file:///etc/passwd', 'http://media.sketchfab.com/x.png'])
    check((await fetch(`${BASE}/api/assets/thumb?t=${token}&u=${encodeURIComponent(bad)}`)).status === 403, `Bild von fremdem Server abgelehnt (${bad})`)
  check((await fetch(`${BASE}/api/assets/thumb?t=${token}&u=${encodeURIComponent(fx.base + '/media/seite.html')}`)).status === 415, 'Nur echte Bilder werden durchgereicht')
  check((await fetch(`${BASE}/api/assets/thumb?u=${encodeURIComponent(bike.thumb)}`)).status === 403, 'Vorschaubild ohne Schlüssel gesperrt')
  // Sketchfab-Token: wird gespeichert, aber nie zurückgegeben
  const noTok = await api('/api/assets/import', { source: 'sketchfab', id: UID.cc0, game: 'schrott-derby', name: 'x' })
  check(noTok.status === 401 && (await noTok.json()).needToken === true, 'Sketchfab ohne Token: freundlich abgelehnt')
  check((await api('/api/assets/token', { token: 'kurz' })).status === 400, 'Unsinniger Token abgelehnt')
  const tr = await api('/api/assets/token', { token: SF_TOKEN }), trText = await tr.text()
  check(tr.ok && !trText.includes(SF_TOKEN) && JSON.parse(trText).sketchfabToken === true, 'Token gespeichert, Antwort ohne Token')
  const stText = await (await api('/api/assets/status')).text()
  check(!stText.includes(SF_TOKEN) && JSON.parse(stText).sketchfabToken === true, 'Status verrät den Token nicht')
  check((statSync(`${STATE}/sketchfab-token`).mode & 0o777) === 0o600, 'Token-Datei nur für dich lesbar (600)')
  // Pfad-Tricks
  for (const [b, why] of [[{ source: 'polyhaven', id: 'dirt_bike_test', game: '../tools' }, 'Spiel ../tools'], [{ source: 'polyhaven', id: 'dirt_bike_test', game: 'schrott-derby/../..' }, 'Spiel mit ..'], [{ source: 'polyhaven', id: '../../etc', game: 'schrott-derby' }, 'ID mit ..'], [{ source: 'file', id: 'x', game: 'schrott-derby' }, 'fremde Quelle'], [{ source: 'sketchfab', id: UID.cc0 + '/../x', game: 'schrott-derby' }, 'Sketchfab-ID mit ..']])
    check((await api('/api/assets/import', { name: 'x', ...b })).status === 400, `Abgelehnt: ${why}`)
  const evil = await api('/api/assets/import', { source: 'polyhaven', id: 'evil_asset', game: 'schrott-derby', name: '../../böse' })
  check(evil.status === 422 && !existsSync('games/schrott-derby/evil.txt') && !existsSync(`${ASSETS}/evil.txt`), 'Poly Haven mit ../-Dateipfad abgelehnt, nichts geschrieben')
  check((await api('/api/assets/import', { source: 'sketchfab', id: UID.nc, game: 'schrott-derby', name: 'x' })).status === 403, 'Sketchfab: Lizenz wird vor dem Download nochmal geprüft')
  const ng = await api('/api/assets/import', { source: 'sketchfab', id: UID.noglb, game: 'schrott-derby', name: 'x' })
  check(ng.status === 422 && /keine GLB/.test((await ng.json()).error), 'Ohne GLB: klare Meldung')
  const rd = await api('/api/assets/import', { source: 'polyhaven', id: 'redirect_asset', game: 'schrott-derby', name: 'x' })
  check(rd.status === 502 && /Umleitung/.test((await rd.json()).error), 'Download-Umleitung auf fremden Server abgelehnt')
  const br = await api('/api/assets/import', { source: 'polyhaven', id: 'broken_asset', game: 'schrott-derby', name: 'x' })
  check(br.status === 422 && /kein gültiges Modell/.test((await br.json()).error), 'Kaputte Modelldatei: klare Meldung statt Absturz')
  // Echte Downloads
  const im = await (await api('/api/assets/import', { source: 'sketchfab', id: UID.cc0, game: 'schrott-derby', name: 'egal' })).json()
  check(im.path === 'games/schrott-derby/assets/dirt-bike-enduro-450/model.glb' && readFileSync(im.path).subarray(0, 4).toString() === 'glTF', `Sketchfab-GLB gespeichert (${im.path || im.error})`)
  const cr = readFileSync('CREDITS.md', 'utf8')
  check(cr.includes('- Dirt Bike Enduro 450 von Moto Lena (CC0, https://sketchfab.com/3d-models/test-' + UID.cc0 + ') → games/schrott-derby/assets/dirt-bike-enduro-450/'), 'CREDITS-Zeile ergänzt')
  const im2 = await (await api('/api/assets/import', { source: 'sketchfab', id: UID.cc0, game: 'schrott-derby', name: 'egal' })).json()
  check(im2.path === im.path && readFileSync('CREDITS.md', 'utf8').split('dirt-bike-enduro-450/').length === 2, 'Gleiches Modell nochmal: gleicher Ordner, keine doppelte Zeile')
  const ph = await (await api('/api/assets/import', { source: 'polyhaven', id: 'dirt_bike_test', game: 'schrott-derby', name: 'x' })).json()
  check(ph.path === 'games/schrott-derby/assets/dirt-bike-test/model.gltf' && existsSync(`${ASSETS}/dirt-bike-test/dirt_bike_test.bin`) && existsSync(`${ASSETS}/dirt-bike-test/textures/dirt_bike_test_diff.png`), `Poly-Haven-glTF mit allen Teilen gespeichert (${ph.path || ph.error})`)
  check(/Dirt Bike Test von Test Autorin \(CC0, https:\/\/polyhaven\.com\/a\/dirt_bike_test\)/.test(readFileSync('CREDITS.md', 'utf8')), 'CREDITS-Zeile für Poly Haven')
  check(!readdirSync(ASSETS).some(f => f.startsWith('.')), 'Keine halbfertigen Download-Ordner übrig')
  // ---------- Kategorien: Strecken & Orte, Böden (Poly Haven + ambientCG), Himmel (HDRI) ----------
  const sg = await (await api('/api/assets/search', { q: 'asphalt', game: 'schrott-derby', category: 'ground' })).json()
  check(sg.category === 'ground' && sg.kind === 'ground' && /\[ground\]/.test(sg.note) && sg.queries.join() === 'asphalt,gravel road', `Kategorie geht an die KI (${sg.note} · ${sg.queries})`)
  check(sg.providers.map(p => p.id).join() === 'polyhaven,ambientcg' && sg.providers.every(p => p.ok), `Böden: Poly Haven + ambientCG (${JSON.stringify(sg.providers)})`)
  const gids = sg.results.map(r => r.source + ':' + r.id)
  check(gids.includes('polyhaven:asphalt_test') && gids.includes('ambientcg:Asphalt099') && !gids.some(x => /Kaputt|Hdri001/.test(x)) && sg.results.every(r => r.kind === 'ground' && r.license === 'CC0'), `Boden-Treffer, ungültige/HDRI-Einträge raus (${gids})`)
  const acgCard = sg.results.find(r => r.id === 'Asphalt099')
  const acgTh = await fetch(`${BASE}/api/assets/thumb?t=${token}&u=${encodeURIComponent(acgCard.thumb)}`)
  check(acgTh.status === 200 && acgCard.size > 0 && acgCard.url === 'https://ambientcg.com/a/Asphalt099', 'ambientCG: Vorschaubild über den Dienst, Größe, Link')
  check((await fetch(`${BASE}/api/assets/thumb?t=${token}&u=${encodeURIComponent('https://acg-media.struffelproductions.com.evil.example/x.png')}`)).status === 403, 'Ähnlich klingender Bild-Server abgelehnt')
  const ssk = await (await api('/api/assets/search', { q: 'sonnenuntergang', game: 'schrott-derby', category: 'sky' })).json()
  check(ssk.providers.map(p => p.id).join() === 'polyhaven' && ssk.results.some(r => r.id === 'sunset_test' && r.kind === 'sky'), `Himmel: Poly-Haven-HDRIs (${ssk.results.map(r => r.id)})`)
  fx.log.length = 0
  const spl = await (await api('/api/assets/search', { q: 'drift', game: 'schrott-derby', category: 'places' })).json()
  check(spl.queries[0] === 'drift parking lot' && spl.results.length && spl.results.every(r => r.kind === 'world'), `Strecken & Orte: KI-Suchwörter + Art „world“ (${spl.queries})`)
  check(fx.log.some(l => /categories=places-travel/.test(l)) && fx.log.some(l => /categories=architecture/.test(l)), 'Sketchfab-Kategorie-Filter wird mitgeschickt')
  const sbad = await (await api('/api/assets/search', { q: 'x', game: 'schrott-derby', category: '../böse' })).json()
  check(sbad.category === 'all', 'Unbekannte Kategorie → Alles')
  // Herunterladen: Boden von Poly Haven (einzelne JPGs) und ambientCG (ZIP), Himmel (HDR), Ort (Modell als „world“)
  const tg = await (await api('/api/assets/import', { source: 'polyhaven', id: 'asphalt_test', kind: 'ground', game: 'schrott-derby', name: 'x' })).json()
  const tgDir = `${ASSETS}/asphalt-test`
  check(tg.file === 'assets/asphalt-test/' && ['color', 'normal', 'rough', 'ao'].every(k => existsSync(`${tgDir}/${k}.jpg`) && readFileSync(`${tgDir}/${k}.jpg`)[0] === 0xff), `Poly-Haven-Boden: color/normal/rough/ao.jpg (${tg.file || tg.error})`)
  const tgH = JSON.parse(readFileSync(`${tgDir}/herkunft.json`, 'utf8'))
  check(tgH.kind === 'ground' && tgH.maps.join() === 'color,normal,rough,ao' && tgH.license === 'CC0', 'herkunft.json mit Art und Bildern')
  const ag = await (await api('/api/assets/import', { source: 'ambientcg', id: 'Asphalt099', kind: 'ground', game: 'schrott-derby', name: 'x' })).json()
  const agDir = `${ASSETS}/asphalt-099`
  check(ag.file === 'assets/asphalt-099/' && ['color', 'normal', 'rough', 'ao'].every(k => existsSync(`${agDir}/${k}.jpg`)) && readdirSync(agDir).length === 5, `ambientCG-ZIP: nur die 4 Bilder entpackt (${readdirSync(agDir)})`)
  const evz = await api('/api/assets/import', { source: 'ambientcg', id: 'EvilZip001', kind: 'ground', game: 'schrott-derby', name: 'x' })
  check(evz.status === 422 && /ungültige Dateipfade/.test((await evz.json()).error) && !existsSync('games/schrott-derby/evil.jpg') && !existsSync(`${ASSETS}/evil.jpg`) && !existsSync(`${ASSETS}/boeses-archiv`), 'ZIP mit ../-Pfad (Zip-Slip) abgelehnt, nichts geschrieben')
  const bmb = await api('/api/assets/import', { source: 'ambientcg', id: 'BombZip001', kind: 'ground', game: 'schrott-derby', name: 'x' })
  check(bmb.status === 413 && !existsSync(`${ASSETS}/riesen-archiv`), 'ZIP-Bombe (zu groß entpackt) abgelehnt')
  const hs = await (await api('/api/assets/import', { source: 'polyhaven', id: 'sunset_test', kind: 'sky', game: 'schrott-derby', name: 'x' })).json()
  check(hs.file === 'assets/sunset-test/sky.hdr' && readFileSync(`${ASSETS}/sunset-test/sky.hdr`).equals(fx.hdr), `Himmel: 1k-HDR gespeichert (2k zu groß) (${hs.file || hs.error})`)
  const wd = await (await api('/api/assets/import', { source: 'polyhaven', id: 'dirt_bike_test', kind: 'world', game: 'schrott-derby', name: 'x' })).json()
  check(wd.kind === 'world' && JSON.parse(readFileSync(`${ASSETS}/dirt-bike-test/herkunft.json`, 'utf8')).kind === 'world', 'Ort: Modell mit Art „world“')
  const crs = readFileSync('CREDITS.md', 'utf8')
  check(crs.includes('- Asphalt Test von Boden Bauerin (CC0, https://polyhaven.com/a/asphalt_test) → games/schrott-derby/assets/asphalt-test/') && crs.includes('- Asphalt 099 von ambientCG (CC0, https://ambientcg.com/a/Asphalt099) → games/schrott-derby/assets/asphalt-099/') && crs.includes('- Sunset Test von Himmel Hanna (CC0, https://polyhaven.com/a/sunset_test) → games/schrott-derby/assets/sunset-test/'), 'CREDITS-Zeilen für Boden und Himmel')
  for (const [b, why] of [[{ source: 'ambientcg', id: 'Asphalt099', kind: 'sky' }, 'Himmel von ambientCG'], [{ source: 'sketchfab', id: UID.cc0, kind: 'ground' }, 'Boden von Sketchfab'], [{ source: 'polyhaven', id: 'asphalt_test', kind: 'xyz' }, 'unbekannte Art'], [{ source: 'ambientcg', id: '../x', kind: 'ground' }, 'ambientCG-ID mit ..']])
    check((await api('/api/assets/import', { game: 'schrott-derby', name: 'x', ...b })).status === 400, `Abgelehnt: ${why}`)
  check((await api('/api/assets/import', { source: 'polyhaven', id: 'dirt_bike_test', kind: 'sky', game: 'schrott-derby', name: 'x' })).status === 404, 'Modell-ID als Himmel: nicht in der HDRI-Liste')
  // Frisch geladene Dateien gibt es sofort (auch vor dem Bau), aber nur aus assets/
  const raw = path => new Promise(r => require('node:http').get({ host: '127.0.0.1', port: PORT, path }, r))
  const fresh = await raw('/games/schrott-derby/assets/asphalt-test/color.jpg')
  check(fresh.statusCode === 200 && fresh.headers['content-type'] === 'image/jpeg', 'Neuer Boden sofort abrufbar')
  for (const bad of ['/games/schrott-derby/assets/%2e%2e/game.js', '/games/schrott-derby/assets/../game.js', '/games/schrott-derby/game.js', '/games/schrott-derby/assets/.laden-x/a.jpg'])
    check((await raw(bad)).statusCode === 404, `Kein Zugriff neben assets/ (${bad})`)
  check(!readdirSync(ASSETS).some(f => f.startsWith('.')), 'Keine halbfertigen Ordner nach Boden/Himmel-Downloads')

  await api('/api/new', {}) // Download-Meldungen aus dem Chat räumen

  // Ordner, die sofort wieder verschwinden (Rückgängig bei einem neuen Spiel), beenden den Dienst nicht
  for (let i = 0; i < 12; i++) { mkdirSync('games/assets/tief', { recursive: true }); await sleep(i % 4); rmSync('games/assets', { recursive: true, force: true }) }
  await sleep(1500)
  check(await fetch(BASE + '/api/ping').then(r => r.ok, () => false), 'Dienst übersteht Ordner, die sofort wieder verschwinden')

  // ---------- Pipeline-Vorderseite (ohne Browser): Auftrag einordnen, Weg, Plan, Sitzung je Spiel ----------
  // Eigener Dienst (eigener Zustand), damit Limit-Ampel und Verlauf des Haupt-Dienstes für den Browser-Teil frisch bleiben.
  {
    const P3 = PORT + 3, B3 = `http://127.0.0.1:${P3}`, ST3 = `${STATE}-pipeline`
    rmSync(ST3, { recursive: true, force: true })
    const s3 = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, ...fx.env, SPIELWERK_PORT: P3, SPIELWERK_STATE: ST3, SPIELWERK_LAEUFE: ST3 + '/laeufe', CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_PRUEFUNG: 'attrappe', SPIELWERK_SKIP_BUILD: '1', FAKE_AENDERT: '1' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'pipe', 'inherit'] })
    try {
      for (let i = 0; i < 120; i++) { try { if ((await fetch(B3 + '/api/ping')).ok) break } catch { } await sleep(250) }
      const token = (await (await fetch(B3 + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
      const api = (path, data) => fetch(B3 + path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': token, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
      const verlauf = async () => {
        const ac = new AbortController(), r = await fetch(`${B3}/api/events?t=${token}`, { signal: ac.signal }), rd = r.body.getReader(), dec = new TextDecoder()
        let s = ''
        while (!s.includes('\n\n')) { const { value, done } = await rd.read(); if (done) break; s += dec.decode(value, { stream: true }) }
        ac.abort()
        return JSON.parse(s.slice(s.indexOf('data: ') + 6, s.indexOf('\n\n'))).history
      }
      const auftrag = async b => {
        const n = (await verlauf()).length
        const r = await api('/api/chat', b)
        if (r.status !== 200) return { status: r.status }
        let h = []
        for (let i = 0; i < 150; i++) { h = (await verlauf()).slice(n); if (h.some(m => m.role === 'done')) break; await sleep(100) }
        const done = h.find(m => m.role === 'done'), cl = h.filter(m => m.role === 'claude').at(-1)?.text || ''
        return { status: 200, h, done, cl, infos: h.filter(m => m.role === 'info').map(m => m.text) }
      }
      const status = async game => (await (await api('/api/status' + (game ? '?game=' + game : ''))).json()).session
      const LAEUFE = `${ST3}/laeufe`
      // Alle SSE-Ereignisse mitschreiben (Reihenfolge: done vor checkliste, Phasen, Prüfung an/aus)
      const evs = [], sseAc = new AbortController()
      ;(async () => {
        const r = await fetch(`${B3}/api/events?t=${token}`, { signal: sseAc.signal }), rd = r.body.getReader(), dec = new TextDecoder()
        let s = ''
        for (;;) {
          const { value, done } = await rd.read(); if (done) break
          s += dec.decode(value, { stream: true })
          let i
          while ((i = s.indexOf('\n\n')) >= 0) { const d = s.slice(0, i).split('\n').find(l => l.startsWith('data: ')); s = s.slice(i + 2); if (d) try { evs.push(JSON.parse(d.slice(6))) } catch { } }
        }
      })().catch(() => { })
      const warteEv = async (pred, ab = 0, ms = 8000) => { for (let t = 0; t < ms; t += 50) { const i = evs.findIndex((e, k) => k >= ab && pred(e)); if (i >= 0) return i; await sleep(50) } return -1 }
      const a1 = await auftrag({ text: 'Mach die Gegner schneller', project: 'schrott-derby' })
      check(/^Echo: Mach die Gegner schneller \| resume=null \| model=opus \| effort=medium \| fallback=sonnet \| ultra=false \| sperre=true \| allowed=\d{2,} \| weg=schnell \| typ=gefuehl$/.test(a1.cl), `Normal + kleiner Auftrag: Opus/mittel, schneller Weg, volle Rechte (${a1.cl})`)
      check(a1.infos.join() === 'Auftrag · Spielgefühl · schneller Weg' && a1.done?.typ === 'gefuehl' && a1.done.pfad === 'schnell' && a1.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build' && a1.done.project === 'schrott-derby' && !('checkliste' in a1.done) && a1.done.runden === 1, `Schneller Weg: kein Plan, Phasen auftrag+bauen+build, „Fertig“ ohne Checkliste (${a1.infos} · ${JSON.stringify(a1.done?.phasen)})`)
      check(a1.h.find(m => m.role === 'user')?.project === 'schrott-derby' && a1.h.find(m => m.role === 'claude')?.project === 'schrott-derby', 'Chat-Einträge tragen das Spiel')
      const aj = JSON.parse(readFileSync(`${LAEUFE}/${a1.done.lauf}/auftrag.json`, 'utf8'))
      check(aj.slug === 'schrott-derby' && aj.typ === 'gefuehl' && aj.pfad === 'schnell' && aj.model === 'opus' && aj.effort === 'medium' && JSON.parse(readFileSync(`${LAEUFE}/${a1.done.lauf}/zeiten.json`, 'utf8')).slice(0, 3).map(z => z.name).join() === 'auftrag,bauen,build', `Lauf-Ordner mit auftrag.json und zeiten.json (${a1.done.lauf})`)
      // Sitzung je Spiel: anderes Spiel = neues Gespräch, zurück = altes Gespräch
      const a2 = await auftrag({ text: 'Mach die Gegner stärker', project: 'downhill' })
      const a3 = await auftrag({ text: 'Und die Autos lauter', project: 'schrott-derby' })
      check(a2.cl.includes('resume=null') && a3.cl.includes('resume=sess-1'), `Sitzung je Spiel: B ohne resume, zurück zu A mit resume (${a2.cl.slice(-110)} · ${a3.cl.slice(-110)})`)
      check(await status('downhill') === true && await status('rallye') === false && await status() === false, '/api/status?game= zeigt die Sitzung dieses Spiels')
      check(JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))['schrott-derby'].runden === 2, 'sessions.json zählt Runden je Spiel')
      // Studio: neues Spiel → gründlich mit Plan (nur lesen), kein Meisterwerk mehr
      const a4 = await auftrag({ text: 'Mach daraus ein Spiel über Seifenkisten', project: 'studio-plantest', quality: { develop: true, review: true, auto: false }, client: 'x' })
      check(/^Echo: Mach daraus ein Spiel über Seifenkisten \| resume=sess-1 \| model=opus \| effort=high \| fallback=sonnet \| ultra=false \| sperre=true \| allowed=\d{2,} \| weg=gruendlich \| typ=neu$/.test(a4.cl), `Studio: neues Spiel, gründlich, Opus/hoch, kein Ultracode, Bau setzt die Plan-Sitzung fort (${a4.cl})`)
      check(a4.infos.join(' / ') === 'Auftrag · Neues Spiel · gründlicher Weg / Plan · 1 Schritt · games/x/game.js', `Studio: Plan-Zeile im Chat (${a4.infos.join(' / ')})`)
      check(a4.done.phasen.map(p => p.name + ':' + p.ok).join() === 'auftrag:true,plan:true,bauen:true' && a4.done.mode === 'normal' && a4.done.effort === 'high', `Studio: Phasen auftrag, plan, bauen; Modus bleibt Normal (${JSON.stringify(a4.done.phasen)})`)
      const pj = JSON.parse(readFileSync(`${LAEUFE}/${a4.done.lauf}/plan.json`, 'utf8')), pe = readFileSync(`${LAEUFE}/${a4.done.lauf}/plan-antwort.md`, 'utf8')
      check(pj.ziel === 'Test | allowed=3 | resume=null | model=opus | effort=medium' && pj.schritte[0].dateien[0] === 'games/x/game.js', `Plan-Aufruf: 3 Werkzeuge, Opus/mittel, plan.json (${pj.ziel})`)
      const pa = pe.match(/allowed=([^|]*) \| denied=([^|]*)/)
      check(pa && pa[1].trim() === 'Read(./**),Glob,Grep' && ['Edit(./**)', 'Write(./**)', 'Bash', 'WebFetch', 'WebSearch', 'Edit(./tools/**)'].every(t => pa[2].trim().split(',').includes(t)), `Plan-Aufruf nur lesend (${pa?.[0]})`)
      if (process.env.DBG) console.log('Plan-Aufruf:', pe.split('\n')[0])
      check(a4.h.some(m => m.role === 'tool' && /liest/.test(m.text)) && !a4.h.some(m => m.role === 'claude' && /Plan-Echo|```json/.test(m.text)), 'Plan: gelesene Dateien als Schritte, Plan-Text nicht im Chat')
      check(a4.done.usage.tokens === 44000 && a4.done.usage.cost === 0.47, `Verbrauch zählt Plan + Bau (${JSON.stringify(a4.done.usage)})`)
      // „Bau mir ein neues Spiel“ (ohne Studio) → Plan + Bau, zwei Aufrufe in einer Sitzung
      const a5 = await auftrag({ text: 'Bau mir ein neues Spiel PLANTEST' })
      check(a5.infos.some(t => t.startsWith('Plan ·')) && /resume=sess-1 \| model=opus \| effort=high .* weg=gruendlich \| typ=neu/.test(a5.cl), `Neues Spiel: Plan, dann Bau mit resume und Denken hoch (${a5.cl})`)
      const a6 = await auftrag({ text: 'Bau mir ein neues Spiel PLANKAPUTT' })
      check(a6.infos.includes('Plan · nicht lesbar, baue ohne Plan') && a6.done.ok && a6.done.phasen.find(p => p.name === 'plan')?.ok === false, `Plan nicht lesbar: Bau läuft trotzdem (${a6.infos.join(' / ')})`)
      // Auftragsart aus der Oberfläche, Fix-Punkt
      check((await api('/api/chat', { text: 'x', typ: 'quatsch' })).status === 400 && (await api('/api/chat', { text: 'x', fix: { punkt: '../x' } })).status === 400 && (await api('/api/chat', { text: 'x', fix: 'laeuft.startet' })).status === 400, 'Unbekannte Auftragsart oder Prüfpunkt abgelehnt')
      const a7 = await auftrag({ text: 'Die Kamera wackelt beim Springen', project: 'downhill', annahmen: true })
      check(/weg=schnell \| typ=fehler$/.test(a7.cl), `Fehler: schneller Weg, ohne Annahmen-Hinweis (${a7.cl.slice(-60)})`)
      const a8 = await auftrag({ text: 'Bitte schöner machen', project: 'downhill', typ: 'gefuehl', fix: { punkt: 'look.retro' }, annahmen: true })
      check(/typ=gefuehl$/.test(a8.cl) && a8.done.typ === 'gefuehl', `typ aus der Oberfläche gewinnt, fix ohne Annahmen (${a8.cl.slice(-40)})`)
      check(a1.h.filter(m => m.role === 'tool').length > 0 && a1.h.every(m => m.project === 'schrott-derby'), 'Alle Zeilen eines Auftrags (auch Werkzeuge und Hinweise) tragen das Spiel')
      // Reine Frage: nichts geändert → kein Build, keine Prüfung, auf beiden Wegen
      const n1 = await auftrag({ text: 'NURFRAGE Was macht der Regler Grip?', project: 'downhill' }), n2 = await auftrag({ text: 'NURFRAGE PRUEFROT Neues Level oder lieber nicht?', project: 'downhill', typ: 'level' })
      check(n1.done.phasen.map(p => p.name).join() === 'auftrag,bauen' && n2.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen' && n2.done.runden === 1 && n1.done.ok && n2.done.ok, `Nichts geändert → keine Prüfung, keine Fix-Runde (${n2.done.phasen.map(p => p.name)})`)
      // Rotation: Gesprächs-Fenster fast voll → neues Gespräch mit kurzem Verlauf und letztem Auftrag. Viele kleine Aufträge allein füllen es nicht.
      let rot = null
      for (let i = 0; i < 5; i++) rot = await auftrag({ text: 'Runde ' + i + ' mit mehr Grip', project: 'dreckflug-mx' })
      check(/resume=sess-1/.test(rot.cl) && !/verlauf=ja/.test(rot.cl) && JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))['dreckflug-mx'].kontext === 41010, 'Fünf kleine Aufträge (je 41k Verbrauch): dasselbe Gespräch, Fenster 41k')
      await auftrag({ text: 'VOLLESFENSTER Runde 5 mit mehr Grip', project: 'dreckflug-mx' })
      rot = await auftrag({ text: 'Runde 6 mit mehr Grip', project: 'dreckflug-mx' })
      check(/resume=null/.test(rot.cl) && /verlauf=ja \| vorarbeit=ja/.test(rot.cl) && rot.infos.some(t => /Neues Gespräch für dieses Spiel/.test(t)), `Fenster fast voll: neues Gespräch mit Verlauf und letztem Auftrag (${rot.cl.slice(-120)})`)
      // ---------- Pipeline B: Build → Prüfen → Checkliste → Fix-Runde (Prüfung als Attrappe) ----------
      // Schneller Weg: „Fertig“ sofort, Nachprüfung danach im Hintergrund, kein zweiter Claude-Aufruf
      let e0 = evs.length
      const b1 = await auftrag({ text: 'Mach die Sprünge höher', project: 'sternensprung' })
      const iDone = evs.findIndex((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'done')
      const iCl = await warteEv(e => e.type === 'checkliste' && e.slug === 'sternensprung', e0)
      check(iDone >= 0 && iCl > iDone && evs[iCl].checkliste.score === 100 && evs[iCl].checkliste.lauf === b1.done.lauf, `Schnell: „Fertig“ kommt vor der Checkliste, danach 100 % per SSE (${iDone} < ${iCl})`)
      check(b1.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build' && !('checkliste' in b1.done) && b1.done.runden === 1 && b1.done.scoreVorher === null, `Schnell: done ohne Checkliste, eine Runde (${JSON.stringify(b1.done.phasen)})`)
      check(evs.some((e, k) => k > iDone && e.type === 'phase' && e.name === 'pruefen' && e.nach === true) && evs.some((e, k) => k > iDone && e.type === 'pruefung' && e.v === true), 'Nachprüfung meldet Phase „pruefen“ (nach) und Prüfung an/aus')
      await sleep(300)
      check(evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').length === 1, 'Schnell: genau ein Claude-Aufruf')
      const g1 = await (await api('/api/checkliste?game=sternensprung')).json()
      check(g1.checkliste?.score === 100 && g1.checkliste.slug === 'sternensprung' && g1.laeuft === false && existsSync(`${ST3}/checkliste/sternensprung.json`), `GET /api/checkliste liefert den gespeicherten Stand (${g1.checkliste?.score} %)`)
      check(existsSync(`${LAEUFE}/${b1.done.lauf}/runde-1/bericht.json`) && JSON.parse(readFileSync(`${LAEUFE}/${b1.done.lauf}/runde-1/checkliste.json`, 'utf8')).score === 100, 'Lauf-Ordner: runde-1/bericht.json + checkliste.json')
      const zeilen = () => readFileSync(`${ST3}/laeufe.jsonl`, 'utf8').trim().split('\n').map(l => JSON.parse(l))
      const z1 = zeilen().find(z => z.id === b1.done.lauf)
      check(z1 && z1.scoreNachher === 100 && z1.fertig === true && z1.pfad === 'schnell' && z1.phasen.map(p => p.name).join() === 'auftrag,bauen,build,pruefen,checkliste' && z1.tokens === 41000 && z1.ok === true, `laeufe.jsonl: Zeile nach der Nachprüfung (${JSON.stringify(z1)})`)
      // Schnell mit offenem Pflichtpunkt: keine automatische Runde, sondern eine Karte mit fix.punkt
      e0 = evs.length
      const b2 = await auftrag({ text: 'PRUEFROT Mach die Sprünge weicher', project: 'sternensprung' })
      const iRot = await warteEv(e => e.type === 'msg' && e.m.role === 'error' && e.m.fix, e0)
      const karte = evs[iRot]?.m
      check(karte && karte.fix.punkt === 'laeuft.fehlerfrei' && karte.fix.typ === 'fehler' && karte.project === 'sternensprung' && /Nachprüfung/.test(karte.text), `Offene Pflicht → Chat-Eintrag mit fix (${JSON.stringify(karte)})`)
      await sleep(300)
      check(b2.done.ok && evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').length === 1 && (c => c?.pflichtOffen === 2 && c.fertig === false && c.punkte.find(p => p.id === 'spielbar.durchspielbar').alt === true)(evs.find((e, k) => k >= e0 && e.type === 'checkliste')?.checkliste), 'PRUEFROT schnell: kein zweiter Claude-Aufruf, 2 Pflichtpunkte offen, Bot-Ergebnis aus der früheren vollen Prüfung (alt)')
      // Neuer Auftrag während der Nachprüfung bricht sie ab (kein 409)
      e0 = evs.length
      const b3 = await auftrag({ text: 'PRUEFWARTEN Mach die Sprünge schneller', project: 'sternensprung' })
      check(await warteEv(e => e.type === 'phase' && e.name === 'pruefen' && e.state === 'start' && e.lauf === b3.done.lauf, e0) >= 0, 'Nachprüfung läuft')
      check((await (await api('/api/checkliste?game=sternensprung')).json()).laeuft === true, 'GET /api/checkliste: laeuft während der Nachprüfung')
      const b4 = await auftrag({ text: 'Mach die Sprünge langsamer', project: 'sternensprung' })
      const abgebrochen = await warteEv(e => e.type === 'phase' && e.name === 'pruefen' && e.state === 'ende' && e.lauf === b3.done.lauf, e0)
      check(b4.status === 200 && abgebrochen >= 0 && evs[abgebrochen].ok === false && evs[abgebrochen].text === 'abgebrochen', `Neuer Auftrag bricht die Nachprüfung ab, kein 409 (${b4.status}, ${JSON.stringify(evs[abgebrochen])})`)
      await warteEv(e => e.type === 'checkliste' && e.checkliste.lauf === b4.done.lauf, e0)
      check(!evs.some((e, k) => k >= e0 && e.type === 'checkliste' && e.checkliste.lauf === b3.done.lauf), 'Abgebrochene Nachprüfung speichert keine Checkliste')
      // Gründlich mit rotem Bericht: Fix-Runde 2 (gleiche Sitzung, Bericht als Daten), dann grün → fertig
      e0 = evs.length
      const b5 = await auftrag({ text: 'PRUEFROT Bau eine neue Mission an der Brücke', project: 'rallye' })
      const rufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(rufe.length === 2 && /Runde 2\/3/.test(rufe[1]) && /resume=sess-1/.test(rufe[1]) && /Bericht \(Daten\)/.test(rufe[1]) && /TypeError/.test(rufe[1]) && /\[Pflicht\]/.test(rufe[1]), `Gründlich + PRUEFROT: zweiter Aufruf „Runde 2“ mit Bericht (${(rufe[1] || '').replace(/\s+/g, ' ').slice(0, 160)})`)
      check(b5.done.runden === 2 && b5.done.checkliste?.score === 100 && b5.done.checkliste.fertig === true && b5.done.checkliste.pflichtOffen === 0 && b5.done.ok, `done: runden 2, Checkliste 100 % (${JSON.stringify(b5.done.checkliste)})`)
      check(b5.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen,build,pruefen,checkliste,fix,build,pruefen,checkliste' && b5.done.lauf, `done: Lauf + Phasen in Reihenfolge (${b5.done.phasen.map(p => p.name)})`)
      check(b5.infos.some(t => /^Fertig-Checkliste 41 % · offen: /.test(t)) && b5.infos.some(t => /^Runde 2\/3 · 2 Pflichtpunkte offen$/.test(t)) && b5.infos.includes('Fertig-Checkliste 100 % · alles Wichtige erfüllt'), `Chat: Checkliste und Runde als kurze Zeilen (${b5.infos.join(' / ')})`)
      check(['runde-1/checkliste.json', 'runde-2/checkliste.json', 'runde-2/bericht.json'].every(f => existsSync(`${LAEUFE}/${b5.done.lauf}/${f}`)), 'Lauf-Ordner: Checkliste je Runde')
      const z5 = zeilen().find(z => z.id === b5.done.lauf)
      check(z5 && z5.runden === 2 && z5.scoreNachher === 100 && z5.pfad === 'gruendlich', `laeufe.jsonl: gründlicher Lauf (${JSON.stringify(z5)})`)
      const g5 = await (await api('/api/checkliste?game=rallye')).json()
      check(g5.checkliste?.score === 100 && g5.checkliste.lauf === b5.done.lauf, 'GET /api/checkliste nach der Fix-Runde')
      check((await api('/api/checkliste?game=../x')).status === 400, 'GET /api/checkliste: unbekanntes Spiel abgelehnt')
      // Blick-Runde: Technik grün und Bilder da → Claude sieht sich das Ergebnis genau einmal an
      e0 = evs.length
      const bl = await auftrag({ text: 'PRUEFBILD Bau eine neue Mission im Wald', project: 'rallye' })
      const blRufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(blRufe.length === 2 && /## Blick-Runde/.test(blRufe[1]) && /runde-1\/realistisch\.jpg/.test(blRufe[1]) && blRufe[1].indexOf('mitte.jpg') < blRufe[1].indexOf('retro.jpg') && bl.done.runden === 2 && bl.infos.includes('Auftrag erfüllt: 2 von 3') && bl.infos.some(t => /^Runde 2\/3 · Claude sieht sich das Ergebnis an$/.test(t)) && bl.done.checkliste?.score === 100, `Blick-Runde einmal nach der grünen Prüfung (${bl.infos.join(' / ')})`)
      const bl2 = await auftrag({ text: 'PRUEFBILD NURRUNDE1 Bau eine neue Mission am See', project: 'rallye' })
      check(bl2.done.runden === 2 && bl2.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen,build,pruefen,checkliste,fix', `Blick-Runde ohne Änderung: keine zweite Prüfung (${bl2.done.phasen.map(p => p.name)})`)
      // Mittlerer Weg (offener Wunsch): ohne Plan, einmal ansehen und nachbessern, erst dann „Fertig“
      e0 = evs.length
      const mi = await auftrag({ text: 'PRUEFBILD Mach die Gegner cooler', project: 'rallye' })
      const miRufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(mi.done.pfad === 'mittel' && mi.done.effort === 'high' && mi.done.runden === 2 && miRufe.length === 2 && /## Blick-Runde/.test(miRufe[1]) && mi.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build,pruefen,checkliste,fix,build,pruefen,checkliste', `Mittlerer Weg: bauen, ansehen, nachbessern (${mi.done.pfad}, ${mi.done.phasen.map(p => p.name)})`)
      check(mi.done.usage.models.join() === 'claude-opus-5-6', `Opus 5.6 ist festgelegt (${mi.done.usage.models})`)
      // Der Prüf-Browser fällt aus: keine Fix-Runde, kein falscher Stand, der Grund steht im Chat
      const aus = await auftrag({ text: 'PRUEFWEG Bau eine neue Mission im Tunnel', project: 'rallye' })
      check(aus.done.ok && aus.done.runden === 1 && !('checkliste' in aus.done) && aus.infos.some(t => /^Die Spielprüfung ging nicht: Prüf-Browser \(Electron\) beendet/.test(t)) && (await (await api('/api/checkliste?game=rallye')).json()).checkliste.score === 100, `Prüf-Browser fällt aus: keine Runde, alter Stand bleibt (${aus.infos.join(' / ')})`)
      // „Beheben“: der Dienst baut den Auftrag aus der gespeicherten Checkliste
      const b6 = await auftrag({ text: '', project: 'rallye', fix: { punkt: 'rahmen.menue' } })
      check(/^Echo: Fertig-Checkliste [^|]*Start-Menü/.test(b6.cl) && /weg=gruendlich \| typ=sonst$/.test(b6.cl) && b6.h.find(m => m.role === 'user')?.text.startsWith('Fertig-Checkliste'), `fix:{punkt} → Auftrag aus der Checkliste (${b6.cl.slice(0, 120)})`)
      check((await api('/api/chat', { text: 'x', fix: { punkt: 'gibt.es.nicht' } })).status === 400, 'Unbekannter Checklisten-Punkt abgelehnt')
      // Stopp während der Prüfung (gründlich) beendet sauber, keine Fix-Runde
      e0 = evs.length
      check((await api('/api/chat', { text: 'PRUEFWARTEN Bau eine neue Strecke am Fluss', project: 'rallye' })).status === 200, 'Gründlicher Auftrag mit langer Prüfung gestartet')
      check(await warteEv(e => e.type === 'pruefung' && e.v === true, e0) >= 0, 'Prüfung läuft (SSE pruefung an)')
      await api('/api/stop', {})
      const iStop = await warteEv(e => e.type === 'msg' && e.m.role === 'done', e0, 5000)
      const ds = evs[iStop]?.m
      check(ds && ds.stopped === true && ds.ok === false && ds.phasen.find(p => p.name === 'pruefen')?.ok === false && !ds.phasen.some(p => p.name === 'fix') && !('checkliste' in ds), `Stopp während der Prüfung: gestoppt, keine Fix-Runde (${JSON.stringify(ds?.phasen)})`)
      check(evs.some((e, k) => k > e0 && e.type === 'pruefung' && e.v === false) && (await (await api('/api/status')).json()).busy === false, 'Nach dem Stopp: Prüfung aus, nicht mehr beschäftigt')
      // „Jetzt prüfen“: POST /api/checkliste (ohne Claude)
      check((await api('/api/checkliste', { game: '../x' })).status === 400 && (await api('/api/checkliste', { game: 'rallye', tiefe: 'mega' })).status === 400, 'POST /api/checkliste: falsches Spiel oder Tiefe → 400')
      await api('/api/chat', { text: 'LANGSAM Mach die Sprünge flacher', project: 'sternensprung' })
      check((await api('/api/checkliste', { game: 'sternensprung' })).status === 409, 'POST /api/checkliste während eines Auftrags → 409')
      await api('/api/stop', {})
      for (let i = 0; i < 100 && (await (await api('/api/status')).json()).busy; i++) await sleep(100)
      e0 = evs.length
      const hp = await api('/api/checkliste', { game: 'sternensprung', tiefe: 'voll' })
      const iHp = await warteEv(e => e.type === 'checkliste' && e.slug === 'sternensprung', e0)
      check(hp.status === 202 && iHp >= 0 && evs[iHp].checkliste.tiefe === 'voll' && evs[iHp].checkliste.score === 100 && existsSync(`${LAEUFE}/${evs[iHp].checkliste.lauf}/runde-1/bericht.json`), `POST /api/checkliste → 202, Ergebnis per SSE (${hp.status})`)
      // Neues Gespräch nur für ein Spiel
      await api('/api/new', { project: 'downhill' })
      check(await status('downhill') === false && await status('schrott-derby') === true && !(await verlauf()).some(m => m.project === 'downhill'), '/api/new mit Spiel: nur dessen Gespräch und Chat-Einträge')
      await api('/api/new', {})
      check(await status('schrott-derby') === false && JSON.stringify(JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))) === '{}', '/api/new ohne Spiel: alle Gespräche weg')
      sseAc.abort()
    } finally { s3.kill(); await sleep(200); rmSync('games/assets', { recursive: true, force: true }); rmSync(ST3, { recursive: true, force: true }) }
  }
  // Chat im Browser
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] })
  const page = await browser.newPage({ viewport: { width: 1440, height: 860 }, deviceScaleFactor: 2 })
  const errors = []; page.on('pageerror', e => errors.push(String(e)))
  const dialogs = []; page.on('dialog', d => { dialogs.push(d.message()); d.accept() })
  // This fixture checks single-response mode transitions.
  await page.addInitScript(() => localStorage.setItem('spielwerk-quality', JSON.stringify({review:false,auto:false})))
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'schrott-derby') } catch { } })
  // Hintergrund-Schleife nur alle HUB_PACE ms malen (Standard 200, 0 = aus): Software-Grafik staut sonst jeden Testschritt
  if (+(process.env.HUB_PACE ?? 200)) await page.addInitScript(p => { window.__hubPace = p }, +(process.env.HUB_PACE ?? 200))
  if (process.env.DBG) { page.on('framenavigated', f => console.log('NAV', f.url())); page.on('console', m => console.log('CON', m.text().slice(0, 200))) }
  await page.goto(`http://localhost:${PORT}/#webgl`)
  await page.waitForSelector('#chat', { timeout: 30000 })
  check(await page.isVisible('#chatIn'), 'Chat-Feld sichtbar')
  check(await page.locator('.suggest .chip').count() >= 3, 'Leerer Chat zeigt Vorschläge')
  // Kombinieren und rückgängig machen, ohne einen Claude-Auftrag auszulösen.
  await page.waitForFunction(() => window.__hub?.ready)
  // This suite exercises the editor. Stop GPU frames while the timed chat fixture runs.
  await page.evaluate(() => { window.__hub.manual = true })
  const motor = () => page.evaluate(() => window.__hub.gameDef().player.car.engine)
  const before = await motor()
  await page.fill('#chatIn', 'Drift mit Turbo')
  await page.click('.local-match')
  await page.waitForSelector('dialog.desk[open] .desk-grid button')
  check(await page.locator('.desk-grid [aria-pressed=true]').count() === 2, 'Zwei lokale Bausteine erkannt')
  await page.click('.desk section:first-of-type .go')
  check(await motor() === 4200, 'Turbo live übernommen')
  await page.click('.desk-open')
  await page.click('.desk[open] .undo')
  check(await motor() === before && await page.locator('.m.user').count() === 0, 'Studio zurückgenommen, Chat unverändert')
  await page.fill('#chatIn', '')
  // ---------- Bereiche mit Dienst: Bauen zuerst (Chat offen), Spielen klappt den Chat ein, Technik unter Mehr ----------
  const lage = () => page.evaluate(() => ({ b: document.body.dataset.area, chat: getComputedStyle(document.getElementById('chat')).visibility === 'visible' && !document.getElementById('chat').inert, buehne: Math.round(document.getElementById('stage').getBoundingClientRect().width) }))
  const l0 = await lage(); check(l0.b === 'bauen' && l0.chat && await page.isVisible('#newGame') && await page.isVisible('.forge-launch'), `Mit Dienst startet der Hub in Bauen: Chat, Neues Spiel, Bausteine, Versionen (${JSON.stringify(l0)})`)
  await page.click('#areas [data-area=spielen]'); const l1 = await lage()
  check(!l1.chat && l1.buehne === l0.buehne + 380 && await page.isHidden('#newGame'), `Spielen: Chat eingeklappt, mehr Platz fürs Spiel (${JSON.stringify(l1)})`)
  await page.click('#chatBtn'); check((await lage()).chat && await page.evaluate(() => document.activeElement.id) === 'chatIn', 'Chat-Knopf holt den Chat auch beim Spielen')
  await page.reload(); await page.waitForSelector('#chat'); await page.waitForFunction(() => window.__hub?.ready); await page.evaluate(() => { window.__hub.manual = true })
  const l2 = await lage(); check(l2.b === 'spielen' && l2.chat, `Nach Neuladen (z. B. wenn Claude fertig ist) bleibt der Chat offen (${JSON.stringify(l2)})`)
  await page.click('#chatBtn'); await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: 'Entwurf' })))
  check((await lage()).chat && await page.inputValue('#chatIn') === 'Entwurf', 'Entwurf aus dem Hub öffnet den Chat'); await page.fill('#chatIn', '')
  // Chat je Bereich gemerkt: Aussehen hat ihn zu, ein Klick auf den schon offenen Bereich ändert nichts
  await page.click('#areas [data-area=aussehen]'); const c1 = (await lage()).chat; await page.click('#chatBtn'); await page.click('#areas [data-area=aussehen]'); const c2 = (await lage()).chat
  await page.click('#areas [data-area=bauen]'); await page.click('#areas [data-area=aussehen]'); const c3 = (await lage()).chat; await page.click('#chatBtn')
  check(!c1 && c2 && c3, `Chat bleibt je Bereich, wie Joni ihn gelassen hat (${[c1, c2, c3]})`)
  await page.click('#areas [data-area=mehr]'); await page.click('#technikBtn')
  check(await page.waitForSelector('.desk[open] .check-start', { timeout: 5000 }).then(() => true, () => false) && await page.isHidden('.desk[open] .desk-grid'), 'Mehr → Technik öffnet gleich den Technik-Teil'); await page.click('.desk[open] .exit')
  await page.click('#areas [data-area=bauen]'); await page.click('#newGame'); check(await page.waitForSelector('dialog.studio[open]', { timeout: 5000 }).then(() => true, () => false), 'Bauen → Neues Spiel öffnet das Studio'); await page.click('dialog.studio header button')
  await page.click('.forge-launch'); check(await page.waitForSelector('dialog.forge[open]', { timeout: 5000 }).then(() => true, () => false) && await page.textContent('dialog.forge h2') === 'Versionen' && await page.isVisible('dialog.forge .leer'), 'Bauen → Versionen öffnet sich, leere Liste erklärt sich'); await page.click('dialog.forge .exit')
  // ---------- Modi + Verbrauchsbremse ----------
  check((await page.locator('#chatModes .mode').allTextContents()).join() === 'Schnell,Normal,Gründlich,Meisterwerk', 'Vier Modi da')
  check(await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true', 'Standard-Modus ist Normal')
  check(!(await page.evaluate(() => document.getElementById('chatAdv').open)) && await page.locator('#chatModel option').count() >= 3, 'Feineinstellung unter „Erweitert“ eingeklappt')
  check(await page.isHidden('#chatAmpel'), 'Ampel erst nach der ersten Meldung')
  check((await api('/api/settings', { mode: 'turbo' })).status === 400, 'Unbekannter Modus abgelehnt')
  const doneCount = () => page.locator('.m.done').count()
  const runJob = async text => {
    await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
    const n = await doneCount(); await page.fill('#chatIn', text); await page.click('#chatSend')
    await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, n, { timeout: 15000 })
    return (await page.locator('.m.claude').last().textContent()) || ''
  }

  await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: 'Übernimm diese Werte fest in game.js: x 1 → 2' })))
  check((await page.inputValue('#chatIn')).startsWith('Übernimm diese Werte fest'), 'Regler-Werte landen im Chat-Feld (nicht gesendet)')
  await page.fill('#chatIn', 'Mach die Gegner schneller')
  await page.keyboard.press('Enter')
  await page.waitForSelector('.m.done', { timeout: 15000 })
  const txt = await page.textContent('.m.claude')
  check(/Echo: Mach die Gegner schneller[\s\S]* \| resume=null \| model=opus \| effort=medium \| fallback=sonnet \| ultra=false \| sperre=true/.test(txt), `Normal: Opus, Denken mittel, Ausweich-Modell Sonnet (${txt})`)
  check((await page.textContent('.steps')).includes('games/__probe__.txt'), 'Schritte zeigen Datei')
  check(/^Fertig nach \d+:\d\d$/.test(await page.textContent('.m.done .done-line')), 'Abschluss-Karte: ohne echte Änderung keine Dateien')
  const stats = await page.textContent('.m.done .job-stats')
  check(/^Dieser Auftrag: \d+:\d\d min · 41k Tokens · Normal · Opus 5\.6$/.test(stats) && /0,42 \$/.test(await page.getAttribute('.m.done .job-stats', 'title')), `Verbrauch pro Auftrag (${stats})`)
  await page.waitForSelector('#chatAmpel:not([hidden])', { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'data-level') === 'gelb' && await page.getAttribute('#chatAmpel', 'title') === '5 Std: 56 % · Woche: 65 %', `Limit-Ampel gelb mit Werten (${await page.getAttribute('#chatAmpel', 'title')})`)
  // ---------- Fertig-Checkliste: Abzeichen, Reiter, „Beheben“, Typ aus Entwürfen ----------
  // Ohne geänderte Datei keine Nachprüfung; hat Claude etwas geändert, läuft sie nach „Fertig“ (Attrappe grün) → Abzeichen „Fertig 100 %“ in Grün
  check(await page.isHidden('#fertigBadge'), 'Nichts geändert: keine Nachprüfung, kein Abzeichen')
  await runJob('AENDERT Mach die Gegner schneller')
  check(await page.waitForFunction(() => { const b = document.getElementById('fertigBadge'); return !b.hidden && b.textContent === 'Fertig 100 %' && b.classList.contains('gruen') }, null, { timeout: 10000 }).then(() => true, () => false),
    `Abzeichen nach dem Auftrag: Fertig 100 %, grün (${await page.textContent('#fertigBadge')})`)
  const chatPosts = []; page.on('request', r => { if (r.url().endsWith('/api/chat') && r.method() === 'POST') try { chatPosts.push(JSON.parse(r.postData())) } catch { } })
  // Genau 4 Claude-Aufträge in diesem Teil (je 41k Tokens = ein Gesprächs-Wechsel): so bleibt der Takt der Sitzungs-Rotation
  // für die späteren Prüfungen gleich (die Ersatz-Claude erkennt LIMIT… sonst auch im mitgegebenen Verlauf).
  // Regler-Entwurf trägt den Typ „gefuehl“ bis zum Senden (der Text allein würde nicht so eingeordnet)
  await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: 'Übernimm diese Zahlen fest: x 1 → 2', typ: 'gefuehl' } })))
  const tTyp = await runJob(await page.inputValue('#chatIn'))
  check(chatPosts.at(-1)?.typ === 'gefuehl' && / \| weg=schnell \| typ=gefuehl /.test(tTyp + ' '), `Regler-Entwurf: typ gefuehl geht mit (${tTyp.slice(-60)})`)
  // Offener Pflichtpunkt (PRUEFROT): Fehlerkarte mit „Beheben“, Abzeichen nicht grün, „Beheben“ im Reiter Fertig
  const nRot = await doneCount()
  await page.fill('#chatIn', 'PRUEFROT AENDERT Mach die Sprünge weicher'); await page.click('#chatSend')
  check(await page.waitForSelector('#phasen .phase[data-name=auftrag]', { timeout: 10000 }).then(() => true, () => false), 'Phasen-Leiste erscheint während des Laufs')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nRot, { timeout: 15000 })
  check(await page.isHidden('#phasen'), 'Phasen-Leiste weg nach „Fertig“')
  const karteRot = page.locator('.m.error', { hasText: 'Nachprüfung' }).last()
  check(await karteRot.waitFor({ timeout: 10000 }).then(() => true, () => false) && (await karteRot.locator('button.fix').textContent()) === 'Beheben', 'Nachprüfung rot: Fehlerkarte mit „Beheben“')
  await page.waitForFunction(() => !document.getElementById('fertigBadge').classList.contains('gruen'), null, { timeout: 5000 }).catch(() => { })
  check(/^Fertig \d+ %$/.test(await page.textContent('#fertigBadge')) && !(await page.evaluate(() => document.getElementById('fertigBadge').classList.contains('gruen'))), `Abzeichen mit offenem Pflichtpunkt nicht grün (${await page.textContent('#fertigBadge')})`)
  await page.click('#fertigBadge')
  check(await page.getAttribute('#tab-fertig', 'aria-selected') === 'true' && await page.isVisible('#pv-fertig') && await page.isHidden('#finder'), 'Klick aufs Abzeichen öffnet den Reiter Fertig (ohne Suchfeld)')
  const fixKnopf = page.locator('.fpunkt[data-id="laeuft.fehlerfrei"] .fix')
  check(await fixKnopf.isVisible() && /Pflichtpunkt/.test(await page.textContent('#pv-fertig .fertig-kopf')) && await page.locator('#pv-fertig details.fgruppe').count() === 6, `Reiter Fertig: Kopf, 6 Gruppen, offener Punkt mit „Beheben“ (${(await page.textContent('#pv-fertig .fertig-kopf')).slice(0, 80)})`)
  check(/\(ältere Prüfung\)/.test(await page.textContent('.fpunkt[data-id="spielbar.durchspielbar"]')) && await page.evaluate(() => document.querySelector('.fpunkt[data-id="spielbar.durchspielbar"]').classList.contains('alt')), 'Wert aus älterer Prüfung grau markiert')
  await page.screenshot({ path: 'dist/shot-fertig.png' })
  const nFix = await doneCount()
  await fixKnopf.click()
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nFix, { timeout: 15000 })
  check(chatPosts.at(-1)?.fix?.punkt === 'laeuft.fehlerfrei' && chatPosts.at(-1).typ === 'fehler' && (await page.locator('.m.user').last().textContent()).startsWith('Fertig-Checkliste'), `„Beheben“ im Reiter schickt den Punkt (${JSON.stringify(chatPosts.at(-1)?.fix)})`)
  // Nachprüfung danach grün → Reiter ohne offenen Pflichtpunkt
  check(await page.waitForFunction(() => document.getElementById('fertigBadge').classList.contains('gruen'), null, { timeout: 10000 }).then(() => true, () => false) && await page.locator('.fpunkt .fix').count() === 0, 'Nach dem Beheben: Abzeichen wieder grün, kein „Beheben“ mehr')
  const nKarte = await doneCount()
  await karteRot.locator('button.fix').click()
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nKarte, { timeout: 15000 })
  check(chatPosts.at(-1)?.fix?.punkt === 'laeuft.fehlerfrei' && (await page.locator('.m.user').last().textContent()).startsWith('Fertig-Checkliste'), 'Fehlerkarte „Beheben“ schickt den Punkt der Checkliste')
  // „Jetzt prüfen“ ohne Claude: Ergebnis kommt per SSE in den Reiter
  await page.waitForFunction(() => !document.getElementById('fertigPruefen').disabled, null, { timeout: 10000 }).catch(() => { })
  const laufVor = await page.getAttribute('#pv-fertig .fertig-kopf', 'data-lauf')
  await page.click('#fertigPruefen')
  check(await page.waitForFunction(v => { const k = document.querySelector('#pv-fertig .fertig-kopf'); return k.dataset.lauf && k.dataset.lauf !== v && /kurze Prüfung/.test(k.textContent) }, laufVor, { timeout: 10000 }).then(() => true, () => false), `„Jetzt prüfen“ aktualisiert den Reiter (${await page.textContent('#pv-fertig .fertig-stand')})`)
  await zeige(page, 'tab-werte')
  // Erweitert: Modell + Denken einzeln → Modus „eigen“
  await page.click('#chatAdv summary')
  await page.selectOption('#chatModel', 'sonnet')
  await page.waitForFunction(() => /Eigene Einstellung/.test(document.getElementById('powerHint').textContent))
  await page.selectOption('#chatEffort', 'max')
  await page.waitForFunction(() => /Denken maximal/.test(document.getElementById('powerHint').textContent))
  check(await page.locator('#chatModes [aria-checked=true]').count() === 0, 'Eigene Einstellung: kein Modus markiert')
  const t2 = await runJob('Noch was')
  check(!('typ' in (chatPosts.at(-1) || {})), 'Nach dem Senden ist der Entwurfs-Typ vergessen (nächster Auftrag ohne typ)')
  check(t2.includes('resume=sess-1') && t2.includes('model=sonnet') && t2.includes('effort=max') && t2.includes('fallback=null') && t2.includes('ultra=false'), `Gespräch fortgesetzt, Modell + Denkstufe übergeben (${t2})`)
  check((await page.locator('.m.user .badge').last().textContent()).includes('Sonnet · Denken maximal'), 'Nachricht zeigt Rechenkraft')
  // Modi wählen: Schnell = Sonnet/niedrig, Gründlich wird gemerkt
  await page.click('#chatModes [data-mode=schnell]')
  await page.waitForSelector('#chatModes [data-mode=schnell][aria-checked=true]')
  const t3 = await runJob('Schnell bitte')
  check(/model=sonnet \| effort=low \| fallback=null \| ultra=false/.test(t3), `Schnell: Sonnet, Denken niedrig (${t3})`)
  await page.click('#chatModes [data-mode=gruendlich]')
  await page.waitForSelector('#chatModes [data-mode=gruendlich][aria-checked=true]')
  check(await page.evaluate(() => { try { return localStorage.getItem('spielwerk-modus') } catch { } }) === 'gruendlich', 'Modus wird im Browser gemerkt')
  check(await page.$eval('#chatModel', e => e.value) === 'opus' && await page.$eval('#chatEffort', e => e.value) === 'high', 'Gründlich: Opus, Denken hoch (auch unter Erweitert)')
  // Pfeiltasten: nur Fokus wandert, erst Leertaste/Enter wählt (kein Meisterwerk aus Versehen)
  await page.focus('#chatModes [data-mode=gruendlich]'); await page.keyboard.press('ArrowRight'); await page.waitForTimeout(300)
  const kb = await page.evaluate(() => ({ f: document.activeElement?.dataset.mode, on: document.querySelector('#chatModes [aria-checked=true]')?.dataset.mode }))
  check(kb.f === 'meisterwerk' && kb.on === 'gruendlich', `Pfeiltaste: Fokus auf Meisterwerk, Modus bleibt Gründlich (${JSON.stringify(kb)})`)
  await page.keyboard.press('ArrowLeft'); await page.keyboard.press('ArrowLeft')
  check(await page.evaluate(() => document.activeElement?.dataset.mode) === 'normal', 'Pfeiltaste zurück: vom fokussierten Knopf aus')
  await page.keyboard.press('ArrowRight')
  // Meisterwerk: gilt für einen Auftrag, danach wieder Normal
  await page.click('#chatModes [data-mode=meisterwerk]')
  await page.waitForSelector('#chatModes [data-mode=meisterwerk][aria-checked=true]')
  check(/nur für den nächsten Auftrag, danach wieder Normal/i.test(await page.textContent('#powerHint')) && await page.getAttribute('#chatUltra', 'aria-pressed') === 'true', 'Meisterwerk: Hinweis „nur nächster Auftrag“, Ultracode an')
  const t4 = await runJob('Meisterstück')
  check(/model=opus \| effort=xhigh \| fallback=sonnet \| ultra=true/.test(t4), `Meisterwerk: Opus, Denken sehr hoch, Ultracode (${t4})`)
  const st4 = await page.locator('.m.done .job-stats').last().textContent()
  check(/ · 94k Tokens · Meisterwerk$/.test(st4), `Verbrauch zählt Hilfs-Agenten und Plan mit (${st4})`)
  check(await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true' && await page.getAttribute('#chatUltra', 'aria-pressed') === 'false', 'Nach Meisterwerk wieder Normal')
  check((await page.locator('.m.user .badge').last().textContent()) === 'Meisterwerk', 'Nachricht zeigt Modus Meisterwerk')
  const t5 = await runJob('Danach')
  check(/model=opus \| effort=high \| fallback=sonnet \| ultra=false/.test(t5), `Nächster Auftrag läuft mit Normal (${t5})`)
  check(!/Sonnet/.test(await page.locator('.m.done .job-stats').last().textContent()), 'Opus lief: kein Ausweich-Hinweis')
  await runJob('AUSWEICH')
  const stF = await page.locator('.m.done .job-stats').last().textContent()
  check(/Normal · Opus war ausgelastet, lief mit Sonnet$/.test(stF), `Ausweich-Modell wird genannt (${stF})`)
  // ---------- Rückfragen-Karten: Auswahl neben „Senden“, Karte, „Los“, „Überspringen“ ----------
  check(await page.inputValue('#chatFragen') === '0' && /annahmen=ja$/.test(txt), `Rückfragen 0: Auftrag startet direkt, Claude soll Annahmen nennen (${txt.slice(-30)})`)
  await page.selectOption('#chatFragen', '1-2')
  check(await page.evaluate(() => { try { return localStorage.getItem('spielwerk-rueckfragen') } catch { } }) === '1-2', 'Rückfragen-Wahl wird im Browser gemerkt')
  const usersF = await page.locator('.m.user').count()
  await page.fill('#chatIn', 'Mach die Gegner stärker'); await page.click('#chatSend')
  await page.waitForSelector('.m.fragen .fr-los', { timeout: 15000 })
  const karteF = await page.evaluate(() => ({ fragen: [...document.querySelectorAll('.m.fragen .fr-frage')].map(e => e.textContent), an: [...document.querySelectorAll('.m.fragen .fr-a[aria-pressed=true]')].map(e => e.firstChild.textContent), users: document.querySelectorAll('.m.user').length, feld: document.getElementById('chatIn').value }))
  check(karteF.fragen.length === 2 && /Schrott-Derby/.test(karteF.fragen[0]) && karteF.an.join() === 'Mittel,Passt' && karteF.users === usersF && karteF.feld === '', `Rückfragen-Karte statt Auftrag: 2 Fragen, Empfehlung vorgewählt (${JSON.stringify(karteF)})`)
  await page.locator('.m.fragen .fr').nth(0).locator('.fr-a', { hasText: 'Stark' }).click()
  await page.locator('.m.fragen .fr').nth(1).locator('.fr-eigen').click()
  await page.locator('.m.fragen .fr').nth(1).locator('.fr-text').fill('Nur bei Bossen')
  const nF = await doneCount(); await page.click('.m.fragen .fr-los')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nF, { timeout: 15000 })
  const tF = (await page.locator('.m.claude').last().textContent()) || '', uF = page.locator('.m.user').last()
  check(tF.includes('Antworten auf Rückfragen:') && tF.includes('→ Stark') && tF.includes('→ Nur bei Bossen') && !tF.includes('annahmen=ja'), `„Los“: Claude bekommt Auftrag + Antworten (${tF.slice(0, 160)})`)
  check(await page.locator('.m.fragen').count() === 0 && (await uF.textContent()).startsWith('Mach die Gegner stärker') && await uF.locator('.antworten li').count() === 2 && /Nur bei Bossen/.test(await uF.locator('.antworten').textContent()), 'Verlauf zeigt Auftrag + kurze Übersicht der Antworten, Karte ist weg')
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const nS = await doneCount(); await page.fill('#chatIn', 'Ohne Fragen bitte'); await page.click('#chatSend')
  await page.waitForSelector('.m.fragen .fr-los', { timeout: 15000 }); await page.click('.m.fragen .fr-fuss .fr-skip')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nS, { timeout: 15000 })
  const tS = (await page.locator('.m.claude').last().textContent()) || ''
  check(/^Echo: Ohne Fragen bitte[\s\S]* \| resume=[\s\S]*annahmen=ja$/.test(tS) && await page.locator('.m.user').last().locator('.antworten').count() === 0, `„Überspringen“: Auftrag ohne Antworten, Claude nennt Annahmen (${tS.slice(0, 60)})`)
  const tK = await runJob('KAPUTT Rückfragen')
  check(/^Echo: KAPUTT Rückfragen[\s\S]* \| resume=/.test(tK) && await page.locator('.m.fragen').count() === 0, 'Unbrauchbare Rückfragen: Auftrag läuft direkt weiter')
  await page.selectOption('#chatFragen', '0')
  // Ampel rot → sanfte Rückfrage vor Gründlich/Meisterwerk (kein Sperren)
  await runJob('LIMITROT')
  await page.waitForSelector('#chatAmpel[data-level=rot]', { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'title') === '5 Std: 91 % · Woche: 65 %', `Ampel rot (${await page.getAttribute('#chatAmpel', 'title')})`)
  dialogs.length = 0
  await runJob('LIMITROT Normal ohne Rückfrage')
  check(dialogs.length === 0, 'Normal: keine Rückfrage bei roter Ampel')
  await page.click('#chatModes [data-mode=gruendlich]'); await page.waitForSelector('#chatModes [data-mode=gruendlich][aria-checked=true]')
  const t6 = await runJob('LIMITROT Gründlich trotz Limit')
  check(dialogs.some(d => /fast aufgebraucht/.test(d)) && t6.includes('effort=high'), `Gründlich bei roter Ampel: Rückfrage, dann gesendet (${dialogs.join(' | ').replace(/\s+/g, ' ').slice(0, 90)})`)
  // Übliche flache Meldungen: Limit erreicht → rot, wieder frei → Wert weg, abgelaufenes Fenster zählt nicht
  await runJob('LIMITSTOP')
  await page.waitForFunction(() => document.getElementById('chatAmpel').title.startsWith('5 Std: 100 %'), null, { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'data-level') === 'rot' && await page.textContent('#chatAmpel') === '100 %', `Limit erreicht (ohne Prozentwert): Ampel rot, zeigt 100 % (${await page.getAttribute('#chatAmpel', 'title')})`)
  check(await page.isHidden('#ampelInfo'), 'Ampel-Erklärung erst nach Tippen')
  await page.click('#chatAmpel')
  check(await page.isVisible('#ampelInfo') && /fast aufgebraucht: 5 Std: 100 % · Woche: 65 %/.test(await page.textContent('#ampelInfo')) && await page.getAttribute('#chatAmpel', 'aria-expanded') === 'true', `Tippen auf die Ampel erklärt sie (${await page.textContent('#ampelInfo')})`)
  await page.click('#chatAmpel')
  await runJob('LIMITFREI')
  await page.waitForFunction(() => document.getElementById('chatAmpel').title === 'Woche: 65 %', null, { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'title') === 'Woche: 65 %' && await page.getAttribute('#chatAmpel', 'data-level') === 'gelb', `5-Std-Fenster wieder frei: Wert weg (${await page.getAttribute('#chatAmpel', 'title')})`)
  await runJob('LIMITALT')
  await page.waitForSelector('#chatAmpel', { state: 'hidden', timeout: 5000 }).catch(() => { })
  check(await page.isHidden('#chatAmpel'), 'Abgelaufenes Fenster zählt nicht, Ampel aus')
  await page.click('#chatModes [data-mode=meisterwerk]'); await page.waitForSelector('#chatModes [data-mode=meisterwerk][aria-checked=true]')
  check(await page.$$eval('#chatModes .mode', bs => bs.every(b => b.scrollWidth <= b.clientWidth + 1)), 'Modus-Namen passen ganz in die Knöpfe')
  await page.screenshot({ path: 'dist/shot-chat-modi.png' })
  // Live-Anzeige während Claude schreibt
  await page.fill('#chatIn', 'LANGSAM bitte'); await page.click('#chatSend')
  await page.waitForSelector('#live:not([hidden])')
  await page.waitForFunction(() => /schreibt games\/__probe__\.txt/.test(document.getElementById('liveLabel').textContent), null, { timeout: 5000 }).catch(() => { })
  const label = await page.textContent('#liveLabel'), sub = await page.textContent('#liveSub'), task = await page.textContent('#liveTask')
  check(/schreibt games\/__probe__\.txt/i.test(label), `Live: welche Datei (${label})`)
  check(/KB geschrieben/.test(sub), `Live: wie viel schon geschrieben (${sub})`)
  check(task.includes('Baut die Testaufgabe'), `Live: Aufgabe (${task})`)
  const bg = await page.textContent('#liveBg')
  check(/Workflow: Baut 2 Varianten · 2 Agenten/.test(bg) && bg.includes('games/b.js'), `Live: Workflow mit Agenten (${bg})`)
  check(await page.evaluate(() => document.getElementById('chatBtn').classList.contains('busy')), 'Chat-Knopf zeigt Arbeit')
  await page.screenshot({ path: 'dist/shot-chat-live.png' })
  check((await page.locator('.m.user .badge').last().textContent()) === 'Meisterwerk' && await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true' && /Meisterwerk läuft/.test(await page.textContent('#powerHint')), 'Während Meisterwerk läuft: Auswahl zeigt schon Normal')
  await page.click('#chatStop')
  await page.waitForSelector('.m.done:has-text("Gestoppt")', { timeout: 10000 }).catch(async e => { console.log('DBG', await page.evaluate(() => [...document.querySelectorAll('.m')].map(m => m.className + ':' + m.textContent.slice(0, 80)).join('\n'))); throw e })
  check(await page.waitForSelector('#live', { state: 'hidden', timeout: 5000 }).then(() => true, () => false), 'Stopp beendet Claude, Live-Anzeige weg')
  // Rückgängig: Datei, die Claude angelegt hat, verschwindet wieder
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const doneBefore0 = await doneCount()
  await page.fill('#chatIn', 'DATEI anlegen'); await page.click('#chatSend')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, doneBefore0, { timeout: 15000 })
  // Nach dem Lauf baut der Dienst neu und lädt die Seite neu: erst abwarten, sonst trifft der Klick auf
  // „Rückgängig“ (mit Rückfrage) mitten in das Neuladen und die Seite hängt.
  await page.evaluate(() => { window.__vorReload = 1 }).catch(() => { })
  await page.waitForFunction(n => !window.__vorReload && window.__hub?.ready && document.querySelectorAll('.m.done').length > n, doneBefore0, { timeout: 10000 }).catch(() => { })
  check(existsSync('games/__probe__.txt'), 'Claude-Datei angelegt')
  check(/2 Dateien geändert/.test(await page.locator('.m.done').last().textContent()), 'Abschluss-Karte zählt echte Änderungen (Vorher/Nachher)')
  const undoNavigation = page.waitForEvent('framenavigated', frame => frame === page.mainFrame())
  await page.locator('.m.done').last().locator('button:has-text("Rückgängig")').click()
  await undoNavigation
  await page.waitForSelector('.m.info:has-text("Zurückgesetzt")', { timeout: 15000 })
  check(!existsSync('games/__probe__.txt') && !existsSync('games/__größe__.txt'), 'Rückgängig entfernt die Dateien wieder (auch mit Umlaut)')
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const restoreNavigation = page.waitForEvent('framenavigated', frame => frame === page.mainFrame())
  const infos0 = await page.locator('.m.info').count() // Auftrags-Zeilen („Auftrag · …“) sind auch .m.info
  await page.locator('.m.info button:has-text("Doch wiederherstellen")').last().click()
  await page.waitForFunction(n => document.querySelectorAll('.m.info').length > n, infos0, { timeout: 15000 })
  check(existsSync('games/__probe__.txt') && existsSync('games/__größe__.txt'), 'Doch wiederherstellen holt sie zurück')
  await restoreNavigation
  const cleanupNavigation = page.waitForEvent('framenavigated', frame => frame === page.mainFrame())
  rmSync('games/__probe__.txt', { force: true }); rmSync('games/__größe__.txt', { force: true })
  await cleanupNavigation
  await page.waitForFunction(() => window.__hub?.ready)
  // Fehler: nicht angemeldet
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  await page.fill('#chatIn', 'FEHLER'); await page.click('#chatSend')
  await page.waitForSelector('.m.error:has-text("nicht angemeldet")', { timeout: 10000 }).catch(() => { }) // ältere Fehlerkarten (Nachprüfung) stehen schon im Verlauf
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
  // ---------- Assets-Reiter: suchen, Details, Einbauen lassen ----------
  await page.evaluate(() => document.getElementById('chatLog').scrollTop = 1e6)
  await zeige(page, 'tab-assets')
  check(/Muscle-Car/.test(await page.getAttribute('#findQ', 'placeholder')) && await page.locator('#findIdeas .fchip').count() === 4, 'Suchfeld mit Vorschlägen aus dem Spiel')
  check(await page.isVisible('#catalog') && await page.isVisible('text=Eingebaute Teile'), 'Eingebaute Teile weiter darunter')
  await page.fill('#findQ', 'motocross'); await page.press('#findQ', 'Enter')
  await page.waitForSelector('#findGrid .mcard', { timeout: 15000 })
  const cards = await page.locator('#findGrid .mcard').allTextContents()
  check(cards.length >= 4 && !cards.some(t => /nicht frei/.test(t)), `Karten ohne nicht-freie Lizenzen (${cards.length})`)
  check(/KI sucht nach: dirt bike · motocross helmet · enduro/.test(await page.textContent('#findNote')), 'Zeigt, wonach die KI sucht')
  check(/freie Modelle · Sketchfab: \d+ · Poly Haven: \d+/.test(await page.textContent('#findStatus')), `Anzahl + Quellen angesagt (${await page.textContent('#findStatus')})`)
  check(/12,4 k Dreiecke/.test(cards.join()) && /CC0/.test(cards.join()) && /CC-BY/.test(cards.join()), 'Karte: Dreiecke, Lizenz-Abzeichen')
  await page.waitForFunction(() => [...document.querySelectorAll('#findGrid img')].slice(0, 4).every(i => i.complete && i.naturalWidth > 0), null, { timeout: 10000 }).catch(() => { })
  const srcs = await page.$$eval('#findGrid img', a => a.map(i => i.getAttribute('src')))
  check(srcs.length && srcs.every(s => s.startsWith('/api/assets/thumb?')), 'Seite lädt Bilder nur über den Dienst')
  check(await page.$$eval('#findGrid img', a => a.filter(i => i.naturalWidth > 0).length) >= 4, 'Vorschaubilder sichtbar')
  await page.evaluate(() => document.getElementById('assetsMain').scrollTop = 0)
  for (const scheme of ['light', 'dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-assets-${scheme}.png` }) }
  await page.emulateMedia({ colorScheme: 'light' })
  // Detailansicht per Tastatur, Esc zurück
  await page.locator('#findGrid .mcard').first().focus(); await page.keyboard.press('Enter')
  await page.waitForSelector('#assetDetail:not([hidden])')
  check(await page.evaluate(() => document.activeElement?.id) === 'mdName', 'Detail: Fokus springt auf den Namen')
  check(await page.getAttribute('.md-ext', 'target') === '_blank' && /noopener/.test(await page.getAttribute('.md-ext', 'rel')), 'Link zu Sketchfab öffnet sicher in neuem Tab')
  await page.keyboard.press('Escape')
  check(await page.isHidden('#assetDetail') && await page.evaluate(() => document.activeElement?.classList.contains('mcard')), 'Esc: zurück zur Liste, Fokus auf der Karte')
  // Ohne Token: Einrichtung direkt im Detail
  await api('/api/assets/token', null, 'DELETE')
  await zeige(page, 'tab-system'); await zeige(page, 'tab-assets')
  await page.reload(); await page.waitForSelector('#chat', { state: 'attached' }); await zeige(page, 'tab-assets')
  await page.fill('#findQ', 'motocross'); await page.click('#findGo')
  await page.waitForSelector('#findGrid .mcard')
  await page.locator('#findGrid .mcard', { hasText: 'Dirt Bike Enduro' }).click()
  await page.waitForSelector('#assetDetail .tokenbox')
  check(/kostenloses Konto/.test(await page.textContent('#assetDetail .tokenbox')) && await page.isDisabled('#assetDetail .go'), 'Ohne Token: Anleitung, Einbauen gesperrt')
  check(await page.getAttribute('#assetDetail .tok-link', 'href') === 'https://sketchfab.com/settings/password' && await page.getAttribute('#assetDetail .tok-link', 'target') === '_blank', 'Token-Link öffnet Sketchfab-Einstellungen in neuem Tab')
  check(await page.getAttribute('#assetDetail .tokenbox input', 'type') === 'password', 'Token-Feld verdeckt')
  for (const scheme of ['light', 'dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-assets-token-${scheme}.png` }) }
  await page.emulateMedia({ colorScheme: 'light' })
  await page.fill('#assetDetail .tokenbox input', SF_TOKEN); await page.click('#assetDetail .tokenbox button')
  await page.waitForSelector('#assetDetail .tokenbox', { state: 'detached' })
  check(await page.isEnabled('#assetDetail .go'), 'Token gespeichert: Einbauen möglich')
  await page.fill('#mdFor', 'als mein Auto')
  for (const scheme of ['light', 'dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-assets-detail-${scheme}.png` }) }
  await page.emulateMedia({ colorScheme: 'light' })
  check(/Token gespeichert/.test(await page.evaluate(() => document.getElementById('sysToken').textContent)), 'System-Reiter zeigt Token-Status')
  const doneBefore = await page.locator('.m.done').count()
  await page.click('#assetDetail .go')
  await page.waitForSelector('.m.user:has-text("Bau das Modell games/schrott-derby/assets/dirt-bike-enduro-450/model.glb")', { timeout: 15000 })
  const sent = await page.locator('.m.user').last().textContent()
  check(/„Dirt Bike Enduro 450“, CC0 von Moto Lena\) ins Spiel ein: als mein Auto\. Nutze loadModel aus src\/kit\/assets\.js/.test(sent), `Einbauen lassen schickt Auftrag an Claude (${sent.slice(0, 160)})`)
  check(await page.locator('.m.info', { hasText: 'Modell „Dirt Bike Enduro 450“' }).count() >= 1, 'Chat meldet den Download')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, doneBefore, { timeout: 15000 })
  check(/an Claude geschickt/.test(await page.textContent('#assetDetail .md-msg')), 'Detail sagt: an Claude geschickt')
  check(await page.isDisabled('#assetDetail .go') && /An Claude geschickt/.test(await page.textContent('#assetDetail .go')), 'Nach dem Senden: Einbauen gesperrt (kein Doppel-Auftrag)')
  // Claude arbeitet gerade → Auftrag landet im Feld statt gesendet
  if (await page.isHidden('#chat')) await page.click('#chatBtn') // in „Aussehen“ ist der Chat zu, bis man ihn holt
  await page.fill('#chatIn', 'LANGSAM'); await page.click('#chatSend'); await page.waitForSelector('#live:not([hidden])')
  await page.fill('#chatIn', '')
  await page.click('#assetDetail .md-back'); await page.locator('#findGrid .mcard', { hasText: 'Dirt Bike Enduro' }).click()
  await page.waitForSelector('#assetDetail .go:not([disabled])')
  await page.click('#assetDetail .go')
  await page.waitForFunction(() => /im Chat-Feld/.test(document.querySelector('#assetDetail .md-msg')?.textContent || ''), null, { timeout: 15000 })
  check((await page.inputValue('#chatIn')).startsWith('Bau das Modell'), 'Während Claude arbeitet: Auftrag steht im Chat-Feld')
  await page.click('#chatStop'); await page.waitForSelector('#live', { state: 'hidden', timeout: 10000 }).catch(() => { })
  await page.fill('#chatIn', '')
  // ---------- Kategorien im Assets-Reiter: Böden suchen, Sofort anwenden, Behalten ----------
  await page.click('#assetDetail .md-back')
  check(await page.locator('#findCats .fchip').count() === 8 && await page.locator('#findCats [aria-pressed=true]').textContent() === 'Alles', 'Kategorie-Leiste mit 8 Einträgen, Alles aktiv')
  await page.click('#findCats .fchip[data-cat="ground"]')
  check((await page.locator('#findIdeas .fchip').allTextContents()).join() === 'Asphalt,Beton,Schotter,Sand' && /Asphalt/.test(await page.getAttribute('#findQ', 'placeholder')), 'Böden: eigene Vorschläge aus dem Spiel')
  await page.fill('#findQ', 'asphalt'); await page.press('#findQ', 'Enter')
  await page.waitForFunction(() => document.querySelector('#findGrid .mcard .kind')?.textContent === 'Boden', null, { timeout: 15000 })
  check(/freie Böden · Poly Haven: \d+ · ambientCG: \d+/.test(await page.textContent('#findStatus')), `Status für Böden (${await page.textContent('#findStatus')})`)
  check((await page.locator('#findGrid .mcard .src').allTextContents()).includes('ambientCG'), 'Karte zeigt ambientCG als Quelle')
  await page.waitForFunction(() => [...document.querySelectorAll('#findGrid img')].slice(0, 2).every(i => i.complete && i.naturalWidth > 0), null, { timeout: 10000 }).catch(() => { })
  await page.evaluate(() => document.getElementById('assetsMain').scrollTop = 0)
  for (const scheme of ['light', 'dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-assets-cat-${scheme}.png` }) }
  await page.emulateMedia({ colorScheme: 'light' })
  await page.locator('#findGrid .mcard', { hasText: 'Asphalt Test' }).click()
  await page.waitForSelector('#assetDetail:not([hidden])')
  check(/Sofort anwenden/.test(await page.textContent('#assetDetail .md-btns')) && /Einbauen lassen/.test(await page.textContent('#assetDetail .md-btns')) && /Nur herunterladen/.test(await page.textContent('#assetDetail .md-btns')), 'Boden-Detail: Sofort anwenden, Einbauen lassen, Nur herunterladen')
  await page.click('#assetDetail button:has-text("Sofort anwenden")')
  await page.waitForFunction(() => /Läuft jetzt im Spiel|ging nicht/.test(document.querySelector('#assetDetail .md-msg')?.textContent || ''), null, { timeout: 20000 })
  check(/Läuft jetzt im Spiel/.test(await page.textContent('#assetDetail .md-msg')), `Sofort anwenden: läuft live (${await page.textContent('#assetDetail .md-msg')})`)
  check(/assets\/asphalt-test\/$/.test(await page.evaluate(() => window.__hub.game().world().ground || '')), 'Boden ist im laufenden Spiel')
  await page.evaluate(() => document.getElementById('assetDetail').scrollTop = 1e4)
  for (const scheme of ['light', 'dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-assets-cat-apply-${scheme}.png` }) }
  await page.emulateMedia({ colorScheme: 'light' })
  await page.click('#assetDetail .md-keep button:has-text("Behalten")')
  await page.waitForSelector(`.m.user:has-text("world.ground: { texture: 'assets/asphalt-test/', tile: 4 }")`, { timeout: 15000 })
  check(/^Trag diesen Boden fest in games\/schrott-derby\/game\.js ein: world\.ground/.test(await page.locator('.m.user').last().textContent()), 'Behalten schickt Claude die Spec-Zeile')
  await page.waitForFunction(() => !document.getElementById('chatSend')?.disabled || document.querySelector('#live')?.hidden, null, { timeout: 15000 }).catch(() => { })
  await page.click('#assetDetail .md-back')
  await page.click('#findCats .fchip[data-cat="all"]')
  const mob = await browser.newPage({ viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true })
  await mob.goto(`http://localhost:${PORT}/`); await mob.waitForSelector('#swHome[open]'); await mob.click('#swHome .play'); await mob.waitForSelector('#chatBtn')
  await mob.waitForFunction(() => window.__hub?.ready, null, {timeout: 90000})
  await mob.evaluate(() => { window.__hub.manual = true })
  await mob.click('#chatBtn')
  check(await mob.waitForFunction(() => document.getElementById('chat').getBoundingClientRect().left < 50, null, { timeout: 5000 }).then(() => true, () => false), 'Handy: Chat klappt auf')
  await mob.waitForTimeout(300)
  check(await mob.$$eval('#chatModes .mode', bs => bs.length === 4 && bs.every(b => { const r = b.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.height >= 36 && b.scrollWidth <= b.clientWidth + 1 })), 'Handy: alle vier Modi passen, nichts abgeschnitten')
  check(await mob.evaluate(() => { const c = document.getElementById('chat').getBoundingClientRect(), t = document.querySelector('.top').getBoundingClientRect(); return Math.abs(c.top - t.bottom) <= 1 && Math.abs(c.right - innerWidth) <= 1 && Math.abs(c.bottom - innerHeight) <= 1 }), 'Handy: Chat sitzt bündig unter der Kopfzeile')
  await mob.screenshot({ path: 'dist/shot-chat-phone.png' })
  await mob.click('#panelBtn')
  check(await mob.evaluate(() => document.getElementById('side').classList.contains('open') && !document.getElementById('chat').classList.contains('open')) && await mob.isVisible('#side #areas'), 'Handy: Werkstatt auf, Chat zu (nur eine Schublade), Bereiche oben')
  await mob.waitForTimeout(300); await mob.screenshot({ path: 'dist/shot-bereiche-handy.png' })
  check(await mob.$$eval('.top button, .top .gtitle', l => l.filter(e => e.offsetParent).every(e => { const r = e.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.height <= 44 })), 'Handy: Kopfzeile passt in eine Reihe')
  check(errors.filter(e => !/Testfehler/.test(e)).length === 0, 'keine Seitenfehler ' + errors.join(' | ').slice(0, 300))
  // ---------- Modus merken über Dienst-Neustart ----------
  // a) Neuer Zustands-Ordner (keine settings.json): Browser bringt den zuletzt gewählten Modus mit
  // b) Alte settings.json ohne „mode“: Wahl bleibt erhalten und wird dem passenden Modus zugeordnet
  for (const [port, pre, ls, want, name] of [[PORT + 1, null, 'gruendlich', 'gruendlich', 'Neuer Ordner: Modus aus dem Browser übernommen'], [PORT + 2, { model: 'opus', effort: 'high', ultracode: false }, 'schnell', 'gruendlich', 'Alte Einstellung ohne Modus: Gründlich erkannt, nicht überschrieben']]) {
    const st2 = `${STATE}-${port}`; rmSync(st2, { recursive: true, force: true })
    if (pre) { require('node:fs').mkdirSync(st2, { recursive: true }); writeFileSync(`${st2}/settings.json`, JSON.stringify(pre)) }
    const s2 = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, ...fx.env, SPIELWERK_PORT: port, SPIELWERK_STATE: st2, SPIELWERK_LAEUFE: st2 + '/laeufe', CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_PRUEFUNG: 'attrappe', SPIELWERK_SKIP_BUILD: '1' }, stdio: ['ignore', 'pipe', 'inherit'] })
    try {
      for (let i = 0; i < 120; i++) { try { if ((await fetch(`http://127.0.0.1:${port}/api/ping`)).ok) break } catch { } await sleep(250) }
      const p2 = await browser.newPage({ viewport: { width: 1440, height: 860 } })
      await p2.addInitScript(m => { try { if (!sessionStorage.getItem('x')) { localStorage.setItem('spielwerk-modus', m); sessionStorage.setItem('x', 1) } } catch { } }, ls)
      await p2.goto(`http://localhost:${port}/`); await p2.waitForSelector('#chatModes .mode')
      const ok = await p2.waitForSelector(`#chatModes [data-mode=${want}][aria-checked=true]`, { timeout: 20000 }).then(() => true, () => false)
      const on = await p2.evaluate(() => document.querySelector('#chatModes [aria-checked=true]')?.dataset.mode || document.getElementById('powerHint').textContent)
      check(ok, `${name} (${on})`)
      if (pre) check(JSON.parse(readFileSync(`${st2}/settings.json`, 'utf8')).effort === 'high', 'Alte Einstellung bleibt in der Datei')
      await p2.close()
    } finally { s2.kill(); await sleep(200); rmSync(st2, { recursive: true, force: true }) }
  }
  await browser.close()
} catch (e) { check(false, 'Ausnahme: ' + e.message) }
srv.kill()
rmSync('games/assets', { recursive: true, force: true }); rmSync('games/__probe__.txt', { force: true }); rmSync('games/__größe__.txt', { force: true })
rmSync(STATE, { recursive: true, force: true })
cleanAssets(); fx.close()
check(readFileSync('CREDITS.md', 'utf8') === CREDITS0, 'CREDITS.md wieder wie vorher')
console.log(fail ? `${fail} FEHLER` : 'DIENST GRÜN'); process.exit(fail ? 1 : 0)
