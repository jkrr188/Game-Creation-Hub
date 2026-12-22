// Einsatz-Bindung: verbindet eine Mission aus src/kit/mission.js mit dem laufenden Shooter. Kein three, kein DOM –
// alles läuft über g (Bus g.on, g.hud, g.marker, g.spawnEnemy ...). Das Spiel ruft im Hook start:
//
//   on: { start: (g, zustand) => { einsatz = starteEinsatz(g, kampagne, { zustand }) }, saveRun: () => einsatz?.zustand() }
//
// Die Mission beschreibt sich selbst: aufbau(g, M) legt Orte und die Welt an, phase[zielId](g, M) läuft, sobald das Ziel
// aktiv wird (Gegner kommen so je Abschnitt, nicht alle am Anfang). M:
//   M.ort(key, pos, r)        Ort merken; pos = [x, z], [x, y, z] oder { x, y, z }. Mit y zählt auch das Geschoss.
//   M.tag(e, name)            Gegner einem Ziel zuordnen ('ausschalten' zählt die Lebenden mit diesem tag) → e
//   M.trupp(n, fn)            ruft fn(i, anzahl) so oft, wie die Schwierigkeit aus n macht → Liste der Rückgaben
//   M.geisel(ortKey, name, { squad, text, tot })  Begleiter am Ort (name = Ziel.wer, Standard 'geisel'); stirbt er, ist der
//                             Einsatz gescheitert (tot = Meldung) · squad = Uniform ('zivil', 'rebell') · text = Beschriftung
//   M.funk(wer, text)         Funkspruch: Untertitel mit Name und kurzer Funk-Klang; sparsam einsetzen
// Eine Mission kann einen epilog haben: ein, zwei Sätze, die der Abschluss nach Zeit und Punkten zeigt.
//   M.ring(ortKey, farbe)     Bodenring am Ort; verschwindet, sobald kein offenes Ziel mehr diesen Ort braucht
//   M.nach(sek, fn)           später in Spielzeit (steht in der Pause, verfällt am Einsatz-Ende)
//   M.erfuelle(id) · M.scheitere(text) · M.start({ x, z, yaw })   Startplatz (nicht beim Fortsetzen)
//   M.lebend(tag) · M.fortgesetzt (ab Checkpoint: nur aufbauen, was dann noch gebraucht wird) · M.stufe (Faktoren)
import { createMission, werte, GRUND_TEXT as GRUND } from '../mission.js'
import { createSpeicher, createFortschritt } from '../speicher.js'
import { SCHWIERIGKEIT } from './data.js'

