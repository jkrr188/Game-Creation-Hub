#!/usr/bin/env node
// Ersatz für den Unity-Editor (-batchmode) im Test: kennt den Auftrag des Hubs, „baut“ ein kleines Skript als Spiel.
// CSFEHLER in einer .cs-Datei des Spiels → Compilerfehler im Log und kein Ergebnis (so bricht Unity beim Start ab).
import { readFileSync, writeFileSync, readdirSync, mkdirSync, chmodSync, appendFileSync } from 'node:fs'
import { join, dirname } from 'node:path'
const arg = k => { const i = process.argv.indexOf(k); return i < 0 ? null : process.argv[i + 1] }
const projekt = arg('-projectPath'), log = arg('-logFile')
if (process.env.FAKE_UNITY_LOG) appendFileSync(process.env.FAKE_UNITY_LOG, process.argv.slice(2).join(' ') + '\n')
// Library/Hub/fake-unity.json steuert die eigene Bau-Methode: { fehlt: Kennung (wird übersprungen, Material fehlt), wirft: Kennung, szeneMs, programmMs, haengt: so viele Läufe bleiben stehen, zeile: letzte Log-Zeile davor }
let wie = {}; try { wie = JSON.parse(readFileSync(join(projekt, 'Library/Hub/fake-unity.json'), 'utf8')) } catch { }
const warte = ms => new Promise(r => setTimeout(r, ms || 0))
// Eigene Bau-Methode eines Spiels: „bauen“ schreibt die Szene, „programm“ das Programm aus „start“ (nur wenn die Szene da ist)
// HubBilder baut mit der Methode hinter -hubBau und fotografiert dann; Ding „fehlt“ (-hubAn) gibt es nicht
const fotos = arg('-executeMethod') === 'Basis.Hub.Editor.HubBilder.Lauf', methode = fotos ? arg('-hubBau') : arg('-executeMethod')
function knipse() {
  const l = arg('-hubAn') === 'fehlt' ? [] : arg('-hubSzenenPfade').split(',').map(p => { readFileSync(join(projekt, p)); return `bild-${p.split('/').pop().replace('.unity', '').toLowerCase()}${arg('-hubAn') ? '-ding-vorn' : ''}.jpg` })
  for (const n of l) writeFileSync(join(arg('-hubFotos'), n), 'bild')
  writeFileSync(join(arg('-hubFotos'), 'bilder.json'), JSON.stringify({ bilder: l.map(datei => ({ datei })), meldungen: l.length ? [] : ['„fehlt“ gibt es in der Szene nicht.'] }))
  process.exit(0)
}
if (fotos && !methode) knipse()
if (!methode.startsWith('Basis.Hub')) {
  const d = join(projekt, 'Assets/Spiele'), j = readdirSync(d).map(n => { try { return JSON.parse(readFileSync(join(d, n, 'spiel.json'), 'utf8')) } catch { return {} } }).find(x => x.bauen === methode || x.programm === methode)
  if (!j) process.exit(1)
  if (wie.haengt) { writeFileSync(join(projekt, 'Library/Hub/fake-unity.json'), JSON.stringify({ ...wie, haengt: wie.haengt - 1 })); writeFileSync(log, `${wie.zeile || 'Start'}\n`); await warte(60000) }
  if (j.bauen === methode) for (const s of j.szenen?.filter(s => !arg('-hubSzenen') || arg('-hubSzenen').split(',').includes(s.id)) || [{ id: 'szene', szene: j.szene }]) {
    if (wie.fehlt === s.id) { appendFileSync(log, `TEST Ort ${s.id} nicht gebaut, aus dem Repertoire fehlt rep:gibtsnicht. Laden: node x\n`); continue }
    if (wie.wirft === s.id) process.exit(1)
    await warte(wie.szeneMs); writeFileSync(join(projekt, s.szene), 'szene')
  }
  else { readFileSync(join(projekt, j.szene)); await warte(wie.programmMs); programm(join(projekt, j.start)) }
  if (fotos) knipse()
  process.exit(0)
}
const a = JSON.parse(readFileSync(arg('-hubAuftrag'), 'utf8'))
await new Promise(r => setTimeout(r, Number(process.env.FAKE_UNITY_MS || 300)))
const alle = d => readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? alle(join(d, e.name)) : [join(d, e.name)])
const kaputt = a.slug && alle(join(projekt, 'Assets/Spiele', a.slug)).find(f => f.endsWith('.cs') && readFileSync(f, 'utf8').includes('CSFEHLER'))
if (kaputt) { writeFileSync(log, `Start\n${kaputt.slice(projekt.length + 1)}(3,7): error CS1002: ; expected\n`); process.exit(1) }
if (a.art === 'bauen') programm(a.ausgabe)
writeFileSync(join(projekt, 'Library/Hub', `ergebnis-${a.id}.json`), JSON.stringify({ id: a.id, ok: true, meldung: '', fehler: [], warnungen: 0, sekunden: 1 }))
// Kleines Spiel, das den Prüflauf und F8 kennt
function programm(ausgabe) {
  mkdirSync(dirname(ausgabe), { recursive: true })
  writeFileSync(ausgabe, '#!/bin/sh\nexec node "$0.cjs" "$@"\n')
  writeFileSync(ausgabe + '.cjs', `const fs = require('fs'), i = process.argv.indexOf('-hubPruefung')
const w = process.argv.indexOf('-hubWunsch'), d = process.argv[w + 1], neu = process.argv.indexOf('-hubWeiter')
if (i < 0 && w < 0) setInterval(() => {}, 1000)
else if (i < 0) { // F8: meldet sich, schreibt mit, was der Hub anzeigt, und lädt neu, sobald ein neuer Stand da ist
  const spaet = fs.existsSync(d + '/../da-spaet') // Test: lädt lange, bis es F8 kann
  setTimeout(() => fs.writeFileSync(d + '/da.json', '{}'), spaet ? 2500 : 0)
  fs.appendFileSync(d + '/../spiel-test.log', 'START ' + (neu < 0 ? 'frisch' : fs.readFileSync(process.argv[neu + 1], 'utf8')) + '\\n')
  let welt = 0
  setInterval(() => { // Licht und Dinge: neue welt.json neben dem Programm anwenden und antworten
    try {
      const f = require('path').dirname(process.argv[1]) + '/welt.json', am = fs.statSync(f).mtimeMs; if (am === welt) return
      welt = am; const l = JSON.parse(fs.readFileSync(f, 'utf8')).dinge
      fs.writeFileSync(d + '/welt-antwort.json', JSON.stringify({ zeit: Date.now(), gefunden: l.filter(x => x !== 'fehlt').length, meldungen: l.filter(x => x === 'fehlt').map(x => 'Nicht gefunden: ' + x) }))
      fs.appendFileSync(d + '/../spiel-test.log', 'WELT ' + l.join() + '\\n')
    } catch { }
  }, 100)
  setInterval(() => {
    let s; try { s = JSON.parse(fs.readFileSync(d + '/stand.json', 'utf8')) } catch { return }
    fs.appendFileSync(d + '/../spiel-test.log', s.lage + ' ' + s.text + (s.rest ? ' REST' : '') + '\\n')
    if (!s.neu || s.rest) return
    fs.writeFileSync(d + '/weiter.json', '{"ort":7}'); fs.writeFileSync(d + '/neustart.json', '{"weiter":true}'); process.exit(0)
  }, 100)
}
else { const o = process.argv[i + 1], namen = ['start', 'spiel', 'mitte', 'foto-a', 'foto-b']
  for (const n of namen) fs.writeFileSync(o + '/' + n + '.jpg', 'bild')
  fs.writeFileSync(o + '/spiel-bericht.json', JSON.stringify({ ok: true, szene: 'Test', ladeSek: 1.5, fps: 71, p95ms: 16, fehler: [], warnungen: 0, bilder: namen.map(name => ({ name, datei: name + '.jpg' })), pixel: namen.map(name => ({ name, sd: 40, dunkel: 0.1, weiss: 0, farben: 300 })) })) }
`); chmodSync(ausgabe, 0o755)
}
