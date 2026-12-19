// Unabhängig vom Spiele-Bundle, damit ein Fehler beim Modulstart rückgängig bleibt.
const token = document.querySelector('meta[name=spielwerk-token]')?.content
if (token) {
  const key = 'spielwerk-last-patch'
  const raw = sessionStorage.getItem(key)
  if (raw) {
    const patch = JSON.parse(raw)
    const timer = setInterval(() => {
      if ((window.__hub?.ready && window.__forgeFailed !== patch.id)) {
        clearInterval(timer)
        sessionStorage.removeItem(key)
        document.getElementById('restoreForge')?.remove()
      }
    }, 500)
    setTimeout(() => {
      if ((window.__hub?.ready && window.__forgeFailed !== patch.id) || sessionStorage.getItem(key) !== raw) return
      const btn = document.createElement('button')
      btn.id = 'restoreForge'
      btn.textContent = 'Start hängt? Vorigen Patch wiederherstellen'
      btn.style.cssText = 'position:fixed;top:10px;left:10px;z-index:2147483647;padding:15px;background:#ffc21a;color:#161616;border-radius:12px'
      btn.onclick = async () => {
        btn.disabled = true
        try {
          const r = await fetch('/api/forge', { method: 'POST', headers: { 'x-spielwerk-token': token, 'content-type': 'application/json' },
            body: JSON.stringify({ ...patch, action: 'apply' }) })
          const result = await r.json()
          if (!result.ok) throw Error(result.error)
          sessionStorage.removeItem(key)
          location.reload()
        } catch (e) { btn.textContent = e.message; btn.disabled = false }
      }
      document.body.append(btn)
    }, 12000)
  }
}
