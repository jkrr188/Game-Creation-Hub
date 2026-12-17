#!/usr/bin/env node
// Ersatz für „claude -p … --output-format stream-json --include-partial-messages“ im Test.
import { writeFileSync, mkdirSync } from 'node:fs'
let input = ''
process.stdin.on('data', d => input += d)
process.stdin.on('end', async () => {
  const args = process.argv.slice(2)
  const arg = k => args.includes(k) ? args[args.indexOf(k) + 1] : null
  const out = o => process.stdout.write(JSON.stringify(o) + '\n')
  const wait = ms => new Promise(r => setTimeout(r, ms))
  const se = event => out({ type: 'stream_event', event, session_id: 'sess-1' })
  // Modell-Suche: KI-Helfer (Haiku, ohne Werkzeuge) soll JSON mit Suchwörtern liefern
  if (args.includes('--tools') && arg('--tools') === '' && arg('--output-format') === 'json') {
    const ok = arg('--model') === 'haiku' && args.includes('--no-session-persistence') && !args.includes('--allowedTools')
    const game = (input.match(/^Game: (.*?) –/m) || [])[1] || '?'
    if (input.includes('KAPUTT') || !ok) { process.stdout.write('das ist kein JSON'); return }
    const cat = (input.match(/^Category: (\w+)/m) || [])[1] || '?'
    const queries = { ground: ['asphalt', 'gravel road'], sky: ['sunset', 'clear sky'], places: ['drift parking lot', 'race track', 'dirt bike'] }[cat] || ['dirt bike', 'Motocross Helmet!', 'dirt bike', 'enduro']
    const result = '```json\n' + JSON.stringify({ queries, note: `Sucht Geländemotorräder und Helme für ${game} [${cat}].` }) + '\n```'
    process.stdout.write(JSON.stringify({ type: 'result', subtype: 'success', is_error: false, result }))
    return
  }
  if (input.includes('FEHLER')) { process.stderr.write('Please run /login'); process.exit(1) }
  out({ type: 'system', subtype: 'init', session_id: 'sess-1' })
  out({ type: 'system', subtype: 'status', status: 'requesting', session_id: 'sess-1' })
  out({ type: 'system', subtype: 'task_summary', detail: 'Baut die Testaufgabe', session_id: 'sess-1' })
  if (input.startsWith('ultracode')) {
    out({ type: 'system', subtype: 'task_started', task_id: 'w1', description: 'Baut 2 Varianten' })
    out({ type: 'system', subtype: 'task_progress', task_id: 'w1', description: 'Write: variante-a games/a.js', usage: { total_tokens: 4000 } })
    out({ type: 'system', subtype: 'task_progress', task_id: 'w1', description: 'Write: variante-b games/b.js', usage: { total_tokens: 8000 } })
  }
  se({ type: 'content_block_start', index: 0, content_block: { type: 'thinking' } })
  out({ type: 'system', subtype: 'thinking_tokens', estimated_tokens: 1234, session_id: 'sess-1' })
  await wait(input.includes('LANGSAM') ? 300 : 50)
  const file = process.cwd() + '/games/__probe__.txt'
  se({ type: 'content_block_start', index: 1, content_block: { type: 'tool_use', name: 'Write', input: {} } })
  se({ type: 'content_block_delta', index: 1, delta: { type: 'input_json_delta', partial_json: `{"file_path": "${file}", "content": "` + 'x'.repeat(3000) } })
  if (input.includes('LANGSAM')) await wait(20000)
  out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'tool_use', id: 'tw1', name: 'Write', input: { file_path: file, content: 'hi' } }] } })
  if (input.includes('DATEI')) { mkdirSync('games', { recursive: true }); writeFileSync(file, 'hi'); writeFileSync('games/__größe__.txt', 'ü') }
  out({ type: 'user', session_id: 'sess-1', message: { content: [{ type: 'tool_result', tool_use_id: 'tw1', content: 'ok' }] } })
  se({ type: 'content_block_start', index: 2, content_block: { type: 'text', text: '' } })
  const text = `Echo: ${input.trim()} | resume=${arg('--resume')} | model=${arg('--model')} | effort=${arg('--effort')} | ultra=${input.startsWith('ultracode')} | sperre=${args.includes('Edit(./tools/**)') && args.includes('default')}`
  for (const part of [text.slice(0, 10), text.slice(10)]) { se({ type: 'content_block_delta', index: 2, delta: { type: 'text_delta', text: part } }); await wait(30) }
  out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'text', text }] } })
  out({ type: 'result', subtype: 'success', is_error: false, result: 'x', session_id: 'sess-1' })
})
