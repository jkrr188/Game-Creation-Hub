// Grafikkarte erkennen, passende Grafikstufe vorschlagen, Hinweis-Leiste, wenn der Browser die starke GPU nicht nutzt.
import { store } from './tune.js'

// Art der GPU aus dem Namen. WebGPU (Chrome) liefert oft nur „Hersteller Architektur“ (z. B. „nvidia lovelace“,
// „amd rdna-3“, „intel xe-hpg“), render.js hängt den WebGL-Namen an, wenn er zu haben ist („… · NVIDIA GeForce RTX 4060 …“).
const IGPU_AMD = /radeon(\(tm\))? graphics|radeon \d{3}m\b|vega \d+ graphics|radeon (vega|r\d) graphics/
const NV_ARCH = /nvidia (turing|ampere|lovelace|ada|blackwell|hopper)/
export function classifyGpu(name = '', backend = 'webgl2') {
  const n = String(name).toLowerCase()
  if (/swiftshader|llvmpipe|softpipe|lavapipe|software|basic render|microsoft basic|mesa offscreen/.test(n)) return 'software'
  if (IGPU_AMD.test(n) || /arc\(tm\) graphics|intel.*(xe-lpg|xe2-lpg|gen-1[12])/.test(n)) return 'integrated' // eingebaut, auch wenn „amd rdna“ davor steht
  if (/nvidia|geforce|rtx|gtx|quadro|radeon rx|rx [4-9]\d{2,3}|radeon pro|arc a\d|arc b\d|intel arc|xe2?-hpg|apple m\d (pro|max|ultra)/.test(n)) return 'discrete'
  if (/^amd\b|\bamd (rdna|gcn)/.test(n)) return 'discrete' // nur „amd rdna-x“ ohne Kartennamen: wahrscheinlich Grafikkarte (→ Hoch, nicht Ultra)
  if (/intel|iris|uhd|hd graphics|apple m\d|apple gpu|adreno|mali|powervr/.test(n)) return 'integrated'
  return backend === 'webgpu' ? 'unknown-webgpu' : 'unknown'
}
// Stufe für den ersten Start (danach zählt Jonis Wahl)
export function autoTier(kind, name = '') {
  const n = String(name).toLowerCase()
  if (kind === 'software') return 'low'
  if (kind === 'integrated') return /apple m\d/.test(n) ? 'high' : 'medium'
  if (kind === 'discrete') {
    if (/gtx|\bmx ?\d{3}|quadro [kmp]\d/.test(n)) return 'high' // ältere/kleine NVIDIA
    return /rtx|rx [6-9]\d{3}|radeon rx [6-9]|arc a7|arc b\d|xe2-hpg|apple m\d (pro|max|ultra)/.test(n) || NV_ARCH.test(n) ? 'ultra' : 'high'
  }
  return kind === 'unknown-webgpu' ? 'high' : 'medium'
}
const isNvidia = (name = '') => /nvidia|geforce|rtx|gtx|quadro/i.test(name)
export const KIND_NAMES = { software: 'Software (CPU, langsam)', integrated: 'eingebaut (sparsam)', discrete: 'Leistungs-GPU', unknown: 'unbekannt', 'unknown-webgpu': 'unbekannt' }

export function browserInfo(ua = navigator.userAgent) {
  const os = /Windows/.test(ua) ? 'windows' : /Mac OS X|Macintosh/.test(ua) ? 'mac' : /Android/.test(ua) ? 'android' : /iPhone|iPad/.test(ua) ? 'ios' : /Linux|X11/.test(ua) ? 'linux' : 'other'
  const br = /Firefox\//.test(ua) ? 'firefox' : /Edg\//.test(ua) ? 'edge' : /Chrome\/|Chromium\//.test(ua) ? 'chrome' : /Safari\//.test(ua) ? 'safari' : 'other'
  return { os, br }
}

