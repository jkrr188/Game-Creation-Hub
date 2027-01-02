"""Setzt Hand und Ärmel zusammen, malt die Bilder und schreibt fahrer_arme.glb. Bilder: Muster je Schnitt (Anteile R Haupt, G Akzent, B hell; A = Schatten/Staub), Teile, Normale, Maske.
Links ist das Spiegelbild, beide Arme teilen sich die Bilder"""
from orte import *
import sys, pickle, json, struct, numpy as np
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates, zoom
from scipy.spatial import cKDTree
from PIL import Image
import bpy
from teile import weniger, normalen
from farbe import rausch, schrift, druck, st, falten, _V
from pose import qmat, norm
AUS=(sys.argv[1] if len(sys.argv)>1 else 'tex')+'/'; K=2048
E=pickle.load(open('ego_hand.pkl','rb')); A=np.load('ego_aermel.npz'); ZL,HZ,KN=E['ZL'],E['rahmen'],E['KN']
UV_HAND=(.0,float(np.load('ego_handschuh.npz')['streifen'])) # unterer Streifen des Bilds
def lese(s): P=json.load(open(POSEN))['ego_ruhe']; r={}; 
P0=json.load(open(POSEN))['ego_ruhe']
def mat(v): M=np.eye(4); M[:3,:3]=qmat(v[3:7])*[1,v[7],1]; M[:3,3]=v[:3]; return M
iK=np.linalg.inv(mat(P0['Körper'])); RIG=['Oberarm','Unterarm','Stulpe','Hand','Zeige1','Zeige2','Zeige3','Flatter']
def binde(l):
    X=np.diag([-1 if l==' links' else 1,1,1,1.]); B={k:iK@mat(P0[k+l]) for k in('Oberarm','Unterarm','Stulpe','Hand')}
    for i in '123': B['Zeige'+i]=B['Hand']@X@ZL['F2'+i]@X
    B['Flatter']=B['Unterarm'].copy(); return B
BR,BL=binde(' rechts'),binde(' links')
if 'bindung' in sys.argv: q=np.load(sys.argv[sys.argv.index('bindung')+1]); BR,BL=[{str(n).split(' ')[0]:b for n,b in zip(q['rig'],q['bind']) if str(n).endswith(l)} for l in(' rechts',' links')] # Tuch und Hand stammen aus einer früheren Haltung
H=BR['Hand']
# ---------------- Netz Hand ----------------
HS=np.load('ego_handschuh.npz'); q,g=HS['p'],HS['f']
W=np.zeros((len(q),len(RIG))); ziel={'F21':'Zeige1','F22':'Zeige2','F23':'Zeige3','Oberarm':'Unterarm'}
for j,n in enumerate(KN): W[:,RIG.index(ziel.get(n,n) if not(n[0]=='F' and n[1]!='2') else 'Hand')]+=HS['w'][:,j]
hand=dict(p=q,n=HS['n'],r=q,w=W,f=g); uv3=HS['uv'].astype(float)
def ecken(t,uv3): # Ecken an Nähten verdoppeln
    k=np.c_[t['f'].ravel(),np.round(uv3.reshape(-1,2)*1e5).astype(int)]; _,e,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); i=t['f'].ravel()[e]; return dict(p=t['p'][i],n=t['n'][i],r=t['r'][i],w=t['w'][i],uv=uv3.reshape(-1,2)[e],f=inv.reshape(-1,3))
