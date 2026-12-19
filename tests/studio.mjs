import assert from 'node:assert/strict'
import { mkdtempSync, mkdirSync, copyFileSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { build } from 'esbuild'
import { createProject, projectRegistry } from '../tools/studio.mjs'
import { plan } from '../src/hub/blueprints.js'

const root = mkdtempSync(join(tmpdir(), 'spielwerk-studio-'))
try {
  assert.equal(plan('Kartenspiel'), null)
  assert.equal(plan('Shooter', 'sternensprung').id, 'sternensprung')
  assert.deepEqual(plan('Motocross 2 Runden mit 3 Gegnern').changes, { 'race.laps': 2, 'race.opponents': 3 })
  assert.equal(plan('Drift mit Turbo, 350 PS').changes['player.car.engine'], 3500)
  assert.equal(plan('Plattformer 3,5 m hoch').changes['player.jumpHeight'], 3.5)
  assert.deepEqual(plan('Shooter mit 999 HP').changes, {})
  const cases = [
    ['haeuserkampf', 'Schwerer Shooter bei Nacht', 'world.zeit', 'nacht'],
    ['sternensprung', 'Plattformer mit Mondgravitation', 'player.gravity', 13],
    ['schrott-derby', 'Drift mit Turbo', 'player.car.engine', 4200],
    ['dreckflug-mx', 'Kurzes Solo-Motocross', 'race.opponents', 0],
  ]
  for (const [id, idea, key, value] of cases) {
    const dir = join(root, 'games', id)
    mkdirSync(dir, { recursive: true })
    copyFileSync(join('games', id, 'game.js'), join(dir, 'game.js'))
    const data = { title: id + ' "Ü" / ../', choice: '', idea }
    const slug = createProject(root, data)
    assert.equal(slug, 'studio-' + id + '-u')
    assert.throws(() => createProject(root, data), /vergeben/)
    assert.throws(() => createProject(root, { ...data, choice: '../' }), /Baukasten/)
    assert.ok(projectRegistry(root).includes('games/' + slug + '/game.js'))
    const contents = readFileSync(join(root, 'games', slug, 'game.js'), 'utf8')
    const result = await build({ stdin: { contents, resolveDir: join(process.cwd(), 'games', id) },
      bundle: true, write: false, format: 'esm', plugins: [{ name: 'stub', setup(b) {
        b.onResolve({ filter: /runtime\.js$/ }, () => ({ path: 'kit', namespace: 'stub' }))
        b.onLoad({ filter: /.*/, namespace: 'stub' }, () => ({ contents: 'export const defineGame = s => s' }))
      } }] })
    const game = (await import('data:text/javascript;base64,' + Buffer.from(result.outputFiles[0].text).toString('base64'))).default
    assert.equal(game.title, data.title)
    assert.equal(key.split('.').reduce((o, k) => o[k], game), value)
  }
  console.log('Studio: alle vier Projekte, Registrierung, Werte und Namensschutz OK')
} finally { rmSync(root, { recursive: true, force: true }) }
