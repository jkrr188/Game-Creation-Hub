import assert from 'node:assert/strict'
import { worlds, makeWorld } from '../src/hub/worlds.js'

let count = 0
for (const id of Object.keys(worlds)) for (const variant of [0, 1, 2]) {
  for (const compact of [false, true]) for (let seed = 1; seed <= 50; seed++) {
    const config = { variant, seed, compact }
    const plan = makeWorld(id, config)
    assert.deepEqual(plan, makeWorld(id, config))
    const { changes: c } = plan
    if (c.level) {
      const tiles = c.level.teile.filter(t => t.size || t.r)
      assert.deepEqual(tiles.at(-1).pos, c.level.ziel)
      assert.equal(c.level.teile.filter(t => t.typ === 'stern').length, compact ? 6 : 10)
      for (let i = 1; i < tiles.length; i++) {
        const [x, y, z] = tiles[i].pos, [a, b, d] = tiles[i - 1].pos
        assert(Math.hypot(x - a, z - d) < 6.4 && y - b <= 0.5)
      }
    }
    if (c['world.props']) {
      const seen = new Set()
      for (const { pos: [x, z] } of c['world.props']) {
        assert(Math.abs(x) >= 10 && Math.max(Math.abs(x), Math.abs(z)) <= c['world.size'] / 2 - 6)
        assert(!seen.has(x + ',' + z))
        seen.add(x + ',' + z)
      }
    }
    if (c['world.viertel']) assert(c['world.viertel'].maxBegehbar >= 3)
    if (c['track.segments']) {
      const turns = c['track.segments'].filter(s => s[0] !== 'S')
      assert.equal(turns.reduce((sum, s) => sum + s[1], 0), 360)
      assert.equal(new Set(turns.map(s => s[0])).size, 1)
    }
    count++
  }
}
for (const seed of [0, 51, '3', 1.5]) assert.throws(() => makeWorld('sternensprung', { seed, variant: 0, compact: true }))
console.log(count, 'deterministische Weltpläne geprüft')
