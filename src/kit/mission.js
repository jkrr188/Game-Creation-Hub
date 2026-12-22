// Kampagnen und Missionen: Beschreibung prüfen, Spec je Mission ableiten, Ziele abarbeiten, Einsatz werten.
// Rein: kein three, kein DOM, kein Zufall. Zeit läuft nur über tick(dt), darum ist jeder Lauf wiederholbar.
//
// Ziel-Typen (Ziel = { id, typ, text, ... }):
//   ausschalten { tag }                    fertig, wenn env.lebend(tag) auf 0 fällt, nachdem es einmal größer 0 war
//   erreichen   { ort, r? }                Spieler im Radius von env.ort(ort)
//   benutzen    { dauer, abbruchBeiTreffer? }  zählt, solange env.haelt(id) wahr ist; losgelassen läuft der Balken
//                                          doppelt so schnell zurück, unterbrich(id) oder ein Treffer setzt ihn auf 0
//   halten      { dauer, ort?, maxDraussen? }  zählt im Radius; länger als maxDraussen Sekunden am Stück draußen
//                                          = gescheitert. Ohne ort heißt es nur überleben.
//   begleiten   { wer, ort, r? }           env.pos(wer) im Radius von env.ort(ort)
//   zeit        { sek, dann, ort?, r? }    dann 'überleben' (Standard): geschafft, wenn sek Sekunden um sind.
//                                          dann 'erreichen': geschafft, wenn der Spieler vor Ablauf im Radius von
//                                          env.ort(ort) ist (ohne ort nur über erfuelle(id)); sonst gescheitert ('zeit')
//   sammeln     { tag, anzahl? }           zählt sammle(tag) mit, solange das Ziel aktiv ist; fertig bei anzahl (Standard 1)
// Für alle: frist (Sekunden ab Aktivwerden), optional (blockiert nicht, bleibt bis zum Ende offen, scheitert nur
// als 'verpasst'), parallel (aufeinanderfolgende parallele Ziele laufen gleichzeitig), checkpoint.
// Ziel-Status: 'offen' | 'aktiv' | 'geschafft' | 'verpasst' | 'gescheitert'.

const TYPEN = ['ausschalten', 'erreichen', 'benutzen', 'halten', 'begleiten', 'zeit', 'sammeln']
/** Text zu den Gründen, mit denen createMission selbst scheitert (und 'tod'/'abbruch' der Laufzeiten) – für den Ende-Schirm. */
export const GRUND_TEXT = { frist: 'Die Zeit ist abgelaufen.', zeit: 'Die Zeit ist abgelaufen.', draussen: 'Du hast die Stellung verlassen.', tod: 'Du wurdest ausgeschaltet.', abbruch: 'Der Einsatz wurde abgebrochen.' }
const DANN = { 'überleben': 'ueberleben', ueberleben: 'ueberleben', erreichen: 'erreichen' }
// Freischalt-Schlüssel 'art:id' – waffe und aufsatz für Zu Fuß, jede andere Art (strecke:, level:, auto:) für andere Spiele
const KEY = /^[a-z]+:[\w-]+$/
// Wörter im Menü: Standard sind die Shooter-Wörter (Häuserkampf); ein Rennen setzt z. B. einheit 'Rennen'
const WORTE = ['einheit', 'einheiten', 'kopf', 'besprechung', 'naechste', 'starten']
const HOEHE = 1.8   // Ort und Figur müssen auf demselben Geschoss liegen (Geschosshöhe im Bau-Kit: 3 m)

