import {brief} from './quality.js'
import { chatOffen, setzeLeisten, werkstattOffen } from './bereiche.js'
import { available, context, combine, read } from './modules.js'
import { stufenWahl, warteKarte, karte, zusammenfassung } from './rueckfragen.js'
// Chat mit Claude Code – nur wenn der Hub über den lokalen Starter läuft (tools/hub-server.mjs).
// Zeigt live, was Claude tut, fasst Arbeitsschritte zusammen und bietet „Rückgängig“ pro Auftrag.
const TOKEN = document.querySelector('meta[name=spielwerk-token]')?.content
const DRAFT = 'spielwerk-draft'
const MODE_KEY = 'spielwerk-modus'
const MODES = { schnell: 'Schnell', normal: 'Normal', gruendlich: 'Gründlich', meisterwerk: 'Meisterwerk' }
const MODE_HINT = {
  schnell: 'Sonnet, wenig Denken: für Kleinigkeiten. Schont dein Limit.',
  normal: 'Opus: gut für die meisten Aufträge. Bei offenen Wünschen sieht Claude sich das Ergebnis an und bessert einmal nach.',
  gruendlich: 'Opus, viel Denken: für schwere Umbauten. Dauert länger, braucht mehr Limit.',
  meisterwerk: 'Opus, sehr viel Denken + mehrere Agenten. Gilt nur für den nächsten Auftrag, danach wieder Normal. Braucht viel Limit.',
}
const TYPEN = ['neu', 'feature', 'gefuehl', 'level', 'look', 'fehler', 'sonst'] // Auftragsarten wie in tools/auftrag.mjs
const SUGGEST_UNITY = ['Mach das Licht stimmungsvoller, wie kurz vor Sonnenuntergang', 'Die Steuerung soll sich direkter anfühlen', 'Füge Staub und Funken bei Treffern und Landungen hinzu', 'Erklär mir kurz, wie das Spiel aufgebaut ist']
const SUGGEST = ['Mach die Gegner schneller und aggressiver', 'Neue Waffe: Flammenwerfer mit kurzer Reichweite', 'Füge eine Nacht-Arena mit Scheinwerfern hinzu', 'Erklär mir kurz, wie das Spiel aufgebaut ist']

// 'claude-opus-5-6' → 'Opus 5.6'; Unbekanntes und Haiku (nur Hilfsarbeiten) → ''
const modellName = id => { const [, n, a, b] = String(id).match(/^claude-(opus|sonnet|fable)-(\d+)(?:-(\d{1,2}))?(?!\d)/) || []; return n ? n[0].toUpperCase() + n.slice(1) + ' ' + a + (b ? '.' + b : '') : '' }

async function api(path, data) {
  try {
    const r = await fetch(path, { method: data ? 'POST' : 'GET', headers: { 'x-spielwerk-token': TOKEN, 'content-type': 'application/json' }, body: data ? JSON.stringify(data) : undefined })
    if (r.status === 403) { waitAndReload(); return { error: 'Spielwerk wurde neu gestartet. Die Seite lädt gleich neu.' } }
    return await r.json().catch(() => ({ error: 'HTTP ' + r.status }))
  } catch { waitAndReload(); return { error: 'Der Spielwerk-Dienst antwortet nicht. Starte Spielwerk mit Doppelklick neu.' } }
}
// Dienst neu gestartet (neuer Schlüssel) oder kurz weg: warten, bis er antwortet, dann Seite neu laden.
let waiting = false
function waitAndReload() {
  if (waiting) return; waiting = true
  const tick = async () => { try { if ((await fetch('/api/ping')).ok) { saveDraft(); window.__hotSnapshot?.(); return location.reload() } } catch { } setTimeout(tick, 2000) }
  setTimeout(tick, 1500)
}
let offen = null // Auftrag, der gerade auf Rückfragen wartet: { text, li }
function saveDraft() { try { const v = document.getElementById('chatIn')?.value || offen?.text; if (v) sessionStorage.setItem(DRAFT, v) } catch { } }

// ---------- kleine Helfer ----------
const h = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e }
const mmss = s => { s = Math.max(0, Math.round(s)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}` }
const ktok = n => n >= 1e6 ? `${(n / 1e6).toLocaleString('de-DE', { maximumFractionDigits: 1 })} Mio. Tokens` : n >= 1000 ? `${Math.round(n / 1000)}k Tokens` : `${n} Tokens`
const pct = v => `${Math.round(v * 100)} %`
const kb = n => n < 1024 ? `${n} Zeichen` : `${(n / 1024).toFixed(n < 10240 ? 1 : 0)} KB`
// Sehr kleines Markdown: Absätze, Listen, **fett**, `code`, ```Blöcke``` – sicher über DOM statt innerHTML.
function inline(el, text) {
  for (const part of text.split(/(\*\*[^*]+\*\*|`[^`]+`)/)) {
    if (!part) continue
    if (part.startsWith('**') && part.endsWith('**')) el.append(h('strong', null, part.slice(2, -2)))
    else if (part.startsWith('`') && part.endsWith('`')) el.append(h('code', null, part.slice(1, -1)))
    else el.append(part)
  }
}
function markdown(text) {
  const box = h('div', 'md'); let list = null, code = null
  for (const line of text.split('\n')) {
    if (line.trim().startsWith('```')) { if (code) { box.append(code); code = null } else code = h('pre'); continue }
    if (code) { code.textContent += (code.textContent ? '\n' : '') + line; continue }
    const li = line.match(/^\s*(?:[-*•]|\d+[.)])\s+(.*)/)
    if (li) { if (!list) { list = h(/^\s*\d/.test(line) ? 'ol' : 'ul'); box.append(list) } const item = h('li'); inline(item, li[1]); list.append(item); continue }
    list = null
    if (!line.trim()) continue
    const hd = line.match(/^#{1,4}\s+(.*)/)
    const p = h(hd ? 'h4' : 'p'); inline(p, hd ? hd[1] : line); box.append(p)
  }
  if (code) box.append(code)
  return box
}

