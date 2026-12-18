// Bau-Kit Vorschau (Debug-Seite, nicht im Hub): Haus oder Viertel mit freier Kamera ansehen und fotografieren.
// Bauen: tests/e2e/bau.mjs bündelt diese Datei nach dist/bau/. Hash: #haus | #viertel, &q=ultra, &seed=3, &nacht
// Steuerung: Maus ziehen = umsehen, WASD/Pfeile = gehen, Q/E = runter/hoch, Shift = schnell.
import * as THREE from 'three/webgpu'
import { createRenderer } from '../render.js'
import { applyStyle } from '../styles.js'
import { createPost, tierPixelRatio } from '../post.js'
import { haus, viertel, moebel, licht } from './index.js'

const hp = new URLSearchParams(location.hash.slice(1).replace(/^([a-z]+)/, 'was=$1'))
const was = hp.get('was') || 'haus', tier = hp.get('q') || 'medium', seed = +(hp.get('seed') || 1)
const canvas = document.querySelector('canvas')
const { renderer, backend } = await createRenderer(canvas, hp.has('webgpu') ? 'auto' : 'webgl')
renderer.setPixelRatio(tierPixelRatio(tier, devicePixelRatio))
const scene = new THREE.Scene()
const camera = new THREE.PerspectiveCamera(+(hp.get('fov') || 72), innerWidth / innerHeight, 0.05, 900)
const ctx = { scene, renderer, lights: [], light: { elevation: hp.has('nacht') ? 8 : 38, azimuth: 35 } }
applyStyle(ctx, 'realistic', tier)
const post = createPost(renderer, scene, camera)
function resize() { renderer.setSize(innerWidth, innerHeight, false); camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix() }
addEventListener('resize', resize); resize()

let built = null
const ground = new THREE.Mesh(new THREE.PlaneGeometry(600, 600), new THREE.MeshStandardMaterial({ color: 0x55604a, roughness: 1 }))
ground.rotation.x = -Math.PI / 2; ground.position.y = -0.01; ground.receiveShadow = true
if (was === 'haus') {
  scene.add(ground)
  built = haus({ seed, etagen: +(hp.get('etagen') || 2), tier, dach: hp.get('dach') || undefined, fassade: hp.get('fassade') || undefined })
} else if (was === 'moebel') {
  scene.add(ground)
  const g = new THREE.Group(); let x = -12
  for (const n of moebel.liste) { const m = moebel[n]({ tier }); m.position.set(x, 0, (moebel.liste.indexOf(n) % 2) * 3); x += 2.6; g.add(m) }
  built = { group: g, colliders: [], update() { } }
} else {
  const n = +(hp.get('n') || 6)
  built = viertel({ seed, bloecke: [n, n], tier, nacht: hp.has('nacht') ? 1 : 0 })
}
scene.add(built.group)
function nacht() { // Vorschau-Nacht: dunkler Himmel, Mondlicht, kaum Umgebungslicht – Fenster und Laternen leuchten
  licht.nacht = 1; ctx.light.intensity = 0.35; ctx.light.color = 0x7d8fb8; ctx.light.exposure = 1.1; applyStyle(ctx, 'realistic', tier)
  scene.background = new THREE.Color(0x070b16); scene.environmentIntensity = 0.06
  if (scene.fog) scene.fog.color.set(0x0b1020)
  for (const l of ctx.lights) if (l.isHemisphereLight) l.intensity = 0.08
}
if (hp.has('nacht')) nacht()

