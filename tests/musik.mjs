// Musik ohne Browser: takt() als reine Funktion und createMusik() gegen eine AudioContext-Attrappe (src/kit/musik.js).
import { createMusik, takt, taktDauer, SCHICHTEN } from '../src/kit/musik.js'

const t0 = performance.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const STUFEN = [0, 0.3, 0.6, 1]
const schichten = noten => new Set(noten.map(n => n.schicht))

// --- takt() -----------------------------------------------------------------------------------------------------
{
  let endlich = true, sortiert = true, imTakt = true, gleich = true, bekannt = true, leer = false
  for (const stueck of ['einsatz', 'menue']) {
    const lang = taktDauer(stueck)
    for (const v of STUFEN) for (let nr = 0; nr < 32; nr++) {
      const a = takt(stueck, nr, v)
      if (!a.length) leer = true
      if (JSON.stringify(a) !== JSON.stringify(takt(stueck, nr, v))) gleich = false
      a.forEach((n, i) => {
        if (![n.t, n.dauer, n.freq, n.laut].every(Number.isFinite) || n.dauer <= 0 || n.freq < 20 || n.freq > 12000 || n.laut <= 0 || n.laut > 1) endlich = false
        if (n.t < 0 || n.t >= lang) imTakt = false
        if (i && n.t < a[i - 1].t) sortiert = false
        if (!SCHICHTEN.includes(n.schicht) || typeof n.klang !== 'string') bekannt = false
      })
    }
  }
  check(endlich, 'takt: Zeiten, Dauern, Frequenzen und Lautstärken endlich und im hörbaren Bereich')
  check(imTakt && sortiert, 'takt: Noten liegen im Takt und sind nach Zeit sortiert')
  check(gleich, 'takt: gleiche Eingabe ergibt gleiche Noten')
  check(bekannt && !leer, 'takt: jeder Takt hat Noten, nur bekannte Schichten')
  check(taktDauer('einsatz') > 1 && taktDauer('menue') > taktDauer('einsatz') && taktDauer('nix') === 0, 'taktDauer: Einsatz kürzer als Menü, unbekannt 0')
  check(takt('nix', 0, 1).length === 0, 'takt: unbekanntes Stück liefert keine Noten')

  let waechst = true, enthalten = true, menueGleich = true
  for (let nr = 0; nr < 16; nr++) {
    const z = STUFEN.map(v => schichten(takt('einsatz', nr, v)))
    if (z.map(s => s.size).join() !== '1,2,3,4') waechst = false
    for (let i = 1; i < z.length; i++) for (const s of z[i - 1]) if (!z[i].has(s)) enthalten = false
    if (JSON.stringify(takt('menue', nr, 0)) !== JSON.stringify(takt('menue', nr, 1))) menueGleich = false
  }
  check(waechst && enthalten, 'takt: Einsatz hat je Intensität 1, 2, 3, 4 Schichten, jede Stufe enthält die vorige')
  const grenzen = [[0.24, 1], [0.25, 2], [0.49, 2], [0.5, 3], [0.79, 3], [0.8, 4]].every(([v, n]) => schichten(takt('einsatz', 0, v)).size === n)
  check(grenzen, 'takt: Schwellen 0.25 / 0.5 / 0.8')
  check(menueGleich && schichten(takt('menue', 0, 0)).size === 2, 'takt: Menü ist Fläche plus einzelne Töne, unabhängig von der Intensität')
  const acht = Array.from({ length: 8 }, (_, nr) => JSON.stringify(takt('einsatz', nr, 1)))
  check(new Set(acht).size >= 6, 'takt: der Einsatz-Bogen wechselt über 8 Takte')
  check(takt('einsatz', -3, NaN).length > 0 && takt('einsatz', 2.7, 'x').length > 0, 'takt: krumme Eingaben werfen nicht')
}

