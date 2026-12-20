// Modell-Suche für den lokalen Spielwerk-Dienst: KI macht aus Jonis Begriff englische Suchwörter,
// dann suchen Sketchfab und Poly Haven parallel. Nur freie Lizenzen (CC0, CC-BY). Läuft nur im Dienst,
// die Seite selbst lädt nie etwas von fremden Seiten (Vorschaubilder gehen über /api/assets/thumb).
import {makeLod} from './static-lod.mjs'
import { spawn } from 'node:child_process'
import { createHash, randomBytes } from 'node:crypto'
import { createWriteStream, existsSync, mkdirSync, readFileSync, writeFileSync, rmSync, renameSync, chmodSync, appendFileSync, readdirSync, statSync, openSync, readSync, closeSync } from 'node:fs'
import { join, resolve, sep, dirname } from 'node:path'
import { tmpdir } from 'node:os'
import { Readable } from 'node:stream'
import { pipeline } from 'node:stream/promises'

import { inflateRawSync } from 'node:zlib'

const UA = 'Spielwerk/0.1 (lokaler Spiele-Baukasten)'
const MAX_MODEL = 50 * 1048576   // GitHub-sicher
const MAX_THUMB = 2 * 1048576
const MAX_MAP = 32 * 1048576     // eine entpackte Textur
const LICENSES = { cc0: 'CC0', by: 'CC-BY 4.0' }

// Kategorien der Suche: steuern KI-Suchwörter, Sketchfab-Filter und welche Quellen gefragt werden.
// kind: model = Modell, world = Strecke/Ort zum Drauffahren, ground = Boden-Textur, sky = HDRI-Himmel
export const CATEGORIES = {
  all: { label: 'Alles', kind: 'model', hint: 'any free 3D model that fits the game' },
  vehicles: { label: 'Fahrzeuge', kind: 'model', sf: ['cars-vehicles'], hint: 'vehicles: cars, bikes, trucks, karts, boats' },
  characters: { label: 'Figuren', kind: 'model', sf: ['characters-creatures', 'people'], hint: 'characters, people, riders, creatures, animals' },
  weapons: { label: 'Waffen', kind: 'model', sf: ['weapons-military'], hint: 'weapons and weapon attachments (rifles, pistols, scopes, red dot sights, suppressors, grips, magazines)' },
  places: { label: 'Strecken & Orte', kind: 'world', sf: ['places-travel', 'architecture'], hint: 'whole environments or levels the player drives or walks on: race tracks, drift parking lots, industrial yards, warehouses, streets, arenas, motocross tracks (e.g. "drift" → drift parking lot, race track, industrial yard, warehouse)' },
  props: { label: 'Requisiten', kind: 'model', hint: 'small props: barrels, crates, traffic cones, tires, signs, fences, furniture' },
  ground: { label: 'Böden', kind: 'ground', hint: 'tileable ground surface materials: asphalt, concrete, dirt, mud, gravel, sand, grass, cobblestone (1-2 words, e.g. "asphalt", "gravel road", "mud")' },
  sky: { label: 'Himmel', kind: 'sky', hint: 'HDRI skies and outdoor environments: sunset, overcast, clear sky, night, desert, forest (1-2 words)' },
}

