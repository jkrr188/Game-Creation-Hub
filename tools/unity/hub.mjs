// Werkzeug für den Hub-Claude (einziger erlaubter Befehl bei Unity-Spielen) und von Hand:
//   node tools/unity/hub.mjs kompilieren            C#-Fehler aller Spiele zeigen (schnell)
//   node tools/unity/hub.mjs szene <spiel>          Szene aus dem [HubSzene]-Code neu bauen
//   node tools/unity/hub.mjs fotos <spiel>          bauen, starten, Bilder + Bildrate + Fehler
//   node tools/unity/hub.mjs suchen modell|material|himmel <englisches Wort …>
//   node tools/unity/hub.mjs holen <id> <spiel> [1k|2k|4k]     CC0 von Poly Haven → Assets/Spiele/<spiel>/CC0/<id>/
//   node tools/unity/hub.mjs material [suchwort]  ·  material <id> <spiel>    eingebaute Bibliothek → Texturen/<id>/
import { existsSync, readFileSync, mkdirSync } from 'node:fs'
import { join, resolve, dirname, relative } from 'node:path'
import { fileURLToPath } from 'node:url'
import { finde, liste, kopiereMaterial } from './projekt.mjs'
import { auftrag, atomar, ergebnisText, pruefe } from './editor.mjs'
import { suchen, holen } from './cc0.mjs'

const ROOT = resolve(process.env.SPIELWERK_ROOT || join(dirname(fileURLToPath(import.meta.url)), '../..'))
const [befehl, ...rest] = process.argv.slice(2)
const aus = (t, code = 0) => { console.log(t); process.exit(code) }
const spielVon = n => finde(ROOT, 'unity-' + String(n || '').toLowerCase().replace(/^unity-/, '')) || aus(`Spiel „${n || ''}“ gibt es nicht. Da sind: ${liste(ROOT).map(s => s.slug).join(', ') || 'keine'}`, 2)
// Stopp im Chat: auch das gestartete Unity und das Spiel beenden
const ac = new AbortController()
for (const s of ['SIGTERM', 'SIGINT', 'SIGHUP']) process.on(s, () => ac.abort())
const lauf = async a => { const r = await auftrag(ROOT, a, { signal: ac.signal }); if (!r.ok) aus('FEHLER nach ' + r.sekunden + ' s\n' + ergebnisText(r), 1); return r }

try {
  if (befehl === 'kompilieren') { const r = await lauf({ art: 'kompilieren' }); aus(`Kompiliert ohne Fehler (${r.sekunden} s).`) }
  if (befehl === 'szene') { const r = await lauf({ art: 'szene', spiel: spielVon(rest[0]) }); aus(`Szene gebaut (${r.sekunden} s). ${r.meldung}`) }
  if (befehl === 'fotos') {
    const zeit = Date.now(), s = spielVon(rest[0]), r = await lauf({ art: 'bauen', spiel: s }), out = join(ROOT, '.spielwerk/unity/fotos', s.slug)
    // Bau-Zeitpunkt für den Dienst: ohne weitere Änderung baut er danach nicht noch einmal
    const st = join(process.env.SPIELWERK_STATE || join(ROOT, '.spielwerk'), 'unity')
    mkdirSync(st, { recursive: true }); atomar(join(st, `stand-${s.slug}.json`), { zeit, sekunden: r.sekunden })
    console.log(`Gebaut (${r.sekunden} s). ${r.meldung}`)
    const b = await pruefe(finde(ROOT, s.id), { out, signal: ac.signal })
    if (b.verfuegbar === false) aus('Keine Bilder: ' + b.grund, 1)
    if (!b.start?.ok) aus('Start-Fehler: ' + (b.start?.fehler || 'unbekannt'), 1)
    console.log(`Bildrate ${b.unity.fps ?? '?'} fps, p95 ${b.unity.p95 ?? '?'} ms. Fehler im Spiel: ${b.spielFehler.length || 'keine'}`)
    for (const f of b.spielFehler) console.log('- ' + f.msg)
    aus('Bilder (mit Read ansehen):\n' + b.bilder.map(x => relative(ROOT, join(out, x.datei))).join('\n'), b.spielFehler.length ? 1 : 0)
  }
  if (befehl === 'suchen') aus(await suchen(rest[0], rest.slice(1).join(' ')))
  if (befehl === 'holen') { const s = spielVon(rest[1]); aus(await holen(ROOT, rest[0], s, rest[2] || '2k')) }
  if (befehl === 'material') {
    const lib = JSON.parse(readFileSync(join(ROOT, 'assets/library/library.json'), 'utf8')).filter(m => Array.isArray(m.maps) && m.maps.includes('color'))
    if (rest.length < 2) { const w = (rest[0] || '').toLowerCase(); aus(lib.filter(m => !w || (m.id + m.name_de + m.tags_de).toLowerCase().includes(w)).map(m => `${m.id} – ${m.name_de}, Kachel ${m.scale_m} m`).join('\n') || 'Nichts gefunden.') }
    const m = lib.find(x => x.id === rest[0]), s = spielVon(rest[1])
    if (!m || !existsSync(join(ROOT, 'assets/library', m.group, m.id))) aus('Dieses Material gibt es nicht. Liste: node tools/unity/hub.mjs material', 2)
    kopiereMaterial(ROOT, m.group + '/' + m.id, join(s.ordner, 'Texturen', m.id))
    aus(`${s.rel}/Texturen/${m.id}/ (color, normal, rough, ao), Kachel ${m.scale_m} m`)
  }
  aus(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\nimport')[0].replace(/^\/\/ ?/gm, ''), befehl ? 2 : 0)
} catch (e) { aus('FEHLER: ' + e.message, 1) }
