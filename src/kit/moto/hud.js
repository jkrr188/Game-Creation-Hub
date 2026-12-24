// Motocross-HUD (DOM, deutsch): Platz + Runde + Zeit, Rangliste wie im TV, runder Tacho (SVG), Startampel/Countdown,
// Tempo-Streifen, Pausen-Karte, Wiederholung mit Kinobalken. Handy: Touch-Texte, Hinweis über der Tempo-Anzeige. Liegt als .hud über der Bühne (Fotomodus blendet es aus).
const CSS = `
.mx-hud{position:absolute;inset:0;pointer-events:none;z-index:1;color:#fff;font:800 15px/1.15 system-ui,Ubuntu,sans-serif;text-shadow:0 1px 2px rgba(0,0,0,.6)}
.mx-race .hud-l{top:84px}
.mx-pos{position:absolute;left:16px;top:12px;display:flex;align-items:stretch;border-radius:10px;overflow:hidden;box-shadow:0 4px 14px rgba(0,0,0,.3);transform-origin:left top}
.mx-pos .p{background:#ffd21f;color:#14161a;text-shadow:none;padding:2px 12px 0;display:flex;align-items:baseline;gap:2px;font-weight:900}
.mx-pos .p b{font-size:44px;line-height:1;font-style:italic;letter-spacing:-1px}.mx-pos .p span{font-size:18px;opacity:.75}
.mx-pos .l{background:rgba(14,18,24,.78);padding:6px 12px;display:flex;flex-direction:column;justify-content:center;gap:2px;backdrop-filter:blur(3px)}
.mx-pos .l b{font-size:15px;letter-spacing:.06em}.mx-pos .l span{font-size:20px;font-variant-numeric:tabular-nums}.mx-pos .l i{font-style:normal;font-size:12px;opacity:.75;font-weight:700}
.mx-pos[hidden]{display:none}
.mx-pos.bump{animation:mxbump .45s cubic-bezier(.2,1.8,.4,1)}
@keyframes mxbump{0%{transform:scale(1)}35%{transform:scale(1.14)}100%{transform:scale(1)}}
.mx-tower{position:absolute;left:16px;top:150px;display:flex;flex-direction:column;gap:2px;font-size:13px;min-width:168px}
.mx-tower div{display:flex;align-items:center;gap:7px;background:rgba(14,18,24,.66);padding:3px 8px 3px 0;border-radius:6px;font-variant-numeric:tabular-nums;backdrop-filter:blur(2px)}
.mx-tower div em{font-style:normal;width:22px;text-align:center;background:rgba(255,255,255,.12);align-self:stretch;display:grid;place-items:center;border-radius:6px 0 0 6px}
.mx-tower div i{width:5px;align-self:stretch;border-radius:2px}
.mx-tower div span{flex:1}.mx-tower div small{opacity:.75;font-size:12px}
.mx-tower div.me{background:rgba(255,210,31,.92);color:#14161a;text-shadow:none}.mx-tower div.me em{background:rgba(0,0,0,.12)}
.mx-tower div.out{opacity:.55}
@media (max-height:520px){.mx-tower{display:none}.mx-race .hud-l{top:74px}.mx-pos{transform:scale(.85)}}
.mx-big{position:absolute;left:50%;top:36%;transform:translate(-50%,-50%);font-size:clamp(46px,11cqw,110px);font-weight:900;font-style:italic;letter-spacing:1px;-webkit-text-stroke:3px rgba(10,12,16,.85);paint-order:stroke fill;text-shadow:0 5px 0 rgba(10,12,16,.6);opacity:0;white-space:nowrap}
.mx-big.on{animation:mxbig 1s ease-out forwards}.mx-big.go{color:#ffd21f}
@keyframes mxbig{0%{opacity:0;transform:translate(-50%,-50%) scale(1.8)}18%{opacity:1;transform:translate(-50%,-50%) scale(1)}75%{opacity:1}100%{opacity:0;transform:translate(-50%,-50%) scale(.9)}}
.mx-lights{position:absolute;left:50%;top:15%;transform:translateX(-50%);display:flex;gap:10px;background:rgba(14,18,24,.8);padding:8px 12px;border-radius:14px;opacity:0;transition:opacity .3s}
.mx-lights.on{opacity:1}.mx-lights i{width:26px;height:26px;border-radius:50%;background:#3a1012;box-shadow:inset 0 2px 4px rgba(0,0,0,.6)}
.mx-lights i.r{background:#ff3b2f;box-shadow:0 0 14px #ff3b2f}.mx-lights.go i{background:#2fdc5c;box-shadow:0 0 14px #2fdc5c}
.mx-hint{position:absolute;left:50%;bottom:22px;z-index:2;transform:translateX(-50%);font-size:14px;font-weight:700;background:rgba(14,18,24,.6);padding:6px 12px;border-radius:10px;white-space:nowrap}
.mx-hint:empty{display:none}
.mx-on .speed{display:none}
.mx-dash{position:absolute;right:14px;bottom:12px;width:clamp(88px,10cqw,112px);aspect-ratio:1;filter:drop-shadow(0 4px 10px rgba(0,0,0,.35))}
.mx-dash svg{display:block;width:100%;height:100%;overflow:visible}.mx-dash path{fill:none}.mx-dash text{fill:#fff;text-anchor:middle;font-family:system-ui,Ubuntu,sans-serif;font-variant-numeric:tabular-nums}
.mx-dash .bg{fill:rgba(12,16,20,.66)}.mx-dash .tr{stroke:rgba(255,255,255,.16)}.mx-dash .red{stroke:rgba(255,77,46,.6)}.mx-dash .rpm{stroke:#fff}.mx-dash .gas{stroke:#ffc22b}
.mx-dash.hot .rpm,.mx-dash.full .gas{stroke:#ff4d2e}
.mx-touch .mx-dash{right:50%;transform:translateX(50%);width:84px}.mx-touch .mx-hint{bottom:106px}
.mx-lines{position:absolute;inset:-10%;opacity:0;background:repeating-conic-gradient(from 0deg at 50% 52%,rgba(255,255,255,.0) 0deg 3.2deg,rgba(255,255,255,.5) 3.4deg 3.7deg,rgba(255,255,255,0) 3.9deg 7deg);-webkit-mask:radial-gradient(circle at 50% 52%,transparent 0 32%,#000 62%);mask:radial-gradient(circle at 50% 52%,transparent 0 32%,#000 62%);mix-blend-mode:screen}
.mx-box{position:absolute;inset:0;opacity:0;transition:opacity .4s}.mx-box.on{opacity:1}
.mx-box::before,.mx-box::after{content:'';position:absolute;left:0;right:0;height:max(11%,44px);background:#000}.mx-box::before{top:0}.mx-box::after{bottom:0}
.mx-rec{position:absolute;left:18px;top:0;height:max(11%,44px);z-index:1;display:flex;align-items:center;gap:8px;font-size:15px;letter-spacing:.14em;text-shadow:none;white-space:nowrap;overflow:hidden;max-width:calc(100% - 36px)}
.mx-rec i{width:11px;height:11px;border-radius:50%;background:#ff3b2f;animation:mxblink 1s steps(2) infinite}
.mx-rec small{letter-spacing:.02em;font-weight:700;opacity:.7;font-size:12px;margin-left:8px}
.mx-skip{position:absolute;right:18px;bottom:0;height:max(11%,44px);display:flex;align-items:center;z-index:1;font-size:12px;opacity:.8;letter-spacing:.04em}
@keyframes mxblink{50%{opacity:.15}}
.mx-replay .hud:not(.mx-hud)>*,.mx-replay .mx-hud>*:not(.mx-box),.mx-replay #touchRoot,.mx-replay .toast,.mx-replay #toast{visibility:hidden}
.mx-replay .mx-hud{pointer-events:auto;cursor:pointer}
.mx-pause{position:absolute;left:50%;top:58%;transform:translate(-50%,-50%);display:none;flex-direction:column;align-items:center;gap:8px;background:rgba(14,18,24,.8);padding:12px 16px;border-radius:14px;pointer-events:auto;backdrop-filter:blur(4px)}
.mx-pause.on{display:flex}.mx-pause b{font-size:20px;letter-spacing:.08em}
.mx-pause button,.mx-endbtn{font:800 14px system-ui,sans-serif;border:0;border-radius:10px;padding:9px 14px;background:#ffd21f;color:#14161a;cursor:pointer;min-height:40px}
.mx-end{display:flex;flex-direction:column;gap:8px;align-items:center;white-space:normal;color:var(--ink,#222)}
.mx-end table{border-collapse:collapse;font-size:14px;font-variant-numeric:tabular-nums;min-width:min(330px,80vw)}
.mx-end td{padding:4px 8px;border-bottom:1px solid rgba(0,0,0,.08);text-align:left}.mx-end td:last-child{text-align:right}
.mx-end tr.me td{background:#ffd21f;color:#14161a;font-weight:900}
.mx-end .big{font-size:40px;font-weight:900;font-style:italic;line-height:1}.mx-end .sub{font-size:14px;opacity:.8}
.mx-end i.c{display:inline-block;width:10px;height:10px;border-radius:3px;margin-right:6px;vertical-align:-1px}
.mx-solo .mx-pos .p,.mx-solo .mx-tower{display:none}
.mx-flow{position:absolute;right:14px;bottom:calc(20px + clamp(88px,10cqw,112px));width:clamp(88px,10cqw,112px);font-size:11px;letter-spacing:.14em}
.mx-flow span{display:flex;justify-content:space-between}.mx-flow u{text-decoration:none;color:#ffd21f;letter-spacing:.02em}
.mx-flow em{display:block;height:9px;margin-top:3px;border-radius:5px;background:rgba(12,16,20,.66);overflow:hidden;transform:skew(-18deg)}
.mx-flow i{display:block;height:100%;width:100%;transform:scaleX(0);transform-origin:left;background:linear-gradient(90deg,#ff7a1c,#ffd21f);transition:transform .16s}
.mx-flow.voll i{background:linear-gradient(90deg,#ffd21f,#fff6c8)}.mx-flow.voll em{box-shadow:0 0 12px #ffd21f}
.mx-flow.schub{animation:mxschub .5s ease-out;transform-origin:right bottom}
@keyframes mxschub{0%{transform:scale(1.28)}100%{transform:scale(1)}}
.mx-touch .mx-flow{right:50%;margin-right:-42px;width:84px;bottom:100px}.mx-touch .mx-hint{bottom:134px}
.mx-ohne-tacho .mx-dash{display:none}.mx-ohne-tacho .mx-flow{bottom:16px}.mx-ohne-tacho.mx-touch .mx-hint{bottom:52px}
.mx-chip{position:absolute;left:50%;top:14px;transform:translateX(-50%);display:flex;align-items:baseline;gap:8px;padding:6px 16px;border-radius:10px;background:rgba(14,18,24,.78);font-size:12px;letter-spacing:.12em;white-space:nowrap}
.mx-chip:empty{display:none}.mx-chip b{font-size:26px;letter-spacing:-.01em;font-style:italic;font-variant-numeric:tabular-nums}
.mx-chip.gut b{color:#7dffa8}.mx-chip.warn{background:rgba(196,30,24,.9)}.mx-chip.warn b{animation:mxblink .7s steps(2) infinite}
#stage:has(#swPause:not([hidden])) .mx-pause{display:none}
@container (max-width:760px){.mx-race .toast{top:32%}}
@container (max-width:640px){.mx-chip{top:58px;padding:4px 12px}.mx-chip b{font-size:20px}.mx-hint,.mx-touch .mx-hint{bottom:auto;top:46%;font-size:13px}.mx-rec{font-size:12px;letter-spacing:.08em}.mx-rec small{font-size:10px}.mx-tower{display:none}.mx-pos .p b{font-size:34px}.mx-pos .l span{font-size:16px}.mx-race .hud-l{top:70px}}
`
import { isCoarsePointer } from '../input.js'
const el = (tag, cls, html) => { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e }
export const fmt = t => `${Math.floor(t / 60)}:${(t % 60).toFixed(1).padStart(4, '0')}`
const clamp01 = v => Math.max(0, Math.min(1, v))
const hex = c => '#' + c.toString(16).padStart(6, '0')

