// Einheitliches Spielende und Fehler-Liste für die Laufzeiten trail, rally, moto, huepf und car
// (foot hat beides schon: foot/kontext.js melde/S.fehler, foot/einsatz.js g.ergebnis).
//
// ergebnis(geschafft, grund, werte) → { geschafft, grund, werte: [{ name, wert }] }
//   Steht am Ende in g.ergebnis und geht als o.ergebnis an hud.gameOver(punkte, 0, { title, text, ergebnis }).
//   grund: 'ziel' (geschafft), sonst z. B. 'wrack', 'ende'. wert: Zahl oder fertiger Text ('1:23.45').
//   Werte ohne Inhalt (null, undefined, '') fallen weg.
export function ergebnis(geschafft, grund, werte = []) {
  return {
    geschafft: !!geschafft,
    grund: String(grund || (geschafft ? 'ziel' : 'ende')),
    werte: werte
      .filter((w) => w && w.name && w.wert != null && w.wert !== '' && !Number.isNaN(w.wert))
      .map((w) => ({ name: String(w.name), wert: w.wert })),
  }
}

// fehlerListe({ zeit }) → { liste, melde(hook, e), fang(hook, fn) }
//   liste: [{ hook, msg, zeit }], höchstens 50 Einträge (das ist api.errors()). melde schreibt dazu in die Konsole,
//   solange die Liste nicht voll ist – ein Fehler in jedem Schritt flutet sie so nicht. fang(hook, fn) ruft fn,
//   fängt einen Fehler ab, meldet ihn und gibt dann undefined zurück: das Spiel läuft weiter.
export function fehlerListe({ zeit } = {}) {
  const liste = []
  function melde(hook, e) {
    if (liste.length >= 50) return
    console.error('Fehler in', hook, e)
    let t = null
    try {
      t = zeit?.() ?? null
    } catch {}
    liste.push({ hook: String(hook), msg: String(e?.message || e), zeit: t })
  }
  function fang(hook, fn) {
    try {
      return fn()
    } catch (e) {
      melde(hook, e)
    }
  }
  return { liste, melde, fang }
}