// Läuft der Hub in der Spielwerk-App (app/preload.cjs)? Dann { version, electron, chrome, gpuMode, … }, sonst null.
export function appInfo() { try { return globalThis.spielwerkApp || null } catch { return null } }

// Was ist los, und was hilft? Liefert null, wenn alles gut ist.
export function gpuAdvice({ backend, kind, name = '' }, { os, br } = browserInfo(), local = isLocal(), app = appInfo()) {
  const issues = []
  const who = app ? 'Die Spielwerk-App' : 'Der Browser'
  if (kind === 'software') issues.push(`${who} rechnet die Grafik ohne Grafikkarte (Software).`)
  else if (kind === 'integrated') issues.push(`${who} nutzt die sparsame eingebaute Grafik statt der Leistungs-GPU.`)
  if (backend !== 'webgpu') issues.push('WebGPU ist aus – es läuft der langsamere WebGL-Weg.')
  if (!issues.length) return null
  const steps = []
  if (app) {
    // In der App sind WebGPU/Vulkan/NVIDIA schon eingestellt – Chrome-Schalter helfen hier nicht.
    if (app.gpuMode === 'safe') steps.push('Die App läuft im sicheren Grafik-Modus, weil die Grafik vorher abgestürzt ist. Grafiktreiber aktualisieren (Ubuntu: „Zusätzliche Treiber“), dann unter System → „Volle Grafik wieder probieren“.')
    if (app.gpuMode === 'off') steps.push('Die GPU-Extras sind aus (SPIELWERK_GPU_FLAGS=off). Ohne diese Einstellung starten.')
    if (kind !== 'discrete' && os === 'linux') {
      steps.push('Laptop mit NVIDIA: im Terminal „sudo prime-select on-demand“ (oder „nvidia“), dann neu anmelden und Spielwerk neu starten.')
      steps.push('Prüfen, ob der NVIDIA-Treiber läuft: im Terminal „nvidia-smi“ – zeigt es die Karte, nutzt die App sie beim nächsten Start.')
    }
    if (backend !== 'webgpu') steps.push('WebGPU braucht einen Vulkan-Treiber: „sudo apt install mesa-vulkan-drivers vulkan-tools“, NVIDIA-Treiber über „Zusätzliche Treiber“.')
    if (steps.length < 2) steps.push('Danach Spielwerk über das Spielwerk-Symbol neu starten.')
    return { title: kind === 'software' ? 'Grafikkarte ist aus' : backend !== 'webgpu' && kind !== 'integrated' ? 'WebGPU ist aus' : 'Da geht mehr Grafik', issues, steps }
  }
  const chromish = br === 'chrome' || br === 'edge'
  const flags = br === 'edge' ? 'edge://flags' : 'chrome://flags'
  if (os === 'linux') {
    // Startskript/Symbol gibt es nur bei lokal laufendem Spielwerk, nicht in der Online-Vorschau
    if (local) steps.push(`Am einfachsten: Spielwerk über das Spielwerk-Symbol starten – es öffnet die Spielwerk-App mit WebGPU und ${isNvidia(name) ? 'der NVIDIA-Karte' : 'der Leistungs-GPU'}.`)
    if (chromish) {
      steps.push(`${br === 'edge' ? 'edge://settings/system' : 'chrome://settings/system'} → „Grafikbeschleunigung verwenden“ einschalten, Browser neu starten.`)
      if (backend !== 'webgpu') steps.push(`${flags} → „Unsafe WebGPU Support“ und „Vulkan“ auf Enabled, neu starten.`)
    }
    if (kind !== 'discrete') steps.push('Laptop mit NVIDIA: im Terminal „sudo prime-select on-demand“ (oder „nvidia“), dann neu anmelden.')
  } else if (os === 'windows') {
    steps.push('Einstellungen → System → Anzeige → Grafik → Browser wählen → „Hohe Leistung“ → Browser neu starten.')
    if (chromish) steps.push(`${br === 'edge' ? 'edge://settings/system' : 'chrome://settings/system'} → „Grafikbeschleunigung verwenden“ einschalten.`)
  } else if (os === 'mac') {
    if (chromish) steps.push(`${br === 'edge' ? 'edge://settings/system' : 'chrome://settings/system'} → „Grafikbeschleunigung verwenden“ einschalten.`)
    if (br === 'safari') steps.push('Safari 26 oder neuer nutzt WebGPU – sonst Chrome nehmen.')
  }
  if (br === 'firefox') steps.push('Firefox: about:config → dom.webgpu.enabled = true. Schneller geht es meist mit Chrome.')
  if (br === 'safari' && os !== 'mac') steps.push('Für volle Grafik am besten Chrome nehmen.')
  if (br === 'other') steps.push('Für volle Grafik am besten Chrome oder Edge nehmen.')
  return { title: kind === 'software' ? 'Grafikkarte ist aus' : backend !== 'webgpu' && kind !== 'integrated' ? 'WebGPU ist aus' : 'Da geht mehr Grafik', issues, steps }
}

