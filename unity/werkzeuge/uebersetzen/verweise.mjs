// Holt die öffentlichen Unity-Quellen in den Zwischenspeicher und baut daraus Verweise (DLLs nur mit den Deklarationen).
// Feste Stände, passend zu Unity 6000.3.31f1. Der Zwischenspeicher liegt außerhalb des Repos, hier wird nichts davon eingecheckt.
// Neue Unity-Version: Commits in QUELLEN und FUER ändern. Jede Änderung an dieser Datei baut die Verweise neu.
import { execFile, execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { existsSync, mkdirSync, readFileSync, readdirSync, renameSync, rmSync, writeFileSync } from 'node:fs'
import { availableParallelism, homedir } from 'node:os'
import { dirname, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

/// Wofür die Stände gelten; pruefe.mjs vergleicht das mit dem Projekt
export const FUER = { unity: '6000.3.31f1', pakete: { 'com.unity.inputsystem': '1.20.2', 'com.unity.render-pipelines.high-definition': '17.3.0' } }

const HDRP = 'Packages/com.unity.render-pipelines'
const QUELLEN = {
  unity: { von: 'Unity-Technologies/UnityCsReference', commit: '0805cef87007450e453f30919f7e219c3dd9e6b6' }, // 6000.3.31f1
  srp: { von: 'Unity-Technologies/Graphics', commit: '557f6ac22b948284f57ffae6a789751fd1f63620', nur: [HDRP + '.core', HDRP + '.high-definition', HDRP + '.high-definition-config'] }, // 6000.3/staging, 17.3.0
  eingabe: { von: 'Unity-Technologies/InputSystem', commit: 'bf15d65522cf536d58b3d10055c46f63dd6022ca', nur: ['Packages/com.unity.inputsystem'] }, // 1.20.2
  mathe: { von: 'Unity-Technologies/Unity.Mathematics', commit: 'f53664de3dad88869a91ef8ebdbecf356e1312d5', nur: ['src/Unity.Mathematics'] }, // 1.3.2
  // Diese drei gibt es öffentlich nur gespiegelt, Burst und UGUI nur in älteren Fassungen. Für die Deklarationen, die HDRP braucht, reicht das.
  sammlungen: { von: 'needle-mirror/com.unity.collections', commit: '6ac5e9710c1ef043c24bd3e9f3cf7011f539df2a', nur: ['Unity.Collections'] }, // 2.7.1
  burst: { von: 'needle-mirror/com.unity.burst', commit: 'baa5087bff28b5aadf39d727131a03a50045b192', nur: ['Runtime'] }, // 1.6.0-pre.2
  ugui: { von: 'needle-mirror/com.unity.ugui', commit: 'a601a2bf30161c47959231b627a8c40f64d69a68', nur: ['Runtime'] }, // 1.0.0
}

export const SPEICHER = process.env.UEBERSETZEN_SPEICHER || join(process.env.XDG_CACHE_HOME || join(homedir(), '.cache'), 'game-creation-hub', 'uebersetzen')

const reihe = (von, bis) => Array.from({ length: bis - von + 1 }, (_, i) => von + i)
const DEFINES = ['UNITY_6000', 'UNITY_6000_3', 'UNITY_6000_3_31', ...reihe(3, 6).map(m => `UNITY_5_${m}_OR_NEWER`), ...reihe(2017, 2023).flatMap(j => reihe(1, 4).map(m => `UNITY_${j}_${m}_OR_NEWER`)), ...reihe(0, 3).map(m => `UNITY_6000_${m}_OR_NEWER`),
  'UNITY_STANDALONE', 'UNITY_STANDALONE_LINUX', 'PLATFORM_STANDALONE', 'UNITY_64', 'UNITY_ASSERTIONS', 'ENABLE_INPUT_SYSTEM', 'ENABLE_MONO', 'ENABLE_AUDIO', 'ENABLE_PHYSICS', 'ENABLE_UNITYEVENTS', 'ENABLE_UNITY_COLLECTIONS_CHECKS',
  'NET_STANDARD', 'NET_STANDARD_2_0', 'NET_STANDARD_2_1', 'CSHARP_7_3_OR_NEWER', 'TRACE', 'DEBUG']
export const defines = editor => editor ? [...DEFINES, 'UNITY_EDITOR', 'UNITY_EDITOR_64', 'UNITY_EDITOR_LINUX'] : DEFINES

/// Alle .cs-Dateien wie Unity sie sieht: ohne Ordner und Dateien mit . am Anfang oder ~ am Ende
export function csDateien(ordner) {
  return readdirSync(ordner, { withFileTypes: true }).flatMap(e => e.name[0] === '.' || e.name.endsWith('~') ? [] : e.isDirectory() ? csDateien(join(ordner, e.name)) : e.name.endsWith('.cs') ? [join(ordner, e.name)] : [])
}

// ---------- Compiler: csc aus dem .NET-SDK direkt, ohne MSBuild und ohne NuGet ----------
let werkzeug
function compiler() {
  if (werkzeug) return werkzeug
  let sdks; try { sdks = execFileSync('dotnet', ['--list-sdks'], { encoding: 'utf8' }) } catch { throw Error('dotnet fehlt. Installieren: sudo apt-get install -y dotnet-sdk-8.0') }
  const [, version, ordner] = sdks.trim().split('\n').at(-1)?.match(/^(\S+) \[(.+)\]$/) ?? []
  const csc = ordner && join(ordner, version, 'Roslyn/bincore/csc.dll'); if (!csc || !existsSync(csc)) throw Error('Kein .NET-SDK gefunden. Installieren: sudo apt-get install -y dotnet-sdk-8.0')
  const std = join(ordner, '../packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1'); if (!existsSync(std)) throw Error(`${std} fehlt. Installieren: sudo apt-get install -y netstandard-targeting-pack-2.1`)
  return werkzeug = { csc, std: readdirSync(std).filter(f => f.endsWith('.dll')).map(f => join(std, f)) }
}

/// Übersetzt eine Assembly nach ziel. Erfolg nur, wenn der Compiler mit 0 endet UND die DLL wirklich da ist
export function uebersetze({ name, dateien, verweise, defs, ziel, sprache = '9.0', unsicher = false, nurDeklaration = false }) {
  if (!dateien.length) return Promise.resolve({ ok: false, meldungen: [], roh: 'keine einzige C#-Datei gefunden' })
  const { csc, std } = compiler(), dll = join(ziel, name + '.dll'), rsp = join(ziel, name + '.rsp'); mkdirSync(ziel, { recursive: true }); rmSync(dll, { force: true })
  writeFileSync(rsp, ['/nostdlib+', '/target:library', '/utf8output', '/deterministic', '/debug-', '/warn:4', '/nowarn:1701,1702', `/langversion:${sprache}`, unsicher ? '/unsafe+' : '/unsafe-', nurDeklaration ? '/refonly' : '',
    `/define:${defs.join(';')}`, `/out:"${dll}"`, ...[...std, ...verweise].map(v => `/r:"${v}"`), ...dateien.map(d => `"${d}"`)].filter(Boolean).join('\n'))
  return new Promise(fertig => execFile('dotnet', [csc, '/nologo', '/noconfig', '/preferreduilang:en', '@' + rsp], { maxBuffer: 1 << 28 }, (fehler, aus, err) => {
    const meldungen = [...new Set(aus.split('\n'))].map(z => z.match(/^(?:(.+?)\((\d+),(\d+)\): )?(error|warning) (CS\d+): (.*)$/)).filter(Boolean).map(([, datei, zeile, spalte, art, code, text]) => ({ datei, zeile, spalte, art, code, text }))
    fertig({ ok: !fehler && existsSync(dll) && !meldungen.some(m => m.art === 'error'), dll, meldungen, roh: (aus + err + (fehler && !aus && !err ? fehler.message : '')).trim() })
  }))
}

/// Arbeitet Aufgaben {name, nach: [namen], tun(ergebnisse)} der Reihe nach ab, höchstens drei gleichzeitig. Ist ein Vorgänger gescheitert, entfällt die Aufgabe
export async function abarbeiten(aufgaben) {
  const gleichzeitig = Math.max(1, Math.min(3, availableParallelism() - 1)), ergebnis = new Map(), offen = new Set(aufgaben), laeuft = new Set()
  while (offen.size || laeuft.size) {
    for (const a of offen) {
      const schuld = a.nach.find(n => ergebnis.has(n) && !ergebnis.get(n).ok); if (schuld) { ergebnis.set(a.name, { ok: false, wegen: ergebnis.get(schuld).wegen ?? schuld, meldungen: [] }); offen.delete(a); continue }
      if (laeuft.size >= gleichzeitig || !a.nach.every(n => ergebnis.has(n))) continue
      offen.delete(a); const p = a.tun(ergebnis).then(e => { ergebnis.set(a.name, e); laeuft.delete(p) }); laeuft.add(p)
    }
    if (laeuft.size) await Promise.race(laeuft); else if (offen.size && ![...offen].some(a => a.nach.every(n => ergebnis.has(n)) || a.nach.some(n => ergebnis.get(n)?.ok === false))) throw Error('Verweise im Kreis oder unbekannt: ' + [...offen].map(a => `${a.name} → ${a.nach.filter(n => !ergebnis.has(n)).join(', ')}`).join(' · '))
  }
  return ergebnis
}

// ---------- Quellen holen ----------
function hole(name, { von, commit, nur }) {
  const ziel = join(SPEICHER, 'quellen', `${name}-${commit.slice(0, 12)}`); if (existsSync(ziel)) return ziel
  console.log(`  hole ${von} ${commit.slice(0, 12)}`)
  const neu = `${ziel}.${process.pid}.neu`; rmSync(neu, { recursive: true, force: true }); mkdirSync(neu, { recursive: true })
  const git = (...a) => execFileSync('git', ['-C', neu, '-c', 'advice.detachedHead=false', '-c', 'core.hooksPath=/dev/null', ...a], { stdio: ['ignore', 'ignore', 'pipe'], env: { ...process.env, GIT_TERMINAL_PROMPT: '0', GIT_LFS_SKIP_SMUDGE: '1' } })
  const zaeh = (...a) => { for (let i = 1; ; i++) try { return git(...a) } catch (e) { if (i === 4) throw Error(`${von} ließ sich nicht holen: ${String(e.stderr || e.message).trim().split('\n').at(-1)}`); Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 2000 * 2 ** i) } }
  try {
    git('init', '-q'); git('remote', 'add', 'origin', `https://github.com/${von}`); if (nur) git('sparse-checkout', 'set', '--cone', ...nur)
    zaeh('fetch', '-q', '--depth', '1', ...(nur ? ['--filter=blob:none'] : []), 'origin', commit); zaeh('checkout', '-q', 'FETCH_HEAD'); rmSync(join(neu, '.git'), { recursive: true, force: true })
    if (!existsSync(ziel)) renameSync(neu, ziel)
  } finally { rmSync(neu, { recursive: true, force: true }) }
  return ziel
}

// ---------- Verweise bauen ----------
/// Liefert den Ordner mit ed/ (Editor) und pl/ (fertiges Programm)
export async function verweise() {
  const kennung = createHash('sha256').update(readFileSync(fileURLToPath(import.meta.url))).digest('hex').slice(0, 12), ziel = join(SPEICHER, 'verweise-' + kennung); if (existsSync(ziel)) return ziel
  compiler(); console.log(`Einmalig: Unity-Quellen holen und Verweise bauen (${SPEICHER})`)
  const Q = Object.fromEntries(Object.entries(QUELLEN).map(([n, q]) => [n, hole(n, q)])), neu = `${ziel}.${process.pid}.neu`; mkdirSync(neu, { recursive: true })
  try {
    // Unity liefert viele einzelne DLLs, hier ist es eine; HDRP-Core braucht dafür Zugriff auf deren interne Teile
    const intern = join(neu, 'intern.cs'); writeFileSync(intern, 'using System.Runtime.CompilerServices;[assembly:InternalsVisibleTo("Unity.RenderPipelines.Core.Runtime")]')
    // ConvertUIToolkitPointerId gibt es in der älteren UGUI-Fassung noch nicht zum Überschreiben
    const eingabe = join(Q.eingabe, 'Packages/com.unity.inputsystem/InputSystem'), modul = join(eingabe, 'Runtime/Plugins/UI/InputSystemUIInputModule.cs'), alt = 'public override int ConvertUIToolkitPointerId', text = readFileSync(modul, 'utf8'); if (!text.includes(alt)) throw Error('Anpassung an InputSystemUIInputModule.cs passt nicht mehr')
    const modulNeu = join(neu, 'InputSystemUIInputModule.cs'); writeFileSync(modulNeu, text.replace(alt, 'public int ConvertUIToolkitPointerId'))

    const plan = [], dazu = (ort, name, dateien, nach, extra = {}) => plan.push({ name: `${ort}/${name}`, nach, tun: async e => {
      const r = await uebersetze({ name, dateien, ziel: join(neu, ort), nurDeklaration: true, unsicher: true, defs: [...defines(ort !== 'pl'), ...extra.defs ?? []], ...extra.ganz, verweise: [...nach.map(n => e.get(n).dll), ...extra.dlls ?? []] })
      console.log(`  ${r.ok ? 'gebaut' : 'FEHLER'} ${ort}/${name}`); return r } })

    const U = Q.unity, cecil = ['', '.Pdb', '.Mdb', '.Rocks'].map(t => join(U, `External/Unity.Cecil/builds/lib/net40/Unity.Cecil${t}.dll`)), json = join(U, 'External/Newtonsoft.Json/Bin/netstandard2.0/Newtonsoft.Json.dll')
    const projekt = n => { const datei = join(U, 'Projects/CSharp', n + '.csproj'), x = readFileSync(datei, 'utf8').replaceAll('&amp;', '&'); return { dateien: [intern, ...[...x.matchAll(/<Compile Include="([^"]+)"/g)].map(m => resolve(dirname(datei), m[1].replaceAll('\\', '/')))], defs: x.match(/<DefineConstants>([^<]*)</)[1].split(';').filter(d => !d.startsWith('$')) } }
    const E = projekt('UnityEngine'), D = projekt('UnityEditor'), S = '10.0'
    dazu('pl', 'UnityEngine', E.dateien, [], { ganz: { defs: E.defs.filter(d => d !== 'UNITY_EDITOR'), sprache: S } }); dazu('ed', 'UnityEngine', E.dateien, [], { ganz: { defs: E.defs, sprache: S } })
    const daten = (n, nach) => dazu('hilfe', n, csDateien(join(U, 'Editor/IncrementalBuildPipeline', n)), nach, { ganz: { sprache: S } })
    daten('BeeBuildProgramCommon.Data', []); daten('PlayerBuildProgramLibrary.Data', ['hilfe/BeeBuildProgramCommon.Data']); daten('ScriptCompilationBuildProgram.Data', ['hilfe/BeeBuildProgramCommon.Data'])
    dazu('hilfe', 'Unity.CecilTools', csDateien(join(U, 'Tools/Unity.CecilTools')), [], { dlls: cecil, ganz: { sprache: S } }); dazu('hilfe', 'Unity.SerializationLogic', csDateien(join(U, 'Tools/Unity.SerializationLogic')), ['hilfe/Unity.CecilTools'], { dlls: cecil, ganz: { sprache: S } })
    dazu('ed', 'UnityEditor', D.dateien, ['ed/UnityEngine', ...['BeeBuildProgramCommon.Data', 'PlayerBuildProgramLibrary.Data', 'ScriptCompilationBuildProgram.Data', 'Unity.CecilTools', 'Unity.SerializationLogic'].map(n => 'hilfe/' + n)], { ganz: { defs: D.defs, sprache: S }, dlls: [cecil[0], json,
      ...['artifacts/Stevedore/unity-compiler-win-x64_5471/Unity.CompilationPipeline.Common/Unity.CompilationPipeline.Common.dll', 'External/ExCSS/builds/builds/lib/netstandard2.0/ExCSS.Unity.dll', 'Tools/Bee/build/Distribution/BeeDriver2/Bee.BeeDriver2.dll', 'Tools/Bee/build/Distribution/BeeDriver2/Bee.BinLog.dll', 'Tools/Bee/build/Distribution/BeeTinyProfiler2/Bee.TinyProfiler2.dll', 'External/NetStandardExtensions/System.CodeDom.dll'].map(f => join(U, f))] })

    const P = join(Q.srp, HDRP), unsafe = join(Q.burst, 'Unity.Burst.Unsafe.dll')
    for (const ort of ['ed', 'pl']) {
      const kern = ort === 'ed' ? ['ed/UnityEngine', 'ed/UnityEditor'] : ['pl/UnityEngine'], paket = (name, ordner, nach, extra = {}, ohne = () => false) => dazu(ort, name, ordner.flatMap(csDateien).filter(d => !ohne(d)), [...kern, ...nach.map(n => `${ort}/${n}`)], extra)
      paket('Unity.Mathematics', [join(Q.mathe, 'src/Unity.Mathematics')], [], {}, d => /\/Unity\.Mathematics\/(Editor|.*Tests.*)\//.test(d))
      paket('Unity.Burst', [join(Q.burst, 'Runtime')], [], { dlls: [unsafe] }); paket('Unity.Collections', [join(Q.sammlungen, 'Unity.Collections')], ['Unity.Mathematics', 'Unity.Burst'], { dlls: [unsafe] })
      paket('UnityEngine.UI', [join(Q.ugui, 'Runtime')], [], { defs: ['PACKAGE_PHYSICS', 'PACKAGE_PHYSICS2D', 'PACKAGE_ANIMATION', 'PACKAGE_TILEMAP'] })
      dazu(ort, 'Unity.InputSystem', [modulNeu, ...csDateien(eingabe).filter(d => d !== modul && !d.includes('/InputForUI/') && !d.endsWith('/InputSystemUIInputModuleEditor.cs'))], [...kern, ort + '/UnityEngine.UI'], { defs: ['UNITY_INPUT_SYSTEM_ENABLE_UI', 'UNITY_INPUT_SYSTEM_ENABLE_PHYSICS', 'UNITY_INPUT_SYSTEM_ENABLE_PHYSICS2D', 'HAS_SET_LOCAL_POSITION_AND_ROTATION'] })
      const basis = ['Unity.Mathematics', 'Unity.Burst', 'Unity.Collections', 'UnityEngine.UI'], R = 'Unity.RenderPipelines.'
      paket(R + 'Core.Runtime', [P + '.core/Runtime', P + '.core/Runtime-PrivateShared', P + '.core/ShaderLibrary'], [...basis, 'Unity.InputSystem'], { defs: ['ENABLE_INPUT_SYSTEM_PACKAGE'] }); paket(R + 'HighDefinition.Config.Runtime', [P + '.high-definition-config/Runtime'], [...basis, R + 'Core.Runtime'])
      paket(R + 'HighDefinition.Runtime', [P + '.high-definition/Runtime'], [...basis, R + 'Core.Runtime', R + 'HighDefinition.Config.Runtime'], { defs: ['HDRP_1_OR_NEWER', 'REFLECTION_PROBE_UPDATE_CACHED_DATA_AVAILABLE', 'ENABLE_MATHEMATICS_1_2_1', 'ENABLE_BURST_1_5_0_OR_NEWER'] }, d => d.includes('/VFXGraph/Utility/'))
    }
    const schlecht = [...await abarbeiten(plan)].filter(([, r]) => !r.ok && !r.wegen)
    if (schlecht.length) throw Error('Verweise lassen sich nicht bauen:\n' + schlecht.map(([n, r]) => `${n}: ` + (r.meldungen.filter(m => m.art === 'error').slice(0, 5).map(m => `\n  ${m.datei ?? ''}:${m.zeile ?? ''} ${m.code} ${m.text}`).join('') || r.roh.slice(-500))).join('\n'))
    for (const ort of ['ed', 'pl']) writeFileSync(join(neu, ort, 'Newtonsoft.Json.dll'), readFileSync(json)); rmSync(join(neu, 'hilfe'), { recursive: true })
    if (!existsSync(ziel)) renameSync(neu, ziel)
  } finally { rmSync(neu, { recursive: true, force: true }) }
  return ziel
}
