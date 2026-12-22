// Assets → „Bibliothek“: 53 eingebaute CC0-Materialien (assets/library). Klick → sofort als Boden oder
// Fahrbahn anwenden (live, ohne Claude), „Behalten“ schickt Claude die eine Spec-Zeile. Geht auch ohne lokalen Dienst.
import { LIBRARY, LIB_GROUPS, libThumb } from '../kit/materials.js'
const $ = id => document.getElementById(id)
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }

export function mountLibrary({ slug, game, live }) {
  const moto = game.runtime === 'moto', local = !!document.querySelector('meta[name=spielwerk-token]')
  let group = moto ? 'gelaende' : 'stadt', sel = null, applied = null // applied = zuletzt angewendet { id, target }
  const active = {} // target → id (Gelände und Fahrbahn können beide live sein)
  $('libCount').textContent = `${LIBRARY.length} Materialien · CC0`
  for (const [k, label] of LIB_GROUPS) {
    const b = h('button', 'fchip', label); b.type = 'button'; b.dataset.g = k; b.setAttribute('aria-pressed', k === group)
    b.onclick = () => { group = k; for (const x of $('libGroups').children) x.setAttribute('aria-pressed', x === b); render() }
    $('libGroups').append(b)
  }
  function render() {
    const ul = $('libGrid'); ul.textContent = ''
    for (const e of LIBRARY.filter(e => e.group === group)) {
      const li = h('li'), b = h('button', 'lcard'); b.type = 'button'; b.dataset.id = e.id
      b.setAttribute('aria-pressed', sel?.id === e.id); b.title = `${e.name} – ${e.authors.join(', ')}, ${e.license}`
      const img = h('img'); img.alt = ''; img.loading = 'lazy'; img.decoding = 'async'; img.src = libThumb(e.id); img.onerror = () => img.remove()
      if (Object.values(active).includes(e.id)) b.append(h('span', 'lon', 'aktiv'))
      b.append(img, h('span', 'lname', e.name))
      b.onclick = () => { sel = sel?.id === e.id ? null : e; render(); panel() }
      li.append(b); ul.append(li)
    }
  }
  const lineFor = (id, target) => target === 'track' ? `track.surface: 'lib:${id}'` : `world.ground: 'lib:${id}'`
  function panel() {
    const p = $('libPanel'); p.textContent = ''; p.hidden = !sel
    if (!sel) return
    const e = sel
    p.append(h('p', 'lp-name', e.name), h('p', 'small', `${e.authors.join(', ')} · ${e.source} · ${e.license} · Kachel ${String(e.scale).replace('.', ',')} m`))
    const msg = h('p', 'md-msg'); msg.setAttribute('role', 'status'); msg.setAttribute('aria-live', 'polite')
    const btns = h('div', 'md-btns')
    const apply = target => async () => {
      for (const b of btns.querySelectorAll('button')) b.disabled = true
      msg.className = 'md-msg busy'; msg.textContent = 'Wird angewendet …'
      try {
        await live.apply('ground', 'lib:' + e.id, target)
        applied = { id: e.id, target }; active[target] = e.id
        msg.className = 'md-msg ok'; msg.textContent = 'Läuft jetzt im Spiel – nur vorläufig.'
        keepRow.hidden = false; render()
      } catch (err) { msg.className = 'md-msg err'; msg.textContent = 'Anwenden ging nicht: ' + (err?.message || err) }
      for (const b of btns.querySelectorAll('button')) b.disabled = false
    }
    const asGround = h('button', 'go', moto ? 'Als Gelände' : 'Sofort als Boden'); asGround.type = 'button'; asGround.onclick = apply('ground')
    btns.append(asGround)
    if (moto) { const asTrack = h('button', 'go', 'Als Streckenbelag'); asTrack.type = 'button'; asTrack.onclick = apply('track'); btns.prepend(asTrack) }
    const keepRow = h('div', 'md-keep'); keepRow.hidden = !(applied && applied.id === e.id)
    const keep = h('button', 'go', 'Behalten'); keep.type = 'button'
    const undo = h('button', 'ghost sm', 'Zurücknehmen'); undo.type = 'button'
    keep.onclick = async () => {
      if (!applied) return
      const line = lineFor(applied.id, applied.target)
      if (!local) { try { await navigator.clipboard.writeText(line) } catch { } msg.className = 'md-msg ok'; msg.textContent = `Für game.js: ${line} (kopiert)`; return }
      keep.disabled = true
      window.dispatchEvent(new CustomEvent('spielwerk:send', { detail: { text: `Trag ${applied.target === 'track' ? 'diesen Streckenbelag' : 'diesen Boden'} fest in games/${slug}/game.js ein: ${line} (Bibliothek, CC0, steht schon in CREDITS.md). Sonst nichts ändern.`, typ: 'look', done: res => {
        if (res === 'sent') { msg.className = 'md-msg ok'; msg.textContent = 'Behalten – Claude trägt es fest ein.' }
        else if (res === 'draft') { msg.className = 'md-msg ok'; msg.textContent = 'Claude arbeitet gerade – die Zeile steht im Chat-Feld.' }
        else { msg.className = 'md-msg err'; msg.textContent = 'Der Chat ging nicht: ' + res; keep.disabled = false }
      } } }))
    }
    undo.onclick = async () => {
      if (!applied) return
      try { await live.revert('ground', applied.target) } catch { }
      delete active[applied.target]; applied = null; keepRow.hidden = true; msg.className = 'md-msg'; msg.textContent = 'Zurückgenommen.'; render()
    }
    keepRow.append(keep, undo)
    p.append(btns, msg, keepRow)
  }
  render()
}
