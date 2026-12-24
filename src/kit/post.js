// Kino-Grafik: Nachbearbeitung je Grafikstufe und Art-Style (WebGPU, läuft auch auf dem WebGL2-Ersatz).
// Niedrig: direkt malen (MSAA) · Mittel: Glühen + FXAA + Stil-Look · Hoch: + Umgebungsverdeckung (GTAO), Farblook, Vignette
// Ultra: + SMAA, Bewegungsunschärfe, Spiegelungen (SSR), Lichtstrahlen · Kino: + TAA/TAAU, indirektes Licht (SSGI),
// Tiefenunschärfe, Linsenreflexe, Auto-Belichtung. Alles einzeln über PREFS (Werkstatt → Ansicht).
// Reihenfolge: Szene (HDR, linear, evtl. kleiner gerechnet) → GI/AO → SSR → Lichtstrahlen → Stil-Kanten → TAA(U)
//   → Tiefenunschärfe → Bewegungsunschärfe → + Glühen/Linsenreflexe → Belichtung → Tone-Mapping
//   → Farblook (Bildschirmfarben) → Stil-Look (Comic, Aquarell, Ölbild, Retro, Miniatur) → FXAA/SMAA
//   → FSR 1 (hochskalieren; davor alles in Render-Auflösung) oder Nachschärfen → Farbsäume → Vignette + Korn in voller Auflösung.
// Heavy-Effekte (SSR, SSGI, Lichtstrahlen) stehen auf „Auto“ nur mit echtem WebGPU an; „An“ erzwingt sie auch im WebGL2-Ersatz.
import * as THREE from 'three/webgpu'
import { pass, mrt, output, normalView, velocity, uniform, vec3, vec4, vec2, float, Fn, mix, luminance, smoothstep, renderOutput, clamp, time, convertToTexture, screenCoordinate, fract, dot, uv, floor, reference, perspectiveDepthToViewZ, metalness, roughness, diffuseColor, max, abs, sqrt, rotate, mx_noise_float, rtt, length, log2, mod, sin, pow, step } from 'three/tsl'
import { bloom } from 'three/addons/tsl/display/BloomNode.js'
import { ao } from 'three/addons/tsl/display/GTAONode.js'
import { fxaa } from 'three/addons/tsl/display/FXAANode.js'
import { smaa } from 'three/addons/tsl/display/SMAANode.js'
import { dof } from 'three/addons/tsl/display/DepthOfFieldNode.js'
import { motionBlur } from 'three/addons/tsl/display/MotionBlur.js'
import { traa } from 'three/addons/tsl/display/TRAANode.js'
import { taau } from 'three/addons/tsl/display/TAAUNode.js'
import { fsr1 } from 'three/addons/tsl/display/FSR1Node.js'
import { sharpen } from 'three/addons/tsl/display/SharpenNode.js'
import { ssr } from 'three/addons/tsl/display/SSRNode.js'
import { ssgi } from 'three/addons/tsl/display/SSGINode.js'
import { godrays } from 'three/addons/tsl/display/GodraysNode.js'
import { lensflare } from 'three/addons/tsl/display/LensflareNode.js'
import { gaussianBlur } from 'three/addons/tsl/display/GaussianBlurNode.js'
import { chromaticAberration } from 'three/addons/tsl/display/ChromaticAberrationNode.js'
import { styleBase, styleId, setRetroAspect } from './styles.js'

export { TIERS, TIER_NAMES, TIER_HINT, tierPixelRatio, renderRes } from './tiers.js'
import { TIER_RANK } from './tiers.js'
import { PREFS, pick, fxKey } from './prefs.js'

import { GRADES, Z } from './looks.js'
export { GRADES }
// Bild-Look je Art-Style: Farblook, Kanten (Tusche/Glühen), Raster, Papier, Ölbild (Kuwahara), Retro-Pixel, Tilt-Shift, Glühen-Stärke, AO-Stärke
// needs: Stil lebt vom Look → läuft auch auf Niedrig (Stil-Effekte „Auto“)
export const STYLE_LOOK = {
  realistic: { grade: 'kino', bloom: [0.22, 0.55, 2.5] }, // HDR: Sonne 3–4 → nur echte Spitzen glühen
  toon: { grade: 'lebendig', line: { w: 1.3, k: 0.9, col: [0.06, 0.04, 0.09] }, bloom: [0.14, 0.4, 0.9], grain: 0, noCa: true },
  comic: { grade: 'comic', line: { w: 1.7, k: 1, col: [0.035, 0.025, 0.08], fade: [40, 115] }, halftone: true, poster: 7, bloom: [0.08, 0.3, 0.95], needs: true, grain: 0, noCa: true },
  lowpoly: { grade: 'pastell', bloom: [0.12, 0.5, 0.92], grain: 0, ao: 0.4, noCa: true },
  miniatur: { grade: 'spielzeug', tilt: true, bloom: [0.16, 0.5, 1.1], needs: true, grain: 0, ao: 0.7, noCa: true },
  retro: { grade: 'retro', retro: true, bloom: [0.08, 0.2, 0.95], needs: true, grain: 0, noCa: true },
  gemalt: { grade: 'oelbild', paint: true, bloom: [0.16, 0.6, 2.4], needs: true, grain: 0 },
  aquarell: { grade: 'aquarell', line: { w: 1.6, k: 0.65, soft: true }, paper: true, poster: 9, bloom: [0.06, 0.4, 0.95], needs: true, grain: 0, noCa: true },
  noir: { grade: 'noir', bloom: [0.2, 0.5, 2.4], grain: 2, noCa: true, noEye: true, rain: 0.6 },
  neon: { grade: 'neon', line: { w: 1.4, k: 0.8, glow: true }, bloom: [0.4, 0.5, 1.0], needs: true },
  regen: { grade: 'regen', line: { w: 1.0, k: 0.22, glow: true, cap: true }, rain: true, bloom: [0.45, 0.55, 0.85], needs: true },
  goldstunde: { grade: 'gold', bloom: [0.32, 0.6, 1.7] },
  endzeit: { grade: 'staub', bloom: [0.24, 0.6, 1.6], grain: 1.4 },
  frost: { grade: 'frost', bloom: [0.24, 0.55, 1.5] },
  nebel: { grade: 'grauen', bloom: [0.2, 0.55, 1.6], grain: 1.6, noEye: true },
}
const ZEILEN = { fein: 380, normal: 250, grob: 185 } // Retro: Zielzahl der Bildzeilen je Pixelgröße
const lookOf = style => STYLE_LOOK[styleId(style)] || STYLE_LOOK[styleBase(style)]
// Korn-Anteil des Stils (0 = kein Korn); Farbsäume: Stile mit noCa nur, wenn Joni sie selbst einstellt (nicht aus dem Profil)
const grainK = style => lookOf(style).grain ?? (styleBase(style) === 'realistic' ? 1 : 0.4)
const caOn = style => PREFS.ca > 0 && (!lookOf(style).noCa || !!PREFS.ownKeys?.includes('ca'))

