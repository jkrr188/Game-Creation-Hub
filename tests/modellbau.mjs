// Selbsttest Modelle ohne Unity (tools/unity/modellbau.mjs, modellbau/los.py) und Zwischenbilder im Chat. Braucht nur python3, kein Blender.
import { mkdirSync, writeFileSync, rmSync, existsSync, readFileSync, readdirSync } from 'node:fs'
import { execFileSync } from 'node:child_process'
import { join, resolve } from 'node:path'
import { modell, skripte, modellText, fertigDa, plaetze } from '../tools/unity/modellbau.mjs'
import { createChatbilder, BILDNAME } from '../tools/chatbilder.mjs'
import { finde, quellStand } from '../tools/unity/projekt.mjs'
import { bauPrompt, helfer } from '../tools/vorlagen.mjs'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const ROOT = resolve('dist/test-modellbau'), S = join(ROOT, 'unity/GameCreationHub/Assets/Spiele'), M = join(S, 'probe/Modellbau~')
rmSync(ROOT, { recursive: true, force: true }); mkdirSync(M, { recursive: true }); mkdirSync(join(S, 'anderes'), { recursive: true }); mkdirSync(join(ROOT, 'heim/.ssh'), { recursive: true })
writeFileSync(join(S, 'probe/spiel.json'), '{"title":"Probe"}'); writeFileSync(join(S, 'anderes/spiel.json'), '{"title":"Anderes"}'); writeFileSync(join(ROOT, 'heim/.ssh/id'), 'geheim')
let python; try { python = execFileSync('which', ['python3'], { encoding: 'utf8' }).trim() } catch { console.log('Kein python3 da, Test übersprungen'); process.exit(0) }
const env = { ...process.env, HOME: join(ROOT, 'heim'), SPIELWERK_PYTHON: python }, spiel = finde(ROOT, 'unity-probe')
const skript = (name, text) => writeFileSync(join(M, name), text)
const los = (name, ...a) => modell(ROOT, spiel, name, a, { env })

