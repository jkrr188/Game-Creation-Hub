// Kontext der Zu-Fuß-Laufzeit: ein Objekt S, das alle Module unter src/kit/foot teilen (Welt, Spieler, Gegner-Listen,
// Zufall, Zeitgeber, Ereignis-Bus) – und g, das Objekt für die Hooks der Spiele. Module hängen sich als S.<name> ein und
// rufen einander erst zur Laufzeit über S (z. B. S.ki.damageEnemy), deshalb ist die Reihenfolge beim Anlegen frei.
import * as THREE from 'three/webgpu'
import { createWorld } from '../physics.js'
import { createFx } from '../fx.js'
import { BUILD } from '../models.js'
import { WEAPONS, PLAYER, ENEMY, ZEITEN, SCHWIERIGKEIT, schrankIds } from './data.js'
import { fmat, boxGeo, setPs1Mats } from './mats.js'
import { createSfx } from './sfx.js'
import { createFootHud } from './hud.js'

// Kollisionsgruppen (Bit je Art); Abfragen nutzen (alle << 16) | Maske
export const G_WORLD = 1, G_PLAYER = 2, G_ENEMY = 4, G_HEAD = 8, G_PROP = 16, G_GLASS = 32 // Glas: blockiert Laufen, nicht Kugeln/Sicht
export const grp = member => (member << 16) | 0xffff
export const qmask = mask => (0xffff << 16) | mask
export const clamp = (v, a, b) => Math.max(a, Math.min(b, v))
export const lerp = (a, b, t) => a + (b - a) * t
export const wrap = a => Math.atan2(Math.sin(a), Math.cos(a))
export function seeded(seed) { let s = (seed * 2654435761) % 2147483647 || 1; return () => (s = (s * 16807) % 2147483647) / 2147483647 }
// Boden-Art aus Material-Schlüssel (für Schritte/Einschläge)
export function surfaceOf(key = '') {
  key = String(key)
  if (/gras|wald|moos/.test(key)) return 'gras'
  if (/erde|schlamm|sand|lehm|piste|schnee/.test(key)) return 'erde'
  if (/kies/.test(key)) return 'kies'
  if (/holz|dielen|parkett|laminat|moebel|crate|wood|teppich/.test(key)) return 'holz'
  if (/blech|metall|rost|riffel|gun/.test(key)) return 'metall'
  return 'stein'
}
// GPU-Speicher eines Teilbaums freigeben (Geometrien; Materialien nur, wenn sie dem Mesh allein gehören)
export function entsorge(o) { o?.traverse(m => { if (!m.geometry) return; if (m.userData.ownMat) m.material.dispose(); m.geometry.dispose(); if (m.isInstancedMesh) m.dispose?.() }) }

