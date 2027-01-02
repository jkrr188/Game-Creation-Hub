// Gemeinsames Repertoire aller Unity-Spiele: Katalog bauen, suchen und Dateien nachladen (nur Node, keine Pakete).
//   node tools/unity/repertoire.mjs suchen <wörter …>      deutsch oder englisch, auch „himmel abend“ oder „modell strasse“
//   node tools/unity/repertoire.mjs laden <id …>           lädt nach Assets/Basis/Repertoire/Dateien/<id>/
//   node tools/unity/repertoire.mjs laden --spiel <slug>   alles, was im Code des Spiels steht
//   node tools/unity/repertoire.mjs laden --alle           das ganze Repertoire (viele Gigabyte)
//   node tools/unity/repertoire.mjs katalog                katalog.json und CREDITS.md neu schreiben (nach Änderungen an auswahl-*.json)
//   node tools/unity/repertoire.mjs modelle <commit>       Nachlade-Liste für Assets/Basis/Modelle/ aus einem Commit schreiben
import { createHash } from 'node:crypto'
import { execFileSync } from 'node:child_process'
import { existsSync, mkdirSync, readFileSync, readdirSync, renameSync, rmSync, writeFileSync } from 'node:fs'
import { basename, dirname, join, resolve, sep } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

const HIER = dirname(fileURLToPath(import.meta.url))
const PROJEKT = 'unity/GameCreationHub'
export const REPERTOIRE = PROJEKT + '/Assets/Basis/Repertoire', MODELLE = PROJEKT + '/Assets/Basis/Modelle'
const API = 'https://api.polyhaven.com', DL = 'https://dl.polyhaven.org/', ROH = 'https://raw.githubusercontent.com/jkrr188/Game-Creation-Hub/'
const UA = { 'user-agent': 'asset-fetch/1.0' }
const lies = f => JSON.parse(readFileSync(f, 'utf8'))
const kurz = t => String(t).toLowerCase().replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss')
// Reihenfolge bleibt, höchstens n gleichzeitig
async function parallel(liste, n, tun) {
  const aus = new Array(liste.length); let i = 0
  await Promise.all(Array.from({ length: Math.min(n, liste.length) }, async () => { while (i < liste.length) { const k = i++; aus[k] = await tun(liste[k], k) } }))
  return aus
}

// ---------- Katalog ----------
const gelesen = new Map()
export function katalog(root) {
  const f = join(root, REPERTOIRE, 'katalog.json')
  if (!existsSync(f)) return []
  const text = readFileSync(f, 'utf8')
  if (gelesen.get(f)?.text !== text) gelesen.set(f, { text, liste: JSON.parse(text).eintraege })
  return gelesen.get(f).liste
}
export const auswahl = () => readdirSync(join(HIER, 'repertoire')).filter(f => /^auswahl-.*\.json$/.test(f)).sort().flatMap(f => lies(join(HIER, 'repertoire', f)))

