// Zustand halten über Neuladen: im Artifact über claude.hot, lokal (Spielwerk-Starter) über sessionStorage.
const LOCAL_KEY = 'spielwerk-hot'
export function bootWithHot({ schema, getState, start }) {
  const hot = typeof window !== 'undefined' ? window.claude?.hot : undefined
  if (!hot) {
    // Lokal: chat.js ruft vor dem Neuladen window.__hotSnapshot() auf.
    let restored = null
    try { const raw = sessionStorage.getItem(LOCAL_KEY); sessionStorage.removeItem(LOCAL_KEY); const d = raw && JSON.parse(raw, (k, v) => v === '__inf' ? Infinity : v); if (d?.schema === schema) restored = d.state } catch { }
    if (typeof window !== 'undefined') window.__hotSnapshot = () => { try { sessionStorage.setItem(LOCAL_KEY, JSON.stringify({ schema, state: getState() }, (k, v) => v === Infinity ? '__inf' : v)) } catch { } }
    start(restored); return
  }
  try { hot.snapshot(() => ({ schema, state: getState() })) } catch { }
  try { hot.ready(d => start(d && d.schema === schema ? d.state : null)) } catch { start(null) }
}
