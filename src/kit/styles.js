// Art-Styles: ein Stil = Licht + Material-Regel + Himmel + Nebel (+ eigener Bild-Look in post.js). Wechsel per Zeile, Spiel bleibt gleich.
// Jeder Stil hat eine Basis (toon | lowpoly | realistic): sie bestimmt die Material-Art (Material-Feinheiten je Stil in makeMaterial). Kits fragen styleBase(style),
// Bild-Listen wie styles: ['realistic'] gelten auch für Stile mit dieser Basis (styleIn).
import * as THREE from 'three/webgpu'
import { fog as fogNode, rangeFogFactor, densityFogFactor, exponentialHeightFogFactor, uniform, max, min, float, pow, saturate, dot, normalView, positionViewDirection, vec2, vec3, vec4, Fn, cameraProjectionMatrix, cameraViewMatrix, positionWorld, positionView, fwidth, abs, fract, smoothstep, mix, texture, uv, materialColor, materialEmissive, materialRoughness, normalWorld, mx_noise_float, step, positionLocal, positionGeometry, cameraPosition, attribute, time, sin, log2, normalMap as normalBild } from 'three/tsl'
import { CSMShadowNode } from 'three/addons/csm/CSMShadowNode.js'
import { PREFS, shadowsOn, pick } from './prefs.js'
import { atLeast, tierShadowSize } from './tiers.js'
import { PS1_NEBEL, ps1Art, ps1Flaeche, ps1Himmel, ps1Luft, ps1Zeit } from './ps1.js'

// Rollen-Farben pro Stil. Spiele nennen nur Rollen, nie Materialien.
const PALETTES = {
  toon: { ground: 0xe9c46a, groundLine: 0xd4a94a, wall: 0xe76f51, ramp: 0xf4a261, player: 0x2a9df4, enemy: 0xe63946, boss: 0x7b2cbf, wheel: 0x22223b, glass: 0xa8dadc, barrel: 0xd62828, crate: 0xb5835a, metal: 0x8d99ae, rock: 0x9c8f7a, tree: 0x52b788, trunk: 0x7f5539, sky: 0x8ecae6, fog: 0xbde0fe },
  lowpoly: { ground: 0x9cbf7a, groundLine: 0x8aae6a, wall: 0xe8c9a0, ramp: 0xf0d5a8, player: 0x4d7fb0, enemy: 0xf08a6c, boss: 0x8d7aa8, wheel: 0x3d4656, glass: 0xa9d3e8, barrel: 0xe07a5f, crate: 0xc9a27e, metal: 0xb3b0c4, rock: 0xa9a19a, tree: 0x6fb07a, trunk: 0x8a6a52, sky: 0xd6e6f2, fog: 0xf2e2e8 },
  miniatur: { ground: 0x8fcf6e, groundLine: 0x7cbf5c, wall: 0xffd166, ramp: 0xff9f5a, player: 0x1e7bff, enemy: 0xff3b5c, boss: 0xa64dff, wheel: 0x2b2b38, glass: 0x9fe3ff, barrel: 0xff4b3a, crate: 0xe0a060, metal: 0xc8ccd8, rock: 0xb8aa98, tree: 0x3fbf5f, trunk: 0x9a6340, sky: 0x8fd3ff, fog: 0xdff3ff },
  comic: { ground: 0xf2d16b, groundLine: 0xd9b246, wall: 0xff5a36, ramp: 0xffb300, player: 0x1e88ff, enemy: 0xff2d55, boss: 0x8e24aa, wheel: 0x1a1a1a, glass: 0x9be7ff, barrel: 0xe53935, crate: 0xc98b4a, metal: 0x90a4ae, rock: 0xa1887f, tree: 0x43c943, trunk: 0x8d5524, sky: 0x5ec8ff, fog: 0xf0d8b4 },
  aquarell: { ground: 0xd9c89a, groundLine: 0xc9b585, wall: 0xd98c6f, ramp: 0xe8b88a, player: 0x4f7fb8, enemy: 0xc4584f, boss: 0x7a5a9a, wheel: 0x4a4a55, glass: 0xbcd9e0, barrel: 0xb85a48, crate: 0xc49a72, metal: 0x9aa5b0, rock: 0xa89c8c, tree: 0x7fae6e, trunk: 0x8a6a50, sky: 0xcfe2ec, fog: 0xf2ead8 },
  retro: { ground: 0x6fae4a, groundLine: 0x5a9a3a, wall: 0xc8a070, ramp: 0xe0b070, player: 0x3060e0, enemy: 0xe04040, boss: 0x8040c0, wheel: 0x303030, glass: 0x80c0e0, barrel: 0xd04030, crate: 0xb07840, metal: 0x9098a8, rock: 0x8a8070, tree: 0x40a040, trunk: 0x805030, sky: 0x70b8f0, fog: 0x7a6a9a },
  neon: { ground: 0x120f22, groundLine: 0x2a1f40, wall: 0x221d3a, ramp: 0x2a2048, player: 0x00e5ff, enemy: 0xff2bd6, boss: 0xffb300, wheel: 0x0a0a10, glass: 0x6a5acd, barrel: 0xff3366, crate: 0x2e2548, metal: 0x40406a, rock: 0x231f30, tree: 0x1a5a4c, trunk: 0x2a1d2e, sky: 0x1a0f2e, fog: 0x2a1745 },
  realistic: { ground: 0x4a4a48, groundLine: 0x3a3a38, wall: 0x7d7468, ramp: 0x6b6258, player: 0x1d4e89, enemy: 0x8c1c13, boss: 0x2b2d42, wheel: 0x141414, glass: 0x223344, barrel: 0x8a2a1a, crate: 0x6e5137, metal: 0x777b80, rock: 0x6c665d, tree: 0x2f4f2f, trunk: 0x3b2a1e, sky: 0x9fb4c7, fog: 0xa9b7c2 },
  gemalt: { ground: 0x6a6448, groundLine: 0x585238, wall: 0xa8826a, ramp: 0x9a7a58, player: 0x2a5ea8, enemy: 0xb03a2a, boss: 0x4a3a6a, wheel: 0x24201c, glass: 0x4a6a80, barrel: 0xb0402a, crate: 0x8a6440, metal: 0x8a8a88, rock: 0x8a7e6a, tree: 0x4a6a32, trunk: 0x5a3e28, sky: 0xb8cce0, fog: 0xd8cdb8 },
}
PALETTES.noir = PALETTES.realistic
// Neue Stimmungs-Stile (Basis Realistisch): Rollen-Farben vom Realistisch-Stil, eigener Himmel + Nebel
const R0 = { ground: 0x4a4a48, groundLine: 0x3a3a38, wall: 0x7d7468, ramp: 0x6b6258, player: 0x1d4e89, enemy: 0x8c1c13, boss: 0x2b2d42, wheel: 0x141414, glass: 0x223344, barrel: 0x8a2a1a, crate: 0x6e5137, metal: 0x777b80, rock: 0x6c665d, tree: 0x2f4f2f, trunk: 0x3b2a1e }
PALETTES.goldstunde = { ...R0, ground: 0x5a4a3a, wall: 0x8a7462, tree: 0x3f5a2a, sky: 0xffb070, fog: 0xd8925a }
PALETTES.regen = { ...R0, ground: 0x1c1e24, groundLine: 0x15161a, wall: 0x2a2c34, ramp: 0x24262e, player: 0x00e5ff, enemy: 0xff2bd6, boss: 0xffb300, glass: 0x4a5a8a, metal: 0x50566a, rock: 0x2a2a30, tree: 0x1a3a34, trunk: 0x22201e, sky: 0x121620, fog: 0x2a2f48 }
PALETTES.endzeit = { ...R0, ground: 0x8a6a48, groundLine: 0x7a5a3a, wall: 0x8a7058, ramp: 0x7a6248, rock: 0x8a7258, tree: 0x5a5a30, sky: 0xb08a68, fog: 0xa88a6a }
PALETTES.frost = { ...R0, ground: 0xb8c4d0, groundLine: 0xa8b4c2, wall: 0x7a7c84, rock: 0x7a808a, tree: 0x2a4038, sky: 0xc8d8e8, fog: 0xd0dce8 }
PALETTES.nebel = { ...R0, ground: 0x3a3e38, groundLine: 0x2e322c, wall: 0x5a5a52, tree: 0x22301e, sky: 0x3a4440, fog: 0x56625c }
const ROUGH = { ground: 0.92, wall: 0.85, ramp: 0.8, player: 0.32, enemy: 0.35, boss: 0.3, wheel: 0.9, glass: 0.05, barrel: 0.55, crate: 0.85, metal: 0.35, rock: 0.95, tree: 0.9, trunk: 0.95 }
const METAL = { player: 0.55, enemy: 0.5, boss: 0.6, metal: 0.9, barrel: 0.4, glass: 0.2 }

