// Mission 1 „Erste Barrikade“: Der Aufstand im Kesselviertel beginnt. Zwei Straßenabschnitte räumen, den Gegenangriff an der Kreuzung abwehren, zum Sammelpunkt
// am Nordende. Der Einstieg der Kampagne: die Welt-Regler der Werkstatt (Tageszeit, Nässe, Stadtteil) wirken hier voll,
// darum ist der patch leer. Drei kurze Hinweise erklären Rutschen, Lehnen und den Waffenschrank.
import { kampfstrasse, frei, sperre, staerke, szenen, arme } from '../orte.js'

const LAGE = new WeakMap() // g → { str, a2, gesetzt: Set }: gehört zum laufenden Spiel, nicht zur Datei

// Gegner eines Abschnitts: bevorzugt dicht an Autos und Sperren, mit Abstand zueinander. Der erste Abschnitt schaut
// meist weg (der Spieler hat den ersten Schuss), der zweite erwartet ihn mit Rammtrupp und Schildträger.
function besetzen(g, M, k, tag) {
  const L = LAGE.get(g),
    { x: cx, z0, z1 } = L.str.teile[k],
    len = z1 - z0,
    zweiter = tag === 'a2',
    da = []
  const autos = g.city?.autos || []
  M.trupp(staerke(g, 5), (n) => {
    let best = null,
      bs = -1e9
    for (let t = 0; t < 40; t++) {
      const x = cx + (g.rnd() - 0.5) * 9,
        z = z1 - len * ((zweiter ? 0.15 : 0.35) + g.rnd() * (zweiter ? 0.8 : 0.6))
      if (!frei(g, x, z)) continue
      const deck = Math.min(6, ...autos.map((a) => Math.hypot(a.x - x, a.z - z) + (z < a.z ? 0 : 2))) // hinter dem Auto ist besser als davor
      const s = -deck + Math.min(5, ...da.map((p) => Math.hypot(p[0] - x, p[1] - z))) * 1.3
      if (s > bs) {
        bs = s
        best = [x, z]
      }
    }
    if (!best) return
    da.push(best)
    const typ = zweiter && n === 1 ? 'schwer' : zweiter && n === 2 ? 'schild' : n === 3 ? 'sturm' : 'soldat'
    const yaw = (zweiter ? 0 : 180) + (g.rnd() - 0.5) * (zweiter ? 50 : 100)
    M.tag(g.spawnEnemy({ pos: best, typ, yaw, hold: true }), tag)
  })
  L.gesetzt.add(tag)
}

// Gegenangriff: ein Trupp aus den Seitenstraßen an der Kreuzung hinter dem zweiten Abschnitt. Er weiß, wo der Spieler
// ist, steht aber erst hinter den Hausecken und kommt dann gelaufen.
function gegenangriff(g, M) {
  const L = LAGE.get(g),
    { x: cx, z0 } = L.str.teile[L.a2],
    b = g.bounds,
    pp = g.player.pos,
    kreuz = z0 - L.str.halb
  const klemm = (v, a, z) => Math.max(a + 5, Math.min(z - 5, v))
  const neben = [
    ...new Set((g.city?.strassen || []).filter((s) => s.a[0] === s.b[0] && s.a[0] !== cx).map((s) => s.a[0])),
  ]
  M.trupp(staerke(g, 6), (i) => {
    const liste = []
    for (let t = 0; t < 24; t++) {
      const ecke = neben.length && t % 2
      const x = klemm(
        ecke
          ? neben[Math.floor(g.rnd() * neben.length)] + (g.rnd() - 0.5) * 4
          : cx + (g.rnd() < 0.5 ? -1 : 1) * (24 + g.rnd() * 24),
        b.x0,
        b.x1,
      )
      const z = klemm(
        ecke ? kreuz + (g.rnd() < 0.5 ? -1 : 1) * (9 + g.rnd() * 8) : kreuz + (g.rnd() - 0.5) * 5,
        b.z0,
        b.z1,
      )
      if (frei(g, x, z) && Math.hypot(x - pp.x, z - pp.z) > 18) liste.push([x, z])
    }
    if (!liste.length) return
    const typ = i === 0 ? 'schwer' : i === 3 ? 'schuetze' : i % 3 === 2 ? 'sturm' : 'soldat'
    M.tag(g.spawnEnemy({ area: liste, typ, alert: true, hunt: true }), 'konter') // nimmt möglichst einen versteckten Platz
  })
}

