// Mission 3 „Zwei Zünder“: Der KORDON will Straßen sprengen, damit ihm niemand folgt. Zwei Sprengsätze in Parallelstraßen binnen vier Minuten entschärfen (je E 4 s halten, die
// Reihenfolge ist frei). Einer klebt an einem Auto auf der Fahrbahn, einer liegt auf einer Betonsperre. Ein Treffer
// bricht das Entschärfen ab. Nach dem ersten Zünder rücken zwei Trupps aus den Seitenstraßen an. Läuft die Uhr ab,
// geht hoch, was noch scharf ist. Anderer Stadtteil (seed 7) bei Tag und Regen.
import { kampfstrasse, posten, sperre, frei, staerke, szenen, arme, hauswand } from '../orte.js'

const LAGE = new WeakMap() // g → { zeit, blink, an, aus, teile, bomben: [{ id, pos, mitte, auto, hp, lampe, scharf }] }
const FRIST = 240 // Sekunden für beide Zünder zusammen
const MAX = 12 // so viele Gegner höchstens gleichzeitig
const ROT = 0xff3b2a,
  GRUEN = 0x53e08a

// Truppgröße n, aber nach Regler und Schwierigkeit nie mehr als max Köpfe (für posten und staerke)
const kappe = (g, M, n, max) => Math.min(n, (max + 0.49) / (M.stufe.anzahl * staerke(g, 1)))

// Zünder als kleines Kästchen mit Lampe: rot blinkend = scharf, grün = entschärft. yaw in Grad, Lampe zeigt nach +z.
function zuender(g, L, x, y, z, yaw) {
  const T = g.THREE
  if (!T?.BoxGeometry || !g.add) return null
  L.teile ||= {
    kasten: new T.BoxGeometry(0.36, 0.22, 0.16),
    licht: new T.BoxGeometry(0.09, 0.09, 0.04),
    dunkel: new T.MeshStandardMaterial({ color: 0x25282b, roughness: 0.75, metalness: 0.2 }),
    lampen: [],
  }
  const farbe = new T.MeshBasicMaterial({ color: ROT })
  L.teile.lampen.push(farbe)
  const gruppe = new T.Group(),
    lampe = new T.Mesh(L.teile.licht, farbe)
  lampe.position.set(0.1, 0.04, 0.085)
  gruppe.add(new T.Mesh(L.teile.kasten, L.teile.dunkel), lampe)
  gruppe.name = 'zuender'
  g.add(gruppe, { x, y, z, yaw })
  return lampe
}

// Sprengsatz 1: an der Seite eines Autos mitten auf der Kampfstraße (ersatzweise am nächsten Auto überhaupt)
function amAuto(g, L, str, zm) {
  let auto = null,
    best = 90
  for (const c of g.cars || []) {
    if (c.state !== 'heil') continue
    const d = Math.abs(c.z - zm) + (Math.abs(c.x - str.x) > 2.5 ? 30 : 0) + Math.abs(c.x - str.x)
    if (d < best) {
      best = d
      auto = c
    }
  }
  if (!auto) return null
  // Seite zur Straßenmitte hin, sofern man dort stehen kann
  const nx = Math.cos(auto.yaw),
    nz = -Math.sin(auto.yaw),
    steh = (s) => ({ x: auto.x + nx * s * (auto.w / 2 + 0.9), z: auto.z + nz * s * (auto.w / 2 + 0.9) })
  let s = (str.x - auto.x) * nx >= 0 ? 1 : -1
  if (!frei(g, steh(s).x, steh(s).z, 0.3) && frei(g, steh(-s).x, steh(-s).z, 0.3)) s = -s
  const k = auto.w / 2 + 0.06
  const lampe = zuender(
    g,
    L,
    auto.x + nx * s * k,
    0.74,
    auto.z + nz * s * k,
    (Math.atan2(nx * s, nz * s) * 180) / Math.PI,
  )
  const hp = auto.hp
  auto.hp = 1e6 // der Zünder-Wagen hält Beschuss aus: hoch geht er nur über die Uhr
  return { id: 'auto', pos: steh(s), mitte: { x: auto.x, z: auto.z }, auto, hp, lampe, scharf: true }
}

// Sprengsatz auf einer Betonsperre quer über die Straße x, möglichst bei z
function anSperre(g, L, id, x, z0) {
  let z = z0
  for (const ab of [0, 4, -4, 8, -8, 12, -12, 16]) {
    z = z0 + ab
    if (sperre(g, x, z)) break
    if (ab === 16) g.addBox({ x, z, w: 2.4, h: 1.05, d: 0.5, mat: 'lib:beton_glatt', form: 'betonsperre' }) // nirgends Platz: sie steht trotzdem
  }
  // zwei Sperren als Deckung auf dem Weg dorthin
  sperre(g, x - 2.6, z + 9, 8)
  sperre(g, x + 2.4, z - 9, -6)
  return {
    id,
    pos: { x, z: z + 0.9 },
    mitte: { x, z },
    auto: null,
    hp: 0,
    lampe: zuender(g, L, x, 1.16, z, 0),
    scharf: true,
  }
}

