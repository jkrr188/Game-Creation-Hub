// Selbsttest Unity-Spiele im Hub-Dienst: anlegen, bauen, starten, Regler, Chat mit Prüf-Runde, Rückgängig – mit Ersatz-Unity und Ersatz-Claude.
import { spawn, execFile } from 'node:child_process'
import { rmSync, existsSync, readFileSync, writeFileSync, appendFileSync, mkdirSync } from 'node:fs'
import { join } from 'node:path'
import { liste, finde, unitySlug } from '../tools/unity/projekt.mjs'
import { logFehler, logPhase } from '../tools/unity/editor.mjs'
import { bauPrompt, planPrompt, fixPrompt, blickPrompt, systemPrompt } from '../tools/vorlagen.mjs'
import { bewerte, UNITY_PUNKTE, fixAuftrag } from '../tools/checkliste.mjs'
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
const EIGEN = `${P}/Assets/Spiele/hub-selbsttest-eigen`
const weg = () => { rmSync(EIGEN, { recursive: true, force: true }); rmSync(`${P}/Builds/hub-selbsttest-eigen`, { recursive: true, force: true }); rmSync(ORDNER, { recursive: true, force: true }); rmSync(ORDNER + '.meta', { force: true }); rmSync(`${P}/Builds/${SLUG}`, { recursive: true, force: true }) }