const istSchlicht = v => { if (!v || typeof v !== 'object') return false; const p = Object.getPrototypeOf(v); return p === Object.prototype || p === null }
const positiv = v => Number.isFinite(v) && v > 0
const mss = sek => { const s = Math.max(0, Math.round(sek)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }

/** defineKampagne({ titel, startFrei, sterneFrei, missionen }) → geprüfte Kampagne mit gefüllten Vorgaben.
 *  Wirft bei Fehlern mit klarer Meldung (doppelte IDs, fehlendes par.zeit/par.punkte, unbekannter Ziel-Typ ...). */
export function defineKampagne(k) {
  const fehler = t => { throw new Error('Kampagne: ' + t) }
  if (!istSchlicht(k)) fehler('Beschreibung fehlt')
  if (!Array.isArray(k.missionen) || !k.missionen.length) fehler('keine Missionen')
  const keys = (liste, wo) => {
    if (liste !== undefined && !Array.isArray(liste)) fehler(wo + ' muss eine Liste sein')
    for (const key of liste || []) if (typeof key !== 'string' || !KEY.test(key)) fehler(`${wo}: '${key}' ist kein Schlüssel wie 'waffe:mp', 'aufsatz:griff' oder 'strecke:wald'`)
    return [...(liste || [])]
  }
  const ids = new Set()
  const missionen = k.missionen.map((m, nr) => {
    if (!istSchlicht(m) || typeof m.id !== 'string' || !m.id) fehler(`Mission ${nr + 1} ohne id`)
    const wo = 'Mission ' + m.id
    if (ids.has(m.id)) fehler(wo + ' gibt es doppelt')
    ids.add(m.id)
    if (typeof m.name !== 'string' || !m.name) fehler(wo + ' ohne name')
    if (!positiv(m.par?.zeit)) fehler(wo + ' ohne par.zeit')
    if (!positiv(m.par?.punkte)) fehler(wo + ' ohne par.punkte')
    if (m.patch !== undefined && !istSchlicht(m.patch)) fehler(wo + ': patch muss ein Objekt sein')
    if (m.patch?.loadout !== undefined) fehler(wo + ': patch.loadout ist nicht erlaubt (die Ausrüstung gehört dem Waffenschrank)')
    if (m.aufbau !== undefined && typeof m.aufbau !== 'function') fehler(wo + ': aufbau muss eine Funktion sein')
    if (m.wertung !== undefined && typeof m.wertung !== 'function') fehler(wo + ': wertung muss eine Funktion sein')
    if (!Array.isArray(m.ziele) || !m.ziele.length) fehler(wo + ' ohne Ziele')
    const zielIds = new Set()
    for (const z of m.ziele) {
      if (!istSchlicht(z) || typeof z.id !== 'string' || !z.id) fehler(wo + ': Ziel ohne id')
      const zw = `${wo}, Ziel ${z.id}`
      if (zielIds.has(z.id)) fehler(zw + ' gibt es doppelt')
      zielIds.add(z.id)
      if (!TYPEN.includes(z.typ)) fehler(`${zw}: unbekannter typ '${z.typ}'`)
      if (typeof z.text !== 'string' || !z.text) fehler(zw + ' ohne text')
      if (z.typ === 'ausschalten' && !z.tag) fehler(zw + ' ohne tag')
      if ((z.typ === 'erreichen' || z.typ === 'begleiten') && !z.ort) fehler(zw + ' ohne ort')
      if (z.typ === 'begleiten' && !z.wer) fehler(zw + ' ohne wer')
      if ((z.typ === 'benutzen' || z.typ === 'halten') && !positiv(z.dauer)) fehler(zw + ' ohne dauer')
      if (z.typ === 'zeit' && !positiv(z.sek)) fehler(zw + ' ohne sek')
      if (z.typ === 'zeit' && z.dann !== undefined && !DANN[z.dann]) fehler(`${zw}: dann muss 'erreichen' oder 'überleben' sein`)
      if (z.typ === 'sammeln' && !z.tag) fehler(zw + ' ohne tag')
      for (const f of ['frist', 'r', 'maxDraussen', 'anzahl']) if (z[f] !== undefined && !positiv(z[f])) fehler(`${zw}: ${f} muss größer 0 sein`)
    }
    if (m.ziele.every(z => z.optional)) fehler(wo + ' hat nur optionale Ziele')
    for (const id of Object.keys(m.phase || {})) {
      if (!zielIds.has(id)) fehler(`${wo}: phase.${id} gehört zu keinem Ziel`)
      if (typeof m.phase[id] !== 'function') fehler(`${wo}: phase.${id} muss eine Funktion sein`)
    }
    return { ort: '', text: '', ...m, patch: m.patch || {}, phase: m.phase || {}, schaltetFrei: keys(m.schaltetFrei, wo + ', schaltetFrei') }
  })
  const sterneFrei = (k.sterneFrei || []).map(s => {
    if (!istSchlicht(s) || !positiv(s.ab)) fehler('sterneFrei braucht { ab, keys }')
    return { ab: s.ab, keys: keys(s.keys, 'sterneFrei ab ' + s.ab) }
  }).sort((a, b) => a.ab - b.ab)
  let worte
  if (k.worte !== undefined) {
    if (!istSchlicht(k.worte)) fehler('worte muss ein Objekt sein')
    worte = {}
    for (const [key, w] of Object.entries(k.worte)) {
      if (key === 'stufen') {
        if (!Array.isArray(w) || w.length !== 3 || !w.every(x => typeof x === 'string' && x)) fehler('worte.stufen braucht drei Namen (leicht, normal, schwer)')
        worte.stufen = [...w]
      } else if (WORTE.includes(key)) {
        if (typeof w !== 'string' || !w) fehler(`worte.${key} muss ein Text sein`)
        worte[key] = w
      } else fehler(`worte.${key} gibt es nicht (erlaubt: ${[...WORTE, 'stufen'].join(', ')})`)
    }
  }
  return { ...k, titel: String(k.titel || ''), startFrei: keys(k.startFrei, 'startFrei'), sterneFrei, missionen, ...(worte ? { worte } : {}) }
}

// Legt patch über basis: kopiert flach jede Ebene, die der Patch berührt; alles andere bleibt dasselbe Objekt.
// Werte aus dem Patch werden kopiert, damit die laufende Spec nie in die Missionsbeschreibung zurückschreibt.
function mische(basis, patch) {
  const neu = basis ? { ...basis } : {}
  for (const key of Object.keys(patch)) {
    const p = patch[key], b = basis?.[key]
    neu[key] = istSchlicht(p) ? mische(istSchlicht(b) ? b : null, p) : Array.isArray(p) ? p.map(kopie) : p
  }
  return neu
}
const kopie = v => (istSchlicht(v) ? mische(null, v) : Array.isArray(v) ? v.map(kopie) : v)

/** missionSpec(spec, { mission, stufe }) → neue Spec für diese Mission. mission: Missions-Objekt oder id aus
 *  spec.kampagne. Setzt rules.mode 'free', rules.difficulty = stufe und einsatz = { id, stufe }.
 *  spec selbst bleibt unverändert; spec.loadout bleibt absichtlich dasselbe Objekt (der Waffenschrank schreibt hinein). */
export function missionSpec(spec, { mission, stufe = 'normal' } = {}) {
  const m = typeof mission === 'string' ? spec.kampagne?.missionen?.find(x => x.id === mission) : mission
  if (!m?.id) throw new Error(`missionSpec: Mission '${mission}' gibt es nicht`)
  if (m.patch?.loadout !== undefined) throw new Error(`missionSpec: Mission ${m.id} darf loadout nicht patchen`)
  const neu = mische(spec, m.patch || {})
  neu.rules = { ...neu.rules, mode: 'free', difficulty: stufe }
  neu.einsatz = { id: m.id, stufe }
  return neu
}

const koord = (p, i) => (Array.isArray(p) ? p[i] : i === 0 ? p.x : i === 1 ? p.y : p.z)
// Im Kreis um den Ort und auf demselben Geschoss (die Höhe zählt nur, wenn beide eine haben)
function imOrt(p, o, r) {
  if (!p || !o) return false
  const dx = koord(p, 0) - o.x, dz = koord(p, 2) - o.z, rad = r ?? o.r ?? 2
  if (dx * dx + dz * dz > rad * rad) return false
  const py = koord(p, 1)
  return !(Number.isFinite(py) && Number.isFinite(o.y)) || Math.abs(py - o.y) <= HOEHE
}

/** createMission(def, env) → { start(zustand), tick(dt), erfuelle(id), scheitere(grund), unterbrich(id), sammle(tag, n),
 *    ziele(), aktuell(), status, grund, zeit, zustand() }
 *  env = { spieler() → { pos, hp }, lebend(tag), pos(wer), haelt(id), ort(key) → { x, y, z, r }, melde(name, daten) }
 *  Meldungen: 'ziel' { id, ziel } (Ziel wird aktiv), 'fertig' { id, ziel, status }, 'checkpoint' { id, zustand },
 *  'sieg' { zeit }, 'gescheitert' { grund, id }. Gründe: 'frist', 'draussen', 'zeit' oder der Text aus scheitere().
 *  Meldungen gehen erst am Ende von tick/erfuelle/... hinaus; ein Hörer darf darin erfuelle() oder scheitere() rufen.
 *  start(zustand) setzt einen Stand aus zustand() fort und meldet dabei kein 'ziel' – wer fortsetzt, fragt aktuell(). */
export function createMission(def, env) {
  const zs = def.ziele, n = zs.length
  const gruppen = []
  zs.forEach((z, i) => { if (i && z.parallel && zs[i - 1].parallel) gruppen[gruppen.length - 1].push(i); else gruppen.push([i]) })
  const st = zs.map(() => ({ s: 'offen', t: 0, aus: 0, rest: null, gesehen: false, max: 0, lebend: 0 }))
  const sicht = zs.map(z => ({ id: z.id, typ: z.typ, text: z.text, optional: !!z.optional, status: 'offen', fortschritt: 0, rest: null, draussen: null }))
  const aktive = [], post = []
  let status = 'laeuft', grund = null, zeit = 0, gi = 0, gestartet = false, letzteHp = NaN, spuelt = false

  const index = id => zs.findIndex(z => z.id === id)
  const sende = (name, daten) => post.push(name, daten)
  function spuele() {
    if (spuelt) return
    spuelt = true
    try { while (post.length) { const name = post.shift(), daten = post.shift(); env.melde?.(name, daten) } }
    finally { spuelt = false }
  }
  function leeren() {
    for (const s of st) { s.s = 'offen'; s.t = 0; s.aus = 0; s.rest = null; s.gesehen = false; s.max = 0; s.lebend = 0 }
    status = 'laeuft'; grund = null; zeit = 0; gi = 0; letzteHp = NaN; post.length = 0
  }
  function aktiviere(g, still) {
    for (const i of gruppen[g]) {
      if (st[i].s !== 'offen') continue
      st[i].s = 'aktiv'; st[i].rest = zs[i].frist ?? null
      if (!still) sende('ziel', { id: zs[i].id, ziel: zs[i] })
    }
  }
  const gruppeFertig = g => gruppen[g].every(i => zs[i].optional || st[i].s === 'geschafft')
  function ende(neu, warum, id) {
    status = neu; grund = warum
    if (neu === 'geschafft') {
      for (const s of st) if (s.s === 'offen' || s.s === 'aktiv') s.s = 'verpasst'
      sende('sieg', { zeit })
    } else sende('gescheitert', { grund: warum, id })
  }
  function weiter(still) {
    while (status === 'laeuft' && gruppeFertig(gi)) {
      if (++gi >= gruppen.length) { ende('geschafft', null, null); return }
      aktiviere(gi, still)
    }
  }
  function abschluss(i) {
    st[i].s = 'geschafft'; st[i].rest = null
    sende('fertig', { id: zs[i].id, ziel: zs[i], status: 'geschafft' })
    const stelle = post.length
    weiter(false)
    // Der Checkpoint trägt schon den Stand mit den nächsten Zielen und geht vor deren 'ziel'-Meldung hinaus
    if (zs[i].checkpoint && status === 'laeuft') post.splice(stelle, 0, 'checkpoint', { id: zs[i].id, zustand: zustand() })
  }
  function verfehlt(i, warum) {
    st[i].rest = null
    if (zs[i].optional) { st[i].s = 'verpasst'; sende('fertig', { id: zs[i].id, ziel: zs[i], status: 'verpasst' }) }
    else { st[i].s = 'gescheitert'; ende('gescheitert', warum, zs[i].id) }
  }

  function start(zustandAlt) {
    leeren(); gestartet = true
    const z = zustandAlt
    const passt = istSchlicht(z) && z.v === 1 && z.id === def.id && z.status === 'laeuft' && istSchlicht(z.ziele) &&
      zs.every(q => ['offen', 'aktiv', 'geschafft', 'verpasst'].includes(z.ziele[q.id]?.s))
    if (!passt) { aktiviere(0, false); weiter(false); spuele(); return false }
    zeit = positiv(z.zeit) ? z.zeit : 0
    zs.forEach((q, i) => {
      const a = z.ziele[q.id], s = st[i]
      s.s = a.s; s.t = positiv(a.t) ? a.t : 0; s.rest = s.s === 'aktiv' && positiv(a.rest) ? a.rest : null
      if (s.s === 'aktiv' && q.frist && s.rest === null) s.rest = q.frist
    })
    // Die Welt wird beim Fortsetzen neu aufgebaut: 'gesehen' und die Zeit draußen beginnen von vorn (oben geleert)
    aktiviere(0, true); weiter(true); post.length = 0
    return true
  }

  function tick(dt) {
    if (!gestartet) start()
    if (status !== 'laeuft' || !(dt > 0)) return
    zeit += dt
    const sp = env.spieler?.() || null, hp = sp?.hp
    const getroffen = Number.isFinite(hp) && hp < letzteHp
    if (Number.isFinite(hp)) letzteHp = hp
    aktive.length = 0
    for (let i = 0; i < n; i++) if (st[i].s === 'aktiv') aktive.push(i)   // neu aktivierte Ziele sind erst im nächsten Schritt dran
    for (const i of aktive) {
      if (status !== 'laeuft') break
      const z = zs[i], s = st[i]
      if (s.s !== 'aktiv') continue
      let fertig = false, warum = null
      if (z.typ === 'ausschalten') {
        s.lebend = Math.max(0, env.lebend?.(z.tag) || 0)
        if (s.lebend > 0) { s.gesehen = true; s.max = Math.max(s.max, s.lebend) } else fertig = s.gesehen
      } else if (z.typ === 'erreichen') {
        fertig = imOrt(sp?.pos, env.ort?.(z.ort), z.r)
      } else if (z.typ === 'begleiten') {
        fertig = imOrt(env.pos?.(z.wer), env.ort?.(z.ort), z.r)
      } else if (z.typ === 'benutzen') {
        if (z.abbruchBeiTreffer && getroffen) s.t = 0
        else if (env.haelt?.(z.id)) s.t += dt
        else s.t = Math.max(0, s.t - 2 * dt)
        fertig = s.t >= z.dauer - 1e-9
      } else if (z.typ === 'halten') {
        if (!z.ort || imOrt(sp?.pos, env.ort?.(z.ort), z.r)) { s.t += dt; s.aus = 0 }
        else { s.aus += dt; if (z.maxDraussen && s.aus >= z.maxDraussen - 1e-9) warum = 'draussen' }
        fertig = s.t >= z.dauer - 1e-9
      } else if (z.typ === 'zeit') {
        s.t += dt
        if (DANN[z.dann] === 'erreichen') {
          fertig = !!z.ort && imOrt(sp?.pos, env.ort?.(z.ort), z.r)
          if (!fertig && s.t >= z.sek - 1e-9) warum = 'zeit'
        } else fertig = s.t >= z.sek - 1e-9
      } else if (z.typ === 'sammeln') {
        fertig = s.t >= (z.anzahl ?? 1)
      }
      if (fertig) { abschluss(i); continue }
      if (!warum && s.rest !== null) { s.rest -= dt; if (s.rest <= 1e-9) { s.rest = 0; warum = 'frist' } }
      if (warum) verfehlt(i, warum)
    }
    spuele()
  }

  function erfuelle(id) {
    if (!gestartet) start()
    const i = index(id)
    if (status !== 'laeuft' || i < 0 || (st[i].s !== 'offen' && st[i].s !== 'aktiv')) return false
    abschluss(i); spuele()
    return true
  }
  function scheitere(warum = 'abbruch') {
    if (!gestartet) start()
    if (status !== 'laeuft') return false
    ende('gescheitert', warum, null); spuele()
    return true
  }
  /** Zählt n Stück (Standard 1) mit dem tag für jedes aktive sammeln-Ziel; fertig wird es im nächsten tick().
   *  Liefert true, wenn ein Ziel das Stück gebraucht hat. Die Laufzeit ruft es aus ihrem Ereignis (z. B. g.on('gesammelt')). */
  function sammle(tag, n = 1) {
    if (status !== 'laeuft' || !(n > 0)) return false
    let etwas = false
    for (let i = 0; i < zs.length; i++) {
      if (zs[i].typ !== 'sammeln' || zs[i].tag !== tag || st[i].s !== 'aktiv') continue
      st[i].t = Math.min(zs[i].anzahl ?? 1, st[i].t + n)
      etwas = true
    }
    return etwas
  }
  /** Setzt ein aktives benutzen-Ziel auf 0 zurück; ohne id alle. */
  function unterbrich(id) {
    let etwas = false
    for (let i = 0; i < n; i++) {
      if (zs[i].typ !== 'benutzen' || st[i].s !== 'aktiv' || (id !== undefined && zs[i].id !== id)) continue
      if (st[i].t > 0) etwas = true
      st[i].t = 0
    }
    return etwas
  }

  function fuelle(i) {
    const z = zs[i], s = st[i], v = sicht[i], aktiv = s.s === 'aktiv'
    v.status = s.s
    v.fortschritt = s.s === 'geschafft' ? 1
      : z.typ === 'benutzen' || z.typ === 'halten' ? Math.min(1, s.t / z.dauer)
      : z.typ === 'zeit' ? Math.min(1, s.t / z.sek)
      : z.typ === 'sammeln' ? Math.min(1, s.t / (z.anzahl ?? 1))
      : z.typ === 'ausschalten' && s.max > 0 ? 1 - s.lebend / s.max : 0
    v.rest = !aktiv ? null : s.rest !== null ? s.rest : z.typ === 'halten' ? Math.max(0, z.dauer - s.t) : z.typ === 'zeit' ? Math.max(0, z.sek - s.t) : null
    v.draussen = aktiv && z.typ === 'halten' && z.maxDraussen && s.aus > 0 ? Math.max(0, z.maxDraussen - s.aus) : null
    return v
  }
  function zustand() {
    const ziele = {}
    zs.forEach((z, i) => { ziele[z.id] = { s: st[i].s, t: st[i].t, rest: st[i].rest } })
    return { v: 1, id: def.id, status, grund, zeit, ziele }
  }

  return {
    start, tick, erfuelle, scheitere, unterbrich, sammle, zustand,
    /** Alle Ziele in Reihenfolge: { id, typ, text, optional, status, fortschritt 0..1, rest (Sekunden oder null),
     *  draussen (Sekunden bis zum Scheitern oder null) }. Die Liste und ihre Einträge werden wiederverwendet. */
    ziele() { for (let i = 0; i < n; i++) fuelle(i); return sicht },
    /** Das erste aktive Pflichtziel (Eintrag wie in ziele()) oder null. */
    aktuell() {
      for (let i = 0; i < n; i++) if (st[i].s === 'aktiv' && !zs[i].optional) return fuelle(i)
      return null
    },
    get status() { return status },
    get grund() { return grund },
    get zeit() { return zeit },
  }
}

/** werte(stats, def, stufe) → { geschafft, zeit, punkte, sterne, zeilen: [{ label, wert, punkte }] }
 *  stats: { zeit (Sekunden), schuesse, treffer, kopf, erlitten, optional (Zahl geschaffter Nebenziele),
 *  geschafft (false = gescheitert) }. stufe: Punkte-Faktor der Schwierigkeit als Zahl (SCHWIERIGKEIT[x].punkte).
 *  Sterne: 1 geschafft, 2 ab 60 % von par.punkte, 3 ab 100 % – gemessen an der Leistung vor dem Stufen-Faktor (der hebt
 *  nur die Punkte; die Stufe wirkt über stärkere Gegner). Das Ergebnis passt unverändert in fortschritt.melde.
 *  Hat die Mission eine eigene wertung(stats, stufe) → [{ name, wert, punkte }], ersetzen deren Zeilen die Shooter-Zeilen
 *  (Rennen: Platz, Rundenzeit, Sauber gefahren …); stats kommt mit geschafft durch, Stufen-Faktor und Sterne wie oben. */
export function werte(stats = {}, def, stufe = 1) {
  const zahl = v => (Number.isFinite(v) && v > 0 ? v : 0)
  const geschafft = stats.geschafft !== false, faktor = positiv(stufe) ? stufe : 1
  const zeit = zahl(stats.zeit), schuesse = zahl(stats.schuesse), treffer = Math.min(schuesse, zahl(stats.treffer))
  const kopf = zahl(stats.kopf), erlitten = Math.round(zahl(stats.erlitten))
  const nebenGesamt = def.ziele.filter(z => z.optional).length, neben = Math.min(nebenGesamt, zahl(stats.optional))
  const quote = schuesse ? treffer / schuesse : 0
  const zeilen = []
  if (typeof def.wertung === 'function') {
    const eigene = def.wertung({ ...stats, geschafft }, faktor)
    if (!Array.isArray(eigene)) throw new Error(`Mission ${def.id}: wertung muss eine Liste [{ name, wert, punkte }] liefern`)
    for (const z of eigene) zeilen.push({ label: String(z?.name ?? ''), wert: z?.wert === undefined || z?.wert === null ? '' : String(z.wert), punkte: Number.isFinite(z?.punkte) ? Math.round(z.punkte) : 0 })
  } else if (geschafft) {
    zeilen.push({ label: 'Einsatz erfüllt', wert: '', punkte: 1000 })
    // genau in der Sollzeit 1000, doppelt so schnell 1500, doppelt so langsam 0
    zeilen.push({ label: 'Zeit', wert: mss(zeit), punkte: Math.round(1000 * Math.min(1.5, Math.max(0, 2 - zeit / def.par.zeit))) })
  }
  if (typeof def.wertung !== 'function') {
    zeilen.push({ label: 'Trefferquote', wert: Math.round(quote * 100) + ' %', punkte: Math.round(500 * quote) })
    zeilen.push({ label: 'Kopftreffer', wert: String(kopf), punkte: 50 * kopf })
    if (geschafft) zeilen.push({ label: 'Unversehrt', wert: erlitten + ' Schaden', punkte: Math.max(0, 500 - 2 * erlitten) })
    if (nebenGesamt) zeilen.push({ label: 'Nebenziele', wert: neben + '/' + nebenGesamt, punkte: 300 * neben })
  }
  const summe = zeilen.reduce((s, z) => s + z.punkte, 0), punkte = Math.round(summe * faktor)
  if (faktor !== 1) zeilen.push({ label: 'Stufe', wert: '×' + String(Math.round(faktor * 100) / 100).replace('.', ','), punkte: punkte - summe })
  const sterne = !geschafft ? 0 : summe >= def.par.punkte ? 3 : summe >= 0.6 * def.par.punkte ? 2 : 1
  return { geschafft, zeit, punkte, sterne, zeilen }
}
