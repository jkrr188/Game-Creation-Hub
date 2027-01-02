// Zwischenbilder im Chat: Was Claude und seine Helfer unterwegs an Bildern machen (hub.mjs modell, bilder und fotos), sieht Joni sofort.
// Liest dieselben Ereignisse wie claude-activity.mjs. Kopien in .spielwerk/chatbilder/, weil der nächste Lauf die Bilder überschreibt.
import { copyFileSync, mkdirSync, readdirSync, rmSync, existsSync } from 'node:fs'
import { join } from 'node:path'
import { randomBytes } from 'node:crypto'

const PFAD = /^\.spielwerk\/unity\/(modell\/[a-z0-9-]+\/[a-z0-9]+|(?:fotos|bilder)\/[a-z0-9-]+)\/([\w-]+)\.(jpg|png)$/gm
const PAUSE = 20000, BEHALTEN = 300
export const BILDNAME = /^[0-9a-z]{6,24}\.(jpg|png)$/

// zeige({ text, bilder:[Dateiname in dir] }) wird je Zwischenstand aufgerufen
export function createChatbilder({ root, dir, zeige, jetzt = Date.now }) {
  let zuletzt = -Infinity, offen = null
  const poste = () => {
    const { pfade, text } = offen; offen = null; zuletzt = jetzt()
    const bilder = []
    try {
      mkdirSync(dir, { recursive: true })
      for (const p of pfade) { const n = jetzt().toString(36) + randomBytes(3).toString('hex') + p.slice(-4); try { copyFileSync(join(root, p), join(dir, n)); bilder.push(n) } catch { } }
      for (const n of readdirSync(dir).sort().slice(0, -BEHALTEN)) rmSync(join(dir, n), { force: true })
    } catch (e) { console.error('Zwischenbilder', e.message) }
    if (bilder.length) zeige({ text, bilder })
  }
  function feed(ev) {
    for (const c of ev?.type === 'user' && Array.isArray(ev.message?.content) ? ev.message.content : []) {
      if (c.type !== 'tool_result') continue
      const t = typeof c.content === 'string' ? c.content : Array.isArray(c.content) ? c.content.map(x => x?.text || '').join('\n') : ''
      const m = [...t.matchAll(PFAD)]
      if (!m.length || !/^Bilder \(mit Read ansehen\):$/m.test(t)) continue
      const fotos = !m[0][1].startsWith('modell')
      // Aus dem Spiel: zuerst die nahen und gestalteten Blicke
      const rang = n => /^(foto-auto|bild-ding)/.test(n) ? 0 : n === 'spiel' ? 1 : n.startsWith('foto-') ? 2 : 3
      if (fotos) m.sort((a, b) => rang(a[2]) - rang(b[2]))
      offen = { pfade: m.slice(0, fotos ? 4 : 3).map(x => x[0]).filter(p => existsSync(join(root, p))), text: fotos ? 'Zwischenstand aus dem Spiel' : 'Zwischenstand vom Modell' }
      if (fotos) poste()
    }
    if (offen && jetzt() - zuletzt >= PAUSE) poste()
  }
  return { feed, ende: () => { if (offen) poste() } }
}
