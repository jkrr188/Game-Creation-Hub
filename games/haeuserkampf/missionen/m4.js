// Mission 4 „Der Kessel hält“: die zentrale Kreuzung drei Minuten halten (14 m, höchstens 10 s am Stück draußen).
// 20 s Vorbereitung, dann vier Wellen aus wechselnden Straßen: Welle 2 flankiert durch ein Haus, Welle 3 bringt Rammtrupp
// und Schildträger, Welle 4 kommt von allen Seiten. Nie mehr als zwölf Gegner zugleich – der Rest rückt nach, sobald Platz ist.
// Vier Betonsperren um die Mitte, zwei Munitionskisten zum Nachfüllen. Abend mit dichtem Dunst.
import { kreuzung, haus, sperre, frei, staerke, szenen, arme } from '../orte.js'

const MAX = 12 // so viele Gegner höchstens gleichzeitig
const RADIUS = 14

// Zeitplan in Sekunden nach dem Start. gruppen: [Seite oder 'haus', Köpfe, Typ je Kopf]
const normal = (i) => (i % 4 === 3 ? 'sturm' : 'soldat')
const mitSchwerem = (i) => (i === 0 ? 'schwer' : i === 2 ? 'schild' : normal(i))
const mitSchuetze = (i) => (i === 1 ? 'schuetze' : normal(i))
const mitSchild = (i) => (i === 0 ? 'schild' : normal(i))
const WELLEN = [
  {
    ab: 20,
    text: 'Welle 1 – sie kommen von Norden',
    gruppen: [['nord', 6, normal]],
  },
  {
    ab: 60,
    text: 'Welle 2 – von Osten und aus dem Haus',
    ohneHaus: 'Welle 2 – von Osten und Westen',
    gruppen: [
      ['ost', 5, mitSchuetze],
      ['haus', 3, () => 'sturm'],
    ],
  },
  {
    ab: 100,
    text: 'Welle 3 – von Süden, mit Rammtrupp',
    gruppen: [['sued', 7, mitSchwerem]],
  },
  {
    ab: 140,
    text: 'Letzte Welle – von allen Seiten!',
    gruppen: [
      ['nord', 3, mitSchild],
      ['west', 3, mitSchwerem],
      ['sued', 3, mitSchuetze],
      ['ost', 3, normal],
    ],
  },
]

// Sammelplätze je Himmelsrichtung: hinter den Ecken der nächsten Kreuzung in dieser Richtung, damit die Trupps
// um die Ecke kommen und nicht auf offener Straße erscheinen. Ohne Nachbarkreuzung: 40 m die Straße hinunter.
function sammelplaetze(g, k) {
  const s = g.city?.strassen || [],
    b = g.bounds
  const xs = [...new Set(s.filter((q) => q.a[0] === q.b[0]).map((q) => q.a[0]))],
    zs = [...new Set(s.filter((q) => q.a[1] === q.b[1]).map((q) => q.a[1]))]
  const davor = (liste, v) => liste.filter((q) => q < v - 20).sort((p, q) => q - p)[0],
    danach = (liste, v) => liste.filter((q) => q > v + 20).sort((p, q) => p - q)[0]
  const klemm = (v, a, z) => Math.max(a + 6, Math.min(z - 6, v))
  // um einen Punkt: entlang der Querachse versetzt (hinter der Hausecke), sonst auf der Straße selbst
  const um = (x, z, laengs, ecke) => {
    const liste = []
    for (let t = 0; t < 18; t++) {
      const quer = ecke ? (t % 2 ? 1 : -1) * (8 + g.rnd() * 9) : (g.rnd() - 0.5) * 7,
        lang = (g.rnd() - 0.5) * (ecke ? 6 : 10)
      const px = klemm(x + (laengs ? quer : lang), b.x0, b.x1),
        pz = klemm(z + (laengs ? lang : quer), b.z0, b.z1)
      if (frei(g, px, pz) && Math.hypot(px - k.x, pz - k.z) > RADIUS + 14) liste.push([px, pz])
    }
    return liste
  }
  const arm = (nx, nz, dx, dz) =>
    nx != null && nz != null ? um(nx, nz, dz !== 0, true) : um(k.x + dx * 40, k.z + dz * 40, dz !== 0, false)
  return {
    nord: arm(k.x, davor(zs, k.z), 0, -1),
    sued: arm(k.x, danach(zs, k.z), 0, 1),
    west: arm(davor(xs, k.x), k.z, -1, 0),
    ost: arm(danach(xs, k.x), k.z, 1, 0),
  }
}

