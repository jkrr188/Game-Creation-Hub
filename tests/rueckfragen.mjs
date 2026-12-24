// Selbsttest Rückfragen-Karten (ohne Browser): Antwort-Prüfung, Karten-Logik, Route /api/fragen
// und Chat-Auftrag mit Antworten gegen den Ersatz-Claude.
import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import { rmSync, readFileSync, existsSync } from 'node:fs'
import { setTimeout as sleep } from 'node:timers/promises'
import { parseFragen, cleanAntworten, antwortBlock, STUFEN, ANNAHMEN } from '../tools/rueckfragen.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }

// ---------- Antwort von Claude prüfen ----------
const F = (frage, antworten, empfohlen = 0) => ({ frage, antworten, empfohlen })
const wrap = fragen => JSON.stringify({ type: 'result', is_error: false, result: 'Klar:\n```json\n' + JSON.stringify({ fragen }) + '\n```' })
check(parseFragen('das ist kein JSON', 4).length === 0 && parseFragen('{"fragen": [', 4).length === 0 && parseFragen('', 4).length === 0 && parseFragen(null, 4).length === 0, 'Kein oder kaputtes JSON: keine Fragen')
check(parseFragen('{"fragen":"x"}', 4).length === 0 && parseFragen('{"queries":[]}', 4).length === 0 && parseFragen('[1,2]', 4).length === 0, 'Falsche Form: keine Fragen')
check(parseFragen(JSON.stringify({ type: 'result', is_error: true, result: wrap([F('Wie schnell?', ['a', 'b'])]) }), 4).length === 0, 'Fehler-Antwort der CLI: keine Fragen')
const viele = Array.from({ length: 9 }, (_, i) => F(`Frage Nummer ${i}?`, ['Ja', 'Nein']))
check(parseFragen(wrap(viele), 2).length === 2 && parseFragen(wrap(viele), 4).length === 4 && parseFragen(wrap(viele), 6).length === 6, 'Zu viele Fragen werden auf die gewählte Anzahl gekürzt')
check(parseFragen(wrap(viele), 0).length === 0 && parseFragen(wrap(viele), 99).length === 8, 'Anzahl 0 = keine, nie mehr als 8')
const gemischt = parseFragen(wrap([F('Nur eine?', ['Ja']), F('Fünf?', ['1', '2', '3', '4', '5']), F('Leer?', []), F('Passt das?', ['Ja', 'Nein', 'Vielleicht'], 2), F('Vier?', ['a', 'b', 'c', 'd'], 3)]), 6)
check(gemischt.map(f => f.frage).join() === 'Passt das?,Vier?' && gemischt[0].empfohlen === 2 && gemischt[1].empfohlen === 3, 'Fragen mit weniger als 2 oder mehr als 4 Antworten fallen weg')
const schief = parseFragen(wrap([F('  Welche   Farbe? ', [' Rot ', 'Rot', '', 'Blau', 7], 3), F('Welche Farbe?', ['a', 'b']), F('Ohne Empfehlung?', ['a', 'b'], 9), F('Text statt Zahl?', ['a', 'b'], '1'), { frage: 5, antworten: ['a', 'b'] }, null, 'x', F('Dinge?', [{}, ['x'], 'a', 'b'])]), 6)
check(schief.length === 4 && schief[0].frage === 'Welche Farbe?' && schief[0].antworten.join() === 'Rot,Blau,7' && schief[0].empfohlen === 1, `Texte gesäubert, doppelte Antworten/Fragen raus, Empfehlung zeigt weiter auf „Blau“ (${JSON.stringify(schief[0])})`)
check(schief[1].empfohlen === 0 && schief[2].empfohlen === 0 && schief[3].antworten.join() === 'a,b', 'Ungültige Empfehlung = erste Antwort, Nicht-Texte als Antwort fallen weg')
check(parseFragen(JSON.stringify({ fragen: [F('Direkt als Text?', ['a', 'b'])] }), 2).length === 1 && parseFragen(JSON.stringify([{ type: 'system' }, { type: 'result', result: JSON.stringify({ fragen: [F('Als Liste?', ['a', 'b'])] }) }]), 2).length === 1, 'Liest reinen Text und CLI-Ausgabe als Liste')
check(parseFragen(wrap([F('x'.repeat(500), ['y'.repeat(500), 'b'])]), 2)[0].frage.length === 200 && parseFragen(wrap([F('x'.repeat(500), ['y'.repeat(500), 'b'])]), 2)[0].antworten[0].length === 90, 'Überlange Texte werden gekürzt')
const qa = cleanAntworten([{ frage: ' Wie\nstark? ', antwort: ' Mittel ' }, { frage: 'Leer?', antwort: ' ' }, null, { frage: '', antwort: 'x' }, ...Array.from({ length: 12 }, (_, i) => ({ frage: 'F' + i, antwort: 'A' + i }))])
check(qa.length === 5 && qa[0].frage === 'Wie stark?' && qa[0].antwort === 'Mittel' && cleanAntworten('x').length === 0 && cleanAntworten(undefined).length === 0, `Antworten aus dem Browser gesäubert, höchstens 8 Paare gelesen (${qa.length})`)
check(antwortBlock(qa.slice(0, 2)) === '\n\nAntworten auf Rückfragen:\n- Wie stark? → Mittel\n- F0 → A0' && antwortBlock([]) === '', 'Antwort-Block für Claude: Frage → Antwort')
check(Object.keys(STUFEN).join() === '0,1-2,3-4,viele' && STUFEN[0] === 0 && STUFEN['1-2'] === 2 && STUFEN['3-4'] === 4, 'Stufen 0 · 1–2 · 3–4 · so viele wie nötig')

