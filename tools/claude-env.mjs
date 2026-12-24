// Umgebung, mit der der Hub Claude startet.
import { dirname, delimiter, basename } from 'node:path'

// Node direkt statt über /snap/bin/node: Der Hub läuft unter Ubuntu selbst als Snap-Node. Ruft Claude darin wieder den Snap-Starter auf,
// trennt dessen AppArmor-Profil die geerbte Ausgabedatei ab, und Claude sieht von „node tools/…“ keine Zeile (auch keine Compilerfehler).
export function mitNode(env, node = process.execPath) {
  if (!/^node(\.exe)?$/.test(basename(node))) return { ...env }
  const ordner = dirname(node), teile = String(env.PATH || '').split(delimiter).filter(p => p && p !== ordner)
  return { ...env, PATH: [ordner, ...teile].join(delimiter) }
}