// Das offene Haus, das der Kreuzung am nächsten liegt (höchstens 70 m): von dort kommt die Flanke der zweiten Welle
function flankenHaus(g, k) {
  let best = null,
    bd = 70
  for (let n = 0; n < (g.houses || []).length; n++) {
    const h = haus(g, { n })
    if (!h) break
    const d = Math.hypot(h.vor.x - k.x, h.vor.z - k.z)
    if (d < bd && d > RADIUS + 6) {
      bd = d
      best = h
    }
  }
  if (!best) return null
  const unten = best.raeume.filter((r) => r.etage === 0).map((r) => r.pos)
  return unten.length ? unten : null
}

function starteWelle(g, M, L, nr) {
  const w = WELLEN[nr]
  L.welle = nr + 1
  for (const [seite, n, typ] of w.gruppen) {
    const imHaus = seite === 'haus' && L.hausPlatz
    // ohne offenes Haus kommt die Flanke aus dem Westen
    const liste = imHaus ? L.hausPlatz : L.arme[seite === 'haus' ? 'west' : seite]
    if (!liste.length) continue
    M.trupp(staerke(g, n), (i) => L.wartend.push({ liste, typ: typ(i), trupp: `w${nr}${seite}` }))
  }
  g.toast(L.hausPlatz ? w.text : w.ohneHaus || w.text, 2800)
  if (nr === 3) M.funk('Mara', 'Sie kommen von überall! Nur noch diese eine Welle – halt durch!')
  g.hud?.feed?.(`Welle <em>${L.welle} von ${WELLEN.length}</em>`)
}

// Je Schritt: Nachrücker aufstellen, sobald Platz ist, und Munition an den Kisten ausgeben
function schritt(g, L, dt) {
  if (L.aus) return
  if (g.ergebnis) {
    L.aus = true
    return
  }
  for (const k of L.kisten) k.pause -= dt
  if ((L.takt -= dt) > 0) return
  L.takt = 0.4
  let platz = MAX - g.enemies().length
  while (platz-- > 0 && L.wartend.length) {
    const w = L.wartend.shift()
    g.spawnEnemy({
      area: w.liste,
      typ: w.typ,
      alert: true,
      hunt: true,
      trupp: w.trupp,
    })
  }
  const p = g.player
  if (!p?.alive) return
  for (const k of L.kisten) {
    if (k.pause > 0 || Math.hypot(p.pos.x - k.x, p.pos.z - k.z) > 1.7) continue
    k.pause = 25
    g.give('ammo')
    g.toast('+ Munition', 900)
  }
}