// Reihenfolge = Reihenfolge in der Auswahl (nach Basis gruppiert: Realistisch, Toon, Low-Poly). base = Material-Art (für Kits), tex = Bilder: 'full' (PBR) | 'color' (nur Farbbild, getönt)
// | 'soft' (nur grobe Farbflecken) | 'flat' (keine Bilder, Mittelwert-Farbe), sky: false = immer eigener Himmel; HDRI aus world.sky nur in Stilen mit Basis Realistisch, cam = Kamera-Höhe (Verfolger)
export const STYLES = {
  realistic: { name: 'Realistisch', base: 'realistic', tex: 'full', hint: 'echtes Licht, Spiegelungen, Kino-Farben', sw: ['#3d6ea5', '#a9c3dc', '#6b6258'] },
  gemalt: { name: 'Gemalt', base: 'realistic', tex: 'full', hint: 'Ölgemälde: Pinsel-Flecken, Leinwand, warmes Licht', sw: ['#e8b070', '#b8cce0', '#4a6a32'] },
  noir: { name: 'Film Noir', base: 'realistic', tex: 'full', hint: 'Schwarz-Weiß, harte Kontraste, tiefe Schatten', sw: ['#0c0c0c', '#8a8a8a', '#f0f0f0'] },
  neon: { name: 'Neon-Nacht', base: 'realistic', tex: 'full', hint: 'Synthwave: Nacht, Leucht-Gitter, Neon-Kanten, Glühen', sky: false, sw: ['#1a0b33', '#ff2bd6', '#00e5ff'] },
  regen: { name: 'Cyberpunk-Regen', base: 'realistic', tex: 'full', hint: 'Regennacht: spiegelnde Pfützen, Neon-Kanten, Regen, Stadtglühen', sky: false, env: true, sw: ['#0d1420', '#00e5ff', '#ff2bd6'] },
  goldstunde: { name: 'Goldene Stunde', base: 'realistic', tex: 'full', hint: 'tiefe orange Sonne, lange Schatten, Lichtstrahlen, warmer Dunst', sky: false, env: true, sw: ['#1d2f5a', '#ffb070', '#ffe2a0'] },
  endzeit: { name: 'Endzeit-Staub', base: 'realistic', tex: 'full', hint: 'Staub auf allem, dichter Orange-Dunst, blasse Sonne', sky: false, env: true, sw: ['#8a5a3a', '#e8b070', '#4a3220'] },
  frost: { name: 'Frost', base: 'realistic', tex: 'full', hint: 'Schnee auf Dächern und Boden, Glitzern, kalte tiefe Sonne', sky: false, env: true, sw: ['#5a7a9e', '#f4f8fc', '#2a4038'] },
  nebel: { name: 'Nebelgrauen', base: 'realistic', tex: 'full', hint: 'dichter Bodennebel, düster, Horror-Stimmung', sky: false, env: true, sw: ['#1a201e', '#5a6660', '#b0c4d0'] },
  toon: { name: 'Toon', base: 'toon', tex: 'soft', hint: 'Cel-Shading in 3 Stufen, Tusche-Kanten, Randlicht', sw: ['#48b5f0', '#ffd166', '#e76f51'] },
  comic: { name: 'Comic', base: 'toon', tex: 'color', hint: 'Tuschelinien, satte Farben, Rasterpunkte im Schatten', sw: ['#2ea8ff', '#ffe24a', '#ff2d55'] },
  aquarell: { name: 'Aquarell', base: 'toon', tex: 'color', hint: 'weiche Pinselfarben auf Papier', sw: ['#cfe2ec', '#f3ecdc', '#d98c6f'] },
  lowpoly: { name: 'Low-Poly', base: 'lowpoly', tex: 'flat', sky: false, hint: 'flache Facetten ohne Bilder, Pastell-Himmel, weicher Dunst', sw: ['#a9cde8', '#f6dccc', '#9cbf7a'] },
  miniatur: { name: 'Miniatur', base: 'lowpoly', tex: 'flat', sky: false, hint: 'Spielzeug-Welt: glänzendes Plastik, Tilt-Shift, Kamera höher', cam: { h: 1.45, pitch: 0.14 }, sw: ['#8fd3ff', '#ffd166', '#1e7bff'] },
  retro: { name: 'Retro', base: 'lowpoly', tex: 'color', sky: false, hint: 'PS1/N64: grobe Pixel, wackelnde Ecken, Dithering, Nebel', sw: ['#3a78d8', '#7a6a9a', '#6fae4a'] },
}
// Alte Namen (gespeicherte Stände, ältere Specs) → aktueller Stil
export const STYLE_ALIAS = { pixel: 'retro', realism: 'realistic', realistisch: 'realistic', 'low-poly': 'lowpoly' }
export const styleId = s => STYLES[s] ? s : STYLE_ALIAS[s] || (s === 'lowpoly' || s === 'realistic' ? s : STYLES[s] ? s : 'toon')
// Basis eines Stils (unbekannt → toon); styleIn(['realistic'], 'noir') = true
export const styleBase = s => STYLES[s]?.base || STYLES[STYLE_ALIAS[s]]?.base || (s === 'lowpoly' || s === 'realistic' ? s : 'toon')
export const styleIn = (list, s) => !list || list.includes(s) || list.includes(styleBase(s)) || list.includes(STYLE_ALIAS[s])

// Licht-Stufen der Toon-Materialien: Comic 3 helle Bänder, Aquarell weich (4 Stufen), Toon 3 klare Bänder
const gradientMaps = {}
function toonGradient(style) {
  const steps = style === 'comic' ? [95, 195, 255] : style === 'aquarell' ? [130, 175, 220, 255] : [60, 165, 255]
  const k = steps.join()
  if (gradientMaps[k]) return gradientMaps[k]
  const g = new THREE.DataTexture(new Uint8Array(steps), steps.length, 1, THREE.RedFormat)
  g.minFilter = g.magFilter = THREE.NearestFilter
  g.needsUpdate = true
  return (gradientMaps[k] = g)
}

// Randlicht (Toon): helle Kante, wo die Fläche von der Kamera wegzeigt – lässt Figuren vom Hintergrund abheben
const rim = (k, col) => pow(float(1).sub(saturate(dot(normalView, positionViewDirection))), 3).mul(k).mul(vec3(...col))
// Retro: Ecken auf ein Bildschirm-Raster (360 Zeilen) einrasten lassen – das typische PS1-Wackeln
const retroGrid = uniform(new THREE.Vector2(160, 120)), retroWackeln = uniform(1), retroNah = uniform(new THREE.Vector2(1.2, 2.6))
/** Raster je Bild: a = Seitenverhältnis, k = Wackel-Stärke (PREFS.wackeln: 0 aus, 1 normal, über 1 gröberes Raster), ruhig = Ego-Shooter:
 *  bis 2,5 m gar nicht, volle Stärke erst ab 9 m – beim Zielen bleibt alles vor der Waffe still */
