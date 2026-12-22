// Waffen-, Schritt- und Nachlade-Klänge aus Code (WebAudio, keine Dateien).
// Eigener AudioContext, freigeschaltet nur durch Klick oder Tipp (Projektregel: Ton nur aus Klick-Handlern). Spielt nur,
// wenn der Hub-Ton läuft (hubAudio.running = an und nicht stumm). Lautstärke folgt dem Hub-Regler.
// Höchstens 24 Klänge gleichzeitig: ist alles belegt, fällt ein neuer leiser Klang weg; wichtige (eigener Schuss,
// Treffer, Rufe) verdrängen den ältesten unwichtigen.
const STIMMEN = 24
// Einschlag je Oberfläche: [Frequenz, Güte, Dauer, Lautstärke, tiefer Schlag (Hz, 0 = keiner)]
const EINSCHLAG = {
  stein: [2400, 1.2, 0.045, 0.5, 0], metall: [4600, 9, 0.05, 0.55, 0], holz: [900, 2.2, 0.06, 0.55, 170],
  glas: [6200, 5, 0.07, 0.4, 0], erde: [420, 0.7, 0.08, 0.6, 90], koerper: [300, 0.8, 0.07, 0.55, 110],
}
// Rufe der Gegner: Silben als [Dauer s, Formant 1, Formant 2, Tonhöhe Anfang, Tonhöhe Ende]
const RUFE = {
  kontakt: [[0.11, 520, 900, 150, 165], [0.16, 760, 1250, 172, 132]],
  granate: [[0.1, 720, 1200, 165, 185], [0.12, 760, 1250, 190, 205], [0.17, 480, 1950, 212, 168]],
  laden: [[0.15, 740, 1180, 140, 128], [0.14, 420, 1850, 124, 104]],
  mann: [[0.13, 700, 1150, 178, 160], [0.2, 480, 820, 168, 118]],
  sicht: [[0.09, 420, 2050, 158, 172], [0.12, 720, 1240, 182, 170], [0.1, 520, 900, 160, 128]],
}
export function createSfx(hubAudio) {
  let ctx = null, master = null, comp = null, noiseBuf = null, volume = 1
  let verb = null, verbIn = null, echo = null, echoFb = null, echoOut = null, room = 'aussen'
  const stimmen = [] // laufende Klänge: { g (Ausgang), ende (ctx-Zeit), prio }
  const ohr = { x: 0, z: 0, yaw: 0 } // Hörer für ruf(art, pos)
  // Lautstärke = Hub „Gesamt“ × „Effekte“ (Werkstatt → Ton), live bei jedem Klang mitgelesen
  const level = () => hubAudio && hubAudio.volume != null ? hubAudio.volume * (hubAudio.mix?.sfx ?? 1) : volume
  const sync = () => { const v = 0.8 * level(); if (master && Math.abs(master.gain.value - v) > 1e-4) master.gain.value = v }
  const unlock = () => {
    try {
      if (!ctx) {
        ctx = new (window.AudioContext || window.webkitAudioContext)()
        comp = ctx.createDynamicsCompressor(); comp.threshold.value = -14; comp.ratio.value = 4
        master = ctx.createGain(); master.gain.value = 0.8 * level(); master.connect(comp).connect(ctx.destination)
        // Raumklang: Hall (Faltung mit gerechneter Impulsantwort) + Echo von den Häuserwänden (nur draußen)
        verbIn = ctx.createGain(); verb = ctx.createConvolver(); verb.buffer = impulse(1.7, 2.6)
        const wet = ctx.createGain(); wet.gain.value = 0.55; verbIn.connect(verb).connect(wet).connect(master)
        echo = ctx.createDelay(1); echo.delayTime.value = 0.16
        echoFb = ctx.createGain(); echoFb.gain.value = 0.32
        const elp = ctx.createBiquadFilter(); elp.type = 'lowpass'; elp.frequency.value = 2400
        echoOut = ctx.createGain(); echoOut.gain.value = 0.5
        echo.connect(elp).connect(echoFb).connect(echo); elp.connect(echoOut).connect(master); echoOut.connect(verbIn)
        setRoom(room)
      }
      if (ctx.state !== 'running') ctx.resume()
      if (!plan && !rechnet) rechnet = setTimeout(rechne, 150)
    } catch { }
  }
  // Impulsantwort: Rauschen mit exponentiellem Abklingen, links/rechts verschieden (breiter Raum), frühe Reflexionen vorn
  function impulse(sec, decay) {
    const n = Math.floor(ctx.sampleRate * sec), b = ctx.createBuffer(2, n, ctx.sampleRate)
    for (let c = 0; c < 2; c++) {
      const d = b.getChannelData(c)
      for (let i = 0; i < n; i++) { const t = i / n; d[i] = (Math.random() * 2 - 1) * Math.pow(1 - t, decay) * (t < 0.04 ? 1.6 : 1) }
    }
    return b
  }
  // Raum: 'aussen' = Echo von den Fassaden + langer Hall, 'innen' = kurzer, dichter Hall ohne Echo
  function setRoom(r) {
    room = r === 'innen' ? 'innen' : 'aussen'
    if (!ctx || !echo) return
    const t = ctx.currentTime, inn = room === 'innen'
    echoOut.gain.setTargetAtTime(inn ? 0 : 0.5, t, 0.15)
    verbIn.gain.setTargetAtTime(inn ? 1.4 : 1, t, 0.15)
  }
  const evs = ['pointerdown', 'touchstart']
  for (const e of evs) addEventListener(e, unlock, { capture: true, passive: true })
  const ok = () => { sync(); return ctx && ctx.state === 'running' && (hubAudio ? hubAudio.running : true) }
  function noise() {
    if (noiseBuf) return noiseBuf
    noiseBuf = ctx.createBuffer(1, ctx.sampleRate * 1.5, ctx.sampleRate)
    const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
    return noiseBuf
  }
  // Ausgang mit Lautstärke + Entfernungs-Tiefpass + Stereo
  // send = Anteil in Hall/Echo (Schüsse, Explosionen); ferne Schüsse klingen hallig, nahe trocken + Echo
  // prio = wichtiger Klang: bekommt immer eine Stimme. Rückgabe null = keine Stimme frei (burst/tone tun dann nichts).
  function out(vol, lp = 20000, pan = 0, send = 0, prio = false) {
    const jetzt = ctx.currentTime
    for (let i = stimmen.length - 1; i >= 0; i--) if (stimmen[i].ende <= jetzt) stimmen.splice(i, 1)
    if (stimmen.length >= STIMMEN) {
      if (!prio) return null
      let i = stimmen.findIndex(v => !v.prio); if (i < 0) i = 0
      const alt = stimmen.splice(i, 1)[0]; alt.g.gain.cancelScheduledValues(jetzt); alt.g.gain.setTargetAtTime(0, jetzt, 0.008)
    }
    const g = ctx.createGain(); g.gain.value = vol
    const v = { g, ende: jetzt + 0.05, prio }; g.stimme = v; stimmen.push(v)
    const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lp
    let node = g; g.connect(f)
    if (ctx.createStereoPanner) { const p = ctx.createStereoPanner(); p.pan.value = Math.max(-1, Math.min(1, pan)); f.connect(p).connect(master) } else f.connect(master)
    if (send > 0 && verbIn) { const s = ctx.createGain(); s.gain.value = send; g.connect(s); s.connect(verbIn); if (room !== 'innen') s.connect(echo) }
    return node
  }
  const halte = (dst, bis) => { const v = dst.stimme; if (v && bis > v.ende) v.ende = bis }
  function burst(dst, { dur = 0.1, freq = 2000, q = 0.7, vol = 0.3, type = 'bandpass', sweep = 0, delay = 0, attack = 0.002 }) {
    if (!dst) return
    const t = ctx.currentTime + delay; halte(dst, t + dur)
    const s = ctx.createBufferSource(); s.buffer = noise(); s.playbackRate.value = 0.8 + Math.random() * 0.4
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.setValueAtTime(freq, t); f.Q.value = q
    if (sweep) f.frequency.exponentialRampToValueAtTime(Math.max(30, freq * sweep), t + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(vol, t + attack); g.gain.exponentialRampToValueAtTime(0.0001, t + dur)
    s.connect(f).connect(g).connect(dst); s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.05)
  }
  function tone(dst, { f0 = 200, f1 = 60, dur = 0.1, vol = 0.2, type = 'sine', delay = 0 }) {
    if (!dst) return
    const t = ctx.currentTime + delay; halte(dst, t + dur)
    const o = ctx.createOscillator(); o.type = type; o.frequency.setValueAtTime(f0, t); o.frequency.exponentialRampToValueAtTime(Math.max(20, f1), t + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dur)
    o.connect(g).connect(dst); o.start(t); o.stop(t + dur + 0.05)
  }
  const click = (d, delay = 0, f = 3200, v = 0.25) => { burst(d, { dur: 0.025, freq: f, q: 3, vol: v, delay }); tone(d, { f0: f / 3, f1: f / 6, dur: 0.03, vol: v * 0.3, type: 'square', delay }) }
  // Schuss: Knall (Rauschen), Druck (tiefer Ton), Hall (langes, gefiltertes Rauschen)
  const GUN = {
    pistole: { crack: 2600, body: 150, tail: 0.35, vol: 0.55 },
    gewehr: { crack: 2100, body: 110, tail: 0.5, vol: 0.6 },
    schrot: { crack: 1300, body: 70, tail: 0.7, vol: 0.85 },
    sniper: { crack: 1800, body: 60, tail: 1.1, vol: 0.95 },
    mp: { crack: 2900, body: 140, tail: 0.28, vol: 0.46 },
    mg: { crack: 1650, body: 82, tail: 0.6, vol: 0.7 },
    dmr: { crack: 1950, body: 78, tail: 0.85, vol: 0.8 },
    rakete: { crack: 700, body: 50, tail: 0.9, vol: 0.7 },
    gegner: { crack: 1900, body: 100, tail: 0.45, vol: 0.5 },
  }
  // ---------- Vorgerechnete Schüsse: je Waffe drei Fassungen als fertiger Klang (Stereo), abgespielt mit EINER Quelle ----------
  // Schichten: Überschallknall (erste 2 ms), Druckwelle (Rauschen, dessen Tiefpass zufällt), Schlag (fallender Ton), Bauch (Tiefbass),
  // alles zusammen angezerrt; danach Mechanik (Verschluss hinten / vorn) und eine breite Fahne mit frühen Rückwürfen.
  // Gerechnet wird nach dem Freischalten Stück für Stück im Leerlauf – nie beim Schuss.
  const MECH = { pistole: [0.03, 0.058, 3400, 0.5], gewehr: [0.026, 0.056, 2700, 0.42], mp: [0.022, 0.046, 3100, 0.5], mg: [0.03, 0.062, 2100, 0.55], dmr: [0.032, 0.07, 2400, 0.4] }
  const fertig = new Map(); let plan = null, rechnet = 0
  function baue(kind, leise) {
    const G = GUN[kind], M = MECH[kind], sr = ctx.sampleRate, gross = G.vol > 0.75 ? 1 : 0, dauer = leise ? 0.3 : 0.34 + G.tail * 0.5, n = Math.floor(sr * dauer), b = ctx.createBuffer(2, n, sr), L = b.getChannelData(0), R = b.getChannelData(1)
    const rnd = () => Math.random() * 2 - 1, v = 0.95 + Math.random() * 0.1, tp = f => 1 - Math.exp(-2 * Math.PI * f / sr)
    let lp1 = 0, lp2 = 0, ph = 0, ps = 0, fl = 0, fr = 0, hl = 0, m1 = 0, m2 = 0
    const tDruck = (gross ? 0.036 : 0.019) * v, tSchlag = gross ? 0.06 : 0.034, drive = leise ? 1.4 : gross ? 2.6 : 2.1
    const mf = M ? 2 * Math.PI * M[2] * v / sr : 0, mr = 0.9965, mc = 2 * mr * Math.cos(mf) // schwingendes Blech: Resonator zweiter Ordnung
    for (let i = 0; i < n; i++) {
      const t = i / sr, w = rnd()
      const f = leise ? 1500 * Math.exp(-t / 0.03) + 260 : G.crack * 3.2 * Math.exp(-t / (0.014 + gross * 0.01)) + 240 + gross * -60
      const a = tp(Math.min(f, sr * 0.4)); lp1 += (w - lp1) * a; lp2 += (lp1 - lp2) * a
      let x = lp2 * (leise ? 1.1 : 2.6) * Math.exp(-t / tDruck) * Math.min(1, t * 6000)
      if (!leise) {
        x += w * 0.9 * Math.exp(-t / 0.0011) + (t < 0.0007 ? 1.4 : t < 0.0016 ? -1.1 : 0) // N-Welle
        ph += 2 * Math.PI * (G.body * 0.5 + G.body * 2.1 * Math.exp(-t / 0.022)) / sr; x += Math.sin(ph) * 1.25 * Math.exp(-t / tSchlag) * Math.min(1, t * 900)
        ps += 2 * Math.PI * (44 + 40 * Math.exp(-t / 0.05)) / sr; x += Math.sin(ps) * (0.32 + gross * 0.28) * Math.exp(-t / (0.055 + gross * 0.035)) * Math.min(1, t * 200)
      }
      x = Math.tanh(x * drive) * (leise ? 0.5 : 0.86)
      if (M) {
        let e = 0; for (let k = 0; k < 2; k++) { const d = t - M[k]; if (d >= 0 && d < 0.0035) e += w * (k ? 0.75 : 1) * (1 - d / 0.0035) }
        const y = e * 0.16 + mc * m1 - mr * mr * m2; m2 = m1; m1 = y; x += (y * 0.12 + e * 0.35) * M[3] * (leise ? 1.2 : 0.55)
      }
      let l = x, r = x
      if (!leise) { // Fahne: links und rechts verschieden, wird dumpfer
        const q = tp(300 + 1500 * Math.exp(-t / 0.09)), h = 0.42 * Math.min(1, t * 45) * Math.exp(-t / (G.tail * 0.24)); fl += (rnd() - fl) * q; fr += (rnd() - fr) * q; l += fl * h; r += fr * h
        const j1 = i - Math.floor(sr * 0.021 * v), j2 = i - Math.floor(sr * 0.034 * v); if (j1 >= 0) l += L[j1] * 0.13; if (j2 >= 0) r += R[j2] * 0.13
      }
      const aus = Math.min(1, (n - i) / (sr * 0.05)); L[i] = l * aus; R[i] = r * aus
    }
    let sp = 0; for (let i = 0; i < n; i++) sp = Math.max(sp, Math.abs(L[i]), Math.abs(R[i])); for (let i = 0; i < n; i++) { L[i] *= 0.95 / sp; R[i] *= 0.95 / sp }
    return b
  }
  function rechne() {
    rechnet = 0
    if (!ctx || ctx.state === 'closed') return
    plan ??= [...['gewehr', 'pistole', 'gegner', 'mp', 'schrot', 'sniper', 'mg', 'dmr'].flatMap(k => [[k, 0], [k, 0], [k, 0]]), ...['gewehr', 'mp', 'pistole', 'dmr', 'sniper'].map(k => [k, 1])]
    const p = plan.shift(); if (!p) return
    const key = p[0] + (p[1] ? ':leise' : ''); if (!fertig.has(key)) fertig.set(key, []); fertig.get(key).push(baue(p[0], !!p[1]))
    rechnet = setTimeout(rechne, 60)
  }
  let letzte = 0
  // Fertigen Schuss abspielen; false = noch nicht gerechnet (dann baut shot() ihn wie früher aus Einzelteilen)
  function fertigerSchuss(d, key, vol) {
    const l = fertig.get(key); if (!l?.length) return false
    if (!d) return true
    const s = ctx.createBufferSource(), g = ctx.createGain(), rate = 0.965 + Math.random() * 0.07, t = ctx.currentTime
    letzte = (letzte + 1 + (Math.random() * 2 | 0)) % l.length; s.buffer = l[letzte]; s.playbackRate.value = rate; g.gain.value = vol; s.connect(g).connect(d); s.start(t); halte(d, t + s.buffer.duration / rate)
    return true
  }
  return {
    unlock,
    get running() { return ok() },
    // Schuss. dist = Entfernung zum Hörer (0 = eigener). Drei Schichten: nah (Knall, Druck, Mechanik), Fahne (Hall),
    // ab 35 m eine eigene ferne Schicht (dumpfer Schlag mit langem Nachhall, kommt mit Schall-Laufzeit an).
    // Drinnen: kürzere Fahne, mehr Druck, zwei frühe Rückwürfe von den Wänden.
    shot(kind = 'gewehr', { loud = 1, dist = 0, pan = 0 } = {}) {
      if (!ok()) return
      const G = GUN[kind] || GUN.gewehr, far = Math.max(0, dist), eigen = far < 1, inn = room === 'innen'
      const fern = Math.min(1, Math.max(0, (far - 35) / 45)) // 0 bis 35 m, 1 ab 80 m
      const d = out(G.vol * Math.max(0.05, 1 / (1 + far * 0.06)) * (1 - 0.6 * fern), far > 4 ? Math.max(500, 9000 / (1 + far * 0.08)) : 16000, pan, loud < 0.6 ? 0.08 : Math.min(0.9, 0.32 + far * 0.012), eigen)
      if (loud < 0.6 && fertigerSchuss(d, (kind === 'gegner' ? 'gewehr' : kind) + ':leise', 0.62)) return
      if (loud < 0.6) { // Schalldämpfer: „Pfft“ + Mechanik
        burst(d, { dur: 0.09, freq: 900, q: 0.5, vol: 0.35, type: 'lowpass', sweep: 0.4 }); click(d, 0.01, 2400, 0.18); return
      }
      // leicht andere Tonhöhe je Schuss
      const pv = 0.94 + Math.random() * 0.12, druck = inn ? 1.3 : 1, fahne = G.tail * (inn ? 0.4 : 1)
      // eigener Schuss: Druckwelle im Bauch (tiefer Sinus-Schlag) + harter Anschlag
      const fertigDa = fertigerSchuss(d, kind, eigen ? 1.35 * (inn ? 1.12 : 1) : 1.1)
      if (!fertigDa) {
      if (eigen) { tone(d, { f0: 95 * pv, f1: 38, dur: 0.22, vol: Math.min(1, (kind === 'pistole' ? 0.55 : 0.85) * druck), type: 'sine' }); burst(d, { dur: 0.012, freq: 5200, q: 0.5, vol: 0.7, type: 'highpass' }) }
      burst(d, { dur: 0.06, freq: G.crack * pv, q: 0.6, vol: 0.9 })
      burst(d, { dur: 0.16, freq: G.crack * 0.5, q: 0.4, vol: 0.5, type: 'lowpass', sweep: 0.3 })
      tone(d, { f0: G.body * 2.2, f1: G.body * 0.5, dur: 0.14, vol: Math.min(0.8, 0.55 * druck), type: 'sine' })
      burst(d, { dur: fahne, freq: 600, q: 0.3, vol: 0.12, type: 'lowpass', sweep: 0.3, delay: 0.03, attack: 0.03 })
      }
      if (inn && far < 25) { // der Raum schlägt zurück
        burst(d, { dur: 0.035, freq: G.crack * 0.7, q: 0.8, vol: 0.32, delay: 0.019 })
        burst(d, { dur: 0.05, freq: G.crack * 0.45, q: 0.7, vol: 0.2, delay: 0.034 })
      }
      if (!fertigDa && kind !== 'rakete' && kind !== 'gegner') click(d, 0.02, 4200, 0.1)
      if (kind === 'rakete') burst(d, { dur: 0.8, freq: 1800, q: 0.4, vol: 0.35, sweep: 0.2, delay: 0.02 })
      if (fern > 0) {
        const lauf = Math.min(0.3, far / 343), f = out(G.vol * 0.55 * fern / (1 + far * 0.012), 1100, pan, inn ? 0.5 : 0.95)
        burst(f, { dur: 0.22, freq: 420, q: 0.5, vol: 0.8, type: 'lowpass', sweep: 0.35, delay: lauf, attack: 0.012 })
        tone(f, { f0: G.body * 1.2, f1: G.body * 0.45, dur: 0.24, vol: 0.5, type: 'sine', delay: lauf })
        burst(f, { dur: G.tail * (inn ? 0.6 : 1.6), freq: 380, q: 0.3, vol: 0.2, type: 'lowpass', sweep: 0.4, delay: lauf + 0.05, attack: 0.06 })
      }
    },
    // Nachladen der Schrotflinte: eine Patrone einschieben
    reload() { if (!ok()) return; const d = out(0.5); click(d, 0.1, 2200, 0.3); burst(d, { dur: 0.06, freq: 1500, q: 1.5, vol: 0.2, delay: 0.15 }) },
    // Nachladen in Marken: -1 = Griff zum Magazin, 0 = Magazin raus, 1 = Magazin rein, 2 = durchladen. Schwere Waffen klingen tiefer.
    lade(marke, kind = 'gewehr') {
      if (!ok()) return
      const d = out(0.5), k = kind === 'pistole' || kind === 'mp' ? 1.25 : kind === 'mg' || kind === 'raketenwerfer' ? 0.7 : kind === 'scharfschuetze' || kind === 'dmr' ? 0.85 : 1
      if (marke < 0) burst(d, { dur: 0.1, freq: 1300 * k, q: 0.8, vol: 0.1, attack: 0.03 })
      else if (marke === 0) { click(d, 0, 1800 * k, 0.35); burst(d, { dur: 0.09, freq: 900 * k, q: 1, vol: 0.18, delay: 0.03, sweep: 0.6 }) }
      else if (marke === 1) { burst(d, { dur: 0.07, freq: 1100 * k, q: 1, vol: 0.14, sweep: 1.5, attack: 0.03 }); click(d, 0.06, 2400 * k, 0.42); tone(d, { f0: 190 * k, f1: 90 * k, dur: 0.06, vol: 0.25, delay: 0.06 }) }
      else { click(d, 0, 3400 * k, 0.35); burst(d, { dur: 0.05, freq: 1500 * k, q: 1.2, vol: 0.16, delay: 0.02 }); click(d, 0.09, 1700 * k, 0.34) }
    },
    pump(kind) { if (!ok()) return; const d = out(0.5); if (kind === 'scharfschuetze') { click(d, 0.05, 1500, 0.3); click(d, 0.35, 2600, 0.35) } else { burst(d, { dur: 0.07, freq: 1100, q: 1.2, vol: 0.3 }); click(d, 0.12, 2000, 0.35) } },
    empty() { if (ok()) click(out(0.6), 0, 3800, 0.3) },
    swap() { if (ok()) { const d = out(0.4); burst(d, { dur: 0.12, freq: 1400, q: 0.8, vol: 0.12 }); click(d, 0.1, 2600, 0.2) } },
    step(surface = 'stein', vol = 0.5, pan = 0) {
      if (!ok()) return
      const d = out(vol * 0.5, 20000, pan)
      const S = { stein: [1600, 3, 0.05], erde: [500, 0.8, 0.09], gras: [2500, 0.5, 0.08], holz: [700, 2, 0.06], metall: [3200, 6, 0.05], kies: [3000, 0.6, 0.1] }[surface] || [1200, 1, 0.06]
      burst(d, { dur: S[2], freq: S[0] * (0.85 + Math.random() * 0.3), q: S[1], vol: 0.5 })
      tone(d, { f0: 120, f1: 60, dur: 0.05, vol: 0.12 })
    },
    setRoom,
    get room() { return room },
    land(v = 0.5) { if (ok()) { const d = out(v); burst(d, { dur: 0.16, freq: 400, q: 0.6, vol: 0.6, type: 'lowpass', sweep: 0.4 }); tone(d, { f0: 90, f1: 45, dur: 0.12, vol: 0.4 }) } },
    // Treffer-Ton: Kopf hell mit Nachklang, Panzer als stumpfes Blech, sonst kurz
    hit(head, zone) {
      if (!ok()) return
      const d = out(0.45, 20000, 0, 0, true)
      if (zone === 'panzer') { tone(d, { f0: 760, f1: 700, dur: 0.07, vol: 0.34, type: 'square' }); burst(d, { dur: 0.04, freq: 3100, q: 7, vol: 0.3 }); return }
      tone(d, { f0: head ? 2400 : 1600, f1: head ? 1800 : 1200, dur: 0.05, vol: 0.4, type: 'triangle' })
      if (head) tone(d, { f0: 3200, f1: 3000, dur: 0.06, vol: 0.2, type: 'sine', delay: 0.03 })
    },
    kill() { if (ok()) { const d = out(0.4, 20000, 0, 0, true); tone(d, { f0: 900, f1: 900, dur: 0.07, vol: 0.3, type: 'triangle' }); tone(d, { f0: 1350, f1: 1350, dur: 0.1, vol: 0.25, type: 'triangle', delay: 0.07 }) } },
    // Einschlag: surf = 'stein' | 'metall' | 'holz' | 'glas' | 'erde' | 'koerper', dist = Entfernung zum Hörer (m)
    impact(surf = 'stein', dist = 5) {
      if (!ok() || dist > 60) return
      const E = EINSCHLAG[surf] || EINSCHLAG.stein, d = out(0.35 / (1 + dist * 0.15), 7000), pv = 0.85 + Math.random() * 0.3
      burst(d, { dur: E[2], freq: E[0] * pv, q: E[1], vol: E[3] })
      if (E[4]) tone(d, { f0: E[4] * pv, f1: E[4] * 0.5, dur: E[2] * 1.2, vol: 0.3 })
      if (surf === 'metall') tone(d, { f0: 2900 * pv, f1: 2500 * pv, dur: 0.09, vol: 0.12, type: 'triangle' }) // Nachklingen
      if (surf === 'glas') for (let i = 0; i < 3; i++) tone(d, { f0: 5200 + Math.random() * 2600, f1: 4600, dur: 0.035, vol: 0.13, delay: 0.02 + i * 0.03 + Math.random() * 0.02 }) // Splitter
    },
    // Rutschen: Stoff und Sohlen über den Boden, wird dumpfer und leiser
    slide() { if (ok()) { const d = out(0.4); burst(d, { dur: 0.55, freq: 1500, q: 0.5, vol: 0.4, type: 'lowpass', sweep: 0.3, attack: 0.03 }); burst(d, { dur: 0.3, freq: 3400, q: 1.5, vol: 0.12, sweep: 0.5, attack: 0.02 }) } },
    // Uhr-Tick für Fristen und Zünder; hoch = letzte Sekunden
    tick(hoch = false) { if (ok()) { const d = out(0.35, 20000, 0, 0, true); tone(d, { f0: hoch ? 1900 : 1250, f1: hoch ? 1850 : 1200, dur: 0.035, vol: 0.35, type: 'square' }); burst(d, { dur: 0.012, freq: 5200, q: 2, vol: 0.2 }) } },
    // Hörer für ruf(): Ort und Blickrichtung des Spielers (der Shooter setzt das je Bild)
    hoerer(x, z, yaw) { ohr.x = x; ohr.z = z; ohr.yaw = yaw },
    // Ruf eines Gegners als kurzer Formant-Laut ohne Worte: art = 'kontakt' | 'granate' | 'laden' | 'mann' (Verlust) | 'sicht', pos = { x, z } in der Welt
    ruf(art, pos) {
      const silben = RUFE[art]; if (!silben || !ok()) return
      let dist = 8, pan = 0
      if (pos) { const dx = pos.x - ohr.x, dz = pos.z - ohr.z; dist = Math.hypot(dx, dz); pan = dist > 0.5 ? (dx * Math.cos(ohr.yaw) - dz * Math.sin(ohr.yaw)) / dist * 0.8 : 0 }
      if (dist > 70) return
      const d = out(0.5 / (1 + dist * 0.05), Math.max(1400, 9000 / (1 + dist * 0.06)), pan, Math.min(0.6, 0.12 + dist * 0.012), true)
      const hoch = 0.92 + Math.random() * 0.2 // jede Stimme etwas anders
      let t = ctx.currentTime + 0.01
      for (const [dur, f1, f2, p0, p1] of silben) {
        const o = ctx.createOscillator(); o.type = 'sawtooth'; o.frequency.setValueAtTime(p0 * hoch, t); o.frequency.linearRampToValueAtTime(p1 * hoch, t + dur)
        const g = ctx.createGain(); g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(1, t + 0.018); g.gain.setValueAtTime(1, t + dur * 0.6); g.gain.exponentialRampToValueAtTime(0.0001, t + dur)
        o.connect(g)
        for (const [f, q, v] of [[f1, 7, 0.9], [f2, 9, 0.55], [2700, 6, 0.16]]) { const b = ctx.createBiquadFilter(); b.type = 'bandpass'; b.frequency.value = f * hoch; b.Q.value = q; const bg = ctx.createGain(); bg.gain.value = v; g.connect(b).connect(bg).connect(d) }
        o.start(t); o.stop(t + dur + 0.02); t += dur + 0.025
      }
      halte(d, t)
    },
    // Kugel auf dem Schild: hartes Klacken mit kurzem Nachklang, beim Zerbrechen Splittern
    schild(bruch = false) {
      if (!ok()) return
      const d = out(bruch ? 0.9 : 0.42)
      burst(d, { dur: 0.05, freq: 2600, q: 1.2, vol: 0.8, sweep: 0.5 }); tone(d, { f0: 640 + Math.random() * 90, f1: 420, dur: 0.12, vol: 0.4, type: 'triangle' })
      if (bruch) { burst(d, { dur: 0.35, freq: 3800, q: 0.8, vol: 0.7, sweep: 0.4 }); tone(d, { f0: 240, f1: 80, dur: 0.25, vol: 0.6, type: 'sine' }) }
    },
    // Funkspruch: Rauschsperre auf, verzerrte Silben im schmalen Band, Rauschsperre zu. n = Silben
    funk(n = 6) {
      if (!ok()) return
      const d = out(0.3, 3200), t0 = ctx.currentTime + 0.09
      burst(d, { dur: 0.07, freq: 2400, q: 1.5, vol: 0.5 })
      const o = ctx.createOscillator(); o.type = 'sawtooth'
      const g = ctx.createGain(); g.gain.value = 0.0001
      let t = t0
      for (let i = 0; i < n; i++) {
        const dur = 0.07 + Math.random() * 0.09, f = 185 + Math.random() * 60 - i * 4
        o.frequency.setValueAtTime(f, t); o.frequency.linearRampToValueAtTime(f * (0.86 + Math.random() * 0.2), t + dur)
        g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(0.55, t + 0.015); g.gain.exponentialRampToValueAtTime(0.0001, t + dur); t += dur + 0.018
      }
      for (const [f, q, v] of [[700 + Math.random() * 150, 5, 1], [1500 + Math.random() * 300, 6, 0.7]]) { const b = ctx.createBiquadFilter(); b.type = 'bandpass'; b.frequency.value = f; b.Q.value = q; const bg = ctx.createGain(); bg.gain.value = v; g.connect(b).connect(bg).connect(d) }
      o.connect(g); o.start(t0); o.stop(t + 0.02); halte(d, t + 0.2)
      burst(d, { dur: 0.09, freq: 1900, q: 1.5, vol: 0.45, delay: t - ctx.currentTime })
    },
    // Zahl der gerade laufenden Klänge (höchstens 24)
    get stimmen() { if (!ctx) return 0; let n = 0; for (const v of stimmen) if (v.ende > ctx.currentTime) n++; return n },
    whiz(pan = 0) { if (ok()) { const d = out(0.25, 20000, pan); burst(d, { dur: 0.12, freq: 3000, q: 4, vol: 0.4, sweep: 0.5, attack: 0.04 }) } },
    hurt() { if (ok()) { const d = out(0.5); burst(d, { dur: 0.1, freq: 300, q: 0.7, vol: 0.5, type: 'lowpass' }); tone(d, { f0: 180, f1: 90, dur: 0.15, vol: 0.3, type: 'sawtooth' }) } },
    // Eigene Klänge aus den Bausteinen (Hüpfspiel u. a.): custom(({ out, burst, tone }) => …), nur wenn der Ton läuft
    custom(fn) { if (ok()) try { fn({ out, burst, tone, click }) } catch { } },
    shell(delay = 0.35) { if (ok()) { const d = out(0.15); for (let i = 0; i < 2; i++) tone(d, { f0: 5200 + Math.random() * 800, f1: 4800, dur: 0.04, vol: 0.2, type: 'sine', delay: delay + i * 0.09 }) } },
    dispose() { for (const e of evs) removeEventListener(e, unlock, { capture: true }); stimmen.length = 0; clearTimeout(rechnet); fertig.clear(); try { ctx?.close() } catch { } },
  }
}
