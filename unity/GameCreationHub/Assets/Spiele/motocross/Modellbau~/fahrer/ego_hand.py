"""Rechte Hand der Ego-Sicht: MakeHuman-Hand (CC0) greift den Lenker. Drei Finger liegen um den Griff, der Zeigefinger auf dem Hebel, der Daumen untenherum.
Schreibt ego_hand.pkl: Ecken im Raum der Hand (x am Griff nach außen, y Handrücken, z nach vorn), offene Hand als Vorlage für Muster, Gewichte, Knochen"""
from orte import *
import numpy as np, pickle
from pose import *
from scipy.sparse import coo_matrix
GRIFF=.0180; FINGERDICK=.0092   # Griff mit Muster, Fingerachse bis Handfläche samt Leder
HEBEL_AUF=.0158                 # Fingerachse über der Hebelmitte
v,aus,fl,gr,W,N,R,Z=koerper('ego_ruhe',(1,)); J=skelett(v); IX={n:i for i,n in enumerate(N)}; um=lambda a:np.asarray(a)[...,[0,2,1]]
s=' rechts'; H=R['Hand'+s]; iH=np.linalg.inv(H); hz=Z['Hand'+s]; ihz=np.linalg.inv(hz)
def lok(p): return p@iH[:3,:3].T+iH[:3,3]
gp=lambda q:(ihz@np.append(q,1))[:3]
h0,h1=gp([.238,1.150,.292]),gp([.379,1.146,.284]); hebel=lambda x:h0+(h1-h0)*(x-h0[0])/(h1[0]-h0[0]); print('Hebel im Handraum',h0.round(3),h1.round(3))
def rahmen(p,w): M=np.eye(4); c,q=np.cos(w),np.sin(w); M[:3,1]=[0,c,-q]; M[:3,2]=[0,q,c]; M[:3,3]=p; return M
ZL={}; GEL={}
for f in '2345':
    a=[lok(R[f'F{f}{g}'+s][:3,3]) for g in '123']; e=lok(um(J[f'finger{f}-3.R'][1])); L=[np.linalg.norm(a[1]-a[0]),np.linalg.norm(a[2]-a[1]),np.linalg.norm(e-a[2])]
    x=a[0][0]*.90; p=np.array([x,a[0][1]*.55+.0125,a[0][2]*.75+.004]); print(f,'Knöchel',a[0].round(3),'->',p.round(3),'Längen',np.round(L,3))
    if f=='2':
        d=hebel(x); t=d+np.array([0,HEBEL_AUF*.97,-.002]); q=t-p; l=np.hypot(q[1],q[2]); l=min(l,L[0]+L[1]-.0005); w=np.arctan2(q[1],q[2]); b=np.arccos((L[0]**2+l*l-L[1]**2)/(2*L[0]*l)); w1=w+b; p2=p+L[0]*np.array([0,np.sin(w1),np.cos(w1)]); q=p+l*np.array([0,np.sin(w),np.cos(w)])-p2; w2=np.arctan2(q[1],q[2]); w3=w2-np.radians(42)
    else:
        rc=GRIFF+FINGERDICK
        def tang(p): r=np.hypot(p[1],p[2]); return np.arctan2(p[1],p[2])+np.pi+np.arcsin(min(1,rc/r))-2*np.pi
        w1=tang(p); p2=p+L[0]*np.array([0,np.sin(w1),np.cos(w1)]); w2=tang(p2); w2-=2*np.pi*np.round((w2-w1)/(2*np.pi)); w3=w2-np.radians(38)
    p3=p2+L[1]*np.array([0,np.sin(w2),np.cos(w2)]); print('  Winkel',np.degrees([w1,w2,w3]).round())
    for g,pp,w in zip('123',(p,p2,p3),(w1,w2,w3)): ZL[f'F{f}{g}']=rahmen(pp,w)
