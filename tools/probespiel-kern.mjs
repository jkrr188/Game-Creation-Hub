// Gemeinsamer Browser-Unterbau für Probespiel (tools/probespiel.mjs) und Spielprüfung (tools/spielpruefung.mjs):
// statischer Server auf dist/hub, Browser starten, ein Spiel im Hub öffnen, den Bot spielen lassen.
//
// Treiber-neutral: alles hinter oeffneSpiel spricht nur über das seite-Objekt
//   { treiber, auswerten(fn, arg) → Promise, bild() → Promise<Buffer> (JPEG q70 des Spiel-Canvas), fehler: string[], schliessen() }
// Heute gibt es den Treiber Playwright (Chromium headless, Software-Grafik SwiftShader). Ein zweiter Treiber (Electron)
// liefert dasselbe seite-Objekt. Beendet nie den Prozess – Fehler kommen als Error zurück.
import { createServer } from 'node:http'
import { readFileSync, existsSync, statSync } from 'node:fs'
import { join, extname, resolve, sep } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)

const TYPEN = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.jpg': 'image/jpeg', '.png': 'image/png', '.webp': 'image/webp', '.svg': 'image/svg+xml', '.json': 'application/json', '.wasm': 'application/wasm' }
const TREIBER = ['playwright', 'electron']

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

// Welcher Prüf-Browser? SPIELWERK_PRUEF_TREIBER=playwright|electron erzwingt ihn, sonst Playwright, wenn installiert.
// → 'playwright' | 'electron' | null
export function treiberWahl(env = process.env) {
  const w = String(env.SPIELWERK_PRUEF_TREIBER || '').trim().toLowerCase()
  if (TREIBER.includes(w)) return w
  return playwrightDa() ? 'playwright' : null
}

// Browser starten. → { treiber, roh, schliessen() }; wirft Error('kein Prüf-Browser: …'), wenn es keinen gibt.
// gpu: true = echte Grafikkarte statt SwiftShader (nur sinnvoll auf einem Rechner mit GPU).
export async function starteBrowser({ treiber = treiberWahl(), gpu = false } = {}) {
  if (treiber === 'playwright') {
    let chromium
    try { ({ chromium } = require('playwright')) } catch { throw new Error('kein Prüf-Browser: Playwright ist nicht installiert.') }
    const args = gpu ? ['--ignore-gpu-blocklist'] : ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
    const roh = await chromium.launch({ args })
    return { treiber, roh, schliessen: () => roh.close().catch(() => { }) }
  }
  if (treiber === 'electron') throw new Error('kein Prüf-Browser: der Electron-Treiber ist noch nicht eingebaut.')
  throw new Error('kein Prüf-Browser: weder Playwright noch Electron gefunden.')
}

// Ein Spiel im Hub öffnen und warten, bis der Hub bereit ist (oder einen Fehler meldet).
// → seite { treiber, auswerten(fn, arg), bild(), fehler, schliessen() }. Bei Zeitüberschreitung: Error (Seite ist dann zu).
export async function oeffneSpiel(browser, url, slug, { hash = '#webgl&q=low', breite = 960, hoehe = 540, timeoutMs = 120000 } = {}) {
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
    throw new Error(/timeout/i.test(String(e?.message)) ? `Der Hub ist nach ${Math.round(timeoutMs / 1000)} s nicht bereit.` : String(e?.message || e))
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