// ---------- Karte (kleiner Ersatz für das DOM) ----------
class El {
  constructor(tag) { this.tagName = tag; this.kids = []; this.attrs = {}; this.className = ''; this.hidden = false; this.on = {}; this.value = '' }
  append(...n) { this.kids.push(...n) }
  set textContent(t) { this.kids = [String(t)] }
  get textContent() { return this.kids.map(k => typeof k === 'string' ? k : k.textContent).join('') }
  setAttribute(k, v) { this.attrs[k] = String(v) }
  getAttribute(k) { return this.attrs[k] ?? null }
  addEventListener(t, f) { this.on[t] = f }
  focus() { El.fokus = this }
  all(cls, out = []) { for (const k of this.kids) if (typeof k !== 'string') { if (k.className.split(' ').includes(cls)) out.push(k); k.all(cls, out) } return out }
}
const store = new Map()
globalThis.document = { createElement: t => new El(t) }
globalThis.localStorage = { getItem: k => store.get(k) ?? null, setItem: (k, v) => store.set(k, String(v)) }
const ui = await import('../src/hub/rueckfragen.js')
check(ui.ladeStufe() === '0', 'Ohne gespeicherte Wahl: 0 Rückfragen (Chat startet direkt)')
ui.merkeStufe('3-4'); ui.merkeStufe('quatsch')
check(ui.ladeStufe() === '3-4' && store.get('spielwerk-rueckfragen') === '3-4', 'Wahl wird gemerkt, Unsinn nicht')
store.set('spielwerk-rueckfragen', 'kaputt'); check(ui.ladeStufe() === '0', 'Unbekannter gespeicherter Wert = 0')
globalThis.localStorage = { getItem() { throw new Error('gesperrt') }, setItem() { throw new Error('gesperrt') } }
ui.merkeStufe('1-2'); check(ui.ladeStufe() === '0', 'Gesperrter Speicher: kein Absturz')
globalThis.localStorage = { getItem: k => store.get(k) ?? null, setItem: (k, v) => store.set(k, String(v)) }
store.set('spielwerk-rueckfragen', 'viele')
const pick = ui.stufenWahl(), sel = pick.kids[1]
check(pick.kids[0].textContent === 'Rückfragen' && sel.kids.map(o => o.textContent).join(' · ') === '0 · 1–2 · 3–4 · so viele wie nötig' && sel.value === 'viele' && sel.id === 'chatFragen', 'Auswahl „Rückfragen“: 0 · 1–2 · 3–4 · so viele wie nötig, gemerkte Wahl gesetzt')
sel.value = '1-2'; sel.on.change(); check(store.get('spielwerk-rueckfragen') === '1-2', 'Auswahl ändern speichert')

