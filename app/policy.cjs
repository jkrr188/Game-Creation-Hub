// Spielwerk-App: reine Regeln ohne Electron (getestet in tests/app.mjs).
'use strict'

// ---------- Was darf im Fenster laden? Nur der lokale Dienst auf genau diesem Port. ----------
const LOCAL_HOSTS = new Set(['localhost', '127.0.0.1'])
function parse(url) { try { return new URL(String(url)) } catch { return null } }
function isAppUrl(url, port) {
  const u = parse(url)
  return !!u && u.protocol === 'http:' && LOCAL_HOSTS.has(u.hostname) && u.port === String(port) && !u.username && !u.password
}
// Was darf an den normalen Browser gehen? Nur http(s) – nie file:, javascript:, data: usw.
function isExternalOk(url) {
  const u = parse(url)
  return !!u && (u.protocol === 'https:' || u.protocol === 'http:') && !u.username && !u.password
}
// Entscheidung für einen Link/Seitenwechsel: 'allow' (im Fenster), 'external' (System-Browser), 'deny'.
function linkAction(url, port) {
  if (isAppUrl(url, port)) return 'allow'
  if (isExternalOk(url)) return 'external'
  return 'deny'
}
// Rechte, die das Spiel braucht (Vollbild, Maus fangen, Kopieren). Alles andere: nein.
const PERMISSIONS = new Set(['fullscreen', 'pointerLock', 'keyboardLock', 'clipboard-sanitized-write'])
function permissionOk(permission, requestingUrl, port) {
  return PERMISSIONS.has(permission) && isAppUrl(requestingUrl, port)
}

// ---------- Sandbox (Linux) ----------
// Chromium braucht entweder Benutzer-Namensräume oder ein chrome-sandbox-Hilfsprogramm, das root gehört
// und SUID hat (4755). Ubuntu 23.10+ sperrt per AppArmor die Namensräume für Programme ohne eigenes Profil
// (kernel.apparmor_restrict_unprivileged_userns=1) – Electron aus node_modules hat keins, und npm kann
// chrome-sandbox nicht root-eigen machen. Dann startet Electron gar nicht („SUID sandbox helper … not
// configured correctly“). Nur in genau diesem Fall: --no-sandbox. Schutz bleibt: das Fenster lädt nur
// http://localhost:PORT (Navigations-Sperre in main.cjs), alles andere geht an den System-Browser.
// info: { platform, uid, sandboxStat: {uid, mode} | null, restrictUserns: '0'|'1'|null,
//         usernsClone: '0'|'1'|null, maxUserns: number|null }
function sandboxDecision(info) {
  if (info.platform !== 'linux') return { noSandbox: false, why: 'kein Linux' }
  if (info.uid === 0) return { noSandbox: true, why: 'läuft als root (Chromium verlangt dann --no-sandbox)' }
  const st = info.sandboxStat
  if (st && st.uid === 0 && (st.mode & 0o4000) && (st.mode & 0o777) === 0o755) return { noSandbox: false, why: 'chrome-sandbox ist eingerichtet (root, 4755)' }
  const userns = info.restrictUserns !== '1' && info.usernsClone !== '0' && !(info.maxUserns === 0)
  if (userns) return { noSandbox: false, why: 'Namensräume erlaubt' }
  const what = info.restrictUserns === '1' ? 'AppArmor sperrt Namensräume' : info.usernsClone === '0' ? 'Namensräume aus (unprivileged_userns_clone=0)' : 'Namensräume aus (max_user_namespaces=0)'
  return { noSandbox: true, why: `${what} und chrome-sandbox ist nicht root/4755` }
}

// ---------- GPU-Schalter ----------
// mode: 'full' (Standard: WebGPU + Vulkan), 'safe' (nach wiederholtem GPU-Absturz), 'off' (SPIELWERK_GPU_FLAGS=off)
// Chromium 156 (Electron 45) unter Linux: WebGPU läuft über Vulkan. VulkanFromANGLE/DefaultANGLEVulkan
// lassen WebGL/Anzeige ebenfalls über Vulkan laufen, wenn ein Vulkan-Treiber da ist (sonst bleibt ANGLE
// auf OpenGL, WebGPU dann über GL-Interop). Bewusst KEIN --use-angle=vulkan: ohne Vulkan fällt damit
// die ganze GPU still auf Software zurück (getestet). Stürzt die GPU ab oder bleibt sie aus, startet
// main.cjs einmal im Modus 'safe' neu.
function gpuSwitches(mode, platform = process.platform) {
  const sw = [
    ['ignore-gpu-blocklist'], ['enable-gpu-rasterization'], ['force_high_performance_gpu'],
    ['disable-renderer-backgrounding'], ['disable-background-timer-throttling'], ['disable-backgrounding-occluded-windows'],
  ]
  if (mode === 'off') return sw.filter(([k]) => k.startsWith('disable-'))
  if (mode === 'safe') return [...sw, ['enable-unsafe-webgpu']]
  sw.push(['enable-unsafe-webgpu'])
  if (platform === 'linux') sw.push(['enable-features', 'Vulkan,VulkanFromANGLE,DefaultANGLEVulkan'])
  return sw
}
// Läuft die GPU im Modus 'full' gar nicht (alles Software)? Dann lieber sicher neu starten.
function gpuBroken(status) {
  if (!status) return false
  return String(status.webgl || '').startsWith('disabled') || status.gpu_compositing === 'disabled_software'
}
function gpuMode({ env = {}, argv = [], marker = null, now = Date.now(), electron = '' } = {}) {
  if (String(env.SPIELWERK_GPU_FLAGS || '').toLowerCase() === 'off') return 'off'
  if (argv.includes('--spielwerk-safe-gpu')) return 'safe'
  // Nach einem Absturz 3 Tage sicher bleiben (nicht bei jedem Start erneut abstürzen); neue Electron-Version → neu probieren
  if (marker && marker.safe && marker.electron === electron && now - (marker.at || 0) < 3 * 86400e3) return 'safe'
  return 'full'
}

