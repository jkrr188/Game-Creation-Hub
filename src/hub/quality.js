import { positive } from './blueprints.js'
import { available } from './modules.js'
import { store } from './tune.js'

export const defaults = {
  review: true,
  highReview: false,
  auto: true,
  cacheMB: 2048,
  assetsMB: 15360,
  attribution: true,
  blender: true,
  budget: 60000,
  target: 95,
  profile:
    'Realistische Materialien, stimmige Proportionen, gute Lesbarkeit und ruhige Kamera. Direkte Steuerung mit Tastatur und Controller. Klare erste Aufgabe und spürbare Fortschritte. Keine Platzhalter als Endergebnis.',
}
export const preferences = () => ({ ...defaults, ...store.obj('spielwerk-quality') })
export function qualityPanel(dialog, slug, games) {
  const config = preferences(),
    refs = store.list('sw-refs:' + slug)
  const form = document.createElement('form')
  form.className = 'qualityPrefs'
  form.innerHTML = `<h3>Entwicklungsstandard</h3>
 <label><input name="auto" type="checkbox"> Passende freie Assets automatisch beziehen</label>
 <label><input name="attribution" type="checkbox"> Auch CC BY 4.0 mit Namensnennung in CREDITS.md zulassen</label>
 <label><input name="blender" type="checkbox"> Blender für vereinfachte statische Modelle nutzen, falls installiert</label>
 <p>Der lokale Chat sucht bei konkreten Modell- oder Materialwünschen nach CC0-Inhalten und optional CC BY 4.0 in den angebundenen Katalogen. Kein automatischer Download von Programmcode.</p>
 <label><input name="review" type="checkbox"> Meisterwerk · Spieltests und Bildprüfung automatisch wiederholen</label>
 <label><input name="highReview" type="checkbox"> Bildprüfung auf Hoch (mehr GPU und Ladezeit)</label>
 <p>Bis zu acht Durchläufe. Drei Spielbilder je Runde und die Prüfergebnisse gehen an Claude. Stopp beendet die Reihe.</p>
 <div class="qNumbers">
 <label>Browserkopien · MB<input type="number" name="cacheMB" min="0" max="1000000" required></label>
 <label>Automatische Asset-Downloads · MB<input type="number" name="assetsMB" min="0" max="1000000" required></label>
 <label>Tokenbudget · Meisterwerk<input type="number" name="budget" min="1000" max="2000000" required></label>
 <label>Technisches Ziel · %<input type="number" name="target" min="70" max="100" required></label>
 </div>
 <p>Grenzen gelten jeweils für alle Projekte. Bei 0 bleiben automatische Downloads bzw. Browserkopien aus. Das Tokenbudget wird nach jeder Claude-Antwort geprüft. Eine einzelne Antwort kann es überschreiten.</p>
 <label>Dein Stil für alle Projekte<textarea name="profile" maxlength="800" rows="4"></textarea></label>
 <details><summary></summary><p>Nur ausgewählte Projektbeschreibungen und Mechaniken gehen mit dem nächsten Chat-Auftrag an Claude. Externe Projekte kannst du hier als eigene Referenz beschreiben.</p><fieldset></fieldset>
 <label>Ausgewählte Referenzdatei einlesen (optional)<input type="file" accept=".gd,.js,.ts,.md,.txt" name="source"></label>
 <p>Nur der sichtbare Auszug unten wird nach dem Speichern an Claude übergeben. Prüfe ihn vorab auf sensible Daten.</p>
 <textarea name="external" maxlength="1200" rows="3" placeholder="Optional · Projektname und gewünschte Mechaniken"></textarea></details>
 <button>Standard speichern</button> <output></output>`
  form.querySelector('summary').textContent = 'Referenzen für ' + games[slug].title
  for (const [id, g] of Object.entries(games)) {
    if (id === slug) continue
    const label = document.createElement('label'),
      box = document.createElement('input')
    box.type = 'checkbox'
    box.value = id
    box.checked = refs.includes(id)
    label.append(box, document.createTextNode(g.title))
    form.querySelector('fieldset').append(label)
  }
  for (const key in defaults) {
    const e = form.elements[key]
    if (e.type === 'checkbox') e.checked = config[key]
    else e.value = config[key]
  }
  form.elements.external.value = store.get('sw-reference:' + slug, '')
  form.elements.source.onchange = async () => {
    const file = form.elements.source.files[0]
    if (!file || !/[.](gd|js|ts|md|txt)$/i.test(file.name)) return
    form.elements.external.value = (file.name + '\n' + (await file.slice(0, 4800).text())).slice(0, 1200)
  }
  form.onsubmit = async (e) => {
    e.preventDefault()
    const data = {}
    for (const [key, value] of Object.entries(defaults)) {
      const el = form.elements[key]
      data[key] =
        typeof value === 'number' ? el.valueAsNumber : typeof value === 'boolean' ? el.checked : el.value.trim()
    }
    store.set('spielwerk-quality', data)
    store.set(
      'sw-refs:' + slug,
      [...form.querySelectorAll('fieldset input:checked')].map((e) => e.value),
    )
    store.set('sw-reference:' + slug, form.elements.external.value)
    const output = form.querySelector('output')
    try {
      const prefs = await caches.open('spielwerk-packs:' + new URL('./', location.href).href + ':settings')
      await prefs.put(new URL('./__sw_limit', location.href).href, new Response(String(data.cacheMB * 1048576)))
      output.textContent = 'Gespeichert'
    } catch {
      output.textContent = 'Browsercache nicht verfügbar'
    }
  }
  dialog.querySelector('h2').after(form)
  navigator.storage
    ?.estimate?.()
    .then(({ usage, quota }) => {
      if (quota && quota - usage < Math.max(104857600, quota * 0.1))
        form.querySelector('output').textContent = 'Wenig freier Browserspeicher'
    })
    .catch(() => {})
}
export function brief(project, editor, text) {
  const settings = preferences()
  const presets = available(editor.runtime, editor.rows)
    .filter(([, pattern]) => pattern.test(positive(text)))
    .map(([name, , params]) => ({ name, params }))
  return {
    ...settings,
    presets,
    refs: store.list('sw-refs:' + project),
    external: store.get('sw-reference:' + project, ''),
    runtime: editor.runtime,
  }
}
