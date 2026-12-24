// Fertig-Checkliste: aus einem Prüfbericht (tools/spielpruefung.mjs, Format PLAN §2.8) wird eine Checkliste mit Score,
// „fertig“ und je offenem Punkt einem gezielten Fix-Auftrag. Rein (kein Browser, kein Dateizugriff) – die Logik liegt nur hier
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
  umfangMin: 3,                                                        // Missionen/Level/Strecken
  zielTypenMin: 2,
  stileMin: 3,
  regler: {                                                            // CLAUDE.md „Regler (tune)“
    standard: { min: 6, max: 12, gruppenMin: 2, gruppenMax: 4 },
    foot: { min: 6, max: 19, gruppenMin: 2, gruppenMax: 5 },           // footSetup gibt 12, dazu eigene Gruppe „Welt“
    huepf: { min: 6, max: 13, gruppenMin: 2, gruppenMax: 4 },          // huepfSetup gibt 13 in 4 Gruppen
  },
  schrittP95Max: 8,                                                    // ms, Bot in festen 1/60-s-Schritten
  zeichenaufrufeMax: 1500,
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
const shell = b => (istObj(b?.fakten?.shell) ? b.fakten.shell : null)
const ja = v => (v === true ? true : v === false ? false : null)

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
const shellPunkt = (feld, was) => b => {
  const v = ja(shell(b)?.[feld])
  return v === null ? { ok: null } : { ok: v, detail: v ? undefined : `${was} nicht gefunden` }
}

// ---------- Fix-Texte ----------
const REZEPT = 'docs/rezepte/kampagne.md'
const VORBILD = 'games/haeuserkampf (game.js + kampagne.js + missionen/)'
const nurDies = 'Nur dieses Spiel ändern.'
// ctx: { titel, slug, detail, laufzeit } → Text ≤ FIX_MAX. Der Messwert wird gekürzt, falls der Text sonst zu lang würde.
function fixText(ctx, aufgabe, hinweis) {
  const kopf = `Fertig-Checkliste ${ctx.titel}: ${aufgabe}`
  const ende = (hinweis ? ' ' + hinweis : '') + ' ' + nurDies
  if (!ctx.detail) return kuerze(kopf + ende, FIX_MAX)
  const rest = FIX_MAX - kopf.length - ende.length - ' Messwert: .'.length
  const d = rest > 20 ? kuerze(ctx.detail, Math.min(rest, 300)) : ''
  return kuerze(kopf + (d ? ` Messwert: ${d}.` : '') + ende, FIX_MAX)
}
const TYP = { 'Läuft': 'fehler', Spielbar: 'sonst', Rahmen: 'sonst', Inhalt: 'level', Look: 'look', Technik: 'sonst' }

// ---------- Die 19 Punkte (PLAN §2.9) ----------
const P = (id, gruppe, text, pflicht, gewicht, tiefe, pruefe, fix) => ({
  id, gruppe, text, pflicht, gewicht, tiefe, pruefe,
  fix: ctx => ({ typ: TYP[gruppe], text: fix(ctx) }),
})

