// Zwei weitere Strecken als Patch über die Gipfelrunde (game.js): nur was anders ist, steht hier.
// Jede Runde = zwei gleiche Hälften (je 180 Grad), deshalb schließt sie sich von selbst. Gegenüberliegende Geraden mit
// demselben paar-Namen werden gleich lang gerechnet. Einheiten und Hindernisse wie in game.js.

// Farbton für Gelände (grass), Fahrbahn (road), Laub (leaves) und Zubehör (kit) je Stil – auch für die Hub-Stile wie Retro
const STILE = ['realistic', 'goldstunde', 'neon', 'comic', 'lowpoly', 'retro', 'toon', 'miniatur', 'aquarell', 'gemalt', 'noir', 'regen', 'endzeit', 'frost', 'nebel']
const farben = (standard, eigene) => Object.fromEntries(STILE.map(s => [s, { ...standard, ...eigene[s] }]))

// ---------- Rote Grube: Lehmgrube im Abendlicht ----------
// Form: Gerade, enger 120-Grad-Anlieger, runter in die Grube, Gegenkurve, wieder raus, enger Anlieger. Das Ganze zweimal.
export const ROTE_GRUBE = {
  artStyles: farben({ grass: 0xf0a070, road: 0xe08a5c, leaves: 0xe8c890, kit: 0xffe6d0 }, {
    realistic: { grass: 0xffb48a, road: 0xffa276 },
    goldstunde: { grass: 0xffb07a, road: 0xff9c6c },
    neon: { grass: 0x9a5f86, road: 0xc97aa8, leaves: 0x8a6aa0, kit: 0xffd0ea },
    comic: { grass: 0xe8894a, road: 0xd8622e },
    lowpoly: { grass: 0xd98a5e, road: 0xc0623c },
    retro: { grass: 0xf08c54, road: 0xd8683a },
  }),
  world: {
    berge: { art: 'lehm' }, alpin: false, ort: 'grube', // rote Lehmberge ringsum
    baeume: 0.3, gras: 0.3, grasFarbe: 0xffecd0, // wenige dürre Büschel statt Wiese (Farbe tönt das Halm-Bild)
    hell: 1.3, // das Erd-Bild ist dunkel: Gelände so viel heller (nur Realistisch)
    ground: { texture: 'lib:erde_trocken', tile: 5 },
    // Sonne tief hinter den Hügeln, warmes Streiflicht, rötlicher Dunst
    sky: { hdri: 'lib:abendrot', intensity: 0.6, rotateY: 95 },
    light: { elevation: 17, azimuth: 147, color: 0xffb070, intensity: 4.8, exposure: 0.95, sky: 0xa9a4d8, fog: 0.4, dunst: 0xd2906c, wand: 0.6, kontrast: 0.97, saettigung: 0.88 },
  },
  track: {
    version: 'grube-1', width: 7, hell: 1.95, nass: 0.15, // trockener Lehm, nur in den Rillen dunkler
    bank: 0.55, runout: 24,
    hills: 1, base: 0.4, rand: 1.9, // hoher Rand ringsum = Grubenwand
    snow: null,
    segments: [
      // 1 Startgerade: ein langer Table, dann drei kurze Sprünge im Takt
      ['S', 330, [
        { at: 8, type: 'start' },
        { run: 45, type: 'double', up: 14, h: 2, landH: 2.5, long: 2.4, slow: 0.88, fill: true, name: 'ERDRUTSCH' },
        { run: 20, type: 'double', up: 10, h: 1.7, landH: 1.7, long: 1.9, slow: 0.8, fill: true, name: 'TAKT 1' },
        { run: 16, type: 'double', up: 10, h: 1.7, landH: 1.8, long: 1.9, slow: 0.82, fill: true },
      ], { paar: 'lang' }],
      ['R', 120, 28],
      // 2 Runter in die Grube
      ['S', 150, [
        { run: 22, type: 'double', up: 14, h: 3.2, landH: 3.2, long: 1.7, slow: 0.86, fill: true, ring: true, name: 'GRUBENSPRUNG' },
      ], { paar: 'quer', grade: -0.05 }],
      ['L', 60, 30],
      // 3 Wieder raus: Step-up über die Kante, danach Wellen
      ['S', 150, [
        { run: 18, type: 'double', up: 13, h: 2.4, landH: 3.6, long: 1.7, slow: 0.88, fill: true, name: 'KANTE' },
        { run: 14, type: 'rollers', n: 2, len: 13, h: 0.7 },
      ], { paar: 'quer', grade: 0.05 }],
      ['R', 120, 28],
      // 4 Gegengerade: der größte Sprung der Strecke, danach noch einmal Rhythmus
      ['S', 330, [
        { run: 28, type: 'double', up: 18, h: 4.6, landH: 5.2, long: 1.5, slow: 0.9, gas: 1, fill: true, ring: true, name: 'ROTER RIESE' },
        { run: 22, type: 'double', up: 10, h: 1.7, landH: 1.7, long: 1.9, slow: 0.78, fill: true, name: 'TAKT 2' },
      ], { paar: 'lang' }],
      ['R', 120, 28],
      ['S', 150, [
        { run: 20, type: 'double', up: 13, h: 2.6, landH: 2.8, long: 1.8, slow: 0.86, fill: true, name: 'LEHMFLUG' },
      ], { paar: 'quer', grade: -0.05 }],
      ['L', 60, 30],
      ['S', 150, [
        { run: 20, type: 'double', up: 14, h: 2.8, landH: 3.8, long: 1.7, slow: 0.88, fill: true, ring: true, name: 'RAUS HIER' },
      ], { paar: 'quer', grade: 0.05 }],
      ['R', 120, 28],
    ],
  },
}

