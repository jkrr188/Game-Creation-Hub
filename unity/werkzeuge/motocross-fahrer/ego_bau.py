"""Setzt Hand und Ärmel zusammen, malt die Bilder und schreibt fahrer_arme.glb. Bilder: Muster je Schnitt (Anteile R Haupt, G Akzent, B hell; A = Schatten/Staub), Teile, Normale, Maske.
Links ist das Spiegelbild, beide Arme teilen sich die Bilder"""
from orte import *
import sys, pickle, json, struct, numpy as np
from scipy.ndimage import distance_transform_edt, gaussian_filter, map_coordinates, zoom
from scipy.spatial import cKDTree
from PIL import Image
import bpy
from teile import weniger, normalen
from farbe import rausch, schrift, druck, st, falten
from pose import qmat, norm
AUS=(sys.argv[1] if len(sys.argv)>1 else 'tex')+'/'; K=2048
E=pickle.load(open('ego_hand.pkl','rb')); A=np.load('ego_aermel.npz'); ZL,HZ,KN=E['ZL'],E['rahmen'],E['KN']
UV_HAND=(.0,.385) # unterer Streifen des Bilds
def lese(s): P=json.load(open(POSEN))['ego_ruhe']; r={}; 
P0=json.load(open(POSEN))['ego_ruhe']
def mat(v): M=np.eye(4); M[:3,:3]=qmat(v[3:7])*[1,v[7],1]; M[:3,3]=v[:3]; return M
iK=np.linalg.inv(mat(P0['Körper'])); RIG=['Oberarm','Unterarm','Stulpe','Hand','Zeige1','Zeige2','Zeige3','Flatter']
def binde(l):
    X=np.diag([-1 if l==' links' else 1,1,1,1.]); B={k:iK@mat(P0[k+l]) for k in('Oberarm','Unterarm','Stulpe','Hand')}
    for i in '123': B['Zeige'+i]=B['Hand']@X@ZL['F2'+i]@X
    B['Flatter']=B['Unterarm'].copy(); return B
BR,BL=binde(' rechts'),binde(' links'); H=BR['Hand']
# ---------------- Netz Hand ----------------
def ort(n,p): M=np.linalg.inv(ZL[n]); return p@M[:3,:3].T+M[:3,3]
def form(p):
    """Was die Hand auch im Umriss prägt: Gummiknöchel, Sehnen. Meter, entlang der Normalen"""
    h=np.zeros(len(p))
    for f,b in(('2',.0092),('3',.0096),('4',.0092),('5',.0082)):
        q=ort(f'F{f}1',p); d=np.sqrt((q[:,0]/b)**2+((q[:,2]+.002)/.0105)**2); h=np.maximum(h,.0024*st(1,.55,d)*(q[:,1]>0))
        q=ort(f'F{f}2',p); d=np.sqrt((q[:,0]/(b*.80))**2+((q[:,2])/.0080)**2); h=np.maximum(h,.0014*st(1,.5,d)*(q[:,1]>0))
    return h