export function setRetroAspect(a, k = 1, ruhig = false) {
  const z = 180 / Math.max(1, k)
  retroGrid.value.set(Math.round(z * Math.max(0.5, a || 1.78)), z); retroWackeln.value = Math.min(1, Math.max(0, k))
  ruhig ? retroNah.value.set(2.5, 9) : retroNah.value.set(1.2, 2.6)
}
// Stärke hängt nur vom Ort der Ecke ab (gemeinsame Ecken bleiben zusammen, keine Risse). Ohne Einrasten bleiben:
// ganz nah/hinter der Kamera (Waffe ruhig, keine zerrissenen Dreiecke), Bodenhöhe (Markierungen flimmern sonst durch die Straße), Ferne
const snapVertex = Fn(() => {
  const p = cameraProjectionMatrix.mul(cameraViewMatrix).mul(positionWorld).toVar()
  const w = p.w.max(0.5)
  const xy = p.xy.div(w).mul(retroGrid).round().div(retroGrid).mul(w)
  const k = smoothstep(retroNah.x, retroNah.y, p.w).mul(retroWackeln).mul(float(1).sub(smoothstep(14, 40, p.w))).mul(smoothstep(0.2, 0.7, positionWorld.y))
  return vec4(mix(p.xy, xy, k), p.zw)
})
// Neon: leuchtendes Gitter in Welt-Koordinaten (4 m), unabhängig von UVs – Cyan nah, Magenta fern
const neonGrid = Fn(() => {
  const q = positionWorld.xz.div(4), w = fwidth(q).max(1e-4)
  const d = abs(fract(q.sub(0.5)).sub(0.5)).div(w)
  const line = float(1).sub(min(min(d.x, d.y), float(1)))
  const far = smoothstep(10, 90, positionView.z.negate())
  return mix(vec3(0.0, 0.85, 1.0), vec3(1.0, 0.1, 0.75), far).mul(line).mul(2.2)
})
// Wetter auf Oberflächen (Welt-Koordinaten, unabhängig von UVs): deckt nach oben zeigende Flächen zu, Rauschen bricht die Kante auf
const coverOf = (lo, hi, scale = 0.7) => smoothstep(lo, hi, normalWorld.y.add(mx_noise_float(positionWorld.mul(scale)).mul(0.18)))
const WEATHER = {
  frost: { col: [0.9, 0.94, 1.0], k: 1, lo: 0.45, hi: 0.75, rough: 0.55, spark: true },
  endzeit: { col: [0.72, 0.58, 0.44], k: 0.8, lo: 0.15, hi: 0.7, rough: 0.95 },
}
const NO_COVER = ['player', 'enemy', 'boss', 'glass', 'wheel']
function weather(m, style, role) {
  const W = WEATHER[style]
  if (W && !NO_COVER.includes(role)) {
    const c = coverOf(W.lo, W.hi).mul(W.k)
    m.colorNode = vec4(mix(materialColor.rgb, vec3(...W.col), c), 1)
    m.roughnessNode = mix(materialRoughness, float(W.rough), c)
    if (W.spark) m.emissiveNode = materialEmissive.add(vec3(0.9, 0.95, 1).mul(step(0.93, mx_noise_float(positionWorld.mul(38)))).mul(c).mul(0.5)) // Schnee glitzert
  }
  if ((style === 'regen' || style === 'noir') && !['player', 'enemy', 'boss', 'glass'].includes(role)) {
    // Nass: alles dunkler + glatter; auf flachen Böden spiegelnde Pfützen
    const up = smoothstep(0.7, 0.95, normalWorld.y)
    const pud = smoothstep(0.08, 0.22, mx_noise_float(vec3(positionWorld.x.mul(0.16), 0.5, positionWorld.z.mul(0.16)))).mul(up)
    m.colorNode = vec4(materialColor.rgb.mul(mix(float(0.55), float(0.3), pud)), 1)
    m.roughnessNode = mix(materialRoughness.mul(0.45), float(0.03), pud)
  }
}
// Stil auf den Oberflächen (Welt-Koordinaten, läuft mit der Welt mit statt am Bildschirm zu kleben)
const wn = (p, sc, o = 0) => mx_noise_float(p.mul(sc).add(o)).mul(0.5).add(0.5)
function surface(m, style, role) {
  const p = positionWorld, fig = ['player', 'enemy', 'boss'].includes(role)
  if (style === 'gemalt' && !fig && role !== 'wheel') { // bewegte Figuren: Welt-Rauschen würde über die Fläche wandern
    // Pinselstriche: gestrecktes Rauschen in zwei Richtungen + große Farbflecken warm/kalt (wie Lasuren)
    const st = wn(p, vec3(1.1, 5.5, 1.1)).mul(0.55).add(wn(p, vec3(5.5, 1.1, 1.1), 3.3).mul(0.45))
    const tone = wn(p, 0.12, 7.7)
    const c = materialColor.rgb.mul(float(0.84).add(st.mul(0.3))), warm = c.mul(vec3(1.08, 1.0, 0.86)), cool = c.mul(vec3(0.9, 0.98, 1.1))
    m.colorNode = vec4(mix(cool, warm, tone), 1)
  } else if (style === 'aquarell') {
    // Pigment: feine Körnung + Pfützen-Ränder (dunkler) + ausgewaschene helle Stellen (Papier scheint durch)
    const gran = wn(p, 7, 1.3), pool = wn(p, 0.35, 4.1), wash = smoothstep(0.55, 0.8, wn(p, 0.18, 9.9))
    const c = materialColor.rgb.mul(float(0.9).add(gran.mul(0.14))).mul(float(1).sub(smoothstep(0.62, 0.72, pool).mul(0.12)))
    m.colorNode = vec4(mix(c, vec3(0.98, 0.96, 0.9), wash.mul(fig ? 0.08 : 0.28)), 1)
  } else if (style === 'lowpoly' || style === 'miniatur') {
    // Facetten heben sich ab: helles Kantenlicht + je Flächenrichtung leicht andere Helligkeit
    const face = dot(normalWorld, vec3(0.35, 0.55, -0.25)).mul(0.07)
    m.colorNode = vec4(materialColor.rgb.mul(float(1).add(face)), 1)
    m.emissiveNode = materialEmissive.add(rim(style === 'miniatur' ? 0.12 : 0.2, [1, 0.97, 0.92]))
  } else if (style === 'toon' && !fig) {
    // Toon: leichte Farbflecken in der Fläche (gemalte Hintergründe wie im Zeichentrick)
    m.colorNode = vec4(materialColor.rgb.mul(float(0.93).add(wn(p, 0.25, 2.2).mul(0.12))), 1)
  }
}
// Gemischter Boden (matOpts.mix, Gelände der Alpen-Strecke): Vertex-Wert `mischung` = (Schnee, Fels, Erde), je 0..1, liegt über
// dem normalen Boden. mix: { snow, rock, dirt } = Bilder (oder null), rs/rr/rd = Kacheln je UV-Einheit, hell = Helligkeit der Erde,
// wiese: true = Grundboden ist Gras. Dazu (alles freiwillig): grund + rg = Bild und Kachel des Grundbodens, grundN/dirtN/rockN =
// Relief-Bilder (werden mitgemischt), felsTon = [r, g, b] Färbung des Fels-Bilds.
// Realistisch mit Fotos, einer zweiten, viel größeren Kachel gegen sichtbare Wiederholung und ausgefransten Übergängen, andere Stile mit glatten Farben.
function mischeBoden(m, style, base, X) {
  const roh = attribute('mischung', 'vec3'), echt = base === 'realistic', nacht = style === 'neon' || style === 'regen' ? 0.28 : 1, fein = echt && !lowDetail
  const bild = (tex, r, k, farbe) => {
    if (!echt || !tex) return vec3(...farbe.map(v => v * nacht))
    const t = texture(tex, uv().mul(r)).rgb
    return (fein ? t.mul(mix(vec3(1), grob(tex, r * 0.19), 0.5)) : t).mul(k * nacht)
  }
  const grob = (tex, r) => texture(tex, uv().mul(r)).rgb.div(texture(tex, vec2(0.5, 0.5)).level(16).rgb.max(0.02)).clamp(0.5, 1.7)
  // Übergang Erde – Wiese fransig statt weichgezeichnet: Rauschen verschiebt die Grenze, ganz innen und außen bleibt alles, wie es ist
  let erde = roh.z
  if (fein) {
    const zack = mx_noise_float(positionWorld.mul(1.3)).mul(0.5).add(mx_noise_float(positionWorld.mul(5.5)).mul(0.35))
    erde = smoothstep(0.3, 0.7, roh.z.add(zack.mul(roh.z.mul(float(1).sub(roh.z)).mul(4))))
  }
  const a = vec3(roh.x, roh.y, erde)
  let c = (m.colorNode || materialColor).rgb
  if (fein && X.grund) c = c.mul(mix(vec3(1), grob(X.grund, (X.rg || 1) * 0.17), 0.6))
  if (echt && X.wiese && !lowDetail) {
    const w = smoothstep(-0.35, 0.4, mx_noise_float(positionWorld.mul(0.03)).add(mx_noise_float(positionWorld.mul(0.17)).mul(0.35)))
    c = c.mul(mix(vec3(1.95, 1.5, 0.85), vec3(1.1, 1.24, 0.62), w)) // trocken: strohig, satt: kräftiges Wiesengrün
  } else if (echt && X.wiese) c = c.mul(mix(vec3(2.5, 1.7, 1.05), vec3(1.3, 1.2, 0.85), smoothstep(-0.4, 0.45, mx_noise_float(positionWorld.mul(0.09))))) // Niedrig: ein Rauschen für trockene und satte Flecken
  if (echt && X.wiese && X.grund) c = c.mul(mix(vec3(1), grob(X.grund, X.rg || 1), lowDetail ? 0.9 : 0.45)) // das Wiesen-Bild ist flau: mehr Kontrast zwischen Halmen und Boden
  if (echt && X.dirt) c = mix(c, bild(X.dirt, X.rd, X.hell || 1, [0.2, 0.12, 0.07]), a.z)
  c = mix(c, bild(X.rock, X.rr, 1.15, [0.3, 0.29, 0.28]).mul(vec3(...(echt && X.felsTon || [1, 1, 1]))), a.y)
  c = mix(c, bild(X.snow, X.rs, 1.8, [0.86, 0.91, 0.98]), a.x)
  m.colorNode = vec4(c, 1)
  if (echt) m.roughnessNode = mix(m.roughnessNode || materialRoughness, float(0.6), a.x)
  // Relief: jede Bodenart bringt ihr eigenes mit, Schnee deckt es fast zu
  if (fein && X.grundN && m.normalMap) {
    const n = (tex, r) => texture(tex, uv().mul(r)).rgb
    let N = n(X.grundN, X.rg || 1)
    if (X.dirtN) N = mix(N, n(X.dirtN, X.rd), a.z)
    if (X.rockN) N = mix(N, n(X.rockN, X.rr), a.y)
    N = mix(N, vec3(0.5, 0.5, 1), a.x.mul(0.75))
    m.normalMap = null; m.aoMap = null // höchstens 16 Bilder je Material
    m.normalNode = normalBild(N, vec2(1, 1).mul(Math.max(0, PREFS.relief ?? 1)))
  }
}
// Laub, Nadeln, Gras (matOpts.laub, nur mit matOpts.map): Karten mit ausgeschnittenem Umriss. laub = { schnitt: Alpha-Grenze (0.42),
// wind: Ausschlag in m, hoch: 1 / Höhe der Pflanze, licht: so stark scheint die Sonne von hinten durch,
// dicht: Ausgleich der Deckung in der Ferne (0.2; 0 = löst sich auf), sinkt: ab 60 % dieser Entfernung (m, Zahl oder Funktion) versinkt die Pflanze im Boden statt aufzupoppen }
const sonneRichtung = uniform(new THREE.Vector3(0, 1, 0)), sonneFarbe = uniform(new THREE.Color(1, 1, 1))
function laubMaterial(m, style, base, { map, laub, vertexColors }) {
  m.map = map // auch in flachen Stilen: der Schatten liest den Umriss aus diesem Bild
  m.flatShading = false
  if (!m.colorNode || STYLES[style]?.tex === 'flat') m.colorNode = vec4(materialColor.rgb, 1)
  // Kleine Bildstufen verlieren Deckung: je Stufe etwas ausgleichen (laub.dicht), sonst werden ferne Bäume durchsichtig. Zu viel füllt den Umriss zum glatten Kegel.
  const klein = log2(fwidth(uv().mul(map.image?.width || 1024)).length().max(1))
  m.opacityNode = texture(map, uv()).a.mul(klein.mul(laub.dicht ?? 0.2).add(1).min(2))
  m.alphaTest = laub.schnitt ?? 0.42
  const sinkt = typeof laub.sinkt === 'function' ? laub.sinkt() : laub.sinkt, wind = lowDetail ? 0 : laub.wind || 0
  if (wind || sinkt) {
    let p = positionLocal
    if (wind) {
      const q = p.x.mul(0.35).add(p.z.mul(0.27)), t = time.mul(1.5)
      const b = sin(t.add(q)).add(sin(t.mul(2.7).add(q.mul(3.1))).mul(0.4)).mul(positionGeometry.y.max(0).mul(laub.hoch || 1)).mul(wind)
      p = p.add(vec3(b, 0, b.mul(0.6)))
    }
    if (sinkt) p = p.sub(vec3(0, smoothstep(sinkt * 0.6, sinkt, cameraPosition.xz.sub(positionLocal.xz).length()).mul(0.7), 0))
    m.positionNode = p
  }
  if (base === 'realistic' && laub.licht && !lowDetail) {
    const gegen = pow(saturate(dot(positionWorld.sub(cameraPosition).normalize(), sonneRichtung)), 5)
    const blatt = texture(map, uv()).rgb.mul(vec3(3.6, 3.9, 2.2)) // Durchlicht hat die Farbe des Blatts, nicht Weiß: sonst wird Laub gegen die Sonne milchig
    const farbe = (vertexColors ? materialColor.rgb.mul(attribute('color', 'vec3')) : materialColor.rgb).mul(blatt)
    m.emissiveNode = (m.emissiveNode || materialEmissive).add(farbe.mul(sonneFarbe).mul(gegen).mul(laub.licht))
  }
}
// Flach (Low-Poly/Miniatur): statt des Bilds nur seine Mittelwert-Farbe (kleinste Mip-Stufe) – Flächen bleiben einfarbig
const flatColor = (map, sat = 1, gain = 1) => {
  const c = materialColor.rgb.mul(texture(map, vec2(0.5, 0.5)).level(16).rgb)
  return vec4(sat === 1 && gain === 1 ? c : mix(vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), c, sat).mul(gain), 1)
}
// Low-Poly: Mittelwert-Farbe entsättigt und aufgehellt (Pastell) – Ziegel/Putz werden zu ruhigen Farbflächen statt Braun
const pastelColor = map => {
  const c = materialColor.rgb.mul(texture(map, vec2(0.5, 0.5)).level(16).rgb).toVar()
  const hue = c.div(max(max(c.r, c.g), c.b).max(0.02)) // Farbton bei voller Helligkeit
  const l = dot(c, vec3(0.2126, 0.7152, 0.0722))
  return vec4(mix(hue, vec3(1), 0.32).mul(mix(float(0.78), float(1), l.min(1))), 1)
}
// Weich (Toon): sehr grobe Mip-Stufe – nur große, gemalt wirkende Farbflecken, keine Foto-Details
const softColor = (map, rep) => vec4(materialColor.rgb.mul(texture(map, uv().mul(rep)).level(7).rgb), 1)
// Comic: grobe Mip-Stufe, kräftiger – man erkennt Ziegel und Platten als gemalte Flächen, aber kein Foto-Rauschen
const comicColor = (map, rep) => { const c = materialColor.rgb.mul(texture(map, uv().mul(rep)).level(4).rgb); return vec4(mix(vec3(dot(c, vec3(0.2126, 0.7152, 0.0722))), c, 1.4).max(0), 1) }

