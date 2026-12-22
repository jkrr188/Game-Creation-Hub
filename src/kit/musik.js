// Musik aus Code: vier Stücke ('menue', 'einsatz', 'rennen', 'huepf') und kurze Einwürfe, alles über den Bus 'music' von audio.js.
// Kein eigener AudioContext, keine Dateien, keine Zeitgeber: der Hub ruft tick() je Bild, tick() plant 0,3 s voraus.
//
//   const musik = createMusik(audio)
//   musik.start('einsatz')        nur aus einem Klick-Handler; tut nichts, solange audio.running falsch ist
//   musik.intensitaet(0…1)        Schichten von 'einsatz', 'rennen', 'huepf': Fläche immer, Bass ab 0.25, Schlagwerk ab 0.5, Motiv ab 0.8
//   stueckFuer(art, spec)         welches Stück zu einer Laufzeit passt (foot → einsatz, Fahren → rennen, huepf → huepf)
//   musik.akzent('sieg' | 'niederlage' | 'ziel')
//   musik.stopp(blendeSek = 1), musik.tick(), musik.laeuft, musik.dispose()
//
// takt(stueck, nr, intensitaet) ist rein und liefert die Noten eines Takts, nach t sortiert:
//   { schicht: 'flaeche' | 'bass' | 'schlag' | 'motiv', klang, t, dauer, freq, laut }   (t und dauer in Sekunden)

export const SCHICHTEN = ['flaeche', 'bass', 'schlag', 'motiv']
const SCHWELLE = [0, 0.25, 0.5, 0.8] // ab dieser Intensität spielt die Schicht
const PEGEL = [0.55, 0.6, 0.6, 0.45] // Lautstärke je Schicht
const VORLAUF = 0.3 // so weit plant tick() voraus (s)
const BLENDE = 1.5 // Überblenden der Schichten (s)

const D2 = 73.416
const hz = halb => D2 * Math.pow(2, halb / 12) // Halbtöne über D2
// fester Zufall je Takt: gleiche Eingabe, gleiche Zahl in [0, 1)
function wuerfel(nr, k) {
  let x = Math.imul(nr + 1, 374761393) ^ Math.imul(k + 1, 668265263)
  x = Math.imul(x ^ (x >>> 13), 1274126177)
  return ((x ^ (x >>> 16)) >>> 0) / 4294967296
}

// 'einsatz': d-Moll, 100 Schläge je Minute, Sechzehntel = 0,15 s, Bogen über 8 Takte
const E_SCHRITT = 0.15
const E_AKKORD = [[12, 19, 27], [12, 19, 27], [8, 15, 24], [8, 15, 24], [5, 12, 20], [5, 12, 20], [7, 14, 24], [7, 14, 23]]
const E_BASS = [0, 0, -4, -4, 5, 5, 7, 7]
// Motiv je Takt: [Schritt, Halbton über D4, Länge in Schritten] im Rhythmus 3 + 3 + 2
const E_MOTIV = [
  [[0, 7, 3], [3, 12, 3], [6, 10, 2], [8, 7, 6]],
  [[0, 3, 3], [3, 5, 3], [6, 7, 8]],
  [[0, 8, 3], [3, 12, 3], [6, 10, 2], [8, 8, 6]],
  [[0, 3, 3], [3, 5, 3], [6, 0, 8]],
  [[0, 5, 3], [3, 8, 3], [6, 7, 2], [8, 5, 6]],
  [[0, 0, 3], [3, 5, 3], [6, 8, 8]],
  [[0, 7, 3], [3, 12, 3], [6, 14, 2], [8, 12, 6]],
  [[0, 11, 3], [3, 14, 3], [6, 7, 8]],
]

