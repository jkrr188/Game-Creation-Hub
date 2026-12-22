import assert from 'node:assert/strict'
import { mkdtempSync, cpSync, symlinkSync, readFileSync, readdirSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { build } from 'esbuild'
import { createProject, projectRegistry, umschreiben } from '../tools/studio.mjs'
import { available, combine, context } from '../src/hub/modules.js'
import { plan } from '../src/hub/blueprints.js'

const root = mkdtempSync(join(tmpdir(), 'spielwerk-studio-'))
symlinkSync(join(process.cwd(), 'src'), join(root, 'src')) // Kopien importieren das echte Kit
try {
  assert.equal(plan('Kartenspiel'), null)
  assert.equal(plan('Shooter', 'sternensprung').id, 'sternensprung')
  assert.deepEqual(plan('Motocross 2 Runden mit 3 Gegnern').changes, { 'race.laps': 2, 'race.opponents': 3 })
  assert.equal(plan('Drift mit Turbo, 350 PS', 'schrott-derby').changes['player.car.engine'], 3500)
  assert.equal(plan('Plattformer 3,5 m hoch').changes['player.jumpHeight'], 3.5)
  assert.deepEqual(plan('Shooter mit 999 HP').changes, {})
  const cases = [
    ['nachtflut', 'Zombie Survival Insel mit 6 Zombies', 'rules.count', 6],
    ['haeuserkampf', 'Schwerer Shooter bei Nacht', 'world.zeit', 'nacht'],
    ['sternensprung', 'Plattformer mit Mondgravitation', 'player.gravity', 13],
    ['schrott-derby','Derby mit Turbo','player.car.engine',4200],
    ['rallye', 'Drift mit Turbo', 'route.grip', 2], ['downhill','Downhill Profi','route.max',29], ['strassenrausch','Arcade Shooter bei Nacht','world.zeit','nacht'],
    ['dreckflug-mx', 'Kurzes Solo-Motocross', 'race.opponents', 0],
  ]
  for (const [id] of cases) cpSync(join('games', id), join(root, 'games', id), { recursive: true, filter: f => !/[\\/]assets$/.test(f) })
  const quelle = id => readdirSync(join(root, 'games', id), { recursive: true }).map(String).filter(f => f.endsWith('.js')).sort()
  assert.equal(umschreiben("import a from '../../haeuserkampf/orte.js'; url: 'assets/x.jpg'", 'strassenrausch', 'studio-a'), "import a from '../../studio-a/orte.js'; url: 'games/strassenrausch/assets/x.jpg'")
  for (const [id, idea, key, value] of cases) {
    const data = { title: id + ' "Ü" / ../', choice: '', idea }
    const slug = createProject(root, data)
    assert.equal(slug, 'studio-' + id + '-u')
    assert.throws(() => createProject(root, data), /vergeben/)
    assert.throws(() => createProject(root, { ...data, choice: '../' }), /Baukasten/)
    assert.ok(projectRegistry(root).includes('games/' + slug + '/game.js'))
    const contents = readFileSync(join(root, 'games', slug, 'game.js'), 'utf8')
    // Alles, was zum Spiel gehört, liegt im eigenen Ordner; kein Import zeigt mehr auf ein anderes Spiel
    for (const f of quelle(id)) assert.ok(quelle(slug).includes(f), `${slug}: ${f} fehlt`)
    for (const f of quelle(slug)) for (const m of readFileSync(join(root, 'games', slug, f), 'utf8').matchAll(/from\s*['"](?:\.\.\/)+([a-z0-9-]+)\//g))
      assert.ok(m[1] === slug || m[1] === 'src' || quelle(slug).some(x => x.startsWith(m[1] + '/')), `${slug}/${f} importiert aus ${m[1]}`)
    const result = await build({ stdin: { contents, resolveDir: join(root, 'games', slug) },
      bundle: true, write: false, format: 'esm', plugins: [{ name: 'stub', setup(b) {
        b.onResolve({ filter: /runtime\.js$/ }, () => ({ path: 'kit', namespace: 'stub' }))
        b.onLoad({ filter: /.*/, namespace: 'stub' }, () => ({ contents: 'export const defineGame = s => s' }))
      } }] })
    const game = (await import('data:text/javascript;base64,' + Buffer.from(result.outputFiles[0].text).toString('base64'))).default
    const runtime = game.runtime || 'car'
    const list = available(runtime, game.tune)
    assert.equal(list.length, runtime==='trail'?2:8, 'Kompatible Bausteine für ' + id)
    if (runtime === 'car') {
      assert.deepEqual(combine([list[0], list[2]]).conflicts, ['player.car.grip'])
      assert.equal(combine([list[0], list[1]]).values['player.car.engine'], 4200)
      const editor = { runtime, game, rows: [{ key: 'player.car.engine', def: 4200 }] }
      assert.equal(context(slug, editor), '')
      globalThis.localStorage = { getItem: key => key === 'spielwerk-dna:' + slug ? '{"goal":"Testziel"}' : null }
      assert.equal(JSON.parse(context(slug, editor)).goal, 'Testziel')
      assert.equal(context('other', editor), '')
      delete globalThis.localStorage
    }
    const other = createProject(root, { ...data, title: 'world-' + id, world: { variant: 2, compact: true, seed: 27 } })
    const worldSource = readFileSync(join(root, 'games', other, 'game.js'), 'utf8')
    assert(worldSource.includes('studioGame.world.seed = 27'))
    assert(!worldSource.includes(data.idea))
    const manifest = JSON.parse(readFileSync(join(root, 'games', other, 'studio.json')))
    assert.equal(manifest.world.variant, 2)
    assert.equal(manifest.world.compact, true)
    assert.equal(game.title, data.title)
    assert.equal(key.split('.').reduce((o, k) => o[k], game), value)
  }
  console.log('Studio: Projektvorlagen, Registrierung, Werte und Namensschutz OK')
} finally { rmSync(root, { recursive: true, force: true }) }
