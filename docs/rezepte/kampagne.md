# Rezept: Kampagne (Missionen, Sterne, Freischaltungen)

Ein Spiel mit `kampagne` im Spec bekommt vom Hub Missionswahl, Schwierigkeit, Pause- und Abschluss-Schirm, Musik und einen Spielstand (kit-api §12). Vollständiges Beispiel: `games/haeuserkampf/` (sechs Einsätze, je einer in `missionen/mN.js`). Fertig angebunden sind Zu Fuß (dieses Rezept) sowie Trail, Rallye und Hüpf (Uhr, Zieleinlauf, Sterne; kit-api §12, Beispiele `games/rallye/kampagne.js`, `games/downhill/kampagne.js`, `games/sternensprung/kampagne.js`).

Kleinstes Beispiel mit zwei Missionen – eine Kreuzung räumen, dann ein Funkgerät einschalten und die Stellung halten:

```js
import { footSetup } from '../../src/kit/foot/data.js'
import { defineKampagne } from '../../src/kit/mission.js'
import { starteEinsatz } from '../../src/kit/foot/einsatz.js'
const base = footSetup({ main: 'gewehr', weapons: ['gewehr', 'pistole', 'granate'], on: ['griff'] })
// Plätze kommen aus der Welt, nicht aus festen Zahlen: vom Start (eine Kreuzung) die Straße entlang zur Stadtmitte.
// Der Stand gehört zum laufenden Spiel (g), nicht zur Datei – nach einem Neustart gibt es ein neues g.
const LAGE = new WeakMap()
function strasse(g) {
  const { x, z } = g.player.pos, r = z > 0 ? -1 : 1
  const L = { x, z, yaw: r < 0 ? 0 : 180, vor: m => [x, z + r * m] }   // yaw in Grad, 0 = Blick nach −z
  LAGE.set(g, L)
  return L
}

const kampagne = defineKampagne({
  titel: 'Kreuzung',
  startFrei: ['waffe:gewehr', 'waffe:pistole', 'waffe:granate', 'aufsatz:griff'],
  missionen: [
    { id: 'm1', name: 'Vorposten', ort: 'Kreuzung, Abend', text: 'Schalte den Vorposten aus und geh zum Sammelpunkt.',
      par: { zeit: 45, punkte: 2800 }, schaltetFrei: ['waffe:mp'],          // par braucht beide Werte (Sterne hängen an punkte)
      ziele: [
        { id: 'posten', typ: 'ausschalten', tag: 'posten', text: 'Vorposten ausschalten', checkpoint: true },
        { id: 'sammeln', typ: 'erreichen', ort: 'sammelpunkt', r: 4, text: 'Zum Sammelpunkt' },
      ],
      aufbau(g, M) {                                                       // Welt und Orte; läuft auch ab Checkpoint
        const L = strasse(g), [x, z] = L.vor(28)
        M.ort('sammelpunkt', L.vor(40), 4); M.ring('sammelpunkt'); M.start(L)
        if (M.fortgesetzt) return                                          // der Vorposten ist dann schon erledigt
        M.trupp(4, (i, n) => M.tag(g.spawnEnemy({ pos: [x + (i - (n - 1) / 2) * 2.5, z], yaw: L.yaw + 180, hold: true }), 'posten'))
      },
    },
    { id: 'm2', name: 'Funkspruch', ort: 'Kreuzung, Nacht', text: 'Schalte das Funkgerät ein und halte die Stellung.',
      patch: { world: { zeit: 'nacht' } },                                 // legt sich für diese Mission über den Spec
      par: { zeit: 75, punkte: 3000 }, schaltetFrei: ['aufsatz:rotpunkt'],
      ziele: [
        { id: 'funk', typ: 'benutzen', ort: 'funk', dauer: 3, abbruchBeiTreffer: true, marke: 'Funkgerät', text: 'Funkgerät einschalten (E halten)' },
        { id: 'halten', typ: 'halten', ort: 'funk', r: 12, dauer: 45, maxDraussen: 8, parallel: true, text: 'Stellung halten' },
        { id: 'schnell', typ: 'ausschalten', tag: 'welle', frist: 40, optional: true, parallel: true, text: 'Angreifer in 40 s ausschalten' },
      ],
      aufbau(g, M) {
        const L = strasse(g), [x, z] = L.vor(12)
        g.addBox({ x, z, w: 0.6, h: 1, d: 0.4, mat: 'lib:metall_gebuerstet' })
        M.ort('funk', L.vor(11), 2.2); M.ring('funk'); M.start(L)
      },
      phase: {                                                             // läuft, sobald das Ziel aktiv wird
        halten(g, M) {
          const [x, z] = LAGE.get(g).vor(58)
          M.trupp(5, (i, n) => M.tag(g.spawnEnemy({ pos: [x + (i - (n - 1) / 2) * 2.5, z], typ: i === 0 ? 'schwer' : 'sturm', alert: true, hunt: true }), 'welle'))
        },
      },
    },
  ],
})

export default defineGame({
  title: 'Kreuzung', pitch: 'Zwei Einsätze an einer Kreuzung.', style: 'realistic', quality: 'high', ...base,
  loadout: { ...base.loadout, schrank: ['gewehr', 'mp', 'pistole', 'granate'], max: 3, mp: { rotpunkt: true } },
  rules: { mode: 'free' },
  world: { zeit: 'abend', ground: { texture: 'lib:asphalt_alt', tile: 4 }, viertel: { seed: 3, bloecke: [3, 3], begehbar: 0.3, maxBegehbar: 3 } },
  kampagne,
  leistung: { low: 60, medium: 60, high: 90, ultra: 60 },                  // Soll-Bildrate je Grafikstufe (Knopf „Probespiel“)
  on: {
    start(g, zustand) { g.einsatz = starteEinsatz(g, kampagne, { zustand }) },   // zustand = „Ab Checkpoint“ oder Neuladen
    saveRun: g => g?.einsatz?.zustand(),
  },
})
```