const fragen = [F('Wie stark?', ['Leicht', 'Mittel', 'Stark'], 1), F('Welche Farbe?', ['Rot', 'Blau'], 0), F('Mit Ton?', ['Ja', 'Nein'], 1)]
let los = null, skip = 0
const k = ui.karte(fragen, { los: a => { los = a }, skip: () => { skip++ } })
const boxen = k.all('fr'), knoepfe = b => b.all('fr-a'), an = b => knoepfe(b).filter(x => x.attrs['aria-pressed'] === 'true').map(x => x.kids[0])
check(boxen.length === 3 && boxen.map(b => knoepfe(b).length).join() === '4,3,3' && boxen.every(b => knoepfe(b).at(-1).textContent === 'Eigene Antwort'), 'Karte: je Frage 2–4 Antwort-Knöpfe + „Eigene Antwort“')
check(boxen.map(b => an(b).join()).join('|') === 'Mittel|Rot|Nein' && boxen.every(b => b.all('fr-tag').length === 1 && b.all('fr-tag')[0].textContent === 'Empfohlen') && knoepfe(boxen[0])[1].all('fr-tag').length === 1, 'Empfohlene Antwort markiert und vorgewählt')
check(boxen.every(b => b.all('fr-text')[0].hidden) && boxen[0].attrs['aria-label'] === 'Wie stark?', 'Textfeld erst bei „Eigene Antwort“ sichtbar')
knoepfe(boxen[0])[2].onclick()
check(an(boxen[0]).join() === 'Stark', 'Klick wählt eine andere Antwort (nur eine je Frage)')
knoepfe(boxen[1]).at(-1).onclick()
const feld = boxen[1].all('fr-text')[0]
check(!feld.hidden && El.fokus === feld && an(boxen[1]).join() === 'Eigene Antwort', '„Eigene Antwort“ öffnet das Textfeld und setzt den Fokus')
feld.value = '  Neongrün  '; feld.on.input()
k.all('fr-los')[0].onclick()
check(JSON.stringify(los) === JSON.stringify([{ frage: 'Wie stark?', antwort: 'Stark' }, { frage: 'Welche Farbe?', antwort: 'Neongrün' }, { frage: 'Mit Ton?', antwort: 'Nein' }]), `„Los“ liefert Frage → Antwort (${JSON.stringify(los)})`)
feld.value = '   '; feld.on.input(); k.all('fr-los')[0].onclick()
check(los.length === 2 && !los.some(a => a.frage === 'Welche Farbe?'), 'Leere eigene Antwort fällt weg')
knoepfe(boxen[1])[1].onclick(); check(feld.hidden && an(boxen[1]).join() === 'Blau', 'Zurück auf einen Knopf: Textfeld wieder zu')
k.all('fr-skip')[0].onclick(); check(skip === 1 && k.all('fr-los')[0].textContent === 'Los' && k.all('fr-skip')[0].textContent === 'Überspringen', '„Überspringen“ meldet sich, Knöpfe heißen „Los“ und „Überspringen“')
let w = 0; const warte = ui.warteKarte(() => { w++ }); warte.all('fr-skip')[0].onclick()
check(w === 1 && /überlegt Rückfragen/.test(warte.textContent), 'Warte-Karte mit „Überspringen“')
const sum = ui.zusammenfassung(los)
check(sum.kids.length === 2 && sum.kids[0].textContent === 'Wie stark? Stark', `Kurze Übersicht der Antworten für den Verlauf (${sum.textContent})`)

