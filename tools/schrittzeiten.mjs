// Wo bleibt die Zeit eines Auftrags? Liest dieselben Ereignisse wie claude-activity.mjs und misst je Werkzeug-Aufruf, wie lange er lief.
// Ergebnis: schritte.json im Lauf-Ordner und eine kurze Summe in laeufe.jsonl. Nur der Haupt-Claude zählt: Helfer laufen gleichzeitig.
const MODELL = /tools\/unity\/hub\.mjs\s+modell\s+\S+\s+\S/
const UNITY = /tools\/unity\/hub\.mjs\s+(kompilieren|szene|bilder|fotos)\b(?:\s+(\S+))?(?:\s+(\S+))?/
const rund = ms => Math.round(ms / 100) / 10

export function createSchrittzeiten(jetzt = Date.now) {
  const start = jetzt(), offen = new Map(), schritte = [], helfer = new Set(); let modelle = 0
  function feed(ev) {
    if (!ev) return
    const inhalt = Array.isArray(ev.message?.content) ? ev.message.content : []
    if (ev.type === 'assistant') modelle += inhalt.filter(c => c.type === 'tool_use' && c.name === 'Bash' && MODELL.test(String(c.input?.command || ''))).length
    if (ev.parent_tool_use_id) return
    if (ev.type === 'assistant') for (const c of inhalt) if (c.type === 'tool_use') {
      const i = c.input || {}, u = c.name === 'Bash' && String(i.command || '').match(UNITY)
      if (/^(Agent|Task)$/.test(c.name)) helfer.add(c.id)
      offen.set(c.id, { bei: jetzt(), art: u ? u[1] : c.name, was: u ? u.slice(2).filter(Boolean).join(' ') : String(i.file_path || i.command || i.pattern || i.description || '').slice(-120) })
    }
    if (ev.type === 'user') for (const c of inhalt) if (c.type === 'tool_result' && offen.has(c.tool_use_id)) {
      const s = offen.get(c.tool_use_id); offen.delete(c.tool_use_id)
      schritte.push({ bei: rund(s.bei - start), secs: rund(jetzt() - s.bei), art: s.art, ...(s.was ? { was: s.was } : {}), ...(c.is_error ? { fehler: true } : {}) })
    }
  }
  const unity = () => schritte.filter(s => ['kompilieren', 'szene', 'bilder', 'fotos'].includes(s.art))
  return {
    feed, schritte: () => schritte.map(s => ({ ...s })),
    // unity = Sekunden, in denen Claude auf Unity gewartet hat · helfer = Anzahl gleichzeitiger Helfer · modelle = Modell-Läufe ohne Unity, auch die der Helfer
    summe() { const l = unity(); return { unity: Math.round(l.reduce((a, s) => a + s.secs, 0)), kompilieren: l.filter(s => s.art === 'kompilieren').length, fotos: l.filter(s => /^(fotos|bilder)$/.test(s.art)).length, schritte: schritte.length, helfer: helfer.size, modelle } },
    // Hat Claude sein Ergebnis selbst fotografiert und danach mindestens zwei Bilder geöffnet?
    selbstGesehen() { const i = schritte.findLastIndex(s => /^(fotos|bilder)$/.test(s.art) && !s.fehler); return i >= 0 && schritte.slice(i).filter(s => s.art === 'Read' && /\.jpg$/.test(s.was || '')).length >= 2 },
  }
}
