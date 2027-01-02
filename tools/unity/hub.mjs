// Werkzeug für den Hub-Claude (einziger erlaubter Befehl bei Unity-Spielen) und von Hand:
//   node tools/unity/hub.mjs kompilieren            C#-Fehler aller Spiele zeigen (schnell)
//   node tools/unity/hub.mjs szene <spiel> [szene]  Szene aus dem [HubSzene]-Code neu bauen
//   node tools/unity/hub.mjs bilder <spiel> [szene] [--an <Name eines Dings>]   Szene bauen und im selben Lauf fotografieren: ohne Programm und Fenster, geht auch, während gespielt wird
//   node tools/unity/hub.mjs fotos <spiel> [szene]  bauen, starten, Bilder + Bildrate + Fehler (szene: nur diese neu bauen und zeigen, siehe „szenen“ in spiel.json)
//   node tools/unity/hub.mjs welt <spiel>           welt.json prüfen: Hat das laufende Spiel Licht und Dinge übernommen, und was hat es nicht gefunden?
//   node tools/unity/hub.mjs modell <spiel> [skript.py …]   Modelle ohne Unity bauen und ansehen (Sekunden, mehrere gleichzeitig); ohne Skript: was es gibt
//   node tools/unity/hub.mjs suchen [modell|material|himmel|decal] <Wort …>   zuerst das Repertoire (deutsch/englisch), danach ganz Poly Haven (englisch)
//   node tools/unity/hub.mjs holen <id> [spiel] [1k|2k|4k]     Repertoire sofort laden; anderes CC0 von Poly Haven → Assets/Spiele/<spiel>/CC0/<id>/
//   node tools/unity/hub.mjs material [suchwort]               Materialien im Repertoire
import { existsSync, readFileSync, mkdirSync } from 'node:fs'
import { join, resolve, dirname, relative } from 'node:path'
import { fileURLToPath } from 'node:url'
import { finde, liste, kopiereMaterial } from './projekt.mjs'
import { auftrag, atomar, ergebnisText, pruefe } from './editor.mjs'
import { suchen, holen } from './cc0.mjs'
import { wirdGespielt, laufende, pruefeWelt, weltAntwort } from './wunsch.mjs'
import { katalog, laden, suchText } from './repertoire.mjs'
import { modell, modellText, skripte } from './modellbau.mjs'

const ROOT = resolve(process.env.SPIELWERK_ROOT || join(dirname(fileURLToPath(import.meta.url)), '../..'))
const [befehl, ...rest] = process.argv.slice(2)
const aus = (t, code = 0) => { console.log(t); process.exit(code) }
const spielVon = n => finde(ROOT, 'unity-' + String(n || '').toLowerCase().replace(/^unity-/, '')) || aus(`Spiel „${n || ''}“ gibt es nicht. Da sind: ${liste(ROOT).map(s => s.slug).join(', ') || 'keine'}`, 2)
const szeneVon = (s, n) => !n ? null : s.szenen.some(x => x.id === n) ? n : aus(`Szene „${n}“ gibt es in „${s.slug}“ nicht. Da sind: ${s.szenen.map(x => x.id).join(', ') || 'nur eine, ohne Namen'}`, 2)
// Stopp im Chat: auch das gestartete Unity und das Spiel beenden
const ac = new AbortController()
for (const s of ['SIGTERM', 'SIGINT', 'SIGHUP']) process.on(s, () => ac.abort())
const lauf = async a => { const r = await auftrag(ROOT, a, { signal: ac.signal }); if (!r.ok) aus('FEHLER nach ' + r.sekunden + ' s\n' + ergebnisText(r), 1); return r }

