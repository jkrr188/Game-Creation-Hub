// Spielwerk-App: eigenes Fenster (Electron/Chromium) für den lokalen Hub, mit voller GPU-Leistung.
// Start über app/start.cjs (Sandbox-/X11-/PRIME-Entscheidung), Regeln in policy.cjs.
'use strict'
const { app, BrowserWindow, Menu, shell, ipcMain, screen, session } = require('electron')
const fs = require('node:fs'), path = require('node:path')
const { linkAction, isAppUrl, permissionOk, gpuSwitches, gpuMode, gpuBroken, sanitizeWindowState, crashReloadOk, blankImage } = require('./policy.cjs')

const REPO = path.resolve(__dirname, '..'), STATE = process.env.SPIELWERK_STATE ? path.resolve(REPO, process.env.SPIELWERK_STATE) : path.join(REPO, '.spielwerk')
const PORT = Number((process.argv.find(a => a.startsWith('--spielwerk-port=')) || '').split('=')[1] || process.env.SPIELWERK_PORT || 5178)
const URL_START = `http://localhost:${PORT}/`
const readJson = f => { try { return JSON.parse(fs.readFileSync(path.join(STATE, f), 'utf8')) } catch { return null } }
const writeJson = (f, v) => { try { fs.mkdirSync(STATE, { recursive: true }); fs.writeFileSync(path.join(STATE, f), JSON.stringify(v)) } catch { } }
// Zeichen für app/start.cjs: „Fenster ist da“ (sonst nimmt das Startskript nach 25 s Chrome)
const READY = process.env.SPIELWERK_READY || path.join(STATE, 'app-ready')
const markReady = () => { try { fs.mkdirSync(path.dirname(READY), { recursive: true }); fs.writeFileSync(READY, JSON.stringify({ at: Date.now(), pid: process.pid })) } catch { } }

app.setName('Spielwerk')
process.env.CHROME_DESKTOP = 'spielwerk.desktop' // Wayland-App-ID → Dock zeigt das Spielwerk-Symbol
// Eigenes Profil im Repo (wie das frühere Chrome-App-Fenster), normales Surfen bleibt unberührt
try { app.setPath('userData', path.join(STATE, 'app-profile')) } catch { }

// ---------- GPU: vor „ready“ ----------
const MODE = gpuMode({ env: process.env, argv: process.argv, marker: readJson('app-gpu.json'), electron: process.versions.electron })
for (const [k, v] of gpuSwitches(MODE)) v === undefined ? app.commandLine.appendSwitch(k) : app.commandLine.appendSwitch(k, v)

