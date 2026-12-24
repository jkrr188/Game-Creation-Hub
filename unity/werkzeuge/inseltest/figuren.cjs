// Infizierte ansehen: node figuren.cjs <posen.json|-> <zielordner> [reihe …] [--nah] [--winkel=grad] [--stufe=0..2] [--nacht]
// „-“ = Ruhelage aller neun Varianten. Braucht playwright (global) und three (nicht mehr dabei: `npm i --no-save three@0.187.0`)
const { chromium } = require(process.env.PLAYWRIGHT || '/opt/node22/lib/node_modules/playwright'), http = require('http'), fs = require('fs'), path = require('path')
const M = path.resolve(__dirname, '../../GameCreationHub/Assets/Basis/Figuren/Modelle/Infizierte'), N = process.env.THREE || '/home/user/Game-Creation-Hub/node_modules', PORT = +(process.env.PORT || 8171)
const [posen, ziel, ...rest] = process.argv.slice(2), zahl = (n, v) => +(rest.find((a) => a.startsWith(`--${n}=`))?.split('=')[1] ?? v)
const T = ['infiziert', 'laeufer', 'brocken'], P = posen === '-' ? { ruhe: T.flatMap((t, i) => [0, 1, 2].map((v) => ({ typ: t, v, x: (i * 3 + v - 4) * 1.25 }))) } : JSON.parse(fs.readFileSync(posen))
const reihen = rest.filter((a) => !a.startsWith('--')); if (!reihen.length) reihen.push(...Object.keys(P))
const NAMEN = ['becken', 'bauch', 'brust', 'hals', 'kopf', 'schulterL', 'oberarmL', 'unterarmL', 'handL', 'schulterR', 'oberarmR', 'unterarmR', 'handR', 'oberschenkelL', 'unterschenkelL', 'fussL', 'zehenL', 'oberschenkelR', 'unterschenkelR', 'fussR', 'zehenR']
const seite = `<body style="margin:0"><script type="importmap">{"imports":{"three":"/n/three/build/three.module.js","three/addons/":"/n/three/examples/jsm/"}}</script><script type="module">
import * as T from 'three';import{GLTFLoader}from'three/addons/loaders/GLTFLoader.js';import{RoomEnvironment}from'three/addons/environments/RoomEnvironment.js';import{clone}from'three/addons/utils/SkeletonUtils.js'
const R=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});R.setSize(1700,640);document.body.append(R.domElement);R.toneMapping=T.ACESFilmicToneMapping;R.shadowMap.enabled=true
const S=new T.Scene();S.environment=new T.PMREMGenerator(R).fromScene(new RoomEnvironment()).texture
const so=new T.DirectionalLight(0xffffff,3);so.castShadow=true;so.shadow.mapSize.set(4096,4096);const c=so.shadow.camera;c.left=c.bottom=-8;c.right=c.top=8;so.shadow.normalBias=.012;S.add(so)
const bo=new T.Mesh(new T.PlaneGeometry(200,200),new T.MeshStandardMaterial({color:0x4c4a40,roughness:.95}));bo.rotation.x=-Math.PI/2;bo.receiveShadow=true;S.add(bo);const git=new T.GridHelper(20,40,0x444444,0x44423b);git.position.y=.002;S.add(git)
const nacht=${rest.includes('--nacht')};S.background=new T.Color(nacht?0x0d1620:0x8f979e);S.environmentIntensity=nacht?.10:.5;so.color.set(nacht?0x9fb9e0:0xffe2bd);so.intensity=nacht?.9:3;so.position.set(4,7,nacht?-6:6);if(nacht)S.fog=new T.FogExp2(0x101b26,.03)
const L=new T.TextureLoader(),lad=async(n,lin)=>{const t=await L.loadAsync('/m/'+n+'.jpg');t.flipY=false;t.anisotropy=8;if(!lin)t.colorSpace=T.SRGBColorSpace;return t}
const G={};for(const t of ${JSON.stringify(T)}){const g=(await new GLTFLoader().loadAsync('/m/'+t+'.glb')).scene;const n=await lad(t+'_normal',1),o=await lad(t+'_orm',1),e=await lad(t+'_leucht');const mat=[];for(const v of 'abc')mat.push(new T.MeshStandardMaterial({map:await lad(t+'_'+v+'_farbe'),normalMap:n,roughnessMap:o,roughness:1,metalness:0,emissiveMap:e,emissive:new T.Color(1,1,1),emissiveIntensity:nacht?2:.6}));G[t]={g,mat}}
const NAMEN=${JSON.stringify(NAMEN)};let W=new T.Group();S.add(W)
window.zeig=(l,O)=>{S.remove(W);W=new T.Group();S.add(W);for(const p of l){const g=new T.Group();g.position.set(p.x,0,p.z||0);g.rotation.y=(O.winkel+(p.dreh||0))*Math.PI/180;W.add(g);const f=clone(G[p.typ].g);g.add(f);f.traverse(o=>{if(o.isMesh){o.castShadow=o.receiveShadow=true;o.frustumCulled=false;o.material=G[p.typ].mat[p.v||0]}});for(let s=0;s<3;s++){const q=f.getObjectByName(p.typ+'_'+s);if(q)q.visible=s===O.stufe}
if(p.k){const B=NAMEN.map(n=>f.getObjectByName(n));p.k.forEach((v,i)=>{const b=B[i];f.attach(b);b.position.set(v[0],v[1],v[2]);b.quaternion.set(v[3],v[4],v[5],v[6])})}}
const n=l.length,cam=new T.PerspectiveCamera(O.nah?15:22,1700/640,.05,100);cam.position.set(O.nah?-2.4:0,O.nah?1.6:1.3,O.nah?6:Math.max(8,n*1.18));cam.lookAt(O.nah?-2.4:0,O.nah?1.45:.92,0);R.render(S,cam)};window.fertig=1</script>`
const srv = http.createServer((q, r) => { const u = decodeURIComponent(q.url); if (u === '/') { r.writeHead(200, { 'content-type': 'text/html' }); return r.end(seite) } const f = u.startsWith('/n/') ? path.join(N, u.slice(3)) : u.startsWith('/m/') ? path.join(M, u.slice(3)) : ''; if (!f || !fs.existsSync(f)) { r.writeHead(404); return r.end() } r.writeHead(200, { 'content-type': f.endsWith('js') ? 'text/javascript' : 'application/octet-stream' }); r.end(fs.readFileSync(f)) }).listen(PORT)
;(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), p = await b.newPage({ viewport: { width: 1700, height: 640 } })
  p.on('pageerror', (e) => console.log('FEHLER', e.message)); await p.goto('http://localhost:' + PORT); await p.waitForFunction('window.fertig', null, { timeout: 150000 })
  for (const n of reihen) { await p.evaluate(([l, O]) => window.zeig(l, O), [P[n], { winkel: zahl('winkel', 25), nah: rest.includes('--nah'), stufe: zahl('stufe', 0) }]); await p.screenshot({ path: `${ziel}/${n}${rest.includes('--nah') ? '-nah' : ''}.png` }) }
  await b.close(); srv.close()
})().catch((e) => { console.log(e.message); process.exit(1) })
