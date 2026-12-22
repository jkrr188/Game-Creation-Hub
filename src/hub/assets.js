import { mountPacks } from './packs.js'
// Assets-Reiter: freie 3D-Modelle, Strecken/Orte, Böden und Himmel mit KI-Suche finden (Sketchfab, Poly Haven, ambientCG)
// und von Claude einbauen lassen – Böden und Himmel auch „Sofort anwenden“ (live, ohne Claude).
// Geht nur über den lokalen Dienst; die Seite lädt nie direkt von fremden Seiten (Bilder über /api/assets/thumb).
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const $ = id => document.getElementById(id)
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const SOURCES = { sketchfab: 'Sketchfab', polyhaven: 'Poly Haven', ambientcg: 'ambientCG' }
// Kategorien (gleiche IDs wie im Dienst, tools/asset-search.mjs)
const CATS = [['all', 'Alles'], ['vehicles', 'Fahrzeuge'], ['characters', 'Figuren'], ['weapons', 'Waffen'], ['places', 'Strecken & Orte'], ['props', 'Requisiten'], ['ground', 'Böden'], ['sky', 'Himmel']]
const KIND_NAME = { model: 'Modell', world: 'Ort', ground: 'Boden', sky: 'Himmel' }
const COUNT = { model: ['freies Modell', 'freie Modelle'], world: ['freier Ort', 'freie Orte'], ground: ['freier Boden', 'freie Böden'], sky: ['freier Himmel', 'freie Himmel'] }
const IDEAS = {
  vehicles: ['Sportwagen', 'Pickup', 'Motorrad', 'Kart'], characters: ['Fahrer', 'Zuschauer', 'Soldat', 'Roboter'], weapons: ['Gewehr', 'Pistole', 'Zielfernrohr', 'Schalldämpfer'],
  places: ['Drift-Platz', 'Rennstrecke', 'Parkplatz', 'Industriehof'], props: ['Fass', 'Pylone', 'Reifenstapel', 'Container'],
  ground: ['Asphalt', 'Schotter', 'Erde', 'Gras'], sky: ['Sonnenuntergang', 'Bewölkt', 'Klarer Himmel', 'Nacht'],
}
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

