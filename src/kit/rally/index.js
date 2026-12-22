import { skidMarks } from './tracks.js'
import * as T from 'three/webgpu'
import { applyStyle } from '../styles.js'
import { loadSky } from '../assets.js'
import { buildStage, clamp, mix } from './stage.js'
import { spawn, recover, stepCar } from './dynamics.js'
import { cabin, EYE } from './interior.js'
import { rallyCar } from './car.js'
import { landscape } from './scenery.js'
import { clock, rallyBestzeit, rallyEnde } from './ende.js'
import { rekordeFuer } from '../rekorde.js'
import { fehlerListe } from '../ergebnis.js'

function instruments(stage) {
  const hud = document.getElementById('hud'),
    el = document.createElement('div')
  hud.classList.add('rallyHud')
  el.innerHTML = `<style>
 #stage:has(.rallyHud) #startOv{background:linear-gradient(90deg,#061222cb,transparent);backdrop-filter:none;justify-items:start;padding-left:4%;overflow:auto}
 #stage:has(.rallyHud) #startOv .card{background:#0d1624ed;border:1px solid #ffffff37;border-top:4px solid #fc3;border-radius:6px;color:white;width:min(380px,100%);text-align:left;padding:24px}
 #stage:has(.rallyHud) #startOv h1{font-size:clamp(34px,7cqw,64px);font-style:italic;letter-spacing:-.06em;text-transform:uppercase}
 #stage:has(.rallyHud) #startOv h1:before{content:'WP   /   ZEITFAHREN';display:block;font:800 12px system-ui;letter-spacing:.18em;color:#fc3;margin-bottom:12px}
 #stage:has(.rallyHud) #startOv p{color:#d7e1ef;line-height:1.55}
 #stage:has(.rallyHud) #startOv :is(select,.play){width:100%;border-radius:4px!important}
 #stage:has(.rallyHud) #startOv .play{background:#fc3;color:#0d1624;box-shadow:none}
 #stage:has(.rallyHud) #startOv .keys{color:#dce7f1;grid-template-columns:1fr}
 #stage:has(.rallyHud) #startOv kbd{background:#233246;color:white}
 #stage:has(#startOv:not(.hidden)) .rallyHud{visibility:hidden}
 @container(max-height:500px){#stage:has(.rallyHud) #startOv .keys{display:none}}
 .rallyHud>:is(.hud-l,.hud-r,.speed){display:none}
 .ss{position:absolute;background:linear-gradient(108deg,#0d1624f5,#0b141fec);padding:10px 16px;border-left:4px solid #ffcc38;border-radius:3px;color:#fff;line-height:1.15;font:700 clamp(12px,1.9cqw,17px) system-ui;font-variant-numeric:tabular-nums;text-shadow:none}
 .ss small{display:block;color:#ffda5c;font-size:.73em;letter-spacing:.1em;text-transform:uppercase}
 .ss b{font-size:1.36em;font-weight:850}
 .ss i{height:4px;display:block;background:#ffca32;transform-origin:left}
 .ssTime{left:2%;top:3%}.ssNav{right:2%;top:3%;text-align:right}.ssRPM{right:2%;bottom:4%;min-width:145px}.ssStatus{left:2%;bottom:4%}
 .ssRPM b{font-size:2em;font-style:italic}.ssRPM strong{background:#ffcb33;padding:1px 9px;color:#12213a;font-size:1.6em}
 .ssRPM i{margin-top:7px}.ssTime i{margin-top:4px}
 @container(max-width:500px){.ss{padding:7px 9px}.ssRPM{min-width:110px}.ssStatus{bottom:24%}.ssRPM{bottom:24%}}
 </style>
 <div class="ss ssTime"><small></small><b></b><i></i></div>
 <div class="ss ssNav"><small></small><b></b><div></div></div>
 <div class="ss ssRPM"><strong></strong>　<b></b> km/h<i></i></div>
 <svg class="ssRoute" viewBox="-110 -140 220 170" style="position:absolute;left:1%;bottom:16%;width:clamp(110px,22%,215px);filter:drop-shadow(0 1px 3px #111)" aria-hidden="true"><path fill="none" stroke="#fff" stroke-width="5" stroke-linecap="round"/><polygon points="0,-9 8,9 0,6 -8,9" fill="#ffcc38" stroke="#12151c" stroke-width="2"/></svg>
 <div class="ss ssStatus"><small></small><span></span></div>`
  hud.append(el)
  const q = (s) => el.querySelector(s)
  q('.ssTime small').textContent = stage.name
  const route = q('.ssRoute path')
  let lastS = -10
  const time = q('.ssTime b'),
    bar = q('.ssTime i'),
    speed = q('.ssRPM b'),
    gear = q('.ssRPM strong'),
    tach = q('.ssRPM i')
  const sign = q('.ssNav b'),
    range = q('.ssNav small'),
    hint = q('.ssNav div'),
    status = q('.ssStatus span'),
    sector = q('.ssStatus small')
  return {
    dispose() {
      el.remove()
      hud.classList.remove('rallyHud')
    },
    update(p, n) {
      if (Math.abs(lastS - p.s) > 1) {
        lastS = p.s
        const cos = Math.cos(p.h),
          sin = Math.sin(p.h)
        let d = ''
        for (let s = p.s; s < Math.min(stage.length, p.s + 230); s += 5) {
          const a = stage.at(s),
            dx = a.x - p.x,
            dz = a.z - p.z
          d +=
            (d ? 'L' : 'M') +
            ((dz * sin - dx * cos) * 0.59).toFixed(1) +
            ' ' +
            ((-dx * sin - dz * cos) * 0.59).toFixed(1)
        }
        route.setAttribute('d', d)
      }
      const km = Math.round(Math.abs(p.v) * 3.6),
        distance = n ? Math.max(0, n.s - p.s) : stage.length - p.s
      time.textContent = clock(p.time + p.penalty)
      bar.style.transform = 'scaleX(' + p.s / stage.length + ')'
      speed.textContent = km
      gear.textContent = p.v < -0.2 ? 'R' : p.gear
      tach.style.transform = 'scaleX(' + p.rpm / 7750 + ')'
      tach.style.background = p.rpm > 6550 ? '#ff5337' : '#ffc734'
      sector.textContent = 'S' + Math.min(3, p.splits.length + 1) + ' / 3  ·  ' + stage.surface
      status.textContent = p.cool
        ? 'Kontakt!'
        : p.damage > 0
          ? 'Schaden ' + Math.round(p.damage) + ' % · +' + p.penalty + ' s'
          : Math.ceil(stage.length - p.s) + ' m bis Ziel'
      const slow =
        n && km > n.speed + 6 && (p.v * p.v - (n.speed / 3.6) ** 2) / (stage.grip * 14) + p.v * 0.48 > distance
      range.textContent = distance < 1 ? 'Jetzt' : 'In ' + Math.ceil(distance / 5) * 5 + ' m'
      sign.textContent = n ? (n.dir > 0 ? 'Links ' : 'Rechts ') + n.number : 'Ziel'
      hint.textContent = n ? (slow ? 'Bremsen · ' : 'ca. ') + n.speed + ' km/h' : 'Zeit halten'
      hint.style.color = slow ? '#ff765d' : 'white'
    },
  }
}
export function runRally({ spec, scene, renderer, camera, hud, audio }) {
  const r = { ...spec.route },
    stage = buildStage(r, spec.world.seed),
    p = spawn(stage),
    car = rallyCar(),
    dash = cabin(),
    eye = new T.Object3D(),
    head = { x: 0, z: 0, look: 0 }
  dash.body.add(eye)
  const prints = skidMarks(stage)
  const group = new T.Group(),
    ctx = { scene, renderer, lights: [], light: { azimuth: 132, elevation: 26 } }
  const g = { paused: false, over: false, score: 0, ergebnis: null, fx: { timeScale: () => 1 } }
  const fehler = fehlerListe({ zeit: () => p.time })
  let input = {},
    cam = spec.camera[0],
    style = spec.style,
    quality = spec.quality,
    road,
    display,
    called = -1,
    reset = false,
    viewYaw = 0,
    alt = false,
    speech
  const record =
    'pass17:v3:' + // v3: neues Fahrverhalten, alte Zeiten nicht vergleichbar
    spec.slug +
    ':' +
    JSON.stringify([spec.world.seed, r.variant, r.length, r.width, r.grip, r.max, r.assist, r.steer ?? 1])
  // Bestzeit + Zwischenzeiten im Kit-Spielstand (src/kit/rally/ende.js), der alte Schlüssel `record` wird übernommen
  const bestzeit = rallyBestzeit(rekordeFuer(hud, spec.slug), record)
  let best = bestzeit.best(),
    eligible = true,
    skidTime = 0
  function refresh() {
    applyStyle(ctx, style, quality)
    // Retro: Nebel wie auf der alten Konsole, aber weit genug, um bei Tempo die nächste Kurve zu sehen
    if (style === 'retro' && scene.fog && !scene.fog.isFogExp2) {
      scene.fog.near *= 2.4
      scene.fog.far *= 2.6
    }
    dash.shadows(renderer.shadowMap.enabled)
  }
  function nextNote() {
    return stage.notes.find((n) => n.end - 10 > p.s)
  }
  function speak(n) {
    if (!n || called === n.s || n.s - p.s > Math.max(72, p.v * 4.2)) return
    called = n.s
    if (
      !audio.running ||
      !audio.volume ||
      !audio.mix.sfx ||
      !r.voice ||
      !window.speechSynthesis ||
      !window.SpeechSynthesisUtterance
    )
      return
    try {
      const voice = speechSynthesis.getVoices().find((v) => v.localService && v.lang.startsWith('de'))
      if (!voice) return
      speech = new SpeechSynthesisUtterance((n.dir > 0 ? 'Links ' : 'Rechts ') + n.number + ', ' + n.speed)
      speech.voice = voice
      speech.rate = 1.18
      speech.volume = audio.volume * audio.mix.sfx
      speechSynthesis.speak(speech)
    } catch {}
  }
  const plume = document.createElement('canvas')
  plume.width = plume.height = 96
  const ink = plume.getContext('2d'),
    fade = ink.createRadialGradient(48, 48, 0, 48, 48, 48)
  fade.addColorStop(0, '#ffffffff')
  fade.addColorStop(0.58, '#ffffff60')
  fade.addColorStop(1, '#ffffff00')
  ink.fillStyle = fade
  ink.fillRect(0, 0, 96, 96)
  const dust = new T.InstancedMesh(
    new T.PlaneGeometry(2.6, 2.6),
    new T.MeshBasicMaterial({
      map: new T.CanvasTexture(plume),
      color: r.variant === 2 ? 0xe5f1ff : 0xb8a084,
      transparent: true,
      opacity: 0.22,
      depthWrite: false,
    }),
    40,
  )
  const dummy = new T.Object3D(),
    particles = []
  dust.frustumCulled = false
  dust.count = 0
  // Ein Fehler im Schritt landet in errors() – die Fahrt läuft im nächsten Schritt weiter
  function step(dt) {
    if (g.paused || g.over) return
    fehler.fang('step', () => schritt(dt))
  }
  function schritt(dt) {
    if (reset) {
      particles.length = 0
      recover(p, stage)
      reset = false
      viewYaw = p.h
      hud.toast('Zurück auf der Strecke · +3 s', 1050)
    }
    const hits = p.hits
    stepCar(p, input, r, stage, dt)
    if (!p.started) return
    if (quality !== 'low') prints.update(p, input)
    skidTime -= dt
    if (skidTime <= 0 && p.v > 7 && (p.slip > 0.12 || input.brake || input.fire)) {
      audio.play(r.variant === 1 ? 'rallyScrub' : 'rallyGravel')
      skidTime = 0.095
    }
    if (p.hits > hits) {
      audio.play('crash')
      hud.toast('Kontakt · ' + Math.round(p.damage) + ' % Schaden', 720)
    }
    const note = nextNote()
    speak(note)
    if (p.splits.length < 2 && p.s >= (stage.length * (p.splits.length + 1)) / 3) {
      const time = p.time + p.penalty,
        prev = best?.splits[p.splits.length]
      p.splits.push(time)
      hud.toast(
        'Sektor ' +
          p.splits.length +
          ' · ' +
          clock(time) +
          (prev ? '  ' + (time >= prev ? '+' : '') + (time - prev).toFixed(2) + ' s' : ''),
        1850,
      )
    }
    for (const v of particles) v.age += dt
    while (particles[0]?.age > 0.75) particles.shift()
    if (
      quality !== 'low' &&
      Math.abs(p.v) > 6 &&
      (r.variant !== 1 || p.slip > 0.18 || Math.abs(p.lane) > stage.width) &&
      particles.length < 40
    ) {
      const dx = (Math.random() < 0.5 ? -1 : 1) * 0.92
      particles.push({
        x: p.x - 1.6 * Math.sin(p.h) + dx * Math.cos(p.h),
        y: p.y + 0.22,
        z: p.z - 1.6 * Math.cos(p.h) - dx * Math.sin(p.h),
        age: 0,
      })
    }
    if (p.s >= stage.length) {
      g.over = true
      const time = p.time + p.penalty
      let rekord = false
      if (eligible) {
        const r = bestzeit.melde(time, p.splits)
        if (r.neu) best = { time, splits: [...p.splits] }
        rekord = r.neu && r.alt !== null // Rekord = eine frühere Zeit unterboten, nicht die erste Fahrt
      }
      const e = rallyEnde({ time, hits: p.hits, penalty: p.penalty, name: stage.name, best: best?.time ?? null, eligible })
      g.ergebnis = e.ergebnis
      g.ergebnis.rekord = rekord
      hud.gameOver(0, 0, { title: e.title, text: e.text, ergebnis: e.ergebnis })
    }
  }
  function render(dt = 0.016) {
    const a = stage.at(p.s, p.lane)
    car.root.position.set(p.x, p.y, p.z)
    car.root.rotation.set(-a.slope, p.h, a.bank, 'YXZ')
    car.update(p, input)
    road(p.s, quality)
    prints.marks.visible = quality !== 'low'
    dust.count = quality === 'low' ? 0 : particles.length
    for (let j = 0; j < dust.count; j++) {
      const v = particles[j],
        u = v.age / 0.75
      dummy.quaternion.copy(camera.quaternion)
      dummy.position.set(v.x, v.y + u * 0.58, v.z)
      dummy.scale.setScalar(0.12 + Math.sin(u * Math.PI) * 0.65)
      dummy.updateMatrix()
      dust.setMatrixAt(j, dummy.matrix)
    }
    dust.instanceMatrix.needsUpdate = true
    const target = p.h + Math.atan2(p.side, Math.max(5, p.v)) * 0.44
    viewYaw += Math.atan2(Math.sin(target - viewYaw), Math.cos(target - viewYaw)) * (1 - Math.exp(-dt * 9))
    const cockpit = cam === 'Cockpit',
      hood = cam === 'Haube',
      far = cam === 'Weit'
    car.ghost(cockpit)
    dash.root.visible = cockpit
    if (cockpit || hood) {
      // Kopf sitzt im Auto und macht die Bewegung der Karosserie mit. Fliehkraft und Bremsen nehmen ihn ein paar
      // Zentimeter mit, der Blick geht leicht in die Kurve, das Wanken wird zur Hälfte ausgeglichen (ruhiger Horizont).
      const k = r.head ?? 1,
        f = 1 - Math.exp(-dt * 7),
        v = Math.abs(p.v)
      head.x += (clamp(-p.ay * 0.0045, -0.05, 0.05) * k - head.x) * f
      head.z += (clamp(-p.ax * 0.004, -0.045, 0.045) * k - head.z) * f
      const buzz = Math.min(1, v / 25) * (r.variant === 1 ? 0.35 : 1) * k
      const shake = (Math.sin(p.travel * 3.1) * 0.004 + Math.sin(p.travel * 7.7 + 1) * 0.0022) * buzz
      head.look += (clamp(p.yaw * 0.14 + p.steer * 0.55, -0.22, 0.22) * k - head.look) * (1 - Math.exp(-dt * 3))
      dash.root.position.copy(car.root.position)
      dash.root.quaternion.copy(car.root.quaternion)
      if (cockpit) {
        dash.update(p)
        eye.position.set(EYE[0] + head.x, EYE[1] + shake, EYE[2] + head.z)
      } else {
        dash.body.rotation.set(p.pitch, 0, p.roll)
        eye.position.set(head.x * 0.5, 1.2 + shake, 1.32)
      }
      eye.rotation.set(-0.055, Math.PI + head.look, p.roll * 0.45, 'YXZ')
      dash.root.updateMatrixWorld(true)
      eye.getWorldPosition(camera.position)
      eye.getWorldQuaternion(camera.quaternion)
      camera.fov = (r.fov ?? 62) + Math.min(7, v * 0.14) - (hood ? 4 : 0)
    } else {
      const d = far ? 9.8 : 6.65
      const x = Math.sin(viewYaw),
        z = Math.cos(viewYaw)
      camera.position.set(p.x - d * x, p.y + (far ? 4.7 : 2.52) - a.slope * d, p.z - d * z)
      camera.lookAt(p.x + 9 * x, p.y + 9 * a.slope + 0.71, p.z + 9 * z)
      camera.fov = (far ? 54 : 60) + Math.min(8, Math.abs(p.v) * 0.17)
    }
    camera.updateProjectionMatrix()
    if (!p.started && !document.getElementById('startOv').classList.contains('hidden')) {
      car.ghost(false)
      dash.root.visible = false
      camera.position.set(p.x + 3.45, p.y + 1.94, p.z - 5.48)
      camera.lookAt(p.x + 1.24, p.y + 0.91, p.z + 0.38)
      camera.fov = 55
      camera.updateProjectionMatrix()
    }
    ctx.sun.position.copy(car.root.position).add(ctx.sunOff)
    ctx.sun.target.position.copy(car.root.position)
    display.update(p, nextNote())
    audio.motor(p.rpm / 35, p.started && !g.paused && !g.over ? 0.045 + 0.057 * Math.abs(input.throttle || 0) : 0)
  }
  return {
    g,
    async init(saved) {
      if (saved?.rally && saved.stage === record) {
        Object.assign(p, saved.rally)
        viewYaw = p.h
        eligible = saved.eligible !== false
      }
      scene.add(group)
      group.add(car.root, dash.root, dust, prints.marks)
      const [draw, sky] = await Promise.all([
        landscape(group, stage, r, spec.world.seed),
        loadSky({ hdri: 'lib:' + (r.variant === 1 ? 'abendrot' : 'mittag_wolken'), intensity: 0.84 }, { spec }).catch(
          () => null,
        ),
      ])
      road = draw
      ctx.sky = sky
      display = instruments(stage)
      refresh()
      render()
    },
    setInput(i) {
      if (i.camNext || (i.alt && !alt)) cam = spec.camera[(spec.camera.indexOf(cam) + 1) % spec.camera.length]
      alt = !!i.alt
      reset ||= !!i.flip
      input = i
    },
    step,
    errors: () => fehler.liste,
    // Für den Probespiel-Fahrer (src/kit/fahrer/rally.js): Prüfung (at, length, width, grip, notes) und Fahrwerte, nur lesen
    strecke: { stage, route: r },
    // Für den Startschirm: [{ name, wert }]
    bestwerte: () => [{ name: 'Bestzeit', wert: best ? clock(best.time) : null }],
    bestzeit: () => best?.time ?? null, // Sekunden oder null (Kampagne: src/kit/lauf-kampagne.js)
    render,
    retune(key, v) {
      // Fahrwerte zählen nicht mehr für die Bestzeit, Blick-Regler (Kopf, Sichtfeld) und Stimme schon
      const live = ['route.grip', 'route.max', 'route.assist', 'route.steer', 'route.voice', 'route.head', 'route.fov']
      if (live.includes(key)) {
        r[key.split('.')[1]] = v
        if (!['route.voice', 'route.head', 'route.fov'].includes(key)) eligible = false
      }
    },
    get cameras() {
      return spec.camera
    },
    get camera() {
      return cam
    },
    get style() {
      return style
    },
    get quality() {
      return quality
    },
    setCamera(c) {
      cam = c
    },
    setStyle(v) {
      style = v
      refresh()
    },
    setQuality(v) {
      quality = v
      refresh()
    },
    state: () => ({ eligible, stage: record, rally: { ...p, splits: [...p.splits] }, player: { p: [p.x, p.y, p.z] } }),
    player: () => car.root,
    dispose() {
      display?.dispose()
      audio.motor(0, 0)
      if (speech) window.speechSynthesis?.cancel()
      scene.remove(group, ...ctx.lights)
      const freed = new Set()
      function free(o) {
        if (o && !freed.has(o)) {
          freed.add(o)
          o.dispose?.()
        }
      }
      for (const l of ctx.lights) free(l)
      group.traverse((o) => {
        free(o.geometry)
        free(o.material?.map)
        free(o.material?.normalMap)
        free(o.material?.roughnessMap)
        free(o.material)
        if (o.isInstancedMesh) free(o)
      })
    },
  }
}
