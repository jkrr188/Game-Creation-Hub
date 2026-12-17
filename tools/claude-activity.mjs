// Liest die Live-Ereignisse von „claude -p --output-format stream-json --include-partial-messages“
// und macht daraus (a) Chat-Einträge und (b) eine Live-Anzeige: was Claude gerade tut und seit wann.
import { sep } from 'node:path'

const VERB = { Write: 'schreibt', Edit: 'ändert', MultiEdit: 'ändert', Read: 'liest', Glob: 'sucht Dateien', Grep: 'durchsucht', Bash: 'führt aus', TodoWrite: 'plant', Task: 'gibt ab' }
const ICON = { Write: '✎', Edit: '✎', MultiEdit: '✎', Read: '◉', Glob: '⌕', Grep: '⌕', Bash: '›' }

export function createTracker(root, now = Date.now) {
  const rel = s => String(s ?? '').split(root + sep).join('').slice(0, 140)
  const a = { phase: 'start', label: 'startet Claude …', file: '', bytes: 0, think: 0, task: '', since: now(), last: now(), started: now(), limit: null, steps: 0 }
  const files = new Set()
  let live = '', tool = null, json = ''

  function set(phase, label, extra = {}) {
    if (a.phase !== phase || a.label !== label) a.since = now()
    Object.assign(a, { phase, label, file: '', bytes: 0 }, extra)
  }
  function toolTarget(name, inp) {
    return rel(inp?.file_path || inp?.path || inp?.pattern || inp?.command || inp?.description || '')
  }

  // Gibt zurück: { msgs: [...Chat-Einträge], live: neuer Live-Text oder undefined }
  function feed(ev) {
    a.last = now()
    const out = { msgs: [], live: undefined }
    switch (ev.type) {
      case 'system':
        if (ev.subtype === 'status' && ev.status === 'requesting') set('wartet', 'wartet auf Antwort von Claude')
        else if (ev.subtype === 'thinking_tokens') { a.think = ev.estimated_tokens || a.think; set('denkt', 'denkt nach', { think: a.think }) }
        else if (ev.subtype === 'task_summary' && ev.detail) a.task = String(ev.detail).slice(0, 200)
        else if (ev.subtype === 'permission_denied') out.msgs.push({ role: 'tool', denied: true, text: `⊘ nicht erlaubt: ${ev.tool_name} ${rel(String(ev.message || '').match(/\/[^\s,]+/)?.[0] || '')}`.trim() })
        else if (/retry/i.test(ev.subtype || '')) set('wartet', `Claude ist ausgelastet – neuer Versuch${ev.attempt ? ` (${ev.attempt})` : ''}`)
        break
      case 'rate_limit_event': {
        const r = ev.rate_limit_info || {}
        a.limit = r.status && r.status !== 'allowed' ? { status: r.status, resetsAt: r.resetsAt ? r.resetsAt * 1000 : null } : null
        break
      }
      case 'stream_event': {
        const e = ev.event || {}
        if (e.type === 'content_block_start') {
          const b = e.content_block || {}
          if (b.type === 'thinking') set('denkt', 'denkt nach')
          else if (b.type === 'text') { live = ''; set('antwortet', 'schreibt eine Antwort') }
          else if (b.type === 'tool_use') { tool = b.name; json = ''; set('werkzeug', `${VERB[b.name] || 'nutzt ' + b.name} …`) }
        } else if (e.type === 'content_block_delta') {
          const d = e.delta || {}
          if (d.type === 'text_delta') { live += d.text || ''; out.live = live }
          else if (d.type === 'input_json_delta' && tool) {
            json += d.partial_json || ''
            const f = json.match(/"(?:file_path|path|pattern|command)"\s*:\s*"((?:[^"\\]|\\.)*)"/)?.[1]
            a.label = `${VERB[tool] || 'nutzt ' + tool} ${f ? rel(f.replace(/\\(.)/g, '$1')) : '…'}`
            a.file = f ? rel(f) : ''
            a.bytes = json.length
          }
        }
        break
      }
      case 'assistant':
        for (const c of ev.message?.content || []) {
          if (c.type === 'text' && c.text?.trim()) { out.msgs.push({ role: 'claude', text: c.text.trim() }); live = ''; out.live = '' }
          else if (c.type === 'tool_use') {
            a.steps++
            const target = toolTarget(c.name, c.input)
            if (/^(Write|Edit|MultiEdit)$/.test(c.name) && c.input?.file_path) files.add(rel(c.input.file_path))
            out.msgs.push({ role: 'tool', text: `${ICON[c.name] || '•'} ${VERB[c.name] || c.name} ${target}`.trim() })
            set('werkzeug', `${VERB[c.name] || 'nutzt ' + c.name} ${target}`.trim(), { file: target })
          }
        }
        tool = null
        break
      case 'user':
        if ((ev.message?.content || []).some(c => c.type === 'tool_result')) set('wartet', 'wartet auf Antwort von Claude')
        break
    }
    return out
  }
  return { feed, state: () => ({ ...a }), files: () => [...files] }
}