// Prozedurale Textur für Boden (Asphalt/Sand) ohne Download.
const texCache = {}
function noiseTex(style, base, line) {
  const key = style + base
  if (texCache[key]) return texCache[key]
  const c = document.createElement('canvas'); c.width = c.height = 256
  const g = c.getContext('2d')
  const col = new THREE.Color(base), col2 = new THREE.Color(line)
  g.fillStyle = '#' + col.getHexString(); g.fillRect(0, 0, 256, 256)
  let s = 1234567
  const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647
  const b = styleBase(style), n = b === 'realistic' ? 9000 : b === 'lowpoly' ? 0 : 2500
  for (let i = 0; i < n; i++) {
    const k = rnd() * 0.18 - 0.09
    g.fillStyle = `rgba(${k > 0 ? 255 : 0},${k > 0 ? 255 : 0},${k > 0 ? 255 : 0},${Math.abs(k)})`
    g.fillRect(rnd() * 256, rnd() * 256, 1 + rnd() * 2, 1 + rnd() * 2)
  }
  g.strokeStyle = '#' + col2.getHexString(); g.lineWidth = b === 'realistic' ? 2 : 4
  g.strokeRect(0, 0, 256, 256)
  const t = new THREE.CanvasTexture(c)
  t.wrapS = t.wrapT = THREE.RepeatWrapping
  t.colorSpace = THREE.SRGBColorSpace
  t.anisotropy = 4
  return (texCache[key] = t)
}

// Gekachelte Kopien einmal je (Bild, Wiederholung) anlegen und teilen: jede Kopie ist für die GPU eine
// eigene Textur (volle Größe + Mipmaps). Ohne Teilen lädt jedes Gelände-Stück und jeder Stilwechsel das
// Bild neu hoch – Material.dispose() gibt die Bilder nicht frei, der Speicher wüchse mit jedem Wechsel.
const repCache = new WeakMap()
function repeated(t, r) {
  let m = repCache.get(t)
  if (!m) repCache.set(t, (m = new Map()))
  let c = m.get(r)
  if (!c) { c = t.clone(); c.wrapS = c.wrapT = THREE.RepeatWrapping; c.repeat.set(r, r); if (t.image) c.needsUpdate = true; else c.version = 0; m.set(r, c) } // ohne Bild nicht hochladen (WebGPU wirft sonst)
  return c
}
// Bild kam nach dem Kopieren an (Bibliothek lädt im Hintergrund): Kopien neu hochladen
export function refreshRepeats(t) { for (const c of repCache.get(t)?.values() || []) c.needsUpdate = true }