try {
  if (befehl === 'kompilieren') { const r = await lauf({ art: 'kompilieren' }); aus(`Kompiliert ohne Fehler (${r.sekunden} s).`) }
  if (befehl === 'szene') { const s = spielVon(rest[0]), r = await lauf({ art: 'szene', spiel: s, nurSzene: szeneVon(s, rest[1]) }); aus(`Szene gebaut (${r.sekunden} s). ${r.meldung}`) }
  if (befehl === 'bilder') {
    const i = rest.indexOf('--an'), an = i < 0 ? null : rest.slice(i + 1).join(' ').trim().slice(0, 80) || aus('Nach --an fehlt der Name des Dings in der Szene', 2)
    const s = spielVon(rest[0]), nurSzene = i === 1 ? null : szeneVon(s, rest[1]), ordner = join(ROOT, '.spielwerk/unity/bilder', s.slug)
    if (!s.szeneMethode) await lauf({ art: 'szene', spiel: s })
    const r = await lauf({ art: 'bilder', spiel: s, nurSzene, ordner, an })
    aus([`Gebaut und fotografiert (${r.sekunden} s). ${r.meldung}`, 'Was erst im Spiel entsteht (Gras, Publikum, Rauch, Anzeigen), fehlt auf diesen Bildern.', 'Bilder (mit Read ansehen):', ...r.bilder.map(x => relative(ROOT, join(ordner, x)))].join('\n'))
  }
  if (befehl === 'fotos') {
    const s = spielVon(rest[0]), nurSzene = szeneVon(s, rest[1]), r = await lauf({ art: 'bauen', spiel: s, nurSzene }), out = join(ROOT, '.spielwerk/unity/fotos', s.slug)
    // Bau-Zeitpunkt für den Dienst: ohne weitere Änderung baut er danach nicht noch einmal
    const st = join(process.env.SPIELWERK_STATE || join(ROOT, '.spielwerk'), 'unity')
    mkdirSync(st, { recursive: true }); atomar(join(st, `stand-${s.slug}.json`), { zeit: r.zeit, sekunden: r.sekunden })
    console.log(`Gebaut (${r.sekunden} s). ${r.meldung}`)
    if (wirdGespielt(ROOT)) aus('Keine Bilder: Joni spielt gerade, ein zweites Fenster würde stören.' + (wirdGespielt(ROOT, s.slug) ? ' Der neue Stand lädt im Spiel von selbst, wenn du fertig bist.' : ''))
    const b = await pruefe(finde(ROOT, s.id), { out, signal: ac.signal, szene: nurSzene })
    if (b.verfuegbar === false) aus('Keine Bilder: ' + b.grund, 1)
    if (!b.start?.ok) aus('Start-Fehler: ' + (b.start?.fehler || 'unbekannt'), 1)
    console.log(`Bildrate ${b.unity.fps ?? '?'} fps, p95 ${b.unity.p95 ?? '?'} ms. Fehler im Spiel: ${b.spielFehler.length || 'keine'}`)
    for (const f of b.spielFehler) console.log('- ' + f.msg)
    aus('Bilder (mit Read ansehen):\n' + b.bilder.map(x => relative(ROOT, join(out, x.datei))).join('\n'), b.spielFehler.length ? 1 : 0)
  }
  if (befehl === 'welt') {
    const s = spielVon(rest[0]), p = pruefeWelt(s)
    if (!p.da) aus(`${s.rel}/welt.json gibt es nicht.`, 2)
    if (!p.ok) aus(`FEHLER in ${s.rel}/welt.json: ${p.fehler}`, 1)
    const l = laufende(ROOT).find(x => x.id === s.id && x.dir)
    if (!l) aus('Die Datei ist in Ordnung. Das Spiel läuft gerade nicht, sie gilt ab dem nächsten Start.')
    let a = null
    for (const t = Date.now(); !(a = weltAntwort(s, l.dir)) && Date.now() - t < 6000 && !ac.signal.aborted;) await new Promise(r => setTimeout(r, 150))
    aus(a ? [`Angewendet: ${a.gefunden} Dinge`, ...a.meldungen.map(m => '- ' + m)].join('\n') : 'Die Datei ist in Ordnung, das laufende Spiel hat aber nicht geantwortet. Sie gilt spätestens ab dem nächsten Start.')
  }
  if (befehl === 'modell') {
    const s = spielVon(rest[0])
    if (!rest[1]) { aus(`${modellText(ROOT, s) || `„${s.slug}“ hat noch keine eigenen Modell-Skripte. Neue kommen nach ${s.rel}/Modellbau~/`}\nFür alle Spiele:\n${skripte(ROOT, s).filter(x => x.basis).map(x => `- ${x.name}: ${x.zweck}`).join('\n')}`) }
    const r = await modell(ROOT, s, rest[1], rest.slice(2), { signal: ac.signal, melde: t => console.log(t) })
    aus([r.ok ? '' : 'FEHLER', r.text, r.bilder.length ? 'Bilder (mit Read ansehen):\n' + r.bilder.join('\n') : ''].filter(Boolean).join('\n'), r.ok ? 0 : 1)
  }
  if (befehl === 'suchen') {
    const art = ['modell', 'material', 'himmel', 'decal'].includes(rest[0]) ? rest[0] : null, w = art ? rest.slice(1) : rest
    if (!rest.length) aus('Suchwort fehlt', 2)
    const eigen = suchText(ROOT, w, { art })
    // Poly Haven nur dazu, wenn das Repertoire wenig hat: Dort ist nichts ausgesucht und geprüft
    let mehr = ''
    if (w.length && art !== 'decal' && eigen.split(' → ').length < 6) try { mehr = await suchen(art || 'modell', w.join(' ')) } catch (e) { mehr = eigen ? '' : 'FEHLER: ' + e.message }
    aus([eigen || 'Im Repertoire nichts gefunden.', mehr && 'Bei Poly Haven (ungeprüft, mit „holen <id> <spiel>“):\n' + mehr].filter(Boolean).join('\n\n'))
  }
  if (befehl === 'holen') {
    const e = katalog(ROOT).find(x => x.id === rest[0])
    if (e) { const r = await laden(ROOT, [e], { signal: ac.signal }); aus(r.fehler.join('\n') || `Da: "rep:${e.id}"${e.kachelMeter ? `, Kachel ${e.kachelMeter} m` : ''}${e.masse ? `, ${e.masse.join(' × ')} m` : ''}`, r.fehler.length ? 1 : 0) }
    const s = spielVon(rest[1]); aus(await holen(ROOT, rest[0], s, rest[2] || '2k'))
  }
  if (befehl === 'material') {
    if (rest.length < 2) aus(suchText(ROOT, rest, { art: 'material', max: 200 }) || 'Nichts gefunden.')
    // Alter Weg: Kopie der kleinen 1K-Bibliothek im Spielordner
    const lib = JSON.parse(readFileSync(join(ROOT, 'assets/library/library.json'), 'utf8')), m = lib.find(x => x.id === rest[0] && x.maps?.includes('color')), s = spielVon(rest[1])
    if (!m || !existsSync(join(ROOT, 'assets/library', m.group, m.id))) aus('Dieses Material gibt es nicht. Liste: node tools/unity/hub.mjs material', 2)
    kopiereMaterial(ROOT, m.group + '/' + m.id, join(s.ordner, 'Texturen', m.id))
    aus(`${s.rel}/Texturen/${m.id}/ (nur 1K), Kachel ${m.scale_m} m. Besser: Rep.Oberflaeche("${m.id}") in 4K`)
  }
  aus(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\nimport')[0].replace(/^\/\/ ?/gm, ''), befehl ? 2 : 0)
} catch (e) { aus('FEHLER: ' + e.message, 1) }
