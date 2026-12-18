// Kino-Grafik: Nachbearbeitung je Grafikstufe (WebGPU, läuft auch auf dem WebGL2-Ersatz).
// Niedrig: direkt malen (MSAA) · Mittel: Glühen + FXAA · Hoch: + Umgebungsverdeckung (GTAO), Farblook, Vignette
// Ultra: + SMAA, Bewegungsunschärfe bei Tempo, mehr Auflösung. Fotomodus: + Tiefenunschärfe.
// Reihenfolge: Szene (HDR, linear) → AO → Tiefenunschärfe → Bewegungsunschärfe → + Glühen → Belichtung
//            → Tone-Mapping (AgX/ACES/…) → Farblook + Vignette + Korn (Bildschirmfarben) → Kantenglättung.
import * as THREE from 'three/webgpu'
import { pass, mrt, output, normalView, velocity, uniform, vec3, vec4, float, Fn, mix, luminance, screenUV, smoothstep, renderOutput, clamp, time, convertToTexture, screenCoordinate, fract, dot, vec2 } from 'three/tsl'
import { bloom } from 'three/addons/tsl/display/BloomNode.js'
import { ao } from 'three/addons/tsl/display/GTAONode.js'
import { fxaa } from 'three/addons/tsl/display/FXAANode.js'
import { smaa } from 'three/addons/tsl/display/SMAANode.js'
import { dof } from 'three/addons/tsl/display/DepthOfFieldNode.js'
import { motionBlur } from 'three/addons/tsl/display/MotionBlur.js'

export { TIERS, TIER_NAMES, TIER_HINT, tierPixelRatio } from './tiers.js'
import { PREFS, pick, fxKey } from './prefs.js'

// Farblooks (nach dem Tone-Mapping): Sättigung, Kontrast, Farbstich, Schatten/Lichter-Tönung, Vignette, Korn
export const GRADES = {
  natuerlich: { name: 'Natürlich', sat: 1.04, con: 1.03, tint: [1, 1, 1], lo: [0, 0, 0], hi: [0, 0, 0], vig: 0.18, grain: 0.012, exp: 1 },
  kino: { name: 'Kino', sat: 1.1, con: 1.1, tint: [1.01, 1, 0.98], lo: [-0.018, 0.004, 0.03], hi: [0.035, 0.012, -0.03], vig: 0.32, grain: 0.022, exp: 1.05 },
  warm: { name: 'Warm', sat: 1.08, con: 1.05, tint: [1.07, 1.0, 0.88], lo: [0.01, 0, -0.015], hi: [0.03, 0.01, -0.02], vig: 0.25, grain: 0.016, exp: 1.05 },
  kalt: { name: 'Kalt', sat: 0.95, con: 1.08, tint: [0.9, 0.99, 1.1], lo: [-0.01, 0.005, 0.03], hi: [0, 0.01, 0.02], vig: 0.28, grain: 0.016, exp: 1 },
  noir: { name: 'Noir', sat: 0, con: 1.32, tint: [1, 1, 1], lo: [0, 0, 0], hi: [0, 0, 0], vig: 0.55, grain: 0.05, exp: 1.05 },
}
// Standard-Look je Art-Style (Realistisch = Kino, Toon/Low-Poly leicht und farbig)
const STYLE_GRADE = { realistic: 'kino', toon: 'natuerlich', lowpoly: 'natuerlich' }

