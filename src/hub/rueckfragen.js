// Rückfragen-Karten im Chat: Vor dem Auftrag stellt Claude ein paar Fragen zum Anklicken.
// Wie viele, wählt Joni neben „Senden“ (0 = keine, der Auftrag geht direkt los).
const KEY = 'spielwerk-rueckfragen'
export const STUFEN = [['0', '0'], ['1-2', '1–2'], ['3-4', '3–4'], ['viele', 'so viele wie nötig']]
const kennt = v => STUFEN.some(([k]) => k === v)
export function ladeStufe() { try { const v = localStorage.getItem(KEY); if (kennt(v)) return v } catch { } return '0' }
export function merkeStufe(v) { if (kennt(v)) { try { localStorage.setItem(KEY, v) } catch { } } }

const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const knopf = (cls, text) => { const b = h('button', cls, text); b.type = 'button'; return b }

// Auswahl „Rückfragen“ für die Zeile neben „Senden“
export function stufenWahl() {
  const label = h('label', 'pick fragen-pick')
  label.title = 'Vor dem Auftrag stellt Claude kurze Fragen zum Anklicken. 0 = keine, Claude nennt dann am Ende seine Annahmen.'
  const sel = h('select'); sel.id = 'chatFragen'
  for (const [k, text] of STUFEN) { const o = h('option', null, text); o.value = k; sel.append(o) }
  sel.value = ladeStufe()
  sel.addEventListener('change', () => merkeStufe(sel.value))
  label.append(h('span', null, 'Rückfragen'), sel)
  return label
}

// Platzhalter, solange Claude die Fragen überlegt
export function warteKarte(skip) {
  const li = h('li', 'm fragen warten')
  const b = knopf('fr-skip', 'Überspringen'); b.onclick = skip
  li.append(h('span', 'fr-warte', 'Claude überlegt Rückfragen …'), b)
  return li
}

// Gewählte Antworten einsammeln. wahl[i] = Nummer der Antwort oder 'eigen', eigen[i] = eigener Text.
// Leere eigene Antworten fallen weg.
export function antwortenAus(fragen, wahl, eigen) {
  return fragen.map((f, i) => ({ frage: f.frage, antwort: String(wahl[i] === 'eigen' ? eigen[i] || '' : f.antworten[wahl[i]] ?? '').trim().slice(0, 300) })).filter(a => a.antwort)
}

// Karte mit allen Fragen. los(antworten) = „Los“, skip() = „Überspringen“.
export function karte(fragen, { los, skip }) {
  const li = h('li', 'm fragen')
  li.append(h('p', 'fr-kopf', fragen.length === 1 ? 'Eine kurze Rückfrage' : `${fragen.length} kurze Rückfragen`))
  const wahl = fragen.map(f => f.empfohlen), eigen = fragen.map(() => '')
  fragen.forEach((f, i) => {
    const box = h('div', 'fr'); box.setAttribute('role', 'group'); box.setAttribute('aria-label', f.frage)
    const reihe = h('div', 'fr-antworten'), feld = h('input', 'fr-text')
    feld.type = 'text'; feld.maxLength = 300; feld.placeholder = 'Deine Antwort'; feld.hidden = true
    feld.setAttribute('aria-label', 'Eigene Antwort: ' + f.frage)
    feld.addEventListener('input', () => { eigen[i] = feld.value })
    const knoepfe = []
    const zeige = () => { for (const [k, b] of knoepfe) b.setAttribute('aria-pressed', String(wahl[i] === k)); feld.hidden = wahl[i] !== 'eigen' }
    const nimm = k => { wahl[i] = k; zeige(); if (k === 'eigen') feld.focus() }
    f.antworten.forEach((a, k) => {
      const b = knopf('fr-a', a)
      if (k === f.empfohlen) b.append(h('span', 'fr-tag', 'Empfohlen'))
      b.onclick = () => nimm(k)
      knoepfe.push([k, b]); reihe.append(b)
    })
    const e = knopf('fr-a fr-eigen', 'Eigene Antwort'); e.onclick = () => nimm('eigen')
    knoepfe.push(['eigen', e]); reihe.append(e)
    zeige()
    box.append(h('p', 'fr-frage', f.frage), reihe, feld)
    li.append(box)
  })
  const fuss = h('div', 'fr-fuss')
  const go = knopf('send fr-los', 'Los'); go.onclick = () => los(antwortenAus(fragen, wahl, eigen))
  const sk = knopf('fr-skip', 'Überspringen'); sk.title = 'Auftrag ohne Antworten senden'; sk.onclick = skip
  fuss.append(go, sk)
  li.append(fuss)
  return li
}

// Kurze Übersicht der gewählten Antworten unter Jonis Auftrag im Verlauf
export function zusammenfassung(antworten) {
  const ul = h('ul', 'antworten')
  for (const a of antworten) { const li = h('li'); li.append(h('span', 'fr-q', a.frage + ' '), h('b', null, a.antwort)); ul.append(li) }
  return ul
}
