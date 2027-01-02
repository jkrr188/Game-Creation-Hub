// Spieldaten in unity/GameCreationHub/Assets/Daten: Straßen, Häuser, Ziele, Gegner und Waffen passen zusammen, dazu die Pfade in spiel.json. Ohne Unity.
import { existsSync, readFileSync, readdirSync } from 'node:fs'
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

const DATEN = new URL('../unity/GameCreationHub/Assets/Daten/', import.meta.url)
const D = Object.fromEntries(readdirSync(new URL('haeuserkampf/', DATEN)).filter((f) => f.endsWith('.json')).map((f) => [f, JSON.parse(readFileSync(new URL('haeuserkampf/' + f, DATEN), 'utf8'))])), s = D['strasse-m1.json']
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
// Die übrigen Einsätze: jeder Ort eines Ziels ist da, Gegner stehen frei, die Häuser haben Räume, Treppe, Türen und Möbel
for (const datei of ['m2', 'm3', 'm4', 'm5', 'm6', 's1', 's2', 's3']) {
  const d = D[`strasse-${datei}.json`], fehlt = d.ziele.filter((z) => z.typ !== 'ausschalten' && z.typ !== 'zeit' && z.id !== 'combo' && !z.ort).map((z) => z.id)
  const klemmt = d.gegner.filter((e) => d.autos.some((a) => { const dx = e.ort[0] - a.ort[0], dz = e.ort[2] - a.ort[2], w = a.yaw * Math.PI / 180; return e.ort[1] < 1 && Math.abs(dx * Math.cos(w) - dz * Math.sin(w)) < a.breite / 2 && Math.abs(dx * Math.sin(w) + dz * Math.cos(w)) < a.laenge / 2 }))
  const innen = d.haeuser.filter((h) => h.innen).map((h) => h.innen)
  check(!fehlt.length && !klemmt.length && Object.keys(d.orte).length > 0 && d.gegner.length >= 10, `${datei}: ${Object.keys(d.orte).join(', ')} · ${d.gegner.length} Gegner${fehlt.length ? ` – ohne Ort: ${fehlt}` : ''}${klemmt.length ? ` – ${klemmt.length} im Auto` : ''}`)
  check(innen.length > 0 && innen.every((q) => q.raeume.length >= 10 && q.treppe && q.moebel.length > 40 && q.waende.some((w) => w.oeffnungen.some((o) => o.art === 'haustuer'))), `${datei}: ${innen.length} Häuser von innen, ${innen.reduce((n, q) => n + q.moebel.length, 0)} Möbel`)
}
check(D['waffen.json'].length >= 9 && new Set(D['waffen.json'].map((w) => w.Name)).size === D['waffen.json'].length && D['waffen.json'].every((w) => w.Name && w.dmg > 0) && D['missionen.json'].length === 6, `${D['waffen.json'].length} Waffen (mindestens neun), sechs Missionen`)
// Menschen hinter den Uniformen: genug für eine Kampagne ohne Wiederholung, jeder Satz kurz und passend zu jedem Namen
{
  const m = D['menschen.json'], SOLL = { vornamen: 70, nachnamen: 90, saetze: 130, anrufe: 14, plausch: 24, trauer: 12, aufgeben: 12, flehen: 14, sterben: 20, danke: 6, vorwurf: 4 }, MAX = { saetze: 75, plausch: 60, trauer: 60, aufgeben: 60, flehen: 60, sterben: 30, danke: 40 }
  const cs = readFileSync(new URL('../Basis/Kampf/Menschen.cs', DATEN), 'utf8'), fehler = []
  for (const k of [...Object.keys(m), ...Object.values(m.feste).flatMap(Object.keys)]) if (!new RegExp(`\\b${k} = `).test(cs) && k !== 'alter') fehler.push(`Feld ${k} fehlt in Menschen.cs`)
  for (const [k, n] of Object.entries(SOLL)) {
    const l = m[k] ?? [], texte = l.map((x) => x.text ?? x)
    if (l.length < n) fehler.push(`${k}: nur ${l.length} statt ${n}`)
    if (new Set(texte.map((x) => x.toLowerCase())).size < l.length) fehler.push(`${k}: doppelt`)
    fehler.push(...texte.filter((x) => !x.trim() || x !== x.trim() || x.length > (MAX[k] ?? 100)).map((x) => `${k}: leer oder zu lang „${x}“`))
  }
  fehler.push(...m.saetze.filter((x) => /(?<!\p{L})(er|sie|ihn|ihm|ihre?[mnrs]?|seine?[mnrs]?)(?!\p{L})/iu.test(x)).map((x) => `nicht geschlechtsneutral „${x}“`))
  if (!m.trauer.every((x) => x.includes('{name}'))) fehler.push('trauer ohne {name}')
  for (const t of ['offizier1', 'offizier2', 'offizier3']) if (!(m.feste[t]?.vorname && m.feste[t].satz && m.feste[t].alter > 18) || !D['missionen.json'][4].ziele.some((z) => z.tag === t && z.text.includes(m.feste[t].nachname))) fehler.push(`${t} passt nicht zu Mission 5`)
  if (!m.vorwurf.every((v) => ['Mara', 'Tilo'].includes(v.wer)) || m.vorwurf.at(-1).text !== '…') fehler.push('vorwurf: Mara und Tilo, am Ende Schweigen')
  check(!fehler.length, `Menschen: ${m.vornamen.length} × ${m.nachnamen.length} Namen, ${m.saetze.length} Sätze${fehler.length ? ' – ' + fehler.join(' · ') : ''}`)
}

