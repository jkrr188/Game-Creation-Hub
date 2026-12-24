// Level 4 „Sternenkrone“ (nur Unity, Koordinaten wie im Browser: −z ist vorn): alles aus den ersten drei Leveln in einem langen Lauf.
// Sprungkissen-Auftakt, zwei gegenläufige Drehplanken, Bröckelbogen, Gegenwind-Bänder, kreisende Fähre, Doppel-Aufzug,
// Balken-Insel und zum Schluss zwei Sprungkissen hinauf zur Krone. 12 Sterne, 5 Checkpoints. Bonus steht hinter der Portal-Insel.
export const angaben = {
  id: 'finale', name: 'Sternenkrone', ort: 'Sternennacht', stimmung: 'sternennacht', soll: [150, 105, 80],
  text: 'Das große Finale: Drehplanken, Bröckelbogen, kreisende Fähren und zwei Sprungkissen hinauf zur Krone.',
}
const kreis = (n, r, [x, y, z], teil, hoch = 0) => Array.from({ length: n }, (_, i) => {
  const a = i / n * Math.PI * 2
  return { ...teil, pos: [x + Math.sin(a) * r, y + hoch * i, z + Math.cos(a) * r] }
})
export const finale = {
  id: 'finale', start: [0, 0, 6], yaw: 0, ziel: [0, 41, -286], zielYaw: 0,
  teile: [
    // 1 Startwiese, Sprungkissen hinauf
    { typ: 'insel', pos: [0, 0, 0], r: 9, baumart: 'kirsche' },
    { typ: 'stern', pos: [-5, 1.3, 1] },
    { typ: 'trampolin', pos: [0, 0, -5.5], kraft: 8.5 },
    { typ: 'insel', pos: [0, 6, -18], r: 6 },
    { typ: 'stern', pos: [0, 10.6, -10.5] },
    // 2 Zwei gegenläufige Drehplanken
    { typ: 'block', pos: [0, 6.4, -31], size: [2.4, 0.5, 10], dreh: 30, mat: 'holz' },
    { typ: 'stern', pos: [0, 8.8, -31] },
    { typ: 'block', pos: [0, 7, -43.5], size: [2.4, 0.5, 10], dreh: -36, mat: 'holz' },
    { typ: 'insel', pos: [0, 7.6, -57], r: 6.5 },
    { typ: 'checkpoint', pos: [0, 7.6, -53] },
    // 3 Bröckelbogen über dem Abgrund
    { typ: 'wackel', pos: [2, 8, -67.5] },
    { typ: 'wackel', pos: [5, 8.6, -72] },
    { typ: 'wackel', pos: [6.5, 9.2, -77.4] },
    { typ: 'wackel', pos: [5, 9.8, -82.8] },
    { typ: 'wackel', pos: [2, 10.4, -87.3] },
    { typ: 'muenze', pos: [2, 9.2, -67.5], bis: [2, 11.6, -87.3], n: 7, bogen: 0.8 },
    { typ: 'stern', pos: [8.6, 11, -77.4] },
    { typ: 'insel', pos: [0, 10.8, -98], r: 7 },
    { typ: 'checkpoint', pos: [0, 10.8, -93.5] },
    // 4 Zwei Bänder: erst Rückenwind, dann Gegenwind mit Stacheln am Rand
    { typ: 'band', pos: [0, 10.8, -111], size: [2.8, 0.5, 12], tempo: 3 },
    { typ: 'muenze', pos: [0, 11.9, -106], bis: [0, 11.9, -116], n: 5 },
    { typ: 'band', pos: [0, 11.4, -126], size: [2.8, 0.5, 12], yaw: 180, tempo: 2.4 },
    { typ: 'stern', pos: [0, 13.4, -126] },
    { typ: 'insel', pos: [0, 11.8, -140], r: 7 },
    { typ: 'stacheln', pos: [3.4, 11.8, -141], size: [2.6, 2.6] },
    { typ: 'checkpoint', pos: [0, 11.8, -136] },
    // 5 Kreisende Fähre und eine, die quer kommt
    { typ: 'block', pos: [0, 11.8, -150.5], size: [3.4, 0.5, 3.4], weg: [[5, 0.6, -5], [0, 1.2, -10], [-5, 0.6, -5]], rund: true, tempo: 3.4 },
    { typ: 'stern', pos: [5, 14.6, -155.5] },
    { typ: 'block', pos: [-4, 13.4, -168], size: [3.2, 0.5, 3.2], weg: [[8, 0, 0]], tempo: 2.4 },
    { typ: 'insel', pos: [0, 14, -179], r: 6.5 },
    { typ: 'checkpoint', pos: [0, 14, -175] },
    // 6 Doppel-Aufzug
    { typ: 'scheibe', pos: [0, 14.2, -189], r: 1.7, weg: [[0, 6, 0]], tempo: 2.2 },
    { typ: 'scheibe', pos: [0, 26, -195.5], r: 1.7, weg: [[0, -6, 0]], tempo: 2.2 },
    { typ: 'stern', pos: [0, 28.4, -195.5] },
    { typ: 'insel', pos: [0, 26, -206], r: 7 },
    // 7 Balken-Insel mit Stern auf der Nabe
    { typ: 'bruecke', pos: [0, 26, -212], bis: [0, 27.5, -226], breite: 1.8 },
    { typ: 'insel', pos: [0, 27.5, -235], r: 9.5, baeume: 2 },
    { typ: 'checkpoint', pos: [0, 27.5, -228.5] },
    { typ: 'balken', pos: [0, 27.5, -236], laenge: 11, dreh: 58 },
    { typ: 'stern', pos: [0, 29.5, -236] },
    { typ: 'stern', pos: [-7.5, 28.8, -238] },
    // 8 Zwei Sprungkissen hinauf zur Krone
    { typ: 'trampolin', pos: [0, 27.5, -242.8], kraft: 8.5 },
    { typ: 'insel', pos: [0, 33.6, -256.5], r: 6.5 },
    { typ: 'trampolin', pos: [0, 33.6, -261], kraft: 9.5 },
    { typ: 'insel', pos: [0, 41, -278], r: 12, baeume: 3, baumart: 'kirsche' },
    ...kreis(8, 7, [0, 42.2, -276], { typ: 'muenze' }),
    { typ: 'stern', pos: [-7, 42.3, -280] },
    { typ: 'stern', pos: [0, 45.4, -271] },
    // Bonus: Wolkenscheibe neben der Krone
    { typ: 'scheibe', pos: [19, 42, -274], r: 1.5 },
    { typ: 'stern', pos: [19, 43.3, -274] },
  ],
}