hand=ecken(hand,uv3)
# ---------------- Netz Ärmel ----------------
S=A['p']; nt,na=S.shape[:2]; tm=A['t']; LANG=float(A['lang']); elle=float(A['elle'])
q=tm*LANG; eng=1-st(.035,.11,q)*(.13+.13*st(elle-.04,elle+.10,q)); S=A['mitte'][:,None]+(S-A['mitte'][:,None])*eng[:,None,None]; RAD=A['radius'].mean(1)*eng; print('Radius Unterarm, Ellbogen, Oberarm',np.interp([.12,elle,LANG-.05],q,RAD).round(3)) # schmal geschnitten wie ein Renntrikot
NT,NA=84,36
STRECK=2.2 # Fahrer.cs zieht den Oberarm bis unter den Bildrand (AERMEL_LANG): Falten, Nähte und Aufdruck sind dort im Bild um so viel gestaucht
def echt(s): return np.where(s>elle,elle+(s-elle)*STRECK,s) # Länge am Arm, wie sie im Spiel zu sehen ist
S3=np.concatenate([S,S,S],1)
def wurf(s,a):
    """Große Falten im Umriss (Meter): am Ellbogen gestaucht, innen stärker als außen, am Oberarm schräge Züge, am Unterarm flach"""
    f=s.shape; s=s.ravel(); a=a.ravel(); v=echt(s); q=np.stack([np.cos(a)*.055,0*a,np.sin(a)*.055],1); innen=.5-.5*np.cos(a); be=np.exp(-((v-elle)/.085)**2)
    d=.0085*be*(.45+.55*innen)*falten(v,q,.046,.16,.30,31)+.0062*st(elle+.02,elle+.10,v)*falten(v,q,.072,.20,.65,37)+.0028*st(.07,.13,s)*st(elle,elle-.06,s)*falten(s,q,.040,.14,-.40,41); return d.reshape(f)
def aermel(t,a): # t 0…1, a −π…π → Ort (kubisch aus dem Tuch, dazu die Falten)
    y=np.clip(t,0,1)*(nt-1); x=(a+np.pi)/(2*np.pi)*na+na; p=np.stack([map_coordinates(S3[...,k],[y,x],order=3,mode='nearest') for k in range(3)],-1); m=np.stack([np.interp(t,np.linspace(0,1,nt),A['mitte'][:,k]) for k in range(3)],-1); r=p-m; return p+r/np.linalg.norm(r,axis=-1,keepdims=True)*wurf(np.clip(t,0,1)*LANG,a)[...,None]
tt=np.linspace(0,1,NT); aa=np.linspace(-np.pi,np.pi,NA+1); T,AA=np.meshgrid(tt,aa,indexing='ij'); sp=aermel(T,AA); du=np.gradient(sp,axis=0); dv=np.gradient(sp,axis=1); dv[:,0]=dv[:,-1]=(dv[:,0]+dv[:,-1])/2; sn=np.cross(du,dv); sn/=np.linalg.norm(sn,axis=-1,keepdims=True)
if ((sp-sp.mean(1,keepdims=True))*sn).sum()<0: sn=-sn; vz=-1
else: vz=1
i=np.arange(NT*(NA+1)).reshape(NT,NA+1); sf=np.concatenate([np.stack([i[:-1,:-1],i[1:,:-1],i[1:,1:]],-1).reshape(-1,3),np.stack([i[:-1,:-1],i[1:,1:],i[:-1,1:]],-1).reshape(-1,3)]); 
if vz<0: sf=sf[:,::-1]
V0,V1=UV_HAND[1]+.006,.997; suv=np.stack([.003+T*.994,V0+(AA+np.pi)/(2*np.pi)*(V1-V0)],-1)
tl=T*LANG; w=np.zeros((NT,NA+1,len(RIG))); hu=st(.050,.012,tl); ob=st(elle-.055,elle+.055,tl); unten=np.clip(-np.cos(AA)*.7+.3,0,1); fl=.55*unten*st(.05,.13,tl)*st(elle+.02,elle-.10,tl)
w[...,2]=hu; w[...,0]=ob; w[...,1]=(1-hu)*(1-ob)*(1-fl); w[...,7]=(1-hu)*(1-ob)*fl
arm=dict(p=sp.reshape(-1,3),n=sn.reshape(-1,3),w=w.reshape(-1,len(RIG)),uv=suv.reshape(-1,2),f=sf); print('Ärmel',len(sf),'Dreiecke')
# ---------------- Bilder: Hand rastern ----------------
def raster(uv,f,werte):
    aus=np.zeros((K,K,werte.shape[1]),np.float32); voll=np.zeros((K,K),bool); q=uv[f]*K-.5
    for t,z in zip(q,werte[f]):
        lo=np.maximum(np.floor(t.min(0)).astype(int),0); hi=np.minimum(np.ceil(t.max(0)).astype(int)+1,K); X,Y=np.meshgrid(np.arange(lo[0],hi[0]),np.arange(lo[1],hi[1])); d=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
        if abs(d)<1e-9: continue
        a=((t[1,1]-t[2,1])*(X-t[2,0])+(t[2,0]-t[1,0])*(Y-t[2,1]))/d; b=((t[2,1]-t[0,1])*(X-t[2,0])+(t[0,0]-t[2,0])*(Y-t[2,1]))/d; c=1-a-b; m=(a>=-.02)&(b>=-.02)&(c>=-.02); aus[Y[m],X[m]]=a[m][:,None]*z[0]+b[m][:,None]*z[1]+c[m][:,None]*z[2]; voll[Y[m],X[m]]=True
    return aus,voll
