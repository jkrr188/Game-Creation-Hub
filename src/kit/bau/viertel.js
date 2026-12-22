// Bau-Kit: Stadtviertel. Raster aus Blöcken (leicht unregelmäßig), Asphalt mit Markierungen, Bordsteine, Gehwege,
// Zebrastreifen, Laternen, parkende Autos, Bäume, Tonnen, Bänke. Blockrand-Bebauung: geschlossene Fassaden-Hüllen
// (zusammengefasst je Material und Kachel = wenige Draw-Calls) und ein Anteil begehbarer Häuser (haus()).
import * as THREE from 'three/webgpu'
import { Batch, Colliders, seeded } from './geo.js'
import { bauMesh, licht, setzeNacht } from './mats.js'
import { krieg, kriegsluft, baumForm, flaeche } from './krieg.js'
import { batchGroup, cyl } from './moebel.js'
import { autoForm, autoFern, streifenwagen, streifenRest, KORDON } from './wagen.js'
import { haus } from './haus.js'
import { PREFS } from '../prefs.js'

const TYPEN = {
  altbau: { fass: ['putz_creme', 'putz_ocker', 'putz_rosa', 'putz_salbei', 'putz_blau', 'putz_weiss', 'putz_alt'], etagen: [4, 5], fh: 3.3, win: [1.15, 1.85], abst: 2.7, rahmen: 'rahmen_weiss', kreuz: true, gesims: true, laden: 0.55 },
  ziegel: { fass: ['ziegel_rot', 'ziegel_hell', 'ziegel_dunkel'], etagen: [3, 5], fh: 3.0, win: [1.2, 1.55], abst: 2.6, rahmen: 'rahmen_weiss', kreuz: false, gesims: true, laden: 0.3 },
  modern: { fass: ['beton', 'metall_fassade', 'betonstein', 'putz_grau', 'beton_roh'], etagen: [5, 8], fh: 3.1, win: [2.1, 1.75], abst: 3.0, rahmen: 'rahmen_anthrazit', kreuz: false, gesims: false, laden: 0.6 },
  platte: { fass: ['beton', 'putz_grau', 'putz_weiss', 'beton_roh'], etagen: [6, 8], fh: 2.8, win: [1.4, 1.45], abst: 2.9, rahmen: 'rahmen_weiss', kreuz: false, gesims: false, laden: 0.15 },
}
const AUTO_FARBEN = [0xe8e8e6, 0x1c1d20, 0x8a8e93, 0x3a4d6b, 0x6e1f1f, 0x2f4a3a, 0xc7c2b5, 0x24344d, 0x9a9da0, 0x5a3d2b, 0xd6d4cf, 0x111214]
const TONNEN = [0x2f5a3a, 0x5a5e62, 0x26466e, 0x6a4a2a, 0x2a2b2c]
const MARKISEN = [0xb03a2e, 0x2e5b3a, 0x274a6e, 0xd9b44a, 0x4a4a4a, 0x8a2a4a]

const _e = new THREE.Euler(), _q = new THREE.Quaternion(), _s = new THREE.Vector3(), _v = new THREE.Vector3()
const mat4 = (x, y, z, yaw = 0, s = 1) => new THREE.Matrix4().compose(_v.set(x, y, z), _q.setFromEuler(_e.set(0, yaw, 0)), _s.set(s, s, s))

// ---------- Straßenmöbel (Vorlagen für InstancedMesh) ----------
const VORLAGEN = {
  laterne(b) {
    cyl(b, 'mast', 0, 0, 0, 0.13, 0.5, { seg8: true }); cyl(b, 'mast', 0, 0.5, 0, 0.075, 5.6, { seg8: true })
    b.box('mast', [0, 6.0, 0.55], [0.08, 0.08, 1.2], { rotX: -0.12 })
    b.box({ all: 'mast', ny: null }, [0, 6.02, 1.15], [0.34, 0.14, 0.62])
    b.box({ ny: 'laterne_licht' }, [0, 5.945, 1.15], [0.26, 0.01, 0.5])
  },
  baum(b) { baumForm(b) },
  baum_einfach(b) { baumForm(b, { karten: 44 }) }, // Stufe Niedrig
  auto(b) { autoForm(b, 4.4, 1.8, 1.45, 0) },
  kombi(b) { autoForm(b, 4.7, 1.85, 1.5, 1) },
  klein(b) { autoForm(b, 3.7, 1.7, 1.5, 2) },
  streife(b) { streifenwagen(b, { schuss: seeded(23) }) },
  auto_schuss(b) { autoForm(b, 4.4, 1.8, 1.45, 0, { schuss: seeded(5) }) },
  kombi_schuss(b) { autoForm(b, 4.7, 1.85, 1.5, 1, { schuss: seeded(9) }) },
  klein_schuss(b) { autoForm(b, 3.7, 1.7, 1.5, 2, { schuss: seeded(14) }) },
  tonne(b) {
    b.box({ all: 'tonne', ny: null }, [0, 0.55, 0], [0.58, 1.0, 0.72]); b.box({ all: 'tonne', ny: null }, [0, 1.07, -0.02], [0.62, 0.06, 0.78])
    for (const sx of [-1, 1]) cyl(b, 'reifen', sx * 0.24, 0.1, -0.33, 0.1, 0.06, { rotZ: Math.PI / 2, seg8: true })
  },
  bank(b) {
    for (const sx of [-1, 1]) { b.box('metall_schwarz', [sx * 0.8, 0.22, 0], [0.06, 0.44, 0.5]); b.box('metall_schwarz', [sx * 0.8, 0.65, -0.24], [0.06, 0.45, 0.05], { rotX: -0.2 }) }
    for (let i = 0; i < 3; i++) b.box('holzzaun', [0, 0.45, -0.17 + i * 0.16], [1.8, 0.04, 0.13])
    for (let i = 0; i < 2; i++) b.box('holzzaun', [0, 0.62 + i * 0.16, -0.27 - i * 0.03], [1.8, 0.12, 0.035], { rotX: -0.2 })
  },
  poller(b) { cyl(b, 'mast', 0, 0, 0, 0.07, 0.9, { seg8: true }); cyl(b, 'markierung', 0, 0.7, 0, 0.072, 0.06, { seg8: true }) },
  baum_kahl(b) { baumForm(b, { kahl: true }) },
  zaun(b) {
    for (const sx of [-1, 1]) b.box('zaun', [sx * 1.25, 0.6, 0], [0.05, 1.2, 0.05])
    for (const y of [0.15, 1.1]) b.box('zaun', [0, y, 0], [2.5, 0.04, 0.04])
    for (let x = -1.15; x < 1.2; x += 0.13) b.box('zaun', [x, 0.62, 0], [0.018, 0.96, 0.018])
  },
}
// Fernformen: [Zeichner, ab Metern]
const FERN = {
  baum: [[b => baumForm(b, { karten: 44 }), 34], [b => baumForm(b, { karten: 20, gross: 1.5 }), 80]],
  baum_einfach: [[b => baumForm(b, { karten: 20, gross: 1.5 }), 45]],
  auto: [[b => autoForm(b, 4.4, 1.8, 1.45, 0), 42], [b => autoFern(b, 4.4, 1.8, 1.45, 0), 85]], kombi: [[b => autoForm(b, 4.7, 1.85, 1.5, 1), 42], [b => autoFern(b, 4.7, 1.85, 1.5, 1), 85]], klein: [[b => autoForm(b, 3.7, 1.7, 1.5, 2), 42], [b => autoFern(b, 3.7, 1.7, 1.5, 2), 85]], streife: [[b => streifenwagen(b), 42], [b => autoFern(b, 4.4, 1.8, 1.45, 0, true), 85]],
}
for (const k of ['auto', 'kombi', 'klein']) FERN[k + '_schuss'] = FERN[k]
// Marke einer Fassadenebene, gleiche Ebene = gleiches Objekt
function marke(sam, n, still, fein) {
  const k = [Math.round(n[0]), Math.round(n[1]), n[2].toFixed(1), still ? 1 : 0, fein ? 1 : 0].join(), M = (sam.marken ||= new Map())
  let m = M.get(k); if (!m) M.set(k, (m = { n, fein, ...(still || {}) })); return m
}
const MASSE = { laterne: [0.3, 6.2, 0.3], baum: [0.4, 3, 0.4], auto: [1.8, 1.45, 4.4], kombi: [1.85, 1.5, 4.7], klein: [1.7, 1.5, 3.7], tonne: [0.6, 1.1, 0.78], bank: [1.8, 0.9, 0.6], poller: [0.15, 0.9, 0.15], zaun: [2.5, 1.2, 0.08] }

