import { TIERS, TIER_NAMES } from '../kit/tiers.js'

export function summarize(samples, target) {
  const sorted = [...samples].sort((a, b) => a - b)
  const p95 = sorted[Math.ceil(sorted.length * 0.95) - 1]
  const fps = 1000 * samples.length / samples.reduce((a, b) => a + b, 0)
  return { fps, p95, ok: fps >= target * 0.97 && p95 <= 1250 / target }
}

export function mountBenchmark({ current, change, fixed }) {
  const host = document.createElement('section')
  host.className = 'blk bench'
  host.innerHTML = `<h2 class="cap">Leistung vergleichen</h2>
    <div class="row"><select aria-label="Messziel">${[30,60,90,120,144].map(n => '<option value="' + n + '">' + n + ' FPS</option>').join('')}</select>
    <button class="btn sm start">10 s messen</button></div>
    <p class="small" role="status">Für einen fairen Vergleich dieselbe Szene spielen und die Fenstergröße beibehalten.</p>
    <ol></ol><button class="ghost sm trial" hidden></button><button class="ghost sm reset" hidden>Stufe zurücksetzen</button>`
  document.querySelector('#pv-system .pane-scroll').prepend(host)
  const $ = sel => host.querySelector(sel)
  const start = $('.start'), trial = $('.trial'), reset = $('.reset'), target = $('select'), msg = $('p')
  target.value = '60'
  let active = false, original, tested, animation
  function stop(reason) {
    cancelAnimationFrame(animation)
    active = false
    start.textContent = '10 s messen'
    target.disabled = reset.disabled = false
    msg.textContent = reason
  }
  function measure() {
    if (active) return stop('Messung abgebrochen.')
    const tier = current()
    if (!tier) return
    const frames = [], goal = Number(target.value)
    const size = () => [innerWidth, innerHeight, devicePixelRatio].join('/')
    const viewport = size()
    let last, begin, seconds
    active = true
    start.textContent = 'Abbrechen'
    trial.hidden = true
    target.disabled = reset.disabled = true
    msg.textContent = 'Messung läuft …'
    function tick(now) {
      if (current() !== tier || size() !== viewport) return stop('Grafikstufe oder Größe geändert. Bitte neu messen.')
      if (begin === undefined) { begin = now; last = now }
      if (now > last) frames.push(now - last)
      last = now
      const elapsed = now - begin
      if (elapsed < 10000) {
        const left = Math.ceil((10000 - elapsed) / 1000)
        if (seconds !== left) { seconds = left; msg.textContent = 'Noch ' + seconds + ' s · ' + TIER_NAMES[tier] }
        animation = requestAnimationFrame(tick)
        return
      }
      if (frames.length < 5) return stop('Zu wenige Bilder für eine Auswertung.')
      const { fps, p95, ok } = summarize(frames, goal)
      const row = document.createElement('li')
      row.textContent = TIER_NAMES[tier] + ' · ' + Math.round(fps) + ' FPS · p95 ' + p95.toFixed(1).replace('.', ',') + ' ms · Ziel ' + goal
      $('ol').prepend(row)
      if ($('ol').children.length > 4) $('ol').lastChild.remove()
      const lower = TIERS[TIERS.indexOf(tier) - 1]
      stop(ok ? 'Ziel erreicht.' : 'Ziel verfehlt. Prüfe auch das FPS-Limit des Bildschirms.')
      if (!ok && lower && !fixed) {
        trial.hidden = false
        trial.textContent = TIER_NAMES[lower] + ' testen'
        trial.onclick = () => {
          if (current() !== tier) { trial.hidden = true; return }
          original ??= tier
          tested = lower
          change(lower)
          reset.hidden = false
          measure()
        }
      }
    }
    animation = requestAnimationFrame(tick)
  }
  start.onclick = measure
  reset.onclick = () => {
    if (current() === tested) change(original)
    original = tested = undefined
    reset.hidden = trial.hidden = true
    msg.textContent = 'Vergleich beendet.'
  }
  document.addEventListener('visibilitychange', () => { if (active && document.hidden) stop('Fenster verlassen. Bitte neu messen.') })
  return () => active || !!original
}
