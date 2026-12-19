// Sternensprung: 3D-Hüpfspiel über schwebende Inseln im Abendrot. Pip sammelt 10 Sterne und springt durchs Ziel-Portal
// auf dem Gipfel – mit Bestzeit und dem Geist der Bestzeit als Gegner. Laufzeit 'huepf' (docs/kit-api.md §3 Hüpfspiel),
// Rezept docs/rezepte/huepfspiel.md. Bausteine: insel · block · scheibe · bruecke · wackel · trampolin · band · stacheln ·
// balken · checkpoint · stern · muenze · deko (pos = Oberkante bzw. Fußpunkt, weg/dreh = bewegt sich).
import { defineGame } from '../../src/kit/runtime.js'
import { huepfSetup } from '../../src/kit/huepf/data.js'

const base = huepfSetup()

export default defineGame({
  title: 'Sternensprung',
  pitch: 'Hüpf mit Pip über schwebende Inseln im Abendrot, sammle 10 Sterne und spring durchs Portal auf dem Gipfel – schneller als dein Geist?',
  style: 'toon', quality: 'high',
  graphics: { preset: 'huepf' }, // Grafik-Profil (Ansicht → Grafik-Profil), siehe docs/kit-api.md §6
  ...base,
  assetIdeas: { all: ['Stern', 'Schwebende Insel', 'Comic-Figur'], places: ['Schwebende Insel', 'Wolken'], ground: ['Gras', 'Moos'], sky: ['Sonnenuntergang', 'Abendrot'] },
  world: {
    ...base.world, ground: 'lib:gras_kurz', fogColor: 0xf2c4b4,
    sky: { hdri: 'lib:abendrot', intensity: 0.85, rotateY: 205 },
    light: { elevation: 16, azimuth: 150, color: 0xffb27a, intensity: 4.2, exposure: 0.95, fog: 0.35 },
  },
  level: {
    start: [0, 0, 6], yaw: 0, ziel: [0, 25, -218],
    teile: [
      // 1 Startwiese + Trittsteine
      { typ: 'insel', pos: [0, 0, 0], r: 10 },
      { typ: 'stern', pos: [-6.5, 1.3, -1] },
      { typ: 'muenze', pos: [0, 1, -3], bis: [0, 1, -8], n: 4 },
      { typ: 'block', pos: [0, 0.6, -14], size: [3, 1.2, 3] },
      { typ: 'block', pos: [1.5, 1.4, -19.5], size: [2.6, 1.2, 2.6] },
      { typ: 'block', pos: [3, 2.2, -25], size: [2.6, 1.2, 2.6] },
      { typ: 'stern', pos: [1.5, 5.2, -19.5] },
      { typ: 'insel', pos: [3, 2.5, -35], r: 7 },
      // 2 Fähre über die große Lücke
      { typ: 'block', pos: [3, 2.5, -45], size: [3.4, 0.5, 3.4], weg: [[0, 0, -13]], tempo: 3 },
      { typ: 'stern', pos: [3, 5.6, -51.5] },
      { typ: 'insel', pos: [1, 3, -68], r: 8 },
      { typ: 'checkpoint', pos: [1, 3, -63.5] },
      // 3 Sprungkissen zur Aussichtsinsel (Bonus) · bröckelnde Platten
      { typ: 'trampolin', pos: [-4, 3, -71], kraft: 9.5 },
      { typ: 'insel', pos: [-8, 11, -79], r: 4.5, baeume: 1 },
      { typ: 'stern', pos: [-9, 12.3, -80] },
      { typ: 'wackel', pos: [3.5, 3.4, -79] },
      { typ: 'wackel', pos: [5, 3.8, -84] },
      { typ: 'wackel', pos: [6.5, 4.2, -89] },
      { typ: 'muenze', pos: [3.5, 4.6, -79], bis: [6.5, 5.4, -89], n: 5, bogen: 1 },
      { typ: 'insel', pos: [7, 4.5, -100], r: 8 },
      { typ: 'checkpoint', pos: [7, 4.5, -95] },
      // 4 Förderband gegen die Laufrichtung · Drehplanke
      { typ: 'band', pos: [7, 4.5, -114], size: [2.6, 0.5, 12], yaw: 180, tempo: 3 },
      { typ: 'muenze', pos: [7, 5.6, -110], bis: [7, 5.6, -118], n: 5 },
      { typ: 'block', pos: [7, 5, -127], size: [2.2, 0.5, 10], dreh: 32, mat: 'holz' },
      { typ: 'stern', pos: [7, 7.4, -127] },
      // 5 Insel mit Drehbalken (Stern auf der Nabe) + Wandsprung-Schacht (Stern oben)
      { typ: 'insel', pos: [6, 5.5, -142], r: 9 },
      { typ: 'balken', pos: [4, 5.5, -143], laenge: 9, dreh: 55 },
      { typ: 'stern', pos: [4, 7.5, -143] },
      { typ: 'block', pos: [10.5, 13.5, -138.3], size: [4, 8, 1], mat: 'fels', gras: true },
      { typ: 'block', pos: [10.5, 13.5, -141.7], size: [4, 8, 1], mat: 'fels', gras: true },
      { typ: 'stern', pos: [10.5, 14.8, -140] },
      // 6 Aufzug zur hohen Insel
      { typ: 'scheibe', pos: [3, 5.6, -153], r: 1.6, weg: [[0, 8, 0]], tempo: 2.2 },
      { typ: 'insel', pos: [2, 14, -164], r: 8 },
      { typ: 'checkpoint', pos: [2, 14, -159.5] },
      { typ: 'stacheln', pos: [-2.5, 14, -166], size: [3, 3] },
      // 7 Auf-und-ab-Scheiben
      { typ: 'scheibe', pos: [0, 14, -177], r: 1.5, weg: [[0, 2.5, 0]], tempo: 1.6 },
      { typ: 'scheibe', pos: [-3, 15.5, -183], r: 1.5, weg: [[0, -2.5, 0]], tempo: 1.6 },
      { typ: 'scheibe', pos: [0, 16.5, -189], r: 1.5, weg: [[0, 2.5, 0]], tempo: 1.6 },
      { typ: 'stern', pos: [-3, 19.6, -183] },
      // 8 Vorgipfel mit Stacheln + Sprungkissen hinauf zum Gipfel
      { typ: 'insel', pos: [1, 18, -200], r: 6.5 },
      { typ: 'stacheln', pos: [2.4, 18, -201.2], size: [3.6, 1.2] },
      { typ: 'muenze', pos: [-1.6, 19, -196], bis: [-1.6, 19, -202], n: 4 },
      { typ: 'trampolin', pos: [1, 18, -204], kraft: 9 },
      { typ: 'insel', pos: [0, 25, -214], r: 9, baeume: 2 },
      { typ: 'stern', pos: [-5, 26.3, -219] },
      // Bonus: kleine Wolkenscheibe neben dem Gipfel (Doppelsprung + Dash)
      { typ: 'scheibe', pos: [15, 26, -208], r: 1.4 },
      { typ: 'stern', pos: [15, 27.3, -208] },
    ],
  },
  on: {
    start(g) { g.toast('Hol alle 10 Sterne – ab ins Portal!', 2600) },
  },
})
