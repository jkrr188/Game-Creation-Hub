"""Abwickeln, backen (Falten, Fugen, Schatten) und bemalen. Schreibt Farbe, Normalen, Maske (Metall, Schatten, Schmutz, Glätte) und die niedrige Fassung"""
from orte import *
import numpy as np, pickle, sys, xatlas, time
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt, gaussian_filter
from PIL import Image, ImageDraw, ImageFont
from pose import qmat
K=int(sys.argv[1]) if len(sys.argv)>1 else 2048
hoch,tief,Z,R,RIG=pickle.load(open('teile.pkl','rb')); t0=time.time()
def nrm(v): return v/np.maximum(1e-12,np.linalg.norm(v,axis=-1,keepdims=True))
def normalen(p,f):
    n=np.zeros_like(p,dtype=float); a,b,c=p[f[:,0]],p[f[:,1]],p[f[:,2]]; k=np.cross(b-a,c-a)
    for i in range(3): np.add.at(n,f[:,i],k)
    return nrm(n)
# Unity-Achsen: Dreiecke sind im Uhrzeigersinn, normalen() liefert daher mit denselben Formeln nach außen zeigende Richtungen, sobald die Reihenfolge stimmt
def richte(t):
    n=normalen(t['p'],t['f']); c=t['p'].mean(0)
    return t
# ---- Abwickeln: glatte Fassung, damit Falten keine Inseln bilden. Sichtbares bekommt mehr Bildpunkte ----
DICHTE=dict(trikot=.98,hose=.84,hals=.25,handschuh=1.95,stiefel=1.36,stuetze=.50)
from uv import abwickeln
for t in tief: # Reihenfolge so, dass die Normale nach außen zeigt
    a,b,c=[t['p'][t['f'][:,j]] for j in range(3)]
    if (np.cross(b-a,c-a)*(a-t['p'].mean(0))).sum()<0: t['f']=t['f'][:,::-1]; print('gedreht',t['id'])
UV,ft=abwickeln(tief,R,RIG,DICHTE,.0035)
ecken=dict(p=[],n=[],m=[],w=[],uv=[],teil=[]); F=[]; o=0; NAMEN=[t['id'] for t in tief]
for i,t in enumerate(tief):
    n=normalen(t['p'],t['f']); u=UV[ft==i].reshape(-1,2); vi=t['f'].ravel(); sl=np.concatenate([vi[:,None],np.round(u*1e6).astype(np.int64)],1); _,e,inv=np.unique(sl,axis=0,return_index=True,return_inverse=True); vm=vi[e]
    ecken['p'].append(t['p'][vm]); ecken['n'].append(n[vm]); ecken['m'].append(t['m'][vm]); ecken['w'].append(t['w'][vm]); ecken['uv'].append(u[e]); ecken['teil'].append(np.full(len(vm),i)); F.append(inv.reshape(-1,3)+o); o+=len(vm)
E={k:np.concatenate(x) for k,x in ecken.items()}; F=np.concatenate(F)
# ---- Tangenten wie Unity: je Ecke aus den UV ----
def tang(p,n,uv,f):
    e1,e2=p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]]; d1,d2=uv[f[:,1]]-uv[f[:,0]],uv[f[:,2]]-uv[f[:,0]]; r=d1[:,0]*d2[:,1]-d2[:,0]*d1[:,1]; r=np.where(abs(r)<1e-14,1e-14,r)[:,None]
    T=(e1*d2[:,1:]-e2*d1[:,1:])/r; B=(e2*d1[:,:1]-e1*d2[:,:1])/r; g=np.linalg.norm(np.cross(e1,e2),axis=1,keepdims=True); T=nrm(T)*g; B=nrm(B)*g; tt,bb=np.zeros_like(p),np.zeros_like(p)
    for i in range(3): np.add.at(tt,f[:,i],T); np.add.at(bb,f[:,i],B)
    tt=nrm(tt-n*(tt*n).sum(1,keepdims=True)); w=np.where((np.cross(n,tt)*bb).sum(1)<0,-1.,1.); return tt,w
