// Taktik ohne Browser: Rollen im Trupp, Deckungswert, Trefferchance, Granaten-Entscheid, Wurfbahn und die Wegpunkte
// eines (auch gedrehten) Hauses (src/kit/foot/taktik.js – reine Rechnung, kein three).
import { rollen, deckungsWert, trefferChance, willGranate, wurf, hausKnoten } from '../src/kit/foot/taktik.js'
import { grundriss } from '../src/kit/bau/plan.js'
import { createNetz } from '../src/kit/wegenetz.js'

const t0 = performance.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const mann = (x, z, o = {}) => ({ pos: { x, z }, hp: 100, maxHp: 100, sees: true, typ: 'soldat', ...o })
const zaehle = (m, r) => [...m.values()].filter(v => v === r).length

// --- Rollen -----------------------------------------------------------------------------------------------------
{
  const sp = { spieler: { x: 0, z: 0 } }
  for (const n of [3, 4, 5, 8]) {
    const trupp = Array.from({ length: n }, (_, i) => mann(-6 + i * 3, 25 + (i % 2) * 2))
    const m = rollen(trupp, sp)
    check(m.size === n && zaehle(m, 'flanke') >= 1 && zaehle(m, 'feuer') === 1, `Rollen: ${n} Mann → ${zaehle(m, 'feuer')} Feuer, ${zaehle(m, 'flanke')} Flanke, ${zaehle(m, 'vor')} vor`)
  }
  const fuenf = rollen(Array.from({ length: 5 }, (_, i) => mann(i * 3, 20)), sp)
  check(zaehle(fuenf, 'flanke') === 2, 'Rollen: ab fünf Mann flankieren zwei')
  const zwei = rollen([mann(0, 20), mann(3, 22)], sp)
  check(zaehle(zwei, 'feuer') === 1 && zaehle(zwei, 'vor') === 1 && zaehle(zwei, 'flanke') === 0, 'Rollen: zu zweit hält einer nieder, einer rückt vor')
  const einer = mann(0, 20)
  check(rollen([einer], sp).get(einer) === 'vor', 'Rollen: allein rückt er vor')
  const wund = mann(0, 20, { hp: 25 }), trupp = [wund, mann(4, 20), mann(8, 20), mann(-9, 22)]
  const m = rollen(trupp, sp)
  check(m.get(wund) === 'halten' && zaehle(m, 'flanke') === 1, 'Rollen: unter 30 % Leben hält er sich zurück, die anderen teilen sich neu')
  const schwer = mann(0, 22, { typ: 'schwer' }), aussen = mann(14, 22), t2 = [schwer, aussen, mann(2, 24), mann(-2, 24)]
  const m2 = rollen(t2, sp)
  check(m2.get(schwer) === 'feuer' && m2.get(aussen) === 'flanke', 'Rollen: der Schwere hält nieder, der Äußerste flankiert')
  const blind = mann(0, 22, { sees: false }), sieht = mann(3, 30), m3 = rollen([blind, sieht, mann(8, 26, { sees: false })], sp)
  check(m3.get(sieht) === 'feuer', 'Rollen: nieder hält, wer den Spieler sieht')
  const out = new Map([['alt', 1]])
  check(rollen(t2, sp, out) === out && !out.has('alt') && out.size === 4, 'Rollen: übergebene Map wird geleert und wiederverwendet')
  check(JSON.stringify([...rollen(t2, sp).values()]) === JSON.stringify([...rollen(t2, sp).values()]), 'Rollen: gleiche Lage, gleiche Verteilung')
}

