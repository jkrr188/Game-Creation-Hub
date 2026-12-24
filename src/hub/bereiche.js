// Oberfläche: vier Bereiche oben (Spielen · Bauen · Aussehen · Mehr). Jeder Bereich zeigt nur seine Reiter.
// Dazu die zwei Leisten: links Werkstatt (#side), rechts Chat (#chat). Ein Klick auf einen Bereich öffnet, was er braucht;
// die Knöpfe ganz links und ganz rechts in der Kopfzeile klappen sie einzeln ein und aus.
import { store } from './tune.js'

export const BEREICHE = {
  spielen: ['tab-spiel', 'tab-tasten'],
  bauen: ['tab-werte', 'tab-fertig'],
  aussehen: ['tab-ansicht', 'tab-assets'],
  mehr: ['tab-system'],
}
const SUCHBAR = ['tab-werte', 'tab-spiel', 'tab-ansicht', 'tab-tasten', 'tab-system'] // Reiter mit Suchfeld, in Sprung-Reihenfolge
const KEY = 'spielwerk-bereich', TAB = 'spielwerk-tab', JE = 'spielwerk-reiter', LEISTEN = 'spielwerk-leisten'
const $ = id => document.getElementById(id)
const breit = matchMedia('(min-width:901px)') // darunter: Werkstatt als Schublade
let bereich = '', offen = null, nachWahl = () => { }
const leisten = { side: true, chat: true }
let chats = {} // je Bereich gemerkt, ob der Chat offen ist; ohne Merker nur beim Bauen
const chatIn = b => typeof chats[b] === 'boolean' ? chats[b] : b === 'bauen'
const chatArbeitet = () => leisten.chat && !!$('chat')?.classList.contains('busy') // ein laufender Auftrag bleibt sichtbar

export const bereichVon = id => Object.keys(BEREICHE).find(b => BEREICHE[b].includes(id))
export const aktiverReiter = () => document.querySelector('#side [role=tab][aria-selected=true]')
const da = id => $(id) && !('aus' in $(id).dataset) // „Tasten“ gibt es am Handy nicht
const reiterIn = b => BEREICHE[b].filter(da)
const knoepfe = () => [...document.querySelectorAll('#areas [data-area]')]

// ---------- Leisten ----------
function syncLeisten() {
  const app = $('app'), auf = breit.matches ? leisten.side : $('side').classList.contains('open')
  app.dataset.side = leisten.side ? 'auf' : 'zu'; app.dataset.chat = leisten.chat ? 'auf' : 'zu'
  $('side').inert = !auf; $('panelBtn').setAttribute('aria-expanded', auf)
  $('schleier').hidden = breit.matches || !auf
  $('panelBtn').title = auf ? 'Werkstatt einklappen' : 'Werkstatt öffnen'
  dispatchEvent(new CustomEvent('spielwerk:leisten'))
}
export const chatOffen = () => leisten.chat
// Merken bis zum Schließen des Fensters: nach jeder Änderung von Claude lädt die Seite neu und soll gleich aussehen
export function setzeLeisten(neu) {
  Object.assign(leisten, neu)
  if ('chat' in neu) chats[bereich] = leisten.chat
  try { sessionStorage.setItem(LEISTEN, JSON.stringify({ bereich, side: leisten.side, chats })) } catch { }
  syncLeisten()
}
export function werkstattOffen(auf) {
  if (breit.matches) return setzeLeisten({ side: auf })
  $('side').classList.toggle('open', auf); syncLeisten()
  if (auf) dispatchEvent(new CustomEvent('spielwerk:schublade', { detail: 'side' })) // Handy: immer nur eine Schublade
}

// ---------- Bereich und Reiter ----------
function waehle(id, fokus) {
  for (const t of document.querySelectorAll('#side [role=tab]')) {
    const an = t.id === id
    t.setAttribute('aria-selected', an); t.tabIndex = an ? 0 : -1; $(t.getAttribute('aria-controls')).hidden = !an
  }
  offen[bereich] = id; store.set(JE, offen); store.set(TAB, id)
  $('finder').hidden = !SUCHBAR.includes(id)
  if (fokus) $(id).focus()
  nachWahl(id)
}
function setzeBereich(b) {
  bereich = b; document.body.dataset.area = b; store.set(KEY, b)
  for (const k of knoepfe()) k.setAttribute('aria-pressed', k.dataset.area === b)
  const tabs = reiterIn(b)
  for (const t of document.querySelectorAll('#side [role=tab]')) t.hidden = !tabs.includes(t.id)
  document.querySelector('#side [role=tablist]').hidden = tabs.length < 2 // ein einzelner Reiter braucht keine Reiterleiste
}
const start = b => reiterIn(b).includes(offen[b]) ? offen[b] : reiterIn(b)[0]
function wechsle(b, leiste) {
  const halten = chatArbeitet()
  if (halten) chats[b] = true
  setzeBereich(b); leisten.chat = chatIn(b)
  setzeLeisten(leiste)
}
// Der schon offene Bereich holt nur die Werkstatt zurück, der Chat bleibt, wie er ist.
export function zeigeBereich(b) {
  if (b !== bereich) wechsle(b, { side: true }); else setzeLeisten({ side: true })
  waehle(start(b))
}
// Spiel in der Bibliothek gewählt: jetzt wird gespielt. Lädt die Seite gleich neu, reicht der Merker (nachladen).
export function zumSpielen({ nachladen = false } = {}) {
  if (nachladen || !bereich) { store.set(KEY, 'spielen'); try { sessionStorage.removeItem(LEISTEN) } catch { } return }
  zeigeBereich('spielen')
  if (!breit.matches) werkstattOffen(false)
}
// Schaltet erst den Bereich, dann den Reiter. ruhig (Suche): die Leisten bleiben, wie sie sind.
export function zeigeReiter(id, { ruhig = false, fokus = false, oeffnen = false } = {}) {
  const b = bereichVon(id); if (!b || !da(id)) return
  if (b !== bereich) { if (ruhig) { setzeBereich(b); setzeLeisten({}) } else wechsle(b, { side: true }) }
  waehle(id, false)
  if (oeffnen) werkstattOffen(true)
  if (fokus) (reiterIn(b).length > 1 ? $(id) : $(id.replace('tab-', 'pv-'))).focus()
}
// Reiter mit Suchfeld: der offene, sonst einer im selben Bereich, sonst „Werte“
export function zeigeSuchbar() {
  const t = aktiverReiter()?.id
  if (!SUCHBAR.includes(t)) zeigeReiter(SUCHBAR.find(id => reiterIn(bereich).includes(id)) || 'tab-werte', { ruhig: true })
  werkstattOffen(true)
}
export const suchbareReiter = () => SUCHBAR.filter(da)

