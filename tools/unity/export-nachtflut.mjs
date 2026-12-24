// Nachtflut → Daten für das Unity-Projekt (unity/GameCreationHub/Assets/Daten/nachtflut/*.json, Meter, Achsen wie in Unity).
//   node tools/unity/export-nachtflut.mjs            schreibt die Dateien
//   node tools/unity/export-nachtflut.mjs --pruefen  meldet nur, ob sie noch zum Browser-Spiel passen (Exit 1 = veraltet)
// Achsen: Browser z = Süd → Unity Z = Nord. Maße und Reihenfolge aus games/nachtflut/insel.js (baueInsel).
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import spiel from '../../games/nachtflut/game.js'
import { kampagne } from '../../games/nachtflut/kampagne.js'
import { MAST, FEUER, BOOT } from '../../games/nachtflut/insel.js'

export const ZIEL = fileURLToPath(new URL('../../unity/GameCreationHub/Assets/Daten/nachtflut/', import.meta.url))
const m = (v) => Math.round(v * 1000) / 1000 + 0
const ort = (x, z, y = 0) => [m(x), m(y), m(-z)]
const winkel = (g) => m(((((g + 180) % 360) + 360) % 360) - 180)
const GRAD = 180 / Math.PI
// derselbe Zufall wie src/kit/foot/kontext.js, damit die Bäume zum Browser passen
const zufall = (seed) => { let s = (seed * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }

export function exportiere() {
  const { rules, world, player, enemies, loadout } = spiel
  const radius = rules.radius, halb = world.size / 2, rnd = zufall(world.seed)
  const schuppen = [0, 1, 2].map((i) => {
    const a = (i * 2 * Math.PI) / 3 + ((world.seed % 7) - 3) * 0.065, x = Math.sin(a) * radius, z = -Math.cos(a) * radius
    return { id: `b${i + 1}`, ort: ort(x, z), yaw: winkel(Math.atan2(-x, z) * GRAD) } // +Z des Schuppens zeigt zum Mast
  })
  const baeume = []
  for (let i = 0; i < rules.trees; i++) {
    const a = ((i + rnd() * 0.5) * Math.PI * 2) / rules.trees, r = 32 + rnd() * 4, x = Math.cos(a) * r, z = Math.sin(a) * r
    if (Math.abs(x) < 5 && z > 0) continue
    baeume.push({ ort: ort(x, z), groesse: m(0.7 + rnd() * 0.8), yaw: winkel(rnd() * 360) })
  }
  // Teile des Schuppens in seiner eigenen Lage (x = rechts, z = zum Mast): Mitte, Größe. Diese Kästen sind fest
  const teile = [
    { art: 'sockel', mitte: [0, 0.45, 0], mass: [1, 0.9, 1] },
    { art: 'rueckwand', mitte: [0, 1.3, -2], mass: [5, 2.6, 0.22] },
    { art: 'seitenwand', mitte: [2.4, 1.3, 0], mass: [0.24, 2.6, 4] },
    { art: 'dach', mitte: [0, 2.7, 0], mass: [5, 0.18, 4] },
    { art: 'pfosten', mitte: [-2.35, 1.2, 1.95], mass: [0.13, 2.4, 0.13] },
    { art: 'pfosten', mitte: [2.35, 1.2, 1.95], mass: [0.13, 2.4, 0.13] },
  ]
  const insel = {
    hinweis: 'Erzeugt von tools/unity/export-nachtflut.mjs – nicht von Hand ändern. Unity: X = Ost, Y = oben, Z = Nord, Meter, Grad.',
    halb, rand: halb, meer: -0.08, wellenRadius: 29,
    grenze: { min: [-halb, 0, -halb], max: [halb, 0, halb] },
    start: { ort: ort(player.spawn[0], player.spawn[1]), yaw: 0 },
    mast: { ort: ort(MAST.x, MAST.z), sockel: [1.8, 1.4, 1.8], schaft: 0.9, hoehe: 12 },
    feuer: { ort: ort(FEUER.x, FEUER.z), masten: [ort(-2, FEUER.z), ort(2, FEUER.z)], hoehe: 4 },
    boot: { ort: ort(BOOT.x, BOOT.z), rumpf: { mitte: ort(BOOT.x, BOOT.z + 1.2, 0.25), mass: [2.2, 0.5, 4.2] }, steg: { mitte: ort(BOOT.x - 2.2, BOOT.z, 0.08), mass: [1.4, 0.08, 3.5] } },
    schuppen, schuppenTeile: teile, baeume,
    ziele: [
      ...schuppen.map((s) => ({ id: s.id, ort: s.ort, radius: 2.4 })),
      { id: 'mast', ort: ort(MAST.x, MAST.z), radius: 2.8 }, { id: 'stellung', ort: ort(MAST.x, MAST.z), radius: 9 },
      { id: 'feuer', ort: ort(FEUER.x, FEUER.z), radius: 3.5 }, { id: 'ufer', ort: ort(FEUER.x, FEUER.z - 2), radius: 6 },
      { id: 'boot', ort: ort(BOOT.x, BOOT.z), radius: 3 },
    ],
    // Felder, die Kampf.Karte erwartet; auf der Insel leer
    strassen: [], autos: [], deckung: [], szenen: [], gegner: [],
  }
  const missionen = kampagne.missionen.map(({ id, name, ort: wo, text, epilog, par, schaltetFrei, patch, ziele }) => ({ id, name, ort: wo, text, ...(epilog ? { epilog } : {}), par, schaltetFrei: schaltetFrei || [], welt: patch?.world || {}, ziele }))
  const haus = (n) => JSON.parse(readFileSync(new URL(`../../unity/GameCreationHub/Assets/Daten/haeuserkampf/${n}.json`, import.meta.url), 'utf8'))
  const ohne = Object.fromEntries(Object.entries(player).filter(([k]) => k !== 'spawn' && k !== 'yaw'))
  const { infected, squad, ...basis } = enemies
  return {
    'insel.json': insel,
    'missionen.json': missionen,
    'spieler.json': { ...ohne, loadout: { ...loadout, max: 3, schrank: loadout.weapons } },
    'gegner.json': {
      basis,
      wellen: { erste: rules.count, abstand: rules.interval },
      typen: [
        { Name: 'infiziert', name: 'Infizierter' },
        { Name: 'infiziert_laeufer', name: 'Läufer', tempo: 1.48 },
        // neu in Unity: groß, langsam, wirft den Spieler zurück; ab Welle 4 höchstens einer je Welle
        { Name: 'infiziert_brocken', name: 'Brocken', hp: 3.4, tempo: 0.72, schaden: 1.7, gross: 1.22, zaeh: true, punkte: 3 },
      ],
      schwierigkeit: haus('gegner').schwierigkeit,
    },
  }
}
const alsText = (d) => JSON.stringify(d, null, 1) + '\n'
export const veraltet = (dateien) => Object.entries(dateien).filter(([n, d]) => { try { return readFileSync(join(ZIEL, n), 'utf8') !== alsText(d) } catch { return true } }).map(([n]) => n)

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const d = exportiere()
  if (process.argv.includes('--pruefen')) {
    const alt = veraltet(d)
    console.log(alt.length ? `Veraltet: ${alt.join(', ')} → node tools/unity/export-nachtflut.mjs` : 'Unity-Daten passen zu Nachtflut')
    process.exit(alt.length ? 1 : 0)
  }
  mkdirSync(ZIEL, { recursive: true })
  for (const [n, x] of Object.entries(d)) writeFileSync(join(ZIEL, n), alsText(x))
  console.log(`${Object.keys(d).length} Dateien: ${d['insel.json'].schuppen.length} Schuppen, ${d['insel.json'].baeume.length} Bäume, ${d['missionen.json'].length} Einsätze`)
}