// 'menue': ruhig, ein Takt = 4,8 s in 8 Schritten, vier Akkorde, dazu einzelne Glockentöne
const M_SCHRITT = 0.6
const M_AKKORD = [[12, 19, 22, 27], [8, 15, 19, 24], [3, 10, 19, 26], [10, 17, 26]]
const M_TON = [36, 39, 41, 43, 46, 48] // d-Moll-Pentatonik ab D5

// 'rennen': D-mixolydisch, 140 Schläge je Minute, gerade Kick auf jedem Viertel, Bass treibt in Achteln mit Oktavsprung
const R_SCHRITT = 60 / 140 / 4
const R_AKKORD = [[12, 16, 19], [12, 16, 19], [10, 14, 17], [10, 14, 17], [12, 17, 21], [12, 17, 21], [10, 14, 19], [12, 16, 19]] // D D C C G G C D
const R_BASS = [0, 0, -2, -2, 5, 5, -2, 0]
const R_MOTIV = [ // [Schritt, Halbton über D4, Länge in Schritten]
  [[0, 12, 2], [2, 10, 2], [4, 7, 2], [6, 9, 2], [8, 12, 4], [12, 14, 4]],
  [[0, 16, 3], [3, 14, 3], [6, 12, 2], [8, 9, 8]],
  [[0, 10, 2], [2, 9, 2], [4, 7, 2], [6, 10, 2], [8, 14, 4], [12, 12, 4]],
  [[0, 10, 3], [3, 7, 3], [6, 4, 2], [8, 7, 8]],
  [[0, 17, 2], [2, 16, 2], [4, 14, 2], [6, 12, 2], [8, 14, 4], [12, 17, 4]],
  [[0, 21, 3], [3, 19, 3], [6, 17, 2], [8, 14, 8]],
  [[0, 22, 2], [2, 19, 2], [4, 17, 2], [6, 14, 2], [8, 16, 3], [11, 19, 5]],
  [[0, 24, 6], [6, 21, 2], [8, 19, 2], [10, 16, 2], [12, 12, 4]],
]

// 'huepf': D-Dur, 120 Schläge je Minute, I–vi–IV–V, hüpfender Bass (Grundton, Quinte, Oktave) und kurze Glockentöne
const H_SCHRITT = 60 / 120 / 4
const H_AKKORD = [[24, 28, 31], [21, 24, 28], [17, 21, 24], [19, 23, 26]] // D Hm G A
const H_BASS = [0, -3, 5, 7]
const H_MOTIV = [ // Pentatonik, kurz angetippt
  [[0, 12, 1], [2, 16, 1], [4, 19, 1], [6, 16, 1], [8, 21, 2], [12, 19, 2]],
  [[0, 14, 1], [2, 12, 1], [3, 9, 1], [6, 12, 1], [8, 16, 3], [12, 14, 2], [14, 12, 1]],
  [[0, 19, 1], [2, 21, 1], [4, 24, 2], [7, 21, 1], [8, 19, 2], [12, 16, 1], [14, 19, 1]],
  [[0, 21, 1], [1, 19, 1], [2, 16, 1], [4, 14, 2], [8, 19, 1], [10, 16, 1], [12, 14, 2]],
]

const DAUER = { einsatz: 16 * E_SCHRITT, menue: 8 * M_SCHRITT, rennen: 16 * R_SCHRITT, huepf: 16 * H_SCHRITT }
export const STUECKE = Object.keys(DAUER)
export const taktDauer = stueck => DAUER[stueck] || 0
const FILTER = { einsatz: 650, menue: 900, rennen: 1100, huepf: 1600 } // Fläche: je heller das Stück, desto offener
const geschichtet = stueck => stueck !== 'menue' // Stücke mit Schichten nach Intensität

/** stueckFuer(art, spec) → Name des Stücks für den Einsatz. art = __hub.laufzeit() ('foot', 'trail', 'rally', 'moto',
 *  'car', 'huepf'); spec.musik gewinnt, wenn es ein bekanntes Stück ist. Unbekannte Laufzeit → 'einsatz'. */
