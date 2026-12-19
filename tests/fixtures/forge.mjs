#!/usr/bin/env node
import { setTimeout as sleep } from 'node:timers/promises'
let input = ''
for await (const chunk of process.stdin) input += chunk
const send = data => console.log(JSON.stringify({ type: 'stream_event', event: { delta: { type: 'text_delta', text: JSON.stringify(data) + '\n' } } }))
send({ plan: ['Motor', 'Bremsen'] })
send({ label: 'Motor', edits: [{ find: 'engine: 2600', put: 'engine: 3200' }] })
await sleep(input.includes('WAIT') ? 15000 : 450)
send({ label: 'Bremsen', edits: [{ find: 'engine: 3200', put: input.includes('BROKEN') ? 'engine: ((' : 'engine: 3900' }] })
console.log(JSON.stringify({ type: 'result', usage: { input_tokens: 100, output_tokens: 80 } }))