// --- AudioContext-Attrappe ----------------------------------------------------------------------------------------
function attrappe({ running = true } = {}) {
  const log = { knoten: 0, starts: [], frueh: 0, weit: 0, unendlich: 0, getrennt: 0, param: [] }
  const ctx = { currentTime: 0, sampleRate: 8000 }
  const zahl = (...w) => { for (const x of w) if (!Number.isFinite(x)) log.unendlich++ }
  const param = name => ({
    value: 0,
    setValueAtTime(v, t) { zahl(v, t); log.param.push({ name, art: 'set', v, t }) },
    linearRampToValueAtTime(v, t) { zahl(v, t); log.param.push({ name, art: 'lin', v, t }) },
    exponentialRampToValueAtTime(v, t) { zahl(v, t); if (!(v > 0)) log.unendlich++; log.param.push({ name, art: 'exp', v, t }) },
    setTargetAtTime(v, t, k) { zahl(v, t, k); if (!(k > 0)) log.unendlich++; log.param.push({ name, art: 'ziel', v, t, k }) },
  })
  const knoten = (art, extra = {}) => {
    log.knoten++
    return { art, connect(z) { if (!z) throw new Error('connect ohne Ziel'); return z }, disconnect() { log.getrennt++ }, ...extra }
  }
  const quelle = art => knoten(art, {
    frequency: param('freq'), detune: param('detune'), type: 'sine', buffer: null,
    start(t) { zahl(t); log.starts.push(t); if (t < ctx.currentTime - 1e-9) log.frueh++; if (t > ctx.currentTime + 0.31) log.weit++ },
    stop(t) { zahl(t) },
  })
  Object.assign(ctx, {
    createGain: () => knoten('gain', { gain: param('gain') }),
    createOscillator: () => quelle('osc'),
    createBufferSource: () => quelle('rauschen'),
    createBiquadFilter: () => knoten('filter', { frequency: param('filter'), Q: param('q'), type: 'lowpass' }),
    createDelay: () => knoten('delay', { delayTime: param('delay') }),
    createBuffer: (k, n) => ({ getChannelData: () => new Float32Array(n) }),
  })
  const musikBus = { art: 'bus' }
  const audio = { running, ctx: () => ctx, bus: name => (name === 'music' ? musikBus : null) }
  return { audio, ctx, log }
}
// laufen lassen: je Bild 1/60 s weiter und tick()
function lauf(m, ctx, sek, je) {
  const bilder = Math.round(sek * 60)
  for (let i = 0; i < bilder; i++) { ctx.currentTime += 1 / 60; je?.(i); m.tick() }
}

// --- stumm: nichts anfassen ----------------------------------------------------------------------------------------
{
  const { audio, ctx, log } = attrappe({ running: false })
  const m = createMusik(audio)
  let wurf = ''
  try {
    m.start('einsatz'); m.intensitaet(1); lauf(m, ctx, 2); m.akzent('sieg'); m.stopp(); m.stopp(0); lauf(m, ctx, 1); m.dispose()
  } catch (e) { wurf = e.message }
  check(!wurf && log.knoten === 0 && !m.laeuft, `stumm: start/tick/akzent/stopp erzeugen keinen Knoten und werfen nicht (${wurf || log.knoten})`)

  const ohne = [undefined, null, {}, { running: true }, { running: true, ctx: () => null, bus: () => null }]
  let ok = true
  for (const a of ohne) {
    try { const x = createMusik(a); x.start('menue'); x.tick(); x.akzent('ziel'); x.intensitaet(0.5); x.stopp(); x.dispose(); if (x.laeuft) ok = false } catch { ok = false }
  }
  check(ok, 'stumm: fehlendes oder halbes audio wirft nicht')
}

