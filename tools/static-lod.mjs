import { execFile } from 'node:child_process'
import { promisify } from 'node:util'
import { readFileSync, rmSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'

export async function makeLod(dir, remaining, validate, stopped) {
  const src = join(dir, 'model.glb'),
    dst = join(dir, 'low.glb')
  try {
    const buf = readFileSync(src)
    const g = JSON.parse(buf.toString('utf8', 20, 20 + buf.readUInt32LE(12)))
    if (
      g.animations?.length ||
      g.skins?.length ||
      g.extensionsUsed?.length ||
      [...(g.buffers || []), ...(g.images || [])].some((x) => x.uri !== undefined) ||
      g.meshes.some((m) => m.primitives.some((p) => p.targets || (p.mode !== undefined && p.mode !== 4)))
    )
      return false
    const tris = g.meshes
      .flatMap((m) => m.primitives)
      .reduce((n, p) => n + g.accessors[p.indices ?? p.attributes.POSITION].count / 3, 0)
    if (!(tris > 12000 && tris <= 120000) || stopped()) return false
    await promisify(execFile)(
      'blender',
      [
        '-b',
        '--factory-startup',
        '--disable-autoexec',
        '-t',
        '2',
        '--python-exit-code',
        '1',
        '-P',
        fileURLToPath(new URL('./static-lod.py', import.meta.url)),
        '--',
        src,
        dst,
      ],
      { timeout: 45000, killSignal: 'SIGKILL' },
    )
    validate(dst)
    const size = statSync(dst).size
    if (!stopped() && size < buf.length && size + buf.length + 4096 <= remaining) return true
  } catch {
    /* Blender is optional. Keep the original on any failure. */
  }
  rmSync(dst, { force: true })
  return false
}
