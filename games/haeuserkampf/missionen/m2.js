// Mission 2 „Maras Stimme“: Der KORDON hat die Funkerin Mara. Bei Nacht zum besetzten Haus, es räumen, sie oben befreien
// (E halten) und sie zum Abholpunkt an der Kreuzung bringen. Nach der Befreiung liegt der Zwischenstand, dann kommen
// Jäger von der Straße. Stirbt die Geisel, ist der Einsatz gescheitert (das meldet einsatz.js selbst).
// Der patch hält die offenen Häuser fest, damit die Regler der Werkstatt das Haus nicht wegnehmen können.
import { haus, kreuzung, kampfstrasse, posten, frei, staerke, szenen, arme, seitenZu } from '../orte.js'

const LAGE = new WeakMap() // g → { tuer, vor, zelle, plaetze, abholung, start, geisel }: gehört zum laufenden Spiel
const MAX = 12 // so viele Gegner höchstens gleichzeitig

const weit = (a, b) => Math.hypot(a.x - b.x, a.z - b.z)
const weit3 = (p, o) => Math.hypot(p[0] - o.x, p[2] - o.z) // Raum [x, y, z] zu Punkt
// Blick in Grad von a nach b, entlang der Straßenachse (0 = Norden, 90 = Westen)
const blick = (a, b) => {
  const dx = b.x - a.x,
    dz = b.z - a.z
  return Math.abs(dx) > Math.abs(dz) ? (dx < 0 ? 90 : -90) : dz < 0 ? 0 : 180
}
// Truppgröße n, aber nach Regler und Schwierigkeit nie mehr als max Köpfe (für posten und staerke)
const kappe = (g, M, n, max) => Math.min(n, (max + 0.49) / (M.stufe.anzahl * staerke(g, 1)))

// Liest Haus, Abholpunkt und Startplatz aus dem Viertel. Ohne offenes Haus spielt der Einsatz an der mittleren
// Kreuzung (orte.js meldet das mit einem Hinweis).
function erkunde(g) {
  const b = g.bounds,
    mitte = { x: (b.x0 + b.x1) / 2, z: (b.z0 + b.z1) / 2 }
  // das Haus, dessen Tür der Mitte am nächsten liegt: kurze Wege, weg vom Rand des Viertels
  let h = haus(g, { etagen: 2 })
  for (let n = 1; h && n < (g.houses || []).length; n++) {
    const k = haus(g, { etagen: 2, n })
    if (weit(k.vor, mitte) < weit(h.vor, mitte)) h = k
  }
  const kreuzungen = []
  for (let n = 0; n < 16; n++) {
    const k = kreuzung(g, n)
    if (!kreuzungen.some((q) => q.x === k.x && q.z === k.z)) kreuzungen.push(k)
  }
  const L = { kreuzungen, geisel: null }
  if (h) {
    const [tx, ty, tz] = h.tuer
    L.tuer = { x: tx, y: ty, z: tz }
    L.vor = h.vor
    // Zelle: ein Zimmer ganz oben; im Flachbau das Zimmer, das am weitesten von der Tür liegt
    const zimmer = h.raeume.filter((r) => r.name !== 'Flur')
    const zelle =
      h.oben ||
      (zimmer.length ? zimmer : h.raeume).reduce((a, r) => (weit3(r.pos, L.tuer) > weit3(a.pos, L.tuer) ? r : a)).pos
    L.zelle = { x: zelle[0], y: zelle[1], z: zelle[2] }
    // Posten im Haus: abwechselnd oben und unten, nie im Zimmer der Geisel
    const rest = h.raeume.filter((r) => r.pos !== zelle),
      hoch = Math.max(0, ...rest.map((r) => r.etage)),
      oben = rest.filter((r) => r.etage === hoch),
      unten = rest.filter((r) => r.etage !== hoch)
    L.plaetze = []
    for (let i = 0; i < Math.max(oben.length, unten.length); i++) {
      if (oben[i]) L.plaetze.push(oben[i].pos)
      if (unten[i]) L.plaetze.push(unten[i].pos)
    }
  } else {
    const k = kreuzungen[0]
    L.tuer = { x: k.x, z: k.z + 12 }
    L.vor = { x: k.x, z: k.z + 18 }
    L.zelle = { x: k.x, z: k.z }
    L.plaetze = null
  }
  // Abholpunkt: die nächste Kreuzung, aber nicht direkt vor der Tür
  const fern = kreuzungen.filter((k) => weit(k, L.tuer) >= 15)
  L.abholung = (fern.length ? fern : kreuzungen).reduce((a, k) => (weit(k, L.tuer) < weit(a, L.tuer) ? k : a))
  // Start: eine Kreuzung in 40 bis 85 m, möglichst auf der anderen Seite – der Rückweg mit der Geisel ist dann neu
  let start = null,
    bs = -1e9
  for (const k of kreuzungen) {
    const d = weit(k, L.tuer)
    if (k === L.abholung || d < 38 || d > 85) continue
    const s = weit(k, L.abholung) - Math.abs(d - 55)
    if (s > bs) {
      bs = s
      start = k
    }
  }
  L.start = start ? { x: start.x, z: start.z, yaw: blick(start, L.vor) } : kampfstrasse(g).start
  return L
}

