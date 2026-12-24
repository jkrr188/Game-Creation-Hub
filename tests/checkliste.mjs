// Selbsttest Fertig-Checkliste (ohne Browser): Punkte, Score/fertig je Fixture, nicht messbare Punkte,
// Reihenfolge der offenen Punkte, Fix-Aufträge, Vergleich, Kurztext.
import { readFileSync } from 'node:fs'
import { PUNKTE, FERTIG_SCORE, bewerte, offenePunkte, fixAuftrag, vergleiche, kurzText } from '../tools/checkliste.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const lade = name => JSON.parse(readFileSync(new URL(`./fixtures/pruefung/${name}.json`, import.meta.url), 'utf8'))
const punkt = (cl, id) => cl.punkte.find(p => p.id === id)

// ---------- Punkte-Liste ----------
const ids = PUNKTE.map(p => p.id)
check(PUNKTE.length === 7, `7 Punkte (${PUNKTE.length})`)
check(new Set(ids).size === ids.length, 'Alle ids eindeutig')
check(PUNKTE.every(p => p.gewicht > 0) && PUNKTE.reduce((s, p) => s + p.gewicht, 0) === 15, 'Gewichte > 0, Summe 15')
check(PUNKTE.filter(p => p.pflicht).map(p => p.id).join() === 'laeuft.unity-start,laeuft.unity-fehlerfrei,laeuft.unity-bild', 'Pflicht sind genau die drei Läuft-Punkte')
check(PUNKTE.every(p => ['Läuft', 'Spielbar', 'Rahmen', 'Inhalt', 'Look', 'Technik'].includes(p.gruppe) && typeof p.pruefe === 'function' && typeof p.fix === 'function'), 'Gruppe, pruefe und fix je Punkt')
check(FERTIG_SCORE === 90, 'FERTIG_SCORE = 90')

// ---------- Fixtures ----------
const gruen = bewerte(lade('gruen'), { slug: 'unity-motocross', titel: 'Motocross', lauf: 'r-test' })
check(gruen.score === 100 && gruen.fertig === true && gruen.pflichtOffen === 0 && gruen.punkte.every(p => p.ok === true), `Grün: 100 %, fertig (${gruen.score}, ${gruen.fertig})`)
check(gruen.version === 1 && gruen.slug === 'unity-motocross' && gruen.titel === 'Motocross' && gruen.lauf === 'r-test' && gruen.tiefe === 'voll' && !Number.isNaN(Date.parse(gruen.stand)), 'Grün: Kopf-Felder gesetzt')
check(offenePunkte(gruen).length === 0 && /fertig/.test(kurzText(gruen)), 'Grün: keine offenen Punkte')

const rot = bewerte(lade('rot'), { slug: 'unity-nachtflut' })
check(rot.fertig === false && rot.pflichtOffen === 2 && rot.score === Math.round(9 / 15 * 100), `Rot: nicht fertig, 2 Pflichtpunkte offen (${rot.pflichtOffen}, ${rot.score} %)`)
check(punkt(rot, 'laeuft.unity-bild').detail.includes('sd 1,3 (soll > 8)'), `Rot: Messwert knapp im Detail („${punkt(rot, 'laeuft.unity-bild').detail}“)`)
check(punkt(rot, 'laeuft.unity-fehlerfrei').ok === false && punkt(rot, 'laeuft.unity-fehlerfrei').detail.endsWith('(Daten)'), 'Rot: Fehlertext als (Daten) markiert')
check(rot.titel === 'Nachtflut', 'Titel kommt aus dem Bericht, wenn meta keinen nennt')

// Fertig nur mit Score ≥ 90: Pflicht grün, aber Tasten und Regler fehlen
const fast = bewerte(lade('fast'), { slug: 'unity-schrott-derby' })
check(fast.score === 80 && fast.pflichtOffen === 0 && fast.fertig === false && punkt(fast, 'spielbar.unity-ziel').ok === false && punkt(fast, 'technik.unity-regler').ok === false, `Score unter 90 → nicht fertig, auch ohne offene Pflicht (${fast.score})`)

// Baut nicht: nur der Start ist gemessen, der Rest zählt nicht
const kaputt = bewerte({ version: 1, verfuegbar: true, tiefe: 'kurz', start: { ok: false, fehler: 'Assets/x.cs:3: CS1002' } }, { slug: 'unity-x' })
check(kaputt.score === 0 && kaputt.pflichtOffen === 1 && kaputt.pflichtUngemessen === 2 && punkt(kaputt, 'technik.unity-bildrate').ok === null, 'Baut nicht: ein Pflichtpunkt offen, der Rest ungemessen')

// Prüfung ging nicht: nichts gemessen → nie fertig
const ungeprueft = bewerte({ version: 1, verfuegbar: false, grund: 'Kein Bildschirm da' }, { slug: 'unity-x', titel: 'X' })
for (const c of [ungeprueft, bewerte(null, { slug: 'unity-x' })]) check(c.punkte.every(p => p.ok === null) && c.score === 0 && c.fertig === false && c.verfuegbar === false && c.pflichtUngemessen === 3, 'Ungeprüft: alles null, Score 0, nicht fertig')
check(bewerte({ version: 1, verfuegbar: true, tiefe: 'voll', start: 'kaputt', pixel: 5, unity: [], spielFehler: 'x' }, { slug: 'x' }).punkte.length === 7, 'Kaputter Bericht wirft nicht')

