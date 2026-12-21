import {riderInput} from './moto/ride.js'
// Eingabe: Tastatur, Maus, Gamepad, Touch (nipplejs). Liefert einen einheitlichen Zustand.
import nipplejs from 'nipplejs'

export const isCoarsePointer = () => { try { return matchMedia('(pointer: coarse)').matches } catch { return false } }

// foot: der Ego-Shooter liest Gamepad, Q (Lehnen) und seine Tasten selbst (src/kit/foot/eingabe.js) – hier bleiben sie aus,
// sonst würde Q zugleich zielen, RB zugleich feuern und RT zugleich vorwärts laufen.
export function createInput(el, { touch = isCoarsePointer(), touchRoot, moto=false, rally=false, foot=false, labels = ['MG', '🚀', '↺'] } = {}) {
  const keys = new Set(), poll = riderInput()
  const st = { fire: false, alt: false, camNext: false, flip: false, pause: false }
  let padEdges=0
  let stick = { x: 0, y: 0 }, touchFire = false, touchAlt = false
  const kd = e => {
    const t = e.target
    if (t?.closest?.('input,textarea,select,[contenteditable]')) return
    // Fokus auf Knopf, Reiter, Schalter usw.: Navigations- und Bedientasten gehören der Oberfläche, nicht dem Spiel.
    if (t?.closest?.('button,a[href],[role=tab],[role=radio],[role=switch],[role=slider]') && ['Space', 'Enter', 'NumpadEnter', 'Escape', 'KeyP', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.code)) return
    keys.add(e.code)
    if (moto && e.code === 'Space' && !e.repeat) st.spaceTap = true
    if (e.code === 'KeyC') st.camNext = true
    if (e.code === 'KeyR') st.flip = true
    if (e.code === 'Escape' || e.code === 'KeyP') st.pause = true
    if (['Space', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(e.code)) e.preventDefault()
  }
  const ku = e => keys.delete(e.code)
  const md = e => { if (e.button === 0) st.fire = true; if (e.button === 2) st.alt = true }
  const mu = e => { if (e.button === 0) st.fire = false; if (e.button === 2) st.alt = false }
  const cm = e => e.preventDefault()
  addEventListener('keydown', kd); addEventListener('keyup', ku)
  el.addEventListener('mousedown', md); addEventListener('mouseup', mu); el.addEventListener('contextmenu', cm)
  const blur = () => { keys.clear(); st.spaceTap = false; st.fire = st.alt = false }
  addEventListener('blur', blur)

  let joy = null, btns = null
  if (touch && touchRoot) {
    const zone = document.createElement('div'); zone.className = 'touch-zone'; touchRoot.appendChild(zone)
    joy = nipplejs.create({ zone, mode: 'dynamic', color: 'white', size: 120 })
    joy.on('move', (_, d) => { if (d?.vector) stick = { x: d.vector.x * Math.min(1, d.force), y: d.vector.y * Math.min(1, d.force) } })
    joy.on('end', () => { stick = { x: 0, y: 0 } })
    btns = document.createElement('div'); btns.className = 'touch-btns'
    btns.innerHTML = `<button class="tb fire" aria-label="${labels[0]}">${labels[0]}</button><button class="tb alt" aria-label="${labels[1]}">${labels[1]}</button><button class="tb flip" aria-label="${labels[2]}">${labels[2]}</button>`
    labels.forEach((l, i) => { if (!l) btns.children[i].hidden = true })
    touchRoot.appendChild(btns)
    const hold = (sel, on, off) => { const b = btns.querySelector(sel); b.addEventListener('touchstart', e => { e.preventDefault(); on() }, { passive: false }); b.addEventListener('touchend', e => { e.preventDefault(); off() }, { passive: false }) }
    hold('.fire', () => touchFire = true, () => touchFire = false)
    hold('.alt', () => touchAlt = true, () => touchAlt = false)
    hold('.flip', () => st.flip = true, () => { })
  }

  return {
    touch: !!joy,
    read() {
      const k = c => keys.has(c)
      let throttle = (k('KeyW') || k('ArrowUp') ? 1 : 0) - (k('KeyS') || k('ArrowDown') ? 1 : 0)
      let steer = (k('KeyA') || k('ArrowLeft') ? 1 : 0) - (k('KeyD') || k('ArrowRight') ? 1 : 0)
      let fire = st.fire || (!foot && k('KeyJ')) || touchFire, alt = st.alt || (!foot && (k('KeyK') || k('KeyQ'))) || touchAlt
      const brake = k('Space') ? 1 : 0, boost = k('ShiftLeft') || k('ShiftRight') ? 1 : 0
      if (stick.x || stick.y) { steer = -stick.x; throttle = Math.abs(stick.y) > 0.15 ? Math.sign(stick.y) * Math.min(1, Math.abs(stick.y) * 1.4) : (Math.abs(stick.x) > 0.3 ? 0.6 : 0) }
      try {
        const gp = !moto && !foot && navigator.getGamepads?.()[0]
        if (foot) { // zu Fuß liest die Laufzeit das Gamepad selbst; nur Start (9) öffnet und schließt hier die Pause
          const start = navigator.getGamepads?.()[0]?.buttons[9]?.pressed ? 4 : 0
          if (start & ~padEdges) st.pause = true
          padEdges = start
        }
        if (rally) {
          const mask=(gp?.buttons[3]?.pressed?1:0)|(gp?.buttons[1]?.pressed?2:0)|(gp?.buttons[9]?.pressed?4:0)
          const tap=mask&~padEdges
          st.camNext ||= !!(tap&1);st.flip ||= !!(tap&2);st.pause ||= !!(tap&4)
          padEdges=mask
        }
        if (gp) {
          const ax = gp.axes[0] || 0; if (Math.abs(ax) > 0.15) steer = rally ? -Math.sign(ax)*Math.pow((Math.abs(ax)-.15)/.85,1.35) : -ax
          const rt = gp.buttons[7]?.value || 0, lt = gp.buttons[6]?.value || 0
          if (rt || lt) throttle = rt - lt
          if (gp.buttons[0]?.pressed || gp.buttons[5]?.pressed) fire = true
          if (gp.buttons[2]?.pressed || gp.buttons[4]?.pressed) alt = true
        }
      } catch { }
      const out = { throttle, steer, brake, boost, fire, alt, camNext: st.camNext, flip: st.flip, pause: st.pause }
      if(moto){
        let pads
        try {pads=navigator.getGamepads?.()}catch{}
        const r=poll(pads,k)
        out.ride=r
        out.spaceTap = !!st.spaceTap
        st.spaceTap = false
        out.alt=k('KeyK')||st.alt||touchAlt
        out.fire||=k('KeyE')
        if(r.steer)out.steer=r.steer
        if(r.rt||r.lt)out.throttle=r.rt-r.lt
        if(r.trick)out.fire=true
        out.camNext ||= r.cam
        out.flip ||= r.reset
        out.pause ||= r.pause
      }
      st.camNext = st.flip = st.pause = false
      return out
    },
    dispose() { removeEventListener('keydown', kd); removeEventListener('keyup', ku); removeEventListener('blur', blur); el.removeEventListener('mousedown', md); removeEventListener('mouseup', mu); el.removeEventListener('contextmenu', cm); joy?.destroy(); btns?.remove() },
  }
}
