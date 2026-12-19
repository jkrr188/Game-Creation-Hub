// Kurzer Test mit denselben Festzeitschritten und Eingaben wie im Spiel.
export function checkStart(api, runtime, spec) {
  const pos = () => [...api.state().player.p]
  const results = []
  const check = (ok, text) => results.push({ ok, text })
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
  const driving = ['car', 'moto'].includes(runtime)
  const end = step(driving ? { throttle: 1 } : { moveY: 1 }, driving ? 90 : 12)
  const distance = Math.hypot(end[0] - start[0], end[2] - start[2])
  check(distance > (driving ? 1 : 0.1), 'Vorwärtsbewegung ' + distance.toFixed(2) + ' m')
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
  return results
}
