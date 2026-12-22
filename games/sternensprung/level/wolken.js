// Level 2 „Wolkenbrücken“ (Mittag): Hängebrücken, zwei Wolkenfähren, ein Bröckelsteg, ein Förderband mit Rückenwind,
// eine Insel mit Drehbalken und zum Schluss das Sprungkissen hinauf zum Portal. 8 Sterne, 3 Checkpoints.
// Der Bonus steht hinter der Portal-Insel in der Liste (der Probespiel-Fahrer lässt ihn aus).
export const wolken = {
  id: 'wolken',
  start: [0, 0, 6], yaw: 0, ziel: [0, 16, -159], zielYaw: 0,
  teile: [
    // 1 Startwiese und Hängebrücke
    { typ: 'insel', pos: [0, 0, 0], r: 9 },
    { typ: 'stern', pos: [5, 1.3, -2] },
    { typ: 'bruecke', pos: [0, 0, -8], bis: [0, 1.5, -24], breite: 2 },
    { typ: 'muenze', pos: [0, 1.3, -11], bis: [0, 2.2, -21], n: 5 },
    { typ: 'insel', pos: [0, 1.5, -29], r: 5.5 },
    // 2 Zwei Wolkenfähren, die quer gegeneinander fahren
    { typ: 'block', pos: [0, 1.5, -38], size: [3, 0.5, 3], weg: [[5, 0, 0]], tempo: 2 },
    { typ: 'stern', pos: [2.5, 4.6, -41] },
    { typ: 'block', pos: [5, 2, -44], size: [3, 0.5, 3], weg: [[-5, 0, 0]], tempo: 2 },
    { typ: 'stern', pos: [5, 3.8, -44] },
    { typ: 'insel', pos: [0, 2.5, -54.5], r: 7 },
    { typ: 'checkpoint', pos: [0, 2.5, -50] },
    // 3 Bröckelsteg im Zickzack
    { typ: 'wackel', pos: [0, 2.9, -63] },
    { typ: 'wackel', pos: [2, 3.3, -68] },
    { typ: 'wackel', pos: [4, 3.7, -73] },
    { typ: 'wackel', pos: [2, 4.1, -78] },
    { typ: 'stern', pos: [4, 5, -73] },
    { typ: 'muenze', pos: [0, 4.1, -63], bis: [2, 5.3, -78], n: 4, bogen: 1 },
    { typ: 'insel', pos: [1, 4.5, -89], r: 7, baeume: 1 },
    { typ: 'checkpoint', pos: [1, 4.5, -84.5] },
    // 4 Förderband mit Rückenwind, dann die Insel mit dem Drehbalken (Stern auf der Nabe)
    { typ: 'band', pos: [1, 4.5, -101], size: [2.6, 0.5, 10], yaw: 0, tempo: 2.5 },
    { typ: 'muenze', pos: [1, 5.6, -97], bis: [1, 5.6, -105], n: 5 },
    { typ: 'insel', pos: [1, 5, -115], r: 8 },
    { typ: 'balken', pos: [1, 5, -115], laenge: 10, dreh: 60 },
    { typ: 'stern', pos: [1, 7, -115] },
    { typ: 'stern', pos: [-6, 6.3, -117] },
    // 5 Lange Hängebrücke hinauf
    { typ: 'bruecke', pos: [1, 5, -122.5], bis: [1, 8, -138], breite: 1.6 },
    { typ: 'insel', pos: [1, 8, -143], r: 5.5 },
    { typ: 'checkpoint', pos: [1, 8, -139.5] },
    // 6 Sprungkissen neben den Stacheln, hinauf zum Wolkengipfel mit dem Portal
    { typ: 'stacheln', pos: [3.2, 8, -145], size: [2.4, 2] },
    { typ: 'trampolin', pos: [-1.5, 8, -146], kraft: 10 },
    { typ: 'insel', pos: [0, 16, -155], r: 7, baeume: 2 },
    { typ: 'stern', pos: [4, 17.3, -158] },
    // Bonus: Wolkenscheibe neben Insel 3 (Doppelsprung + Dash)
    { typ: 'scheibe', pos: [13, 9, -89], r: 1.4 },
    { typ: 'stern', pos: [13, 10.3, -89] },
  ],
}