// Kabine je Autoart: Anteil der Länge [vorne, hinten] (wie cabF/cabR in autoForm)
const KABINE = { auto: [0.42, -0.3], kombi: [0.28, -0.47], klein: [0.42, -0.4] }

/** Sammler für Wiederholteile: je Vorlage und Material ein InstancedMesh. */
class Inst {
  constructor() { this.list = new Map() }
  add(name, x, y, z, yaw = 0, s = 1, color) { let l = this.list.get(name); if (!l) this.list.set(name, (l = [])); l.push({ m: mat4(x, y, z, yaw, s), color }); return l.length - 1 }
  // In eine gemeinsame Sammel-Geometrie: nah die volle Form, dahinter einfachere (FERN), je nach Abstand gewählt (auswahl.js).
  // Rückgabe { vorlage: [je Stück: [[Ecke von, bis] …] im Topf auto_lack_vc] } zum Umfärben
  sammle(sam, tier, still) {
    const orte = {}
    for (const [name, items] of this.list) {
      const formen = [[VORLAGEN[name], 0], ...(FERN[name] || [])], auto = formen.length === 3 && !name.startsWith('baum'), ab = still ? (auto ? 1 : formen.length - 1) : tier === 'low' ? Math.min(1, formen.length - 1) : 0
      orte[name] = items.map(it => {
        const b = new Batch(sam); b.remap = { auto_lack: 'auto_lack_vc', tonne: 'tonne_vc' }; b.tint = it.color ?? 0xffffff; b.push(it.m)
        const e = it.m.elements, sp = [] // Autos: die mittlere Form wirft den Schatten, auf jeden Abstand
        for (let f = ab; f < formen.length; f++) {
          if (formen.length > 1 && (!still || auto)) b.seg = { x: e[12], z: e[14], von: f === ab ? 0 : formen[f][1], bis: formen[f + 1]?.[1] || 0, ...(!auto ? 0 : f === 1 && !still ? { licht: true } : { schatten: false }) }
          else b.seg = still
          const v0 = sam.buckets.get('auto_lack_vc')?.pos.length / 3 || 0
          b.grob = f > 0; formen[f][0](b)
          const v1 = sam.buckets.get('auto_lack_vc')?.pos.length / 3 || 0; if (v1 > v0) sp.push([v0, v1])
        }
        return sp
      })
    }
    return orte
  }
  build(tier, backen = false) {
    if (backen) { // reine Kulisse: alles in EINE Sammel-Geometrie (ein Draw-Call je Material statt je Vorlage × Material)
      const b = new Batch(); b.remap = { auto_lack: 'auto_lack_vc', tonne: 'tonne_vc' }
      for (const [name, items] of this.list) for (const it of items) { b.tint = it.color ?? null; b.push(it.m); VORLAGEN[name](b); b.pop() }
      b.tint = null
      return batchGroup(b, { tier, name: 'strassenmoebel' })
    }
    const g = new THREE.Group(); g.name = 'strassenmoebel'
    const col = new THREE.Color()
    for (const [name, items] of this.list) {
      const b = new Batch(); VORLAGEN[name](b)
      for (const [key, geo] of b.geometries()) {
        const im = bauMesh(key, geo, { tier, count: items.length })
        items.forEach((it, i) => { im.setMatrixAt(i, it.m); if (it.color != null && (key === 'auto_lack' || key === 'tonne')) im.setColorAt(i, col.set(it.color)) })
        im.instanceMatrix.needsUpdate = true; if (im.instanceColor) im.instanceColor.needsUpdate = true
        im.computeBoundingSphere(); im.name = `${name}:${key}`
        if (key === 'laub') im.castShadow = im.userData.castShadow = tier !== 'low'
        g.add(im)
      }
    }
    return g
  }
}

/**
 * Stadtviertel.
 * opts: seed, bloecke [nx, nz] (Standard 3×3), block [breite, tiefe] m, strasse (Fahrbahn m), gehweg (m),
 *       begehbar (Anteil 0..1 oder Liste von Grundstücks-Nummern), maxBegehbar, etagen [min, max] (überschreibt Typen),
 *       krieg (0..1: umkämpfte Stadt – Fassaden mit Schäden, Wracks, Deckung in Parklücken, Rauch und Feuer; krieg.js),
 *       unregelmaessig (0..0.5), autos (0..1), baeume (0..1), nacht (0..1), tier, x, z, lod, lichter, moebel.
 * Rückgabe: { group, colliders, spawns, doors, lights, haeuser, grundstuecke, strassen, update, setNacht, stats, bounds }
 */
