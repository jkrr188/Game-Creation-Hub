// Waffen-, Schritt- und Nachlade-Klänge aus Code (WebAudio, keine Dateien).
// Eigener AudioContext, freigeschaltet nur durch Klick/Tipp/Taste (Nutzer-Geste). Spielt nur, wenn der Hub-Ton läuft
// (hubAudio.running = an und nicht stumm). Lautstärke folgt dem Hub-Regler.
export function createSfx(hubAudio) {
  let ctx = null, master = null, comp = null, noiseBuf = null, volume = 1
  let verb = null, verbIn = null, echo = null, echoFb = null, echoOut = null, room = 'aussen'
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
  const evs = ['pointerdown', 'keydown', 'touchstart']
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
  function out(vol, lp = 20000, pan = 0, send = 0) {
    const g = ctx.createGain(); g.gain.value = vol
    const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = lp
    let node = g; g.connect(f)
    if (ctx.createStereoPanner) { const p = ctx.createStereoPanner(); p.pan.value = Math.max(-1, Math.min(1, pan)); f.connect(p).connect(master) } else f.connect(master)
    if (send > 0 && verbIn) { const s = ctx.createGain(); s.gain.value = send; g.connect(s); s.connect(verbIn); if (room !== 'innen') s.connect(echo) }
    return node
  }
  function burst(dst, { dur = 0.1, freq = 2000, q = 0.7, vol = 0.3, type = 'bandpass', sweep = 0, delay = 0, attack = 0.002 }) {
    const t = ctx.currentTime + delay
    const s = ctx.createBufferSource(); s.buffer = noise(); s.playbackRate.value = 0.8 + Math.random() * 0.4
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.setValueAtTime(freq, t); f.Q.value = q
    if (sweep) f.frequency.exponentialRampToValueAtTime(Math.max(30, freq * sweep), t + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(vol, t + attack); g.gain.exponentialRampToValueAtTime(0.0001, t + dur)
    s.connect(f).connect(g).connect(dst); s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.05)
  }
  function tone(dst, { f0 = 200, f1 = 60, dur = 0.1, vol = 0.2, type = 'sine', delay = 0 }) {
    const t = ctx.currentTime + delay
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
  return {
    unlock,
    get running() { return ok() },
    shot(kind = 'gewehr', { loud = 1, dist = 0, pan = 0 } = {}) {
      if (!ok()) return
      const G = GUN[kind] || GUN.gewehr, far = Math.max(0, dist)
      const d = out(G.vol * Math.max(0.05, 1 / (1 + far * 0.06)), far > 4 ? Math.max(500, 9000 / (1 + far * 0.08)) : 16000, pan, loud < 0.6 ? 0.08 : Math.min(0.9, 0.32 + far * 0.012))
      if (loud < 0.6) { // Schalldämpfer: „Pfft“ + Mechanik
        burst(d, { dur: 0.09, freq: 900, q: 0.5, vol: 0.35, type: 'lowpass', sweep: 0.4 }); click(d, 0.01, 2400, 0.18); return
      }
      // eigener Schuss: Druckwelle im Bauch (tiefer Sinus-Schlag) + harter Anschlag; leicht andere Tonhöhe je Schuss
      const pv = 0.94 + Math.random() * 0.12
      if (far < 1) { tone(d, { f0: 95 * pv, f1: 38, dur: 0.22, vol: kind === 'pistole' ? 0.55 : 0.85, type: 'sine' }); burst(d, { dur: 0.012, freq: 5200, q: 0.5, vol: 0.7, type: 'highpass' }) }
      burst(d, { dur: 0.06, freq: G.crack * pv, q: 0.6, vol: 0.9 })
      burst(d, { dur: 0.16, freq: G.crack * 0.5, q: 0.4, vol: 0.5, type: 'lowpass', sweep: 0.3 })
      tone(d, { f0: G.body * 2.2, f1: G.body * 0.5, dur: 0.14, vol: 0.55, type: 'sine' })
      burst(d, { dur: G.tail, freq: 600, q: 0.3, vol: 0.12, type: 'lowpass', sweep: 0.3, delay: 0.03, attack: 0.03 })
      if (kind !== 'rakete' && kind !== 'gegner') click(d, 0.02, 4200, 0.1)
      if (kind === 'rakete') burst(d, { dur: 0.8, freq: 1800, q: 0.4, vol: 0.35, sweep: 0.2, delay: 0.02 })
    },
    // Nachladen: Magazin raus, rein, Verschluss
    reload(kind, dur = 2) {
      if (!ok()) return
      const d = out(0.5)
      if (kind === 'schrotflinte') { click(d, 0.1, 2200, 0.3); burst(d, { dur: 0.06, freq: 1500, q: 1.5, vol: 0.2, delay: 0.15 }); return }
      if (kind === 'granate') { click(d, 0.05, 5000, 0.15); return }
      click(d, 0.08, 1800, 0.35); burst(d, { dur: 0.08, freq: 900, q: 1, vol: 0.18, delay: 0.12 })
      click(d, dur * 0.6, 2400, 0.4); click(d, dur * 0.85, 3400, 0.35); click(d, dur * 0.9, 1700, 0.3)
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
    hit(head) { if (ok()) { const d = out(0.45); tone(d, { f0: head ? 2400 : 1600, f1: head ? 1800 : 1200, dur: 0.05, vol: 0.4, type: 'triangle' }); if (head) tone(d, { f0: 3200, f1: 3000, dur: 0.06, vol: 0.2, type: 'sine', delay: 0.03 }) } },
    kill() { if (ok()) { const d = out(0.4); tone(d, { f0: 900, f1: 900, dur: 0.07, vol: 0.3, type: 'triangle' }); tone(d, { f0: 1350, f1: 1350, dur: 0.1, vol: 0.25, type: 'triangle', delay: 0.07 }) } },
    impact(dist = 5, surface = 'stein') { if (!ok() || dist > 60) return; const d = out(0.35 / (1 + dist * 0.15), 7000); burst(d, { dur: 0.04, freq: surface === 'metall' ? 4500 : 2400, q: surface === 'metall' ? 8 : 1.2, vol: 0.5 }) },
    whiz(pan = 0) { if (ok()) { const d = out(0.25, 20000, pan); burst(d, { dur: 0.12, freq: 3000, q: 4, vol: 0.4, sweep: 0.5, attack: 0.04 }) } },
    hurt() { if (ok()) { const d = out(0.5); burst(d, { dur: 0.1, freq: 300, q: 0.7, vol: 0.5, type: 'lowpass' }); tone(d, { f0: 180, f1: 90, dur: 0.15, vol: 0.3, type: 'sawtooth' }) } },
    // Eigene Klänge aus den Bausteinen (Hüpfspiel u. a.): custom(({ out, burst, tone }) => …), nur wenn der Ton läuft
    custom(fn) { if (ok()) try { fn({ out, burst, tone, click }) } catch { } },
    shell(delay = 0.35) { if (ok()) { const d = out(0.15); for (let i = 0; i < 2; i++) tone(d, { f0: 5200 + Math.random() * 800, f1: 4800, dur: 0.04, vol: 0.2, type: 'sine', delay: delay + i * 0.09 }) } },
    dispose() { for (const e of evs) removeEventListener(e, unlock, { capture: true }); try { ctx?.close() } catch { } },
  }
}
