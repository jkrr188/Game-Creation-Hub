import { mountWorld } from './world-picker.js'
import { kits, plan } from './blueprints.js'
import { unityApi } from './unity.js'

// Grundarten für neue Unity-Spiele: [Kennung, Name]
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
      <div class="art" role="radiogroup" aria-label="Womit gebaut wird" hidden>
        <button type="button" role="radio" data-art="unity">Unity (neue Grafik)</button><button type="button" role="radio" data-art="browser">Browser</button>
      </div>
      <p class="zeile" hidden></p>
      <div class="picks genres" hidden>${GENRES.map(([id, name]) => `<button type="button" data-genre="${id}">${name}</button>`).join('')}</div>
      <div class="picks basis"><button type="button" data-id="">Automatisch</button>
        ${Object.entries(kits).filter(([id])=>id!=='schrott-derby').map(([id,k]) => `<button type="button" data-id="${id}">${k.name}</button>`).join('')}
      </div>
      <section aria-live="polite"><strong></strong><div></div></section>
      <div class="world-picker" hidden></div>
      <small class="basis-text">Der lokale Start übernimmt nur die angezeigte Basis. Für weitere Wünsche kannst du deine Idee anschließend im Claude-Chat prüfen und abschicken.</small>
      <div role="alert"></div>
      <footer><button name="play">Lokal starten</button><button name="draft">Chat-Entwurf</button><button name="develop">Mit Claude entwickeln</button></footer>
    </form>`
  document.body.append(box)
  const form = box.querySelector('form')
  const { title, idea, play, draft } = form.elements
  idea.value = initialIdea.slice(0, idea.maxLength)
  form.elements.develop.title='Claude baut das Spiel gründlich: Plan, Bauen, Prüfen'
  const error = box.querySelector('[role=alert]')
  const picks = box.querySelectorAll('[data-id]')
  const picker = mountWorld(box.querySelector('.world-picker'))
  let choice = '', busy = false
  // Unity ist der Standard, sobald der Dienst es meldet; bis dahin (und ohne Unity) steht hier der Browser-Baukasten
  let art = 'browser', genre = 'frei', unity = null, gewaehlt = false
  const q = s => box.querySelector(s)
  function zeigeArt() {
    const u = art === 'unity'
    q('.genres').hidden = !u; q('.basis').hidden = u; q('section').hidden = u; q('.basis-text').hidden = u; draft.hidden = u
    if (u) q('.world-picker').hidden = true
    q('.zeile').hidden = !unity || (unity.bereit && !u)
    q('.zeile').textContent = !unity ? '' : unity.bereit ? 'Läuft in einem eigenen Fenster. Claude braucht für ein neues Spiel länger als im Browser.' : 'Unity geht gerade nicht: ' + (unity.grund || 'noch nicht eingerichtet.')
    play.textContent = u ? 'Anlegen' : 'Lokal starten'
    for (const b of box.querySelectorAll('[data-art]')) { b.setAttribute('aria-checked', b.dataset.art === art); b.setAttribute('aria-pressed', b.dataset.art === art); b.disabled = b.dataset.art === 'unity' && !unity?.bereit }
    for (const b of box.querySelectorAll('[data-genre]')) b.setAttribute('aria-pressed', b.dataset.genre === genre)
  }
  for (const b of box.querySelectorAll('[data-art]')) b.onclick = () => { gewaehlt = true; art = b.dataset.art; refresh() }
  for (const b of box.querySelectorAll('[data-genre]')) b.onclick = () => { genre = b.dataset.genre; refresh() }
  unityApi('').then(r => {
    if (!Array.isArray(r.spiele) || busy) return // Dienst ohne Unity: Dialog wie bisher
    unity = r; q('.art').hidden = false
    if (r.bereit && !gewaehlt) art = 'unity'
    refresh()
  })
  function refresh() {
    zeigeArt()
    if (art === 'unity') {
      play.disabled = false; form.elements.develop.disabled = !idea.value.trim(); error.textContent = ''
      return
    }
    const base = plan(idea.value, choice)
    for (const b of picks) b.setAttribute('aria-pressed', b.dataset.id === choice)
    box.querySelector('strong').textContent = base ? kits[base.id].name + '  ·  ' + kits[base.id].parts : 'Wähle eine Basis oder beschreibe dein Spiel.'
    box.querySelector('section div').textContent = base ? base.labels.join('  ·  ') || 'Standardwerte der Vorlage' : 'Zum Beispiel „Drift mit Turbo“ oder „Plattformer mit Mondgravitation“.'
    picker.refresh(base?.id, idea.value)
    play.disabled = !base
    draft.disabled = form.elements.develop.disabled = !base || !idea.value.trim()
    error.textContent = ''
  }
  for (const b of picks) b.onclick = () => { choice = b.dataset.id; refresh() }
  form.oninput = refresh
  box.querySelector('header button').onclick = () => box.close()
  box.onclose = () => box.remove()
  box.oncancel = e => { if (busy) e.preventDefault() }
  box.onkeydown = e => e.stopPropagation()
  form.onsubmit = async e => {
    e.preventDefault()
    if (busy) return
    if (art === 'unity') return neuUnity(e.submitter === form.elements.develop)
    const base = plan(idea.value, choice)
    if (!base) return
    const world = picker.value()
    if (world) base.labels.push(picker.summary())
    busy = true
    for (const el of form.elements) el.disabled = true
    box.querySelector('strong').textContent = 'Projekt wird gebaut …'
    const result = await api('/api/studio', { title: title.value, idea: idea.value, choice, world })
    if (!result.slug) {
      busy = false
      for (const el of form.elements) el.disabled = false
      refresh()
      error.textContent = result.error
      return
    }
    const slug = result.slug
    localStorage.setItem('spielwerk-spiel', slug)
    sessionStorage.setItem('sw-play', slug)
    if (e.submitter === draft || e.submitter === form.elements.develop) {
      const text = `Entwickle games/${slug}/game.js weiter. Basis: ${kits[base.id].name}, ${base.labels.join(', ') || 'Standardwerte'}. Behalte die Steuerung für Desktop und Touch bei. Meine Idee:\n${idea.value.trim()}`
      sessionStorage.setItem(e.submitter === draft ? 'studio-next' : 'studio-develop', JSON.stringify({ slug, text, typ: 'neu' }))
    }
    location.reload()
  }
  async function neuUnity(develop) {
    busy = true
    for (const el of form.elements) el.disabled = true
    q('.zeile').textContent = 'Spiel wird angelegt …'
    const r = await unityApi('/neu', { title: title.value.trim(), idea: idea.value.trim(), genre, develop })
    if (!r.slug) {
      busy = false
      for (const el of form.elements) el.disabled = false
      refresh()
      error.textContent = r.error || 'Das Spiel konnte nicht angelegt werden.'
      return
    }
    localStorage.setItem('spielwerk-spiel', r.slug)
    sessionStorage.setItem('sw-play', r.slug)
    if (develop) {
      const name = GENRES.find(([id]) => id === genre)[1]
      const text = `Entwickle das Unity-Spiel „${title.value.trim()}“ weiter${genre === 'frei' ? '' : ` (Art: ${name})`}. Es hat bisher nur die Startszene. Meine Idee:\n${idea.value.trim()}`
      sessionStorage.setItem('studio-develop', JSON.stringify({ slug: r.slug, text, typ: 'neu' }))
    }
    location.reload()
  }
  refresh()
  box.showModal()
}
