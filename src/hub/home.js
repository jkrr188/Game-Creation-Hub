import { plan, kits } from './blueprints.js'
import { settings, enablePacks } from './storage.js'
import { store } from './tune.js'
import { zumSpielen } from './bereiche.js'
import { bildUrl } from './unity.js'

export async function home(games, slug, projects) {
  const local = !!document.querySelector('meta[name=spielwerk-token]')
  const dialog = document.createElement('dialog')
  dialog.id = 'swHome'
  dialog.setAttribute('aria-label', 'Spielwerk · Bibliothek')
  dialog.innerHTML = `<main><nav><strong>◩　Spielwerk</strong><button class="disk">Einstellungen</button></nav>
 <section class="swHero"><small>01　 /　 FAHRTECHNIK</small><h1>MX &amp;<br>Trackbuilding</h1><p>Zieh einen Whip über die Kuppe oder bau dir im Fahrerlager deinen eigenen Sprung.</p><button class="play">MX starten　 ↗</button></section>
 <form><input aria-label="Spielidee" placeholder="Was möchtest du spielen?  Zum Beispiel MX mit sauberen Whips …" maxlength="2000" required><button></button></form>
 <div role="status"></div><section class="recent"><h2>Zuletzt geöffnet</h2><div></div></section>
 <h2>Spiele entdecken</h2><section class="shelf"></section>
 <section class="mine"><h2>Meine Projekte</h2><div></div></section></main>`
  document.body.append(dialog)
  const el = (s) => dialog.querySelector(s)
  const library = document.getElementById('libraryBtn')
  library.hidden = false
  library.onclick = () => dialog.showModal()
  el('.disk').onclick = () => settings(slug,games)
  const recent = store.list('sw-recent').filter((k) => Object.hasOwn(games, k))
  function remember(k) {
    store.set('sw-recent', [k, ...recent.filter((id) => id !== k)].slice(0, 5))
  }
  function launch(id) {
    remember(id)
    if (slug === id) {
      dialog.close()
      zumSpielen()
      return
    }
    zumSpielen({ nachladen: true })
    try {
      sessionStorage.setItem('sw-play', id)
      localStorage.setItem('spielwerk-spiel', id)
    } catch {
      el('[role=status]').textContent = 'Bitte lokalen Speicher für den Spielwechsel zulassen.'
      return
    }
    location.reload()
  }
  el('.play').onclick = () => launch(Object.hasOwn(games, 'unity-motocross') ? 'unity-motocross' : 'dreckflug-mx')
  function entry(k, area, show = false) {
    const btn = document.createElement('button')
    if (show) {
      const u = games[k].unity
      const img = u && !u.bild ? document.createElement('span') : new Image()
      if (u && !u.bild) img.className = 'ohneBild'
      else {
        img.alt = ''
        img.src = u ? bildUrl(u) : './covers/' + k + '.jpg'
      }
      const caption = document.createElement('small')
      caption.textContent = u ? ['Unity', u.genre].filter(Boolean).join(' · ') : kits[k].name
      btn.append(img, caption)
    }
    const title = document.createElement('b')
    title.textContent = games[k].title + (games[k].unity && !show ? ' · Unity' : '')
    btn.append(title)
    btn.onclick = () => launch(k)
    el(area).append(btn)
  }
  for (const k of Object.keys(games)) if (games[k].unity) entry(k, '.shelf', true)
  for (const k of Object.keys(games))
    if (!games[k].unity && !projects[k] && k !== 'dreckflug-mx' && k !== 'schrott-derby') entry(k, '.shelf', true)
  for (const k of recent) entry(k, '.recent div')
  for (const k of Object.keys(projects)) entry(k, '.mine div')
  el('.recent').hidden = !recent.length
  el('.mine').hidden = !Object.keys(projects).length
  const input = el('input')
  el('form button').textContent = local ? 'Entwerfen ↗' : 'Spiel finden →'
  function match() {
    const base = plan(input.value)
    return base && Object.hasOwn(games, base.id) ? base : null
  }
  input.oninput = () => {
    const m = !local && match()
    el('[role=status]').textContent = m
      ? [games[m.id].title, ...m.labels].join(' · ')
      : local
        ? 'Daraus wird ein neues Unity-Spiel.'
        : 'Im Browser startest du Vorlagen. Eigene Projekte erstellst du im lokalen Studio.'
  }
  input.oninput()
  el('form').onsubmit = async (e) => {
    e.preventDefault()
    if (local) {
      if (document.getElementById('newGame').hidden) return
      dialog.close()
      dispatchEvent(new CustomEvent('sw-idea', { detail: input.value }))
    } else if (match()) launch(match().id)
    else el('[role=status]').textContent = 'Versuch „Downhill“, „Survival“ oder „Rallye“.'
  }
  let skip = !!location.hash
  try {
    skip ||= sessionStorage.getItem('sw-play') === slug || !!sessionStorage.getItem('spielwerk-hot')
    sessionStorage.removeItem('sw-play')
  } catch {}
  const ready = enablePacks()
  if (!skip) {
    dialog.showModal()
    await new Promise((resolve) => dialog.addEventListener('close', resolve, { once: true }))
  }
  remember(slug)
  await ready
}