hp,hr,hw,hf=E['p'],E['rest'],E['w'],E['f']; hn=normalen(hp,hf); hp=hp+hn*form(hp)[:,None]; hn=normalen(hp,hf)
q,g=weniger(hp,hf,7000); i=cKDTree(hp).query(q)[1]; print('Hand',len(g),'Dreiecke')
W=np.zeros((len(q),len(RIG))); ziel={'F21':'Zeige1','F22':'Zeige2','F23':'Zeige3','Oberarm':'Unterarm'}
for j,n in enumerate(KN): W[:,RIG.index(ziel.get(n,n) if not(n[0]=='F' and n[1]!='2') else 'Hand')]+=hw[i,j]
hand=dict(p=q,n=hn[i],r=hr[i],w=W,f=g)
# Abwickeln: Handrücken und Handfläche, Naht seitlich an den Fingern
def abwickeln(t):
    from uv import glaette
    fn=t['n'][t['f']].mean(1); c=t['p'][t['f']].mean(1); d=np.array(KN)[hw.argmax(1)][cKDTree(hp).query(c)[1]]; L=np.zeros(len(fn),int)
    for k in np.unique(d): m=d==k; L[m]=((fn[m]@ZL[k][:3,1] if k[0]=='F' else fn[m][:,1])>.02)
    L,e=glaette(t['f'],L,40)
    from scipy.sparse import coo_matrix as cm_; from scipy.sparse.csgraph import connected_components as cc_
    for _ in range(4): # kleine Flicken gehören zur Nachbarseite
        g=[v for v in e.values() if len(v)==2 and L[v[0]]==L[v[1]]]; g=np.array(g); _,c_=cc_(cm_((np.ones(len(g)),(g[:,0],g[:,1])),(len(L),)*2),directed=False); z=np.bincount(c_); klein=z[c_]<400
        if not klein.any(): break
        L[klein]=1-L[klein]
    bpy.ops.wm.read_factory_settings(use_empty=True); me=bpy.data.meshes.new('t'); me.from_pydata(t['r'].tolist(),[],t['f'].tolist()); ob=bpy.data.objects.new('t',me); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active=ob; ob.select_set(True)
    s={k for k,v in e.items() if len(v)==2 and L[v[0]]!=L[v[1]]}
    for x in me.edges:
        a,b=x.vertices
        if (min(a,b),max(a,b)) in s: x.use_seam=True
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=.001); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
    u=np.zeros(len(me.loops)*2,np.float32); me.uv_layers.active.data.foreach_get('uv',u); u=u.reshape(-1,3,2).astype(float); o=np.zeros_like(u); f=t['f']; x0=.006
    # Inseln finden, längs legen, nebeneinander packen (immer gleicher Maßstab)
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    key=np.round(u.reshape(-1,2)*1e5).astype(int); _,id=np.unique(np.c_[f.ravel(),key],axis=0,return_inverse=True); id=id.ravel().reshape(-1,3); m=id.max()+1; _,c=connected_components(coo_matrix((np.ones(len(id)*2),(np.r_[id[:,0],id[:,1]],np.r_[id[:,1],id[:,2]])),(m,m))); c=c[id[:,0]]
    ins=[]
    for k in np.unique(c):
        z=u[c==k].reshape(-1,2); r=t['r'][f[c==k]].reshape(-1,3); zc=z-z.mean(0); rz=r[:,2]-r[:,2].mean(); d=zc.T@rz; w=np.arctan2(d[1],d[0]); R=np.array([[np.cos(w),np.sin(w)],[-np.sin(w),np.cos(w)]]); z=z@R.T; ins.append([k,z-z.min(0),np.ptp(z,0)])
    ins.sort(key=lambda a:-a[2][0]*a[2][1]); breit=sum(a[2][0] for a in ins); hoch=max(a[2][1] for a in ins); m=min((1-.006*(len(ins)+1))/breit,(UV_HAND[1]-.012)/hoch); print('Inseln',[a[2].round(3).tolist() for a in ins],'Maßstab',m*K/1000,'px/mm (grob)')
    for k,z,g in ins: o[c==k]=(z*m+[x0,.006]).reshape(-1,3,2); x0+=g[0]*m+.006
    return o
uv3=abwickeln(hand)
def ecken(t,uv3): # Ecken an Nähten verdoppeln
    k=np.c_[t['f'].ravel(),np.round(uv3.reshape(-1,2)*1e5).astype(int)]; _,e,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); i=t['f'].ravel()[e]; return dict(p=t['p'][i],n=t['n'][i],r=t['r'][i],w=t['w'][i],uv=uv3.reshape(-1,2)[e],f=inv.reshape(-1,3))
hand=ecken(hand,uv3)
# ---------------- Netz Ärmel ----------------
S=A['p']; nt,na=S.shape[:2]; tm=A['t']; LANG=float(A['lang']); elle=float(A['elle']); NT,NA=66,36
S3=np.concatenate([S,S,S],1)
def aermel(t,a): # t 0…1, a −π…π → Ort (kubisch aus dem Tuch)
    y=np.clip(t,0,1)*(nt-1); x=(a+np.pi)/(2*np.pi)*na+na; return np.stack([map_coordinates(S3[...,k],[y,x],order=3,mode='nearest') for k in range(3)],-1)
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
bone=cKDTree(E['p']).query(p)[1]; dom=np.array(KN)[E['w'].argmax(1)][bone]; fi=np.array([int(k[1]) if k[0]=='F' else 0 for k in dom]); gl_=np.array([int(k[2]) if k[0]=='F' else 0 for k in dom])
lok_=np.zeros((len(p),3))
for k in np.unique(dom):
    m=dom==k; lok_[m]=ort(k,p[m])
