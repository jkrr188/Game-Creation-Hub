// Mission 6 „Auf Sendung“: bei Nacht und Regen quer durchs Viertel zum Sendewagen, der die Stadt aufwecken soll.
// Drei Etappen mit eigener Uhr (zusammen 3:30): zur Kreuzung durchschlagen, im besetzten Haus das Funkgerät finden und
// Tilo rufen (E halten), dann zum Sendewagen am Nordrand. Dort 45 s halten, bis der Sender läuft. Die ersten beiden
// Etappen sichern den Zwischenstand. Alle 20 s setzen Verfolger von hinten nach, vorn warten Sperrtrupps hinter
// Betonsperren und angeschossenen Autos. Fällt im Finale der letzte Gegner, läuft die Zeit kurz langsamer.
// Der patch hält Stadtteil und offene Häuser fest: die drei Uhren sind auf diese Wege abgestimmt.
import { haus, kreuzung, rand, posten, sperre, frei, staerke, szenen, arme, seitenZu } from '../orte.js'

const LAGE = new WeakMap() // g → Lage dieses Einsatzes (siehe erkunde)
const MAX = 12 // so viele Gegner höchstens gleichzeitig
const JAEGER_ALLE = 20 // Sekunden zwischen zwei Verfolger-Trupps
const HALTEN = 45
const GRUEN = 0x53e08a

const weit = (a, b) => Math.hypot(a.x - b.x, a.z - b.z)
// Blick in Grad von a nach b, entlang der Straßenachse (0 = Norden, 90 = Westen)
const blick = (a, b) => {
  const dx = b.x - a.x,
    dz = b.z - a.z
  return Math.abs(dx) > Math.abs(dz) ? (dx < 0 ? 90 : -90) : dz < 0 ? 0 : 180
}
// Truppgröße n, aber nach Regler und Schwierigkeit nie mehr als max Köpfe (für posten und staerke)
const kappe = (g, M, n, max) => Math.min(n, (max + 0.49) / (M.stufe.anzahl * staerke(g, 1)))

