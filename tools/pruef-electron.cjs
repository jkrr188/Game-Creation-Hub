// Electron-Hauptskript des Prüf-Treibers (tools/probespiel-kern.mjs, treiber 'electron'): ein verstecktes Fenster,
// gesteuert über JSON-Zeilen auf stdin/stdout. Für Rechner ohne Playwright (Joni) – dort mit der echten Grafikkarte.
//
//   electron tools/pruef-electron.cjs --profil=<STATE>/pruef-electron [--gpu=full|safe|off|aus] [--no-sandbox]
//
// Befehle (stdin, eine Zeile je Befehl):
//   {id, op:'oeffnen', url, init:{sessionStorage:{k:v}, localStorage:{k:v}}, breite, hoehe}  Fenster (neu) laden
//   {id, op:'auswerten', code}   webContents.executeJavaScript(code) → Ergebnis als JSON
//   {id, op:'bild'}              Bildschirmfoto des Spiel-Canvas (#c) → JPEG q70, base64
//   {id, op:'schliessen'}        Fenster zu (Prozess bleibt)
//   {op:'ende'}                  Programm beenden
// Antworten (stdout): {id, ok:true, wert} | {id, ok:false, fehler}. Ereignisse: {ereignis:'bereit'},
// {ereignis:'fehler', text} (Konsolenfehler, Absturz der Seite, Fehler im Vorlade-Skript).
// Sicherheit: kein Node in der Seite, contextIsolation, Sandbox laut Aufrufer; geladen wird nur die eine 127.0.0.1-Adresse
// aus 'oeffnen' – jede andere Anfrage, Navigation oder jedes neue Fenster wird gesperrt. Eigenes Profil, nie das der App.
'use strict'
// Dieselbe Datei läuft auch als Vorlade-Skript im Prüf-Fenster (Renderer mit Sandbox, kein Node): dort füllt sie nur den
// Speicher der Seite, bevor deren Skripte laufen. Die Werte kommen über --sw-init=<JSON, URI-kodiert>.
if (process.type === 'renderer') vorladen()
else haupt()

function vorladen() {
  try {
    const a = process.argv.find(x => x.startsWith('--sw-init='))
    const init = a ? JSON.parse(decodeURIComponent(a.slice('--sw-init='.length))) : {}
    for (const art of ['localStorage', 'sessionStorage'])
      for (const [k, v] of Object.entries(init[art] || {})) window[art].setItem(k, String(v))
  } catch { /* Speicher gesperrt: die Seite startet dann ohne Vorgaben */ }
}

