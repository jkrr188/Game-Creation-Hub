// Kurzer Test mit denselben Festzeitschritten und Eingaben wie im Spiel.
export function checkStart(api, runtime, spec) {
  const pos = () => {
    const state = api.state()
    // The MTB mesh only moves during render(), not during headless physics steps.
    return state.ride ? [state.ride.lane, state.ride.y, state.ride.s] : [...state.player.p]
  }
  const results = []
  const check = (ok, text, required = true) => results.push({ ok: !!ok, text, required })
  function step(input, n) {
    for (let i = 0; i < n; i++) {
      api.setInput({ throttle: 0, steer: 0, ...input })
      api.step(1 / 60)
    }
    const p = pos()
    if (!p.every(Number.isFinite)) throw Error('Ungültige Position nach der Simulation.')
    return p
  }
  api.moto?.skipStart()
  const start = step({}, 12)
  const driving = ['car', 'moto', 'trail'].includes(runtime)
  const end = step(driving ? { throttle: 1 } : { moveY: 1 }, driving ? 90 : 12)
  const distance = Math.hypot(end[0] - start[0], end[2] - start[2])
  check(distance > (driving ? 1 : 0.1), 'Vorwärtsbewegung ' + distance.toFixed(2) + ' m')
  if (runtime === 'trail') {
    const rally = spec.route.bike === false
    const read = () => {
      const state = api.state()
      return rally ? state.rally : state.ride
    }
    const speed = read()?.v
    check(speed > 2, 'Antrieb beschleunigt')
    const before = rally ? read()?.h : read()?.lane
    step({ throttle: 0.4, steer: 0.8 }, 15)
    check(Math.abs((rally ? read()?.h : read()?.lane) - before) > 0.01, 'Lenkung reagiert')
    if (!rally) {
      step({ fire: true }, 5)
      check(read()?.air, 'Bunnyhop hebt ab')
      step({}, 75)
      check(!read()?.air, 'Landung stabil')
    }
    const fast = read()?.v
    step({ throttle: -1 }, 10)
    check(read()?.v < fast, 'Bremswirkung')
    step({ flip: true }, 1)
    check(Math.abs(read()?.lane) < 0.2 && read()?.v < 1, 'Rücksetzen auf die Spur')
  }
  if (!driving) {
    const jump = step({ jump: true }, 12)
    check(jump[1] > end[1] + 0.1, 'Sprunghöhe nach 0,2 s · ' + (jump[1] - end[1]).toFixed(2) + ' m')
  }
  check(end[1] > start[1] - 5, 'Kein tiefer Fall beim Start')
  if (runtime === 'foot' && spec.mission?.haeuser) {
    const count = api.g.houses.length
    check(count >= spec.mission.haeuser, count + ' begehbare Häuser für ' + spec.mission.haeuser + ' Ziele')
  }
  if (runtime === 'huepf') {
    check(api.g.starsTotal > 0, api.g.starsTotal + ' Sterne geladen')
    check(spec.level?.ziel?.length === 3 && spec.level.ziel.every(Number.isFinite), 'Portalposition definiert')
  }
  if (runtime === 'moto') check(api.g.race.phase !== 'start', 'Startgatter freigegeben')
  check(!api.g.over, 'Spiel bleibt nach Eingabe aktiv')
  check((spec.keys?.length || 0) >= 3, 'Steuerung erklärt', false)
  check((spec.pitch?.length || 0) >= 26, 'Spielziel beschrieben', false)
  return results
}