// Liest den Weg aus dem Viertel: Start am Südrand, Wagen an einer Ecke des Nordrands, dazwischen das offene Haus,
// das der Mitte am nächsten liegt. Ohne offenes Haus steht das Funkgerät auf einer Sperre an der mittleren Kreuzung.
function erkunde(g) {
  const b = g.bounds,
    mitte = { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
  const s = g.city?.strassen || [],
    xs = [...new Set(s.filter((q) => q.a[0] === q.b[0]).map((q) => q.a[0]))].sort((p, q) => p - q),
    zs = [...new Set(s.filter((q) => q.a[1] === q.b[1]).map((q) => q.a[1]))].sort((p, q) => p - q)
  const kreuzungen = []
  for (let n = 0; n < 16; n++) {
    const k = kreuzung(g, n)
    if (!kreuzungen.some((q) => q.x === k.x && q.z === k.z)) kreuzungen.push(k)
  }
  let h = haus(g, { etagen: 2 })
  for (let n = 1; h && n < (g.houses || []).length; n++) {
    const k = haus(g, { etagen: 2, n })
    if (weit(k.vor, mitte) < weit(h.vor, mitte)) h = k
  }
  const L = {
    kreuzungen,
    haus: h,
    wartend: [],
    jagdT: JAEGER_ALLE,
    takt: 0,
    finale: false,
    wellen: 0,
    lebten: 0,
    verfolgt: false,
    aus: false,
  }
  if (h) {
    const oben = h.raeume.filter((r) => r.etage > 0 && r.name !== 'Flur'),
      wahl = oben.find((r) => r.name === 'Arbeitszimmer') || oben[0]
    const p = wahl ? wahl.pos : h.raeume[h.raeume.length - 1].pos
    L.funk = { x: p[0], y: p[1], z: p[2] }
    L.tuer = { x: h.tuer[0], y: h.tuer[1], z: h.tuer[2] }
    L.vor = h.vor
    L.unten = h.raeume.filter((r) => r.etage === 0 && r.pos !== p).map((r) => r.pos)
  } else {
    const k = kreuzungen[0]
    L.funk = { x: k.x, z: k.z + 0.9 }
    L.tuer = L.vor = { x: k.x, z: k.z }
    L.unten = null
  }
  // Wagen: die Ecke des Nordrands auf der Seite des Hauses. Start: am Südrand auf der anderen Seite, eine Straße
  // vom Rand nach innen – so führt der Weg schräg durchs ganze Viertel.
  if (xs.length > 1 && zs.length > 1) {
    const west = L.tuer.x - xs[0] <= xs[xs.length - 1] - L.tuer.x
    L.ziel = { x: west ? xs[0] : xs[xs.length - 1], z: zs[0] }
    L.start = {
      x: west ? xs[Math.max(0, xs.length - 2)] : xs[Math.min(1, xs.length - 1)],
      z: zs[zs.length - 1],
    }
  } else {
    const n = rand(g, 'nord'),
      su = rand(g, 'sued')
    L.ziel = { x: n.x, z: n.z }
    L.start = { x: su.x, z: su.z }
  }
  // Erste Etappe: die Kreuzung, über die der kürzeste Weg vom Start zum Haus führt
  let ecke = null,
    best = 1e9
  for (const k of kreuzungen) {
    if (weit(k, L.tuer) < 15 || weit(k, L.start) < 30 || weit(k, L.ziel) < 30) continue
    const d = weit(k, L.start) + weit(k, L.tuer)
    if (d < best) {
      best = d
      ecke = k
    }
  }
  L.ecke = ecke || {
    x: (L.start.x + L.tuer.x) / 2,
    z: (L.start.z + L.tuer.z) / 2,
  }
  L.start.yaw = blick(L.start, L.ecke)
  // Dritte Etappe: die Kreuzung zwischen Haus und Wagen, dort wartet der zweite Sperrtrupp
  let riegel = null
  best = 1e9
  for (const k of kreuzungen) {
    if (weit(k, L.tuer) < 20 || weit(k, L.ziel) < 30 || k === L.ecke) continue
    const d = weit(k, L.tuer) + weit(k, L.ziel)
    if (d < best) {
      best = d
      riegel = k
    }
  }
  L.riegel = riegel
  return L
}

// Der Wagen: ein heiles Auto des Viertels dicht am Ziel. Er hält Beschuss aus, solange der Einsatz läuft.
function waehleWagen(g, L) {
  let wagen = null,
    best = 16
  for (const c of g.cars || []) {
    if (c.state !== 'heil') continue
    const d = weit(c, L.ziel)
    if (d < best) {
      best = d
      wagen = c
    }
  }
  if (!wagen) return
  L.wagen = wagen
  L.wagenHp = wagen.hp
  wagen.hp = 1e6
  // Sammelpunkt neben dem Wagen, auf der Seite zur Straßenmitte
  const nx = Math.cos(wagen.yaw),
    nz = -Math.sin(wagen.yaw),
    seite = (L.ziel.x - wagen.x) * nx + (L.ziel.z - wagen.z) * nz >= 0 ? 1 : -1
  L.ziel = {
    x: wagen.x + nx * seite * (wagen.w / 2 + 1.6),
    z: wagen.z + nz * seite * (wagen.w / 2 + 1.6),
  }
}

// Funkgerät: ein dunkler Kasten mit grüner Lampe (die Lampe geht aus, sobald der Fahrer gerufen ist)
function funkgeraet(g, L) {
  const T = g.THREE
  if (!T?.BoxGeometry || !g.add) return
  const teile = (L.teile = {
    kasten: new T.BoxGeometry(0.42, 0.3, 0.2),
    licht: new T.BoxGeometry(0.07, 0.07, 0.03),
    stab: new T.BoxGeometry(0.02, 0.5, 0.02),
    dunkel: new T.MeshStandardMaterial({
      color: 0x2b3026,
      roughness: 0.7,
      metalness: 0.25,
    }),
    farbe: new T.MeshBasicMaterial({ color: GRUEN }),
  })
  const gruppe = new T.Group(),
    lampe = new T.Mesh(teile.licht, teile.farbe),
    antenne = new T.Mesh(teile.stab, teile.dunkel)
  lampe.position.set(0.12, 0.07, 0.11)
  antenne.position.set(-0.16, 0.4, 0)
  gruppe.add(new T.Mesh(teile.kasten, teile.dunkel), lampe, antenne)
  gruppe.name = 'funkgeraet'
  // im Haus steht es auf dem Boden des Zimmers, draußen auf der Sperre
  g.add(gruppe, {
    x: L.funk.x,
    y: Number.isFinite(L.funk.y) ? L.funk.y + 0.15 : 1.2,
    z: L.funk.z - (L.haus ? 0 : 0.9),
    yaw: 0,
  })
  L.lampe = lampe
}

// Bis zu zwei Autos dicht am Punkt anschießen: ein paar Treffer und sie gehen hoch (Kettenreaktion mit den Nachbarn)
function zuendstoff(g, L, um) {
  let n = 0
  for (const c of g.cars || []) {
    if (n >= 2) break
    if (c === L.wagen || c.state !== 'heil' || weit(c, um) > 13 || (L.wagen && weit(c, L.wagen) < 12)) continue
    c.hp = 170
    n++
  }
}

// Sperrtrupp um einen Punkt, mit zwei Betonsperren quer zur Anmarschrichtung
function sperrtrupp(g, M, L, um, von, n, tag) {
  const platz = MAX - g.enemies().length
  if (platz < 1) return
  const yaw = blick(um, von),
    laengs = yaw === 0 || yaw === 180,
    vor = yaw === 0 || yaw === 90 ? -1 : 1
  // die Sperren stehen quer auf der Straße, aus der der Spieler kommt, versetzt wie eine Schikane
  sperre(g, um.x + (laengs ? -2.4 : vor * 7), um.z + (laengs ? vor * 7 : -2.4), laengs ? 0 : 90)
  sperre(g, um.x + (laengs ? 2.6 : vor * 10), um.z + (laengs ? vor * 10 : 2.6), laengs ? 0 : 90)
  zuendstoff(g, L, um)
  posten(g, M, {
    um,
    n: kappe(g, M, n, Math.min(n + 1, platz)),
    tag,
    radius: 6,
    yaw,
    typ: (i) => (i === 0 && n > 4 ? 'schwer' : i === 3 ? 'schild' : i === 2 ? 'sturm' : 'soldat'),
  })
}

// Verfolger: tauchen hinter dem Spieler auf (vom aktuellen Ziel abgewandt, über 22 m weg) und verlieren die Spur nie
function verfolger(g, M, L) {
  const jagend = g.enemies().filter((e) => e.tags.has('jagd')).length,
    platz = Math.min(MAX - g.enemies().length, 5 - jagend)
  if (platz < 1) return
  const pp = g.player.pos,
    zp = g.ziel?.pos || L.ziel,
    b = g.bounds,
    zx = zp.x - pp.x,
    zz = zp.z - pp.z,
    liste = []
  for (const k of L.kreuzungen)
    for (let t = 0; t < 8; t++) {
      const x = Math.max(b.x0 + 5, Math.min(b.x1 - 5, k.x + (g.rnd() - 0.5) * 9)),
        z = Math.max(b.z0 + 5, Math.min(b.z1 - 5, k.z + (g.rnd() - 0.5) * 9)),
        d = Math.hypot(x - pp.x, z - pp.z)
      if (d < 22 || d > 75 || (x - pp.x) * zx + (z - pp.z) * zz > 0 || !frei(g, x, z)) continue
      liste.push([x, z])
    }
  if (!liste.length) return
  if (!L.verfolgt) {
    L.verfolgt = true
    g.toast('Verfolger hinter dir!', 2400)
  }
  M.trupp(staerke(g, kappe(g, M, 2, platz)), (i) =>
    M.tag(
      g.spawnEnemy({
        area: liste,
        typ: i === 1 ? 'sturm' : 'soldat',
        alert: true,
        hunt: true,
        trupp: 'jagd',
      }),
      'jagd',
    ),
  )
}

// Finale: drei Trupps im Abstand von 14 s aus den Straßen, die zum Wagen führen
function finaleWelle(g, M, L, nr) {
  const pp = g.player.pos,
    b = g.bounds,
    liste = []
  for (const k of L.kreuzungen)
    for (let t = 0; t < 6; t++) {
      const x = Math.max(b.x0 + 5, Math.min(b.x1 - 5, k.x + (g.rnd() - 0.5) * 9)),
        z = Math.max(b.z0 + 5, Math.min(b.z1 - 5, k.z + (g.rnd() - 0.5) * 9)),
        d = Math.hypot(x - L.ziel.x, z - L.ziel.z)
      if (d < 28 || d > 70 || Math.hypot(x - pp.x, z - pp.z) < 24 || !frei(g, x, z)) continue
      liste.push([x, z])
    }
  L.wellen = nr + 1
  if (!liste.length) return
  M.trupp(staerke(g, nr === 2 ? 3 : 4), (i) =>
    L.wartend.push({
      liste,
      typ: nr === 2 && i === 0 ? 'schwer' : nr === 1 && i === 0 ? 'schild' : nr === 0 && i === 3 ? 'schuetze' : i % 3 === 2 ? 'sturm' : 'soldat',
    }),
  )
}

// Je Schritt: Verfolger-Takt, Nachrücker im Finale, Zeitlupe beim letzten Abschuss, Wagen am Ende wieder verwundbar
function schritt(g, M, L, dt) {
  if (L.aus) return
  if (g.ergebnis) {
    L.aus = true
    if (L.wagen) L.wagen.hp = L.wagenHp
    return
  }
  if (L.lampe && L.lampe.visible) {
    for (const z of g.einsatz?.mission.ziele() || [])
      if (z.id === 'funk' && z.status === 'geschafft') L.lampe.visible = false
  }
  if (!L.finale) {
    if ((L.jagdT -= dt) <= 0) {
      L.jagdT = JAEGER_ALLE
      verfolger(g, M, L)
    }
    return
  }
  if ((L.takt -= dt) > 0) return
  L.takt = 0.4
  let lebend = g.enemies().length,
    platz = MAX - lebend
  while (platz-- > 0 && L.wartend.length) {
    const w = L.wartend.shift()
    g.spawnEnemy({
      area: w.liste,
      typ: w.typ,
      alert: true,
      hunt: true,
      trupp: 'finale',
    })
    lebend++
  }
  if (L.lebten > 0 && lebend === 0 && L.wellen >= 3 && !L.wartend.length) {
    g.fx?.slowmo?.(0.7)
    g.toast('Die Straße gehört uns!', 2000)
  }
  L.lebten = lebend
}

export default {
  id: 'm6',
  name: 'Auf Sendung',
  ort: 'Kesselviertel, Regennacht',
  text: 'Am Nordrand steht euer Sendewagen. Läuft er, hört die ganze Stadt: Das Kesselviertel ist frei. Schlag dich zur Kreuzung durch, ruf im besetzten Haus Tilo über Funk und halt am Wagen die Stellung. Jede Etappe hat ihre Uhr, der KORDON sitzt dir im Nacken.',
  epilog: 'Maras Stimme geht über alle Dächer: „Hier spricht das Kesselviertel. Wir gehören wieder uns.“',
  patch: {
    world: {
      zeit: 'nacht',
      nass: 0.8,
      viertel: {
        seed: 1,
        autos: 1,
        begehbar: 0.35,
        maxBegehbar: 3,
        etagenHaus: 2,
      },
    },
  },
  par: { zeit: 270, punkte: 2600 },
  schaltetFrei: ['waffe:raketenwerfer', 'aufsatz:muendungsbremse'],
  ziele: [
    {
      id: 'ecke',
      typ: 'erreichen',
      ort: 'ecke',
      r: 6,
      frist: 60,
      checkpoint: true,
      marke: 'Kreuzung',
      text: 'Zur Kreuzung durchschlagen',
    },
    {
      id: 'funk',
      typ: 'benutzen',
      dauer: 2,
      ort: 'funk',
      r: 2.2,
      frist: 80,
      checkpoint: true,
      marke: 'Funkgerät',
      text: 'Im Haus Tilo anfunken',
    },
    {
      id: 'abholung',
      typ: 'erreichen',
      ort: 'abholung',
      r: 5,
      frist: 70,
      marke: 'Sendewagen',
      text: 'Zum Sendewagen am Nordrand',
    },
    {
      id: 'stellung',
      typ: 'halten',
      ort: 'abholung',
      r: 12,
      dauer: HALTEN,
      maxDraussen: 8,
      marke: 'Sendewagen',
      text: 'Halten, bis der Sender läuft',
    },
  ],

  aufbau(g, M) {
    const L = erkunde(g)
    LAGE.set(g, L)
    waehleWagen(g, L)
    // Merkort: der ausgebrannte Linienbus quer über der Straße zwischen Haus und Wagen, die Gehwege bleiben frei
    const kb = L.riegel || L.ecke
    szenen(g, [
      { name: 'bus', plaetze: [kb, L.ecke].flatMap((k) => arme(k, seitenZu(k, L.tuer), [7.6, 8.6, 9.6, 11, 13, 15])) },
      { name: 'posten', plaetze: arme(L.ecke, seitenZu(L.ecke, L.start), [7.6, 9, 11, 13]) },
      { name: 'streife', plaetze: arme(kb, seitenZu(kb, L.ziel), [8, 10, 12]).map(([x, z, y]) => [x, z, y + 60]) },
      { name: 'barrikade', breite: 6, banner: 'sperre', plaetze: arme(L.start, seitenZu(L.start, L.ecke).slice(1), [8, 10, 12]) },
    ])
    M.ort('ecke', [L.ecke.x, 0.1, L.ecke.z], 6)
    M.ort('funk', Number.isFinite(L.funk.y) ? [L.funk.x, L.funk.y, L.funk.z] : [L.funk.x, L.funk.z], 2.2)
    M.ort('abholung', [L.ziel.x, 0.1, L.ziel.z], 5) // mit Höhe: der Weg aus dem Obergeschoss endet auf der Straße
    M.ring('abholung', '#6ff0bd')
    if (!L.haus) sperre(g, L.funk.x, L.funk.z - 0.9)
    funkgeraet(g, L)
    // Deckung am Wagen für das Finale
    sperre(g, L.ziel.x - 3.2, L.ziel.z + 4.5, 12)
    sperre(g, L.ziel.x + 3.4, L.ziel.z + 3.2, -10)
    sperre(g, L.ziel.x + 4.6, L.ziel.z - 2.6, 80)
    M.start(L.start)
    if (!M.fortgesetzt) sperrtrupp(g, M, L, L.ecke, L.start, 5, 'sperre1')
    g.on('step', (dt) => schritt(g, M, L, dt))
    g.on('dispose', () => {
      if (!L.teile) return
      for (const t of Object.values(L.teile)) t.dispose()
    })
  },

  phase: {
    ecke(g, M) {
      M.nach(1, () => M.funk('Mara', 'Lauf! Sobald der Sender steht, spreche ich zur ganzen Stadt.'))
      M.nach(7, () => g.toast(`Lauf – in ${JAEGER_ALLE - 7} s setzen Verfolger nach!`, 2600))
    },
    // Hausbesatzung: zwei vor der Tür, zwei im Erdgeschoss
    funk(g, M) {
      const L = LAGE.get(g)
      g.give('health', 30)
      g.give('ammo')
      const platz = MAX - g.enemies().length
      if (platz < 1) return
      if (L.unten?.length) {
        M.trupp(staerke(g, kappe(g, M, 2, Math.min(2, platz, L.unten.length))), (i) =>
          g.spawnEnemy({
            pos: L.unten[i],
            typ: i ? 'sturm' : 'soldat',
            hold: true,
          }),
        )
      }
      if (platz > 2)
        posten(g, M, {
          um: L.vor,
          n: kappe(g, M, 2, Math.min(3, platz - 2)),
          tag: 'hauswache',
          radius: 4,
        })
    },
    // Sperrtrupp an der Kreuzung zwischen Haus und Wagen, drei Mann am Wagen selbst
    abholung(g, M) {
      const L = LAGE.get(g)
      g.give('health', 30)
      g.give('ammo')
      M.funk('Tilo', 'Hab dich! Der Sendewagen steht am Nordrand. Komm schnell, ich werfe den Generator an.')
      if (L.riegel) sperrtrupp(g, M, L, L.riegel, L.tuer, 5, 'sperre2')
      const platz = MAX - g.enemies().length
      if (platz > 0)
        posten(g, M, {
          um: L.ziel,
          n: kappe(g, M, 3, Math.min(3, platz)),
          tag: 'wagen',
          radius: 7,
        })
    },
    stellung(g, M) {
      const L = LAGE.get(g)
      L.finale = true
      g.give('health', 40)
      g.give('ammo')
      M.funk('Tilo', '45 Sekunden, dann sind wir auf Sendung. Halt sie mir vom Leib!')
      finaleWelle(g, M, L, 0)
      M.nach(14, () => finaleWelle(g, M, L, 1))
      M.nach(28, () => finaleWelle(g, M, L, 2))
    },
  },
}