export default {
  id: 'm4',
  name: 'Der Kessel hält',
  ort: 'Große Kreuzung, Abend',
  text: 'Der KORDON schickt alles, was er hat. Halt die große Kreuzung drei Minuten, bis die Barrikaden dahinter stehen. Vier Wellen greifen an, die letzte von allen Seiten. Nach zehn Sekunden außerhalb ist die Stellung verloren.',
  epilog: 'Die Kreuzung hat gehalten. Zum ersten Mal zieht sich der KORDON zurück.',
  patch: { world: { zeit: 'abend', light: { fog: 0.8 } } },
  par: { zeit: 180, punkte: 2400 },
  schaltetFrei: ['waffe:mg', 'aufsatz:erweitertes_magazin'],
  ziele: [
    {
      id: 'halten',
      typ: 'halten',
      ort: 'kreuzung',
      r: RADIUS,
      dauer: 180,
      maxDraussen: 10,
      marke: 'Stellung',
      text: 'Große Kreuzung halten',
    },
  ],

  aufbau(g, M) {
    const k = kreuzung(g, 0)
    // Merkort: der Turm der Bewohner mitten auf der Kreuzung; Barrikaden in zwei Armen lassen die Gehwege frei
    const turm = szenen(g, [
      { name: 'turm', notfalls: true, plaetze: [[k.x, k.z, 0]] },
      { name: 'barrikade', breite: 6, banner: 'strasse', plaetze: arme(k, ['nord'], [11, 12.5, 14, 16]) },
      { name: 'barrikade', breite: 6, banner: 'sperre', brand: false, plaetze: arme(k, ['west'], [11, 12.5, 14, 16]) },
      { name: 'transporter', brand: true, plaetze: arme(k, ['ost'], [13, 15, 17]).map(([x, z, y]) => [x, z, y + 70]) },
    ])
    // Lage dieses Einsatzes: Sammelplätze je Seite, Plätze im Flankenhaus, wartende Nachrücker, Kisten
    const L = {
      arme: sammelplaetze(g, k),
      hausPlatz: flankenHaus(g, k),
      wartend: [],
      kisten: [],
      takt: 0,
      welle: 0,
      aus: false,
    }
    M.ort('kreuzung', [k.x, 0.1, k.z], RADIUS)
    M.ring('kreuzung')
    // Vier Sperren als Stellung um die Mitte; steht dort ein Auto, rückt die Sperre ein Stück weiter
    for (const [dx, dz, yaw] of [
      [turm ? 3.4 : 0, -4.8, turm ? -30 : 0],
      [turm ? -3.4 : 0, 4.8, turm ? -30 : 0],
      [-4.8, turm ? -2.6 : 0, turm ? 60 : 90],
      [4.8, turm ? 2.6 : 0, turm ? 60 : 90],
    ])
      for (const f of [1, 1.45, 0.6, 1.9]) if (sperre(g, k.x + dx * f, k.z + dz * f, yaw)) break
    // Zwei Munitionskisten in der Mitte: im Vorbeigehen auffüllen, danach 25 s Pause
    for (const [dx, dz, yaw] of [
      [turm ? -3.6 : -1.3, turm ? 1.2 : 1.1, 20],
      [turm ? 3.6 : 1.4, turm ? -1.2 : -1.2, -15],
    ]) {
      let x = k.x + dx,
        z = k.z + dz
      for (let t = 0; t < 12 && !frei(g, x, z, 0.6); t++) {
        x = k.x + (g.rnd() - 0.5) * 7
        z = k.z + (g.rnd() - 0.5) * 7
      }
      g.addBox({
        x,
        z,
        w: 0.75,
        h: 0.42,
        d: 0.5,
        yaw,
        mat: 'pickup',
        cover: false,
      })
      L.kisten.push({ x, z, pause: 0 })
    }
    // Start am Südrand der Stellung, nicht in einem Auto
    let sx = k.x
    for (const dx of [0, -2.5, 2.5, -4.5, 4.5]) {
      sx = k.x + dx
      if (frei(g, sx, k.z + 8, 0.8)) break
    }
    M.start({ x: sx, z: k.z + 8, yaw: 0 })
    WELLEN.forEach((w, nr) => M.nach(w.ab, () => starteWelle(g, M, L, nr)))
    M.nach(1.5, () => M.funk('Mara', 'Noch 20 Sekunden. Drei Minuten, dann stehen hinter dir die Barrikaden.'))
    M.nach(9, () => g.toast('Munition liegt an den grünen Kisten', 2800))
    g.on('step', (dt) => schritt(g, L, dt))
  },
}
