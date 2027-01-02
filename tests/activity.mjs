// Einheitstest: Auswertung der Claude-Live-Ereignisse.
import { createSchrittzeiten } from '../tools/schrittzeiten.mjs'
import { createTracker } from '../tools/claude-activity.mjs'
let fail = 0, t = 1000
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const tr = createTracker('/repo', () => t)
const se = event => tr.feed({ type: 'stream_event', event })
tr.feed({ type: 'system', subtype: 'status', status: 'requesting' }); check(tr.state().phase === 'wartet', 'wartet auf Claude')
t += 5000; se({ type: 'content_block_start', content_block: { type: 'thinking' } }); check(tr.state().phase === 'denkt' && tr.state().since === 6000, 'denkt, Zeit ab Phasenbeginn')
tr.feed({ type: 'system', subtype: 'thinking_tokens', estimated_tokens: 900 }); check(tr.state().think === 900 && tr.state().since === 6000, 'Denk-Tokens, Phase läuft weiter')
se({ type: 'content_block_start', content_block: { type: 'tool_use', name: 'Write' } })
se({ type: 'content_block_delta', delta: { type: 'input_json_delta', partial_json: '{"file_path": "/repo/games/a/game.js", "content": "' } })
se({ type: 'content_block_delta', delta: { type: 'input_json_delta', partial_json: 'x'.repeat(5000) } })
check(tr.state().label === 'schreibt games/a/game.js' && tr.state().bytes > 5000, `Datei + Größe live (${tr.state().label})`)
const r = tr.feed({ type: 'assistant', message: { content: [{ type: 'tool_use', id: 't1', name: 'Write', input: { file_path: '/repo/games/a/game.js', content: '' } }] } })
check(r.msgs[0].role === 'tool' && r.msgs[0].text.includes('games/a/game.js') && tr.files().length === 0, 'Schritt da, Datei erst nach Ergebnis')
tr.feed({ type: 'assistant', message: { content: [{ type: 'tool_use', id: 't2', name: 'Edit', input: { file_path: '/repo/tools/x.js' } }] } })
tr.feed({ type: 'user', message: { content: [{ type: 'tool_result', tool_use_id: 't1', content: 'ok' }, { type: 'tool_result', tool_use_id: 't2', is_error: true, content: 'denied' }] } })
check(tr.files().join() === 'games/a/game.js', `nur erfolgreiche Änderungen zählen (${tr.files()})`)
// paralleler Aufruf: Ergebnis von Werkzeug 1 kommt, während Werkzeug 2 noch geschrieben wird
se({ type: 'content_block_start', content_block: { type: 'tool_use', name: 'Write' } })
se({ type: 'content_block_delta', delta: { type: 'input_json_delta', partial_json: '{"file_path": "/repo/games/b.js", "content": "' + 'y'.repeat(900) } })
tr.feed({ type: 'user', message: { content: [{ type: 'tool_result', tool_use_id: 't9', content: 'ok' }] } })
se({ type: 'content_block_delta', delta: { type: 'input_json_delta', partial_json: 'y' } })
check(tr.state().phase === 'werkzeug' && tr.state().label === 'schreibt games/b.js', `paralleles Werkzeug bleibt sichtbar (${tr.state().phase} ${tr.state().label})`)
tr.feed({ type: 'assistant', message: { content: [{ type: 'tool_use', id: 't3', name: 'Write', input: { file_path: '/repo/games/b.js' } }] } })
// Hilfs-Agent: sein Text ist keine Chat-Antwort
const sub = tr.feed({ type: 'assistant', parent_tool_use_id: 'tx', message: { content: [{ type: 'text', text: 'internal report' }, { type: 'tool_use', id: 's1', name: 'Read', input: { file_path: '/repo/src/a.js' } }] } })
check(sub.msgs.length === 1 && sub.msgs[0].role === 'tool' && sub.msgs[0].text.includes('↳'), 'Hilfs-Agent: nur Schritte, kein Chat-Text')
se({ type: 'content_block_start', content_block: { type: 'text' } })
const l = se({ type: 'content_block_delta', delta: { type: 'text_delta', text: 'Hal' } }); check(l.live === 'Hal', 'Live-Text')
const fin = tr.feed({ type: 'assistant', message: { content: [{ type: 'text', text: 'Hallo' }] } }); check(fin.msgs[0].text === 'Hallo' && fin.live === '', 'Antwort ersetzt Live-Text')
tr.feed({ type: 'rate_limit_event', rate_limit_info: { status: 'rejected', resetsAt: 1800000000 } }); check(tr.state().limit?.resetsAt === 1800000000000, 'Limit erkannt')
tr.feed({ type: 'rate_limit_event', rate_limit_info: { status: 'allowed' } }); check(tr.state().limit === null, 'Limit wieder frei')
tr.feed({ type: 'rate_limit_event', rate_limit_info: { status: 'allowed_warning' } }); check(tr.state().limit?.status === 'allowed_warning', 'Warnung erkannt')
const d = tr.feed({ type: 'system', subtype: 'permission_denied', tool_name: 'Write', message: 'Claude requested permissions to write to /repo/tools/x.js, but' })
check(d.msgs[0].denied && d.msgs[0].text.includes('tools/x.js'), `Verweigerung sichtbar (${d.msgs[0].text})`)
tr.feed({ type: 'system', subtype: 'task_started', description: 'Baut 3 Varianten' })
tr.feed({ type: 'system', subtype: 'task_progress', description: 'Write: build:variant-a games/a.js', usage: { total_tokens: 5000 } })
tr.feed({ type: 'system', subtype: 'task_progress', description: 'Read: build:variant-b games/b.js', usage: { total_tokens: 9000 } })
tr.feed({ type: 'system', subtype: 'task_progress', description: 'Edit: build:variant-a games/a.js' })
check(tr.state().bg?.desc === 'Baut 3 Varianten' && tr.state().agents === 2 && tr.state().bg.tokens === 9000, `Workflow: Agenten gezählt (${tr.state().agents})`)
tr.feed({ type: 'system', subtype: 'task_notification', status: 'completed' }); check(tr.state().bg.done, 'Workflow fertig erkannt')
tr.feed({ type: 'garbage' }); tr.feed({ type: 'stream_event' }); tr.feed({ type: 'assistant' }); check(true, 'Unbekanntes bricht nichts')
// ---------- Zeit je Schritt (tools/schrittzeiten.mjs) ----------
{
  let t = 0
  const z = createSchrittzeiten(() => t), start = (id, name, input, sub) => z.feed({ type: 'assistant', ...(sub ? { parent_tool_use_id: sub } : {}), message: { content: [{ type: 'tool_use', id, name, input }] } }), ende = id => z.feed({ type: 'user', message: { content: [{ type: 'tool_result', tool_use_id: id, content: 'ok' }] } })
  start('h1', 'Agent', { description: 'Teil A' }); start('h2', 'Agent', { description: 'Teil B' }); start('x', 'Write', { file_path: 'a.cs' }, 'h1')
  t = 60000; ende('h1'); ende('h2'); start('u1', 'Bash', { command: 'node tools/unity/hub.mjs kompilieren' }); t = 75000; ende('u1')
  start('u2', 'Bash', { command: 'node tools/unity/hub.mjs fotos motocross grube' }); t = 175000; ende('u2')
  check(JSON.stringify(z.summe()) === '{"unity":115,"kompilieren":1,"fotos":1,"schritte":4,"helfer":2,"modelle":0}', 'Schrittzeiten: Unity-Wartezeit und Helfer gezählt')
  check(z.schritte().at(-1).was === 'motocross grube' && z.schritte().at(-1).secs === 100 && !z.selbstGesehen(), 'Schrittzeiten: Szene und Dauer, Bilder noch nicht angesehen')
  for (const n of ['spiel', 'mitte']) { start(n, 'Read', { file_path: `/x/fotos/motocross/${n}.jpg` }); ende(n) }
  check(z.selbstGesehen(), 'Schrittzeiten: Claude hat seine Bilder angesehen')
  z.feed({}); z.feed(null)
}
console.log(fail ? `${fail} FEHLER` : 'AKTIVITÄT GRÜN'); process.exit(fail ? 1 : 0)
