// Unity-Umstieg ohne Unity: Export von Häuserkampf und Motocross (tools/unity/export-*.mjs).
import { exportiere, veraltet } from '../tools/unity/export-haeuserkampf.mjs'
import * as moto from '../tools/unity/export-motocross.mjs'
let fail = 0
const winkelDiff = (a, b) => ((a - b + 540) % 360) - 180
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

// ---------- Motocross ----------
const X = await moto.exportiere(), st = X['strecke.json'], ge = st.gelaende, altX = moto.veraltet(X)
check(!altX.length, `Motocross-Daten passen zum Browser-Spiel${altX.length ? ` – veraltet: ${altX} → node tools/unity/export-motocross.mjs` : ''}`)
const hoehen = new Float32Array(new Uint8Array(X['gelaende-hoehe.bytes']).buffer)
check(hoehen.length === ge.spalten * ge.zeilen && hoehen.every(Number.isFinite), `Gelände ${ge.spalten} × ${ge.zeilen} Punkte, alle Höhen gültig`)
const hoehe = (x, z) => hoehen[Math.round((z - ge.ursprung[2]) / ge.raster) * ge.spalten + Math.round((x - ge.ursprung[0]) / ge.raster)]
// Zeilen und Achsen stimmen: die Mittellinie liegt auf der Höhenkarte, und jeder Punkt liegt in Blickrichtung vor dem letzten
const daneben = st.linie.filter((p) => Math.abs(hoehe(p.ort[0], p.ort[2]) - p.ort[1]) > 0.35).length
check(daneben < st.linie.length * 0.01, `Mittellinie liegt auf dem Gelände (${daneben} von ${st.linie.length} Punkten daneben)`)
check(st.linie.every((p, i) => { const n = st.linie[(i + 1) % st.linie.length], w = p.yaw * Math.PI / 180, dx = n.ort[0] - p.ort[0], dz = n.ort[2] - p.ort[2]; return (dx * Math.sin(w) + dz * Math.cos(w)) / Math.hypot(dx, dz) > 0.98 }), 'Blickrichtung zeigt entlang der Strecke, die Runde schließt sich')
const rechts = st.linie.find((p) => p.kurve > 0.01), rn = st.linie[st.linie.indexOf(rechts) + 3]
check(winkelDiff(rn.yaw, rechts.yaw) > 0, 'positive Kurve = Rechtskurve in Unity')
const spruenge = st.hindernisse.filter((h) => h.art === 'double')
check(spruenge.length >= 10 && spruenge.every((h) => h.tempo.mindestens < h.tempo.geplant && h.tempo.geplant < h.tempo.hoechstens && h.kante.ort[1] - h.start.ort[1] > h.rampe.hoehe * 0.6), `${spruenge.length} Sprünge mit Tempo-Fenster, Kanten liegen über dem Rampenfuß`)
check(X['motorrad.json'].regler.length >= 6 && X['motorrad.json'].regler.every((r) => Number.isFinite(r.wert) && r.wert >= r.min && r.wert <= r.max), 'Fahrwerte und Regler vollständig')

console.log(fail ? `FEHLER (${fail})` : 'ALLES OK')
process.exit(fail ? 1 : 0)