export function stueckFuer(art, spec) {
  const eigen = spec?.musik
  if (typeof eigen === 'string' && DAUER[eigen]) return eigen
  if (art === 'trail' || art === 'rally' || art === 'moto' || art === 'car') return 'rennen'
  if (art === 'huepf') return 'huepf'
  return 'einsatz'
}

function stufeVon(intensitaet) {
  const v = +intensitaet || 0
  let n = 0
  for (let i = 1; i < SCHWELLE.length; i++) if (v >= SCHWELLE[i]) n = i
  return n
}
const nachZeit = (a, b) => a.t - b.t

export function takt(stueck, nr, intensitaet = 0) {
  const n = Math.max(0, Math.floor(+nr || 0))
  const out = []
  const note = (schicht, klang, t, dauer, freq, laut) => out.push({ schicht, klang, t, dauer, freq, laut })
  if (stueck === 'menue') {
    for (const h of M_AKKORD[n % 4]) note('flaeche', 'flaeche', 0, DAUER.menue, hz(h), 0.045)
    const zahl = wuerfel(n, 0) < 0.6 ? 1 : 2
    for (let i = 0; i < zahl; i++) {
      const schritt = 1 + i * 3 + Math.floor(wuerfel(n, 1 + i) * 3) // erster Ton in Schritt 1–3, zweiter in 4–6
      note('motiv', 'glocke', schritt * M_SCHRITT, 2.4, hz(M_TON[Math.floor(wuerfel(n, 5 + i) * M_TON.length)]), 0.07)
    }
    return out.sort(nachZeit)
  }
  if (stueck === 'rennen') return rennen(n, stufeVon(intensitaet), note, out)
  if (stueck === 'huepf') return huepf(n, stufeVon(intensitaet), note, out)
  if (stueck !== 'einsatz') return out
  const stufe = stufeVon(intensitaet), b = n % 8, voll = stufe >= 3
  for (const h of E_AKKORD[b]) note('flaeche', 'flaeche', 0, DAUER.einsatz, hz(h), 0.05)
  if (stufe >= 1) {
    const sprung = 6 + 8 * Math.floor(wuerfel(n, 0) * 2) // Achtel 6 oder 14 springt eine Oktave hoch
    for (let s = 0; s < 16; s += 2) {
      note('bass', 'bass', s * E_SCHRITT, 0.26, hz(E_BASS[b] + (s === sprung ? 12 : 0)), s % 8 === 0 ? 0.24 : 0.17)
    }
  }
  if (stufe >= 2) {
    const kicks = n % 2 ? [0, 8, 10] : [0, 8]
    if (voll) kicks.push(6)
    for (const s of kicks) note('schlag', 'kick', s * E_SCHRITT, 0.24, 120, 0.5)
    for (const s of [4, 12]) note('schlag', 'snare', s * E_SCHRITT, 0.14, 1700, 0.2)
    for (let s = voll ? 1 : 2; s < 16; s += voll ? 2 : 4) note('schlag', 'hut', s * E_SCHRITT, 0.05, 7000, s % 4 === 2 ? 0.07 : 0.045)
    if (n % 4 === 3) for (const s of [13, 14, 15]) note('schlag', 'snare', s * E_SCHRITT, 0.1, 900 + (15 - s) * 250, 0.13 + (s - 13) * 0.03)
  }
  if (stufe >= 3) for (const [s, h, len] of E_MOTIV[b]) note('motiv', 'motiv', s * E_SCHRITT, len * E_SCHRITT, hz(24 + h), 0.1)
  return out.sort(nachZeit)
}

