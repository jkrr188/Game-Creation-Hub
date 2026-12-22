// Straßenschlacht als Fabrik: street(arcade) liefert das fertige Spiel „eine Straße in drei Abschnitten freikämpfen“.
// Nach jedem Abschnitt kommt ein Gegenangriff aus den Seitenstraßen; Autos sind Deckung und explodieren nach genug
// Treffern. Straßenrausch (games/strassenrausch) nutzt street(true): Combo-Punkte, mehr Leben, schnellere Gegner.
// Häuserkampf selbst spielt seit der Kampagne die Missionen aus kampagne.js (siehe game.js).
// Option kampagne (defineKampagne): statt der freien Straßenschlacht laufen deren Missionen (starteEinsatz) mit
// derselben Ausrüstung, Welt und denselben Reglern; im Arcade-Modus zählen die Combos weiter. Ohne Option wie bisher.
import { defineGame } from '../../src/kit/spec.js'
import { footSetup } from '../../src/kit/foot/data.js'
import { starteEinsatz } from '../../src/kit/foot/einsatz.js'

// Combo im Einsatz: Abschüsse binnen 6 s verketten, jede dritte Stufe heilt. Ab ×5 ist das Nebenziel 'combo' geschafft.
function rausch(g) {
  let combo = 0,
    letzte = -10
  g.on('kill', () => {
    combo = g.time - letzte <= 6 ? Math.min(12, combo + 1) : 1
    letzte = g.time
    const heilt = combo % 3 === 0
    if (heilt) g.give('health', 20)
    if (combo >= 2) g.toast(`Combo ×${combo}${heilt ? ' · +20 Leben' : ''}`, 800)
    if (combo >= 5) g.einsatz?.mission?.erfuelle('combo')
  })
}