// ---------- Waldkessel: nasser Waldboden im Dunst ----------
// Form: Gerade bergauf, weite 150-Grad-Kehre, schräg zurück, Gegenkurve, Quergerade, Rechtskurve. Das Ganze zweimal.
export const WALDKESSEL = {
  artStyles: farben({ grass: 0xa8b884, road: 0xc2ac8c, leaves: 0xc8dcb0, kit: 0xe6eee0 }, {
    realistic: { grass: 0xc2cca2, road: 0xd6cab4, leaves: 0xc6d8b4 },
    goldstunde: { grass: 0xd8c084, road: 0xe0b088, leaves: 0xe8c078 },
    neon: { grass: 0x5f9a94, road: 0x86b8c8, leaves: 0x58a08e, kit: 0xbfeaff },
    comic: { grass: 0x7da044, road: 0xa8703c },
    lowpoly: { grass: 0x6f9a6c, road: 0x9c7450 },
    retro: { grass: 0x9cc06a, road: 0xb08458 },
  }),
  world: {
    berge: { art: 'wald' }, alpin: false, ort: 'wald', // runde, bewaldete Hügel im Dunst
    baeume: 1.7, baumAb: 14, gras: 0.8, // dichter Wald bis nah an die Strecke
    hell: 1.35,
    ground: { texture: 'lib:waldboden', tile: 4 },
    // Bedeckter Vormittag: weiches, kühles Licht durch die Wipfel, grüngrauer Dunst zwischen den Bäumen
    sky: { hdri: 'lib:mittag_wolken', intensity: 0.7, rotateY: 74 },
    light: { elevation: 40, azimuth: 130, color: 0xf2f3dc, intensity: 3.6, exposure: 1.05, sky: 0xa9c4c0, fog: 1.5, dunst: 0x93a99a, wand: 1, kontrast: 0.98, saettigung: 0.85 },
  },
  track: {
    version: 'wald-1', width: 6.5, bank: 0.5, runout: 26, hell: 1.6, nass: 1, // nach dem Regen: Wasser in den Rillen
    surface: { texture: 'lib:schlamm_nass', tile: 4 },
    hills: 2.2, base: 0.6, rand: 1.3,
    snow: null,
    segments: [
      // 1 Bergauf aus dem Gatter: zwei Step-ups hintereinander
      ['S', 280, [
        { at: 8, type: 'start' },
        { run: 44, type: 'double', up: 13, h: 1.9, landH: 2.8, long: 2.2, slow: 0.88, fill: true, name: 'WURZELSPRUNG' },
        { run: 24, type: 'double', up: 15, h: 3, landH: 4.4, long: 1.6, slow: 0.88, fill: true, ring: true, name: 'HOCHSTAND' },
      ], { paar: 'lang', grade: 0.045 }],
      ['R', 150, 34],
      // 2 Schräg hinunter: ein weiter Flug, dann Wellen
      ['S', 170, [
        { run: 22, type: 'double', up: 14, h: 3, landH: 3, long: 1.8, slow: 0.86, fill: true, name: 'SCHNEISE' },
        { run: 14, type: 'rollers', n: 2, len: 14, h: 0.7 },
      ], { paar: 'schraeg', grade: -0.03 }],
      ['L', 60, 34],
      // 3 Quer durch den Kessel: viele Wellen für den Wheelie
      ['S', 130, [
        { run: 22, type: 'rollers', n: 5, len: 14, h: 0.7 },
      ], { paar: 'quer' }],
      ['R', 90, 34],
      // 4 Bergab: der große Riese, dann der Farnhüpfer
      ['S', 280, [
        { run: 28, type: 'double', up: 17, h: 4.2, landH: 4.6, long: 1.6, slow: 0.9, gas: 1, fill: true, ring: true, name: 'BAUMWIPFEL' },
        { run: 20, type: 'double', up: 11, h: 1.8, landH: 2, long: 1.9, slow: 0.82, fill: true, name: 'FARNHÜPFER' },
      ], { paar: 'lang', grade: -0.045 }],
      ['R', 150, 34],
      ['S', 170, [
        { run: 22, type: 'double', up: 14, h: 2.6, landH: 3.8, long: 1.7, slow: 0.88, fill: true, ring: true, name: 'KESSELRAND' },
      ], { paar: 'schraeg', grade: 0.03 }],
      ['L', 60, 34],
      ['S', 130, [
        { run: 20, type: 'double', up: 12, h: 2, landH: 2.2, long: 1.8, slow: 0.84, fill: true, name: 'NEBELFLUG' },
      ], { paar: 'quer' }],
      ['R', 90, 34],
    ],
  },
}
