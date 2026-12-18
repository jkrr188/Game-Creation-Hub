// Hub: Oberfläche + Spiel-Vorschau. Lädt Engine, Physik und das aktive Spiel.
import { bootWithHot } from '../kit/hot.js'
import { STYLES } from '../kit/styles.js'
import { CATALOG } from '../kit/models.js'
import { isCoarsePointer } from '../kit/input.js'
import { loadTune, mountTune, control, segmented, store } from './tune.js'
import { mountAssets } from './assets.js'
import { mountLibrary } from './library.js'
import { TIER_NAMES, TIER_HINT, TIERS, tierPixelRatio } from '../kit/tiers.js'
import { classifyGpu, autoTier, mountGpuBanner, KIND_NAMES } from './gpu.js'
import derby from '../../games/schrott-derby/game.js'
import moto from '../../games/dreckflug-mx/game.js'
import haeuserkampf from '../../games/haeuserkampf/game.js'
import sternensprung from '../../games/sternensprung/game.js'

const GAMES = { 'dreckflug-mx': moto, 'schrott-derby': derby, 'haeuserkampf': haeuserkampf, 'sternensprung': sternensprung }
let slug = 'dreckflug-mx'
try { const s = localStorage.getItem('spielwerk-spiel'); if (Object.hasOwn(GAMES, s)) slug = s } catch { }
const game = GAMES[slug]

const $ = id => document.getElementById(id)
const t0 = performance.now()
const metrics = { backend: '…', gpu: '…', gpuArt: '…', stufe: '…', effekte: '…', fps: 0, p95: 0, ladezeit: '…', engine: '…', cache: '…', zustand: 'neu', touch: isCoarsePointer() ? 'ja' : 'nein', audio: 'aus' }
const CAM_NAMES = { chase: 'Verfolger', topdown: 'Top-Down', ego: 'Ego' }
// Grafikstufe: #q=ultra (Tests) > Jonis Wahl (gespeichert) > automatisch nach Grafikkarte
const hashTier = (location.hash.match(/q=(low|medium|high|ultra)/) || [])[1] || null
let tier = hashTier || null, tierDowngraded = false
const webglForced = /webgl/.test(location.hash)

let api = null, running = false, wantedState = null
// „Sofort anwenden“ aus dem Assets-Reiter: Boden/Himmel live im laufenden Spiel, bleibt bis zum Neuladen
// (auch über „Neustart“). Fest wird es erst, wenn Claude es in game.js einträgt („Behalten“).
const liveWorld = {}
const liveAssets = {
  async apply(kind, file, target) {
    if (!api) throw new Error('Das Spiel läuft noch nicht.')
    if (kind === 'sky') { const v = { hdri: file }; await api.setSky(v); liveWorld.sky = v }
    else if (target === 'track') { if (!api.setTrackSurface) throw new Error('Dieses Spiel hat keine Fahrbahn.'); const v = { texture: file }; await api.setTrackSurface(v); liveWorld.trackSurface = v }
    else {
      const v = { texture: file }
      // Auf einer Modell-Strecke (world.model) gibt es keinen eigenen Boden – nichts anwenden, nichts „behalten“
      if (!(await api.setGround(v))) throw new Error('Auf einer Modell-Strecke gibt es keinen eigenen Boden – der Boden kommt aus dem Modell.')
      liveWorld.ground = v
    }
  },
  onModel: () => !!api?.world?.()?.onModel,
  async revert(kind, target) {
    const k = kind === 'sky' ? 'sky' : target === 'track' ? 'trackSurface' : 'ground'
    delete liveWorld[k]
    const orig = k === 'sky' ? game.world?.sky : k === 'ground' ? game.world?.ground : game.track?.surface
    if (k === 'sky') await api?.setSky(orig || null); else if (k === 'ground') await api?.setGround(orig || null); else await api?.setTrackSurface?.(orig || null)
  },
}