from mathutils.bvhtree import BVHTree; from mathutils import Vector
def licht(p,n): # Umgebungsverschattung mit Strahlen gegen Hand, Ärmel und Griff
    gx=np.linspace(-.062,.062,2); ga=np.linspace(0,2*np.pi,17)[:-1]; gp=np.array([[x,.018*np.sin(b),.018*np.cos(b)] for x in gx for b in ga]); gf=np.array([[i,(i+1)%16,16+(i+1)%16] for i in range(16)]+[[i,16+(i+1)%16,16+i] for i in range(16)])
    V=np.concatenate([hand['p'],arm['p'],gp]); F=np.concatenate([hand['f'],arm['f']+len(hand['p']),gf+len(hand['p'])+len(arm['p'])]); B=BVHTree.FromPolygons(V.tolist(),F.tolist()); r=np.random.default_rng(1); D=r.normal(size=(40,3)); D/=np.linalg.norm(D,axis=1)[:,None]; o=np.zeros(len(p))
    for i in range(len(p)):
        d=n[i]+D*.98; o[i]=np.mean([B.ray_cast(Vector(p[i]+n[i]*.0012),Vector(x),.05)[0] is None for x in d])
    return o
ho=licht(hand['p'],hand['n']); so=licht(arm['p'],arm['n']).reshape(NT,NA+1)
R,voll=raster(hand['uv'],hand['f'],np.concatenate([hand['p'],hand['r'],hand['n'],ho[:,None]],1)); p=R[voll][:,:3].astype(float); r=R[voll][:,3:6].astype(float); n=R[voll][:,6:9]; ao=R[voll][:,9]; print('Handpunkte',len(p))
def feld(v): o=np.zeros((K,K,v.shape[1] if v.ndim>1 else 1),np.float32); o[voll]=v.reshape(len(v),-1); return o
# ---- Malen: Anteile, Höhe (m), Glätte ----
def streifen(n): x=HS[n]; o=np.zeros((K,)+x.shape[1:],np.float32); o[:len(x)]=x; return o[voll].astype(float)
def hand_malen(schnitt):
    x=streifen('anteile'); C=x[:,:3]; m=C[:,:1].copy()
    return C,np.zeros(len(p)),streifen('glatt'),np.clip(x[:,3]*(.45+.55*np.clip(ao*1.25,0,1))/.5*.5,0,.5)
