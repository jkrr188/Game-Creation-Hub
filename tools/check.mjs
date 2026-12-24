// Selbsttest-Runner: npm run check (alles, vor dem Veröffentlichen) · npm run check:schnell (nur was die Änderungen betrifft)
//   node tools/check.mjs [--schnell [--seit REF]] [--nur hub,moto] [--stopp] [--browser 2] [--liste] [--trocken = nur Auswahl zeigen]
// Node-Tests laufen parallel (3 gleichzeitig), Browser-Tests nacheinander (--browser 2: zwei gleichzeitig; SwiftShader
// rechnet auf der CPU, ein Hub-Teil braucht bis ~7,5 GB Grafik-Speicher) – sie starten sofort, neben den Node-Tests.
// teile: n = Test läuft in n Teilen (Umgebung HUB_TEIL=1…n); allein: [k] = Teil k läuft ohne anderen Browser-Test daneben.
// Ausgabe je Test als ein Block.
import { spawn, execFileSync } from 'node:child_process'
import { basename } from 'node:path'

// ---------- Die Testliste (EINE Stelle). art: 'node' = ohne Browser, 'browser' = Chromium/Electron ----------
export const TESTS = [
  { file: 'tests/kit-kern.mjs', art: 'node' },
  { file: 'tests/taktik.mjs', art: 'node' },
  { file: 'tests/stand-holen.mjs', art: 'node' },
  { file: 'tests/bot-kern.mjs', art: 'node' },
  { file: 'tests/viertel.mjs', art: 'node' },
  { file: 'tests/unity.mjs', art: 'node' },
  { file: 'tests/unity-dienst.mjs', art: 'node' },
  { file: 'tests/repertoire.mjs', art: 'node' },
  { file: 'tests/musik.mjs', art: 'node' },
  { file: 'tests/alpine.mjs', art: 'node' },
  { file: 'tests/quality.mjs', art: 'node' },
  { file: 'tests/rally.mjs', art: 'node' },
  { file: 'tests/trail.mjs', art: 'node' },
  { file: 'tests/mx-flow.mjs', art: 'node' },
  { file: 'tests/forge.mjs', art: 'node' },
  { file: 'tests/rueckfragen.mjs', art: 'node' },
  { file: 'tests/auftrag.mjs', art: 'node' },
  { file: 'tests/pipeline.mjs', art: 'node' },
  { file: 'tests/packs.mjs', art: 'node' },
  { file: 'tests/worlds.mjs', art: 'node' },
  { file: 'tests/studio.mjs', art: 'node' },
  { file: 'tests/docs.mjs', art: 'node' },
  { file: 'tests/activity.mjs', art: 'node' },
  { file: 'tests/checkliste.mjs', art: 'node' },
  { file: 'tests/messlatte.mjs', art: 'node' },
  { file: 'tests/pruef-ausfall.mjs', art: 'browser' }, // startet keinen Browser, nimmt aber dasselbe Prüf-Lock wie spielpruefung
  // Browser: lange zuerst (so enden die gleichzeitigen Reihen etwa zusammen)
  { file: 'tests/e2e/hub.mjs', art: 'browser', teile: 2, allein: [2] }, // Teil 2 = Art-Styles × Stufen aller Spiele
  { file: 'tests/e2e/moto.mjs', art: 'browser' },
  { file: 'tests/e2e/bau.mjs', art: 'browser' },
  { file: 'tests/e2e/haeuserkampf.mjs', art: 'browser' },
  { file: 'tests/server.mjs', art: 'browser' },
  { file: 'tests/e2e/huepf.mjs', art: 'browser' },
  { file: 'tests/app.mjs', art: 'browser' },
  { file: 'tests/e2e/unity-hub.mjs', art: 'browser' },
  { file: 'tests/e2e/foot.mjs', art: 'browser' },
  { file: 'tests/spielpruefung.mjs', art: 'browser' },
  { file: 'tests/e2e/probespiel-alle.mjs', art: 'browser' },
]
const nameOf = t => basename(t.file, '.mjs')
const BY_NAME = Object.fromEntries(TESTS.map(t => [nameOf(t), t]))

