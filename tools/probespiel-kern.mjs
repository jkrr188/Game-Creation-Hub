// Gemeinsamer Browser-Unterbau für Probespiel (tools/probespiel.mjs) und Spielprüfung (tools/spielpruefung.mjs):
// statischer Server auf dist/hub, Browser starten, ein Spiel im Hub öffnen, den Bot spielen lassen.
//
// Treiber-neutral: alles hinter oeffneSpiel spricht nur über das seite-Objekt
//   { treiber, auswerten(fn, arg) → Promise, bild() → Promise<Buffer> (JPEG q70 des Spiel-Canvas), fehler: string[], schliessen() }
// Zwei Treiber liefern dasselbe seite-Objekt:
//   playwright – Chromium headless, Software-Grafik SwiftShader (hier und in den Tests)
//   electron   – das Electron der Spielwerk-App (node_modules/electron) mit einem versteckten Fenster, gesteuert über
//                tools/pruef-electron.cjs; mit der echten Grafikkarte (Jonis Rechner hat kein Playwright)
// Beendet nie den Prozess – Fehler kommen als Error zurück.
import { createServer } from 'node:http'
import { readFileSync, existsSync, statSync } from 'node:fs'
import { join, extname, resolve, sep, dirname } from 'node:path'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import { spawn } from 'node:child_process'
const require = createRequire(import.meta.url)
const REPO = resolve(dirname(fileURLToPath(import.meta.url)), '..')

const TYPEN = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.png': 'image/png', '.webp': 'image/webp', '.svg': 'image/svg+xml', '.json': 'application/json', '.wasm': 'application/wasm' }