export function startChat(project, editor) {
  if (!TOKEN) return
  const app = document.getElementById('app')
  app.classList.add('local')
  // Bauen: Neues Spiel (Studio) · Bausteine (Workbench) · Versionen (Forge); Mehr: Technik
  const bau = document.getElementById('bauKnoepfe'), create = document.getElementById('newGame')
  const desk = bau.querySelector('.desk-open'), forge = bau.querySelector('.forge-launch'), technik = document.getElementById('technikBtn')
  bau.hidden = false
  // Unity-Spiele: Bausteine, Versionen und Technik arbeiten mit der WebGL-Vorschau, die es dort nicht gibt
  const unity = editor.runtime === 'unity'
  technik.hidden = desk.hidden = forge.hidden = unity
  bau.classList.toggle('einer', unity)
  const werkbank = async abschnitt => (await import('./workbench.js')).openWorkbench(project, editor, input.value, abschnitt)
  desk.onclick = () => werkbank(0)
  technik.onclick = () => werkbank(2)
  const el = h('aside', 'chat'); el.id = 'chat'; el.setAttribute('aria-label', 'Chat mit Claude')
  el.innerHTML = `
    <div class="chat-head">
      <div class="who"><b>Claude</b><span id="chatState" class="state"></span></div>
      <button id="chatAmpel" class="ampel" type="button" aria-expanded="false" aria-controls="ampelInfo" hidden><span class="dot" aria-hidden="true"></span><span class="pct"></span></button>
      <button id="chatNew" class="ghost sm" title="Neues Gespräch beginnen. Das Spiel bleibt, wie es ist.">Neu</button>
      <button id="chatSave" class="ghost sm strong" title="Speichern und auf GitHub hochladen">Speichern</button>
    </div>
    <p id="ampelInfo" class="ampel-info" hidden></p>
    <div class="power">
      <div id="chatModes" class="modes" role="radiogroup" aria-label="Modus">${Object.entries(MODES).map(([k, v]) => `<button type="button" role="radio" class="mode" data-mode="${k}" aria-checked="false">${v}</button>`).join('')}</div>
      <p id="powerHint" class="power-hint"></p>
      <details id="chatAdv" class="adv"><summary>Erweitert</summary>
        <div class="adv-row">
          <label class="pick" title="Standard: wie in Claude Code eingestellt. Sonnet: schnell. Opus: am stärksten. Haiku: sehr schnell, für Kleinigkeiten."><span>Modell</span><select id="chatModel"></select></label>
          <label class="pick" title="Wie gründlich Claude nachdenkt. Höher = bessere Ergebnisse bei schweren Aufgaben, dauert länger und braucht mehr von deinem Limit."><span>Denken</span><select id="chatEffort"></select></label>
          <button id="chatUltra" class="ultra" type="button" aria-pressed="false" title="Ultracode: Claude verteilt große Aufgaben auf mehrere Agenten (Entwürfe vergleichen, parallel bauen, gegenprüfen).">Ultracode</button>
        </div>
      </details>
    </div>
    <ol id="chatLog" class="chat-log"></ol>
    <section id="live" class="live" hidden aria-live="polite">
      <div class="tape" aria-hidden="true"></div>
      <div class="live-row"><span id="liveLabel" class="live-label">startet …</span><span id="liveTime" class="live-time">0:00</span></div>
      <div id="liveSub" class="live-sub"></div>
      <ol id="phasen" class="phasen" aria-label="Phasen des Auftrags" hidden></ol>
      <div id="liveBg" class="live-bg" hidden><span class="bg-desc"></span><span class="bg-last"></span></div>
      <div id="liveTask" class="live-task"></div>
      <div id="liveWarn" class="live-warn" hidden></div>
      <div class="live-foot"><span id="liveTotal" class="live-total"></span><button id="chatStop" class="ghost sm danger" type="button">Stopp</button></div>
    </section>
    <p id="pruefHint" class="pruef-hint" role="status" hidden>Dienst prüft das Spiel …</p>
    <form id="chatForm" class="chat-form">
      <textarea id="chatIn" rows="3" placeholder="Was soll sich am Spiel ändern?" aria-label="Nachricht an Claude"></textarea>
      <div class="form-row"><span class="kbd-hint">Enter sendet · Shift+Enter neue Zeile</span><button id="chatSend" class="send" type="submit">Senden</button></div>
    </form>`
  app.append(el)
  const btn = h('button', 'ib'); btn.id = 'chatBtn'; btn.type = 'button'; btn.setAttribute('aria-controls', 'chat')
  btn.innerHTML = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3.4 2.8h9.2a1.4 1.4 0 0 1 1.4 1.4v5.4a1.4 1.4 0 0 1-1.4 1.4H7.4l-3 2.4V11h-1A1.4 1.4 0 0 1 2 9.6V4.2a1.4 1.4 0 0 1 1.4-1.4z"/></svg><span>Chat</span>'
  // Breites Fenster: eigene Spalte (ein- und ausklappbar). Schmal: Schublade. Geschlossen darf sie keinen Fokus bekommen.
  const drawer = matchMedia('(max-width:1240px)')
  const chatDa = () => drawer.matches ? el.classList.contains('open') : chatOffen()
  const syncChat = () => { const o = chatDa(); el.inert = !o; btn.setAttribute('aria-expanded', o); btn.title = o ? 'Chat einklappen' : 'Chat mit Claude öffnen' }
  function zeigeChat(auf) {
    if (auf === chatDa()) return
    if (!drawer.matches) return setzeLeisten({ chat: auf }) // meldet sich über spielwerk:leisten
    el.classList.toggle('open', auf); syncChat()
    if (auf && matchMedia('(max-width:900px)').matches) werkstattOffen(false)
  }
  btn.onclick = () => { const o = !chatDa(); zeigeChat(o); if (o) document.getElementById('chatIn').focus() }
  drawer.addEventListener('change', syncChat)
  addEventListener('spielwerk:leisten', syncChat)
  addEventListener('spielwerk:schublade', () => zeigeChat(false))
  document.getElementById('topR').append(btn)

  const $ = id => document.getElementById(id)
  const log = $('chatLog'), input = $('chatIn')
  const fragenWahl = stufenWahl()
  $('chatSend').before(fragenWahl)
  window.addEventListener('sw-idea',async e=>(await import('./studio.js')).openStudio(api,e.detail))
  create.onclick = async () => (await import('./studio.js')).openStudio(api, input.value)
  if (!unity) import('./forge.js').then(m => m.mountForge({ project, editor, input, launch: forge, api }))
  const local = h('button', 'local-match')
  local.type = 'button'; local.hidden = true
  // Fast path for compatible modules. Editing code still requires Send.
  const instant=h('button','instant-module')
  instant.type='button';instant.hidden=true
  local.onclick=()=>desk.click()
  input.after(instant)
  const proposal=()=>combine(suggestions.filter(([,pattern])=>pattern.test(input.value)))
  instant.onclick=()=>{
    const ui=editor.controls()
    if(!ui?.apply||ui.comparing)return
    const plan=proposal()
    const rows=editor.rows.filter(row=>Object.hasOwn(plan.values,row.key))
    if(plan.conflicts.length||rows.some(row=>row.restart))return
    const before=rows.map(row=>[row,read(editor.game,row.key)])
    for(const row of rows)ui.apply(row,plan.values[row.key])
    const undo=h('button','ghost sm','Rückgängig')
    undo.type='button'
    undo.onclick=()=>{
      if(ui.comparing)return
      for(const [row,value] of before)if(read(editor.game,row.key)===plan.values[row.key])ui.apply(row,value)
      undo.remove()
    }
    const note=h('li','m',instant.textContent+' · lokal aktiv. '+(editor.runtime==='moto'&&/whip/i.test(input.value)?'In der Luft A/D halten, vor der Landung loslassen. ':''))
    note.append(undo);log.append(note);scroll()
    input.value='';match()
  }
  input.after(local)
  const suggestions = available(editor.runtime, editor.rows)
  function match() {
    const names = suggestions.filter(([, pattern]) => pattern.test(input.value)).map(([name]) => name)
    const p=proposal()
    instant.hidden=!names.length||!!p.conflicts.length||editor.rows.some(r=>r.restart&&Object.hasOwn(p.values,r.key))
    instant.textContent='Direkt spielen · '+names.join(' + ')
    local.hidden = !names.length
    local.textContent = 'Lokal prüfen · ' + names.join(' + ')
  }
  input.addEventListener('input', match)
  input.form.addEventListener('submit', () => { instant.hidden=local.hidden = true })
  let busy = false, act = null, offset = 0, liveBubble = null, steps = null, models = {}, efforts = {}, ultra = false, mode = 'normal', limits = null, baseTitle = document.title
  try { input.value = sessionStorage.getItem(DRAFT) || ''; sessionStorage.removeItem(DRAFT) } catch { }
  match()
  // Werte aus dem Hub („An Claude geben“): ins Feld schreiben, nicht selbst senden.
  // detail: Text oder { text, typ } – der Typ geht beim nächsten Senden mit, solange das Feld nicht geleert wurde.
  let entwurfTyp = null
  input.addEventListener('input', () => { if (!input.value.trim()) entwurfTyp = null })
  addEventListener('spielwerk:draft', e => {
    const d = e.detail, t = String(typeof d === 'string' ? d : d?.text || '').trim(); if (!t) return
    entwurfTyp = typeof d === 'object' && TYPEN.includes(d?.typ) ? d.typ : input.value.trim() ? entwurfTyp : null
    input.value = input.value.trim() ? input.value.trimEnd() + '\n\n' + t : t
    match()
    zeigeChat(true)
    input.focus(); input.setSelectionRange(input.value.length, input.value.length); input.scrollTop = input.scrollHeight
  })

  // Auftrag von außen (z. B. „Einbauen lassen“ im Assets-Reiter): Joni hat ausdrücklich geklickt → direkt senden.
  // Arbeitet Claude gerade, landet er im Feld und wird nicht gesendet.
  // detail: Text oder { text, typ, fix: { punkt }, done } – läuft über send() (mit Spiel-Rahmen und Kennung), ohne Rückfragen.
  addEventListener('spielwerk:send', async e => {
    const d = e.detail || {}, t = String(typeof d === 'string' ? d : d.text || '').trim(), done = typeof d.done === 'function' ? d.done : () => { }
    const typ = TYPEN.includes(d.typ) ? d.typ : undefined, fix = typeof d.fix?.punkt === 'string' ? { punkt: d.fix.punkt } : undefined
    if (!t && !fix) return done('leer')
    zeigeChat(true)
    const entwurf = () => { dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: t, typ } })); done('draft') }
    if (busy) return entwurf()
    const r = await post(t, { typ, fix })
    if (r.error) { if (/arbeitet|Speichere/.test(r.error)) return entwurf(); add({ role: 'error', text: r.error }); return done(r.error) }
    done('sent')
  })

  // Am Ende „kleben“, außer Joni hat selbst hochgescrollt (vor dem Anhängen gemessen).
  let pinned = true
  log.addEventListener('scroll', () => { pinned = log.scrollHeight - log.scrollTop - log.clientHeight < 40 })
  const fineText = o => [o.model ? models[o.model] || o.model : '', o.effort ? 'Denken ' + (efforts[o.effort] || o.effort).toLowerCase() : '', o.ultracode ? 'Ultracode' : ''].filter(Boolean).join(' · ')
  const powerText = o => o.mode in MODES ? MODES[o.mode] : fineText(o)
  function showSettings(o) {
    $('chatModel').value = o.model || ''; $('chatEffort').value = o.effort || ''
    ultra = !!o.ultracode; $('chatUltra').setAttribute('aria-pressed', ultra)
    mode = o.mode || 'eigen'
    for (const b of $('chatModes').children) { const on = b.dataset.mode === mode; b.setAttribute('aria-checked', on); b.tabIndex = on || (!(mode in MODES) && b.dataset.mode === 'normal') ? 0 : -1 }
    let hint = MODE_HINT[mode] || `Eigene Einstellung: ${fineText(o) || 'Standard'}.`
    if (o.reset === 'meisterwerk') hint = 'Meisterwerk läuft für diesen Auftrag. Danach ist wieder Normal eingestellt.'
    $('powerHint').textContent = hint
    $('powerHint').classList.toggle('heavy', mode === 'meisterwerk' || mode === 'gruendlich' || o.reset === 'meisterwerk')
    if (mode !== 'meisterwerk') { try { localStorage.setItem(MODE_KEY, mode) } catch { } }
  }
  // Limit-Ampel: grün < 60 %, gelb < 85 %, rot ab 85 % (höheres der beiden Fenster).
  // Werte älter als 5 Stunden zählen nicht mehr (Fenster ist inzwischen neu).
  const OLD = 5 * 3600e3
  const fresh = k => limits?.[k] != null && !(limits[k + 'At'] && Date.now() - limits[k + 'At'] > OLD) ? limits[k] : null
  const limitMax = () => Math.max(fresh('five') ?? -1, fresh('week') ?? -1)
  const limitLevel = () => { const v = limitMax(); return v < 0 ? null : v < 0.6 ? 'gruen' : v < 0.85 ? 'gelb' : 'rot' }
  const limitText = () => [fresh('five') != null ? `5 Std: ${pct(fresh('five'))}` : '', fresh('week') != null ? `Woche: ${pct(fresh('week'))}` : ''].filter(Boolean).join(' · ')
  const LEVEL = { gruen: 'im grünen Bereich', gelb: 'halb verbraucht', rot: 'fast aufgebraucht' }
  function showLimits(l) {
    if (l) limits = l
    const a = $('chatAmpel'), lv = limitLevel()
    a.hidden = !lv; if (!lv) { $('ampelInfo').hidden = true; a.setAttribute('aria-expanded', false); return }
    a.dataset.level = lv; a.title = limitText(); a.querySelector('.pct').textContent = pct(limitMax())
    a.setAttribute('aria-label', `Claude-Limit ${LEVEL[lv]}: ${limitText()}`)
    $('ampelInfo').textContent = `Dein Claude-Limit ist ${LEVEL[lv]}: ${limitText()}. Gründlich und Meisterwerk brauchen am meisten.`
  }
  setInterval(() => showLimits(), 60000) // alte Werte ausblenden
  const scroll = () => { if (pinned) log.scrollTop = log.scrollHeight }
  try {
    const pending = sessionStorage.getItem('studio-next')
    if (pending) {
      sessionStorage.removeItem('studio-next')
      const draft = JSON.parse(pending)
      if (draft.slug === project) dispatchEvent(new CustomEvent('spielwerk:draft', { detail: { text: draft.text, typ: draft.typ } }))
    }
  } catch { /* Auch ohne Sitzungsspeicher bleibt der Chat nutzbar. */ }
  const client=crypto.randomUUID?.()||Array.from(crypto.getRandomValues(new Uint32Array(4))).join('-')
  // extra: { antworten } aus den Rückfragen-Karten oder { annahmen: true } (ohne Antworten: Claude nennt seine Annahmen),
  // { typ } (Auftragsart von der Quelle), { fix: { punkt } } (Fertig-Checkliste), { develop: true } (Studio)
  const post = (text, { develop, typ, fix, ...extra } = {}) => api('/api/chat', { text, project, context: context(project, editor), client,
    quality: { ...brief(project, editor, text), develop: develop === true }, ...(typ ? { typ } : {}), ...(fix ? { fix } : {}), ...extra })
  const send = async (text, extra) => { const r = await post(text, extra); if (r.error) add({ role: 'error', text: r.error }); return !r.error }

  // ---------- Rückfragen vor dem Auftrag ----------
  // Auftrag ohne Antworten senden; klappt das nicht, steht er wieder im Feld.
  const direkt = async (text, typ) => { if (!(await send(text, { annahmen: true, typ })) && !input.value.trim()) input.value = text }
  function fragenWeg() { offen?.li.remove(); offen = null }
  async function fragenRunde(text, typ) {
    fragenWeg()
    const runde = offen = { text, li: null }
    const ende = antworten => { if (offen !== runde) return; fragenWeg(); return antworten?.length ? send(text, { antworten, typ }).then(ok => { if (!ok && !input.value.trim()) input.value = text }) : direkt(text, typ) }
    runde.li = warteKarte(() => ende())
    log.append(runde.li); pinned = true; scroll()
    const r = await api('/api/fragen', { text, project, context: context(project, editor), stufe: fragenWahl.querySelector('select').value })
    if (offen !== runde) return // inzwischen übersprungen oder neuer Auftrag
    if (!r.fragen?.length) return ende() // keine Fragen oder Fehler: nie aufhalten
    const k = karte(r.fragen, { los: ende, skip: () => ende() })
    runde.li.replaceWith(k); runde.li = k; pinned = true; scroll()
    // Fokus nur holen, wenn Joni nicht schon weiterschreibt (sonst löst ein Tastendruck „Los“ aus)
    if (!input.value && (document.activeElement === input || document.activeElement === document.body)) k.querySelector('.fr-los')?.focus()
  }

  // ---------- Einträge ----------
  const hier = m => !m.project || m.project === project // jedes Spiel hat sein eigenes Gespräch; Meldungen ohne Spiel gelten überall
  function add(m) {
    if (m.role !== 'tool') steps = null
    if (m.role === 'tool') {
      if (!steps) {
        steps = h('details', 'steps'); const sum = h('summary'); sum.append(h('span', 'n'), h('span', 'last'))
        steps.append(sum, h('ol')); const li = h('li', 'm steps-wrap'); li.append(steps); log.append(li)
      }
      const row = h('li', m.denied ? 'denied' : '', m.text); steps.querySelector('ol').append(row)
      const n = steps.querySelector('ol').children.length
      steps.querySelector('.n').textContent = n === 1 ? '1 Schritt' : `${n} Schritte`
      steps.querySelector('.last').textContent = m.text
      return scroll()
    }
    if (m.role === 'claude' && liveBubble) { liveBubble.remove(); liveBubble = null }
    const li = h('li', 'm ' + m.role)
    if (m.role === 'user' && (powerText(m) || m.antworten?.length)) { li.textContent = m.text; if (m.antworten?.length) li.append(zusammenfassung(m.antworten)); if (powerText(m)) li.append(h('span', 'badge', powerText(m))); log.append(li); return scroll() }
    if (m.role === 'claude') li.append(markdown(m.text))
    else if (m.role === 'done') {
      li.classList.add(m.stopped ? 'stopped' : m.ok ? 'ok' : 'failed')
      const stats = [`${mmss(m.secs)} min`]
      if (m.usage?.tokens) stats.push(ktok(m.usage.tokens))
      if (m.mode in MODES) stats.push(MODES[m.mode])
      // Modelle, die wirklich gearbeitet haben (aus dem Ergebnis von Claude Code), z. B. „Opus 5.6“
      const echt = [...new Set((m.usage?.models || []).map(modellName).filter(Boolean))]
      if (echt.length) stats.push(echt.join(' + '))
      // Ausweich-Modell: Opus gewählt, aber nur Sonnet hat gearbeitet
      const used = m.usage?.models || []
      if (m.model === 'opus' && used.some(x => /sonnet/i.test(x)) && !used.some(x => /opus/i.test(x))) stats.push('Opus war ausgelastet, lief mit Sonnet')
      const parts = [m.stopped ? `Gestoppt nach ${mmss(m.secs)}` : m.ok ? `Fertig nach ${mmss(m.secs)}` : `Abgebrochen nach ${mmss(m.secs)}`]
      if (m.agents) parts.push(m.agents === 1 ? '1 Agent' : `${m.agents} Agenten`)
      if (m.files?.length) parts.push(m.files.length === 1 ? '1 Datei geändert' : `${m.files.length} Dateien geändert`)
      li.append(h('div', 'done-line', parts.join(' – ')))
      const sl = h('div', 'job-stats', 'Dieser Auftrag: ' + stats.join(' · '))
      if (m.usage?.cost != null) sl.title = `Entspricht etwa ${m.usage.cost.toLocaleString('de-DE', { minimumFractionDigits: 2 })} $ API-Preis (bei deinem Abo nur zur Orientierung)`
      li.append(sl)
      if (m.files?.length) { const ul = h('ul', 'files'); for (const f of m.files) ul.append(h('li', null, f)); li.append(ul) }
      if (unity && m.ok && m.files?.length) { const b = h('button', 'ghost sm strong', 'Spielen'); b.type = 'button'; b.title = 'Startet das Spiel in einem eigenen Fenster'; b.onclick = () => dispatchEvent(new CustomEvent('spielwerk:spielen')); li.append(b, ' ') }
      if (m.snap) { const b = h('button', 'ghost sm', 'Rückgängig'); b.title = 'Alle Dateien auf den Stand vor diesem Auftrag zurücksetzen'; b.onclick = () => undo(m.snap, b); li.append(b) }
    } else {
      li.textContent = m.text
      if (m.redo && m.snap) { const b = h('button', 'ghost sm', 'Doch wiederherstellen'); b.onclick = () => undo(m.snap, b); li.append(' ', b) }
      if (typeof m.fix === 'string') { const b = h('button', 'ghost sm fix', 'Claude reparieren lassen'); b.onclick = async () => { if (busy) return; b.disabled = true; if (!(await send(m.fix, { typ: 'fehler' }))) b.disabled = false }; li.append(h('br'), b) }
      else if (typeof m.fix?.punkt === 'string') {
        const b = h('button', 'ghost sm fix', 'Beheben'); b.type = 'button'; b.title = 'Claude behebt diesen Punkt der Fertig-Checkliste'
        b.onclick = async () => { if (busy) return; b.disabled = true; b.dataset.used = '1'; if (!(await send(m.text, { typ: TYPEN.includes(m.fix.typ) ? m.fix.typ : 'fehler', fix: { punkt: m.fix.punkt } }))) { b.disabled = false; b.dataset.used = '' } }
        li.append(h('br'), b)
      }
    }
    log.append(li); scroll()
  }
  async function undo(snap, b) {
    if (busy || !confirm('Alle Spiel-Dateien auf diesen Stand zurücksetzen?')) return
    b.disabled = true; b.dataset.used = '1'; const r = await api('/api/undo', { snap }); if (r.error) { add({ role: 'error', text: r.error }); b.disabled = false; b.dataset.used = '' }
  }
  function empty() {
    const li = h('li', 'm welcome')
    li.append(h('p', null, unity ? 'Beschreib, was sich am Spiel ändern soll. Claude arbeitet direkt in deinem Repo, das Spiel wird danach neu gebaut.' : 'Beschreib, was sich am Spiel ändern soll. Claude arbeitet direkt in deinem Repo, die Vorschau lädt danach neu.'))
    const row = h('div', 'suggest')
    for (const s of unity ? SUGGEST_UNITY : SUGGEST) { const b = h('button', 'chip', s); b.type = 'button'; b.onclick = () => { input.value = s; input.focus() }; row.append(b) }
    li.append(row); log.append(li)
  }
  function errorCard(text, fix) {
    if ([...log.querySelectorAll('.m.error')].some(e => e.dataset.k === text.slice(0, 200))) return
    add({ role: 'error', text, fix }); log.lastChild.dataset.k = text.slice(0, 200)
  }

  // ---------- Live-Anzeige ----------
  // kind: 'run' = Claude arbeitet (Live-Anzeige), 'save' / 'undo' = kurz beschäftigt
  function setBusy(v, kind = 'run') {
    busy = v; for (const id of ['chatSend', 'chatNew', 'chatSave', 'chatModel', 'chatEffort', 'chatUltra', 'chatFragen']) $(id).disabled = v
    for (const b of $('chatModes').children) b.disabled = v
    for (const b of log.querySelectorAll('button')) b.disabled = v || b.dataset.used === '1'
    const running = v && kind === 'run'
    if (running && $('live').hidden) { $('liveBg').hidden = true; for (const id of ['liveSub', 'liveTask', 'liveTotal']) $(id).textContent = ''; $('liveLabel').textContent = 'Startet Claude …'; $('liveTime').textContent = '0:00'; $('liveWarn').hidden = true }
    $('live').hidden = !running; el.classList.toggle('busy', running); btn.classList.toggle('busy', running)
    if (!v) { act = null; phasenLeeren(); if (liveBubble) { liveBubble.remove(); liveBubble = null } status() }
    else $('chatState').textContent = running ? 'arbeitet' : kind === 'save' ? 'speichert …' : 'setzt zurück …'
  }
  // Phasen-Leiste: ein Chip je Phase (läuft / ok / fehlt) mit Sekunden; nur für den laufenden Auftrag, weg bei „Fertig“.
  const PHASEN = { auftrag: 'Auftrag', plan: 'Plan', bauen: 'Bauen', build: 'Build', pruefen: 'Prüfen', checkliste: 'Checkliste', fix: 'Fix' }
  let phLauf = null
  function phasenLeeren() { phLauf = null; $('phasen').replaceChildren(); $('phasen').hidden = true }
  function zeigePhase(ev) {
    if (ev.nach || !PHASEN[ev.name]) return // Nachprüfung nach „Fertig“ und Handprüfung gehören nicht zum Auftrag
    if (ev.name === 'auftrag' && ev.state === 'start') { phasenLeeren(); phLauf = ev.lauf || '' }
    else if (phLauf === null ? !busy : (ev.lauf || '') !== phLauf) return
    if (phLauf === null) phLauf = ev.lauf || ''
    const box = $('phasen'); box.hidden = false
    let chip = [...box.children].reverse().find(c => c.dataset.name === ev.name && c.dataset.state === 'laeuft')
    if (ev.state === 'start' || !chip) {
      chip = h('li', 'phase'); chip.dataset.name = ev.name; chip.dataset.since = Date.now()
      chip.append(h('span', 'ph-name', PHASEN[ev.name]), h('span', 'ph-secs'))
      box.append(chip)
    }
    chip.dataset.state = ev.state === 'start' ? 'laeuft' : ev.ok ? 'ok' : 'fehlt'
    if (ev.state !== 'start') chip.querySelector('.ph-secs').textContent = Number.isFinite(ev.secs) ? fmtSecs(ev.secs) : ''
    chip.title = PHASEN[ev.name] + (ev.state === 'start' ? ' läuft' : ev.ok ? ' fertig' : ' nicht geschafft') + (ev.text ? ' · ' + ev.text : '')
    tickPhasen()
  }
  const fmtSecs = s => s < 60 ? `${s < 10 ? s.toLocaleString('de-DE', { maximumFractionDigits: 1 }) : Math.round(s)} s` : mmss(s)
  function tickPhasen() {
    for (const c of $('phasen').querySelectorAll('[data-state=laeuft]')) c.querySelector('.ph-secs').textContent = fmtSecs(Math.floor((Date.now() - c.dataset.since) / 1000))
  }
  setInterval(tickPhasen, 1000)
  function showActivity(a, live) {
    act = a; offset = Date.now() - a.now
    if (live) {
      if (!liveBubble) { liveBubble = h('li', 'm claude streaming'); log.append(liveBubble) }
      liveBubble.replaceChildren(markdown(live)); scroll()
    } else if (liveBubble && live === '') { liveBubble.remove(); liveBubble = null }
    tick()
  }
  function tick() {
    if (!act) return
    const now = Date.now() - offset, phase = (now - act.since) / 1000, total = (now - act.started) / 1000, quiet = (now - act.last) / 1000
    $('liveLabel').textContent = act.label.charAt(0).toUpperCase() + act.label.slice(1)
    $('liveTime').textContent = mmss(phase)
    const sub = []
    if (act.phase === 'werkzeug' && act.bytes > 200) sub.push(`bisher ${kb(act.bytes)} geschrieben`)
    if (act.phase === 'denkt' && act.think) sub.push(`etwa ${act.think.toLocaleString('de-DE')} Denk-Tokens`)
    $('liveSub').textContent = sub.join(' ')
    $('liveTask').textContent = act.task ? 'Aufgabe: ' + act.task : ''
    $('liveTotal').textContent = `${act.steps ? (act.steps === 1 ? '1 Schritt in ' : act.steps + ' Schritte in ') : 'läuft seit '}${mmss(total)}${powerText(act) ? ' · ' + powerText(act) : ''}`
    const bg = act.bg; $('liveBg').hidden = !bg
    if (bg) {
      $('liveBg').querySelector('.bg-desc').textContent = bg.done ? `Workflow fertig – Claude wertet aus` : `Workflow: ${bg.desc} · ${act.agents === 1 ? '1 Agent' : `${act.agents || 0} Agenten`} · ${mmss((now - bg.started) / 1000)}`
      $('liveBg').querySelector('.bg-last').textContent = bg.done ? '' : bg.last
    }
    const w = $('liveWarn')
    const at = act.limit?.resetsAt ? new Date(act.limit.resetsAt).toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' }) : ''
    if (act.limit?.status === 'rejected') { w.hidden = false; w.textContent = `Dein Claude-Limit ist erreicht${at ? `, wieder frei um ${at}` : ''}.` }
    else if (act.limit) { w.hidden = false; w.textContent = `Dein Claude-Limit ist bald erreicht${at ? ` (setzt sich um ${at} zurück)` : ''}. Claude arbeitet weiter.` }
    else if (quiet > 90) { w.hidden = false; w.textContent = `Seit ${mmss(quiet)} keine Rückmeldung von Claude. Bei großen Schritten ist das normal. Wenn es weiter hängt, drück Stopp und teil die Aufgabe auf.` }
    else w.hidden = true
  }
  setInterval(tick, 1000)

  async function status() {
    if (busy) return
    const s = await api('/api/status')
    if (!busy && s.branch) { $('chatState').textContent = `${s.changes ? `${s.changes} ungespeichert · ` : ''}${s.branch}`; $('chatState').title = `Zweig ${s.branch}` }
  }

  // ---------- Verbindung ----------
  function connect() {
    const es = new EventSource('/api/events?t=' + TOKEN)
    es.onmessage = e => {
      const ev = JSON.parse(e.data)
      dispatchEvent(new CustomEvent('spielwerk:server', { detail: ev }))
      if (ev.type === 'hello') {
        log.textContent = ''; steps = null; liveBubble = null
        pruefHinweis(false) // eine laufende Prüfung meldet sich mit dem nächsten Ereignis wieder
        if (offen) { if (!input.value.trim()) input.value = offen.text; offen = null } // wartende Rückfragen: Auftrag zurück ins Feld
        models = ev.models || {}; efforts = ev.efforts || {}
        const opts = (sel, map) => $(sel).replaceChildren(...Object.entries(map).map(([k, v]) => { const o = h('option', null, v); o.value = k; return o }))
        // Gemerkten Modus vor showSettings lesen (das schreibt den aktuellen Modus in den Speicher)
        let savedMode = null; try { savedMode = localStorage.getItem(MODE_KEY) } catch { }
        opts('chatModel', models); opts('chatEffort', efforts); showSettings(ev); showLimits(ev.limits)
        // Dienst ohne gespeicherte Einstellung (z. B. neuer Ordner): zuletzt gewählten Modus übernehmen
        if (!ev.modeSaved && !ev.busy && savedMode && savedMode !== ev.mode && savedMode in MODES && savedMode !== 'meisterwerk') api('/api/settings', { mode: savedMode })
        const verlauf = ev.history.filter(hier)
        if (!verlauf.length) empty()
        verlauf.forEach(add); setBusy(ev.busy, ev.kind || 'run'); pinned = true; log.scrollTop = log.scrollHeight
        try{
          const next=JSON.parse(sessionStorage.getItem('studio-develop'))
          if(next?.slug===project&&/^(studio|unity)-/.test(project)){
            sessionStorage.removeItem('studio-develop')
            if(ev.busy||limitLevel()==='rot'){dispatchEvent(new CustomEvent('spielwerk:draft',{detail:{text:next.text,typ:'neu'}}))}
            else send(next.text,{develop:true,typ:'neu'}).then(ok=>{if(!ok)dispatchEvent(new CustomEvent('spielwerk:draft',{detail:{text:next.text,typ:'neu'}}))})
          }
        }catch{}
        if (ev.activity) showActivity(ev.activity, ev.live)
        if (ev.build && !ev.build.ok && ev.build.err !== 'noch nicht gebaut') errorCard('Das Spiel lässt sich gerade nicht bauen:\n' + ev.build.err, 'Der Bau ist fehlgeschlagen. Bitte repariere das:\n' + ev.build.err)
        if (ev.watchOk === false) add({ role: 'error', text: 'Automatisches Neuladen geht nicht (Node.js zu alt?). Lade die Seite nach Änderungen selbst neu.' })
      } else if (ev.type === 'msg') { if (hier(ev.m)) add(ev.m); if (ev.m.role === 'done' && document.hidden) document.title = '✓ Fertig – ' + baseTitle }
      else if (ev.type === 'phase') zeigePhase(ev)
      else if (ev.type === 'pruefung') pruefHinweis(!!ev.v)
      else if (ev.type === 'busy') setBusy(ev.v, ev.kind)
      else if (ev.type === 'activity') { if (busy) showActivity(ev.a, ev.live) }
      else if (ev.type === 'settings') showSettings(ev)
      else if (ev.type === 'limits') showLimits(ev)
      else if (ev.type === 'build' && !ev.ok) errorCard('Das Spiel lässt sich gerade nicht bauen. Die Vorschau zeigt den letzten guten Stand:\n' + ev.err, 'Der Bau ist fehlgeschlagen. Bitte repariere das:\n' + ev.err)
      else if (ev.type === 'reload') { saveDraft(); window.__hotSnapshot?.(); location.reload() }
    }
    es.onerror = () => { $('chatState').textContent = 'Verbindung weg, warte …'; if (es.readyState === EventSource.CLOSED) waitAndReload() }
  }
  document.addEventListener('visibilitychange', () => { if (!document.hidden) document.title = baseTitle })
  // Der Dienst prüft das Spiel in einem eigenen Browser: kurzer Hinweis, die Vorschau pausiert solange (main.js)
  let pruefAn = false
  function pruefHinweis(v) {
    $('pruefHint').hidden = !v
    if (v === pruefAn) return
    pruefAn = v; dispatchEvent(new CustomEvent('spielwerk:pruefung', { detail: { v } }))
  }

  // Fehler im Spiel selbst: als Karte zeigen, mit „reparieren lassen“.
  // Höchstens eine Karte für Laufzeitfehler; weitere zählen nur hoch.
  let errCard = null, errCount = 0
  const gameError = msg => {
    if (!msg || /ResizeObserver/i.test(msg)) return
    msg = String(msg).slice(0, 1500)
    if (errCard?.isConnected) { errCount++; errCard.querySelector('.more').textContent = `(+${errCount} weitere Fehler seitdem)`; return }
    errCount = 0
    add({ role: 'error', text: 'Fehler beim Ausführen: ' + msg, fix: `Beim Ausführen von Spielwerk tritt dieser Fehler auf. Finde die Ursache und repariere sie:\n${msg}` })
    errCard = log.lastChild; errCard.append(h('div', 'more'))
  }
  addEventListener('error', e => gameError(e.error?.stack || e.message))
  addEventListener('unhandledrejection', e => gameError(String(e.reason?.stack || e.reason)))
  const startErr = setInterval(() => { if (window.__hub?.error) { gameError(window.__hub.error); clearInterval(startErr) } else if (window.__hub?.ready) clearInterval(startErr) }, 1000)

  // ---------- Bedienung ----------
  $('chatForm').onsubmit = async e => {
    e.preventDefault()
    const text = input.value.trim(); if (!text || busy) return
    // Es warten noch Rückfragen: erst die Karte beantworten oder überspringen
    if (offen?.li?.isConnected) { offen.li.scrollIntoView({ block: 'nearest' }); offen.li.querySelector('button')?.focus(); return }
    if ((mode === 'meisterwerk' || mode === 'gruendlich') && limitLevel() === 'rot' &&
      !confirm(`Dein Claude-Limit ist fast aufgebraucht (${limitText()}). ${MODES[mode]} braucht viel davon. Trotzdem senden?\n\nTipp: Mit „Normal“ oder „Schnell“ reicht es länger.`)) return
    const typ = entwurfTyp ?? undefined
    input.value = ''; entwurfTyp = null
    if (typ === 'fehler') return send(text, { typ }).then(ok => { if (!ok && !input.value.trim()) input.value = text })
    if (fragenWahl.querySelector('select').value === '0') return direkt(text, typ)
    fragenRunde(text, typ)
  }
  input.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); $('chatForm').requestSubmit() } })
  $('chatStop').onclick = () => api('/api/stop', {})
  $('chatModel').onchange = e => api('/api/settings', { model: e.target.value })
  $('chatEffort').onchange = e => api('/api/settings', { effort: e.target.value })
  $('chatUltra').onclick = () => api('/api/settings', { ultracode: !ultra })
  for (const b of $('chatModes').children) b.onclick = () => api('/api/settings', { mode: b.dataset.mode })
  // Pfeiltasten wandern nur zwischen den Modi, Leertaste/Enter wählt (kein Meisterwerk aus Versehen)
  $('chatModes').addEventListener('keydown', e => {
    const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return
    e.preventDefault(); const bs = [...$('chatModes').children], at = bs.indexOf(document.activeElement)
    const i = ((at < 0 ? Math.max(0, bs.findIndex(b => b.dataset.mode === mode)) : at) + d + bs.length) % bs.length
    for (const b of bs) b.tabIndex = b === bs[i] ? 0 : -1
    bs[i].focus()
  })
  $('chatAmpel').onclick = () => { const o = $('ampelInfo').hidden; $('ampelInfo').hidden = !o; $('chatAmpel').setAttribute('aria-expanded', o) }
  $('chatNew').onclick = async () => { if (confirm(`Neues Gespräch für „${editor.game.title}“ beginnen? Nur dieser Verlauf wird geleert, das Spiel und die anderen Gespräche bleiben.`)) await api('/api/new', { project }) }
  $('chatSave').onclick = async () => { $('chatState').textContent = 'speichert …'; const r = await api('/api/save', {}); if (r.error) add({ role: 'error', text: r.error }); status() }
  syncChat()
  connect()
}
