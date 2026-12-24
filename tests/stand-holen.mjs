// tools/stand-holen.sh: Update beim Start, mit eigenen Änderungen, Unity-Dateien, echtem Konflikt und offline
import { spawnSync, execFileSync } from 'node:child_process'
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, existsSync, rmSync } from 'node:fs'
import { join, dirname, resolve } from 'node:path'
import { tmpdir } from 'node:os'

let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
const T = mkdtempSync(join(tmpdir(), 'stand-')), SKRIPT = resolve('tools/stand-holen.sh')
const env = { PATH: process.env.PATH, HOME: T, LANG: 'de_DE.UTF-8', LANGUAGE: 'de', GIT_CONFIG_NOSYSTEM: '1' }
const git = (d, ...a) => execFileSync('git', ['-C', d, '-c', 'user.name=t', '-c', 'user.email=t@t', ...a], { env, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] })
const schreib = (d, f, t) => { mkdirSync(dirname(join(d, f)), { recursive: true }); writeFileSync(join(d, f), t) }
const lies = (d, f) => readFileSync(join(d, f), 'utf8')
const U = 'unity/P/Assets/Spiele/moto/'
let n = 0
// Ferner Stand + Laptop-Ordner, beide auf derselben Basis
function paar() {
  const w = join(T, String(++n)), fern = join(w, 'fern'), lap = join(w, 'lap')
  mkdirSync(fern, { recursive: true }); git(fern, 'init', '-q', '-b', 'haupt')
  schreib(fern, 'a.txt', 'a\n'); schreib(fern, 'unity/P/ProjectSettings/VFX.asset', 'x: 1\n'); schreib(fern, U + 'alt.meta', 'alt\n')
  git(fern, 'add', '-A'); git(fern, 'commit', '-qm', 'basis'); git(w, 'clone', '-q', fern, lap)
  return { fern, lap }
}
const neu = d => { git(d, 'add', '-A'); git(d, 'commit', '-qm', 'neu') }
const hole = d => { const r = spawnSync('bash', [SKRIPT, join(T, 'log')], { cwd: d, env, encoding: 'utf8' }); return { code: r.status, text: r.stdout.trim() } }
const sauber = d => git(d, 'status', '--porcelain') === '' && !existsSync(join(d, '.git/MERGE_HEAD'))

try {
  { const { fern, lap } = paar(); schreib(fern, 'b.txt', 'b\n'); neu(fern); schreib(lap, 'mein.txt', 'm\n')
    const r = hole(lap); check(r.code === 0 && existsSync(join(lap, 'b.txt')) && lies(lap, 'mein.txt') === 'm\n' && sauber(lap), 'Eigene neue Datei bleibt, neuer Stand ist da')
    check(hole(lap).code === 0, 'Schon aktuell: ohne Fehler') }
  { const { fern, lap } = paar()
    schreib(fern, U + 'Fels 1.meta', 'guid: fern\n'); schreib(fern, 'unity/P/ProjectSettings/VFX.asset', 'x: 2\n'); rmSync(join(fern, U + 'alt.meta')); neu(fern)
    schreib(lap, U + 'Fels 1.meta', 'guid: lap\n'); schreib(lap, 'unity/P/ProjectSettings/VFX.asset', 'x: 3\n'); schreib(lap, U + 'alt.meta', 'alt2\n'); schreib(lap, 'unity/P/Assets/Spiele/meins/M.cs', 'class M {}\n')
    const r = hole(lap)
    check(r.code === 0 && lies(lap, U + 'Fels 1.meta') === 'guid: fern\n' && lies(lap, 'unity/P/ProjectSettings/VFX.asset') === 'x: 2\n' && !existsSync(join(lap, U + 'alt.meta')) && sauber(lap), 'Unity-Dateien auf beiden Seiten: neuer Stand gilt ' + r.text)
    check(lies(lap, 'unity/P/Assets/Spiele/meins/M.cs') === 'class M {}\n' && /sicherung\//.test(git(lap, 'branch')), 'Eigenes Spiel bleibt, Sicherung angelegt') }
  { const { fern, lap } = paar(); schreib(fern, 'a.txt', 'fern\n'); schreib(fern, U + 'x.meta', '1\n'); neu(fern); schreib(lap, 'a.txt', 'lap\n'); schreib(lap, U + 'x.meta', '2\n')
    const r = hole(lap); check(r.code === 1 && /dieselbe Datei geändert: a\.txt\. /.test(r.text) && lies(lap, 'a.txt') === 'lap\n' && lies(lap, U + 'x.meta') === '2\n' && sauber(lap), 'Echter Konflikt: Datei genannt, nichts verändert') }
  { const { lap } = paar(); git(lap, 'remote', 'set-url', 'origin', 'https://127.0.0.1:1/x.git')
    const r = hole(lap); check(r.code === 1 && /nicht erreichbar/.test(r.text), 'Offline wird genannt') }
} finally { rmSync(T, { recursive: true, force: true }) }
console.log(fail ? `${fail} FEHLER` : 'ALLES GRÜN'); process.exit(fail ? 1 : 0)
