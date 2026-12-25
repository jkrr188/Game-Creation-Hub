// Übersetzt alle C#-Dateien des Unity-Projekts wie Unity selbst, aber ohne Unity: gegen Verweise aus den echten Unity-Quellen,
// einmal für den Editor und einmal für das fertige Programm (ohne UNITY_EDITOR). Ein C#-Fehler sperrt in Unity alle Spiele.
//   node unity/werkzeuge/uebersetzen/pruefe.mjs [--wurzel <Repo>] [--alle]
// --wurzel prüft einen anderen Arbeitsordner, --alle zeigt mehr als 40 Fehler. Ende mit 0 = alles übersetzt, sonst 1.
import { existsSync, mkdtempSync, readFileSync, readdirSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { basename, dirname, join, relative, resolve, sep } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'
import { FUER, abarbeiten, csDateien, defines, uebersetze, verweise } from './verweise.mjs'

const SPIEL = 'Assembly-CSharp', SPIEL_EDITOR = 'Assembly-CSharp-Editor'

function asmdefs(ordner) {
  return readdirSync(ordner, { withFileTypes: true }).flatMap(e => e.name[0] === '.' || e.name.endsWith('~') ? [] : e.isDirectory() ? asmdefs(join(ordner, e.name)) : e.name.endsWith('.asmdef') ? [{ ordner, ...JSON.parse(readFileSync(join(ordner, e.name), 'utf8').replace(/^\uFEFF/, '')) }] : [])
}

/// Teilt die Dateien auf wie Unity: nächste asmdef darüber, sonst Ordner „Editor“ → Assembly-CSharp-Editor, Rest → Assembly-CSharp
function aufteilen(assets, pakete, bibliothek) {
  const eigene = asmdefs(assets).sort((a, b) => b.ordner.length - a.ordner.length), fremde = readdirSync(bibliothek).filter(f => f.endsWith('.dll') && f !== 'UnityEditor.dll').map(f => f.slice(0, -4))
  const auto = eigene.filter(a => a.autoReferenced !== false), nurEditor = a => a.includePlatforms?.length > 0 && a.includePlatforms.every(p => p === 'Editor')
  const alle = eigene.map(a => ({ name: a.name, editor: nurEditor(a), unsicher: !!a.allowUnsafeCode, nach: a.references ?? [], defs: (a.versionDefines ?? []).filter(v => pakete[v.name]).map(v => v.define), dateien: [], ordner: a.ordner }))
  const spiel = { name: SPIEL, editor: false, nach: [...fremde, ...auto.filter(a => !nurEditor(a)).map(a => a.name)], defs: [], dateien: [] }, bau = { name: SPIEL_EDITOR, editor: true, nach: [...fremde, ...auto.map(a => a.name), SPIEL], defs: [], dateien: [] }
  for (const d of csDateien(assets)) (alle.find(a => d.startsWith(a.ordner + sep)) ?? (relative(assets, dirname(d)).split(sep).includes('Editor') ? bau : spiel)).dateien.push(d)
  return [...alle, spiel, bau]
}

async function pruefe() {
  const { values: o } = parseArgs({ options: { wurzel: { type: 'string' }, alle: { type: 'boolean' } } }), start = Date.now()
  const wurzel = resolve(o.wurzel ?? fileURLToPath(new URL('../../..', import.meta.url))), projekt = join(wurzel, 'unity/GameCreationHub'), assets = join(projekt, 'Assets'); if (!existsSync(assets)) throw Error(`Kein Unity-Projekt in ${wurzel}`)
  const pakete = JSON.parse(readFileSync(join(projekt, 'Packages/manifest.json'), 'utf8')).dependencies, unity = readFileSync(join(projekt, 'ProjectSettings/ProjectVersion.txt'), 'utf8').match(/m_EditorVersion: (\S+)/)?.[1]
  const veraltet = [['Unity', unity, FUER.unity], ...Object.entries(FUER.pakete).map(([p, v]) => [p, pakete[p], v])].filter(([, ist, soll]) => ist !== soll).map(([p, ist, soll]) => `${p} ist ${ist}, die Verweise sind ${soll}`)
  if (veraltet.length) throw Error(`Das Projekt hat eine andere Version als die Verweise: ${veraltet.join(' · ')}. Commits in verweise.mjs nachziehen.`)

  const bibliothek = await verweise(), ausgabe = mkdtempSync(join(tmpdir(), 'uebersetzen-'))
  try {
    const plan = [], anzahl = csDateien(assets).length
    for (const ort of ['ed', 'pl']) {
      const teile = aufteilen(assets, pakete, join(bibliothek, ort)).filter(t => ort === 'ed' || !t.editor), eigen = new Set(teile.map(t => t.name)), kern = ort === 'ed' ? ['UnityEngine', 'UnityEditor'] : ['UnityEngine']
      if (ort === 'ed' && teile.reduce((n, t) => n + t.dateien.length, 0) !== anzahl) throw Error('Nicht jede C#-Datei wurde einer Assembly zugeordnet')
      for (const t of teile) {
        const dlls = [...new Set([...kern, 'Newtonsoft.Json', ...t.nach.filter(n => !eigen.has(n))])].map(n => join(bibliothek, ort, n + '.dll')), fehlt = dlls.filter(d => !existsSync(d)).map(d => basename(d, '.dll'))
        plan.push({ name: `${ort}/${t.name}`, ort, dateien: t.dateien, nach: t.nach.filter(n => eigen.has(n)).map(n => `${ort}/${n}`), tun: async e => fehlt.length
          ? { ok: false, meldungen: [], roh: `Verweis unbekannt: ${fehlt.join(', ')} (in der asmdef falsch geschrieben, oder in verweise.mjs ergänzen)` }
          : uebersetze({ name: t.name, dateien: t.dateien, defs: [...defines(ort === 'ed'), ...t.defs], unsicher: t.unsicher, ziel: join(ausgabe, ort), verweise: [...dlls, ...t.nach.filter(n => eigen.has(n)).map(n => e.get(`${ort}/${n}`).dll)] }) })
      }
    }
    const ergebnis = await abarbeiten(plan), fehler = new Map(), hinweise = new Set(); let gut = 0
    const text = m => `${m.datei ? `${relative(wurzel, m.datei)}:${m.zeile}:${m.spalte} ` : ''}${m.code} ${m.text}`
    for (const p of plan) {
      const r = ergebnis.get(p.name), falsch = r.meldungen.filter(m => m.art === 'error'), wo = p.ort === 'ed' ? 'Editor  ' : 'Programm'; gut += r.ok ? 1 : 0
      console.log(`${r.ok ? 'ok     ' : r.wegen ? 'OFFEN  ' : 'FEHLER '} ${wo} ${p.name.slice(3)} (${p.dateien.length} Dateien)${r.wegen ? `, nicht geprüft wegen ${r.wegen.slice(3)}` : ''}`)
      for (const m of falsch) fehler.set(text(m), true); if (!r.ok && !r.wegen && !falsch.length) fehler.set(`${p.name.slice(3)}: ${r.roh.slice(-600) || 'Der Compiler hat keine DLL geschrieben und keinen Fehler genannt'}`, true)
      for (const m of r.meldungen) if (m.code === 'CS0618' || m.code === 'CS0612') hinweise.add(text(m))
    }
    for (const h of [...hinweise].slice(0, o.alle ? Infinity : 10)) console.log('veraltet ' + h)
    const liste = [...fehler.keys()]; if (liste.length) console.log('\n' + liste.slice(0, o.alle ? Infinity : 40).join('\n') + (liste.length > 40 && !o.alle ? `\n… und ${liste.length - 40} weitere (--alle)` : ''))
    const zeit = `${Math.round((Date.now() - start) / 1000)} s`; if (gut && gut === plan.length) { console.log(`ALLES GRÜN: ${gut} Assemblies, ${anzahl} Dateien, ${zeit}`); return 0 }
    console.log(`\nROT: ${liste.length} Fehler, ${gut} von ${plan.length} Assemblies übersetzt, ${zeit}. Nach dem Beheben noch einmal laufen lassen: Solange Deklarationen falsch sind, prüft der Compiler keine Methodenrümpfe.`); return 1
  } finally { rmSync(ausgabe, { recursive: true, force: true }) }
}

process.exitCode = await pruefe().catch(e => { console.error('ROT: ' + (e?.message ?? e)); return 1 })