// --- Einsatz läuft ------------------------------------------------------------------------------------------------
{
  const { audio, ctx, log } = attrappe()
  const m = createMusik(audio)
  m.start('nix')
  check(!m.laeuft && log.knoten === 0, 'start: unbekanntes Stück tut nichts')
  m.start('einsatz')
  const nachStart = log.knoten
  check(m.laeuft && log.starts.length === 0, 'start: Einsatz läuft, Noten kommen erst mit tick()')
  m.start('einsatz')
  check(log.knoten === nachStart, 'start: dasselbe Stück noch einmal baut nichts neu')

  const lang = taktDauer('einsatz')
  lauf(m, ctx, lang * 4)
  const ruhig = log.starts.length
  const soll = [0, 1, 2, 3].reduce((n, nr) => n + takt('einsatz', nr, 0).length * 2, 0) // Fläche = 2 Oszillatoren je Note
  check(ruhig >= soll - 6 && ruhig <= soll + 6, `tick: bei Intensität 0 nur die Fläche (${ruhig} Quellen, erwartet rund ${soll})`)
  check(log.frueh === 0 && log.weit === 0 && log.unendlich === 0, `tick: nichts in der Vergangenheit, höchstens 0,3 s voraus, alles endlich (${log.frueh}/${log.weit}/${log.unendlich})`)

  log.param.length = 0
  m.intensitaet(1)
  lauf(m, ctx, lang * 4)
  const voll = log.starts.length - ruhig
  check(voll > ruhig * 4, `intensitaet: volle Stufe spielt deutlich mehr Noten (${voll} gegen ${ruhig})`)
  const blenden = log.param.filter(p => p.name === 'gain' && p.art === 'ziel' && Math.abs(p.k - 0.5) < 1e-9)
  check(blenden.length === 4 && blenden.every(p => p.v > 0), 'intensitaet: vier Schichten blenden mit 1,5 s ein')
  check(log.frueh === 0 && log.weit === 0 && log.unendlich === 0, 'tick: auch bei voller Stufe sauber geplant')

  // Flattern um die Schwelle schaltet nicht ständig um
  log.param.length = 0
  lauf(m, ctx, 2, i => m.intensitaet(i % 2 ? 0.78 : 0.82))
  check(log.param.filter(p => p.art === 'ziel' && Math.abs(p.k - 0.5) < 1e-9).length === 0, 'intensitaet: Flattern um 0.8 schaltet nicht um')

  // Hänger: 3 s ohne tick, danach nichts nachholen
  const vorHaenger = log.starts.length
  ctx.currentTime += 3; m.tick()
  check(log.frueh === 0 && log.starts.length - vorHaenger < 20, `tick: nach einem Hänger wird nichts nachgeholt (${log.starts.length - vorHaenger} Quellen)`)

  // stumm geschaltet: keine neuen Noten, danach geht es weiter
  audio.running = false
  const vorStumm = log.starts.length
  lauf(m, ctx, 2)
  check(log.starts.length === vorStumm && m.laeuft, 'tick: stumm geschaltet plant nichts, das Stück bleibt gemerkt')
  audio.running = true
  lauf(m, ctx, 1)
  check(log.starts.length > vorStumm && log.frueh === 0, 'tick: nach dem Stummschalten setzt die Musik wieder ein')

  // Einwürfe: werden als ganze Figur geplant (bis rund 1 s voraus), deshalb zählt das 0,3-s-Fenster hier nicht
  const weitVorher = log.weit
  for (const name of ['ziel', 'sieg', 'niederlage']) {
    const vor = log.starts.length
    m.akzent(name)
    const spaetester = Math.max(...log.starts.slice(vor))
    check(log.starts.length > vor && spaetester < ctx.currentTime + 1.2, `akzent: '${name}' erzeugt Töne`)
  }
  log.weit = weitVorher
  const vorUnsinn = log.knoten
  m.akzent('nix')
  check(log.knoten === vorUnsinn, 'akzent: unbekannter Name tut nichts')

  // Wechsel zum Menü, dann stopp
  m.start('menue')
  const vorMenue = log.starts.length
  lauf(m, ctx, taktDauer('menue') * 2)
  const menue = log.starts.length - vorMenue
  check(m.laeuft && menue > 8 && menue < 40 && log.getrennt > 0, `start: Wechsel aufs Menü, wenige Töne, altes Stück abgeräumt (${menue} Quellen)`)
  m.stopp(0.5)
  const vorStopp = log.starts.length, getrennt = log.getrennt
  lauf(m, ctx, 5)
  check(!m.laeuft && log.starts.length === vorStopp && log.getrennt > getrennt, 'stopp: keine neuen Noten, Knoten werden abgeräumt')
  check(log.frueh === 0 && log.weit === 0 && log.unendlich === 0, 'Gesamtlauf: keine Planung außerhalb des Fensters, alles endlich')
  const vorAkzent = log.starts.length
  m.akzent('sieg')
  check(log.starts.length > vorAkzent && log.frueh === 0 && log.unendlich === 0, 'akzent: klingt auch nach stopp()')
  let wurf = ''
  try { m.dispose(); m.tick(); m.stopp(); m.dispose() } catch (e) { wurf = e.message }
  check(!wurf && !m.laeuft, 'dispose: räumt auf und lässt sich doppelt rufen')
}

// --- Speicherlast: ein langer Lauf baut keine Knoten auf Vorrat -------------------------------------------------------
{
  const { audio, ctx, log } = attrappe()
  const m = createMusik(audio)
  m.intensitaet(1); m.start('einsatz')
  lauf(m, ctx, 60)
  const jeSek = log.knoten / 60
  check(jeSek > 5 && jeSek < 80, `Last: ${jeSek.toFixed(1)} Knoten je Sekunde bei voller Stufe`)
  check(log.frueh === 0 && log.weit === 0, 'Last: 60 s ohne Planungsfehler')
}

const ms = performance.now() - t0
console.log(fail ? `\n${fail} FEHLER` : `\nMUSIK GRÜN (${ms.toFixed(0)} ms)`)
process.exit(fail ? 1 : 0)
