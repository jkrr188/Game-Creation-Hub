import { lstat, readFile, readdir } from 'node:fs/promises'
import { join } from 'node:path'

async function bytes(dir) {
  let total = 0
  for (const e of await readdir(dir, { withFileTypes: true })) {
    const file = join(dir, e.name)
    if (e.isFile()) total += (await lstat(file)).size
    else if (e.isDirectory()) total += await bytes(file)
  }
  return total
}

// Nur abgeschlossene Downloads aus dem eigenen Projekt auflisten.
export async function inventory(gameDir) {
  const items = []
  if (!gameDir) return items
  const root = join(gameDir, 'assets')
  if (!(await lstat(gameDir)).isDirectory() || !(await lstat(root).catch(() => null))?.isDirectory()) return items
  for (const entry of await readdir(root, { withFileTypes: true })) {
    if (!entry.isDirectory() || entry.name.startsWith('.')) continue
    const folder = join(root, entry.name), file = join(folder, 'herkunft.json')
    try {
      const stat = await lstat(file)
      if (!stat.isFile() || stat.size > 256000) continue
      const { name, author, license, source, id, kind } = JSON.parse(await readFile(file, 'utf8'))
      if (![name, source, id, license].every(s => typeof s === 'string')) continue
      items.push({ name, author, license, source, id, kind, folder: entry.name, bytes: await bytes(folder) })
    } catch { /* Veraltete oder gerade ersetzte Einträge überspringen. */ }
  }
  return items.sort((a, b) => b.bytes - a.bytes)
}
