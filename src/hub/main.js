// Hub: Oberfläche + Spiel-Vorschau. Lädt Engine, Physik und das aktive Spiel.
import { bootWithHot } from '../kit/hot.js'
import { STYLES } from '../kit/styles.js'
import { CATALOG } from '../kit/models.js'
import { isCoarsePointer } from '../kit/input.js'
import derby from '../../games/schrott-derby/game.js'
import moto from '../../games/dreckflug-mx/game.js'

const GAMES = { 'dreckflug-mx': moto, 'schrott-derby': derby }
let slug = 'dreckflug-mx'
try { const s = localStorage.getItem('spielwerk-spiel'); if (Object.hasOwn(GAMES, s)) slug = s } catch { }
const game = GAMES[slug]

const $ = id => document.getElementById(id)
const t0 = performance.now()
const metrics = { backend: '…', gpu: '…', fps: 0, p95: 0, ladezeit: '…', engine: '…', cache: '…', zustand: 'neu', touch: isCoarsePointer() ? 'ja' : 'nein', audio: 'aus' }
const CAM_NAMES = { chase: 'Verfolger', topdown: 'Top-Down', ego: 'Ego' }
const Q_NAMES = { low: 'Niedrig', medium: 'Mittel', high: 'Hoch' }

let api = null, running = false, wantedState = null

// ---------- Oberfläche ----------
function chips(el, items, current, onPick) {
  el.innerHTML = items.map(([k, label]) => `<button class="chip" role="radio" aria-checked="${k === current}" data-k="${k}">${label}</button>`).join('')
  el.onclick = e => { const b = e.target.closest('.chip'); if (!b) return; for (const c of el.children) c.setAttribute('aria-checked', c === b); onPick(b.dataset.k) }
}
function renderCatalog(q = '') {
  const words = q.toLowerCase().split(/\s+/).filter(Boolean)
  const rows = CATALOG.filter(a => words.every(w => (a.id + ' ' + a.tags + ' ' + a.kind).toLowerCase().includes(w)))
  const ul = $('catalog'); ul.textContent = ''
  for (const a of rows) {
    const li = document.createElement('li')
    const k = document.createElement('span'); k.className = 'k'; k.textContent = a.kind
    const id = document.createElement('span'); id.className = 'id'; id.textContent = a.id
    const t = document.createElement('span'); t.className = 't'; t.textContent = `${a.tags} · ${a.license}`
    li.append(k, id, t); ul.append(li)
  }
  $('catCount').textContent = `${rows.length} von ${CATALOG.length}`
}
function renderMetrics() {
  const dl = $('metrics'); dl.textContent = ''
  const label = { backend: 'Grafik-Backend', gpu: 'GPU', fps: 'fps', p95: 'p95 Frame (ms)', ladezeit: 'Ladezeit bis Bild', engine: 'Engine geladen', cache: 'Engine aus Cache', zustand: 'Zustand', touch: 'Touch', audio: 'Klang' }
  for (const [k, v] of Object.entries(metrics)) { const dt = document.createElement('dt'); dt.textContent = label[k]; const dd = document.createElement('dd'); dd.textContent = v; dl.append(dt, dd) }
}
function setupUI(spec) {
  $('gameTitle').textContent = spec.title; $('ovTitle').textContent = spec.title
  $('pitch').textContent = spec.pitch; $('ovPitch').textContent = spec.pitch
  if (spec.keys) $('keys').innerHTML = spec.keys.map(([k, t]) => `<li><kbd>${k}</kbd> ${t}</li>`).join('')
  $('games').innerHTML = Object.entries(GAMES).map(([k, v]) => `<li class="${k === slug ? 'on' : ''}"><b>${v.title}</b><button class="ghost" data-k="${k}">${k === slug ? 'läuft' : 'spielen'}</button></li>`).join('')
  $('games').onclick = e => { const k = e.target.closest('button')?.dataset.k; if (!k || k === slug) return; try { localStorage.setItem('spielwerk-spiel', k) } catch { } location.reload() }
  chips($('styles'), Object.entries(STYLES).map(([k, v]) => [k, v.name]), spec.style, k => { api?.setStyle(k); $('styleHint').textContent = STYLES[k].hint })
  $('styleHint').textContent = STYLES[spec.style].hint
  chips($('cams'), spec.camera.map(c => [c, CAM_NAMES[c] || c]), spec.camera[0], k => api?.setCamera(k))
  chips($('quality'), Object.entries(Q_NAMES), spec.quality, k => api?.setQuality(k))
  renderCatalog(); $('catSearch').addEventListener('input', e => renderCatalog(e.target.value))
  renderMetrics()
  const narrow = matchMedia('(max-width:900px)')
  const syncSide = () => { $('side').inert = narrow.matches && !$('side').classList.contains('open') }
  $('panelBtn').onclick = () => { const o = $('side').classList.toggle('open'); $('panelBtn').setAttribute('aria-expanded', o); syncSide() }
  narrow.addEventListener('change', syncSide); syncSide()
  $('copyMetrics').onclick = async () => {
    const txt = 'Spielwerk Messwerte\n' + Object.entries(metrics).map(([k, v]) => `${k}: ${v}`).join('\n') + `\nUA: ${navigator.userAgent}\nBildschirm: ${innerWidth}x${innerHeight} @${devicePixelRatio}`
    try { await navigator.clipboard.writeText(txt); $('copyMsg').textContent = 'Kopiert – einfach in den Chat einfügen.' }
    catch { $('copyMsg').textContent = 'Kopieren blockiert. Bitte die Werte oben abtippen oder einen Screenshot schicken.' }
  }
  $('forceWebgl').onclick = () => { location.hash = location.hash === '#webgl' ? '' : '#webgl'; location.reload() }
  $('forceWebgl').textContent = location.hash === '#webgl' ? 'WebGPU erlauben' : 'WebGL erzwingen'
}
function syncChips() {
  if (!api) return
  for (const [el, v] of [[$('styles'), api.style], [$('cams'), api.camera], [$('quality'), api.quality]]) for (const c of el.children) c.setAttribute('aria-checked', c.dataset.k === v)
}

