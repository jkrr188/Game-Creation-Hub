// Wegenetz: Knoten im Raum, Kanten in beide Richtungen, kürzester Weg mit A* (Binär-Heap).
// Rein: kein three, kein DOM. Die Suche legt nach dem ersten Lauf nichts mehr an außer dem Ergebnis.
//
//   const n = createNetz()
//   const a = n.knoten(0, 0, 0, 'tuer'), b = n.knoten(4, 0, 0)
//   n.kante(a, b)                                  // Kosten = Luftlinie, sonst als dritte Angabe
//   n.weg(a, b, { strafe: (von, zu) => gefahr(zu) })   // Zusatzkosten je Kante → Flankenwege; Infinity sperrt

/** createNetz() → { knoten, kante, naechster, weg, pos, tag, nachbarn, groesse } */
export function createNetz() {
  const xs = [], ys = [], zs = [], tags = []
  const nachbar = [], kosten = []     // je Knoten: Nachbar-IDs und Kantenkosten
  let hFaktor = 1                     // kleinstes Verhältnis Kosten/Luftlinie: hält die Schätzung zulässig
  // Suchpuffer, je Lauf über eine Marke entwertet statt geleert
  let gWert = new Float64Array(0), von = new Int32Array(0), marke = new Uint32Array(0), zu = new Uint8Array(0), lauf = 0
  const heapId = [], heapF = []

  const gibt = id => Number.isInteger(id) && id >= 0 && id < xs.length
  const luft = (a, b) => Math.hypot(xs[a] - xs[b], ys[a] - ys[b], zs[a] - zs[b])

  function knoten(x, y, z, tag = '') {
    xs.push(x); ys.push(y); zs.push(z); tags.push(tag); nachbar.push([]); kosten.push([])
    return xs.length - 1
  }
  function richtung(a, b, k) {
    const i = nachbar[a].indexOf(b)
    if (i < 0) { nachbar[a].push(b); kosten[a].push(k) } else kosten[a][i] = k
  }
  /** Verbindet a und b in beide Richtungen; dieselbe Kante noch einmal setzt nur die Kosten neu. */
  function kante(a, b, k) {
    if (!gibt(a) || !gibt(b) || a === b) return false
    const d = luft(a, b), c = Number.isFinite(k) && k > 0 ? k : d
    if (!(c > 0)) return false
    if (d > 0) hFaktor = Math.min(hFaktor, c / d)
    richtung(a, b, c); richtung(b, a, c)
    return true
  }
  /** Nächster Knoten auf ähnlicher Höhe (|dy| ≤ maxDy), sonst -1. */
  function naechster(x, y, z, { maxDy = 1.5 } = {}) {
    let best = -1, bestD = Infinity
    for (let i = 0; i < xs.length; i++) {
      if (Math.abs(ys[i] - y) > maxDy) continue
      const dx = xs[i] - x, dy = ys[i] - y, dz = zs[i] - z, d = dx * dx + dy * dy + dz * dz
      if (d < bestD) { bestD = d; best = i }
    }
    return best
  }

  function heapRein(id, f) {
    let i = heapId.length
    heapId.push(id); heapF.push(f)
    while (i > 0) {
      const p = (i - 1) >> 1
      if (heapF[p] <= f) break
      heapId[i] = heapId[p]; heapF[i] = heapF[p]; i = p
    }
    heapId[i] = id; heapF[i] = f
  }
  function heapRaus() {
    const oben = heapId[0], id = heapId.pop(), f = heapF.pop(), n = heapId.length
    if (n) {
      let i = 0
      for (;;) {
        let k = 2 * i + 1
        if (k >= n) break
        if (k + 1 < n && heapF[k + 1] < heapF[k]) k++
        if (heapF[k] >= f) break
        heapId[i] = heapId[k]; heapF[i] = heapF[k]; i = k
      }
      heapId[i] = id; heapF[i] = f
    }
    return oben
  }

  /** Kürzester Weg als Knotenliste samt Start und Ziel, null ohne Verbindung. */
  function weg(start, ziel, { strafe } = {}) {
    if (!gibt(start) || !gibt(ziel)) return null
    if (start === ziel) return [start]
    if (gWert.length < xs.length) {
      const n = Math.max(64, xs.length * 2)
      gWert = new Float64Array(n); von = new Int32Array(n); marke = new Uint32Array(n); zu = new Uint8Array(n); lauf = 0
    }
    if (++lauf > 0xfffffff0) { marke.fill(0); lauf = 1 }
    heapId.length = 0; heapF.length = 0
    gWert[start] = 0; von[start] = -1; marke[start] = lauf; zu[start] = 0
    heapRein(start, luft(start, ziel) * hFaktor)
    while (heapId.length) {
      const a = heapRaus()
      if (zu[a]) continue               // veralteter Heap-Eintrag
      if (a === ziel) {
        const pfad = []
        for (let k = ziel; k !== -1; k = von[k]) pfad.push(k)
        return pfad.reverse()
      }
      zu[a] = 1
      const nb = nachbar[a], ko = kosten[a]
      for (let i = 0; i < nb.length; i++) {
        const b = nb[i]
        if (marke[b] === lauf && zu[b]) continue
        let c = ko[i]
        if (strafe) {
          const s = strafe(a, b)
          if (s === Infinity) continue
          if (s > 0) c += s
        }
        const g = gWert[a] + c
        if (marke[b] === lauf && g >= gWert[b]) continue
        gWert[b] = g; von[b] = a; marke[b] = lauf; zu[b] = 0
        heapRein(b, g + luft(b, ziel) * hFaktor)
      }
    }
    return null
  }

  return {
    knoten, kante, naechster, weg,
    /** Lage als [x, y, z]; mit out wird das übergebene Feld befüllt (kein neues Objekt). */
    pos(id, out = [0, 0, 0]) { if (!gibt(id)) return null; out[0] = xs[id]; out[1] = ys[id]; out[2] = zs[id]; return out },
    tag: id => (gibt(id) ? tags[id] : ''),
    nachbarn: id => (gibt(id) ? nachbar[id].slice() : []),
    groesse: () => xs.length,
  }
}
