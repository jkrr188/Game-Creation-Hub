import { spawn } from 'node:child_process'
import { createHash, randomUUID } from 'node:crypto'
import { existsSync, lstatSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { transform } from 'esbuild'
import { validId } from './studio.mjs'

const digest = s => createHash('sha256').update(s).digest('hex')
const read = f => readFileSync(f, 'utf8')
function replace(file, source) {
  const temp = file + '.' + randomUUID()
  writeFileSync(temp, source, { flag: 'wx' })
  renameSync(temp, file)
}

export function edit(source, edits) {
  if (!Array.isArray(edits) || !edits.length || edits.length > 32) throw Error('Ungültige Änderungsliste.')
  const before = source
  for (const { find, put } of edits) {
    if (typeof find !== 'string' || !find || typeof put !== 'string' || source.indexOf(find) < 0 ||
        source.indexOf(find) !== source.lastIndexOf(find)) throw Error('Patch passt nicht eindeutig zum letzten Stand.')
    source = source.replace(find, () => put)
    if (source.length > 220000) throw Error('Patch zu groß.')
  }
  if (source === before) throw Error('Keine Änderung.')
  return source
}

// Claude erhält keine Werkzeuge. Erst eine bestätigte Version darf game.js ersetzen.
export function createForge({ root, state, claude, build, settings }) {
  const folder = join(state, 'forge')
  mkdirSync(folder, { recursive: true })
  let job = null
  const latest = new Map()
  function project(id) {
    if (!validId(id)) throw Error('Unbekanntes Projekt.')
    const dir = join(root, 'games', id), file = join(dir, 'game.js')
    if (!existsSync(file) || !lstatSync(dir).isDirectory() || !lstatSync(file).isFile()) throw Error('Ungültiges Spiel.')
    const history = join(folder, id + '.json')
    const list = existsSync(history) ? JSON.parse(read(history)) : []
    const save = () => replace(history, JSON.stringify(list.slice(-24)))
    return { file, list, save }
  }
  function remember(id, code, label, parent = null) {
    const { list, save } = project(id)
    const key = digest(code)
    if (!list.some(p => p.key === key)) {
      list.push({ key, parent, label, code, at: Date.now() })
      save()
    }
    return key
  }
  function status(id) {
    const { list, file } = project(id)
    const current = digest(read(file))
    return { current, active: job?.id === id, ...(latest.get(id) || {}),
      versions: list.map(({ code, ...meta }) => meta).reverse() }
  }
  function inspect({ id, key }) {
    const { file, list } = project(id)
    const patch = list.find(v => v.key === key)
    if (!patch) throw Error('Patch nicht gefunden.')
    const left = read(file).split('\n'), right = patch.code.split('\n')
    let first = 0
    while (first < left.length && left[first] === right[first]) first++
    while (left.length > first && right.length > first && left.at(-1) === right.at(-1)) { left.pop(); right.pop() }
    const lines = [...left.slice(first).map(l => '- ' + l), ...right.slice(first).map(l => '+ ' + l)]
    return { text: lines.length ? 'Ab Zeile ' + (first + 1) + '\n' + lines.join('\n') : 'Aktiver Stand' }
  }
  async function apply({ id, key, current }) {
    const { file, list } = project(id)
    const old = read(file), patch = list.find(v => v.key === key)
    if (!patch || digest(patch.code) !== key || digest(old) !== current) throw Error('Stand geändert. Liste aktualisieren.')
    remember(id, old, 'Vor dem Wechsel')
    replace(file, patch.code)
    try {
      const result = await build()
      if (!result.ok) throw Error('Build fehlgeschlagen. ' + result.err.slice(-450))
      return { ok: true }
    } catch (e) {
      if (digest(read(file)) === key) replace(file, old)
      throw e
    }
  }
  function start({ id, prompt, context, image, freedom }) {
    if (job) throw Error('Live Forge arbeitet noch.')
    if (typeof prompt !== 'string' || !prompt.trim()) throw Error('Beschreibe dein Ziel.')
    let source = read(project(id).file)
    if (source.length > 180000) throw Error('Spiel zu groß für den Patch-Modus.')
    let parent = remember(id, source, 'Ausgangsstand')
    const { model, effort } = settings()
    const args = ['-p', '--tools', '', '--no-session-persistence', '--verbose', '--output-format', 'stream-json', '--include-partial-messages']
    if (model) args.push('--model', model)
    if (effort) args.push('--effort', effort)
    const input = [
      'Arbeite nur an dieser game.js. Antworte ausschließlich mit JSON Lines, ohne Markdown.',
      'Erste Zeile {"plan":["Titel 1","Titel 2"]}. Danach 1 bis 5 einzelne Zeilen, je ein eigenständig spielbarer Patch.',
      'Format {"label":"Titel","edits":[{"find":"genauer eindeutiger Ausschnitt","put":"Ersatz"}]}.',
      'Änderungen beziehen sich auf das Ergebnis der vorherigen Zeile. Behalte den Default-Export und die vorhandenen Schnittstellen. Keine neuen Importe, Netzwerk- oder Dateizugriffe. Kleine Änderungen zuerst.',
      freedom === 'creative' ? 'Ergänze passende eigene Ideen.' : 'Halte dich eng an den Auftrag.',
      'Auftrag: ' + prompt.slice(0, 6000), 'Lokale Daten: ' + String(context || '').slice(0, 3000), source,
    ].join('\n')
    let payload = input
    if (image) {
      if (!/^data:image\/jpeg;base64,[a-zA-Z0-9+/=]+$/.test(image) || image.length > 350000) throw Error('Bild ungültig oder zu groß.')
      args.push('--input-format', 'stream-json')
      payload = JSON.stringify({ type: 'user', message: { role: 'user', content: [
        { type: 'image', source: { type: 'base64', media_type: 'image/jpeg', data: image.split(',')[1] } },
        { type: 'text', text: input },
      ] } }) + '\n'
    }
    const progress = { plan: [], done: 0, message: 'Claude plant …' }
    latest.set(id, progress)
    const child = spawn(claude, args, { cwd: root, stdio: ['pipe', 'pipe', 'pipe'] })
    const task = job = { child, id, stopped: false }
    let buf = '', partial = '', streamed = false, chain = Promise.resolve(), failure = '', errText = ''
    const fail = text => { failure ||= text; child.kill() }
    function line(raw) {
      // Nur JSON-Zeilen zählen: Code-Zäune (```json) oder ein Satz davor dürfen den Auftrag nicht abbrechen.
      if (!raw.trim().startsWith('{') || task.stopped || failure) return
      chain = chain.then(async () => {
        if (failure || task.stopped) return
        const part = JSON.parse(raw)
        if (Array.isArray(part.plan)) {
          progress.plan = part.plan.slice(0, 5).map(x => String(x).slice(0, 90))
          progress.message = 'Entwicklung läuft'
          return
        }
        if (progress.done >= 5) throw Error('Maximal fünf Patches pro Auftrag.')
        const next = edit(source, part.edits)
        const result = await transform(next, { loader: 'js', format: 'esm', logLevel: 'silent' })
        if (!/\bas default\b|export default/.test(result.code)) throw Error('Spiel-Export fehlt.')
        if (task.stopped || failure) return
        parent = remember(id, next, String(part.label || 'Patch').slice(0, 100), parent)
        source = next
        progress.done++
        progress.message = 'Patch verfügbar'
      }).catch(e => fail('Prüfung gestoppt. ' + e.message.slice(0, 190)))
    }
    child.stdout.setEncoding('utf8')
    child.stdout.on('data', data => {
      buf += data
      if (buf.length > 2000000) return fail('Antwort zu groß.')
      const lines = buf.split('\n'); buf = lines.pop()
      for (const raw of lines) {
        let ev
        try { ev = JSON.parse(raw) } catch { continue }
        if (ev.type === 'stream_event' && ev.event?.delta?.type === 'text_delta') {
          streamed = true
          partial += ev.event.delta.text
          if (partial.length > 500000) return fail('Patch zu groß.')
          const records = partial.split('\n'); partial = records.pop()
          records.forEach(line)
        } else if (ev.type === 'result') {
          if (ev.is_error) return fail('Claude meldet einen Fehler: ' + (String(ev.result || ev.subtype || '').trim().slice(0, 200) || 'Login und Limit prüfen.'))
          if (!streamed && typeof ev.result === 'string') ev.result.split('\n').forEach(line)
          progress.tokens = (ev.usage?.input_tokens || 0) + (ev.usage?.output_tokens || 0)
        }
      }
    })
    child.stderr.setEncoding('utf8')
    child.stderr.on('data', d => { errText = (errText + d).slice(-2000) })
    child.stdin.on('error', () => {})
    child.on('error', () => { failure = 'Claude Code konnte nicht gestartet werden.' })
    const timeout = setTimeout(() => fail('Zeitlimit erreicht.'), 15 * 60 * 1000)
    child.on('close', async code => {
      clearTimeout(timeout)
      if (partial.trim()) line(partial)
      await chain
      progress.message = task.stopped ? 'Gestoppt' : failure || (code || !progress.done ? (errText.trim() ? 'Claude Code: ' + errText.trim().split('\n').slice(-3).join(' ').slice(0, 300) : 'Keine weiteren Patches. Claude-Login und Ausgabe prüfen.') : 'Fertig')
      job = null
    })
    child.stdin.end(payload)
    return status(id)
  }
  return { status, start, apply, inspect, stop(id) {
    if (job?.id === id) { job.stopped = true; job.child.kill() }
    return status(id)
  } }
}