// Bildsatz in diesem Stil benutzen? (styles: ['realistic'] = nur dort; Stile mit tex: 'flat' nehmen nur die Mittelwert-Farbe)
export const texFor = (set, style) => styleIn(set?.styles, style)
export const texFlat = style => STYLES[styleId(style)]?.tex === 'flat'
// Neon: nasser, glänzender Boden (Spiegelungen) und leuchtende Figuren
const NEON_ROUGH = { ground: 0.22, wall: 0.45, ramp: 0.3, rock: 0.5, crate: 0.5 }
const NEON_GLOW = { player: 1.2, enemy: 1.2, boss: 1.2, barrel: 0.8, glass: 0.7 }
const FIGURES = ['player', 'enemy', 'boss']
export function makeMaterial(style, role, opts = {}) {
  style = styleId(style)
  const pal = PALETTES[style] || PALETTES[styleBase(style)] || PALETTES.toon, base = styleBase(style), S = STYLES[style]
  const color = opts.color ?? pal[role] ?? 0xff00ff
  const ps1 = style === 'retro' && (opts.ps1 ?? ps1Aktiv) // Ego-Shooter: Retro als PS1-Shooter (ps1.js)
  let m
  if (base === 'toon') {
    m = new THREE.MeshToonMaterial({ color, gradientMap: toonGradient(style) })
  } else if (style === 'miniatur') { // Spielzeug: glattes, glänzendes Plastik
    m = new THREE.MeshPhysicalMaterial({ color, roughness: role === 'ground' || role === 'tree' ? 0.75 : 0.32, metalness: 0, clearcoat: role === 'ground' ? 0 : 0.7, clearcoatRoughness: 0.2 })
  } else if (style === 'retro') { // PS1: einfaches Lambert-Licht, keine Glanzpunkte
    m = new THREE.MeshLambertMaterial({ color, flatShading: !!ps1 })
  } else if (base === 'lowpoly') {
    m = new THREE.MeshStandardMaterial({ color, flatShading: true, roughness: 0.95, metalness: 0 })
  } else {
    const rough = (style === 'neon' && NEON_ROUGH[role]) || ROUGH[role] || 0.7
    m = new THREE.MeshPhysicalMaterial({ color, roughness: rough, metalness: METAL[role] ?? 0, clearcoat: FIGURES.includes(role) ? 0.8 : 0, clearcoatRoughness: 0.15 })
    if ((style === 'neon' || style === 'regen') && NEON_GLOW[role] && !opts.emissive) {
      // Weiße Grundfarbe = die echte Farbe kommt erst je Instanz/Vertex (Autolack, Uniform): nicht leuchten, sonst strahlt alles reinweiß
      const c = new THREE.Color(color), k = Math.min(c.r, c.g, c.b) > 0.8 ? 0 : role === 'glass' && opts.color != null ? 0.12 : NEON_GLOW[role]
      if (k) { m.emissive = c; m.emissiveIntensity = k * (style === 'regen' ? 0.3 : 1) }
    }
  }
  // Bildsatz nur in den Stilen, für die er gedacht ist (texSet.styles, z. B. ['realistic']), sonst Stil-Standard
  const T = opts.texSet && texFor(opts.texSet, style) ? opts.texSet : null
  const flat = S?.tex === 'flat'
  if (T) {
    // Heruntergeladener Boden (world.ground): Realistisch mit Normal-, Rauheits- und AO-Bild,
    // Toon/Retro nur das Farbbild, leicht in der Stil-Farbe getönt; Low-Poly/Miniatur nur die Mittelwert-Farbe.
    const r = opts.texRepeat ?? 1
    const rep = t => repeated(t, r)
    m.color = new THREE.Color(0xffffff)
    if (ps1) ps1Flaeche(m, { map: T.map, rep: r, art: ps1Art(role, opts.key) })
    else if (flat) m.colorNode = style === 'miniatur' ? flatColor(T.map, 1.5, 1.35) : pastelColor(T.map)
    else if (style === 'comic') m.colorNode = comicColor(T.map, r)
    else if (S?.tex === 'soft') m.colorNode = softColor(T.map, r)
    else m.map = rep(T.map)
    if (base === 'realistic') {
      const relief = Math.max(0, PREFS.relief ?? 1)
      if (T.normalMap) { m.normalMap = rep(T.normalMap); m.normalScale.setScalar(relief) }
      // Feinzeichnung ganz nah (matOpts.nearDetail, große Böden): dasselbe Bild viel feiner gekachelt, auf seine Mittelwert-Farbe bezogen
      if (opts.nearDetail && style === 'realistic' && !lowDetail && relief > 0) {
        const fine = texture(T.map, uv().mul(r * 4.7)).rgb, mean = texture(T.map, vec2(0.5, 0.5)).level(16).rgb.max(0.02)
        const near = float(1).sub(smoothstep(5, 30, positionView.length())).mul(0.5 * Math.min(1.6, relief))
        m.colorNode = vec4(materialColor.rgb.mul(mix(vec3(1), fine.div(mean).clamp(0.4, 1.9), near)), 1)
      }
      if (T.roughnessMap) { m.roughnessMap = rep(T.roughnessMap); m.roughness = 1 }
      if (T.aoMap) m.aoMap = rep(T.aoMap)
      if (T.metal != null) { m.metalness = T.metal; if (T.metal > 0.5) m.envMapIntensity = 1.2 }
      if (style === 'neon') { m.roughnessMap = null; m.roughness = NEON_ROUGH[role] ?? 0.5 } // nass
    } else if (!opts.vertexColors && !ps1) m.color.lerp(new THREE.Color(pal[role] ?? 0xffffff), { toon: 0.3, comic: 0.16, aquarell: 0.3, retro: 0.25, lowpoly: 0.25, miniatur: 0.15 }[style] ?? 0.15)
    if (T.tint != null) m.color.multiply(new THREE.Color(T.tint))
    if (style === 'neon') m.color.multiplyScalar(0.3) // Nacht: Bilder dunkel, Licht kommt von Kanten, Gitter und Figuren
  } else if (ps1 && !opts.map && !opts.emissive && role !== 'glass') ps1Flaeche(m, { art: ps1Art(role, opts.key) })
  else if (role === 'ground' && !flat) {
    m.map = repeated(noiseTex(style, pal.ground, pal.groundLine), opts.repeat ?? 30)
    m.color = new THREE.Color(0xffffff)
  }
  if (opts.vertexColors) m.vertexColors = true
  if (ps1 && opts.map && !T && !opts.emissive) ps1Luft(m)
  if (opts.map && !T) { if (flat && !opts.emissive) m.colorNode = flatColor(opts.map); else m.map = opts.map }
  if (opts.polygonOffset) { m.polygonOffset = true; m.polygonOffsetFactor = -2; m.polygonOffsetUnits = -4 }
  if (opts.metalness != null && 'metalness' in m && style !== 'miniatur') m.metalness = opts.metalness
  if (role === 'glass' && base !== 'toon') { m.transparent = true; m.opacity = 0.75 }
  if (opts.emissive) { m.emissive = new THREE.Color(opts.emissive); m.emissiveIntensity = opts.emissiveIntensity ?? 2; if (opts.emissiveMap && 'emissiveMap' in m) m.emissiveMap = opts.emissiveMap }
  // Stil-Feinheiten über Knoten (TSL): Toon-Randlicht, Neon-Gitter am Boden, Retro-Wackeln
  if (style === 'toon' && FIGURES.concat('wheel', 'barrel', 'crate', 'metal').includes(role)) m.emissiveNode = materialEmissive.add(rim(0.55, [1, 0.96, 0.88]))
  else if (style === 'toon') m.emissiveNode = materialEmissive.add(rim(0.22, [1, 0.96, 0.88]))
  else if (style === 'comic' && FIGURES.concat('wheel', 'barrel', 'crate', 'metal').includes(role)) m.emissiveNode = materialEmissive.add(rim(FIGURES.includes(role) ? 0.45 : 0.14, [1, 0.94, 0.8]))
  if (style === 'neon' && (role === 'ground' || role === 'ramp')) m.emissiveNode = materialEmissive.add(neonGrid())
  if (style === 'retro') m.vertexNode = snapVertex()
  if (base === 'realistic' && !opts.emissive && !lowDetail) weather(m, style, role)
  if (!opts.emissive && !opts.vertexColors && !m.colorNode && !lowDetail) surface(m, style, role)
  if (opts.mix) mischeBoden(m, style, base, opts.mix)
  if (opts.rau != null && 'roughness' in m && style !== 'miniatur') m.roughness = opts.rau // eigene Rauheit statt der Rolle (z. B. mattes Alu)
  if (opts.laub && opts.map) laubMaterial(m, style, base, opts)
  opts.nodes?.(m, style, base) // eigene Feinheiten eines Bauteils (z. B. Stoff der Fahrer-Kleidung)
  m.userData.role = role
  return m
}