export function createPost(renderer, scene, camera) {
  const v3 = () => uniform(new THREE.Vector3())
  const u = {
    exposure: uniform(1), bloomTh: uniform(1), sat: uniform(1), con: uniform(1), tint: uniform(new THREE.Vector3(1, 1, 1)),
    lo: v3(), hi: v3(), lift: uniform(0), vig: uniform(0.2), grain: uniform(0.01),
    focus: uniform(12), blur: uniform(0), blurRange: uniform(3), motion: uniform(0), motionAmt: uniform(1),
    aoK: uniform(0.9), ssrAmt: uniform(1), giAmt: uniform(1), raysAmt: uniform(1), sunCol: uniform(new THREE.Color(1, 0.95, 0.85)),
    flareAmt: uniform(0.6), sunUV: uniform(new THREE.Vector2(0.5, 0.5)), raysVis: uniform(1), tiltFocus: uniform(9), ca: uniform(0), rcas: uniform(1.6), lineW: uniform(1), lineK: uniform(1), lineCol: uniform(new THREE.Vector3()),
    pix: uniform(5), dot: uniform(6), brush: uniform(2), res: uniform(new THREE.Vector2(1, 1)), ires: uniform(new THREE.Vector2(1, 1)),
  }
  let pipeline = null, key = '', info = { tier: 'low', effects: [] }, owned = [], live = {}
  const gpu = !!renderer.backend?.isWebGPUBackend
  // Durchsichtige Teile (Staub, Funken, Rauch) schreiben Null mit Material-Mischung → Normalen/Tempo darunter bleiben,
  // sonst rechnet die AO auf dem Sprite-Viereck (dunkle Kästen). Entschieden beim Bauen je Material, ohne Durchlaufen der Szene.
  const behindFx = (node, n = 3) => Fn((_, builder) => builder.material?.transparent ? vec4(0, 0, 0, 0) : n === 2 ? vec4(node, 0, 1) : vec4(node, 1))()
  // Metall/Rauheit nur von PBR-Materialien (andere haben keine), sonst „rau, nicht metallisch“
  const pbrOnly = (node, fallback) => Fn((_, b) => b.material?.transparent ? vec4(0, 0, 0, 0) : b.material?.isMeshStandardMaterial ? vec4(node, 1) : vec4(fallback, 1))()
  const freeOwned = () => { for (const n of owned) { try { n.dispose?.() } catch { } try { n.renderTarget?.dispose?.() } catch { } } owned = [] }
  // Knoten mit eigenen Render-Zielen merken (auch das RTT davor), damit sie beim Umbau freigegeben werden
  const own = (n) => { owned.push(n); if (n?.textureNode?.isRTTNode) owned.push(n.textureNode); return n }
  const photo = { on: false, grade: null, exposure: 1, focus: 12, blur: 0 }
  // Auto-Belichtung: Szene in ein 32×18-Bild (8 bit, log-Helligkeit) rechnen und das asynchron zurücklesen
  const eye = { on: false, k: 1, want: 1, busy: false, t: 0, rt: new THREE.RenderTarget(32, 18, { depthBuffer: false }), quad: new THREE.QuadMesh(), mat: new THREE.NodeMaterial() }
  eye.mat.toneMapped = false; eye.quad.material = eye.mat

  const graded = Fn(([c]) => {
    const col = c.rgb.toVar()
    const l = luminance(col)
    col.assign(mix(vec3(l), col, u.sat))
    col.assign(col.sub(0.46).mul(u.con).add(0.46))
    col.addAssign(mix(u.lo, u.hi, smoothstep(0.15, 0.85, l)))
    col.mulAssign(u.tint)
    col.assign(col.mul(float(1).sub(u.lift)).add(u.lift))
    return vec4(clamp(col, 0, 1), 1)
  })
  // Vignette + Korn zuletzt, in voller Auflösung (auch nach dem Hochskalieren)
  const finish = Fn(([c]) => {
    const col = c.rgb.toVar()
    const d = uv().sub(0.5).mul(vec2(1.25, 1)).length()
    col.mulAssign(float(1).sub(smoothstep(0.3, 0.95, d).mul(u.vig)))
    // Korn: Interleaved-Gradient-Noise (keine Streifen wie bei hash(uv)), wechselt jedes Bild
    const px = screenCoordinate.xy.add(fract(time.mul(7.13)).mul(97))
    col.addAssign(fract(float(52.9829189).mul(fract(dot(px, vec2(0.06711056, 0.00583715))))).sub(0.5).mul(u.grain))
    return vec4(clamp(col, 0, 1), 1)
  })
  // Helligkeit stufen (Farbton bleibt): Comic/Aquarell. Unterste Stufe nicht 0: Schatten bleiben farbig, nur Linien sind schwarz
  const poster = (col, n) => { const l = luminance(col).max(0.002); const q = floor(l.mul(n).add(0.5)).max(1).div(n); return col.mul(mix(float(1), q.div(l), 0.85)) }
  // Kanten aus Tiefe + Normalen (Tusche-Linien): 0…1, verblasst in der Ferne
  // dimNear: ganz nah (Waffe vor der Kamera) nur ein Viertel so stark – Kimme und Korn gehen sonst im Leuchten unter
  const edges = (depthT, normalT, fade = [70, 160], dimNear = false) => Fn(() => {
    const near = reference('near', 'float', camera), far = reference('far', 'float', camera)
    const o = vec2(u.lineW, u.lineW).div(u.ires), p = uv()
    const zAt = q => perspectiveDepthToViewZ(depthT.sample(q).r, near, far).negate()
    const q1 = p.add(vec2(o.x, 0)), q2 = p.sub(vec2(o.x, 0)), q3 = p.add(vec2(0, o.y)), q4 = p.sub(vec2(0, o.y))
    const zc = zAt(p)
    const lap = abs(zAt(q1).add(zAt(q2)).add(zAt(q3)).add(zAt(q4)).sub(zc.mul(4))).div(zc.max(0.2))
    let e = smoothstep(0.12, 0.4, lap)
    if (normalT) {
      const nc = normalT.sample(p).rgb, ok = smoothstep(0.3, 0.6, length(nc))
      const nd = q => { const n = normalT.sample(q).rgb; return float(1).sub(dot(nc, n)).mul(smoothstep(0.3, 0.6, length(n))) }
      e = max(e, smoothstep(0.3, 0.7, max(max(nd(q1), nd(q2)), max(nd(q3), nd(q4)))).mul(ok))
    }
    const out = e.mul(float(1).sub(smoothstep(fade[0], fade[1], zc)))
    return dimNear ? out.mul(mix(float(0.22), float(1), smoothstep(0.7, 1.5, zc))) : out
  })()
  // Rauschen in „virtuellen Pixeln“ (1080 Zeilen), damit Papier/Wackeln bei jeder Auflösung gleich aussehen
  const vpx = () => uv().mul(vec2(u.res.x.div(u.res.y), 1)).mul(1080)
  const findSun = () => scene.children.find(o => o.isDirectionalLight) || null
  // Kuwahara (Ölbild): (2r+1)² Proben, jede zählt in ihre Quadranten; Farbe = Mittel der ruhigsten Quadranten (weich gewichtet)
  const kuwahara = (t, r) => Fn(() => {
    const px = vec2(u.brush, u.brush).div(u.res), p = uv(), sum = [], sq = []
    for (let j = -r; j <= r; j++) for (let i = -r; i <= r; i++) {
      const c = t.sample(p.add(vec2(i, j).mul(px))).rgb.toVar(), c2 = c.mul(c)
      for (const [k, ok] of [[0, i <= 0 && j <= 0], [1, i >= 0 && j <= 0], [2, i <= 0 && j >= 0], [3, i >= 0 && j >= 0]]) {
        if (!ok) continue
        sum[k] = sum[k] ? sum[k].add(c) : c; sq[k] = sq[k] ? sq[k].add(c2) : c2
      }
    }
    const n = (r + 1) * (r + 1)
    let acc = null, wsum = null
    for (let k = 0; k < 4; k++) {
      const m = sum[k].div(n).toVar(), v = sq[k].div(n).sub(m.mul(m)), vv = v.x.add(v.y).add(v.z).max(0)
      const w = float(1).div(vv.mul(vv).mul(1e4).add(1e-4))
      acc = acc ? acc.add(m.mul(w)) : m.mul(w); wsum = wsum ? wsum.add(w) : w
    }
    return acc.div(wsum)
  })()

  // Grober Pixel in Bildpunkten: immer ganze Zahl, sonst werden die Pixel ungleich groß
  const pixel = (h = renderer.getDrawingBufferSize(new THREE.Vector2()).y) => Math.max(2, Math.round(h / (ZEILEN[PREFS.pixel] || 250)))

  const HEAVY = ['ao', 'ssr', 'ssgi', 'rays', 'motion', 'flare', 'eye']
  function build(style, tier, internal) {
    const fx = [], L = lookOf(style), base = styleBase(style), R = TIER_RANK[tier] ?? 2, ph = photo.on
    // Niedrig/Mittel: schwere Effekte nur, wenn Joni sie selbst anschaltet – ein Profil (Spiel-Art) allein erzwingt sie dort nicht
    // Retro ebenso auf jeder Stufe: AO-Rauschen, Bewegungs- und Tiefenunschärfe flimmern in groben Pixeln
    const P = (R >= 2 && !L.retro) || !PREFS.ownKeys ? PREFS : { ...PREFS }
    if (P !== PREFS) {
      const mine = k => PREFS.ownKeys.includes(k)
      for (const k of HEAVY) if (P[k] === 'on' && !mine(k)) P[k] = 'auto'
      if (P.dof !== 'off' && P.dof !== 'auto' && !mine('dof')) P.dof = 'auto'
      if ((P.aa === 'taa' || P.aa === 'ssaa') && !mine('aa')) P.aa = 'auto'
    }
    live = {}
    // Einzelne Effekte (Werkstatt → Ansicht): 'auto' = wie die Stufe, sonst an/aus erzwungen
    const styleFx = pick(P.styleFx, R >= 1 || !!L.needs)
    const line = styleFx && L.line
    const useGI = pick(P.ssgi, R >= 4 && base === 'realistic' && gpu) && P.giAmt > 0
    const useAO = !useGI && pick(P.ao, (R >= 2 || ph) && !L.retro) && P.aoAmt > 0
    const useSSR = pick(P.ssr, R >= 3 && base === 'realistic' && gpu) && P.ssrAmt > 0
    const sun = findSun(), csm = !!sun?.shadow?.shadowNode?.isCSM
    const wantRays = pick(P.rays, R >= 3 && base === 'realistic' && gpu) && P.raysAmt > 0
    const useRays = wantRays && sun?.castShadow && renderer.shadowMap.enabled && renderer.shadowMap.type !== THREE.VSMShadowMap && !csm && !!sun.shadow.map // Strahlen lesen die Tiefen-Schattenkarte (nicht bei VSM/CSM)
    const useMotion = !ph && pick(P.motion, R === 3 && !L.retro) && P.motionAmt > 0 // Kino: aus (Standbilder), außer Profil/Joni schalten an
    const useBloom = pick(P.bloom, R >= 1) && P.bloomAmt > 0
    let aa = P.aa === 'auto' ? (R >= 4 ? 'taa' : R >= 3 || ph ? 'smaa' : 'fxaa') : P.aa
    const retro = styleFx && L.retro, ps1 = retro && scene.userData.ps1
    // PS1-Shooter: wirklich klein rechnen (2 × 2 Proben je grobem Pixel) – ruhige Kanten und viel weniger Arbeit bei 1440p/4K
    if (ps1 && internal === 1 && !ph) internal = Math.min(1, 2 / pixel())
    if (retro) aa = 'off' // Pixel-Look: harte Kanten gewollt
    // Hochskalierer: „Auto“ = TAAU mit TAA, sonst FSR 1. Eine feste Wahl gilt: FSR/Einfach + TAA → SMAA (TAA bräuchte volle Auflösung)
    let up = internal < 1 ? (P.upscaler === 'auto' ? (aa === 'taa' ? 'taau' : 'fsr') : P.upscaler) : 'none'
    if (up !== 'none' && retro) up = 'bilinear' // FSR/TAAU würden die harten Pixel verschmieren und umranden
    if (up === 'taau') aa = 'taa'
    else if (aa === 'taa' && internal < 1) aa = 'smaa'
    if (ph && aa === 'taa') { aa = 'smaa'; if (up === 'taau') up = 'fsr' } // Fotomodus: Standbild, kein Zittern
    // FSR 1 will ein schon geglättetes Bild in Render-Auflösung: SMAA rechnet immer in voller Größe → dort FXAA in kleiner Auflösung
    if (up === 'fsr' && aa === 'smaa') aa = 'fxaa'
    const dofMode = ph ? 'photo' : P.dof === 'auto' ? (R >= 4 && !L.retro ? 'dezent' : 'off') : P.dof
    const useFlare = useBloom && pick(P.flare, R >= 4 && base === 'realistic')
    eye.on = !ph && pick(P.eye, R >= 4 && base === 'realistic' && !L.noEye)
    freeOwned()
    const sp = own(pass(scene, camera, { samples: 0 }))
    if (internal !== 1) sp.setResolutionScale(internal)
    const targets = { output }
    if (useAO || useSSR || useGI || line) targets.normal = behindFx(normalView)
    if (useMotion || aa === 'taa') targets.velocity = behindFx(velocity, 2)
    if (useSSR) targets.metalrough = pbrOnly(vec3(metalness, roughness, 0), vec3(0, 1, 0))
    if (useGI) targets.diffuse = behindFx(diffuseColor.rgb)
    if (Object.keys(targets).length > 1) {
      const m = mrt(targets), keep = new THREE.BlendMode(THREE.MaterialBlending)
      for (const k of Object.keys(targets)) if (k !== 'output') m.setBlendMode(k, keep)
      sp.setMRT(m)
    }
    const color = sp.getTextureNode('output'), depth = sp.getTextureNode('depth')
    const normalT = targets.normal ? sp.getTextureNode('normal') : null
    if (eye.on) { eye.mat.fragmentNode = vec4(log2(luminance(color.sample(uv()).rgb).max(1 / 4096)).div(16).add(0.75), 0, 0, 1); eye.mat.needsUpdate = true }
    let hdr = color
    if (useGI) {
      // SSGINode (r187) hat zwei Ausgänge: getAONode() = Verdeckung (r), getGINode() = abgeprallte Farbe (rgb).
      // Zeitliche Filterung nur mit TAA (sonst rauscht es) – ohne TAA weich gezeichnet.
      const gi = own(ssgi(color, depth, normalT, camera))
      gi.resolutionScale = 0.5; gi.sliceCount.value = 2; gi.stepCount.value = 8; gi.radius.value = 8; gi.giIntensity.value = 2.5
      gi.useTemporalFiltering = aa === 'taa'
      const diff = sp.getTextureNode('diffuse'), aoT = gi.getAONode()
      const giT = aa === 'taa' ? gi.getGINode() : own(gaussianBlur(gi.getGINode(), 1, 2, { resolutionScale: 0.5 })).rgb
      // Farbbluten statt Schleier: abgeprallte Licht färbt nur, was im Schatten/in Ecken liegt (sonnige Flächen bleiben, wie sie sind)
      const shade = float(1).sub(smoothstep(0.08, 0.9, luminance(color.rgb)))
      const lit = color.rgb.mul(mix(float(1), aoT.r, u.aoK).max(0))
      hdr = vec4(lit.add(diff.rgb.mul(giT.rgb).mul(u.giAmt).mul(shade).mul(0.5)), 1)
      fx.push('Indirektes Licht', 'AO')
    } else if (useAO) {
      const a = own(ao(depth, normalT, camera))
      a.resolutionScale = (R >= 3 ? 1 : 0.5) * Math.min(1, internal * 1.5)
      a.radius.value = base === 'realistic' ? 0.6 : 0.45
      a.distanceExponent.value = 1.4; a.thickness.value = 1.2; a.samples.value = R >= 3 ? 16 : 10
      hdr = hdr.mul(vec4(vec3(mix(float(1), a.getTextureNode().r, u.aoK).max(0)), 1))
      fx.push('AO')
    }
    if (useSSR) {
      const mr = sp.getTextureNode('metalrough')
      const r = own(ssr(color, depth, normalT, { metalnessNode: mr.r, roughnessNode: mr.g, camera, reflectNonMetals: true }))
      r.resolutionScale = R >= 4 ? 1 : 0.5; r.maxDistance.value = 40; r.thickness.value = 0.35; r.quality.value = R >= 4 ? 0.75 : 0.5
      // Spiegelung ist schon mit Fresnel/Metall gewichtet (Nicht-Metalle spiegeln nur wenig) → dazuzählen, nicht überblenden
      hdr = vec4(hdr.rgb.add(r.rgb.mul(r.a).mul(u.ssrAmt)), 1)
      fx.push('Spiegelungen')
    }
    if (useRays) {
      const g = own(godrays(depth, camera, sun))
      g.resolutionScale = 0.5; g.raymarchSteps.value = R >= 4 ? 60 : 36; g.density.value = 0.3; g.maxDensity.value = 0.14; g.distanceAttenuation.value = 2
      const gt = g.getTextureNode()
      // Strahlen nur, wenn man zur Sonne schaut (raysVis je Bild), am stärksten um die Sonne im Bild; dazuzählen statt überblenden
      const near = smoothstep(0.9, 0.05, length(uv().sub(u.sunUV).mul(vec2(u.res.x.div(u.res.y), 1)))).mul(0.75).add(0.25)
      hdr = vec4(hdr.rgb.add(u.sunCol.mul(clamp(gt.r.mul(u.raysAmt).mul(u.raysVis).mul(near), 0, 0.6)).mul(0.6)), 1)
      fx.push('Lichtstrahlen')
    } else if (wantRays) live.raysPending = true
    if (line) {
      // Neon: Leuchtkanten verblassen schon ab ~25 m, sonst verschmelzen ferne Fassaden zu weißem Glühen
      const e0 = edges(depth, normalT, L.line.glow ? (L.line.cap ? [12, 45] : [22, 75]) : L.line.fade, !!L.line.glow), e = (L.line.cap ? clamp(e0, 0, 1) : e0).mul(u.lineK) // cap: Regen nur dezente Neon-Säume
      if (L.line.glow) {
        const neon = mix(vec3(0.05, 0.85, 1.0), vec3(1.0, 0.15, 0.8), smoothstep(0.25, 0.75, uv().y))
        hdr = vec4(hdr.rgb.add(neon.mul(e).mul(2.2)), 1)
      } else if (L.line.soft) hdr = vec4(mix(hdr.rgb, hdr.rgb.mul(0.42), e), 1)
      else hdr = vec4(mix(hdr.rgb, u.lineCol, clamp(e, 0, 1)), 1)
      fx.push(L.line.glow ? 'Neon-Kanten' : 'Tusche-Kanten')
    }
    if (aa === 'taa') {
      const vel = sp.getTextureNode('velocity')
      const src = hdr === color ? color : own(rtt(hdr, null, null, { resolutionScale: internal }))
      const t = own(up === 'taau' ? taau(src, depth, vel, camera) : traa(src, depth, vel, camera))
      hdr = t.getTextureNode(); fx.push(up === 'taau' ? 'TAAU' : 'TAA')
    }
    const pre = hdr // scharf, für Glühen
    if (dofMode !== 'off') {
      hdr = own(dof(hdr, sp.getViewZNode(), u.focus, u.blurRange, u.blur)); fx.push('Tiefenunschärfe')
    }
    if (useMotion) {
      hdr = motionBlur(own(convertToTexture(hdr)), sp.getTextureNode('velocity').mul(u.motion).mul(u.motionAmt), 12); fx.push('Bewegungsunschärfe')
    }
    if (useBloom) {
      const [s, r, th] = L.bloom
      // Nur der Teil über der Schwelle glüht (weiches Knie) – helle Himmel/Nebel werden sonst als Ganzes zum milchigen Schleier
      const lp = luminance(pre.rgb).max(1e-4), hi = vec4(pre.rgb.mul(lp.sub(u.bloomTh).max(0).div(lp)), 1)
      const b = own(bloom(hi, s * 1.6, r, 0)); live.bloom = { b, s: s * 1.6, th }
      hdr = hdr.add(b); fx.push('Glühen')
      if (useFlare) {
        const fl = own(lensflare(b.getTextureNode(), { ghostTint: vec3(1, 0.9, 0.8), threshold: float(0.25), ghostSamples: float(5), ghostSpacing: float(0.28), ghostAttenuationFactor: float(22), downSampleRatio: 4 }))
        const fb = own(gaussianBlur(fl.getTextureNode(), 1, 4, { resolutionScale: 0.5 }))
        hdr = hdr.add(fb.mul(u.flareAmt)); fx.push('Linsenreflexe (bei Licht im Bild)')
      }
    }
    if (eye.on) fx.push('Auto-Belichtung')
    hdr = vec4(hdr.rgb.mul(u.exposure), 1)
    const TM = { agx: THREE.AgXToneMapping, aces: THREE.ACESFilmicToneMapping, neutral: THREE.NeutralToneMapping, reinhard: THREE.ReinhardToneMapping, cineon: THREE.CineonToneMapping, linear: THREE.LinearToneMapping }
    // Bei FSR 1 laufen Stil-Pässe + Kantenglättung in Render-Auflösung (FSR bekommt ein sauberes, nicht vorab vergrößertes Bild)
    const lowRes = up === 'fsr' || ps1 ? internal : 1
    const tex = n => own(rtt(n, null, null, { resolutionScale: lowRes }))
    let out = renderOutput(hdr, TM[P.tonemap] ?? null, null)
    out = graded(out); fx.push('Farblook')
    // Stil-Look in Bildschirmfarben
    // Comic: hellstes Band gedeckelt (Himmel brennt nicht weiß aus), Rasterpunkte nur in Mitteltönen bis Schatten
    if (styleFx && L.halftone) out = vec4(out.rgb.min(0.92), 1)
    if (styleFx && L.poster && !L.paper) out = vec4(poster(out.rgb, L.poster), 1)
    if (styleFx && L.halftone) out = vec4(out.rgb.min(0.92), 1)
    if (styleFx && L.halftone) {
      const c = out.rgb, l = luminance(c)
      const f = fract(rotate(screenCoordinate.xy, 0.785).div(u.dot)).sub(0.5)
      const rad = sqrt(clamp(float(0.5).sub(l), 0, 1)).mul(0.62) // nur im Schatten, Licht-Flächen bleiben sauber
      const band = smoothstep(0.06, 0.16, l) // tiefe Schatten sind schon Tusche – dort keine Punkte obendrauf
      const dotM = float(1).sub(smoothstep(rad.sub(0.06), rad.add(0.06), length(f))).mul(band)
      out = vec4(c.mul(mix(vec3(1), vec3(0.6, 0.54, 0.78), dotM)), 1); fx.push('Raster') // Punkte in Blau-Violett statt Grau: Schatten bleiben farbig
    }
    if (styleFx && L.paper) {
      const t = tex(out), q = vpx()
      // Aquarell: Farbe läuft aus (zwei versetzte Proben gemischt), Pigment sammelt sich an Farbkanten (dunkler Rand), deutliches Papierkorn
      const k = u.res.y.div(1080)
      const wob = vec2(mx_noise_float(vec3(q.mul(0.011), 1.7)), mx_noise_float(vec3(q.mul(0.011), 5.3))).mul(4.5).mul(k.max(0.5)).div(u.res)
      const bleed = vec2(mx_noise_float(vec3(q.mul(0.004), 3.3)), mx_noise_float(vec3(q.mul(0.004), 8.1))).mul(9).mul(k.max(0.5)).div(u.res)
      const a0 = t.sample(uv().add(wob)).rgb, a1 = t.sample(uv().add(wob).add(bleed)).rgb
      let c = poster(mix(a0, a1, 0.35), L.poster)
      const edge = clamp(length(a0.sub(a1)).mul(2.2), 0, 1) // Farbgrenze → Pigmentrand
      c = c.mul(float(1).sub(edge.mul(0.28)))
      const paper = mx_noise_float(vec3(q.mul(0.33), 7.1)).mul(0.5).add(mx_noise_float(vec3(q.mul(0.06), 9.3)).mul(0.5))
      c = c.mul(float(0.95).add(paper.mul(0.08))) // Papierkorn sichtbar, ohne das Bild grau zu machen
      out = vec4(mix(c, vec3(0.97, 0.95, 0.9), 0.1), 1); fx.push('Papier')
    }
    if (styleFx && L.paint) {
      // Ölgemälde: Kuwahara-Filter (4 Quadranten, gewichtet nach Ruhe) → Pinsel-Flecken mit klaren Kanten, dann Leinwand
      const t = tex(out)
      out = vec4(kuwahara(t, R >= 3 ? 4 : R >= 2 ? 3 : 2), 1)
      // Pinselstriche: gestrecktes Rauschen (schräg, ~1 % Bildhöhe) hellt/dunkelt in Strichen, dazu Leinwand-Gewebe
      const q = vpx(), weave = sin(q.x.mul(1.9)).mul(sin(q.y.mul(1.9))).mul(0.5).add(0.5)
      const sq = rotate(q, 0.6).mul(vec2(0.012, 0.09))
      const stroke = mx_noise_float(vec3(sq, 2.7)).mul(0.5).add(0.5)
      const grainP = mx_noise_float(vec3(q.mul(0.09), 3.1)).mul(0.5).add(0.5)
      out = vec4(out.rgb.mul(float(0.9).add(stroke.mul(0.1)).add(weave.mul(0.035)).add(grainP.mul(0.025))), 1); fx.push('Ölbild')
    }
    if (styleFx && L.retro) {
      // PS1/N64: grobe Pixel (≈ 240 Zeilen), 4×4-Bayer-Dithering, 16 Farbstufen je Kanal
      // Jeder grobe Pixel = Mittel aus 4 weichen Proben seiner Fläche: dünne Kanten und ferne Details blitzen beim Bewegen nicht auf
      const t = tex(out), stufen = ps1 ? 31 : 15 // PS1: 15 Bit Farbe = 32 Stufen je Kanal, Gegner und Boden bleiben unterscheidbar
      const cell = floor(uv().mul(u.res).div(u.pix))
      const tap = (x, y) => t.sample(cell.add(vec2(x, y)).mul(u.pix).div(u.res)).rgb
      const avg = tap(0.25, 0.25).add(tap(0.75, 0.25)).add(tap(0.25, 0.75)).add(tap(0.75, 0.75)).mul(0.25)
      const b2 = (i, j) => mod(i.mul(2).add(j.mul(3)), 4)
      const bay = b2(mod(cell.x, 2), mod(cell.y, 2)).mul(4).add(b2(mod(floor(cell.x.div(2)), 2), mod(floor(cell.y.div(2)), 2))).add(0.5).div(16).sub(0.5)
      out = vec4(clamp(floor(avg.mul(stufen).add(bay).add(0.5)).div(stufen), 0, 1), 1); fx.push('Retro-Pixel')
    }
    if (styleFx && L.rain) {
      // Regen: zwei Schichten schräger Streifen (Welt läuft nicht mit, wie Regen vor der Linse), dazu leichter Nebelschleier unten
      const q = vpx()
      const layer = (sc, sp, sd) => {
        const r = rotate(q, 0.18).mul(vec2(sc, sc * 0.045)).add(vec2(sd, time.mul(sp)))
        const cell = floor(r), f = fract(r)
        const h = fract(sin(dot(cell, vec2(12.9898, 78.233))).mul(43758.5453))
        return smoothstep(0.08, 0, abs(f.x.sub(0.5))).mul(smoothstep(0.0, 0.3, f.y).mul(smoothstep(1, 0.6, f.y))).mul(step(0.86, h))
      }
      const streak = layer(0.09, 2.6, 3.1).mul(0.5).add(layer(0.05, 1.7, 7.7).mul(0.3))
      out = vec4(out.rgb.add((L.rain === true ? vec3(0.6, 0.7, 0.85) : vec3(0.75)).mul(streak).mul(0.22 * (L.rain === true ? 1 : L.rain))), 1); fx.push('Regen')
    }
    if (styleFx && L.tilt) {
      // Tilt-Shift: scharfer Streifen in der Mitte, oben/unten stark unscharf (wie ein Makro-Foto einer Modell-Landschaft)
      // Nur was hinter dem Fokus (Spielfigur) liegt, wird unscharf: Spieler, Waffe und Vordergrund bleiben scharf
      const t = tex(out), bl = own(gaussianBlur(t, 1, 4, { resolutionScale: 0.25 }))
      const z = perspectiveDepthToViewZ(depth.sample(uv()).r, reference('near', 'float', camera), reference('far', 'float', camera)).negate()
      const band = smoothstep(0.07, 0.38, abs(uv().y.sub(0.5))).mul(smoothstep(u.tiltFocus.mul(1.15), u.tiltFocus.mul(2.6), z))
      out = vec4(mix(t.rgb, bl.rgb, band), 1); fx.push('Miniatur')
    }
    if (aa === 'smaa' || aa === 'fxaa') { out = own(aa === 'smaa' ? smaa(out) : fxaa(lowRes < 1 ? tex(out) : out)); fx.push(aa.toUpperCase()) }
    if (aa === 'ssaa') fx.push('SSAA')
    if (up === 'fsr') { out = own(fsr1(tex(out), u.rcas)); fx.push('FSR 1') }
    else if (up === 'bilinear') fx.push('Hochskaliert')
    else if (!retro && (P.sharp > 0 || aa === 'taa')) { out = own(sharpen(out, u.rcas)); fx.push('Schärfe') }
    // Farbsäume (Linsen-Effekt) nach dem Hochskalieren; Stile mit klaren Flächen (Toon, Noir, Low-Poly …) ohne – außer Joni stellt sie selbst ein
    if (caOn(style)) { out = own(chromaticAberration(out, u.ca, vec2(0.5, 0.5), 1.1)); fx.push('Farbsäume') }
    out = finish(out)
    if ((photo.on || pick(P.grain, R >= 2)) && grainK(style) * P.grainAmt > 0) fx.push('Filmkorn')
    if (!pipeline) pipeline = new THREE.RenderPipeline(renderer)
    pipeline.outputColorTransform = false
    pipeline.outputNode = out
    pipeline.needsUpdate = true
    live.aa = aa; live.up = up; live.dof = dofMode; live.line = line
    return fx
  }

  function applyGrade(style, tier) {
    const P = PREFS, L = lookOf(style), R = TIER_RANK[tier] ?? 2
    const gk = photo.on && photo.grade ? photo.grade : P.look !== 'auto' && GRADES[P.look] ? P.look : L.retro && scene.userData.ps1 ? 'ps1' : L.grade
    const g = GRADES[gk] || GRADES.natuerlich
    const light = R === 1 && !photo.on && P.look === 'auto' // Mittel: nur dezenter Look, keine Vignette/Korn
    const film = photo.on || pick(P.grain, R >= 2) // Filmkorn + Vignette
    const t = +P.temp || 0, ti = +P.tint || 0
    const bild = scene.userData.bild // world.light.kontrast / saettigung: Entwicklung je Strecke, nur Realistisch (applyStyle)
    u.sat.value = (light ? 1 + (g.sat - 1) * 0.5 : g.sat) * P.saturation * (bild?.saettigung ?? 1)
    u.con.value = (light ? 1 + (g.con - 1) * 0.5 : g.con) * P.contrast * (bild?.kontrast ?? 1)
    u.tint.value.set(g.tint[0] * (1 + 0.12 * t) * (1 + 0.05 * ti), g.tint[1] * (1 + 0.02 * t) * (1 - 0.09 * ti), g.tint[2] * (1 - 0.12 * t) * (1 + 0.05 * ti))
    u.lo.value.set(...g.lo); u.hi.value.set(...g.hi); u.lift.value = g.lift || 0
    u.vig.value = (film ? g.vig : 0) * P.vigAmt
    u.grain.value = !film ? 0 : g.grain * grainK(style) * P.grainAmt
    u.exposure.value = g.exp * (photo.on ? photo.exposure : 1) * 2 ** (+P.ev || 0) * (eye.on ? eye.k : 1)
    u.aoK.value = (L.ao ?? (styleBase(style) === 'realistic' ? 0.9 : 0.6)) * P.aoAmt
    u.ssrAmt.value = P.ssrAmt; u.giAmt.value = P.giAmt; u.raysAmt.value = P.raysAmt; u.motionAmt.value = P.motionAmt
    u.ca.value = caOn(style) ? P.ca * 1.6 : 0
    u.rcas.value = 2 * (1 - Math.min(1, Math.max(P.sharp, live.up === 'fsr' ? 0.25 : live.aa === 'taa' ? 0.2 : 0)))
    if (live.bloom) { live.bloom.b.strength.value = live.bloom.s * P.bloomAmt; u.bloomTh.value = live.bloom.th * P.bloomThr }
    if (L.line) { u.lineCol.value.set(...(L.line.col || Z)); u.lineK.value = L.line.k }
    if (photo.on) { u.focus.value = photo.focus; u.blur.value = photo.blur }
    else if (live.dof === 'dezent' || live.dof === 'kino') { u.blur.value = live.dof === 'kino' ? 2.2 : 0.9; u.blurRange.value = Math.max(2, u.focus.value * (live.dof === 'kino' ? 0.45 : 0.9)) }
  }
  const sunCol = new THREE.Color(), sunDir = new THREE.Vector3(), camDir = new THREE.Vector3(), sunP = new THREE.Vector3()
  function perFrame() {
    const s = renderer.getDrawingBufferSize(new THREE.Vector2())
    u.res.value.copy(s); u.ires.value.copy(s).multiplyScalar(eye.internal || 1)
    u.lineW.value = Math.max(1, s.y / 1080) * (lookOf(eye.style)?.line?.w || 1)
    u.pix.value = pixel(s.y); u.dot.value = Math.max(4, s.y / 150); u.brush.value = Math.max(1.25, s.y / 340)
    setRetroAspect(s.x / Math.max(1, s.y), PREFS.wackeln ?? 1, !!scene.userData.ps1)
    const sun = findSun()
    if (sun) {
      sunCol.copy(sun.color).multiplyScalar(Math.min(3, sun.intensity * 0.45)); u.sunCol.value.copy(sunCol)
      // Wo steht die Sonne im Bild? Lichtstrahlen nur, wenn man in ihre Richtung schaut
      sunDir.copy(sun.position).sub(sun.target.position).normalize(); camera.getWorldDirection(camDir)
      const facing = camDir.dot(sunDir)
      sunP.copy(camera.position).addScaledVector(sunDir, 100).project(camera)
      if (facing > 0) u.sunUV.value.set(sunP.x * 0.5 + 0.5, sunP.y * 0.5 + 0.5); else u.sunUV.value.set(9, 9)
      u.raysVis.value = Math.max(0, Math.min(1, (facing + 0.05) / 0.55))
    }
    u.tiltFocus.value = Math.max(3, u.focus.value)
    const csm = sun?.shadow?.shadowNode
    if (csm?.isCSM && csm.camera) { try { csm.updateFrustums() } catch { } }
  }
  // Auto-Belichtung (Augen-Anpassung): alle 0,25 s kleine Stichprobe aus der Bildmitte zurücklesen (asynchron),
  // mittlere Helligkeit → Belichtung sanft nachziehen (hell = weniger, dunkel = mehr, begrenzt 0,5–2×)
  function adaptEye(dt) {
    if (!eye.on) { eye.k = 1; return }
    eye.k += (eye.want - eye.k) * Math.min(1, dt * 1.5)
    const now = performance.now()
    if (eye.busy || now < eye.t || !renderer.readRenderTargetPixelsAsync) return
    eye.busy = true; eye.t = now + 250
    const prev = renderer.getRenderTarget(); renderer.setRenderTarget(eye.rt); eye.quad.render(renderer); renderer.setRenderTarget(prev)
    renderer.readRenderTargetPixelsAsync(eye.rt, 0, 0, 32, 18, 0).then(d => {
      // Mitte zählt doppelt (wie Mittenbetonung bei Kameras); Wert = log2(Helligkeit)/16 + 0,75
      let s = 0, n = 0
      for (let y = 0; y < 18; y++) for (let x = 0; x < 32; x++) { const w = Math.abs(x - 15.5) < 8 && Math.abs(y - 8.5) < 5 ? 2 : 1; s += ((d[(y * 32 + x) * 4] / 255) - 0.75) * 16 * w; n += w }
      if (n) eye.want = Math.min(1.7, Math.max(0.6, (0.24 / 2 ** (s / n)) ** 0.5))
    }).catch(e => { console.warn('Auto-Belichtung: Zurücklesen geht nicht', e); eye.on = false }).finally(() => { eye.busy = false })
  }

  // Niedrig malt direkt – außer ein Effekt, eine Farb-Änderung oder Hochskalieren ist in der Werkstatt ausdrücklich gewählt
  const forced = (style, internal) => {
    const P = PREFS
    if (P.lowPipe != null) return P.lowPipe || internal < 1 || (P.styleFx !== 'off' && !!lookOf(style).needs)
    return ['ao', 'bloom', 'motion', 'grain', 'ssr', 'ssgi', 'rays', 'flare', 'eye'].some(k => P[k] === 'on') || ['fxaa', 'smaa', 'taa'].includes(P.aa)
      || internal < 1 || (P.styleFx !== 'off' && (lookOf(style).needs || P.styleFx === 'on')) || P.look !== 'auto' || P.tonemap !== 'auto'
      || P.ev !== 0 || P.contrast !== 1 || P.saturation !== 1 || P.temp !== 0 || P.tint !== 0 || P.ca > 0 || P.sharp > 0 || (P.dof !== 'auto' && P.dof !== 'off')
  }
  let lastT = performance.now()
  return {
    u, photo,
    get info() { return info },
    // Jeden Frame: baut die Kette neu, wenn sich Stil/Stufe/Fotomodus/Auswahl geändert hat. internal = Anteil der Auflösung (tiers.renderRes)
    render(style, tier, motion = 0, internal = 1) {
      const now = performance.now(), dt = Math.min(0.1, (now - lastT) / 1000); lastT = now
      eye.internal = internal; eye.style = style
      const sun = findSun()
      // direct gehört in den Schlüssel: eine Farb-Änderung auf Niedrig schaltet die Kette an/aus, ohne dass sich fxKey ändert
      const direct = tier === 'low' && !photo.on && !forced(style, internal)
      const k = `${style}|${tier}|${photo.on}|${fxKey()}|${internal}|${sun?.uuid}|${!!sun?.shadow?.map}|${renderer.shadowMap.enabled}|${direct}|${caOn(style)}|${lookOf(style).retro ? pixel() + '|' + !!scene.userData.ps1 : ''}`
      if (k !== key) {
        key = k
        if (direct) { info = { tier, effects: ['MSAA'] }; freeOwned(); live = {}; eye.on = false; pipeline?.dispose(); pipeline = null }
        else {
          try { info = { tier, effects: build(style, tier, internal), aa: live.aa, upscaler: live.up, internal } }
          catch (e) { console.warn('Nachbearbeitung geht nicht, male direkt', e); info = { tier, effects: ['MSAA'], error: String(e?.message || e) }; freeOwned(); live = {}; pipeline?.dispose(); pipeline = null }
        }
      }
      perFrame()
      applyGrade(style, tier)
      u.motion.value = motion
      if (direct || !pipeline) renderer.render(scene, camera)
      else {
        try { pipeline.render() }
        catch (e) { console.warn('Nachbearbeitung abgestürzt, male direkt', e); info = { tier, effects: ['MSAA'], error: String(e?.message || e) }; freeOwned(); pipeline?.dispose(); pipeline = null; renderer.render(scene, camera) }
      }
      // Erst nach dem Malen: die Szene ist dann schon (mit TAA-Versatz) gerechnet, die Stichprobe liest nur das fertige Bild
      adaptEye(dt)
    },
    get eye() { return eye.on ? eye.k : null },
    invalidate() { key = '' },
    dispose() { freeOwned(); pipeline?.dispose(); pipeline = null; key = '' },
  }
}
