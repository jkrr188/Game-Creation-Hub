// Reine Daten: Vorschau und Projektgenerator verwenden denselben Bauplan.
export const worlds = {
  downhill:[['Tannenweg',/wald/i],['Grat',/grat|schwer/i],['Flowline',/flow|jump/i]],
  rallye:[['Kozji Pass · Schotter',/schotter|gravel/i],['Kehrenwand · Asphalt',/eng|kurve|asphalt/i],['Bijeli Vrh · Schnee',/schnee|snow|winter/i]],
  strassenrausch:[['Altstadt',/altstadt/i],['Boulevard',/boulevard/i],['Hochviertel',/hoch/i]],
  nachtflut: [['Brandung', /brandung/i], ['Sturmflut', /schnell|sturm/i], ['Ebbe', /leicht|ebbe/i]],
  'schrott-derby': [['Slalom', /slalom|drift/i], ['Sprungring', /stunt|rampe|sprung/i], ['Pulverfass', /explos|fass|chaos/i]],
  'dreckflug-mx': [['Einsteigerrunde', /einfach|training/i], ['Rhythmus', /wellen|rhythm/i], ['Flugschule', /flug|sprung|stunt/i]],
  haeuserkampf: [['Altstadt', /altstadt|gassen/i], ['Boulevard', /boulevard|breite straßen/i], ['Hochviertel', /hoch|dach/i]],
  sternensprung: [['Himmelsleiter', /treppe|leiter/i], ['Wolkenbruch', /wolke|wackel/i], ['Sternenpfad', /stern|scheibe/i]],
}

