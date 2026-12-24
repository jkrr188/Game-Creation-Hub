// Unreal-Umstieg ohne Unreal: Export des Häuserkampfs (tools/unreal/export-haeuserkampf.mjs) und Laptop-Prüfung (pruefen.sh).
import { execFileSync } from 'node:child_process'
import { chmodSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { exportiere, veraltet } from '../tools/unreal/export-haeuserkampf.mjs'
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

// ---------- 1. Export ----------
const D = await exportiere(), s = D['strasse-m1.json'], alt = veraltet(D)
check(!alt.length, `Dateien in unreal/ passen zum Browser-Spiel${alt.length ? ` – veraltet: ${alt} → node tools/unreal/export-haeuserkampf.mjs` : ''}`)
check(!JSON.stringify(D).includes('null,null') && s.haeuser.length > 30 && s.autos.length > 50 && s.laternen.length > 10, `Straße: ${s.haeuser.length} Häuser, ${s.autos.length} Autos, ${s.laternen.length} Laternen`)
check(s.haeuser.some((h) => h.begehbar && h.etagen >= 2), 'begehbare Häuser mit Obergeschoss')
check(s.gegner.length === 16 && ['a1', 'a2', 'konter'].every((t) => s.gegner.some((g) => g.gruppe === t)), `${s.gegner.length} Gegner in zwei Abschnitten und einem Gegenangriff`)
check(s.ziele.length === 4 && s.ziele.every((z) => z.ort?.every(Number.isFinite)), 'alle vier Ziele haben einen Ort')
// Achsen: der Spieler startet im Süden, schaut nach Norden (+X), die Ziele liegen der Reihe nach vor ihm
const xs = [s.start.ort[0], ...s.ziele.map((z) => z.ort[0])]
check(s.start.yaw === 0 && xs.every((x, i) => !i || x > xs[i - 1]), `Ziele liegen in Blickrichtung hintereinander (${xs.join(' → ')})`)
// Punkt im gedrehten Kasten (Unreal: Yaw dreht X nach Y; Länge entlang der Blickrichtung)
const imAuto = ([x, y], a) => { const w = a.yaw * Math.PI / 180, dx = x - a.ort[0], dy = y - a.ort[1]; return Math.abs(dx * Math.cos(w) + dy * Math.sin(w)) < a.laenge / 2 && Math.abs(-dx * Math.sin(w) + dy * Math.cos(w)) < a.breite / 2 }
const drin = [s.start, ...s.gegner].filter((p) => s.autos.some((a) => imAuto(p.ort, a)))
check(!drin.length, 'niemand steht in einem Auto')
// Häuser stehen neben der Fahrbahn, und ihre Front (Blickrichtung) zeigt zur nächsten Straße hin
const abstand = ([x, y], t) => { const l = t.von[0] !== t.bis[0]; return Math.abs(l ? y - t.von[1] : x - t.von[0]) + Math.max(0, Math.min(t.von[+!l], t.bis[+!l]) - (l ? x : y), (l ? x : y) - Math.max(t.von[+!l], t.bis[+!l])) }
const nah = (p) => Math.min(...s.strassen.map((t) => abstand(p, t)))
const falsch = s.haeuser.filter((h) => { const w = h.yaw * Math.PI / 180, r = h.tiefe / 2 + 300; return nah([h.ort[0] + Math.cos(w) * r, h.ort[1] + Math.sin(w) * r]) >= nah([h.ort[0] - Math.cos(w) * r, h.ort[1] - Math.sin(w) * r]) })
check(!falsch.length, `Hausfronten zeigen zur Straße${falsch.length ? ` – ${falsch.length} falsch herum` : ''}`)
check(D['waffen.json'].length === 9 && D['waffen.json'].every((w) => w.Name && w.dmg > 0) && D['missionen.json'].length === 6, 'neun Waffen, sechs Missionen')

// ---------- 2. Laptop-Prüfung mit gestellten Geräten ----------
const T = mkdtempSync(join(tmpdir(), 'unreal-test-'))
try {
  const bin = join(T, 'bin'), leer = join(T, 'leer'); mkdirSync(bin); mkdirSync(leer)
  const prog = (n, text) => { writeFileSync(join(bin, n), '#!/bin/sh\n' + text + '\n'); chmodSync(join(bin, n), 0o755) }
  writeFileSync(join(T, 'os'), 'PRETTY_NAME="Ubuntu 22.04.5 LTS"\n'); writeFileSync(join(T, 'mem'), 'MemTotal:       32560000 kB\n')
  const lauf = ({ gpu, gb = 400, ordner = leer }) => {
    prog('nvidia-smi', gpu ? `echo "${gpu}"` : 'exit 9'); prog('df', `printf 'Kopf\\nx 1 1 ${gb}000000 1%% /\\n'`); prog('getconf', 'echo "glibc 2.35"')
    try { return [0, execFileSync('bash', ['tools/unreal/pruefen.sh'], { encoding: 'utf8', env: { ...process.env, PATH: `${bin}:${process.env.PATH}`, HOME: leer, OS_RELEASE: join(T, 'os'), MEMINFO: join(T, 'mem'), UNREAL_ORDNER: ordner, XDG_SESSION_TYPE: 'x11' } })] } catch (e) { return [e.status, e.stdout] }
  }
  const RTX = 'NVIDIA GeForce RTX 4060 Laptop GPU, 580.159.03, 8188'
  let [c, o] = lauf({ gpu: RTX }); check(c === 0 && /passt für Unreal/.test(o) && /noch nicht heruntergeladen/.test(o), 'RTX 4060, 32 GB, 400 GB frei: passt')
  ;[c, o] = lauf({ gpu: RTX.replace('580.159.03', '535.10') }); check(c === 1 && /zu alt/.test(o), 'alter Treiber wird gemeldet')
  ;[c, o] = lauf({ gpu: RTX, gb: 60 }); check(c === 1 && /Freier Platz 60 GB/.test(o), 'zu wenig Platz wird gemeldet')
  ;[c, o] = lauf({}); check(c === 1 && /antwortet nicht/.test(o), 'fehlender Treiber wird gemeldet')
  const e = join(T, 'ue/Engine/Binaries/Linux'); mkdirSync(e, { recursive: true }); writeFileSync(join(e, 'UnrealEditor'), '')
  ;[c, o] = lauf({ gpu: RTX, ordner: T }); check(c === 0 && /Unreal gefunden/.test(o), 'entpacktes Unreal wird gefunden')
} finally { rmSync(T, { recursive: true, force: true }) }
console.log(fail ? `FEHLER (${fail})` : 'ALLES OK')
process.exit(fail ? 1 : 0)
