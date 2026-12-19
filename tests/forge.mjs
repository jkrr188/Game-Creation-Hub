import { mkdtempSync, mkdirSync, readFileSync, writeFileSync, rmSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { tmpdir } from 'node:os'
import { setTimeout as sleep } from 'node:timers/promises'
import assert from 'node:assert/strict'
import { createForge, edit } from '../tools/forge.mjs'
const root = mkdtempSync(join(tmpdir(), 'forge-'))
const id = 'test', dir = join(root, 'games', id), file = join(dir, 'game.js')
const source = 'export default { engine: 2600 }'
mkdirSync(dir, { recursive: true }); writeFileSync(file, source)
let ok = true
const forge = createForge({ root, state: root, claude: resolve('tests/fixtures/forge.mjs'), settings: () => ({}), build: async () => ({ ok, err: 'Test' }) })
async function until(test) {
  for (let i = 0; i < 250; i++) {
    const s = forge.status(id)
    if (test(s)) return s
    await sleep(20)
  }
  throw Error('Zeitlimit ' + JSON.stringify(forge.status(id)))
}
try {
  assert.throws(() => edit('AA', [{ find: 'A', put: 'x' }]))
  assert.throws(() => forge.status('../'))
  forge.start({ id, prompt: 'WAIT' })
  const partial = await until(s => s.done === 1 && s.active)
  assert.equal(readFileSync(file, 'utf8'), source)
  forge.stop(id)
  await until(s => !s.active)
  forge.start({ id, prompt: 'BROKEN' })
  assert.equal((await until(s => !s.active)).done, 1)
  forge.start({ id, prompt: 'Test' })
  const finished = await until(s => !s.active)
  assert.equal(finished.done, 2)
  assert.equal(finished.versions[0].parent, partial.versions[0].key)
  const data = { id, current: finished.current, key: finished.versions[0].key }
  ok = false
  await assert.rejects(forge.apply(data))
  assert.equal(readFileSync(file, 'utf8'), source)
  ok = true
  await forge.apply(data)
  assert.match(readFileSync(file, 'utf8'), /3900/)
  await assert.rejects(forge.apply(data))
  await forge.apply({ id, current: data.key, key: data.current })
  assert.equal(readFileSync(file, 'utf8'), source)
  console.log('Live Forge · isoliert, abgebrochen, geprüft, gewechselt und wiederhergestellt')
} finally { rmSync(root, { force: true, recursive: true }) }
