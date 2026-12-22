// Ego-Shooter-HUD (DOM, deutsch) + Handy-Steuerung (Stick links, Blick rechts ziehen, Knöpfe).
// Liegt als .hud über der Bühne (Fotomodus blendet es mit aus). Schreibt nur, was sich ändert.
// Für Einsätze (Kampagne) dazu: Zielliste, Zeit, Balken, Banner, Benutzen-Hinweis – alles in demselben .foot-hud.
import { RETRO_CSS } from './retro-hud.js'

const CSS = `
.foot-on #speed,.foot-on .hud-l,.foot-on #touchRoot>.touch-zone,.foot-on #touchRoot>.touch-btns{display:none!important}
.foot-hud{position:absolute;inset:0;pointer-events:none;z-index:1;color:#fff;font:700 14px/1.2 system-ui,Ubuntu,sans-serif;text-shadow:0 1px 2px rgba(0,0,0,.7)}
.fh-cross{position:absolute;left:50%;top:50%;width:0;height:0}
.fh-cross i{position:absolute;background:#fff;box-shadow:0 0 0 1px rgba(0,0,0,.55);border-radius:1px}
.fh-cross .t,.fh-cross .b{width:2px;height:9px;left:-1px}.fh-cross .l,.fh-cross .r{height:2px;width:9px;top:-1px}
.fh-cross b{position:absolute;left:-1.5px;top:-1.5px;width:3px;height:3px;border-radius:50%;background:#fff;box-shadow:0 0 0 1px rgba(0,0,0,.5)}
.fh-cross.off i,.fh-cross.off b{opacity:0}.fh-cross.hide{display:none}
.fh-hit{--c:#fff;position:absolute;left:50%;top:50%;width:26px;height:26px;margin:-13px 0 0 -13px;opacity:0;transition:opacity .18s}
.fh-hit::before,.fh-hit::after{content:"";position:absolute;left:12px;top:-2px;width:2px;height:30px;background:linear-gradient(var(--c) 0 35%,transparent 35% 65%,var(--c) 65%);transform:rotate(45deg)}
.fh-hit::after{transform:rotate(-45deg)}.fh-hit.on{opacity:1;transition:none;animation:fhhit .13s ease-out}
.fh-hit.kopf{--c:#ffc21a}.fh-hit.panzer{--c:#9fd0ee}.fh-hit.kill{--c:#ff4a3a}.fh-hit.kill.on{animation-duration:.2s}
.fh-hit.kill::before,.fh-hit.kill::after{width:3px;left:11.5px}
@keyframes fhhit{0%{scale:1.6}100%{scale:1}}
.fh-scope{position:absolute;inset:0;display:none;background:radial-gradient(circle at 50% 50%,transparent 0 min(36vh,36vw),rgba(0,0,0,.94) calc(min(36vh,36vw) + 2px))}
.fh-scope.on{display:block}
.fh-scope::before{content:"";position:absolute;left:50%;top:50%;width:min(72vh,72vw);height:1px;transform:translate(-50%,-50%);background:linear-gradient(90deg,#000 0 30%,rgba(0,0,0,.8) 30% 49.6%,transparent 49.6% 50.4%,rgba(0,0,0,.8) 50.4% 70%,#000 70%)}
.fh-scope::after{content:"";position:absolute;left:50%;top:50%;height:min(72vh,72vw);width:1px;transform:translate(-50%,-50%);background:linear-gradient(#000 0 30%,rgba(0,0,0,.8) 30% 49.6%,transparent 49.6% 50.4%,rgba(0,0,0,.8) 50.4% 70%,#000 70%)}
.fh-scope i{position:absolute;left:50%;top:50%;width:4px;height:4px;margin:-2px;border-radius:50%;background:#e33;box-shadow:0 0 6px #f44}
.fh-dmg{position:absolute;left:50%;top:50%;width:0;height:0}
.fh-dmg i{position:absolute;left:-70px;top:-70px;width:140px;height:140px;border-radius:50%;border:5px solid transparent;border-top-color:rgba(255,50,30,.9);filter:drop-shadow(0 0 4px rgba(255,0,0,.6));opacity:0;transition:opacity .9s}
.fh-dmg i.on{opacity:1;transition:none}
.fh-feed{position:absolute;right:16px;top:164px;display:grid;justify-items:end;gap:3px;font-size:13px}
.fh-feed div{background:rgba(0,0,0,.42);padding:3px 8px;border-radius:6px;animation:fhfeed 4s forwards}
.fh-feed em{font-style:normal;color:#ffc21a}
@keyframes fhfeed{0%{opacity:0;transform:translateX(10px)}6%{opacity:1;transform:none}85%{opacity:1}100%{opacity:0}}
.fh-hp{position:absolute;left:18px;bottom:16px;display:flex;align-items:center;gap:8px}
.fh-hp b{font-size:30px;min-width:52px;font-variant-numeric:tabular-nums}.fh-hp .ico{font-size:22px;color:#6ff0bd}
.fh-hp .bar{display:block;width:min(160px,28vw);height:8px;border-radius:4px;background:rgba(0,0,0,.45);overflow:hidden;border:1px solid rgba(255,255,255,.5)}
.fh-hp .bar i{display:block;height:100%;width:100%;background:linear-gradient(90deg,#10c995,#6ff0bd);transition:width .15s}
.fh-hp.low .ico{color:#ff6a52}.fh-hp.low .bar i{background:#e2432b}
.fh-stam{position:absolute;left:18px;bottom:6px;height:3px;width:min(160px,28vw);margin-left:60px;background:rgba(255,255,255,.75);border-radius:2px;transform-origin:left;transition:opacity .4s}
.fh-ammo{position:absolute;right:18px;bottom:14px;text-align:right}
.fh-ammo .n{font-size:34px;font-variant-numeric:tabular-nums}.fh-ammo .n.low{color:#ff6a52}.fh-ammo .n span{font-size:18px;opacity:.8}
.fh-ammo .w{font-size:13px;opacity:.95}.fh-ammo .a{font-size:11.5px;opacity:.75;font-weight:600}
.fh-slots{position:absolute;right:18px;bottom:96px;display:flex;gap:4px;font-size:11px}
.fh-slots b{background:rgba(0,0,0,.4);border-radius:5px;padding:2px 6px;opacity:.6}.fh-slots b.on{opacity:1;background:rgba(255,194,26,.85);color:#14191c;text-shadow:none}
.fh-hint{position:absolute;left:50%;top:62%;transform:translateX(-50%);font-size:15px;background:rgba(0,0,0,.4);padding:4px 10px;border-radius:7px;white-space:nowrap}
.fh-hint:empty{display:none}
.fh-vig{position:absolute;inset:0;box-shadow:inset 0 0 160px 40px rgba(160,0,0,.75);opacity:0;transition:opacity .4s}
.fh-arc{position:absolute;inset:0;width:100%;height:100%;overflow:visible}
.foot-touch{position:absolute;inset:0;z-index:2;pointer-events:none;touch-action:none}
.foot-touch .ft-look{position:absolute;right:0;top:0;width:58%;height:100%;pointer-events:auto}
.foot-touch .ft-stick{position:absolute;left:0;bottom:0;width:42%;height:62%;pointer-events:auto}
.foot-touch .ft-base{position:absolute;width:112px;height:112px;margin:-56px;border-radius:50%;border:2px solid rgba(255,255,255,.55);background:rgba(0,0,0,.18);display:none}
.foot-touch .ft-knob{position:absolute;left:50%;top:50%;width:48px;height:48px;margin:-24px;border-radius:50%;background:rgba(255,255,255,.7)}
.foot-touch button{position:absolute;pointer-events:auto;border-radius:50%;border:2px solid rgba(255,255,255,.85);background:rgba(0,0,0,.35);color:#fff;font:800 12px system-ui,sans-serif;touch-action:none;padding:0}
.foot-touch .fire{right:16px;bottom:78px;width:80px;height:80px;background:rgba(226,67,43,.62);font-size:14px}
.foot-touch .aim{right:106px;bottom:116px;width:56px;height:56px;background:rgba(255,194,26,.55);color:#14191c}
.foot-touch .jump{right:104px;bottom:46px;width:54px;height:54px;font-size:18px}
.foot-touch .crouch{right:168px;bottom:72px;width:46px;height:46px}
.foot-touch .reload{right:16px;bottom:16px;width:80px;height:46px;border-radius:12px}
.foot-touch .swap{right:16px;bottom:170px;width:60px;height:40px;border-radius:12px}
.foot-touch .nade{right:86px;bottom:182px;width:54px;height:36px;border-radius:12px}
.foot-hud.touch .fh-slots{display:none}
.foot-hud.touch .fh-ammo{right:auto;left:50%;bottom:6px;transform:translateX(-50%);text-align:center}
.foot-hud.touch .fh-ammo .n{font-size:26px}.foot-hud.touch .fh-ammo .a{display:none}
.foot-hud.touch .fh-hp{bottom:auto;top:10px;left:12px}.foot-hud.touch .fh-hp b{font-size:22px}
.foot-hud.touch .fh-stam{bottom:auto;top:44px;left:12px;margin-left:0}
.foot-hud.touch .fh-hint{top:24%}
.foot-touch button.on{background:rgba(255,194,26,.85);color:#14191c}
.stage.photo .foot-touch,.stage.photo .foot-hud{display:none}
.fh-marks{position:absolute;inset:0;overflow:hidden}
.fh-mark{position:absolute;left:0;top:0;transform:translate(-50%,-100%);text-align:center;font-size:12px;white-space:nowrap;will-change:transform}
.fh-mark i{display:block;width:13px;height:13px;margin:0 auto 3px;border:2px solid currentColor;transform:rotate(45deg);background:rgba(0,0,0,.3);box-shadow:0 0 6px rgba(0,0,0,.5)}
.fh-mark span{display:block;color:#fff;opacity:.92}.fh-mark.edge span{display:none}
.fh-mark b{position:absolute;left:50%;top:0;width:20px;margin-left:-10px;line-height:17px;font-size:10px;color:#fff;text-shadow:0 0 3px #000,0 0 2px #000}
.fh-pow{position:absolute;font:900 italic 34px/1 "Comic Sans MS","Comic Neue","Arial Black",Impact,sans-serif;color:#ffd21f;-webkit-text-stroke:7px #14121c;paint-order:stroke fill;text-shadow:4px 5px 0 #e0342f;white-space:nowrap;animation:fhpow .75s ease-out forwards}
.foot-touch .schrank{left:12px;top:56px;width:84px;height:44px;border-radius:12px}
.stage.photo .fh-schrank{display:none!important}
.fh-schrank{position:absolute;inset:0;z-index:3;container-type:inline-size;display:grid;place-items:center;padding:10px;background:rgba(8,10,12,.62);color:#f2efe8;font:600 14px/1.3 system-ui,Ubuntu,sans-serif;touch-action:pan-y}
.fh-schrank[hidden]{display:none}
.fh-schrank button{font:inherit;color:inherit;border:0;background:none;text-align:left;cursor:pointer;touch-action:manipulation}
.fh-schrank button:focus-visible{outline:2px solid #ffc21a;outline-offset:2px}
.fs-box{width:min(860px,100%);max-height:100%;overflow:auto;background:#1b1f22;border-radius:12px;box-shadow:0 18px 50px rgba(0,0,0,.55)}
.fs-kopf{position:sticky;top:0;z-index:1;display:flex;align-items:center;gap:10px;padding:10px 10px 10px 18px;background:#1b1f22}
.fs-kopf h2{margin:0;font-size:19px;font-weight:800;flex:1}.fs-kopf h2 small{font-size:13px;font-weight:600;opacity:.72;margin-left:10px}
.fs-kopf button{padding:0 14px;min-height:44px;border-radius:8px}.fs-kopf .fs-neu{opacity:.8}.fs-kopf .fs-neu:hover{background:#2a3035}
.fs-kopf .fs-zu{background:#ffc21a;color:#14191c;font-weight:800}
.fs-teile{display:grid;grid-template-columns:minmax(210px,270px) 1fr;gap:18px;padding:4px 18px 18px}
.fs-liste{display:grid;gap:3px;align-content:start}
.fs-w{display:flex;border-radius:8px}.fs-w.sel{background:#2d3439}.fs-w:not(.sel):hover{background:#242a2e}
.fs-w button:first-child{flex:1;min-height:44px;padding:4px 10px}
.fs-w .fs-pack{min-width:88px;min-height:44px;text-align:center;font-size:12.5px;opacity:.75;border-radius:8px}.fs-w.an .fs-pack{color:#ffc21a;opacity:1}
.fs-info h3{margin:6px 0 10px;font-size:17px}
.fs-wert{display:grid;grid-template-columns:104px 1fr 74px;align-items:center;gap:10px;height:22px;font-size:13px}
.fs-wert i{position:relative;display:block;height:6px;border-radius:3px;background:#353c41;overflow:hidden}
.fs-wert i b{position:absolute;inset:0 auto 0 0;background:#e9e4d8}.fs-wert i u{position:absolute;top:0;bottom:0;background:#4fc98d}.fs-wert i u.weg{background:#e2614a}
.fs-wert span:last-child{text-align:right;font-variant-numeric:tabular-nums}
.fs-mods{display:grid;gap:10px;margin-top:14px}.fs-platz{display:grid;grid-template-columns:104px 1fr;gap:10px;align-items:start}
.fs-platz>span{font-size:13px;opacity:.72;padding-top:12px}.fs-platz>div{display:flex;flex-wrap:wrap;gap:6px}
.fs-m{min-height:44px;padding:5px 12px;border-radius:8px;background:#2a3035!important}.fs-m small{display:block;font-size:12px;font-weight:500;opacity:.72}
.fs-m:hover{background:#343b41!important}.fs-m.an{background:#ffc21a!important;color:#14191c!important}.fs-m.an small{opacity:.85}
@container (max-width:640px){.fs-teile{grid-template-columns:1fr;gap:12px}.fs-liste{grid-template-columns:1fr 1fr}.fs-w .fs-pack{min-width:58px}.fs-platz{grid-template-columns:1fr;gap:4px}.fs-platz>span{padding:0}.fs-kopf h2 small{display:none}}
.fh-ziele{position:absolute;left:18px;top:14px;display:grid;gap:4px;justify-items:start;max-width:min(320px,46vw);font-size:13.5px}
.fh-ziele div{display:flex;align-items:baseline;gap:8px;background:rgba(0,0,0,.4);padding:3px 10px 3px 8px;border-radius:6px}
.fh-ziele div::before{content:"";flex:none;box-sizing:border-box;width:11px;height:11px;border:2px solid #ffc21a;border-radius:2px;transform:translateY(1px)}
.fh-ziele .neben{font-weight:600}.fh-ziele .neben::before{border-color:#fff;border-radius:50%}
.fh-ziele .ok,.fh-ziele .weg{opacity:.62}.fh-ziele .ok::before,.fh-ziele .weg::before{border:0;width:11px;height:auto;transform:none;font-size:13px;line-height:1}
.fh-ziele .ok::before{content:"✓";color:#6ff0bd}.fh-ziele .weg::before{content:"✕";color:#ff6a52}.fh-ziele .weg span{text-decoration:line-through}
.fh-ziele em{font-style:normal;color:#ffc21a;font-variant-numeric:tabular-nums}
.fh-timer{position:absolute;left:50%;top:12px;transform:translateX(-50%);font-size:24px;font-variant-numeric:tabular-nums;background:rgba(0,0,0,.4);padding:2px 12px;border-radius:8px}
.fh-timer:empty{display:none}.fh-timer.rot{color:#ff6a52;animation:fhpuls 1s ease-in-out infinite}
@keyframes fhpuls{50%{opacity:.55}}
.fh-banner{position:absolute;left:50%;top:60px;transform:translateX(-50%);max-width:92%;text-align:center;opacity:0}
.fh-banner.on{animation:fhbanner 2.5s forwards}
.fh-banner b{display:block;font-size:22px;letter-spacing:.06em;text-transform:uppercase;white-space:nowrap}.fh-banner span{display:block;margin-top:3px;font-size:14px;font-weight:600}
@keyframes fhbanner{0%{opacity:0;translate:0 -8px}8%{opacity:1;translate:0 0}84%{opacity:1}100%{opacity:0}}
.fh-use{position:absolute;left:50%;top:56%;transform:translateX(-50%);font-size:15px;background:rgba(0,0,0,.5);border:1px solid rgba(255,194,26,.85);padding:4px 12px;border-radius:7px;white-space:nowrap}
.fh-use:empty{display:none}
.fh-funk{position:absolute;left:18px;bottom:78px;max-width:min(360px,42vw);background:rgba(10,14,16,.62);padding:7px 12px 8px 34px;border-radius:7px;font-size:14px;font-weight:600;line-height:1.35;opacity:0;transition:opacity .25s}
.fh-funk.on{opacity:1}
.fh-funk b{display:block;color:#5fe0cf;font-size:12.5px;font-weight:800}
.fh-funk i{position:absolute;left:12px;top:11px;width:3px;height:11px;background:#5fe0cf;box-shadow:5px 0 0 #5fe0cf,10px 0 0 #5fe0cf;transform-origin:50% 100%}
.fh-funk.on i{animation:fhfunk .32s steps(3) 5}
@keyframes fhfunk{0%{transform:scaleY(.35)}50%{transform:scaleY(1.2)}100%{transform:scaleY(.6)}}
.foot-hud.touch .fh-funk{left:50%;bottom:auto;top:44%;transform:translateX(-50%);max-width:44vw;font-size:12.5px}
.fh-balken{position:absolute;left:50%;top:68%;transform:translateX(-50%);width:min(260px,64vw);display:none;text-align:center;font-size:13px}
.fh-balken.on{display:block}
.fh-balken i{display:block;height:8px;margin-top:5px;border-radius:4px;background:rgba(0,0,0,.5);border:1px solid rgba(255,255,255,.55);overflow:hidden}
.fh-balken i b{display:block;height:100%;width:0;background:#ffc21a;transition:width .1s linear}
.foot-hud.touch .fh-ziele{left:12px;top:108px;font-size:12px}.foot-hud.touch .fh-use,.foot-hud.touch .fh-balken{top:36%}
.foot-hud.touch.balken .fh-use{display:none}
/* Handy quer: Meldungen links neben die Knöpfe; Frist, Banner und Hub-Toast untereinander; die Info-Zeile ruht, solange die Zielliste dasselbe zeigt */
.foot-hud.touch .fh-feed{right:170px;top:112px;font-size:12px}
.foot-hud.touch .fh-timer{top:4px;font-size:18px}
.foot-hud.touch .fh-banner{top:8px}.foot-hud.touch .fh-timer:not(:empty)+.fh-banner{top:31px}
.foot-hud.touch .fh-banner b{font-size:17px}.foot-hud.touch .fh-banner span{margin-top:1px;font-size:12px}
@media (max-height:520px){.foot-on-touch .toast{top:25%;font-size:20px}}
.foot-on-touch:has(.fh-ziele:not(:empty)) #wave{display:none}
.foot-touch .use{display:none;left:50%;bottom:72px;width:136px;height:50px;margin-left:-68px;border-radius:14px;background:rgba(255,194,26,.85);color:#14191c;font-size:14px}
.foot-touch .use.da{display:block}.foot-touch .use.on{background:#fff}
.fs-schloss{flex:none;margin-right:7px;vertical-align:-1px}
.fs-w.zu,.fs-m.zu{opacity:.5}.fs-w.zu:hover{background:none}.fs-w.zu button,.fs-m.zu{cursor:default}
.fs-w span.fs-pack{display:grid;place-items:center;padding:0 6px}
.fs-m.zu:hover{background:#2a3035!important}
@keyframes fhpow{0%{opacity:0;scale:.3}16%{opacity:1;scale:1.25}30%{scale:1}70%{opacity:1}100%{opacity:0;scale:1.06}}
`
const SCHLOSS = '<svg class="fs-schloss" viewBox="0 0 12 14" width="11" height="13" aria-hidden="true"><path d="M3 6V4a3 3 0 0 1 6 0v2" fill="none" stroke="currentColor" stroke-width="1.6"/><rect x="1.5" y="6" width="9" height="7" rx="1.5" fill="currentColor"/></svg>'
const mss = sek => { const s = Math.max(0, Math.ceil(sek - 1e-6)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0') }
const el = (tag, cls, html) => { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e }

// Waffenschrank: ganzes Bild über dem Spiel. cb(aktion, wert) mit aktion = 'wahl'|'packen'|'mod'|'neu'|'zu'
function createSchrank(stage, cb) {
  const box = el('div', 'fh-schrank'); box.hidden = true
  box.setAttribute('role', 'dialog'); box.setAttribute('aria-label', 'Waffenschrank')
  stage.append(box)
  box.addEventListener('click', e => {
    e.stopPropagation()
    if (e.target === box) return cb('zu')
    const b = e.target.closest('button[data-a]'); if (b) cb(b.dataset.a, b.dataset.v)
  })
  for (const t of ['pointerdown', 'mousedown', 'touchstart', 'wheel', 'contextmenu']) box.addEventListener(t, e => e.stopPropagation(), { passive: true })
  const pct = v => (Math.max(0, Math.min(1, v)) * 100).toFixed(1) + '%'
  return {
    get offen() { return !box.hidden },
    // d: { titel, waffen: [{ id, name, an }], sel, name, werte: [[Text, Anteil, Anteil ohne Aufsätze, Anzeige]], plaetze: [[Platz, [{ id, name, hint, an }]]] } oder null = zu
    // Waffen und Aufsätze mit gesperrt: true stehen grau mit Schloss und grund (z. B. 'nach Mission 2') da und lassen sich nicht wählen
    zeige(d) {
      if (!d) { box.hidden = true; box.innerHTML = ''; return }
      const akt = document.activeElement, merk = box.contains(akt) && akt.dataset ? [akt.dataset.a, akt.dataset.v] : null, scroll = box.querySelector('.fs-box')?.scrollTop || 0
      const btn = (a, v, cls, html, an) => `<button type="button" class="${cls}" data-a="${a}" data-v="${v || ''}"${an == null ? '' : ` aria-pressed="${!!an}"`}>${html}</button>`
      const zu = (name, grund) => `<button type="button" disabled>${SCHLOSS}${name}</button><span class="fs-pack">${grund || 'Gesperrt'}</span>`
      box.innerHTML = `<div class="fs-box"><div class="fs-kopf"><h2>Waffenschrank<small>${d.titel}</small></h2>${btn('neu', '', 'fs-neu', 'Zurücksetzen')}${btn('zu', '', 'fs-zu', 'Weiterspielen')}</div><div class="fs-teile"><div class="fs-liste">${
        d.waffen.map(w => w.gesperrt ? `<div class="fs-w zu">${zu(w.name, w.grund)}</div>` : `<div class="fs-w${w.id === d.sel ? ' sel' : ''}${w.an ? ' an' : ''}">${btn('wahl', w.id, '', w.name, w.id === d.sel)}${btn('packen', w.id, 'fs-pack', w.an ? 'Dabei ✓' : 'Nehmen', w.an)}</div>`).join('')
      }</div><div class="fs-info"><h3>${d.name}</h3>${
        d.werte.map(([t, v, v0, txt]) => `<div class="fs-wert"><span>${t}</span><i><b style="width:${pct(Math.min(v, v0))}"></b>${Math.abs(v - v0) > 0.004 ? `<u class="${v < v0 ? 'weg' : ''}" style="left:${pct(Math.min(v, v0))};width:${pct(Math.abs(Math.min(1, v) - Math.min(1, v0)))}"></u>` : ''}</i><span>${txt}</span></div>`).join('')
      }<div class="fs-mods">${
        d.plaetze.length ? d.plaetze.map(([p, l]) => `<div class="fs-platz"><span>${p}</span><div>${l.map(m => m.gesperrt ? `<button type="button" class="fs-m zu" disabled>${SCHLOSS}${m.name}<small>${m.grund || 'Gesperrt'}</small></button>` : btn('mod', m.id, 'fs-m' + (m.an ? ' an' : ''), `${m.name}<small>${m.hint}</small>`, m.an)).join('')}</div></div>`).join('') : '<p>Für diese Waffe gibt es keine Aufsätze.</p>'
      }</div></div></div></div>`
      box.hidden = false
      const neu = box.querySelector('.fs-box'); neu.scrollTop = scroll
      const ziel = merk && [...box.querySelectorAll('button')].find(b => b.dataset.a === merk[0] && b.dataset.v === merk[1])
      ;(ziel || box.querySelector('.fs-zu')).focus({ preventScroll: true })
    },
    dispose() { box.remove() },
  }
}

export function createFootHud(stage, { touch = false, onSchrank = null } = {}) {
  if (!document.getElementById('foot-css')) { const s = el('style'); s.id = 'foot-css'; s.textContent = CSS + RETRO_CSS; document.head.append(s) }
  stage.classList.add('foot-on'); stage.classList.toggle('foot-on-touch', touch)
  const root = el('div', 'hud foot-hud' + (touch ? ' touch' : ''))
  root.innerHTML = `<div class="fh-vig"></div><div class="fh-scope"><i></i></div><div class="fh-cross"><i class="t"></i><i class="b"></i><i class="l"></i><i class="r"></i><b></b></div><div class="fh-hit"></div><div class="fh-dmg"></div><div class="fh-feed"></div><div class="fh-hp"><span class="ico">✚</span><b>100</b><span class="bar"><i></i></span></div><div class="fh-stam"></div><div class="fh-slots"></div><div class="fh-ammo"><div class="n"></div><div class="w"></div><div class="a"></div></div><div class="fh-hint"></div><div class="fh-marks"></div><div class="fh-ziele"></div><div class="fh-timer"></div><div class="fh-banner"><b></b><span></span></div><div class="fh-use"></div><div class="fh-funk"><i></i><b></b><span></span></div><div class="fh-balken"><span></span><i><b></b></i></div>`
  stage.append(root)
  const q = s => root.querySelector(s)
  const cross = q('.fh-cross'), arms = [...cross.querySelectorAll('i')], hit = q('.fh-hit'), scope = q('.fh-scope'), dmg = q('.fh-dmg'), feed = q('.fh-feed')
  const hpEl = q('.fh-hp'), hpN = hpEl.querySelector('b'), hpBar = hpEl.querySelector('.bar i'), stam = q('.fh-stam'), slots = q('.fh-slots')
  const ammoN = q('.fh-ammo .n'), wName = q('.fh-ammo .w'), att = q('.fh-ammo .a'), hint = q('.fh-hint'), vig = q('.fh-vig')
  const zieleEl = q('.fh-ziele'), timerEl = q('.fh-timer'), bannerEl = q('.fh-banner'), funkEl = q('.fh-funk'), useEl = q('.fh-use'), balkenEl = q('.fh-balken')
  const last = {}
  const set = (k, v, fn) => { if (last[k] !== v) { last[k] = v; fn(v) } }
  const schrank = onSchrank ? createSchrank(stage, onSchrank) : null
  let hitT = 0, bannerT = 0, funkT = 0, arcs = []
  const marks = new Map()
  // ---------- Handy ----------
  let tc = null
  const T = { move: { x: 0, y: 0 }, look: { x: 0, y: 0 }, fire: false, aim: false, jump: false, crouch: false, reload: false, swap: false, nade: false, use: false }
  if (touch) {
    tc = el('div', 'foot-touch')
    tc.innerHTML = `<div class="ft-stick"><div class="ft-base"><div class="ft-knob"></div></div></div><div class="ft-look"></div><button class="fire" aria-label="Feuer">FEUER</button><button class="aim" aria-label="Zielen">ZIEL</button><button class="jump" aria-label="Springen">⤒</button><button class="crouch" aria-label="Ducken">▼</button><button class="reload" aria-label="Nachladen">LADEN</button><button class="swap" aria-label="Waffe wechseln">WAFFE</button><button class="nade" aria-label="Granate">GRAN.</button><button class="use" aria-label="Benutzen">BENUTZEN</button>`
    stage.append(tc)
    const stick = tc.querySelector('.ft-stick'), base = tc.querySelector('.ft-base'), knob = tc.querySelector('.ft-knob')
    let sid = null, sx = 0, sy = 0
    stick.addEventListener('pointerdown', e => { if (sid != null) return; sid = e.pointerId; const r = stick.getBoundingClientRect(); sx = e.clientX; sy = e.clientY; base.style.display = 'block'; base.style.left = (sx - r.left) + 'px'; base.style.top = (sy - r.top) + 'px'; try { stick.setPointerCapture?.(e.pointerId) } catch { } e.preventDefault() })
    stick.addEventListener('pointermove', e => { if (e.pointerId !== sid) return; let dx = (e.clientX - sx) / 50, dy = (e.clientY - sy) / 50; const l = Math.hypot(dx, dy); if (l > 1) { dx /= l; dy /= l } T.move.x = dx; T.move.y = -dy; knob.style.transform = `translate(${dx * 36}px,${dy * 36}px)` })
    const sEnd = e => { if (e.pointerId !== sid) return; sid = null; T.move.x = T.move.y = 0; base.style.display = 'none'; knob.style.transform = '' }
    stick.addEventListener('pointerup', sEnd); stick.addEventListener('pointercancel', sEnd)
    // Blick: ziehen auf der rechten Seite (auch beim Halten von Feuer)
    const looks = new Map()
    const lookStart = e => { looks.set(e.pointerId, [e.clientX, e.clientY]); try { e.currentTarget.setPointerCapture?.(e.pointerId) } catch { } }
    const lookMove = e => { const p = looks.get(e.pointerId); if (!p) return; T.look.x += e.clientX - p[0]; T.look.y += e.clientY - p[1]; p[0] = e.clientX; p[1] = e.clientY }
    const lookEnd = e => looks.delete(e.pointerId)
    const look = tc.querySelector('.ft-look')
    for (const t of [look, tc.querySelector('.fire')]) { t.addEventListener('pointerdown', lookStart); t.addEventListener('pointermove', lookMove); t.addEventListener('pointerup', lookEnd); t.addEventListener('pointercancel', lookEnd) }
    const hold = (cls, k, toggle) => {
      const b = tc.querySelector('.' + cls)
      b.addEventListener('pointerdown', e => { e.preventDefault(); if (toggle) { T[k] = !T[k]; b.classList.toggle('on', T[k]) } else { T[k] = true; b.classList.add('on') } })
      const up = e => { if (!toggle) { T[k] = false; b.classList.remove('on') } }
      b.addEventListener('pointerup', up); b.addEventListener('pointercancel', up); b.addEventListener('contextmenu', e => e.preventDefault())
    }
    if (onSchrank) { const b = el('button', 'schrank', 'SCHRANK'); b.setAttribute('aria-label', 'Waffenschrank'); b.addEventListener('click', e => { e.stopPropagation(); onSchrank('auf') }); tc.append(b) }
    hold('fire', 'fire'); hold('aim', 'aim', true); hold('jump', 'jump'); hold('crouch', 'crouch', true); hold('reload', 'reload'); hold('swap', 'swap'); hold('nade', 'nade'); hold('use', 'use')
  }
  return {
    touch: T, hasTouch: !!tc, schrank,
    look(style) { stage.classList.toggle('foot-retro', style === 'retro') }, // Retro: Pixelschrift und eckige Kästen (retro-hud.js)
    get benutzbar() { return !!last.use }, // steht gerade ein Benutzen-Hinweis da? (E gehört dann dem Ziel, nicht dem Schrank)
    setAim(on) { tc?.querySelector('.aim').classList.toggle('on', on); T.aim = on },
    // s: { hp, maxHp, mag, reserve, weapon, mode, attach, spreadPx, ads, scope, hint, stamina, slots: [[nr, name, on]], low }
    update(s) {
      set('hp', Math.max(0, Math.ceil(s.hp)), v => { hpN.textContent = v; hpBar.style.width = Math.max(0, v / s.maxHp * 100) + '%'; hpEl.classList.toggle('low', v / s.maxHp < 0.3) })
      set('vig', s.hp / s.maxHp < 0.35 ? (1 - s.hp / s.maxHp / 0.35).toFixed(2) : '0', v => { vig.style.opacity = v })
      set('ammo', s.mag == null ? '' : `${s.mag}|${s.reserve}|${s.low}`, () => { ammoN.innerHTML = s.mag == null ? '' : `${s.mag} <span>/ ${s.reserve}</span>`; ammoN.classList.toggle('low', !!s.low) })
      set('w', `${s.weapon} · ${s.mode}`, v => { wName.textContent = v })
      set('a', s.attach, v => { att.textContent = v })
      set('slots', s.slots.map(x => x.join(':')).join('|'), () => { slots.innerHTML = s.slots.map(([n, name, on]) => `<b class="${on ? 'on' : ''}">${n} ${name}</b>`).join('') })
      set('hint', s.hint || '', v => { hint.textContent = v })
      set('scope', !!s.scope, v => { scope.classList.toggle('on', v) })
      set('cross', s.scope ? 'hide' : s.ads ? 'off' : '', v => { cross.className = 'fh-cross ' + v })
      const g = Math.round(Math.min(90, s.spreadPx) + 4)
      set('spread', g, v => { arms[0].style.top = -(v + 9) + 'px'; arms[1].style.top = v + 'px'; arms[2].style.left = -(v + 9) + 'px'; arms[3].style.left = v + 'px' })
      set('stam', (s.stamina ?? 1).toFixed(2), v => { stam.style.transform = `scaleX(${v})`; stam.style.opacity = v > 0.98 ? 0 : 1 })
    },
    // Treffer-Rückmeldung: Treffer (weiß), Kopf (gelb, größer), Panzer (info.zone 'panzer': blass-blau, kleiner), Abschuss (rot, dicker)
    hitmarker(kill = false, head = false, info = null) {
      const panzer = !kill && !head && info?.zone === 'panzer'
      hit.className = 'fh-hit'; void hit.offsetWidth
      hit.className = 'fh-hit on' + (kill ? ' kill' : '') + (head ? ' kopf' : '') + (panzer ? ' panzer' : '')
      hit.style.transform = head ? 'scale(1.3)' : panzer ? 'scale(.8)' : ''
      clearTimeout(hitT); hitT = setTimeout(() => hit.classList.remove('on'), kill ? 200 : 90)
    },
    // ---------- Einsatz-Anzeigen (Kampagne) ----------
    // Zielliste oben links, höchstens 4 Zeilen: [{ text, status ('aktiv' | 'geschafft' | 'verpasst' | 'gescheitert'), optional, zahl }]
    ziele(liste) {
      const n = Math.min(4, liste?.length || 0)
      let sig = ''
      for (let i = 0; i < n; i++) { const z = liste[i]; sig += `${z.status}|${z.optional ? 1 : 0}|${z.zahl || ''}|${z.text}\n` }
      set('ziele', sig, () => {
        zieleEl.textContent = ''
        for (let i = 0; i < n; i++) {
          const z = liste[i], d = el('div', (z.status === 'geschafft' ? 'ok' : z.status === 'verpasst' || z.status === 'gescheitert' ? 'weg' : '') + (z.optional ? ' neben' : ''))
          const t = el('span'); t.textContent = z.text; d.append(t)
          if (z.zahl) { const e = el('em'); e.textContent = z.zahl; d.append(e) }
          zieleEl.append(d)
        }
      })
    },
    // Zeit oben in der Mitte als m:ss, unter 30 s rot. ruhig = true: Zeit, die für den Spieler läuft (Stellung halten), nie rot. null = weg
    timer(sek, ruhig = false) {
      const an = sek != null && Number.isFinite(+sek)
      set('timer', an ? mss(+sek) : '', v => { timerEl.textContent = v })
      set('timerRot', an && !ruhig && sek < 30, v => { timerEl.classList.toggle('rot', v) })
    },
    // Fortschrittsbalken unter dem Fadenkreuz (v 0..1) mit Text darüber. v = null → weg
    balken(text, v) {
      const an = v != null
      set('balkenAn', an, x => { balkenEl.classList.toggle('on', x); root.classList.toggle('balken', x) }) // Handy: der Balken steht dann an der Stelle des Hinweises (unten läge er unter dem Knopf BENUTZEN)
      if (!an) return
      set('balkenT', text || '', x => { balkenEl.firstChild.textContent = x })
      set('balkenV', Math.round(Math.max(0, Math.min(1, v)) * 100), x => { balkenEl.lastChild.firstChild.style.width = x + '%' })
    },
    // Große Zeile oben (neues Ziel, Missionsname), blendet nach 2,5 s aus
    // Funkspruch als Untertitel links unten: Name und Text, bleibt je nach Länge 3,5 bis 7 s; funk(null) räumt ab
    funk(wer, text = '') {
      clearTimeout(funkT); funkEl.classList.remove('on'); if (!wer) return
      funkEl.children[1].textContent = wer; funkEl.lastChild.textContent = text; void funkEl.offsetWidth; funkEl.classList.add('on')
      funkT = setTimeout(() => funkEl.classList.remove('on'), Math.min(7000, 2600 + text.length * 55))
    },
    banner(titel, unter = '') {
      bannerEl.firstChild.textContent = titel || ''; bannerEl.lastChild.textContent = unter || ''
      bannerEl.classList.remove('on'); void bannerEl.offsetWidth; bannerEl.classList.add('on')
      clearTimeout(bannerT); bannerT = setTimeout(() => bannerEl.classList.remove('on'), 2500)
    },
    // Benutzen-Hinweis am Ziel: 'E – <text>'; auf dem Handy der Knopf BENUTZEN (halten setzt touch.use). null = weg
    benutzen(text) {
      set('use', text || '', v => {
        useEl.textContent = !v ? '' : tc ? v : 'E – ' + v
        const b = tc?.querySelector('.use')
        if (!v) T.use = false
        if (b) { b.classList.toggle('da', !!v); if (!v) b.classList.remove('on') }
      })
    },
    // Treffer-Richtung: Winkel relativ zur Blickrichtung (0 = vorne, rad, im Uhrzeigersinn)
    damageFrom(angle) {
      let a = arcs.find(x => !x.classList.contains('on'))
      if (!a) { if (arcs.length < 4) { a = el('i'); dmg.append(a); arcs.push(a) } else a = arcs[0] }
      a.style.transform = `rotate(${angle}rad)`; a.classList.remove('on'); void a.offsetWidth; a.classList.add('on')
      setTimeout(() => a.classList.remove('on'), 120)
    },
    // Zielmarkierung: m = { x, y (px), text, dist, color, edge } oder null = weg
    marker(id, m) {
      let e = marks.get(id)
      if (!m) { e?.remove(); marks.delete(id); return }
      if (!e) { e = el('div', 'fh-mark', '<i></i><b></b><span></span>'); root.querySelector('.fh-marks').append(e); marks.set(id, e) }
      e.style.transform = `translate(${m.x.toFixed(0)}px,${m.y.toFixed(0)}px) translate(-50%,-100%)`
      e.style.color = m.color; e.classList.toggle('edge', !!m.edge)
      const t = m.compact ? m.text : `${m.text} · ${m.dist} m`; if (e.dataset.t !== t) { e.dataset.t = t; e.lastChild.textContent = t }
      const k = m.short || ''; if (e.dataset.k !== k) { e.dataset.k = k; e.children[1].textContent = k } // Kurzzeichen in der Raute (auch am Rand lesbar)
    },
    // Comic-Lautwort an einer Bildstelle (px), höchstens 5 gleichzeitig
    pow(x, y, text) {
      const old = root.querySelectorAll('.fh-pow'); if (old.length >= 5) old[0].remove()
      const d = el('div', 'fh-pow'); d.textContent = text
      d.style.left = x.toFixed(0) + 'px'; d.style.top = y.toFixed(0) + 'px'
      d.style.transform = `translate(-50%,-100%) rotate(${(Math.random() * 24 - 12).toFixed(0)}deg)`
      root.append(d); setTimeout(() => d.remove(), 760)
    },
    feed(html) { const d = el('div', null, html); feed.prepend(d); while (feed.children.length > 4) feed.lastChild.remove(); setTimeout(() => d.remove(), 4000) },
    dispose() { root.remove(); tc?.remove(); schrank?.dispose(); stage.classList.remove('foot-on', 'foot-on-touch', 'foot-retro'); clearTimeout(hitT); clearTimeout(bannerT); clearTimeout(funkT) },
  }
}