ruecken=n[:,1]*0.; m=fi>0; 
for k in np.unique(dom): m=dom==k; ruecken[m]=(n[m]@ZL[k][:3,1])
MCP={f:ort('Hand',ZL[f'F{f}1'][:3,3][None])[0] for f in '2345'}
restMCP={f:E['rest'][cKDTree(E['p']).query(ZL[f'F{f}1'][:3,3]+[0,.010,0])[1]] for f in '2345'}; hx,hz_=r[:,0],r[:,2]; zk=np.interp(hx,[restMCP[f][0] for f in '2345'],[restMCP[f][2] for f in '2345']); print('Knöchel offen',{f:v.round(3).tolist() for f,v in restMCP.items()},'Hand z',hz_.min(),hz_.max())
# ---- Malen: Anteile, Höhe (m), Glätte ----
def hand_malen(schnitt):
    C=np.zeros((len(p),3)); Hh=np.zeros(len(p)); G=np.full(len(p),.30); leg=lambda m,c,a: C.__setitem__(m,C[m]*(1-np.asarray(a)[m][:,None])+np.array(c)*np.asarray(a)[m][:,None]); alle=np.ones(len(p),bool); HA,AK,HE,DU=[1,0,0],[0,1,0],[0,0,1],[0,0,0]
    q=ort('Hand',p); auf=(fi==0)&(ruecken>.18); a_=lambda d,b=.00035:st(-b,b,d)
    # Handrücken: Feld zwischen Handgelenk und Knöcheln, Abstand zum Rand positiv innen
    mitte=(restMCP['2'][0]+restMCP['5'][0])/2; vx=(hx-mitte)/(.0395-.10*np.maximum(0,-hz_-.01)); d=np.minimum((1-np.abs(vx))*.037,np.minimum(zk-.0125-hz_,hz_+.066)); rand=st(.10,.28,ruecken)
    if schnitt!=2:
        leg(auf,HE,a_(d)*rand); leg(auf,HA,a_(d-.0022)*rand)
        for o,b,c in((.012,.0075,AK),(.0235,.0028,HE)): v=np.abs(hz_-(zk-.030)+.55*np.abs(hx-mitte)+o); leg(auf,c,a_(b/2-v)*a_(d-.0022)*rand)
        t=druck(schrift('MXM',200),-(hx-mitte),-(hz_-(zk-.022)),0,0,.030); leg(auf,HE,t*a_(d-.003))
        netz_=((np.sin(hx*2*np.pi/.0032)*np.sin(hz_*2*np.pi/.0032))>.35)&(d<-.0005)&(fi==0); Hh[netz_]-=.0004
    else: leg(alle,HA,np.ones(len(p))); leg(auf,AK,a_(.0022-np.abs(d-.004)))
    Hh+=.0011*st(-.0012,.0012,d)*auf*rand; nahtd=np.where(auf,np.abs(d-.0036),1); stich=(np.sin((hx+hz_)*2*np.pi/.0036)>-.3); Hh+=.00035*np.exp(-(nahtd/.0006)**2)*stich
    # Finger: Bahnen auf den Gliedern, dazwischen Dehnfalten
    F=fi>1; lz=lok_[:,2]; L={1:.036,2:.027,3:.022}; le=np.array([L.get(k,1) for k in gl_]); feldz=np.minimum(lz-.010,le-.006-lz); fd=np.minimum(feldz,(.0062-np.abs(lok_[:,0]))); oben=F&(ruecken>.25)
    if schnitt!=2: k=oben&(gl_<3); leg(k,HA,a_(fd)); leg(k&(gl_==1),AK,a_(.0011-np.abs(lz-.0185))*a_(fd-.001)); k=oben&(gl_==3); leg(k,HE,a_(.0014-np.abs(lz-.008))*a_(.006-np.abs(lok_[:,0])))
    Hh+=.0007*a_(fd,.0006)*oben*(gl_<3); beuge=F&(gl_>1)&(ruecken>-.2); Hh[beuge]+=-.0006*st(.2,1,np.cos(lz[beuge]*2*np.pi/.0036))*st(.009,.004,np.abs(lz[beuge]))
    seite=(fi>0)&(np.abs(ruecken)<.45); Hh+=.0006*np.exp(-((ruecken+.02)/.05)**2)*(fi>0); Hh[seite]+=.0003*(np.sin(lz[seite]*2*np.pi/.0032)>-.2)*np.exp(-((ruecken[seite]-.16)/.05)**2)
    # Gummiknöchel mit Rillen
    for f,b in(('2',.0092),('3',.0096),('4',.0092),('5',.0082)):
        z=ort(f'F{f}1',p); e=np.sqrt((z[:,0]/b)**2+((z[:,2]+.002)/.0105)**2); m=(z[:,1]>0)&(e<1.15)&(ruecken>0); leg(m,DU,a_(.92-e,.02)); leg(m,AK if schnitt!=2 else DU,a_(.07-np.abs(e-.80),.02)); G[m&(e<.95)]=.42; m&=e<.70; Hh[m]+=.0008*st(-.3,.5,np.cos(z[m][:,2]*2*np.pi/.0042))
        z=ort(f'F{f}2',p); e=np.sqrt((z[:,0]/(b*.8))**2+(z[:,2]/.0080)**2); m=(z[:,1]>0)&(e<1)&(ruecken>0)&(fi==int(f)); leg(m,DU,a_(.9-e,.03)); m&=e<.8; Hh[m]+=.0005*st(-.3,.5,np.cos(z[m][:,2]*2*np.pi/.0034))
    # Daumen: eigene Bahn, Handfläche: Leder mit Silikon
    dau=(fi==1)&(ruecken>.3); leg(dau,HA,a_(.0065-np.abs(lok_[:,0]))*(gl_>1)*a_(np.minimum(lz-.006,.024-lz))) if schnitt!=2 else None
    pal=ruecken<-.15; sil=pal&((np.sin((hx+hz_)*2*np.pi/.009)>.55)); leg(sil,AK,np.full(len(p),.55)); Hh[sil]+=.0004
    # Falten im Leder: am Handgelenk quer, sonst feines Korn
    Hh-=.0011*st(-.030,-.055,hz_)*(fi==0)*st(.35,1,np.sin((hz_+.12*hx+.004*rausch(r,.02,2))*2*np.pi/.0095)); Hh+=.0016*(rausch(r,.014,3)-.5)+.00035*(rausch(r,.0016,2)-.5)
    # Schatten und Staub
    tief=np.clip(-(Hh-gaussian_like(Hh))/.0007,0,1); s=.5*(1-.55*np.clip(1-ao*1.25,0,1)-.16*tief)*(.95+.10*rausch(r,.03,2)); staub=np.clip(.30*(rausch(r+3,.028,4)-.42)*2+.12*np.clip(Hh/.002,0,1)*rausch(r,.004,2),0,.45); AA_=np.where(staub>.02,np.minimum(s+staub*.5,.5+staub*.5)*1.,s); AA_=np.where(staub>.02,.5*(1-np.clip(1-s*2,0,1))+staub*.5*np.clip(s*2,0,1),s)
    return C,Hh,G,np.clip(AA_,0,1)