// ---------- Oberfläche ----------
const tuneRows = loadTune(slug, game) // gespeicherte Regler-Werte vor dem Start anwenden
let liveSpec = null, restartGame = null, tuneUI = null
// Ansicht-Einstellungen (für jedes Spiel gleich), gespeichert im Browser
const VIEW_ROWS = [
  { key: 'fov', label: 'Sichtfeld-Zusatz', min: -20, max: 30, step: 1, unit: '°', def: 0, hint: 'Mehr = weiter Blick, mehr Tempo-Gefühl' },
  { key: 'res', label: 'Render-Auflösung', min: 50, max: 100, step: 5, unit: '%', def: 100, hint: 'Weniger = flüssiger auf schwachen Geräten' },
  { key: 'speed', label: 'Spieltempo', min: 0.25, max: 2, step: 0.05, unit: '×', def: 1, digits: 2, hint: 'Zeitlupe oder Zeitraffer (Physik bleibt genau)' },
  { key: 'vol', label: 'Lautstärke', min: 0, max: 100, step: 5, unit: '%', def: 100 },
  { key: 'fps', label: 'FPS-Anzeige', type: 'toggle', def: false, hint: 'Kleine Bildrate-Anzeige im Spiel' },
]
const view = Object.fromEntries(VIEW_ROWS.map(r => [r.key, r.def]))
{ const sv = store.get('spielwerk-ansicht', {}); for (const r of VIEW_ROWS) if (typeof sv[r.key] === typeof r.def) view[r.key] = sv[r.key] }
let applyView = () => { }
let post = null, photo = null

