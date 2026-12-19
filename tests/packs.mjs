import assert from 'node:assert/strict'
import { mkdtemp, mkdir, writeFile, rm } from 'node:fs/promises'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { inventory } from '../tools/inventory.mjs'
import { summarize } from '../src/hub/benchmark.js'

assert(summarize([16, 16, 16], 60).ok)
assert(!summarize([16, 16, 16, 38], 60).ok)
assert.equal(summarize([10, 10, 10], 120).fps, 100)
const game = await mkdtemp(join(tmpdir(), 'spielwerk-packs-'))
try {
  assert.deepEqual(await inventory(game), [])
  for (const id of ['one', 'two', '.laden-temp']) {
    const dir = join(game, 'assets', id)
    await mkdir(join(dir, 'maps'), { recursive: true })
    await writeFile(join(dir, 'herkunft.json'), JSON.stringify({ source: 'test', id, name: id, license: 'CC0' }))
    await writeFile(join(dir, 'maps', 'image'), Buffer.alloc(id === 'two' ? 100 : 20))
  }
  const items = await inventory(game)
  assert.deepEqual(items.map(i => i.id), ['two', 'one'])
  assert.equal(items[0].bytes - items[1].bytes, 80)
  console.log('Inventar, Größenberechnung und Bildzeitvergleich OK')
} finally { await rm(game, { recursive: true, force: true }) }
