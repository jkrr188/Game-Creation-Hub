// Klang aus Code (WebAudio), keine Dateien. Nur nach Klick/Tipp freischalten.
import { singleCylinder } from './moto/engine.js'
export function createAudio() {
  let bike, legacy, exhaust, selected = false
  function selectMotor(isBike) {
    if (selected === isBike) return
    selected = isBike
    const t = ctx.currentTime
    legacy.gain.setTargetAtTime(isBike ? 0 : 1, t, .018)
    exhaust.gain.setTargetAtTime(isBike ? 1 : 0, t, .018)
  }
  let ctx = null, master = null, sfxBus = null, engineBus = null, musicBus = null, engine = null, engineGain = null, noiseBuf = null, muted = false, volume = 1
  const mix = { sfx: 1, engine: 1, music: 0.6 } // Anteile je Kanal (Werkstatt → Ton)
  const ok = () => ctx && ctx.state === 'running' && !muted
  function noise() {
    if (noiseBuf) return noiseBuf
    noiseBuf = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate)
    const d = noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1
    return noiseBuf
  }
  function burst({ dur = 0.08, freq = 1800, q = 0.8, vol = 0.25, type = 'bandpass', sweep = 0 }) {
    if (!ok()) return
    const s = ctx.createBufferSource(); s.buffer = noise()
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = freq; f.Q.value = q
    if (sweep) f.frequency.exponentialRampToValueAtTime(Math.max(40, freq * sweep), ctx.currentTime + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, ctx.currentTime); g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + dur)
    s.connect(f).connect(g).connect(sfxBus); s.start(); s.stop(ctx.currentTime + dur + 0.02)
  }
  function tone({ f0 = 440, f1 = 220, dur = 0.15, vol = 0.15, type = 'square' }) {
    if (!ok()) return
    const o = ctx.createOscillator(); o.type = type; o.frequency.setValueAtTime(f0, ctx.currentTime); o.frequency.exponentialRampToValueAtTime(f1, ctx.currentTime + dur)
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, ctx.currentTime); g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + dur)
    o.connect(g).connect(sfxBus); o.start(); o.stop(ctx.currentTime + dur + 0.02)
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
    beep: () => tone({ f0: 660, f1: 660, dur: 0.16, vol: 0.12, type: 'square' }),
    go: () => { tone({ f0: 990, f1: 990, dur: 0.4, vol: 0.13, type: 'square' }); burst({ dur: 0.25, freq: 2600, q: 1.2, vol: 0.3, sweep: 0.5 }) }, // Startgatter fällt: Piep + Metall-Klack
    rallyGravel: () => burst({dur:.15, freq:870, q:.63, vol:.12, sweep:.74}),
    rallyScrub: () => burst({dur:.17, freq:1480, q:6, vol:.14, sweep:.89}),
    cheer: () => { burst({ dur: 1.6, freq: 1100, q: 0.35, vol: 0.18, sweep: 0.8 }); burst({ dur: 1.2, freq: 2400, q: 0.6, vol: 0.08, sweep: 0.7 }) }, // Publikum jubelt
    // Motocross: Schub nach perfekter Landung · Lawinen-Grollen (k = Nähe 0..1, alle 0,4 s neu) · Ausgeschieden
    schub: () => { burst({ dur: 0.55, freq: 700, q: 0.7, vol: 0.2, sweep: 4 }); tone({ f0: 150, f1: 430, dur: 0.4, vol: 0.07, type: 'sawtooth' }) },
    lawine: (k = 0.5) => { burst({ dur: 0.9, freq: 130, q: 0.4, vol: 0.12 + 0.5 * k, type: 'lowpass', sweep: 0.7 }); if (k > 0.45) burst({ dur: 0.6, freq: 900, q: 0.3, vol: 0.14 * k, sweep: 0.5 }) },
    raus: () => { [0, 170, 340].forEach((t, i) => setTimeout(() => tone({ f0: 392 / (1 + i * 0.22), f1: 370 / (1 + i * 0.22), dur: 0.2, vol: 0.12, type: 'square' }), t)) },
  }
  return {
    async unlock() {
      try {
        if (!ctx) {
          ctx = new (window.AudioContext || window.webkitAudioContext)()
          master = ctx.createGain(); master.gain.value = 0.7 * volume; master.connect(ctx.destination)
          sfxBus = ctx.createGain(); sfxBus.gain.value = mix.sfx; sfxBus.connect(master)
          engineBus = ctx.createGain(); engineBus.gain.value = mix.engine; engineBus.connect(master)
          musicBus = ctx.createGain(); musicBus.gain.value = mix.music; musicBus.connect(master)
          engine = ctx.createOscillator(); engine.type = 'sawtooth'; engine.frequency.value = 45
          const lp = ctx.createBiquadFilter(); lp.type = 'lowpass'; lp.frequency.value = 500
          engineGain = ctx.createGain(); engineGain.gain.value = 0
          legacy = ctx.createGain()
          engine.connect(lp).connect(legacy).connect(engineGain).connect(engineBus); engine.start()
        }
        if (ctx.state !== 'running') await ctx.resume()
        return ctx.state === 'running'
      } catch { return false }
    },
    play(name, k) { try { sounds[name]?.(k) } catch { } },
    engine(speed, throttle) {
      if (!ok()) return
      const t = ctx.currentTime
      if (bike) selectMotor(false)
      engine.frequency.setTargetAtTime(40 + Math.abs(speed) * 4.5 + Math.abs(throttle) * 12, t, 0.08)
      engineGain.gain.setTargetAtTime(0.035 + Math.abs(throttle) * 0.05, t, 0.1)
    },
    // Motorrad: Frequenz + Lautstärke direkt (Spiel rechnet Drehzahl selbst)
    motor(freq, vol, ride) {
      if (!ok()) return
      const t = ctx.currentTime
      if (ride && !bike) {
        exhaust = ctx.createGain()
        exhaust.gain.value = 0
        exhaust.connect(engineGain)
        bike = singleCylinder(ctx, noise(), exhaust)
      }
      if (bike) selectMotor(!!ride)
      if (ride) bike(freq, ride)
      else engine.frequency.setTargetAtTime(freq, t, 0.05)
      engineGain.gain.setTargetAtTime(vol, t, 0.08)
    },
    // Lautstärke 0…1 (geht auch vor dem Freischalten)
    setVolume(v) { volume = Math.max(0, Math.min(1, +v || 0)); if (master) master.gain.value = 0.7 * volume },
    // Kanäle 0…1: sfx = Effekte (Schüsse, Explosionen, Jubel), engine = Motor, music = Musik (src/kit/musik.js)
    setMix(o = {}) {
      for (const k of ['sfx', 'engine', 'music']) if (o[k] != null) mix[k] = Math.max(0, Math.min(1, +o[k] || 0))
      if (sfxBus) sfxBus.gain.value = mix.sfx
      if (engineBus) engineBus.gain.value = mix.engine
      if (musicBus) musicBus.gain.value = mix.music
    },
    get mix() { return { ...mix } },
    get volume() { return volume },
    setMuted(m) { muted = m; if (engineGain && ctx) engineGain.gain.value = 0 },
    get running() { return ok() },
    // Für Module mit eigenen Klängen (Musik): AudioContext und Bus 'sfx' | 'engine' | 'music'; vor dem Freischalten null
    ctx: () => ctx,
    bus: name => (name === 'sfx' ? sfxBus : name === 'engine' ? engineBus : name === 'music' ? musicBus : null),
  }
}