function isLocal() { try { return /^(localhost|127\.0\.0\.1|\[::1\])$/.test(location.hostname) } catch { return false } }

// Hinweis-Leiste oben über dem Spiel. Weg, wenn alles gut ist oder Joni „Nicht mehr zeigen“ klickt.
// Kurzer Satz für den System-Reiter: wo läuft Spielwerk, mit welcher Leistung?
export function perfSummary({ backend, kind, name = '' }, app = appInfo()) {
  const where = app ? 'Spielwerk-App' : 'Browser'
  const full = kind === 'discrete' && backend === 'webgpu'
  const text = full ? `Volle Leistung: ${where} mit WebGPU auf ${name || 'der Leistungs-GPU'}.`
    : `${where} · ${backend === 'webgpu' ? 'WebGPU an' : 'WebGPU aus'} · ${KIND_NAMES[kind] || kind}${name ? ' · ' + name : ''}`
  return { where, full, text }
}

export function mountGpuBanner(el, gpu) {
  const adv = gpuAdvice(gpu)
  if (!adv || store.get('spielwerk-gpu-hinweis', '') === 'aus') { el.hidden = true; return null }
  el.textContent = ''
  const head = document.createElement('div'); head.className = 'gb-head'
  const ic = document.createElement('span'); ic.className = 'gb-ic'; ic.setAttribute('aria-hidden', 'true'); ic.textContent = '⚡'
  const tx = document.createElement('div'); tx.className = 'gb-tx'
  const b = document.createElement('b'); b.textContent = adv.title
  const p = document.createElement('span'); p.textContent = ' ' + adv.issues.join(' ') + (gpu.name ? ` (${gpu.name})` : '')
  tx.append(b, p)
  const more = document.createElement('button'); more.type = 'button'; more.className = 'gb-btn'; more.textContent = 'So geht’s'; more.setAttribute('aria-expanded', 'false')
  const off = document.createElement('button'); off.type = 'button'; off.className = 'gb-btn ghost'; off.id = 'gpuBannerOff'; off.textContent = 'Nicht mehr zeigen'
  const x = document.createElement('button'); x.type = 'button'; x.className = 'gb-x'; x.setAttribute('aria-label', 'Hinweis schließen'); x.textContent = '×'
  head.append(ic, tx, more, off, x)
  const ol = document.createElement('ol'); ol.className = 'gb-steps'; ol.hidden = true
  for (const s of adv.steps) { const li = document.createElement('li'); li.textContent = s; ol.append(li) }
  el.append(head, ol); el.hidden = false
  more.onclick = () => { ol.hidden = !ol.hidden; more.setAttribute('aria-expanded', String(!ol.hidden)) }
  x.onclick = () => { el.hidden = true }
  off.onclick = () => { store.set('spielwerk-gpu-hinweis', 'aus'); el.hidden = true }
  return adv
}
