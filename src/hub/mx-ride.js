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
    'Rennen startet das gewählte Event.',
    'Track Builder: Steig ab, beweg die Erde und teste deinen Sprung direkt auf dem Bike.',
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
  // Fahrerlager: links die Karriere mit dem Start, rechts Stil, Wetter und Strecke – dazwischen steht das Motorrad frei
  css.textContent += `
 #startOv.mx-paddock.einsatz{padding:clamp(10px,2.4cqw,34px);background:linear-gradient(90deg,#0f151bf2 0%,#10141bb8 34%,transparent 62%),linear-gradient(270deg,#0f151bd9 0%,#10141880 18%,transparent 36%)}
 #startOv.mx-paddock.einsatz .card{width:100%;max-width:none;max-height:100%;overflow:auto;padding:4px;display:grid;grid-template-columns:minmax(0,500px) minmax(0,270px);justify-content:space-between;align-items:end;gap:16px 24px}
 #startOv.mx-paddock.einsatz .card h1{font-size:clamp(19px,2.5cqw,29px)}
 #startOv.mx-paddock.einsatz #ovPitch{display:block;margin:0 0 6px;min-height:0;font-weight:600}
 .mx-links,.mx-rechts{min-width:0;display:flex;flex-direction:column}
 .mx-links>:where(.play,div,p,h1),.mx-rechts>*{flex:none}
 .mx-paddock .mx-rechts p{margin:6px 0 12px}
 .mx-paddock .mx-links>p:last-child{margin:0;font-size:12px;color:#c3ced4}
 /* Start-Knöpfe kleben unten: auch in einer kleinen Vorschau immer im Bild, die Karten scrollen darunter durch */
 .mx-paddock .mx-links>.mx-los{position:sticky;bottom:-4px;z-index:2;margin:0!important;padding:12px 0 10px;background:linear-gradient(transparent,#0d1419 28%)}
 #startOv.mx-paddock.einsatz .card{scroll-padding-bottom:76px}
 .mx-paddock .sw-m{--sw-m-ink:#f3f6f7;--sw-m-leise:#a9b7be;--sw-m-linie:#4b5a63;--sw-m-feld:#121c23e6;--sw-m-akzent:var(--mx-accent);--sw-m-akzent-ink:#141818;gap:9px;margin:12px 0 4px}
 .mx-paddock .sw-m-karten{grid-template-columns:repeat(3,minmax(0,1fr));gap:6px}
 .mx-paddock :is(.sw-m-karte,.sw-m-wahl,.sw-m-knopf){border-radius:4px}
 .mx-paddock .sw-m-karte{min-height:88px;border-left-width:4px}
 .mx-paddock .sw-m-name{font-style:italic;font-weight:850}
 .mx-paddock .sw-m-brief p{text-shadow:none;margin:0;font-size:13px;min-height:2.7em}
 @media (max-height:720px){
   #startOv.mx-paddock.einsatz .card h1{font-size:19px}
   .mx-paddock .sw-m-karte{min-height:0;padding:6px 8px}
   .mx-paddock .sw-m-brief{padding:7px 11px}
   .mx-paddock .sw-m-brief .sw-m-marke{display:none}
 }
 @container (max-width:820px){
   #startOv.mx-paddock.einsatz{background:#0d1419c4;justify-items:center}
   #startOv.mx-paddock.einsatz .card{grid-template-columns:minmax(0,560px);justify-content:center}
 }
 @media (max-height:500px){
   #startOv.mx-paddock.einsatz .card{align-items:start}
   #startOv.mx-paddock.einsatz #ovPitch,.mx-paddock .mx-links>p:last-child{display:none}
   .mx-paddock .mx-links>.mx-los{order:1;margin:6px 0 0!important}
   .mx-paddock .mx-links>#swStart{order:2}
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
  // Zwei Spalten. Die Event-Karten (#swStart) und die Start-Knöpfe bleiben im selben Kasten: das Kit-Menü bewegt
  // den Fokus mit Pfeilen und Steuerkreuz über alle Knöpfe neben seinem Slot
  const links = document.createElement('div')
  const rechts = document.createElement('div')
  links.className = 'mx-links'
  rechts.className = 'mx-rechts'
  choices.classList.add('mx-los')
  const look = card.querySelector('.mx-look')
  const label = picker.previousElementSibling
  const hint = picker.nextElementSibling
  links.append(title, card.querySelector('#swStart'), choices, pitch, note)
  rechts.append(...[look, opts, label, picker, hint, help].filter(Boolean))
  card.prepend(links, rechts)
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
    index = i
    describe(index)
    Array.from(choices.children).forEach((el, j) => (el.dataset.choice = String(j === index)))
    note.textContent = controller
      ? 'Steuerkreuz Auswahl · A Start · R3 Bau-Strecke · X Wetter · Y Motor · LB/RB Stil'
      : 'Pfeile und Enter = Auswahl · M = Menü auf und zu'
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
        if (r.toggle) {
          picker.selectedIndex = (picker.selectedIndex + 1) % picker.length
          picker.onchange()
          select(1)
        }
        if (r.xTap) opts.children[0].click()
        if (r.cam) opts.children[1].click()
        // Steuerkreuz und A auf einem Knopf gehören dem Kit-Menü (menue.js); A auf dem schon gewählten Event startet es
        const knopf = document.activeElement?.closest?.('button')
        const frei = !knopf || !card.contains(knopf)
        if (knopf?.classList.contains('sw-m-gewaehlt') && r.accept) choices.children[0].click()
        else if (r.pause || (r.accept && frei)) choices.children[index].click()
      }
    },
  }
}