function rennen(n, stufe, note, out) {
  const b = n % 8, voll = stufe >= 3, lang = DAUER.rennen
  for (const h of R_AKKORD[b]) note('flaeche', 'flaeche', 0, lang, hz(h), 0.042)
  if (stufe >= 1) {
    for (let s = 0; s < 16; s += 2) { // Achtel: Grundton, auf der Zählzeit „und“ eine Oktave höher
      const hoch = s % 4 === 2
      note('bass', 'bass', s * R_SCHRITT, 0.2, hz(R_BASS[b] + (hoch ? 12 : 0)), s % 8 === 0 ? 0.24 : hoch ? 0.16 : 0.19)
    }
    if (n % 4 === 3) note('bass', 'bass', 15 * R_SCHRITT, 0.1, hz(R_BASS[(b + 1) % 8] - 1), 0.15) // Durchgang zum nächsten Takt
  }
  if (stufe >= 2) {
    for (const s of [0, 4, 8, 12]) note('schlag', 'kick', s * R_SCHRITT, 0.2, 130, 0.5)
    for (const s of [4, 12]) note('schlag', 'snare', s * R_SCHRITT, 0.13, 1900, 0.21)
    for (let s = 2; s < 16; s += voll ? 1 : 4) if (voll || s % 4 === 2) note('schlag', 'hut', s * R_SCHRITT, 0.04, 8000, s % 4 === 2 ? 0.075 : 0.04)
    if (n % 8 === 7) for (const s of [12, 13, 14, 15]) note('schlag', 'snare', s * R_SCHRITT, 0.08, 1100 + (s - 12) * 300, 0.12 + (s - 12) * 0.03)
  }
  if (stufe >= 3) for (const [s, h, len] of R_MOTIV[b]) note('motiv', 'motiv', s * R_SCHRITT, len * R_SCHRITT, hz(24 + h), 0.09)
  return out.sort(nachZeit)
}

function huepf(n, stufe, note, out) {
  const b = n % 4, voll = stufe >= 3, lang = DAUER.huepf
  for (const h of H_AKKORD[b]) note('flaeche', 'flaeche', 0, lang, hz(h), 0.035)
  if (stufe >= 1) {
    const figur = [[0, 0], [4, 7], [6, 12], [8, 0], [12, 7], [14, 12]] // Schritt, Abstand zum Grundton
    for (const [s, h] of figur) note('bass', 'bass', s * H_SCHRITT, s % 4 === 0 ? 0.22 : 0.13, hz(12 + H_BASS[b] + h), s % 8 === 0 ? 0.22 : 0.15)
  }
  if (stufe >= 2) {
    for (const s of n % 2 ? [0, 8, 11] : [0, 8]) note('schlag', 'kick', s * H_SCHRITT, 0.18, 140, 0.42)
    for (const s of [4, 12]) note('schlag', 'snare', s * H_SCHRITT, 0.1, 2400, 0.17)
    for (let s = 2; s < 16; s += voll ? 2 : 4) note('schlag', 'hut', s * H_SCHRITT, 0.035, 9000, s % 4 === 2 ? 0.07 : 0.045)
  }
  if (stufe >= 3) {
    const lage = Math.floor(n / 4) % 2 ? 12 : 0 // jede zweite Runde eine Oktave höher
    for (const [s, h, len] of H_MOTIV[b]) note('motiv', 'glocke', s * H_SCHRITT, Math.max(0.18, len * H_SCHRITT), hz(24 + h + lage), 0.085)
  }
  return out.sort(nachZeit)
}

// Einwürfe: [Klang, Start, Dauer, Halbton über D2, Lautstärke]
const AKZENT = {
  ziel: [['glocke', 0, 0.5, 31, 0.11], ['glocke', 0.13, 0.9, 36, 0.12]],
  sieg: [['motiv', 0, 0.16, 24, 0.12], ['motiv', 0.16, 0.16, 28, 0.12], ['motiv', 0.32, 0.16, 31, 0.12], ['motiv', 0.48, 1.3, 36, 0.14],
    ['flaeche', 0.48, 1.4, 12, 0.06], ['flaeche', 0.48, 1.4, 16, 0.05], ['flaeche', 0.48, 1.4, 19, 0.05]],
  niederlage: [['motiv', 0, 0.4, 24, 0.12], ['motiv', 0.4, 0.4, 20, 0.12], ['motiv', 0.8, 1.4, 17, 0.12],
    ['flaeche', 0.8, 1.8, 5, 0.07], ['flaeche', 0.8, 1.8, -7, 0.08]],
}