export function mountAssets({ slug, game, live }) {
  const moto = game.runtime === 'moto'
  // Vorschläge: game.assetIdeas als Liste (= Alles) oder je Kategorie { all: [...], places: [...] }
  const gi = game.assetIdeas
  const ideasFor = c => {
    const own = Array.isArray(gi) ? (c === 'all' ? gi : null) : gi && typeof gi === 'object' ? gi[c] : null
    return (Array.isArray(own) && own.length ? own : IDEAS[c] || []).slice(0, 4)
  }
  let cat = 'all'
  const setPlaceholder = () => { const ideas = ideasFor(cat); $('findQ').placeholder = ideas.length ? `z. B. ${ideas.slice(0, 3).join(', ')} …` : 'z. B. Auto, Fass, Baum …' }
  setPlaceholder()
  if (!TOKEN) {
    $('findOff').hidden = false; $('findForm').hidden = true; $('findIdeas').hidden = true; $('findCats').hidden = true
    return
  }
  $('sysModels').hidden = false
  const packs = mountPacks(slug, call, fmtMB)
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
  function renderIdeas() {
    $('findIdeas').textContent = ''
    for (const t of ideasFor(cat)) {
      const b = h('button', 'fchip', t); b.type = 'button'
      b.onclick = () => { $('findQ').value = t; search() }
      $('findIdeas').append(b)
    }
  }
  // Kategorie-Leiste: steuert KI-Suchwörter und Quellen (Böden: Poly Haven + ambientCG, Himmel: Poly-Haven-HDRIs)
  for (const [k, label] of CATS) {
    const b = h('button', 'fchip cat', label); b.type = 'button'; b.dataset.cat = k; b.setAttribute('aria-pressed', k === cat)
    b.onclick = () => {
      if (cat === k) return
      cat = k; for (const x of $('findCats').children) x.setAttribute('aria-pressed', x === b)
      renderIdeas(); setPlaceholder()
      if ($('findQ').value.trim() && (results.length || searching)) search()
    }
    $('findCats').append(b)
  }
  renderIdeas()
  $('findForm').onsubmit = e => { e.preventDefault(); search() }

  function skeletons() {
    const ul = $('findGrid'); ul.textContent = ''; ul.setAttribute('aria-busy', 'true')
    for (let i = 0; i < 6; i++) { const li = h('li', 'skel'); li.setAttribute('aria-hidden', 'true'); li.append(h('span', 'sk-img'), h('span', 'sk-l'), h('span', 'sk-l short')); ul.append(li) }
  }
  async function search() {
    const q = $('findQ').value.trim()
    if (!q) { setStatus('Gib einen Begriff ein, z. B. ' + (ideasFor(cat)[0] || 'Motorrad') + '.'); return $('findQ').focus() }
    const my = ++searching
    $('findGo').disabled = true; $('findNote').hidden = false; $('findNote').classList.add('wait')
    $('findNote').replaceChildren(h('b', null, 'KI überlegt'), ` was zu „${q}“ passt …`)
    setStatus('Suche läuft …'); skeletons()
    const r = await call('/api/assets/search', { q, game: slug, category: cat })
    if (my !== searching) return
    $('findGo').disabled = false; $('findNote').classList.remove('wait'); $('findGrid').removeAttribute('aria-busy')
    if (r.error) { $('findNote').hidden = true; $('findGrid').textContent = ''; setStatus(r.error, true); return }
    const note = $('findNote'); note.textContent = ''
    note.append(h('b', null, r.ai ? 'KI sucht nach: ' : 'Sucht nach: '), r.queries.join(' · '))
    if (r.note) note.append(h('span', 'why', r.note))
    results = r.results
    const okP = r.providers.filter(p => p.ok), badP = r.providers.filter(p => !p.ok)
    const words = COUNT[r.kind] || COUNT.model
    const count = results.length === 1 ? `1 ${words[0]}` : `${results.length} ${words[1]}`
    if (!okP.length) setStatus(`Keine Verbindung zu ${badP.map(p => p.name).join(' und ')}. Internet prüfen und nochmal auf Suchen drücken.`, true)
    else if (!badP.length) setStatus(`${results.length ? count : 'Nichts Freies gefunden – probier ein anderes Wort'} · ${okP.map(p => `${p.name}: ${p.count}`).join(' · ')}`)
    else setStatus(`${count} · ${okP.map(p => `${p.name}: ${p.count}`).join(' · ')} (${badP.map(p => p.name).join(' und ')} gerade nicht erreichbar, evtl. fehlen Treffer)`, !results.length)
    renderGrid()
  }
  function renderGrid() {
    const ul = $('findGrid'); ul.textContent = ''
    results.forEach((m, i) => {
      const li = h('li'), b = h('button', 'mcard'); b.type = 'button'; b.dataset.i = i
      const kind = m.kind || 'model'
      b.setAttribute('aria-label', `${KIND_NAME[kind]}: ${m.name} von ${m.author}, ${m.license}, ${SOURCES[m.source]}${m.faces ? ', ' + fmtFaces(m.faces) : ''}`)
      const fig = h('span', 'mthumb')
      if (m.thumb) { const img = h('img'); img.alt = ''; img.loading = 'lazy'; img.decoding = 'async'; img.src = thumbUrl(m.thumb); img.onerror = () => img.remove(); fig.append(img) }
      fig.append(h('span', 'lic ' + m.lic, m.lic === 'cc0' ? 'CC0' : 'CC-BY'), h('span', 'kind k-' + kind, KIND_NAME[kind]), h('span', 'src', SOURCES[m.source]))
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
    row('Art', KIND_NAME[m.kind || 'model']); row('Von', m.author); row('Lizenz', lic); row('Quelle', SOURCES[m.source]); row('Größe', [fmtFaces(m.faces), fmtMB(m.size)].filter(Boolean).join(' · '))
    const ext = h('a', 'md-ext', `Auf ${SOURCES[m.source]} ansehen`); ext.href = m.url; ext.target = '_blank'; ext.rel = 'noopener noreferrer'
    body.append(name, dl, ext)
    packs.offer(body, m)
    if (m.lic === 'by') body.append(h('p', 'small', 'CC-BY: Der Name des Autors kommt automatisch in CREDITS.md.'))
    const kind = m.kind || 'model', quick = (kind === 'ground' || kind === 'sky') && !!live
    if (kind === 'world') body.append(h('p', 'small md-hint', moto ? 'Motocross: Orte kommen als Deko neben die Strecke (ohne Kollision). Eine ganze Modell-Strecke zum Fahren gibt es fürs Motorrad noch nicht.' : 'Das Auto fährt dann auf diesem Modell (Kollision aus den Flächen). Sehr große Modelle (über 300 k Dreiecke) gehen nicht.'))
    // Motocross-Boden: Fahrbahn oder Gelände?
    let target = 'ground'
    if (kind === 'ground' && moto) {
      target = 'track'
      const lab = h('p', 'md-lab', 'Wohin?'), seg = h('div', 'filters md-where'); seg.setAttribute('role', 'group'); seg.setAttribute('aria-label', 'Wohin mit dem Boden?')
      for (const [k, t] of [['track', 'Fahrbahn'], ['ground', 'Gelände']]) {
        const b = h('button', 'fchip', t); b.type = 'button'; b.dataset.k = k; b.setAttribute('aria-pressed', k === target)
        b.onclick = () => { if (applied && applied.target !== k) return; target = k; for (const x of seg.children) x.setAttribute('aria-pressed', x === b) }
        seg.append(b)
      }
      body.append(lab, seg)
    }
    const forLab = h('label', 'md-lab', 'Wofür?'); forLab.htmlFor = 'mdFor'
    const forIn = h('input', 'md-for'); forIn.id = 'mdFor'; forIn.type = 'text'; forIn.maxLength = 300
    forIn.placeholder = { world: moto ? 'z. B. als Kulisse neben der Startgeraden' : 'z. B. als Drift-Platz für mein Auto', ground: moto ? 'z. B. als matschige Fahrbahn' : 'z. B. als Boden der Arena', sky: 'z. B. Abendstimmung' }[kind] || (moto ? 'z. B. als mein Motorrad' : 'z. B. als mein Auto')
    const now = h('button', 'go wide', 'Sofort anwenden'); now.type = 'button'
    const go = h('button', quick ? 'ghost sm' : 'go wide', 'Einbauen lassen'); go.type = 'button'
    const dl2 = h('button', 'ghost sm', 'Nur herunterladen'); dl2.type = 'button'
    const msg = h('p', 'md-msg'); msg.setAttribute('role', 'status'); msg.setAttribute('aria-live', 'polite')
    const keepRow = h('div', 'md-keep'); keepRow.hidden = true
    const keep = h('button', 'go', 'Behalten'); keep.type = 'button'
    const undo = h('button', 'ghost sm', 'Zurücknehmen'); undo.type = 'button'
    keepRow.append(keep, undo)
    const setup = h('div')
    const needToken = () => m.source === 'sketchfab' && !hasToken
    const key = m.source + ':' + m.id
    let sent = false, saved = null, applied = null // saved = Ergebnis des Downloads, applied = live im Spiel
    const sync = () => {
      setup.textContent = ''; if (needToken()) setup.append(tokenBox(sync))
      const busyOther = importing && importing.key !== key
      go.disabled = sent || needToken() || !!importing; dl2.disabled = needToken() || !!importing; now.disabled = !!importing || !!applied
      back.disabled = !!importing; hint.textContent = importing ? 'Lädt noch …' : 'Esc schließt'
      if (busyOther && !msg.textContent) { msg.className = 'md-msg busy'; msg.textContent = `Gerade wird „${importing.name}“ geladen – danach geht's hier weiter.` }
    }
    forIn.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); (quick ? now : go).click() } })
    const tell = (text, onDone) => window.dispatchEvent(new CustomEvent('spielwerk:send', { detail: { text, typ: 'look', done: onDone } }))
    const credit = r => `„${r.name}“, ${r.license} von ${r.author}`
    const specLine = r => kind === 'sky' ? `world.sky: { hdri: '${r.file}', intensity: 1, background: true }`
      : kind === 'ground' ? (target === 'track' ? `track.surface: { texture: '${r.file}', tile: 4 }` : `world.ground: { texture: '${r.file}', tile: 4 }`)
        : kind === 'world' ? (moto ? `world.scenery: [{ url: '${r.file}', size: 40, along: 120, side: 30 }]` : `world.model: { url: '${r.file}', size: 120, collide: true }`) : ''
    function orderText(r) {
      const what = forIn.value.trim() || 'such dir einen passenden Platz aus'
      if (kind === 'world') return moto
        ? `Bau den Ort ${r.path} (${credit(r)}) als Deko ins Motocross-Spiel ein: ${what}. Im Spec ${specLine(r)} (along = Meter entlang der Strecke, side = Meter seitlich, ohne Kollision). Eine ganze Modell-Strecke zum Fahren gibt es fürs Motorrad nicht.`
        : `Bau die Strecke/den Ort ${r.path} (${credit(r)}) ins Spiel ein: ${what}. Im Spec ${specLine(r)} – das Auto fährt dann auf dem Modell. Größe (size in Metern), rotateY, y und bei Bedarf spawn: [x, y, z] passend setzen; walls: true nur, wenn die Arena-Mauern bleiben sollen.`
      if (kind === 'ground' && target === 'ground' && live?.onModel?.()) return `Nimm den Boden ${r.file} (${credit(r)}) für: ${what}. Achtung: Das Spiel fährt gerade auf einer Modell-Strecke (world.model) – world.ground wirkt dort nicht, der Boden kommt aus dem Modell. Schlag Joni kurz vor, was stattdessen geht (z. B. world.model weglassen oder collide: false), statt world.ground einzutragen.`
      if (kind === 'ground') return `Nimm den Boden ${r.file} (${credit(r)}) für: ${what}. Im Spec ${specLine(r)} (tile = Meter je Kachel).`
      if (kind === 'sky') return `Nimm den Himmel ${r.path} (${credit(r)}) für: ${what}. Im Spec ${specLine(r)}.`
      return `Bau das Modell ${r.path} (${credit(r)}) ins Spiel ein: ${what}. Nutze loadModel aus src/kit/assets.js oder im Spec model: '${r.file}' (bike.model / player.model).`
    }
    // Herunterladen (einmal pro Detailansicht), dann je nach Knopf weiter
    async function fetchIt() {
      if (saved) return saved
      importing = { key, name: m.name }; sync()
      msg.className = 'md-msg busy'; msg.textContent = 'Lädt herunter …'
      const steps = { 'prüft Lizenz': 'Prüft die Lizenz …', 'lädt herunter': 'Lädt herunter …', entpackt: 'Entpackt …' }
      const prog = e => { const ev = e.detail; if (ev?.type === 'import' && steps[ev.state] && msg.classList.contains('busy')) msg.textContent = steps[ev.state] }
      addEventListener('spielwerk:server', prog)
      const r = await call('/api/assets/import', { source: m.source, id: m.id, game: slug, name: m.name, kind })
      removeEventListener('spielwerk:server', prog)
      importing = null
      if (r.error) { msg.className = 'md-msg err'; msg.textContent = r.error; if (r.needToken) { hasToken = false; renderSys() } sync(); return null }
      packs.refresh()
      saved = r; msg.className = 'md-msg ok'; msg.textContent = `Gespeichert: ${r.path}`
      return r
    }
    async function doImport(build) {
      if (importing) return
      const r = await fetchIt(); if (!r) return
      if (build) {
        sent = true; go.textContent = 'An Claude geschickt ✓'
        tell(orderText(r), res => {
          if (res === 'sent') msg.textContent = 'Gespeichert und an Claude geschickt. Claude baut es jetzt ein.'
          else if (res === 'draft') { msg.textContent = 'Gespeichert. Claude arbeitet gerade – der Auftrag steht im Chat-Feld, schick ihn danach ab.'; go.textContent = 'Steht im Chat-Feld' }
          else { msg.className = 'md-msg err'; msg.textContent = 'Gespeichert, aber der Chat ging nicht: ' + res; sent = false; go.textContent = 'Einbauen lassen' }
          sync()
        })
      }
      sync()
    }
    // Sofort anwenden: ohne Claude live ins laufende Spiel; „Behalten“ schickt Claude die eine Spec-Zeile
    now.onclick = async () => {
      if (importing || applied) return
      const r = await fetchIt(); if (!r) return sync()
      msg.className = 'md-msg busy'; msg.textContent = 'Wird angewendet …'
      try { await live.apply(kind, r.file, target) } catch (e) { msg.className = 'md-msg err'; msg.textContent = 'Anwenden ging nicht: ' + (e?.message || e); return sync() }
      applied = { target }
      msg.className = 'md-msg ok'; msg.textContent = 'Läuft jetzt im Spiel – nur vorläufig. „Behalten“ trägt es fest ins Spiel ein.'
      keepRow.hidden = false; sync()
    }
    undo.onclick = async () => {
      if (!applied) return
      try { await live.revert(kind, applied.target) } catch { }
      applied = null; keepRow.hidden = true; msg.className = 'md-msg'; msg.textContent = 'Zurückgenommen.'; sync()
    }
    keep.onclick = () => {
      if (!saved || keep.disabled) return
      keep.disabled = true; undo.disabled = true
      const what = { sky: 'diesen Himmel', ground: target === 'track' ? 'diese Fahrbahn' : 'diesen Boden' }[kind]
      tell(`Trag ${what} fest in games/${slug}/game.js ein: ${specLine(saved)} (${credit(saved)}). Sonst nichts ändern.`, res => {
        if (res === 'sent') { msg.className = 'md-msg ok'; msg.textContent = 'Behalten – Claude trägt es fest ein.' }
        else if (res === 'draft') { msg.className = 'md-msg ok'; msg.textContent = 'Claude arbeitet gerade – die Zeile steht im Chat-Feld, schick sie danach ab.' }
        else { msg.className = 'md-msg err'; msg.textContent = 'Der Chat ging nicht: ' + res; keep.disabled = false; undo.disabled = false }
      })
    }
    go.onclick = () => doImport(true); dl2.onclick = () => doImport(false)
    const btns = h('div', 'md-btns')
    if (quick) btns.append(now, go, dl2); else btns.append(go, dl2)
    body.append(setup, forLab, forIn, btns, msg, keepRow)
    d.append(fig, body)
    sync()
    $('assetsMain').hidden = true; d.hidden = false; d.scrollTop = 0
    name.focus()
  }
  $('assetDetail').addEventListener('keydown', e => { if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closeDetail() } })
}
