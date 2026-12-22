// Selbsttest Fertig-Checkliste (ohne Browser): Punkte, Score/fertig je Fixture, nicht messbare Punkte,
// Zusammenführen kurzer + voller Prüfung, Reihenfolge der offenen Punkte, Fix-Aufträge, Vergleich, Kurztext.
import { readFileSync } from 'node:fs'
import { PUNKTE, FERTIG_SCORE, bewerte, zusammenfuehren, offenePunkte, fixAuftrag, vergleiche, kurzText } from '../tools/checkliste.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const lade = name => JSON.parse(readFileSync(new URL(`./fixtures/pruefung/${name}.json`, import.meta.url), 'utf8'))
const kopie = o => JSON.parse(JSON.stringify(o))
const punkt = (cl, id) => cl.punkte.find(p => p.id === id)

// ---------- Punkte-Liste ----------
const ids = PUNKTE.map(p => p.id)
check(PUNKTE.length === 19, `19 Punkte (${PUNKTE.length})`)
check(new Set(ids).size === ids.length, 'Alle ids eindeutig')
check(PUNKTE.every(p => p.gewicht > 0) && PUNKTE.reduce((s, p) => s + p.gewicht, 0) === 34, 'Gewichte > 0, Summe 34')
check(PUNKTE.filter(p => p.pflicht).map(p => p.id).join() === 'laeuft.startet,laeuft.fehlerfrei,laeuft.bild,laeuft.steuerung', 'Pflicht sind genau die vier Läuft-Punkte')
const GRUPPEN = ['Läuft', 'Spielbar', 'Rahmen', 'Inhalt', 'Look', 'Technik']
check(PUNKTE.every(p => GRUPPEN.includes(p.gruppe) && ['statisch', 'kurz', 'voll'].includes(p.tiefe) && typeof p.pruefe === 'function' && typeof p.fix === 'function'), 'Gruppe, Tiefe, pruefe und fix je Punkt')
check(punkt({ punkte: PUNKTE }, 'look.retro')?.gewicht === 1 && punkt({ punkte: PUNKTE }, 'look.retro')?.tiefe === 'voll', 'look.retro: Gewicht 1, Tiefe voll')
check(FERTIG_SCORE === 90, 'FERTIG_SCORE = 90')

// ---------- Fixtures ----------
const gruen = bewerte(lade('gruen'), { slug: 'haeuserkampf', titel: 'Häuserkampf', lauf: 'r-test' })
check(gruen.score === 100 && gruen.fertig === true && gruen.pflichtOffen === 0, `Grün: 100 %, fertig (${gruen.score}, ${gruen.fertig})`)
check(gruen.punkte.every(p => p.ok === true && p.alt === false), 'Grün: alle Punkte ok, nichts übernommen')
check(gruen.version === 1 && gruen.slug === 'haeuserkampf' && gruen.titel === 'Häuserkampf' && gruen.lauf === 'r-test' && gruen.tiefe === 'voll' && !Number.isNaN(Date.parse(gruen.stand)), 'Grün: Kopf-Felder gesetzt')
check(offenePunkte(gruen).length === 0 && /fertig/.test(kurzText(gruen)), 'Grün: keine offenen Punkte')

