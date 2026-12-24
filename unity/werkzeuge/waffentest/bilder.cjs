// Tafel der Ego-Waffen mit three.js: node bilder.cjs <Modelle> <lagen.json> <ziel.png> [szene,szene…] [waffe,waffe…] [--seite] [--breit=480] [--nah]
// Zeigt die Netze aus waffen.{json,bytes} und, wo vorhanden, die geladenen aus netze.json + netze/<id>.glb. ALT=1 zeigt nur die alten.
// --seite = Waffe allein von links und rechts, ohne Hände. Braucht playwright (global) und three (nicht mehr dabei: `npm i --no-save three@0.187.0`)
const { chromium } = require(process.env.PLAYWRIGHT || '/opt/node22/lib/node_modules/playwright')
const http = require('http'), fs = require('fs'), path = require('path'), zlib = require('zlib')
const args = process.argv.slice(2), offen = args.filter(a => !a.startsWith('--')), [M, lagen, ziel, szenen, waffen] = offen
const schalter = n => args.find(a => a.startsWith('--' + n))?.split('=')[1] ?? (args.includes('--' + n) ? '1' : null)
const N = process.env.THREE || '/home/user/Game-Creation-Hub/node_modules', PORT = +(process.env.PORT || 8161)
const roh = zlib.gunzipSync(fs.readFileSync(path.join(M, 'waffen.bytes')))
const seite = `<body style="margin:0;background:#888"><script type="importmap">{"imports":{"three":"/n/three/build/three.module.js","three/addons/":"/n/three/examples/jsm/"}}</script><script type="module">
import * as T from 'three';import{GLTFLoader}from'three/addons/loaders/GLTFLoader.js';import{RoomEnvironment}from'three/addons/environments/RoomEnvironment.js'
const J=await(await fetch('/m/waffen.json')).json(),B=await(await fetch('/roh')).arrayBuffer(),NEU=${process.env.ALT ? 'null' : "await(await fetch('/m/netze.json')).json().catch(()=>null)"}
const NAH=${!!schalter('nah')},W=${+(schalter('breit') || 480)},H=Math.round(W*9/16)
const R=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});R.setSize(W,H);R.toneMapping=T.ACESFilmicToneMapping;R.toneMappingExposure=1.15
const S=new T.Scene();S.background=new T.Color(0x9aa3a8);S.environment=new T.PMREMGenerator(R).fromScene(new RoomEnvironment()).texture;S.environmentIntensity=.75
const so=new T.DirectionalLight(0xffe2bd,3.4);so.position.set(-3,6,3);S.add(so)
const L=new T.TextureLoader(),bild=async(u,lin,flip=true)=>{const t=await L.loadAsync(u).catch(()=>null);if(!t)return null;t.wrapS=t.wrapT=T.RepeatWrapping;t.flipY=flip;t.anisotropy=8;if(!lin)t.colorSpace=T.SRGBColorSpace;return t}
const F={stahl:['#36383a',.75,.5],schwarz:['#202224',.45,.55],kunst:['#25272a',0,.7],sand:['#7d6a4b',0,.75],olivb:['#4b5236',.25,.6],gummi:['#151618',0,.85],blank:['#a2a5a9',1,.35],holz:['#6b4a2c',0,.55],kupfer:['#b06a3c',1,.35],brass:['#c9a14a',1,.35],klebeband:['#6b6960',0,.7],isolier:['#17181a',0,.55],rot:['#9a1f18',0,.55],gelb:['#c99a1c',0,.65],stoff:['#7f3a22',0,.8],stoffoliv:['#4c4f36',0,.8],handruecken:['#3c3f3b',0,.8],handfinger:['#33352f',0,.8],handband:['#1f2122',0,.8],handleder:['#2e2823',0,.6],handplatte:['#17181a',0,.55],lens:['#0c1a22',.6,.1],beschlag:['#a8a498',0,.7],zeichen:['#c8c8c0',0,.8]}
const mat={};for(const[k,[c,m,r]]of Object.entries(F))mat[k]=new T.MeshStandardMaterial({color:c,metalness:m,roughness:r})
mat.sight=new T.MeshBasicMaterial({color:'#8dff5a'});mat.laser=new T.MeshBasicMaterial({color:'#ff2a1a'});mat.scheibe=new T.MeshPhysicalMaterial({color:'#88aaff',transparent:true,opacity:.12,roughness:0})
mat.aermel=new T.MeshStandardMaterial({map:await bild('/t/tarn.jpg'),roughness:.85});mat.aermel.map.repeat.set(1/.3,1/.3)
const netz=(n,haut)=>{const g=new T.BufferGeometry(),e=n.ecken,p=new Float32Array(B.slice(n.ort,n.ort+e*12)),q=new Int8Array(B.slice(n.normale,n.normale+e*3)),no=new Float32Array(e*3);for(let i=0;i<e;i++){p[i*3+2]*=-1;no[i*3]=q[i*3]/127;no[i*3+1]=q[i*3+1]/127;no[i*3+2]=-q[i*3+2]/127}
const ix=new Uint16Array(B.slice(n.index,n.index+n.dreiecke*6));for(let i=0;i<ix.length;i+=3){const t=ix[i+1];ix[i+1]=ix[i+2];ix[i+2]=t}
g.setAttribute('position',new T.BufferAttribute(p,3));g.setAttribute('normal',new T.BufferAttribute(no,3));g.setAttribute('uv',new T.BufferAttribute(new Float32Array(B.slice(n.uv,n.uv+e*8)),2));g.setIndex(new T.BufferAttribute(ix,1))
if(haut){g.setAttribute('skinIndex',new T.BufferAttribute(new Uint8Array(B.slice(n.knochen,n.knochen+e*4)),4));g.setAttribute('skinWeight',new T.BufferAttribute(new Float32Array(B.slice(n.gewicht,n.gewicht+e*16)),4))}return g}
const P=(o,v)=>o.position.set(v[0],v[1],-v[2]),Q=(o,v)=>o.quaternion.set(-v[0],-v[1],v[2],v[3]),PQ=(o,v)=>{P(o,v);Q(o,v.slice(3))}
const M=(g,m,e)=>{const o=new T.Mesh(g,mat[m]||mat.schwarz);o.frustumCulled=false;e.add(o);return o}
const stoffe={};async function stoffNeu(n,s){if(n==='scheibe')return mat.scheibe;if(n.startsWith('alt:'))return mat[n.slice(4)];if(stoffe[n])return stoffe[n];const m=new T.MeshStandardMaterial({color:s.ton||'#ffffff',roughness:s.rau??1,metalness:s.metall??1});const b=s.bild;if(b){m.map=await bild('/m/netze/'+b+'_farbe.jpg',0,false);m.normalMap=await bild('/m/netze/'+b+'_normal.jpg',1,false);m.roughnessMap=m.metalnessMap=await bild('/m/netze/'+b+'_orm.jpg',1,false)}return stoffe[n]=m}
async function baue(id,an){const w=J.waffen.find(x=>x.id===id),n=NEU?.waffen?.[id],o=new T.Group(),gr={base:o};const G=g=>{if(!gr[g]){gr[g]=new T.Group();o.add(gr[g])}return gr[g]}
const da=(a,oh)=>(!a||a.split(',').some(x=>an.includes(x)))&&!(oh?oh.split(','):[]).some(x=>an.includes(x))
if(n){const g=(await new GLTFLoader().loadAsync('/m/netze/'+id+'.glb')).scene;g.updateMatrixWorld(true);const l=[];g.traverse(x=>{if(x.isMesh)l.push(x)});for(const x of l){const nn=(x.name in n.teile)?x.name:x.parent.name,t=n.teile[nn];if(!t)throw Error('Teil ohne Eintrag '+x.name);if(!da(t.an,t.ohne))continue;const m=new T.Mesh(x.geometry,await stoffNeu(x.material.name,NEU.stoffe[x.material.name]||{}));m.applyMatrix4(x.matrixWorld);const k=new T.Group();k.rotation.y=Math.PI;k.add(m);G(t.gruppe).add(k)}}
for(const x of w.netze){let r=null;if(n){r=n.alt.find(a=>a.an===x.an&&a.ohne===x.ohne&&(!a.stoffe||a.stoffe.includes(x.stoff))&&(!a.gruppe||a.gruppe===x.gruppe));if(!r)continue}if(!da(x.an,x.ohne)||(x.stoff==='laser'&&x.an==='rotpunkt'))continue;const m=M(netz(x),x.stoff,G(x.gruppe));if(r){m.position.set(r.ort[0],r.ort[1],-r.ort[2]);m.scale.z=r.lang}}
return{o,gr}}
function arm(i){const a=J.arme[i],o=new T.Group(),hand=new T.Group(),b=[];o.add(hand);for(const g of a.gelenke){const x=new T.Bone();P(x,g.ort);Q(x,g.dreh);(g.eltern<0?hand:b[g.eltern]).add(x);b.push(x)}o.updateMatrixWorld(true);const sk=new T.Skeleton(b);for(const n of a.hand){const m=new T.SkinnedMesh(netz(n,1),mat[n.stoff]);m.frustumCulled=false;hand.add(m);m.bind(sk,new T.Matrix4())}
const ae=new T.Group(),u=new T.Bone(),ob=new T.Bone();o.add(ae);ae.add(u);u.add(ob);ob.position.z=.29;ae.updateMatrixWorld(true);const s2=new T.Skeleton([u,ob]);for(const n of a.aermel){const m=new T.SkinnedMesh(netz(n,1),mat.aermel);m.frustumCulled=false;ae.add(m);m.bind(s2,new T.Matrix4())}for(const n of a.anbauten)M(netz(n),n.stoff,u);return{o,hand,b,ae,ob,links:a.links}}
const A=J.arme.map((_,i)=>arm(i));for(const a of A)S.add(a.o);let akt=null
const Z=(g,z)=>{if(g)g.position.z=-z}
window.zeig=async(e,name,seite)=>{if(akt)S.remove(akt.o);akt=await baue(e.id,e.an);S.add(akt.o);const l=e.bilder[name],g=akt.gr,cam=new T.PerspectiveCamera(seite?20:l.fov,W/H,.01,60);if(NAH&&!seite)cam.setViewOffset(W*2.2,H*2.2,W*.6,H*1.2,W,H);
if(seite){for(const a of A)a.o.visible=false;for(const n of['patrone'])if(g[n])g[n].visible=false;const b=new T.Box3().setFromObject(akt.o),c=b.getCenter(new T.Vector3()),s=b.getSize(new T.Vector3());const d=Math.max(s.z,s.y*W/H)/2/Math.tan(10*Math.PI/180)/(W/H)*1.12;const r=seite==='rechts';if(seite==='schraeg'){cam.position.set(c.x-d*.62,c.y+d*.35,c.z+d*.72)}else cam.position.set(c.x+(r?d:-d),c.y,c.z);cam.lookAt(c);R.render(S,cam);return R.domElement.toDataURL('image/jpeg',.92)}
for(const a of A){a.o.visible=true;PQ(a.hand,a.links?l.handL:l.handR);PQ(a.ae,a.links?l.aermelL:l.aermelR);Q(a.ob,a.links?l.ellbogenL:l.ellbogenR);const h=J.haltungen[a.links?l.haltungL:l.haltungR]?.[a.links?'links':'rechts'];if(h)h.forEach((q,i)=>{if(i)Q(a.b[i],q)})}
PQ(akt.o,l.waffe);Z(g.pump,l.pumpZ);Z(g.slide,l.slideZ);Z(g.verschluss,l.verschlussZ);Z(g.spann,l.spannZ);if(g.rocket){g.rocket.visible=l.rocketDa;PQ(g.rocket,l.rocket)}if(g.nade)g.nade.visible=l.nadeDa
if(g.mag){g.mag.visible=l.magDa;PQ(g.mag,l.mag)}if(g.patrone){g.patrone.visible=l.patroneDa;PQ(g.patrone,l.patrone)}if(g.deckel)PQ(g.deckel,l.deckel)
if(g.bolt){const w=l.boltDreh,y=l.achse;g.bolt.rotation.z=w;g.bolt.position.set(Math.sin(w)*y,y-Math.cos(w)*y,-l.boltZ)}
R.render(S,cam);return R.domElement.toDataURL('image/jpeg',.92)}
window.tafel=async(D,sz,wl,seite)=>{const c=document.createElement('canvas');const sp=seite?['links','rechts','schraeg']:sz;c.width=W*sp.length;c.height=H*wl.length;const x=c.getContext('2d');x.font='16px sans-serif';for(let j=0;j<wl.length;j++)for(let i=0;i<sp.length;i++){const e=D[wl[j]];if(!seite&&!e.bilder[sp[i]])continue;const u=await window.zeig(e,seite?'huefte':sp[i],seite?sp[i]:'');const im=new Image();im.src=u;await im.decode();x.drawImage(im,i*W,j*H);x.fillStyle='#ff0';x.fillText(wl[j]+' '+sp[i],i*W+6,j*H+18);if(!seite&&sp[i]==='visier'){x.strokeStyle='rgba(255,0,0,.55)';x.beginPath();x.moveTo(i*W+W/2-30,j*H+H/2);x.lineTo(i*W+W/2-12,j*H+H/2);x.moveTo(i*W+W/2+12,j*H+H/2);x.lineTo(i*W+W/2+30,j*H+H/2);x.stroke()}}return c.toDataURL('image/jpeg',.9)}
window.fertig=1</script>`
const srv = http.createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0])
  if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(seite) }
  if (u === '/roh') { r.writeHead(200); return r.end(roh) }
  const f = u.startsWith('/n/') ? path.join(N, u.slice(3)) : u.startsWith('/m/') ? path.join(M, u.slice(3)) : u.startsWith('/t/') ? path.join(M, '../Texturen', u.slice(3)) : ''
  if (!f || !fs.existsSync(f)) { r.writeHead(404); return r.end() }
  r.writeHead(200, { 'content-type': f.endsWith('js') ? 'text/javascript' : 'application/octet-stream' }); r.end(fs.readFileSync(f))
}).listen(PORT)
;(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage()
  p.on('pageerror', e => console.log('FEHLER', e.message)); p.on('console', m => m.type() === 'error' && !/404/.test(m.text()) && console.log(m.text()))
  await p.goto('http://localhost:' + PORT); await p.waitForFunction('window.fertig', null, { timeout: 60000 })
  const D = JSON.parse(fs.readFileSync(lagen)), wl = waffen ? waffen.split(',') : Object.keys(D), sz = (szenen || 'huefte,visier').split(',')
  const u = await p.evaluate(([D, s, w, x]) => window.tafel(D, s, w, x), [D, sz, wl, !!schalter('seite')])
  fs.writeFileSync(ziel, Buffer.from(u.split(',')[1], 'base64')); await b.close(); srv.close()
})().catch(e => { console.log(e.message); process.exit(1) })