// --- Deckung ----------------------------------------------------------------------------------------------------
{
  // Spieler bei z = 0, Gegner bei z = 20. Block bei z = 12: der Punkt dahinter (z = 12,8) zeigt mit n = +z vom Spieler weg.
  const lage = { von: { x: 0, y: 0, z: 20 }, spieler: { x: 0, z: 0 }, ich: {}, zeit: 10 }
  const gedeckt = { x: 0, y: 0, z: 12.8, nx: 0, nz: 1 }, offen = { x: 0, y: 0, z: 11.2, nx: 0, nz: -1 }
  check(deckungsWert(gedeckt, lage) > -Infinity && deckungsWert(offen, lage) === -Infinity, 'Deckung: nur die dem Spieler abgewandte Seite zählt')
  const schraeg = { x: 5, y: 0, z: 13, nx: 0.6, nz: 0.8 }
  check(deckungsWert(gedeckt, lage) > deckungsWert(schraeg, lage), 'Deckung: gerade hinter dem Block ist besser als schräg daneben')
  const besetzt = { ...gedeckt, used: { alive: true } }
  check(deckungsWert(besetzt, lage) === -Infinity && deckungsWert({ ...gedeckt, used: lage.ich }, lage) > -Infinity, 'Deckung: besetzte Punkte fallen weg, der eigene bleibt')
  check(deckungsWert({ ...gedeckt, used: { alive: false } }, lage) > -Infinity, 'Deckung: ein Gefallener gibt den Punkt frei')
  check(deckungsWert({ ...gedeckt, blockT: 20 }, lage) === -Infinity && deckungsWert({ ...gedeckt, blockT: 5 }, lage) > -Infinity, 'Deckung: gesperrte Punkte fallen bis zum Ablauf weg')
  check(deckungsWert({ ...gedeckt, y: 3 }, lage) === -Infinity, 'Deckung: andere Etage fällt weg')
  check(deckungsWert({ ...gedeckt, z: 4 }, lage) === -Infinity && deckungsWert({ ...gedeckt, z: 4.5, x: 3 }, lage) === -Infinity, 'Deckung: zu weit weg oder zu nah am Spieler fällt weg')
  const nah = { x: 0, y: 0, z: 17, nx: 0, nz: 1 }, vorn = { x: 0, y: 0, z: 9, nx: 0, nz: 1 }
  check(deckungsWert(nah, lage) > deckungsWert(vorn, lage), 'Deckung: ohne Auftrag gewinnt der kürzere Weg')
  check(deckungsWert(vorn, { ...lage, vor: true }) > deckungsWert(nah, { ...lage, vor: true }), 'Deckung: beim Vorrücken gewinnt der Punkt näher am Spieler')
  const hinten = { x: 0, y: 0, z: 27, nx: 0, nz: 1 }
  check(deckungsWert(hinten, { ...lage, zurueck: true }) > deckungsWert(vorn, { ...lage, zurueck: true }), 'Deckung: beim Rückzug gewinnt der Punkt weiter weg')
}

// --- Trefferchance ----------------------------------------------------------------------------------------------
{
  const basis = { dist: 20, quer: 0, deckung: 0, supp: false, genau: 0.5, salve: 2 }
  check(trefferChance({ ...basis, salve: 0 }) === 0 && trefferChance({ ...basis, salve: 0, dist: 2, genau: 5 }) === 0, 'Treffer: die erste Salve trifft nie')
  check(trefferChance({ ...basis, salve: 1 }) > 0 && trefferChance({ ...basis, salve: 1 }) < trefferChance(basis), 'Treffer: die zweite Salve trifft seltener als die dritte')
  let mono = true, streng = false
  for (let d = 0, alt = 2; d <= 120; d += 2) { const p = trefferChance({ ...basis, dist: d }); if (p > alt) mono = false; if (p < alt && alt <= 1) streng = true; alt = p }
  check(mono && streng, 'Treffer: fällt mit der Entfernung, steigt nie')
  mono = true
  for (let q = 0, alt = 2; q <= 12; q += 0.5) { const p = trefferChance({ ...basis, quer: q }); if (p >= alt) mono = false; alt = p }
  check(mono, 'Treffer: fällt streng mit dem Tempo quer zur Schusslinie')
  check(trefferChance({ ...basis, quer: 6 }) < trefferChance(basis) * 0.5, `Treffer: Sprint quer halbiert mehr als die Chance (${trefferChance({ ...basis, quer: 6 }).toFixed(2)} statt ${trefferChance(basis).toFixed(2)})`)
  check(trefferChance({ ...basis, quer: 10 }) < trefferChance({ ...basis, quer: 6 }), 'Treffer: Rutschen (noch mehr Tempo) senkt weiter')
  check(trefferChance({ ...basis, deckung: 0.6 }) < trefferChance(basis) && trefferChance({ ...basis, deckung: 1 }) < trefferChance({ ...basis, deckung: 0.6 }), 'Treffer: Deckung senkt die Chance')
  check(trefferChance({ ...basis, supp: true }) === trefferChance(basis) / 2, 'Treffer: unter Feuer zielt der Schütze halb so gut')
  let grenzen = true
  for (const g of [0, 0.3, 1, 9]) for (const d of [0, 5, 500]) { const p = trefferChance({ ...basis, genau: g, dist: d }); if (!(p >= 0 && p <= 0.95)) grenzen = false }
  check(grenzen && trefferChance() > 0, 'Treffer: bleibt zwischen 0 und 0,95, auch ohne Angaben')
}