const skyCache = {}
// berge = das Spiel hat ein echtes Bergpanorama (ctx.berge): Retro malt dann keine Berge in den Himmel, das Abendrot steht höher dahinter
function skyTexture(style, berge = false) {
  const key = berge && style === 'retro' ? 'retro_frei' : style === 'noir' ? 'realistic' : STYLES[style] ? style : styleBase(style)
  const painted = key === 'gemalt'
  if (skyCache[key]) return skyCache[key]
  const c = document.createElement('canvas'); c.width = 2048; c.height = 1024
  const g = c.getContext('2d'); g.scale(4, 4)
  const grd = g.createLinearGradient(0, 0, 0, 256)
  const stops = {
    realistic: [[0, '#3d6ea5'], [0.45, '#a9c3dc'], [0.5, '#e8dcc8'], [0.52, '#55524c'], [1, '#2a2926']],
    gemalt: [[0, '#5a86b8'], [0.3, '#9dbad6'], [0.46, '#f0d2a8'], [0.5, '#f6c48a'], [0.52, '#8a7a5a'], [1, '#4a4232']],
    lowpoly: [[0, '#9cc3e6'], [0.3, '#c3d9ef'], [0.44, '#f6dccc'], [0.5, '#fbe7d6'], [0.5, '#b8cf98'], [1, '#9cbf7a']],
    miniatur: [[0, '#5ab8ff'], [0.42, '#a8e0ff'], [0.5, '#e8f8ff'], [0.5, '#7cc957'], [1, '#5aa840']],
    comic: [[0, '#1c6fd6'], [0.26, '#3fa6f5'], [0.4, '#8fd0f8'], [0.47, '#ffe0a8'], [0.5, '#ffc87a'], [1, '#c98f5a']],
    aquarell: [[0, '#a9c9dc'], [0.5, '#f3ecdc'], [1, '#d9c89a']],
    retro: [[0, '#1a1850'], [0.2, '#1a1850'], [0.2, '#2c2a78'], [0.32, '#2c2a78'], [0.32, '#4a3f98'], [0.41, '#4a3f98'], [0.41, '#7a5aa8'], [0.46, '#7a5aa8'], [0.46, '#c07a9a'], [0.5, '#f0b080'], [0.5, '#3a5a30'], [1, '#2a4020']],
    retro_frei: [[0, '#1e1c60'], [0.16, '#1e1c60'], [0.16, '#33328c'], [0.27, '#33328c'], [0.27, '#5a4cae'], [0.35, '#5a4cae'], [0.35, '#8e66b8'], [0.41, '#8e66b8'], [0.41, '#d07f9c'], [0.45, '#d98c98'], [0.45, '#f0a883'], [0.5, '#f8c890'], [0.5, '#3a5a30'], [1, '#2a4020']],
    neon: [[0, '#07040f'], [0.32, '#1a0b33'], [0.46, '#5a1a6e'], [0.5, '#ff4fa8'], [0.505, '#1a0f2e'], [1, '#0a0614']],
    toon: [[0, '#48b5f0'], [0.5, '#cdeffd'], [1, '#e9c46a']],
    goldstunde: [[0, '#1d2f5a'], [0.28, '#4a5f8f'], [0.4, '#c88a6a'], [0.47, '#ffb070'], [0.5, '#ffe2a0'], [0.52, '#6a4a32'], [1, '#2a1f18']],
    regen: [[0, '#05070c'], [0.35, '#0d1420'], [0.46, '#1f2a3c'], [0.5, '#3a2f52'], [0.505, '#121620'], [1, '#07090e']],
    endzeit: [[0, '#5a4a40'], [0.3, '#8a7058'], [0.46, '#b89a78'], [0.5, '#c8aa88'], [0.52, '#7a6040'], [1, '#4a3220']],
    frost: [[0, '#4a6a92'], [0.3, '#90abc8'], [0.46, '#dde8f4'], [0.5, '#f4f8fc'], [0.52, '#c8d4e0'], [1, '#8a9cb0']],
    nebel: [[0, '#141a18'], [0.35, '#2e3834'], [0.48, '#4e5a54'], [0.5, '#5a6660'], [0.52, '#2a302c'], [1, '#121614']],
  }[key] || []
  for (const [o, col] of stops) grd.addColorStop(o, col)
  g.fillStyle = grd; g.fillRect(0, 0, 512, 256)
  let n = 4242; const rnd = () => (n = (n * 16807) % 2147483647) / 2147483647
  if (key === 'realistic') { // Sonne für Spiegelungen
    const s = g.createRadialGradient(370, 95, 0, 370, 95, 40); s.addColorStop(0, 'rgba(255,250,235,1)'); s.addColorStop(1, 'rgba(255,250,235,0)')
    g.fillStyle = s; g.fillRect(300, 40, 140, 110)
    // Wolken aus weichen Tupfern, unten flacher und grauer
    for (let i = 0; i < 30; i++) {
      const cx = rnd() * 512, cy = 62 + rnd() * 50, w = 12 + rnd() * 30
      for (let k = 0; k < 22; k++) {
        const x = cx + (rnd() - 0.5) * w * 2, y = cy - rnd() * w * 0.22, r = 3 + rnd() * w * 0.22, v = 225 + Math.floor((cy - y) * 5)
        for (const o of [-512, 0, 512]) {
          const p = g.createRadialGradient(x + o, y, 0, x + o, y, r); p.addColorStop(0, `rgba(${v},${v},${Math.min(255, v + 4)},.3)`); p.addColorStop(1, `rgba(${v},${v},${v},0)`)
          g.fillStyle = p; g.fillRect(x + o - r, y - r, r * 2, r * 2)
        }
      }
    }
  } else if (key === 'neon') { // Sterne + große Retro-Sonne mit Streifen am Horizont
    for (let i = 0; i < 260; i++) { g.fillStyle = `rgba(255,255,255,${0.2 + rnd() * 0.6})`; g.fillRect(rnd() * 512, rnd() * 110, 0.6, 0.6) }
    const sg = g.createLinearGradient(0, 90, 0, 128); sg.addColorStop(0, '#ffd34f'); sg.addColorStop(1, '#ff2f8a')
    g.save(); g.beginPath(); g.arc(380, 128, 30, Math.PI, 0); g.clip(); g.fillStyle = sg; g.fillRect(340, 90, 80, 40)
    g.fillStyle = '#1a0b33'; for (let y = 112, h = 1; y < 128; y += 4, h += 0.6) g.fillRect(340, y, 80, h); g.restore()
  } else if (key === 'goldstunde' || key === 'endzeit' || key === 'frost' || key === 'nebel') {
    // Sonne/Mond tief am Horizont (Spiegelungen + Glühen) und Wolken-/Dunstbänder in der Stimmungsfarbe
    const S = { goldstunde: [380, 118, 70, '255,214,150'], endzeit: [150, 100, 34, '255,236,200'], frost: [300, 112, 46, '255,250,240'], nebel: [200, 60, 16, '220,235,240'] }[key]
    const s = g.createRadialGradient(S[0], S[1], 0, S[0], S[1], S[2]); s.addColorStop(0, `rgba(${S[3]},1)`); s.addColorStop(0.12, `rgba(${S[3]},.85)`); s.addColorStop(1, `rgba(${S[3]},0)`)
    g.fillStyle = s; g.fillRect(S[0] - S[2], S[1] - S[2], S[2] * 2, S[2] * 2)
    const band = { goldstunde: '255,150,90', endzeit: '210,150,100', frost: '255,255,255', nebel: '120,135,130' }[key]
    for (let i = 0; i < 70; i++) {
      const y = 40 + rnd() * 80, x = rnd() * 512, w = 30 + rnd() * 90, h = 1 + rnd() * (key === 'nebel' ? 10 : 3)
      g.fillStyle = `rgba(${band},${(key === 'nebel' ? 0.12 : 0.18) * rnd()})`; for (const o of [-512, 0, 512]) { g.beginPath(); g.ellipse(x + o, y, w, h, 0, 0, 7); g.fill() }
    }
  } else if (key === 'regen') { // tiefe Wolkendecke, darunter Stadtglühen in Magenta/Cyan
    for (let i = 0; i < 90; i++) { const x = rnd() * 512, y = rnd() * 110, w = 20 + rnd() * 70; g.fillStyle = `rgba(30,36,52,${0.25 * rnd()})`; g.beginPath(); g.ellipse(x, y, w, 2 + rnd() * 6, 0, 0, 7); g.fill() }
    for (let i = 0; i < 26; i++) { const x = rnd() * 512, r = 14 + rnd() * 40, c = rnd() < 0.5 ? '255,43,214' : '0,229,255'; const p = g.createRadialGradient(x, 128, 0, x, 128, r); p.addColorStop(0, `rgba(${c},.35)`); p.addColorStop(1, `rgba(${c},0)`); g.fillStyle = p; g.fillRect(x - r, 128 - r, r * 2, r) }
    g.fillStyle = '#0a0d14'; for (let x = 0; x < 512; x += 3 + Math.floor(rnd() * 5)) { const h = 4 + rnd() * 18; g.fillRect(x, 128 - h, 2 + rnd() * 5, h); if (rnd() < 0.5) { g.fillStyle = rnd() < 0.5 ? 'rgba(255,43,214,.8)' : 'rgba(0,229,255,.8)'; g.fillRect(x + 1, 128 - h + 2 + rnd() * h * 0.6, 1, 0.6); g.fillStyle = '#0a0d14' } }
  } else if (key === 'comic' || key === 'aquarell' || key === 'toon' || key === 'miniatur') { // flache Wolken (Toon: mit Schatten-Unterkante)
    for (let i = 0; i < 14; i++) {
      const cx = rnd() * 512, cy = 50 + rnd() * 55, w = 14 + rnd() * 24
      const puff = (dy, col) => { g.fillStyle = col; for (let k = 0; k < 5; k++) { g.beginPath(); g.ellipse(cx + (k - 2) * w * 0.32, cy + dy - (k % 2) * w * 0.12, w * 0.3, w * 0.18, 0, 0, 7); g.fill() } }
      if (key === 'comic') puff(w * 0.07, 'rgba(120,150,225,.95)')
      if (key === 'toon' || key === 'miniatur') puff(w * 0.06, 'rgba(170,205,235,.95)')
      puff(0, key === 'aquarell' ? 'rgba(255,252,244,.55)' : 'rgba(255,255,255,.95)')
    }
  } else if (key === 'lowpoly') { // Pastell: weiche Sonne + flache Dreiecks-Berge am Horizont
    const s = g.createRadialGradient(150, 112, 0, 150, 112, 60); s.addColorStop(0, 'rgba(255,236,214,.95)'); s.addColorStop(1, 'rgba(255,236,214,0)')
    g.fillStyle = s; g.fillRect(80, 50, 140, 80)
    for (const [col, h, n] of [['#b9c8d8', 22, 9], ['#a3b8c8', 14, 13]]) { g.fillStyle = col; g.beginPath(); g.moveTo(0, 128); for (let i = 0; i <= n; i++) g.lineTo(i * 512 / n, 128 - (i % 2 ? h * (0.6 + rnd() * 0.6) : h * 0.2)); g.lineTo(512, 128); g.fill() }
  } else if (key === 'retro' || key === 'retro_frei') { // Sterne + gepixelte Berge
    for (let i = 0; i < 120; i++) { g.fillStyle = `rgba(255,255,255,${0.3 + rnd() * 0.5})`; g.fillRect(Math.floor(rnd() * 512), Math.floor(rnd() * 70), 1, 1) }
    if (key === 'retro') { g.fillStyle = '#2a2050'; for (let x = 0; x < 512; x += 4) { const h = 6 + Math.abs(Math.sin(x * 0.03) * 14 + Math.sin(x * 0.011) * 8); g.fillRect(x, 128 - h, 4, h) } }
  } else if (painted) { // gemalter Himmel: Pinselstriche
    for (let i = 0; i < 900; i++) { const y = rnd() * 120, l = 6 + rnd() * 18, v = 200 + rnd() * 55; g.strokeStyle = `rgba(${v},${v - 10 * rnd()},${v - 30 * (y / 128)},.18)`; g.lineWidth = 1 + rnd() * 3; const x = rnd() * 512; g.beginPath(); g.moveTo(x, y); g.lineTo(x + l, y + (rnd() - 0.5) * 3); g.stroke() }
  }
  const t = new THREE.CanvasTexture(c)
  t.mapping = THREE.EquirectangularReflectionMapping; t.colorSpace = THREE.SRGBColorSpace
  return (skyCache[key] = t)
}

