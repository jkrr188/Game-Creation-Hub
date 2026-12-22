// Level 3 „Sternturm“ (Dämmerung): eine Wendeltreppe aus Plattformen anderthalb Runden um eine Felssäule – mit
// Bröckelplatten, Stacheln, zwei Aufzug-Scheiben und einer Fähre –, oben die Gipfelinsel mit einem Drehbalken neben
// dem Portal. 9 Sterne, 3 Checkpoints. Säule und Bonus stehen hinter der Gipfelinsel in der Liste
// (der Probespiel-Fahrer lässt sie aus). Treppe: Radius 7 m um (0, −36), je Stufe 45° und 1,3 m höher.
export const turm = {
  id: 'turm',
  start: [0, 0, 6], yaw: 0, ziel: [0, 27, -31], zielYaw: 180,
  teile: [
    // 1 Anlauf zum Turm
    { typ: 'insel', pos: [0, 0, 0], r: 8 },
    { typ: 'stern', pos: [-4, 1.3, -3] },
    { typ: 'block', pos: [0, 0.8, -12], size: [3, 1.2, 3] },
    { typ: 'stern', pos: [0, 3.4, -12] },
    { typ: 'insel', pos: [0, 1.5, -20], r: 6 },
    { typ: 'checkpoint', pos: [0, 1.5, -22] },
    // 2 Erste halbe Runde: Steinstufen, eine Bröckelplatte, Stachelpodest mit Checkpoint
    { typ: 'block', pos: [0, 2.8, -29], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'block', pos: [4.95, 4.1, -31.05], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'block', pos: [7, 5.4, -36], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'stern', pos: [7, 6.7, -36] },
    { typ: 'wackel', pos: [4.95, 6.7, -40.95] },
    { typ: 'stern', pos: [4.95, 8.3, -40.95] },
    { typ: 'block', pos: [0, 8, -43], size: [4, 0.6, 4], mat: 'holz' },
    { typ: 'stacheln', pos: [0, 8, -44.4], size: [3.6, 1] },
    { typ: 'checkpoint', pos: [0, 8, -42.2] },
    // 3 Zweite halbe Runde mit Aufzug-Scheibe
    { typ: 'block', pos: [-4.95, 9.3, -40.95], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'scheibe', pos: [-7, 10.6, -36], r: 1.5, weg: [[0, 2.2, 0]], tempo: 1.4 },
    { typ: 'stern', pos: [-7, 14.4, -36] },
    { typ: 'block', pos: [-4.95, 11.9, -31.05], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'block', pos: [0, 13.2, -29], size: [3.4, 0.6, 3.4], mat: 'holz' },
    { typ: 'checkpoint', pos: [0, 13.2, -28.4] },
    // 4 Letzte halbe Runde: Fähre, Bröckelplatte, Aufzug hinauf zur Gipfelinsel
    { typ: 'block', pos: [4.95, 14.5, -31.05], size: [2.6, 0.6, 2.6], mat: 'stein' },
    { typ: 'scheibe', pos: [7, 15.8, -36], r: 1.4, weg: [[2.5, 0, 0]], tempo: 1.2 },
    { typ: 'stern', pos: [9.5, 17.6, -36] },
    { typ: 'wackel', pos: [4.95, 17.1, -40.95] },
    { typ: 'scheibe', pos: [1.5, 18.4, -45.6], r: 1.6, weg: [[0, 9, 0]], tempo: 2.2 },
    { typ: 'stern', pos: [1.5, 24.5, -45.6] },
    // 5 Gipfelinsel: der letzte Stern liegt auf der Nabe des Drehbalkens, das Portal steht am anderen Rand
    { typ: 'insel', pos: [0, 27, -36], r: 6.5 },
    { typ: 'balken', pos: [-3, 27, -36], laenge: 4.4, dreh: 50 },
    { typ: 'stern', pos: [-3, 29, -36] },
    // Felssäule in der Mitte (hinter der Gipfelinsel in der Liste: kein Laufweg)
    { typ: 'block', pos: [0, 23.5, -36], size: [2.6, 21.5, 2.6], mat: 'fels', gras: true },
    // Bonus: Scheibe außen neben der ersten Runde (Doppelsprung + Dash)
    { typ: 'scheibe', pos: [14, 8, -36], r: 1.4 },
    { typ: 'stern', pos: [14, 9.3, -36] },
  ],
}
