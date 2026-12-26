// Bilder der Anzeigen ohne Unity: node bilder.cjs <Zielordner> [--nur=41,42] [--groesse=2560x1440] [--jpg]
// Übersetzt die echte Meridian.uss nach CSS (UI Toolkit = Flexbox), prüft jede Eigenschaft gegen die Liste von Unity 6.3 und fotografiert die Szenen aus Los.cs.
const { chromium } = require(process.env.PLAYWRIGHT || '/opt/node22/lib/node_modules/playwright'), fs = require('fs'), path = require('path'), { execFileSync } = require('child_process'), http = require('http')
const args = process.argv.slice(2), ziel = path.resolve(args[0]), opt = n => args.find(a => a.startsWith('--' + n + '='))?.split('=')[1]
const [B, H] = (opt('groesse') || '1920x1080').split('x').map(Number), mass = Math.pow(2, .5 * Math.log2(B / 1920) + .5 * Math.log2(H / 1080)), roh = path.join(ziel, 'roh')
const UI = path.resolve(__dirname, '../../GameCreationHub/Assets/Spiele/meridian/Resources/MeridianUI'), FERTIG = opt('szenen'), ENTWURF = process.env.ENTWURF || '/mnt/project-files/meridian/entwurf' // --szenen=<Ordner>: Szenen aus meridiantest-lauf, die szene.py nach <Ordner>/bild gezeichnet hat
const ERLAUBT = new Set('align-content align-items align-self all aspect-ratio background-color background-image background-position background-position-x background-position-y background-repeat background-size border-bottom-color border-bottom-left-radius border-bottom-right-radius border-bottom-width border-color border-left-color border-left-width border-radius border-right-color border-right-width border-top-color border-top-left-radius border-top-right-radius border-top-width border-width bottom color cursor display filter flex flex-basis flex-direction flex-grow flex-shrink flex-wrap font-size height justify-content left letter-spacing margin margin-bottom margin-left margin-right margin-top max-height max-width min-height min-width opacity overflow padding padding-bottom padding-left padding-right padding-top position right rotate scale text-overflow text-shadow top transform-origin transition transition-delay transition-duration transition-property transition-timing-function translate -unity-background-image-tint-color -unity-font-definition -unity-font-style -unity-paragraph-spacing -unity-slice-bottom -unity-slice-left -unity-slice-right -unity-slice-scale -unity-slice-top -unity-slice-type -unity-text-align -unity-text-generator -unity-text-outline-color -unity-text-outline-width visibility white-space width word-spacing'.split(' '))
const falsch = []
function css(uss) {
  return uss.replace(/\/\*[\s\S]*?\*\//g, '').replace(/([^{}]+)\{([^}]*)\}/g, (_, wer, was) => {
    if (/:(?!hover|active|focus|checked|disabled|enabled|root|selected)/.test(wer)) falsch.push('Auswahl ' + wer.trim())
    const l = []
    for (const z of was.split(';')) {
      const i = z.indexOf(':'); if (i < 0) { if (z.trim()) falsch.push(wer.trim() + ': ' + z.trim()); continue }
      const n = z.slice(0, i).trim(), w = z.slice(i + 1).trim()
      if (!ERLAUBT.has(n) && !n.startsWith('--')) falsch.push(wer.trim() + ' → ' + n)
      if (/calc|vh|vw|\bem\b|rem|!important/.test(w)) falsch.push(wer.trim() + ' → ' + n + ': ' + w)
      const u = w.match(/url\("(.*?)"\)/); if (u && !fs.existsSync(path.join(UI, u[1]))) falsch.push('Datei fehlt: ' + u[1])
      if (n === '-unity-font-definition') l.push(`font-family:'${u[1]}'`)
      else if (n === 'letter-spacing') l.push(`letter-spacing:${parseFloat(w) / 100}em`)
      else if (n === '-unity-background-image-tint-color') l.push(`--tint:${w}`)
      else if (n === '-unity-text-align') { const [v, h] = w.split('-'); l.push(`--v:${{ upper: 'flex-start', middle: 'center', lower: 'flex-end' }[v]}`, `text-align:${h}`) }
      else if (n.startsWith('-unity-slice-')) l.push(`--${n.slice(7)}:${w}`)
      else if (n === 'background-image') l.push(`background-image:${w.replace('url("', `url("/ui/`)}`)
      else l.push(`${n}:${w}`)
    }
    return wer + '{' + l.join(';') + '}\n'
  })
}
const uss = css(fs.readFileSync(path.join(UI, 'Meridian.uss'), 'utf8'))
const kopf = `<meta charset=utf8><style>${['MeridianText', 'MeridianFett', 'MeridianKursiv'].map(f => `@font-face{font-family:'${f}.ttf';src:url('/ui/${f}.ttf')}`).join('')}
@property --tint{syntax:'*';inherits:false}@property --slice-left{syntax:'*';inherits:false}@property --slice-scale{syntax:'*';inherits:false}@property --v{syntax:'*';inherits:true}
body{margin:0;overflow:hidden;background:#101820}#g{position:absolute;inset:0;background-size:cover;background-position:center}#p{position:absolute;left:0;top:0;width:${B / mass}px;height:${H / mass}px;zoom:${mass}}
.ve{box-sizing:border-box;display:flex;flex-direction:column;flex-shrink:1;min-width:0;min-height:0;position:relative;align-items:stretch;border:0 solid;background-size:100% 100%;background-repeat:no-repeat;background-position:center;margin:0;padding:0}
.label{justify-content:var(--v,flex-start)}.label>span{overflow:inherit;text-overflow:inherit;min-width:0}
*{transition:none!important}\n${uss}\n.ve.aus{display:none}i.t{position:absolute;inset:0;pointer-events:none}</style>`
// Läuft im Browser: 9-Felder-Rahmen und Einfärben nachstellen, danach Überlappungen und abgeschnittene Texte suchen
function nachstellen() {
  for (const v of document.querySelectorAll('.ve')) {
    const c = getComputedStyle(v), bild = c.backgroundImage, sl = parseFloat(c.getPropertyValue('--slice-left')), k = parseFloat(c.getPropertyValue('--slice-scale')) || 1, tint = c.getPropertyValue('--tint').trim()
    if (bild === 'none') continue
    if (sl > 0) { const w = [c.borderTopWidth, c.borderRightWidth, c.borderBottomWidth, c.borderLeftWidth]; const i = document.createElement('i'); i.className = 't'; i.style.cssText = `border:0 solid;border-image:${bild} ${sl} fill / ${sl * k}px stretch;z-index:-1`; v.style.backgroundImage = 'none'; if (c.zIndex === 'auto') v.style.zIndex = 0; v.prepend(i) }
    else if (tint && c.backgroundImage !== 'none') { const i = document.createElement('i'); i.className = 't'; i.style.cssText = `background:${bild} center/${c.backgroundSize} no-repeat;background-color:${tint};background-blend-mode:multiply;mask:${bild} center/${c.backgroundSize} no-repeat;z-index:-1`; v.style.backgroundImage = 'none'; if (c.zIndex === 'auto') v.style.zIndex = 0; v.prepend(i) }
  }
  const mel = [], sicht = v => { const r = v.getBoundingClientRect(); return r.width > 0 && r.height > 0 && getComputedStyle(v).visibility !== 'hidden' }
  for (const v of document.querySelectorAll('.label')) {
    if (!v.textContent.trim() || !sicht(v)) continue
    let o = 1; for (let q = v; q; q = q.parentElement) o *= +getComputedStyle(q).opacity; if (o < .05) continue
    const r = v.firstElementChild.getBoundingClientRect(), a = v.getBoundingClientRect(), t = v.textContent.slice(0, 30)
    if (v.closest('.marken') || v.closest('.chronikliste') || v.closest('.chronik.zu')) continue
    if (r.right > innerWidth + 1 || r.left < -1 || r.bottom > innerHeight + 1 || r.top < -1) mel.push('außerhalb: ' + t)
    if (v.firstElementChild.scrollWidth > v.clientWidth + 2 || r.width > a.width + 2) mel.push(`zu breit (${Math.round(Math.max(r.width, v.firstElementChild.scrollWidth) - a.width)} px): ` + t)
    if (r.height > a.height + 3) mel.push(`zu hoch (${Math.round(r.height - a.height)} px): ` + t)
    for (let q = v.parentElement; q && q.id !== 'p'; q = q.parentElement) { const z = q.getBoundingClientRect(); if (getComputedStyle(q).position === 'absolute' && z.width === 0) break; if (/blatt|zettel|bogeninhalt|tafel|platz|phase|knopf|seite/.test(q.className) && (r.right > z.right + 2 || r.left < z.left - 2 || r.bottom > z.bottom + 2 || r.top < z.top - 2)) { mel.push(`ragt aus .${q.className.split(' ').slice(1, 3).join('.')}: ` + t); break } }
    if (parseFloat(getComputedStyle(v).fontSize) < 20 && !/muenz/.test(v.className)) mel.push('zu klein: ' + t)
  }
  const kreis = [], z = Math.min(innerWidth / 1920, innerHeight / 1080)
  const tafeln = [...document.querySelectorAll('.lagetafel,.handtafel,.zieltafel,.geheimteil,.postentafel,.werkzeuge')].filter(sicht)
  for (let i = 0; i < tafeln.length; i++) for (let j = 0; j < i; j++) { const a = tafeln[i].getBoundingClientRect(), b = tafeln[j].getBoundingClientRect(), x = Math.min(a.right, b.right) - Math.max(a.left, b.left), y = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top); if (x > 30 * z && y > 26 * z) mel.push(`überlappt ${Math.round(y)} px: ${tafeln[i].className.slice(3)} / ${tafeln[j].className.slice(3)}`) }
  return [...new Set(mel)]
}
;(async () => {
  fs.rmSync(roh, { recursive: true, force: true }); fs.mkdirSync(roh, { recursive: true })
  if (FERTIG) { const n = fs.readdirSync(path.join(FERTIG, 'bild')).filter(f => f.endsWith('.jpg')).map(f => f.slice(0, -4)); for (const x of n) fs.copyFileSync(path.join(FERTIG, 'roh', x + '.html'), path.join(roh, x + '.html')); fs.writeFileSync(path.join(roh, 'szenen.txt'), n.map(x => x + ' ' + x).join('\n')) }
  else try { process.stdout.write(execFileSync('dotnet', ['run', '-c', 'Release', '--project', __dirname, '--', roh, String(B), String(H)], { encoding: 'utf8' })) } catch (e) { console.log(e.stdout || e.message); process.exitCode = 1 }
  for (const f of new Set(falsch)) { console.log('USS: ' + f); process.exitCode = 1 }
  // Eigener kleiner Server: Einfärben mit Masken erlaubt der Browser nicht bei file://
  const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url), f = u.startsWith('/ui/') ? path.join(UI, path.basename(u)) : u.startsWith('/entwurf/') ? path.join(FERTIG ? path.join(FERTIG, 'bild') : ENTWURF, path.basename(u)) : path.join(roh, 'seite.html'); if (!fs.existsSync(f)) { r.writeHead(404); return r.end() } r.writeHead(200, { 'content-type': { '.png': 'image/png', '.jpg': 'image/jpeg', '.ttf': 'font/ttf' }[path.extname(f)] || 'text/html; charset=utf-8' }); fs.createReadStream(f).pipe(r) })
  await new Promise(ok => srv.listen(0, '127.0.0.1', ok))
  const b = await chromium.launch(), p = await b.newPage({ viewport: { width: B, height: H } })
  for (const z of fs.readFileSync(path.join(roh, 'szenen.txt'), 'utf8').trim().split('\n')) {
    const [name, grund] = z.split(' '); if (opt('nur') && !opt('nur').split(',').some(n => name.startsWith(n))) continue
    const html = fs.readFileSync(path.join(roh, name + '.html'), 'utf8').replace(/url\('/g, `url('/ui/`)
    fs.writeFileSync(path.join(roh, 'seite.html'), `${kopf}<div id=g style="background-image:url('/entwurf/${grund}.jpg')"></div><div id=p>${html}</div>`)
    await p.goto('http://127.0.0.1:' + srv.address().port + '/', { waitUntil: 'networkidle' }); await p.evaluate(() => document.fonts.ready); const m = await p.evaluate(nachstellen)
    if (m.length) console.log(name + ':\n   ' + m.join('\n   '))
    await p.waitForLoadState('networkidle')
    await p.screenshot({ path: path.join(ziel, name + (args.includes('--jpg') ? '.jpg' : '.png')), ...(args.includes('--jpg') ? { type: 'jpeg', quality: 88 } : {}) })
  }
  await b.close(); srv.close(); fs.rmSync(roh, { recursive: true, force: true })
})()
