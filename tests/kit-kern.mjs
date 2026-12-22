// Kit-Kern ohne Browser: Speicher, Fortschritt, Missionen, Wertung, Menü, Wegenetz (src/kit/speicher.js, mission.js, menue.js, wegenetz.js).
import { readFileSync } from 'node:fs'
import { createSpeicher, createFortschritt } from '../src/kit/speicher.js'
import { defineKampagne, missionSpec, createMission, werte, GRUND_TEXT } from '../src/kit/mission.js'
import { createNetz } from '../src/kit/wegenetz.js'
import { createMenue, menueWorte } from '../src/kit/menue.js'

const t0 = performance.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const wirft = fn => { try { fn(); return '' } catch (e) { return e.message || 'Fehler' } }
const DT = 1 / 60

// --- localStorage-Attrappen -------------------------------------------------------------------------------------
const setzeSpeicher = wert => Object.defineProperty(globalThis, 'localStorage', { value: wert, configurable: true, writable: true })
function attrappe(start = {}) {
  const m = new Map(Object.entries(start))
  return { m, getItem: k => (m.has(k) ? m.get(k) : null), setItem: (k, v) => { m.set(k, String(v)) }, removeItem: k => { m.delete(k) } }
}

// --- Speicher ---------------------------------------------------------------------------------------------------
{
  const ls = attrappe({ 'spielwerk-rekord:probe:zeit': '93.2', 'spielwerk-schrank:probe': '{"w":1}', 'spielwerk-tune:probe': '{}' })
  setzeSpeicher(ls)
  const sp = createSpeicher('probe')
  check(sp.get('a.b', 7) === 7 && JSON.stringify(sp.alles()) === '{"v":1}', 'Speicher: leer liefert Ersatzwert und { v }')
  check(sp.set('a.b', { c: [1, 2] }) === true && sp.get('a.b.c')[1] === 2, 'Speicher: set/get über Pfad')
  check(JSON.parse(ls.m.get('spielwerk-save:probe')).v === 1 && ls.m.size === 4, 'Speicher: ein Objekt unter spielwerk-save:<slug> mit v')
  check(ls.m.get('spielwerk-rekord:probe:zeit') === '93.2' && ls.m.get('spielwerk-schrank:probe') === '{"w":1}' && ls.m.get('spielwerk-tune:probe') === '{}', 'Speicher: rekord, schrank, tune unberührt')
  const kop = sp.get('a.b'); kop.c.push(3)
  check(sp.get('a.b.c').length === 2, 'Speicher: get liefert Kopien')
  check(createSpeicher('probe').get('a.b.c', []).length === 2, 'Speicher: zweite Instanz liest denselben Stand')
  const zwei = createSpeicher('probe'); zwei.set('x', 5)
  check(sp.get('x') === 5, 'Speicher: Änderung einer anderen Instanz wird gesehen')
  sp.set('x', undefined)
  check(sp.get('x', 'weg') === 'weg' && !('x' in sp.alles()), 'Speicher: set(pfad, undefined) löscht')
  check(sp.set('v', 9) === false && sp.set('__proto__.boese', 1) === false && sp.set('', 1) === false && {}.boese === undefined && sp.alles().v === 1, 'Speicher: v und __proto__ sind gesperrt')
  check(createSpeicher('probe', { version: 2 }).get('a.b', 'neu') === 'neu', 'Speicher: andere Version beginnt neu')
  sp.reset()
  check(JSON.stringify(sp.alles()) === '{"v":1}' && ls.m.get('spielwerk-save:probe') === '{"v":1}' && ls.m.size === 4, 'Speicher: reset leert nur den eigenen Schlüssel')

  for (const [name, inhalt] of [['kein JSON', '{kaputt'], ['Liste', '[1,2]'], ['Zahl', '42'], ['null', 'null'], ['leer', '']]) {
    setzeSpeicher(attrappe({ 'spielwerk-save:kaputt': inhalt }))
    const k = createSpeicher('kaputt')
    const f = wirft(() => { k.get('a'); k.set('a', 1) })
    check(!f && k.get('a') === 1 && JSON.parse(localStorage.getItem('spielwerk-save:kaputt')).a === 1, `Speicher: kaputter Inhalt (${name}) → sauberer Neuanfang`)
  }

  setzeSpeicher(undefined)
  const ohne = createSpeicher('ohne')
  check(!wirft(() => ohne.set('a', 1)) && ohne.set('b', 2) === false && ohne.get('a') === 1 && ohne.get('b') === 2, 'Speicher: fehlendes localStorage → Arbeitsspeicher')

  setzeSpeicher({ getItem() { throw new Error('gesperrt') }, setItem() { throw new Error('gesperrt') } })
  const zu = createSpeicher('zu')
  check(!wirft(() => { zu.get('a'); zu.set('a', { b: 1 }); zu.reset(); zu.set('c', 3) }) && zu.get('c') === 3 && zu.get('a', null) === null, 'Speicher: werfendes localStorage → Arbeitsspeicher')

  // Lesen geht, Schreiben wirft (Speicher voll): der neue Stand darf nicht vom alten überschrieben werden
  const voll = attrappe({ 'spielwerk-save:voll': '{"v":1,"a":1}' }); voll.setItem = () => { throw new Error('voll') }
  setzeSpeicher(voll)
  const v = createSpeicher('voll')
  const nachFehler = v.get('a') === 1 && v.set('a', 2) === false && v.get('a') === 2
  voll.m.set('spielwerk-save:voll', '{"v":1,"a":7}')
  check(nachFehler && v.get('a') === 2, 'Speicher: Schreibfehler → neuer Stand bleibt im Arbeitsspeicher')
}

// --- Kampagne ---------------------------------------------------------------------------------------------------
const ziel = (id, typ, mehr = {}) => ({ id, typ, text: 'Ziel ' + id, ...mehr })
const mini = (id, mehr = {}) => ({ id, name: 'Mission ' + id, par: { zeit: 100, punkte: 2000 }, ziele: [ziel('z', 'erreichen', { ort: 'a' })], ...mehr })
const kampagne = defineKampagne({
  titel: 'Probe', startFrei: ['waffe:gewehr', 'aufsatz:griff'],
  sterneFrei: [{ ab: 14, keys: ['aufsatz:panzer'] }, { ab: 9, keys: ['aufsatz:schnellmag'] }],
  missionen: [
    mini('m1', { schaltetFrei: ['waffe:mp', 'aufsatz:rotpunkt'], patch: { world: { zeit: 'nacht', viertel: { seed: 7 } }, rules: { waves: 2 }, liste: [{ a: 1 }] } }),
    mini('m2', { schaltetFrei: ['waffe:schrot'] }), mini('m3', { schaltetFrei: ['waffe:dmr'] }),
    mini('m4', { schaltetFrei: ['waffe:mg'] }), mini('m5', { schaltetFrei: ['waffe:scharf'] }), mini('m6', { schaltetFrei: ['waffe:rakete', 'waffe:mp'] }),
  ],
})
{
  check(kampagne.missionen.length === 6 && kampagne.sterneFrei[0].ab === 9 && kampagne.missionen[1].patch && kampagne.missionen[1].ort === '', 'Kampagne: geprüft, Vorgaben gefüllt, sterneFrei sortiert')
  const ohnePunkte = wirft(() => defineKampagne({ missionen: [mini('a', { par: { zeit: 100 } })] }))
  check(/par\.punkte/.test(ohnePunkte), `Kampagne: Mission ohne par.punkte abgelehnt (${ohnePunkte})`)
  check(/par\.zeit/.test(wirft(() => defineKampagne({ missionen: [mini('a', { par: { punkte: 100 } })] }))), 'Kampagne: Mission ohne par.zeit abgelehnt')
  check(/doppelt/.test(wirft(() => defineKampagne({ missionen: [mini('a'), mini('a')] }))), 'Kampagne: doppelte Missions-id abgelehnt')
  check(/typ/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'tanzen')] })] }))), 'Kampagne: unbekannter Ziel-Typ abgelehnt')
  check(/dauer/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'halten')] })] }))), 'Kampagne: halten ohne dauer abgelehnt')
  check(/Schlüssel/.test(wirft(() => defineKampagne({ missionen: [mini('a', { schaltetFrei: ['mp'] })] }))), 'Kampagne: falscher Freischalt-Schlüssel abgelehnt')
  check(/loadout/.test(wirft(() => defineKampagne({ missionen: [mini('a', { patch: { loadout: {} } })] }))), 'Kampagne: patch.loadout abgelehnt')
  check(/optional/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'erreichen', { ort: 'a', optional: true })] })] }))), 'Kampagne: nur optionale Ziele abgelehnt')
  check(/phase/.test(wirft(() => defineKampagne({ missionen: [mini('a', { phase: { fremd() {} } })] }))), 'Kampagne: phase ohne Ziel abgelehnt')
}