// ---------- Nur ein Fenster: zweiter Doppelklick holt das vorhandene nach vorn ----------
if (!app.requestSingleInstanceLock()) { app.exit(0) } else {
  let win = null
  app.on('second-instance', () => { if (!win) return; if (win.isMinimized()) win.restore(); win.show(); win.focus(); markReady() })

  // Stürzt die GPU mit Vulkan/WebGPU wiederholt ab → einmal ohne diese Extras neu starten (Fenster kommt sicher).
  let gpuCrashes = 0, relaunching = false
  const relaunchSafe = why => {
    if (relaunching || MODE !== 'full') return
    relaunching = true
    writeJson('app-gpu.json', { safe: true, at: Date.now(), electron: process.versions.electron, reason: why })
    console.error(`${why} – starte im sicheren Grafik-Modus neu.`)
    app.relaunch({ args: [...process.argv.slice(1).filter(a => a !== '--spielwerk-safe-gpu'), '--spielwerk-safe-gpu'] })
    app.exit(0)
  }
  // Von Hand umschalten (System-Reiter / GPU-Hinweis): 'safe' = ohne Vulkan-Extras, 'full' = wieder volle Grafik
  const relaunchFull = () => {
    if (relaunching || MODE !== 'safe') return
    relaunching = true
    try { fs.rmSync(path.join(STATE, 'app-gpu.json'), { force: true }) } catch { }
    app.relaunch({ args: process.argv.slice(1).filter(a => a !== '--spielwerk-safe-gpu') })
    app.exit(0)
  }
  app.on('child-process-gone', (_e, d) => {
    if (d.type !== 'GPU' || d.reason === 'clean-exit') return
    if (++gpuCrashes >= 2) relaunchSafe(`GPU-Prozess ${gpuCrashes}× abgestürzt (${d.reason})`)
  })

  // Infos für den Hub (System-Reiter, GPU-Hinweis). Nur für die eigene Seite.
  const fromApp = e => isAppUrl(e.senderFrame?.url || '', PORT)
  const info = () => ({ app: 'Spielwerk-App', version: app.getVersion(), electron: process.versions.electron, chrome: process.versions.chrome, gpuMode: MODE, sandbox: !app.commandLine.hasSwitch('no-sandbox') })
  ipcMain.on('spielwerk:info', e => { e.returnValue = fromApp(e) ? info() : null })
  ipcMain.handle('spielwerk:gpu', async e => {
    if (!fromApp(e)) return null
    let devices = []
    try { const g = await app.getGPUInfo('basic'); devices = (g.gpuDevice || []).map(d => ({ vendorId: d.vendorId, deviceId: d.deviceId, active: !!d.active })) } catch { }
    return { status: app.getGPUFeatureStatus(), devices }
  })
  ipcMain.handle('spielwerk:gpu-mode', (e, want) => {
    if (!fromApp(e)) return false
    if (want === 'safe' && MODE === 'full') { setTimeout(() => relaunchSafe('Sicherer Grafik-Modus (von Hand)'), 50); return true }
    if (want === 'full' && MODE === 'safe') { setTimeout(relaunchFull, 50); return true }
    return false
  })
  // Lebenszeichen der Seite: der Hub hat gezeichnet (zwei Bildwechsel). Fehlt es im Modus 'full',
  // bleibt das Fenster vermutlich schwarz/leer (Vulkan/ANGLE-Vulkan unter PRIME) → sicher neu starten.
  let pageAlive = false
  ipcMain.on('spielwerk:ready', e => {
    if (!fromApp(e) || pageAlive) return
    pageAlive = true
    // Einmal nachsehen, ob das Fenster wirklich etwas zeigt (ganz einfarbig = kaputt)
    setTimeout(async () => {
      if (MODE !== 'full' || !win || win.isDestroyed() || !win.isVisible() || win.isMinimized()) return
      try {
        const img = await win.webContents.capturePage()
        const { width, height } = img.getSize()
        if (blankImage(img.toBitmap(), width, height)) relaunchSafe('Fenster zeigt nichts (einfarbig)')
      } catch { }
    }, 1500)
  })

  // Navigations-Sperre für JEDES Fenster/jeden Rahmen: im Fenster nur localhost:PORT, http(s) sonst im
  // System-Browser, alles andere nie. Neue Fenster gibt es nie (der Hub braucht keine).
  const guard = (e, url) => {
    const a = linkAction(url, PORT)
    if (a === 'allow') return
    e.preventDefault()
    if (a === 'external') shell.openExternal(url).catch(() => { })
  }
  app.on('web-contents-created', (_e, c) => {
    c.on('will-navigate', guard)
    c.on('will-redirect', guard)
    c.on('will-frame-navigate', e => { if (!e.isMainFrame && !isAppUrl(e.url, PORT)) e.preventDefault() }) // Unterrahmen: nur eigene Seite
    c.on('will-attach-webview', e => e.preventDefault())
    c.setWindowOpenHandler(({ url }) => {
      const a = linkAction(url, PORT)
      if (a === 'external') shell.openExternal(url).catch(() => { })
      else if (a === 'allow' && !c.isDestroyed()) c.loadURL(url).catch(() => { }) // eigene Seite: im selben Fenster
      return { action: 'deny' }
    })
  })

  function createWindow() {
    const st = sanitizeWindowState(readJson('app-window.json'), screen.getAllDisplays())
    win = new BrowserWindow({
      title: 'Spielwerk', icon: path.join(__dirname, 'icon.png'), backgroundColor: '#18201d', show: false,
      width: st.width, height: st.height, x: st.x, y: st.y, minWidth: 640, minHeight: 420, autoHideMenuBar: true,
      webPreferences: { preload: path.join(__dirname, 'preload.cjs'), contextIsolation: true, nodeIntegration: false, sandbox: true, webSecurity: true, backgroundThrottling: false, spellcheck: false },
    })
    win.removeMenu()
    if (st.maximized) win.maximize()
    if (st.fullscreen) win.setFullScreen(true)
    win.once('ready-to-show', () => { win.show(); markReady() })
    setTimeout(() => { if (win && !win.isDestroyed() && !win.isVisible()) win.show(); markReady() }, 4000)
    const wc = win.webContents
    const crashes = [] // Zeitpunkte der Seiten-Abstürze (höchstens 3× pro Minute neu laden)

    // Tasten ohne Menü: F11 Vollbild, Strg+Umschalt+I Entwickler-Werkzeuge, F5 neu laden, Strg +/−/0 Zoom
    wc.on('before-input-event', (e, i) => {
      if (i.type !== 'keyDown' || i.isAutoRepeat) return
      const ctrl = i.control || i.meta
      if (i.key === 'F11' && !ctrl && !i.alt) { win.setFullScreen(!win.isFullScreen()); e.preventDefault() }
      else if (ctrl && i.shift && !i.alt && i.code === 'KeyI') { wc.toggleDevTools(); e.preventDefault() }
      else if (i.key === 'F5' && !i.alt) { if (!isAppUrl(wc.getURL(), PORT)) { crashes.length = 0; wc.loadURL(URL_START).catch(() => { }) } else ctrl ? wc.reloadIgnoringCache() : wc.reload(); e.preventDefault() }
      else if (ctrl && !i.alt && (i.key === '+' || i.key === '=')) { wc.setZoomLevel(Math.min(wc.getZoomLevel() + 0.5, 3)); e.preventDefault() }
      else if (ctrl && !i.alt && i.key === '-') { wc.setZoomLevel(Math.max(wc.getZoomLevel() - 0.5, -3)); e.preventDefault() }
      else if (ctrl && !i.alt && i.key === '0') { wc.setZoomLevel(0); e.preventDefault() }
    })

    // Dienst noch nicht da (App direkt gestartet)? Jede Sekunde neu versuchen, bis zu 2 Minuten.
    let tries = 0
    wc.on('did-fail-load', (_e, code, _d, url, main) => { if (main && code !== -3 && isAppUrl(url || URL_START, PORT) && tries++ < 120) setTimeout(() => { if (!win.isDestroyed()) win.loadURL(URL_START).catch(() => { }) }, 1000) })
    wc.on('render-process-gone', (_e, d) => {
      if (d.reason === 'clean-exit' || win.isDestroyed()) return
      if (crashReloadOk(crashes)) { setTimeout(() => { if (!win.isDestroyed()) win.reload() }, 800); return }
      console.error(`Seite ${crashes.length}× in einer Minute abgestürzt (${d.reason}) – lade nicht mehr neu.`)
      if (d.reason !== 'oom' && MODE === 'full') return relaunchSafe(`Seite stürzt wiederholt ab (${d.reason})`)
      const msg = '<!doctype html><meta charset="utf-8"><title>Spielwerk</title><body style="background:#18201d;color:#e8efe9;font:16px system-ui;display:grid;place-items:center;height:100vh;margin:0"><div style="max-width:34em"><h2>Spielwerk ist mehrmals abgestürzt</h2><p>Das Spiel braucht vermutlich zu viel Speicher oder Grafik. Drück <b>F5</b>, um es nochmal zu versuchen, und stell danach unter Ansicht eine niedrigere Grafikstufe ein.</p></div>'
      win.loadURL('data:text/html;charset=utf-8,' + encodeURIComponent(msg)).catch(() => { })
    })
    wc.once('did-finish-load', () => {
      // GPU still auf Software gefallen (z. B. Vulkan-Treiber kaputt)? Einmal ohne Extras neu starten.
      setTimeout(() => { if (gpuBroken(app.getGPUFeatureStatus())) relaunchSafe('GPU aus (nur Software)') }, 3000)
      // Kein Lebenszeichen der Seite nach 20 s (Fenster schwarz/eingefroren)? Ebenfalls sicher neu starten.
      setTimeout(() => { if (!pageAlive && win && !win.isDestroyed() && win.isVisible() && !win.isMinimized()) relaunchSafe('Fenster bleibt leer (kein Lebenszeichen der Seite)') }, 20000)
    })
    win.loadURL(URL_START).catch(() => { })

    // Größe/Position merken
    let t = null
    const save = () => { clearTimeout(t); t = setTimeout(saveNow, 400) }
    const saveNow = () => { if (!win || win.isDestroyed()) return; const b = win.getNormalBounds(); writeJson('app-window.json', { ...b, maximized: win.isMaximized(), fullscreen: win.isFullScreen() }) }
    for (const ev of ['resize', 'move', 'maximize', 'unmaximize', 'enter-full-screen', 'leave-full-screen']) win.on(ev, save)
    win.on('close', () => { clearTimeout(t); saveNow() })
    win.on('closed', () => { win = null })
  }

  app.whenReady().then(() => {
    Menu.setApplicationMenu(null)
    const s = session.defaultSession
    s.setPermissionRequestHandler((wc, perm, cb, d) => cb(permissionOk(perm, d?.requestingUrl || wc.getURL(), PORT)))
    s.setPermissionCheckHandler((_wc, perm, origin) => permissionOk(perm, origin || '', PORT))
    createWindow()
  })
  // Fenster zu → App aus. Der lokale Dienst läuft weiter (beendet sich nach 45 min Leerlauf selbst,
  // nie während Claude arbeitet), ein laufender Auftrag wird nicht abgebrochen.
  app.on('window-all-closed', () => app.quit())
}
