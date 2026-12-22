// Eingabe: Tastatur, Maus (Pointer-Lock), Gamepad, Handy-Knöpfe → eine Eingabe je Schritt; Blick sofort je Bild.
import { PREFS } from '../prefs.js'
import { clamp } from './kontext.js'

export function createEingabe(S, stage) {
  const { hud, fhud, g, canvas, touch, P } = S // stage = Bühne um das Bild (trägt .photo im Fotomodus)
  let inp = {}
  const keys = new Set(), edges = { slot: null, next: 0, nade: false, mode: false, reload: false, crouchT: false, fire: false }
  // Neu gebaut, während die Maus schon (oder gleich) gefangen ist (Neustart aus der Pause): den Fang übernehmen
  let look = { x: 0, y: 0 }, locked = document.pointerLockElement === canvas, lockWanted = locked, crouchToggle = false
  let eTaste = null, padAlt = 0 // E gedrückt als 'use' oder 'lean' (entscheidet sich beim Drücken) · Gamepad-Knöpfe des letzten Schritts
  const typing = t => t?.closest?.('input,textarea,select,[contenteditable]')
  // Waffenschrank offen: E oder Esc schließt, alle anderen Spiel-/Hub-Kürzel ruhen (Tab, Enter, Leertaste bedienen die Knöpfe)
  const kdS = e => {
    if (!S.schrank.auf || typing(e.target)) return
    e.stopImmediatePropagation()
    if (e.code === 'KeyE' || e.code === 'Escape') { e.preventDefault(); if (!e.repeat) S.schrank.aktion('zu') }
  }
  addEventListener('keydown', kdS, true)
  const kd = e => {
    if (typing(e.target)) return
    // E beim Zielen lehnt nach rechts. Sonst: Benutzen – nimmt es niemand an ('use' liefert nicht true), öffnet der Waffenschrank
    if (e.code === 'KeyE' && !e.repeat) {
      eTaste = S.I.aim ? 'lean' : 'use'
      if (eTaste === 'use' && !(spielt() && S.call('use') === true) && S.schrank.lager.length) { S.schrank.aktion('auf'); if (S.schrank.auf) return }
    }
    keys.add(e.code)
    // Nur im laufenden Spiel merken: in der Pause gedrückt, flöge sonst beim „Weiter“ sofort eine Granate
    if (spielt()) {
      if (/^Digit[1-9]$/.test(e.code)) edges.slot = +e.code.slice(5) - 1
      if (e.code === 'KeyG') edges.nade = true
      if (e.code === 'KeyB') edges.mode = true
      if (e.code === 'KeyR') edges.reload = true
      if (e.code === 'KeyC') crouchToggle = !crouchToggle
    }
    if (e.code === 'KeyF' && locked) document.exitPointerLock?.()
    if (e.code === 'ControlLeft' || e.code === 'ControlRight') { e.preventDefault?.(); crouchToggle = false }
  }
  const ku = e => { keys.delete(e.code); if (e.code === 'KeyE') eTaste = null }
  const mm = e => { if (locked) { look.x += e.movementX || 0; look.y += e.movementY || 0 } }
  const wheel = e => { if (!running()) return; edges.next += Math.sign(e.deltaY); e.preventDefault() }
  const click = () => {
    if (touch || locked || stage.classList.contains('photo')) return
    // Rohe Mausdaten (ohne Maus-Beschleunigung des Systems) = direkteres Zielen; ältere Browser: normal
    const plain = () => { try { const r = canvas.requestPointerLock?.(); r?.catch?.(() => { }) } catch { } }
    try { const r = canvas.requestPointerLock?.({ unadjustedMovement: true }); if (r?.catch) r.catch(plain); else if (!r) plain() } catch { plain() }
    lockWanted = true; suppressFire = true
    if (g.paused && pausedByLock) { g.paused = false; pausedByLock = false }
  }
  let suppressFire = false, pausedByLock = false
  const plc = () => {
    locked = document.pointerLockElement === canvas
    if (locked) lockWanted = true
    if (!locked && lockWanted && !S.schrank.auf && !g.paused && !g.over && !stage.classList.contains('photo') && running()) { g.paused = true; pausedByLock = true }
  }
  const running = () => hud.shell?.laeuft?.() ?? !document.querySelector('#startOv:not(.hidden)')
  const spielt = () => running() && !g.paused && !g.over && !!S.pl?.alive
  // mousemove liefert der Browser direkt vor jedem Bild, schon zusammengefasst. (pointerrawupdate feuert bei 1000-Hz-Mäusen
  // bis zu 1000-mal je Sekunde und verstopft den Haupt-Thread – das fühlte sich träge an.)
  // Klick gleich beim Drücken merken: auch ein Klick, der kürzer als ein Bild ist, löst aus
  const md = e => { if (locked && e.button === 0) edges.fire = true }
  addEventListener('keydown', kd); addEventListener('keyup', ku); addEventListener('blur', leeren); document.addEventListener('mousemove', mm); canvas.addEventListener('mousedown', md)
  canvas.addEventListener('wheel', wheel, { passive: false }); canvas.addEventListener('click', click); document.addEventListener('pointerlockchange', plc)
  // Start-Knopf des Hubs (Missionswahl): derselbe Klick fängt gleich die Maus
  const startAb = hud.shell?.beimStart?.(() => click())
  function readInput() {
    const k = c => keys.has(c), T = fhud.touch
    const I = {
      mx: (k('KeyD') ? 1 : 0) - (k('KeyA') ? 1 : 0), my: (k('KeyW') ? 1 : 0) - (k('KeyS') ? 1 : 0),
      fire: !!inp.fire || T.fire, aim: !!(inp.aim || inp.alt) || T.aim, jump: !!(inp.jump || inp.brake) || T.jump,
      sprint: !!(inp.sprint || inp.boost), crouch: !!inp.crouch || k('ControlLeft') || k('ControlRight') || crouchToggle || T.crouch,
      reload: !!(inp.reload || inp.flip) || edges.reload || T.reload, nade: !!inp.nade || edges.nade || T.nade, lookX: inp.lookX || 0, lookY: inp.lookY || 0,
      use: !!inp.use || eTaste === 'use' || !!T.use, lean: +inp.lean || 0, // Benutzen (halten) · Lehnen (−1 links … 1 rechts)
    }
    // Hub-Eingabe (W/S = throttle, A/D = steer) und Test-Eingabe (moveX/moveY)
    if (!I.mx && !I.my) { I.mx = inp.moveX ?? -(inp.steer || 0); I.my = inp.moveY ?? (inp.throttle || 0) }
    if (T.move.x || T.move.y) { I.mx = T.move.x; I.my = T.move.y; if (T.move.y > 0.92) I.sprint = true }
    // Gamepad: Sticks laufen/schauen, LT zielen, RT feuern, A springen, B ducken, X laden, Y Waffe weiter, RB Granate, LB benutzen, L3 sprinten (Start = Pause, liest der Hub)
    try {
      const gp = navigator.getGamepads?.()[0]
      if (gp) {
        const ax = i => Math.abs(gp.axes[i] || 0) > 0.15 ? gp.axes[i] : 0, b = i => !!gp.buttons[i]?.pressed
        if (ax(0) || ax(1)) { I.mx = ax(0); I.my = -ax(1) }
        look.x += ax(2) * Math.abs(ax(2)) * 24; look.y += ax(3) * Math.abs(ax(3)) * 16 // quadratisch: fein in der Mitte; takeLook rechnet PREFS.sens ein
        if (gp.buttons[7]?.value > 0.3) I.fire = true
        if (gp.buttons[6]?.value > 0.3) I.aim = true
        if (b(0)) I.jump = true
        if (b(2)) I.reload = true
        if (b(10)) I.sprint = true
        if (b(1)) I.crouch = true
        if (b(4)) I.use = true
        const jetzt = (b(3) ? 1 : 0) | (b(5) ? 2 : 0), neu = jetzt & ~padAlt; padAlt = jetzt
        if (neu & 1) edges.next += 1
        if (neu & 2) I.nade = true
        if (I.aim) I.lean += (b(15) ? 1 : 0) - (b(14) ? 1 : 0) // Steuerkreuz links/rechts
      }
    } catch { }
    if (I.aim) I.lean += (eTaste === 'lean' ? 1 : 0) - (k('KeyQ') ? 1 : 0)
    I.lean = clamp(I.lean, -1, 1)
    if (edges.fire) { I.fire = true; edges.fire = false }
    if (suppressFire) { if (I.fire) I.fire = false; else suppressFire = false }
    if (T.swap && !edges.touchSwap) { edges.next += 1 } edges.touchSwap = T.swap
    let slot = inp.weapon ?? edges.slot
    if (typeof slot === 'string') slot = S.pl.weapons.indexOf(slot)
    I.slot = slot; I.next = edges.next; I.mode = edges.mode || !!inp.mode
    edges.slot = null; edges.next = 0; edges.nade = false; edges.mode = false; edges.reload = false
    T.reload = false; T.nade = false
    return I
  }
  // Maus/Touch-Blick sofort übernehmen: vor jedem Physikschritt (Schüsse gehen dorthin, wo man gerade hinschaut) und vor jedem Bild
  function takeLook() {
    const pl = S.pl
    const T = fhud.touch
    if (pl.alive && !g.paused && !S.schrank.auf) {
      const p = P(), sens = 0.0022 * (p.sens || 1) * (PREFS.sens || 1) * (S.fovNow / p.fov)
      pl.yaw -= (look.x + T.look.x * 1.9) * sens; pl.pitch = clamp(pl.pitch - (look.y + T.look.y * 1.9) * sens * (PREFS.invertY ? -1 : 1), -1.5, 1.5)
    }
    look.x = look.y = 0; T.look.x = T.look.y = 0
  }
  // Gamepad, Steuerkreuz hoch: Waffenschrank auf und zu. Je Bild gefragt, weil das Spiel bei offenem Schrank keine Schritte macht.
  let padSchrank = false
  function padBild() {
    let an = false
    try { an = !!navigator.getGamepads?.()[0]?.buttons[12]?.pressed } catch { }
    if (an && !padSchrank && S.schrank.lager.length) S.schrank.aktion(S.schrank.auf ? 'zu' : 'auf')
    padSchrank = an
  }
  function setInput(i) { inp = i || {} }
  function leeren() { keys.clear(); eTaste = null } // alle gehaltenen Tasten vergessen (Waffenschrank auf/zu, Fenster verliert den Fokus)
  function eingabeDispose() {
    startAb?.()
    removeEventListener('keydown', kdS, true); removeEventListener('keydown', kd); removeEventListener('keyup', ku); removeEventListener('blur', leeren); document.removeEventListener('mousemove', mm); canvas.removeEventListener('mousedown', md)
    canvas.removeEventListener('wheel', wheel); canvas.removeEventListener('click', click); document.removeEventListener('pointerlockchange', plc)
    if (locked) document.exitPointerLock?.()
  }
  return { readInput, takeLook, padBild, setInput, running, lock: click, leeren, dispose: eingabeDispose, get locked() { return locked }, get pausedByLock() { return pausedByLock } }
}
