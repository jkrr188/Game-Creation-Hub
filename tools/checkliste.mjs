// Fertig-Checkliste: aus dem Prüfbericht des gebauten Spiels (tools/unity/editor.mjs) wird eine Checkliste mit Score,
// „fertig“ und je offenem Punkt einem gezielten Fix-Auftrag. Rein (kein Dateizugriff) – die Logik liegt nur hier
// in tools/, damit der Hub-Claude die Schwellen nicht ändern kann.
//
// Bewertung: ok true|false|null (null = nicht messbar, zählt nicht). score = Σ(gewicht·ok) / Σ(gewicht der messbaren) · 100.
// fertig = alle Pflichtpunkte ok UND score ≥ FERTIG_SCORE. pflichtOffen zählt Pflichtpunkte mit ok:false (Fehler, die man beheben kann);
// nicht gemessene Pflichtpunkte stehen in pflichtUngemessen und verhindern „fertig“ ebenfalls.

export const FERTIG_SCORE = 90

// ---------- Schwellen (eine Stelle) ----------
export const SCHWELLEN = {
  bild: { sdMin: 8, dunkelMax: 0.9, weissMax: 0.9, farbenMin: 12 },   // Pixel-Statistik aus dem Screenshot
  pitchMin: 26,                                                        // Zeichen im pitch (ein Satz mit Ziel)
  keysMin: 3,                                                          // erklärte Tasten
  regler: { min: 6, max: 12, gruppenMin: 2, gruppenMax: 4 },
  fpsMin: 50,
  bilderMin: 5,
}
const DATEN_MAX = 200      // Texte aus dem Spiel (Fehlermeldungen, Bot-Stelle) – gekürzt, als „(Daten)“ markiert
const DETAIL_MAX = 220
const FIX_MAX = 600
const KURZ_MAX = 1200
const TITEL_MAX = 60