export function createPost(renderer, scene, camera) {
  const u = {
    exposure: uniform(1), sat: uniform(1), con: uniform(1), tint: uniform(new THREE.Vector3(1, 1, 1)),
    lo: uniform(new THREE.Vector3()), hi: uniform(new THREE.Vector3()), vig: uniform(0.2), grain: uniform(0.01),
    focus: uniform(12), blur: uniform(0), blurRange: uniform(3), motion: uniform(0),
  }
  let pipeline = null, key = '', info = { tier: 'low', effects: [] }, owned = []
  // Durchsichtige Teile (Staub, Funken, Rauch) schreiben Null mit Material-Mischung → Normalen/Tempo darunter bleiben,
  // sonst rechnet die AO auf dem Sprite-Viereck (dunkle Kästen). Entschieden beim Bauen je Material, ohne Durchlaufen der Szene.
  const behindFx = (node, n = 3) => Fn((_, builder) => builder.material?.transparent ? vec4(0, 0, 0, 0) : n === 2 ? vec4(node, 0, 1) : vec4(node, 1))()
  const freeOwned = () => { for (const n of owned) { try { n.dispose?.() } catch { } } owned = [] }
  // Knoten mit eigenen Render-Zielen merken (auch das RTT davor), damit sie beim Umbau freigegeben werden
  const own = (n) => { owned.push(n); if (n?.textureNode?.isRTTNode) owned.push(n.textureNode); return n }
  const photo = { on: false, grade: null, exposure: 1, focus: 12, blur: 0 }

  const graded = Fn(([c]) => {
    const col = c.rgb.toVar()
    const l = luminance(col)
    col.assign(mix(vec3(l), col, u.sat))
    col.assign(col.sub(0.46).mul(u.con).add(0.46))
    col.addAssign(mix(u.lo, u.hi, smoothstep(0.15, 0.85, l)))
    col.mulAssign(u.tint)
    const d = screenUV.sub(0.5).mul(vec3(1.25, 1, 0).xy).length()
    col.mulAssign(float(1).sub(smoothstep(0.3, 0.95, d).mul(u.vig)))
    // Korn: Interleaved-Gradient-Noise (keine Streifen wie bei hash(uv)), wechselt jedes Bild
    const px = screenCoordinate.xy.add(fract(time.mul(7.13)).mul(97))
    col.addAssign(fract(float(52.9829189).mul(fract(dot(px, vec2(0.06711056, 0.00583715))))).sub(0.5).mul(u.grain))
    return vec4(clamp(col, 0, 1), 1)
  })

  function build(style, tier) {
    const fx = []
    const hiQ = tier === 'high' || tier === 'ultra' || photo.on
    // Einzelne Effekte (Werkstatt → Grafik-Details): 'auto' = wie die Stufe, sonst an/aus erzwungen
    const useAO = pick(PREFS.ao, hiQ), useMotion = !photo.on && pick(PREFS.motion, tier === 'ultra'), useBloom = pick(PREFS.bloom, tier !== 'low')
    const aa = PREFS.aa === 'auto' ? (tier === 'ultra' || photo.on ? 'smaa' : 'fxaa') : PREFS.aa
    freeOwned()
    const sp = own(pass(scene, camera, { samples: 0 }))
    const targets = { output }
    if (useAO) targets.normal = behindFx(normalView)
    if (useMotion) targets.velocity = behindFx(velocity, 2)
    if (Object.keys(targets).length > 1) {
      const m = mrt(targets), keep = new THREE.BlendMode(THREE.MaterialBlending)
      for (const k of Object.keys(targets)) if (k !== 'output') m.setBlendMode(k, keep)
      sp.setMRT(m)
    }
    const color = sp.getTextureNode('output')
    let hdr = color
    if (useAO) {
      const a = own(ao(sp.getTextureNode('depth'), sp.getTextureNode('normal'), camera))
      a.resolutionScale = tier === 'ultra' ? 1 : 0.5
      a.radius.value = style === 'realistic' ? 0.6 : 0.45
      a.distanceExponent.value = 1.4; a.thickness.value = 1.2; a.samples.value = tier === 'ultra' ? 16 : 10
      const k = style === 'realistic' ? 0.9 : 0.6
      hdr = hdr.mul(vec4(vec3(mix(float(1), a.getTextureNode().r, k)), 1))
      fx.push('AO')
    }
    if (photo.on) {
      const d = own(dof(hdr, sp.getViewZNode(), u.focus, u.blurRange, u.blur))
      hdr = d; fx.push('Tiefenunschärfe')
    } else if (useMotion) {
      hdr = motionBlur(own(convertToTexture(hdr)), sp.getTextureNode('velocity').mul(u.motion), 12); fx.push('Bewegungsunschärfe')
    }
    if (useBloom) {
      const real = style === 'realistic'
      const b = own(bloom(color, real ? 0.22 : 0.16, real ? 0.55 : 0.4, real ? 1.0 : 0.82))
      hdr = hdr.add(b); fx.push('Glühen')
    }
    hdr = vec4(hdr.rgb.mul(u.exposure), 1)
    let out = renderOutput(hdr)
    out = graded(out); fx.push('Farblook')
    if (photo.on || pick(PREFS.grain, hiQ)) fx.push('Filmkorn')
    if (aa === 'smaa' || aa === 'fxaa') { out = own(aa === 'smaa' ? smaa(out) : fxaa(out)); fx.push(aa.toUpperCase()) }
    if (!pipeline) pipeline = new THREE.RenderPipeline(renderer)
    pipeline.outputColorTransform = false
    pipeline.outputNode = out
    pipeline.needsUpdate = true
    return fx
  }

  function applyGrade(style, tier) {
    const g = GRADES[photo.on && photo.grade ? photo.grade : (STYLE_GRADE[style] || 'natuerlich')]
    const light = tier === 'medium' && !photo.on // Mittel: nur dezenter Look, keine Vignette/Korn
    const film = photo.on || pick(PREFS.grain, tier === 'high' || tier === 'ultra') // Filmkorn + Vignette
    u.sat.value = light ? 1 + (g.sat - 1) * 0.5 : g.sat
    u.con.value = light ? 1 + (g.con - 1) * 0.5 : g.con
    u.tint.value.set(...g.tint); u.lo.value.set(...g.lo); u.hi.value.set(...g.hi)
    u.vig.value = film ? g.vig : 0
    u.grain.value = !film ? 0 : style === 'realistic' ? g.grain : g.grain * 0.4
    u.exposure.value = g.exp * (photo.on ? photo.exposure : 1)
    u.focus.value = photo.focus; u.blur.value = photo.blur
  }

  // Niedrig malt direkt – außer ein Effekt ist in der Werkstatt ausdrücklich eingeschaltet
  const forced = () => PREFS.ao === 'on' || PREFS.bloom === 'on' || PREFS.motion === 'on' || PREFS.grain === 'on' || PREFS.aa === 'fxaa' || PREFS.aa === 'smaa'
  return {
    u, photo,
    get info() { return info },
    // Jeden Frame: baut die Kette neu, wenn sich Stil/Stufe/Fotomodus geändert hat
    render(style, tier, motion = 0) {
      const k = `${style}|${tier}|${photo.on}|${fxKey()}`
      const direct = tier === 'low' && !photo.on && !forced()
      if (k !== key) {
        key = k
        if (direct) { info = { tier, effects: ['MSAA'] }; freeOwned() }
        else {
          try { info = { tier, effects: build(style, tier) } }
          catch (e) { console.warn('Nachbearbeitung geht nicht, male direkt', e); info = { tier, effects: ['MSAA'], error: String(e?.message || e) }; freeOwned(); pipeline?.dispose(); pipeline = null }
        }
      }
      applyGrade(style, tier)
      u.motion.value = motion
      if (direct || !pipeline) renderer.render(scene, camera)
      else pipeline.render()
    },
    invalidate() { key = '' },
    dispose() { freeOwned(); pipeline?.dispose(); pipeline = null; key = '' },
  }
}