// ---------- Schnell-Modus: geänderte Datei → betroffene Tests (alle passenden Regeln zählen; keine Regel = alles) ----------
const KIT_GEMEINSAM = ['hub', 'moto', 'foot', 'haeuserkampf', 'huepf'] // gemeinsame Kit-Teile (Stile, Nachbearbeitung, Stufen …) wirken in jedem Spiel
const SPIEL_TESTS = { 'schrott-derby': ['hub'], 'dreckflug-mx': ['moto', 'hub', 'mx-flow'], haeuserkampf: ['haeuserkampf', 'hub', 'viertel', 'unity'], nachtflut: ['hub'], strassenrausch: ['hub', 'haeuserkampf'], sternensprung: ['huepf', 'hub'], rallye: ['rally', 'trail'], downhill: ['trail'] }
export const MAP = [
  [/^(package(-lock)?\.json|tools\/check\.mjs|tests\/fixtures\/)/, '*', 'betrifft alle Tests'],
  [/^(docs\/|CLAUDE\.md$|README\.md$|LOKAL-STARTEN\.md$|CREDITS\.md$)/, ['docs'], 'Doku'],
  [/^(start-spielwerk|tools\/stand-holen)\.sh$/, ['stand-holen'], 'Update beim Start'],
  [/^(\.gitignore|LICENSE|artifact\.json)$/, [], 'ohne Test'],
  [/^tests\/app-smoke\.mjs$/, ['app'], 'App-Start-Test'],
  [/^tests\/(e2e\/)?([\w-]+)\.mjs$/, m => BY_NAME[m[2]] ? [m[2]] : [], 'Test selbst geändert'],
  [/^(app\/|start-spielwerk\.sh$|tools\/(desktop-entry|install-ubuntu)\.sh$)/, ['app'], 'Spielwerk-App / Start'],
  [/^tools\/hub-server\.mjs$/, ['server', 'hub', 'app', 'rueckfragen', 'docs', 'auftrag'], 'lokaler Dienst'],
  [/^tools\/(build|game-packs)\.mjs$/, ['packs', 'hub', 'moto', 'huepf', 'haeuserkampf', 'server', 'app'], 'Bau von dist/hub'],
  [/^(unity|tools\/unity)\//, ['unity'], 'Unity-Projekt und Export'],
  [/^tools\/unity\/(repertoire|vorlage|vorlagen)|^tools\/unity\/(hub|editor|projekt)\.mjs$|^unity\/GameCreationHub\/Assets\/(Basis\/(Repertoire|Hub|Modelle)|Spiele)\/|^CREDITS\.md$|^docs\/(unity-api|bilder\/repertoire)/, ['repertoire'], 'Unity-Repertoire'],
  [/^tools\/unity\/(projekt|editor|dienst|hub|cc0)\.mjs$|^tools\/unity\/(vorlage|vorlagen)\/|^tools\/(hub-server|claude-env|vorlagen|checkliste|pipeline)\.mjs$/, ['unity-dienst'], 'Unity-Spiele im Hub'],
  [/^src\/hub\/(unity|main|home|studio|chat)\.js$/, ['unity-hub'], 'Unity-Spiele in der Oberfläche'],
  [/^tools\/studio\.mjs$/, ['studio', 'hub', 'server'], 'Studio/Projektliste'],
  [/^tools\/forge\.mjs$/, ['forge'], 'Forge'],
  [/^tools\/rueckfragen\.mjs$/, ['rueckfragen', 'server', 'auftrag'], 'Rückfragen'],
  [/^tools\/checkliste\.mjs$/, ['checkliste', 'server'], 'Fertig-Checkliste'],
  [/^tools\/(auftrag|vorlagen)\.mjs$|^tools\/vorlagen\//, ['auftrag', 'server'], 'Auftragsarten und Prompt-Vorlagen'],
  [/^tools\/pipeline\.mjs$/, ['pipeline', 'server'], 'Pipeline (Lauf, Phasen, Plan)'],
  [/^tools\/claude-activity\.mjs$/, ['activity', 'server'], 'Claude-Aktivität'],
  [/^tools\/(quality|static-lod)\.(mjs|py)$/, ['quality', 'alpine'], 'Qualitäts-Werkzeug'],
  [/^tools\/inventory\.mjs$/, ['packs'], 'Inventar'],
  [/^tools\/asset-search\.mjs$/, ['server'], 'Asset-Suche'],
  [/^tools\/spielwerk\.svg$/, ['app'], 'App-Symbol'],
  [/^src\/hub\//, ['hub', 'app', 'server', 'docs', 'studio', 'trail', 'worlds', 'packs', 'rueckfragen'], 'Hub-Oberfläche'],
  [/^src\/hub\/main\.js$/, ['moto', 'foot', 'haeuserkampf', 'huepf'], 'Hub-Hauptschleife (alle Spiele im Hub)'],
  [/^src\/kit\/foot\//, ['foot', 'haeuserkampf', 'viertel', 'unity'], 'Ego-Shooter-Kit'],
  [/^src\/kit\/foot\/(bot|ki|taktik)/, ['bot-kern', 'taktik'], 'Bot/KI'],
  [/^src\/kit\/bau\//, ['bau', 'haeuserkampf', 'viertel', 'unity'], 'Bau-Kit'],
  [/^src\/kit\/huepf\//, ['huepf', 'probespiel-alle'], 'Hüpfspiel-Kit'],
  [/^src\/kit\/(moto\/|moto\.js$)/, ['moto', 'mx-flow', 'hub', 'probespiel-alle'], 'Motocross-Kit'],
  [/^src\/kit\/(rally\/|trail(-math)?\.js$)/, ['rally', 'trail', 'probespiel-alle'], 'Rallye/Downhill-Kit'],
  [/^src\/kit\/(alpine|frame-budget)\.js$/, ['alpine'], 'Alpine'],
  [/^src\/kit\/mesh-budget\.js$/, ['quality'], 'Mesh-Budget'],
  [/^src\/kit\/(probebot|menue[\w-]*|speicher|mission|musik)\.js$/, ['kit-kern', 'bot-kern', 'musik', 'haeuserkampf', 'foot'], 'Kampagnen-Bausteine'],
  [/^src\/kit\/fahrer(\/|\.js$)/, ['bot-kern', 'probespiel-alle'], 'Probespiel-Fahrer'],
  [/^src\/kit\/wegenetz\.js$/, ['kit-kern', 'taktik', 'foot', 'haeuserkampf'], 'Wegenetz (Navigation zu Fuß)'],
  [/^tools\/probespiel\.mjs$/, ['haeuserkampf'], 'Probespiel'],
  [/^tools\/messlatte/, ['messlatte'], 'Messlatte'],
  [/^tools\/(spielpruefung|probespiel(-kern)?|pruef-seite)\.mjs$/, ['spielpruefung', 'pruef-ausfall', 'server'], 'Spielprüfung im Dienst'],
  [/^tools\/pruef-electron\.cjs$/, ['spielpruefung', 'pruef-ausfall', 'server'], 'Electron-Prüftreiber'],
  [/^app\/(start|policy)\.cjs$/, ['spielpruefung', 'pruef-ausfall'], 'App-Regeln im Electron-Prüftreiber'],
  [/^src\/kit\/[\w-]+\.js$/, KIT_GEMEINSAM, 'gemeinsames Kit'],
  [/^src\/kit\/styles\.js$/, ['docs'], 'Stil-Liste in der Doku'],
  [/^src\/vendor\//, KIT_GEMEINSAM, 'gebündelter Fremdcode'],
  [/^assets\/library\//, ['docs', 'hub'], 'Textur-Bibliothek'],
  [/^games\/([\w-]+)\//, m => [...(SPIEL_TESTS[m[1]] || (m[1] === '_vorlage' ? [] : ['hub'])), 'docs', 'studio'], 'Spiel'],
]
export function pick(files) {
  const want = new Map() // name → Gründe
  for (const f of files) {
    let hit = false
    for (const [re, tests, why] of MAP) {
      const m = f.match(re); if (!m) continue
      hit = true
      if (tests === '*') return { all: true, why: `${f} (${why})` }
      const list = typeof tests === 'function' ? tests(m) : tests
      for (const n of list) { if (!want.has(n)) want.set(n, []); want.get(n).push(`${f} (${why})`) }
    }
    if (!hit) return { all: true, why: `${f}: kein Eintrag in der Zuordnung → alles` }
  }
  return { all: false, want }
}
const git = (...a) => { try { return execFileSync('git', a, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim() } catch { return null } }
// Basis: --seit REF, sonst nur die nicht eingecheckten Änderungen (das, woran gerade gearbeitet wird), sonst seit dem
// letzten Push (@{upstream}), sonst der letzte Commit. Nicht gegen main: ein Arbeitszweig weicht dort um Hunderte Dateien ab
// (package-lock.json …) und würde immer alles wählen. Vor dem Veröffentlichen läuft ohnehin npm run check (alles).
function changedFiles(seit) {
  const files = new Set(), add = out => { for (const f of (out || '').split('\n')) if (f) files.add(f) }
  const local = () => { add(git('diff', '--name-only', 'HEAD')); add(git('ls-files', '--others', '--exclude-standard')) }
  if (seit) { const b = git('merge-base', 'HEAD', seit); if (!b) { console.log(`Unbekannte Basis: ${seit}`); process.exit(2) } add(git('diff', '--name-only', b)); local(); return { files: [...files], from: seit } }
  local()
  if (files.size) return { files: [...files], from: 'HEAD (nur nicht eingecheckte Änderungen)' }
  const up = git('merge-base', 'HEAD', '@{upstream}')
  if (up && up !== git('rev-parse', 'HEAD')) { add(git('diff', '--name-only', up)); return { files: [...files], from: '@{upstream}' } }
  add(git('diff', '--name-only', 'HEAD~1')); return { files: [...files], from: 'HEAD~1' }
}

// ---------- Argumente ----------
const args = process.argv.slice(2), has = k => args.includes(k), val = k => { const i = args.indexOf(k); return i >= 0 ? args[i + 1] : null }
const STOPP = has('--stopp'), NODE_POOL = 3, BROWSER_POOL = Math.max(1, +(val('--browser') || process.env.CHECK_BROWSER || 1))
if (has('--liste')) { for (const t of TESTS) console.log(t.art.padEnd(8), nameOf(t).padEnd(14), t.file); process.exit(0) }
let chosen = TESTS
if (val('--nur')) {
  const names = val('--nur').split(',').map(s => s.trim()).filter(Boolean), unknown = names.filter(n => !BY_NAME[n])
  if (unknown.length) { console.log(`Unbekannt: ${unknown.join(', ')} – es gibt: ${TESTS.map(nameOf).join(', ')}`); process.exit(2) }
  chosen = TESTS.filter(t => names.includes(nameOf(t)))
  console.log(`Nur: ${chosen.map(nameOf).join(', ')}`)
} else if (has('--schnell')) {
  const { files, from } = changedFiles(val('--seit'))
  console.log(`Schnell-Modus: ${files.length} geänderte Datei(en) seit ${from}`)
  if (!files.length) { console.log('Nichts geändert → nichts zu prüfen. Alles prüfen: npm run check'); process.exit(0) }
  const p = pick(files)
  if (p.all) console.log(`Alle Tests: ${p.why}`)
  else {
    chosen = TESTS.filter(t => p.want.has(nameOf(t)))
    for (const t of chosen) { const w = p.want.get(nameOf(t)); console.log(`  ${nameOf(t).padEnd(13)} ← ${w.slice(0, 3).join(', ')}${w.length > 3 ? ` (+${w.length - 3})` : ''}`) }
    if (!chosen.length) { console.log('Keine Tests betroffen. Alles prüfen: npm run check'); process.exit(0) }
    console.log(`Nicht nötig: ${TESTS.filter(t => !p.want.has(nameOf(t))).map(nameOf).join(', ') || '–'}`)
  }
}

if (has('--trocken')) { console.log(`Trocken: würde ${chosen.map(nameOf).join(', ')} laufen lassen`); process.exit(0) }

// ---------- Laufen lassen ----------
const T0 = Date.now(), sec = ms => (ms / 1000).toFixed(1)
const results = [], running = new Set()
let stopped = false
function runOne(cmd, argv, name, art, env = {}) {
  return new Promise(done => {
    const t0 = Date.now(), chunks = []
    const c = spawn(cmd, argv, { stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, CHECK_RUNNER: '1', ...env } })
    running.add(c)
    c.stdout.on('data', d => chunks.push(d)); c.stderr.on('data', d => chunks.push(d))
    c.on('close', (code, sig) => {
      running.delete(c)
      const out = Buffer.concat(chunks).toString('utf8'), ok = code === 0 && !stopped
      const r = { name, art, ok, code: code ?? sig, s: (Date.now() - t0) / 1000, start: (t0 - T0) / 1000, out }
      results.push(r); report(r); done(r)
    })
  })
}
function report(r) {
  if (stopped && !r.ok && r.code !== 0 && r.code !== 1) { console.log(`■ ${r.name}: abgebrochen (--stopp)`); return }
  const lines = r.out.split('\n').filter(l => l.trim())
  if (r.ok) console.log(`✔ ${r.name} (${sec(r.s * 1000)} s) · ${lines.at(-1) || '(keine Ausgabe)'}`)
  else console.log(`\n✘ ${r.name} (${sec(r.s * 1000)} s, Exit ${r.code}) ─────────────\n${lines.join('\n')}\n✘ Ende ${r.name} ─────────────\n`)
  if (!r.ok && STOPP && !stopped) { stopped = true; for (const c of running) c.kill('SIGTERM') }
}
async function pool(list, size) {
  const q = [...list]
  await Promise.all(Array.from({ length: Math.min(size, q.length) }, async () => { while (q.length && !stopped) { const j = q.shift(); await runOne(process.execPath, [j.file], j.name, j.art, j.env) } }))
}
// Aufträge: ein Test mit teile: n wird zu n Aufträgen „name:1“ … „name:n“
const JOBS = chosen.flatMap(t => t.teile ? Array.from({ length: t.teile }, (_, k) => ({ ...t, name: `${nameOf(t)}:${k + 1}`, env: { HUB_TEIL: String(k + 1) }, allein: t.allein?.includes(k + 1) })) : [{ ...t, name: nameOf(t), env: {}, allein: !!t.allein }])
const nodeT = JOBS.filter(t => t.art === 'node'), browserT = JOBS.filter(t => t.art === 'browser')
console.log(`${chosen.length} Tests: ${nodeT.length} ohne Browser (${NODE_POOL} parallel), ${browserT.length} Browser-Aufträge (${BROWSER_POOL} gleichzeitig)\n`)
// Browser-Tests prüfen dist/hub: vorher einmal frisch bauen (dauert ~1 s), damit sie den aktuellen Code testen
const browserRun = (async () => {
  if (!browserT.length) return
  const b = await runOne(process.execPath, ['tools/build.mjs'], 'build', 'node')
  if (!b.ok) { for (const j of browserT) results.push({ name: j.name, art: j.art, ok: false, code: 'kein Bau', s: 0, start: 0, out: '' }); return }
  await pool(browserT.filter(j => !j.allein), BROWSER_POOL) // erst die leichten (bis zu BROWSER_POOL gleichzeitig) …
  await pool(browserT.filter(j => j.allein), 1) // … dann die schweren allein
})()
await Promise.all([pool(nodeT, NODE_POOL), browserRun])

// ---------- Zusammenfassung ----------
const total = (Date.now() - T0) / 1000
const order = ['build', ...JOBS.map(j => j.name)], rows = order.map(n => results.find(r => r.name === n)).filter(Boolean)
const notRun = JOBS.filter(j => !results.some(r => r.name === j.name)).map(j => j.name)
console.log('\nTest            Art       Start     Dauer  Ergebnis')
for (const r of rows) console.log(`${r.name.padEnd(15)} ${r.art.padEnd(8)} ${r.start.toFixed(0).padStart(5)} s ${r.s.toFixed(1).padStart(7)} s  ${r.ok ? 'grün' : 'ROT' + (r.code === 'kein Bau' ? ' (Bau kaputt)' : '')}`)
for (const n of notRun) console.log(`${n.padEnd(15)} –        nicht gestartet (--stopp)`)
const bad = rows.filter(r => !r.ok).map(r => r.name)
console.log(`Gesamt ${Math.floor(total / 60)} min ${Math.round(total % 60)} s`)
if (bad.length || notRun.length) { console.log(`\nROT: ${bad.join(', ') || '–'}${notRun.length ? ` · nicht gestartet: ${notRun.join(', ')}` : ''}`); process.exit(1) }
console.log('\nALLES GRÜN')