const platzName = p => p.toLowerCase().replace(/\.\d{3}$/, '').replace(/[^a-z0-9_]+/g, '_')
// Dateien eines Poly-Haven-Eintrags → [{ pfad, url, groesse, md5 }], pfad so benannt, wie Unity ihn sucht (Design: „Dateinamen“)
export function dateiListe(e, f) {
  const aus = [], fehlt = []
  const dazu = (pfad, d) => { if (!d?.url) return false; aus.push({ pfad, url: d.url, groesse: d.size, md5: d.md5 }); return true }
  const bild = (schluessel, endungen = ['jpg', 'png']) => { for (const s of schluessel) for (const st of [e.stufe, '2k', '4k', '1k']) for (const x of endungen) { const d = f[s]?.[st]?.[x]; if (d) return d } return null }
  if (e.art === 'himmel') { if (!dazu(e.id + '.hdr', f.hdri?.[e.stufe]?.hdr)) fehlt.push('hdr') }
  else if (e.art === 'material') {
    for (const [k, n, muss] of [['Diffuse', 'color', 1], ['nor_gl', 'normal', 1], ['arm', 'arm', 1], ['Displacement', 'disp', 0]]) if (!dazu(`${e.id}_${n}.jpg`, bild([k], ['jpg'])) && muss) fehlt.push(k)
  } else if (e.art === 'modell') {
    if (!dazu(e.id + '.fbx', (f.fbx?.[e.stufe] || f.fbx?.['2k'])?.fbx)) fehlt.push('fbx')
    const plaetze = Object.entries(e.plaetze || {})
    for (const [platz, vor] of plaetze.length ? plaetze : [[e.id, '']]) {
      if (/glas/i.test(platz)) continue // Glas baut Unity ohne Bilder
      const p = vor ? vor + '_' : '', name = platzName(platz)
      const auf = k => { const ersatz = e.fehlt?.[p + k]; return ersatz ? [ersatz] : k === 'diff' && !vor ? ['Diffuse', 'diff'] : [p + k] }
      if (!dazu(`textures/${name}_diff.jpg`, bild(auf('diff')))) fehlt.push(p + 'diff')
      if (!dazu(`textures/${name}_nor_gl.jpg`, bild(auf('nor_gl')))) fehlt.push(p + 'nor_gl')
      dazu(`textures/${name}_arm.jpg`, bild(auf('arm')))
      const durch = (e.durchsicht || []).filter(d => vor ? d === p + 'alpha' || d === p + 'opacity' : /^(alpha|opacity)$/i.test(d))
      if (durch.length) { const d = bild(durch); if (d) dazu(`textures/${name}_alpha${d.url.endsWith('.png') ? '.png' : '.jpg'}`, d) }
    }
  }
  // Ein Farbbild ohne eigenes jpg (nur png) behält seine Endung
  for (const d of aus) if (/_(diff|nor_gl|arm)\.jpg$/.test(d.pfad) && d.url.endsWith('.png')) d.pfad = d.pfad.replace(/jpg$/, 'png')
  return { dateien: aus, fehlt }
}

async function baueKatalog(root) {
  const json = async p => { for (let i = 0; ; i++) { try { const r = await fetch(API + p, { headers: UA, signal: AbortSignal.timeout(30000) }); if (!r.ok) throw Error(r.status + ' ' + p); return await r.json() } catch (e) { if (i > 2) throw e } } }
  const ph = Object.assign({}, ...await Promise.all(['textures', 'models', 'hdris'].map(t => json('/assets?type=' + t))))
  const probleme = [], da = new Set()
  const eintraege = await parallel(auswahl(), 8, async roh => {
    const { quellId, sorten, plaetze, fehlt, durchsicht, lods, ...e } = roh
    if (da.has(e.id)) probleme.push(e.id + ': doppelt'); da.add(e.id)
    if (sorten) { e.teile = sorten.map(s => ({ ...s, dreiecke: [].concat(s.dreiecke)[0] })); e.satz = sorten.length > 1; e.streuen ??= false }
    if (e.massstab && e.masse) for (const o of [e, ...(e.teile || [])]) if (o.masse) o.masse = o.masse.map(v => +(v * e.massstab).toFixed(3))
    if (e.quelle === 'eigen') { if (!existsSync(join(root, REPERTOIRE, 'Eigen', e.id))) probleme.push(e.id + ': Ordner in Eigen/ fehlt'); return e }
    if (!ph[quellId]) { probleme.push(`${e.id}: ${quellId} gibt es nicht`); return e }
    const l = dateiListe(roh, await json('/files/' + quellId))
    if (l.fehlt.length) probleme.push(`${e.id}: ohne ${l.fehlt.join(', ')}`)
    return { ...e, autoren: Object.keys(ph[quellId].authors || {}), lizenz: 'CC0', url: 'https://polyhaven.com/a/' + quellId, titel: ph[quellId].name, dateien: l.dateien }
  })
  eintraege.sort((a, b) => a.art.localeCompare(b.art) || a.gruppe.localeCompare(b.gruppe) || a.id.localeCompare(b.id))
  // Eine Zeile je Eintrag: kleine Unterschiede in Git
  writeFileSync(join(root, REPERTOIRE, 'katalog.json'), '{\n "eintraege": [\n' + eintraege.map(e => '  ' + JSON.stringify(e)).join(',\n') + '\n ]\n}\n')
  schreibeCredits(root, eintraege)
  return { eintraege, probleme }
}

