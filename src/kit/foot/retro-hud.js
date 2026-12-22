// Anzeige im Stil Retro (PS1-Shooter): Pixelschrift, eckige Kästen, Balken aus Segmenten, Fadenkreuz und Marken aus ganzen Punkten.
// hud.js hängt das CSS an und schaltet es mit der Klasse foot-retro an der Bühne. --p = Größe eines Punkts (die Schrift hat 10 je em).
import { PIXELSCHRIFT } from '../pixelschrift.js'

// Punktbild als Maske: scharf bei jeder Größe, Farbe kommt aus background
const maske = (...z) => {
  let d = ''
  z.forEach((r, y) => { for (const m of r.matchAll(/#+/g)) d += `M${m.index} ${y}h${m[0].length}v1h-${m[0].length}z` })
  return `url("data:image/svg+xml,${encodeURIComponent(`<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 ${z[0].length} ${z.length}' shape-rendering='crispEdges'><path d='${d}'/></svg>`)}")`
}
const TREFFER = maske('##.......##', '###.....###', '.###...###.', '..##...##..', '...........', '...........', '...........', '..##...##..', '.###...###.', '###.....###', '##.......##')
const RAUTE = maske('.....#.....', '....###....', '...##.##...', '..##...##..', '.##.....##.', '##.......##', '.##.....##.', '..##...##..', '...##.##...', '....###....', '.....#.....')
const VOLL = maske('.....#.....', '....###....', '...#####...', '..#######..', '.#########.', '###########', '.#########.', '..#######..', '...#####...', '....###....', '.....#.....')
const p1 = 'var(--p)', m1 = 'calc(var(--p)*-1)', RAND = [`${p1} 0`, `${m1} 0`, `0 ${p1}`, `0 ${m1}`, `${p1} ${p1}`].map(x => x + ' 0 #000').join(',') // harte schwarze Kante um jede Schrift
const R = '.foot-retro'
export const RETRO_CSS = `
@font-face{font-family:"Strassenblock";src:url("${PIXELSCHRIFT}") format("woff2");font-display:block}
${R} .hud,${R} .foot-touch,${R} .fh-schrank{--p:2px;--knochen:#f0ead6;--gelb:#ffc021;--kasten:rgba(14,16,18,.82)}
@container (min-width:2000px){${R} .hud,${R} .foot-touch{--p:3px}}
${R} .foot-hud.touch,${R} .foot-touch{--p:1.5px}
${R}.foot-on-touch .hud{--p:1.5px}
${R} .hud,${R} .hud *,${R} .foot-touch button,${R} .fh-schrank,${R} .fh-schrank *{font-family:"Strassenblock",monospace;font-weight:400;font-style:normal;letter-spacing:0;-webkit-font-smoothing:none}
${R} .hud{font-size:calc(var(--p)*10);line-height:1.1;color:var(--knochen);text-shadow:${RAND}}
${R} .foot-hud div,${R} .foot-hud span,${R} .foot-hud b,${R} .foot-hud i{border-radius:0}
${R} .hud .score{font-size:calc(var(--p)*20);line-height:1}
${R} .hud .wave,${R} .hud .combo{font-size:calc(var(--p)*10);opacity:1;margin-top:calc(var(--p)*2)}
${R} .hud .toast{font-size:calc(var(--p)*15);line-height:1.15;-webkit-text-stroke:0;transition:none;transform:translate(-50%,-50%)}
/* Fadenkreuz und Treffer */
${R} .fh-cross i,${R} .fh-cross b{background:#fff;border-radius:0;box-shadow:0 0 0 1px #000}
${R} .fh-cross b{left:-1px;top:-1px;width:2px;height:2px}
${R} .fh-hit{width:33px;height:33px;margin:-17px 0 0 -17px;transition:none;filter:drop-shadow(1px 1px 0 #000) drop-shadow(-1px -1px 0 #000)}
${R} .fh-hit::before{left:0;top:0;width:33px;height:33px;background:var(--c)!important;transform:none;-webkit-mask:${TREFFER} 0 0/33px 33px no-repeat;mask:${TREFFER} 0 0/33px 33px no-repeat}
${R} .fh-hit::after{display:none}${R} .fh-hit.on{animation:none}
/* Marken: gefüllte dunkle Raute, darauf die farbige */
${R} .fh-mark{display:flex;flex-direction:column-reverse;font-size:calc(var(--p)*10)} /* Schrift über der Raute: verdeckt nie das Fadenkreuz */
${R} .fh-mark i{position:relative;width:calc(var(--p)*11);height:calc(var(--p)*11);margin:calc(var(--p)*1) auto 0;border:0;transform:none;box-shadow:none;background:#000;-webkit-mask:${VOLL} 0 0/100% 100% no-repeat;mask:${VOLL} 0 0/100% 100% no-repeat}
${R} .fh-mark i::after{content:"";position:absolute;inset:0;background:currentColor;-webkit-mask:${RAUTE} 0 0/100% 100% no-repeat;mask:${RAUTE} 0 0/100% 100% no-repeat}
${R} .fh-mark b{top:auto;bottom:calc(var(--p)*1);width:calc(var(--p)*12);margin-left:calc(var(--p)*-5.5);line-height:calc(var(--p)*8);font-size:calc(var(--p)*10);text-shadow:none;color:#fff}
${R} .fh-mark b:not(:empty)~span{opacity:1}
/* Kästen */
${R} .fh-ziele{gap:calc(var(--p)*1);font-size:calc(var(--p)*10);max-width:min(520px,56vw)}
${R} .fh-ziele div,${R} .fh-feed div,${R} .fh-hint,${R} .fh-use,${R} .fh-timer{background:var(--kasten);border:var(--p) solid;border-color:#8d8a7c #35362f #35362f #8d8a7c;padding:calc(var(--p)*1.5) calc(var(--p)*4);text-shadow:none}
${R} .fh-ziele div{border-width:0 0 0 calc(var(--p)*2);border-color:var(--gelb);align-items:center;font-weight:400}
${R} .fh-ziele div.neben{border-color:#a8a696}
${R} .fh-ziele div::before{width:calc(var(--p)*5);height:calc(var(--p)*5);border-width:var(--p);border-radius:0!important;transform:none}
${R} .fh-ziele .ok::before,${R} .fh-ziele .weg::before{font-size:calc(var(--p)*10)}
${R} .fh-ziele .ok,${R} .fh-ziele .weg{opacity:.8}
${R} .fh-timer{font-size:calc(var(--p)*15)}
${R} .fh-funk{background:var(--kasten);border:var(--p) solid;border-color:#8d8a7c #35362f #35362f #8d8a7c;font-size:calc(var(--p)*10);line-height:1.2}${R} .fh-funk b{font-size:calc(var(--p)*10)}
${R} .fh-hint:empty,${R} .fh-use:empty,${R} .fh-timer:empty{display:none}
${R} .fh-hint,${R} .fh-use,${R} .fh-feed{font-size:calc(var(--p)*10)}
${R} .fh-use{border-color:var(--gelb)}
${R} .fh-feed{top:calc(var(--p)*62)}
${R} .fh-banner b{font-size:calc(var(--p)*15);letter-spacing:0}${R} .fh-banner span{font-size:calc(var(--p)*10);font-weight:400}
/* Leben: Kästen statt glattem Balken */
${R} .fh-hp{gap:calc(var(--p)*4)}
${R} .fh-hp b{font-size:calc(var(--p)*20);line-height:.8;min-width:0}${R} .fh-hp .ico{font-size:calc(var(--p)*20);line-height:.8;color:#ff4d3a}
${R} .fh-hp .bar{height:calc(var(--p)*7);width:calc(var(--p)*82);border:var(--p) solid #000;background:#2b2e2a;box-shadow:0 0 0 var(--p) #8d8a7c}
${R} .fh-hp .bar i{background:repeating-linear-gradient(90deg,#7fd64a 0 calc(var(--p)*6),#24331a calc(var(--p)*6) calc(var(--p)*8));transition:none}
${R} .fh-hp.low .bar i{background:repeating-linear-gradient(90deg,#ff4d3a 0 calc(var(--p)*6),#3a1410 calc(var(--p)*6) calc(var(--p)*8))}
${R} .fh-stam{left:18px;margin-left:0;bottom:4px;height:calc(var(--p)*2);background:var(--knochen)}
${R} .fh-ammo .n{font-size:calc(var(--p)*30);line-height:.85}${R} .fh-ammo .n span{font-size:calc(var(--p)*10);opacity:1}
${R} .fh-ammo .w,${R} .fh-ammo .a{font-size:calc(var(--p)*10);opacity:1;font-weight:400;margin-top:calc(var(--p)*2)}${R} .fh-ammo .a{color:#b9b5a2}
${R} .fh-slots{bottom:calc(var(--p)*62);font-size:calc(var(--p)*10);gap:calc(var(--p)*2)}
${R} .fh-slots b{background:var(--kasten);opacity:1;color:#b9b5a2;padding:calc(var(--p)*1.5) calc(var(--p)*3);text-shadow:none}
${R} .fh-slots b.on{background:var(--gelb);color:#14191c}
${R} .fh-balken{font-size:calc(var(--p)*10)}${R} .fh-balken i{height:calc(var(--p)*6);border:var(--p) solid #000;background:#2b2e2a;box-shadow:0 0 0 var(--p) #8d8a7c}
${R} .fh-balken i b{transition:none;background:repeating-linear-gradient(90deg,var(--gelb) 0 calc(var(--p)*6),#3a2c08 calc(var(--p)*6) calc(var(--p)*8))}
${R} .fh-scope i{border-radius:0;box-shadow:none}${R} .fh-scope::before{height:2px}${R} .fh-scope::after{width:2px}
/* Handy */
${R} .foot-hud.touch .fh-ziele,${R} .foot-hud.touch .fh-feed,${R} .foot-hud.touch .fh-banner span{font-size:calc(var(--p)*10)}
${R} .foot-hud.touch .fh-ammo .n{font-size:calc(var(--p)*20)}${R} .foot-hud.touch .fh-hp b{font-size:calc(var(--p)*15)}${R} .foot-hud.touch .fh-hp .ico{font-size:calc(var(--p)*15)}
${R} .foot-hud.touch .fh-timer,${R} .foot-hud.touch .fh-banner b{font-size:calc(var(--p)*15)}
${R} .foot-touch button{border-radius:0;border:calc(var(--p)*1) solid;border-color:#c9c5b3 #35362f #35362f #c9c5b3;font-size:calc(var(--p)*10)}
${R} .foot-touch .ft-base,${R} .foot-touch .ft-knob{border-radius:0}
/* Waffenschrank */
${R} .fh-schrank{font-size:20px;line-height:1.1}
${R} .fs-w button:first-child{white-space:nowrap}
${R} .fs-box{width:min(1040px,100%);border-radius:0;box-shadow:0 0 0 2px #000,0 0 0 4px #8d8a7c;background:#191b1a}${R} .fs-kopf{background:#191b1a}
${R} .fs-box :is(button,i,b,u,.fs-w){border-radius:0!important}
${R} .fs-box :is(h2,h3){font-size:30px}${R} .fs-box h2 small{font-size:20px;opacity:1;color:#b9b5a2}
${R} .fs-box :is(.fs-wert,.fs-pack,.fs-platz>span,.fs-m,.fs-m small){font-size:20px;opacity:1}
${R} .fs-w.zu,${R} .fs-m.zu{opacity:.55}
${R} .fs-wert{grid-template-columns:150px 1fr 100px;height:26px}${R} .fs-platz{grid-template-columns:150px 1fr}${R} .fs-w .fs-pack{min-width:104px}${R} .fs-teile{grid-template-columns:minmax(300px,420px) 1fr}
@container (max-width:900px){${R} .fh-schrank{font-size:15px}${R} .fs-box :is(h2,h3){font-size:20px}${R} .fs-box :is(.fs-wert,.fs-pack,.fs-platz>span,.fs-m,.fs-m small,h2 small){font-size:15px}${R} .fs-wert{grid-template-columns:110px 1fr 74px}${R} .fs-w .fs-pack{min-width:70px}}
@container (max-width:640px){${R} .fs-teile,${R} .fs-platz{grid-template-columns:1fr}}
`
