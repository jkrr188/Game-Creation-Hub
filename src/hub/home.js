// Bibliothek: Startseite mit allen Unity-Spielen und dem Feld „Was möchtest du spielen?“
import { einstellungen } from './einstellungen.js'
import { store } from './tune.js'
import { zumSpielen } from './bereiche.js'
import { bildUrl, waehleSpiel } from './unity.js'

// Löst auf, sobald ein Spiel gewählt oder die Bibliothek geschlossen ist. Nach einem Neuladen im selben Spiel bleibt sie zu.
export async function home(games, slug) {
  const dialog = document.createElement('dialog')
  dialog.id = 'swHome'
  dialog.setAttribute('aria-label', 'Spielwerk · Bibliothek')
  dialog.innerHTML = `<main><nav><strong>◩　Spielwerk</strong><button class="disk">Einstellungen</button></nav>
 <section class="swHero"><small></small><h1></h1><p></p><button class="play">Spielen　 ↗</button></section>
 <form><input aria-label="Spielidee" placeholder="Was möchtest du spielen? Zum Beispiel ein Schleichspiel im Wald bei Nacht" maxlength="2000" required><button>Entwerfen ↗</button></form>
 <div role="status">Daraus wird ein neues Unity-Spiel.</div>
 <h2>Deine Spiele</h2><section class="shelf"></section></main>`
  document.body.append(dialog)
  const el = s => dialog.querySelector(s)
  document.getElementById('libraryBtn').onclick = () => dialog.showModal()
  el('.disk').onclick = () => einstellungen()

  const zuletzt = store.list('sw-recent').filter(k => Object.hasOwn(games, k))
  const merke = k => store.set('sw-recent', [k, ...zuletzt.filter(id => id !== k)].slice(0, 5))
  function starte(id) {
    merke(id)
    if (slug === id) { dialog.close(); return zumSpielen() }
    zumSpielen({ nachladen: true })
    if (!waehleSpiel(id)) el('[role=status]').textContent = 'Bitte lokalen Speicher für den Spielwechsel zulassen.'
  }

  // Oben: das zuletzt gespielte Spiel
  const oben = zuletzt[0] || slug, u = games[oben].unity, bild = bildUrl(u)
  el('.swHero small').textContent = zuletzt[0] ? 'ZULETZT GESPIELT' : (u.genre || 'UNITY').toUpperCase()
  el('.swHero h1').textContent = u.title
  el('.swHero p').textContent = u.pitch || ''
  if (bild) el('.swHero').style.setProperty('--bild', `url("${bild}")`)
  el('.swHero .play').onclick = () => starte(oben)

  for (const [k, g] of Object.entries(games)) {
    const btn = document.createElement('button'), url = bildUrl(g.unity)
    const img = url ? new Image() : document.createElement('span')
    if (url) { img.alt = ''; img.src = url } else img.className = 'ohneBild'
    const art = document.createElement('small'), titel = document.createElement('b')
    art.textContent = g.unity.genre || 'Spiel'; titel.textContent = g.title
    btn.append(img, art, titel); btn.onclick = () => starte(k)
    el('.shelf').append(btn)
  }
  el('form').onsubmit = e => {
    e.preventDefault(); dialog.close()
    dispatchEvent(new CustomEvent('sw-idea', { detail: el('input').value }))
  }

  let auslassen = !!location.hash
  try { auslassen ||= sessionStorage.getItem('sw-play') === slug; sessionStorage.removeItem('sw-play') } catch { }
  if (!auslassen) {
    dialog.showModal()
    await new Promise(fertig => dialog.addEventListener('close', fertig, { once: true }))
  }
  merke(slug)
}
