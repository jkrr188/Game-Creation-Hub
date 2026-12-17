// Dreckflug MX: Motocross in der Ego-Sicht. Strecke = Liste aus Geraden und Kurven, Sprünge hängen an den Geraden.
// Zahlen hier einfach ändern: Sprünge höher, Lücken weiter, Motorrad schneller …
import { defineGame } from '../../src/kit/runtime.js'

const pick = (g, list) => list[Math.floor(g.rnd() * list.length)]

export default defineGame({
  title: 'Dreckflug MX',
  pitch: 'Motocross aus der Helmsicht: Anlauf treffen, sauber abheben, im Landehang aufkommen und den Flow halten.',
  runtime: 'moto',
  style: 'realistic', quality: 'high',
  camera: ['ego', 'chase'],
  touchLabels: ['🦸', 'VOLL', '↺'],
  keys: [
    ['W / ↑', 'Gas (antippen = dosieren)'], ['Leertaste', 'Vollgas'], ['S / ↓', 'Bremse'], ['A D', 'lenken'],
    ['W / S in der Luft', 'Gas dreht nach hinten / Bremse nach vorne (lange halten = Salto)'], ['A / D in der Luft', 'Whip'],
    ['Shift', 'Superman, mit A / D zusammen: Nac-Nac – vor der Landung loslassen!'],
    ['C', 'Kamera · R zurück auf Strecke · P Pause'],
  ],

  // Motorrad: Tempo in m/s (W allein: rund 108 km/h, Vollgas: rund 134 km/h). cruise = Gasstellung bei W allein (Leertaste = 1.0)
  // grip = Seitenhalt der Reifen, assist = Ausricht-Hilfe in der Luft
  bike: { topSpeed: 40, accel: 24, cruise: 0.8, brake: 22, turn: 1.6, grip: 16, gravity: 9.81, airPitch: 11, airSpin: 5, assist: 2.2 },

  // Strecke: ['S', Länge, [Hindernisse]] = Gerade, ['L'/'R', Grad, Radius] = Kurve (Anlieger)
  // Die Runde schließt sich von selbst, solange die Kurven zusammen 360 Grad ergeben (rechts minus links).
  // Hindernis-Typen: start, table, double (Extras: fill = Lücke aufgefüllt, bus, cows, ring, name), whoops, rollers, turbo
  track: {
    width: 6,
    cornerSpeed: 22, // angenommenes Tempo am Kurvenausgang (niedriger = leichtere Sprünge)
    runout: 30,     // Platz zum Bremsen vor der Kurve
    // run = Anlauf davor, up = Rampenlänge, h = Höhe, gas: 1 = für Vollgas gebaut (sonst normales Gas).
    // landH = Höhe der Landung (höher als h: Step-up, niedriger: Step-down). Weite und Landehang rechnet der Streckenplaner aus.
    segments: [
      ['S', 0, [
        { at: 8, type: 'start' },
        // 1 Startgerade: Rhythmus, jede Landung führt direkt in die nächste Rampe, dann Step-up
        { run: 60, type: 'double', up: 16, h: 3.8, fill: true },
        { run: 12, type: 'double', up: 16.5, h: 4.2, fill: true },
        { run: 12, type: 'double', up: 15, h: 3.4, landH: 4.8, fill: true, ring: true },
        { run: 14, type: 'double', up: 13, h: 2.8, fill: true },
      ]],
      ['R', 90, 45],
      ['S', 0, [
        // 2 Großer Table, danach Step-down
        { run: 30, type: 'double', up: 16, h: 4, fill: true },
        { run: 12, type: 'double', up: 16, h: 4.2, landH: 2.8, fill: true, ring: true },
      ]],
      ['R', 90, 45],
      ['S', 0, [
        // 3 Über die Busse
        { run: 30, type: 'double', up: 16, h: 4.4, bus: 2 },
        { run: 12, type: 'double', up: 13, h: 2.8, fill: true },
      ]],
      ['L', 90, 45],
      ['S', 0, [
        // 4 Drei gleiche Sprünge im Takt
        { run: 28, type: 'double', up: 14, h: 3, fill: true },
        { run: 10, type: 'double', up: 14, h: 3, fill: true },
        { run: 10, type: 'double', up: 14, h: 3, fill: true, ring: true },
      ]],
      ['R', 90, 45],
      // 5 Anlauf und ein großer Vollgas-Table
      ['S', 0, [{ run: 40, type: 'double', up: 18, h: 4.8, gas: 1, fill: true, ring: true }]],
      ['R', 90, 45],
      ['S', 0, [
        // 6 Die lange Gerade: riesiger Vollgas-Sprung über die Kühe, dann Kette bis ins Ziel
        { run: 60, type: 'double', up: 19, h: 5.2, gas: 1, cows: 3, ring: true, name: 'VOLLGAS' },
        { run: 16, type: 'double', up: 14, h: 3, fill: true },
        { run: 20, type: 'double', up: 16.5, h: 4.4, bus: 2, ring: true },
        { run: 12, type: 'double', up: 15, h: 3.4, fill: true },
        { run: 14, type: 'double', up: 15, h: 3.4, landH: 4.6, fill: true },
      ]],
      ['R', 90, 45],
    ],
  },

  text: {
    crash: ['Sturz!', 'Abflug!'],
    hard: ['Harte Landung'],
    tree: ['Baum getroffen'],
    wall: ['Zu kurz gesprungen'],
    hands: ['Trick zu spät beendet'],
  },

  on: {
    crash(g, why) { g.toast(pick(g, g.text[why] || g.text.crash), 1600) },
    hard(g) { g.toast(pick(g, g.text.hard), 900) },
    bus(g) { g.toast('Busdach-Landung! 🚌', 1400) },
    cow(g) { g.toast('MUUUH! 🐄', 1000) },
    lap(g, l) { g.toast(l.best ? `Neue Bestzeit! ${l.time}` : `Runde ${l.lap} · ${l.time}`, 2200) },
  },
})
