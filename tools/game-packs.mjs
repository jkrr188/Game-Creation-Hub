import { createHash } from 'node:crypto'
import { readFileSync, writeFileSync, readdirSync, statSync } from 'node:fs'
import { join, basename } from 'node:path'
import { inventory } from './inventory.mjs'

export async function publishPacks(out, outputs) {
  const files = {}
  const names = {
    'moto.js': 'MX · Flow Whip & Trackbuilding',
    'trail.js': 'Downhill',
    'rally/index.js':'Pass 17 · Rallye',
    'foot/index.js': 'Straßenkampf & Survival',
    'huepf/index.js': 'Plattformer',
    'physics.js': 'Rapier · Physik',
  }
  for (const [path, meta] of Object.entries(outputs)) {
    const key = meta.entryPoint?.includes('rapier3d-compat')
      ? 'physics.js'
      : Object.keys(names).find((k) => k !== 'physics.js' && meta.entryPoint === 'src/kit/' + k)
    if (key)
      files[basename(path)] = {
        name: names[key],
        bytes: meta.bytes,
        license: key === 'physics.js' ? 'Rapier · Apache-2.0' : 'Spielwerk',
      }
  }
  for (const game of readdirSync('games')) {
    if (!statSync(join('games', game)).isDirectory()) continue
    for (const item of await inventory(join('games', game))) {
      const dir = join('games', game, 'assets', item.folder)
      for (const file of readdirSync(dir)) {
        if (!/\.(glb|jpg|webp|png|hdr|exr)$/i.test(file)) continue
        const path = join(dir, file)
        if (!statSync(path).isFile()) continue
        const data = readFileSync(path)
        files[path.replaceAll('\\', '/')] = {
          name: game + ' · ' + item.name,
          bytes: data.length,
          license: item.license + ' · ' + (item.author || item.source),
          version: createHash('sha256').update(data).digest('hex'),
        }
      }
    }
  }
  writeFileSync(join(out, 'packs.json'), JSON.stringify(files))
  writeFileSync(
    join(out, 'packs-sw.js'),
    'const files=' + JSON.stringify(files) + '\n' + readFileSync('src/hub/packs-sw.js', 'utf8'),
  )
}
