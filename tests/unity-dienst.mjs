// Selbsttest Unity-Spiele im Hub-Dienst: anlegen, bauen, starten, Regler, Chat mit Prüf-Runde, Rückgängig – mit Ersatz-Unity und Ersatz-Claude.
import { spawn, execFile, execFileSync } from 'node:child_process'
import { rmSync, existsSync, readFileSync, writeFileSync, appendFileSync, mkdirSync, readdirSync, renameSync, utimesSync } from 'node:fs'
import { join } from 'node:path'
import { liste, finde, unitySlug, alteSzenen, zuerstSzene, quellStand } from '../tools/unity/projekt.mjs'
import { logFehler, logPhase, wirdGebaut } from '../tools/unity/editor.mjs'
import { machPlatz, programmPfad } from '../tools/unity/wunsch.mjs'
import { bauPrompt, planPrompt, fixPrompt, blickPrompt, systemPrompt } from '../tools/vorlagen.mjs'
import { bewerte, PUNKTE, fixAuftrag } from '../tools/checkliste.mjs'
import { mitNode } from '../tools/claude-env.mjs'

const PORT = 5197, BASE = `http://127.0.0.1:${PORT}`, STATE = 'dist/test-unity', P = 'unity/GameCreationHub'
const SLUG = 'hub-selbsttest-ae', ORDNER = `${P}/Assets/Spiele/${SLUG}`, ID = 'unity-' + SLUG
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
{ // Snap-Node (Ubuntu): Claude muss das Programm selbst finden, nicht den Snap-Starter, sonst fehlt die Ausgabe von hub.mjs
  const p = mitNode({ PATH: '/snap/bin:/usr/bin', A: '1' }, '/snap/node/1/bin/node'), q = mitNode({ PATH: '/x' }, '/opt/app/electron')
  check(p.PATH === '/snap/node/1/bin:/snap/bin:/usr/bin' && p.A === '1' && q.PATH === '/x', 'Claude ruft Node direkt auf')
}
const sleep = ms => new Promise(r => setTimeout(r, ms))
const EIGEN = `${P}/Assets/Spiele/hub-selbsttest-eigen`, DATEN = `${P}/Assets/Daten/hub-selbsttest-eigen`, FREMD = `${P}/Assets/Daten/hub-selbsttest`, FAKE = `${P}/Library/Hub/fake-unity.json`
// Übrig gebliebene Spiele aus der Kopie zum Spielen beenden (nur die des Selbsttests)
const KOPIEN = `${P}/Builds/.laeuft`
const weg = () => { for (const k of existsSync(KOPIEN) ? readdirSync(KOPIEN).filter(x => x.startsWith(SLUG)) : []) { try { process.kill(-JSON.parse(readFileSync(`${KOPIEN}/${k}/lauf.json`)).pid, 'SIGKILL') } catch { } rmSync(`${KOPIEN}/${k}`, { recursive: true, force: true }) } for (const f of [EIGEN, DATEN, FREMD, FAKE, `${P}/Library/Hub/szenen-hub-selbsttest-eigen.json`]) rmSync(f, { recursive: true, force: true }); rmSync(`${P}/Builds/hub-selbsttest-eigen`, { recursive: true, force: true }); rmSync(ORDNER, { recursive: true, force: true }); rmSync(ORDNER + '.meta', { force: true }); rmSync(`${P}/Builds/${SLUG}`, { recursive: true, force: true }) }

