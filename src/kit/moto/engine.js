// Single-cylinder firing pulse, intake resonance and tyre noise. All nodes are
// reused. Routing through the existing motor gain keeps mixer and mute intact.
export function singleCylinder(ctx, noise, output) {
  const exhaust = ctx.createOscillator(),
    intake = ctx.createOscillator()
  const pipe = ctx.createBiquadFilter(),
    throat = ctx.createBiquadFilter()
  const throttle = ctx.createGain(),
    contact = ctx.createGain(),
    grit = ctx.createBiquadFilter()
  const tyre = ctx.createBufferSource()
  const sine = new Float32Array(25),
    cosine = new Float32Array(25)
  for (let n = 1; n < sine.length; n++) {
    const strength = Math.exp(-n * 0.123) * (1 + 0.3 * Math.cos(n * 1.6))
    sine[n] = strength * Math.sin(0.28 * n)
    cosine[n] = strength * Math.cos(0.28 * n)
  }
  exhaust.setPeriodicWave(ctx.createPeriodicWave(cosine, sine))
  pipe.type = 'lowpass'
  pipe.Q.value = 1.6
  exhaust.connect(pipe).connect(output)
  intake.type = 'triangle'
  throat.type = 'bandpass'
  throat.Q.value = 1.1
  intake.connect(throat).connect(throttle).connect(output)
  tyre.buffer = noise
  tyre.loop = true
  grit.type = 'bandpass'
  grit.Q.value = 0.74
  tyre.connect(grit).connect(contact).connect(output)
  contact.gain.value = throttle.gain.value = 0
  exhaust.start()
  intake.start()
  tyre.start()
  return (freq, { bigBore, gas, speed, rolling, wet, slip, shift }) => {
    const t = ctx.currentTime
    function set(param, value, lag = 0.043) {
      param.setTargetAtTime(value, t, lag)
    }
    const hz = freq * 0.64 * (shift ? 0.91 : 1)
    set(exhaust.frequency, hz)
    set(pipe.frequency, (bigBore ? 300 : 435) + gas * 540)
    set(intake.frequency, hz * 2.013)
    set(throat.frequency, 175 + freq * 1.84)
    set(throttle.gain, shift ? 0.05 : 0.26 + gas * 0.68, 0.026)
    set(tyre.playbackRate, 0.6 + speed * 0.029)
    set(grit.frequency, (wet > 0.4 ? 720 : 1150) + speed * 31)
    set(contact.gain, rolling ? Math.min(1, speed * 0.05) * (0.21 + wet * 0.28 + slip * 0.4) : 0, 0.025)
  }
}