const VON = '<!-- repertoire:anfang -->', BIS = '<!-- repertoire:ende -->'
export function creditsText(eintraege) {
  const z = e => e.quelle === 'eigen'
    ? `- \`${e.id}\` ${e.name} – ${(e.autoren || []).join(', ')} – ${e.lizenz}${e.quellen?.length ? ' – aus ' + e.quellen.map(q => q.link || q.url || q.id).join(', ') : ''}`
    : `- \`${e.id}\` ${e.titel} – ${e.autoren.join(', ')} – CC0 – ${e.url}`
  return `${VON}\n## Unity-Repertoire (\`${REPERTOIRE}/\`)\nErzeugt von \`node tools/unity/repertoire.mjs katalog\`, nicht von Hand ändern. Poly Haven (CC0) wird beim Bau geladen, „Eigen“ liegt im Repo.\n${eintraege.map(z).join('\n')}\n${BIS}`
}
function schreibeCredits(root, eintraege) {
  const f = join(root, 'CREDITS.md'), t = readFileSync(f, 'utf8'), a = t.indexOf(VON), b = t.indexOf(BIS), neu = creditsText(eintraege)
  writeFileSync(f, a < 0 ? t.trimEnd() + '\n\n' + neu + '\n' : t.slice(0, a) + neu + t.slice(b + BIS.length))
}

// ---------- Laden ----------
// Sonne im Himmelsbild deckeln (Radiance, 4 Bytes je Bildpunkt): Das Richtungslicht ist die Sonne, sonst leuchtet sie doppelt in jeden Schatten.
export function deckeln(b, kappe) {
  let o = 0, kopf = ''
  do { const e = b.indexOf(10, o); if (e < 0 || o > 4000) throw Error('kein HDR-Bild'); kopf = b.toString('latin1', o, e); o = e + 1 } while (!kopf.startsWith('-Y '))
  const [, h, , w] = kopf.split(' ').map(Number), teile = [b.subarray(0, o)], zeile = Buffer.alloc(w * 4)
  let ersetzt = 0
  for (let y = 0; y < h; y++) {
    const anfang = o
    if (b[o] !== 2 || b[o + 1] !== 2 || (b[o + 2] << 8 | b[o + 3]) !== w) throw Error('HDR-Bild ungewöhnlich gepackt')
    o += 4
    for (let k = 0; k < 4; k++) for (let x = 0; x < w;) {
      let n = b[o++]
      if (n > 128) { const v = b[o++]; for (n -= 128; n--;) zeile[x++ * 4 + k] = v } else while (n--) zeile[x++ * 4 + k] = b[o++]
    }
    let neu = false
    for (let x = 0; x < w * 4; x += 4) {
      const f = 2 ** (zeile[x + 3] - 136), hell = (0.2126 * zeile[x] + 0.7152 * zeile[x + 1] + 0.0722 * zeile[x + 2]) * f
      if (hell <= kappe) continue
      const q = f * kappe / hell, r = zeile[x] * q, g = zeile[x + 1] * q, l = zeile[x + 2] * q, e = Math.ceil(Math.log2(Math.max(r, g, l) * 256 / 255.5))
      const m = 2 ** (8 - e); zeile[x] = Math.min(255, r * m); zeile[x + 1] = Math.min(255, g * m); zeile[x + 2] = Math.min(255, l * m); zeile[x + 3] = e + 128
      neu = true; ersetzt++
    }
    if (!neu) { teile.push(b.subarray(anfang, o)); continue }
    // Geänderte Zeile ohne Lauflängen in Blöcken von höchstens 128 Bytes schreiben
    const z = [Buffer.from([2, 2, w >> 8, w & 255])]
    for (let k = 0; k < 4; k++) for (let x = 0; x < w; x += 128) { const n = Math.min(128, w - x), s = Buffer.alloc(n + 1); s[0] = n; for (let i = 0; i < n; i++) s[i + 1] = zeile[(x + i) * 4 + k]; z.push(s) }
    teile.push(...z)
  }
  return { bild: Buffer.concat(teile), ersetzt }
}