function renderCatalog() {
  const words = $('catSearch').value.toLowerCase().split(/\s+/).filter(Boolean), kind = catKind
  const rows = CATALOG.filter(a => (!kind || a.kind === kind) && words.every(w => (a.id + ' ' + a.tags + ' ' + a.kind).toLowerCase().includes(w)))
  const ul = $('catalog'); ul.textContent = ''
  for (const a of rows) {
    const li = document.createElement('li')
    const k = document.createElement('span'); k.className = 'k'; k.textContent = a.kind
    const id = document.createElement('span'); id.className = 'id'; id.textContent = a.id
    const t = document.createElement('span'); t.className = 't'; t.textContent = `${a.tags} · ${a.license}`
    li.append(k, id, t); ul.append(li)
  }
  if (!rows.length) { const li = document.createElement('li'); li.className = 'none'; li.textContent = 'Nichts gefunden.'; ul.append(li) }
  $('catCount').textContent = `${rows.length} von ${CATALOG.length} Teilen`
}
let catKind = ''
function renderMetrics() {
  const dl = $('metrics'); dl.textContent = ''
  const label = { backend: 'Grafik-Backend', gpu: 'GPU', gpuArt: 'GPU-Art', stufe: 'Grafikstufe', effekte: 'Effekte', fps: 'fps', p95: 'p95 Frame (ms)', ladezeit: 'Ladezeit bis Bild', engine: 'Engine geladen', cache: 'Engine aus Cache', zustand: 'Zustand', touch: 'Touch', audio: 'Klang' }
  for (const [k, v] of Object.entries(metrics)) { const dt = document.createElement('dt'); dt.textContent = label[k]; const dd = document.createElement('dd'); dd.textContent = v; dl.append(dt, dd) }
}
const seg = {}
function setupTabs() {
  const tabs = [...document.querySelectorAll('#side [role=tab]')]
  const pick = (t, focus) => {
    for (const x of tabs) { const on = x === t; x.setAttribute('aria-selected', on); x.tabIndex = on ? 0 : -1; $(x.getAttribute('aria-controls')).hidden = !on }
    if (focus) t.focus(); store.set('spielwerk-tab', t.id); if (t.id === 'tab-system') renderMetrics()
  }
  for (const t of tabs) {
    t.onclick = () => pick(t)
    t.onkeydown = e => {
      const i = tabs.indexOf(t), n = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: tabs.length - 1 }[e.key]
      if (n === undefined) return; e.preventDefault(); pick(tabs[(n + tabs.length) % tabs.length], true)
    }
  }
  const saved = tabs.find(t => t.id === store.get('spielwerk-tab', ''))
  if (saved) pick(saved)
}
function setupUI(spec) {
  $('gameTitle').textContent = spec.title; $('ovTitle').textContent = spec.title
  $('pitch').textContent = spec.pitch; $('pitch').title = spec.pitch; $('ovPitch').textContent = spec.pitch
  if (spec.keys) $('keys').innerHTML = spec.keys.map(([k, t]) => `<li><kbd>${k}</kbd> ${t}</li>`).join('')
  // Spiel-Umschalter
  const sel = $('games'); sel.textContent = ''
  for (const [k, v] of Object.entries(GAMES)) { const o = document.createElement('option'); o.value = k; o.textContent = v.title; o.selected = k === slug; sel.append(o) }
  sel.onchange = () => { const k = sel.value; if (k === slug) return; window.__hotSnapshot?.(); try { localStorage.setItem('spielwerk-spiel', k) } catch { } location.reload() }
  setupTabs()
  // Ansicht
  const segInto = (id, items, cur, fn) => { const s = segmented(items, cur, fn, $(id).getAttribute('aria-label')); $(id).replaceWith(s.el); s.el.id = id; seg[id] = s }
  segInto('styles', Object.entries(STYLES).map(([k, v]) => [k, v.name]), spec.style, k => { api?.setStyle(k); $('styleHint').textContent = STYLES[k].hint })
  $('styleHint').textContent = STYLES[spec.style].hint
  segInto('cams', spec.camera.map(c => [c, CAM_NAMES[c] || c]), spec.camera[0], k => api?.setCamera(k))
  segInto('quality', Object.entries(TIER_NAMES), spec.quality, k => { setTier(k); store.set('spielwerk-grafik', k) })
  $('photoBtn').onclick = () => photo?.enter()
  const vctl = {}
  const setView = (k, v) => { view[k] = v; vctl[k].set(v); store.set('spielwerk-ansicht', view); applyView(k) }
  for (const r of VIEW_ROWS) { vctl[r.key] = control(r, view[r.key], v => setView(r.key, v)); $('view').append(vctl[r.key].el) }
  $('viewReset').onclick = () => { for (const r of VIEW_ROWS) if (view[r.key] !== r.def) setView(r.key, r.def) }
  // Spiel-Werte
  tuneUI = mountTune($('tune'), $('tuneFoot'), tuneRows, { slug, game, live: () => liveSpec, api: () => api, restart: () => restartGame?.() })
  // Assets
  const kinds = [...new Set(CATALOG.map(a => a.kind))]
  $('catKinds').innerHTML = ''
  for (const k of ['', ...kinds]) { const b = document.createElement('button'); b.type = 'button'; b.className = 'fchip'; b.dataset.k = k; b.textContent = k || 'Alle'; b.setAttribute('aria-pressed', k === catKind); $('catKinds').append(b) }
  $('catKinds').onclick = e => { const b = e.target.closest('button'); if (!b) return; catKind = b.dataset.k; for (const x of $('catKinds').children) x.setAttribute('aria-pressed', x === b); renderCatalog() }
  renderCatalog(); $('catSearch').addEventListener('input', renderCatalog)
  mountLibrary({ slug, game, live: liveAssets })
  mountAssets({ slug, game, live: liveAssets })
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
  $('forceWebgl').onclick = () => { location.hash = webglForced ? '' : '#webgl'; location.reload() }
  $('forceWebgl').textContent = webglForced ? 'WebGPU erlauben' : 'WebGL erzwingen'
  // Transport
  // Vollbild: Standard-API, sonst WebKit-Variante (älteres Safari); iPhone kann das nicht – dann Knopf ausblenden.
  const stage = $('stage'), fsEl = () => document.fullscreenElement || document.webkitFullscreenElement
  const canFs = document.fullscreenEnabled || document.webkitFullscreenEnabled
  if (!canFs) { $('fullBtn').hidden = true; $('fullBtn').parentElement.classList.add('two') }
  $('fullBtn').onclick = () => {
    if (fsEl()) (document.exitFullscreen || document.webkitExitFullscreen)?.call(document)
    else if (stage.requestFullscreen) stage.requestFullscreen().catch(() => hud.toast('Vollbild geht hier nicht', 1200))
    else stage.webkitRequestFullscreen?.()
  }
  const syncFs = () => { $('fullBtn').querySelector('span').textContent = fsEl() ? 'Fenster' : 'Vollbild' }
  document.addEventListener('fullscreenchange', syncFs); document.addEventListener('webkitfullscreenchange', syncFs)
  $('restartBtn').onclick = () => restartGame?.()
  $('pauseBtn').onclick = () => { if (!api) return; api.g.paused = !api.g.paused; syncPause() }
}
let shownPause = null
function syncPause() {
  const p = !!api?.g.paused; if (p === shownPause) return; shownPause = p
  const b = $('pauseBtn'); b.classList.toggle('on', p); b.querySelector('span').textContent = p ? 'Weiter' : 'Pause'
}
function syncChips() {
  if (!api) return
  seg.styles?.set(api.style); seg.cams?.set(api.camera); seg.quality?.set(api.quality)
  $('qualityHint').textContent = TIER_HINT[api.quality] || ''
}
// Stufe wechseln: Spiel (Schatten, Details), Nachbearbeitung und Pixeldichte ziehen nach
function setTier(k) {
  if (!TIERS.includes(k)) return
  tier = k; api?.setQuality(k); applyView('res'); syncChips()
  metrics.stufe = TIER_NAMES[k]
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
  gameOver(score, wave, o = {}) { $('overHead').textContent = o.title || 'Wrack!'; $('overTxt').textContent = o.text ?? `${score.toLocaleString('de-DE')} Punkte${wave ? ` · bis Welle ${wave}` : ''}`; $('overOv').classList.remove('hidden') },
}

