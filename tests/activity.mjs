// Einheitstest: Auswertung der Claude-Live-Ereignisse.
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
const r = tr.feed({ type: 'assistant', message: { content: [{ type: 'tool_use', name: 'Write', input: { file_path: '/repo/games/a/game.js', content: '' } }] } })
check(r.msgs[0].role === 'tool' && r.msgs[0].text.includes('games/a/game.js') && tr.files()[0] === 'games/a/game.js', 'Schritt + geänderte Datei')
se({ type: 'content_block_start', content_block: { type: 'text' } })
const l = se({ type: 'content_block_delta', delta: { type: 'text_delta', text: 'Hal' } }); check(l.live === 'Hal', 'Live-Text')
const fin = tr.feed({ type: 'assistant', message: { content: [{ type: 'text', text: 'Hallo' }] } }); check(fin.msgs[0].text === 'Hallo' && fin.live === '', 'Antwort ersetzt Live-Text')
tr.feed({ type: 'rate_limit_event', rate_limit_info: { status: 'rejected', resetsAt: 1800000000 } }); check(tr.state().limit?.resetsAt === 1800000000000, 'Limit erkannt')
const d = tr.feed({ type: 'system', subtype: 'permission_denied', tool_name: 'Write', message: 'Claude requested permissions to write to /repo/tools/x.js, but' })
check(d.msgs[0].denied && d.msgs[0].text.includes('tools/x.js'), `Verweigerung sichtbar (${d.msgs[0].text})`)
tr.feed({ type: 'garbage' }); tr.feed({ type: 'stream_event' }); tr.feed({ type: 'assistant' }); check(true, 'Unbekanntes bricht nichts')
console.log(fail ? `${fail} FEHLER` : 'AKTIVITÄT GRÜN'); process.exit(fail ? 1 : 0)
