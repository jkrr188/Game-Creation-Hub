// Liest die Live-Ereignisse von „claude -p --output-format stream-json --include-partial-messages“
// und macht daraus (a) Chat-Einträge und (b) eine Live-Anzeige: was Claude gerade tut und seit wann.
import { sep } from 'node:path'

const VERB = { Write: 'schreibt', Edit: 'ändert', MultiEdit: 'ändert', Read: 'liest', Glob: 'sucht Dateien', Grep: 'durchsucht', Bash: 'führt aus', TodoWrite: 'plant', Task: 'gibt eine Teilaufgabe ab', Agent: 'gibt eine Teilaufgabe ab' }
const ICON = { Write: '✎', Edit: '✎', MultiEdit: '✎', Read: '◉', Glob: '⌕', Grep: '⌕', Bash: '›' }

export function createTracker(root, now = Date.now) {
  const rel = s => String(s ?? '').split(root + sep).join('').slice(0, 140)
  const a = { phase: 'start', label: 'startet Claude …', file: '', bytes: 0, think: 0, task: '', since: now(), last: now(), started: now(), limit: null, steps: 0, agents: 0, bg: null }
  const agentNames = new Set()
  const files = new Set(), pending = new Map()   // tool_use_id → Datei, bis das Ergebnis da ist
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
        // Workflows / Hintergrund-Aufgaben (Ultracode): eigene Zeile in der Live-Anzeige
        else if (ev.subtype === 'task_started') a.bg = { desc: String(ev.description || 'Workflow').slice(0, 160), started: now(), last: '', updates: 0, tokens: 0, done: false }
        else if (ev.subtype === 'task_progress' && a.bg) {
          const d = String(ev.description || '')
          a.bg = { ...a.bg, last: d.slice(0, 160), updates: a.bg.updates + 1, tokens: ev.usage?.total_tokens || a.bg.tokens }
          const name = d.includes(': ') ? d.slice(d.indexOf(': ') + 2) : d
          if (name) { agentNames.add(name.split(/\s/)[0]); a.agents = agentNames.size }
        }
        else if ((ev.subtype === 'task_notification' || ev.subtype === 'task_updated') && a.bg && /completed|failed|killed|stopped/.test(ev.status || ev.patch?.status || '')) a.bg = { ...a.bg, done: true, status: ev.status || ev.patch?.status }
        else if (/retry/i.test(ev.subtype || '')) set('wartet', `Claude ist ausgelastet – neuer Versuch${ev.attempt ? ` (${ev.attempt})` : ''}`)
        break
      case 'rate_limit_event': {
        const r = ev.rate_limit_info || {}
        // 'rejected' = Limit erreicht, 'allowed_warning' = bald erreicht, 'allowed' = alles gut
        a.limit = r.status === 'rejected' || r.status === 'allowed_warning' ? { status: r.status, resetsAt: r.resetsAt ? r.resetsAt * 1000 : null } : null
        break
      }
      case 'stream_event': {
        if (ev.parent_tool_use_id) break   // Hilfs-Agent: nur seine fertigen Schritte zählen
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
            if (a.phase !== 'werkzeug') { a.phase = 'werkzeug'; a.since = now() }
            a.label = `${VERB[tool] || 'nutzt ' + tool} ${f ? rel(f.replace(/\\(.)/g, '$1')) : '…'}`
            a.file = f ? rel(f) : ''
            a.bytes = json.length
          }
        }
        break
      }
      case 'assistant': {
        const sub = !!ev.parent_tool_use_id   // Nachricht eines Hilfs-Agenten: kein Chat-Text, nur Schritte
        for (const c of ev.message?.content || []) {
          if (c.type === 'text' && c.text?.trim()) { if (!sub) { out.msgs.push({ role: 'claude', text: c.text.trim() }); live = ''; out.live = '' } }
          else if (c.type === 'tool_use') {
            a.steps++
            if (!sub && /^(Agent|Task)$/.test(c.name)) a.agents = agentNames.add('helfer ' + (c.id || a.steps)).size
            const target = toolTarget(c.name, c.input)
            if (/^(Write|Edit|MultiEdit|NotebookEdit)$/.test(c.name) && c.input?.file_path) pending.set(c.id, rel(c.input.file_path))
            out.msgs.push({ role: 'tool', text: `${sub ? '  ↳ ' : ''}${ICON[c.name] || '•'} ${VERB[c.name] || c.name} ${target}`.trim() })
            if (!sub) set('werkzeug', `${VERB[c.name] || 'nutzt ' + c.name} ${target}`.trim(), { file: target })
          }
        }
        if (!sub) tool = null
        break
      }
      case 'user': {
        const results = (ev.message?.content || []).filter(c => c.type === 'tool_result')
        for (const r of results) { const f = pending.get(r.tool_use_id); if (f && !r.is_error) files.add(f); pending.delete(r.tool_use_id) }
        // Läuft schon das nächste Werkzeug (paralleler Aufruf), Anzeige nicht zurücksetzen.
        if (results.length && !ev.parent_tool_use_id && !tool) set('wartet', 'wartet auf Antwort von Claude')
        break
      }
    }
    return out
  }
  return { feed, state: () => ({ ...a }), files: () => [...files] }
}