export function viertel(opts = {}) {
  const seed = opts.seed ?? 1, r = seeded(seed * 97 + 11), tier = opts.tier || 'medium'
  const [nx, nz] = opts.bloecke || [3, 3], [BW, BD] = opts.block || [46, 40]
  const S = opts.strasse ?? 11, GW = opts.gehweg ?? 3.4, jit = opts.unregelmaessig ?? 0.22
  const KERB = 0.15; let X = opts.x || 0, Z = opts.z || 0
  const detail = tier === 'low' ? 'flach' : 'voll'
  const cw = Array.from({ length: nx }, () => BW * (1 + jit * (r() * 2 - 1))), rd = Array.from({ length: nz }, () => BD * (1 + jit * (r() * 2 - 1)))
  const TW = cw.reduce((a, b) => a + b, 0) + (nx + 1) * S, TD = rd.reduce((a, b) => a + b, 0) + (nz + 1) * S
  if (opts.legen) [X, Z] = opts.legen(TW, TD) // Mitte erst festlegen, wenn die (zufällige) Größe bekannt ist
  const xs = [], zs = []
  { let x = X - TW / 2 + S; for (const w of cw) { xs.push([x, x + w]); x += w + S } let z = Z - TD / 2 + S; for (const d of rd) { zs.push([z, z + d]); z += d + S } }
  const group = new THREE.Group(); group.name = 'viertel'
  const cs = new Colliders(0, 0, 0, 0)
  const inst = new Inst()
  // sammel: gemeinsame Sammel-Geometrie (stadt.js) – Straße, Häuser, Möbel, Kampfspuren und Kulisse teilen sich je Material EIN Mesh
  const sam = opts.sammel || null, neu = seg => { const b = new Batch(sam); if (sam) b.seg = seg; return b }, still = opts.backen ? { schatten: false } : null
  const street = neu({ schatten: false }), einB = sam ? neu(still) : null
  const chunks = new Map(), CH = opts.kachel ?? 3
  const chunk = (i, j) => { if (einB) return einB; const k = `${Math.floor(i / CH)},${Math.floor(j / CH)}`; let b = chunks.get(k); if (!b) chunks.set(k, (b = new Batch())); return b }
  const lamps = [], spawns = [], haeuser = [], lots = [], strassen = [], autos = []
  const sperren = opts.sperren ?? 0, rs = seeded(seed * 131 + 29), rk = seeded(seed * 173 + 41)
  setzeNacht(opts.nacht ?? 0)
  const K = opts.krieg > 0 ? krieg({ seed, k: Math.min(1, opts.krieg), tier, kulisse: !!opts.backen, sammel: sam, seg: still }) : null, KF = K && !opts.backen ? K : null // KF: mit Straße (nicht in der Kulisse)
  licht.krieg.value = K ? K.k : 0

  // ---------- Fahrbahn ----------
  street.box({ py: 'asphalt' }, [X, -0.05, Z], [TW + 2, 0.1, TD + 2])
  cs.box([X, -0.5, Z], [TW + 2, 1, TD + 2], 0, 'boden')
  const mark = (x, z, w, d) => street.box({ py: 'markierung' }, [x, 0.004, z], [w, 0.008, d])
  // Mittellinien und Zebrastreifen: senkrechte Straßen (entlang z) zwischen den Kreuzungen
  const zebra = (cx, cz, alongZ) => {
    const half = S / 2 - 0.4, n = Math.floor(half * 2 / 1.0)
    for (let k = 0; k < n; k++) { const o = -half + 0.25 + k * 1.0; alongZ ? mark(cx + o, cz, 0.5, 3.2) : mark(cx, cz + o, 3.2, 0.5) }
  }
  for (let i = 0; i <= nx; i++) {
    const cx = i === 0 ? xs[0][0] - S / 2 : i === nx ? xs[nx - 1][1] + S / 2 : (xs[i - 1][1] + xs[i][0]) / 2
    for (let j = 0; j < nz; j++) {
      const [z0, z1] = zs[j]
      strassen.push({ a: [cx, z0], b: [cx, z1], breite: S })
      for (let z = z0 + 5; z < z1 - 5; z += 9) mark(cx, z + 1.5, 0.13, 3)
      zebra(cx, z0 + 2.2, true); zebra(cx, z1 - 2.2, true)
      for (const zz of [z0 + 4.1, z1 - 4.1]) mark(cx + (zz < (z0 + z1) / 2 ? -1 : 1) * S / 4, zz, S / 2 - 0.3, 0.35) // Haltelinie
      parkReihe(cx, z0, z1, true, i, j)
    }
  }
  for (let j = 0; j <= nz; j++) {
    const cz = j === 0 ? zs[0][0] - S / 2 : j === nz ? zs[nz - 1][1] + S / 2 : (zs[j - 1][1] + zs[j][0]) / 2
    for (let i = 0; i < nx; i++) {
      const [x0, x1] = xs[i]
      strassen.push({ a: [x0, cz], b: [x1, cz], breite: S })
      for (let x = x0 + 5; x < x1 - 5; x += 9) mark(x + 1.5, cz, 3, 0.13)
      zebra(x0 + 2.2, cz, false); zebra(x1 - 2.2, cz, false)
      for (const xx of [x0 + 4.1, x1 - 4.1]) mark(xx, cz + (xx < (x0 + x1) / 2 ? 1 : -1) * S / 4, 0.35, S / 2 - 0.3)
      parkReihe(cz, x0, x1, false, i, j)
    }
  }
  // Parkende Autos am Fahrbahnrand (beidseitig), nicht an Kreuzungen
  function parkReihe(c, a0, a1, alongZ, i, j) {
    const dens = (opts.autos ?? 0.55) * Math.max(0, PREFS.deco ?? 1)
    for (const side of [-1, 1]) {
      let a = a0 + 7.5
      while (a < a1 - 9) {
        const kind = r.pick(['auto', 'auto', 'kombi', 'klein']), L = MASSE[kind][2]
        if (r() < dens) {
          const off = side * (S / 2 - 1.15), pa = a + L / 2
          const [x, z] = alongZ ? [c + off, pa] : [pa, c + off]
          const yaw = (alongZ ? 0 : Math.PI / 2) + (side > 0 ? 0 : Math.PI) + (r() - 0.5) * 0.04
          stelleAuto(kind, x, z, yaw, r.pick(AUTO_FARBEN), KF && KF.r() < 0.17 * KF.k)
        } else if (KF) { const off = side * (S / 2 - 1.15), pa = a + L / 2; KF.platz(cs, alongZ ? c + off : pa, alongZ ? pa : c + off, (alongZ ? 0 : Math.PI / 2) + (side > 0 ? 0 : Math.PI), L) }
        a += L + 1.2 + r() * 2.2
      }
    }
    // Straßensperren: quer stehende Autos mitten auf der Fahrbahn (eigener Zufall: das übrige Viertel bleibt gleich)
    if (sperren > 0) [0.34, 0.66].forEach((t, k) => {
      if (rs() > sperren) return
      const pa = a0 + (a1 - a0) * t + (rs() - 0.5) * 3, side = (k + i + j) % 2 ? 1 : -1, off = side * 0.85
      const [x, z] = alongZ ? [c + off, pa] : [pa, c + off]
      stelleAuto(rs.pick(['auto', 'kombi', 'klein']), x, z, (alongZ ? 0 : Math.PI / 2) + side * (0.75 + rs() * 0.5) + (rs() < 0.5 ? Math.PI : 0), rs.pick(AUTO_FARBEN), KF && k === (i + j) % 2, true) // im Krieg ist je Straßenstück eins von beiden ausgebrannt
    })
  }
  // Auto mit Kollision in Wagenform: Karosserie bis zur Haube (0,92 m) + Kabine – über Haube und Kofferraum kann man drüberschießen
  function stelleAuto(kind, x, z, yaw, color, wrack = false, feuer = false) {
    const [W, H, L] = MASSE[kind], k = KABINE[kind], sn = Math.sin(yaw), co = Math.cos(yaw)
    // Im Krieg: manche Limousine gehört dem KORDON (Streifenwagen, gleiche Maße), manche ist zerschossen – eigener Zufall
    const q = KF ? rk() : 1, streife = KF && kind === 'auto' && q < (feuer ? 0.42 : 0.12) * KF.k, art = streife && !wrack ? 'streife' : KF && !wrack && q > 1 - 0.34 * KF.k ? kind + '_schuss' : kind
    const a = { kind: art, x, z, yaw, w: W, l: L, h: H, wrack: !!wrack, streife, idx: wrack ? -1 : inst.add(art, x, 0, z, yaw, 1, streife ? KORDON.blau : color) }
    if (wrack) { KF.wrack(kind, x, z, yaw, W, L, H, KF.r() < (feuer ? 0.75 : 0.2)); if (streife) KF.W.at(x, 0, z, yaw, b => streifenRest(b, W, H)) }
    autos.push(a)
    cs.box([x, 0.46, z], [W, 0.92, L], yaw, 'auto').auto = a
    const cl = (k[0] - k[1]) * L * 0.84, cz = (k[0] + k[1]) / 2 * L - cl * 0.06
    cs.box([x + sn * cz, 0.92 + (H - 0.92) / 2, z + co * cz], [W - 0.22, H - 0.92, cl], yaw, 'kabine').auto = a
  }

  // ---------- Blöcke ----------
  const share = typeof opts.begehbar === 'number' ? opts.begehbar : opts.begehbar ? 0 : 0.2
  const explicit = Array.isArray(opts.begehbar) ? new Set(opts.begehbar) : null
  const maxB = opts.maxBegehbar ?? 12
  let lotIdx = 0
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) {
    const [x0, x1] = xs[i], [z0, z1] = zs[j], B = chunk(i, j), cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0
    // Gehweg-Block + Bordstein
    B.box({ py: 'gehweg', px: 'bordstein', nx: 'bordstein', pz: 'bordstein', nz: 'bordstein' }, [cx, KERB / 2, cz], [w, KERB, d])
    for (const [bx, bz, bw, bd] of [[cx, z0 + 0.1, w, 0.2], [cx, z1 - 0.1, w, 0.2], [x0 + 0.1, cz, 0.2, d - 0.4], [x1 - 0.1, cz, 0.2, d - 0.4]]) B.box({ py: 'bordstein' }, [bx, KERB + 0.003, bz], [bw, 0.006, bd])
    cs.box([cx, KERB / 2, cz], [w, KERB, d], 0, 'gehweg')
    // Poller an den Ecken
    for (const [px, pz] of [[x0, z0], [x1, z0], [x0, z1], [x1, z1]]) for (const k of [0, 1]) { const sx = px === x0 ? 1 : -1, sz = pz === z0 ? 1 : -1; inst.add('poller', px + sx * (k ? 0.5 : 2.4), KERB, pz + sz * (k ? 2.4 : 0.5)) }
    // Laternen + Bäume entlang der Bordsteinkante
    const dep = r.range(10.5, 13)
    const edge = (ax, az, bx, bz, nx_, nz_) => { // Kante von a nach b, Normale (nach außen zur Straße)
      const len = Math.hypot(bx - ax, bz - az), ux = (bx - ax) / len, uz = (bz - az) / len, yawOut = Math.atan2(nx_, nz_)
      for (let t = 9; t < len - 6; t += 24) {
        const x = ax + ux * t + nx_ * -0.55, z = az + uz * t + nz_ * -0.55
        cs.box([x, KERB + 3, z], [0.3, 6, 0.3], 0, 'mast')
        if (KF && KF.r() < 0.34) { // angefahren: schief und dunkel
          const q = KF.r; KF.W.remap = { laterne_licht: 'kunststoff' }
          KF.W.push(mat4(x, KERB, z, yawOut + (q() - 0.5) * 0.9)); KF.W.push(new THREE.Matrix4().makeRotationFromEuler(_e.set((q() - 0.35) * 0.16, 0, (q() - 0.5) * 0.2))); VORLAGEN.laterne(KF.W); KF.W.pop(); KF.W.pop(); KF.W.remap = null
          continue
        }
        inst.add('laterne', x, KERB, z, yawOut)
        lamps.push({ pos: [x + nx_ * 1.15, KERB + 5.8, z + nz_ * 1.15], color: 0xffd9a0, intensity: 1.6, distance: 18, strasse: true })
      }
      const bDens = Math.min(1, (opts.baeume ?? 0.8) * Math.max(0, PREFS.deco ?? 1))
      if (bDens > 0) for (let t = 21; t < len - 8; t += 24) {
        if (r() > bDens) continue
        const x = ax + ux * t + nx_ * -1.25, z = az + uz * t + nz_ * -1.25, s = 0.85 + r() * 0.35
        inst.add(K && K.r() < 0.4 * K.k ? 'baum_kahl' : tier === 'low' ? 'baum_einfach' : 'baum', x, KERB, z, r() * 6.28, s); cs.box([x, KERB + 1.5, z], [0.4, 3, 0.4], 0, 'baum')
        B.box({ py: 'erde' }, [x, KERB + 0.004, z], [1.3, 0.008, 1.3])
      }
      // Bank oder Tonnen ab und zu
      for (let t = 15; t < len - 10; t += 31) { const x = ax + ux * t + nx_ * -(GW - 0.6), z = az + uz * t + nz_ * -(GW - 0.6); if (r() < 0.35) { inst.add('bank', x, KERB, z, yawOut); cs.box([x, KERB + 0.45, z], [1.8, 0.9, 0.6], yawOut, 'moebel') } }
    }
    edge(x0, z1, x1, z1, 0, 1); edge(x1, z0, x0, z0, 0, -1); edge(x1, z1, x1, z0, 1, 0); edge(x0, z0, x0, z1, -1, 0)
    // Hof (Gras) innerhalb der Bebauung
    const ix0 = x0 + GW, ix1 = x1 - GW, iz0 = z0 + GW, iz1 = z1 - GW
    const hx0 = ix0 + dep, hx1 = ix1 - dep, hz0 = iz0 + dep, hz1 = iz1 - dep
    if (hx1 - hx0 > 2 && hz1 - hz0 > 2) {
      B.box({ py: 'gras' }, [(hx0 + hx1) / 2, KERB + 0.006, (hz0 + hz1) / 2], [hx1 - hx0 + 0.6, 0.012, hz1 - hz0 + 0.6])
      for (let k = 0; k < 3; k++) if (r() < 0.75) { const x = r.range(hx0 + 2, hx1 - 2), z = r.range(hz0 + 2, hz1 - 2), s = 0.9 + r() * 0.5; inst.add(tier === 'low' ? 'baum_einfach' : 'baum', x, KERB, z, r() * 6.28, s); cs.box([x, KERB + 1.5, z], [0.4, 3, 0.4], 0, 'baum') }
      for (let k = 0; k < 3; k++) { const x = hx0 + 1 + k * 0.75, z = hz1 - 0.6; inst.add('tonne', x, KERB, z, Math.PI, 1, r.pick(TONNEN)) }
      cs.box([hx0 + 1.75, KERB + 0.55, hz1 - 0.6], [2.4, 1.1, 0.8], 0, 'tonne')
    }
    // Grundstücke an den vier Seiten
    const seiten = [
      { len: ix1 - ix0, o: [ix0, iz1], u: [1, 0], yaw: 0, ecke: true },        // Süd (+z)
      { len: ix1 - ix0, o: [ix1, iz0], u: [-1, 0], yaw: Math.PI, ecke: true },  // Nord (−z)
      { len: iz1 - iz0 - 2 * dep, o: [ix1, iz1 - dep], u: [0, -1], yaw: Math.PI / 2, ecke: false },   // Ost (+x)
      { len: iz1 - iz0 - 2 * dep, o: [ix0, iz0 + dep], u: [0, 1], yaw: -Math.PI / 2, ecke: false },   // West (−x)
    ]
    for (const sd of seiten) {
      if (sd.len < 6) continue
      // Breiten verteilen
      const ws = []; let rest = sd.len
      while (rest > 0) { let lw = r.range(8, 16); if (rest - lw < 8) lw = rest; ws.push(lw); rest -= lw }
      // Durchfahrt (Lücke) auf Ost/West ab und zu
      let gapAt = !sd.ecke && ws.length > 2 && r() < 0.35 ? r.int(1, ws.length - 2) : -1
      let a = 0
      ws.forEach((lw, k) => {
        const isGap = k === gapAt
        const mid = a + lw / 2
        const cxl = sd.o[0] + sd.u[0] * mid - Math.sin(sd.yaw) * dep / 2, czl = sd.o[1] + sd.u[1] * mid - Math.cos(sd.yaw) * dep / 2
        a += lw
        if (isGap) { // Hofeinfahrt mit Tor
          const gx = sd.o[0] + sd.u[0] * mid - Math.sin(sd.yaw) * 0.4, gz = sd.o[1] + sd.u[1] * mid - Math.cos(sd.yaw) * 0.4
          for (const o of [-1, 1]) if (lw > 6) { const px = gx + sd.u[0] * o * (lw / 2 - 1.3), pz = gz + sd.u[1] * o * (lw / 2 - 1.3); inst.add('zaun', px, KERB, pz, sd.yaw); cs.box([px, KERB + 0.6, pz], [2.5, 1.2, 0.1], sd.yaw, 'zaun') }
          spawns.push({ pos: [gx, KERB + 0.05, gz], yaw: sd.yaw + Math.PI, art: 'hof' })
          return
        }
        const exL = (sd.ecke && k === 0) || (gapAt >= 0 && k - 1 === gapAt), exR = (sd.ecke && k === ws.length - 1) || (gapAt >= 0 && k + 1 === gapAt)
        const lot = { idx: lotIdx++, x: cxl, z: czl, yaw: sd.yaw, w: lw, d: dep, exL, exR, block: [i, j] }
        const ruine = K && K.ruine()
        lots.push(lot)
        const want = explicit ? explicit.has(lot.idx) : r() < share
        if (want && haeuser.length < maxB && lw >= 9.4 && dep >= 10 && !exL && !exR) {
          const h = haus({ seed: seed * 1000 + lot.idx, w: lw - 0.02, d: dep, etagen: Math.min(3, opts.etagenHaus ?? r.int(2, 3)), x: cxl, y: KERB, sockel: 0.02, z: czl, yaw: sd.yaw, tier, seiten: false, aussen: B, lichter: 0, dach: r() < 0.75 ? 'flach' : 'sattel', moebel: opts.moebel, lod: opts.lod ?? 40, tueren: opts.tueren })
          lot.haus = h; haeuser.push(h); group.add(h.group)
          for (const c of h.colliders) cs.list.push(c)
          spawns.push(...h.spawns.map(s => ({ ...s, art: 'haus', haus: haeuser.length - 1 })))
        } else {
          huelle(B, lot, ruine)
          if (ruine && KF) KF.W.at(cxl, KERB, czl, sd.yaw, b => KF.fuss(b, lw, dep / 2 + 0.1, GW - 0.5, cs))
        }
        // Gehweg-Spawn vor jedem Grundstück
        const fx = cxl + Math.sin(sd.yaw) * (dep / 2 + GW / 2), fz = czl + Math.cos(sd.yaw) * (dep / 2 + GW / 2)
        if (k % 2 === 0) spawns.push({ pos: [fx, KERB + 0.05, fz], yaw: sd.yaw, art: 'gehweg' })
        // Tonnen vor manchen Häusern
        if (r() < 0.25) { const tx = cxl + Math.sin(sd.yaw) * (dep / 2 + 0.55) + Math.cos(sd.yaw) * (lw / 2 - 1.2), tz = czl + Math.cos(sd.yaw) * (dep / 2 + 0.55) - Math.sin(sd.yaw) * (lw / 2 - 1.2); inst.add('tonne', tx, KERB, tz, sd.yaw, 1, r.pick(TONNEN)); cs.box([tx, KERB + 0.55, tz], [0.7, 1.1, 0.8], sd.yaw, 'tonne') }
      })
    }
  }

  // ---------- Fassaden-Hülle (geschlossen) ----------
  function huelle(B, lot, ruine = false) {
    const typ = TYPEN[r.pick(['altbau', 'altbau', 'ziegel', 'modern', 'platte'])]
    const fass = r.pick(typ.fass)
    const [e0, e1] = opts.etagen || typ.etagen
    const n = r.int(e0, e1), fh = typ.fh, laden = r() < typ.laden, eg = laden ? 4.0 : fh + 0.3
    const Ht = eg + (n - 1) * fh, w = lot.w - 0.02, d = lot.d
    lot.huelle = { etagen: n, hoehe: Ht, fassade: fass }
    const M = new THREE.Matrix4().makeRotationY(lot.yaw).setPosition(lot.x, KERB, lot.z)
    B.push(M)
    const ww = Math.min(typ.win[0], w / 3), wh = typ.win[1]
    const cols = Math.max(1, Math.floor((w - 1.2) / typ.abst)), us = Array.from({ length: cols }, (_, k) => -w / 2 + w * (k + 0.5) / cols)
    const rows = []
    for (let e = 1; e < n; e++) { const y0 = eg + (e - 1) * fh + 0.9; rows.push([y0, y0 + wh]) }
    const glas = () => { const q = r(); return q < 0.28 ? 'glas_licht' : q < 0.38 ? 'glas_hell' : q < 0.7 ? 'glas_tag' : 'glas_dunkel' }
    const sockel = r() < 0.6 ? 'sockel' : fass
    // Vorne: EG (Laden oder Eingang) + Fensterreihen
    face(B, 0, d / 2, 0, w, Ht, fass, { us, rows, ww, glas, rahmen: typ.rahmen, kreuz: typ.kreuz, eg: { laden, h: eg, sockel }, voll: detail === 'voll', typ, front: true })
    // Hinten (Hof): einfache Fenster
    face(B, 0, -d / 2, Math.PI, w, Ht, fass, { us, rows: [[eg - fh + 0.9 + 0.3, eg - fh + 0.9 + 0.3 + wh], ...rows], ww, glas, rahmen: typ.rahmen, voll: false })
    // Seiten: Fenster nur, wenn frei (Ecke/Durchfahrt), sonst Brandwand
    const sideRows = [[1.0, 1.0 + wh], ...rows]
    const sus = Array.from({ length: Math.max(1, Math.floor((d - 1.5) / typ.abst)) }, (_, k, a) => -d / 2 + d * (k + 0.5) / Math.max(1, Math.floor((d - 1.5) / typ.abst)))
    face(B, w / 2, 0, Math.PI / 2, d, Ht, fass, lot.exR ? { us: sus, rows: sideRows, ww: Math.min(ww, 1.3), glas, rahmen: typ.rahmen, voll: detail === 'voll', kreuz: typ.kreuz, typ } : null)
    face(B, -w / 2, 0, -Math.PI / 2, d, Ht, fass, lot.exL ? { us: sus, rows: sideRows, ww: Math.min(ww, 1.3), glas, rahmen: typ.rahmen, voll: detail === 'voll', kreuz: typ.kreuz, typ } : null)
    // Gesimse
    if (typ.gesims) for (let e = 1; e < n; e++) { const y = eg + (e - 1) * fh; B.box({ all: fass === 'putz_weiss' ? 'putz_grau' : 'putz_weiss', nz: null }, [0, y - 0.05, d / 2 + 0.05], [w, 0.16, 0.1]) }
    B.box({ all: typ.gesims ? 'putz_weiss' : fass, nz: null }, [0, Ht - 0.15, d / 2 + 0.08], [w + 0.04, 0.3, 0.16])
    // Dach + Attika + Kleinkram
    B.box({ py: 'flachdach' }, [0, Ht - 0.1, 0], [w, 0.2, d])
    const at = 0.7
    if (ruine) K.krone(B, w, d, Ht, fass)
    else {
    B.box({ all: fass, py: 'blech', nz: null }, [0, Ht + at / 2, d / 2 - 0.15], [w, at, 0.3]); B.box({ all: fass, py: 'blech', pz: null }, [0, Ht + at / 2, -d / 2 + 0.15], [w, at, 0.3])
    for (const sx of [-1, 1]) B.box({ all: fass, py: 'blech' }, [sx * (w / 2 - 0.15), Ht + at / 2, 0], [0.3, at, d - 0.6])
    }
    if (r() < 0.8) B.box('blech', [r.range(-w / 4, w / 4), Ht + 0.5, r.range(-d / 4, d / 4)], [r.range(1, 2.2), 1.0, r.range(0.8, 1.6)])
    if (r() < 0.5) B.box('ziegel_dunkel', [r.range(-w / 3, w / 3), Ht + 0.8, -d / 4], [0.6, 1.6, 0.6])
    B.pop()
    cs.place(lot.x, KERB, lot.z, lot.yaw); cs.box([0, Ht / 2, 0], [w, Ht, d], 0, 'gebaeude'); cs.place(0, 0, 0, 0)
  }

  /** Fassade: Wandfläche (lokal: x entlang, +z nach außen) mit Fenstern; voll = Laibungen + Rahmen + Bank. */
  function face(B, fx, fz, yaw, L, Ht, fass, o) {
    const vor = B.seg
    B.at(fx, 0, fz, yaw, b => {
      const e = b.m.elements, n0 = [e[8], e[10], e[8] * e[12] + e[10] * e[14]] // Fassadenebene: Normale und Abstand
      if (opts.blick) { const R = opts.blick; if ([R.x0, R.x1].every(x => [R.z0, R.z1].every(z => x * n0[0] + z * n0[1] < n0[2]))) return } // Kulisse: diese Seite sieht man nie
      if (sam) b.seg = marke(sam, n0, still, false)
      const q = (key, x0, y0, x1, y1, z = 0) => { if (x1 - x0 > 0.002 && y1 - y0 > 0.002) b.box({ pz: key }, [(x0 + x1) / 2, (y0 + y1) / 2, z], [x1 - x0, y1 - y0, 0.0001]) }
      if (!o) { q(fass, -L / 2, 0, L / 2, Ht); return }
      const holes = [] // [x0,y0,x1,y1,art]
      const eg = o.eg
      if (eg) {
        if (eg.laden) { // Schaufenster über fast die ganze Breite, Tür in der Mitte
          const dw = 1.2, sw = (L - 1.0 - dw) / 2
          holes.push([-L / 2 + 0.5, 0.45, -dw / 2 - 0.1, eg.h - 0.75, 'schau'], [dw / 2 + 0.1, 0.45, L / 2 - 0.5, eg.h - 0.75, 'schau'], [-dw / 2, 0, dw / 2, 2.4, 'tuer'])
          void sw
        } else {
          holes.push([-0.6, 0, 0.6, 2.35, 'tuer'])
          for (const u of o.us) if (Math.abs(u) > 1.6) holes.push([u - o.ww / 2, 1.1, u + o.ww / 2, 1.1 + 1.5, 'fenster'])
        }
      }
      for (const [y0, y1] of o.rows) for (const u of o.us) holes.push([u - o.ww / 2, y0, u + o.ww / 2, y1, 'fenster'])
      // Wandfläche um die Löcher herum: horizontale Streifen + Pfeiler je Zeile
      const ys = [...new Set(holes.flatMap(h => [h[1], h[3]]).concat([0, Ht]))].sort((a, b) => a - b)
      for (let k = 0; k < ys.length - 1; k++) {
        const ya = ys[k], yb = ys[k + 1], inRow = holes.filter(h => h[1] < yb - 1e-4 && h[3] > ya + 1e-4).sort((p, s) => p[0] - s[0])
        let x = -L / 2
        for (const h of inRow) { q(fass, x, ya, h[0], yb); x = h[2] }
        q(fass, x, ya, L / 2, yb)
      }
      if (eg) { // Sockel unten, an Türen unterbrochen
        let x = -L / 2
        for (const h of holes.filter(h => h[1] < 0.5).sort((p, s) => p[0] - s[0])) { if (h[0] - x > 0.01) b.box({ pz: eg.sockel, py: eg.sockel, px: eg.sockel, nx: eg.sockel }, [(x + h[0]) / 2, 0.25, 0.02], [h[0] - x, 0.5, 0.04]); x = h[2] }
        if (L / 2 - x > 0.01) b.box({ pz: eg.sockel, py: eg.sockel, px: eg.sockel, nx: eg.sockel }, [(x + L / 2) / 2, 0.25, 0.02], [L / 2 - x, 0.5, 0.04])
      }
      // Öffnungen
      for (const [x0, y0, x1, y1, art] of holes) {
        const w = x1 - x0, h = y1 - y0, xm = (x0 + x1) / 2, ym = (y0 + y1) / 2
        const dz = o.voll ? (art === 'schau' ? 0.2 : 0.16) : 0
        if (o.voll) { // Laibungen
          b.box({ px: fass }, [x0 + 0.0005, ym, -dz / 2], [0.001, h, dz]); b.box({ nx: fass }, [x1 - 0.0005, ym, -dz / 2], [0.001, h, dz])
          b.box({ ny: fass }, [xm, y1 - 0.0005, -dz / 2], [w, 0.001, dz]); b.box({ py: art === 'fenster' ? 'fensterbank' : fass }, [xm, y0 + 0.0005, -dz / 2], [w, 0.001, dz])
        }
        let zustand = null
        if (K && art !== 'tuer') {
          zustand = art === 'schau' ? K.laden() : K.fenster(y0 < 2.4)
          if (zustand === 'heil') zustand = null
          else { const roh = K.oeffnung(b, zustand, x0, y0, x1, y1, dz, { laden: art === 'schau' }); if (art === 'fenster' && !roh && !o.voll) q(o.rahmen, x0 - 0.05, y0 - 0.05, x1 + 0.05, y0, 0.002); if (roh) zustand = 'roh' }
        }
        if (art === 'tuer') {
          q('haustuer', x0, y0, x1, y1, -dz - 0.001)
          q('glas_dunkel', xm - w * 0.3, y0 + h * 0.3, xm + w * 0.3, y0 + h * 0.85, -dz + 0.01)
          b.box('griff', [x1 - 0.15, 1.05, -dz + 0.03], [0.03, 0.4, 0.03])
          if (o.voll) { b.box('metall_schwarz', [xm, y1 + 0.25, 0.5], [w + 0.8, 0.06, 1.0]); b.box('lampe', [x1 + 0.3, y1 - 0.2, 0.05], [0.1, 0.2, 0.1]) }
          continue
        }
        let gk = art === 'schau' ? 'schaufenster' : o.glas()
        if (K && !zustand) gk = K.glas(gk)
        if (gk === 'glas_zimmer') { const i = K.r.int(0, 3), u = i % 2 / 2, v = (i >> 1) / 2; flaeche(b, gk, [[x0, y0, -dz], [x1, y0, -dz], [x1, y1, -dz], [x0, y1, -dz]], { n: [0, 0, 1], uvs: [[u, v], [u + 0.5, v], [u + 0.5, v + 0.5], [u, v + 0.5]] }) }
        else if (!zustand) q(gk, x0, y0, x1, y1, -dz)
        const fr = 0.06, fz = -dz + 0.02
        if (zustand === 'roh') { /* ausgebrannt oder Rolltor: kein Rahmen mehr */ } else if (o.voll || art === 'schau') {
          const R = o.rahmen // nur sichtbare Seiten: vorne + zur Scheibe hin
          b.box({ pz: R, py: R }, [xm, y0 + fr / 2, fz], [w, fr, 0.05]); b.box({ pz: R, ny: R }, [xm, y1 - fr / 2, fz], [w, fr, 0.05])
          b.box({ pz: R, px: R }, [x0 + fr / 2, ym, fz], [fr, h - 2 * fr, 0.05]); b.box({ pz: R, nx: R }, [x1 - fr / 2, ym, fz], [fr, h - 2 * fr, 0.05])
          if (o.kreuz || w > 1.6) b.box({ pz: R, px: R, nx: R }, [xm, ym, fz], [fr * 0.8, h - 2 * fr, 0.045])
          if (o.kreuz && art === 'fenster') b.box({ pz: R, py: R, ny: R }, [xm, y0 + h * 0.68, fz], [w - 2 * fr, fr * 0.8, 0.045])
        } else q(o.rahmen, x0 - 0.05, y0 - 0.05, x1 + 0.05, y0, 0.002)
        if (art === 'fenster') b.box({ pz: 'fensterbank', py: 'fensterbank', ny: o.voll ? 'fensterbank' : null }, [xm, y0 - 0.03, 0.04], [w + 0.1, 0.05, 0.1])
        if (art === 'schau') { // Markise + Schild
          const mc = r.pick(MARKISEN)
          if (K && K.r() < 0.6) { if (K.reich) K.tuch(b, xm + (K.r() - 0.5) * w * 0.4, y1 + 0.42, 0.12, w * 0.45, 0.9 + K.r() * 0.7, mc, 0.5); continue } // zerfetzt
          b.box({ py: 'markise', ny: 'markise', pz: 'markise', px: 'markise', nx: 'markise' }, [xm, y1 + 0.35, 0.75], [w + 0.2, 0.05, 1.5], { rotX: 0.32, color: mc })
          b.box({ pz: 'markise' }, [xm, y1 + 0.02, 1.47], [w + 0.2, 0.25, 0.02], { color: mc })
        }
      }
      if (eg?.laden) { const sc = r.pick(MARKISEN); b.box({ pz: 'schild', py: 'schild', ny: 'schild' }, [0, eg.h - 0.35, 0.08], [Math.min(L - 1, 5), 0.45, 0.12], { color: sc }) }
      if (K && o.voll && o.typ) { if (sam) b.seg = marke(sam, n0, still, true) }
      if (K && o.voll && o.typ) K.wand(b, L, Ht, holes, { typ: o.typ, fass, us: o.us, rows: o.rows, front: !!o.front, eg })
    })
    B.seg = vor
  }

  // ---------- Kampfspuren auf der Straße, Rauch, Feuer ----------
  const bounds = { x0: X - TW / 2, x1: X + TW / 2, z0: Z - TD / 2, z1: Z + TD / 2 }
  if (KF) {
    for (const s of strassen) { const laengs = s.a[0] === s.b[0]; KF.strasse(laengs ? s.a[0] : s.a[1], laengs ? s.a[1] : s.a[0], laengs ? s.b[1] : s.b[0], laengs, S, GW, cs) }
    KF.horizont(bounds)
    if (!sam) group.add(batchGroup(KF.W, { tier, name: 'krieg' }))
    group.add(kriegsluft({ rauch: KF.rauch, feuer: KF.feuer, asche: tier === 'low' ? 0 : 320 }))
  }
  const feuerLicht = !KF && !opts.sammel ? [] : (KF?.feuer || []).filter(f => f.licht).map(f => ({ pos: [f.x, f.y + 0.9, f.z], color: 0xff8238, distance: 17, feuer: f.s * 40 }))

  // ---------- Meshes ----------
  if (!sam) { const sg = batchGroup(street, { tier, name: 'strasse' }); for (const m of sg.children) { m.castShadow = m.userData.castShadow = false } group.add(sg) }
  if (!sam) for (const [k, b] of chunks) { const g = batchGroup(b, { tier, name: 'kachel ' + k }); group.add(g) }
  const moebelG = sam ? inst.sammle(sam, tier, still) : inst.build(tier, !!opts.backen); if (!sam) group.add(moebelG)
  // Auto umfärben (z. B. ausgebrannt): alle Lack-Instanzen dieses Wagens
  const autoC = new THREE.Color()
  function autoFarbe(a, color) {
    if (a.idx < 0) return
    if (sam) { // im gemeinsamen Mesh: die Ecken dieses Wagens umfärben (Nah- und Fernform)
      const m = sam.gruppe?.children.find(m => m.userData.bauKey === 'auto_lack_vc'), at = m?.geometry.attributes.color; if (!at) return
      autoC.set(color); for (const [v0, v1] of moebelG[a.kind]?.[a.idx] || []) { for (let v = v0; v < v1; v++) at.setXYZ(v, autoC.r, autoC.g, autoC.b); at.addUpdateRange(v0 * 3, (v1 - v0) * 3) }
      at.needsUpdate = true; return
    }
    for (const m of moebelG.children) if (m.isInstancedMesh && m.name === `${a.kind}:auto_lack`) { m.setColorAt(a.idx, autoC.set(color)); m.instanceColor.needsUpdate = true }
  }
  // Lichter: feste Anzahl echter Punktlichter, wandern zu den nächsten Lampen (innen beim Spieler, nachts Laternen)
  const nPool = opts.lichter ?? (tier === 'ultra' || tier === 'kino' ? 6 : tier === 'high' ? 4 : 0)
  const pool = []
  for (let k = 0; k < nPool; k++) { const pl = new THREE.PointLight(0xffdcb0, 0, 8, 2); pool.push(pl); group.add(pl) }
  const lights = [...haeuser.flatMap(h => h.lights), ...lamps]
  const doors = haeuser.flatMap(h => h.doors)
  let tAcc = 1, fremd = false
  const zu = pool.map(() => null), hell = pool.map(() => 0) // Licht je Platz im Pool, Einblenden 0..1
  function update(dt = 1 / 60, player, andere) {
    if (!opts.backen) licht.zeit.value += dt // Wind, Rauch, Feuer
    // Spieler in einem Haus (oder in einem fremden, fremdDrinnen): andere Innenleben nur ganz nah
    const inH = haeuser.find(h => h.inside) || (fremd ? true : null)
    for (const h of haeuser) h.lodNah = inH && inH !== h ? 12 : null
    for (const h of haeuser) h.update(dt, player, andere && h.radius ? andere.filter(p => Math.hypot(h.group.position.x - (p.x ?? p[0]), h.group.position.z - (p.z ?? p[2])) < h.radius + 3) : null)
    if (!player || !pool.length) return
    // Feuer flackert, neue Lichter blenden kurz ein; welche Lampe welches echte Licht bekommt, wird viermal je Sekunde neu verteilt
    for (let k = 0; k < pool.length; k++) {
      const l = zu[k]; if (!l) { pool[k].intensity = 0; continue }
      hell[k] = Math.min(1, hell[k] + dt * 3)
      const t = licht.zeit.value * 9 + (l.feuer || 0)
      if (l.flut) { pool[k].intensity = hell[k] * 150 * (l.k || 1) * Math.max(0.05, licht.nacht); continue } // Flutlicht des KORDON
      if (l.blink) { const f = licht.zeit.value * 2.1 % 1; pool[k].color.set(f < 0.5 ? 0x4f86ff : 0xffa030); pool[k].intensity = hell[k] * 46 * (0.25 + (licht.zeit.value * 8.4 % 1 > 0.5 ? 0.75 : 0)) * (0.3 + 0.7 * licht.nacht); continue }
      pool[k].intensity = hell[k] * (l.kerze ? 5 + Math.sin(t) + Math.sin(t * 2.3) * 0.7 : l.feuer != null ? 34 + 9 * Math.sin(t) + 7 * Math.sin(t * 2.3 + 1) + 5 * Math.sin(t * 5.1) : l.strasse ? l.intensity * (K ? 60 : 12) * licht.nacht : l.intensity * 4)
    }
    tAcc += dt; if (tAcc < 0.25) return; tAcc = 0
    const px = player.x ?? player[0], py = player.y ?? player[1], pz = player.z ?? player[2]
    const cand = []
    for (const h of haeuser) if (h.inside || Math.hypot(h.group.position.x - px, h.group.position.z - pz) < h.radius + 6) cand.push(...h.lights)
    if (licht.nacht > 0.3) cand.push(...lamps)
    for (const f of feuerLicht) if ((f.pos[0] - px) ** 2 + (f.pos[2] - pz) ** 2 < 2500) cand.push(f)
    cand.sort((a, b) => ((a.pos[0] - px) ** 2 + ((a.pos[1] - py) * 3) ** 2 + (a.pos[2] - pz) ** 2) - ((b.pos[0] - px) ** 2 + ((b.pos[1] - py) * 3) ** 2 + (b.pos[2] - pz) ** 2))
    if (cand.length > pool.length) cand.length = pool.length
    // Wer schon leuchtet, behält seinen Platz (sonst springt das Licht beim Laufen)
    for (let k = 0; k < pool.length; k++) if (zu[k] && !cand.includes(zu[k])) zu[k] = null
    for (const l of cand) {
      if (zu.includes(l)) continue
      let k = 0; while (zu[k]) k++
      zu[k] = l; hell[k] = 0
      pool[k].position.set(l.pos[0], l.pos[1] - (l.feuer != null ? 0 : 0.15), l.pos[2]); pool[k].distance = l.distance; pool[k].color.set(l.color)
    }
  }
  let meshes = 0, tris = 0
  group.traverse(o => { if (o.isMesh && !o.parent?.name?.startsWith('innen') && !o.parent?.name?.startsWith('fern')) { meshes++; tris += (o.geometry.index ? o.geometry.index.count : o.geometry.attributes.position.count) / 3 * (o.count || 1) } })
  return {
    kerb: KERB, group, colliders: cs.list, spawns, doors, lights, haeuser, grundstuecke: lots, strassen, autos, autoFarbe, update, lichtPool: pool, lichtDazu(l) { feuerLicht.push(...l) }, // lichtDazu: weitere Lichter { pos, color, distance, feuer | flut | blink } für den Pool
     hindernisse: KF?.hindernisse || [], // hindernisse: Deckung in Parklücken { x, z, yaw, w, l }
    setNacht: setzeNacht,
    get fremdDrinnen() { return fremd }, set fremdDrinnen(v) { fremd = !!v },
    /** Nächste Tür ≤ max m (für Taste E) */
    tuerBei(p, max = 2) { let best = null, bd = max; for (const h of haeuser) { const d = h.tuerBei(p, bd); if (d) { best = d; bd = Math.hypot(d.center[0] - (p.x ?? p[0]), d.center[2] - (p.z ?? p[2])) } } return best },
    bounds,
    stats: { meshesAussen: meshes, dreieckeAussen: Math.round(tris), begehbar: haeuser.length, huellen: lots.filter(l => !l.haus).length, kacheln: chunks.size },
  }
}