// --- Fortschritt ------------------------------------------------------------------------------------------------
{
  setzeSpeicher(attrappe())
  const sp = createSpeicher('kette'), f = createFortschritt(sp, kampagne)
  const ids = kampagne.missionen.map(m => m.id)
  check(ids.map(f.offen).join() === 'true,false,false,false,false,false' && f.offen('gibtsnicht') === false, 'Fortschritt: am Anfang nur Mission 1 offen')
  check(f.frei('waffe:gewehr') && f.frei('aufsatz:griff') && !f.frei('waffe:mp') && f.freiListe().length === 2, 'Fortschritt: startFrei ist frei, der Rest gesperrt')
  check(f.letzte().mission === 'm1' && f.letzte().stufe === 'normal', 'Fortschritt: letzte() schlägt Mission 1 auf Soldat vor')
  const m0 = f.mission('m1')
  check(m0.geschafft === false && m0.sterne === 0 && m0.bestZeit === null && m0.bestPunkte === 0, 'Fortschritt: unberührte Mission')
  check(f.melde('m1', { geschafft: false, sterne: 0, zeit: 50, punkte: 300 }).neu.length === 0 && !f.offen('m2'), 'Fortschritt: gescheiterter Lauf zählt nicht')

  let kette = true
  const neuJe = []
  ids.forEach((id, i) => {
    const r = f.melde(id, { sterne: 1, zeit: 200, punkte: 900 })
    neuJe.push(r.neu.join('+'))
    kette &&= f.mission(id).geschafft && (i === 5 || f.offen(ids[i + 1])) && (i >= 4 || !f.offen(ids[i + 2])) && r.rekord === false
  })
  check(kette, 'Fortschritt: Freischalt-Kette über 6 Missionen, je Abschluss genau die nächste')
  check(neuJe.join('|') === 'waffe:mp+aufsatz:rotpunkt|waffe:schrot|waffe:dmr|waffe:mg|waffe:scharf|waffe:rakete', `Fortschritt: melde liefert neue Freischaltungen ohne Doppelte (${neuJe.join('|')})`)
  check(f.sterneGesamt() === 6 && !f.frei('aufsatz:schnellmag'), 'Fortschritt: 6 Sterne, Sterne-Belohnung noch zu')

  const hoch = f.melde('m1', { sterne: 3, zeit: 150, punkte: 2600 })
  check(hoch.sterne === 3 && hoch.rekord === true && hoch.neu.length === 0, 'Fortschritt: bessere Leistung ist Rekord')
  const tief = f.melde('m1', { sterne: 1, zeit: 300, punkte: 500 })
  const m1 = f.mission('m1')
  check(tief.sterne === 3 && tief.rekord === false && m1.sterne === 3 && m1.bestZeit === 150 && m1.bestPunkte === 2600, 'Fortschritt: Sterne-Maximum, Bestzeit und Bestpunkte bleiben')
  const neun = f.melde('m2', { sterne: 2, zeit: 200, punkte: 1300 })
  check(f.sterneGesamt() === 9 && neun.neu.join() === 'aufsatz:schnellmag' && f.frei('aufsatz:schnellmag') && !f.frei('aufsatz:panzer'), 'Fortschritt: ab 9 Sternen kommt die erste Sterne-Belohnung')
  for (const id of ['m2', 'm3', 'm4']) f.melde(id, { sterne: 3, zeit: 100, punkte: 3000 })
  check(f.sterneGesamt() === 14 && f.frei('aufsatz:panzer') && f.freiListe().length === 11, 'Fortschritt: ab 14 Sternen die zweite')
  check(f.melde('fremd', { sterne: 3 }).neu.length === 0 && f.sterneGesamt() === 14, 'Fortschritt: unbekannte Mission wird nicht gezählt')

  f.merke({ mission: 'm4', stufe: 'schwer' })
  check(f.letzte().mission === 'm4' && f.letzte().stufe === 'schwer', 'Fortschritt: merke/letzte')
  f.merke({ mission: 'gibtsnicht' })
  check(f.letzte().mission === 'm4', 'Fortschritt: unbekannte Mission wird nicht gemerkt')
  const zweiter = createFortschritt(createSpeicher('kette'), kampagne)
  check(zweiter.sterneGesamt() === 14 && zweiter.offen('m6') && zweiter.letzte().mission === 'm4', 'Fortschritt: Stand überlebt einen Neustart')

  sp.set('ansicht.musik', 0.4)
  f.reset()
  check(f.sterneGesamt() === 0 && !f.offen('m2') && !f.frei('waffe:mp') && f.letzte().mission === 'm1' && sp.get('ansicht.musik') === 0.4, 'Fortschritt: reset löscht nur die Kampagne')

  setzeSpeicher(attrappe({ 'spielwerk-save:schief': '{"v":1,"missionen":[1,2],"letzte":"m3"}' }))
  const schief = createFortschritt(createSpeicher('schief'), kampagne)
  check(!wirft(() => { schief.letzte(); schief.merke({ stufe: 'leicht' }); schief.melde('m1', { sterne: 2 }) }) && schief.mission('m1').sterne === 2 && schief.letzte().stufe === 'leicht', 'Fortschritt: schiefer Stand wird ersetzt statt zu werfen')
  setzeSpeicher({ getItem() { throw new Error('zu') }, setItem() { throw new Error('zu') } })
  const ram = createFortschritt(createSpeicher('ram'), kampagne)
  ram.melde('m1', { sterne: 2, zeit: 90, punkte: 1500 })
  check(ram.offen('m2') && ram.frei('waffe:mp') && ram.mission('m1').bestZeit === 90, 'Fortschritt: läuft ohne localStorage im Arbeitsspeicher')
}

// --- missionSpec ------------------------------------------------------------------------------------------------
{
  const tick = () => {}
  const spec = {
    slug: 'probe', kampagne,
    world: { zeit: 'abend', nass: 0.3, viertel: { seed: 1, bloecke: [3, 3] }, licht: { sonne: 1 } },
    rules: { mode: 'waves', waves: 5 }, loadout: { weapons: ['gewehr'], defs: { gewehr: { dmg: 30 } } },
    on: { tick }, liste: [{ a: 0 }],
  }
  const vorher = JSON.stringify(spec), patchVorher = JSON.stringify(kampagne.missionen[0].patch)
  const neu = missionSpec(spec, { mission: 'm1', stufe: 'schwer' })
  check(JSON.stringify(spec) === vorher && spec.on.tick === tick && spec.einsatz === undefined, 'missionSpec: Original unverändert (tiefer Vergleich)')
  check(neu !== spec && neu.world !== spec.world && neu.world.viertel !== spec.world.viertel && neu.rules !== spec.rules, 'missionSpec: berührte Ebenen sind Kopien')
  check(neu.loadout === spec.loadout && neu.world.licht === spec.world.licht && neu.on === spec.on && neu.world.viertel.bloecke === spec.world.viertel.bloecke, 'missionSpec: loadout und unberührte Teile sind dieselben Objekte')
  check(neu.world.zeit === 'nacht' && neu.world.nass === 0.3 && neu.world.viertel.seed === 7 && neu.rules.waves === 2 && neu.liste[0].a === 1, 'missionSpec: Patch angewendet')
  check(neu.rules.mode === 'free' && neu.rules.difficulty === 'schwer' && neu.einsatz.id === 'm1' && neu.einsatz.stufe === 'schwer', 'missionSpec: mode free, difficulty, einsatz gesetzt')
  neu.world.viertel.seed = 99; neu.liste[0].a = 99; neu.liste.push(1)
  check(JSON.stringify(kampagne.missionen[0].patch) === patchVorher && JSON.stringify(spec) === vorher, 'missionSpec: Schreiben in die neue Spec verschmutzt weder Patch noch Original')
  const zwei = missionSpec(spec, { mission: kampagne.missionen[1] })
  check(zwei.world === spec.world && zwei.rules.difficulty === 'normal' && zwei.rules.waves === 5 && zwei.einsatz.id === 'm2', 'missionSpec: Missions-Objekt statt id, ohne Patch bleibt world geteilt')
  check(/gibt es nicht/.test(wirft(() => missionSpec(spec, { mission: 'm9' }))), 'missionSpec: unbekannte Mission wirft')
}