const rotB = lade('rot'), rot = bewerte(rotB, { slug: 'nachtflut' })
check(rot.fertig === false && rot.pflichtOffen === 2, `Rot: nicht fertig, 2 Pflichtpunkte offen (${rot.pflichtOffen})`)
check(punkt(rot, 'laeuft.fehlerfrei').ok === false && punkt(rot, 'laeuft.bild').ok === false && punkt(rot, 'rahmen.menue').ok === false, 'Rot: Seitenfehler, schwarzes Bild, kein Menü erkannt')
check(punkt(rot, 'laeuft.bild').detail.includes('sd 1,3 (soll > 8)'), `Rot: Messwert knapp im Detail („${punkt(rot, 'laeuft.bild').detail}“)`)
check(punkt(rot, 'laeuft.fehlerfrei').detail.endsWith('(Daten)'), 'Rot: Fehlertext als (Daten) markiert')
check(rot.titel === 'Nachtflut', 'Titel kommt aus dem Bericht, wenn meta keinen nennt')
// Score von Hand: messbar sind alle außer durchspielbar(3), realistisch(2), retro(1), leistung(1) = 27; ok: startet 3, steuerung 3, ziel 2, mobil 1, stile 1, regler 1 = 11
check(rot.score === Math.round(11 / 27 * 100), `Rot: null-Punkte zählen nicht (${rot.score} = 11/27)`)
check(['spielbar.durchspielbar', 'look.realistisch', 'look.retro', 'technik.leistung'].every(id => punkt(rot, id).ok === null), 'Rot (kurz): Voll-Punkte sind null')

const ohneBot = bewerte(lade('ohne-bot'), { slug: 'schrott-derby', titel: 'Schrott-Derby' })
check(punkt(ohneBot, 'spielbar.durchspielbar').ok === null && punkt(ohneBot, 'inhalt.umfang').ok === false, 'Ohne Bot: durchspielbar null, Umfang 1 zu wenig')
check(ohneBot.score === Math.round(27 / 31 * 100) && ohneBot.fertig === false && ohneBot.pflichtOffen === 0, `Ohne Bot: Score ${ohneBot.score} (27/31), nicht fertig`)

// Ohne Browser: nur statische Punkte, Pflicht nicht gemessen → nie fertig
const statisch = bewerte({ version: 1, verfuegbar: false, grund: 'kein Treiber', fakten: lade('gruen').fakten }, { slug: 'haeuserkampf', titel: 'Häuserkampf', laufzeit: 'foot' })
check(statisch.punkte.filter(p => p.ok !== null).every(p => PUNKTE.find(d => d.id === p.id).tiefe === 'statisch'), 'verfuegbar:false: nur statische Punkte gemessen')
check(statisch.score === 100 && statisch.fertig === false && statisch.pflichtUngemessen === 4 && statisch.tiefe === 'statisch' && statisch.verfuegbar === false, 'verfuegbar:false: 100 % der statischen Punkte, aber nicht fertig')
const leer = bewerte(null, { slug: 'x' })
check(leer.punkte.every(p => p.ok === null) && leer.score === 0 && leer.fertig === false, 'Kein Bericht: alles null, Score 0')
check(bewerte({ version: 1, verfuegbar: true, tiefe: 'voll', start: 'kaputt', pixel: 5, fakten: { tune: 'x', shell: [] } }, { slug: 'x' }).punkte.length === 19, 'Kaputter Bericht wirft nicht')

// Fertig nur mit Score ≥ 90: ein grüner Bericht ohne Menü, Pause, Musik, Speicher (5/34 fehlen → 85 %)
const fastB = lade('gruen'); Object.assign(fastB.fakten.shell, { menue: false, pause: false, musik: false, speicher: false })
const fast = bewerte(fastB, { slug: 'haeuserkampf' })
check(fast.score === 85 && fast.pflichtOffen === 0 && fast.fertig === false, `Score unter 90 → nicht fertig, auch ohne offene Pflicht (${fast.score})`)

// Regler-Ausnahmen
const regler = (n, gruppen, laufzeit) => { const b = lade('gruen'); b.fakten.tune = { n, gruppen }; return punkt(bewerte(b, { slug: 's', laufzeit }), 'technik.regler').ok }
check(regler(19, 5, 'foot') === true && regler(20, 5, 'foot') === false && regler(13, 4, 'huepf') === true && regler(13, 4, 'car') === false && regler(12, 4, 'car') === true && regler(5, 2, 'car') === false && regler(8, 1, 'car') === false,
  'Regler: 6–12 in 2–4, foot bis 19 in 5, huepf 13 in 4')

