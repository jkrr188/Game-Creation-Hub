import assert from 'node:assert/strict'
import { frameBudget } from '../src/kit/frame-budget.js'
import { detailRange, tussock } from '../src/kit/alpine.js'
import { normalize } from '../tools/quality.mjs'
const tick = frameBudget()
for (let i = 0; i < 3; i++) assert.equal(tick(55, 100), 1)
assert.ok(tick(55, 100) < 1)
for (let i = 0; i < 30; i++) tick(40, 100)
assert.equal(tick(40, 100), 0.72)
for (let i = 0; i < 140; i++) tick(110, 100)
assert.equal(tick(110, 100), 1)
assert.equal(tick(40, 'auto'), 1)
assert.equal(detailRange('low'), 0)
assert.ok(detailRange('high') < detailRange('ultra'))
const shape = tussock()
assert.equal(shape.attributes.position.count, shape.attributes.color.count)
assert.ok(shape.attributes.normal.array.every(Number.isFinite))
assert.equal(normalize().assetsMB, 15360)
assert.equal(normalize({ assetsMB: 0 }).assetsMB, 0)
assert.equal(normalize({ blender: true, attribution: true }).blender, true)
console.log('Alpine checks passed')