// ---------- Absturz-Schleife verhindern ----------
// Seite (Renderer) abgestürzt: neu laden, aber höchstens `max` Mal in `windowMs` – danach aufhören.
// stamps: bisherige Zeitpunkte (wird verändert). Rückgabe: true = neu laden.
function crashReloadOk(stamps, now = Date.now(), max = 3, windowMs = 60e3) {
  while (stamps.length && now - stamps[0] > windowMs) stamps.shift()
  stamps.push(now)
  return stamps.length <= max
}
// Bildschirmfoto des Fensters (BGRA-Bytes) einfarbig oder leer? Dann zeigt das Fenster nichts (z. B. schwarz).
// Der Hub hat Leiste, Text, Knöpfe – nie eine einzige Farbe.
function blankImage(bytes, width, height) {
  if (!bytes || !bytes.length || !width || !height) return true
  const at = (x, y) => (y * width + x) * 4
  const ref = at(0, 0)
  for (let gy = 0; gy < 24; gy++) for (let gx = 0; gx < 24; gx++) {
    const i = at(Math.floor((gx + 0.5) * width / 24), Math.floor((gy + 0.5) * height / 24))
    if (Math.abs(bytes[i] - bytes[ref]) > 6 || Math.abs(bytes[i + 1] - bytes[ref + 1]) > 6 || Math.abs(bytes[i + 2] - bytes[ref + 2]) > 6) return false
  }
  return true
}

// ---------- Ist die App fertig geladen? ----------
// Wie electron/install.js selbst: dist/version passt zur Paket-Version und path.txt ist da (wird zuletzt
// geschrieben). Nur „dist/electron existiert“ reicht nicht: ein abgebrochenes Entpacken lässt das Programm
// ohne seine .so/.pak-Dateien zurück. Gibt den Programm-Pfad oder null.
function electronInstalled(repo, fs = require('node:fs'), path = require('node:path')) {
  const dir = path.join(repo, 'node_modules', 'electron')
  try {
    const want = JSON.parse(fs.readFileSync(path.join(dir, 'package.json'), 'utf8')).version
    const have = fs.readFileSync(path.join(dir, 'dist', 'version'), 'utf8').trim().replace(/^v/, '')
    const rel = fs.readFileSync(path.join(dir, 'path.txt'), 'utf8').trim()
    if (!want || have !== want || !rel) return null
    const bin = path.join(dir, 'dist', rel)
    fs.accessSync(bin, fs.constants.X_OK)
    return bin
  } catch { return null }
}
// Electrons Lade-Programm (@electron/get, ESM per require) braucht Node ≥ 22.12.
function nodeCanDownloadApp(v = process.versions.node) {
  const [a, b] = String(v).replace(/^v/, '').split('.').map(Number)
  return a > 22 || (a === 22 && b >= 12)
}

// NVIDIA-Laptop (PRIME): Spiel auf der NVIDIA-Karte rechnen lassen
const PRIME_ENV = { __NV_PRIME_RENDER_OFFLOAD: '1', __GLX_VENDOR_LIBRARY_NAME: 'nvidia', __VK_LAYER_NV_optimus: 'NVIDIA_only' }

// ---------- Fenster-Größe/Position merken ----------
function sanitizeWindowState(s, displays) {
  const def = { width: 1440, height: 900, maximized: false }
  if (!s || typeof s !== 'object') return def
  const n = v => Number.isFinite(v) ? Math.round(v) : null
  const width = Math.min(Math.max(n(s.width) || def.width, 640), 7680), height = Math.min(Math.max(n(s.height) || def.height, 420), 4320)
  const out = { width, height, maximized: s.maximized === true, fullscreen: s.fullscreen === true }
  const x = n(s.x), y = n(s.y)
  // Position nur, wenn das Fenster noch sichtbar auf einem Bildschirm liegt (Monitor abgesteckt → Mitte)
  if (x !== null && y !== null && (displays || []).some(d => { const a = d.workArea || d.bounds; return x + 80 < a.x + a.width && x + width - 80 > a.x && y >= a.y - 20 && y + 40 < a.y + a.height }))
    Object.assign(out, { x, y })
  return out
}

module.exports = { isAppUrl, isExternalOk, linkAction, permissionOk, sandboxDecision, gpuSwitches, gpuMode, gpuBroken, PRIME_ENV, sanitizeWindowState, crashReloadOk, blankImage, electronInstalled, nodeCanDownloadApp }