// Statischer Server nur für 127.0.0.1 auf einem freien Port. → { url, close() }
export async function serviereDist(dir) {
  const ROOT = resolve(dir)
  if (!existsSync(join(ROOT, 'index.html'))) throw new Error(`${dir} hat keine index.html – erst „npm run build“.`)
  const srv = createServer((q, s) => {
    let p
    try { p = decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html') } catch { s.writeHead(400); return s.end() }
    const f = resolve(join(ROOT, p))
    if (!f.startsWith(ROOT + sep) || !existsSync(f) || !statSync(f).isFile()) { s.writeHead(404); return s.end() }
    s.writeHead(200, { 'content-type': TYPEN[extname(f)] || 'application/octet-stream' }); s.end(readFileSync(f))
  })
  await new Promise((ok, fehler) => { srv.once('error', fehler); srv.listen(0, '127.0.0.1', ok) })
  return { url: `http://127.0.0.1:${srv.address().port}`, close: () => new Promise(r => { srv.closeAllConnections?.(); srv.close(() => r()) }) }
}

const playwrightDa = () => { try { require.resolve('playwright'); return true } catch { return false } }
// Electron der App (app/start.cjs → electronBin) – null, wenn nicht (vollständig) installiert
const electronProgramm = (env = process.env) => {
  if (env.SPIELWERK_PRUEF_ELECTRON) return existsSync(env.SPIELWERK_PRUEF_ELECTRON) ? resolve(env.SPIELWERK_PRUEF_ELECTRON) : null // Selbsttest: Ersatz-Programm
  try { return require('../app/start.cjs').electronBin(REPO) } catch { return null }
}
// Ein Fenster braucht einen Bildschirm: unter Linux DISPLAY oder WAYLAND_DISPLAY, Windows/macOS haben immer einen
const bildschirmDa = (env, plattform = process.platform) => plattform !== 'linux' || !!(env.DISPLAY || env.WAYLAND_DISPLAY)

// Welcher Prüf-Browser, und geht er? SPIELWERK_PRUEF_TREIBER=playwright|electron erzwingt ihn; sonst Playwright, wenn
// installiert, sonst Electron, wenn da und ein Bildschirm da ist. → { treiber, ok, grund } (grund im Klartext, wenn nicht ok)
export function treiberLage(env = process.env) {
  const w = String(env.SPIELWERK_PRUEF_TREIBER || '').trim().toLowerCase()
  const pw = () => playwrightDa() ? { treiber: 'playwright', ok: true, grund: null } : { treiber: 'playwright', ok: false, grund: 'Playwright ist nicht installiert.' }
  const el = () => {
    if (!electronProgramm(env)) return { treiber: 'electron', ok: false, grund: 'Electron fehlt (node_modules/electron, „npm install“).' }
    if (!bildschirmDa(env)) return { treiber: 'electron', ok: false, grund: 'Electron braucht einen Bildschirm (DISPLAY oder WAYLAND_DISPLAY fehlt).' }
    return { treiber: 'electron', ok: true, grund: null }
  }
  if (w === 'playwright') return pw()
  if (w === 'electron') return el()
  if (playwrightDa()) return pw()
  const e = el()
  return e.ok ? e : { treiber: null, ok: false, grund: `Kein Prüf-Browser: Playwright ist nicht installiert. ${e.grund}` }
}

// → 'playwright' | 'electron' | null (erzwungen gilt immer; ob er geht, sagt treiberLage)
export function treiberWahl(env = process.env) {
  return treiberLage(env).treiber
}

// Software-Grafik (SwiftShader) statt Grafikkarte? Playwright: ja, außer gpu:true. Electron: nein, außer SPIELWERK_PRUEF_GPU=0.
const gpuAus = env => String(env.SPIELWERK_PRUEF_GPU ?? '').trim() === '0'

// Der Prüf-Browser selbst ist schuld (startet nicht, stürzt ab, Grafik geht nicht) – nicht das Spiel. Daran hängt, ob die
// Prüfung „ging nicht“ meldet oder „Startet nicht“ als Mangel des Spiels.
export const browserFehler = text => Object.assign(new Error(text), { browser: true })
// Meldungen ohne Bezug zum Spiel: Schriften und Anfragen, die der Prüf-Browser sperrt
const NEBENSACHE = /fonts\.g|net::ERR_|Failed to load resource/i
const ladeFehler = (fehler, sek) => {
  const echt = fehler.filter(f => !NEBENSACHE.test(f)), absturz = echt.find(f => /^Seite abgestürzt/.test(f))
  const text = `Der Hub ist nach ${sek} s nicht bereit.`
  if (absturz) return browserFehler(absturz)
  return echt.length ? new Error(`${text} ${echt[0].slice(0, 300)}`) : browserFehler(text)
}

// Grafik-Stufen für Electron, von der besten zur sichersten. Start wie die App: nach einem GPU-Absturz merkt sie sich den
// sicheren Modus in <STATE>/app-gpu.json; SPIELWERK_PRUEF_GPU=0 → nur Software-Grafik. Playwright kennt nur eine Stufe.
export function grafikStufen(treiber, env = process.env) {
  if (treiber !== 'electron') return [null]
  if (gpuAus(env)) return ['aus']
  const { gpuMode } = require('../app/policy.cjs')
  let marker = null, electron = ''
  try { marker = JSON.parse(readFileSync(join(stateDir(env), 'app-gpu.json'), 'utf8')) } catch { }
  try { electron = JSON.parse(readFileSync(join(REPO, 'node_modules/electron/package.json'), 'utf8')).version } catch { }
  const start = gpuMode({ env, marker, electron })
  return start === 'full' ? ['full', 'safe', 'aus'] : [start, 'aus']
}
const stateDir = env => env.SPIELWERK_STATE ? resolve(REPO, env.SPIELWERK_STATE) : join(REPO, '.spielwerk')

// Browser starten. → { treiber, gpu, roh, schliessen() }; wirft Error('kein Prüf-Browser: …'), wenn es keinen gibt.
// stufe: Grafik-Stufe für Electron (siehe grafikStufen), signal bricht den Start ab.
// gpu: true = echte Grafikkarte statt SwiftShader. Standard: Playwright ohne, Electron mit (außer SPIELWERK_PRUEF_GPU=0).
export async function starteBrowser({ treiber = treiberWahl(), gpu, stufe, env = process.env, signal } = {}) {
  if (treiber === 'playwright') {
    let chromium
    try { ({ chromium } = require('playwright')) } catch { throw new Error('kein Prüf-Browser: Playwright ist nicht installiert.') }
    gpu = !!gpu
    const args = gpu ? ['--ignore-gpu-blocklist'] : ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
    const roh = await chromium.launch({ args }).catch(e => { throw browserFehler(`Der Prüf-Browser startet nicht: ${String(e?.message || e).split('\n')[0].slice(0, 300)}`) })
    return { treiber, gpu, roh, schliessen: () => roh.close().catch(() => { }) }
  }
  if (treiber === 'electron') return starteElectron({ stufe: stufe || ((gpu ?? !gpuAus(env)) ? grafikStufen('electron', { ...env, SPIELWERK_PRUEF_GPU: '' })[0] : 'aus'), env, signal })
  throw new Error('kein Prüf-Browser: weder Playwright noch Electron gefunden.')
}

// ---------- Electron: Prozess mit tools/pruef-electron.cjs, Befehle als JSON-Zeilen ----------
const ELECTRON_START_MS = 30000, ELECTRON_ENDE_MS = 5000

async function starteElectron({ stufe, env, signal }) {
  const gpu = stufe !== 'aus', bin = electronProgramm(env)
  if (!bin) throw new Error('kein Prüf-Browser: Electron fehlt (node_modules/electron).')
  if (!bildschirmDa(env)) throw new Error('kein Prüf-Browser: Electron braucht einen Bildschirm (DISPLAY oder WAYLAND_DISPLAY).')
  const { sandboxInfo } = require('../app/start.cjs'), { sandboxDecision } = require('../app/policy.cjs')
  const args = [join(REPO, 'tools', 'pruef-electron.cjs'), `--profil=${join(stateDir(env), 'pruef-electron')}`, `--gpu=${stufe}`]
  if (sandboxDecision(sandboxInfo(bin)).noSandbox) args.push('--no-sandbox') // z. B. als root oder ohne Namensräume (wie die App)
  if (process.platform === 'linux' && env.DISPLAY) args.push('--ozone-platform=x11') // wie die App: Vulkan/WebGPU unter X11 erprobt
  const e = { ...env }
  delete e.ELECTRON_RUN_AS_NODE; delete e.NODE_OPTIONS // geerbt → Electron liefe als Node
  const kind = spawn(bin, args, { env: e, cwd: REPO, stdio: ['pipe', 'pipe', 'pipe'] })
  const offen = new Map(), zuhoerer = new Set(), stderr = []
  let nr = 0, weg = null, puffer = ''
  let bereit, bereitFehler
  const start = new Promise((ok, f) => { bereit = ok; bereitFehler = f })
  let endeFertig
  const ende = new Promise(r => { endeFertig = r })
  const vorbei = text => {
    if (weg) return
    weg = text + (stderr.length ? ': ' + stderr.slice(-3).join(' | ') : '')
    for (const p of offen.values()) p.fehler(browserFehler(weg))
    offen.clear(); bereitFehler(new Error(weg)); endeFertig()
  }
  // 'exit', nicht 'close': Kindprozesse von Chromium können die Rohre länger offen halten
  kind.once('exit', (code, signal) => vorbei(`Prüf-Browser (Electron) beendet (${signal || 'Code ' + code})`))
  kind.on('error', f => vorbei(`Electron startet nicht (${f.message})`))
  kind.stdin.on('error', () => { }) // Prozess schon weg: der Fehler kommt über 'exit'
  kind.stderr.setEncoding('utf8')
  kind.stderr.on('data', d => { for (const z of d.split('\n')) if (z.trim()) { stderr.push(z.trim().slice(0, 300)); if (stderr.length > 20) stderr.shift() } })
  kind.stdout.setEncoding('utf8')
  kind.stdout.on('data', d => {
    puffer += d
    let i
    while ((i = puffer.indexOf('\n')) >= 0) {
      const zeile = puffer.slice(0, i); puffer = puffer.slice(i + 1)
      let m
      try { m = JSON.parse(zeile) } catch { continue } // fremde Ausgabe von Electron/Chromium
      if (m.ereignis === 'bereit') bereit(m)
      else if (m.ereignis) for (const z of zuhoerer) z(m)
      else if (offen.has(m.id)) { const p = offen.get(m.id); offen.delete(m.id); m.ok ? p.ok(m.wert) : p.fehler(new Error(m.fehler)) }
    }
  })
  const schicke = b => { if (!weg) kind.stdin.write(JSON.stringify(b) + '\n') }
  const frage = (op, daten = {}) => {
    if (weg) return Promise.reject(browserFehler(weg))
    const id = ++nr
    return new Promise((ok, fehler) => { offen.set(id, { ok, fehler }); schicke({ id, op, ...daten }) })
  }
  let zu = null
  const schliessen = () => zu ||= (async () => {
    if (!weg) schicke({ op: 'ende' })
    const t = setTimeout(() => { try { kind.kill('SIGKILL') } catch { } }, ELECTRON_ENDE_MS) // hängt er, hart beenden
    await ende
    clearTimeout(t)
  })()
  const abbruch = () => bereitFehler(new Error('abgebrochen'))
  if (signal?.aborted) abbruch(); else signal?.addEventListener('abort', abbruch, { once: true })
  const uhr = setTimeout(() => bereitFehler(new Error(`Electron meldet sich nach ${ELECTRON_START_MS / 1000} s nicht`)), ELECTRON_START_MS)
  try { await start } catch (f) {
    clearTimeout(uhr); signal?.removeEventListener('abort', abbruch); await schliessen()
    const rest = stderr.length && !f.message.includes(stderr.at(-1)) ? ' – ' + stderr.slice(-3).join(' | ') : ''
    throw browserFehler(`kein Prüf-Browser: ${f.message}${rest}`)
  }
  clearTimeout(uhr); signal?.removeEventListener('abort', abbruch)
  return { treiber: 'electron', gpu, stufe, roh: { frage, zuhoerer, pid: kind.pid }, schliessen }
}

// Eine Funktion in der Seite ausführen wie page.evaluate: als Text (fn)(arg); Fehler mit ihrer Meldung zurück
function quelltext(fn, arg) {
  const a = arg === undefined ? '' : JSON.stringify(arg)
  return `(async () => { try { return { ok: true, wert: await (${fn})(${a}) } } catch (e) { return { ok: false, fehler: String(e && e.message || e) } } })()`
}

async function oeffneElectron(browser, url, slug, { hash, breite, hoehe, timeoutMs }) {
  const { frage, zuhoerer } = browser.roh
  const fehler = [] // wie Playwright: Ausnahmen und console.error der Seite
  const hoerer = m => { if (m.ereignis === 'fehler') fehler.push(m.text) }
  zuhoerer.add(hoerer)
  let zu = false
  const seite = {
    treiber: 'electron',
    fehler,
    async auswerten(fn, arg) {
      const r = await frage('auswerten', { code: quelltext(fn, arg) })
      if (!r || !r.ok) throw new Error(r?.fehler || 'Auswerten in der Seite ging nicht.')
      return r.wert
    },
    bild: async () => Buffer.from(await frage('bild'), 'base64'),
    async schliessen() {
      if (zu) return
      zu = true
      zuhoerer.delete(hoerer)
      await frage('schliessen').catch(() => { })
    },
  }
  try {
    await frage('oeffnen', {
      url: `${url}/index.html${hash}`, breite, hoehe,
      init: { localStorage: { 'spielwerk-spiel': slug, 'spielwerk-gpu-hinweis': '"aus"' }, sessionStorage: { 'sw-play': slug } },
    })
    const bis = Date.now() + timeoutMs
    for (;;) {
      if (await seite.auswerten(() => !!(window.__hub?.ready || window.__hub?.error))) break
      if (Date.now() > bis || fehler.some(f => /^Seite abgestürzt/.test(f))) throw ladeFehler(fehler, Math.round(timeoutMs / 1000))
      await new Promise(r => setTimeout(r, 200))
    }
  } catch (e) {
    await seite.schliessen()
    throw e
  }
  return seite
}

// Ein Spiel im Hub öffnen und warten, bis der Hub bereit ist (oder einen Fehler meldet).
// → seite { treiber, auswerten(fn, arg), bild(), fehler, schliessen() }. Bei Zeitüberschreitung: Error (Seite ist dann zu).
// hash: Standard „#webgl&q=low“ (Software-Grafik kann kein WebGPU); mit Grafikkarte „#q=low“ (WebGPU erlaubt).
export async function oeffneSpiel(browser, url, slug, { hash, breite = 960, hoehe = 540, timeoutMs = 120000 } = {}) {
  hash ??= browser?.gpu ? '#q=low' : '#webgl&q=low'
  if (browser?.treiber === 'electron') return oeffneElectron(browser, url, slug, { hash, breite, hoehe, timeoutMs })
  if (browser?.treiber !== 'playwright') throw new Error(`Unbekannter Prüf-Treiber: ${browser?.treiber}`)
  const ctx = await browser.roh.newContext({ viewport: { width: breite, height: hoehe } })
  const page = await ctx.newPage()
  const fehler = [] // Fehler der Seite außerhalb des Spiels (Ausnahmen, console.error)
  page.on('pageerror', e => fehler.push(String(e?.message || e)))
  page.on('console', m => { if (m.type() === 'error') fehler.push(m.text()) })
  await page.addInitScript(s => {
    try { localStorage.setItem('spielwerk-spiel', s); sessionStorage.setItem('sw-play', s); localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { }
  }, slug)
  const seite = {
    treiber: 'playwright',
    fehler,
    auswerten: (fn, arg) => page.evaluate(fn, arg),
    async bild() {
      const r = await page.evaluate(() => {
        const c = document.getElementById('c'), b = c?.getBoundingClientRect()
        return b && b.width > 8 && b.height > 8 ? { x: b.left, y: b.top, width: b.width, height: b.height } : null
      })
      const vp = page.viewportSize()
      const clip = r && { x: Math.max(0, r.x), y: Math.max(0, r.y), width: Math.min(r.width, vp.width - Math.max(0, r.x)), height: Math.min(r.height, vp.height - Math.max(0, r.y)) }
      return page.screenshot({ type: 'jpeg', quality: 70, ...(clip && clip.width > 8 && clip.height > 8 ? { clip } : {}) })
    },
    schliessen: () => ctx.close().catch(() => { }),
  }
  try {
    await page.goto(`${url}/index.html${hash}`)
    await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: timeoutMs })
  } catch (e) {
    await seite.schliessen()
    const t = String(e?.message || e)
    throw /timeout/i.test(t) ? ladeFehler(fehler, Math.round(timeoutMs / 1000)) : /crash|closed|disconnected/i.test(t) ? browserFehler(t) : new Error(t)
  }
  return seite
}