export const PUNKTE = [
  P('laeuft.startet', 'Läuft', 'Startet ohne Fehler', true, 3, 'kurz',
    b => {
      if (!istObj(b.start) || typeof b.start.ok !== 'boolean') return { ok: null }
      return b.start.ok ? { ok: true, detail: Number.isFinite(b.start.ladeSek) ? `geladen in ${zahl(b.start.ladeSek, 0)} s` : undefined }
        : { ok: false, detail: `Start-Fehler: ${daten(b.start.fehler || 'unbekannt')} (Daten)` }
    },
    c => fixText(c, 'Das Spiel startet nicht sauber.', 'Finde die Ursache beim Laden (game.js, Importe, Spec-Felder laut docs/kit-api.md) und behebe sie gezielt, ohne Fehler zu verschlucken.')),
  P('laeuft.fehlerfrei', 'Läuft', 'Keine Fehler beim Spielen', true, 3, 'kurz',
    b => {
      const seite = Array.isArray(b.seitenFehler) ? b.seitenFehler : null, spiel = Array.isArray(b.spielFehler) ? b.spielFehler : null
      if (!seite && !spiel) return { ok: null }
      const alle = [...(seite || []).map(String), ...(spiel || []).map(f => (istObj(f) ? `${f.hook || 'spiel'}: ${f.msg ?? ''}` : String(f)))]
      return alle.length ? { ok: false, detail: `${alle.length} Fehler: ${daten(alle[0])} (Daten)` } : { ok: true }
    },
    c => fixText(c, 'Beim Spielen treten Fehler auf.', 'Behebe die Ursache der Meldung, nicht nur das Symptom (kein leeres try/catch). Danach muss das Spiel ohne Konsolenfehler laufen.')),
  P('laeuft.bild', 'Läuft', 'Bild ist nicht leer/schwarz', true, 3, 'kurz',
    b => bildOk(b.pixel?.spiel) || { ok: null },
    c => fixText(c, 'Das Spielbild ist leer, schwarz oder einfarbig.', 'Prüfe Kamera, Licht und Welt (world.light, world.sky, docs/kit-api.md §6), damit nach dem Start die Szene klar zu sehen ist.')),
  P('laeuft.steuerung', 'Läuft', 'Steuerung reagiert', true, 3, 'kurz',
    b => {
      const pflicht = Array.isArray(b.steuerung) ? b.steuerung.filter(s => istObj(s) && s.required) : []
      if (!pflicht.length) return { ok: null }
      const kaputt = pflicht.filter(s => s.ok !== true)
      return kaputt.length ? { ok: false, detail: `reagiert nicht: ${daten(kaputt.map(s => s.text).join('; '))} (Daten)` } : { ok: true, detail: `${pflicht.length} von ${pflicht.length} ok` }
    },
    c => fixText(c, 'Die Steuerung reagiert nicht wie erwartet.', 'Prüfe Eingabe und Spieler-Aufbau in game.js (docs/kit-api.md §3 und §4); Vorwärts muss den Spieler sichtbar bewegen.')),

  P('spielbar.ziel', 'Spielbar', 'Ziel und Tasten erklärt', false, 2, 'statisch',
    b => {
      const f = b.fakten
      if (!istObj(f) || !Number.isFinite(f.pitchLen) || !Number.isFinite(f.keys)) return { ok: null }
      const ok = f.pitchLen >= SCHWELLEN.pitchMin && f.keys >= SCHWELLEN.keysMin
      return { ok, detail: ok ? undefined : `pitch ${f.pitchLen} Zeichen (soll ≥ ${SCHWELLEN.pitchMin}), ${f.keys} Tasten (soll ≥ ${SCHWELLEN.keysMin})` }
    },
    c => fixText(c, 'Ziel und Tasten sind nicht erklärt.', `Ergänze im Spec pitch (ein Satz mit dem Ziel) und keys (mindestens ${SCHWELLEN.keysMin} Tasten), siehe docs/kit-api.md §2 und ${VORBILD}.`)),
  P('spielbar.durchspielbar', 'Spielbar', 'Bot schafft das Spiel', false, 3, 'voll',
    b => {
      if (!istObj(b.bot) || typeof b.bot.ok !== 'boolean') return { ok: null }
      if (b.bot.ok) return { ok: true, detail: `${b.bot.grund || 'sieg'}${b.bot.mission ? ' in ' + daten(b.bot.mission, 20) : ''}` }
      const teile = [`Grund ${daten(b.bot.grund || '?', 20)}`]
      if (b.bot.mission) teile.push(`Mission ${daten(b.bot.mission, 20)}`)
      if (b.bot.stelle) teile.push(`Stelle: ${daten(typeof b.bot.stelle === 'string' ? b.bot.stelle : JSON.stringify(b.bot.stelle), 140)}`)
      return { ok: false, detail: teile.join(', ') + ' (Daten)' }
    },
    c => fixText(c, 'Der Probe-Bot schafft das Spiel nicht.', `Prüfe die gemeldete Stelle: Ziel erreichbar, kein Hänger, faire Gegner und Hindernisse. Probespiel und Fahrer-Vertrag: docs/kit-api.md §12, Vorbild ${VORBILD}.`)),
  P('spielbar.ende', 'Spielbar', 'Ergebnis-Schirm am Ende', false, 2, 'statisch',
    shellPunkt('ergebnisSchirm', 'Ergebnis-Schirm'),
    c => fixText(c, 'Am Ende fehlt ein Ergebnis-Schirm.', `Nutze den Abschluss-Schirm der Kit-Shell (Kampagne, ${REZEPT}, docs/kit-api.md §12) wie in ${VORBILD}.`)),

  P('rahmen.menue', 'Rahmen', 'Start-Menü', false, 2, 'statisch',
    shellPunkt('menue', 'Start-Menü'),
    c => fixText(c, 'Es fehlt ein Start-Menü.', `Binde die Kit-Shell an (game.kampagne oder Start-Schirm, siehe docs/kit-api.md §12 und ${REZEPT}) wie in ${VORBILD}.`)),
  P('rahmen.pause', 'Rahmen', 'Pause-Menü', false, 1, 'statisch',
    shellPunkt('pause', 'Pause-Menü'),
    c => fixText(c, 'Es fehlt ein Pause-Menü (Esc).', `Die Kit-Shell bringt es mit (docs/kit-api.md §12, ${REZEPT}), Vorbild ${VORBILD}.`)),
  P('rahmen.speicher', 'Rahmen', 'Fortschritt/Bestwerte gespeichert', false, 1, 'statisch',
    shellPunkt('speicher', 'Spielstand'),
    c => fixText(c, 'Fortschritt und Bestwerte werden nicht gespeichert.', `Nutze createSpeicher und createFortschritt (src/kit/speicher.js, docs/kit-api.md §12, ${REZEPT}), localStorage nur in try/catch. Vorbild ${VORBILD}.`)),
  P('rahmen.musik', 'Rahmen', 'Musik', false, 1, 'statisch',
    shellPunkt('musik', 'Musik'),
    c => fixText(c, 'Es gibt keine Musik.', `Nutze createMusik (src/kit/musik.js, docs/kit-api.md §12, ${REZEPT}): Menü- und Einsatz-Musik, Start nur aus einem Klick. Vorbild ${VORBILD}.`)),
  P('rahmen.mobil', 'Rahmen', 'Handy-Steuerung', false, 1, 'statisch',
    b => { const v = ja(b.fakten?.touch); return v === null ? { ok: null } : { ok: v, detail: v ? undefined : 'keine Touch-Bedienung gefunden' } },
    c => fixText(c, 'Es fehlt die Handy-Steuerung.', `Ergänze Touch-Bedienung für Bewegen und Hauptaktion (touchLabels im Spec, docs/kit-api.md §2), Vorbild ${VORBILD}.`)),

  P('inhalt.umfang', 'Inhalt', 'Mindestens 3 Missionen/Level/Strecken', false, 2, 'statisch',
    b => {
      const u = b.fakten?.umfang
      if (!istObj(u) || !Number.isFinite(u.n)) return { ok: null }
      return { ok: u.n >= SCHWELLEN.umfangMin, detail: `${u.n} ${daten(u.art || 'Teile', 20)} (soll ≥ ${SCHWELLEN.umfangMin})` }
    },
    c => fixText(c, `Zu wenig Inhalt: mindestens ${SCHWELLEN.umfangMin} Missionen, Level oder Strecken.`, `Baue weitere nach ${REZEPT}, je Mission eine Datei wie in ${VORBILD}; Importe als '../${c.slug}/datei.js', nicht './datei.js'.`)),
  P('inhalt.abwechslung', 'Inhalt', 'Mindestens 2 Arten von Zielen', false, 1, 'statisch',
    b => {
      const z = b.fakten?.zielTypen
      if (!Array.isArray(z)) return { ok: null }
      const n = new Set(z).size
      return { ok: n >= SCHWELLEN.zielTypenMin, detail: `${n} Zielart${n === 1 ? '' : 'en'}${n ? ': ' + daten([...new Set(z)].join(', '), 80) : ''}` }
    },
    c => fixText(c, `Zu wenig Abwechslung: mindestens ${SCHWELLEN.zielTypenMin} Arten von Zielen.`, `Mische z. B. ausschalten, erreichen, halten, benutzen, begleiten (docs/kit-api.md §12, ${REZEPT}), Vorbild ${VORBILD}.`)),

  P('look.stile', 'Look', 'Art-Styles verfügbar', false, 1, 'statisch',
    b => { const n = b.fakten?.stile; return Number.isFinite(n) ? { ok: n >= SCHWELLEN.stileMin, detail: `${n} Stile (soll ≥ ${SCHWELLEN.stileMin})` } : { ok: null } },
    c => fixText(c, `Zu wenige Art-Styles nutzbar (mindestens ${SCHWELLEN.stileMin}).`, 'Baue so, dass die Kit-Stile greifen (docs/kit-api.md §8): keine fest gesetzten Materialien, die den Stil überschreiben.')),
  P('look.realistisch', 'Look', 'Realistisch: Himmel + Licht, Bild klar', false, 2, 'voll',
    b => {
      const f = istObj(b.fakten) ? b.fakten : {}
      const fehlt = [f.himmel === false && 'kein Himmel (world.sky)', f.licht === false && 'kein Licht (world.light)'].filter(Boolean)
      if (fehlt.length) return { ok: false, detail: fehlt.join(', ') }
      const bild = bildOk(b.pixel?.realistisch)
      if (!bild) return { ok: null }
      return bild.ok ? bild : { ok: false, detail: 'Bild Realistisch: ' + bild.detail }
    },
    c => fixText(c, 'Im Stil Realistisch fehlt Himmel oder Licht, oder das Bild ist unklar.', 'Setze world.sky (HDRI) und world.light mit Sonne (docs/kit-api.md §6) und Bibliotheks-Böden; das Bild muss klar und nicht zu dunkel sein.')),
  P('look.retro', 'Look', 'Retro-Look: Bild klar, nicht leer', false, 1, 'voll',
    b => { const bild = bildOk(b.pixel?.retro); return !bild ? { ok: null } : bild.ok ? bild : { ok: false, detail: 'Bild Retro: ' + bild.detail } },
    c => fixText(c, 'Im Retro-Look ist das Bild leer oder unklar.', "Prüfe das Spiel im Stil 'retro' (src/kit/styles.js, docs/kit-api.md §8): Welt zu dunkel, zu wenig Kontrast oder Teile, die der Stil nicht zeichnet.")),

  P('technik.regler', 'Technik', '6–12 Regler in 2–4 Gruppen (Ausnahmen foot/huepf)', false, 1, 'statisch',
    (b, meta) => {
      const t = b.fakten?.tune
      if (!istObj(t) || !Number.isFinite(t.n) || !Number.isFinite(t.gruppen)) return { ok: null }
      const lz = meta?.laufzeit || b.start?.laufzeit
      const R = SCHWELLEN.regler[lz] || SCHWELLEN.regler.standard
      const ok = t.n >= R.min && t.n <= R.max && t.gruppen >= R.gruppenMin && t.gruppen <= R.gruppenMax
      return { ok, detail: `${t.n} Regler in ${t.gruppen} Gruppen${ok ? '' : ` (soll ${R.min}–${R.max} in ${R.gruppenMin}–${R.gruppenMax})`}` }
    },
    c => fixText(c, 'Die Regler passen nicht.', '6–12 Regler in 2–4 Gruppen (Ego-Shooter bis 19 in 5, Hüpfspiel 13 in 4), Format docs/kit-api.md §5. Jeder Regler muss spürbar wirken.')),
  P('technik.leistung', 'Technik', 'Schrittzeit p95 < 8 ms, Zeichenaufrufe im Rahmen', false, 1, 'voll',
    b => {
      const p95 = b.bot?.schrittMs?.p95, calls = b.zeichnen?.calls
      const hatP = Number.isFinite(p95), hatC = Number.isFinite(calls)
      if (!hatP && !hatC) return { ok: null }
      const teile = [], okP = !hatP || p95 < SCHWELLEN.schrittP95Max, okC = !hatC || calls <= SCHWELLEN.zeichenaufrufeMax
      if (hatP) teile.push(`p95 ${zahl(p95)} ms${okP ? '' : ` (soll < ${SCHWELLEN.schrittP95Max})`}`)
      if (hatC) teile.push(`${calls} Zeichenaufrufe${okC ? '' : ` (soll ≤ ${SCHWELLEN.zeichenaufrufeMax})`}`)
      return { ok: okP && okC, detail: teile.join(', ') }
    },
    c => fixText(c, 'Das Spiel ist zu langsam.', `Ziel: Schrittzeit p95 unter ${SCHWELLEN.schrittP95Max} ms, höchstens ${SCHWELLEN.zeichenaufrufeMax} Zeichenaufrufe. Geometrie zusammenfassen oder instanzieren, Arbeit pro Schritt sparen (docs/kit-api.md §12, Leistung).`)),
]
// Unity-Spiele: eigene Punkte, Werte aus dem Prüflauf des gebauten Spiels (tools/unity/editor.mjs)
const U = { fpsMin: 50, bilderMin: 5 }
const unityDa = b => (istObj(b.unity) ? b.unity : null)
export const UNITY_PUNKTE = [
  P('laeuft.unity-start', 'Läuft', 'Baut und startet ohne Fehler', true, 3, 'kurz',
    b => {
      if (!istObj(b.start) || typeof b.start.ok !== 'boolean') return { ok: null }
      return b.start.ok ? { ok: true, detail: Number.isFinite(b.start.ladeSek) ? `geladen in ${zahl(b.start.ladeSek, 0)} s` : undefined } : { ok: false, detail: `${daten(b.start.fehler || 'unbekannt')} (Daten)` }
    },
    c => fixText(c, 'Das Unity-Spiel baut oder startet nicht.', 'Behebe die Ursache in der genannten Datei und prüfe mit „node tools/unity/hub.mjs kompilieren“.')),
  P('laeuft.unity-fehlerfrei', 'Läuft', 'Keine Fehler beim Spielen', true, 3, 'kurz',
    b => {
      if (!b.start?.ok || !Array.isArray(b.spielFehler)) return { ok: null }
      return b.spielFehler.length ? { ok: false, detail: `${b.spielFehler.length} Fehler: ${daten(b.spielFehler[0]?.msg ?? b.spielFehler[0])} (Daten)` } : { ok: true }
    },
    c => fixText(c, 'Beim Spielen treten Fehler auf.', 'Behebe die Ursache der Meldung, nicht nur das Symptom.')),
  P('laeuft.unity-bild', 'Läuft', 'Bild ist nicht leer, schwarz oder weiß', true, 3, 'kurz',
    b => bildOk(b.pixel?.spiel) || { ok: null },
    c => fixText(c, 'Das Spielbild ist leer, schwarz oder weiß.', 'Prüfe Kamera, Sonne, Belichtung und Szene (docs/unity-api.md).')),
  P('spielbar.unity-ziel', 'Spielbar', 'Ziel und Tasten erklärt', false, 2, 'kurz',
    b => {
      const u = unityDa(b); if (!u) return { ok: null }
      const ok = u.pitchLen >= SCHWELLEN.pitchMin && u.tasten >= SCHWELLEN.keysMin
      return { ok, detail: ok ? undefined : `pitch ${u.pitchLen} Zeichen (soll ≥ ${SCHWELLEN.pitchMin}), ${u.tasten} Tasten (soll ≥ ${SCHWELLEN.keysMin})` }
    },
    c => fixText(c, 'Ziel und Tasten sind nicht erklärt.', `Ergänze in spiel.json pitch (ein Satz mit dem Ziel) und tasten (mindestens ${SCHWELLEN.keysMin}).`)),
  P('look.unity-bilder', 'Look', 'Genug Blickpunkte für die Bilder-Prüfung', false, 1, 'kurz',
    b => { if (!unityDa(b) || !Array.isArray(b.bilder)) return { ok: null }; const n = b.bilder.length; return { ok: n >= U.bilderMin, detail: `${n} Bilder${n >= U.bilderMin ? '' : ` (soll ≥ ${U.bilderMin})`}` } },
    c => fixText(c, 'Zu wenige Blickpunkte.', 'Setz im Bauplan mindestens drei FotoPunkt an die wichtigsten Stellen.')),
  P('technik.unity-bildrate', 'Technik', `Mindestens ${U.fpsMin} Bilder pro Sekunde`, false, 2, 'kurz',
    b => { const f = unityDa(b)?.fps; return Number.isFinite(f) ? { ok: f >= U.fpsMin, detail: `${zahl(f, 0)} Bilder/s${f >= U.fpsMin ? '' : ` (soll ≥ ${U.fpsMin})`}` } : { ok: null } },
    c => fixText(c, 'Das Spiel ist zu langsam.', 'Senke zuerst Gras-Dichte, Lampen mit Schatten und Dreiecke, erst danach Effekte.')),
  P('technik.unity-regler', 'Technik', '6–12 Regler in 2–4 Gruppen', false, 1, 'kurz',
    b => { const u = unityDa(b); if (!u) return { ok: null }; const r = SCHWELLEN.regler.standard, ok = u.regler >= r.min && u.regler <= r.max && u.gruppen >= r.gruppenMin && u.gruppen <= r.gruppenMax; return { ok, detail: `${u.regler} Regler in ${u.gruppen} Gruppen` } },
    c => fixText(c, 'Die Regler passen nicht.', '6–12 Regler in 2–4 Gruppen in werte.json, jeder über HubWerte gelesen und spürbar.')),
]
export const ALLE_PUNKTE = [...PUNKTE, ...UNITY_PUNKTE]
const BY_ID = new Map(ALLE_PUNKTE.map(p => [p.id, p]))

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
const ctxVon = (cl, detail) => ({ titel: cl.titel, slug: cl.slug, laufzeit: cl.laufzeit, detail })