export function createAssets({ ROOT, STATE, CLAUDE = 'claude', env = process.env }) {
  if (CLAUDE.includes('/')) CLAUDE = resolve(ROOT, CLAUDE) // Hilfs-Aufruf läuft in einem leeren Ordner
  const SF = (env.SPIELWERK_SKETCHFAB_API || 'https://api.sketchfab.com/v3').replace(/\/$/, '')
  const PH = (env.SPIELWERK_POLYHAVEN_API || 'https://api.polyhaven.com').replace(/\/$/, '')
  const PHCDN = (env.SPIELWERK_POLYHAVEN_CDN || 'https://cdn.polyhaven.com').replace(/\/$/, '')
  const ACG = (env.SPIELWERK_AMBIENTCG_API || 'https://ambientcg.com').replace(/\/$/, '')
  // Test-Server (Umgebungsvariablen) dürfen auch http sein; echte Quellen nur https.
  const testHosts = new Set(['SPIELWERK_SKETCHFAB_API', 'SPIELWERK_POLYHAVEN_API', 'SPIELWERK_POLYHAVEN_CDN', 'SPIELWERK_AMBIENTCG_API'].filter(k => env[k]).map(k => { try { return new URL(env[k]).host } catch { return null } }).filter(Boolean))
  // ambientCG: Vorschaubilder und Downloads liegen auf acg-*.struffelproductions.com (ambientcg.com/get leitet dorthin um)
  const THUMB_HOSTS = new Set(['media.sketchfab.com', 'cdn.polyhaven.com', 'acg-media.struffelproductions.com', ...testHosts])
  const DL_HOSTS_PH = new Set(['dl.polyhaven.org', 'cdn.polyhaven.com', ...testHosts])
  const DL_HOSTS_ACG = new Set(['ambientcg.com', 'acg-download.struffelproductions.com', ...testHosts])
  // Sketchfab gibt signierte Links auf seinen S3-Speicher bzw. eigene Server (*.sketchfab.com) heraus.
  const DL_HOSTS_SF = new Set(['sketchfab-prod-media.s3.amazonaws.com', '.sketchfab.com', ...testHosts])
  const TOKEN_FILE = join(STATE, 'sketchfab-token')
  const THUMBS = join(STATE, 'thumbs')

  const okUrl = (u, hosts) => {
    let x; try { x = new URL(u) } catch { return null }
    if (testHosts.has(x.host) && (x.protocol === 'http:' || x.protocol === 'https:')) return x
    if (x.protocol !== 'https:' || x.username || x.password || (x.port !== '' && x.port !== '443')) return null
    if (hosts && !hosts.has(x.hostname) && ![...hosts].some(h => h.startsWith('.') && x.hostname.endsWith(h))) return null
    return x
  }
  // Fremde Texte (Namen, Autoren): keine Steuerzeichen/Zeilenumbrüche, Leerraum zusammenfassen.
  const clean = s => String(s || '').replace(/[\u0000-\u001f\u007f-\u009f\u2028\u2029]+/g, ' ').replace(/\s+/g, ' ').trim()
  const get = (url, { headers = {}, timeout = 12000 } = {}) => fetch(url, { headers: { 'user-agent': UA, accept: 'application/json', ...headers }, signal: AbortSignal.timeout(timeout), redirect: 'follow' })
  async function getJson(url, opts) {
    const r = await get(url, opts)
    if (!r.ok) { const e = new Error(`HTTP ${r.status}`); e.status = r.status; throw e }
    return r.json()
  }

  // ---------- Sketchfab-Schlüssel ----------
  const readToken = () => { try { return readFileSync(TOKEN_FILE, 'utf8').trim() || null } catch { return null } }
  function setToken(t) {
    t = String(t || '').trim()
    if (!/^[A-Za-z0-9_-]{16,128}$/.test(t)) throw Object.assign(new Error('Das sieht nicht wie ein Sketchfab-Token aus.'), { status: 400 })
    mkdirSync(STATE, { recursive: true })
    writeFileSync(TOKEN_FILE, t, { mode: 0o600 }); chmodSync(TOKEN_FILE, 0o600)
  }
  const clearToken = () => rmSync(TOKEN_FILE, { force: true })
  const status = () => ({ sketchfabToken: !!readToken() })

  // ---------- Spiel-Infos ----------
  function gameDir(game) {
    if (typeof game !== 'string' || !/^[a-z0-9][a-z0-9-]{0,63}$/.test(game)) return null
    const d = resolve(ROOT, 'games', game)
    if (!d.startsWith(resolve(ROOT, 'games') + sep) || !existsSync(join(d, 'game.js'))) return null
    return d
  }
  function gameInfo(game) {
    const d = gameDir(game); if (!d) return { title: '', pitch: '' }
    const src = readFileSync(join(d, 'game.js'), 'utf8')
    const pick = k => (src.match(new RegExp(`\\b${k}:\\s*(['"\`])((?:(?!\\1).){1,400})\\1`)) || [])[2] || ''
    return { title: pick('title'), pitch: pick('pitch') }
  }

  // ---------- KI: Begriff → englische Suchwörter ----------
  const EXPAND_SYS = 'You turn a short search term (often German) for free 3D game models into English search phrases for Sketchfab and Poly Haven. ' +
    'Use the game context to pick what the player most likely means (e.g. "Aufsätze" in a shooter = weapon attachments like rifle scope, suppressor, red dot sight; "motocross" in a motocross game = dirt bike, motocross bike, motocross helmet, enduro). ' +
    'A category tells you what kind of asset is wanted; stay inside it (e.g. category places + "drift" = drift parking lot, race track, industrial yard, warehouse; category ground = material names like asphalt, gravel, mud; category sky = HDRI sky words like sunset, overcast). ' +
    'Answer ONLY with JSON, no prose: {"queries":["3 to 5 short English phrases, 1-3 words each, most important first"],"note":"one short German sentence what you search for"}'
  function expand(term, game, cat = 'all') {
    const info = gameInfo(game), c = CATEGORIES[cat] || CATEGORIES.all
    const prompt = `Game: ${info.title || 'unknown'} – ${info.pitch || ''}\nCategory: ${cat} – ${c.hint}\nSearch term: ${term}`
    const args = ['-p', '--model', 'haiku', '--tools', '', '--strict-mcp-config', '--no-session-persistence', '--output-format', 'json', '--system-prompt', EXPAND_SYS]
    const fallback = why => ({ queries: [term], note: `${why} Suche direkt nach „${term}“.`, ai: false })
    return new Promise(done => {
      let out = '', finished = false
      const end = v => { if (!finished) { finished = true; clearTimeout(timer); done(v) } }
      let child
      try { child = spawn(CLAUDE, args, { cwd: tmpdir(), env, stdio: ['pipe', 'pipe', 'ignore'] }) } catch { return end(fallback('KI nicht erreichbar.')) }
      const timer = setTimeout(() => { child.kill('SIGTERM'); end(fallback('KI hat zu lange gebraucht.')) }, 25000)
      child.stdout.setEncoding('utf8'); child.stdout.on('data', d => { out = (out + d).slice(-200000) })
      child.on('error', () => end(fallback('KI nicht erreichbar.')))
      child.on('close', () => {
        try {
          let text = out.trim()
          try { const j = JSON.parse(text); const r = Array.isArray(j) ? j.find(x => x.type === 'result') : j; if (r?.is_error) throw 0; if (typeof r?.result === 'string') text = r.result } catch (e) { if (e === 0) throw e }
          const m = text.match(/\{[\s\S]*\}/); if (!m) throw 0
          const j = JSON.parse(m[0])
          const queries = [...new Set((Array.isArray(j.queries) ? j.queries : []).map(q => String(q).toLowerCase().replace(/[^a-z0-9 \-]/g, ' ').replace(/\s+/g, ' ').trim()).filter(q => q.length >= 2 && q.length <= 50))].slice(0, 5)
          if (!queries.length) throw 0
          end({ queries, note: String(j.note || '').replace(/\s+/g, ' ').trim().slice(0, 160), ai: true })
        } catch { end(fallback('KI-Antwort war unbrauchbar.')) }
      })
      child.stdin.on('error', () => { })
      child.stdin.end(prompt)
    })
  }

  // ---------- Sketchfab ----------
  function sfLicense(l) {
    if (!l) return null
    if (typeof l === 'string') l = { slug: l }
    const s = String(l.slug || '').toLowerCase()
    if (s === 'cc0' || s === 'by') return s
    if (s) return null
    const lab = String(l.label || l.fullName || '') + ' ' + String(l.url || '')
    if (/publicdomain\/zero|\bcc0\b|public domain/i.test(lab)) return 'cc0'
    if (/licenses\/by\/|^\s*(cc )?attribution\s*$|^\s*cc attribution(?: 4\.0)?\s/i.test(lab) && !/non.?commercial|share.?alike|no.?deriv|-nc|-sa|-nd/i.test(lab)) return 'by'
    return null
  }
  function sfItem(m) {
    if (!m || typeof m !== 'object' || !/^[a-f0-9]{32}$/i.test(m.uid || '')) return null
    const lic = sfLicense(m.license); if (!lic) return null
    if (m.isDownloadable === false) return null
    const imgs = (m.thumbnails?.images || []).filter(i => i && typeof i.url === 'string').sort((a, b) => (a.width || 0) - (b.width || 0))
    const img = imgs.find(i => (i.width || 0) >= 400) || imgs[imgs.length - 1]
    return {
      source: 'sketchfab', id: m.uid.toLowerCase(), name: clean(m.name).slice(0, 120) || 'Ohne Namen',
      author: clean(m.user?.displayName || m.user?.username).slice(0, 80) || 'unbekannt',
      license: LICENSES[lic], lic, url: typeof m.viewerUrl === 'string' && /^https:\/\/sketchfab\.com\//.test(m.viewerUrl) ? m.viewerUrl : `https://sketchfab.com/3d-models/${m.uid}`,
      faces: Number(m.faceCount) || null, thumb: img?.url || null, size: Number(m.archives?.glb?.size) || null,
    }
  }
  // cat = Sketchfab-Kategorie (Slug). Kennt Sketchfab sie nicht (Fehler 4xx), wird ohne Filter gesucht.
  async function searchSketchfab(q, cat, kind = 'model') {
    const u = `${SF}/search?type=models&q=${encodeURIComponent(q)}&downloadable=true&count=24&archives_flavours=false`
    let j
    try { j = await getJson(cat ? `${u}&categories=${encodeURIComponent(cat)}` : u) }
    catch (e) { if (!cat || !(e.status >= 400 && e.status < 500)) throw e; j = await getJson(u) }
    return (Array.isArray(j?.results) ? j.results : []).map(sfItem).filter(Boolean).map(it => ({ ...it, kind }))
  }

  // ---------- Poly Haven ----------
  // Poly Haven: t = models | textures | hdris (je eine Liste, eine Stunde zwischengespeichert)
  const phCache = {}
  async function phList(t = 'models') {
    const c = phCache[t]
    if (c && Date.now() - c.t < 3600000) return c.list
    const j = await getJson(`${PH}/assets?t=${t}`)
    const arr = v => Array.isArray(v) ? v.map(String) : []
    const list = Object.entries(j && typeof j === 'object' ? j : {}).filter(([id, a]) => /^[A-Za-z0-9_-]{1,80}$/.test(id) && a && typeof a === 'object').map(([id, a]) => ({ id, a, hay: [id.replace(/_/g, ' '), a.name, ...arr(a.tags), ...arr(a.categories)].join(' ').toLowerCase() }))
    phCache[t] = { t: Date.now(), list }
    return list
  }
  const stem = w => w.replace(/(ies)$/, 'y').replace(/([^s])s$/, '$1')
  function phMatch(list, q, kind = 'model') {
    const words = q.toLowerCase().split(/[^a-z0-9]+/).filter(w => w.length >= 3).map(stem)
    if (!words.length) return []
    return list.map(x => ({ x, n: words.filter(w => x.hay.includes(w)).length }))
      .filter(r => r.n === words.length).sort((a, b) => (b.x.a.download_count || 0) - (a.x.a.download_count || 0))
      .map(({ x: { id, a } }) => ({
        source: 'polyhaven', kind, id, name: clean(a.name || id).slice(0, 120) || id, author: clean(Object.keys(a.authors || {}).join(', ')).slice(0, 80) || 'Poly Haven',
        license: 'CC0', lic: 'cc0', url: `https://polyhaven.com/a/${id}`, faces: kind === 'model' || kind === 'world' ? Number(a.polycount) || null : null,
        thumb: `${PHCDN}/asset_img/thumbs/${id}.png?width=400`, size: null,
      }))
  }

  // ---------- ambientCG (alles CC0) ----------
  const acgId = id => typeof id === 'string' && /^[A-Za-z0-9_-]{1,60}$/.test(id)
  function acgZip(a) {
    const dl = a?.downloadFolders?.default?.downloadFiletypeCategories?.zip?.downloads
    return (Array.isArray(dl) ? dl : []).find(d => d && d.attribute === '1K-JPG' && typeof d.downloadLink === 'string') || null
  }
  function acgItem(a) {
    if (!a || !acgId(a.assetId) || (a.dataType && a.dataType !== 'Material')) return null
    const img = a.previewImage || {}
    const thumb = ['512-JPG-242424', '512-JPG-FFFFFF', '512-PNG', '256-PNG'].map(k => img[k]).find(u => typeof u === 'string') || null
    const zip = acgZip(a)
    return {
      source: 'ambientcg', kind: 'ground', id: a.assetId, name: clean(a.displayName || a.assetId).slice(0, 120) || a.assetId, author: 'ambientCG',
      license: 'CC0', lic: 'cc0', url: `https://ambientcg.com/a/${a.assetId}`, faces: null, thumb, size: Number(zip?.size) || null,
    }
  }
  async function searchAmbientCG(q) {
    const j = await getJson(`${ACG}/api/v2/full_json?type=Material&q=${encodeURIComponent(q)}&limit=12&sort=Popular&include=downloadData,imageData`)
    return (Array.isArray(j?.foundAssets) ? j.foundAssets : []).map(acgItem).filter(Boolean)
  }

  async function search(term, game, category, {literal=false}={}) {
    term = String(term || '').replace(/\s+/g, ' ').trim().slice(0, 80)
    if (!term) throw Object.assign(new Error('Bitte einen Suchbegriff eingeben.'), { status: 400 })
    const cat = Object.hasOwn(CATEGORIES, category || '') ? category : 'all', C = CATEGORIES[cat], kind = C.kind
    const ex = literal ? {queries:[term],ai:false} : await expand(term, game, cat)
    const qs = ex.queries.slice(0, 4)
    // Welche Quellen? Modelle/Orte: Sketchfab + Poly-Haven-Modelle; Böden: Poly-Haven-Texturen + ambientCG; Himmel: Poly-Haven-HDRIs
    const providers = []
    const prov = (id, name, run) => { const p = { id, name, ok: true, count: 0 }; providers.push(p); return { p, run } }
    const runs = []
    if (kind === 'model' || kind === 'world') {
      const sf = C.sf || [null]
      runs.push(prov('sketchfab', 'Sketchfab', q => searchSketchfab(q.q, sf[q.i % sf.length], kind)))
      runs.push(prov('polyhaven', 'Poly Haven', async q => phMatch(await phList('models'), q.q, kind)))
    } else if (kind === 'ground') {
      runs.push(prov('polyhaven', 'Poly Haven', async q => phMatch(await phList('textures'), q.q, 'ground')))
      runs.push(prov('ambientcg', 'ambientCG', q => searchAmbientCG(q.q)))
    } else {
      runs.push(prov('polyhaven', 'Poly Haven', async q => phMatch(await phList('hdris'), q.q, 'sky')))
    }
    // Je Quelle alle Suchwörter parallel; eine Quelle gilt als erreichbar, wenn mindestens ein Aufruf ging.
    const perProv = await Promise.all(runs.map(async ({ p, run }) => {
      let anyOk = false, err = null
      const lists = await Promise.all(qs.map((q, i) => Promise.resolve().then(() => run({ q, i })).then(l => { anyOk = true; return l }, e => { err = e; return [] })))
      if (!anyOk && err) { p.ok = false; p.error = errText(err) }
      return lists
    }))
    // Abwechselnd je Suchwort und Quelle, doppelte raus, höchstens 36.
    const lists = qs.flatMap((_, i) => perProv.map(l => l[i] || [])), seen = new Set(), results = []
    for (let k = 0; results.length < 36 && lists.some(l => l.length > k); k++) {
      for (const l of lists) { const it = l[k]; if (!it) continue; const key = it.source + ':' + it.id; if (seen.has(key)) continue; seen.add(key); results.push(it); if (results.length >= 36) break }
    }
    for (const p of providers) p.count = results.filter(r => r.source === p.id).length
    return { term, category: cat, kind, queries: qs, note: ex.note, ai: ex.ai, providers, results }
  }
  const errText = e => e?.name === 'TimeoutError' ? 'antwortet nicht' : e?.status ? `Fehler ${e.status}` : 'nicht erreichbar'

  // ---------- Vorschaubilder (nur erlaubte Bild-Server, zwischengespeichert) ----------
  async function thumb(u) {
    const url = okUrl(u, THUMB_HOSTS)
    if (!url || !THUMB_HOSTS.has(url.hostname) && !testHosts.has(url.host)) throw Object.assign(new Error('Bildquelle nicht erlaubt'), { status: 403 })
    const key = createHash('sha256').update(url.href).digest('hex').slice(0, 40), f = join(THUMBS, key)
    try { return { type: readFileSync(f + '.type', 'utf8'), data: readFileSync(f) } } catch { }
    let cur = url, r
    for (let hop = 0; hop < 4; hop++) {
      try { r = await fetch(cur, { headers: { 'user-agent': UA, accept: 'image/*' }, redirect: 'manual', signal: AbortSignal.timeout(12000) }) } catch { throw Object.assign(new Error('Bild nicht erreichbar'), { status: 502 }) }
      if (r.status < 300 || r.status >= 400) break
      const next = okUrl(new URL(r.headers.get('location') || '', cur).href, THUMB_HOSTS)
      if (!next) throw Object.assign(new Error('Umleitung nicht erlaubt'), { status: 403 })
      cur = next
    }
    if (!r.ok) throw Object.assign(new Error('Bild fehlt'), { status: 404 })
    const type = (r.headers.get('content-type') || '').split(';')[0].trim().toLowerCase()
    if (!/^image\/(png|jpeg|webp|gif|avif)$/.test(type)) throw Object.assign(new Error('Kein Bild'), { status: 415 })
    if (Number(r.headers.get('content-length')) > MAX_THUMB) throw Object.assign(new Error('Bild zu groß'), { status: 413 })
    const chunks = []; let n = 0
    for await (const c of r.body) { n += c.length; if (n > MAX_THUMB) throw Object.assign(new Error('Bild zu groß'), { status: 413 }); chunks.push(c) }
    const data = Buffer.concat(chunks)
    try { mkdirSync(THUMBS, { recursive: true }); writeFileSync(f, data); writeFileSync(f + '.type', type) } catch { }
    return { type, data }
  }

  // ---------- Herunterladen ----------
  const fail = (msg, code = 400, extra) => Object.assign(new Error(msg), { status: code, ...extra })
  // Lädt nur von erlaubten Servern; jede Umleitung wird erneut geprüft. maxBytes = noch freies Budget.
  async function download(url, file, maxBytes, md5, hosts) {
    const big = () => fail(`Der Download ist größer als ${Math.round(MAX_MODEL / 1048576)} MB.`, 413)
    if (maxBytes <= 0) throw big()
    let cur = okUrl(url, hosts), r
    if (!cur) throw fail('Unsicherer Download-Link.', 502)
    const signal = AbortSignal.timeout(180000)
    for (let hop = 0; ; hop++) {
      try { r = await fetch(cur, { headers: { 'user-agent': UA }, redirect: 'manual', signal }) } catch (e) { throw fail(e?.name === 'TimeoutError' ? 'Download hat zu lange gedauert.' : 'Download-Server nicht erreichbar.', 502) }
      if (r.status < 300 || r.status >= 400) break
      if (hop >= 5) throw fail('Zu viele Umleitungen beim Download.', 502)
      const next = okUrl(new URL(r.headers.get('location') || '', cur).href, hosts)
      if (!next) throw fail('Unsicherer Download-Link (Umleitung).', 502)
      cur = next
    }
    if (!r.ok) throw fail(`Download ging nicht (HTTP ${r.status}).`, 502)
    if (Number(r.headers.get('content-length')) > maxBytes) throw big()
    let n = 0; const h = createHash('md5')
    const limit = async function* (src) { for await (const c of src) { n += c.length; if (n > maxBytes) throw big(); h.update(c); yield c } }
    mkdirSync(dirname(file), { recursive: true })
    await pipeline(Readable.fromWeb(r.body), limit, createWriteStream(file))
    if (md5 && /^[a-f0-9]{32}$/.test(md5) && h.digest('hex') !== md5) throw fail('Download war beschädigt (Prüfsumme). Bitte nochmal versuchen.', 502)
    return n
  }
  const slugify = s => String(s || '').toLowerCase().replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss').normalize('NFKD').replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40).replace(/-+$/, '')
  const safeRel = p => typeof p === 'string' && p.length < 200 && !p.startsWith('/') && !/\\|^[a-z]:/i.test(p) && p.split('/').every(s => /^[A-Za-z0-9._ -]+$/.test(s) && s !== '..' && s !== '.')
  // Prüft eine GLB-Datei: Kopf „glTF“ und keine Kompression, die einen Zusatz-Decoder bräuchte.
  function checkGltfJson(j) {
    const need = [...(j.extensionsRequired || []), ...(j.extensionsUsed || [])]
    if (need.some(x => /draco|KHR_texture_basisu/i.test(x))) throw fail('Dieses Modell ist komprimiert (Draco/Basis) und lässt sich ohne Zusatz-Decoder nicht laden. Nimm bitte ein anderes.', 422)
  }
  function parseModelJson(text) {
    try { const j = JSON.parse(text); if (!j || typeof j !== 'object') throw 0; return j } catch { throw fail('Die heruntergeladene Datei ist kein gültiges Modell.', 422) }
  }
  function checkGlb(file) {
    const fd = openSync(file, 'r')
    try {
      const size = statSync(file).size
      const head = Buffer.alloc(20)
      if (readSync(fd, head, 0, 20, 0) !== 20 || head.toString('latin1', 0, 4) !== 'glTF') throw fail('Die heruntergeladene Datei ist kein GLB-Modell.', 422)
      const len = head.readUInt32LE(12); if (head.readUInt32LE(16) !== 0x4E4F534A || len > 32 << 20 || len > size - 20) throw fail('GLB-Datei unbekannt aufgebaut.', 422)
      const js = Buffer.alloc(len)
      if (readSync(fd, js, 0, len, 20) !== len) throw fail('Die heruntergeladene Datei ist kein gültiges Modell.', 422)
      checkGltfJson(parseModelJson(js.toString('utf8')))
    } finally { closeSync(fd) }
  }

  // ---------- ZIP lesen (ambientCG) ----------
  // Kleiner, sicherer Leser: zentrales Verzeichnis, nur „stored“/„deflate“, kein ZIP64, keine Verschlüsselung.
  // Jeder Eintragsname wird geprüft (kein ../, kein absoluter Pfad → ganzes Archiv abgelehnt), Größe vor und beim Entpacken begrenzt.
  function readZip(buf) {
    const bad = m => fail(m || 'Das ZIP-Archiv ist beschädigt.', 422)
    let eocd = -1
    for (let i = buf.length - 22; i >= Math.max(0, buf.length - 65557); i--) if (buf.readUInt32LE(i) === 0x06054b50) { eocd = i; break }
    if (eocd < 0) throw bad()
    const n = buf.readUInt16LE(eocd + 10), cdSize = buf.readUInt32LE(eocd + 12), cdOff = buf.readUInt32LE(eocd + 16)
    if (n === 0xffff || cdOff === 0xffffffff || cdOff + cdSize > eocd || n > 2000) throw bad()
    const entries = []
    for (let k = 0, p = cdOff; k < n; k++) {
      if (p + 46 > eocd || buf.readUInt32LE(p) !== 0x02014b50) throw bad()
      const flags = buf.readUInt16LE(p + 8), method = buf.readUInt16LE(p + 10), csize = buf.readUInt32LE(p + 20), usize = buf.readUInt32LE(p + 24)
      const nl = buf.readUInt16LE(p + 28), el = buf.readUInt16LE(p + 30), cl = buf.readUInt16LE(p + 32), off = buf.readUInt32LE(p + 42)
      const name = buf.toString(flags & 0x800 ? 'utf8' : 'latin1', p + 46, p + 46 + nl)
      if (!name || name.includes('\\') || name.includes('\0') || name.startsWith('/') || /^[a-z]:/i.test(name) || name.split('/').some(x => x === '..')) throw bad('Das ZIP-Archiv enthält ungültige Dateipfade.')
      entries.push({ name, base: name.split('/').pop(), method, csize, usize, off, flags })
      p += 46 + nl + el + cl
    }
    function read(e, max) {
      if (e.flags & 1) throw bad('Das ZIP-Archiv ist verschlüsselt.')
      if (e.usize > max || e.csize === 0xffffffff || e.usize === 0xffffffff) throw fail('Eine Datei im ZIP ist zu groß.', 413)
      if (e.off + 30 > buf.length || buf.readUInt32LE(e.off) !== 0x04034b50) throw bad()
      const start = e.off + 30 + buf.readUInt16LE(e.off + 26) + buf.readUInt16LE(e.off + 28)
      if (start + e.csize > buf.length) throw bad()
      const raw = buf.subarray(start, start + e.csize)
      let out
      if (e.method === 0) out = raw
      else if (e.method === 8) { try { out = inflateRawSync(raw, { maxOutputLength: max }) } catch (er) { throw er?.code === 'ERR_BUFFER_TOO_LARGE' || er instanceof RangeError ? fail('Eine Datei im ZIP ist zu groß.', 413) : bad() } }
      else throw bad('Unbekannte ZIP-Kompression.')
      if (out.length !== e.usize) throw bad()
      return out
    }
    return { entries, read }
  }
  const isJpeg = b => b.length > 3 && b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff
  const isHdr = b => /^#\?(RADIANCE|RGBE)/.test(b.toString('latin1', 0, 12))
  function checkFile(file, test, what) {
    const fd = openSync(file, 'r'), head = Buffer.alloc(16)
    try { readSync(fd, head, 0, 16, 0) } finally { closeSync(fd) }
    if (!test(head)) throw fail(`Die heruntergeladene Datei ist kein gültiges ${what}.`, 422)
  }
  // Was wohin darf: Art → erlaubte Quellen
  const KINDS = { model: ['sketchfab', 'polyhaven'], world: ['sketchfab', 'polyhaven'], ground: ['polyhaven', 'ambientcg'], sky: ['polyhaven'] }
  const MAIN = { ground: 'color.jpg', sky: 'sky.hdr' }
  const MAP_NAMES = ['color', 'normal', 'rough', 'ao']

  let importing = false
  async function importAsset({ source, id, game, name, kind = 'model' }, onStep = () => { }, auto=null) {
    const gd = gameDir(game); if (!gd) throw fail('Unbekanntes Spiel.')
    if (!Object.hasOwn(KINDS, kind || '')) throw fail('Unbekannte Art.')
    if (!KINDS[kind].includes(source)) throw fail('Unbekannte Quelle.')
    if (source === 'sketchfab' ? !/^[a-f0-9]{32}$/i.test(id || '') : source === 'ambientcg' ? !acgId(id) : !/^[A-Za-z0-9_-]{1,80}$/.test(id || '')) throw fail('Ungültige ID.')
    if (importing) throw fail('Es wird gerade schon etwas geladen.', 409)
    importing = true
    const assets = join(gd, 'assets'), tmp = join(assets, `.laden-${randomBytes(4).toString('hex')}`)
    try {
      let meta, main = MAIN[kind], maps
      if (source === 'sketchfab') {
        const token = readToken(); if (!token) throw fail('Für Sketchfab fehlt noch dein Token.', 401, { needToken: true })
        const auth = { authorization: `Token ${token}` }
        onStep('prüft Lizenz')
        let m; try { m = await getJson(`${SF}/models/${id}`, { headers: auth }) } catch (e) { throw fail(e.status === 404 ? 'Dieses Modell gibt es nicht mehr.' : 'Sketchfab ist gerade nicht erreichbar.', 502) }
        const lic = sfLicense(m.license)
        if (!lic) throw fail('Dieses Modell hat keine freie Lizenz (nur CC0 oder CC-BY erlaubt).', 403)
        meta = { source, id, name: clean(m.name || name).slice(0, 120) || 'Modell', author: clean(m.user?.displayName || m.user?.username).slice(0, 80) || 'unbekannt', license: LICENSES[lic], url: typeof m.viewerUrl === 'string' && /^https:\/\/sketchfab\.com\//.test(m.viewerUrl) ? m.viewerUrl : `https://sketchfab.com/3d-models/${id}` }
        let d
        try { d = await getJson(`${SF}/models/${id}/download`, { headers: auth }) }
        catch (e) { throw e.status === 401 || e.status === 403 ? fail('Sketchfab hat den Token abgelehnt. Bitte im Reiter System prüfen.', 401, { needToken: true }) : fail('Download-Link von Sketchfab ging nicht.', 502) }
        const glb = d?.glb
        if (!glb?.url) throw fail('Für dieses Modell bietet Sketchfab keine GLB-Datei an. Nimm bitte ein anderes.', 422)
        if (Number(glb.size) > MAX_MODEL) throw fail(`Das Modell ist zu groß (${Math.round(glb.size / 1048576)} MB, erlaubt sind ${MAX_MODEL / 1048576} MB).`, 413)
        if (!okUrl(glb.url, DL_HOSTS_SF)) throw fail('Unsicherer Download-Link.', 502)
        onStep('lädt herunter'); main = 'model.glb'
        await download(glb.url, join(tmp, main), MAX_MODEL, null, DL_HOSTS_SF)
        checkGlb(join(tmp, main))
      } else if (source === 'ambientcg') {
        // Boden von ambientCG: 1K-JPG-ZIP laden, nur Farbe/Normal/Rauheit/AO entpacken
        onStep('prüft Lizenz')
        let j; try { j = await getJson(`${ACG}/api/v2/full_json?id=${encodeURIComponent(id)}&include=downloadData`) } catch { throw fail('ambientCG ist gerade nicht erreichbar.', 502) }
        const a = (Array.isArray(j?.foundAssets) ? j.foundAssets : []).find(x => x?.assetId === id)
        if (!a) throw fail('Diesen Boden gibt es bei ambientCG nicht (mehr).', 404)
        if (a.dataType && a.dataType !== 'Material') throw fail('Das ist kein Boden-Material.', 422)
        const zip = acgZip(a)
        if (!zip) throw fail('Für diesen Boden gibt es keine 1K-JPG-Datei.', 422)
        if (Number(zip.size) > MAX_MODEL) throw fail(`Der Boden ist zu groß (${Math.round(zip.size / 1048576)} MB).`, 413)
        if (!okUrl(zip.downloadLink, DL_HOSTS_ACG)) throw fail('Unsicherer Download-Link.', 502)
        meta = { source, id, name: clean(a.displayName || name || id).slice(0, 120) || id, author: 'ambientCG', license: 'CC0', url: `https://ambientcg.com/a/${id}` }
        onStep('lädt herunter')
        const zf = join(tmp, '.archiv.zip')
        await download(zip.downloadLink, zf, MAX_MODEL, null, DL_HOSTS_ACG)
        onStep('entpackt')
        const z = readZip(readFileSync(zf))
        const want = { color: /_(Color|Albedo|Diffuse|BaseColor)\.jpe?g$/i, normal: /_NormalGL\.jpe?g$/i, rough: /_Roughness\.jpe?g$/i, ao: /_AmbientOcclusion\.jpe?g$/i }
        maps = []
        for (const k of MAP_NAMES) {
          const e = z.entries.find(x => want[k].test(x.base)); if (!e) continue
          const data = z.read(e, MAX_MAP)
          if (!isJpeg(data)) throw fail('Im Archiv ist ein kaputtes Bild.', 422)
          writeFileSync(join(tmp, k + '.jpg'), data); maps.push(k)
        }
        rmSync(zf, { force: true })
        if (!maps.includes('color')) throw fail('Im Archiv fehlt das Farbbild.', 422)
      } else if (kind === 'ground' || kind === 'sky') {
        // Poly Haven: Textur (1k-JPGs) oder HDRI (.hdr)
        const t = kind === 'ground' ? 'textures' : 'hdris'
        let list; try { list = await phList(t) } catch { throw fail('Poly Haven ist gerade nicht erreichbar.', 502) }
        const a = list.find(x => x.id === id)?.a
        if (!a) throw fail(kind === 'ground' ? 'Diesen Boden gibt es bei Poly Haven nicht (mehr).' : 'Diesen Himmel gibt es bei Poly Haven nicht (mehr).', 404)
        meta = { source, id, name: clean(a.name || name || id).slice(0, 120) || id, author: clean(Object.keys(a.authors || {}).join(', ')).slice(0, 80) || 'Poly Haven', license: 'CC0', url: `https://polyhaven.com/a/${id}` }
        let f; try { f = await getJson(`${PH}/files/${encodeURIComponent(id)}`) } catch { throw fail('Poly Haven ist gerade nicht erreichbar.', 502) }
        onStep('lädt herunter')
        if (kind === 'ground') {
          const pick = (...keys) => { for (const k of keys) { const r = f?.[k]?.['1k']?.jpg; if (r?.url) return r } return null }
          const src = { color: pick('Diffuse', 'diffuse', 'diff', 'Color', 'col'), normal: pick('nor_gl', 'Normal', 'normal'), rough: pick('Rough', 'rough', 'Roughness'), ao: pick('AO', 'ao') }
          if (!src.color) throw fail('Für diesen Boden gibt es kein Farbbild.', 422)
          for (const r of Object.values(src)) if (r && !okUrl(r.url, DL_HOSTS_PH)) throw fail('Unsicherer Download-Link.', 502)
          maps = []; let used = 0
          for (const k of MAP_NAMES) {
            if (!src[k]) continue
            const file = join(tmp, k + '.jpg')
            used += await download(src[k].url, file, Math.min(MAX_MAP, MAX_MODEL - used), src[k].md5, DL_HOSTS_PH)
            checkFile(file, isJpeg, 'Bild'); maps.push(k)
          }
        } else {
          const h1 = f?.hdri?.['1k']?.hdr, h2 = f?.hdri?.['2k']?.hdr
          // 2k sieht als Hintergrund deutlich besser aus; nur wenn es klein genug ist
          const h = h2?.url && Number(h2.size) > 0 && Number(h2.size) <= 8 * 1048576 ? h2 : h1
          if (!h?.url) throw fail('Für diesen Himmel gibt es keine .hdr-Datei.', 422)
          if (Number(h.size) > MAX_MODEL) throw fail('Der Himmel ist zu groß.', 413)
          if (!okUrl(h.url, DL_HOSTS_PH)) throw fail('Unsicherer Download-Link.', 502)
          await download(h.url, join(tmp, main), MAX_MODEL, h.md5, DL_HOSTS_PH)
          checkFile(join(tmp, main), isHdr, 'HDR-Bild')
        }
      } else {
        const list = await phList('models').catch(() => [])
        const a = list.find(x => x.id === id)?.a || {}
        meta = { source, id, name: clean(a.name || name || id).slice(0, 120) || id, author: clean(Object.keys(a.authors || {}).join(', ')).slice(0, 80) || 'Poly Haven', license: 'CC0', url: `https://polyhaven.com/a/${id}` }
        let f; try { f = await getJson(`${PH}/files/${encodeURIComponent(id)}`) } catch { throw fail('Poly Haven ist gerade nicht erreichbar.', 502) }
        const g = f?.gltf?.['1k']?.gltf || f?.gltf?.['2k']?.gltf
        if (!g?.url) throw fail('Für dieses Modell gibt es keine glTF-Datei.', 422)
        const inc = Object.entries(g.include || {})
        for (const [p, x] of inc) if (!safeRel(p) || !x?.url) throw fail('Das Modell enthält ungültige Dateipfade.', 422)
        const total = (Number(g.size) || 0) + inc.reduce((s, [, x]) => s + (Number(x.size) || 0), 0)
        if (total > MAX_MODEL) throw fail(`Das Modell ist zu groß (${Math.round(total / 1048576)} MB).`, 413)
        for (const u of [g.url, ...inc.map(([, x]) => x.url)]) if (!okUrl(u, DL_HOSTS_PH)) throw fail('Unsicherer Download-Link.', 502)
        onStep('lädt herunter'); main = 'model.gltf'
        // Ein gemeinsames Budget für alle Teile, egal was die API als Größe angibt.
        let used = await download(g.url, join(tmp, main), MAX_MODEL, g.md5, DL_HOSTS_PH)
        for (const [p, x] of inc) {
          const dest = resolve(tmp, p); if (!dest.startsWith(tmp + sep)) throw fail('Das Modell enthält ungültige Dateipfade.', 422)
          used += await download(x.url, dest, MAX_MODEL - used, x.md5, DL_HOSTS_PH)
        }
        checkGltfJson(parseModelJson(readFileSync(join(tmp, main), 'utf8')))
      }
      if(auto && (auto.stopped()||!(meta.license==='CC0'||(auto.attribution&&meta.license==='CC-BY 4.0'&&meta.author!=='unbekannt'))))throw fail('Automatischer Import gestoppt oder Lizenz geändert.')
      if(auto?.blender && main==='model.glb' && await makeLod(tmp,auto.remaining,checkGlb,auto.stopped))meta.lod='low.glb'
      if(auto?.stopped())throw fail('Import abgebrochen.')
      // Ordnername: aus dem Namen; gleiches Modell nochmal → gleicher Ordner (wird ersetzt)
      let base = slugify(meta.name) || `${source}-${slugify(id) || 'modell'}`, slug = base
      for (let i = 2; ; i++) {
        const d = join(assets, slug)
        if (!existsSync(d)) break
        try { const h = JSON.parse(readFileSync(join(d, 'herkunft.json'), 'utf8')); if (!auto && h.source === source && h.id === id) { rmSync(d, { recursive: true, force: true }); break } } catch { }
        slug = `${base}-${i}`
      }
      writeFileSync(join(tmp, 'herkunft.json'), JSON.stringify({ ...meta, kind, file: main, ...(maps ? { maps } : {}), geladen: new Date().toISOString() }, null, 2) + '\n')
      const bytes=folder=>readdirSync(folder,{withFileTypes:true}).reduce((total,f)=>total+(f.isDirectory()?bytes(join(folder,f.name)):statSync(join(folder,f.name)).size),0)
      const installed=bytes(tmp)
      if(auto&&installed>auto.remaining)throw fail('Asset-Limit erreicht. Temporäre Dateien werden entfernt.')
      const final = join(assets, slug)
      if (!final.startsWith(resolve(ROOT, 'games') + sep)) throw fail('Ungültiger Pfad.')
      renameSync(tmp, final)
      const rel = `games/${game}/assets/${slug}/`
      const line = `- ${meta.name} von ${meta.author} (${meta.license}, ${meta.url}${meta.license==='CC-BY 4.0'?', https://creativecommons.org/licenses/by/4.0/':''}${meta.lod?', zusätzliche vereinfachte Geometrie mit Blender':''}) → ${rel}`
      const cf = join(ROOT, 'CREDITS.md')
      let credits = ''; try { credits = readFileSync(cf, 'utf8') } catch { }
      if (!credits.includes(`→ ${rel}\n`) && !credits.endsWith(`→ ${rel}`)) appendFileSync(cf, (credits && !credits.endsWith('\n') ? '\n' : '') + line + '\n')
      else writeFileSync(cf, credits.split('\n').map(l => l.endsWith(`→ ${rel}`) ? line : l).join('\n'))
      // Boden = ganzer Ordner (color/normal/rough/ao), sonst die Hauptdatei
      return { bytes:installed,lod:meta.lod?rel+meta.lod:null,path: rel + main, file: kind === 'ground' ? `assets/${slug}/` : `assets/${slug}/${main}`, slug, kind, maps, name: meta.name, author: meta.author, license: meta.license, url: meta.url, source }
    } finally {
      rmSync(tmp, { recursive: true, force: true })
      importing = false
    }
  }

  return { search, thumb, importAsset, setToken, clearToken, status, expand, gameDir, readZip, get importing() { return importing } }
}

// Direkt aufrufen für einen schnellen Test: node tools/asset-search.mjs "motocross" dreckflug-mx [kategorie]
if (process.argv[1] && import.meta.url === new URL('file://' + resolve(process.argv[1])).href) {
  const ROOT = resolve(dirname(new URL(import.meta.url).pathname), '..')
  const a = createAssets({ ROOT, STATE: join(ROOT, '.spielwerk') })
  const r = await a.search(process.argv[2] || 'barrel', process.argv[3] || 'schrott-derby', process.argv[4] || 'all')
  console.log(JSON.stringify({ ...r, results: r.results.slice(0, 8) }, null, 1), '\nTreffer:', r.results.length)
}
