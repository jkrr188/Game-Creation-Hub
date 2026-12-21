import {rideMenu} from './mx-ride.js'
import {parks,parkTrack} from '../kit/moto/parks.js'
import { mountBenchmark } from './benchmark.js'
// Hub: Oberfläche + Spiel-Vorschau. Lädt Engine, Physik und das aktive Spiel.
import { bootWithHot } from '../kit/hot.js'
import { gameLooks } from './game-looks.js'
import { STYLES, styleId } from '../kit/styles.js'
import { CATALOG } from '../kit/models.js'
import { isCoarsePointer } from '../kit/input.js'
import { loadTune, mountTune, mountGroups, setupSearch, store, same } from './tune.js'
import { mountKeys } from './keys.js'
import { PREFS, setPrefs } from '../kit/prefs.js'
import { mountAssets } from './assets.js'
import { mountLibrary } from './library.js'
import { frameBudget } from '../kit/frame-budget.js'
import { TIER_NAMES, TIER_HINT, TIERS, renderRes, tierShadowSize } from '../kit/tiers.js'
import { GFX_ROWS, GFX_KEYS, GFX_DEF, PROFILES, profileOf, profileDefaults, toPrefs, lowPipe } from './gfx.js'
import { LIGHT_KEYS } from '../kit/prefs.js'
import { classifyGpu, autoTier, mountGpuBanner, KIND_NAMES, appInfo, perfSummary, browserInfo } from './gpu.js'
import downhill from '../../games/downhill/game.js'
import rallye from '../../games/rallye/game.js'
import strassenrausch from '../../games/strassenrausch/game.js'
import nachtflut from '../../games/nachtflut/game.js'
import {home} from './home.js'
import moto from '../../games/dreckflug-mx/game.js'
import haeuserkampf from '../../games/haeuserkampf/game.js'
import sternensprung from '../../games/sternensprung/game.js'

import projects from 'studio:projects'
const GAMES = { 'dreckflug-mx': moto, 'downhill':downhill,'rallye':rallye,'nachtflut':nachtflut,'strassenrausch':strassenrausch, 'haeuserkampf': haeuserkampf, 'sternensprung': sternensprung }
Object.assign(GAMES, projects)
let slug = 'dreckflug-mx'
try { const s = localStorage.getItem('spielwerk-spiel'); if(s==='schrott-derby'){
  // Keep the last opened legacy project recoverable without advertising it.
  GAMES[s]=(await import('../../games/schrott-derby/game.js')).default
 }
 if (Object.hasOwn(GAMES, s)) slug = s } catch { }
