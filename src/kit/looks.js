// Farblooks für post.js, Fotomodus und Ansicht → Farbe → Look (ohne three.js, damit die Oberfläche sie sofort kennt).
// Farblooks (nach dem Tone-Mapping): Sättigung, Kontrast, Farbstich, Schatten/Lichter-Tönung, Anheben der Schwärzen, Vignette, Korn
export const Z = [0, 0, 0], ONE = [1, 1, 1]
export const GRADES = {
  natuerlich: { name: 'Natürlich', sat: 1.04, con: 1.03, tint: ONE, lo: Z, hi: Z, vig: 0.18, grain: 0.012, exp: 1 },
  kino: { name: 'Kino', sat: 1.1, con: 1.1, tint: [1.01, 1, 0.98], lo: [-0.018, 0.004, 0.03], hi: [0.035, 0.012, -0.03], vig: 0.32, grain: 0.022, exp: 1.05 },
  tealorange: { name: 'Teal-Orange', sat: 1.14, con: 1.12, tint: ONE, lo: [-0.04, 0.02, 0.05], hi: [0.06, 0.022, -0.05], vig: 0.3, grain: 0.02, exp: 1.03 },
  warm: { name: 'Warm', sat: 1.08, con: 1.05, tint: [1.07, 1.0, 0.88], lo: [0.01, 0, -0.015], hi: [0.03, 0.01, -0.02], vig: 0.25, grain: 0.016, exp: 1.05 },
  kalt: { name: 'Kalt', sat: 0.95, con: 1.08, tint: [0.9, 0.99, 1.1], lo: [-0.01, 0.005, 0.03], hi: [0, 0.01, 0.02], vig: 0.28, grain: 0.016, exp: 1 },
  lebendig: { name: 'Lebendig', sat: 1.24, con: 1.06, tint: ONE, lo: [0, 0, 0.01], hi: [0.012, 0.006, 0], vig: 0.12, grain: 0.008, exp: 1.02 },
  pastell: { name: 'Pastell', sat: 0.96, con: 0.94, tint: [1.03, 1.01, 0.97], lo: [0.03, 0.03, 0.045], hi: [0.02, 0.012, 0], lift: 0.04, vig: 0.18, grain: 0.01, exp: 1.04 },
  verblichen: { name: 'Verblichen', sat: 0.72, con: 0.88, tint: [1.03, 1.0, 0.94], lo: [0.04, 0.035, 0.05], hi: [0.02, 0.01, -0.02], lift: 0.06, vig: 0.3, grain: 0.03, exp: 1.04 },
  bleich: { name: 'Bleach-Bypass', sat: 0.55, con: 1.3, tint: [1, 1, 1.01], lo: [0, 0, 0.01], hi: Z, vig: 0.35, grain: 0.035, exp: 1 },
  noir: { name: 'Noir', sat: 0, con: 1.4, tint: ONE, lo: [-0.03, -0.03, -0.03], hi: [0.03, 0.03, 0.03], lift: -0.05, vig: 0.7, grain: 0.05, exp: 1 }, // lift < 0 drückt die Schwärzen
  neon: { name: 'Neon', sat: 1.25, con: 1.12, tint: [1, 0.95, 1.08], lo: [0.02, -0.01, 0.05], hi: [0.02, 0, 0.03], vig: 0.4, grain: 0.02, exp: 1 },
  comic: { name: 'Comic', sat: 1.22, con: 1.08, tint: ONE, lo: [0.0, -0.005, 0.05], hi: [0.025, 0.012, -0.02], vig: 0.1, grain: 0, exp: 1.04 }, // Schatten violett-blau, Licht warm
  aquarell: { name: 'Aquarell', sat: 1.1, con: 0.92, tint: [1.02, 1.0, 0.96], lo: [0.02, 0.02, 0.03], hi: Z, lift: 0.07, vig: 0.2, grain: 0, exp: 1.06 },
  spielzeug: { name: 'Spielzeug', sat: 1.22, con: 1.1, tint: [1.02, 1.0, 0.98], lo: [0, 0.01, 0.03], hi: [0.02, 0.012, 0], vig: 0.14, grain: 0, exp: 1.06 },
  oelbild: { name: 'Ölbild', sat: 1.32, con: 1.12, tint: [1.04, 1.0, 0.92], lo: [-0.01, 0.0, 0.03], hi: [0.04, 0.02, -0.02], vig: 0.28, grain: 0, exp: 1.04 },
  gold: { name: 'Goldene Stunde', sat: 1.14, con: 1.1, tint: [1.07, 1.0, 0.9], lo: [-0.025, 0.0, 0.045], hi: [0.07, 0.03, -0.045], vig: 0.32, grain: 0.015, exp: 1.03 },
  regen: { name: 'Regennacht', sat: 1.18, con: 1.14, tint: [0.94, 1.0, 1.08], lo: [-0.01, 0.012, 0.055], hi: [0.035, 0, 0.04], vig: 0.45, grain: 0.025, exp: 1 },
  staub: { name: 'Staub', sat: 0.68, con: 1.18, tint: [1.06, 0.98, 0.86], lo: [0.03, 0.015, -0.01], hi: [0.05, 0.03, -0.03], lift: 0.03, vig: 0.4, grain: 0.03, exp: 1.02 },
  frost: { name: 'Frost', sat: 0.88, con: 1.06, tint: [0.93, 0.99, 1.09], lo: [-0.01, 0.012, 0.045], hi: [0.012, 0.02, 0.03], vig: 0.22, grain: 0.012, exp: 1.06 },
  grauen: { name: 'Grauen', sat: 0.55, con: 1.22, tint: [0.95, 1.03, 0.98], lo: [0, 0.018, 0.012], hi: [-0.01, 0.012, 0], lift: -0.025, vig: 0.62, grain: 0.045, exp: 0.97 },
  ps1: { name: 'PS1-Shooter', sat: 1.06, con: 1.06, tint: ONE, lo: Z, hi: Z, vig: 0.12, grain: 0, exp: 1 },
  retro: { name: 'Retro-Konsole', sat: 1.15, con: 1.1, tint: [1.0, 0.97, 1.04], lo: [0.02, 0, 0.05], hi: [0.03, 0.01, -0.02], vig: 0.22, grain: 0, exp: 1.05 },
}
