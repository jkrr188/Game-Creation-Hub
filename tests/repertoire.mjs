// Unity-Repertoire: Katalog vollständig, Lizenzen, Bilder, Kennungen im Code, Laden mit Prüfsumme (Ersatz-Server), Sonnen-Kappe, Suche. Ohne Netz und ohne Unity.
import { createServer } from 'node:http'
import { createHash } from 'node:crypto'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, statSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { REPERTOIRE, MODELLE, katalog, auswahl, creditsText, deckeln, istDa, laden, ladeModelle, benutzt, sicherstellen, suchen, suchText } from '../tools/unity/repertoire.mjs'
import { GENRES, liste } from '../tools/unity/projekt.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const liste5 = l => l.slice(0, 5).join(', ')
const K = katalog('.'), nach = Object.fromEntries(K.map(e => [e.id, e])), eigen = K.filter(e => e.quelle === 'eigen'), fremd = K.filter(e => e.quelle !== 'eigen')

// ---------- Katalog ----------
{
  const ausw = auswahl().map(e => e.id), fehlt = ausw.filter(i => !nach[i]), zuviel = K.filter(e => !ausw.includes(e.id)).map(e => e.id)
  check(K.length > 400 && !fehlt.length && !zuviel.length && new Set(ausw).size === ausw.length, `${K.length} Einträge, Katalog passt zur Auswahl${fehlt.length + zuviel.length ? ` – node tools/unity/repertoire.mjs katalog (${liste5([...fehlt, ...zuviel])})` : ''}`)
  const kaputt = K.filter(e => !/^[a-z0-9_]+$/.test(e.id) || !e.name || !e.wofuer || !e.gruppe || !e.tags?.length
    || e.art === 'material' && !(e.kachelMeter > 0) || e.art === 'modell' && e.masse?.length !== 3 || e.art === 'himmel' && !(e.sonne?.u >= 0 && e.sonne.u <= 1)).map(e => e.id)
  check(!kaputt.length, `Jeder Eintrag hat Name, Zweck, Maße${kaputt.length ? ' – fehlt: ' + liste5(kaputt) : ''}`)
  const lizenz = K.filter(e => !['CC0', 'CC-BY 4.0', 'MIT'].includes(e.lizenz) || !e.autoren?.length).map(e => e.id)
  check(!lizenz.length, `Nur freie Lizenzen, jeder Urheber genannt${lizenz.length ? ' – ' + liste5(lizenz) : ''}`)
  const datei = fremd.filter(e => !e.dateien?.length || e.dateien.some(d => !d.url.startsWith('https://dl.polyhaven.org/') || !/^[0-9a-f]{32}$/.test(d.md5) || !(d.groesse > 0) || /(^\/|\.\.)/.test(d.pfad))).map(e => e.id)
  check(!datei.length, `Alle Dateien mit Adresse, Größe und Prüfsumme${datei.length ? ' – ' + liste5(datei) : ''}`)
  const c = readFileSync('CREDITS.md', 'utf8')
  check(c.includes(creditsText(K)), 'CREDITS.md nennt jede Quelle')
  const s = K.filter(e => e.art !== 'detail' && !suchen('.', [e.id], { max: 500 }).bilder.length).map(e => e.id)
  check(!s.length, `Zu jedem Eintrag gibt es ein Übersichtsbild${s.length ? ' – ohne: ' + liste5(s) : ''}`)
}
// ---------- Eigene Teile im Repo ----------
{
  const metas = [], ohne = []
  const lauf = o => { for (const e of readdirSync(o, { withFileTypes: true })) { if (e.name.endsWith('.meta')) { metas.push(join(o, e.name)); continue } if (e.name === 'Dateien' || /_(maske\w*|ausgestanzt)\.png$/.test(e.name)) continue; if (!existsSync(join(o, e.name + '.meta'))) ohne.push(join(o, e.name)); if (e.isDirectory()) lauf(join(o, e.name)) } }
  lauf(REPERTOIRE)
  const leer = metas.filter(f => /\.(jpg|png|fbx)\.meta$/.test(f) && !/^(Texture|Model)Importer:/m.test(readFileSync(f, 'utf8')))
  check(!leer.length, 'Eigene Bilder und Modelle haben vollständige Import-Einstellungen (nur mit Kennung liest Unity Bilder als Würfel ein)' + (leer.length ? ': ' + liste5(leer) : ''))
  const guids = metas.filter(f => !/Dateien\.meta|_(maske\w*|ausgestanzt)\.png\.meta$/.test(f)).map(f => readFileSync(f, 'utf8').match(/^guid: ([0-9a-f]{32})$/m)?.[1])
  check(!ohne.length && guids.every(Boolean) && new Set(guids).size === guids.length, `${eigen.length} eigene Einträge, jede Datei mit eigener Unity-Kennung${ohne.length ? ' – ohne .meta: ' + liste5(ohne) : ''}`)
  const gross = eigen.filter(e => { const o = join(REPERTOIRE, 'Eigen', e.id); return e.art === 'modell' ? !readdirSync(o).some(f => f.endsWith('.fbx')) : !readdirSync(o).some(f => /\.(png|jpg)$/.test(f)) }).map(e => e.id)
  check(!gross.length, `Eigene Modelle und Bilder liegen da${gross.length ? ' – leer: ' + liste5(gross) : ''}`)
}
// ---------- Kennungen im Code ----------
{
  const falsch = []
  const pruefe = (t, wo) => { for (const m of t.matchAll(/"rep:([a-z0-9_]+)"|Rep\.(?:Oberflaeche|Stimmung|StimmungsWerte|Sorten|Aufkleber|Eintrag)\("([^"]+)"/g)) { const id = m[1] || m[2].replace(/^rep:/, ''); if (!nach[id]) falsch.push(wo + ': ' + id) } }
  const projekt = readFileSync('tools/unity/projekt.mjs', 'utf8'), mat = [...projekt.match(/const MATERIAL = \{(.*)\}/)[1].matchAll(/'([a-z_]+)'/g)].map(m => m[1])
  const plan = readFileSync('tools/unity/vorlage/Editor/Bauplan.cs', 'utf8')
  for (const [b, w] of [mat.slice(0, 2), mat.slice(2, 4), mat.slice(4, 6), mat.slice(6, 8), mat.slice(8, 10)]) pruefe(plan.replaceAll('__BODEN__', b).replaceAll('__WAND__', w), 'Vorlage')
  pruefe(readFileSync('docs/unity-api.md', 'utf8').replace(/rep:<id>/g, ''), 'unity-api.md')
  for (const s of liste('.')) for (const id of benutzt('.', s.ordner).ids) if (!nach[id]) falsch.push(s.slug + ': ' + id)
  check(mat.length === 2 * Object.keys(GENRES).length && !falsch.length, `Vorlage, Anleitung und Spiele nennen nur echte Kennungen${falsch.length ? ' – ' + liste5([...new Set(falsch)]) : ''}`)
}
// ---------- Suche ----------
{
  const id = (...w) => suchen('.', w).ids
  check(id('backstein').includes('backstein_alt') && id('himmel', 'abend').every(i => nach[i].art === 'himmel') && id('modell', 'tree').includes('fichte_gross') && id('Straße').length > 3 && !id('xyzzy').length, 'Suche auf Deutsch und Englisch, mit Art')
  check(/Rep\.Oberflaeche\("backstein_alt"\)/.test(suchText('.', ['backstein'])) && /materialien-fassade\.jpg/.test(suchText('.', ['backstein'])), 'Suche nennt Aufruf und Bild')
}
// ---------- Sonnen-Kappe ----------
const hdr = (w, h, punkt) => { // Radiance mit Lauflängen, wie Poly Haven sie liefert
  const t = [Buffer.from(`#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y ${h} +X ${w}\n`)]
  for (let y = 0; y < h; y++) { t.push(Buffer.from([2, 2, w >> 8, w & 255])); for (let k = 0; k < 4; k++) for (let x = 0; x < w; x++) t.push(Buffer.from([1, punkt(x, y)[k]])) }
  return Buffer.concat(t)
}
{
  const roh = hdr(16, 4, (x, y) => x === 5 && y === 1 ? [200, 180, 100, 145] : [120, 130, 140, 128]), { bild, ersetzt } = deckeln(roh, 24), nochmal = deckeln(bild, 24.5)
  check(ersetzt === 1 && nochmal.ersetzt === 0 && !bild.equals(roh) && deckeln(roh, 1e6).bild.equals(roh), 'Sonne im Himmelsbild gedeckelt, der Rest bleibt unverändert')
}
// ---------- Laden ----------
const T = mkdtempSync(join(tmpdir(), 'repertoire-')), md5 = b => createHash('md5').update(b).digest('hex'), sha = b => createHash('sha256').update(b).digest('hex')
const inhalt = { 'file/a_color.jpg': Buffer.from('farbe'), 'file/b.hdr': hdr(16, 2, x => x ? [100, 100, 100, 128] : [250, 250, 250, 150]) }
const COMMIT = 'a'.repeat(40), glb = Buffer.from('glTF'); inhalt[`${COMMIT}/${MODELLE}/autos/kombi/kombi.glb`] = glb
let abrufe = 0
const srv = createServer((q, r) => { abrufe++; const b = inhalt[decodeURIComponent(q.url.slice(1))]; r.writeHead(b ? 200 : 404); r.end(b) })
await new Promise(ok => srv.listen(0, '127.0.0.1', ok))
process.env.SPIELWERK_REP_QUELLE = `http://127.0.0.1:${srv.address().port}`; delete process.env.SPIELWERK_REP_LADEN
try {
  const DL = 'https://dl.polyhaven.org/', d = (pfad, n, summe) => ({ pfad, url: DL + n, groesse: inhalt[n]?.length || 1, md5: summe || md5(inhalt[n]) })
  const e = [{ id: 'mauer', art: 'material', dateien: [d('mauer_color.jpg', 'file/a_color.jpg')] }, { id: 'abend', art: 'himmel', kappe: 20, dateien: [d('abend.hdr', 'file/b.hdr')] },
    { id: 'falsch', art: 'material', dateien: [d('x.jpg', 'file/a_color.jpg', '0'.repeat(32))] }, { id: 'raus', art: 'material', dateien: [d('../../raus.jpg', 'file/a_color.jpg')] }]
  mkdirSync(join(T, REPERTOIRE), { recursive: true }); writeFileSync(join(T, REPERTOIRE, 'katalog.json'), JSON.stringify({ eintraege: e }))
  const spiel = join(T, 'spiel'); mkdirSync(join(spiel, 'Editor'), { recursive: true }); mkdirSync(join(spiel, 'Erzeugt'))
  writeFileSync(join(spiel, 'Editor/B.cs'), 'using Rep = Basis.Repertoire.Repertoire;\nRep.Stimmung("abend"); Bau.Material("x", "rep:mauer"); Glb.Lies("Basis/Modelle/autos/kombi/kombi.glb");'); writeFileSync(join(spiel, 'Erzeugt/C.cs'), '"rep:falsch"')
  mkdirSync(join(T, MODELLE), { recursive: true }); writeFileSync(join(T, MODELLE, 'nachladen.json'), JSON.stringify({ commit: COMMIT, dateien: [{ pfad: 'autos/kombi/kombi.glb', groesse: 4, sha256: sha(glb) }, { pfad: 'autos/lkw/lkw.glb', groesse: 4, sha256: sha(glb) }] }))
  check([...benutzt(T, spiel).ids].sort().join() === 'abend,mauer', 'Kennungen im Code gefunden, Erzeugtes zählt nicht')
  const h = await sicherstellen(T, spiel), D = join(T, REPERTOIRE, 'Dateien'), n = abrufe
  check(!h.length && readFileSync(join(D, 'mauer/mauer_color.jpg'), 'utf8') === 'farbe' && deckeln(readFileSync(join(D, 'abend/abend.hdr')), 20.5).ersetzt === 0 && istDa(T, e[0]), 'Vor dem Bau wird geladen, was der Code nennt')
  check(existsSync(join(T, MODELLE, 'autos/kombi/kombi.glb')) && !existsSync(join(T, MODELLE, 'autos/lkw')), 'Modelle mit Namensnennung: nur das genannte')
  await sicherstellen(T, spiel); check(abrufe === n, 'Zweiter Lauf lädt nichts')
  const alt = statSync(join(D, 'mauer/mauer_color.jpg')).mtimeMs; e[0].kappe = 3
  check(!istDa(T, e[0]) && alt > 0, 'Geänderter Eintrag gilt als neu')
  const x = await laden(T, [e[2], e[3]])
  check(x.fehler.length === 2 && /Prüfsumme/.test(x.fehler[0] + x.fehler[1]) && !existsSync(join(D, 'falsch/x.jpg')) && !existsSync(join(T, REPERTOIRE, 'raus.jpg')), 'Falsche Prüfsumme und Pfade nach draußen abgelehnt')
  process.env.SPIELWERK_REP_LADEN = '0'; rmSync(D, { recursive: true }); await sicherstellen(T, spiel); check(!existsSync(D), 'Laden lässt sich abschalten')
} finally { srv.close(); rmSync(T, { recursive: true, force: true }) }
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
