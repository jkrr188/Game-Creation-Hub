// Fertig-Checkliste im Hub (Reiter „Fertig“ + Abzeichen oben): was fehlt dem Spiel noch zum „fertig“?
// Daten kommen vom lokalen Dienst (GET/POST /api/checkliste, SSE „checkliste“/„pruefung“ über das Ereignis „spielwerk:server“).
// „Beheben“ schickt den Punkt über den normalen Chat-Weg (send → „spielwerk:send“); arbeitet Claude gerade, landet er im Eingabefeld.
const GRUPPEN = ['Läuft', 'Spielbar', 'Rahmen', 'Inhalt', 'Look', 'Technik']
const TIEFE = { kurz: 'kurze Prüfung', voll: 'gründliche Prüfung', statisch: 'nur aus dem Code' }
const OHNE_TOKEN = 'Die Checkliste gibt es im lokalen Hub (start-spielwerk.sh).'

const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const istGruen = cl => Number(cl?.score) >= 90 && !cl?.pflichtOffen
const pflichtText = n => n === 1 ? '1 Pflichtpunkt offen' : `${n} Pflichtpunkte offen`
function standText(cl) {
  const d = new Date(cl.stand)
  if (Number.isNaN(+d)) return TIEFE[cl.tiefe] || ''
  const heute = d.toDateString() === new Date().toDateString()
  const zeit = d.toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' })
  return `Stand ${heute ? 'heute' : d.toLocaleDateString('de-DE', { day: 'numeric', month: 'numeric' })}, ${zeit} · ${TIEFE[cl.tiefe] || cl.tiefe}`
}

