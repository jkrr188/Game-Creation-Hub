// Hub: Bibliothek, Werkstatt und Chat für die Unity-Spiele. Die Spiele selbst laufen in einem eigenen Fenster (src/hub/unity.js).
import { home } from './home.js'
import { loadTune } from './tune.js'
import { ladeUnity, unitySpec, starteUnity, waehleSpiel } from './unity.js'

const $ = id => document.getElementById(id)
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const APP = globalThis.spielwerkApp || null // nur im Fenster der Hub-App (app/preload.cjs)
window.__hub = { ready: false, rueckfragen: () => import('./rueckfragen.js') } // Testschnittstelle

// Lebenszeichen an die App, sobald die Seite wirklich zeichnet (sonst startet sie im sicheren Grafik-Modus neu)
if (APP?.ready) requestAnimationFrame(() => requestAnimationFrame(() => { try { APP.ready() } catch { } }))
raeumeAlteSpeicher()

// Frühere Stände hielten Pakete der Browser-Spiele über einen Service Worker vor: abmelden und Speicher freigeben
async function raeumeAlteSpeicher() {
  try {
    for (const r of await navigator.serviceWorker?.getRegistrations() || []) r.unregister()
    for (const k of await globalThis.caches?.keys() || []) if (k.startsWith('spielwerk-packs:')) caches.delete(k)
  } catch { /* nicht verfügbar: nichts zu räumen */ }
}

let hudUhr
const hud = { toast(text, ms = 1400) { const e = $('toast'); e.textContent = text; e.classList.add('on'); clearTimeout(hudUhr); hudUhr = setTimeout(() => e.classList.remove('on'), ms) } }

// Kein Spiel zu zeigen: kurzer Text statt Bühne, dazu höchstens ein Knopf
function leer(titel, text, knopf, fn) {
  $('loading').classList.add('hidden'); $('leer').hidden = false; $('app').classList.add('ohne-spiel')
  $('leerTitel').textContent = titel; $('leerText').textContent = text
  const b = $('leerKnopf'); b.hidden = !knopf; if (knopf) { b.textContent = knopf; b.onclick = fn }
}

function appKnopf() {
  if (!APP?.setGpuMode || !['full', 'safe'].includes(APP.gpuMode)) return
  const b = $('gpuMode'), sicher = APP.gpuMode === 'safe'
  b.hidden = false
  b.textContent = sicher ? 'Volle Grafik wieder probieren' : 'Sicherer Grafik-Modus'
  b.title = sicher ? 'Startet das Hub-Fenster mit voller Grafik neu' : 'Startet das Hub-Fenster ohne Grafik-Extras neu. Hilft, wenn es flackert oder schwarz bleibt.'
  b.onclick = async () => {
    b.disabled = true; $('appMsg').textContent = 'Der Hub startet neu …'
    try { if (!(await APP.setGpuMode(sicher ? 'full' : 'safe'))) throw 0 } catch { b.disabled = false; $('appMsg').textContent = 'Umschalten ging nicht.' }
  }
}

async function starte() {
  if (!TOKEN) return leer('Nur auf deinem Rechner', 'Der Hub baut und startet deine Spiele mit Unity. Das geht nur lokal: Starte ihn über das Symbol auf dem Desktop.')
  let stand = await ladeUnity()
  while (!stand) {
    leer('Der Dienst antwortet nicht', 'Der Hub versucht es weiter. Dauert es länger, starte ihn neu.')
    await new Promise(r => setTimeout(r, 2000))
    stand = await ladeUnity()
  }
  $('leer').hidden = true; $('app').classList.remove('ohne-spiel')
  if (!stand.spiele.length) {
    leer('Noch kein Spiel', 'Leg dein erstes Unity-Spiel an.', 'Neues Spiel', async () => (await import('./studio.js')).openStudio(''))
    window.__hub.ready = true
    return
  }
  const games = Object.fromEntries(stand.spiele.map(s => [s.id, unitySpec(s)]))
  let slug = Object.hasOwn(games, 'unity-motocross') ? 'unity-motocross' : stand.spiele[0].id
  try { const s = localStorage.getItem('spielwerk-spiel'); if (Object.hasOwn(games, s)) slug = s } catch { }
  const game = games[slug], rows = loadTune(slug, game)

  // Chat und Checkliste vor der Bibliothek: Verlauf und „Spielidee“ sind sofort da
  let tuneUI = null
  import('./chat.js').then(m => m.startChat(slug, { game, rows })).catch(e => console.error('Chat', e))
  import('./fertig.js').then(m => m.mountFertig($('pv-fertig'), { slug, api: m.fertigApi(TOKEN),
    send: (text, { done, ...extra } = {}) => dispatchEvent(new CustomEvent('spielwerk:send', { detail: { text, ...extra, done } })) })).catch(e => console.error('Fertig', e))
  await home(games, slug)
  tuneUI = starteUnity({ slug, game, games, rows, hud, stand, app: APP })
  appKnopf()
  Object.assign(window.__hub, { ready: true, tune: () => tuneUI, gameDef: () => game })
}
starte().catch(e => {
  console.error(e); window.__hub.error = String(e?.stack || e)
  leer('Der Hub konnte nicht starten', e?.message || String(e), 'Neu laden', () => location.reload())
})
