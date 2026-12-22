// Sternensprung: 3D-Hüpfspiel über schwebende Inseln, drei Level als Kampagne (kampagne.js, Level in level/).
// Pip sammelt Sterne und springt durchs Ziel-Portal – mit Bestzeit und Geist je Level. Laufzeit 'huepf' (docs/kit-api.md §3 Hüpfspiel),
// Rezept docs/rezepte/huepfspiel.md. Bausteine: insel · block · scheibe · bruecke · wackel · trampolin · band · stacheln ·
// balken · checkpoint · stern · muenze · deko (pos = Oberkante bzw. Fußpunkt, weg/dreh = bewegt sich).
import { defineGame } from '../../src/kit/spec.js'
import { huepfSetup } from '../../src/kit/huepf/data.js'
import { inseln } from '../sternensprung/level/inseln.js'
import { kampagne } from '../sternensprung/kampagne.js'

const base = huepfSetup()

export default defineGame({
  title: 'Sternensprung',
  pitch: 'Hüpf mit Pip durch drei Level über schwebende Inseln, sammle Sterne und spring durchs Portal – schneller als dein Geist?',
  style: 'toon', quality: 'high',
  graphics: { preset: 'huepf' }, // Grafik-Profil (Ansicht → Grafik-Profil), siehe docs/kit-api.md §6
  ...base,
  assetIdeas: { all: ['Stern', 'Schwebende Insel', 'Comic-Figur'], places: ['Schwebende Insel', 'Wolken'], ground: ['Gras', 'Moos'], sky: ['Sonnenuntergang', 'Abendrot'] },
  world: {
    ...base.world, ground: 'lib:gras_kurz', fogColor: 0xf2c4b4,
    sky: { hdri: 'lib:abendrot', intensity: 0.85, rotateY: 205 },
    light: { elevation: 16, azimuth: 150, color: 0xffb27a, intensity: 4.2, exposure: 0.95, fog: 0.35 },
  },
  level: inseln,
  kampagne,
  on: {
    start(g) { g.toast(`Hol alle ${g.starsTotal} Sterne – ab ins Portal!`, 2600) },
  },
})
