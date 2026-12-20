// A project can curate a subset of the shared styles. Unknown IDs never hide a hub style.
export function gameLooks(game, styles) {
  const featured = Object.keys(game.artStyles || {}).filter((id) => Object.hasOwn(styles, id))
  const rest = Object.keys(styles).filter((id) => !featured.includes(id))
  const groups = {}
  if (featured.length) {
    groups[featured[0]] = 'Für ' + game.title + ' gestaltet'
    if (rest.length) groups[rest[0]] = 'Weitere Hub-Stile'
  } else Object.assign(groups, { realistic: 'Basis Realistisch', toon: 'Basis Toon', lowpoly: 'Basis Low-Poly' })
  const options = [...featured, ...rest].map((id) => {
    const look = featured.includes(id) && game.artStyles[id]
    const base = styles[id]
    return look ? [id, look.name, look.description + ' · Basis ' + base.name] : [id, base.name, base.hint]
  })
  return { featured, groups, options }
}

export function mountLooks(card, game, styles, featured, current, change) {
  if (!featured.length) return
  const bar = document.createElement('div')
  bar.className = 'mx-look'
  bar.innerHTML =
    '<button type="button" aria-label="Voriger MX-Stil">‹</button><div><small></small><strong></strong><span></span></div><button type="button" aria-label="Nächster MX-Stil">›</button>'
  const center = bar.children[1]
  center.setAttribute('aria-live', 'polite')
  card.querySelector('#ovPitch').after(bar)
  function show(id) {
    const index = featured.indexOf(id)
    const look = index < 0 ? null : game.artStyles[id]
    center.children[0].textContent = look
      ? 'FÜR MX GESTALTET   /   0' + (index + 1) + '   —   0' + featured.length
      : 'HUB-STIL'
    center.children[1].textContent = look?.name || styles[id]?.name || id
    center.children[2].textContent = look?.description || 'Mit den Pfeilen zu den MX-Stilen'
    card.style.setProperty('--mx-accent', look?.accent || '#ffbe28')
  }
  function cycle(step) {
    const i = featured.indexOf(current())
    change(featured[((i < 0 && step < 0 ? 0 : i) + step + featured.length) % featured.length])
  }
  bar.firstChild.onclick = () => cycle(-1)
  bar.lastChild.onclick = () => cycle(1)
  show(current())
  return { show, cycle }
}