def gaussian_like(H_): b=feld(H_)[...,0]; m=voll.astype(np.float32); return (gaussian_filter(b,3)/np.maximum(gaussian_filter(m,3),1e-3))[voll]
# ---- Ärmel im Zuschnitt: t entlang, a herum, alles gerade Linien ----
ys=np.arange(int(np.ceil(V0*K)),int(V1*K)); xs=np.arange(K); tq=np.clip((xs+.5)/K-.003,0,.994)/.994; aq=((ys+.5)/K-V0)/(V1-V0)*2*np.pi-np.pi; AQ,TQ=np.meshgrid(aq,tq,indexing='ij'); tmm=TQ*LANG; bogen=AQ*np.interp(TQ,np.linspace(0,1,nt),RAD); aussen=-1 # a>0 zeigt nach …
halb=slice(None,None,2); PH=aermel(TQ[halb,halb],AQ[halb,halb]); gx,gy=np.gradient(PH,axis=1),np.gradient(PH,axis=0); NH=np.cross(gx,gy); NH/=np.maximum(1e-12,np.linalg.norm(NH,axis=-1,keepdims=True)); 
def gross(b): return zoom(b,(len(ys)/b.shape[0],K/b.shape[1])+(1,)*(b.ndim-2),order=1)
def tief_(b,g): return map_coordinates(b,[np.clip(TQ[g]*(NT-1),0,NT-1),(AQ[g]+np.pi)/(2*np.pi)*NA],order=1)
g_=(halb,halb); n0=np.stack([tief_(sn[...,k],g_) for k in range(3)],-1); NH*=np.sign((NH*n0).sum(-1,keepdims=True)); n0/=np.linalg.norm(n0,axis=-1,keepdims=True); T0=gx-n0*(gx*n0).sum(-1,keepdims=True); T0/=np.maximum(1e-12,np.linalg.norm(T0,axis=-1,keepdims=True)); B0=gy-n0*(gy*n0).sum(-1,keepdims=True)-T0*(gy*T0).sum(-1,keepdims=True); B0/=np.maximum(1e-12,np.linalg.norm(B0,axis=-1,keepdims=True)); GROB=np.nan_to_num(np.stack([(NH*T0).sum(-1),(NH*B0).sum(-1),(NH*n0).sum(-1)],-1)); GROB[GROB[...,2]<.05]=[0,0,1]; GROB=gross(GROB); SO=gross(tief_(so,g_))
kr=np.zeros_like(PH[...,0]); lp=gaussian_filter(PH,(10,10,0)); kr=((PH-lp)*NH).sum(-1); KR=gross(kr)
qf=np.stack([np.cos(AQ)*.055,np.zeros_like(AQ),np.sin(AQ)*.055],-1)
PFEIL=(.030,.150) # dunkler Pfeil am Oberarm: Beginn und Länge über dem Ellbogen in Metern
FADEN=.42 # Deckung der hellen Nahtstiche
def aermel_malen(schnitt):
    f=tmm.shape; sv=echt(tmm); DK=np.ones(f); C=np.zeros(f+(3,)); Hh=np.zeros(f); G=np.full(f,.11); a_=lambda d,b=.0003:st(-b,b,d); HA,AK,HE,DU=[np.array(x,float) for x in([1,0,0],[0,1,0],[0,0,1],[0,0,0])]
    def leg(c,a): C[:]=C*(1-a[...,None])+c*a[...,None]
    leg(HA,np.ones(f)); bk=.034; oben=np.cos(AQ); s=tmm
    if schnitt==0:
        # dasselbe Trikot wie außen (farbe.py): Unterarm dunkel mit Schriftzug, der dunkle Stoff läuft als Pfeil den Oberarm hinauf, darüber die Hauptfarbe
        k=elle+PFEIL[0]+PFEIL[1]*(1-np.abs(AQ)/1.9); zu=sv-k; leg(DU,a_(-zu)); quer_=zu*.62 # quer_ = Abstand senkrecht zur schrägen Kante
        kx,ky=sv/.0105,bogen/.0105; kx=kx+.5*(np.floor(ky)%2); punkt=np.hypot(kx%1-.5,ky%1-.5)*.0105; leg(DU,a_(.0045*np.clip(1-(quer_-.026)/.075,0,1)-punkt,.0004)*(quer_>.026)) # Rasterpunkte lösen die Kante auf
        leg(AK,a_(.0065-np.abs(quer_-.0085))); leg(HE,a_(.0022-np.abs(quer_-.0205))); leg(DU,a_((np.abs(AQ)-1.8)*.05))
        t=druck(schrift('VOLLGAS',200),s,bogen,elle-.128,.0,.088)*np.clip(.70+2.2*(rausch(np.stack([s,bogen,0*s],-1).reshape(-1,3)+3,.009,3).reshape(f)-.36),.45,1); leg(HE,t); Hh+=.00012*t
        t=druck(schrift('HOLESHOT',200),sv,bogen,elle+.385,.0,.200)*np.clip(.70+2.2*(rausch(np.stack([sv,bogen,0*s],-1).reshape(-1,3)+3,.011,3).reshape(f)-.36),.45,1); leg(HE,t); Hh+=.00012*t
    elif schnitt==1:
        for b,c in((.028,HE),(.0155,AK),(.0022,HE)): leg(c,a_(b-np.abs(bogen))) # Streifen den Arm entlang wie in den Achtzigern
        leg(DU,a_(bk+.028-s)); leg(DU,a_((np.abs(AQ)-2.1)*.05))
    else:
        z=lambda v,p_,b:a_(b/2-np.abs((v+p_/2)%p_-p_/2)); 
        for v in(sv,bogen): leg(DU,z(v,.052,.021)*.52)
        for v in(sv-.026,bogen-.026): leg(HE,z(v,.052,.0022)*.8)
        for v in(sv-.013,bogen-.013): leg(AK,z(v,.052,.0016)*.45)
    leg(DU if schnitt!=2 else HA,a_(bk-s)); 
    if schnitt==0: leg(AK,a_(.0016-np.abs(s-bk+.004)))
    # Bündchen gerippt, Doppelnähte, Kappnaht unten
    b=st(bk+.001,bk-.001,s); Hh+=b*(.0010*np.cos(AQ*58)+.0006); 
    def naht(d):
        Hh[:]-=.0011*np.exp(-(d/.0012)**2); DK[:]*=1-.55*np.exp(-(d/.0014)**2)
        for o in(.0032,-.0032): x=np.exp(-((d-o)/.0005)**2)*(np.sin((sv+bogen)*2*np.pi/.0034)>-.35); Hh[:]+=.00035*x; leg(HE,x*FADEN*(1-b))
    naht(s-bk-.004); naht((np.abs(AQ)-2.35)*.055)
    if schnitt==0: naht(quer_)
    if schnitt==1: naht(np.abs(bogen)-.0305)
    # Ellbogenbesatz: abgesteppte Fläche aus Ripstop, darüber und darunter wirft der Stoff Falten
    mx_,my_=np.abs(sv-elle-.005)-.070,np.abs(bogen)-.047; r_=.022; pe=-(np.hypot(np.maximum(mx_+r_,0),np.maximum(my_+r_,0))+np.minimum(np.maximum(mx_,my_)+r_,0)-r_); innen_=st(-.0005,.0015,pe); naht(pe)
    git=np.maximum(np.cos(sv*2*np.pi/.0062),np.cos(bogen*2*np.pi/.0062)); Hh+=innen_*(.0007+.00030*st(.90,1,git)); DK*=1-.16*innen_*st(.90,1,git); leg(HE,innen_*.045); G+=.05*innen_
    # Mikrofasernetz: versetzte Poren, dazu feine Maschenreihen. Auf dem Aufdruck geschlossen
    pore=lambda d:np.maximum(np.cos(sv*np.pi*2/d)*np.cos(bogen*np.pi*2/(d*1.05)),0)**2; netz_=pore(.0036)*(1-b)*(1-(innen_)); Hh-=.00022*netz_; PO=st(.30,.85,netz_)
    Hh+=.00006*np.sin(bogen*2*np.pi/.0011)*(1-b)
    # feine Falten zwischen den großen: vor dem Bündchen, in der Armbeuge
    be=np.exp(-((sv-elle)/.12)**2)*(.55+.45*st(.5,-.3,oben)); hoch_=st(elle+.03,elle+.12,sv); bu=st(.13,.05,s)*(1-b); q3=qf.reshape(-1,3); sr=sv.ravel(); Hh+=(1-b)*((.0026*be+.0007)*falten(sr,q3,.024,.10,.35,2).reshape(f)+.0024*hoch_*falten(sr,q3,.036,.15,.70,4).reshape(f)+(.0026*bu)*falten(s.ravel(),q3,.014,.08,-.25,7).reshape(f)); 
    P_=np.stack([s,bogen,0*s],-1).reshape(-1,3); fein=rausch(P_,.0045,2).reshape(f)-.5; Hh+=.00030*fein
    schatten=np.clip(-KR/.0024,-.5,1)*.80+np.clip(-Hh/.0020,-.3,1)*.46+.75*np.clip(1-SO*1.2,0,1); w1=rausch(P_+5,.055,4).reshape(f); w2=rausch(P_+9,.0035,2).reshape(f)
    # Staub sitzt am Unterarm und auf den Faltenkämmen, darüber Erdspritzer von 2 bis 9 mm, zum Bund hin dichter
    zone=st(.42,.06,s); staub=np.clip((w1-.40)*1.6,0,1)*(.20+.42*zone)*(1.15-.4*oben)*(.6+.8*w2)+.09*np.clip(KR/.0025,0,1)*(.5+w2)
    for weit,saat,an in((.0085,3.,.08),(.0170,8.,.11),(.0300,5.,.06)):
        q=np.stack([s,bogen,0*s],-1)/weit+saat; z=np.floor(q).astype(int); zf=lambda k:_V[(z[...,0]*7+k)%48,(z[...,1]*3+k*5)%48,(k*11)%48]; d=np.hypot(q[...,0]-z[...,0]-.3-.4*zf(1),(q[...,1]-z[...,1]-.3-.4*zf(2)))+.35*(w2-.5)*.5; gr=.10+.20*zf(4)**2
        staub=np.maximum(staub,(zf(5)<an*(.5+1.6*zone))*st(gr,gr*.6,d)*(.6+.35*zf(6)))
    S_=np.clip(1-schatten,.25,1.12)*(1-.30*PO)*DK*.5; AA_=np.minimum(S_,.5); AA_=np.where(staub>.03,.5+.5*np.clip(staub,0,.9)*np.clip(S_*2,.45,1),AA_); G-=.06*np.clip(staub*2,0,1); return C,Hh,G,np.clip(AA_,0,1)