function punktAus(def, ergebnis, cl) {
  const ok = ergebnis?.ok === true ? true : ergebnis?.ok === false ? false : null
  const detail = kurzDetail(ergebnis?.detail)
  return {
    id: def.id, gruppe: def.gruppe, text: def.text, ok, pflicht: def.pflicht, gewicht: def.gewicht, tiefe: def.tiefe,
    detail, alt: false, fix: def.fix(ctxVon(cl, detail)),
  }
}

// bericht: Format PLAN §2.8 (auch { verfuegbar:false } oder null). meta: { slug, titel, lauf, laufzeit }.
export function bewerte(bericht, { slug, titel, lauf, laufzeit } = {}) {
  const b = istObj(bericht) ? bericht : { verfuegbar: false }
  const ohneBrowser = b.verfuegbar === false
  const cl = {
    version: 1,
    slug: String(slug || b.slug || ''),
    titel: daten(titel || b.start?.titel || slug || b.slug || 'Spiel', TITEL_MAX),
    stand: new Date().toISOString(),
    lauf: lauf ?? null,
    tiefe: ohneBrowser ? 'statisch' : (b.tiefe === 'voll' ? 'voll' : 'kurz'),
    laufzeit: laufzeit || b.start?.laufzeit || null,
    verfuegbar: !ohneBrowser,
    score: 0, fertig: false, pflichtOffen: 0, pflichtUngemessen: 0,
    punkte: [],
  }
  for (const def of cl.laufzeit === 'unity' ? UNITY_PUNKTE : PUNKTE) {
    let erg = { ok: null }
    if (!(ohneBrowser && def.tiefe !== 'statisch')) {
      try { erg = def.pruefe(b, { laufzeit: cl.laufzeit }) || { ok: null } } catch { erg = { ok: null } }
    }
    cl.punkte.push(punktAus(def, erg, cl))
  }
  return rechne(cl)
}

