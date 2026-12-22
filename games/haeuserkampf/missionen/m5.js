// Mission 5 „Drei Kommandanten“: drei Offiziere des KORDON in drei besetzten Häusern ausschalten, Reihenfolge frei, danach zurück
// zum Ausgangspunkt. Jeder Offizier ist ein Schwerer im obersten Zimmer und hat zwei Leibwachen (eine im Haus, eine
// vor der Tür). Sind zwei gefallen, flieht der dritte quer durchs Viertel. Jeder Abschuss sichert den Zwischenstand;
// die Trupps entstehen deshalb in den Phasen, damit „Ab Checkpoint“ nur aufstellt, wer noch lebt.
// Anderer Stadtteil (seed 12) bei Tag. Gibt es weniger als drei offene Häuser, stehen die übrigen an Kreuzungen.
import { haus, kreuzung, kampfstrasse, posten, frei, staerke, szenen, arme } from '../orte.js'

const LAGE = new WeakMap() // g → { plaetze: [3], start, kreuzungen, offiziere: [e | null], flucht, aus, takt }
const MAX = 12 // so viele Gegner höchstens gleichzeitig
const IDS = ['offizier1', 'offizier2', 'offizier3']
const NAMEN = ['Varga', 'Orlo', 'Thane'] // frei erfunden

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

// Drei Plätze für die Offiziere: erst die offenen Häuser, dann Kreuzungen mit Abstand zu allem Bisherigen.
// Startplatz: eine Kreuzung in 45 bis 90 m zum nächsten Offizier.
function erkunde(g) {
  const kreuzungen = []
  for (let n = 0; n < 16; n++) {
    const k = kreuzung(g, n)
    if (!kreuzungen.some((q) => q.x === k.x && q.z === k.z)) kreuzungen.push(k)
  }
  const plaetze = [],
    offen = (g.houses || []).filter((h) => h.plan && h.spawns?.length).length
  for (let n = 0; n < Math.min(3, offen); n++) {
    const h = haus(g, { n })
    const zimmer = h.raeume.filter((r) => r.name !== 'Flur'),
      tuer = { x: h.tuer[0], y: h.tuer[1], z: h.tuer[2] }
    // Der Offizier sitzt ganz oben, am liebsten im Arbeitszimmer; im Flachbau im Zimmer, das am weitesten von der
    // Tür liegt
    const hoechste = Math.max(0, ...h.raeume.map((r) => r.etage)),
      oben = zimmer.filter((r) => r.etage === hoechste && hoechste > 0)
    const sitz = (
      oben.find((r) => r.name === 'Arbeitszimmer') ||
      oben.find((r) => r.name !== 'Bad') ||
      oben[0] ||
      (zimmer.length ? zimmer : h.raeume).reduce((a, r) => (weit3(r.pos, tuer) > weit3(a.pos, tuer) ? r : a))
    ).pos
    const hoch = sitz[1],
      rest = h.raeume.filter((r) => r.pos !== sitz)
    // Leibwache im Haus: der Flur auf der Etage des Offiziers, sonst irgendein anderes Zimmer
    const wache = (rest.find((r) => r.name === 'Flur' && Math.abs(r.pos[1] - hoch) < 1) || rest[0])?.pos || null
    plaetze.push({ vor: h.vor, sitz, wache })
  }
  for (const k of kreuzungen) {
    if (plaetze.length >= 3) break
    if (plaetze.every((p) => weit(p.vor, k) > 35))
      plaetze.push({
        vor: k,
        sitz: null,
        wache: null,
      })
  }
  while (plaetze.length < 3) {
    // winziges Viertel: die Offiziere teilen sich die Kreuzungen
    const k = kreuzungen[plaetze.length % kreuzungen.length]
    plaetze.push({ vor: k, sitz: null, wache: null })
  }
  const nah = (k) => Math.min(...plaetze.map((p) => weit(p.vor, k)))
  let start = null,
    bs = 1e9
  for (const k of kreuzungen) {
    const d = nah(k)
    if (d < 45 || d > 90) continue
    if (Math.abs(d - 60) < bs) {
      bs = Math.abs(d - 60)
      start = k
    }
  }
  const erster = plaetze.reduce((a, p) => (start && weit(p.vor, start) < weit(a.vor, start) ? p : a))
  return {
    plaetze,
    kreuzungen,
    start: start ? { x: start.x, z: start.z, yaw: blick(start, erster.vor) } : kampfstrasse(g).start,
    offiziere: [null, null, null],
    flucht: false,
    aus: false,
    takt: 0,
  }
}