// ---------- HUD ----------
let toastTimer
const hud = {
  toast(t, ms = 1400) { const el = $('toast'); el.textContent = t; el.classList.add('on'); clearTimeout(toastTimer); toastTimer = setTimeout(() => el.classList.remove('on'), ms) },
  pop(t) { const d = document.createElement('div'); d.textContent = t; $('pops').append(d); setTimeout(() => d.remove(), 1000) },
  hurt() { const h = $('hurt'); h.classList.add('on'); requestAnimationFrame(() => requestAnimationFrame(() => h.classList.remove('on'))) },
  update(s) {
    $('hpBar').parentElement.style.display = s.hp == null ? 'none' : ''
    if (s.hp != null) {
      const pct = Math.max(0, s.hp / s.maxHp * 100)
      $('hpBar').style.width = pct + '%'; $('hpBar').classList.toggle('low', pct < 30); $('hpTxt').textContent = Math.max(0, Math.ceil(s.hp))
    }
    $('score').textContent = s.score.toLocaleString('de-DE'); $('wave').textContent = s.info ?? `Welle ${s.wave} · ${s.enemies} Gegner`
    $('combo').textContent = s.combo > 1 ? `×${s.combo} Combo` : ''
    $('speed').textContent = `${Math.round(s.speed)} km/h`
    const a = s.chips ?? s.ammo.map(x => x.n === Infinity ? '<b>MG ∞</b>' : `<b>🚀 ${x.n}</b>`).join('')
    if ($('ammo').innerHTML !== a) $('ammo').innerHTML = a
  },
  gameOver(score, wave) { $('overTxt').textContent = `${score.toLocaleString('de-DE')} Punkte · bis Welle ${wave}`; $('overOv').classList.remove('hidden') },
}

