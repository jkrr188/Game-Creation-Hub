# Malt das Bild für den Waldboden (Motocross): Nadeln, Laub, Zapfen | Zweig über Wurzelrinde, Moospolster. Aufruf: python3 unity/werkzeuge/waldstreu/bild.py
import numpy as np, os
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter as G
rng=np.random.default_rng(7); N=512; S=2; M=N*S
A=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../GameCreationHub/Assets/Spiele/motocross/Material/Modelle/'); Z=A+'waldstreu/textures/'; os.makedirs(Z,exist_ok=True)
R=A+'fichten/textures/fichte_rinde_diff_2k.jpg'
def leer(): return Image.new('RGBA',(M,M),(0,0,0,0)),Image.new('L',(M,M),0)
def ort(streu=.21):
    while 1:
        x,y=rng.normal(.5,streu,2)
        if (x-.5)**2+(y-.5)**2<.47**2: return x*M,y*M
def nadeln(b,h,zahl,streu=.2):
    d=ImageDraw.Draw(b);e=ImageDraw.Draw(h)
    for i in range(zahl):
        x,y=ort(streu); w=rng.random()*6.283; l=rng.uniform(14,30)*S/2; k=rng.uniform(.55,1.25); c=np.array([[112,72,40],[134,92,52],[88,56,34],[104,86,46]][rng.integers(4)])*k
        dx,dy=np.cos(w)*l,np.sin(w)*l; d.line([x-dx,y-dy,x+dx,y+dy],fill=tuple(int(min(255,v)) for v in c)+(255,),width=int(rng.integers(3,5))); e.line([x-dx,y-dy,x+dx,y+dy],fill=int(90+110*i/zahl),width=3)
def blaetter(b,h,zahl):
    for i in range(zahl):
        x,y=ort(.2); g=rng.uniform(24,44)*S/2; t=np.linspace(0,np.pi,9); br=rng.uniform(.34,.5); p=[(-g*np.cos(a),g*br*np.sin(a)) for a in t]+[(g*np.cos(a),-g*br*np.sin(a)) for a in t]; w=rng.random()*6.283; c,s=np.cos(w),np.sin(w); q=[(x+c*u-s*v,y+s*u+c*v) for u,v in p]
        f=np.array([[128,84,42],[150,104,50],[96,62,38],[120,96,54],[92,88,44]][rng.integers(5)])*rng.uniform(.65,1.1); d=ImageDraw.Draw(b); d.polygon(q,fill=tuple(int(v) for v in f)+(255,)); d.line([q[0],q[9]],fill=tuple(int(v*.68) for v in f)+(255,),width=3); ImageDraw.Draw(h).polygon(q,fill=int(150+100*i/zahl))
def aeste(b,h,zahl):
    for i in range(zahl):
        x,y=ort(.16); w=rng.random()*6.283; l=rng.uniform(60,170)*S/2; p=[(x,y)]
        for k in range(5): w+=rng.normal(0,.22); p.append((p[-1][0]+np.cos(w)*l/5,p[-1][1]+np.sin(w)*l/5))
        k=rng.uniform(.7,1.2); br=int(rng.integers(5,11)); ImageDraw.Draw(b).line(p,fill=(int(94*k),int(74*k),int(56*k),255),width=br,joint='curve'); ImageDraw.Draw(h).line(p,fill=255,width=max(2,br-3))
def rausch(n,*s): 
    o=0
    for k in s: a=G(rng.normal(size=(n,n)),k,mode='wrap'); o=o+a/a.std()
    return o/len(s)