const probe = window.parent!==window&&location.hash.match(/^#sw-test=([a-z0-9-]+)&/)
if(probe&&Object.hasOwn(GAMES,probe[1]))slug=probe[1]
if (projects[slug]) {
  try { GAMES[slug] = (await projects[slug].load()).default }
  catch (e) { console.error('Studio', e); window.__forgeFailed = slug; slug = 'dreckflug-mx' }
}
const game = GAMES[slug]
const looks = gameLooks(game, STYLES)
const styleKey = 'spielwerk-stil:' + slug
const savedLook = looks.featured.length ? store.get(styleKey,'') : ''
let chosenStyle = Object.hasOwn(STYLES,savedLook) ? savedLook : game.style
let lookSelector, selectStyle

const $ = id => document.getElementById(id)
const t0 = performance.now()
const APP = appInfo()
// Spielwerk-App: Lebenszeichen, sobald die Seite wirklich zeichnet (sonst startet die App im sicheren Grafik-Modus neu)
if (APP?.ready) requestAnimationFrame(() => requestAnimationFrame(() => { try { APP.ready() } catch { } }))
const metrics = { laeuft: APP ? `Spielwerk-App ${APP.version}${APP.gpuMode === 'safe' ? ' (sicherer Grafik-Modus)' : APP.gpuMode === 'off' ? ' (GPU-Extras aus)' : ''}` : `Browser (${{ chrome: 'Chrome', edge: 'Edge', firefox: 'Firefox', safari: 'Safari' }[browserInfo().br] || 'unbekannt'})`, backend: '…', webgpu: '…', gpu: '…', gpuArt: '…', stufe: '…', effekte: '…', aufloesung: '…', fps: 0, p95: 0, ladezeit: '…', engine: '…', cache: '…', zustand: 'neu', touch: isCoarsePointer() ? 'ja' : 'nein', audio: 'aus' }
const CAM_NAMES = { chase: 'Verfolger', topdown: 'Top-Down', ego: 'Ego' }
// Grafikstufe: #q=ultra (Tests) > Jonis Wahl (gespeichert) > automatisch nach Grafikkarte
const hashTier = (location.hash.match(/q=(low|medium|high|ultra|kino)/) || [])[1] || null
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
let captureFeedback, exportSource = null
let liveSpec = null, restartGame = null, tuneUI = null
// Ansicht-Einstellungen (für jedes Spiel gleich), gespeichert im Browser ('spielwerk-ansicht').
// Welche Kamera-/Ton-Zeilen erscheinen, hängt von der Laufzeit ab (Verfolger-Kamera, Maus-Blick, Motor-Klang).
const RT = ['trail','foot','huepf','moto'].includes(game.runtime) ? game.runtime : 'car'
const rally = RT==='trail' && game.route?.bike===false
const CAPS = { camDist: RT === 'car' || RT === 'moto', mouse: RT === 'foot' || RT === 'huepf', engine: rally || RT === 'car' || RT === 'moto' }
// Grafik: Profil (Spiel-Art) + Zeilen aus gfx.js. Standard = Profil, Jonis Änderungen getrennt gespeichert.
const GAME_PROFILE = profileOf(game.graphics?.preset)
const GAME_GFX = (() => { const { preset, ...x } = game.graphics || {}; return x })()
const VIEW_ROWS = [
  ...GFX_ROWS.flatMap(r => r.key === 'aa' ? [r, { group: r.group, key: 'fps', label: 'FPS-Anzeige', type: 'toggle', def: false, hint: 'Bilder pro Sekunde, Bildzeit-Verlauf und Auflösung (intern → Bild) unten links im Spiel', search: 'frametime fps bildrate auflösung' }] : [r]),
  // „Blick“ (für alle Spiele gleich) – getrennt von der Spiel-Gruppe „Kamera“ unter Werte
  { group: 'Blick', key: 'fov', label: 'Weitwinkel', min: -20, max: 30, step: 1, unit: '°', def: 0, hint: 'Grad zusätzlich zum Sichtfeld des Spiels: mehr = weiter Blick, mehr Tempo-Gefühl', search: 'fov sichtfeld kamera' },
  CAPS.camDist && { group: 'Blick', key: 'camDist', label: 'Kamera-Abstand', min: 60, max: 180, step: 5, unit: '%', def: 100, hint: 'Abstand der Verfolger-Kamera', search: 'distanz kamera' },
  CAPS.mouse && { group: 'Blick', key: 'sens', label: 'Maus-Tempo', min: 20, max: 300, step: 5, unit: '%', def: 100, hint: 'Empfindlichkeit beim Umsehen mit der Maus', search: 'maus empfindlichkeit sensitivity' },
  CAPS.mouse && { group: 'Blick', key: 'invertY', label: 'Maus Y umkehren', type: 'toggle', def: false, hint: 'Maus nach vorn = nach unten schauen', search: 'invert' },
  { group: 'Ton', key: 'vol', label: 'Gesamt', min: 0, max: 100, step: 5, unit: '%', def: 100, search: 'lautstärke volume master' },
  { group: 'Ton', key: 'sfx', label: 'Effekte', min: 0, max: 100, step: 5, unit: '%', def: 100, hint: 'Schüsse, Treffer, Sprünge, Jubel', search: 'lautstärke sound' },
  CAPS.engine && { group: 'Ton', key: 'engine', label: 'Motor', min: 0, max: 100, step: 5, unit: '%', def: 100, search: 'lautstärke motor' },
  { group: 'Spiel', key: 'speed', label: 'Spieltempo', min: 0.25, max: 2, step: 0.05, unit: '×', def: 1, digits: 2, hint: 'Zeitlupe oder Zeitraffer (Physik bleibt genau)', search: 'zeitlupe zeit' },
].filter(Boolean)
const validFor = (r, v) => typeof v === typeof r.def && (r.type !== 'choice' || r.options.some(o => o[0] === v)) && (typeof v !== 'number' || (v >= Math.min(r.min, r.max) && v <= Math.max(r.min, r.max)))
const view = Object.fromEntries(VIEW_ROWS.filter(r => !r.gfx).map(r => [r.key, r.def]))
const sv0 = store.obj('spielwerk-ansicht')
for (const r of VIEW_ROWS) if (!r.gfx && validFor(r, sv0[r.key])) view[r.key] = sv0[r.key]
// Grafik-Profil ('spiel' = wie game.js) und Jonis eigene Grafik-Werte
let profile = store.get('spielwerk-grafik-profil', 'spiel'); if (profile !== 'spiel' && !PROFILES[profile]) profile = 'spiel'
const profileKey = () => profile === 'spiel' ? GAME_PROFILE : profile
let gdefs = profileDefaults(profileKey(), profile === 'spiel' ? GAME_GFX : {})
const own = {}
{
  let o = store.get('spielwerk-grafik-eigen', null)
  // Ältere Version: Grafik-Werte lagen in 'spielwerk-ansicht' → als eigene Werte übernehmen
  if (!o || typeof o !== 'object' || Array.isArray(o)) { o = {}; for (const k of GFX_KEYS) if (k in sv0 && sv0[k] !== GFX_DEF[k]) o[k] = sv0[k] }
  for (const r of GFX_ROWS) if (validFor(r, o[r.key]) && o[r.key] !== gdefs[r.key]) own[r.key] = o[r.key]
}
const gfxVal = k => k in own ? own[k] : gdefs[k]
const gfxAll = () => Object.fromEntries(GFX_KEYS.map(k => [k, gfxVal(k)]))
// An das Kit weitergeben (Licht, Effekte, Farbe, Auflösung, Details, Kamera, Maus)
const syncPrefs = () => setPrefs({ ...toPrefs(gfxAll()), lowPipe: !!lowPipe(own), ownKeys: Object.keys(own), camDist: (view.camDist ?? 100) / 100, sens: (view.sens ?? 100) / 100, invertY: !!view.invertY })
syncPrefs()
let applyView = () => { }, applyAniso = () => { }, res = { ratio: 1, internal: 1 }
let post = null, photo = null
// Stil-Vorschaubilder (Ansicht → Art-Style): pro Spiel im Browser gespeichert, entstehen nach 2,5 s Spielen im Stil oder per „Alle ansehen“
let sweepThumbs = null
const thumbs = { since: performance.now(), done: new Set(), key: 'spielwerk-stilbild:' + slug, busy: false }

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
// Zahlen überall deutsch (Komma, Punkt als Tausender nur ab 5 Stellen)
const nf = (v, d = 0) => (+v).toLocaleString('de-DE', { minimumFractionDigits: d, maximumFractionDigits: d })
const METRIC_LABEL = { aufloesung: 'Auflösung', laeuft: 'Läuft in', backend: 'Grafik-Backend', webgpu: 'WebGPU', gpu: 'GPU', gpuArt: 'GPU-Art', stufe: 'Grafikstufe', effekte: 'Effekte', fps: 'FPS', p95: 'Bildzeit p95', ladezeit: 'Ladezeit bis Bild', engine: 'Engine geladen', cache: 'Engine aus Cache', zustand: 'Zustand', touch: 'Touch', audio: 'Klang' }
const metricText = (k, v) => k === 'p95' ? (typeof v === 'number' ? nf(v, 1) + ' ms' : v) : k === 'fps' && typeof v === 'number' ? nf(v) : String(v)
function renderMetrics() {
  // Inspektor-Zeilen wie in Werte/Ansicht: Name links, Wert rechts, Haarlinien
  const dl = $('metrics'); dl.textContent = ''
  for (const [k, v] of Object.entries(metrics)) {
    const row = document.createElement('div'); row.className = 'mrow'
    const dt = document.createElement('dt'); dt.textContent = METRIC_LABEL[k]; const dd = document.createElement('dd'); dd.textContent = metricText(k, v); dd.title = dd.textContent
    row.append(dt, dd); dl.append(row)
  }
}
const disp = {} // Darstellung: Stil, Kamera, Grafikstufe wie im laufenden Spiel
let viewUI = null, keysUI = null, autoTierNow = null
// Nur Touch, keine Maus/Tastatur (Handy): Tastenbelegung ist dort egal → Reiter „Tasten“ aus
const touchOnly = isCoarsePointer() && !matchMedia('(any-pointer:fine)').matches
let searching = false
// Werkzeugleiste (Voreinstellungen, A/B) steht oben fest, nur unter „Werte“ und nicht während einer Suche
const syncBar = () => { const t = document.querySelector('#side [role=tab][aria-selected=true]'); $('tuneBar').hidden = t?.id !== 'tab-werte' || searching || !tuneRows.length }
function setupTabs() {
  if (touchOnly) { $('tab-tasten').hidden = true; $('pv-tasten').hidden = true }
  const tabs = [...document.querySelectorAll('#side [role=tab]')].filter(t => !t.hidden)
  const pick = (t, focus) => {
    for (const x of tabs) { const on = x === t; x.setAttribute('aria-selected', on); x.tabIndex = on ? 0 : -1; $(x.getAttribute('aria-controls')).hidden = !on }
    if (focus) t.focus(); store.set('spielwerk-tab', t.id); if (t.id === 'tab-system') renderMetrics()
    $('finder').hidden = t.id === 'tab-assets' || t.id === 'tab-system'
    syncBar()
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
  sel.onchange = () => { const k = sel.value; if (k === slug) return; window.__hotSnapshot?.(); try { sessionStorage.setItem('sw-play',k);localStorage.setItem('spielwerk-spiel', k) } catch { } location.reload() }
  setupTabs()
  // Ansicht: Darstellung (Stil, Kamera, Stufe, Fotomodus) + Grafik-Details + Kamera + Ton + Spiel, als Inspektor-Gruppen
  const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
  const photoRow = h('div', 'trow act'); photoRow.append(h('span', 'mk'), h('span', 'tl', 'Fotomodus'), h('span'))
  const pb = h('button', 'btn sm', 'Starten'); pb.id = 'photoBtn'; pb.type = 'button'; pb.title = 'Spiel hält an, freie Kamera, Tiefenunschärfe, Foto in doppelter Auflösung'
  pb.append(h('kbd', null, 'F')); pb.onclick = () => photo?.enter()
  const pc = h('div', 'tctl'); pc.append(pb); photoRow.append(pc)
  const qHint = h('p', 'rowline'); qHint.id = 'qualityHint'
  const thumbRow = h('div', 'trow act'); thumbRow.append(h('span', 'mk'), h('span', 'tl', 'Stil-Vorschau'), h('span'))
  const tb = h('button', 'btn sm', 'Alle ansehen'); tb.id = 'styleThumbs'; tb.type = 'button'; tb.title = 'Malt jeden Art-Style einmal im aktuellen Spiel und zeigt ihn als Vorschaubild'
  tb.onclick = () => sweepThumbs?.(); const tc = h('div', 'tctl'); tc.append(tb); thumbRow.append(tc)
  const fxRow = h('p', 'rowline'); fxRow.id = 'fxNow'
  const resetRow = h('div', 'trow act'), resetTxt = h('span', 'tl'), resetBtn = h('button', 'btn sm', 'Zurücksetzen')
  resetBtn.type = 'button'; resetBtn.id = 'gfxReset'; resetBtn.title = 'Alle eigenen Grafik-Änderungen löschen – zurück auf das Profil'
  const resetCtl = h('div', 'tctl'); resetCtl.append(resetBtn); resetRow.append(h('span', 'mk'), resetTxt, h('span'), resetCtl)
  disp.style = styleId(spec.style); disp.cams = spec.camera[0]; disp.quality = spec.quality
  const DISP_ROWS = [
    { group: 'Darstellung', key: 'style', id: 'styles', label: 'Art-Style', type: 'tiles', def: styleId(spec.style), options: looks.options, swatch: Object.fromEntries(Object.entries(STYLES).map(([k, v]) => [k, v.sw])), tileGroups: looks.groups, hint: 'Look der ganzen Welt: Licht, Materialien, Himmel und Bild-Effekte. Vorschaubilder entstehen beim Spielen (oder „Alle ansehen“).', search: 'stil look artstyle ' + looks.options.flat().join(' ').toLowerCase() + ' ' + Object.values(STYLES).map(v => v.name).join(' ').toLowerCase() },
    { group: 'Darstellung', type: 'custom', el: thumbRow, label: 'Stil-Vorschau', search: 'stil vorschau bilder art-style' },
    spec.camera.length > 1 && { group: 'Darstellung', key: 'cams', id: 'cams', label: 'Kamera', type: 'choice', def: spec.camera[0], options: spec.camera.map(c => [c, CAM_NAMES[c] || c]), search: 'ansicht perspektive' },
    { group: 'Darstellung', key: 'quality', id: 'quality', label: 'Grafikstufe', type: 'choice', def: spec.quality, options: Object.entries(TIER_NAMES).map(([k, v]) => [k, v, TIER_HINT[k]]), hint: 'Standard = automatisch nach Grafikkarte', search: 'qualität preset tier' },
    { group: 'Darstellung', type: 'custom', el: qHint, label: 'Grafikstufe', search: 'grafikstufe' },
    { group: 'Darstellung', type: 'custom', el: photoRow, label: 'Fotomodus', search: 'foto screenshot bild' },
    { group: 'Grafik-Profil', key: 'profile', id: 'gfxProfile', label: 'Profil', type: 'choice', def: 'spiel', options: [['spiel', `Spiel (${PROFILES[GAME_PROFILE].name})`, 'Spiel-Standard: wie im Spiel festgelegt'], ...Object.entries(PROFILES).map(([k, p]) => [k, p.name, p.hint])], hint: 'Grafik-Voreinstellung je Spiel-Art. Deine eigenen Änderungen darunter gelten zusätzlich (gelber Strich).', search: 'preset profil voreinstellung rennspiel shooter hüpfspiel strategie foto kino leistung qualität' },
    { group: 'Grafik-Profil', type: 'custom', el: resetRow, label: 'Profil zurücksetzen', search: 'preset zurücksetzen eigene änderungen reset' },
    { group: 'Grafik-Profil', type: 'custom', el: fxRow, label: 'Aktive Effekte', search: 'effekte aktiv' },
  ].filter(Boolean)
  const vrows = [...DISP_ROWS, ...VIEW_ROWS]
  const isDisp = r => r.key in disp && DISP_ROWS.includes(r)
  const setView = (k, v) => { view[k] = v; viewUI.ctl.get(k)?.set(v); store.set('spielwerk-ansicht', view); applyView(k); viewUI.refresh() }
  // Grafik: eigene Werte (gleich Profil-Standard = nicht gespeichert), Profil wechseln, alles zurück aufs Profil
  const syncReset = () => { const n = Object.keys(own).length; resetTxt.textContent = n ? `${n} eigene Änderung${n > 1 ? 'en' : ''}` : 'Keine eigenen Änderungen'; resetBtn.disabled = !n }
  const setGfx = (k, v) => { if (same(v, gdefs[k])) delete own[k]; else own[k] = v; store.set('spielwerk-grafik-eigen', own); syncPrefs(); viewUI.ctl.get(k)?.set(v); applyView(k); viewUI.refresh(); syncReset() }
  const setDefs = () => {
    gdefs = profileDefaults(profileKey(), profile === 'spiel' ? GAME_GFX : {})
    for (const k of Object.keys(own)) if (same(own[k], gdefs[k])) delete own[k]
    store.set('spielwerk-grafik-eigen', own)
    for (const k of GFX_KEYS) { const c = viewUI.ctl.get(k); if (!c) continue; c.r.def = gdefs[k]; const f = c.el.querySelector('.field'); if (f) f.style.setProperty('--d', Math.max(0, Math.min(1, (gdefs[k] - c.r.min) / (c.r.max - c.r.min || 1)))); c.set(gfxVal(k)) }
    syncPrefs(); applyView(); viewUI.refresh(); syncReset()
  }
  const setProfile = v => { profile = v; store.set('spielwerk-grafik-profil', v); viewUI.ctl.get('profile')?.set(v); setDefs() }
  resetBtn.onclick = () => { for (const k of Object.keys(own)) delete own[k]; setDefs() }
  const setDisp = (k, v) => {
    disp[k] = v
    if (k === 'style') {
      chosenStyle = v
      if (looks.featured.length) store.set(styleKey,v)
      api?.setStyle(v)
      thumbs.since = performance.now()
    }
    else if (k === 'cams') api?.setCamera(v)
    else { setTier(v); store.set('spielwerk-grafik', hashTier || v !== autoTierNow ? v : '') }
    syncChips()
  }
  selectStyle = id => { if(api && !thumbs.busy) setDisp('style',id) }
  viewUI = mountGroups($('view'), vrows, {
    value: r => isDisp(r) ? disp[r.key] : r.key === 'profile' ? profile : r.gfx ? gfxVal(r.key) : view[r.key],
    apply: (r, v) => isDisp(r) ? setDisp(r.key, v) : r.key === 'profile' ? setProfile(v) : r.gfx ? setGfx(r.key, v) : setView(r.key, v), closedKey: 'spielwerk-ansicht-zu',
  })
  for (const k of GFX_KEYS) { const c = viewUI.ctl.get(k); if (c) { c.r.def = gdefs[k]; const f = c.el.querySelector('.field'); if (f) f.style.setProperty('--d', Math.max(0, Math.min(1, (gdefs[k] - c.r.min) / (c.r.max - c.r.min || 1)))); c.set(gfxVal(k)) } }
  viewUI.refresh(); syncReset()
  if (slug === 'dreckflug-mx') {
    for (const id of looks.featured) viewUI.ctl.get('style')?.thumb(id, 'games/' + slug + '/assets/looks/' + id + '.jpg')
  }
  { const st = viewUI.ctl.get('style'), all = store.obj(thumbs.key); for (const [k, url] of Object.entries(all)) if (STYLES[k] && typeof url === 'string' && url.startsWith('data:image/')) st?.thumb(k, url) }
  // Tasten
  keysUI = mountKeys($('keymap'), { slug, runtime: rally?'rally':RT })
  // Spiel-Werte
  tuneUI = mountTune($('tune'), $('tuneFoot'), tuneRows, { slug, game, live: () => liveSpec, api: () => api, restart: () => restartGame?.(), bar: $('tuneBar'), onCompare: on => { $('abBadge').hidden = !on } })
  syncBar()
  // Suche über Werte, Ansicht und Tasten
  setupSearch($('setSearch'), $('setSearchX'), ['werte', 'ansicht', 'tasten'].filter(k => !$('tab-' + k).hidden).map(k => ({ pane: $('pv-' + k), tab: $('tab-' + k) })), on => { searching = on; syncBar() })
  addEventListener('keydown', e => {
    if (e.key !== '/' || e.ctrlKey || e.metaKey || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    e.preventDefault(); const t = document.querySelector('#side [role=tab][aria-selected=true]')
    if (!['tab-werte', 'tab-ansicht', 'tab-tasten'].includes(t?.id) || t.hidden) $('tab-werte').click()
    $('setSearch').focus()
  })
  // Ego-Shooter: T schaltet im Spiel durch die Haupt-Stile (Spec styleKeys, sonst Realistisch → Neon-Nacht → Comic)
  if (RT === 'foot') addEventListener('keydown', e => {
    if (e.code !== 'KeyT' || e.repeat || e.ctrlKey || e.metaKey || e.altKey || !api || !running || photo?.on || thumbs.busy || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    const list = (game.styleKeys || ['realistic', 'neon', 'comic']).filter(s => STYLES[s]); if (!list.length) return
    const n = list[(list.indexOf(styleId(api.style)) + 1) % list.length]
    api.setStyle(n); thumbs.since = performance.now(); syncChips(); hud.toast('Stil: ' + STYLES[n].name, 1100)
  })
  $('setSearch').addEventListener('input', () => {
    // Keine Treffer im offenen Reiter, aber woanders: dorthin wechseln
    const t = document.querySelector('#side [role=tab][aria-selected=true]'), hits = x => +($(x).querySelector('.hits')?.textContent || 0)
    if (!$('setSearch').value.trim() || !t || hits(t.id) > 0) return
    const other = ['tab-werte', 'tab-ansicht', 'tab-tasten'].find(x => !$(x).hidden && hits(x) > 0); if (other) $(other).click()
  })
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
    const txt = 'Spielwerk Messwerte\n' + Object.entries(metrics).map(([k, v]) => `${METRIC_LABEL[k]}: ${metricText(k, v)}`).join('\n') + `\nUA: ${navigator.userAgent}\nBildschirm: ${innerWidth}x${innerHeight} @${devicePixelRatio}`
    try { await navigator.clipboard.writeText(txt); $('copyMsg').textContent = 'Kopiert – einfach in den Chat einfügen.' }
    catch { $('copyMsg').textContent = 'Kopieren blockiert. Bitte die Werte oben abtippen oder einen Screenshot schicken.' }
  }
  $('forceWebgl').onclick = () => { location.hash = webglForced ? '' : '#webgl'; location.reload() }
  $('forceWebgl').textContent = webglForced ? 'WebGPU erlauben' : 'WebGL erzwingen'
  // Nur in der Spielwerk-App: Grafik-Modus umschalten (App startet neu)
  if (APP?.setGpuMode && (APP.gpuMode === 'full' || APP.gpuMode === 'safe')) {
    const b = $('gpuMode'), safe = APP.gpuMode === 'safe'
    b.hidden = false
    b.textContent = safe ? 'Volle Grafik wieder probieren' : 'Sicherer Grafik-Modus'
    b.title = safe ? 'Startet die App mit Vulkan/WebGPU neu' : 'Startet die App ohne Vulkan-Extras neu – hilft, wenn das Bild flackert, schwarz bleibt oder abstürzt'
    b.onclick = async () => { b.disabled = true; $('copyMsg').textContent = 'Spielwerk-App startet neu …'; try { if (!(await APP.setGpuMode(safe ? 'full' : 'safe'))) throw 0 } catch { b.disabled = false; $('copyMsg').textContent = 'Umschalten ging nicht.' } }
  }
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
  lookSelector?.show(styleId(api.style))
  disp.style = styleId(api.style); disp.cams = api.camera; disp.quality = api.quality
  for (const k of ['style', 'cams', 'quality']) viewUI?.ctl.get(k)?.set(disp[k])
  viewUI?.refresh()
  $('qualityHint').textContent = TIER_HINT[api.quality] || ''
}
// Stufe wechseln: Spiel (Schatten, Details), Nachbearbeitung und Pixeldichte ziehen nach
function setTier(k) {
  if (!TIERS.includes(k)) return
  tier = k; api?.setQuality(k); applyView('scale'); applyAniso(); syncChips()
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
    import('../kit/render.js'), import('three/webgpu'), ['trail','moto'].includes(RT)?{initPhysics:()=>null}:import('../kit/physics.js'), rally?import('../kit/rally/index.js').then(m=>m.runRally):RT==='trail'?import('../kit/trail.js').then(m=>m.runTrail):game.runtime === 'foot' ? import('../kit/foot/index.js').then(m => m.runFoot) : game.runtime === 'huepf' ? import('../kit/huepf/index.js').then(m => m.runHuepf) : game.runtime === 'moto' ? import('../kit/moto.js').then(m => m.runMoto) : import('../kit/runtime.js').then(m => m.runGame), import('../kit/input.js'), import('../kit/audio.js'), import('../kit/post.js'), import('./photo.js'),
  ])
  $('loadTxt').textContent = 'Starte Physik …'
  const R = await initPhysics()
  const canvas = $('c')
  const { renderer, backend, adapter } = await createRenderer(canvas, webglForced ? 'webgl' : 'auto')
  metrics.backend = backend === 'webgpu' ? 'WebGPU' : 'WebGL2'; metrics.gpu = adapter; metrics.webgpu = backend === 'webgpu' ? 'an' : 'aus'
  // Ohne WebGPU bleiben Spiegelungen, indirektes Licht und Lichtstrahlen auf „Auto“ aus → das steht direkt am Schalter
  if (backend !== 'webgpu') for (const k of ['ssr', 'ssgi', 'rays']) {
    const el = viewUI?.ctl.get(k)?.el.querySelector('[data-k="auto"], option[value="auto"]')
    if (el) { el.textContent = 'Auto (aus)'; el.title = 'Auto: braucht WebGPU – hier aus. „An“ erzwingt es (langsam).' }
  }
  // Grafikkarte einordnen, Stufe wählen, Hinweis zeigen, wenn die starke GPU nicht genutzt wird
  const gpu = { backend, name: adapter, kind: classifyGpu(adapter, backend) }
  metrics.gpuArt = KIND_NAMES[gpu.kind] || gpu.kind
  const autoT = autoTier(gpu.kind, adapter)
  { const saved = store.get('spielwerk-grafik', ''); tier = tier || (TIERS.includes(saved) ? saved : autoT) }
  // Standard der Grafikstufe = Automatik (Zurücksetzen-Pfeil führt dorthin zurück)
  autoTierNow = hashTier || autoT
  { const c = viewUI?.ctl.get('quality'); if (c) { c.r.def = autoTierNow; c.set(tier) } }
  metrics.stufe = TIER_NAMES[tier] + (hashTier ? ' (fest)' : store.get('spielwerk-grafik', '') ? ' (deine Wahl)' : ' (automatisch)')
  gpu.banner = mountGpuBanner($('gpuBanner'), gpu)
  { const p = perfSummary(gpu, APP); gpu.where = p.where; gpu.full = p.full; const el = $('perfState'); el.textContent = p.text; el.classList.toggle('ok', p.full) }
  if (APP) APP.gpuStatus().then(st => { const f = st?.status; if (f) { metrics.laeuft += ` · Vulkan ${/^enabled/.test(f.vulkan) ? 'an' : 'aus'}`; renderMetrics() } }).catch(() => { })
  const scene = new THREE.Scene()
  exportSource = scene
  const camera = new THREE.PerspectiveCamera(62, 1, 0.1, 600)
  const stats = createStats()
  const audio = createAudio()
  const input = createInput(canvas, { rally, moto:RT==='moto', touchRoot: $('touchRoot'), labels: game.touchLabels })
  const resize = () => { const r = $('stage').getBoundingClientRect(); renderer.setSize(r.width, r.height, false); camera.aspect = r.width / Math.max(1, r.height); camera.updateProjectionMatrix() }
  new ResizeObserver(resize).observe($('stage')); resize()
  const budget=frameBudget()
  let adaptive=1
  let paintFPS = () => {}
  applyView = k => {
    syncPrefs()
    // Auflösung: bei jeder Änderung neu (Niedrig ohne eigene Effekte rechnet „Leistung“ einfach mit kleinerer Zeichenfläche)
    { const q = api?.quality || tier, r = renderRes(q, devicePixelRatio, PREFS.scale, PREFS.aa, q === 'low' && !PREFS.lowPipe)
      // Ego-Shooter auf Ultra: Bildschirm-Auflösung statt 1,5-facher Überabtastung (SMAA glättet schon) – mehr Bilder, weniger Eingabeverzögerung
      if (['foot','moto','trail'].includes(RT) && q === 'ultra' && PREFS.scale === 'auto' && PREFS.aa !== 'ssaa') r.ratio = Math.min(r.ratio, Math.max(1, Math.min(devicePixelRatio || 1, 2)))
      if(k!=='budget')adaptive=budget(0,0)
      if(PREFS.scale==='auto'&&PREFS.aa!=='ssaa')r.ratio*=adaptive
      if (r.ratio !== res.ratio || r.internal !== res.internal || !k) { res = r; renderer.setPixelRatio(res.ratio); resize() } }
    if (!k || k === 'vol') audio.setVolume(view.vol / 100)
    if (!k || k === 'sfx' || k === 'engine') audio.setMix({ sfx: view.sfx / 100, engine: (view.engine ?? 100) / 100 })
    if (!k || k === 'fps') { $('fpsOv').hidden = !view.fps; if (view.fps) paintFPS() }
    syncPrefs()
    // Licht, Schatten, Nebel, Sichtweite stecken im Stil: Stil neu anwenden (wie beim Stufenwechsel), Effekte baut post.js selbst neu
    if (api && k && (LIGHT_KEYS.includes(k) || k === 'deco')) api.setQuality(api.quality)
    if (!k || k === 'aniso') applyAniso()
  }
  // Texturfilter (anisotrop) auf alle Bilder der Szene: Auto = nach Stufe (Niedrig 2×, Mittel 4×, Hoch 8×, sonst 16×)
  const TEXK = ['map', 'normalMap', 'roughnessMap', 'aoMap', 'metalnessMap', 'emissiveMap', 'bumpMap']
  applyAniso = () => {
    const q = api?.quality || tier, want = PREFS.aniso === 'auto' ? ({ low: 2, medium: 4, high: 8 }[q] ?? 16) : PREFS.aniso
    scene.traverse(o => { for (const m of [].concat(o.material || [])) for (const k of TEXK) { const t = m[k]; if (t?.isTexture && t.image && t.anisotropy !== want) { t.anisotropy = want; t.needsUpdate = true } } })
  }
  applyView()
  // Bild malen: Sichtfeld-Zusatz nur für dieses Bild aufschlagen (Spiele setzen fov selbst).
  // Nachbearbeitung (post.js) je Stil + Stufe; Bewegungsunschärfe wächst mit dem Kamera-Tempo.
  post = createPost(renderer, scene, camera)
  const lastCam = new THREE.Vector3(); let motion = 0, shownFx = ''
  const drawInfo = { far: 0 }
  captureFeedback = () => {
    if (!api) return null
    const picture = document.createElement('canvas')
    picture.width = 640
    picture.height = Math.min(800, Math.round(640 * canvas.height / Math.max(1, canvas.width)))
    draw()
    picture.getContext('2d').drawImage(canvas, 0, 0, picture.width, picture.height)
    const snapshot = api.state()
    const base = { position: snapshot.player?.p, view: camera.getWorldDirection(new THREE.Vector3()).toArray(), fps: metrics.fps }
    const ray = new THREE.Raycaster()
    const cam = camera.clone()
    return { image: picture.toDataURL('image/jpeg', 0.65), base, pick(x, y) {
      ray.setFromCamera({ x: x * 2 - 1, y: 1 - y * 2 }, cam)
      const hit = ray.intersectObjects(scene.children, true).find(h => h.object.isMesh && h.object.visible && h.distance > 0.35)
      return hit ? { object: String(hit.object.name || hit.object.userData.role || hit.object.parent?.name || 'Mesh').slice(0, 70),
        point: hit.point.toArray().map(n => +n.toFixed(2)), pixel: [x, y] } : { pixel: [x, y] }
    } }
  }
  const draw = (dt = 1 / 60) => {
    const off = photo?.on ? 0 : view.fov
    // Sichtweite > 100 %: Nebel liegt weiter weg als die Kamera-Ferne (600 m) – Ferne mitziehen, sonst wird hart abgeschnitten.
    // Linearer Nebel: bis Nebel-Ende; Exp²-Nebel: bis ~95 % Nebel (√3 / Dichte). Höchstens 2000 m (Tiefengenauigkeit).
    const fog = scene.fog, far0 = camera.far
    const needFar = fog && PREFS.view > 1 ? Math.min(2000, (fog.isFogExp2 ? Math.sqrt(3) / Math.max(1e-5, fog.density) : fog.far) * 1.1) : 0
    // Sichtgrenze (PREFS.draw): Kamera-Ferne knapp hinter der Dunstwand, die styles.js setzt
    const cut = scene.userData.drawEnd
    if (cut) camera.far = Math.min(far0, cut * 1.1); else if (needFar > far0) camera.far = needFar
    if (off) camera.fov = Math.max(10, Math.min(150, camera.fov + off))
    if (off || camera.far !== far0) camera.updateProjectionMatrix()
    drawInfo.far = camera.far
    const v = camera.position.distanceTo(lastCam) / Math.max(dt, 1e-3); lastCam.copy(camera.position)
    // Sprünge (Neustart, Test-Schritte, Kamerawechsel) sind kein Tempo → keine Unschärfe
    const want = photo?.on || window.__hub.manual || v > 120 ? 0 : Math.min(1, Math.max(0, (v - 15) / 40)) * 0.45 * Math.min(1, 1 / 60 / Math.max(dt, 1e-3))
    motion = want === 0 ? 0 : motion + (want - motion) * 0.1
    // Tiefenunschärfe im Spiel: Fokus auf die Spielfigur (Verfolger-Abstand), im Ego-Shooter weiter weg
    if (!photo?.on) post.u.focus.value = RT === 'foot' ? 28 : RT === 'huepf' ? 9 : 9 * (PREFS.camDist || 1)
    post.render(api?.style || 'toon', api?.quality || tier, motion, res.internal)
    if (off) camera.fov -= off
    if (off || camera.far !== far0) { camera.far = far0; camera.updateProjectionMatrix() }
    // Aktive Effekte inkl. Schatten (Schärfe aus Werkstatt-Wahl oder Stufe), damit man sieht, was wirklich läuft
    const q = api?.quality || tier, shSize = typeof PREFS.shadows === 'number' ? PREFS.shadows : tierShadowSize(q)
    const list = [renderer.shadowMap.enabled && `Schatten ${shSize / 1024}K`, ...post.info.effects.filter(e => e !== 'MSAA')].filter(Boolean)
    const fx = list.join(', '); if (fx !== shownFx) { shownFx = fx; metrics.effekte = fx || 'keine'; $('fxNow').textContent = 'Aktiv: ' + (fx || 'keine Effekte, nur MSAA-Kantenglättung') }
  }
  // Vorschaubild: Bildmitte im 16:9-Ausschnitt, direkt nach dem Malen (WebGPU-Bild ist nur in diesem Durchlauf gültig)
  const thumbCv = document.createElement('canvas'); thumbCv.width = 160; thumbCv.height = 90
  const grabThumb = st => {
    try {
      const c = renderer.domElement, W = c.width, H = c.height; let sw = W, sh = W * 9 / 16; if (sh > H) { sh = H; sw = H * 16 / 9 }
      thumbCv.getContext('2d').drawImage(c, (W - sw) / 2, (H - sh) / 2, sw, sh, 0, 0, 160, 90)
      const url = thumbCv.toDataURL('image/jpeg', 0.72); thumbs.done.add(st)
      const all = store.obj(thumbs.key); all[st] = url; store.set(thumbs.key, all)
      viewUI?.ctl.get('style')?.thumb(st, url)
    } catch (e) { console.warn('Stil-Vorschau geht nicht', e); thumbs.done.add(st) }
  }
  thumbs.grab = grabThumb
  sweepThumbs = async () => {
    if (!api || photo?.on || thumbs.busy) return
    const tb = $('styleThumbs'), orig = api.style, wasP = api.g.paused
    thumbs.busy = true; tb.disabled = true; api.g.paused = true
    try {
      for (const st of Object.keys(STYLES)) {
        tb.textContent = STYLES[st].name + ' …'; api.setStyle(st); draw()
        await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))); draw(); grabThumb(st)
      }
    } finally { api.setStyle(orig); api.g.paused = wasP; thumbs.busy = false; thumbs.since = performance.now(); tb.disabled = false; tb.textContent = 'Alle ansehen'; syncChips() }
  }
  photo = createPhoto({ shortcut: RT === 'moto' ? 'F7' : 'KeyF', stage: $('stage'), canvas, camera, post, renderer, resize, draw: () => draw(), getApi: () => api, hud, onChange: on => { if (!on) input.read() } })

  let mxMenu
  let mxMode = 0, parkId = parks[0].id
  const startPreview=probe?({start})=>start(null):bootWithHot
  startPreview({
    schema: 1,
    getState: () => api ? { ...api.state(), running, game: slug } : null,
    start: async (restored) => {
      if (restored?.game !== slug) restored = null // Stand gehört zu einem anderen Spiel
      metrics.zustand = restored ? 'wiederhergestellt' : 'neu'
      wantedState = restored
      await startGameWithHooks(restored)
      if (restored?.running) { running = true; $('startOv').classList.add('hidden') }
      $('loading').classList.add('hidden')
      metrics.ladezeit = nf(Math.round(performance.now() - t0)) + ' ms'
      const res = performance.getEntriesByType('resource').filter(r => /engine|three|chunk/.test(r.name) || r.name.endsWith('.js'))
      const bytes = res.reduce((a, r) => a + (r.encodedBodySize || 0), 0), cached = res.length && res.every(r => r.transferSize === 0)
      metrics.engine = bytes ? nf(bytes / 1048576, 2) + ' MB' : 'unbekannt'
      metrics.cache = res.length ? (cached ? 'ja' : 'nein') : 'unbekannt'
      renderMetrics()
      window.__hub.ready = true
    },
  })
  async function startGameWithHooks(restore) {
    api?.dispose(); api = null // Hauptschleife wartet, bis das neue Spiel fertig ist
    $('overOv').classList.add('hidden')
    const { trackSurface, ...lw } = liveWorld
    liveSpec = { ...game, style: chosenStyle, slug, mxMode, quality: tier, camera: [...game.camera], world: { ...game.world, ...lw }, ...(trackSurface ? { track: { ...game.track, surface: trackSurface } } : {}) }
    if(mxMode===1){
      liveSpec.track=parkTrack(liveSpec.track,parkId)
      liveSpec.parkId=parkId
    }
    tuneUI?.started() // Neustart-Hinweis zurücksetzen: das neue Spiel nutzt die aktuellen Werte
    const next = runGame({ R, scene, camera, renderer, spec: liveSpec, audio, hud })
    await next.init(restore)
    api = next
    if (looks.featured.length) chosenStyle = api.style
    mxMenu?.launch()
    syncChips(); syncPause(); applyAniso()
  }
  // Neustart behält Stil, Grafik und Kamera aus der Ansicht
  restartGame = async () => {
    const prev = api && { s: api.style, q: api.quality, c: api.camera }
    await startGameWithHooks(null)
    if (prev) { if (prev.s !== api.style) api.setStyle(prev.s); if (prev.q !== api.quality) api.setQuality(prev.q); api.setCamera(prev.c); syncChips() }
    hud.toast('Neustart', 700)
  }

  if(rally){
    $('playBtn').textContent='Prüfung starten'
    const row=tuneRows.find(r=>r.key==='route.variant')
    if(row){
      const picker=document.createElement('select')
      picker.setAttribute('aria-label','Wertungsprüfung')
      Object.assign(picker.style,{display:'block',margin:'12px auto',padding:'10px',background:'#192434',color:'white',borderRadius:'8px',fontWeight:'700'})
      for(const [id,title] of row.options)picker.add(new Option(title,id))
      picker.value=game.route.variant
      picker.onchange=async()=>{
        picker.disabled=$('playBtn').disabled=true
        try{tuneUI.apply(row,Number(picker.value));await restartGame()}
        finally{picker.disabled=$('playBtn').disabled=false}
      }
      $('playBtn').before(picker)
    }
  }
  $('playBtn').onclick = async () => { const ok = await audio.unlock(); metrics.audio = ok ? 'an' : 'blockiert'; running = true; $('startOv').classList.add('hidden'); canvas.focus?.(); renderMetrics() }
  if (slug === 'dreckflug-mx') {
    const play = $('playBtn')
    // A gamepad may start the race before the browser permits audio playback.
    const launch = () => {
      running = true
      $('startOv').classList.add('hidden')
      canvas.focus?.()
    }
    $('ovPitch').textContent = 'Wähle deine Disziplin'
    const choices = document.createElement('div')
    choices.style.cssText = 'display:flex;flex-wrap:wrap;gap:8px;margin:12px 0'
    play.before(choices)
    const picker = document.createElement('select')
    picker.setAttribute('aria-label','Track Builder Strecke')
    picker.style.cssText='width:100%;font:600 15px system-ui;color:inherit;background:var(--panel);padding:10px;border:1px solid #87939d;border-radius:8px'
    const hint = document.createElement('p')
    const label = document.createElement('label')
    label.textContent='Strecke für Track Builder'
    label.style.cssText='display:block;text-align:left;font:700 12px system-ui;margin-bottom:6px'
    for(const p of parks)picker.add(new Option(p.name,p.id))
    picker.onchange=()=>{hint.textContent=parks[picker.selectedIndex].note}
    picker.onchange()
    choices.before(label,picker,hint)
    let busy = false
    for (const [mode,title] of ['Rennen','Track Builder','Jump Lab'].entries()) {
      const button = mode ? document.createElement('button') : play
      button.className = 'play'
      button.style.cssText = 'flex:1;min-width:105px;margin:0;padding:13px 10px;font-size:15px;white-space:nowrap;'+(mode?'background:#283542;color:white;border:1px solid #536474':'')
      button.textContent = title
      choices.append(button)
      button.onclick = async () => {
        if (busy) return
        busy = true
        try {
          audio.unlock().then(ok => { metrics.audio = ok ? "an" : "blockiert"; renderMetrics() })
          if (mode !== mxMode || mode===1 && parkId!==picker.value) { mxMode = mode;parkId=picker.value; await startGameWithHooks(null) }
          mxMenu.launch()
          launch()
        } finally { busy = false }
      }
    }
    const note = document.createElement('p')
    note.textContent = 'Track Builder · Freies Bauen und Fahren  /  Jump Lab · Sechs Sprungprüfungen  /  M · Menü'
    choices.after(note)
    mxMenu=rideMenu({game,styles:STYLES,featured:looks.featured,
      bindLooks:selector=>{ lookSelector=selector },
      changeStyle:selectStyle,
      overlay:$('startOv'),choices,picker,note,play,getApi:()=>api})
    addEventListener('keydown', e => {
      if(e.code !== 'KeyM'||e.repeat||busy||photo?.on||e.target.closest?.('input,textarea,select,[contenteditable]')) return
      running = !running
      $('startOv').classList.toggle('hidden',running)
      if(!running) document.exitPointerLock?.()
    })
  }
  $('againBtn').onclick = async () => { await startGameWithHooks(null); running = true }

  // Hauptschleife
  let last = performance.now(), acc = 0, metricT = 0, fpsT = 0
  const DT = 1 / 60
  // Ego-Shooter mit WebGPU: höchstens ein Bild darf noch auf der Grafikkarte warten. Sonst staut sich eine Schlange fertiger
  // Bilder und jede Mausbewegung kommt 2–3 Bilder später an. Sicherung: nach 250 ms geht es auf jeden Fall weiter.
  const gpuQueue = RT === 'foot' && backend === 'webgpu' ? renderer.backend?.device?.queue : null
  let inFlight = 0
  let paced = 0
  function frame(now) {
    // Selbsttest (headless, Software-Grafik): window.__hubPace = ms zwischen zwei gemalten Bildern, sonst staut jedes Bild die Testschritte
    if (window.__hubPace && !window.__hub.manual && now - paced < window.__hubPace) { requestAnimationFrame(frame); return }
    paced = now
    if(document.querySelector('#swHome[open]')&&!window.__hub.manual){last=now;requestAnimationFrame(frame);return}
    if (inFlight > 1 && now - last < 250 && !window.__hub.manual) { requestAnimationFrame(frame); return }
    gaps.push(now - lastF); lastF = now; if (gaps.length > 120) gaps.shift() // echte Bild-Abstände für die FPS-Anzeige
    if (view.fps && gaps.length === 1) paintFPS()
    const realDt = Math.min(0.1, (now - last) / 1000); last = now
    const t = performance.now()
    if (api && photo.on) { photo.update(realDt); draw(realDt) }
    else if (api) {
      const i = input.read()
      if(mxMenu){
        if (!$('overOv').classList.contains('hidden') && i.ride.pad) {
          $('againBtn').textContent = 'A · Nochmal'
          const watch = $('overTxt').querySelector('.mx-endbtn')
          if (watch) watch.textContent = 'X · Wiederholung ansehen'
          if (i.ride.accept) queueMicrotask(() => $('againBtn').click())
          else if (i.ride.xTap) watch?.click()
        } else if (i.ride.menu && !photo.on) {running=!running;$('startOv').classList.toggle('hidden',running)}
        const inMenu=!running
        mxMenu.read(i.ride)
        if(inMenu){i.pause=false;i.camNext=false;i.ride=undefined;i.fire=false}
        if(inMenu&&!window.__hub.manual&&!mxMode&&!api.moto.replay.on){
          const b = api.g.bike, yaw = b.yaw - 2.45 + Math.sin(now*.00022)*.25
          const dx = Math.sin(yaw), dz = Math.cos(yaw)
          api.moto.view({solo:true,x:b.x+dx*3.65,y:b.y+.89,z:b.z+dz*3.65,
            tx:b.x-dz*1.15,ty:b.y+.99,tz:b.z+dx*1.15,fov:46})
        }else if(!window.__hub.manual)api.moto.view(null)
      }
      // Während einer Motocross-Wiederholung ist P „weiter“ (überspringen), nicht Pause
      if (i.pause && running && !api.moto?.replay?.on) { api.g.paused = !api.g.paused; hud.toast(api.g.paused ? 'Pause' : 'Weiter', 700) }
      syncPause()
      if (i.camNext) setTimeout(syncChips)
      api.setInput(running ? i : { throttle: 0, steer: 0 })
      if (running) {
        acc = Math.min(acc + realDt * api.g.fx.timeScale() * view.speed, 5 * DT)
        while (acc >= DT) { api.step(DT); acc -= DT }
      }
      api.setAlpha?.(running ? acc / DT : 1) // Zwischenbild: Anteil bis zum nächsten Physikschritt
      api.render(realDt)
      draw(realDt)
      if (gpuQueue?.onSubmittedWorkDone) { inFlight++; const done = () => { inFlight = Math.max(0, inFlight - 1) }; gpuQueue.onSubmittedWorkDone().then(done, done) }
      if (running && !api.g.paused && !thumbs.busy && !thumbs.done.has(api.style) && t - thumbs.since > 2500 && !document.hidden) thumbs.grab?.(api.style)
    }
    stats.frame(performance.now() - t + 0)
    metricT += realDt
    fpsT += realDt
    if (view.fps && fpsT > 0.25) { fpsT = 0; paintFPS() }
    if (metricT > 1) { metricT = 0; const s = createSnap(); metrics.aufloesung = resText(); metrics.fps = s.fps; metrics.p95 = s.p95; adapt(s.fps); if (!$('pv-system').hidden) renderMetrics() }
    if (!window.__hub.manual) requestAnimationFrame(frame)
  }
  // Sicherheitsnetz: auf Hoch/Ultra 5 s lang unter 40 fps → einmal eine Stufe runter (nicht bei fester oder eigener Wahl)
  const comparing = mountBenchmark({ current: () => api?.quality, change: setTier, fixed: !!hashTier })
  let slow = 0
  function adapt(fps) {
    if (comparing() || tierDowngraded || hashTier || window.__hub.manual || photo.on || !running || document.hidden || !api || api.g.paused) { slow = 0; return }
    if(PREFS.fpsTarget!=='auto'&&PREFS.scale==='auto'&&PREFS.aa!=='ssaa'&&api.quality!=='kino'){
      const factor=budget(fps,PREFS.fpsTarget)
      if(factor!==adaptive){adaptive=factor;applyView('budget')}
      return
    }
    if (!['high', 'ultra', 'kino'].includes(api.quality) || store.get('spielwerk-grafik', '')) return
    // Ziel-FPS (Ansicht): Auto = 40, sonst 80 % des Ziels (Rennspiel 60 → unter 48 FPS)
    slow = fps < (PREFS.fpsTarget === 'auto' ? 40 : PREFS.fpsTarget * 0.8) ? slow + 1 : 0
    if (slow >= 5) { tierDowngraded = true; const k = api.quality === 'kino' ? 'ultra' : api.quality === 'ultra' ? 'high' : 'medium'; setTier(k); metrics.stufe = TIER_NAMES[k] + ' (automatisch gesenkt)'; hud.toast(`Grafik auf ${TIER_NAMES[k]} – für flüssiges Spiel`, 2200) }
  }
  // Auflösung: intern (gerechnet) → Bild (Zeichenfläche), z. B. „1280×720 → 1920×1080 (67 %)“
  const resText = () => { const w = renderer.domElement.width, hh = renderer.domElement.height, k = res.internal; return k === 1 ? `${w}×${hh}` : `${Math.floor(w * k)}×${Math.floor(hh * k)} → ${w}×${hh} (${Math.round(k * 100)} %)` }
  // fps aus echten Frame-Abständen
  const gaps = []; let lastF = performance.now()
  const createSnap = () => { const avg = gaps.reduce((a, b) => a + b, 0) / (gaps.length || 1); const s = [...gaps].sort((a, b) => a - b); return { fps: Math.round(1000 / (avg || 1)), p95: s.length ? Math.round(s[Math.floor(s.length * 0.95)] * 10) / 10 : 0 } }
  // Bildzeit-Verlauf (letzte 120 Bilder): helle Balken auf dunkler Spur, Maßstab wächst mit (bis 250 ms),
  // gelbe Linie = 16,7 ms (60 FPS). Langsame Bilder (über 33 ms) bekommen nur eine rote Kappe – kein roter Block.
  const drawGraph = () => {
    const c = $('fpsGraph'), x = c.getContext('2d'), W = c.width, H = c.height; x.clearRect(0, 0, W, H)
    x.fillStyle = 'rgba(255,255,255,.08)'; x.fillRect(0, 0, W, H)
    const top = Math.min(250, Math.max(40, Math.max(...gaps, 0) * 1.15)), y = ms => H - Math.min(H, ms / top * H)
    const n = gaps.length, bw = W / 120
    for (let i = 0; i < n; i++) {
      const ms = gaps[i], t = y(ms), bx = W - (n - i) * bw, w = Math.max(1, bw - 0.3)
      x.fillStyle = 'rgba(232,237,239,.62)'; x.fillRect(bx, t, w, H - t)
      if (ms > 33.3) { x.fillStyle = '#ff6a52'; x.fillRect(bx, t, w, 2) }
    }
    x.fillStyle = '#ffc21a'; x.fillRect(0, Math.round(y(16.7)), W, 1)
  }
  paintFPS = () => { if (!gaps.length) return; const s = createSnap(); $('fpsTxt').textContent = `${s.fps} FPS   Bildzeit p95 ${nf(s.p95, 1)} ms   ${resText()}${view.speed !== 1 ? `   Tempo ${nf(view.speed, 2)}×` : ''}`; drawGraph() }
  requestAnimationFrame(frame)

  // Testschnittstelle für den Selbsttest (Headless)
  Object.assign(window.__hub, {
    backend, adapter, gpu,
    post: () => ({ ...post.info, eye: post.eye }), res: () => ({ ...res, text: resText() }), gfx: () => ({ profile, own: { ...own }, defs: { ...gdefs } }), photo, setTier: k => setTier(k), tier: () => api?.quality,
    // o.draw === false: Spiel + Kamera laufen wie sonst, nur das Bild wird nicht gemalt (Tests, die nur Physik lesen)
    stepFrames(n, inp = {}, o = {}) {
      lastCam.set(1e9, 0, 0)
      running = true
      $('startOv').classList.add('hidden')
      for (let k = 0; k < n; k++) {
        api.setInput({ throttle: 0, steer: 0, ...inp })
        api.step(DT)
        // Replay time advances in render. Keep simulated frames independent of GPU speed.
        if (k + 1 < n && api.moto?.replay.on) api.render(DT)
      }
      api.setAlpha?.(1); api.render(DT); if (o.draw !== false) draw()
    },
    state: () => api?.state(), camera: () => camera, styles: () => Object.keys(STYLES), thumbs: () => ({ ...store.obj(thumbs.key) }), sweepThumbs: () => sweepThumbs(),
    spec: () => liveSpec,
    game: () => api,
    metrics: () => ({ ...metrics }),
    loadModel: (url, o) => import('../kit/assets.js').then(m => m.loadModel(url, { spec: liveSpec, ...o })),
    live: liveAssets, restart: () => restartGame(), gameDef: () => game,
    scene: () => scene, prefs: () => ({ ...PREFS }), drawInfo: () => ({ ...drawInfo }), audio: () => ({ volume: audio.volume, ...audio.mix }), view: () => ({ ...view }), tune: () => tuneUI, keys: () => keysUI,
  })
}
window.__hub = { ready: false, manual: false }
// Lokaler Starter: Chat mit Claude Code einblenden (unabhängig vom Spiel, damit er auch bei Fehlern geht).
async function playcheck(check) {
  if (!api || !window.__hub.ready) throw Error('Vorschau wird noch geladen.')
  if (running) throw Error('Nur vor dem ersten Spielstart verfügbar. Dein laufendes Spiel bleibt erhalten.')
  try { return check(api, RT, game) } finally { await restartGame() }
}
window.__hub.rueckfragen = () => import('./rueckfragen.js') // Selbsttest der Rückfragen-Karten (tests/e2e/hub.mjs)
if (!probe && document.querySelector('meta[name=spielwerk-token]')) {
  import('./chat.js').then(m => m.startChat(slug, {
    capture: () => captureFeedback?.(), playcheck, scene: () => exportSource, game, runtime: RT, rows: tuneRows,
    controls: () => tuneUI, restart: () => restartGame?.(), metrics,
  })).catch(e => console.error('Chat', e))
}
(probe?Promise.resolve():home(GAMES,slug,projects)).then(boot).catch(e => { console.error(e); $('loadTxt').textContent = 'Fehler beim Start: ' + (e?.message || e); window.__hub.error = String(e?.stack || e) })
