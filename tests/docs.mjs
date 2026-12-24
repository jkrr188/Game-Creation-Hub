// Selbsttest Doku: Anleitungen nennen nur Dateien, die es gibt; Textur-Bibliothek und CREDITS sind vollständig; jede Testdatei steht in tools/check.mjs.
import { readFileSync, readdirSync, existsSync, statSync } from 'node:fs'
import { join, dirname } from 'node:path'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const lies = f => readFileSync(f, 'utf8'), ordner = d => readdirSync(d).filter(n => statSync(join(d, n)).isDirectory())
const CREDITS = lies('CREDITS.md'), P = 'unity/GameCreationHub/'

// ---------- Textur-Bibliothek ----------
const LIB = JSON.parse(lies('assets/library/library.json')), himmel = ordner('assets/library/himmel')
const ohneBild = LIB.filter(e => !existsSync(join('assets/library', e.group, e.id, 'color.jpg'))).map(e => e.id)
const fremd = ordner('assets/library').filter(g => g !== 'himmel').flatMap(g => ordner('assets/library/' + g).filter(d => !LIB.some(e => e.id === d && e.group === g)))
check(LIB.length >= 50 && !ohneBild.length && !fremd.length, `Bibliothek: ${LIB.length} Materialien, ${himmel.length} Himmel${ohneBild.length || fremd.length ? ` – Bild fehlt: ${ohneBild}, nicht in der Liste: ${fremd}` : ''}`)
const ungenannt = [...LIB.map(e => e.id), ...himmel].filter(id => !CREDITS.includes('`' + id + '`'))
check(!ungenannt.length, `CREDITS nennt jedes Material der Bibliothek${ungenannt.length ? ' – fehlt: ' + ungenannt : ''}`)

// ---------- CREDITS für Unity ----------
const spiele = ordner(P + 'Assets/Spiele').filter(d => existsSync(join(P, 'Assets/Spiele', d, 'spiel.json')))
const fremdes = spiele.filter(d => ['CC0', 'CCBY', 'Material'].some(x => existsSync(join(P, 'Assets/Spiele', d, x))))
const fehlt = fremdes.filter(d => !CREDITS.includes(`Assets/Spiele/${d}/`))
check(spiele.length >= 9 && !fehlt.length, `CREDITS nennt jedes Spiel mit fremden Dateien (${fremdes.length} von ${spiele.length})${fehlt.length ? ' – fehlt: ' + fehlt : ''}`)

// ---------- Doku nennt nur Dateien, die es gibt ----------
// Was erst beim Benutzen entsteht oder ein Muster ist, zählt nicht.
const ENTSTEHT = /nachladen\.json|[<>*…{}|$]|Erzeugt|Dateien\/|^dist\/|^node_modules|^\.spielwerk|^Library|^Build|\/Build|^https?:/
const WURZEL = /^(src|tools|tests|docs|app|assets|unity|games)\/|^[\w-]+\.(md|sh|json)$/
for (const f of ['CLAUDE.md', 'README.md', 'LOKAL-STARTEN.md', 'docs/unity-api.md', 'unity/README.md']) {
  const text = lies(f), nennt = new Set()
  for (const m of text.matchAll(/`([^`\n]+)`/g)) for (const wort of m[1].split(/\s+/)) {
    const p = wort.replace(/^\.\//, '').replace(/[),;:.]+$/, '')
    if (/^Assets\//.test(p) && !ENTSTEHT.test(p)) nennt.add(P + p)
    else if (WURZEL.test(p) && !ENTSTEHT.test(p) && (p.includes('/') || /\.(md|sh)$/.test(p))) nennt.add(p)
  }
  for (const m of text.matchAll(/(?:\]\(|src=")([^)"#]+)/g)) if (!/^https?:/.test(m[1])) nennt.add(m[1])
  const weg = [...nennt].filter(p => !existsSync(p) && !existsSync(join(dirname(f), p)))
  check(!weg.length, `${f}: ${nennt.size} genannte Dateien gibt es${weg.length ? ' – fehlt: ' + weg.join(', ') : ''}`)
}

// ---------- Testliste ----------
const liste = lies('tools/check.mjs')
const vergessen = ['tests', 'tests/e2e'].flatMap(d => readdirSync(d).filter(n => n.endsWith('.mjs')).map(n => `${d}/${n}`)).filter(n => n !== 'tests/app-smoke.mjs' && !liste.includes(`'${n}'`))
check(!vergessen.length, `Jeder Test steht in tools/check.mjs${vergessen.length ? ' – fehlt: ' + vergessen : ''}`)

console.log(fail ? `${fail} FEHLER` : 'DOKU GRÜN'); process.exit(fail ? 1 : 0)