// --- Missionen --------------------------------------------------------------------------------------------------
// Probe-Welt: der Test stellt Spieler, Gegnerzahlen und gehaltene Tasten und liest die Meldungen mit.
function welt(ziele, id = 'probe') {
  const w = {
    spieler: { pos: { x: 0, y: 0, z: 0 }, hp: 100 }, lebend: {}, figuren: {}, haelt: new Set(), log: [],
    orte: { a: { x: 10, y: 0, z: 0, r: 2 }, b: { x: 0, y: 0, z: 20, r: 3 }, zone: { x: 0, y: 0, z: 0, r: 5 }, oben: { x: 10, y: 3, z: 0, r: 2 } },
  }
  w.def = { id, name: 'Probe', par: { zeit: 100, punkte: 2000 }, ziele }
  w.env = {
    spieler: () => w.spieler, lebend: tag => w.lebend[tag] || 0, pos: wer => w.figuren[wer] || null,
    haelt: zid => w.haelt.has(zid), ort: key => w.orte[key] || null, melde: (name, daten) => w.log.push(name + (daten.id ? ':' + daten.id : '')),
  }
  w.m = createMission(w.def, w.env)
  w.lauf = (sek, vor) => { const n = Math.round(sek * 60); for (let i = 0; i < n && w.m.status === 'laeuft'; i++) { vor?.(i); w.m.tick(DT) } }
  w.z = zid => w.m.ziele().find(q => q.id === zid)
  return w
}
{
  // ausschalten: erst wenn einmal jemand da war
  let w = welt([ziel('weg', 'ausschalten', { tag: 'trupp' })])
  w.m.start(); w.lauf(1)
  check(w.m.status === 'laeuft' && w.log.join() === 'ziel:weg' && w.m.aktuell().id === 'weg', 'ausschalten: 0 Gegner von Anfang an zählt nicht als geschafft')
  w.lebend.trupp = 4; w.lauf(0.5); w.lebend.trupp = 1; w.lauf(0.5)
  check(Math.abs(w.z('weg').fortschritt - 0.75) < 1e-9 && w.z('weg').status === 'aktiv', 'ausschalten: Fortschritt 3 von 4')
  w.lebend.trupp = 0; w.lauf(0.1)
  check(w.m.status === 'geschafft' && w.z('weg').status === 'geschafft' && w.log.join() === 'ziel:weg,fertig:weg,sieg' && w.m.aktuell() === null, 'ausschalten: geschafft, Meldungen ziel → fertig → sieg')
  const zeitFest = w.m.zeit; w.m.tick(DT)
  check(w.m.zeit === zeitFest && Math.abs(zeitFest - 2 - DT) < 1e-6, 'Mission: Zeit läuft nur über tick und steht nach dem Ende')

  // erreichen: Radius und Geschoss
  w = welt([ziel('hin', 'erreichen', { ort: 'oben' }), ziel('eng', 'erreichen', { ort: 'a', r: 0.5 })])
  w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(0.2)
  check(w.z('hin').status === 'aktiv', 'erreichen: ein Geschoss tiefer zählt nicht')
  w.spieler.pos = [10, 3, 1]; w.lauf(0.1)
  check(w.z('hin').status === 'geschafft' && w.z('eng').status === 'aktiv', 'erreichen: im Radius auf dem richtigen Geschoss (Lage auch als Feld)')
  w.spieler.pos = { x: 10.8, y: 0, z: 0 }; w.lauf(0.1)
  const knapp = w.m.status
  w.spieler.pos = { x: 10.3, y: 0, z: 0 }; w.lauf(0.1)
  check(knapp === 'laeuft' && w.m.status === 'geschafft', 'erreichen: eigener Radius r schlägt den Radius des Orts')

  // benutzen: zählt nur gehalten, läuft losgelassen zurück, unterbrich und Treffer setzen zurück
  w = welt([ziel('zuender', 'benutzen', { dauer: 2, abbruchBeiTreffer: true })])
  w.lauf(1)
  check(w.z('zuender').fortschritt === 0, 'benutzen: ohne Halten kein Fortschritt')
  w.haelt.add('zuender'); w.lauf(1)
  check(Math.abs(w.z('zuender').fortschritt - 0.5) < 1e-6, 'benutzen: 1 s gehalten = halber Balken')
  w.haelt.clear(); w.lauf(0.25)
  check(Math.abs(w.z('zuender').fortschritt - 0.25) < 1e-6, 'benutzen: losgelassen läuft der Balken zurück')
  w.haelt.add('zuender'); w.lauf(0.5)
  check(w.m.unterbrich('zuender') === true && w.z('zuender').fortschritt === 0 && w.m.unterbrich('zuender') === false, 'benutzen: unterbrich(id) setzt zurück')
  w.lauf(1); w.spieler.hp = 80; w.lauf(DT)
  check(w.z('zuender').fortschritt === 0, 'benutzen: Treffer unterbricht (abbruchBeiTreffer)')
  w.spieler.hp = 95; w.lauf(1.5)
  check(w.m.status === 'laeuft' && Math.abs(w.z('zuender').fortschritt - 0.75) < 1e-6, 'benutzen: Heilung unterbricht nicht')
  w.lauf(1)
  check(w.m.status === 'geschafft' && Math.abs(w.m.zeit - (1 + 1 + 0.25 + 0.5 + 1 + DT + 2)) < 2 * DT, 'benutzen: nach 2 s am Stück geschafft')

  // halten mit Ort: zählt nur drinnen, kurz draußen ist erlaubt, zu lange draußen scheitert
  w = welt([ziel('zone', 'halten', { ort: 'zone', dauer: 3, maxDraussen: 1 })])
  w.lauf(1); w.spieler.pos = { x: 9, y: 0, z: 0 }; w.lauf(0.5)
  check(Math.abs(w.z('zone').fortschritt - 1 / 3) < 1e-6 && Math.abs(w.z('zone').draussen - 0.5) < 1e-6 && Math.abs(w.z('zone').rest - 2) < 1e-6, 'halten: draußen zählt nicht, Warnzeit und Rest stimmen')
  w.spieler.pos = { x: 1, y: 0, z: 0 }; w.lauf(0.1)
  check(w.z('zone').draussen === null, 'halten: zurück in der Zone beginnt die Warnzeit neu')
  w.lauf(2)
  check(w.m.status === 'geschafft', 'halten: 3 s in der Zone geschafft')
  w = welt([ziel('zone', 'halten', { ort: 'zone', dauer: 3, maxDraussen: 1 })])
  w.lauf(1); w.spieler.pos = { x: 9, y: 0, z: 0 }; w.lauf(2)
  check(w.m.status === 'gescheitert' && w.m.grund === 'draussen' && Math.abs(w.m.zeit - 2) < 2 * DT && w.log.at(-1) === 'gescheitert:zone' && w.z('zone').status === 'gescheitert', 'halten: zu lange draußen → gescheitert (draussen)')
  // halten ohne Ort: nur überleben
  w = welt([ziel('durch', 'halten', { dauer: 2 })])
  w.spieler.pos = { x: 500, y: 0, z: 500 }; w.lauf(1.9)
  const vorEnde = w.m.status; w.lauf(0.2)
  check(vorEnde === 'laeuft' && w.m.status === 'geschafft', 'halten ohne Ort: nur die Zeit zählt')

  // begleiten
  w = welt([ziel('geisel', 'begleiten', { wer: 'geisel', ort: 'b' })])
  w.spieler.pos = { x: 0, y: 0, z: 20 }; w.lauf(0.2)
  const ohneFigur = w.m.status
  w.figuren.geisel = { x: 0, y: 0, z: 10 }; w.lauf(0.2)
  const zuWeit = w.m.status
  w.figuren.geisel = { x: 1, y: 0, z: 18 }; w.lauf(0.1)
  check(ohneFigur === 'laeuft' && zuWeit === 'laeuft' && w.m.status === 'geschafft', 'begleiten: zählt die Lage der Figur, nicht die des Spielers')

  // Frist
  { // Jeder Grund, mit dem mission.js selbst scheitert, hat einen Satz für den Ende-Schirm
    const quelle = readFileSync(new URL('../src/kit/mission.js', import.meta.url), 'utf8')
    const gruende = [...quelle.matchAll(/\bwarum = '(\w+)'/g)].map(m => m[1])
    check(gruende.length >= 3 && gruende.every(x => GRUND_TEXT[x]), `Mission: jeder Scheiter-Grund hat einen Text (${[...new Set(gruende)].join(', ')})`)
  }
  w = welt([ziel('eilig', 'erreichen', { ort: 'a', frist: 2 })])
  w.lauf(1)
  check(Math.abs(w.z('eilig').rest - 1) < 1e-6, 'Frist: Restzeit läuft mit')
  w.lauf(2)
  check(w.m.status === 'gescheitert' && w.m.grund === 'frist' && Math.abs(w.m.zeit - 2) < 2 * DT && w.log.join() === 'ziel:eilig,gescheitert:eilig', 'Frist: Ablauf lässt die Mission scheitern')
  check(w.m.erfuelle('eilig') === false && w.m.scheitere('x') === false && w.m.grund === 'frist', 'Mission: nach dem Ende ändert nichts mehr den Ausgang')

  // scheitere()
  w = welt([ziel('a', 'erreichen', { ort: 'a' }), ziel('b', 'erreichen', { ort: 'b' })])
  w.lauf(0.5)
  check(w.m.scheitere('geisel tot') === true && w.m.status === 'gescheitert' && w.m.grund === 'geisel tot' && w.log.at(-1) === 'gescheitert', 'scheitere(grund): Mission gescheitert mit eigenem Grund')

  // Reihenfolge, erfuelle, Meldung im Hörer
  w = welt([ziel('a', 'erreichen', { ort: 'a' }), ziel('b', 'erreichen', { ort: 'b' }), ziel('c', 'halten', { dauer: 1 })])
  w.spieler.pos = { x: 0, y: 0, z: 20 }; w.lauf(0.5)
  check(w.z('a').status === 'aktiv' && w.z('b').status === 'offen', 'Reihenfolge: Ziel b wartet, auch wenn der Spieler schon dort steht')
  check(w.m.erfuelle('a') === true && w.m.erfuelle('a') === false && w.m.erfuelle('gibtsnicht') === false && w.z('b').status === 'aktiv', 'erfuelle(id): schließt ein Ziel ab, nur einmal')
  w.lauf(DT)
  check(w.z('b').status === 'geschafft' && w.z('c').status === 'aktiv', 'Reihenfolge: danach zählt b im nächsten Schritt')
  w = welt([ziel('a', 'erreichen', { ort: 'a' }), ziel('b', 'erreichen', { ort: 'b' })])
  const melde = w.env.melde
  w.env.melde = (name, daten) => { melde(name, daten); if (name === 'ziel' && daten.id === 'b') w.m.erfuelle('b') }
  w.m.start(); w.m.erfuelle('a')
  check(w.m.status === 'geschafft' && w.log.join() === 'ziel:a,fertig:a,ziel:b,fertig:b,sieg', `Meldungen: erfuelle aus einem Hörer heraus bleibt in Reihenfolge (${w.log.join()})`)

  // parallel und optional
  w = welt([
    ziel('bonus', 'ausschalten', { tag: 'scharf', optional: true }),
    ziel('s1', 'benutzen', { dauer: 1, parallel: true }), ziel('s2', 'benutzen', { dauer: 1, parallel: true }),
    ziel('flink', 'erreichen', { ort: 'b', optional: true, parallel: true, frist: 1 }),
    ziel('raus', 'erreichen', { ort: 'a' }),
  ])
  w.m.start()
  check(w.log.join() === 'ziel:bonus,ziel:s1,ziel:s2,ziel:flink' && w.z('raus').status === 'offen' && w.m.aktuell().id === 's1', `parallel: Gruppe gleichzeitig aktiv, optionales Ziel blockiert nicht (${w.log.join()})`)
  w.lebend.scharf = 1; w.haelt.add('s2'); w.lauf(1.1)
  check(w.z('s2').status === 'geschafft' && w.z('s1').status === 'aktiv' && w.z('raus').status === 'offen' && w.m.aktuell().id === 's1', 'parallel: Reihenfolge frei, die Gruppe wartet auf alle Pflichtziele')
  check(w.z('flink').status === 'verpasst' && w.m.status === 'laeuft' && w.log.includes('fertig:flink'), 'optional: verpasste Frist lässt die Mission weiterlaufen')
  w.haelt.add('s1'); w.lauf(1.1)
  check(w.z('raus').status === 'aktiv' && w.z('bonus').status === 'aktiv', 'optional: läuft über die eigene Gruppe hinaus weiter')
  w.lebend.scharf = 0; w.lauf(0.1)
  check(w.z('bonus').status === 'geschafft', 'optional: später noch erfüllbar')
  w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(0.1)
  check(w.m.status === 'geschafft' && w.m.ziele().filter(q => q.optional && q.status === 'geschafft').length === 1, 'parallel/optional: Sieg, ein Nebenziel geschafft')
  w = welt([ziel('bonus', 'ausschalten', { tag: 'scharf', optional: true }), ziel('raus', 'erreichen', { ort: 'a' })])
  w.lebend.scharf = 2; w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(0.1)
  check(w.m.status === 'geschafft' && w.z('bonus').status === 'verpasst', 'optional: beim Sieg offene Nebenziele gelten als verpasst')

  // Checkpoint und Fortsetzen mitten in einem benutzen-Ziel
  const zieleCp = () => [ziel('tuer', 'erreichen', { ort: 'a', checkpoint: true }), ziel('fessel', 'benutzen', { dauer: 2, frist: 30 }), ziel('heim', 'begleiten', { wer: 'geisel', ort: 'b' })]
  w = welt(zieleCp(), 'cp')
  let cpStand = null
  const meldeCp = w.env.melde
  w.env.melde = (name, daten) => { meldeCp(name, daten); if (name === 'checkpoint') cpStand = daten.zustand }
  w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(0.5)
  check(w.log.join() === 'ziel:tuer,fertig:tuer,checkpoint:tuer,ziel:fessel' && cpStand?.ziele.fessel.s === 'aktiv', `checkpoint: gemeldet zwischen fertig und dem nächsten Ziel, Stand zeigt schon das nächste Ziel (${w.log.join()})`)
  w.haelt.add('fessel'); w.lauf(1.2)
  const mitten = w.m.zustand(), alsText = JSON.stringify(mitten)
  check(JSON.stringify(JSON.parse(alsText)) === alsText && mitten.ziele.fessel.t > 1 && mitten.status === 'laeuft', 'zustand(): JSON-fähig')
  const w2 = welt(zieleCp(), 'cp')
  const fortgesetzt = w2.m.start(JSON.parse(alsText))
  check(fortgesetzt === true && w2.log.length === 0 && w2.m.aktuell().id === 'fessel' && w2.z('tuer').status === 'geschafft' && Math.abs(w2.m.zeit - w.m.zeit) < 1e-9, 'start(zustand): setzt fort, ohne Meldungen zu wiederholen')
  check(Math.abs(w2.z('fessel').fortschritt - w.z('fessel').fortschritt) < 1e-9 && Math.abs(w2.z('fessel').rest - w.z('fessel').rest) < 1e-9, 'start(zustand): Balken und Restfrist stehen wie vorher')
  w2.haelt.add('fessel'); w.lauf(0.9); w2.lauf(0.9)
  check(w2.z('fessel').status === 'geschafft' && w.z('fessel').status === 'geschafft' && Math.abs(w2.m.zeit - w.m.zeit) < 1e-9 && w2.log.join() === 'fertig:fessel,ziel:heim', 'start(zustand): der fortgesetzte Lauf endet im selben Schritt wie das Original')
  const w3 = welt(zieleCp(), 'cp'); w3.m.start(cpStand)
  check(w3.m.aktuell().id === 'fessel' && w3.z('fessel').fortschritt === 0, 'start(checkpoint-Stand): beginnt am Checkpoint')
  const w4 = welt(zieleCp(), 'andere')
  check(w4.m.start(JSON.parse(alsText)) === false && w4.m.aktuell().id === 'tuer' && w4.log.join() === 'ziel:tuer', 'start(zustand): Stand einer anderen Mission → Neuanfang')
  const w5 = welt(zieleCp(), 'cp')
  check(w5.m.start({ v: 1, id: 'cp', status: 'laeuft', ziele: { tuer: { s: 'quatsch' } } }) === false && w5.m.start('kaputt') === false && w5.m.aktuell().id === 'tuer', 'start(zustand): kaputter Stand → Neuanfang')
  // Fortsetzen in einem ausschalten-Ziel: die Welt ist neu, 0 Gegner vor dem Nachschub zählt nicht als Sieg
  const w6 = welt([ziel('weg', 'ausschalten', { tag: 'trupp' })], 'aus')
  w6.lebend.trupp = 3; w6.lauf(0.5)
  const w7 = welt([ziel('weg', 'ausschalten', { tag: 'trupp' })], 'aus')
  w7.m.start(w6.m.zustand()); w7.lauf(0.5)
  check(w7.m.status === 'laeuft', 'start(zustand): ausschalten wartet nach dem Fortsetzen wieder auf Gegner')

  // Gleichlauf: gleiche Eingaben, gleiches Ergebnis
  const spiel = () => {
    const x = welt([ziel('z', 'halten', { ort: 'zone', dauer: 2, maxDraussen: 3 }), ziel('u', 'benutzen', { dauer: 1 })])
    x.lauf(6, i => { x.spieler.pos = { x: i % 90 < 30 ? 9 : 0, y: 0, z: 0 }; if (i % 7 < 5) x.haelt.add('u'); else x.haelt.clear() })
    return JSON.stringify([x.m.status, x.m.zeit, x.log, x.m.zustand()])
  }
  check(spiel() === spiel(), 'Mission: zwei Läufe mit gleichen Eingaben sind gleich')
}