export function createKontext({ R, scene, camera, renderer, spec, audio, hud }) {
  const world = createWorld(R)
  // Tageszeit-Vorlage (world.zeit: 'tag'|'abend'|'nacht'): Himmel + Sonne + Nacht-Wert; world.sky/light ändern einzelne Werte
  const ZT = ZEITEN[spec.world?.zeit]
  const fx = createFx(scene, { camera, lichter: spec.quality === 'low' ? 1 : 3 })
  const root = new THREE.Group(); root.name = 'foot'; scene.add(root)
  const W = spec.world || {}, size = W.size || 80, half = size / 2
  const canvas = renderer.domElement, stage = canvas.parentElement || document.body
  const touch = (() => { try { return matchMedia('(pointer: coarse)').matches } catch { return false } })()
  const look = { style: spec.style || 'realistic', quality: spec.quality || 'high' }
  const seed = spec.world?.seed ?? 1
  const hooks = spec.on || {}

  setPs1Mats(true)
  const S = {
    R, world, spec, root, scene, camera, renderer, audio, hud, fx, W, size, half, canvas, stage, touch, ZT, look,
    skySpec: ZT ? { ...ZT.sky, ...spec.world?.sky } : spec.world?.sky,
    ctx: { scene, renderer, lights: [], light: ZT ? { ...ZT.light, ...spec.world?.light } : spec.world?.light, // für applyStyle
      ps1: { zeit: spec.world?.zeit, nebel: Math.max(0.1, (spec.graphics?.fog ?? 100) / 100) } }, // Stil Retro = PS1-Shooter (ps1.js)
    free: spec.rules?.mode === 'free', waves: false,
    style: () => look.style, quality: () => look.quality,
    // Zufall: rnd nur im Schritt (Simulation, gleicher Seed = gleicher Lauf), rndBild nur beim Zeichnen
    rnd: seeded(seed), rndBild: seeded(seed + 7919),
    // Listen, die mehrere Module füllen und lesen
    pl: null, curW: null, bau: null, nav: null,
    enemies: new Set(), byCol: new Map(), // Collider-Handle → { e, head }
    surfOf: new Map(),                   // Collider-Handle → Boden-Art
    coverPts: [],                        // { x, y, z, nx, nz, h } Deckungspunkte hinter Blöcken
    cars: [], carOf: new Map(),          // Autos des Viertels { x, z, yaw, hp, state } · Collider-Handle → Auto
    markers: new Map(),
    // Bild: Anteil bis zum nächsten Physikschritt, Sichtfeld und Auge des letzten Bilds, Zusätze der Bewegung (Lehnen, Rutschen)
    alpha: 1, fovNow: 70, viewEye: new THREE.Vector3(0, -1e6, 0), view: { roll: 0, offX: 0, offY: 0, fovAdd: 0 },
    stats: { schuesse: 0, treffer: 0, kopf: 0, kills: 0, schaden: 0, erlitten: 0, alarme: 0 },
    fehler: [],
    I: { mx: 0, my: 0, fire: false, aim: false, jump: false, sprint: false, crouch: false, reload: false, nade: false, use: false, lean: 0, lookX: 0, lookY: 0 }, // letzte Eingabe
    makeMat: () => new THREE.MeshBasicMaterial(),
  }
  S.pick = a => a[Math.floor(S.rnd() * a.length)]

  // Spieler- und Gegner-Werte: Standard + Spec + Schwierigkeit. Je Schritt einmal gemischt (S.frisch() verwirft), Regler wirken sofort.
  let pMix = null, eMix = null
  S.frisch = () => { pMix = eMix = null }
  S.stufe = () => SCHWIERIGKEIT[spec.rules?.difficulty] || SCHWIERIGKEIT.normal
  S.P = () => { if (!pMix) { pMix = { ...PLAYER, ...spec.player }; pMix.regen *= S.stufe().regen } return pMix }
  S.E = () => {
    if (!eMix) { const k = S.stufe(); eMix = { ...ENEMY, ...spec.enemies }; eMix.damage *= k.schaden; eMix.accuracy *= k.genau; eMix.reaction *= k.reaktion; eMix.hp *= k.hp }
    return eMix
  }
  S.loadout = () => (spec.loadout?.weapons || ['pistole', 'gewehr', 'schrotflinte', 'scharfschuetze', 'raketenwerfer', 'granate']).filter(id => WEAPONS[id])
  const pd = S.P(), sp0 = Array.isArray(pd.spawn) ? pd.spawn : [0, -half + 6]
  S.spawn = { x: sp0[0], z: sp0[1], yaw: (pd.yaw ?? 180) * Math.PI / 180 }

  // ---------- Ereignis-Bus ----------
  // call(name, …a): erst der Hook des Spiels (spec.on[name](g, …a)), dann alle Hörer aus on(name, fn) mit fn(…a).
  // Rückgabe = erster Wert, der nicht undefined ist. Ein Fehler in einem Hörer hält das Spiel nicht an.
  const bus = new Map()
  let rufe = 0, luecken = false
  S.on = (name, fn) => {
    let l = bus.get(name); if (!l) bus.set(name, l = [])
    l.push(fn)
    return () => { const i = l.indexOf(fn); if (i < 0) return; if (rufe) { l[i] = null; luecken = true } else l.splice(i, 1) }
  }
  function melde(name, e) {
    console.error('Hook', name, e); hud.toast?.('Fehler im Hook ' + name)
    if (S.fehler.length < 50) S.fehler.push({ hook: name, msg: String(e?.message || e), zeit: g.time })
  }
  S.call = (name, ...a) => {
    let out
    rufe++
    if (hooks[name]) try { out = hooks[name](g, ...a) } catch (e) { melde(name, e) }
    const l = bus.get(name)
    if (l) for (let i = 0, n = l.length; i < n; i++) {
      if (!l[i]) continue
      try { const r = l[i](...a); if (out === undefined) out = r } catch (e) { melde(name, e) }
    }
    if (!--rufe && luecken) { luecken = false; for (const k of bus.values()) for (let i = k.length - 1; i >= 0; i--) if (!k[i]) k.splice(i, 1) }
    return out
  }

  // ---------- Zeitgeber ----------
  // later = Echtzeit (nur Oberfläche, z. B. das Ende-Overlay), after = Simulationszeit (läuft mit den Schritten, steht in der Pause).
  // ende() räumt beide ab, sonst trifft ein alter Spielende-Aufruf das neue Spiel.
  const timers = new Set(), fristen = []
  let disposed = false
  S.later = (fn, ms) => { const id = setTimeout(() => { timers.delete(id); if (!disposed) fn() }, ms); timers.add(id); return id }
  S.after = (sek, fn) => { fristen.push({ t: sek, fn }) }
  S.tickZeit = dt => {
    for (let i = 0, n = fristen.length; i < n; i++) {
      const f = fristen[i]; if ((f.t -= dt) > 0) continue
      fristen.splice(i--, 1); n--
      try { f.fn() } catch (e) { melde('after', e) }
    }
  }
  S.ende = () => { disposed = true; for (const id of timers) clearTimeout(id); timers.clear(); fristen.length = 0 }

  S.sfx = createSfx(audio)
  S.fhud = createFootHud(stage, { touch, onSchrank: schrankIds(spec).length ? (a, v) => S.schrank.aktion(a, v) : null })

  function record(name, v, lower) {
    const k = `spielwerk-rekord:${spec.slug || spec.title}:${name}`
    let best = null; try { best = JSON.parse(localStorage.getItem(k)) } catch { }
    const neu = best == null || (lower ? v < best : v > best)
    if (neu) { best = v; try { localStorage.setItem(k, JSON.stringify(v)) } catch { } }
    return { best, neu }
  }

  // ---------- g: das Objekt für die Hooks der Spiele ----------
  const frei = hud.shell?.fortschritt?.frei ? key => hud.shell.fortschritt.frei(key) : null
  const g = S.g = {
    score: 0, wave: 0, combo: 1, comboT: 0, time: 0, over: false, paused: false, info: undefined,
    fx, rnd: S.rnd, THREE, build: BUILD, text: spec.text || {},
    spec, shell: hud.shell || null, hud: S.fhud, sfx: S.sfx, stats: S.stats,
    // Einsatz-Bindung: aktuelles Ziel ({ typ, pos, r }), Anspannung 0..1 (Musik), Ergebnis am Ende ({ geschafft, grund }),
    // frei(key) = Freischaltung für 'waffe:<id>' / 'aufsatz:<id>' (null = alles frei)
    ziel: null, spannung: 0, ergebnis: null, frei,
    on: S.on, after: S.after,
    get input() { return S.I },
    get schwierigkeit() { return SCHWIERIGKEIT[spec.rules?.difficulty] ? spec.rules.difficulty : 'normal' },
    toast: (t, ms = 1400) => hud.toast?.(t, ms),
    get player() { return S.pl },
    enemies: () => S.ki.liste().slice(), // lebende Gegner (ohne Begleiter), eigene Kopie
    damage: (e, n, src) => { S.frisch(); return e === S.pl ? S.bewegung.hurtPlayer(n, src) : S.cars.includes(e) ? S.autos.damageCar(e, n) : S.ki.damageEnemy(e, n, { src }) },
    spawnEnemy: (o = {}) => { S.frisch(); return S.ki.spawnEnemy(o) },
    // Straßenkampf-Szenen in das Viertel stellen (nur in aufbau, vor dem ersten Bild): szenen([{ name, x, z, yaw, … }]) → belegte Flächen
    szenen: liste => S.bau?.city ? S.bau.szenen(liste) : [],
    give: (what, n) => S.waffen.give(what, n),
    sprenge: auto => S.autos.sprenge(auto),
    add: (obj, o) => S.welt.addObject(obj, o), remove: obj => S.welt.removeObject(obj),
    addCollider: (o, opts) => S.welt.addCollider(o, opts), addBox: o => S.welt.addBox(o), cover: pts => S.coverPts.push(...pts),
    mat: (id, s) => fmat(id.startsWith('lib:') ? id : 'lib:' + id, s || look.style), boxGeo,
    get physics() { return { R, world } }, get scene() { return root },
    // Stadt/Häuser aus world.viertel / world.haeuser (Bau-Kit): city = viertel()-Ergebnis, houses = alle begehbaren haus()
    get city() { return S.bau?.city || null }, get houses() { return S.bau?.houses || [] }, get cars() { return S.cars }, get bounds() { return S.bau?.bounds || { x0: -half, x1: half, z0: -half, z1: half } },
    teleport: ({ x, y, z, yaw }) => S.bewegung.teleport(x, y, z, yaw),
    // Zielmarkierung im HUD (Raute + Text + Entfernung, am Rand wenn außer Sicht). pos = null → weg
    marker: (id, pos, o = {}) => { if (!pos) { S.markers.delete(id); S.fhud.marker?.(id, null) } else S.markers.set(id, { pos, text: o.text || '', short: o.short ?? (String(o.text || '').match(/(\d+)\s*$/)?.[1] || String(o.text || '').slice(0, 1)), color: o.color || '#ffc21a' }) },
    // Bestwert je Spiel im Browser: record('zeit', 93.2, { lower: true }) → { best, neu }
    record: (name, v, { lower = false } = {}) => record(name, v, lower),
    // Spielende mit eigenem Text (Sieg): end({ title: 'Geschafft!', text: '…' })
    end: (o = {}) => { if (g.over) return; g.over = true; fx.slowmo(0.8); S.later(() => S.zeigeEnde(0, o), 900) },
  }
  // Ende-Schirm: die Maus freigeben, sonst lassen sich „Nochmal“ und „Nächste Mission“ nicht anklicken (g.over steht schon → keine Pause)
  S.zeigeEnde = (welle, o) => { if (S.eingabe?.locked) document.exitPointerLock?.(); hud.gameOver?.(g.score, welle, o) }
  S.frei = key => !g.frei || !!g.frei(key)
  return S
}