// Trefferzahl der Suche auch oben am Bereich (die Reiter der anderen Bereiche sieht man ja nicht)
export function zeigeTreffer(aktiv) {
  for (const k of knoepfe()) {
    const n = BEREICHE[k.dataset.area].reduce((s, id) => s + (+$(id)?.querySelector('.hits')?.textContent || 0), 0)
    k.querySelector('.hits').textContent = aktiv && n && k.dataset.area !== bereich ? n : ''
  }
}

// ohneTasten: reines Touch-Gerät · ohneAussehen: Unity-Spiele (Stil und Grafik stecken im Spiel selbst)
// · lokal: mit Dienst (Chat) → beim ersten Mal „Bauen“, sonst „Spielen“
export function starteBereiche({ ohneTasten, ohneAussehen, lokal, wahl }) {
  nachWahl = wahl
  if (ohneTasten) $('tab-tasten').dataset.aus = ''
  if (ohneAussehen) { for (const id of BEREICHE.aussehen) $(id).dataset.aus = ''; document.querySelector('#areas [data-area=aussehen]').hidden = true }
  offen = store.obj(JE)
  // Mit der Maus geklickt: den Fokus wieder abgeben, sonst löst die Leertaste (Springen, Handbremse) den Knopf erneut aus
  const maus = (k, fn) => { k.onclick = e => { fn(); if (e.detail > 0) k.blur() } }
  for (const k of knoepfe()) maus(k, () => {
    zeigeBereich(k.dataset.area)
    if (!breit.matches && k.dataset.area === 'spielen') werkstattOffen(false) // Schublade: „Spielen“ gibt das Spiel frei
  })
  for (const t of document.querySelectorAll('#side [role=tab]')) {
    t.onclick = () => zeigeReiter(t.id)
    t.onkeydown = e => {
      const l = reiterIn(bereich), i = l.indexOf(t.id), n = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: l.length - 1 }[e.key]
      if (n === undefined) return
      e.preventDefault(); waehle(l[(n + l.length) % l.length], true)
    }
  }
  const alt = store.get(TAB, ''), gemerkt = store.get(KEY, '')
  const b = Object.hasOwn(BEREICHE, gemerkt) && reiterIn(gemerkt).length ? gemerkt : (da(alt) && bereichVon(alt)) || (lokal ? 'bauen' : 'spielen')
  if (reiterIn(b).includes(alt)) offen[b] = alt
  setzeBereich(b); waehle(start(b))
  let l = null; try { l = JSON.parse(sessionStorage.getItem(LEISTEN)) } catch { }
  if (l?.chats && typeof l.chats === 'object') chats = { ...l.chats }
  leisten.chat = chatIn(b)
  setzeLeisten({ side: l?.bereich === b ? l.side !== false : true })
  maus($('panelBtn'), () => werkstattOffen($('panelBtn').getAttribute('aria-expanded') !== 'true'))
  // Schublade am schmalen Fenster: Tippen daneben oder Esc schließt sie
  $('schleier').onclick = () => werkstattOffen(false)
  addEventListener('keydown', e => {
    if (e.key !== 'Escape' || e.defaultPrevented || breit.matches || !$('side').classList.contains('open') || document.querySelector('dialog[open]')) return
    e.preventDefault(); werkstattOffen(false); $('panelBtn').focus()
  })
  // Schmales Fenster: die vier Bereiche wandern aus der Kopfzeile oben in die Werkstatt-Schublade
  const nav = $('areas'), platz = () => { if (breit.matches) $('topR').before(nav); else document.querySelector('#side .side-head').prepend(nav); syncLeisten() }
  breit.addEventListener('change', platz); platz()
}