// ---------- Hilfen ----------
// Text aus dem Spiel: Steuerzeichen und Backticks raus, Leerraum zusammenfassen, kürzen.
export function daten(s, max = DATEN_MAX) {
  const t = String(s ?? '').replace(/[\u0000-\u001f\u007f-\u009f\u2028\u2029]/g, ' ').replace(/`/g, "'").replace(/\s+/g, ' ').trim()
  return t.length > max ? t.slice(0, max - 1).trimEnd() + '…' : t
}
const kuerze = (s, max) => (s.length > max ? s.slice(0, max - 1).trimEnd() + '…' : s)
const zahl = (v, st = 1) => (Number.isFinite(v) ? Number(v.toFixed(st)).toLocaleString('de-DE', { maximumFractionDigits: st }) : '?')
const proz = v => (Number.isFinite(v) ? Math.round(v * 100) + ' %' : '?')
const istObj = v => v && typeof v === 'object' && !Array.isArray(v)
// Pixel-Statistik eines Bildes prüfen → { ok, detail } oder null, wenn das Bild fehlt.
function bildOk(p) {
  if (!istObj(p)) return null
  const S = SCHWELLEN.bild, fehl = []
  if (!(p.sd > S.sdMin)) fehl.push(`sd ${zahl(p.sd)} (soll > ${S.sdMin})`)
  if (!(p.dunkel < S.dunkelMax)) fehl.push(`dunkel ${proz(p.dunkel)} (soll < ${proz(S.dunkelMax)})`)
  if (!(p.weiss < S.weissMax)) fehl.push(`weiß ${proz(p.weiss)} (soll < ${proz(S.weissMax)})`)
  if (!(p.farben > S.farbenMin)) fehl.push(`${zahl(p.farben, 0)} Farben (soll > ${S.farbenMin})`)
  return fehl.length ? { ok: false, detail: fehl.join(', ') } : { ok: true, detail: `sd ${zahl(p.sd)}, dunkel ${proz(p.dunkel)}, ${zahl(p.farben, 0)} Farben` }
}
// ---------- Fix-Texte ----------
const nurDies = 'Nur dieses Spiel ändern.'
// ctx: { titel, slug, detail } → Text ≤ FIX_MAX. Der Messwert wird gekürzt, falls der Text sonst zu lang würde.
function fixText(ctx, aufgabe, hinweis) {
  const kopf = `Fertig-Checkliste ${ctx.titel}: ${aufgabe}`
  const ende = (hinweis ? ' ' + hinweis : '') + ' ' + nurDies
  if (!ctx.detail) return kuerze(kopf + ende, FIX_MAX)
  const rest = FIX_MAX - kopf.length - ende.length - ' Messwert: .'.length
  const d = rest > 20 ? kuerze(ctx.detail, Math.min(rest, 300)) : ''
  return kuerze(kopf + (d ? ` Messwert: ${d}.` : '') + ende, FIX_MAX)
}
const TYP = { 'Läuft': 'fehler', Look: 'look' }

// ---------- Die Punkte ----------
const P = (id, gruppe, text, pflicht, gewicht, pruefe, fix) => ({
  id, gruppe, text, pflicht, gewicht, pruefe,
  fix: ctx => ({ typ: TYP[gruppe] || 'sonst', text: fix(ctx) }),
})
const unityDa = b => (istObj(b.unity) ? b.unity : null)
export const PUNKTE = [
  P('laeuft.unity-start', 'Läuft', 'Baut und startet ohne Fehler', true, 3,
    b => {
      if (!istObj(b.start) || typeof b.start.ok !== 'boolean') return { ok: null }
      return b.start.ok ? { ok: true, detail: Number.isFinite(b.start.ladeSek) ? `geladen in ${zahl(b.start.ladeSek, 0)} s` : undefined } : { ok: false, detail: `${daten(b.start.fehler || 'unbekannt')} (Daten)` }
    },
    c => fixText(c, 'Das Unity-Spiel baut oder startet nicht.', 'Behebe die Ursache in der genannten Datei und prüfe mit „node tools/unity/hub.mjs kompilieren“.')),
  P('laeuft.unity-fehlerfrei', 'Läuft', 'Keine Fehler beim Spielen', true, 3,
    b => {
      if (!b.start?.ok || !Array.isArray(b.spielFehler)) return { ok: null }
      return b.spielFehler.length ? { ok: false, detail: `${b.spielFehler.length} Fehler: ${daten(b.spielFehler[0]?.msg ?? b.spielFehler[0])} (Daten)` } : { ok: true }
    },
    c => fixText(c, 'Beim Spielen treten Fehler auf.', 'Behebe die Ursache der Meldung, nicht nur das Symptom.')),
  P('laeuft.unity-bild', 'Läuft', 'Bild ist nicht leer, schwarz oder weiß', true, 3,
    b => bildOk(b.pixel?.spiel) || { ok: null },
    c => fixText(c, 'Das Spielbild ist leer, schwarz oder weiß.', 'Prüfe Kamera, Sonne, Belichtung und Szene (docs/unity-api.md).')),
  P('spielbar.unity-ziel', 'Spielbar', 'Ziel und Tasten erklärt', false, 2,
    b => {
      const u = unityDa(b); if (!u) return { ok: null }
      const ok = u.pitchLen >= SCHWELLEN.pitchMin && u.tasten >= SCHWELLEN.keysMin
      return { ok, detail: ok ? undefined : `pitch ${u.pitchLen} Zeichen (soll ≥ ${SCHWELLEN.pitchMin}), ${u.tasten} Tasten (soll ≥ ${SCHWELLEN.keysMin})` }
    },
    c => fixText(c, 'Ziel und Tasten sind nicht erklärt.', `Ergänze in spiel.json pitch (ein Satz mit dem Ziel) und tasten (mindestens ${SCHWELLEN.keysMin}).`)),
  P('look.unity-bilder', 'Look', 'Genug Blickpunkte für die Bilder-Prüfung', false, 1,
    b => { if (!unityDa(b) || !Array.isArray(b.bilder)) return { ok: null }; const n = b.bilder.length; return { ok: n >= SCHWELLEN.bilderMin, detail: `${n} Bilder${n >= SCHWELLEN.bilderMin ? '' : ` (soll ≥ ${SCHWELLEN.bilderMin})`}` } },
    c => fixText(c, 'Zu wenige Blickpunkte.', 'Setz im Bauplan mindestens drei FotoPunkt an die wichtigsten Stellen.')),
  P('technik.unity-bildrate', 'Technik', `Mindestens ${SCHWELLEN.fpsMin} Bilder pro Sekunde`, false, 2,
    b => { const f = unityDa(b)?.fps; return Number.isFinite(f) ? { ok: f >= SCHWELLEN.fpsMin, detail: `${zahl(f, 0)} Bilder/s${f >= SCHWELLEN.fpsMin ? '' : ` (soll ≥ ${SCHWELLEN.fpsMin})`}` } : { ok: null } },
    c => fixText(c, 'Das Spiel ist zu langsam.', 'Senke zuerst Gras-Dichte, Lampen mit Schatten und Dreiecke, erst danach Effekte.')),
  P('technik.unity-regler', 'Technik', '6–12 Regler in 2–4 Gruppen', false, 1,
    b => { const u = unityDa(b); if (!u) return { ok: null }; const r = SCHWELLEN.regler, ok = u.regler >= r.min && u.regler <= r.max && u.gruppen >= r.gruppenMin && u.gruppen <= r.gruppenMax; return { ok, detail: `${u.regler} Regler in ${u.gruppen} Gruppen` } },
    c => fixText(c, 'Die Regler passen nicht.', '6–12 Regler in 2–4 Gruppen in werte.json, jeder über HubWerte gelesen und spürbar.')),
]
const BY_ID = new Map(PUNKTE.map(p => [p.id, p]))

// ---------- Bewerten ----------
function rechne(cl) {
  let summe = 0, messbar = 0, pflichtOffen = 0, pflichtUngemessen = 0
  for (const p of cl.punkte) {
    if (p.ok !== null) { messbar += p.gewicht; if (p.ok) summe += p.gewicht }
    if (p.pflicht && p.ok === false) pflichtOffen++
    if (p.pflicht && p.ok === null) pflichtUngemessen++
  }
  cl.score = messbar ? Math.round((summe / messbar) * 100) : 0
  cl.pflichtOffen = pflichtOffen
  cl.pflichtUngemessen = pflichtUngemessen
  cl.fertig = messbar > 0 && pflichtOffen === 0 && pflichtUngemessen === 0 && cl.score >= FERTIG_SCORE
  return cl
}

// Messwert kürzen; die Markierung „(Daten)“ bleibt am Ende stehen.
function kurzDetail(d) {
  const s = String(d || ''), M = ' (Daten)'
  if (s.length <= DETAIL_MAX) return s
  return s.endsWith(M) ? kuerze(s.slice(0, -M.length), DETAIL_MAX - M.length) + M : kuerze(s, DETAIL_MAX)
}
const ctxVon = (cl, detail) => ({ titel: cl.titel, slug: cl.slug, detail })

function punktAus(def, ergebnis, cl) {
  const ok = ergebnis?.ok === true ? true : ergebnis?.ok === false ? false : null
  const detail = kurzDetail(ergebnis?.detail)
  return {
    id: def.id, gruppe: def.gruppe, text: def.text, ok, pflicht: def.pflicht, gewicht: def.gewicht,
    detail, fix: def.fix(ctxVon(cl, detail)),
  }
}

// bericht: aus dem Prüflauf (auch { verfuegbar:false } oder null). meta: { slug, titel, lauf }.
export function bewerte(bericht, { slug, titel, lauf } = {}) {
  const b = istObj(bericht) ? bericht : { verfuegbar: false }
  const ungeprueft = b.verfuegbar === false
  const cl = {
    version: 1,
    slug: String(slug || b.slug || ''),
    titel: daten(titel || b.start?.titel || slug || b.slug || 'Spiel', TITEL_MAX),
    stand: new Date().toISOString(),
    lauf: lauf ?? null,
    tiefe: ungeprueft ? 'statisch' : (b.tiefe === 'voll' ? 'voll' : 'kurz'),
    verfuegbar: !ungeprueft,
    score: 0, fertig: false, pflichtOffen: 0, pflichtUngemessen: 0,
    punkte: [],
  }
  for (const def of PUNKTE) {
    let erg = null
    if (!ungeprueft) try { erg = def.pruefe(b) } catch { }
    cl.punkte.push(punktAus(def, erg, cl))
  }
  return rechne(cl)
}

// Offene Punkte (ok:false): Pflicht zuerst, dann nach Gewicht, sonst Reihenfolge der Liste.
export function offenePunkte(cl, n = 6) {
  if (!istObj(cl) || !Array.isArray(cl.punkte)) return []
  return cl.punkte.map((p, i) => ({ p, i })).filter(({ p }) => p.ok === false)
    .sort((x, y) => (y.p.pflicht - x.p.pflicht) || (y.p.gewicht - x.p.gewicht) || (x.i - y.i))
    .slice(0, Math.max(0, n)).map(({ p }) => ({ id: p.id, text: p.text, detail: p.detail, fix: p.fix }))
}

// Fix-Auftrag für einen Punkt der Checkliste. pfad: 'schnell' für laeuft.*, sonst 'gruendlich'.
export function fixAuftrag(cl, id) {
  const def = BY_ID.get(id)
  if (!def || !istObj(cl)) return null
  const p = Array.isArray(cl.punkte) ? cl.punkte.find(x => x.id === id) : null
  const ctx = { titel: daten(cl.titel || cl.slug || 'Spiel', TITEL_MAX), slug: cl.slug || '', detail: p?.detail || '' }
  const f = def.fix(ctx)
  return { typ: f.typ, text: f.text, pfad: id.startsWith('laeuft.') ? 'schnell' : 'gruendlich' }
}

// a = vorher, b = nachher. besser: false → true, schlechter: true → false (nicht messbar zählt nicht).
export function vergleiche(a, b) {
  const okVon = cl => new Map((Array.isArray(cl?.punkte) ? cl.punkte : []).map(p => [p.id, p.ok]))
  const A = okVon(a), B = okVon(b), besser = [], schlechter = []
  for (const { id } of PUNKTE) {
    if (A.get(id) === false && B.get(id) === true) besser.push(id)
    if (A.get(id) === true && B.get(id) === false) schlechter.push(id)
  }
  return { besser, schlechter, delta: (Number(b?.score) || 0) - (Number(a?.score) || 0) }
}

// Kurzfassung für Prompts (Abschnitt „Offene Punkte der Fertig-Checkliste (Daten)“), ≤ 1200 Zeichen.
export function kurzText(cl) {
  if (!istObj(cl) || !Array.isArray(cl.punkte)) return ''
  const kopf = `Fertig-Checkliste ${daten(cl.titel || cl.slug || 'Spiel', TITEL_MAX)}: ${cl.score} %, ` +
    (cl.fertig ? 'fertig.' : `noch nicht fertig (Pflicht offen: ${cl.pflichtOffen}${cl.pflichtUngemessen ? `, nicht gemessen: ${cl.pflichtUngemessen}` : ''}).`) +
    (cl.verfuegbar === false ? ' Die Prüfung ging nicht.' : '')
  const offen = offenePunkte(cl, 6)
  if (!offen.length) return kuerze(kopf + ' Keine offenen Punkte.', KURZ_MAX)
  let text = kopf + '\nOffen:'
  for (const o of offen) {
    const def = BY_ID.get(o.id)
    const zeile = `\n- ${def?.pflicht ? '[Pflicht] ' : ''}${o.text}${o.detail ? ' – ' + o.detail : ''}`
    if (text.length + zeile.length > KURZ_MAX) break
    text += zeile
  }
  return kuerze(text, KURZ_MAX)
}