// Punkte, die neu nicht messbar sind (z. B. kurze Prüfung ohne Bot) und in alt gemessen wurden (Tiefe voll), übernehmen (alt:true).
export function zusammenfuehren(alt, neu) {
  if (!istObj(neu)) return neu
  const cl = { ...neu, punkte: neu.punkte.map(p => ({ ...p })) }
  if (!istObj(alt) || !Array.isArray(alt.punkte) || (alt.slug && neu.slug && alt.slug !== neu.slug)) return rechne(cl)
  const vorher = new Map(alt.punkte.map(p => [p.id, p]))
  cl.punkte = cl.punkte.map(p => {
    const a = vorher.get(p.id), def = BY_ID.get(p.id)
    if (p.ok !== null || !a || a.ok === null || a.ok === undefined || def?.tiefe !== 'voll') return p
    const detail = kurzDetail(a.detail)
    return { ...p, ok: a.ok === true, detail, alt: true, fix: def.fix(ctxVon(cl, detail)) }
  })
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
  const ctx = { titel: daten(cl.titel || cl.slug || 'Spiel', TITEL_MAX), slug: cl.slug || '', laufzeit: cl.laufzeit, detail: p?.detail || '' }
  const f = def.fix(ctx)
  return { typ: f.typ, text: f.text, pfad: id.startsWith('laeuft.') ? 'schnell' : 'gruendlich' }
}

// a = vorher, b = nachher. besser: false → true, schlechter: true → false (nicht messbar zählt nicht).
export function vergleiche(a, b) {
  const okVon = cl => new Map((Array.isArray(cl?.punkte) ? cl.punkte : []).map(p => [p.id, p.ok]))
  const A = okVon(a), B = okVon(b), besser = [], schlechter = []
  for (const { id } of ALLE_PUNKTE) {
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
    (cl.verfuegbar === false ? ' Ohne Browser-Prüfung, nur statische Punkte.' : '')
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