// Grenzen
const mit = (o, id) => { const b = lade('gruen'); Object.assign(b.unity, o); return punkt(bewerte(b, { slug: 's' }), id).ok }
check(mit({ regler: 12, gruppen: 4 }, 'technik.unity-regler') && !mit({ regler: 13 }, 'technik.unity-regler') && !mit({ regler: 5 }, 'technik.unity-regler') && !mit({ gruppen: 1 }, 'technik.unity-regler') && !mit({ gruppen: 5 }, 'technik.unity-regler'), 'Regler: 6–12 in 2–4 Gruppen')
check(mit({ fps: 50 }, 'technik.unity-bildrate') === true && mit({ fps: 49 }, 'technik.unity-bildrate') === false && mit({ fps: null }, 'technik.unity-bildrate') === null, 'Bildrate ab 50, ohne Messung null')

// ---------- Lange Texte aus dem Spiel ----------
const langB = lade('rot'); langB.spielFehler = ['Error: ' + 'x'.repeat(5000) + '\u0007`danach`']
langB.start = { ok: true, titel: 'Nachtflut' }
const startB = { version: 1, verfuegbar: true, start: { ok: false, fehler: '`rm -rf`\n' + 'y'.repeat(5000), titel: 'Nachtflut' } }
const lang = bewerte(langB, { slug: 'unity-nachtflut' }), langStart = bewerte(startB, { slug: 'unity-nachtflut' })
check([...lang.punkte, ...langStart.punkte].every(p => p.detail.length <= 220), `5000-Zeichen-Texte: jedes Detail ≤ 220 (${Math.max(...lang.punkte.map(p => p.detail.length))})`)
check(punkt(lang, 'laeuft.unity-fehlerfrei').detail.endsWith('(Daten)') && punkt(langStart, 'laeuft.unity-start').detail.endsWith('(Daten)'), 'Gekürzte Fehlertexte behalten die Markierung (Daten)')
check([...lang.punkte, ...langStart.punkte].every(p => !/[`\u0000-\u001f]/.test(p.detail) && !/[`\u0000-\u001f]/.test(p.fix.text)), 'Keine Backticks oder Steuerzeichen in Detail und Fix-Text')

// ---------- offenePunkte ----------
const viele = bewerte({ ...lade('fast'), spielFehler: ['x'] }, { slug: 's' }), offen = offenePunkte(viele)
check(offen.map(o => o.id).join() === 'laeuft.unity-fehlerfrei,spielbar.unity-ziel,technik.unity-regler', `Pflicht zuerst, dann nach Gewicht (${offen.map(o => o.id).join(', ')})`)
check(offenePunkte(viele, 2).length === 2 && offenePunkte(viele, 99).length === 3, 'Anzahl begrenzt')
check(offen.every(o => o.id && o.text && typeof o.detail === 'string' && o.fix?.text), 'Offene Punkte mit id, text, detail, fix')

// ---------- fixAuftrag ----------
for (const cl of [rot, gruen, lang, langStart, ungeprueft]) {
  for (const id of ids) {
    const f = fixAuftrag(cl, id)
    const ok = f && f.text.length <= 600 && f.text.includes(cl.titel) && f.text.startsWith('Fertig-Checkliste ') && /Nur dieses Spiel ändern\.$/.test(f.text)
      && f.pfad === (id.startsWith('laeuft.') ? 'schnell' : 'gruendlich')
    if (!ok) check(false, `fixAuftrag ${cl.slug}/${id}: ${JSON.stringify(f)}`)
  }
}
check(true, 'fixAuftrag: jeder Punkt ≤ 600 Zeichen, nennt Titel, richtiger Weg (5 Checklisten × 7 Punkte)')
const typen = Object.fromEntries(ids.map(id => [id, fixAuftrag(rot, id).typ]))
check(ids.every(id => typen[id] === ({ laeuft: 'fehler', look: 'look' }[id.split('.')[0]] || 'sonst')), 'Typ: laeuft→fehler, look→look, sonst→sonst')
check(/spiel\.json/.test(fixAuftrag(fast, 'spielbar.unity-ziel').text) && /werte\.json/.test(fixAuftrag(fast, 'technik.unity-regler').text) && ids.every(id => !/kit-api|games\/|game\.js/.test(fixAuftrag(rot, id).text)), 'Fix-Texte nennen die Unity-Dateien')
check(fixAuftrag(rot, 'gibt.es.nicht') === null && fixAuftrag(null, 'laeuft.unity-bild') === null, 'Unbekannter Punkt / keine Checkliste → null')
check(fixAuftrag(lang, 'laeuft.unity-fehlerfrei').text.includes('(Daten)'), 'Fix-Text markiert Spieldaten')

// ---------- vergleiche ----------
const v = vergleiche(rot, gruen)
check(v.besser.join() === 'laeuft.unity-fehlerfrei,laeuft.unity-bild' && v.schlechter.length === 0 && v.delta === gruen.score - rot.score, `vergleiche: besser erkannt (+${v.delta})`)
const w = vergleiche(gruen, rot)
check(w.schlechter.includes('laeuft.unity-bild') && w.besser.length === 0 && w.delta < 0 && vergleiche(gruen, ungeprueft).schlechter.length === 0, 'vergleiche: schlechter erkannt, null zählt nicht')
check(vergleiche(null, gruen).delta === 100 && vergleiche(gruen, gruen).besser.length === 0, 'vergleiche ohne Vorher')

// ---------- kurzText ----------
const kt = kurzText(lang)
check(kt.length <= 1200 && kt.startsWith('Fertig-Checkliste Nachtflut:') && /\[Pflicht\]/.test(kt), `kurzText ≤ 1200 Zeichen (${kt.length}), Pflicht markiert`)
check(kurzText(ungeprueft).includes('Die Prüfung ging nicht') && kurzText(null) === '', 'kurzText ungeprüft / ohne Checkliste')

console.log(fail ? `\n${fail} FEHLER` : '\nCheckliste: alles grün')
process.exit(fail ? 1 : 0)
