import { makeWorld } from '../src/hub/worlds.js'
import { readFileSync, writeFileSync, mkdirSync, rmSync, readdirSync, existsSync } from 'node:fs'
import { join } from 'node:path'
import { plan } from '../src/hub/blueprints.js'

export const validId = id => typeof id === 'string' && /^[a-z0-9][a-z0-9-]{0,63}$/.test(id)

export function createProject(root, data) {
  const { title, idea, choice } = data || {}
  if (typeof title !== 'string' || !title.trim() || title.length > 56 ||
      typeof idea !== 'string' || idea.length > 2000 || typeof choice !== 'string')
    throw Error('Bitte Titel und Idee prüfen.')
  const base = plan(idea, choice)
  if (!base) throw Error('Bitte einen Baukasten wählen.')
  if (data.world != null) {
    const { variant, seed, compact } = data.world
    const built = makeWorld(base.id, { variant, seed, compact })
    base.world = { variant, seed, compact, name: built.name }
    base.labels.push(built.name + ' · Seed ' + seed)
    base.changes = { ...built.changes, ...base.changes }
  }
  const slug = 'studio-' + (title.normalize('NFKD').replace(/\p{M}/gu, '').toLowerCase()
    .replace(/ß/g, 'ss').replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 52) || 'spiel')
  const dir = join(root, 'games', slug)
  const source = readFileSync(join(root, 'games', base.id, 'game.js'), 'utf8').replaceAll("'assets/", "'games/" + base.id + '/assets/')
  if (!/^export default /m.test(source)) throw Error('Vorlage nicht kompatibel.')
  // Eigene Kopie der Spiellogik, gemeinsame Engine und Materialien. Kein Prompt im Quellcode.
  const lines = [source.replace(/^export default /m, 'const studioGame = '),
    'studioGame.title = ' + JSON.stringify(title.trim())]
  if (base.changes['world.zeit'] === 'nacht') lines.push("studioGame.pitch = studioGame.pitch.replace('am Abend', 'bei Nacht')")
  for (const [key, value] of Object.entries(base.changes)) lines.push('studioGame.' + key + ' = ' + JSON.stringify(value))
  if (base.world && base.id === 'sternensprung') lines.push('studioGame.on.start = g => g.toast(studioGame.pitch, 2600)')
  lines.push('export default studioGame', '')
  try { mkdirSync(dir) } catch (e) {
    if (e.code === 'EEXIST') throw Error('Titel schon vergeben. Wähle einen anderen Namen.')
    throw e
  }
  try {
    writeFileSync(join(dir, 'game.js'), lines.join('\n'))
    writeFileSync(join(dir, 'studio.json'), JSON.stringify({ version: 1, title: title.trim(), ...base }, null, 2) + '\n')
  } catch (e) { rmSync(dir, { recursive: true, force: true }); throw e }
  return slug
}

export function projectRegistry(root) {
  const rows = []
  for (const id of readdirSync(join(root, 'games')).sort()) {
    if (!validId(id)) continue
    const manifest = join(root, 'games', id, 'studio.json')
    if (!existsSync(manifest)) continue
    const { title } = JSON.parse(readFileSync(manifest, 'utf8'))
    rows.push(`'${id}': { title: ${JSON.stringify(title)}, load: () => import('./games/${id}/game.js') }`)
  }
  return 'export default {' + rows.join(',') + '}'
}