// --- Wertung ----------------------------------------------------------------------------------------------------
{
  const def = { id: 'w', par: { zeit: 200, punkte: 2000 }, ziele: [ziel('a', 'erreichen', { ort: 'a' }), ziel('n1', 'ausschalten', { tag: 'x', optional: true }), ziel('n2', 'ausschalten', { tag: 'y', optional: true })] }
  const lauf = { zeit: 200, schuesse: 100, treffer: 40, kopf: 4, erlitten: 100, optional: 1 }
  const r = werte(lauf, def, 1)
  check(r.punkte === 1000 + 1000 + 200 + 200 + 300 + 300 && r.sterne === 3 && r.geschafft && r.zeit === 200, `werte: Lauf in Sollzeit = ${r.punkte} Punkte, 3 Sterne`)
  check(r.zeilen.reduce((s, z) => s + z.punkte, 0) === r.punkte && r.zeilen.every(z => typeof z.label === 'string' && typeof z.wert === 'string'), 'werte: Zeilen ergeben die Summe')
  check(r.zeilen.find(z => z.label === 'Zeit').wert === '3:20' && r.zeilen.find(z => z.label === 'Trefferquote').wert === '40 %' && r.zeilen.find(z => z.label === 'Nebenziele').wert === '1/2', 'werte: Anzeigewerte m:ss, Prozent, Nebenziele')
  const schnell = werte({ ...lauf, zeit: 100 }, def, 1), langsam = werte({ ...lauf, zeit: 400 }, def, 1), sehrSchnell = werte({ ...lauf, zeit: 10 }, def, 1)
  check(schnell.punkte - r.punkte === 500 && r.punkte - langsam.punkte === 1000 && sehrSchnell.punkte === schnell.punkte, 'werte: Zeit gegen par.zeit (halbe Zeit +500, doppelte Zeit 0, gedeckelt)')
  check(werte({ ...lauf, treffer: 80 }, def, 1).punkte > r.punkte && werte({ ...lauf, kopf: 8 }, def, 1).punkte > r.punkte && werte({ ...lauf, erlitten: 0 }, def, 1).punkte > r.punkte && werte({ ...lauf, optional: 2 }, def, 1).punkte > r.punkte, 'werte: Trefferquote, Kopftreffer, wenig Schaden und Nebenziele bringen Punkte')
  // Sterne-Schwellen genau an 60 % und 100 % von par.punkte
  const nackt = { zeit: 400, schuesse: 0, treffer: 0, kopf: 0, erlitten: 250, optional: 0 }   // genau 1000 Punkte
  const mitPar = punkte => werte(nackt, { ...def, par: { zeit: 200, punkte } }, 1)
  check(mitPar(1000).punkte === 1000 && mitPar(1000).sterne === 3 && mitPar(1001).sterne === 2, 'werte: 3 Sterne genau ab 100 % von par.punkte')
  const zwoelf = { ...nackt, erlitten: 150 }   // genau 1200 Punkte = 60 % von 2000
  check(werte(zwoelf, def, 1).punkte === 1200 && werte(zwoelf, def, 1).sterne === 2 && werte({ ...zwoelf, erlitten: 151 }, def, 1).sterne === 1 && mitPar(9000).sterne === 1, 'werte: 2 Sterne genau ab 60 %, geschafft ist immer 1 Stern')
  const veteran = werte(lauf, def, 1.3), rekrut = werte(lauf, def, 0.8)
  check(veteran.punkte === Math.round(r.punkte * 1.3) && rekrut.punkte === Math.round(r.punkte * 0.8) && veteran.zeilen.at(-1).label === 'Stufe' && veteran.zeilen.at(-1).wert === '×1,3' && veteran.zeilen.reduce((s, z) => s + z.punkte, 0) === veteran.punkte, 'werte: Stufen-Faktor als Zahl, eigene Zeile')
  check(werte(nackt, { ...def, par: { zeit: 200, punkte: 1000 } }, 0.8).sterne === 3 && werte(nackt, { ...def, par: { zeit: 200, punkte: 1200 } }, 1.3).sterne === 2, 'werte: Sterne messen die Leistung, der Stufen-Faktor hebt nur die Punkte')
  const aus = werte({ ...lauf, geschafft: false }, def, 1)
  check(aus.sterne === 0 && aus.geschafft === false && !aus.zeilen.some(z => z.label === 'Zeit' || z.label === 'Einsatz erfüllt'), 'werte: gescheitert = 0 Sterne, keine Abschluss- und Zeitpunkte')
  const leer = werte({}, { id: 'l', par: { zeit: 100, punkte: 1000 }, ziele: [ziel('a', 'erreichen', { ort: 'a' })] })
  check(Number.isFinite(leer.punkte) && leer.sterne >= 1 && !leer.zeilen.some(z => z.label === 'Nebenziele' || z.label === 'Stufe'), 'werte: leere Statistik bleibt eine Zahl, ohne Nebenziele keine Zeile')

  // Kette Mission → Wertung → Fortschritt
  setzeSpeicher(attrappe())
  const f = createFortschritt(createSpeicher('kettenprobe'), kampagne)
  const w = welt(kampagne.missionen[0].ziele, 'm1')
  w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(1)
  const erg = werte({ zeit: w.m.zeit, schuesse: 10, treffer: 5, kopf: 1, erlitten: 0 }, kampagne.missionen[0], 1)
  const gemeldet = f.melde('m1', erg)
  check(w.m.status === 'geschafft' && gemeldet.sterne === erg.sterne && gemeldet.neu.includes('waffe:mp') && f.mission('m1').bestPunkte === erg.punkte && f.offen('m2'), 'Kette: Mission → werte → melde schaltet frei')
}

