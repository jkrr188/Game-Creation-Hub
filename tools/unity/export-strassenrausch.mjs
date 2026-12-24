// Schreibt Missionen und Spielerwerte von Straßenrausch für Unity. Alles andere (Waffen, Gegner, Straßen s1–s3) kommt
// aus Assets/Daten/haeuserkampf. Aufruf: node tools/unity/export-strassenrausch.mjs [--pruefen]
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs'
import { kampagne } from '../../games/strassenrausch/kampagne.js'
import spiel from '../../games/strassenrausch/game.js'

const ZIEL = new URL('../../unity/GameCreationHub/Assets/Daten/strassenrausch/', import.meta.url)
const dateien = {
  'missionen.json': kampagne.missionen.map((m) => ({
    id: m.id, name: m.name, ort: m.ort, text: m.text, epilog: m.epilog, par: m.par, schaltetFrei: m.schaltetFrei,
    welt: m.patch?.world || {}, ziele: m.ziele,
  })),
  'spieler.json': { ...spiel.player, loadout: spiel.loadout },
}
const pruefen = process.argv.includes('--pruefen')
let alt = 0
if (!pruefen) mkdirSync(ZIEL, { recursive: true })
for (const [name, inhalt] of Object.entries(dateien)) {
  const datei = new URL(name, ZIEL), text = JSON.stringify(inhalt, null, 1) + '\n'
  const da = existsSync(datei) ? readFileSync(datei, 'utf8') : ''
  if (da === text) continue
  alt++
  if (!pruefen) writeFileSync(datei, text)
  console.log((pruefen ? 'veraltet: ' : 'geschrieben: ') + name)
}
process.exit(pruefen && alt ? 1 : 0)
