// Unity-Umstieg ohne Unity: Export des Häuserkampfs (tools/unity/export-haeuserkampf.mjs).
import { readFileSync } from 'node:fs'
import { exportiere, veraltet } from '../tools/unity/export-haeuserkampf.mjs'
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

const D = await exportiere(), s = D['strasse-m1.json'], alt = veraltet(D)
check(!alt.length, `Dateien in unity/ passen zum Browser-Spiel${alt.length ? ` – veraltet: ${alt} → node tools/unity/export-haeuserkampf.mjs` : ''}`)
check(!JSON.stringify(D).includes('null,null') && s.haeuser.length > 30 && s.autos.length > 50 && s.laternen.length > 10, `Straße: ${s.haeuser.length} Häuser, ${s.autos.length} Autos, ${s.laternen.length} Laternen`)
check(s.haeuser.some((h) => h.begehbar && h.etagen >= 2), 'begehbare Häuser mit Obergeschoss')
check(s.gegner.length === 16 && ['a1', 'a2', 'konter'].every((t) => s.gegner.some((g) => g.gruppe === t)), `${s.gegner.length} Gegner in zwei Abschnitten und einem Gegenangriff`)
check(s.ziele.length === 4 && s.ziele.every((z) => z.ort?.every(Number.isFinite)), 'alle vier Ziele haben einen Ort')
// Achsen: der Spieler startet im Süden, schaut nach Norden (+Z), die Ziele liegen der Reihe nach vor ihm
const zs = [s.start.ort[2], ...s.ziele.map((z) => z.ort[2])]
check(s.start.yaw === 0 && zs.every((z, i) => !i || z > zs[i - 1]), `Ziele liegen in Blickrichtung hintereinander (${zs.join(' → ')})`)
// Punkt im gedrehten Kasten (Unity: Drehung um Y dreht Z nach X; Länge entlang der Blickrichtung)
const imAuto = ([ost, , nord], a) => { const w = a.yaw * Math.PI / 180, dx = nord - a.ort[2], dy = ost - a.ort[0]; return Math.abs(dx * Math.cos(w) + dy * Math.sin(w)) < a.laenge / 2 && Math.abs(-dx * Math.sin(w) + dy * Math.cos(w)) < a.breite / 2 }
const drin = [s.start, ...s.gegner].filter((p) => s.autos.some((a) => imAuto(p.ort, a)))
check(!drin.length, 'niemand steht in einem Auto')
// Häuser stehen neben der Fahrbahn, und ihre Front (Blickrichtung) zeigt zur nächsten Straße hin
const abstand = ([x, , z], t) => { const l = t.von[0] === t.bis[0], k = l ? 2 : 0, p = l ? z : x; return Math.abs(l ? x - t.von[0] : z - t.von[2]) + Math.max(0, Math.min(t.von[k], t.bis[k]) - p, p - Math.max(t.von[k], t.bis[k])) } // l = Längsstraße (Nord–Süd)
const nah = (p) => Math.min(...s.strassen.map((t) => abstand(p, t)))
const falsch = s.haeuser.filter((h) => { const w = h.yaw * Math.PI / 180, r = h.tiefe / 2 + 3; return nah([h.ort[0] + Math.sin(w) * r, 0, h.ort[2] + Math.cos(w) * r]) >= nah([h.ort[0] - Math.sin(w) * r, 0, h.ort[2] - Math.cos(w) * r]) })
check(!falsch.length, `Hausfronten zeigen zur Straße${falsch.length ? ` – ${falsch.length} falsch herum` : ''}`)
check(D['waffen.json'].length === 9 && D['waffen.json'].every((w) => w.Name && w.dmg > 0) && D['missionen.json'].length === 6, 'neun Waffen, sechs Missionen')

// Motocross: werte.json (Hub) und REGLER (Motocross.cs) meinen dieselben Regler mit denselben Standardwerten wie MotorradWerte
{
  const S = 'unity/GameCreationHub/Assets/Spiele/motocross/', lies = (f) => readFileSync(new URL('../' + S + f, import.meta.url), 'utf8')
  const std = Object.fromEntries([...lies('Laufzeit/Strecke.cs').match(/class MotorradWerte\s*\{\s*public float ([^;]+);/)[1].matchAll(/(\w+) = ([\d.]+)f?/g)].map(([, k, v]) => [k, +v]))
  const code = Object.fromEntries([...lies('Laufzeit/Motocross.cs').matchAll(/key = "([\w.]+)".*?faktor = ([\d.]+)f?, hol = w => w\.(\w+)/g)].map(([, key, f, feld]) => [key, std[feld] * f]))
  const hub = JSON.parse(lies('werte.json')).regler, falschW = hub.filter((r) => !(Math.abs(code[r.key] - r.wert) < 1e-6) || r.wert < r.min || r.wert > r.max)
  check(hub.length === 10 && Object.keys(code).length === 10 && !falschW.length, `Motocross: ${hub.length} Hub-Regler passen zum Spiel${falschW.length ? ' – falsch: ' + falschW.map((r) => r.key) : ''}`)
}

console.log(fail ? `FEHLER (${fail})` : 'ALLES OK')
process.exit(fail ? 1 : 0)
