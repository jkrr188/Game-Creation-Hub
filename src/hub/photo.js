// Fotomodus (F): Spiel anhalten, freie Kamera (ziehen = drehen, Rad = Abstand, WASD/QE = fliegen),
// Tiefenunschärfe, Belichtung, Looks, HUD weg, Foto als PNG in doppelter Auflösung.
import * as THREE from 'three/webgpu'
import { GRADES } from '../kit/looks.js'
import { control } from './tune.js'

export function createPhoto({ shortcut = 'KeyF', stage, canvas, camera, post, renderer, resize, draw, getApi, hud, onChange = () => { } }) {
  const $ = id => document.getElementById(id)
  const ui = $('photoUi'), P = post.photo
  const target = new THREE.Vector3(), sph = new THREE.Spherical(), keys = new Set()
  let saved = null, wasPaused = false, drag = null
  const ROWS = [
    { key: 'focus', label: 'Fokus-Abstand', min: 1, max: 120, step: 0.5, unit: ' m', def: 12 },
    { key: 'blur', label: 'Unschärfe', min: 0, max: 8, step: 0.25, def: 2.5, hint: '0 = alles scharf' },
    { key: 'exposure', label: 'Belichtung', min: 0.4, max: 2.5, step: 0.05, unit: '×', def: 1, digits: 2 },
    { key: 'fov', label: 'Brennweite', min: 15, max: 100, step: 1, unit: '°', def: 50, hint: 'Sichtfeld' },
  ]
  const val = Object.fromEntries(ROWS.map(r => [r.key, r.def]))
  const ctl = {}
  const apply = () => {
    P.focus = val.focus; P.blur = val.blur; P.exposure = val.exposure
    post.u.blurRange.value = Math.max(1.5, val.focus * 0.5)
    camera.fov = val.fov; camera.updateProjectionMatrix()
  }
  for (const r of ROWS) { ctl[r.key] = control(r, val[r.key], v => { val[r.key] = v; ctl[r.key].set(v); apply() }); $('phRows').append(ctl[r.key].el) }
  // Look als Ausklappliste (13 Looks passen nicht in eine Segment-Zeile)
  const gr = { key: 'grade', id: 'phLook', label: 'Look', type: 'choice', def: 'kino', options: Object.entries(GRADES).map(([k, v]) => [k, v.name]) }
  const g = control(gr, 'kino', k => { P.grade = k; g.set(k) })
  const old = $('phGrades'); old.replaceWith(g.el); g.el.id = 'phGrades'

  const place = () => { camera.position.copy(target).add(new THREE.Vector3().setFromSpherical(sph)); camera.lookAt(target) }
  function enter() {
    const api = getApi(); if (!api || P.on) return
    wasPaused = api.g.paused; api.g.paused = true
    saved = { p: camera.position.clone(), q: camera.quaternion.clone(), fov: camera.fov }
    // Ziel = Punkt vor der Kamera im Fokus-Abstand, Start-Blick wie im Spiel
    const fwd = new THREE.Vector3(0, 0, -1).applyQuaternion(camera.quaternion)
    val.focus = 8; val.fov = Math.round(camera.fov)
    target.copy(camera.position).addScaledVector(fwd, val.focus)
    sph.setFromVector3(camera.position.clone().sub(target))
    for (const r of ROWS) ctl[r.key].set(val[r.key])
    P.on = true; P.grade = P.grade || 'kino'; apply()
    stage.classList.add('photo'); ui.hidden = false; $('phMsg').textContent = ''
    $('phShot').focus(); onChange(true)
  }
  function exit() {
    if (!P.on) return
    P.on = false; stage.classList.remove('photo'); ui.hidden = true
    if (saved) { camera.position.copy(saved.p); camera.quaternion.copy(saved.q); camera.fov = saved.fov; camera.updateProjectionMatrix() }
    const api = getApi(); if (api) api.g.paused = wasPaused
    keys.clear(); onChange(false)
  }
  function update(dt) {
    if (!P.on) return
    const sp = (keys.has('ShiftLeft') || keys.has('ShiftRight') ? 30 : 8) * dt
    const fwd = new THREE.Vector3(); camera.getWorldDirection(fwd); fwd.y = 0; fwd.normalize()
    const right = new THREE.Vector3().crossVectors(fwd, camera.up).normalize()
    if (keys.has('KeyW') || keys.has('ArrowUp')) target.addScaledVector(fwd, sp)
    if (keys.has('KeyS') || keys.has('ArrowDown')) target.addScaledVector(fwd, -sp)
    if (keys.has('KeyD') || keys.has('ArrowRight')) target.addScaledVector(right, sp)
    if (keys.has('KeyA') || keys.has('ArrowLeft')) target.addScaledVector(right, -sp)
    if (keys.has('KeyE')) target.y += sp
    if (keys.has('KeyQ')) target.y -= sp
    place()
  }
  // Foto in doppelter Auflösung (höchstens 7680 px breit). Nach dem Vergrößern einige Bilder malen: neue Shader und
  // Zwischenbilder sind erst nach ein paar Bildern fertig (WebGL kompiliert parallel – das erste große Bild zeigte sonst
  // nur grauen Brei aus der Tiefenunschärfe), TAA sammelt dabei Kanten-Details. toBlob direkt nach dem letzten Malen.
  async function snapshot() {
    const pr = renderer.getPixelRatio(), k = Math.max(1, Math.min(2, 7680 / Math.max(1, canvas.width)))
    renderer.setPixelRatio(pr * k); resize()
    try {
      for (let i = 0; i < 6; i++) { draw(); await new Promise(r => setTimeout(r, 40)) }
      draw()
      const w = canvas.width, h = canvas.height
      const blob = await new Promise(r => canvas.toBlob(r, 'image/png'))
      return { blob, w, h }
    } finally { renderer.setPixelRatio(pr); resize() }
  }
  async function save() {
    $('phMsg').textContent = 'Foto wird gerechnet …'
    const { blob, w, h } = await snapshot()
    if (!blob) { $('phMsg').textContent = 'Foto ging nicht.'; return null }
    const a = document.createElement('a'), d = new Date()
    a.download = `spielwerk-${d.toISOString().slice(0, 19).replace(/[T:]/g, '-')}.png`
    a.href = URL.createObjectURL(blob); a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 4000)
    $('phMsg').textContent = `Gespeichert: ${w} × ${h} Pixel`
    hud.toast('Foto gespeichert', 900)
    return { w, h, size: blob.size }
  }
  $('phShot').onclick = save
  $('phExit').onclick = exit
  canvas.addEventListener('pointerdown', e => { if (!P.on) return; drag = { x: e.clientX, y: e.clientY }; canvas.setPointerCapture?.(e.pointerId) })
  canvas.addEventListener('pointermove', e => {
    if (!P.on || !drag) return
    sph.theta -= (e.clientX - drag.x) * 0.006; sph.phi = Math.min(Math.PI - 0.05, Math.max(0.05, sph.phi - (e.clientY - drag.y) * 0.006))
    drag = { x: e.clientX, y: e.clientY }
  })
  addEventListener('pointerup', () => { drag = null })
  canvas.addEventListener('wheel', e => { if (!P.on) return; e.preventDefault(); sph.radius = Math.min(200, Math.max(1, sph.radius * (e.deltaY > 0 ? 1.1 : 0.9))); val.focus = +sph.radius.toFixed(1); ctl.focus.set(val.focus); apply() }, { passive: false })
  // Tasten: F an/aus, Esc raus. Im Fotomodus gehen die Tasten nicht ans Spiel (capture + stop).
  addEventListener('keydown', e => {
    const typing = e.target?.closest?.('input,textarea,select,[contenteditable]')
    if (typing) return
    if (!P.on) { if (e.code === shortcut && !e.repeat && !e.ctrlKey && !e.metaKey && !e.altKey) { e.preventDefault(); enter() } return }
    if (e.code === 'Escape' || e.code === shortcut) { e.preventDefault(); e.stopImmediatePropagation(); exit(); return }
    if (e.code === 'KeyH') { ui.classList.toggle('min') }
    keys.add(e.code); e.stopImmediatePropagation()
    if (['Space', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(e.code)) e.preventDefault()
  }, true)
  addEventListener('keyup', e => { keys.delete(e.code); if (P.on) e.stopImmediatePropagation() }, true)
  return { enter, exit, update, save, snapshot, get on() { return P.on } }
}
