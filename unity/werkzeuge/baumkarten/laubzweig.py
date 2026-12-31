# Malt die Zweigbilder der Laubbäume (Motocross): 8 Zweige, oben kleines helles Laub, unten rundes. Aufruf: python3 unity/werkzeuge/baumkarten/laubzweig.py
import numpy as np, os
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter as G
rng=np.random.default_rng(5); B,H,S=256,512,3
Z=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../GameCreationHub/Assets/Spiele/motocross/Material/Modelle/laubzweig/textures/'); os.makedirs(Z,exist_ok=True)
def zweig(hell):
    w0,h0=B*S*2,H*S; b=Image.new('RGBA',(w0,h0),(0,0,0,0)); h=Image.new('L',(w0,h0),0); n=Image.new('RGB',(w0,h0),(128,128,255)); d,e,f=ImageDraw.Draw(b),ImageDraw.Draw(h),ImageDraw.Draw(n); blaetter=[]
    def ast(x,y,w,l,dick,tief):
        T=9; p=[(x,y)]
        for i in range(T):
            w+=rng.normal(0,.10)+(-.03*np.sin(w)); x+=np.sin(w)*l/T; y-=np.cos(w)*l/T; p.append((x,y)); t=(i+1)/T
            if tief<2 and i>=1 and i<T-1:
                for s in(-1,1): ast(x,y,w+s*rng.uniform(.6,1.0),l*(.42 if tief==0 else .38)*(1.12-.62*t)*rng.uniform(.85,1.2),dick*.5,tief+1)
            for s in(-1,1):
                if t>(.22 if tief<2 else 0): blaetter.append((x+rng.normal(0,3),y+rng.normal(0,3),w+s*rng.uniform(.5,1.25),tief))
        blaetter.append((x,y,w,tief)); d.line(p,fill=(74,60,42,255),width=max(2,int(dick)),joint='curve'); e.line(p,fill=120,width=max(2,int(dick)))
    # Fünf Triebe aus einem Ansatz, ungleich lang: breites, zerrissenes Büschel. Ein einzelner Mitteltrieb sah auf der Karte aus wie eine Riesenfeder
    for k in rng.permutation(5): ast(w0/2+(k-2)*w0*.012,h0*.995,(k-2)*.21+rng.normal(0,.07),h0*(.86-.11*abs(k-2))*rng.uniform(.72,1.08),6,1)
    rng.shuffle(blaetter); gr=(15.5 if hell else 21)*S/2*1.18
    for i,(x,y,w,t) in enumerate(blaetter):
        g=gr*rng.uniform(.7,1.2); tiefe=i/len(blaetter); br=(.34 if hell else .40)*rng.uniform(.55,1.1); a=np.linspace(0,1,8); prof=np.sin(np.pi*a**.8)**.85*br*g
        l=[(a_*2*g,q) for a_,q in zip(a,prof)]; r=[(a_*2*g,-q) for a_,q in zip(a,prof)][::-1]; c,s=np.cos(w-np.pi/2),np.sin(w-np.pi/2); o=lambda P:[(x+c*u-s*v,y+s*u+c*v) for u,v in P]
        ton=np.array([[78,96,44],[66,86,40],[90,104,48],[72,92,50],[98,104,46]][rng.integers(5)])*(np.array([.98,1.03,1.04]) if hell else np.array([.92,.94,.96]))*(.60+.66*tiefe)*rng.uniform(.88,1.12)
        F=lambda k:tuple(int(min(255,q*k)) for q in ton)+(255,); d.polygon(o(l+r),fill=F(1)); d.polygon(o(l+[(0,0)]),fill=F(.86)); d.line(o([(0,0),(1.85*g,0)]),fill=F(1.28),width=2)
        e.polygon(o(l+r),fill=int(90+150*tiefe)); nx,ny=rng.normal(0,.30,2); f.polygon(o(l+r),fill=(int(128+90*nx),int(128+90*ny),225))
    # Ganzer Zweig ins Feld: seitlich um den Stiel, damit an den Rändern nichts abgeschnitten ist
    l,o_,r,_=b.getbbox(); q=min(w0/2,max(w0/2-l,r-w0/2)+4); k=(w0/2-q,max(0,o_-6),w0/2+q,h0*.97)
    return tuple(x.resize((B*S,H*S),Image.LANCZOS,box=k) for x in(b,h,n))
F=np.zeros((H*2,B*4,4)); Hh=np.zeros((H*2,B*4)); Nn=np.zeros((H*2,B*4,3))
for z in range(2):
    for i in range(4):
        b,h,n=zweig(z==0); al=np.asarray(b).astype(float); m=al[...,3:]/255; k=lambda q:q.reshape(H,S,B,S,-1).mean((1,3)); aa=k(m); c=k(al[...,:3]*m)/np.maximum(aa,1e-3); F[z*H:z*H+H,i*B:i*B+B]=np.dstack([c,aa*255]); Hh[z*H:z*H+H,i*B:i*B+B]=k(np.asarray(h).astype(float)[...,None])[...,0]; Nn[z*H:z*H+H,i*B:i*B+B]=k(np.asarray(n).astype(float))
al=F[...,3]/255; mit=(F[...,:3]*al[...,None]).sum((0,1))/al.sum(); g=np.dstack([G(F[...,c]*al,4) for c in range(3)])/np.maximum(G(al,4),1e-3)[...,None]; fern=G(al,4)<.01; g[fern]=mit; F[...,:3]=np.where((al>.35)[...,None],F[...,:3],g)
Image.fromarray(F.clip(0,255).astype('u1')).save(Z+'laubzweig_farbe_1k.png',optimize=True)
Image.fromarray(Nn.clip(0,255).astype('u1')).save(Z+'laubzweig_nor_gl_1k.jpg',quality=88); ao=(120+135*np.clip(Hh/230,0,1)); Image.fromarray(np.dstack([ao,np.full_like(ao,190),np.zeros_like(ao)]).astype('u1')).save(Z+'laubzweig_arm_1k.jpg',quality=84)
print('Deckung',(al>.4).mean().round(2),'Farbe linear',((F[...,:3][al>.5]/255)**2.2).mean(0).round(3))