E['t'],E['tw']=tang(E['p'],E['n'],E['uv'],F)
# ---- Rastern ----
tri=-np.ones((K,K),np.int32); bar=np.zeros((K,K,3),np.float32); P2=E['uv']*K-.5
for i,f in enumerate(F):
    q=P2[f]; lo=np.maximum(np.floor(q.min(0)-1).astype(int),0); hi=np.minimum(np.ceil(q.max(0)+2).astype(int),K); 
    X,Y=np.meshgrid(np.arange(lo[0],hi[0]),np.arange(lo[1],hi[1])); a,b,c=q; de=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
    if abs(de)<1e-9: continue
    w1=((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/de; w2=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/de; w0=1-w1-w2; e=-.02; m=(w0>=e)&(w1>=e)&(w2>=e)
    s=tri[lo[1]:hi[1],lo[0]:hi[0]]; m&=(s<0)|((w0>=0)&(w1>=0)&(w2>=0)); s[m]=i; bar[lo[1]:hi[1],lo[0]:hi[0]][m]=np.stack([w0,w1,w2],-1)[m]
voll=tri>=0; ti=tri[voll]; bk=bar[voll]; print('gerastert',voll.mean(),round(time.time()-t0),'s')
def ip(a): x=a[F[ti]]; return (x*bk.reshape(bk.shape+(1,)*(x.ndim-2))).sum(1)
pp,nn,mm,uvp=ip(E['p']),nrm(ip(E['n'])),ip(E['m']),ip(E['uv']); teil=E['teil'][F[ti][:,0]]; tt=ip(E['t']); tt=nrm(tt-nn*(tt*nn).sum(1,keepdims=True)); bb=np.cross(nn,tt)*E['tw'][F[ti][:,0]][:,None]
# ---- Hohe Fassung: Normale, Schatten, Teilnummer vom nächsten Punkt ----
ao=np.load('ao.npz') if 'ao' in sys.argv else None
hn=np.zeros_like(pp); hd=np.zeros(len(pp)); hao=np.ones(len(pp)); hid=np.empty(len(pp),object)
for i,n in enumerate(NAMEN):
    m=teil==i; hs=[h for h in hoch if h['id']==n or (n=='stiefel' and h['id'].startswith('stiefel_'))]; ps=np.concatenate([h['p'] for h in hs]); ns=[]
    for h in hs:
        x=normalen(h['p'],h['f']); a,b,c=[h['p'][h['f'][:,j]] for j in range(3)]
        if (np.cross(b-a,c-a)*(a-h['p'].mean(0))).sum()<0: x=-x
        ns.append(x)
    ns=np.concatenate(ns); idn=np.concatenate([[h['id']]*len(h['p']) for h in hs])
    # bei Stiefeln und Stütze zählt die äußerste Schicht: von außen her suchen
    vor=.004 if n in('stiefel','stuetze') else 0; q=pp[m]+nn[m]*vor
    d,j=cKDTree(ps).query(q,6,workers=2); gut=(ns[j]*nn[m][:,None]).sum(-1)>.05; w=gut/(d+.0004)**2+1e-9; w/=w.sum(1,keepdims=True); hn[m]=nrm((ns[j]*w[...,None]).sum(1)); 
    j0=np.take_along_axis(j,np.argmax(w,1)[:,None],1)[:,0]; hid[m]=idn[j0]; hd[m]=((ps[j0]-pp[m])*nn[m]).sum(1)
    if n in('trikot','hose'): # Schnittmuster vom zweimal unterteilten feinen Netz, sonst sind Streifen und Ziffern zackig
        B=np.concatenate([hs[0]['p'],hs[0]['m']],1); f=hs[0]['f']
        for _ in range(2): e=np.sort(np.concatenate([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),1); u,k=np.unique(e,axis=0,return_inverse=True); k=k.reshape(-1)+len(B); B=np.concatenate([B,B[u].mean(1)]); a_,b_,c_=np.split(k,3); f=np.concatenate([np.stack(x,1) for x in((f[:,0],a_,c_),(a_,f[:,1],b_),(c_,b_,f[:,2]),(a_,b_,c_))])
        dd,jj=cKDTree(B[:,:3]).query(pp[m],4,workers=2); ww=1/(dd+3e-4)**2; ww/=ww.sum(1,keepdims=True); mm[m]=(B[jj,3:]*ww[...,None]).sum(1)
    if ao is not None: a=np.concatenate([ao[h['id']] for h in hs]); hao[m]=(a[j]*w).sum(1)

im=np.zeros((K,K,3),np.uint8); im[voll]=np.array([[70,110,220],[220,220,225],[60,60,60],[240,170,30],[200,60,60],[60,180,90]])[teil]; Image.fromarray(im[::-1]).save('uv.png'); print('Ecken',len(E['p']),'Dreiecke',len(F))
print('gebacken',round(time.time()-t0),'s')
pickle.dump(dict(voll=voll,tri=tri,pp=pp,nn=nn,mm=mm,tt=tt,bb=bb,teil=teil,hn=hn,hao=hao,hid=hid.astype(str),E=E,F=F,NAMEN=NAMEN,K=K,RIG=RIG,Z=Z,R=R),open('back.pkl','wb'))
