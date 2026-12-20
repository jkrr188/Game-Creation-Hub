// Only immutable game chunks and licensed, fingerprinted project assets.
// No chat, API responses, editor documents or user credentials enter this cache.
const scope = self.registration.scope
const prefix = 'spielwerk-packs:' + scope
const key = (path) => new URL(path, scope).href + '?sw=' + (files[path].version || 'engine')
const current = new Set(Object.keys(files).map(key))
self.oninstall = (e) => e.waitUntil(self.skipWaiting())
self.onactivate = (e) =>
  e.waitUntil(
    (async () => {
      const store = await caches.open(prefix)
      for (const req of await store.keys()) if (!current.has(req.url)) await store.delete(req)
      await self.clients.claim()
    })(),
  )
// Serialize admission decisions across concurrent downloads and open tabs.
let writing = Promise.resolve()
const sizes = new Map(Object.entries(files).map(([path, f]) => [key(path), f.bytes]))
async function admit(store, settings, url, copy) {
  const limit = Number((await (await settings.match(new URL('__sw_limit', scope)))?.text()) ?? 2147483648)
  const used = (await store.keys()).reduce((sum, r) => sum + (sizes.get(r.url) || 0), 0)
  if (used + sizes.get(url) <= limit) await store.put(url, copy)
}
self.onfetch = (e) => {
  const req = e.request
  if (req.method !== 'GET' || !req.url.startsWith(scope) || req.headers.has('Range')) return
  const path = decodeURI(req.url.slice(scope.length).split('?')[0])
  if (!Object.hasOwn(files, path)) return
  e.respondWith(
    (async () => {
      const store = await caches.open(prefix).catch(() => null)
      if (!store) return fetch(req)
      const url = key(path),
        saved = await store.match(url)
      if (saved) return saved
      const res = await fetch(req)
      if (res.status === 200 && !res.redirected && !res.headers.get('content-type')?.includes('html')) {
        const settings = await caches.open(prefix + ':settings')
        if (!(await settings.match(scope)) && !(await settings.match(new URL(path, scope)))) {
          const copy = res.clone()
          try {
            writing = writing.then(() => admit(store, settings, url, copy)).catch(() => {})
            await writing
          } catch {
            /* Cache quota must never block playing. */
          }
        }
      }
      return res
    })(),
  )
}
