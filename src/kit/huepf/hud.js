// Hüpfspiel-HUD (DOM, deutsch): Sterne n/10, Münzen, Zeit, Bestzeit, Checkpoint, Hinweis + Handy-Steuerung
// (Stick links, rechts wischen = Kamera, Knöpfe SPRUNG · DASH · ⤓). Liegt als .hud über der Bühne (Fotomodus blendet es aus).
const CSS = `
.huepf-on #speed,.huepf-on .hud-l,.huepf-on .hud-r,.huepf-on #touchRoot>.touch-zone,.huepf-on #touchRoot>.touch-btns{display:none!important}
.hp-hud{position:absolute;inset:0;pointer-events:none;z-index:1;color:#fff;font:800 15px/1.15 system-ui,Ubuntu,sans-serif;text-shadow:0 1px 0 rgba(25,10,40,.8),0 0 3px rgba(25,10,40,.8),0 2px 6px rgba(0,0,0,.45)}
.hp-pill{background:rgba(20,16,40,.5);border:2px solid rgba(255,255,255,.28);border-radius:14px;backdrop-filter:blur(3px)}
.hp-stars{position:absolute;left:16px;top:12px;display:flex;align-items:center;gap:8px;background:rgba(20,16,40,.5);border:2px solid rgba(255,255,255,.35);border-radius:999px;padding:4px 14px 4px 8px;backdrop-filter:blur(3px)}
.hp-stars i{font-style:normal;font-size:28px;color:#ffd21f;filter:drop-shadow(0 0 6px rgba(255,190,40,.8));display:inline-block}
.hp-stars b{font-size:26px;font-variant-numeric:tabular-nums}.hp-stars b span{font-size:17px;opacity:.85}
.hp-stars.pop i{animation:hppop .5s cubic-bezier(.2,1.8,.4,1)}.hp-stars.pop b{animation:hpbump .4s ease-out}
.hp-stars.all{border-color:#ffd21f;box-shadow:0 0 16px rgba(255,210,31,.55)}
@keyframes hppop{0%{transform:scale(1) rotate(0)}40%{transform:scale(1.7) rotate(40deg)}100%{transform:scale(1) rotate(0)}}
@keyframes hpbump{0%{transform:scale(1)}30%{transform:scale(1.25)}100%{transform:scale(1)}}
.hp-side{position:absolute;left:16px;top:60px;display:flex;flex-direction:column;align-items:flex-start;gap:4px;padding:5px 12px;font-size:14px}
.hp-coins{display:flex;gap:6px;align-items:center;font-size:16px}.hp-coins i{font-style:normal;color:#ffc533}.hp-coins:empty{display:none}
.hp-cp{font-size:13px;font-weight:700}.hp-cp:empty{display:none}.hp-side:has(.hp-coins:empty):has(.hp-cp:empty){display:none}
.hp-time{position:absolute;left:50%;top:10px;transform:translateX(-50%);text-align:center;padding:2px 14px 5px}
.hp-time b{display:block;font-size:30px;font-variant-numeric:tabular-nums;letter-spacing:.5px}
.hp-time span{font-size:13px;font-weight:700}.hp-time span.neu{color:#ffd21f}
.hp-hint{position:absolute;left:50%;bottom:22px;transform:translateX(-50%);font-size:14px;font-weight:700;background:rgba(20,16,40,.55);padding:6px 12px;border-radius:10px;white-space:nowrap;transition:opacity .5s}
.hp-hint:empty{display:none}
.hp-big{position:absolute;left:50%;top:40%;transform:translate(-50%,-50%);font-size:44px;font-weight:900;letter-spacing:1px;color:#fff;-webkit-text-stroke:2px rgba(40,12,70,.85);paint-order:stroke fill;text-shadow:0 3px 0 rgba(40,12,70,.75),0 0 14px rgba(20,6,40,.55);opacity:0;white-space:nowrap}
.huepf-on .toast{-webkit-text-stroke:1.5px rgba(40,12,70,.85);paint-order:stroke fill;text-shadow:0 2px 0 rgba(40,12,70,.85),0 0 4px rgba(40,12,70,.9),0 0 16px rgba(20,6,40,.6)}
.hp-big.on{animation:hpbig 1.6s ease-out forwards}
@keyframes hpbig{0%{opacity:0;transform:translate(-50%,-50%) scale(.4)}15%{opacity:1;transform:translate(-50%,-50%) scale(1.12)}25%{transform:translate(-50%,-50%) scale(1)}80%{opacity:1}100%{opacity:0;transform:translate(-50%,-60%) scale(1)}}
.hp-fade{position:absolute;inset:0;background:radial-gradient(circle at 50% 50%,transparent 0,rgba(30,10,50,.9) 70%);opacity:0;transition:opacity .25s}
.hp-fade.on{opacity:1}
.hp-touch{position:absolute;inset:0;z-index:2;pointer-events:none;touch-action:none}
.hp-touch .ht-look{position:absolute;right:0;top:0;width:58%;height:100%;pointer-events:auto}
.hp-touch .ht-stick{position:absolute;left:0;bottom:0;width:42%;height:70%;pointer-events:auto}
.hp-touch .ht-base{position:absolute;width:116px;height:116px;margin:-58px;border-radius:50%;border:3px solid rgba(255,255,255,.6);background:rgba(30,20,60,.2);display:none}
.hp-touch .ht-knob{position:absolute;left:50%;top:50%;width:50px;height:50px;margin:-25px;border-radius:50%;background:rgba(255,255,255,.8)}
.hp-touch button{position:absolute;pointer-events:auto;border-radius:50%;border:3px solid rgba(255,255,255,.9);background:rgba(30,20,60,.35);color:#fff;font:900 13px system-ui,sans-serif;touch-action:none;padding:0;text-shadow:0 1px 2px rgba(0,0,0,.5)}
.hp-touch .jump{right:18px;bottom:26px;width:92px;height:92px;background:rgba(70,168,255,.6);font-size:15px}
.hp-touch .dash{right:122px;bottom:30px;width:62px;height:62px;background:rgba(255,77,94,.55)}
.hp-touch .pound{right:40px;bottom:132px;width:56px;height:56px;background:rgba(255,191,31,.55);font-size:20px}
.hp-touch .back{right:14px;top:72px;width:44px;height:44px;font-size:22px;background:rgba(30,20,60,.45);border-width:2px}
.hp-touch button.on{filter:brightness(1.5);transform:scale(.94)}
.hp-hud.touch .hp-hint{left:14px;bottom:24px;transform:none;font-size:12px;white-space:normal;max-width:min(44%,240px);width:max-content;text-align:left}
@media (max-aspect-ratio:1/1){.hp-time{left:auto;right:12px;transform:none;text-align:right;padding:2px 10px 4px}.hp-time b{font-size:22px}.hp-time span{font-size:11px}.hp-touch .back{top:66px}}
#overTxt.hp-end{white-space:pre-line;line-height:1.45;color:var(--ink,#222)}
.hp-endstars{display:flex;flex-wrap:wrap;justify-content:center;gap:1px;margin:2px 0 10px}
.hp-endstars i{font-style:normal;font-size:clamp(22px,7.2vw,34px);line-height:1;color:#cfc8d8;opacity:0;transform:scale(.2);animation:hpstar .42s cubic-bezier(.2,1.7,.4,1) forwards}
.hp-endstars i.got{color:#ffc21a;text-shadow:0 0 10px rgba(255,180,20,.7),0 2px 0 #c98a00}
@keyframes hpstar{to{opacity:1;transform:scale(1)}}
.hp-endnum{display:flex;justify-content:center;gap:22px;margin:4px 0 8px}
.hp-endnum>span{display:flex;flex-direction:column;align-items:center;font-size:12px;font-weight:700;text-transform:uppercase;letter-spacing:.06em;opacity:.85}
.hp-endnum b{font-size:30px;font-weight:900;font-variant-numeric:tabular-nums;letter-spacing:0;text-transform:none;opacity:1}
.hp-endnum .neu b{color:#e09a00}
.hp-endsmall{font-size:14px}
.stage.photo .hp-hud,.stage.photo .hp-touch{display:none}
`
const el = (tag, cls, html) => { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e }