function haupt() {
  const { app, BrowserWindow, session } = require('electron')
  const path = require('node:path')
  const { gpuSwitches } = require('../app/policy.cjs')

  const arg = name => (process.argv.find(a => a.startsWith(`--${name}=`)) || '').slice(name.length + 3)
  const PROFIL = arg('profil')
  // full | safe | off = Grafik-Modus der App (app/policy.cjs), aus = Software-Grafik ohne Grafikkarte
  const STUFE = ['full', 'safe', 'off', 'aus'].includes(arg('gpu')) ? arg('gpu') : 'full', GPU = STUFE !== 'aus'

  if (PROFIL) app.setPath('userData', path.resolve(PROFIL))
  // Wie die App: volle Grafik (WebGPU/Vulkan) und kein Drosseln im Hintergrund – das Fenster ist ja nie zu sehen.
  // Ohne GPU (SPIELWERK_PRUEF_GPU=0, z. B. Server ohne Grafikkarte): Software-Grafik wie der Playwright-Treiber.
  for (const [k, v] of gpuSwitches(GPU ? STUFE : 'off')) v === undefined ? app.commandLine.appendSwitch(k) : app.commandLine.appendSwitch(k, v)
  if (!GPU) for (const [k, v] of [['use-gl', 'angle'], ['use-angle', 'swiftshader'], ['enable-unsafe-swiftshader'], ['ignore-gpu-blocklist']]) v === undefined ? app.commandLine.appendSwitch(k) : app.commandLine.appendSwitch(k, v)
  app.commandLine.appendSwitch('autoplay-policy', 'user-gesture-required') // Ton nur nach Klick – die Prüfung klickt nie
  app.disableDomainBlockingFor3DAPIs?.() // ein Absturz der GPU sperrt WebGL sonst für alle folgenden Prüfungen

  const sende = o => { try { process.stdout.write(JSON.stringify(o) + '\n') } catch { } }
  const meldeFehler = text => sende({ ereignis: 'fehler', text: String(text).slice(0, 2000) })

  let win = null, erlaubt = null // erlaubt: Ursprung (http://127.0.0.1:port) der geöffneten Seite

  function schliesseFenster() {
    const w = win; win = null
    if (w && !w.isDestroyed()) w.destroy()
  }

  // Nur die eigene Adresse: 127.0.0.1 mit genau dem Port aus 'oeffnen'
  function eigene(url) {
    try { const u = new URL(url); return !!erlaubt && u.origin === erlaubt && u.protocol === 'http:' && u.hostname === '127.0.0.1' } catch { return false }
  }

  async function oeffnen({ url, init = {}, breite = 960, hoehe = 540 }) {
    const u = new URL(url)
    if (u.protocol !== 'http:' || u.hostname !== '127.0.0.1') throw new Error(`nur http://127.0.0.1 erlaubt, nicht ${u.origin}`)
    schliesseFenster()
    erlaubt = u.origin
    const w = win = new BrowserWindow({
      show: false, paintWhenInitiallyHidden: true, width: breite, height: hoehe, useContentSize: true, resizable: false,
      backgroundColor: '#000000', title: 'Spielwerk-Prüfung',
      webPreferences: {
        contextIsolation: true, nodeIntegration: false, sandbox: true,
        // Vor jedem Skript der Seite den Speicher füllen (wie Playwrights addInitScript): diese Datei als Vorlade-Skript.
        // (Das DevTools-Protokoll geht hier nicht: Page.enable hängt in einem Fenster, das noch nichts geladen hat.)
        preload: __filename, additionalArguments: [`--sw-init=${encodeURIComponent(JSON.stringify(init || {}))}`], backgroundThrottling: false, spellcheck: false, webgl: true },
    })
    const wc = w.webContents
    wc.setWindowOpenHandler(() => ({ action: 'deny' }))
    wc.on('will-navigate', (e, ziel) => { if (!eigene(ziel)) e.preventDefault() })
    wc.on('will-redirect', (e, ziel) => { if (!eigene(ziel)) e.preventDefault() })
    wc.on('console-message', function (e) {
      // Electron ≥ 35: alles im Ereignis-Objekt (level 'error'); ältere: (event, level 0..3, message). Nur ein benannter
      // Parameter – sonst warnt Electron bei jeder Meldung, die alte Form sei veraltet.
      const neu = e && typeof e === 'object' && typeof e.level === 'string'
      const lvl = neu ? e.level : arguments[1], msg = neu ? e.message : arguments[2]
      if (lvl === 'error' || lvl === 3) meldeFehler(msg)
    })
    wc.on('render-process-gone', (_e, d) => meldeFehler(`Seite abgestürzt (${d?.reason || 'unbekannt'})`))
    wc.on('preload-error', (_e, p, err) => meldeFehler(`Vorlade-Skript ${p}: ${err?.message || err}`))
    await w.loadURL(url)
    return true
  }

  async function bild() {
    if (!win || win.isDestroyed()) throw new Error('kein Fenster offen')
    const wc = win.webContents
    // capturePage nimmt das zuletzt gezeigte Bild – erst zwei neue Bilder abwarten (wie Playwrights Screenshot), sonst kommt
    // z. B. noch der Ladebildschirm. Höchstens 5 s: mit Software-Grafik dauert ein Bild hier bis zu 1 s.
    await wc.executeJavaScript(`new Promise(r => { requestAnimationFrame(() => requestAnimationFrame(() => r(true))); setTimeout(() => r(false), 5000) })`)
    const r = await wc.executeJavaScript(`(() => { const c = document.getElementById('c'), b = c && c.getBoundingClientRect()
      return b && b.width > 8 && b.height > 8 ? { x: b.left, y: b.top, width: b.width, height: b.height } : null })()`)
    const [vb, vh] = win.getContentSize()
    let rect
    if (r) {
      const x = Math.max(0, Math.floor(r.x)), y = Math.max(0, Math.floor(r.y))
      const width = Math.min(Math.round(r.width), vb - x), height = Math.min(Math.round(r.height), vh - y)
      if (width > 8 && height > 8) rect = { x, y, width, height }
    }
    let img = await wc.capturePage(rect)
    if (img.isEmpty()) {
      // Manche Systeme malen ein nie gezeigtes Fenster nicht: dann über das DevTools-Protokoll (malt selbst ein Bild)
      const clip = rect ? { ...rect, scale: 1 } : undefined
      if (!wc.debugger.isAttached()) wc.debugger.attach('1.3')
      const { data } = await wc.debugger.sendCommand('Page.captureScreenshot', { format: 'jpeg', quality: 70, ...(clip ? { clip } : {}) })
      return data
    }
    const s = img.getSize()
    if (rect && s.width !== rect.width) img = img.resize({ width: rect.width, height: rect.height }) // HiDPI: Bild in CSS-Pixeln
    return img.toJPEG(70).toString('base64')
  }

  async function befehl(b) {
    switch (b.op) {
      case 'oeffnen': return oeffnen(b)
      case 'auswerten': {
        if (!win || win.isDestroyed()) throw new Error('kein Fenster offen')
        const wert = await win.webContents.executeJavaScript(String(b.code), true)
        return wert === undefined ? null : wert
      }
      case 'bild': return bild()
      case 'schliessen': schliesseFenster(); return true
      default: throw new Error(`unbekannter Befehl ${b.op}`)
    }
  }

  let ende = false
  function beende() { if (ende) return; ende = true; schliesseFenster(); app.exit(0) }

  app.on('window-all-closed', () => { }) // Fenster zu heißt nicht Programm zu – das sagt nur 'ende' oder stdin-Ende
  app.on('web-contents-created', (_e, wc) => wc.setWindowOpenHandler(() => ({ action: 'deny' })))

  app.whenReady().then(() => {
    // Keine fremden Adressen: jede Anfrage außer der eigenen Seite wird abgelehnt (data:/blob: bleiben, sie gehen nicht ins Netz)
    session.defaultSession.webRequest.onBeforeRequest((d, cb) => {
      const p = (d.url.split(':')[0] || '').toLowerCase()
      cb({ cancel: !(p === 'data' || p === 'blob' || p === 'devtools' || eigene(d.url)) })
    })
    session.defaultSession.setPermissionRequestHandler((_wc, _p, cb) => cb(false))
    let puffer = ''
    process.stdin.setEncoding('utf8')
    process.stdin.on('data', d => {
      puffer += d
      let i
      while ((i = puffer.indexOf('\n')) >= 0) {
        const zeile = puffer.slice(0, i).trim(); puffer = puffer.slice(i + 1)
        if (!zeile) continue
        let b
        try { b = JSON.parse(zeile) } catch { meldeFehler('unlesbarer Befehl'); continue }
        if (b.op === 'ende') { beende(); return }
        befehl(b).then(wert => sende({ id: b.id, ok: true, wert }), e => sende({ id: b.id, ok: false, fehler: String(e?.message || e) }))
      }
    })
    process.stdin.on('end', beende)
    sende({ ereignis: 'bereit', electron: process.versions.electron, gpu: GPU, stufe: STUFE })
  })
}