const besatzung = (i) => (i === 1 ? 'sturm' : i === 4 ? 'schild' : 'soldat')
// Besatzung im Haus (tag 'og', Pflichtziel) und Wachen vor der Tür
function besetzen(g, M) {
  const L = LAGE.get(g)
  if (L.plaetze) {
    M.trupp(staerke(g, kappe(g, M, 6, Math.min(7, L.plaetze.length))), (i) =>
      M.tag(g.spawnEnemy({ pos: L.plaetze[i], typ: besatzung(i), hold: true }), 'og'),
    )
  } else
    posten(g, M, {
      um: L.zelle,
      n: kappe(g, M, 6, 7),
      tag: 'og',
      radius: 8,
      typ: besatzung,
    })
  posten(g, M, { um: L.vor, n: kappe(g, M, 4, 5), tag: 'wache', radius: 5 })
}

// Jäger: kommen nach der Befreiung von den Kreuzungen rund ums Haus und wissen, wo der Spieler ist
function jaeger(g, M) {
  const L = LAGE.get(g),
    platz = MAX - g.enemies().length,
    pp = g.player.pos,
    b = g.bounds
  if (platz < 1) return
  const nah = [...L.kreuzungen].sort((p, q) => weit(p, L.tuer) - weit(q, L.tuer)).slice(0, 2),
    liste = []
  for (const k of nah)
    for (let t = 0; t < 10; t++) {
      const x = Math.max(b.x0 + 5, Math.min(b.x1 - 5, k.x + (g.rnd() - 0.5) * 9)),
        z = Math.max(b.z0 + 5, Math.min(b.z1 - 5, k.z + (g.rnd() - 0.5) * 9))
      if (frei(g, x, z) && Math.hypot(x - pp.x, z - pp.z) > 18) liste.push([x, z])
    }
  if (!liste.length) return
  M.trupp(staerke(g, kappe(g, M, 5, platz)), (i) =>
    g.spawnEnemy({ area: liste, typ: i % 3 === 2 ? 'sturm' : i === 3 ? 'schuetze' : 'soldat', alert: true, hunt: true }),
  )
}

