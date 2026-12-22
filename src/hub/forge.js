import { available, combine, context, read } from './modules.js'

export function mountForge({ project, editor, input, launch, api }) {
  const panel = document.createElement('dialog')
  panel.className = 'desk forge'
  panel.setAttribute('aria-label', 'Versionen')
  panel.innerHTML = `
    <header><div><small class="spiel"></small><h2>Versionen</h2></div><button class="exit" aria-label="Schließen">×</button></header>
    <p>Teste einen Zwischenstand oder kehre zu einer früheren Version zurück.</p>
    <div class="versions"></div><p class="leer">Noch keine Zwischenstände. Sie entstehen, wenn du hier etwas bauen lässt.</p>
    <h3>Neuen Zwischenstand bauen</h3>
    <textarea maxlength="6000" rows="3" aria-label="Entwicklungsauftrag" placeholder="Was soll als Nächstes spielbar sein?"></textarea>
    <div class="shot" hidden><img alt="Spielsituation – zum Markieren klicken"><i hidden></i></div>
    <p class="target"></p>
    <div class="forge-row"><button class="capture">Bild aufnehmen</button><button class="mic">Diktieren</button>
    <select aria-label="Kreative Freiheit"><option value="strict">Genau nach Auftrag</option><option value="creative">Eigene Ideen erlauben</option></select></div>
    <div class="quick" hidden><p></p><button>Lokalen Patch anwenden</button></div>
    <label><input type="checkbox" class="auto"> Passende Live-Regler beim Start automatisch anwenden</label>
    <footer><button class="go">Mit Claude entwickeln</button><button class="stop">Stoppen</button><button class="resume">Weiterspielen</button></footer>
    <p class="note" role="alert"></p><strong class="status" role="status"></strong>
    <ol class="plan"></ol>`
  document.body.append(panel)
  const $ = sel => panel.querySelector(sel)
  const text = $('textarea'), note = $('.note'), shot = $('.shot')
  const call = (action, data = {}) => api('/api/forge', { action, id: project, ...data })
  const cache = 'spielwerk-forge:' + project
  const list = available(editor.runtime, editor.rows)
  let timer, pending = false, photo, marker, speech, revision = ''
  $('.spiel').textContent = editor.game.title + ' · F8'
  $('.auto').checked = localStorage.getItem('forge-auto') === '1'
  $('.auto').onchange = () => localStorage.setItem('forge-auto', $('.auto').checked ? '1' : '0')
  function proposed() {
    const plan = combine(list.filter(([, re]) => re.test(text.value)))
    const rows = editor.rows.filter(r => Object.hasOwn(plan.values, r.key) && read(editor.game, r.key) !== plan.values[r.key])
    return { ...plan, rows, safe: rows.length && !plan.conflicts.length && !rows.some(r => r.restart) }
  }
  function preview() {
    const p = proposed()
    $('.quick').hidden = !p.safe
    $('.quick p').textContent = p.rows.map(r => r.label + ' ' + read(editor.game, r.key) + ' → ' + p.values[r.key]).join(' · ')
  }
  function quick() {
    const p = proposed(), ui = editor.controls()
    if (!p.safe || !ui?.apply || ui.comparing) return
    const undo = p.rows.map(r => [r, read(editor.game, r.key)])
    for (const r of p.rows) ui.apply(r, p.values[r.key])
    note.textContent = 'Lokal angewendet. '
    const b = document.createElement('button')
    b.textContent = 'Zurücknehmen'
    b.onclick = () => {
      if (ui.comparing) return
      for (const [r, v] of undo) ui.apply(r, v)
      note.textContent = 'Zurückgenommen.'; preview()
    }
    note.append(b); preview()
  }
  $('.quick button').onclick = quick
  text.oninput = preview
  function picture(value) {
    photo = value; marker = null
    shot.hidden = !photo
    $('.shot i').hidden = true
    $('.target').textContent = photo ? 'Im Bild markieren. Bild, Position und Blickrichtung werden beim Start mitgesendet.' : ''
    $('.capture').textContent = photo ? 'Bild entfernen' : 'Bild aufnehmen'
    if (photo) $('.shot img').src = photo.image
    else $('.shot img').removeAttribute('src')
  }
  function capture() {
    try { picture(editor.capture()) } catch { note.textContent = 'Bildaufnahme nicht verfügbar.' }
  }
  $('.capture').onclick = () => photo ? picture(null) : capture()
  $('.shot img').onclick = e => {
    const rect = e.target.getBoundingClientRect()
    const x = (e.clientX - rect.left) / rect.width, y = (e.clientY - rect.top) / rect.height
    marker = photo.pick(x, y)
    const dot = $('.shot i')
    dot.hidden = false; dot.style.left = x * 100 + '%'; dot.style.top = y * 100 + '%'
    $('.target').textContent = marker.object ? marker.object + ' · ' + marker.point.join(' / ') : 'Bildposition markiert'
  }
  const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition
  $('.mic').hidden = !Recognition
  $('.mic').onclick = () => {
    if (speech) return speech.stop()
    if (!confirm('Diktat starten? Die Spracherkennung kann Sprache an den Anbieter deines Browsers übertragen.')) return
    speech = new Recognition()
    speech.lang = 'de-DE'
    speech.onresult = e => { text.value = (text.value + ' ' + e.results[0][0].transcript).trim().slice(0, 6000); preview() }
    speech.onerror = () => { note.textContent = 'Diktat nicht verfügbar. Bitte Text eingeben.' }
    speech.onend = () => { speech = null; $('.mic').textContent = 'Diktieren' }
    speech.start(); $('.mic').textContent = 'Diktat stoppen'
  }
  async function apply(v, current) {
    if (pending || !confirm('„' + v.label + '“ als Spielcode übernehmen? Der Hub prüft den Build. Das Spiel lädt neu. Lokale Regler können neue Standardwerte überdecken.')) return
    pending = true
    const result = await call('apply', { key: v.key, current })
    if (result.ok) {
      sessionStorage.setItem('spielwerk-last-patch', JSON.stringify({ id: project, key: current, current: v.key }))
      sessionStorage.setItem(cache, text.value)
      if (input.value) sessionStorage.setItem('spielwerk-draft', input.value)
      window.__hotSnapshot?.()
      location.reload()
    } else { note.textContent = result.error; pending = false; refresh() }
  }
  function show(next) {
    clearTimeout(timer)
    if (next.error) { note.textContent = next.error; return }
    $('.go').disabled = !!next.active
    $('.stop').hidden = !next.active
    launch.querySelector('span').textContent = next.active ? 'Baut · ' + next.done + ' ✓' : 'Versionen'
    launch.classList.toggle('neu', !next.active && next.versions.some(v => v.key !== next.current && v.parent)) // Punkt: es gibt frühere Stände
    $('.status').textContent = (next.message || 'Bereit') + (next.tokens ? ' · ' + next.tokens + ' Ein-/Ausgabe-Tokens' : '')
    const signature = JSON.stringify(next)
    if (revision !== signature) {
      revision = signature
      $('.plan').replaceChildren()
      for (const [i, title] of (next.plan || []).entries()) {
        const li = document.createElement('li')
        li.textContent = (i < next.done ? '✓ ' : next.active && i === next.done ? '▶ ' : '') + title
        $('.plan').append(li)
      }
      $('.versions').replaceChildren()
      for (const v of next.versions) {
        const row = document.createElement('div'), label = document.createElement('span'), b = document.createElement('button')
        label.textContent = v.label + (v.at ? ' · ' + new Date(v.at).toLocaleString('de-DE', { day: 'numeric', month: 'numeric', hour: '2-digit', minute: '2-digit' }) : '')
        b.textContent = next.current === v.key ? 'Aktiv' : 'Spielen'
        b.disabled = next.current === v.key
        b.onclick = () => apply(v, next.current)
        const inspect = document.createElement('button')
        inspect.textContent = 'Code'
        inspect.onclick = async () => {
          if (row.querySelector('pre')) return row.querySelector('pre').remove()
          const diff = await call('inspect', { key: v.key })
          const pre = document.createElement('pre')
          pre.textContent = diff.error || diff.text
          row.append(pre)
        }
        row.append(label, inspect, b); $('.versions').append(row)
      }
    }
    if (next.active) timer = setTimeout(refresh, 1200)
  }
  async function refresh() { if (!pending) show(await call('status')) }
  $('.go').onclick = async () => {
    if (pending || !text.value.trim()) return
    pending = true; note.textContent = ''
    if ($('.auto').checked) quick()
    const data = { prompt: text.value, freedom: $('select').value, context: JSON.stringify({
      project: context(project, editor), snapshot: photo?.base, marker,
    }), image: photo?.image }
    const result = await call('start', data)
    pending = false
    show(result)
    if (!result.error) { picture(null); text.value = ''; preview() }
  }
  $('.stop').onclick = async () => show(await call('stop'))
  $('.exit').onclick = $('.resume').onclick = () => panel.close()
  panel.onclose = () => speech?.stop()
  panel.onkeydown = e => e.stopPropagation()
  function open(feedback) {
    if (document.querySelector('dialog[open]')) return
    document.exitPointerLock?.()
    if (!text.value) text.value = feedback ? '' : input.value
    if (feedback) capture()
    preview(); panel.showModal(); if (feedback) text.focus(); else $('.exit').focus(); refresh()
  }
  launch.onclick = () => open(false)
  window.addEventListener('keydown', e => { if (e.key === 'F8' && !e.repeat) { e.preventDefault(); open(true) } }, true)
  text.value = sessionStorage.getItem(cache) || ''
  sessionStorage.removeItem(cache)
  const initial = sessionStorage.getItem('forge-open:' + project)
  if (initial) {
    sessionStorage.removeItem('forge-open:' + project)
    text.value = initial
    open(false)
  } else refresh()
}