- **Ablauf**: Ziele laufen der Reihe nach; `parallel: true` an zwei oder mehr aufeinanderfolgenden Zielen (an jedem davon) = zugleich, `optional: true` = Nebenziel (blockiert nicht, bringt Punkte). `frist` zählt ab Aktivwerden des Ziels, die Uhr steht oben in der Mitte. Sind alle Pflicht-Ziele geschafft, endet der Einsatz mit „Einsatz geschafft“.
- **Ziel-Typen**: `ausschalten` (alle Gegner mit dem `tag` – per `M.tag(e, name)` zuordnen; die letzten drei bekommen eine Raute) · `erreichen` (`ort`, `r`) · `benutzen` (`ort`, `dauer`: E halten, Balken läuft; `abbruchBeiTreffer`) · `halten` (`dauer`, mit `ort` im Kreis bleiben, höchstens `maxDraussen` s draußen) · `begleiten` (`wer: 'geisel'`, `ort`; Figur aus `M.geisel(ortKey)`, sie folgt mit `e.folge = g.player`, ihr Tod = gescheitert).
- **Orte**: `M.ort(key, [x, z] | [x, y, z], r)` – mit `y` zählt auch das Geschoss. Plätze aus der Stadt holen (`g.city.strassen`, `g.houses[i].spawns`, `g.cars`), nicht raten: `games/haeuserkampf/orte.js` zeigt Kampfstraße, Kreuzung, Haus und „ist hier frei?“.
- **Gegner je Abschnitt**: in `phase[zielId]` aufstellen, nicht alle in `aufbau`. `M.trupp(n, fn)` rechnet die Schwierigkeit ein (Rekrut ×0,8, Veteran ×1,25). Außer Sicht aufstellen: `g.spawnEnemy({ area: [[x, z], …], alert: true, hunt: true })`.
- **Zwischenstand**: `checkpoint: true` sichert nach dem Ziel. „Ab Checkpoint“ ruft `aufbau` mit `M.fortgesetzt = true` und danach nur die Phase des aktiven Ziels – was dann noch gebraucht wird (Geisel neben den Spieler, zweiter Trupp), gehört in die Phase. `M.start({ x, z, yaw })` setzt den Startplatz nur beim frischen Start.
- **Freischalten**: Eine Mission geht auf, sobald die davor geschafft ist; `frei: true` = von Anfang an offen. Ausrüstung: `startFrei` + `schaltetFrei` je Mission + `sterneFrei: [{ ab: 9, keys }]`. Der Waffenschrank zeigt Gesperrtes grau mit Grund („nach Mission 1“). `loadout.weapons` nur mit Dingen aus `startFrei` füllen.
- **Wertung**: Punkte aus Zeit (gegen `par.zeit`), Trefferquote, Kopftreffern, erlittenem Schaden, Nebenzielen, mal Stufe; Sterne zählen die Leistung vor dem Stufen-Faktor: 2 ab 60 % von `par.punkte`, 3 ab 100 %. `par` erst schätzen, dann nach dem ersten Durchspielen nachstellen.
- **Welt je Mission**: `patch` darf alles außer `loadout` (z. B. `world.zeit`, `world.nass`, `world.viertel.seed`). Was der Patch setzt, überstimmt die Welt-Regler der Werkstatt – im Regler-`hint` dazusagen.
- **Eigenes im Einsatz**: `g.on('step', dt => …)` für Uhren und Abfragen, `g.on('hit' | 'kill' | 'car', …)`, `M.nach(sek, fn)` für Späteres, `M.scheitere('Text')` für eigene Niederlagen, `g.hud.banner(titel, unter)` und `g.hud.feed(html)` für Meldungen. `M.funk('Mara', 'Text')` zeigt einen Funkspruch (Untertitel und Funk-Klang, höchstens einer je Abschnitt). `epilog: '…'` in der Mission steht nach dem Sieg hinter Zeit und Punkten: So wird aus Missionen eine Geschichte. Zustand je Spiel in einer `WeakMap` an `g` hängen, nicht an die Datei (Neustart = neues `g`).
- **Prüfen**: `npm run build && node tools/probespiel.mjs <slug> --gott` – der Bot spielt jede Mission ohne Bild durch und meldet Fehler, Hänger und Schrittzeit (`--mission m2`, `--stufe leicht`; ohne `--gott` spielt er ehrlich). Im Browser: `await __hub.neustart({ mission: 'm2' })`, `__hub.game().g.einsatz.mission.ziele()`, `__hub.errors()`.
- **Andere Laufzeit anbinden** (Auto, Motorrad, Hüpf): Mission, Speicher, Menü, Musik und Bot sind laufzeitneutral. Die Laufzeit muss liefern: `hud.shell.laeuft()` statt des Start-Bilds abfragen und `hud.shell.beimStart(fn)` anmelden (Ton und Maus-Fang im Klick auf „Einsatz starten“), einen Bus `g.on` mit `'step'` und `'dispose'`, am Ende `g.ergebnis = { geschafft, grund }` und `hud.gameOver(punkte, 0, { title, text, ergebnis })`, `state().mission` aus `on.saveRun`, dazu eine eigene Bindung wie `foot/einsatz.js` (`createMission` mit `env`: `spieler`, `lebend`, `pos`, `haelt`, `ort`, `melde`) und für das Probespiel einen Fahrer (`eingabe`, `fertig`, `befreie`, `versetzt`; Vorbild `foot/bot.js`).