const marke = e => createHash('sha1').update(JSON.stringify([e.dateien, e.kappe || 0])).digest('hex')
const ordner = (root, e) => join(root, REPERTOIRE, e.quelle === 'eigen' ? 'Eigen' : 'Dateien', e.id)
export function istDa(root, e) {
  if (e.quelle === 'eigen') return existsSync(ordner(root, e))
  try { return readFileSync(join(ordner(root, e), '.geladen'), 'utf8') === marke(e) && e.dateien.every(d => existsSync(join(ordner(root, e), d.pfad))) } catch { return false }
}
async function hole(url, { signal, md5, sha256, erlaubt }) {
  if (!url.startsWith(erlaubt)) throw Error('Unerwartete Adresse ' + url)
  const basis = process.env.SPIELWERK_REP_QUELLE // Test: Ersatz-Server statt der echten Adresse
  const ziel = basis ? basis + '/' + url.slice(erlaubt.length) : url
  for (let i = 0; ; i++) try {
    const uhr = AbortSignal.timeout(300000), r = await fetch(ziel, { headers: UA, signal: signal ? AbortSignal.any([signal, uhr]) : uhr })
    if (!r.ok) throw Error(`Download ging nicht (${r.status}): ${basename(url)}`)
    const b = Buffer.from(await r.arrayBuffer())
    if (md5 && createHash('md5').update(b).digest('hex') !== md5 || sha256 && createHash('sha256').update(b).digest('hex') !== sha256) throw Error('Prüfsumme falsch: ' + basename(url))
    return b
  } catch (e) { if (i >= 2 || signal?.aborted) throw e; await new Promise(ok => setTimeout(ok, 800 * (i + 1))) }
}
const schreibe = (f, b) => { mkdirSync(dirname(f), { recursive: true }); writeFileSync(f + '.teil', b); renameSync(f + '.teil', f) }

// Einträge laden, was schon da ist, bleibt. → { geladen: [id], fehler: [text], mb }. Wirft nicht.
export async function laden(root, eintraege, { signal, melde = () => { } } = {}) {
  const offen = eintraege.filter(e => !istDa(root, e)), fehler = [], geladen = []
  const eigenFehlt = offen.filter(e => e.quelle === 'eigen'); for (const e of eigenFehlt) fehler.push(`${e.id}: gehört ins Repo und fehlt dort`)
  const holen = offen.filter(e => e.quelle !== 'eigen'), gesamt = holen.reduce((s, e) => s + e.dateien.reduce((t, d) => t + d.groesse, 0), 0)
  let fertig = 0
  if (holen.length) melde(`Repertoire: lade ${holen.length} Einträge, ${Math.round(gesamt / 1e6)} MB`)
  await parallel(holen, 3, async e => {
    const o = ordner(root, e)
    try {
      rmSync(join(o, '.geladen'), { force: true })
      for (const f of ['_maske', '_ausgestanzt']) for (const t of [o, join(o, 'textures')]) if (existsSync(t)) for (const n of readdirSync(t)) if (n.includes(f)) rmSync(join(t, n))
      await parallel(e.dateien, 4, async d => {
        const ziel = resolve(o, d.pfad); if (!ziel.startsWith(resolve(o) + sep)) throw Error('Pfad verlässt den Ordner')
        let b = await hole(d.url, { signal, md5: d.md5, erlaubt: DL })
        if (e.kappe && d.pfad.endsWith('.hdr')) b = deckeln(b, e.kappe).bild
        schreibe(ziel, b); fertig += d.groesse
      })
      writeFileSync(join(o, '.geladen'), marke(e)); geladen.push(e.id)
      melde(`Repertoire: ${e.id} da (${Math.round(fertig / 1e6)} von ${Math.round(gesamt / 1e6)} MB)`)
    } catch (x) { fehler.push(`${e.id}: ${signal?.aborted ? 'abgebrochen' : x.message}`) }
  })
  return { geladen, fehler, mb: Math.round(fertig / 1e6) }
}