// ---------- Lange Texte aus dem Spiel ----------
const langB = lade('rot'); langB.seitenFehler = ['Error: ' + 'x'.repeat(5000) + '\u0007`danach`']
langB.start = { ok: false, fehler: '`rm -rf`\n' + 'y'.repeat(5000), titel: 'Nachtflut' }
langB.steuerung = [{ text: 'z'.repeat(5000), ok: false, required: true }]
const lang = bewerte(langB, { slug: 'nachtflut' })
check(lang.punkte.every(p => p.detail.length <= 220), `5000-Zeichen-Texte: jedes Detail ≤ 220 (${Math.max(...lang.punkte.map(p => p.detail.length))})`)
check(['laeuft.startet', 'laeuft.fehlerfrei', 'laeuft.steuerung'].every(id => punkt(lang, id).detail.endsWith('(Daten)')), 'Gekürzte Fehlertexte behalten die Markierung (Daten)')
check(lang.punkte.every(p => !/[`\u0000-\u001f]/.test(p.detail) && !/[`\u0000-\u001f]/.test(p.fix.text)), 'Keine Backticks oder Steuerzeichen in Detail und Fix-Text')

// ---------- zusammenfuehren ----------
const kurzB = kopie(lade('gruen')); kurzB.tiefe = 'kurz'; delete kurzB.bot; delete kurzB.zeichnen; delete kurzB.pixel.realistisch; delete kurzB.pixel.retro
const kurz = bewerte(kurzB, { slug: 'haeuserkampf' })
check(punkt(kurz, 'spielbar.durchspielbar').ok === null && punkt(kurz, 'look.retro').ok === null, 'Kurze Prüfung misst Bot und Stil-Bilder nicht')
const botRotB = lade('gruen'); botRotB.bot = { ...botRotB.bot, ok: false, grund: 'haenger', stelle: 'Treppe im Haus 3' }
const voll = bewerte(botRotB, { slug: 'haeuserkampf' })
const zus = zusammenfuehren(voll, kurz)
const zb = punkt(zus, 'spielbar.durchspielbar')
check(zb.ok === false && zb.alt === true && /haenger/.test(zb.detail), `Bot-Punkt aus voller Prüfung übernommen, alt:true („${zb.detail}“)`)
check(punkt(zus, 'look.retro').alt === true && punkt(zus, 'look.retro').ok === true && punkt(zus, 'laeuft.bild').alt === false, 'Nur nicht gemessene Voll-Punkte werden übernommen')
check(zus.score === Math.round(31 / 34 * 100) && kurz.score === 100, `Score neu gerechnet (${zus.score}, kurz allein ${kurz.score})`)
check(punkt(zusammenfuehren(gruen, rot), 'laeuft.fehlerfrei').ok === false && punkt(zusammenfuehren(gruen, rot), 'laeuft.fehlerfrei').alt === false, 'Neue Messung gewinnt immer')
const fremd = zusammenfuehren({ ...voll, slug: 'anderes' }, kurz)
check(punkt(fremd, 'spielbar.durchspielbar').ok === null, 'Checkliste eines anderen Spiels wird nicht übernommen')
check(zusammenfuehren(null, kurz).score === kurz.score && punkt(kurz, 'spielbar.durchspielbar').alt === false, 'Ohne alte Checkliste: unverändert, neu bleibt unberührt')
const kette = zusammenfuehren(zus, bewerte(kurzB, { slug: 'haeuserkampf' }))
check(punkt(kette, 'spielbar.durchspielbar').alt === true && punkt(kette, 'spielbar.durchspielbar').ok === false, 'Übernommener Wert bleibt über mehrere kurze Prüfungen')