export function createHuepfHud(stage, { touch = false } = {}) {
  if (!document.getElementById('huepf-css')) { const s = el('style'); s.id = 'huepf-css'; s.textContent = CSS; document.head.append(s) }
  stage.classList.add('huepf-on')
  const root = el('div', 'hud hp-hud' + (touch ? ' touch' : ''))
  root.innerHTML = `<div class="hp-fade"></div><div class="hp-stars"><i>★</i><b>0<span>/0</span></b></div><div class="hp-side hp-pill"><div class="hp-coins"></div><div class="hp-cp"></div></div><div class="hp-time hp-pill"><b>0:00,0</b><span></span></div><div class="hp-big"></div><div class="hp-hint"></div>`
  stage.append(root)
  const q = s => root.querySelector(s)
  const starsEl = q('.hp-stars'), starsN = q('.hp-stars b'), coinsEl = q('.hp-coins'), cpEl = q('.hp-cp'), timeN = q('.hp-time b'), bestEl = q('.hp-time span'), hint = q('.hp-hint'), big = q('.hp-big'), fade = q('.hp-fade')
  const last = {}
  const set = (k, v, fn) => { if (last[k] !== v) { last[k] = v; fn(v) } }
  // ---------- Handy ----------
  let tc = null
  // edge.* = Tipp seit dem letzten Schritt (bleibt gesetzt, bis die Laufzeit es abholt)
  const T = { move: { x: 0, y: 0 }, look: { x: 0, y: 0 }, jump: false, dash: false, pound: false, edge: { jump: false, dash: false, pound: false, back: false } }
  if (touch) {
    tc = el('div', 'hp-touch')
    tc.innerHTML = `<div class="ht-stick"><div class="ht-base"><div class="ht-knob"></div></div></div><div class="ht-look"></div><button class="jump" aria-label="Springen">SPRUNG</button><button class="dash" aria-label="Dash">DASH</button><button class="pound" aria-label="Stampfer">⤓</button><button class="back" aria-label="Zurück zum Checkpoint">↺</button>`
    stage.append(tc)
    const stick = tc.querySelector('.ht-stick'), base = tc.querySelector('.ht-base'), knob = tc.querySelector('.ht-knob')
    let sid = null, sx = 0, sy = 0
    stick.addEventListener('pointerdown', e => { if (sid != null) return; sid = e.pointerId; const r = stick.getBoundingClientRect(); sx = e.clientX; sy = e.clientY; base.style.display = 'block'; base.style.left = (sx - r.left) + 'px'; base.style.top = (sy - r.top) + 'px'; try { stick.setPointerCapture?.(e.pointerId) } catch { } e.preventDefault() })
    stick.addEventListener('pointermove', e => { if (e.pointerId !== sid) return; let dx = (e.clientX - sx) / 48, dy = (e.clientY - sy) / 48; const l = Math.hypot(dx, dy); if (l > 1) { dx /= l; dy /= l } T.move.x = dx; T.move.y = -dy; knob.style.transform = `translate(${dx * 36}px,${dy * 36}px)` })
    const sEnd = e => { if (e.pointerId !== sid) return; sid = null; T.move.x = T.move.y = 0; base.style.display = 'none'; knob.style.transform = '' }
    stick.addEventListener('pointerup', sEnd); stick.addEventListener('pointercancel', sEnd)
    const looks = new Map(), look = tc.querySelector('.ht-look')
    const lookStart = e => { looks.set(e.pointerId, [e.clientX, e.clientY]); try { e.currentTarget.setPointerCapture?.(e.pointerId) } catch { } }
    const lookMove = e => { const p = looks.get(e.pointerId); if (!p) return; T.look.x += e.clientX - p[0]; T.look.y += e.clientY - p[1]; p[0] = e.clientX; p[1] = e.clientY }
    const lookEnd = e => looks.delete(e.pointerId)
    look.addEventListener('pointerdown', lookStart); look.addEventListener('pointermove', lookMove); look.addEventListener('pointerup', lookEnd); look.addEventListener('pointercancel', lookEnd)
    for (const k of ['jump', 'dash', 'pound', 'back']) {
      const b = tc.querySelector('.' + k)
      b.addEventListener('pointerdown', e => { e.preventDefault(); if (k !== 'back') T[k] = true; T.edge[k] = true; b.classList.add('on') })
      const up = () => { T[k] = false; b.classList.remove('on') }
      b.addEventListener('pointerup', up); b.addEventListener('pointercancel', up); b.addEventListener('contextmenu', e => e.preventDefault())
    }
  }
  let bigT = 0
  return {
    touch: T, hasTouch: !!tc,
    // s: { stars, starsTotal, coins, coinsTotal, time, best, cp, cpTotal, hint }
    update(s) {
      set('st', `${s.stars}/${s.starsTotal}`, () => { starsN.innerHTML = `${s.stars}<span>/${s.starsTotal}</span>`; starsEl.classList.toggle('all', s.starsTotal > 0 && s.stars >= s.starsTotal) })
      set('co', s.coinsTotal ? `${s.coins}` : '', v => { coinsEl.innerHTML = v === '' ? '' : `<i>●</i> ${v}` })
      set('cp', s.cpTotal ? `Checkpoint ${s.cp}/${s.cpTotal}` : '', v => { cpEl.textContent = v })
      set('t', s.timeText, v => { timeN.textContent = v })
      set('b', s.bestText, v => { bestEl.textContent = v })
      set('h', s.hint || '', v => { hint.textContent = v })
    },
    starPop() { starsEl.classList.remove('pop'); void starsEl.offsetWidth; starsEl.classList.add('pop') },
    big(text) { big.textContent = text; big.classList.remove('on'); void big.offsetWidth; big.classList.add('on'); clearTimeout(bigT); bigT = setTimeout(() => big.classList.remove('on'), 1700) },
    fade(on) { fade.classList.toggle('on', !!on) },
    // Ende-Karte: große Sterne ploppen nacheinander auf, Zeit + Bestzeit als große Zahlen (Text bleibt für Vorlesen/Tests gleich)
    endCard(e, { stars, total, coins, deaths, time, best, neu }) {
      if (!e) return
      const st = Array.from({ length: total }, (_, i) => `<i class="${i < stars ? 'got' : ''}" style="animation-delay:${(0.25 + i * 0.16).toFixed(2)}s">★</i>`).join('')
      e.innerHTML = `<span class="hp-endstars" aria-hidden="true">${st}</span><b class="hp-endsmall">${stars} von ${total} Sternen${coins ? ` · ${coins} Münzen` : ''}</b>`
        + `<span class="hp-endnum"><span>Zeit <b>${time}</b></span><span class="${neu ? 'neu' : ''}">${neu ? 'Neue Bestzeit!' : 'Bestzeit'} <b>${neu ? time : best}</b></span></span>`
        + (deaths ? `<span class="hp-endsmall" style="display:block;opacity:.75">${deaths}× abgestürzt</span>` : '')
    },
    dispose() { root.remove(); tc?.remove(); stage.classList.remove('huepf-on'); clearTimeout(bigT); document.getElementById('overTxt')?.classList.remove('hp-end') },
  }
}