# Daumen: vom Ballen innen am Griff vorbei, unten herum nach vorn
weg=[np.array(p) for p in ((-.026,.006,-.055),(-.046,-.014,-.026),(-.044,-.0315,.004),(-.022,-.0300,.022))]
for i,g in enumerate('123'): ZL['F1'+g]=lframe(weg[i],np.array([-.9,.5,-.2]) if i<1 else np.array([-.55,-.85,0.]),weg[i+1]-weg[i])
for k in('Hand','Stulpe','Unterarm','Oberarm'): ZL[k]=ihz@Z[k+s]
body=[q for q,g in zip(fl,gr) if g=='body']; hk=J['wrist.R'][0]; el=J['lowerarm01.R'][0]; ax=norm(hk-el)
wk=[q for q in body if v[q][:,0].min()>.35 and ((v[q].mean(0)-hk)@ax)>-.075]; k=np.unique(np.concatenate(wk)); m={a:i for i,a in enumerate(k)}; f=[[m[i] for i in q] for q in wk]
rest=lok(um(v[k])); w=W[k]; KN=[n for n in N if n.endswith(s) and n[:-7] in ZL]; w=w[:,[IX[n] for n in KN]]; w/=w.sum(1,keepdims=True)
p=haut(um(v[k]),w,[ZL[n[:-7]]@np.linalg.inv(R[n]) for n in KN]); print(len(k),'Ecken',len(f),'Flächen')
f=[q[::-1] for q in f]
def nachbarn(f,n): a=np.concatenate([[(q[i],q[(i+1)%len(q)]) for i in range(len(q))] for q in f]); a=np.concatenate([a,a[:,::-1]]); A=coo_matrix((np.ones(len(a)),(a[:,0],a[:,1])),shape=(n,)*2).tocsr(); A.data[:]=1; return A,np.asarray(A.sum(1)).reshape(-1,1)
def normalen(p,f):
    f=np.asarray(f); n=np.zeros_like(p); d=np.cross(p[f[:,2]]-p[f[:,0]],p[f[:,3]]-p[f[:,1]]) if f.shape[1]==4 else np.cross(p[f[:,1]]-p[f[:,0]],p[f[:,2]]-p[f[:,0]])
    for i in range(f.shape[1]): np.add.at(n,f[:,i],d)
    return n/np.maximum(1e-12,np.linalg.norm(n,axis=1,keepdims=True))
pickle.dump(dict(p=p,rest=rest,w=w,f=f,KN=[n[:-7] for n in KN],ZL=ZL,hebel=(h0,h1)),open('ego_roh.pkl','wb'))
A,g=nachbarn(f,len(p))
def glatt(p,n,a=.5): 
    for _ in range(n): p=p+a*(A@p/g-p); p=p-(a+.02)*(A@p/g-p)
    return p
p=glatt(p,4); rest=glatt(rest,2)
tri=lambda f:np.array([t for q in f for t in ([(q[0],q[1],q[2]),(q[0],q[2],q[3])] if len(q)==4 else [tuple(q)])])
n_=normalen(p,tri(f)); 
vor=np.cross(p[f[0][1]]-p[f[0][0]],p[f[0][2]]-p[f[0][0]]); 
if (n_*(p-p.mean(0))).sum()<0: f=[q[::-1] for q in f]; n_=-n_; print('gedreht')
p=p+n_*.0017
# fein unterteilen, Muster und Gewichte mitnehmen
from teile import unterteile
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
q,g,b=unterteile(p,f,1,np.concatenate([rest,w],1)); rest,w=b[:,:3],b[:,3:]; w=np.maximum(w,0); w/=w.sum(1,keepdims=True)
def frei(q,grenze=GRIFF+.0004):
    """Drückt Leder aus dem Griff und dem Hebel heraus"""
    q=q.copy(); r=np.hypot(q[:,1],q[:,2]); k=(r<grenze)&(q[:,0]>-.066)&(q[:,0]<.064); q[k,1:]*=(grenze/np.maximum(r[k],1e-5))[:,None]
    d=q-hebel(0)-np.outer(q[:,0],(h1-h0)/(h1[0]-h0[0])); e=np.hypot(d[:,1]/.0062,d[:,2]/.0082); k=(e<1)&(d[:,1]>-.002); q[k,1]+=(np.sqrt(np.maximum(0,1-(d[k,2]/.0082)**2))*.0062-d[k,1]); return q
A,gg=nachbarn(g,len(q))
for _ in range(3): q=frei(q); d=.4*(A@q/gg-q); q+=d; q-=.42*(A@q/gg-q)
q=frei(q); T=tri(g); print('Hand',len(q),'Ecken',len(T),'Dreiecke')
pickle.dump(dict(p=q,rest=rest,w=w,f=T,quads=g,KN=[n[:-7] for n in KN],ZL=ZL,hebel=(h0,h1),rahmen=hz),open('ego_hand.pkl','wb'))