// Licht je Stil (Sonne, Himmelslicht, Tone-Mapping, Nebel). Neue Stile übernehmen die Basis und ändern nur, was anders ist.
const LIGHT = {
  toon: { sun: [2.4, 0xfff4e0], hemi: [1.3, 0xcdeffd, 0xe9c46a], tm: 'none', fog: ['lin', 90, 220] },
  comic: { sun: [2.25, 0xfff0d2], hemi: [1.15, 0xbcd8ff, 0xe0b090], tm: 'none', fog: ['lin', 90, 260] },
  aquarell: { sun: [1.7, 0xfff0d8], hemi: [1.6, 0xf3ecdc, 0xc9b585], tm: 'none', fog: ['lin', 45, 190] },
  lowpoly: { sun: [1.9, 0xffe8d6], hemi: [1.5, 0xe8eef8, 0x9aae80], tm: 'neutral', exp: 1.05, fog: ['lin', 35, 150], el: 40, az: 120 },
  miniatur: { sun: [3.0, 0xfff6e8], hemi: [1.3, 0xd8f0ff, 0xd8cfa8], tm: 'neutral', exp: 1.05, env: 0.7, fog: ['lin', 140, 320], el: 58, az: 40 },
  retro: { sun: [2.1, 0xffd8b0], hemi: [1.2, 0xa890d0, 0x3a5a30], tm: 'none', fog: ['lin', 18, 85] },
  gemalt: { sun: [3.4, 0xffd2a0], hemi: [0.5, 0xb8cce0, 0x5a4a32], tm: 'agx', exp: 1.15, env: 0.8, fog: ['exp', 0.0026], el: 24, az: 60 }, // wenig Dunst: Farben bleiben satt
  realistic: { sun: [3.2, 0xffe8c8], hemi: [0.35, 0xbcd4ee, 0x3a352f], tm: 'agx', exp: 1.25, env: 0.9, fog: ['exp', 0.0035] },
  noir: { sun: [5.0, 0xffffff], hemi: [0.1, 0xd0d0d0, 0x080808], tm: 'agx', exp: 0.85, env: 0.25, fog: ['exp', 0.0022], el: 18, az: 70 }, // hart: tiefe Schatten, wenig Dunst
  neon: { sun: [0.45, 0x8a7dff], hemi: [0.35, 0x6a3aaa, 0x12081e], tm: 'agx', exp: 1.35, env: 0.7, fog: ['exp', 0.012], el: 35, az: 200 },
  regen: { sun: [0.9, 0x8ab0ff], hemi: [0.75, 0x4a5a8a, 0x1a1420], tm: 'agx', exp: 1.6, env: 1.3, fog: ['exp', 0.011], el: 42, az: 140 },
  goldstunde: { sun: [4.4, 0xffa25a], hemi: [0.3, 0x8aa0d0, 0x4a3020], tm: 'agx', exp: 1.3, env: 0.85, fog: ['exp', 0.0055], el: 8, az: 250 },
  endzeit: { sun: [2.2, 0xffe0b8], hemi: [0.8, 0xc8a07a, 0x4a3420], tm: 'agx', exp: 1.15, env: 0.5, fog: ['exp', 0.02], el: 38, az: 80 },
  frost: { sun: [3.0, 0xfff0e0], hemi: [0.7, 0xc0d4ee, 0x8a9cb0], tm: 'agx', exp: 1.12, env: 1.0, fog: ['exp', 0.0055], el: 13, az: 150 },
  nebel: { sun: [0.7, 0xb0c4d0], hemi: [0.38, 0x6a7a74, 0x101412], tm: 'agx', exp: 1.15, env: 0.4, fog: ['exp', 0.028], el: 30, az: 40 },
}
const TM = { none: THREE.NoToneMapping, neutral: THREE.NeutralToneMapping, agx: THREE.AgXToneMapping }
const FOG_COLORS = { neutral: 0xb4b8bc, warm: 0xe0c8a8, kalt: 0x9fb4d0, dunst: 0xc8d8e8, dunkel: 0x3a3e48 }
const SUN_EL = { tief: 7, morgen: 16, vormittag: 34, mittag: 62 }

// Eigene Nebel-Formel: normaler Nebel + low = Bodennebel (zusätzlicher Dunst unter ~6 m)
// + end = Sichtgrenze: bis zur Hälfte klar, dann immer dichter, ab end ganz zu (echter Abstand, nicht Bildtiefe)
function fogOf(scene, low, end) {
  const f = scene.fog; if (!f) return null
  const col = uniform(f.color.clone())
  let k = f.isFogExp2 ? densityFogFactor(uniform(f.density)) : rangeFogFactor(uniform(f.near), uniform(f.far))
  if (low) k = max(k, exponentialHeightFogFactor(uniform(f.isFogExp2 ? f.density * 2.2 : 1.6 / Math.max(10, f.far)), float(6)).mul(0.9))
  if (end) k = max(k, smoothstep(end * 0.5, end * 0.96, positionView.length()))
  return fogNode(col, k)
}
// Dunstwand an der Sichtgrenze: Ring um die Kamera in Nebelfarbe, nach oben in den Himmel auslaufend. Versteckt die Schnittkante.
// hoch = Höhe der Wand (world.light.wand, 1): kleiner = der Fuß ferner Berge bleibt sichtbar
function mistRing(scene, end, hoch = 1) {
  const old = scene.userData.mist
  if (old) { scene.remove(old); old.geometry.dispose(); old.material.dispose(); scene.userData.mist = null }
  scene.userData.drawEnd = end || 0
  if (!end || !scene.fog) return
  const R = end * 0.985, lo = -0.3 * R, hi = 0.17 * R
  const m = new THREE.MeshBasicNodeMaterial({ color: scene.fog.color, transparent: true, depthWrite: false, side: THREE.BackSide, fog: false })
  m.positionNode = positionLocal.add(cameraPosition)
  m.opacityNode = float(1).sub(smoothstep(0.035 * R * hoch, 0.16 * R * hoch, positionGeometry.y))
  const ring = new THREE.Mesh(new THREE.CylinderGeometry(R, R, hi - lo, 64, 1, true).translate(0, (hi + lo) / 2, 0), m)
  ring.name = 'dunstwand'; ring.frustumCulled = false; ring.renderOrder = -10; ring.raycast = () => { } // vor allen anderen durchsichtigen Teilen malen
  scene.add(ring); scene.userData.mist = ring
}

// Kaskaden-Schatten aufräumen (eigene Hilfs-Lichter hängen in der Szene)
function dropCsm(l) {
  const csm = l.shadow?.shadowNode
  if (!csm?.isCSM) return
  for (const x of csm.lights || []) { x.parent?.remove(x.target); x.parent?.remove(x) }
  try { csm.dispose() } catch { }
}