// solo = Modus ohne Gegner (Geisterjagd, Lawine): kein Platz, keine Rangliste · flow = Flow-Leiste über dem Tacho
// tacho = false: kein runder Tacho im Bild (das Werksbike hat seinen am Lenker)
export function createMotoHud(stage, { race = false, solo = false, flow = false, tacho = true, onReplay, onSkip } = {}) {
  if (!document.getElementById('mx-css')) { const s = el('style'); s.id = 'mx-css'; s.textContent = CSS; document.head.append(s) }
  stage.classList.toggle('mx-race', race)
  const touch = isCoarsePointer()
  stage.classList.add('mx-on')
  const root = el('div', 'hud mx-hud' + (touch ? ' mx-touch' : '') + (solo ? ' mx-solo' : '') + (tacho ? '' : ' mx-ohne-tacho'))
  // Bögen des Tachos: 240°, pathLength 100 → Länge in Prozent
  const arc = (r, w, cls, dash = '') => { const c = r * Math.cos(Math.PI / 6), y = 60 + r / 2; return `<path class="${cls}" pathLength="100" stroke-width="${w}"${dash && ` stroke-dasharray="${dash}"`} d="M${60 - c} ${y}A${r} ${r} 0 1 1 ${60 + c} ${y}"/>` }
  root.innerHTML = `<div class="mx-lines"></div><div class="mx-pos" ${race ? '' : 'hidden'}><div class="p"><b>1</b><span>/1</span></div><div class="l"><b>RUNDE 1/3</b><span>0:00.0</span><i></i></div></div><div class="mx-tower"></div>`
    + `<div class="mx-lights"><i></i><i></i><i></i></div><div class="mx-big"></div><div class="mx-hint"></div>`
    + `<div class="mx-chip"></div>${flow ? '<div class="mx-flow"><span>FLOW<u></u></span><em><i></i></em></div>' : ''}`
    + `<div class="mx-dash" aria-hidden="true"><svg viewBox="0 0 120 120"><circle class="bg" cx="60" cy="60" r="59"/>${arc(51, 6, 'tr')}${arc(51, 6, 'red', '0 86 14 100')}${arc(51, 6, 'rpm', '0 200')}${arc(43.5, 3, 'tr')}${arc(43.5, 3, 'gas', '0 200')}`
    + `<text class="kmh" x="60" y="69" font-size="35" font-weight="800">0</text><text x="60" y="82" font-size="10" font-weight="600" opacity=".7">km/h</text><text class="gear" x="60" y="106" font-size="17" font-weight="800">1</text></svg></div>`
    + `<div class="mx-pause"><b>PAUSE</b><button type="button">▶ Wiederholung ansehen (R)</button></div>`
    + `<div class="mx-box"><div class="mx-rec"><i></i>WIEDERHOLUNG<small></small></div><div class="mx-skip">${touch ? 'Tippen = weiter' : 'Leertaste / Klick = weiter'}</div></div>`
  stage.append(root)
  const q = s => root.querySelector(s)
  const pos = q('.mx-pos'), posN = q('.mx-pos .p b'), posT = q('.mx-pos .p span'), lapE = q('.mx-pos .l b'), timeE = q('.mx-pos .l span'), bestE = q('.mx-pos .l i')
  const tower = q('.mx-tower'), big = q('.mx-big'), lights = q('.mx-lights'), hint = q('.mx-hint'), lines = q('.mx-lines'), pause = q('.mx-pause'), box = q('.mx-box'), cam = q('.mx-rec small')
  const dash = q('.mx-dash'), rpmE = q('.mx-dash .rpm'), gasE = q('.mx-dash .gas'), kmhE = q('.mx-dash .kmh'), gearE = q('.mx-dash .gear')
  const chip = q('.mx-chip'), flowBox = q('.mx-flow'), flowE = q('.mx-flow i'), flowT = q('.mx-flow u')
  pause.querySelector('button').addEventListener('click', e => { e.stopPropagation(); onReplay?.() })
  root.addEventListener('pointerdown', () => { if (stage.classList.contains('mx-replay')) onSkip?.() })
  const last = {}
  const set = (k, v, fn) => { if (last[k] !== v) { last[k] = v; fn(v) } }
  let bigT = 0
  return {
    update(s) {
      if (race) {
        set('pos', s.place + '/' + s.total, () => { posN.textContent = s.place; posT.textContent = '/' + s.total; pos.classList.remove('bump'); void pos.offsetWidth; pos.classList.add('bump') })
        set('lap', s.lapText, v => { lapE.textContent = v })
        set('time', s.timeText, v => { timeE.textContent = v })
        set('best', s.bestText || '', v => { bestE.textContent = v })
        set('tower', s.tower, v => { tower.innerHTML = v })
      }
      // Tacho: { kmh, rpm 0–1, gas 0–1, gear }
      if (tacho && s.dash) {
        const d = s.dash
        set('kmh', d.kmh, v => { kmhE.textContent = v }); set('gear', d.gear, v => { gearE.textContent = v })
        set('rpm', Math.round(clamp01(d.rpm) * 100), v => { rpmE.setAttribute('stroke-dasharray', v + ' 200'); dash.classList.toggle('hot', v >= 86) })
        set('gas', Math.round(clamp01(d.gas) * 100), v => { gasE.setAttribute('stroke-dasharray', v + ' 200'); dash.classList.toggle('full', v >= 97) })
      }
      if (flowBox && s.flow != null) set('flow', Math.round(clamp01(s.flow) * 50), v => { flowE.style.transform = `scaleX(${v / 50})`; flowBox.classList.toggle('voll', v >= 45); flowT.textContent = v >= 6 ? '+' + Math.round(v / 50 * 8) + ' %' : '' })
      // Modus-Anzeige oben: { label, wert, art: 'gut' | 'warn' }
      set('chip', s.chip ? [s.chip.label, s.chip.wert, s.chip.art].join('|') : '', v => { chip.className = 'mx-chip' + (s.chip?.art ? ' ' + s.chip.art : ''); chip.innerHTML = v ? `${s.chip.label} <b>${s.chip.wert}</b>` : '' })
      set('hint', s.hint || '', v => { hint.textContent = v })
      set('lines', Math.round((s.lines || 0) * 20), v => { lines.style.opacity = (v / 20).toFixed(2) })
      set('pause', !!s.paused, v => pause.classList.toggle('on', v))
    },
    // Rangliste: [{ place, name, num, color, gap, me, out }]
    towerHtml: rows => rows.map(r => `<div class="${r.me ? 'me' : ''}${r.out ? ' out' : ''}"><em>${r.place}</em><i style="background:${hex(r.color)}"></i><span>${r.me ? 'DU' : r.name.toUpperCase()} <small>#${r.num}</small></span><small>${r.gap}</small></div>`).join(''),
    big(text, go = false) { big.textContent = text; big.classList.toggle('go', go); big.classList.remove('on'); void big.offsetWidth; big.classList.add('on'); clearTimeout(bigT); bigT = setTimeout(() => big.classList.remove('on'), 1100) },
    lights(n, go) { lights.classList.toggle('on', n > 0 || go); lights.classList.toggle('go', !!go); [...lights.children].forEach((e, i) => e.classList.toggle('r', !go && i < n)) },
    schub() { if (!flowBox) return; flowBox.classList.remove('schub'); void flowBox.offsetWidth; flowBox.classList.add('schub') },
    replay(on, label = '') { stage.classList.toggle('mx-replay', on); box.classList.toggle('on', on); cam.textContent = label },
    camLabel(t) { if (cam.textContent !== t) cam.textContent = t },
    touch,
    // Ende-Karte im Ergebnis-Fenster des Hubs. gross/klein ersetzen Platz und Zeiten (Modi ohne Gegner, Niederlage)
    endCard(e, { place, total, time, best, neu, rows, gross, klein, onReplay: rep }) {
      if (!e) return
      e.classList.add('mx-end')
      e.innerHTML = `<span class="big">${gross || place + '. Platz'}</span><span class="sub">${klein || `von ${total} · Zeit ${time} · ${neu ? 'Neue Bestrunde!' : 'Beste Runde'} ${best}`}</span>`
      if (rows?.length > 1) e.innerHTML += `<table>${rows.map(r => `<tr class="${r.me ? 'me' : ''}"><td>${r.place}.</td><td><i class="c" style="background:${hex(r.color)}"></i>${r.me ? 'Du' : r.name} #${r.num}</td><td>${r.time}</td></tr>`).join('')}</table>`
      if (rep) { const b = el('button', 'mx-endbtn', '▶ Wiederholung ansehen'); b.type = 'button'; b.onclick = rep; e.append(b) }
    },
    dispose() { root.remove(); stage.classList.remove('mx-on', 'mx-race', 'mx-replay'); clearTimeout(bigT); const e = document.getElementById('overTxt'); e?.classList.remove('mx-end') },
  }
}
