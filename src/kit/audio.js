// Klang aus Code (WebAudio), keine Dateien. Nur nach Klick/Tipp freischalten.
export function createAudio() {
  let ctx = null, master = null, engine = null, engineGain = null, noiseBuf = null, muted = false, volume = 1
  const ok = () => ctx && ctx.state === 'running' && !muted
  function noise() {
    if (noiseBuf) return noiseBuf
    noiseBuf = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate)
    const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
    return noiseBuf
  }
  // Motorrad-Klang: drei leicht verstimmte Schwinger, angezerrt, dazu Fahrtwind aus Rauschen (entsteht erst bei Bedarf)
  let moto = null
  function motoNodes() {
    if (moto) return moto
    const osc = (type, detune, vol, into) => { const o = ctx.createOscillator(), g = ctx.createGain(); o.type = type; o.frequency.value = 50; o.detune.value = detune; g.gain.value = vol; o.connect(g).connect(into); o.start(); return o }
    const shaper = ctx.createWaveShaper(), curve = new Float32Array(513)
    for (let i = 0; i < 513; i++) curve[i] = Math.tanh((i / 256 - 1) * 3.2)
    shaper.curve = curve
    const lp = ctx.createBiquadFilter(); lp.type = 'lowpass'; lp.frequency.value = 500; lp.Q.value = 1.4
    const gain = ctx.createGain(); gain.gain.value = 0
    const main = osc('sawtooth', 0, 0.5, shaper), twin = osc('sawtooth', 14, 0.3, shaper), sub = osc('square', -6, 0.35, shaper)
    shaper.connect(lp).connect(gain).connect(master)
    const src = ctx.createBufferSource(); src.buffer = noise(); src.loop = true
    const bp = ctx.createBiquadFilter(); bp.type = 'bandpass'; bp.frequency.value = 500; bp.Q.value = 0.5
    const wind = ctx.createGain(); wind.gain.value = 0
    src.connect(bp).connect(wind).connect(master); src.start()
    return (moto = { main, twin, sub, lp, gain, bp, wind })
  }
  function burst({ dur = 0.08, freq = 1800, q = 0.8, vol = 0.25, type = 'bandpass', sweep = 0, attack = 0 }) {
    if (!ok()) return
    const s = ctx.createBufferSource(); s.buffer = noise(); s.loop = dur > 0.9
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = freq; f.Q.value = q
    if (sweep) f.frequency.exponentialRampToValueAtTime(Math.max(40, freq * sweep), ctx.currentTime + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(attack ? 0.001 : vol, ctx.currentTime)
    if (attack) g.gain.exponentialRampToValueAtTime(vol, ctx.currentTime + attack)
    g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + dur)
    s.connect(f).connect(g).connect(master); s.start(); s.stop(ctx.currentTime + dur + 0.02)
  }
  function tone({ f0 = 440, f1 = 220, dur = 0.15, vol = 0.15, type = 'square' }) {
    if (!ok()) return
    const o = ctx.createOscillator(); o.type = type; o.frequency.setValueAtTime(f0, ctx.currentTime); o.frequency.exponentialRampToValueAtTime(f1, ctx.currentTime + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, ctx.currentTime); g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + dur)
    o.connect(g).connect(master); o.start(); o.stop(ctx.currentTime + dur + 0.02)
  }
  const sounds = {
    mg: () => { burst({ dur: 0.07, freq: 2200, q: 0.7, vol: 0.18 }); tone({ f0: 180, f1: 60, dur: 0.06, vol: 0.12, type: 'sawtooth' }) },
    rocket: () => burst({ dur: 0.45, freq: 900, q: 0.5, vol: 0.25, sweep: 0.2 }),
    boom: () => { burst({ dur: 0.9, freq: 400, q: 0.4, vol: 0.6, type: 'lowpass', sweep: 0.1 }); tone({ f0: 90, f1: 30, dur: 0.6, vol: 0.35, type: 'sine' }) },
    hit: () => tone({ f0: 900, f1: 500, dur: 0.05, vol: 0.08 }),
    crash: () => burst({ dur: 0.25, freq: 600, q: 0.6, vol: 0.35, sweep: 0.4 }),
    pickup: () => { tone({ f0: 520, f1: 1040, dur: 0.12, vol: 0.12, type: 'triangle' }); setTimeout(() => tone({ f0: 780, f1: 1560, dur: 0.12, vol: 0.1, type: 'triangle' }), 70) },
    wave: () => { [0, 120, 240].forEach((t, i) => setTimeout(() => tone({ f0: 330 * (i + 2) / 2, f1: 330 * (i + 2) / 2, dur: 0.18, vol: 0.12, type: 'square' }), t)) },
    hurt: () => tone({ f0: 220, f1: 90, dur: 0.18, vol: 0.18, type: 'sawtooth' }),
    land: () => { burst({ dur: 0.18, freq: 300, q: 0.6, vol: 0.35, type: 'lowpass', sweep: 0.3 }); tone({ f0: 110, f1: 50, dur: 0.15, vol: 0.2, type: 'sine' }) },
    hard: () => { burst({ dur: 0.3, freq: 500, q: 0.5, vol: 0.45, sweep: 0.3 }); tone({ f0: 160, f1: 40, dur: 0.25, vol: 0.25, type: 'square' }) },
    perfect: () => { [0, 70, 140].forEach((t, i) => setTimeout(() => tone({ f0: 660 * (1 + i * 0.26), f1: 660 * (1 + i * 0.26), dur: 0.12, vol: 0.09, type: 'triangle' }), t)) },
    ring: () => { tone({ f0: 990, f1: 1980, dur: 0.18, vol: 0.1, type: 'triangle' }); setTimeout(() => tone({ f0: 1320, f1: 2640, dur: 0.2, vol: 0.08, type: 'triangle' }), 80) },
    moo: () => { tone({ f0: 170, f1: 120, dur: 0.9, vol: 0.16, type: 'sawtooth' }); tone({ f0: 340, f1: 230, dur: 0.8, vol: 0.05, type: 'triangle' }) },
    boing: () => tone({ f0: 180, f1: 700, dur: 0.35, vol: 0.14, type: 'sine' }),
    turbo: () => burst({ dur: 0.5, freq: 1500, q: 0.6, vol: 0.2, sweep: 3 }),
    cheer: () => { burst({ dur: 2.4, freq: 1100, q: 0.9, vol: 0.16, attack: 0.35 }); burst({ dur: 1.9, freq: 2300, q: 1.6, vol: 0.07, attack: 0.5 }) },
    pop: () => { burst({ dur: 0.07, freq: 420, q: 0.7, vol: 0.28 }); setTimeout(() => burst({ dur: 0.05, freq: 600, q: 0.7, vol: 0.18 }), 90) },
    split: () => tone({ f0: 880, f1: 880, dur: 0.12, vol: 0.07, type: 'triangle' }),
  }
  return {
    async unlock() {
      try {
        if (!ctx) {
          ctx = new (window.AudioContext || window.webkitAudioContext)()
          master = ctx.createGain(); master.gain.value = 0.7 * volume; master.connect(ctx.destination)
          engine = ctx.createOscillator(); engine.type = 'sawtooth'; engine.frequency.value = 45
          const lp = ctx.createBiquadFilter(); lp.type = 'lowpass'; lp.frequency.value = 500
          engineGain = ctx.createGain(); engineGain.gain.value = 0
          engine.connect(lp).connect(engineGain).connect(master); engine.start()
        }
        if (ctx.state !== 'running') await ctx.resume()
        return ctx.state === 'running'
      } catch { return false }
    },
    play(name) { try { sounds[name]?.() } catch { } },
    engine(speed, throttle) {
      if (!ok()) return
      const t = ctx.currentTime
      engine.frequency.setTargetAtTime(40 + Math.abs(speed) * 4.5 + Math.abs(throttle) * 12, t, 0.08)
      engineGain.gain.setTargetAtTime(0.035 + Math.abs(throttle) * 0.05, t, 0.1)
    },
    // Motorrad: Frequenz + Lautstärke direkt (Spiel rechnet Drehzahl selbst)
    // load = Gasstellung 0…1 (heller und rauer), wind = Fahrtwind 0…1
    motor(freq, vol, load = 0, wind = 0) {
      if (!ok()) return
      const t = ctx.currentTime, m = motoNodes()
      m.main.frequency.setTargetAtTime(freq, t, 0.04); m.twin.frequency.setTargetAtTime(freq, t, 0.04); m.sub.frequency.setTargetAtTime(freq / 2, t, 0.05)
      m.lp.frequency.setTargetAtTime(320 + load * 1300 + freq * 2, t, 0.06)
      m.gain.gain.setTargetAtTime(vol, t, 0.06)
      m.bp.frequency.setTargetAtTime(350 + wind * 900, t, 0.15); m.wind.gain.setTargetAtTime(wind * wind * 0.16, t, 0.15)
    },
    // Lautstärke 0…1 (geht auch vor dem Freischalten)
    setVolume(v) { volume = Math.max(0, Math.min(1, +v || 0)); if (master) master.gain.value = 0.7 * volume },
    setMuted(m) { muted = m; if (engineGain && ctx) engineGain.gain.value = 0; if (moto) { moto.gain.gain.value = 0; moto.wind.gain.value = 0 } },
    get running() { return ok() },
  }
}
