import { worlds, makeWorld } from './worlds.js'

export function mountWorld(root) {
  root.innerHTML = `
    <div class="world-options">
      <label>Weltgenerator<select aria-label="Weltgenerator"></select></label>
      <label>Seed<input type="number" min="1" max="50" value="7" required></label>
      <button type="button" title="Andere Variante auswürfeln" aria-label="Seed würfeln">↻</button>
    </div>
    <div class="world-plan">
      <canvas width="300" height="152" aria-hidden="true"></canvas>
      <div><b></b><p></p><label><input type="checkbox"> Kompakt</label></div>
    </div>`
  const menu = root.querySelector('select'), roll = root.querySelector('button')
  const seed = root.querySelector('[type=number]'), compact = root.querySelector('[type=checkbox]')
  const canvas = root.querySelector('canvas'), plan = root.querySelector('.world-plan')
  let current, auto = 0
  function value() {
    if (!current || menu.value === 'original' || !seed.validity.valid) return null
    return { seed: seed.valueAsNumber, variant: menu.value === 'auto' ? auto : Number(menu.value), compact: compact.checked }
  }
  function draw() {
    const config = value()
    plan.hidden = !config
    if (!config) return
    const { points, name, info } = makeWorld(current, config)
    root.querySelector('b').textContent = name + ' · Schema'
    root.querySelector('p').textContent = info
    const ctx = canvas.getContext('2d')
    ctx.clearRect(0, 0, canvas.width, canvas.height)
    const xs = points.map(p => p[0]), zs = points.map(p => p[1])
    const scale = (x, a) => (x - Math.min(...a)) / (Math.max(...a) - Math.min(...a) || 1)
    const coords = points.map(([x, z, kind]) => current === 'sternensprung'
      ? [20 + 260 * (1 - scale(z, zs)), 76 + x * 8, kind]
      : [38 + 224 * scale(x, xs), 20 + 112 * scale(z, zs), kind])
    ctx.lineWidth = 4; ctx.strokeStyle = '#819baf'
    if (current === 'dreckflug-mx') {
      ctx.beginPath(); ctx.roundRect(38, 20, 224, 112, 28); ctx.stroke()
    } else if (current === 'sternensprung') {
      ctx.beginPath()
      for (const [x, y] of coords) ctx.lineTo(x, y)
      ctx.stroke()
    }
    for (const [x, y, kind] of coords) {
      ctx.fillStyle = ({ 'barrel-explosive': '#ff9070', ramp: '#ffc21a', insel: '#ffc21a', turn: '#ffc21a', wackel: '#ff9070' })[kind] || '#67d5bf'
      if (current === 'haeuserkampf') ctx.fillRect(x - 26, y - 14, 52, 28)
      else { ctx.beginPath(); ctx.arc(x, y, kind === 'insel' ? 8 : 5, 0, 2 * Math.PI); ctx.fill() }
    }
  }
  roll.onclick = () => { seed.value = (Number(seed.value || 0) + Math.floor(Math.random() * 49)) % 50 + 1; draw() }
  function refresh(id, idea) {
    root.hidden = !id
    if (!id) { seed.disabled = true; current = null; return }
    if (current !== id) {
      menu.replaceChildren(new Option('Automatisch', 'auto'), ...worlds[id].map(([label], i) => new Option(label, i)), new Option('Originalvorlage', 'original'))
      current = id
    }
    seed.disabled = roll.disabled = menu.value === 'original'
    auto = Math.max(0, worlds[id].findIndex(([, re]) => re.test(idea)))
    draw()
  }
  return { refresh, value, summary: () => makeWorld(current, value()).name + ' · Seed ' + seed.value }
}