// ---------- offenePunkte ----------
const offen = offenePunkte(rot)
check(offen.length === 6 && offen[0].id === 'laeuft.fehlerfrei' && offen[1].id === 'laeuft.bild', `Pflicht zuerst (${offen.map(o => o.id).join(', ')})`)
const gew = offen.slice(2).map(o => PUNKTE.find(p => p.id === o.id).gewicht)
check(gew.every((g, i) => i === 0 || gew[i - 1] >= g) && gew[0] === 2, 'Danach nach Gewicht')
check(offenePunkte(rot, 2).length === 2 && offenePunkte(rot, 99).length === rot.punkte.filter(p => p.ok === false).length, 'Anzahl begrenzt')
check(offen.every(o => o.id && o.text && typeof o.detail === 'string' && o.fix?.text), 'Offene Punkte mit id, text, detail, fix')

// ---------- fixAuftrag ----------
for (const cl of [rot, gruen, lang, statisch]) {
  for (const id of ids) {
    const f = fixAuftrag(cl, id)
    const ok = f && f.text.length <= 600 && f.text.includes(cl.titel) && f.text.startsWith('Fertig-Checkliste ') && /Nur dieses Spiel ändern\.$/.test(f.text)
      && f.pfad === (id.startsWith('laeuft.') ? 'schnell' : 'gruendlich')
    if (!ok) check(false, `fixAuftrag ${cl.slug}/${id}: ${JSON.stringify(f)}`)
  }
}
check(true, 'fixAuftrag: jeder Punkt ≤ 600 Zeichen, nennt Titel, richtiger Weg (4 Checklisten × 19 Punkte)')
const typen = Object.fromEntries(ids.map(id => [id, fixAuftrag(rot, id).typ]))
check(ids.every(id => typen[id] === ({ laeuft: 'fehler', inhalt: 'level', look: 'look' }[id.split('.')[0]] || 'sonst')), 'Typ: laeuft→fehler, inhalt→level, look→look, sonst→sonst')
const menue = fixAuftrag(rot, 'rahmen.menue').text
check(/Start-Menü/.test(menue) && /kit-api\.md §12/.test(menue) && /games\/haeuserkampf/.test(menue) && /docs\/rezepte\/kampagne\.md/.test(menue), 'rahmen.menue nennt Kit-Shell, kit-api §12, Rezept und Vorbild')
check(fixAuftrag(rot, 'inhalt.umfang').text.includes("'../nachtflut/"), 'inhalt.umfang: Importe relativ zum Spielordner (Studio-Kopien)')
check(fixAuftrag(rot, 'gibt.es.nicht') === null && fixAuftrag(null, 'rahmen.menue') === null, 'Unbekannter Punkt / keine Checkliste → null')
check(fixAuftrag(lang, 'laeuft.fehlerfrei').text.includes('(Daten)'), 'Fix-Text markiert Spieldaten')

// ---------- vergleiche ----------
const v = vergleiche(rot, gruen)
check(v.besser.includes('laeuft.fehlerfrei') && v.besser.includes('rahmen.menue') && v.schlechter.length === 0 && v.delta === gruen.score - rot.score, `vergleiche: besser erkannt (+${v.delta})`)
const w = vergleiche(gruen, rot)
check(w.schlechter.includes('laeuft.bild') && w.besser.length === 0 && w.delta < 0 && !w.schlechter.includes('look.retro'), 'vergleiche: schlechter erkannt, null zählt nicht')
check(vergleiche(null, gruen).delta === 100 && vergleiche(gruen, gruen).besser.length === 0, 'vergleiche ohne Vorher')

// ---------- kurzText ----------
const kt = kurzText(lang)
check(kt.length <= 1200 && kt.startsWith('Fertig-Checkliste Nachtflut:') && /\[Pflicht\]/.test(kt), `kurzText ≤ 1200 Zeichen (${kt.length}), Pflicht markiert`)
check(kurzText(statisch).includes('Ohne Browser-Prüfung') && kurzText(null) === '', 'kurzText ohne Browser / ohne Checkliste')

console.log(fail ? `\n${fail} FEHLER` : '\nCheckliste: alles grün')
process.exit(fail ? 1 : 0)