for (const d of ['nachtflut', 'sternensprung', 'strassenrausch']) {
  const leer = readdirSync(new URL(d + '/', DATEN)).filter((f) => f.endsWith('.json')).filter((f) => { try { const j = JSON.parse(readFileSync(new URL(`${d}/${f}`, DATEN), 'utf8')); return !j || !Object.keys(j).length } catch { return true } })
  check(!leer.length, `${d}: Daten lesbar${leer.length ? ' – kaputt: ' + leer : ''}`)
}

// Motocross: werte.json (Hub) und REGLER (Motocross.cs) meinen dieselben Regler mit denselben Standardwerten wie MotorradWerte
{
  const S = 'unity/GameCreationHub/Assets/Spiele/motocross/', lies = (f) => readFileSync(new URL('../' + S + f, import.meta.url), 'utf8')
  const std = Object.fromEntries([...lies('Laufzeit/Strecke.cs').match(/class MotorradWerte\s*\{\s*public float ([^;]+);/)[1].matchAll(/(\w+) = ([\d.]+)f?/g)].map(([, k, v]) => [k, +v]))
  const code = Object.fromEntries([...lies('Laufzeit/Motocross.cs').matchAll(/key = "([\w.]+)".*?faktor = ([\d.]+)f?, hol = w => w\.(\w+)/g)].map(([, key, f, feld]) => [key, std[feld] * f]))
  const hub = JSON.parse(lies('werte.json')).regler, falschW = hub.filter((r) => !(Math.abs(code[r.key] - r.wert) < 1e-6) || r.wert < r.min || r.wert > r.max)
  check(hub.length === 12 && Object.keys(code).length === 12 && !falschW.length, `Motocross: ${hub.length} Hub-Regler passen zum Spiel${falschW.length ? ' – falsch: ' + falschW.map((r) => r.key) : ''}`)
}

// spiel.json: Was „nur“ und „quellen“ nennen, gibt es (ab Spielordner, mit „Assets/Daten/“ davor ab Projektordner), sonst löst eine Änderung nie einen Bau aus.
// Die .unity-Szenen entstehen erst beim Bau und fehlen im Repo
{
  const PROJEKT = new URL('../unity/GameCreationHub/', import.meta.url), SPIELE = new URL('Assets/Spiele/', PROJEKT)
  for (const spiel of readdirSync(SPIELE).filter((f) => existsSync(new URL(f + '/spiel.json', SPIELE)))) {
    const ordner = new URL(spiel + '/', SPIELE), j = JSON.parse(readFileSync(new URL('spiel.json', ordner), 'utf8')), szenen = j.szenen ?? [], ids = szenen.map((s) => s.id)
    const da = (f) => typeof f === 'string' && !f.startsWith('/') && !f.split('/').includes('..') && existsSync(new URL(f, f.startsWith('Assets/Daten/') ? PROJEKT : ordner))
    const dateien = [...(j.quellen ?? []), ...szenen.flatMap((s) => s.nur ?? [])], fehlt = dateien.filter((f) => !da(f))
    const krumm = szenen.filter((s, i) => !/^[a-z0-9][a-z0-9-]{0,40}$/.test(s.id) || ids.indexOf(s.id) !== i || szenen.findIndex((x) => x.szene === s.szene) !== i || !s.szene?.startsWith(`Assets/Spiele/${spiel}/`) || !s.szene.endsWith('.unity')).map((s) => s.id)
    check(!fehlt.length && !krumm.length && (!szenen.length || szenen.some((s) => s.szene === j.szene)), `${spiel}: ${dateien.length} Quellen, ${szenen.length || 1} Szene${szenen.length > 1 ? 'n' : ''}${fehlt.length ? ' – gibt es nicht: ' + fehlt.join(', ') : ''}${krumm.length ? ' – Kennung oder Pfad doppelt oder falsch: ' + krumm.join(', ') : ''}`)
  }
}

console.log(fail ? `FEHLER (${fail})` : 'ALLES OK')
process.exit(fail ? 1 : 0)
