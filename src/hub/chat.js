// Chat mit Claude Code – nur wenn der Hub über den lokalen Starter läuft (tools/hub-server.mjs).
// Zeigt live, was Claude tut, fasst Arbeitsschritte zusammen und bietet „Rückgängig“ pro Auftrag.
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const DRAFT = 'spielwerk-draft'
const SUGGEST = ['Mach die Gegner schneller und aggressiver', 'Neue Waffe: Flammenwerfer mit kurzer Reichweite', 'Füge eine Nacht-Arena mit Scheinwerfern hinzu', 'Erklär mir kurz, wie das Spiel aufgebaut ist']

async function api(path, data) {
  try {
    const r = await fetch(path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': TOKEN, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
    if (r.status === 403) { waitAndReload(); return { error: 'Spielwerk wurde neu gestartet. Die Seite lädt gleich neu.' } }
    return await r.json().catch(() => ({ error: 'HTTP ' + r.status }))
  } catch { waitAndReload(); return { error: 'Der Spielwerk-Dienst antwortet nicht. Starte Spielwerk mit Doppelklick neu.' } }
}
// Dienst neu gestartet (neuer Schlüssel) oder kurz weg: warten, bis er antwortet, dann Seite neu laden.
let waiting = false
function waitAndReload() {
  if (waiting) return; waiting = true
  const tick = async () => { try { if ((await fetch('/api/ping')).ok) { saveDraft(); window.__hotSnapshot?.(); return location.reload() } } catch { } setTimeout(tick, 2000) }
  setTimeout(tick, 1500)
}
function saveDraft() { try { const v = document.getElementById('chatIn')?.value; if (v) sessionStorage.setItem(DRAFT, v) } catch { } }

// ---------- kleine Helfer ----------
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const mmss = s => { s = Math.max(0, Math.round(s)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}` }
const kb = n => n < 1024 ? `${n} Zeichen` : `${(n / 1024).toFixed(n < 10240 ? 1 : 0)} KB`
// Sehr kleines Markdown: Absätze, Listen, **fett**, `code`, ```Blöcke``` – sicher über DOM statt innerHTML.
function inline(el, text) {
  for (const part of text.split(/(\*\*[^*]+\*\*|`[^`]+`)/)) {
    if (!part) continue
    if (part.startsWith('**') && part.endsWith('**')) el.append(h('strong', null, part.slice(2, -2)))
    else if (part.startsWith('`') && part.endsWith('`')) el.append(h('code', null, part.slice(1, -1)))
    else el.append(part)
  }
}
function markdown(text) {
  const box = h('div', 'md'); let list = null, code = null
  for (const line of text.split('\n')) {
    if (line.trim().startsWith('```')) { if (code) { box.append(code); code = null } else code = h('pre'); continue }
    if (code) { code.textContent += (code.textContent ? '\n' : '') + line; continue }
    const li = line.match(/^\s*(?:[-*•]|\d+[.)])\s+(.*)/)
    if (li) { if (!list) { list = h(/^\s*\d/.test(line) ? 'ol' : 'ul'); box.append(list) } const item = h('li'); inline(item, li[1]); list.append(item); continue }
    list = null
    if (!line.trim()) continue
    const hd = line.match(/^#{1,4}\s+(.*)/)
    const p = h(hd ? 'h4' : 'p'); inline(p, hd ? hd[1] : line); box.append(p)
  }
  if (code) box.append(code)
  return box
}

