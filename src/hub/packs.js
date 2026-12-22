// Download-Wunschliste pro Spiel. Erst beim Klick auf Laden werden Dateien angefordert.
export function mountPacks(slug, call, fmtMB) {
  const key = 'spielwerk-pack:' + slug
  const panel = document.createElement('details')
  panel.className = 'packs'
  panel.innerHTML = `<summary>Download-Paket und Speicher</summary>
    <div class="queue"></div><button class="btn sm">Paket laden</button>
    <p role="status"></p><strong></strong><div class="installed"></div>`
  document.querySelector('#findTitle').after(panel)
  const $ = sel => panel.querySelector(sel)
  const queue = $('.queue'), installed = $('.installed'), run = $('button'), msg = $('p')
  let pending = [], busy = false, stop = false, version = 0
  try {
    const saved = JSON.parse(localStorage.getItem(key))
    if (Array.isArray(saved)) pending = saved.filter(item => item && typeof item.name === 'string').slice(0, 20)
  } catch { /* ohne Speicher nur für diese Sitzung */ }
  const same = (a, b) => a.source === b.source && a.id === b.id && a.kind === b.kind
  function line(parent, item, label, action) {
    const row = document.createElement('div'), text = document.createElement('span'), b = document.createElement('button')
    text.textContent = [item.name, item.license, item.author, fmtMB(item.bytes || item.size)].filter(Boolean).join(' · ')
    b.type = 'button'; b.className = 'ghost sm'; b.textContent = label; b.onclick = action
    row.append(text, b); parent.append(row)
    return b
  }
  function render() {
    try { localStorage.setItem(key, JSON.stringify(pending)) } catch { msg.textContent = 'Liste nur für diese Sitzung verfügbar.' }
    $('summary').textContent = 'Download-Paket (' + pending.length + ') und Speicher'
    queue.replaceChildren()
    if (!pending.length) queue.textContent = 'Öffne einen Suchtreffer und wähle „Ins Paket“.'
    for (const item of pending) line(queue, item, 'Entfernen', () => {
      pending = pending.filter(x => x !== item); render()
    }).disabled = busy
    run.disabled = !busy && !pending.length
    run.textContent = busy ? 'Nach aktueller Datei stoppen' : 'Paket laden'
  }
  async function refresh() {
    const request = ++version
    const data = await call('/api/assets/inventory?game=' + encodeURIComponent(slug))
    if (request !== version) return
    installed.replaceChildren()
    if (!data.items) { $('strong').textContent = data.error || 'Keine Speicherinformation'; return }
    const sum = data.items.reduce((s, item) => s + item.bytes, 0)
    $('strong').textContent = data.items.length + ' Downloads · ' + (fmtMB(sum) || '0 KB')
    for (const item of data.items) line(installed, item, 'Entwurf', () => {
      dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: 'Verwende das lokale Asset aus games/' + slug + '/assets/' + item.folder + '/. Prüfe herkunft.json für Datei und Lizenz.', typ: 'look' } }))
    })
    return data.items
  }
  panel.ontoggle = () => { if (panel.open) refresh() }
  run.onclick = async () => {
    if (busy) { stop = true; msg.textContent = 'Stoppt nach der laufenden Datei.'; return }
    busy = true; stop = false; render()
    try {
      const existing = await refresh()
      if (!existing) return
      for (const item of [...pending]) {
        if (stop) break
        if (!existing.some(x => same(x, item))) {
          msg.textContent = 'Lade ' + item.name + ' …'
          const r = await call('/api/assets/import', { game: slug, source: item.source, id: item.id, name: item.name, kind: item.kind })
          if (r.error) { msg.textContent = item.name + ' · ' + r.error; return }
        }
        pending = pending.filter(x => x !== item); render()
      }
      msg.textContent = pending.length ? 'Gestoppt. Restliche Dateien bleiben vorgemerkt.' : 'Paket verfügbar.'
    } finally { busy = false; render(); refresh() }
  }
  render()
  return { refresh, offer(parent, item) {
    const button = document.createElement('button')
    button.type = 'button'; button.className = 'ghost sm'
    const entry = { source: item.source, id: item.id, kind: item.kind || 'model', name: item.name, license: item.license, size: item.size }
    const sync = () => {
      const exists = pending.some(x => same(x, entry))
      button.disabled = exists || pending.length >= 20
      button.textContent = exists ? 'Im Paket ✓' : pending.length >= 20 ? 'Paket voll' : 'Ins Paket'
    }
    button.onclick = () => { pending.push(entry); panel.open = true; render(); sync() }
    sync(); parent.append(button)
  } }
}