// ---------- Modelle mit Namensnennung (Assets/Basis/Modelle) ----------
// nachladen.json: { commit, dateien: [{ pfad, groesse, sha256 }] }, die Dateien liegen in diesem Commit des eigenen Repos
const nachlade = root => { try { return lies(join(root, MODELLE, 'nachladen.json')) } catch { return null } }
function schreibeNachladen(root, commit) {
  const git = (...a) => execFileSync('git', ['-C', root, ...a], { maxBuffer: 1e9 })
  const voll = git('rev-parse', '--verify', commit + '^{commit}').toString().trim()
  const dateien = git('ls-tree', '-r', '--name-only', '-z', voll, '--', MODELLE).toString().split('\0').filter(p => /\.(glb|fbx|png|jpg)$/i.test(p)).map(p => { const b = git('show', `${voll}:${p}`); return { pfad: p.slice(MODELLE.length + 1), groesse: b.length, sha256: createHash('sha256').update(b).digest('hex') } })
  if (!dateien.length) throw Error('In diesem Commit liegen keine Modelle')
  mkdirSync(join(root, MODELLE), { recursive: true })
  writeFileSync(join(root, MODELLE, 'nachladen.json'), JSON.stringify({ commit: voll, dateien }, null, 1) + '\n')
  return dateien
}
export async function ladeModelle(root, namen, { signal, melde = () => { } } = {}) {
  const n = nachlade(root), fehler = [], geladen = []
  const offen = (n?.dateien || []).filter(d => namen.has(basename(dirname(d.pfad))) && !existsSync(join(root, MODELLE, d.pfad)))
  if (offen.length) melde(`Modelle: lade ${offen.length} Dateien, ${Math.round(offen.reduce((s, d) => s + d.groesse, 0) / 1e6)} MB`)
  await parallel(offen, 4, async d => {
    try {
      const ziel = resolve(root, MODELLE, d.pfad); if (!ziel.startsWith(resolve(root, MODELLE) + sep) || !/^[0-9a-f]{40}$/.test(n.commit)) throw Error('Liste ist kaputt')
      schreibe(ziel, await hole(`${ROH}${n.commit}/${MODELLE}/${d.pfad}`, { signal, sha256: d.sha256, erlaubt: ROH })); geladen.push(d.pfad)
    } catch (x) { fehler.push(`${d.pfad}: ${x.message}`) }
  })
  return { geladen, fehler }
}
function modellInfos(root) {
  const aus = [], lauf = o => { let l; try { l = readdirSync(o, { withFileTypes: true }) } catch { return } for (const e of l) e.isDirectory() ? lauf(join(o, e.name)) : e.name === 'herkunft.json' && (() => { try { aus.push({ ordner: o, ...lies(join(o, e.name)) }) } catch { } })() }
  lauf(join(root, MODELLE))
  return aus
}

