# Malt das Bild für die Trockenvegetation der Roten Grube (Motocross): Zweig mit graugrünen Blättchen | halb dürrer Zweig || trockener Grasbüschel | Dickicht von oben, Streu am Fuß, dürrer Ast, Rinde. Alles selbst gezeichnet, keine fremde Vorlage.
# Aufruf: python3 unity/werkzeuge/waldstreu/trockenbusch.py [ordner]. Felder in Laufzeit/Trockenbusch.cs
import numpy as np, os, sys
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter as G
N=512; S=3; M=N*S; rng=np.random.default_rng(7)
A=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../GameCreationHub/Assets/Spiele/motocross/Material/Modelle/trockenbusch/textures/'); Z=(sys.argv[1]+'/') if len(sys.argv)>1 else A; os.makedirs(Z,exist_ok=True)
GRUEN=np.array([(114,109,82),(104,101,74),(126,118,90),(94,91,68),(134,119,86)],float); STROH=np.array([(152,126,84),(136,110,72),(168,142,98),(122,94,62),(116,104,70)],float); HOLZ=np.array([(84,66,50),(98,80,62),(70,54,42),(112,96,78)],float)
def leer(w=M,h=M): return Image.new('RGBA',(w,h),(0,0,0,0)),Image.new('L',(w,h),0)
def farbe(f,k=1): return tuple(int(min(255,max(0,v*k))) for v in f)+(255,)
def aus(f,k=1): return farbe(f[rng.integers(len(f))],k)
def strich(b,h,p,f,w,hoch): ImageDraw.Draw(b).line(p,fill=f,width=max(2,int(w)),joint='curve'); ImageDraw.Draw(h).line(p,fill=int(hoch),width=max(2,int(w)))
def blatt(b,h,x,y,w,l,f,hoch):
    c,s=np.cos(w),np.sin(w); q=[(0,0),(.3,.19),(.65,.17),(1,0),(.65,-.17),(.3,-.19)]; p=[(x+l*(c*u-s*v),y+l*(s*u+c*v)) for u,v in q]; ImageDraw.Draw(b).polygon(p,fill=f); ImageDraw.Draw(b).polygon([p[0],p[1],p[2],p[3]],fill=farbe(f[:3],1.16)); ImageDraw.Draw(h).polygon(p,fill=int(hoch))
def zweig(duerr,saat):
    # Sparriger Trieb aus einem Fuß unten in der Mitte, dicht verzweigt, winzige Blätter: Buschwerk, wie es auf Abraum steht
    global rng; rng=np.random.default_rng(saat); b,h=leer(); blaetter=[]; triebe=[]
    def trieb(x,y,w,l,tiefe,dick):
        n=6; p=[(x,y)]
        for k in range(n): w+=rng.normal(0,.20)+(.05 if tiefe==0 else 0)*(-1.571-w); x+=np.cos(w)*l/n; y+=np.sin(w)*l/n; p.append((x,y))
        triebe.append((tiefe,p,dick))
        for k in range(1,n+1):
            if tiefe<3 and k>1 and rng.random()<(.95,.80,.45)[tiefe]: trieb(*p[k],w+rng.choice([-1,1])*rng.uniform(.45,1.1),l*rng.uniform(.38,.60),tiefe+1,dick*.62)
            if tiefe>0:
                for j in range(3 if tiefe>1 else 2): blaetter.append((p[k][0]+rng.normal(0,9),p[k][1]+rng.normal(0,9),w+rng.uniform(-1.5,1.5)))
    for k in range(7): trieb(M*.5+rng.normal(0,M*.02),M*.995,-1.571+(k-3)*.21+rng.normal(0,.06),M*rng.uniform(.50,.64)*(1-.05*abs(k-3)),0,13)
    for t,p,d in sorted(triebe,key=lambda q:-q[0]): strich(b,h,p,aus(HOLZ,rng.uniform(.75,1.15)),d,110-10*t)
    rng.shuffle(blaetter); blaetter=blaetter[:int(len(blaetter)*(.40 if duerr else 1))]; z=len(blaetter)
    for i,(x,y,w) in enumerate(blaetter):
        l=rng.uniform(24,44); stroh=rng.random()<(.76 if duerr else .26); blatt(b,h,x,y,w,l,aus(STROH if stroh else GRUEN,(.52+.55*i/z)*(.66+.44*(1-y/M))*rng.uniform(.88,1.12)),110+140*i/z)
    a=np.asarray(b).copy(); yy,xx=np.mgrid[0:M,0:M]/M; weg=np.minimum(np.minimum(xx,1-xx),yy)<.012+.02*np.abs(np.sin(xx*37)*np.sin(yy*41)); a[weg,3]=0; return Image.fromarray(a),h
