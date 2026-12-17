// Zustand halten über claude.hot: nach einer neuen Version landet man, wo man war.
export function bootWithHot({ schema, getState, start }) {
  const hot = typeof window !== 'undefined' ? window.claude?.hot : undefined
  if (!hot) { start(null); return }
  try { hot.snapshot(() => ({ schema, state: getState() })) } catch { }
  try { hot.ready(d => start(d && d.schema === schema ? d.state : null)) } catch { start(null) }
}