// ---------- Was braucht ein Spiel? ----------
// Kennungen stehen als Text im C#-Code: "rep:<id>" überall, bei Dateien mit Basis.Repertoire auch Rep.Oberflaeche("<id>")
export function benutzt(root, spielOrdner) {
  const ids = new Set(), worte = new Set(), alle = new Set(katalog(root).map(e => e.id))
  const lauf = o => {
    let l; try { l = readdirSync(o, { withFileTypes: true }) } catch { return }
    for (const e of l) {
      const p = join(o, e.name)
      if (e.isDirectory()) { if (e.name !== 'Erzeugt' && !e.name.endsWith('~')) lauf(p); continue }
      if (!/\.(cs|json)$/.test(e.name)) continue
      const t = readFileSync(p, 'utf8')
      for (const m of t.matchAll(/rep:([a-z0-9_]+)/g)) ids.add(m[1])
      const rep = /Basis\.Repertoire/.test(t)
      for (const m of t.matchAll(/"((?:[^"\\\n]|\\.)*)"/g)) { if (rep && alle.has(m[1])) ids.add(m[1]); for (const w of m[1].split('/')) worte.add(w.replace(/\.\w+$/, '')) }
    }
  }
  lauf(spielOrdner)
  return { ids, worte }
}
// Vor jedem Szenenbau (tools/unity/editor.mjs). → Hinweise als Text, wirft nicht.
export async function sicherstellen(root, spielOrdner, opt = {}) {
  if (process.env.SPIELWERK_REP_LADEN === '0') return []
  try {
    const { ids, worte } = benutzt(root, spielOrdner), l = await laden(root, katalog(root).filter(e => ids.has(e.id)), opt), m = await ladeModelle(root, worte, opt)
    return [...l.fehler, ...m.fehler].map(f => 'Repertoire: ' + f)
  } catch (e) { return ['Repertoire: ' + e.message] }
}

// ---------- Suchen ----------
const ARTEN = { material: 'material', materialien: 'material', textur: 'material', modell: 'modell', modelle: 'modell', himmel: 'himmel', stimmung: 'himmel', decal: 'decal', aufkleber: 'decal', detail: 'detail' }
const tafel = e => e.art === 'material' ? 'materialien-' + e.gruppe : e.art === 'himmel' ? 'himmel' : e.art !== 'modell' ? 'decals' : e.gruppe === 'truemmer' ? 'truemmer' : e.quelle !== 'eigen' ? 'modelle-' + e.gruppe : { baeume: /laub/.test(e.id) ? 'natur-laubbaeume' : 'natur-nadelbaeume', buesche: 'natur-laubbaeume', felsen: 'natur-felsen', totholz: 'natur-totholz' }[e.gruppe] || 'natur-gras-kraeuter'
const aufruf = e => ({ material: `Rep.Oberflaeche("${e.id}")`, himmel: `Rep.Stimmung("${e.id}")`, decal: `Rep.Aufkleber("${e.id}", …)`, detail: 'automatisch', modell: e.streuen || e.gruppe === 'truemmer' ? `Rep.Sorten("${e.id}")` : `Modell(…, "rep:${e.id}", …)` })[e.art]
export function suchen(root, woerter, { art = null, max = 25 } = {}) {
  const w = woerter.map(kurz).filter(x => x.length > 1).filter(x => { if (ARTEN[x] && !art) { art = ARTEN[x]; return false } return true })
  const treffer = katalog(root).filter(e => !art || e.art === art).map(e => {
    const felder = [e.id, e.gruppe, e.name, ...(e.tags || []), e.stimmung || ''].map(kurz)
    const n = w.reduce((s, x) => s + (felder.some(f => f === x || f.split(/[ _,-]+/).includes(x)) ? 3 : felder.some(f => f.includes(x)) ? 2 : kurz(e.wofuer).includes(x) ? 1 : 0), 0)
    return { e, n }
  }).filter(x => !w.length || x.n).sort((a, b) => b.n - a.n).slice(0, max)
  const zeilen = treffer.map(({ e }) => {
    const mass = e.masse ? `, ${e.masse.join(' × ')} m` : e.kachelMeter ? `, Kachel ${e.kachelMeter} m` : e.art === 'himmel' ? `, Sonne ${e.sonne.hoehe}°` : ''
    const teile = e.teile?.length > 1 ? ` Teile: ${e.teile.slice(0, 6).map(t => t.name).join(', ')}${e.teile.length > 6 ? ` … (${e.teile.length}, alle in katalog.json)` : ''}.` : ''
    return `${e.id} – ${e.name} [${e.art}, ${e.gruppe}${mass}${e.dreiecke ? `, ${e.dreiecke} Dreiecke` : ''}] ${e.wofuer}${teile} → ${aufruf(e)}`
  })
  const bilder = [...new Set(treffer.map(({ e }) => `docs/bilder/repertoire/${tafel(e)}.jpg`))].filter(b => existsSync(join(root, b))).slice(0, 4)
  const modelle = !art || art === 'modell' ? modellInfos(root).filter(m => w.length && w.some(x => kurz(m.ordner.slice(m.ordner.indexOf('Modelle')) + ' ' + m.titel + ' ' + (m.notiz || '')).includes(x))).slice(0, 10).map(m => `${m.ordner.slice(m.ordner.indexOf('Assets/'))}/${m.datei} – ${m.titel} von ${m.autor}, ${m.lizenz}, ${m.dreiecke} Dreiecke (Glb.Lies)`) : []
  return { zeilen, bilder, modelle, ids: treffer.map(x => x.e.id) }
}
export function suchText(root, woerter, opt) {
  const { zeilen, bilder, modelle } = suchen(root, woerter, opt)
  return [zeilen.length ? 'Repertoire (beste Qualität, zuerst nehmen; wird beim Bau von selbst geladen):\n' + zeilen.join('\n') : '', bilder.length ? 'Ansehen (mit Read): ' + bilder.join(', ') : '', modelle.length ? 'Weitere Modelle im Projekt:\n' + modelle.join('\n') : ''].filter(Boolean).join('\n\n')
}

