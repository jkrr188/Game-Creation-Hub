// Chat mit Claude Code – nur wenn der Hub über den lokalen Starter läuft (tools/hub-server.mjs).
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const DRAFT = 'spielwerk-draft'
async function api(path, data) {
  try {
    const r = await fetch(path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': TOKEN, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
    if (r.status === 403) { waitAndReload(); return { error: 'Spielwerk wurde neu gestartet – Seite lädt neu …' } }
    return await r.json().catch(() => ({ error: 'HTTP ' + r.status }))
  } catch { waitAndReload(); return { error: 'Spielwerk-Dienst nicht erreichbar. Läuft der Starter noch? (Doppelklick auf Spielwerk)' } }
}
// Dienst neu gestartet (neuer Schlüssel) oder kurz weg: warten, bis er antwortet, dann Seite neu laden.
let waiting = false
function waitAndReload() {
  if (waiting) return; waiting = true
  const tick = async () => { try { if ((await fetch('/api/ping')).ok) { window.__hotSnapshot?.(); return location.reload() } } catch { } setTimeout(tick, 2000) }
  setTimeout(tick, 1500)
}

export function startChat() {
  if (!TOKEN) return
  document.getElementById('app').classList.add('local')
  const el = document.createElement('aside')
  el.id = 'chat'; el.className = 'chat'; el.setAttribute('aria-label', 'Chat mit Claude')
  el.innerHTML = `
    <div class="chat-head"><b>Claude</b><span id="chatState" class="small"></span>
      <button id="chatNew" class="ghost sm" title="Neues Gespräch">Neu</button>
      <button id="chatSave" class="ghost sm" title="Speichern und auf GitHub hochladen">Speichern</button></div>
    <ol id="chatLog" class="chat-log" aria-live="polite"></ol>
    <form id="chatForm" class="chat-form">
      <textarea id="chatIn" rows="3" placeholder="Was soll sich ändern? z. B. „Mach die Gegner schneller und gib dem Auto einen Turbo-Sprung“" aria-label="Nachricht an Claude"></textarea>
      <div class="row"><button id="chatSend" class="play sm" type="submit">Senden</button><button id="chatStop" class="ghost sm" type="button" hidden>Stopp</button></div>
    </form>`
  document.getElementById('app').append(el)
  const btn = document.createElement('button'); btn.id = 'chatBtn'; btn.className = 'ghost'; btn.textContent = 'Chat'
  btn.onclick = () => el.classList.toggle('open')
  document.querySelector('.top').append(btn)

  const $ = id => document.getElementById(id)
  const log = $('chatLog'), input = $('chatIn')
  let busy = false
  try { input.value = sessionStorage.getItem(DRAFT) || ''; sessionStorage.removeItem(DRAFT) } catch { }

  function add(m) {
    const li = document.createElement('li'); li.className = 'm ' + m.role; li.textContent = m.text
    log.append(li); log.scrollTop = log.scrollHeight
  }
  function setBusy(v) {
    busy = v; $('chatSend').disabled = v; $('chatStop').hidden = !v; $('chatNew').disabled = v; $('chatSave').disabled = v
    $('chatState').textContent = v ? 'arbeitet …' : ''
    el.classList.toggle('busy', v)
  }
  async function status() { const s = await api('/api/status'); if (s.branch) $('chatState').textContent = busy ? 'arbeitet …' : `Zweig ${s.branch}${s.changes ? ` · ${s.changes} Änderungen` : ''}` }

  function connect() {
    const es = new EventSource('/api/events?t=' + TOKEN)
    es.onmessage = e => {
      const ev = JSON.parse(e.data)
      if (ev.type === 'hello') {
        log.textContent = ''
        if (!ev.history.length) add({ role: 'info', text: 'Hallo! Beschreib, was du am Spiel ändern willst. Claude arbeitet direkt in deinem Repo, die Vorschau lädt danach neu.' })
        ev.history.forEach(add); setBusy(ev.busy); if (!ev.busy) status()
        if (ev.build && !ev.build.ok && ev.build.err !== 'noch nicht gebaut') add({ role: 'error', text: 'Bau-Fehler: ' + ev.build.err })
        if (ev.watchOk === false) add({ role: 'error', text: 'Automatisches Neuladen geht nicht (Node.js zu alt?). Nach Änderungen die Seite selbst neu laden.' })
      } else if (ev.type === 'msg') add(ev.m)
      else if (ev.type === 'busy') { setBusy(ev.v); if (!ev.v) status() }
      else if (ev.type === 'build' && !ev.ok) add({ role: 'error', text: 'Bau-Fehler (Vorschau bleibt alt): ' + ev.err })
      else if (ev.type === 'reload') { try { if (input.value) sessionStorage.setItem(DRAFT, input.value) } catch { } window.__hotSnapshot?.(); location.reload() }
    }
    es.onerror = () => { $('chatState').textContent = 'Verbindung weg – warte auf Spielwerk …'; if (es.readyState === EventSource.CLOSED) waitAndReload() }
  }

  $('chatForm').onsubmit = async e => {
    e.preventDefault()
    const text = input.value.trim(); if (!text || busy) return
    const r = await api('/api/chat', { text })
    if (r.error) add({ role: 'error', text: r.error }); else input.value = ''
  }
  input.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); $('chatForm').requestSubmit() } })
  $('chatStop').onclick = () => api('/api/stop', {})
  $('chatNew').onclick = async () => { if (confirm('Neues Gespräch beginnen? Das Spiel bleibt, wie es ist.')) await api('/api/new', {}) }
  $('chatSave').onclick = async () => { $('chatState').textContent = 'speichere …'; const r = await api('/api/save', {}); if (r.error) add({ role: 'error', text: r.error }); status() }
  connect()
}
