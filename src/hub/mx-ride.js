// The keyboard and pad share actual menu buttons, including Enter and focus.
export function rideMenu({ overlay, choices, picker, note, play, getApi }) {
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
  document.head.append(css)
  const opts = document.createElement('div')
  opts.className = 'mx-options'
  const help = document.createElement('details')
  help.innerHTML =
    '<summary>Steuerung & Wheelie-Tipp</summary>Ab 25 km/h Gas geben und kurz nach hinten ziehen. Sobald das Rad steigt, den Stick zurück zur Mitte führen. Mit RB oder X auf der Tastatur abfangen.<br>Pad · Y Kamera · B zurücksetzen · A Trick · X Scrub · Start Pause · View Menü<br>Tastatur · W/S Gas/Bremse · Q/F Gewicht · Shift Trick · G Scrub · C Kamera · R Reset · H Schaltung · Bild ↑/↓ Gang'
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
    }
    sync()
    opts.append(button)
  }
  let index = 0,
    controller = false
  function select(i) {
    index = (i + 3) % 3
    Array.from(choices.children).forEach((el, j) => (el.dataset.choice = String(j === index)))
    note.textContent = controller
      ? '← → Modus · ↑ ↓ Strecke · A Start · X Wetter · Y Motor'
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