// ---------- Start ----------
async function boot() {
  setupUI(game)
  $('loadTxt').textContent = 'Lade Engine …'
  const [{ createRenderer, createStats }, THREE, { initPhysics }, runGame, { createInput }, { createAudio }, { createPost }, { createPhoto }] = await Promise.all([
    import('../kit/render.js'), import('three/webgpu'), import('../kit/physics.js'), game.runtime === 'foot' ? import('../kit/foot/index.js').then(m => m.runFoot) : game.runtime === 'huepf' ? import('../kit/huepf/index.js').then(m => m.runHuepf) : game.runtime === 'moto' ? import('../kit/moto.js').then(m => m.runMoto) : import('../kit/runtime.js').then(m => m.runGame), import('../kit/input.js'), import('../kit/audio.js'), import('../kit/post.js'), import('./photo.js'),
  ])
  $('loadTxt').textContent = 'Starte Physik …'
  const R = await initPhysics()
  const canvas = $('c')
  const { renderer, backend, adapter } = await createRenderer(canvas, webglForced ? 'webgl' : 'auto')
  metrics.backend = backend === 'webgpu' ? 'WebGPU' : 'WebGL2'; metrics.gpu = adapter
  // Grafikkarte einordnen, Stufe wählen, Hinweis zeigen, wenn die starke GPU nicht genutzt wird
  const gpu = { backend, name: adapter, kind: classifyGpu(adapter, backend) }
  metrics.gpuArt = KIND_NAMES[gpu.kind] || gpu.kind
  const autoT = autoTier(gpu.kind, adapter)
  { const saved = store.get('spielwerk-grafik', ''); tier = tier || (TIERS.includes(saved) ? saved : autoT) }
  metrics.stufe = TIER_NAMES[tier] + (hashTier ? ' (fest)' : store.get('spielwerk-grafik', '') ? ' (deine Wahl)' : ' (automatisch)')
  gpu.banner = mountGpuBanner($('gpuBanner'), gpu)
  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(62, 1, 0.1, 600)
  const stats = createStats()
  const audio = createAudio()
  const input = createInput(canvas, { touchRoot: $('touchRoot'), labels: game.touchLabels })
  const resize = () => { const r = $('stage').getBoundingClientRect(); renderer.setSize(r.width, r.height, false); camera.aspect = r.width / Math.max(1, r.height); camera.updateProjectionMatrix() }
  new ResizeObserver(resize).observe($('stage')); resize()
  applyView = k => {
    if (!k || k === 'res') { renderer.setPixelRatio(tierPixelRatio(api?.quality || tier, devicePixelRatio) * view.res / 100); resize() }
    if (!k || k === 'vol') audio.setVolume(view.vol / 100)
    if (!k || k === 'fps') $('fpsOv').hidden = !view.fps
  }
  applyView()
  // Bild malen: Sichtfeld-Zusatz nur für dieses Bild aufschlagen (Spiele setzen fov selbst).
  // Nachbearbeitung (post.js) je Stil + Stufe; Bewegungsunschärfe wächst mit dem Kamera-Tempo.
  post = createPost(renderer, scene, camera)
  const lastCam = new THREE.Vector3(); let motion = 0, shownFx = ''
  const draw = (dt = 1 / 60) => {
    const off = photo?.on ? 0 : view.fov
    if (off) { camera.fov = Math.max(10, Math.min(150, camera.fov + off)); camera.updateProjectionMatrix() }
    const v = camera.position.distanceTo(lastCam) / Math.max(dt, 1e-3); lastCam.copy(camera.position)
    // Sprünge (Neustart, Test-Schritte, Kamerawechsel) sind kein Tempo → keine Unschärfe
    const want = photo?.on || window.__hub.manual || v > 120 ? 0 : Math.min(1, Math.max(0, (v - 15) / 40)) * 0.45 * Math.min(1, 1 / 60 / Math.max(dt, 1e-3))
    motion = want === 0 ? 0 : motion + (want - motion) * 0.1
    post.render(api?.style || 'toon', api?.quality || tier, motion)
    if (off) { camera.fov -= off; camera.updateProjectionMatrix() }
    const fx = post.info.effects.join(' · '); if (fx !== shownFx) { shownFx = fx; metrics.effekte = fx || 'keine' }
  }
  photo = createPhoto({ stage: $('stage'), canvas, camera, post, renderer, resize, draw: () => draw(), getApi: () => api, hud, onChange: on => { if (!on) input.read() } })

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
    api?.dispose(); api = null // Hauptschleife wartet, bis das neue Spiel fertig ist
    $('overOv').classList.add('hidden')
    const { trackSurface, ...lw } = liveWorld
    liveSpec = { ...game, slug, quality: tier, camera: [...game.camera], world: { ...game.world, ...lw }, ...(trackSurface ? { track: { ...game.track, surface: trackSurface } } : {}) }
    tuneUI?.started() // Neustart-Hinweis zurücksetzen: das neue Spiel nutzt die aktuellen Werte
    const next = runGame({ R, scene, camera, renderer, spec: liveSpec, audio, hud })
    await next.init(restore)
    api = next
    syncChips(); syncPause()
  }
  // Neustart behält Stil, Grafik und Kamera aus der Ansicht
  restartGame = async () => {
    const prev = api && { s: api.style, q: api.quality, c: api.camera }
    await startGameWithHooks(null)
    if (prev) { if (prev.s !== api.style) api.setStyle(prev.s); if (prev.q !== api.quality) api.setQuality(prev.q); api.setCamera(prev.c); syncChips() }
    hud.toast('Neustart', 700)
  }

  $('playBtn').onclick = async () => { const ok = await audio.unlock(); metrics.audio = ok ? 'an' : 'blockiert'; running = true; $('startOv').classList.add('hidden'); canvas.focus?.(); renderMetrics() }
  $('againBtn').onclick = async () => { await startGameWithHooks(null); running = true }

  // Hauptschleife
  let last = performance.now(), acc = 0, metricT = 0, fpsT = 0
  const DT = 1 / 60
  function frame(now) {
    const realDt = Math.min(0.1, (now - last) / 1000); last = now
    const t = performance.now()
    if (api && photo.on) { photo.update(realDt); draw(realDt) }
    else if (api) {
      const i = input.read()
      // Während einer Motocross-Wiederholung ist P „weiter“ (überspringen), nicht Pause
      if (i.pause && running && !api.moto?.replay?.on) { api.g.paused = !api.g.paused; hud.toast(api.g.paused ? 'Pause' : 'Weiter', 700) }
      syncPause()
      if (i.camNext) setTimeout(syncChips)
      api.setInput(running ? i : { throttle: 0, steer: 0 })
      if (running) {
        acc = Math.min(acc + realDt * api.g.fx.timeScale() * view.speed, 5 * DT)
        while (acc >= DT) { api.step(DT); acc -= DT }
      }
      api.render(realDt)
      draw(realDt)
    }
    stats.frame(performance.now() - t + 0)
    metricT += realDt
    fpsT += realDt
    if (view.fps && fpsT > 0.5) { fpsT = 0; const s = createSnap(); $('fpsOv').textContent = `${s.fps} fps · p95 ${s.p95} ms${view.speed !== 1 ? ` · ${String(view.speed).replace('.', ',')}×` : ''}` }
    if (metricT > 1) { metricT = 0; const s = createSnap(); metrics.fps = s.fps; metrics.p95 = s.p95; adapt(s.fps); if (!$('pv-system').hidden) renderMetrics() }
    if (!window.__hub.manual) requestAnimationFrame(frame)
  }
  // Sicherheitsnetz: auf Hoch/Ultra 5 s lang unter 40 fps → einmal eine Stufe runter (nicht bei fester oder eigener Wahl)
  let slow = 0
  function adapt(fps) {
    if (tierDowngraded || hashTier || window.__hub.manual || photo.on || !running || document.hidden || !api || api.g.paused) { slow = 0; return }
    if (!['high', 'ultra'].includes(api.quality) || store.get('spielwerk-grafik', '')) return
    slow = fps < 40 ? slow + 1 : 0
    if (slow >= 5) { tierDowngraded = true; const k = api.quality === 'ultra' ? 'high' : 'medium'; setTier(k); metrics.stufe = TIER_NAMES[k] + ' (automatisch gesenkt)'; hud.toast(`Grafik auf ${TIER_NAMES[k]} – für flüssiges Spiel`, 2200) }
  }
  // fps aus echten Frame-Abständen
  const gaps = []; let lastF = performance.now()
  const createSnap = () => { const avg = gaps.reduce((a, b) => a + b, 0) / (gaps.length || 1); const s = [...gaps].sort((a, b) => a - b); return { fps: Math.round(1000 / (avg || 1)), p95: s.length ? s[Math.floor(s.length * 0.95)].toFixed(1) : 0 } }
  const gapTick = now => { gaps.push(now - lastF); lastF = now; if (gaps.length > 120) gaps.shift(); if (!window.__hub.manual) requestAnimationFrame(gapTick) }
  requestAnimationFrame(gapTick)
  requestAnimationFrame(frame)

  // Testschnittstelle für den Selbsttest (Headless)
  Object.assign(window.__hub, {
    backend, adapter, gpu,
    post: () => ({ ...post.info }), photo, setTier: k => setTier(k), tier: () => api?.quality,
    stepFrames(n, inp = {}) { lastCam.set(1e9, 0, 0); running = true; $('startOv').classList.add('hidden'); for (let k = 0; k < n; k++) { api.setInput({ throttle: 0, steer: 0, ...inp }); api.step(DT) } api.render(DT); draw() },
    state: () => api?.state(), camera: () => camera,
    spec: () => liveSpec,
    game: () => api,
    metrics: () => ({ ...metrics }),
    loadModel: (url, o) => import('../kit/assets.js').then(m => m.loadModel(url, { spec: liveSpec, ...o })),
    live: liveAssets, restart: () => restartGame(), gameDef: () => game,
  })
}
window.__hub = { ready: false, manual: false }
// Lokaler Starter: Chat mit Claude Code einblenden (unabhängig vom Spiel, damit er auch bei Fehlern geht).
if (document.querySelector('meta[name=spielwerk-token]')) import('./chat.js').then(m => m.startChat()).catch(e => console.error('Chat', e))
boot().catch(e => { console.error(e); $('loadTxt').textContent = 'Fehler beim Start: ' + (e?.message || e); window.__hub.error = String(e?.stack || e) })
