import { qualityPanel, preferences } from './quality.js'
const root = new URL('./', location.href).href
const prefix = 'spielwerk-packs:' + root
export async function enablePacks() {
  if (!navigator.serviceWorker || !window.caches) return
  try {
    await navigator.serviceWorker.register('./packs-sw.js', { scope: './' })
    await Promise.race([navigator.serviceWorker.ready, new Promise((resolve) => setTimeout(resolve, 1400))])
  } catch {
    /* unsupported preview or restricted browser */
  }
}
export async function settings(slug, games) {
  const d = document.createElement('dialog')
  d.className = 'swStorage'
  d.innerHTML =
    '<button autofocus>Schließen</button><h2>Einstellungen · Speicher</h2><p>Beim Spielen werden nur angeforderte Pakete lokal gespeichert. Entfernen löscht die Browserkopie und schaltet das automatische Speichern für dieses Paket aus. Projektdateien und Spielstände bleiben erhalten.</p><section>Lade Paketliste …</section>'
  d.querySelector('button').onclick = () => d.close()
  d.onclose = () => d.remove()
  qualityPanel(d, slug, games)
  document.body.append(d)
  d.showModal()
  const list = d.querySelector('section')
  const fmt = (n) => (n < 1048576 ? Math.ceil(n / 1024) + ' KB' : (n / 1048576).toFixed(1) + ' MB')
  try {
    await enablePacks()
    if (!navigator.serviceWorker?.controller)
      throw Error('Paketverwaltung benötigt HTTPS oder localhost. Bitte neu laden.')
    const files = await (await fetch('./packs.json', { cache: 'no-store' })).json()
    const store = await caches.open(prefix),
      prefs = await caches.open(prefix + ':settings')
    async function draw() {
      const saved = new Set((await store.keys()).map((q) => q.url))
      const groups = new Map()
      let total = 0
      for (const [path, item] of Object.entries(files)) {
        const url = new URL(path, root).href,
          k = url + '?sw=' + (item.version || 'engine')
        if (!groups.has(item.name)) groups.set(item.name, { paths: [], size: 0, used: 0, license: item.license })
        const g = groups.get(item.name)
        g.paths.push({ url, k })
        g.size += item.bytes
        if (saved.has(k)) {
          g.used += item.bytes
          total += item.bytes
        }
      }
      list.replaceChildren()
      const toggle = document.createElement('button'),
        disabled = await prefs.match(root)
      toggle.textContent = 'Automatisch speichern · ' + (disabled ? 'Aus' : 'Ein') + '   /   ' + fmt(total) + ' belegt'
      toggle.onclick = async () => {
        if (disabled) await prefs.delete(root)
        else await prefs.put(root, new Response('off'))
        await draw()
      }
      list.append(toggle)
      if (total >= preferences().cacheMB * 1048576 * 0.9)
        list.append(document.createTextNode(' Speicherlimit fast erreicht.'))
      for (const [name, g] of groups) {
        const line = document.createElement('div'),
          action = document.createElement('button'),
          label = document.createElement('span')
        label.textContent = name + ' · ' + g.license + ' · ' + fmt(g.used) + ' / ' + fmt(g.size)
        action.textContent = g.used ? 'Entfernen' : 'Installieren'
        action.onclick = async () => {
          for (const b of list.querySelectorAll('button')) b.disabled = true
          try {
            if (!g.used && total + g.size > preferences().cacheMB * 1048576)
              throw Error('Browserlimit erreicht. Entferne Pakete oder erhöhe das Limit.')
            for (const { url, k } of g.paths) {
              if (g.used) {
                await prefs.put(url, new Response('off'))
                await store.delete(k)
              } else {
                await prefs.delete(url)
                const res = await fetch(url)
                if (!res.ok || res.headers.get('content-type')?.includes('html')) throw Error('Paket nicht verfügbar')
                await store.put(k, res)
              }
            }
          } catch (err) {
            alert('Speicher prüfen · ' + err.message)
          }
          await draw()
        }
        line.append(label, action)
        list.append(line)
      }
    }
    await draw()
  } catch (err) {
    list.textContent = err.message
  }
}
