import {direct} from './director.js'
import { mountWorld } from './world-picker.js'
import { kits, plan, positive } from './blueprints.js'

export function openStudio(api, initialIdea = '') {
  const box = document.createElement('dialog')
  box.className = 'studio'
  box.setAttribute('aria-labelledby', 'studioTitle')
  box.innerHTML = `
    <form>
      <header><h2 id="studioTitle">Neues Spiel</h2><button type="button" aria-label="Schließen">×</button></header>
      <label>Titel<input name="title" maxlength="56" required autofocus placeholder="Nachtschicht"></label>
      <label>Was willst du spielen?<textarea name="idea" rows="3" maxlength="2000" placeholder="Ein schwerer Shooter bei Nacht mit einem verlassenen Labor …"></textarea></label>
      <div class="picks"><button type="button" data-id="">Automatisch</button>
        ${Object.entries(kits).filter(([id])=>id!=='schrott-derby').map(([id,k]) => `<button type="button" data-id="${id}">${k.name}</button>`).join('')}
      </div>
      <section aria-live="polite"><strong></strong><div></div></section>
      <div class="world-picker" hidden></div>
      <small>Der lokale Start übernimmt nur die angezeigte Basis. Für weitere Wünsche kannst du deine Idee anschließend im Claude-Chat prüfen und abschicken.</small>
      <div role="alert"></div>
      <footer><button name="play">Lokal starten</button><button name="draft">Chat-Entwurf</button><button name="develop">Mit Claude entwickeln</button></footer>
    </form>`
  document.body.append(box)
  const form = box.querySelector('form')
  const { title, idea, play, draft } = form.elements
  idea.value = initialIdea.slice(0, idea.maxLength)
  form.elements.develop.title='Startet Meisterwerk mit der Idee und den Qualitätsgrenzen aus den Einstellungen.'
  const error = box.querySelector('[role=alert]')
  const picks = box.querySelectorAll('[data-id]')
  const picker = mountWorld(box.querySelector('.world-picker'))
  let choice = '', busy = false
  function refresh() {
    const base = plan(idea.value, choice)
    for (const b of picks) b.setAttribute('aria-pressed', b.dataset.id === choice)
    box.querySelector('strong').textContent = base ? kits[base.id].name + '  ·  ' + kits[base.id].parts : 'Wähle eine Basis oder beschreibe dein Spiel.'
    box.querySelector('section div').textContent = base ? base.labels.join('  ·  ') || 'Standardwerte der Vorlage' : 'Zum Beispiel „Drift mit Turbo“ oder „Plattformer mit Mondgravitation“.'
    if(base&&idea.value.trim())box.querySelector('section div').textContent+=' · '+direct(idea.value,true).focus.join(' · ')
    picker.refresh(base?.id, positive(idea.value))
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
      sessionStorage.setItem(e.submitter === draft ? 'studio-next' : 'studio-develop', JSON.stringify({ slug, text }))
    }
    location.reload()
  }
  refresh()
  box.showModal()
}
