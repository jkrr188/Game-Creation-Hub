// Dreckflug MX: Motocross in der Ego-Sicht. Strecke = Liste aus Geraden und Kurven, Sprünge hängen an den Geraden.
// Zahlen hier einfach ändern: Sprünge höher, Lücken weiter, Motorrad schneller …
import { defineGame } from '../../src/kit/runtime.js'

const pick = (g, list) => list[Math.floor(g.rnd() * list.length)]

export default defineGame({
  title: 'Dreckflug MX',
  pitch: 'Motocross aus der Helmsicht: Anlauf treffen, sauber abheben, im Landehang aufkommen und den Flow halten.',
  runtime: 'moto',
  style: 'toon', quality: 'high',
  camera: ['ego', 'chase'],
  touchLabels: ['🦸', '', '↺'],
  keys: [
    ['W / ↑', 'Gas'], ['S / ↓', 'Bremse'], ['A D', 'lenken'],
    ['W / S in der Luft', 'Gewicht vor / zurück (lange halten = Salto)'], ['A / D in der Luft', 'Whip'],
    ['Shift', 'Superman-Trick – vor der Landung loslassen!'],
    ['C', 'Kamera · R zurück auf Strecke · P Pause'],
  ],

  // Motorrad: Tempo in m/s (24 m/s ≈ 86 km/h). grip = Seitenhalt der Reifen, assist = Ausricht-Hilfe in der Luft
  bike: { topSpeed: 24, accel: 12, turn: 1.6, grip: 12.5, gravity: 9.81, airPitch: 9, airSpin: 5, assist: 2.2 },

  // Strecke: ['S', Länge, [Hindernisse]] = Gerade, ['L'/'R', Grad, Radius] = Kurve (Anlieger)
  // Hindernis-Typen: start, table, double (Extras: fill = Lücke aufgefüllt, bus, cows, ring, name), whoops, rollers, turbo
  // Sprungweiten passen zu normalem Tempo: Vollgas aus der Kurve landet im Landehang.
  track: {
    width: 6,
    segments: [
      ['S', 170, [
        { at: 8, type: 'start' },
        { at: 48, type: 'double', up: 11, h: 2.4, gap: 18, landH: 2.4, land: 16, fill: true },
        { at: 108, type: 'double', up: 11, h: 2.8, gap: 20, landH: 2.8, land: 17, fill: true },
      ]],
      ['R', 90, 25],
      ['S', 64, [{ at: 14, type: 'double', up: 10, h: 2.4, gap: 17, landH: 2.4, land: 15, cows: 2, ring: true }]],
      ['R', 90, 25],
      ['S', 170, [
        { at: 16, type: 'double', up: 12, h: 3.2, gap: 18, landH: 3.2, land: 18, bus: 2 },
        { at: 78, type: 'double', up: 9, h: 2, gap: 16, landH: 2, land: 14, fill: true },
        { at: 126, type: 'rollers', n: 3, len: 12, h: 0.9 },
      ]],
      ['R', 90, 25],
      ['S', 64, [{ at: 12, type: 'double', up: 12, h: 3.4, gap: 18, landH: 3.4, land: 18, fill: true, ring: true }]],
      ['R', 90, 25],
    ],
  },

  text: {
    crash: ['AUA!', 'Abflug!', 'Gesicht voran!', 'Das gibt blaue Flecken', 'Schöner Salto … leider ohne Motorrad', 'Der Dreck schmeckt gut', 'Mama guckt besser nicht hin'],
    hard: ['Bandscheibe sagt Hallo', 'KNACK!', 'Harte Landung', 'Uff!'],
    tree: ['Baum-Umarmung!', 'Der Baum war zuerst da'],
    wall: ['Gegen die Wand!', 'Zu kurz gesprungen!'],
    hands: ['Hände an den Lenker!', 'Superman kann nicht landen!'],
  },

  on: {
    crash(g, why) { g.toast(pick(g, g.text[why] || g.text.crash), 1600) },
    hard(g) { g.toast(pick(g, g.text.hard), 900) },
    bus(g) { g.toast('Busdach-Landung! 🚌', 1400) },
    cow(g) { g.toast('MUUUH! 🐄', 1000) },
    lap(g, l) { g.toast(l.best ? `Neue Bestzeit! ${l.time}` : `Runde ${l.lap} · ${l.time}`, 2200) },
  },
})