// Licht und Umgebung. quality: low | medium | high | ultra | kino
// Zuletzt gesetzter Art-Style (für mat()/applyMat() ohne style)
let ps1Aktiv = false // Retro läuft gerade als PS1-Shooter (ctx.ps1)
let activeStyle = 'realistic', lowDetail = false // lowDetail: Stufe Niedrig → keine Rausch-Effekte auf Oberflächen (teuer je Pixel)
export const currentStyle = () => activeStyle
export const wenigDetail = () => lowDetail // Stufe Niedrig: eigene Knoten (matOpts.nodes) lassen dann ihre feinen Rauschen weg
// Kamera je Stil (Miniatur: höher, steiler – Blick wie auf eine Modell-Landschaft). h = Faktor Höhe, pitch = zusätzliche Neigung (rad)
const NOCAM = { h: 1, pitch: 0 }
export const styleCam = () => STYLES[activeStyle]?.cam || NOCAM
/** Sonne und Himmelslicht eines Laufs entfernen. Gehört in jedes dispose(): sonst scheint nach einem Missionswechsel die alte Sonne weiter. */
export function loeseLichter({ scene, lights }) {
  for (const l of lights) { dropCsm(l); scene.remove(l, ...(l.target ? [l.target] : [])); l.dispose?.() } // DirectionalLight.dispose() gibt auch shadow.map frei
  lights.length = 0
}
export function applyStyle(ctx, style, quality = 'high') {
  const { scene, renderer, lights } = ctx
  style = styleId(style)
  const pal = PALETTES[style], base = styleBase(style), Ls = LIGHT[style]
  activeStyle = style; lowDetail = quality === 'low'
  const ps1 = ps1Zeit(ctx, style)
  ps1Aktiv = !!ps1; scene.userData.ps1 = !!ps1 // post.js liest das (Farbtiefe, Auflösung, Farblook)
  // Alte Lichter samt Schattenkarte (Ultra: 4096²) sofort freigeben, nicht erst beim GC
  loeseLichter(ctx)
  // Werkstatt (Ansicht → Licht & Schatten): 'auto' = wie die Stufe (Niedrig: aus), 'off' = aus, Zahl = eigene Schärfe auf jeder Stufe
  const shadows = shadowsOn(quality)
  renderer.shadowMap.enabled = shadows
  const soft = PREFS.shadowSoft === 'auto' ? (base === 'toon' || style === 'retro' || style === 'noir' ? 'hart' : quality === 'kino' || style === 'lowpoly' ? 'weich' : 'normal') : PREFS.shadowSoft
  renderer.shadowMap.type = soft === 'hart' ? THREE.BasicShadowMap : soft === 'vsm' ? THREE.VSMShadowMap : THREE.PCFShadowMap
  const sun = new THREE.DirectionalLight(0xffffff, 1)
  sun.position.set(30, 50, 20)
  sun.castShadow = shadows
  const size = typeof PREFS.shadows === 'number' ? PREFS.shadows : tierShadowSize(quality)
  sun.shadow.mapSize.set(size, size)
  sun.shadow.radius = soft === 'weich' ? 5 : soft === 'vsm' ? 6 : atLeast(quality, 'ultra') ? 3 : 2
  if (soft === 'vsm') sun.shadow.blurSamples = 12
  // Schatten-Bereich um den Spieler (Reichweite): größer = weiter, aber gröber
  const sd = Math.max(0.4, +PREFS.shadowDist || 1), ext = 45 * sd
  Object.assign(sun.shadow.camera, { left: -ext, right: ext, top: ext, bottom: -ext, near: 1, far: 140 * Math.max(1, sd) })
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.03 * Math.max(1, sd)
  sun.target.position.set(0, 0, 0)
  const hemi = new THREE.HemisphereLight(0xffffff, 0x444444, 1)
  sun.intensity = Ls.sun[0]; sun.color.set(Ls.sun[1]); hemi.intensity = Ls.hemi[0]; hemi.color.set(Ls.hemi[1]); hemi.groundColor.set(Ls.hemi[2])
  renderer.toneMapping = TM[Ls.tm]; renderer.toneMappingExposure = Ls.exp || 1
  scene.environment = Ls.env ? skyTexture(style === 'neon' || style === 'miniatur' || STYLES[style].env ? style : 'realistic') : null
  if (Ls.env) scene.environmentIntensity = Ls.env
  scene.fog = Ls.fog[0] === 'lin' ? new THREE.Fog(pal.fog, Ls.fog[1], Ls.fog[2]) : new THREE.FogExp2(pal.fog, Ls.fog[1])
  // Heruntergeladener Himmel (world.sky, HDRI): nur in Stilen mit Basis Realistisch (Hintergrund + Licht/Spiegelungen);
  // Toon, Comic, Aquarell, Low-Poly, Miniatur, Retro und Neon-Nacht malen ihren eigenen Stil-Himmel (sky: true erzwingt das HDRI).
  const sky = ctx.sky && STYLES[style].sky !== false && (base === 'realistic' || STYLES[style].sky === true) && styleIn(ctx.sky.styles, style) ? ctx.sky : null // styles: nur in diesen Art-Styles
  if (sky?.tex) {
    const k = sky.intensity ?? 1
    if (base !== 'toon') { scene.environment = sky.tex; scene.environmentIntensity = k * (base === 'realistic' ? 1 : 0.5) }
    if (base === 'realistic') hemi.intensity = Math.min(hemi.intensity, 0.2)
    scene.background = sky.background === false ? skyTexture(style) : sky.tex
    scene.backgroundIntensity = sky.background === false ? 1 : k * (base === 'toon' ? 0.8 : 1)
    // Nebel in der Himmelsfarbe am Horizont wäre schöner; hier einfach etwas weiter weg, damit das HDRI wirkt
    const hz = sky.tex.userData?.horizon
    if (hz && scene.fog && base !== 'toon') { const c = hz.clone().multiplyScalar(k); const m = Math.max(c.r, c.g, c.b); if (m > 0.85) c.multiplyScalar(0.85 / m); scene.fog.color.copy(c) }
    if (scene.fog?.isFogExp2) scene.fog.density *= 0.6; else if (scene.fog) { scene.fog.near *= 1.5; scene.fog.far *= 1.5 }
    // rotateY (Grad): Himmel drehen, damit das Sonnenleuchten im HDRI zur Sonne (world.light.azimuth) passt
    const ry = (sky.rotateY || 0) * Math.PI / 180
    scene.backgroundRotation?.set(0, ry, 0); scene.environmentRotation?.set(0, ry, 0)
  } else { scene.background = skyTexture(style, ctx.berge); scene.backgroundIntensity = 1; scene.backgroundRotation?.set(0, 0, 0); scene.environmentRotation?.set(0, 0, 0) }
  scene.backgroundBlurriness = 0
  if (ps1) { // Tageszeit statt immer Abendlila; der Nebel hat die Farbe des Horizonts und liegt hinter der Kampfentfernung
    sun.intensity = ps1.sonne[0]; sun.color.set(ps1.sonne[1]); hemi.intensity = ps1.himmel[0]; hemi.color.set(ps1.himmel[1]); hemi.groundColor.set(ps1.himmel[2])
    scene.background = ps1Himmel(ctx.ps1.zeit)
    const n = ctx.ps1.nebel || 1 // Nebel-Dichte, die das Spiel selbst voreinstellt: herausgerechnet, eigene Regler wirken weiter
    scene.fog = new THREE.Fog(ps1.nebel, PS1_NEBEL[0] * n, PS1_NEBEL[1] * n)
  }
  // Noir: Himmel und Dunst gedämpft, damit das Bild nicht grau-milchig wird (Schwarz-Weiß lebt vom Kontrast)
  if (style === 'noir') { scene.backgroundIntensity *= 0.4; scene.fog?.color.multiplyScalar(0.45) }
  // Sonnenstand in Realistisch (world.light: { elevation: 30, azimuth: 40, color, intensity }) – flach = lange Schatten, warmes Licht
  const L = (style === 'realistic' && ctx.light) || {} // Toon/Low-Poly: fester, hoher Sonnenstand (kurze, saubere Schatten)
  const elDeg = PREFS.sunEl !== 'auto' && SUN_EL[PREFS.sunEl] != null ? SUN_EL[PREFS.sunEl] : L.elevation ?? ps1?.el ?? Ls.el ?? 52
  const el = elDeg * Math.PI / 180, az = (L.azimuth ?? ps1?.az ?? Ls.az ?? 56) * Math.PI / 180
  ctx.sunOff = new THREE.Vector3(Math.cos(el) * Math.sin(az), Math.sin(el), Math.cos(el) * Math.cos(az)).multiplyScalar(62 * Math.max(1, sd))
  sun.position.copy(ctx.sunOff)
  if (elDeg < 16) sun.shadow.normalBias *= 2 // flache Sonne: lange Schatten, sonst Streifen auf dem Boden
  if (style === 'realistic') { if (L.color) sun.color.set(L.color); if (L.intensity) sun.intensity = L.intensity; if (L.sky) hemi.color.set(L.sky); if (L.exposure) renderer.toneMappingExposure = L.exposure
    if (L.fog != null && scene.fog) { if (scene.fog.isFogExp2) scene.fog.density *= L.fog; else { scene.fog.near /= Math.max(0.05, L.fog); scene.fog.far /= Math.max(0.05, L.fog) } } } // fog: Faktor Nebeldichte (0.5 = halb so dicht)
  if (style === 'realistic' && L.dunst != null && scene.fog) scene.fog.color.set(L.dunst) // Farbe des Dunstes statt der Horizontfarbe des Himmels
  // Tiefe Sonne von Hand: wärmer
  if (PREFS.sunEl === 'tief' || PREFS.sunEl === 'morgen') sun.color.lerp(new THREE.Color(0xffa860), PREFS.sunEl === 'tief' ? 0.55 : 0.3)
  // Ansicht: Sonnenkraft, Himmel-Helligkeit, Nebel-Dichte + Farbe, Sichtweite
  sun.intensity *= Math.max(0, +PREFS.sun || 0)
  const skyK = Math.max(0, PREFS.sky ?? 1)
  if (scene.environment) scene.environmentIntensity = (scene.environmentIntensity ?? 1) * skyK
  scene.backgroundIntensity *= skyK; hemi.intensity *= 0.5 + 0.5 * skyK
  const fd = Math.max(0, PREFS.fog ?? 1)
  if (scene.fog && fd !== 1) { if (scene.fog.isFogExp2) scene.fog.density *= fd; else { scene.fog.near /= Math.max(0.05, fd); scene.fog.far /= Math.max(0.05, fd) } }
  if (scene.fog && FOG_COLORS[PREFS.fogColor]) scene.fog.color.set(FOG_COLORS[PREFS.fogColor])
  const vw = Math.max(0.25, +PREFS.view || 1)
  if (vw !== 1 && scene.fog) { if (scene.fog.isFogExp2) scene.fog.density /= vw; else { scene.fog.near *= vw; scene.fog.far *= vw } }
  if (scene.fog?.isFogExp2 && fd === 0) scene.fog.density = 0
  // Bodennebel: Auto ab Ultra in Stilen mit echter Basis
  const lowFog = pick(PREFS.heightFog, base === 'realistic' && (atLeast(quality, 'ultra') || style === 'nebel' || style === 'endzeit')) && fd > 0
  // Sichtgrenze in Metern (ctx.noCut: Bau-Ansichten von oben sehen immer alles)
  const end = PREFS.draw < 600 && !ctx.noCut ? Math.max(60, PREFS.draw) : 0
  scene.fogNode = lowFog || end ? fogOf(scene, lowFog, end) : null
  mistRing(scene, end, L.wand ?? 1)
  scene.userData.bild = L.kontrast || L.saettigung ? { kontrast: L.kontrast || 1, saettigung: L.saettigung || 1 } : null // Entwicklung des Bilds je Strecke (nur Realistisch), liest post.js
  if (ps1 && !end && !ctx.noCut && scene.fog?.isFog) scene.userData.drawEnd = scene.fog.far // hinter dem Nebel nichts mehr malen
  // Kaskaden-Schatten (große Welten): drei Schattenkarten, nah scharf, fern grob. Nur WebGPU-Renderer (auch WebGL2-Ersatz).
  if (shadows && pick(PREFS.csm, false)) {
    try {
      const csm = new CSMShadowNode(sun, { cascades: 3, maxFar: 260 * sd, mode: 'practical', lightMargin: 80 })
      csm.isCSM = true; sun.shadow.shadowNode = csm; ctx.csm = csm
    } catch (e) { console.warn('Kaskaden-Schatten gehen nicht', e); ctx.csm = null }
  } else ctx.csm = null
  sonneRichtung.value.copy(ctx.sunOff).normalize(); sonneFarbe.value.copy(sun.color).multiplyScalar(sun.intensity) // Durchlicht im Laub
  lights.push(sun, sun.target, hemi)
  for (const l of lights) scene.add(l)
  ctx.sun = sun
  // Alle Materialien neu nach Rolle setzen
  scene.traverse(o => {
    if (o.isMesh && o.userData.role) {
      const old = o.material
      // userData.restyle(style) = geteiltes Material (z. B. Bau-Kit), sonst eigenes Material je Mesh
      if (o.userData.restyle) o.material = o.userData.restyle(style)
      else { o.material = makeMaterial(style, o.userData.role, o.userData.matOpts); old?.dispose?.() }
      o.castShadow = shadows && o.userData.castShadow !== false
      o.receiveShadow = shadows
    }
  })
}

export function paletteColor(style, role) { style = styleId(style); return (PALETTES[style] || PALETTES[styleBase(style)] || PALETTES.toon)[role] }