teile=[];hoehen=[]
b,h=leer(); nadeln(b,h,3400); aeste(b,h,5); nadeln(b,h,500,.24); teile.append(b);hoehen.append(h)
b,h=leer(); nadeln(b,h,1500); blaetter(b,h,95); aeste(b,h,4); nadeln(b,h,200,.22); teile.append(b);hoehen.append(h)
# Zapfenschuppen | Zweigrinde / Wurzelanlauf: oben Rinde, unten Moos
yy,xx=np.mgrid[0:M//2,0:M//2]/(M/2)
rei=14; v=yy*rei; ver=(np.floor(v)%2)*.5; u=(xx*9+ver)%1-.5; f=v%1; sch=np.clip(1-((u/.55)**2+((f-.2)/.95)**2),0,1)**.5
zap=np.stack([46+66*sch,32+44*sch,22+26*sch],2)
ri=Image.open(R).convert('RGB').resize((M,M)); ra=np.asarray(ri).astype(float)
zwe=ra[:M//2,:M//2]*np.array([.82,.80,.78])
moosr=rausch(M,2.2,6,16); def_=None
fein=G(np.random.default_rng(7).normal(size=(M,M)),1.1,mode='wrap'); fein/=fein.std(); mo=np.clip(.44+.26*moosr+.17*fein,0,1)[...,None]; moos=np.array([25,31,12])*(1-mo)+np.array([126,131,56])*mo
w=ra[:M//2,:].copy(); t=(np.arange(M//2)/(M/2))[:,None]; k=np.clip((t-.45+.14*rausch(M,10,24)[:M//2])/.22,0,1)[...,None]; w=w*(1-k)+moos[:M//2]*k
q=np.zeros((M,M,3)); q[:M//2,:M//2]=zap; q[:M//2,M//2:]=zwe; q[M//2:]=w
hq=np.zeros((M,M)); hq[:M//2,:M//2]=sch*200; hq[:M//2,M//2:]=zwe.mean(2); hq[M//2:]=w.mean(2)*1.2
teile.append(Image.fromarray(np.dstack([q,np.full((M,M),255)]).clip(0,255).astype('u1')));hoehen.append(Image.fromarray(hq.clip(0,255).astype('u1')))
yy,xx=np.mgrid[0:M,0:M]/M-.5; r=np.hypot(xx,yy)*2; a=(r+.07*rausch(M,14,40)+.05*rausch(M,3)<.86)
moos=moos*(1.12-.45*np.clip(r,0,1)[...,None]); teile.append(Image.fromarray(np.dstack([moos,a*255]).clip(0,255).astype('u1')));hoehen.append(Image.fromarray((128+34*moosr+26*fein).clip(0,255).astype('u1')))
F=np.zeros((2*N,2*N,4));H=np.zeros((2*N,2*N))
for i,(b,h) in enumerate(zip(teile,hoehen)):
    x,y=(i%2)*N,(i//2)*N; b=np.asarray(b).astype(float); al=b[...,3]/255
    # Farbe über den Rand hinaus ziehen, sonst heller Saum in den kleinen Stufen
    voll=b[...,:3]*al[...,None]; 
    for s in (3,12,60): 
        gw=G(al,s); gf=np.dstack([G(voll[...,c]*1.0,s) for c in range(3)])/np.maximum(gw,1e-4)[...,None]; leer_=al<.5; b[leer_&(gw>.01),:3]=gf[leer_&(gw>.01)] if s==3 else b[leer_&(gw>.01),:3]
    mit=(voll.sum((0,1))/al.sum()); g=G(al,3)[...,None]; b[...,:3]=np.where(al[...,None]>.5,b[...,:3],np.where(g>.02,b[...,:3],mit))
    F[y:y+N,x:x+N]=np.asarray(Image.fromarray(b.clip(0,255).astype('u1')).resize((N,N),Image.BOX)); H[y:y+N,x:x+N]=np.asarray(h.resize((N,N),Image.BOX))
F[:N,:,:3]*=np.array([1.0,1.10,1.28]); F[N:N+N//2,:N,:3]*=np.array([1,1.08,1.2]); F[N:,N:,:3]*=np.array([1,1.02,1.35]); F[N+N//2:,:N,:3]*=np.array([1,1.0,1.1])
Image.fromarray(F.clip(0,255).astype('u1')).save(Z+'waldstreu_farbe_1k.png',optimize=True)
hs=G(H/255,.7); gy,gx=np.gradient(hs); n=np.dstack([-gx*3.2,gy*3.2,np.ones_like(gx)]); n/=np.linalg.norm(n,axis=2,keepdims=True); Image.fromarray(((n*.5+.5)*255).astype('u1')).save(Z+'waldstreu_nor_gl_1k.jpg',quality=88)
ao=(150+105*np.clip(H/200,0,1)); Image.fromarray(np.dstack([ao,np.full_like(ao,225),np.zeros_like(ao)]).astype('u1')).save(Z+'waldstreu_arm_1k.jpg',quality=85)
