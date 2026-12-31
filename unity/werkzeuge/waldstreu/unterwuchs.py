# Malt das Bild für den Unterwuchs im Wald (Motocross): Heidelbeere mit und ohne Beeren | Jungfichte, Stein, Pilzhüte, Pilzstiel, Astrinde | Sauerklee von oben. Alles selbst gezeichnet, keine fremde Vorlage.
# Aufruf: python3 unity/werkzeuge/waldstreu/unterwuchs.py [ordner]. Felder in Laufzeit/Unterwuchs.cs
import numpy as np, os, sys
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter as G
rng=np.random.default_rng(11); N=512; S=3; M=N*S
A=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../GameCreationHub/Assets/Spiele/motocross/Material/Modelle/unterwuchs/textures/'); Z=(sys.argv[1]+'/') if len(sys.argv)>1 else A; os.makedirs(Z,exist_ok=True)
def leer(w=M,h=M): return Image.new('RGBA',(w,h),(0,0,0,0)),Image.new('L',(w,h),0)
def farbe(f,k): return tuple(int(min(255,max(0,v*k))) for v in f)+(255,)
def blatt(b,h,x,y,w,l,br,f,hoch,rippe=True):
    # Eiförmiges Blatt ab dem Stiel, eine Hälfte heller: So liest man die Falte auch ohne Normale
    t=np.linspace(0,1,9); r=br*np.sin(np.pi*t**.8)**.8; c,s=np.cos(w),np.sin(w); o=[(x+c*l*u-s*q,y+s*l*u+c*q) for u,q in zip(t,r)]; u_=[(x+c*l*u+s*q,y+s*l*u-c*q) for u,q in zip(t,r)]
    d=ImageDraw.Draw(b); d.polygon(o+u_[::-1],fill=farbe(f,.84)); d.polygon(o+[(x+c*l*u,y+s*l*u) for u in t[::-1]],fill=farbe(f,1.08))
    if rippe: d.line([(x,y),(x+c*l*.92,y+s*l*.92)],fill=farbe(f,1.35),width=max(2,int(l*.035)))
    ImageDraw.Draw(h).polygon(o+u_[::-1],fill=int(hoch))
GRUEN=[(72,96,37),(64,88,35),(83,105,41),(90,109,43),(57,80,35),(103,109,45),(116,80,43)]; WIE=[.24,.22,.20,.14,.14,.05,.01]
def heidelbeere(beeren,saat):
    global rng; rng=np.random.default_rng(saat); b,h=leer(); d=ImageDraw.Draw(b); lagen=[]
    # Kantige grüne Triebe aus einem Fuß, oben buschig verzweigt
    def trieb(x,y,w,l,tiefe,dick):
        n=7; p=[(x,y)]; ws=[w]
        for k in range(n): w+=rng.normal(0,.13)+(-1.571-w)*.05; x+=np.cos(w)*l/n; y+=np.sin(w)*l/n; p.append((x,y)); ws.append(w)
        d.line(p,fill=farbe((74,72,38) if tiefe else (82,62,40),rng.uniform(.8,1.1)),width=int(dick),joint='curve'); ImageDraw.Draw(h).line(p,fill=90,width=int(dick))
        for k in range(1,n+1):
            if tiefe<2 and k>=2 and rng.random()<(.82 if tiefe==0 else .55): trieb(*p[k],ws[k]+rng.choice([-1,1])*rng.uniform(.45,.95),l*rng.uniform(.36,.56),tiefe+1,dick*.66)
            if tiefe or k>4:
                for j in range(2): lagen.append((p[k][0]+rng.normal(0,5),p[k][1]+rng.normal(0,5),ws[k]+(1 if (j+k)%2 else -1)*rng.uniform(.4,1.15)))
    for k in range(9): trieb(M*.5+rng.normal(0,M*.035),M*.995,-1.571+(k-4)*.17+rng.normal(0,.07),M*rng.uniform(.46,.60)*(1-.045*abs(k-4)),0,11)
    lagen.sort(key=lambda q:rng.random()); z=len(lagen)
    for i,(x,y,w) in enumerate(lagen):
        l=rng.uniform(40,64); f=GRUEN[rng.choice(7,p=WIE)]; k=(.50+.55*i/z)*(.72+.38*(1-y/M))*rng.uniform(.88,1.12); blatt(b,h,x,y,w,l,l*rng.uniform(.26,.34),np.array(f)*k,110+140*i/z)
        if beeren and i>z*.55 and rng.random()<.075:
            r=rng.uniform(13,17); by=y+12; d.ellipse([x-r,by-r,x+r,by+r],fill=(34,38,62,255)); d.ellipse([x-r*.6,by-r*.7,x+r*.3,by+r*.1],fill=(70,80,112,255)); d.ellipse([x-r*.25,by+r*.35,x+r*.35,by+r*.85],fill=(22,24,40,255)); ImageDraw.Draw(h).ellipse([x-r,by-r,x+r,by+r],fill=255)
    # Was über das Feld hinausragt, läuft aus statt mit einer geraden Kante zu enden
    a=np.asarray(b).copy(); yy,xx=np.mgrid[0:M,0:M]/M; weg=np.minimum(np.minimum(xx,1-xx),yy)<.012+.02*np.abs(np.sin(xx*37)*np.sin(yy*41)); a[weg,3]=0; return Image.fromarray(a),h