def gras():
    b,h=leer(); z=210
    for i in range(z):
        t=i/z; x=M*.5+rng.normal(0,M*.045); y=M; w=-1.571+rng.normal(0,.36); l=M*rng.uniform(.45,.93)*(1-.45*min(1,abs(w+1.571))); kr=rng.normal(0,.10)+.16*(w+1.571); f=STROH[rng.integers(5)]*(.70+.48*t)*rng.uniform(.88,1.1); p=[(x,y)]; ws=[]
        for k in range(9): w+=kr; x+=np.cos(w)*l/9; y+=np.sin(w)*l/9; p.append((x,y)); ws.append(w)
        for k in range(9): strich(b,h,p[k:k+2],farbe(f,.72+.05*k),9*(1-k/11),100+130*t)
        if rng.random()<.22:
            for k in range(11): q=k/10; X=p[7][0]*(1-q)+p[9][0]*q; Y=p[7][1]*(1-q)+p[9][1]*q; blatt(b,h,X,Y,ws[8]+rng.choice([-1,1])*.4,22,farbe(f,1.05),220)
    a=np.asarray(b).copy(); a[:,:12,3]=0; a[:,-12:,3]=0; return Image.fromarray(a),h
def dickicht():
    # Kuppe von oben: überall Blättchen und Zweigspitzen, außen ausgefranst, in den Lücken dunkel
    b,h=leer(M//2,M//2); W=M//2; d=ImageDraw.Draw(b); r=W*.36; d.ellipse([W/2-r,W/2-r,W/2+r,W/2+r],fill=(58,48,35,255))
    for i in range(170): w=rng.random()*6.283; a=rng.uniform(.02,.25)*W; l=rng.uniform(.10,.23)*W; x,y=W/2+np.cos(w)*a,W/2+np.sin(w)*a; w+=rng.normal(0,.4); strich(b,h,[(x,y),(x+np.cos(w)*l,y+np.sin(w)*l)],aus(HOLZ,rng.uniform(.6,1.05)),5,70)
    z=2300
    for i in range(z):
        w=rng.random()*6.283; a=W*.47*np.sqrt(rng.random())*(1-.12*np.sin(w*5+1)-.09*np.sin(w*11)); x,y=W/2+np.cos(w)*a,W/2+np.sin(w)*a; k=.52+.56*i/z; blatt(b,h,x,y,w+rng.normal(0,1),rng.uniform(17,31),aus(STROH if rng.random()<.30 else GRUEN,k*rng.uniform(.85,1.12)),60+190*i/z)
    return b,h
def streu():
    b,h=leer(M//2,M//2); W=M//2
    for i in range(1500):
        w=rng.random()*6.283; a=W*.46*rng.random()**.62; x,y=W/2+np.cos(w)*a,W/2+np.sin(w)*a; q=rng.random()*6.283
        if i%3: blatt(b,h,x,y,q,rng.uniform(20,36),aus(STROH,rng.uniform(.38,.74)),rng.uniform(60,200))
        else: l=rng.uniform(30,90); strich(b,h,[(x,y),(x+np.cos(q)*l,y+np.sin(q)*l)],aus(HOLZ,rng.uniform(.5,.95)),4,120)
    return b,h
def ast():
    # Kahler, silbrig verwitterter Zweig: liegt oder steckt schräg im Boden
    b,h=leer(M//2,M//2); W=M//2
    def t(x,y,w,l,tiefe,dick):
        for k in range(6):
            w+=rng.normal(0,.17); X,Y=x+np.cos(w)*l/6,y+np.sin(w)*l/6; f=np.array((132,116,98))*rng.uniform(.8,1.12); strich(b,h,[(x,y),(X,Y)],farbe(f,.72),dick*(1-k/12),120); strich(b,h,[(x-dick*.15,y),(X-dick*.15,Y)],farbe(f,1.1),dick*.45*(1-k/12),190); x,y=X,Y
            if tiefe<3 and k>0 and rng.random()<.78: t(x,y,w+rng.choice([-1,1])*rng.uniform(.4,1),l*rng.uniform(.35,.6),tiefe+1,dick*.6)
    for k in range(3): t(W*.5+(k-1)*8,W*.99,-1.571+(k-1)*.38,W*rng.uniform(.58,.72),0,14)
    a=np.asarray(b).copy(); a[:, :6,3]=0; a[:,-6:,3]=0; a[:6,:,3]=0; return Image.fromarray(a),h
def rand(b,w,h):
    b=np.asarray(b).astype(float); al=b[...,3:]/255; voll=b[...,:3]*al; mit=voll.sum((0,1))/al.sum(); o=mit
    for s in (40,8,2): g=G(al[...,0],s)[...,None]; q=np.dstack([G(voll[...,c],s) for c in range(3)])/np.maximum(g,1e-4); t=np.clip(g*8,0,1); o=o*(1-t)+q*t
    f=np.where(al>.5,b[...,:3],o); r=lambda a,m: np.asarray(Image.fromarray(a.clip(0,255).astype('u1')).resize((w,h),m)); return np.dstack([r(f,Image.BOX),r(al[...,0]*255,Image.BOX)]).astype(float)
F=np.full((2*N,2*N,4),255.); H=np.zeros((2*N,2*N)); n=N//2; klein=lambda h,w,hh: np.asarray(h.resize((w,hh),Image.BOX)).astype(float)
for (b,h),x,y,w,hh in ((zweig(False,3),0,0,N,N),(zweig(True,5),N,0,N,N),(gras(),0,N,N,N),(dickicht(),N,N,n,n),(streu(),N+n,N,n,n),(ast(),N,N+n,n,n)): F[y:y+hh,x:x+w]=rand(b,w,hh); H[y:y+hh,x:x+w]=klein(h,w,hh)
g=G(rng.normal(size=(n,n)),(22,1.2),mode='wrap'); g/=g.std(); q=G(rng.normal(size=(n,n)),3,mode='wrap'); q/=q.std(); k=np.clip(.5+.20*g+.08*q,0,1)[...,None]; F[N+n:,N+n:,:3]=np.array([92,79,65])*(1-k)+np.array([176,160,138])*k; H[N+n:,N+n:]=120+50*g
Image.fromarray(F.clip(0,255).astype('u1')).save(Z+'trockenbusch_farbe_1k.png',optimize=True)
hs=G(H/255,.6); gy,gx=np.gradient(hs); nn=np.dstack([-gx*3,gy*3,np.ones_like(gx)]); nn/=np.linalg.norm(nn,axis=2,keepdims=True); Image.fromarray(((nn*.5+.5)*255).astype('u1')).save(Z+'trockenbusch_nor_gl_1k.jpg',quality=88)
ao=120+135*np.clip(H/210,0,1); Image.fromarray(np.dstack([ao,np.full_like(ao,225),np.zeros_like(ao)]).clip(0,255).astype('u1')).save(Z+'trockenbusch_arm_1k.jpg',quality=85)
if len(sys.argv)>1: Image.fromarray(np.where(F[...,3:]>102,F[...,:3],(120,70,50)).astype('u1')).save(Z+'schau.jpg')
for name,x,y,w,hh in (('Zweig',0,0,N,N),('Dürr',N,0,N,N),('Gras',0,N,N,N),('Dickicht',N,N,n,n),('Streu',N+n,N,n,n),('Ast',N,N+n,n,n)): f=F[y:y+hh,x:x+w]; m=f[...,3]>102; print(name,'Deckung %.2f'%m.mean(),((f[...,:3][m]/255)**2.2).mean(0).round(3))
