// Side elevation of the actual edit, sampled at half-metre intervals.
// The dotted line is the last measured flight near this cut, never a prediction.
export function profileView(stage, T) {
  const chart = document.createElement('canvas')
  chart.width = 660
  chart.height = 238
  chart.className = 'mx-survey'
  chart.style.cssText =
    'position:absolute;top:15px;right:16px;width:min(330px,41%);border-radius:8px;pointer-events:none;z-index:2;background:#10171bea;box-shadow:0 6px 24px #0004'
  chart.setAttribute('aria-label', 'Geländeprofil und letzte Flugbahn')
  stage.append(chart)
  const c = chart.getContext('2d')
  c.scale(2, 2)
  let elapsed = 1,
    path = []
  function draw(dt, p, name) {
    chart.hidden = !p || stage.clientHeight < 435
    if (chart.hidden) return
    elapsed += dt
    if (elapsed < 0.125) return
    elapsed = 0
    const u = Math.sin(p.yaw),
      v = Math.cos(p.yaw)
    const profile = []
    for (let d = -14; d <= 46; d += 0.5) profile.push(T.height(p.x + u * d, p.z + v * d))
    const arc = path
      .map((q) => [(q.x - p.x) * u + (q.z - p.z) * v, q.y, (q.x - p.x) * v - (q.z - p.z) * u])
      .filter(([d, , l]) => d >= -14 && d <= 46 && Math.abs(l) < 6)
    const low = Math.min(...profile) - 0.5
    const scale = 68 / Math.max(9, Math.max(...profile, ...arc.map((q) => q[1])) - low)
    const X = (d) => 14 + (d + 14) * 5,
      Y = (h) => 97 - (h - low) * scale
    c.clearRect(0, 0, 330, 119)
    c.font = 'bold 11px system-ui'
    c.fillStyle = '#ffbf27'
    c.fillText(name.toUpperCase(), 14, 18, 142)
    c.textAlign = 'right'
    c.fillStyle = '#fff'
    c.fillText(arc.length > 2 ? '··· Letzter Flug' : 'Profil in Fahrtrichtung', 314, 18)
    c.textAlign = 'center'
    for (let d = -10; d <= 40; d += 10) {
      c.fillStyle = d ? '#ffffff24' : '#ffc421'
      c.fillRect(X(d), 25, 1, 73)
      c.fillStyle = d ? '#aab8bc' : '#ffc421'
      c.fillText(d + ' m', X(d), 111)
    }
    c.textAlign = 'left'
    c.beginPath()
    profile.forEach((h, i) => c.lineTo(X(i / 2 - 14), Y(h)))
    c.strokeStyle = '#ffbe30'
    c.lineWidth = 1.6
    c.stroke()
    c.lineTo(314, 98)
    c.lineTo(14, 98)
    c.closePath()
    c.fillStyle = '#bc7b264d'
    c.fill()
    c.beginPath()
    for (const [d, h] of arc) c.lineTo(X(d), Y(h))
    c.setLineDash([3, 3])
    c.strokeStyle = '#edf9fa'
    c.stroke()
    c.setLineDash([])
  }
  return {
    draw,
    record(points) {
      path = points
      elapsed = 1
    },
    dispose() {
      chart.remove()
    },
  }
}