export function makeWorld(id, config) {
  const { variant, seed, compact } = config || {}
  if (!Object.hasOwn(worlds, id) || !Number.isInteger(variant) || variant < 0 || variant > 2 ||
      !Number.isInteger(seed) || seed < 1 || seed > 50 || typeof compact !== 'boolean') throw Error('Ungültiger Weltplan.')
  let state = Math.imul(seed, 0x9e3779b1)
  const rand = () => ((state = Math.imul(1664525, state) + 1013904223 >>> 0) / 4294967296)
  const name = worlds[id][variant][0]
  const changes = { 'world.seed': seed }
  const points = []
  let info
  if(id==='downhill'||id==='rallye'){
 const length=(compact?600:1200)*(id==='rallye'?2:1)
 changes['route.length']=length
 changes['route.variant']=variant
 for(let j=0;j<=32;j++)points.push([Math.sin(j*.5+seed)*2,j,'track'])
 info=length+' m · '+name
 }else if (id === 'nachtflut') {
    const radius = compact ? 16 : 22
    changes['rules.radius'] = radius
    changes['rules.interval'] = [30, 20, 45][variant]
    changes['enemies.speed'] = [2.4, 3.2, 1.9][variant]
    changes['rules.trees'] = compact ? 20 : 36
    points.push([0, 0, 'insel'], [0, 29, 'exit'])
    for (let i = 0; i < 3; i++) {
      const a = i * 2 * Math.PI / 3 + (seed % 7 - 3) * 0.065
      points.push([Math.sin(a) * radius, -Math.cos(a) * radius, 'battery'])
    }
    info = '3 Batterien · ' + radius + ' m bis zum Mast · alle ' + changes['rules.interval'] + ' s eine Welle'
  } else if (id === 'schrott-derby') {
    const props = []
    const size = compact ? 104 : 136
    const n = compact ? 6 : 8
    for (let i = 0; i < n; i++) {
      const z = (i - (n - 1) / 2) * 13
      for (const sign of [-1, 1]) {
        const ramp = variant === 1 && i % 2 === 0
        const x = sign * (variant === 0 ? (i % 2 === (sign > 0 ? 1 : 0) ? 10 : 30) : 18 + Math.floor(rand() * 8))
        const place = (id, x, z, yaw = 0) => {
          props.push({ id, pos: [x, z], yaw })
          points.push([x, z, id.split('/')[1]])
        }
        place(ramp ? 'prop/ramp' : rand() < 0.5 ? 'nature/rock' : 'prop/crate', x, z, ramp && sign < 0 ? 180 : 0)
        if (!ramp) place(variant === 2 || rand() < 0.35 ? 'prop/barrel-explosive' : 'prop/crate', x + sign * 6, z)
        if (variant === 2) place('prop/barrel-explosive', sign * (size / 2 - 9), z + 3)
      }
    }
    changes['world.props'] = props
    changes['world.size'] = size
    info = size + ' m · ' + props.length + ' Objekte · freie Startgasse'
  } else if (id === 'sternensprung') {
    const teile = []
    const count = compact ? 12 : 20
    let x = 0, y = 0
    for (let i = 0; i <= count; i++) {
      const z = -i * 6
      if (i) {
        x = Math.max(-6, Math.min(6, x + (rand() > 0.5 ? 2 : -2)))
        y += variant === 0 || i % 2 ? 0.5 : 0
      }
      const pos = [x, y, z]
      const island = i % 4 === 0
      const typ = island ? 'insel' : variant === 1 && i % 2 ? 'wackel' : variant === 2 ? 'scheibe' : 'block'
      const shape = island ? { r: 3.5, baeume: 0 } : typ === 'scheibe' ? { r: 2.4 } : { size: [4.6, 0.8, 4.6] }
      teile.push({ typ, pos, ...shape })
      points.push([x, z, typ])
      if (i > 0 && i < count) {
        if (island) teile.push({ typ: 'checkpoint', pos: [...pos] })
        const star = i % 2 === 1
        teile.push({ typ: star ? 'stern' : 'muenze', pos: [x, y + 1.15, z] })
      }
    }
    changes.level = { start: [0, 0, 0], yaw: 0, ziel: [x, y, -count * 6], teile }
    info = count / 2 + ' Sterne · ' + (count / 4 - 1) + ' Checkpoints · ' + count * 6 + ' m'
    changes.pitch = name + ' · Sammle ' + count / 2 + ' Sterne und erreiche das Portal.'
  } else if (id === 'haeuserkampf'||id==='strassenrausch') {
    const nx = compact ? 2 : 3, nz = variant === 1 ? 4 : 3
    const width = [7, 16, 10][variant]
    const district = {
      seed, bloecke: [nx, nz], strasse: width, block: [[38, 34], [46, 36], [44, 42]][variant],
      begehbar: 0.55, maxBegehbar: compact ? 5 : 8, etagenHaus: compact ? 1 : variant === 2 ? 3 : 2,
      autos: variant === 1 ? 0.8 : 0.35, baeume: variant === 0 ? 0.2 : 0.5,
    }
    changes['world.viertel'] = district
    for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) points.push([i * 2, j, 'block'])
    info = nx + ' × ' + nz + ' Blöcke · ' + width + ' m Straße · bis zu ' + district.maxBegehbar + ' offene Häuser'
  } else {
    const segments = []
    const direction = rand() > 0.5 ? 'L' : 'R'
    const radius = 36 + Math.floor(rand() * 15)
    for (let i = 0; i < 4; i++) {
      const obstacles = i ? [] : [{ type: 'start', at: 8 }]
      const run = i ? 25 : 60
      if (variant === 2 || i % 2 === 0) obstacles.push({ type: 'double', run, up: 15, h: variant === 0 ? 2.2 : 3 + rand(), fill: true, ring: i % 2 === 0 })
      else obstacles.push({ type: 'rollers', run, len: 7, h: 0.75, n: 4 + Math.floor(rand() * 3) })
      if (!compact && variant !== 0) obstacles.push({ type: 'whoops', run: 22, n: variant === 1 ? 9 : 5, len: 3.5, h: 0.6 })
      segments.push(['S', compact ? 100 : 165, obstacles], [direction, 90, radius])
      points.push([[0, 0, 2, 2][i], [0, 1, 1, 0][i], 'turn'])
    }
    changes['track.segments'] = segments
    changes['track.width'] = variant === 0 ? 8 : 6
    info = '4 Kurven · Radius ' + radius + ' m · ' + (direction === 'L' ? 'links' : 'rechts')
  }
  return { name, changes, points, info }
}