def ablage(leer_=0,kan=4): return np.full((K,K,kan),leer_,np.float32)
def sichern(a,n,g=K,**k):
    im=Image.fromarray((np.clip(a[::-1],0,1)*255+.5).astype(np.uint8)); im=im if g==K else im.resize((g,g),Image.LANCZOS); im.save(AUS+n,**k)
idx=distance_transform_edt(~voll,return_distances=False,return_indices=True); fuell=lambda b:b[idx[0],idx[1]]
def normalbild(Hb,P_): gx=np.gradient(Hb,axis=1); gy=np.gradient(Hb,axis=0); return gx,gy
for schnitt,name in enumerate(('rennen','retro','karo')):
    C,Hh,G,Q=hand_malen(schnitt); o=ablage(); o[...,:]=fuell(feld(np.concatenate([C,Q[:,None]],1))); C2,H2,G2,Q2=aermel_malen(schnitt); o[ys[0]:ys[-1]+1]=np.concatenate([C2,Q2[...,None]],-1); sichern(o,f'fahrer_arme_{name}.png',optimize=False)
    if schnitt==0: # Normale und Maske gelten für alle Schnitte
        N_=ablage(0,3); Hb=fuell(feld(Hh))[...,0]; Pb=fuell(feld(p)); 
        N_=fuell(feld(streifen('normal')))
        ax=LANG*.994/K**1/.994; ay=np.interp(TQ,np.linspace(0,1,nt),RAD)*2*np.pi/len(ys); H2=gaussian_filter(H2,.7); n2=GROB.copy(); n2[...,:2]*=1.35; n2[...,2]=np.maximum(n2[...,2],.2); n2[...,0]-=np.clip(np.gradient(H2,axis=1)/ax,-1,1)*n2[...,2]; n2[...,1]-=np.clip(np.gradient(H2,axis=0)/ay,-1,1)*n2[...,2]; N_[ys[0]:ys[-1]+1]=n2; N_/=np.linalg.norm(N_,axis=-1,keepdims=True); sichern(N_*.5+.5,'fahrer_arme_normal.jpg',quality=93)
        mk=ablage(); mk[...,1]=1; mk[...,1:]=fuell(feld(np.stack([np.clip(.25+ao*.95,0,1),np.full(len(p),.10),np.clip(G,.04,1)],1))); mk[ys[0]:ys[-1]+1,:,1]=np.clip(.25+SO*.95,0,1); mk[ys[0]:ys[-1]+1,:,2]=1; mk[ys[0]:ys[-1]+1,:,3]=G2; sichern(mk,'fahrer_arme_maske.png',K//2)
        tk=np.full((K,K),2*40/255.); tk[ys[0]-4:]=0; Image.fromarray((tk[::-1][::8,::8]*255+.5).astype(np.uint8)).save(AUS+'fahrer_arme_teile.png')
        Sch=np.concatenate([S.reshape(-1,3)]); schl=np.zeros((K,K)); schl[voll]=np.clip(.16+.5*(rausch(r,.02,3)-.4),0,.6); schl=fuell(schl[...,None])[...,0]; wo=rausch(np.stack([tmm,bogen,0*tmm],-1).reshape(-1,3),.03,4).reshape(tmm.shape); schl[ys[0]:ys[-1]+1]=np.clip(.12+.20*(1-np.cos(AQ))+.7*(wo-.45),0,.75); sichern(schl[...,None].repeat(3,-1),'fahrer_arme_schlamm.jpg',K//2,quality=88)
# ---------------- Beide Arme, GLB ----------------
teil=[hand,arm]; Pn=np.concatenate([x['p'] for x in teil]); Nn=np.concatenate([x['n'] for x in teil]); Wn=np.concatenate([x['w'] for x in teil]); Un=np.concatenate([x['uv'] for x in teil]); Fn=np.concatenate([hand['f'],arm['f']+len(hand['p'])])
Pr=Pn@H[:3,:3].T+H[:3,3]; Nr=Nn@H[:3,:3].T; Wn/=Wn.sum(1,keepdims=True); X=np.diag([-1,1,1,1.]); q=np.zeros_like(Pr); nn=np.zeros_like(Nr)
fl_=np.cross(Pr[Fn[:,1]]-Pr[Fn[:,0]],Pr[Fn[:,2]]-Pr[Fn[:,0]]); falsch=(fl_*Nr[Fn].sum(1)).sum(1); print('Umlauf gegen Normale',(falsch<0).mean())
for j,b in enumerate(RIG): T_=BL[b]@X@np.linalg.inv(BR[b]); q+=Wn[:,j:j+1]*(Pr@T_[:3,:3].T+T_[:3,3]); nn+=Wn[:,j:j+1]*(Nr@T_[:3,:3].T)
nn/=np.linalg.norm(nn,axis=1,keepdims=True); m=len(Pr); namen=[b+' rechts' for b in RIG]+[b+' links' for b in RIG]; BM=[BR[b] for b in RIG]+[BL[b] for b in RIG]
AP=np.concatenate([Pr,q]); AN=np.concatenate([Nr,nn]); UL=Un.copy(); UL[len(hand['p']):,1]=V0+V1-UL[len(hand['p']):,1]; AU=np.concatenate([Un,UL]); # links läuft das Bild andersherum um den Ärmel, sonst stünde die Schrift spiegelverkehrt
AW=np.zeros((2*m,16)); AW[:m,:8]=Wn; AW[m:,8:]=Wn; AF=np.concatenate([Fn,Fn[:,::-1]+m]); rr=np.argsort(-AW,1)[:,:4]; ww=np.take_along_axis(AW,rr,1); ww[ww<.01]=0; ww/=ww.sum(1,keepdims=True)
np.savez('fahrer_arme.npz',p=AP,n=AN,uv=AU,j=rr,w=ww,f=AF,bind=np.array(BM),rig=np.array(namen)); print('Arme',len(AP),'Ecken',len(AF),'Dreiecke')
bin_=bytearray(); J=dict(asset=dict(version='2.0',generator='Spiele/motocross/Modellbau~/fahrer/ego_bau.py',copyright='Ärmel CC0. Handschuh: „Motorcycle Glove“ von yanix, CC-BY 4.0 (verändert), siehe CREDITS.md'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],skins=[],accessors=[],bufferViews=[],buffers=[],materials=[dict(name='arme_fahrer')])
def acc(a,typ,ct,mm=False):
    while len(bin_)%4: bin_.append(0)
    J['bufferViews'].append(dict(buffer=0,byteOffset=len(bin_),byteLength=a.nbytes)); bin_.extend(a.tobytes()); d=dict(bufferView=len(J['bufferViews'])-1,componentType=ct,count=len(a),type=typ)
    if mm: d['min']=a.min(0).tolist(); d['max']=a.max(0).tolist()
    J['accessors'].append(d); return len(J['accessors'])-1
from scipy.spatial.transform import Rotation as Ro
def knoten(n,M): O=M[:3,:3]/np.linalg.norm(M[:3,:3],axis=0); Y=X[:3,:3]@O@X[:3,:3]; J['nodes'].append(dict(name=n,translation=[float(-M[0,3]),float(M[1,3]),float(M[2,3])],rotation=[float(x) for x in Ro.from_matrix(Y).as_quat()])); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
eltern={'Zeige1':'Hand','Zeige2':'Zeige1','Zeige3':'Zeige2'}
for n,M in zip(namen,BM): # Fingerglieder stehen bezogen auf das Glied davor (so übernimmt sie MotocrossFahrer), alles andere im Raum des Motorrads
    k,l=n.split(' '); knoten(n,np.linalg.inv(BM[namen.index(eltern[k]+' '+l)])@M if k in eltern else M)
ibm=np.array([(X@np.linalg.inv(M)@X).T for M in BM],'<f4').reshape(-1,16); J['skins']=[dict(joints=list(range(16)),inverseBindMatrices=acc(ibm,'MAT4',5126))]
at=dict(POSITION=acc((AP*[-1,1,1]).astype('<f4'),'VEC3',5126,True),NORMAL=acc((AN*[-1,1,1]).astype('<f4'),'VEC3',5126),TEXCOORD_0=acc(np.stack([AU[:,0],1-AU[:,1]],1).astype('<f4'),'VEC2',5126),JOINTS_0=acc(rr.astype('<u2'),'VEC4',5123),WEIGHTS_0=acc(ww.astype('<f4'),'VEC4',5126))
J['meshes'].append(dict(name='Ego-Arme',primitives=[dict(attributes=at,indices=acc(AF[:,::-1].astype('<u4').ravel(),'SCALAR',5125),material=0)])); J['nodes'].append(dict(name='Ego-Arme',mesh=0,skin=0)); J['scenes'][0]['nodes'].append(len(J['nodes'])-1)
while len(bin_)%4: bin_.append(0)
J['buffers']=[dict(byteLength=len(bin_))]; js=json.dumps(J,ensure_ascii=False,separators=(',',':')).encode(); js+=b' '*(-len(js)%4)
open('fahrer_arme.glb','wb').write(struct.pack('<4sII',b'glTF',2,20+len(js)+8+len(bin_))+struct.pack('<I4s',len(js),b'JSON')+js+struct.pack('<I4s',len(bin_),b'BIN\0')+bytes(bin_)); print('fahrer_arme.glb',len(bin_)//1024,'kB')
