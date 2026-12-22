// Selbsttest: Hub headless laden (WebGL2/SwiftShader), fahren, schießen, Foto machen.
import { createServer } from 'node:http'
import { readFileSync, existsSync } from 'node:fs'
import { makeGlb, makeWorldGlb, makeHdr } from '../fixtures/asset-server.mjs'
import { zeige, BEREICHE } from '../fixtures/bereiche.mjs'
import { join, extname } from 'node:path'
import { createRequire } from 'node:module'
const require = createRequire(import.meta.url)
const { chromium } = require('playwright')
const root = 'dist/hub', types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.glb': 'model/gltf-binary', '.jpg': 'image/jpeg', '.json': 'application/json', '.hdr': 'application/octet-stream' }
// Test-Dateien (Modell für loadModel, Welt, Himmel, Boden) liegen nur im Speicher des Test-Servers, nicht in dist/hub:
// so können zwei Teile dieses Tests gleichzeitig laufen, ohne sich die Dateien wegzulöschen.
const VIRT = new Map()
VIRT.set('dist/hub/games/dreckflug-mx/assets/__test__/model.glb', makeGlb())
for (const g of ['schrott-derby', 'dreckflug-mx']) { const a = `dist/hub/games/${g}/assets`; VIRT.set(`${a}/__welt__/model.glb`, makeWorldGlb()); VIRT.set(`${a}/__himmel__/sky.hdr`, makeHdr(256, 128)) }
const srv = createServer((q, s) => { const f = join(root, decodeURIComponent(q.url.split('?')[0].split('#')[0]).replace(/^\/$/, '/index.html')); const v = VIRT.get(f); if (!v && !existsSync(f)) { s.writeHead(404); return s.end() } s.writeHead(200, { 'content-type': types[extname(f)] || 'application/octet-stream' }); s.end(v || readFileSync(f)) }).listen(0)
const url = `http://127.0.0.1:${srv.address().port}/index.html`
// --expose-gc: die Stil-Schleifen räumen nach jeder Kombination auf (gibt Grafik-Speicher früher frei)
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--js-flags=--expose-gc'] })
let fail = 0
const check = (ok, msg) => { console.log(ok ? 'OK  ' : 'FAIL', msg); if (!ok) fail++ }
// Kontrast (WCAG) zweier berechneter Farben 'rgb(…)' – läuft im Browser
const CONTRAST = `window.__contrast = (a, b) => { const L = c => { const [r, g, bl] = c.match(/[\\d.]+/g).slice(0, 3).map(x => { x /= 255; return x <= 0.03928 ? x / 12.92 : ((x + 0.055) / 1.055) ** 2.4 }); return 0.2126 * r + 0.7152 * g + 0.0722 * bl }; const [x, y] = [L(a), L(b)].sort((p, q) => q - p); return (x + 0.05) / (y + 0.05) }`
// Inspektor-Optik prüfen (hell und dunkel): Schalter-Umriss, Geändert-Strich, Suchtext lesbar, gesperrte Hauptaktion nicht ausgewaschen
async function looks(page, scheme) {
  await page.evaluate(CONTRAST)
  const r = await page.evaluate(() => {
    const C = window.__contrast, side = document.getElementById('side'), bg = getComputedStyle(side).backgroundColor
    const sw = document.querySelector('#view .switch[aria-checked=false]'), field = getComputedStyle(document.querySelector('.finder')).backgroundColor
    const row = document.querySelector('#tune .trow'); row.classList.add('changed'); const mk = getComputedStyle(row.querySelector('.mk')); const mark = { c: C(mk.backgroundColor, bg), w: parseFloat(mk.width), h: parseFloat(mk.height) }; row.classList.remove('changed')
    const give = document.getElementById('tuneClaude'), gs = getComputedStyle(give)
    return { sw: C(getComputedStyle(sw).borderTopColor, bg), swW: getComputedStyle(sw).borderTopWidth, mark, ph: C(getComputedStyle(document.getElementById('setSearch'), '::placeholder').color, field), give: { dis: give.disabled, op: gs.opacity, txt: C(gs.color, bg) }, head: getComputedStyle(document.querySelector('.tg-head')).backgroundColor }
  })
  check(r.sw >= 3 && r.swW === '1px', `${scheme}: Schalter „aus“ hat sichtbaren Umriss (Kontrast ${r.sw.toFixed(2)}:1)`)
  check(r.mark.c >= 3 && r.mark.w >= 2 && r.mark.h >= 14, `${scheme}: Geändert-Strich gut sichtbar (${r.mark.w}×${r.mark.h} px, ${r.mark.c.toFixed(2)}:1)`)
  check(r.ph >= 4.5, `${scheme}: Suchtext „Einstellung suchen“ lesbar (${r.ph.toFixed(2)}:1)`)
  check(r.give.dis && r.give.op === '1' && r.give.txt >= 4.5, `${scheme}: „An Claude geben“ ohne Änderung ruhig, nicht ausgewaschen (${JSON.stringify(r.give)})`)
  check(/^rgb\(/.test(r.head), `${scheme}: Gruppenkopf deckend (${r.head})`)
}
{
  // Boden-Bilder wie von Poly Haven/ambientCG: Asphalt mit Flecken und Linien, flache Normal-Map, Rauheit
  const pg = await browser.newPage()
  const jpgs = await pg.evaluate(() => {
    const make = (draw, n = 256) => { const c = document.createElement('canvas'); c.width = c.height = n; draw(c.getContext('2d'), n); return c.toDataURL('image/jpeg', 0.85).split(',')[1] }
    let s = 7; const r = () => (s = (s * 16807) % 2147483647) / 2147483647
    return {
      color: make((g, n) => {
        g.fillStyle = '#4b4d4f'; g.fillRect(0, 0, n, n)
        for (let i = 0; i < 9000; i++) { const v = 50 + r() * 70 | 0; g.fillStyle = `rgba(${v},${v},${v + 3},.6)`; g.fillRect(r() * n, r() * n, 1 + r() * 2, 1 + r() * 2) }
        for (let i = 0; i < 14; i++) { g.fillStyle = `rgba(20,20,22,${0.1 + r() * 0.15})`; g.beginPath(); g.ellipse(r() * n, r() * n, 8 + r() * 30, 5 + r() * 18, r() * 3, 0, 7); g.fill() }
        g.strokeStyle = 'rgba(235,235,225,.85)'; g.lineWidth = 6; g.setLineDash([40, 24]); g.beginPath(); g.moveTo(n / 2, 0); g.lineTo(n / 2, n); g.stroke()
      }),
      normal: make((g, n) => { g.fillStyle = 'rgb(128,128,255)'; g.fillRect(0, 0, n, n) }, 64),
      rough: make((g, n) => { g.fillStyle = 'rgb(210,210,210)'; g.fillRect(0, 0, n, n) }, 64),
    }
  })
  for (const g of ['schrott-derby', 'dreckflug-mx']) {
    const d = `dist/hub/games/${g}/assets/__boden__`
    for (const [k, b64] of Object.entries(jpgs)) VIRT.set(`${d}/${k}.jpg`, Buffer.from(b64, 'base64'))
    VIRT.set(`${d}/herkunft.json`, Buffer.from(JSON.stringify({ name: 'Test-Asphalt', kind: 'ground', maps: ['color', 'normal', 'rough'] })))
  }
  await pg.close()
}
// Zwei etwa gleich lange Teile (tools/check.mjs lässt sie gleichzeitig laufen): HUB_TEIL=1 oder 2, ohne = alles
const TEIL2 = /^(Stile |Kino-Grafik|Fotomodus|Motocross Boden|Derby auf Modell-Welt|Welt-Datei fehlt)/
async function run(name, opts, hash, fn, spiel = 'schrott-derby', allowErr = null) {
  if (process.env.ONLY && !new RegExp(process.env.ONLY).test(name)) return // z. B. ONLY=Kino node tests/e2e/hub.mjs
  if (process.env.HUB_TEIL && (process.env.HUB_TEIL === '2') !== TEIL2.test(name)) return
  const t0 = Date.now()
  const ctx = await browser.newContext(opts); const page = await ctx.newPage()
  // Hintergrund-Schleife nur alle PACE ms malen (HUB_PACE=0 schaltet das ab)
  const pace = +(process.env.HUB_PACE ?? 200); if (pace) await page.addInitScript(p => { window.__hubPace = p }, pace)
  // GPU-Hinweis (SwiftShader = Software) nur im eigenen Test zeigen, sonst verdeckt er die Fotos
  await page.addInitScript(([k, gb]) => { try { sessionStorage.setItem('sw-play',k); localStorage.setItem('spielwerk-spiel', k); if (!gb) localStorage.setItem('spielwerk-gpu-hinweis', '"aus"') } catch { } }, [spiel, /GPU-Hinweis/.test(name)])
  const errors = []; page.on('pageerror', e => errors.push(String(e))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  await page.route('https://fonts.googleapis.com/**', r => r.abort())
  await page.goto(url + hash)
  try { await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 60000 }) } catch { }
  const err = await page.evaluate(() => window.__hub?.error)
  check(!err, `${name}: startet ohne Fehler ${err ? err.slice(0, 300) : ''}`)
  // Erstes Bild abwarten (die gebremste Hintergrund-Schleife malt erst nach bis zu HUB_PACE ms)
  if (!err) await page.waitForFunction(() => window.__hub.post().effects.length > 0, null, { timeout: 20000 }).catch(() => { })
  if (!err) await fn(page)
  const left = errors.filter(e => !/fonts|ERR_FAILED/.test(e) && !(allowErr && allowErr.test(e)))
  check(left.length === 0, `${name}: keine Seitenfehler ${left.slice(0, 3).join(' | ').slice(0, 400)}`)
  await ctx.close()
  console.log(`ZEIT ${name}: ${((Date.now() - t0) / 1000).toFixed(1)} s`)
}
await run('Desktop WebGL', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const b = await page.evaluate(() => window.__hub.backend); check(b === 'webgl2', `Backend ist webgl2 (${b})`)
  const gr = await page.evaluate(() => window.__hub.game().world().ground); check(/library\/stadt\/asphalt_alt\/$/.test(gr || ''), `Derby: Arena-Boden aus der Bibliothek (${gr})`)
  await page.evaluate(() => window.__hub.live.apply('ground', 'lib:beton_roh'))
  const gr2 = await page.evaluate(() => window.__hub.game().world().ground); check(/beton_roh/.test(gr2 || ''), `Derby: lib:beton_roh live angewendet (${gr2})`)
  await page.evaluate(() => window.__hub.live.revert('ground', 'ground'))
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 5, `Auto fährt (${d.toFixed(1)} m in 3 s)`)
  const e0 = await page.evaluate(() => window.__hub.game().g.enemies().length); check(e0 >= 2, `Gegner da (${e0})`)
  await page.evaluate(() => window.__hub.stepFrames(240, { throttle: 0.6, steer: 0.4, fire: true, alt: true }))
  const st = await page.evaluate(() => ({ s: window.__hub.state(), wave: window.__hub.game().g.wave }))
  check(st.s.player.ammo['weapon/rocket-pod'] < 10, `Raketen verschossen (${st.s.player.ammo['weapon/rocket-pod']} übrig)`)
  // Hooks: g.add setzt eigene Teile in die Welt (Tor mit festen Pfosten), Material folgt dem Stil
  await page.evaluate(() => { const g = window.__hub.game().g; window.__gate = g.add(g.build.gate(12, 4.5), { x: 30, z: 30, yaw: 0, solid: true }); window.__hub.stepFrames(1) })
  const gate = await page.evaluate(() => {
    const G = window.__hub.game(), g = G.g, o = window.__gate, b = o.userData.banner
    const post = G.world().surface(36, 30), mid = G.world().surface(30, 30)
    G.setStyle('realistic'); const m0 = b.material.type; G.setStyle('toon'); const m1 = b.material.type; G.setStyle('realistic')
    const r = { inScene: o.parent === g.scene, post: post?.y, mid: mid?.y, m0, m1 }; g.remove(o); return r
  })
  check(gate.inScene && gate.post > 4 && gate.mid > 4 && gate.m0 !== 'MeshBasicMaterial' && gate.m1 !== gate.m0, `g.add: Tor steht, Pfosten fest, Stilwechsel färbt mit (${JSON.stringify(gate)})`)
  const fixed = await page.evaluate(() => { const G = window.__hub.game(), g = G.g, o = g.add(g.build.ramp(4, 4, 1), { x: -30, z: 30, solid: true }); window.__hub.stepFrames(1); const y0 = G.world().surface(-30, 30)?.y; g.remove(o); window.__hub.stepFrames(1); return { gone: !o.parent, y0, y: G.world().surface(-30, 30)?.y } })
  check(fixed.gone && fixed.y0 > 0.3 && fixed.y < 0.2, `g.remove nimmt Teil + Kollision raus (${JSON.stringify(fixed)})`)
  for (const s of ['realistic', 'lowpoly', 'toon']) { await page.evaluate(s => window.__hub.game().setStyle(s), s); await page.evaluate(() => window.__hub.stepFrames(2)); await page.screenshot({ path: `dist/shot-${s}.png` }) }
  await page.evaluate(() => window.__hub.game().setCamera('topdown')); await page.evaluate(() => window.__hub.stepFrames(30)); await page.screenshot({ path: 'dist/shot-topdown.png' })
  // Bild ist nicht leer
  const px = await page.evaluate(() => { window.__hub.stepFrames(1); const c = document.createElement('canvas'), s = document.getElementById('c'); c.width = 64; c.height = 36; const g = c.getContext('2d'); g.drawImage(s, 0, 0, 64, 36); const d = g.getImageData(0, 0, 64, 36).data; const set = new Set(); for (let i = 0; i < d.length; i += 4) set.add(d[i] >> 4 << 8 | d[i + 1] >> 4 << 4 | d[i + 2] >> 4); return set.size })
  check(px > 20, `Bild hat Inhalt (${px} Farbtöne)`)
  // Lange Simulation: Spiel läuft stabil durch, Wellen gehen weiter oder Spieler stirbt sauber
  await page.evaluate(() => { const h = window.__hub; for (let i = 0; i < 20; i++) h.stepFrames(120, { throttle: 1, steer: Math.sin(i) * 0.6, fire: true, alt: i % 3 === 0 }) })
  const end = await page.evaluate(() => ({ wave: window.__hub.game().g.wave, over: window.__hub.game().g.over, score: window.__hub.game().g.score, hp: window.__hub.state().player.hp }))
  check(end.score > 0 || end.over, `Bot macht Punkte oder stirbt sauber (${JSON.stringify(end)})`)
  // Werte-Regler: Motor-Leistung ändert das Fahrverhalten des Spielers, Gegner bleiben gleich
  check(await page.locator('#pv-werte .trow').count() >= 8, 'Schrott-Derby: Werte-Regler da')
  await zeige(page, 'tab-werte')
  await page.fill('.trow[data-key="player.car.engine"] input.num', '400'); await page.press('.trow[data-key="player.car.engine"] input.num', 'Enter')
  const eng = await page.evaluate(() => ({ p: window.__hub.game().player().car.handling.engine, e: window.__hub.game().g.enemies().map(x => x.car.handling.engine) }))
  check(eng.p === 4000 && eng.e.every(x => x !== 4000), `Motor-Regler wirkt nur auf Spieler (${JSON.stringify(eng)})`)
  await page.click('.trow[data-key="weaponStats.weapon/roof-mg.dmg"] .num'); await page.keyboard.press('Control+A'); await page.keyboard.type('20'); await page.keyboard.press('Enter')
  check(await page.evaluate(() => window.__hub.spec().weaponStats['weapon/roof-mg'].dmg) === 20, 'MG-Schaden-Regler setzt Wert')
  check(/2 Werte geändert/.test(await page.textContent('#tuneCount')), 'Fußzeile zählt Änderungen')
  await page.click('#tuneReset')
  check(await page.evaluate(() => window.__hub.game().player().car.handling.engine) === 2600, 'Alle zurücksetzen stellt Standard wieder her')
  // Ansicht: Spieltempo, Pause, Neustart
  await zeige(page, 'tab-ansicht')
  const tiles = await page.locator('#styles').evaluate(e => ({ role: e.getAttribute('role'), n: e.querySelectorAll('[role=radio]').length, on: e.querySelector('[aria-checked=true]')?.dataset.k, row: e.closest('.trow').dataset.key, tab: [...e.querySelectorAll('[role=radio]')].filter(b => b.tabIndex === 0).length, sw: getComputedStyle(e.querySelector('[data-k=neon] .thumb')).backgroundImage }))
  check(tiles.role === 'radiogroup' && tiles.n >= 10 && tiles.on === 'toon' && tiles.row === 'style' && tiles.tab === 1 && /gradient/.test(tiles.sw), `Ansicht: Art-Style als Bild-Auswahl mit ${tiles.n} Kacheln (${JSON.stringify(tiles)})`)
  await page.focus('#styles [aria-checked=true]'); await page.keyboard.press('ArrowRight')
  check(await page.evaluate(() => window.__hub.game().style) === 'comic' && await page.evaluate(() => document.activeElement?.dataset.k) === 'comic', 'Art-Style-Kacheln: Pfeiltaste wählt den nächsten Stil (Tastatur)')
  await page.keyboard.press('ArrowLeft'); check(await page.evaluate(() => window.__hub.game().style) === 'toon', 'Art-Style-Kacheln: Pfeil links zurück')
  await page.click('#pauseBtn'); check(await page.evaluate(() => window.__hub.game().g.paused) === true, 'Pause-Knopf pausiert')
  await page.click('#pauseBtn'); await page.click('#restartBtn'); await page.waitForTimeout(300)
  check(await page.evaluate(() => window.__hub.game().g.score === 0 && !window.__hub.game().g.paused), 'Neustart-Knopf startet neu')
})
// ---------- Werkstatt-Inspektor: Zahlenfeld, Suche, Voreinstellungen, A/B, Grafik-Details, Kamera, Ton, Tasten ----------
await run('Werkstatt-Inspektor', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const eng = () => page.evaluate(() => window.__hub.game().player().car.handling.engine)
  const F = '.trow[data-key="player.car.engine"] .field'
  await looks(page, 'Hell')
  await zeige(page, 'tab-werte')
  // Ziehen am Feld (Blender-Stil): rechts = mehr, Shift = feiner; Doppelklick = Standard
  const box = await page.locator(F).boundingBox()
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2); await page.mouse.down(); await page.mouse.move(box.x + box.width / 2 + 30, box.y + box.height / 2, { steps: 6 }); await page.mouse.up()
  const e1 = await eng()
  check(e1 > 2600 && await page.evaluate(() => document.activeElement?.classList.contains('num')) === false, `Ziehen am Wertfeld erhöht Motor (2600 → ${e1}), ohne Tippmodus`)
  await page.keyboard.down('Shift'); await page.mouse.move(box.x + 20, box.y + box.height / 2); await page.mouse.down(); await page.mouse.move(box.x + 50, box.y + box.height / 2, { steps: 6 }); await page.mouse.up(); await page.keyboard.up('Shift')
  const e2 = await eng()
  check(e2 > e1 && e2 - e1 < (e1 - 2600) / 3, `Shift-Ziehen ist feiner (+${e2 - e1} statt +${e1 - 2600})`)
  check(await page.locator('.trow[data-key="player.car.engine"]').evaluate(e => e.classList.contains('changed')) && await page.isVisible('.trow[data-key="player.car.engine"] .rst'), 'Geänderte Zeile: Punkt + Zurücksetzen-Pfeil')
  await page.dblclick(F)
  check(await eng() === 2600, 'Doppelklick aufs Feld = Standard')
  // Klick = Tippen, Pfeiltasten: 1 Schritt, Strg = 10 Schritte
  await page.click(F); check(await page.evaluate(() => document.activeElement?.closest('.trow')?.dataset.key) === 'player.car.engine', 'Klick ohne Ziehen öffnet das Tippfeld')
  await page.keyboard.press('ArrowUp'); check(await eng() === 2650, `Pfeil hoch = 1 Schritt (${await eng()})`)
  await page.keyboard.press('Control+ArrowUp'); check(await eng() === 3150, `Strg+Pfeil = 10 Schritte (${await eng()})`)
  check(await page.getAttribute('.trow[data-key="player.car.engine"] input.num', 'aria-valuetext') === '315 PS', 'Feld meldet Wert mit Einheit (aria-valuetext)')
  await page.keyboard.press('Escape')
  // Getippter Wert außerhalb des Bereichs: Feld zeigt nach Enter sofort den wirklich gesetzten Wert (Fokus bleibt)
  const EN = '.trow[data-key="player.car.engine"] input.num'
  const lim = await page.evaluate(() => { const r = window.__hub.tune().rows.find(x => x.key === 'player.car.engine'); return [r.min, r.max] })
  for (const [typed, want] of [['-5', lim[0]], ['1e9', lim[1]]]) {
    await page.fill(EN, typed); await page.press(EN, 'Enter')
    const st = await page.evaluate(EN => ({ v: document.querySelector(EN).value, focus: document.activeElement === document.querySelector(EN) }), EN)
    check(await eng() === want && st.v === String(want / 10) && st.focus, `„${typed}“ + Enter: begrenzt auf ${want / 10} PS, Feld zeigt ${st.v}`)
  }
  await page.fill(EN, '315'); await page.press(EN, 'Enter'); await page.keyboard.press('Escape')
  // Neustart-Schild statt Pfeil: Pfeile heißen nur „zurücksetzen“, Neustart-Knopf hat eigenes Zeichen
  const tags = await page.evaluate(() => { const t = document.querySelector('.trow[data-key="player.handling"] .tag'), rs = document.querySelector('.trow .rst svg').innerHTML, rb = document.querySelector('#restartBtn svg').innerHTML; return { txt: t?.textContent, svg: !!t?.querySelector('svg'), diff: rs !== rb } })
  check(tags.txt === 'Neustart' && !tags.svg && tags.diff, `„Wirkt erst nach Neustart“ als Text-Schild, Neustart-Knopf ≠ Zurücksetzen-Pfeil (${JSON.stringify(tags)})`)
  check(await page.evaluate(() => [...document.querySelectorAll('#tune .tl-t')].every(e => e.title === e.textContent)), 'Jeder Name hat einen Tooltip (falls gekürzt)')
  // Lange Namen brechen um statt „…“: kein Name in Werte/Ansicht ist abgeschnitten
  const cut = await page.evaluate(() => [...document.querySelectorAll('#tune .tl-t, #view .tl-t')].filter(e => e.offsetParent && (e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1)).map(e => e.title))
  check(!cut.length, `Kein Name abgeschnitten (${cut.join(', ') || 'alle ganz'})`)
  // Rechte Kanten: Felder, Suche, Werkzeugleiste und Fußzeile enden gleich weit rechts
  const edges = await page.evaluate(() => ['.trow[data-key="player.car.engine"] .field', '.finder', '#tuneBar .ptool', '.trow[data-key="player.handling"] .seg', '#tuneClaude'].map(q => Math.round(document.querySelector(q).getBoundingClientRect().right)))
  check(Math.max(...edges) - Math.min(...edges) <= 1, `Rechte Kanten bündig (${edges.join(', ')})`)
  check(await page.isHidden('.gtitle'), 'Am Rechner kein doppelter Spielname in der Kopfzeile')
  // Voreinstellungen: speichern, Standard laden, eigene laden, löschen
  await page.click('#presetSave'); await page.fill('#presetName', 'Rakete'); await page.press('#presetName', 'Enter')
  const ps = await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-presets:schrott-derby')))
  check(ps?.length === 1 && ps[0].name === 'Rakete' && ps[0].v['player.car.engine'] === 3150, `Voreinstellung gespeichert (${JSON.stringify(ps?.map(p => p.name))})`)
  check(await page.evaluate(() => document.getElementById('presetSel').selectedOptions[0].textContent) === 'Rakete', 'Auswahl zeigt die passende Voreinstellung')
  await page.selectOption('#presetSel', ''); check(await eng() === 2600 && /Alles Standard/.test(await page.textContent('#tuneCount')), 'Standard laden setzt alles zurück')
  await page.selectOption('#presetSel', 'p:Rakete'); check(await eng() === 3150, 'Eigene Voreinstellung laden')
  // Speichern bei gewählter Voreinstellung: Name steht schon da und ist markiert (Tippen ersetzt ihn, Enter überschreibt)
  await page.click('#presetSave')
  const pre = await page.evaluate(() => { const i = document.getElementById('presetName'); return { v: i.value, sel: i.selectionEnd - i.selectionStart, f: document.activeElement === i } })
  check(pre.v === 'Rakete' && pre.sel === 6 && pre.f, `Speichern: Name vorbelegt und markiert (${JSON.stringify(pre)})`)
  await page.press('#presetName', 'Escape'); check(await page.isHidden('#presetForm') && await page.isVisible('#presetSel'), 'Esc schließt das Namensfeld')
  // A/B: B = Standard live, nichts gespeichert, Felder gesperrt; nochmal = zurück
  await page.click('#abBtn')
  const ab = await page.evaluate(() => ({ e: window.__hub.game().player().car.handling.engine, saved: JSON.parse(localStorage.getItem('spielwerk-tune:schrott-derby'))['player.car.engine']?.v, inert: document.querySelector('#tune .tgroup').inert, pressed: document.getElementById('abBtn').getAttribute('aria-pressed') }))
  check(ab.e === 2600 && ab.saved === 3150 && ab.inert && ab.pressed === 'true', `A/B: Standard läuft live, Werte bleiben gespeichert (${JSON.stringify(ab)})`)
  await page.locator('#c').focus().catch(() => { }); await page.keyboard.press('KeyV')
  check(await eng() === 3150 && await page.getAttribute('#abBtn', 'aria-pressed') === 'false', 'Taste V schaltet zurück auf deine Werte')
  // Während A/B: Voreinstellungs-Leiste gesperrt (sonst würde Standard statt deiner Werte gespeichert/geladen), deutliches B-Band + Marke im Spiel
  await page.click('#abBtn')
  const lock = await page.evaluate(() => { const $ = id => document.getElementById(id); return { sel: $('presetSel').disabled, save: $('presetSave').disabled, del: $('presetDel').disabled, band: !$('abNote').hidden && /Standard/.test($('abNote').textContent), badge: !$('abBadge').hidden, fill: getComputedStyle($('abBtn')).backgroundColor, bandBg: getComputedStyle($('abNote')).backgroundColor } })
  const bandA = (lock.bandBg.match(/[\d.]+/g) || []).map(Number)
  lock.bandOk = lock.bandBg !== 'transparent' && (bandA.length < 4 || bandA[3] >= 0.1) && bandA[0] > bandA[2]
  check(lock.sel && lock.save && lock.del && lock.band && lock.bandOk && lock.badge && lock.fill === 'rgb(255, 194, 26)', `A/B: Leiste gesperrt, gelbes B-Band, Marke im Spielbild (${JSON.stringify(lock)})`)
  await page.evaluate(() => { const s = document.getElementById('presetSel'); s.disabled = false; s.value = ''; s.dispatchEvent(new Event('change')); s.disabled = true; document.getElementById('presetName').value = 'P2'; document.getElementById('presetForm').requestSubmit(); document.getElementById('presetSave').click() })
  const after = await page.evaluate(() => ({ v: JSON.parse(localStorage.getItem('spielwerk-tune:schrott-derby'))['player.car.engine']?.v, p: JSON.parse(localStorage.getItem('spielwerk-presets:schrott-derby')).map(x => x.name), form: document.getElementById('presetForm').hidden }))
  check(after.v === 3150 && after.p.join() === 'Rakete' && after.form, `A/B: Laden/Speichern erzwungen → nichts überschrieben (${JSON.stringify(after)})`)
  await page.click('#abBack')
  check(await eng() === 3150 && await page.isHidden('#abBadge') && !(await page.isDisabled('#presetSel')) && !(await page.isDisabled('#presetSave')), '„Zurück zu A“: deine Werte, Leiste wieder frei')
  await page.click('#presetDel'); check((await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-presets:schrott-derby')))).length === 0, 'Voreinstellung löschen')
  await page.click('#tuneReset')
  // Suche über alle Einstellungen: Treffer in Werte, Zähler am Reiter, andere Reiter wechseln automatisch
  await page.fill('#setSearch', 'raket')
  const vis = await page.$$eval('#pv-werte .trow', l => l.filter(e => e.offsetParent).map(e => e.dataset.key))
  check(vis.join() === 'weaponStats.weapon/rocket-pod.dmg,weaponStats.weapon/rocket-pod.ammo' && await page.textContent('#tab-werte .hits') === '2', `Suche „raket“: nur Raketen-Regler (${vis.join()})`)
  // Treffer im Namen gelb unterlegt
  const hl = await page.evaluate(() => { const m = document.querySelector('.trow[data-key="weaponStats.weapon/rocket-pod.dmg"] .tl-t mark.hl'); const c = m && getComputedStyle(m).backgroundColor; return { t: m?.textContent, c, n: (c?.match(/[\d.]+/g) || []).map(Number) } })
  check(hl.t?.toLowerCase() === 'raket' && hl.c !== 'transparent' && (hl.n.length < 4 || hl.n[3] >= 0.2), `Suche: Treffer im Namen markiert (${JSON.stringify(hl)})`)
  // Treffer nur über ein Stichwort: Zeile sagt warum („passt zu „fov““), Name ohne Markierung
  await page.fill('#setSearch', 'fov')
  const why = await page.evaluate(() => { const r = document.querySelector('.trow[data-key="fov"]'); return { vis: !!r?.offsetParent, why: r?.querySelector('.swhy')?.textContent, mk: !!r?.querySelector('.tl-t mark'), tab: document.getElementById('tab-spiel').getAttribute('aria-selected'), bereich: document.body.dataset.area } })
  check(why.vis && why.why === 'passt zu „fov“' && !why.mk && why.tab === 'true' && why.bereich === 'spielen', `Suche „fov“: Weitwinkel mit Grund „passt zu …“ (${JSON.stringify(why)})`)
  await page.fill('#setSearch', 'schatten')
  check(await page.getAttribute('#tab-ansicht', 'aria-selected') === 'true' && await page.isVisible('.trow[data-key="shadows"]') && !(await page.isVisible('.trow[data-key="view"]')) && await page.getAttribute('#areas [data-area=aussehen]', 'aria-pressed') === 'true', 'Suche „schatten“ springt in den Bereich Aussehen → Schatten')
  await page.press('#setSearch', 'Escape'); check(await page.isVisible('.trow[data-key="view"]'), 'Esc leert die Suche')
  const clean = await page.evaluate(() => ({ mk: document.querySelectorAll('#side mark.hl').length, why: document.querySelectorAll('#side .swhy').length, names: [...document.querySelectorAll('#side .tl-t')].every(e => e.title === e.textContent && !e.children.length) }))
  check(!clean.mk && !clean.why && clean.names, `Suche leer: keine Markierungen, keine „passt zu“-Zeilen (${JSON.stringify(clean)})`)
  // Keine Treffer: klare Zeile statt leerer Fläche, Werkzeugleiste aus, „Suche leeren“ holt alles zurück
  await zeige(page, 'tab-werte'); await page.fill('#setSearch', 'xyzq')
  const em = await page.evaluate(() => { const e = document.querySelector('#pv-werte .search-empty'); return { vis: !!e?.offsetParent, txt: e?.textContent, bar: document.getElementById('tuneBar').hidden } })
  check(em.vis && /Keine Einstellung für „xyzq“/.test(em.txt) && /Suche leeren/.test(em.txt) && em.bar, `Suche ohne Treffer: Hinweis + „Suche leeren“, Leiste aus (${JSON.stringify(em)})`)
  await page.click('#pv-werte .search-empty button')
  check(await page.inputValue('#setSearch') === '' && await page.isVisible('#presetSel') && await page.isVisible('.trow[data-key="player.car.engine"]') && await page.isHidden('#pv-werte .search-empty'), '„Suche leeren“ zeigt wieder alles')
  // Werkzeugleiste steht oben fest (scrollt nicht mit), nur im Reiter Werte
  await page.locator('#tune').evaluate(e => { e.scrollTop = 400 })
  check(await page.evaluate(() => !!document.getElementById('presetSel').closest('.side-head')) && await page.isVisible('#presetSel'), 'Voreinstellungen + A/B bleiben beim Scrollen sichtbar')
  await zeige(page, 'tab-ansicht'); check(await page.isHidden('#tuneBar'), 'Werkzeugleiste nur unter Werte')
  // Eine Regel für Auswahl-Zeilen: Auto/An/Aus = Segment, längere Listen = Ausklappliste – immer einzeilig (Art-Style: Bild-Kacheln, eigene Zeile)
  const ch = await page.evaluate(() => [...document.querySelectorAll('#view .trow[data-type=choice]')].map(r => ({ k: r.dataset.key, sel: !!r.querySelector('select'), h: Math.round(r.getBoundingClientRect().height) })))
  check(ch.every(c => c.h <= 30) && ch.filter(c => c.sel).map(c => c.k).join() === 'cams,quality,profile,scale,upscaler,aa,fpsTarget,shadows,shadowSoft,sunEl,fogColor,dof,look,tonemap,aniso,texq', `Auswahl-Zeilen einzeilig, Listen für Stil/Kamera/Stufe/Profil/Auflösung/Schatten/Look … (${JSON.stringify(ch)})`)
  // Grafik-Details wirken im Kit: Schatten 4K/Aus, Sichtweite, Effekte einzeln
  await page.selectOption('#quality', 'high'); await page.evaluate(() => window.__hub.stepFrames(1))
  const sun = () => page.evaluate(() => { let s = null; window.__hub.scene().traverse(o => { if (o.isDirectionalLight) s = o }); const f = window.__hub.scene().fog; return { cast: s?.castShadow, size: s?.shadow.mapSize.x, fog: f?.density ?? f?.far } })
  const s0 = await sun()
  await page.selectOption('.trow[data-key="shadows"] select', '4096'); const s1 = await sun()
  check(s0.cast && s0.size === 2048 && s1.cast && s1.size === 4096, `Schatten 4K wirkt live (${s0.size} → ${s1.size})`)
  await page.selectOption('.trow[data-key="shadows"] select', 'off'); check(!(await sun()).cast, 'Schatten Aus wirkt live')
  // Feste Schatten-Schärfe gilt auch auf Niedrig (kein Schein-Regler), „Aktiv“ zeigt sie
  await page.selectOption('#quality', 'low'); await page.selectOption('.trow[data-key="shadows"] select', '1024'); await page.evaluate(() => window.__hub.stepFrames(1))
  const sl = await sun(); const fxl = await page.textContent('#fxNow')
  check(sl.cast && sl.size === 1024 && /Schatten 1K/.test(fxl), `Niedrig + Schatten 1K: Schatten an, „Aktiv“ zeigt es (${JSON.stringify(sl)}, ${fxl})`)
  await page.selectOption('.trow[data-key="shadows"] select', 'off'); await page.selectOption('#quality', 'high'); await page.evaluate(() => window.__hub.stepFrames(1))
  await page.fill('.trow[data-key="view"] input.num', '200'); await page.press('.trow[data-key="view"] input.num', 'Enter')
  const s2 = await sun(); check(Math.abs(s2.fog / s0.fog - (s0.fog < 1 ? 0.5 : 2)) < 0.01, `Sichtweite 200 % verdoppelt die Nebel-Entfernung (${s0.fog} → ${s2.fog})`)
  // Große Sichtweite: Kamera-Ferne wächst mit dem Nebel (kein hartes Abschneiden bei 600 m), Spiel-Wert bleibt
  for (const st of ['toon', 'realistic']) {
    await page.evaluate(s => window.__hub.game().setStyle(s), st)
    await page.fill('.trow[data-key="view"] input.num', '250'); await page.press('.trow[data-key="view"] input.num', 'Enter'); await page.evaluate(() => window.__hub.stepFrames(1))
    const fr = await page.evaluate(() => { const f = window.__hub.scene().fog; return { far: window.__hub.drawInfo().far, end: f.isFogExp2 ? Math.sqrt(3) / f.density : f.far, base: window.__hub.camera().far } })
    check(fr.far >= Math.min(2000, fr.end) && fr.base === 600, `${st}: Sichtweite 250 % → Ferne ${fr.far.toFixed(0)} m ≥ Nebel ${fr.end.toFixed(0)} m (Spiel-Ferne bleibt ${fr.base})`)
  }
  await page.evaluate(() => window.__hub.game().setStyle('toon'))
  await page.fill('.trow[data-key="view"] input.num', '200'); await page.press('.trow[data-key="view"] input.num', 'Enter')
  await page.click('.trow[data-key="bloom"] [role=radio]:has-text("Aus")'); await page.selectOption('.trow[data-key="aa"] select', 'smaa'); await page.click('.trow[data-key="motion"] [role=radio]:has-text("An")')
  await page.evaluate(() => window.__hub.stepFrames(1))
  const fx = await page.evaluate(() => window.__hub.post().effects)
  check(fx.includes('AO') && !fx.includes('Glühen') && fx.includes('SMAA') && !fx.includes('FXAA') && fx.includes('Bewegungsunschärfe'), `Effekte einzeln: Glühen aus, SMAA, Bewegungsunschärfe an (${fx.join(' · ')})`)
  check(/Bewegungsunschärfe/.test(await page.textContent('#fxNow')), `Ansicht zeigt aktive Effekte (${await page.textContent('#fxNow')})`)
  // Spieler-Regler stehen unter Spielen → Spiel: nur die, die es in diesem Spiel gibt, in fester Reihenfolge
  await zeige(page, 'tab-spiel')
  const sp = await page.evaluate(() => [...document.querySelectorAll('#spiel .trow')].map(r => r.dataset.key).join())
  check(sp === 'fov,camDist,vol,sfx,engine,music,speed' && await page.locator('#view :is([data-group=Blick],[data-group=Ton],[data-group=Spiel])').count() === 0, `Reiter Spiel: Blick, Ton, Spieltempo (${sp})`)
  // Kamera-Abstand, Ton-Kanäle, FPS-Anzeige mit Verlauf
  // Den Abstand im selben Fahrzeugzustand messen. Keine zusätzliche Fahrt zwischen den Messungen.
  await page.evaluate(() => { const h = window.__hub; h.game().setCamera('chase'); h.game().g.paused = true })
  const camD = () => page.evaluate(() => { const h = window.__hub; h.game().render(2); const p = h.state().player.p, c = h.camera().position; return Math.hypot(c.x - p[0], c.z - p[2]) })
  const d0 = await camD(); await page.fill('.trow[data-key="camDist"] input.num', '150'); await page.press('.trow[data-key="camDist"] input.num', 'Enter'); const d1 = await camD()
  await page.evaluate(() => { window.__hub.game().g.paused = false })
  check(d1 > d0 * 1.2, `Kamera-Abstand 150 % (${d0.toFixed(1)} → ${d1.toFixed(1)} m)`)
  for (const [k, v] of [['vol', '50'], ['sfx', '40'], ['engine', '0']]) { await page.fill(`.trow[data-key="${k}"] input.num`, v); await page.press(`.trow[data-key="${k}"] input.num`, 'Enter') }
  const au = await page.evaluate(() => window.__hub.audio())
  check(au.volume === 0.5 && au.sfx === 0.4 && au.engine === 0, `Ton: Gesamt/Effekte/Motor an audio.js (${JSON.stringify(au)})`)
  check(!(await page.isVisible('.trow[data-key="sens"]')), 'Auto-Spiel: keine Maus-Zeilen (nur Ego/Hüpfspiel)')
  await zeige(page, 'tab-ansicht')
  await page.click('.trow[data-key="fps"] .switch'); await page.waitForTimeout(700)
  check(await page.isVisible('#fpsOv') && /^\d+ FPS +Bildzeit p95 \d+,\d ms/.test(await page.textContent('#fpsTxt')), `FPS-Anzeige mit Bildzeit-Verlauf, deutsche Zahlen (${await page.textContent('#fpsTxt')})`)
  // Darstellung: Stil-Zeile hat Standard + Zurücksetzen
  await page.click('#styles [data-k=realistic]'); check(await page.evaluate(() => window.__hub.game().style) === 'realistic' && await page.isVisible('.trow[data-key="style"] .rst'), 'Art-Style geändert, Zeile markiert')
  await page.click('.trow[data-key="style"] .rst'); check(await page.evaluate(() => window.__hub.game().style) === 'toon', 'Art-Style zurück auf Spiel-Standard')
  // Tasten: umbelegen, übersetzen, alte Taste gesperrt, tauschen, zurücksetzen
  await zeige(page, 'tab-tasten')
  await page.click('.kbd-btn[data-code="KeyW"]'); check(/Taste drücken/.test(await page.textContent('.kbd-btn[data-code="KeyW"]')), 'Tasten: wartet auf neue Taste')
  await page.keyboard.press('KeyI')
  check(await page.textContent('.kbd-btn[data-code="KeyW"]') === 'I' && (await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-tasten:schrott-derby')))).KeyW === 'KeyI', 'Gas liegt jetzt auf I (gespeichert)')
  const seen = async k => { await page.evaluate(() => { window.__codes = []; window.__kl ??= addEventListener('keydown', e => window.__codes.push(e.code)) || 1 }); await page.locator('#c').focus().catch(() => { }); await page.evaluate(() => document.activeElement.blur()); await page.keyboard.press(k); return page.evaluate(() => window.__codes.join()) }
  check(await seen('KeyI') === 'KeyW' && await seen('KeyW') === '', 'I kommt im Spiel als W an, W ist frei')
  await page.click('.kbd-btn[data-code="KeyS"]'); await page.keyboard.press('KeyI')
  const sw = await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-tasten:schrott-derby')))
  check(sw.KeyS === 'KeyI' && sw.KeyW === 'KeyS' && /getauscht/.test(await page.textContent('#keysMsg')), `Schon belegte Taste: Belegung wird getauscht (${JSON.stringify(sw)})`)
  await page.click('.kbd-btn[data-code="KeyC"]'); await page.keyboard.press('KeyF')
  check(await page.textContent('.kbd-btn[data-code="KeyC"]') === 'C' && /Werkstatt/.test(await page.textContent('#keysMsg')), 'F (Fotomodus) lässt sich nicht belegen')
  // Warten auf eine Taste endet, sobald man woanders hinklickt oder den Reiter wechselt – keine stille Umbelegung
  await page.click('#keysReset')
  await page.click('.kbd-btn[data-code="KeyR"]'); await page.click('#setSearch'); await page.keyboard.type('mot')
  const kc = await page.evaluate(() => ({ q: document.getElementById('setSearch').value, map: localStorage.getItem('spielwerk-tasten:schrott-derby'), r: document.querySelector('.kbd-btn[data-code="KeyR"]').textContent }))
  check(kc.q === 'mot' && kc.map === '{}' && kc.r === 'R', `Taste angeklickt, dann ins Suchfeld getippt: Suche bekommt alles, keine Umbelegung (${JSON.stringify(kc)})`)
  await page.fill('#setSearch', ''); await zeige(page, 'tab-tasten')
  await page.click('.kbd-btn[data-code="KeyR"]'); await zeige(page, 'tab-werte'); await page.locator('#c').focus().catch(() => { }); await page.keyboard.press('KeyM'); await zeige(page, 'tab-tasten')
  check(await page.evaluate(() => localStorage.getItem('spielwerk-tasten:schrott-derby')) === '{}' && await page.textContent('.kbd-btn[data-code="KeyR"]') === 'R', 'Reiter gewechselt, dann Taste im Spiel: keine Umbelegung')
  const chips = await page.evaluate(() => [...document.querySelectorAll('#keymap .kctl')].map(k => { const c = k.firstElementChild, b = c.getBoundingClientRect(); return { cls: c.classList.contains('kbd-btn'), w: Math.round(b.width), x: Math.round(b.left), fixed: c.classList.contains('fixed') } }))
  check(chips.every(c => c.cls && c.w >= 64) && new Set(chips.map(c => c.x)).size === 1 && chips.some(c => c.fixed), `Tasten: eine Kappen-Art, gleiche linke Kante, feste Tasten im selben Stil (${chips.length} Zeilen)`)
  check(await page.getAttribute('.kbd-btn[data-code="KeyW"] + .kbd-btn.alt', 'aria-label') === 'oder ↑', 'Zweittaste als leise Kappe, für Screenreader „oder ↑“')
  check(await page.evaluate(() => localStorage.getItem('spielwerk-tasten:schrott-derby')) === '{}' && await seen('KeyW') === 'KeyW', 'Alle Tasten auf Standard')
  // Erklärung als Tooltip beim Zeigen; zugeklappte Gruppe bleibt zu
  await zeige(page, 'tab-werte'); await page.hover('.trow[data-key="player.car.grip"] .tl'); await page.waitForTimeout(900)
  check(await page.isVisible('.trow[data-key="player.car.grip"] .th') && /Rutschen/.test(await page.textContent('.trow[data-key="player.car.grip"] .th')), 'Erklärung erscheint als Tooltip beim Zeigen')
  check(!(await page.isVisible('.trow[data-key="player.car.maxSteer"] .th')), 'Andere Erklärungen bleiben verborgen (keine Textwüste)')
  await zeige(page, 'tab-spiel'); await page.click('#spiel .tgroup[data-group="Ton"] .tg-toggle')
  // Gespeichert über Neuladen: Ansicht-Werte, Kit liest sie wieder
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  const pr = await page.evaluate(() => window.__hub.prefs())
  check(pr.shadows === 'off' && pr.view === 2 && pr.camDist === 1.5 && pr.bloom === 'off' && pr.aa === 'smaa', `Ansicht bleibt nach Neuladen (${JSON.stringify(pr)})`)
  check(await page.evaluate(() => window.__hub.audio().sfx) === 0.4, 'Ton-Kanäle bleiben nach Neuladen')
  check(await page.getAttribute('#spiel .tgroup[data-group="Ton"] .tg-toggle', 'aria-expanded') === 'false', 'Zugeklappte Gruppe bleibt nach Neuladen zu')
  await zeige(page, 'tab-ansicht'); for (const g of ['Auflösung & Kanten', 'Licht & Schatten', 'Nebel & Sicht', 'Kamera-Effekte']) await page.click(`#view .tgroup[data-group="${g}"] .tg-head .rst`)
  await zeige(page, 'tab-spiel'); for (const g of ['Blick', 'Ton']) await page.click(`#spiel .tgroup[data-group="${g}"] .tg-head .rst`)
  check(await page.evaluate(() => { const p = window.__hub.prefs(); return p.shadows === 'auto' && p.view === 1 && p.camDist === 1 && p.aa === 'auto' && p.bloom === 'auto' }) && Object.keys(await page.evaluate(() => window.__hub.gfx().own)).length === 0, 'Gruppen-Zurücksetzen in der Ansicht (eigene Grafik-Werte leer)')
  // Ohne lokalen Dienst (kein Schlüssel): Reiter „Fertig“ ist da und sagt, wo es die Checkliste gibt
  await zeige(page, 'tab-fertig')
  check(await page.isVisible('#pv-fertig') && /im lokalen Hub \(start-spielwerk\.sh\)/.test(await page.textContent('#pv-fertig')) && await page.isHidden('#fertigBadge') && await page.isHidden('#finder') && await page.locator('#fertigPruefen').count() === 0, 'Ohne lokalen Dienst: Reiter Fertig zeigt den Hinweis, kein Abzeichen')
  await zeige(page, 'tab-werte')
})
await run('Werkstatt dunkel', { viewport: { width: 1280, height: 720 }, colorScheme: 'dark' }, '#webgl', async page => {
  await looks(page, 'Dunkel')
  // Assets: Kategorie-Auswahl im Segment-Stil (kein schwarzer Block), System als Inspektor-Zeilen mit deutschen Zahlen
  await zeige(page, 'tab-assets')
  const cat = await page.evaluate(() => { const a = document.querySelector('#libGroups [aria-pressed=true]'); return { bg: getComputedStyle(a).backgroundColor, ink: getComputedStyle(document.body).color } })
  check(cat.bg !== cat.ink && cat.bg === 'rgb(58, 65, 70)', `Assets: aktive Kategorie wie Segment-Schalter (${JSON.stringify(cat)})`)
  await page.waitForTimeout(1300); await zeige(page, 'tab-system')
  const ms = await page.evaluate(() => Object.fromEntries([...document.querySelectorAll('#metrics .mrow')].map(r => [r.querySelector('dt').textContent, r.querySelector('dd').textContent])))
  check(Object.keys(ms).length >= 12 && /^\d+$/.test(ms.FPS) && /^\d{1,3}(\.\d{3})*,\d ms$/.test(ms['Bildzeit p95']) && /^(\d+,\d\d MB|unbekannt)$/.test(ms['Engine geladen']), `System: Zeilen mit deutschen Zahlen (${JSON.stringify(ms)})`)
  // Rückfragen-Karte des Chats (der Chat selbst läuft nur lokal, siehe tests/server.mjs): Karte allein prüfen
  const fr = await page.evaluate(async () => {
    const m = await window.__hub.rueckfragen()
    let los = null, skip = 0
    const ol = document.createElement('ol'); ol.className = 'chat-log'; ol.style.cssText = 'position:fixed;left:8px;top:60px;width:360px;z-index:99;margin:0;padding:8px;list-style:none;background:var(--panel)'
    const k = m.karte([{ frage: 'Wie stark?', antworten: ['Leicht', 'Mittel', 'Stark'], empfohlen: 1 }, { frage: 'Welche Farbe?', antworten: ['Rot', 'Blau'], empfohlen: 0 }], { los: a => { los = a }, skip: () => { skip++ } })
    ol.append(k); document.body.append(ol)
    const an = () => [...k.querySelectorAll('.fr-a[aria-pressed=true]')].map(b => b.firstChild.textContent)
    const boxen = k.querySelectorAll('.fr'), felder = k.querySelectorAll('.fr-text'), vor = an(), tags = [...k.querySelectorAll('.fr-tag')].map(t => t.textContent)
    const zu = getComputedStyle(felder[1]).display
    boxen[0].querySelectorAll('.fr-a')[2].click(); boxen[1].querySelector('.fr-eigen').click()
    const offen = getComputedStyle(felder[1]).display !== 'none' && document.activeElement === felder[1]
    felder[1].value = 'Neongrün'; felder[1].dispatchEvent(new Event('input'))
    const box = k.getBoundingClientRect(), kn = [...k.querySelectorAll('.fr-a')].map(b => b.getBoundingClientRect())
    k.querySelector('.fr-los').click(); k.querySelector('.fr-fuss .fr-skip').click()
    const r = { vor, nach: an(), tags, zu, offen, los, skip, breit: box.width, hoch: Math.min(...kn.map(b => b.height)), innen: kn.every(b => b.right <= box.right + 1), knopf: [k.querySelector('.fr-los').textContent, k.querySelector('.fr-fuss .fr-skip').textContent] }
    ol.remove()
    return r
  })
  check(fr.vor.join() === 'Mittel,Rot' && fr.tags.join() === 'Empfohlen,Empfohlen' && fr.nach.join() === 'Stark,Eigene Antwort', `Rückfragen-Karte: empfohlene Antwort vorgewählt, Klick wählt um (${JSON.stringify([fr.vor, fr.nach, fr.tags])})`)
  check(fr.zu === 'none' && fr.offen, 'Rückfragen-Karte: „Eigene Antwort“ öffnet das Textfeld')
  check(JSON.stringify(fr.los) === JSON.stringify([{ frage: 'Wie stark?', antwort: 'Stark' }, { frage: 'Welche Farbe?', antwort: 'Neongrün' }]) && fr.skip === 1 && fr.knopf.join() === 'Los,Überspringen', `Rückfragen-Karte: „Los“ liefert die Antworten, „Überspringen“ meldet sich (${JSON.stringify(fr.los)})`)
  check(fr.breit > 250 && fr.hoch >= 32 && fr.innen, `Rückfragen-Karte: Knöpfe groß genug und in der Karte (${Math.round(fr.breit)} px breit, Knopf ${Math.round(fr.hoch)} px hoch)`)
})
// ---------- Vier Bereiche oben: jeder Reiter in genau einem, Speichern, alter Stand, Suche, Leisten einklappen ----------
await run('Bereiche', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const neu = async () => { await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 }) }
  const stand = () => page.evaluate(() => ({ b: document.body.dataset.area, an: [...document.querySelectorAll('#areas [aria-pressed=true]')].map(x => x.dataset.area).join(), t: document.querySelector('#side [role=tab][aria-selected=true]').id }))
  check((await page.locator('.top #areas button span').allTextContents()).join() === 'Spielen,Bauen,Aussehen,Mehr' && await page.isVisible('#areas'), 'Vier Bereiche oben: Spielen, Bauen, Aussehen, Mehr')
  let s = await stand(); check(s.b === 'spielen' && s.an === 'spielen' && s.t === 'tab-spiel', `Erster Start ohne Dienst: Spielen (${JSON.stringify(s)})`)
  const gezeigt = {}
  for (const b of Object.keys(BEREICHE)) {
    await page.click(`#areas [data-area=${b}]`)
    gezeigt[b] = await page.evaluate(() => [...document.querySelectorAll('#side [role=tab]')].filter(t => !t.hidden).map(t => t.id))
    for (const id of gezeigt[b]) { await zeige(page, id); check((await page.locator('#side [role=tabpanel]:visible').count()) === 1 && await page.isVisible('#' + id.replace('tab-', 'pv-')), `${b}: ${id} zeigt genau seine Fläche`) }
    await page.screenshot({ path: `dist/shot-bereiche-${b}.png` })
  }
  const alle = await page.evaluate(() => [...document.querySelectorAll('#side [role=tab]')].map(t => t.id))
  check(JSON.stringify(gezeigt) === JSON.stringify(BEREICHE) && Object.values(gezeigt).flat().sort().join() === alle.sort().join(), `Jeder Reiter in genau einem Bereich (${JSON.stringify(gezeigt)})`)
  // Mehr: Einstellungen öffnen den Dialog; Technik und die Bau-Knöpfe brauchen den lokalen Dienst
  await page.click('#settingsBtn'); check(await page.isVisible('dialog.swStorage'), 'Mehr → Einstellungen öffnet den Dialog'); await page.click('dialog.swStorage > button')
  check(await page.isHidden('#technikBtn') && await page.isHidden('#bauKnoepfe'), 'Ohne Dienst: keine Knöpfe, die nichts tun')
  await zeige(page, 'tab-spiel'); await page.click('#libraryBtn'); check(await page.isVisible('#swHome'), 'Spielen → Spiele-Bibliothek öffnet sich'); await page.keyboard.press('Escape')
  // Bereich und Reiter bleiben, auch der zuletzt offene Reiter je Bereich
  await zeige(page, 'tab-assets'); await zeige(page, 'tab-tasten'); await neu()
  s = await stand(); check(s.b === 'spielen' && s.t === 'tab-tasten' && await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-bereich'))) === 'spielen', `Bereich bleibt nach Neuladen (${JSON.stringify(s)})`)
  await page.click('#areas [data-area=aussehen]'); check((await stand()).t === 'tab-assets', 'Bereich merkt sich seinen Reiter')
  // Älterer Stand kennt nur den Reiter; Unsinn fällt auf den Standard zurück
  await page.evaluate(() => { localStorage.removeItem('spielwerk-bereich'); localStorage.removeItem('spielwerk-reiter'); localStorage.setItem('spielwerk-tab', '"tab-werte"') }); await neu()
  s = await stand(); check(s.b === 'bauen' && s.t === 'tab-werte', `Alter gespeicherter Reiter wählt den Bereich (${JSON.stringify(s)})`)
  await page.evaluate(() => { localStorage.setItem('spielwerk-bereich', '"toString"'); localStorage.setItem('spielwerk-tab', '"weg"'); localStorage.setItem('spielwerk-reiter', '[1]'); sessionStorage.setItem('spielwerk-leisten', '{') }); await neu()
  s = await stand(); check(s.b === 'spielen' && s.t === 'tab-spiel', `Unbekannter Stand: Standard (${JSON.stringify(s)})`)
  // Suche über Bereiche: „/“ öffnet sie, Sprung, Trefferzahl oben
  await page.click('#areas [data-area=mehr]'); await page.keyboard.press('/')
  check(await page.evaluate(() => document.activeElement.id) === 'setSearch' && (await stand()).t === 'tab-system', 'Taste / geht auch in Mehr ins Suchfeld')
  await page.keyboard.type('spieltempo'); s = await stand()
  check(s.b === 'spielen' && await page.isVisible('.trow[data-key="speed"]') && await page.evaluate(() => document.activeElement.id) === 'setSearch', `Suche springt über Bereiche, Fokus bleibt (${JSON.stringify(s)})`)
  await page.fill('#setSearch', 'kamera'); const tz = await page.textContent('#areas [data-area=aussehen] .hits')
  check(+tz > 0 && await page.textContent('#areas [data-area=spielen] .hits') === '', `Treffer in anderen Bereichen stehen oben (${tz})`)
  await page.keyboard.press('Escape'); check((await page.locator('#areas .hits').allTextContents()).join('') === '', 'Suche leer: keine Zahlen mehr oben')
  await zeige(page, 'tab-spiel'); const karteVor = await page.isVisible('.spielkarte'); await page.fill('#setSearch', 'tokenbudget')
  check(karteVor && (await stand()).b === 'mehr' && await page.isVisible('#settingsBtn') && await page.isHidden('#technikBtn'), 'Suche „tokenbudget“ findet Mehr → Einstellungen')
  await page.fill('#setSearch', 'spieltempo'); check(await page.isVisible('.trow[data-key="speed"]') && await page.isHidden('.spielkarte'), 'Beim Suchen macht die Spielkarte den Treffern Platz')
  await page.fill('#setSearch', '')
  // Mit der Maus geklickt: der Knopf gibt den Fokus ab, die Leertaste gehört dem Spiel
  await page.click('#panelBtn'); await page.keyboard.press('Space'); check(await page.getAttribute('#panelBtn', 'aria-expanded') === 'false', 'Leertaste nach dem Klick löst den Werkstatt-Knopf nicht noch einmal aus')
  await page.click('#panelBtn')
  // Bibliothek: ein gewähltes Spiel führt nach „Spielen“
  await zeige(page, 'tab-ansicht'); await page.evaluate(() => document.getElementById('libraryBtn').click()); await page.waitForSelector('#swHome[open]')
  const anderes = page.locator('#swHome .shelf button').first(); await anderes.click()
  await page.waitForFunction(() => window.__hub?.ready && !document.querySelector('#swHome[open]'), null, { timeout: 60000 })
  s = await stand(); check(s.b === 'spielen', `Spiel aus der Bibliothek landet in Spielen (${JSON.stringify(s)})`)
  // Eigener Stil bleibt auch bei Spielen ohne eigene Looks; „Standard“ vergisst ihn
  const stil = () => page.evaluate(() => ({ jetzt: window.__hub.game().style, std: window.__hub.gameDef().style, merker: localStorage.getItem('spielwerk-stil:' + localStorage.getItem('spielwerk-spiel')) }))
  await zeige(page, 'tab-ansicht'); await page.click('#styles [data-k=lowpoly]')
  await neu(); const st1 = await stil(); check(st1.jetzt === 'lowpoly' && st1.std !== 'lowpoly', `Gewählter Stil bleibt nach dem Neuladen (${JSON.stringify(st1)})`)
  await page.click('.trow[data-key="style"] .rst'); await neu(); const st2 = await stil(); check(st2.jetzt === st2.std && st2.merker === '""', `Auf Standard: kein eigener Stil gemerkt (${JSON.stringify(st2)})`)
  // Doppelklick auf „Neu starten“ baut das Spiel nur einmal
  const doppelt = await page.evaluate(async () => { const vor = window.__hub.game(); let n = 0; const alt = vor.dispose.bind(vor); vor.dispose = () => { n++; return alt() }; const b = document.getElementById('restartBtn'); b.click(); b.click(); await window.__hub.restart(); return { n, neu: window.__hub.game() !== vor, canvas: document.querySelectorAll('#stage > canvas').length } })
  check(doppelt.n === 1 && doppelt.neu, `Doppelklick auf Neustart: ein neues Spiel (${JSON.stringify(doppelt)})`)
  // Nur das Spiel: Leiste einklappen, Spielname oben, Bereichs-Klick holt sie zurück
  const breite = () => page.evaluate(() => document.getElementById('stage').getBoundingClientRect().width)
  const b0 = await breite(); await page.click('#panelBtn'); const b1 = await breite()
  check(b1 === 1280 && b0 < 1000 && await page.isHidden('#side') && await page.isVisible('.gtitle') && await page.getAttribute('#panelBtn', 'aria-expanded') === 'false', `Werkstatt eingeklappt: Spiel über die ganze Breite (${b0} → ${b1})`)
  await neu(); check(await page.isHidden('#side'), 'Eingeklappt bleibt nach Neuladen')
  await page.click('#areas [data-area=bauen]'); check(await page.isVisible('#side') && await breite() === b0, 'Klick auf einen Bereich öffnet die Werkstatt wieder')
  // Pfeiltasten wandern nur durch die Reiter des Bereichs
  await page.focus('#side [role=tab][aria-selected=true]'); const vor = (await stand()).t; await page.keyboard.press('ArrowRight'); const nach = (await stand()).t
  check(vor !== nach && BEREICHE.bauen.includes(nach), `Pfeil rechts: ${vor} → ${nach}`)
})
// Speicherdaten aus älteren Versionen oder von Hand geändert: falsche Form darf die Werkstatt nicht zerlegen
await run('Werkstatt mit kaputten Speicherdaten', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  await page.evaluate(() => { const bad = { 'spielwerk-presets:schrott-derby': '{"a":1}', 'spielwerk-tune-zu:schrott-derby': '5', 'spielwerk-ansicht-zu': '{"x":1}', 'spielwerk-tasten-zu': '"Fahren"', 'spielwerk-tune:schrott-derby': '[1,2]', 'spielwerk-tasten:schrott-derby': '7', 'spielwerk-ansicht': '"x"' }; for (const [k, v] of Object.entries(bad)) localStorage.setItem(k, v) })
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready || window.__hub?.error, null, { timeout: 60000 })
  const st = await page.evaluate(() => ({ err: window.__hub.error, rows: document.querySelectorAll('#tune .trow').length, sel: document.querySelectorAll('#presetSel option').length, keys: document.querySelectorAll('#keymap .krow').length, view: document.querySelectorAll('#view .trow').length, spiel: document.querySelectorAll('#spiel .trow').length }))
  check(!st.err && st.rows >= 8 && st.sel >= 2 && st.keys >= 8 && st.view >= 10 && st.spiel >= 5, `Kaputte Speicherdaten: Werkstatt baut trotzdem auf (${JSON.stringify(st)})`)
  await zeige(page, 'tab-werte')
  await page.click('#presetSave'); await page.fill('#presetName', 'Neu'); await page.press('#presetName', 'Enter')
  check((await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-presets:schrott-derby')))).map(p => p.name).join() === 'Neu', 'Voreinstellung speichern ersetzt die kaputten Daten')
})
await run('Handy Touch', { viewport: { width: 390, height: 780 }, hasTouch: true, isMobile: true, deviceScaleFactor: 1 }, '#webgl', async page => {
  check(await page.locator('#touchRoot .touch-zone').count() === 1, 'Touch-Stick vorhanden')
  await page.locator('#playBtn').tap(); await page.waitForTimeout(200)
  check(await page.locator('#startOv').isHidden(), 'Tippen zum Spielen startet')
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-phone.png' })
  // Werkstatt auf dem Handy: Knopf klappt die Leiste aus, Schieber zum Wischen, Erklärung als Zeile, große Ziele
  check(await page.evaluate(() => { const b = document.getElementById('panelBtn'); return !!b.querySelector('svg') && b.getAttribute('aria-label') === 'Werkstatt' && b.getBoundingClientRect().width >= 40 }), 'Handy: Werkstatt-Knopf als Symbol (40 px, mit Namen für Screenreader)')
  await page.locator('#panelBtn').tap(); await page.waitForTimeout(300)
  const hb = await page.evaluate(() => [...document.querySelectorAll('#side #areas button')].map(b => { const r = b.getBoundingClientRect(); return { h: r.height, in: r.left >= 0 && r.right <= innerWidth && b.scrollWidth <= b.clientWidth + 1 } }))
  check(hb.length === 4 && hb.every(b => b.h >= 40 && b.in), `Handy: vier Bereiche oben in der Schublade, groß genug (${JSON.stringify(hb)})`)
  // Der Grafik-Hinweis liegt unter der Schublade, der Schleier daneben schließt sie, „Spielen“ gibt das Spiel frei
  const auf = () => page.evaluate(() => document.getElementById('side').classList.contains('open'))
  const oben = await page.evaluate(() => { const b = document.getElementById('gpuBanner'); b.hidden = false; b.textContent = 'Hinweis'; const treffer = [...document.querySelectorAll('#side #areas button')].every(k => { const r = k.getBoundingClientRect(); return k.contains(document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2)) }); b.hidden = true; return treffer })
  check(oben, 'Handy: Grafik-Hinweis verdeckt die Bereichs-Knöpfe nicht')
  await page.touchscreen.tap(380, 600); await page.waitForTimeout(250); const n1 = await auf()
  await page.locator('#panelBtn').tap(); await page.keyboard.press('Escape'); const n2 = await auf()
  await page.locator('#panelBtn').tap(); await page.waitForTimeout(250); await page.locator('#areas [data-area=spielen]').tap(); await page.waitForTimeout(250); const n3 = await auf()
  check(!n1 && !n2 && !n3, `Handy: Tippen daneben, Esc und „Spielen“ schließen die Schublade (${[n1, n2, n3]})`)
  await zeige(page, 'tab-spiel')
  check(await page.isHidden('#tab-tasten') && await page.isVisible('#pv-spiel'), 'Handy ohne Tastatur: Reiter „Tasten“ ausgeblendet')
  await zeige(page, 'tab-werte')
  const R = '.trow[data-key="player.car.grip"]'
  const ph = await page.evaluate(R => { const r = document.querySelector(R), rng = r.querySelector('input[type=range]'), rb = r.querySelector('.rst').getBoundingClientRect(); return { open: document.getElementById('side').classList.contains('open') && !document.getElementById('side').inert, slider: rng.getBoundingClientRect().width > 150, hint: getComputedStyle(r.querySelector('.th')).position === 'static' && r.querySelector('.th').getBoundingClientRect().height > 0, field: r.querySelector('.field').getBoundingClientRect().height } }, R)
  check(ph.open && ph.slider && ph.hint && ph.field >= 32, `Handy-Werkstatt: offen, Schieber, Erklärung als Zeile, Feld ${ph.field} px hoch`)
  // Handy: Felder, Segmente und Schieber enden rechts auf derselben Kante
  const pe = await page.evaluate(R => ['.field', 'input[type=range]'].map(q => Math.round(document.querySelector(R + ' ' + q).getBoundingClientRect().right)).concat(Math.round(document.querySelector('.trow[data-key="player.handling"] .seg').getBoundingClientRect().right)), R)
  check(Math.max(...pe) - Math.min(...pe) <= 2, `Handy: rechte Kanten bündig (${pe.join(', ')})`)
  await page.evaluate(R => { const rng = document.querySelector(R + ' input[type=range]'); rng.value = 4; rng.dispatchEvent(new Event('input', { bubbles: true })) }, R)
  check(await page.evaluate(() => window.__hub.spec().player.car.grip) === 4 && await page.isVisible(R + ' .rst'), 'Handy: Schieber setzt Wert, Zurücksetzen erscheint')
  check((await page.locator(R + ' .rst').boundingBox()).width >= 36, 'Handy: Zurücksetzen-Knopf groß genug zum Tippen')
  await page.locator(R + ' .rst').tap(); check(await page.evaluate(() => window.__hub.spec().player.car.grip) === 2.4, 'Handy: Tippen auf Zurücksetzen')
  await page.screenshot({ path: 'dist/shot-phone-werkstatt.png' })
})
await run('Ohne WebGPU', { viewport: { width: 800, height: 450 } }, '', async page => {
  const b = await page.evaluate(() => window.__hub.backend); check(b === 'webgl2' || b === 'webgpu', `Rückfall klappt (${b})`)
})
await run('MX & Trackbuilding', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  check(await page.evaluate(() => document.getElementById('gameTitle').textContent) !== 'Schrott-Derby', 'Motocross-Spiel geladen')
  // Modelle: Ohne lokalen Dienst keine Suche; loadModel lädt GLB aus dem Spiel-Ordner und skaliert es
  await zeige(page, 'tab-assets')
  check(await page.isVisible('#findOff') && await page.isHidden('#findForm'), 'Vorschau ohne Dienst: „Nur im lokalen Spielwerk verfügbar“')
  // Bibliothek (eingebaut, geht ohne Dienst): Raster, lib:-Kürzel aus dem Spec, Klick → live als Streckenbelag
  check(await page.locator('#libGrid .lcard img').count() >= 10, `Bibliothek: Raster mit Vorschaubildern (${await page.locator('#libGrid .lcard').count()})`)
  const w0 = await page.evaluate(() => window.__hub.game().world())
  // Boden darf Bibliothek oder eigenes Asset sein – Hauptsache aufgelöster Pfad, kein rohes lib:/assets/-Kürzel
  check(/^(assets\/library\/|games\/dreckflug-mx\/assets\/).+\/$/.test(w0.ground) && /library\/gelaende\/schlamm_reifenspuren/.test(w0.track) && w0.ribbon, `lib:-Kürzel im Spec aufgelöst (${w0.ground} · ${w0.track})`)
  await page.click('#libGrid .lcard[data-id="schlamm_nass"]'); await page.click('#libPanel button:has-text("Als Streckenbelag")')
  await page.waitForFunction(() => /schlamm_nass/.test(window.__hub.game().world().track || ''), null, { timeout: 15000 }).catch(() => { })
  check(/schlamm_nass/.test((await page.evaluate(() => window.__hub.game().world())).track || '') && await page.isVisible('#libPanel button:has-text("Behalten")'), 'Bibliothek: „Als Streckenbelag“ wirkt live, „Behalten“ erscheint')
  await page.click('#libPanel button:has-text("Zurücknehmen")'); await page.waitForTimeout(300)
  check(/schlamm_reifenspuren/.test((await page.evaluate(() => window.__hub.game().world())).track || ''), 'Bibliothek: Zurücknehmen stellt Spec-Belag wieder her')
  const badLib = await page.evaluate(() => window.__hub.live.apply('ground', 'lib:gibtsnicht').then(() => 'ok', e => e.message))
  check(/Unbekanntes Material/.test(badLib), `Unbekanntes lib:-Material meldet Fehler (${badLib})`)
  const dims = await page.evaluate(() => window.__hub.loadModel('assets/__test__/model.glb', { size: 2.1 }).then(g => g.userData.model.dims))
  check(Math.abs(Math.max(...dims) - 2.1) < 0.01 && Math.abs(dims[1] - 0.84) < 0.01, `loadModel skaliert auf 2,1 m (${dims.map(d => d.toFixed(2))})`)
  const bad = await page.evaluate(() => window.__hub.loadModel('https://evil.example/x.glb').then(() => 'geladen', e => e.message))
  check(/keine fremden Adressen/.test(bad), 'loadModel lehnt fremde Adressen ab')
  // Motorrad-Modell aus dem Spec: bike.model ersetzt den eingebauten Rahmen
  await page.evaluate(() => { window.__hub.spec().bike.model = { url: 'assets/__test__/model.glb', size: 2.1 } })
  await page.click('#restartBtn'); await page.waitForFunction(() => window.__hub.game()?.bikeModel?.(), null, { timeout: 15000 }).catch(() => { })
  const bm = await page.evaluate(() => window.__hub.game().bikeModel())
  check(bm && /games\/dreckflug-mx\/assets\/__test__\/model\.glb$/.test(bm.url), `bike.model wird geladen (${bm?.url})`)
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-moto-model.png' })
  await page.evaluate(() => { delete window.__hub.spec().bike.model }); await page.click('#restartBtn'); await page.waitForTimeout(300)
  check(!(await page.evaluate(() => window.__hub.game().bikeModel())), 'Ohne model wieder eingebautes Motorrad')
  await zeige(page, 'tab-werte')
  await page.evaluate(() => window.__hub.game().moto.skipStart()) // Rennen: Startgatter überspringen
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(180, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2]); check(d > 3, `Motorrad fährt (${d.toFixed(1)} m in 3 s)`)
  await page.screenshot({ path: 'dist/shot-moto.png' })
  // Werte-Regler: Spitze per Eingabe auf 108 km/h → bike.topSpeed = 30 m/s, gespeichert, an Claude übergebbar
  check(await page.locator('#pv-werte .trow input[type=range]').count() >= 8, 'Motocross: Werte-Regler mit Schiebern')
  await page.fill('.trow[data-key="bike.topSpeed"] input.num', '108'); await page.press('.trow[data-key="bike.topSpeed"] input.num', 'Enter')
  check(await page.evaluate(() => window.__hub.spec().bike.topSpeed) === 30, 'Spitze-Regler setzt bike.topSpeed')
  check(await page.evaluate(() => JSON.parse(localStorage.getItem('spielwerk-tune:dreckflug-mx'))['bike.topSpeed'].v) === 30, 'Regler-Wert gespeichert')
  const draft = page.evaluate(() => new Promise(r => addEventListener('spielwerk:draft', e => r(e.detail), { once: true })))
  await page.click('#tuneClaude')
  const dr = await draft
  check(/bike\.topSpeed \d+ → 30/.test(dr?.text) && dr.typ === 'gefuehl', 'An Claude geben schreibt Auftrag (Typ Spielgefühl)')
  // Schneller fahren mit mehr Leistung + Spitze
  const fast = await page.evaluate(() => { const h = window.__hub, b = h.game().player(); h.stepFrames(200, { throttle: 1 }); return b.speed })
  check(fast > 0, `Motorrad fährt mit neuen Werten (${fast.toFixed(1)} m/s)`)
}, 'dreckflug-mx')
// ---------- Strecken & Orte, Böden, Himmel ----------
await run('Derby auf Modell-Welt', { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl', async page => {
  // Welt-Modell aus dem Spec: Platte 100 × 100 m, 5 m hoch gelegt – fährt das Auto auf dem Trimesh statt auf dem Standard-Boden?
  await page.evaluate(() => { const w = window.__hub.gameDef().world; w.model = { url: 'assets/__welt__/model.glb', size: 100, y: 5 }; w.sky = { hdri: 'assets/__himmel__/sky.hdr' } })
  await page.evaluate(() => window.__hub.restart())
  const w0 = await page.evaluate(() => { const w = window.__hub.game().world(); return { onModel: w.onModel, spawn: w.spawn, bounds: w.bounds, sky: w.sky } })
  check(w0.onModel && Math.abs(w0.spawn.y - 6.3) < 0.2 && Math.abs(w0.bounds.maxX - 50) < 0.5, `world.model geladen, Start auf der Oberfläche (${JSON.stringify(w0.spawn)})`)
  check(w0.sky, 'world.sky (HDRI) geladen')
  await page.evaluate(() => window.__hub.stepFrames(90))
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  check(p0[1] > 5.2 && p0[1] < 6.5, `Auto steht auf der Modell-Platte (y ${p0[1].toFixed(2)}, Platte bei 5)`)
  const ys = await page.evaluate(() => { const h = window.__hub, out = []; for (let i = 0; i < 6; i++) { h.stepFrames(30, { throttle: 1 }); out.push(h.state().player.p[1]) } return out })
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  const d = Math.hypot(p1[0] - p0[0], p1[2] - p0[2])
  check(d > 5 && Math.min(...ys) > 5.1, `Auto fährt auf dem Trimesh (${d.toFixed(1)} m, tiefstes y ${Math.min(...ys).toFixed(2)})`)
  const en = await page.evaluate(() => window.__hub.game().g.enemies().map(e => e.body.translation().y))
  check(en.length >= 2 && en.every(y => y > 5), `Gegner stehen auf der Modell-Oberfläche (${en.map(y => y.toFixed(1)).join(', ')})`)
  check(await page.evaluate(() => window.__hub.game().world().surface(25, 25)?.y > 6.9), 'Block auf der Platte ist fest (Strahl trifft 2 m höher)')
  for (const st of ['realistic', 'toon']) {
    await page.evaluate(s => window.__hub.game().setStyle(s), st); await page.evaluate(() => window.__hub.stepFrames(2))
    await page.screenshot({ path: `dist/shot-world-derby-${st}.png` })
  }
  // Boden + Himmel live (wie „Sofort anwenden“) auf der eingebauten Arena
  await page.evaluate(() => { const w = window.__hub.gameDef().world; delete w.model; delete w.sky })
  await page.evaluate(() => window.__hub.restart())
  check(!(await page.evaluate(() => window.__hub.game().world().onModel)), 'Ohne world.model wieder die eingebaute Arena')
  await page.evaluate(() => window.__hub.live.apply('ground', 'assets/__boden__/'))
  await page.evaluate(() => window.__hub.live.apply('sky', 'assets/__himmel__/sky.hdr'))
  const gw = await page.evaluate(() => { const w = window.__hub.game().world(); return { ground: w.ground, sky: w.sky } })
  check(/__boden__\/$/.test(gw.ground || '') && gw.sky, `Boden + Himmel live angewendet (${JSON.stringify(gw)})`)
  await page.evaluate(() => window.__hub.game().setStyle('realistic')); await page.evaluate(() => window.__hub.stepFrames(30, { throttle: 0.5 }))
  await page.screenshot({ path: 'dist/shot-world-ground.png' })
  await page.evaluate(() => window.__hub.restart())
  check(await page.evaluate(() => { const w = window.__hub.game().world(); return !!w.ground && w.sky }), 'Live-Boden/Himmel überstehen Neustart')
  await page.evaluate(() => window.__hub.live.revert('ground')); await page.evaluate(() => window.__hub.live.revert('sky'))
  check(await page.evaluate(() => { const w = window.__hub.game().world(); return /library\/stadt\/asphalt_alt\/$/.test(w.ground || '') && !w.sky }), 'Zurücknehmen: wieder Spec-Boden (Bibliothek) und Standard-Himmel')
  await page.evaluate(() => window.__hub.stepFrames(5))
})
await run('Welt-Datei fehlt', { viewport: { width: 800, height: 450 } }, '#webgl', async page => {
  const errs = []; page.on('console', m => { if (m.type() === 'error') errs.push(m.text()) })
  await page.evaluate(() => { const w = window.__hub.gameDef().world; w.sky = { hdri: 'assets/__fehlt__/sky.hdr' }; w.model = { url: 'assets/__fehlt__/model.glb' } })
  const errCard = page.evaluate(() => new Promise(r => addEventListener('error', e => r(e.message), { once: true })))
  await page.evaluate(() => { window.__toasts = []; new MutationObserver(() => window.__toasts.push(document.getElementById('toast').textContent)).observe(document.getElementById('toast'), { childList: true, characterData: true, subtree: true }) })
  await page.evaluate(() => window.__hub.restart())
  const w = await page.evaluate(() => window.__hub.game().world()), toasts = await page.evaluate(() => window.__toasts.join(' | '))
  check(!w.onModel && !w.sky && /Strecke fehlt|Himmel fehlt/.test(toasts), `Fehlende Dateien: Standard bleibt, Meldung (${toasts})`)
  check(/__fehlt__/.test(await errCard), 'Fehler geht an die Fehlerkarte (Claude reparieren lassen)')
  await page.evaluate(() => window.__hub.stepFrames(60, { throttle: 1 }))
  await page.evaluate(() => { const w = window.__hub.gameDef().world; delete w.sky; delete w.model })
}, 'schrott-derby', /404|__fehlt__|nicht gefunden|fehlt/i)
await run('Motocross Boden + Himmel + Deko', { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl', async page => {
  await page.evaluate(() => {
    const g = window.__hub.gameDef()
    g.world = { ground: { texture: 'assets/__boden__/', tile: 6 }, sky: { hdri: 'assets/__himmel__/sky.hdr', intensity: 1.2 }, scenery: [{ url: 'assets/__welt__/model.glb', size: 30, along: 40, side: 30 }] }
    g.track.surface = { texture: 'assets/__boden__/', tile: 3 }
  })
  await page.evaluate(() => window.__hub.restart())
  const w = await page.evaluate(() => window.__hub.game().world())
  check(/__boden__/.test(w.ground) && /__boden__/.test(w.track) && w.sky && w.ribbon && w.scenery.length === 1, `Moto: Gelände, Fahrbahn, Himmel, Deko (${JSON.stringify(w)})`)
  await page.evaluate(() => window.__hub.game().moto.skipStart())
  const p0 = await page.evaluate(() => window.__hub.state().player.p)
  await page.evaluate(() => window.__hub.stepFrames(150, { throttle: 1 }))
  const p1 = await page.evaluate(() => window.__hub.state().player.p)
  check(Math.hypot(p1[0] - p0[0], p1[2] - p0[2]) > 3, 'Moto fährt weiter normal')
  await page.evaluate(() => window.__hub.game().setCamera('chase')); await page.evaluate(() => window.__hub.stepFrames(20, { throttle: 1 }))
  await page.screenshot({ path: 'dist/shot-world-moto.png' })
  for (const st of ['toon', 'lowpoly']) { await page.evaluate(s => window.__hub.game().setStyle(s), st); await page.evaluate(() => window.__hub.stepFrames(2)); await page.screenshot({ path: `dist/shot-world-moto-${st}.png` }) }
  await page.evaluate(() => { const g = window.__hub.gameDef(); delete g.world; delete g.track.surface })
}, 'dreckflug-mx')
// ---------- Kino-Grafik: GPU-Erkennung, Hinweis, Stufen, Nachbearbeitung, Fotomodus ----------
await run('GPU-Hinweis', { viewport: { width: 1280, height: 720 } }, '#webgl', async page => {
  const g = await page.evaluate(() => ({ kind: window.__hub.gpu.kind, tier: window.__hub.tier(), fx: window.__hub.post(), m: window.__hub.metrics() }))
  check(g.kind === 'software' && g.tier === 'low' && g.fx.effects.join() === 'MSAA', `SwiftShader erkannt → automatisch Niedrig (${g.kind}, ${g.tier}, ${g.m.gpuArt}, ${g.m.stufe})`)
  check(await page.isVisible('#gpuBanner') && /Grafikkarte ist aus/.test(await page.textContent('#gpuBanner')), 'GPU-Hinweis sichtbar bei Software-Grafik')
  await page.click('#gpuBanner .gb-btn'); const steps = await page.$$eval('#gpuBanner li', l => l.map(x => x.textContent))
  check(steps.length >= 2 && steps.some(t => /chrome:\/\/|Spielwerk-Symbol/.test(t)), `„So geht’s“ zeigt Schritte (${steps.length})`)
  await page.click('#gpuBannerOff')
  check(!(await page.isVisible('#gpuBanner')), 'Hinweis weg nach „Nicht mehr zeigen“')
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  check(!(await page.isVisible('#gpuBanner')), 'Hinweis bleibt nach Neuladen weg')
  await zeige(page, 'tab-system'); const sys = await page.textContent('#metrics')
  check(/GPU-Art/.test(sys) && /Grafikstufe/.test(sys) && /SwiftShader/.test(sys), 'System zeigt GPU, Art und Stufe')
  // Joni wählt eine Stufe → bleibt gespeichert und schlägt die Automatik
  await zeige(page, 'tab-ansicht'); await page.selectOption('#quality', 'high')
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  check(await page.evaluate(() => window.__hub.tier()) === 'high', 'Eigene Grafikstufe bleibt nach Neuladen')
})
// ---------- Grafik-Profile, Hochskalieren, Kino-Stufe, neue Art-Styles, Profi-Regler ----------
await run('Grafik-Profile', { viewport: { width: 1100, height: 560 } }, '#webgl&q=high', async page => {
  const H = (f, a) => page.evaluate(f, a)
  const step = n => page.evaluate(n => window.__hub.stepFrames(n), n)
  const sel = (k, v) => page.selectOption(`.trow[data-key="${k}"] select`, v)
  const dot = k => page.isVisible(`.trow[data-key="${k}"] .rst`)
  await zeige(page, 'tab-ansicht')
  // Spiel-Standard aus game.js (graphics.preset: 'rennspiel')
  let g = await H(() => window.__hub.gfx())
  check(g.profile === 'spiel' && g.defs.motion === 'on' && g.defs.fpsTarget === '60' && /Rennspiel/.test(await page.textContent('.trow[data-key="profile"] select option[value="spiel"]')), `Profil: Spiel-Standard = Rennspiel aus game.js (${JSON.stringify({ p: g.profile, m: g.defs.motion })})`)
  // Profil wechseln: Standardwerte ändern sich, keine gelben Striche (nichts Eigenes)
  await sel('profile', 'shooter'); g = await H(() => window.__hub.gfx())
  check(g.profile === 'shooter' && g.defs.motion === 'off' && await H(() => window.__hub.prefs().motion) === 'off' && !(await dot('motion')) && await H(() => localStorage.getItem('spielwerk-grafik-profil')) === '"shooter"', `Profil Shooter: Bewegungsunschärfe aus, kein Änderungs-Strich (${g.defs.motion})`)
  // Eigene Änderung schlägt das Profil, bleibt beim Profilwechsel, „Zurücksetzen“ löscht sie
  await page.click('.trow[data-key="motion"] [role=radio]:has-text("An")')
  check(await H(() => window.__hub.prefs().motion) === 'on' && await dot('motion') && (await H(() => window.__hub.gfx().own)).motion === 'on' && (await H(() => document.getElementById('gfxReset').closest('.trow').textContent)).includes('1 eigene Änderung'), 'Eigene Änderung: Bewegungsunschärfe an, gelber Strich, Zähler')
  await sel('profile', 'leistung'); await step(2)
  const lp = await H(() => ({ p: window.__hub.prefs(), r: window.__hub.res(), fx: window.__hub.post() }))
  check(lp.p.motion === 'on' && lp.p.scale === 67 && Math.abs(lp.r.internal - 0.67) < 0.001 && lp.fx.upscaler === 'fsr' && lp.fx.effects.includes('FSR 1') && !lp.fx.error, `Profil Leistung: 67 % mit FSR 1, eigene Änderung bleibt (${lp.fx.effects.join(' · ')}, ${lp.r.text})`)
  await page.click('#gfxReset'); await step(1)
  check(Object.keys(await H(() => window.__hub.gfx().own)).length === 0 && await H(() => window.__hub.prefs().motion) === 'off' && !(await dot('motion')) && await page.isDisabled('#gfxReset'), '„Zurücksetzen“ löscht eigene Grafik-Werte → Profil gilt')
  await sel('profile', 'spiel')
  // Auflösung: Supersampling 150 %, SSAA, bilinear, TAAU
  const r0 = (await H(() => window.__hub.res())).ratio
  await sel('scale', '150'); let r = await H(() => window.__hub.res())
  check(Math.abs(r.ratio - 1.5) < 0.01 && r.internal === 1, `Supersampling 150 %: Pixeldichte 1,5 (${JSON.stringify(r)})`)
  await sel('scale', 'auto'); await sel('aa', 'ssaa'); await step(1); r = await H(() => window.__hub.res())
  check(r.ratio > r0 * 1.5 && (await H(() => window.__hub.post().effects)).includes('SSAA'), `SSAA verdoppelt die Pixeldichte (${r0} → ${r.ratio})`)
  await sel('aa', 'auto'); await sel('scale', '50'); await sel('upscaler', 'taau'); await step(3)
  let fx = await H(() => window.__hub.post())
  check(fx.effects.includes('TAAU') && Math.abs(fx.internal - 0.5) < 0.001 && !fx.error, `50 % mit TAAU (${fx.effects.join(' · ')})`)
  await sel('upscaler', 'bilinear'); await step(1); fx = await H(() => window.__hub.post())
  check(fx.effects.includes('Hochskaliert') && !fx.effects.includes('FSR 1'), `50 % einfach hochskaliert (${fx.effects.join(' · ')})`)
  await page.click('#gfxReset')
  // Feste Wahl FSR 1 schlägt TAA (kein stilles TAAU), FSR bekommt FXAA statt SMAA in Render-Auflösung
  await sel('aa', 'taa'); await sel('scale', '50'); await sel('upscaler', 'fsr'); await step(2); fx = await H(() => window.__hub.post())
  check(fx.upscaler === 'fsr' && fx.effects.includes('FSR 1') && !fx.effects.includes('TAAU') && !fx.effects.includes('TAA') && !fx.error, `TAA + feste Wahl FSR 1 → FSR 1 (${fx.effects.join(' · ')})`)
  await sel('aa', 'smaa'); await step(1); fx = await H(() => window.__hub.post())
  check(fx.effects.includes('FXAA') && !fx.effects.includes('SMAA') && fx.effects.indexOf('FXAA') < fx.effects.indexOf('FSR 1'), `FSR 1: Kanten vorher in Render-Auflösung geglättet (${fx.effects.join(' · ')})`)
  await page.click('#gfxReset')
  // Kino-Stufe: TAA in voller Auflösung (kein Hochskalieren), leicht überabgetastet
  await page.selectOption('#quality', 'kino'); await step(3)
  fx = await H(() => window.__hub.post()); r = await H(() => window.__hub.res())
  check(fx.tier === 'kino' && fx.effects.includes('TAA') && !fx.effects.includes('TAAU') && r.internal === 1 && r.ratio >= 1.25 && !/→/.test(r.text) && !fx.error, `Kino: TAA in voller Auflösung (${r.text}, Pixeldichte ${r.ratio}; ${fx.effects.join(' · ')})`)
  // Kino + 67 %: Hochskalierer „Auto“ = TAAU, FPS-Anzeige nennt innere → Ausgabe-Auflösung
  await sel('scale', '67'); await step(3); fx = await H(() => window.__hub.post()); r = await H(() => window.__hub.res())
  check(fx.effects.includes('TAAU') && /^\d+×\d+ → \d+×\d+ \(67 %\)$/.test(r.text) && !fx.error, `Kino + 67 %: TAAU (${r.text}; ${fx.effects.join(' · ')})`)
  await page.click('.trow[data-key="fps"] .switch'); await page.waitForTimeout(700)
  check(/→ \d+×\d+ \(67 %\)/.test(await page.textContent('#fpsTxt')), `FPS-Anzeige zeigt innere/Ausgabe-Auflösung (${await page.textContent('#fpsTxt')})`)
  await page.click('.trow[data-key="fps"] .switch'); await page.click('#gfxReset')
  // Neue Art-Styles laufen (Kino + Hoch), jeder mit eigenem Bild-Look
  const LOOKS = { toon: 'Tusche-Kanten', comic: 'Raster', aquarell: 'Papier', retro: 'Retro-Pixel', gemalt: 'Ölbild', miniatur: 'Miniatur', noir: 'Farblook', neon: 'Neon-Kanten' }
  for (const t of ['kino', 'high']) {
    await page.selectOption('#quality', t)
    for (const [st, mark] of Object.entries(LOOKS)) {
      await H(s => window.__hub.game().setStyle(s), st); await step(2)
      const f = await H(() => window.__hub.post())
      check(!f.error && f.effects.includes(mark) && await H(() => window.__hub.game().style) === st, `${t}/${st}: Bild-Look „${mark}“ (${f.effects.join(' · ')})`)
    }
  }
  // Niedrig bleibt schlank – auch die Look-Stile brauchen keine schweren Effekte
  await page.selectOption('#quality', 'low')
  for (const [st, mark] of [['comic', 'Raster'], ['retro', 'Retro-Pixel'], ['gemalt', 'Ölbild'], ['miniatur', 'Miniatur']]) {
    await H(s => window.__hub.game().setStyle(s), st); await step(1)
    fx = await H(() => window.__hub.post())
    check(!fx.error && !fx.effects.some(e => ['AO', 'Spiegelungen', 'Indirektes Licht', 'Lichtstrahlen', 'TAAU', 'Bewegungsunschärfe'].includes(e)) && fx.effects.includes(mark), `Niedrig + ${st}: nur Look, keine schweren Effekte (${fx.effects.join(' · ')})`)
  }
  await H(() => window.__hub.game().setStyle('lowpoly')); await step(1)
  check((await H(() => window.__hub.post().effects)).join() === 'MSAA', 'Niedrig + Low-Poly: direkt malen (Look steckt in Material + Licht)')
  await page.click('.trow[data-key="motion"] [role=radio]:has-text("Aus")'); await page.click('.trow[data-key="motion"] [role=radio]:has-text("An")'); await step(1)
  check(!(await H(() => window.__hub.gfx().own.motion)) && !(await H(() => window.__hub.post().effects)).includes('Bewegungsunschärfe'), 'Niedrig: Profil-Wert „An“ erzwingt keine Bewegungsunschärfe')
  await sel('profile', 'shooter'); await page.click('.trow[data-key="motion"] [role=radio]:has-text("An")'); await step(1)
  check((await H(() => window.__hub.post().effects)).includes('Bewegungsunschärfe'), 'Niedrig: eigene Wahl „An“ gilt auch hier')
  await page.click('#gfxReset'); await sel('profile', 'spiel')
  await H(() => window.__hub.game().setStyle('realistic')); await step(1)
  check((await H(() => window.__hub.post().effects)).join() === 'MSAA', 'Niedrig + Realistisch: direkt malen (MSAA)')
  // Schwere Effekte von Hand an (auch im WebGL2-Ersatz), ohne Absturz
  await page.selectOption('#quality', 'high')
  for (const k of ['ssr', 'ssgi', 'rays', 'eye', 'flare']) await page.click(`.trow[data-key="${k}"] [role=radio]:has-text("An")`)
  await sel('dof', 'kino'); await sel('shadowSoft', 'vsm'); await page.click('.trow[data-key="csm"] [role=radio]:has-text("An")'); await step(4)
  fx = await H(() => window.__hub.post())
  check(['Spiegelungen', 'Indirektes Licht', 'Auto-Belichtung', 'Linsenreflexe', 'Tiefenunschärfe'].every(e => fx.effects.some(x => x.startsWith(e))) && !fx.error, `Von Hand: Spiegelungen, indirektes Licht, Auto-Belichtung, Linsenreflexe, Tiefenunschärfe (${fx.effects.join(' · ')})`)
  const sh = await H(() => { let n = 0, c = 0; window.__hub.scene().traverse(o => { if (o.isDirectionalLight) { n++; if (o.shadow?.shadowNode?.isCSM) c++ } }); return { n, csm: c > 0 } })
  check(sh.csm, `Kaskaden-Schatten (CSM) an der Sonne (${JSON.stringify(sh)})`)
  await page.click('.trow[data-key="csm"] [role=radio]:has-text("Aus")'); await step(2)
  fx = await H(() => window.__hub.post())
  check(!fx.effects.includes('Lichtstrahlen') && !fx.error, `Lichtstrahlen brauchen die normale Schattenkarte: mit VSM aus (${fx.effects.join(' · ')})`)
  await sel('shadowSoft', 'weich'); await step(2)
  check((await H(() => window.__hub.post().effects)).includes('Lichtstrahlen'), 'Lichtstrahlen mit weichen Schatten ohne CSM')
  await page.click('#gfxReset'); await step(1)
  // Farbe live: Belichtung, Tonemapping, Look ändern das Bild
  const lum = async () => page.evaluate(async b64 => {
    const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob())
    const c = new OffscreenCanvas(img.width, img.height), x = c.getContext('2d'); x.drawImage(img, 0, 0)
    const d = x.getImageData(0, 0, img.width, img.height).data; let s = 0, sat = 0
    for (let i = 0; i < d.length; i += 4) { s += 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2]; sat += Math.max(d[i], d[i + 1], d[i + 2]) - Math.min(d[i], d[i + 1], d[i + 2]) }
    return { l: s / (d.length / 4), s: sat / (d.length / 4) }
  }, (await page.locator('#c').screenshot()).toString('base64'))
  await H(() => { window.__hub.manual = true }); await step(1); const L0 = await lum()
  await page.fill('.trow[data-key="ev"] input.num', '1.5'); await page.press('.trow[data-key="ev"] input.num', 'Enter'); await step(1); const L1 = await lum()
  check(L1.l > L0.l * 1.15, `Belichtung +1,5 macht heller (${L0.l.toFixed(0)} → ${L1.l.toFixed(0)})`)
  await page.fill('.trow[data-key="ev"] input.num', '0'); await page.press('.trow[data-key="ev"] input.num', 'Enter')
  await sel('look', 'noir'); await step(1); const L2 = await lum()
  check(L2.s < L0.s * 0.35, `Look Noir entsättigt (Sättigung ${L0.s.toFixed(0)} → ${L2.s.toFixed(0)})`)
  await sel('look', 'auto'); await sel('tonemap', 'reinhard'); await step(1); const L3 = await lum()
  check(Math.abs(L3.l - L0.l) > 2 && await H(() => window.__hub.prefs().tonemap) === 'reinhard', `Tonemapping Reinhard ändert das Bild (${L0.l.toFixed(1)} → ${L3.l.toFixed(1)})`)
  await H(() => { window.__hub.manual = false })
  // Details: Texturfilter, Partikel, Deko, Ziel-FPS
  await sel('aniso', '16'); const an = await H(() => { const a = new Set(); window.__hub.scene().traverse(o => { for (const m of [].concat(o.material || [])) if (m.map?.image) a.add(m.map.anisotropy) }); return [...a] })
  check(an.length && an.every(a => a === 16), `Texturfilter 16× an allen Bildern (${an.join()})`)
  for (const [k, v] of [['particles', '50'], ['deco', '40'], ['lod', '150']]) { await page.fill(`.trow[data-key="${k}"] input.num`, v); await page.press(`.trow[data-key="${k}"] input.num`, 'Enter') }
  await sel('fpsTarget', '30'); await step(2)
  const pr = await H(() => window.__hub.prefs())
  check(pr.particles === 0.5 && pr.deco === 0.4 && pr.lod === 1.5 && pr.fpsTarget === 30 && !(await H(() => window.__hub.post().error)), `Partikel/Deko/Detail/Ziel-FPS in PREFS (${pr.particles}, ${pr.deco}, ${pr.lod}, ${pr.fpsTarget})`)
  // Gespeichert über Neuladen
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  g = await H(() => window.__hub.gfx())
  check(g.profile === 'spiel' && g.own.aniso === '16' && g.own.fpsTarget === '30' && g.own.deco === 40, `Grafik-Werte bleiben nach Neuladen (${JSON.stringify(g.own)})`)
})
// Review-Fixes: Niedrig + Farbe baut die Kette, Auflösung auf HiDPI, SSGI/Noir/Comic-Helligkeit, Farbsäume/Korn je Stil, Teilchen, Stil-Gruppen
{
  const { renderRes } = await import('../../src/kit/tiers.js')
  const a = renderRes('low', 2, 'auto'), b = renderRes('low', 2, 67), c = renderRes('low', 2, 67, 'auto', true), m = renderRes('medium', 2, 67), k = renderRes('kino', 1)
  // Teilchen schreiben keine Tiefe (sonst Tusche-Ränder um jeden Brocken = schwarze Pünktchen in Toon/Comic)
  const THREE = await import('three/webgpu'), { createFx } = await import('../../src/kit/fx.js')
  const sc = new THREE.Scene(), fxs = createFx(sc); fxs.spawn(new THREE.Vector3(), { n: 3, glow: false }); fxs.spawn(new THREE.Vector3(), { n: 3 })
  const parts = []; sc.traverse(o => { if (o.name === 'fx-teilchen') parts.push(o.material.depthWrite) })
  check(parts.length === 2 && parts.every(d => d === false), `Teilchen ohne Tiefe (${parts.join()})`)
  check(b.ratio === a.ratio && b.internal === 0.67 && Math.abs(c.ratio - 0.67) < 1e-9 && c.internal === 1 && m.ratio === 1.5 && k.internal === 1, `renderRes: 67 % nie mehr Pixel als „Auto“, Niedrig direkt = kleinere Zeichenfläche, Kino voll (${JSON.stringify({ a, b, c, m, k })})`)
}
const imgStats = (page, b64) => page.evaluate(async b64 => {
  const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob())
  const c = new OffscreenCanvas(img.width, img.height), x = c.getContext('2d'); x.drawImage(img, 0, 0)
  const d = x.getImageData(0, 0, img.width, img.height).data; let s = 0, s2 = 0, dark = 0, white = 0; const n = d.length / 4
  for (let i = 0; i < d.length; i += 4) { const L = 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2]; s += L; s2 += L * L; if (L < 20) dark++; if (L > 250) white++ }
  return { l: s / n, sd: Math.sqrt(Math.max(0, s2 / n - (s / n) ** 2)), dark: dark / n, white: white / n }
}, b64)
await run('Niedrig + Farbe', { viewport: { width: 1000, height: 420 } }, '#webgl&q=low', async page => {
  const H = (f, a) => page.evaluate(f, a)
  await zeige(page, 'tab-ansicht'); await H(() => { window.__hub.manual = true }); await H(() => window.__hub.stepFrames(3))
  const L0 = await imgStats(page, (await page.locator('#c').screenshot()).toString('base64'))
  await page.fill('.trow[data-key="ev"] input.num', '1.5'); await page.press('.trow[data-key="ev"] input.num', 'Enter'); await H(() => window.__hub.stepFrames(2))
  const L1 = await imgStats(page, (await page.locator('#c').screenshot()).toString('base64')), fx = await H(() => window.__hub.post())
  check(L1.l > L0.l * 1.1 && fx.effects.includes('Farblook') && !fx.error, `Niedrig: Belichtung +1,5 baut die Kette sofort (${L0.l.toFixed(0)} → ${L1.l.toFixed(0)}; ${fx.effects.join(' · ')})`)
  await page.fill('.trow[data-key="ev"] input.num', '0'); await page.press('.trow[data-key="ev"] input.num', 'Enter'); await H(() => window.__hub.stepFrames(1))
  check((await H(() => window.__hub.post().effects)).join() === 'MSAA', 'Niedrig: Belichtung zurück → wieder direkt malen')
  // Hoch → Niedrig → Farbe: keine alte Hoch-Kette (AO) mehr
  await H(() => window.__hub.setTier('high')); await H(() => window.__hub.stepFrames(2)); await H(() => window.__hub.setTier('low')); await H(() => window.__hub.stepFrames(1))
  await page.fill('.trow[data-key="ev"] input.num', '0.5'); await page.press('.trow[data-key="ev"] input.num', 'Enter'); await H(() => window.__hub.stepFrames(2))
  const f2 = await H(() => window.__hub.post())
  check(f2.effects.includes('Farblook') && !f2.effects.includes('AO') && !f2.effects.includes('Glühen'), `Hoch → Niedrig → Belichtung: schlanke Niedrig-Kette (${f2.effects.join(' · ')})`)
  // Profil „Leistung“ auf Niedrig: nur kleinere Zeichenfläche, keine Kette
  await page.click('#gfxReset'); await page.selectOption('.trow[data-key="profile"] select', 'leistung'); await H(() => window.__hub.stepFrames(1))
  const r = await H(() => window.__hub.res())
  check(r.internal === 1 && r.ratio < 1 && (await H(() => window.__hub.post().effects)).join() === 'MSAA', `Niedrig + Profil Leistung: kleinere Zeichenfläche, direkt gemalt (${JSON.stringify(r)})`)
})
await run('Grafik-Looks', { viewport: { width: 1000, height: 420 } }, '#webgl&q=high', async page => {
  const H = (f, a) => page.evaluate(f, a), step = n => H(n => window.__hub.stepFrames(n), n)
  await zeige(page, 'tab-ansicht')
  check(await page.locator('#styles .tile-sub').count() === 3 && (await page.textContent('#styles')).includes('Basis Toon'), 'Stil-Kacheln nach Basis gruppiert (3 Zwischen-Überschriften)')
  check(/Auto \(aus\)/.test(await page.textContent('.trow[data-key="ssgi"]')), 'Ohne WebGPU: „Auto (aus)“ bei indirektem Licht')
  check(/Rennspiel/.test(await page.textContent('.trow[data-key="profile"] select option[value="spiel"]')), 'Profil-Auswahl zeigt die Spiel-Art')
  await step(40); await H(() => { window.__hub.manual = true })
  // Farbsäume (Profil Rennspiel) nur in realistischen Stilen, Filmkorn nur wo der Stil Korn hat
  await H(() => window.__hub.game().setStyle('toon')); await step(2); let fx = await H(() => window.__hub.post())
  check(!fx.effects.includes('Farbsäume'), `Toon: keine Farbsäume aus dem Profil (${fx.effects.join(' · ')})`)
  await H(() => window.__hub.game().setStyle('lowpoly')); await step(2); fx = await H(() => window.__hub.post())
  check(!fx.effects.includes('Filmkorn'), `Low-Poly: kein Filmkorn gemeldet (${fx.effects.join(' · ')})`)
  await H(() => window.__hub.game().setStyle('realistic')); await step(2); fx = await H(() => window.__hub.post())
  check(fx.effects.includes('Farbsäume') && fx.effects.includes('Filmkorn'), `Realistisch: Farbsäume + Korn (${fx.effects.join(' · ')})`)
  const shot = async () => imgStats(page, (await page.locator('#c').screenshot()).toString('base64'))
  const base = await shot()
  // Indirektes Licht macht das Bild nicht milchig
  await page.click('.trow[data-key="ssgi"] [role=radio]:has-text("An")'); await step(3)
  const gi = await shot(); fx = await H(() => window.__hub.post())
  check(fx.effects.includes('Indirektes Licht') && fx.effects.includes('AO') && gi.l < base.l * 1.06 && gi.sd > base.sd * 0.93 && !fx.error, `Indirektes Licht ohne Schleier (Helligkeit ${base.l.toFixed(0)} → ${gi.l.toFixed(0)}, Kontrast ${base.sd.toFixed(1)} → ${gi.sd.toFixed(1)})`)
  await page.click('#gfxReset'); await step(2)
  // Noir: echte Schwärzen, nicht grau-milchig
  await H(() => window.__hub.game().setStyle('noir')); await step(3)
  const no = await shot()
  check(no.l < 130 && no.dark > 0.02, `Noir: dunkel und kontrastreich (Mittel ${no.l.toFixed(0)}, ${(no.dark * 100).toFixed(1)} % fast schwarz)`)
  // Comic: Himmel brennt nicht aus
  await H(() => window.__hub.game().setStyle('comic')); await step(3)
  const co = await shot()
  check(co.white < 0.08, `Comic: kaum reines Weiß (${(co.white * 100).toFixed(1)} %)`)
  await H(() => { window.__hub.manual = false })
})
// Alle Spiele × alle Art-Styles × Niedrig/Hoch/Kino: startet, malt, keine Nachbearbeitungs-Fehler
for (const spiel of ['schrott-derby', 'dreckflug-mx', 'haeuserkampf', 'sternensprung']) {
  await run(`Stile ${spiel}`, { viewport: { width: 800, height: 450 } }, '#webgl&q=high', async page => {
    // Nur noch auf Anfrage malen: jede Kombination wird unten per stepFrames gemalt und geprüft, die Hintergrund-Schleife würde nur bremsen
    const pre = await page.evaluate(() => { window.__hub.manual = true; return window.__hub.gfx().defs })
    const want = { 'schrott-derby': 'on', 'dreckflug-mx': 'on', haeuserkampf: 'off', sternensprung: 'off' }[spiel]
    check(pre.motion === want, `${spiel}: Spiel-Profil aus game.js (Bewegungsunschärfe ${pre.motion})`)
    const bad = []
    for (const t of ['low', 'high', 'kino']) {
      await page.evaluate(t => window.__hub.setTier(t), t)
      for (const st of await page.evaluate(() => window.__hub.styles())) {
        // gc: alte Materialien/Programme sofort freigeben – sonst wächst der Grafik-Prozess auf 7–11 GB (Speicher voll → Shader-Fehler)
        await page.evaluate(s => window.__hub.game().setStyle(s), st); await page.evaluate(() => { window.__hub.stepFrames(2); window.gc?.() })
        const f = await page.evaluate(() => ({ e: window.__hub.post().error, s: window.__hub.game().style, q: window.__hub.tier() }))
        if (f.e || f.s !== st || f.q !== t) bad.push(`${t}/${st}: ${f.e || f.s + '/' + f.q}`)
      }
    }
    check(!bad.length, `${spiel}: ${await page.evaluate(() => window.__hub.styles().length)} Art-Styles × Niedrig/Hoch/Kino ohne Fehler ${bad.slice(0, 3).join(' | ')}`)
    // Alter Name 'pixel' (gespeicherte Stände) läuft als Retro
    await page.evaluate(() => window.__hub.game().setStyle('pixel')); await page.evaluate(() => window.__hub.stepFrames(1))
    check(!(await page.evaluate(() => window.__hub.post().error)) && (await page.evaluate(() => window.__hub.post().effects)).includes('Retro-Pixel'), `${spiel}: alter Stil-Name „pixel“ läuft als Retro`)
    await page.evaluate(() => { window.__hub.game().setStyle('realistic'); window.__hub.setTier('kino') }); await page.evaluate(() => window.__hub.stepFrames(30))
    await page.screenshot({ path: `dist/shot-kino-${spiel}.png` })
  }, spiel)
}
for (const [spiel, short] of [['schrott-derby', 'derby'], ['dreckflug-mx', 'moto']]) {
  await run(`Kino-Grafik ${short}`, { viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 }, '#webgl&q=ultra', async page => {
    await page.evaluate(() => window.__hub.game().setStyle('realistic'))
    if (short === 'moto') await page.evaluate(() => { window.__hub.game().setCamera('chase'); window.__hub.game().moto.skipStart() })
    await page.waitForTimeout(1500) // Bibliothek + Himmel laden
    await page.evaluate(() => window.__hub.stepFrames(140, { throttle: 1 })); await page.waitForTimeout(600)
    // Ab hier nur noch auf Anfrage malen: Ultra bei doppelter Pixeldichte ist für SwiftShader sehr langsam
    await page.evaluate(() => { window.__hub.manual = true }); await page.waitForTimeout(300); await page.evaluate(() => window.__hub.stepFrames(1))
    const fx = await page.evaluate(() => window.__hub.post())
    check(fx.tier === 'ultra' && ['AO', 'Glühen', 'Farblook', 'SMAA', 'Bewegungsunschärfe'].every(e => fx.effects.includes(e)) && !fx.error, `${short}: Ultra-Kette läuft (${fx.effects.join(' · ')})`)
    check(await page.evaluate(() => window.__hub.game().world().sky), `${short}: eingebauter HDRI-Himmel (lib:) geladen`)
    await page.screenshot({ path: `dist/shot-cine-${short}.png` })
    if (short === 'moto') {
      // Staub hinter dem Motorrad darf auf Ultra (AO) keine dunklen Kästen machen: Strecke hinterm Bike gleich hell wie auf Mittel
      const lum = async () => page.evaluate(async b64 => {
        const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob())
        const c = new OffscreenCanvas(img.width, img.height), x = c.getContext('2d'); x.drawImage(img, 0, 0)
        const d = x.getImageData(0, 0, img.width, img.height).data; let s = 0
        for (let i = 0; i < d.length; i += 4) s += 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2]
        return s / (d.length / 4)
      }, (await page.screenshot({ clip: { x: 690, y: 430, width: 190, height: 280 } })).toString('base64'))
      const lu = await lum()
      await page.evaluate(() => window.__hub.setTier('medium')); await page.evaluate(() => window.__hub.stepFrames(1))
      const lm = await lum()
      check(lu > lm * 0.8, `moto: Staub auf Ultra ohne dunkle Kästen (Helligkeit hinterm Bike ${lu.toFixed(0)} vs. Mittel ${lm.toFixed(0)})`)
    }
    if (short === 'derby') {
      for (const t of ['high', 'medium']) { await page.evaluate(t => window.__hub.setTier(t), t); await page.evaluate(() => window.__hub.stepFrames(2)) }
      const fm = await page.evaluate(() => window.__hub.post())
      check(fm.tier === 'medium' && fm.effects.includes('FXAA') && !fm.effects.includes('AO'), `Stufenwechsel Hoch → Mittel (${fm.effects.join(' · ')})`)
      await page.evaluate(() => { window.__hub.game().setStyle('toon'); window.__hub.setTier('high') }); await page.evaluate(() => window.__hub.stepFrames(2))
      await page.screenshot({ path: 'dist/shot-cine-derby-toon.png' })
    }
  }, spiel)
}
// Art-Styles: Materialien, Himmel, Kamera, Vorschaubilder – und jeder Stil sieht wirklich anders aus
await run('Stil-Details', { viewport: { width: 1100, height: 560 } }, '#webgl&q=high', async page => {
  const H = (f, a) => page.evaluate(f, a)
  await H(() => window.__hub.stepFrames(60, { throttle: 0.5 }))
  const mats = s => H(s => {
    window.__hub.game().setStyle(s); window.__hub.stepFrames(1)
    const r = { types: new Set(), flat: 0, maps: 0, rim: 0, snap: 0, grid: 0, n: 0 }
    window.__hub.scene().traverse(o => { if (!o.isMesh || !o.userData.role) return; const m = o.material; r.n++; r.types.add(m.type); if (m.flatShading) r.flat++; if (m.map) r.maps++; if (m.emissiveNode && s === 'toon') r.rim++; if (m.vertexNode) r.snap++; if (m.emissiveNode && s === 'neon' && (o.userData.role === 'ground' || o.userData.role === 'ramp')) r.grid++ })
    return { ...r, types: [...r.types] }
  }, s)
  const lp = await mats('lowpoly'); check(lp.flat > lp.n * 0.5 && lp.maps === 0, `Low-Poly: flache Facetten, keine Bilder (${lp.flat}/${lp.n} flach, ${lp.maps} Bilder)`)
  const mi = await mats('miniatur'); check(mi.types.includes('MeshPhysicalMaterial') && mi.maps === 0, `Miniatur: glänzendes Plastik ohne Bilder (${mi.types.join()})`)
  const to = await mats('toon'); check(to.types.includes('MeshToonMaterial') && to.rim > 0, `Toon: Stufen-Licht + Randlicht (${to.rim} Materialien)`)
  const re = await mats('retro'); check(re.types.includes('MeshLambertMaterial') && re.snap > re.n * 0.5, `Retro: Lambert + Ecken-Raster (${re.snap}/${re.n})`)
  const ne = await mats('neon'); check(ne.grid > 0, `Neon: Leucht-Gitter am Boden (${ne.grid})`)
  // Miniatur: Verfolger-Kamera höher als in Toon. Die Kamera folgt gedämpft je gemaltem Bild: 40 Einzelbilder (nur das letzte
  // gemalt), damit sie sicher ankommt – nicht abhängig davon, wie viele Bilder die gebremste Hintergrund-Schleife dazwischen malt
  const camY = async s => { await H(s => window.__hub.game().setStyle(s), s); await H(() => { for (let i = 0; i < 40; i++) window.__hub.stepFrames(1, {}, { draw: i === 39 }) }); return H(() => { const c = window.__hub.camera(), p = window.__hub.game().player().body.translation(); return c.position.y - p.y }) }
  const yT = await camY('toon'), yM = await camY('miniatur')
  check(yM > yT * 1.25, `Miniatur: Kamera höher (${yT.toFixed(2)} → ${yM.toFixed(2)} m über dem Auto)`)
  // Jeder Stil sieht anders aus: 24×14-Bild je Stil, mittlerer Farbabstand zwischen allen Paaren
  await H(() => { window.__hub.manual = true })
  const styles = await H(() => window.__hub.styles()), pics = {}
  for (const s of styles) {
    await H(s => window.__hub.game().setStyle(s), s); await H(() => window.__hub.stepFrames(1)); await H(() => window.__hub.stepFrames(1))
    pics[s] = await page.evaluate(async b64 => {
      const img = await createImageBitmap(await (await fetch('data:image/png;base64,' + b64)).blob())
      const c = new OffscreenCanvas(24, 14), x = c.getContext('2d'); x.drawImage(img, 0, 0, 24, 14)
      return [...x.getImageData(0, 0, 24, 14).data].filter((_, i) => i % 4 < 3)
    }, (await page.locator('#c').screenshot()).toString('base64'))
    await page.screenshot({ path: `dist/shot-style-${s}.png` })
  }
  let worst = [Infinity, '']
  for (let i = 0; i < styles.length; i++) for (let j = i + 1; j < styles.length; j++) {
    const a = pics[styles[i]], b = pics[styles[j]]; let d = 0
    for (let k = 0; k < a.length; k++) d += Math.abs(a[k] - b[k])
    d /= a.length; if (d < worst[0]) worst = [d, styles[i] + '/' + styles[j]]
  }
  check(worst[0] > 6, `Alle ${styles.length} Stile klar verschieden (kleinster Farbabstand ${worst[0].toFixed(1)} bei ${worst[1]})`)
  // Fotomodus in jedem Stil (Standbild mit Tiefenunschärfe, Look aus dem Fotomodus)
  await H(() => window.__hub.photo.enter())
  const pbad = []
  for (const s of styles) { await H(s => window.__hub.game().setStyle(s), s); await H(() => window.__hub.stepFrames(1)); const f = await H(() => window.__hub.post()); if (f.error || !f.effects.includes('Tiefenunschärfe')) pbad.push(s + ': ' + (f.error || f.effects.join(' · '))) }
  await H(() => window.__hub.photo.exit())
  check(!pbad.length, `Fotomodus läuft in allen ${styles.length} Stilen ${pbad.slice(0, 2).join(' | ')}`)
  await H(() => { window.__hub.manual = false })
  // Vorschaubilder: „Alle ansehen“ malt jeden Stil, speichert sie, Stil bleibt wie vorher
  await zeige(page, 'tab-ansicht'); await H(() => window.__hub.game().setStyle('toon'))
  await page.click('#styleThumbs'); await page.waitForFunction(() => !document.getElementById('styleThumbs').disabled, null, { timeout: 240000 })
  const th = await H(() => window.__hub.thumbs())
  check(Object.keys(th).length === styles.length && Object.values(th).every(u => /^data:image\/jpeg/.test(u) && u.length > 800) && await H(() => window.__hub.game().style) === 'toon', `Stil-Vorschau: ${Object.keys(th).length} Bilder, Stil zurück auf Toon`)
  await page.reload(); await page.waitForFunction(() => window.__hub?.ready, null, { timeout: 60000 })
  const shown = await H(() => [...document.querySelectorAll('#styles .tile img')].filter(i => !i.hidden && i.src.startsWith('data:')).length)
  check(shown === styles.length, `Vorschaubilder bleiben nach Neuladen (${shown})`)
})
// Fotomodus klein und auf Mittel (SwiftShader rechnet Tiefenunschärfe + SMAA sehr langsam)
await run('Fotomodus', { viewport: { width: 960, height: 540 } }, '#webgl&q=medium', async page => {
  await page.evaluate(() => window.__hub.game().setStyle('realistic')); await page.evaluate(() => window.__hub.stepFrames(30, { throttle: 1 }))
  // Fotomodus: F an, Kamera frei, Foto in doppelter Auflösung, Esc raus
  const cw = await page.evaluate(() => document.getElementById('c').width)
  await page.click('#c', { position: { x: 400, y: 300 } }).catch(() => { }); await page.keyboard.press('KeyF')
  const on = await page.evaluate(() => ({ on: window.__hub.photo.on, ui: !document.getElementById('photoUi').hidden, paused: window.__hub.game().g.paused, hud: getComputedStyle(document.getElementById('hud')).display }))
  check(on.on && on.ui && on.paused && on.hud === 'none', `Fotomodus an: Pause, Regler, HUD weg (${JSON.stringify(on)})`)
  await page.mouse.move(700, 400); await page.mouse.down(); await page.mouse.move(820, 360, { steps: 5 }); await page.mouse.up()
  await page.waitForTimeout(400)
  const pf = await page.evaluate(() => window.__hub.post())
  check(pf.effects.includes('Tiefenunschärfe'), `Fotomodus: Tiefenunschärfe aktiv (${pf.effects.join(' · ')})`)
  await page.screenshot({ path: 'dist/shot-cine-foto.png' })
  const snap = await page.evaluate(async () => {
    const r = await window.__hub.photo.snapshot(), im = await createImageBitmap(r.blob), c = new OffscreenCanvas(64, 36), x = c.getContext('2d')
    x.drawImage(im, 0, 0, 64, 36); const d = x.getImageData(0, 0, 64, 36).data; let s = 0, q = 0
    for (let i = 0; i < d.length; i += 4) { const l = 0.2126 * d[i] + 0.7152 * d[i + 1] + 0.0722 * d[i + 2]; s += l; q += l * l }
    const n = d.length / 4; return { w: r.w, size: r.blob?.size || 0, sd: +Math.sqrt(q / n - (s / n) ** 2).toFixed(1) }
  })
  check(snap.size > 50000 && snap.w >= cw * 1.9, `Foto in doppelter Auflösung (${snap.w} px statt ${cw}, ${(snap.size / 1024).toFixed(0)} KB)`)
  // Erstes großes Bild war früher nur grauer Nebel (Shader noch nicht fertig) → Foto muss Bild-Inhalt haben
  check(snap.sd > 15, `Foto zeigt die Szene, kein grauer Brei (Helligkeits-Streuung ${snap.sd})`)
  await page.keyboard.press('Escape')
  const off = await page.evaluate(() => ({ on: window.__hub.photo.on, ui: !document.getElementById('photoUi').hidden, paused: window.__hub.game().g.paused, fx: window.__hub.post().effects }))
  check(!off.on && !off.ui && !off.paused && !off.fx.includes('Tiefenunschärfe'), `Esc beendet Fotomodus, Spiel läuft weiter (${JSON.stringify(off)})`)
})
await browser.close(); srv.close()
console.log(fail ? `\n${fail} FEHLER` : '\nALLES GRÜN'); process.exit(fail ? 1 : 0)
