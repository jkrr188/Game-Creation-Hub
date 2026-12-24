import {rideMenu} from './mx-ride.js'
import {parks,parkTrack} from '../kit/moto/parks.js'
import { mountBenchmark } from './benchmark.js'
// Hub: Oberfläche + Spiel-Vorschau. Lädt Engine, Physik und das aktive Spiel.
import { bootWithHot } from '../kit/hot.js'
import { gameLooks } from './game-looks.js'
import { STYLES, styleId } from '../kit/styles.js'
import { CATALOG } from '../kit/models.js'
import { isCoarsePointer } from '../kit/input.js'
import { checkStart } from './playcheck.js'
import { fahrerFuer } from '../kit/fahrer.js'
import { starteBereiche, zeigeReiter, zeigeSuchbar, zeigeTreffer, suchbareReiter, aktiverReiter } from './bereiche.js'
import { settings } from './storage.js'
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

import { ladeUnity, unitySpec, starteUnity } from './unity.js'
import projects from 'studio:projects'
const GAMES = { 'dreckflug-mx': moto, 'downhill':downhill,'rallye':rallye,'nachtflut':nachtflut,'strassenrausch':strassenrausch, 'haeuserkampf': haeuserkampf, 'sternensprung': sternensprung }
Object.assign(GAMES, projects)
// Unity-Spiele kennt nur der lokale Dienst; ohne ihn bleibt alles wie bisher
const unity = window.parent === window ? await ladeUnity() : null
for (const s of unity?.spiele || []) GAMES[s.id] = unitySpec(s)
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
const savedLook = store.get(styleKey,'')
let chosenStyle = Object.hasOwn(STYLES,savedLook) ? savedLook : game.style
const merkeStil = id => { chosenStyle = id; store.set(styleKey, id === game.style ? '' : id) } // Standard = kein eigener Wunsch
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
// Rahmen für jedes Spiel (Startschirm, Pause, Abschluss, Musik, Spielstand) hängt an hud.shell – siehe boot()
let shell = null, menue = null, musik = null, auswahl = null
// Kampagne bei Rennen und Hüpfspiel (src/kit/lauf-kampagne.js): bindet die Mission an jedes neu gebaute Spiel
let bindeLauf = null, lauf = null
let setView = null, setDisp = null, zeigePause = null, zeigeAbschluss = null, weiterSpielen = null, wartFang = false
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
  { group: 'Ton', key: 'music', label: 'Musik', min: 0, max: 100, step: 5, unit: '%', def: 60, hint: 'Musik im Menü und im Spiel', search: 'lautstärke musik soundtrack' },
  { group: 'Spiel', key: 'speed', label: 'Spieltempo', min: 0.25, max: 2, step: 0.05, unit: '×', def: 1, digits: 2, hint: 'Zeitlupe oder Zeitraffer (Physik bleibt genau)', search: 'zeitlupe zeit' },
].filter(Boolean)
// Blick, Ton und Spieltempo gehören zum Spielen (Reiter „Spiel“), der Rest zum Aussehen (Reiter „Stil & Grafik“)
const SPIEL_ROWS = VIEW_ROWS.filter(r => ['Blick', 'Ton', 'Spiel'].includes(r.group))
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
// Stil-Vorschaubilder (Aussehen → Stil & Grafik → Art-Style): pro Spiel im Browser gespeichert, entstehen nach 2,5 s Spielen im Stil oder per „Alle ansehen“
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
  // Inspektor-Zeilen wie in Werte: Name links, Wert rechts, Haarlinien
  const dl = $('metrics'); dl.textContent = ''
  for (const [k, v] of Object.entries(metrics)) {
    const row = document.createElement('div'); row.className = 'mrow'
    const dt = document.createElement('dt'); dt.textContent = METRIC_LABEL[k]; const dd = document.createElement('dd'); dd.textContent = metricText(k, v); dd.title = dd.textContent
    row.append(dt, dd); dl.append(row)
  }
}
const disp = {} // Darstellung: Stil, Kamera, Grafikstufe wie im laufenden Spiel
let viewUI = null, spielUI = null, keysUI = null, autoTierNow = null
// Nur Touch, keine Maus/Tastatur (Handy): Tastenbelegung ist dort egal → Reiter „Tasten“ aus
const touchOnly = isCoarsePointer() && !matchMedia('(any-pointer:fine)').matches
let searching = false
// Werkzeugleiste (Voreinstellungen, A/B) steht oben fest, nur unter „Werte“ und nicht während einer Suche
const syncBar = () => { $('tuneBar').hidden = aktiverReiter()?.id !== 'tab-werte' || searching || !tuneRows.length }
function setupUI(spec) {
  $('gameTitle').textContent = spec.title; $('ovTitle').textContent = spec.title
  $('pitch').textContent = spec.pitch; $('pitch').title = spec.pitch; $('ovPitch').textContent = spec.pitch
  if (spec.keys) $('keys').innerHTML = spec.keys.map(([k, t]) => `<li><kbd>${k}</kbd> ${t}</li>`).join('')
  // Spiel-Umschalter
  const sel = $('games'); sel.textContent = ''
  for (const [k, v] of Object.entries(GAMES)) { const o = document.createElement('option'); o.value = k; o.textContent = v.unity ? v.title + ' · Unity' : v.title; o.selected = k === slug; sel.append(o) }
  sel.onchange = () => { const k = sel.value; if (k === slug) return; window.__hotSnapshot?.(); try { sessionStorage.setItem('sw-play',k);localStorage.setItem('spielwerk-spiel', k) } catch { } location.reload() }
  starteBereiche({ ohneTasten: touchOnly, lokal: !!document.querySelector('meta[name=spielwerk-token]'), wahl: id => { if (id === 'tab-system') renderMetrics(); syncBar() } })
  // Titelbild wie in der Bibliothek (eigene Projekte und das Derby haben keins)
  if (!projects[slug] && slug !== 'schrott-derby') { const im = $('spielBild'); im.onload = () => { im.hidden = false }; im.src = './covers/' + slug + '.jpg' }
  $('settingsBtn').onclick = () => settings(slug, GAMES)
  // Stil & Grafik: Darstellung (Stil, Kamera, Stufe, Fotomodus) + Grafik-Details, als Inspektor-Gruppen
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
  const vrows = [...DISP_ROWS, ...VIEW_ROWS.filter(r => !SPIEL_ROWS.includes(r))]
  const isDisp = r => r.key in disp && DISP_ROWS.includes(r)
  // Speichern: Werte anderer Laufzeiten (z. B. Motor, Musik) bleiben erhalten
  setView = (k, v) => { const ui = spielUI.ctl.has(k) ? spielUI : viewUI; view[k] = v; ui.ctl.get(k)?.set(v); store.set('spielwerk-ansicht', { ...store.obj('spielwerk-ansicht'), ...view }); applyView(k); ui.refresh() }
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
  setDisp = (k, v) => {
    disp[k] = v
    if (k === 'style') {
      merkeStil(v)
      api?.setStyle(v)
      thumbs.since = performance.now()
    }
    else if (k === 'cams') api?.setCamera(v)
    else { setTier(v); store.set('spielwerk-grafik', hashTier || v !== autoTierNow ? v : '') }
    syncChips()
  }
  selectStyle = id => { if(api && !thumbs.busy) setDisp('style',id) }
  // Spiel: Blick, Ton, Spieltempo. Zugeklappte Gruppen aus der Zeit, als sie noch in der Ansicht standen, bleiben zu.
  if (store.get('spielwerk-spiel-zu', null) === null) store.set('spielwerk-spiel-zu', store.list('spielwerk-ansicht-zu'))
  spielUI = mountGroups($('spiel'), SPIEL_ROWS, { value: r => view[r.key], apply: (r, v) => setView(r.key, v), closedKey: 'spielwerk-spiel-zu' })
  spielUI.refresh()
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
  // Suche über alle Einstellungen, auch in anderen Bereichen
  setupSearch($('setSearch'), $('setSearchX'), suchbareReiter().map(id => ({ pane: $(id.replace('tab-', 'pv-')), tab: $(id) })), on => { searching = on; syncBar(); zeigeTreffer(on) })
  addEventListener('keydown', e => {
    if (e.key !== '/' || e.ctrlKey || e.metaKey || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    e.preventDefault(); zeigeSuchbar(); $('setSearch').focus()
  })
  // Ego-Shooter: T schaltet im Spiel durch die Haupt-Stile (Spec styleKeys, sonst Realistisch → Neon-Nacht → Comic)
  if (RT === 'foot') addEventListener('keydown', e => {
    if (e.code !== 'KeyT' || e.repeat || e.ctrlKey || e.metaKey || e.altKey || !api || !running || photo?.on || thumbs.busy || e.target?.closest?.('input,textarea,select,[contenteditable]')) return
    const list = (game.styleKeys || ['realistic', 'neon', 'comic']).filter(s => STYLES[s]); if (!list.length) return
    const n = list[(list.indexOf(styleId(api.style)) + 1) % list.length]
    merkeStil(n); api.setStyle(n); thumbs.since = performance.now(); syncChips(); hud.toast('Stil: ' + STYLES[n].name, 1100)
  })
  $('setSearch').addEventListener('input', () => {
    // Keine Treffer im offenen Reiter, aber woanders: dorthin wechseln, wenn nötig samt Bereich
    const t = aktiverReiter()?.id, hits = x => +($(x).querySelector('.hits')?.textContent || 0)
    if (!$('setSearch').value.trim() || !t || hits(t) > 0) return
    const other = suchbareReiter().find(x => hits(x) > 0); if (other) { zeigeReiter(other, { ruhig: true }); zeigeTreffer(true) }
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
  $('pauseBtn').onclick = () => { if (!api) return; if (shell && api.g.paused && running) weiterSpielen(); else { api.g.paused = !api.g.paused; syncPause() } }
}
let shownPause = null
function syncPause() {
  const p = !!api?.g.paused
  // Kampagne: Pause-Schirm über der Bühne (nicht im Fotomodus, nicht über dem Ende-Schirm, nicht beim Stil-Durchlauf)
  if (menue && api) {
    // Solange der Maus-Fang angefordert ist (wartFang), bleibt der Schirm zu: er gäbe die Maus sofort wieder frei
    const soll = p && running && !wartFang && !photo?.on && !api.moto?.replay?.on && !thumbs.busy && $('overOv').classList.contains('hidden')
    if (soll !== menue.offen('pause')) { if (soll) zeigePause(); else menue.zu('pause') }
  }
  if (p === shownPause) return; shownPause = p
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
  gameOver(score, wave, o = {}) { $('overHead').textContent = o.title || 'Wrack!'; $('overTxt').textContent = o.text ?? `${score.toLocaleString('de-DE')} Punkte${wave ? ` · bis Welle ${wave}` : ''}`; $('overOv').classList.remove('hidden', 'wertung'); const e = lauf ? lauf.ende(o.ergebnis) : o.ergebnis; if (e || !shell?.kampagne) zeigeAbschluss?.(e || null) },
}

// ---------- Start ----------
async function boot() {
  if (game.unity) { tuneUI = starteUnity({ slug, game, games: GAMES, rows: tuneRows, hud, settings }); return }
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
  const input = createInput(canvas, { rally, moto:RT==='moto', foot: RT === 'foot', touchRoot: $('touchRoot'), labels: game.touchLabels })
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
    if (!k || k === 'sfx' || k === 'engine' || k === 'music') audio.setMix({ sfx: view.sfx / 100, engine: (view.engine ?? 100) / 100, music: view.music == null ? null : view.music / 100 })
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
  const drawInfo = { far: 0, calls: 0, tris: 0 } // calls/tris: Zeichenaufrufe und Dreiecke des letzten Bildes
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
    renderer.info.reset() // three setzt die Zähler nur in seiner eigenen Bildschleife zurück
    post.render(api?.style || 'toon', api?.quality || tier, motion, res.internal)
    drawInfo.calls = renderer.info.render.drawCalls; drawInfo.tris = renderer.info.render.triangles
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

  // ---------- Rahmen: Startschirm, Pause, Einstellungen, Abschluss, Musik, Spielstand (src/kit) ----------
  // Für jedes Spiel; die Laufzeit bekommt ihn als hud.shell. spec.shell === false: das Spiel hat ein eigenes Menü
  // (Motocross: rideMenu) und bekommt nur Musik und Spielstand. Mit game.kampagne kommen Missionswahl,
  // Missions-Spec und Freischaltungen dazu (src/kit/mission.js).
  let nochmal = null, missionSpec = null, zeigeStart = null, speicher = null, probeStart = false, probeLauf = null, probeBilder = null
  const starter = new Set() // beimStart-Hörer: laufen synchron im Klick auf den Start-Knopf (Maus-Fang)
  const K = game.kampagne || null, art = rally ? 'rally' : RT
  const [sp, mu, me, mi] = await Promise.all([import('../kit/speicher.js'), import('../kit/musik.js'),
    game.shell !== false ? import('../kit/menue.js') : null, K ? import('../kit/mission.js') : null])
  if (K && RT !== 'foot') bindeLauf = (await import('../kit/lauf-kampagne.js')).bindeLauf // Zu Fuß bindet das Spiel selbst (foot/einsatz.js)
  speicher = sp.createSpeicher(slug)
  const fortschritt = sp.createFortschritt(speicher, K)
  musik = mu.createMusik(audio)
  const stueck = mu.stueckFuer(art, game) // Musik im Spiel: foot → einsatz, Fahren → rennen, huepf → huepf
  if (!me) {
    // Eigenes Menü: nur das Ende klingt aus
    zeigeAbschluss = e => { musik.stopp(1.2); if (e) musik.akzent(e.geschafft ? 'sieg' : 'niederlage') }
  } else {
    missionSpec = mi?.missionSpec || null
    auswahl = K ? fortschritt.letzte() : null
    let baut = false, cpStand = null, naechsteId = null
    const melde = e => { console.error(e); hud.toast('Das ging nicht: ' + (e?.message || e), 2600) }
    // Ein Umbau zur Zeit; solange bleibt der Start-Knopf gesperrt (das neue Spiel muss erst seine Hörer anmelden)
    const einzeln = async fn => {
      if (baut) return
      baut = true; $('playBtn').disabled = true
      try { await fn() } finally { baut = false; $('playBtn').disabled = false }
    }
    // Zurück zum Startschirm (mit Kampagne: Mission oder Stufe wechseln): Spiel neu bauen, Ton und Maus-Fang kommen
    // danach aus dem Klick auf den Start-Knopf. Ob eine Mission schon offen ist, prüft nur das Menü.
    const neustart = async (wahl, { checkpoint = null } = {}) => {
      if (K && wahl?.mission != null && !K.missionen.some(m => m.id === wahl.mission)) throw new Error(`Mission „${wahl.mission}“ gibt es nicht.`)
      await einzeln(async () => {
        if (K) {
          auswahl = { mission: wahl?.mission ?? auswahl.mission, stufe: typeof wahl?.stufe === 'string' && wahl.stufe ? wahl.stufe : auswahl.stufe }
          if (!probeStart) fortschritt.merke(auswahl)
        }
        running = false
        mxMode = 0 // Motocross: Events gehören zum Rennen, nicht zum Track Builder
        document.exitPointerLock?.()
        $('startOv').classList.remove('hidden')
        zeigeStart()
        await neuBauen(checkpoint ? { mission: checkpoint } : null)
        zeigeStart()
      })
    }
    nochmal = () => AKTION.neustart()
    shell = hud.shell = {
      kampagne: K, fortschritt, speicher, musik, probe: false,
      auswahl: () => auswahl ? { ...auswahl } : null, neustart, laeuft: () => running,
      beimStart(fn) { starter.add(fn); return () => starter.delete(fn) },
    }
    // Ohne Kampagne: Bestwerte des Spiels (api.bestwerte, Trail/Rallye/Hüpf) über dem Start-Knopf des Hubs
    const bestwerte = () => { try { return api?.bestwerte?.() || [] } catch (e) { console.error(e); return [] } }
    zeigeStart = K ? () => menue.zeige('missionen', {
      missionen: K.missionen.map(m => { const st = fortschritt.mission(m.id); return { id: m.id, name: m.name, ort: m.ort, text: m.text, offen: fortschritt.offen(m.id), sterne: st.sterne, bestZeit: st.bestZeit } }),
      gewaehlt: auswahl.mission, stufe: auswahl.stufe, sterneGesamt: fortschritt.sterneGesamt(),
    }) : () => menue.zeige('start', { titel: '', bestwerte: bestwerte(), knopf: null })
    zeigePause = () => {
      const stand = api.state?.()?.mission
      cpStand = stand?.checkpoint ? stand : null
      document.exitPointerLock?.() // sonst erreicht die Maus die Knöpfe nicht
      menue.zeige('pause', { ziele: api.g.einsatz?.mission?.ziele?.() || [], checkpoint: !!cpStand,
        extra: api.moto && !mxMode ? [{ id: 'wiederholung', name: 'Wiederholung ansehen (R)' }] : [] })
    }
    // 'waffe:mp' → 'Maschinenpistole': Namen aus den Tabellen der Laufzeit, sonst die Kennung
    const tabellen = K && RT === 'foot' ? await import('../kit/foot/data.js') : null
    const freiName = key => { const [typ, id] = String(key).split(':'); return (typ === 'waffe' ? tabellen?.WEAPONS : tabellen?.ATTACHMENTS)?.[id]?.name || id || key }
    const wertText = w => typeof w === 'number' ? nf(w, Number.isInteger(w) ? 0 : 2) : String(w)
    // e = g.ergebnis der Laufzeit; ohne Kampagne { geschafft, werte: [{ name, wert }], rekord }, ohne Ergebnis null
    zeigeAbschluss = e => {
      if (K && e) {
        const next = K.missionen[K.missionen.findIndex(m => m.id === e.mission) + 1]
        naechsteId = e.geschafft && next && fortschritt.offen(next.id) ? next.id : null
        cpStand = e.checkpoint || null
        menue.zeige('abschluss', { geschafft: !!e.geschafft, sterne: e.sterne, zeilen: e.zeilen, punkte: e.punkte, neu: (e.neu || []).map(freiName), naechste: !!naechsteId, checkpoint: !!cpStand, rekord: !!e.rekord })
      } else {
        naechsteId = null; cpStand = null
        const zeilen = (e?.werte || []).map(w => ({ label: w.name, wert: wertText(w.wert) }))
        menue.zeige('abschluss', { geschafft: !!e?.geschafft, zeilen, rekord: !!e?.rekord })
        $('overOv').classList.toggle('wertung', zeilen.length > 0) // die Tabelle ersetzt den Text der Endkarte
      }
      if (RT === 'moto' && e && !e.geschafft) $('againBtn').focus({ preventScroll: true }) // verloren: Enter und A = gleich nochmal
      musik.stopp(1.2); if (e) musik.akzent(e.geschafft ? 'sieg' : 'niederlage')
    }
    // Einstellungen im Spiel-Menü: dieselben Werte wie im Reiter „Spiel“
    const zeilen = () => [
      { key: 'quality', label: 'Grafikstufe', typ: 'wahl', wert: api?.quality || tier, optionen: Object.entries(TIER_NAMES).map(([id, name]) => ({ id, name })) },
      ...['sens', 'invertY', 'fov', 'vol', 'sfx', 'engine', 'music'].map(k => VIEW_ROWS.find(r => r.key === k)).filter(Boolean)
        .map(r => ({ key: r.key, label: r.group === 'Ton' ? 'Ton: ' + r.label : r.label, typ: r.type === 'toggle' ? 'schalter' : 'bereich', wert: view[r.key], min: r.min, max: r.max, schritt: r.step, einheit: r.unit })),
    ]
    // Weiterspielen braucht den Maus-Fang, und den gibt der Browser nur zu einem Klick. Kommt er (noch) nicht, bleibt das
    // Spiel pausiert, bis pointerlockchange ihn meldet – sonst liefe es mit freier Maus weiter. Ohne Maus-Fang
    // (Handy, Gamepad, andere Laufzeiten) geht es gleich weiter.
    const padDa = () => { try { return [...(navigator.getGamepads?.() || [])].some(p => p?.connected) } catch { return false } }
    const fangNoetig = () => !!api?.lock && !touchOnly && document.pointerLockElement !== canvas && !padDa()
    const fange = () => { wartFang = true; api.lock() }
    document.addEventListener('pointerlockchange', () => {
      if (!wartFang || document.pointerLockElement !== canvas) return
      wartFang = false
      if (api && running) { api.g.paused = false; syncPause() }
    })
    // Ein Fehler kann vorläufig sein: die Laufzeit fragt erst mit rohen Mausdaten und sonst noch einmal ohne
    document.addEventListener('pointerlockerror', () => setTimeout(() => {
      if (wartFang && document.pointerLockElement !== canvas) { wartFang = false; syncPause(); hud.toast('Zum Weiterspielen auf „Weiter“ klicken', 1800) }
    }, 400))
    weiterSpielen = () => {
      if (!api) return
      if (fangNoetig()) { fange(); api.g.paused = true } // api.lock hebt eine Esc-Pause sofort auf: bis der Fang steht, bleibt sie
      else { api.g.paused = false; if (!touchOnly) api.lock?.() }
      syncPause()
    }
    const AKTION = {
      mission: id => neustart({ mission: id }),
      stufe: id => neustart({ stufe: id }),
      naechste: () => neustart(naechsteId ? { mission: naechsteId } : null),
      checkpoint: () => neustart(null, { checkpoint: cpStand }),
      menue: () => neustart(),
      // Neustart aus der Pause: den Maus-Fang noch im Klick anfordern; das neue Spiel wartet pausiert, bis er steht
      neustart: () => {
        if (api && fangNoetig()) fange()
        return einzeln(async () => { await neuBauen(null); if (wartFang && document.pointerLockElement !== canvas) { api.g.paused = true; syncPause() } })
      },
      weiter: () => weiterSpielen(),
      wiederholung: () => { api?.moto?.replay.start(); syncPause() }, // danach steht die Pause wieder da
      einstellungen: () => menue.zeige('einstellungen', { zeilen: zeilen() }),
      einstellung: ({ key, wert }) => { if (key === 'quality') setDisp('quality', wert); else setView(key, wert) },
    }
    menue = me.createMenue({
      startSlot: $('swStart'), endeSlot: $('swEnde'), pauseSlot: $('swPause'), titel: game.title,
      // Ohne Kampagne führt „zurück“ zum Startschirm, nicht zu Missionen
      worte: K || { einheiten: 'Hauptmenü' },
      auf(aktion, daten) {
        // Der erste Klick im Menü schaltet den Ton frei, ab dann läuft die Menü-Musik
        if (!audio.running) audio.unlock().then(ok => { metrics.audio = ok ? 'an' : 'blockiert'; if (ok && !running) musik.start('menue') })
        try { AKTION[aktion]?.(daten)?.catch?.(melde) } catch (e) { melde(e) } // synchron: Maus-Fang braucht den Klick
      },
    })
    $('overOv').classList.add('einsatz')
    if (K) $('startOv').classList.add('einsatz')
    $('playBtn').textContent = K ? menue.worte.starten : 'Los'
  }
  // Ein Bau nach dem anderen: zwei gleichzeitig (Doppelklick auf „Neu starten“) ließen zwei Spiele übereinander laufen.
  // Steht vor startPreview, weil das den ersten Bau sofort anstößt.
  let bauKette = Promise.resolve(), neuLauf = null
  const startPreview=probe?({start})=>start(null):bootWithHot
  startPreview({
    schema: 1,
    getState: () => api ? { ...api.state(), running, game: slug, ...(K ? { auswahl: { ...auswahl } } : {}) } : null,
    start: async (restored) => {
      if (restored?.game !== slug) restored = null // Stand gehört zu einem anderen Spiel
      metrics.zustand = restored ? 'wiederhergestellt' : 'neu'
      wantedState = restored
      // Kampagne: Mission und Stufe des gesicherten Stands (ohne das Feld gilt die zuletzt gewählte)
      const w = K && restored?.auswahl
      if (w && K.missionen.some(m => m.id === w.mission) && typeof w.stufe === 'string' && w.stufe) auswahl = { mission: w.mission, stufe: w.stufe }
      await startGameWithHooks(restored)
      if (restored?.running) { running = true; $('startOv').classList.add('hidden') }
      else zeigeStart?.()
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
  function startGameWithHooks(restore) {
    const p = bauKette.then(() => baueSpiel(restore))
    bauKette = p.catch(() => { }) // der Fehler geht an den Aufrufer, die Kette läuft weiter
    return p
  }
  async function baueSpiel(restore) {
    lauf?.dispose(); lauf = null
    api?.dispose(); api = null // Hauptschleife wartet, bis das neue Spiel fertig ist
    $('overOv').classList.add('hidden')
    const { trackSurface, ...lw } = liveWorld
    liveSpec = { ...game, style: chosenStyle, slug, mxMode, quality: tier, camera: [...game.camera], world: { ...game.world, ...lw }, ...(trackSurface ? { track: { ...game.track, surface: trackSurface } } : {}) }
    if(mxMode===1){
      liveSpec.track=parkTrack(liveSpec.track,parkId)
      liveSpec.parkId=parkId
    }
    if (shell) { shell.probe = probeStart; menue.zu('pause'); menue.zu('abschluss') }
    if (missionSpec && !mxMode) liveSpec = missionSpec(liveSpec, auswahl) // Track Builder: ohne Event
    tuneUI?.started() // Neustart-Hinweis zurücksetzen: das neue Spiel nutzt die aktuellen Werte
    const next = runGame({ R, scene, camera, renderer, spec: liveSpec, audio, hud })
    await next.init(restore)
    if (bindeLauf && !mxMode) lauf = bindeLauf({ api: next, kampagne: K, wahl: liveSpec.einsatz, art, fortschritt: shell?.fortschritt, shell, hud })
    api = next
    chosenStyle = api.style
    mxMenu?.launch()
    syncChips(); syncPause(); applyAniso()
    musik?.start(running ? stueck : 'menue') // bleibt still, bis ein Klick den Ton freigeschaltet hat
  }
  // Neu bauen behält Stil, Grafik und Kamera aus der Ansicht
  const neuBauen = async restore => {
    const prev = api && { s: api.style, q: api.quality, c: api.camera }
    await startGameWithHooks(restore)
    if (prev) { if (prev.s !== api.style) api.setStyle(prev.s); if (prev.q !== api.quality) api.setQuality(prev.q); api.setCamera(prev.c); syncChips() }
  }
  const einmalNeu = () => neuLauf ??= neuBauen(null).finally(() => { neuLauf = null }) // weitere Klicks warten auf denselben Neustart
  restartGame = async () => { await einmalNeu(); if (!running) zeigeStart?.(); hud.toast('Neustart', 700) } // Startschirm: Bestwerte der neuen Strecke

  $('playBtn').onclick = async () => {
    for (const fn of [...starter]) { try { fn() } catch (e) { console.error(e) } } // synchron im Klick: die Laufzeit fängt die Maus
    const ok = await audio.unlock(); metrics.audio = ok ? 'an' : 'blockiert'; running = true; $('startOv').classList.add('hidden'); canvas.focus?.(); renderMetrics()
    menue?.zu('missionen'); menue?.zu('start'); musik?.start(stueck)
  }
  // MX: M / View blättert zwischen Fahrt und Menü. Die Events stehen im Menü immer frisch (Sterne, Freischaltung)
  const mxUm = () => {
    if (!running && api?.g.over) return $('playBtn').click() // Rennen schon vorbei: neu starten statt ins Ziel zurückzukehren
    running = !running
    if (!running) $('overOv').classList.add('hidden')
    $('startOv').classList.toggle('hidden', running)
    if (running) { menue?.zu('missionen'); menue?.zu('start') } else { document.exitPointerLock?.(); zeigeStart?.() }
  }
  if (slug === 'dreckflug-mx') {
    const play = $('playBtn')
    // A gamepad may start the race before the browser permits audio playback.
    const launch = () => {
      running = true
      $('startOv').classList.add('hidden')
      menue?.zu('missionen'); menue?.zu('start')
      canvas.focus?.()
      musik.start(stueck) // still, solange der Ton noch nicht freigeschaltet ist – dann startet ihn audio.unlock() unten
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
    for (const [mode,title] of ['Rennen','Track Builder'].entries()) {
      const button = mode ? document.createElement('button') : play
      button.className = 'play'
      button.style.cssText = 'flex:1;min-width:105px;margin:0;padding:13px 10px;font-size:15px;white-space:nowrap;'+(mode?'background:#283542;color:white;border:1px solid #536474':'')
      button.textContent = title
      choices.append(button)
      button.onclick = async () => {
        if (busy) return
        busy = true
        try {
          audio.unlock().then(ok => { metrics.audio = ok ? "an" : "blockiert"; renderMetrics(); if (ok && running) musik.start(stueck) })
          if (mode !== mxMode || mode===1 && parkId!==picker.value || api?.g.over) { mxMode = mode;parkId=picker.value; await startGameWithHooks(null) }
          mxMenu.launch()
          launch()
        } finally { busy = false }
      }
    }
    const note = document.createElement('p')
    note.textContent = 'M · Menü'
    choices.after(note)
    mxMenu=rideMenu({game,styles:STYLES,featured:looks.featured,
      bindLooks:selector=>{ lookSelector=selector },
      changeStyle:selectStyle,
      overlay:$('startOv'),choices,picker,note,play,getApi:()=>api})
    addEventListener('keydown', e => {
      if(e.code !== 'KeyM'||e.repeat||busy||photo?.on||e.target.closest?.('input,textarea,select,[contenteditable]')) return
      mxUm()
    })
  }
  // Nochmal: den Maus-Fang gleich im Klick anfordern (Shooter), sonst liefe das neue Spiel mit freier Maus los
  $('againBtn').onclick = async () => { await (nochmal || einmalNeu)(); running = true; musik?.start(stueck); syncPause() }

  // Hauptschleife
  let last = performance.now(), acc = 0, metricT = 0, fpsT = 0
  const DT = 1 / 60
  // Ego-Shooter mit WebGPU: höchstens ein Bild darf noch auf der Grafikkarte warten. Sonst staut sich eine Schlange fertiger
  // Bilder und jede Mausbewegung kommt 2–3 Bilder später an. Sicherung: nach 250 ms geht es auf jeden Fall weiter.
  const gpuQueue = RT === 'foot' && backend === 'webgpu' ? renderer.backend?.device?.queue : null
  let inFlight = 0, rafId = 0 // rafId: 0 = die Schleife steht (Testmodus) und darf neu angestoßen werden
  let paced = 0
  function frame(now) {
    // Selbsttest (headless, Software-Grafik): window.__hubPace = ms zwischen zwei gemalten Bildern, sonst staut jedes Bild die Testschritte
    if (window.__hubPace && !window.__hub.manual && now - paced < window.__hubPace) { rafId = requestAnimationFrame(frame); return }
    paced = now
    if(document.querySelector('#swHome[open]')&&!window.__hub.manual){last=now;rafId=requestAnimationFrame(frame);return}
    // Der Dienst prüft das Spiel in einem eigenen Browser: Vorschau malt solange nicht (CPU frei), der Spielstand bleibt
    if (pruefPause && !window.__hub.manual) { last = now; rafId = requestAnimationFrame(frame); return }
    if (inFlight > 1 && now - last < 250 && !window.__hub.manual) { rafId = requestAnimationFrame(frame); return }
    probeBilder?.push(now - lastF)
    gaps.push(now - lastF); lastF = now; if (gaps.length > 120) gaps.shift() // echte Bild-Abstände für die FPS-Anzeige
    if (view.fps && gaps.length === 1) paintFPS()
    const realDt = Math.min(0.1, (now - last) / 1000); last = now
    const t = performance.now()
    if (api && photo.on) { photo.update(realDt); draw(realDt) }
    else if (api) {
      // Probespiel in Echtzeit: der Bot legt seine Eingabe über die des Spielers
      const i = window.__hub.autopilot ? { ...input.read(), ...window.__hub.autopilot() } : input.read()
      if(mxMenu){
        if (!$('overOv').classList.contains('hidden') && i.ride.pad) {
          const watch = $('overTxt').querySelector('.mx-endbtn')
          if (watch) watch.textContent = 'X · Wiederholung ansehen'
          // Liegt der Fokus auf einem Knopf der Karte, drückt ihn das Kit-Menü (menue.js) mit A
          const gewaehlt = document.activeElement?.closest?.('#overOv button')
          if (i.ride.accept && !gewaehlt) queueMicrotask(() => $('againBtn').click())
          else if (i.ride.xTap) watch?.click()
        } else if (i.ride.menu && !photo.on) mxUm()
        if (i.ride.reset && menue?.offen('pause')) i.flip = false // B schließt die Pause (menue.js) und startet nicht zugleich die Wiederholung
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
      if (i.pause && running && !api.moto?.replay?.on) {
        if (shell && api.g.paused) weiterSpielen() // Kampagne: Maus-Fang erst mit einem Klick, bis dahin bleibt die Pause
        else api.g.paused = !api.g.paused
        if (!wartFang) hud.toast(api.g.paused ? 'Pause' : 'Weiter', 700)
      }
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
    // Spannung: Zu Fuß meldet g.spannung (Gegner, Treffer); andere Laufzeiten ohne eigenen Wert spielen mit Bass und Schlagwerk
    if (musik) { musik.intensitaet(api && running && !api.g.paused ? api.g.spannung ?? (RT === 'foot' ? 0 : 0.55) : 0); musik.tick() }
    stats.frame(performance.now() - t + 0)
    metricT += realDt
    fpsT += realDt
    if (view.fps && fpsT > 0.25) { fpsT = 0; paintFPS() }
    if (metricT > 1) { metricT = 0; const s = createSnap(); metrics.aufloesung = resText(); metrics.fps = s.fps; metrics.p95 = s.p95; adapt(s.fps); if (!$('pv-system').hidden) renderMetrics() }
    rafId = window.__hub.manual ? 0 : requestAnimationFrame(frame)
  }
  // Sicherheitsnetz: auf Hoch/Ultra 5 s lang unter 40 fps → einmal eine Stufe runter (nicht bei fester oder eigener Wahl)
  const comparing = mountBenchmark({ current: () => api?.quality, change: setTier, fixed: !!hashTier })
  let slow = 0
  function adapt(fps) {
    if (window.__hub.autopilot) return // Probespiel misst die gewählte Stufe: nichts nachregeln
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
  rafId = requestAnimationFrame(frame)

  // ---------- Probespiel: ein Bot spielt das Spiel durch (src/kit/probebot.js) ----------
  // Echtzeit-Lauf: die normale Bildschleife läuft, der Bot steuert über __hub.autopilot; gemessen werden die echten Bild-Abstände.
  const echtLauf = (a, fahrer, createAutopilot, maxSchritte) => new Promise(fertig => {
    const H = window.__hub, t0 = performance.now(), zeit0 = a.g.time || 0, bilder = probeBilder = []
    H.autopilot = createAutopilot(fahrer)
    const uhr = setInterval(() => {
      const fehler = a.errors?.() || [], schritte = Math.round(((a.g.time || 0) - zeit0) * 60)
      const grund = fahrer.fertig() || (fehler.length ? 'fehler' : fahrer.versetzt > 6 ? 'haenger' : probeLauf?.stopp || api !== a ? 'abbruch'
        : schritte >= maxSchritte || performance.now() - t0 > maxSchritte / 60 * 3000 + 20000 ? 'zeit' : null)
      if (!grund) return
      clearInterval(uhr); probeBilder = null; H.autopilot = null
      const sort = bilder.slice(1).sort((x, y) => x - y), avg = sort.reduce((x, y) => x + y, 0) / (sort.length || 1)
      fertig({
        ok: grund === 'sieg', grund, schritte, simSek: schritte / 60, fehler: [...fehler], versetzt: fahrer.versetzt, stelle: fahrer.lage?.() ?? null,
        bild: { fps: sort.length ? Math.round(1000 / avg) : 0, p95: sort.length ? Math.round(sort[Math.floor(sort.length * 0.95)] * 10) / 10 : 0, bilder: sort.length, stufe: a.quality, aufloesung: resText(), ziel: liveSpec.leistung?.[a.quality] ?? null },
      })
    }, 200)
  })
  // probespiel({ mission, stufe, gott, maxSchritte, echt, seed }) → Bericht von spieleDurch, dazu mission und stufe.
  // Ohne echt: so schnell wie möglich und ohne Bild. Mit echt: in Echtzeit mit Bild, der Bericht trägt zusätzlich
  // bild { fps, p95, bilder, stufe, aufloesung, ziel }. Der Spielstand der Kampagne bleibt unberührt (shell.probe).
  async function probespiel({ mission, stufe, gott = false, maxSchritte = 14400, echt = false, seed = 1 } = {}) {
    if (probeLauf) throw new Error('Es läuft schon ein Probespiel.')
    const H = window.__hub, warManual = H.manual, vorher = auswahl && { ...auswahl }
    let botSpiel = null
    probeLauf = { stopp: false }
    try {
      const [{ spieleDurch, createAutopilot }, neuerFahrer] = await Promise.all([import('../kit/probebot.js'), fahrerFuer(art)])
      if (!neuerFahrer) throw new Error('Für diese Laufzeit gibt es noch keinen Probespiel-Fahrer.')
      H.manual = !echt
      if (echt && !rafId) { last = performance.now(); rafId = requestAnimationFrame(frame) }
      probeStart = true
      try { if (shell) await shell.neustart({ mission, stufe }); else await neuBauen(null) } finally { probeStart = false }
      menue?.zu('missionen'); menue?.zu('start'); $('startOv').classList.add('hidden'); running = true; musik?.start(stueck)
      const a = botSpiel = api, fahrer = neuerFahrer(a, { seed, gott })
      const bericht = echt ? await echtLauf(a, fahrer, createAutopilot, maxSchritte) : await spieleDurch({ api: a, fahrer, maxSchritte })
      return { ...bericht, mission: K ? auswahl.mission : null, stufe: K ? auswahl.stufe : null }
    } finally {
      probeLauf = null; probeBilder = null; H.autopilot = null
      if (vorher) auswahl = vorher // die Wahl des Spielers gilt weiter
      H.manual = warManual
      if (!warManual && !rafId) { last = performance.now(); rafId = requestAnimationFrame(frame) }
      // Ohne Ende abgebrochen (Abbrechen, Zeit, Hänger, Fehler): das Spiel des Bots zählt nicht (shell.probe) und ist
      // vielleicht eine andere Mission als die gewählte – zurück zur Einsatzbesprechung der Wahl des Spielers
      if (shell && botSpiel && api === botSpiel && !api.g.ergebnis) {
        try { await shell.neustart(vorher) } catch (e) { console.error(e) }
      }
    }
  }
  // System-Reiter: Probespiel in Echtzeit, Ergebnis je Grafikstufe im Spielstand (Soll aus spec.leistung) –
  // sobald es für die Laufzeit einen Fahrer gibt (src/kit/fahrer.js). Ohne await: der Fahrer wird erst nachgeladen,
  // die Testschnittstelle darunter muss aber schon stehen, wenn __hub.ready gilt
  fahrerFuer(art).then(da => {
    if (!da) return
    const GRUND = { sieg: 'Einsatz geschafft', tod: 'Bot ist gefallen', gescheitert: 'Einsatz gescheitert', zeit: 'Zeit abgelaufen', haenger: 'Bot hing fest', fehler: 'Fehler im Spiel', abbruch: 'abgebrochen' }
    // Soll erreicht: Bildrate mindestens das Ziel, Bildzeit p95 höchstens das 1,5-Fache der Sollzeit
    const passt = m => m.ziel ? m.fps >= m.ziel && m.p95 <= 1500 / m.ziel : null
    const liste = () => {
      const alle = speicher.get('leistung', {}), dl = $('probeListe'); dl.textContent = ''
      for (const k of TIERS) {
        const m = alle[k]; if (!m || typeof m !== 'object') continue
        const row = document.createElement('div'), dt = document.createElement('dt'), dd = document.createElement('dd'), ok = passt(m)
        row.className = 'mrow'; dt.textContent = TIER_NAMES[k]
        dd.textContent = `${nf(m.fps)} FPS${m.ziel ? ` (Ziel ${nf(m.ziel)})` : ''} · p95 ${nf(m.p95, 1)} ms${ok == null ? '' : ok ? ' · erreicht' : ' · zu langsam'}`
        dd.title = `${m.aufloesung || ''} · ${m.am || ''}`
        row.append(dt, dd); dl.append(row)
      }
    }
    const btn = $('probeBtn'), msg = $('probeMsg')
    $('sysProbe').hidden = false; liste()
    btn.onclick = async () => {
      if (probeLauf) { probeLauf.stopp = true; return }
      btn.textContent = 'Abbrechen'; msg.textContent = 'Der Bot spielt …'
      try {
        const b = await probespiel({ ...(auswahl || {}), gott: true, echt: true }), m = b.bild, n = b.fehler.length
        msg.textContent = `${TIER_NAMES[m.stufe] || m.stufe} · ${nf(m.fps)} FPS${m.ziel ? ` (Ziel ${nf(m.ziel)})` : ''} · ${n === 1 ? '1 Fehler' : n + ' Fehler'} · ${GRUND[b.grund] || b.grund}`
        if (b.grund !== 'abbruch' && m.bilder >= 60) { speicher.set(['leistung', m.stufe], { fps: m.fps, p95: m.p95, ziel: m.ziel, aufloesung: m.aufloesung, mission: b.mission, am: new Date().toISOString().slice(0, 10) }); liste() }
      } catch (e) { console.error(e); msg.textContent = 'Das Probespiel ging nicht: ' + (e?.message || e) }
      finally { btn.textContent = 'Probespiel starten' }
    }
  }).catch(e => console.error('Probespiel', e))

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
      api.setAlpha?.(1); api.render(DT); if (o.draw !== false) draw(); syncPause()
    },
    state: () => api?.state(), camera: () => camera, styles: () => Object.keys(STYLES), thumbs: () => ({ ...store.obj(thumbs.key) }), sweepThumbs: () => sweepThumbs(),
    spec: () => liveSpec,
    game: () => api,
    metrics: () => ({ ...metrics }),
    loadModel: (url, o) => import('../kit/assets.js').then(m => m.loadModel(url, { spec: liveSpec, ...o })),
    live: liveAssets, restart: () => restartGame(), gameDef: () => game,
    probespiel, autopilot: null, shell, neustart: (wahl, o) => { if (!shell) throw new Error('Dieses Spiel hat ein eigenes Menü.'); return shell.neustart(wahl, o) },
    musik: () => musik ? { stueck } : null,
    errors: () => api?.errors?.() || [],
    // Spielprüfung (tools/spielpruefung.mjs): Kurztest der Steuerung (nur vor dem ersten Spielstart) und Laufzeit-Art
    checkStart: () => playcheck(checkStart), laufzeit: () => rally ? 'rally' : RT,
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
// Fertig-Checkliste (Reiter „Fertig“ + Abzeichen): nur mit dem lokalen Dienst, sonst ein Hinweis
let pruefPause = false
addEventListener('spielwerk:pruefung', e => { pruefPause = !!e.detail?.v })
if (!probe) import('./fertig.js').then(m => {
  const token = document.querySelector('meta[name=spielwerk-token]')?.content
  m.mountFertig($('pv-fertig'), { slug, hatToken: !!token, unity: !!game.unity, api: m.fertigApi(token),
    send: (text, { done, ...extra } = {}) => dispatchEvent(new CustomEvent('spielwerk:send', { detail: { text, ...extra, done } })) })
}).catch(e => console.error('Fertig', e))
if (!probe && document.querySelector('meta[name=spielwerk-token]')) {
  import('./chat.js').then(m => m.startChat(slug, {
    capture: () => captureFeedback?.(), playcheck, scene: () => exportSource, game, runtime: game.unity ? 'unity' : RT, rows: tuneRows,
    controls: () => tuneUI, restart: () => restartGame?.(), metrics,
  })).catch(e => console.error('Chat', e))
}
(probe?Promise.resolve():home(GAMES,slug,projects)).then(boot).catch(e => { console.error(e); $('loadTxt').textContent = 'Fehler beim Start: ' + (e?.message || e); window.__hub.error = String(e?.stack || e) })