const mss = sek => { const s = Math.max(0, Math.floor(sek)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }
const MARKE = { erreichen: 'Ziel', benutzen: 'Einsatz', halten: 'Stellung', begleiten: 'Sammelpunkt' }
const GELB = '#ffc21a', ROT = '#ff6a52', GRUEN = '#6ff0bd'
const HOEHE = 1.8 // wie in mission.js: Ort und Spieler müssen auf demselben Geschoss sein
const STATS = ['schuesse', 'treffer', 'kopf', 'kills', 'schaden', 'erlitten', 'alarme']

/** freiGrund(kampagne, key) → was 'waffe:<id>' / 'aufsatz:<id>' freischaltet: 'nach Mission 2', 'ab 9 Sternen' oder ''. */
export function freiGrund(kampagne, key) {
  const i = (kampagne?.missionen || []).findIndex(m => (m.schaltetFrei || []).includes(key))
  if (i >= 0) return 'nach Mission ' + (i + 1)
  const s = (kampagne?.sterneFrei || []).find(x => (x.keys || []).includes(key))
  return s ? `ab ${s.ab} Sternen` : ''
}

/** starteEinsatz(g, kampagne, { zustand }) → { mission, def, stufe, fortschritt, zustand(), ergebnis(), dispose() } | null.
 *  null, wenn g keinen Bus hat (Doku-Test) oder g.spec.einsatz keine Mission der Kampagne nennt.
 *  zustand: Rückgabe eines früheren zustand(); mit Checkpoint geht es dort weiter, sonst von vorn.
 *  Am Ende steht g.ergebnis = { geschafft, grund }; ergebnis() liefert die Wertung (werte() + mission, stufe, text,
 *  neu: [key], rekord, checkpoint = zustand() mit Zwischenstand oder null) – dieselbe, die als o.ergebnis an hud.gameOver geht. */
export function starteEinsatz(g, kampagne, { zustand } = {}) {
  if (typeof g?.on !== 'function') return null
  const wahl = g.spec?.einsatz, def = kampagne?.missionen?.find(m => m.id === wahl?.id)
  if (!def) return null
  const stufe = SCHWIERIGKEIT[wahl.stufe] ? wahl.stufe : 'normal', faktor = SCHWIERIGKEIT[stufe]
  const fortschritt = g.shell?.fortschritt || createFortschritt(createSpeicher(g.spec.slug || g.spec.title || 'spiel'), kampagne)
  const hud = g.hud || null
  g.frei = key => fortschritt.frei(key)
  g.freiGrund = key => freiGrund(kampagne, key)
  g.ergebnis = null

  const orte = new Map(), tags = new Map(), figuren = new Map(), totText = new Map(), zielDef = new Map(def.ziele.map(z => [z.id, z]))
  const marken = new Map()   // Marker-ID → { pos, e, dy }: e gesetzt = wandert mit der Figur
  const jagd = new Map()     // Ziel-ID → Marker-IDs der letzten Gegner
  const ringe = [], ringMat = new Map(), abmelden = [], maxTag = new Map()
  const zeilen = [0, 1, 2, 3].map(() => ({ text: '', status: '', optional: false, zahl: '' })), sicht = [], wahlIdx = []
  const zielAus = { id: '', typ: '', pos: null, r: 2 }, zielPos = { x: 0, y: undefined, z: 0 }
  let ringGeo = null, cp = null, ergebnis = null, beendet = false, weg = false, laeuft = false, frisch = true, takt = 0, infoKey = ''

  // Fehler aus aufbau/phase: über den Zeitgeber der Laufzeit melden – so landen sie in errors() und halten nichts an
  const fehler = (wo, e) => g.after(0, () => { throw new Error(`Mission ${def.id}, ${wo}: ${e?.message || e}`) })

  // ---------- Orte und Figuren ----------
  function lebend(tag) { let n = 0; const s = tags.get(tag); if (s) for (const e of s) if (e.alive) n++; return n }
  function nah(z) {
    const p = g.player; if (!p?.alive) return false
    if (!z.ort) return true
    const o = orte.get(z.ort); if (!o) return false
    const dx = p.pos.x - o.x, dz = p.pos.z - o.z, r = z.r ?? o.r ?? 2
    return dx * dx + dz * dz <= r * r && !(Number.isFinite(o.y) && Math.abs(p.pos.y - o.y) > HOEHE)
  }
  function marke(id, pos, text, farbe, short, e = null, dy = 0) {
    const m = { pos: { x: pos.x, y: (Number.isFinite(pos.y) ? pos.y : 0) + dy, z: pos.z }, e, dy }
    marken.set(id, m); g.marker?.(id, m.pos, { text, color: farbe, short })
  }
  function markeWeg(id) { if (marken.delete(id)) g.marker?.(id, null) }
  function ringWeg(r) { g.remove?.(r.mesh); r.mesh = null }

  const M = {
    fortgesetzt: false, stufe: faktor, lebend,
    ort(key, pos, r = 2) {
      const a = Array.isArray(pos), o = { x: a ? pos[0] : pos.x, y: a ? (pos.length === 3 ? pos[1] : undefined) : pos.y, z: a ? pos[pos.length - 1] : pos.z, r }
      orte.set(key, o); frisch = true
      return o
    },
    tag(e, name) { if (!e) return e; let s = tags.get(name); if (!s) tags.set(name, s = new Set()); s.add(e); e.tags?.add(name); return e },
    trupp(n, fn) { const anzahl = Math.max(1, Math.round(n * faktor.anzahl)), out = []; for (let i = 0; i < anzahl; i++) out.push(fn(i, anzahl)); return out },
    funk(wer, text) { if (beendet || weg) return; hud?.funk?.(wer, text); g.sfx?.funk?.(Math.min(9, 3 + Math.round(text.length / 12))) },
    geisel(ortKey, name = 'geisel', { squad = 'zivil', text = 'Geisel', tot } = {}) {
      const o = orte.get(ortKey); if (!o) throw new Error(`Ort '${ortKey}' fehlt`)
      const e = g.spawnEnemy({ pos: Number.isFinite(o.y) ? [o.x, o.y, o.z] : [o.x, o.z], begleiter: true, squad, hp: 60, hold: true })
      if (!e) return null
      e.begleiter = true; if (e.folge === undefined) e.folge = null
      if (tot) totText.set(name, tot)
      figuren.set(name, e); marke('ez:wer:' + name, e.pos, text, GRUEN, '+', e, 2.05)
      return e
    },
    ring(ortKey, farbe = GELB) {
      const o = orte.get(ortKey), T = g.THREE; if (!o) throw new Error(`Ort '${ortKey}' fehlt`)
      if (!T?.RingGeometry || !g.add) return null
      ringGeo ||= new T.RingGeometry(0.93, 1, 48)
      let mat = ringMat.get(farbe); if (!mat) ringMat.set(farbe, mat = new T.MeshBasicMaterial({ color: farbe, transparent: true, opacity: 0.8, depthWrite: false }))
      const mesh = new T.Mesh(ringGeo, mat); mesh.name = 'einsatz-ring'; mesh.rotation.x = -Math.PI / 2; mesh.scale.set(o.r, o.r, 1); mesh.renderOrder = 2
      g.add(mesh, { x: o.x, y: (Number.isFinite(o.y) ? o.y : 0) + 0.06, z: o.z })
      mesh.castShadow = mesh.receiveShadow = false
      const r = { key: ortKey, mesh }; ringe.push(r)
      return r
    },
    nach(sek, fn) { g.after(Math.max(0, sek), () => { if (!beendet && !weg) fn() }) },
    erfuelle: id => laeuft && mission.erfuelle(id),
    scheitere: grund => laeuft && mission.scheitere(grund),
    start({ x, y, z, yaw } = {}) { if (!M.fortgesetzt) g.teleport?.({ x, y, z, yaw }) },
  }

  // ---------- Mission ----------
  const sp = { pos: null, hp: 0 }
  const mission = createMission(def, {
    spieler() { const p = g.player; if (!p) return null; sp.pos = p.pos; sp.hp = p.hp; return sp },
    lebend,
    pos(wer) { const e = figuren.get(wer); return e?.alive ? e.pos : null },
    haelt(id) { return !!g.input?.use && nah(zielDef.get(id)) },
    ort: key => orte.get(key) || null,
    melde(name, d) {
      if (name === 'ziel') { phase(d.id); if (laeuft) hud?.banner?.(d.ziel.optional ? 'Nebenziel' : 'Neues Ziel', d.ziel.text) }
      else if (name === 'fertig') { raeume(d.id); if (d.status === 'geschafft') g.shell?.musik?.akzent?.('ziel') }
      else if (name === 'checkpoint') { cp = { zustand: d.zustand, spieler: stelle(), stats: zaehler() }; hud?.feed?.('Zwischenstand <em>gesichert</em>') }
      else if (name === 'sieg') schluss(true, null)
      else if (name === 'gescheitert') schluss(false, d.grund)
      frisch = true
    },
  })
  function phase(id) { try { def.phase?.[id]?.(g, M) } catch (e) { fehler('phase.' + id, e) } }
  function stelle() { const p = g.player; return p ? { x: p.pos.x, y: p.pos.y, z: p.pos.z, yaw: p.yaw * 180 / Math.PI } : null }
  function zaehler() { const o = {}; for (const k of STATS) o[k] = g.stats?.[k] || 0; return o }
  // Ziel erledigt oder verpasst: seine Marker gehen, und Ringe an Orten, die kein offenes Ziel mehr braucht
  function raeume(id) {
    markeWeg('ez:' + id)
    for (const m of jagd.get(id) || []) markeWeg(m)
    jagd.delete(id)
    const liste = mission.ziele()
    for (const r of ringe) {
      if (!r.mesh) continue
      let gebraucht = false, genannt = false
      for (const z of liste) if (zielDef.get(z.id).ort === r.key) { genannt = true; if (z.status === 'offen' || z.status === 'aktiv') gebraucht = true }
      if (genannt && !gebraucht) ringWeg(r)
    }
  }

  // ---------- Ende ----------
  function werteAus(geschafft, grund) {
    const st = g.stats || {}
    let neben = 0; for (const z of mission.ziele()) if (z.optional && z.status === 'geschafft') neben++
    const w = werte({ zeit: mission.zeit, schuesse: st.schuesse, treffer: st.treffer, kopf: st.kopf, erlitten: st.erlitten, optional: neben, geschafft }, def, faktor.punkte)
    const text = geschafft ? `Zeit ${mss(Math.round(w.zeit))} · ${w.punkte.toLocaleString('de-DE')} Punkte${def.epilog ? '. ' + def.epilog : ''}` : GRUND[grund] || String(grund || GRUND.abbruch)
    return { ...w, mission: def.id, stufe, grund: geschafft ? null : grund || 'abbruch', text, neu: [], rekord: false, checkpoint: geschafft || !cp ? null : stand() }
  }
  // Schließt den Einsatz ab (einmal): werten, Fortschritt melden (nicht im Probespiel), Anzeigen räumen
  function ende(geschafft, grund) {
    if (beendet) return ergebnis
    beendet = true
    ergebnis = werteAus(geschafft, grund)
    if (geschafft && !g.shell?.probe) { const r = fortschritt.melde(def.id, ergebnis); ergebnis.neu = r.neu; ergebnis.rekord = r.rekord }
    g.ergebnis = { geschafft, grund: ergebnis.grund }
    g.score = ergebnis.punkte; g.ziel = null; g.spannung = 0
    zeige(); hud?.timer?.(null); hud?.balken?.(null, null); hud?.benutzen?.(null); hud?.funk?.(null)
    for (const id of [...marken.keys()]) markeWeg(id)
    return ergebnis
  }
  function schluss(geschafft, grund) {
    if (beendet) return
    const e = ende(geschafft, grund)
    g.end?.({ title: geschafft ? 'Einsatz geschafft' : 'Einsatz gescheitert', text: e.text, ergebnis: e })
  }
  const stand = () => ({ v: 1, mission: def.id, stufe, checkpoint: cp })

  // ---------- je Schritt ----------
  function schritt(dt) {
    if (beendet || !laeuft) return
    mission.tick(dt)
    if (beendet) return
    for (const m of marken.values()) if (m.e) { m.pos.x = m.e.pos.x; m.pos.y = m.e.pos.y + m.dy; m.pos.z = m.e.pos.z }
    if ((takt -= dt) > 0 && !frisch) return
    takt = 0.1; frisch = false
    for (const [name, e] of figuren) if (!e.alive) { markeWeg('ez:wer:' + name); mission.scheitere(totText.has(name) ? totText.get(name) : name === 'geisel' ? 'Die Geisel ist tot.' : 'Dein Schützling ist tot.'); return }
    zeige()
  }

  // Zielliste, Zeit, Balken, Hinweis, Marker, g.ziel, g.info, g.spannung – zehnmal je Sekunde und sofort nach jedem Ereignis
  function zeige() {
    const liste = mission.ziele(), p = g.player
    // Zeilen: alles, was schon dran war; bei mehr als vier fallen die ältesten erledigten weg
    wahlIdx.length = 0
    for (let i = 0; i < liste.length; i++) if (liste[i].status !== 'offen') wahlIdx.push(i)
    for (let k = 0; wahlIdx.length > 4 && k < wahlIdx.length;) { if (liste[wahlIdx[k]].status !== 'aktiv') wahlIdx.splice(k, 1); else k++ }
    wahlIdx.length = Math.min(4, wahlIdx.length)
    sicht.length = 0
    let rest = null, ruhig = false, balkenText = '', balkenV = null, hinweis = null
    for (let i = 0; i < liste.length; i++) {
      const z = liste[i], d = zielDef.get(z.id), aktiv = z.status === 'aktiv'
      let zahl = ''
      if (aktiv && !beendet) {
        if (z.rest != null && (rest == null || z.rest < rest)) { rest = z.rest; ruhig = !d.frist && (d.typ === 'halten' || (d.typ === 'zeit' && d.dann !== 'erreichen')) }
        if (d.typ === 'ausschalten') {
          const n = lebend(d.tag), max = Math.max(maxTag.get(d.tag) || 0, n)
          maxTag.set(d.tag, max); if (max) zahl = `${max - n}/${max}`
          jage(z.id, d.tag, n)
        } else if (d.typ === 'benutzen') {
          if (z.fortschritt > 0 && balkenV == null) { balkenText = z.text; balkenV = z.fortschritt }
          if (hinweis == null && nah(d)) hinweis = d.marke || z.text
        } else if (d.typ === 'halten' && z.draussen != null && balkenV == null) {
          balkenText = `Zurück in die Stellung – ${Math.ceil(z.draussen)} s`; balkenV = z.draussen / d.maxDraussen
        }
        const o = d.ort && orte.get(d.ort)
        if (o && !marken.has('ez:' + z.id)) marke('ez:' + z.id, o, d.marke || MARKE[d.typ] || 'Ziel', GELB, undefined, null, 1.5)
      }
      const k = wahlIdx.indexOf(i)
      if (k >= 0) { const zeile = zeilen[k]; zeile.text = z.text; zeile.status = z.status; zeile.optional = z.optional; zeile.zahl = zahl; sicht.push(zeile) }
    }
    hud?.ziele?.(sicht)
    if (beendet) return
    hud?.timer?.(rest, ruhig); hud?.balken?.(balkenText, balkenV); hud?.benutzen?.(hinweis)

    // Ziel für Probespiel und Musik
    const akt = mission.aktuell(), d = akt && zielDef.get(akt.id)
    if (!d) g.ziel = null
    else {
      const o = d.ort ? orte.get(d.ort) : null
      zielAus.id = d.id; zielAus.typ = d.typ; zielAus.r = d.r ?? o?.r ?? 2
      if (o) { zielPos.x = o.x; zielPos.y = o.y; zielPos.z = o.z; zielAus.pos = zielPos }
      else zielAus.pos = d.typ === 'ausschalten' ? naechster(d.tag) : null
      g.ziel = zielAus
    }
    const key = (akt?.id || '') + Math.floor(mission.zeit)
    if (key !== infoKey) { infoKey = key; g.info = `${def.name} · ${akt ? akt.text : 'Ziele erfüllt'} · ${mss(mission.zeit)}` }
    let kampf = 0
    for (const e of g.enemies?.() || []) if (e.state === 'combat') kampf++
    const soll = Math.min(1, Math.max(kampf / 4, rest != null && !ruhig && rest < 30 ? 1 - rest / 45 : 0, p ? (1 - p.hp / p.maxHp) * 0.8 : 0))
    g.spannung += (soll - g.spannung) * 0.25
  }
  function naechster(tag) {
    const p = g.player, s = tags.get(tag); let best = null, bd = Infinity
    if (p && s) for (const e of s) { if (!e.alive) continue; const dd = (e.pos.x - p.pos.x) ** 2 + (e.pos.z - p.pos.z) ** 2; if (dd < bd) { bd = dd; best = e } }
    return best?.pos || null
  }
  // Die letzten drei Gegner eines Ziels bekommen eine Raute, damit niemand lange suchen muss
  function jage(id, tag, n) {
    let ids = jagd.get(id)
    if (n > 3 || n === 0) { if (ids) { for (const m of ids) markeWeg(m); jagd.delete(id) } return }
    if (!ids) jagd.set(id, ids = [])
    let k = 0
    for (const e of tags.get(tag)) {
      if (!e.alive) continue
      const mid = `ez:${id}:${k++}`, m = marken.get(mid)
      if (m) m.e = e; else { marke(mid, e.pos, 'Gegner', ROT, '!', e, 2.05); ids.push(mid) }
    }
    while (ids.length > k) markeWeg(ids.pop())
  }

  // ---------- Start ----------
  // Ein Zwischenstand gilt nur, wenn er zu dieser Mission und ihren Zielen passt (dieselbe Prüfung wie in mission.start)
  const passt = z => !!z && z.v === 1 && z.id === def.id && z.status === 'laeuft' && !!z.ziele && def.ziele.every(q => ['offen', 'aktiv', 'geschafft', 'verpasst'].includes(z.ziele[q.id]?.s))
  const alt = zustand?.v === 1 && zustand.mission === def.id && passt(zustand.checkpoint?.zustand) ? zustand.checkpoint : null
  M.fortgesetzt = !!alt
  try { def.aufbau?.(g, M) } catch (e) { fehler('aufbau', e) }
  laeuft = true
  if (alt) {
    mission.start(alt.zustand); cp = alt
    const s = alt.spieler; if (s) g.teleport?.(s)
    if (alt.stats && g.stats) for (const k of STATS) if (Number.isFinite(alt.stats[k])) g.stats[k] = alt.stats[k]
    // erst sammeln: eine Phase kann ein Ziel erfüllen, dann startet melde('ziel') das nächste schon selbst (und ziele() wird neu befüllt)
    const aktiv = []; for (const z of mission.ziele()) if (z.status === 'aktiv') aktiv.push(z.id)
    for (const id of aktiv) phase(id)
    hud?.banner?.(def.name, 'Weiter ab Zwischenstand')
  } else {
    mission.start()
    hud?.banner?.(def.name, def.ort || mission.aktuell()?.text || '')
  }
  zeige()

  abmelden.push(
    g.on('step', schritt),
    g.on('use', () => { if (beendet) return undefined; for (const z of mission.ziele()) if (z.status === 'aktiv' && z.typ === 'benutzen' && nah(zielDef.get(z.id))) return true; return undefined }),
    g.on('playerHit', () => {
      if (beendet) return
      let etwas = false
      for (const z of mission.ziele()) if (z.status === 'aktiv' && z.typ === 'benutzen' && zielDef.get(z.id).abbruchBeiTreffer && mission.unterbrich(z.id)) etwas = true
      if (etwas) { g.toast?.('Unterbrochen!', 900); frisch = true }
    }),
    // Der Spieler ist gefallen: die Laufzeit zeigt den Ende-Schirm selbst, hier kommen Titel, Text und Wertung dazu
    g.on('gameOver', () => {
      const e = ende(false, 'tod'); mission.scheitere('tod')
      return e.geschafft ? undefined : { title: 'Einsatz gescheitert', text: e.text, ergebnis: e }
    }),
    g.on('dispose', () => dispose()),
  )

  function dispose() {
    if (weg) return
    weg = true; laeuft = false
    for (const ab of abmelden) ab?.()
    for (const id of [...marken.keys()]) markeWeg(id)
    for (const r of ringe) if (r.mesh) ringWeg(r)
    ringGeo?.dispose?.(); for (const m of ringMat.values()) m.dispose?.()
    hud?.ziele?.(null); hud?.timer?.(null); hud?.balken?.(null, null); hud?.benutzen?.(null)
    g.ziel = null; g.spannung = 0
  }
  return { mission, def, stufe, fortschritt, zustand: stand, ergebnis: () => ergebnis, dispose }
}
