// Selbsttest Messlatte: Läufer gegen den echten Dienst mit Ersatz-Claude (2 kurze Aufträge, einer über das Studio),
// Ergebnis-Form, Diff, Bewerten mit Ersatz-Prüfung, Aufräumen, Vergleich. Keine Zweige (--ohne-zweig), eigener Ordner je Prozess.
import { spawnSync, execFileSync } from 'node:child_process'
import { existsSync, readFileSync, rmSync, mkdirSync, readdirSync } from 'node:fs'
import { join, resolve, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { ladeAuftraege, ladePruefung, bewerteLauf, vergleiche, raeumeAuf, leseErgebnis, gesamtAus, scoreAus, studioText } from '../tools/messlatte.mjs'

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
const t0 = Date.now()
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const W = join(ROOT, `dist/messlatte-test-${process.pid}`)
const LAUF = `test-${process.pid}`
const pfade = { wurzel: join(W, 'wt'), ablage: join(W, 'ablage'), ergebnisse: join(W, 'ergebnisse') }
const env = { ...process.env }
delete env.MESSLATTE_ECHT
env.SPIELWERK_PRUEFUNG = 'attrappe' // der Dienst im Test prüft mit Fixtures statt mit einem Browser
const lauf = (args, extra = {}) => spawnSync(process.execPath, ['tools/messlatte.mjs', ...args], { cwd: ROOT, env: { ...env, ...extra }, encoding: 'utf8', timeout: 120000 })
const zweige = () => execFileSync('git', ['branch', '--list', 'messlatte/test*'], { cwd: ROOT, encoding: 'utf8' }).trim()

try {
  // ---------- Feste Aufträge ----------
  const prompts = ladeAuftraege()
  const kits = Object.keys((await import('../src/hub/blueprints.js')).kits)
  check(prompts.length === 6 && prompts.every(a => a.id && a.art && a.text.length > 40 && a.erwartet.length), '6 feste Aufträge mit id/art/text/erwartet')
  check(prompts.filter(a => a.studio).map(a => a.id).join() === 'm1-neu-huepf,m2-neu-rallye' && prompts.filter(a => a.studio).every(a => kits.includes(a.studio.choice)), 'm1/m2 gehen über das Studio mit gültigem Baukasten')
  check(studioText('studio-x', 'rallye', [], 'Idee') === 'Entwickle games/studio-x/game.js weiter. Basis: Rallye, Standardwerte. Behalte die Steuerung für Desktop und Touch bei. Meine Idee:\nIdee', 'Studio-Text wie im Hub')

  // ---------- Sicherheitsschalter ----------
  const ohne = lauf(['erzeugen', '--lauf', LAUF + '-x', '--basis', 'HEAD', '--wurzel', pfade.wurzel, '--ergebnisse', pfade.ergebnisse], { CLAUDE_BIN: '' })
  check(ohne.status !== 0 && /MESSLATTE_ECHT=1/.test(ohne.stderr) && !existsSync(join(pfade.wurzel, LAUF + '-x')), `Ohne MESSLATTE_ECHT: Abbruch mit Hinweis, kein Worktree (Exit ${ohne.status})`)

  // ---------- Erzeugen mit Ersatz-Claude ----------
  const r = lauf(['erzeugen', '--lauf', LAUF, '--basis', 'HEAD', '--auftraege', 'tests/fixtures/messlatte-auftraege.json', '--port', 'frei', '--ohne-zweig',
    '--wurzel', pfade.wurzel, '--ablage', pfade.ablage, '--ergebnisse', pfade.ergebnisse], { CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs' })
  if (r.status !== 0) console.log(r.stdout.slice(-3000), r.stderr.slice(-3000))
  check(r.status === 0, `erzeugen läuft durch (Exit ${r.status})`)
  const erg = leseErgebnis(LAUF, pfade.ergebnisse)
  const head = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: ROOT, encoding: 'utf8' }).trim()
  check(erg && erg.lauf === LAUF && erg.basis === 'HEAD' && erg.commit === head && !Number.isNaN(Date.parse(erg.datum)) && erg.auftraege?.length === 2, 'Ergebnis-JSON: lauf, basis, commit, datum, 2 Aufträge')
  const [a1, a2] = erg?.auftraege || []
  for (const z of [a1, a2].filter(Boolean)) {
    check(z.ok === true && Number.isFinite(z.secs) && Array.isArray(z.files) && z.files.length > 0 && z.zweig === null && /^[0-9a-f]{40}$/.test(z.commit) && z.commit !== head,
      `${z.id}: ok, secs ${z.secs}, Dateien ${JSON.stringify(z.files)}, Commit am losen HEAD`)
    check(Number.isFinite(z.tokens) && Array.isArray(z.infos) && Array.isArray(z.fehler) && !z.fehler.length && z.modus, `${z.id}: Tokens ${z.tokens}, Modus ${z.modus}, keine Fehler ${JSON.stringify(z.fehler)}`)
    const patch = join(pfade.ablage, LAUF, z.id, 'diff.patch')
    check(existsSync(patch) && readFileSync(patch, 'utf8').includes('messlatte: Teständerung'), `${z.id}: diff.patch mit der Änderung`)
    const chat = JSON.parse(readFileSync(join(pfade.ablage, LAUF, z.id, 'chat.json'), 'utf8'))
    check(chat.some(m => m.role === 'user') && chat.some(m => m.role === 'done'), `${z.id}: chat.json mit Auftrag und Ende`)
  }
  check(a1?.slug === 'studio-messlatte-probe' && a1.files.includes('games/studio-messlatte-probe/game.js') && a1.studioText?.startsWith('Entwickle games/studio-messlatte-probe/game.js weiter. Basis: 3D-Plattformer, Standardwerte.'),
    `Studio-Auftrag: Projekt angelegt und weiterentwickelt (${a1?.slug})`)
  // Studio erzwingt kein Meisterwerk mehr (PLAN K6): neues Spiel im eingestellten Modus, ohne Browser-Prüfrunde
  check(a1?.modus === 'normal' && a1.ohneTab === false && !a1.infos.some(t => /Prüfung ohne Antwort/.test(t)), `Studio im eingestellten Modus, keine Prüfrunde ohne Tab (${a1?.modus}, ohneTab ${a1?.ohneTab})`)
  check(a2?.slug === 'dreckflug-mx' && a2.modus === 'normal' && a2.ohneTab === false, `Verbesserungs-Auftrag im Modus Normal (${a2?.modus})`)
  check(existsSync(a1?.worktree || '-') && existsSync(a2?.worktree || '-'), 'Worktrees bleiben bis zum Bewerten')
  // Zweiter Aufruf: schon erzeugte Aufträge werden übersprungen (kein zweiter Claude-Aufruf)
  const nochmal = lauf(['erzeugen', '--lauf', LAUF, '--basis', 'HEAD', '--auftraege', 'tests/fixtures/messlatte-auftraege.json', '--port', 'frei', '--ohne-zweig',
    '--wurzel', pfade.wurzel, '--ablage', pfade.ablage, '--ergebnisse', pfade.ergebnisse], { CLAUDE_BIN: 'tests/fixtures/fake-claude.mjs' })
  check(nochmal.status === 0 && (nochmal.stdout.match(/übersprungen/g) || []).length === 2, 'Nochmal erzeugen überspringt fertige Aufträge')

  // ---------- Bewerten ----------
  const leer = join(W, 'leer'); mkdirSync(leer, { recursive: true })
  const fehlt = await ladePruefung(leer).then(() => null, e => e)
  check(fehlt?.code === 'FEHLT' && /spielpruefung\.mjs \(T3\).*checkliste\.mjs \(T4\)/.test(fehlt.message), 'Ohne Prüf-Module: klare Meldung')
  const aufrufe = []
  const ersatz = {
    async pruefeSpiel({ dist, slug, tiefe }) {
      aufrufe.push({ dist, slug, tiefe, gebaut: existsSync(join(dist, 'index.html')) })
      const basis = dist.includes('_basis')
      return { version: 1, verfuegbar: true, slug, tiefe, start: { ok: true, titel: slug, laufzeit: 'x' }, seitenFehler: [], spielFehler: [],
        fakten: { umfang: { art: 'level', n: basis ? 2 : 3 } }, pixel: { realistisch: { mittel: basis ? 90 : 120, sd: 30, dunkel: 0.1, weiss: 0, farben: 100 } } }
    },
    bewerte: (bericht) => ({ score: bericht.fakten.umfang.n >= 3 ? 100 : 75, fertig: false, pflichtOffen: 0, punkte: [
      { id: 'a', ok: true, gewicht: 3, pflicht: true }, { id: 'b', ok: bericht.fakten.umfang.n >= 3, gewicht: 1 }, { id: 'c', ok: null, gewicht: 2 }] }),
  }
  await bewerteLauf({ lauf: LAUF, module: ersatz, aufraeumen: true, ergebnisDir: pfade.ergebnisse, ablage: pfade.ablage, melde: () => { } })
  check(aufrufe.length === 3 && aufrufe.every(x => x.gebaut && x.tiefe === 'voll') && aufrufe.filter(x => x.dist.includes('_basis')).map(x => x.slug).join() === 'dreckflug-mx',
    `Prüfung je Auftrag (gebaut, voll) + einmal das Basis-Spiel (${aufrufe.map(x => x.slug).join(', ')})`)
  const b = leseErgebnis(LAUF, pfade.ergebnisse), [b1, b2] = b.auftraege
  check(b1.checkliste?.punkte?.length === 3 && b1.erfuellt?.prozent === 100 && b1.gesamt === gesamtAus(b1.checkliste.score, 100, null), `Neues Spiel: Checkliste + Erwartung 100 % (gesamt ${b1.gesamt})`)
  check(b2.zuwachs === 25 && b2.erfuellt?.einzeln?.every(e => e.ok === true), `Verbesserung: Zuwachs gegen Basis ${b2.zuwachs}, Erwartungen erfüllt`)
  check(b.basisBewertung?.['dreckflug-mx']?.bericht?.fakten?.umfang?.n === 2, 'Basis-Bewertung zwischengespeichert')
  check(!existsSync(a1.worktree) && !existsSync(a2.worktree) && !existsSync(join(pfade.wurzel, LAUF, '_basis')), 'Worktrees nach --aufraeumen weg')
  check(!execFileSync('git', ['worktree', 'list'], { cwd: ROOT, encoding: 'utf8' }).includes(W), 'git kennt die Test-Worktrees nicht mehr')

  // ---------- Vergleichen ----------
  check(scoreAus([['a', true, 3], ['b', false, 1], ['c', null, 2]]) === 75 && scoreAus([['a', true, 3], ['b', false, 1]], new Set(['a'])) === 100, 'Score über messbare bzw. gemeinsame Punkte')
  const zeile = (id, art, punkte, prozent, secs, urteil = null) => ({ id, art, secs, tokens: 1000, erfuellt: { prozent }, urteil, checkliste: { score: scoreAus(punkte), pflichtOffen: punkte.some(p => p[3] && p[1] === false) ? 1 : 0, punkte } })
  const vorher = { auftraege: [zeile('m1', 'neu', [['a', false, 3, true], ['b', true, 1]], 50, 600), zeile('m3', 'gefuehl', [['a', true, 3, true], ['b', false, 1], ['x', true, 2]], 50, 300)] }
  const nachher = { auftraege: [zeile('m1', 'neu', [['a', true, 3, true], ['b', true, 1]], 100, 500, { passt: 8, qualitaet: 6 }), zeile('m3', 'gefuehl', [['a', true, 3, true], ['b', true, 1], ['x', null, 2]], 100, 200)] }
  const v = vergleiche(vorher, nachher)
  const m1 = v.zeilen.find(z => z.id === 'm1'), m3 = v.zeilen.find(z => z.id === 'm3')
  check(m1.vorher === gesamtAus(25, 50, null) && m1.nachher === gesamtAus(100, 100, { passt: 8, qualitaet: 6 }) && m1.delta === Math.round((m1.nachher - m1.vorher) * 10) / 10, `Delta je Auftrag (m1 ${m1.vorher} → ${m1.nachher}, Δ ${m1.delta})`)
  check(m3.score.vorher === 75 && m3.score.nachher === 100, `Punkt, der nachher nicht messbar ist, zählt für beide nicht (m3 ${m3.score.vorher} → ${m3.score.nachher})`)
  check(v.summe.delta > 0 && v.summe.ohnePflichtOffen.vorher === 1 && v.summe.ohnePflichtOffen.nachher === 2 && v.summe.medianSecsVerbesserung.vorher === 300 && v.summe.medianSecsVerbesserung.nachher === 200,
    `Summe: Δ ${v.summe.delta}, ohne offene Pflicht ${v.summe.ohnePflichtOffen.vorher}→${v.summe.ohnePflichtOffen.nachher}, Median-Zeit ${v.summe.medianSecsVerbesserung.vorher}→${v.summe.medianSecsVerbesserung.nachher}`)
} finally {
  await raeumeAuf({ lauf: LAUF, ergebnisDir: pfade.ergebnisse, wurzel: pfade.wurzel, melde: () => { } }).catch(() => { })
  rmSync(W, { recursive: true, force: true })
  execFileSync('git', ['worktree', 'prune'], { cwd: ROOT })
}
check(zweige() === '', 'Keine Zweige messlatte/test* angelegt')
const secs = (Date.now() - t0) / 1000
check(secs < 90, `Laufzeit ${secs.toFixed(1)} s (< 90 s)`)
console.log(fail ? `${fail} Fehler` : 'Messlatte: alles grün')
process.exit(fail ? 1 : 0)