// Der Bot spielt (window.__hub.probespiel, schnell und ohne Bild). → Bot-Bericht { ok, grund, schritte, simSek, schrittMs,
// fehler, versetzt, stelle, mission, stufe, calls, tris } oder { abbruch: text }, wenn kein Lauf möglich war.
// beiMitte(jpeg): optional; wird einmal gerufen, sobald der Bot mitteSchritte gespielt hat – mit einem JPEG des Spiel-Canvas
// (ohne HUD), in derselben Aufgabe gemalt und gelesen. Ein Screenshot von außen käme zu spät: der Bot spielt ohne Bild
// in Bruchteilen einer Millisekunde je Schritt weiter, und nach dem Ende baut der Hub das Spiel neu.
export async function probeLauf(seite, { mission, stufe = 'normal', gott = true, maxSchritte = 14400, beiMitte = null, mitteSchritte = 1800, takt = 250 } = {}) {
  const gestartet = await seite.auswerten(([mission, stufe, gott, maxSchritte]) => {
    const H = window.__hub
    const lauf = window.__probeLauf = { fertig: false, ergebnis: null, vorher: H.game(), mitte: false }
    H.probespiel({ mission: mission ?? undefined, stufe, gott, maxSchritte }).then(r => {
      H.stepFrames(1) // ein Bild vom Endstand: daran hängen Zeichenaufrufe und Dreiecke
      const d = H.drawInfo()
      lauf.ergebnis = { ...r, calls: d.calls, tris: d.tris }
    }, e => { lauf.ergebnis = { abbruch: String(e?.message || e) } }).finally(() => { lauf.fertig = true })
    return true
  }, [mission ?? null, stufe, gott, maxSchritte])
  if (!gestartet) return { abbruch: 'Probespiel startet nicht.' }
  let mitteOffen = typeof beiMitte === 'function'
  for (;;) {
    const st = await seite.auswerten(([mitteSchritte, mitteOffen]) => {
      const L = window.__probeLauf, H = window.__hub
      if (L.fertig) { delete window.__probeLauf; return { fertig: true, ergebnis: L.ergebnis } }
      const a = H.game()
      // Bild der Mitte: nur zwischen zwei Bot-Abschnitten (dann läuft hier dieser Code) und erst im Spiel des Bots
      if (mitteOffen && a && a !== L.vorher && (a.g?.time || 0) * 60 >= mitteSchritte) {
        H.stepFrames(0) // malt den Stand, ohne zu simulieren
        let url = null
        try { url = document.getElementById('c').toDataURL('image/jpeg', 0.7) } catch { }
        return { fertig: false, mitte: true, url: url && url.length > 2000 ? url : null }
      }
      return { fertig: false }
    }, [mitteSchritte, mitteOffen])
    if (st.fertig) return st.ergebnis
    if (st.mitte) { mitteOffen = false; if (st.url) await beiMitte(Buffer.from(st.url.slice(st.url.indexOf(',') + 1), 'base64')) }
    await new Promise(r => setTimeout(r, takt))
  }
}
