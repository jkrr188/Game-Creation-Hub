#!/usr/bin/env node
// Ersatz für „claude -p … --output-format stream-json“ im Test.
let input = ''
process.stdin.on('data', d => input += d)
process.stdin.on('end', () => {
  const args = process.argv.slice(2)
  const resumed = args.includes('--resume') ? args[args.indexOf('--resume') + 1] : null
  const out = o => process.stdout.write(JSON.stringify(o) + '\n')
  if (input.includes('FEHLER')) { process.stderr.write('Please run /login'); process.exit(1) }
  out({ type: 'system', subtype: 'init', session_id: 'sess-1' })
  out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'tool_use', name: 'Edit', input: { file_path: process.cwd() + '/games/schrott-derby/game.js' } }] } })
  setTimeout(() => {
    out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'text', text: `Echo: ${input.trim()} | resume=${resumed} | sperre=${args.includes('Edit(./tools/**)') && args.includes('default')}` }] } })
    out({ type: 'result', subtype: 'success', is_error: false, result: 'x', session_id: 'sess-1' })
  }, input.includes('LANGSAM') ? 5000 : 100)
})