// Zwei Trupps aus den Querstraßen nördlich und südlich des Zünders, der noch scharf ist
function flanke(g, M, ziel) {
  const zs = [...new Set((g.city?.strassen || []).filter((s) => s.a[1] === s.b[1]).map((s) => s.a[1]))],
    pp = g.player.pos,
    b = g.bounds
  const nord = zs.filter((z) => z < ziel.z - 6).sort((p, q) => q - p)[0],
    sued = zs.filter((z) => z > ziel.z + 6).sort((p, q) => p - q)[0]
  let trupp = 0
  for (const zq of [nord, sued]) {
    const platz = Math.floor((MAX - g.enemies().length) / (zq === nord && sued != null ? 2 : 1))
    if (zq == null || platz < 1) continue
    const liste = []
    for (let t = 0; t < 24; t++) {
      const x = Math.max(b.x0 + 5, Math.min(b.x1 - 5, ziel.x + (g.rnd() < 0.5 ? -1 : 1) * (8 + g.rnd() * 16))),
        z = Math.max(b.z0 + 5, Math.min(b.z1 - 5, zq + (g.rnd() - 0.5) * 6))
      if (frei(g, x, z) && Math.hypot(x - pp.x, z - pp.z) > 18) liste.push([x, z])
    }
    if (!liste.length) continue
    const key = 'flanke' + ++trupp
    M.trupp(staerke(g, kappe(g, M, 3, platz)), (i) =>
      g.spawnEnemy({ area: liste, typ: i === 2 ? 'sturm' : 'soldat', alert: true, hunt: true, trupp: key }),
    )
  }
  if (trupp) M.funk('Mara', 'Einer weniger! Zwei Trupps kommen aus den Querstraßen – lauf zum anderen.')
}

// weiter = false: der Einsatz ist schon vorbei (der letzte Zünder hat ihn beendet) – nur noch Lampe, Auto und Meldung
function entschaerft(g, M, L, bombe, weiter = true) {
  bombe.scharf = false
  if (bombe.lampe) {
    bombe.lampe.material.color.setHex(GRUEN)
    bombe.lampe.visible = true
  }
  if (bombe.auto) bombe.auto.hp = bombe.hp
  g.hud?.feed?.('Zünder <em>entschärft</em>')
  if (!weiter) return
  const rest = L.bomben.find((q) => q.scharf)
  if (!rest) return
  g.give('health', 40)
  g.give('ammo')
  flanke(g, M, rest.mitte)
}

// Die Uhr ist abgelaufen: was noch scharf ist, geht hoch – das Auto über die echte Auto-Sprengung
function hochgehen(g, L) {
  for (const q of L.bomben) {
    if (!q.scharf) continue
    if (q.lampe) q.lampe.visible = false
    if (q.auto) g.sprenge(q.auto)
    else {
      // wie die Auto-Sprengung: Splitter und Blitz, dazu Feuerball und Rauchsäule als weiche Wolken
      const p = new g.THREE.Vector3(q.mitte.x, 1.1, q.mitte.z)
      g.fx?.explosion?.(p, 7)
      g.fx?.spawn?.(p, {
        n: 9,
        color: 0xff8a2a,
        hell: 3,
        speed: 4.5,
        size: 1.6,
        life: 0.45,
        up: 1.6,
        glow: false,
        gravity: -1,
        soft: true,
        grow: 1.6,
      })
      g.fx?.spawn?.(p, {
        n: 10,
        color: 0x2a2623,
        speed: 2.8,
        size: 1.9,
        life: 2.6,
        up: 2.6,
        glow: false,
        gravity: -1.1,
        soft: true,
        grow: 2.2,
      })
      g.fx?.shake?.(0.35)
      g.sfx?.custom?.(({ out, burst, tone }) => {
        const d = out(1)
        burst(d, { dur: 0.9, freq: 220, q: 0.5, vol: 1, type: 'lowpass' })
        tone(d, { f0: 95, f1: 32, dur: 0.7, vol: 0.9, type: 'sine' })
      })
    }
  }
}

// Je Schritt: erledigte Zünder erkennen, Lampen blinken lassen, in der letzten Minute piepen (immer schneller)
function schritt(g, M, L, dt) {
  if (L.aus) return
  // Erst die erledigten Zünder: der letzte beendet den Einsatz im selben Schritt, auch er wird noch grün
  const ziele = g.einsatz?.mission.ziele() || []
  for (const q of L.bomben) {
    if (!q.scharf) continue
    for (const z of ziele) if (z.id === q.id && z.status === 'geschafft') entschaerft(g, M, L, q, !g.ergebnis)
  }
  if (g.ergebnis) {
    L.aus = true
    if (g.ergebnis.grund === 'frist') hochgehen(g, L)
    return
  }
  L.zeit += dt
  if ((L.blink -= dt) > 0) return
  const rest = FRIST - L.zeit
  L.blink = rest > 60 ? 1 : rest > 30 ? 0.5 : rest > 10 ? 0.25 : 0.125
  L.an = !L.an
  for (const q of L.bomben) if (q.scharf && q.lampe) q.lampe.visible = L.an
  if (L.an && rest <= 60) g.sfx?.tick?.(rest <= 10)
}

