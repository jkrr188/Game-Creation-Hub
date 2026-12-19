// Distances in metres. Leave a full braking straight *after* the landing apron.
const line = (...features) => ['S', 0, features]
const bend = (angle, radius) => ['R', angle, radius]
const waves = (run, n, len, h) => ({ type: 'rollers', run, n, len, h })
const jump = (name, run, h, up, landH = h, fill = false) => ({ type: 'double', name, run, h, up, landH, fill })
const gate = { type: 'start', at: 8 }
export const parks = [
  {
    id: 'prairie',
    name: 'Prairie Run',
    note: 'Weite Bögen · lange Tables · 90 m Auslauf',
    width: 8,
    runout: 90,
    segments: [
      line(gate, jump('Sunrise', 78, 4.6, 18, 4, true), jump('Long Float', 46, 5.6, 20, 5)),
      bend(180, 74),
      line(waves(42, 5, 12, 0.85), jump('High Road', 50, 5, 19, 6, true), jump('Homebound', 42, 4.2, 17, 4)),
      bend(180, 74),
    ],
  },
  {
    id: 'switch',
    name: 'Switchback',
    note: 'Rhythmuslinien · Wellen · 78 m Auslauf',
    width: 7,
    runout: 78,
    segments: [
      line(gate, jump('The Split', 72, 4.3, 17, 4), waves(30, 6, 11, 1.15)),
      bend(90, 60),
      line(jump('Mesa', 46, 4.8, 19, 5.2, true)),
      bend(90, 60),
      line(waves(35, 5, 14, 1.45), jump('Skip', 46, 4.3, 18, 3.8), waves(25, 4, 9, 0.65)),
      bend(90, 60),
      line(jump('Step Out', 54, 5.6, 20, 3.8)),
      bend(90, 60),
    ],
  },
  {
    id: 'ridge',
    name: 'Red Ridge',
    note: 'Hohe Absprünge · Step-downs · 115 m Auslauf',
    width: 9,
    runout: 115,
    segments: [
      line(gate, jump('Overlook', 98, 7.6, 22, 6), jump('Cloud Nine', 56, 8, 24, 7, true)),
      bend(125, 84),
      ['L', 35, 86],
      line(jump('Skyline', 60, 6.6, 21, 5.2)),
      bend(90, 84),
      line(jump('Drop Zone', 72, 8, 23, 4.8), waves(42, 4, 16, 1.35), jump('Return', 42, 6, 21, 6.5, true)),
      bend(90, 84),
      line(jump('The Quarry', 58, 6.4, 22, 5.5, true)),
      bend(90, 84),
    ],
  },
  { id: 'classic', name: 'Original', note: 'Rennstrecke · vorhandener Speicherplatz' },
]
export function parkTrack(track, id) {
  const park = parks.find((p) => p.id === id)
  return park?.segments ? { ...track, ...park, cornerSpeed: 20 } : track
}