// ---------- Ohne Dienst ----------
check(unitySlug('unity-motocross') === 'motocross' && !unitySlug('motocross') && !unitySlug('unity-../x'), 'Kennung unity-<slug>, nichts anderes')
check(liste('.').every(s => s.szene.startsWith('Assets/') && s.programm.includes(P)), `Spiele im Projekt: ${liste('.').map(s => s.slug).join(', ') || 'keine'}`)
check(logPhase('[Package Manager] Done\nStart importing Assets/a.png using Guid(1)\n -> (artifact id: 2)\n') === 'Dateien einlesen' && logPhase('Start importing a\nCompiling shader "HDRP/Lit" pass "GBuffer"\n') === 'Grafik vorbereiten (Shader)' && logPhase('Compiling shader "HDRP/Lit"\n[Licensing::Client] Successfully resolved entitlement details\n') === 'Grafik vorbereiten (Shader)' && logPhase('Build Report\nLoaded scene \'Temp/__Backupscenes/0.backup\'\n[Package Manager] Server process was shutdown\n') === 'Programm schreiben' && logPhase('nichts') === null, 'Aktueller Schritt aus dem Unity-Log')
check(logFehler('x\nAssets/a.cs(3,7): error CS1002: ; expected\nAssets/a.cs(3,7): error CS1002: ; expected\n').length === 1, 'C#-Fehler aus dem Unity-Log, ohne Doppelte')
{
  const alle = { typ: 'neu', pfad: 'gruendlich', spiel: ID, laufzeit: 'unity', text: 'Test', plan: null, bilder: ['a.jpg'], runde: 2, max: 3 }
  const t = [bauPrompt(alle), planPrompt(alle), fixPrompt(alle), blickPrompt(alle), systemPrompt(true)]
  check(t.every(x => !/\{\{|games\/|game\.js|kit-api/.test(x)) && t[0].includes(ORDNER), 'Unity-Prompts: eigener Ordner, keine Reste vom Browser-Baukasten')
  const cl = bewerte({ version: 1, verfuegbar: true, start: { ok: false, fehler: 'Assets/x.cs:3: kaputt' } }, { slug: ID, laufzeit: 'unity' })
  check(cl.punkte.length === UNITY_PUNKTE.length && cl.pflichtOffen === 1 && fixAuftrag(cl, 'laeuft.unity-start')?.pfad === 'schnell', 'Checkliste für Unity mit Beheben-Auftrag')
}

// ---------- Mit Dienst ----------
weg(); rmSync(STATE, { recursive: true, force: true }); mkdirSync('dist/hub', { recursive: true })
if (!existsSync('dist/hub/index.html')) writeFileSync('dist/hub/index.html', '<html><head></head></html>')
const credits = readFileSync('CREDITS.md', 'utf8')
const UENV = { ...process.env, SPIELWERK_UNITY: join(process.cwd(), 'tests/fixtures/fake-unity.mjs'), SPIELWERK_REP_LADEN: '0' }
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...UENV, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, SPIELWERK_LAEUFE: STATE + '/laeufe', SPIELWERK_SKIP_BUILD: '1', CLAUDE_BIN: join(process.cwd(), 'tests/fixtures/fake-claude.mjs') }, stdio: ['ignore', 'ignore', 'inherit'] })
try {
  for (let i = 0; i < 100; i++) { try { if ((await fetch(BASE + '/api/ping')).ok) break } catch { } await sleep(100) }
  const token = (await (await fetch(BASE + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1], H = { 'x-spielwerk-token': token, 'content-type': 'application/json' }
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
  // Rückgängig betrifft nur den Unity-Teil
  const fremd = 'games/__unity-probe__.txt'; writeFileSync(fremd, 'bleibt')
  await api('/api/undo', { snap: done.snap })
  check(!existsSync(ORDNER + '/Skripte/Test.cs') && existsSync(ORDNER + '/spiel.json') && existsSync(fremd), 'Rückgängig: Unity-Datei weg, Spiel und Browser-Spiele unberührt')
  rmSync(fremd)
  check((await spiel()).gebaut, 'Spiel bleibt startbar')
  // Schneller Weg: „Fertig“ kommt nach dem Bau, geprüft wird danach
  const s = await chat('Der Sprung ist zu träge UMACHT', { typ: 'gefuehl' })
  check(s?.find(m => m.role === 'done')?.pfad === 'schnell' && s.find(m => m.role === 'done').phasen.some(p => p.name === 'build' && p.ok), 'Schneller Weg baut vor „Fertig“')
  check(!!(await bis(async () => !(await api('/api/checkliste?game=' + ID)).laeuft)), 'Nachprüfung läuft durch')

  // Spiel mit eigenem Bau-Skript (wie Häuserkampf und Motocross): erst Szene, dann Programm
  mkdirSync(EIGEN, { recursive: true })
  writeFileSync(EIGEN + '/spiel.json', JSON.stringify({ title: 'Eigen', szene: 'Assets/Spiele/hub-selbsttest-eigen/A.unity', bauen: 'Eigen.Bauen', programm: 'Eigen.Programm', start: 'Builds/hub-selbsttest-eigen/A' }))
  const eigen = async () => (await api('/api/unity')).spiele.find(s => s.slug === 'hub-selbsttest-eigen')
  check((await api('/api/unity/start', { game: 'unity-hub-selbsttest-eigen' })).baut === true && !!(await bis(async () => (await eigen()).gebaut)) && existsSync(EIGEN + '/A.unity') && !(await eigen()).veraltet, 'Eigenes Bau-Skript: erster Start baut Szene und Programm, danach aktuell')

  // Werkzeug für Claude
  const hub = (...a) => new Promise(r => execFile(process.execPath, ['tools/unity/hub.mjs', ...a], { env: UENV }, (e, out) => r({ code: e?.code || 0, out })))
  const [k, f, m, x, r] = [await hub('kompilieren'), await hub('fotos', SLUG), await hub('material', 'kies', SLUG), await hub('szene', 'gibtsnicht'), await hub('material', 'backstein')]
  check(k.code === 0 && f.code === 0 && /71 fps/.test(f.out) && /spiel\.jpg/.test(f.out), 'Werkzeug: kompilieren und fotos')
  check(m.code === 0 && existsSync(ORDNER + '/Texturen/kies/color.jpg') && x.code === 2 && /Rep\.Oberflaeche\("backstein_alt"\)/.test(r.out), 'Werkzeug: Material kopieren und im Repertoire finden, unbekanntes Spiel abgelehnt')
  writeFileSync(ORDNER + '/Skripte/Test.cs', '// CSFEHLER')
  const kaputt = await hub('fotos', SLUG)
  check(kaputt.code === 1 && /Skripte\/Test\.cs:3: CS1002/.test(kaputt.out), 'Werkzeug nennt Datei und Zeile des C#-Fehlers')
} finally {
  srv.kill('SIGTERM'); weg(); rmSync('.spielwerk/unity/fotos/' + SLUG, { recursive: true, force: true })
  if (readFileSync('CREDITS.md', 'utf8') !== credits) writeFileSync('CREDITS.md', credits)
}
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