def gaussian_like(H_): b=feld(H_)[...,0]; m=voll.astype(np.float32); return (gaussian_filter(b,3)/np.maximum(gaussian_filter(m,3),1e-3))[voll]
# ---- Ärmel im Zuschnitt: t entlang, a herum, alles gerade Linien ----
ys=np.arange(int(np.ceil(V0*K)),int(V1*K)); xs=np.arange(K); tq=np.clip((xs+.5)/K-.003,0,.994)/.994; aq=((ys+.5)/K-V0)/(V1-V0)*2*np.pi-np.pi; AQ,TQ=np.meshgrid(aq,tq,indexing='ij'); tmm=TQ*LANG; bogen=AQ*np.interp(TQ,np.linspace(0,1,nt),A['radius'].mean(1)); aussen=-1 # a>0 zeigt nach …
halb=slice(None,None,2); PH=aermel(TQ[halb,halb],AQ[halb,halb]); gx,gy=np.gradient(PH,axis=1),np.gradient(PH,axis=0); NH=np.cross(gx,gy); NH/=np.maximum(1e-12,np.linalg.norm(NH,axis=-1,keepdims=True)); 
def gross(b): return zoom(b,(len(ys)/b.shape[0],K/b.shape[1])+(1,)*(b.ndim-2),order=1)
def tief_(b,g): return map_coordinates(b,[np.clip(TQ[g]*(NT-1),0,NT-1),(AQ[g]+np.pi)/(2*np.pi)*NA],order=1)
g_=(halb,halb); n0=np.stack([tief_(sn[...,k],g_) for k in range(3)],-1); NH*=np.sign((NH*n0).sum(-1,keepdims=True)); n0/=np.linalg.norm(n0,axis=-1,keepdims=True); T0=gx-n0*(gx*n0).sum(-1,keepdims=True); T0/=np.maximum(1e-12,np.linalg.norm(T0,axis=-1,keepdims=True)); B0=gy-n0*(gy*n0).sum(-1,keepdims=True)-T0*(gy*T0).sum(-1,keepdims=True); B0/=np.maximum(1e-12,np.linalg.norm(B0,axis=-1,keepdims=True)); GROB=np.nan_to_num(np.stack([(NH*T0).sum(-1),(NH*B0).sum(-1),(NH*n0).sum(-1)],-1)); GROB[GROB[...,2]<.05]=[0,0,1]; GROB=gross(GROB); SO=gross(tief_(so,g_))
kr=np.zeros_like(PH[...,0]); lp=gaussian_filter(PH,(10,10,0)); kr=((PH-lp)*NH).sum(-1); KR=gross(kr)
qf=np.stack([np.cos(AQ)*.055,np.zeros_like(AQ),np.sin(AQ)*.055],-1)
def aermel_malen(schnitt):
    f=tmm.shape; C=np.zeros(f+(3,)); Hh=np.zeros(f); G=np.full(f,.17); a_=lambda d,b=.0003:st(-b,b,d); HA,AK,HE,DU=[np.array(x,float) for x in([1,0,0],[0,1,0],[0,0,1],[0,0,0])]
    def leg(c,a): C[:]=C*(1-a[...,None])+c*a[...,None]
    leg(HA,np.ones(f)); bk=.034; oben=np.cos(AQ); s=tmm
    if schnitt==0:
        k=.235-.050*np.cos(AQ); leg(DU,a_(k-s)) # Unterarm dunkel, dann Streifen im Bogen
        for o,b,c in((.010,.0180,AK),(.0225,.0060,HE),(.034,.0060,DU)): leg(c,a_(b/2-np.abs(s-k-o)))
        seite=np.abs(AQ)-(1.95-.5*st(.25,.55,s)); leg(DU,a_(seite*.06)*(s>k)); leg(HE,a_(.0011-np.abs(seite*.06+.004))*(s>k+.04))
        for o in(.0,.011,.022): u=np.abs(s-(.085+o)-.35*np.abs(bogen)); leg(HA,a_(.0028-u)*(np.abs(bogen)<.030)) # Winkel auf dem Unterarm
        t=druck(schrift('MXM',220),s,bogen*1.,.160,.0,.046); leg(HE,t)
        quer=bogen+.030; keil=lambda d,b,ab: a_(b*st(ab,ab+.05,s)-np.abs(d)) # zwei Keile laufen vom Bogen den Oberarm hinauf
        leg(DU,keil(quer,.016,.27)); leg(AK,keil(quer-.024,.0045,.285)); leg(HE,keil(quer+.0225,.0022,.285)); leg(HE,keil(quer,.0016,.30))
        punkt=np.cos(s*2*np.pi/.0050)*np.cos(bogen*2*np.pi/.0050); leg(DU,(punkt>1.15-.45*st(.36,.27,s))*(s>k+.045)*.35)
    elif schnitt==1:
        for o,b,c in((.235,.034,HE),(.235,.018,AK),(.290,.030,DU),(.330,.014,HE)): leg(c,a_(b/2-np.abs(s-o)))
        leg(DU,a_(.075-s)); leg(HE,a_(.0030-np.abs(s-.078))); pol=np.minimum(.055-np.abs(s-.150),(.036-np.abs(bogen))); leg(HE,a_(pol)); leg(HA,a_(pol-.004)); m=a_(pol-.006); Hh+=.0022*m*(.5+.5*np.cos(s*2*np.pi/.0125))
    else:
        z=lambda v,p_,b:a_(b/2-np.abs((v+p_/2)%p_-p_/2)); 
        for v in(s,bogen): leg(DU,z(v,.052,.021)*.52)
        for v in(s-.026,bogen-.026): leg(HE,z(v,.052,.0022)*.8)
        for v in(s-.013,bogen-.013): leg(AK,z(v,.052,.0016)*.45)
    leg(DU if schnitt!=2 else HA,a_(bk-s)); 
    if schnitt!=2: leg(AK,a_(.0016-np.abs(s-bk+.004)))
    # Bündchen gerippt, Doppelnähte, Kappnaht unten
    b=st(bk+.001,bk-.001,s); Hh+=b*(.0010*np.cos(AQ*58)+.0006); 
    def naht(d):
        Hh[:]-=.0009*np.exp(-(d/.0011)**2); 
        for o in(.0032,-.0032): Hh[:]+=.00035*np.exp(-((d-o)/.0005)**2)*(np.sin((s+bogen)*2*np.pi/.0030)>-.35)
    naht(s-bk-.004); naht((np.abs(AQ)-2.35)*.055)
    if schnitt==0: naht(s-k+.0045)
    # feine Falten zwischen den großen: vor dem Bündchen, in der Armbeuge
    be=np.exp(-((s-elle)/.085)**2)*(.35+.65*(oben<.2)); bu=st(.13,.05,s)*(1-b); q3=qf.reshape(-1,3); sr=s.ravel(); Hh+=(1-b)*((.0024*be+.0007)*falten(sr,q3,.020,.10,.35,2).reshape(f)+(.0026*bu)*falten(sr,q3,.014,.08,-.25,7).reshape(f)); 
    P_=np.stack([s,bogen,0*s],-1).reshape(-1,3); fein=rausch(P_,.0045,2).reshape(f)-.5; Hh+=.00030*fein
    schatten=np.clip(-KR/.0035,-.5,1)*.42+np.clip(-Hh/.0022,-.3,1)*.22+.75*np.clip(1-SO*1.2,0,1); w1=rausch(P_+5,.055,4).reshape(f); w2=rausch(P_+9,.0035,2).reshape(f); staub=np.clip((w1-.42)*1.5,0,1)*(.10+.34*st(.34,.10,s))*(1.15-.5*oben)*(.6+.8*w2)+.10*np.clip(KR/.003,0,1)
    S_=np.clip(1-schatten,.25,1.12)*.5; AA_=np.where(S_>.5,.5,S_); AA_=np.where(staub>.02,AA_+staub*.5*np.clip(AA_*2,0,1),AA_); G-=.06*np.clip(staub*2,0,1); return C,Hh,G,np.clip(AA_,0,1)