// --- Genre-neutral: Präfixe, Wörter, Wertung, Ziel-Typen zeit/sammeln -----------------------------------------------
{
  const strecken = defineKampagne({
    titel: 'Rallye', startFrei: ['strecke:wald'], worte: { einheit: 'Rennen', einheiten: 'Strecken', stufen: ['Leicht', 'Mittel', 'Profi'] },
    missionen: [mini('wald', { schaltetFrei: ['strecke:kueste', 'auto:kaefer'] }), mini('kueste')],
  })
  check(strecken.missionen[0].schaltetFrei.join() === 'strecke:kueste,auto:kaefer' && strecken.worte.einheit === 'Rennen' && strecken.worte.stufen[2] === 'Profi', 'Kampagne: Präfixe strecke:/auto: gültig, Wörter übernommen')
  check(defineKampagne({ missionen: [mini('a', { schaltetFrei: ['waffe:mp', 'aufsatz:griff', 'level:1-2'] })] }).missionen[0].schaltetFrei.length === 3, 'Kampagne: waffe:/aufsatz: gelten weiter, level:1-2 auch')
  for (const falsch of ['Strecke:wald', 'strecke:', ':wald', 'strecke wald', 'strecke:wa ld', 'mp'])
    check(/Schlüssel/.test(wirft(() => defineKampagne({ missionen: [mini('a', { schaltetFrei: [falsch] })] }))), `Kampagne: Schlüssel '${falsch}' abgelehnt`)
  check(/worte\.zahl/.test(wirft(() => defineKampagne({ worte: { zahl: 'x' }, missionen: [mini('a')] }))) && /stufen/.test(wirft(() => defineKampagne({ worte: { stufen: ['a', 'b'] }, missionen: [mini('a')] }))) && /einheit/.test(wirft(() => defineKampagne({ worte: { einheit: 3 }, missionen: [mini('a')] }))), 'Kampagne: unbekannte oder falsche Wörter abgelehnt')
  check(!('worte' in kampagne), 'Kampagne: ohne worte kein Feld (Häuserkampf bleibt gleich)')
  check(/wertung/.test(wirft(() => defineKampagne({ missionen: [mini('a', { wertung: 5 })] }))), 'Kampagne: wertung muss eine Funktion sein')
  check(/sek/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'zeit')] })] }))) && /dann/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'zeit', { sek: 5, dann: 'fliegen' })] })] }))), 'Kampagne: zeit braucht sek, dann nur erreichen/überleben')
  check(/tag/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'sammeln')] })] }))) && /anzahl/.test(wirft(() => defineKampagne({ missionen: [mini('a', { ziele: [ziel('z', 'sammeln', { tag: 'm', anzahl: 0 })] })] }))), 'Kampagne: sammeln braucht tag, anzahl größer 0')

  // wertung überschreibt die Shooter-Zeilen; Faktor und Sterne bleiben
  let gesehen = null
  const eigen = { id: 'r', par: { zeit: 90, punkte: 2000 }, ziele: [ziel('a', 'erreichen', { ort: 'a' })],
    wertung(stats, stufe) { gesehen = { stats, stufe }; return [{ name: 'Platz', wert: '1.', punkte: 1500 }, { name: 'Rundenzeit', wert: '1:23', punkte: 600 }, { name: 'Sauber', punkte: 7.6 }] } }
  const rw = werte({ zeit: 83, schuesse: 50, treffer: 50, plaetze: 1 }, eigen, 1.25)
  check(rw.zeilen.map(z => z.label).join() === 'Platz,Rundenzeit,Sauber,Stufe' && rw.zeilen[2].wert === '' && rw.zeilen[2].punkte === 8, `wertung: eigene Zeilen statt Shooter-Zeilen (${rw.zeilen.map(z => z.label).join()})`)
  check(rw.punkte === Math.round(2108 * 1.25) && rw.sterne === 3 && gesehen.stufe === 1.25 && gesehen.stats.plaetze === 1 && gesehen.stats.geschafft === true, 'wertung: Stufen-Faktor und Sterne wie bei werte(), stats kommen durch')
  const rwAus = werte({ geschafft: false }, eigen, 1)
  check(rwAus.sterne === 0 && gesehen.stats.geschafft === false && rwAus.zeilen.length === 3, 'wertung: gescheitert = 0 Sterne, wertung sieht geschafft:false')
  check(/Liste/.test(wirft(() => werte({}, { ...eigen, wertung: () => null }))), 'wertung: keine Liste → klare Meldung')
  const lauf = { zeit: 200, schuesse: 100, treffer: 40, kopf: 4, erlitten: 100 }, ohne = { id: 'o', par: { zeit: 200, punkte: 2000 }, ziele: [ziel('a', 'erreichen', { ort: 'a' })] }
  check(werte(lauf, ohne, 1).punkte === 2700 && werte(lauf, ohne, 1).zeilen.map(z => z.label).join() === 'Einsatz erfüllt,Zeit,Trefferquote,Kopftreffer,Unversehrt', 'wertung: ohne eigene wertung unverändert (Häuserkampf)')

  // zeit: überleben
  let w = welt([ziel('aus', 'zeit', { sek: 3 }), ziel('dann', 'erreichen', { ort: 'a' })])
  w.lauf(2)
  check(w.z('aus').status === 'aktiv' && Math.abs(w.z('aus').rest - 1) < 0.02 && Math.abs(w.z('aus').fortschritt - 2 / 3) < 0.01, 'zeit/überleben: nach 2 von 3 s aktiv, Rest 1 s, Fortschritt 2/3')
  w.lauf(1.05)
  check(w.z('aus').status === 'geschafft' && w.z('dann').status === 'aktiv' && w.m.status === 'laeuft', 'zeit/überleben: nach 3 s geschafft, nächstes Ziel aktiv')
  w = welt([ziel('u', 'zeit', { sek: 2, dann: 'überleben' })])
  w.lauf(1); w.m.scheitere('tot'); 
  check(w.m.status === 'gescheitert' && w.m.grund === 'tot' && w.z('u').status === 'aktiv', 'zeit/überleben: vorher gestorben = gescheitert (über scheitere)')

  // zeit: erreichen vor Ablauf
  w = welt([ziel('ziel', 'zeit', { sek: 5, dann: 'erreichen', ort: 'a' })])
  w.lauf(3)
  check(w.m.status === 'laeuft' && Math.abs(w.z('ziel').rest - 2) < 0.02, 'zeit/erreichen: läuft, Rest 2 s')
  w.spieler.pos = { x: 10, y: 0, z: 0 }; w.lauf(0.1)
  check(w.m.status === 'geschafft' && w.z('ziel').status === 'geschafft', 'zeit/erreichen: Ort vor Ablauf erreicht = geschafft')
  w = welt([ziel('ziel', 'zeit', { sek: 2, dann: 'erreichen', ort: 'a' })])
  w.lauf(2.1)
  check(w.m.status === 'gescheitert' && w.m.grund === 'zeit' && w.log.at(-1) === 'gescheitert:ziel', `zeit/erreichen: zu spät = gescheitert mit Grund 'zeit' (${w.m.grund})`)
  w = welt([ziel('lauf', 'zeit', { sek: 4, dann: 'erreichen' })])
  w.lauf(1); const vorErfuellt = w.m.status; w.m.erfuelle('lauf')
  check(vorErfuellt === 'laeuft' && w.m.status === 'geschafft', 'zeit/erreichen ohne ort: nur erfuelle(id) schafft es (Ziellinie der Laufzeit)')
  w = welt([ziel('opt', 'zeit', { sek: 1, dann: 'erreichen', ort: 'b', optional: true }), ziel('h', 'zeit', { sek: 3 })].map(z => ({ ...z, parallel: true })))
  w.lauf(3.1)
  check(w.m.status === 'geschafft' && w.z('opt').status === 'verpasst', 'zeit/erreichen optional: verpasst statt gescheitert')

  // sammeln
  w = welt([ziel('muenzen', 'sammeln', { tag: 'muenze', anzahl: 3 }), ziel('stern', 'sammeln', { tag: 'stern' })])
  check(w.m.sammle('muenze') === false, 'sammeln: vor dem Start zählt nichts')
  w.lauf(0.1)
  check(w.m.sammle('stern') === false && w.m.sammle('muenze') === true, 'sammeln: nur das aktive Ziel mit passendem tag zählt')
  w.m.sammle('muenze'); w.lauf(0.1)
  check(w.z('muenzen').status === 'aktiv' && Math.abs(w.z('muenzen').fortschritt - 2 / 3) < 1e-9, 'sammeln: 2 von 3 = nicht erfüllt')
  const stand = w.m.zustand()
  w.m.sammle('muenze', 5); w.lauf(0.05)
  check(w.z('muenzen').status === 'geschafft' && w.z('stern').status === 'aktiv' && w.z('stern').fortschritt === 0, 'sammeln: 3 von 3 = erfüllt, Überschuss geht nicht ans nächste Ziel')
  w.m.sammle('stern'); w.lauf(0.05)
  check(w.m.status === 'geschafft', 'sammeln: Stern gesammelt, Mission geschafft')
  const neu = createMission(w.def, w.env)
  check(neu.start(stand) && neu.ziele()[0].fortschritt > 0.66 && neu.ziele()[0].status === 'aktiv', 'sammeln: Zwischenstand überlebt zustand()/start()')
  w = welt([ziel('eile', 'sammeln', { tag: 'm', anzahl: 2, frist: 1 })])
  w.lauf(0.1); w.m.sammle('m'); w.lauf(1)
  check(w.m.status === 'gescheitert' && w.m.grund === 'frist', 'sammeln mit frist: 1 von 2 in der Frist = gescheitert')
}

