import { available, combine, fields, memory, read } from './modules.js'

const undo = new Map()
const fmt = (r, v) => r.options?.find(([k]) => k === v)?.[1] ??
  (typeof v === 'boolean' ? (v ? 'An' : 'Aus') : Number((v * (r.show || 1)).toFixed(3)).toLocaleString('de-DE') + (r.unit ? ' ' + r.unit : ''))

export function openWorkbench(slug, { game, runtime, rows, controls, restart, metrics, scene, playcheck }, idea, abschnitt = 0) {
  if (document.querySelector('.desk[open]')) return
  const list = available(runtime, rows)
  const box = document.createElement('dialog')
  box.className = 'desk'
  box.setAttribute('aria-labelledby', 'deskTitle')
  box.innerHTML = `
    <header><div><small>SPIELWERK &nbsp; / &nbsp; STUDIO</small><h2 id="deskTitle"></h2></div>
      <button aria-label="Schließen" class="exit">×</button></header>
    <nav aria-label="Studio"><button>Bausteine</button><button>Projekt-DNA</button><button>Technik</button></nav>
    <section>
      <label>Spielidee<input class="idea" placeholder="Beschreiben oder unten kombinieren …"></label>
      <div class="desk-grid"></div>
      <div class="review" aria-live="polite"></div>
      <footer><button class="undo">Zurücknehmen</button><button class="go">Anwenden</button></footer>
    </section>
    <section hidden><p>Diese Notizen bleiben auf diesem Gerät und werden mit jeder Nachricht zu diesem Spiel an Claude gesendet.</p>
      <form><footer><button class="go">Lokal speichern</button></footer></form>
    </section>
    <section hidden><p>Momentaufnahme der Vorschau</p><dl></dl><button class="export">Projektprofil als JSON</button>
      <button class="check-start">Start testen</button>
      <button class="glb">Szene als GLB</button>
      <div class="report"></div>
      <p>GLB für Blender, Godot oder Unreal. Statische sichtbare Geometrie mit Grundfarben. Keine Texturen, Animationen, Kollisionen oder Spiellogik. Bei Weitergabe Lizenzen in CREDITS.md beachten.</p></section>
    <div role="status"></div>`
  const $ = sel => box.querySelector(sel)
  const status = $('[role=status]')
  const add = (parent, tag, text) => {
    const node = document.createElement(tag)
    node.textContent = text
    parent.append(node)
    return node
  }
  $('h2').textContent = game.title
  $('.exit').onclick = () => box.close()
  box.onclose = () => box.remove()
  box.onkeydown = e => e.stopPropagation()
  const tabs = [...box.querySelectorAll('nav button')]
  const panels = [...box.querySelectorAll('section')]
  tabs.forEach((b, i) => { b.onclick = () => {
    panels.forEach((p, j) => { p.hidden = i !== j; tabs[j].setAttribute('aria-pressed', i === j) })
    status.textContent = ''
    if (i === 2) {
      $('dl').replaceChildren()
      for (const [label, value] of Object.entries({ Laufzeit: runtime, Grafik: metrics.backend, Bildrate: metrics.fps,
        'Bildzeit p95 (ms)': metrics.p95, Auflösung: metrics.aufloesung, Spielregler: rows.length, Quelldatei: 'games/' + slug + '/game.js' })) {
        add($('dl'), 'dt', label); add($('dl'), 'dd', value)
      }
    }
  } })
  tabs[abschnitt].click()
  const dna = memory(slug)
  for (const [key, name] of Object.entries(fields)) {
    const label = document.createElement('label')
    label.textContent = name
    const input = add(label, 'textarea', '')
    input.name = key; input.maxLength = 220; input.rows = 2; input.value = dna[key] || ''
    $('form').insertBefore(label, $('form footer'))
  }
  $('form').onsubmit = e => {
    e.preventDefault()
    const values = Object.fromEntries([...new FormData(e.target)].map(([k, v]) => [k, v.trim()]))
    try {
      localStorage.setItem('spielwerk-dna:' + slug, JSON.stringify(values))
      status.textContent = 'Projekt-DNA gespeichert.'
    } catch { status.textContent = 'Lokaler Speicher ist nicht verfügbar.' }
  }
  $('.check-start').onclick = async () => {
    const area = $('.report')
    const button = $('.check-start')
    button.disabled = true
    area.textContent = 'Simuliere Start und lade die Vorschau neu …'
    try {
      const { checkStart } = await import('./playcheck.js')
      const results = await playcheck(checkStart)
      area.replaceChildren()
      for (const result of results) add(area, 'div', (result.ok ? '✓ ' : 'Prüfen · ') + result.text)
      const failures = results.filter(r => !r.ok)
      if (failures.length) {
        add(area, 'button', 'Claude-Entwurf').onclick = () => {
          box.close()
          dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: 'Prüfe die Startprobleme in ' + slug + ': ' + failures.map(r => r.text).join(', '), typ: 'fehler' } }))
        }
      }
    } catch (e) { area.textContent = e.message }
    finally { button.disabled = false }
  }
  $('.glb').onclick = async () => {
    $('.glb').disabled = true
    status.textContent = 'Geometrie wird gesammelt …'
    try {
      const { exportScene } = await import('./scene-export.js')
      status.textContent = await exportScene(scene(), slug)
    } catch (e) { status.textContent = 'Export fehlgeschlagen. ' + e.message }
    finally { $('.glb').disabled = false }
  }
  $('.export').onclick = () => {
    const profile = { version: 1, slug, title: game.title, runtime, style: game.style, dna: memory(slug),
      values: Object.fromEntries(rows.map(r => [r.key, read(game, r.key)])) }
    const a = document.createElement('a')
    a.href = URL.createObjectURL(new Blob([JSON.stringify(profile, null, 2)], { type: 'application/json' }))
    a.download = slug + '.json'; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 5000)
  }
  const row = key => rows.find(r => r.key === key)
  const selected = new Set()
  const cards = list.map(([name, , values], i) => {
    const b = add($('.desk-grid'), 'button', '')
    add(b, 'strong', name)
    add(b, 'span', Object.entries(values).map(([k, v]) => row(k).label + ' ' + fmt(row(k), v)).join(' · '))
    b.onclick = () => { if (selected.has(i)) selected.delete(i); else selected.add(i); review() }
    return b
  })
  const plan = () => combine([...selected].map(i => list[i]))
  const changed = values => Object.entries(values).filter(([k, v]) => read(game, k) !== v)
  function review() {
    cards.forEach((b, i) => b.setAttribute('aria-pressed', selected.has(i)))
    const { values, conflicts } = plan()
    const diff = changed(values)
    const area = $('.review')
    area.replaceChildren()
    const blocked = !controls()?.apply || controls().comparing
    const restartNeeded = diff.some(([k]) => row(k).restart)
    $('.go').disabled = blocked || !!conflicts.length || !diff.length
    $('.go').textContent = restartNeeded ? 'Anwenden und neu starten' : 'Live anwenden'
    $('.undo').disabled = blocked || !undo.has(slug)
    $('.undo').textContent = undo.get(slug)?.some(([k]) => row(k).restart) ? 'Zurück und neu starten' : 'Zurücknehmen'
    if (blocked) area.textContent = 'Spiel laden und A/B-Vergleich beenden.'
    else if (conflicts.length) area.textContent = 'Widersprüchliche Werte für ' + conflicts.map(k => row(k).label).join(', ') + '. Wähle einen Baustein ab.'
    else if (!diff.length) area.textContent = !list.length ? 'Für dieses Spiel fehlen passende Regler.' : selected.size ? 'Die Werte sind bereits aktiv.' : 'Wähle Bausteine aus. Nur die angezeigten Werte werden geändert.'
    else for (const [k, v] of diff) {
      const r = row(k), line = add(area, 'div', r.label)
      add(line, 'strong', fmt(r, read(game, k)) + ' → ' + fmt(r, v))
    }
  }
  async function commit(entries, restore) {
    const ui = controls()
    if (!ui?.apply || ui.comparing || !entries.length) return
    if (restore) undo.delete(slug)
    else undo.set(slug, entries.map(([k]) => [k, read(game, k)]))
    for (const [k, v] of entries) ui.apply(row(k), v)
    box.close(); box.remove()
    if (entries.some(([k]) => row(k).restart)) await restart()
  }
  $('.go').onclick = () => commit(changed(plan().values), false)
  $('.undo').onclick = () => commit(undo.get(slug), true)
  $('.idea').value = idea
  $('.idea').oninput = () => {
    selected.clear()
    list.forEach(([, pattern], i) => { if (pattern.test($('.idea').value)) selected.add(i) })
    review()
  }
  $('.idea').oninput()
  document.body.append(box)
  box.showModal()
}
