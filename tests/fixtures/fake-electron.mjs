#!/usr/bin/env node
// Ersatz für Electron im Selbsttest der Spielprüfung (tests/pruef-ausfall.mjs): spricht dasselbe Protokoll wie
// tools/pruef-electron.cjs. FAKE_ELECTRON: Liste „stufe=verhalten“, z. B. „full=start,safe=laden,aus=spielfehler“.
//   start       beendet sich sofort        stumm   meldet sich nie
//   laden       stürzt beim Öffnen ab      grafik  der Hub meldet: kein WebGL
//   spielfehler der Hub meldet einen Fehler des Spiels
import { appendFileSync } from 'node:fs'
import { createInterface } from 'node:readline'
const stufe = (process.argv.find(a => a.startsWith('--gpu=')) || '').slice(6)
const verhalten = Object.fromEntries((process.env.FAKE_ELECTRON || '').split(',').map(p => p.split('=')))[stufe]
if (process.env.FAKE_LOG) appendFileSync(process.env.FAKE_LOG, `${stufe} ${process.pid}\n`)
const sende = o => process.stdout.write(JSON.stringify(o) + '\n')
if (verhalten === 'start') { process.stderr.write('GPU process launch failed\n'); process.exit(7) }
if (verhalten !== 'stumm') sende({ ereignis: 'bereit' })
const FEHLER = { grafik: 'Error: Error creating WebGL context.', spielfehler: 'TypeError: kaputt\n    at new WebGLRenderer (engine.js:1:1)' }[verhalten]
createInterface({ input: process.stdin }).on('line', z => {
  const b = JSON.parse(z)
  if (b.op === 'ende') process.exit(0)
  if (b.op === 'oeffnen' && verhalten === 'laden') process.exit(9)
  sende({ id: b.id, ok: true, wert: b.op === 'auswerten' ? { ok: true, wert: { fehler: FEHLER } } : true })
}).on('close', () => process.exit(0))