// --- Fortschritt ohne Kampagne, Rekorde, Übernahme alter Schlüssel ---------------------------------------------------
{
  setzeSpeicher(attrappe())
  const sp = createSpeicher('rallye'), f = createFortschritt(sp, null)
  check(!wirft(() => { f.offen('m1'); f.frei('strecke:x'); f.letzte(); f.merke({ mission: 'x' }); f.melde('x', { sterne: 3 }); f.sterneGesamt() }) && f.sterneGesamt() === 0 && f.offen('m1') === false && f.letzte().mission === null, 'Fortschritt ohne Kampagne: alles antwortet, nichts wirft')
  const z1 = f.rekord('strecke:wald', 83.4, { besser: 'kleiner' })
  const z2 = f.rekord('strecke:wald', 90, { besser: 'kleiner' })
  const z3 = f.rekord('strecke:wald', 80.1, { besser: 'kleiner' })
  check(z1.neu && z1.alt === null && !z2.neu && z2.alt === 83.4 && z3.neu && z3.alt === 83.4 && f.bestwert('strecke:wald') === 80.1, 'rekord kleiner: erste Zeit neu, langsamer nicht, schneller neu')
  const p1 = f.rekord('punkte', 1200), p2 = f.rekord('punkte', 900, { besser: 'groesser' }), p3 = f.rekord('punkte', 1500)
  check(p1.neu && !p2.neu && p2.alt === 1200 && p3.neu && f.bestwert('punkte') === 1500 && f.bestwert('gibtsnicht') === null, 'rekord größer (Standard): höher ist neu')
  check(!f.rekord('punkte', NaN).neu && !f.rekord('punkte', Infinity).neu && !f.rekord('', 5).neu && f.bestwert('punkte') === 1500, 'rekord: keine Zahl oder leerer Schlüssel ändert nichts')
  check(createFortschritt(createSpeicher('rallye'), null).bestwert('strecke:wald') === 80.1 && sp.get(['rekorde', 'strecke:wald']) === 80.1, 'rekord: überlebt einen Neustart, liegt unter rekorde')
  f.reset()
  check(f.bestwert('punkte') === 1500, 'rekord: reset() löscht nur den Kampagnen-Stand, Bestwerte bleiben')

  // uebernehmeAlt: genau ein Lesen je alten Schlüssel
  const alt = attrappe({ 'rallye-best': '71.25', 'huepf-sterne': '{"w1":3}', 'kaputt': '{oh' })
  let gelesen = 0
  const zaehlend = { ...alt, getItem: k => { if (k === 'rallye-best') gelesen++; return alt.getItem(k) } }
  setzeSpeicher(zaehlend)
  const ms = createSpeicher('migration')
  const liste = [
    { schluessel: 'rallye-best', nach: 'rekorde.wp1', lese: Number },
    { schluessel: 'huepf-sterne', nach: ['level', 'sterne'], lese: JSON.parse },
    { schluessel: 'kaputt', nach: 'x', lese: JSON.parse },
    { schluessel: 'fehlt', nach: 'y', lese: Number },
  ]
  const erst = ms.uebernehmeAlt(liste)
  check(erst.join() === 'rekorde.wp1,level.sterne' && ms.get('rekorde.wp1') === 71.25 && ms.get('level.sterne').w1 === 3 && ms.get('x') === undefined && ms.get('y') === undefined, `uebernehmeAlt: Werte übernommen, kaputt und fehlend übersprungen (${erst.join()})`)
  check(ms.get(['migriert', 'rallye-best']) === true && ms.get(['migriert', 'kaputt']) === true && ms.get(['migriert', 'fehlt']) === true, 'uebernehmeAlt: jeder Schlüssel als migriert markiert')
  alt.m.set('rallye-best', '50')
  const zweit = createSpeicher('migration').uebernehmeAlt(liste)
  check(gelesen === 1 && zweit.length === 0 && ms.get('rekorde.wp1') === 71.25, `uebernehmeAlt: alter Schlüssel wird genau einmal gelesen (${gelesen}×)`)
  check(alt.m.get('rallye-best') === '50' && alt.m.has('huepf-sterne'), 'uebernehmeAlt: alte Schlüssel bleiben stehen')
  setzeSpeicher(attrappe({ 'alt-a': '9' }))
  const schon = createSpeicher('schon'); schon.set('rekorde.a', 5)
  check(schon.uebernehmeAlt([{ schluessel: 'alt-a', nach: 'rekorde.a', lese: Number }]).length === 0 && schon.get('rekorde.a') === 5, 'uebernehmeAlt: vorhandener neuer Wert bleibt')
  setzeSpeicher({ getItem() { throw new Error('zu') }, setItem() { throw new Error('zu') } })
  const gesperrt = createSpeicher('gesperrt')
  check(!wirft(() => gesperrt.uebernehmeAlt(liste)) && gesperrt.get(['migriert', 'rallye-best']) === undefined, 'uebernehmeAlt: ohne localStorage kein Wurf, nichts markiert')
  check(!wirft(() => gesperrt.uebernehmeAlt(null)) && !wirft(() => gesperrt.uebernehmeAlt([null, { schluessel: 3 }])), 'uebernehmeAlt: schiefe Liste wirft nicht')
}