// ---------- Start ----------
async function boot() {
  setupUI(game)
  $('loadTxt').textContent = 'Lade Engine …'
  const [{ createRenderer, createStats }, THREE, { initPhysics }, runGame, { createInput }, { createAudio }] = await Promise.all([
    import('../kit/render.js'), import('three/webgpu'), import('../kit/physics.js'), game.runtime === 'moto' ? import('../kit/moto.js').then(m => m.runMoto) : import('../kit/runtime.js').then(m => m.runGame), import('../kit/input.js'), import('../kit/audio.js'),
  ])
  $('loadTxt').textContent = 'Starte Physik …'
  const R = await initPhysics()
  const canvas = $('c')
  const { renderer, backend, adapter } = await createRenderer(canvas, location.hash === '#webgl' ? 'webgl' : 'auto')
  metrics.backend = backend; metrics.gpu = adapter
  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(62, 1, 0.1, 600)
  const stats = createStats()
  const audio = createAudio()
  const input = createInput(canvas, { touchRoot: $('touchRoot'), labels: game.touchLabels })
  const resize = () => { const r = $('stage').getBoundingClientRect(); renderer.setSize(r.width, r.height, false); camera.aspect = r.width / Math.max(1, r.height); camera.updateProjectionMatrix() }
  new ResizeObserver(resize).observe($('stage')); resize()

  bootWithHot({
    schema: 1,
    getState: () => api ? { ...api.state(), running, game: slug } : null,
    start: async (restored) => {
      if (restored?.game !== slug) restored = null // Stand gehört zu einem anderen Spiel
      metrics.zustand = restored ? 'wiederhergestellt' : 'neu'
      wantedState = restored
      await startGameWithHooks(restored)
      if (restored?.running) { running = true; $('startOv').classList.add('hidden') }
      $('loading').classList.add('hidden')
      metrics.ladezeit = Math.round(performance.now() - t0) + ' ms'
      const res = performance.getEntriesByType('resource').filter(r => /engine|three|chunk/.test(r.name) || r.name.endsWith('.js'))
      const bytes = res.reduce((a, r) => a + (r.encodedBodySize || 0), 0), cached = res.length && res.every(r => r.transferSize === 0)
      metrics.engine = bytes ? (bytes / 1048576).toFixed(2) + ' MB' : 'unbekannt'
      metrics.cache = res.length ? (cached ? 'ja' : 'nein') : 'unbekannt'
      renderMetrics()
      window.__hub.ready = true
    },
  })
  async function startGameWithHooks(restore) {
    api?.dispose()
    $('overOv').classList.add('hidden')
    api = runGame({ R, scene, camera, renderer, spec: { ...game, camera: [...game.camera], world: { ...game.world } }, audio, hud })
    await api.init(restore)
    syncChips()
  }

  $('playBtn').onclick = async () => { const ok = await audio.unlock(); metrics.audio = ok ? 'an' : 'blockiert'; running = true; $('startOv').classList.add('hidden'); canvas.focus?.(); renderMetrics() }
  $('againBtn').onclick = async () => { await startGameWithHooks(null); running = true }

  // Hauptschleife
  let last = performance.now(), acc = 0, metricT = 0
  const DT = 1 / 60
  function frame(now) {
    const realDt = Math.min(0.1, (now - last) / 1000); last = now
    const t = performance.now()
    if (api) {
      const i = input.read()
      if (i.pause && running) { api.g.paused = !api.g.paused; hud.toast(api.g.paused ? 'Pause' : 'Weiter', 700) }
      if (i.camNext) setTimeout(syncChips)
      api.setInput(running ? i : { throttle: 0, steer: 0 })
      if (running) {
        acc = Math.min(acc + realDt * api.g.fx.timeScale(), 5 * DT)
        while (acc >= DT) { api.step(DT); acc -= DT }
      }
      api.render(realDt)
      renderer.render(scene, camera)
    }
    stats.frame(performance.now() - t + 0)
    metricT += realDt
    if (metricT > 1) { metricT = 0; const s = createSnap(); metrics.fps = s.fps; metrics.p95 = s.p95; renderMetrics() }
    if (!window.__hub.manual) requestAnimationFrame(frame)
  }
  // fps aus echten Frame-Abständen
  const gaps = []; let lastF = performance.now()
  const createSnap = () => { const avg = gaps.reduce((a, b) => a + b, 0) / (gaps.length || 1); const s = [...gaps].sort((a, b) => a - b); return { fps: Math.round(1000 / (avg || 1)), p95: s.length ? s[Math.floor(s.length * 0.95)].toFixed(1) : 0 } }
  const gapTick = now => { gaps.push(now - lastF); lastF = now; if (gaps.length > 120) gaps.shift(); if (!window.__hub.manual) requestAnimationFrame(gapTick) }
  requestAnimationFrame(gapTick)
  requestAnimationFrame(frame)

  // Testschnittstelle für den Selbsttest (Headless)
  Object.assign(window.__hub, {
    backend, adapter,
    stepFrames(n, inp = {}) { running = true; $('startOv').classList.add('hidden'); for (let k = 0; k < n; k++) { api.setInput({ throttle: 0, steer: 0, ...inp }); api.step(DT) } api.render(DT); renderer.render(scene, camera) },
    state: () => api?.state(),
    game: () => api,
    metrics: () => ({ ...metrics }),
  })
}
window.__hub = { ready: false, manual: false }
// Lokaler Starter: Chat mit Claude Code einblenden (unabhängig vom Spiel, damit er auch bei Fehlern geht).
if (document.querySelector('meta[name=spielwerk-token]')) import('./chat.js').then(m => m.startChat()).catch(e => console.error('Chat', e))
boot().catch(e => { console.error(e); $('loadTxt').textContent = 'Fehler beim Start: ' + (e?.message || e); window.__hub.error = String(e?.stack || e) })