export function startChat() {
  if (!TOKEN) return
  const app = document.getElementById('app')
  app.classList.add('local')
  const el = h('aside', 'chat'); el.id = 'chat'; el.setAttribute('aria-label', 'Chat mit Claude')
  el.innerHTML = `
    <div class="chat-head">
      <div class="who"><b>Claude</b><span id="chatState" class="state"></span></div>
      <button id="chatNew" class="ghost sm" title="Neues Gespräch beginnen. Das Spiel bleibt, wie es ist.">Neu</button>
      <button id="chatSave" class="ghost sm strong" title="Speichern und auf GitHub hochladen">Speichern</button>
    </div>
    <div class="power" role="group" aria-label="Rechenkraft">
      <label class="pick" title="Standard: wie in Claude Code eingestellt. Sonnet: schnell. Opus: am stärksten, für große Umbauten. Haiku: sehr schnell, für Kleinigkeiten."><span>Modell</span><select id="chatModel"></select></label>
      <label class="pick" title="Wie gründlich Claude nachdenkt. Höher = bessere Ergebnisse bei schweren Aufgaben, dauert länger und braucht mehr von deinem Limit."><span>Denken</span><select id="chatEffort"></select></label>
      <button id="chatUltra" class="ultra" type="button" aria-pressed="false" title="Ultracode: Claude verteilt große Aufgaben auf mehrere Agenten (Entwürfe vergleichen, parallel bauen, gegenprüfen).">Ultracode</button>
    </div>
    <p id="powerHint" class="power-hint" hidden></p>
    <ol id="chatLog" class="chat-log"></ol>
    <section id="live" class="live" hidden aria-live="polite">
      <div class="tape" aria-hidden="true"></div>
      <div class="live-row"><span id="liveLabel" class="live-label">startet …</span><span id="liveTime" class="live-time">0:00</span></div>
      <div id="liveSub" class="live-sub"></div>
      <div id="liveBg" class="live-bg" hidden><span class="bg-desc"></span><span class="bg-last"></span></div>
      <div id="liveTask" class="live-task"></div>
      <div id="liveWarn" class="live-warn" hidden></div>
      <div class="live-foot"><span id="liveTotal" class="live-total"></span><button id="chatStop" class="ghost sm danger" type="button">Stopp</button></div>
    </section>
    <form id="chatForm" class="chat-form">
      <textarea id="chatIn" rows="3" placeholder="Was soll sich am Spiel ändern?" aria-label="Nachricht an Claude"></textarea>
      <div class="form-row"><span class="kbd-hint">Enter sendet · Shift+Enter neue Zeile</span><button id="chatSend" class="send" type="submit">Senden</button></div>
    </form>`
  app.append(el)
  const btn = h('button', 'ghost', 'Chat'); btn.id = 'chatBtn'; btn.setAttribute('aria-controls', 'chat')
  // Geschlossene Schublade (schmale Fenster) darf keinen Fokus bekommen.
  const drawer = matchMedia('(max-width:1240px)')
  const syncInert = () => { el.inert = drawer.matches && !el.classList.contains('open') }
  btn.onclick = () => { const o = el.classList.toggle('open'); btn.setAttribute('aria-expanded', o); syncInert(); if (o) document.getElementById('chatIn').focus() }
  drawer.addEventListener('change', syncInert)
  document.querySelector('.top').append(btn)

  const $ = id => document.getElementById(id)
  const log = $('chatLog'), input = $('chatIn')
  let busy = false, act = null, offset = 0, liveBubble = null, steps = null, models = {}, efforts = {}, ultra = false, baseTitle = document.title
  try { input.value = sessionStorage.getItem(DRAFT) || ''; sessionStorage.removeItem(DRAFT) } catch { }
  // Werte aus dem Hub („An Claude geben“): ins Feld schreiben, nicht selbst senden
  addEventListener('spielwerk:draft', e => {
    const t = String(e.detail || '').trim(); if (!t) return
    input.value = input.value.trim() ? input.value.trimEnd() + '\n\n' + t : t
    if (drawer.matches && !el.classList.contains('open')) { el.classList.add('open'); btn.setAttribute('aria-expanded', true); syncInert() }
    input.focus(); input.setSelectionRange(input.value.length, input.value.length); input.scrollTop = input.scrollHeight
  })

  // Auftrag von außen (z. B. „Einbauen lassen“ im Assets-Reiter): Joni hat ausdrücklich geklickt → direkt senden.
  // Arbeitet Claude gerade, landet er im Feld und wird nicht gesendet.
  addEventListener('spielwerk:send', async e => {
    const d = e.detail || {}, t = String(typeof d === 'string' ? d : d.text || '').trim(), done = typeof d.done === 'function' ? d.done : () => { }
    if (!t) return done('leer')
    if (drawer.matches && !el.classList.contains('open')) { el.classList.add('open'); btn.setAttribute('aria-expanded', true); syncInert() }
    if (busy) { dispatchEvent(new CustomEvent('spielwerk:draft', { detail: t })); return done('draft') }
    const r = await api('/api/chat', { text: t })
    if (r.error) { if (/arbeitet|Speichere/.test(r.error)) { dispatchEvent(new CustomEvent('spielwerk:draft', { detail: t })); return done('draft') } add({ role: 'error', text: r.error }); return done(r.error) }
    done('sent')
  })

  // Am Ende „kleben“, außer Joni hat selbst hochgescrollt (vor dem Anhängen gemessen).
  let pinned = true
  log.addEventListener('scroll', () => { pinned = log.scrollHeight - log.scrollTop - log.clientHeight < 40 })
  const powerText = o => [o.model ? models[o.model] || o.model : '', o.effort ? 'Denken ' + (efforts[o.effort] || o.effort).toLowerCase() : '', o.ultracode ? 'Ultracode' : ''].filter(Boolean).join(' · ')
  function showSettings(o) {
    $('chatModel').value = o.model || ''; $('chatEffort').value = o.effort || ''
    ultra = !!o.ultracode; $('chatUltra').setAttribute('aria-pressed', ultra)
    const heavy = o.effort === 'max' || o.effort === 'xhigh'
    const hint = ultra ? 'Ultracode an: große Aufträge werden auf mehrere Agenten verteilt. Gründlicher, dauert länger und braucht deutlich mehr von deinem Claude-Limit.'
      : heavy ? 'Hohe Denkstufe: besser bei schweren Aufgaben, aber langsamer und teurer fürs Limit.' : ''
    $('powerHint').textContent = hint; $('powerHint').hidden = !hint
  }
  const scroll = () => { if (pinned) log.scrollTop = log.scrollHeight }
  const send = async text => { const r = await api('/api/chat', { text }); if (r.error) add({ role: 'error', text: r.error }); return !r.error }

  // ---------- Einträge ----------
  function add(m) {
    if (m.role !== 'tool') steps = null
    if (m.role === 'tool') {
      if (!steps) {
        steps = h('details', 'steps'); const sum = h('summary'); sum.append(h('span', 'n'), h('span', 'last'))
        steps.append(sum, h('ol')); const li = h('li', 'm steps-wrap'); li.append(steps); log.append(li)
      }
      const row = h('li', m.denied ? 'denied' : '', m.text); steps.querySelector('ol').append(row)
      const n = steps.querySelector('ol').children.length
      steps.querySelector('.n').textContent = n === 1 ? '1 Schritt' : `${n} Schritte`
      steps.querySelector('.last').textContent = m.text
      return scroll()
    }
    if (m.role === 'claude' && liveBubble) { liveBubble.remove(); liveBubble = null }
    const li = h('li', 'm ' + m.role)
    if (m.role === 'user' && powerText(m)) { li.textContent = m.text; li.append(h('span', 'badge', powerText(m))); log.append(li); return scroll() }
    if (m.role === 'claude') li.append(markdown(m.text))
    else if (m.role === 'done') {
      li.classList.add(m.stopped ? 'stopped' : m.ok ? 'ok' : 'failed')
      const parts = [m.stopped ? `Gestoppt nach ${mmss(m.secs)}` : m.ok ? `Fertig nach ${mmss(m.secs)}` : `Abgebrochen nach ${mmss(m.secs)}`]
      if (m.agents) parts.push(m.agents === 1 ? '1 Agent' : `${m.agents} Agenten`)
      if (m.files?.length) parts.push(m.files.length === 1 ? '1 Datei geändert' : `${m.files.length} Dateien geändert`)
      li.append(h('div', 'done-line', parts.join(' – ')))
      if (m.files?.length) { const ul = h('ul', 'files'); for (const f of m.files) ul.append(h('li', null, f)); li.append(ul) }
      if (m.snap) { const b = h('button', 'ghost sm', 'Rückgängig'); b.title = 'Alle Dateien auf den Stand vor diesem Auftrag zurücksetzen'; b.onclick = () => undo(m.snap, b); li.append(b) }
    } else {
      li.textContent = m.text
      if (m.redo && m.snap) { const b = h('button', 'ghost sm', 'Doch wiederherstellen'); b.onclick = () => undo(m.snap, b); li.append(' ', b) }
      if (m.fix) { const b = h('button', 'ghost sm fix', 'Claude reparieren lassen'); b.onclick = async () => { if (busy) return; b.disabled = true; if (!(await send(m.fix))) b.disabled = false }; li.append(h('br'), b) }
    }
    log.append(li); scroll()
  }
  async function undo(snap, b) {
    if (busy || !confirm('Alle Spiel-Dateien auf diesen Stand zurücksetzen?')) return
    b.disabled = true; b.dataset.used = '1'; const r = await api('/api/undo', { snap }); if (r.error) { add({ role: 'error', text: r.error }); b.disabled = false; b.dataset.used = '' }
  }
  function empty() {
    const li = h('li', 'm welcome')
    li.append(h('p', null, 'Beschreib, was sich am Spiel ändern soll. Claude arbeitet direkt in deinem Repo, die Vorschau lädt danach neu.'))
    const row = h('div', 'suggest')
    for (const s of SUGGEST) { const b = h('button', 'chip', s); b.type = 'button'; b.onclick = () => { input.value = s; input.focus() }; row.append(b) }
    li.append(row); log.append(li)
  }
  function errorCard(text, fix) {
    if ([...log.querySelectorAll('.m.error')].some(e => e.dataset.k === text.slice(0, 200))) return
    add({ role: 'error', text, fix }); log.lastChild.dataset.k = text.slice(0, 200)
  }

  // ---------- Live-Anzeige ----------
  // kind: 'run' = Claude arbeitet (Live-Anzeige), 'save' / 'undo' = kurz beschäftigt
  function setBusy(v, kind = 'run') {
    busy = v; for (const id of ['chatSend', 'chatNew', 'chatSave', 'chatModel', 'chatEffort', 'chatUltra']) $(id).disabled = v
    for (const b of log.querySelectorAll('button')) b.disabled = v || b.dataset.used === '1'
    const running = v && kind === 'run'
    if (running && $('live').hidden) { $('liveBg').hidden = true; for (const id of ['liveSub', 'liveTask', 'liveTotal']) $(id).textContent = ''; $('liveLabel').textContent = 'Startet Claude …'; $('liveTime').textContent = '0:00'; $('liveWarn').hidden = true }
    $('live').hidden = !running; el.classList.toggle('busy', running); btn.classList.toggle('busy', running)
    if (!v) { act = null; if (liveBubble) { liveBubble.remove(); liveBubble = null } status() }
    else $('chatState').textContent = running ? 'arbeitet' : kind === 'save' ? 'speichert …' : 'setzt zurück …'
  }
  function showActivity(a, live) {
    act = a; offset = Date.now() - a.now
    if (live) {
      if (!liveBubble) { liveBubble = h('li', 'm claude streaming'); log.append(liveBubble) }
      liveBubble.replaceChildren(markdown(live)); scroll()
    } else if (liveBubble && live === '') { liveBubble.remove(); liveBubble = null }
    tick()
  }
  function tick() {
    if (!act) return
    const now = Date.now() - offset, phase = (now - act.since) / 1000, total = (now - act.started) / 1000, quiet = (now - act.last) / 1000
    $('liveLabel').textContent = act.label.charAt(0).toUpperCase() + act.label.slice(1)
    $('liveTime').textContent = mmss(phase)
    const sub = []
    if (act.phase === 'werkzeug' && act.bytes > 200) sub.push(`bisher ${kb(act.bytes)} geschrieben`)
    if (act.phase === 'denkt' && act.think) sub.push(`etwa ${act.think.toLocaleString('de-DE')} Denk-Tokens`)
    $('liveSub').textContent = sub.join(' ')
    $('liveTask').textContent = act.task ? 'Aufgabe: ' + act.task : ''
    $('liveTotal').textContent = `${act.steps ? (act.steps === 1 ? '1 Schritt in ' : act.steps + ' Schritte in ') : 'läuft seit '}${mmss(total)}${powerText(act) ? ' · ' + powerText(act) : ''}`
    const bg = act.bg; $('liveBg').hidden = !bg
    if (bg) {
      $('liveBg').querySelector('.bg-desc').textContent = bg.done ? `Workflow fertig – Claude wertet aus` : `Workflow: ${bg.desc} · ${act.agents === 1 ? '1 Agent' : `${act.agents || 0} Agenten`} · ${mmss((now - bg.started) / 1000)}`
      $('liveBg').querySelector('.bg-last').textContent = bg.done ? '' : bg.last
    }
    const w = $('liveWarn')
    const at = act.limit?.resetsAt ? new Date(act.limit.resetsAt).toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' }) : ''
    if (act.limit?.status === 'rejected') { w.hidden = false; w.textContent = `Dein Claude-Limit ist erreicht${at ? `, wieder frei um ${at}` : ''}.` }
    else if (act.limit) { w.hidden = false; w.textContent = `Dein Claude-Limit ist bald erreicht${at ? ` (setzt sich um ${at} zurück)` : ''}. Claude arbeitet weiter.` }
    else if (quiet > 90) { w.hidden = false; w.textContent = `Seit ${mmss(quiet)} keine Rückmeldung von Claude. Bei großen Schritten ist das normal. Wenn es weiter hängt, drück Stopp und teil die Aufgabe auf.` }
    else w.hidden = true
  }
  setInterval(tick, 1000)

  async function status() {
    if (busy) return
    const s = await api('/api/status')
    if (!busy && s.branch) { $('chatState').textContent = `${s.changes ? `${s.changes} ungespeichert · ` : ''}${s.branch}`; $('chatState').title = `Zweig ${s.branch}` }
  }

  // ---------- Verbindung ----------
  function connect() {
    const es = new EventSource('/api/events?t=' + TOKEN)
    es.onmessage = e => {
      const ev = JSON.parse(e.data)
      dispatchEvent(new CustomEvent('spielwerk:server', { detail: ev }))
      if (ev.type === 'hello') {
        log.textContent = ''; steps = null; liveBubble = null
        models = ev.models || {}; efforts = ev.efforts || {}
        const opts = (sel, map) => $(sel).replaceChildren(...Object.entries(map).map(([k, v]) => { const o = h('option', null, v); o.value = k; return o }))
        opts('chatModel', models); opts('chatEffort', efforts); showSettings(ev)
        if (!ev.history.length) empty()
        ev.history.forEach(add); setBusy(ev.busy, ev.kind || 'run'); pinned = true; log.scrollTop = log.scrollHeight
        if (ev.activity) showActivity(ev.activity, ev.live)
        if (ev.build && !ev.build.ok && ev.build.err !== 'noch nicht gebaut') errorCard('Das Spiel lässt sich gerade nicht bauen:\n' + ev.build.err, 'Der Bau ist fehlgeschlagen. Bitte repariere das:\n' + ev.build.err)
        if (ev.watchOk === false) add({ role: 'error', text: 'Automatisches Neuladen geht nicht (Node.js zu alt?). Lade die Seite nach Änderungen selbst neu.' })
      } else if (ev.type === 'msg') { add(ev.m); if (ev.m.role === 'done' && document.hidden) document.title = '✓ Fertig – ' + baseTitle }
      else if (ev.type === 'busy') setBusy(ev.v, ev.kind)
      else if (ev.type === 'activity') { if (busy) showActivity(ev.a, ev.live) }
      else if (ev.type === 'settings') showSettings(ev)
      else if (ev.type === 'build' && !ev.ok) errorCard('Das Spiel lässt sich gerade nicht bauen. Die Vorschau zeigt den letzten guten Stand:\n' + ev.err, 'Der Bau ist fehlgeschlagen. Bitte repariere das:\n' + ev.err)
      else if (ev.type === 'reload') { saveDraft(); window.__hotSnapshot?.(); location.reload() }
    }
    es.onerror = () => { $('chatState').textContent = 'Verbindung weg, warte …'; if (es.readyState === EventSource.CLOSED) waitAndReload() }
  }
  document.addEventListener('visibilitychange', () => { if (!document.hidden) document.title = baseTitle })

  // Fehler im Spiel selbst: als Karte zeigen, mit „reparieren lassen“.
  // Höchstens eine Karte für Laufzeitfehler; weitere zählen nur hoch.
  let errCard = null, errCount = 0
  const gameError = msg => {
    if (!msg || /ResizeObserver/i.test(msg)) return
    msg = String(msg).slice(0, 1500)
    if (errCard?.isConnected) { errCount++; errCard.querySelector('.more').textContent = `(+${errCount} weitere Fehler seitdem)`; return }
    errCount = 0
    add({ role: 'error', text: 'Fehler beim Ausführen: ' + msg, fix: `Beim Ausführen von Spielwerk tritt dieser Fehler auf. Finde die Ursache und repariere sie:\n${msg}` })
    errCard = log.lastChild; errCard.append(h('div', 'more'))
  }
  addEventListener('error', e => gameError(e.error?.stack || e.message))
  addEventListener('unhandledrejection', e => gameError(String(e.reason?.stack || e.reason)))
  const startErr = setInterval(() => { if (window.__hub?.error) { gameError(window.__hub.error); clearInterval(startErr) } else if (window.__hub?.ready) clearInterval(startErr) }, 1000)

  // ---------- Bedienung ----------
  $('chatForm').onsubmit = async e => {
    e.preventDefault()
    const text = input.value.trim(); if (!text || busy) return
    input.value = ''
    if (!(await send(text))) input.value = text
  }
  input.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); $('chatForm').requestSubmit() } })
  $('chatStop').onclick = () => api('/api/stop', {})
  $('chatModel').onchange = e => api('/api/settings', { model: e.target.value })
  $('chatEffort').onchange = e => api('/api/settings', { effort: e.target.value })
  $('chatUltra').onclick = () => api('/api/settings', { ultracode: !ultra })
  $('chatNew').onclick = async () => { if (confirm('Neues Gespräch beginnen? Das Spiel bleibt, wie es ist.')) await api('/api/new', {}) }
  $('chatSave').onclick = async () => { $('chatState').textContent = 'speichert …'; const r = await api('/api/save', {}); if (r.error) add({ role: 'error', text: r.error }); status() }
  syncInert()
  connect()
}