// Zugriff auf den Dienst mit dem Schlüssel aus der Seite (nur lokaler Hub).
export function fertigApi(token) {
  const call = async (path, data) => {
    try {
      const r = await fetch(path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': token, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
      const j = await r.json().catch(() => ({}))
      return r.ok ? j : { error: j.error || 'HTTP ' + r.status }
    } catch { return { error: 'Der Spielwerk-Dienst antwortet nicht.' } }
  }
  return {
    get: slug => call('/api/checkliste?game=' + encodeURIComponent(slug)),
    pruefen: (slug, tiefe) => call('/api/checkliste', { game: slug, tiefe }),
  }
}

// pane: #pv-fertig · api: { get(slug), pruefen(slug, tiefe) } · send(text, { typ, fix, done })
export function mountFertig(pane, { slug, api, send, hatToken }) {
  const root = pane.querySelector('.pane-scroll') || pane
  const badge = document.getElementById('fertigBadge')
  root.replaceChildren()
  if (!hatToken) {
    const blk = h('section', 'blk'); blk.append(h('h2', 'cap', 'Fertig-Checkliste'), h('p', 'hint fertig-aus', OHNE_TOKEN))
    root.append(blk)
    if (badge) badge.hidden = true
    return
  }
  let cl = null, laeuft = false, busy = false, msg = ''
  const kopf = h('section', 'blk fertig-kopf')
  const liste = h('div', 'fertig-liste')
  root.append(kopf, liste)
  if (badge) badge.onclick = () => oeffnen()

  function oeffnen() {
    const app = document.getElementById('app')
    // Arbeitsbereich ohne Werkstatt-Leiste (Entwurf/Vorschau) → Bearbeiten; schmale Fenster: Leiste aufklappen
    if (['create', 'play'].includes(app?.dataset.layout)) document.querySelector('.workspace-modes [data-id=edit]')?.click()
    const pb = document.getElementById('panelBtn')
    if (pb && getComputedStyle(pb).display !== 'none' && pb.getAttribute('aria-expanded') !== 'true') pb.click()
    const tab = document.getElementById('tab-fertig'); tab?.click(); tab?.focus()
  }

  function zeigeBadge() {
    if (!badge) return
    badge.hidden = !cl
    if (badge.hidden) return
    badge.textContent = `Fertig ${cl.score} %`
    badge.classList.toggle('gruen', istGruen(cl))
    badge.classList.toggle('laeuft', laeuft)
    badge.title = (cl.pflichtOffen ? pflichtText(cl.pflichtOffen) : istGruen(cl) ? 'Alles Wichtige erfüllt' : 'Keine Pflicht offen') + ' · Fertig-Checkliste öffnen'
  }

  function knopf(text, tiefe, id) {
    const b = h('button', 'ghost sm', text); b.type = 'button'; if (id) b.id = id
    b.disabled = busy || laeuft
    b.title = tiefe === 'voll' ? 'Bot spielt das Spiel, misst Leistung und beide Looks. Dauert länger.' : 'Start, Fehler, Bild und Steuerung. Dauert etwa eine Minute.'
    b.onclick = async () => {
      laeuft = true; msg = ''; zeichne()
      const r = await api.pruefen(slug, tiefe)
      if (r.error) { laeuft = false; msg = r.error; zeichne() }
    }
    return b
  }

  function zeichne() {
    kopf.replaceChildren()
    kopf.dataset.lauf = cl?.lauf || ''
    const titel = h('h2', 'cap')
    if (cl) {
      const z = h('span', 'fertig-score' + (istGruen(cl) ? ' gruen' : ''), `Fertig ${cl.score} %`)
      titel.append(z, h('span', 'fertig-pflicht', cl.pflichtOffen ? pflichtText(cl.pflichtOffen) : istGruen(cl) ? 'fertig' : 'keine Pflicht offen'))
    } else titel.append(h('span', 'fertig-score', 'Fertig-Checkliste'))
    kopf.append(titel)
    kopf.append(h('p', 'small fertig-stand', laeuft ? 'Dienst prüft das Spiel …' : cl ? standText(cl) : 'Noch nicht geprüft. „Jetzt prüfen“ misst, was zum Fertig-Sein fehlt.'))
    if (cl?.verfuegbar === false) kopf.append(h('p', 'small', 'Ohne Prüf-Browser: nur Punkte, die im Code stehen.'))
    const row = h('div', 'row fertig-knoepfe')
    row.append(knopf('Jetzt prüfen', 'kurz', 'fertigPruefen'), knopf('Gründlich prüfen', 'voll', 'fertigVoll'))
    kopf.append(row)
    const m = h('p', 'small fertig-msg', msg); m.setAttribute('role', 'status'); kopf.append(m)
    zeichneListe()
    zeigeBadge()
  }

  function zeichneListe() {
    const offenVorher = new Set([...liste.querySelectorAll('details')].filter(d => d.open).map(d => d.dataset.gruppe))
    const erstesMal = !liste.children.length
    liste.replaceChildren()
    if (!cl?.punkte?.length) return
    for (const g of GRUPPEN) {
      const punkte = cl.punkte.filter(p => p.gruppe === g)
      if (!punkte.length) continue
      const offen = punkte.filter(p => p.ok === false).length, gemessen = punkte.filter(p => p.ok !== null).length
      const d = h('details', 'fgruppe' + (offen ? ' offen' : '')); d.dataset.gruppe = g
      d.open = erstesMal ? offen > 0 : offenVorher.has(g) || offen > 0
      const sum = h('summary')
      sum.append(h('span', 'fg-name', g), h('span', 'fg-zahl', offen ? `${offen} offen` : gemessen ? `${gemessen}/${punkte.length} ok` : 'nicht gemessen'))
      const ul = h('ul')
      for (const p of punkte) ul.append(zeile(p))
      d.append(sum, ul); liste.append(d)
    }
  }

  function zeile(p) {
    const st = p.ok === true ? 'ok' : p.ok === false ? 'fehlt' : 'leer'
    const li = h('li', `fpunkt ${st}${p.alt ? ' alt' : ''}`); li.dataset.id = p.id
    const mk = h('span', 'fp-mk', p.ok === true ? '✔' : p.ok === false ? '✖' : '–'); mk.setAttribute('aria-hidden', 'true')
    const body = h('div', 'fp-body')
    const t = h('span', 'fp-text', p.text)
    const sr = h('span', 'sr', p.ok === true ? 'erfüllt: ' : p.ok === false ? 'offen: ' : 'nicht gemessen: '); t.prepend(sr)
    if (p.pflicht) t.append(h('span', 'fp-pflicht', 'Pflicht'))
    body.append(t)
    const detail = [p.detail, p.alt ? '(ältere Prüfung)' : ''].filter(Boolean).join(' ')
    if (detail) body.append(h('span', 'fp-detail', detail))
    li.append(mk, body)
    if (p.ok === false && p.fix?.text) {
      const b = h('button', 'ghost sm fix', 'Beheben'); b.type = 'button'
      b.title = busy ? 'Claude arbeitet gerade: der Auftrag kommt ins Chat-Feld' : 'Claude behebt diesen Punkt'
      b.onclick = () => {
        b.disabled = true
        const extra = { typ: p.fix.typ, fix: { punkt: p.id } }
        if (busy) { dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: p.fix.text, typ: p.fix.typ } })); b.textContent = 'Steht im Chat-Feld'; return }
        send(p.fix.text, { ...extra, done: r => { b.textContent = r === 'sent' ? 'An Claude geschickt' : r === 'draft' ? 'Steht im Chat-Feld' : 'Beheben'; if (r !== 'sent' && r !== 'draft') b.disabled = false } })
      }
      li.append(b)
    }
    return li
  }

  async function laden() {
    const r = await api.get(slug)
    if (r.error) { msg = r.error; return zeichne() }
    cl = r.checkliste || null; laeuft = !!r.laeuft
    zeichne()
  }

  addEventListener('spielwerk:server', e => {
    const ev = e.detail || {}
    if (ev.type === 'hello') { const b = !!ev.busy; if (b !== busy) { busy = b; zeichne() } }
    else if (ev.type === 'busy') { busy = !!ev.v; zeichne() }
    else if (ev.type === 'checkliste' && ev.slug === slug) { cl = ev.checkliste || cl; laeuft = false; msg = ''; zeichne() }
  })
  addEventListener('spielwerk:pruefung', e => {
    const v = !!e.detail?.v
    if (v === laeuft) return
    laeuft = v
    zeichne()
  })
  zeichne()
  laden()
}
