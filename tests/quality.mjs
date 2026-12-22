import assert from 'node:assert/strict'
import { Mesh, PlaneGeometry } from 'three/webgpu'
import { simplifyVisuals } from '../src/kit/mesh-budget.js'
import { normalize, decision, provision, briefText } from '../tools/quality.mjs'
import { mkdtempSync, mkdirSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
const q = normalize({ auto: true, assetsMB: 1, refs: ['../no'], target: 70, budget: 1000 })
assert.deepEqual(q.refs, [])
assert.match(briefText(process.cwd(), 'rallye', 'Whip', q, []), /whipRate/)
const test = { results: [{ ok: true }], q, round: 1, spent: 100, usage: true, visual: false }
assert.equal(decision(test).reason, '')
assert.match(decision({ ...test, visual: true }).reason, /Qualitätsziel/)
assert.match(decision({ ...test, spent: 1000 }).reason, /Tokenbudget/)
assert.equal(
  decision({ ...test, visual: true, results: [...Array(5).fill({ ok: true }), { required: true, ok: false }] }).reason,
  '',
)
const root = mkdtempSync(join(tmpdir(), 'sw-q-'))
try {
  mkdirSync(join(root, 'games', 'rallye'), { recursive: true })
  const assets = {
    gameDir: () => true,
    search: async () => ({
      results: [
        { name: 'excavator', lic: 'by' },
        { name: 'excavator', lic: 'cc0', size: 2000000 },
        { name: 'excavator', lic: 'cc0', size: 300 },
      ],
    }),
    importAsset: async (item, cb, limits) => {
      assert.equal(item.size, 300)
      assert.equal(limits.remaining, 1048576)
      return { name: item.name, bytes: 300, path: 'test.glb', license: 'CC0' }
    },
  }
  const options = {
    root,
    assets,
    q,
    text: 'Baue ein Bagger Modell',
    project: 'rallye',
    notify: () => {},
    stopped: () => false,
  }
  assert.equal((await provision(options)).length, 1)
  assert.deepEqual(await provision({ ...options, text: 'Bagger Modell offline' }), [])
} finally {
  rmSync(root, { recursive: true, force: true })
}
const original = new PlaneGeometry(4, 4, 120, 120),
  mesh = new Mesh(original)
await simplifyVisuals(mesh, 'high')
assert.equal(mesh.geometry, original)
await simplifyVisuals(mesh, 'low')
assert.ok(mesh.geometry.index.count < original.index.count)
console.log('Quality checks passed')

// Stil Retro im Ego-Shooter (src/kit/ps1.js): Licht je Tageszeit, Trennung der Flächen, Regler, Pixelschrift
{
  const { PS1_ZEIT, PS1_NEBEL, ps1Art, ps1Zeit } = await import('../src/kit/ps1.js')
  const { toPrefs, GFX_DEF } = await import('../src/hub/gfx.js')
  const { ZEITEN } = await import('../src/kit/foot/data.js')
  assert.deepEqual(Object.keys(PS1_ZEIT).sort(), Object.keys(ZEITEN).sort(), 'jede Tageszeit hat ein Retro-Licht')
  assert.ok(PS1_NEBEL[0] > 40, 'Nebel beginnt hinter der Kampfentfernung')
  assert.equal(ps1Zeit({ ps1: { zeit: 'nacht' } }, 'realistic'), null, 'andere Stile bleiben unberührt')
  assert.equal(ps1Zeit({}, 'retro'), null, 'andere Laufzeiten behalten ihr Retro')
  assert.equal(ps1Zeit({ ps1: {} }, 'retro'), PS1_ZEIT.abend, 'ohne Tageszeit: Abend')
  assert.deepEqual(
    [ps1Art('ground', 'asphalt'), ps1Art('ground', 'gehweg'), ps1Art('wall', 'putz_creme'), ps1Art('crate', 'sandsack')],
    ['boden', 'gehweg', 'wand', 'deckung'],
  )
  assert.equal(toPrefs(GFX_DEF).wackeln, 1)
  assert.equal(toPrefs({ ...GFX_DEF, wackeln: 0, pixel: 'grob' }).wackeln, 0)
  const { PIXELSCHRIFT } = await import('../src/kit/pixelschrift.js')
  assert.equal(Buffer.from(PIXELSCHRIFT.split(',')[1], 'base64').subarray(0, 4).toString(), 'wOF2')
  console.log('OK   Retro im Ego-Shooter: Licht, Flächen, Regler, Schrift')
}
