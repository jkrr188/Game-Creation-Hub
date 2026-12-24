// CC0-Modelle, Materialien und Himmel von Poly Haven suchen und in ein Unity-Spiel laden (mit Herkunft und CREDITS-Zeile).
import { createHash } from 'node:crypto'
import { existsSync, mkdirSync, readFileSync, writeFileSync, appendFileSync, rmSync } from 'node:fs'
import { join } from 'node:path'
const API = process.env.SPIELWERK_POLYHAVEN || 'https://api.polyhaven.com', DL = process.env.SPIELWERK_POLYHAVEN || 'https://dl.polyhaven.org'
const UA = { 'user-agent': 'asset-fetch/1.0' }, MAX = 150e6
const ART = { modell: 'models', material: 'textures', himmel: 'hdris' }, TYP = { 0: 'himmel', 1: 'material', 2: 'modell' }
const json = async p => { const r = await fetch(API + p, { headers: UA, signal: AbortSignal.timeout(30000) }); if (!r.ok) throw Error(r.status === 404 ? 'Das gibt es bei Poly Haven nicht.' : 'Poly Haven antwortet mit ' + r.status); return r.json() }

export async function suchen(art, wort) {
  if (!ART[art]) throw Error('Was suchen? modell, material oder himmel')
  const w = wort.toLowerCase().split(/\s+/).filter(Boolean)
  if (!w.length) throw Error('Suchwort fehlt (englisch)')
  const treffer = Object.entries(await json('/assets?type=' + ART[art])).map(([id, a]) => {
    const t = [id, a.name, ...(a.tags || []), ...(a.categories || [])].join(' ').toLowerCase()
    return { id, a, n: w.filter(x => t.includes(x)).length }
  }).filter(x => x.n).sort((x, y) => y.n - x.n || (y.a.download_count || 0) - (x.a.download_count || 0)).slice(0, 25)
  return treffer.map(({ id, a }) => `${id} – ${a.name}${a.polycount ? `, ${a.polycount} Dreiecke` : ''}${a.dimensions ? `, ${a.dimensions.map(d => (d / 1000).toFixed(2)).join(' × ')} m` : ''} (${(a.tags || []).slice(0, 5).join(', ')})`).join('\n') || 'Nichts gefunden. Anderes englisches Wort versuchen.'
}

async function lade(d, ziel) {
  if (existsSync(ziel)) return
  if (!String(d?.url).startsWith(DL + '/')) throw Error('Unerwartete Adresse')
  if (d.size > MAX) throw Error('Datei zu groß, kleinere Stufe nehmen')
  const r = await fetch(d.url, { headers: UA, signal: AbortSignal.timeout(180000) }); if (!r.ok) throw Error('Download ging nicht: ' + r.status)
  const b = Buffer.from(await r.arrayBuffer())
  if (d.md5 && createHash('md5').update(b).digest('hex') !== d.md5) throw Error('Prüfsumme falsch')
  writeFileSync(ziel, b)
}
export async function holen(root, id, spiel, stufe) {
  if (!/^[A-Za-z0-9_-]{2,80}$/.test(id || '')) throw Error('Kennung aus „suchen“ angeben')
  if (!/^[124]k$/.test(stufe)) throw Error('Stufe ist 1k, 2k oder 4k')
  const [info, f] = [await json('/info/' + id), await json('/files/' + id)], art = TYP[info.type]
  const o = join(spiel.ordner, 'CC0', id), neu = !existsSync(o), da = []
  mkdirSync(o, { recursive: true })
  try {
    if (art === 'himmel') { const h = f.hdri?.[stufe]?.hdr; if (!h) throw Error('Diese Stufe gibt es nicht'); await lade(h, join(o, id + '.hdr')); da.push(id + '.hdr') }
    else {
      if (art === 'modell') { const m = f.fbx?.[stufe]?.fbx; if (!m) throw Error('Kein FBX in dieser Stufe'); await lade(m, join(o, id + '.fbx')); da.push(id + '.fbx') }
      // Namen wie sie HubSzenenBau.Material(name, ordner) erwartet
      for (const [k, n] of [['Diffuse', 'color'], ['nor_gl', 'normal'], ['Rough', 'rough'], ['AO', 'ao'], ['Metal', 'metal']]) { const k2 = f[k]?.[stufe]?.jpg; if (k2) { await lade(k2, join(o, `${id}_${n}.jpg`)); da.push(`${id}_${n}.jpg`) } }
      if (!da.length) throw Error('In dieser Stufe ist nichts da')
    }
  } catch (e) { if (neu) rmSync(o, { recursive: true, force: true }); throw e }
  const autoren = Object.keys(info.authors || {})
  writeFileSync(join(o, 'herkunft.json'), JSON.stringify({ id, name: info.name, quelle: 'Poly Haven', autoren, lizenz: 'CC0', url: `https://polyhaven.com/a/${id}`, stufe }, null, 1) + '\n')
  const cr = join(root, 'CREDITS.md'), zeile = `- ${info.name} (${autoren.join(', ')}), CC0, https://polyhaven.com/a/${id} → ${spiel.rel}/CC0/${id}`
  if (existsSync(cr) && !readFileSync(cr, 'utf8').includes(`${spiel.rel}/CC0/${id}`)) appendFileSync(cr, zeile + '\n')
  return `${spiel.rel}/CC0/${id}/: ${da.join(', ')}${info.dimensions ? `\nGröße ${info.dimensions.map(d => (d / 1000).toFixed(2)).join(' × ')} m` : ''}`
}