// Offizier Nummer nr (0 bis 2) mit seiner Leibwache aufstellen. Nur der Offizier trägt das Ziel-Tag.
function stelleAuf(g, M, nr) {
  const L = LAGE.get(g),
    p = L.plaetze[nr],
    id = IDS[nr]
  if (L.offiziere[nr]) return
  const platz = Math.max(0, MAX - g.enemies().length - 1)
  if (p.sitz) {
    L.offiziere[nr] = M.tag(g.spawnEnemy({ pos: p.sitz, typ: 'schwer', hold: true }), id)
    if (p.wache && platz > 0) g.spawnEnemy({ pos: p.wache, typ: 'soldat', hold: true })
    if (platz > 1)
      posten(g, M, {
        um: p.vor,
        n: kappe(g, M, 1, 1),
        tag: 'wache' + nr,
        radius: 3.5,
        typ: () => (nr === 1 ? 'schild' : 'soldat'),
      })
  } else {
    // an der Kreuzung: Offizier in der Mitte, die Wachen um ihn herum
    let x = p.vor.x,
      z = p.vor.z
    for (let t = 0; t < 12 && !frei(g, x, z, 0.7); t++) {
      x = p.vor.x + (g.rnd() - 0.5) * 6
      z = p.vor.z + (g.rnd() - 0.5) * 6
    }
    L.offiziere[nr] = M.tag(g.spawnEnemy({ pos: [x, z], typ: 'schwer', hold: true }), id)
    if (platz > 0)
      posten(g, M, {
        um: p.vor,
        n: kappe(g, M, 2, Math.min(2, platz)),
        tag: 'wache' + nr,
        radius: 5,
      })
  }
  const e = L.offiziere[nr]
  if (e?.art) e.art = { ...e.art, name: 'Kommandant ' + NAMEN[nr] }
  if (!M.lebend(id)) M.erfuelle(id) // der Platz war nicht zu besetzen: das Ziel darf nicht offen hängen bleiben
}

// Streife an der Kreuzung auf dem Weg vom Start zu den Häusern – nur beim frischen Einsatz und nur, wenn noch Platz ist
function streife(g, M) {
  const L = LAGE.get(g),
    platz = MAX - g.enemies().length
  if (platz < 2) return
  let um = null,
    best = 1e9
  for (const k of L.kreuzungen) {
    if (weit(k, L.start) < 25 || L.plaetze.some((p) => weit(p.vor, k) < 12)) continue
    const d = weit(k, L.start) + Math.min(...L.plaetze.map((p) => weit(p.vor, k)))
    if (d < best) {
      best = d
      um = k
    }
  }
  if (!um) return
  posten(g, M, {
    um,
    n: kappe(g, M, 3, Math.min(3, platz)),
    tag: 'streife',
    radius: 5,
    typ: (i) => (i === 2 ? 'sturm' : i === 1 ? 'schuetze' : 'soldat'),
  })
}

// Verfolger auf dem Rückweg: kommen von den Kreuzungen bei den Häusern und wissen, wo der Spieler ist
function verfolger(g, M) {
  const L = LAGE.get(g),
    platz = MAX - g.enemies().length,
    pp = g.player.pos,
    b = g.bounds
  if (platz < 1) return
  const nah = [...L.kreuzungen].sort((p, q) => weit(p, pp) - weit(q, pp)).slice(0, 3),
    liste = []
  for (const k of nah)
    for (let t = 0; t < 10; t++) {
      const x = Math.max(b.x0 + 5, Math.min(b.x1 - 5, k.x + (g.rnd() - 0.5) * 9)),
        z = Math.max(b.z0 + 5, Math.min(b.z1 - 5, k.z + (g.rnd() - 0.5) * 9))
      if (frei(g, x, z) && Math.hypot(x - pp.x, z - pp.z) > 20) liste.push([x, z])
    }
  if (!liste.length) return
  M.trupp(staerke(g, kappe(g, M, 4, platz)), (i) =>
    g.spawnEnemy({
      area: liste,
      typ: i % 3 === 2 ? 'sturm' : i === 3 ? 'schuetze' : 'soldat',
      alert: true,
      hunt: true,
      trupp: 'verfolger',
    }),
  )
  M.funk('Mara', 'Alle drei erledigt! Raus da, der Rest vom KORDON ist dir auf den Fersen.')
}