## Rennen und Hüpfen

Dieselben Bausteine tragen auch ein Rennen oder ein Hüpfspiel – nur Wörter, Ziele und Wertung wechseln (kit-api §12, Tabelle „Für alle Genres“):

```js
const kampagne = defineKampagne({
  titel: 'Küstenrallye', startFrei: ['strecke:wald'],
  worte: { einheit: 'Rennen', einheiten: 'Strecken', kopf: 'Strecken', besprechung: 'Streckeninfo', naechste: 'Nächstes Rennen', starten: 'Rennen starten', stufen: ['Leicht', 'Mittel', 'Profi'] },
  missionen: [
    { id: 'wald', name: 'Waldweg', ort: 'Schotter, Morgen', text: 'Unter 1:30 ins Ziel.', par: { zeit: 90, punkte: 2000 }, schaltetFrei: ['strecke:kueste'],
      ziele: [{ id: 'ziel', typ: 'zeit', sek: 90, dann: 'erreichen', text: 'Vor Ablauf ins Ziel' }],   // ohne ort: die Laufzeit ruft erfuelle('ziel') an der Ziellinie
      wertung: s => [{ name: 'Zeit', wert: s.zeit.toFixed(1).replace('.', ',') + ' s', punkte: Math.round(3000 - 20 * s.zeit) }] },
    { id: 'kueste', name: 'Küste', text: 'Sammle fünf Fahnen.', par: { zeit: 120, punkte: 1500 },
      ziele: [{ id: 'fahnen', typ: 'sammeln', tag: 'fahne', anzahl: 5, text: 'Fünf Fahnen' }] },   // Laufzeit: mission.sammle('fahne')
  ],
})
```

- **Ohne Kampagne** (ein einzelnes Rennen): Menü-Schirm `'start'` mit Titel, Satz, Bild und Bestwerten; Bestzeiten mit `createFortschritt(sp, null).rekord('strecke:wald', zeit, { besser: 'kleiner' })`.
- **Alte Bestzeiten** aus eigenen localStorage-Schlüsseln einmal übernehmen: `sp.uebernehmeAlt([{ schluessel: 'alter-schluessel', nach: 'rekorde.strecke:wald', lese: Number }])`.
- **Musik**: `stueckFuer(__hub.laufzeit(), spec)` wählt `'rennen'` für Fahrzeuge und `'huepf'` fürs Hüpfspiel; `spec.musik: 'einsatz'` stellt es um.
