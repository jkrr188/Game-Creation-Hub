// Einstellungen des Hubs: Stil-Vorgaben für alle Spiele und das Tokenbudget für „Meisterwerk“. Gespeichert im Browser.
import { store, getPath, same } from './tune.js'

const KEY = 'spielwerk-quality', MAX = 800
export const defaults = { budget: 60000, profile: '' }
export function preferences() {
  const s = store.obj(KEY)
  return {
    budget: Number.isInteger(s.budget) && s.budget >= 1000 && s.budget <= 2000000 ? s.budget : defaults.budget,
    profile: typeof s.profile === 'string' ? s.profile.slice(0, MAX) : defaults.profile,
  }
}

// Projektnotizen für Claude: Joni-Werte, die noch nicht fest im Spiel stehen, und seine Stil-Vorgaben. Leer = nichts zu sagen.
export function projektNotizen(game, rows) {
  const regler = rows.filter(r => !same(getPath(game, r.key), r.def)).slice(0, 20).map(r => [r.key.replace(/^werte\./, ''), getPath(game, r.key)])
  const stil = preferences().profile
  if (!regler.length && !stil) return ''
  return JSON.stringify({ ...(stil ? { stilVorgaben: stil } : {}), ...(regler.length ? { geaenderteRegler: Object.fromEntries(regler) } : {}) }).slice(0, 1800)
}

export function einstellungen() {
  const d = document.createElement('dialog')
  d.className = 'swStorage'
  d.setAttribute('aria-label', 'Einstellungen')
  d.innerHTML = `<button type="button" autofocus>Schließen</button><h2>Einstellungen</h2>
 <form class="qualityPrefs">
 <label>Dein Stil für alle Spiele<textarea name="profile" maxlength="${MAX}" rows="4" placeholder="Zum Beispiel: realistische Materialien, ruhige Kamera, direkte Steuerung"></textarea></label>
 <p>Geht mit jedem Chat-Auftrag an Claude.</p>
 <label>Tokenbudget · Meisterwerk<input type="number" name="budget" min="1000" max="2000000" required></label>
 <p>Wird nach jeder Runde geprüft. Eine einzelne Runde kann es überschreiten.</p>
 <button>Speichern</button> <output></output></form>`
  const form = d.querySelector('form'), p = preferences()
  form.elements.profile.value = p.profile
  form.elements.budget.value = p.budget
  form.onsubmit = e => {
    e.preventDefault()
    store.set(KEY, { budget: form.elements.budget.valueAsNumber, profile: form.elements.profile.value.trim() })
    form.querySelector('output').textContent = 'Gespeichert'
  }
  form.oninput = () => { form.querySelector('output').textContent = '' }
  d.querySelector('button').onclick = () => d.close()
  d.onkeydown = e => e.stopPropagation()
  d.onclose = () => d.remove()
  document.body.append(d)
  d.showModal()
}