export default {
  id: 'm3',
  name: 'Zwei Zünder',
  ort: 'Altstadt, Regentag',
  text: 'Lieber legt der KORDON das Viertel in Trümmer, als es herzugeben. Zwei Sprengsätze ticken in den Straßen. Entschärf beide in vier Minuten. Die Reihenfolge ist frei, ein Treffer bricht das Entschärfen ab.',
  epilog: 'Beide Zünder sind stumm, die Häuser stehen noch. Jetzt traut sich das ganze Viertel auf die Straße.',
  patch: { world: { zeit: 'tag', nass: 0.6, sky: { hdri: 'lib:abendrot', intensity: 0.55, rotateY: 94 }, light: { elevation: 27, color: 0xffd3a0, intensity: 5, exposure: 1, fog: 5, dunst: 0x857a6a }, viertel: { seed: 7 } } },
  par: { zeit: 210, punkte: 2600 },
  schaltetFrei: ['waffe:dmr', 'aufsatz:zielfernrohr'],
  ziele: [
    {
      id: 'auto',
      typ: 'benutzen',
      dauer: 4,
      ort: 'auto',
      r: 2.4,
      frist: FRIST,
      abbruchBeiTreffer: true,
      parallel: true,
      marke: 'Zünder 1',
      text: 'Zünder am Auto entschärfen',
    },
    {
      id: 'sperre',
      typ: 'benutzen',
      dauer: 4,
      ort: 'sperre',
      r: 2.4,
      frist: FRIST,
      abbruchBeiTreffer: true,
      parallel: true,
      marke: 'Zünder 2',
      text: 'Zünder an der Sperre entschärfen',
    },
  ],

  aufbau(g, M) {
    const str = kampfstrasse(g),
      t = str.teile[Math.min(1, str.teile.length - 1)],
      zm = (t.z0 + t.z1) / 2
    const L = { zeit: 0, blink: 0, an: false, aus: false, teile: null, bomben: [] }
    LAGE.set(g, L)
    // Parallelstraße: die innere, nicht die am Rand des Viertels. Gibt es keine, liegt der zweite Zünder ein Stück
    // weiter die Kampfstraße hinauf; gibt es kein Auto, liegt auch der erste auf einer Sperre.
    const b = g.bounds,
      mx = (b.x0 + b.x1) / 2
    const andere = [
      ...new Set((g.city?.strassen || []).filter((s) => s.a[0] === s.b[0] && s.a[0] !== str.x).map((s) => s.a[0])),
    ].sort((p, q) => Math.abs(p - mx) - Math.abs(q - mx))
    L.bomben.push(amAuto(g, L, str, zm) || anSperre(g, L, 'auto', str.x, zm + 14))
    L.bomben.push(andere.length ? anSperre(g, L, 'sperre', andere[0], zm) : anSperre(g, L, 'sperre', str.x, zm - 26))
    // Merkort: die Wand der Namen mit Kerzen und großem Bild, gegenüber dem zweiten Zünder
    const q2 = L.bomben[1].mitte,
      kr = { x: str.x, z: t.z0 - str.halb }
    szenen(g, [
      { name: 'wand', plaetze: hauswand(g, q2).filter((p) => Math.hypot(p[0] - q2.x, p[1] - q2.z) < 34) },
      { name: 'transporter', brand: true, plaetze: arme({ x: q2.x, z: kr.z }, ['nord', 'west', 'ost'], [8.5, 10, 12], -1).map(([x, z, y]) => [x, z, y + 65]) },
      { name: 'barrikade', breite: 6, banner: 'bleiben', plaetze: arme(kr, ['nord', 'west', 'ost'], [8, 9.5, 11, 13]) },
      { name: 'gitter', um: 0.5, plaetze: arme({ x: str.x, z: str.teile[0].z0 - str.halb }, ['west', 'ost'], [6.6, 8, 10]) },
    ])
    for (const q of L.bomben) M.ort(q.id, [q.pos.x, q.pos.z], 2.4)
    M.start(str.start)
    L.bomben.forEach((q, k) =>
      posten(g, M, {
        um: q.mitte,
        n: kappe(g, M, 5, 6),
        tag: 'wache' + k,
        radius: 8,
        typ: (i) => (k === 1 && i === 0 ? 'schwer' : k === 0 && i === 2 ? 'schuetze' : k === 1 && i === 2 ? 'schild' : i === 3 ? 'sturm' : 'soldat'),
      }),
    )
    M.nach(1.5, () => M.funk('Mara', 'Vier Minuten, zwei Zünder. Schalt erst die Wachen aus, dann ruhige Hände.'))
    M.nach(9, () => g.toast('Treffer bricht das Entschärfen ab', 3000))
    g.on('step', (dt) => schritt(g, M, L, dt))
    g.on('dispose', () => {
      if (!L.teile) return
      L.teile.kasten.dispose()
      L.teile.licht.dispose()
      L.teile.dunkel.dispose()
      for (const m of L.teile.lampen) m.dispose()
    })
  },
}