// ---------- Aufruf ----------
if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const ROOT = resolve(process.env.SPIELWERK_ROOT || join(HIER, '../..')), [befehl, ...rest] = process.argv.slice(2)
  const aus = (t, code = 0) => { console.log(t); process.exitCode = code }
  try {
    if (befehl === 'katalog') { const { eintraege, probleme } = await baueKatalog(ROOT); aus([`${eintraege.length} Einträge`, ...probleme].join('\n'), probleme.length ? 1 : 0) }
    else if (befehl === 'suchen') aus(suchText(ROOT, rest) || 'Nichts gefunden.')
    else if (befehl === 'modelle' && rest[0]) aus(`${schreibeNachladen(ROOT, rest[0]).length} Dateien in ${MODELLE}/nachladen.json`)
    else if (befehl === 'laden' && rest.length) {
      const alle = katalog(ROOT), melde = t => console.log(t)
      let ids = rest
      if (rest[0] === '--spiel') { const h = await sicherstellen(ROOT, join(ROOT, PROJEKT, 'Assets/Spiele', basename(rest[1] || '-')), { melde }); aus(h.join('\n') || 'Alles da.', h.length ? 1 : 0) }
      else {
        if (rest[0] === '--alle') ids = alle.map(e => e.id)
        else if (ids.some(i => !alle.some(e => e.id === i))) throw Error('Nicht im Repertoire: ' + ids.filter(i => !alle.some(e => e.id === i)).join(', '))
        const r = await laden(ROOT, alle.filter(e => ids.includes(e.id)), { melde }); aus([`${r.geladen.length} geladen, ${r.mb} MB`, ...r.fehler].join('\n'), r.fehler.length ? 1 : 0)
      }
    } else aus(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\nimport')[0].replace(/^\/\/ ?/gm, ''), 2)
  } catch (e) { aus('FEHLER: ' + e.message, 1) }
}
