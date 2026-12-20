import { mountLooks } from './game-looks.js'
// The keyboard and pad share actual menu buttons, including Enter and focus.
export function rideMenu({
  game,
  styles,
  featured,
  bindLooks,
  changeStyle,
  overlay,
  choices,
  picker,
  note,
  play,
  getApi,
}) {
  const card = overlay.querySelector('.card')
  overlay.classList.add('mx-paddock')
  const css = document.createElement('style')
  css.textContent = `
 .mx-paddock{background:linear-gradient(90deg,rgba(8,13,16,.47),transparent 90%);backdrop-filter:none;justify-items:start;overflow:auto}
 .mx-paddock .card{background:linear-gradient(155deg,#111a20f7,#0b1115ed);color:#fff;border:1px solid #ffffff24;border-left:4px solid #ffc32e;box-shadow:0 12px 50px #0005;text-align:left;padding:22px;width:min(410px,100%);box-sizing:border-box}
 .mx-paddock .card h1{font-size:clamp(26px,5cqw,42px);font-weight:950;letter-spacing:-.05em;font-style:italic}
 .mx-paddock .card p{color:#c3ced4;font-size:13px;margin:6px 0 12px}
 .mx-paddock select{background:#1c2930!important;color:white}
 .mx-paddock .play{min-height:44px;box-shadow:none;background:#293840!important}
 .mx-paddock .play[data-choice=true],.mx-paddock .play:hover{background:#ffc32e!important;color:#141818!important}
 .mx-paddock .keys{display:none}
 .mx-paddock details{font-size:13px;color:#cad3d9;line-height:1.55}
 .mx-paddock summary{cursor:pointer;color:#ffc32e;font-weight:700}
 .mx-paddock .mx-options{display:flex;gap:8px;margin:12px 0;flex-wrap:wrap}
 .mx-paddock .mx-options button{background:#182228;color:#f6fafc;border:1px solid #44535c;border-radius:7px;padding:8px;flex:auto;font-weight:650;cursor:pointer}
 `
  css.textContent += `
 #stage:has(.mx-paddock:not(.hidden)) :is(.hud,.mx-hud,#touchRoot){visibility:hidden}
 .mx-paddock{background:linear-gradient(90deg,#0f151bea 0%,#10141899 32%,transparent 69%),linear-gradient(0deg,#10131855,transparent 23%);padding:clamp(12px,4cqw,65px)}
 .mx-paddock .card{background:none;border:none;box-shadow:none;padding:0;width:min(385px,100%);overflow:visible}
 .mx-paddock .card h1{font:italic 1000 clamp(28px,4.6cqw,48px)/.93 system-ui;letter-spacing:-.055em;margin:0;text-transform:uppercase;text-shadow:0 3px 14px #0005}
 .mx-paddock h1 span{display:block;color:#ffbe28;font-size:2.08em;letter-spacing:-.09em;line-height:.98}
 .mx-paddock h1 span:after{content:'';display:inline-block;width:.92em;height:.56em;margin-left:.23em;transform:skew(-22deg);background:repeating-linear-gradient(90deg,#ffbe28 0 17%,transparent 17% 26%)}
 .mx-paddock .card p{color:#f4efe4;text-shadow:0 1px 5px #000;font-weight:550}
 .mx-paddock #ovPitch{margin:14px 0;font-weight:700;min-height:2.6em}
 .mx-paddock .play,.mx-paddock .mx-options button,.mx-paddock select{border-radius:4px!important;border:1px solid #ffffff44!important}
 .mx-paddock .play{font-weight:780!important;letter-spacing:-.02em}
 .mx-paddock .mx-options button:hover{border-color:#ffbe28!important}
 .mx-paddock .mx-options{margin:6px 0 14px}
 .mx-paddock details[open]{background:#14191efd;padding:12px}
 @container (max-width:680px){.mx-paddock{background:#0d1419bb;justify-items:center}.mx-paddock .card h1 span{font-size:1.35em;display:inline;margin-right:.22em}.mx-paddock h1 span:after{display:none}}
 `
  const title = card.querySelector('h1')
  title.innerHTML = '<span>MX</span>&amp; Trackbuilding'
  const pitch = card.querySelector('#ovPitch')
  const intros = [
    'Vier Gegner, drei Runden. Hol dir den Holeshot und verteidige deine Linie.',
    'Steig ab, beweg die Erde und teste deinen Sprung direkt auf dem Bike.',
    'Sechs Lücken, festes Tempo. Bau Absprung und Landung für den perfekten Flug.',
  ]
  const describe = (i) => {
    pitch.textContent = intros[i]
  }
  Array.from(choices.children).forEach((el, i) => {
    el.onpointerenter = () => describe(i)
    el.onfocus = () => describe(i)
  })
  choices.onpointerleave = () => describe(index)
  css.textContent += `
 .mx-paddock .card h1 span,.mx-paddock summary{color:var(--mx-accent)}
 .mx-paddock h1 span:after{background:repeating-linear-gradient(90deg,var(--mx-accent) 0 17%,transparent 17% 26%)}
 .mx-paddock .play[data-choice=true],.mx-paddock .play:hover{background:var(--mx-accent)!important}
 .mx-look{display:grid;grid-template-columns:38px 1fr 38px;align-items:stretch;background:#0c141bf2;border-top:2px solid var(--mx-accent);margin:0 0 14px;border-radius:4px}
 .mx-look button{background:transparent;color:var(--mx-accent);font:700 28px system-ui;border:none;cursor:pointer}
 .mx-look button:hover,.mx-look button:focus-visible{background:#ffffff20}
 .mx-look div{display:grid;text-align:center;padding:8px 0;gap:2px}
 .mx-look small{color:var(--mx-accent);font:800 10px system-ui;letter-spacing:.13em}
 .mx-look strong{font:italic 900 18px system-ui;color:#fff}
 .mx-look span{font:500 12px system-ui;color:#d4dfe3}
 @media (max-height:720px){.mx-paddock .card h1{font-size:26px}.mx-paddock h1 span{display:inline;font-size:1.35em;margin-right:.25em}.mx-paddock h1 span:after{display:none}.mx-paddock #ovPitch{margin:6px 0}.mx-paddock{align-items:safe center;padding:10px}}
 `
  css.textContent += `
 @media(max-height:500px) and (min-width:690px){
   .mx-paddock .card{width:min(650px,100%);display:grid;grid-template-columns:1fr 1fr;gap:6px 16px}
   .mx-paddock .card>*{grid-column:1}
   .mx-paddock .card>.mx-look{grid-column:2;grid-row:1/3;align-self:start;margin:0}
   .mx-paddock .card>.mx-options{grid-column:2;grid-row:3/5;align-self:start;margin:0}
   .mx-paddock .card>details{grid-column:2;grid-row:5/8}
   .mx-paddock .card h1{font-size:21px}
   .mx-paddock .card p{margin:0;font-size:12px}
   .mx-paddock .card .play{min-width:81px!important;font-size:13px!important;padding:8px 4px!important}
 }
 `
  const looks = mountLooks(card, game, styles, featured, () => getApi()?.style || game.style, changeStyle)
  bindLooks(looks)
  document.head.append(css)
  const opts = document.createElement('div')
  opts.className = 'mx-options'
  const help = document.createElement('details')
  help.innerHTML =
    '<summary>Steuerung & Wheelie-Tipp</summary>Tastatur: Gas und Shift halten, der Wheelie balanciert sich selbst. Mit der Leertaste (Handbremse) kommt das Vorderrad herunter.<br>Pad: Ab 25 km/h Gas geben und kurz nach hinten ziehen. Sobald das Rad steigt, den Stick zurück zur Mitte führen. Mit RB abfangen.<br>Pad · Y Kamera · B zurücksetzen · A Trick · X Scrub · Start Pause · View Menü<br>Tastatur · W/S Gas/Bremse · Shift Wheelie · Leertaste Handbremse · E Trick · Q/F Gewicht von Hand · G Scrub · C Kamera · R Reset · H Schaltung · Bild ↑/↓ Gang · F7 Foto · F9 Vergleich'
  choices.after(opts)
  note.after(help)
  const skies = ['Tag', 'Abend', 'Regen', 'Wechsel'],
    motors = ['250 F', '450 F']
  const settings = { sky: 0, motor: 0 }
  for (const [key, list] of [
    ['sky', skies],
    ['motor', motors],
  ]) {
    const button = document.createElement('button')
    const sync = () => (button.textContent = (key === 'sky' ? 'Wetter · ' : 'Motor · ') + list[settings[key]])
    button.onclick = () => {
      settings[key] = (settings[key] + 1) % list.length
      sync()
      getApi()?.moto?.configure(settings)
    }
    sync()
    opts.append(button)
  }
  let bumper = 0
  let index = 0,
    controller = false
  function select(i) {
    index = (i + 3) % 3
    describe(index)
    Array.from(choices.children).forEach((el, j) => (el.dataset.choice = String(j === index)))
    note.textContent = controller
      ? '← → Modus · ↑ ↓ Strecke · A Start · X Wetter · Y Motor · LB/RB Stil'
      : 'Q Gewicht zurück · X Hinterradbremse · M Menü'
  }
  select(0)
  return {
    launch() {
      getApi()?.moto?.configure(settings)
    },
    read(r) {
      if (!r) return
      if (r.pad !== controller) {
        controller = r.pad
        select(index)
      }
      if (!overlay.classList.contains('hidden')) {
        const direction = Number(r.rb) - Number(r.lb)
        if (direction && direction !== bumper) looks?.cycle(direction)
        bumper = direction
        if (r.left || r.right) select(index + (r.right ? 1 : -1))
        if (r.up || r.down) {
          picker.selectedIndex = (picker.selectedIndex + (r.down ? 1 : -1) + picker.length) % picker.length
          picker.onchange()
          select(1)
        }
        if (r.xTap) opts.children[0].click()
        if (r.cam) opts.children[1].click()
        if (r.accept || r.pause) choices.children[index].click()
      }
    },
  }
}