// --- Granate und Wurfbahn ---------------------------------------------------------------------------------------
{
  const ja = { sekInDeckung: 5, dist: 18, bahnFrei: true, sperre: false }
  check(willGranate(ja) === true, 'Granate: über 4 s in Deckung, freie Bahn, keine Sperre → Wurf')
  check(willGranate({ ...ja, sperre: true }) === false, 'Granate: Sperre verhindert den Wurf')
  check(willGranate({ ...ja, sekInDeckung: 4 }) === false && willGranate({ ...ja, sekInDeckung: 4.1 }) === true, 'Granate: erst nach mehr als 4 s')
  check(willGranate({ ...ja, bahnFrei: false }) === false, 'Granate: nicht gegen eine Wand')
  check(willGranate({ ...ja, dist: 5 }) === false && willGranate({ ...ja, dist: 40 }) === false && willGranate() === false, 'Granate: nicht zu nah, nicht zu weit, nicht ohne Angaben')
  // Wurfbahn: nach t Sekunden mit Schwerkraft genau am Ziel
  const t = 1.4, [vx, vy, vz] = wurf(12, -1.5, 9, t)
  const x = vx * t, y = vy * t - 0.5 * 9.81 * t * t, z = vz * t
  check(Math.abs(x - 12) < 1e-9 && Math.abs(y + 1.5) < 1e-9 && Math.abs(z - 9) < 1e-9, 'Wurf: Bahn endet nach der Flugzeit am Ziel')
  const out = [0, 0, 0]
  check(wurf(1, 0, 0, 1, out) === out && out[1] > 4.9, 'Wurf: füllt das übergebene Feld')
}