// ---------- Dienst: Route /api/fragen + Auftrag mit Antworten ----------
const PORT = 5196, BASE = `http://127.0.0.1:${PORT}`, STATE = 'dist/test-state-fragen'
rmSync(STATE, { recursive: true, force: true })
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...process.env, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, SPIELWERK_LAEUFE: STATE + '/laeufe', CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_PRUEFUNG: 'attrappe', SPIELWERK_SKIP_BUILD: existsSync('dist/hub/index.html') ? '1' : '' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'ignore', 'inherit'] })
try {
  let token
  for (let i = 0; i < 480 && !token; i++) { try { token = (await (await fetch(BASE + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1] } catch { } if (!token) await sleep(250) }
  assert.ok(token, 'Dienst läuft und liefert den Schlüssel')
  const H = { 'x-spielwerk-token': token, 'content-type': 'application/json' }
  const post = (path, data, headers = H) => fetch(BASE + path, { method: 'POST', headers, body: JSON.stringify(data) })
  const frag = async data => { const r = await post('/api/fragen', { project: 'unity-schrott-derby', ...data }); return { status: r.status, ...(await r.json()) } }
  const idle = async () => { for (let i = 0; i < 200; i++) { if (!(await (await fetch(BASE + '/api/status', { headers: H })).json()).busy) return; await sleep(100) } throw new Error('Dienst bleibt beschäftigt') }
  const verlauf = () => JSON.parse(readFileSync(`${STATE}/chat.json`, 'utf8'))

  check((await post('/api/fragen', { text: 'x', stufe: '1-2' }, { 'content-type': 'application/json' })).status === 403, 'Rückfragen ohne Schlüssel gesperrt')
  check((await post('/api/fragen', { text: 'x', stufe: '1-2' }, { ...H, 'x-spielwerk-token': 'falsch' })).status === 403, 'Rückfragen mit falschem Schlüssel gesperrt')
  check((await post('/api/fragen', { text: 'x', stufe: '1-2' }, { ...H, origin: 'https://evil.example' })).status === 403, 'Rückfragen von fremder Seite gesperrt')
  check((await fetch(BASE + '/api/fragen', { headers: H })).status === 405, 'Rückfragen nur per POST')
  check((await frag({ text: '  ', stufe: '1-2' })).status === 400 && (await frag({ stufe: '1-2' })).status === 400, 'Leerer Auftrag abgelehnt')
  check((await frag({ text: 'x', stufe: '9' })).status === 400 && (await frag({ text: 'x' })).status === 400 && (await frag({ text: 'x', stufe: 'constructor' })).status === 400 && (await frag({ text: 'x', stufe: 2 })).status === 400, 'Unbekannte Stufe abgelehnt')

  const a = await frag({ text: 'Mach die Gegner stärker', stufe: '1-2' })
  check(a.status === 200 && a.fragen.length === 2, `1–2: höchstens 2 Fragen (${a.fragen?.length})`)
  check(/Schrott/i.test(a.fragen[0].frage) && a.fragen[0].antworten.join() === 'Leicht,Mittel,Stark' && a.fragen[0].empfohlen === 1, `Claude bekommt das aktive Spiel, Antworten + Empfehlung kommen an (${a.fragen[0].frage})`)
  check(a.fragen[1].frage === 'Anzahl laut Auftrag: 1 bis 2' && a.fragen[1].empfohlen === 0, `Frage mit nur einer Antwort übersprungen, Anzahl im Auftrag, ungültige Empfehlung = 0 (${a.fragen[1].frage})`)
  const b = await frag({ text: 'Mach die Gegner stärker', stufe: '3-4' })
  check(b.fragen.length === 4 && b.fragen[1].frage === 'Anzahl laut Auftrag: 3 bis 4' && b.fragen[2].frage === 'Welche Farbe?' && b.fragen.every(f => f.antworten.length >= 2 && f.antworten.length <= 4), `3–4: höchstens 4, Frage mit 5 Antworten übersprungen (${b.fragen.map(f => f.frage).join(' | ')})`)
  const c = await frag({ text: 'Mach die Gegner stärker', stufe: 'viele' })
  check(c.fragen.length === 6 && /höchstens 6/.test(c.fragen[1].frage), `So viele wie nötig: höchstens 6 (${c.fragen.length})`)
  const n = await frag({ text: 'Mach die Gegner stärker', stufe: '0' })
  check(n.status === 200 && n.fragen.length === 0, '0: keine Fragen, Claude wird nicht gefragt')
  const kaputt = await frag({ text: 'KAPUTT', stufe: '3-4' })
  check(kaputt.status === 200 && kaputt.fragen.length === 0, 'Kaputte Antwort: leere Liste statt Fehler (Chat läuft direkt weiter)')
  const fehler = await frag({ text: 'FRAGENFEHLER', stufe: '3-4' })
  check(fehler.status === 200 && fehler.fragen.length === 0 && fehler.grund === 'Fehler', 'Claude-Aufruf scheitert: leere Liste statt Fehler')
  const keine = await frag({ text: 'KEINEFRAGEN bitte', stufe: 'viele' })
  check(keine.status === 200 && keine.fragen.length === 0, 'Claude hat keine Fragen: leere Liste')
  const fremd = await frag({ text: 'Mach was', stufe: '1-2', project: '../tools' })
  check(fremd.status === 200 && fremd.fragen.length === 2 && /unbekannt/.test(fremd.fragen[0].frage), `Ungültiges Spiel wird nicht gelesen (${fremd.fragen[0]?.frage})`)

  // Neue Runde bricht eine noch laufende ab (nie zwei Hilfs-Aufrufe gleichzeitig)
  const t0 = Date.now(), langsam = frag({ text: 'FRAGENLANGSAM', stufe: '1-2' })
  await sleep(400)
  const [alt, neu] = await Promise.all([langsam, frag({ text: 'Zweiter Auftrag', stufe: '1-2' })])
  check(alt.fragen.length === 0 && alt.grund === 'abgebrochen' && neu.fragen.length === 2 && Date.now() - t0 < 10000, `Neue Runde bricht die alte ab (${Date.now() - t0} ms)`)

  // Auftrag mit Antworten: Verlauf zeigt Auftrag + Antworten, Claude bekommt den Block
  const antworten = [{ frage: 'Wie stark?', antwort: 'Mittel' }, { frage: 'Welche Farbe?', antwort: 'Neongrün' }]
  check((await post('/api/chat', { text: 'Mach die Gegner stärker', project: 'unity-schrott-derby', antworten, annahmen: true })).status === 200, 'Auftrag mit Antworten angenommen')
  await sleep(300); await idle()
  let v = verlauf(), u = v.find(m => m.role === 'user'), cl = v.find(m => m.role === 'claude')
  check(u.text === 'Mach die Gegner stärker' && JSON.stringify(u.antworten) === JSON.stringify(antworten), `Verlauf: Auftrag ohne Block, Antworten als kurze Liste (${JSON.stringify(u.antworten)})`)
  check(cl.text.includes('Echo: Mach die Gegner stärker\n\nAntworten auf Rückfragen:\n- Wie stark? → Mittel\n- Welche Farbe? → Neongrün |') && !cl.text.includes('annahmen=ja'), `Claude bekommt Auftrag + „Antworten auf Rückfragen“, ohne Annahmen-Hinweis (${cl.text.slice(0, 120).replace(/\n/g, '⏎')})`)
  check(cl.text.includes('sperre=true'), 'Rechte des Hub-Claude unverändert (Sperrliste aktiv)')
  const mitGespraech = await frag({ text: 'Und jetzt?', stufe: '1-2' })
  check(/mit Gespräch/.test(mitGespraech.fragen[1].frage), 'Rückfragen kennen das bisherige Gespräch')

  // Ohne Antworten (0 oder übersprungen): Claude soll seine Annahmen nennen
  await post('/api/chat', { text: 'Nur ein Auftrag', project: 'unity-schrott-derby', annahmen: true })
  await sleep(300); await idle()
  v = verlauf(); u = v.filter(m => m.role === 'user').at(-1); cl = v.filter(m => m.role === 'claude').at(-1)
  check(u.text === 'Nur ein Auftrag' && !('antworten' in u) && /^Echo: Nur ein Auftrag \| resume=sess-1 .*annahmen=ja$/.test(cl.text), `Ohne Antworten: Annahmen-Hinweis geht an Claude, steht nicht im Verlauf (${cl.text.slice(-40)})`)
  check(/Annahmen: …/.test(ANNAHMEN) && !ANNAHMEN.includes('\n'), 'Annahmen-Hinweis ist eine Zeile mit „Annahmen: …“')
  await post('/api/chat', { text: 'Wie bisher', project: 'unity-schrott-derby' })
  await sleep(300); await idle()
  cl = verlauf().filter(m => m.role === 'claude').at(-1)
  check(/^Echo: Wie bisher \|/.test(cl.text) && !cl.text.includes('annahmen=ja'), 'Aufträge von anderer Stelle (ohne Angabe) bleiben wie bisher')

  // Während Claude arbeitet: keine Rückfragen-Runde
  await post('/api/chat', { text: 'LANGSAM bitte', project: 'unity-schrott-derby' })
  await sleep(300)
  check((await frag({ text: 'x', stufe: '1-2' })).status === 409, 'Claude arbeitet: Rückfragen abgelehnt (409)')
  await post('/api/stop', {}); await idle()
} catch (e) { console.log('FAIL', e.stack || e); fail++ } finally {
  srv.kill()
  await sleep(200)
  rmSync(STATE, { recursive: true, force: true })
}
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
