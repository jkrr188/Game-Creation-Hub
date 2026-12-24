import { unityApi } from './unity.js'

// Neue Spiele entstehen nur noch in Unity. Grundarten: [Kennung, Name]
const GENRES = [['shooter', 'Shooter'], ['rennen', 'Rennen & Motorrad'], ['abenteuer', 'Abenteuer'], ['huepf', 'Hüpfspiel'], ['frei', 'Eigene Idee']]

export function openStudio(api, initialIdea = '') {
  const box = document.createElement('dialog')
  box.className = 'studio'
  box.setAttribute('aria-labelledby', 'studioTitle')
  box.innerHTML = `
    <form>
      <header><h2 id="studioTitle">Neues Spiel</h2><button type="button" aria-label="Schließen">×</button></header>
      <label>Titel<input name="title" maxlength="56" required autofocus placeholder="Nachtschicht"></label>
      <label>Was willst du spielen?<textarea name="idea" rows="3" maxlength="2000" placeholder="Ein schwerer Shooter bei Nacht mit einem verlassenen Labor …"></textarea></label>
      <div class="picks genres" role="group" aria-label="Art des Spiels">${GENRES.map(([id, name]) => `<button type="button" data-genre="${id}">${name}</button>`).join('')}</div>
      <p class="zeile" role="status"></p>
      <div role="alert"></div>
      <footer><button name="play">Anlegen</button><button name="develop" title="Claude baut das Spiel gründlich: Plan, Bauen, Prüfen">Mit Claude entwickeln</button></footer>
    </form>`
  document.body.append(box)
  const form = box.querySelector('form')
  const { title, idea, play, develop } = form.elements
  idea.value = initialIdea.slice(0, idea.maxLength)
  const error = box.querySelector('[role=alert]'), zeile = box.querySelector('.zeile')
  let genre = 'frei', unity = null, busy = false
  function refresh() {
    const bereit = unity?.bereit === true
    zeile.textContent = busy ? 'Spiel wird angelegt …' : !unity ? 'Unity wird gesucht …' : bereit ? 'Das Spiel entsteht in Unity und läuft in einem eigenen Fenster.' : 'Unity geht gerade nicht: ' + (unity.grund || 'noch nicht eingerichtet.')
    for (const el of form.elements) el.disabled = busy
    play.disabled = busy || !bereit
    develop.disabled = busy || !bereit || !idea.value.trim()
    for (const b of box.querySelectorAll('[data-genre]')) b.setAttribute('aria-pressed', b.dataset.genre === genre)
  }
  for (const b of box.querySelectorAll('[data-genre]')) b.onclick = () => { genre = b.dataset.genre; refresh() }
  unityApi('').then(r => { unity = Array.isArray(r.spiele) ? r : { bereit: false, grund: r.error }; refresh() })
  form.oninput = () => { error.textContent = ''; refresh() }
  box.querySelector('header button').onclick = () => box.close()
  box.onclose = () => box.remove()
  box.oncancel = e => { if (busy) e.preventDefault() }
  box.onkeydown = e => e.stopPropagation()
  form.onsubmit = async e => {
    e.preventDefault()
    if (busy) return
    const mitClaude = e.submitter === develop, name = title.value.trim(), wunsch = idea.value.trim()
    busy = true; error.textContent = ''; refresh()
    const r = await unityApi('/neu', { title: name, idea: wunsch, genre, develop: mitClaude })
    if (!r.slug) {
      busy = false; refresh()
      error.textContent = r.error || 'Das Spiel konnte nicht angelegt werden.'
      return
    }
    localStorage.setItem('spielwerk-spiel', r.slug)
    sessionStorage.setItem('sw-play', r.slug)
    if (mitClaude) {
      const art = genre === 'frei' ? '' : ` (Art: ${GENRES.find(([id]) => id === genre)[1]})`
      const text = `Entwickle das Unity-Spiel „${name}“ weiter${art}. Es hat bisher nur die Startszene. Meine Idee:\n${wunsch}`
      sessionStorage.setItem('studio-develop', JSON.stringify({ slug: r.slug, text, typ: 'neu' }))
    }
    location.reload()
  }
  refresh()
  box.showModal()
}
