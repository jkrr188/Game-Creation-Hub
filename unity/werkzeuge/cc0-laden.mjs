// Lädt die CC0-Dateien für die Häuserkampf-Straße von Poly Haven und ambientCG nach unity/…/Assets/Spiele/haeuserkampf/CC0/.
//   node unity/werkzeuge/cc0-laden.mjs            lädt nur, was fehlt, und schreibt herkunft.json
// Texturen: <id>_farbe/_normal/_arm.jpg (arm = Schatten, Rauheit, Metall). Modelle: FBX + dieselben drei Karten.
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'

const ZIEL = fileURLToPath(new URL('../../unity/GameCreationHub/Assets/Spiele/haeuserkampf/CC0/', import.meta.url))
const TEXTUREN = { asphalt_02: '2k', cobblestone_05: '2k', plastered_wall_03: '2k', painted_plaster_wall: '2k', broken_brick_wall: '2k', concrete_debris: '1k', damaged_plaster: '2k' }
const MODELLE = { concrete_road_barrier: '1k', concrete_road_barrier_02: '1k', metal_trash_can: '1k', water_manhole_cover: '1k', old_tyre: '1k', utility_box_01: '1k', utility_box_02: '1k', trashbag: '1k', barrel_03: '1k', wooden_military_crate: '1k', covered_car: '1k' }
const HIMMEL = { belfast_sunset_puresky: '4k' }
const DECALS = ['AsphaltDamage001']

const UA = { 'user-agent': 'asset-fetch/1.0' }
const json = async (u) => { const r = await fetch(u, { headers: UA }); if (!r.ok) throw new Error(`${r.status} ${u}`); return r.json() }
async function lade(d, ziel) {
  if (existsSync(ziel)) return
  if (!/^https:\/\/dl\.polyhaven\.org\//.test(d.url)) throw new Error('Unerwartete Adresse: ' + d.url)
  const r = await fetch(d.url, { headers: UA }); if (!r.ok) throw new Error(`${r.status} ${d.url}`)
  const b = Buffer.from(await r.arrayBuffer())
  if (d.md5 && createHash('md5').update(b).digest('hex') !== d.md5) throw new Error('Prüfsumme falsch: ' + d.url)
  writeFileSync(ziel, b)
}
const herkunft = []
async function polyhaven(art, liste, tun) {
  const alle = await json(`https://api.polyhaven.com/assets?type=${art}`)
  for (const [id, stufe] of Object.entries(liste)) {
    const f = await json(`https://api.polyhaven.com/files/${id}`), o = join(ZIEL, id); mkdirSync(o, { recursive: true })
    await tun(id, stufe, f, o)
    herkunft.push({ id, name: alle[id].name, quelle: 'Poly Haven', autoren: Object.keys(alle[id].authors), lizenz: 'CC0', url: `https://polyhaven.com/a/${id}`, stufe })
  }
}
const karten = async (id, s, f, o) => {
  for (const [k, n] of [['Diffuse', 'farbe'], ['nor_gl', 'normal'], ['arm', 'arm']]) if (f[k]?.[s]?.jpg) await lade(f[k][s].jpg, join(o, `${id}_${n}.jpg`)); else console.log('fehlt:', id, k)
  if (f.opacity?.[s]) await lade(f.opacity[s].png ?? f.opacity[s].jpg, join(o, `${id}_deckkraft.png`))
}
await polyhaven('textures', TEXTUREN, karten)
await polyhaven('models', MODELLE, async (id, s, f, o) => { await lade(f.fbx[s].fbx, join(o, id + '.fbx')); await karten(id, s, f, o) })
await polyhaven('hdris', HIMMEL, async (id, s, f, o) => lade(f.hdri[s].hdr, join(o, id + '.hdr')))
for (const id of DECALS) {
  const o = join(ZIEL, id)
  if (!existsSync(o)) {
    const t = mkdtempSync(join(tmpdir(), 'acg-'))
    try {
      const r = await fetch(`https://ambientcg.com/get?file=${id}_1K-PNG.zip`, { headers: UA }); if (!r.ok) throw new Error(`${r.status} ${id}`)
      writeFileSync(join(t, 'a.zip'), Buffer.from(await r.arrayBuffer())); execFileSync('unzip', ['-q', '-j', join(t, 'a.zip'), '*.png', '-d', join(t, 'aus')])
      mkdirSync(o, { recursive: true })
      for (const n of readdirSync(join(t, 'aus'))) { const m = /_(Color|NormalGL|Opacity|Roughness)\.png$/.exec(n); if (m) writeFileSync(join(o, `${id}_${m[1]}.png`), readFileSync(join(t, 'aus', n))) }
    } finally { rmSync(t, { recursive: true, force: true }) }
  }
  herkunft.push({ id, name: id, quelle: 'ambientCG', autoren: ['Lennart Demes'], lizenz: 'CC0', url: `https://ambientcg.com/a/${id}`, stufe: '1k' })
}
writeFileSync(join(ZIEL, 'herkunft.json'), JSON.stringify(herkunft, null, 1) + '\n')
console.log(`${herkunft.length} Einträge in ${ZIEL}`)