// Kamera: Position + Blickwinkel
const cam = { p: new THREE.Vector3(0, 1.65, 12), yaw: 0, pitch: 0 }
const keys = new Set()
addEventListener('keydown', e => keys.add(e.code)); addEventListener('keyup', e => keys.delete(e.code))
let drag = null
canvas.addEventListener('pointerdown', e => { drag = [e.clientX, e.clientY]; canvas.setPointerCapture(e.pointerId) })
canvas.addEventListener('pointermove', e => { if (!drag) return; cam.yaw -= (e.clientX - drag[0]) * 0.004; cam.pitch = Math.max(-1.5, Math.min(1.5, cam.pitch - (e.clientY - drag[1]) * 0.004)); drag = [e.clientX, e.clientY] })
canvas.addEventListener('pointerup', () => { drag = null })
function look(p, t) { cam.p.set(...p); const d = new THREE.Vector3(...t).sub(cam.p); cam.yaw = Math.atan2(-d.x, -d.z); cam.pitch = Math.atan2(d.y, Math.hypot(d.x, d.z)) }
function apply() { camera.position.copy(cam.p); camera.rotation.set(cam.pitch, cam.yaw, 0, 'YXZ') }
let last = performance.now()
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000); last = now
  const sp = (keys.has('ShiftLeft') ? 12 : 3.5) * dt, f = new THREE.Vector3(-Math.sin(cam.yaw), 0, -Math.cos(cam.yaw)), rgt = new THREE.Vector3(-f.z, 0, f.x)
  if (keys.has('KeyW') || keys.has('ArrowUp')) cam.p.addScaledVector(f, sp)
  if (keys.has('KeyS') || keys.has('ArrowDown')) cam.p.addScaledVector(f, -sp)
  if (keys.has('KeyD') || keys.has('ArrowRight')) cam.p.addScaledVector(rgt, sp)
  if (keys.has('KeyA') || keys.has('ArrowLeft')) cam.p.addScaledVector(rgt, -sp)
  if (keys.has('KeyE')) cam.p.y += sp; if (keys.has('KeyQ')) cam.p.y -= sp
  apply(); built.update?.(dt, cam.p)
  ctx.sun && ctx.sun.position.copy(cam.p).add(ctx.sunOff); ctx.sun?.target.position.copy(cam.p)
  post.render('realistic', tier)
  requestAnimationFrame(frame)
}
apply()
window.__bau = {
  backend, built, camera, cam, look, scene, licht,
  /** Kamera setzen, Türen/LOD nachziehen, ein paar Bilder malen */
  async view(p, t, steps = 30) { look(p, t); apply(); for (let i = 0; i < steps; i++) built.update?.(1 / 30, cam.p); ctx.sun.position.copy(cam.p).add(ctx.sunOff); ctx.sun.target.position.copy(cam.p); for (let i = 0; i < 3; i++) { post.render('realistic', tier); await new Promise(r => requestAnimationFrame(r)) } },
  /** Kamera in der Tür eines Raums, Blick in die gegenüberliegende Ecke */
  roomCam(name, etage, hi) {
    const Hs = hi != null ? built.haeuser[hi] : built; Hs.group.updateMatrixWorld(true)
    const P = Hs.plan, room = P.rooms.find(r => r.name === name && (etage == null || r.etage === etage))
    if (!room) return null
    const fl = room.etage * 3, cx = (room.x0 + room.x1) / 2, cz = (room.z0 + room.z1) / 2
    let p = null
    for (const wl of P.walls) if (wl.etage === room.etage) for (const op of wl.openings) {
      if (op.kind === 'fenster' || p) continue
      const on = wl.axis === 'x' ? op.at > room.x0 && op.at < room.x1 && (Math.abs(wl.c - room.z0) < wl.t || Math.abs(wl.c - room.z1) < wl.t)
        : op.at > room.z0 && op.at < room.z1 && (Math.abs(wl.c - room.x0) < wl.t || Math.abs(wl.c - room.x1) < wl.t)
      if (!on) continue
      const k = wl.t / 2 + 0.3
      p = wl.axis === 'x' ? [op.at, wl.c + Math.sign(cz - wl.c) * k] : [wl.c + Math.sign(cx - wl.c) * k, op.at]
    }
    if (!p) p = [room.x0 + 0.4, room.z1 - 0.4]
    const tx = Math.abs(room.x0 - p[0]) > Math.abs(room.x1 - p[0]) ? room.x0 : room.x1, tz = Math.abs(room.z0 - p[1]) > Math.abs(room.z1 - p[1]) ? room.z0 : room.z1
    const m = Hs.group.matrixWorld, a = new THREE.Vector3(p[0], fl + 1.7, p[1]).applyMatrix4(m), b = new THREE.Vector3((tx + cx) / 2, fl + 0.9, (tz + cz) / 2).applyMatrix4(m)
    return [a.toArray(), b.toArray()]
  },
  /** Gehweg an einer Straße mitten im Viertel, Blick die Straße entlang */
  streetCam() {
    const st = built.strassen.slice().sort((p, q) => Math.hypot((p.a[0] + p.b[0]) / 2, (p.a[1] + p.b[1]) / 2) - Math.hypot((q.a[0] + q.b[0]) / 2, (q.a[1] + q.b[1]) / 2))[0]
    const dx = st.b[0] - st.a[0], dz = st.b[1] - st.a[1], L = Math.hypot(dx, dz), ux = dx / L, uz = dz / L, px = -uz, pz = ux, o = st.breite / 2 + 1.4
    return [[st.a[0] + ux * 4 + px * o, 1.85, st.a[1] + uz * 4 + pz * o], [st.b[0] - px * 3, 3.5, st.b[1] - pz * 3]]
  },
  calls() { post.render('realistic', tier); const i = renderer.info.render; return { drawCalls: i.drawCalls, triangles: i.triangles } },
  /** Noch nicht geladene Bilder in der Szene (Bibliothek lädt im Hintergrund) */
  texturesPending() {
    let n = 0
    scene.traverse(o => { const m = o.material; if (!m) return; for (const k of ['map', 'normalMap', 'roughnessMap', 'aoMap']) { const t = m[k]; if (t && t.isTexture && !t.isDataTexture && !t.isCanvasTexture && !(t.source?.data?.width > 0)) n++ } })
    return n
  },
  ready: true,
}
if (!hp.has('still')) requestAnimationFrame(frame)
