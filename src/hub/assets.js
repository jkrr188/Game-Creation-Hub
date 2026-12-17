// Assets-Reiter: freie 3D-Modelle mit KI-Suche finden (Sketchfab, Poly Haven) und von Claude einbauen lassen.
// Geht nur über den lokalen Dienst; die Seite lädt nie direkt von fremden Seiten (Bilder über /api/assets/thumb).
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const $ = id => document.getElementById(id)
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const SOURCES = { sketchfab: 'Sketchfab', polyhaven: 'Poly Haven' }
const de = (x, d) => x.toFixed(d).replace(/\.0+$/, '').replace('.', ',')
const fmtFaces = n => !n ? '' : n < 1000 ? `${n} Dreiecke` : `${de(n / 1000, n < 100000 ? 1 : 0)} k Dreiecke`
const fmtMB = n => !n ? '' : n < 1048576 ? `${Math.max(1, Math.round(n / 1024))} KB` : `${de(n / 1048576, 1)} MB`

async function call(path, data, method) {
  try {
    const r = await fetch(path, { method: method || (data ? 'POST' : 'GET'), headers: { 'x-spielwerk-token': TOKEN, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
    const j = await r.json().catch(() => ({ error: 'HTTP ' + r.status }))
    return r.ok ? j : { ...j, error: j.error || 'HTTP ' + r.status }
  } catch { return { error: 'Der Spielwerk-Dienst antwortet nicht.' } }
}
const thumbUrl = u => u ? `/api/assets/thumb?t=${encodeURIComponent(TOKEN)}&u=${encodeURIComponent(u)}` : ''

export function mountAssets({ slug, game }) {
  const ideas = Array.isArray(game.assetIdeas) ? game.assetIdeas.slice(0, 4) : []
  $('findQ').placeholder = ideas.length ? `z. B. ${ideas.slice(0, 3).join(', ')} …` : 'z. B. Auto, Fass, Baum …'
  if (!TOKEN) {
    $('findOff').hidden = false; $('findForm').hidden = true; $('findIdeas').hidden = true
    return
  }
  $('sysModels').hidden = false
  let hasToken = false, results = [], opener = null, searching = 0
  let importing = null // { key, name } solange ein Modell geladen wird
  const setStatus = (text, err) => { const s = $('findStatus'); s.textContent = text; s.classList.toggle('err', !!err) }

  // ---------- Sketchfab-Token ----------
  function tokenBox(onSaved, compact) {
    const box = h('div', 'tokenbox')
    const id = 'tok' + Math.random().toString(36).slice(2, 7)
    if (!compact) box.append(h('p', null, 'Für Sketchfab brauchst du einmal ein kostenloses Konto. Den Token kopierst du von dort und fügst ihn hier ein.'))
    const link = h('a', 'tok-link', 'Token holen (sketchfab.com → Settings → Password & API)'); link.href = 'https://sketchfab.com/settings/password'; link.target = '_blank'; link.rel = 'noopener noreferrer'
    box.append(link)
    const lab = h('label', 'tok-lab', 'Sketchfab-Token'); lab.htmlFor = id
    const row = h('div', 'tok-row'), inp = h('input'); inp.type = 'password'; inp.id = id; inp.autocomplete = 'off'; inp.spellcheck = false
    const b = h('button', 'ghost sm strong', 'Speichern'); b.type = 'button'
    const msg = h('p', 'tok-msg'); msg.setAttribute('aria-live', 'polite')
    b.onclick = async () => {
      if (!inp.value.trim()) { msg.textContent = 'Bitte den Token einfügen.'; return inp.focus() }
      b.disabled = true; const r = await call('/api/assets/token', { token: inp.value.trim() }); b.disabled = false
      if (r.error) { msg.textContent = r.error; return }
      inp.value = ''; hasToken = !!r.sketchfabToken; msg.textContent = 'Gespeichert.'; renderSys(); onSaved?.()
    }
    inp.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); b.click() } })
    row.append(inp, b); box.append(lab, row, msg)
    return box
  }
  function renderSys() {
    const el = $('sysToken'); el.textContent = ''
    if (hasToken) {
      const p = h('p', 'small tok-ok', 'Token gespeichert (nur auf diesem PC). Damit lädt Spielwerk Modelle von Sketchfab.')
      const b = h('button', 'ghost sm danger', 'Entfernen'); b.type = 'button'
      b.onclick = async () => { const r = await call('/api/assets/token', null, 'DELETE'); hasToken = !!r.sketchfabToken; renderSys() }
      el.append(p, b)
    } else el.append(h('p', 'small', 'Noch kein Token. Suchen geht auch ohne, nur zum Herunterladen von Sketchfab-Modellen brauchst du ihn.'), tokenBox(null, true))
  }
  call('/api/assets/status').then(r => { hasToken = !!r.sketchfabToken; renderSys() })

  // ---------- Suche ----------
  for (const t of ideas) {
    const b = h('button', 'fchip', t); b.type = 'button'
    b.onclick = () => { $('findQ').value = t; search() }
    $('findIdeas').append(b)
  }
  $('findForm').onsubmit = e => { e.preventDefault(); search() }

  function skeletons() {
    const ul = $('findGrid'); ul.textContent = ''; ul.setAttribute('aria-busy', 'true')
    for (let i = 0; i < 6; i++) { const li = h('li', 'skel'); li.setAttribute('aria-hidden', 'true'); li.append(h('span', 'sk-img'), h('span', 'sk-l'), h('span', 'sk-l short')); ul.append(li) }
  }
  async function search() {
    const q = $('findQ').value.trim()
    if (!q) { setStatus('Gib einen Begriff ein, z. B. ' + (ideas[0] || 'Motorrad') + '.'); return $('findQ').focus() }
    const my = ++searching
    $('findGo').disabled = true; $('findNote').hidden = false; $('findNote').classList.add('wait')
    $('findNote').replaceChildren(h('b', null, 'KI überlegt'), ` was zu „${q}“ passt …`)
    setStatus('Suche läuft …'); skeletons()
    const r = await call('/api/assets/search', { q, game: slug })
    if (my !== searching) return
    $('findGo').disabled = false; $('findNote').classList.remove('wait'); $('findGrid').removeAttribute('aria-busy')
    if (r.error) { $('findNote').hidden = true; $('findGrid').textContent = ''; setStatus(r.error, true); return }
    const note = $('findNote'); note.textContent = ''
    note.append(h('b', null, r.ai ? 'KI sucht nach: ' : 'Sucht nach: '), r.queries.join(' · '))
    if (r.note) note.append(h('span', 'why', r.note))
    results = r.results
    const okP = r.providers.filter(p => p.ok), badP = r.providers.filter(p => !p.ok)
    const count = results.length === 1 ? '1 freies Modell' : `${results.length} freie Modelle`
    if (!okP.length) setStatus(`Keine Verbindung zu ${badP.map(p => p.name).join(' und ')}. Internet prüfen und nochmal auf Suchen drücken.`, true)
    else if (!badP.length) setStatus(`${results.length ? count : 'Nichts Freies gefunden – probier ein anderes Wort'} · ${okP.map(p => `${p.name}: ${p.count}`).join(' · ')}`)
    else setStatus(`${count} · ${okP.map(p => `${p.name}: ${p.count}`).join(' · ')} (${badP.map(p => p.name).join(' und ')} gerade nicht erreichbar, evtl. fehlen Treffer)`, !results.length)
    renderGrid()
  }
  function renderGrid() {
    const ul = $('findGrid'); ul.textContent = ''
    results.forEach((m, i) => {
      const li = h('li'), b = h('button', 'mcard'); b.type = 'button'; b.dataset.i = i
      b.setAttribute('aria-label', `${m.name} von ${m.author}, ${m.license}, ${SOURCES[m.source]}${m.faces ? ', ' + fmtFaces(m.faces) : ''}`)
      const fig = h('span', 'mthumb')
      if (m.thumb) { const img = h('img'); img.alt = ''; img.loading = 'lazy'; img.decoding = 'async'; img.src = thumbUrl(m.thumb); img.onerror = () => img.remove(); fig.append(img) }
      fig.append(h('span', 'lic ' + m.lic, m.lic === 'cc0' ? 'CC0' : 'CC-BY'), h('span', 'src', SOURCES[m.source]))
      b.append(fig, h('span', 'mname', m.name), h('span', 'mby', m.author))
      if (m.faces) b.append(h('span', 'mmeta', fmtFaces(m.faces)))
      b.onclick = () => openDetail(m, b)
      li.append(b); ul.append(li)
    })
  }

  // ---------- Detailansicht ----------
  function closeDetail() {
    if (importing) return // während des Ladens bleibt die Ansicht offen (Zurück ist gesperrt)
    $('assetDetail').hidden = true; $('assetDetail').textContent = ''; $('assetsMain').hidden = false
    if (opener?.isConnected) opener.focus(); opener = null
  }
  function openDetail(m, from) {
    opener = from
    const d = $('assetDetail'); d.textContent = ''
    const top = h('div', 'md-top'), back = h('button', 'ghost sm md-back', 'Zurück'); back.type = 'button'; back.onclick = closeDetail
    const hint = h('span', 'small', 'Esc schließt'); top.append(back, hint); d.append(top)
    const fig = h('div', 'md-img')
    if (m.thumb) { const img = h('img'); img.alt = `Vorschau: ${m.name}`; img.src = thumbUrl(m.thumb); fig.append(img) }
    const body = h('div', 'md-body')
    const name = h('h3', 'md-name', m.name); name.id = 'mdName'; name.tabIndex = -1
    const dl = h('dl', 'md-info')
    const row = (k, v) => { if (!v) return; dl.append(h('dt', null, k)); const dd = h('dd'); typeof v === 'string' ? dd.textContent = v : dd.append(v); dl.append(dd) }
    const lic = h('span', 'lic ' + m.lic, m.license)
    row('Von', m.author); row('Lizenz', lic); row('Quelle', SOURCES[m.source]); row('Größe', [fmtFaces(m.faces), fmtMB(m.size)].filter(Boolean).join(' · '))
    const ext = h('a', 'md-ext', `Auf ${SOURCES[m.source]} ansehen`); ext.href = m.url; ext.target = '_blank'; ext.rel = 'noopener noreferrer'
    body.append(name, dl, ext)
    if (m.lic === 'by') body.append(h('p', 'small', 'CC-BY: Der Name des Autors kommt automatisch in CREDITS.md.'))
    const forLab = h('label', 'md-lab', 'Wofür?'); forLab.htmlFor = 'mdFor'
    const forIn = h('input', 'md-for'); forIn.id = 'mdFor'; forIn.type = 'text'; forIn.placeholder = game.runtime === 'moto' ? 'z. B. als mein Motorrad' : 'z. B. als mein Auto'; forIn.maxLength = 300
    const go = h('button', 'go wide', 'Einbauen lassen'); go.type = 'button'
    const dl2 = h('button', 'ghost sm', 'Nur herunterladen'); dl2.type = 'button'
    const msg = h('p', 'md-msg'); msg.setAttribute('role', 'status'); msg.setAttribute('aria-live', 'polite')
    const setup = h('div')
    const needToken = () => m.source === 'sketchfab' && !hasToken
    const key = m.source + ':' + m.id
    let sent = false // nach erfolgreichem Auftrag an Claude nicht nochmal schicken
    const sync = () => {
      setup.textContent = ''; if (needToken()) setup.append(tokenBox(sync))
      const busyOther = importing && importing.key !== key
      go.disabled = sent || needToken() || !!importing; dl2.disabled = needToken() || !!importing
      back.disabled = !!importing; hint.textContent = importing ? 'Lädt noch …' : 'Esc schließt'
      if (busyOther && !msg.textContent) { msg.className = 'md-msg busy'; msg.textContent = `Gerade wird „${importing.name}“ geladen – danach geht's hier weiter.` }
    }
    forIn.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); go.click() } })
    async function doImport(build) {
      if (importing) return
      importing = { key, name: m.name }; sync()
      msg.className = 'md-msg busy'; msg.textContent = 'Lädt herunter …'
      const steps = { 'prüft Lizenz': 'Prüft die Lizenz …', 'lädt herunter': 'Lädt herunter …' }
      const prog = e => { const ev = e.detail; if (ev?.type === 'import' && steps[ev.state] && msg.classList.contains('busy')) msg.textContent = steps[ev.state] }
      addEventListener('spielwerk:server', prog)
      const r = await call('/api/assets/import', { source: m.source, id: m.id, game: slug, name: m.name })
      removeEventListener('spielwerk:server', prog)
      importing = null
      if (r.error) { msg.className = 'md-msg err'; msg.textContent = r.error; if (r.needToken) { hasToken = false; renderSys() } sync(); return }
      msg.className = 'md-msg ok'; msg.textContent = `Gespeichert: ${r.path}`
      if (build) {
        sent = true; go.textContent = 'An Claude geschickt ✓'
        const what = forIn.value.trim() || 'such dir einen passenden Platz aus'
        const text = `Bau das Modell ${r.path} („${r.name}“, ${r.license} von ${r.author}) ins Spiel ein: ${what}. Nutze loadModel aus src/kit/assets.js oder im Spec model: '${r.file}' (bike.model / player.model).`
        window.dispatchEvent(new CustomEvent('spielwerk:send', { detail: { text, done: res => {
          if (res === 'sent') msg.textContent = 'Gespeichert und an Claude geschickt. Claude baut es jetzt ein.'
          else if (res === 'draft') { msg.textContent = 'Gespeichert. Claude arbeitet gerade – der Auftrag steht im Chat-Feld, schick ihn danach ab.'; go.textContent = 'Steht im Chat-Feld' }
          else { msg.className = 'md-msg err'; msg.textContent = 'Gespeichert, aber der Chat ging nicht: ' + res; sent = false; go.textContent = 'Einbauen lassen' }
          sync()
        } } }))
      }
      sync()
    }
    go.onclick = () => doImport(true); dl2.onclick = () => doImport(false)
    const btns = h('div', 'md-btns'); btns.append(go, dl2)
    body.append(setup, forLab, forIn, btns, msg)
    d.append(fig, body)
    sync()
    $('assetsMain').hidden = true; d.hidden = false; d.scrollTop = 0
    name.focus()
  }
  $('assetDetail').addEventListener('keydown', e => { if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closeDetail() } })
}