export function street(arcade = false, { kampagne = null } = {}) {
  const base = footSetup({
    main: 'gewehr',
    weapons: ['gewehr', 'schrotflinte', 'pistole', 'granate'],
    attach: ['zielfernrohr', 'schalldaempfer', 'griff', 'laser'],
    on: ['griff'],
  })
  const S = {} // Spielstand (wird in start() neu gesetzt)
  const mmss = (t) => `${Math.floor(t / 60)}:${String(Math.floor(t % 60)).padStart(2, '0')}`

  // Platz frei? (nicht in einem Auto oder einer Betonsperre, Rand = Abstand in m)
  function frei(list, x, z, rand = 0.55) {
    return list.every((a) => {
      const dx = x - a.x,
        dz = z - a.z,
        c = Math.cos(a.yaw),
        s = Math.sin(a.yaw)
      return Math.abs(dx * c - dz * s) > a.w / 2 + rand || Math.abs(dx * s + dz * c) > a.l / 2 + rand
    })
  }
  // Gegner eines Abschnitts: bevorzugt dicht an Autos und Sperren, mit Abstand zueinander. Ab Abschnitt 2 ist ein Schwerer dabei
  function besetzen(g, k) {
    const { x: cx, z0, z1 } = S.teile[k],
      len = z1 - z0,
      da = []
    for (let n = 0; n < spec.mission.gegner; n++) {
      let best = null,
        bs = -1e9
      for (let t = 0; t < 40; t++) {
        const x = cx + (g.rnd() - 0.5) * 9,
          z = z1 - len * ((k ? 0.15 : 0.35) + g.rnd() * (k ? 0.8 : 0.6))
        if (!frei(S.hind, x, z)) continue
        const deck = Math.min(6, ...S.hind.map((a) => Math.hypot(a.x - x, a.z - z) + (z < a.z ? 0 : 2))) // hinter dem Auto ist besser als davor
        const s = -deck + Math.min(5, ...da.map((p) => Math.hypot(p[0] - x, p[1] - z))) * 1.3
        if (s > bs) {
          bs = s
          best = [x, z]
        }
      }
      if (!best) continue
      da.push(best)
      const typ = k && n === 1 ? 'schwer' : n === 3 ? 'sturm' : 'soldat'
      const e = g.spawnEnemy({ pos: best, typ, yaw: (k ? 0 : 180) + (g.rnd() - 0.5) * (k ? 50 : 100), hold: true })
      if (e) e.abschnitt = k
    }
  }
  // Gegenangriff: Trupp aus den Seitenstraßen an der Kreuzung hinter dem Abschnitt, weiß wo der Spieler ist
  function gegenangriff(g, k) {
    const { x: cx, z0 } = S.teile[k],
      n = 3 + k * 2,
      b = g.bounds
    const pp = g.player.pos,
      klemm = (v, a, z) => Math.max(a + 5, Math.min(z - 5, v)),
      kreuz = z0 - 5.5
    // Nachbarstraßen: dort steht der Trupp hinter der Hausecke und kommt erst zur Kreuzung gelaufen
    const neben = [...new Set(g.city.strassen.filter((s) => s.a[0] === s.b[0] && s.a[0] !== cx).map((s) => s.a[0]))]
    for (let i = 0; i < n; i++) {
      const list = []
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
        if (frei(S.hind, x, z) && Math.hypot(x - pp.x, z - pp.z) > 18) list.push([x, z])
      }
      if (!list.length) continue
      const typ = k === S.teile.length - 1 && i < 2 ? 'schwer' : i % 3 === 2 ? 'sturm' : 'soldat'
      const e = g.spawnEnemy({ area: list, typ, alert: true, hunt: true })
      if (e) e.welle = k // nimmt möglichst einen versteckten Platz
    }
  }

  const spec = defineGame({
    title: arcade ? 'Straßenrausch' : 'Häuserkampf',
    pitch: arcade
      ? 'Sechs Sekunden pro Combo. Verkette Abschüsse für Punkte und Heilung.'
      : 'Straßenschlacht zwischen Autos: Stell dir deine Waffen zusammen, kämpf dich durch drei Abschnitte und jag Autos als Bomben hoch.',
    style: 'realistic',
    quality: 'high',
    styleKeys: ['realistic', 'neon', 'comic', 'retro'], // Taste T schaltet im Spiel durch
    // Grafik-Profil + eigene Standardwerte (Ansicht-Tab, docs/kit-api.md §6): klares Bild – wenig Dunst und Glühen,
    // kein weichgezeichnetes indirektes Licht, scharfe Böden
    graphics: {
      preset: 'shooter',
      ssgi: 'off',
      fog: 40,
      bloomAmt: 30,
      bloomThr: 160,
      ssr: 'off',
      ssrAmt: 0,
      aoAmt: 40,
      sharp: 0,
      grainAmt: 0,
      vigAmt: 45,
      contrast: 108,
      aniso: '16',
    },
    ...base,
    assetIdeas: {
      all: ['Sturmgewehr', 'Soldat', 'Schutzweste', 'Autowrack'],
      places: ['Altbau-Straße', 'Straßensperre', 'Kreuzung'],
      ground: ['Asphalt', 'Kopfsteinpflaster'],
      sky: ['Abendrot', 'Nacht'],
    },
    text: { over: 'Ausgeschaltet!' },
    player: { ...base.player, hp: arcade ? 150 : 100, regen: arcade ? 0 : 9, regenDelay: 4 },
    weapons: { ...base.weapons, gewehr: { ...base.weapons.gewehr, adsTime: 0.16 }, raketenwerfer: { reserve: 2 } },
    // schrank = Waffen zur Wahl (Taste E), max = so viele gleichzeitig (Granaten zählen nicht mit)
    loadout: {
      ...base.loadout,
      start: 'gewehr',
      max: 3,
      schrank: ['gewehr', 'mp', 'mg', 'dmr', 'schrotflinte', 'scharfschuetze', 'pistole', 'raketenwerfer', 'granate'],
      gewehr: { zielfernrohr: false, schalldaempfer: false, griff: true, laser: false },
      mp: { rotpunkt: true },
      mg: { griff: true },
      dmr: { zielfernrohr: true },
    },
    enemies: {
      ...base.enemies,
      accuracy: 0.35,
      reaction: 0.6,
      damage: 8,
      sight: 55,
      speed: arcade ? 5 : 3.7,
      drop: 0.5,
      squad: 'stadt',
    },
    rules: { mode: 'free' },
    // Gegner je Abschnitt (3 Abschnitte, dazu Gegenangriffe mit 3, 5 und 7); mit Kampagne die Truppgröße (5 = wie gedacht)
    mission: { gegner: arcade ? 7 : 5 },
    ...(kampagne ? { kampagne, leistung: { low: 60, medium: 60, high: 90, ultra: 60 } } : {}),
    world: {
      zeit: 'abend',
      seed: 1,
      nass: 0.15,
      ground: { texture: 'lib:asphalt_alt', tile: 4 },
      // autos = parkende Autos, sperren = quer stehende Autos mitten auf der Fahrbahn; wenige offene Häuser = mehr Bilder pro Sekunde
      viertel: {
        seed: 1,
        bloecke: [3, 3],
        begehbar: 0.35,
        maxBegehbar: 3,
        autos: 0.8,
        sperren: 1,
        baeume: 0.6,
        etagenHaus: 2,
      },
    },
    tune: [
      ...base.tune.filter((t) => t.group === 'Waffe' || t.group === 'Aufsätze'),
      { group: 'Spieler', key: 'player.speed', label: 'Lauftempo', min: 2, max: 9, step: 0.1, show: 3.6, unit: 'km/h' },
      { group: 'Spieler', key: 'player.jump', label: 'Sprungkraft', min: 2, max: 10, step: 0.1, unit: 'm/s' },
      { group: 'Spieler', key: 'player.hp', label: 'Leben', min: 30, max: 400, step: 10, restart: true },
      { group: 'Spieler', key: 'player.fov', label: 'Sichtfeld', min: 60, max: 100, step: 1, unit: '°' },
      {
        group: 'Gegner',
        key: 'mission.gegner',
        label: kampagne ? 'Truppgröße' : 'Je Abschnitt',
        min: 1,
        max: 8,
        step: 1,
        restart: true,
        hint: kampagne
          ? 'Gegner je Trupp – 5 ist die gedachte Stärke, die Schwierigkeit rechnet obendrauf'
          : 'Gegner in jedem der drei Abschnitte',
      },
      {
        group: 'Gegner',
        key: 'enemies.accuracy',
        label: 'Treffsicherheit',
        min: 0,
        max: 1,
        step: 0.05,
        show: 100,
        unit: '%',
      },
      {
        group: 'Gegner',
        key: 'enemies.reaction',
        label: 'Reaktionszeit',
        min: 0.1,
        max: 2,
        step: 0.05,
        unit: 's',
        hint: 'Weniger = schneller am Abzug',
      },
      {
        group: 'Welt',
        key: 'world.zeit',
        label: 'Tageszeit',
        type: 'choice',
        options: [
          ['tag', 'Tag'],
          ['abend', 'Abend'],
          ['nacht', 'Nacht'],
        ],
        restart: true,
      },
      {
        group: 'Welt',
        key: 'world.nass',
        label: 'Nasse Straße',
        min: 0,
        max: 1,
        step: 0.05,
        show: 100,
        unit: '%',
        hint: 'Pfützen und Spiegelung (Realistisch)',
      },
      {
        group: 'Welt',
        key: 'world.viertel.seed',
        label: 'Stadtteil',
        min: 1,
        max: 50,
        step: 1,
        restart: true,
        hint: 'Andere Zahl = andere Straßen und Autos',
      },
      {
        group: 'Welt',
        key: 'world.viertel.begehbar',
        label: 'Offene Häuser',
        min: 0.1,
        max: 0.6,
        step: 0.05,
        show: 100,
        unit: '%',
        restart: true,
      },
    ],
    keys: [...base.keys, ['E', 'Waffenschrank'], ['T', 'Stil wechseln'], ['F', 'Fotomodus']],

    on: {
      // zustand = Rückgabe von saveRun (Neuladen, „Ab Checkpoint“); g.einsatz liest auch der Pause-Schirm des Hubs
      start(g, zustand) {
        if (kampagne) {
          g.einsatz = starteEinsatz(g, kampagne, { zustand })
          if (arcade && g.einsatz) rausch(g)
          return
        }
        Object.assign(S, {
          combo: 0,
          last: -10,
          alive: new Set(),
          teile: null,
          hind: [],
          k: 0,
          phase: 'sturm',
          pruefT: 0.5,
          phaseT: 0,
          rest: 0,
          won: false,
        })
        const city = g.city
        if (!city?.strassen?.length) return
        // Kampfstraße: eine innere Längsstraße (zwischen den Häuserblocks), von Süden (+z) nach Norden (−z)
        const laengs = city.strassen.filter((s) => s.a[0] === s.b[0]),
          xs = [...new Set(laengs.map((s) => s.a[0]))].sort((a, b) => a - b)
        if (!xs.length) return
        const x = xs[Math.min(xs.length - 1, 1 + (spec.world.viertel.seed % Math.max(1, xs.length - 2)))] // Randstraßen nur, wenn es keine innere gibt
        S.teile = laengs
          .filter((s) => s.a[0] === x)
          .map((s) => ({ x, z0: Math.min(s.a[1], s.b[1]), z1: Math.max(s.a[1], s.b[1]) }))
          .sort((a, b) => b.z1 - a.z1)
        S.hind = (city.autos || []).map((a) => ({ x: a.x, z: a.z, yaw: a.yaw, w: a.w, l: a.l }))
        const start = { x, z: S.teile[0].z1 + 5.5 }
        // Betonsperren: drei als erste Deckung am Start, bis zu drei je Abschnitt
        const sperre = (bx, bz, yaw = 0) => {
          const r = (yaw * Math.PI) / 180
          if (![-1.1, 0, 1.1].every((o) => frei(S.hind, bx + Math.cos(r) * o, bz - Math.sin(r) * o, 0.75))) return
          g.addBox({ x: bx, z: bz, w: 2.4, h: 1.05, d: 0.5, yaw, mat: 'lib:beton_glatt', form: 'betonsperre' })
          S.hind.push({ x: bx, z: bz, yaw: r, w: 2.4, l: 0.5 })
        }
        sperre(x, start.z - 1.6)
        sperre(x - 2, start.z - 3.2, 6)
        sperre(x + 2.2, start.z - 4.6, -8)
        for (const t of S.teile)
          for (const p of [0.2, 0.52, 0.84])
            sperre(x + (g.rnd() - 0.5) * 6, t.z1 - (t.z1 - t.z0) * p, (g.rnd() - 0.5) * 50)
        // Je Abschnitt ein angeschossenes Auto mitten auf der Straße: qualmt schon – ein paar Treffer und es fliegt hoch
        for (const t of S.teile) {
          const a = (g.cars || []).find((c) => Math.abs(c.x - x) < 2.5 && c.z > t.z0 && c.z < t.z1)
          if (a) a.hp = 170
        }
        g.teleport({ x, z: start.z, yaw: 0 })
        S.teile.forEach((t, k) => besetzen(g, k))
        g.toast(
          arcade
            ? '6 Sekunden pro Abschuss · jede dritte Stufe heilt'
            : 'Nutze die Sperren als Deckung. Nach jedem Abschnitt kommt ein Konter.',
          2600,
        )
      },
      ...(kampagne ? { saveRun: (g) => g?.einsatz?.zustand() } : {}),
      tick(g, dt) {
        if (kampagne || !S.teile || g.over || S.won) return
        const t = S.teile[S.k],
          N = S.teile.length
        S.phaseT += dt
        if ((S.pruefT -= dt) <= 0) {
          S.pruefT = 0.2
          const da = g.enemies().filter((e) => (S.phase === 'sturm' ? e.abschnitt === S.k : e.welle != null))
          if (arcade) {
            const next = new Set(da)
            for (const enemy of S.alive)
              if (!next.has(enemy)) {
                S.combo = g.time - S.last <= 6 ? Math.min(12, S.combo + 1) : 1
                S.last = g.time
                g.score += S.combo * 80
                if (S.combo % 3 === 0) g.give('health', 20)
                g.toast('Combo ×' + S.combo + ' · +' + S.combo * 80, 750)
              }
            S.alive = next
          }
          S.rest = da.length
          // Ziel-Raute auf dem Abschnitt; die letzten zwei Gegner werden einzeln markiert (niemanden suchen müssen)
          const einzeln = da.length <= 2 && S.phaseT > 6
          g.marker('ziel', S.phase === 'sturm' && !einzeln ? { x: t.x, y: 2.6, z: (t.z0 + t.z1) / 2 } : null, {
            text: `Abschnitt ${S.k + 1}`,
          })
          for (let i = 0; i < 2; i++) {
            const e = einzeln && da[i]
            g.marker('rest' + i, e ? { x: e.pos.x, y: e.pos.y + 2.2, z: e.pos.z } : null, {
              text: e?.typ === 'schwer' ? 'Schwerer' : 'Gegner',
              short: '!',
              color: '#ff5a44',
            })
          }
          if (!da.length && S.phaseT > 0.5) {
            S.phaseT = 0
            if (S.phase === 'sturm') {
              g.score += 500
              g.give('health', 50)
              g.give('ammo')
              S.phase = 'konter'
              gegenangriff(g, S.k)
              g.toast(
                S.k === N - 1 ? 'Letzter Gegenangriff – zwei Schwere!' : `Abschnitt ${S.k + 1} frei · Gegenangriff!`,
                2400,
              )
            } else if (S.k < N - 1) {
              S.k++
              S.phase = 'sturm'
              g.give('health', 30)
              g.give('ammo')
              g.toast(`Weiter zu Abschnitt ${S.k + 1} · Munition aufgefüllt`, 2400)
            } else {
              S.won = true
              const zeit = g.time
              g.score += Math.max(0, Math.round(4000 - zeit * 8))
              const r = g.record(arcade ? 'rush' : 'strasse', Math.round(zeit * 10) / 10, { lower: true })
              g.info = `Straße frei · ${mmss(zeit)}`
              g.end({
                title: 'Straße frei!',
                text: `Zeit ${mmss(zeit)}${r.neu ? ' · neue Bestzeit!' : ` · Bestzeit ${mmss(r.best)}`} · ${g.score.toLocaleString('de-DE')} Punkte`,
              })
              return
            }
          }
        }
        g.info =
          (arcade && g.time - S.last < 6 ? '×' + S.combo + ' · ' + Math.ceil(6 - g.time + S.last) + ' s | ' : '') +
          `${S.phase === 'sturm' ? `Abschnitt ${S.k + 1}/${N}` : 'Gegenangriff'} · ${S.rest} Gegner · ${mmss(g.time)}`
      },
    },
  })
  return spec
}