def ablage(leer_=0,kan=4): return np.full((K,K,kan),leer_,np.float32)
def sichern(a,n,g=K,**k):
    im=Image.fromarray((np.clip(a[::-1],0,1)*255+.5).astype(np.uint8)); im=im if g==K else im.resize((g,g),Image.LANCZOS); im.save(AUS+n,**k)
idx=distance_transform_edt(~voll,return_distances=False,return_indices=True); fuell=lambda b:b[idx[0],idx[1]]
def normalbild(Hb,P_): gx=np.gradient(Hb,axis=1); gy=np.gradient(Hb,axis=0); return gx,gy
for schnitt,name in enumerate(('rennen','retro','karo')):
    C,Hh,G,Q=hand_malen(schnitt); o=ablage(); o[...,:]=fuell(feld(np.concatenate([C,Q[:,None]],1))); C2,H2,G2,Q2=aermel_malen(schnitt); o[ys[0]:ys[-1]+1]=np.concatenate([C2,Q2[...,None]],-1); sichern(o,f'fahrer_arme_{name}.png',optimize=False)
    if schnitt==0: # Normale und Maske gelten für alle Schnitte
        N_=ablage(0,3); Hb=fuell(feld(Hh))[...,0]; Pb=fuell(feld(p)); 
        sx=np.linalg.norm(np.gradient(Pb,axis=1),axis=-1); sy=np.linalg.norm(np.gradient(Pb,axis=0),axis=-1); ms=np.median(sx[voll]); Hb=gaussian_filter(Hb,.7); nx=-np.gradient(Hb,axis=1)/np.clip(sx,ms*.5,ms*2); ny=-np.gradient(Hb,axis=0)/np.clip(sy,ms*.5,ms*2); N_=np.stack([np.clip(nx,-1,1),np.clip(ny,-1,1),np.ones_like(nx)],-1)
        ax=LANG*.994/K**1/.994; ay=np.interp(TQ,np.linspace(0,1,nt),A['radius'].mean(1))*2*np.pi/len(ys); H2=gaussian_filter(H2,.7); n2=GROB.copy(); n2[...,:2]*=1.2; n2[...,2]=np.maximum(n2[...,2],.2); n2[...,0]-=np.clip(np.gradient(H2,axis=1)/ax,-1,1)*n2[...,2]; n2[...,1]-=np.clip(np.gradient(H2,axis=0)/ay,-1,1)*n2[...,2]; N_[ys[0]:ys[-1]+1]=n2; N_/=np.linalg.norm(N_,axis=-1,keepdims=True); sichern(N_*.5+.5,'fahrer_arme_normal.jpg',quality=93)
        mk=ablage(); mk[...,1]=1; mk[...,1:]=fuell(feld(np.stack([np.clip(.25+ao*.95,0,1),np.full(len(p),.35),np.clip(G+.12*(rausch(r,.02,3)-.5),.04,1)],1))); mk[ys[0]:ys[-1]+1,:,1]=np.clip(.25+SO*.95,0,1); mk[ys[0]:ys[-1]+1,:,2]=1; mk[ys[0]:ys[-1]+1,:,3]=G2; sichern(mk,'fahrer_arme_maske.png',K//2)
        tk=np.full((K,K),2*40/255.); tk[ys[0]-4:]=0; Image.fromarray((tk[::-1][::8,::8]*255+.5).astype(np.uint8)).save(AUS+'fahrer_arme_teile.png')
        Sch=np.concatenate([S.reshape(-1,3)]); schl=np.zeros((K,K)); schl[voll]=np.clip(.16+.5*(rausch(r,.02,3)-.4),0,.6); schl=fuell(schl[...,None])[...,0]; wo=rausch(np.stack([tmm,bogen,0*tmm],-1).reshape(-1,3),.03,4).reshape(tmm.shape); schl[ys[0]:ys[-1]+1]=np.clip(.12+.20*(1-np.cos(AQ))+.7*(wo-.45),0,.75); sichern(schl[...,None].repeat(3,-1),'fahrer_arme_schlamm.jpg',K//2,quality=88)
# ---------------- Beide Arme, GLB ----------------
teil=[hand,arm]; Pn=np.concatenate([x['p'] for x in teil]); Nn=np.concatenate([x['n'] for x in teil]); Wn=np.concatenate([x['w'] for x in teil]); Un=np.concatenate([x['uv'] for x in teil]); Fn=np.concatenate([hand['f'],arm['f']+len(hand['p'])])
Pr=Pn@H[:3,:3].T+H[:3,3]; Nr=Nn@H[:3,:3].T; Wn/=Wn.sum(1,keepdims=True); X=np.diag([-1,1,1,1.]); q=np.zeros_like(Pr); nn=np.zeros_like(Nr)
fl_=np.cross(Pr[Fn[:,1]]-Pr[Fn[:,0]],Pr[Fn[:,2]]-Pr[Fn[:,0]]); falsch=(fl_*Nr[Fn].sum(1)).sum(1); print('Umlauf gegen Normale',(falsch<0).mean())
for j,b in enumerate(RIG): T_=BL[b]@X@np.linalg.inv(BR[b]); q+=Wn[:,j:j+1]*(Pr@T_[:3,:3].T+T_[:3,3]); nn+=Wn[:,j:j+1]*(Nr@T_[:3,:3].T)
nn/=np.linalg.norm(nn,axis=1,keepdims=True); m=len(Pr); namen=[b+' rechts' for b in RIG]+[b+' links' for b in RIG]; BM=[BR[b] for b in RIG]+[BL[b] for b in RIG]
AP=np.concatenate([Pr,q]); AN=np.concatenate([Nr,nn]); AU=np.concatenate([Un,Un]); AW=np.zeros((2*m,16)); AW[:m,:8]=Wn; AW[m:,8:]=Wn; AF=np.concatenate([Fn,Fn[:,::-1]+m]); rr=np.argsort(-AW,1)[:,:4]; ww=np.take_along_axis(AW,rr,1); ww[ww<.01]=0; ww/=ww.sum(1,keepdims=True)
np.savez('fahrer_arme.npz',p=AP,n=AN,uv=AU,j=rr,w=ww,f=AF,bind=np.array(BM),rig=np.array(namen)); print('Arme',len(AP),'Ecken',len(AF),'Dreiecke')
bin_=bytearray(); J=dict(asset=dict(version='2.0',generator='unity/werkzeuge/motocross-fahrer/ego_bau.py',copyright='CC0. Handform aus MakeHuman (CC0)'),scene=0,scenes=[dict(nodes=[])],nodes=[],meshes=[],skins=[],accessors=[],bufferViews=[],buffers=[],materials=[dict(name='arme_fahrer')])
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
