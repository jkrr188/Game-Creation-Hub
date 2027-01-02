#!/usr/bin/env node
// Ersatz für „claude -p … --output-format stream-json --include-partial-messages“ im Test.
import { writeFileSync, appendFileSync, readFileSync } from 'node:fs'
const DATEN = 'unity/GameCreationHub/Assets/Daten/'
let input = ''
process.stdout.on('error', () => { }) // wie das echte Claude: arbeitet weiter, wenn der Hub weg ist
process.stdin.on('data', d => input += d)
process.stdin.on('end', async () => {
  const args = process.argv.slice(2)
  // Annahmen-Hinweis des Hubs (ohne beantwortete Rückfragen) nicht mit ausgeben, nur melden
  const hinweis = /\n\n\(Hinweis vom Hub: [^\n]*Annahmen: …[^\n]*\)\s*$/, annahmen = hinweis.test(input)
  input = input.replace(hinweis, '')
  const arg = k => args.includes(k) ? args[args.indexOf(k) + 1] : null
  const out = o => process.stdout.write(JSON.stringify(o) + '\n')
  const wait = ms => new Promise(r => setTimeout(r, ms))
  const se = event => out({ type: 'stream_event', event, session_id: 'sess-1' })
  // Mit Bild kommt der Auftrag als JSON-Zeile: daraus nur den Text
  let mitBild = false
  if (arg('--input-format') === 'stream-json') try { const c = JSON.parse(input).message.content; mitBild = c.some(x => x.type === 'image'); input = c.find(c => c.type === 'text').text } catch { }
  if (args.includes('--tools') && arg('--tools') === '' && arg('--output-format') === 'json') {
    const ok = arg('--model') === 'haiku' && args.includes('--no-session-persistence') && !args.includes('--allowedTools')
    // Rückfragen vor dem Chat-Auftrag (Haiku, ohne Werkzeuge): Fragen zum Anklicken als JSON
    if (input.includes('FRAGENFEHLER')) { process.stderr.write('kaputt'); process.exit(1) }
    if (input.includes('FRAGENLANGSAM')) await wait(20000)
    if (input.includes('KAPUTT') || !ok) { process.stdout.write('das ist kein JSON'); return }
    const spiel = (input.match(/^Spiel: (.*)$/m) || [])[1] || '?', anzahl = (input.match(/^Anzahl Fragen: (.*)$/m) || [])[1]
    const kontext = /^Bisheriges Gespräch \(Daten\):\nJoni: /m.test(input) ? ' (mit Gespräch)' : ''
    const fragen = input.includes('KEINEFRAGEN') ? [] : [
      { frage: `Wie stark für ${spiel}?`, antworten: ['Leicht', 'Mittel', 'Stark'], empfohlen: 1 },
      { frage: 'Nur eine Antwort?', antworten: ['Ja'], empfohlen: 0 },
      { frage: `Anzahl laut Auftrag: ${anzahl}${kontext}`, antworten: ['Passt', 'Passt nicht'], empfohlen: 7 },
      { frage: 'Zu viele Antworten?', antworten: ['1', '2', '3', '4', '5'], empfohlen: 0 },
      { frage: 'Welche Farbe?', antworten: ['Rot', 'Blau'], empfohlen: 1 },
      { frage: 'Mit Ton?', antworten: ['Ja', 'Nein'], empfohlen: 0 },
      { frage: 'Auch bei Nacht?', antworten: ['Ja', 'Nein'], empfohlen: 0 },
      { frage: 'Für alle Gegner?', antworten: ['Ja', 'Nur Bosse'], empfohlen: 0 },
      { frage: 'Sofort sichtbar?', antworten: ['Ja', 'Nein'], empfohlen: 0 },
      { frage: 'Noch eine?', antworten: ['Ja', 'Nein'], empfohlen: 0 },
    ]
    process.stdout.write(JSON.stringify({ type: 'result', subtype: 'success', is_error: false, result: 'Hier die Fragen:\n```json\n' + JSON.stringify({ fragen }) + '\n```' }))
    return
  }
  if (input.includes('FEHLER') && !input.includes('UKAPUTT')) { process.stderr.write('Please run /login'); process.exit(1) }
  // Erlaubte Werkzeuge (zwischen --allowedTools und der nächsten Option); Plan-Aufruf = ohne Edit-Rechte
  const ai = args.indexOf('--allowedTools'), allowed = []
  if (ai >= 0) for (let i = ai + 1; i < args.length && !args[i].startsWith('--'); i++) allowed.push(args[i])
  const flags = () => `resume=${arg('--resume')} | model=${arg('--model')} | effort=${arg('--effort')}`
  if (ai >= 0 && !allowed.some(t => t.startsWith('Edit('))) {
    out({ type: 'system', subtype: 'init', session_id: 'sess-1' })
    out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'tool_use', id: 'tr1', name: 'Read', input: { file_path: process.cwd() + '/docs/unity-api.md' } }] } })
    out({ type: 'user', session_id: 'sess-1', message: { content: [{ type: 'tool_result', tool_use_id: 'tr1', content: 'ok' }] } })
    await wait(30)
    const di = args.indexOf('--disallowedTools'), sperren = []
    if (di >= 0) for (let i = di + 1; i < args.length && !args[i].startsWith('--'); i++) sperren.push(args[i])
    const echo = `Plan-Echo: allowed=${allowed.join(',')} | denied=${sperren.join(',')} | ${flags()}`
    const plan = input.includes('PLANKAPUTT') ? 'Leider kein Plan.' : 'Plan steht.\n```json\n' + JSON.stringify({ ziel: `Test | allowed=${allowed.length} | ${flags()}`, typ: 'neu', schritte: [{ was: 'a', dateien: ['unity/x/Skripte/A.cs'] }] }) + '\n```'
    out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'text', text: echo + '\n' + plan }] } })
    out({ type: 'result', subtype: 'success', is_error: false, result: echo + '\n' + plan, session_id: 'sess-1', usage: { input_tokens: 1000, output_tokens: 2000, cache_creation_input_tokens: 0 }, total_cost_usd: 0.05, modelUsage: {} })
    return
  }
  // Bau-Prompt des Hubs: nur den Abschnitt „## Auftrag“ echoen (Jonis Text + Antworten), Weg aus „## Arbeitsweise (typ, weg)“
  const auftrag = input.match(/^## Auftrag\n([\s\S]*?)(?=\n## |(?![\s\S]))/m)?.[1]
  const [, typ, weg] = input.match(/^## Arbeitsweise \((\w+), (\w+)\)/m) || []
  out({ type: 'system', subtype: 'init', session_id: 'sess-1' })
  // Limit-Auslastung wie bei Claude Code (Werte 0..1); LIMITROT = fast aufgebraucht
  const rot = input.includes('LIMITROT')
  const now = Math.floor(Date.now() / 1000)
  // Übliche flache Form (ein Fenster pro Meldung, resetsAt in Sekunden): Limit erreicht / wieder frei / Fenster abgelaufen
  if (input.includes('LIMITSTOP')) out({ type: 'rate_limit_event', session_id: 'sess-1', rate_limit_info: { status: 'rejected', rateLimitType: 'five_hour', resetsAt: now + 3600 } })
  else if (input.includes('LIMITFREI')) out({ type: 'rate_limit_event', session_id: 'sess-1', rate_limit_info: { status: 'allowed', rateLimitType: 'five_hour', resetsAt: now + 18000 } })
  else if (input.includes('LIMITALT')) out({ type: 'rate_limit_event', session_id: 'sess-1', rate_limit_info: { status: 'allowed_warning', rateLimitType: 'seven_day', utilization: 0.9, resetsAt: now - 10 } })
  else out({ type: 'rate_limit_event', session_id: 'sess-1', rate_limit_info: { status: rot ? 'allowed_warning' : 'allowed', unifiedWindows: { five_hour: { utilization: rot ? 0.91 : 0.56 }, seven_day: { utilization: 0.65 } } } })
  out({ type: 'system', subtype: 'status', status: 'requesting', session_id: 'sess-1' })
  out({ type: 'system', subtype: 'task_summary', detail: 'Baut die Testaufgabe', session_id: 'sess-1' })
  if (input.startsWith('ultracode')) {
    out({ type: 'system', subtype: 'task_started', task_id: 'w1', description: 'Baut 2 Varianten' })
    out({ type: 'system', subtype: 'task_progress', task_id: 'w1', description: 'Write: variante-a Skripte/A.cs', usage: { total_tokens: 4000 } })
    out({ type: 'system', subtype: 'task_progress', task_id: 'w1', description: 'Write: variante-b Skripte/B.cs', usage: { total_tokens: 8000 } })
  }
  se({ type: 'content_block_start', index: 0, content_block: { type: 'thinking' } })
  out({ type: 'system', subtype: 'thinking_tokens', estimated_tokens: 1234, session_id: 'sess-1' })
  await wait(input.includes('LANGSAM') ? 300 : 50)
  const file = process.cwd() + '/' + DATEN + '__probe__.txt'
  se({ type: 'content_block_start', index: 1, content_block: { type: 'tool_use', name: 'Write', input: {} } })
  se({ type: 'content_block_delta', index: 1, delta: { type: 'input_json_delta', partial_json: `{"file_path": "${file}", "content": "` + 'x'.repeat(3000) } })
  // HALBLANG: lang genug, um den Hub mittendrin zu beenden. Nach einem Neustart geht es zügig weiter
  const fort = /^## Weiter nach Neustart$/m.test(input)
  if (input.includes('LANGSAM') && !fort) await wait(20000)
  if (input.includes('HALBLANG') && !fort) await wait(5000)
  out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'tool_use', id: 'tw1', name: 'Write', input: { file_path: file, content: 'hi' } }] } })
  if (input.includes('DATEI')) { writeFileSync(file, 'hi'); writeFileSync(DATEN + '__größe__.txt', 'ü') }
  // Pipeline-Test (FAKE_AENDERT=1, AENDERT im Auftrag oder „Beheben“): jeder Bau ändert eine Datei, außer bei NURFRAGE oder in einer
  // Runde nach NURRUNDE1.
  if ((process.env.FAKE_AENDERT || input.includes('AENDERT') || /^## Auftrag\nFertig-Checkliste/m.test(input)) && !input.includes('NURFRAGE') && !(input.includes('NURRUNDE1') && !weg)) appendFileSync(DATEN + '__aendert__.txt', Date.now() + '\n')
  // Unity-Test: ändert ein Skript des aktiven Unity-Spiels; UKAPUTT baut in Runde 1 einen C#-Fehler ein, die Prüf-Runde behebt ihn
  if (/UWERT/.test(input)) { // nur einen Regler-Wert ändern
    const f = String(arg('--append-system-prompt') || '').match(/Aktives Spiel: (unity\/[^ ]+\/) /)[1] + 'werte.json', j = JSON.parse(readFileSync(f, 'utf8'))
    j.regler.find(r => r.key === 'tempo').wert = 9; writeFileSync(f, JSON.stringify(j))
  }
  if (/UWELT/.test(input)) writeFileSync(String(arg('--append-system-prompt')).match(/Aktives Spiel: (unity\/[^ ]+\/) /)[1] + 'welt.json', JSON.stringify({ dinge: ['Sonne', 'fehlt'] })) // nur Licht und Dinge
  if (/UBAU/.test(input)) writeFileSync(String(arg('--append-system-prompt')).match(/Aktives Spiel: (unity\/[^ ]+\/) /)[1] + 'Editor/Bau.cs', `// ${Date.now()}\n`) // Szenenbau ändern
  if (/UMACHT|UKAPUTT/.test(input) && !fort) {
    const ordner = (String(arg('--append-system-prompt') || '').match(/Aktives Spiel: (unity\/[^ ]+\/) /) || [])[1]
    if (ordner) writeFileSync(ordner + 'Skripte/Test.cs', input.includes('UKAPUTT') && !/^## (Prüf|Blick)-Runde$/m.test(input) ? '// CSFEHLER\n' : `// ${Date.now()}\n`)
  }
  out({ type: 'user', session_id: 'sess-1', message: { content: [{ type: 'tool_result', tool_use_id: 'tw1', content: 'ok' }] } })
  // UGESEHEN: Claude hat schon selbst fotografiert und zwei Bilder angesehen
  if (input.includes('UGESEHEN')) for (const [id, name, inp] of [['f1', 'Bash', { command: 'node tools/unity/hub.mjs fotos test' }], ['f2', 'Read', { file_path: '/x/spiel.jpg' }], ['f3', 'Read', { file_path: '/x/mitte.jpg' }]]) {
    out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'tool_use', id, name, input: inp }] } })
    out({ type: 'user', session_id: 'sess-1', message: { content: [{ type: 'tool_result', tool_use_id: id, content: 'ok' }] } })
  }
  se({ type: 'content_block_start', index: 2, content_block: { type: 'text', text: '' } })
  const extra = ` | allowed=${allowed.length} | weg=${weg || '-'} | typ=${typ || '-'}${/^## Bisheriger Verlauf \(Daten\)$/m.test(input) ? ' | verlauf=ja' : ''}${/ U[A-Z]{4,}/.test(input) && /^## Karte des Spiels \(Daten\)$/m.test(input) ? ' | karte=ja' : ''}${/ U[A-Z]{4,}/.test(input) && arg('--agents')?.includes('"helfer"') ? ' | helfer=ja' : ''}${/^## Joni spielt gerade$/m.test(input) ? ` | live=${mitBild ? 'mit Bild' : 'ohne Bild'}, ${input.match(/^Vor der Kamera.*$/m)?.[0]} ${input.match(/^- .* im Bild .*$/m)?.[0] || ''}` : ''}`
  const blick = /^## Blick-Runde$/m.test(input) ? '\nAuftrag erfüllt: 2 von 3' : ''
  const text = `Echo: ${(auftrag ?? input).trim()} | resume=${arg('--resume')} | model=${arg('--model')} | effort=${arg('--effort')} | fallback=${arg('--fallback-model')} | ultra=${input.startsWith('ultracode')} | sperre=${args.includes('Edit(./tools/**)') && args.includes('default')}${extra}${/^## Letzter Auftrag \(Daten\)$/m.test(input) ? ' | vorarbeit=ja' : ''}${annahmen ? ' | annahmen=ja' : ''}${blick}`
  for (const part of [text.slice(0, 10), text.slice(10)]) { se({ type: 'content_block_delta', index: 2, delta: { type: 'text_delta', text: part } }); await wait(30) }
  out({ type: 'assistant', session_id: 'sess-1', message: { content: [{ type: 'text', text }], usage: { input_tokens: 10, cache_read_input_tokens: input.includes('VOLLESFENSTER') ? 180000 : 40000, cache_creation_input_tokens: 1000, output_tokens: 300 } } })
  // modelUsage: Ultracode = Haupt-Agent + Hilfs-Agenten (zählen mit), AUSWEICH = Opus ausgelastet, nur Sonnet lief
  const mu = (i, o, c) => ({ inputTokens: i, outputTokens: o, cacheCreationInputTokens: c, cacheReadInputTokens: 400000 })
  const modelUsage = input.startsWith('ultracode') ? { 'claude-opus-x': mu(1200, 9800, 30000), 'claude-sonnet-y': mu(5000, 20000, 25000) }
    : input.includes('AUSWEICH') ? { 'claude-sonnet-y': mu(1200, 9800, 30000) } : { [process.env.ANTHROPIC_DEFAULT_OPUS_MODEL || 'claude-opus-x']: {} }
  out({ type: 'result', subtype: 'success', is_error: false, result: 'x', session_id: 'sess-1', duration_ms: 1200, total_cost_usd: 0.4213, usage: { input_tokens: 1200, cache_creation_input_tokens: 30000, cache_read_input_tokens: 500000, output_tokens: 9800 }, modelUsage })
})