def fichte():
    # Sämling, zwei bis vier Jahre alt: Quirle von Zweigen mit Nadeln, Spitze heller
    b,h=leer(M//2,M); W=M//2; d=ImageDraw.Draw(b); e=ImageDraw.Draw(h); d.line([(W/2,M),(W/2+6,M*.05)],fill=(74,56,40,255),width=13)
    def zweig(x,y,w,l,k):
        n=max(4,int(l/9)); haeng=.35/n
        for i in range(n):
            t=i/n; w2=w+haeng*i*np.sign(np.cos(w)); x+=np.cos(w2)*l/n; y+=np.sin(w2)*l/n
            for j in range(5):
                a=w2+rng.uniform(-1.15,1.15); q=rng.uniform(20,34)*(1-.35*t); f=np.array([(46,66,34),(56,78,38),(40,58,32),(72,92,44)][rng.integers(4)])*k*(1+.35*t)*rng.uniform(.8,1.15); d.line([x,y,x+np.cos(a)*q,y+np.sin(a)*q],fill=farbe(f,1),width=5); e.line([x,y,x+np.cos(a)*q,y+np.sin(a)*q],fill=int(120+110*k*.8*rng.random()),width=5)
    for s in range(25):
        t=min(1,(s+rng.uniform(-.25,.25))/24); t=max(0,t); y=M*(.95-.88*t); l=(W*.47*(1-t)**.8+20)*(1 if s%2==0 else rng.uniform(.45,.75))
        for k in range(6):
            a=(k+rng.random())/6*np.pi*2; c=np.cos(a); w=(-.16-.55*t)+rng.normal(0,.08); zweig(W/2,y+rng.normal(0,12),w if c>0 else np.pi-w,l*(.35+.65*abs(c)),.62+.42*(np.sin(a)*.5+.5))
    zweig(W/2+4,M*.09,-1.571,M*.07,1.25); return b,h
def rausch(h,w,*s):
    o=0
    for k in s: a=G(rng.normal(size=(h,w)),k,mode='wrap'); o=o+a/a.std()
    return o/len(s)
def stein(n):
    g=rausch(n,n,3,9,26); f=rausch(n,n,1.2); k=np.clip(.5+.17*g+.08*f,0,1)[...,None]; o=np.array([48,45,40])*(1-k)+np.array([112,107,96])*k; fl=np.clip((rausch(n,n,7,18)-.55)*2.2,0,1)[...,None]; o=o*(1-fl)+np.array([62,72,34])*(.7+.5*k)*fl; return o,110+45*g+20*f
def hut(n,rot):
    yy,xx=np.mgrid[0:n,0:n]/n-.5; r=np.hypot(xx,yy)*2; g=rausch(n,n,4,14)
    o=(np.array([150,34,20]) if rot else np.array([112,70,36]))*(1.16-.42*np.clip(r,0,1.1)[...,None]**2+.06*g[...,None]); hh=130+10*g
    if rot:
        for i in range(70):
            x,y=rng.uniform(-.48,.48,2); q=rng.uniform(.016,.040)*(1.2-np.hypot(x,y)); m=np.clip(((q*(1+.25*g)-np.hypot(xx-x,yy-y))*n/3),0,1); o=o*(1-m[...,None])+np.array([214,204,180])*m[...,None]; hh=hh+60*m
    return o,hh
def stiel(n): g=rausch(n,n,1.5,8); s=G(rng.normal(size=(1,n)).repeat(n,0),(0,2)); s=s/s.std()+.3*rausch(n,n,.8); yy=np.mgrid[0:n,0:n][0]/n; return np.array([196,182,150])*(.78+.10*s+.05*g-.25*yy**3)[...,None],130+30*s
def klee():
    b,h=leer(); z=430
    for i in range(z):
        while 1:
            x,y=rng.normal(.5,.21,2)
            if (x-.5)**2+(y-.5)**2<.46**2: break
        w0=rng.random()*6.283; l=rng.uniform(26,44); k=.45+.60*i/z; f=np.array([(70,104,36),(60,92,34),(84,112,44)][rng.integers(3)])*k*rng.uniform(.88,1.1)
        for j in range(3):
            w=w0+j*2.094; c,s=np.cos(w),np.sin(w); q=[(0,0),(.45,.42),(.86,.52),(1.02,.26),(.86,0),(1.02,-.26),(.86,-.52),(.45,-.42)]; p=[(x*M+l*(c*u-s*v),y*M+l*(s*u+c*v)) for u,v in q]; ImageDraw.Draw(b).polygon(p,fill=farbe(f,1)); ImageDraw.Draw(b).line([p[0],p[4]],fill=farbe(f,1.3),width=2); ImageDraw.Draw(h).polygon(p,fill=int(100+140*i/z))
        if i>z*.6 and rng.random()<.05:
            for j in range(5): w=w0+j*1.2566; xx,yy=x*M+np.cos(w)*13,y*M+np.sin(w)*13; ImageDraw.Draw(b).ellipse([xx-10,yy-10,xx+10,yy+10],fill=(206,200,200,255))
    return b,h
def rand(b,w,h):
    # Farbe über den Rand hinaus ziehen, sonst heller oder schwarzer Saum in den kleinen Stufen
    b=np.asarray(b).astype(float); al=b[...,3:]/255; voll=b[...,:3]*al; mit=voll.sum((0,1))/al.sum(); o=mit
    for s in (40,8,2): g=G(al[...,0],s)[...,None]; q=np.dstack([G(voll[...,c],s) for c in range(3)])/np.maximum(g,1e-4); t=np.clip(g*8,0,1); o=o*(1-t)+q*t
    f=np.where(al>.5,b[...,:3],o); r=lambda a,m: np.asarray(Image.fromarray(a.clip(0,255).astype('u1')).resize((w,h),m)); return np.dstack([r(f,Image.BOX),r(al[...,0]*255,Image.BOX)]).astype(float)
F=np.full((2*N,2*N,4),255.); H=np.zeros((2*N,2*N)); klein=lambda h,w,hh: np.asarray(h.resize((w,hh),Image.BOX)).astype(float)
for (b,h),x,y,w,hh in ((heidelbeere(False,3),0,0,N,N),(heidelbeere(True,5),N,0,N,N),(fichte(),0,N,N//2,N),(klee(),N,N,N,N)): F[y:y+hh,x:x+w]=rand(b,w,hh); H[y:y+hh,x:x+w]=klein(h,w,hh)
rng=np.random.default_rng(23); n=N//2; q=n//2; ri=np.asarray(Image.open(A+'../../fichten/textures/fichte_rinde_diff_2k.jpg').convert('RGB').resize((M,M)).crop((0,0,q,q))).astype(float)
for (o,h),x,y in ((stein(n),n,N),(hut(q,True),n,N+n),(hut(q,False),n+q,N+n),(stiel(q),n,N+n+q),((ri*np.array([.92,.86,.78]),ri.mean(2)*1.3),n+q,N+n+q)): F[y:y+len(o),x:x+len(o),:3]=o; H[y:y+len(o),x:x+len(o)]=h
Image.fromarray(F.clip(0,255).astype('u1')).save(Z+'unterwuchs_farbe_1k.png',optimize=True)
hs=G(H/255,.6); gy,gx=np.gradient(hs); nn=np.dstack([-gx*3,gy*3,np.ones_like(gx)]); nn/=np.linalg.norm(nn,axis=2,keepdims=True); Image.fromarray(((nn*.5+.5)*255).astype('u1')).save(Z+'unterwuchs_nor_gl_1k.jpg',quality=88)
ao=120+135*np.clip(H/210,0,1); Image.fromarray(np.dstack([ao,np.full_like(ao,215),np.zeros_like(ao)]).clip(0,255).astype('u1')).save(Z+'unterwuchs_arm_1k.jpg',quality=85)
if len(sys.argv)>1: Image.fromarray(np.where(F[...,3:]>102,F[...,:3],70).astype('u1')).save(Z+'schau.jpg')
for name,x,y,w,hh in (('Heidelbeere',0,0,N,N),('Beeren',N,0,N,N),('Fichte',0,N,n,N),('Klee',N,N,N,N)): f=F[y:y+hh,x:x+w]; m=f[...,3]>102; print(name,'Deckung %.2f'%m.mean(),((f[...,:3][m]/255)**2.2).mean(0).round(3))