export default {
  id: 'm1',
  name: 'Erste Barrikade',
  ort: 'Kesselviertel, Abend',
  text: 'Seit drei Jahren hält der KORDON, die Sonderpolizei des Direktorats, das Kesselviertel besetzt. Heute holt ihr es zurück. Räum zwei Straßenabschnitte, wehr den Gegenangriff ab und schlag dich zum Sammelpunkt im Norden durch.',
  epilog: 'Die erste Barrikade steht. Aber Mara, eure Stimme am Funk, antwortet nicht mehr.',
  patch: {},
  par: { zeit: 210, punkte: 2600 },
  schaltetFrei: ['waffe:mp', 'aufsatz:rotpunkt'],
  ziele: [
    // ort + marke: Raute über dem Abschnitt, damit die Richtung von Anfang an klar ist
    {
      id: 'abschnitt1',
      typ: 'ausschalten',
      tag: 'a1',
      ort: 'abschnitt1',
      marke: 'Abschnitt 1',
      text: 'Abschnitt 1 freikämpfen',
      checkpoint: true,
    },
    {
      id: 'abschnitt2',
      typ: 'ausschalten',
      tag: 'a2',
      ort: 'abschnitt2',
      marke: 'Abschnitt 2',
      text: 'Abschnitt 2 freikämpfen',
      checkpoint: true,
    },
    {
      id: 'konter',
      typ: 'ausschalten',
      tag: 'konter',
      ort: 'kreuzung',
      marke: 'Kreuzung',
      text: 'Gegenangriff des KORDON abwehren',
    },
    { id: 'sammeln', typ: 'erreichen', ort: 'sammelpunkt', r: 4, text: 'Zum Sammelpunkt der Kesselwehr' },
  ],

  aufbau(g, M) {
    const str = kampfstrasse(g),
      { x, teile, start } = str
    const L = { str, a2: Math.min(1, teile.length - 1), gesetzt: new Set() }
    LAGE.set(g, L)
    // Merkort: der umgestürzte, brennende Mannschaftswagen am Nordende. Dazwischen eine Sperre des KORDON, die überrannt wurde
    const { nord, halb } = str,
      kreuz = { x, z: teile[L.a2].z0 - halb }
    szenen(g, [
      { name: 'gekippt', notfalls: true, plaetze: [[nord.x + 0.4, nord.z - 7.6, 8], [nord.x + 0.4, nord.z - 9, -6], ...arme(nord, ['west', 'ost'], [8.5, 10], -1)] },
      { name: 'transporter', brand: true, plaetze: [[kreuz.x + 7.2, kreuz.z + 1.6, 64], [kreuz.x - 7.2, kreuz.z - 1.6, 64], [kreuz.x + 8.4, kreuz.z - 1.4, 100]] },
      { name: 'gitter', um: 0.4, plaetze: arme(kreuz, ['west', 'ost'], [6.6, 7.6, 9, 11]) },
      { name: 'barrikade', breite: 6, banner: 'viertel', plaetze: arme({ x, z: teile[0].z0 - halb }, ['west', 'ost'], [7.4, 8.6, 10, 12, 14]) },
    ])
    // Betonsperren: drei als erste Deckung am Start, bis zu drei je Abschnitt
    sperre(g, x, start.z - 1.6)
    sperre(g, x - 2, start.z - 3.2, 6)
    sperre(g, x + 2.2, start.z - 4.6, -8)
    for (const t of teile)
      for (const p of [0.2, 0.52, 0.84])
        sperre(g, x + (g.rnd() - 0.5) * 6, t.z1 - (t.z1 - t.z0) * p, (g.rnd() - 0.5) * 50)
    // Je Abschnitt ein angeschossenes Auto auf der Straße: ein paar Treffer und es fliegt hoch
    for (const t of teile) {
      const a = (g.cars || []).find((c) => Math.abs(c.x - x) < 2.5 && c.z > t.z0 && c.z < t.z1)
      if (a) a.hp = 170
    }
    const t1 = teile[0],
      t2 = teile[L.a2]
    M.ort('abschnitt1', [x, 1.1, (t1.z0 + t1.z1) / 2])
    M.ort('abschnitt2', [x, 1.1, (t2.z0 + t2.z1) / 2])
    M.ort('kreuzung', [x, 1.1, t2.z0 - str.halb])
    M.ort('sammelpunkt', [str.nord.x, str.nord.z], 4)
    M.ring('sammelpunkt')
    M.start(start)
    // Beide Abschnitte stehen von Anfang an (niemand taucht vor den Augen des Spielers auf). Ab Zwischenstand setzen
    // die Phasen nur noch, was dann gebraucht wird.
    if (M.fortgesetzt) return
    besetzen(g, M, 0, 'a1')
    besetzen(g, M, L.a2, 'a2')
    const handy = !!g.hud?.hasTouch
    M.nach(1.5, () => M.funk('Mara', 'Hier Mara. Die Streifen rechnen nicht mit uns. Hol uns die Straße zurück.'))
    M.nach(7.5, () => g.toast(handy ? 'Im Lauf ducken: rutschen' : 'Sprint, dann C: rutschen', 3000))
    if (!handy) M.nach(19, () => g.toast('Beim Zielen Q / E: lehnen', 3000))
  },

  phase: {
    abschnitt1(g, M) {
      if (!LAGE.get(g).gesetzt.has('a1')) besetzen(g, M, 0, 'a1')
      if (!M.lebend('a1')) M.erfuelle('abschnitt1') // kein freier Platz auf der Straße
    },
    abschnitt2(g, M) {
      const L = LAGE.get(g)
      if (!L.gesetzt.has('a2')) besetzen(g, M, L.a2, 'a2') // ab Zwischenstand
      if (!M.lebend('a2')) return M.erfuelle('abschnitt2') // schon aus der Ferne erledigt
      g.give('health', 40)
      g.give('ammo')
      M.funk('Mara', 'Vorn steht ein Schildträger. Triff ihn von der Seite – oder wenn er schießt.')
      M.nach(7, () => g.toast(g.hud?.hasTouch ? 'Knopf SCHRANK: Waffen wechseln' : 'Taste E: Waffenschrank', 3000)) // nach der Ziel-Einblendung
    },
    konter(g, M) {
      gegenangriff(g, M)
      M.funk('Mara', 'Sie kommen aus den Seitenstraßen! Ein Glas blitzt – das ist ihr Scharfschütze. Runter!')
      if (!M.lebend('konter')) return M.erfuelle('konter') // kein Platz für den Trupp gefunden
      g.give('health', 40)
      g.give('ammo')
    },
    sammeln(g, M) {
      M.funk('Mara', 'Der KORDON steht vor meiner Tür. Macht ohne mich wei—')
    },
  },
}