// Je Schritt (gedrosselt): Sind zwei Offiziere erledigt, flieht der dritte zu einer fernen Kreuzung
function schritt(g, M, L, dt) {
  if (L.aus || L.flucht) return
  if (g.ergebnis) {
    L.aus = true
    return
  }
  if ((L.takt -= dt) > 0) return
  L.takt = 0.25
  const ziele = g.einsatz?.mission.ziele() || []
  let erledigt = 0
  for (const z of ziele) if (IDS.includes(z.id) && z.status === 'geschafft') erledigt++
  if (erledigt !== 2) return
  const e = L.offiziere.find((o) => o?.alive)
  if (!e) return
  L.flucht = true
  const pp = g.player.pos
  // weg vom Spieler: eine Kreuzung in 50 bis 110 m, die vom Spieler am weitesten liegt (sonst irgendeine ferne)
  const weg = L.kreuzungen.filter((q) => weit(q, e.pos) >= 50 && weit(q, e.pos) <= 110),
    k = (weg.length ? weg : L.kreuzungen).reduce((a, q) => (weit(q, pp) > weit(a, pp) ? q : a))
  e.flieht = { x: k.x, y: 0.1, z: k.z }
  g.toast('Der letzte Kommandant flieht!', 2800)
  M.funk('Tilo', 'Der Letzte türmt! Lass ihn nicht aus dem Viertel.')
}

const offizier = (nr) => ({
  id: IDS[nr],
  typ: 'ausschalten',
  tag: IDS[nr],
  text: `Kommandant ${NAMEN[nr]} ausschalten`,
  parallel: true,
  checkpoint: true,
})

export default {
  id: 'm5',
  name: 'Drei Kommandanten',
  ort: 'Oberstadt, Tag',
  text: 'Varga, Orlo und Thane führen den KORDON im Viertel, jeder aus einem beschlagnahmten Haus. Schalt alle drei aus, die Reihenfolge ist frei – der letzte versucht zu fliehen. Danach zurück zum Ausgangspunkt.',
  epilog: 'Der KORDON hat keine Führung mehr. Jetzt soll es die ganze Stadt erfahren.',
  patch: {
    world: {
      zeit: 'tag',
      viertel: { seed: 12, begehbar: 0.35, maxBegehbar: 3, etagenHaus: 2 },
    },
  },
  par: { zeit: 300, punkte: 2600 },
  schaltetFrei: ['waffe:scharfschuetze', 'aufsatz:laser'],
  ziele: [
    offizier(0),
    offizier(1),
    offizier(2),
    {
      id: 'zurueck',
      typ: 'erreichen',
      ort: 'start',
      r: 4,
      marke: 'Ausgangspunkt',
      text: 'Zurück zum Ausgangspunkt',
    },
  ],

  aufbau(g, M) {
    const L = erkunde(g)
    LAGE.set(g, L)
    // Merkort: die Befehlsstelle des KORDON mit dem Lautsprecherturm, auf der Kreuzung zwischen den drei Offizieren
    const m = L.plaetze.reduce((a, p) => ({ x: a.x + p.vor.x / 3, z: a.z + p.vor.z / 3 }), { x: 0, z: 0 })
    const ks = L.kreuzungen.filter((k) => weit(k, L.start) > 18).sort((a, b) => weit(a, m) - weit(b, m))
    szenen(g, [
      { name: 'sprecher', plaetze: ks.flatMap((k) => [[k.x, k.z - 1.8, 0], [k.x, k.z + 1.8, 180], [k.x - 1.8, k.z, 90]]) },
      { name: 'transporter', an: true, plaetze: ks.slice(0, 1).flatMap((k) => arme(k, undefined, [8, 9.5, 11])).map(([x, z, y]) => [x, z, y + 78]) },
      { name: 'streife', plaetze: ks.slice(0, 2).flatMap((k) => arme(k, undefined, [8, 10, 12])).map(([x, z, y]) => [x, z, y + 60]) },
      { name: 'gitter', plaetze: ks.slice(1, 3).flatMap((k) => arme(k, undefined, [6.6, 8, 10])) },
      { name: 'barrikade', breite: 6, banner: 'bleiben', plaetze: arme(L.start, undefined, [8, 9.5, 11, 13]) },
    ])
    M.ort('start', [L.start.x, 0.1, L.start.z], 4) // mit Höhe: der Rückweg endet auf der Straße
    M.start(L.start)
    if (!M.fortgesetzt) M.nach(1.5, () => M.funk('Mara', 'Drei Häuser, drei Kommandanten. Ohne sie weiß da draußen keiner, was er tun soll.'))
    g.on('step', (dt) => schritt(g, M, L, dt))
  },

  phase: {
    offizier1: (g, M) => stelleAuf(g, M, 0),
    offizier2: (g, M) => stelleAuf(g, M, 1),
    // die dritte Phase läuft als letzte: erst dann stehen alle Trupps, und die Streife nimmt den Rest
    offizier3(g, M) {
      stelleAuf(g, M, 2)
      if (!M.fortgesetzt) streife(g, M)
    },
    zurueck(g, M) {
      M.ring('start', '#6ff0bd')
      g.give('health', 40)
      g.give('ammo')
      verfolger(g, M)
    },
  },
}