// --- Wegpunkte eines Hauses -------------------------------------------------------------------------------------
{
  const plan = grundriss({ w: 11, d: 10, etagen: 2, seed: 3 })
  const gerade = hausKnoten(plan, { x: 0, y: 0, z: 0, yaw: 0 })
  const tueren = plan.walls.flatMap(w => w.openings.filter(o => ['tuer', 'haustuer', 'durchgang'].includes(o.kind))).length
  const raeume = plan.rooms.filter(r => r.name !== 'Treppenhaus').length
  check(gerade.knoten.length === raeume + 2 * tueren + 4 && gerade.kanten.length === tueren + 3, `Haus: ${gerade.knoten.length} Knoten (Räume, je Tür zwei, Treppe vier), ${gerade.kanten.length} feste Kanten`)
  const vor = gerade.knoten.filter(k => k.tag === 'vortuer')
  check(vor.length === 1 && vor[0].z > plan.d / 2 + 0.7 && vor[0].z < plan.d / 2 + 0.9 && Math.abs(vor[0].x - plan.entrance.x) < 1e-9 && vor[0].y === 0, 'Haus: ein Punkt 0,8 m vor der Haustür, draußen')
  const lang = ([a, b], k) => Math.hypot(k[a].x - k[b].x, k[a].y - k[b].y, k[a].z - k[b].z)
  check(gerade.kanten.every(e => lang(e, gerade.knoten) < 4), 'Haus: feste Kanten sind kurz (durch die Tür, einen Treppenlauf hoch)')
  const tr = gerade.knoten.filter(k => k.tag === 'treppe'), ys = tr.map(k => k.y)
  check(JSON.stringify(ys) === JSON.stringify([0, plan.H / 2, plan.H / 2, plan.H]), 'Haus: Treppe mit Fuß, zwei Podest-Punkten und Kopf auf der nächsten Etage')
  check(tr[0].z > plan.stair.zt && tr[3].z > plan.stair.zt && tr[1].z < plan.stair.zt - 2 && Math.abs(tr[0].x - tr[1].x) < 1e-9 && Math.abs(tr[2].x - tr[3].x) < 1e-9 && tr[0].x < tr[3].x, 'Haus: Fuß und Kopf liegen im Flur, die Läufe gerade dazwischen')
  // Jeder Raum hängt über Türen, Flur und Treppe am Punkt vor der Haustür, wenn nahe Punkte auf einer Etage verbunden werden
  const verbunden = hk => {
    const n = createNetz(), ids = hk.knoten.map(k => n.knoten(k.x, k.y, k.z, k.tag))
    for (const [a, b] of hk.kanten) n.kante(ids[a], ids[b])
    // Ersatz für die Sichtprüfung der Laufzeit: Punkte derselben Etage im selben Raum oder Flur liegen unter 6,5 m auseinander
    hk.knoten.forEach((p, i) => hk.knoten.forEach((q, j) => { if (i < j && Math.abs(p.y - q.y) < 0.1 && Math.hypot(p.x - q.x, p.z - q.z) < 6.5 && !hk.kanten.some(([a, b]) => (a === i && b === j) || (a === j && b === i))) n.kante(ids[i], ids[j]) }))
    const start = ids[hk.knoten.findIndex(k => k.tag === 'vortuer')]
    return hk.knoten.every((k, i) => n.weg(start, ids[i]))
  }
  check(verbunden(gerade), 'Haus: vom Punkt vor der Haustür ist jeder Knoten erreichbar, auch im Obergeschoss')
  const zu = hausKnoten(plan, {}, { zu: true })
  check(zu.kanten.length === gerade.kanten.length - 1 && zu.knoten.length === gerade.knoten.length, 'Haus: abgeschlossene Haustür nimmt genau die Kante durch die Haustür weg')

  // Gedrehtes und verschobenes Haus: dieselben Punkte, starr mitgedreht (Abstände bleiben, Höhe + y)
  const lage = { x: 40, y: 0.15, z: -25, yaw: Math.PI / 2 }
  const gedreht = hausKnoten(plan, lage)
  let starr = gedreht.knoten.length === gerade.knoten.length
  for (let i = 0; i < gerade.knoten.length && starr; i++) for (let j = 0; j < i; j++) {
    const a = gerade.knoten, b = gedreht.knoten
    if (Math.abs(Math.hypot(a[i].x - a[j].x, a[i].z - a[j].z) - Math.hypot(b[i].x - b[j].x, b[i].z - b[j].z)) > 1e-9 || Math.abs(b[i].y - a[i].y - 0.15) > 1e-9) { starr = false; break }
  }
  check(starr, 'Gedrehtes Haus: alle Abstände bleiben, die Höhe wandert mit')
  // Bei yaw = 90° zeigt die Hausfront (lokal +z) nach Welt +x – wie Colliders.pt im Bau-Kit: x' = x + lx·cos + lz·sin, z' = z − lx·sin + lz·cos
  const v = gedreht.knoten.find(k => k.tag === 'vortuer'), l = vor[0]
  check(Math.abs(v.x - (40 + l.z)) < 1e-9 && Math.abs(v.z - (-25 - l.x)) < 1e-9, `Gedrehtes Haus: der Punkt vor der Haustür liegt vor der gedrehten Front (${v.x.toFixed(2)} / ${v.z.toFixed(2)})`)
  // Die zwei Punkte einer Tür stehen quer zur gedrehten Wand: Innentür in einer Flurwand (lokal entlang z) → Welt entlang x
  const flurwand = plan.walls.find(w => w.axis === 'z' && !w.aussen && w.etage === 0 && w.openings.some(o => o.kind === 'tuer'))
  const op = flurwand.openings.find(o => o.kind === 'tuer')
  const paar = gedreht.kanten.map(([a, b]) => [gedreht.knoten[a], gedreht.knoten[b]]).find(([a, b]) => a.tag === 'tuer' && a.etage === 0 && Math.abs((a.z + b.z) / 2 - (-25 - flurwand.c)) < 1e-6 && Math.abs((a.x + b.x) / 2 - (40 + op.at)) < 1e-6)
  check(!!paar && Math.abs(paar[0].x - paar[1].x) < 1e-9 && Math.abs(Math.abs(paar[0].z - paar[1].z) - (flurwand.t + 1.6)) < 1e-9, 'Gedrehtes Haus: Türpunkte liegen 0,8 m vor und hinter der gedrehten Wand')
  check(verbunden(gedreht), 'Gedrehtes Haus: weiterhin alles erreichbar')
  const eins = hausKnoten(grundriss({ etagen: 1, seed: 5 }), {})
  check(!eins.knoten.some(k => k.tag === 'treppe') && eins.knoten.some(k => k.tag === 'vortuer'), 'Haus mit einer Etage: keine Treppenpunkte')
  const drei = hausKnoten(grundriss({ etagen: 3, seed: 9 }), {})
  check(drei.knoten.filter(k => k.tag === 'treppe').length === 8 && Math.max(...drei.knoten.map(k => k.y)) === 6, 'Haus mit drei Etagen: zwei Treppen übereinander')
}

const ms = performance.now() - t0
check(ms < 1000, `Laufzeit ${ms.toFixed(0)} ms (unter 1 s)`)
console.log(fail ? `\n${fail} Fehler` : '\nTaktik: alles in Ordnung')
process.exit(fail ? 1 : 0)
