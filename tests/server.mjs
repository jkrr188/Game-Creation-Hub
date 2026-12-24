// Selbsttest lokaler Dienst: Schutz, Chat-Ablauf mit Ersatz-Claude, Chat-Feld im Browser.
import { spawn, execFileSync } from 'node:child_process'
import { rmSync, mkdirSync, mkdtempSync, cpSync, existsSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { createRequire } from 'node:module'
import { zeige } from './fixtures/bereiche.mjs'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const PORT = 5199, BASE = `http://127.0.0.1:${PORT}`
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const STATE = 'dist/test-state'
rmSync(STATE, { recursive: true, force: true })
// Was die Ersatz-Claude anlegt, wird am Ende wieder entfernt
const DATEN = 'unity/GameCreationHub/Assets/Daten/', PROBE = [DATEN + '__probe__.txt', DATEN + '__größe__.txt'], weg = () => { for (const f of [...PROBE, DATEN + '__aendert__.txt']) rmSync(f, { force: true }) }
weg()
// Ersatz-Unity: Bau und Prüfung sind hier ohnehin eine Attrappe
const ENV = { ...process.env, SPIELWERK_UNITY: resolve('tests/fixtures/fake-unity.mjs'), CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs', SPIELWERK_PRUEFUNG: 'attrappe' }
const srv = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...ENV, SPIELWERK_PORT: PORT, SPIELWERK_STATE: STATE, SPIELWERK_LAEUFE: STATE + '/laeufe', SPIELWERK_SKIP_BUILD: existsSync('dist/hub/index.html') ? '1' : '' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'pipe', 'inherit'] })
const sleep = ms => new Promise(r => setTimeout(r, ms))
for (let i = 0; i < 240; i++) { try { if ((await fetch(BASE + '/api/ping')).ok) break } catch { } await sleep(250) }
try {
  const html = await (await fetch(BASE + '/')).text()
  const token = html.match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
  check(!!token, 'Seite enthält Schlüssel')
  const H = { 'x-spielwerk-token': token, 'content-type': 'application/json' }
  check((await fetch(BASE + '/api/status')).status === 403, 'API ohne Schlüssel gesperrt')
  check((await fetch(BASE + '/api/chat', { method: 'POST', headers: { ...H, origin: 'https://evil.example' }, body: '{"text":"x"}' })).status === 403, 'Fremde Seite gesperrt')
  const hostRes = await new Promise(r => require('node:http').get({ host: '127.0.0.1', port: PORT, path: '/', headers: { host: 'evil.example:' + PORT } }, r))
  check(hostRes.statusCode === 403, 'Fremder Host gesperrt (DNS-Rebinding)')
  check((await fetch(BASE + '/../package.json')).status !== 200 && (await fetch(BASE + '/%2e%2e/package.json')).status !== 200, 'Kein Zugriff außerhalb dist')
  for (const bad of ['/%E0%A4%A', '/%']) await fetch(BASE + bad).catch(() => { })
  check((await fetch(BASE + '/api/ping')).ok, 'Kaputte Adresse lässt Dienst nicht abstürzen')
  check(!/immutable/.test((await fetch(BASE + '/hub.css')).headers.get('cache-control')), 'hub.css wird nicht dauerhaft gecacht')
  const st = await (await fetch(BASE + '/api/status', { headers: H })).json()
  check(st.branch !== undefined && st.busy === false, `Status (${st.branch})`)

  const api = (path, data, method) => fetch(BASE + path, { method: method || (data ? 'POST' : 'GET'), headers: H, body: data ? JSON.stringify(data) : undefined })
  for (const [p, d] of [['/api/studio', {}], ['/api/forge', {}], ['/api/assets/search', { q: 'x' }]]) check((await api(p, d)).status === 404, `Alter Weg der Browser-Spiele ist weg (${p})`)
  for (const [b, was] of [[{ text: 'x' }, 'ohne Spiel'], [{ text: 'x', project: 'schrott-derby' }, 'altes Browser-Spiel'], [{ text: 'x', project: 'unity-gibtesnicht' }, 'unbekanntes Spiel'], [{ text: 'x', project: 'unity-../motocross' }, 'Pfad-Trick']]) {
    const a = await api('/api/chat', b)
    check(a.status === 400 && /Dieses Spiel gibt es nicht/.test((await a.json()).error), `Chat abgelehnt: ${was}`)
  }

  // ---------- Speichern, Oberfläche neu bauen: in einem eigenen kleinen Repo, damit hier nichts hochgeladen wird ----------
  {
    const T = mkdtempSync(join(tmpdir(), 'spielwerk-')), R = join(T, 'repo'), P4 = PORT + 4, B4 = `http://127.0.0.1:${P4}`
    const git = (...a) => execFileSync('git', a, { cwd: R, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim()
    let s4 = null
    try {
      mkdirSync(join(R, 'src/hub'), { recursive: true }); mkdirSync(join(R, 'dist/hub'), { recursive: true }); mkdirSync(join(R, 'unity/GameCreationHub/Assets/Spiele'), { recursive: true })
      cpSync('tools', join(R, 'tools'), { recursive: true })
      writeFileSync(join(R, 'tools/build.mjs'), "import { appendFileSync } from 'node:fs'\nappendFileSync('dist/gebaut.txt', 'x')\n")
      writeFileSync(join(R, 'dist/hub/index.html'), '<head></head>'); writeFileSync(join(R, '.gitignore'), 'dist/\n.spielwerk/\n'); writeFileSync(join(R, 'a.txt'), '1')
      execFileSync('git', ['init', '-q', '--bare', join(T, 'fern.git')])
      git('init', '-q', '-b', 'main'); git('config', 'user.name', 'Test'); git('config', 'user.email', 'test@example.invalid'); git('config', 'commit.gpgsign', 'false')
      git('add', '-A'); git('commit', '-qm', 'Anfang'); git('remote', 'add', 'origin', join(T, 'fern.git')); git('push', '-q', 'origin', 'main')
      const main0 = git('rev-parse', 'main')
      s4 = spawn(process.execPath, ['tools/hub-server.mjs'], { cwd: R, env: { ...ENV, SPIELWERK_PORT: P4, SPIELWERK_STATE: join(T, 'stand'), SPIELWERK_SKIP_BUILD: '1' }, stdio: ['ignore', 'pipe', 'inherit'] })
      for (let i = 0; i < 120; i++) { try { if ((await fetch(B4 + '/api/ping')).ok) break } catch { } await sleep(100) }
      const tok = (await (await fetch(B4 + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
      const save = async () => (await fetch(B4 + '/api/save', { method: 'POST', headers: { 'x-spielwerk-token': tok, 'content-type': 'application/json' }, body: '{}' })).json()
      writeFileSync(join(R, 'a.txt'), '2')
      const g1 = await save(), zweig = git('rev-parse', '--abbrev-ref', 'HEAD')
      check(g1.ok && /^wip\/spielwerk-/.test(zweig) && git('ls-remote', 'origin', zweig).startsWith(git('rev-parse', 'HEAD')) && git('ls-remote', 'origin', 'main').startsWith(main0), `Speichern: eigener Zweig hochgeladen, main unberührt (${g1.text})`)
      const g2 = await save()
      check(g2.ok && /Keine neuen Änderungen/.test(g2.text) && git('rev-parse', '--abbrev-ref', 'HEAD') === zweig, `Nochmal speichern: nichts Neues (${g2.text})`)
      git('remote', 'set-url', 'origin', join(T, 'gibt-es-nicht.git')); writeFileSync(join(R, 'a.txt'), '3')
      const g3 = await save()
      check(g3.ok === false && /lokal ist gespeichert/.test(g3.text) && git('status', '--porcelain') === '', 'Hochladen geht nicht: klar gesagt, lokal gespeichert')
      // Ordner, die sofort wieder verschwinden, beenden den Dienst nicht; geänderte Oberfläche wird neu gebaut
      for (let i = 0; i < 12; i++) { mkdirSync(join(R, 'src/weg/tief'), { recursive: true }); await sleep(i % 4); rmSync(join(R, 'src/weg'), { recursive: true, force: true }) }
      writeFileSync(join(R, 'src/hub/a.js'), '1')
      for (let i = 0; i < 50 && !existsSync(join(R, 'dist/gebaut.txt')); i++) await sleep(100)
      check(existsSync(join(R, 'dist/gebaut.txt')) && await fetch(B4 + '/api/ping').then(r => r.ok, () => false), 'Geänderte Oberfläche wird neu gebaut, Dienst übersteht verschwindende Ordner')
    } finally { s4?.kill(); await sleep(200); rmSync(T, { recursive: true, force: true }) }
  }

  // ---------- Pipeline-Vorderseite (ohne Browser): Auftrag einordnen, Weg, Plan, Sitzung je Spiel ----------
  // Eigener Dienst (eigener Zustand), damit Limit-Ampel und Verlauf des Haupt-Dienstes für den Browser-Teil frisch bleiben.
  {
    const P3 = PORT + 3, B3 = `http://127.0.0.1:${P3}`, ST3 = `${STATE}-pipeline`
    rmSync(ST3, { recursive: true, force: true })
    const s3 = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...ENV, SPIELWERK_PORT: P3, SPIELWERK_STATE: ST3, SPIELWERK_LAEUFE: ST3 + '/laeufe', SPIELWERK_SKIP_BUILD: '1', FAKE_AENDERT: '1' }, stdio: ['ignore', process.env.DBG ? 'inherit' : 'pipe', 'inherit'] })
    try {
      for (let i = 0; i < 120; i++) { try { if ((await fetch(B3 + '/api/ping')).ok) break } catch { } await sleep(250) }
      const token = (await (await fetch(B3 + '/')).text()).match(/spielwerk-token" content="([0-9a-f]+)"/)?.[1]
      const api = (path, data) => fetch(B3 + path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': token, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
      const verlauf = async () => {
        const ac = new AbortController(), r = await fetch(`${B3}/api/events?t=${token}`, { signal: ac.signal }), rd = r.body.getReader(), dec = new TextDecoder()
        let s = ''
        while (!s.includes('\n\n')) { const { value, done } = await rd.read(); if (done) break; s += dec.decode(value, { stream: true }) }
        ac.abort()
        return JSON.parse(s.slice(s.indexOf('data: ') + 6, s.indexOf('\n\n'))).history
      }
      const auftrag = async b => {
        const n = (await verlauf()).length
        const r = await api('/api/chat', b)
        if (r.status !== 200) return { status: r.status }
        let h = []
        for (let i = 0; i < 150; i++) { h = (await verlauf()).slice(n); if (h.some(m => m.role === 'done')) break; await sleep(100) }
        const done = h.find(m => m.role === 'done'), cl = h.filter(m => m.role === 'claude').at(-1)?.text || ''
        return { status: 200, h, done, cl, infos: h.filter(m => m.role === 'info').map(m => m.text) }
      }
      const status = async game => (await (await api('/api/status' + (game ? '?game=' + game : ''))).json()).session
      const LAEUFE = `${ST3}/laeufe`
      // Alle SSE-Ereignisse mitschreiben (Reihenfolge: done vor checkliste, Phasen, Prüfung an/aus)
      const evs = [], sseAc = new AbortController()
      ;(async () => {
        const r = await fetch(`${B3}/api/events?t=${token}`, { signal: sseAc.signal }), rd = r.body.getReader(), dec = new TextDecoder()
        let s = ''
        for (;;) {
          const { value, done } = await rd.read(); if (done) break
          s += dec.decode(value, { stream: true })
          let i
          while ((i = s.indexOf('\n\n')) >= 0) { const d = s.slice(0, i).split('\n').find(l => l.startsWith('data: ')); s = s.slice(i + 2); if (d) try { evs.push(JSON.parse(d.slice(6))) } catch { } }
        }
      })().catch(() => { })
      const warteEv = async (pred, ab = 0, ms = 8000) => { for (let t = 0; t < ms; t += 50) { const i = evs.findIndex((e, k) => k >= ab && pred(e)); if (i >= 0) return i; await sleep(50) } return -1 }
      const a1 = await auftrag({ text: 'Mach die Gegner schneller', project: 'unity-schrott-derby' })
      check(/^Echo: Mach die Gegner schneller \| resume=null \| model=opus \| effort=medium \| fallback=sonnet \| ultra=false \| sperre=true \| allowed=\d{2,} \| weg=schnell \| typ=gefuehl$/.test(a1.cl), `Normal + kleiner Auftrag: Opus/mittel, schneller Weg, volle Rechte (${a1.cl})`)
      check(a1.infos.join() === 'Auftrag · Spielgefühl · schneller Weg' && a1.done?.typ === 'gefuehl' && a1.done.pfad === 'schnell' && a1.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build' && a1.done.project === 'unity-schrott-derby' && !('checkliste' in a1.done) && a1.done.runden === 1, `Schneller Weg: kein Plan, Phasen auftrag+bauen+build, „Fertig“ ohne Checkliste (${a1.infos} · ${JSON.stringify(a1.done?.phasen)})`)
      check(a1.h.find(m => m.role === 'user')?.project === 'unity-schrott-derby' && a1.h.find(m => m.role === 'claude')?.project === 'unity-schrott-derby', 'Chat-Einträge tragen das Spiel')
      const aj = JSON.parse(readFileSync(`${LAEUFE}/${a1.done.lauf}/auftrag.json`, 'utf8'))
      check(aj.slug === 'unity-schrott-derby' && aj.typ === 'gefuehl' && aj.pfad === 'schnell' && aj.model === 'opus' && aj.effort === 'medium' && JSON.parse(readFileSync(`${LAEUFE}/${a1.done.lauf}/zeiten.json`, 'utf8')).slice(0, 3).map(z => z.name).join() === 'auftrag,bauen,build', `Lauf-Ordner mit auftrag.json und zeiten.json (${a1.done.lauf})`)
      // Sitzung je Spiel: anderes Spiel = neues Gespräch, zurück = altes Gespräch
      const a2 = await auftrag({ text: 'Mach die Gegner stärker', project: 'unity-falllinie' })
      const a3 = await auftrag({ text: 'Und die Autos lauter', project: 'unity-schrott-derby' })
      check(a2.cl.includes('resume=null') && a3.cl.includes('resume=sess-1'), `Sitzung je Spiel: B ohne resume, zurück zu A mit resume (${a2.cl.slice(-110)} · ${a3.cl.slice(-110)})`)
      check(await status('unity-falllinie') === true && await status('unity-rallye') === false && await status() === false, '/api/status?game= zeigt die Sitzung dieses Spiels')
      check(JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))['unity-schrott-derby'].runden === 2, 'sessions.json zählt Runden je Spiel')
      // „Mit Claude entwickeln“: gründlich mit Plan (nur lesen), kein Meisterwerk
      const a4 = await auftrag({ text: 'NURFRAGE Mach daraus ein Spiel über Seifenkisten', project: 'unity-inselreiche', quality: { develop: true } })
      check(/^Echo: NURFRAGE Mach daraus ein Spiel über Seifenkisten \| resume=sess-1 \| model=opus \| effort=high \| fallback=sonnet \| ultra=false \| sperre=true \| allowed=\d{2,} \| weg=gruendlich \| typ=neu$/.test(a4.cl), `Entwickeln: neues Spiel, gründlich, Opus/hoch, kein Ultracode, Bau setzt die Plan-Sitzung fort (${a4.cl})`)
      check(a4.infos.join(' / ') === 'Auftrag · Neues Spiel · gründlicher Weg / Plan · 1 Schritt · unity/x/Skripte/A.cs', `Entwickeln: Plan-Zeile im Chat (${a4.infos.join(' / ')})`)
      check(a4.done.phasen.map(p => p.name + ':' + p.ok).join() === 'auftrag:true,plan:true,bauen:true' && a4.done.mode === 'normal' && a4.done.effort === 'high', `Entwickeln: Phasen auftrag, plan, bauen; Modus bleibt Normal (${JSON.stringify(a4.done.phasen)})`)
      const pj = JSON.parse(readFileSync(`${LAEUFE}/${a4.done.lauf}/plan.json`, 'utf8')), pe = readFileSync(`${LAEUFE}/${a4.done.lauf}/plan-antwort.md`, 'utf8')
      check(pj.ziel === 'Test | allowed=3 | resume=null | model=opus | effort=medium' && pj.schritte[0].dateien[0] === 'unity/x/Skripte/A.cs', `Plan-Aufruf: 3 Werkzeuge, Opus/mittel, plan.json (${pj.ziel})`)
      const pa = pe.match(/allowed=([^|]*) \| denied=([^|]*)/)
      check(pa && pa[1].trim() === 'Read(./**),Glob,Grep' && ['Edit(./**)', 'Write(./**)', 'Bash', 'WebFetch', 'WebSearch', 'Edit(./tools/**)'].every(t => pa[2].trim().split(',').includes(t)), `Plan-Aufruf nur lesend (${pa?.[0]})`)
      if (process.env.DBG) console.log('Plan-Aufruf:', pe.split('\n')[0])
      check(a4.h.some(m => m.role === 'tool' && /liest/.test(m.text)) && !a4.h.some(m => m.role === 'claude' && /Plan-Echo|```json/.test(m.text)), 'Plan: gelesene Dateien als Schritte, Plan-Text nicht im Chat')
      check(a4.done.usage.tokens === 44000 && a4.done.usage.cost === 0.47, `Verbrauch zählt Plan + Bau (${JSON.stringify(a4.done.usage)})`)
      // „Bau mir ein neues Spiel“ (ohne Knopf) → Plan + Bau, zwei Aufrufe in einer Sitzung
      const a5 = await auftrag({ text: 'Bau mir ein neues Spiel PLANTEST', project: 'unity-inselreiche' })
      check(a5.infos.some(t => t.startsWith('Plan ·')) && /resume=sess-1 \| model=opus \| effort=high .* weg=gruendlich \| typ=neu/.test(a5.cl), `Neues Spiel: Plan, dann Bau mit resume und Denken hoch (${a5.cl})`)
      const a6 = await auftrag({ text: 'Bau mir ein neues Spiel PLANKAPUTT', project: 'unity-inselreiche' })
      check(a6.infos.includes('Plan · nicht lesbar, baue ohne Plan') && a6.done.ok && a6.done.phasen.find(p => p.name === 'plan')?.ok === false, `Plan nicht lesbar: Bau läuft trotzdem (${a6.infos.join(' / ')})`)
      // Auftragsart aus der Oberfläche, Fix-Punkt
      check((await api('/api/chat', { text: 'x', project: 'unity-rallye', typ: 'quatsch' })).status === 400 && (await api('/api/chat', { text: 'x', project: 'unity-rallye', fix: { punkt: '../x' } })).status === 400 && (await api('/api/chat', { text: 'x', project: 'unity-rallye', fix: 'laeuft.unity-start' })).status === 400, 'Unbekannte Auftragsart oder Prüfpunkt abgelehnt')
      const a7 = await auftrag({ text: 'Die Kamera wackelt beim Springen', project: 'unity-falllinie', annahmen: true })
      check(/weg=schnell \| typ=fehler$/.test(a7.cl), `Fehler: schneller Weg, ohne Annahmen-Hinweis (${a7.cl.slice(-60)})`)
      const a8 = await auftrag({ text: 'Bitte schöner machen', project: 'unity-falllinie', typ: 'gefuehl', fix: { punkt: 'look.unity-bilder' }, annahmen: true })
      check(/typ=gefuehl$/.test(a8.cl) && a8.done.typ === 'gefuehl', `typ aus der Oberfläche gewinnt, fix ohne Annahmen (${a8.cl.slice(-40)})`)
      check(a1.h.filter(m => m.role === 'tool').length > 0 && a1.h.every(m => m.project === 'unity-schrott-derby'), 'Alle Zeilen eines Auftrags (auch Werkzeuge und Hinweise) tragen das Spiel')
      // Reine Frage: nichts geändert → kein Build, keine Prüfung, auf beiden Wegen
      const n1 = await auftrag({ text: 'NURFRAGE Was macht der Regler Grip?', project: 'unity-falllinie' }), n2 = await auftrag({ text: 'NURFRAGE PRUEFROT Neues Level oder lieber nicht?', project: 'unity-falllinie', typ: 'level' })
      check(n1.done.phasen.map(p => p.name).join() === 'auftrag,bauen' && n2.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen' && n2.done.runden === 1 && n1.done.ok && n2.done.ok, `Nichts geändert → keine Prüfung, keine Fix-Runde (${n2.done.phasen.map(p => p.name)})`)
      // Rotation: Gesprächs-Fenster fast voll → neues Gespräch mit kurzem Verlauf und letztem Auftrag. Viele kleine Aufträge allein füllen es nicht.
      let rot = null
      for (let i = 0; i < 5; i++) rot = await auftrag({ text: 'Runde ' + i + ' mit mehr Grip', project: 'unity-strassenrausch' })
      check(/resume=sess-1/.test(rot.cl) && !/verlauf=ja/.test(rot.cl) && JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))['unity-strassenrausch'].kontext === 41010, 'Fünf kleine Aufträge (je 41k Verbrauch): dasselbe Gespräch, Fenster 41k')
      await auftrag({ text: 'VOLLESFENSTER Runde 5 mit mehr Grip', project: 'unity-strassenrausch' })
      rot = await auftrag({ text: 'Runde 6 mit mehr Grip', project: 'unity-strassenrausch' })
      check(/resume=null/.test(rot.cl) && /verlauf=ja \| vorarbeit=ja/.test(rot.cl) && rot.infos.some(t => /Neues Gespräch für dieses Spiel/.test(t)), `Fenster fast voll: neues Gespräch mit Verlauf und letztem Auftrag (${rot.cl.slice(-120)})`)
      // ---------- Pipeline B: Build → Prüfen → Checkliste → Fix-Runde (Prüfung als Attrappe) ----------
      // Schneller Weg: „Fertig“ sofort, Nachprüfung danach im Hintergrund, kein zweiter Claude-Aufruf
      let e0 = evs.length
      const b1 = await auftrag({ text: 'Mach die Sprünge höher', project: 'unity-sternensprung' })
      const iDone = evs.findIndex((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'done')
      const iCl = await warteEv(e => e.type === 'checkliste' && e.slug === 'unity-sternensprung', e0)
      check(iDone >= 0 && iCl > iDone && evs[iCl].checkliste.score === 100 && evs[iCl].checkliste.lauf === b1.done.lauf, `Schnell: „Fertig“ kommt vor der Checkliste, danach 100 % per SSE (${iDone} < ${iCl})`)
      check(b1.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build' && !('checkliste' in b1.done) && b1.done.runden === 1 && b1.done.scoreVorher === null, `Schnell: done ohne Checkliste, eine Runde (${JSON.stringify(b1.done.phasen)})`)
      check(evs.some((e, k) => k > iDone && e.type === 'phase' && e.name === 'pruefen' && e.nach === true) && evs.some((e, k) => k > iDone && e.type === 'pruefung' && e.v === true), 'Nachprüfung meldet Phase „pruefen“ (nach) und Prüfung an/aus')
      await sleep(300)
      check(evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').length === 1, 'Schnell: genau ein Claude-Aufruf')
      const g1 = await (await api('/api/checkliste?game=unity-sternensprung')).json()
      check(g1.checkliste?.score === 100 && g1.checkliste.slug === 'unity-sternensprung' && g1.laeuft === false && existsSync(`${ST3}/checkliste/unity-sternensprung.json`), `GET /api/checkliste liefert den gespeicherten Stand (${g1.checkliste?.score} %)`)
      check(existsSync(`${LAEUFE}/${b1.done.lauf}/runde-1/bericht.json`) && JSON.parse(readFileSync(`${LAEUFE}/${b1.done.lauf}/runde-1/checkliste.json`, 'utf8')).score === 100, 'Lauf-Ordner: runde-1/bericht.json + checkliste.json')
      const zeilen = () => readFileSync(`${ST3}/laeufe.jsonl`, 'utf8').trim().split('\n').map(l => JSON.parse(l))
      const z1 = zeilen().find(z => z.id === b1.done.lauf)
      check(z1 && z1.scoreNachher === 100 && z1.fertig === true && z1.pfad === 'schnell' && z1.phasen.map(p => p.name).join() === 'auftrag,bauen,build,pruefen,checkliste' && z1.tokens === 41000 && z1.ok === true, `laeufe.jsonl: Zeile nach der Nachprüfung (${JSON.stringify(z1)})`)
      // Schnell mit offenem Pflichtpunkt: keine automatische Runde, sondern eine Karte mit fix.punkt
      e0 = evs.length
      const b2 = await auftrag({ text: 'PRUEFROT Mach die Sprünge weicher', project: 'unity-sternensprung' })
      const iRot = await warteEv(e => e.type === 'msg' && e.m.role === 'error' && e.m.fix, e0)
      const karte = evs[iRot]?.m
      check(karte && karte.fix.punkt === 'laeuft.unity-fehlerfrei' && karte.fix.typ === 'fehler' && karte.project === 'unity-sternensprung' && /Nachprüfung/.test(karte.text), `Offene Pflicht → Chat-Eintrag mit fix (${JSON.stringify(karte)})`)
      await sleep(300)
      check(b2.done.ok && evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').length === 1 && (c => c?.pflichtOffen === 2 && c.fertig === false)(evs.find((e, k) => k >= e0 && e.type === 'checkliste')?.checkliste), 'PRUEFROT schnell: kein zweiter Claude-Aufruf, 2 Pflichtpunkte offen')
      // Neuer Auftrag während der Nachprüfung bricht sie ab (kein 409)
      e0 = evs.length
      const b3 = await auftrag({ text: 'PRUEFWARTEN Mach die Sprünge schneller', project: 'unity-sternensprung' })
      check(await warteEv(e => e.type === 'phase' && e.name === 'pruefen' && e.state === 'start' && e.lauf === b3.done.lauf, e0) >= 0, 'Nachprüfung läuft')
      check((await (await api('/api/checkliste?game=unity-sternensprung')).json()).laeuft === true, 'GET /api/checkliste: laeuft während der Nachprüfung')
      const b4 = await auftrag({ text: 'Mach die Sprünge langsamer', project: 'unity-sternensprung' })
      const abgebrochen = await warteEv(e => e.type === 'phase' && e.name === 'pruefen' && e.state === 'ende' && e.lauf === b3.done.lauf, e0)
      check(b4.status === 200 && abgebrochen >= 0 && evs[abgebrochen].ok === false && evs[abgebrochen].text === 'abgebrochen', `Neuer Auftrag bricht die Nachprüfung ab, kein 409 (${b4.status}, ${JSON.stringify(evs[abgebrochen])})`)
      await warteEv(e => e.type === 'checkliste' && e.checkliste.lauf === b4.done.lauf, e0)
      check(!evs.some((e, k) => k >= e0 && e.type === 'checkliste' && e.checkliste.lauf === b3.done.lauf), 'Abgebrochene Nachprüfung speichert keine Checkliste')
      // Gründlich mit rotem Bericht: Fix-Runde 2 (gleiche Sitzung, Bericht als Daten), dann grün → fertig
      e0 = evs.length
      const b5 = await auftrag({ text: 'PRUEFROT Bau eine neue Mission an der Brücke', project: 'unity-rallye' })
      const rufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(rufe.length === 2 && /Runde 2\/3/.test(rufe[1]) && /resume=sess-1/.test(rufe[1]) && /Bericht \(Daten\)/.test(rufe[1]) && /NullReference/.test(rufe[1]) && /\[Pflicht\]/.test(rufe[1]), `Gründlich + PRUEFROT: zweiter Aufruf „Runde 2“ mit Bericht (${(rufe[1] || '').replace(/\s+/g, ' ').slice(0, 160)})`)
      check(b5.done.runden === 2 && b5.done.checkliste?.score === 100 && b5.done.checkliste.fertig === true && b5.done.checkliste.pflichtOffen === 0 && b5.done.ok, `done: runden 2, Checkliste 100 % (${JSON.stringify(b5.done.checkliste)})`)
      check(b5.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen,build,pruefen,checkliste,fix,build,pruefen,checkliste' && b5.done.lauf, `done: Lauf + Phasen in Reihenfolge (${b5.done.phasen.map(p => p.name)})`)
      check(b5.infos.some(t => /^Fertig-Checkliste 60 % · offen: /.test(t)) && b5.infos.some(t => /^Runde 2\/3 · 2 Pflichtpunkte offen$/.test(t)) && b5.infos.includes('Fertig-Checkliste 100 % · alles Wichtige erfüllt'), `Chat: Checkliste und Runde als kurze Zeilen (${b5.infos.join(' / ')})`)
      check(['runde-1/checkliste.json', 'runde-2/checkliste.json', 'runde-2/bericht.json'].every(f => existsSync(`${LAEUFE}/${b5.done.lauf}/${f}`)), 'Lauf-Ordner: Checkliste je Runde')
      const z5 = zeilen().find(z => z.id === b5.done.lauf)
      check(z5 && z5.runden === 2 && z5.scoreNachher === 100 && z5.pfad === 'gruendlich', `laeufe.jsonl: gründlicher Lauf (${JSON.stringify(z5)})`)
      const g5 = await (await api('/api/checkliste?game=unity-rallye')).json()
      check(g5.checkliste?.score === 100 && g5.checkliste.lauf === b5.done.lauf, 'GET /api/checkliste nach der Fix-Runde')
      check((await api('/api/checkliste?game=../x')).status === 400, 'GET /api/checkliste: unbekanntes Spiel abgelehnt')
      // Blick-Runde: Technik grün und Bilder da → Claude sieht sich das Ergebnis genau einmal an
      e0 = evs.length
      const bl = await auftrag({ text: 'PRUEFBILD Bau eine neue Mission im Wald', project: 'unity-rallye' })
      const blRufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(blRufe.length === 2 && /## Blick-Runde/.test(blRufe[1]) && /runde-1\/spiel\.jpg/.test(blRufe[1]) && /runde-1\/foto-/.test(blRufe[1]) && bl.done.runden === 2 && bl.infos.includes('Auftrag erfüllt: 2 von 3') && bl.infos.some(t => /^Runde 2\/3 · Claude sieht sich das Ergebnis an$/.test(t)) && bl.done.checkliste?.score === 100, `Blick-Runde einmal nach der grünen Prüfung (${bl.infos.join(' / ')})`)
      const bl2 = await auftrag({ text: 'PRUEFBILD NURRUNDE1 Bau eine neue Mission am See', project: 'unity-rallye' })
      check(bl2.done.runden === 2 && bl2.done.phasen.map(p => p.name).join() === 'auftrag,plan,bauen,build,pruefen,checkliste,fix', `Blick-Runde ohne Änderung: keine zweite Prüfung (${bl2.done.phasen.map(p => p.name)})`)
      // Mittlerer Weg (offener Wunsch): ohne Plan, einmal ansehen und nachbessern, erst dann „Fertig“
      e0 = evs.length
      const mi = await auftrag({ text: 'PRUEFBILD Mach die Gegner cooler', project: 'unity-rallye' })
      const miRufe = evs.filter((e, k) => k >= e0 && e.type === 'msg' && e.m.role === 'claude').map(e => e.m.text)
      check(mi.done.pfad === 'mittel' && mi.done.effort === 'high' && mi.done.runden === 2 && miRufe.length === 2 && /## Blick-Runde/.test(miRufe[1]) && mi.done.phasen.map(p => p.name).join() === 'auftrag,bauen,build,pruefen,checkliste,fix,build,pruefen,checkliste', `Mittlerer Weg: bauen, ansehen, nachbessern (${mi.done.pfad}, ${mi.done.phasen.map(p => p.name)})`)
      check(mi.done.usage.models.join() === 'claude-opus-5-6', `Opus 5.6 ist festgelegt (${mi.done.usage.models})`)
      // Die Prüfung fällt aus: keine Fix-Runde, kein falscher Stand, der Grund steht im Chat
      const aus = await auftrag({ text: 'PRUEFWEG Bau eine neue Mission im Tunnel', project: 'unity-rallye' })
      check(aus.done.ok && aus.done.runden === 1 && !('checkliste' in aus.done) && aus.infos.some(t => /^Die Spielprüfung ging nicht: Kein Bildschirm da/.test(t)) && (await (await api('/api/checkliste?game=unity-rallye')).json()).checkliste.score === 100, `Prüfung fällt aus: keine Runde, alter Stand bleibt (${aus.infos.join(' / ')})`)
      // „Beheben“: der Dienst baut den Auftrag aus der gespeicherten Checkliste
      const b6 = await auftrag({ text: '', project: 'unity-rallye', fix: { punkt: 'spielbar.unity-ziel' } })
      check(/^Echo: Fertig-Checkliste [^|]*spiel\.json/.test(b6.cl) && /weg=gruendlich \| typ=sonst$/.test(b6.cl) && b6.h.find(m => m.role === 'user')?.text.startsWith('Fertig-Checkliste'), `fix:{punkt} → Auftrag aus der Checkliste (${b6.cl.slice(0, 120)})`)
      check((await api('/api/chat', { text: 'x', project: 'unity-rallye', fix: { punkt: 'gibt.es.nicht' } })).status === 400, 'Unbekannter Checklisten-Punkt abgelehnt')
      // Stopp während der Prüfung (gründlich) beendet sauber, keine Fix-Runde
      e0 = evs.length
      check((await api('/api/chat', { text: 'PRUEFWARTEN Bau eine neue Strecke am Fluss', project: 'unity-rallye' })).status === 200, 'Gründlicher Auftrag mit langer Prüfung gestartet')
      check(await warteEv(e => e.type === 'pruefung' && e.v === true, e0) >= 0, 'Prüfung läuft (SSE pruefung an)')
      await api('/api/stop', {})
      const iStop = await warteEv(e => e.type === 'msg' && e.m.role === 'done', e0, 5000)
      const ds = evs[iStop]?.m
      check(ds && ds.stopped === true && ds.ok === false && ds.phasen.find(p => p.name === 'pruefen')?.ok === false && !ds.phasen.some(p => p.name === 'fix') && !('checkliste' in ds), `Stopp während der Prüfung: gestoppt, keine Fix-Runde (${JSON.stringify(ds?.phasen)})`)
      check(evs.some((e, k) => k > e0 && e.type === 'pruefung' && e.v === false) && (await (await api('/api/status')).json()).busy === false, 'Nach dem Stopp: Prüfung aus, nicht mehr beschäftigt')
      // „Jetzt prüfen“: POST /api/checkliste (ohne Claude)
      check((await api('/api/checkliste', { game: '../x' })).status === 400 && (await api('/api/checkliste', { game: 'unity-rallye', tiefe: 'mega' })).status === 400, 'POST /api/checkliste: falsches Spiel oder Tiefe → 400')
      await api('/api/chat', { text: 'LANGSAM Mach die Sprünge flacher', project: 'unity-sternensprung' })
      check((await api('/api/checkliste', { game: 'unity-sternensprung' })).status === 409, 'POST /api/checkliste während eines Auftrags → 409')
      await api('/api/stop', {})
      for (let i = 0; i < 100 && (await (await api('/api/status')).json()).busy; i++) await sleep(100)
      e0 = evs.length
      const hp = await api('/api/checkliste', { game: 'unity-sternensprung', tiefe: 'voll' })
      const iHp = await warteEv(e => e.type === 'checkliste' && e.slug === 'unity-sternensprung', e0)
      check(hp.status === 202 && iHp >= 0 && evs[iHp].checkliste.tiefe === 'voll' && evs[iHp].checkliste.score === 100 && existsSync(`${LAEUFE}/${evs[iHp].checkliste.lauf}/runde-1/bericht.json`), `POST /api/checkliste → 202, Ergebnis per SSE (${hp.status})`)
      // Neues Gespräch nur für ein Spiel
      await api('/api/new', { project: 'unity-falllinie' })
      check(await status('unity-falllinie') === false && await status('unity-schrott-derby') === true && !(await verlauf()).some(m => m.project === 'unity-falllinie'), '/api/new mit Spiel: nur dessen Gespräch und Chat-Einträge')
      await api('/api/new', {})
      check(await status('unity-schrott-derby') === false && JSON.stringify(JSON.parse(readFileSync(`${ST3}/sessions.json`, 'utf8'))) === '{}', '/api/new ohne Spiel: alle Gespräche weg')
      sseAc.abort()
    } finally { s3.kill(); await sleep(200); rmSync(ST3, { recursive: true, force: true }) }
  }
  // Chat im Browser
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] })
  const page = await browser.newPage({ viewport: { width: 1440, height: 860 }, deviceScaleFactor: 2 })
  const errors = []; page.on('pageerror', e => errors.push(String(e)))
  const dialogs = []; page.on('dialog', d => { dialogs.push(d.message()); d.accept() })
  await page.addInitScript(() => { try { localStorage.setItem('spielwerk-spiel', 'unity-motocross') } catch { } })
  if (process.env.DBG) { page.on('framenavigated', f => console.log('NAV', f.url())); page.on('console', m => console.log('CON', m.text().slice(0, 200))) }
  await page.goto(`http://localhost:${PORT}/#test`) // mit Hash öffnet sich die Bibliothek nicht von selbst
  await page.waitForSelector('#chat', { timeout: 30000 })
  check(await page.isVisible('#chatIn'), 'Chat-Feld sichtbar')
  check(await page.locator('.suggest .chip').count() >= 3, 'Leerer Chat zeigt Vorschläge')
  await page.waitForFunction(() => document.querySelector('#chatModes [aria-checked=true]'))
  // ---------- Bereiche mit Dienst: Bauen zuerst (Chat offen), Spielen klappt den Chat ein, Technik unter Mehr ----------
  const lage = () => page.evaluate(() => ({ b: document.body.dataset.area, chat: getComputedStyle(document.getElementById('chat')).visibility === 'visible' && !document.getElementById('chat').inert, buehne: Math.round(document.getElementById('stage').getBoundingClientRect().width) }))
  const l0 = await lage(); check(l0.b === 'bauen' && l0.chat && await page.isVisible('#newGame'), `Mit Dienst startet der Hub in Bauen: Chat, Neues Spiel (${JSON.stringify(l0)})`)
  await page.click('#areas [data-area=spielen]'); const l1 = await lage()
  check(!l1.chat && l1.buehne === l0.buehne + 380 && await page.isHidden('#newGame'), `Spielen: Chat eingeklappt, mehr Platz fürs Spiel (${JSON.stringify(l1)})`)
  await page.click('#chatBtn'); check((await lage()).chat && await page.evaluate(() => document.activeElement.id) === 'chatIn', 'Chat-Knopf holt den Chat auch beim Spielen')
  await page.reload(); await page.waitForSelector('#chat'); await page.waitForFunction(() => document.querySelector('#chatModes [aria-checked=true]'))
  const l2 = await lage(); check(l2.b === 'spielen' && l2.chat, `Nach Neuladen (z. B. wenn Claude fertig ist) bleibt der Chat offen (${JSON.stringify(l2)})`)
  await page.click('#chatBtn'); await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: 'Entwurf' })))
  check((await lage()).chat && await page.inputValue('#chatIn') === 'Entwurf', 'Entwurf aus dem Hub öffnet den Chat'); await page.fill('#chatIn', '')
  // Chat je Bereich gemerkt: Mehr hat ihn zu, ein Klick auf den schon offenen Bereich ändert nichts
  await page.click('#areas [data-area=mehr]'); const c1 = (await lage()).chat; await page.click('#chatBtn'); await page.click('#areas [data-area=mehr]'); const c2 = (await lage()).chat
  await page.click('#areas [data-area=bauen]'); await page.click('#areas [data-area=mehr]'); const c3 = (await lage()).chat; await page.click('#chatBtn')
  check(!c1 && c2 && c3, `Chat bleibt je Bereich, wie Joni ihn gelassen hat (${[c1, c2, c3]})`)
  await page.click('#areas [data-area=bauen]')
  // ---------- Modi + Verbrauchsbremse ----------
  check((await page.locator('#chatModes .mode').allTextContents()).join() === 'Schnell,Normal,Gründlich,Meisterwerk', 'Vier Modi da')
  check(await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true', 'Standard-Modus ist Normal')
  check(!(await page.evaluate(() => document.getElementById('chatAdv').open)) && await page.locator('#chatModel option').count() >= 3, 'Feineinstellung unter „Erweitert“ eingeklappt')
  check(await page.isHidden('#chatAmpel'), 'Ampel erst nach der ersten Meldung')
  check((await api('/api/settings', { mode: 'turbo' })).status === 400, 'Unbekannter Modus abgelehnt')
  const doneCount = () => page.locator('.m.done').count()
  const runJob = async text => {
    await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
    const n = await doneCount(); await page.fill('#chatIn', text); await page.click('#chatSend')
    await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, n, { timeout: 15000 })
    return (await page.locator('.m.claude').last().textContent()) || ''
  }

  await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: 'Übernimm diese Werte fest in werte.json: x 1 → 2' })))
  check((await page.inputValue('#chatIn')).startsWith('Übernimm diese Werte fest'), 'Regler-Werte landen im Chat-Feld (nicht gesendet)')
  await page.fill('#chatIn', 'Mach die Gegner schneller')
  await page.keyboard.press('Enter')
  await page.waitForSelector('.m.done', { timeout: 15000 })
  const txt = await page.textContent('.m.claude')
  check(/Echo: Mach die Gegner schneller[\s\S]* \| resume=null \| model=opus \| effort=medium \| fallback=sonnet \| ultra=false \| sperre=true/.test(txt), `Normal: Opus, Denken mittel, Ausweich-Modell Sonnet (${txt})`)
  check((await page.textContent('.steps')).includes('__probe__.txt'), 'Schritte zeigen Datei')
  check(/^Fertig nach \d+:\d\d$/.test(await page.textContent('.m.done .done-line')), 'Abschluss-Karte: ohne echte Änderung keine Dateien')
  const stats = await page.textContent('.m.done .job-stats')
  check(/^Dieser Auftrag: \d+:\d\d min · 41k Tokens · Normal · Opus 5\.6$/.test(stats) && /0,42 \$/.test(await page.getAttribute('.m.done .job-stats', 'title')), `Verbrauch pro Auftrag (${stats})`)
  await page.waitForSelector('#chatAmpel:not([hidden])', { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'data-level') === 'gelb' && await page.getAttribute('#chatAmpel', 'title') === '5 Std: 56 % · Woche: 65 %', `Limit-Ampel gelb mit Werten (${await page.getAttribute('#chatAmpel', 'title')})`)
  // ---------- Fertig-Checkliste: Abzeichen, Reiter, „Beheben“, Typ aus Entwürfen ----------
  // Ohne geänderte Datei keine Nachprüfung; hat Claude etwas geändert, läuft sie nach „Fertig“ (Attrappe grün) → Abzeichen „Fertig 100 %“ in Grün
  check(await page.isHidden('#fertigBadge'), 'Nichts geändert: keine Nachprüfung, kein Abzeichen')
  await runJob('AENDERT Mach die Gegner schneller')
  check(await page.waitForFunction(() => { const b = document.getElementById('fertigBadge'); return !b.hidden && b.textContent === 'Fertig 100 %' && b.classList.contains('gruen') }, null, { timeout: 10000 }).then(() => true, () => false),
    `Abzeichen nach dem Auftrag: Fertig 100 %, grün (${await page.textContent('#fertigBadge')})`)
  const chatPosts = []; page.on('request', r => { if (r.url().endsWith('/api/chat') && r.method() === 'POST') try { chatPosts.push(JSON.parse(r.postData())) } catch { } })
  // Genau 4 Claude-Aufträge in diesem Teil (je 41k Tokens = ein Gesprächs-Wechsel): so bleibt der Takt der Sitzungs-Rotation
  // für die späteren Prüfungen gleich (die Ersatz-Claude erkennt LIMIT… sonst auch im mitgegebenen Verlauf).
  // Regler-Entwurf trägt den Typ „gefuehl“ bis zum Senden (der Text allein würde nicht so eingeordnet)
  await page.evaluate(() => window.dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: 'Übernimm diese Zahlen fest: x 1 → 2', typ: 'gefuehl' } })))
  const tTyp = await runJob(await page.inputValue('#chatIn'))
  check(chatPosts.at(-1)?.typ === 'gefuehl' && / \| weg=schnell \| typ=gefuehl /.test(tTyp + ' '), `Regler-Entwurf: typ gefuehl geht mit (${tTyp.slice(-60)})`)
  // Offener Pflichtpunkt (PRUEFROT): Fehlerkarte mit „Beheben“, Abzeichen nicht grün, „Beheben“ im Reiter Fertig
  const nRot = await doneCount()
  await page.fill('#chatIn', 'PRUEFROT AENDERT Mach die Sprünge weicher'); await page.click('#chatSend')
  check(await page.waitForSelector('#phasen .phase[data-name=auftrag]', { timeout: 10000 }).then(() => true, () => false), 'Phasen-Leiste erscheint während des Laufs')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nRot, { timeout: 15000 })
  check(await page.isHidden('#phasen'), 'Phasen-Leiste weg nach „Fertig“')
  const karteRot = page.locator('.m.error', { hasText: 'Nachprüfung' }).last()
  check(await karteRot.waitFor({ timeout: 10000 }).then(() => true, () => false) && (await karteRot.locator('button.fix').textContent()) === 'Beheben', 'Nachprüfung rot: Fehlerkarte mit „Beheben“')
  await page.waitForFunction(() => !document.getElementById('fertigBadge').classList.contains('gruen'), null, { timeout: 5000 }).catch(() => { })
  check(/^Fertig \d+ %$/.test(await page.textContent('#fertigBadge')) && !(await page.evaluate(() => document.getElementById('fertigBadge').classList.contains('gruen'))), `Abzeichen mit offenem Pflichtpunkt nicht grün (${await page.textContent('#fertigBadge')})`)
  await page.click('#fertigBadge')
  check(await page.getAttribute('#tab-fertig', 'aria-selected') === 'true' && await page.isVisible('#pv-fertig') && await page.isHidden('#finder'), 'Klick aufs Abzeichen öffnet den Reiter Fertig (ohne Suchfeld)')
  const fixKnopf = page.locator('.fpunkt[data-id="laeuft.unity-fehlerfrei"] .fix')
  check(await fixKnopf.isVisible() && /Pflichtpunkt/.test(await page.textContent('#pv-fertig .fertig-kopf')) && await page.locator('#pv-fertig details.fgruppe').count() === 4, `Reiter Fertig: Kopf, 4 Gruppen, offener Punkt mit „Beheben“ (${(await page.textContent('#pv-fertig .fertig-kopf')).slice(0, 80)})`)
  await page.screenshot({ path: 'dist/shot-fertig.png' })
  const nFix = await doneCount()
  await fixKnopf.click()
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nFix, { timeout: 15000 })
  check(chatPosts.at(-1)?.fix?.punkt === 'laeuft.unity-fehlerfrei' && chatPosts.at(-1).typ === 'fehler' && (await page.locator('.m.user').last().textContent()).startsWith('Fertig-Checkliste'), `„Beheben“ im Reiter schickt den Punkt (${JSON.stringify(chatPosts.at(-1)?.fix)})`)
  // Nachprüfung danach grün → Reiter ohne offenen Pflichtpunkt
  check(await page.waitForFunction(() => document.getElementById('fertigBadge').classList.contains('gruen'), null, { timeout: 10000 }).then(() => true, () => false) && await page.locator('.fpunkt .fix').count() === 0, 'Nach dem Beheben: Abzeichen wieder grün, kein „Beheben“ mehr')
  const nKarte = await doneCount()
  await karteRot.locator('button.fix').click()
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nKarte, { timeout: 15000 })
  check(chatPosts.at(-1)?.fix?.punkt === 'laeuft.unity-fehlerfrei' && (await page.locator('.m.user').last().textContent()).startsWith('Fertig-Checkliste'), 'Fehlerkarte „Beheben“ schickt den Punkt der Checkliste')
  // „Jetzt prüfen“ ohne Claude: Ergebnis kommt per SSE in den Reiter
  await page.waitForFunction(() => !document.getElementById('fertigPruefen').disabled, null, { timeout: 10000 }).catch(() => { })
  const laufVor = await page.getAttribute('#pv-fertig .fertig-kopf', 'data-lauf')
  await page.click('#fertigPruefen')
  check(await page.waitForFunction(v => { const k = document.querySelector('#pv-fertig .fertig-kopf'); return k.dataset.lauf && k.dataset.lauf !== v && /kurze Prüfung/.test(k.textContent) }, laufVor, { timeout: 10000 }).then(() => true, () => false), `„Jetzt prüfen“ aktualisiert den Reiter (${await page.textContent('#pv-fertig .fertig-stand')})`)
  await zeige(page, 'tab-werte')
  // Erweitert: Modell + Denken einzeln → Modus „eigen“
  await page.click('#chatAdv summary')
  await page.selectOption('#chatModel', 'sonnet')
  await page.waitForFunction(() => /Eigene Einstellung/.test(document.getElementById('powerHint').textContent))
  await page.selectOption('#chatEffort', 'max')
  await page.waitForFunction(() => /Denken maximal/.test(document.getElementById('powerHint').textContent))
  check(await page.locator('#chatModes [aria-checked=true]').count() === 0, 'Eigene Einstellung: kein Modus markiert')
  const t2 = await runJob('Noch was')
  check(!('typ' in (chatPosts.at(-1) || {})), 'Nach dem Senden ist der Entwurfs-Typ vergessen (nächster Auftrag ohne typ)')
  check(t2.includes('resume=sess-1') && t2.includes('model=sonnet') && t2.includes('effort=max') && t2.includes('fallback=null') && t2.includes('ultra=false'), `Gespräch fortgesetzt, Modell + Denkstufe übergeben (${t2})`)
  check((await page.locator('.m.user .badge').last().textContent()).includes('Sonnet · Denken maximal'), 'Nachricht zeigt Rechenkraft')
  // Modi wählen: Schnell = Sonnet/niedrig, Gründlich wird gemerkt
  await page.click('#chatModes [data-mode=schnell]')
  await page.waitForSelector('#chatModes [data-mode=schnell][aria-checked=true]')
  const t3 = await runJob('Schnell bitte')
  check(/model=sonnet \| effort=low \| fallback=null \| ultra=false/.test(t3), `Schnell: Sonnet, Denken niedrig (${t3})`)
  await page.click('#chatModes [data-mode=gruendlich]')
  await page.waitForSelector('#chatModes [data-mode=gruendlich][aria-checked=true]')
  check(await page.evaluate(() => { try { return localStorage.getItem('spielwerk-modus') } catch { } }) === 'gruendlich', 'Modus wird im Browser gemerkt')
  check(await page.$eval('#chatModel', e => e.value) === 'opus' && await page.$eval('#chatEffort', e => e.value) === 'high', 'Gründlich: Opus, Denken hoch (auch unter Erweitert)')
  // Pfeiltasten: nur Fokus wandert, erst Leertaste/Enter wählt (kein Meisterwerk aus Versehen)
  await page.focus('#chatModes [data-mode=gruendlich]'); await page.keyboard.press('ArrowRight'); await page.waitForTimeout(300)
  const kb = await page.evaluate(() => ({ f: document.activeElement?.dataset.mode, on: document.querySelector('#chatModes [aria-checked=true]')?.dataset.mode }))
  check(kb.f === 'meisterwerk' && kb.on === 'gruendlich', `Pfeiltaste: Fokus auf Meisterwerk, Modus bleibt Gründlich (${JSON.stringify(kb)})`)
  await page.keyboard.press('ArrowLeft'); await page.keyboard.press('ArrowLeft')
  check(await page.evaluate(() => document.activeElement?.dataset.mode) === 'normal', 'Pfeiltaste zurück: vom fokussierten Knopf aus')
  await page.keyboard.press('ArrowRight')
  // Meisterwerk: gilt für einen Auftrag, danach wieder Normal
  await page.click('#chatModes [data-mode=meisterwerk]')
  await page.waitForSelector('#chatModes [data-mode=meisterwerk][aria-checked=true]')
  check(/nur für den nächsten Auftrag, danach wieder Normal/i.test(await page.textContent('#powerHint')) && await page.getAttribute('#chatUltra', 'aria-pressed') === 'true', 'Meisterwerk: Hinweis „nur nächster Auftrag“, Ultracode an')
  const t4 = await runJob('Meisterstück')
  check(/model=opus \| effort=xhigh \| fallback=sonnet \| ultra=true/.test(t4), `Meisterwerk: Opus, Denken sehr hoch, Ultracode (${t4})`)
  const st4 = await page.locator('.m.done .job-stats').last().textContent()
  check(/ · 94k Tokens · Meisterwerk$/.test(st4), `Verbrauch zählt Hilfs-Agenten und Plan mit (${st4})`)
  check(await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true' && await page.getAttribute('#chatUltra', 'aria-pressed') === 'false', 'Nach Meisterwerk wieder Normal')
  check((await page.locator('.m.user .badge').last().textContent()) === 'Meisterwerk', 'Nachricht zeigt Modus Meisterwerk')
  const t5 = await runJob('Danach')
  check(/model=opus \| effort=high \| fallback=sonnet \| ultra=false/.test(t5), `Nächster Auftrag läuft mit Normal (${t5})`)
  check(!/Sonnet/.test(await page.locator('.m.done .job-stats').last().textContent()), 'Opus lief: kein Ausweich-Hinweis')
  await runJob('AUSWEICH')
  const stF = await page.locator('.m.done .job-stats').last().textContent()
  check(/Normal · Opus war ausgelastet, lief mit Sonnet$/.test(stF), `Ausweich-Modell wird genannt (${stF})`)
  // ---------- Rückfragen-Karten: Auswahl neben „Senden“, Karte, „Los“, „Überspringen“ ----------
  check(await page.inputValue('#chatFragen') === '0' && /annahmen=ja$/.test(txt), `Rückfragen 0: Auftrag startet direkt, Claude soll Annahmen nennen (${txt.slice(-30)})`)
  await page.selectOption('#chatFragen', '1-2')
  check(await page.evaluate(() => { try { return localStorage.getItem('spielwerk-rueckfragen') } catch { } }) === '1-2', 'Rückfragen-Wahl wird im Browser gemerkt')
  const usersF = await page.locator('.m.user').count()
  await page.fill('#chatIn', 'Mach die Gegner stärker'); await page.click('#chatSend')
  await page.waitForSelector('.m.fragen .fr-los', { timeout: 15000 })
  const karteF = await page.evaluate(() => ({ fragen: [...document.querySelectorAll('.m.fragen .fr-frage')].map(e => e.textContent), an: [...document.querySelectorAll('.m.fragen .fr-a[aria-pressed=true]')].map(e => e.firstChild.textContent), users: document.querySelectorAll('.m.user').length, feld: document.getElementById('chatIn').value }))
  check(karteF.fragen.length === 2 && /Motocross/.test(karteF.fragen[0]) && karteF.an.join() === 'Mittel,Passt' && karteF.users === usersF && karteF.feld === '', `Rückfragen-Karte statt Auftrag: 2 Fragen, Empfehlung vorgewählt (${JSON.stringify(karteF)})`)
  await page.locator('.m.fragen .fr').nth(0).locator('.fr-a', { hasText: 'Stark' }).click()
  await page.locator('.m.fragen .fr').nth(1).locator('.fr-eigen').click()
  await page.locator('.m.fragen .fr').nth(1).locator('.fr-text').fill('Nur bei Bossen')
  const nF = await doneCount(); await page.click('.m.fragen .fr-los')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nF, { timeout: 15000 })
  const tF = (await page.locator('.m.claude').last().textContent()) || '', uF = page.locator('.m.user').last()
  check(tF.includes('Antworten auf Rückfragen:') && tF.includes('→ Stark') && tF.includes('→ Nur bei Bossen') && !tF.includes('annahmen=ja'), `„Los“: Claude bekommt Auftrag + Antworten (${tF.slice(0, 160)})`)
  check(await page.locator('.m.fragen').count() === 0 && (await uF.textContent()).startsWith('Mach die Gegner stärker') && await uF.locator('.antworten li').count() === 2 && /Nur bei Bossen/.test(await uF.locator('.antworten').textContent()), 'Verlauf zeigt Auftrag + kurze Übersicht der Antworten, Karte ist weg')
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const nS = await doneCount(); await page.fill('#chatIn', 'Ohne Fragen bitte'); await page.click('#chatSend')
  await page.waitForSelector('.m.fragen .fr-los', { timeout: 15000 }); await page.click('.m.fragen .fr-fuss .fr-skip')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, nS, { timeout: 15000 })
  const tS = (await page.locator('.m.claude').last().textContent()) || ''
  check(/^Echo: Ohne Fragen bitte[\s\S]* \| resume=[\s\S]*annahmen=ja$/.test(tS) && await page.locator('.m.user').last().locator('.antworten').count() === 0, `„Überspringen“: Auftrag ohne Antworten, Claude nennt Annahmen (${tS.slice(0, 60)})`)
  const tK = await runJob('KAPUTT Rückfragen')
  check(/^Echo: KAPUTT Rückfragen[\s\S]* \| resume=/.test(tK) && await page.locator('.m.fragen').count() === 0, 'Unbrauchbare Rückfragen: Auftrag läuft direkt weiter')
  await page.selectOption('#chatFragen', '0')
  // Ampel rot → sanfte Rückfrage vor Gründlich/Meisterwerk (kein Sperren)
  await runJob('LIMITROT')
  await page.waitForSelector('#chatAmpel[data-level=rot]', { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'title') === '5 Std: 91 % · Woche: 65 %', `Ampel rot (${await page.getAttribute('#chatAmpel', 'title')})`)
  dialogs.length = 0
  await runJob('LIMITROT Normal ohne Rückfrage')
  check(dialogs.length === 0, 'Normal: keine Rückfrage bei roter Ampel')
  await page.click('#chatModes [data-mode=gruendlich]'); await page.waitForSelector('#chatModes [data-mode=gruendlich][aria-checked=true]')
  const t6 = await runJob('LIMITROT Gründlich trotz Limit')
  check(dialogs.some(d => /fast aufgebraucht/.test(d)) && t6.includes('effort=high'), `Gründlich bei roter Ampel: Rückfrage, dann gesendet (${dialogs.join(' | ').replace(/\s+/g, ' ').slice(0, 90)})`)
  // Übliche flache Meldungen: Limit erreicht → rot, wieder frei → Wert weg, abgelaufenes Fenster zählt nicht
  await runJob('LIMITSTOP')
  await page.waitForFunction(() => document.getElementById('chatAmpel').title.startsWith('5 Std: 100 %'), null, { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'data-level') === 'rot' && await page.textContent('#chatAmpel') === '100 %', `Limit erreicht (ohne Prozentwert): Ampel rot, zeigt 100 % (${await page.getAttribute('#chatAmpel', 'title')})`)
  check(await page.isHidden('#ampelInfo'), 'Ampel-Erklärung erst nach Tippen')
  await page.click('#chatAmpel')
  check(await page.isVisible('#ampelInfo') && /fast aufgebraucht: 5 Std: 100 % · Woche: 65 %/.test(await page.textContent('#ampelInfo')) && await page.getAttribute('#chatAmpel', 'aria-expanded') === 'true', `Tippen auf die Ampel erklärt sie (${await page.textContent('#ampelInfo')})`)
  await page.click('#chatAmpel')
  await runJob('LIMITFREI')
  await page.waitForFunction(() => document.getElementById('chatAmpel').title === 'Woche: 65 %', null, { timeout: 5000 }).catch(() => { })
  check(await page.getAttribute('#chatAmpel', 'title') === 'Woche: 65 %' && await page.getAttribute('#chatAmpel', 'data-level') === 'gelb', `5-Std-Fenster wieder frei: Wert weg (${await page.getAttribute('#chatAmpel', 'title')})`)
  await runJob('LIMITALT')
  await page.waitForSelector('#chatAmpel', { state: 'hidden', timeout: 5000 }).catch(() => { })
  check(await page.isHidden('#chatAmpel'), 'Abgelaufenes Fenster zählt nicht, Ampel aus')
  await page.click('#chatModes [data-mode=meisterwerk]'); await page.waitForSelector('#chatModes [data-mode=meisterwerk][aria-checked=true]')
  check(await page.$$eval('#chatModes .mode', bs => bs.every(b => b.scrollWidth <= b.clientWidth + 1)), 'Modus-Namen passen ganz in die Knöpfe')
  await page.screenshot({ path: 'dist/shot-chat-modi.png' })
  // Live-Anzeige während Claude schreibt
  await page.fill('#chatIn', 'LANGSAM bitte'); await page.click('#chatSend')
  await page.waitForSelector('#live:not([hidden])')
  await page.waitForFunction(() => /schreibt \S*__probe__\.txt/.test(document.getElementById('liveLabel').textContent), null, { timeout: 5000 }).catch(() => { })
  const label = await page.textContent('#liveLabel'), sub = await page.textContent('#liveSub'), task = await page.textContent('#liveTask')
  check(/schreibt \S*__probe__\.txt/i.test(label), `Live: welche Datei (${label})`)
  check(/KB geschrieben/.test(sub), `Live: wie viel schon geschrieben (${sub})`)
  check(task.includes('Baut die Testaufgabe'), `Live: Aufgabe (${task})`)
  const bg = await page.textContent('#liveBg')
  check(/Workflow: Baut 2 Varianten · 2 Agenten/.test(bg) && bg.includes('Skripte/B.cs'), `Live: Workflow mit Agenten (${bg})`)
  check(await page.evaluate(() => document.getElementById('chatBtn').classList.contains('busy')), 'Chat-Knopf zeigt Arbeit')
  await page.screenshot({ path: 'dist/shot-chat-live.png' })
  check((await page.locator('.m.user .badge').last().textContent()) === 'Meisterwerk' && await page.getAttribute('#chatModes [data-mode=normal]', 'aria-checked') === 'true' && /Meisterwerk läuft/.test(await page.textContent('#powerHint')), 'Während Meisterwerk läuft: Auswahl zeigt schon Normal')
  await page.click('#chatStop')
  await page.waitForSelector('.m.done:has-text("Gestoppt")', { timeout: 10000 }).catch(async e => { console.log('DBG', await page.evaluate(() => [...document.querySelectorAll('.m')].map(m => m.className + ':' + m.textContent.slice(0, 80)).join('\n'))); throw e })
  check(await page.waitForSelector('#live', { state: 'hidden', timeout: 5000 }).then(() => true, () => false), 'Stopp beendet Claude, Live-Anzeige weg')
  // Rückgängig: Datei, die Claude angelegt hat, verschwindet wieder
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const doneBefore0 = await doneCount()
  await page.fill('#chatIn', 'DATEI anlegen'); await page.click('#chatSend')
  await page.waitForFunction(n => document.querySelectorAll('.m.done').length > n, doneBefore0, { timeout: 15000 })
  check(PROBE.every(f => existsSync(f)), 'Claude-Dateien angelegt')
  check(/2 Dateien geändert/.test(await page.locator('.m.done').last().textContent()), 'Abschluss-Karte zählt echte Änderungen (Vorher/Nachher)')
  await page.evaluate(() => { window.__gleich = 1 })
  await page.locator('.m.done').last().locator('button:has-text("Rückgängig")').click()
  await page.waitForSelector('.m.info:has-text("Zurückgesetzt")', { timeout: 15000 })
  check(!PROBE.some(f => existsSync(f)), 'Rückgängig entfernt die Dateien wieder (auch mit Umlaut)')
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  const infos0 = await page.locator('.m.info').count() // Auftrags-Zeilen („Auftrag · …“) sind auch .m.info
  await page.locator('.m.info button:has-text("Doch wiederherstellen")').last().click()
  await page.waitForFunction(n => document.querySelectorAll('.m.info').length > n, infos0, { timeout: 15000 })
  check(PROBE.every(f => existsSync(f)) && await page.evaluate(() => window.__gleich === 1), 'Doch wiederherstellen holt sie zurück, ohne die Seite neu zu laden')
  weg()
  // Fehler: nicht angemeldet
  await page.waitForFunction(() => document.getElementById('chatSend')?.disabled === false)
  await page.fill('#chatIn', 'FEHLER'); await page.click('#chatSend')
  await page.waitForSelector('.m.error:has-text("nicht angemeldet")', { timeout: 10000 }).catch(() => { }) // ältere Fehlerkarten (Nachprüfung) stehen schon im Verlauf
  check((await page.locator('.m.error').last().textContent()).includes('nicht angemeldet'), 'Login-Fehler verständlich')
  // Gespräch bleibt nach dem Neuladen, der vom Hub gemerkte Entwurf kommt zurück ins Feld
  await page.evaluate(() => sessionStorage.setItem('spielwerk-draft', 'Entwurf bleibt')); await page.reload()
  await page.waitForFunction(() => document.querySelectorAll('.m.claude').length >= 2, null, { timeout: 60000 })
  check(await page.inputValue('#chatIn') === 'Entwurf bleibt', 'Gespräch und Entwurf überstehen Neuladen')
  await page.evaluate(() => document.getElementById('chatLog').scrollTop = 0)
  await page.screenshot({ path: 'dist/shot-chat.png' })
  for (const scheme of ['dark']) { await page.emulateMedia({ colorScheme: scheme }); await page.screenshot({ path: `dist/shot-chat-${scheme}.png` }) }
  const mob = await browser.newPage({ viewport: { width: 390, height: 800 }, isMobile: true, hasTouch: true })
  await mob.goto(`http://localhost:${PORT}/`); await mob.waitForSelector('#swHome[open]'); await mob.click('#swHome .play'); await mob.waitForSelector('#chatBtn')
  await mob.waitForFunction(() => document.querySelector('#chatModes [aria-checked=true]'), null, {timeout: 90000})
  await mob.click('#chatBtn')
  check(await mob.waitForFunction(() => document.getElementById('chat').getBoundingClientRect().left < 50, null, { timeout: 5000 }).then(() => true, () => false), 'Handy: Chat klappt auf')
  await mob.waitForTimeout(300)
  check(await mob.$$eval('#chatModes .mode', bs => bs.length === 4 && bs.every(b => { const r = b.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.height >= 36 && b.scrollWidth <= b.clientWidth + 1 })), 'Handy: alle vier Modi passen, nichts abgeschnitten')
  check(await mob.evaluate(() => { const c = document.getElementById('chat').getBoundingClientRect(), t = document.querySelector('.top').getBoundingClientRect(); return Math.abs(c.top - t.bottom) <= 1 && Math.abs(c.right - innerWidth) <= 1 && Math.abs(c.bottom - innerHeight) <= 1 }), 'Handy: Chat sitzt bündig unter der Kopfzeile')
  await mob.screenshot({ path: 'dist/shot-chat-phone.png' })
  await mob.click('#panelBtn')
  check(await mob.evaluate(() => document.getElementById('side').classList.contains('open') && !document.getElementById('chat').classList.contains('open')) && await mob.isVisible('#side #areas'), 'Handy: Werkstatt auf, Chat zu (nur eine Schublade), Bereiche oben')
  await mob.waitForTimeout(300); await mob.screenshot({ path: 'dist/shot-bereiche-handy.png' })
  check(await mob.$$eval('.top button, .top .gtitle', l => l.filter(e => e.offsetParent).every(e => { const r = e.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.height <= 44 })), 'Handy: Kopfzeile passt in eine Reihe')
  check(errors.length === 0, 'keine Seitenfehler ' + errors.join(' | ').slice(0, 300))
  // ---------- Modus merken über Dienst-Neustart ----------
  // a) Neuer Zustands-Ordner (keine settings.json): Browser bringt den zuletzt gewählten Modus mit
  // b) Alte settings.json ohne „mode“: Wahl bleibt erhalten und wird dem passenden Modus zugeordnet
  for (const [port, pre, ls, want, name] of [[PORT + 1, null, 'gruendlich', 'gruendlich', 'Neuer Ordner: Modus aus dem Browser übernommen'], [PORT + 2, { model: 'opus', effort: 'high', ultracode: false }, 'schnell', 'gruendlich', 'Alte Einstellung ohne Modus: Gründlich erkannt, nicht überschrieben']]) {
    const st2 = `${STATE}-${port}`; rmSync(st2, { recursive: true, force: true })
    if (pre) { require('node:fs').mkdirSync(st2, { recursive: true }); writeFileSync(`${st2}/settings.json`, JSON.stringify(pre)) }
    const s2 = spawn(process.execPath, ['tools/hub-server.mjs'], { env: { ...ENV, SPIELWERK_PORT: port, SPIELWERK_STATE: st2, SPIELWERK_LAEUFE: st2 + '/laeufe', SPIELWERK_SKIP_BUILD: '1' }, stdio: ['ignore', 'pipe', 'inherit'] })
    try {
      for (let i = 0; i < 120; i++) { try { if ((await fetch(`http://127.0.0.1:${port}/api/ping`)).ok) break } catch { } await sleep(250) }
      const p2 = await browser.newPage({ viewport: { width: 1440, height: 860 } })
      await p2.addInitScript(m => { try { if (!sessionStorage.getItem('x')) { localStorage.setItem('spielwerk-modus', m); sessionStorage.setItem('x', 1) } } catch { } }, ls)
      await p2.goto(`http://localhost:${port}/`); await p2.waitForSelector('#chatModes .mode')
      const ok = await p2.waitForSelector(`#chatModes [data-mode=${want}][aria-checked=true]`, { timeout: 20000 }).then(() => true, () => false)
      const on = await p2.evaluate(() => document.querySelector('#chatModes [aria-checked=true]')?.dataset.mode || document.getElementById('powerHint').textContent)
      check(ok, `${name} (${on})`)
      if (pre) check(JSON.parse(readFileSync(`${st2}/settings.json`, 'utf8')).effort === 'high', 'Alte Einstellung bleibt in der Datei')
      await p2.close()
    } finally { s2.kill(); await sleep(200); rmSync(st2, { recursive: true, force: true }) }
  }
  await browser.close()
} catch (e) { check(false, 'Ausnahme: ' + e.message) }
srv.kill()
weg()
rmSync(STATE, { recursive: true, force: true })
console.log(fail ? `${fail} FEHLER` : 'DIENST GRÜN'); process.exit(fail ? 1 : 0)