export default {
  id: 'm2',
  name: 'Maras Stimme',
  ort: 'Kesselviertel, Nacht',
  text: 'Der KORDON hat Mara, eure Funkerin, und verhört sie in einem besetzten Haus. Räum das Haus, befrei Mara im Obergeschoss und bring sie sicher zur Kreuzung – dort wartet Tilo mit dem Wagen.',
  epilog: 'Mara ist frei. Sie hat im Verhör zugehört: Das Direktorat will Straßen sprengen lassen.',
  patch: { world: { zeit: 'nacht', viertel: { begehbar: 0.35, maxBegehbar: 3, etagenHaus: 2 } } },
  par: { zeit: 300, punkte: 2600 },
  schaltetFrei: ['waffe:schrotflinte', 'aufsatz:schalldaempfer'],
  ziele: [
    { id: 'tuer', typ: 'erreichen', ort: 'tuer', r: 3, marke: 'Haustür', text: 'Zur Haustür vorrücken' },
    { id: 'haus', typ: 'ausschalten', tag: 'og', ort: 'tuer', marke: 'Haus', text: 'Wachen im Haus ausschalten' },
    {
      id: 'befreien',
      typ: 'benutzen',
      dauer: 2,
      ort: 'geisel',
      r: 2.2,
      marke: 'Mara befreien',
      text: 'Mara befreien',
      checkpoint: true,
    },
    {
      id: 'begleiten',
      typ: 'begleiten',
      wer: 'geisel',
      ort: 'abholung',
      r: 5,
      marke: 'Tilos Wagen',
      text: 'Mara zu Tilo bringen',
    },
  ],

  aufbau(g, M) {
    const L = erkunde(g)
    LAGE.set(g, L)
    // Merkort: der Kontrollposten des KORDON unter Flutlicht, auf dem Weg vom Start zum Haus
    const zu = L.kreuzungen.filter((k) => weit(k, L.start) > 20 && weit(k, L.tuer) < 45).sort((a, b) => weit(a, L.start) + weit(a, L.tuer) - weit(b, L.start) - weit(b, L.tuer))
    const ks = zu.length ? zu : [L.abholung]
    szenen(g, [
      { name: 'posten', plaetze: ks.flatMap((k) => arme(k, seitenZu(k, L.start), [7.6, 8.6, 10, 12, 14, 17])) },
      { name: 'flutlicht', plaetze: [[L.vor.x + 4, L.vor.z], [L.vor.x - 4, L.vor.z], [L.vor.x, L.vor.z + 4], [L.vor.x, L.vor.z - 4]].map(([x, z]) => [x, z, (Math.atan2(L.tuer.x - x, L.tuer.z - z) * 180) / Math.PI]) },
      { name: 'streife', plaetze: arme(L.abholung, undefined, [7.5, 9, 11]).map(([x, z, y]) => [x, z, y + 65]) },
      { name: 'barrikade', breite: 6, banner: 'licht', plaetze: arme(L.start, seitenZu(L.start, L.tuer).slice(2), [8, 10, 12, 14]) },
    ])
    M.ort('tuer', L.tuer, 3)
    M.ort('geisel', L.zelle, 2.2)
    M.ort('abholung', [L.abholung.x, 0.1, L.abholung.z], 5) // mit Höhe: der Weg dorthin endet auf der Straße, nicht im Obergeschoss
    M.ring('abholung', '#6ff0bd')
    // Die Geisel wartet in ihrer Zelle und folgt erst nach der Befreiung (phase.begleiten). Ab Zwischenstand steht
    // der Spieler schon neben ihr, das Haus ist dann leer.
    L.geisel = M.geisel('geisel', 'geisel', { squad: 'rebell', text: 'Mara', tot: 'Mara ist gefallen.' })
    M.start(L.start)
    if (M.fortgesetzt) return
    besetzen(g, M)
    M.nach(1.5, () => M.funk('Tilo', 'Tilo hier. Mara ist oben im Haus. Geh leise rein, ich halte den Wagen bereit.'))
  },

  phase: {
    haus(g, M) {
      if (!M.lebend('og')) M.erfuelle('haus') // schon von draußen erledigt
    },
    begleiten(g, M) {
      const e = LAGE.get(g).geisel
      if (e) e.folge = g.player
      g.give('health', 40)
      g.give('ammo')
      jaeger(g, M)
      M.funk('Mara', 'Ich wusste, dass ihr kommt. Geh vor, ich bleibe dicht hinter dir!')
    },
  },
}