skript('auto.py', '"""Baut das Testauto"""\nimport os, sys\nfrom teil import WERT\nopen(os.environ["MODELL_AUS"] + "/auto_vorn.jpg", "w").write("bild")\nos.makedirs("Modelle", exist_ok=True)\nopen("Modelle/auto.glb", "w").write("x")\nprint("Teile", WERT, *sys.argv[1:])\n')
skript('teil.py', '"""Ein Teil"""\nWERT = 7\n')
skript('VERTRAG.md', 'Maße')
const a = await los('auto.py', '--blick', 'vorn')
check(a.ok && /Teile 7 --blick vorn/.test(a.text) && a.bilder.length === 1 && a.bilder[0].startsWith('.spielwerk/unity/modell/probe/') && existsSync(join(S, 'probe/Modelle/auto.glb')), `Skript läuft, baut das Modell und liefert ein Bild (${a.text})`)
check(!existsSync(join(M, '__pycache__')), 'Keine Python-Reste im Spielordner')
check(skripte(ROOT, spiel).map(s => s.name + ': ' + s.zweck).join() === 'auto.py: Baut das Testauto,teil.py: Ein Teil' && /VERTRAG\.md/.test(modellText(ROOT, spiel)) && modellText(ROOT, finde(ROOT, 'unity-anderes')) === '', 'Liste der Skripte mit Zweck')
check((await los('gibtsnicht.py')).ok === false && (await los('../auto.py')).ok === false, 'Nur vorhandene Skripte, keine fremden Pfade')
for (const [was, code, bleibt] of [
  ['fremdes Spiel schreiben', 'open("../anderes/spiel.json", "w")', () => readFileSync(join(S, 'anderes/spiel.json'), 'utf8') === '{"title":"Anderes"}'],
  ['Programme starten', 'import subprocess; subprocess.run(["true"])'], ['Shell', 'import os; os.system("true")'],
  ['Internet', 'import socket; socket.create_connection(("127.0.0.1", 9), 1)'], ['löschen außerhalb', 'import os; os.remove("../anderes/spiel.json")', () => existsSync(join(S, 'anderes/spiel.json'))],
  ['private Dateien lesen', 'import os; print(open(os.path.expanduser("~/.ssh/id")).read())'],
]) {
  skript('boese.py', '"""x"""\n' + code + '\n')
  const r = await los('boese.py')
  check(!r.ok && /Nicht erlaubt/.test(r.text) && !/^geheim/m.test(r.text) && (!bleibt || bleibt()), `Gesperrt: ${was}`)
}
const t = Date.now(); skript('langsam.py', '"""x"""\nimport time\ntime.sleep(1)\n')
check((await Promise.all([1, 2, 3].map(() => los('langsam.py')))).every(r => r.ok) && Date.now() - t < 2800, `Drei Läufe gleichzeitig (${Date.now() - t} ms)`)
const ac = new AbortController(); setTimeout(() => ac.abort(), 300); skript('ewig.py', '"""x"""\nimport time\ntime.sleep(60)\n')
const t2 = Date.now(); check((await modell(ROOT, spiel, 'ewig.py', [], { env, signal: ac.signal })).ok === false && Date.now() - t2 < 5000, 'Stopp bricht ab')
check(!readdirSync(join(ROOT, '.spielwerk/unity/modell')).some(n => n.startsWith('platz')), 'Plätze danach wieder frei')
check(plaetze(false, 28, 20e9).length === 5 && plaetze(true, 28, 20e9).length === 3 && plaetze(false, 4, 20e9).length === 3 && plaetze(false, 28, 5e9).length === 3, 'Plätze: 5 auf starken Rechnern, 3 neben einem laufenden Spiel')
const vor = quellStand(ROOT, { ordner: spiel.ordner }, false); await new Promise(r => setTimeout(r, 30)); skript('teil.py', 'WERT = 8\n')
check(quellStand(ROOT, { ordner: spiel.ordner }, false) === vor, 'Ein geändertes Skript allein löst keinen Unity-Bau aus')
// ---------- Gemeinsame Ordner: „modelle“ in spiel.json ----------
{
  const B = join(ROOT, 'unity/GameCreationHub/Assets/Basis'), F = join(B, 'Figuren/Modellbau~'), K = join(B, 'Kampf/Modellbau~')
  for (const d of [F, K, join(B, 'Hub/Modellbau~'), join(S, 'shooter/Modellbau~')]) mkdirSync(d, { recursive: true })
  writeFileSync(join(S, 'shooter/spiel.json'), '{"title":"Shooter","modelle":["Basis/Figuren","Basis/Kampf","Basis/Hub","../../..","Basis/Figuren/../Hub"]}')
  writeFileSync(join(F, 'VERTRAG.md'), 'Maße'); writeFileSync(join(B, 'Hub/Modellbau~/hub.py'), '"""x"""\n'); writeFileSync(join(S, 'shooter/Modellbau~/eigen.py'), '"""Eigenes"""\nopen("../../Basis/Figuren/x.txt", "w")\n')
  for (const [d, n] of [[F, 'Figur'], [K, 'Waffe']]) writeFileSync(join(d, 'schau.py'), `"""Zeigt ${n}"""\nimport os\nfrom pathlib import Path\nPath("gebaut.txt").write_text("${n}")\nprint("${n}", Path(os.environ["MODELL_LAGER"]).name)\n`)
  writeFileSync(join(K, 'baue.py'), '"""Baut Waffen"""\nimport sys\nopen(sys.argv[1], "w").write("x")\n')
  const sh = finde(ROOT, 'unity-shooter'), t = (n, ...x) => modell(ROOT, sh, n, x, { env }), namen = skripte(ROOT, sh).map(s => s.name).join()
  check(namen === 'eigen.py,figuren/schau.py,kampf/baue.py,kampf/schau.py' && skripte(ROOT, sh).filter(s => s.gemein).length === 3 && skripte(ROOT, spiel).every(s => !s.gemein), `Gemeinsame Skripte nur aus der festen Liste, Namen eindeutig (${namen})`)
  const mt = modellText(ROOT, sh); check(/Basis\/Figuren\/Modellbau~\/ \(gemeinsam/.test(mt) && mt.includes('Basis/Figuren/Modellbau~/VERTRAG.md') && !mt.includes('Basis/Kampf/Modellbau~/VERTRAG.md') && mt.includes('kampf/baue.py: Baut Waffen'), 'Auftrag nennt gemeinsame Ordner samt VERTRAG')
  const r = await t('figuren/schau.py'), r2 = await t('kampf/schau.py'), r3 = await t('schau.py')
  check(r.ok && /Figur basis-figuren/.test(r.text) && r2.ok && /Waffe basis-kampf/.test(r2.text) && existsSync(join(B, 'Figuren/gebaut.txt')) && existsSync(join(B, 'Kampf/gebaut.txt')) && !r3.ok && /figuren\/schau\.py/.test(r3.text), `Läuft und schreibt im eigenen Ordner, doppelter Name ohne Ordner geht nicht (${r.text} · ${r2.text})`)
  check((await t('baue.py', 'neu.txt')).ok && existsSync(join(B, 'Kampf/neu.txt')), 'Eindeutiger Name geht auch ohne Ordner')
  for (const [n, ...x] of [['kampf/baue.py', '../Hub/x.cs'], ['kampf/baue.py', '../Figuren/x.cs'], ['kampf/baue.py', '../../Spiele/shooter/x.cs'], ['eigen.py']]) { const q = await t(n, ...x); check(!q.ok && /Nicht erlaubt/.test(q.text), `Gesperrt: ${n} → ${x[0] || '../../Basis/Figuren/x.txt'}`) }
  check(!existsSync(join(B, 'Hub/x.cs')) && !existsSync(join(B, 'Figuren/x.cs')), 'Nichts außerhalb angelegt')
  writeFileSync(join(K, 'quellen.json'), '[{"datei":"q.glb","sha256":"0","url":"https://example.com/q.glb"}]')
  const fremd = await t('kampf/schau.py').catch(e => e.message); check(/fremde Adresse/.test(fremd) && (await t('figuren/schau.py')).ok, 'quellen.json zählt je Ordner, fremde Adresse gesperrt')
  mkdirSync(join(ROOT, 'heim/.cache/game-creation-hub/basis-kampf'), { recursive: true }); writeFileSync(join(ROOT, 'heim/.cache/game-creation-hub/basis-kampf/q.glb'), 'x')
  check((await t('kampf/schau.py')).ok, 'Schon geladene Quelle wird nicht neu geholt')
}
check(!fertigDa({ HOME: join(ROOT, 'heim') }), 'Ohne Einrichtung: wird beim ersten Lauf geholt')

// ---------- Rallye: das echte Spiel ----------
const rallye = finde('.', 'unity-rallye'), text = modellText(resolve('.'), rallye)
check(['karosse.py', 'rad.py', 'rallye-auto.py', 'schau.py', 'VERTRAG.md'].every(n => text.includes(n)) && text.length < 2500, `Rallye: Claude erfährt, womit das Auto gebaut wird (${text.length} Zeichen)`)
const p = bauPrompt({ text: 'auto schöner', typ: 'look', pfad: 'mittel', spiel: 'unity-rallye', modelle: text, stand: ['.spielwerk/unity/fotos/rallye/foto-auto-vorn.jpg'] })
check(p.includes('## Aufteilen') && p.includes('## Modell-Skripte dieses Spiels (Daten)') && p.includes('foto-auto-vorn.jpg') && p.includes('hub.mjs modell rallye') && !p.includes('{{'), 'Optik-Wunsch: aufteilen, Modell-Skripte und Bilder vom jetzigen Stand stehen im Auftrag')
check(!bauPrompt({ text: 'x', typ: 'look', pfad: 'schnell', spiel: 'unity-rallye' }).includes('## Aufteilen') && helfer().helfer.tools.includes('Bash') && /nie, das macht am Ende der Haupt-Claude/.test(helfer().helfer.prompt), 'Modus Schnell bleibt allein, Helfer dürfen Modelle ansehen, aber Unity nicht starten')
for (const [n, ...soll] of [['haeuserkampf', 'figuren/schau.py', 'figuren/baue.py', 'kampf/schau.py', 'kampf/waffen-modelle.py'], ['strassenrausch', 'figuren/schau.py', 'kampf/schau.py'], ['nachtflut', 'figuren/infizierte.py', 'kampf/schau.py']]) {
  const t = modellText(resolve('.'), finde('.', 'unity-' + n)); check(soll.every(x => t.includes(x)) && t.includes('VERTRAG.md') && t.length < 2500, `${n}: Claude kennt Figuren und Waffen (${t.length} Zeichen)`)
}

// ---------- Zwischenbilder ----------
{
  let z = 0; const l = [], c = createChatbilder({ root: ROOT, dir: join(ROOT, 'chatbilder'), zeige: m => l.push(m), jetzt: () => z })
  const erg = (text, sub) => c.feed({ type: 'user', ...(sub ? { parent_tool_use_id: sub } : {}), message: { content: [{ type: 'tool_result', tool_use_id: 'x', content: [{ type: 'text', text }] }] } })
  const F = '.spielwerk/unity/fotos/probe/'; mkdirSync(join(ROOT, F), { recursive: true }); for (const n of ['start', 'spiel', 'mitte', 'foto-a', 'foto-b', 'foto-auto-vorn']) writeFileSync(join(ROOT, F, n + '.jpg'), n)
  const k = 'Bilder (mit Read ansehen):\n'
  erg('Fertig\n' + k + a.bilder[0], 'helfer1'); check(l.length === 1 && l[0].bilder.length === 1 && BILDNAME.test(l[0].bilder[0]) && readFileSync(join(ROOT, 'chatbilder', l[0].bilder[0]), 'utf8') === 'bild', 'Modell-Bild eines Helfers kommt in den Chat')
  z = 5000; erg(k + a.bilder[0], 'helfer2'); check(l.length === 1, 'Nicht jedes Bild einzeln: kurze Pause')
  z = 26000; erg('nichts'); check(l.length === 2, 'Nach der Pause kommt das letzte nach')
  erg(k + ['start', 'spiel', 'mitte', 'foto-a', 'foto-b', 'foto-auto-vorn'].map(n => F + n + '.jpg').join('\n')); check(l.length === 3 && readFileSync(join(ROOT, 'chatbilder', l[2].bilder[0]), 'utf8') === 'foto-auto-vorn' && l[2].bilder.length === 4, 'Bilder aus dem Spiel: nahe zuerst, höchstens vier')
  erg(k + '.spielwerk/unity/fotos/../../../etc/x.jpg\n/etc/passwd.jpg'); c.ende(); c.feed(null); c.feed({}); check(l.length === 3 && !BILDNAME.test('../x.jpg'), 'Fremde Pfade zählen nicht')
}
rmSync(ROOT, { recursive: true, force: true })
console.log(fail ? `${fail} FEHLER` : 'MODELLBAU GRÜN'); process.exit(fail ? 1 : 0)