// --- Menü ohne Browser: kleine DOM-Attrappe -------------------------------------------------------------------------
// Gerade so viel DOM, wie menue.js braucht: Elemente, Klassen, dataset, einfache Selektoren, Klick mit Blasen.
function dom() {
  const doc = { activeElement: null }
  const camel = s => s.replace(/-([a-z])/g, (_, c) => c.toUpperCase())
  function attr(el, name) {
    if (name.startsWith('data-')) return el.dataset[camel(name.slice(5))]
    if (name === 'type') return el.type
    return el.attrs.get(name)
  }
  function passt(el, sel) {
    let rest = sel.trim()
    const tag = /^[a-z][a-z0-9]*/i.exec(rest)
    if (tag) { if (el.tagName !== tag[0].toUpperCase()) return false; rest = rest.slice(tag[0].length) }
    while (rest) {
      let m
      if ((m = /^\.([\w-]+)/.exec(rest))) { if (!el.classList.contains(m[1])) return false }
      else if ((m = /^\[([\w-]+)(?:=("?)([^"\]]*)\2)?\]/.exec(rest))) { const v = attr(el, m[1]); if (m[3] === undefined ? v === undefined || v === null : String(v) !== m[3]) return false }
      else if ((m = /^:not\(:disabled\)/.exec(rest))) { if (el.disabled) return false }
      else throw new Error('Selektor kann die Attrappe nicht: ' + sel)
      rest = rest.slice(m[0].length)
    }
    return true
  }
  const trifft = (el, sel) => sel.split(',').some(t => passt(el, t))
  function* unter(el) { for (const k of el.children) { yield k; yield* unter(k) } }
  function element(tag) {
    const el = {
      tagName: tag.toUpperCase(), children: [], parentElement: null, ownerDocument: doc, attrs: new Map(), dataset: {}, hoerer: {},
      hidden: false, disabled: false, type: '', className: '', _text: '', scrollHeight: 0, clientHeight: 0,
      get classList() {
        const liste = () => el.className.split(/\s+/).filter(Boolean)
        return {
          contains: c => liste().includes(c),
          add: c => { if (!liste().includes(c)) el.className = [...liste(), c].join(' ') },
          remove: c => { el.className = liste().filter(x => x !== c).join(' ') },
          toggle: (c, an) => { const jetzt = liste().includes(c), soll = an === undefined ? !jetzt : !!an; if (soll && !jetzt) el.className = [...liste(), c].join(' '); if (!soll && jetzt) el.className = liste().filter(x => x !== c).join(' ') },
        }
      },
      get textContent() { return el._text + el.children.map(k => k.textContent).join('') },
      set textContent(t) { el.children.forEach(k => { k.parentElement = null }); el.children = []; el._text = String(t ?? '') },
      setAttribute(k, v) { el.attrs.set(k, String(v)) }, getAttribute: k => el.attrs.get(k) ?? null,
      append(...neu) { for (let k of neu) { if (typeof k === 'string') { const t = element('#text'); t._text = k; k = t } k.parentElement?.children.splice(k.parentElement.children.indexOf(k), 1); k.parentElement = el; el.children.push(k) } },
      replaceChildren() { el.children.forEach(k => { k.parentElement = null }); el.children = []; el._text = '' },
      remove() { const p = el.parentElement; if (p) { p.children.splice(p.children.indexOf(el), 1); el.parentElement = null } },
      addEventListener(n, f) { (el.hoerer[n] ||= []).push(f) }, removeEventListener(n, f) { el.hoerer[n] = (el.hoerer[n] || []).filter(x => x !== f) },
      contains(x) { for (let p = x; p; p = p.parentElement) if (p === el) return true; return false },
      closest(sel) { for (let p = el; p; p = p.parentElement) if (p.tagName !== '#TEXT' && trifft(p, sel)) return p; return null },
      querySelector: sel => { for (const k of unter(el)) if (k.tagName !== '#TEXT' && trifft(k, sel)) return k; return null },
      querySelectorAll: sel => [...unter(el)].filter(k => k.tagName !== '#TEXT' && trifft(k, sel)),
      getClientRects() { for (let p = el; p; p = p.parentElement) if (p.hidden) return []; return el.parentElement || el === doc.body ? [{}] : [] },
      getBoundingClientRect: () => ({ top: 0, bottom: 0, left: 0, right: 0 }),
      focus() { doc.activeElement = el },
      click() { if (el.disabled) return; for (let p = el; p; p = p.parentElement) for (const f of p.hoerer.click || []) f({ target: el, currentTarget: p }) },
    }
    return el
  }
  doc.createElement = element
  doc.createElementNS = (ns, tag) => element(tag)
  doc.head = element('head'); doc.body = element('body')
  doc.defaultView = { addEventListener() {}, removeEventListener() {}, requestAnimationFrame: () => 1, cancelAnimationFrame() {}, navigator: {}, Event: class { constructor(t) { this.type = t } } }
  const slot = () => { const s = element('div'); s.hidden = true; doc.body.append(s); return s }
  return { doc, start: slot(), ende: slot(), pause: slot() }
}
{
  const { start, ende, pause } = dom(), log = []
  const menue = createMenue({ startSlot: start, endeSlot: ende, pauseSlot: pause, titel: 'Strassenrausch', auf: (a, d) => log.push(a + (d === undefined ? '' : ':' + JSON.stringify(d))) })
  menue.zeige('start', { titel: 'Strassenrausch', pitch: 'Nachts quer durch die Stadt.', bild: 'assets/titel.jpg', bestwerte: [{ name: 'Bestzeit', wert: '1:23,4' }, { name: 'Punkte', wert: null }, { wert: 'ohne Name' }] })
  const root = start.querySelector('.sw-m-start')
  check(!start.hidden && menue.offen() === 'start' && root?.querySelector('h2')?.textContent === 'Strassenrausch' && root.querySelector('.sw-m-pitch').textContent === 'Nachts quer durch die Stadt.', 'Menü start: Slot offen, Titel und Satz')
  check(root.querySelector('img').src === 'assets/titel.jpg' && root.querySelector('img').alt === '', 'Menü start: Bild mit leerem alt')
  const best = root.querySelectorAll('dt').map(d => d.textContent).join() + '|' + root.querySelectorAll('dd').map(d => d.textContent).join()
  check(best === 'Bestzeit,Punkte|1:23,4,–', `Menü start: Bestwerte, leerer Wert als –, ohne Namen weggelassen (${best})`)
  const los = root.querySelector('[data-f="start"]')
  check(los?.textContent === 'Los' && los.classList.contains('sw-m-haupt') && los.ownerDocument.activeElement === los, 'Menü start: Knopf „Los“ als Hauptknopf mit Fokus')
  los.click(); root.querySelector('[data-f="einstellungen"]').click()
  check(log.join() === 'start,einstellungen', `Menü start: Los meldet start, Einstellungen meldet einstellungen (${log.join()})`)
  menue.zeige('einstellungen', { zeilen: [{ key: 'music', label: 'Musik', typ: 'schalter', wert: true }] })
  check(menue.offen() === 'einstellungen' && root.hidden && start.querySelector('.sw-m-einstellungen'), 'Menü start: Einstellungen legen sich darüber')
  start.querySelector('[data-f="zurueck"]').click()
  check(!root.hidden && menue.offen() === 'start' && log.at(-1) === 'zurueck', 'Menü start: Zurück zeigt den Startschirm wieder')
  menue.zeige('start', { titel: 'Strassenrausch', knopf: 'Rennen starten', bestwerte: [] })
  check(start.querySelector('[data-f="start"]').textContent === 'Rennen starten' && !start.querySelector('dl') && !start.querySelector('img'), 'Menü start: eigener Knopf-Text, ohne Bestwerte und Bild kein Kasten')
  menue.zeige('start', { titel: 'X', knopf: null })
  check(!start.querySelector('[data-f="start"]') && start.querySelector('[data-f="einstellungen"]'), 'Menü start: knopf null = nur Einstellungen (Start-Knopf des Hubs)')
  menue.zu('start')
  check(start.hidden && menue.offen() === null, 'Menü start: zu() blendet den Slot wieder aus')

  // Wörter: Standard = Häuserkampf, Override aus kampagne.worte
  const daten = { missionen: [{ id: 'm1', name: 'Wald', ort: 'Nebel', text: 'Kurz', offen: true, sterne: 1 }, { id: 'm2', name: 'Küste', offen: false }], gewaehlt: 'm1', stufe: 'normal' }
  menue.zeige('missionen', daten)
  const texte = sel => start.querySelectorAll(sel).map(e => e.textContent).join('|')
  check(texte('.sw-m-marke') === 'Einsätze|Einsatzbesprechung' && texte('.sw-m-nr') === 'Einsatz 1|Einsatz 2' && texte('.sw-m-wahl') === 'Rekrut|Soldat|Veteran' && menue.worte.starten === 'Einsatz starten', 'Menü Wörter: Standard sind die Häuserkampf-Wörter')
  menue.zeige('abschluss', { geschafft: true, sterne: 2, zeilen: [], naechste: true })
  check(ende.querySelectorAll('.sw-m-knopf').map(e => e.textContent).join('|') === 'Nächste Mission|Missionen' && !ende.querySelector('.sw-m-rekord'), 'Menü Wörter: Abschluss mit Nächste Mission / Missionen, ohne Rekord kein Abzeichen')
  menue.dispose()

  const d2 = dom()
  const renn = createMenue({ startSlot: d2.start, endeSlot: d2.ende, pauseSlot: d2.pause, worte: { worte: { einheit: 'Rennen', einheiten: 'Strecken', kopf: 'Strecken', besprechung: 'Streckeninfo', naechste: 'Nächstes Rennen', starten: 'Rennen starten', stufen: ['Leicht', 'Mittel', 'Profi'] } } })
  renn.zeige('missionen', daten)
  const t2 = sel => d2.start.querySelectorAll(sel).map(e => e.textContent).join('|')
  check(t2('.sw-m-marke') === 'Strecken|Streckeninfo' && t2('.sw-m-nr') === 'Rennen 1|Rennen 2' && t2('.sw-m-wahl') === 'Leicht|Mittel|Profi' && renn.worte.starten === 'Rennen starten', `Menü Wörter: Override aus kampagne.worte (${t2('.sw-m-nr')})`)
  renn.zeige('pause', { ziele: [] })
  renn.zeige('abschluss', { geschafft: true, sterne: 3, zeilen: [{ label: 'Platz', wert: '1.', punkte: 1500 }], naechste: true, rekord: true })
  check(d2.pause.querySelector('[data-f="menue"]').textContent === 'Strecken' && d2.ende.querySelector('[data-f="naechste"]').textContent === 'Nächstes Rennen' && d2.ende.querySelector('[data-f="menue"]').textContent === 'Strecken', 'Menü Wörter: Pause und Abschluss nutzen die eigenen Wörter')
  check(d2.ende.querySelector('.sw-m-rekord')?.textContent === 'Neuer Rekord', 'Menü Abschluss: rekord zeigt „Neuer Rekord“')
  const teil = menueWorte({ einheit: 'Level' })
  check(teil.einheit === 'Level' && teil.einheiten === 'Missionen' && teil.stufen.join() === 'Rekrut,Soldat,Veteran' && menueWorte(null).kopf === 'Einsätze' && menueWorte({ stufen: ['a'] }).stufen.length === 3, 'menueWorte: Lücken aus den Standard-Wörtern, falsche Stufen ignoriert')
  renn.dispose()
}