// ---------- Ohne Dienst ----------
check(unitySlug('unity-motocross') === 'motocross' && !unitySlug('motocross') && !unitySlug('unity-../x'), 'Kennung unity-<slug>, nichts anderes')
check(liste('.').every(s => s.szene.startsWith('Assets/') && s.programm.includes(P)), `Spiele im Projekt: ${liste('.').map(s => s.slug).join(', ') || 'keine'}`)
check(logPhase('[Package Manager] Done\nStart importing Assets/a.png using Guid(1)\n -> (artifact id: 2)\n') === 'Dateien einlesen' && logPhase('Start importing a\nCompiling shader "HDRP/Lit" pass "GBuffer"\n') === 'Grafik vorbereiten (Shader)' && logPhase('Compiling shader "HDRP/Lit"\n[Licensing::Client] Successfully resolved entitlement details\n') === 'Grafik vorbereiten (Shader)' && logPhase('Build Report\nLoaded scene \'Temp/__Backupscenes/0.backup\'\n[Package Manager] Server process was shutdown\n') === 'Programm schreiben' && logPhase('nichts') === null, 'Aktueller Schritt aus dem Unity-Log')
check(logFehler('x\nAssets/a.cs(3,7): error CS1002: ; expected\nAssets/a.cs(3,7): error CS1002: ; expected\n').length === 1, 'C#-Fehler aus dem Unity-Log, ohne Doppelte')
{
  const alle = { typ: 'neu', pfad: 'gruendlich', spiel: ID, text: 'Test', plan: null, bilder: ['a.jpg'], runde: 2, max: 3 }
  const t = [bauPrompt(alle), planPrompt(alle), fixPrompt(alle), blickPrompt(alle), systemPrompt()]
  check(t.every(x => !/\{\{|games\/|game\.js|kit-api/.test(x)) && t[0].includes(ORDNER), 'Unity-Prompts: eigener Ordner, keine Reste vom Browser-Baukasten')
  const cl = bewerte({ version: 1, verfuegbar: true, start: { ok: false, fehler: 'Assets/x.cs:3: kaputt' } }, { slug: ID })
  check(cl.punkte.length === PUNKTE.length && cl.pflichtOffen === 1 && fixAuftrag(cl, 'laeuft.unity-start')?.pfad === 'schnell', 'Checkliste für Unity mit Beheben-Auftrag')
}

// ---------- Mit Dienst ----------
weg(); rmSync(STATE, { recursive: true, force: true }); mkdirSync('dist/hub', { recursive: true })
if (!existsSync('dist/hub/index.html')) writeFileSync('dist/hub/index.html', '<html><head></head></html>')
const credits = readFileSync('CREDITS.md', 'utf8')
const UENV = { ...process.env, SPIELWERK_UNITY: join(process.cwd(), 'tests/fixtures/fake-unity.mjs'), SPIELWERK_REP_LADEN: '0' }
const startDienst = () => spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...UENV, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, SPIELWERK_LAEUFE: STATE + '/laeufe', SPIELWERK_SKIP_BUILD: '1', CLAUDE_BIN: join(process.cwd(), 'tests/fixtures/fake-claude.mjs') }, stdio: ['ignore', 'ignore', 'inherit'] })
// Der erste Schnappschuss liest alle Unity-Quellen (rund 900 MB): mit kaltem Plattenspeicher bis 40 s, länger als chat() wartet. Darum hier vorweg.
mkdirSync(STATE, { recursive: true })
execFileSync('git', ['add', '-A', '--', P + '/Assets', 'CREDITS.md'], { env: { ...process.env, GIT_INDEX_FILE: join(process.cwd(), STATE, 'snap-unity.idx') } })
let srv = startDienst()
const H = { 'content-type': 'application/json' }
const verbinde = async () => {
  for (let i = 0; i < 100; i++) { try { if ((await fetch(BASE + '/api/ping')).ok) break } catch { } await sleep(100) }
  H['x-spielwerk-token'] = (await (await fetch(BASE + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
}
try {
  await verbinde()
  const api = async (p, d) => { const r = await fetch(BASE + p, { method: d ? 'POST' : 'GET', headers: H, body: d && JSON.stringify(d) }); return { status: r.status, ...(await r.json()) } }
  const spiel = async () => (await api('/api/unity')).spiele.find(s => s.id === ID)
  const bis = async (f, ms = 20000) => { for (const t = Date.now(); Date.now() - t < ms;) { const v = await f(); if (v) return v; await sleep(100) } return null }
  // Chat-Verlauf über das hello-Ereignis
  const verlauf = async () => { const ac = new AbortController(), r = await fetch(BASE + '/api/events', { headers: H, signal: ac.signal }), rd = r.body.getReader(); let t = ''; while (!t.includes('\n\n')) t += new TextDecoder().decode((await rd.read()).value); ac.abort(); return JSON.parse(t.slice(6, t.indexOf('\n\n'))).history }
  const chat = async (text, extra = {}) => { const vor = (await verlauf()).length; await api('/api/chat', { text, project: ID, ...extra }); return bis(async () => { const l = (await verlauf()).slice(vor); return l.some(m => m.role === 'done') && l }, 30000) }

  check((await fetch(BASE + '/api/unity')).status === 403, 'API ohne Schlüssel gesperrt')
  check((await api('/api/unity')).bereit === true, 'Unity gefunden')
  check((await api('/api/unity/neu', { title: '', genre: 'frei' })).status === 400 && (await api('/api/unity/neu', { title: 'x', genre: '../' })).status === 400, 'Neues Spiel: Titel und Spielart geprüft')
  const n = await api('/api/unity/neu', { title: 'Hub "Selbsttest" Ä', genre: 'rennen' })
  check(n.slug === ID && existsSync(ORDNER + '/Editor/Bauplan.cs') && !existsSync(ORDNER + '/Texturen'), `Neues Unity-Spiel angelegt (${n.slug || n.error})`)
  check(JSON.parse(readFileSync(ORDNER + '/spiel.json')).title === 'Hub "Selbsttest" Ä' && !/__[A-Z]+__/.test(readFileSync(ORDNER + '/Editor/Bauplan.cs', 'utf8')), 'Vorlage ausgefüllt, Titel mit Anführungszeichen heil')
  check((await api('/api/unity/neu', { title: 'Hub Selbsttest Ä', genre: 'frei' })).status >= 400, 'Gleicher Name abgelehnt')
  check(!!(await bis(async () => { const s = await spiel(); return s?.gebaut && !s.veraltet })), 'Baut im Hintergrund, danach aktuell')

  check((await api('/api/unity/start', { game: ID })).gestartet === true && (await spiel()).laeuft, 'Spiel startet im eigenen Fenster')
  await api('/api/unity/werte', { game: ID, werte: { tempo: 7, quatsch: 1, sprung: 'x' } })
  check(JSON.stringify(JSON.parse(readFileSync(`${STATE}/unity/werte-${SLUG}.json`)).werte) === '[{"key":"tempo","wert":7}]', 'Regler: nur bekannte Werte mit richtigem Typ')
  await api('/api/unity/stop', { game: ID }); check(!(await spiel()).laeuft, 'Spiel lässt sich beenden')
  appendFileSync(ORDNER + '/spiel.json', '\n')
  check((await spiel()).veraltet && (await api('/api/unity/start', { game: ID })).baut === true && !!(await bis(async () => { const s = await spiel(); return s?.laeuft && !s.veraltet })), 'Veraltetes Spiel: „Spielen“ baut zuerst neu und startet dann')
  await api('/api/unity/stop', { game: ID })

  // Chat: kaputter Bau in Runde 1 → Prüf-Runde behebt ihn → Prüfung mit Bildern
  const l = await chat('Mach den Ort schöner UKAPUTT', { typ: 'look' }), done = l?.find(m => m.role === 'done')
  check(done?.ok && done.runden === 2 && done.phasen.filter(p => p.name === 'build').map(p => p.ok).join() === 'false,true', `Chat: Baufehler → Prüf-Runde → baut (${done?.phasen?.map(p => p.name + (p.ok ? '+' : '-')).join(' ')})`)
  check(done?.checkliste?.fertig === true && done.files.join() === ORDNER + '/Skripte/Test.cs', `Chat: Checkliste ${done?.checkliste?.score} %, geänderte Datei ${done?.files}`)
  const echo = l?.find(m => m.role === 'claude')?.text || ''
  check(/allowed=\d+/.test(echo), 'Chat: Claude lief mit eigenen Rechten')
  check(existsSync(`${STATE}/unity/bild-${SLUG}.jpg`) && (await spiel()).bild, 'Bild aus dem Spiel wird Vorschaubild')
  const blick = await chat('Mach den Ort noch schöner UMACHT', { typ: 'look' })
  check(blick?.some(m => /sieht sich das Ergebnis an/.test(m.text || '')), 'Chat: Claude sieht sich die Bilder an')
  check(/karte=ja/.test(echo) && /helfer=ja/.test(echo) && !/karte=ja/.test(blick?.find(m => m.role === 'claude')?.text), 'Chat: Karte des Spiels nur am Anfang des Gesprächs, Helfer stehen bereit')
  const selbst = await chat('Mach den Ort viel schöner UMACHT UGESEHEN', { typ: 'look' }), zeile = JSON.parse(readFileSync(`${STATE}/laeufe.jsonl`, 'utf8').trim().split('\n').at(-1))
  check(selbst?.find(m => m.role === 'done')?.runden === 1 && zeile.zeiten?.fotos === 1 && existsSync(`${STATE}/laeufe/${zeile.id}/schritte.json`), 'Chat: selbst angesehene Bilder brauchen keine zweite Runde, Zeiten je Schritt stehen im Lauf')
  // Rückgängig betrifft nur die Spiel-Quellen
  const fremd = 'docs/__unity-probe__.txt'; writeFileSync(fremd, 'bleibt')
  await api('/api/undo', { snap: done.snap })
  check(!existsSync(ORDNER + '/Skripte/Test.cs') && existsSync(ORDNER + '/spiel.json') && existsSync(fremd), 'Rückgängig: Datei weg, Spiel und alles außerhalb unberührt')
  rmSync(fremd)
  check((await spiel()).gebaut, 'Spiel bleibt startbar')
  // Schneller Weg: „Fertig“ kommt nach dem Bau, geprüft wird danach
  const s = await chat('Der Sprung ist zu träge UMACHT', { typ: 'gefuehl' })
  check(s?.find(m => m.role === 'done')?.pfad === 'schnell' && s.find(m => m.role === 'done').phasen.some(p => p.name === 'build' && p.ok), 'Schneller Weg baut vor „Fertig“')
  check(!!(await bis(async () => !(await api('/api/checkliste?game=' + ID)).laeuft)), 'Nachprüfung läuft durch')

  // F8 im laufenden Spiel: Wunsch als Datei → Claude → Bau neben dem Spiel → neu laden an derselben Stelle
  await api('/api/unity/start', { game: ID }); await bis(async () => (await spiel()).laeuft && !(await api('/api/unity')).job)
  const dir = `${STATE}/unity/spiel-${SLUG}`, log = () => { try { return readFileSync(`${STATE}/unity/spiel-test.log`, 'utf8') } catch { return '' } }, kopien = () => { try { return readdirSync(`${P}/Builds/.laeuft`).filter(x => x.startsWith(SLUG)) } catch { return [] } }
  const wunsch = (text, nr, dir = `${STATE}/unity/spiel-${SLUG}`, szene = 'Test') => { const f = `${dir}/wunsch-20261225120000-00000${nr}`; writeFileSync(f + '.jpg', Buffer.alloc(500, 1)); writeFileSync(f + '.neu', JSON.stringify({ id: 'x', text, szene, ort: { x: 1.234, y: 2, z: 3 }, blick: { x: 0, y: 0, z: 1 }, vorn: ['Hügel (12 m)'], dinge: [{ pfad: 'Welt/Hügel\n3', ort: { x: 1.234, y: 0, z: -5 }, gross: { x: 4, y: 2, z: 4 }, weit: 23.4, bild: { x: 40.2, y: 160 } }, { ort: {} }, 7] })); renameSync(f + '.neu', f + '.json') }
  const fertig = async (n, ms = 30000) => { const l = await bis(async () => { const l = (await verlauf()).slice(vorF8); return l.filter(m => m.role === 'done').length >= n && l }, ms); return l || [] }
  check(!!(await bis(() => existsSync(dir + '/da.json') && existsSync(dir + '/stand.json'))) && kopien().length === 1 && (await spiel()).f8, 'F8: Spiel läuft aus eigener Kopie und hört den Hub')
  let vorF8 = (await verlauf()).length
  const kopie = kopien()[0]
  wunsch('Mach den Hügel hier höher UMACHT', 1); wunsch('Und der Sprung UWERT', 2)
  let f8 = await fertig(1)
  check(f8.some(m => m.role === 'user' && /Hügel hier höher/.test(m.text)) && /live=mit Bild, Vor der Kamera[^|]*Hügel \(12 m\) - Welt\/Hügel 3 · ort \[1\.23, 0, -5\] · Größe 4x2x4 m · 23 m weg · im Bild 40 % von links, 100 % von oben/.test(f8.find(m => m.role === 'claude')?.text || ''), 'F8: Wunsch kommt mit Bild, Stelle und den Dingen im Bild bei Claude an')
  check(f8.find(m => m.role === 'done')?.phasen.some(p => p.name === 'build' && p.ok) && !f8.find(m => m.role === 'done').phasen.some(p => p.name === 'pruefen') && existsSync(`${P}/Builds/.laeuft/${kopie}`), 'F8: baut neben dem laufenden Spiel, ohne Prüffenster')
  f8 = await fertig(2)
  check(!!(await bis(() => /START \{"ort":7\}/.test(log()))) && !!(await bis(async () => (await spiel()).laeuft && kopien().length === 1 && kopien()[0] !== kopie)), 'F8: Spiel lädt neu und bekommt seinen Verlauf zurück')
  check(/arbeit Claude/.test(log()) && /arbeit (Unity baut|Erster Bau)/.test(log()) && !!(await bis(() => /fertig Neuer Stand ist geladen · Echo/.test(log()))) && !(await spiel()).fehler, 'F8: Anzeige im Spiel zeigt Claude, Bau und den neuen Stand')
  check(f8.filter(m => m.role === 'user').length === 2 && JSON.parse(readFileSync(ORDNER + '/werte.json')).regler.find(r => r.key === 'tempo').wert === 9, 'F8: zweiter Wunsch wartet und kommt danach dran')
  // Nur Werte: wirkt sofort, ohne Bau
  { const j = JSON.parse(readFileSync(ORDNER + '/werte.json')); j.regler.find(r => r.key === 'tempo').wert = 4; writeFileSync(ORDNER + '/werte.json', JSON.stringify(j)) }
  await api('/api/unity/bauen', { game: ID }); await bis(async () => { const s = await spiel(); return s.laeuft && !s.veraltet && !(await api('/api/unity')).job }); await sleep(1500)
  await api('/api/unity/werte', { game: ID, werte: { tempo: 3 } })
  const starts = log().match(/START/g).length; vorF8 = (await verlauf()).length
  wunsch('Schneller UWERT', 3); f8 = await fertig(1); await sleep(1200)
  const live = JSON.parse(readFileSync(`${P}/Builds/.laeuft/${kopien()[0]}/werte.json`)).regler.find(r => r.key === 'tempo').wert
  check(live === 9 && !JSON.parse(readFileSync(`${STATE}/unity/werte-${SLUG}.json`)).werte.length && log().match(/START/g).length === starts && f8.some(m => /schon im Spiel/.test(m.text || '')), `F8: geänderter Wert wirkt sofort, ohne Bau und Neuladen (${live})`)
  // Licht und Dinge (welt.json): nie ein Baugrund, das Spiel übernimmt sie selbst
  vorF8 = (await verlauf()).length
  wunsch('Mach die Sonne tiefer UWELT', 6); f8 = await fertig(1)
  const kwelt = `${P}/Builds/.laeuft/${kopien()[0]}/welt.json`, hubWelt = (...a) => new Promise(r => execFile(process.execPath, ['tools/unity/hub.mjs', 'welt', ...a], { env: { ...UENV, SPIELWERK_STATE: join(process.cwd(), STATE) } }, (e, out) => r({ code: e?.code || 0, out })))
  const w1 = await hubWelt(SLUG)
  check(w1.code === 0 && /Angewendet: 1 Dinge\n- Nicht gefunden: fehlt/.test(w1.out) && /WELT Sonne,fehlt/.test(log()), `welt.json: das laufende Spiel übernimmt sie, hub.mjs welt meldet das Ergebnis (${w1.out.trim().replace(/\n/g, ' ')})`)
  check(log().match(/START/g).length === starts && f8.some(m => /schon im Spiel/.test(m.text || '')) && !!(await bis(() => /fertig Schon im Spiel · Echo/.test(log()))), 'welt.json: kein Bau, kein Neuladen, Hub und Spiel sagen „schon im Spiel“')
  writeFileSync(ORDNER + '/welt.json', '{ "dinge": ["halb'); await sleep(900)
  const w2 = await hubWelt(SLUG), nochAlt = readFileSync(kwelt, 'utf8')
  writeFileSync(ORDNER + '/welt.json', '{ "dinge": ["Mond"] }'); await bis(() => /WELT Mond/.test(log()))
  check(w2.code === 1 && /FEHLER in/.test(w2.out) && /Sonne/.test(nochAlt) && /WELT Mond/.test(log()), 'welt.json: halb Geschriebenes kommt nicht ins Spiel, die nächste ganze Fassung schon')
  // Dienst-Neustart, während gespielt wird und ein Wunsch wartet
  await api('/api/chat', { text: 'Denk lange nach LANGSAM', project: ID }); await sleep(300); wunsch('Der Sprung UWERT nach dem Neustart', 7); await bis(() => { try { return JSON.parse(readFileSync(`${STATE}/schlange.json`)).length === 1 } catch { return false } })
  const pidVor = JSON.parse(readFileSync(`${P}/Builds/.laeuft/${kopien()[0]}/lauf.json`)).pid
  srv.kill('SIGTERM'); await bis(async () => { try { await fetch(BASE + '/api/ping'); return false } catch { return true } }); vorF8 = JSON.parse(readFileSync(`${STATE}/chat.json`)).length
  const unterbrochen = JSON.parse(readFileSync(`${STATE}/lauf.json`)); process.kill(unterbrochen.pid, 'SIGKILL') // wie beim Ausschalten: auch Claude ist weg
  srv = startDienst(); await verbinde()
  const wieder = await spiel(); f8 = await fertig(2)
  check(wieder.laeuft && wieder.f8 && kopien().length === 1 && JSON.parse(readFileSync(`${P}/Builds/.laeuft/${kopien()[0]}/lauf.json`)).pid === pidVor, 'Neustart des Dienstes: das laufende Spiel gehört wieder dazu, kein zweites Fenster')
  check(f8.some(m => m.role === 'user' && /nach dem Neustart/.test(m.text)), 'Neustart des Dienstes: der wartende Wunsch kommt dran')
  check(f8.some(m => /Claude macht dort weiter, wo er war/.test(m.text || '')) && f8.findIndex(m => m.role === 'done') < f8.findIndex(m => m.role === 'user') && f8.find(m => m.role === 'claude')?.text.includes('resume=sess-1') && !existsSync(`${STATE}/lauf.json`), 'Neustart mitten im Auftrag, Claude weg: erst wird er im selben Gespräch zu Ende gebracht')
  // Neustart des Dienstes, während Claude noch arbeitet: Claude macht allein weiter, danach wird trotzdem gebaut und neu geladen
  await bis(async () => { const s = await spiel(); return s.laeuft && !s.veraltet && !(await api('/api/unity')).job }); await sleep(1500)
  { const vor = log().match(/START/g).length, ping = async () => (await (await fetch(BASE + '/api/ping')).json()).arbeitet
    const ruhig = await ping(); wunsch('Gib mir ein neues Auto UMACHT HALBLANG', 9); await bis(() => { try { return JSON.parse(readFileSync(`${STATE}/lauf.json`)).bei === 'claude' } catch { return false } }); await sleep(600)
    const dabei = await ping()
    srv.kill('SIGTERM'); await bis(async () => { try { await fetch(BASE + '/api/ping'); return false } catch { return true } }); vorF8 = JSON.parse(readFileSync(`${STATE}/chat.json`)).length
    srv = startDienst(); await verbinde(); const danach = await ping(); f8 = await fertig(1)
    check(!ruhig && dabei && danach, 'Ping sagt, ob gerade gearbeitet wird (dann startet das Startskript nicht neu)')
    const d = f8.find(m => m.role === 'done')
    check(f8.some(m => /Claude arbeitet weiter, danach wird gebaut/.test(m.text || '')) && d?.ok && d.phasen.some(p => p.name === 'build' && p.ok) && d.files.includes(ORDNER + '/Skripte/Test.cs') && !!(await bis(() => log().match(/START/g).length === vor + 1)), 'Neustart mitten im F8-Wunsch: Die Änderung wird gebaut und kommt im Spiel an')
  }
  // Stopp: wartende Wünsche verschwinden nicht spurlos
  await api('/api/chat', { text: 'Denk lange nach LANGSAM', project: ID }); await sleep(300); wunsch('Mehr Blumen bitte', 8); await bis(() => { try { return JSON.parse(readFileSync(`${STATE}/schlange.json`)).length === 1 } catch { return false } })
  await api('/api/stop', {}); check(!!(await bis(async () => (await verlauf()).some(m => /Gestoppt.*Mehr Blumen bitte/.test(m.text || '')))) && !!(await bis(() => /fehler Gestoppt · dein Wunsch steht im Hub-Chat/.test(log()))), 'Stopp: wartende Wünsche stehen im Chat, und im Spiel steht es auch')
  await bis(async () => (await verlauf()).at(-1)?.role === 'done')
  // Fertig ohne Änderung: das Spiel sagt es
  vorF8 = (await verlauf()).length; wunsch('Was kann ich hier machen', 5); await fertig(1)
  check(!!(await bis(() => /fertig Nichts am Spiel geändert · Echo/.test(log()))), 'F8: Hat Claude nichts geändert, steht das im Spiel')
  const starts2 = log().match(/START/g).length
  // Baufehler: das Spiel läuft auf dem alten Stand weiter, Claude behebt ihn, der alte Bau bleibt solange erhalten
  vorF8 = (await verlauf()).length
  wunsch('Noch ein Hügel UKAPUTT', 4); f8 = await fertig(1)
  check(f8.find(m => m.role === 'done')?.phasen.filter(p => p.name === 'build').map(p => p.ok).join() === 'false,true' && !!(await bis(() => log().match(/START/g).length === starts2 + 1)), 'F8: Baufehler wird behoben, dann erst neu geladen')
  await bis(async () => (await spiel()).laeuft)
  await api('/api/unity/stop', { game: ID })
  check(!!(await bis(() => !kopien().length)) && !(await spiel()).laeuft && !existsSync(`${P}/Builds/${SLUG}.vorher`), 'F8: Beenden räumt die Kopie weg')

  // Spiel mit eigenem Bau-Skript (wie Häuserkampf und Motocross): erst Szene, dann Programm
  mkdirSync(EIGEN, { recursive: true })
  writeFileSync(EIGEN + '/spiel.json', JSON.stringify({ title: 'Eigen', szene: 'Assets/Spiele/hub-selbsttest-eigen/A.unity', bauen: 'Eigen.Bauen', programm: 'Eigen.Programm', start: 'Builds/hub-selbsttest-eigen/A' }))
  const eigen = async () => (await api('/api/unity')).spiele.find(s => s.slug === 'hub-selbsttest-eigen')
  check((await api('/api/unity/start', { game: 'unity-hub-selbsttest-eigen' })).baut === true && !!(await bis(async () => (await eigen()).gebaut)) && existsSync(EIGEN + '/A.unity') && !(await eigen()).veraltet, 'Eigenes Bau-Skript: erster Start baut Szene und Programm, danach aktuell')

  await api('/api/unity/stop', { game: 'unity-hub-selbsttest-eigen' })

  // Mehrere Szenen: nur bauen, was sich geändert hat
  const E = 'Assets/Spiele/hub-selbsttest-eigen/', ulog = join(process.cwd(), STATE, 'unity-aufrufe.log'), eid = 'unity-hub-selbsttest-eigen', szenen = () => { const t = readFileSync(ulog, 'utf8').trim().split('\n').filter(l => l.includes('Eigen.Bauen')).map(l => l.match(/-hubSzenen (\S+)/)?.[1]); rmSync(ulog); return t.join(' ') }
  mkdirSync(EIGEN + '/Editor'); for (const f of ['Bau', 'NurB']) writeFileSync(`${EIGEN}/Editor/${f}.cs`, '//')
  writeFileSync(EIGEN + '/spiel.json', JSON.stringify({ title: 'Eigen', szene: E + 'A.unity', bauen: 'Eigen.Bauen', programm: 'Eigen.Programm', start: 'Builds/hub-selbsttest-eigen/A', szenen: [{ id: 'a', szene: E + 'A.unity' }, { id: 'b', szene: E + 'B.unity', nur: ['Editor/NurB.cs'] }, { id: '../x', szene: '../x' }] }))
  const eh = (...a) => new Promise(r => execFile(process.execPath, ['tools/unity/hub.mjs', ...a], { env: { ...UENV, FAKE_UNITY_LOG: ulog, SPIELWERK_STATE: join(process.cwd(), STATE) } }, (e, out) => r({ code: e?.code || 0, out }))), spaeter = async f => { await sleep(30); writeFileSync(`${EIGEN}/Editor/${f}.cs`, '// ' + Date.now()); await sleep(30) }
  await eh('szene', 'hub-selbsttest-eigen')
  check(szenen() === 'a,b' && alteSzenen('.', finde('.', 'unity-hub-selbsttest-eigen')).length === 0, 'Mehrere Szenen: „szene“ ohne Namen baut alle')
  { // Nach einem Update liest Unity die Hub-Skripte einmal neu ein, sonst stürzt das gebaute Spiel beim Start ab
    const laeufe = async () => { rmSync(ulog, { force: true }); await eh('szene', 'hub-selbsttest-eigen'); const l = readFileSync(ulog, 'utf8').trim().split('\n').map(z => z.includes('HubWerkzeug.Batch') ? 'skripte' : 'bau').join(); rmSync(ulog); return l }
    rmSync(`${P}/Library/Hub/skripte.txt`, { force: true }); const nach = await laeufe(), dann = await laeufe()
    check(nach === 'skripte,bau' && dann === 'bau', `Eigenes Bau-Skript: nach einem Update erst die Skripte neu einlesen, danach nicht mehr (${nach} · ${dann})`)
  }
  await spaeter('NurB'); const altB = alteSzenen('.', finde('.', 'unity-hub-selbsttest-eigen')).join()
  await spaeter('Bau'); const altAlle = alteSzenen('.', finde('.', 'unity-hub-selbsttest-eigen')).join()
  check(altB === 'b' && altAlle === 'a,b', `Mehrere Szenen: Datei nur einer Szene betrifft nur diese (${altB} · ${altAlle})`)
  await eh('fotos', 'hub-selbsttest-eigen', 'a'); const erst = szenen(), offen = (await eigen()).veraltet
  await api('/api/unity/bauen', { game: 'unity-hub-selbsttest-eigen' }); const zu = await bis(async () => !(await eigen()).veraltet && !(await api('/api/unity')).job)
  check(erst === 'a' && offen === true && zu && !alteSzenen('.', finde('.', 'unity-hub-selbsttest-eigen')).length, 'Mehrere Szenen: Ausprobieren baut nur eine, der Dienst baut danach den Rest')
  check((await eh('fotos', 'hub-selbsttest-eigen', 'c')).code === 2, 'Mehrere Szenen: unbekannter Name abgelehnt')
  { // Bilder ohne Programm und Fenster: baut nur, was veraltet ist, im selben Unity-Start
    const starts = () => { let t = ''; try { t = readFileSync(ulog, 'utf8').trim() } catch { } rmSync(ulog, { force: true }); return t ? t.split('\n') : [] }
    starts(); await spaeter('NurB'); const neu = await eh('bilder', 'hub-selbsttest-eigen'), l1 = starts(), rest = alteSzenen('.', finde('.', eid)).join()
    const nah = await eh('bilder', 'hub-selbsttest-eigen', 'a', '--an', 'Altes', 'Tor'), l2 = starts(), leer = await eh('bilder', 'hub-selbsttest-eigen', '--an', 'fehlt')
    check(neu.code === 0 && l1.length === 1 && /-hubBau Eigen\.Bauen -hubSzenen b/.test(l1[0]) && !rest && /^\.spielwerk\/unity\/bilder\/hub-selbsttest-eigen\/bild-b\.jpg$/m.test(neu.out), 'Bilder ohne Fenster: nur die veraltete Szene gebaut und gezeigt, ein Unity-Start')
    check(nah.code === 0 && /schon aktuell/.test(nah.out) && l2.length === 1 && !l2[0].includes('-hubBau') && /-hubSzenenPfade \S*A\.unity .*-hubAn Altes Tor/.test(l2[0]), 'Bilder ohne Fenster: aktuelle Szene nicht neu gebaut, ein Ding von nah')
    check(leer.code === 1 && /„fehlt“ gibt es in der Szene nicht/.test(leer.out), 'Bilder ohne Fenster: unbekanntes Ding wird gemeldet')
    await spaeter('Bau'); writeFileSync(FAKE, JSON.stringify({ wirft: 'a' })); const schief = await eh('bilder', 'hub-selbsttest-eigen'); rmSync(FAKE, { force: true })
    check(schief.code === 1 && alteSzenen('.', finde('.', eid)).includes('a'), 'Bilder ohne Fenster: scheitert der Bau, bleibt die Szene veraltet')
    await api('/api/unity/bauen', { game: eid }); await bis(async () => !(await eigen()).veraltet && !(await api('/api/unity')).job)
  }

  // Daten des Spiels (Assets/Daten/<spiel>) sind Quelle für Programm und Szenen
  await sleep(30); mkdirSync(DATEN, { recursive: true }); writeFileSync(DATEN + '/insel.json', '{}')
  check((await eigen()).veraltet && alteSzenen('.', finde('.', eid)).join() === 'a,b', 'Geänderte Daten in Assets/Daten/<spiel> brauchen einen neuen Bau')
  await api('/api/unity/bauen', { game: eid }); await bis(async () => !(await eigen()).veraltet && !(await api('/api/unity')).job)
  { const f = finde('.', eid), v = quellStand('.', f); await sleep(30); writeFileSync(EIGEN + '/welt.json', '{}'); check(quellStand('.', f) === v && !(await eigen()).veraltet, 'welt.json zählt nie als Baugrund') }
  { // Abgebrochener Bau: der alte Stand kommt immer zurück, auch wenn gerade niemand spielt
    const f = finde('.', eid), alt = readFileSync(f.programm, 'utf8'), zurueck = machPlatz(f), pfad = programmPfad(f)
    mkdirSync(join(f.programm, '..')); writeFileSync(f.programm, 'halb')
    const waehrend = programmPfad(f) === pfad && pfad.includes('.vorher'); zurueck(false)
    check(waehrend && readFileSync(f.programm, 'utf8') === alt && !existsSync(join(f.programm, '../..', 'hub-selbsttest-eigen.vorher')), 'Abgebrochener Bau: der alte Stand bleibt startbar und kommt zurück')
  }
  { // Unity vom vorigen Dienst arbeitet noch: gilt als „wird gebaut“
    const sf = `${P}/Library/Hub/schloss.json`, u = spawn(process.execPath, ['-e', 'setInterval(()=>{},1000)', '--', '-batchmode'], { stdio: 'ignore' }); await sleep(200)
    writeFileSync(sf, JSON.stringify({ pid: 999999999, unity: u.pid })); const an = wirdGebaut('.'); u.kill('SIGKILL'); await sleep(300); const aus = wirdGebaut('.'); rmSync(sf, { force: true })
    check(an && !aus, 'Unity ohne seinen Dienst sperrt weiter, bis es fertig ist')
  }

  // F8 in einem Spiel mit mehreren Szenen: erst die, in der Joni spielt, dann neu laden, die anderen im Hintergrund ohne zweites Neuladen
  await api('/api/unity/start', { game: eid }); const edir = `${STATE}/unity/spiel-hub-selbsttest-eigen`, geladen = () => (readFileSync(`${STATE}/unity/spiel-test.log`, 'utf8').match(/START \{"ort":7\}/g) || []).length, vor = geladen()
  await bis(() => existsSync(edir + '/da.json')); await sleep(600); vorF8 = (await verlauf()).length
  wunsch('Neue Reifen UBAU', 5, edir, E + 'B.unity'); f8 = await fertig(1)
  const danach = alteSzenen('.', finde('.', eid)).join()
  check(danach === 'a' && f8.find(m => m.role === 'done')?.ok, `F8: baut zuerst nur die Szene, in der gespielt wird (offen: ${danach})`)
  check(!!(await bis(() => geladen() === vor + 1)) && !!(await bis(async () => !alteSzenen('.', finde('.', eid)).length && !(await api('/api/unity')).job)), 'F8: die übrigen Szenen folgen im Hintergrund')
  await sleep(1200); { const e = await eigen(); check(geladen() === vor + 1 && e.laeuft && !e.veraltet, `F8: danach lädt das Spiel kein zweites Mal neu (${geladen() - vor}× geladen${e.laeuft ? '' : ', läuft nicht'}${e.veraltet ? ', veraltet' : ''})`) }
  check(/ REST/.test(log()), 'F8: das Spiel erfährt, dass die übrigen Szenen fertig sind (rest)')
  await api('/api/unity/stop', { game: eid }); await bis(async () => !(await eigen()).laeuft)
  // Eben gestartet und noch am Laden: Ein Bau beendet das Spiel nicht
  writeFileSync(`${STATE}/unity/da-spaet`, ''); await api('/api/unity/start', { game: eid }); await sleep(100)
  await spaeter('Bau'); await api('/api/unity/bauen', { game: eid }); await bis(async () => (await api('/api/unity')).job, 6000); rmSync(`${STATE}/unity/da-spaet`)
  check(!!(await bis(() => geladen() === vor + 2)) && !!(await bis(async () => (await eigen()).laeuft)), 'Spiel lädt noch, während gebaut wird: Es wird nicht beendet, sondern lädt danach neu')
  // Joni spielt etwas anderes: kein Prüffenster
  const andere = await chat('Der Boden soll glänzen UMACHT', { typ: 'look' })
  check(andere?.some(m => /du spielst gerade ein anderes Spiel/.test(m.text || '')) && !andere.find(m => m.role === 'done').phasen.some(p => p.name === 'pruefen') && (await eigen()).laeuft, 'Joni spielt ein anderes Spiel: gebaut wird, ein Prüffenster geht nicht auf')
  check(/Joni spielt gerade, ein zweites Fenster/.test((await eh('fotos', SLUG)).out), 'Werkzeug: auch dann keine Bilder')
  await api('/api/unity/stop', { game: eid }); await bis(async () => !(await eigen()).laeuft)
  check((await hubWelt('hub-selbsttest-eigen')).out.startsWith('Die Datei ist in Ordnung. Das Spiel läuft gerade nicht'), 'hub.mjs welt ohne laufendes Spiel')

  // Was der Bau liegen lässt, muss auffallen, aber nicht endlos neu bauen (fake = Library/Hub/fake-unity.json steuert den Ersatz-Editor)
  const eda = () => finde('.', eid), alt = () => alteSzenen('.', eda()).join(), ruhig = () => bis(async () => !(await api('/api/unity')).job), baue = async () => { await api('/api/unity/bauen', { game: eid }); await ruhig() }
  const fake = o => o ? writeFileSync(FAKE, JSON.stringify(o)) : rmSync(FAKE, { force: true }), aufrufe = () => { try { return readFileSync(ulog, 'utf8').split('\n').filter(l => l.includes('Eigen.')).length } catch { return 0 } }
  await baue(); check(!(await eigen()).veraltet && !alt(), 'Voller Bau: danach nichts veraltet')
  // 1: neue Szene, aber noch das alte Programm
  await sleep(30); await eh('szene', eid)
  check(!alt() && (await eigen()).veraltet, 'Szene neu, Programm nicht: Spiel gilt als veraltet')
  await baue(); check(!(await eigen()).veraltet, 'Szene neu, Programm nicht: der nächste Bau holt es nach')
  // 4: während des Szenenbaus geändert
  await spaeter('Bau'); fake({ szeneMs: 400 }); { const b = eh('fotos', eid); await sleep(500); writeFileSync(EIGEN + '/Editor/Bau.cs', '// mittendrin'); await b }
  check(alt() === 'a,b' && (await eigen()).veraltet, `Quelle während des Szenenbaus geändert: Szenen bleiben veraltet (${alt()})`)
  fake(); await baue()
  // 2: Bau-Skript wirft bei a → a kann halb sein. Danach baut F8 nicht nur b, auch nach einem Neustart des Dienstes
  await spaeter('Bau'); fake({ wirft: 'a' }); await eh('szene', eid)
  { const d = eda().szenen[0].szene, z = new Date(Date.now() + 60000); utimesSync(`${P}/${d}`, z, z); const halb = alt(); utimesSync(`${P}/${d}`, new Date(1e12), new Date(1e12)); check(halb === 'a,b' && zuerstSzene('.', eda(), E + 'B.unity') === null, `Szenenbau wirft: halbe Szene bleibt veraltet und sperrt den Einzelbau (${halb})`) }
  fake({ wirft: 'b' }); await eh('szene', eid); check(alt() === 'b' && zuerstSzene('.', eda(), E + 'A.unity') === null, `Szenenbau wirft bei b: a ist fertig, nur b fehlt (${alt()})`)
  fake(); await baue(); check(!alt() && !(await eigen()).veraltet, 'Szenenbau wirft: nach dem nächsten Bau ist alles heil')
  // 3: Material fehlt → Szene übersprungen, auch wenn ihre Datei ganz fehlt
  await spaeter('Bau'); rmSync(EIGEN + '/B.unity'); fake({ fehlt: 'b' }); const aus3 = (await eh('fotos', eid)).out; await eigen()
  check(/Nicht neu gebaut: Ort b \(aus dem Repertoire fehlt rep:gibtsnicht\)/.test(aus3) && !(await eigen()).veraltet && !alt(), 'Material fehlt: Hinweis nennt Szene und Grund, kein endloses Neubauen')
  { const m = `${P}/Library/Hub/szenen-hub-selbsttest-eigen.json`, j = JSON.parse(readFileSync(m, 'utf8')); writeFileSync(m, JSON.stringify({ ...j, fehlt: { b: Date.now() - 31 * 60000 } })); const spaet = alt(); writeFileSync(m, JSON.stringify(j)); await spaeter('NurB'); check(spaet === 'b' && alt() === 'b', 'Material fehlt: neuer Versuch nach 30 Minuten oder nach einer Änderung') }
  await baue(); check((await verlauf()).some(m => m.project === eid && /^Nicht neu gebaut: Ort b/.test(m.text || '')) && !(await eigen()).veraltet, 'Material fehlt: der Dienst sagt es im Chat')
  fake(); await spaeter('NurB'); await baue(); check(existsSync(EIGEN + '/B.unity') && !(await eigen()).veraltet, 'Material wieder da: Szene wird gebaut')
  // Unity bleibt stehen (kein Log, keine Rechenzeit): beenden und einmal neu versuchen
  { const db = `${P}/Library/ArtifactDB`, neu = !existsSync(db), log = `${P}/Library/Hub/batch-haengt.log`; if (neu) writeFileSync(db, ''); const steh = async (n, ms = 1200, zeile = '') => { fake({ haengt: n, zeile }); rmSync(ulog, { force: true }); process.env.SPIELWERK_STILL_MS = UENV.SPIELWERK_STILL_MS = String(ms); const r = await eh('szene', eid); delete UENV.SPIELWERK_STILL_MS; delete process.env.SPIELWERK_STILL_MS; return { ...r, laeufe: aufrufe() } }
    const eins = await steh(1); check(eins.code === 0 && eins.laeufe === 2 && !alt() && existsSync(EIGEN + '/B.unity'), `Unity steht still: neu gestartet, dann fertig (${eins.laeufe} Läufe)`)
    const t = Date.now(), burst = await steh(1, 18000, 'Unloading 14 Unused Serialized files (Serialized files now loaded: 0)'), sek = (Date.now() - t) / 1000; check(burst.code === 0 && burst.laeufe === 2 && sek > 3 && sek < 12, `Unity hängt an der bekannten Stelle: nach einem Sechstel der Wartezeit neu gestartet (${sek.toFixed(1)} s)`)
    const oft = await steh(3); check(oft.code !== 0 && oft.laeufe === 3 && /dreimal hintereinander stehen geblieben/.test(oft.out) && alt() === 'a,b', `Unity steht jedes Mal still: klare Meldung statt endlos (${oft.laeufe} Läufe)`)
    fake({ szeneMs: 0 }); if (neu) rmSync(db); rmSync(log, { force: true }) }
  fake(); await baue()
  // Quellen unter Assets/Daten, als Datei und als Ordner
  mkdirSync(FREMD + '/insel/tief', { recursive: true }); for (const f of ['m1.json', 'insel/tief/a.json']) writeFileSync(`${FREMD}/${f}`, '{}')
  { const j = JSON.parse(readFileSync(EIGEN + '/spiel.json', 'utf8')), D = 'Assets/Daten/hub-selbsttest/'; j.quellen = [D + 'm1.json', 'Assets/Daten/../Spiele/x.json', '../x.json']; j.szenen[1].nur.push(D + 'insel'); writeFileSync(EIGEN + '/spiel.json', JSON.stringify(j)) }
  check(eda().quellen.length === 2 && eda().quellen.every(f => f.startsWith(join(process.cwd(), FREMD))), 'Daten als Quelle: nur unter Assets/Daten oder im Spielordner')
  await baue(); const da0 = (await eigen()).veraltet + alt(), daten = async f => { await sleep(30); writeFileSync(`${FREMD}/${f}`, '{"neu":1}'); return alt() + ((await eigen()).veraltet ? '!' : '') }
  { const nurB = await daten('insel/tief/a.json'); await baue(); const beide = await daten('m1.json'); check(da0 === 'false' && nurB === 'b!' && beide === 'a,b!', `Daten als Quelle: Ordner nur für b, Datei für alle (${da0} · ${nurB} · ${beide})`) }
  await baue()
  // 1 und 6 mit F8: „Spielen“ während die übrigen Szenen folgen bricht diese ab und startet sofort, der Rest gilt weiter als offen
  const imSpiel = async () => { await bis(() => existsSync(edir + '/da.json')); await sleep(600) }, restLaeuft = () => bis(async () => (await api('/api/unity')).job && geladen() > vorher && existsSync(edir + '/da.json')); let vorher = geladen()
  await api('/api/unity/start', { game: eid }); await imSpiel(); vorF8 = (await verlauf()).length; wunsch('Reifen schwarz UBAU', 6, edir, E + 'B.unity')
  await bis(async () => (await verlauf()).length > vorF8); fake({ programmMs: 700 }); await fertig(1); fake({ programmMs: 15000 })
  const lief = !!(await restLaeuft()) && !!(await bis(() => !alt())), klick = Date.now(); await api('/api/unity/stop', { game: eid }); const st = await api('/api/unity/start', { game: eid }), e6 = await eigen()
  check(lief && st.gestartet === true && Date.now() - klick < 9000 && e6.laeuft && !(await api('/api/unity')).job, `„Spielen“ während die übrigen Szenen folgen: startet gleich (${JSON.stringify(st)}, ${Date.now() - klick} ms)`)
  check(!alt() && e6.veraltet, 'Übrige Szenen im Programm-Schritt abgebrochen: Spiel bleibt veraltet, bis sie drin sind')
  fake(); await api('/api/unity/stop', { game: eid }); await baue()
  // Rückgängig bricht einen laufenden Bau ab
  await spaeter('Bau'); fake({ szeneMs: 15000 }); await api('/api/unity/bauen', { game: eid }); const lief2 = !!(await bis(async () => (await api('/api/unity')).job)); await sleep(500)
  const vorUndo = Date.now(); await api('/api/undo', { snap: (await verlauf()).findLast(m => m.snap).snap }); await ruhig()
  check(lief2 && Date.now() - vorUndo < 9000 && (await eigen()).veraltet, 'Rückgängig: bricht den laufenden Bau vorher ab')
  fake()

  // Werkzeug für Claude
  const hub = (...a) => new Promise(r => execFile(process.execPath, ['tools/unity/hub.mjs', ...a], { env: UENV }, (e, out) => r({ code: e?.code || 0, out })))
  const [k, f, m, x, r] = [await hub('kompilieren'), await hub('fotos', SLUG), await hub('material', 'kies', SLUG), await hub('szene', 'gibtsnicht'), await hub('material', 'backstein')]
  check(k.code === 0 && f.code === 0 && /71 fps/.test(f.out) && /spiel\.jpg/.test(f.out), 'Werkzeug: kompilieren und fotos')
  check(m.code === 0 && existsSync(ORDNER + '/Texturen/kies/color.jpg') && x.code === 2 && /Rep\.Oberflaeche\("backstein_alt"\)/.test(r.out), 'Werkzeug: Material kopieren und im Repertoire finden, unbekanntes Spiel abgelehnt')
  writeFileSync(ORDNER + '/Skripte/Test.cs', '// CSFEHLER')
  const kaputt = await hub('fotos', SLUG)
  check(kaputt.code === 1 && /Skripte\/Test\.cs:3: CS1002/.test(kaputt.out), 'Werkzeug nennt Datei und Zeile des C#-Fehlers')
} finally {
  srv.kill('SIGTERM'); weg(); for (const d of ['fotos/' + SLUG, 'bilder/hub-selbsttest-eigen']) rmSync('.spielwerk/unity/' + d, { recursive: true, force: true })
  if (readFileSync('CREDITS.md', 'utf8') !== credits) writeFileSync('CREDITS.md', credits)
}
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