export function createMusik(audio) {
  let ctx = null, rauschen = null, einwurf = null
  let spur = null // laufendes Stück
  const alt = [] // ausklingende Stücke, werden in tick() abgeräumt
  let wunsch = 0 // gewünschte Intensität 0…1

  const bereit = () => {
    if (!audio || !audio.running) return false
    const c = audio.ctx?.(), ziel = audio.bus?.('music')
    if (!c || !ziel) return false
    if (c !== ctx) { ctx = c; rauschen = null; einwurf = null }
    return true
  }
  function rauschPuffer() {
    if (rauschen) return rauschen
    rauschen = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate)
    const d = rauschen.getChannelData(0)
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
    return rauschen
  }
  // Echo für Motiv und Glocke: gibt den wenigen Tönen Raum
  function echo(ziel) {
    const ein = ctx.createGain(), d = ctx.createDelay(1), rueck = ctx.createGain(), nass = ctx.createGain()
    d.delayTime.value = 0.3; rueck.gain.value = 0.32; nass.gain.value = 0.35
    ein.connect(ziel); ein.connect(d); d.connect(rueck); rueck.connect(d); d.connect(nass); nass.connect(ziel)
    return { ein, teile: [ein, d, rueck, nass] }
  }
  const ende = (quelle, letzter) => { quelle.onended = () => { try { letzter.disconnect() } catch { } } }

  // eine Note an den Knoten ziel hängen; t ist die Startzeit im AudioContext
  function spiele(klang, ziel, t, dauer, freq, laut) {
    const g = ctx.createGain()
    if (klang === 'flaeche') {
      const an = Math.min(0.9, dauer * 0.3), aus = 1.1
      g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(laut, t + an); g.gain.setTargetAtTime(0, t + dauer, aus / 3)
      for (const verstimmt of [-7, 7]) {
        const o = ctx.createOscillator(); o.type = 'sawtooth'; o.frequency.value = freq; o.detune.value = verstimmt
        o.connect(g); o.start(t); o.stop(t + dauer + aus * 2)
        if (verstimmt > 0) ende(o, g)
      }
    } else if (klang === 'bass') {
      const o = ctx.createOscillator(); o.type = 'sawtooth'; o.frequency.value = freq
      const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.Q.value = 4
      f.frequency.setValueAtTime(900, t); f.frequency.exponentialRampToValueAtTime(160, t + dauer)
      g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(laut, t + 0.008); g.gain.exponentialRampToValueAtTime(0.0001, t + dauer)
      o.connect(f).connect(g); o.start(t); o.stop(t + dauer + 0.02); ende(o, g)
    } else if (klang === 'kick') {
      const o = ctx.createOscillator(); o.type = 'sine'
      o.frequency.setValueAtTime(freq, t); o.frequency.exponentialRampToValueAtTime(42, t + 0.11)
      g.gain.setValueAtTime(laut, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dauer)
      o.connect(g); o.start(t); o.stop(t + dauer + 0.02); ende(o, g)
    } else if (klang === 'snare' || klang === 'hut') {
      const s = ctx.createBufferSource(); s.buffer = rauschPuffer()
      const f = ctx.createBiquadFilter(); f.type = klang === 'hut' ? 'highpass' : 'bandpass'; f.frequency.value = freq; f.Q.value = 0.9
      g.gain.setValueAtTime(laut, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dauer)
      s.connect(f).connect(g); s.start(t, Math.random() * 0.5); s.stop(t + dauer + 0.02); ende(s, g)
    } else if (klang === 'glocke') {
      g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(laut, t + 0.01); g.gain.exponentialRampToValueAtTime(0.0001, t + dauer)
      const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = freq
      const ober = ctx.createOscillator(); ober.type = 'sine'; ober.frequency.value = freq * 3
      const og = ctx.createGain(); og.gain.value = 0.18
      o.connect(g); ober.connect(og).connect(g)
      o.start(t); ober.start(t); o.stop(t + dauer + 0.02); ober.stop(t + dauer + 0.02); ende(o, g)
    } else { // 'motiv'
      const aus = 0.25
      const o = ctx.createOscillator(); o.type = 'triangle'; o.frequency.value = freq
      g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(laut, t + 0.02); g.gain.setTargetAtTime(laut * 0.6, t + 0.03, 0.1)
      g.gain.setTargetAtTime(0, t + dauer, aus / 3)
      o.connect(g); o.start(t); o.stop(t + dauer + aus * 2); ende(o, g)
    }
    g.connect(ziel)
  }

  function baueSpur(stueck) {
    const t = ctx.currentTime
    const out = ctx.createGain(); out.gain.setValueAtTime(0, t); out.gain.linearRampToValueAtTime(1, t + 0.8)
    out.connect(audio.bus('music'))
    const teile = [out], eingang = {}, gains = []
    for (let i = 0; i < SCHICHTEN.length; i++) {
      const g = ctx.createGain(); g.gain.value = 0; g.connect(out)
      gains.push(g); teile.push(g)
      let ein = g
      if (i === 0) { // Fläche dunkel halten
        const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = FILTER[stueck] || 650; f.Q.value = 0.5
        f.connect(g); teile.push(f); ein = f
      } else if (i === 3) { const e = echo(g); teile.push(...e.teile); ein = e.ein }
      eingang[SCHICHTEN[i]] = ein
    }
    return { stueck, out, teile, eingang, gains, nr: 0, start: t + 0.06, pos: 0, noten: null, notenNr: -1, notenStufe: -1, stufe: -1, halteStufe: 0, halteBis: 0, weg: 0 }
  }
  // Schicht-Lautstärken auf die Stufe ziehen; sofort = ohne Überblenden (beim Start)
  function setzeStufe(sp, stufe, sofort) {
    const t = ctx.currentTime
    if (stufe < sp.stufe) { sp.halteStufe = Math.max(sp.stufe, t < sp.halteBis ? sp.halteStufe : 0); sp.halteBis = t + BLENDE }
    sp.stufe = stufe
    for (let i = 0; i < sp.gains.length; i++) {
      const an = sp.stueck === 'menue' ? i === 0 || i === 3 : i <= stufe
      const p = sp.gains[i].gain, v = an ? PEGEL[i] : 0
      if (sofort) p.setValueAtTime(v, t)
      else p.setTargetAtTime(v, t, BLENDE / 3)
    }
  }
  // Stufe aus der gewünschten Intensität; nach unten erst 0,05 unter der Schwelle, damit nichts flattert
  function stufeMitTraegheit(alt) {
    let n = 0
    for (let i = 1; i < SCHWELLE.length; i++) if (wunsch >= SCHWELLE[i] - (i <= alt ? 0.05 : 0)) n = i
    return n
  }
  function loese(sp) { for (const k of sp.teile) { try { k.disconnect() } catch { } } }
  function blendeAus(sp, sek) {
    const t = ctx.currentTime, s = Math.max(0.02, +sek || 0)
    sp.out.gain.setTargetAtTime(0, t, s / 3)
    sp.weg = t + s * 2 + 1.5
    alt.push(sp)
  }

  return {
    start(stueck) {
      try {
        if (!DAUER[stueck] || !bereit()) return
        if (spur && spur.stueck === stueck) return
        if (spur) blendeAus(spur, 1)
        spur = baueSpur(stueck)
        setzeStufe(spur, geschichtet(stueck) ? stufeMitTraegheit(0) : 0, true)
      } catch { spur = null }
    },
    stopp(blendeSek = 1) {
      try {
        if (!spur) return
        const sp = spur; spur = null
        if (ctx) blendeAus(sp, blendeSek)
      } catch { }
    },
    intensitaet(v) { wunsch = Math.max(0, Math.min(1, +v || 0)) },
    akzent(name) {
      try {
        const noten = AKZENT[name]
        if (!noten || !bereit()) return
        if (!einwurf) { // eigener Weg am Stück vorbei, damit ein Einwurf auch nach stopp() klingt
          const bus = ctx.createGain(); bus.connect(audio.bus('music'))
          const tief = ctx.createBiquadFilter(); tief.type = 'lowpass'; tief.frequency.value = 900; tief.Q.value = 0.5; tief.connect(bus)
          const e = echo(bus)
          einwurf = { tief, hell: e.ein, teile: [bus, tief, ...e.teile] }
        }
        const t = ctx.currentTime + 0.03
        for (const [klang, wann, dauer, halb, laut] of noten) spiele(klang, klang === 'flaeche' ? einwurf.tief : einwurf.hell, t + wann, dauer, hz(halb), laut)
      } catch { }
    },
    tick() {
      try {
        if (!spur && !alt.length) return
        if (!bereit()) return // stumm oder angehalten: nichts planen, später im Takt wieder einsetzen
        const jetzt = ctx.currentTime
        for (let i = alt.length - 1; i >= 0; i--) if (jetzt >= alt[i].weg) { loese(alt[i]); alt.splice(i, 1) }
        const sp = spur
        if (!sp) return
        const lang = DAUER[sp.stueck]
        if (geschichtet(sp.stueck)) { const s = stufeMitTraegheit(sp.stufe); if (s !== sp.stufe) setzeStufe(sp, s, false) }
        // nach einem Hänger oder einer Stumm-Phase nichts nachholen, sondern im Raster weiterspielen
        if (sp.start + sp.pos < jetzt - 0.05) {
          sp.pos = jetzt + 0.02 - sp.start
          while (sp.pos >= lang) { sp.pos -= lang; sp.start += lang; sp.nr++ }
          const rest = lang - sp.pos // die Fläche des angebrochenen Takts setzt gekürzt wieder ein
          if (rest > 0.6) for (const n of takt(sp.stueck, sp.nr, 0)) if (n.klang === 'flaeche') spiele(n.klang, sp.eingang[n.schicht], sp.start + sp.pos, rest, n.freq, n.laut)
        }
        const horizont = jetzt + VORLAUF
        for (let runde = 0; runde < 4 && sp.start + sp.pos < horizont; runde++) {
          const stufe = jetzt < sp.halteBis ? Math.max(sp.stufe, sp.halteStufe) : sp.stufe // ausblendende Schichten spielen noch mit
          if (sp.notenNr !== sp.nr || sp.notenStufe !== stufe) { sp.noten = takt(sp.stueck, sp.nr, SCHWELLE[stufe]); sp.notenNr = sp.nr; sp.notenStufe = stufe }
          const bis = Math.min(lang, horizont - sp.start)
          for (const n of sp.noten) {
            if (n.t < sp.pos) continue
            if (n.t >= bis) break
            spiele(n.klang, sp.eingang[n.schicht], sp.start + n.t, n.dauer, n.freq, n.laut)
          }
          sp.pos = bis
          if (bis >= lang) { sp.pos = 0; sp.start += lang; sp.nr++ }
        }
      } catch { }
    },
    get laeuft() { return !!spur },
    dispose() {
      try {
        if (spur) loese(spur)
        for (const sp of alt) loese(sp)
        if (einwurf) for (const k of einwurf.teile) k.disconnect()
      } catch { }
      spur = null; alt.length = 0; einwurf = null
    },
  }
}