// --- Wegenetz ---------------------------------------------------------------------------------------------------
{
  const n = createNetz()
  // Raster 5 x 5 im Abstand 2 m, id = z * 5 + x
  for (let z = 0; z < 5; z++) for (let x = 0; x < 5; x++) n.knoten(x * 2, 0, z * 2, x === 2 && z === 2 ? 'mitte' : '')
  for (let z = 0; z < 5; z++) for (let x = 0; x < 5; x++) { const id = z * 5 + x; if (x < 4) n.kante(id, id + 1); if (z < 4) n.kante(id, id + 5) }
  const laenge = w => w.slice(1).reduce((s, id, i) => { const a = n.pos(w[i]), b = n.pos(id); return s + Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]) }, 0)
  check(n.groesse() === 25 && n.tag(12) === 'mitte' && n.pos(12).join() === '4,0,4' && n.pos(99) === null && n.nachbarn(12).sort((a, b) => a - b).join() === '7,11,13,17', 'Netz: Knoten, Lage, Tag, Nachbarn')
  const gerade = n.weg(10, 14)
  check(gerade.join() === '10,11,12,13,14', `Netz: A* findet den geraden Weg (${gerade})`)
  const quer = n.weg(0, 24)
  check(quer[0] === 0 && quer.at(-1) === 24 && quer.length === 9 && Math.abs(laenge(quer) - 16) < 1e-9, 'Netz: kürzester Weg quer durchs Raster (16 m)')
  check(n.weg(7, 7).join() === '7' && n.weg(0, 99) === null && n.weg(-1, 3) === null, 'Netz: Start = Ziel und unbekannte Knoten')

  // Abkürzung mit eigenen Kosten unter der Luftlinie muss trotzdem gefunden werden (Schätzung bleibt zulässig)
  const insel = n.knoten(100, 0, 100)
  check(n.weg(0, insel) === null, 'Netz: null ohne Verbindung')
  const ab = n.knoten(8, 3, 0, 'treppe')
  n.kante(4, ab); n.kante(ab, insel, 1)
  check(n.weg(0, insel).join() === `0,1,2,3,4,${ab},${insel}`, 'Netz: Kante mit Kosten unter der Luftlinie wird gefunden')
  check(n.weg(20, insel).at(-1) === insel && n.weg(0, 24).length === 9 && Math.abs(laenge(n.weg(0, 24)) - 16) < 1e-9, 'Netz: Wege bleiben kürzeste, nachdem eine billige Kante dazukam')

  // Ein billiger Umweg über einen fernen Knoten schlägt den geraden Weg, obwohl er von der Luftlinie wegführt
  const u = createNetz(), uS = u.knoten(0, 0, 0), uM = u.knoten(5, 0, 0), uZ = u.knoten(10, 0, 0), uF = u.knoten(0, 0, 50)
  u.kante(uS, uM); u.kante(uM, uZ); u.kante(uS, uF, 1); u.kante(uF, uZ, 1)
  check(u.weg(uS, uZ).join() === `${uS},${uF},${uZ}`, 'Netz: billiger Umweg wird gefunden (Schätzung überschätzt nicht)')

  // strafe: Gefahr auf der Mittelreihe → der Weg weicht aus
  const gefahr = new Set([11, 12, 13])
  const flanke = n.weg(10, 14, { strafe: (a, b) => (gefahr.has(b) ? 20 : 0) })
  check(!flanke.some(id => gefahr.has(id)) && flanke[0] === 10 && flanke.at(-1) === 14 && Math.abs(laenge(flanke) - 12) < 1e-9, `Netz: strafe lenkt auf den kürzesten Flankenweg (${flanke})`)
  check(n.weg(10, 14).join() === '10,11,12,13,14', 'Netz: ohne strafe wieder der gerade Weg (Suchpuffer sauber)')
  const klein = n.weg(10, 14, { strafe: (a, b) => (gefahr.has(b) ? 0.1 : 0) })
  check(klein.join() === '10,11,12,13,14', 'Netz: kleine Strafe lohnt den Umweg nicht')
  const mauer = n.weg(0, 24, { strafe: (a, b) => ((a < 10) !== (b < 10) ? Infinity : 0) })
  check(mauer === null, 'Netz: strafe Infinity sperrt Kanten')
  const neg = n.weg(10, 14, { strafe: () => -5 })
  check(neg.join() === '10,11,12,13,14', 'Netz: negative Strafe wird ignoriert')

  // naechster
  check(n.naechster(4.4, 0.2, 3.7) === 12 && n.naechster(8, 2.9, 0.3) === ab && n.naechster(8, 0.5, 0.3) === 4, 'Netz: naechster beachtet die Höhe')
  check(n.naechster(0, 50, 0) === -1 && n.naechster(0, 50, 0, { maxDy: 100 }) === ab && createNetz().naechster(0, 0, 0) === -1, 'Netz: naechster ohne Treffer = -1, maxDy einstellbar')
  const out = [0, 0, 0]
  check(n.pos(ab, out) === out && out.join() === '8,3,0', 'Netz: pos füllt ein übergebenes Feld')

  // Gegenprobe gegen Dijkstra auf einem größeren Zufallsnetz (fester Seed), dazu die Laufzeit
  let seed = 12345
  const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296
  const g = createNetz(), kanten = []
  for (let i = 0; i < 400; i++) g.knoten(rnd() * 120, rnd() < 0.3 ? 3 : 0, rnd() * 120)
  for (let i = 0; i < 400; i++) for (let j = i + 1; j < 400; j++) {
    const a = g.pos(i), b = g.pos(j), d = Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2])
    if (d < 11) { const k = d * (1 + rnd()); g.kante(i, j, k); kanten.push([i, j, k]) }
  }
  const dijkstra = (von, zu) => {
    const dist = new Array(400).fill(Infinity), fertig = new Array(400).fill(false); dist[von] = 0
    for (;;) {
      let a = -1
      for (let i = 0; i < 400; i++) if (!fertig[i] && dist[i] < Infinity && (a < 0 || dist[i] < dist[a])) a = i
      if (a < 0 || a === zu) return dist[zu]
      fertig[a] = true
      for (const [i, j, k] of kanten) { if (i === a && dist[a] + k < dist[j]) dist[j] = dist[a] + k; if (j === a && dist[a] + k < dist[i]) dist[i] = dist[a] + k }
    }
  }
  const kostenVon = w => w.slice(1).reduce((s, id, i) => s + kanten.find(([a, b]) => (a === w[i] && b === id) || (b === w[i] && a === id))[2], 0)
  let gleich = true, gefunden = 0
  for (let i = 0; i < 25; i++) {
    const a = Math.floor(rnd() * 400), b = Math.floor(rnd() * 400), w = g.weg(a, b), soll = dijkstra(a, b)
    if (w) gefunden++
    gleich &&= w ? Math.abs(kostenVon(w) - soll) < 1e-6 : soll === Infinity
  }
  check(gleich && gefunden > 15, `Netz: 25 Zufallswege so kurz wie bei Dijkstra (${gefunden} verbunden, ${kanten.length} Kanten)`)
  const tA = performance.now()
  for (let i = 0; i < 2000; i++) g.weg(i % 400, (i * 37 + 11) % 400)
  const jeWeg = (performance.now() - tA) / 2000
  check(jeWeg < 0.5, `Netz: ${jeWeg.toFixed(3)} ms je Weg bei 400 Knoten`)
}

const ms = performance.now() - t0
check(ms < 2000, `Laufzeit ${ms.toFixed(0)} ms (unter 2 s)`)
// --- Waffen-Bauteile: Drehkörper zeigen immer nach außen (sonst ist das Schaftrohr von hinten durchsichtig) --------
{
  const { build } = await import('esbuild'), { tmpdir } = await import('node:os'), { join } = await import('node:path'), { rmSync } = await import('node:fs'), { pathToFileURL, fileURLToPath } = await import('node:url')
  const aus = join(tmpdir(), `kit-kern-parts-${process.pid}.mjs`)
  await build({ entryPoints: [fileURLToPath(new URL('../src/kit/foot/parts.js', import.meta.url))], bundle: true, format: 'esm', platform: 'node', outfile: aus, logLevel: 'error' })
  const { dreh, grobGebaut } = await import(pathToFileURL(aus).href); rmSync(aus)
  const volumen = g => { const p = (g.index ? g.toNonIndexed() : g).attributes.position.array; let v = 0; for (let i = 0; i < p.length; i += 9) v += p[i] * (p[i + 4] * p[i + 8] - p[i + 5] * p[i + 7]) - p[i + 1] * (p[i + 3] * p[i + 8] - p[i + 5] * p[i + 6]) + p[i + 2] * (p[i + 3] * p[i + 7] - p[i + 4] * p[i + 6]); return v / 6 }
  const rohr = [[0.06, 0.0165], [0.07, 0.0145], [0.25, 0.0145]], um = [...rohr].reverse()
  check(volumen(dreh(rohr)) > 0 && volumen(dreh(um)) > 0, 'Waffen: Rohr ist von außen zu sehen, egal in welcher Richtung das Profil steht')
  check(grobGebaut(true, () => volumen(dreh(rohr))) > 0 && dreh(rohr, 6, true) && volumen(dreh(rohr, 20, true)) < 0, 'Waffen: grobe Bauweise und Hohlform stimmen')
}
console.log(fail ? `\n${fail} Fehler` : '\nKit-Kern: alles in Ordnung')
process.exit(fail ? 1 : 0)
